using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Anim Browser window: header, tree column · gallery · inspector (spec §5).</summary>
    public sealed partial class AnimBrowserWindow : SubWindow
    {
        protected override void Start()
        {
            base.Start();
            windowID = SandboxImguiWindowIds.AnimBrowser.Main;
            windowTitle = "Anims";
            windowRect = new Rect(160, 90, 1100, 760);
            AnimBrowserApi.Window = this;
        }

        protected override void DrawWindowContent(int id)
        {
            GUI.DragWindow();
        }

        internal void SetVisibleFromUi(bool visible) => AnimBrowserApi.SetVisible(visible);
    }
}
