using System;
using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Layout;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Style;
using KKAPI.Utilities;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Anim Browser window (spec §5): header, tree column · gallery · inspector. Rect-cut layout only, so nothing
    /// can push the window wider; side columns collapse automatically when space runs out.</summary>
    public sealed partial class AnimBrowserWindow : SubWindow
    {
        internal AnimController C = null!;
        internal ThumbnailCache Thumbs = new ThumbnailCache();
        private TreeColumn _tree = null!;
        private GalleryView _gallery = null!;
        private Inspector _inspector = null!;
        internal AnimPreview Preview = null!;

        /// <summary>What the middle column shows.</summary>
        internal enum Middle { Gallery, Organize, Review, Help, Capture }
        internal Middle MiddleView = Middle.Gallery;

        private float _hiddenSince = -1f;
        private bool _started;
        private readonly int _resizeId = "ab_next_resize".GetHashCode();
        private int _resizeEdges;
        private Vector2 _resizeStartMouse;
        private Rect _resizeStartRect;
        private float _splitStartX, _splitStartW;
        private StyleTokens? _appliedTokens;
        private int _appliedPreset = -1;
        private string _appliedAccent = "";
        private float _appliedScale = -1f;
        internal bool FocusSearchPending;

        protected override void Start()
        {
            base.Start();
            windowID = SandboxImguiWindowIds.AnimBrowser.Main;
            windowTitle = "Anims";
            C = new AnimController(this);
            _tree = new TreeColumn(this);
            _gallery = new GalleryView(this);
            _inspector = new Inspector(this);
            Preview = new AnimPreview(this);
            InitControls();
            InitStash();
            InitOrganize();
            InitExtras();
            var o = C.Options;
            windowRect = new Rect(o.X, o.Y, o.W, o.H);
            ClampToScreen();
            AnimBrowserApi.Window = this;
            _started = true;
        }

        /// <summary>Later parts (organize view, dialogs, minimize, …) hook in here.</summary>
        partial void InitExtras();
        partial void InitControls();
        partial void ControlsHotkey();
        partial void DrawFloatingControls();
        partial void InitStash();
        partial void InitOrganize();
        partial void MainMenuOrganize(List<MenuItem> items);
        partial void StashHotkey();
        partial void DrawFloatingStash();
        partial void UndoRedoHotkeys();

        /// <summary>Floating windows (controls, stash, minimized logo) are drawn while the browser is closed.</summary>
        public override bool ShouldDrawWhileHidden
        {
            get
            {
                if (!_started) return false;
                bool b = C.Options.ControlsFloating || C.Options.StashFloating;
                DrawWhileHiddenExtra(ref b);
                return b;
            }
        }

        partial void DrawWhileHiddenExtra(ref bool draw);

        protected override void OnVisibilityChanged(bool visible)
        {
            if (!visible)
            {
                _hiddenSince = Time.realtimeSinceStartup;
                if (C != null)
                {
                    SaveRect();
                    C.FlushSaves();
                }
                Menus.Close();
                Preview?.Clear();
            }
            else
            {
                _hiddenSince = -1f;
            }
        }

        public bool IsVisible => isVisible;

        private void Update()
        {
            if (!_started) return;
            C.Tick(isVisible || C.Options.ControlsFloating || C.Options.StashFloating);
            if (GUIUtility.keyboardControl == 0)
            {
                ControlsHotkey();
                StashHotkey();
                UndoRedoHotkeys();
            }
            if (isVisible)
            {
                Thumbs.TickMainThread();
                Preview.Tick();
                Hotkeys();
            }
            else if (_hiddenSince > 0 && Time.realtimeSinceStartup - _hiddenSince > 10f && Thumbs.LoadedCount > 0)
            {
                Thumbs.ReleaseAll();
            }
            UpdateExtras();
        }

        partial void UpdateExtras();

        private void OnDestroy()
        {
            if (_started) C.FlushSaves();
            Preview?.Dispose();
            if (AnimBrowserApi.Window == this) AnimBrowserApi.Window = null;
        }

        private void Hotkeys()
        {
            if (GUIUtility.keyboardControl != 0) return;
            HotkeysExtra();
        }

        partial void HotkeysExtra();

        // ------------------------------------------------------------------ drawing

        public override void DrawWindow()
        {
            if (!_started) return;
            ApplyStyle();
            DrawFloatingControls();
            DrawFloatingStash();
            if (!isVisible)
            {
                // a running capture keeps its overlay even with the window closed
                bool shown = false;
                DrawCaptureInstead(ref shown);
                return;
            }
            if (DrawInstead()) return;
            HandleResize();
            windowRect = GUI.Window(windowID, windowRect, DrawContents, GUIContent.none, GUIStyle.none);
            IMGUIUtils.EatInputInRect(windowRect);
        }

        /// <summary>Capture progress or the minimized logo replace the window (later parts).</summary>
        private bool DrawInstead()
        {
            bool handled = false;
            DrawInsteadExtra(ref handled);
            return handled;
        }

        partial void DrawInsteadExtra(ref bool handled);

        private void ApplyStyle()
        {
            var o = C.Options;
            if (_appliedTokens != null && _appliedPreset == o.Preset && _appliedAccent == o.AccentHex && Mathf.Approximately(_appliedScale, o.UiScale)) return;
            _appliedPreset = o.Preset;
            _appliedAccent = o.AccentHex;
            _appliedScale = o.UiScale;
            Rgba accent;
            try { accent = Rgba.Hex(o.AccentHex); }
            catch (Exception) { accent = StylePresets.DefaultAccent; }
            _appliedTokens = StylePresets.Build((StylePreset)o.Preset, accent, o.UiScale);
            Kit.Apply(_appliedTokens);
            _gallery?.Invalidate();
        }

        private void DrawContents(int id)
        {
            Menus.CurrentWindow = windowID;
            var t = Kit.T;
            Rect all = new Rect(0, 0, windowRect.width, windowRect.height);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(new Rect(Kit.S(2), Kit.S(4), all.width, all.height), Kit.Shadow * new Color(1, 1, 1, 0.6f), t.RadiusWindow);
                Gfx.Rect(all, Kit.WindowBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusWindow);
                Gfx.Outline(all, Kit.Border, t.RadiusWindow, Mathf.Max(1f, t.BorderWidth));
            }
            if (FocusSearchPending && Event.current.type == EventType.Layout)
            {
                FocusSearchPending = false;
                GUI.FocusControl("ab_search");
            }
            Box rest = all.B();
            Box header = RectCut.CutTop(ref rest, t.HeaderH);
            DrawHeader(header.R());
            rest = RectCut.Inset(rest, t.Pad, 0);
            RectCut.CutBottom(ref rest, t.Pad);
            DrawBody(rest);
            DrawMessage(all);
            DrawWindowLevelExtra(all);
            Menus.DrawActive(all);
            Tooltip.DrawActive(all);
            DrawResizeGrips(all);
            GUI.DragWindow(new Rect(0, 0, windowRect.width, t.HeaderH));
        }

        partial void DrawWindowLevelExtra(Rect all);

        private void DrawHeader(Rect r)
        {
            var t = Kit.T;
            float h = t.HeaderH, icon = Kit.S(24), pad = t.Pad;
            Rect closeR = new Rect(r.xMax - pad - icon, r.center.y - icon * 0.5f, icon, icon);
            Rect moreR = new Rect(closeR.x - Kit.S(2) - icon, closeR.y, icon, icon);
            Rect minR = new Rect(moreR.x - Kit.S(2) - icon, closeR.y, icon, icon);
            Rect helpR = new Rect(minR.x - Kit.S(2) - icon, closeR.y, icon, icon);
            if (Widgets.IconButton(closeR, "x", "Close")) SetVisibleFromUi(false);
            if (Widgets.IconButton(helpR, "circle-help", "Handbook", MiddleView == Middle.Help)) ToggleHelp();
            if (Widgets.IconButton(minR, "minus", "Minimize to the floating logo")) Minimize();
            if (Widgets.IconButton(moreR, "ellipsis", "More", Menus.IsOpenFor("ab_main")))
                Menus.Toggle("ab_main", new Vector2(moreR.x, moreR.yMax + Kit.S(4)), MainMenu());
            float rightEdge = DrawHeaderChips(r, helpR.x - Kit.S(6));

            Icons.Draw(new Rect(r.x + pad, r.center.y - Kit.S(9), Kit.S(18), Kit.S(18)), "film", Kit.Accent);
            Gfx.Text(new Rect(r.x + pad + Kit.S(24), r.y, Kit.S(60), h), "Anims", Kit.Title, Kit.Text);

            float x = r.x + pad + Kit.S(90);
            string who = C.SelectedChars.Count == 0 ? "No character selected" :
                C.SelectedChars.Count == 1 ? StudioCharacterSelection.GetDisplayName(C.SelectedChars[0]) : C.SelectedChars.Count + " characters";
            Rect right = new Rect(rightEdge - icon, r.center.y - icon * 0.5f, icon, icon);
            Rect left = new Rect(right.x - Kit.S(2) - icon, right.y, icon, icon);
            Rect redo = new Rect(left.x - Kit.S(10) - icon, right.y, icon, icon);
            Rect undo = new Rect(redo.x - Kit.S(2) - icon, right.y, icon, icon);
            if (Widgets.IconButton(undo, "undo-2", "Undo (selected characters)", enabled: C.CanUndo)) C.Undo();
            if (Widgets.IconButton(redo, "redo-2", "Redo", enabled: C.CanRedo)) C.Redo();
            if (Widgets.IconButton(left, "panel-left", "Tree column", !C.Options.LeftCollapsed)) { C.Options.LeftCollapsed = !C.Options.LeftCollapsed; C.SaveOptions(); }
            if (Widgets.IconButton(right, "panel-right", "Inspector column", !C.Options.RightCollapsed)) { C.Options.RightCollapsed = !C.Options.RightCollapsed; C.SaveOptions(); }
            float whoW = Mathf.Max(0, undo.x - Kit.S(10) - x);
            if (whoW > Kit.S(60))
            {
                Rect wr = new Rect(x, r.y, whoW, h);
                bool none = C.SelectedChars.Count == 0;
                Icons.Draw(new Rect(wr.x, r.center.y - Kit.S(8), Kit.S(16), Kit.S(16)), "users", none ? Kit.TextDim : Kit.Accent);
                Gfx.Text(new Rect(wr.x + Kit.S(22), r.y, wr.width - Kit.S(22), h), Kit.Fit(who, Kit.Small, wr.width - Kit.S(22)), Kit.Small, none ? Kit.TextDim : Kit.Text);
                if (Kit.Hover(wr)) Tooltip.Set(wr, "A click on an animation applies it to the characters selected in Studio.\nCards apply their roles by gender and the priority list (Chars tab).");
            }
            if (Event.current.type == EventType.Repaint) Gfx.Line(new Rect(r.x, r.yMax - 1, r.width, 1), Kit.Border);
        }

        /// <summary>Update chip etc. (later part); returns the new right edge.</summary>
        private float DrawHeaderChips(Rect r, float rightEdge)
        {
            float edge = rightEdge;
            HeaderChipsExtra(r, ref edge);
            return edge;
        }

        partial void HeaderChipsExtra(Rect r, ref float rightEdge);

        internal List<MenuItem> MainMenu()
        {
            var o = C.Options;
            var items = new List<MenuItem>
            {
                new MenuItem(o.ShowTranslated ? "Show original names" : "Show translated names", "languages", () => C.SetShowTranslated(!o.ShowTranslated)),
                new MenuItem(o.HoverPreview ? "Turn hover preview off" : "Turn hover preview on", "eye", () => { o.HoverPreview = !o.HoverPreview; C.SaveOptions(); }),
                new MenuItem(C.Reloading ? "Reloading the catalog…" : "Reload catalog", "refresh-cw", () => C.ReloadCatalog(),
                    !C.Loading && !C.Reloading && !CaptureBusy),
                new MenuItem(C.Data.HideNonStudio ? "Show animations Studio does not list" : "Hide animations Studio does not list", "filter",
                    () => C.Edit(d => { d.HideNonStudio = !d.HideNonStudio; return true; })),
                MenuItem.Sep(),
                new MenuItem("Style: Graphite", o.Preset == 0 ? "check" : null, () => { o.Preset = 0; C.SaveOptions(); }),
                new MenuItem("Style: Glass", o.Preset == 1 ? "check" : null, () => { o.Preset = 1; C.SaveOptions(); }),
                new MenuItem("Style: Paper", o.Preset == 2 ? "check" : null, () => { o.Preset = 2; C.SaveOptions(); }),
                new MenuItem("Larger UI", "zoom-in", () => { o.UiScale = Mathf.Min(3f, o.UiScale + 0.1f); C.SaveOptions(); }),
                new MenuItem("Smaller UI", "zoom-out", () => { o.UiScale = Mathf.Max(0.5f, o.UiScale - 0.1f); C.SaveOptions(); }),
            };
            MainMenuOrganize(items);
            MainMenuExtra(items);
            return items;
        }

        partial void MainMenuExtra(List<MenuItem> items);

        private void DrawBody(Box body)
        {
            var o = C.Options;
            float split = Kit.S(8);
            float minGallery = Kit.S(240);
            float leftW = Mathf.Clamp(Kit.S(o.LeftW), Kit.S(160), body.W * 0.45f);
            float rightW = Mathf.Clamp(Kit.S(o.RightW), Kit.S(200), body.W * 0.5f);
            // organizing needs the room: its own two panes replace tree and inspector
            bool organizing = MiddleView == Middle.Organize;
            bool showLeft = !o.LeftCollapsed && !organizing, showRight = !o.RightCollapsed && !organizing;
            if (showRight && body.W - (showLeft ? leftW + split : 0) - rightW - split < minGallery) showRight = false;
            if (showLeft && body.W - leftW - split < minGallery) showLeft = false;

            Box rest = body;
            if (showLeft)
            {
                Box left = RectCut.CutLeft(ref rest, leftW);
                Box sp = RectCut.CutLeft(ref rest, split);
                _tree.Draw(left.R());
                Splitter(sp.R(), 1, leftW);
            }
            if (showRight)
            {
                Box right = RectCut.CutRight(ref rest, rightW);
                Box sp = RectCut.CutRight(ref rest, split);
                _inspector.Draw(right.R());
                Splitter(sp.R(), 2, rightW);
            }
            bool drawn = false;
            switch (MiddleView)
            {
                case Middle.Organize: DrawOrganize(rest.R(), ref drawn); break;
                case Middle.Review: DrawReview(rest.R(), ref drawn); break;
                case Middle.Help: DrawHelp(rest.R(), ref drawn); break;
                case Middle.Capture: DrawCaptureStart(rest.R(), ref drawn); break;
            }
            if (!drawn)
            {
                MiddleView = Middle.Gallery;
                _gallery.Draw(rest.R());
            }
        }

        partial void DrawOrganize(Rect r, ref bool drawn);
        partial void DrawReview(Rect r, ref bool drawn);
        partial void DrawHelp(Rect r, ref bool drawn);
        partial void DrawCaptureStart(Rect r, ref bool drawn);

        private void Splitter(Rect r, int which, float currentW)
        {
            int id = GUIUtility.GetControlID(which == 1 ? 0x6B1 : 0x6B2, FocusType.Passive);
            Event e = Event.current;
            bool hover = r.Contains(e.mousePosition) && !Menus.IsOpen;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (hover && e.button == 0)
                    {
                        GUIUtility.hotControl = id;
                        _splitStartX = e.mousePosition.x;
                        _splitStartW = currentW;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        float dx = e.mousePosition.x - _splitStartX;
                        float w = which == 1 ? _splitStartW + dx : _splitStartW - dx;
                        if (which == 1) C.Options.LeftW = Mathf.Clamp(w / Kit.T.Scale, 160, 800);
                        else C.Options.RightW = Mathf.Clamp(w / Kit.T.Scale, 200, 900);
                        _gallery.Invalidate();
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        C.SaveOptions();
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    if (hover || GUIUtility.hotControl == id)
                        Gfx.Rect(new Rect(r.center.x - Kit.S(1.5f), r.y + Kit.S(4), Kit.S(3), r.height - Kit.S(8)), Kit.Accent * new Color(1, 1, 1, 0.6f), Kit.S(1.5f));
                    break;
            }
        }

        private void DrawMessage(Rect all)
        {
            float age = Time.realtimeSinceStartup - C.LastMessageAt;
            if (age > 4f || string.IsNullOrEmpty(C.LastMessage) || Event.current.type != EventType.Repaint) return;
            float a = age > 3.5f ? (4f - age) * 2f : 1f;
            GUIStyle st = Kit.Small;
            float w = Mathf.Min(all.width - Kit.S(40), Kit.TextWidth(C.LastMessage, st) + Kit.S(24));
            Rect r = new Rect(all.center.x - w * 0.5f, all.yMax - Kit.S(40), w, Kit.S(26));
            Gfx.Rect(r, new Color(0.05f, 0.055f, 0.07f, 0.94f * a), Kit.S(13));
            Gfx.Text(new Rect(r.x + Kit.S(12), r.y, r.width - Kit.S(24), r.height), Kit.Fit(C.LastMessage, st, r.width - Kit.S(24)), st, new Color(1, 1, 1, a));
        }

        // ------------------------------------------------------------------ window resize (all edges, screen space)

        private void HandleResize()
        {
            Event e = Event.current;
            float b = Kit.S(6);
            Rect wr = windowRect;
            Vector2 m = e.mousePosition;
            int edges = 0;
            if (Mathf.Abs(m.x - wr.x) <= b && m.y >= wr.y - b && m.y <= wr.yMax + b) edges |= 1;
            if (Mathf.Abs(m.x - wr.xMax) <= b && m.y >= wr.y - b && m.y <= wr.yMax + b) edges |= 2;
            if (Mathf.Abs(m.y - wr.y) <= b && m.x >= wr.x - b && m.x <= wr.xMax + b) edges |= 4;
            if (Mathf.Abs(m.y - wr.yMax) <= b && m.x >= wr.x - b && m.x <= wr.xMax + b) edges |= 8;
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && edges != 0 && !Menus.IsOpen && GUIUtility.hotControl == 0)
                    {
                        _resizeEdges = edges;
                        _resizeStartMouse = m;
                        _resizeStartRect = wr;
                        GUIUtility.hotControl = _resizeId;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == _resizeId && _resizeEdges != 0)
                    {
                        Vector2 d = m - _resizeStartMouse;
                        Rect s = _resizeStartRect;
                        float minW = Kit.S(360), minH = Kit.S(300);
                        float xMin = s.x, xMax = s.xMax, yMin = s.y, yMax = s.yMax;
                        if ((_resizeEdges & 1) != 0) xMin = Mathf.Min(s.x + d.x, xMax - minW);
                        if ((_resizeEdges & 2) != 0) xMax = Mathf.Max(s.xMax + d.x, xMin + minW);
                        if ((_resizeEdges & 4) != 0) yMin = Mathf.Min(s.y + d.y, yMax - minH);
                        if ((_resizeEdges & 8) != 0) yMax = Mathf.Max(s.yMax + d.y, yMin + minH);
                        windowRect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
                        _gallery.Invalidate();
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == _resizeId)
                    {
                        GUIUtility.hotControl = 0;
                        _resizeEdges = 0;
                        ClampToScreen();
                        SaveRect();
                        e.Use();
                    }
                    break;
            }
        }

        private void DrawResizeGrips(Rect all)
        {
            if (Event.current.type != EventType.Repaint) return;
            float s = Kit.S(10);
            Color c = Kit.TextDim * new Color(1, 1, 1, 0.5f);
            Gfx.Line(new Rect(all.xMax - s, all.yMax - Kit.S(4), s - Kit.S(4), Mathf.Max(1, Kit.S(1))), c);
            Gfx.Line(new Rect(all.xMax - Kit.S(4), all.yMax - s, Mathf.Max(1, Kit.S(1)), s - Kit.S(4)), c);
        }

        private void ClampToScreen()
        {
            float w = Mathf.Min(Mathf.Max(windowRect.width, 360f), Screen.width);
            float h = Mathf.Min(Mathf.Max(windowRect.height, 300f), Screen.height);
            windowRect = new Rect(Mathf.Clamp(windowRect.x, 0, Screen.width - w), Mathf.Clamp(windowRect.y, 0, Screen.height - h), w, h);
        }

        internal void SaveRect()
        {
            if (C == null) return;
            C.Options.X = windowRect.x;
            C.Options.Y = windowRect.y;
            C.Options.W = windowRect.width;
            C.Options.H = windowRect.height;
            C.SaveOptions();
        }

        protected override void DrawWindowContent(int windowID)
        {
            // unused: DrawWindow is overridden
        }

        /// <summary>Close/open from inside the window (keeps the toolbar button in sync).</summary>
        internal void SetVisibleFromUi(bool visible) => AnimBrowserApi.SetVisible(visible);

        internal void ToggleHelp()
        {
            if (MiddleView == Middle.Help) CloseHelp();
            else OpenHelp();
        }

        /// <summary>Minimize (the floating logo comes with a later part; until then: hide).</summary>
        internal void Minimize()
        {
            bool done = false;
            MinimizeExtra(ref done);
            if (!done) SetVisibleFromUi(false);
        }

        partial void MinimizeExtra(ref bool done);

        internal GalleryView Gallery => _gallery;
        internal Inspector InspectorView => _inspector;
        internal TreeColumn TreeView => _tree;
    }
}
