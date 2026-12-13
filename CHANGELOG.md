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
