# PDA command view and fire support: test run for 0.85.20.65

Spec Ops, single player, Native and Enhanced. Status: Implemented, Built, Automated-test verified (rules only). **Untested in game.**

**Before you start:** in More Match Settings, **PDA command view** is on by default. **Fire support is off by default**: turn it on for
all strikes. Budget: six calls per mission in total, 0 to 5 of each type, never unlimited. Types: docs/fs-01/FIRE_SUPPORT_TYPES.md.

**Open it:** D-pad right on foot, or hold LB and pick PDA. On the keyboard press P (`PdaKey`). It needs a living radio operator (or
whoever picked up the radio). View is the tactical map again (hold: deploy), as before the PDA. The D-pad no longer leans; the keyboard still does.

**The beacon (27 Dec):** the PDA needs a beacon, and so does fire support. Your radio operator carries one. Hold D-pad right (keyboard: hold P)
to set it up in front of you; he has to be within 40 m. After 4 seconds it is online. The PDA opens only within 500 m of it (less on
small maps), shows only that circle, and fire support lands only inside it, also when called with binoculars. To pick it up, stand
next to it and hold X (keyboard: your Use key), or hold D-pad right / P within 5 m, as any soldier you play. You then carry it yourself,
so you can set it up again wherever you go; the operator doesn't have to be near, but somebody must still have the radio. It is on the LB wheel too (More). Drones, vehicle drops by smoke and earned call-ins
from the LB wheel don't need it. With the PDA off in the match settings there is no beacon at all.

**The device (27 Dec):** the live view sits in a worn casing with a faint reflection on the glass. The screen comes on while your soldier raises
it. The green light means a good link to the beacon; it turns yellow near the edge of the beacon's range. The line at the top shows the
link, who has the radio and a distance scale; the button bar is the usual one, at the bottom of the screen. Check: no jump when the camera reaches the
screen, text readable at 1280x720, nothing important hidden by the casing.

| Controller | Keyboard and mouse | What it does |
|---|---|---|
| Left stick | Mouse or WASD | Move the view; the crosshair stays in the middle |
| RT / LT | Mouse wheel | Zoom in / out |
| D-pad up / down | Q | Who the order is for: whole squad, or one soldier |
| A | Left click | Send them to the crosshair. On a soldier: pick him. Hold and move away: the picked soldier looks that way |
| X | V | Add a waypoint (up to 6) |
| Y | G | Follow me / call him back |
| Hold LB | Hold right click | Orders: capture or board, overwatch, suppress, surround, split, fall back, mark, and Fire (hold fire, ambush on your shot, silenced only) |
| Hold RB | Hold R | Support: fire support, vehicle drops, earned call-ins, drones |
| A, or keep pointing (0.35 s) | Left click | In a wheel: open the group you point at. B or E goes back one wheel |
| R3 | C | Center on you |
| B or D-pad right | E or P | Put it away (B first cancels a half-finished order) |

Overwatch, surround and smoke lines take two points: pick the order, move the view, press A.

**Guided strike:** raise binoculars, hold LB, pick Precision strike, and keep looking at the target until the bomb falls (about 5
seconds to the release, 10 to the impact). Look away for 2 seconds before the release and it is called off; you keep it.

## What to look at

0. The beacon: easy to set up and to find again (an icon shows the way once you are out of range)? Is 500 m the right size, and do you
   have to move it about once per objective?

1. Raising it: does he hold the tablet sensibly, does the camera go around his head, and is the step into the live view smooth?
2. The live view: trees, buildings, water, night maps, frame rate at full zoom out.
3. Coming back: first person view, sound, stance and weapon as before, also right after being hit. Nothing fires or jumps by itself.
4. Send the squad, then one soldier, then a route of three waypoints. Put the PDA away: does the route go on?
5. Overwatch, surround (does the ring match what you drew?) and suppress from the PDA.
6. A vehicle drop marked on the PDA, without a smoke grenade.
7. A smoke line between you and a camp: closed wall, right place, does it block their sight?
8. Artillery on a camp: spread, power, and the warning when friendlies are close (call it twice to confirm).
9. A guided strike on a building and on a moving vehicle; one where you look away early.
10. Kill the radio operator while it is open, then pick up the radio.

Logs: BepInEx/pda/pda-*.txt. Claude reads these from the laptop.

## Choices and limits

- Since 0.85.20.71 the view shows everybody in the open. Icons are only for enemies your side knows about: highlighted on the game's
  minimap, aimed at by a squadmate, or tagged. Before that, unknown enemies were left out of the picture, which looked like a fault
  (Nick, 27 Dec, about the mortar sight).
- The battle goes on while you look. Your soldier stands still, and a hit puts the PDA away at once.
- Artillery and the strike rule out a stealth victory; smoke doesn't.
- The strike uses the Skirmish airdrop plane. Off in co-op for now.
- Deviation from the design system: the tablet and the crosshair are world and overlay art, built in code from the tokens. No new assets.
