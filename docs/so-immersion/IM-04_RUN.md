# IM-04 recon and drones: test run for 0.85.20.46

Status: Built, Automated-test verified (rules only). **Untested in game.** Single player, **Mission = Enhanced**. Everything in
0.85.20.43 is included. Co-op and Native: enemy drones and the helicopter don't run there. Your own drones get the new hit rules in Native too.

## What changed
**Shooting at drones, both sides**
- At most two soldiers shoot at one drone at a time. Before, every alerted soldier within 150 m did.
- A soldier has to hear or see the drone first and then follow it for 1.5 seconds. He hears yours at 25 m (recon) or 40 m (bomb, FPV) and
  may see it up to twice as far away.
- Any speed makes a drone harder to hit. Hovering is the risk. Health and damage are the same as before.
- Calculated for your bomb drone hovering 50 m from five soldiers: about 39 seconds instead of 15. Moving at 8 m/s: about 65.

**Enemy drones**
- Observation drones fly changing legs and short loops, 40 to 70 m up, instead of one fixed circle. They stop for 3 seconds at most.
- When you hit an observation or bomb drone, it jinks and climbs for 2.5 seconds. Below half health it flies home.
- Bomb drones weave on the way in, circle between drops, and stay above you for about a second before each drop.
- FPV drones still dive as before.

**Reports from the air**
- If a drone or helicopter sees you and no enemy squad is within 250 m, the nearest free foot patrol within 500 m comes looking.
- The helicopter patrol loses you after 20 seconds out of its sight. It checks the last place for 45 seconds, then goes back to its rounds.

**Garrison fix from your 0.85.20.43 mission**
- Three garrisons filled the enemy limit (54 of 56) at the start. The convoy, the extra patrol, a hunter team and most flares had no room.
- Garrisons farther than 250 m away now wait until at least 8 places stay free. Garrisons within 250 m still appear.

**Fixes from your three 0.85.20.45 missions**
- The helicopter patrol waits for room instead of being cancelled when the enemy limit is full at that moment.
- Observation drones also fly to a fresh contact within 350 m of their flag. Before, they only watched the flag and never saw you.
- The log no longer repeats a garrison's mortar spotter, and an old sound report no longer arrives after a sighting.

**Settings**
- One row, "Enemy aerial reconnaissance" (Off, Drones, Drones and helicopter), replaces the separate observation drone and attack helicopter
  switches. Your saved choices carry over. Bomb and FPV drones keep their own switches.

## Play (Heavy, Drones and helicopter)
1. Fly your bomb drone near alerted enemies. Hover the first time, keep moving the second time.
2. Watch an observation drone for a minute, then shoot it once. It should dodge. Hit it again and it should leave.
3. Let an observation drone or the helicopter see you far from any flag. A patrol should come looking.
4. Break the helicopter's sight, for example under trees or a roof. It should lose you.
5. Let a bomb drone attack you. Is it still possible to shoot it down?

Please tell me if enemy drones are now annoying to hit. That is the main thing I expect to tune.

## What I read from the logs
| Line | Pass |
|---|---|
| `so05/drones-*.txt`: your bomb drone `lost: shot down (N s up)` | Median at least 66 s (33 s before) |
| `an enemy shot ...` | Never more than two soldiers in the same moment |
| `leaving: damaged`, `left the area` | Appears after hits |
| `contact N (drone or helicopter) reported: ...` | At least one unit, or "nobody new within 250 m" |
| `goes to look at a contact`, `REPORTED the player` | At least one per mission in which you are seen near a flag with a drone |
| `attack helicopter patrol waits for room`, `created attack helicopter patrol` | The second follows the first |
| `convoy: waiting` | No longer repeats for the whole mission |
| `attack helicopter lost the team`, `went back to its rounds` | Appears when you hide |

## Worth knowing
- Helicopters use the game's own crew sight, with the army's own aircraft. If the army has no attack helicopter, the mission only has drones.
- All numbers are first guesses.
