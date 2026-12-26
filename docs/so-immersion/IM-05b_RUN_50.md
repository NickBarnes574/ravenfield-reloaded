# IM-05b drive-in and boat test: test run for 0.85.20.50

Status: Implemented, Built, pure rules automated-test verified. Untested in game.
Contains everything in 0.85.20.48 and 0.85.20.49. Single player, Enhanced Spec Ops.

**Match > Insertion method** is now On foot (default), Helicopter, Parachute, Vehicle, Automatic.
Automatic picks among the ways that this map allows.

## Vehicle: what should happen
1. Your squad sits in your army's own jeeps or APCs, as many as it needs (up to 3), on a road 180 to 900 m away. You ride in the first one.
2. Hired drivers bring you in. The road never passes close to a flag or an objective. A (Space) skips the drive.
3. The vehicles stop, the squad gets out. You can get out yourself, or you are moved out after about 3 seconds.
4. The mission starts about a second later. The vehicles drive back and are removed when you can't see them.

Enemies can't see or hurt your squad until the mission starts, and road mines don't react to these vehicles.

| Problem | What happens |
|---|---|
| No road, or no vehicle that fits the squad | You start on foot, with a short message. Automatic picks another way |
| Stuck for 15 s, too slow, or any error | Fade, and you stand at the place where you would have got out |

## Test
1. One drive without touching anything, one skipped. Best on maps with roads, such as Woodedhills and Spencer Mill's.
2. Automatic for a few missions. Target: 10 drives on 3 maps.

Please watch: whether the vehicles take corners and reach the end, whether the second one follows, the view from your seat, and whether they get in your way when they leave.

## Boat test (about 8 minutes, on a map with water)
Arriving by boat isn't built. This test shows whether it can be.
1. Start any Spec Ops mission in single player on a map with water.
2. Press **F5 twice**. Boats with four soldiers now drive to up to 5 shore places. Leave the game open; F5 stops it.
3. Wait for "Tests finished", then leave the mission. If the map has no usable shore it ends after a few seconds.

Two different maps would be enough.

## What I read from the logs
| Line | Pass |
|---|---|
| `drive-in: N m by road to ...` (`so01/enhanced-*.txt`) | Search below 1500 ms |
| `arrived after N s` | At least 9 of 10 drives that weren't skipped |
| `drive given up (...)` | Rare, followed by `mission live` |
| `mission live: N of N on the ground` | Whole squad, 0 alert enemy squads |
| `P6 shores: ...` (`so01/im01-*.txt`) | Everybody ashore in at least 9 of 10 runs |
