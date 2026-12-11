using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.Help;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Smart Capture start dialog, as in the Pose Browser: what to capture, camera sliders, eyes option and a live
    /// preview of the shots exactly as they would be taken. Cancel puts the scene back.</summary>
    internal sealed partial class Dialogs
    {
        private bool _scNoImage = true, _scOld = true, _scAuto;
        private IReadOnlyList<Entry> _scScope = new List<Entry>();
        private CapturePlan? _scPlan;
        private float _scPlanAt;
        private string _scPreviewSig = "";

        /// <param name="scope">Exactly these tiles (tile menu, inspector); null = the selection of the view, else the whole view.</param>
        public void ShowSmartCaptureStart(IReadOnlyList<Entry>? scope = null)
        {
            if (_w.CaptureBusy || C.Loading) return;
            _scScope = scope ?? C.CaptureScope();
            _scPlan = C.PlanCapture(_scScope);
            _scPlanAt = Time.realtimeSinceStartup;
            if (_scPlan.Jobs.Count == 0)
            {
                var skip = _scPlan.Skipped.FirstOrDefault();
                C.Message(skip != null ? "Nothing to capture — " + skip.Name + ": " + skip.Reason : "Nothing to capture.", skip != null);
                return;
            }
            _scNoImage = true;
            _scOld = true;
            _scAuto = scope != null; // an explicit "capture this" also re-captures auto-captured pictures
            _scPreviewSig = "";
            OpenCustom("Smart capture", 900, 560, DrawSmartCaptureStart, () => C.EndCapturePreview());
        }

        private HashSet<CaptureClass> ScChosen()
        {
            var set = new HashSet<CaptureClass>();
            if (_scNoImage) set.Add(CaptureClass.NoImage);
            if (_scOld) set.Add(CaptureClass.OldImage);
            if (_scAuto) set.Add(CaptureClass.AutoCaptured);
            return set;
        }

        private float DrawSmartCaptureStart(Rect body)
        {
            Event e = Event.current;
            // the character selection can change while the dialog is open
            if (Time.realtimeSinceStartup - _scPlanAt > 1f)
            {
                _scPlan = C.PlanCapture(_scScope);
                _scPlanAt = Time.realtimeSinceStartup;
            }
            var plan = _scPlan!;
            KeepPreview();
            float rowH = Kit.T.RowH, leftW = Kit.S(380), y = body.y;
            if (Widgets.IconButton(new Rect(body.x + leftW - rowH, body.y, rowH, rowH), "circle-help", "How Smart Capture works"))
            {
                Close();
                _w.OpenHelp(HelpTopics.Capture);
                return 0;
            }
            Rect left = new Rect(body.x, body.y, leftW, body.height - rowH - Kit.S(10));
            Rect right = new Rect(body.x + leftW + Kit.S(16), body.y, body.width - leftW - Kit.S(16), body.height - rowH - Kit.S(10));

            // ---- left: what to capture, camera, estimate
            int chars = C.SelectedChars.Count;
            int cards = plan.Jobs.Count(j => _scScope.Any(x => x.Key == j.Key && x.Card != null));
            string summary = plan.Jobs.Count.ToString("N0") + " pictures (" + (plan.Jobs.Count - cards).ToString("N0") + " animations" +
                             (cards > 0 ? ", " + cards + " cards" : "") + ")" + (plan.Skipped.Count > 0 ? " · " + plan.Skipped.Count + " skipped" : "");
            Gfx.Text(new Rect(left.x, y, left.width - rowH - Kit.S(6), Kit.S(40)), summary, Wrap(false), Kit.Text);
            y += Kit.S(44);
            if (chars == 0)
            {
                Gfx.Text(new Rect(left.x, y, left.width, Kit.S(34)), "Select the character(s) in Studio first — every role of a card needs a fitting character.", Wrap(), Kit.Danger);
                y += Kit.S(38);
            }
            Widgets.Label(new Rect(left.x, y, left.width, Kit.S(18)), "Capture", dim: true, small: true);
            y += Kit.S(22);
            y = ScToggle(left, y, ref _scNoImage, "Tiles without a picture", plan.Count(CaptureClass.NoImage));
            y = ScToggle(left, y, ref _scOld, "Tiles with an older picture (old files stay)", plan.Count(CaptureClass.OldImage));
            y = ScToggle(left, y, ref _scAuto, "Already auto-captured", plan.Count(CaptureClass.AutoCaptured));
            if (plan.Skipped.Count > 0)
            {
                var g = plan.Skipped.GroupBy(s => s.Reason).OrderByDescending(x => x.Count()).First();
                string names = string.Join(", ", g.Take(2).Select(s => s.Name).ToArray()) + (g.Count() > 2 ? " …" : "");
                Widgets.Label(new Rect(left.x, y, left.width, Kit.S(18)), Kit.Fit("Skipped: " + g.Count() + " × " + g.Key + " (" + names + ")", Kit.Small, left.width), dim: true, small: true);
                y += Kit.S(20);
            }
            y += Kit.S(10);

            Widgets.Label(new Rect(left.x, y, left.width, Kit.S(18)), "Camera", dim: true, small: true);
            y += Kit.S(22);
            y = ScSlider(left, y, rowH, AnimBrowserConfig.SmartCaptureSideAngle, "Side angle: {0}°", 0f, 90f, 5f, 1f);
            y = ScSlider(left, y, rowH, AnimBrowserConfig.SmartCapturePitch, "From above: {0}°", 0f, 45f, 5f, 1f);
            y = ScSlider(left, y, rowH, AnimBrowserConfig.SmartCaptureMargin, "Margin: {0} %", 0f, 0.2f, 0.01f, 100f);
            if (AnimBrowserConfig.SmartCaptureSettle is { } settle)
            {
                float lw = Kit.S(150);
                Widgets.Label(new Rect(left.x, y, lw, rowH), "Settle time: " + settle.Value.ToString("0.0") + " s", small: true);
                float nv = Mathf.Round(Widgets.Slider(new Rect(left.x + lw + Kit.S(4), y, left.width - lw - Kit.S(4), rowH), settle.Value, 0.2f, 5f) * 10f) / 10f;
                if (Mathf.Abs(nv - settle.Value) > 0.01f) settle.Value = nv;
                y += rowH;
                Widgets.Label(new Rect(left.x, y, left.width, Kit.S(16)), "Time for hair and clothes to settle · recommended 1 s", dim: true, small: true);
                y += Kit.S(20);
            }
            if (AnimBrowserConfig.SmartCaptureEyesToCamera is { } eyes)
            {
                bool v = Widgets.Toggle(new Rect(left.x, y, left.width, Kit.S(20)), "Eyes look at the camera", eyes.Value,
                    tooltip: "Only the eyes turn to the capture camera; the head stays as the animation has it");
                if (v != eyes.Value) { eyes.Value = v; C.CapturePreviewDirty(0f); }
                y += Kit.S(28);
            }
            if (AnimBrowserConfig.SheetEnabled is { } sheetOn)
            {
                bool v = Widgets.Toggle(new Rect(left.x, y, left.width, Kit.S(20)), "Also record the hover animation", sheetOn.Value,
                    tooltip: "One cycle per tile in real time; hovering the tile then plays it. Frame rate and size: ⋯ → Settings…");
                if (v != sheetOn.Value) sheetOn.Value = v;
                y += Kit.S(28);
            }

            var chosen = ScChosen();
            int n = plan.Count(chosen);
            float per = Mathf.Clamp(AnimBrowserConfig.SmartCaptureSettle?.Value ?? 1f, 0.2f, 30f) + 1.2f;
            // the hover animation: calm down, then one cycle (most cycles are short; long ones are capped)
            if (AnimBrowserConfig.SheetEnabled?.Value ?? true) per += 0.6f + Mathf.Min(4f, AnimBrowserConfig.SheetMaxSeconds?.Value ?? 8f) + 0.5f;
            float min = n * per / 60f;
            Widgets.Label(new Rect(left.x, left.yMax - Kit.S(18), left.width, Kit.S(18)),
                n == 0 ? "Nothing selected." : $"{n:N0} pictures · ≈ {(min < 1f ? "<1" : Mathf.CeilToInt(min).ToString())} min · Esc cancels", dim: true, small: true);

            // ---- right: preview
            float navH = rowH;
            Rect box = new Rect(right.x, right.y, right.width, right.height - navH - Kit.S(26));
            Gfx.Rect(box, Kit.FieldBg, Kit.S(6));
            Texture? tex = C.CapturePreviewAnimate && _w.PreviewSheets.Loaded ? _w.PreviewSheets.Current() : C.CapturePreviewImage;
            if (tex != null && tex.width > 2 && tex.height > 2 && C.CapturePreviewActive)
            {
                float s = Mathf.Min(box.width / tex.width, box.height / tex.height);
                float iw = tex.width * s, ih = tex.height * s;
                Gfx.Texture(new Rect(box.x + (box.width - iw) / 2f, box.y + (box.height - ih) / 2f, iw, ih), tex, Kit.S(4), Color.white);
            }
            if (C.CapturePreviewBusy)
                Widgets.Label(new Rect(box.x + Kit.S(8), box.y + Kit.S(6), box.width, Kit.S(18)),
                    C.CapturePreviewAnimate ? "Recording the animation…" : "Rendering preview…", dim: true, small: true);
            Widgets.Label(new Rect(right.x, box.yMax + Kit.S(4), right.width, Kit.S(18)), Kit.Fit(C.CapturePreviewCaption, Kit.Small, right.width), small: true);
            float bw = Kit.S(44);
            Rect prev = new Rect(right.x + right.width / 2f - bw - Kit.S(4), right.yMax - navH, bw, navH);
            Rect next = new Rect(right.x + right.width / 2f + Kit.S(4), right.yMax - navH, bw, navH);
            if (Widgets.Button(prev, "", "chevron-left", tooltip: "Previous shot")) C.CapturePreviewStep(-1);
            if (Widgets.Button(next, "", "chevron-right", tooltip: "Next shot")) C.CapturePreviewStep(1);
#if HS2 || AI
            Rect play = new Rect(right.xMax - Kit.S(150), right.yMax - navH, Kit.S(150), navH);
            bool anim = C.CapturePreviewAnimate;
            if (Widgets.Button(play, anim ? "Show the picture" : "Play animation", anim ? "pause" : "play", ButtonKind.Ghost,
                    tooltip: anim ? "Back to the still picture" : "Records the hover animation of this tile and plays it (takes a few seconds)"))
                C.CapturePreviewAnimate = !anim;
#endif

            // ---- buttons
            float bw2 = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw2, body.yMax - rowH, bw2, rowH);
            Rect cancel = new Rect(ok.x - bw2 - Kit.S(6), ok.y, bw2, rowH);
            Rect manual = new Rect(body.x, body.yMax - rowH, Kit.S(190), rowH);
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (Widgets.Button(manual, "Frame by hand instead", "crop", ButtonKind.Ghost, chars > 0))
            {
                var scope = _scScope;
                Close();
                _w.StartManualCapture(scope);
                return 0;
            }
            if (Widgets.Button(cancel, "Cancel") || esc)
            {
                if (esc) e.Use();
                return -1;
            }
            if (Widgets.Button(ok, "Start", "camera", ButtonKind.Primary, enabled: n > 0 && chars > 0))
            {
                var scope = _scScope;
                Close();
                C.StartSmartCapture(scope, chosen);
                return 0;
            }
            return 0;
        }

        /// <summary>Keeps the live preview in step: new tiles when the choice or the selection changes.</summary>
        private void KeepPreview()
        {
            C.CapturePreviewHeartbeat();
            string sig = (_scNoImage ? "n" : "") + (_scOld ? "o" : "") + (_scAuto ? "a" : "") + "|" +
                         string.Join(",", C.SelectedChars.Select(AnimController.CharKey).OrderBy(x => x, System.StringComparer.Ordinal).ToArray());
            if (sig != _scPreviewSig || (!C.CapturePreviewActive && C.SelectedChars.Count > 0))
            {
                _scPreviewSig = sig;
                C.BeginCapturePreview(_scScope, ScChosen());
            }
        }

        private static float ScToggle(Rect area, float y, ref bool value, string label, int count)
        {
            if (count == 0) return y;
            bool v = Widgets.Toggle(new Rect(area.x, y, area.width, Kit.S(20)), label + "  (" + count.ToString("N0") + ")", value);
            if (v != value) value = v;
            return y + Kit.S(24);
        }

        private float ScSlider(Rect area, float y, float rowH, BepInEx.Configuration.ConfigEntry<float>? entry, string label,
            float min, float max, float step, float shown)
        {
            if (entry == null) return y;
            float lw = Kit.S(150);
            Widgets.Label(new Rect(area.x, y, lw, rowH), string.Format(label, Mathf.RoundToInt(entry.Value * shown)), small: true);
            float nv = Mathf.Round(Widgets.Slider(new Rect(area.x + lw + Kit.S(4), y, area.width - lw - Kit.S(4), rowH), entry.Value, min, max) / step) * step;
            if (Mathf.Abs(nv - entry.Value) > step * 0.01f)
            {
                entry.Value = nv;
                C.CapturePreviewDirty();
            }
            return y + rowH + Kit.S(4);
        }
    }
}
