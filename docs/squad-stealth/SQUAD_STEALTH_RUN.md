# Bigger squads get noticed sooner: rules and test run

Nick chose this on 30 Dec 2026, so that every soldier you bring costs something.
Status: Built (0.85.20.330), Automated-test verified. **Untested in game.** Single-player Spec Ops, Native and Enhanced.
Setting: "Squad size affects stealth" under the squad rules, default On. The numbers are provisional (SquadStealthModel.cs).

| Together (you included) | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Distance and speed of noticing | x0.7 | x0.8 | x0.9 | x1 | x1.1 | x1.2 | x1.3 | x1.4 |
| Guards by day | 70 m | 80 m | 90 m | 100 m | 110 m | 120 m | 130 m | 140 m |
| Guards at night | 42 m | 48 m | 54 m | 60 m | 66 m | 72 m | 78 m | 84 m |

- Four together = the game's own values. Soldiers within 40 m of each other on foot are one group, so the rest can wait while two go in.
- Patrols, marksmen and the helicopter see farther than guards, as before, and get the same factor.
- Unchanged: noticing within 25 m is three times as fast, prone half as fast, fog, view cone, loud shots, vehicles, dogs, drones, and
  enemies who are already on alert.

## Test run
1. Squad screen: the header says from how far guards notice you, and the number changes when you add or remove a soldier. Does it all fit on
   the line with three jammed objectives, also at 1280x720?
2. Full squad toward a guard by day, then leave everyone behind with a hold order (more than 40 m) and go alone. Is the difference clear?
3. Is a full squad still able to do a quiet mission, or is x1.4 too much?

Code: SquadStealthModel.cs (tests/SquadStealthTests.cs), SquadStealth.cs (patches ActorManager.UpdateSight, AiActorController.CanSeeActorFog
and OnSeesEnemy). Log: "[Stealth]" in LogOutput.log with the largest group.
