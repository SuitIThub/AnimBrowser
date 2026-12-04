using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Capture
{
    /// <summary>Grid of a sprite sheet (spec 2026-12-04): frames row by row from the top left, near-square.</summary>
    public static class SheetGrid
    {
        public static int Columns(int frames) => Math.Max(1, (int)Math.Ceiling(Math.Sqrt(Math.Max(1, frames))));

        public static int Rows(int frames) => Math.Max(1, (int)Math.Ceiling(Math.Max(1, frames) / (double)Columns(frames)));

        /// <summary>The most frames whose grid still fits into a texture of <paramref name="maxSide"/> × <paramref name="maxSide"/>.</summary>
        public static int MaxFrames(int frameW, int frameH, int maxSide)
        {
            if (frameW <= 0 || frameH <= 0 || frameW > maxSide || frameH > maxSide) return 1;
            int n = 1;
            while (Columns(n + 1) * frameW <= maxSide && Rows(n + 1) * frameH <= maxSide) n++;
            return n;
        }

        /// <summary>UV rect (Unity: origin bottom left) of frame <paramref name="index"/>.</summary>
        public static (float x, float y, float w, float h) Uv(int index, int cols, int rows)
        {
            cols = Math.Max(1, cols);
            rows = Math.Max(1, rows);
            int c = index % cols, r = index / cols;
            float w = 1f / cols, h = 1f / rows;
            return (c * w, 1f - (r + 1) * h, w, h);
        }
    }

    /// <summary>What a sheet holds: frame size, grid, frames and seconds per phase (<c>&lt;key&gt;.sheet.json</c>).</summary>
    public sealed class SheetMeta
    {
        public int FrameW, FrameH, Cols;
        public readonly List<int> PhaseFrames = new List<int>();
        public readonly List<float> PhaseSeconds = new List<float>();

        public int Total => PhaseFrames.Sum();
        public int Rows => (int)Math.Ceiling(Total / (double)Math.Max(1, Cols));
        public float Seconds => PhaseSeconds.Sum();

        /// <summary>The frame to show <paramref name="seconds"/> after the hover started (phases in order, then again).</summary>
        public int FrameAt(float seconds)
        {
            float all = Seconds;
            if (all <= 0f || Total == 0) return 0;
            float t = seconds % all;
            if (t < 0) t += all;
            int start = 0;
            for (int p = 0; p < PhaseFrames.Count; p++)
            {
                float len = p < PhaseSeconds.Count ? PhaseSeconds[p] : 0f;
                int n = PhaseFrames[p];
                if (t < len || p == PhaseFrames.Count - 1)
                {
                    int i = len > 0 ? (int)(t / len * n) : 0;
                    return start + Math.Min(n - 1, Math.Max(0, i));
                }
                t -= len;
                start += n;
            }
            return 0;
        }

        public string ToJson()
        {
            var sb = new StringBuilder("{");
            sb.Append("\"version\":1,\"frameW\":").Append(FrameW).Append(",\"frameH\":").Append(FrameH).Append(",\"cols\":").Append(Cols);
            sb.Append(",\"phaseFrames\":[").Append(string.Join(",", PhaseFrames.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray())).Append(']');
            sb.Append(",\"phaseSeconds\":[").Append(string.Join(",", PhaseSeconds.Select(s => s.ToString("0.###", CultureInfo.InvariantCulture)).ToArray())).Append("]}");
            return sb.ToString();
        }

        /// <summary>Null when the text is missing, broken or does not describe a usable sheet.</summary>
        public static SheetMeta? Parse(string? json)
        {
            if (string.IsNullOrEmpty(json) || !MiniJson.TryParse(json!, out var parsed) || !(MiniJson.Obj(parsed) is { } o)) return null;
            var m = new SheetMeta
            {
                FrameW = (int)MiniJson.GetNum(o, "frameW"),
                FrameH = (int)MiniJson.GetNum(o, "frameH"),
                Cols = (int)MiniJson.GetNum(o, "cols")
            };
            foreach (var v in MiniJson.GetList(o, "phaseFrames")) if (v is double d) m.PhaseFrames.Add((int)d);
            foreach (var v in MiniJson.GetList(o, "phaseSeconds")) if (v is double d) m.PhaseSeconds.Add((float)d);
            if (m.FrameW <= 0 || m.FrameH <= 0 || m.Cols <= 0 || m.PhaseFrames.Count == 0 || m.PhaseFrames.Any(n => n <= 0)
                || m.PhaseSeconds.Count != m.PhaseFrames.Count || m.PhaseSeconds.Any(s => !(s > 0f) || float.IsInfinity(s))) return null;
            return m;
        }
    }

    public static class SheetTiming
    {
        /// <summary>Cycle length to record: the animator's when it is usable (a paused animator reports an endless
        /// state length), else 2 s.</summary>
        public static float CycleSeconds(float reported) => IsUsable(reported) && reported > 0.05f ? reported : 2f;

        private static bool IsUsable(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>Normalized times of <paramref name="n"/> frames spread evenly over one cycle (frame centres).</summary>
        public static float[] FrameTimes(int n)
        {
            n = Math.Max(1, n);
            var t = new float[n];
            for (int i = 0; i < n; i++) t[i] = (i + 0.5f) / n;
            return t;
        }

        public const int MinFrames = 4, MaxFramesPerPhase = 240;

        /// <summary>Frames for a phase of <paramref name="seconds"/> at <paramref name="fps"/> (rounded up, 4–240).</summary>
        public static int FramesFor(float seconds, int fps)
        {
            if (!IsUsable(seconds) || seconds <= 0f || fps <= 0) return MinFrames;
            double n = Math.Ceiling(seconds * fps - 1e-4);
            return (int)Math.Max(MinFrames, Math.Min(MaxFramesPerPhase, n));
        }

        /// <summary>Playback speed so a cycle of <paramref name="lengthSec"/> fits into <paramref name="maxSec"/> (never slower than 1).</summary>
        public static float SpeedFor(float lengthSec, float maxSec)
        {
            if (!IsUsable(lengthSec) || lengthSec <= 0f || maxSec <= 0f || lengthSec <= maxSec) return 1f;
            return lengthSec / maxSec;
        }
    }

    /// <summary>Camera for a walking character: decided from the bones' centre per frame.</summary>
    public static class CameraFollow
    {
        /// <summary>True when the centre leaves its mean spot by more than <paramref name="threshold"/> × body height
        /// on the ground plane.</summary>
        public static bool IsWalking(IList<V3> centres, float bodyHeight, float threshold)
        {
            if (centres.Count < 2 || bodyHeight <= 0f) return false;
            float mx = centres.Average(c => c.X), mz = centres.Average(c => c.Z);
            float max = centres.Max(c => (float)Math.Sqrt((c.X - mx) * (c.X - mx) + (c.Z - mz) * (c.Z - mz)));
            return max > threshold * bodyHeight;
        }

        /// <summary>Offset of each frame's centre from the mean on the ground plane (y = 0), smoothed by neighbours
        /// (<paramref name="smoothing"/> 0 = none, towards 1 = strong), still averaging to zero.</summary>
        public static V3[] Offsets(IList<V3> centres, float smoothing)
        {
            int n = centres.Count;
            var o = new V3[n];
            if (n == 0) return o;
            float mx = centres.Average(c => c.X), mz = centres.Average(c => c.Z);
            for (int i = 0; i < n; i++) o[i] = new V3(centres[i].X - mx, 0f, centres[i].Z - mz);
            float s = Math.Max(0f, Math.Min(0.95f, smoothing));
            if (s > 0f && n > 2)
                for (int pass = 0; pass < 3; pass++)
                {
                    var next = new V3[n];
                    for (int i = 0; i < n; i++)
                    {
                        // the ends stay where they are, so a steady walk keeps its exact path
                        if (i == 0 || i == n - 1) { next[i] = o[i]; continue; }
                        var avg = (o[i - 1] + o[i + 1]) * 0.5f;
                        next[i] = o[i] * (1f - s) + avg * s;
                    }
                    o = next;
                }
            float ax = o.Average(v => v.X), az = o.Average(v => v.Z);
            for (int i = 0; i < n; i++) o[i] = new V3(o[i].X - ax, 0f, o[i].Z - az);
            return o;
        }

        /// <summary>The offset at normalized time <paramref name="t"/> (clamped to the cycle), linear between the samples
        /// taken at <paramref name="times"/> (ascending in [0,1)). Before the first and after the last sample the movement
        /// goes on in the same direction: a walking body is further on at the end of the cycle, not back at the start.</summary>
        public static V3 OffsetAt(float[] times, V3[] offsets, float t)
        {
            int n = Math.Min(times.Length, offsets.Length);
            if (n == 0) return V3.Zero;
            if (n == 1) return offsets[0];
            t = Math.Max(0f, Math.Min(1f, t));
            int k = 0;
            while (k < n - 2 && t >= times[k + 1]) k++;
            float a = times[k], b = times[k + 1];
            return Lerp(offsets[k], offsets[k + 1], b > a ? (t - a) / (b - a) : 0f);
        }

        private static V3 Lerp(V3 a, V3 b, float f) => a + (b - a) * f;

        public sealed class CameraPlan
        {
            /// <summary>The spheres the frame has to hold: every sample, or (walking) every sample moved back to the mean spot.</summary>
            public List<Sphere> Framing = new List<Sphere>();
            /// <summary>Walking: where the body is per sample relative to the mean spot; null = fixed camera.</summary>
            public V3[]? Follow;
        }

        /// <summary>Camera for picture and hover animation from the bones measured at each sample time. The picture uses
        /// the same plan (at its sample time), so a walking character is framed alone, in the format of the animation.</summary>
        public static CameraPlan Plan(IList<List<Sphere>> samples, float threshold)
        {
            var plan = new CameraPlan();
            foreach (var s in samples) plan.Framing.AddRange(s);
            if (samples.Count < 2 || samples[0].Count == 0) return plan;
            var centres = samples.Select(Centre).ToList();
            float height = samples[0].Max(s => s.C.Y + s.R) - samples[0].Min(s => s.C.Y - s.R);
            if (!IsWalking(centres, height, threshold)) return plan;
            var follow = Offsets(centres, 0.5f);
            plan.Framing = new List<Sphere>();
            for (int i = 0; i < samples.Count; i++)
                foreach (var s in samples[i]) plan.Framing.Add(new Sphere(s.C - follow[i], s.R));
            plan.Follow = follow;
            return plan;
        }

        private static V3 Centre(List<Sphere> spheres)
        {
            if (spheres.Count == 0) return V3.Zero;
            float x = 0, y = 0, z = 0;
            foreach (var s in spheres) { x += s.C.X; y += s.C.Y; z += s.C.Z; }
            return new V3(x / spheres.Count, y / spheres.Count, z / spheres.Count);
        }
    }
}
