using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Integration;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Studio;
using UnityEngine;
#if HS2 || AI
using HS2SandboxPlugin.AnimBrowserNext.Integration.Capture;
#endif

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>The hover animation (spec 2026-12-04): after the picture, one cycle per phase is recorded in real time
    /// into a sprite sheet. Game time runs at a fixed 30 steps per rendered frame, so slow renders do not make the
    /// physics jump.</summary>
    internal sealed partial class AnimController
    {
        /// <summary>Bone samples per cycle: frame the picture and decide whether the camera follows.</summary>
        private const int SheetSamples = 8;
        /// <summary>Game steps per second while recording (fixed time step, the most frames per second a sheet can have).</summary>
        private const int RecordFps = 30;
        /// <summary>Largest texture side the sheet may have (what every GPU of these games loads).</summary>
        private const int SheetMaxTexture = 8192;
        private const int SheetJpgQuality = 85;

#if HS2 || AI
        /// <summary>Records the sheet into <paramref name="res"/> (or sets <c>SheetError</c>). The characters are paused
        /// when this starts and are paused again when it ends; the caller restores the speeds.</summary>
        private IEnumerator RecordSheet(Entry e, List<OCIChar> selected, List<OCIChar> chars, FrameResult baseFrame,
            CameraFollow.CameraPlan camPlan, bool honorPause, Func<bool> stop, ShotResult res)
        {
            int fps = AnimBrowserConfig.SheetFps;
            int longSide = AnimBrowserConfig.SheetLongSide;
            float maxSec = AnimBrowserConfig.SheetMaxSeconds?.Value ?? 8f;
            var cam = Camera.main;
            if (cam == null) { res.SheetError = "no camera"; yield break; }

            var phases = new List<Phase?>();
            if (e.Card != null && RoleAssign.Phases(e.Card).Count > 0)
                foreach (var p in RoleAssign.Phases(e.Card)) phases.Add(p);
            else phases.Add(null);

            CaptureFormats.Size(baseFrame.Format, longSide, out int frameW, out int frameH);
            int budget = Math.Max(SheetTiming.MinFrames, SheetGrid.MaxFrames(frameW, frameH, SheetMaxTexture) / phases.Count);
            var frames = new List<Texture2D>();
            var meta = new SheetMeta();
            int prevCapture = Time.captureFramerate;
            var speeds = new Dictionary<OCIChar, float>();
            try
            {
                foreach (var phase in phases)
                {
                    var now = chars;
                    if (phases.Count > 1 && phase != null)
                    {
                        string? err = null;
                        try
                        {
                            now = ApplyForCapture(e, selected, phase);
                            AnimPlaybackService.SetForceLoop(now, true);
                        }
                        catch (Exception ex) { err = ex.Message; }
                        if (err != null || now.Count == 0) { res.SheetError = "phase " + phase + ": " + (err ?? "could not be applied"); yield break; }
                    }
                    foreach (var c in now)
                    {
                        if (!speeds.ContainsKey(c)) speeds[c] = c.animeSpeed;
                        c.animeSpeed = 0f;
                        AnimPlaybackService.SetNormalizedTime(c, 0f);
                    }
                    // the jump to the start of the cycle swings hair and clothes: let them come to rest first
                    IEnumerator calm = Wait(0.6f, honorPause, stop);
                    while (calm.MoveNext()) yield return calm.Current;
                    if (stop()) yield break;

                    float len = SheetTiming.CycleSeconds(ClipSeconds(now[0]));
                    float speed = SheetTiming.SpeedFor(len, maxSec);
                    float seconds = len / speed;
                    // frames from the frame rate; a long card at a high rate is thinned so the sheet still loads
                    int n = Math.Min(SheetTiming.FramesFor(seconds, fps), budget);
                    float[] times = SheetTiming.FrameTimes(n);
                    Time.captureFramerate = RecordFps;
                    foreach (var c in now) c.animeSpeed = speed;

                    int k = 0, cycles = 0;
                    float prevT = 0f, gameT = 0f, limit = seconds * 1.5f + 1f;
                    Texture2D? last = null;
                    while (k < n)
                    {
                        yield return new WaitForEndOfFrame();
                        if (stop()) yield break;
                        gameT += Time.deltaTime;
                        if (!AnimPlaybackService.TryGetNormalizedTime(now[0], out float t)) t = gameT / seconds;
                        if (t < prevT - 0.5f) cycles++;
                        prevT = t;
                        float progress = cycles + t;
                        bool overdue = gameT > limit;
                        if (progress < times[k] && !overdue) continue;

                        Texture2D shot;
                        try
                        {
                            var f = FrameAt(baseFrame, camPlan, progress);
                            shot = CameraShot.RenderSmall(cam, f, longSide);
                        }
                        catch (Exception ex) { res.SheetError = ex.Message; yield break; }
                        frames.Add(shot);
                        last = shot;
                        k++;
                        // a render that took long can pass several frame times at once, or the cycle never
                        // finished: repeat the last picture for those
                        while (k < n && (overdue || progress >= times[k]))
                        {
                            frames.Add(Copy(last));
                            k++;
                        }
                    }
                    foreach (var c in now) c.animeSpeed = 0f;
                    Time.captureFramerate = prevCapture;
                    meta.PhaseFrames.Add(n);
                    meta.PhaseSeconds.Add(seconds);
                }

                var first = frames[0];
                meta.FrameW = first.width;
                meta.FrameH = first.height;
                meta.Cols = SheetGrid.Columns(frames.Count);
                int rows = SheetGrid.Rows(frames.Count);
                var sheet = new Texture2D(meta.Cols * meta.FrameW, rows * meta.FrameH, TextureFormat.RGB24, false);
                try
                {
                    for (int i = 0; i < frames.Count; i++)
                    {
                        int c = i % meta.Cols, r = i / meta.Cols;
                        sheet.SetPixels32(c * meta.FrameW, (rows - 1 - r) * meta.FrameH, meta.FrameW, meta.FrameH, frames[i].GetPixels32());
                    }
                    sheet.Apply(false);
                    res.SheetJpg = sheet.EncodeToJPG(SheetJpgQuality);
                    res.Sheet = meta;
                }
                finally { UnityEngine.Object.Destroy(sheet); }
            }
            finally
            {
                Time.captureFramerate = prevCapture;
                foreach (var t in frames.Distinct()) UnityEngine.Object.Destroy(t);
                foreach (var kv in speeds) kv.Key.animeSpeed = 0f;
                if (stop() && res.SheetError == null) res.SheetError = "cancelled";
            }
        }

        /// <summary>Length of the playing clip at speed 1. The state's length is divided by the speed, so it is
        /// endless while the character is paused; the clip's own length is not.</summary>
        private static float ClipSeconds(OCIChar c)
        {
            try
            {
                Animator? animator = c.charAnimeCtrl?.animator ?? c.charInfo?.animBody;
                var clips = animator != null ? animator.GetCurrentAnimatorClipInfo(0) : null;
                if (clips != null && clips.Length > 0 && clips[0].clip != null) return clips[0].clip.length;
            }
            catch (Exception) { /* fall back below */ }
            return AnimPlaybackService.TryGetClipLengthSeconds(c, out float l) ? l : 0f;
        }

        private static readonly float[] SampleTimesOfPlan = AnimCapturePlanner.SampleTimes(SheetSamples);

        /// <summary>The camera at normalized time <paramref name="t"/> of the cycle (fixed, or following the body).</summary>
        private static FrameResult FrameAt(FrameResult baseFrame, CameraFollow.CameraPlan plan, float t) =>
            plan.Follow == null ? baseFrame : Shift(baseFrame, CameraFollow.OffsetAt(SampleTimesOfPlan, plan.Follow, t));

        private static FrameResult Shift(FrameResult f, V3 by) => new FrameResult
        {
            Position = f.Position + by,
            Rotation = f.Rotation,
            PitchUsed = f.PitchUsed,
            VFov = f.VFov,
            Format = f.Format,
            Distance = f.Distance
        };

        private static Texture2D Copy(Texture2D t)
        {
            var c = new Texture2D(t.width, t.height, TextureFormat.RGB24, false);
            c.SetPixels32(t.GetPixels32());
            c.Apply(false);
            return c;
        }
#endif

        /// <summary>Writes the tile's hover animation, or removes an old one when the new picture came without one
        /// (it would no longer match the picture).</summary>
        internal void CommitSheet(Entry e, byte[]? jpg, SheetMeta? meta)
        {
            string path = ThumbPaths.SheetPathFor(e), metaPath = ThumbPaths.SheetMetaPathFor(e);
            try
            {
                if (jpg == null || meta == null)
                {
                    if (File.Exists(metaPath)) File.Delete(metaPath);
                    if (File.Exists(path)) File.Delete(path);
                }
                else
                {
                    Directory.CreateDirectory(ThumbPaths.NewDir);
                    // the metadata goes last: a sheet without its metadata is never played
                    if (File.Exists(metaPath)) File.Delete(metaPath);
                    File.WriteAllBytes(path + ".tmp", jpg);
                    ReplaceWith(path + ".tmp", path);
                    File.WriteAllText(metaPath + ".tmp", meta.ToJson());
                    ReplaceWith(metaPath + ".tmp", metaPath);
                }
                W.Sheets.Forget(e.Key);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser SmartCapture: hover animation of " + NameOf(e) + ": " + ex.Message);
            }
        }
    }
}
