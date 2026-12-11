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
        public static ConfigEntry<bool>? CheckForUpdates;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleUndockedControls;
        public static ConfigEntry<int>? HistoryMaxEntries;
        public static ConfigEntry<KeyboardShortcut>? HotkeyUndo, HotkeyRedo, HotkeyToggleStash;
        public static ConfigEntry<KeyboardShortcut>? HotkeyToggleWindow, HotkeyMinimize, HotkeyApplyNext, HotkeyApplyPrev, HotkeyBrowseNext, HotkeyBrowsePrev,
            HotkeyRandom, HotkeyFavorite, HotkeyCaptureCurrent, HotkeyOpenCapture, HotkeyFocusSearch, HotkeyPause, HotkeyRestart;
        public static ConfigEntry<float>? SmartCaptureSettle, SmartCaptureSideAngle, SmartCapturePitch, SmartCaptureMargin;
        public static ConfigEntry<bool>? SmartCaptureEyesToCamera;
        public static ConfigEntry<int>? SmartCaptureGeneration, SmartCaptureLongSide;

        // hover animation (sprite sheet per tile, spec 2026-12-04)
        public static ConfigEntry<bool>? SheetEnabled;
        public static ConfigEntry<int>? SheetFrameRate, SheetSize;
        public static ConfigEntry<float>? SheetMaxSeconds, SheetFollowThreshold;
        public static readonly int[] SheetFrameRateChoices = { 6, 8, 10, 12, 15, 20, 24, 30 };
        public static readonly int[] SheetSizeChoices = { 128, 192, 256, 384, 512 };
        public static int SheetFps => SheetFrameRate is { } e && System.Array.IndexOf(SheetFrameRateChoices, e.Value) >= 0 ? e.Value : 10;
        public static int SheetLongSide => SheetSize is { } e && System.Array.IndexOf(SheetSizeChoices, e.Value) >= 0 ? e.Value : 256;

        /// <summary>Choices for the Smart Capture image size (long side, px), as in the Pose Browser.</summary>
        public static readonly int[] ThumbnailResolutions = { 256, 384, 512, 768, 1024 };
        public const int DefaultThumbnailResolution = 512;

        /// <summary>Long side of Smart Capture thumbnails; the default for values off the list.</summary>
        public static int ThumbnailLongSide =>
            SmartCaptureLongSide is { } e && System.Array.IndexOf(ThumbnailResolutions, e.Value) >= 0 ? e.Value : DefaultThumbnailResolution;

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

            CheckForUpdates = cfg.Bind(
                "Anim Browser",
                "Check for updates",
                true,
                "Once per start, ask GitHub whether a newer Anim Browser release exists (shows a chip in the window header).");

            HistoryMaxEntries = cfg.Bind(
                "Anim Browser",
                "History entries per character",
                200,
                new ConfigDescription("How many undo steps are kept per character.", new AcceptableValueRange<int>(10, 2000)));

            const string sc = "Anim Browser · Smart capture";
            SmartCaptureSettle = cfg.Bind(sc, "Settle time", 1.0f,
                new ConfigDescription("Seconds to wait after applying an animation (hair and clothes physics) before measuring and shooting.", new AcceptableValueRange<float>(0.2f, 10f)));
            SmartCaptureSideAngle = cfg.Bind(sc, "Side angle", 30f,
                new ConfigDescription("Degrees the camera is turned away from the front of the figures.", new AcceptableValueRange<float>(0f, 90f)));
            SmartCapturePitch = cfg.Bind(sc, "From above", 15f,
                new ConfigDescription("Degrees the camera looks down on the figures.", new AcceptableValueRange<float>(0f, 45f)));
            SmartCaptureMargin = cfg.Bind(sc, "Margin", 0.05f,
                new ConfigDescription("Empty border around the figures, as a share of the picture.", new AcceptableValueRange<float>(0f, 0.2f)));
            SmartCaptureEyesToCamera = cfg.Bind(sc, "Eyes to camera", true, "Characters look into the capture camera (their eye setting is put back after).");
            SheetEnabled = cfg.Bind(sc, "Record hover animation", true,
                "Smart capture also records one cycle as a sprite sheet next to the picture; hovering the tile plays it.");
            SheetFrameRate = cfg.Bind(sc, "Hover animation frame rate", 10,
                new ConfigDescription("Pictures per second of the hover animation; the number of pictures follows from the length of each phase.",
                    new AcceptableValueList<int>(SheetFrameRateChoices)));
            SheetSize = cfg.Bind(sc, "Hover animation size (px)", 256,
                new ConfigDescription("Long side of one frame of the hover animation.", new AcceptableValueList<int>(SheetSizeChoices)));
            SheetMaxSeconds = cfg.Bind(sc, "Hover animation max duration", 8f,
                new ConfigDescription("Longer cycles are played faster while recording so they fit (seconds).", new AcceptableValueRange<float>(2f, 20f)));
            SheetFollowThreshold = cfg.Bind(sc, "Follow walking characters", 0.35f,
                new ConfigDescription("The camera follows a character whose centre moves further than this many body heights; below, it stays fixed.", new AcceptableValueRange<float>(0.1f, 2f)));
            SmartCaptureLongSide = cfg.Bind(sc, "Thumbnail resolution (px)", DefaultThumbnailResolution,
                new ConfigDescription("Long side of the thumbnails Smart Capture saves. Larger images stay sharp on big screens and high UI scales but take more space. " +
                    "Existing thumbnails keep their size until they are captured again.", new AcceptableValueList<int>(ThumbnailResolutions)));
            SmartCaptureGeneration = cfg.Bind(sc, "Mark generation", 1,
                new ConfigDescription("Images marked with this generation count as auto-captured. Raise it to make every earlier auto-capture count as old.", new AcceptableValueRange<int>(1, 1000)));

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
            ConfigEntry<KeyboardShortcut> K(string name, string what) =>
                cfg.Bind(KeyboardSection, name, new KeyboardShortcut(KeyCode.None), new ConfigDescription(what + " " + windowHk));
            HotkeyToggleWindow = K("Toggle window", "Open or close the Anim Browser.");
            HotkeyMinimize = K("Minimize", "Minimize the window to the floating logo, or restore it.");
            HotkeyApplyNext = K("Apply next", "Apply the next animation of the gallery to the selected characters.");
            HotkeyApplyPrev = K("Apply previous", "Apply the previous animation of the gallery to the selected characters.");
            HotkeyBrowseNext = K("Browse next", "Move the gallery selection to the next tile without applying it.");
            HotkeyBrowsePrev = K("Browse previous", "Move the gallery selection to the previous tile without applying it.");
            HotkeyRandom = K("Apply random", "Apply a random animation of the gallery.");
            HotkeyFavorite = K("Toggle favourite", "Add the current animation to the favourites or remove it.");
            HotkeyPause = K("Pause / play", "Pause or play the animations of the selected characters.");
            HotkeyRestart = K("Restart", "Restart the animations of the selected characters.");
            HotkeyCaptureCurrent = K("Capture current", "Smart capture (manual on KKS) of the current animation.");
            HotkeyOpenCapture = K("Open capture", "Open the Smart Capture start view for the selection or the current view.");
            HotkeyFocusSearch = K("Focus search", "Open the window and put the cursor into the search field.");
        }
    }
}
