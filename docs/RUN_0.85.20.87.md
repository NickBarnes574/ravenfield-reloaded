# 0.85.20.87: the intro video first, music under it, silent maps, changing pictures

Status: Built, Automated-test verified (the pure rules). This exact build has not been run in a game; see "What was run".

Everything since 0.85.20.85 in one build. The music, the silent map and the changing pictures are described in [RUN_0.85.20.86.md](RUN_0.85.20.86.md). New on top of that:

- The intro video is the first thing on screen, instead of the splash picture.
- A new film (38 s): two soldiers joke over a cigarette before the drone comes.
- The film is black at 8.0 s and waits there while the menu loads. The music goes on.
- Skipped in the first seconds, a splash picture stays up until the menu is there.

## Install

Three files go into `BepInEx/plugins/RavenfieldReloaded/`, all together: `RavenfieldReloaded.dll`, `intro.webm`, `menu-music.ogg`. The dll with the old film gives about 11 s of black. `RavenfieldReloaded.Patcher.dll` is the same as in 0.85.20.86.

A track in `BepInEx/Reloaded/MenuMusic` replaces the built-in "Tactical Jazz".

## What was run

In a separate copy of the game under Proton, with the same code apart from the version number:

- 3c21d4e plus the start-up change, with a stand-in film: Island and Wooded Hills (Spec Ops). Music from the video to 7 s after deploying, map silent until then, no exceptions in the log.
- 594a7b3 with the new film: first on screen, played to the end, music carrying on through the black moment.

Untested: skipping with a controller button, few or no mods, deploying by hand, restart, respawning, other modes, co-op, Windows, macOS, native Linux. Check list: REGRESSION_TESTS.md.
