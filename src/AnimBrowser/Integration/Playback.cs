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

    /// <summary>FK / IK switches of a character (spec §7.3), as Studio's own kinematics panel sets them.</summary>
    internal static class Kinematics
    {
        public static void Set(OCIChar oci, bool fk, bool ik)
        {
            if (oci?.oiCharInfo == null) return;
            try
            {
                if (oci.oiCharInfo.enableFK != fk) oci.ActiveKinematicMode(OICharInfo.KinematicMode.FK, fk, true);
                if (oci.oiCharInfo.enableIK != ik) oci.ActiveKinematicMode(OICharInfo.KinematicMode.IK, ik, true);
            }
            catch (Exception ex)
            {
                SandboxServices.Log.LogWarning("AnimBrowser: FK/IK switch failed: " + ex.Message);
            }
        }

        public static bool Fk(OCIChar oci) => oci?.oiCharInfo != null && oci.oiCharInfo.enableFK;
        public static bool Ik(OCIChar oci) => oci?.oiCharInfo != null && oci.oiCharInfo.enableIK;
    }
}
