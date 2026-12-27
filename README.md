<p align="center"><img src="assets/splash/reloaded.jpg" alt="Ravenfield: Reloaded" width="840"></p>

# Ravenfield: Reloaded

**Reloaded is a free overhaul mod for [Ravenfield](https://store.steampowered.com/app/636480/Ravenfield/).** It makes the whole game
playable on a controller, replaces the menus and the HUD, and turns Spec Ops into a much bigger squad mode with drones, fire support
and an enemy that hunts you. It also adds two-player co-op against the AI. Mouse and keyboard work everywhere too.

You need the Steam version of Ravenfield. You don't need any other mod, and your Workshop mods keep working.

**[Install it on Windows](docs/INSTALL_WINDOWS.md)** · [Features](#features) · [Co-op](#co-op) · [Controls](#controls) · [Build it yourself](#for-developers)

> Reloaded is in active development and these are test builds. The newest features have had little or no play time, so expect bugs.

## Features

### Controller support
- Plays natively on Xbox, PlayStation, 8BitDo and other common controllers, without Steam Input. It is tested most on an Xbox Series X controller.
- Response curves, turn boost, aim assist, vibration, and hold or toggle for aiming and crouching.
- Wheels for weapons, seats and squad orders.
- Every menu works with a controller, and the button pictures match the one you use. Settings are kept per controller model.

### Menus and match setup
- A new main menu, match setup, map browser, pause menu, deploy screen and settings screen in one style.
- Map lists you can save and play one after another, with their own settings for each map.
- Custom armies: choose the skins, weapons and vehicles each side uses.
- An equipment browser with search, favorites and loadout presets.
- A report after each match, and faster loading when you have many Workshop mods.

### On the battlefield
- A new HUD with a compass, markers, a tactical map you can give orders from, and a death screen that says what killed you.
- Extra loadout slots for grenades and binoculars. Binoculars tag enemies.
- Better vehicle cameras. Tanks turn their turret toward where you look, and planes and helicopters can fly the same way if you want.
- Custom crosshairs, and a vehicle spawner in the pause menu for single player Battle.

### Spec Ops
These work in the game's normal Spec Ops missions, in single player:
- **A squad of specialists:** drone operator, radio operator, anti-tank, support, mechanic, machine gunner, marksman and mortarman, each with visible gear.
- **Real squad orders:** surround, overwatch, suppress, split up, ambush, or send one soldier to one spot.
- **Death isn't the end:** revive soldiers, take over a squadmate when you are killed, or switch soldiers at any time.
- **PDA:** a live view from above for giving orders, once you set up a beacon.
- **Silencers, mortar and vehicle orders** for you and the squad.
- **Optional extras** you turn on in the match settings: drones you fly yourself (recon, bomber and FPV), fire support such as artillery and
  laser-guided strikes, and vehicles dropped by parachute. Vehicle drops also work in co-op.

**Enhanced missions** make the enemy fight back harder. Turn them on under *More Match Settings > Enhanced Spec Ops > Mission: Enhanced*:
- Guarded outposts, patrols, and one or two main threats per mission: mines and ambushes, hunter teams, attack dogs, drones, paratroopers, armor, helicopters or mortars.
- An alert level that rises when you are noticed. The enemy searches where it last saw you.
- Arrive on foot, by helicopter, by parachute or by vehicle.
- Side objectives: steal a vehicle, grab intel, stop a convoy, rescue a downed pilot, sabotage a radar.
- Three difficulties: Relaxed, Standard and Brutal.

## Co-op

Two players can fight the AI together in Battle and Spec Ops. You host or join from Reloaded's own menus, and the game checks that you
both have the same mods.

<!-- COOP-STEPS -->

What to know:
- Both players need the **same Reloaded version**, installed from the same download. After an update, both update.
- The most Reloaded has been tested with is two players on two computers. More players aren't supported.
- In co-op, Spec Ops is the game's normal mission plus vehicle drops. Enhanced missions, specialists, reviving, taking over or switching
  soldiers, the PDA, fire support, drones, silencers and the mortar are single player only for now.

## Install

| System | Status |
|---|---|
| **Windows** | Recommended: **[step-by-step guide](docs/INSTALL_WINDOWS.md)** |
| **Linux (Steam Proton)** | Works, and is what Reloaded is developed on. It runs the Windows version of the game. [Steps below](#linux-with-proton) |
| **Linux (native version)** | Not recommended: many Workshop mods show pink or missing graphics, because they were only made for Windows |
| **macOS** | Not tested |

### Linux with Proton
1. In Steam, open Ravenfield's **Properties > Compatibility**, tick *Force the use of a specific Steam Play compatibility tool* and choose **Proton Experimental**. Let Steam download the Windows version.
2. In **Properties > General > Launch Options**, enter:
   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```
3. In **Properties > Controller**, choose **Disable Steam Input**.
4. Close the game and run this in a terminal. Run the same thing again to update:
   ```
   curl -fsSLO https://raw.githubusercontent.com/NickBarnes574/ravenfield-reloaded/dist/reloaded-update.sh && sh reloaded-update.sh
   ```

## Controls

These are the default buttons, with Xbox names. In a match, **Pause > Controls** shows them for your own controller or keyboard.

| Button | On foot | In vehicles |
|---|---|---|
| Left stick | Move, click to sprint | Drive. Aircraft: throttle and rudder |
| Right stick | Look, click to kick | Aim. Aircraft: pitch and roll. Click for 1st or 3rd person |
| RT / LT | Fire / aim | Fire / zoom |
| A / B | Jump / crouch (hold: prone) | B: flares or countermeasures |
| X | Reload (hold: use or get in) | Reload (hold: get out) |
| Y | Next weapon (hold: weapon wheel) | Next weapon |
| RB | Throw grenade | Free look |
| LB | Squad order (hold: squad wheel) | Squad order, or a marker in aircraft (hold: squad wheel) |
| D-pad up | Spec Ops: switch soldier (hold: wheel) | Seat 1 (hold: seat wheel) |
| D-pad down | Binoculars (hold: prone) | |
| D-pad left / right | Right, Spec Ops: PDA (hold: beacon) | Previous / next seat |
| View / Menu | Tactical map (hold: deploy screen) / pause | Same |

**Keyboard:** Ravenfield's own keys still work. Reloaded adds G (grenade), B (binoculars), J (squad command wheel) and, in Spec Ops,
H (switch soldier), K (send one soldier), P (PDA, hold for the beacon) and U (silencers).

## For developers

You need Mono's compiler (`sudo apt install mono-mcs`) and a Ravenfield folder with BepInEx 5 in it. The game's own files aren't in this repo.

```
./build.sh /path/to/Ravenfield                    # build the two DLLs into build/
./tests/run.sh /path/to/Ravenfield/BepInEx/core   # run the automated tests
./package.sh /path/to/Ravenfield                  # zips without co-op, for each system
./packaging/bundle-windows.sh Reloaded.dll Patcher.dll RavenM.dll   # Windows zip with co-op, from finished DLLs
```

- [Project overview](docs/PROJECT_OVERVIEW.md) and [architecture](docs/ARCHITECTURE.md)
- [Design system](docs/UI_DESIGN_SYSTEM.md) and [controller rules](docs/CONTROLLER_UX_SPEC.md)
- [Co-op mod](https://github.com/NickBarnes574/ravenfield-coop), a fork of RavenM Community Edition

## Credits

- Made by Nick Barnes. Released under the [MIT license](LICENSE).
- Ravenfield is by SteelRaven7. Reloaded is a fan project and isn't affiliated with the developer.
- Co-op is built on [RavenM](https://github.com/RavenfieldCommunity/RavenM) (MIT). The mod loads through [BepInEx](https://github.com/BepInEx/BepInEx), and reads controllers with [SDL2](https://www.libsdl.org).
- Button pictures: "UI Elements" by [Arks](https://arks.itch.io) (@ScissorMarks). Icons: [Lucide](https://lucide.dev). Everything else is in [assets/CREDITS.txt](assets/CREDITS.txt).
