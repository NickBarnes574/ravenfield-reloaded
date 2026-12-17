# SO-05 drones: test run for 0.85.20.20

Build: 0.85.20.20 = 0.85.20.19 (road mines and encounters) + SO-05 drones. Everything in 0.85.20.19 is still there.
Status: Built, Automated-test verified (77 new model checks, all suites pass). **Untested in game.**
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
2. Flying: LS move, RS look, RB up, LB down, LT zoom, RT action, Y self-destruct, B back to your soldier.
   Keyboard: WASD, mouse, Space up, Left Ctrl down, right mouse zoom, left mouse action, X self-destruct, E back.
3. Check:
   - **Recon**: RT tags what's under the reticle; enemies in view for 2 s get tagged for 20 s. Press B: it keeps
     circling that spot and tagging until the battery runs out. Hold LB again: "Fly recon drone" takes you back.
   - **Bomb**: the orange ring shows where a bomb would land. RT drops one (2 per drone).
   - **FPV**: fast; flies where you look. Crash it into an enemy or vehicle, or RT. Light vehicles should die,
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
- **FPV** (Heavy) dives at you or your vehicle from about 70 m. Listen for the whine; the red marker appears when
  it dives. One hit kills it (it explodes where it is).
- You and your squad can shoot enemy drones; your squad only notices the ones close enough to hear.

## Please try

- One Native match with Drones On: launch each type once, from the squad wheel and from binoculars.
- One Enhanced Heavy match: let an observation drone spot you, then stay in contact a while for bomb and FPV drones.
- Keyboard and mouse: launch one from the tactical map and fly it a little.

## What I'll look for in the logs

Launches, autopilot hand-over, tags, bomb hits, FPV detonations and vehicle damage, simulated shots, reports, launch
skips with reasons, and any "STOPPED" line. Known unknowns: whether rifle bullets actually hit the drone collider,
whether the mortar round detonates cleanly in mid air (FPV RT), how the feed camera looks (sky, post-processing),
and whether the bomb drone's grenade is the army's frag.
