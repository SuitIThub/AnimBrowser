using System;
using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using Studio;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration
{
    /// <summary>Puts animations on characters and reads/restores their animation state (spec §7). Every Studio call is
    /// guarded per character: one broken character never stops the others.</summary>
    internal static class Playback
    {
        public static void Apply(AnimRef r, IEnumerable<OCIChar> chars)
        {
            foreach (var oci in chars)
            {
                if (oci == null) continue;
                try { oci.LoadAnime(r.Group, r.Category, r.No, 0f); }
                catch (Exception ex) { SandboxServices.Log.LogWarning("AnimBrowser: applying " + r.Key + " failed: " + ex.Message); }
            }
        }

        public static void Apply(AnimRef r, OCIChar oci) => Apply(r, new[] { oci });

        public static AnimRef? CurrentAnim(OCIChar? oci)
        {
            try
            {
                var ai = oci?.oiCharInfo?.animeInfo;
                if (ai == null || !ai.exist) return null;
                return new AnimRef(ai.group, ai.category, ai.no);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The character's state for the history; <paramref name="speedBeforePause"/> is what a paused
        /// character played at (Studio stores a paused animation as speed 0).</summary>
        public static AnimState Read(OCIChar oci, float speedBeforePause = 1f)
        {
            var s = new AnimState { Anim = CurrentAnim(oci) };
            try
            {
                float speed = oci.animeSpeed;
                s.Paused = speed <= 0f;
                s.Speed = s.Paused ? speedBeforePause : speed;
                s.ForceLoop = oci.oiCharInfo != null && oci.oiCharInfo.isAnimeForceLoop;
                if (AnimPlaybackService.TryGetNormalizedTime(oci, out float t)) s.Time = t;
                s.Fk = oci.oiCharInfo != null && oci.oiCharInfo.enableFK;
                s.Ik = oci.oiCharInfo != null && oci.oiCharInfo.enableIK;
            }
            catch (Exception) { /* partial state is still useful */ }
            return s;
        }

        /// <summary>Restores a state (undo/redo, stash): animation, loop, speed, time, pause, FK/IK.</summary>
        public static void Restore(OCIChar oci, AnimState s)
        {
            if (oci == null) return;
            try
            {
                if (s.Anim.HasValue)
                {
                    var r = s.Anim.Value;
                    if (CurrentAnim(oci) != r) oci.LoadAnime(r.Group, r.Category, r.No, s.Time);
                }
                AnimPlaybackService.SetForceLoop(new[] { oci }, s.ForceLoop);
                Kinematics.Set(oci, s.Fk, s.Ik);
                oci.animeSpeed = s.Paused ? 0f : s.Speed;
                if (s.Anim.HasValue) AnimPlaybackService.SetNormalizedTime(oci, s.Time);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: restoring a state failed: " + ex.Message);
            }
        }
    }
}
