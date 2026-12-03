using System;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class OrganizeOpsTests
    {
        private static readonly Func<string, string> Same = s => s;

        /// <summary>Group 3 "Dance": Club, club (merged by name), Walk.</summary>
        private static CatalogSnapshot Small()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 3, Name = "Dance", Order = 0 });
            s.Groups.Add(new CatGroup { Id = 4, Name = "Pose", Order = 1 });
            s.Categories.Add(new CatCategory { Group = 3, Id = 1, Name = "Club", Order = 0 });
            s.Categories.Add(new CatCategory { Group = 3, Id = 2, Name = "club", Order = 1 });
            s.Categories.Add(new CatCategory { Group = 3, Id = 3, Name = "Walk", Order = 2 });
            s.Categories.Add(new CatCategory { Group = 4, Id = 1, Name = "Stand", Order = 0 });
            s.Categories.Add(new CatCategory { Group = 4, Id = 2, Name = "Sit", Order = 1 });
            foreach (var c in s.Categories) s.Anims.Add(new CatAnim { Ref = new AnimRef(c.Group, c.Id, 0), Name = "a" + c.Group + c.Id });
            s.Seal();
            return s;
        }

        private static LibraryTree Build(CatalogSnapshot s, LibraryData d) => LibraryBuilder.Build(s, AutoOrganizer.Run(s), d, Same);

        [Fact]
        public void OriginalCategory_MapsToItsRawUnit_EvenWhenMergedByName()
        {
            var t = Build(Small(), new LibraryData());
            Assert.Equal("c:3:1", t.NodeOfCategory(3, 2).Id);              // shown merged into Club
            Assert.Equal("c:3:2", OrganizeOps.ContentOfOriginal(t, "oc:3:2"));
            Assert.Equal("g:3", OrganizeOps.ContentOfOriginal(t, "og:3"));
            Assert.Null(OrganizeOps.ContentOfOriginal(t, "oc:9:9"));
        }

        [Fact]
        public void OriginalGroup_InAPair_MapsToThePair()
        {
            var t = LibraryBuilder.Build(TestData.Hs2, AutoOrganizer.Run(TestData.Hs2), new LibraryData(), Same);
            Assert.Equal("ap:7+8", OrganizeOps.ContentOfOriginal(t, "og:7"));
            Assert.Equal("ap:7+8", OrganizeOps.ContentOfOriginal(t, "og:8"));
        }

        [Fact]
        public void LibraryNodes_ExpandToEveryUnit()
        {
            var d = new LibraryData();
            var f = d.CreateFolder("Mine", null);
            var t = Build(Small(), d);
            Assert.Equal(new[] { "c:3:1", "c:3:2" }, OrganizeOps.ContentOfLibrary(t, "c:3:1"));
            Assert.Equal(new[] { f }, OrganizeOps.ContentOfLibrary(t, f));
            Assert.Equal(new[] { "g:4" }, OrganizeOps.ContentOfLibrary(t, "g:4"));
            Assert.Empty(OrganizeOps.ContentOfLibrary(t, "root"));
        }

        [Fact]
        public void Unite_ExplainsWhyNot()
        {
            Assert.Equal(UniteKind.Groups, OrganizeOps.CanUnite(new[] { "g:3", "ap:7+8" }, out _));
            Assert.Equal(UniteKind.Categories, OrganizeOps.CanUnite(new[] { "c:3:3", "pc:7+8:1", "cv:x" }, out _));
            Assert.Equal(UniteKind.None, OrganizeOps.CanUnite(new[] { "g:3" }, out var one));
            Assert.Contains("two", one);
            Assert.Equal(UniteKind.None, OrganizeOps.CanUnite(new[] { "g:3", "c:3:3" }, out var mixed));
            Assert.Contains("groups or only categories", mixed);
            Assert.Equal(UniteKind.None, OrganizeOps.CanUnite(new[] { "f:a", "g:3" }, out var folder));
            Assert.Contains("folder", folder);
        }

        [Fact]
        public void PullOut_FindsUnionAndSource()
        {
            var s = Small();
            var d = new LibraryData();
            var cv = d.UniteCategories("Moves", new[] { "c:3:3", "c:4:2" });
            var t = Build(s, d);
            Assert.Equal((cv, "c:4:2"), OrganizeOps.PullOutTarget(t, d, "oc:4:2"));
            Assert.Null(OrganizeOps.PullOutTarget(t, d, "oc:4:1"));
            var h = new LibraryData();
            var gv = h.UniteGroups("Special H", new[] { "ap:7+8", "ap:26+27" });
            var th = LibraryBuilder.Build(TestData.Hs2, AutoOrganizer.Run(TestData.Hs2), h, Same);
            Assert.Equal((gv, "ap:26+27"), OrganizeOps.PullOutTarget(th, h, "og:27"));
            Assert.Null(OrganizeOps.PullOutTarget(th, h, "og:3"));
        }

        [Fact]
        public void LandsIn_ShowsThePathInTheLibrary()
        {
            var s = Small();
            var d = new LibraryData();
            Assert.Equal("Dance › Club", OrganizeOps.LandsIn(Build(s, d), "oc:3:2"));
            var f = d.CreateFolder("Mine", null);
            d.Move("g:3", f, out _);
            Assert.Equal("Mine › Dance › Club", OrganizeOps.LandsIn(Build(s, d), "oc:3:2"));
            Assert.Equal("Mine › Dance", OrganizeOps.LandsIn(Build(s, d), "og:3"));
        }
    }
}
