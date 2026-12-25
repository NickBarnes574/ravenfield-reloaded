# SO-08 enemy convoy: test run for 0.85.20.36

Status: Built, Automated-test verified (57 new checks). **Untested in game.**
Single player, Mission = Enhanced, Standard or Heavy density. Setting: More Match Settings, Enhanced Spec Ops: Advanced,
"Enemy convoy" (On by default).

What it does
- 70% of Standard and 85% of Heavy missions have one convoy (more often against an armored enemy, less against an
  airborne one). Maps without a 500-3000 m road between two flags never have one.
- About 25 s after you take control it forms up at a flag 300 m or more from insertion. HQ names the start, the cargo and
  the destination. It stays parked for 100-160 s, then drives at patrol speed.
- Standard: cargo vehicle (2 crew) and an armed escort (3 crew). Heavy: a second escort behind, an APC if the army has one.
  When the mission is already near 56 defenders it waits for room, then comes with fewer escorts.
- Attack it and the cargo drives on faster while the escorts turn on you.
- Done when the cargo vehicle is destroyed or your team takes it. Reward: close air support, or paratroopers when your
  army has no attack helicopter.
- If it arrives, only its own objective line fails. Living, alert crews rule out a stealth victory, like native patrols.

Check in game
1. The radio call and the "Optional: Destroy the convoy" line appear, and the marker follows the cargo vehicle.
2. The vehicles leave when the countdown ends, keep to the road and don't get stuck behind each other.
3. Under attack: escorts fight, cargo speeds up.
4. Destroy the cargo: objective complete and the reward is offered (binoculars, hold LB).
5. Let one arrive: the line fails and the mission goes on.

Logs: BepInEx/so01/enhanced-*.txt, lines with "convoy".
