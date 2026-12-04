using System;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Modal dialogs inside the window, as in the Pose Browser: prompt, confirm and the larger views (settings,
    /// tag categories, Smart Capture start). One modal at a time; while open, everything else ignores the pointer.</summary>
    internal sealed partial class Dialogs
    {
        private readonly AnimBrowserWindow _w;

        private enum Kind
        {
            None,
            Prompt,
            Confirm,
            Custom
        }

        private Kind _kind;
        private string _title = "", _label = "", _text = "", _confirmText = "";
        private Action<string>? _onPrompt;
        private Action? _onConfirm;
        private bool _focusPending;
        private Func<Rect, float>? _custom;
        private Action? _onCustomClosed;
        private float _customW, _customH;

        public Dialogs(AnimBrowserWindow w) => _w = w;

        private AnimController C => _w.C;

        public bool Open => _kind != Kind.None;

        public void Prompt(string title, string initial, string label, Action<string> onOk)
        {
            CloseCustom();
            _kind = Kind.Prompt;
            _title = title;
            _label = label;
            _text = initial ?? "";
            _onPrompt = onOk;
            _focusPending = true;
            Menus.Close();
        }

        public void Confirm(string title, string text, string confirmLabel, Action onOk)
        {
            CloseCustom();
            _kind = Kind.Confirm;
            _title = title;
            _label = text;
            _confirmText = confirmLabel;
            _onConfirm = onOk;
            Menus.Close();
        }

        /// <summary>Custom modal body: <paramref name="draw"/> gets the inner rect and returns a negative value to close.
        /// <paramref name="onClosed"/> runs however the dialog ends.</summary>
        private void OpenCustom(string title, float w, float h, Func<Rect, float> draw, Action? onClosed = null)
        {
            CloseCustom();
            _kind = Kind.Custom;
            _title = title;
            _custom = draw;
            _onCustomClosed = onClosed;
            _customW = w;
            _customH = h;
            Menus.Close();
        }

        private void CloseCustom()
        {
            var cb = _onCustomClosed;
            _onCustomClosed = null;
            _custom = null;
            cb?.Invoke();
        }

        public void Close()
        {
            CloseCustom();
            _kind = Kind.None;
            _onPrompt = null;
            _onConfirm = null;
            Menus.ModalOpen = false;
            GUI.FocusControl(null);
        }

        public void DrawWindowLevel(Rect all)
        {
            Menus.ModalOpen = _kind != Kind.None;
            if (_kind == Kind.None) return;
            Event e = Event.current;
            Menus.ModalDrawing = true;
            try
            {
                if (e.type == EventType.Repaint) Gfx.Rect(all, new Color(0, 0, 0, 0.45f), Kit.T.RadiusWindow);
                float w, h;
                switch (_kind)
                {
                    case Kind.Prompt: w = Mathf.Min(Kit.S(340), all.width - Kit.S(24)); h = Kit.S(132); break;
                    case Kind.Confirm: w = Mathf.Min(Kit.S(360), all.width - Kit.S(24)); h = Kit.S(128); break;
                    default: w = Mathf.Min(Kit.S(_customW), all.width - Kit.S(24)); h = Mathf.Min(Kit.S(_customH), all.height - Kit.S(24)); break;
                }
                Rect card = new Rect(all.center.x - w * 0.5f, all.center.y - h * 0.5f, w, h);
                Gfx.Rect(new Rect(card.x + Kit.S(2), card.y + Kit.S(4), w, h), Kit.Shadow, Kit.T.RadiusPanel);
                Gfx.Rect(card, Kit.T.PanelAlpha < 1f ? new Color(Kit.WindowBg.r, Kit.WindowBg.g, Kit.WindowBg.b, 0.98f) : Kit.PanelBg, Kit.T.RadiusPanel);
                Gfx.Outline(card, Kit.Border, Kit.T.RadiusPanel, Mathf.Max(1f, Kit.S(1)));
                Rect inner = new Rect(card.x + Kit.S(14), card.y + Kit.S(12), card.width - Kit.S(28), card.height - Kit.S(24));
                Gfx.Text(new Rect(inner.x, inner.y, inner.width, Kit.S(20)), _title, Kit.Title, Kit.Text);
                Rect body = new Rect(inner.x, inner.y + Kit.S(28), inner.width, inner.height - Kit.S(28));
                switch (_kind)
                {
                    case Kind.Prompt: DrawPrompt(body); break;
                    case Kind.Confirm: DrawConfirm(body); break;
                    case Kind.Custom:
                        if (_custom != null && _custom(body) < 0) Close();
                        break;
                }
                if (_kind != Kind.None && (e.type == EventType.MouseDown || e.type == EventType.ScrollWheel) && !Menus.IsOpen) e.Use();
            }
            finally
            {
                Menus.ModalDrawing = false;
            }
        }

        private void DrawPrompt(Rect body)
        {
            float rowH = Kit.T.RowH;
            Event e = Event.current;
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "ab_prompt";
            bool esc = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            _text = Widgets.TextField(new Rect(body.x, body.y, body.width, rowH), "ab_prompt", _text, _label);
            if (_focusPending && e.type == EventType.Repaint)
            {
                GUI.FocusControl("ab_prompt");
                _focusPending = false;
            }
            float bw = Kit.S(96);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            Rect cancel = new Rect(ok.x - bw - Kit.S(6), ok.y, bw, rowH);
            bool doOk = Widgets.Button(ok, "OK", null, ButtonKind.Primary, enabled: _text.Trim().Length > 0) || (enter && _text.Trim().Length > 0);
            if (Widgets.Button(cancel, "Cancel") || esc)
            {
                if (esc) e.Use();
                Close();
                return;
            }
            if (doOk)
            {
                if (enter) e.Use();
                var cb = _onPrompt;
                string v = _text.Trim();
                Close();
                cb?.Invoke(v);
            }
        }

        private void DrawConfirm(Rect body)
        {
            float rowH = Kit.T.RowH;
            Gfx.Text(new Rect(body.x, body.y, body.width, body.height - rowH - Kit.S(6)), _label, Kit.Style(Kit.T.FontSize, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            float bw = Kit.S(110);
            Rect ok = new Rect(body.xMax - bw, body.yMax - rowH, bw, rowH);
            Rect cancel = new Rect(ok.x - Kit.S(96) - Kit.S(6), ok.y, Kit.S(96), rowH);
            if (Widgets.Button(cancel, "Cancel"))
            {
                Close();
                return;
            }
            if (Widgets.Button(ok, _confirmText, null, ButtonKind.Danger))
            {
                var cb = _onConfirm;
                Close();
                cb?.Invoke();
            }
        }

        // ---------------------------------------------------------------- helpers for the larger dialogs

        private float _viewH = 200f;

        private void ScrollBody(Rect body, string id, Func<float, float, float> draw)
        {
            float scroll = VirtualScroll.Begin(body, id, _viewH);
            float w = VirtualScroll.ContentWidth(body, _viewH);
            float y;
            try { y = draw(w, -scroll); }
            finally { VirtualScroll.End(); }
            _viewH = y + scroll + Kit.S(6);
        }

        /// <summary>"?" left of the Close button: closes the dialog and opens the handbook page.</summary>
        private bool HelpButton(Rect body, string topic)
        {
            float h = Kit.T.RowH;
            if (!Widgets.IconButton(new Rect(body.xMax - Kit.S(96) - h - Kit.S(6), body.yMax - h, h, h), "circle-help", "Open the handbook page")) return false;
            Close();
            _w.OpenHelp(topic);
            return true;
        }

        private bool CloseButton(Rect body) =>
            Widgets.Button(new Rect(body.xMax - Kit.S(96), body.yMax - Kit.T.RowH, Kit.S(96), Kit.T.RowH), "Close");

        private static GUIStyle Wrap(bool small = true) => Kit.Style(small ? Kit.T.FontSizeSmall : Kit.T.FontSize, false, TextAnchor.UpperLeft, wrap: true);
    }
}
