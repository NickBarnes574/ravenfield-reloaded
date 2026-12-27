# SO-11 Difficulty presets and main threats (Spec Ops, Enhanced)

Status: Built, Automated-test verified. **Untested in game.** Single player only, like Enhanced itself.

Why: in Nick's last mission on 0.85.20.67 (Spencer Mill's, Standard) seven of the eight kinds of threat came in 16 minutes: mines and a
road ambush, a counterattack and a hunter team, a dog team, two drones, an attack helicopter, vehicle support, and a mortar spotter.

## Settings (More Match Settings, Enhanced Spec Ops)

| Row | What it does |
|---|---|
| Difficulty | Relaxed, Standard, Brutal. This is the old Encounter density (Light, Standard, Heavy) under the same key, so saved matches keep their value |
| Advanced: enemy switches | Opens the single switches in place. They say what the enemy *may* use, and no difficulty ever changes them |
| Main threats per mission (Advanced) | Set by difficulty, 1, 2, or No limit (everything can come, as before) |

| | Relaxed | Standard | Brutal |
|---|---|---|---|
| Main threats | 1 | 2 | 2 |
| Numbers (unchanged tables) | Light | Standard | Heavy |
| Alert rises | 30% slower | normal | 25% faster |

## Main threats

Eight groups: mines and ambushes (also the extraction ambush), hunter teams and counterattacks, dogs, drones (also the observation
drones), paratroopers, vehicle support, attack helicopters (flare and patrol), mortars.

- The enemy style picks the first one: Airborne = paratroopers or helicopters, Armored = vehicles, Drone-heavy = drones,
  Ambush-heavy = mines and ambushes, Regular = hunter teams, dogs or mortars. The second is random.
- A threat from the mission before doesn't come again, unless the style is about it or nothing else is possible (until the game is closed).
- Only what the switches, the difficulty, the map and the enemy army allow is picked.
- A picked support flare is twice as likely, and the dogs get +25% chance, so the threat really shows up.
- Always there: objective soldiers, garrisons, patrols, red flares, the search, the alert, the officer, smarter soldiers, and the optional
  objectives. Your own anti-tank soldier always keeps his mines.

## What to check

1. More Match Settings: Difficulty has three choices; Advanced opens and closes with A; changed switches are still as you left them.
2. Two or three missions on Standard: only two main threats each, and different ones each time.
3. The log line "SO-11 main threats: ... held back: ..." in BepInEx/so01/enhanced-*.txt (Claude reads it).

Code: So11ThreatModel.cs (rules, tests/So11ThreatTests.cs), So11Threats.cs (Choose at the start of So01Director.Generate). Other parts:
use the settings `Generate` hands you, or ask `So11Threats.Has(MainThreat.X)`. A new threat joins a group in the model (Available, Apply).
