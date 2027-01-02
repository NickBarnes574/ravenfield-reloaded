# Blood

Nick, 2 Jan 2027: "I want to redo the blood instead of using the vanilla blood effects. Blood should be red on both sides."

The game paints soldiers' blood in the color of their team: a soft cloud of paint, balls that fly off and square paint marks up to
2.5 m wide. Reloaded replaces all three, for every weapon, blade and explosion, on every map.

| Part | Look | Numbers (`BloodModel.cs`) |
| --- | --- | --- |
| Spray | Small solid lumps, splinters and needles, mostly the way the bullet flies, a little back | 2 m, gone in half a second; stronger hits give more |
| Drops | Fly in an arc and leave their mark where they land | up to 8 of the game's own up to 16 |
| Stains | A ragged splash and round spots, a splash on a wall right behind | 20 to 38 cm to each side, spots 5 to 12 cm |
| Pool (new) | Grows under a body once it lies still | about half a meter to each side, 9 seconds |

- Color: bright red in the air, dark red on the ground, one paint row (`Ramp.Blood`). Dark enough to stay red on snow.
- From effects in other games: dark red, torn outlines, loose drops around the splash, and a direction. An even outline looks like a
  star, and many round lumps look like red balls.
- The game's setting "Blood" keeps all five choices. "Stains only" hides the drops in the air, "None" shows nothing.
- No spray closer than 75 cm to your own eyes: your own wound would fill the picture.
- Skeletons of the Halloween mode keep white dust. Dogs and vehicles don't bleed, as before.
- Beyond 120 m (a scope counts as closer): one lump and one mark. Beyond 300 m: nothing.
- At most 768 stains, the oldest go first; fewer on the game's low graphics quality. A stain goes when what it lay on is gone.
- Only pictures: no change to damage or to what the AI sees.

Preview without the game: `tools/blood_preview` (Dump.cs, then render.py). In the log: lines with `[Blood]`.
