# Animated hover preview — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Smart Capture also records a sprite sheet of one cycle per tile; hovering a tile plays it.

**Architecture:** engine-free model (sheet grid, metadata, camera follow, frame timing) under `Model/Capture`, tested in
`tests/AnimBrowser.Tests`; recording in the controller's shared per-tile shot routine; playback by a small sheet
player used by the gallery and the Selection tab.

**Tech Stack:** C# net472, Unity IMGUI, BepInEx; xunit for the model.

**Spec:** `docs/superpowers/specs/2026-12-04-hover-animation-design.md`

## Global Constraints
- Targets HS2, AI (Smart Capture + sheets), KKS (builds; playback only, no recording).
- Defaults: 16 frames, 256 px long side, max duration 8 s, follow threshold 0.35 × body height, JPG quality 85.
- Ranges: frames 8–32, size 128–512.
- Files: `UserData/com.hs2.sandbox/anim_thumbs/<key>.sheet.jpg` + `<key>.sheet.json`; v1 files never touched.
- `Time.captureFramerate` is always put back to its previous value (cancel, exceptions).
- Build gate: `dotnet build targets/{HS2,AI,KKS}/AnimBrowser -c Release` → 0 Fehler; tests green.

## Review Focus
- A non-looping phase (in / out) ends at normalized time 1: recording must not wait forever.
- Cancel during recording: captureFramerate, speeds and scene restored.
- A tile whose sheet file is missing or broken: stick figure, no exception per frame.
- A card with 3 phases: frames per phase in the metadata, playback in order.
- Hover moving from tile to tile: only one sheet texture alive.

---

### Task 1: Sheet model
**Files:** Create `src/AnimBrowser/Model/Capture/SpriteSheet.cs`; Test `tests/AnimBrowser.Tests/SpriteSheetTests.cs`
**Produces:** `SheetGrid.Columns(int frames)`, `SheetGrid.Rows(int frames)`, `SheetGrid.Uv(int index, int frames) → (x,y,w,h)` (Unity UV, origin bottom-left);
`SheetMeta { int FrameW, FrameH, Cols; List<int> PhaseFrames; List<float> PhaseSeconds; int Total; string ToJson(); static SheetMeta? Parse(string?); int FrameAt(float seconds) }`;
`SheetTiming.FrameTimes(int n) → float[]` (0.5/n …), `SheetTiming.SpeedFor(float lengthSec, float maxSec) → float` (≥1);
`CameraFollow.IsWalking(IList<Vec3> centres, float bodyHeight, float threshold) → bool`, `CameraFollow.Offsets(IList<Vec3> centres, float smoothing) → Vec3[]` (mean-relative, smoothed).
- [ ] Tests RED (grid 16 → 4×4, 10 → 4×3, UV of frame 0 top-left; meta round trip + broken → null; FrameAt across phases and wrap; frame times; speed for 20 s / 8 s = 2.5, 3 s → 1; walking vs in place; offsets mean zero and smoothed)
- [ ] Implement → GREEN, suite green, commit

### Task 2: Recording
**Files:** Modify `Integration/Capture/CameraShot.cs` (split `RenderTexture(...)` returning the small `Texture2D`), `Ui/Controller/AnimController.SmartCapture.cs` (record after the still), `Legacy/AnimBrowserConfig.cs` (SheetEnabled, SheetFrames, SheetSize, SheetMaxSeconds, SheetFollowThreshold), `Ui/Thumbs/ThumbPaths.cs` (`SheetPathFor`, `SheetMetaPathFor`, `HasSheet`)
- [ ] Measure N frame times paused → spheres + centres; frame (fixed or follow); per phase: apply phase, captureFramerate 30, speed from SpeedFor, render on each frame time crossing (stop at the last frame or after length × 1.5 game seconds), blit into the grid, encode JPG, write atomically with metadata
- [ ] Build gate, commit

### Task 3: Dialog, settings, preview
**Files:** `Ui/Dialogs.SmartCapture.cs` (switch, "Play animation" in the preview), `Ui/Dialogs.Settings.cs` (Hover animation section), `Ui/Controller/AnimController.CapturePreview.cs` (record a sheet in memory for the current tile)
- [ ] Build gate, commit

### Task 4: Playback
**Files:** Create `Ui/Thumbs/SheetPlayer.cs`; Modify `Ui/GalleryView.cs` (hover), `Ui/InspectorSelection.cs` (big picture), `Ui/Kit/Gfx.cs` (texture with UV)
- [ ] Build gate, commit

### Task 5: Handbook + in-game check
- [ ] Handbook capture page + settings page; capture 2 tiles in game (one in place, one card) and look at hover; commit, install
