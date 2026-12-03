# Anim Browser Next Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rebuild the Anim Browser as a standalone repo with the Pose Browser's UI shell, an automatic + user-editable library tree, mod-order sorting, tags/favourites/search, consistent translations, FK/IK controls, history/stash and Smart Capture.

**Architecture:** Approach A of the spec. Pose Browser shell (Kit/Layout/Style, Core, capture, handbook, update check) is copied and renamed to the `HS2SandboxPlugin.AnimBrowserNext` namespace. Everything that decides structure (catalog snapshot, auto-organizer, library builder, legacy import, sorting, search, tags, history) is engine-free in `src/AnimBrowser/Model` and unit-tested against a real catalog dump. Studio-facing code (catalog reader, playback, FK/IK, capture) lives in `Integration`; the old Anim Browser's playback/preview/role-apply code is kept in `src/AnimBrowser/Legacy`.

**Tech Stack:** C# (LangVersion latest), net472, BepInEx 5.4.21, Harmony, KKAPI/HS2API/AIAPI, Unity IMGUI, xunit tests (net472, no game assemblies).

**Spec:** `docs/superpowers/specs/2026-12-03-animbrowser-next-design.md`

## Global Constraints

- Targets HS2, AI, KKS only (no KK, no net35). `#if HS2 / AI / KKS` for game specifics.
- DLL names `HS2Sandbox.AnimBrowser.dll`, `AISandbox.AnimBrowser.dll`, `KKSSandbox.AnimBrowser.dll`; GUIDs `com.hs2.sandbox.animbrowser`, `com.ai.sandbox.animbrowser`, `com.kks.sandbox.animbrowser`; version `2.0.0` in `src/AnimBrowser/AnimBrowserVersionInfo.cs` (also the DLL file version).
- Data dir `BepInEx/config/com.hs2.sandbox/`. `anim_browser_groups.json`, `anim_browser_options.json` are read-only. `studio_character_priority.json` shared as before. New files: `anim_library.json`, `anim_tags.tsv`, `anim_tag_categories.tsv`, `anim_favorites.tsv`, `anim_name_translations.tsv`, `anim_browser_history.v1.gz`, `anim_stash.json`, `anim_library_auto.cache`, `anim_browser_next_options.json`.
- Thumbnails stay in `UserData/com.hs2.sandbox/anim_thumbnails`, key = existing `ThumbnailKey` scheme.
- Every raw category appears exactly once in the Library view; every animation is reachable in Library and Original view.
- Hotkeys: Configuration Manager, no default binding for new ones.
- UI text English. Repo `H:/Dateien/Dokumente/Repos/AnimBrowser`, GitHub `SuitIThub/AnimBrowser` (private).
- Idle cost of the window not above the Pose Browser's; catalog analysis off the main thread.

## Review Focus

1. Mods removed/added between sessions: references to missing anims must survive in `anim_library.json` and reappear; new anims must land somewhere (auto place). → test `Builder_MissingRefsKeptAndNewAnimsPlaced` (Task 5).
2. Legacy file with rules pointing at groups that no longer exist / malformed entries: import must not throw, must log and skip. → test `LegacyImport_SkipsUnknownAndMalformed` (Task 6).
3. Translator returning the source text or garbage: never cached. → copied `TranslationCacheTests` (Task 7).
4. Nested folders with a cycle (folder moved into its own child) must be refused. → test `Library_MoveFolderIntoDescendant_Refused` (Task 5).
5. Applying a card when the selection has fewer/more characters than roles, or no character of a gender: must behave like v1.4 (round robin, unknown to all). Kept code path, verified in the in-game run (Task 10).

---

### Task 1: Standalone repo scaffold

**Files:**
- Create: `Directory.Build.props`, `targets/{HS2,AI,KKS}/Directory.Build.props`, `targets/*/AnimBrowser/*.csproj`, `targets/*/AnimBrowser/Plugin.cs`, `AnimBrowser.sln`, `build.ps1`, `nuget.config`, `.gitignore`, `.github/workflows/build.yml`, `README.md`, `LICENSE`, `tests/AnimBrowser.Tests/AnimBrowser.Tests.csproj`, `tests/AnimBrowser.Tests/SmokeTests.cs`
- Copy from PoseBrowser: `src/Core/**`, `src/AnimBrowser/Layout/**`, `src/AnimBrowser/Ui/Kit/**`, `src/AnimBrowser/Ui/Style/**`, `src/AnimBrowser/Model/MiniJson.cs`, assets icon atlas (`ab-icons.png/json` = copy of `pb-icons`).
- Move: old `src/AnimBrowser/*.cs` that are kept → `src/AnimBrowser/Legacy/` (playback, capabilities, preview*, clip loader, catalog resolve/path, heuristics/detector, group models, version info stays at root). Delete old window/display/store/merge files.

- [ ] Version 2.0.0, namespace rename `PoseBrowserNext` → `AnimBrowserNext` in copied files, MSBuild version-from-source target reads `AnimBrowserVersionInfo.cs`.
- [ ] Plugin.cs registers config, SandboxGUI, an empty `AnimBrowserWindow` (title "Anims"), toolbar toggle with `anim-icon.png`.
- [ ] `./build.ps1` builds 3 DLLs and runs tests → PASS. Commit `chore: standalone Anim Browser repository`.

### Task 2: Catalog snapshot + dump

**Files:** Create `src/AnimBrowser/Model/Catalog/CatalogSnapshot.cs`, `src/AnimBrowser/Integration/StudioCatalogReader.cs`, `src/AnimBrowser/Integration/DevJob.cs`; Test `tests/AnimBrowser.Tests/CatalogSnapshotTests.cs`

**Interfaces (Produces):**
- `readonly struct AnimRef(int Group, int Category, int No)` with `Key` "g/c/n", `TryParse` (moved from legacy `AnimCatalogRef`, alias kept).
- `sealed class CatGroup { int Id; string Name; int Sort; int Order; }`, `CatCategory { int Group; int Id; string Name; int Sort; int Order; }`, `CatAnim { AnimRef Ref; string Name; int Sort; int Order; bool MainGame; bool StudioListed; }`
- `sealed class CatalogSnapshot { List<CatGroup> Groups; List<CatCategory> Categories; List<CatAnim> Anims; string Signature; CatAnim? Find(AnimRef); IEnumerable<CatCategory> CategoriesOf(int group); IEnumerable<CatAnim> AnimsOf(int group,int cat); string ToTsv(); static CatalogSnapshot FromTsv(string) }` — `Order` = enumeration index in Studio's dictionaries (= list file order), `Signature` = hash of all refs.
- `StudioCatalogReader.Read() : CatalogSnapshot` (main thread, reads `Info.dicAnimeLoadInfo`, `dicAGroupCategory`, group/category `sort` when present).
- DevJob: if `BepInEx/config/AnimBrowser.devjob.txt` exists, executes its lines once the catalog is ready (`dump-catalog <path>`, `open`, `select-node <id>`, `quit`), writes `<path>.done`.

- [ ] Test `Snapshot_TsvRoundTrip` (names with tabs/newlines escaped, order preserved).
- [ ] Implement; run Studio once with `dump-catalog`, copy dump to `tests/AnimBrowser.Tests/Data/catalog_hs2.tsv`.
- [ ] Commit.

### Task 3: Auto organizer — group pairs and cross-group cards

**Files:** Create `src/AnimBrowser/Model/Library/AutoOrganizer.cs`, `.../GenderHints.cs`; Test `AutoOrganizerTests.cs`

**Interfaces (Produces):**
- `enum Gender { Unknown, Male, Female }`, `enum Phase { None, In, Loop, Out }` (engine-free copies used by Legacy via aliases).
- `sealed class AutoCard { string Id; string Name; List<CardMember> Members; }`, `CardMember { AnimRef Ref; Gender Gender; int Ordinal; Phase Phase; }`
- `sealed class AutoGroupPair { string Id /* "ap:<m>+<f>" */; int Male; int Female; double Overlap; }`
- `sealed class AutoLayout { List<AutoGroupPair> Pairs; List<AutoCategorySet> CategorySets; List<AutoCard> Cards; }`
- `static AutoLayout AutoOrganizer.Run(CatalogSnapshot s, Func<string,string> displayName, AutoOptions o)`; `AutoOptions { double PairOverlap = 0.8; }`
- Card id = `"auto:" + sorted member keys` (stable → rejections persist).

- [ ] Tests on the real dump: `Pairs_Finds_7_8_and_26_27` (assert pairs (7,8),(26,27) found), `Cards_PairBySameCategoryAndNo` (`7/201/0`+`8/201/0` one card, roles M/F), `Pairs_NoFalsePairWhenOverlapLow` (synthetic), `Phase_InLoopOut_FromNames` (via legacy heuristics).
- [ ] Implement: overlap = |shared (cat,no)| / min(count); gender from group-name hints (男/女/male/female/♂/♀, legacy `AnimGroupHeuristics`).
- [ ] Measure: ≥ 3,500 of the user's 3,832 cross-group legacy cards reproduced (test `Cards_ReproduceLegacyCrossGroup`, reads `Data/anim_browser_groups.json`).
- [ ] Commit.

### Task 4: Auto organizer — in-group role splits (second detector)

**Files:** Modify `AutoOrganizer.cs`, create `.../RoleSplitDetector.cs`; Test `RoleSplitDetectorTests.cs`

**Interfaces:** `sealed class AutoCategorySet { string Id /* "as:g:c1+c2.." */; int Group; List<(int Cat, Gender G, int Ordinal)> Roles; }`; `RoleSplitDetector.Detect(CatalogSnapshot, Func<string,string>, AutoOptions) : List<AutoCategorySet>`; cards for sets: same No across the set's categories (or same list order index when numbering differs).

- [ ] Tests on the real dump: `Weapons_Group15_Offset18` (15/32 ↔ 15/50), `TwoCategorySplit_Group9`, `MultiRole_Groups29_30` (3–5 roles), `Cards_ReproduceLegacyInGroup` (≥ 600 of 747 legacy in-group cards).
- [ ] Implement: candidate category sets inside a group whose anim counts match and whose names differ only by role words/numbers; fixed-offset detection for categories with identical counts; role gender from name hints, ordinal from order.
- [ ] Commit.

### Task 5: Library model and builder

**Files:** Create `src/AnimBrowser/Model/Library/LibraryData.cs`, `LibraryBuilder.cs`, `LibraryNode.cs`, `Sorting.cs`; Test `LibraryBuilderTests.cs`

**Interfaces (Produces):**
- `LibraryData` (persisted `anim_library.json`): `List<UserFolder> Folders` (`Id, Name, ParentId?, Order, List<string> Contents` — content ids: `g:<id>`, `c:<g>:<c>`, `ap:..`, `gv:<id>`, `cv:<id>`, `f:<id>`), `List<GroupUnion> GroupUnions` (`Id, Name, List<string> Sources /* g: or ap: */, List<string> PulledOut /* c:g:c */, List<List<string>> ExtraJoins`), `List<CategoryUnion> CategoryUnions` (`Id, Name, List<string> Sources`), `Dictionary<string,string> Renames` (node id or anim key/card id → name), `List<CardData> Cards`, `HashSet<string> Rejected` (auto pair/set/card ids), `HashSet<string> Confirmed`, `Dictionary<string,int> NodeOrder`, `bool HideNonStudio`. `ToJson()/FromJson()`.
- `LibraryNode { string Id; string Name; NodeKind Kind /* Folder, Group, Category, Auto */; List<LibraryNode> Children; List<AnimRef>? Anims /* categories only */; bool IsAuto; }`
- `LibraryTree LibraryBuilder.Build(CatalogSnapshot, AutoLayout, LibraryData, Func<string,string> displayName)` → `LibraryTree { LibraryNode Root; Dictionary<string,LibraryNode> ById; List<Entry> EntriesOf(string nodeId, SortMode) }`; `LibraryNode BuildOriginal(...)`.
- `Entry { CardData? Card; AnimRef? Single; int SortKey; }` — card position = first member.
- `SortMode { Mod, Name, Recent }`; mod order = group order, category order, anim `Sort` then `Order`.
- Edit ops on `LibraryData` (pure, return bool + reason): `CreateFolder`, `Move(contentId, folderId?)` (refuses cycles), `DeleteFolder` (contents back to auto place), `UniteGroups`, `UniteCategories`, `PullOut`, `Rename`, `Reject/Unreject`, `AddCard/RemoveCard`.

- [ ] Tests: `Builder_EachRawCategoryExactlyOnce` (real dump, empty data + random folder moves), `Builder_SingleChildLevelsCollapsed`, `Builder_SameNameCategoriesMergedInGroup`, `Library_MoveFolderIntoDescendant_Refused`, `Builder_MissingRefsKeptAndNewAnimsPlaced`, `Sort_ModOrder_FastSlowLoopAdjacent` (synthetic category in list order), `Card_UserOverridesAuto`, `Card_RejectedAutoNotShown`.
- [ ] Commit.

### Task 6: Legacy import

**Files:** Create `src/AnimBrowser/Model/Library/LegacyImport.cs`; copy user file to `tests/AnimBrowser.Tests/Data/anim_browser_groups.json`; Test `LegacyImportTests.cs`

**Interfaces:** `LegacyImportResult LegacyImport.Run(string legacyJson, CatalogSnapshot, AutoLayout) { LibraryData Data; List<string> Notes; }`.
- displayGroups identical to an auto card (same refs, same gender/ordinal/phase) → `Confirmed`; else → `Cards`. displayNames `category:g.c`/`group:g`/`anim:key`/merge node keys → Renames. treeMerges Kind=Group → GroupUnion (auto pairs inside become `ap:` sources), Kind=Category → CategoryUnion, bucket aliases → `ExtraJoins`, excluded sources → `PulledOut`.

- [ ] Tests: `LegacyImport_UserFile_NoThrow_CountsMatch` (cards confirmed + own = 4,637 minus refs missing from dump), `LegacyImport_SpecialH_IsOneNodeWith4Groups`, `LegacyImport_SkipsUnknownAndMalformed`, `LegacyImport_TreeEquivalent` (every legacy merged node name exists in the new tree with the same set of anim refs).
- [ ] Commit.

### Task 7: Names, translations, search

**Files:** Copy `TranslationCache.cs`, `Words.cs` (Suggest) → `Model/Text/`; create `Model/Text/NameResolver.cs`, `Model/Search/SearchIndex.cs`; Tests `TranslationCacheTests.cs` (copied), `SearchIndexTests.cs`

**Interfaces:** `NameResolver { string Display(string original); string ForNode(string id, string original); bool ShowTranslated; }` order rename > cache > live (callback) > original. `SearchIndex.Build(CatalogSnapshot, LibraryTree, NameResolver)`; `SearchResult Query(string text) { List<AnimRef> Anims; Dictionary<string,int> CountByNode; }` — matches translated, original, renamed, path.

- [ ] Tests: `Search_FindsByOriginalAndTranslated`, `Search_CountsPerNodeIncludingAncestors`.
- [ ] Commit.

### Task 8: Tags, favourites, filter, tag suggestions

**Files:** Copy `TagCategories.cs`, `FacetFilter.cs` → `Model/Tags/`; create `Model/Tags/AnimTagStore.cs` (tags + favourites TSV), `Model/Tags/TagSuggester.cs` + `Data/anim_tag_words.tsv`; Tests `AnimTagStoreTests.cs`, `TagSuggesterTests.cs`, copied `FacetFilterTests.cs` (adapted).

**Interfaces:** item key = anim key or card id. `AnimTagStore { IReadOnlyCollection<string> TagsOf(string key); void Add/Remove(string key,string tag); bool IsFavorite(string); void SetFavorite(string,bool); string SerializeTags(); string SerializeFavorites(); static Parse(...) }`. `TagSuggester.Suggest(IEnumerable<(string key,string name,string path)>) : List<TagSuggestion { string Tag; bool IsNew; List<string> Keys; string Reason; }>`.

- [ ] Tests: `Suggest_LoopIdleWalk_FromEnglishAndTranslatedNames`, `Tags_RoundTrip`, `Favorites_RoundTrip`.
- [ ] Commit.

### Task 9: History and stash model

**Files:** Create `Model/History/AnimState.cs`, `AnimHistory.cs`, `AnimStash.cs`, `HistoryStore.cs`; Test `AnimHistoryTests.cs`

**Interfaces:** `AnimState { AnimRef? Anim; float Speed; float Time; bool Paused; bool ForceLoop; bool Fk; bool Ik; string? CardId; }`; `AnimHistory { void Push(string charKey, AnimState s, string label); bool CanUndo(string); AnimState? Undo(string); AnimState? Redo(string); IReadOnlyList<HistoryEntry> Timeline(string); void Trim(int max); string ToJson(); static FromJson }` — consecutive speed/time-only changes within 1.5 s merge into one entry. Char key = character name (+ dicKey in session) as in Pose Browser. `AnimStash { List<StashEntry { string Name; AnimState State; bool Pinned; }> }`.

- [ ] Tests: `Undo_Redo_PerCharacter`, `SpeedChanges_Coalesce`, `Trim_KeepsNewest`, `Json_RoundTrip`.
- [ ] Commit.

### Task 10: Window, controller, tree column, gallery, selection inspector

**Files:** Create `Ui/AnimBrowserWindow.cs`, `Ui/Controller/AnimController*.cs`, `Ui/TreeColumn.cs`, `Ui/GalleryView.cs`, `Ui/Inspector.cs`, `Ui/InspectorSelection.cs`, `Ui/Thumbs/ThumbnailCache.cs` (copied, adapted to anim keys), `Integration/Playback.cs` (wraps `Legacy/AnimPlaybackService` + role apply ported from `AnimBrowserWindow.Grouping.cs:2034-2205`), `Model/NextOptions.cs`.

- [ ] Controller loads snapshot (reader on main thread, auto-organizer + builder on a worker thread, cached by `Signature` in `anim_library_auto.cache`), legacy import on first start (message in UI), saves `anim_library.json` debounced.
- [ ] Tree column: search, favourites/recent/tags shortcuts, Library|Original switch, nested nodes with counts during search.
- [ ] Gallery: justified rows, card tiles with role chips (m/f/m2…, in/loop/out), click = apply, Ctrl/Shift/checkbox = select, sort switch (Mod/Name/Recent), prev/next buttons, stick-figure hover preview (Legacy `AnimPreviewStage`).
- [ ] Inspector "Selection": thumbnail, name (rename), original name, path, tags, favourite, apply, card edit (roles), bundle selected into a card, dissolve card.
- [ ] In-game check (Task 18 harness): window opens, tree shows "Special H" with combined categories, a card applies m/f to two characters.
- [ ] Commit.

### Task 11: Controls tab (+ floating) with FK/IK, Chars tab

**Files:** Create `Ui/InspectorControls.cs`, `Ui/FloatingControls.cs`, `Integration/Kinematics.cs`, `Ui/InspectorChars.cs` (uses Core `StudioCharacterConfigPaneUi`).

**Interfaces:** `Kinematics.Get(OCIChar) : (bool fk, bool ik)`; `Kinematics.Set(OCIChar, bool fk, bool ik)` via `OCIChar.ActiveKinematicMode(OICharInfo.KinematicMode.FK/IK, bool, true)`.
- [ ] Port speed/pause/time/loop/restart/restart-all/show-items/proximity grouping from legacy `AnimBrowserWindow.Controls.cs`; FK, IK, FK+IK off buttons per character; state polled every 0.25 s.
- [ ] Commit.

### Task 12: History tab, stash, floating stash

**Files:** Create `Ui/InspectorHistory.cs`, `Ui/FloatingStash.cs`, `Integration/StateCapture.cs` (`AnimState Read(OCIChar)`, `Apply(OCIChar, AnimState)`).
- [ ] Push on apply / FK-IK change / coalesced speed-time change; undo/redo header buttons + hotkeys; ★ copies to stash; "remove after apply"; floating stash + hotkey; "Recent" node fed from history.
- [ ] Commit.

### Task 13: Organize view (centre column)

**Files:** Create `Ui/OrganizeView.cs`.
- [ ] Two panes (Original left with "→ lands in" hints, Library right), multi-select, drag to folder, buttons New folder / Unite / Pull out / Rename / Reject auto / Undo auto-reject, disabled buttons explain why. Edits go to a cloned `LibraryData`; Done = commit + one rebuild, Cancel = discard.
- [ ] Commit.

### Task 14: Tags UI and tag review

**Files:** Create `Ui/TagFilterSection.cs` (chips in left column), `Ui/TagReviewView.cs` (centre), inspector tag editing.
- [ ] Chips: click include, right-click exclude, counts; favourites-only toggle; tag categories dialog (copied from Pose Browser).
- [ ] Review view: one suggestion at a time with thumbnail grid, accept all / per item.
- [ ] Commit.

### Task 15: Smart Capture for animations + KKS manual capture

**Files:** Copy `Model/Capture/**` (tests copied), `Integration/Capture/**`; create `Ui/Controller/AnimController.SmartCapture.cs`, `Ui/Dialogs.SmartCapture.cs`, `Integration/AnimCaptureRunner.cs`.
- [ ] Plan entry per anim/card; apply roles to suitable characters (hide others), wait `settle` (default 1.0 s), sample bones at 8 points over one cycle for the frame, set time to 50 % of the loop clip, wait 0.3 s, shoot. HS2/AI only; KKS uses Core `ThumbnailCaptureSession`. Writes `<key>.png` in the thumbnail dir.
- [ ] Commit.

### Task 16: Minimize logo, radial menu, hotkeys

**Files:** Copy `Model/Ui/RadialLayout.cs` (+tests), create `Ui/AnimBrowserWindow.Minimized.cs`, `assets/anim-logo.svg/png`, `assets/anim-icon.svg/png` (new icon: mannequin in stride with motion lines).
- [ ] Radial: prev, next, random, favourite, pause/play, restart, smart capture current, restore. Hotkeys (no defaults): toggle window, minimize, next/prev apply, next/prev browse, random, favourite, undo, redo, capture current, open capture, focus search, toggle floating controls, toggle floating stash, pause.
- [ ] Commit.

### Task 17: Plugins tab, update check, handbook, release docs

**Files:** Create `Ui/InspectorPlugins.cs` (XUnity card: translate on/off, show translated; NGW card only if NGW exposes an animation button — check via reflection, else omitted), copy `Model/Update/**`, `Integration/UpdateCheck.cs` (repo `SuitIThub/AnimBrowser`), copy `Model/Help/Handbook.cs`, `Ui/HandbookView.cs`, create `src/AnimBrowser/Help/handbook.md` + images, `docs/releases/v2.0.0.md`, README.
- [ ] Handbook pages: start, window, library & tree, organize, cards & roles, sorting, search & tags, controls & FK/IK, history & stash, smart capture, minimized & hotkeys, plugins, data & migration. Test `Handbook_AllImagesAndAnchorsExist`.
- [ ] Commit.

### Task 18: In-game verification, install, publish

- [ ] Dev harness: `tools/run-studio.ps1` (start Studio via WMI only if not running, wait for StudioLink, run devjob, quit own instance). Verify with `mcp__studio__window_capture`: tree, gallery, organize view, controls, smart capture of one card.
- [ ] Install DLL to `D:/Honey Select/BepInEx/plugins/HS2-Sandbox/` (old DLL backed up to `_backup`).
- [ ] Create private GitHub repo `SuitIThub/AnimBrowser`, push main (release happens on version push per CI).
