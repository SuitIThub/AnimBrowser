using System;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class NextOptionsTests
    {
        [Fact]
        public void Options_RoundTrip()
        {
            var o = new NextOptions { Preset = 2, AccentHex = "112233", RowHeight = 222, OriginalView = true, ShowTranslated = false, Sort = (int)SortMode.Name, InspectorTab = InspectorTabs.History, SelectedNode = "ap:7+8" };
            o.Expanded.Add("f:abc");
            o.Expanded.Add("ap:7+8");
            var b = NextOptions.FromJson(o.ToJson());
            Assert.Equal(o.ToJson(), b.ToJson());
            Assert.True(b.OriginalView);
            Assert.False(b.ShowTranslated);
            Assert.Equal("ap:7+8", b.SelectedNode);
            Assert.Equal(2, b.Expanded.Count);
        }

        [Fact]
        public void Options_GarbageGivesDefaults()
        {
            var b = NextOptions.FromJson("{\"rowHeight\": -5, \"inspectorTab\": 99, \"sort\": 7}");
            Assert.Equal(60f, b.RowHeight);
            Assert.Equal(InspectorTabs.Selection, b.InspectorTab);
            Assert.Equal((int)SortMode.Mod, b.Sort);
            Assert.True(NextOptions.FromJson("nope").ShowTranslated);
        }
    }

    public class OriginalTreeTests
    {
        [Fact]
        public void Original_GroupsAndCategoriesAsStudioHasThem()
        {
            var s = TestData.Hs2;
            var lib = LibraryBuilder.Build(s, AutoOrganizer.Run(s), new LibraryData(), x => x);
            var t = LibraryBuilder.BuildOriginal(s, lib, x => x);
            Assert.Equal(s.Groups.Count, t.Root.Children.Count);
            Assert.Equal(s.Groups.OrderBy(g => g.Order).First().Id.ToString(), t.Root.Children[0].Id.Substring(3));
            var g7 = t.ById["og:7"];
            Assert.Equal(s.CategoriesOf(7).Count, g7.Children.Count);
            Assert.Single(t.NodeOfCategory(7, 201).Cats);
            // cards are the library's: an m/f card shows once in the female category
            var e = t.EntriesOf(t.NodeOfCategory(7, 201), SortMode.Mod, null);
            Assert.Contains(e, x => x.Card != null && x.Card.Members.Any(m => m.Ref == new AnimRef(8, 201, 0)));
        }
    }
}

namespace AnimBrowser.Tests
{
    public class NextOptionsControlsTests
    {
        [Fact]
        public void ControlsWindowAndProximity_RoundTrip_WithSaneDefaults()
        {
            var d = HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions.FromJson(null);
            Assert.True(d.ControlsByProximity);
            Assert.False(d.ControlsFloating);
            var o = new HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions { ControlsFloating = true, ControlsByProximity = false, ControlsX = 40, ControlsY = 50, ControlsW = 330, ControlsH = 420 };
            var r = HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions.FromJson(o.ToJson());
            Assert.True(r.ControlsFloating);
            Assert.False(r.ControlsByProximity);
            Assert.Equal(40f, r.ControlsX);
            Assert.Equal(420f, r.ControlsH);
            Assert.Equal(200f, HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions.FromJson("{\"controlsW\":5}").ControlsW);
        }
    }
}

namespace AnimBrowser.Tests
{
    public class NextOptionsStashTests
    {
        [Fact]
        public void StashRemoveAfterApply_RoundTrips_DefaultOff()
        {
            Assert.False(HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions.FromJson(null).StashRemoveAfterApply);
            var o = new HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions { StashRemoveAfterApply = true };
            Assert.True(HS2SandboxPlugin.AnimBrowserNext.Model.NextOptions.FromJson(o.ToJson()).StashRemoveAfterApply);
        }
    }
}
