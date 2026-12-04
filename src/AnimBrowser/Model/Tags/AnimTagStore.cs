using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Tags
{
    /// <summary>Tags and favourites of animations and cards (key = animation key "g/c/n" or card id), persisted as
    /// anim_tags.tsv and anim_favorites.tsv. Tags are case-insensitive; the first spelling wins.</summary>
    public sealed class AnimTagStore
    {
        private const string TagHeader = "HS2SANDBOX_ANIM_TAGS\t1";
        private const string FavHeader = "HS2SANDBOX_ANIM_FAVORITES\t1";
        private static readonly IReadOnlyCollection<string> None = new string[0];

        private readonly Dictionary<string, List<string>> _tags = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly HashSet<string> _fav = new HashSet<string>(StringComparer.Ordinal);

        public event Action? Changed;

        public int Version { get; private set; }

        private void Touch()
        {
            Version++;
            Changed?.Invoke();
        }

        public IReadOnlyCollection<string> TagsOf(string key) => _tags.TryGetValue(key, out var l) ? l : None;

        public IEnumerable<string> Keys => _tags.Keys;

        public IEnumerable<string> AllTags =>
            _tags.Values.SelectMany(l => l).Distinct(StringComparer.OrdinalIgnoreCase);

        public static string Clean(string? tag)
        {
            var sb = new StringBuilder();
            foreach (char c in tag ?? "")
                sb.Append(c == '\t' || c == '\n' || c == '\r' || c == '|' ? ' ' : c);
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        public bool Add(string key, string tag)
        {
            tag = Clean(tag);
            if (tag.Length == 0 || string.IsNullOrEmpty(key)) return false;
            if (!_tags.TryGetValue(key, out var l)) _tags[key] = l = new List<string>();
            if (l.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase))) return false;
            // the spelling already used elsewhere wins
            string? known = AllTags.FirstOrDefault(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
            l.Add(known ?? tag);
            Touch();
            return true;
        }

        public bool Remove(string key, string tag)
        {
            if (!_tags.TryGetValue(key, out var l)) return false;
            if (l.RemoveAll(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) == 0) return false;
            if (l.Count == 0) _tags.Remove(key);
            Touch();
            return true;
        }

        /// <summary>Renames a tag everywhere (merging into an existing one when the new name exists).</summary>
        public int RenameTag(string from, string to)
        {
            to = Clean(to);
            if (to.Length == 0) return 0;
            int n = 0;
            foreach (var l in _tags.Values)
            {
                int i = l.FindIndex(t => string.Equals(t, from, StringComparison.OrdinalIgnoreCase));
                if (i < 0) continue;
                l.RemoveAt(i);
                if (!l.Any(t => string.Equals(t, to, StringComparison.OrdinalIgnoreCase))) l.Insert(i, to);
                n++;
            }
            if (n > 0) Touch();
            return n;
        }

        public int DeleteTag(string tag)
        {
            int n = 0;
            foreach (var key in _tags.Keys.ToList())
            {
                var l = _tags[key];
                n += l.RemoveAll(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
                if (l.Count == 0) _tags.Remove(key);
            }
            if (n > 0) Touch();
            return n;
        }

        /// <summary>Moves tags and the star from one entry key to another (merged with what the new key has).</summary>
        public void MoveKey(string from, string to)
        {
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from == to) return;
            bool changed = false;
            if (_tags.TryGetValue(from, out var l))
            {
                _tags.Remove(from);
                if (!_tags.TryGetValue(to, out var dst)) _tags[to] = dst = new List<string>();
                foreach (var t in l)
                    if (!dst.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase))) dst.Add(t);
                changed = true;
            }
            if (_fav.Remove(from))
            {
                _fav.Add(to);
                changed = true;
            }
            if (changed) Touch();
        }

        public bool IsFavorite(string key) => _fav.Contains(key);

        public int FavoriteCount => _fav.Count;

        public void SetFavorite(string key, bool on)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (on ? _fav.Add(key) : _fav.Remove(key)) Touch();
        }

        public string SerializeTags()
        {
            var sb = new StringBuilder(TagHeader).Append('\n');
            foreach (var kv in _tags.OrderBy(k => k.Key, StringComparer.Ordinal))
                if (kv.Value.Count > 0) sb.Append(kv.Key).Append('\t').Append(string.Join("|", kv.Value.ToArray())).Append('\n');
            return sb.ToString();
        }

        public string SerializeFavorites()
        {
            var sb = new StringBuilder(FavHeader).Append('\n');
            foreach (var k in _fav.OrderBy(k => k, StringComparer.Ordinal)) sb.Append(k).Append('\n');
            return sb.ToString();
        }

        /// <summary>Reads both files; broken lines are skipped, never thrown on.</summary>
        public static AnimTagStore Parse(string? tagsTsv, string? favoritesTsv)
        {
            var s = new AnimTagStore();
            foreach (var raw in (tagsTsv ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("HS2SANDBOX_", StringComparison.Ordinal)) continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string key = line.Substring(0, tab);
                foreach (var t in line.Substring(tab + 1).Split('|'))
                {
                    string tag = Clean(t);
                    if (tag.Length == 0) continue;
                    if (!s._tags.TryGetValue(key, out var l)) s._tags[key] = l = new List<string>();
                    if (!l.Any(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase))) l.Add(tag);
                }
            }
            foreach (var raw in (favoritesTsv ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("HS2SANDBOX_", StringComparison.Ordinal) || line.IndexOf('\t') >= 0) continue;
                s._fav.Add(line);
            }
            return s;
        }
    }
}
