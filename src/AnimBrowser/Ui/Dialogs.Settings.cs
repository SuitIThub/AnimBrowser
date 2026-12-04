using System;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Help;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>The settings dialog (⋯ → Settings…), laid out as in the Pose Browser: look, library, applying, plugins,
    /// Smart Capture, updates, hotkeys.</summary>
    internal sealed partial class Dialogs
    {
        private static readonly string[] PresetNames = { "Graphite", "Glass", "Paper" };
        private static readonly string[] ThumbResLabels = Array.ConvertAll(AnimBrowserConfig.ThumbnailResolutions, v => v.ToString());
        private Color _accentEdit;

        public void ShowSettings()
        {
            ColorUtility.TryParseHtmlString("#" + C.Options.AccentHex, out _accentEdit);
            _viewH = 400f;
            OpenCustom("Settings", 440, 640, DrawSettings);
        }

        private float DrawSettings(Rect body)
        {
            if (HelpButton(body, HelpTopics.Settings)) return 0;
            float rowH = Kit.T.RowH;
            Rect view = new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(10));
            var o = C.Options;
            bool closeForPlugins = false;
            ScrollBody(view, "ab_settings", (w, y) =>
            {
                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "LOOK");
                y += Kit.S(22);
                int p = Widgets.Tabs(new Rect(0, y, w, rowH), PresetNames, o.Preset);
                if (p != o.Preset) { o.Preset = p; C.SaveOptions(); }
                y += rowH + Kit.S(8);
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Accent colour", dim: true, small: true);
                y += Kit.S(20);
                float pw = Mathf.Min(w, Kit.S(280));
                if (ColorPicker.Draw(new Rect(0, y, pw, 0), "accent", ref _accentEdit))
                {
                    o.AccentHex = ColorUtility.ToHtmlStringRGB(_accentEdit);
                    C.SaveOptions();
                }
                y += ColorPicker.HeightFor(pw) + Kit.S(8);
                Widgets.Label(new Rect(0, y, Kit.S(120), rowH), "UI scale " + o.UiScale.ToString("0.00"), small: true);
                float sc = Widgets.Slider(new Rect(Kit.S(124), y, w - Kit.S(124), rowH), o.UiScale, 0.75f, 2f);
                float snapped = Mathf.Round(sc * 20f) / 20f;
                if (!Mathf.Approximately(snapped, o.UiScale))
                {
                    o.UiScale = snapped;
                    C.SaveOptions();
                }
                y += rowH + Kit.S(10);

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "LIBRARY");
                y += Kit.S(22);
                bool tr = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Show translated names", o.ShowTranslated,
                    tooltip: "Off: the original (often Japanese) names. Your own renames always win.");
                if (tr != o.ShowTranslated) C.SetShowTranslated(tr);
                y += Kit.S(24);
                bool hv = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Play the animation when hovering a tile", o.HoverPreview);
                if (hv != o.HoverPreview) { o.HoverPreview = hv; C.SaveOptions(); }
                y += Kit.S(24);
                bool hide = C.Data.HideNonStudio;
                bool nh = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Hide animations Studio does not list", hide,
                    tooltip: "Some mods add animations that Studio's own list leaves out (as in the old Anim Browser)");
                if (nh != hide) C.Edit(d => { d.HideNonStudio = nh; return true; });
                y += Kit.S(24);
                if (Widgets.Button(new Rect(0, y, Kit.S(200), rowH), C.Reloading ? "Reloading…" : "Reload catalog", "refresh-cw", ButtonKind.Ghost,
                        !C.Loading && !C.Reloading && !_w.CaptureBusy, "Reads Studio's animation list again; your library changes are kept"))
                    C.ReloadCatalog();
                y += rowH + Kit.S(10);

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "APPLYING ANIMATIONS");
                y += Kit.S(22);
                if (AnimBrowserConfig.HistoryMaxEntries is { } hm)
                {
                    Widgets.Label(new Rect(0, y, Kit.S(170), rowH), "History per character: " + hm.Value, small: true);
                    int nv = Mathf.RoundToInt(Widgets.Slider(new Rect(Kit.S(174), y, w - Kit.S(174), rowH), hm.Value, 20, 1000) / 10f) * 10;
                    if (nv != hm.Value) hm.Value = nv;
                    y += rowH + Kit.S(4);
                }
                Gfx.Text(new Rect(0, y, w, Kit.S(34)), "Which character gets which role of a card follows the priority list on the Chars tab.", Wrap(), Kit.TextDim);
                y += Kit.S(38);

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "PLUGINS");
                y += Kit.S(22);
                if (AnimBrowserConfig.AutoTranslate is { } at)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Translate names with XUnity Auto Translator", at.Value);
                    if (v != at.Value) at.Value = v;
                    y += Kit.S(24);
                }
                if (Widgets.Button(new Rect(0, y, Kit.S(200), rowH), "Open the Plugins tab", "puzzle", ButtonKind.Normal))
                    closeForPlugins = true;
                y += rowH + Kit.S(10);
#if HS2 || AI
                y = DrawSmartCaptureSettings(w, y, rowH);
#endif

                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "UPDATES");
                y += Kit.S(22);
                if (AnimBrowserConfig.CheckForUpdates is { } cu)
                {
                    bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Check for updates when Studio starts", cu.Value,
                        tooltip: "Asks GitHub once per start; a newer release shows an update chip in the header");
                    if (v != cu.Value) cu.Value = v;
                    y += Kit.S(24);
                }
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "Installed: " + AnimBrowserVersionInfo.Version, dim: true, small: true);
                y += Kit.S(26);
                Widgets.Section(new Rect(0, y, w, Kit.S(18)), "HOTKEYS");
                y += Kit.S(22);
                Gfx.Text(new Rect(0, y, w, Kit.S(34)), "Assign them in Configuration Manager → Anim Browser · Keyboard shortcuts.", Wrap(), Kit.TextDim);
                return y + Kit.S(38);
            });
            if (closeForPlugins)
            {
                _w.OpenInspectorTab(InspectorTabs.Plugins);
                return -1;
            }
            return CloseButton(body) ? -1 : 0;
        }

#if HS2 || AI
        private float DrawSmartCaptureSettings(float w, float y, float rowH)
        {
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "SMART CAPTURE");
            y += Kit.S(22);
            float lw = Kit.S(170);
            y = SettingSlider(w, y, rowH, lw, AnimBrowserConfig.SmartCaptureSideAngle, "Side angle: {0}°", 0f, 90f, 5f, 1f);
            y = SettingSlider(w, y, rowH, lw, AnimBrowserConfig.SmartCapturePitch, "Look from above: {0}°", 0f, 45f, 5f, 1f);
            y = SettingSlider(w, y, rowH, lw, AnimBrowserConfig.SmartCaptureMargin, "Margin: {0} %", 0f, 0.2f, 0.01f, 100f);
            if (AnimBrowserConfig.SmartCaptureSettle is { } st)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Settle time: " + st.Value.ToString("0.0") + " s", small: true);
                float nv = Mathf.Round(Widgets.Slider(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), st.Value, 0.2f, 5f) * 10f) / 10f;
                if (Mathf.Abs(nv - st.Value) > 0.01f) st.Value = nv;
                y += rowH + Kit.S(4);
            }
            if (AnimBrowserConfig.SmartCaptureEyesToCamera is { } eyes)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Eyes look at the camera", eyes.Value);
                if (v != eyes.Value) eyes.Value = v;
                y += Kit.S(24);
            }
            if (AnimBrowserConfig.SmartCaptureLongSide is { } res)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Thumbnail resolution", small: true);
                int cur = Array.IndexOf(AnimBrowserConfig.ThumbnailResolutions, AnimBrowserConfig.ThumbnailLongSide);
                int sel = Widgets.Tabs(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), ThumbResLabels, cur);
                if (sel != cur && sel >= 0) res.Value = AnimBrowserConfig.ThumbnailResolutions[sel];
                y += rowH + Kit.S(2);
                Widgets.Label(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), Kit.S(18)), "Long side in px · larger is sharper, files get bigger · applies to new captures", dim: true, small: true);
                y += Kit.S(22);
            }
            y = DrawHoverAnimationSettings(w, y, rowH, lw);
            if (AnimBrowserConfig.SmartCaptureGeneration is { } gen &&
                Widgets.Button(new Rect(0, y, Kit.S(220), rowH), "Reset auto-capture marks", "refresh-cw", ButtonKind.Ghost,
                    tooltip: "Every tile counts as not auto-captured again (no file is changed)"))
                Confirm("Reset auto-capture marks", "Treat all automatically captured thumbnails as not captured?", "Reset", () =>
                {
                    gen.Value = gen.Value + 1;
                    ShowSettings();
                });
            return y + rowH + Kit.S(8);
        }
#endif

#if HS2 || AI
        private static readonly string[] SheetFrameRateLabels = Array.ConvertAll(AnimBrowserConfig.SheetFrameRateChoices, v => v.ToString());
        private static readonly string[] SheetSizeLabels = Array.ConvertAll(AnimBrowserConfig.SheetSizeChoices, v => v.ToString());

        /// <summary>Hover animation (spec 2026-12-04), inside the Smart capture section.</summary>
        private static float DrawHoverAnimationSettings(float w, float y, float rowH, float lw)
        {
            if (AnimBrowserConfig.SheetEnabled is not { } on) return y;
            bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Also record the hover animation", on.Value,
                tooltip: "One cycle per tile in real time; hovering the tile plays it");
            if (v != on.Value) on.Value = v;
            y += Kit.S(24);
            if (!on.Value) return y;
            if (AnimBrowserConfig.SheetFrameRate is { } fr)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Frame rate (fps)", small: true);
                int cur = Array.IndexOf(AnimBrowserConfig.SheetFrameRateChoices, AnimBrowserConfig.SheetFps);
                int sel = Widgets.Tabs(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), SheetFrameRateLabels, cur);
                if (sel != cur && sel >= 0) fr.Value = AnimBrowserConfig.SheetFrameRateChoices[sel];
                y += rowH + Kit.S(4);
            }
            if (AnimBrowserConfig.SheetSize is { } sz)
            {
                Widgets.Label(new Rect(0, y, lw, rowH), "Animation size (px)", small: true);
                int cur = Array.IndexOf(AnimBrowserConfig.SheetSizeChoices, AnimBrowserConfig.SheetLongSide);
                int sel = Widgets.Tabs(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), SheetSizeLabels, cur);
                if (sel != cur && sel >= 0) sz.Value = AnimBrowserConfig.SheetSizeChoices[sel];
                y += rowH + Kit.S(2);
                // measured: 16 portrait frames at 256 → 192 KB (about 0.1 byte per pixel)
                int kb = Mathf.RoundToInt(AnimBrowserConfig.SheetFps * AnimBrowserConfig.SheetLongSide * AnimBrowserConfig.SheetLongSide * 1.78f * 0.105f / 1024f);
                Widgets.Label(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), Kit.S(18)), "≈ " + kb + " KB per second of animation · applies to new captures", dim: true, small: true);
                y += Kit.S(22);
            }
            y = SettingSlider(w, y, rowH, lw, AnimBrowserConfig.SheetMaxSeconds, "Longest cycle: {0} s", 2f, 20f, 1f, 1f);
            y = SettingSlider(w, y, rowH, lw, AnimBrowserConfig.SheetFollowThreshold, "Follow walking: {0} %", 0.1f, 2f, 0.05f, 100f);
            Widgets.Label(new Rect(lw + Kit.S(4), y - Kit.S(2), w - lw - Kit.S(4), Kit.S(18)), "of body height · beyond, the camera follows", dim: true, small: true);
            return y + Kit.S(20);
        }
#endif

        private static float SettingSlider(float w, float y, float rowH, float lw, BepInEx.Configuration.ConfigEntry<float>? entry, string label,
            float min, float max, float step, float shown)
        {
            if (entry == null) return y;
            Widgets.Label(new Rect(0, y, lw, rowH), string.Format(label, Mathf.RoundToInt(entry.Value * shown)), small: true);
            float nv = Mathf.Round(Widgets.Slider(new Rect(lw + Kit.S(4), y, w - lw - Kit.S(4), rowH), entry.Value, min, max) / step) * step;
            if (Mathf.Abs(nv - entry.Value) > step * 0.01f) entry.Value = nv;
            return y + rowH + Kit.S(4);
        }
    }
}
