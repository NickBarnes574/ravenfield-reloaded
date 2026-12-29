# What each explosion looks like (Nick, 29 Dec 2026)

Nick: blast particles, mushroom clouds depending on size, each explosion type its own character and feel.
Code: `FxRecipes.Blast` and its `looks` table in FxModel.cs; which round is which kind: `LowPolyFx.KindOf`.

| Kind | Set off by | Character |
|---|---|---|
| Frag | grenades | hard white flash, little fire, a spray of glowing splinters, low grey smoke, gone quickly |
| Rocket | RPG, TOW, homing missiles | a tongue of fire back out of the hit, bright ring, sparks |
| Shell | tank and artillery rounds, mortars, anything unknown | soil shoots up in a narrow spray and rains back, brown smoke |
| Charge | C4, Reloaded's mines | the widest pressure ring and dust skirt for its size, low and brown |
| Fuel | vehicles, burning wreckage, fuel props | slow rolling orange fireball, black smoke, burning pieces with their own trails |
| Big | any of the above from 6.5 m drawn size (C4: 8 m), never vehicles | mushroom cloud: rolling cap that still glows inside, stem, ground ring |

Rounds under 2 m (autocannons) use fewer pieces; beyond 170 m explosions are simplified.

## Where the ideas come from
No studio publishes a per-weapon recipe for Battlefield or Call of Duty; what is public are principles.
- What blows up decides the look: fuel burns slowly with dark smoke, propane fast and bright (Just Cause 4's effects
  artist in PC Gamer, https://www.pcgamer.com/how-great-game-explosions-are-made). It must also read from far away.
- Battlefield 6 picks effects by the object's material and lets shockwaves set off further effects
  (https://www.ea.com/en/news/how-battlefield-6-redefined-destruction).
- Layers of a stylized blast: shockwave, 2-3 frame flash, core, ring, sparks, smoke, each starting 2-3 frames apart
  (https://realtimevfx.com/t/stylized-frag-launcher-explosion-overwatch-inspiration-breakdown-posted/1894?page=2).
- A real frag grenade is smoke and metal, not a fireball
  (https://www.wearethemighty.com/mighty-trending/grenades-movies-real-life-difference/).
