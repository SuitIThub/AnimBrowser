using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Integration;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;
using HS2SandboxPlugin.AnimBrowserNext.Model.Controls;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Playback controls of the selected characters (spec §7.3), ported from v1: one box per animation (and, with
    /// proximity on, per place in the scene). Speed / pause / time / loop / items / motion / extra parameters / restart,
    /// and FK, IK, FK+IK off per character. Studio state is polled every 0.25 s; every change goes into the history.</summary>
    internal sealed class ControlsPanel
    {
        private sealed class Box
        {
            public readonly List<OCIChar> Chars = new List<OCIChar>();
            public string Key = "";
            public string Title = "";
            public bool HasAnim;
            public float Speed = 1f, SpeedBeforePause = 1f;
            public bool Paused;
            public float Scrub;
            public bool HasLength;
            public float Length = 1f;
            public bool ForceLoop, ItemsVisible;
            public bool HasPattern;
            public float Pattern;
            public readonly List<(OCIChar Char, string Name, int Index, string Label, float Value)> Extras = new List<(OCIChar, string, int, string, float)>();
        }

        private readonly AnimBrowserWindow _w;
        private readonly List<Box> _boxes = new List<Box>();
        private float _nextPoll;
        private string _fingerprint = "";
        private int _scrubbing = -1;

        public ControlsPanel(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        // ---------------------------------------------------------------- polling

        private void Poll()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextPoll || GUIUtility.hotControl != 0) return;
            _nextPoll = now + 0.25f;
            var chars = C.SelectedChars;
            var list = new List<ControlChar>(chars.Count);
            var byId = new Dictionary<int, OCIChar>();
            for (int i = 0; i < chars.Count; i++)
            {
                var oci = chars[i];
                string key = KeyOf(oci);
                bool hasPos = TryPosition(oci, out Vector3 p);
                list.Add(new ControlChar(i, key, p.x, p.y, p.z, hasPos));
                byId[i] = oci;
            }
            var groups = ControlGrouping.Build(list, C.Options.ControlsByProximity, AnimBrowserConfig.ControlsProximityRadius);
            string fp = string.Join("|", groups.Select(g => string.Join(",", g.Select(i => list[i].Key + "@" + RuntimeId(byId[i])).ToArray())).ToArray());
            if (fp != _fingerprint)
            {
                _fingerprint = fp;
                _boxes.Clear();
                foreach (var g in groups)
                {
                    var b = new Box { Key = list[g[0]].Key };
                    foreach (int i in g) b.Chars.Add(byId[i]);
                    _boxes.Add(b);
                }
            }
            foreach (var b in _boxes) Read(b);
        }

        private static int RuntimeId(OCIChar oci) => StudioCharacterSelection.TryGetDicKey(oci, out int k) ? k : oci.GetHashCode();

        private string KeyOf(OCIChar oci)
        {
            var r = Playback.CurrentAnim(oci);
            if (r == null) return "";
            var tree = C.Tree;
            if (tree != null && tree.CardOf.TryGetValue(r.Value, out var card)) return card.Id;
            return r.Value.Key;
        }

        private static bool TryPosition(OCIChar oci, out Vector3 p)
        {
            p = default;
            try
            {
                var t = oci.charInfo != null ? oci.charInfo.transform : null;
                if (t == null) return false;
                p = t.position;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Read(Box b)
        {
            var first = b.Chars[0];
            var r = Playback.CurrentAnim(first);
            b.HasAnim = r != null;
            b.Title = TitleOf(b, r);
            if (!AnimPlaybackService.TryReadControlsFromCharacter(first, out var st)) return;
            b.Paused = st.Speed <= 0f;
            b.SpeedBeforePause = C.SpeedBeforePause(first);
            b.Speed = b.Paused ? b.SpeedBeforePause : st.Speed;
            if (!b.Paused) C.RememberSpeed(first, st.Speed);
            b.ForceLoop = st.ForceLoop;
            b.ItemsVisible = st.OptionVisible;
            b.HasPattern = st.Capabilities.HasPattern;
            b.Pattern = st.Pattern;
            if (_scrubbing < 0 && !b.Paused) b.Scrub = st.NormalizedTime;
            b.HasLength = AnimPlaybackService.TryGetGroupClipLengthSeconds(b.Chars, out float len) && len > 0f;
            b.Length = b.HasLength ? len : 1f;
            b.Extras.Clear();
            foreach (var oci in b.Chars)
            {
                if (!AnimPlaybackService.TryReadControlsFromCharacter(oci, out var cs)) continue;
                string name = StudioCharacterSelection.GetDisplayName(oci);
                if (cs.Capabilities.HasExtra1) b.Extras.Add((oci, name, 0, AnimControlCapabilityService.FormatParamLabel(cs.Capabilities.Extra1ParamName, 1), cs.Extra1));
                if (cs.Capabilities.HasExtra2) b.Extras.Add((oci, name, 1, AnimControlCapabilityService.FormatParamLabel(cs.Capabilities.Extra2ParamName, 2), cs.Extra2));
            }
        }

        private string TitleOf(Box b, AnimRef? r)
        {
            if (r == null) return "No animation";
            var tree = C.Tree;
            if (tree == null) return r.Value.Key;
            if (tree.CardOf.TryGetValue(r.Value, out var card) && b.Key == card.Id)
                return tree.EntryName(new Model.Library.Entry(card, null, 0));
            return tree.AnimName(r.Value);
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>Draws the panel from <paramref name="y"/> on; returns the end y.</summary>
        public float Draw(float w, float y)
        {
            Poll();
            float rowH = Kit.T.RowH;
            if (C.SelectedChars.Count == 0)
            {
                Widgets.Empty(new Rect(0, y, w, Kit.S(140)), "users", "Select one or more characters in Studio.");
                return y + Kit.S(140);
            }
            bool prox = Widgets.Toggle(new Rect(0, y, w, rowH), "Separate boxes for characters standing apart", C.Options.ControlsByProximity,
                tooltip: "Characters with the same animation share one box; with this on only when they stand within " + AnimBrowserConfig.ControlsProximityRadius.ToString("0.#", CultureInfo.InvariantCulture) + " m of each other.");
            if (prox != C.Options.ControlsByProximity)
            {
                C.Options.ControlsByProximity = prox;
                C.SaveOptions();
                _nextPoll = 0f;
                _fingerprint = "";
            }
            y += rowH + Kit.S(6);
            for (int i = 0; i < _boxes.Count; i++) y = DrawBox(_boxes[i], i, w, y) + Kit.S(10);
            if (Widgets.Button(new Rect(0, y, w, rowH), "Restart all animations in the scene", "rotate-ccw", ButtonKind.Ghost))
            {
                var all = StudioCharacterSelection.GetAllSceneCharacters().ToList();
                AnimPlaybackService.RestartAllInScene();
                C.Record(all, "Restart");
                foreach (var b in _boxes) b.Scrub = 0f;
            }
            return y + rowH;
        }

        private float DrawBox(Box b, int index, float w, float y)
        {
            float rowH = Kit.T.RowH;
            float top = y;
            float pad = Kit.S(8);
            float iw = w - 2 * pad;
            // card background first (measured last frame is not needed: the box is drawn behind with a fixed estimate)
            Rect head = new Rect(pad, y + pad, iw, rowH);
            if (Event.current.type == EventType.Repaint)
                Gfx.Rect(new Rect(0, y, w, BoxHeight(b)), Kit.CardBg, Kit.T.RadiusCard);
            Gfx.Text(head, Kit.Fit(b.Title, Kit.Title, iw), Kit.Title, Kit.Text);
            y = head.yMax;
            string who = string.Join(", ", b.Chars.Select(StudioCharacterSelection.GetDisplayName).ToArray());
            Widgets.Label(new Rect(pad, y, iw, Kit.S(18)), Kit.Fit(who, Kit.Small, iw), dim: true, small: true);
            y += Kit.S(22);
            if (!b.HasAnim)
            {
                y = DrawKinematics(b, pad, iw, y);
                return y + pad;
            }

            // play/pause + speed
            Rect pp = new Rect(pad, y, rowH, rowH);
            if (Widgets.IconButton(pp, b.Paused ? "play" : "pause", b.Paused ? "Play" : "Pause")) SetPaused(b, !b.Paused);
            Rect valR = new Rect(pad + iw - Kit.S(44), y, Kit.S(44), rowH);
            Rect sl = new Rect(pp.xMax + Kit.S(6), y, valR.x - pp.xMax - Kit.S(12), rowH);
            float shown = b.Paused ? 0f : b.Speed;
            float ns = Widgets.Slider(sl, shown, 0f, 3f);
            Gfx.Text(valR, shown.ToString("0.00", CultureInfo.InvariantCulture) + "×", Kit.Small, Kit.TextDim);
            if (Kit.Hover(sl)) Tooltip.Set(sl, "Speed (0 = paused)");
            if (!Mathf.Approximately(ns, shown)) SetSpeed(b, ns);
            y += rowH + Kit.S(4);

            // time
            float max = b.HasLength ? b.Length : 1f;
            Rect tl = new Rect(pad + iw - Kit.S(96), y, Kit.S(96), rowH);
            Rect ts = new Rect(pad, y, iw - Kit.S(100), rowH);
            float sec = Mathf.Clamp01(b.Scrub) * max;
            float nsec = Widgets.Slider(ts, sec, 0f, max);
            string label = b.HasLength ? AnimPlaybackService.FormatDurationSeconds(sec) + " / " + AnimPlaybackService.FormatDurationSeconds(max) : sec.ToString("0.00", CultureInfo.InvariantCulture) + " / 1.00";
            Gfx.Text(tl, label, Kit.Small, Kit.TextDim);
            if (Kit.Hover(ts)) Tooltip.Set(ts, "Time in the animation");
            if (!Mathf.Approximately(nsec, sec))
            {
                _scrubbing = index;
                b.Scrub = max > 0 ? nsec / max : 0f;
                if (b.HasLength) AnimPlaybackService.SetPlaybackSeconds(b.Chars, nsec, b.Length);
                else AnimPlaybackService.SetNormalizedTime(b.Chars, b.Scrub);
                C.Record(b.Chars, "Time");
            }
            if (_scrubbing == index && GUIUtility.hotControl == 0) _scrubbing = -1;
            y += rowH + Kit.S(4);

            // motion (pattern) and extra parameters
            if (b.HasPattern)
            {
                float np = LabeledSlider(pad, iw, y, "Motion", b.Pattern);
                if (!Mathf.Approximately(np, b.Pattern))
                {
                    b.Pattern = np;
                    AnimPlaybackService.SetPattern(b.Chars, np);
                    C.Record(b.Chars, "Motion");
                }
                y += rowH + Kit.S(4);
            }
            bool names = b.Extras.Select(x => x.Char).Distinct().Count() > 1;
            for (int i = 0; i < b.Extras.Count; i++)
            {
                var x = b.Extras[i];
                float nv = LabeledSlider(pad, iw, y, names ? x.Name + " · " + x.Label : x.Label, x.Value);
                if (!Mathf.Approximately(nv, x.Value))
                {
                    AnimPlaybackService.SetExtraParam(x.Char, x.Index, nv);
                    b.Extras[i] = (x.Char, x.Name, x.Index, x.Label, nv);
                    C.Record(new[] { x.Char }, "Motion");
                }
                y += rowH + Kit.S(4);
            }

            // switches
            float half = (iw - Kit.S(6)) * 0.5f;
            bool loop = Widgets.Toggle(new Rect(pad, y, half, rowH), "Force loop", b.ForceLoop);
            if (loop != b.ForceLoop)
            {
                b.ForceLoop = loop;
                AnimPlaybackService.SetForceLoop(b.Chars, loop);
                C.Record(b.Chars, "Loop");
            }
            bool items = Widgets.Toggle(new Rect(pad + half + Kit.S(6), y, half, rowH), "Show items", b.ItemsVisible);
            if (items != b.ItemsVisible)
            {
                b.ItemsVisible = items;
                AnimPlaybackService.SetOptionVisible(b.Chars, items);
            }
            y += rowH + Kit.S(4);
            if (Widgets.Button(new Rect(pad, y, iw, rowH), "Restart", "rotate-ccw", ButtonKind.Normal))
            {
                AnimPlaybackService.RestartSelected(b.Chars);
                b.Scrub = 0f;
                if (b.Paused) AnimPlaybackService.SetNormalizedTime(b.Chars, 0f);
                C.Record(b.Chars, "Restart");
            }
            y += rowH + Kit.S(6);
            y = DrawKinematics(b, pad, iw, y);
            _heights[b] = y + pad - top;
            return y + pad;
        }

        private readonly Dictionary<Box, float> _heights = new Dictionary<Box, float>();

        private float BoxHeight(Box b) => _heights.TryGetValue(b, out float h) ? h : Kit.S(200);

        private float LabeledSlider(float x, float w, float y, string label, float value)
        {
            float rowH = Kit.T.RowH;
            float lw = Mathf.Min(Kit.S(90), w * 0.4f);
            Gfx.Text(new Rect(x, y, lw, rowH), Kit.Fit(label, Kit.Small, lw), Kit.Small, Kit.TextDim);
            Rect vr = new Rect(x + w - Kit.S(36), y, Kit.S(36), rowH);
            float nv = Widgets.Slider(new Rect(x + lw + Kit.S(4), y, w - lw - Kit.S(44), rowH), value, 0f, 1f);
            Gfx.Text(vr, value.ToString("0.00", CultureInfo.InvariantCulture), Kit.Small, Kit.TextDim);
            return nv;
        }

        /// <summary>FK / IK per character: two switches and "off" (spec §7.3).</summary>
        private float DrawKinematics(Box b, float x, float w, float y)
        {
            float rowH = Kit.T.RowH;
            foreach (var oci in b.Chars)
            {
                var (fk, ik) = Kinematics.Get(oci);
                string name = StudioCharacterSelection.GetDisplayName(oci);
                float bw = Kit.S(40);
                Rect off = new Rect(x + w - bw, y, bw, rowH);
                Rect ikR = new Rect(off.x - bw - Kit.S(3), y, bw, rowH);
                Rect fkR = new Rect(ikR.x - bw - Kit.S(3), y, bw, rowH);
                float nw = fkR.x - x - Kit.S(6);
                if (nw > Kit.S(20)) Gfx.Text(new Rect(x, y, nw, rowH), Kit.Fit(name, Kit.Small, nw), Kit.Small, Kit.Text);
                if (Widgets.Button(fkR, "FK", null, fk ? ButtonKind.Primary : ButtonKind.Ghost, tooltip: fk ? "FK on: click to switch it off" : "Switch FK on"))
                    SetKinematics(oci, !fk, ik);
                if (Widgets.Button(ikR, "IK", null, ik ? ButtonKind.Primary : ButtonKind.Ghost, tooltip: ik ? "IK on: click to switch it off" : "Switch IK on"))
                    SetKinematics(oci, fk, !ik);
                if (Widgets.Button(off, "Off", null, ButtonKind.Ghost, enabled: fk || ik, tooltip: "FK and IK off: the animation drives the body again"))
                    SetKinematics(oci, false, false);
                y += rowH + Kit.S(3);
            }
            return y;
        }

        private void SetKinematics(OCIChar oci, bool fk, bool ik)
        {
            C.Record(new[] { oci }, "Before FK/IK");
            Kinematics.Set(oci, fk, ik);
            C.Record(new[] { oci }, "FK/IK");
        }

        private void SetSpeed(Box b, float speed)
        {
            if (speed <= AnimBrowserConfig.MinPlaybackSpeed)
            {
                SetPaused(b, true);
                return;
            }
            b.Paused = false;
            b.Speed = b.SpeedBeforePause = speed;
            AnimPlaybackService.SetSpeed(b.Chars, speed);
            foreach (var c in b.Chars) C.RememberSpeed(c, speed);
            C.Record(b.Chars, "Speed");
        }

        private void SetPaused(Box b, bool paused)
        {
            if (b.Paused == paused) return;
            if (paused)
            {
                if (AnimPlaybackService.TryGetGroupNormalizedTime(b.Chars, out float t)) b.Scrub = AnimPlaybackService.SanitizeNormalizedTime(t);
                b.SpeedBeforePause = Mathf.Max(b.Speed, AnimBrowserConfig.MinPlaybackSpeed);
                foreach (var c in b.Chars) C.RememberSpeed(c, b.SpeedBeforePause);
                b.Paused = true;
                AnimPlaybackService.SetSpeed(b.Chars, 0f);
                C.Record(b.Chars, "Pause");
            }
            else
            {
                b.Paused = false;
                b.Speed = b.SpeedBeforePause;
                AnimPlaybackService.SetSpeed(b.Chars, b.Speed);
                C.Record(b.Chars, "Play");
            }
        }

        /// <summary>Hotkey / radial menu: pause or play every selected character.</summary>
        public void TogglePauseAll()
        {
            _nextPoll = 0f;
            Poll();
            bool anyPlaying = _boxes.Any(b => b.HasAnim && !b.Paused);
            foreach (var b in _boxes)
                if (b.HasAnim) SetPaused(b, anyPlaying);
        }
    }
}
