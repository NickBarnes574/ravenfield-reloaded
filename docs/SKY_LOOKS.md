# Time of day, sky and light on our own maps (Nick, 1 Jan 2027)

Nick: choose the time of day; mornings and evenings with long shadows; night with a full moon; clouds. Only our own maps.
Numbers and shapes: `SkyModel.cs` (no Unity, tests/SkyTests.cs). In the game: `SkyLight.cs`. Preview without the game: `tools/sky_preview`.

| Time | Light | Sky |
|---|---|---|
| Morning | sun in the east, 20 degrees up, warm; cool shade | pale blue, a little more haze, cream clouds |
| Day | high sun from the southwest | deep blue, white clouds |
| Evening | sun in the west, 16 degrees up, orange | violet, orange round the sun, glowing clouds and streaks |
| Night | full moon, 36 degrees up in the southeast, blue | stars, moonlit clouds; lamps stay warm |

- Match screen, "Time of day": four choices on our maps, Day and Night on all others. Saved as `night=` plus `hour=morning|evening`; old files still load. For the game itself morning and evening are day (AI sight, lamps).
- Clouds are faceted lumps with a flat underside, like the trees and rocks. They drift 0.015 degrees a second and never cover mountains.
- Sun and moon are rough balls of flat faces with a glow of flat angular pieces; the moon has angular craters. Nick, 1 Jan, on the first smooth ones: "almost like they are from a different game". Keep smooth discs and burnt-out white away from them.
- Fog has the sky's color in the direction you look, so far mountains melt into it.
- Shadows reach 120 m (day) to 220 m (evening) instead of 80 m. Settings > Graphics, "Long shadows on our own maps" (`Interface.LongShadows`) turns that off.
- Any error switches the feature off for the session; log lines start with `[Sky]`.

## Enemies stay visible (preview, red Raven, 40 to 105 m, open meadow)
Color difference (CIEDE2000) between a soldier and what is right behind: day before 35 to 50, day now 36 to 53, morning 24 to 35, evening 22 to 32, night before 2 to 3, night now 13 to 17. Calculated pictures, not the game.

## Preview
`SkyDump.cs` writes the sky with the game's own code; `shots.py` draws Mountain Base with it (map.bin unpacked to /tmp/w/map.raw, sky in /tmp/sky/out; needs embreex, numpy, scipy, Pillow). `film.py` draws the film, `see.py` measures how soldiers stand out (needs spr.py and an older soldiers.bin, commit 8b5f8fb). The brightness was matched to one of Nick's screenshots by day; at night it is an estimate.
