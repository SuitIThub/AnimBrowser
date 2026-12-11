using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BepInEx;
using HS2SandboxPlugin.AnimBrowserNext.Integration;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using HS2SandboxPlugin.AnimBrowserNext.Model.Search;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using HS2SandboxPlugin.AnimBrowserNext.Model.Text;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>What the gallery shows besides a tree node.</summary>
    internal enum ViewKind { Node, Favorites, Recent }

    /// <summary>State and operations of the Anim Browser. The window only draws and forwards input; everything that
    /// changes animations, files or the library goes through here.</summary>
    internal sealed partial class AnimController
    {
        public static string ConfigDir => Path.Combine(Paths.ConfigPath, "com.hs2.sandbox");
        public static string LibraryPath => Path.Combine(ConfigDir, "anim_library.json");
        public static string LegacyGroupsPath => Path.Combine(ConfigDir, "anim_browser_groups.json");
        public static string LegacyOptionsPath => Path.Combine(ConfigDir, "anim_browser_options.json");
        private static string OptionsPath => Path.Combine(ConfigDir, "anim_browser_next_options.json");
        private static string TagsPath => Path.Combine(ConfigDir, "anim_tags.tsv");
        private static string FavoritesPath => Path.Combine(ConfigDir, "anim_favorites.tsv");
        private static string TagCategoriesPath => Path.Combine(ConfigDir, "anim_tag_categories.tsv");
        private static string RecentPath => Path.Combine(ConfigDir, "anim_recent.txt");
        private static string TranslationsPath => Path.Combine(ConfigDir, "anim_name_translations.tsv");

        public readonly AnimBrowserWindow W;
        public NextOptions Options { get; private set; }
        public readonly StudioCharacterPriorityList CharacterConfig = new StudioCharacterPriorityList();

        // ---- library
        public CatalogSnapshot? Snapshot { get; private set; }
        public AutoLayout? Auto { get; private set; }
        public LibraryData Data { get; private set; } = new LibraryData();
        public LibraryTree? Library { get; private set; }
        public LibraryTree? Original { get; private set; }
        public LibraryTree? Tree => Options.OriginalView ? Original : Library;
        public SearchIndex? Search { get; private set; }
        public bool Loading => Library == null;
        public string LoadInfo { get; private set; } = "";
        public string LoadingText { get; private set; } = "Waiting for Studio's animation list…";
        private volatile LoadResult? _loaded;
        private bool _loadStarted;

        // ---- names, tags, history
        public readonly NameResolver Names;
        public AnimTagStore Tags { get; private set; }
        public TagCategories TagCats { get; private set; }
        public readonly AnimHistory History;
        public AnimStash Stash { get; private set; }
        private readonly List<string> _recent = new List<string>();
        public IReadOnlyList<string> Recent => _recent;

        // ---- view
        public ViewKind View = ViewKind.Node;
        public string Query { get; private set; } = "";
        public SearchResult? SearchHits { get; private set; }
        public List<Entry> Entries { get; private set; } = new List<Entry>();
        public int ViewVersion { get; private set; }
        public int TreeVersion { get; private set; }

        // ---- selection (entry keys: anim key or card id)
        public readonly HashSet<string> Selected = new HashSet<string>(StringComparer.Ordinal);
        public string? Anchor;

        // ---- characters
        private readonly List<OCIChar> _selectedChars = new List<OCIChar>();
        public IReadOnlyList<OCIChar> SelectedChars => _selectedChars;
        public readonly List<OciDicKeyPair> SceneChars = new List<OciDicKeyPair>();
        private float _nextCharRefresh;
        private string _applySelectionKey = "";
        private readonly Dictionary<string, int> _roundRobin = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<int, float> _speedBeforePause = new Dictionary<int, float>();

        // ---- saving
        private float _saveLibraryAt = -1f, _saveTagsAt = -1f, _saveHistoryAt = -1f, _saveRecentAt = -1f, _rebuildNamesAt = -1f;

        public string LastMessage { get; private set; } = "";
        public float LastMessageAt { get; private set; } = -100f;
        public string? ImportNote { get; private set; }

        public AnimController(AnimBrowserWindow w)
        {
            W = w;
            Options = NextOptions.FromJson(ReadText(OptionsPath));
            var cache = new TranslationCache(TranslationsPath);
            cache.Load();
            Names = new NameResolver(cache, id => Data.Renames.TryGetValue(id, out var n) ? n : null) { ShowTranslated = Options.ShowTranslated };
            Names.Live = src => StudioAutoTranslation.IsAvailable ? StudioAutoTranslation.Resolve(src) : null;
            Names.Learned += () => _rebuildNamesAt = Time.realtimeSinceStartup + 1.5f;
            StudioAutoTranslation.TranslationsUpdated += () => _rebuildNamesAt = Time.realtimeSinceStartup + 1.5f;
            Tags = AnimTagStore.Parse(ReadText(TagsPath), ReadText(FavoritesPath));
            Tags.Changed += () => { _saveTagsAt = Time.realtimeSinceStartup + 2f; ViewVersion++; };
            string? cats = ReadText(TagCategoriesPath);
            TagCats = cats != null ? TagCategories.Parse(cats) : TagCategories.Seed(Tags.AllTags);
            History = AnimHistory.FromJson(HistoryStore.Load(Path.Combine(ConfigDir, HistoryStore.HistoryFile)));
            History.Trim(HistoryMax);
            History.Changed += () => _saveHistoryAt = Time.realtimeSinceStartup + 3f;
            Stash = AnimStash.FromJson(HistoryStore.Load(Path.Combine(ConfigDir, HistoryStore.StashFile)));
            foreach (var line in (ReadText(RecentPath) ?? "").Split('\n'))
                if (line.Trim().Length > 0) _recent.Add(line.Trim());
            CharacterConfig.ReloadFromDisk();
        }

        public static int HistoryMax => AnimBrowserConfig.HistoryMaxEntries?.Value ?? 200;

        internal static string? ReadText(string path)
        {
            try
            {
                if (File.Exists(path)) return File.ReadAllText(path, Encoding.UTF8);
                // a save interrupted between writing the temp file and putting it in place
                string tmp = path + ".tmp";
                if (!File.Exists(tmp)) return null;
                SandboxServices.Log.LogWarning("AnimBrowser: " + Path.GetFileName(path) + " was missing; using the unfinished save " + Path.GetFileName(tmp));
                return File.ReadAllText(tmp, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: could not read " + Path.GetFileName(path) + ": " + ex.Message);
                return null;
            }
        }

        internal static void WriteText(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                ReplaceWith(tmp, path);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: could not save " + Path.GetFileName(path) + ": " + ex.Message);
            }
        }

        /// <summary>Puts <paramref name="tmp"/> in place of <paramref name="path"/> without a moment in which neither exists.</summary>
        internal static void ReplaceWith(string tmp, string path)
        {
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        /// <summary>Moves an unreadable file aside (…bad-yyyyMMdd-HHmmss) so it is never saved over.</summary>
        internal static string? KeepAside(string path)
        {
            try
            {
                string bad = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                File.Move(path, bad);
                return Path.GetFileName(bad);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: could not move " + Path.GetFileName(path) + " aside: " + ex.Message);
                return null;
            }
        }

        public void Message(string text, bool warn = false)
        {
            LastMessage = text;
            LastMessageAt = Time.realtimeSinceStartup;
            if (warn) SandboxServices.Log.LogWarning("AnimBrowser: " + text);
            else SandboxServices.Log.LogMessage("AnimBrowser: " + text);
        }

        // ------------------------------------------------------------------ lifecycle

        /// <summary>Main-thread tick (from the window's Update).</summary>
        public void Tick(bool visible)
        {
            float now = Time.realtimeSinceStartup;
            if (!_loadStarted && StudioCatalogReader.IsReady) StartLoad();
            CapturePreviewTick(now);
            var done = _loaded;
            if (done != null)
            {
                _loaded = null;
                FinishLoad(done);
            }
            if (visible && now >= _nextCharRefresh)
            {
                _nextCharRefresh = now + 0.25f;
                RefreshCharacters();
            }
            if (_saveLibraryAt > 0 && now >= _saveLibraryAt) SaveLibraryNow();
            if (_saveTagsAt > 0 && now >= _saveTagsAt) SaveTagsNow();
            if (_saveRecentAt > 0 && now >= _saveRecentAt) SaveRecentNow();
            if (_saveHistoryAt > 0 && now >= _saveHistoryAt) SaveHistoryNow();
            if (_rebuildNamesAt > 0 && now >= _rebuildNamesAt)
            {
                _rebuildNamesAt = -1f;
                Names.Cache?.SaveIfDirty();
                if (Library != null) Rebuild(keepView: true);
            }
        }

        public void FlushSaves()
        {
            if (_saveLibraryAt > 0) SaveLibraryNow();
            if (_saveTagsAt > 0) SaveTagsNow();
            if (_saveRecentAt > 0) SaveRecentNow();
            if (_saveHistoryAt > 0) SaveHistoryNow();
            Names.Cache?.SaveIfDirty();
            SaveOptions();
        }

        public void SaveOptions() => WriteText(OptionsPath, Options.ToJson());

        private void SaveLibraryNow()
        {
            _saveLibraryAt = -1f;
            WriteText(LibraryPath, Data.ToJson());
        }

        private void SaveTagsNow()
        {
            _saveTagsAt = -1f;
            WriteText(TagsPath, Tags.SerializeTags());
            WriteText(FavoritesPath, Tags.SerializeFavorites());
            WriteText(TagCategoriesPath, TagCats.Serialize());
        }

        public void TagCategoriesChanged() => _saveTagsAt = Time.realtimeSinceStartup + 2f;

        private void SaveRecentNow()
        {
            _saveRecentAt = -1f;
            WriteText(RecentPath, string.Join("\n", _recent.ToArray()));
        }

        private void SaveHistoryNow()
        {
            _saveHistoryAt = -1f;
            try
            {
                HistoryStore.Save(Path.Combine(ConfigDir, HistoryStore.HistoryFile), History.ToJson());
                HistoryStore.Save(Path.Combine(ConfigDir, HistoryStore.StashFile), Stash.ToJson());
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: could not save the history: " + ex.Message);
            }
        }

        public void StashChanged() => _saveHistoryAt = Time.realtimeSinceStartup + 1f;

        // ------------------------------------------------------------------ loading (catalog → auto order → library)

        private sealed class LoadResult
        {
            public CatalogSnapshot Snapshot = null!;
            public AutoLayout Auto = null!;
            public LibraryData Data = null!;
            public string? ImportNote;
            public bool Imported;
            public Exception? Error;
            public long AutoMs;
            public bool FromLegacy;
            public string? Broken;
        }

        /// <summary>True while "Reload catalog" runs (the old library stays shown until the new one is ready).</summary>
        public bool Reloading { get; private set; }

        /// <summary>Reads Studio's animation list again and rebuilds the library (your changes are saved first and kept).</summary>
        public void ReloadCatalog()
        {
            if (Loading || Reloading || SmartCaptureActive) return;
            if (!StudioCatalogReader.IsReady) { Message("Studio's animation list is not ready."); return; }
            SaveLibraryNow();
            Reloading = true;
            _reloadOldCount = Snapshot?.Anims.Count ?? 0;
            Message("Reloading the catalog…");
            StartLoad();
        }

        private int _reloadOldCount;

        private void StartLoad()
        {
            _loadStarted = true;
            CatalogSnapshot snap;
            try
            {
                snap = StudioCatalogReader.Read();
            }
            catch (Exception ex)
            {
                LoadingText = "Studio's animation list could not be read (see the log).";
                SandboxServices.Log.LogError("AnimBrowser: reading the catalog failed: " + ex);
                if (Reloading) Message(LoadingText, true);
                Reloading = false;
                return;
            }
            LoadingText = "Sorting " + snap.Anims.Count.ToString("N0") + " animations…";
            string? libJson = ReadText(LibraryPath);
            string? brokenNote = null;
            if (libJson != null && !LibraryData.TryFromJson(libJson, out _))
            {
                string? aside = File.Exists(LibraryPath) ? KeepAside(LibraryPath) : null;
                brokenNote = "anim_library.json could not be read" + (aside != null ? " and was kept as " + aside : "") + "; starting from your v1 groupings / the automatic order.";
                SandboxServices.Log.LogError("AnimBrowser: " + brokenNote);
                libJson = null;
            }
            string? legacy = libJson == null ? ReadText(LegacyGroupsPath) : null;
            string? legacyOptions = libJson == null ? ReadText(LegacyOptionsPath) : null;
            var th = new Thread(() =>
            {
                var r = new LoadResult { Snapshot = snap };
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    r.Auto = AutoOrganizer.Run(snap);
                    r.AutoMs = sw.ElapsedMilliseconds;
                    if (libJson != null) r.Data = LibraryData.FromJson(libJson);
                    else if (legacy != null)
                    {
                        var imp = LegacyImport.Run(legacy, snap, r.Auto);
                        r.Data = imp.Data;
                        r.Imported = true;
                        r.FromLegacy = true;
                        r.ImportNote = "Your v1 groupings were taken over. " + string.Join(" ", imp.Notes.ToArray());
                    }
                    else r.Data = new LibraryData();
                    if (libJson == null)
                    {
                        // a new library: v1's "hide animations Studio does not list" (on by default in v1)
                        r.Data.HideNonStudio = LegacyImport.HideNonStudioFromOptions(legacyOptions);
                        r.Imported = true;
                        r.ImportNote ??= "A new library was started.";
                    }
                    if (brokenNote != null)
                    {
                        r.Broken = brokenNote;
                        r.ImportNote = brokenNote + " " + r.ImportNote;
                    }
                }
                catch (Exception ex)
                {
                    r.Error = ex;
                }
                _loaded = r;
            }) { IsBackground = true, Name = "AnimBrowser load" };
            th.Start();
        }

        private void FinishLoad(LoadResult r)
        {
            bool reload = Reloading;
            Reloading = false;
            if (r.Error != null)
            {
                LoadingText = "Sorting the animations failed (see the log).";
                SandboxServices.Log.LogError("AnimBrowser: " + r.Error);
                if (reload) Message(LoadingText, true);
                return;
            }
            Snapshot = r.Snapshot;
            Auto = r.Auto;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            SetData(r.Data);
            LoadInfo = r.Snapshot.Anims.Count + " anims · auto organizer " + r.AutoMs + " ms (worker) · tree build " + sw.ElapsedMilliseconds + " ms (main)";
            SandboxServices.Log.LogInfo("AnimBrowser: " + LoadInfo);
            if (r.Imported)
            {
                ImportNote = r.ImportNote;
                SaveLibraryNow();
                if (r.Broken != null) Message(r.Broken, true);
                else if (r.FromLegacy) Message("Your v1 groupings were taken over (details in the Selection tab).");
            }
            if (reload)
            {
                ThumbPaths.Rescan();
                W.Gallery.ForgetThumbs();
                Rebuild();
                int diff = Snapshot.Anims.Count - _reloadOldCount;
                Message("Catalog reloaded: " + Snapshot.Anims.Count.ToString("N0") + " animations" +
                        (diff == 0 ? " (unchanged)." : " (" + (diff > 0 ? "+" : "") + diff + ")."));
                return;
            }
            Rebuild(keepView: false);
            if (Library != null && Library.Find(Options.SelectedNode) is { } n) SelectNode(n);
            else if (Library != null && Library.Root.Children.Count > 0) SelectNode(Library.Root.Children[0]);
            SandboxServices.Log.LogInfo("AnimBrowser: " + Snapshot.Anims.Count + " animations, " + Library!.Cards.Count + " cards, "
                                        + Auto.Pairs.Count + " group pairs, " + Auto.CategorySets.Count + " role sets.");
        }

        private void SetData(LibraryData d)
        {
            Data = d;
            Data.Changed += () => _saveLibraryAt = Time.realtimeSinceStartup + 1.5f;
        }

        /// <summary>Takes over the organize view's draft (spec §6.4: one write, one rebuild).</summary>
        public void CommitLibrary(LibraryData draft)
        {
            SetData(draft);
            SaveLibraryNow();
            Rebuild();
        }

        /// <summary>Rebuilds tree, original view and search after a change of the user layer, names or translations.</summary>
        public void Rebuild(bool keepView = true)
        {
            if (Snapshot == null || Auto == null) return;
            string? sel = SelectedNode?.Id;
            Names.ShowTranslated = Options.ShowTranslated;
            Library = LibraryBuilder.Build(Snapshot, Auto, Data, Names.Display);
            Original = LibraryBuilder.BuildOriginal(Snapshot, Library, Names.Display);
            Search = SearchIndex.Build(Snapshot, Library, Names);
            TreeVersion++;
            var tree = Tree!;
            SelectedNode = sel != null ? tree.Find(sel) : null;
            if (SelectedNode == null && keepView && sel != null)
            {
                // a node that was merged away: show where its first category went
                SelectedNode = tree.Root.Children.FirstOrDefault();
            }
            if (Query.Length > 0) SearchHits = Search.Query(Query);
            RefreshEntries();
        }

        // ------------------------------------------------------------------ view

        public LibraryNode? SelectedNode { get; private set; }

        public void SelectNode(LibraryNode? n)
        {
            View = ViewKind.Node;
            SelectedNode = n;
            if (n != null)
            {
                Options.SelectedNode = n.Id;
                for (var p = n.Parent; p != null; p = p.Parent) Options.Expanded.Add(p.Id);
            }
            RefreshEntries();
        }

        public void ShowView(ViewKind v)
        {
            View = v;
            RefreshEntries();
        }

        /// <summary>Folder that was open when a search started: the search shows every folder ("All animations") and
        /// clearing it goes back here, unless another folder was picked meanwhile.</summary>
        private string? _nodeBeforeSearch;

        public void SetQuery(string q)
        {
            q = q ?? "";
            if (q == Query) return;
            bool wasSearching = Query.Trim().Length > 0, searching = q.Trim().Length > 0;
            Query = q;
            SearchHits = searching && Search != null ? Search.Query(q) : null;
            var tree = Tree;
            if (tree != null && View == ViewKind.Node && searching && !wasSearching)
            {
                _nodeBeforeSearch = SelectedNode?.Id;
                if (SelectedNode != tree.Root) SelectedNode = tree.Root;
            }
            else if (tree != null && !searching && wasSearching)
            {
                if (View == ViewKind.Node && SelectedNode == tree.Root && _nodeBeforeSearch != null && tree.Find(_nodeBeforeSearch) is { } back)
                    SelectedNode = back;
                _nodeBeforeSearch = null;
            }
            RefreshEntries();
        }

        public void SetSort(SortMode m)
        {
            Options.Sort = (int)m;
            SaveOptions();
            RefreshEntries();
        }

        public void SetOriginalView(bool on)
        {
            if (Options.OriginalView == on) return;
            Options.OriginalView = on;
            SaveOptions();
            var tree = Tree;
            SelectedNode = tree == null ? null : (SelectedNode != null ? MapNode(SelectedNode, tree) : tree.Root.Children.FirstOrDefault());
            TreeVersion++;
            RefreshEntries();
        }

        /// <summary>Same place in the other view: the node holding the first category of this one.</summary>
        private static LibraryNode? MapNode(LibraryNode n, LibraryTree to)
        {
            if (to.Find(n.Id) is { } same) return same;
            var cat = n.Cats.FirstOrDefault();
            if (cat == null)
                for (var c = n; c != null && cat == null; c = c.Children.FirstOrDefault()) cat = c.Cats.FirstOrDefault();
            return cat == null ? to.Root.Children.FirstOrDefault() : to.NodeOfCategory(cat.Group, cat.Id);
        }

        public void SetShowTranslated(bool on)
        {
            Options.ShowTranslated = on;
            SaveOptions();
            Rebuild();
        }

        private long RecentStamp(AnimRef r)
        {
            int i = _recent.IndexOf(r.Key);
            return i < 0 ? 0 : 100000 - i;
        }

        public void RefreshEntries()
        {
            var tree = Tree;
            var list = new List<Entry>();
            if (tree != null)
            {
                var mode = (SortMode)Options.Sort;
                switch (View)
                {
                    case ViewKind.Favorites:
                        list = AllEntries(tree).Where(e => IsFavorite(e)).ToList();
                        list = Sorting.Sort(list, mode, tree.EntryName, RecentStamp);
                        break;
                    case ViewKind.Recent:
                        var byKey = AllEntries(tree).ToDictionary(e => e.Key, StringComparer.Ordinal);
                        foreach (var k in _recent)
                        {
                            if (byKey.TryGetValue(k, out var e)) list.Add(e);
                            else if (AnimRef.TryParse(k, out var r) && tree.CardOf.TryGetValue(r, out var c) && byKey.TryGetValue(c.Id, out var ce) && !list.Contains(ce)) list.Add(ce);
                        }
                        break;
                    default:
                        var node = SelectedNode ?? tree.Root;
                        list = tree.EntriesOf(node, mode, RecentStamp);
                        break;
                }
                if (SearchHits != null)
                {
                    var hits = new HashSet<AnimRef>(SearchHits.Anims);
                    list = list.Where(e => e.Card != null ? e.Card.Members.Any(m => hits.Contains(m.Ref)) : hits.Contains(e.Single!.Value)).ToList();
                }
                list = ApplyTagFilter(list);
            }
            Entries = list;
            ViewVersion++;
        }

        private List<Entry>? _allEntries;
        private int _allEntriesVersion = -1;

        /// <summary>Every tile of the library once (for favourites, recent and lookups by key).</summary>
        public List<Entry> AllEntries(LibraryTree tree)
        {
            if (_allEntries != null && _allEntriesVersion == TreeVersion) return _allEntries;
            _allEntries = tree.EntriesOf(tree.Root, SortMode.Mod, null);
            _allEntriesVersion = TreeVersion;
            return _allEntries;
        }

        public Entry? EntryByKey(string key)
        {
            var tree = Tree;
            if (tree == null) return null;
            foreach (var e in Entries) if (e.Key == key) return e;
            foreach (var e in AllEntries(tree)) if (e.Key == key) return e;
            return null;
        }

        public string NameOf(Entry e) => Tree?.EntryName(e) ?? e.Key;

        public bool IsFavorite(Entry e) => Tags.IsFavorite(e.Key);

        public void ToggleFavorite(Entry e) => Tags.SetFavorite(e.Key, !Tags.IsFavorite(e.Key));

        /// <summary>"Group › Category" of an animation in the current view.</summary>
        public string PathOf(AnimRef r)
        {
            var tree = Tree;
            var node = tree?.NodeOfCategory(r.Group, r.Category);
            if (node == null) return "";
            var parts = new List<string>();
            for (var p = node; p != null && p.Kind != NodeKind.Root; p = p.Parent) parts.Insert(0, p.Name);
            return string.Join(" › ", parts.ToArray());
        }

        // ------------------------------------------------------------------ characters

        internal void RefreshCharacters()
        {
            _selectedChars.Clear();
            try
            {
                foreach (var c in StudioCharacterSelection.GetSelectedCharacters()) StudioCharacterSelection.AddUnique(_selectedChars, c);
                SceneChars.Clear();
                SceneChars.AddRange(StudioCharacterSelection.GetSceneCharacters());
            }
            catch (Exception) { /* Studio not ready */ }
        }

        public static string CharKey(OCIChar oci)
        {
            string name = StudioCharacterSelection.GetDisplayName(oci);
            return StudioCharacterSelection.TryGetDicKey(oci, out int k) ? name + "#" + k : name;
        }

        public float SpeedBeforePause(OCIChar oci) =>
            StudioCharacterSelection.TryGetDicKey(oci, out int k) && _speedBeforePause.TryGetValue(k, out float s) ? s : 1f;

        public void RememberSpeed(OCIChar oci, float speed)
        {
            if (speed > 0f && StudioCharacterSelection.TryGetDicKey(oci, out int k)) _speedBeforePause[k] = speed;
        }

        /// <summary>Records the current state of characters after an action (undo/redo, spec §7.4).</summary>
        public void Record(IEnumerable<OCIChar> chars, string label, string? cardId = null)
        {
            foreach (var oci in chars)
            {
                if (oci == null) continue;
                var s = Playback.Read(oci, SpeedBeforePause(oci));
                s.CardId = cardId;
                History.Push(CharKey(oci), s, label);
            }
        }

        // ------------------------------------------------------------------ apply

        /// <summary>Puts an entry on the selected characters: a single animation on all of them, a card by roles.</summary>
        public void Apply(Entry e, Phase? phase = null)
        {
            // hotkeys apply with the window closed: always the current Studio selection and priority list (as v1)
            RefreshCharacters();
            CharacterConfig.ReloadFromDisk();
            if (_selectedChars.Count == 0)
            {
                Message("Select one or more characters in Studio first.");
                return;
            }
            var chars = _selectedChars.ToList();
            if (e.Card == null)
            {
                EnsureRecorded(chars);
                Playback.Apply(e.Single!.Value, chars);
                Record(chars, "Apply");
                Used(e.Key);
                return;
            }
            string selKey = string.Join(",", chars.Select(c => StudioCharacterSelection.TryGetDicKey(c, out int k) ? k.ToString() : "?").OrderBy(x => x).ToArray());
            if (selKey != _applySelectionKey)
            {
                _applySelectionKey = selKey;
                _roundRobin.Clear();
            }
            Phase want = phase ?? RoleAssign.DefaultPhase(e.Card);
            string rrKey = e.Card.Id + "|" + (int)want;
            _roundRobin.TryGetValue(rrKey, out int offset);
            var plan = AssignFor(e.Card, want, chars, offset);
            _roundRobin[rrKey] = offset + 1;
            if (plan.Count == 0)
            {
                Message("No selected character fits the roles of this card.");
                return;
            }
            var touched = plan.Select(p => p.Char).Distinct().ToList();
            EnsureRecorded(touched);
            foreach (var (c, anim) in plan) Playback.Apply(anim, c);
            Record(touched, "Apply card", e.Card.Id);
            Used(e.Key);
        }

        /// <summary>One member of a card on the character that fits its role (v1 ApplyGroupMember).</summary>
        public void ApplyMember(CardMember m)
        {
            RefreshCharacters();
            CharacterConfig.ReloadFromDisk();
            if (_selectedChars.Count == 0)
            {
                Message("Select one or more characters in Studio first.");
                return;
            }
            var chars = _selectedChars.ToList();
            var females = CharacterRoles.Of(CharacterConfig, chars, true);
            var males = CharacterRoles.Of(CharacterConfig, chars, false);
            var anyone = CharacterRoles.Of(CharacterConfig, chars, null);
            var all = anyone.Union(females).Union(males).ToList();
            List<int> Ids(List<OCIChar> l) => l.Select(c => all.IndexOf(c)).ToList();
            var targets = RoleAssign.MemberTargets(m, Ids(females), Ids(males), Ids(anyone)).Select(i => all[i]).ToList();
            if (targets.Count == 0) return;
            EnsureRecorded(targets);
            Playback.Apply(m.Ref, targets);
            Record(targets, "Apply");
            Used(m.Ref.Key);
        }

        /// <summary>Changes a card. The change is made on the stored card, so members whose mod is missing now stay; an
        /// automatic card becomes the user's own card and takes its tags, star and captured picture along.</summary>
        public void EditCard(CardData effective, Action<CardData> change)
        {
            var tree = Library;
            if (tree == null) return;
            bool own = tree.IsUserCard(effective);
            var copy = effective.Clone();
            if (!own)
            {
                copy.Id = "";
                if (Data.Renames.TryGetValue(effective.Id, out var rn)) copy.Name = rn;
            }
            change(copy);
            if (copy.Members.Count < 2) return;
            var stored = own ? Data.Cards.FirstOrDefault(c => c.Id == effective.Id) : null;
            var result = CardData.WithAbsentMembers(copy, stored, r => Snapshot?.Find(r) != null);
            Edit(d =>
            {
                if (!own) d.Reject(effective.Id);
                d.AddCard(result);
                return true;
            });
            if (!own) MoveEntryKey(effective.Id, result.Id);
            Selected.Clear();
            Selected.Add(result.Id);
            Anchor = result.Id;
        }

        /// <summary>Tags, star and own captured picture follow an entry whose key changes.</summary>
        private void MoveEntryKey(string from, string to)
        {
            Tags.MoveKey(from, to);
            try
            {
                string src = Path.Combine(ThumbPaths.NewDir, ThumbPaths.Safe(from) + ".png");
                string dst = Path.Combine(ThumbPaths.NewDir, ThumbPaths.Safe(to) + ".png");
                if (File.Exists(src) && !File.Exists(dst))
                {
                    File.Copy(src, dst);
                    ThumbPaths.Added(dst);
                    W.Gallery.ForgetThumbs();
                }
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: could not carry the picture over to the edited card: " + ex.Message);
            }
        }

        /// <summary>Which of <paramref name="chars"/> gets which animation of the card (roles + priority list).</summary>
        internal List<(OCIChar Char, AnimRef Anim)> AssignFor(CardData card, Phase? phase, List<OCIChar> chars, int offset)
        {
            var females = CharacterRoles.Of(CharacterConfig, chars, true);
            var males = CharacterRoles.Of(CharacterConfig, chars, false);
            var anyone = CharacterRoles.Of(CharacterConfig, chars, null);
            var ids = new Dictionary<OCIChar, int>();
            var byId = new List<OCIChar>();
            int Id(OCIChar c)
            {
                if (!ids.TryGetValue(c, out int i)) { i = byId.Count; ids[c] = i; byId.Add(c); }
                return i;
            }
            var plan = RoleAssign.Assign(card, phase, females.Select(Id).ToList(), males.Select(Id).ToList(), anyone.Select(Id).ToList(), offset);
            return plan.Select(p => (byId[p.Char], p.Anim)).ToList();
        }

        /// <summary>The first action on a character records its state before it, so undo can go back to it.</summary>
        private void EnsureRecorded(IEnumerable<OCIChar> chars)
        {
            foreach (var c in chars)
                if (History.CursorOf(CharKey(c)) < 0)
                    History.Push(CharKey(c), Playback.Read(c, SpeedBeforePause(c)), "Before");
        }

        private void Used(string key)
        {
            _recent.Remove(key);
            _recent.Insert(0, key);
            if (_recent.Count > 200) _recent.RemoveRange(200, _recent.Count - 200);
            _saveRecentAt = Time.realtimeSinceStartup + 3f;
            if (View == ViewKind.Recent || (SortMode)Options.Sort == SortMode.Recent) RefreshEntries();
        }

        public bool CanUndo => _selectedChars.Any(c => History.CanUndo(CharKey(c)));
        public bool CanRedo => _selectedChars.Any(c => History.CanRedo(CharKey(c)));

        public void Undo()
        {
            RefreshCharacters();
            foreach (var c in _selectedChars)
                if (History.Undo(CharKey(c)) is { } s) Playback.Restore(c, s);
        }

        public void Redo()
        {
            RefreshCharacters();
            foreach (var c in _selectedChars)
                if (History.Redo(CharKey(c)) is { } s) Playback.Restore(c, s);
        }

        // ------------------------------------------------------------------ library edits (spec §6.3)

        /// <summary>Applies an edit to the user layer and rebuilds; false + message when it was refused.</summary>
        public bool Edit(Func<LibraryData, bool> op, string? refusal = null)
        {
            bool ok;
            try { ok = op(Data); }
            catch (Exception ex)
            {
                Message("That did not work: " + ex.Message, true);
                return false;
            }
            if (!ok)
            {
                if (refusal != null) Message(refusal);
                return false;
            }
            Rebuild();
            return true;
        }
    }
}
