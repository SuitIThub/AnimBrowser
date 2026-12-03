using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    public enum UniteKind { None, Groups, Categories }

    /// <summary>What the organize view's selection means for the user layer (spec §6.4): which content ids a node stands
    /// for, whether a selection can be united and why not, which union a raw node can be pulled out of, and where a raw
    /// node lands in the library.</summary>
    public static class OrganizeOps
    {
        private static bool IsGroupId(string id) => id.StartsWith("g:", StringComparison.Ordinal) || id.StartsWith("ap:", StringComparison.Ordinal) || id.StartsWith("gv:", StringComparison.Ordinal);

        private static bool IsCategoryId(string id) => id.StartsWith("c:", StringComparison.Ordinal) || id.StartsWith("pc:", StringComparison.Ordinal)
                                                        || id.StartsWith("as:", StringComparison.Ordinal) || id.StartsWith("cv:", StringComparison.Ordinal);

        private static bool TryParseOriginal(string id, out int group, out int category)
        {
            group = category = -1;
            if (id.StartsWith("og:", StringComparison.Ordinal)) return int.TryParse(id.Substring(3), out group);
            if (!id.StartsWith("oc:", StringComparison.Ordinal)) return false;
            var p = id.Substring(3).Split(':');
            return p.Length == 2 && int.TryParse(p[0], out group) && int.TryParse(p[1], out category);
        }

        private static bool Holds(LibraryTree t, string unitId, int group, int category) =>
            t.UnitCats.TryGetValue(unitId, out var cats) && cats.Any(c => c.Group == group && c.Id == category);

        /// <summary>The content id a node of the Original view stands for: a group → its group-level node (pair, union or
        /// the group itself), a category → the unit holding it. Null when the catalog does not have it.</summary>
        public static string? ContentOfOriginal(LibraryTree t, string originalId)
        {
            if (!TryParseOriginal(originalId, out int g, out int c)) return null;
            if (c >= 0)
            {
                var node = t.NodeOfCategory(g, c);
                if (node == null) return null;
                foreach (var u in node.Units)
                    if (Holds(t, u, g, c)) return u;
                return null;
            }
            foreach (var cat in t.Snapshot.CategoriesOf(g))
                for (var n = t.NodeOfCategory(cat.Group, cat.Id); n != null; n = n.Parent)
                    if (n.Kind == NodeKind.Group) return n.Id;
            return t.Snapshot.GroupById(g) != null ? "g:" + g : null;
        }

        /// <summary>The content ids a node of the library stands for (a category node merged by name: every unit in it).</summary>
        public static List<string> ContentOfLibrary(LibraryTree t, string nodeId)
        {
            var n = t.Find(nodeId);
            if (n == null || n.Kind == NodeKind.Root) return new List<string>();
            if (n.Kind == NodeKind.Category) return n.Units.Distinct(StringComparer.Ordinal).ToList();
            return new List<string> { n.Id };
        }

        public static UniteKind CanUnite(IReadOnlyCollection<string> contentIds, out string reason)
        {
            reason = "";
            if (contentIds.Count < 2) { reason = "Select at least two groups or two categories to unite them."; return UniteKind.None; }
            if (contentIds.Any(id => id.StartsWith("f:", StringComparison.Ordinal)))
            {
                reason = "A folder cannot be united; move the things into one folder instead.";
                return UniteKind.None;
            }
            if (contentIds.All(IsGroupId)) return UniteKind.Groups;
            if (contentIds.All(IsCategoryId)) return UniteKind.Categories;
            reason = "Select only groups or only categories to unite them.";
            return UniteKind.None;
        }

        /// <summary>The union a raw node of the Original view sits in, and the source id to pull out of it; null when it
        /// is in no union of the user.</summary>
        public static (string Union, string Source)? PullOutTarget(LibraryTree t, LibraryData d, string originalId)
        {
            if (!TryParseOriginal(originalId, out int g, out int c)) return null;
            if (c >= 0)
            {
                foreach (var kv in t.UnitCats)
                {
                    if (kv.Key.StartsWith("cv:", StringComparison.Ordinal) || !kv.Value.Any(x => x.Group == g && x.Id == c)) continue;
                    var u = d.CategoryUnions.FirstOrDefault(x => x.Sources.Contains(kv.Key));
                    if (u != null) return (u.Id, kv.Key);
                }
                return null;
            }
            foreach (var u in d.GroupUnions)
                foreach (var src in u.Sources)
                    if (src == "g:" + g || (src.StartsWith("ap:", StringComparison.Ordinal) && src.Substring(3).Split('+').Contains(g.ToString())))
                        return (u.Id, src);
            return null;
        }

        /// <summary>"Folder › Group › Category": where a raw node shows in the library.</summary>
        public static string LandsIn(LibraryTree t, string originalId)
        {
            if (!TryParseOriginal(originalId, out int g, out int c)) return "";
            LibraryNode? node = c >= 0 ? t.NodeOfCategory(g, c) : (ContentOfOriginal(t, originalId) is string id ? t.Find(id) : null);
            if (node == null) return "";
            var parts = new List<string>();
            for (var p = node; p != null && p.Kind != NodeKind.Root; p = p.Parent) parts.Insert(0, p.Name);
            return string.Join(" › ", parts.ToArray());
        }
    }
}
