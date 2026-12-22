# Changelog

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
