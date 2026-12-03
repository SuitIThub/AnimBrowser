using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Controls;
using Xunit;

namespace AnimBrowser.Tests
{
    public class ControlGroupingTests
    {
        private static ControlChar Ch(int id, string key, float x, float z = 0f) => new ControlChar(id, key, x, 0f, z, true);

        [Fact]
        public void SameKeyAndClose_OneGroup()
        {
            var g = ControlGrouping.Build(new List<ControlChar> { Ch(1, "auto:a", 0), Ch(2, "auto:a", 1) }, true, 3.5f);
            Assert.Single(g);
            Assert.Equal(new[] { 1, 2 }, g[0]);
        }

        [Fact]
        public void SameKeyFarApart_TwoGroupsWithProximity_OneWithout()
        {
            var chars = new List<ControlChar> { Ch(1, "k", 0), Ch(2, "k", 10) };
            Assert.Equal(2, ControlGrouping.Build(chars, true, 3.5f).Count);
            Assert.Single(ControlGrouping.Build(chars, false, 3.5f));
        }

        [Fact]
        public void ChainLinksAcrossRadius()
        {
            // 1–2 and 2–3 are within the radius, 1–3 is not: one cluster (transitive)
            var g = ControlGrouping.Build(new List<ControlChar> { Ch(1, "k", 0), Ch(2, "k", 3), Ch(3, "k", 6) }, true, 3.5f);
            Assert.Single(g);
        }

        [Fact]
        public void DifferentKeys_NeverShareAGroup_OrderFollowsFirstCharacter()
        {
            var g = ControlGrouping.Build(new List<ControlChar> { Ch(5, "b", 0), Ch(1, "a", 0), Ch(7, "b", 0) }, true, 3.5f);
            Assert.Equal(2, g.Count);
            Assert.Equal(new[] { 5, 7 }, g[0]);
            Assert.Equal(new[] { 1 }, g[1]);
        }

        [Fact]
        public void WithoutPosition_JoinsByKeyOnly()
        {
            var chars = new List<ControlChar> { Ch(1, "k", 0), new ControlChar(2, "k", 0, 0, 0, false), Ch(3, "k", 50) };
            var g = ControlGrouping.Build(chars, true, 3.5f);
            Assert.Equal(2, g.Count);
            Assert.Contains(g, x => x.SequenceEqual(new[] { 1, 2 }));
        }
    }
}
