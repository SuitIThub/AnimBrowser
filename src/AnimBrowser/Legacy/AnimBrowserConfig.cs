using BepInEx.Configuration;
using UnityEngine;

namespace HS2SandboxPlugin
{
    internal static class AnimBrowserConfig
    {
        public const int OptionsJsonVersion = 5;

        /// <summary>World-space radius for merging characters into one controls box (same animation group).</summary>
        public const float ControlsProximityRadius = 3.5f;

        /// <summary>Speed values at or below this break Studio character playback.</summary>
        public const float MinPlaybackSpeed = 0.01f;

        public static ConfigEntry<bool>? AutoTranslate;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleUndockedControls;
        public static ConfigEntry<int>? HistoryMaxEntries;
        public static ConfigEntry<KeyboardShortcut>? HotkeyUndo, HotkeyRedo, HotkeyToggleStash;

        private const string KeyboardSection = "Anim Browser · Keyboard shortcuts";

        public static void Register(ConfigFile cfg)
        {
            if (AutoTranslate != null)
                return;

            AutoTranslate = cfg.Bind(
                "Anim Browser",
                "Auto translate names",
                true,
                "Translate animation and category names through XUnity Auto Translator when installed.");

            HistoryMaxEntries = cfg.Bind(
                "Anim Browser",
                "History entries per character",
                200,
                new ConfigDescription("How many undo steps are kept per character.", new AcceptableValueRange<int>(10, 2000)));

            const string windowHk =
                "Uses BepInEx KeyboardShortcut (main key + optional modifiers in Configuration Manager). " +
                "Leave unassigned (None) to disable.";

            HotkeyToggleUndockedControls = cfg.Bind(
                KeyboardSection,
                "Toggle undocked controls",
                new KeyboardShortcut(KeyCode.None),
                new ConfigDescription(
                    "Open or close the floating animation controls window (undocked). " + windowHk));
            HotkeyUndo = cfg.Bind(KeyboardSection, "Undo", new KeyboardShortcut(KeyCode.None),
                new ConfigDescription("Undo the last animation change of the selected characters. " + windowHk));
            HotkeyRedo = cfg.Bind(KeyboardSection, "Redo", new KeyboardShortcut(KeyCode.None),
                new ConfigDescription("Redo an undone animation change of the selected characters. " + windowHk));
            HotkeyToggleStash = cfg.Bind(KeyboardSection, "Toggle floating stash", new KeyboardShortcut(KeyCode.None),
                new ConfigDescription("Open or close the floating stash window. " + windowHk));
        }
    }
}
