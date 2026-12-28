# 0.85.20.89: logo screens, then the intro video without a pause

Status: Built, Automated-test verified (the pure rules). Run in a separate copy of the game under Proton; see "What was run".

- Four logo screens (no personal names) come first (about 13 s with the menu load). The menu comes up under the last one, so the video plays from start to end without a stop.
- A press jumps to the last screen, which stays until the menu is there. A press during the video skips it.
- New film (43 s): no talking or laughing in the opening. A new close-up (long drag, smoke, the buzz, a zoom as he sees the drone), then a straight cut to the drone with the buzz carrying on. No black in between.
- The logo screens belong to the video: with Intro video off, or without `intro.webm`, the splash picture shows as before.

## Install

`RavenfieldReloaded.dll` and `intro.webm` go in together, next to `menu-music.ogg` (unchanged since 0.85.20.86). `RavenfieldReloaded.Patcher.dll` goes into `BepInEx/patchers/RavenfieldReloaded/`.

## What was run

23140ee, the same code apart from the version number: a full play, a key on the logo screens, a key during the video, a broken `intro.webm`. This build itself: a full play, 1023 pictures without a pause.

Untested: skipping with a controller button, few or no mods, co-op, Windows, macOS, native Linux. Check list: REGRESSION_TESTS.md.
