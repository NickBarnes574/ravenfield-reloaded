# Mounted guns

Nick, 1 Jan 2027: "we need to add mounted turrets, machine guns, anti-air, etc." First the M2 Browning, then the DShK and the Mk 19. This page is also the recipe for the next ones (TOW and Kornet, ZU-23-2, M167).

| File | What |
| --- | --- |
| `MountModel.cs` | which gun stands where, its numbers and measures, the reload as a timeline, when a guard goes to it (pure, `tests/MountTests.cs`) |
| `Mounts.cs` | `Mounts`: copies the game's emplacement once and hangs our model and numbers on it. `MountedGun`: barrel, belt, reload and hands. `MountCrews`: sends guards to the guns |
| `assets/weapons/m2.bin`, `dshk.bin`, `mk19.bin` | the models, each with its own list of colors. Written by `expm2.py` from `m2.py` and `expdshk.py` from `dshk.py`, `expmk19.py` from `mk19.py` (project files, docs/weapons/source), then `fixfaces.py` |
| `tools/gun_lab` | `GUNLAB=mount-m2`, `GUNLAB=mount-dshk`, `GUNLAB=mount-tow`, `GUNLAB=mount-kornet`, `GUNLAB=mount-mk19` (`mount-<Id>` for the next ones) |

## How it works

- The game has three emplacements: machine gun, anti-tank, anti-air (`MountSlot`). A map asks `TurretSpawner.GetPrefab` for one; on our own maps, in single player with `Game.CustomGuns` on, a prefix answers with ours. Other maps and co-op keep the game's.
- Everything the game knows about its emplacement stays: seat, turning, heat, sound, how soldiers use it. We only swap the model, move the points (muzzle, hands, eye, seat, hit box) and set numbers.
- A place belongs to a side (`MountSide.Ours`, `Theirs`). A side without a gun of its own in that slot gets the other side's. So both sides' anti-air places will have whichever gun comes first, until the other side has its own.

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

- **Soldiers** fire them only at vehicles, never at a man on foot; the Kornet also never at aircraft, so it can't end a mission at the landing. `MountCrews` sends a guard to one only for somebody in a ground vehicle 30 to 600 m away.
- **The emplacement is built differently:** it turns at the ground and tips at 1.019 m (`Axis`; the Kornet stands higher, 1.25 m, because the game's gunner stands and the real one kneels), has no hand points (we add two), and the gunner stands beside the tube, right of the TOW, left of the Kornet.
- **The eye** is in front of the sight, beside the tube, so nothing of the launcher is in the picture.
- **Reload** (`TubeReload`): clamp open, the empty container out to the back and down, a full one in, clamp shut. Pieces `can` (the container) and `load` (its caps, gone once fired); the clamp is `cover`, `Sideways` if it is hinged at the side.
- **Backblast:** `GunFx` lets it out of the rear end for our launchers, as for the shoulder ones.
- Made by `atgm.py`, `expatgm.py` (`Tow` or `Kornet`), then `fixfaces.py`.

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
4. **Reload.** `MountReload` is a timeline in shares of `Shots.Reload`; a slower gun only needs more seconds. The points the hands go to (latch, can, knob) are in `MountedGun.LateUpdate`; `LatchX`, `LatchY`, `LatchZ` and `BoxZ` in the spec move the left hand's two, `KnobX`, `KnobY`, `KnobZ` the right wrist at the cocking handle. Another way of loading needs its own timeline and points.
5. **Launchers.** Set `Rocket` (what the round does), `RocketFrom` (the game's launcher whose round and sound it takes, by prefab name) and `Fires` (a word for the explosions and flight paths: `FxRecipes.WeaponKind` and `ShotPathModel.KindOf` read it in the gun's name), and add the piece `round`, `empty` if it throws cases out. `Mounts.Launches` does the rest. It takes any `ExplodingProjectile`, homing and wire-guided ones too, but sets their gravity to 1 and the arc to `Zero`: a guided missile needs both left alone, so those have their own way (below, `MountTube`).
6. **Check** with `GUNLAB=mount-<Id>`.

What is not there yet:

- **Anti-air places.** `Dress` measures the gunner against the game's machine gun (`GameGripZ`, the names `StandTarget`, `Camera Aim`), and the game's anti-air emplacement has not been measured. If it is another kind of weapon, build on the machine gun's prefab instead of `m.Slot`'s.
- **Several barrels** (ZU-23-2, M167): one muzzle and one `barrel` piece so far.
- **Guards at anti-air guns:** `MountCrews` only looks for people on foot and in vehicles near the ground, by distance and direction.
- **Two guns in the same slot and side** (Mk 19 beside the M2): `MountSpec.For` takes the first in `All`, so keep the M2 before the Mk 19. A map that wants a certain one calls `Mounts.Named(id)`.
- **On vehicles:** the game's jeep carries the same gun, so `Dress(..., stand: false)` is meant for it. Not used or tried yet.

## Status

Implemented, built, and the pure parts automated-test verified. **All of them untested in the game.** What to look at first: hands on the grips and during the reload, the line of sight while aiming, whether the barrel glows, the gun level when nobody uses it, guards reaching it on Mountain Base, and the sound at 480 a minute. For the Mk 19 also: a shot's sound at 350 a minute, the size and way of the empty cases, where the rounds land at 200 m and with the lines further out, and whether it is too strong. For the TOW and the Kornet: whether the missile leaves the tube without touching the launcher, follows the sight and hits a driving vehicle, the picture through the sight, hands on the knobs, the gunner beside the tube, the container's way out, and the smoke at the rear.
