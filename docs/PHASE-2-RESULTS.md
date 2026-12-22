# Phase 2 — In-Game Test Results

Build: `v0.2.1` (Phase 2 review fixes; initial `v0.2.0` evidence retained below). Environment: Proton Experimental, Unity 6000.0.43f1, BepInEx 5.4.23.2.

## Verified (v0.2.1)

- Unit tests: 69/69 passing. Plugin Release build: 0 warnings, 0 errors.
- Code checks now show matched locations in the HUD:
  - Lesson 4: `move(North/East/South/West)` shows `(f1.py:5, f1.py:7, f1.py:10, +9 more)`.
  - Lesson 6: `if` shows `(main.py:2)`; missing `can_harvest()` / `get_entity_type()` show `(not found)`.
  - Lesson 7: `till()` shows `(f1.py:3, f1.py:8, f1.py:12, +3 more)`, `plant(Entities.Carrot)` shows `(f1.py:9)`, and the water check shows `(main.py:5, main.py:3)`.
- Case-sensitive constants and baseline-unlock-unavailable detail covered by tests (`move(north)` / `plant(entities.carrot)` rejected; unrecognized baseline unlocks don't show `0 -> N`).
- Layout still fits with added locations and hints open on lessons 4, 6, and 7.
- Installed DLL hashes match the clean release build; logs clean; player `.py` files unchanged.

## Verified (v0.2.0)

- Unit tests: 65/65 passing. Plugin Release build: 0 warnings, 0 errors.
- Lesson 4 in-game: shows 2/3 goals on the existing save — Expand already unlocked and `move(North/East/South/West)` detected, but the world/position goal stays pending because `save.json` exposes no position/world state and the code has not changed since activation. The HUD states the fallback explicitly.
- Lesson 5 in-game: `plant(Entities.Bush)` / `plant(Entities.Grass)` check pending on the test code, wood gain `gained +0 / need +3`, Plant unlock shows level 1 (already unlocked).
- Lesson 6 in-game (hints open): if check detected, `can_harvest()` / `get_entity_type()` pending, harvest-any-crop goal shows `hay +0, wood +0, carrot +0 / need +1 on any`, layout fits.
- Lesson 7 in-game (hints open): Carrots 4 and Watering 4 shown as already unlocked, `till()`, `plant(Entities.Carrot)`, and `get_water()`/`use_item(Items.Water)` detected, carrot goal pending with `gained +0 / need +3`; all six goals plus hints fit in the panel.
- Selected lesson persisted (`SelectedLessonId=7`) across navigation.
- Baseline unlock recognition persisted in progress (`BaselineUnlocksRecognized: true` for lessons 4–7).
- Log clean except the harmless BepInEx Unity log-writer line.
- Player `.py` files remain byte-identical.

## Phase 2 automated coverage

- Argument-aware scanner: `move(North/East/South/West)`, `plant(Entities.Bush/Grass)`, `plant(Entities.Carrot)`, `use_item(Items.Water)`; wrong entity/direction/string/variable fails; comments, strings, and function definitions do not count.
- `CodeCheck.Any(...)` alternatives.
- Unlock goals with real save names (`expand`, `plant`, `senses`, `carrots`, `watering`), baseline detail, pre-unlocked handling, and unrecognized-unlock fallback.
- Harvest-any-item delta goal (hay/wood/carrot) and spending-safe cumulative gains.
- World/position goal uses state when available and falls back to code checks when absent, requiring code change since activation so pre-existing code cannot auto-complete lesson 4.
- Parser coverage for world/position/tile ground/entity/growth/water, carrot/wood deltas, real-schema fixture absence of world/position/tile data, and baseline unlock recognition round-trip.
- Lesson solution/wrong-code tests for lessons 4–7.

## Pending human checklist

- Complete lessons 4–7 in-game on a save that needs them (or use Replay) and confirm code checks flip to `[x]` and state goals complete on a game save:
  - Lesson 4: edit/run code with `move(direction)` and `get_world_size()` (or `get_pos_x()/get_pos_y()`).
  - Lesson 5: unlock Plant, use `plant(Entities.Bush/Grass)`, gain 3 wood.
  - Lesson 6: unlock Senses, write `if`/`elif` using `can_harvest()` and `get_entity_type()`, harvest a crop.
  - Lesson 7: unlock Carrots + Watering, use `till()`, `plant(Entities.Carrot)`, water (`use_item(Items.Water)` or `get_water()`), gain 3 carrots.
- Confirm lesson 4 does not complete until code changes after activation.
- Confirm mouse click-blocking/buttons/drag/collapse remain normal after Phase 2 UI content changes.
