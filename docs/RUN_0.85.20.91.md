# 0.85.20.91: a start screen after the intro video

On top of 0.85.20.90 (docs/RUN_0.85.20.90.md: no logo screens, the menu comes up during the stare). Same video file.

- The title appears, the scene fades to black behind it, and about 2.5 s later "Press [Start] to start" comes in below the title. On keyboard and mouse it shows the Space key. It changes with the device in use, and any key, click or button counts.
- It waits as long as it takes. The menu music plays, and custom content goes on loading behind it.
- After the press: the startup screen if content is still loading, otherwise Home.
- Skipping the video skips the start screen too.

Status: Built, Automated-test verified (the pure rules). Run in a separate copy of the game under Proton: a press after 7 s (startup screen, content still loading), a press after 81 s (content done, straight to Home), a skip early in the video. The controller look was checked with a test plugin, without a controller.

Untested: a real controller, few or no mods, co-op, Windows, macOS, native Linux.
