using System;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using HS2SandboxPlugin.AnimBrowserNext.Model.Search;
using HS2SandboxPlugin.AnimBrowserNext.Model.Text;
using Xunit;

namespace AnimBrowser.Tests
{
    public class SearchIndexTests
    {
        private static CatalogSnapshot Snap()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 1, Name = "Basic Pack", Order = 0 });
            s.Groups.Add(new CatGroup { Id = 2, Name = "Dance", Order = 1 });
            s.Categories.Add(new CatCategory { Group = 1, Id = 1, Name = "正常位", Order = 0 });
            s.Categories.Add(new CatCategory { Group = 1, Id = 2, Name = "Standing", Order = 1 });
            s.Categories.Add(new CatCategory { Group = 2, Id = 1, Name = "Club", Order = 0 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 1, 0), Name = "挿入ループ", Order = 0 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 1, 1), Name = "Fast Loop", Order = 1 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 2, 0), Name = "Fast Loop", Order = 0 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(2, 1, 0), Name = "Shuffle", Order = 0 });
            s.Seal();
            return s;
        }

        private static NameResolver Resolver(LibraryData d)
        {
            var cache = new TranslationCache(Path.Combine(Path.GetTempPath(), "abs-" + Guid.NewGuid().ToString("N") + ".tsv"));
            cache.Put("挿入ループ", "Insert Loop");
            cache.Put("正常位", "Missionary");
            return new NameResolver(cache, id => d.Renames.TryGetValue(id, out var n) ? n : null);
        }

        [Fact]
        public void Names_RenameBeatsCacheBeatsOriginal()
        {
            var d = new LibraryData();
            var r = Resolver(d);
            Assert.Equal("Missionary", r.Display("正常位"));
            Assert.Equal("Club", r.Display("Club"));
            d.Renames["c:1:1"] = "Mish";
            Assert.Equal("Mish", r.ForNode("c:1:1", "正常位"));
            r.ShowTranslated = false;
            Assert.Equal("正常位", r.Display("正常位"));
            Assert.Equal("Mish", r.ForNode("c:1:1", "正常位"));
        }

        [Fact]
        public void Names_LiveResultIsCachedOnlyWhenUsable()
        {
            var r = Resolver(new LibraryData());
            int calls = 0;
            r.Live = src => { calls++; return src == "立ち" ? "Standing up" : src; };
            Assert.Equal("Standing up", r.Display("立ち"));
            Assert.Equal("Standing up", r.Display("立ち"));
            Assert.Equal(1, calls);
            Assert.Equal("座る", r.Display("座る")); // translator gave the source back: not a translation
            Assert.Equal("座る", r.Display("座る"));
            Assert.Equal(3, calls);              // ...and not stored, so it is asked again later
        }

        [Fact]
        public void Search_FindsByOriginalAndTranslated()
        {
            var s = Snap();
            var d = new LibraryData();
            var r = Resolver(d);
            var t = LibraryBuilder.Build(s, AutoOrganizer.Run(s), d, r.Display);
            var ix = SearchIndex.Build(s, t, r);
            Assert.Contains(new AnimRef(1, 1, 0), ix.Query("insert").Anims);
            Assert.Contains(new AnimRef(1, 1, 0), ix.Query("挿入").Anims);
            Assert.Equal(2, ix.Query("missionary").Anims.Count); // by path: the category's translated name
            Assert.Equal(2, ix.Query("fast loop").Anims.Count);
            Assert.Single(ix.Query("fast standing").Anims);       // every word must match
            Assert.Single(ix.Query("dance").Anims);                // group name
            Assert.Empty(ix.Query("doggy").Anims);
            Assert.Empty(ix.Query("   ").Anims);
        }

        [Fact]
        public void Search_FindsRenamed()
        {
            var s = Snap();
            var d = new LibraryData();
            d.Renames["2/1/0"] = "Moonwalk";
            var r = Resolver(d);
            var t = LibraryBuilder.Build(s, AutoOrganizer.Run(s), d, r.Display);
            Assert.Single(SearchIndex.Build(s, t, r).Query("moonwalk").Anims);
        }

        [Fact]
        public void Search_CountsPerNodeIncludingAncestors()
        {
            var s = Snap();
            var d = new LibraryData();
            var f = d.CreateFolder("Mine", null);
            d.Move("g:1", f, out _);
            var r = Resolver(d);
            var t = LibraryBuilder.Build(s, AutoOrganizer.Run(s), d, r.Display);
            var res = SearchIndex.Build(s, t, r).Query("loop");
            Assert.Equal(3, res.CountByNode["root"]);
            Assert.Equal(3, res.CountByNode[f]);
            Assert.Equal(3, res.CountByNode["g:1"]);
            Assert.Equal(2, res.CountByNode[t.NodeOfCategory(1, 1).Id]);
            Assert.Equal(1, res.CountByNode[t.NodeOfCategory(1, 2).Id]);
            Assert.False(res.CountByNode.ContainsKey("g:2"));
        }
    }
}
