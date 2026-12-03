using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Xunit;

namespace AnimBrowser.Tests
{
    public class LibraryBuilderTests
    {
        private static readonly Func<string, string> Same = s => s;
        private static AutoLayout? _auto;
        private static AutoLayout Auto => _auto ??= AutoOrganizer.Run(TestData.Hs2);

        private static LibraryTree Build(LibraryData d) => LibraryBuilder.Build(TestData.Hs2, Auto, d, Same);

        private static IEnumerable<LibraryNode> All(LibraryNode n)
        {
            yield return n;
            foreach (var c in n.Children)
                foreach (var x in All(c)) yield return x;
        }

        private static void AssertEachCategoryOnce(LibraryTree t)
        {
            foreach (var n in All(t.Root))
                foreach (var c in n.Children)
                    Assert.Same(n, c.Parent);
            var seen = new Dictionary<long, string>();
            foreach (var n in All(t.Root))
                foreach (var c in n.Cats)
                {
                    long k = CatalogSnapshot.CatKey(c.Group, c.Id);
                    Assert.False(seen.ContainsKey(k), c.Group + "/" + c.Id + " in " + n.Id + " and " + (seen.TryGetValue(k, out var o) ? o : ""));
                    seen[k] = n.Id;
                }
            Assert.Equal(TestData.Hs2.Categories.Count, seen.Count);
        }

        // ------------------------------------------------------------------ invariants

        [Fact]
        public void Builder_EachRawCategoryExactlyOnce_Empty()
        {
            AssertEachCategoryOnce(Build(new LibraryData()));
        }

        [Fact]
        public void Builder_EachRawCategoryExactlyOnce_AfterRandomEdits()
        {
            var rnd = new Random(7);
            var d = new LibraryData();
            var t = Build(d);
            var ids = All(t.Root).Where(n => n.Kind != NodeKind.Root).Select(n => n.Id).ToList();
            var folders = new List<string>();
            for (int i = 0; i < 6; i++) folders.Add(d.CreateFolder("F" + i, i > 0 && rnd.Next(2) == 0 ? folders[rnd.Next(folders.Count)] : null));
            for (int i = 0; i < 60; i++)
                d.Move(ids[rnd.Next(ids.Count)], folders[rnd.Next(folders.Count)], out _);
            d.DeleteFolder(folders[2]);
            AssertEachCategoryOnce(Build(d));
        }

        // ------------------------------------------------------------------ automatic shape

        [Fact]
        public void Builder_PairIsOneNodeWithCombinedCategories()
        {
            var t = Build(new LibraryData());
            var pair = t.ById["ap:7+8"];
            Assert.Equal("Special H", pair.Name);
            var sixtyNine = pair.Children.Single(c => c.Name == "69");
            Assert.Contains(sixtyNine.Cats, c => c.Group == 7 && c.Id == 201);
            Assert.Contains(sixtyNine.Cats, c => c.Group == 8 && c.Id == 201);
            // female-only categories of the pair stay inside it
            Assert.Contains(pair.Children, c => c.Name == "Crouch Masturbation");
        }

        [Fact]
        public void Builder_RoleSetIsOneCategory()
        {
            var t = Build(new LibraryData());
            var n = t.NodeOfCategory(29, 281);
            Assert.Equal(new[] { 281, 282, 283 }, n.Cats.Select(c => c.Id).OrderBy(x => x));
            Assert.Equal("Double Blowjob", n.Name);
        }

        [Fact]
        public void Builder_SingleChildLevelsCollapsed()
        {
            var t = Build(new LibraryData());
            // "Machine H" (group 16) has one category: the group node shows the animations itself
            var g = t.ById["g:16"];
            Assert.Empty(g.Children);
            Assert.NotEmpty(g.Cats);
        }

        [Fact]
        public void Builder_SameNameCategoriesMergedInGroup()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 1, Name = "Pack" });
            s.Categories.Add(new CatCategory { Group = 1, Id = 1, Name = "Dance", Order = 0 });
            s.Categories.Add(new CatCategory { Group = 1, Id = 2, Name = "dance", Order = 1 });
            s.Categories.Add(new CatCategory { Group = 1, Id = 3, Name = "Walk", Order = 2 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 1, 0), Name = "a" });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 2, 0), Name = "b" });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 3, 0), Name = "c" });
            s.Seal();
            var t = LibraryBuilder.Build(s, AutoOrganizer.Run(s), new LibraryData(), Same);
            var g = t.ById["g:1"];
            Assert.Equal(2, g.Children.Count);
            Assert.Equal(2, g.Children[0].Cats.Count);
        }

        [Fact]
        public void Builder_SameNameMerge_CanBeRejectedPerCategory()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 1, Name = "Pack" });
            s.Categories.Add(new CatCategory { Group = 1, Id = 1, Name = "Dance", Order = 0 });
            s.Categories.Add(new CatCategory { Group = 1, Id = 2, Name = "dance", Order = 1 });
            s.Categories.Add(new CatCategory { Group = 1, Id = 3, Name = "Walk", Order = 2 });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 1, 0), Name = "a" });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 2, 0), Name = "b" });
            s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 3, 0), Name = "c" });
            s.Seal();
            var d = new LibraryData();
            d.Reject(LibraryData.NoNameMergeId("c:1:2"));
            var t = LibraryBuilder.Build(s, AutoOrganizer.Run(s), d, Same);
            var g = t.ById["g:1"];
            Assert.Equal(3, g.Children.Count);
            Assert.All(g.Children, c => Assert.Single(c.Cats));
            Assert.Equal("c:1:2", t.NodeOfCategory(1, 2).Id);
            d.Unreject(LibraryData.NoNameMergeId("c:1:2"));
            Assert.Equal(2, LibraryBuilder.Build(s, AutoOrganizer.Run(s), d, Same).ById["g:1"].Children.Count);
        }

        // ------------------------------------------------------------------ user edits

        [Fact]
        public void Library_MoveFolderIntoDescendant_Refused()
        {
            var d = new LibraryData();
            var a = d.CreateFolder("A", null);
            var b = d.CreateFolder("B", a);
            Assert.False(d.Move(a, b, out var reason));
            Assert.False(string.IsNullOrEmpty(reason));
            Assert.False(d.Move(a, a, out _));
        }

        [Fact]
        public void Library_FolderNestingAndMove()
        {
            var d = new LibraryData();
            var a = d.CreateFolder("A", null);
            var b = d.CreateFolder("B", a);
            Assert.True(d.Move("ap:7+8", b, out _));
            var t = Build(d);
            Assert.Equal("f:" + b.Substring(2), t.ById["ap:7+8"].Parent!.Id);
            Assert.Equal(a, t.ById[b].Parent!.Id);
            Assert.Equal("root", t.ById[a].Parent!.Id);
            Assert.DoesNotContain(t.Root.Children, n => n.Id == "ap:7+8");
        }

        [Fact]
        public void Library_DeleteFolder_ContentsGoBack()
        {
            var d = new LibraryData();
            var a = d.CreateFolder("A", null);
            var b = d.CreateFolder("B", a);
            d.Move("ap:7+8", b, out _);
            d.DeleteFolder(a);
            var t = Build(d);
            Assert.False(t.ById.ContainsKey(a));
            Assert.Equal("root", t.ById[b].Parent!.Id); // sub-folder moves up
            d.DeleteFolder(b);
            t = Build(d);
            Assert.Equal("root", t.ById["ap:7+8"].Parent!.Id);
        }

        [Fact]
        public void Library_UniteGroups_OneNodeSameNameCategoriesMerged()
        {
            var d = new LibraryData();
            var id = d.UniteGroups("Special H", new[] { "ap:7+8", "ap:26+27" });
            var t = Build(d);
            var n = t.ById[id];
            Assert.Equal("Special H", n.Name);
            Assert.False(t.ById.ContainsKey("ap:7+8"));
            Assert.Contains(n.Children, c => c.Cats.Any(x => x.Group == 26));
            AssertEachCategoryOnce(t);
        }

        [Fact]
        public void Library_UniteCategories()
        {
            var d = new LibraryData();
            var t0 = Build(d);
            var a = t0.NodeOfCategory(15, 16).Id;
            var b = t0.NodeOfCategory(15, 17).Id;
            var id = d.UniteCategories("Fighting", new[] { a, b });
            var t = Build(d);
            Assert.Same(t.NodeOfCategory(15, 16), t.NodeOfCategory(15, 17));
            Assert.Equal("Fighting", t.ById[id].Name);
            AssertEachCategoryOnce(t);
        }

        [Fact]
        public void Library_RejectPair_GroupsBecomeSeparate()
        {
            var d = new LibraryData();
            d.Reject("ap:7+8");
            var t = Build(d);
            Assert.True(t.ById.ContainsKey("g:7"));
            Assert.True(t.ById.ContainsKey("g:8"));
            Assert.DoesNotContain(t.Cards, c => c.Members.Any(m => m.Ref == new AnimRef(7, 201, 0)) && c.Members.Any(m => m.Ref == new AnimRef(8, 201, 0)));
        }

        [Fact]
        public void Library_Rename()
        {
            var d = new LibraryData();
            d.Rename("ap:7+8", "Specials");
            Assert.Equal("Specials", Build(d).ById["ap:7+8"].Name);
        }

        // ------------------------------------------------------------------ cards and entries

        [Fact]
        public void Card_UserOverridesAuto()
        {
            var d = new LibraryData();
            var own = new CardData { Id = "u1", Name = "Mine" };
            own.Members.Add(new CardMember { Ref = new AnimRef(7, 201, 0), Gender = Gender.Female });
            own.Members.Add(new CardMember { Ref = new AnimRef(7, 201, 1), Gender = Gender.Female, Ordinal = 1 });
            d.AddCard(own);
            var t = Build(d);
            Assert.Same(t.CardOf[new AnimRef(7, 201, 0)], t.CardOf[new AnimRef(7, 201, 1)]);
            Assert.Equal("Mine", t.CardOf[new AnimRef(7, 201, 0)].Name);
            // the auto card 7/201/0+8/201/0 is gone: 8/201/0 stands alone
            Assert.False(t.CardOf.ContainsKey(new AnimRef(8, 201, 0)));
        }

        [Fact]
        public void Card_RejectedAutoNotShown()
        {
            var d = new LibraryData();
            var auto = Auto.CardOf[new AnimRef(7, 201, 0)];
            d.Reject(auto.Id);
            var t = Build(d);
            Assert.False(t.CardOf.ContainsKey(new AnimRef(7, 201, 0)));
            var entries = t.EntriesOf(t.NodeOfCategory(7, 201), SortMode.Mod, null);
            Assert.Contains(entries, e => e.Card == null && e.Single == new AnimRef(7, 201, 0));
            Assert.Contains(entries, e => e.Card == null && e.Single == new AnimRef(8, 201, 0));
        }

        [Fact]
        public void Sort_ModOrder_FollowsListFile()
        {
            var t = Build(new LibraryData());
            var names = t.EntriesOf(t.NodeOfCategory(7, 202), SortMode.Mod, null).Select(e => t.EntryName(e)).Take(4).ToArray();
            Assert.Equal(new[] { "About To Begin", "Slow Loop", "Medium Loop", "Fast Loop" }, names);
        }

        [Fact]
        public void Sort_ModOrder_FastSlowLoopAdjacent()
        {
            var s = new CatalogSnapshot();
            s.Groups.Add(new CatGroup { Id = 1, Name = "Pack" });
            s.Categories.Add(new CatCategory { Group = 1, Id = 1, Name = "Doggy" });
            string[] names = { "Slow Loop f", "Slow Loop m", "Fast Loop f", "Fast Loop m", "Climax" };
            int[] nos = { 40, 3, 17, 8, 1 };
            for (int i = 0; i < names.Length; i++)
                s.Anims.Add(new CatAnim { Ref = new AnimRef(1, 1, nos[i]), Name = names[i], Sort = i, Order = i });
            s.Seal();
            var t = LibraryBuilder.Build(s, AutoOrganizer.Run(s), new LibraryData(), Same);
            var e = t.EntriesOf(t.NodeOfCategory(1, 1), SortMode.Mod, null);
            Assert.Equal(new[] { "Slow Loop", "Fast Loop", "Climax" }, e.Select(x => t.EntryName(x)));
        }

        [Fact]
        public void Sort_Name()
        {
            var t = Build(new LibraryData());
            var names = t.EntriesOf(t.NodeOfCategory(7, 202), SortMode.Name, null).Select(e => t.EntryName(e)).ToList();
            Assert.Equal(names.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase), names);
        }

        [Fact]
        public void Entries_CardShownOnce()
        {
            var t = Build(new LibraryData());
            var entries = t.EntriesOf(t.NodeOfCategory(7, 201), SortMode.Mod, null);
            Assert.Single(entries, e => e.Card != null && e.Card.Members.Any(m => m.Ref == new AnimRef(7, 201, 0)));
            Assert.DoesNotContain(entries, e => e.Card == null && e.Single == new AnimRef(8, 201, 0));
        }

        [Fact]
        public void Builder_MissingRefsKeptAndNewAnimsPlaced()
        {
            var d = new LibraryData();
            var f = d.CreateFolder("Gone", null);
            d.Move("g:99999", f, out _);
            var own = new CardData { Id = "u2", Name = "ghost" };
            own.Members.Add(new CardMember { Ref = new AnimRef(99999, 1, 0) });
            own.Members.Add(new CardMember { Ref = new AnimRef(99999, 1, 1) });
            d.AddCard(own);
            var t = Build(d);
            AssertEachCategoryOnce(t);
            var round = LibraryData.FromJson(d.ToJson());
            Assert.Contains(round.Folders.Single().Contents, x => x == "g:99999");
            Assert.Contains(round.Cards, c => c.Id == "u2");
        }

        [Fact]
        public void Json_RoundTrip()
        {
            var d = new LibraryData();
            var a = d.CreateFolder("A \"q\"", null);
            d.CreateFolder("B", a);
            d.UniteGroups("U", new[] { "g:15", "g:16" });
            d.UniteCategories("C", new[] { "c:0:1", "c:0:2" });
            d.Rename("g:0", "Chars");
            d.Reject("ap:1+2");
            d.Confirmed.Add("auto:x");
            d.HideNonStudio = true;
            var b = LibraryData.FromJson(d.ToJson());
            Assert.Equal(d.ToJson(), b.ToJson());
        }
    }
}
