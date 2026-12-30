# SO-05 drones: test run for 0.85.20.52

Build: 0.85.20.21 = 0.85.20.20 + fixes from Nick's 24 Dec runs (everything in 0.85.20.19 and 0.85.20.20 is still there).
Status: Built, Automated-test verified (all suites pass). **The 0.85.20.21 changes are untested in game.**

## 0.85.20.300: detailed drone models, no camera clipping, new feed screens (30 Dec)

On top of 0.85.20.293. Status: Built, Automated-test verified (all suites pass). **Untested in game; the pictures
below are offline previews, not game screenshots.** Previews: project files ravenfield-mod/docs/so-05/so05e-preview/.

- **Camera clipping (FPV):** the feed camera no longer draws your own drone (its props and warhead swept through the
  picture). The drone is hidden only for the feed's own render, so others still see it.
- **More detailed models** (still built in code, no assets; geometry in tools/drone_models/spec.py, written into
  DroneMeshes.cs by emit.py, previews by render.py):
  - FPV: separate arms, motor bells and stators, wiring, FC/ESC stack with LED, battery with straps, buckles and
    lead, camera cage and lens hood, receiver whips, warhead with ogive nose, tail fins and ties.
  - Bomb drone: two-plate hub, folding clamps, ESCs, motor lights, braced landing gear, small gimbal, and a rack with
    all three bombs; each drop takes one off the rack.
  - Recon drone: arm hinges, obstacle sensors front, rear and below, side vents, GPS bump, a 3-axis gimbal.
  - Props are tapered (wide root, narrow tip).
- **CRT filter (Nick, 30 Dec):** the FPV feed looks like an analog tube: strong scanlines, animated static, a slow rolling band, a faint flicker and dark rounded corners; the bomb and recon HD feeds get fine scanlines and a little sensor noise. Static grows as the link weakens.
- **Feed screens:** the FPV keeps its analog racing look, now with a vignette, heading, REC mark, sidebars and a
  battery bar. The bomb and recon drones get a clean digital HD feed: status bar (mode, REC timer, link bars,
  battery), compass ribbon with the home direction, gimbal pitch, focus brackets, zoom level and a telemetry row
  (H, D, H.S, V.S, bombs). The bomb drop point is a white impact mark (corner brackets, centre cross, "IMPACT n s") instead of the yellow circle (Nick, 30 Dec). Deviation, documented: the feed is the drone's camera picture, so it uses its own
  diegetic layout (token colours and type sizes only, no Kit panels).

### Check
1. Fly the FPV in flight mode and dive: no props or frame in the picture.
2. Bomb drone: three bombs under it; drop one, then look at it from your soldier: two left.
3. Bomb and recon feeds: the new HD layout; nothing overlaps the button hints at 16:9, 16:10 and 21:9.

## 3 bombs, and bring a drone back (27 Dec, rides in the next combined build)

On top of 0.85.20.69. Status: Built, Automated-test verified (all suites pass). **Untested in game.**

- The bomb drone carries 3 bombs (was 2). The feed shows BOMB n/3.
- **Return:** A (keyboard R) in the feed, or "Return" on the wheel while a drone is up. It flies back at 15 m, comes
  down to whoever launched it (you or your squad's drone operator) and goes back in the kit: the count goes up by one
  and a bomb drone keeps the bombs it still had (with a fresh battery). The next launch of that type uses it first.
  The feed shows RETURN; press A again or move the sticks to take over. An FPV is disarmed on the way back.
  Leaving it (B), self-destruct (Y) and "Land" (your operator) stay as they were.

### Check
1. Drop one bomb, press A, let it fly home. The wheel count goes back up; launch it again: BOMB 2/3.
2. Press A on a recon drone, then B to your soldier: it should still come back on its own.

## Enemy attack drones pick their target (27 Dec, rides in the next combined build)

On top of 0.85.20.66. Status: Built, Automated-test verified (all suites pass). **Untested in game.**

Nick, 27 Dec: attack drones only ever went after the player; they should go after players and AI, whichever is the
better target.
- Bomb and FPV drones now look at everyone on your side they can see (120 m, line of sight), every 2 seconds, and
  go for the best target: a group counts most (each other soldier within 6 m), then out in the open, a soft vehicle
  for an FPV, nearer, and the player a little more than one AI. A bomb drone ignores anyone under a roof.
  It keeps its target unless another is clearly better, and never switches mid-dive.
- Nobody in sight: as before, it flies to the last known contact and searches there.
- They no longer leave just because you went down; only when your whole side is gone.
- Log lines: "<drone> picks <name> as its target", "detonated (reached <name>)".

## What changed in 0.85.20.52: enemy drone operators

On top of 0.85.20.51. Status: Built, Automated-test verified (all suites pass). **Untested in game.**

Nick, 26 Dec: dedicated drone operators instead of every enemy having drones.
- Each mission has 1, 2 or 3 enemy drone operators (Light, Standard, Heavy). They are ordinary defenders, picked
  from the native defenders (never garrison soldiers) more than 250 m from your insertion. Nothing marks them.
- Every enemy drone comes from an operator, observation drones included. An operator flies one drone at a time and
  launches bomb and FPV drones at contacts 60-450 m away from where they stand (before: any alerted soldier within
  300 m). The drone takes off from the operator, so you can trace where it came from.
- Kill an operator and their drone in the air falls, they launch no more, and the radio says "Their drone operator
  is down." When an operator's observation drone is shot down, they can launch an attack drone instead.
- The limits per mission (observation, bomb, FPV) are unchanged.
- Log lines: "drone operator N: <name>", "... flown by <name>", "launched by operator <name>", "operator ... killed".

### Check
1. In the drones log, find the operator names at the start of the match.
2. When a bomb or FPV drone comes at you, look where it came from. Kill that soldier: the drone should fall.

## What changed in 0.85.20.42

On top of 0.85.20.41 (Nick, 25 Dec). Status: Built, Automated-test verified (all suites pass). **Untested in game.**

- **Mode switches ease in and out.** Into flight, the FPV starts from the speed it had and builds up over about
  3 seconds, with the pitch and roll rates growing from 40 % to full. Back to hover, it slows down over about
  2 seconds instead of stopping dead.
- **Range doubled for every drone:** recon and bomb 600 m (static from 500 m), FPV 1200 m (static from 1000 m).
  Also fixed: the FPV feed showed static from 250 m even though its link reached further.
- **FPV hover camera is fixed** (10° down). RS left/right still turns; RS up/down no longer tilts the camera.

### Check
1. FPV: press X in a hover. It should pick up speed smoothly, not jump. Press X at full speed: it should slow down
   over a couple of seconds.
2. In hover, push RS up and down: the view shouldn't tilt.
3. Fly a bomb drone about 500 m out: static starts there, not at 250 m.

## What changed in 0.85.20.41

Built on top of the garrison build 0.85.20.40 (IM-02), so it has everything in that build too. Status: Built,
Automated-test verified (all suites pass). **Untested in game.**

- **Launch, every drone:** you see your soldier toss the drone in third person and watch it climb 10 ft (3 m), about
  2 seconds in all, then the feed starts. Your soldier stands still during it.
- **FPV safety:** the FPV arms once it is 10 m from you. Until then the feed shows SAFE, bumping into things only
  slides, and RB tells you it isn't armed yet. Y before arming drops it without a blast.
- **FPV hover mode (the start):** flies like the bomb drone. LS moves, RS looks, RT up, LT down. 16 m/s.
- **FPV flight mode:** X (keyboard Q) switches between the modes. Flight flies like our planes: LS up/down is the
  throttle (centre = cruise 26 m/s, up = 40, down = 14), LS left/right the rudder, RS pitch and roll, and banking
  turns it. A dive speeds it up (to 55 m/s), a climb slows it, and when it gets too slow the nose drops.
  Keyboard: W/S throttle, A/D roll, mouse pitch and rudder.
- The "FPV flight mode" setting (Helicopter/Acro) is gone: the two in-flight modes replace it.

### Check
1. Launch each drone type: soldier in third person, the drone rises about head height above you, then the feed.
2. FPV: it starts hovering (HOVER on the feed). Press RB right away: "not armed yet". Fly 10 m away: ARMED.
3. Press X: FLIGHT. Throttle up, bank and pull to turn, dive at a target. Press X again: it brakes to a hover.
4. Launch an FPV and hit a wall next to you on purpose: it should slide, not explode.

## What changed in 0.85.20.32

- **An enemy FPV hit now really kills you.** 25 Dec logs: your FPV killed three soldiers outright, but an enemy FPV
  reaching you logged "you survived": the Spec Ops player has the game's hero armor, which caps any one hit at 40.
  The direct hit is now scripted damage, which skips that cap (real invulnerability still applies).

## What changed in 0.85.20.31

- **FPV: the thumbsticks fly it, like our helicopters** (Nick, 25 Dec: triggers for height felt awkward, no way to
  dive). For the FPV only, RT/LT no longer do anything and there is no height hold: **LS up/down = collective**
  (centre = hover power when level, up = more to full, down = less to none), LS left/right = turn, RS = pitch and
  roll, the tilt stays. Pitch down to speed up and dive; pitch up to brake and climb (the frame flares like a flat
  plate when air hits its underside). Full collective at a steep tilt cruises near 39 m/s. Bomb and recon drones
  still use RT up / LT down. Keyboard: W/S pitch, A/D roll, mouse yaw, Space/Left Ctrl collective.

## What changed in 0.85.20.30

- **FPV flies like our helicopters** (Nick, 25 Dec: the self-levelling "springing back to centre" felt weird). The
  Angle mode is replaced by **Helicopter** (default), the same scheme as Reloaded's Standard helicopter controls:
  LS up/down = climb/descend (holds height when centred), LS left/right = turn, RS = pitch and roll, and the tilt
  **stays where you leave it**. RT/LT also climb/descend. Invert flight pitch (Vehicles setting) applies.
  Keyboard: W/S pitch, A/D roll, mouse yaw, Space/Left Ctrl climb/descend. Acro unchanged. OSD mode shows HELI.

## What changed in 0.85.20.29 (SO-05d: models, feed screen, FPV flight)

Status: Built, Automated-test verified (100 drone model checks, all suites pass). **Untested in game.**
- **New models** for all three drones, ours, built in code (no Workshop files): FPV = 7-inch X quad with the battery
  on top and an RPG-style warhead slung underneath; Bomb = heavy hexacopter on skids with the bomb on a rack (the bomb
  you see is the one that drops); Recon = compact folding-arm quad with a gimbal camera. Enemy drones use them too.
- **Feed screen**: an FPV-style OSD instead of the panel: flight time, throttle or height, mAh used, speed, pack and
  cell voltage, RSSI, LQ, distance home, bomb count, a horizon line that rolls and pitches, centre crosshair, mode
  (ANGLE / ACRO / AUTO / RTH / HOLD), blinking ARMED / LOW BATTERY / RSSI LOW, scanlines and video tears as the
  signal fades. The bomb impact ring and the hint bar stay.
- **FPV flight**: hand flown with momentum and gravity, up to about 40 m/s (was 28), link range 600 m (others 300 m),
  battery 75 s (was 60).
  - **Angle** (0.85.20.29 only; replaced by Helicopter in 0.85.20.30, see above).
  - **Acro** (More match settings > DRONES > FPV flight mode): full rotation, no levelling, RT is raw throttle, LT an
    air brake. Keyboard like the Workshop mod: W/S throttle, A/D yaw, mouse pitch and roll.
  - RB detonates, B back, Y self-destruct, as before. Bomb and recon controls are unchanged.
- Check: fly each model past a friend and look at it from outside; read the OSD numbers; try the FPV in both modes,
  fast passes, a dive onto a vehicle and a crash into the ground; does the camera see the warhead tip at the bottom.

## What changed in 0.85.20.28 (on 0.85.20.27, faster loading)

- **Enemy drones are no longer marked for you.** 0.85.20.20 marked any enemy drone you could hear and see, and an
  FPV when it dived. Now you spot them yourself: aim at one and tag it as usual (binoculars or the spot button); the
  marker follows it until it dies. Listen for the buzz and the FPV whine.
- **An FPV detonating within 3 m of a soldier on foot kills outright** (you, your squad or enemies, so your own FPV
  too), on top of the blast. Vehicle damage is unchanged.

## What changed in 0.85.20.21

- **Enemy drones in every match.** In 0.85.20.20 they only worked in the first match after starting the game (the
  mod never reset between matches; the second match's observation drone hit a NullReferenceException and enemy
  drones stayed off until a restart). Check: two or more Enhanced matches in a row, enemy drones in each.
- **Defender limit 40 -> 56** (single player; co-op stays 32). Long missions start with 31 to 37 native defenders,
  which left no room for garrisons, mortar spotters, road ambushes, response squads or the attack helicopter.
  Light/Standard/Heavy budgets (8/12/20) are unchanged. Check: "skip garrison ... defender cap" should be gone
  from long missions, and fps should stay playable (perf lines are in the enhanced log).
- **Drone controls** (your call): **RT up, LT down** on every drone (analog: press harder to climb faster),
  **RB = action** (tag / drop bomb / detonate), **R3 = zoom toggle** (recon and bomb; zoom had to leave LT).
  Holding RB/LB to climb didn't work in 0.85.20.20 at all: the mod consumed the button each frame, so a held
  bumper only counted for one frame. The trigger axes are read directly now.
Logs write themselves to `BepInEx/so05/drones-*.txt`. I read them from the laptop, no need to copy anything.

## Settings (Instant Action, Spec Ops, More match settings)

- **DRONES** section: turn **Drones** On. Recon, Bomb and FPV drones default to 2 each per mission (0 to 5).
  Works with Mission = Native or Enhanced. Single player only for now.
- **ENHANCED SPEC OPS: ADVANCED**: Enemy observation / bomb / FPV drones, all On by default with Mission = Enhanced.
  Light = 1 observation drone. Standard adds 1 bomb drone. Heavy = 2 observation, 1 bomb, 2 FPV.

## Your drones

1. Hold **LB** (squad wheel): "Launch recon drone (2)" etc. It lifts off over you and the view switches to its camera.
   Or raise binoculars and hold LB (call-in wheel): it flies itself to where you looked. Keyboard and mouse: right
   click on the tactical map. Any stick input takes over from the autopilot.
2. Flying: LS move, RS look, RT up, LT down, RB action, R3 zoom, Y self-destruct, B back to your soldier.
   Keyboard: WASD, mouse, Space up, Left Ctrl down, right mouse zoom, left mouse action, X self-destruct, E back.
3. Check:
   - **Recon**: RB tags what's under the reticle; enemies in view for 2 s get tagged for 20 s. Press B: it keeps
     circling that spot and tagging until the battery runs out. Hold LB again: "Fly recon drone" takes you back.
   - **Bomb**: the orange ring shows where a bomb would land. RB drops one (2 per drone).
   - **FPV**: fast; flies where you look. Crash it into an enemy or vehicle, or RB. Light vehicles should die,
     armor should drop to about 40%.
   - Battery and signal: the panel top left. Past 250 m static grows; at 300 m it flies itself back.
   - Your soldier stays put. If your soldier is hit, the edges flash red and you're pulled back after 2 s.
   - Enemies that hear your drone look up at it. Alerted enemies can shoot it down, but rarely.
   - You can shoot your own drone if you try; explosions near it hurt it.

## Enemy drones (Enhanced)

- **Observation drone** circles a garrison or objective. If it sees you for 3 s: radio warning, nearby enemies
  alerted, the hunter-killer team comes (Standard and Heavy), no stealth victory. Shoot it (about 2 rifle hits).
- **Bomb drone** (Standard and Heavy) comes about a minute after the enemy is alerted, hovers over you and drops
  grenades. Get under a roof or shoot it.
- **FPV** (Heavy) dives at you or your vehicle from about 70 m. Listen for the whine; no marker unless you tag it.
  A hit on you on foot is lethal. One shot kills it (it explodes where it is).
- You and your squad can shoot enemy drones; your squad only notices the ones close enough to hear.
- Tag an enemy drone by aiming at it and spotting; it isn't marked automatically.

## Please try

- One Native match with Drones On: launch each type once, from the squad wheel and from binoculars.
- One Enhanced Heavy match: let an observation drone spot you, then stay in contact a while for bomb and FPV drones.
- Keyboard and mouse: launch one from the tactical map and fly it a little.

## What I'll look for in the logs

Launches, autopilot hand-over, tags, bomb hits, FPV detonations and vehicle damage, simulated shots, reports, launch
skips with reasons, and any "STOPPED" line. Known unknowns: whether rifle bullets actually hit the drone collider,
whether the mortar round detonates cleanly in mid air (FPV RB), how the feed camera looks (sky, post-processing),
and whether the bomb drone's grenade is the army's frag.
