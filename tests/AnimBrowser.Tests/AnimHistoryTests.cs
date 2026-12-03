using System;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using Xunit;

namespace AnimBrowser.Tests
{
    public class AnimHistoryTests
    {
        private DateTime _now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        private AnimHistory New() => new AnimHistory { Clock = () => _now };

        private static AnimState S(int no, float speed = 1f, float time = 0f) =>
            new AnimState { Anim = new AnimRef(7, 201, no), Speed = speed, Time = time, Fk = true };

        [Fact]
        public void Undo_Redo_PerCharacter()
        {
            var h = New();
            h.Push("Ann", S(0), "Apply");
            _now = _now.AddSeconds(5);
            h.Push("Ann", S(1), "Apply");
            h.Push("Bob", S(5), "Apply");
            Assert.True(h.CanUndo("Ann"));
            Assert.False(h.CanUndo("Bob"));
            Assert.Equal(0, h.Undo("Ann")!.Anim!.Value.No);
            Assert.Null(h.Undo("Ann"));
            Assert.Equal(1, h.Redo("Ann")!.Anim!.Value.No);
            Assert.Null(h.Redo("Ann"));
            Assert.Equal(5, h.Current("Bob")!.Anim!.Value.No);
            // a new action after undo drops the redo branch
            h.Undo("Ann");
            h.Push("Ann", S(9), "Apply");
            Assert.False(h.CanRedo("Ann"));
            Assert.Equal(new[] { 0, 9 }, h.Timeline("Ann").Select(e => e.State.Anim!.Value.No));
        }

        [Fact]
        public void SpeedChanges_Coalesce()
        {
            var h = New();
            h.Push("Ann", S(0), "Apply");
            _now = _now.AddSeconds(3);
            h.Push("Ann", S(0, 1.2f), "Speed");
            _now = _now.AddSeconds(1);
            h.Push("Ann", S(0, 1.5f), "Speed");
            _now = _now.AddSeconds(1);
            h.Push("Ann", S(0, 1.5f, 0.3f), "Time");
            Assert.Equal(2, h.Timeline("Ann").Count);
            Assert.Equal(1.5f, h.Current("Ann")!.Speed);
            Assert.Equal(0.3f, h.Current("Ann")!.Time);
            _now = _now.AddSeconds(2); // pause longer than 1.5 s: new entry
            h.Push("Ann", S(0, 2f, 0.3f), "Speed");
            Assert.Equal(3, h.Timeline("Ann").Count);
            // a different animation never merges
            h.Push("Ann", S(1, 2f, 0.3f), "Speed");
            Assert.Equal(4, h.Timeline("Ann").Count);
        }

        [Fact]
        public void Push_SameStateTwice_NoEntry()
        {
            var h = New();
            h.Push("Ann", S(0), "Apply");
            _now = _now.AddSeconds(9);
            h.Push("Ann", S(0), "Apply");
            Assert.Single(h.Timeline("Ann"));
        }

        [Fact]
        public void Trim_KeepsNewest()
        {
            var h = New();
            for (int i = 0; i < 10; i++)
            {
                _now = _now.AddSeconds(5);
                h.Push("Ann", S(i), "Apply");
            }
            h.Undo("Ann");
            h.Trim(4);
            var tl = h.Timeline("Ann");
            Assert.Equal(new[] { 6, 7, 8, 9 }, tl.Select(e => e.State.Anim!.Value.No));
            Assert.Equal(8, h.Current("Ann")!.Anim!.Value.No);
        }

        [Fact]
        public void Json_RoundTrip()
        {
            var h = New();
            h.Push("Ann \"q\"", new AnimState { Anim = new AnimRef(1, 2, 3), Speed = 1.25f, Time = 0.5f, Paused = true, ForceLoop = true, Fk = true, Ik = false, CardId = "auto:x" }, "Apply card");
            _now = _now.AddSeconds(5);
            h.Push("Ann \"q\"", new AnimState(), "Stop");
            h.Undo("Ann \"q\"");
            var b = AnimHistory.FromJson(h.ToJson());
            Assert.Equal(h.ToJson(), b.ToJson());
            var c = b.Current("Ann \"q\"")!;
            Assert.Equal(new AnimRef(1, 2, 3), c.Anim);
            Assert.True(c.Paused && c.ForceLoop && c.Fk && !c.Ik);
            Assert.Equal("auto:x", c.CardId);
            Assert.True(b.CanRedo("Ann \"q\""));
            Assert.Empty(AnimHistory.FromJson("garbage").Characters);
        }

        [Fact]
        public void Stash_RoundTripAndLimit()
        {
            var st = new AnimStash { MaxUnpinned = 3 };
            st.Add("pinned one", S(0)).Pinned = true;
            for (int i = 1; i <= 5; i++) st.Add("s" + i, S(i));
            Assert.Equal(4, st.Entries.Count);
            Assert.Equal(new[] { "s5", "s4", "s3", "pinned one" }, st.Entries.Select(e => e.Name));
            var b = AnimStash.FromJson(st.ToJson());
            Assert.Equal(st.ToJson(), b.ToJson());
        }

        [Fact]
        public void Store_GzRoundTrip()
        {
            string p = Path.Combine(Path.GetTempPath(), "abh-" + Guid.NewGuid().ToString("N") + ".gz");
            try
            {
                HistoryStore.Save(p, "{\"x\":1}");
                Assert.Equal("{\"x\":1}", HistoryStore.Load(p));
                File.WriteAllText(p, "not gzip");
                Assert.Null(HistoryStore.Load(p));
                Assert.True(File.Exists(p + ".bad"));
            }
            finally
            {
                try { File.Delete(p); File.Delete(p + ".bad"); } catch { }
            }
        }
    }
}
