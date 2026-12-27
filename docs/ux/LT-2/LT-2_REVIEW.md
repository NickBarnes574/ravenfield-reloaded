# Lucide Tactical 2.0 in Reloaded: review (0.85.20.12)

Nick's request (15 Dec 2026): use the Lucide Tactical 2.0 library to replace the old icons, use new icons where they
fit, use the reticles for third-person vehicles and turrets, and add an option to turn the third-person non-zoomed
vehicle reticle off.

**Status:** Implemented, Built, Automated-test verified (pure rules: tests/TacticalArtTests.cs 53 checks, KitTests asset
checks; full suite ALL PASSED). **Untested in game.** Screenshots in this pack are offline renders of the shipped PNGs,
not game captures (the in-game run is listed in section 5).

Build: 0.85.20.12 = the installed combined test build 0.85.20.11 (V01c + UX-05c + camera aim + FS-01a + SO-01b with
the exfil fix; rebuilt from the pushed branches and checked identical apart from the version) + this work.
Branch `claude/project-thread-h4aqvp` (base ebfde36, icon commit f8badca), dll sha1 4c2a726d, built with
SO01_PROBE=1 FS01_PROBE=1 like 0.85.20.11. Copy: builds/0.85.20.12-combined-icons/.

The zip had no "Left out" file; nothing was missing from it.

## 1. What changed where

| Place | Before | Now (library name) |
|---|---|---|
| Loadout preset icons (presets screen, icon picker, save form, deploy presets card) | 13 Dec drafts | role-* icons, recon = map-reconnaissance, infantry = map-infantry, crewman = vehicle-main-battle-tank, custom = Lucide star (board 01) |
| Vehicle category icons (deploy AVAILABLE VEHICLES tiles, vehicle browser) | 13 Dec drafts | vehicle-jeep, -apc, -main-battle-tank, -fighter, -transport-helicopter, -attack-helicopter, -patrol-boat; other = map-unknown-contact (board 01) |
| Vehicle browser picture when a vehicle has no rendered art | small category icon | Tier 2 silhouette (vehicle-*-large) |
| Squad wheel orders (hold LB) | Lucide flag/car/pin/users/user-plus/hand/crosshair | command-move / -capture / -defend / -board-vehicle / -exit-vehicle / -follow / map-reinforcements / command-hold-position / command-attack (board 02) |
| Tactical map order wheel | text only | command-move / -capture / -defend / -board-vehicle |
| Aircraft / binocular markers (X) | one outline diamond in every colour | map-waypoint (your spot), map-enemy-unit (enemies, Danger), map-friendly-unit (friendly vehicles, team colour), each on its dark backing |
| Spec Ops objective marker (world marker, HUD panel, pause OBJECTIVES, tactical map) | placeholder diamond ("until the final art exists") | map-objective-primary: tracked Accent, pending off-white; world markers on the library backing, 30 px tracked / 26 px others (was 26 / 22, the icon has a 2-unit margin) |
| Third-person vehicle weapon reticle (Gun reticle = Modern) | one drawn ring | reticle-gun / -rocket / -missile / -bomb by what the seat weapon fires, the -zoom drawing while LT zooms, 1:1 at 1080p, over its backing (black 55 %) |
| Lock-on weapons | nothing of ours | reticle-lock-acquiring on the target while locking, reticle-lock-locked (Danger) once locked |

Weapon kind (TacticalArt.Classify): a lock-on tracker or a seeking/wire-guided projectile = missile; any other Rocket =
rocket; a bomb sight on the vehicle, or a slow falling round that keeps the aircraft's speed = bomb; everything else =
gun. Each weapon's result is logged once: `[Reticle] <weapon> -> <kind> (...)`.

## 2. New settings (Settings > HUD > RETICLES)

- **Vehicle reticle when not zoomed** (`[Reticles] ThirdPersonUnzoomed`, default On). Off: in third person the
  weapon reticle (and the vehicle status beside it) shows only while LT zooms. Aircraft nose marker follows it too.
  It does not hide the aim reticle (the War Thunder camera aim point, "Aircraft aim reticle"); that has its own None.
- **Lock-on markers** (`[Reticles] LockMarkers`, default On).

The older reticle styles (Ring, RingDot, Cross, Dot) are still selectable under Gun reticle; Modern is now the library.

## 3. Kept on purpose

- **Corner / big map vehicle icons** keep the top-down silhouettes: they rotate with the vehicle's heading, and the
  library's Tier 1 vehicles are side views (only the aircraft are top views), so they can't show heading. Say if you
  want the side views anyway (they'd stop rotating).
- General interface icons stay Lucide 1.90.0 (search, filter, save, lock...), controller glyphs stay in Glyphs.
- Seat wheel role icons (steering wheel, crosshair, plane, user) stay Lucide: the library has no seat roles.
- Tier 3 menu graphics, Tier 2 weapons and equipment are imported (assets/tactical/SVG) but not placed yet: every
  current spot for them is a Kit 2.0 component (empty states, picker art) or uses the game's own weapon pictures.
  Candidates if you want them: Tier 3 on empty states (no-results, missing-content, disconnected) and the co-op
  host/join cards; Tier 2 weapons as the fallback when a Workshop weapon has no picture.
- Library entries with no use in the game today: role-sniper, role-communications, role-marksman-ring, the other 11
  vehicle icons (truck, armed jeep, IFV, light tank, bomber, transport aircraft, landing craft, ship, quad, emplacement),
  and most map-* support/zone markers.

## 4. Deviations and notes

- Objective tracked vs pending is now colour plus the panel's CURRENT label (the diamond was also solid vs hollow).
- Library backings: the library ships backings only for reticles. Tier 1 backings are generated (icon alpha grown
  7 px of 128) by tools/gen_tactical.py.
- The library's LICENSE-Lucide.txt asks for the real Lucide licence: the shipped LUCIDE-LICENSE.txt is the pinned
  upstream file already.
- Reticle size: library rule is 1:1, no scaling; Reticle size still scales it (default 1 = 1:1 at 1080p, rounded to
  whole even pixels).

## 5. In-game check (one run)

1. Close the game after the Spec Ops runs, then I install 0.85.20.12.
2. Main menu: Shift+F6 capture tour (presets, icon picker, deploy, vehicle browser are on it).
3. In a Battle match, get in a tank (third person), press Shift+F6: the gameplay tour adds the art card, the live
   reticle zoomed, and the unzoomed-off state, plus the squad and tactical order wheels. Repeat seated in an attack
   helicopter (rockets/missiles) if you have time.
4. Optional live: LT zoom in a tank and a helicopter; try a lock-on launcher seat; Settings > HUD > RETICLES toggle.

I read the shots and the log myself afterwards.
