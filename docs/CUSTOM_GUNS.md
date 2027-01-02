# Guns with parts

Nick, 29 Dec 2026: a base gun plus attachments, like Metal Gear Solid 5 and the Bacon Loadout Editor. First gun: the PATRIOT as our own M4.

Guns on a stand (the M2): [MOUNTED_GUNS.md](MOUNTED_GUNS.md).

| File | What |
| --- | --- |
| `GunKitModel.cs` | slots, parts, their numbers, what fits together, saved builds (pure, `tests/GunKitTests.cs`) |
| `GunModelFile.cs`, `assets/weapons/m4.bin`, `attachments.bin` | the models: what only the M4 has, and the attachments every gun shares. Written by `export.py`, then `fixfaces.py` (turns single faces that are the wrong way round), from our own Blender scripts |
| `GunKit.cs` | hangs the pieces on the game's rifle, sights, scopes, laser, light, numbers |
| `StageLight.cs` | the preview's own light: on a camera, it puts the map's sun, ambient light and fog aside while that camera draws |
| `GunScreen.cs` | the 3D stage for a gun with parts |
| `LoadoutScreen.cs`, `LoadoutModel.cs` | the weapon list (rules pure, `tests/LoadoutScreenTests.cs`) |
| `WorkbenchScreen.cs` | the editor: parts, paint and saved builds of one gun, kept on confirm |
| `LoadoutStand.cs` | the 3D stage for every other weapon, from the model other players see you carry; a weapon without one shows its flat picture |
| `src/RavenfieldController/OwnPlaces.cs` | adds guns that stand in for none of the game's to its weapon list |
| `Gadgets.cs`, `GadgetModel.cs` | the C4 and the Claymore (see the end) |
| `SquadKit.cs`, `SquadKitModel.cs` | M18 smoke, medic bag, ammo can and tool kit (see the end) |
| `tools/gun_lab` | developer plugin: plays builds by itself, takes pictures, quits (separate game copy only) |
| `tools/loadout_lab` | the same for the loadout screen |

Settings: `Game.CustomGuns` (on), `Game.GunPatriot`, `Game.GunSignalDmr`, `Game.GunHmg`, `Game.GunAk`, `Game.GunMp5`, `Game.GunSkorpion`, `Game.GunMossberg`, `Game.GunAt4`, `Game.GunRpg7`, `Game.GunM16`, `Game.GunSvd`, `Game.GunRpd`, `Game.GunMakarov`, `Game.GunM32`, `Game.GunPkm`, `Game.GunMk18`, `Game.GunVal`, `Game.GunSaiga`, `Game.GunScar`, `Game.GunShmel`, `Game.GunM24`, `Game.GunCrossbow` and so on, one per gun (the builds), `Keyboard.GunLightKey` (L). Your saved builds: `BepInEx/config/RavenfieldReloaded.gun-builds.txt`.

Your own gun, those of a squad you chose, and the AK of the enemy on our own maps ("The AK"); single player only. Other soldiers keep the game's rifle. Part strengths are our choices and meant to be tuned.

Real things they are modeled after (Nick's list, 29 Dec): M4A1 with a rail handguard, M68 CCO (Aimpoint CompM4), ACOG TA31RCO, EOTech EXPS3, the carry handle sight, EPM, PMAG and PMAG D-60. Shapes from photos, no logos.

Magazines have their own color slot (`GunSlot.MagazineColor`): as it comes (EPM tan, polymer black), same as the gun, or one of five.

Second weapon (launcher): two quick taps of D-pad up, or Launcher on the gun wheel; one tap brings the rifle back. A single tap only goes between semi and full auto (`FireModeModel`). Keyboard: the game's fire mode key (X) switches between rifle and launcher. The M21 is semi-auto only (the SIGNAL DMR is not).

0.85.20.115 drew the whole gun inside out ("all see through"): the export turned every triangle around, but gun space is left-handed like Unity's. Fixed in 0.85.20.116, and a test checks each triangle against its normal.

## Pictures in lists
In a match `GunStage.Picture` draws your gun as you built it. In the menus there is no stage, so they show `assets/art/guns/<id>.png` (768 x 384, the usual build, same view): `tools/pictures/make.sh <id>`. The test run fails for a gun without one.

The weapons that are still the game's are drawn in white on a black sheet. `WeaponPicker.SpriteOf` takes the sheet off (`PictureCut`), so they lie on the panels like ours. Lists show `EquipItem.Shown`, never `Name`: that one is the game's and what favorites are saved by.

## Rails: one set of attachments for every gun

Nick, 29 Dec: the attachments are Picatinny, so they should fit other weapons too, without custom versions per gun.

- A `GunPart` names the mount it needs (`rail`, `5.56 thread`, `STANAG magazine well`, `buffer tube`, `M4 barrel`). Its model lies at its own mount in `attachments.bin` and knows nothing about the gun.
- A `GunSpec` is one gun: the game's gun it stands in for, its model file, its mounts, and where its rails lie on each barrel. The slots and lists follow from the mounts (`gun.Slots()`, `gun.Parts(slot)`).
- A new gun = a new `GunSpec` and its own model file, no change to any attachment. Sights bring their height over the rail, so aiming works out by itself.
- `GunBuild` knows its gun. `GunKit.SpecOf(entry)`, `BuildOf(entry)` and `Keep(build)` give and save the build of each gun.

Under the barrel (Nick's list, 29 Dec 20:15 UTC): M203, M320, M26 shotgun, Harris bipod, Magpul RVG and AFG. Side: PEQ-15, Surefire type flashlight, or both. All fit every barrel.

Room for everything (0.85.20.380, Nick 30 Dec: "The M203 sight also clips through the PEQ15"): the game's launcher sight, on the gun with the M203 and the M320, lies on the left rail up to 95 mm. On a short rail the laser goes to the right by itself, the flashlight in front of the sight (`GunBuild.LaserLeft`, `LightLeft`). The long rail and the M21 have room for both on their usual sides. Nothing is refused; the workbench says what moves. "Laser and light" in the parts list picks the sides by hand. Not on the top rail: the PEQ-15 is 41 mm high there and the lines of sight 30 to 37, so it would cover the dot and the front sight. All pairs of parts on both guns were checked against each other (`docs/weapons/source/clash.py` in the project files); the other fault was the M203's trigger box 3 mm inside the D-60, moved forward 4 mm.

Second weapons borrow the PATRIOT GL's launcher and its hands. The M203 moves as that one does. The M320's barrel swings out on its hinge while the game's slides (`SecondMotion`). The M26 takes pellets, spread, kick and sound from the game's shotgun, 5 rounds and 25 spare, at least 0.6 s between shots; its magazine follows the hand, and it aims with the rifle's sight. The left hand is the game's, so it does not touch the swung M320 barrel exactly.

Trial of 0.85.20.140 in the separate copy (29 Dec): M203, M320, bipod, PEQ-15 and flashlight work; the M26 was still a grenade launcher, because the game lists a second weapon only after its Start. Fixed in 0.85.20.170.

Trial of 0.85.20.170 (29 Dec): the M26 is a shotgun and loads its magazine, all launchers load, the bipod folds outside, the flashlight leaves the gun alone. Aiming with the M26 was off center (the game marks the rifle as put away while its second weapon is out). Fixed in 0.85.20.172.

Flashlight (0.85.20.397, my choice, not Nick's): a match starts with it on at night and off by day; D-pad left or L switches it as before. By day it was invisible but cost about 2 ms a frame. Built, Automated-test verified, UNTESTED IN GAME.

Status 0.85.20.172: Built, Automated-test verified, ran in the separate copy (29 Dec): M26 aims through the EXPS3 and the ACOG, the laser stays on, 14 to 16 ms a frame. Not yet played by Nick. Not checked: the M26's sound, the flashlight at night.

## The M21

Nick's favorite rifle, as the second gun of our own (29 Dec 2026), modeled from photos of the real one, no other mod's files. In the lists it stands in for the SIGNAL DMR.

- It borrows the PATRIOT's hands and animations (`GunSpec.Carrier`), 51 mm further forward so the trigger lies under the finger. That way every shared attachment works on it, second weapons too. `Sounds` gives it the SIGNAL DMR's sound. Its numbers are its own (below).
- Its own parts have the mount `M14`: walnut and fiberglass stock, flash hider with the front sight, long silencer, 20 and 10 rounds, the rifle's own iron sights. The ART scope (3 to 9 times) is a rail sight, so the M4 takes it too. The M4's folding sights and carry handle need its front post (`FrontPost`) and don't fit.
- Its rails are bolted on, so they only show with something on them (`TopPiece`, `RailsPiece`).
- A paint covers the stock (`Painted`), not the metal. "As it comes" is walnut or olive.
- Its builds are written with the gun in front, `m21:art,...`. Each gun lists its own ready and saved builds.
- Known: the hand that pulls the charging handle does it where the M4's is, not at the M21's operating rod.

Nick on the first pictures: "it looks kinda short". Side photos agreed: everything ahead of the receiver was 34 mm short and the butt as much too long. Fixed in 0.85.20.176, whole length 1,121 mm.

Status 0.85.20.176: Built, Automated-test verified (parts, builds, model file). Untested in game. `GUNLAB=12,13,14,15,16`.

## The M249

Nick, 1 Jan 2027: more of our own weapons, one at a time. First the M249 for the squad's machine gunner, who has only the game's HMG without Workshop mods. Nick on the pictures: "Looks great!"

- In the lists it stands in for the HMG (prefab "Machine Gun") and has its sound. Like the M21 it borrows the PATRIOT's hands and animations; the belt with its box or pouch moves as the magazine. The HMG's rounds burst, so ours are copies of the PATRIOT's.
- Its own parts have the mount `M249`: standard and paratrooper barrel, fixed and paratrooper stock, 200 round box, 100 round pouch, its iron sights. From the shared ones it takes the rail sights, muzzles, grips, laser and light.
- `GunSpec.Not` leaves out what its rails could hold: launchers and the M26, the Harris bipod (it has its own, `Legs`), and the long sniper scopes, which would lie on its rear sight.
- The plain handguard (`GuardPiece`) gives way to the one with rails (`RailsPiece`) when something hangs on it. The rear sight folds down under another sight (`RearUp`, `RearDown`).
- `Heavy`: on a squad you chose, the gunner takes it before any other machine gun, and nobody else gets it by default. No army has the HMG by itself, so `LoadoutUi.CanUseWeaponEntry` and `WeaponSelectionUi.ShouldRemovePlayerTeamWeapon` let you take it in any match. Soldiers outside your squad keep the game's HMG.
- Seat: a compromise between the trigger (52 mm further forward than the M4's) and the grip (35 mm). To check in the game: the left hand lies where the M4's handguard is and this one is deeper, so the palm is inside it.

Triggers (Nick, 1 Jan 2027: "all the triggers look weird on all the guns"): they were straight wedges bent backward. Now every gun and launcher has a thin curved one (`blade` in gk.py) and the M4A1, M21 and M249 a rounder guard (`strap`).

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=24,25,26,27`. To check there: both hands, the ring and post when aiming, the belt while reloading, the bipod lying down, the sound, the squad's gunner (squad screen, fires, reloads, pins enemies), and that the list offers it to you.

## The M17

Nick, 1 Jan 2027: a pistol next, "I'm thinking M17", and "we'd also want to look at pistol attachments because they will be different than rifle attachments". Nick on the pictures: "That's sick I love it".

- It stands in for the game's S-IND7 and uses that one's own hands, animations and sound, so nothing is borrowed. The slide (`Top.001`, the `Pull`) runs back with every shot and stays open on an empty magazine; reloading has two animations, with and without a round left.
- The S-IND7 is built differently from the PATRIOT: its body is called `Handle` (`GunSpec.Body`), and the magazine and the loose round lie next to it, not in it (`GunSpec.Loose`). All have the same zero.
- Pistols have mounts of their own, and no rifle has them: `PistolRail` (light, light with laser; they hang below, as one piece in the side slot), `PistolSlide` (ROMEO-M17 red dot), `PistolThread` (flat silencer). A later pistol lists the mounts it has and takes the same parts from attachments.bin.
- `GunSpec.Pistol`: the sight rides on the slide (`GunPlace.Rides`), the slide loses its cover plate under a red dot (`GunBuild.Handle`), the stock slot is called Frame and the side slot Rail, and the stage stands closer.
- The game's pistol has no sight picture or glass, so `GunKit.Sight` makes them for the red dot. They move with the slide.
- Seat measured on the game's hand mesh: `SeatY` -0.172, `SeatZ` 0.092.
- Colors: coyote slide and tan frame as it comes. A paint covers both, but leaves a black frame black. "Black" on a gun with its own colors now really paints it black; before, it left the M21 in walnut or olive.
- The model files now have 24 colors, so the cells of the paint picture are 10 pixels wide instead of 12.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=28,29,30,31`. To check there: both hands and the trigger finger, three dots and red dot in the middle when aiming, the slide on a shot and on the last round, both reloads with both magazines, no piece of the old pistol left over, light and laser, silencer and its sound, the outside view, and a squadmate who carries one.

## The AK

Nick, 1 Jan 2027: "an AK for the enemy, so they stop carrying the game's own rifles", then "an old school wood variant and then an ak47u variant", then "AK variants also have their own attachments, scopes and silencers. Picatinny works too, but they should probably have their own as the default".

- One gun, three rifles: the barrel brings its own handguard (`GunRails.Guard` and the other names), so the black AK-74M, the wooden AK-74 and the AKS-74U (wood or black) are barrels and ready builds, not guns of their own.
- It stands in for the game's RK-44 and uses that one's own hands, reload and sound. Seat measured from the finger bones in the game's animations: `SeatY` -0.095, `SeatZ` 0.004. Its animator knows no second sight setting, so `NoSightSteps` keeps the game from changing it; the prefab has no sight picture or glass, so `GunKit.Sight` makes them as for the M17.
- Mount `AkParts`, and `OwnFirst` puts those at the top of each list: Kobra, 1P78, PSO-1 (they clamp to the rail on the left of the receiver), AK silencer, PBS-4, RK-1 grip, Klesh light, Perst laser. Rail parts still fit: a sight brings a rail over the cover, a grip, laser or light the metal handguard. No launchers, they run into the curved magazine.
- The PSO-1's distance curve is in true mils, for a man of 1.7 m (Wikipedia, PSO-1), from 100 to 600 m instead of 200 to 1000. The aiming marks of both are 2.2 times their mils (`ScopeModel.ToTheEye`), because the game's four times shows a much wider view than the real scope and true marks would be a few pixels. The 1P78 is 2.8 times with arrows one below the other.
- The PSO-1's eyepiece reaches so far back that it covered the right 40% of the screen from the hip (run with .472), so the gun is held 50 mm further away and 15 mm lower while you don't aim (`GunPart.RestY`, `RestZ`, added to the gun's own).
- With .497 and .500 that was still big: 40% of the width on the AK, 28 on the Dragunov. Since then, on every gun that takes them, the PSO-1 and POSP are held 100 mm further away and 35 mm lower, the 1P78 50 and 20. Worked out from the AK's idle pose (it gives the same 40 and 28% for the old place): PSO-1 about 28% on the AK, 21 on the Dragunov, 23 on the RPD; 1P78 19, 15 and 16. UNTESTED IN GAME.
- `Always`: you can take it whatever your army brings, like the M249.

The enemy (`EnemyGuns.cs`, rules in `EnemyGunModel`): on our own maps only (`OwnMaps.Is`), single player. An AI soldier of the other team whose main weapon is an ordinary rifle (automatic, or eight rounds or more, like the M1 GARRET) gets the AK instead; marksmen get the Dragunov and machine gunners the PKM, those with a silenced automatic the AS Val, those with a shotgun and one rifleman in ten the Saiga-12 (all below); launchers keep theirs, but for one Igla and one Shmel in eight. They open fire from no further than with the game's AK (`effectiveRange` stays). Ten builds take turns: two AK-74M, two with a Kobra, three in wood, two AKS-74U, one black one. Each is one mesh per distance (about 8,000, 2,300 and 200 triangles; `mid_` and `far_` pieces in ak.bin), in a LODGroup, shared by all soldiers with that build.

Status: run in the gun lab and on Mountain Base with 0.85.20.472 (docs/weapons/tests/javelin-ak-0.85.20.472.txt in the project files): all seven builds and the enemy's AK fine. UNTESTED IN GAME since: how the PSO-1 is held from the hip (`GUNLAB=38`). Not seen yet: a dropped AK, the bolt moving. All builds: `GUNLAB=34,35,36,37,38,39,40`. What to check on each: both hands on each, notch and post in line when aiming, the Kobra's dot inside its window, both scopes, the magazine and the bolt while reloading, nothing of the old rifle left over, silencers, light and laser. On our own map: enemies with the AK near, at 15 m and far, their shots and flash at the muzzle, a picked up or dropped one, the log's "[Guns] enemy" lines, and the frame time next to the build before.

## The Barrett M107

Nick, 1 Jan 2027: "Next weapon I'm thinking a barrett 50 cal". Nick on the pictures: "Looks great".

- In the lists it stands in for the game's sniper rifle, the SL-DEFENDER (prefab `sniper`), and has its shot. Not its hands: they hold a short rifle with a bolt behind the grip. Like the M21 and M249 it borrows the PATRIOT's. `Always`: you can take it with any army.
- `Fifty`: the SL-DEFENDER's second sound is a bolt worked by hand, 0.8 s after the shot. This gun loads itself, so it keeps the PATRIOT's mechanism instead. Squadmates who carry it sound like it too.
- Seat from the game's hand mesh: `SeatY` -0.149, `SeatZ` 0.053. Trigger and grip lie lower under the bore than on any other of our guns, so the gun sits higher over the hands. Two things follow:
  - `LeftUp` lifts the left hand 32 mm to the underside of the receiver, in front of the magazine (`GunKit.Lift`: shoulder, elbow and hand stay joined). It lets go for the reload.
  - `RestX`, `RestY`, `RestZ` hold the gun lower and further away while you don't aim, or the scope would cover the middle of the screen.
- Its rail is only on top, as on the real one. `GunSpec.Not` leaves out everything that hangs below or at the side, so those slots don't show. All rail sights fit; it comes with the Mark 5HD.
- Its own parts have the mount `M107`: arrowhead brake, round brake, silencer, 29 and 20 inch barrels, 10 and 5 round magazines, standard butt, butt with a rear leg, folding iron sights. Its bipod is part of it (`Legs`).
- `GunShots.Hard`: the round goes through a soldier and has the game's armor rating HeavyArms. It harms jeeps (1000 health, 7 hits), quads, planes, helicopters (14 to 17) and light boats, not the APC, the tank or the attack boat.
- Model: `m107.py`, `exp107.py`, then `fixfaces.py`. About 16,000 triangles with the Mark 5HD on it, the most of our guns. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=41,42,43`. To check there: the trigger finger and the left hand under the receiver (not beside it, no stretched arm), the left hand during the reload and when it comes back, how much of the screen the gun takes from the hip, iron sights in line, the bipod lying down, one shot sound without a bolt sound after it, the silencer, hits on a soldier and a jeep, and the outside view.

## The MP5

First of Nick's list, 1 Jan 2027: "MP5, Skorpion, Mossberg 590A1, AT4 rocket launcher, RPG rocket launcher, M240B, M16A4, Dragonuv, RPD". Nick on the pictures: "Looks great".

- It stands in for the game's RIPCORD (prefab `PP90`) and has its shot, on the PATRIOT's hands and reload. `Always`, and `OwnFirst` like the AK.
- One gun, four fronts: the barrel brings its handguard, so the MP5A3, A2, SD and K are barrels and ready builds.
- Its own parts have the mount `MP5`: claw mount red dot and 4x24 scope, snap-on silencer, handguard with a light, 30, 15 and two clamped magazines, four stocks. A rail sight brings a clamp-on rail; a grip, laser or light brings a metal handguard with rails. Left out (`Not`): sniper scopes (they would lie on the rear sight), launchers, bipod.
- `GunPart.Away`: parts that can't sit together. The one fitted last stays, the other goes back to the plain gun's, and the workbench says so beforehand. The SD and the snap-on silencer, the SD or K and the handguard with the light, that handguard and a grip, the K and the angled grip (it would reach past the muzzle).
- `GunPart.Guard`: a side part that is a handguard itself. It has no sides to choose (`GunBuild.OnSides`).
- The SD is silent by its barrel, so the silencer switch can't take it off (`GunKit.SilencerStays`).
- Seat on the game's hand mesh: `SeatY` -0.112, `SeatZ` 0.031. The left hand lies under the wide handguard. On the K it would hang in front of the muzzle: `GunRails.HandBack` -0.072 and `HandUp` 25 mm down bring it to the K's grip. `GunPart.HandUp` lowers it 16 mm for the deep handguard with the light. All go through the Barrett's `GunKit.Lift`, so the hand lets go for the reload.
- The reload is the PATRIOT's: the left hand does not slap the cocking handle.
- Model: `mp5.py`, `expmp5.py`, then `fixfaces.py`. 6,400 to 15,500 triangles by build. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=44,45,46,47,48,49`. To check there: nothing of the PATRIOT left over, both hands on each front (the K's left hand on its grip, not in front of the muzzle; no stretched arm), post inside the rear ring when aiming, the red dot in the middle of its tube, the scope, the magazine during the reload and the left hand coming back, the silencer and the SD's sound (and the SD with the silencer switch off), the light from the handguard, and the outside view.

## The Skorpion

Second of Nick's list, 1 Jan 2027. They named no version, so it is the vz. 61. Nick on the pictures: "Looks great".

- It stands in for the game's AUTOMATICO (prefab `Beretta`), in the slot for sidearms, and keeps that one's hands, animations and sound. The two guns of the AUTOMATICO AKIMBO stay the game's. `Always`, `OwnFirst`, `NoSightSteps`.
- Why that one: its left hand holds a grip in front of the trigger guard, just where our magazine hangs, and its slide goes back as far as our cocking knobs (65 mm).
- Zero is the muzzle, not the receiver's front: barrel length 0. Seat on the hand mesh: `SeatY` -0.150, `SeatZ` 0.073; aiming, the body lies 0.101 under the eye.
- `GunSpec.LoadFront`: the game's magazine goes into the grip, ours 109 mm further forward. While it loads, `GunKit.Loading` moves the left hand as far as our magazine lies from the game's, turned along with it, and only while the hand is away from where it holds the gun. `GunPart.HandUp` on a magazine: how much higher it is held then (10 rounds 45 mm higher, 30 rounds 40 mm lower).
- `GunPart.HandTilt`: folded out, the stock runs over the right hand, higher than the game's gun is there, and went through hand and forearm in the first test. The shape is the real gun's, so the hand gives way: it turns 8 degrees around the trigger finger (`GunSpec.FingerBack`, `FingerUp`), and the bars pass 5 mm over it. `GunKit.Tilt`. Measured with `stclear.py` on the game's hand mesh in every animation; only in the reload the far end still touches the sleeve, behind the picture.
- `GunSpec.Small`: the customize screen looks from as close as at a pistol. `GunPart.Rear`: a stock that ends somewhere else than the gun says, for the framing.
- Its own parts have the mount `Skorpion`: iron sights, long slim silencer, a light or a light with a laser on a collar under the nose (`Guard`: one piece, no side to choose), 10, 20 and 30 rounds, stock folded, out or off, each with the wooden or a black grip. A rail sight brings a rail over the cover, and the rear sight lies down. Left out: sniper scopes, the holographic sight with the magnifier (it would swing into the folded stock), grips, launchers, bipod and the rifles' lasers and lights: there is no handguard to hang them on.
- Model: `skorpion.py`, `expsk.py`, then `fixfaces.py`; `fpsk.py` shows it in the game's hands. About 6,000 to 11,600 triangles by build. No new colors.

Status: Implemented, Built, Automated-test verified. In the game (automatic test, 0.85.20.478): sights, micro dot, laser, magazines, reload and cocking knob work, nothing of the AUTOMATICO is left over, fully framed on the customize screen. The turned hand under the folded-out stock (`HandTilt`) is UNTESTED IN GAME: `GUNLAB=51,52`, from the hip, aiming, and the finger on the trigger; 50 must look as before.

## The Mossberg 590A1

Third of Nick's list, 1 Jan 2027. Nick on the pictures: "That looks awesome".

- It stands in for the game's own pump shotgun, the 76 EAGLE (prefab `Shotgun`), and keeps that one's hands, animations and sound: they pump after every shot, push shells into the tube one by one, and lay the first one into the open port of an empty gun. `Always`, `OwnFirst`, `NoSightSteps`.
- Seat on the hand mesh: `SeatY` -0.060, `SeatZ` -0.018 (right hand at the wrist of the stock, left hand in the middle of the forend); aiming, the body lies 0.066 under the eye.
- `GunSpec.Pump` (`GunKit.Pump`, `GunKit.Pumped`): the forend is the `Pull`, and everything on it rides with it: its rails, lights and lasers too (`GunPlace.Rides`). The game's forend runs back 67 mm after a shot and 90 mm on an empty gun; the bolt ("handle") stops at `BoltBack`, where it fills the back of the receiver. There is no magazine to change: what is in the magazine slot ("Spare shells") stays on the body.
- The round in the hand is our own piece "shell", put where the game's "Shell" goes and drawn only while you load. The game's port lies 37 mm higher than ours (`PortUp`), so with the port open the right hand and the round come down by that much. Empty shells fly out at `Port`.
- `GunShots.Pellets`: nine a shot; `Damage` and `Balance` are one pellet's. `Each`: seconds for one shell, shown instead of the reload time. `GunPart.Spare`: more spare rounds. `GunPart.BuiltIn` on a part under the barrel: it has its own place and needs no rail (the bayonet).
- `RailedBack`: with something on the forend's rails the left hand sits 40 mm further back, or its fingers would run through the light.
- Its own parts have the mount `590A1`: ghost ring sights, door breacher, tall silencer, 20 inch barrel (heat shield, plain, or with a walnut forend), 18.5 and 14 inch with the short tube, M9 bayonet (only on the 20 inch, not beside the silencer, changes nothing but the looks), a forend with a light or a light and a laser, six shells on the side, and five stocks. Sights for rails bring a rail over the receiver. Left out: scopes, the magnifier, grips, launchers and bipod.
- The general silencer switch leaves shotguns alone, but not this one: a silencer was made for it (`GunFacts.Made`).
- Model: `m590.py`, `exp590.py`, then `fixfaces.py`; `fp590.py` shows it in the game's hands at any moment (it reads dumps made by `sg.py` and `sgarms.py`). About 8,500 to 16,300 triangles by build. One new color, `hull`, at the end of the shared list (27 of 28), put into every gun file with `addcolors.py`.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=53,54,55,56`. To check there: nothing of the 76 EAGLE left over, the forend in the left hand, the bolt running back in its port after a shot, shells going into the tube from below, the first shell of an empty gun going into the port and not over it, blade in the ring when aiming, the red dots, the light and laser riding on the forend, the silencer's sound, how wide nine pellets spread, and the outside view.

## The AT4

Fourth of Nick's list, 1 Jan 2027, and the first launcher with parts. Nick on the pictures: "the AT4 looks great".

- It stands in for the game's DAGGER (prefab `SMAW`) and keeps that one's hands, animations, sound and smoke. `Always`, `OwnFirst`, `NoSightSteps`. Enemy soldiers with a DAGGER keep the game's.
- One rocket a tube, two more tubes to carry. No lock: it flies where you aim.
- Our choices: direct hit 2,000 (tank 4,000 health: two; APC 1,900: one; the DAGGER has 1,000), blast 300 up to 7 m as the DAGGER (`BlastModel` decides what it does to soldiers), 290 m/s as the real one (the DAGGER 190), 3.2 s to the next tube.
- Sights: its own ring and post, left of the tube, or a rail clamped on for the holographic sight, the M68 or the T-2; then the iron sights fold under their covers. Paints like the other guns. Nothing else to choose, so the workbench shows two lists.

New in `GunSpec`, for any launcher (the next one only has to fill them in):
- `Rocket` (`GunRocket`): blast, the distance the sights are set for, and whether the tube is thrown away. Two pieces go with the part in the magazine slot: `mag_<id>` is what you see of a loaded rocket, gone after the shot (`GunKit.Launcher`), and `rocket_<id>` is the rocket in flight (`GunBuild.Flight`, `GunKit.Flying`), its middle at zero, front along z.
- `GunRocket.Zero`: the rocket falls on its way, so it leaves a little upward and is back on the line of sight at that distance (`Patches.Arc`).
- `GunRocket.Thrown`: the reload throws the tube away (`TubeSwap`, `GunKit.Launcher`). It starts as the game's reload, which lowers the muzzle, goes down out of the view, and the next one comes up with the game's animation of taking out a weapon. The sound of a rocket going in is off. The empty tube falls beside you and lies there for 90 s (`EmptyTubes.cs`): no collider, only to look at.
- `SightX`: a line of sight beside the bore. `BoreAside`: how far right of the eye the game's piece is when aiming.
- `BodyScale`: the game's launcher is a mesh at 0.624 of its size; ours hangs on it in metres all the same (`GunKit.Sit`).
- `RightUp`: lifts the right hand, as `LeftUp` the left. The game's hands hold two grips under a thinner tube.
- `OwnColors`: its model file has a list of colors of its own (the shared one holds 28 and 27 are used). Shared parts on it, the red dots, keep their colors and take no paint.
- `QuietMuzzle = null`: no silencer.

Model: `at4.py`, `expat4.py`, then `fixfaces.py`; `fpat4.py` shows it in the game's hands at any moment. About 5,200 triangles with its iron sights, 6,400 with a red dot, the rocket 1,070.

Status: Implemented, Built, Automated-test verified. First run in 0.85.20.487 (57, 58): sights, rocket, tank after two hits at 200 m and the empty tube are right. `GUNLAB=57,58,59` puts a tank 200 m in front of you and fires until it is dead. To check there: nothing of the DAGGER left over, both hands on the tube, post in the ring and on the target, the dot in the glass, front cover and brown plate gone after the shot, where the rocket hits at 200 m, two hits for the tank, the tube leaving the view without a jump and the next one coming up, the empty one on the ground, the outside view, and the workbench and list pictures of something this long.

Fixed after that run, UNTESTED IN GAME:
- The left hand was carried further out with each tube. The game's clips keep the hand at one place on its wrist, most likely the animator doesn't write that place again, and what `GunKit.Bring` had put there stayed. Bring now puts back whatever still is as it left it, for every gun whose hands we move. The lab logs the left hand before the first shot and after each change ("off its wrist"): the numbers have to stay the same.
- The old tube could be back in the view for one picture when the next one comes up. The animation now starts in the same frame (`animator.Update(0)`). Between about 0.6 s and 1.1 s no tube is in the view: that is meant.
- The weapon list showed only the zoom. A launcher now shows its direct hit, rockets, reload (or next tube) and zoom.

## The RPG-7

Fifth of Nick's list, 1 Jan 2027. Nick wrote "RPG rocket launcher"; the RPG-7 is our reading, and on the pictures: "That looks great".

- It stands in for the game's SLAM-R (prefab `Carl Gustav`) and keeps that one's hands and sound. Its two grips lie almost as far apart as ours, so the right hand fits as it is and the left one moves 95 mm back and 15 mm right. `Always`, `OwnFirst`, `NoSightSteps`, `OwnColors`. Enemy soldiers keep the game's launchers.
- The SLAM-R fires a shell without smoke. `GunSpec.RocketFrom`: ours is a copy of the DAGGER's rocket instead, with our model, fins out.
- No lock. Sights set for 200 m.
- Sights: the PGO-7 (2.7x) is standard, its own iron sights, or a rail for the holographic sight, the M68 or the T-2. The irons look along the tube, the others 47 mm left of it (`GunPart.OnBore`, `GunBuild.SightX`). The marks of the PGO-7 (`ScopeModel.Pgo`) are worked out from the standard rocket's speed and fall, so they are true for that one and the OG-7V; the two heavy rockets are slower and fall more.
- Four rockets in the magazine slot. `GunPart.Rocket` holds what one does, in place of the gun's (`GunBuild.Rocket`, `Direct`). Our choices, with the AT4 (2,000) and the Javelin (2,000 and 4,200) in mind:

| | Direct | Blast | Deadly for soldiers, hurt | Speed | Carried | Reload | Tank (4,000), APC (1,900) |
|---|---|---|---|---|---|---|---|
| PG-7V, standard | 1,500 | 300 to 7 m | 4 m, 9 m (every rocket, `BlastModel`) | 220 m/s | 1 + 3 | 4.5 s | 3, 2 |
| PG-7VR, tandem | 2,600 | 300 to 7 m | 4 m, 9 m | 176 | 1 + 2 | 5.4 s | 2, 1 |
| OG-7V, fragments | 300 | 180 to 9 m | 7 m, 14 m | 220 | 1 + 5 | 4.05 s | not meant for it |
| TBG-7V, thermobaric | 700 | 600 to 12 m | 9 m, 16 m | 176 | 1 + 2 | 5.2 s | not meant for it |

- `GunRocket.Kill`, `End`: how far it reaches against soldiers (`GunKit.ReachOf`, asked by `Blasts`). 0 = as every rocket.
- The reload is our own. The game's puts a round in from behind. `FrontLoad` (pure, tested) holds the moves, `GunKit.Loading` puts both arms, the gun and the rocket there after the animations, starting from the prefab's own pose, which is the one the hands stand still in. 0.15 s of mixing at both ends. Stopped halfway, everything goes back and the tube stays empty. The moves were drawn first with `rpgload.py`: the same numbers, change both. The SLAM-R's reload sound (6.9 s) plays up to 1.3 times faster.
- `AimFront`: the gun goes 14 cm forward when aiming, or the scope and the notch would be behind the eye. `RestX`, `RestY`, `RestZ` hold it lower right otherwise.
- `Outside`: what others see of the SLAM-R is another mesh than the one in your hands, with the hands 25 cm apart. There the right hand holds our rear grip and the left one is under the tube.
- `GunRocket.Ahead`: how far the rocket sticks out, so the workbench and the list picture take in all of it.

Fixed on the way: `GunBuild.LeftBack` moved the left hand forward, not back (`GunKit.Moved`: the body's up runs back along the gun). That was so on the MP5K (72 mm) and on the Mossberg with something on its rails (40 mm), too. Look at both again: `GUNLAB=46,49,54`.

Model: `rpg.py`, `exprpg.py`, then `fixfaces.py`; `binlook.py` shows the finished file as the game draws it, `fprpg.py` the gun in the game's hands at any moment of the reload. About 8,500 triangles with its scope.

Status: Implemented, Built, Automated-test verified. First run in 0.85.20.487: rockets, damage at 200 m (three and two hits), scope marks, outside and list pictures are right; the hands and the reload were not. `GUNLAB=60,61,62,63` puts a tank 200 m in front of you and fires at it, one rocket kind each. To check there: nothing of the SLAM-R left over, both hands on their grips, the scope's picture and marks, post in the notch and on the target, the dot in the glass, smoke out of the back, where the rocket lands at 200 m, three hits for a tank with the standard one and two with the tandem, no jump at the start and the end of the reload, no open sleeve in view, the rocket going in straight, the sound, the outside view and a squadmate carrying it, and the workbench and list pictures of something this long.

Fixed after that run, UNTESTED IN GAME:
- Our reload never started: `Front` looked for the hands in the prefab's body instead of in the prefab, and the game's own reload ran with a left hand moved for ours. It gets the prefab now. The log must not say "other hands than the game's" any more.
- From the hip the left hand drifted off its wrist, the same fault as on the AT4 (`Bring`), until only the sleeve was in view. Fixed there. Our reload left its marks in the same way; `Undo` takes them back each frame.
- While it came up, the game's right hand was at the sight of its own launcher, beside ours. It stays on the grip now (`Raising`).

### Soldiers and launchers
Why nobody of the squad fired either launcher at a crewed tank for a minute (from the game's code, not yet seen in the game): in Spec Ops your squad has the rule OnlyAlerted (`SpecOpsMode`, `Squad.MayEngageTarget`). A soldier picks the tank and takes the launcher up at once, but fires only when its crew is alert, and a calm crew doesn't see soldiers who follow you. So they wait for each other until you fire, are seen, or open fire with "On my shot". It is the game's stealth rule, it is the same for every gun, and it stays. Their rockets are fine: anti-tank rating, "preferred" against armor, one rocket loaded, aim of 1.5 m plus the size of the vehicle.
Soldiers never take a launcher against men on foot as long as their rifle will do, so a mission without enemy or friendly vehicles sees none fired. The Javelin goes another way in the game's code (lock), and the rescued pilot isn't in your squad, so the rule doesn't bind them.
To test it, alert the crew (`Squad.SetAlert`) and give them a few seconds to aim. Every 10 s the log says what each one with our launcher up waits for (`RocketWait`, "[Guns] ... up, 95 m from ...").

## The M240B

Sixth of Nick's list, 1 Jan 2027, and: "The an/pas-13 thermal scope is used a lot on the M240B as well".

- It stands in for the SUPERNOVA (prefab `L85 _SA80`), the game's long range automatic rifle: the game has no second machine gun. `GunSpec.SoundFrom`: it sounds like the HMG all the same, in your hands and a squadmate's.
- The PATRIOT's hands, like the M249. Its trigger and grip lie 57 mm behind the M249's, so the seat is that much further forward (`SeatY` -0.214, `SeatZ` 0.038).
- The left hand would then lie at the belt. `GunRails.HandBack` -0.215, `LeftUp` -0.022 and `LeftAside` -0.018 bring it under the folded bipod, against the metal and hidden behind it. That is too far for the arm, so `GunSpec.PushArm` lets the shoulder come along (`GunKit.Bring`), as with the Javelin. A grip hangs where that hand is (`UnderEnd`). Set on the PATRIOT's own arms and clips outside the game (`hand240.py`, `eye240.py`).
- Its own parts (mount `M240`): standard barrel and the M240L's short one, its flash hider and a 7.62 silencer (the shared ones are 5.56), fixed and sliding stock, a soft pack of 100, a loose belt of 50, a steel can of 200, iron sights, the M145 machine gun scope and the AN/PAS-13. From the shared ones the rail sights, grips, laser and light. No launchers, no Harris bipod (`Legs`), no long sniper scopes.
- `Heavy`: nobody in a squad takes it by default. The gunner keeps the M249 unless you give him this one.
- Against the M249: two hits instead of three, further, but slower fire, half the belt, more kick and slower to raise. Our choices.

The AN/PAS-13 (`GunPart.Heat`): wide 3.3 and narrow 10 times, a small 4 to 3 screen (`ScopeView.Frame`) with a cross in mils, WHT HOT and WFOV or NFOV (`ScopeModel.Thermal`). The picture is the Javelin's `HeatView`, here black and white: the pane and the warm things are gray, and while you look through it the saturation of the game's own color grading, the last step of its picture, is at -100. Afterwards it is put back. That library isn't built against, so `HeatView.Drain` reaches it by name; where the game's post processing is off it stays green, with one line in the log if something is missing. `HeatView.Set` knows who asked, so the Javelin doesn't switch off the gun's picture.

Model: `m240.py`, `exp240.py`, then `fixfaces.py`; `bin240.py` shows the finished file put together. 17,600 triangles as it comes. No new colors.

First run (0.85.20.492): sights, belts, bipod and the black and white heat picture work, the color comes back, the Javelin stays green. Repaired after it:

- An arm across the picture while the gun comes up, also on the M16A4 and the MP5K. One cause: the PATRIOT's raise clip takes the left hand off the handguard and pulls the charging handle right before your eye, and the M240B's and MP5K's hand shift came on top of that. Now the left arm stays where it holds the gun for as long as that clip runs, and the handle stays closed (`GunKit.Steadied`). It applies to EVERY gun with the PATRIOT's hands (`Carrier` AR-15): M4, M21, M249, M107, MP5, M240B, M16A4, Mk 18, M32. The AK's clip works its bolt with the right hand and leaves the left where it is, so the guns on its hands are as they were. Drawn from the clips with `rz.py` and `rz3.py`.
- The hand under the receiver was the edge of the left palm, 13 mm below the bipod; see above.
- The loose belt is shorter: it went through the forearm. In the reload the hand now takes it where it hangs (drawn with `load240.py`; `GunPart.HandUp`, `HandFront`, `HandAside`).
- The PAS-13 by day: the ground at 0.46 instead of the Javelin's 0.28, and everything warm a quarter closer to white, so that a parked vehicle still stands out (`JavelinModel.WorldGray`, `Warm`). Night and the Javelin are as they were.
- Seen with 0.85.20.526: the left sleeve's open end in the picture for a third of a second while it comes up. Only here, because its hand is the furthest forward: on its way up it is up to 20 cm too far for the arm, and the shoulder (`PushArm`) followed it into the view. Now the shoulder first goes down below the picture (`GunKitModel.ShoulderDown`). Up to 9 cm nothing changes, so the gun at rest and the hand are as they were. Drawn with `sleeve3.py`: the end stays below the edge at all times. UNTESTED IN GAME.

Status: Implemented, Built, Automated-test verified. The gun RAN in 0.85.20.492; raising was seen to work on the filmed guns in 0.85.20.526, the heat ground by day was NOT looked at yet. `GUNLAB=64,65,66,67`. To check there: raising it without an arm across it, no jump of the left hand when the raise ends, the hand under the bipod with and without a grip, the loose belt in the hand during the reload, and the heat picture by day with a soldier and a parked vehicle in it. Raising also on the other guns with the PATRIOT's hands, and once with a grenade launcher fitted: those hands come from another prefab (`AR-15 GL`).

## The M16A4

Seventh of Nick's list, 1 Jan 2027.

- It stands in for the PATRIOT TAC (prefab `AR-15 Spec Ops`), on the PATRIOT's hands and with its sound (`GunSpec.SoundFrom`): the PATRIOT TAC itself is a silenced gun. The seat is the M4's.
- It is the M4's long brother and takes the same attachments, so only six pieces are its own (`m16.bin`, mount `M16`): the 20 inch barrel with the rail handguard, the same with bare rails or with the old round handguard, the fixed stock, and a bayonet under the barrel. `GunSpec.Also` names a second model file ("m4") for every piece the first one hasn't got.
- The stocks of the M4 fit, and its launchers, grips, sights and magazines. The bayonet needs the plain flash hider (`Away`): a silencer or the brake is where its ring goes. It is for looks, no stab.
- No full auto: single shots or a burst of three, like the real one. Our choices: the ACOG and the burst as it comes, the round handguard and the bayonet as extras.
- Nick, 1 Jan 2027, on the pictures: "Yes can we also do the cheese grader variant". Barrel `m16bare` ("20 inch, cheese grater"): the same rails without the covers, bare metal all around (`guard_bare`). It stays bare with a grip or a laser on it and changes no numbers.

The burst (`GunShots.Burst`, `BurstModel`, `GunKit`'s patches): the game only knows single shots and full auto, so the gun is an automatic one that stops after three. `CanFire` says no after the third until the trigger is let go; a shot counts up and ends the looping sound at the third. A short tap still gives three: `WantsToFire` holds the trigger for the player until the burst is out. An empty magazine, a reload or half a second without a shot starts a new count. A squadmate has no finger to let go with, so his next burst comes after 0.35 s. D-pad up (X on a keyboard) goes between "3 ROUND BURST" and semi-auto; the weapon list, the wheel and the notices say so as well.

Model: `m16.py`, `exp16.py`, then `fixfaces.py`; `bin16.py` shows the finished file put together. 24,850 triangles for all six pieces. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=68,69,70,71,72`. To check there: the log's burst counts (3 held, 3 after a short tap, 6 for two pulls, 1 in semi-auto, 3 again), three shots to hear and not a cut off loop or one too many, the PATRIOT's sound and not the silenced one, nothing of the PATRIOT TAC left over, the left hand on both handguards, post in the ring of the carry handle, the fixed stock from the hip, the bayonet (69), the launcher with the laser (70), the silencer (71), the left hand on the bare rails (72: the covers it lies on elsewhere are 7 mm thick), a squadmate's pauses between bursts, and the outside view. Also once the M4 (0): still full auto.

## The Dragunov

Eighth of Nick's list, 1 Jan 2027. His rule for it, on the AK: "AK variants also have their own attachments, scopes and silencers. Picatinny works too, but they should probably have their own as the default".

- It stands in for the RECON LRR (prefab `RFB`) and has its sound, but the AK's hands and reload: the same kind of gun, with the same bolt on the right.
- What fits both Russian guns now has a mount of its own, `Russian side rail`: Kobra, 1P78, PSO-1, RK-1 grip, Klesh light, Perst laser. Their models stay in the AK's file, `GunSpec.Also` ("ak") finds them.
- Its own pieces (`svd.bin`, mount `SVD`): wooden or black handguard, the SVDS barrel (55 mm shorter), wooden, black or folding stock, 10 and 20 round magazines, two flash hiders and a silencer, a bipod, a bayonet for looks, iron sights, and the POSP 3 to 9 times scope. Western sights, grips and lights still fit: a rail comes on top, or the handguard with rails.
- `GunPart.Folds`: legs that swing down when you lie down. The Harris bipod had that by name; the Dragunov's own, which needs no rail, has it too.
- Hands, set against the AK's arms and clips (`fpsvd.py`): the left hand 56 mm further forward on the long handguard, the right hand 30 mm up the grip (`RightUp`), the loading hand along with the magazine (`LoadFront` 38 mm, `HandUp` 35).
- Fixed after the run of .497, UNTESTED IN GAME since: the left hand stood beside the iron sights while aiming, and large beside the receiver late in the reload. Its shoulder comes forward for the long handguard (`PushArm`), and `GunKit.Bring` put it back to where it was from the hip even after the clip had moved it (`Unpush` now checks; the PKM had the same). And `HandUp` no longer lifts the hand while it pulls the bolt (`GunKitModel.AtMagazine`, all guns with `LoadFront`).
- Our choices: the PSO-1 and wood as it comes, the black one and the SVDS as further ready builds, and every number.

The enemy's marksmen (Nick, 1 Jan 2027, asked whether they should carry it on our maps: "yes"): where the AK goes to the enemy's riflemen (`EnemyGuns.cs`), an AI soldier of the other team whose main weapon is a loud gun for far away (the game's "far" distance or sniper role, 30 rounds at most, nothing that explodes) gets the Dragunov. Out of five: three in wood, one black, one SVDS, all with the PSO-1, one mesh per distance (`mid_` and `far_` pieces in svd.bin, a lighter PSO-1 too). It sits on the AK's prefab, so what steers the game's soldiers comes from the gun he had: how far away he opens fire (900 m at most), how steady he aims, when he stops. He sees as far as a sniper does (`Sight`). Our choice: a shot every 1.2 s at most, or as slow as the gun he had, because two bullets kill and the game fires quick guns as fast as they go. His gun sounds like the RECON LRR.

Model: `svd.py`, `expsvd.py`, then `fixfaces.py`. 5,500 to 12,100 triangles for a whole gun. No new colors: the wood is the AK's `bakelite`.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=73,74,75,76,77`. To check there: nothing of the RECON LRR left over and its sound there, both hands on the gun, the finger at the trigger, the magazine in the left hand, the bolt moving, the PSO-1 from the hip (it sits close to the eye) and its curve, post in the notch with the bayonet on (74), the POSP through all four zooms, the bipod folding down and the silencer (75), the folding stock and the Russian grip, light and laser (76), the Mark 5HD on the rail (77), and the outside view. Also once the AK with the PSO-1 (38): its Russian parts changed their mount. On our own map: the log's "[Guns] enemy ... svd:" lines (which gun it replaced, range, seconds a shot), a garrison's marksman near, at 15 m and far, his shots, sound and flash at the muzzle, that he still fires from far away, and that riflemen still get the AK.

## The RPD

Ninth of Nick's list, 1 Jan 2027. Like the AK and the Dragunov it has Russian parts as the default, and Picatinny ones fit too.

- It stands in for the M1 GARRET (prefab `Garand`), with the AK's hands, reload and sound: the same round, a bolt handle on the right, and the AK's magazine hand holds the drum from below.
- The small Russian things come from the AK (`GunSpec.Russian`, `GunSpec.Also` = "ak"): Kobra, 1P78, PSO-1, RK-1 grip, Klesh light, Perst laser.
- Its own pieces (`rpd.bin`, mount `RPD`): wooden or black handguard, the long barrel and the one cut in front of the gas block (Vietnam), wooden, black or folding stock, a drum of 100, a loose belt of 50, a soft bag of 200, a plain muzzle and the PBS-1 silencer, iron sights, its bipod. The bipod is a part, because the cut barrel has no room for it.
- Hands, set against the AK's arms and clips outside the game (`fprpd.py`): the left hand unmoved, the right hand 30 mm up the grip (`RightUp`), the loading hand 30 mm lower under the drum and the bag (`HandUp`; `LoadFront` of 1 mm only switches that on). The bolt handle sits 41 mm further forward than on the real one, where the game's hand pulls.
- `Heavy`: the squad's gunner may have it, the others don't get it by chance. The squad's gunner keeps the M249 by default.
- Our choices: the folding stock, the 200 round bag and the silencer, which the real one never had as issued, and every number.

Model: `rpd.py`, `exprpd.py`, then `fixfaces.py`. About 11,400 to 15,000 triangles for a whole gun. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=78,79,80,81,82`. To check there: nothing of the M1 GARRET left over and the AK's sound, no "ping" of an empty clip, both hands on the gun, the left hand under the drum while reloading, the hand on the bolt handle, post in the notch (78), the loose belt and the cut barrel (79), the 1P78 and the bag (80), the folding stock with the Russian grip, light and laser (81), the PSO-1 with the silencer (82), the bipod folding down, and the outside view.

## The Makarov

Eleventh of the list, 1 Jan 2027: "a pistol for the enemy, to match your M17" (our idea, Nick: "That sounds great").

- It stands in for the game's INGRESS 700 (prefab `Walther_ppk`), a small pistol of the same shape, and keeps that one's hands, sound and animations. The slide runs back 43 mm with every shot; that gun has no animation for a slide that stays open on an empty magazine.
- The INGRESS 700's slide and magazine are 0.8954 times the size of its body: `GunSpec.PartScale` puts ours back to full size. The model others see is a bigger one with the same zero: `Outside`. Its arms have one bone more than the other guns' (`Wrist`), so nothing here moves a hand (`LeftUp`, `RightUp`, `LoadFront` stay 0).
- Seat against the game's own arms and clips outside the game (`fppm.py`): `SeatY` -0.105, `SeatZ` 0.025, full size. Both hands close around the grip, and the loading hand reaches the magazine's floor.
- Its own pieces (`pm.bin`, mount `Makarov`): iron sights with three dots, a plain muzzle and a round silencer that hangs 2.4 mm low, a light and a light with laser clamped to the trigger guard (one piece, as on the Skorpion), 8 or 12 rounds (the PMM's magazine), the red-brown grip with the star, a black and a wooden one. From the pistol parts it takes the red dot (`PistolSlide`), on a plate in the rear sight's place. It has no rail and no thread of the M17's size.
- `OwnColors`: the brown of the grip is not in the shared list, which is full. So the magazine has no color slot and takes the gun's paint. `StockWord` and `SideWord`: the slots are called Grip and Light.
- Our choices: the gun it stands in for, the modern parts and every number.

The enemy's sidearm: on our own maps (`EnemyGuns.cs`) an AI soldier of the other team whose second gun is an ordinary pistol (single shots, loud, 5 to 30 rounds, nothing that explodes) gets the Makarov instead. Three of four have the brown grip, one the black. Nobody gets a pistol who had none, and silenced ones stay. A machine pistol (the game's AUTOMATICO) becomes our Skorpion, two in three with the wooden grip: `MachinePistol`, lighter copies in `expsk.py` (UNTESTED IN GAME). The game's soldiers draw it when their rifle is empty. One mesh per distance (`mid_`, `far_`), in the gun's own colors. He opens fire from as far away as before.

Model: `pm.py`, `exppm.py`, then `fixfaces.py`. 5,400 triangles as issued, 7,700 with everything on; the enemy's 1,700 and 130 further away.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=83,84,85,86`. To check there: nothing of the INGRESS 700 left over, both hands and the trigger finger, slide and magazine in full size and in line with the frame (also while the slide runs back and the magazine is out), three dots in line when aiming (83), the red dot in the middle and riding on the slide, the light (84), the silencer with the irons over it, the laser, the long magazine in the hand (85), the camouflage (86), and the outside view. On our own map: the log's "[Guns] enemy ... pm:" lines, an enemy with an empty rifle who draws it, its place in his hand near and far, flash at the muzzle.

## The M32

Thirteenth of the list, 1 Jan 2027, one of our ideas Nick said yes to: "six 40 mm shots, for when one under the barrel isn't enough".

- It stands in for the game's `Thumper` (single shot grenade launcher) and keeps its sound and its grenades (`RocketFrom`), but sits in the PATRIOT's hands (`Carrier`): the Thumper's are made for a gun that breaks open. `Also` = "m4" for the two M4 stocks, and the small shared things (RVG, AFG, laser, light, holographic sight, M68, T-2) fit its rails. Launchers and the bipod don't.
- Its own pieces (`m32.bin`, mount `M32`): two barrels (300 mm, and 200 mm like the M32A1), frame, cylinder, the M2A1 sight, three grenades, each lying in the cylinder, in the hand and in flight, and the empty case. The frame and the barrel are in every build, so they are pieces of the gun and not parts.
- Three grenades in the magazine slot, which is called Grenades here. The smoke one is the game's own smoke grenade with our model (`GunRocket.From`). Our choices:

| | Direct | Blast | Deadly for soldiers, hurt | Meant for |
|---|---|---|---|---|
| M433, dual purpose, standard | 350 | 180 to 7 m | 4 m, 9 m | soldiers, light vehicles |
| M406, fragments | 120 | 180 to 9 m | 6 m, 12 m | soldiers in the open |
| M713, smoke | 20 | none | none | a cloud where it lands |

- The sight (`ScopeModel.Floating("m2a1")`): the dot is for 100 m, the numbered lines for 50 and 150, the small dots for 75 and 125. Worked out from the speed and fall of the round, the same for all three.
- The cylinder turns 60 degrees after each shot, and what lies in it is what you have: loaded rounds, empty cases, open chambers (`GunKit.Cylinder`).
- The reload is our own, as on the RPG-7. `DrumLoad` (pure, tested) holds the moves, drawn first with `drumload.py`: the same numbers, change both. The front half turns up to the left, the empty cases fall, the left hand puts in one round for each that is missing and you still have, the cylinder turning on, and it closes. So the time depends on how many you load: 2.47 s for one, 0.62 s more for each, 5.57 s for six. Stopped halfway, nothing is loaded.
- Sound of the reload: the Thumper's, held at the middle until the last round is in, with the click of the M1 GARRET for each round.
- `GripDown`: without a grip below, the left hand goes up 22 mm to the frame.

Model: `m32.py`, `expm32.py`, then `fixfaces.py`; `fpm32.py` shows it in the game's hands at any moment of the reload. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=87,88,89`: a tank 100 m in front of you, one shot, loading two, one shot, loading all six. To check there: nothing of the PATRIOT or the Thumper left over (the PATRIOT's muzzle flash), both hands on the gun, the dot in the pane and the round on the tank, the lines of the sight, the cylinder turning after a shot, no jump at the start and the end of the reload (the log must not say "other hands than the game's"), the hand in the cylinder as it pushes, the sound and its pauses, the smoke (89), and the outside view.

## The PKM

Number 14 of Nick's queue, 1 Jan 2027: the enemy's counterpart to the M240B, heavier than the RPD. Yours to carry too.

- It stands in for the GREASER (prefab `Grease Gun`), with the AK's hands and reload and the HMG's sound.
- From the AK's file (`GunSpec.Russian`, `GunSpec.Also` = "ak"): Kobra, 1P78, PSO-1, RK-1 grip, Klesh light, Perst laser. Picatinny sights, grips, lights and lasers fit too.
- Its own pieces (`pkm.bin`, mount `PKM`): the standard barrel with a wooden or black carry handle, the Pecheneg's barrel, a short one; the 100 round box, a loose belt of 50, a big box of 200; wooden, black or folding stock; flash hider and silencer; iron sights. Every barrel has the bipod, which sits on the gas tube (`Legs`), so it isn't a part.
- The belt comes in from the right, as on the real one.
- Hands, set against the AK's arms and clips outside the game (`fppkm.py`): the left hand 50 mm further forward and 18 mm higher, on the block under the barrel (`HandBack`, `HandUp` in `PkmRails`; not raised on bare rails or a front grip), the right hand 30 mm up the grip, the loading hand 30 mm lower under the big box. The charging handle sits about 10 mm further forward than on the real one, where the game's hand pulls.
- `Heavy`: the squad's gunner may have it, the others don't get it by chance.
- Our choices: the short barrel, the folding stock, the silencer, the black version, and every number.

The enemy (`EnemyGuns.cs`, rules in `EnemyGunModel`, our maps only, single player): an AI soldier of the other team whose main weapon is a loud automatic gun with more than 60 rounds gets the PKM. No army brings the game's HMG by itself, so one in ten of those who would get the AK carries it too (our choice). Out of five: three in wood, one black, one Pecheneg with a Kobra, one mesh per distance (`mid_` and `far_` pieces in pkm.bin). He opens fire from no further and fires no faster than with the gun he had.

Model: `pkm.py`, `exppkm.py`, then `fixfaces.py`. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=90,91,92,93,94`. To check there: nothing of the GREASER left over and the HMG's sound, both hands on the gun, the left hand on the block and during the reload, the hand on the charging handle, post in the notch beside the carry handle (90), the Pecheneg barrel with the PSO-1 (91), the 1P78 and the loading hand under the big box (92), the loose belt in the air while reloading, the folding stock, grip, light and laser on the short barrel (93), the silencer at night (94), the bipod folding down, and the outside view. On our own map: the log's "[Guns] enemy ... pkm:" lines (which gun it replaced, range, seconds a shot), how many carry it, and how hard they hit you: two bullets kill at 650 a minute.

## The Mk 18

Number 21 of the list (our suggestion, approved by Nick on 1 Jan 2027): a very short M4 for close fighting.

- It stands in for the JOLT-20-S (prefab `Ingram M10`), on the PATRIOT's hands and with its sound (`SoundFrom`): the JOLT itself is a silenced gun. The seat is the M4's.
- It takes every attachment of the M4. Its own pieces (`mk18.bin`, mount `Mk 18`): the 10.3 inch barrel with its low gas block, the long handguard with four rails in tan or black, a folding front sight for it, the wide stock with a battery tube on each side, and a tan silencer that locks onto the flash hider.
- The first version ("10.3 inch, first version") is the M4's short barrel, handguard and sight tower, straight from `m4.bin`. The M4 keeps its own short barrel; this gun is the one made for it.
- `front_iron` is in both files, at another place on each: a gun's own file is searched first.
- The tan handguard and silencer are `tan2`, which a paint doesn't cover, so they stay tan; the black handguard takes the paint.
- Our choices: the tan handguard, the EXPS3 and a black PMAG as it comes, and the numbers marked so below. Quicker to raise and tighter from the hip than the M4, weaker and less accurate far away.

Model: `mk18.py`, `expmk.py`, then `fixfaces.py`; pictures `picsmk.py`, `sheetmk.py`. About 14,300 triangles for a whole gun. No new colors. Shapes from photos, no logos.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=95,96,97`. To check there: nothing of the JOLT-20-S left over, the PATRIOT's sound and not the silenced one, the left hand on the long handguard, post in the ring over the folding sights and the tan silencer clear of the handguard (96), the launcher with the laser beside its sight on the short front (97), the wide stock from the hip, and the outside view.

## The AS Val

Number 22 of the list (our suggestion, approved by Nick on 1 Jan 2027: "a Russian rifle with a built-in silencer, good for stealth on either side").

- It stands in for the QUICKSILVER (prefab `Quicksilver`), a silenced gun, and has that one's sound. The hands and the reload are the AK's: same way of loading, handle on the right. Both hands sit a little higher, the left one further back on the short handguard (`RightUp`, `LeftUp`, `GunRails.HandBack`).
- One gun, two faces: with the folding stock it is the AS Val, with the open wooden stock, the PSO-1 and ten rounds the VSS, its sister for marksmen ("VSS Vintorez" among the ready builds).
- Russian attachments first: Kobra, 1P78, PSO-1, RK-1 grip, Klesh light and Perst laser straight from `ak.bin`. Grip, light and laser bring the newer metal handguard with rails; western sights bring a rail on top.
- The silencer never comes off (the only muzzle is "Built-in silencer", the barrel is `Quiet`). `GunSpec.Silent`: never loud, no muzzle flash (`GunKit.Hush`), and its numbers are a silenced gun's already, so `SilencerModel` takes nothing off them.
- The switch for the squad's silencers no longer counts a silencer that is part of a gun (`Silencers.AnyOn`). With an AS Val or an MP5SD in your hands it always read "on", so you couldn't turn the squad's on.
- The enemy (`EnemyGuns.cs`, our maps only, single player): an AI soldier of the other team whose main weapon is a silenced automatic gets it, two plain ones, a black stock and a VSS with its scope in turns (`mid_` and `far_` pieces in val.bin). He stays as hard to hear as he was, opens fire from no further and fires no faster than with the gun he had.
- Our choices: the gun it replaces, all numbers marked so below, 850 a minute, the enemy's share.

Model: `val.py`, `expval.py`, then `fixfaces.py`; pictures `picsval.py`, `sheetval.py`, hands `fpval.py`; `val_apply.py <first GUNLAB number>` puts code, tests and docs on a newer tip. About 7,800 triangles plain, 11,700 with everything on it. No new colors. Shapes from photos, no logos.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=98,99,100,101`. To check there: nothing of the QUICKSILVER or the AK left over, the silenced sound and no flash, the left hand on the short handguard and on the magazine while reloading (10, 20 and 30 rounds), the right hand on the grip and through the VSS stock, the charging handle, post in the notch (98), the PSO-1 from the hip and aiming (99), grip, light and laser (100), the outside view, and whether the squad's silencer switch turns on with it in your hands. On our own map: the log's "[Guns] enemy ... val:" lines.

## The SCAR-H, and guns with a place of their own

Number 23 of the list (our suggestion, approved by Nick on 1 Jan 2027): a battle rifle that hits harder than the M4, with 20 rounds instead of 30.

The game's rifles had run out, so this is the first gun that stands in for none. It has **its own place in the weapon list** (`OwnPlaces.cs`). How a new gun gets one:

1. In its `GunSpec`: `Prefab = OwnPrefab + "<Name>"` (the same as `Name`), `Always = true`, `Carrier` = the game's gun whose hands it borrows, `SoundFrom` = a game gun to sound like (needed: there is no game gun behind it). `Tag` = its group in the lists (`ASSAULT`; a shotgun takes `CLOSE QUARTERS`).
2. Nothing else. `OwnPlaces` reads the specs and adds an entry to the game's built-in weapons before the game numbers them (`WeaponManager.Awake`), with a switched-off copy of the Carrier's prefab under the new name. `GunKit.SpecOf`, `EntryOf`, the pickers, presets and squad screen know it by that name like any other of our guns.

What follows from it, read in the game's code (EA41):

- Built-in weapons survive a reload of the Workshop mods (`ClearContentModWeapons` starts from them), and saved loadouts find it by the number made from its name. Don't rename one later: saved loadouts and presets would lose it.
- No army has it and the game's soldiers never choose it (`isAvailableByDefault`, `usableByAi` are off). To let the enemy carry one, go through `EnemyGuns`, as for the AK and the PKM.
- With our guns off (setting, co-op) it is hidden, because nothing of the game's lies behind it. In co-op both players need the same build, as before: the list of installed content (`ContentPrint`) has one more weapon.
- Guns that already stand in for a game gun stay as they are.

The rifle itself:

- On the PATRIOT's hands, with the M4's seat; the second weapons come from the PATRIOT GL as always. `SecondEnd` is 18 mm further forward than on the M4, so the launchers clear the wide magazine well. The sound is the SUPERNOVA's.
- It takes every rail attachment. Its own pieces (`scar.bin`, mount `SCAR-H`): three barrels (13, 16 and 20 inch), flash hider, brake and a thick 7.62 silencer, 20 and 10 rounds, the folding stock pulled out or in, a fixed marksman stock, and its own folding sights, front and rear in one piece (`rear_up`, `rear_down`).
- It comes in its own sand colors (`OwnPaint`), every paint covers them.
- Our choices: the ACOG as it comes, and the numbers marked so below. Two hits to about 350 m. It kicks twice as hard as the M4, so in full auto it climbs.

Model: `scar.py`, `expsc.py`, then `fixfaces.py`; pictures `picssc.py`, `sheetsc.py`; the code came in with `sc_apply.py`. 12,600 to 14,500 triangles for a whole gun. No new colors. Shapes from photos, no logos.

Status: ran in the gun lab with 0.85.20.510 (docs/weapons/tests/scar-0.85.20.510.txt in the project files): its place in the list, both restarts, hands, reload, sights, launcher, silencer and outside view are right. `GUNLAB=102,103,104,105,106`.

- Changed since, UNTESTED IN GAME: the Mark 5HD covered a third of the screen's width from the hip (104). On every gun but the M107, which already makes room for it (`RestsForScope`), it and the ATACR are now held 70 mm further away and 20 mm lower while you don't aim (`RestZ`, `RestY`). In a render with the game's arms it covers about a fifth.
- As meant: the PEQ-15 and the flashlight keep their own colors under every paint and on every gun, so the box stays tan on the black one (106). The bipod hangs below the handguard, behind the rifle and the left arm as seen from your eye, so only others see it (104). The lab's "not seen: Reloaded grip" is right: from the hip the grip is below the picture.

## The Saiga-12

Number 24 of the list (our suggestion, Nick on 1 Jan 2027: "Yes that sounds good"): the enemy's answer to the Mossberg, a 12 gauge shotgun on the AK's action with a magazine.

- It has its own place in the weapon list, under CLOSE QUARTERS, as the SCAR-H does (`OwnPlaces.cs`, above), with the AK's hands and reload and the 76 EAGLE's shot. `LoadsItself`: without the sound of its pump.
- The shape is the one Russia's police and army use (18.5 KS-K, "version 030"), measured on a side photo. It shares the AK-74M's receiver shape, grip, trigger, stocks, handguard and sights, as the real one does. Our grip sits where the AK's does, 14 mm further forward than on the real one, so that the game's hands fit.
- From the AK's file (`GunSpec.Russian`, `GunSpec.Also` = "ak"): Kobra, 1P78, RK-1 grip, Klesh light, Perst laser. The rail on the cover is part of the gun, so EXPS3, CompM4 and Micro T-2 go straight on it. Left out: every stronger scope, the magnifier, launchers, bipod.
- Its own pieces (`saiga.bin`, mount `Saiga-12`): short barrel in black or wood, the hunters' long barrel and long forend in black or wood; flash hider, choke, big brake, silencer; 5, 8 and 10 shells and a drum of 20; black, wooden, folding and sliding stock; iron sights.
- The magazine lies further forward than the AK's and its well reaches lower, so the left hand follows while loading (`LoadFront` 20 mm, `HandUp` of each magazine; the drum is held from below).
- Against the Mossberg: 22 damage a pellet instead of 25 and a little wider, but about 220 shots a minute instead of 85, and a whole magazine at once.
- Our choices: every part beside the real ones named here, and every number.

The enemy (`EnemyGuns.cs`, rules in `EnemyGunModel`, our maps only, single player): an AI soldier of the other team with a shotgun gets it, and one in ten of those who would get the AK. Out of four: two black, one wood, one with the steel stock and the drum. He opens fire from 60 m at most, so he comes closer than the others, and fires at most every 0.9 s.

Model: `saiga.py`, `expsg.py`, then `fixfaces.py`; pictures `picssg.py`, `sheetsg.py`, hands `fpsg.py`; `saiga_apply.py` puts code, tests and docs on a newer tip. About 8,000 triangles plain; the enemy's 2,600 and 160 further away. No new colors. No logos.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=107,108,109,110`. To check there: its place in the loadout's list and after a restart, nothing of the AK left over, the shot without a pump, one shot a pull, post in the notch (107), the Kobra and the drum in the left hand while loading, grip, light and laser (108), the long wooden one (109), the silencer and the EXPS3 on the built-in rail (110), the left hand on the magazine, the charging handle, how nine pellets scatter, and the outside view. The empties that fly out are still the AK's brass. On our own map: the log's "[Guns] enemy ... saiga:" lines, whether he comes close enough to shoot, and how hard he hits you.

## The RPO-A Shmel

Number 13 of the last list (Nick, 2 Jan 2027: all thirteen; on its pictures: "This all looks great"): the enemy's rocket against buildings.

- The tube: 920 mm, 93 mm bore, 11 kg, 125 m/s, good to about 200 m, sold in pairs and thrown away after the shot. Measured on photos and videos, no logos, no real markings.
- It has a place of its own in the weapon list, under ANTI ARMOR (`OwnPlaces.cs`), on the DAGGER's hands, rocket and sound, as the AT4 has them. So you can take it too: one rocket and one more tube, sights set for 100 m, red dots on a rail beside the tube.
- Against buildings: `GunRocket.Wrecks`. Effects, blast and the houses of our maps tell a missile from a rocket by the name of the weapon (`FxRecipes.WeaponKind`), so `GunKit.Own` names it "Reloaded RPO-A Shmel missile". It breaks the wall 5.5 to 7 m wide instead of 2 to 2.6 m, and kills AI soldiers up to 7 m away, through the new hole too. You and your squad get the game's own damage from it (240 in the middle, nothing at 9 m).
- Against armor it is weak: four for a tank where the AT4 needs two.

The enemy (`EnemyShmel.cs`, rules in `ShmelModel.cs`, our maps only, single player): one in eight of his launchers, about four a mission, never one of the Iglas. The game uses launchers against vehicles only, so the rest is ours:

- He begins when he is alerted, has just seen you or one of your squad on foot under a roof, 30 to 220 m away, and none of his own people are within 13 m of you.
- Your way out: the moment he takes it up, the radio says "Rocket aimed at your building! Get out of there!" and he is marked. He stands still and aims for at least 5 s. Step out from under the roof, or kill him, and no shot comes. After 16 s without seeing you, or 22 s in all, he gives up.
- He fires only when he points at you within a few metres and the first thing in the rocket's way is the building you are in, not a hill or his own cover.
- One of them at a time. After a shot all of them wait 35 s, after one that didn't come 12 s. Without the warning he never fires it at people on foot. Against vehicles he uses it as any other launcher.
- Log: "[Shmel]", with the reason when he puts it away. An error switches this off until the game restarts.
- Our choices: every number here but the real ones above.

Model: `shmel.py`, `expsh.py`, then `fixfaces.py`; renders `looksh.py`, hands `fpsh.py`. 8,026 triangles; the enemy's 2,956 and 274 further away.

Status: Implemented, Built, Automated-test verified (rules, model file, numbers). UNTESTED IN GAME. `GUNLAB=111,112` (yours, at a tank 100 m away) and `GUNLAB=shmel-house` on one of our own maps (you leave the building: no shot; you stay: a shot after 5 s at least). To check there: hands on both grips, post in the ring, the tube thrown away, how wide the hole in the wall is, what the blast takes from you inside, whether the radio line comes in time, and whether he really aims at the wall.

## Empty cases

`CaseModel.cs` (pure, tested) says what each gun fires and builds the case in real size: brass, lacquered steel for the Russian ones, red plastic for the shotguns. `Cases.cs` hangs it on the game's particles. A new gun needs a line in `CaseModel` (the tests say so). Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME.

## The M24, and a bolt worked by hand

One of the last thirteen items (our suggestion, Nick on 2 Jan 2027: "Actually let's do all thirteen"): the Army's bolt-action sniper rifle, between the M21 and the Barrett.

- It has its own place in the weapon list, under MARKSMAN, as the SCAR-H does (`OwnPlaces.cs`, above), with the PATRIOT's hands and reload and the SL-DEFENDER's shot, whose sound has a bolt in it 0.8 s later.
- `GunSpec.Bolt`, `BoltWork` (pure, tested), `GunKit.Worked`: after every shot the right hand leaves the grip, turns the bolt up, draws it back, pushes it home, turns it down and goes back, 1.66 s in all, so no more than 36 shots a minute. The empty case flies out when the bolt opens, not with the shot. From the hip the gun comes up a little and leans over so that you see it; while you aim it stays still.
- After the last round the bolt stays open. The left hand changes the magazine as the PATRIOT's does, then holds the gun while the right hand closes the bolt. With a round still in the barrel the bolt stays as it is, and the reload takes 78% of the time.
- Only in your own hands. Others see you and your squadmates holding it with the bolt closed.
- Shared attachments: every sight that fits a rail, the Harris bipod, laser and light. Left out: launchers, the M26 and the grips below. Rails on top and on the forend are only there with something on them.
- Its own pieces (`m24.bin`, mount `M24`): 24 and 20 inch barrel, bare muzzle, brake, silencer, 5 and 10 rounds, the M24's and the M24A2's stock, target sights (a front one for each barrel: `GunRails.RearUp`).
- Differences from the real one, on purpose: the early M24's five rounds sit in a magazine that stays in the gun. Ours comes out, like the M24A2's, because the game's reload changes a magazine. The sights' line lies 65 mm over the bore, as high as our scopes' mounts are.
- Our choices: the 20 inch barrel, the brake on the older stock, and every number below that is not the rifle's own.

Model: `m24.py`, `expm24.py`, then `fixfaces.py`; pictures `picsm24.py`, `sheetm24.py`; hands `fpm24.py` (any moment of the bolt), `grabm24.py`, `magm24.py` (reload), `boltm24.py`; `m24_apply.py` and `m24_apply2.py` put code and tests on a newer tip. About 9,000 triangles with the M3A. No new colors. No logos.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=113,114,115`. To check there: its place in the list and after a restart, the hand on the knob through the whole turn (`-m1-bolt-`), the bolt open after the last round (`-m2-last-`) and closed by the reload (`-m3-empty-`, `-m4-closed`), nothing left turned or lifted afterwards, no end of a sleeve in the picture, the sound of the bolt beside its movement, one case for each shot and only when the bolt opens, the left hand under the short and the long magazine, the post in the hole (112), the long scope from the hip and the silencer's length (113), and that a shot does nothing to an armored vehicle.

## The crossbow

Our suggestion, Nick on 2 Jan 2027: "Let's do all of them". A short compound crossbow for quiet kills, with a place of its own in the weapon list under MARKSMAN.

- `GunSpec.Bow` (the distance its sights are set for) makes a gun a crossbow. The PATRIOT's hands, one bolt at a time.
- Cocking and loading: `BowLoad` (pure, tested), `GunKit.Bow`. The gun comes up and leans to the left, the right hand pushes the slide to the string and draws it back, the left hand brings a bolt and pushes it in, 3.2 s. Others always see it cocked. Cocked, limbs and strings are still pieces; from the shot until it is cocked again, limbs that turn and strings stretched between them take their place (`BowModel.String`).
- Quiet: `Silent` as the AS Val (never loud, no flash), its own two sounds, computed in `BowModel`, no flame or gas, and no "under fire" for soldiers a bolt passes, unless within 1.2 m (bullets: the game's 5 m). Those who see a man fall still raise the alarm.
- Bolts (`Bolts.cs`): slow, so they fall a lot. They leave a little upward and meet the line of sight at 30 m; its own 3x scope has a line each for 50, 70 and 90 m (for broadheads). They stay in walls, ground and bodies and go along with the body. On a vehicle they break. Walk up to one (1.7 m) and it is back in your quiver, never more than you came with. The last 40 stay.
- Broadheads: 200 damage, so that a hit in a leg, which counts half, still kills up to 60 m. Light bolts: 130, one hit in the body up to about 100 m, 15% faster, 18 spare instead of 12, loaded 8% sooner. To a vehicle both are small arms.
- Shared attachments: holographic sight, red dots, grips, flashlight, the M4's stocks. Left out: the laser, whose box would stand in the string's way, launchers, bipod, other scopes.
- All of it is our choice: shape and sizes follow a TenPoint Titan 400 (33 inches long, 12 inch stroke, 400 feet a second) and pictures of a Junxing Drakon and a CenterPoint AT400. No logos.

Model: `xbow.py`, `expxb.py`, then `fixfaces.py`; pictures `picsxb.py`, `sheetxb.py`; hands at any moment `fpxb.py` with `bowload.py`, the same numbers as `BowLoad`; `xbow_apply.py` and `xbow_apply2.py` put code and tests on a newer tip. About 12,500 triangles. No new colors.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=118,119,120` once the M72 LAW has 116 and 117 (without it 116 to 118). To check there: its place in the list and after a restart, hands and string through the reload (`-m2-loading-`), nothing left turned afterwards (`-m3-loaded`), the string after the shot, where the bolt comes down at 30, 50 and 70 m beside the scope's lines, a bolt in a fallen soldier (`-m5-hit`), picking it up, the two sounds, and that soldiers beside him don't notice.

## Our guns' own numbers

Nick, 30 Dec 2026: our guns must not depend on the game's or a mod's, so they have their own stats. Sounds stay borrowed until Nick's sound library comes. `GunSpec.Shots` holds them, `GunKit.Own` puts them on the gun, the parts change them after that (`Numbers`). The round is a copy of the game's (`Round`), so no other gun's shots change. The weapon list and the workbench read the same numbers. The player's gun has them, and since 0.85.20.260 the guns of squadmates you chose on the squad screen (`GunKit.DressMate`, their looks too); the enemy on our own maps has the AK's. Every other soldier carries the game's own.

| | M4A1 | was (PATRIOT) | M21 | was (SIGNAL DMR) | M249 | M17 | AK-74 | M107 | MP5 | Skorpion | Mossberg 590A1 | AT4 | RPG-7 | M240B | M16A4 | Dragunov SVD | RPD | Makarov | M32 | PKM | Mk 18 | AS Val | SCAR-H | Saiga-12 | RPO-A Shmel | M24 | Crossbow |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Damage (soldiers have 100) | 34 | 32 | 60 | 38 | 34 | 28 | 34 | 150 | 28 | 24 | 25 a pellet, 9 pellets | 2,000 direct, blast 300 | 1,500 direct, blast 300; the other rockets above | 52 | 34 | 64 | 42 | 26 | 350 direct, blast 180; the other grenades above | 52 | 34 | 42 | 54 | 22 a pellet, 9 pellets | 900 direct, blast 240 over 9 m | 110 | 200, light bolts 130 |
| Hits to kill | 3, from about 170 m 4 | 4 | 2, from about 630 m 3 | 3 | 3, from about 220 m 4 | 4, past 40 m 5 to 8 | 3, from about 170 m 4 | 1, past about 1,600 m 2 | 4, from about 80 m 5, at 200 m 8 | 5, from about 55 m 6, at 120 m 9 | 4 pellets up to 15 m, 6 at 30 m, 8 at 50 m | 1 near the blast | 1 near the blast | 2, from about 380 m 3 | 3, from about 220 m 4 | 2, from about 740 m 3 | 3, from about 460 m 4 | 4, past 25 m 5 to 8 | 1 near the blast | 2, from about 380 m 3 | 3, from about 115 m 4 | 3, from about 150 m 4, at 300 m 5 | 2, from about 350 m 3 | 5 pellets up to 15 m, 6 at 30 m, 9 at 50 m | 1 near the blast | 1, from about 480 m 2 | 1, light bolts past about 100 m 2 |
| Full damage up to | 150 m, 60% at 500 m | 200 m, 75% at 400 m | 300 m, 70% at 900 m | 150 m, 75% at 300 m | 200 m, 60% at 700 m | 25 m, 50% at 100 m | 150 m, 60% at 500 m | 600 m, 60% at 1,800 m | 50 m, 50% at 200 m | 25 m, 50% at 120 m | 15 m, 25% at 70 m | any distance | any distance | 300 m, 65% at 1,000 m | 200 m, 60% at 600 m | 300 m, 70% at 900 m | 200 m, 60% at 700 m | 20 m, 50% at 90 m | any distance | 300 m, 65% at 1,000 m | 100 m, 55% at 400 m | 50 m, 50% at 300 m | 250 m, 62% at 800 m | 15 m, 25% at 70 m | any distance | 300 m, 65% at 1,000 m | 60 m, 50% at 150 m |
| Bullet speed | 910 m/s | 400 | 853 m/s | 450 | 915 m/s | 365 m/s | 900 m/s, AKS-74U 738 | 853 m/s, short barrel 793 | 400 m/s, SD 288, K 376 | 320 m/s | 400 m/s | 290 m/s | 220 m/s, heavy rockets 176 | 853 m/s, short barrel 810 | 948 m/s | 830 m/s, SVDS 810 | 735 m/s, cut barrel 676 | 315 m/s | 76 m/s | 825 m/s, short barrel 792 | 788 m/s | 295 m/s | 750 m/s, short barrel 740, long 789 | 400 m/s | 125 m/s | 790 m/s, short barrel 762 | 116 m/s, light bolts 133 |
| Rate of fire | 800 a minute | 571 | 400 at most, one per pull | 429 | 800 a minute | 450 at most, one per pull | 650 a minute | 120 at most, one per pull | 800 a minute | 850 a minute | 85 at most, one per pull | one a tube | one, then the reload | 650 a minute | 800 a minute, bursts of three or one per pull | 300 at most, one per pull | 650 a minute | 450 at most, one per pull | 120 at most, one per pull | 650 a minute | 850 a minute | 850 a minute | 600 a minute | 220 at most, one per pull | one a tube | 36 at most, the bolt is worked by hand | one, then the reload |
| Rounds | 30 + 180 | 30 + 210 | 20 + 100 | 22 + 154 | 200 + 400 | 17 + 51 | 30 + 180 | 10 + 40 | 30 + 180 | 20 + 120 | 9 + 27, short tube 6 | 1 + 2 | 1 + 3 | 100 + 300; belt 50, can 200 | 30 + 180 | 10 + 60, long magazine 20 | 100 + 300; belt 50, bag 200 | 8 + 40, long magazine 12 | 6 + 18 | 100 + 300; belt 50, big box 200 | 30 + 180 | 20 + 160; 10 or 30 | 20 + 120; short magazine 10 | 8 + 40; 5, 10 or drum 20 | 1 + 1 | 5 + 40, long magazine 10 | 1 + 12, light bolts 18 |
| Reload | 2.6 s | 3.0 | 2.9 s | 2.8 | 5.5 s | 1.7 s | 2.5 s | 4 s | 2.3 s | 2.0 s | 0.6 s a shell | 3.2 s | 4.5 s | 5.5 s, belt 4.1, can 6.6 | 2.6 s | 2.7 s | 4.8 s, belt 3.6, bag 5.8 | 1.6 s | 2.5 s for one, 5.6 s for six | 5.3 s, belt 4.0, big box 6.4 | 2.5 s | 2.4 s | 2.7 s | 2.8 s, drum 3.9 | 3.6 s | 3.8 s, 3.0 with a round in the barrel | 3.2 s, light bolts 2.9 |
| Time to raise | 0.8 s | 1.0 | 1.0 s | 0.8 | 1.4 s | 0.35 s | 0.8 s | 1.6 s, with the Mark 5HD 1.95 | 0.55 s | 0.4 s | 0.8 s | 1 s | 1 s, with irons 0.9 | 1.7 s, with the PAS-13 2.0 | 0.95 s | 0.95 s, with the PSO-1 1.1, the POSP 1.2 | 1.2 s | 0.3 s | 1.1 s, short barrel 0.95 | 1.5 s, big box 1.75 | 0.6 s | 0.65 s | 0.95 s | 0.8 s, drum 1.05 | 1.1 s | 1.3 s with the M3A | 1.0 s with its scope |
| Kick | 0.17 | 0.18 | 0.7 | 0.35 | 0.13, about a fifth of that lying down | 0.3 | 0.2 | 1, about a quarter of that lying down | 0.1 | 0.1 | 2.6 | 1.2 | 1 | 0.24, about a fifth of that lying down | 0.15 | 0.75 | 0.19, about a fifth of that lying down on its bipod | 0.27 | 1.8 | 0.25, about a third of that lying down | 0.19, with its own stock 0.18 | 0.17, VSS stock 0.15 | 0.34 | 2 | 1.3 | 0.85, about a third of that lying down | 0.22 |
| First shot's scatter | 0.001 | 0.002 | 0.0003 | 0.001 | 0.0015 | 0.003 | 0.0014 | 0.0002 | 0.0018 | 0.0028 | 0.014, each pellet | 0.001 | 0.0015 | 0.0013 | 0.0007 | 0.0004 | 0.0016 | 0.0034 | 0.003 | 0.0015 | 0.0016 | 0.0012 | 0.0007 | 0.016, each pellet | 0.0015 | 0.00015 | 0.0008 |

Real ones (Wikipedia, 30 Dec 2026): M4 910 m/s with M855A1, 700 to 970 rounds a minute, 500 m on a point target, seven magazines carried (one in the gun). M21 853 m/s, 900 m with its scope, 20 rounds. M249 (1 Jan 2027) 915 m/s, 750 to 850 rounds a minute, belts of 200 or 100, 700 m on a point target. M17 (Wikipedia, 1 Jan 2027) 365 m/s, 17 or 21 rounds, effective to 25 m. M107 (Wikipedia, 1 Jan 2027) 853 m/s, 1,800 m, 10 rounds, 29 or 20 inch barrel. MP5 (Wikipedia, 1 Jan 2027) 400 m/s, 800 rounds a minute, 15 or 30 rounds, effective to 200 m. Skorpion (Wikipedia, 1 Jan 2027) 320 m/s, 850 rounds a minute, 10 or 20 rounds, effective to 50 to 150 m. AT4 (Wikipedia, 1 Jan 2027): 84 mm, 290 m/s, 102 cm long, 6.7 kg. RPG-7 (Wikipedia, 1 Jan 2027): 40 mm tube, 95 cm long; its speeds here are our choice. M240B (Wikipedia, 1 Jan 2027): 853 m/s, 550 to 650 rounds a minute, 12.5 kg, effective to 800 m from its bipod; the M240L's barrel is 102 mm shorter. Dragunov (Wikipedia, 1 Jan 2027): 830 m/s, 10 rounds, 1,225 mm long with a 620 mm barrel, effective to 800 m with its scope; SVDS 810 m/s, 565 mm barrel. Makarov (weaponsystems.net and modernfirearms.net, 1 Jan 2027): 315 m/s, 8 rounds (PMM 12), 161 mm long with a 93.5 mm barrel, 730 g, effective to about 25 m. RPD (modernfirearms.net, 1 Jan 2027): 735 m/s, 650 rounds a minute, 1,037 mm long with a 520 mm barrel, 7.4 kg, effective to about 800 m. PKM: measured on drawings about 1,192 mm long; 825 m/s, 645 mm barrel, 650 rounds a minute and 7.5 kg from memory, not confirmed on a page. Pecheneg (Wikipedia, 1 Jan 2027): 1,200 mm, 658 mm barrel, 8.2 kg, 600 to 800 rounds a minute. M32 (from memory, not looked up): 40 mm low velocity grenades at 76 m/s, six shots. Mk 18 (Wikipedia, 1 Jan 2027): 788 m/s, 700 to 950 rounds a minute, 262 mm barrel, 762 mm long, effective to 300 m. AS Val (Wikipedia, 1 Jan 2027): 280 to 310 m/s, 800 to 900 rounds a minute, 10, 20 or 30 rounds, 875 mm long with a 200 mm barrel, 2.5 kg, effective to 400 m by day; VSS 894 mm, 2.6 kg. SCAR-H (weaponsystems.net, 1 Jan 2027): 740, 750 and 789 m/s from barrels of 330, 406 and 508 mm, 550 to 650 rounds a minute, 20 rounds, 969 mm long with the stock pulled out, effective to about 300 to 500 m and more. M16A4 (from memory, not looked up): 948 m/s, 20 inch barrel, 1 m long, single shots and bursts of three. Mossberg 590A1: 41 inches long, 20, 18.5 or 14 inch barrel, 8 or 5 shells in the tube and one in the barrel; 00 buckshot holds 9 pellets and leaves the barrel at about 400 m/s. Saiga-12 (Wikipedia, 1 Jan 2027): 430 or 580 mm barrel, 910 to 1,145 mm long, 3.5 kg, magazines of 5, 8 or 10 and drums of 12 or 20 shells, about 200 aimed shots a minute, effective to 70 m. M24 (Wikipedia, 2 Jan 2027): 610 mm barrel, 1,092 mm long, 5.4 kg, 790 m/s with M118LR, effective to 800 m, 5 rounds. Damage, kick, scatter and times are our choices, tuned against the game's rifles (AK 35, RFB 60, Garand 101 damage). A shorter or longer barrel changes the bullet's speed.

The game looks once a frame whether the next shot is due and counts on from there, so every gun fires a little slower than its number. Ours count on from when the shot was due (`Patches.Shot`). A silencer takes damage past 40 m (`SilencerModel`); the workbench shows it as "Damage at 100 m".

## Scopes

Nick, 30 Dec 2026: "the sniper scope when you zoom in looks kind of trash and skips for a second, and there's no way to zoom in or out from what I can tell. It would also be awesome to have different types of long range scopes. Like fixed and variable length and then super long distance."

| File | What |
| --- | --- |
| `ScopeModel.cs` | the picture in the lens, the marks, the zoom ring (pure, `tests/ScopeTests.cs`) |
| `Scopes.cs` | puts it on the screen, reads the controls, sets the camera. Any weapon can use it: make a `ScopeView`, `Scopes.Add` it |
| `tools/scope_preview.py` | pictures of every scope without the game |

What was wrong: the game blacks out for 0.2 s when a scope comes up, moves the camera's angle only with the physics steps, starts from no zoom again at every change, and hangs the picture on the swaying gun. The controller had no zoom button at all, the keyboard only the game's own scope keys.

Now: the view opens from its middle in 0.16 s, the zoom glides, and shots go exactly where the middle points. D-pad up and down zoom (hold to keep turning), or the mouse wheel, or the game's scope keys. A scope stays at the zoom you left it at until the game restarts. While you look through a variable scope, D-pad up is not fire mode or the soldier wheel and D-pad down not binoculars or prone.

| Scope | Zoom | Marks |
| --- | --- | --- |
| ACOG | 4, fixed | red arrow |
| M3A (Leupold Mark 4 of the M24) | 10, fixed | dots |
| Crossbow | 3, fixed | lit dot for 30 m, lines with numbers for 50, 70 and 90 m |
| Variable | 1.5 to 6 | lit ring and dot |
| ART | 3 to 9 | plain cross, heavy posts |
| Mark 5HD | 5 to 25 | numbered marks, wind dots |
| ATACR | 7 to 35 | the same, finer, lit middle |
| M145 (M240B) | 3.4, fixed | lit dot in a broken ring, a mark every 5 mils to the sides |
| PSO-1 (AK-74, Dragunov, RPD, PKM) | 4, fixed | arrows, side marks, the distance curve |
| POSP (Dragunov) | 3 to 9 | the PSO-1's |
| AN/PAS-13 (M240B) | 3.3 or 10 | heat picture, white cross with a mark every 10 or 5 mils |

The marks are real mils at every zoom: 1 mil is 10 cm at 100 m and 1 m at 1000 m. The numbers count mils, and how many show follows the zoom. The scopes are models of our own from photos, no logos. Handling numbers (how much slower to raise) are our choices.

Status 0.85.20.262: Built, Automated-test verified. Untested in game. `GUNLAB=17,18,19`.

0.85.20.402 (Nick, 1 Jan 2027, desktop: "some of the scopes have graphical issues"): background showed between the glass and its rim. On the SpecterDR, the ACOG and the magnifier the glass had fewer sides than the rim; on the M3A, Mark 5HD and ATACR it was smaller than the rim all the way around. The glass now starts on the very corners of its rim: give a new scope's glass the same number of sides and the same first radius, then run `python3 tools/scope_leaks.py assets/weapons/attachments.bin` (all numbers 0). .404 ran in the separate copy on 1 Jan 2027: the rims are closed in the game.

0.85.20.405: the SpecterDR's front bell and eyepiece were open where they meet the body (seen in the .404 test, in the model since .310), and 17 small ribs and marks on the long scopes' knobs were inside out. `fixfaces.py` now also turns every closed piece with a negative volume. Model check only, untested in game.

## Red dots, holographic sight, magnifier

Nick, 30 Dec 2026: "Can you also give the same treatment you did to the sniper scopes to the other optics as well?"

- Every sight of our guns now comes closer frame by frame with a soft start and end (`ScopeView.Open`), not in the steps of the game's physics.
- The dot or ring is drawn for the size of your screen (`ScopeModel.Floating`), sharp at any resolution. It aims at a point some metres ahead of the gun, so it stays on the target when the gun sways, but lies on the glass: it shows over the front sight, never behind it. The dots are a little and the ring twice their real size, or a 720 line screen could not show them.
- The mark covers what is behind it (0.85.20.361). The game's own material only adds light: tried on 31 Dec 2026, the dot vanished before a bright sky. `ScopeModel.OnGlass` cuts it off at the edge of the pane, which the game's material did by itself.
- The glass has a light tint, a dark rim and a hint of sky on its coating (`ScopeModel.Glass`).
- New: Micro T-2 (small red dot), EXPS3 with a 5× magnifier, SpecterDR (1.5× or 4×, one lever). The zoom controls are those of the scopes: while you aim over the EXPS3, zooming in swings the magnifier behind it, zooming out swings it away.
- Iron sights keep their look, they only got the smooth zoom.

- The M2A1 of the M32 has marks for the distance, see "The M32".

Preview pictures: project files docs/weapons/optics-1. Status 0.85.20.310: Built, Automated-test verified. Untested in game. `GUNLAB=0,2,20,21,22,23`.

## The Stinger

Nick, 1 Jan 2027, on putting our finished model on the game's HYDRA and keeping its lock-on and missile: "Yeah go for it". Nick approved the look.

- Only a skin (`Stinger.cs`, `StingerModel.cs`, `assets/weapons/stinger.bin`, `assets/art/stinger.png`): the mesh of the game's launcher, its name and its picture. Lock, tones, the sight's picture, missile, numbers, reload and which armies have it are the HYDRA's. On an enemy soldier it is the Igla (below).
- No parts to choose. The folded antenna, the night sight and the missile of the pictures are in `stinger.py` but not in the game.
- The HYDRA (prefab `Hydra`) is the SCALPEL's launcher (piece "Javelin", 0.683 of its size) held by two grips at the front. Ours has a pistol grip, so both arms reach for it after the animations (`Javelin.Hold`). Hands worked out outside the game against the HYDRA's arms (`fphy.py`).
- On soldiers it lies where the AT4 lies. Off with `Game.CustomGuns`, and in co-op: then it is the game's HYDRA.

Model: `stinger.py`, `expsti.py`, then `fixfaces.py`, the picture `sicon.py`. 6,700 triangles.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME. `GUNLAB=stinger`. To check there: both hands on the grips, the view from the hip, the sight and its lock as before, the next one coming up after the shot, how it looks from outside.

## The Igla

Number 26, the last of the list. Nick, 2 Jan 2027: "Let's make the Igla". The enemy's answer to the Stinger, and like it only a skin on the game's HYDRA (`Stinger.cs`, `IglaModel` in `StingerModel.cs`, `assets/weapons/igla.bin`, `assets/art/igla.png`). Lock, sight, missile and numbers are the game's.

- By side: an enemy soldier's HYDRA is the Igla, everybody else's the Stinger (`EnemyGuns.Enemy`). You never hold an Igla, so it has no hands of its own, and the weapon list shows the Stinger.
- Who has one: no army brings the HYDRA by itself (it isn't available by default; none of 31 launchers in the .487 run was one). So on our own maps, single player, one in eight of the enemy's launchers becomes a HYDRA (`EnemyGunModel.AntiAir`, `EnemyGuns.AntiAir`), about four in a mission. Our choice. The game rates it good against armor, all right against aircraft and light vehicles, from up to 600 m, so these soldiers still shoot at tanks and now at helicopters too.
- On soldiers its grip is where the Stinger's is.
- Against aircraft (`EnemyIgla.cs`, rules in `IglaUse` in `StingerModel.cs`): by itself the game leaves him the rifle (seen in .560: 45 s, 144 m from a Black Hawk). A soldier only looks for another weapon when the one in his hands can't hurt the target, a rifle counts as good enough against a helicopter, and between equals the first one wins. So his Igla counts as the best weapon against aircraft, and with one in view within 500 m he takes it up, whatever he held when he picked his target. If the crew gets out, he goes back to another weapon. All the enemy's Iglas together fire once in 15 seconds (ten up to .562). Our choices. The lock (two seconds), the missile and flares stay the game's.
- A calm enemy notices nobody beyond 100 m by day and 60 m by night, a helicopter neither: that is the game's stealth and stays. Once alerted he sees 500 m.
- The log: "[Igla] ... takes up his Igla against ...", "... fires at ...", and every ten seconds, or when it changes, why he doesn't ("locking on", "no clear view (X in the way after 12 m)", "he hasn't noticed anyone yet", ...).
- In .561 on Mountain Base he fired in one run (95, 95, 417 and 249 m) and not in two others. Most likely cause, from the code: the game drops a target the first time a look misses it and puts the rifle back in his hands, so raising the Igla (1.2 s) and the lock (2 s) start over; and he has to face the aircraft to see it at all. So an alerted soldier with a missile left knows of an aircraft in reach without facing it, keeps it for the game's own eight seconds after he last saw it, and doesn't run while the Igla is up. Houses, hills and fog still hide it. Price: meanwhile he doesn't turn to soldiers on foot.
- `GUNLAB=igla-heli` could never fire before this: the lab's own switch that keeps the enemy quiet was on.
- Who sits in an aircraft isn't hurt by an Igla's hit while the aircraft itself holds (in .564 a hit for 962 killed the player in the pilot's seat). Broken parts, burning fuel and the crash are as they were, and so are all other weapons. This holds too for missiles still in the air when the man who fired them is dead.
- A shot sends the HYDRA's seven missiles. In .562 several could hit at once, up to 4,766 from a Black Hawk's 2,500. Now only the first hit of a shot counts against an aircraft (1,200 at most, `IglaUse.Most`; no damage and no broken part from the rest), so it takes three. Sending a single missile wouldn't do: they swing up to 10 m around their way, and a rough calculation outside the game gives each one 5 to 11 % to hit a hovering Black Hawk. Measured for whole shots in .564: 15 of 21 hit at 95 m, 5 of 8 at 250 m, 6 of 7 at 450 m. One missile that hits would need a change to how the game's missile flies, which we leave alone. Against tanks nothing changed. The player's Stinger neither.

Model: `igla.py`, `expig.py`, then `fixfaces.py`, the picture `iconig.py`, pictures `lookig.py`, `sheetig.py`. 7,200 triangles. Shape from photos (named in `igla.py`), no logos.

Status: carried by three enemies on Mountain Base in .560. The use against aircraft: Implemented, Built, its rules Automated-test verified, UNTESTED IN GAME. `GUNLAB=igla` shows it on a soldier. `GUNLAB=igla-heli` puts you in a Black Hawk in the air, 144, 450 and 560 m from one enemy with a rifle and an Igla, and a fourth time 144 m from one who notices you only after ten seconds: results.txt says when he takes it up, when he fires and the pause, and ok or FAILED for each. Still to check: that flares shake the missile off, and how hard it hits.

## The Javelin

Nick, 1 Jan 2027: "I'm thinking a javelin". On the pictures of the launcher and its sight: "That's so cool I really like it". Nick approved the look. The numbers, the way it locks and the controls are our choices.

| File | What |
| --- | --- |
| `assets/weapons/javelin.bin`, `assets/art/javelin.png` | launcher, the missile's nose in the tube, the missile in flight (about 7,100 triangles), and the picture for the lists. Written by `jav.py`, `expjav.py`, `fixfaces.py`, `jicon.py` in docs/weapons/source |
| `JavelinModel.cs` | numbers, poses, and everything drawn in the sight (pure, `tests/JavelinTests.cs`) |
| `Javelin.cs` | puts it into the game: hands, missile, lock, top or direct, the sight's words and lock box |
| `HeatView.cs` | the heat picture |
| `Scopes.cs` | the view and the zoom, shared with the scopes. `ScopeView.Frame` gives a sight another window than a round lens |

- It stands in for the game's SCALPEL (prefab "Javelin", a large gear slot) and keeps that one's animations, sounds and lock tones. Every army can take it. Soldiers who carry a SCALPEL show our launcher and missile, with the game's numbers.
- The model has its own list of colors. The list the guns share holds 25 and has 24, so the next gun with new colors needs a list of its own too (`GunKit.LoosePaint`).
- Held by its two grips (`Binoculars.Stretch`), the left hand is the right one in a mirror. The game has no reload animation: the launcher drops away and the next one comes up, slowed down to the 4 seconds.

| | Javelin | was (SCALPEL) |
|---|---|---|
| Damage straight on | 2000 | 650 |
| Damage from above | 4200 | 1100 |
| Missiles | 1 + 2 | 1 + 2 |
| Reload | 4 s | 2 s |
| Time to raise | 1.4 s | 1.2 s |
| Time to lock | 2 s | 2 s |
| Speed, turning, blast, sway | the same | |

The game's tank has 4000 health, its attack helicopter 2100, the APC 1900, a jeep 1000. So one missile from above ends any tank, straight on it takes two.

- Views: DAY 3.85 times, WIDE 4 times, NARROW 12 times, on D-pad up and down or the mouse wheel; it starts at WIDE. SEEK lights up while the missile has a target. WIDE and NARROW are heat views, DAY is not.
- Top or direct attack: tap D-pad left or press the gun light key (L), or "Attack" on the gun wheel. Under 150 m it always flies straight, and the sight says TOO CLOSE FOR TOP. Against aircraft the game's missile flies straight by itself.
- The lock is the game's (sight on the target for 2 s, free view, flares break it), with a narrower cone that follows the zoom (`JavelinModel.Cone`): you choose the vehicle, not the distance. Like the SCALPEL it doesn't fire without a lock.
- The heat view needs no shader of its own: a pane multiplies the picture with green, then soldiers and vehicles are drawn on top with the engine's plain color shader and the world's depth. They show through smoke, not through walls. Only the low-poly smoke needs help: it writes no depth while the view is on. It is only drawing: soldiers see you no better or worse.
- Off with `Game.CustomGuns`, and in co-op, like our guns: then it is the game's SCALPEL.

First run (0.85.20.472, docs/weapons/tests/javelin-ak-0.85.20.472.txt in the project files): lock, flight and hit from above work by day and night, 11.6 to 12 ms in the heat view. Changed after it, not run yet:
- Carried, it is further out, lower and turned (`JavelinModel.Low`, `LowTurn`), because the sight unit covered the lower right and no hand showed. The arms are too short for that, so their shoulders come forward below the view.
- Heat: the world is darker and even a parked vehicle is brighter than white sand in the sun.
- The lock box stays between the words (`BoxTop`, `BoxBottom`), and the words have a dark plate behind them for a bright sky.
- Not changed: a soldier on the move holds it across the chest. That is the game's own pose for launchers (`pose` 2), which `SoldierMoves` leaves alone; the game brings it to the shoulder to aim. Not seen yet with ours.

`GUNLAB=32,33` puts a tank in front of you and fires once from above and once straight. To check there: both hands on the grips, the view not blocked, eyepiece at the eye, the heat view (colors, at night with `GUNLAB_NIGHT=1`, soldiers and vehicles bright, through smoke, not through walls, normal picture after lowering it), lock box on the tank, tank dead from above and alive straight on, the missile leaves the tube forward, tube empty after the shot and full after the reload, the outside view (`JavelinModel.Shoulder` was measured without the game's mesh), the picture in the weapon list, frame time in the heat view.

## Our own binoculars

Nick, 30 Dec 2026: "I want to create our own good looking binoculars that match the reloaded style instead of relying on the vanilla squad leader kit."

| File | What |
| --- | --- |
| `assets/weapons/binoculars.bin`, `assets/art/binoculars.png` | the model (our own shape, about 6,700 triangles, and two gloves of 1,250) and its picture for the lists |
| `Binoculars.cs` | model in place of the game's, both hands on them, rangefinder display |
| `BinocularModel.cs` | marks, display, poses (pure, `tests/BinocularTests.cs`) |
| `Scopes.cs` | the view and the zoom, shared with the scopes |
| `tools/binocular_lab` | developer plugin: plays and photographs it |

- The kit is still the item underneath, so the slot, tagging (RT / left click), call-ins (hold LB) and the strike's laser are the same code as before. Its radio is hidden and its name in the lists is BINOCULARS. Saved choices and presets keep working because the item's real name does not change.
- Zoom 4, 6, 8, 12 times, same controls as the scopes; it stays where you left it. While you look through them D-pad down zooms out; it puts them away again once you stop aiming.
- The rangefinder reads ground, water, vehicles and soldiers up to 4,000 m (the game's stopped at 999 and looked through soldiers).
- Hands: the game holds them in the right hand and a radio in the left. Ours: two leather gloves closed around the tubes are part of the model (source/gloves.py); the game's arms are bent every frame so that the sleeves end in the cuffs, and its own hands are shrunk into them. Up to .270 the game's hands were used and looked like two lumps on the tubes.
- The game's "Change Scope" key hint does not show for anything with our view: it lay on the distance, and the zoom has its own hint.
- Off with `Game.CustomGuns`, and in co-op, like our guns: then it is the game's kit.
- Zoom steps, colors and the 4,000 m are our choices.

Status 0.85.20.270: Built, Automated-test verified. Untested in game.

## The hand grenades

From the weapon list of 1 Jan 2027 (suggested by Claude, approved by Nick): an M67 for your side and an RGD-5 for the enemy, in place of the game's frag grenade.

| File | What |
| --- | --- |
| `assets/weapons/grenades.bin`, `assets/art/m67.png` | body, lever and pin of both (our own shapes, about 2,000 triangles each, colors of their own) and the picture for the lists |
| `Grenades.cs` | our models on the game's grenade, in the hand, on soldiers and in flight; our numbers; the lever that flies off |
| `GrenadeModel.cs` | who gets which, numbers, how the model sits in the hand (pure, `tests/GrenadeTests.cs`) |
| `EmptyTubes.Toss` | the falling lever, shared with the empty launchers |

- The game's grenade is still underneath: slot, hands, throw, sounds and explosion picture. Its left hand pulls our pin, because the pin hangs on the game's own. In flight there is no pin and no lever.
- You carry the M67 on every map, whichever side you play. Soldiers get ours on our own maps only, like the enemy's guns: your side the M67, the enemy the RGD-5. Smoke grenades: "The squad kit".
- Saved choices and presets keep working: the item keeps its real name, the lists say M67.
- Off with `Game.CustomGuns`, and in co-op, like our guns.

| | M67 | RGD-5 | the game's |
| --- | --- | --- | --- |
| Fuse | 4 s | 3.5 s | 3.5 s |
| Damage in the middle | 200 | 170 | 200 |
| Deadly for a fresh soldier to | 6 m | 4.5 m | 6 m |
| Harmless from | 15 m | 12 m | 12 m |
| Carried | 1 + 2 | 1 + 2 | 1 + 2 |

Our choices, after the real ones: the M67 is the heavier one, deadly to 5 m with a 4 to 5.5 s fuse; the RGD-5 is deadly to 3 m with 3.2 to 4.2 s (Wikipedia, "M67 grenade" and "RGD-5"). How far you throw is the game's for both.

To check in the game (`GUNLAB=grenades`): the grenade in the hand and the pin coming out with the left hand, the lever flying off and lying down, the color in the sun, a soldier 5 m from the blast dead and one at 9 m alive, the RGD-5 in a soldier's hand, the M67 on the loadout screen and in the lists. On one of our maps: the log names who got which (`[Grenades]`).

Status: Built, Automated-test verified. Untested in game.

## The C4 and the Claymore

Number 25 of the list (suggested by Claude, approved by Nick on 1 Jan 2027): "for ambushes and blowing up objectives".

| File | What |
| --- | --- |
| `assets/weapons/gadgets.bin`, `assets/art/c4.png`, `claymore.png` | charge, mine and their firing devices (our own shapes, about 6,000 triangles for all ten pieces, colors of their own) and the pictures for the lists |
| `Gadgets.cs` | our models on the game's remote charge; putting the mine down, its fan, what walks into it |
| `GadgetModel.cs` | numbers, where a mine stands, what trips it, how the models lie (pure, `tests/GadgetTests.cs`) |
| `OwnPlaces.Mine` | the Claymore's own place in the lists: the game's remote charge a second time, under its own name |

- **Controls** are the game's: fire puts one down, holding aim raises the firing device, fire then sets off all of that kind. A hint says so the first time one lies out there (`Hint.SetOff`).
- Both can go in a gear slot or the grenade slot. In the grenade slot, RB / G takes them in your hands and puts them away again: a quick throw would leave no way to set them off. That also holds for the game's own charge with our guns off.
- **C4** stands in for the game's charge (prefab `C4`): three wrapped blocks with a receiver whose lamp blinks. It is thrown, sticks to what it hits and keeps the game's numbers. It hurts drone jammers and the radar in Spec Ops, which are the game's `Destructible`.
- **Claymore**: put on the ground up to 1.1 m in front of you, its front where you look. No flat, dry ground in reach: a message, and you keep it. It goes off by your firing device, or by itself once an enemy on foot walks in front of it. Your own side never trips it.
- Die or change your loadout, and what lies out there listens to your new firing device. At most 8 of each; one more takes the oldest away.
- Single player and your own only, like our guns. With `Game.CustomGuns` off or in co-op the C4 is the game's again and the Claymore is hidden. The demolition soldier's charges and the mines of the enemy are untouched.

| Claymore (our choices) | |
| --- | --- |
| Carried | 1 + 2 |
| In front, 30 degrees to each side | deadly for a fresh soldier to 16 m, over at 32 m, thins out over 8 more degrees; level ground only (2 m up or down, more with distance) |
| All around | deadly to 2.5 m, over at 6 m: stay behind it, and not close |
| Trips by itself | an enemy on foot within 7 m and 25 degrees, in sight of it, 3 s after you put it down |
| Your side | soldiers get a fifth in front, as from the game's own blasts; you get all of it |
| Vehicles | hurts cars without armor a little |

The real one throws its fan over 60 degrees, best at 50 m, and is dangerous to 16 m behind it (Wikipedia, "M18 Claymore mine"). Maps here are smaller.

Models: `gadgets.py`, `expgad.py`, then `fixfaces.py`; pictures `picgad.py`, `icgad.py`, `sheetgad.py`, in the game's hands `fpgad.py` (poses from `c4clips.py`, `c4pose.py`).

To check in the game (`GUNLAB=gadgets`): the charge in the left and the firing device in the right hand, nothing of the game's charge left over, both lying flat where they were put, the mine on its legs with its front away from you, the lamp, the blast (soldier at 12 m in front dead, beside and behind alive), the mine an enemy walks into, color in the sun. By hand: a slope, a floor in a house, a wall right in front, C4 on a tank, a jammer and the radar, RB with charges in the grenade slot, charges still working after you died.

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME.

## The M84 stun grenade

Item 11 of the remaining things of 2 Jan 2027 (approved by Nick): a flashbang for your side, to clear bunkers and rooms.

| File | What |
| --- | --- |
| `assets/weapons/flash.bin`, `assets/art/m84.png` | the model (body, lever, pin; our own shape) and the picture for the lists. Written by `flash.py`, `expflash.py`, then `fixfaces.py`; picture by `picflash.py ic` |
| `Flashbang.cs` | in the hand, thrown, the flash, who is hit, your white picture and ringing ears |
| `FlashModel.cs` | every number: light and bang by distance, view, wall and room, and how long each lasts (pure, `tests/FlashTests.cs`) |
| `FxModel.cs` (`BlastKind.Flash`), `SoldierMotionModel.cs` (`Dazed`), `AiTactics.cs` | the look of the flash, the blinded soldier's pose, and that a dazed soldier neither hears nor raises the alarm until he is over it |

- A place of its own in the lists (`OwnPlaces.cs`), gear or grenade slot, 1 + 2 carried. The game's smoke grenade is underneath (hands, throw, flight); it never smokes. Its own M18 is unchanged.
- Fuse 2 s (the real one 1 to 2.3). No damage. The empty body lies there for 20 s.
- Light: full up to 5 m, gone at 18 m, in a room (something overhead within 6 m) at 24 m. Looking away helps, less so in a room. A wall stops the light; about a third of the bang still gets through.
- Enemies: up to 6 s without a target, not shooting, stumbling at 30 % speed with an arm over their eyes; from the bang alone up to 3.5 s. Your side the same for half the time. Inside a closed vehicle: nothing.
- You: white for about a second, then fading, 4.3 s in all; muffled hearing and ringing for up to 6 s.
- It is loud: like any explosion it alarms everybody within 50 m.
- Only you carry it, soldiers never throw one. Every map, single player, off with `Game.CustomGuns`. After an error it is gone from the lists until the game restarts (`[Flash]` in the log). Dogs and drones don't react to it.
- All of these rules are our choices, not Nick's.

To check in the game (`GUNLAB=flash`): the grenade in the hand, pin and lever, no smoke, the flash; of four soldiers the one facing it and the one turned away dazed and without a target, the one behind a wall hardly or not, one of yours for half as long, nobody hurt; your white picture and how it fades; the body gone after about 23 s. By hand: a bunker on Mountain Base, the sound and the ringing, the menu opened while you see white, an M18 still smoking (`GUNLAB=kit`).

Status: Implemented, Built, Automated-test verified. UNTESTED IN GAME.

## The squad kit

Item 2 of the remaining things of 2 Jan 2027 (approved by Nick): our own M18 smoke grenade, medic bag, ammo can and tool kit in place of the game's SMOKE GRENADE, MEDIC BAG, AMMO BAG and WRENCH.

| File | What |
| --- | --- |
| `assets/weapons/kit.bin`, `assets/art/kit-*.png` | the models (our own shapes, colors of their own) and the pictures for the lists. Written by `kit.py`, `expkit.py`, then `fixfaces.py`; pictures by `pickit.py` |
| `SquadKit.cs` | our models on the game's items, in the hand, on soldiers and thrown; how a bag lands and opens; the tool box |
| `SquadKitModel.cs` | names, who has it, how the models sit, when a bag opens, where the tool box stands (pure, `tests/SquadKitTests.cs`) |

- The game's items are still underneath, with their numbers: smoke, healing, ammo, repair, throw and sounds are unchanged.
- You have ours on every map. Soldiers of both sides get them on our own maps only, like the guns.
- M18: the left hand pulls the pin; in flight there is no pin and no lever, and the lever drops. White top and band; the one that calls a vehicle in (`So03Drops`) has yellow ones, like its cloud.
- A thrown bag stays upright, stands on slopes and opens once it lies still (0.4 s on the ground, 1.5 s on anything else, such as a truck bed).
- Whoever repairs, you or a mechanic, has an open tool box beside him. It comes along when he moves on more than 3 m and goes 15 s after the last stroke. It has no collider. No flat room beside him: no box.
- Saved choices and presets keep working: the items keep their real names, the lists say M18, Medic bag, Ammo can, Tool kit.
- Off with `Game.CustomGuns`, and in co-op, like our guns. If one of the game's items isn't what we expect, all four stay the game's (`[Kit]` in the log).
- Our choices: a wrench in the hand and the box on the ground, white as the plain smoke, opening bags, the names.

To check in the game (`GUNLAB=kit`): each in the hand, the pin coming out, the lever, the yellow one, bags landing upright and open with the medic bag's pockets to the thrower, the tool box beside a jeep and gone after 15 s, colors in the sun, the four on the loadout screen and in the lists. On one of our maps: soldiers' bags and smoke, and the mechanic's box.

Status: Built, Automated-test verified. Untested in game.

## The Ka-Bar

Item 10 of the remaining things of 2 Jan 2027 (approved by Nick): a knife for quiet kills up close.

| File | What |
| --- | --- |
| `assets/weapons/kabar.bin`, `assets/art/kabar.png` | the knife (our own shape, 2,600 triangles, colors of its own) and its picture. Written by `knife.py`, `expknife.py`, then `fixfaces.py`; pictures by `picknife.py`, `sheetknife.py` |
| `Knife.cs` | the stab in place of the game's kick, the arm, the prompt |
| `KnifeModel.cs` | reach, damage, who counts as unaware, the arm's movement (pure, `tests/KnifeTests.cs`) |

- **Control**: the kick button, R3 or the key bound to Kick. An enemy right in front of you (2.1 m, 40 degrees to each side): a stab. Nobody there: the game's kick, as before. The knife is always on you and takes no slot. Like the kick it works on foot, not lying down and not while reloading.
- **One stab is enough** for someone who isn't alert and hasn't spotted you, whoever has his back to you (70 degrees to each side), and whoever lies on the ground. The prompt "Knife" shows when that is so. Anyone else loses 70 health and falls over; the second stab kills. Attack dogs die at once.
- **Quiet**: it doesn't count as a loud shot, and in Spec Ops soldiers near a man killed quietly no longer hear him fall (`AiTactics`). Those who see it still raise the alarm.
- Your gun is out of sight for 0.6 s while a copy of the game's own right arm, in your soldier's sleeves, makes the stab. We move the arm ourselves (`KnifeModel.Pose`, looked at in `fpstab.py`): in the game's own "Sword Stab" a knife is hidden behind the hands.
- The sounds are borrowed from the game's sword, or its wrench. Kills count as Ka-Bar in the Service Record.
- Single player only, off with `Game.CustomGuns`: then the button only kicks. Soldiers don't use it.
- The rules, numbers and the button are our choices.

To check in the game (`GUNLAB=knife`): the arm and knife in all stages with nothing of the game's leg or your gun in the picture, the gun back afterwards, one stab from behind, two from the front, the second man with his back turned not alert, the kick with nobody there. By hand: the prompt, both sounds, R3 in third person, a dog, a gunner at a mounted gun, switching weapons during a stab.

Status: Built, Automated-test verified. Untested in game.
