# SO-07 less predictable Spec Ops: test run for 0.85.20.34

Build: 0.85.20.34 = 0.85.20.33 (support flares, SO-06) + SO-07. Status: Built, Automated-test verified. **Untested in game.**
Single player, Mission = Enhanced, best on Standard or Heavy. The flare checks are in docs/so-06/SO-06_RUN.md.

Settings: More Match Settings, Enhanced Spec Ops: Advanced. All on by default, Enemy style = Random each mission.

1. Deploy map: red markers named "Reported" show the outposts HQ believes in. Go near a wrong one: it disappears and the radio says so. Near a real one it says "Outpost".
2. Radio about the alert: it should climb after loud fighting and finished objectives, and stay low if you are quiet.
3. Break line of sight after a fight and move 100 m or more. After about 20 s the enemy should search where you were, not follow you.
4. Officer (Standard and Heavy): a guard with the radio pack. Killing him gives a radio line.
5. Extraction: with enemies on the landing zone, the helicopter may switch to another one. Check that the Exfiltrate marker moves and that it lands there.
6. Play three missions: the enemy style should differ each time. To see one on purpose, pick it in Enemy style.
7. Flares: Airborne should bring mostly green, Armored mostly yellow. Called squads should also search where you were last seen instead of following you.
8. Garrisons (0.85.20.38, replaced by IM-02 in 0.85.20.40, see docs/so-immersion/IM-02_RUN.md): 3 soldiers at any of the map's own flags, not only the ones with mounted guns, and inside buildings where the map has spawn points there. The mod adds no buildings. If one looks out of place, note the map and take a screenshot.

Logs: BepInEx/so01/enhanced-*.txt (lines with SO-07, ALERT, OFFICER, EXTRACTION, patrol search). Claude reads these from the laptop.
