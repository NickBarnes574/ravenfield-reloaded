# Downed pilot and radar sabotage: rules and test run

Two optional objectives for Enhanced Spec Ops, no version number of their own (they go into the next combined build).
Status: Built, Automated-test verified. **Untested in game.** Single player, Standard and Brutal, not on tiny maps.
Settings: Advanced: enemy switches, "Downed pilot" and "Radar sabotage", both default On. A mission has each one about half the time;
Standard never has both. Neither can fail the mission or hold up the extraction, and neither has a timer.

**Pilot.** 1 to 2.5 minutes in, one of your army's aircraft lies burning somewhere, its pilot next to it. Enemies (3, Brutal 5) head there.
Revive the pilot (hold Use, 2 s). They follow you, take a free seat in your vehicle, and a helicopter picks them up at a landing zone 180 to 420 m
away. Reward: close air support, or paratroopers when your army has no attack helicopter.

**Radar.** A small mobile radar beside a flag that isn't an objective, guarded. Hold Use for 2.5 s to plant a charge (20 s fuse), or use
rockets, grenades or fire support. After that no enemy paratroopers or attack helicopters come for the rest of the mission, and one that is up
leaves. Reward: one more laser-guided strike when fire support has strikes on, else close air support or paratroopers.

## Test run
Turn "Main threats per mission" to No limit to see the effect on enemy aircraft more often.
1. Radar: the objective appears about 30 s in. Does it stand level, turn, and look right next to the flag? Do rifles do nothing?
2. Hold Use beside it: prompt "Plant a charge", progress, countdown in the objective line, then it blows up. The mast lies over the trailer.
3. Another mission: destroy it with a rocket or a strike.
4. Pilot: is the wreck on the ground, burning, with room around it? Does the pilot lie next to it and not inside it?
5. Revive the pilot. They must not appear in your squad list, but follow you.
6. Get into a vehicle and stop next to the pilot: they get in, and out again when you get out.
7. Within 120 m of the pickup the helicopter comes, lands, takes the pilot and leaves. You can't get into it.
8. Call the extraction with the pilot beside you: get in, the objective completes, and the helicopter doesn't wait for the pilot.
9. Let the pilot go down again after the revive: objective failed, mission goes on.

## Known limits
- If the pickup helicopter can't land, bringing the pilot to the pickup is enough; they then wait there. Without any landing zone the pickup
  is where you came in.
- The pilot is an ordinary soldier of your army with an ordinary weapon and 30% health.
- The radar is built from simple shapes in the dark theme colors, like the PDA beacon. There is no crewed anti-air gun.
- Not in co-op.

Code: SideOpsModel.cs (rules, tests/SideOpsTests.cs), SideOps.cs (places, guards, wrecks), PilotRescue.cs, RadarSabotage.cs.
Logs: "Side operations", "pilot rescue:" and "radar:" in BepInEx/so01/enhanced-*.txt.
