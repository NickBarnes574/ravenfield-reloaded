# Enhanced Spec Ops: Battlefield Immersion, Phase A technical audit

Status: **Audit only. Nothing is implemented, built or installed.** Waiting for Nick's approval (section 14).
Date: 25 Dec 2026.

**What was read.** Reloaded `87d305c` (0.85.20.38, the build now on the laptop). RavenM fork `f85faf8` (CoopApi v13).
The game's own code, decompiled from EA41. The probe files and 29 Enhanced match logs from 16 to 25 December.
0.85.20.38 has no run logs yet, so everything about flares, the alert level, squad takeover, the convoy and the
newest garrison rules comes from code only. No tests, builds or game runs were made for this audit.

| Label | Meaning |
|---|---|
| **[V]** | Verified by reading the code named or counting from the logs. Not the same as seen in game. |
| **[V-game]** | Observed in one of Nick's recorded runs. |
| **[I]** | Inferred. It follows from the code, but nobody has run it. |
| **[?]** | Requires a technical probe (section 11). |

**Package names.** The brief's SO-02 to SO-05 are already used in this project for other features. This document
uses IM numbers for the brief's packages.

| Brief | Here | Not to be confused with |
|---|---|---|
| SO-02 Enemy garrisons and fixed weapons | **IM-02** | Project SO-02, side objectives and rewards |
| SO-03 Regional awareness | **IM-03** | Project SO-03, vehicle drops |
| SO-04 Aerial recon and drones | **IM-04** | Project SO-04, encounters and mines |
| SO-05a / SO-05b Insertion sequences | **IM-05a / IM-05b** | Project SO-05, drones |

---

## 0. Summary

**Recommendation: feasible. Build it in the order of the brief, after a short probe build.** Most pieces exist already;
the work is mainly to join them up and make them cheaper, not to add more.

1. **Garrisons: feasible, but not by adding soldiers everywhere at once.** Frame rate already falls from a median
   of about 45 fps with 30 to 39 living defenders to about 38 to 40 with 40 to 59. Every flag can feel occupied if soldiers
   appear only at flags the player is approaching, out of sight, from one shared budget.
2. **Fixed weapons: the game supports them, but Spec Ops leaves nearly all of them empty.** Our code sends one guard to a
   gun, and only after the garrison is alerted. In 8 logged checks at flags with guns, 3 still had nobody on a gun
   after 20 seconds.
3. **Awareness: feasible and overdue.** Three of our systems each keep their own "last seen" position, one of them by checking
   every soldier every frame. None has a location-based state. One shared service should replace all three.
4. **Drones: the cause is a rule of ours, not low health.** Each soldier rolls to hit separately with no limit on how
   many shoot. Three alerted soldiers at 50 m bring your bomb drone down in about 25 seconds, which matches the logs.
   Your own squad does the same to enemy drones.
5. **Helicopter insertion: feasible in single player.** The game has a natural window before the mission goes live. The weak
   point is landing: of four logged helicopter deliveries, one landed cleanly. It needs a strict fallback.
6. **Airborne insertion is possible for the player, but the plane is only scenery.** Maritime and ground are possible on
   some maps only.
7. **Co-op is the largest gap.** Enhanced Spec Ops is switched off entirely in co-op today, so every co-op
   requirement in the brief depends on turning that on first.

**Recommended next step:** approve **IM-01**, a measurement and probe build with no gameplay change, and then IM-02.

---

## 1. What already exists in 0.85.20.38

Files are in `src/RavenfieldController/`.

| Brief asks for | Already there | Gap |
|---|---|---|
| Garrisons at enemy flags | 1 to 4 garrisons of 3 at flags without an objective (`So01Director.CreateGarrison`) | Other flags stay empty; size ignores difficulty and map size; all are created at the start |
| AI on fixed weapons | One guard per garrison, after alert (`UpdateGarrisons`) | Not before alert; never more than one; no variety by gun type |
| Existing map vehicles | Native car, boat and helicopter patrols; convoy (`So08Convoy`) | No parked garrison vehicles |
| Response to nearby combat | 500 m detection and a Defend order after alert; observers fire flares | Neighboring flags don't react |
| Population budget | Shared ceiling of 56 living defenders (`So01ProbeModel.CapSingle`) | Several separate ledgers; the game's own spawns ignore the ceiling |
| Unaware to Searching states | Global alert level and last-position search (`So07Threat`) | Whole-map, not regional; vehicles and garrisons don't search |
| Drones that find the player | Observation drone with view cone, 80 m sight and 3 s to detect (`So05Drones`) | Few patterns; doesn't react to damage |
| Helicopters that find the player | Native flare helicopter; optional attack helicopter patrol, default Off | Sightings aren't shared |
| Extraction helicopter | Native, plus our repair and moving landing zone (`ExfilFix`, `So07Threat`) | Reverse trip doesn't exist |
| Insertion | Native on-foot start only | Everything else |

---

## 2. Audit item 1: AI spawning and population

| Finding | Label | Where |
|---|---|---|
| The mode creates its soldiers per scenario: 3, 4 or 6 by difficulty, sometimes one more. Infantry patrols have 4 | [V] | `SpecOpsScenario`, `SpecOpsPatrolGenerator` |
| A long mission (length 3) starts with 35 to 38 defenders before Enhanced adds anyone | [V-game] | `so01/enhanced-*.txt` |
| Enhanced adds up to 8, 12 or 20 (Light, Standard, Heavy) at the start, plus responses with their own ledgers | [V] | `So01DirectorModel`, `So04EncounterModel`, `So06SupportModel` |
| Defenders have peaked at 64, above our ceiling of 56, because native arrivals, such as the flare helicopter and its crew, don't check it | [V-game] | Eclipse Fortress, 25 Dec |
| The game can reuse a dead soldier's slot instead of creating a new one | [V] | `ActorManager.GetSpawnableAIActor` |
| The game has no cheap mode for distant soldiers | [V] | OP-01 audit, section on performance |
| Creating a whole set of garrisons at once takes 40 to 66 ms, a visible hitch if done mid-mission | [V-game] | `Generate` timing lines |
| Quietly removing an unseen, unalerted squad has no effect on objectives, stealth victory or kill counts | [?] P2 | `Actor.KillSilently`, `Squad` |

**Consequence.** "All enemy flags are populated" and "budgets are kept" conflict only if everyone must exist at once.

## 3. Audit items 2 and 3: flags and fixed weapons

| Finding | Label | Where |
|---|---|---|
| All flags are in one list. At mission start the mode gives them all to the enemy, turns capture off and allows only transport vehicles | [V] | `ActorManager.spawnPoints`, `SpecOpsMode.InitiaizeSpawnPoints` |
| Each flag has authored soldier positions, some of them indoors. Using them needs no knowledge of buildings, and adds none | [V] | `SpawnPoint.RandomPatrolPosition` |
| Our garrisons skip objective flags, flags within 150 m of the insertion, and flags with no land route to an objective | [V] | `So01ProbeModel.Garrison` |
| Eligible flags are often left over: 3 to 5 eligible, 2 or 3 used on Eclipse Fortress | [V-game] | 25 Dec logs |
| Some missions got no garrison at all, including several on Woodedhills on 24 Dec | [V-game] | The ceiling was 40 then; now 56 |
| Fixed weapons belong to a flag if they stand inside its protected radius. Others belong to no flag | [V] | `SpawnPoint.turretSpawners`, `protectRange` |
| Types are machine gun, anti-tank and anti-air. Eclipse Fortress has 76 active guns; none was manned at the start | [V-game] | probe files |
| The native Defend order looks for guns itself, but in Spec Ops it accepts only anti-air guns or flags set to always man guns | [V] | `SpawnPoint.GetAvailableTurret`, `Squad.DefendSpawn` |
| Ordering a soldier into a gun reserves the seat, so two can't be sent to the same one | [V] | `AiActorController.GotoAndEnterVehicle`, `Vehicle.ReserveSeat` |
| 20 s after alert, at 8 checks with active guns: 5 had a gunner, 3 had none | [V-game] | "turret check" lines |
| Garrisons can die almost at once when attacked. One was wiped out 2 s after alert, before anyone reached a gun | [V-game] | Eclipse Fortress |
| A gunner seated from the start stays unalert and doesn't break stealth | [?] P1 | `AiActorController`, seat behavior |
| Some guns can't be reached on foot, or face a wall on some maps | [?] P1 | Workshop maps |

Only flags are enumerated this way. Guns that belong to no flag can be listed, but they have no owner to
place a crew for, so version one should leave them empty.

## 4. Audit item 4: detection and awareness

| Finding | Label | Where |
|---|---|---|
| Native sight uses distance, field of view, fog, terrain and buildings, spread over many frames | [V] | `ActorManager.UpdateActorInteractions`, `AiActorController.GetTargetSight` |
| A soldier becomes alert when he sees a target, is shot at, or hears an enemy within 50 m | [V] | `AiActorController`, `ActorManager.ActorCanHearEnemy` |
| "Hears" means a loud shot, or any enemy seated in a vehicle that isn't a fixed gun | [V] | `ActorManager.ActorCanBeHeard` |
| Alert spreads inside a squad and raises an event. It never spreads between squads, except by flare | [V] | `Squad.SetAlert`, `Squad.onAlerted`, `SpecOpsMode.FireFlare` |
| Native "search and destroy" always knows where its target squad is, even unseen | [V] | `Order.targetSquad`, `Squad` |
| We keep three separate trackers, each going through all soldiers: encounters (once a second), flares (once a second) and drones (every frame) | [V] | `So04Encounters.AnySpotted`, `So06Support.Scan`, `So05Drones.UpdateEnemies` |
| Each tracker has one last-known position for the whole map; the latest sighting wins | [V] | same |
| Search covers foot patrols, hunters and ambushes. It leaves out garrisons, vehicles and native scenario squads | [V] | `So07Threat` |
| Drone reports alert every squad within 200 m directly. 5 of 7 logged reports reached nobody | [V-game] | `So05Drones.Report`, drone logs |
| Enemy bomb and FPV drones steer to the player's live position, seen or not | [V] | `So05Drones.PlayerAim` |

The last two rows matter most. Reports are often wasted because no squad is near, and attack drones break the brief's "no
omniscience" rule today.

## 5. Audit item 5: drones and helicopters

### 5.1 Why drones die quickly

| Finding | Label | Where |
|---|---|---|
| The game's AI never shoots at drones. Our own rule simulates it: each soldier rolls once a second, 8% at close range falling to 0 at 150 m | [V] | `So05DroneModel.HitChance`, `So05Drones.SimFire` |
| There is no limit on how many soldiers roll at once | [V] | `SimFire` |
| Any alerted enemy within 150 m with a clear line shoots at your drone, even if he never noticed it | [V] | `SimFire`, `ai.IsAlert()` |
| Flying faster than 10 m/s halves the chance, but the bomb drone's top speed is exactly 10, so it never qualifies | [V] | `HitChance`, `DroneSpec.Bomb` |
| Each hit takes 25. Your bomb and recon drones have 100; the enemy's have 60 (observation), 90 (bomb) and 20 (FPV) | [V] | `So05DroneModel` |
| Your bomb drone was shot down 10 times, after 14 to 78 s (median about 33 s) | [V-game] | drone logs |
| Enemy bomb drones: all 7 lost were shot down, after 14 to 51 s (median 24 s) | [V-game] | same |
| Your squad's simulated fire caused 13 of the 20 logged hits on enemy bomb drones; you caused 7 | [V-game] | same |
| Enemy observation drones fell only to your own shots: 6 lost, 9 hits | [V-game] | same |
| Enemy FPV drones reached you in 3 of 7 attacks; 2 were shot down and 2 crashed | [V-game] | same |
| Enemy drones never dodge, climb away or retreat when hit | [V] | `So05Drones` |

Expected time to bring down your bomb drone at 50 m under today's rule, from the formula:

| Alerted soldiers with a clear line | Average time |
|---|---|
| 1 | 75 s |
| 3 | 25 s |
| 5 | 15 s |

### 5.2 Which mechanism should do reconnaissance

| Option | Verdict |
|---|---|
| Native helicopter AI | Use it for helicopters. It flies Workshop aircraft with their own settings, and detection comes from the crew |
| Existing drone controller | Use it for drones. It is ours, code-built, and needs no Workshop vehicle |
| Separate recon component | **Recommended for sensing only.** It watches, decides whether the target was seen, and reports to IM-03. It never flies anything |

For helicopters the component listens to the crew's native sightings. It must not add its own vision, because a
second detection system would be stronger than the terrain-aware native one. A Workshop aircraft that can't hover, circle or
carry a crew keeps its native roaming. If no aircraft suits, the mission has drones only, and that isn't an error.

The attack helicopter patrol already exists and is Off by default. A quieter scout version would be
the same order with weapons use left to native AI.

## 6. Audit item 6: extraction helicopter and helicopter insertion

| Finding | Label | Where |
|---|---|---|
| Extraction rolls the attacker's transport helicopter. If it has too few seats or isn't a helicopter, the built-in one is used | [V] | `ExfilHelicopter.CustomHelicopterPrefabIsValid`, `exfilHelicopterPrefab` |
| It flies with a native crew, stays above terrain, slows within 300 m and lands within 40 m | [V] | `ExfilHelicopter`, `CalculateFlightAltitudeLimit` |
| Its class only handles pick-up, and its state is private. Insertion should copy the recipe, not reuse the object | [V] | `ExfilHelicopter.AllAttackersPickedUp` |
| Our helicopter delivery is already such a copy. Of 4 logged flights, 1 landed cleanly (62 s) | [V-game] | `So03Drops`, `so03` logs |
| The other 3: one began landing but hadn't settled at the 150 s limit, one never reached the landing stage, one was lost after 9 s. The cause is unknown | [V-game] | same; P3 |
| Until the mission is live, native objectives, patrol logic, defeat and extraction all wait. Our Enhanced features wait too | [V] | `SpecOpsMode.gameIsRunning` and each `So0x` runtime |
| The window sits between `SpawnAttackers()` and `gameIsRunning = true` | [V] | `SpecOpsMode.PlayerSpawnSequence` |
| Enemy sight still works during that window. Marking the squad as ignored stops it, as the native exfil crew does | [V] | `Actor.isIgnored`, `CanBeSeen` |
| Being ignored does not stop hearing. A helicopter within 50 m of a soldier alerts him anyway | [V] | `ActorManager.ActorCanBeHeard` |
| Protection is cleared by a respawn, but the ignored flag isn't. Insertion must clear both itself on every path | [V] | `Actor.SpawnAt` |
| Flags have authored or generated landing zones. The generator checks for flat, clear and dry ground | [V] | `PathfindingManager.TryGenerateSpawnPointLandingZone` |
| The briefing, garrison distances, mines and flares all use one insertion position | [V] | `attackerSpawnPosition` in `Briefing`, `So01Director`, `So04Encounters`, `So06Support` |

**Consequence.** The landing zone has to be chosen where the game picks its insertion position (`FindAttackerSpawn`), before
garrisons are placed. If it is chosen later, the briefing and the 150 m safety distance will be wrong.

## 7. Audit item 7: parachutes and the other methods

| Method | Evidence | Verdict |
|---|---|---|
| Airborne | Every soldier has a native parachute. The player can open theirs while falling, and Skirmish already drops the player from 102 m [V]. The plane is an animation without seats [V]. AI opens its chute by itself only after being knocked over [V] | Feasible as "jump begins in the air". A ride inside the plane isn't. Squad scatter needs a probe [?] P5 |
| Maritime | Native boat patrols and boat spawning exist [V]. A boat loop was found on 3 of 7 probed maps [V-game] | Only on maps with a boat route from open water to a walkable shore. Disembarking at a shore is [?] P6 |
| Ground | Native car paths exist [V]. A car loop was found on 4 of 7 maps [V-game] | Only on maps with a road connection. A vehicle start is louder than on foot: see hearing in section 4 |
| Automatic | Our rule | Picks from methods that pass validation; on foot if none do |

## 8. Audit item 8: co-op

| Finding | Label | Where |
|---|---|---|
| Enhanced Spec Ops, drones and squad takeover are all switched off in co-op | [V] | `So01DirectorModel.Plan`, `So05Drones`, `SquadTakeover` |
| The host creates scenarios, picks the insertion and creates patrols. The guest skips those steps | [V] | RavenM `SpecOpsStatePacket.cs` |
| Host soldiers and vehicles are sent to the guest | [V] | RavenM actor and vehicle packets |
| Both players already start together: the host sends one insert event after both are ready | [V] | `CoopInsert.cs`, `InsertGateModel.cs` |
| Host flares, radio lines, seat conflicts and short shared values already have channels | [V] | `FireFlarePacket`, `CoopRadio`, `CoopSeats`, `CoopApi.SetSharedValue` |
| On the host, the guest is a soldier without native AI decisions, but host defenders can see and shoot it | [I] | RavenM `UpdateSight` patch |
| A guest places itself at the insertion position. Seating it in a host-flown helicopter before play starts has never been tried | [?] P4 | `SpawnAttackersPatch` |
| Our drones aren't native vehicles, so the guest wouldn't see them without a new message | [V] | `So05Drones` |
| The co-op ceiling of 32 defenders is below the 35 to 38 a long mission starts with. No garrison would fit there | [V] | `CapCoop`; logs |

**Authority rule for all packages:** the host decides population, awareness, drones and insertion state. The guest
only sends what the host can't know (ready, skip request, seated) and shows what it is told.

## 9. Audit item 9: Workshop risks

| Risk | Handling |
|---|---|
| A flag without usable soldier positions, or cut off from land | Skip that flag and log why. An empty flag is acceptable, a stuck soldier isn't |
| A gun that can't be reached or is badly placed | One failed attempt retires that gun for the match |
| A modded gun or aircraft with unusual seats | Check seats and type when used; never match by name |
| A replaced helicopter that can't land | Fall back to the built-in helicopter, then to on foot |
| No valid landing zone, or trees the check misses | Validate clear sky, then rely on the timeout |
| Maps with hundreds of props or vehicles, such as Eclipse Fortress (119 vehicles) | Density adapts to the measured living population |
| Maps with their own scripted mode | Not touched |
| Other modes | Every new piece starts only when `SpecOpsMode` is active and Enhanced is on |

## 10. Audit item 10: performance

**Baseline.** From the 30-second lines in the 29 logs, Proton on the laptop. Maps and combat differ between rows, so
this shows a trend, not a clean measurement of cost per soldier.

| Living defenders | Samples | Median fps | Median 1% low |
|---|---|---|---|
| 10 to 19 | 51 | 50 | 28 |
| 20 to 29 | 54 | 49 | 26 |
| 30 to 39 | 214 | 45 | 22 |
| 40 to 49 | 68 | 38 | 19 |
| 50 to 59 | 52 | 40 | 18 |
| 60 and up | 4 | 30 | 17 |

Eclipse Fortress is the worst case so far: session averages of 27.5 to 31.2 fps with 1% lows of 13 to 14.

| Bottleneck | Label |
|---|---|
| Living soldiers: thinking, movement and animation. Native sight checks are not the problem, at roughly 13 pairs per frame for 8 against 64 | [I] from `UpdateInteractionTime` and the table |
| Our three all-soldier scans, one of them every frame | [V] in code, cost not measured |
| Drone fire: soldiers times drones once a second, with a line check for each | [V] in code, cost not measured |
| Creating many soldiers in one frame | [V-game] 40 to 66 ms |
| Memory and network | Not measured yet: IM-01 |

**Proposed budgets**

| Budget | Value |
|---|---|
| Living defenders, single player | Never above today's 56, everything counted, native crews included |
| Living defenders, co-op host | Set after measuring; 32 is unusable on long missions |
| New work per frame, all packages together | 0.5 ms average, 2 ms worst |
| Soldiers created per frame | 1 |
| Drones in the air | 2, as today |
| Frame rate | Median and 1% low within 5% of 0.85.20.38 on the same map, seed and settings |

---

## 11. Technical probes (IM-01, proposed)

One build with developer-only checks, no gameplay change, writing to the existing `so01` logs. Nick would play normally.

| Probe | Question | Pass |
|---|---|---|
| P1 | Can a guard sit at a gun from the start, stay unalert, and get out again? | At least 80% of reachable guns on 3 maps |
| P2 | Can an unseen squad be created and withdrawn mid-mission cleanly? | No objective, stealth or kill-count change; no frame above 8 ms extra |
| P3 | Why do helicopter landings fail? | Ten landings each with the built-in and a Workshop helicopter, reason logged for each failure |
| P4 | Can a co-op guest ride in a host-flown helicopter before play begins? | Both seated, both get out, five times in a row |
| P5 | Does a squad jump land together and on walkable ground? | All within 60 m of the leader, 10 jumps |
| P6 | Can a boat put a squad ashore? | Two maps, 5 runs each |
| P7 | Cost per system, plus memory and network | Same map and seed, Native against Enhanced; small, medium and large map |

P1, P2, P3 and P7 come first. P4 can wait for the co-op step, and P5 and P6 for IM-05b.

---

## 12. Architecture

**Four shared services.** Rules stay in plain, tested models; thin runtimes touch the game. They ask a small
mission interface (`IMissionHost`, as OP-01 recommends) for sides, flags and whether the mission is live. Spec Ops
implements it first, so Operations can reuse them later.

| Service | Job | Replaces |
|---|---|---|
| `Population` | One count and one ledger for every living defender. Reserves places by priority: objectives, garrison near the player, response, patrol | The separate SO-01, SO-04 (setup and response) and SO-06 ledgers |
| `Awareness` | Contacts with place, time, source and certainty; one state per squad and flag area | Three trackers |
| `ReconSensor` | Turns a drone or crew sighting into a contact | `So05Drones.Report` |
| `Insertion` | One state machine: Prepare, Ride, Unload, Live, or Fallback | None |

### 12.1 IM-02 garrisons

- **Plan at the start, spawn on approach.** Every eligible flag gets a planned garrison. Its soldiers appear when the player is
  about 350 m away, at a native position out of sight and at least 150 m off. If no hidden position exists, they are
  placed at the mission start or not at all.
- **Withdraw only when safe:** beyond 500 m, unalerted, unseen and unhurt. Casualties are remembered, so a cleared flag stays cleared.
- **Reuse first.** A native squad already within a flag's range fills the role, and no new soldiers are created.
- **Size:** outpost 2, garrison 3 to 4, strongpoint 5 to 6, by density, difficulty, number of guns and distance to objectives.
- **Guns:** one gunner in place from the start at outposts and garrisons, two at strongpoints. Anti-air guns are manned only if the player
  has air support or arrives by helicopter; otherwise machine guns come first.
- **No new markers or objectives.** Garrisons never count toward victory.

### 12.2 IM-03 awareness

| State | Entered by | Behavior | Left by |
|---|---|---|---|
| Unaware | Start | Native idle or patrol | Any contact in the area |
| Suspicious | A nearby shot, a neighbor's report, an uncertain drone glimpse | One pair looks toward the place | 45 s without more |
| Alerted | Native alert or a confirmed sighting | Native combat | 20 s without sight |
| Searching | Contact lost | Search around the last position with Move orders | Contact, or expiry after 120 s |

- **Sources:** `Squad.onAlerted`, `AiActorController.onDetectedEnemy`, the drone sensor, flares. A single check
  every half second handles expiry. Nothing reads the player's position directly.
- **Spread:** a confirmed contact reaches squads and flag areas within 250 m after 5 to 10 s, and one hop only.
- **No churn:** a repeat within 40 m and 15 s refreshes the contact and sends nothing.
- **Alert level:** today's global level stays, but is fed by contacts and only affects how much support may be called.
- **Attack drones** go to the last contact and must find the player themselves.

### 12.3 IM-04 drones and helicopters

For **both** your drones and the enemy's, unless Nick decides otherwise:

- At most two soldiers of a side may engage one drone, chosen by distance.
- A soldier must notice the drone first, then track it for 1.5 s before firing. General alert is no longer enough.
- The speed bonus becomes gradual, so moving at any speed helps and hovering is the risk.
- Health and damage stay as they are. Your own bullets and theirs still hit normally.

Under the two-shooter rule, a hovering bomb drone at 50 m would last about 38 s on average against any number of soldiers, and longer
when moving. Final values come from tests.

For enemy drones only:

| Type | Behavior |
|---|---|
| Observation | Height 40 to 70 m, varied loops and legs instead of a fixed circle, pauses of 3 s at most. When hit: jink and climb. Below half health: leave |
| Bomb | Approaches from the last contact, keeps moving between drops, never stops above the player for more than 2 s |
| FPV | Unchanged dive, but aims at a contact and gives up without one |

### 12.4 IM-05 insertion

1. The host picks a method and landing place in `FindAttackerSpawn`, so the briefing and all distances agree.
2. A wrapper around `PlayerSpawnSequence` creates the squad natively and then seats it in the helicopter.
3. The squad is ignored and protected, and seat changes are locked. The route stays more than 50 m from known enemies.
4. Everyone gets out. Protection and the ignored flag end when the last member is out, or 5 s after touchdown.
5. Only then does the mission go live. The helicopter leaves and is removed out of sight.

| Problem | Response |
|---|---|
| Skip pressed (A, or the native skip keys) | Fade, place the squad at the landing zone, go live |
| Missing or unsuitable helicopter, too few seats | Built-in helicopter |
| No valid landing zone | On foot |
| No landing 20 s after arrival, or 90 s in total | Fade, place the squad at the landing zone |
| Helicopter lost or any error | Same, and restore every flag |

The final fallback is always the game's own start, so a failure can't end a mission. Extraction code isn't changed.

### 12.5 Settings

In the existing ENHANCED SPEC OPS section, with the existing controls, for controller, mouse and keyboard:

| Setting | Choices | Default |
|---|---|---|
| Garrison density | Off, Light, Standard, Heavy | Follows Encounter density |
| Enemy aerial reconnaissance | Off, Drones, Drones and helicopters | Drones |
| Insertion method | On foot, Automatic, Helicopter (others when built) | On foot |

The current garrison, enemy observation drone and attack helicopter switches would fold into the first two. No new HUD.
Radio lines are limited to insertion, first confirmed detection, and a fallback worth explaining.

---

## 13. Packages, acceptance and risks

Each package is its own build and review.

| Package | Accepted when | Main risk |
|---|---|---|
| **IM-01** probes | P1, P2, P3 and P7 answered from logs; gameplay unchanged | None to gameplay |
| **IM-02** garrisons | Every eligible flag the player approaches is occupied or logged with a reason. At least 80% of reachable planned guns have a gunner before contact. No visible spawn. Never above 56. Objectives and stealth victory work. Unsuitable maps still complete | Withdrawing soldiers (P2). Without it, use fewer garrisons, fixed at the start |
| **IM-03** awareness | Contacts expire. Units over 250 m away stay unaware without a report. No order repeated within 15 s for the same contact. Breaking sight leads to a search at the last position, not at the player. Old trackers removed and measured cost lower | Changes how SO-04 to SO-07 behave; needs its own regression run |
| **IM-04** recon | An observation report reaches at least one unit, or is logged as out of range. No detection through terrain. Your bomb drone's median life at least doubles from 33 s. Enemy drones still fall to rifle fire. Health unchanged | Drones becoming annoying; tuned after one run |
| **IM-05a** helicopter | 20 single-player insertions on 5 maps, two of them large Workshop maps, all reach a live mission. No alert before going live. Skip works at any moment. No protection left afterward. Extraction still works | Landing reliability (P3) |
| **IM-05b** others | Same tests for each method; offered only on maps that pass validation | Map support |
| **Co-op step** | Two-computer run: same garrisons, contacts, drones and insertion on both; one player leaving or skipping doesn't block the other | Largest unknown; needs a small RavenM addition |

**Regression for every package:** Battle and one other mode start and finish; deployment and loadouts; native Spec Ops with
Enhanced off is unchanged; extraction; co-op Spec Ops as it works today; unit tests.

**Co-op placement.** The brief asks for co-op in each package. I recommend writing each one host-ready, but testing it
in single player first and enabling co-op as one step after IM-04. Then co-op insertion can build on it.

---

## 14. Decisions for Nick

| # | Decision | Recommendation |
|---|---|---|
| **D1** | What to approve now | **IM-01 only.** Its results decide how IM-02 is built |
| D2 | Whose drones should be harder to shoot down? | Both, through the same rules |
| D3 | May garrisons appear as you approach, always out of sight? | Yes. The alternative is fewer occupied flags |
| D4 | Gunners on guns before an alert (you approved one, after alert, on 16 Dec) | Yes: one, or two at strongpoints |
| D5 | Default insertion | On foot until helicopter insertion passes its tests, then Automatic |
| D6 | Co-op timing | One step after IM-04 |
| D7 | Play 0.85.20.38 first? | Yes, one or two missions. It gives the baseline and tests four unplayed features this work builds on |

Only D1 is needed to continue. The others can be answered with IM-02.

**Update, 25 December 21:00 UTC:** Nick approved IM-01 at 20:20 and, after its results, IM-02 with garrisons that appear out of sight
(D3) and calm gunners, one per garrison or two at strongpoints (D4). D2, D5, D6 and D7 are open.
