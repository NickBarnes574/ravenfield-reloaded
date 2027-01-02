# What each explosion looks like (Nick, 29 Dec 2026)

Nick: blast particles, mushroom clouds depending on size, each explosion type its own character and feel.
Code: `FxRecipes.Blast` and its `looks` table in FxModel.cs; which round is which kind: `LowPolyFx.KindOf`.

| Kind | Set off by | Character |
|---|---|---|
| Frag | grenades | a white star, grey jets low over the ground, a spray of glowing splinters, little fire, gone quickly |
| Missile | homing and wire-guided missiles (helicopters, TOW, Javelin), about 6 m | twice a rocket: a blinding flash, a large yellow fireball torn upwards, burning pieces that fly out with trails, a tall black crown, a wide bank of dust |
| Rocket | RPG, a helicopter's small rockets | white-hot points, a fan of sparks and a tongue of fire back out of the hit, bright ring |
| Shell | tank and artillery rounds, mortars, anything unknown | brown jets, soil shoots up and rains back, brown smoke |
| Charge | C4, Reloaded's mines | the hardest punch: large white star, dozens of dark pieces, wide ring, black smoke with a little fire inside, a carpet of dust |
| Fuel | vehicles, burning wreckage, fuel props | large torn orange fireball, black smoke still burning inside, burning pieces with their own trails |
| Big | any of the above from 6.5 m drawn size (C4: 8 m), never vehicles | star and jets, then a mushroom cloud: rolling cap that still glows inside, stem, dust |

Rounds under 2 m (autocannons) use fewer pieces; beyond 170 m explosions are simplified.

## What game footage shows (29 Dec, 0.85.20.99 to .102)
Nick asked for looks based on how modern Battlefield and Call of Duty explosions look. Seen in the public still frames of
YouTube videos (no video was played; the pictures are not kept here):
- Fireballs are torn, not domes: tongues of different length with a white-hot heart off to one side. Battlefield 6
  destruction (8KHtocqN4QA), Black Ops Cold War reel by Beyond-FX (3WiBkQ_PqVc). -> `Tongues`, `Core`
- Many dark pieces stand out against the fire (8KHtocqN4QA; Battlefield 4 C4 on a tank, 3iiZmf8EHzo). -> `Chunks`, mostly dark
- C4 on a tank is mostly black-brown smoke and pieces, little fire (3iiZmf8EHzo). -> Charge
- Fire keeps glowing in patches inside black smoke (DICE's Battlefield 1 effects reel, fX4e8jSp1Ko). -> `Pockets`
- A hit starts as a spiky white star (Battlefield 2042, 5Yo1sqqekT8) and throws a fan of sparks (Modern Warfare II road
  mines, 85DZamm5dr4). -> `Star`, `Fan`
- A real warhead on open ground first throws straight jets of dust (US Air Force slow motion, annM0sQftdw). -> `Spikes`
- Dust hangs low and wide long after the fire is gone (Battlefield 6 slow motion, NRaWtVfjEow). -> `Haze`

## Where the other ideas come from
No studio publishes a per-weapon recipe for Battlefield or Call of Duty; what is public are principles.
- What blows up decides the look: fuel burns slowly with dark smoke, propane fast and bright (Just Cause 4's effects
  artist in PC Gamer, https://www.pcgamer.com/how-great-game-explosions-are-made). It must also read from far away.
- Battlefield 6 picks effects by the object's material and lets shockwaves set off further effects
  (https://www.ea.com/en/news/how-battlefield-6-redefined-destruction).
- Layers of a stylized blast: shockwave, 2-3 frame flash, core, ring, sparks, smoke, each starting 2-3 frames apart
  (https://realtimevfx.com/t/stylized-frag-launcher-explosion-overwatch-inspiration-breakdown-posted/1894?page=2).
- A real frag grenade is smoke and metal, not a fireball
  (https://www.wearethemighty.com/mighty-trending/grenades-movies-real-life-difference/).

## Muzzle flashes and tracers (29 Dec 2026)
Nick: the game's own look really bad; look at pictures and videos first. Shapes: GunFxModel.cs. Seen in public still
frames of YouTube videos (not kept here):
- Battlefield 6, HK MG4 (NAR8MrinKQ0): a ragged, nearly white burst with a warm edge. -> `Burst`
- Black Ops Cold War, flash concealment (ub5WMbg8K_w): three to five prongs around the front sight. -> prongs
- Escape from Tarkov, muzzle devices compared (tiapMW4Ypy4): the device decides the size and shape. -> one flash per kind of gun
- Real .50 and tank gun in slow motion (dpr4a89YzE8, UPR7JiYe7JA): a ball that swallows the barrel. -> Heavy, Cannon
- Stylized flashes (G3RWhrZri9Q, D6e7ENEMXqk): swept shards and loose bits read well in simple shapes. -> `Bits`
- Real tracers at night (p0_Zf7LUR_U): thin, long, straight, slightly apart. -> `Tracer`
- Recoilless launchers (kNc-bIYvNEw, P439jWJTQ-0, WuFArCaSzQ4): nearly everything comes out of the back, plus dust. -> Backblast, `Dust`
- Grenade launcher (hPhpXJa6WSM): smoke, hardly any flame. Silencer (7pOXunRYJIw): a wisp of gas, a glow on the first shot.

Nick on the first pictures (29 Dec, 05:38 UTC): "very exaggerated and cartoony ... a lot of times you don't always see a muzzle flash, and it's
more of a smokey hot burst of gas"; wants to judge it on video. So: every shot gives see-through gas that glows for an instant, spreads and
fades (`GasSim`); only some shots show a small, uneven flame (`Chance`); every third automatic round is a tracer, the rest faint streaks.
Videos: tools/gun_preview (Clip.cs writes the frames, clips.py renders them, join.py labels and joins). In the game since 0.85.20.103 (GunFx.cs).

### After Nick's first match (29 Dec, 0.85.20.120)
"Tracers/bullets are too small. The smoke doesn't have any velocity ... a bit too much smoke ... very subtle ... sustained fire, there should
be more"; damaged vehicles smoke "from larger smoke to smaller smoke ... should be bigger if it's that damaged".
- Gas is a fast, narrow jet: about four times the speed, drawn out along its way (`Stretch`), half as many puffs, thinner.
- Every barrel has a heat (`Heat`): haze and a wisp from the muzzle only after a long burst. Seen in M249 footage (jHWhYnwNnfo,
  BczhT1ByrXA): thin blue-grey haze hangs around the gun, nothing like it after single shots.
- Bullets twice as wide, tracers a bit more, both longer.
- Damaged vehicles (Battlefield 6: em0--jnyDO4; burning ships: ogInJ5UdX4o): narrow foot, wider all the way up, darker, taller and wider with
  the damage (`DamageSmoke`, `Climb`); wrecks and burning vehicles use the same growth.
- 0.85.20.121, after filming .120 in the game: the column still ended in a shrinking point with loose balls. The oldest lumps now stop climbing
  just before they shrink (`Puff.Sinks`), so full-grown ones cover them. Smoke size comes from the ground a vehicle covers (tank > jeep),
  a moving vehicle leaves more smoke, plain rifle and sniper rounds are a bit wider far away, the wisp after a burst is easier to see.

## Missiles and rockets apart (1 Jan 2027, 0.85.20.420)
Nick: "for missiles at least I was expecting to hit the house and see a huge explosion and debris flying up and out with force", "the missile
and rocket explosions are pretty much the same". Cause: both were `Rocket`, sized by the game's damage range, which is smaller for the
helicopter's missile (5 m) than for its rockets (8 m). Now `WeaponKind` decides, with the same rule as the breakable houses (BreakHouse.KindOf).
- JAGM and Hellfire tests (kFGMBrCuyXI, BwZSsf-I3kA, 4yoDqMZ4Id8): a white-yellow ball wider than the truck it hits, burning bits thrown far, a dark
  crown that rolls up out of it, a wide low bank of dust. Predator missile in Call of Duty (FojtzOuN1e0): a fireball that fills the yard.
- Small 70 mm rockets (xsXdPjujUVc, iZk26QqHQ_s): a short flash, then a small grey-black puff. -> Rocket stays as it was
- 0.85.20.431: a single bomb (range 17 m) was drawn at 5.8 m, smaller than a missile. It is a mushroom cloud of at least 8 m now.
  A bomber drops ten a second, so one in about 0.8 s and 30 m is a mushroom and the rest are 6.4 m ground bursts.

## Smoke and fire of damaged vehicles (1 Jan 2027, 0.85.20.440)
Nick: "minor damage should be light grey, and then as it gets lower vehicle health it gets darker", "the gradual transition from dark smoke to light
smoke as it begins dissipating", "as it gets really low in health, an engine fire", "having the smoke last slightly longer".
- One ramp, `Fume`: the fire's glow, black, grey, light grey. The damage decides where a puff starts (`SmokeTone`), its age takes it to the light end.
- Seen in an Osprey's engine fire on the ground (MpNQeqPxWhg): flames at the engine, dark brown smoke right above, pale grey where it drifts off; a
  ship's funnel (2Iocv-gPpow): black at the mouth, thinning to grey; a refinery fire (rwForm_VypE): black and dense while it is close.
- Engine fire below a sixth of the health (`EngineFire`); on a moving vehicle it streams back, the smoke starts behind it. Smoke lives 30 % longer.
- Burning vehicles and wrecks use the same colors. Smoke of explosions is unchanged.
- 0.85.20.443: a car smokes and burns from under its hood (the game does it at the back) unless you sit in it; the flames of a fast vehicle stay in a short closed stream.

## Smoke that billows (1 Jan 2027, 0.85.20.450)
Nick: "the helicopter smoke kind of hangs in the air if I'm standing still. Shouldn't it be billowing?", then "smoke in general".
Cause: every lump climbed at the same slow speed, hardly turned, and stopped at the same height, so a standing column looked like a statue.
- Seen in burning oil on the sea (oOTS61vQnoo): a row of cauliflower bulges from the flames all the way up, each overhanging the one below.
- Smoke leaves the fire about twice as fast and slows as it climbs. `Curl`: eddies push neighbouring lumps the same way and travel up
  with the smoke. `Boil`: larger and smaller lumps take turns about once a second and climb as bulges. Top lumps roll over and back down.
- Used by damaged vehicles, burning vehicles and wrecks, what explosions leave, rocket trails, signal smoke, and gently by smoke grenades
  (which should keep lying where they cover you). Dust of collapsing houses belongs to the map plugin.
- 0.85.20.452, after .450 ran in the game: the top still sank in its last seconds. Lumps now keep climbing to the end and shrink faster than
  they climb (`Climb`), so the top stays full and never settles. Lumps of the black 5 % smoke differ more in shade, so the rolling shows.
  An explosion's cloud swells while it spreads and has no stray lumps, so it holds together longer. When a jeep's fire moves between hood
  and back, its old flames and smoke go at once (`FxSim.Clear`), and the jump no longer counts as speed (flames flew ahead of the jeep).

## Firelight (1 Jan 2027, 0.85.20.463)
Nick: "a vehicle fire should have proper lighting effects at night where it casts light from the source".
- Seen at a car on fire at night (Eumr4bZTL4I): an orange pool on the road about three car lengths wide, the truck beside it and the smoke above lit.
- One flickering point light in each of the four nearest fires (engine fire, burning vehicle, wreck, burning debris of explosions), 2 to 4 m above
  the ground, fading in and out with the fire. Reach 26 m and intensity 3.5 for a wreck at night, 1.3 otherwise (`FireReach`, `FirePower`, `Flicker`).
- No shadows: the light stands inside its own flames and smoke, which would block it. So it also shines through walls.
- `tools/fx_preview/night.py` draws it in the game's units and gamma colors.

## Shells don't smoke (2 Jan 2027)
Nick: "the turrets had smoke trails as if they were rockets ... I can see something like the sniper trail in Halo or something but not full on
rocket smoke trails". Cause: the game's anti-air gun (our ZU-23-2 and M167) and aircraft autocannon carry a smoke trail on every shell, and ours
replaced each with a rocket's. `ShotPathModel.Smokes`: only what has a motor smokes. Shells of mounted guns from 150 m/s on (so the grenades of the Mk 19 and the AGS-17 too) leave a thin pale
line instead that fades in 0.45 s (1.1 s for a tank's main gun): `GunFxModel.Line*`, drawn by GunFx.cs. Anti-air shells also get our tracer now.
Plain bullets of mounted machine guns keep their tracers and get no line; rockets and missiles are unchanged.

## The stun grenade (2 Jan 2027)
`BlastKind.Flash`, for our M84: a white star and ring, white heart, 44 sparks, no fireball and no soot, a small white cloud that is soon gone.
Preview: scene `flash` in `tools/fx_preview`. Untested in game.
