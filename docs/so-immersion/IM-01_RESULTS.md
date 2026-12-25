# IM-01 test results (0.85.20.39, 25 December 2026)

One unattended run on Woodedhills, Mission = Native, 15:41 to 15:54 local time, 32 defenders. No errors, and no test
soldiers or helicopters left behind. Raw log: `runs/0.85.20.39/so01/` in the project files. "Confirmed" below means seen in
the run; "from the code" means read in the game's code and consistent with the run, but the fix has not been tried in game.

| Test | Result | What it means |
|---|---|---|
| P1 fixed guns | FAIL, 0 of 13 stayed 20 s | The cause is found and the fix is small. |
| P2 taking soldiers away and bringing them back | Clean in 6 of 6 rounds; 2 rounds over the 8 ms limit | Usable, one soldier per frame. |
| P3 helicopter landings | 16 of 20 (pass mark 90%) | Landing works. The route in does not. |
| P7 cost | Partly measured | Our Spec Ops systems cost almost nothing on this map. |

## P1 Fixed guns
- 8 of 13 soldiers walked to the gun and sat down (4 to 41 s). The other 5 started 70 m or more away, ran out of the 45 s
  limit and were seated directly, which worked every time. Nobody became alert.
- All 13 got out within the 20 s watch. For the first six, whose start time is known, the log gives about 19 s of sitting each time.
- Cause, from the code: a calm soldier on base patrol keeps asking for a walking route, also while seated. The game treats
  the gun as a car that has a route and is not moving. On the fourth "stuck" event it orders the squad out
  (`AiVehicle`, `PushAntiStuckEvent`, `Squad.ContinueOnFoot`). That adds up to 2.5 + 3 x (1.8 + 3.5) = 18.4 s, which
  matches the run.
- Fix for IM-02: give the gunner his own squad with `allowAutoLeaveVehicle = false` (native Spec Ops vehicle crews do the
  same) and an order that does not send him walking. Seat him directly while the garrison is out of sight.
- Acceptance for IM-02: gunners still seated after 5 minutes unalerted, and they fire when alerted.

## P2 Withdrawal
- No kills, objective changes or alerts in any round; living soldiers 32 before and after. Reused soldiers created no new objects.
- Slowest creation 13.2 ms (the first new soldier) and 8.2 ms (the first reused one); the other rounds took 4.1 to 7.1 ms. Removal took at
  most 0.7 ms. IM-02 should create one soldier per frame, and never during a fight in view.

## P3 Helicopter landings
- Every flight that reached the landing stage landed (16 of 16), usually in 48 to 60 s. One took 145 s.
- The 4 failures never got near the landing spot. Each stopped dead 3 to 6 s after its start, 756 to 848 m out, and hung there for the
  full 150 s. Three were pushed upward 25 to 35 m in the last seconds before stopping, which is what sliding up a hillside looks like.
- Likely cause, from the code: the start height comes from the game's `CalculateFlightAltitudeLimit`, which only looks along slanted lines
  from the landing spot. It answered 40 m, the minimum, for all four failed flights, so it saw no high ground. Not proven: the
  log has no ground heights.
- Correction: the audit and run list suspected drift during the final descent. This run does not support that.
- The player's own helicopter delivery (SO-03) uses the same calculation, so it can fail the same way.
- Fix for IM-05a: measure the ground straight down along the whole route, fly above the highest point, and choose a direction with clear ground.
- Not tested: Workshop helicopters. The army in this mission had only the built-in ones.

## P7 Cost
- 33 to 37 fps, 1% low mostly 17 to 23 (12.7 once, as the tests started), with 32 to 38 defenders.
- Per frame, on average: soldier body 0.85 ms, soldier thinking 0.24 ms, sight checks 0.19 ms. All our measured Spec Ops systems
  together: about 0.04 ms.
- A frame takes about 28 ms at 35 fps, so what we measured explains under 2 ms of it. The rest was not measured. It may be drawing,
  animation or physics.
- Consequence: making soldiers think less would gain little here. Fewer visible soldiers may still help, so the plan of garrisons that
  appear on approach stands, but its fps gain is unproven.
- Not measured: total memory (the reading was always 0; game-managed memory was 245 to 304 MB), a second map, and Native against Enhanced.

## Effect on the plan
- IM-02 can go ahead with the gunner fix above, and must measure fps with and without the approach rule.
- IM-05a stays after IM-02 to IM-04 and needs the route fix plus a repeat of the 20 flights, with Workshop helicopters.
- P4 to P6 remain with IM-03, IM-04 and IM-05b.
