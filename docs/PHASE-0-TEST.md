# Phase 0 — In-Game Test Brief

This is the discovery build. The goal is to prove the plugin loads under Proton and to capture the real save schema and paths. It is read-only.

## What you need

- The Phase 0 zip: `dist/TFWRCoach-v0.0.1.zip`
- BepInEx 5.4.x x64 installed in the game folder (see `INSTALL-PROTON.md`)
- The game launched once after BepInEx install, then closed

## Install

1. Copy `BepInEx/plugins/TFWRCoach/` from the zip into:
   `The Farmer Was Replaced/BepInEx/plugins/TFWRCoach/`
2. The folder should contain:
   - `TFWRCoach.dll`
   - `TFWRCoach.Core.dll`
   - `Newtonsoft.Json.dll`
3. Launch the game. Press `F8` if the panel is not visible.
4. Steam launch options are required on the tested Proton setup:
   `WINEDLLOVERRIDES="winhttp=n,b" %command%`
   Without this, BepInEx is not loaded and no log is created.

## What to verify in-game

- [ ] The pixel-ish diagnostic panel appears.
- [ ] `F8` toggles it.
- [ ] Dragging the title bar moves it.
- [ ] It shows `persistentDataPath`, saves found, active save, code files, schema keys.
- [ ] `Refresh` works.
- [ ] `Copy diagnostics` works.
- [ ] Clicks outside the panel still reach the game (no input lock).
- [ ] No crash; the game remains playable.

## What to send back

1. `BepInEx/LogOutput.log` (or the tail from the first launch).
2. A screenshot of the panel.
3. The save folder path shown in the panel.
4. A copy of the active save's `save.json` (redact anything personal).
5. One or two `.py` files from that save folder.
6. A zip of `TheFarmerWasReplaced_Data/Managed/` (or at least `Assembly-CSharp.dll` plus the `UnityEngine*.dll` modules), so Phase 1 can build against the real assemblies.

If the panel does not appear, the log is the most important artifact. Look for:

```
TFWR Coach v0.0.1 loading.
persistentDataPath: ...
TFWR Coach save discovery:
```

If those lines are missing, BepInEx did not load the plugin; include the full log anyway.

## Current known limitations

- This build uses Unity 2021.3.33 reference modules because the game's `Managed/` folder was not yet available. If the game's Unity 6 runtime rejects a reference, the log/screenshot will show it; Phase 1 will rebuild against the real assemblies.
- The Phase 0 overlay is diagnostic, not the final lesson UI. It is intentionally small and IMGUI-based.
- The game cannot be launched in the build environment; all runtime behavior is verified on your machine.

## Review-fix note

The Phase 0 build was reviewed by Opus 5.5. The read-only behavior, parser, code scanner, goal baselines, and progress backup recovery were tightened. One behavior remains deliberately unproven until your test: because the diagnostic overlay uses IMGUI, a click on a button may also reach the game underneath. If you see that, note which button and what it clicked; Phase 1 will switch to a proper input-blocking overlay (uGUI) once the real `Managed/` assemblies are available.
