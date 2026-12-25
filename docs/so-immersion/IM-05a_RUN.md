# IM-05a helicopter insertion: test run for 0.85.20.47

Status: Built, Automated-test verified (rules only). **Untested in game.** Single player, **Mission = Enhanced**. Includes everything in
0.85.20.46. Co-op and Native start on foot as before.

## What it does
- New row in the Enhanced Spec Ops settings: **Insertion method** (On foot, Helicopter). The default is On foot.
- You and your squad start in a helicopter about 650 m out and land 150 m or more from every objective, and 100 m or more from every flag.
  I expect about 45 seconds from start to touchdown, based on the test flights in 0.85.20.39.
- **A (Space) skips the flight.** The screen fades and you stand beside the helicopter at the landing zone.
- The mission isn't live during the flight. Enemies can't see or hurt your squad. The protection ends about a second after you are out.
- Your squad gets out first. You can get out yourself, or you are moved out after 3 seconds. The helicopter then flies off.
- The helicopter is your army's own transport if the squad fits in it, as with the extraction. Otherwise it is the built-in one.

## If something goes wrong
| Problem | What happens |
|---|---|
| No safe landing zone, or flags very close together | You start on foot, with a short message |
| Helicopter stuck, no landing within 45 s of the landing order, or 110 s in total | Fade, and you are put down at the landing zone |
| Too few seats, or any error | Same |

The hillside problem from the test flights should be gone: the ground is now measured straight down along the whole route, and the route
with the least high ground is chosen.

## Test (set Insertion method to Helicopter)
1. Let one flight finish without touching anything.
2. Skip one early and one shortly before landing.
3. Get out yourself right after touchdown.
4. Do this on other maps too, two of them large Workshop maps. You can leave the match once everyone is out. The target is 20 flights on 5 maps.
5. Finish one whole mission, including the extraction.

Please watch: the view from your seat, whether anyone gets stuck at the helicopter, and whether enemies are alert when you land.

## What I read from the logs (`BepInEx/so01/enhanced-*.txt`)
| Line | Pass |
|---|---|
| `insertion: landing zone ...` | Sensible distances. Search time below 200 ms |
| `insertion: landed after N s` | At least 18 of 20 flights that weren't skipped |
| `insertion: given up (...)` | Rare, and followed by `mission live` |
| `insertion: mission live: N of N on the ground` | Every flight, whole squad, 0 alert enemy squads |
| `put down at the landing zone` | Rare |

## Worth knowing
- "Automatic" from the plan comes with the other insertion methods. With only one method it would do the same as Helicopter.
- The seat you get depends on the helicopter: an open passenger seat if there is one. Door guns stay empty unless seats run out.
- Your weapon works from some seats. Firing on the way in may alert enemies who hear it.
- Support calls and squad orders are off until you land.
- Player vehicle deliveries by helicopter (SO-03) still use the old route rule. Not changed here.
