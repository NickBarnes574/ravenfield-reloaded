# Spotting indicators: rules and test run

Nick, 30 Dec 2026: a visual indicator for cameras "like there is when an enemy spots you", the vanilla ones redone, and a camera must look
different from an enemy. Design approved 31 Dec 01:43 UTC ("Yes that looks great").
Status: Built (0.85.20.370), Automated-test verified. **Untested in game.** `built.png`: the real drawing code over Nick's screenshot, outside the game.

| | Round the crosshair | Above the watcher |
|---|---|---|
| Soldier | curved arrow with a point | triangle that fills |
| Vehicle crew | the same arrow | type icon with a bar |
| Camera, sentry gun | five segments and an icon | icon with a bar |

Amber while they are noticing you, red for 1.4 s once they have seen you (a camera stays red while it keeps you in view).
The arrow is only about you. The mark above a camera also shows when it is noticing a squadmate.
At most five arrows; two of the same shape within 14 degrees are one. A tagged enemy's own tag waits while this mark is above him.
Not drawn over menus, the PDA or the mortar view. If our code fails, the game's own indicators come back (`[Spotting]` in the log).
How fast enemies notice you is unchanged.

Own maps: `SpotIndicators.Watch(source, kind, at, sure, seesPlayer)`, found by reflection (Mountain Base 0.14.0).

## What to look at
1. Spec Ops, let a calm guard see you: arrow toward him, filling; no vanilla arrow or white blip. Step out of view: it shrinks and goes.
2. Let him finish: red, then gone.
3. Mountain Base: walk into a camera's view, front and back. Is it clear at a glance that it is a camera? Break it: the indicator goes.
4. A sentry gun, a jeep with a calm crew, two guards side by side.
5. Through a 4x scope, in third person in a vehicle, and at 1280 x 720.
