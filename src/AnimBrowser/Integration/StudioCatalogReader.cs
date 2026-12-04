using System;
using System.Collections;
using System.Reflection;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using Studio;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration
{
    /// <summary>Reads Studio's animation catalog (<c>Info.dicAnimeLoadInfo</c> + group/category names) into an
    /// engine-free <see cref="CatalogSnapshot"/>. Main thread only. Order fields keep the dictionaries' enumeration
    /// order, which is the load order of the list files (= the order the mod authors wrote).</summary>
    internal static class StudioCatalogReader
    {
        public static bool IsReady
        {
            get
            {
                try { return Singleton<Info>.Instance != null && Singleton<Info>.Instance.dicAnimeLoadInfo != null && Singleton<Info>.Instance.dicAnimeLoadInfo.Count > 0; }
                catch { return false; }
            }
        }

        public static CatalogSnapshot Read()
        {
            var snap = new CatalogSnapshot();
            var info = Singleton<Info>.Instance;
            if (info?.dicAnimeLoadInfo == null) { snap.Seal(); return snap; }
            int gOrder = 0;
            foreach (var gkv in info.dicAnimeLoadInfo)
            {
                int groupId = gkv.Key;
                object? groupInfo = null;
                try { if (info.dicAGroupCategory != null && info.dicAGroupCategory.TryGetValue(groupId, out var gi)) groupInfo = gi; }
                catch { /* ignored */ }
                snap.Groups.Add(new CatGroup
                {
                    Id = groupId,
                    Name = ReadName(groupInfo) ?? "Group " + groupId,
                    Sort = ReadSort(groupInfo),
                    Order = gOrder++
                });
                if (gkv.Value == null) continue;
                IDictionary? catDict = null;
                try { catDict = groupInfo?.GetType().GetField("dicCategory", BindingFlags.Public | BindingFlags.Instance)?.GetValue(groupInfo) as IDictionary; }
                catch { /* ignored */ }
                int cOrder = 0;
                foreach (var ckv in gkv.Value)
                {
                    int catId = ckv.Key;
                    object? catEntry = catDict != null && catDict.Contains(catId) ? catDict[catId] : null;
                    snap.Categories.Add(new CatCategory
                    {
                        Group = groupId,
                        Id = catId,
                        Name = (catEntry as string) ?? ReadName(catEntry) ?? "Category " + catId,
                        Sort = ReadSort(catEntry),
                        Order = cOrder++
                    });
                    if (ckv.Value == null) continue;
                    bool listed = catEntry != null;
                    int aOrder = 0;
                    foreach (var akv in ckv.Value)
                    {
                        var li = akv.Value;
                        if (li == null) continue;
                        snap.Anims.Add(new CatAnim
                        {
                            Ref = new AnimRef(groupId, catId, akv.Key),
                            Name = string.IsNullOrEmpty(li.name) ? "Anim " + groupId + "/" + catId + "/" + akv.Key : li.name,
                            Sort = ReadSort(li),
                            Order = aOrder++,
                            MainGame = AnimCatalogResolve.IsMainGameLoadInfo(li),
                            StudioListed = listed
                        });
                    }
                }
            }
            snap.Seal();
            return snap;
        }

        private static string? ReadName(object? o)
        {
            if (o == null) return null;
            try
            {
                var t = o.GetType();
                var f = t.GetField("name", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(string)) return f.GetValue(o) as string is { Length: > 0 } s ? s : null;
                var p = t.GetProperty("name", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (p != null && p.PropertyType == typeof(string)) return p.GetValue(o, null) as string is { Length: > 0 } s2 ? s2 : null;
            }
            catch { /* ignored */ }
            return null;
        }

        private static int ReadSort(object? o)
        {
            if (o == null) return 0;
            try
            {
                var f = o.GetType().GetField("sort", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null && f.FieldType == typeof(int)) return (int)f.GetValue(o);
            }
            catch { /* ignored */ }
            return 0;
        }
    }
}
