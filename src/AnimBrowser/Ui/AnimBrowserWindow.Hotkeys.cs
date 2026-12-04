using BepInEx.Configuration;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>The quick-action hotkeys (spec §7.7, Configuration Manager, none set by default). They work with the
    /// window open, minimized or closed, never while a text field has the keyboard or a capture runs.</summary>
    public sealed partial class AnimBrowserWindow
    {
        private static bool Down(ConfigEntry<KeyboardShortcut>? k) => k != null && k.Value.MainKey != KeyCode.None && k.Value.IsDown();

        partial void UpdateHotkeys()
        {
            if (GUIUtility.keyboardControl != 0 || CaptureBusy) return;
            if (Down(AnimBrowserConfig.HotkeyToggleWindow))
            {
                if (Minimized) SetMinimized(false);
                else SetVisibleFromUi(!isVisible);
                return;
            }
            if (Down(AnimBrowserConfig.HotkeyMinimize))
            {
                if (!isVisible) SetVisibleFromUi(true);
                SetMinimized(!Minimized);
                return;
            }
            if (Down(AnimBrowserConfig.HotkeyFocusSearch))
            {
                if (!isVisible) SetVisibleFromUi(true);
                SetMinimized(false);
                MiddleView = Middle.Gallery;
                _tree.FocusSearch();
                return;
            }
            if (C.Loading) return;
            if (Down(AnimBrowserConfig.HotkeyApplyNext)) _gallery.Step(1);
            else if (Down(AnimBrowserConfig.HotkeyApplyPrev)) _gallery.Step(-1);
            else if (Down(AnimBrowserConfig.HotkeyBrowseNext)) _gallery.Step(1, apply: false);
            else if (Down(AnimBrowserConfig.HotkeyBrowsePrev)) _gallery.Step(-1, apply: false);
            else if (Down(AnimBrowserConfig.HotkeyRandom)) _gallery.StepRandom();
            else if (Down(AnimBrowserConfig.HotkeyFavorite)) ToggleFavoriteCurrent();
            else if (Down(AnimBrowserConfig.HotkeyPause)) Controls.TogglePauseAll();
            else if (Down(AnimBrowserConfig.HotkeyRestart)) RestartSelected();
            else if (Down(AnimBrowserConfig.HotkeyCaptureCurrent)) CaptureCurrent();
            else if (Down(AnimBrowserConfig.HotkeyOpenCapture))
            {
                if (!isVisible) SetVisibleFromUi(true);
                SetMinimized(false);
                OpenSmartCapture();
            }
        }
    }
}
