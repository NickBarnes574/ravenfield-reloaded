# Fire support types (26 Dec 2026)

Spec Ops, single player, called from the PDA (Support) or with raised binoculars and LB. Off by default. Status: Implemented,
Built, Automated-test verified (rules only). **Untested in game.** Every number is provisional and sits in `FireSupportModel.cs`.

Nick asked to use the installed Workshop mod **Call-in Fire Support** (3609596145, by FR037N0V4) as the base, without its drones,
and to add strategic missile strikes and bunker busters.

| Ring | Type | From | First hit | What it does |
|---|---|---|---|---|
| Guns | Artillery | mod shells (game's own without the mod) | 8 s | 8 rounds, 18 m spread, 14 m blast |
| Guns | Mortars | mod | 5 s | 12 rounds, 12 m spread, 8 m blast |
| Guns | Rockets | mod | 12 s | 20 rockets, 35 m spread, 12 m blast |
| Guns | Smoke | game | 5 s | Smoke line between two points (one screen across your view from binoculars) |
| Guns | Gas | mod | 6 s | 3 shells, about 80 m wide for 35 s, hurts everybody |
| Aircraft | Strike | game | 10 s | One guided bomb, binoculars must stay on the target |
| Aircraft | Strafe | mod | 23 s | Jet, 300 m line, in the direction furthest from your side |
| Aircraft | Gunship | mod | 29 s | Rockets, then circles about 45 s |
| Aircraft | Guns | mod | 35 s | Transport helicopter with two miniguns, circles about 70 s |
| Missiles | Missile | ours | 20 s | One round, 45 m blast. Solid walls protect |
| Missiles | Buster | ours | 14 s | Destroys the vehicle or crate it hits. Through the roof: a blast on up to 5 floors, 16 m deep, 14 m wide, walls inside don't help |

**Budget:** six calls per mission of all types together (1 to 20), and 0 to 5 of each type (default 1, smoke 2). Never unlimited.
Friendlies inside a type's danger distance: it has to be called twice. Everything but smoke rules out a stealth victory.

## How the mod is used

- The mod states no license and carries a check against copies. So nothing of it is in this repository or in our builds: no script,
  model, sound or picture. The code finds the mod's prefabs by name in the running game, from the player's own subscription.
- Without the mod, the six types that need it say so in the match settings and on the wheel; the others still work.
- Barrages use the mod's shells, whistle and radio voices, but our pattern and blast. In the mod a shell reaches 65 to 85 m and lands
  up to 75 m off, which would kill the whole squad on a Spec Ops map.
- Aircraft fly the mod's own routine. The blast of the jet's rounds (85 m) and the gunship's rockets (90 m) is cut to 6 and 10 m.
- The mod puts the helicopter gunners into the player's squad. In Spec Ops they would then get roles, show on the PDA and have to
  reach the exfil, so `FireSupport.CrewPatches` gives them a squad of their own. It only acts on calls made by our own call-ins.
- Not used: bomber drones (we have drones), and the mod's smoke (our smoke is known to block the AI's sight).

## What to look at in game

1. Missile strike and bunker buster: does the round look right on the way in, is the blast big enough, does the buster kill inside, and does a parked vehicle it hits blow up at once?
2. Mortars, rockets, gas: right place, right power?
3. Strafing run: does the line miss your squad? Gunship and door gunners: do they arrive, shoot, leave, and stay out of your squad list?
4. Match settings with and without the mod.

Logs: BepInEx/pda/pda-*.txt (which mod parts were found, impact points, floors hit, gunners).
