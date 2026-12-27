# Switch between squadmates: test run for 0.85.20.55

Spec Ops, single player, Native and Enhanced. Contains 0.85.20.54 (squad specialists).
Status: Implemented, Built, Automated-test verified. **Untested in game.**

**How:** on foot, hold D-pad up (keyboard: hold H and point with the mouse), pick a soldier, release. A tap on D-pad up is still
fire mode; in Spec Ops it now acts when you let go. Switch it off in More Match Settings, YOUR SQUAD, "Switch between squadmates".

You and he trade places, weapons, ammo, health, name and squad job. Your grenade and binocular slots stay with you.
You stay in command, whoever you are playing.

Limits: both of you on foot, not within 3 s of being hit, 5 s between switches. The wheel says why someone can't be picked.

## What to look at

1. **The soldier you leave behind** (the part most likely to need work). He should take cover within 10 m or stay put, shoot
   back, and come after you about 8 s later. An order to the squad should move him at once.
2. The camera flight: quick enough, and do you always know where you are? Try 5 m, 50 m, and from inside a building.
3. The new soldier: right weapon in your hands, right ammo, aiming and reloading work, no drop or fall damage on arrival.
4. Switch during a firefight: enemies should go on shooting at the place you left, not turn to where you went.
5. Switch to a specialist (medic, drone operator, anti-tank) and use his job. The one you left should wear the right gear.
6. Switch, then get killed: the takeover should give you the next soldier with the right name.
7. Switch twice and board the extraction helicopter with everybody.
8. Night mission with night vision on: still on after the switch.

Logs: "[Switch]" lines in BepInEx/LogOutput.log, "squad switch" in BepInEx/so01/enhanced-*.txt. Claude reads these from the laptop.

## Known limits of this first version

- No switching to or from a soldier in a vehicle. Inside one vehicle the seat wheel already swaps seats.
- A changed fire mode (semi / auto) goes back to the weapon's own setting after a switch.
- With Map button = Hold and the tactical map off, hold D-pad up still opens deployment, so only the keyboard key switches.
- Off in co-op.
