# IM-05b parachute insertion: test run for 0.85.20.49

Status: Implemented, Built, pure rules automated-test verified. Untested in game.
Contains everything in 0.85.20.48. Single player, Enhanced Spec Ops.

**Match > Insertion method** now has On foot (default), Helicopter, Parachute and Automatic (helicopter or parachute at random).

## What should happen
1. You see the Skirmish plane come in, through its own camera, for about 9 seconds. A (Space) jumps early.
2. The screen fades and you are in the air, 100 m above the landing zone (more beside a hill), your squad around you.
3. Your parachute opens by itself after about a second, or sooner with A (Space). You steer with the left stick (WASD). The squad steers toward you.
4. Enemies can't see or hurt your squad until about a second after everyone is down. Then the mission starts.

## If something goes wrong
| Problem | What happens |
|---|---|
| No safe landing zone | You start on foot, with a short message |
| No plane | The jump starts without it. Automatic picks the helicopter |
| Someone lands in water, on a roof without a way down, or far from you | Moved to your side, or to the landing zone if it is you |
| Someone is still in the air at the time limit (about 23 s) | Same |

## Test
1. One jump without touching anything. 2. One with "Jump now". 3. One where you steer as far as you can.
4. Automatic, a few missions on different maps. Target: 10 jumps on 3 maps.

Please watch: the plane camera, the view when you jump, whether you see the parachutes, and whether the squad follows you after landing.

## What I read from the logs (`BepInEx/so01/enhanced-*.txt`)
| Line | Pass |
|---|---|
| `insertion: method ...` | Automatic uses both |
| `jump: N from N m` / `you landed after N s` | About 8 to 10 s |
| `put down at ...` | Rare |
| `mission live: N of N on the ground` | Whole squad, 0 alert enemy squads |

## Checked before building
The brief asks for proof first. Enemy paratroopers jumped from the same plane in an earlier mission and 8 of 8 landed alive. The game's
Skirmish mode drops the player from the same height. The plane has no seats, so a ride inside isn't possible.

## The other methods
- **Vehicle:** feasible on maps with a road; the convoy has proven the driving. Next step, not in this build.
- **Boat:** a boat route existed on 3 of 7 maps checked, and getting out at a shore is unproven. It needs a probe first.
