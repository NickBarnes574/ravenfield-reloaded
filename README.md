# Ravenfield Controller

A BepInEx mod that gives Ravenfield (native Linux build, Unity 2020.3 Mono) full native gamepad support:
analog gameplay, vehicles and aircraft, radial weapon/squad wheels, controller menu navigation,
aircraft markers, a smooth chase camera and an in-game settings panel. It reads the pad directly
through SDL2, so **turn Steam Input off** for Ravenfield.

Works on Windows, macOS (Intel and Apple Silicon) and Linux. Tested with an Xbox Series X
controller on Ubuntu 26.04.

## Easy install
Download the zip for your OS, extract it into the Ravenfield game folder and follow
the included `INSTALL-RavenfieldController.txt`. Each zip contains BepInEx 5, the mod and SDL2.

To make the zips yourself: `./package.sh /path/to/Ravenfield` (needs mono-mcs, curl, unzip, zip, 7z, python3).

## Manual install (Linux, Steam)
1. Copy BepInEx 5.4.23.3 (linux_x64) into the game folder.
2. Copy `launcher/bepinex_steam.sh` into the game folder and set the Steam launch option to
   `sh ./bepinex_steam.sh %command%`. The stock `run_bepinex.sh` doesn't work inside the
   Steam Linux Runtime container; this launcher sets the doorstop environment inside it.
3. Build (below) and copy:
   - `RavenfieldController.dll` to `BepInEx/plugins/RavenfieldController/`
   - `RavenfieldController.Patcher.dll` to `BepInEx/patchers/RavenfieldController/`
4. Optional: ConfigurationManager (F1) and UnityExplorer (F7). `config/com.sinai.unityexplorer.cfg`
   keeps UnityExplorer hidden on startup.

## Build
Needs Mono's compiler (`sudo apt install mono-mcs`) and a game folder with BepInEx installed:

    ./build.sh /path/to/Ravenfield

Game and BepInEx DLLs are referenced from the game folder and are not part of this repo. `DEBUG_BUILD=1 ./build.sh ...` adds developer tracing (the `[Loadout]` lifecycle log); release builds leave it out. `[Loadout] MISMATCH` warnings are always on and only appear when something is wrong.

## Tests
Unity-free logic (loadout rules, the settings registry and its BepInEx config round-trips, the menu prompt rules, the on-screen keyboard, map list defaults and migration) has automated tests:

    ./tests/run.sh /path/to/Ravenfield/BepInEx/core

## Menu controls
Every menu follows one set of rules for buttons, focus, prompts and mouse/keyboard: see [docs/CONTROLLER_UX_SPEC.md](docs/CONTROLLER_UX_SPEC.md). On Reloaded screens the keyboard mirrors the pad: Delete = X, F = Y, M = View (more), arrows = D-pad, Tab = LB/RB, Enter = Start, Esc = B.

## Default controls
| On foot | |
|---|---|
| Left / right stick | Move / look (deg/s with response curve) |
| RT / LT | Fire / aim |
| A / B | Jump / crouch (hold = prone) |
| X | Tap: reload. Hold: use / interact (in vehicles: hold to exit) |
| Y | Tap: next weapon. Hold: weapon wheel |
| RB | Quick grenade (hold to aim, release to throw) |
| LB | Tap: squad call. Hold: squad wheel |
| LS / RS click | Sprint / kick, third person |
| D-pad | Up: tap semi/full auto, hold loadout. Down: prone. Left/right: lean |
| View / Start | Map / pause |

In vehicles: LS drives (aircraft: throttle + yaw), RS turret (aircraft: pitch + roll), LT zoom,
Y next weapon, hold X exit, hold RB free-look, D-pad switches seats, LB tap in aircraft places markers (double-tap clears), X tap reloads.

In menus: D-pad/LS navigate, A select, B back, LB/RB tabs, RS scroll, Start jumps to Play/Continue.

All settings, Ravenfield's and Reloaded's, are in one **Settings** screen: the SETTINGS tab of the
frontend, or **Pause > SETTINGS** (or View in the pause menu). Reloaded's are saved to
`BepInEx/config/nick.ravenfield.controller.cfg`.

## Source layout
- `src/RavenfieldController/` plugin: `Plugin.cs` (input mapping, Harmony patches), `Gamepad.cs`/`Sdl.cs`
  (SDL2 interop), `MenuNav.cs`, `Wheel.cs`/`Wheels.cs`, `Markers.cs`, `Extras.cs`
  (cameras, FOV, rumble, pause button).
- `src/Patcher/` preloader patcher that stops Mono inlining the `SteelInput` accessors so they can be hooked.

## Credits

- Button prompt graphics: "UI Elements" by Mikkel Julian 'Arks' Petersen (Arks @ScissorMarks), https://arks.itch.io
- Controller line art: Gamepad Line Art Pack (CC0). See `assets/CREDITS.txt`.
