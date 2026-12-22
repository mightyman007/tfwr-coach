# Phase 1 — In-Game Test Results

Build: `v0.1.2` (follow-up fixes for Opus 5.5 second review). Environment: Proton Experimental, Unity 6000.0.43f1, BepInEx 5.4.23.2.

## Verified (v0.1.2)

- Build/tests: 39/39 unit tests pass including launch-reload gain continuation, legacy `LastInventory` migration, failed gain-save rollback/retry. Plugin builds 0 warnings/0 errors.
- Installed v0.1.2 and verified startup/log cleanliness and overlay rendering; no EventSystem/input warnings; player `.py` hashes unchanged.
- Cache and hidden-HUD polling fixes are code/test reviewed; in-game verification is via observed clean logs and UI updates.

## Verified (v0.1.1)

- BepInEx loads the plugin with `WINEDLLOVERRIDES="winhttp=n,b"`; log has no EventSystem/input errors.
- Dynamic content-height layout: lesson cards grow/shrink with goals and hints on lessons 1–3, with no goal/hint overlap (screenshots on lessons 1, 2 with hints, 3).
- `F9`/`F7` navigate; selected lesson is saved per save (`SelectedLessonId`) and restored to lesson 3 after a full restart.
- `F6` hints, `F8` hide/show verified.
- Goal detail shows cumulative gains (`gained +0 / need +…`).
- Player `.py` files remain byte-identical; plugin writes only its config/progress files.
- Unit tests 36/36: gain/spending, lesson-switch sync, selected lesson, baseline retake, evaluator, scanner/parser/progress regression.

## Verified previously under v0.1.0

- BepInEx loads the plugin with `WINEDLLOVERRIDES="winhttp=n,b"`.
- uGUI HUD renders on the game main menu with the real save:
  - header `TFWR COACH · L1/3`
  - lesson title, recap/task, goals `[x] Write a harvest() call` / `[ ] Harvest at least 1 hay` with real baseline `82506`
  - status `In progress · 1/2 goals`
  - footer `Save0 · save Xs ago · 3 code files`
- `F9` advanced to Lesson 2; `F7` returned; `F9` again to Lesson 3; Next is disabled at L3/3. Hints toggle (`F6`) expanded hints for L1, L2, L3 without overlapping goals after the layout fix.
- `F8` hides and shows the HUD (pixel check: background vs dark panel).
- Progress file created at `BepInEx/config/TFWRCoach/progress.json` with `BaselineInventoryRecognized: true`; restarting the game restored the same baseline and lesson state.
- Player `.py` files stayed byte-identical (`main.py`, `f1.py`, `f2.py`).

## Tested by unit tests (30/30 passing)

- Core save schema (real fixture), unlock ordering, list scanning, code checks, baseline persistence across reload, unfinished-lesson reactivation keeps baseline, progress backup recovery, replay.
- Lesson 1–3 evaluator behavior including pre-existing resources not completing state goals.

## Pending mouse verification (desktop automation limitation)

This KDE/Wayland session's automated mouse injection does not move the compositor cursor (`ydotool` mouse moves are not applied; XTest warps click the wrong surface). Keyboard paths and rendering were verified; the following need a real mouse click by the human:

- uGUI click-through check over the game's Load/Save buttons (the panel now has a GraphicRaycaster + raycast-target Image and sorting order 32000).
- Click buttons: Prev, Next, Hints, Replay, Read full lesson, Refresh, Hide, collapse badge, drag header, settings scale/opacity.
- In-game completion of a state goal after running a harvest script (unit-tested; state evaluation shown live).
- A second save's isolated progress and 1280×800 / 1920×1080 / 2560×1440 window checks.

## Known limitations

- `save.json` updates only when the game saves; the HUD shows the save age. Goals can lag until the next game save.
- Lesson 2/3 hints and goals fit after increasing text panel heights; lesson 3 has 2 goals and lesson 2 has 4.
- Only lessons 1–3 are present in this phase; 4–23 are later phases.
- BepInEx logs one harmless `Unable to start Unity log writer` line at startup; plugin logs are present.
