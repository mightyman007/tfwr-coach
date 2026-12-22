# Phases 3–7 — Test Results (All 23 Lessons)

Build: `v1.0.1` (v1.0.0 review fixes; v1.0.0 evidence retained below). Environment: Proton Experimental, Unity 6000.0.43f1, BepInEx 5.4.23.2.

## Verified (v1.0.1)

- Unit tests: **101/101 passing**. Plugin Release build: **0 warnings, 0 errors**.
- Lessons 18 and 19 require code changed since activation (`ExistingSolutionWithoutCodeChangeDoesNotComplete` tests).
- Unlock-level counting ignores non-unlock save entries, counts upgrade levels, and counts 43 levels on the real-schema fixture.
- Scanner tests cover subscript assignment, lambda defaults, unbalanced-paren recovery, dict-vs-set literals, and function continuation lines.
- Reset save rollback tested; installed DLLs match clean release; logs clean; player `.py` unchanged.

## Verified (v1.0.0)

- Unit tests: **93/93 passing**. Plugin Release build: **0 warnings, 0 errors**.
- **23-lesson smoke suite**: solution fixture for every lesson 1–23 passes the evaluator; wrong-code tests fail the intended checks for lessons 8–23.
- Scanner additions tested:
  - simple assignment `=` accepted; comparisons (`==`, `!=`, `<=`, `>=`), keyword arguments, compound assignments, and `for` targets rejected;
  - `def` + call outside the definition, including cross-file calls; definition-only and recursion-only rejected;
  - assignment, list/dict/modulo, and keyword/call locations reported as `file:line`.
- New `UnlockedCountDeltaGoal` tested for increase requirement and unavailable unlocks.
- In-game v1.0.0 under Proton:
  - 23-lesson map renders with `[x]` completed, `[>]` current, `[ ]` pending and a legend;
  - Settings panel renders scale/opacity rows, Reset panel, Next save, Copy diag, and two-click Reset progress;
  - Lesson 23 renders all four goals with hints + map + settings fitting in the panel;
  - footer shows `code unchanged` / `code changed`;
  - F10 opens the map, F11 opens Settings; F6 hints and F7/F9 navigation remain;
  - selected lesson 23 restored from per-save progress;
  - logs clean except the harmless BepInEx Unity log-writer error;
  - player `.py` files remain byte-identical.

## Added in Phases 3–7

- Lessons 8–23: Variables, Functions, Trees, Lists, Pumpkins, Sunflowers, Cactus, Polyculture, Mazes, Dinosaurs, Megafarm, Dictionaries/Utilities/Imports, Costs/Auto-Unlock, Timing/Simulation/Debug, Leaderboard, Graduation.
- Assignment and defined-function-call checks, any-item and unlock-count state goals, list/dict/modulo locations.
- 23-lesson map and completion certificate status at 23/23.
- Settings panel: scale/opacity controls, reset panel position, cycle active save, copy diagnostics to clipboard, double-confirm reset of active save's progress.
- Code changed/unchanged footer indicator and F10/F11 hotkeys.

## Rulings / limitations

- **FileSystemWatcher deferred**: cached 0.75 s polling remains (Wine/Proton filesystem watchers are unreliable; cache keyed by mtime+length).
- **Completion certificate** is the 23/23 status line + map header indicator, not a separate printable asset.
- **State/unlock goals** report unavailable rather than passing on code alone when state data is unrecognized.
- **Lesson 4** world/position fallback requires any file-hash code change since activation; a comment-only edit can satisfy it. Phase 3+ lessons use state/unlock targets where engagement must be proven.
- **Unlock suffix merging**: `debug_2` is merged into `debug` level 2; revisit if Debug_2 needs its own goal.
- Save selector cycles discovered saves; with one save it reports “Only one save found.”

## Pending human checklist

- Complete or Replay each late lesson with its required unlocks/state; full-course completion certificate requires all 23 lessons completed on one save.
- Mouse-click pass on v1.0.0: 23-map/button rows, Settings controls (scale/opacity/Reset panel/Next save/Copy diag/Reset progress double-confirm), click-blocking over game Load/Save/editor/field with the taller panel.
- Check 1280×800 and 2560×1440 scaling/readability with hints + map/settings open.
