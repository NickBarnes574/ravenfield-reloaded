# 0.85.20.48: fixes from the four 0.85.20.47 missions

All four missions were Heavy, Enhanced, with the helicopter (Woodedhills twice, Spencer Mill's twice).
Status of everything below: Implemented, Built, pure rules automated-test verified. Untested in game.

## What the .47 logs showed
- Insertion worked 4 of 4: three landed 38 to 39 s after the start, one was skipped. 7 of 7 on the ground each time, no enemy squad alert.
- Observation drones came to look at contacts and reported the player in 3 of 4 missions (never before .46).
- The attack helicopter patrol appeared in both Woodedhills missions.
- The convoy drove, halted and drove on in two missions.

## Changed
| Seen in .47 | Now |
|---|---|
| An observation drone reported you every 20 s with the same radio call | After 3 reports in a row it breaks off to its own flag for 75 s. The call comes again only after 90 s without a report |
| Spencer Mill's: the enemy limit (56) was full from the start, so the convoy was late or never came and extra patrols were dropped | Until the convoy is on the map, garrisons farther than 180 m leave it 4 places. It starts without escort after 1 minute instead of 2. Extra patrols wait up to 5 minutes for room |
| An attack drone turned back at launch ("extraction") although none was called | The check only counts once the extraction is called |
| Attack drones flew into a slope within 5 s of launch | They climb when the ground rises ahead |
| Both Woodedhills missions landed at the same spot | One of up to 4 about equally good zones, at least 60 m apart |
| After a skip the helicopter was still around at the 90 s limit (cause not known) | It leaves above the hills measured on the way in, is not removed in your view before 180 s, and its path is logged when it is late |

## Test
1. Play as before, best on maps you haven't used yet. The target stays 20 flights on 5 maps.
2. Once, finish a mission including the extraction: no .47 mission got that far.

## What I read from the logs
| Line | Pass |
|---|---|
| `landing zone ... one of N good ones` | Different spots on the same map |
| `the helicopter left, N s after take-off, N m away` | Below 90 s, over 700 m, also after a skip |
| `breaks off to its own flag` | After 3 reports |
| `convoy: created` | On Spencer Mill's too, within about 2 minutes |
| `waits for room`, then `created extra patrol` | Patrols appear later instead of never |
| `leaving: extraction` | Only after the extraction is called |
