# IM-01 probe build: run list for 0.85.20.39

Status: Built, Automated-test verified (verdict rules only). **Untested in game.** Same gameplay as 0.85.20.38.
Developer build: the probe code is left out unless built with `IM01_PROBE=1`.

## 1. Normal play (measures by itself)
Play one or two Spec Ops missions as usual, Mission = Enhanced. If you have time, play one more on the same map with
Mission = Native. A large and a small Workshop map are the most useful. Nothing to press or copy.

## 2. Test mission (about 20 to 30 minutes, unattended)
1. Start Spec Ops with Mission = **Native**, on a map with several flags and mounted guns, such as Eclipse Fortress. For
   the helicopter test, your army should have the Workshop helicopter you use as its transport or attack helicopter.
2. Deploy, stay where you are, and press **F5**, then **F5** again within 6 seconds.
3. Leave the game open and in front. A line at the bottom shows the progress. F5 stops it early, and the results so far are kept.
4. When it says the tests are finished, leave the mission.

During the tests your squad can't be seen or hurt, soldiers appear at guns, and helicopters fly in and land around the map.
Don't use that mission for real play.

## What it answers

| Probe | Test | Pass |
|---|---|---|
| P1 guns | Up to 30 guns, spread over all flags. A soldier walks to the gun (45 s at most), or is placed in the seat. He is watched for 20 s and then gets out | 80% usable and never alert |
| P2 withdrawal | Six hidden squads of 4 are created and removed, half of them from the game's pool of dead soldiers | No kill, objective or alert change; 8 ms per soldier at most |
| P3 landings | 10 landings each with the built-in helicopter and up to 2 from your army, 3 at a time | 9 of 10 |
| P7 cost | Time per frame of each of our systems and of the soldier code, memory, every 30 s | Used to set budgets |

Not included yet: co-op ride (P4), squad jump (P5) and boat landing (P6), planned for later packages. Network traffic is
only logged if you happen to play co-op.

## Found in the game's code while building this
The final descent starts only when the helicopter is within about 5 m of the landing point, counting two seconds of its
own momentum (`AiActorController.GenerateHelicopterInput`). A helicopter that drifts more than that keeps hovering without a
time limit. This may explain the failed deliveries; P3 checks it.

Results: `BepInEx/so01/im01-*.txt`, next to the usual `enhanced-*.txt`.
