# IM-03 regional awareness: test run for 0.85.20.43

Status: Built, Automated-test verified (rules only). **Untested in game.** Single player, **Mission = Enhanced**. Co-op and Native
are unchanged. This build also has the garrisons (IM-02) and the drone changes of 0.85.20.42, both not tested yet.

## What changed
- Enemies react to what someone near them saw or heard. One shared record of contacts replaces three separate ones.
- A sighting or an enemy drone makes a contact. Squads within 250 m hear about it after 5 to 10 seconds. They don't pass it on.
- Foot patrols that hear about you go there and search. Patrols farther away stay on their route.
- Garrisons and objective guards that hear about you, or hear a loud shot, get suspicious for 45 seconds. They see 50% farther and
  two of them walk toward the place, at most 100 m from their flag. They are not alerted, so a stealth victory stays possible.
- An alerted garrison that loses you for 20 seconds sends two men to look around. After 120 seconds it calms down. Having alerted it
  still rules out a stealth victory, as before.
- Hunter teams and support get sent to where you were last seen, never to where you are.
- Enemy attack drones fly to the last contact and have to see you themselves (120 m, clear view). If they find nobody in 12 seconds they leave.
- Settings: "Enemies search for you" turns the searching and calming down off, as before.

## Play (Standard or Heavy)
1. Get seen by one garrison, break contact and hide about 100 m away. Two men should look around the flag, then it should calm down.
2. Fire one loud shot about 200 m from a calm garrison. Two men should come a short way toward you.
3. Get seen near a patrol, then move away unseen. The patrol should search where you were, not follow you.
4. When an attack drone comes, get under a roof or behind a wall. It should circle and leave.
5. Also try the garrison list in IM-02_RUN.md and the drone list in docs/so-05/SO-05_RUN.md (section 0.85.20.42).

## What I read from the log (BepInEx/so01/enhanced-*.txt)
| Line | Pass |
|---|---|
| `contact N (sight) reported: ...` | Only squads within 250 m; never twice for one contact within 15 s, except when a sound becomes a sighting |
| `a patrol lost the team`, `lost you: two men look around` | Follows 20 s after the last sighting |
| `stood down after 120 s` | Appears after you hide |
| `found nobody at the last known position` | A drone left because it couldn't find you |
| IM01 timing: `IM-03 awareness with the one soldier scan` | The SO-04, SO-05 and SO-06 lines plus this one cost less than those three did in 0.85.20.39 |
| `IM-03 FAILED` | Never |

## Worth knowing
- For the first 20 seconds after losing you, a chasing squad still uses the game's own attack order, which knows where you are.
- Hunter teams and called support go for the newest contact anywhere on the map, because their orders come from headquarters.
- An enemy observation drone that watches you for 3 seconds still alerts squads within 200 m at once. That is the rule you approved earlier.
- Vehicle patrols and the convoy keep their old behavior.
- Before, one patrol within 400 m was sent to a sighting. Now every free foot patrol within 250 m goes.
- All numbers are first guesses.
