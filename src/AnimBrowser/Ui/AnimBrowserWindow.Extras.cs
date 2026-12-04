using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>The window's extension hooks fan out here to one hook per feature (a partial method can have only one
    /// body): capture (Smart Capture, manual capture) and minimize (logo, radial menu).</summary>
    public sealed partial class AnimBrowserWindow
    {
        partial void DrawInsteadExtra(ref bool handled)
        {
            DrawCaptureInstead(ref handled);
            if (!handled) DrawMinimizedInstead(ref handled);
        }

        partial void DrawCaptureInstead(ref bool handled);
        partial void DrawMinimizedInstead(ref bool handled);

        partial void MainMenuExtra(List<MenuItem> items)
        {
            MainMenuCapture(items);
            MainMenuMinimize(items);
        }

        partial void MainMenuCapture(List<MenuItem> items);
        partial void MainMenuMinimize(List<MenuItem> items);

        partial void TileMenuExtra(Entry e, List<MenuItem> items) => TileMenuCapture(e, items);

        partial void TileMenuCapture(Entry e, List<MenuItem> items);

        partial void DrawWhileHiddenExtra(ref bool draw)
        {
            DrawWhileHiddenCapture(ref draw);
            DrawWhileHiddenMinimize(ref draw);
        }

        partial void DrawWhileHiddenCapture(ref bool draw);
        partial void DrawWhileHiddenMinimize(ref bool draw);

        partial void UpdateExtras() => UpdateHotkeys();

        partial void UpdateHotkeys();

        partial void HotkeysExtra() => HotkeysMinimize();

        partial void HotkeysMinimize();
    }
}
