# Mounted guns

Nick, 1 Jan 2027: "we need to add mounted turrets, machine guns, anti-air, etc." First the M2 Browning, then the DShK. This page is also the recipe for the next ones (Mk 19, TOW and Kornet, ZU-23-2, M167).

| File | What |
| --- | --- |
| `MountModel.cs` | which gun stands where, its numbers and measures, the reload as a timeline, when a guard goes to it (pure, `tests/MountTests.cs`) |
| `Mounts.cs` | `Mounts`: copies the game's emplacement once and hangs our model and numbers on it. `MountedGun`: barrel, belt, reload and hands. `MountCrews`: sends guards to the guns |
| `assets/weapons/m2.bin`, `dshk.bin` | the models, each with its own list of colors. Written by `expm2.py` from `m2.py` and `expdshk.py` from `dshk.py` (project files, docs/weapons/source), then `fixfaces.py` |
| `tools/gun_lab` | `GUNLAB=mount-m2`, `GUNLAB=mount-dshk` (`mount-<Id>` for the next ones) |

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
4. **Reload.** `MountReload` is a timeline in shares of `Shots.Reload`; a slower gun only needs more seconds. The points the hands go to (latch, can, knob) are in `MountedGun.LateUpdate`; `LatchZ` and `BoxZ` in the spec move the left hand's two, the knob is where the M2 has it (`handle` of the DShK is modeled there). Another way of loading needs its own timeline and points.
5. **Check** with `GUNLAB=mount-<Id>`.

What is not there yet:

- **Launchers** (Mk 19, TOW, Kornet). `Numbers` always gives the gun a plain bullet. A launcher needs a branch that copies its own round: start from `defaultTurretPrefabs[(int)slot]`'s, or from our AT4 or M32 round.
- **Anti-air and anti-tank places.** `Make` needs a `MountedStabilizedTurret`, and `Dress` measures the gunner against the game's machine gun (`GameGripZ`, the names `StandTarget`, `Camera Aim`). The game's other two emplacements have not been measured. If one is another kind of weapon, build on the machine gun's prefab instead of `m.Slot`'s.
- **Several barrels** (ZU-23-2, M167): one muzzle and one `barrel` piece so far.
- **Guards at anti-air guns:** `MountCrews` only looks for people on foot and in vehicles near the ground, by distance and direction.
- **Two guns in the same slot and side** (Mk 19 beside the M2): `MountSpec.For` takes the first in `All`, so keep the M2 before the Mk 19. A map that wants a certain one calls `Mounts.Named(id)`.
- **On vehicles:** the game's jeep carries the same gun, so `Dress(..., stand: false)` is meant for it. Not used or tried yet.

## Status

Implemented, built, and the pure parts automated-test verified. **Both guns untested in the game.** What to look at first: hands on the grips and during the reload, the line of sight while aiming, whether the barrel glows, the gun level when nobody uses it, guards reaching it on Mountain Base, and the sound at 480 a minute.
