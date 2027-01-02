# Our own soldiers

Nick, 29 Dec 2026: the vanilla soldier types with more detail, plain colors, black faces; different looks per role; factions and colors players choose; no heavy armor. "The spirit of the game" rules out camouflage, flags and skin tones.

| File | What |
| --- | --- |
| `SoldierKitModel.cs` | slots, parts, what fits together, the gear of each job, which pieces a choice is made of, near and far (pure, `tests/SoldierKitTests.cs`); reader of the model file |
| `SoldierKit.cs` | the skins in the game's list, the gear on each soldier, the preview object |
| `assets/soldiers/soldiers.bin` | the pieces in four levels, the colors, the preview pose; written by `export6.py` (project files, `ravenfield-mod/docs/soldiers/source-2/`) from our own models |

Three factions (Eagle, Raven, Irregulars) in six colors are 18 more entries in the game's list of soldier skins. A team wears one like any other skin, and team files keep it by name. Other skins are not touched and keep the add-on role gear (`RoleGear.cs`).

On a team of ours:

- A soldier wears the gear of his job (`RoleGear.RoleOf`), or without a job that of what he carries: rockets (one carrier in three), medic, ammo, tools. Observers, dog handlers and crews keep the add-on gear, over a soldier without a pack.
- You wear your own parts in your team's faction and color. Setting `Game.SoldierGear`, empty = the faction's own gear.
- Four levels of detail by size on screen, so a scope brings the detail back: near, middle from 8 m, far from 16 m, distant from 45 m (at 720 lines and 60 degrees; half as far again at 1080). See "Cost" below.

For screens: `SoldierKit.Mine`, `Keep(build)`, `Reset()`, `Team(team)`, `SetTeam(team, faction, color)`, `Rgb(color)`, `Stage(build)` (a posed soldier without game scripts, child "Gun" = where the gun lies); `SoldierBuild.Slots()`, `Parts(slot)`, `With(slot, key)`, `Fits(slot, key)`, `Name`, `Text`.

Only looks: skeleton, hitboxes and the fallen body are the game's. First-person arms keep the game's shape, in the uniform's color.

The colors in `soldiers.bin` are deeper than in the design pictures on purpose: the game's sun is about four times brighter and yellow, and washed the first set out.

Since 0.85.20.280 (Nick, 30 Dec: the first set looked "like cheap army men"): new models. Every corner carries a paint and a shade (0 to 255), baked from how open the spot is, so creases are dark and edges light; a paint has 8 shades. Team paints follow the uniform's color, the rest (leather, brass, the role gear) are the same on every team, so a job shows by its own colors. Heads are closed balaclavas; eyewear got `visor`, `glasses`, `mask` and `fpv`; the marksman's strips are their own pack, `ghillie`. A near soldier has 40,000 to 68,000 vertices, a far one up to 18,000. Status 0.85.20.280: Built, Automated-test verified, untested in game.

0.85.20.281 (Nick, 30 Dec: heads and helmets too small, pants too baggy, feet too small, soldiers a bit short): real proportions. `warp()` in `kit6.py` moves the body and all he wears together: head and headgear 14% wider and 10% higher, trousers and sleeves 12 to 24% slimmer, boots 12% longer; skeleton and hitboxes stay. A soldier is 1.82 m with boots and helmet (was 1.78). New: `h:fast` (high cut helmet with rails and its own headset), the ACH in place of the old helmet shape (key still `pasgt`), Peltor headset, handheld MBITR / Harris radio with talk switch on the plate vest. Status: Built, Automated-test verified, untested in game. 0.85.20.282: the video goggles (`e:fpv`) are one dark box with two antennas up and two down, like real FPV goggles. 0.85.20.283, after a look at .282 in the separate copy: boots of far soldiers are not simplified, a cap is worn backwards with the video goggles, the coat gives a raised thigh room. 0.85.20.284: a new model is put together on another thread (making one held a frame up for 22 to 47 ms on the laptop), and the simple model starts at 16 to 20 m instead of 22 to 28. 0.85.20.325: on top of the combined build .320, and the demolition soldier has his own pack (`demolition`: six C4 blocks, cord reel, firing device). 0.85.20.325 ran clean in the separate copy on 31 Dec (Dustbowl, 40 a side): no exceptions, a new model costs 3 to 9 ms, no clear difference in frame time; standing soldiers 1.76 to 1.82 m, the game's own 1.71 to 1.74, the jeep's windshield 2.30. 0.85.20.326 and .327 (cap bill, chest rig straps, waiting less for the job's gear at the start of a battle): Built, Automated-test verified, not run. Speed measured with .282 on the laptop: with 40 soldiers close by 49.1 ms a frame against 44.2 with the game's own soldiers, no clear difference with 20 or fewer.

Status 0.85.20.194: Built, Automated-test verified, ran clean in the separate copy on 29 Dec (`tools/soldier_lab`, Dustbowl, in daylight): all 18 skins load, no errors, no clear difference in speed. Not played by Nick, other maps and night not looked at. Known: a few pixels of the thigh near the belt of a Raven coat at a raised knee.

## On the squad screen

`SquadStage.cs` shows up to eight soldiers in a group (one camera without perspective; the highlighted one in front, two beside, the rest smaller and darker behind; `Front(place)` changes who stands in front) and puts a weapon in their hands (`SquadStage.Arm`, also used by `SoldierStage`): our own guns directly, any other gun the way the game holds it, measured from the PATRIOT. `SquadPlanModel.Gear(kind)` says which gear a job wears. A team with another pack's skin gets a line that says which factions can be shown. Used by the squad screen and the role menu (`SquadColumns.cs`).

## Which soldiers a side wears (0.85.20.370, `SoldierSides.cs`)

Nick, 31 Dec 2026: "I have no way of picking the enemy faction", the enemy wore another pack's uniform, and he wants blue to be "the green guys" and red "the new red uniformed guys". The game keeps a skin inside its army presets and loads the last preset at the start, so an old skin came back every time.

- Defaults: blue = Eagle, olive; red = Raven, red. Kept in `Game.BlueSoldiers` and `Game.RedSoldiers`.
- The last choice a player made wins over presets: the match setup (Enemy faction, Enemy color), the soldier page (The enemy), the army editor (another pack's skin or the game's own soldier too) and team files. Presets change weapons and vehicles only.
- X on the match rows and "Reset to the official army" go back to the default. A pack that is gone: the default for that match, the choice stays.
- Left alone: campaigns, and in co-op the armies the host sends.
- The log says at every match start what each side wears (`[Soldiers] blue wears`).

Status 0.85.20.390: Built, Automated-test verified, ran clean in the separate copy on 31 Dec (defaults over an old preset, match rows, soldier page in a running match, kept over restarts). Not tried: a real controller, the red side, co-op, campaigns. 0.85.20.395 (pack names cut inside the army editor's cards, an empty stage for another pack's enemy) is Built, Untested in game.

## Cost (0.85.20.396)

Measured in .395 by the weapons work: 30 Raven soldiers in view cost about 3 ms more than the game's own (1280x720). There were two levels, near up to 16 to 20 m and far. Both kept a corner for every facet, and soldiers with add-on gear (observers, dog handlers, crews) stayed on the near model at any distance.

| Raven rifleman | near | middle | far | distant |
| --- | --- | --- | --- | --- |
| before, corners | 56,900 | | 13,600 (4,700 triangles) | |
| now, corners | 56,900 | 13,200 | 6,100 | 2,300 |
| now, triangles | 22,900 | 10,000 | 5,300 | 1,800 |

- From the middle level on, corners are shared where the surface bends little (`soft()` in `export6.py`): a facet is smaller than a pixel or two there.
- The coat's skirt is never simplified. Before, its slit gaped from 16 m on and showed the dark lining.
- Soldiers with add-on gear change levels too; the gear is measured on the near model (`SoldierKit.Full`). Shadows use the level he wears.
- The near model is unchanged. `lod.py` (project files, `ravenfield-mod/docs/soldiers/source-2/`) draws the levels as large as the screen shows them and compares them.
- `SoldierKit.Count()` says how many soldiers wear which level and the triangles drawn, for a test lab.

Status 0.85.20.397: Built, Automated-test verified, measured in the separate copy on 31 Dec (Mountain Base, 30 Ravens in view, 1280x720): 25 ms a frame before, 21 ms now; Raven costs about 0.75 ms more than the game's own soldier, before about 3. No visible jump at the borders in still pictures, add-on gear sits right. Not tested: 1080 lines, the switch through a scope.

## Winter uniforms (`SoldierWinter`, `SoldierKit.DressTeams`)

Nick, 2 Jan 2027, for the Arctic radar map: winter uniforms for both sides. The player's side is white, the enemy gray with helmet, shoulders, upper arms, upper back and trim in his color (all white he was much harder to see). Gear keeps the team's color, whatever faction and color is picked; job gear keeps its own colors, the marksman's cloth strips turn white.

- A map switches them on: its plugin calls `RavenfieldController.OwnMaps.SetWinter(sceneName, true)` once (by reflection), with the `sceneName` of its map entry. Only Reloaded's own maps count.
- The team is dressed in the match only. The army setup, team files and the kept choice never see the winter skins. Other packs' soldiers and the game's own stay as they are.
- White goes by the player's side, so on the red side the red team is white.
- The paints are 12 more color tables in `soldiers.bin` ("olive/white", "red/pale", ... from `winter()` in `p6.py`); the meshes are shared. Shoulders, upper back and upper arms have a paint of their own (`yoke`), the same as the uniform's everywhere except on the winter enemy; `export6.py` cuts that seam after simplifying, so it can't gape. Pictures: project files, `ravenfield-mod/docs/soldiers/winter/`, drawn by `win.py`.

The first version (enemy in a paler gray, no red shoulders) ran in the game with .586; both sides looked white. Drawn at 50 m (`apart2.py`, color difference CIEDE2000, front / behind):

| Enemy | friend to enemy, before | now | enemy to snow, before | now |
| --- | --- | --- | --- | --- |
| Raven | 18 / 19 | 26 / 25 | 30 / 31 | 39 / 38 |
| Irregulars | 11 / 13 | 21 / 20 | 26 / 28 | 36 / 35 |

Status of the grayer enemy: Built, Automated-test verified. Untested in game; the snow's real brightness has to be looked at on the Arctic map.
