# Anim Browser

An animation library for the Studio of **Honey Select 2**, **AI-Shoujo** and **Koikatsu Sunshine** (BepInEx 5 plugin).

Browse every animation Studio knows in a tidy library: male/female pairs and role splits are bundled into one card
automatically, folders keep the order of the mods, and your own nested folders, tags and favourites sit on top.
Apply animations (and whole multi-character cards) with one click, control speed, time, loop and FK/IK, undo per
character, and create thumbnails with Smart Capture. A handbook is built in (the **?** button in the window).

Originally part of [HS2-Sandbox](https://github.com/SuitIThub/HS2-Sandbox); developed here on its own since 2026-12.

## Download

| Game | File |
|------|------|
| Honey Select 2 | `HS2Sandbox.AnimBrowser.dll` |
| AI-Shoujo | `AISandbox.AnimBrowser.dll` |
| Koikatsu Sunshine | `KKSSandbox.AnimBrowser.dll` |

Get the DLL for your game from the [releases](../../releases) and put it into `BepInEx/plugins/`.
The file names and plugin IDs are unchanged from the HS2-Sandbox builds, so settings, hotkeys and your grouping data
carry over — replace the old DLL rather than installing both. Koikatsu (KK) is no longer supported; KK users stay on
the HS2-Sandbox 1.4 build.

**Requires:** BepInEx 5.4.21+, the game's ModdingAPI (KKSAPI / HS2API / AIAPI).
**Optional:** XUnity AutoTranslator (translated names).

## Building

```powershell
./build.ps1                     # build HS2 + AI + KKS, run the tests
./build.ps1 -Install "D:\Honey Select\BepInEx\plugins\HS2-Sandbox"
```

Needs the .NET SDK 8+. Game references come from the IllusionMods NuGet feed (`nuget.config`).

| Folder | Contents |
|--------|----------|
| `src/AnimBrowser` | the plugin (model, UI, integrations, handbook) |
| `src/AnimBrowser/Model` | engine-free logic (catalog, library tree, tags, history) — unit tested |
| `src/AnimBrowser/Legacy` | playback, preview and role logic carried over from v1 |
| `src/Core` | shared helpers (window host, services, character selection, capture) |
| `targets/<Game>/AnimBrowser` | per-game project and plugin entry point |
| `tests/AnimBrowser.Tests` | engine-free unit tests |

## Releases

1. Set the version in `src/AnimBrowser/AnimBrowserVersionInfo.cs` (it also becomes the DLL's file version).
2. Write the notes to `docs/releases/v<version>.md`.
3. Push to `main` (or a tag `v<version>`) — GitHub Actions builds all three DLLs and creates the release.

## License

See [LICENSE](LICENSE).
