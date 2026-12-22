# Changelog

## Phase 1 — lessons 1–3 (uGUI HUD)

- New uGUI canvas HUD with a raycast-blocking panel (fixes IMGUI click-through), gold pixel border, lesson card, goals, hints, status, and controls.
- Save watcher polls the active save every 0.75s, parses `save.json`, scans player `.py` files (excluding `__builtins__.py`), activates lessons with a baseline, and completes goals.
- Per-save progress in `BepInEx/config/TFWRCoach/progress.json` (atomic writes, `.bak` recovery, baseline inventory recognition persisted).
- Lessons 1–3: Setup, Your first commands, Loops, with code checks and inventory-delta goals.
- Buttons: Prev/Next, Hints, Replay, Read full lesson, Refresh, Hide, collapse badge; F8 toggle; keyboard F6 hints, F7/F9 prev/next.
- `README.md` and `INSTALL-PROTON.md` updated for the required Proton `winhttp` override.

## 0.0.1 — Phase 0 discovery build

- BepInEx 5 plugin loads and draws a diagnostic IMGUI overlay.
- `F8` toggles the overlay; drag the title bar to move it.
- Finds `Application.persistentDataPath/Saves`, selects the most recently modified save, and logs:
  - the save path,
  - the active save folder,
  - the `.py` code files,
  - `save.json` top-level schema keys.
- “Copy diagnostics” copies a short report to the clipboard.
- Read-only: no Harmony patches, no game-state changes, no code execution.

### Review fixes and in-game findings

- Legacy `Input` polling is guarded; an IMGUI keydown fallback keeps `F8` working if the new Input System is active. Fixed double-toggle between `Update` and `OnGUI`.
- Real save schema supported: `items.serializeList` (`name`/`nr`) and `unlocks` string arrays with `_N` suffixes.
- `__builtins__.py` excluded from player code files.
- Solid dark pixel-styled panel with readable text; default position moved below the resource HUD.
- Missing/unrecognized inventory no longer counts as “0 baseline”; state goals show “state unavailable” instead of completing from pre-existing resources.
- Progress writes use an atomic replace with a rolling `.bak`; corrupt files are preserved and recovered from the backup.
- `save.json` parsing never throws; invalid or mid-write files return a partial snapshot with warnings.
- Inventory/unlock discovery now walks nested objects and supports list-based schemas.
- Code scanner no longer treats indexing as a list literal, function definitions as calls, or an unclosed quote as swallowing the rest of the file; unreadable `.py` files are skipped with a warning.
- Re-activating a completed lesson preserves it; `ReplayLesson` is the explicit reset path.
- Corrected the BepInEx config path, removed the editable path field, cached styles, and persisted the overlay position.
