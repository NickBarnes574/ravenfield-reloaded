# Guns with parts

Nick, 29 Dec 2026: a base gun plus attachments, like Metal Gear Solid 5 and the Bacon Loadout Editor. First gun: the PATRIOT as our own M4.

| File | What |
| --- | --- |
| `GunKitModel.cs` | slots, parts, their numbers, what fits together, saved builds (pure, `tests/GunKitTests.cs`) |
| `GunModelFile.cs`, `assets/weapons/m4.bin` | the model, 38 pieces, written by `export.py`, then `fixfaces.py` (turns single faces that are the wrong way round), from our own Blender scripts |
| `GunKit.cs` | hangs the pieces on the game's rifle, sights, scopes, laser, light, numbers |
| `StageLight.cs` | the preview's own light: on a camera, it puts the map's sun, ambient light and fog aside while that camera draws |
| `GunScreen.cs` | the 3D stage for a gun with parts |
| `LoadoutScreen.cs`, `LoadoutModel.cs` | the loadout screen: weapons, parts and saved builds in one place (rules pure, `tests/LoadoutScreenTests.cs`) |
| `LoadoutStand.cs` | the 3D stage for every other weapon, from the model other players see you carry; a weapon without one shows its flat picture |
| `tools/gun_lab` | developer plugin: plays builds by itself, takes pictures, quits (separate game copy only) |
| `tools/loadout_lab` | the same for the loadout screen |

Settings: `Game.CustomGuns` (on), `Game.GunPatriot` (the build), `Keyboard.GunLightKey` (L). Your saved builds: `BepInEx/config/RavenfieldReloaded.gun-builds.txt`.

Only your own gun, single player only. Soldiers keep the game's rifle. Part strengths are our choices and meant to be tuned.

Real things they are modeled after (Nick's list, 29 Dec): M4A1 with a rail handguard, M68 CCO (Aimpoint CompM4), ACOG TA31RCO, EOTech EXPS3, the carry handle sight, EPM, PMAG and PMAG D-60. Shapes from photos, no logos.

Magazines have their own color slot (`GunSlot.MagazineColor`): as it comes (EPM tan, polymer black), same as the gun, or one of five.

Second weapon (launcher): D-pad up goes full auto, semi-auto, launcher, full auto (`FireModeModel`, for every gun with one). Keyboard: the game's fire mode key (X) switches between rifle and launcher.

0.85.20.115 drew the whole gun inside out ("all see through"): the export turned every triangle around, but gun space is left-handed like Unity's. Fixed in 0.85.20.116, and a test checks each triangle against its normal.

Status 0.85.20.118: Built, Automated-test verified (the pure parts and the model file). Untested in game.
