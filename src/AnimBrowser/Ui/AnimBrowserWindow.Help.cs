using HS2SandboxPlugin.AnimBrowserNext.Integration;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Handbook in the middle column, the update check and its header chip.</summary>
    public sealed partial class AnimBrowserWindow
    {
        private HandbookView? _help;

        partial void InitExtras()
        {
            UpdateCheck.Start(this);
            RegisterDevCommands();
        }

        /// <summary>Opens the handbook at a page (<see cref="Model.Help.HelpTopics"/>; null = where it was).</summary>
        internal void OpenHelp(string? pageId = null)
        {
            if (Minimized) SetMinimized(false);
            _help ??= new HandbookView(this);
            _help.Open(pageId);
            MiddleView = Middle.Help;
        }

        internal void CloseHelp()
        {
            if (MiddleView == Middle.Help) MiddleView = Middle.Gallery;
            _help?.Release();
        }

        partial void DrawHelp(Rect r, ref bool drawn)
        {
            if (_help == null) return;
            _help.Draw(r);
            drawn = MiddleView == Middle.Help;
        }

        partial void HeaderChipsExtra(Rect r, ref float rightEdge)
        {
            string? v = UpdateCheck.AvailableVersion;
            if (v == null) return;
            string label = "Update " + v;
            float w = Kit.TextWidth(label, Kit.Small) + Kit.S(34);
            Rect chip = new Rect(rightEdge - w - Kit.S(6), r.center.y - Kit.S(11), w, Kit.S(22));
            if (Widgets.Button(chip, label, "download", ButtonKind.Primary, true,
                    "Anim Browser " + v + " is out (installed: " + AnimBrowserVersionInfo.Version + "). Click to open the release page."))
                Application.OpenURL(UpdateCheck.ReleasePage);
            rightEdge = chip.x;
        }
    }
}
