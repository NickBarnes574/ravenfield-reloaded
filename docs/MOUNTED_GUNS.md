# Mounted guns

Nick, 1 Jan 2027: "we need to add mounted turrets, machine guns, anti-air, etc." First the M2 Browning, then the DShK and the Mk 19. Then the TOW and the Kornet, the ZU-23-2 and the M167. This page is also the recipe for the next ones.

| File | What |
| --- | --- |
| `MountModel.cs` | which gun stands where, its numbers and measures, the reload as a timeline, when a guard goes to it (pure, `tests/MountTests.cs`) |
| `Mounts.cs` | `Mounts`: copies the game's emplacement once and hangs our model and numbers on it. `MountedGun`: barrel, belt, reload and hands. `MountCrews`: sends guards to the guns |
| `assets/weapons/m2.bin`, `dshk.bin`, `mk19.bin`, `ags17.bin`, `pkb.bin` | the models, each with its own list of colors. Written by `expm2.py` from `m2.py` and `expdshk.py` from `dshk.py`, `expmk19.py` from `mk19.py`, `expags17.py` from `ags17.py`, `exppkb.py` from `pkb.py` (project files, docs/weapons/source), then `fixfaces.py` |
| `GunnerModel.cs`, `Gunners.cs` | the soldier at a `MountedGun`: leans from the hips (up to 24 degrees and 18 cm into the knees on the AGS-17, 10 degrees on the others: `Stoop`; feet stay) when the box or drum is out of his arm's reach, elbows turned in line with his hands. A hand on its grip lies there as the game turns it up to 60 degrees in the wrist, one at work up to 30; elbows stay low, and a hand that can't reach the box stops short of it (pure, `tests/GunnerTests.cs`; and the part that moves his bones, after the animation, up to 80 m from the camera) |
| `MountTubes.cs`, `MountFlak.cs` | the missile launchers and the anti-air guns, which the game builds differently |
| `assets/weapons/zu23.bin`, `m167.bin` | the anti-air guns, written by `expzu23.py` and `expm167.py` from `zu23.py`, `m167.py` and `aakit.py`, then `fixfaces.py` |
| `assets/weapons/m240b.bin` | the M240B on the roof or the cab of your own vehicles (`MountSpec.M240b`), chosen in the vehicle workbench; never an emplacement. `expm240b.py` from `m240b.py` |
| `tools/gun_lab` | `GUNLAB=mount-m2`, `GUNLAB=mount-dshk`, `GUNLAB=mount-tow`, `GUNLAB=mount-kornet`, `GUNLAB=mount-mk19`, `GUNLAB=mount-ags17`, `GUNLAB=mount-zu23`, `GUNLAB=mount-m167` (`mount-<Id>` for the next ones) |

## How it works

- The game has three emplacements: machine gun, anti-tank, anti-air (`MountSlot`). A map asks `TurretSpawner.GetPrefab` for one; on our own maps, in single player with `Game.CustomGuns` on, a prefix answers with ours. Other maps and co-op keep the game's.
- Everything the game knows about its emplacement stays: seat, turning, heat, sound, how soldiers use it. We only swap the model, move the points (muzzle, hands, eye, seat, hit box) and set numbers.
- A place belongs to a side (`MountSide.Ours`, `Theirs`). A side without a gun of its own in that slot gets the other side's.

## The M2

| | |
| --- | --- |
| Damage | 70, two hits for a soldier, the first throws him down; harms jeeps (about 15 hits) and other light vehicles |
| Rate | 480 a minute, close to what the game's sound was made for |
| Ammunition | 100 in the can, endless cans, 6 s reload. The game's own gun never reloads |
| Heat | too hot after a little more than one whole can without a pause |
| Turning | 85 degrees to each side, 60 up, 25 down |

These are our choices and meant to be tuned. The round is a plain bullet; the game's mounted gun fires small shells that burst.

**The enemy's side.** The machine gun places at Mountain Base's enemy posts get the DShK.

**Your side.** From map plugin 0.17.5 Mountain Base puts an M2 at the place where your squad lands, 14 to 30 m from the start, looking at the nearest enemy place (`StartGunModel.cs` and `StartGuns.cs` in the map plugin). Three more places there are kept for guns with the ids `mk19`, `tow` and `m167`. They stay empty until a spec with that id is in `MountSpec.All`; the map asks `Mounts.Named(id)` and needs no change. The enemy can't take your gun before you have used it.

**Guards.** The game's soldiers only go to emplacements at its own flags, and our maps have none. `MountCrews` sends the nearest alert guard within 25 m, one per gun, if there is somebody 15 to 450 m away within 80 degrees of its front (Nick, 16 Dec: one guard at a time, once alert). He leaves after 25 s without such a target; the next one goes 40 s later.

## The DShK

The enemy's, in the later DShKM form with the flat feed cover. Measured from a side photo (1,625 mm in all). It stands on the tall tripod of its own wheeled mount, as set up against aircraft, without the wheels and the shield.

| | M2 | DShK |
| --- | --- | --- |
| Damage | 70 | 70, same reach and same harm to vehicles |
| Rate | 480 a minute | 540 (the real one about 600; the game's sound was made for 461) |
| Ammunition | 100, 6 s reload | 50, 5.5 s reload |
| Speed of the round | 880 m/s | 850 m/s |

So the enemy's gun fires a little faster but stops for a new belt after about 6 s, which is the moment to move. The links stay together on the real one: the empty belt hangs out on the right, as part of `belt0`..., and goes with the old can. Its barrel is fixed, so only the finned part jolts 10 mm.

## The Mk 19

Yours: an automatic launcher for 40 mm grenades, on the M2's stand with a cradle of its own. Measured from a side photo (1,090 mm in all). The M2 stays first in `All`, so a plain machine gun place still gets that; the Mk 19 stands where a map asks for `mk19` (Mountain Base 0.17.5 does, where your squad lands).

| | |
| --- | --- |
| Round | M430, dual purpose: 180 for a direct hit, 120 for the blast, up to 5 m; soldiers die up to 3 m from it and are hurt up to 7 m. Less for each one than the M32's, because six come every second |
| Rate | 350 a minute (the real one 325 to 375), a jeep after four hits |
| Speed | 230 m/s, so it falls: 2.1 m at 150 m, 8.3 m at 300 m |
| Ammunition | 48 in the can, endless cans, 7 s reload |

- **Sight.** It is set for 200 m. The lines on both sides of the leaf are for 200 (level with the post's tip), 300, 400, 500 and 600 m: put the one for the distance on the target. Nearer than 200 m it hits up to 1 m high, so aim a little low. Your rounds leave upward by that angle (`Mounts.Patches.Arc`); soldiers reckon the fall in by themselves.
- **Sound.** One shot of the game's `Thumper` for each round, instead of the machine gun's loop.
- **Empty cases** are our 40 mm ones (piece `empty`).
- Every number is our choice and meant to be tuned. Change the speed or the 200 m, and the lines on the leaf must be drawn again (`ladder()` in `mk19.py`; a test watches it).

## The AGS-17

The enemy's answer to the Mk 19 (2 Jan 2027): an automatic launcher for 30 mm grenades. Measured from a side photo (840 mm in all). The DShK stays the enemy's first, so the AGS-17 stands only where a map asks for `ags17`.

| | Mk 19 | AGS-17 |
| --- | --- | --- |
| Direct hit | 180 | 130 |
| Blast | 120, 5 m | 90, 4.5 m |
| Soldiers die up to, are hurt up to | 3 m, 7 m | 2.4 m, 6 m |
| Rate | 350 a minute | 360 (the real one 350 to 400) |
| Speed | 230 m/s | 185 m/s, falls 5.7 m at 200 m |
| Ammunition | 48, 7 s reload | 29 in the drum, 7 s reload |

So the enemy fires for about 5 s and then loads for 7 s: that is the moment to move.

- **Stand.** The real one is low, for a gunner who sits. The game's gunner stands, so ours has the real one's beams, knees and scoop feet on longer legs that slide out. It tips 35 up and 20 down, or its rear end would meet the knees.
- **Sight.** The PAG-17 stands left of the gun (`SightX`). You look through a real opening in the model, no overlay: the chevron is for 200 m, the lines below it for 300, 400, 500 and 600 m. Change the speed or the eye, and they must be drawn again (`ladder()` in `ags17.py`; a test watches it).
- **Safe distance** (`Arms`, 12 m from the muzzle): a grenade that lands nearer only strikes what it hits and doesn't go off, so nobody in front of the nest can make the crew blow itself up. The real fuze arms after 10 to 60 m. The Mk 19 has none: be careful near walls.
- **Fed from the right** (`Mirror`): the drum goes off that way, and the hands change their work: the right one opens the cover and takes the drum, the left one draws the T-handle at the back.
- **Grips that lie sideways** (`Flat`): the hands are turned a quarter round, thumbs at the trigger.
- **A thin pale line** behind each grenade, also those of the Mk 19, so that you see where they come from (`GunFxModel.LineLife`, from 150 m/s on; before, from 300).

## The PKB on the patrol boat

The gun in the bow of the BL-680 (docs/VEHICLES.md): a PKB with spade grips on its cradle, the can hanging under it. It never stands on the ground: `Carried` in its `MountSpec` says so, and its file has no stand.

| | |
| --- | --- |
| Damage | 52, an ordinary rifle round: harms only thin vehicles |
| Rate | 650 a minute |
| Ammunition | 200 in the can, 6 s reload |
| Turning | on the boat 110 degrees to each side, 45 up, 15 down |

These are our choices. Implemented, built, model file and numbers automated-test verified, **untested in the game**.

## The TOW and the Kornet

Yours and the enemy's anti-tank missiles (`MountTubes.cs`, numbers in `MountTube`). The game has an emplacement of its own for this, called TOW: a `MountedStabilizedTurret` with one `WireGuidedMissile`. The missile steers itself towards the line its launcher points along, so **whoever aims steers it, until it hits or has flown 650 m**, also while the launcher is loading again. We keep that, its sight picture, its sounds and its blast, and change looks, direct hit and reload.

| | TOW | Kornet | the game's |
| --- | --- | --- | --- |
| Direct hit | 3,000 | 3,000 | 1,000 |
| Blast | 300, 7 m | the same | 300, 7 m |
| Speed | 250 m/s | 250 m/s | 250 m/s |
| Reload | 5 s | 6 s | 5 s |
| Turning | all round, 30 up, 20 down | all round, 25 up, 20 down | all round, 60 up, 35 down |

Two hits for a tank (4,000), one for everything lighter.

- **Soldiers** fire them only at vehicles, never at a man on foot; the Kornet also never at aircraft, so it can't end a mission at the landing. `MountCrews` sends a guard to one only for somebody in a ground vehicle 30 to 600 m away, to the enemy's from 30 to 400 m: one missile ends a jeep, so you should be able to see where it stands. The one on Mountain Base stands beside the bridge checkpoint (map plugin 0.17.6, `EnemyGuns.cs`) with a guard of its own.
- **The emplacement is built differently:** it turns at the ground and tips at 1.019 m (`Axis`; the Kornet stands higher, 1.25 m, because the game's gunner stands and the real one kneels), has no hand points (we add two), and the gunner stands beside the tube, right of the TOW, left of the Kornet.
- **The eye** is in front of the sight, beside the tube, so nothing of the launcher is in the picture.
- **Reload** (`TubeReload`): clamp open, the empty container out to the back and down, a full one in, clamp shut. Pieces `can` (the container) and `load` (its caps, gone once fired); the clamp is `cover`, `Sideways` if it is hinged at the side.
- **Steering on slow frames:** the game's correction overshoots when a frame takes longer than 40 ms and swings out from 80 ms on. `ShotPathModel.Gain` limits it, for every wire-guided missile.
- **The log** says where each missile of ours ended: `[Mounts] TOW missile of you ended 118 m out, ... on Jeep (health 0)`. The gun lab also writes its path every 20 m.
- **First run (0.85.20.518):** both missiles missed the lab's jeep because the lab turned only the gun's parts. The game puts the gun back to a direction it keeps itself, which the missile then followed. The lab now sets both.
- **Backblast:** `GunFx` lets it out of the rear end for our launchers, as for the shoulder ones.
- Made by `atgm.py`, `expatgm.py` (`Tow` or `Kornet`), then `fixfaces.py`.

## The ZU-23-2 and the M167 Vulcan

The enemy's and your anti-air gun (`MountFlak.cs`, numbers in the class `MountFlak`), on the game's own anti-air emplacement. Its shell stays the game's kind: it bursts by itself beside an aircraft (`ProximityFuzeProjectile`).

| | ZU-23-2 | M167 | the game's |
| --- | --- | --- | --- |
| Rate | 690 a minute, two barrels in turns | 1,200, six turning barrels | 240 |
| Burst | 30, up to 6 m | 16, up to 5 m | 65, up to 10 m |
| Bursts beside an aircraft at | 6 m | 6 m | 20 m |
| Direct hit | 45 | 25 | 50 |
| Ammunition | 100 in two boxes, 8 s reload | 300, 9 s reload | 30, 5 s |
| Turning | all round, 85 up, 10 down | all round, 80 up, 5 down | all round, 85 up, 2 down |

Both do about 330 a second if every shell bursts at the target; the game's does 260. They need better aim than the game's. Soldiers on foot take half of a burst, tanks nothing. All of it is our choice and meant to be tuned.

- **Measures** are from the ground under the axis it turns about, not from the bore: `stand`, `head`, `far_stand` and `far_head` have their zero there. `gun`, `barrel`, `barrel2`, `can`, `can2` and `far` have it on the axis the gun tips about, `sight` on its own axis, the handwheels in their middle.
- **The gunner sits** and turns with the gun. The sight tips with the gun but stays in front of his head, and the eye hangs on it, so the view stays at his seat when the gun points up.
- **Hands:** on the ZU's two handwheels, which go round ten times as far as the gun turns and tips; on two fixed grips on the Vulcan.
- **Barrels:** each ZU barrel has its own muzzle and flash and runs back 30 mm; the Vulcan's bundle turns while it fires.
- **Reload** (`FlakReload`): the ZU's two boxes come off and full ones go on, the gunner's left hand helps. The Vulcan only waits.
- **Sound:** the loop of the machine gun beside the tank's gun, slowed to the ZU's rate, and of the helicopter's minigun for the Vulcan.
- **Guards** go to one for an aircraft up to 700 m away or somebody in a ground vehicle up to 450 m away, never for a man on foot, so a ZU stays empty as long as you walk. The log says who was sent to which gun and for whom, or once why it stays empty. People the game's soldiers ignore don't count: your squad on the flight in, and the crew of the helicopter that picks you up. The helicopter that picks you up at the end can't be shot down (the game's rule), others can.
- **Places:** the enemy's anti-air places on Mountain Base get the ZU. The Vulcan stands where your squad lands from map plugin 0.17.5.
- No empty cases fall out: the game's emplacement has none.

## Adding the next gun

1. **Model.** Copy `m2.py` and `expm2.py`. The M2's `stand`, `head` and `cradle` can be used again as they are for a gun on the same tripod. The scripts work in millimetres, the file in metres: x right, y up, z to the muzzle, bore on y = 0, z = 0 above the axis it tips about.
2. **Pieces.** A missing one is fine, it just stays empty.

   | Piece | Moves with | |
   | --- | --- | --- |
   | `stand`, `far_stand` | nothing | the ground is at -(Bore + 1.1556) m |
   | `head` | turning | |
   | `gun`, `cradle`, `far` | turning and tipping | `far` and `far_stand` replace the rest at a distance |
   | `barrel` | runs back `Kickback` at each shot, glows when hot | |
   | `cover` | opens in the reload | modeled with its hinge at zero, placed at `HingeY`, `HingeZ` |
   | `handle` | drawn back in the reload | modeled where it rests |
   | `can`, `belt0`... | the can comes off in the reload, the belts take turns with each shot | `BeltSteps` = how many |
3. **`MountSpec`.** Add one next to `M2`, and to `MountSpec.All`. `Name` must be unique: a gun finds its spec by it. The tests check every spec in `All`.
4. **Reload.** `MountReload` is a timeline in shares of `Shots.Reload`; a slower gun only needs more seconds. The points the hands go to (latch, can, knob) are in `MountedGun.LateUpdate`; `LatchX`, `LatchY`, `LatchZ` and `BoxZ` in the spec move the left hand's two, `KnobX`, `KnobY`, `KnobZ` the right wrist at the cocking handle. Another way of loading needs its own timeline and points. A gun fed from the right sets `Mirror`, grips that lie sideways set `Flat`, a sight beside the gun sets `SightX`.
5. **Launchers.** Set `Rocket` (what the round does), `RocketFrom` (the game's launcher whose round and sound it takes, by prefab name) and `Fires` (a word for the explosions and flight paths: `FxRecipes.WeaponKind` and `ShotPathModel.KindOf` read it in the gun's name), and add the piece `round`, `empty` if it throws cases out. `Mounts.Launches` does the rest. It takes any `ExplodingProjectile`, homing and wire-guided ones too, but sets their gravity to 1 and the arc to `Zero`: a guided missile needs both left alone, so those have their own way (below, `MountTube`).
6. **Check** with `GUNLAB=mount-<Id>`.

What is not there yet:

- **Two guns in the same slot and side** (Mk 19 beside the M2): `MountSpec.For` takes the first in `All`, so keep the M2 before the Mk 19. A map that wants a certain one calls `Mounts.Named(id)`.
- **On vehicles:** the game's jeep carries the same gun, so `Dress(..., stand: false)` is meant for it. Not used or tried yet.

## Status

Implemented, built, and the pure parts automated-test verified. **All of them untested in the game.** What to look at first: hands on the grips and during the reload, the line of sight while aiming, whether the barrel glows, the gun level when nobody uses it, guards reaching it on Mountain Base, and the sound at 480 a minute. For the Mk 19 also: a shot's sound at 350 a minute, the size and way of the empty cases, where the rounds land at 200 m and with the lines further out, and whether it is too strong. For the AGS-17 the same, and: how the turned hands lie on its grips, the right hand at the drum and the left at the T-handle, the view through the sight (is the eye too near for the camera?), the line behind the grenades, and a wall 5 m in front of it: no blast, no error, the next rounds fine. For the TOW and the Kornet: whether the missile leaves the tube without touching the launcher, follows the sight and hits a driving vehicle, the picture through the sight, hands on the knobs, the gunner beside the tube, the container's way out, and the smoke at the rear. For the ZU-23-2 and the M167: the gunner on the seat with his hands on the wheels or grips, the picture through the sight level and raised, both ZU barrels firing in turns, the Vulcan's barrels turning, the sound, whether the bursts hit a helicopter and how fast it goes down, the frame time with 20 shells a second, and guards going to the ZU.
