# Squad specialists: test run for 0.85.20.54

Spec Ops, single player, Native and Enhanced. Status: Implemented, Built, Automated-test verified. **Untested in game.**
Rule (Nick, 26 Dec): equipment can be picked up, skills can't.

| Specialist | Does | When they die |
|---|---|---|
| Drone operator | Launches your drones and stands still while one is up. You fly it, whoever you are | The drone falls. No more launches until someone has the drone kit |
| Radio operator | Vehicle drops, close air support, paratroopers | None of those until someone has the radio |
| Anti-tank | Carries the launcher the game already gives one squadmate | The launcher lies there with the rockets that were left |
| Medic | Walks over and throws a medic bag when someone is below 80 health | Gone for the mission |
| Ammo carrier | Walks over and throws an ammo bag when someone is low | Gone for the mission |
| Mechanic | Repairs damaged vehicles nearby | Gone for the mission |

- You pick a kit up by walking over it. A squadmate standing next to it takes it after 5 seconds, or send one with the squad wheel ("Recover drone kit").
- "Repair vehicle" on the squad wheel also gets the mechanic out of the vehicle you sit in. Without asking, only parked vehicles close to the squad are repaired.
- "Bring down drone" on the squad wheel frees the operator. The drone is used up. An order to board, or you sitting in an aircraft, does the same.
- With fewer than six squadmates, some carry two jobs. No drones or call-ins in the match settings: nobody gets that job.
- Take over a squadmate when killed: you keep that soldier's job.
- Switch: Spec Ops match settings, YOUR SQUAD, **Squad specialists** (default On). Co-op: off for now.

## What to look at

1. Start with six squadmates and drones on. Can you tell the six apart? Are the icons in the squad panel readable?
2. Launch a drone: it should rise from the operator, who stays put, and follow you again afterwards.
3. Get hurt without an enemy in sight. Does the medic come and throw a bag you can use? Same with little ammo.
4. Park a damaged vehicle near the squad, then try "Repair vehicle" while sitting in one.
5. Let the drone operator or radio operator die. Is the kit easy to find? Pick one up yourself and send a squadmate for another.
6. Take the launcher with your gear slots full: the squad wheel offers a swap.
7. Extraction with a drone still up: does everybody board?

`[Roles]` lines in BepInEx/LogOutput.log say who has which job, what was dropped, picked up, thrown and repaired.

![Gear on the default and TALON soldiers](squad-roles.png)

## Changed in 0.85.20.57 (after Nick's two missions on 0.85.20.55). Untested in game

- Medic and ammo carrier stayed away whenever an enemy was in sight, which in a fight is always, and the game itself never throws bags then either. They now go to anyone within 20 m during a fight (40 m when it is quiet) and look away from the enemy for the throw.
- The mechanic could stop just short of the vehicle and wait there until 20 seconds were up. He now starts work from as near as the ground allows, and has 40 seconds to walk there. A fight still calls him off, unless you asked for the repair.
- The radio and launcher lying unused was no fault: in the first mission everybody was dead seconds later, in the second only the last 40 seconds of the ambush were left. Walk over them or use the squad wheel.
- New `[Roles]` lines say why a medic or ammo carrier doesn't go, and how far the mechanic got.
