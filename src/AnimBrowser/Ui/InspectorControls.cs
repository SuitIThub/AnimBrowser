using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Controls tab: the shared <see cref="ControlsPanel"/>, plus "float" to move it into its own window.</summary>
    internal sealed partial class Inspector
    {
        partial void DrawControlsTab(Rect body, ref bool drawn)
        {
            drawn = true;
            float rowH = Kit.T.RowH;
            if (C.Options.ControlsFloating)
            {
                Widgets.Empty(new Rect(body.x, body.y, body.width, Kit.S(120)), "maximize-2", "The controls are in their own window.");
                if (Widgets.Button(new Rect(body.x, body.y + Kit.S(126), body.width, rowH), "Dock them here again", "panel-right"))
                    _w.SetControlsFloating(false);
                return;
            }
            Rect top = new Rect(body.x, body.y, body.width, rowH);
            if (Widgets.Button(top, "Own window", "maximize-2", ButtonKind.Ghost, tooltip: "Show the controls in a small window of their own (stays open when the browser is closed)"))
            {
                _w.SetControlsFloating(true);
                return;
            }
            Rect rest = new Rect(body.x, top.yMax + Kit.S(6), body.width, body.height - rowH - Kit.S(6));
            Scrolled(rest, "ab_insp_controls", (w, y) => _w.Controls.Draw(w, y));
        }
    }
}
