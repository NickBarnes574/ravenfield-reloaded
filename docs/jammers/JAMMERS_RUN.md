# Drone jammers and the demolition soldier: rules and test run

Nick, 30 Dec 2026: drones "can't always be a hammer to everything that looks like a nail", and someone carries C4 for these installations.
Status: Built (0.85.20.320), Automated-test verified. **Untested in game.** Single-player Spec Ops, Native and Enhanced, when Drones is on.
Setting: DRONES, "Drone jammers", default On. All numbers are provisional (JammerModel.cs).

**Jammer.** Stands 14 to 38 m from an objective: 1 on Relaxed (and Native), 2 on Standard, 3 on Brutal. Below Brutal at least one objective
stays open to drones, so a mission with a single objective has none. No drones of yours within 90 to 160 m (30% of the way from the insertion);
static starts at 1.35 times that. A drone that crosses the line loses its link, flies back out and hovers. Nothing launches from inside.
The enemy's drones are not affected. Recon drones can still look in from outside.

**Getting rid of it.**
| Way | Time | Noise |
|---|---|---|
| C4: hold Use, the demolition soldier within 40 m (or you are him) | 2.5 s + 12 s fuse | loud, the enemy comes to look |
| Send him: squad wheel, More, C4 (up to 120 m) | the walk + 4 s + fuse | loud |
| Without C4: cut the cables, hold Use | 12 s | none |
| Rockets, grenades, mortar, fire support | depends on the weapon | loud |

**Demolition soldier.** Eighth specialist for seven places, so somebody stays at home. 4 charges per mission, no refill. When he falls, his role
can go to anyone (docs/role-switching, since 0.85.20.340). He can also be sent to the air defense radar; planting that one yourself works as before and costs no C4.
The mortarman has a new icon (a burst), because the drawing of a charge now belongs to the C4.

**Squad screens.** The header names the jammed objectives before you choose; the soldier page shows a weakness for each specialist.

**Models.** More detail since 0.85.20.331 (Nick, 30 Dec: "Maybe a bit more detail"): JammerMesh.cs for the jammer and the planted C4, RoleGearModel.cs
for the pack. Our own soldiers wear the pack from soldiers.bin instead. A jammer has about 10,000 triangles in four objects and a lamp.
Picture: preview.png, drawn from the real geometry but not taken in the game.

## Test run
1. Squad screen: does the header name the jammers? Put the demolition soldier in a place. Does his pack look right from behind?
2. About 20 s after you have control: one objective line per jammer, and a radio call.
3. Fly each drone type at it: static, "JAMMED", then it flies back out and hovers with the feed back.
4. Does the jammer look right up close, and does it fall over without its ropes when it blows up? Plant C4 yourself, send him for another, and in a mission without him cut the cables. Are the blast and the guards' reaction right?
5. A rocket at a jammer: how many does it take? Rifles: nothing.
6. Afterwards the drone flies there freely.
7. Let him fall: give his role to someone else (squad wheel, More), plant.

## For our own maps
`DroneJammers.Add(position, reach, name)` once the match runs, for maps without the game's own objectives (Mountain Base). It returns false when the
match has no jammers.

## Known limits
- Not in co-op. Soldiers don't walk around a jammer: it comes after the path scan, like the radar.
- A blast now only hurts jammers and the radar inside its own range; before, some weapons could destroy the radar from anywhere on the map.

Code: JammerMesh.cs (models), JammerModel.cs (rules, tests/JammerTests.cs), DroneJammers.cs, Demolition.cs, SquadRoles.cs (Task.Blast), RadarSabotage.cs (shared charge).
Logs: "[Jammer]" and "[Roles]" in LogOutput.log.
