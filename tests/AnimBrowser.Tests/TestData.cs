using System;
using System.IO;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace AnimBrowser.Tests
{
    /// <summary>Real data: the HS2 catalog dumped from the developer's Studio (12,442 animations) and the v1
    /// grouping file of the same install.</summary>
    internal static class TestData
    {
        private static CatalogSnapshot? _hs2;
        public static string Dir => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
        public static CatalogSnapshot Hs2 => _hs2 ??= CatalogSnapshot.FromTsv(File.ReadAllText(Path.Combine(Dir, "catalog_hs2.tsv")));
        public static string LegacyJson => File.ReadAllText(Path.Combine(Dir, "anim_browser_groups.json"));
    }
}
