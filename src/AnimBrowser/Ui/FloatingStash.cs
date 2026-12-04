using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Model.History;
using KKAPI.Utilities;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>The stash (spec §7.4): kept states, applied to the selected characters with a click. It lives on top of the
    /// History tab or in a small window of its own that stays when the browser is closed.</summary>
    public sealed partial class AnimBrowserWindow
    {
        private Rect _stashRect;
        private float _stashContentH = 300f;
        private readonly int _stashResizeId = "ab_stash_resize".GetHashCode();
        private Vector2 _stashResizeStart;
        private Rect _stashResizeRect;

        partial void InitStash()
        {
            var o = C.Options;
            _stashRect = new Rect(o.StashX, o.StashY, o.StashW, o.StashH);
        }

        internal void SetStashFloating(bool on)
        {
            C.Options.StashFloating = on;
            C.SaveOptions();
        }

        /// <summary>Stash list from <paramref name="y"/> on; returns the end y.</summary>
        internal float DrawStash(float w, float y, bool floating)
        {
            float rowH = Kit.T.RowH;
            bool one = C.SelectedChars.Count == 1;
            float bw = w - (floating ? 0 : rowH + Kit.S(4));
            if (Widgets.Button(new Rect(0, y, bw, rowH), "Stash selected character", "clipboard", ButtonKind.Primary, one,
                    one ? "Keep this character's animation, speed, time and FK/IK" : "Select exactly one character"))
                C.StashCharacter(C.SelectedChars[0]);
            if (!floating && Widgets.IconButton(new Rect(w - rowH, y, rowH, rowH), "maximize-2", "Stash in its own window")) SetStashFloating(true);
            y += rowH + Kit.S(4);
            bool remove = Widgets.Toggle(new Rect(0, y, w, rowH), "Remove an entry after applying it", C.Options.StashRemoveAfterApply,
                tooltip: "Pinned entries always stay.");
            if (remove != C.Options.StashRemoveAfterApply)
            {
                C.Options.StashRemoveAfterApply = remove;
                C.SaveOptions();
            }
            y += rowH + Kit.S(4);
            var entries = C.Stash.Entries;
            if (entries.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "The stash is empty.", dim: true, small: true);
                return y + Kit.S(22);
            }
            float lineH = Kit.S(26);
            StashEntry? act = null, del = null, pin = null;
            foreach (var e in entries.OrderByDescending(x => x.Pinned).ToList())
            {
                Rect row = new Rect(0, y, w, lineH);
                bool hover = Kit.Hover(row);
                Rect delR = new Rect(w - lineH, y, lineH, lineH);
                Rect pinR = new Rect(delR.x - lineH, y, lineH, lineH);
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(row, hover ? Kit.CardHover : Kit.CardBg, Kit.T.RadiusChip);
                    float tw = pinR.x - Kit.S(10);
                    Gfx.Text(new Rect(Kit.S(8), y, tw, lineH), Kit.Fit(e.Name, Kit.Small, tw), Kit.Small, Kit.Text);
                }
                if (Widgets.IconButton(pinR, "pin", e.Pinned ? "Unpin" : "Pin (pinned entries are never removed automatically)", e.Pinned)) pin = e;
                else if (Widgets.IconButton(delR, "x", "Remove")) del = e;
                else if (Widgets.Clicked(row)) act = e;
                if (hover) Tooltip.Set(row, e.Name + "\nClick: put it on the selected characters");
                y += lineH + Kit.S(3);
            }
            if (pin != null) C.TogglePin(pin);
            if (del != null) C.RemoveStash(del);
            if (act != null) C.ApplyStash(act);
            return y;
        }

        partial void StashHotkey()
        {
            var hk = AnimBrowserConfig.HotkeyToggleStash;
            if (hk != null && hk.Value.IsDown()) SetStashFloating(!C.Options.StashFloating);
        }

        partial void DrawFloatingStash()
        {
            if (!C.Options.StashFloating) return;
            _stashRect.width = Mathf.Clamp(_stashRect.width, Kit.S(200), Screen.width);
            _stashRect.height = Mathf.Clamp(_stashRect.height, Kit.S(180), Screen.height);
            _stashRect.x = Mathf.Clamp(_stashRect.x, 0, Screen.width - _stashRect.width);
            _stashRect.y = Mathf.Clamp(_stashRect.y, 0, Screen.height - _stashRect.height);
            _stashRect = GUI.Window(SandboxImguiWindowIds.AnimBrowser.StashUndocked, _stashRect, DrawStashWindow, GUIContent.none, GUIStyle.none);
            IMGUIUtils.EatInputInRect(_stashRect);
        }

        private void DrawStashWindow(int id)
        {
            Menus.CurrentWindow = id;
            var t = Kit.T;
            Rect all = new Rect(0, 0, _stashRect.width, _stashRect.height);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(all, Kit.WindowBg * new Color(1, 1, 1, t.PanelAlpha), t.RadiusWindow);
                Gfx.Outline(all, Kit.Border, t.RadiusWindow, Mathf.Max(1f, t.BorderWidth));
            }
            float h = t.HeaderH, icon = Kit.S(22);
            Icons.Draw(new Rect(t.Pad, h * 0.5f - Kit.S(8), Kit.S(16), Kit.S(16)), "clipboard", Kit.Accent);
            Gfx.Text(new Rect(t.Pad + Kit.S(22), 0, all.width - 2 * icon - Kit.S(40), h), "Anim stash", Kit.Title, Kit.Text);
            Rect close = new Rect(all.width - t.Pad - icon, h * 0.5f - icon * 0.5f, icon, icon);
            Rect dock = new Rect(close.x - icon - Kit.S(2), close.y, icon, icon);
            if (Widgets.IconButton(close, "x", "Close (back into the History tab)")) SetStashFloating(false);
            if (Widgets.IconButton(dock, "panel-right", "Back into the History tab"))
            {
                SetStashFloating(false);
                C.Options.InspectorTab = Model.InspectorTabs.History;
                SetVisibleFromUi(true);
            }
            Rect body = new Rect(t.Pad, h, all.width - 2 * t.Pad, all.height - h - t.Pad);
            float scroll = VirtualScroll.Begin(body, "ab_float_stash", _stashContentH);
            try
            {
                float w = VirtualScroll.ContentWidth(body, _stashContentH);
                _stashContentH = DrawStash(w, -scroll, true) + scroll + Kit.S(8);
            }
            finally
            {
                VirtualScroll.End();
            }
            StashResize(all);
            Tooltip.DrawActive(all);
            GUI.DragWindow(new Rect(0, 0, all.width, h));
        }

        private void StashResize(Rect all)
        {
            Rect grip = new Rect(all.xMax - Kit.S(14), all.yMax - Kit.S(14), Kit.S(14), Kit.S(14));
            Event e = Event.current;
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && grip.Contains(e.mousePosition))
                    {
                        GUIUtility.hotControl = _stashResizeId;
                        _stashResizeStart = GUIUtility.GUIToScreenPoint(e.mousePosition);
                        _stashResizeRect = _stashRect;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == _stashResizeId)
                    {
                        Vector2 d = GUIUtility.GUIToScreenPoint(e.mousePosition) - _stashResizeStart;
                        _stashRect.width = Mathf.Max(Kit.S(200), _stashResizeRect.width + d.x);
                        _stashRect.height = Mathf.Max(Kit.S(180), _stashResizeRect.height + d.y);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == _stashResizeId)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    SaveStashRect();
                    break;
                case EventType.Repaint:
                    Gfx.Line(new Rect(grip.xMax - Kit.S(10), grip.yMax - Kit.S(4), Kit.S(6), Mathf.Max(1, Kit.S(1))), Kit.TextDim);
                    Gfx.Line(new Rect(grip.xMax - Kit.S(4), grip.yMax - Kit.S(10), Mathf.Max(1, Kit.S(1)), Kit.S(6)), Kit.TextDim);
                    break;
            }
        }

        private void SaveStashRect()
        {
            var o = C.Options;
            if (Mathf.Approximately(o.StashX, _stashRect.x) && Mathf.Approximately(o.StashY, _stashRect.y)
                && Mathf.Approximately(o.StashW, _stashRect.width) && Mathf.Approximately(o.StashH, _stashRect.height)) return;
            o.StashX = _stashRect.x;
            o.StashY = _stashRect.y;
            o.StashW = _stashRect.width;
            o.StashH = _stashRect.height;
            C.SaveOptions();
        }
    }
}
