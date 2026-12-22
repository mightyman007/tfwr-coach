# Changelog

## 1.1.1 — Lesson Tree review fixes

- Coach buttons no longer keep keyboard focus/navigation: Enter, Space, and arrow keys cannot re-trigger the last clicked button (including confirming Reset progress).
- Re-clicking the current lesson row no longer resets its gains window.
- F6 hints toggle is ignored while the tree is open; tree header shows session errors; footer changes to `F10 back` in tree view.
- Removed unused import and clarified the UI initialization log line.
- Tests: 104 passing.

## 1.1.0 — interactive Lesson Tree

- Replaced the compact numbered lesson map with a full-panel **Lesson Tree** grouped into the course’s eight Part branches.
- Part branches are collapsible accordion rows showing completed/total counts; the current lesson’s Part opens by default.
- Every lesson is a clickable row showing `[x]`, `[>]`, or `[ ]` plus number and title; clicking jumps directly to that lesson card and closes the tree.
- Tree view replaces the lesson card and has **Back to lesson**, **Settings**, and **Hide** controls; F10 or the **Tree** button toggles it, F7/F9 skip and return to the card.
- Added Core `LessonTree` grouping and tests for the 8 branches, reversed input ordering, and empty input.
- Tests: 104 passing.

## 1.0.1 — v1.0.0 review fixes

- Lessons 18 and 19 now require a code change since activation (`code-changed`), so existing unlocks + pre-existing code no longer auto-complete them.
- `UnlockedCountDeltaGoal` now counts only the 34 real game `Unlocks` entries and sums levels, so upgrades count and non-unlock save entries (`north`, `true`, `entities`, etc.) do not; real fixture counts 43 levels.
- Scanner: subscript assignments (`a[0] = 1`), lambda default arguments excluded, unbalanced-open-paren recovery at column 1, continuation lines inside brackets keep function body ranges intact, set literals no longer satisfy dictionary literal checks.
- Lesson 15 removes the nonexistent Sunflower item from its harvest-any goal.
- Copy diagnostics now includes the populated schema, Unity version, game path, persistent data path, saves path, and save folder names.
- Next save cycles through saves and back to automatic most-recent tracking.
- Reset progress requires at least 1 second between the two clicks and rolls back in memory if saving fails.
- Map marks a completed current lesson in gold `[x]` with legend.
- Tests: 101 passing.

## 1.0.0 — all 23 lessons (Phases 3–7)

- Added lessons 8–23: Variables, Functions, Trees, Lists, Pumpkins, Sunflowers, Cactus, Polyculture, Mazes, Dinosaurs, Megafarm, Dictionaries/Utilities/Imports, Costs/Auto-Unlock, Timing/Simulation/Debug, Leaderboard, and Graduation, with cards, hints, goals, code checks, unlock checks, and state deltas.
- New scanner checks with `file:line` locations: simple assignment (`=` excluding comparisons, keyword args, compound assignments, and `for` targets), `def` + call outside the definition body (cross-file aware, recursion doesn't count), list/dict/modulo/assignment locations, and `CodeCheck.Any` alternatives.
- New `UnlockedCountDeltaGoal` for lessons 20 and 23 (unlocked count must increase by 3 after activation); state/unlock goals report unavailable when the relevant save data is unrecognized.
- Added a full 23-lesson smoke test suite using solution fixtures for every lesson plus wrong-code failure tests; total 93 tests passing.
- Overlay: compact 23-lesson map (`[x]` done, `[>]` current, `[ ]` pending), course-complete certificate status at 23/23, `code changed/unchanged` footer indicator, and a Settings panel with scale/opacity controls, reset panel position, save cycling, Copy diagnostics, and two-click Reset progress.
- New hotkeys: F10 map, F11 settings (F8 toggle, F6 hints, F7/F9 lessons remain).
- FileSystemWatcher remains deferred by ledger ruling; cached 0.75 s polling stays in place.

## 0.2.1 — Phase 2 review fixes

- Code checks now show where they matched (`file:line`, up to three matches) or `(not found)` when missing.
- Constants in argument-aware checks are case-sensitive (`move(North)`, `plant(Entities.Carrot)`, `use_item(Items.Water)`); lowercase variants no longer pass.
- Unlock goal details no longer show a fake `0 -> N` when baseline unlocks were unrecognized; they report baseline unlocks unavailable.
- Removed the unverified unlock cost from the lesson 7 hint.
- Tests: 69 passing.

## 0.2.0 — Phase 2 (lessons 4–7)

- Added lessons 4–7: Expand and the grid, Planting and the first farm, Senses/operators/conditionals, Carrots/water/growth, with course recap, task, hints, goals, and `#lesson-4`–`#lesson-7` links.
- Argument-aware code checks: `move(North/East/South/West)`, `plant(Entities.Bush/Grass)`, `plant(Entities.Carrot)`, `use_item(Items.Water)`, plus `till`, `if`, `can_harvest`, `get_entity_type`, `get_water`, `get_world_size`/`get_pos_x`/`get_pos_y`.
- New `CodeCheck.Any(...)` alternative checks and scanner `HasCallWithArg`; comments, strings, and function definitions are ignored.
- Unlock goals read real save names (`expand`, `plant`, `senses`, `carrots_N`, `watering_N`), show baseline/already-unlocked detail, report unavailable when unlocks are unrecognized, and persist baseline unlock recognition in progress.
- Lesson 5 uses wood gains and `plant(Entities.Bush/Grass)`; lesson 6 accepts a harvest gain in hay, wood, or carrot and requires `if`, `can_harvest()`, `get_entity_type()`; lesson 7 requires Carrots/Watering unlocks, `till()`, `plant(Entities.Carrot)`, `get_water()` or `use_item(Items.Water)`, and 3 carrot gain.
- Lesson 4 uses a world/position state goal when save data exposes it and otherwise falls back to code checks with an explicit HUD explanation; the fallback requires code to change since lesson activation so pre-existing code cannot auto-complete the lesson.
- Parser regression coverage for world/position/tile ground, entity, growth, water, carrot/wood deltas, and the real-schema fixture's missing world/position fields.
- Tests: 64 passing.

## 0.1.2 — Phase 1 follow-up fixes

- Pending state-goal gains are no longer dropped on game launch or save switch; gains sync only when the player switches lessons, while legacy progress with no stored inventory snapshot is initialized safely.
- The HUD keeps polling save state while hidden, so gains gathered with F8 hidden are captured.
- Fixed the save/code mtime cache (it previously compared against the wrong path and re-read everything every 0.75 s); failed reads are no longer cached and retry on the next poll.
- Stale-code read errors are shown in the HUD instead of only in the log.
- Gain inventory sync, gain updates, and selected-lesson writes now roll back in memory when saving progress fails.
- Completed lessons keep showing cumulative gain details; switching to a save without a stored selected lesson resets to lesson 1.
- Tests: 39 passing.

## 0.1.1 — Phase 1 review fixes

- EventSystem handoff: the plugin only creates its own EventSystem when the game has none and steps aside when the game's EventSystem appears, so game menus and editor keep their own input.
- State goals now use cumulative gains (increases between refreshes) instead of net change, so spending hay or wood on unlocks never undoes progress; gains gathered away from a lesson are not carried into it when you switch lessons.
- Lessons wait to activate until `save.json` and player code are readable with a recognized inventory; an existing unrecognized baseline is automatically re-taken.
- Failed completion saves stay pending and retry on the next refresh, with the error shown in the HUD. (Gain-save rollback/retry was completed in 0.1.2.)
- Selected lesson is remembered per save; config-path fallback no longer writes to the temp directory.
- Overlay layout: text boxes size to their content, the panel re-clamps on resize/scale changes, collapsed badge follows the dragged panel, drag speed is correct at all scales, and F6/F7/F9 are ignored while collapsed.
- Save/code polling is cached by file modification time and length, and the save schema is only parsed at startup.
- Tests: 36 passing (gain/spend/sync, selected lesson, force baseline retake, gain evaluation).

## Phase 1 — lessons 1–3 (uGUI HUD)

- New uGUI canvas HUD with a raycast-blocking panel (fixes IMGUI click-through), gold pixel border, lesson card, goals, hints, status, and controls.
- Save watcher polls the active save every 0.75s, parses `save.json`, scans player `.py` files (excluding `__builtins__.py`), activates lessons with a baseline, and completes goals.
- Per-save progress in `BepInEx/config/TFWRCoach/progress.json` (atomic writes, `.bak` recovery, baseline inventory recognition persisted).
- Lessons 1–3: Setup, Your first commands, Loops, with code checks and inventory-delta goals.
- Buttons: Prev/Next, Hints, Replay, Read full lesson, Refresh, Hide, collapse badge; F8 toggle; keyboard F6 hints, F7/F9 prev/next.
- Save/code polling uses a 0.75 s timer with modification-time caching; schema is parsed only at startup.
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
