# 0.85.20.68: squad and vehicles, beacon, loading screen

It builds and its automated tests pass. **Not tried in the game yet.** Contains everything from 0.85.20.67.

## What changed

- **Getting in:** when you get into a vehicle, the squad gets in too. Whoever has no seat takes another free vehicle within about 60 m and
  follows you. A car is only followed by cars, a boat only by boats or amphibious vehicles. A helicopter is followed by car, because the
  game's AI pilots never land behind you.
- **Getting out:** when you get out, everybody gets out, also from the second vehicle once it has stopped. Soldiers you placed yourself, and
  soldiers you put in another vehicle yourself, stay where they are.
- **Vehicles on the squad wheel** (hold LB, Vehicles): Everybody in, Everybody out, and the vehicles around you. Open one to send single
  soldiers in or out; the wheel stays open so you can pick several. No aiming. Silencers moved to More (key U still works).
- **Aiming at a vehicle** is more forgiving, and offers Exit when your people are in it.
- **Not run over:** squadmates and other friendly soldiers step aside for friendly vehicles, wait instead of walking in front of one, and walk
  beside your vehicle instead of behind it.
- **Beacon:** after you die, or switch soldiers, you can pick it up again: walk up, look at it and hold Use.
- **Map loading screen:** dark page, the whole map picture in a framed panel, text and progress bar always on the dark part.

## What to try

1. Get into a car with room for some of the squad and another car nearby. Do the others take that one and follow?
2. Get out. Does everybody get out?
3. Get into a car next to a boat, with too few seats: nobody should take the boat.
4. Hold LB, Vehicles: send two soldiers into one car, then call one back out. Then Everybody out.
5. Drive off, and back up, with soldiers around the car. Do they get out of the way?
6. Place one soldier with Soldiers, then get into a car: they should stay at their post.
7. Set up the beacon, die, take over another soldier, walk up to it and hold Use. Set it up somewhere else.
8. Start a match on Wooded Hills, Spencer Mill's and one official map and look at the loading screen. Look at the deployment map once: its
   blurred background should be the same as before.

Claude reads the logs from the laptop ("[Vehicles]" lines).
