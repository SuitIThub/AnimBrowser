using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class LegacyImportTests
    {
        private static readonly Func<string, string> Same = s => s;
        private static AutoLayout? _auto;
        private static AutoLayout Auto => _auto ??= AutoOrganizer.Run(TestData.Hs2);
        private static LegacyImportResult? _res;
        private static LegacyImportResult Res => _res ??= LegacyImport.Run(TestData.LegacyJson, TestData.Hs2, Auto);

        private static IEnumerable<LibraryNode> All(LibraryNode n)
        {
            yield return n;
            foreach (var c in n.Children)
                foreach (var x in All(c)) yield return x;
        }

        [Fact]
        public void LegacyImport_UserFile_NoThrow_CountsMatch()
        {
            var root = MiniJson.Obj(MiniJson.Parse(TestData.LegacyJson));
            int expected = 0;
            foreach (var g in MiniJson.GetList(root, "displayGroups"))
            {
                int present = MiniJson.GetList(MiniJson.Obj(g), "members")
                    .Count(m => AnimRef.TryParse(MiniJson.GetString(MiniJson.Obj(m), "ref"), out var r) && TestData.Hs2.Find(r) != null);
                if (present >= 2) expected++;
            }
            Assert.True(expected > 4500);
            Assert.Equal(expected, Res.Data.Confirmed.Count(id => id.StartsWith("auto:")) + Res.Data.Cards.Count);
            Assert.True(Res.Data.Confirmed.Count > 4000, "confirmed " + Res.Data.Confirmed.Count);
        }

        [Fact]
        public void LegacyImport_SpecialH_IsOneNodeWith4Groups()
        {
            var t = LibraryBuilder.Build(TestData.Hs2, Auto, Res.Data, Same);
            var n = t.Root.Children.Single(x => x.Name == "Special H");
            Assert.Equal(new[] { 7, 8, 26, 27 }, t.CatsBelow(n).Select(c => c.Group).Distinct().OrderBy(x => x));
        }

        [Fact]
        public void LegacyImport_TreeEquivalent()
        {
            var t = LibraryBuilder.Build(TestData.Hs2, Auto, Res.Data, Same);
            var root = MiniJson.Obj(MiniJson.Parse(TestData.LegacyJson));
            foreach (var m in MiniJson.GetList(root, "treeMerges").Select(MiniJson.Obj))
            {
                string name = MiniJson.GetString(m, "name")!;
                var cats = new HashSet<long>();
                foreach (var src in MiniJson.GetList(m, "sources").OfType<string>())
                {
                    var p = src.Split('/');
                    int g = int.Parse(p[0]), c = int.Parse(p[1]);
                    if (c < 0) foreach (var cc in TestData.Hs2.CategoriesOf(g)) cats.Add(CatalogSnapshot.CatKey(g, cc.Id));
                    else if (TestData.Hs2.CategoryById(g, c) != null) cats.Add(CatalogSnapshot.CatKey(g, c));
                }
                if (cats.Count == 0) continue;
                var node = All(t.Root).FirstOrDefault(n => n.Name == name && cats.All(k => t.CatsBelow(n).Any(c => CatalogSnapshot.CatKey(c.Group, c.Id) == k)));
                Assert.True(node != null, "no node '" + name + "' holding all of its " + cats.Count + " categories");
            }
        }

        [Fact]
        public void LegacyImport_AliasJoinsBuckets()
        {
            var t = LibraryBuilder.Build(TestData.Hs2, Auto, Res.Data, Same);
            var pair = t.Root.Children.Single(x => x.Name == "Additional H");
            var w = pair.Children.Where(c => c.Name.StartsWith("W Handjob Licking", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.Single(w);
        }

        [Fact]
        public void LegacyImport_NamesBecomeRenames()
        {
            Assert.Equal("Basic", Res.Data.Renames.Where(kv => kv.Key.Contains("698:20")).Select(kv => kv.Value).FirstOrDefault());
            var t = LibraryBuilder.Build(TestData.Hs2, Auto, Res.Data, Same);
            Assert.Equal("Basic", t.NodeOfCategory(698, 20).Name);
        }

        [Fact]
        public void LegacyImport_UserFile_EverythingResolved()
        {
            Assert.DoesNotContain(Res.Notes, n => n.Contains("names refer") || n.Contains("alias") || n.Contains("stopped early") || n.Contains("none of its"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("{")]
        [InlineData("null")]
        [InlineData("[1,2]")]
        [InlineData("{\"version\":2,\"treeMerges\":[{\"kind\":1,\"sources\":[\"x/y\",5]},null,{\"name\":\"A\",\"kind\":0,\"sources\":[\"99999/1/-1\"]}],\"displayGroups\":[{\"members\":[{\"ref\":\"bad\"},{\"ref\":\"7/201/0\"}]},7],\"displayNames\":[{\"key\":\"weird:1\",\"name\":\"x\"},{\"key\":\"category:abc\",\"name\":\"y\"}]}")]
        public void LegacyImport_SkipsUnknownAndMalformed(string json)
        {
            var r = LegacyImport.Run(json, TestData.Hs2, Auto);
            Assert.Empty(r.Data.Cards);
            Assert.Empty(r.Data.GroupUnions);
            Assert.Empty(r.Data.CategoryUnions);
            Assert.Empty(r.Data.Renames);
            Assert.NotNull(r.Notes);
        }
    }
}
