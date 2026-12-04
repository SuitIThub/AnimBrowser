using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using Xunit;

namespace AnimBrowser.Tests
{
    /// <summary>Fixes from the final whole-branch review.</summary>
    public sealed class FinalReviewFixTests
    {
        private static CardMember M(int no, Gender g, int ord) => new CardMember { Ref = new AnimRef(1, 1, no), Gender = g, Ordinal = ord };

        // Important 1: a single member's play button gives the role only to the fitting character (v1 ApplyGroupMember)
        [Fact]
        public void MemberTargets_RoleGoesToTheFittingCharacterOnly()
        {
            var females = new[] { 10, 11 };
            var males = new[] { 20 };
            var anyone = new[] { 10, 11, 20 };
            Assert.Equal(new[] { 11 }, RoleAssign.MemberTargets(M(1, Gender.Female, 1), females, males, anyone));
            Assert.Equal(new[] { 20 }, RoleAssign.MemberTargets(M(2, Gender.Male, 0), females, males, anyone));
            Assert.Equal(new[] { 20 }, RoleAssign.MemberTargets(M(3, Gender.Male, 3), females, males, anyone)); // past the end → first
            Assert.Equal(new[] { 10, 11, 20 }, RoleAssign.MemberTargets(M(4, Gender.Unknown, 0), females, males, anyone));
            Assert.Equal(new[] { 10 }, RoleAssign.MemberTargets(M(5, Gender.Male, 0), females, new int[0], anyone)); // no male → first of all
            Assert.Empty(RoleAssign.MemberTargets(M(6, Gender.Female, 0), new int[0], new int[0], new int[0]));
        }

        // Important 3: editing a card while some mods are missing keeps the missing members
        [Fact]
        public void CardEdit_KeepsMembersThatAreNotInstalled()
        {
            var stored = new CardData { Id = "u:1", Name = "c" };
            stored.Members.Add(M(1, Gender.Female, 0));
            stored.Members.Add(M(2, Gender.Male, 0));
            stored.Members.Add(M(3, Gender.Male, 1)); // not installed
            var edited = new CardData { Id = "u:1", Name = "c" };
            edited.Members.Add(M(1, Gender.Female, 0));
            edited.Members.Add(M(2, Gender.Unknown, 0));
            var merged = CardData.WithAbsentMembers(edited, stored, r => r.No != 3);
            Assert.Equal(new[] { 1, 2, 3 }, merged.Members.Select(m => m.Ref.No).ToArray());
            Assert.Equal(Gender.Unknown, merged.Members[1].Gender);
            // a member the user removed that is installed stays removed
            var removed = new CardData { Id = "u:1" };
            removed.Members.Add(M(1, Gender.Female, 0));
            Assert.Equal(new[] { 1, 3 }, CardData.WithAbsentMembers(removed, stored, r => r.No != 3).Members.Select(m => m.Ref.No).ToArray());
            Assert.Equal(new[] { 1 }, CardData.WithAbsentMembers(removed, null, r => true).Members.Select(m => m.Ref.No).ToArray());
        }

        // Important 4: an automatic card turned into an own card keeps its tags and its star
        [Fact]
        public void TagStore_MoveKey_TakesTagsAndFavourite()
        {
            var s = AnimTagStore.Parse(null, null);
            s.Add("auto:a", "Sofa");
            s.Add("new", "Old");
            s.SetFavorite("auto:a", true);
            s.MoveKey("auto:a", "new");
            Assert.Empty(s.TagsOf("auto:a"));
            Assert.False(s.IsFavorite("auto:a"));
            Assert.Equal(new[] { "Old", "Sofa" }, s.TagsOf("new").OrderBy(t => t).ToArray());
            Assert.True(s.IsFavorite("new"));
        }

        // Important 5: a broken library file is recognised (so it is never silently overwritten)
        [Fact]
        public void Library_TryFromJson_RefusesBrokenText()
        {
            Assert.False(LibraryData.TryFromJson("{\"folders\": [", out _));
            Assert.False(LibraryData.TryFromJson("[1,2]", out _));
            Assert.True(LibraryData.TryFromJson(new LibraryData().ToJson(), out var d));
            Assert.NotNull(d);
        }

        // Important 6: v1's "hide animations Studio does not list" comes over (v1 default: on)
        [Fact]
        public void LegacyOptions_HideNonStudio()
        {
            Assert.True(LegacyImport.HideNonStudioFromOptions(null));
            Assert.True(LegacyImport.HideNonStudioFromOptions("{broken"));
            Assert.False(LegacyImport.HideNonStudioFromOptions("{\"hideNonStudioCatalogAnimations\":false}"));
            Assert.True(LegacyImport.HideNonStudioFromOptions("{\"hideNonStudioCatalogAnimations\":true}"));
        }

        // Important 7: the one-time v1 import keeps cards and names of mods that are not installed right now
        [Fact]
        public void LegacyImport_KeepsRefsThatAreNotInstalled()
        {
            var snap = TestData.Hs2;
            var auto = AutoOrganizer.Run(snap);
            var a = snap.Anims[0].Ref;
            var missing = new AnimRef(99999, 1, 1);
            var missing2 = new AnimRef(99999, 1, 2);
            var missing3 = new AnimRef(99999, 1, 3);
            string json = "{\"displayGroups\":[{\"id\":\"g1\",\"name\":\"Gone\",\"members\":[" +
                          "{\"ref\":\"" + a.Key + "\",\"gender\":1,\"ord\":0,\"phase\":0}," +
                          "{\"ref\":\"" + missing.Key + "\",\"gender\":0,\"ord\":0,\"phase\":0}]}," +
                          "{\"id\":\"g2\",\"name\":\"AllGone\",\"members\":[" +
                          "{\"ref\":\"" + missing3.Key + "\",\"gender\":1,\"ord\":0,\"phase\":0}," +
                          "{\"ref\":\"" + missing2.Key + "\",\"gender\":0,\"ord\":0,\"phase\":0}]}]," +
                          "\"displayNames\":[{\"key\":\"anim:" + missing.Key + "\",\"name\":\"My anim\"},{\"key\":\"group:99999\",\"name\":\"My mod\"}]}";
            var res = LegacyImport.Run(json, snap, auto);
            Assert.Contains(res.Data.Cards, c => c.Name == "Gone" && c.Members.Any(m => m.Ref == missing));
            Assert.Contains(res.Data.Cards, c => c.Name == "AllGone");
            Assert.Equal("My anim", res.Data.Renames[missing.Key]);
            Assert.Equal("My mod", res.Data.Renames["g:99999"]);
        }
    }
}
