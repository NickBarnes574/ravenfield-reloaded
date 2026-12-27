# Mines in Spec Ops (27 Dec 2026)

Nick: "I still haven't seen any mines. One interesting addition could be to have anti-tank soldiers lay mines when they
detect vehicles, and laying bouncing betty mines when they detect infantry. Whichever side lays the mines won't trigger
their own mines."

## Why none ever showed up

Every log since 0.85.20.19 has 0 mines set off.

1. **Not on the roads.** They were laid along the game's car patrol loop. That loop is only 2 to 18 waypoints, often
   hundreds of meters apart, and the mines went on the straight lines between them: mostly open ground.
2. **Vehicles only.** Missions are mostly on foot, and nothing marked a mine unless you tagged it with binoculars.
3. **Some maps had none**: no car loop that match (Desertcoast, Spencer Mill's) or no spot left (Eclipse Fortress).

## Now

- **Roads:** anti-tank lines on the car path from the insertion to the objectives and between them, narrow places first,
  5 mines wide. Road ambushes use the same spots, so they are at the road now too.
- **Objectives:** bouncing mines about 45 to 65 m out, on the side you come from (1, 2 or 3 objectives by density, nearest
  first). They click, jump and go off a second later.
- **Anti-tank soldiers, both sides:** anti-tank mines for a vehicle they see (45 to 300 m) or hear (120 m), bouncing mines
  for soldiers their squad sees (40 to 150 m). They walk a few meters, kneel, and leave two. Enemy soldiers carry one load of
  each kind, your specialist two (they go with the launcher). Yours lays bouncing mines only while you hold a place.
- **Sides:** a mine never goes off under its own side, and an explosion from its own side doesn't set it off.
- **Seeing them:** within 28 m in view (35 m driving) or 14 m of a squadmate they are marked, and squadmates walk around
  them. Shoot one, or use any explosion within 4 m, to clear it.
- Setting: Match settings, Advanced, "Mines" (was "Road mines"). Enhanced Spec Ops, single player.

Code: `Minefields.cs`, `MinefieldModel.cs`, spots in `So04Encounters.cs`. Log: `mines:` lines in `BepInEx/so01/enhanced-*.txt`.

## In-game check (UNTESTED)

1. Walk to the nearest objective: danger signs appear, one radio line, squadmates go around them.
2. Shoot a marked mine: it goes off. Step on one and sprint: the click, then the blast behind you.
3. Drive the way to an objective: a mine line on the road.
4. Hold a place with the squad while enemies are 40 to 150 m out: "... laid bouncing mines". Walk over them: nothing.
5. Let an enemy vehicle come at you: anti-tank mines on its way, and it goes off under it.
