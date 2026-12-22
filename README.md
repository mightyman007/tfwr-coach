# TFWR Coach

An in-game, read-only coaching overlay for **The Farmer Was Replaced**.

TFWR Coach draws a pixel-art HUD on top of the game and follows the 23 lessons from the written course. It reads the current save's `save.json` and `.py` code files, shows lesson goals/hints, checks your code and progress, and tracks completion per save. It never changes the game, your code, or your save.

## Status

**Phase 2 — lessons 4–7.** This build:
- loads as a BepInEx 5 plugin with a uGUI pixel-art HUD,
- shows lesson cards for lessons 1–7 (Setup, First commands, Loops, Expand and the grid, Planting and the first farm, Senses/operators/conditionals, Carrots/water/growth),
- checks code with argument-aware scans (`move(North)`, `plant(Entities.Bush/Grass/Carrot)`, `use_item(Items.Water)`), plus `if`, `till`, `can_harvest`, `get_entity_type`, `get_water`, `get_world_size`/`get_pos_*`,
- tracks state goals with cumulative gains so spending hay/wood/carrots never undoes progress,
- reads inventory and unlock state from `save.json`; unlock goals show pre-unlocked levels, and lesson 4 falls back to code checks when world/position state is absent (requiring a code change since activation),
- tracks per-save progress in `BepInEx/config/TFWRCoach/progress.json`, keeps polling while hidden, and caches reads by file modification time/length,
- supports Prev/Next, Hints, Replay, Read full lesson, Refresh, Hide, collapse, and F8 toggle,
- keyboard shortcuts: F8 toggle, F6 hints, F7/F9 previous/next lesson.

Lessons 8–23 arrive in later phases. Full settings UI, save selector, and FileSystemWatcher remain deferred by the phase-1 ledger ruling to Phase 7 polish.

## Requirements

- The Windows Steam build of *The Farmer Was Replaced* running under **Proton** (Linux / Steam Deck).
- **BepInEx 5.4.x x64** installed in the game folder.
- No other mods required. The plugin is standalone and does not patch the game.

## Install (Proton / Steam Deck)

1. Find the game folder:
   - Steam → right-click *The Farmer Was Replaced* → **Manage** → **Browse local files**.
   - Typically `~/.steam/steam/steamapps/common/The Farmer Was Replaced/`.
2. Install BepInEx 5.4.x x64 into that folder, so these sit next to `TheFarmerWasReplaced.exe`:
   - `winhttp.dll`
   - `doorstop_config.ini`
   - `BepInEx/`
3. Copy the release's `BepInEx/plugins/TFWRCoach/` folder into the game's `BepInEx/plugins/`.
4. Set the Steam launch options for the game (required on the tested Proton setup):
   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```
   Without this override Proton does not load BepInEx's `winhttp.dll`. See `INSTALL-PROTON.md`.
5. Launch the game. Press `F8` to toggle the coach.
6. Logs: `BepInEx/LogOutput.log` in the game folder.

Steam Deck: do the install in **Desktop Mode**, then launch from Game Mode.

## Build

Requires .NET SDK 8.

```
dotnet test TFWRCoach.Tests/TFWRCoach.Tests.csproj
dotnet build TFWRCoach.Plugin/TFWRCoach.Plugin.csproj -c Release
bash scripts/build-release.sh 0.2.1
```

`lib/unity/` and `lib/bepinex/` are build-time reference assemblies only. They are gitignored and never redistributed. Copy the Unity 6 modules from the game's `TheFarmerWasReplaced_Data/Managed/` folder into `lib/unity/` and BepInEx's `BepInEx.dll` into `lib/bepinex/` before building; the plugin targets the game's Unity 6 runtime.

## Repository layout

```
TFWRCoach.Core/     pure C# save parser, code scanner, lessons, goals, progress
TFWRCoach.Plugin/   BepInEx 5 plugin, save locator, uGUI overlay
TFWRCoach.Tests/    xUnit tests for the core
scripts/            release packaging
```

## Safety

- Read-only: no Harmony patches, no game-state changes, no code execution, no automation.
- Writes only `BepInEx/config/mightyman007.tfwrcoach.cfg` and its own files under `BepInEx/config/TFWRCoach/` (`progress.json`, backups, and temp files).
- If the save schema changes, the overlay degrades to code/text checks and reports what it could not read.

## License

Original code and docs are shared for personal use and modding. BepInEx, Harmony, and Unity reference assemblies retain their own licenses. Game names and mechanics belong to their owners. No game assets are included.
