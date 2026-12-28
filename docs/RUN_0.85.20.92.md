# 0.85.20.92: the intro video starts from black, a surprised background, a quieter film

On top of 0.85.20.91 (docs/RUN_0.85.20.91.md).

- The film comes up from black over 2 s, picture and sound. 1.5 s of new footage at the start, so nothing is cut (now 1054 pictures, 43.9 s; the stare is at 12.7 s).
- The zoom on the soldier's face ends on a cartoon "surprised" background: speed lines that burst out from behind the head. It stands still through the freeze while the menu comes up.
- The film's own sound plays at 60% (`IntroVideo.Level`). The menu music is unchanged.
- Known, left as it is: the picture stops for about 0.25 s some 3 s after the stare, when the largest Workshop file finishes loading. Holding all files back until the start screen avoids it, but loading then takes 22 s longer.

`RavenfieldReloaded.dll` and `intro.webm` must go in together: the stare is at another time than in 0.85.20.91.

Status: Built, Automated-test verified (the pure rules). Run in a separate copy of the game under Proton: a full play to the start screen (menu up after 2.7 s, no gap in the recorded sound) and a skip during the stare.

Untested: a slower computer, few or no mods, co-op, Windows, macOS, native Linux.
