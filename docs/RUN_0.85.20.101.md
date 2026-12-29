# 0.85.20.101: low-poly explosions, smoke and fire

Status: Automated-test verified (shapes, sizes, limits). 0.85.20.94 and .97 ran by themselves in a separate copy of the game
(Dustbowl, 25-27 ms a frame with many explosions, no errors). 0.85.20.101 itself: Built, untested in game.

Switch: Settings > Graphics > Low-poly explosions and smoke (on by default).

To look at in a match:
1. Grenade and smoke grenade: does the white cloud hide what you expect?
2. RPG and a guided missile: smoke trail in flight, blast where it hits (not seen clearly yet).
3. Shoot a vehicle until it burns: flames before it blows up, then the blast and the burning wreck.
4. Spec Ops: signal smoke, thin and about 100 m tall, easy to see from a helicopter (yellow vehicles, green paratroopers, purple aircraft), a mine, a strike from the call-in wheel.
5. A long fight: does the frame rate stay as it was?

Not replaced: fires built into a map, flares, water splashes, magic and plasma effects of mods.
6. Each explosion type has its own look (docs/EXPLOSION_LOOKS.md); large bombs and strikes make a mushroom cloud.
