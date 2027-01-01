# On-foot crosshair (0.85.20.391)

Nick 31 Dec 2026, on the pictures (`approved.jpg`): "Okay yeah that sounds good". Status: Built, Automated-test verified (rules), drawn by the real code outside the game (`built-m4.jpg`, `built-all.jpg`), UNTESTED IN GAME.

Rifle four lines and a dot, SMG/pistol shorter, machine gun longer and wider, shotgun a ring as wide as its spread, launcher corners, sniper/knife/tools only the dot. Opens with spread, sway and steps; gone while sprinting, aiming, on ladders and in menus.
Setting: HUD, "Crosshair on foot" (`Reticles.Crosshair`: Modern, fixed shapes, None). It replaces `Reticles.OnFootReticle`, so it is on for everybody. Color, size and opacity are the reticles'.

Your bullets leave along the barrel, not through the middle of the screen. So the crosshair sits where the barrel points (smoothed, at most 90 px off the middle at 1080p) and the gun laser lies in it. This is a deviation from the pictures, which show it exactly in the middle.

Trial of 0.85.20.390 in the separate copy (31 Dec): hip shots of the M4 and M21 land 0 to 4 px from the crosshair at 10 and 50 m, laser within 1 px. Looking 30 degrees down the barrel points 59 px below the middle.
Fixed in 0.85.20.391, not run yet: Thumper, Hydra and Javelin tilt their tube upward on purpose and pushed the crosshair 36 to 60 px up; launchers now count by how you hold them. The Garand gets lines (no scope), the Carl Gustav corners (warhead), snipers' dot follows the barrel, and the limit off the middle went from 60 to 90 px for looking steeply down.

Nick on 0.85.20.397 (31 Dec): "the crosshair works good, but sometimes it will get stuck halfway if I'm running/walking and shoot before it has time to set". Cause: it waited in place while you fired, also when the gun was still coming up from a sprint. 0.85.20.399: it always sits at the gun's calm rest (learned per gun while nothing moves it), the barrel's movement only opens it. Trial in the separate copy (1 Jan): the bug happened in .397 (M4 47 px off after 5 s) and is gone in .399 (4 px; M21 and RK-44 1 px); hip shots within 2 px.
0.85.20.400: a gun's rest is only learned while it lies still (the M4's first draw moved it up to 15 px for half a second), and the M4 and M21 no longer share one. NOT RUN IN GAME.
Trial of 0.85.20.400 (1 Jan): M4 and M21 first draw within 0.5 px, 0 px off after sprints. Open: the M4 opens to about 24 px during its reload and was still open 5 s after the last shot; not intended, cause unknown, 0.85.20.401 only adds the log line for it.

## What to look at
0. Sprint, stop and fire at once, hold the trigger until empty, let it reload; the same out of a walk and out of aiming. It must sit in its usual place the whole time and close again. A `[Crosshair] ... stays open at N px` line (0.85.20.401) says what holds it open.
1. `[Crosshair]` lines in the log: the shape per weapon, and how far each barrel points from the middle at rest. A large number (over 30) needs a look.
2. Fire single shots from the hip at a wall at 10 m and at 50 m, level and looking 30 degrees down: do they land in the crosshair?
3. Walk, turn, jump, hold the trigger, reload, switch weapons: it should open and close calmly and never wander.
4. Sprint and aim: gone at once, back at once. Second weapon (M203, M26), shotgun, launcher, knife, grenade.
5. With the laser on: laser and dot in one place, from the hip and while aiming.
6. Settings preview on the "Crosshair on foot" row.
