# 0.85.20.67: smarter enemies, dogs, reviving, drones and mines

It builds and its automated tests pass. **Not tried in the game yet.** It contains everything from 0.85.20.66 (the UI polish; its own
list is RUN_0.85.20.66.md). Single player Spec Ops. All of it needs Mission = Enhanced, except reviving, which also works in Native.

## What changed

- **Smarter soldiers:** they raise the alarm and investigate when they see a comrade go down. Gunners notice people close behind them.
  Squads under fire take cover, hold, attack again or fall back. Searches sweep in a line or split up from where you were last seen.
  Patrols walk staggered or in a wedge. Their aim, eyesight and health are unchanged.
- **Attack dogs:** when the enemy has seen you for a while and then loses you, they may send a handler with a dog that follows your trail.
- **Reviving:** hold Use for 2 seconds at a downed teammate. Everyone has one shot, it is used on the soldier who carries it, and it gives
  30% health. Squadmates and enemies revive too, and enemies and friendly soldiers outside your squad can drag their wounded behind cover.
- **Attack drones** pick the best target, you or an AI soldier, instead of always you.
- **Mines:** they are now really on the roads, and bouncing mines lie near objectives. Anti-tank soldiers on both sides lay mines when they
  notice vehicles or soldiers. A side never sets off its own mines.

## What to try

1. Shoot one of two guards while the other looks at him. After about a second the other should raise the alarm.
2. Run past close behind a manned gun with your squad. The gunner should notice.
3. Fight a patrol in the open: do they take cover, and do they come on again?
4. Be seen for a while, then break contact and walk 100 m or more away. They should search in a line or spread out. Sometimes a dog comes.
5. Hold Use at a downed squadmate. Then get killed with a squadmate within 30 m: they should come and revive you.
6. After an enemy goes down in the open, watch if another drags or revives him.
7. Walk to the nearest objective and drive a road: danger signs should mark mines you get close to.
8. Heavy density, with friendly soldiers nearby: do enemy attack drones also go after them?

## If something spoils a mission

Each part has its own switch in More Match Settings: "Smarter soldiers", "Attack dogs" and "Mines" under Enhanced Spec Ops: Advanced,
"Revive wounded soldiers" under YOUR SQUAD, and the enemy drone switches.

Look out for soldiers standing still for no reason, running back and forth, or getting stuck. Claude reads the logs from the laptop.

Details per part: so-10/SO-10_RUN.md, so-09/SO-09_RUN.md, revive/REVIVE_RUN.md, so-05/SO-05_RUN.md, so-04/MINES.md.
