# Project overview

Ravenfield: Reloaded (repo `ravenfield-reloaded`, formerly `ravenfield-controller`) is a BepInEx 5 plugin for Ravenfield (EA40, Unity 2020.3 Mono). It started as native controller support and grew into a controller-first overhaul of the game's menus and in-match screens. Mouse and keyboard keep working everywhere.

- **Gameplay:** native SDL2 gamepad input through Harmony patches on the game's `SteelInput`, radial wheels, Modern (War Thunder-style) vehicle controls, markers, reticles, extra grenade and binocular slots.
- **Frontend:** Home / Play / Content / Settings tabs, the Instant Action hub (Match, Map Lists, Armies & Mutators), team editor, map lists with per-map overrides.
- **In match:** rebuilt pause menu with match info, deploy screen layout, weapon picker, unified Settings.

## Build, test and install

- `./build.sh <game dir>` compiles the plugin with `mcs` against the game's managed DLLs. `DEBUG_BUILD=1` adds diagnostic logging.
- `./tests/run.sh` runs the pure-logic tests under mono (no game needed).
- `./package.sh <game dir>` makes Windows, macOS and Linux zips with BepInEx.
- Install: copy `RavenfieldReloaded.dll` to `BepInEx/plugins/RavenfieldReloaded/` (delete an old `RavenfieldController` folder first) in the game folder.

## Documents

| File | Holds |
| --- | --- |
| [PRODUCT_VISION.md](PRODUCT_VISION.md) | What Reloaded is trying to become |
| [MASTER_BACKLOG.md](MASTER_BACKLOG.md) | Everything that remains, with status and target |
| [ARCHITECTURE.md](ARCHITECTURE.md) | How the systems are organized |
| [UI_DESIGN_SYSTEM.md](UI_DESIGN_SYSTEM.md) | How the product looks |
| [CONTROLLER_UX_SPEC.md](CONTROLLER_UX_SPEC.md) | How menus behave with a pad, mouse and keyboard |
| [REGRESSION_TESTS.md](REGRESSION_TESTS.md) | How correctness is verified |
| [roadmaps/](roadmaps/) | When and in what order work happens |
| [reviews/](reviews/) | Historical feedback and recommendations |
