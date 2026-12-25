# IM-02 garrisons and gunners: test run for 0.85.20.40

Status: Built, Automated-test verified (rules only). **Untested in game.** Single player, Mission = Enhanced. Co-op and Native are unchanged.

## What changed
- Every usable flag now has a planned garrison, instead of 2 to 4 flags per mission. Its soldiers appear when you, a squadmate or your
  drone come within 400 m, at least 150 m away and out of sight. Garrisons near your start are there before you deploy.
- A garrison that never noticed you and took no damage is taken away once you are more than 550 m away and can't see it. One
  that you wiped out stays empty.
- Garrison soldiers have their own limit: 6, 9 or 12 alive at once (Light, Standard, Heavy). The total limit stays 56 defenders.
- Sizes: outpost 2 (far flags without guns), garrison 3 (4 on Heavy), strongpoint 5 (3 or more mounted guns; 1 on Standard, 2 on Heavy).
- One calm gunner sits at a mounted gun before any alert, two at a strongpoint. Machine guns come first, then anti-tank, then anti-air.
- Settings: the same "Outpost garrisons" switch turns all of it off. The density row now says how many extra enemies can be alive at once.

## Play
1. Standard or Heavy, on Woodedhills and on Eclipse Fortress if you have time. Play normally and visit at least four flags.
2. Watch a flag from about 200 m before you attack. Gunners should stay on their guns, for minutes, without noticing you.
3. Open fire on one garrison. The gunner should shoot back from the gun, and the others should defend the flag.
4. Leave one garrison alone, go far away and come back. It should be there again. Nobody should appear or vanish in view.
5. Wipe one out, leave and come back. It should stay empty.
6. Finish the mission and extract.

Please tell me if you ever see a soldier appear or disappear, or a flag that feels too full or too empty.

## What I read from the log (BepInEx/so01/enhanced-*.txt)
| Line | Pass |
|---|---|
| `REACHED <flag>` | A garrison, or a reason why the flag is empty |
| Summary, "calm gunners when reached" | At least 80% of the planned gunners |
| `post ... filled` | Never closer than 150 m |
| `defenders alive` in the 30 s lines | Never above 56 because of a garrison |
| fps lines | Within 5% of 0.85.20.38 on the same map and density |

## Changed from the audit, or worth knowing
- Range is 400 m instead of about 350, for more chances to find a hidden position. On open ground a flag in plain view can stay empty
  until you lose sight of it. The log then says "no hidden position at the flag".
- Anti-air guns are used when a flag has no other gun, whether or not you have air support.
- Side effect: SO-07's extra guards at one objective always fit in the Standard budget now. Before, a full budget could cancel them.
- The radio names at most 4 outposts. The "wrong intel" flag is now one planned garrison that is left empty.
- Mortar spotters and the officer adapt: spotters are the observers of garrisons near you, and the officer is with an objective.
- From far away through binoculars, a flag beyond 400 m can look empty before its garrison appears.
