#if HS2 || AI
using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Integration.Capture
{
    /// <summary>Everything a Smart Capture run changes, so it can be put back exactly: visibility of every character,
    /// animation state (animation, speed, pause, loop, time, FK/IK) and eyes of the characters it uses, the camera.</summary>
    internal sealed class AnimSceneSnapshot
    {
        private sealed class CharState
        {
            public OCIChar Oci = null!;
            public bool Visible;
            public bool Touched;
            public AnimState Anim = new AnimState();
            public EyeTarget.State Eyes;
        }

        private readonly List<CharState> _chars = new List<CharState>();
        private Vector3 _camPos;
        private Quaternion _camRot;
        private float _camFov;
        private bool _hasCam;

        public static AnimSceneSnapshot Take(IEnumerable<OCIChar> all, ICollection<OCIChar> touched, Func<OCIChar, float> speedBeforePause)
        {
            var s = new AnimSceneSnapshot();
            foreach (var oci in all)
            {
                if (oci == null) continue;
                var st = new CharState { Oci = oci, Visible = oci.treeNodeObject == null || oci.treeNodeObject.visible };
                if (touched.Contains(oci))
                {
                    st.Touched = true;
                    st.Anim = Playback.Read(oci, speedBeforePause(oci));
                    st.Eyes = EyeTarget.Read(oci);
                }
                s._chars.Add(st);
            }
            var cam = Camera.main;
            if (cam != null)
            {
                s._hasCam = true;
                s._camPos = cam.transform.position;
                s._camRot = cam.transform.rotation;
                s._camFov = cam.fieldOfView;
            }
            return s;
        }

        public IEnumerable<OCIChar> Characters => _chars.Select(c => c.Oci);

        public void RestoreEyesOf(OCIChar oci)
        {
            foreach (var c in _chars)
                if (c.Touched && ReferenceEquals(c.Oci, oci)) Safe(() => EyeTarget.Restore(oci, c.Eyes));
        }

        public static void SetVisible(OCIChar oci, bool visible)
        {
            try { oci.treeNodeObject?.SetVisible(visible); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("AnimBrowser SmartCapture: visibility: " + ex.Message); }
        }

        /// <summary>Puts the scene back; never throws (each step is isolated).</summary>
        public void Restore()
        {
            foreach (var c in _chars)
                if (c.Touched)
                {
                    var cs = c;
                    Safe(() => Playback.Restore(cs.Oci, cs.Anim));
                    Safe(() => EyeTarget.Restore(cs.Oci, cs.Eyes));
                }
            foreach (var c in _chars) SetVisible(c.Oci, c.Visible);
            var cam = Camera.main;
            if (_hasCam && cam != null)
            {
                cam.transform.position = _camPos;
                cam.transform.rotation = _camRot;
                cam.fieldOfView = _camFov;
            }
        }

        private static void Safe(Action a)
        {
            try { a(); }
            catch (Exception ex) { SandboxServices.Log.LogWarning("AnimBrowser SmartCapture: restore: " + ex.Message); }
        }
    }
}
#endif
