using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using Xunit;

namespace AnimBrowser.Tests
{
    public sealed class AnimCapturePlannerTests
    {
        private static CaptureEntryIn E(string key, int ownGen = 0, bool hasOwn = false, bool hasOld = false) =>
            new CaptureEntryIn { Key = key, Name = "n" + key, HasOwnImage = hasOwn, OwnImageGen = ownGen, HasOldImage = hasOld };

        [Fact]
        public void Classes_follow_images_and_mark()
        {
            var plan = AnimCapturePlanner.Plan(new[]
            {
                E("a"),
                E("b", hasOld: true),
                E("c", hasOwn: true, ownGen: 3),
                E("d", hasOwn: true, ownGen: 2),
                E("e", hasOwn: true),
            }, currentGen: 3, reasonOf: _ => null);
            Assert.Equal(new[] { CaptureClass.NoImage, CaptureClass.OldImage, CaptureClass.AutoCaptured, CaptureClass.OldImage, CaptureClass.OldImage },
                plan.Jobs.Select(j => j.Class).ToArray());
        }

        [Fact]
        public void Entries_that_cannot_be_put_on_the_characters_are_skipped_with_the_reason()
        {
            var plan = AnimCapturePlanner.Plan(new[] { E("a"), E("b") }, 1, k => k == "b" ? "needs a male character" : null);
            Assert.Equal(new[] { "a" }, plan.Jobs.Select(j => j.Key).ToArray());
            var skip = Assert.Single(plan.Skipped);
            Assert.Equal("nb", skip.Name);
            Assert.Equal("needs a male character", skip.Reason);
        }

        [Fact]
        public void Duplicate_keys_become_one_job()
        {
            var plan = AnimCapturePlanner.Plan(new[] { E("a"), E("a") }, 1, _ => null);
            Assert.Single(plan.Jobs);
        }

        [Fact]
        public void Chosen_classes_filter_the_jobs()
        {
            var plan = AnimCapturePlanner.Plan(new[] { E("a"), E("b", hasOld: true) }, 1, _ => null);
            Assert.Equal(1, plan.Count(new HashSet<CaptureClass> { CaptureClass.NoImage }));
            Assert.Equal(new[] { "b" }, plan.Chosen(new HashSet<CaptureClass> { CaptureClass.OldImage }).Select(j => j.Key).ToArray());
        }

        [Fact]
        public void Sample_times_spread_evenly_over_one_cycle()
        {
            Assert.Equal(new[] { 0f, 0.125f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 0.875f }, AnimCapturePlanner.SampleTimes(8));
            Assert.Equal(new[] { 0.5f }, AnimCapturePlanner.SampleTimes(0));
        }
    }
}
