# Role gear: test run for 0.85.20.53

Soldiers with a special job wear matching gear on top of whatever skin their team uses. Looks only: nobody sees, shoots
or survives differently. Status: Implemented, Built, Automated-test verified. **Untested in game.**

| Who | Where | Look |
|---|---|---|
| Drone operator | Enhanced Spec Ops, enemy | Light video goggles with two antennas on the brow, quadcopter strapped to a backpack, controller on the chest |
| Observer (flares, mortar spotter) | Enhanced Spec Ops, garrisons | Tripod and tan spotting scope across the back, binoculars on the chest, headset |
| Marksman | Enhanced Spec Ops, garrisons | Camouflage strips on helmet, shoulders and back |
| Officer, Comm. Officer target | Spec Ops | The game's own radio backpack with the tall antenna, moved back if the skin is thick |
| Armored vehicle crew | Every mode, both teams | Black padded helmet with ear cups, goggles, intercom box. Driver and gunners; they keep it when they bail out |
| Aircrew | Every mode, both teams | Light helmet with dark visor, life vest with orange tabs. Pilots and gunners, not passengers |

Your own squad wears specialist gear since 0.85.20.54 (docs/squad-roles); you never wear any. Switch: Settings, Gameplay, GENERAL, **Soldier role gear** (default On).

## What to look at

1. Enhanced Spec Ops, Heavy: with binoculars or a scope, look over garrisons and patrols. Can you tell the roles apart at a distance?
2. Helicopter insertion or extraction: look at the pilot.
3. Battle with tanks: look at a crew that bails out or a body next to a wreck.
4. One match with a custom team skin: does anything float or sink into the body?
5. Kill one of them: the gear should fall with the body.

The BepInEx log has `[Gear]` lines: the first soldier of each role, whether his skin could be measured, and totals per match.

## Known limits

- A Workshop skin whose mesh is locked against reading gets the default soldier's fit. The log says so.
- Under night vision the gear stays dark while the uniform glows.
- Gear is rigid: straps and strips don't sway, and the ghillie cape follows the chest, not the arms.

## 0.85.20.56: fit and size (Nick, 26 Dec: too large, doesn't fit right, packs too low)
Cause: older Workshop skins (Vanilla+ among them) were made without the hips bone. The game adds one with an empty bind
pose, so the gear took the ground between the feet for the hips and came out 1.85 times too large and too low. The offline
preview only used the game's own skins, which have the bone. The hips are now worked out from the spine and head.
Packs are also 20% smaller, hang 10 cm higher, and lie flatter without extra straps on a skin that has its own backpack;
goggles and headsets are smaller. `gear-fit-before-after.png` shows it on the Vanilla+ Eagle soldier.
Look at: a squad specialist from behind and from the side, standing and crouched; the drone operator's goggles; an enemy
officer's radio pack. Status: Built, Automated-test verified, Untested in game.

## 0.85.20.58: big packs again, raised (Nick, 26 Dec: he liked the size and style, they are easy to tell apart)
Packs and headgear have the size they had in 0.85.20.55 on the Vanilla+ skins, now on every skin. Packs hang with their top
at the shoulders instead of behind the hips; goggles and headsets rest on the helmet. This replaces the smaller sizes of
0.85.20.56. Includes the specialist fixes of 0.85.20.57. Status: Built, Automated-test verified, Untested in game.

## 0.85.20.61 feedback: slightly smaller (Nick, 26 Dec: backpacks and headgear a little too large)
Packs, goggles and headsets are about 14% smaller (1.85 to 1.6 times the drawn size). The packs' top edge stays at the
shoulders. Status: Automated-test verified, Untested in game; ships in the next combined build.
