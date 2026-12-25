# SO-05 Drones in Spec Ops: feasibility and plan (17 Dec 2026)

Status: APPROVED (Nick 17 Dec 01:52 UTC: "all recommended with the exception that drones both player and enemy should
be able to be shot down"). BUILT as 0.85.20.20 (untested in game); run list SO-05_RUN.md.
Changes from the plan while building: your drones also launch from the squad wheel (over you) and the tactical map
(keyboard and mouse); KBM "back to soldier" is E (F is reserved for Reloaded screens); simulated hit chance on your
drone lowered to 8%/s at point blank (you asked for it to be hard); your squad can also shoot enemy drones it hears;
the soldier is not crouched while you fly (stays standing, inputs held); drone kill feed icon not done yet.
Ask (Nick 17 Dec 01:34 UTC): bomb-drop drones ("more like bomb drop"), observation drones and explosive (FPV,
kamikaze) drones in Spec Ops. Not said: for you, for the enemy, or both. This plan covers both and D1 picks.
Code base: ravenfield-reloaded `claude/project-thread-qr8uph` 507305f (0.85.20.19, on the laptop). Native facts are
from the EA41 decompile.

## 1. Summary

All three drone types are feasible, for you and for the enemy, without navmesh edits, map data or Workshop assets.
Drones fly, so they need no ground navigation: straight-line flight with a terrain and water height check, which is
the same kind of motion the SO-03 vehicle drops already use.

Two things are different from the earlier Spec Ops work, and they shape the decisions:

- **Ravenfield has no drone.** No drone vehicle, model, weapon or sound exists in EA41. A drone is our own small flying
  object, not a native vehicle. It uses native parts where they exist: native explosions, native grenades and mortar
  rounds, native damage, alerts and kill credit, native camera override, our existing tags and markers.
- **Enemy bots only ever target soldiers.** The native AI picks targets from `Actor`s only. It will never aim at a
  drone on its own, and it will never "see" a drone. So your drones are invisible and untouchable to the enemy unless we
  add a small, bounded reaction (D5). Enemy drones are the reverse problem: they are not soldiers, so they need our own
  simple flight logic (orbit, follow, dive). That is the "custom AI" your SO-01 rules ask to avoid where possible; here
  it is unavoidable, so I've kept it to three fixed behaviours with no pathfinding.

Native Spec Ops stays untouched. Player drones work in Native and Enhanced Spec Ops (like the SO-03 drops). Enemy
drones are Enhanced only, use the SO-01 director budget and each have their own toggle. Single player first (D9).

## 2. Native facts this plan relies on (EA41)

| Fact | Why it matters |
|---|---|
| No drone class, prefab, weapon or sound in EA41 (no `Drone`, `UAV` or quadcopter type). Vanilla vehicles are all crewed. | The drone body is ours (D10). |
| `FpsActorController.SetOverrideCamera(cam, options)` / `CancelOverrideCamera()` are public; Ravenscript exposes the same as `PlayerCamera.OverrideActiveCamera`. `BombCamera` is the native bomber's drop-sight (falling-bomb impact prediction). | Drone feed camera = native camera override, the way Workshop mods and the bomber do it. The bomb drone's drop marker reuses the `BombCamera` impact maths. |
| `AiActorController` picks targets from `Actor` only (`SetTarget(Actor)`, `CanSeeActor`). | Enemy bots never shoot your drone natively (D5). |
| `AiActorController.MarkTakingFireFrom(direction)` and `SetOverrideLookTarget(transform)` are public. | A bounded enemy reaction to your drone: bots that hear it look up at it and react as if under fire (D5). |
| Bullets damage any collider with a `Destructible` (`Projectile` hit path calls `Destructible.Damage`, with small-arms / heavy / AT multipliers). `ActorManager.OnExplosion` fires for every explosion. | Drones (yours and theirs) can be shot down with a rifle and caught in blasts, using native hit detection. |
| `ActorManager.Explode(source, weapon, point, config, armorRating, reduceFriendlyDamage)` is public: native damage, friendly fire, kill credit and the native 50 m alert. | FPV blast and enemy kamikaze hits = native explosions credited to the right person. |
| FS-01a verified vanilla munitions: Attack Boat `Mortar` round (7 m radius, 150 damage, falls fast) and the army's hand grenade. The Bomber `Bomb` is 17 m (far too big for a drone). | Bomb drone drops a native mortar round or grenade (D7). |
| SO-04 hunter-killer team already exists: native `Attack` order at your last known position. | An enemy observation drone that spots you can send the hunter-killer team (D6). |
| Our Call-in wheel (binoculars up + hold LB, keyboard G) already carries SO-02 rewards and SO-03 drops, aimed where the binoculars look. Tags and markers (MINE tag, enemy tags) exist. | Player drones launch from the same wheel, and recon drones tag enemies with the existing tag system. |

## 3. Player drones

### 3.1 Launching
- **Where:** a "Drones" group in the existing Call-in wheel (binoculars up + hold LB, keyboard G). The marked point is
  where the drone flies first, so marking works the same as every other call-in.
- **What happens:** the drone lifts off from just above you, flies itself to the marked point at a safe height, and the
  view switches to the drone feed when it arrives (or right away if you press A on launch). You can skip the auto-fly
  and pilot from the start.
- **Charges per mission:** set in the Spec Ops config next to the vehicle drops (D3). One drone in the air per player.

### 3.2 Flying (piloted)
- **Controller:** LS = move, RS = turn and tilt camera, RT = climb, LT = descend, RB = action (tag / drop / dive),
  R3 = zoom toggle (recon, bomb), B = back to your soldier, Y = self-destruct. (Changed in 0.85.20.21 at Nick's ask,
  25 Dec: triggers for up/down on every drone, RB drops bombs. Was RB/LB climb, RT action, LT zoom.) Glyphs come from the real bindings.
- **Keyboard and mouse:** WASD move, mouse look, Space climb, Ctrl descend, left click action, right click zoom,
  F back to soldier, X self-destruct. Rebindable like the rest.
- **Limits:** battery (recon 150 s, bomb 120 s, FPV 60 s), signal range 300 m from you (static grows past 250 m,
  forced return at 300 m), minimum height 3 m over ground, maximum 120 m.
- **Feed HUD:** existing HUD parts only (compass strip, reticle set, tokens, glyph hints): battery, height, distance to
  you, signal, charges left, controls strip. Light scan-line overlay. Wireframe for review before it ships.
- **Your soldier:** stays where you left it, crouched, and can be shot. D4 decides what happens when he takes damage.

### 3.3 The three types
| Type | Action (RB) | Notes |
|---|---|---|
| **Recon** (observation) | Tag the enemy or vehicle under the reticle; anything in view for 2 s within 150 m is auto-tagged (existing tag markers, same duration as binocular tags). | When you press B it keeps orbiting the last point and keeps auto-tagging until the battery runs out. Quiet: heard at 25 m. |
| **Bomb drone** | Drop one bomb (2 per drone). Native impact marker from the `BombCamera` maths. | Loud: heard at 40 m. Returns to you after the last bomb, or B. |
| **FPV** (explosive) | Fast, agile; RB = detonate, or hit something at speed. | One way: the feed ends at the blast. Very loud close up. Damage D7. |

Kills from drones are credited to you, with a drone kill feed icon (Lucide `plane` stand-in until an icon is approved),
not to your binoculars or grenade.

## 4. Enemy drones (Enhanced only)

All three use one small flight controller: fly to a point, orbit a point, follow a target, dive at a target. No
pathfinding; they climb over terrain and buildings with a height check. Each has a visible marker once you spot or tag
it, a buzz you can hear before you see it, and can be shot down (recon 2 rifle hits, bomb 3, FPV 1).

| Type | Behaviour | Fair-play rules |
|---|---|---|
| **Observation drone** | Patrols a slow orbit over the objective area or the native car loop. If it sees you (line of sight, 80 m, cone below it) for 3 s, it reports: D6. | Can't see through roofs or smoke. Only flies while the enemy is not yet alerted, or orbits your last known position once they are. |
| **Bomb drone** | Launched when the enemy is alerted. Flies to you at 30 m, hovers, drops a grenade every 8 s (4 max), then leaves. | Hovers 2 s before each drop, with a falling whistle, so you can move. Doesn't follow you indoors. |
| **FPV** | Launched when the enemy is alerted and you are in a vehicle or in the open. Dives at you or your vehicle and explodes. | Rising whine plus a red marker 4 s before impact. Never targets you inside the exfil heli (it's invulnerable) or in the last 40 m to it. |

Budget (provisional, own count, not actors): Light = 1 observation; Standard = 1 observation + 1 bomb;
Heavy = 2 observation + 1 bomb + 2 FPV (D8). Max 2 enemy drones in the air at once. Launch point: an alerted
garrison or patrol squad near you (never from nowhere next to you); no squad in range = no launch, logged.

## 5. Interactions with work already in the build

- **Stealth victory:** your drones never break it unless a bomb or FPV hurts someone (native alert does that anyway).
  An enemy observation drone spotting you ends it (D6).
- **Call-in wheel:** adds a "Drones" group next to the SO-03 drops and SO-02 rewards. The approved FS-01 4-slot
  fire-support wheel is not built yet; when it is, drones stay in the call-in group, not in the 4 fixed slots.
- **SO-04:** observation reports reuse the hunter-killer team; enemy drones count toward the same "alerted" state.
- **Exfil:** enemy drones leave when the exfil heli is within 300 m; your drone is recalled when you board.
- **Co-op:** drones are our objects, so RavenM does not sync them. Explosions are already synced natively.

## 6. Risks

- Camera override + our own controls while your soldier is idle: need to block soldier input and keep the pause menu,
  wheels and tactical map working. Medium. Mitigation: same input-scope system as the vehicle camera and wheels.
- Drone collider and bullets: if the hitbox layer clashes, bullets may pass through. Low; fallback is a hit-sphere
  check on `Projectile` hits.
- Bots reacting to your drone (D5) is the only part that touches enemy behaviour; it uses only public native calls
  and is easy to switch off.
- Enemy drones look "home-made" next to native vehicles (D10).

## 7. Build plan (one combined build, as usual)

1. **SO-05a** drone core: model, flight, feed camera, controls (pad + KBM), HUD, battery and signal, recon drone,
   Call-in wheel group, charges in Spec Ops config. Pure model + tests (flight limits, battery, signal, charges, tag
   rules).
2. **SO-05b** bomb drone and FPV for you: bomb drop with impact marker, FPV blast, kill credit, D5 reactions.
3. **SO-05c** enemy drones: observation, bomb, FPV with budget, launch rules, markers, sound, shoot-down.
4. Combined build on top of whatever is newest from the encounters and vehicle drops threads, with a run list.
   Logs to `BepInEx/so05/drones-*.txt`, which I read from the laptop myself.

## 8. Decisions for Nick (recommended in bold)

- **D1 Who gets drones:** **both you and the enemy** / only you / only the enemy.
- **D2 How you control yours:** **you pilot them; a recon drone keeps orbiting and tagging when you leave it** /
  piloted only / no piloting (they fly themselves to the marked point).
- **D3 How you get them:** **charges per mission in the Spec Ops config, launched from the Call-in wheel (defaults:
  recon 2, bomb 2, FPV 2, all off by default like drops)** / only as side-objective rewards / unlimited with cooldowns.
- **D4 Your soldier while you fly:** **stays put and can be shot; the feed flashes red when it is hit and you're pulled
  back after 2 s** / feed warning only, no pull-back / soldier can't be hurt while flying (gamey).
- **D5 Enemy reaction to your drones:** **bots within hearing range look up at it and act as if under fire; alerted
  bots with line of sight have a small chance each second to hit it (simulated fire, no real bullets)** / no reaction
  (drones untouchable) / reaction only, never shot down.
- **D6 Enemy observation drone spots you:** **counts as being spotted: native alert near you, the SO-04 hunter-killer
  team is sent to where you were, stealth victory is lost** / it only marks you for nearby squads, no alert.
- **D7 Munitions:** **bomb drone drops a native mortar round (7 m, kills infantry, hurts light vehicles); FPV = native
  blast that kills infantry, destroys unarmored vehicles and takes ~40% off armor (same as the road mines)** /
  bomb drone drops the army's hand grenade (smaller, 5 m).
- **D8 Enemy drone mix:** **Light observation only; Standard adds a bomb drone; Heavy adds two FPVs; each type has its
  own toggle (on in Enhanced)** / every type from Standard up.
- **D9 Co-op:** **single player first; co-op later as its own step** (drones need new sync for guests) / host only now.
- **D10 Look and sound:** **simple model built in code (body, four arms, spinning rotors, team-tinted light) and a
  generated rotor buzz: no new asset files or licenses** / find a CC0 drone model and sound (needs a credits row).
