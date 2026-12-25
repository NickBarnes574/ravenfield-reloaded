# SO-06 enemy support flares: test run for 0.85.20.33

Build: 0.85.20.33 = 0.85.20.32 + support flares. Status: Built, Automated-test verified (60 new checks, all suites
pass). **Untested in game.** Single player, Mission = Enhanced. Standard or Heavy shows every color.

| Flare | Calls | Light | Standard | Heavy |
|---|---|---|---|---|
| Red | The game's own reaction: patrols investigate, one transport helicopter per mission | always | always | always |
| Green | Paratroopers from the Skirmish plane, landing 45-100 m from where you were last seen | 1 drop of 4 | 1 drop of 6 | 2 drops of 8 |
| Yellow | A crewed machine gun jeep or APC driving in from out of sight, 200-700 m out | - | 1 | 2 |
| Purple | The army's attack helicopter, leaves 90 s after it arrives or when exfil is called | - | 1 | 1 |
| Special calls per mission, all colors | | 1 | 2 | 4 |

- The soldier holds the burning flare in its color for 3.5 to 5 s. Kill him or knock him down and nothing is called; the
  next attempt is at least 25 s later.
- 10-15% of special calls go unanswered. 10% (Standard) or 20% (Heavy) bring two kinds, with two flares.
- Patrols and other squads in contact for 10 s can fire a special flare too, after the first minute.
- Not possible right now (no attack helicopter in the army, no landing spot, actor limits) = that color is never fired.
- Toggles: Spec Ops match settings, Enhanced Spec Ops: Advanced. All three off = the game's own flares, no wind-up.

## Check in game

1. Get spotted at an objective and stay in the fight. A soldier should hold a glowing flare before it goes up.
2. Kill one before he fires. Expected: no flare, "That flare never went up".
3. Green: the plane flies over, soldiers jump, open parachutes, land and come for you.
4. Yellow: the vehicle reaches you (does not sit stuck at its start).
5. Purple: the helicopter arrives, attacks, then leaves.
6. Are the colors easy to tell apart by day and at night, and is there enough time to stop a flare?

Logs (read by Claude): `BepInEx/so01/enhanced-*.txt`, lines with "flare", "paratroopers", "vehicle support", "air support".

## For other work

`So06Support.KindWeight`, `CooldownScale` and `ExtraCalls` bias the calls (null = neutral); `CallsMade` and `CallSucceeded`
report created support. Kind ids: patrols, paras, vehicle, air.
