# 0.85.20.51: after the two 0.85.20.50 missions

Both missions: Eclipse Fortress, Enhanced Standard, Insertion method Automatic. Both picked the helicopter and both were lost.
Status of the changes: Implemented, Built, pure rules automated-test verified. Untested in game.

## What the .50 logs showed
- Helicopter: 2 of 2, one skipped. 7 of 7 on the ground, no enemy alert. After the skip it left in 32 s (90 s before the .48 fix).
- Two missions on one map used different landing zones.
- Observation drone: one report, one radio call. No attack drone turned back at launch.
- Parachute and Vehicle: not picked, so untested. Both missions found a road in (356 m and 367 m, 53 and 7 ms).
- Extraction: not reached. Boat test (F5 twice): not started.

## Changed
| Seen in .50 | Now |
|---|---|
| Automatic picked the helicopter twice | Never the same way twice in a row while the map allows another |
| The convoy left CITY and then stood still for the rest of the mission | After 60 s without moving it is put back on the road 25 m or more farther on, only out of your sight and over 150 m away |

## Test
1. One mission each with Insertion method **Parachute** and **Vehicle**.
2. Extraction: use the shortest game length and Encounter density Light, so that there are fewer objectives and enemies.
3. Boat test: Eclipse Fortress has boats. Start a Spec Ops mission there, press F5 twice, wait for "Tests finished" (about 8 minutes).
