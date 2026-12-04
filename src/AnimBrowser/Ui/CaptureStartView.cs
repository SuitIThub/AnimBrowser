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
                C.StartSmartCapture(_scope, chosen);
            }
            if (Widgets.Button(cancel, "Close", "x", ButtonKind.Ghost)) _w.MiddleView = AnimBrowserWindow.Middle.Gallery;
            Rect manual = new Rect(inner.xMax - Kit.S(190), start.y, Kit.S(190), rowH);
            if (Widgets.Button(manual, "Frame by hand instead", "crop", ButtonKind.Ghost, chars > 0)) _w.StartManualCapture(_scope);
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
