# Guns with parts

Nick, 29 Dec 2026: a base gun plus attachments, like Metal Gear Solid 5 and the Bacon Loadout Editor. First gun: the PATRIOT as our own M4.

| File | What |
| --- | --- |
| `GunKitModel.cs` | slots, parts, their numbers, what fits together, saved builds (pure, `tests/GunKitTests.cs`) |
| `GunModelFile.cs`, `assets/weapons/m4.bin` | the model, 38 pieces, written by `export.py`, then `fixfaces.py` (turns inside-out faces), from our own Blender scripts |
| `GunKit.cs` | hangs the pieces on the game's rifle, sights, scopes, laser, light, numbers |
| `GunScreen.cs` | the customize screen and the 3D stage |
| `tools/gun_lab` | developer plugin: plays builds and the screen by itself, takes pictures, quits (separate game copy only) |

Settings: `Game.CustomGuns` (on), `Game.GunPatriot` (the build), `Keyboard.GunLightKey` (L). Your saved builds: `BepInEx/config/RavenfieldReloaded.gun-builds.txt`.

Only your own gun, single player only. Soldiers keep the game's rifle. Part strengths are our choices and meant to be tuned.

Status 0.85.20.115: Built, Automated-test verified (the pure parts). 0.85.20.114 ran by itself in a separate copy (six builds and the screen, no errors); not played by Nick.
