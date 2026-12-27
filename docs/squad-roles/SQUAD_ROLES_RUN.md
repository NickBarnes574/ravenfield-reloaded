# Squad specialists: test run (first built as 0.85.20.54, roles changed after 0.85.20.58)

Spec Ops, single player, Native and Enhanced. Status: Implemented, Built, Automated-test verified. **Untested in game.**
Rule (Nick, 26 Dec): equipment can be picked up, skills can't.

| Specialist | Does | When they die |
|---|---|---|
| Drone operator | Launches your drones and stands still while one is up. You fly it, whoever you are | The drone falls. No more launches until someone has the drone kit |
| Radio operator | Vehicle drops, close air support, paratroopers | None of those until someone has the radio |
| Anti-tank | Carries the launcher the game already gives one squadmate | The launcher lies there with the rockets that were left |
| Mortarman (0.85.20.70) | Carries the mortar, see docs/mortar/MORTAR_RUN.md | The mortar lies there, or stays where it is set up |
| Support soldier | Carries both bags: walks over and throws a medic bag when someone is below 80 health, an ammo bag when someone is low | Gone for the mission |
| Machine gunner | Gets a belt-fed or drum gun. Enemies his rounds pass close to take cover, stay low and shoot worse | Gone for the mission |
| Marksman (the drone operator; own place in a match without drones) | Gets a sniper or long-range rifle, marks enemies he sees up to 400 m away | Gone for the mission, the drone kit can be picked up |
| Mechanic | Repairs damaged vehicles nearby | Gone for the mission |

- You pick a kit up by walking over it. A squadmate standing next to it takes it after 5 seconds, or send one with the squad wheel ("Recover drone kit").
- "Repair vehicle" on the squad wheel also gets the mechanic out of the vehicle you sit in. Without asking, only parked vehicles close to the squad are repaired.
- "Bring down drone" on the squad wheel frees the operator. The drone is used up. An order to board, or you sitting in an aircraft, does the same.
- With fewer than six squadmates, some carry two jobs (never machine gunner and marksman together). No drones or call-ins in the match settings: nobody gets that job.
- Take over a squadmate when killed: you keep that soldier's job.
- Switch: Spec Ops match settings, YOUR SQUAD, **Squad specialists** (default On). Co-op: off for now.

## What to look at

1. Start with six squadmates and drones on. Can you tell the six apart? Are the icons in the squad panel readable?
2. Launch a drone: it should rise from the operator, who stays put, and follow you again afterwards.
3. Get hurt without an enemy in sight. Does the support soldier come and throw a bag you can use? Same with little ammo.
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

## Machine gunner, marksman, support soldier (Nick, 26 Dec, on top of 0.85.20.58). Implemented, Built, Automated-test verified. Untested in game

- Machine gun: automatic, at least 75 rounds, closest to 100. From your army's weapons, else from everything installed, else he keeps his weapon (the log says which).
- Pinned: four rounds within 4 m in 2.5 seconds, lasts 3 seconds after the last one. Aim wanders 2.5 m more, he crouches, and behind cover he looks up one second out of four. Works whoever told him to fire, and for you when you are the gunner. Not for crews inside closed vehicles.
- Marksman: marks after 1.5 seconds in view close by, 3.5 seconds at 400 m. Marks fade 10 seconds after he last saw them. He picks a quiet rifle if you brought a quiet weapon and the army has one.

1. Does the machine gunner carry a real machine gun, and does it look right in his hands?
2. When he fires at a group, do they duck and miss more, so that you can move?
3. Do marks appear on far away enemies, and are there too many of them?
4. Does one support soldier keep up with both bags?

## Your own medic and ammo bags (Nick on 0.85.20.62). Implemented, Built, Automated-test verified. Untested in game

- The game gives you one bag per life and an ammo bag doesn't refill it, so after the first throw the trigger does nothing. In Spec Ops with squad specialists on you now get a new one 30 seconds after the last, like the squad's. Drawing it earlier says how long to wait.
- Should the game's bag get stuck in the throwing animation, it is let go after 1.5 seconds. The log says so.
- The support soldier counted as low on ammo all mission, because the game counts his empty bags as weapons without ammo. He threw one bag after another at himself, which kept the bag from others. He now looks at weapons only.

1. Throw your ammo bag, wait for "Ammo bag ready", throw another. Same with a medic bag.
2. Switch to the support soldier: both bags should be usable.
