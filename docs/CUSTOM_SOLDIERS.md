# Our own soldiers

Nick, 29 Dec 2026: the vanilla soldier types with more detail, plain colors, black faces; different looks per role; factions and colors players choose; no heavy armor. "The spirit of the game" rules out camouflage, flags and skin tones.

| File | What |
| --- | --- |
| `SoldierKitModel.cs` | slots, parts, what fits together, the gear of each job, which pieces a choice is made of, near and far (pure, `tests/SoldierKitTests.cs`); reader of the model file |
| `SoldierKit.cs` | the skins in the game's list, the gear on each soldier, the preview object |
| `assets/soldiers/soldiers.bin` | the pieces, near and far version, the colors, the preview pose; written by `export.py` (project files, `ravenfield-mod/docs/soldiers/source/`) from our own models |

Three factions (Eagle, Raven, Irregulars) in six colors are 18 more entries in the game's list of soldier skins. A team wears one like any other skin, and team files keep it by name. Other skins are not touched and keep the add-on role gear (`RoleGear.cs`).

On a team of ours:

- A soldier wears the gear of his job (`RoleGear.RoleOf`), or without a job that of what he carries: rockets (one carrier in three), medic, ammo, tools. Observers, dog handlers and crews keep the add-on gear, over a soldier without a pack.
- You wear your own parts in your team's faction and color. Setting `Game.SoldierGear`, empty = the faction's own gear.
- Far away (22 to 28 m, by size on screen, so a scope brings it back) a simpler model takes over.

For screens: `SoldierKit.Mine`, `Keep(build)`, `Reset()`, `Team(team)`, `SetTeam(team, faction, color)`, `Rgb(color)`, `Stage(build)` (a posed soldier without game scripts, child "Gun" = where the gun lies); `SoldierBuild.Slots()`, `Parts(slot)`, `With(slot, key)`, `Fits(slot, key)`, `Name`, `Text`.

Only looks: skeleton, hitboxes and the fallen body are the game's. First-person arms keep the game's shape, in the uniform's color.

The colors in `soldiers.bin` are deeper than in the design pictures on purpose: the game's sun is about four times brighter and yellow, and washed the first set out.

Status 0.85.20.194: Built, Automated-test verified, ran clean in the separate copy on 29 Dec (`tools/soldier_lab`, Dustbowl, in daylight): all 18 skins load, no errors, no clear difference in speed. Not played by Nick, other maps and night not looked at. Known: a few pixels of the thigh near the belt of a Raven coat at a raised knee.

## On the squad screen

`SquadStage.cs` shows up to eight soldiers in a group (one camera without perspective; the highlighted one in front, two beside, the rest smaller and darker behind; `Front(place)` changes who stands in front) and puts a weapon in their hands (`SquadStage.Arm`, also used by `SoldierStage`): our own guns directly, any other gun the way the game holds it, measured from the PATRIOT. `SquadPlanModel.Gear(kind)` says which gear a job wears. A team with another pack's skin gets a line that says which factions can be shown. Used by the squad screen and the role menu (`SquadColumns.cs`).
