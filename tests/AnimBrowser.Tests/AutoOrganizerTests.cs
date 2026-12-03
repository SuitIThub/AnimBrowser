using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class AutoOrganizerTests
    {
        private static AutoLayout? _layout;
        private static AutoLayout Real => _layout ??= AutoOrganizer.Run(TestData.Hs2);

        private static CardData? CardWith(AutoLayout l, string key)
        {
            AnimRef.TryParse(key, out var r);
            return l.CardOf.TryGetValue(r, out var c) ? c : null;
        }

        // ------------------------------------------------------------------ group pairs

        [Theory]
        [InlineData(7, 8)]
        [InlineData(26, 27)]
        [InlineData(1, 2)]
        [InlineData(3, 4)]
        [InlineData(5, 6)]
        [InlineData(24, 25)]
        [InlineData(36, 37)]
        [InlineData(731, 732)]
        [InlineData(733, 734)]
        [InlineData(735, 736)]
        public void Pairs_FindsFemaleMaleGroups(int female, int male)
        {
            Assert.Contains(Real.Pairs, p => p.Female == female && p.Male == male);
        }

        [Fact]
        public void Pairs_NameWithoutGender()
        {
            Assert.Equal("Caress", Real.Pairs.Single(p => p.Female == 1).Name);
            Assert.Equal("PH挿入", Real.Pairs.Single(p => p.Female == 731).Name);
            Assert.Equal("Additional H", Real.Pairs.Single(p => p.Female == 36).Name);
        }

        [Fact]
        public void Pairs_EachGroupAtMostOnce()
        {
            var all = Real.Pairs.SelectMany(p => new[] { p.Female, p.Male }).ToList();
            Assert.Equal(all.Count, all.Distinct().Count());
        }

        [Fact]
        public void Pairs_NoFalsePairWhenOverlapLow()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 1, Name = "Female A" });
            s.Groups.Add(new CatGroup { Id = 2, Name = "Male A" });
            s.Categories.Add(new CatCategory { Group = 1, Id = 10, Name = "x" });
            s.Categories.Add(new CatCategory { Group = 2, Id = 11, Name = "y" });
            for (int i = 0; i < 5; i++)
            {
                s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 10, i), Name = "a" + i, Order = i });
                s.Anims.Add(new CatAnim { Ref = new AnimRef(2, 11, i), Name = "a" + i, Order = i });
            }
            s.Seal();
            Assert.Empty(AutoOrganizer.Run(s).Pairs);
        }

        [Fact]
        public void Cards_PairBySameCategoryAndNo()
        {
            var c = CardWith(Real, "7/201/0");
            Assert.NotNull(c);
            Assert.Equal(2, c!.Members.Count);
            Assert.Contains(c.Members, m => m.Ref == new AnimRef(7, 201, 0) && m.Gender == Gender.Female);
            Assert.Contains(c.Members, m => m.Ref == new AnimRef(8, 201, 0) && m.Gender == Gender.Male);
            Assert.StartsWith("auto:", c.Id);
        }

        [Fact]
        public void Cards_EachAnimInAtMostOneCard()
        {
            var seen = new HashSet<AnimRef>();
            foreach (var c in Real.Cards)
                foreach (var m in c.Members)
                    Assert.True(seen.Add(m.Ref), m.Ref.Key + " in two cards");
        }

        // ------------------------------------------------------------------ role splits inside one group

        private static AutoCategorySet? SetWith(int group, int cat) =>
            Real.CategorySets.FirstOrDefault(s => s.Group == group && s.Roles.Any(r => r.Category == cat));

        [Fact]
        public void Weapons_Group15_FemaleMaleCategories()
        {
            var set = SetWith(15, 32);
            Assert.NotNull(set);
            Assert.Equal(new[] { 32, 50 }, set!.Roles.Select(r => r.Category).OrderBy(x => x));
            Assert.Equal(Gender.Female, set.Roles.Single(r => r.Category == 32).Gender);
            Assert.Equal(Gender.Male, set.Roles.Single(r => r.Category == 50).Gender);
            var card = CardWith(Real, "15/32/0");
            Assert.NotNull(card);
            Assert.Contains(card!.Members, m => m.Ref == new AnimRef(15, 50, 0));
        }

        [Fact]
        public void Weapons_FightingAandB_StaySeparate()
        {
            Assert.DoesNotContain(Real.CategorySets, s => s.Group == 15 && s.Roles.Any(r => r.Category == 16) && s.Roles.Any(r => r.Category == 17));
        }

        [Fact]
        public void MultiRole_Group29_TwoFemalesOneMale()
        {
            var set = SetWith(29, 281);
            Assert.NotNull(set);
            Assert.Equal(new[] { 281, 282, 283 }, set!.Roles.Select(r => r.Category).OrderBy(x => x));
            Assert.Equal((Gender.Female, 0), (set.Roles.Single(r => r.Category == 281).Gender, set.Roles.Single(r => r.Category == 281).Ordinal));
            Assert.Equal((Gender.Female, 1), (set.Roles.Single(r => r.Category == 282).Gender, set.Roles.Single(r => r.Category == 282).Ordinal));
            Assert.Equal(Gender.Male, set.Roles.Single(r => r.Category == 283).Gender);
            Assert.Equal("Double Blowjob", set.Name);
        }

        [Fact]
        public void MultiRole_Group10_LetterAfterName()
        {
            var set = SetWith(10, 225);
            Assert.NotNull(set);
            Assert.Equal(new[] { 225, 226, 227 }, set!.Roles.Select(r => r.Category).OrderBy(x => x));
        }

        [Fact]
        public void MultiRole_Group737_JapaneseLabels()
        {
            var set = SetWith(737, 1);
            Assert.NotNull(set);
            Assert.Equal(new[] { 1, 2, 3 }, set!.Roles.Select(r => r.Category).OrderBy(x => x));
            Assert.Equal(Gender.Female, set.Roles.Single(r => r.Category == 1).Gender);
            Assert.Equal((Gender.Male, 1), (set.Roles.Single(r => r.Category == 3).Gender, set.Roles.Single(r => r.Category == 3).Ordinal));
        }

        [Fact]
        public void Lesbian_Group9_AB()
        {
            var set = SetWith(9, 215);
            Assert.NotNull(set);
            Assert.Equal(new[] { 215, 216 }, set!.Roles.Select(r => r.Category).OrderBy(x => x));
        }

        // ------------------------------------------------------------------ against the v1 grouping of the same install

        private static List<HashSet<AnimRef>> LegacyCards(System.Func<HashSet<AnimRef>, bool> filter)
        {
            var root = MiniJson.Obj(MiniJson.Parse(TestData.LegacyJson));
            var list = new List<HashSet<AnimRef>>();
            foreach (var g in MiniJson.GetList(root, "displayGroups"))
            {
                var set = new HashSet<AnimRef>();
                foreach (var m in MiniJson.GetList(MiniJson.Obj(g), "members"))
                    if (AnimRef.TryParse(MiniJson.GetString(MiniJson.Obj(m), "ref"), out var r)) set.Add(r);
                if (filter(set)) list.Add(set);
            }
            return list;
        }

        private static int Reproduced(List<HashSet<AnimRef>> legacy)
        {
            int n = 0;
            foreach (var set in legacy)
            {
                var c = Real.CardOf.TryGetValue(set.First(), out var card) ? card : null;
                if (c != null && c.Members.Count == set.Count && c.Members.All(m => set.Contains(m.Ref))) n++;
            }
            return n;
        }

        [Fact]
        public void Cards_ReproduceLegacyCrossGroup()
        {
            var legacy = LegacyCards(s => s.Select(r => r.Group).Distinct().Count() == 2
                                          && s.Select(r => r.Category).Distinct().Count() == 1
                                          && s.Select(r => r.No).Distinct().Count() == 1);
            Assert.Equal(3832, legacy.Count);
            int n = Reproduced(legacy);
            Assert.True(n >= 3500, "reproduced " + n + " of " + legacy.Count);
        }

        [Fact]
        public void Cards_ReproduceLegacyInGroup()
        {
            var legacy = LegacyCards(s => s.Select(r => r.Group).Distinct().Count() == 1
                                          && s.Select(r => r.Category).Distinct().Count() > 1);
            int n = Reproduced(legacy);
            Assert.True(n >= 600, "reproduced " + n + " of " + legacy.Count);
        }
    }
}
