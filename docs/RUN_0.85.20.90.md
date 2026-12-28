# 0.85.20.90: the intro video first, the menu comes up during the soldier's stare

Status: Built, Automated-test verified (the pure rules). Run in a separate copy of the game under Proton; see "What was run".

An alternative to 0.85.20.89 (branch `claude/intro-video`), which has logo screens before the video.

- The video is the first thing on screen. No logo screens, no splash picture, no black screen.
- The menu scene loads behind it. The freeze at the end of that load falls on the soldier staring at the drone, a picture that stands still anyway.
- A paused video has no sound, so the buzz in that moment is a sound of its own (`assets/video/stare.pcm`, in the dll). The menu music goes on.
- On a slower computer the stare lasts longer. After 8 s the menu is brought up as far as it is.
- Skipped before the menu is there: the splash picture until it is.

## Measured in the copy

Menu scene: 9.0 s to load in the background, ready about 1 s before the stare. Freeze: 2.1 s and 0.3 s, in two frames. Wait on the stare: 2.7 s. In a recording of the sound there was no gap or click, and the music kept its time.

## Install

`RavenfieldReloaded.dll` and `intro.webm` go in together, next to `menu-music.ogg` (unchanged since 0.85.20.86). `RavenfieldReloaded.Patcher.dll` goes into `BepInEx/patchers/RavenfieldReloaded/`.

## What was run

The same code apart from the version number: two full plays up to and past the stare (one to the end), a key early, during the stare and later, a broken `intro.webm`. This build itself: a start through the stare.

Untested: skipping with a controller button, few or no mods, co-op, Windows, macOS, native Linux. Check list: REGRESSION_TESTS.md.
