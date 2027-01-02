# SO-04 Enemy encounters and road mines: feasibility and plan (17 Dec 2026)

Status: PLAN ONLY. Nothing built. Needs Nick's decisions (section 7).
Ask (Nick 17 Dec 00:13 UTC): add the five proposed Spec Ops enemy encounters (road ambush, hunter-killer team,
counterattack, mortar spotter, exfil ambush) plus enemy **road mines**, so using vehicles is a lot riskier.
Code base: ravenfield-reloaded `claude/project-thread-wj3d7i` 6e86401 (0.85.20.18, on the laptop). Native facts are from
the EA41 decompile.

## 1. Summary

All six are feasible as **Enhanced Spec Ops** features that reuse the SO-01 director (budget ledger, validate then
create, logging, native squads and orders). None needs navmesh edits, map data or custom AI. Two things need a call
from you first:

- **Mortar spotter** reopens the 14 Dec exclusion of enemy mortars (D1).
- **Hunter-killer and counterattack** are the "bounded alert responses" that SO-01c was always going to be. I recommend
  these two replace the generic foot QRF, so SO-01c is closed by this work (D9).

Native Spec Ops stays untouched. Everything here is single player only (Enhanced is already unavailable in co-op), and
every encounter has its own toggle under Advanced.

## 2. Native facts this plan relies on (EA41)

| Fact | Why it matters |
|---|---|
| The native generator registers **car patrol loops** (`RegisterPatrol(Car, path)`) along the car navmesh between flags, which on most maps follows the roads. Our existing prefix already records every loop, even when the native car patrol itself is off (game length 0). The SO-01a probe found a car loop on 4 of 7 maps. | Roads for mines and road ambushes come from here: no road detection, no geometry analysis. No car loop = no mines and no road ambush on that map (logged, silently omitted). |
| **No native landmine** exists in EA41 (no mine class, no mine weapon). | Mines are simulated: a native explosive placed on the road plus our own small trigger. |
| `SpecOpsMode.c4ProjectilePrefab` (the native Spec Ops C4, `RemoteDetonatedProjectile`) has a public `Detonate()` and a configurable damage; native code sets damage to `vehicle.maxHealth * 2` for sabotage. | The mine body and blast: native model, sound, effects, damage, friendly fire and alerts. |
| `ActorManager.Explode` alerts every AI within 50 m and raises `ActorManager.OnExplosion` for every explosion. | Mine blasts are heard natively. A grenade or rocket near a mine can set it off (counter-play, section 3.1). |
| `ExfilHelicopter`: the helicopter and its crew are **invulnerable**; the player is invulnerable once inside; it slows at 300 m and lands at 40 m (`OnExfiltrationTouchdown`). | An exfil ambush cannot break extraction. It only adds pressure on the run to the helicopter. |
| Objective completion is latched (`SpecOpsObjective.CompleteObjective` runs once). A recaptured flag never un-completes. | A counterattack cannot undo a completed objective or block the endgame. |
| Native "search and destroy" = an `Attack` order with `targetSquad = attackerSquad` (patrols switch to it once any member spots a target). `AiActorController.ExtrapolateLastSeenTargetPosition` is public. | Hunter-killer: move to the last known position first, then the native search and destroy once they see you. |
| Native Spec Ops drops a defender's alert 20 s after he last had a target. | "Alerted too long" is measurable from native state (any defender with a spotted target). |
| Native mortar round: the Attack Boat `Mortar` projectile (FS-01a verified: 7 m radius, damage 150, real arc, whistle). There is no AI mortar weapon in army slots. | Mortar spotter fires native rounds from off-map (section 3.4). |

## 3. The encounters

Each row in the budget table (section 4) is a maximum. Every encounter is validated before anything is created, and a
skipped one leaves nothing behind and writes its reason to `BepInEx/so01/enhanced-*.txt`.

### 3.1 Road mines (your idea)

- **Where:** on the native car loops only, at least 250 m from insertion, at least 40 m from any flag (vehicles crawl
  through flags), and at least 150 m apart. Never at the exfil landing zone or on a steal-objective vehicle's start.
- **Shape:** a "mine line" of up to 3 mines laid across the road (3 m apart, at right angles to the loop direction), so a
  vehicle on that stretch has a real chance of hitting one rather than straddling a single mine.
- **Trigger:** a **ground vehicle with one of your team in it** (you, your squad, later co-op players) whose hull
  passes within ~1.5 m. Helicopters, planes and boats never trigger it. Infantry on foot never triggers it (they are
  anti-vehicle mines). Enemy vehicles never trigger it, so the native car patrol does not blow itself up.
- **Blast:** native C4 explosion (sound, effect, native damage to everything nearby, native 50 m alert).
  Damage is D3.
- **Counter-play:** the mines can be seen if you look (D2); binoculars tag a mine like an enemy; a grenade, rocket or
  any explosion within 4 m sets it off; driving slowly does not help (realism), but scouting on foot does.
- **Warning:** an HQ radio line at insertion when the map has mines (D4).
- **Cost:** mines are not actors, so they don't use the actor budget. They have their own count.
- **Risk:** low-medium. Unknown until tested: whether the native C4 prefab sits still when placed without being thrown
  (if not: hide it, keep a placed native model, and detonate through `ActorManager.Explode` plus a native explosion
  effect). The trigger is a cheap distance check every 0.2 s against the few vehicles that hold your team.

### 3.2 Road ambush

- **Where:** beside a stretch of car loop (same rules as mines), on infantry navmesh 15-30 m off the road (closest point
  on the navmesh, the same clamped method the garrisons use; nothing else is analysed). If the spot isn't valid, the
  next stretch is tried, then the ambush is skipped.
- **Who:** 4 bots in one Squad, native loadout, one of them with the army's anti-tank weapon when the army has one.
  They hold position, crouched, with slow detection (the native garrison recipe), so on foot you can find and clear
  them like a garrison.
- **Trigger:** a vehicle with your team in it comes within 60 m, or they spot you natively. Then they alert and get
  the native search and destroy order. Optional pairing: if a mine line is on the same stretch, the mine blast is the
  signal.
- **Stealth:** alerted ambushers block stealth victory, the same rule as garrisons.
- **Risk:** low. It is a garrison without a flag.

### 3.3 Hunter-killer team

- **Trigger:** you stay "in contact" for too long: some defender has had you spotted, continuously (gaps under 20 s,
  the native forget time), for 90 s on Standard, 60 s on Heavy.
- **Who:** 4 Veteran bots from the defending army, spawned at the native spawn positions of an unused flag 300-600 m
  away that no attacker can see (eye line check like the native searchlight test). No such flag = skipped.
- **Behaviour:** a Move order to your last known position (native extrapolation, refreshed every 10 s from any
  defender who still sees you). Once they spot you: native search and destroy. If they lose you for 120 s they return
  to the flag and become a garrison there.
- **On motorcycles** (2 Jan 2027, UNTESTED IN GAME): on our own maps, six times out of ten, the same four come on two
  Urals with sidecars and a PKM each, when a road joins their flag and your last known position (60 m at most from
  either). They ride there, hunt you from the saddle as long as anyone sees you, and get off within 30 m of the place to
  search on foot when they have lost you. No road, no room or anything else wrong: they walk as before, and the log says why.
- **Limits:** once per match on Standard, twice on Heavy (with 5 min between), never after exfil is called, never
  within 150 m of insertion during the first minute. Radio: "Enemy hunter team is tracking you."
- **Risk:** low-medium (native orders, native navmesh). Must not feel unfair: they head for where you were seen, not
  where you are.

### 3.4 Mortar spotter (needs D1)

- **Who:** in Standard/Heavy garrisons, the existing observer role becomes the spotter (he already fires flares).
- **When:** only while he himself has you spotted (native `HasSpottedTarget`) and his squad is alert. Never before an
  alert, never in the first minute near insertion, never at the exfil landing zone once the helicopter touches down.
- **How (recommended: simulated off-map battery):** 10 s after he spots you, rounds start to fall at your last seen
  position: native Mortar rounds dropped on the native arc from high above (the FS-01a verified round, so native
  damage, sound and alerts). The first round lands 30 m off and each one walks in (30, 20, 12 m spread), up to 6
  rounds, one every 5 s, then 60 s cooldown. No round lands within 25 m of a defender.
- **Counter-play:** kill the spotter and it stops at once; break his line of sight and it stops after the current
  round; moving out of the impact area works because rounds aim at where you were seen.
- **Alternative:** the mortarman with a real tube from SO-03_MORTAR_PLAN section 4. It needs a placed weapon and has more
  to go wrong. That plan's D1-D7 are still waiting for your answer; this plan doesn't need them.
- **Shared code:** "fire one native round onto a point" is the core FS-01b needs too (artillery). It will be written
  once, here, and FS-01b reuses it.

### 3.5 Counterattack

- **Trigger:** you complete a Clear objective, or you wipe out an enhanced garrison. A chance by density (Light 50%,
  Standard 75%, Heavy 100%), 45-90 s later.
- **Who:** 4 bots from an unused flag that is land-connected to that flag (native spawn point connection graph,
  infantry navmesh), 250-700 m away and out of your sight. None = skipped.
- **Behaviour:** native Move to the flag, then native Defend there (they become a garrison). They fight you if you are
  still there. The flag may change owner on the map, but the objective stays completed.
- **Limits:** none after the last objective (endgame), at most 1 Light / 1 Standard / 2 Heavy per match. Radio:
  "Enemy reinforcements moving on [flag]."
- **Stealth:** while alert they block stealth victory (garrison rule). If you cleared the flag quietly and left, they
  arrive unaware.

### 3.6 Exfil ambush

- **Trigger:** exfil is called (not on a stealth victory), when the helicopter starts its approach (300 m), so they
  arrive as it lands.
- **Who:** 4 bots from the native spawn positions of an unused flag within 450 m of the landing zone, out of your
  sight. None = skipped (D6).
- **Behaviour:** native Attack on your squad (search and destroy). The helicopter, its crew and you once on board are
  invulnerable natively, so the extraction always works; this only makes the run to the helicopter hot.
- **Radio:** "Contact near the LZ!"
- **Risk:** low. Exfil code is not touched.

## 4. Budget (all provisional)

The setup budget (garrisons, patrols, ambushes) and a new **response budget** (hunter-killer, counterattack, exfil
ambush) are tracked separately, cumulative and living, and the 40-defender total cap is rechecked before every
creation. A response reserves a whole squad or is skipped.

| | Light | Standard | Heavy |
|---|---|---|---|
| Setup budget (today 8 / 12 / 20) | 8 | 16 | 28 |
| Road ambushes (4 bots) | 0 | 1 | 2 |
| Mine lines (up to 3 mines each) | 1 | 2 | 4 |
| Response budget (new) | 4 | 12 | 20 |
| Hunter-killer (4 bots) | 0 | 1 | 2 |
| Counterattack (4 bots) | 1 | 1 | 2 |
| Exfil ambush (4 bots) | 0 | 1 | 1 |
| Mortar spotters | 0 | 1 | 2 |

## 5. Interactions with work already in the build

- **Steal a vehicle (SO-02):** the drive to the rendezvous can now hit mines. That is the point, but mines are never
  laid within 100 m of the stolen vehicle's start, so it can't blow up before you reach it.
- **Vehicle drops (SO-03):** dropped ground vehicles are at risk on the roads; helicopter drops are not.
- **Enemy attack helicopter, flares, garrisons, patrols:** unchanged. The new responses share the defender cap with them.
- **Stealth victory:** only the alert rule above is added. Mines and the spotter add none.

## 6. Build plan

| Slice | Content | Tests |
|---|---|---|
| SO-04a | Model + tests (placement along loops, spacing, exclusions, budgets, triggers, eligibility); road mines; road ambush | pure tests chained into So01DirectorTests |
| SO-04b | Hunter-killer, counterattack, exfil ambush (response budget), radio lines | pure tests for triggers and limits |
| SO-04c | Mortar spotter and the shared "native round onto a point" helper (if D1 = yes) | bracketing/spread/safety tests |

Then one combined build (like 0.85.20.16) on top of 0.85.20.18, coordinated with the vehicle drops thread, with a run
list. I read the logs from your laptop myself.

## 7. Decisions for Nick

- **D1 Enemy mortars:** reverse the 14 Dec exclusion for the mortar spotter? (Recommended: yes, Standard/Heavy, simulated
  off-map rounds called by the spotter; a real enemy mortar tube stays in the separate mortar plan.)
- **D2 Mine visibility:** partly visible (native C4 model low on the road, hard to see from a moving vehicle, visible on
  foot, binoculars tag it) (recommended), or completely hidden.
- **D3 Mine damage:** destroys unarmored vehicles outright and leaves armored ones (APCs, tanks) badly damaged at
  about 40% health (recommended), or destroys everything.
- **D4 Mine warning:** HQ radio line at insertion when mines are present (recommended), or no warning.
- **D5 Counterattack trigger:** after a cleared objective or a wiped garrison, with a chance by density (recommended),
  or after Clear objectives only.
- **D6 Exfil ambush spawn:** only from a nearby unused flag, otherwise skipped (recommended, matches your no-geometry
  rule), or also from navmesh points around the landing zone.
- **D7 Budgets:** the numbers in section 4 (recommended), or keep today's setup budgets and fit ambushes inside them.
- **D8 Defaults:** each encounter is its own toggle under Advanced in the Spec Ops match settings, default On when
  Mission = Enhanced (recommended), or default Off like the attack helicopter.
- **D9 SO-01c:** hunter-killer + counterattack replace the generic foot QRF and close SO-01c (recommended).
- **D10 Delivery:** build all of it (04a-c) and ship one combined build for one test session (recommended, your usual
  preference), or stop for review after 04a (mines + road ambush) first.
