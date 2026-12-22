# Phase 0 — In-Game Test Results

Environment:
- Linux desktop, game launched through **Proton Experimental** (Windows build).
- Unity **6000.0.43f1**.
- BepInEx **5.4.23.2** x64.
- Save: `Save0` under `Application.persistentDataPath/Saves/Save0/`.

## Launch

Launching through Steam without an override did **not** load BepInEx.

Launching the game through Proton with:

```
WINEDLLOVERRIDES="winhttp=n,b"
```

loaded BepInEx and the plugin. The Steam launch option must include the same override:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

## Log evidence

```
[Info   :   BepInEx] Loading [TFWR Coach 0.0.1]
[Info   :TFWR Coach] TFWR Coach v0.0.1 loading.
[Info   :TFWR Coach] persistentDataPath: C:/users/steamuser/AppData/LocalLow/TheFarmerWasReplaced/TheFarmerWasReplaced
[Info   :TFWR Coach] TFWR Coach save discovery:
  saves found: 1
  active: Save0
  code files: f1.py, f2.py, main.py
  schema keys: items:Object, dockedFiles:Array, minimizedFiles:Array,
  openFilePositions:Array, openFileScrollPositions:Array, openFileSizes:Array,
  openDocPages:Array, unlocks:Array, version:Integer
[Info   :TFWR Coach] Overlay OnGUI first draw at 3840x2160.
```

BepInEx logs one `Unable to start Unity log writer` error at startup; `LogOutput.log` still works and the plugin is unaffected.

## Real save schema discovered

```json
{
  "items": {
    "serializeList": [
      { "name": "hay", "nr": 70810.0 },
      { "name": "wood", "nr": 31537.0 }
    ]
  },
  "unlocks": ["grass_5", "loops", "carrots_4", "speed_5"],
  "version": 3
}
```

- Inventory is `items.serializeList`, objects with `name` + `nr`.
- Unlocks are a string array; upgrades carry `_N` suffixes (`grass_5`, `carrots_4`).
- `save.json` has no field, drone, or world state in this version.
- Code files are `*.py` in the save folder; `__builtins__.py` is the game API stub and must be excluded (the plugin now excludes it).

## Verified in-game

- Plugin loads and logs discovery.
- Overlay renders on top of the game and is readable.
- `F8` toggles the overlay (after the game window has focus).
- `Copy diagnostics` copies the report to the clipboard (verified with `wl-paste`).
- Hide works.
- Read-only: player `.py` files stayed byte-identical; the plugin wrote only BepInEx config files and its log. `save.json` changed only because the game itself saved during the session.

## Confirmed issue: click-through

When the overlay sat over the game's **Load** button and the Hide button was clicked, the click also reached the game and loaded the save. IMGUI does not block uGUI/game input.

Phase 1 must replace or wrap the overlay with a uGUI canvas that has a raycast-blocking panel and an EventSystem-safe layout. If gameplay uses raw `Input` clicks, a narrow input-blocking patch may also be required; that will be verified.

Automated mouse clicks were inconsistent while focus was being stolen by screenshot tools; the human should re-run the button checklist in the next build. Keyboard `F8` and Copy diagnostics are confirmed.
