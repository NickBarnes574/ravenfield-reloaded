# Better soldier movement

Setting `Interface.SoldierMotion` ("Better soldier movement"), on by default. Works on every soldier of
the game's skeleton, whatever he wears. Only pictures change: aim, bullets, speed and the AI stay the game's.

## Why
The game plays motion-captured legs with one still picture of chest, arms and gun on top. Measured with `tools/motion_lab` (MotionLab):
the gun points 9 degrees left of the target, the left hand hangs in the air beside it, the feet step shorter than the soldier travels
(they slide 0.6 to 2.2 m/s), the back never moves.

## How
- `SoldierMotionModel.cs` (pure, `tests/SoldierMotionTests.cs`): takes the pose the animator made, in the soldier's own frame, and changes
  it: hips higher, strides as long as the way he goes, a foot on the ground stays
  where it was put down (`Plant`, up to 24 cm from the clip, 36 in a sprint; the hips give way when a leg gets too short), a back that leans and turns with the steps, breathing, stock at the shoulder with the
  barrel on the aim (20 degrees low when nobody is there, never following a slope down), recoil, the gun's own weight, head to the gun, left hand on the handguard.
  Pistols are held ahead with both hands.
- `SoldierMoves.cs`: runs it in LateUpdate for soldiers in the picture that look nearer than 120 m (a scope counts), and plays the game's
  clips a little faster (`Pace`). Measures once per weapon how it lies in the hand (`GunHold`), so Workshop guns and our own work too.
- Left alone: launchers, blades, grenades, bags and a gun in each hand (arms only), reloading (arms only), seats, ladders, water, prone,
  parachutes, falling, getting up, the PDA hand, and any other skeleton.
- After an error it stops for good and the game's own movement goes on (one line in the log).

## Dazed (2 Jan 2027)
A soldier blinded by our M84 (`MotionInput.Dazed`, from Flashbang.cs) bends over, sways, lowers his head and his gun and holds his left forearm
over his eyes; he straightens up again when it is over. Untested in game.

## Checking
`tools/motion_lab/build.sh <game dir> [out dir]`, for a separate copy of the game: `MotionLab` writes down the game's own poses,
`MovesLab` plays a battle with it off and on, takes pictures and measures aim, hands, feet, shaking and cost.
