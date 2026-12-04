using KKAPI.Utilities;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>The controls in a window of their own (spec §7.3, v1's "undocked controls"): it stays when the browser is
    /// closed or minimized; the BepInEx hotkey "Toggle undocked controls" opens and closes it.</summary>
    public sealed partial class AnimBrowserWindow
    {
        internal ControlsPanel Controls = null!;
        private Rect _controlsRect;
        private float _controlsContentH = 400f;
        private readonly int _controlsResizeId = "ab_controls_resize".GetHashCode();
        private Vector2 _controlsResizeStart;
        private Rect _controlsResizeRect;

        partial void InitControls()
        {
            Controls = new ControlsPanel(this);
            var o = C.Options;
            _controlsRect = new Rect(o.ControlsX, o.ControlsY, o.ControlsW, o.ControlsH);
        }

        internal void SetControlsFloating(bool on)
        {
            C.Options.ControlsFloating = on;
            C.SaveOptions();
        }

        partial void ControlsHotkey()
        {
            var hk = AnimBrowserConfig.HotkeyToggleUndockedControls;
            if (hk != null && hk.Value.IsDown()) SetControlsFloating(!C.Options.ControlsFloating);
        }

        partial void DrawFloatingControls()
        {
            if (!C.Options.ControlsFloating) return;
            _controlsRect.width = Mathf.Clamp(_controlsRect.width, Kit.S(220), Screen.width);
            _controlsRect.height = Mathf.Clamp(_controlsRect.height, Kit.S(200), Screen.height);
            _controlsRect.x = Mathf.Clamp(_controlsRect.x, 0, Screen.width - _controlsRect.width);
            _controlsRect.y = Mathf.Clamp(_controlsRect.y, 0, Screen.height - _controlsRect.height);
            _controlsRect = GUI.Window(SandboxImguiWindowIds.AnimBrowser.ControlsUndocked, _controlsRect, DrawControlsWindow, GUIContent.none, GUIStyle.none);
            IMGUIUtils.EatInputInRect(_controlsRect);
        }

        private void DrawControlsWindow(int id)
        {
            Menus.CurrentWindow = id;
            var t = Kit.T;
            Rect all = new Rect(0, 0, _controlsRect.width, _controlsRect.height);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(all, Kit.WindowBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusWindow);
                Gfx.Outline(all, Kit.Border, t.RadiusWindow, Mathf.Max(1f, t.BorderWidth));
            }
            float h = t.HeaderH, icon = Kit.S(22);
            Icons.Draw(new Rect(t.Pad, h * 0.5f - Kit.S(8), Kit.S(16), Kit.S(16)), "sliders-horizontal", Kit.Accent);
            Gfx.Text(new Rect(t.Pad + Kit.S(22), 0, all.width - 3 * icon - Kit.S(40), h), "Anim controls", Kit.Title, Kit.Text);
            Rect close = new Rect(all.width - t.Pad - icon, h * 0.5f - icon * 0.5f, icon, icon);
            Rect dock = new Rect(close.x - icon - Kit.S(2), close.y, icon, icon);
            if (Widgets.IconButton(close, "x", "Close")) SetControlsFloating(false);
            if (Widgets.IconButton(dock, "panel-right", "Back into the browser's Controls tab"))
            {
                SetControlsFloating(false);
                C.Options.InspectorTab = Model.InspectorTabs.Controls;
                SetVisibleFromUi(true);
            }
            Rect body = new Rect(t.Pad, h, all.width - 2 * t.Pad, all.height - h - t.Pad);
            float scroll = VirtualScroll.Begin(body, "ab_float_controls", _controlsContentH);
            try
            {
                float w = VirtualScroll.ContentWidth(body, _controlsContentH);
                _controlsContentH = Controls.Draw(w, -scroll) + scroll + Kit.S(8);
            }
            finally
            {
                VirtualScroll.End();
            }
            ControlsResize(all);
            Tooltip.DrawActive(all);
            GUI.DragWindow(new Rect(0, 0, all.width, h));
        }

        private void ControlsResize(Rect all)
        {
            Rect grip = new Rect(all.xMax - Kit.S(14), all.yMax - Kit.S(14), Kit.S(14), Kit.S(14));
            Event e = Event.current;
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && grip.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = _controlsResizeId;
                        _controlsResizeStart = GUIUtility.GUIToScreenPoint(e.mousePosition);
                        _controlsResizeRect = _controlsRect;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == _controlsResizeId)
                    {
                        Vector2 d = GUIUtility.GUIToScreenPoint(e.mousePosition) - _controlsResizeStart;
                        _controlsRect.width = Mathf.Max(Kit.S(220), _controlsResizeRect.width + d.x);
                        _controlsRect.height = Mathf.Max(Kit.S(200), _controlsResizeRect.height + d.y);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == _controlsResizeId)
                    {
                        GUIUtility.hotControl = 0;
                        SaveControlsRect();
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    Gfx.Line(new Rect(grip.xMax - Kit.S(10), grip.yMax - Kit.S(4), Kit.S(6), Mathf.Max(1, Kit.S(1))), Kit.TextDim);
                    Gfx.Line(new Rect(grip.xMax - Kit.S(4), grip.yMax - Kit.S(10), Mathf.Max(1, Kit.S(1)), Kit.S(6)), Kit.TextDim);
                    break;
            }
            if (e.type == EventType.MouseUp && GUIUtility.hotControl == 0) SaveControlsRect();
        }

        private void SaveControlsRect()
        {
            var o = C.Options;
            if (Mathf.Approximately(o.ControlsX, _controlsRect.x) && Mathf.Approximately(o.ControlsY, _controlsRect.y)
                && Mathf.Approximately(o.ControlsW, _controlsRect.width) && Mathf.Approximately(o.ControlsH, _controlsRect.height)) return;
            o.ControlsX = _controlsRect.x;
            o.ControlsY = _controlsRect.y;
            o.ControlsW = _controlsRect.width;
            o.ControlsH = _controlsRect.height;
            C.SaveOptions();
        }
    }
}
