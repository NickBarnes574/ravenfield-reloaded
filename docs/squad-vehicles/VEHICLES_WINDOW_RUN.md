# Vehicles window and simpler orders (after 0.85.20.68)

It builds and its automated tests pass. **Not tried in the game yet.** The picture `vehicles-window-mockup.png` is a drawing made from
the code's sizes and colors, not a screenshot.

## What changed

- **Vehicles** on the squad wheel opens a window: vehicles around you on the left, your squad on the right. It replaces the sub-wheels.
- **Tactical map:** only for looking when you have the PDA. Quick orders are on the squad wheel, planning is on the PDA.
- The map still takes orders where the PDA can't: Battle and other modes, radio operator down, while you sit in a vehicle, or out of the
  beacon's reach.

## What to try

1. Hold LB, choose Vehicles. Move through the vehicles, press A, send two soldiers in one after the other, call one back.
2. LB and RB change the vehicle while you stay on the soldiers. X = everybody in, Y = everybody out.
3. The same with the mouse. F must not make you leave your own vehicle while the window is open.
4. Open it while soldiers are shooting at you, and while you drive. The battle goes on behind it.
5. Spec Ops on foot: open the tactical map and press A or LB on it. It should only say where orders are given.
6. Get into a vehicle and open the map: the orders are back. The same in Battle.

Logs: `[Vehicles]` in `BepInEx/LogOutput.log`, "vehicles open" in `BepInEx/ux05a/input-trace.txt`.
