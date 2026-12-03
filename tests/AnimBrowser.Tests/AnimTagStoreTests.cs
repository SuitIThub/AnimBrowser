using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using Xunit;

namespace AnimBrowser.Tests
{
    public class AnimTagStoreTests
    {
        [Fact]
        public void Tags_RoundTrip()
        {
            var s = new AnimTagStore();
            s.Add("7/201/0", "Loop");
            s.Add("7/201/0", "Sex");
            s.Add("auto:7/201/0+8/201/0", "Couple");
            s.Add("7/201/0", "loop"); // case-insensitive: no duplicate
            Assert.Equal(2, s.TagsOf("7/201/0").Count);
            var b = AnimTagStore.Parse(s.SerializeTags(), s.SerializeFavorites());
            Assert.Equal(new[] { "Loop", "Sex" }, b.TagsOf("7/201/0").OrderBy(x => x));
            Assert.Equal(new[] { "Couple" }, b.TagsOf("auto:7/201/0+8/201/0"));
            Assert.Empty(b.TagsOf("nothing"));
            b.Remove("7/201/0", "LOOP");
            Assert.Equal(new[] { "Sex" }, b.TagsOf("7/201/0"));
            Assert.Equal(new[] { "Couple", "Sex" }, b.AllTags.OrderBy(x => x));
        }

        [Fact]
        public void Favorites_RoundTrip()
        {
            var s = new AnimTagStore();
            s.SetFavorite("7/201/0", true);
            s.SetFavorite("u:abc", true);
            s.SetFavorite("u:abc", false);
            var b = AnimTagStore.Parse(s.SerializeTags(), s.SerializeFavorites());
            Assert.True(b.IsFavorite("7/201/0"));
            Assert.False(b.IsFavorite("u:abc"));
            Assert.Equal(1, b.FavoriteCount);
        }

        [Fact]
        public void Parse_ToleratesGarbage()
        {
            var b = AnimTagStore.Parse("junk\n\t\nkey\n", "\n\n");
            Assert.Empty(b.AllTags);
            Assert.Equal(0, b.FavoriteCount);
            b = AnimTagStore.Parse(null, null);
            Assert.Empty(b.AllTags);
        }

        [Fact]
        public void Tags_WithSeparatorsAreCleaned()
        {
            var s = new AnimTagStore();
            s.Add("a", " Two\tWords|x\n ");
            var b = AnimTagStore.Parse(s.SerializeTags(), "");
            Assert.Equal(new[] { "Two Words x" }, b.TagsOf("a"));
        }
    }
}
