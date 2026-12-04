using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Library
{
    /// <summary>Gallery order (spec §6.5). "Mod" = the order the mod author's list file gives (anim sort, then list
    /// position), so "Slow Loop" and "Fast Loop" stay next to each other instead of being scattered by name.</summary>
    public static class Sorting
    {
        public static IEnumerable<CatAnim> ModOrder(IReadOnlyList<CatAnim> anims) =>
            anims.OrderBy(a => a.Sort).ThenBy(a => a.Order);

        public static List<Entry> Sort(List<Entry> entries, SortMode mode, Func<Entry, string> name, Func<AnimRef, long>? recent)
        {
            switch (mode)
            {
                case SortMode.Name:
                    return entries.OrderBy(name, StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.SortKey).ToList();
                case SortMode.Recent when recent != null:
                    return entries.OrderByDescending(e => Recent(e, recent)).ThenBy(e => e.SortKey).ToList();
                default:
                    return entries.OrderBy(e => e.SortKey).ToList();
            }
        }

        private static long Recent(Entry e, Func<AnimRef, long> recent)
        {
            if (e.Card == null) return recent(e.Single!.Value);
            long best = 0;
            foreach (var m in e.Card.Members) best = Math.Max(best, recent(m.Ref));
            return best;
        }
    }
}
