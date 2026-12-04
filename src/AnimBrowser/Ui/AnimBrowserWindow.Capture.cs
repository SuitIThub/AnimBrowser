using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Integration;
using KKAPI.Utilities;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using Studio;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Thumbnails (spec §7.6): Smart Capture start view, its progress box (replaces the window while it runs),
    /// and the manual capture (the only way on KKS, an option on HS2/AI).</summary>
    public sealed partial class AnimBrowserWindow
    {
        private CaptureStartView? _captureStart;
        private ManualCapture? _manual;
        private ManualCapture Manual => _manual ??= new ManualCapture();

        internal bool CaptureBusy => C.SmartCaptureActive || (_manual != null && _manual.IsActive);

        /// <summary>Opens the start view for <paramref name="scope"/> (null = selection, else the current view).</summary>
        internal void OpenSmartCapture(IReadOnlyList<Entry>? scope = null)
        {
            if (CaptureBusy || C.Loading) return;
            if (!C.SmartCaptureAvailable)
            {
                StartManualCapture(scope ?? C.CaptureScope());
                return;
            }
            _captureStart ??= new CaptureStartView(this);
            _captureStart.Open(scope ?? C.CaptureScope());
            MiddleView = Middle.Capture;
        }

        partial void DrawCaptureStart(Rect r, ref bool drawn)
        {
            if (_captureStart == null) return;
            _captureStart.Draw(r);
            drawn = MiddleView == Middle.Capture;
        }

        partial void MainMenuCapture(List<MenuItem> items)
        {
            bool smart = C.SmartCaptureAvailable;
            items.Add(MenuItem.Sep());
            items.Add(new MenuItem(smart ? "Smart capture…" : "Capture thumbnails…", "camera", () => OpenSmartCapture(), !CaptureBusy && !C.Loading));
            if (smart) items.Add(new MenuItem("Capture thumbnails by hand…", "crop", () => StartManualCapture(C.CaptureScope()), !CaptureBusy && !C.Loading));
        }

        partial void TileMenuCapture(Entry e, List<MenuItem> items)
        {
            var scope = C.Selected.Contains(e.Key) && C.Selected.Count > 1 ? C.CaptureScope() : new List<Entry> { e };
            string what = scope.Count > 1 ? scope.Count + " selected" : "this";
            items.Add(MenuItem.Sep());
            if (C.SmartCaptureAvailable)
            {
                items.Add(new MenuItem("Smart capture " + what, "camera", () =>
                    C.StartSmartCapture(scope, new HashSet<CaptureClass> { CaptureClass.NoImage, CaptureClass.OldImage, CaptureClass.AutoCaptured }), !CaptureBusy));
            }
            items.Add(new MenuItem("Capture " + what + " by hand", "crop", () => StartManualCapture(scope), !CaptureBusy));
        }

        partial void DrawWhileHiddenCapture(ref bool draw)
        {
            if (CaptureBusy) draw = true;
        }

        partial void DrawCaptureInstead(ref bool handled)
        {
            if (_manual != null && _manual.IsActive)
            {
                _manual.DrawOverlay();
                handled = true;
                return;
            }
            if (!C.SmartCaptureActive) return;
            handled = true;
            DrawSmartProgress();
        }

        private Rect _progressRect;

        private void DrawSmartProgress()
        {
            float w = Kit.S(360), h = Kit.S(96);
            _progressRect = new Rect((Screen.width - w) / 2f, Kit.S(16), w, h);
            GUI.Window(SandboxImguiWindowIds.AnimBrowser.Main, _progressRect, _ =>
            {
                Menus.CurrentWindow = SandboxImguiWindowIds.AnimBrowser.Main;
                var t = Kit.T;
                Rect all = new Rect(0, 0, w, h);
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(all, Kit.WindowBg, t.RadiusWindow);
                    Gfx.Outline(all, Kit.Border, t.RadiusWindow, Mathf.Max(1f, t.BorderWidth));
                }
                float x = Kit.S(10), y = Kit.S(8), iw = w - Kit.S(20);
                Gfx.Text(new Rect(x, y, iw, Kit.S(20)), C.SmartCapturePaused ? "Smart capture · paused" : "Smart capture", Kit.Title, Kit.Text);
                y += Kit.S(22);
                Gfx.Text(new Rect(x, y, iw, Kit.S(18)), Kit.Fit(C.SmartProgressText, Kit.Small, iw), Kit.Small, Kit.TextDim);
                y += Kit.S(20);
                if (Event.current.type == EventType.Repaint)
                {
                    Rect bar = new Rect(x, y, iw, Kit.S(4));
                    Gfx.Rect(bar, Kit.CardBg, Kit.S(2));
                    Gfx.Rect(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(C.SmartProgress01), bar.height), Kit.Accent, Kit.S(2));
                }
                y += Kit.S(10);
                float bw = (iw - Kit.S(6)) / 2f;
                if (Widgets.Button(new Rect(x, y, bw, t.RowH), C.SmartCapturePaused ? "Continue" : "Pause", C.SmartCapturePaused ? "play" : "pause", ButtonKind.Normal))
                    C.SmartCapturePaused = !C.SmartCapturePaused;
                if (Widgets.Button(new Rect(x + bw + Kit.S(6), y, bw, t.RowH), "Cancel", "x", ButtonKind.Ghost)) C.CancelSmartCapture();
                Tooltip.DrawActive(all);
            }, GUIContent.none, GUIStyle.none);
            IMGUIUtils.EatInputInRect(_progressRect);
        }

        // ---------------------------------------------------------------- manual capture

        private readonly List<(OCIChar Char, AnimState State)> _manualRestore = new List<(OCIChar, AnimState)>();
        private List<OCIChar> _manualChars = new List<OCIChar>();

        internal void StartManualCapture(IReadOnlyList<Entry> scope)
        {
            if (CaptureBusy) return;
            C.RefreshCharacters();
            var sel = C.SelectedChars.ToList();
            if (sel.Count == 0) { C.Message("Select the character(s) to capture with first."); return; }
            var list = scope.GroupBy(e => e.Key).Select(g => g.First()).ToList();
            if (list.Count == 0) { C.Message("Nothing to capture."); return; }
            _manualRestore.Clear();
            foreach (var c in sel) _manualRestore.Add((c, Playback.Read(c, C.SpeedBeforePause(c))));
            MiddleView = Middle.Gallery;
            C.EndCapturePreview();
            Manual.StartCapture(this, list,
                onApplyItem: e =>
                {
                    try { _manualChars = C.ApplyForCapture(e, sel); }
                    catch (Exception ex) { _manualChars = new List<OCIChar>(); C.Message("Could not apply: " + ex.Message, true); }
                    foreach (var c in _manualChars) c.animeSpeed = 0f;
                },
                onCaptured: (e, png) => C.Commit(e, png, null),
                onComplete: () => C.Message("Manual capture finished."),
                onPrepareCapture: t =>
                {
                    foreach (var c in _manualChars) AnimPlaybackService.SetNormalizedTime(c, t);
                },
                onSessionEnd: () =>
                {
                    foreach (var (c, s) in _manualRestore) Playback.Restore(c, s);
                    _manualRestore.Clear();
                    _manualChars = new List<OCIChar>();
                    Gallery.ForgetThumbs();
                    C.RefreshEntries();
                });
            Manual.CaptureProgress01 = 0.5f;
        }
    }

    /// <summary>The shared on-screen capture session (frame a square, Capture/Skip; Core), for Anim Browser tiles.</summary>
    internal sealed class ManualCapture : ThumbnailCaptureSession<Entry>
    {
        public static int OutputSize => AnimBrowserConfig.ThumbnailLongSide;

        protected override string GetDisplayName(Entry e) => AnimBrowserApi.Window?.C.NameOf(e) ?? e.Key;
        protected override float ScalePx(float value) => Kit.S(value);
        protected override float AutoCaptureDelaySeconds() => AnimBrowserConfig.SmartCaptureSettle?.Value ?? 1f;
        protected override Texture2D CaptureScreenArea(Camera camera, Rect screenRect) => ScreenCapture2D.CaptureScreenArea(camera, screenRect, OutputSize);
    }
}
