# Revive and drag the wounded: test run

Built on 0.85.20.66, no version number of its own (goes into the next combined build). Status: Built, Automated-test verified. **Untested in game.**
Single player Spec Ops only, Native and Enhanced. Setting: More Match Settings, YOUR SQUAD, "Revive wounded soldiers" (default On).

Rules: everyone on both sides carries one shot. A revive uses the shot of the soldier who is down, not the helper's, and gives 30% health.
Each soldier can be revived once, as long as the body is there. Assassination targets and officers can't be revived.

1. Walk up to a squadmate who is down. The prompt should name the soldier. Hold Use (hold X on the pad) for 2 seconds: they get up with 30% health, their weapons and their place in the squad.
2. Let go early: nothing happens and the shot isn't used.
3. Let the same soldier go down again: no prompt, no second revive.
4. Leave a downed squadmate alone in a quiet moment: another squadmate should go over and help without an order.
5. Get killed with a squadmate close by (30 m). The death card says help is coming; you get up where you fell. Press Use on the death card to take over a squadmate instead.
6. Get killed with nobody close: the takeover runs as before. Walk back to your old body: that soldier can still be revived.
7. Let a specialist (drone, radio, launcher, support) go down and revive them: they keep the job, and equipment somebody picked up goes back.
8. Watch alert enemies after one of theirs goes down in the open. Now and then one should drag the body behind cover and revive it. Shoot the helper: the body stays where it was dropped.
9. Complete an assassination and an eliminate objective: they must stay completed, also when a revived enemy walks again.
10. Setting Off: nobody is revived, being killed works as before.

Logs: "[Revive]" lines in BepInEx/LogOutput.log and "revive:" lines in BepInEx/so01/enhanced-*.txt. Claude reads these from the laptop.
