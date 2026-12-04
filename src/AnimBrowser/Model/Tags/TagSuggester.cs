using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2SandboxPlugin.AnimBrowserNext.Model.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Tags
{
    public sealed class TagSuggestion
    {
        public string Tag = "";
        /// <summary>The tag does not exist yet.</summary>
        public bool IsNew;
        /// <summary>Items (animation keys or card ids) the tag is suggested for.</summary>
        public readonly List<string> Keys = new List<string>();
        /// <summary>Why, e.g. "names contain: loop, ループ".</summary>
        public string Reason = "";
    }

    /// <summary>Tag suggestions from animation names and their place in the library (spec §6.6), using a built-in
    /// word list (anim_tag_words.tsv). Pass original and translated names together so both languages count.
    /// Nothing is tagged without the user's confirmation.</summary>
    public static class TagSuggester
    {
        private static Dictionary<string, string>? _latin;
        private static List<KeyValuePair<string, string>>? _cjk;

        public static int WordCount
        {
            get
            {
                Load();
                return _latin!.Count + _cjk!.Count;
            }
        }

        private static void Load()
        {
            if (_latin != null) return;
            var latin = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var cjk = new List<KeyValuePair<string, string>>();
            try
            {
                using var st = typeof(TagSuggester).Assembly.GetManifestResourceStream("AnimBrowserNext.Data.anim_tag_words.tsv");
                if (st != null)
                {
                    using var rd = new StreamReader(st, Encoding.UTF8);
                    string? line;
                    while ((line = rd.ReadLine()) != null)
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        int tab = line.IndexOf('\t');
                        if (tab <= 0) continue;
                        string w = line.Substring(0, tab).Trim(), tag = line.Substring(tab + 1).Trim();
                        if (w.Length == 0 || tag.Length == 0) continue;
                        if (TranslationCache.HasCjk(w)) cjk.Add(new KeyValuePair<string, string>(w, tag));
                        else latin[w] = tag;
                    }
                }
            }
            catch (Exception) { /* no suggestions rather than a broken browser */ }
            _cjk = cjk;
            _latin = latin;
        }

        public static List<TagSuggestion> Suggest(IEnumerable<(string key, string name, string path)> items,
            IEnumerable<string> existingTags, Func<string, IEnumerable<string>>? tagsOf = null)
        {
            Load();
            var existing = new HashSet<string>(existingTags, StringComparer.OrdinalIgnoreCase);
            var byTag = new Dictionary<string, (TagSuggestion S, HashSet<string> Words)>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, name, path) in items)
            {
                var have = new HashSet<string>(tagsOf?.Invoke(key) ?? new string[0], StringComparer.OrdinalIgnoreCase);
                var hits = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var text in new[] { name, path })
                {
                    if (string.IsNullOrEmpty(text)) continue;
                    foreach (var w in Words(text))
                        if (_latin!.TryGetValue(w, out var tag) && !hits.ContainsKey(tag)) hits[tag] = w.ToLowerInvariant();
                    foreach (var kv in _cjk!)
                        if (text.IndexOf(kv.Key, StringComparison.Ordinal) >= 0 && !hits.ContainsKey(kv.Value)) hits[kv.Value] = kv.Key;
                }
                foreach (var h in hits)
                {
                    if (have.Contains(h.Key)) continue;
                    if (!byTag.TryGetValue(h.Key, out var e))
                    {
                        string spelled = existing.FirstOrDefault(t => string.Equals(t, h.Key, StringComparison.OrdinalIgnoreCase)) ?? h.Key;
                        byTag[h.Key] = e = (new TagSuggestion { Tag = spelled, IsNew = !existing.Contains(h.Key) }, new HashSet<string>(StringComparer.Ordinal));
                    }
                    if (!e.S.Keys.Contains(key)) e.S.Keys.Add(key);
                    e.Words.Add(h.Value);
                }
            }
            var list = new List<TagSuggestion>();
            foreach (var e in byTag.Values)
            {
                e.S.Reason = "names contain: " + string.Join(", ", e.Words.OrderBy(w => w, StringComparer.Ordinal).Take(5).ToArray());
                list.Add(e.S);
            }
            return list.OrderByDescending(s => s.Keys.Count).ThenBy(s => s.Tag, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static IEnumerable<string> Words(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s + " ")
            {
                if (char.IsLetterOrDigit(c) && !TranslationCache.IsCjk(c)) sb.Append(c);
                else if (sb.Length > 0)
                {
                    yield return sb.ToString();
                    sb.Length = 0;
                }
            }
        }
    }
}
