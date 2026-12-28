# 0.85.20.85: intro video

Status: Built, Automated-test verified (when it plays, what ends it). Run in a separate copy of the game under Proton Experimental on Nick's laptop. Not yet seen in Nick's own install.

- A 29 second drone chase plays at startup while custom content loads. Any button, key or click skips it.
- The splash picture stays up first, while the menu scene loads. That load ends in one frame of 1 to 2 seconds, which would freeze the video.
- Settings > Support > Intro video: Every launch (default), First launch, Off.
- If the file is missing or can't be played, startup is as before.
- **Install one more file:** `intro.webm` (17 MB) goes next to `RavenfieldReloaded.dll`.

## Seen in the test copy
- Played to the end with sound while 65 content files (960 MB) loaded; about 24 new pictures per second.
- Skipped with a key after 5 seconds.
- With a broken `intro.webm`: straight on to the startup screen, reason in the log.

Not tried: a controller button, a launch without mods, Windows, macOS, native Linux, a Steam invite.

## Check
1. Start the game and let it play.
2. Start again and press a controller button during the video.

Log lines: `[Intro] playing 1920x1080, 707 frames, 1 audio track(s)`, `[Intro] skipped at frame 129, 5.4 s`, `[Intro] done at frame 706, 29.4 s`.
