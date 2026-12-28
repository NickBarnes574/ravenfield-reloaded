# 0.85.20.86: music from the intro to the drop, no map sound before it

Status: Built, Automated-test verified (when the music plays, when the map is heard). See below for what was run in the test copy.

- The menu music starts with the intro video (at 60% under it) and goes on without a break through the loading screens, the menus and the deploy screen. After you deploy it plays 7 more seconds and fades out over 3. A restart or the next map brings it back with the loading screen.
- New standard track: "Tactical Jazz". Tracks in BepInEx/Reloaded/MenuMusic still replace it.
- No map sound during loading or on the deploy screen. It fades in over a second when you deploy (Spec Ops: when the insertion shows). Dying and choosing a spawn again doesn't silence the map.
- The custom content loading screen changes its picture every five seconds.
- **Install one more file:** `menu-music.ogg` (4 MB) goes next to `RavenfieldReloaded.dll`, like `intro.webm`.

## Why the map cut in and out
A map's sounds start with its scene. The game mutes its mixer one step after that and opens it again a frame later, with a fade, while the loading or deploy screen is still up. So: on, off, on again.

Log lines: `[Music] Loading -> Deploy, Tactical Jazz at 84.2 s, volume 0.80` and, two seconds later, the measured levels: `music level`, `everything`, `map silent`.
