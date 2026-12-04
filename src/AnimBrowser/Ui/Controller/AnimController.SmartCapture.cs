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
    internal sealed class SmartSummary
    {
        public int Captured, Failed, Skipped;
        public bool Cancelled;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>Smart Capture for animations (spec §7.6): per tile apply the animation (cards: every role on a fitting
    /// selected character, loop phase), hide everyone else, let physics settle, measure the bones over one cycle so
    /// nothing leaves the frame, take the picture in the middle of the cycle, put the scene back.</summary>
    internal sealed partial class AnimController
    {
#if HS2 || AI
        public bool SmartCaptureAvailable => true;
#else
        public bool SmartCaptureAvailable => false;
#endif
        public bool SmartCaptureActive { get; private set; }
        public bool SmartCapturePaused { get; set; }
        public string SmartProgressText { get; private set; } = "";
        public float SmartProgress01 { get; private set; }
        public SmartSummary? LastSmartSummary { get; set; }
        private bool _smartCancel;

        public static int SmartGeneration => AnimBrowserConfig.SmartCaptureGeneration?.Value ?? 1;

        public void CancelSmartCapture() => _smartCancel = true;

        /// <summary>The tiles a capture covers: the selected tiles, else the whole current view.</summary>
        public List<Entry> CaptureScope()
        {
            var sel = Entries.Where(e => Selected.Contains(e.Key)).ToList();
            return sel.Count > 0 ? sel : Entries.ToList();
        }

        /// <summary>Why this tile cannot be captured with the selected characters (null = it can).</summary>
        private string? CaptureReason(Entry e, List<OCIChar> chars)
        {
            if (chars.Count == 0) return "no character selected";
            if (e.Card == null) return null;
            return AssignFor(e.Card, null, chars, 0).Count == 0 ? "the selected characters do not fit its roles" : null;
        }

        /// <summary>Puts one tile on the characters; returns the characters it uses (empty = it could not).</summary>
        /// <remarks>FK and IK are switched off for the captured characters: with FK on, the FK pose overrides the
        /// animation and every picture shows the same pose. The scene snapshot puts both back afterwards (the FK pose
        /// itself stays in the character's data).</remarks>
        internal List<OCIChar> ApplyForCapture(Entry e, List<OCIChar> selected, Phase? phase = null)
        {
            if (e.Card == null)
            {
                var c = selected[0];
                Kinematics.Set(c, false, false);
                Playback.Apply(e.Single!.Value, c);
                return new List<OCIChar> { c };
            }
            var plan = AssignFor(e.Card, phase, selected, 0);
            foreach (var (c, anim) in plan)
            {
                Kinematics.Set(c, false, false);
                Playback.Apply(anim, c);
            }
            return plan.Select(p => p.Char).Distinct().ToList();
        }

        public CapturePlan PlanCapture(IReadOnlyList<Entry> scope)
        {
            RefreshCharacters();
            var chars = _selectedChars.ToList();
            var byKey = new Dictionary<string, Entry>(StringComparer.Ordinal);
            var ins = new List<CaptureEntryIn>();
            ThumbPaths.Rescan();
            foreach (var e in scope)
            {
                byKey[e.Key] = e;
                string own = ThumbPaths.NewPathFor(e);
                bool hasOwn = File.Exists(own);
                int gen = 0;
                if (hasOwn)
                    try { using (var fs = File.OpenRead(own)) gen = CaptureMarker.Read(fs); }
                    catch (Exception) { gen = 0; }
                ins.Add(new CaptureEntryIn { Key = e.Key, Name = NameOf(e), HasOwnImage = hasOwn, OwnImageGen = gen, HasOldImage = !hasOwn && ThumbPaths.Find(e) != null });
            }
            return AnimCapturePlanner.Plan(ins, SmartGeneration, k => CaptureReason(byKey[k], chars));
        }

        public void StartSmartCapture(IReadOnlyList<Entry> scope, ISet<CaptureClass> chosen)
        {
#if HS2 || AI
            if (SmartCaptureActive) { Message("A capture is already running."); return; }
            EndCapturePreview(); // the preview's snapshot puts the scene back; the run takes its own
            var plan = PlanCapture(scope);
            var byKey = scope.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            var jobs = plan.Chosen(chosen).Select(j => byKey[j.Key]).ToList();
            if (jobs.Count == 0)
            {
                var why = plan.Skipped.FirstOrDefault();
                Message(why != null ? "Cannot capture " + why.Name + ": " + why.Reason : "Nothing to capture.", why != null);
                return;
            }
            if (Camera.main == null) { Message("No camera found.", true); return; }
            SmartCaptureActive = true;
            SmartCapturePaused = false;
            _smartCancel = false;
            W.StartCoroutine(SmartRun(jobs, plan.Skipped.Count, _selectedChars.ToList()));
#else
            Message("Smart capture needs HS2 or AI; use the manual capture.");
#endif
        }

#if HS2 || AI
        private static List<OCIChar> SceneCharacters() => Studio.Studio.Instance.dicObjectCtrl.Values.OfType<OCIChar>().ToList();

        private IEnumerator SmartRun(List<Entry> jobs, int skipped, List<OCIChar> selected)
        {
            var summary = new SmartSummary { Skipped = skipped };
            AnimSceneSnapshot? snap = null;
            CharacterMeasure.ClearCache();
            int done = 0;
            try
            {
                snap = AnimSceneSnapshot.Take(SceneCharacters(), selected, SpeedBeforePause);
                Directory.CreateDirectory(ThumbPaths.NewDir);
                foreach (var e in jobs)
                {
                    if (_smartCancel) break;
                    string name = NameOf(e);
                    SmartProgressText = (done + 1) + " / " + jobs.Count + " · " + name;
                    SmartProgress01 = done / (float)jobs.Count;
                    var res = new ShotResult { WantSheet = AnimBrowserConfig.SheetEnabled?.Value ?? true };
                    IEnumerator shoot = ShootEntry(e, selected, snap, AnimBrowserConfig.ThumbnailLongSide, true, () => _smartCancel, res, null);
                    while (shoot.MoveNext()) yield return shoot.Current;
                    if (_smartCancel) break;
                    if (res.Png != null)
                    {
                        Commit(e, res.Png, summary);
                        CommitSheet(e, res.SheetJpg, res.Sheet);
                        if (res.WantSheet && res.SheetJpg == null)
                            SandboxServices.Log.LogWarning("AnimBrowser SmartCapture: " + name + ": no hover animation: " + (res.SheetError ?? "?"));
                    }
                    else Fail(summary, name, res.Error ?? "no picture");
                    done++;
                }
            }
            finally
            {
                summary.Cancelled = _smartCancel;
                snap?.Restore();
                CharacterMeasure.ClearCache();
                SmartCaptureActive = false;
                SmartCapturePaused = false;
                _smartCancel = false;
                SmartProgressText = "";
                LastSmartSummary = summary;
                ViewVersion++;
                Message($"Smart capture{(summary.Cancelled ? " cancelled" : " finished")}: {summary.Captured} captured · {summary.Failed} failed · {summary.Skipped} skipped.",
                    summary.Failed > 0);
            }
        }

        private sealed class ShotResult
        {
            public byte[]? Png;
            public string? Error;

            /// <summary>Also record the hover animation after the picture (spec 2026-12-04).</summary>
            public bool WantSheet;
            public byte[]? SheetJpg;
            public SheetMeta? Sheet;
            public string? SheetError;
        }

        /// <summary>What the preview measured for its current tile, so a camera change only re-renders.</summary>
        private sealed class MeasuredEntry
        {
            public string Key = "";
            public List<OCIChar> Chars = new List<OCIChar>();
            public List<Sphere> Spheres = new List<Sphere>();
            public List<List<Sphere>> Samples = new List<List<Sphere>>();
        }

        /// <summary>One tile: apply it, hide everyone else, settle, measure the bones over one cycle, hold the middle, take
        /// the picture. The run restores the speeds afterwards; the preview (<paramref name="reuse"/> given) keeps the
        /// characters paused in the middle of the cycle and remembers the measure for the next render of the same tile.</summary>
        private IEnumerator ShootEntry(Entry e, List<OCIChar> selected, AnimSceneSnapshot snap, int longSide, bool honorPause,
            Func<bool> stop, ShotResult res, MeasuredEntry? reuse)
        {
            List<OCIChar> chars;
            List<Sphere> spheres;
            List<List<Sphere>> samples;
            var speeds = new List<float>();
            bool keepPaused = reuse != null;
            if (reuse != null && reuse.Key == e.Key && reuse.Chars.Count > 0)
            {
                chars = reuse.Chars;
                spheres = reuse.Spheres;
                samples = reuse.Samples;
                foreach (var c in chars)
                {
                    c.animeSpeed = 0f;
                    AnimPlaybackService.SetNormalizedTime(c, 0.5f);
                }
                yield return null;
            }
            else
            {
                try
                {
                    chars = ApplyForCapture(e, selected);
                    foreach (var c in SceneCharacters()) AnimSceneSnapshot.SetVisible(c, chars.Contains(c));
                    foreach (var c in chars)
                    {
                        AnimPlaybackService.SetForceLoop(new[] { c }, true);
                        if (c.animeSpeed <= 0f) c.animeSpeed = 1f;
                    }
                }
                catch (Exception ex)
                {
                    chars = new List<OCIChar>();
                    res.Error = ex.Message;
                }
                if (chars.Count == 0)
                {
                    res.Error ??= "could not be applied";
                    yield break;
                }
                IEnumerator wait = Wait(AnimBrowserConfig.SmartCaptureSettle?.Value ?? 1f, honorPause, stop);
                while (wait.MoveNext()) yield return wait.Current;
                if (stop()) yield break;

                // measure the bones over one cycle (paused at each sample time), then hold the middle
                speeds = chars.Select(c => c.animeSpeed).ToList();
                foreach (var c in chars) c.animeSpeed = 0f;
                spheres = new List<Sphere>();
                samples = new List<List<Sphere>>();
                foreach (float t in AnimCapturePlanner.SampleTimes(SheetSamples))
                {
                    foreach (var c in chars) AnimPlaybackService.SetNormalizedTime(c, t);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    var one = new List<Sphere>();
                    try { foreach (var c in chars) one.AddRange(CharacterMeasure.Spheres(c)); }
                    catch (Exception ex) { SandboxServices.Log.LogWarning("AnimBrowser SmartCapture: measure: " + ex.Message); }
                    samples.Add(one);
                    spheres.AddRange(one);
                }
                foreach (var c in chars) AnimPlaybackService.SetNormalizedTime(c, 0.5f);
                if (reuse != null)
                {
                    reuse.Key = e.Key;
                    reuse.Chars = chars;
                    reuse.Spheres = spheres;
                    reuse.Samples = samples;
                }
            }
            try
            {
                IEnumerator hold = Wait(0.3f, honorPause, stop);
                while (hold.MoveNext()) yield return hold.Current;
                if (stop()) yield break;
                yield return new WaitForEndOfFrame();

                // one camera plan for picture and hover animation: a walking character is framed alone (where it is
                // in the middle of the cycle), so both have the same format
                FrameResult? frame = null, baseFrame = null;
                CameraFollow.CameraPlan? camPlan = null;
                try
                {
                    camPlan = CameraFollow.Plan(samples.Count > 0 ? samples : new List<List<Sphere>> { spheres },
                        AnimBrowserConfig.SheetFollowThreshold?.Value ?? 0.35f);
                    baseFrame = ComputeFrame(chars, camPlan.Framing);
                    frame = FrameAt(baseFrame, camPlan, 0.5f);
                }
                catch (Exception ex) { res.Error = ex.Message; }
                if (frame != null && (AnimBrowserConfig.SmartCaptureEyesToCamera?.Value ?? true))
                {
                    var camPos = new Vector3(frame.Position.X, frame.Position.Y, frame.Position.Z);
                    foreach (var c in chars)
                        try { EyeTarget.LookAt(c, camPos); }
                        catch (Exception) { /* eyes are a nicety */ }
                    IEnumerator eyes = Wait(0.35f, honorPause, stop);
                    while (eyes.MoveNext()) yield return eyes.Current;
                    if (stop()) yield break;
                    yield return new WaitForEndOfFrame();
                }
                if (frame != null)
                {
                    try
                    {
                        res.Png = CameraShot.Render(Camera.main ?? throw new InvalidOperationException("no camera"), frame, SmartGeneration, longSide);
                    }
                    catch (Exception ex) { res.Error = ex.Message; }
                }
                if (baseFrame != null && camPlan != null && res.Png != null && res.WantSheet)
                {
                    IEnumerator rec = RecordSheet(e, selected, chars, baseFrame, camPlan, honorPause, stop, res);
                    while (rec.MoveNext()) yield return rec.Current;
                }
            }
            finally
            {
                for (int i = 0; i < chars.Count; i++)
                {
                    if (!keepPaused && i < speeds.Count) chars[i].animeSpeed = speeds[i];
                    snap.RestoreEyesOf(chars[i]);
                }
            }
        }

        private IEnumerator Wait(float seconds, bool honorPause, Func<bool> stop)
        {
            float t = 0;
            while ((t < seconds || (honorPause && SmartCapturePaused)) && !stop())
            {
                if (!(honorPause && SmartCapturePaused)) t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static FrameResult ComputeFrame(List<OCIChar> chars, List<Sphere> spheres)
        {
            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("no camera");
            if (spheres.Count == 0) throw new InvalidOperationException("no bones found");
            var views = chars.Select(c => CharacterMeasure.View(c, 1f)).ToList();
            float floor = spheres.Min(s => s.C.Y - s.R);
            var view = ViewDirection.Choose(views, 0, AnimBrowserConfig.SmartCaptureSideAngle?.Value ?? 30f, AnimBrowserConfig.SmartCapturePitch?.Value ?? 15f);
            return FrameSolver.Solve(spheres, view.YawDeg, view.PitchDeg, cam.fieldOfView, AnimBrowserConfig.SmartCaptureMargin?.Value ?? 0.05f, floor);
        }
#endif

        /// <summary>Writes the picture as the tile's own thumbnail (old pictures are never overwritten).</summary>
        internal void Commit(Entry e, byte[] png, SmartSummary? summary)
        {
            string path = ThumbPaths.NewPathFor(e);
            try
            {
                Directory.CreateDirectory(ThumbPaths.NewDir);
                string tmp = path + ".tmp";
                File.WriteAllBytes(tmp, png);
                ReplaceWith(tmp, path);
                ThumbPaths.Added(path);
                W.Thumbs.InvalidatePath(path);
                W.Gallery.ForgetThumbs(); // tiles cache their picture path (also "none")
                if (summary != null) summary.Captured++;
            }
            catch (Exception ex)
            {
                if (summary != null) Fail(summary, NameOf(e), ex.Message);
                else Message("Could not save the picture: " + ex.Message, true);
            }
        }

        private static void Fail(SmartSummary s, string name, string why)
        {
            s.Failed++;
            s.Lines.Add(name + ": " + why);
            SandboxServices.Log.LogWarning("AnimBrowser SmartCapture: " + name + ": " + why);
        }
    }
}
