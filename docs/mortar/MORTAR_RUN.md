# Mortarman and mortar (27 Dec 2026, in 0.85.20.70, changed in .71)

Spec Ops, single player, Native and Enhanced. Status: Implemented, Built, Automated-test verified. Nick played .70 on 27 Dec; **the changes in .71 are
untested in game.**

Nick, 27 Dec: a mortarman in the default squad, seven squadmates instead of six; deploy and use the mortar with a view from above
like a WW2 bombsight; the soldier launches it, the camera follows the round until a few seconds after the impact, then back to the
mortar while he reloads, and into the sight again.

## How it works

- **Squad:** six squadmates in the match settings become seven. Any other number stays as chosen, and someone gets the mortar as an
  extra job. The switch is "Mortarman" in More Match Settings, on by default, and needs Squad specialists.
- **Set up:** hold LB, Support, Mortar. The mortarman must be within 40 m. It needs fairly flat ground and open sky.
- **Aim:** stand next to it and press Use. Stick or mouse moves the aim, LT looks closer, RT fires, Y packs it up, B leaves.
  Keyboard: WASD or mouse, right mouse, left mouse, G, E.
- **Range** 40 to 300 m, **12 shells** for the mission, 3 seconds between shots. It lands 1 to 4 m off, more the farther it goes.
- **Damage (.71):** kills soldiers within about 10 m and hurts them up to 14 m, less behind cover. A hit or a close miss destroys a jeep;
  armor takes two hits. In .70 it was the game's own round: 7 m, and much weaker at the edge.
- **Rings in the sight:** inner = kills, outer = hurts.
- **Friendly soldiers in the blast:** the sight turns yellow and you have to fire twice.
- **The camera ride:** round into the tube, launch, flight, about 3 seconds at the impact, back while he takes the next round.
  RT, A or X (click or Space) skips from the launch on, straight back to the sight.
- **Turn the camera (.71):** right stick or mouse, during the flight and at the impact. It stays at the impact while you look around, 8
  seconds at most.
- **Being hit** brings you back into your soldier at once.
- **Enemies** in the open are all visible (.71). Known ones also have their icon. The sight also starts closer: 50 m to the edge of the
  screen instead of 70, and 18 instead of 28 with LT.
- **If the mortarman falls:** his mortar lies there and anyone can take it. If it is already set up, it stays usable.
- **Helicopter ride:** the built-in helicopter has seven seats for eight people, so the last squadmate waits at the landing zone.

## What to try in .71

1. Hit a jeep, then a tank: is the jeep gone after one, the tank after two?
2. Land one about 5 m from a group: do they all go down?
3. Look at an enemy position nobody has marked: can you see the soldiers? Hold LT too.
4. Turn the camera with the right stick on the way up, on the way down and at the impact. Is it quick enough, does it stay smooth?
5. Open the PDA and look at the same position: soldiers there too?

## What to try (from .70)

1. Start with six squadmates set: are there seven, and does one carry a tube on the back?
2. Set it up in the open, then try under a roof and on a slope: it should say why not.
3. Fire one round and watch the whole ride. Is any part too long, too fast or shaky? Does the soldier's hand look right?
4. Fire and press RT right after the launch: back in the sight, with a ring showing where the round will land.
5. Look closely at the first seconds of the flight: does the sky look normal?
6. Start by helicopter: does the squad fly, and is the eighth soldier waiting there?

Logs: `[Mortar]` in BepInEx/LogOutput.log, "mortar:" in BepInEx/so01/enhanced-*.txt.
Pictures: mortar-models.png (rendered from the real models), mortar-sight-mockup.png (a drawing of the layout, not the game).
