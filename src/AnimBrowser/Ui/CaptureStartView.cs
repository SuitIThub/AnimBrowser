using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Smart Capture start (middle column): what will be captured (by class: no picture, old picture,
    /// auto-captured), what is skipped and why, and the camera settings. Uses the selected characters.</summary>
    internal sealed class CaptureStartView
    {
        private readonly AnimBrowserWindow _w;
        private IReadOnlyList<Entry> _scope = new List<Entry>();
        private CapturePlan? _plan;
        private float _planAt;
        private readonly HashSet<CaptureClass> _chosen = new HashSet<CaptureClass> { CaptureClass.NoImage, CaptureClass.OldImage };

        private static readonly string[] ResLabels = System.Array.ConvertAll(AnimBrowserConfig.ThumbnailResolutions, v => v.ToString());

        private string _previewSig = "", _cameraSig = "";

        public CaptureStartView(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        public void Open(IReadOnlyList<Entry> scope)
        {
            _scope = scope;
            _plan = C.PlanCapture(scope);
            _planAt = Time.realtimeSinceStartup;
        }

        public void Draw(Rect r)
        {
            var t = Kit.T;
            float rowH = t.RowH;
            if (Event.current.type == EventType.Repaint) Gfx.Rect(r, Kit.PanelBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusPanel);
            // the character selection can change while the view is open
            if (Time.realtimeSinceStartup - _planAt > 1f) Open(_scope);
            var plan = _plan!;
            UpdatePreview();
            Rect inner = new Rect(r.x + Kit.S(12), r.y + Kit.S(10), r.width - Kit.S(24), r.height - Kit.S(20));
            float y = inner.y;
            Gfx.Text(new Rect(inner.x, y, inner.width, rowH), "Smart capture · " + _scope.Count + " tile(s)", Kit.Title, Kit.Text);
            y += rowH + Kit.S(2);
            int chars = C.SelectedChars.Count;
            Widgets.Label(new Rect(inner.x, y, inner.width, Kit.S(36)),
                chars == 0 ? "Select the character(s) in the Studio first — every role of a card needs a fitting character."
                    : "With " + chars + " selected character(s). Each tile is applied, everyone else is hidden for the shot, the scene is put back afterwards.",
                dim: true, small: true);
            y += Kit.S(40);

            float colW = (inner.width - Kit.S(16)) / 2f;
            float ly = y, ry = y;
            float lx = inner.x, rx = inner.x + colW + Kit.S(16);
            Widgets.Section(new Rect(lx, ly, colW, Kit.S(18)), "CAPTURE");
            ly += Kit.S(24);
            ly = ClassRow(lx, ly, colW, CaptureClass.NoImage, "Without a picture", plan);
            ly = ClassRow(lx, ly, colW, CaptureClass.OldImage, "With an older picture (replaced; old files stay)", plan);
            ly = ClassRow(lx, ly, colW, CaptureClass.AutoCaptured, "Already auto-captured", plan);
            ly += Kit.S(8);
            if (plan.Skipped.Count > 0)
            {
                Widgets.Section(new Rect(lx, ly, colW, Kit.S(18)), "SKIPPED · " + plan.Skipped.Count);
                ly += Kit.S(22);
                foreach (var g in plan.Skipped.GroupBy(s => s.Reason).Take(4))
                {
                    string names = string.Join(", ", g.Take(3).Select(s => s.Name).ToArray()) + (g.Count() > 3 ? " …" : "");
                    Widgets.Label(new Rect(lx, ly, colW, Kit.S(18)), Kit.Fit(g.Count() + " × " + g.Key + ": " + names, Kit.Small, colW), dim: true, small: true);
                    ly += Kit.S(20);
                }
            }

            if (C.SmartCaptureAvailable)
            {
                Widgets.Section(new Rect(rx, ry, colW, Kit.S(18)), "PREVIEW");
                ry += Kit.S(22);
                ry = DrawPreview(rx, ry, colW, Mathf.Min(colW * 0.75f, inner.height * 0.36f));
            }
            Widgets.Section(new Rect(rx, ry, colW, Kit.S(18)), "CAMERA");
            ry += Kit.S(24);
            ry = Slider(rx, ry, colW, AnimBrowserConfig.SmartCaptureSideAngle, "Side angle: {0}°", 0f, 90f, 1f);
            ry = Slider(rx, ry, colW, AnimBrowserConfig.SmartCapturePitch, "From above: {0}°", 0f, 45f, 1f);
            ry = Slider(rx, ry, colW, AnimBrowserConfig.SmartCaptureMargin, "Margin: {0} %", 0f, 0.2f, 100f);
            ry = Slider(rx, ry, colW, AnimBrowserConfig.SmartCaptureSettle, "Settle time: {0} s", 0.2f, 5f, 1f, "0.0");
            if (AnimBrowserConfig.SmartCaptureLongSide is { } res)
            {
                Widgets.Label(new Rect(rx, ry, colW, Kit.S(18)), "Thumbnail resolution (long side, px)", small: true);
                ry += Kit.S(18);
                int cur = System.Array.IndexOf(AnimBrowserConfig.ThumbnailResolutions, AnimBrowserConfig.ThumbnailLongSide);
                int sel = Widgets.Tabs(new Rect(rx, ry, colW, Kit.T.RowH), ResLabels, cur);
                if (sel != cur && sel >= 0) res.Value = AnimBrowserConfig.ThumbnailResolutions[sel];
                ry += Kit.T.RowH + Kit.S(8);
            }
            if (AnimBrowserConfig.SmartCaptureEyesToCamera is { } eyes)
            {
                bool v = Widgets.Toggle(new Rect(rx, ry, colW, Kit.S(20)), "Eyes to the camera", eyes.Value);
                if (v != eyes.Value) eyes.Value = v;
                ry += Kit.S(26);
            }
            Widgets.Label(new Rect(rx, ry, colW, Kit.S(36)), "The frame is measured over one full cycle of the motion; the picture is taken in the middle of it (cards: the loop phase).", dim: true, small: true);

            int n = plan.Count(_chosen);
            Rect start = new Rect(inner.x, inner.yMax - rowH, Kit.S(200), rowH);
            Rect cancel = new Rect(start.xMax + Kit.S(8), start.y, Kit.S(100), rowH);
            if (Widgets.Button(start, "Capture " + n + " picture" + (n == 1 ? "" : "s"), "camera", ButtonKind.Primary, n > 0 && chars > 0,
                    n == 0 ? "Nothing chosen" : chars == 0 ? "No character selected" : null))
            {
                var chosen = new HashSet<CaptureClass>(_chosen);
                _w.MiddleView = AnimBrowserWindow.Middle.Gallery;
                _previewSig = "";
                C.StartSmartCapture(_scope, chosen);
            }
            if (Widgets.Button(cancel, "Close", "x", ButtonKind.Ghost))
            {
                _w.MiddleView = AnimBrowserWindow.Middle.Gallery;
                _previewSig = "";
                C.EndCapturePreview();
            }
            Rect manual = new Rect(inner.xMax - Kit.S(190), start.y, Kit.S(190), rowH);
            if (Widgets.Button(manual, "Frame by hand instead", "crop", ButtonKind.Ghost, chars > 0)) _w.StartManualCapture(_scope);
        }

        /// <summary>Keeps the live preview in step: new tiles when the choice or the selection changes, a new render
        /// when a camera setting changes. The controller ends it when this view is no longer drawn.</summary>
        private void UpdatePreview()
        {
            if (!C.SmartCaptureAvailable || C.SmartCaptureActive || _w.CaptureBusy) return;
            C.CapturePreviewHeartbeat();
            string sig = string.Join(",", _chosen.Select(c => ((int)c).ToString()).OrderBy(x => x).ToArray()) + "|" + _scope.Count + "|" +
                         string.Join(",", C.SelectedChars.Select(AnimController.CharKey).OrderBy(x => x, System.StringComparer.Ordinal).ToArray());
            if (sig != _previewSig || (!C.CapturePreviewActive && C.SelectedChars.Count > 0))
            {
                _previewSig = sig;
                C.BeginCapturePreview(_scope, _chosen);
            }
            string cam = (AnimBrowserConfig.SmartCaptureSideAngle?.Value ?? 0f) + "|" + (AnimBrowserConfig.SmartCapturePitch?.Value ?? 0f) + "|" +
                         (AnimBrowserConfig.SmartCaptureMargin?.Value ?? 0f) + "|" + (AnimBrowserConfig.SmartCaptureEyesToCamera?.Value ?? true);
            if (cam != _cameraSig)
            {
                if (_cameraSig.Length > 0) C.CapturePreviewDirty();
                _cameraSig = cam;
            }
        }

        private float DrawPreview(float x, float y, float w, float h)
        {
            var box = new Rect(x, y, w, h);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(box, new Color(0f, 0f, 0f, 0.35f), Kit.T.RadiusPanel);
                var tex = C.CapturePreviewImage;
                if (tex != null && C.CapturePreviewActive)
                    GUI.DrawTexture(new Rect(box.x + Kit.S(4), box.y + Kit.S(4), box.width - Kit.S(8), box.height - Kit.S(8)), tex, ScaleMode.ScaleToFit);
            }
            if (C.CapturePreviewBusy)
                Widgets.Label(new Rect(box.x + Kit.S(8), box.y + Kit.S(6), box.width - Kit.S(16), Kit.S(18)), "Rendering preview…", dim: true, small: true);
            y += h + Kit.S(4);
            float bw = Kit.S(28);
            Rect prev = new Rect(x, y, bw, Kit.T.RowH), next = new Rect(x + w - bw, y, bw, Kit.T.RowH);
            bool on = C.CapturePreviewActive;
            if (Widgets.IconButton(prev, "chevron-left", "Previous tile") && on) C.CapturePreviewStep(-1);
            if (Widgets.IconButton(next, "chevron-right", "Next tile") && on) C.CapturePreviewStep(1);
            Rect cap = new Rect(prev.xMax + Kit.S(6), y, w - 2 * bw - Kit.S(12), Kit.T.RowH);
            Widgets.Label(cap, Kit.Fit(C.CapturePreviewCaption, Kit.Small, cap.width), small: true);
            return y + Kit.T.RowH + Kit.S(10);
        }

        private float ClassRow(float x, float y, float w, CaptureClass c, string label, CapturePlan plan)
        {
            int n = plan.Count(c);
            bool on = _chosen.Contains(c);
            bool v = Widgets.Toggle(new Rect(x, y, w, Kit.S(20)), label + " · " + n, on, n > 0);
            if (v != on)
            {
                if (v) _chosen.Add(c); else _chosen.Remove(c);
            }
            return y + Kit.S(26);
        }

        private static float Slider(float x, float y, float w, ConfigEntry<float>? entry, string label, float min, float max, float shown, string fmt = "0")
        {
            if (entry == null) return y;
            Widgets.Label(new Rect(x, y, w, Kit.S(18)), string.Format(label, (entry.Value * shown).ToString(fmt)), small: true);
            y += Kit.S(18);
            float v = Widgets.Slider(new Rect(x, y, w, Kit.S(18)), entry.Value, min, max);
            if (!Mathf.Approximately(v, entry.Value)) entry.Value = v;
            return y + Kit.S(24);
        }
    }
}
