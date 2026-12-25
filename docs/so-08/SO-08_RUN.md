# SO-08 enemy convoy: test run for 0.85.20.37

Status: Built, Automated-test verified. **Untested in game.** Replaces the 0.85.20.36 convoy (one trip, one destination).
Single player, Mission = Enhanced, Standard or Heavy density. Setting: More Match Settings, Enhanced Spec Ops: Advanced,
"Enemy convoy" (On by default).

What it does
- 70% of Standard and 85% of Heavy missions try to send one convoy (more often against an armored enemy, less against an
  airborne one).
- Route: a loop past up to 8 flags a car can reach, in an order that doesn't cross itself, repeated until the convoy is
  dealt with or the mission ends. Skipped: flags more than 40 m from a road (ships, islands), more than 10 m above or below
  one (underground), not connected by land, or within 150 m of insertion. With fewer than two such flags it uses the
  game's own car patrol loop. Main objective flags can be on the loop, but it never forms up at one.
- About 25 s after you take control it forms up 300 m or more from insertion and stays parked for 100-160 s. Then it drives
  at patrol speed and halts 45 s at every second stop (every stop on a loop of 2 or 3).
- Standard: cargo vehicle (2 crew) and an armed escort (3 crew). Heavy: a second escort behind, an APC if the army has one.
  When the mission is already near 56 defenders it waits for room, then comes with fewer escorts.
- Attack it and the cargo drives on faster without halting while the escorts turn on you. If nobody sees you for 90 s the
  escorts rejoin and the convoy goes back to its loop.
- Done when the cargo vehicle is destroyed or your team takes it. Reward: close air support, or paratroopers when your
  army has no attack helicopter. It can't be missed; at the end of the mission it simply stays open.
- Living, alert crews rule out a stealth victory, like native patrols.

Check in game
1. The radio call and the "Optional: Destroy the convoy" line appear, and the marker follows the cargo vehicle.
2. The vehicles leave when the countdown ends, keep to drivable ground and don't get stuck behind each other or when turning.
3. It halts at some stops, drives on and starts a second lap.
4. Under attack: escorts fight, cargo speeds up. Get away for 90 s: they drive on together.
5. Destroy the cargo: objective complete and the reward is offered (binoculars, hold LB).

Logs: BepInEx/so01/enhanced-*.txt, lines with "convoy" (the loop, skipped flags and why, laps, stuck vehicles).
