# Parachute insertion: one after another, player included (after Nick's 0.85.20.61 run)

Status: Implemented, Built, pure rules automated-test verified. **Untested in game.** For the combined build 0.85.20.62.

## What went wrong in 0.85.20.61
- You stayed on the ground: your character controller keeps its own position, and moving you while it is on is undone at the next physics
  step. The mission then waited its full 23 s because your canopy was opened again and again on the ground. The same fault left you
  425 m away on the road after the skipped drive-in in your other mission.
- The squad started in a tight ring with open canopies, and the game's AI steers a parachute to its leader, so all came down at one spot.

## Now
- The plane film fades to black 1.4 s before the zone. The squad is then in the plane, and you go out first, over the landing zone.
- The other six leave the plane ahead of you, 0.12 s and 12 m apart, thrown out as in Skirmish. The canopies open after 1 to 2 s
  as the game does it. Yours opens after 1.2 s, or sooner with A / Space.
- Everyone holds his place in a line ahead of you, 7 m apart, and lands there. If you steer, the line comes with you.
- The course is the one with ground to land on for the whole line, then with the fewest hills. Bad landings are still put at your side.
- "Jump now" brings the plane forward instead of starting without it.

## Look at
1. Insertion method Parachute: do you tumble out under the plane, and do you see the others leave it one by one ahead of you?
2. Does the line land in front of you, and does the squad gather on you afterward?
3. The same with "Jump now" (A / Space).
4. Insertion method Vehicle with "Skip drive": do you stand with your squad at the arrival point?

Log lines "insertion:" in so01/enhanced-*.txt: "jump: 7 one after another ... you are N m up" (about 98 or more), "you landed after",
"the line on the ground, metres from you".
