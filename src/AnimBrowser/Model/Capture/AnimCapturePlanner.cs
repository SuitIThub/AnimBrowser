using System;
using System.Collections.Generic;
using System.Linq;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.Capture
{
    /// <summary>The three start-dialog classes.</summary>
    public enum CaptureClass { NoImage, OldImage, AutoCaptured }

    public sealed class CaptureEntryIn
    {
        public string Key = "";
        public string Name = "";
        /// <summary>An image of the new thumbnail folder exists.</summary>
        public bool HasOwnImage;
        /// <summary>Mark generation of that image (0 = no mark).</summary>
        public int OwnImageGen;
        /// <summary>Only an image of the old Anim Browser exists.</summary>
        public bool HasOldImage;
    }

    public sealed class CaptureJob
    {
        public string Key = "";
        public string Name = "";
        public CaptureClass Class;
    }

    public sealed class CaptureSkip
    {
        public string Name = "";
        public string Reason = "";
    }

    public sealed class CapturePlan
    {
        public readonly List<CaptureJob> Jobs = new List<CaptureJob>();
        public readonly List<CaptureSkip> Skipped = new List<CaptureSkip>();
        public int Count(CaptureClass c) => Jobs.Count(j => j.Class == c);
        public int Count(ISet<CaptureClass> chosen) => Jobs.Count(j => chosen.Contains(j.Class));
        public IEnumerable<CaptureJob> Chosen(ISet<CaptureClass> chosen) => Jobs.Where(j => chosen.Contains(j.Class));
    }

    /// <summary>Smart Capture for animations (spec §7.6): one image per tile (single animation or card), classified by
    /// what image it has now; tiles the selected characters cannot play are skipped with the reason.</summary>
    public static class AnimCapturePlanner
    {
        /// <param name="reasonOf">Null when the tile with this key can be put on the selected characters, else why not.</param>
        public static CapturePlan Plan(IEnumerable<CaptureEntryIn> entries, int currentGen, Func<string, string?> reasonOf)
        {
            var plan = new CapturePlan();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in entries)
            {
                if (!seen.Add(e.Key)) continue;
                string? why = reasonOf(e.Key);
                if (why != null)
                {
                    plan.Skipped.Add(new CaptureSkip { Name = e.Name, Reason = why });
                    continue;
                }
                plan.Jobs.Add(new CaptureJob { Key = e.Key, Name = e.Name, Class = ClassOf(e, currentGen) });
            }
            return plan;
        }

        public static CaptureClass ClassOf(CaptureEntryIn e, int currentGen) =>
            e.HasOwnImage ? (CaptureMarker.IsValid(e.OwnImageGen, currentGen) ? CaptureClass.AutoCaptured : CaptureClass.OldImage)
            : e.HasOldImage ? CaptureClass.OldImage : CaptureClass.NoImage;

        /// <summary>Normalised times at which the bones are measured for the frame, so nothing of the motion leaves the
        /// picture (0 = just the middle of the cycle).</summary>
        public static float[] SampleTimes(int n)
        {
            if (n <= 0) return new[] { 0.5f };
            var t = new float[n];
            for (int i = 0; i < n; i++) t[i] = i / (float)n;
            return t;
        }
    }
}
