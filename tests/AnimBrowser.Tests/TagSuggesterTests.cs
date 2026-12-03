using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Tags;
using Xunit;

namespace AnimBrowser.Tests
{
    public class TagSuggesterTests
    {
        [Fact]
        public void Suggest_LoopIdleWalk_FromEnglishAndTranslatedNames()
        {
            var items = new[]
            {
                ("a", "Slow Loop", "Special H / Doggy"),
                ("b", "待機", "Basic"),
                ("c", "Walking", "Basic"),
                ("d", "歩く", "Basic"),
                ("e", "Loophole", "Basic"),     // "loop" inside another word is no hit
            };
            var s = TagSuggester.Suggest(items, new[] { "Idle" });
            Assert.Equal(new[] { "a" }, s.Single(x => x.Tag == "Loop").Keys);
            Assert.Equal(new[] { "b" }, s.Single(x => x.Tag == "Idle").Keys);
            Assert.False(s.Single(x => x.Tag == "Idle").IsNew);
            Assert.True(s.Single(x => x.Tag == "Walk").IsNew);
            Assert.Equal(new[] { "c", "d" }, s.Single(x => x.Tag == "Walk").Keys.OrderBy(k => k));
            Assert.Contains("walking", s.Single(x => x.Tag == "Walk").Reason);
            Assert.Contains(s, x => x.Tag == "Sex" && x.Keys.Contains("a")); // from the path "Doggy"
        }

        [Fact]
        public void Suggest_SkipsTagsTheItemAlreadyHas()
        {
            var s = TagSuggester.Suggest(new[] { ("a", "Slow Loop", "") }, new string[0], key => new[] { "loop" });
            Assert.DoesNotContain(s, x => x.Tag == "Loop");
        }

        [Fact]
        public void WordList_LoadsFromResource()
        {
            Assert.True(TagSuggester.WordCount > 40);
        }
    }
}
