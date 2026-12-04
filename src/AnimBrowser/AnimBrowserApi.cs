using HS2SandboxPlugin.AnimBrowserNext.Ui;

namespace HS2SandboxPlugin.AnimBrowserNext
{
    /// <summary>Visibility control for the Anim Browser window (plugin entry, hotkeys). Routed through
    /// <see cref="SandboxGUI"/> so the toolbar toggle stays in sync.</summary>
    public static class AnimBrowserApi
    {
        internal static AnimBrowserWindow? Window;
        internal static SandboxGUI? Gui;

        public static bool IsAvailable => Window != null && Gui != null;

        public static bool IsVisible => Gui != null && Gui.IsAnimBrowserVisible;

        public static void SetVisible(bool visible) => Gui?.SetAnimBrowserVisible(visible);

        public static void ToggleVisible() => SetVisible(!IsVisible);
    }
}
