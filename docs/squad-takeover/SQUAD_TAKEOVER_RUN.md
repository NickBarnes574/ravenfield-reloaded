# Spec Ops squad takeover: test run for 0.85.20.35

Build: 0.85.20.35 = 0.85.20.34 (support flares + SO-07) + squad takeover. Status: Built, Automated-test verified. **Untested in game.**
Single player only, Native and Enhanced. Setting: More Match Settings, YOUR SQUAD, "Take over a squadmate when killed" (default On).

1. Get killed on foot. The death card should say TAKING COMMAND and the next soldier's name, then the view looks down on that soldier, and about 6 s after the death you are that soldier with their weapons.
2. The rest of the squad should follow you and take orders. The mission, objectives and enemies carry on.
3. Get killed again until nobody is left: only then is the mission lost.
4. After losing at least one soldier, finish the objectives and board the extraction helicopter with everyone still alive.
5. Get killed while the squad is in a vehicle: you should end up in the next soldier's seat.
6. Night mission with night vision on: it should still be on after the takeover.
7. Setting Off: being killed loses the mission, as before.

Logs: "[Takeover]" lines in BepInEx/LogOutput.log, and "takeover" lines in BepInEx/so01/enhanced-*.txt. Claude reads these from the laptop.
