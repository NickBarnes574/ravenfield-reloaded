# Migration guide: Reloaded Tactical Graphics 1.x to Lucide Tactical 2.0

This covers all 205 assets of the previous library (1.0, 1.1 and 1.2 share the same names and IDs). The same table is in `migration.csv`.

## What changes for every asset

- **Nothing is drop-in.** Every ID (`tactical.vehicle.tank`) and file path (`SVG/vehicle/tank.svg`) is gone. 2.0 names are flat (`vehicle-main-battle-tank`) and live in tier folders.
- **Canvas sizes changed**, so layouts that assumed the old sizes need checking. Old vehicles were 160 × 100; 2.0 vehicles are 24 × 24 (Tier 1) or 128 × 64 (Tier 2).
- **Tinting changed.** 1.x art was greyscale meant for a multiply tint. 2.0 art is pure white with no greys; tint it with a flat colour.
- **One old vehicle or weapon now maps to two assets** where both exist: a Tier 1 icon and a Tier 2 silhouette (`-large` for vehicles). The table names the Tier 1 asset for vehicles.

## Actions

| Action | Count | Meaning |
|---|---|---|
| replaced | 86 | Same meaning, new drawing, new name |
| merged | 13 | Folded into a broader 2.0 asset; the old distinction is lost |
| changed | 9 | A nearest 2.0 asset exists but **means something different**. Read the note before swapping |
| removed | 97 | No 2.0 asset. The note names the nearest one where there is one |

## Assets whose meaning changed

These are the ones to check by hand.

| Old ID | New asset | What changed |
|---|---|---|
| `tactical.map.unit-artillery` | `map-fire-support` | Was an artillery unit marker; the 2.0 icon marks fire support (an impact burst), not a unit |
| `tactical.map.unit-supply` | `map-supply-point` | Was a unit marker; the 2.0 icon marks a place |
| `tactical.map.aircraft` | `map-air-support` | Was an aircraft contact; the 2.0 icon marks air support |
| `tactical.map.naval` | `map-naval-support` | Was a naval contact; the 2.0 icon marks naval support (Lucide anchor) |
| `tactical.map.spotter` | `map-observation-point` | Was a spotter unit; the 2.0 icon marks an observation point |
| `tactical.equipment.deploy-beacon` | `equipment-deployable` | Was a spawn beacon; the 2.0 asset is deployable cover (sandbags with a marker flag). Do not reuse it for a beacon |
| `tactical.hud.reticle-circle` | `reticle-bomb` | Was a general circle reticle; in 2.0 the ring with cross ticks is the bomb reticle |
| `tactical.hud.reticle-bracket` | `reticle-missile` | Was a general bracket reticle; in 2.0 corner brackets with a seeker ring are the guided-missile reticle |
| `tactical.menu.network` | `menu-host-game`, `menu-join-game` | Was one network graphic; 2.0 separates hosting from joining |

## Vehicles (35)

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.vehicle.tank` | Main battle tank | replaced | `vehicle-main-battle-tank` |  |
| `tactical.vehicle.heavy-tank` | Heavy tank | merged | `vehicle-main-battle-tank` | 2.0 has one main battle tank |
| `tactical.vehicle.light-tank` | Light tank | replaced | `vehicle-light-tank` |  |
| `tactical.vehicle.tank-destroyer` | Tank destroyer | removed |  | Not in the 2.0 vehicle list; nearest is vehicle-light-tank |
| `tactical.vehicle.tracked-apc` | Tracked APC | merged | `vehicle-ifv` | The 2.0 tracked troop carrier is the IFV; vehicle-apc is wheeled |
| `tactical.vehicle.wheeled-apc` | Wheeled APC | replaced | `vehicle-apc` |  |
| `tactical.vehicle.ifv` | Infantry fighting vehicle | replaced | `vehicle-ifv` |  |
| `tactical.vehicle.recon-car` | Recon vehicle | removed |  | Not in the 2.0 list; nearest is vehicle-jeep |
| `tactical.vehicle.jeep` | Light vehicle | replaced | `vehicle-jeep` |  |
| `tactical.vehicle.armed-jeep` | Armed light vehicle | replaced | `vehicle-armed-jeep` |  |
| `tactical.vehicle.armored-car` | Armored car | removed |  | Not in the 2.0 list; nearest is vehicle-apc |
| `tactical.vehicle.quad` | Quad bike | replaced | `vehicle-quad-bike` |  |
| `tactical.vehicle.motorcycle` | Motorcycle | removed |  | Not in the 2.0 list |
| `tactical.vehicle.cargo-truck` | Cargo truck | merged | `vehicle-transport-truck` | One transport truck in 2.0 |
| `tactical.vehicle.troop-truck` | Troop transport | merged | `vehicle-transport-truck` | One transport truck in 2.0 |
| `tactical.vehicle.fuel-truck` | Fuel truck | removed |  | Not in the 2.0 list |
| `tactical.vehicle.ambulance` | Ambulance | removed |  | Not in the 2.0 list |
| `tactical.vehicle.rocket-truck` | Rocket artillery vehicle | removed |  | Not in the 2.0 list |
| `tactical.vehicle.attack-helicopter` | Attack helicopter | replaced | `vehicle-attack-helicopter` |  |
| `tactical.vehicle.transport-helicopter` | Transport helicopter | replaced | `vehicle-transport-helicopter` |  |
| `tactical.vehicle.heavy-helicopter` | Heavy lift helicopter | merged | `vehicle-transport-helicopter` | One transport helicopter in 2.0 |
| `tactical.vehicle.fighter` | Fighter aircraft | replaced | `vehicle-fighter` | Tier 1 is a top view, nose up; Tier 2 is a top view, nose right |
| `tactical.vehicle.bomber` | Bomber aircraft | replaced | `vehicle-bomber` |  |
| `tactical.vehicle.cargo-aircraft` | Cargo aircraft | replaced | `vehicle-transport-aircraft` |  |
| `tactical.vehicle.propeller-aircraft` | Propeller aircraft | removed |  | Not in the 2.0 list |
| `tactical.vehicle.gunship` | Fixed-wing gunship | removed |  | Not in the 2.0 list |
| `tactical.vehicle.uav` | Recon UAV | removed |  | Not in the 2.0 list |
| `tactical.vehicle.tiltrotor` | Tiltrotor | removed |  | Not in the 2.0 list |
| `tactical.vehicle.rhib` | Small boat / RHIB | merged | `vehicle-patrol-boat` | One small boat in 2.0 |
| `tactical.vehicle.patrol-boat` | Attack boat | replaced | `vehicle-patrol-boat` |  |
| `tactical.vehicle.landing-craft` | Landing craft | replaced | `vehicle-landing-craft` |  |
| `tactical.vehicle.ship` | Naval ship | replaced | `vehicle-ship` |  |
| `tactical.vehicle.mg-turret` | Machine gun turret | replaced | `vehicle-emplacement` |  |
| `tactical.vehicle.at-turret` | Anti-tank turret | merged | `vehicle-emplacement` | One stationary weapon in 2.0 |
| `tactical.vehicle.aa-turret` | Anti-air turret | merged | `vehicle-emplacement` | One stationary weapon in 2.0 |

## Tactical map (40)

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.map.unit-infantry` | Infantry unit | replaced | `map-infantry` |  |
| `tactical.map.unit-armor` | Armor unit | replaced | `map-armor` |  |
| `tactical.map.unit-recon` | Recon unit | replaced | `map-reconnaissance` |  |
| `tactical.map.unit-artillery` | Artillery unit | changed | `map-fire-support` | Was an artillery unit marker; the 2.0 icon marks fire support (an impact burst), not a unit |
| `tactical.map.unit-medical` | Medical unit | removed |  | No unit marker in 2.0; role-medic is the loadout icon |
| `tactical.map.unit-command` | Command unit | removed |  | No unit marker in 2.0; role-squad-leader is the loadout icon |
| `tactical.map.unit-supply` | Supply unit | changed | `map-supply-point` | Was a unit marker; the 2.0 icon marks a place |
| `tactical.map.unit-engineer` | Engineer unit | removed |  | No unit marker in 2.0; role-engineer is the loadout icon |
| `tactical.map.unit-air-defense` | Air Defense unit | removed |  | Not in the 2.0 list |
| `tactical.map.unit-anti-armor` | Anti Armor unit | removed |  | No unit marker in 2.0; role-anti-armor is the loadout icon |
| `tactical.map.unit-motorized` | Motorized unit | removed |  | Not in the 2.0 list |
| `tactical.map.unit-mechanized` | Mechanized unit | removed |  | Not in the 2.0 list |
| `tactical.map.friendly-frame` | Friendly frame | replaced | `map-friendly-unit` | Now a complete marker with a centre dot, not an empty frame to put other art inside |
| `tactical.map.enemy-frame` | Enemy frame | replaced | `map-enemy-unit` | Now a complete marker with a centre dot, not an empty frame |
| `tactical.map.neutral-frame` | Neutral frame | removed |  | Not in the 2.0 list |
| `tactical.map.unknown-contact` | Unknown contact | replaced | `map-unknown-contact` |  |
| `tactical.map.aircraft` | Aircraft | changed | `map-air-support` | Was an aircraft contact; the 2.0 icon marks air support |
| `tactical.map.helicopter` | Helicopter | removed |  | No contact marker in 2.0; vehicle-attack-helicopter and vehicle-transport-helicopter are the Tier 1 vehicle icons |
| `tactical.map.naval` | Naval unit | changed | `map-naval-support` | Was a naval contact; the 2.0 icon marks naval support (Lucide anchor) |
| `tactical.map.objective` | Objective | replaced | `map-objective-primary` |  |
| `tactical.map.optional-objective` | Optional objective | replaced | `map-objective-optional` |  |
| `tactical.map.capture-point` | Capture point | replaced | `command-capture` | Now filed with the commands; same flag meaning |
| `tactical.map.insertion` | Insertion | replaced | `map-insertion` |  |
| `tactical.map.extraction` | Extraction | replaced | `map-extraction` |  |
| `tactical.map.waypoint` | Waypoint | replaced | `map-waypoint` |  |
| `tactical.map.player-heading` | Player heading | removed |  | Not in the 2.0 list |
| `tactical.map.route-arrow` | Route arrow | removed |  | Not in the 2.0 list; command-move is the nearest order icon |
| `tactical.map.patrol-loop` | Patrol loop | replaced | `command-patrol` |  |
| `tactical.map.rally-point` | Rally point | replaced | `command-rally-point` |  |
| `tactical.map.support-zone` | Support zone | removed |  | Not in the 2.0 list |
| `tactical.map.search-zone` | Search zone | removed |  | Not in the 2.0 list |
| `tactical.map.selection-bracket` | Selection bracket | removed |  | Selection states are drawn by the UI in 2.0, not baked into assets |
| `tactical.map.last-known` | Last known position | removed |  | Not in the 2.0 list |
| `tactical.map.danger-zone` | Danger zone | replaced | `map-danger-zone` | Lucide triangle-alert |
| `tactical.map.downed-ally` | Downed ally | replaced | `map-downed-teammate` |  |
| `tactical.map.supply-cache` | Supply cache | replaced | `map-supply-point` |  |
| `tactical.map.intel` | Intelligence | removed |  | Not in the 2.0 list |
| `tactical.map.road-checkpoint` | Checkpoint | removed |  | Not in the 2.0 list |
| `tactical.map.outpost` | Outpost | removed |  | Not in the 2.0 list |
| `tactical.map.spotter` | Observer | changed | `map-observation-point` | Was a spotter unit; the 2.0 icon marks an observation point |

## Soldier illustrations (20)

All soldier illustrations are removed. Roles are now Tier 1 icons.

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.soldier.assault` | Assault | replaced | `role-assault` | Soldier illustration replaced by a role icon |
| `tactical.soldier.leader` | Squad leader | replaced | `role-squad-leader` | Soldier illustration replaced by a role icon |
| `tactical.soldier.recon` | Recon | replaced | `role-scout` | Lucide binoculars |
| `tactical.soldier.forward-observer` | Forward observer | removed |  | No separate role in 2.0; nearest is role-scout |
| `tactical.soldier.spotter` | Spotter | removed |  | No separate role in 2.0; nearest is role-scout |
| `tactical.soldier.marksman` | Marksman | replaced | `role-marksman` | A ring alternative ships as role-marksman-ring |
| `tactical.soldier.sniper` | Sniper | replaced | `role-sniper` |  |
| `tactical.soldier.support` | Support | replaced | `role-support` |  |
| `tactical.soldier.medic` | Medic | replaced | `role-medic` |  |
| `tactical.soldier.combat-medic` | Combat medic | merged | `role-medic` | One medic role in 2.0 |
| `tactical.soldier.engineer` | Engineer | replaced | `role-engineer` | Lucide wrench |
| `tactical.soldier.demolition` | Demolition | replaced | `role-demolitions` |  |
| `tactical.soldier.anti-armor` | Anti-armor | replaced | `role-anti-armor` |  |
| `tactical.soldier.heavy-weapons` | Heavy weapons | replaced | `role-heavy-weapons` |  |
| `tactical.soldier.special-ops` | Special operations | replaced | `role-special-operations` |  |
| `tactical.soldier.night-ops` | Night operations | removed |  | Not in the 2.0 role list |
| `tactical.soldier.pilot` | Pilot | replaced | `role-pilot` |  |
| `tactical.soldier.crew` | Vehicle crew | removed |  | Not in the 2.0 role list |
| `tactical.soldier.radio` | Radio operator | replaced | `role-communications` |  |
| `tactical.soldier.officer` | Officer | merged | `role-squad-leader` | One leader role in 2.0 |

## Weapons and equipment (35)

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.equipment.assault-rifle` | Assault rifle | replaced | `weapon-assault-rifle` |  |
| `tactical.equipment.carbine` | Carbine | replaced | `weapon-carbine` |  |
| `tactical.equipment.bullpup` | Bullpup rifle | removed |  | Not in the 2.0 weapon list |
| `tactical.equipment.smg` | Submachine gun | replaced | `weapon-submachine-gun` |  |
| `tactical.equipment.shotgun` | Shotgun | replaced | `weapon-shotgun` |  |
| `tactical.equipment.bolt-action` | Bolt-action rifle | merged | `weapon-sniper-rifle` | One long-range rifle in 2.0 |
| `tactical.equipment.sniper-rifle` | Sniper rifle | replaced | `weapon-sniper-rifle` |  |
| `tactical.equipment.marksman-rifle` | Marksman rifle | replaced | `weapon-marksman-rifle` |  |
| `tactical.equipment.light-machine-gun` | Light machine gun | replaced | `weapon-machine-gun` |  |
| `tactical.equipment.heavy-machine-gun` | Heavy machine gun | replaced | `weapon-heavy-machine-gun` |  |
| `tactical.equipment.sidearm` | Sidearm | replaced | `weapon-pistol` |  |
| `tactical.equipment.revolver` | Revolver | merged | `weapon-pistol` | One sidearm in 2.0 |
| `tactical.equipment.launcher` | Rocket launcher | replaced | `weapon-rocket-launcher` |  |
| `tactical.equipment.grenade-launcher` | Grenade launcher | replaced | `weapon-grenade-launcher` |  |
| `tactical.equipment.binoculars` | Binoculars | replaced | `equipment-binoculars` |  |
| `tactical.equipment.ammo-crate` | Ammunition crate | replaced | `equipment-ammo-can` | Now a metal ammunition can, matching role-support |
| `tactical.equipment.medical-kit` | Medical kit | replaced | `equipment-medical-kit` |  |
| `tactical.equipment.tool-kit` | Tool kit | merged | `equipment-repair-tool` | One repair item in 2.0 |
| `tactical.equipment.supply-crate` | Supply crate | removed |  | Not in the 2.0 equipment list; map-supply-point is the map marker |
| `tactical.equipment.frag-grenade` | Fragmentation grenade | replaced | `equipment-grenade` |  |
| `tactical.equipment.smoke-grenade` | Smoke grenade | replaced | `equipment-smoke-grenade` |  |
| `tactical.equipment.radio` | Radio | replaced | `equipment-radio` |  |
| `tactical.equipment.helmet` | Helmet | removed |  | Not in the 2.0 list |
| `tactical.equipment.body-armor` | Body armor | removed |  | Not in the 2.0 list |
| `tactical.equipment.backpack` | Backpack | removed |  | Not in the 2.0 list |
| `tactical.equipment.night-vision` | Night vision goggles | replaced | `equipment-night-vision` |  |
| `tactical.equipment.rangefinder` | Rangefinder | removed |  | Not in the 2.0 list |
| `tactical.equipment.magazines` | Magazines | replaced | `equipment-magazines` |  |
| `tactical.equipment.ammunition` | Ammunition | replaced | `equipment-ammunition` |  |
| `tactical.equipment.bandage` | Bandage | removed |  | Not in the 2.0 list; nearest is equipment-medical-kit |
| `tactical.equipment.med-syringe` | Medical injector | removed |  | Not in the 2.0 list; nearest is equipment-medical-kit |
| `tactical.equipment.repair-wrench` | Repair tool | replaced | `equipment-repair-tool` |  |
| `tactical.equipment.parachute` | Parachute supply | replaced | `equipment-parachute` |  |
| `tactical.equipment.field-tablet` | Field tablet | removed |  | Not in the 2.0 list |
| `tactical.equipment.deploy-beacon` | Deploy beacon | changed | `equipment-deployable` | Was a spawn beacon; the 2.0 asset is deployable cover (sandbags with a marker flag). Do not reuse it for a beacon |

## HUD (30)

Only vehicle reticles and the two lock markers remain. All other HUD art is removed.

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.hud.reticle-cross` | Cross reticle | replaced | `reticle-gun` | Zoomed version: reticle-gun-zoom |
| `tactical.hud.reticle-dot` | Dot reticle | removed |  | Every 2.0 reticle carries its own centre mark |
| `tactical.hud.reticle-circle` | Circle reticle | changed | `reticle-bomb` | Was a general circle reticle; in 2.0 the ring with cross ticks is the bomb reticle |
| `tactical.hud.reticle-bracket` | Bracket reticle | changed | `reticle-missile` | Was a general bracket reticle; in 2.0 corner brackets with a seeker ring are the guided-missile reticle |
| `tactical.hud.optic-overlay` | Optic border | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.rangefinder-frame` | Rangefinder frame | removed |  | Out of scope; 2.0 reticles carry no range data |
| `tactical.hud.target-bracket` | Target bracket | replaced | `reticle-lock-acquiring` |  |
| `tactical.hud.target-lock` | Target lock | replaced | `reticle-lock-locked` |  |
| `tactical.hud.aircraft-horizon` | Aircraft horizon graphic | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.aircraft-heading` | Aircraft heading indicator | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.compass-dial` | Compass dial | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.compass-needle` | Compass needle | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.heading-tape` | Heading tape ticks | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.heading-pointer` | Heading pointer | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.interaction-ring` | Interaction ring | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.cooldown-ring` | Cooldown ring | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.progress-arc` | Progress arc reference | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.radial-divider` | Radial divider | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.radial-four-segment` | Four-segment wheel guide | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.radial-six-segment` | Six-segment wheel guide | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.hit-indicator` | Hit indicator | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.damage-direction` | Damage direction arc | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.binocular-mask` | Binocular aperture outline | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.vehicle-status` | Vehicle status schematic | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.seat-driver` | Driver seat | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.seat-passenger` | Passenger seat | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.stance-standing` | Standing stance | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.stance-crouch` | Crouched stance | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.stance-prone` | Prone stance | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |
| `tactical.hud.audio-wave` | Radio activity waveform | removed |  | HUD art other than vehicle reticles is out of scope in 2.0 |

## Insignia (25)

All fictional insignia are removed. Nothing replaces them as insignia; the note names a role or map icon on the same subject where one exists.

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.insignia.eagle` | Eagle-inspired | removed |  | Fictional insignia are removed in 2.0 |
| `tactical.insignia.raven` | Raven-inspired | removed |  | Fictional insignia are removed in 2.0 |
| `tactical.insignia.special-ops` | Special operations | removed |  | Fictional insignia are removed in 2.0; the role icon role-special-operations covers the same subject |
| `tactical.insignia.leader` | Squad leader | removed |  | Fictional insignia are removed in 2.0; the role icon role-squad-leader covers the same subject |
| `tactical.insignia.infantry` | Infantry | removed |  | Fictional insignia are removed in 2.0; the role icon map-infantry covers the same subject |
| `tactical.insignia.armor` | Armor | removed |  | Fictional insignia are removed in 2.0; the role icon map-armor covers the same subject |
| `tactical.insignia.air-wing` | Air wing | removed |  | Fictional insignia are removed in 2.0; the role icon map-air-support covers the same subject |
| `tactical.insignia.medical` | Medical | removed |  | Fictional insignia are removed in 2.0; the role icon role-medic covers the same subject |
| `tactical.insignia.recon` | Recon | removed |  | Fictional insignia are removed in 2.0; the role icon role-scout covers the same subject |
| `tactical.insignia.observer` | Forward observer | removed |  | Fictional insignia are removed in 2.0; the role icon map-observation-point covers the same subject |
| `tactical.insignia.marksman` | Marksman | removed |  | Fictional insignia are removed in 2.0; the role icon role-marksman covers the same subject |
| `tactical.insignia.support` | Support | removed |  | Fictional insignia are removed in 2.0; the role icon role-support covers the same subject |
| `tactical.insignia.engineer` | Engineer | removed |  | Fictional insignia are removed in 2.0; the role icon role-engineer covers the same subject |
| `tactical.insignia.artillery` | Artillery | removed |  | Fictional insignia are removed in 2.0; the role icon map-fire-support covers the same subject |
| `tactical.insignia.naval` | Naval | removed |  | Fictional insignia are removed in 2.0; the role icon map-naval-support covers the same subject |
| `tactical.insignia.pilot` | Pilot | removed |  | Fictional insignia are removed in 2.0; the role icon role-pilot covers the same subject |
| `tactical.insignia.paratrooper` | Paratrooper | removed |  | Fictional insignia are removed in 2.0 |
| `tactical.insignia.communications` | Communications | removed |  | Fictional insignia are removed in 2.0; the role icon role-communications covers the same subject |
| `tactical.insignia.logistics` | Logistics | removed |  | Fictional insignia are removed in 2.0; the role icon map-supply-point covers the same subject |
| `tactical.insignia.demolition` | Demolition | removed |  | Fictional insignia are removed in 2.0; the role icon role-demolitions covers the same subject |
| `tactical.insignia.night-ops` | Night operations | removed |  | Fictional insignia are removed in 2.0 |
| `tactical.insignia.heavy-weapons` | Heavy weapons | removed |  | Fictional insignia are removed in 2.0; the role icon role-heavy-weapons covers the same subject |
| `tactical.insignia.anti-armor` | Anti-armor | removed |  | Fictional insignia are removed in 2.0; the role icon role-anti-armor covers the same subject |
| `tactical.insignia.command` | Command | removed |  | Fictional insignia are removed in 2.0; the role icon role-squad-leader covers the same subject |
| `tactical.insignia.reserve` | Reserve | removed |  | Fictional insignia are removed in 2.0; the role icon map-reinforcements covers the same subject |

## Menu graphics (20)

| Old ID | Old label | Action | New asset | Note |
|---|---|---|---|---|
| `tactical.menu.instant-action` | Instant Action | replaced | `menu-instant-action` |  |
| `tactical.menu.co-op` | Cooperative operations | replaced | `menu-cooperative-play` |  |
| `tactical.menu.mission-briefing` | Mission briefing | replaced | `menu-mission-briefing` |  |
| `tactical.menu.spec-ops` | Spec Ops | replaced | `menu-special-operations` |  |
| `tactical.menu.fire-support` | Fire support | removed |  | Not in the 2.0 menu list; map-fire-support is the Tier 1 marker |
| `tactical.menu.rotation` | Map rotation | replaced | `menu-map-playlists` |  |
| `tactical.menu.sandbox` | Sandbox tools | replaced | `menu-sandbox` |  |
| `tactical.menu.after-action` | After-action report | replaced | `menu-after-action-report` |  |
| `tactical.menu.content-manager` | Content manager | removed |  | Not in the 2.0 menu list |
| `tactical.menu.vehicle-browser` | Vehicle library | replaced | `menu-vehicle-selection` |  |
| `tactical.menu.equipment-browser` | Equipment library | replaced | `menu-equipment-selection` |  |
| `tactical.menu.army-presets` | Army presets | replaced | `menu-army-configuration` |  |
| `tactical.menu.loadout-presets` | Loadout presets | replaced | `menu-loadout-presets` |  |
| `tactical.menu.training-range` | Training range | replaced | `menu-training` |  |
| `tactical.menu.intelligence` | Intelligence | removed |  | Not in the 2.0 menu list |
| `tactical.menu.extraction` | Extraction | removed |  | Not in the 2.0 menu list; map-extraction is the Tier 1 marker |
| `tactical.menu.supply` | Field logistics | removed |  | Not in the 2.0 menu list; map-supply-point is the Tier 1 marker |
| `tactical.menu.network` | Network status | changed | `menu-host-game`, `menu-join-game` | Was one network graphic; 2.0 separates hosting from joining |
| `tactical.menu.no-results` | No results | replaced | `menu-no-results` |  |
| `tactical.menu.missing-content` | Missing content | replaced | `menu-missing-content` |  |

## New in 2.0 with no 1.x predecessor (23)

| Asset | Label |
|---|---|
| `role-marksman-ring` | Marksman (ring alternative) |
| `command-defend` | Defend |
| `command-move` | Move here |
| `command-board-vehicle` | Board vehicle |
| `command-attack` | Attack |
| `command-follow` | Follow |
| `command-hold-position` | Hold position |
| `command-exit-vehicle` | Exit vehicle |
| `map-spawn-point` | Spawn point |
| `map-reinforcements` | Reinforcements |
| `equipment-explosives` | Explosives |
| `reticle-gun-zoom` | Guns / cannons, zoomed |
| `reticle-rocket` | Unguided rockets |
| `reticle-rocket-zoom` | Unguided rockets, zoomed |
| `reticle-missile-zoom` | Guided missiles, zoomed |
| `reticle-bomb-zoom` | Bombs, zoomed |
| `menu-single-player` | Single Player |
| `menu-map-selection` | Map Selection |
| `menu-campaign` | Campaign |
| `menu-weapon-selection` | Weapon Selection |
| `menu-settings` | Settings |
| `menu-disconnected` | Disconnected |
| `menu-mission-complete` | Mission Complete |

## Names that changed meaning during the proofs of concept

If you imported files from the first proof of concept: `reticle-gun`, `reticle-rocket`, `reticle-missile` and `reticle-bomb` held the Family A drawings there. Since proof of concept 2 they hold the Family B drawings you chose. The three menu names (`menu-instant-action`, `menu-map-playlists`, `menu-cooperative-play`) likewise now hold the option C compositions.
