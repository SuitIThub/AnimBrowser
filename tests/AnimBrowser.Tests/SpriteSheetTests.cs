using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using Xunit;

namespace AnimBrowser.Tests
{
    public sealed class SpriteSheetTests
    {
        [Fact]
        public void Grid_NearSquare()
        {
            Assert.Equal(4, SheetGrid.Columns(16));
            Assert.Equal(4, SheetGrid.Rows(16));
            Assert.Equal(4, SheetGrid.Columns(10));
            Assert.Equal(3, SheetGrid.Rows(10));
            Assert.Equal(1, SheetGrid.Columns(1));
            Assert.Equal(1, SheetGrid.Rows(1));
        }

        [Fact]
        public void Grid_UvOfFirstFrameIsTopLeft()
        {
            // Unity UV: origin bottom-left; frame 0 is drawn at the top-left of the sheet
            var (x, y, w, h) = SheetGrid.Uv(0, 4, 4);
            Assert.Equal(0f, x, 4);
            Assert.Equal(0.75f, y, 4);
            Assert.Equal(0.25f, w, 4);
            Assert.Equal(0.25f, h, 4);
            var (x5, y5, _, _) = SheetGrid.Uv(5, 4, 4); // second row, second column
            Assert.Equal(0.25f, x5, 4);
            Assert.Equal(0.5f, y5, 4);
        }

        [Fact]
        public void Meta_RoundTrip_AndBrokenIsNull()
        {
            var m = new SheetMeta { FrameW = 144, FrameH = 256, Cols = 7 };
            m.PhaseFrames.AddRange(new[] { 16, 16, 16 });
            m.PhaseSeconds.AddRange(new[] { 1.5f, 3f, 2f });
            var back = SheetMeta.Parse(m.ToJson());
            Assert.NotNull(back);
            Assert.Equal(144, back!.FrameW);
            Assert.Equal(256, back.FrameH);
            Assert.Equal(7, back.Cols);
            Assert.Equal(new[] { 16, 16, 16 }, back.PhaseFrames);
            Assert.Equal(new[] { 1.5f, 3f, 2f }, back.PhaseSeconds);
            Assert.Equal(48, back.Total);
            Assert.Null(SheetMeta.Parse(null));
            Assert.Null(SheetMeta.Parse("{broken"));
            Assert.Null(SheetMeta.Parse("{\"frameW\":0,\"frameH\":10,\"cols\":1,\"phaseFrames\":[1],\"phaseSeconds\":[1]}"));
        }

        [Fact]
        public void Meta_FrameAt_PlaysPhasesInOrderAndWraps()
        {
            var m = new SheetMeta { FrameW = 10, FrameH = 10, Cols = 4 };
            m.PhaseFrames.AddRange(new[] { 4, 8 });
            m.PhaseSeconds.AddRange(new[] { 1f, 2f });
            Assert.Equal(0, m.FrameAt(0f));
            Assert.Equal(3, m.FrameAt(0.99f));
            Assert.Equal(4, m.FrameAt(1.0f));     // second phase starts
            Assert.Equal(11, m.FrameAt(2.99f));
            Assert.Equal(0, m.FrameAt(3.0f));     // wraps
            Assert.Equal(5, m.FrameAt(4.3f));
        }

        [Fact]
        public void Timing_FrameTimesAndSpeed()
        {
            Assert.Equal(new[] { 0.125f, 0.375f, 0.625f, 0.875f }, SheetTiming.FrameTimes(4));
            Assert.Equal(2.5f, SheetTiming.SpeedFor(20f, 8f), 3);
            Assert.Equal(1f, SheetTiming.SpeedFor(3f, 8f));
            Assert.Equal(1f, SheetTiming.SpeedFor(0f, 8f));
        }

        private static List<V3> Line(float step, int n) => Enumerable.Range(0, n).Select(i => new V3(i * step, 1f, 0f)).ToList();

        [Fact]
        public void Follow_WalkingOnlyWhenTheCentreLeavesTheSpot()
        {
            Assert.False(CameraFollow.IsWalking(Line(0.01f, 16), 1.6f, 0.35f)); // sways 15 cm
            Assert.True(CameraFollow.IsWalking(Line(0.2f, 16), 1.6f, 0.35f));   // walks 3 m
            Assert.False(CameraFollow.IsWalking(new List<V3>(), 1.6f, 0.35f));
        }

        [Fact]
        public void Follow_OffsetsAreMeanRelativeAndSmoothed()
        {
            var c = Line(0.2f, 16);
            var raw = CameraFollow.Offsets(c, 0f);
            Assert.Equal(0f, raw.Sum(o => o.X), 3);
            Assert.Equal(c[0].X - c.Average(v => v.X), raw[0].X, 3);
            Assert.Equal(0f, raw[0].Y, 3); // height stays: only the ground plane is followed
            // a jitter is smoothed out
            var jitter = Enumerable.Range(0, 16).Select(i => new V3(i % 2 == 0 ? 0f : 0.3f, 1f, 0f)).ToList();
            var smooth = CameraFollow.Offsets(jitter, 0.8f);
            var rough = CameraFollow.Offsets(jitter, 0f);
            // the ends are kept as measured (a steady walk must keep its path); the inside is smoothed
            Assert.True(smooth.Skip(1).Take(14).Max(o => System.Math.Abs(o.X)) < rough.Skip(1).Take(14).Max(o => System.Math.Abs(o.X)));
        }

        [Fact]
        public void Timing_FramesFollowTheFrameRate()
        {
            Assert.Equal(20, SheetTiming.FramesFor(2f, 10));
            Assert.Equal(23, SheetTiming.FramesFor(2.25f, 10)); // rounded up: no part of the cycle is left out
            Assert.Equal(4, SheetTiming.FramesFor(0.1f, 10));   // a very short clip still plays
            Assert.Equal(4, SheetTiming.FramesFor(float.NaN, 10));
            Assert.Equal(240, SheetTiming.FramesFor(20f, 30));  // at most 8 s at 30 fps
        }

        [Fact]
        public void Grid_MaxFramesKeepTheSheetWithinTheTextureLimit()
        {
            Assert.Equal(342, SheetGrid.MaxFrames(256, 455, 8192));
            Assert.Equal(90, SheetGrid.MaxFrames(512, 910, 8192));
            int n = SheetGrid.MaxFrames(512, 910, 8192);
            Assert.True(SheetGrid.Columns(n) * 512 <= 8192 && SheetGrid.Rows(n) * 910 <= 8192);
            Assert.True(SheetGrid.Rows(n + 1) * 910 > 8192 || SheetGrid.Columns(n + 1) * 512 > 8192);
        }

        [Fact]
        public void Timing_UnusableLengthsGiveAUsableCycle()
        {
            // a paused animator reports an endless state length
            Assert.Equal(1f, SheetTiming.SpeedFor(float.PositiveInfinity, 8f));
            Assert.Equal(1f, SheetTiming.SpeedFor(float.NaN, 8f));
            Assert.Equal(2f, SheetTiming.CycleSeconds(float.PositiveInfinity));
            Assert.Equal(2f, SheetTiming.CycleSeconds(float.NaN));
            Assert.Equal(2f, SheetTiming.CycleSeconds(0.01f));
            Assert.Equal(3.5f, SheetTiming.CycleSeconds(3.5f));
        }

        [Fact]
        public void Meta_NotANumberIsRejected()
        {
            Assert.Null(SheetMeta.Parse("{\"frameW\":10,\"frameH\":10,\"cols\":1,\"phaseFrames\":[1],\"phaseSeconds\":[NaN]}"));
        }

        // one body (head and feet) per sample, the body moved by step metres along x each sample
        private static List<List<Sphere>> Body(float step, int n) => Enumerable.Range(0, n)
            .Select(i => new List<Sphere> { new Sphere(new V3(i * step, 1.6f, 0f), 0.15f), new Sphere(new V3(i * step, 0.1f, 0f), 0.1f) })
            .ToList();

        [Fact]
        public void Plan_StandingFramesEverything_WalkingOnlyTheBody()
        {
            var stand = CameraFollow.Plan(Body(0.01f, 8), 0.35f);
            Assert.Null(stand.Follow);
            Assert.Equal(16, stand.Framing.Count);

            var walk = CameraFollow.Plan(Body(0.5f, 8), 0.35f);
            Assert.NotNull(walk.Follow);
            // the spheres to frame are the body at one spot: the 3.5 m walk is gone
            float span = walk.Framing.Max(s => s.C.X) - walk.Framing.Min(s => s.C.X);
            Assert.True(span < 0.5f, "span " + span);
            // the still (sample in the middle of the cycle) is framed where the body is then
            var mid = CameraFollow.OffsetAt(AnimCapturePlanner.SampleTimes(8), walk.Follow!, 0.5f);
            float meanX = Enumerable.Range(0, 8).Average(i => i * 0.5f);
            Assert.True(System.Math.Abs(4 * 0.5f - meanX - mid.X) < 0.6f, "mid " + mid.X);
        }

        [Fact]
        public void Follow_OffsetAtGoesOnAfterTheLastSample()
        {
            var times = new[] { 0f, 0.25f, 0.5f, 0.75f };
            var off = new[] { new V3(0, 0, 0), new V3(1, 0, 0), new V3(2, 0, 0), new V3(3, 0, 0) };
            Assert.Equal(0.5f, CameraFollow.OffsetAt(times, off, 0.125f).X, 3);
            Assert.Equal(2f, CameraFollow.OffsetAt(times, off, 0.5f).X, 3);
            // a walking body is further on at the end of the cycle, not back at the start
            Assert.Equal(3.5f, CameraFollow.OffsetAt(times, off, 0.875f).X, 3);
            Assert.Equal(4f, CameraFollow.OffsetAt(times, off, 1.0f).X, 3);
            Assert.Equal(4f, CameraFollow.OffsetAt(times, off, 1.3f).X, 3); // never past the end of the cycle
            Assert.Equal(0f, CameraFollow.OffsetAt(new float[0], new V3[0], 0.3f).X);
        }
    }
}
