# Frame time: 0.85.20.361 against 0.85.20.395 (run 31 Dec 2026)

Seen in trials of 31 Dec 2026, three minutes of a Spec Ops battle each, never the same battle: .361 17-19 ms, .390 18.4-20.2 ms,
.395 21.9-23.6 ms a frame. Unknown so far: a real slowdown, a busier battle, or the test script's own work.

## Result
Same scene on Mountain Base 0.14.2, 30 enemies in view, nobody shooting, 1280x720, on mains, 60 s each: .361 23.47 and 23.35 ms, .395 23.47
and 23.57, .390 23.48. **No slowdown.** The old numbers: .361 on mains, the others on battery and with more enemies.
Costs inside .395: enemies in Raven red 23.4-23.9 against 20.4-20.7 in the game's own skin (410,000 against 78,000 triangles for 30 of them);
flashlight 1.9-2.1; all of Reloaded's Update 0.4-0.6; its LateUpdate 0.44; crosshair 0.25; effects 0.18; laser, spotting, OnGUI within the noise
(those five one round only, the laser three). Without Update the 95th percentile falls from about 32 to 26.5 ms: cause unknown.
Not measured: a real battle, battery against mains. Logs: laptop, Downloads/Ravenfield_Sounds/lowpoly-weapons/perf395.

**0.85.20.397** (four levels of detail, same scene, on mains, flashlight on): .395 25.13 and 25.03 ms, .397 21.14 and 21.00. Raven red now costs
about 0.75 ms more than the game's own skin, the flashlight 0.4. Logs: run397.

## What the code comparison says (reading only, no measurement)
- Nothing new searches the scene or loads files every frame. New per frame: the crosshair (one ray, about 12 rectangles), spotting
  marks (only while somebody notices you), one more ray setup for the laser. Expected to be small.
- First suspect: since .371 the red side wears our own soldiers by default (before: whatever the preset had). That is more geometry and
  job gear on up to 56 enemies. It costs drawing, not script time. Check: which skins both sides wore in the .361 and .390 runs.
- .390 to .395 changed almost nothing that runs in a battle. If .395 really is slower than .390, look at the scene or the test script first.

## Scene
Same map version, seed, weapons, graphics settings, window size and power source (on mains). Player invulnerable, standing on one spot
with one view. Bots alive, but fixed in number and place, nobody shooting (first part). No pictures, no file writing and no other lab
work while measuring. Vsync and frame cap off in the separate copy, otherwise the cap hides differences. Wait 30 s before measuring.
Per block: average, median, 95th percentile, worst frame, soldiers on screen, triangles if readable.

## Part A: build against build
.361, .395, .361, .395, .390: 60 s each in the same scene, enemies in the same named skin in every start (Eagle olive / the game's own).

## Part B: switched off one at a time, inside one start of .395
Blocks of 10 s, each compared with the "all on" block before and after it, whole round three times:
1. Red side: our soldiers against the game's own (`SoldierSides` red = game; needs a new spawn, so as its own pair of blocks).
2. Crosshair: HUD setting "Crosshair on foot" = None (`Reticles.FootStyle`).
3. Spotting: `SpotIndicators.broken` = true by reflection, with one guard noticing the player during both blocks.
4. Laser and light off. 5. Low-poly effects off, with a gun firing in both blocks.
6. All of Reloaded's OnGUI, then its Update ([Debug] PerfTrace times Reloaded.Update, LateUpdate, OnGUI and Hud.Tick).

## Reading it
A difference counts when it is over 0.5 ms and has the same sign in all three rounds. Then fix that part and repeat only its pair.
