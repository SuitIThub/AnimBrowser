using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class RoleAssignTests
    {
        private static CardData Card(params (int no, Gender g, int ord, Phase p)[] m)
        {
            var c = new CardData { Id = "x" };
            foreach (var x in m) c.Members.Add(new CardMember { Ref = new AnimRef(1, 1, x.no), Gender = x.g, Ordinal = x.ord, Phase = x.p });
            return c;
        }

        private static Dictionary<int, int> Run(CardData c, int[] females, int[] males, int[]? any = null, Phase? phase = null, int offset = 0) =>
            RoleAssign.Assign(c, phase, females, males, any ?? females.Concat(males).ToArray(), offset).ToDictionary(a => a.Char, a => a.Anim.No);

        [Fact]
        public void FemaleMale_ByGender()
        {
            var r = Run(Card((0, Gender.Female, 0, Phase.None), (1, Gender.Male, 0, Phase.None)), new[] { 10 }, new[] { 20 });
            Assert.Equal(0, r[10]);
            Assert.Equal(1, r[20]);
        }

        [Fact]
        public void TwoFemalesOneMale_ByOrdinalAndPriority()
        {
            var c = Card((5, Gender.Male, 0, Phase.None), (3, Gender.Female, 1, Phase.None), (2, Gender.Female, 0, Phase.None));
            var r = Run(c, new[] { 11, 12 }, new[] { 20 });
            Assert.Equal(2, r[11]);
            Assert.Equal(3, r[12]);
            Assert.Equal(5, r[20]);
        }

        [Fact]
        public void MoreRolesThanCharacters_RoundRobinByOffset()
        {
            var c = Card((0, Gender.Female, 0, Phase.None), (1, Gender.Female, 1, Phase.None));
            Assert.Equal(0, Run(c, new[] { 10 }, new int[0], offset: 0)[10]);
            Assert.Equal(1, Run(c, new[] { 10 }, new int[0], offset: 1)[10]);
        }

        [Fact]
        public void MissingGender_OtherRolesStillApplied()
        {
            var r = Run(Card((0, Gender.Female, 0, Phase.None), (1, Gender.Male, 0, Phase.None)), new[] { 10, 11 }, new int[0]);
            Assert.Equal(0, r[10]);
            Assert.False(r.ContainsKey(11));
        }

        [Fact]
        public void UnknownRoles_GoToAnyone()
        {
            var one = Run(Card((7, Gender.Unknown, 0, Phase.None)), new[] { 10 }, new[] { 20 });
            Assert.Equal(7, one[10]);
            Assert.Equal(7, one[20]);
            var two = Run(Card((7, Gender.Unknown, 0, Phase.None), (8, Gender.Unknown, 1, Phase.None)), new int[0], new[] { 20, 21 });
            Assert.Equal(7, two[20]);
            Assert.Equal(8, two[21]);
        }

        [Fact]
        public void Phases_OnlyTheChosenOne_DefaultLoop()
        {
            var c = Card((0, Gender.Unknown, 0, Phase.In), (1, Gender.Unknown, 0, Phase.Loop), (2, Gender.Unknown, 0, Phase.Out));
            Assert.Equal(1, Run(c, new[] { 10 }, new int[0])[10]);
            Assert.Equal(0, Run(c, new[] { 10 }, new int[0], phase: Phase.In)[10]);
            Assert.Equal(new[] { Phase.In, Phase.Loop, Phase.Out }, RoleAssign.Phases(c));
        }

        [Fact]
        public void NoCharacters_NothingAssigned()
        {
            Assert.Empty(RoleAssign.Assign(Card((0, Gender.Female, 0, Phase.None)), null, new int[0], new int[0], new int[0], 0));
        }
    }
}
