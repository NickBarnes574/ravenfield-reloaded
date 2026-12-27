# SO-10 smarter soldiers: test run

Status: Built, automated tests pass. **Untested in game.** Single player Spec Ops, Mission = Enhanced.
One switch: More Match Settings, Enhanced Spec Ops: Advanced, "Smarter soldiers" (on by default).
Aim, eyesight, health and numbers are unchanged. Soldiers act only on what they or their squad see, hear or are shot at from.

## What to try

1. **A comrade goes down.** Shoot one of two guards while the other looks at him: after about a second the other raises the alarm,
   and they look around the body and a little toward where the shot seemed to come from. Kill the witness within that second, or
   shoot a man nobody can see: nothing happens.
2. **Gunner.** Run behind a manned gun with your squad: he looks round, raises the alarm within about a second, and gets off the gun
   if it can't turn that far. Crouched and more than 3 m away, he hears nothing.
3. **Cover.** Fight a patrol in the open. Under fire they should run for cover, wait 8 to 25 seconds, then come on again with
   half of them covering. With half the squad gone and more of you in sight, they fall back.
4. **Search.** Break contact for 20 seconds. In open ground they sweep in a line about 12 m apart; between buildings
   they split up. They start in the direction you were moving when last seen.
5. **Patrols** walk staggered or in a wedge with about 7 m between men, and nearly in single file between buildings.
6. Friendly paratroopers you called in use the same cover and retreat rules. Your own squad doesn't: it follows your orders.

## Look out for

Soldiers standing still for no reason, running back and forth, or getting stuck at walls. If it spoils a mission, turn the switch off.

## Logs

BepInEx/so01/enhanced-*.txt: "saw a man go down", "a gunner heard", "takes cover", "falls back", "searches in a line",
"spreads out", and the totals after "tactics:" in the last line.

## Root cause of the oblivious gunner

The game gives a soldier a target only if the weapon in his hands can aim at it. A gunner whose gun can't turn round therefore
noticed people behind him but never got a target, so he never raised the alarm. Squadmates close to you are also invisible to
unaware soldiers.
