using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Where a tile's picture comes from: the new thumbnail folder first (anim_thumbs, one file per card or
    /// animation), then v1's anim_thumbnails ("g_&lt;member&gt;" for a v1 group, "s_&lt;anim&gt;" for a single), read
    /// only — v1 pictures are never changed or deleted. File existence is scanned once and kept in memory.</summary>
    internal static class ThumbPaths
    {
        private static HashSet<string>? _new, _old;

        public static string NewDir => Path.Combine(Path.Combine(UserDataRoot, "com.hs2.sandbox"), "anim_thumbs");
        public static string OldDir => Path.Combine(Path.Combine(UserDataRoot, "com.hs2.sandbox"), "anim_thumbnails");

        private static string UserDataRoot
        {
            get
            {
                try { return UserData.Path; }
                catch (Exception) { return "UserData"; }
            }
        }

        public static string Safe(string key)
        {
            var sb = new StringBuilder(key.Length);
            foreach (char c in key) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        /// <summary>Path a new capture of this entry is written to.</summary>
        public static string NewPathFor(Entry e) => Path.Combine(NewDir, Safe(e.Key) + ".png");

        /// <summary>The hover animation of a tile: sprite sheet + its metadata (spec 2026-12-04).</summary>
        public static string SheetPathFor(Entry e) => Path.Combine(NewDir, Safe(e.Key) + ".sheet.jpg");
        public static string SheetMetaPathFor(Entry e) => Path.Combine(NewDir, Safe(e.Key) + ".sheet.json");

        public static void Rescan()
        {
            _new = Scan(NewDir);
            _old = Scan(OldDir);
        }

        public static void Added(string path)
        {
            _new ??= Scan(NewDir);
            _new.Add(Path.GetFileNameWithoutExtension(path));
        }

        private static HashSet<string> Scan(string dir)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (Directory.Exists(dir))
                    foreach (var f in Directory.GetFiles(dir, "*.png")) set.Add(Path.GetFileNameWithoutExtension(f));
            }
            catch (Exception) { /* no thumbnails rather than no browser */ }
            return set;
        }

        /// <summary>The best existing picture of an entry, or null.</summary>
        public static string? Find(Entry e)
        {
            if (_new == null || _old == null) Rescan();
            string own = Safe(e.Key);
            if (_new!.Contains(own)) return Path.Combine(NewDir, own + ".png");
            if (e.Card != null)
            {
                foreach (var m in e.Card.Members)
                {
                    string g = "g_" + Safe(m.Ref.Key);
                    if (_old!.Contains(g)) return Path.Combine(OldDir, g + ".png");
                }
                foreach (var m in e.Card.Members)
                {
                    string single = Safe(m.Ref.Key);
                    if (_new.Contains(single)) return Path.Combine(NewDir, single + ".png");
                    if (_old!.Contains("s_" + single)) return Path.Combine(OldDir, "s_" + single + ".png");
                }
                return null;
            }
            string s = "s_" + Safe(e.Primary.Key);
            return _old!.Contains(s) ? Path.Combine(OldDir, s + ".png") : null;
        }
    }
}
