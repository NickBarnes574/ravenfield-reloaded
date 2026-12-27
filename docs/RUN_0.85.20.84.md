# 0.85.20.84: menu music folder

Status: Built, Automated-test verified (folder command, reload rule). Untested in game.

- Settings > Audio > Menu music has a new row, **Menu music folder**. It shows how many tracks are in the folder; A or a click opens it in the desktop's file manager (Explorer, Finder, or the Linux file manager, also when the game runs under Proton).
- The main menu reads the folder again when its files change, so new music plays without a restart. A file that is still being copied is left alone until it stops changing.
- A track that can't be played says so on screen.
- With several tracks, the first one no longer plays twice at the start.
- The Log file row in Support opens its folder the same way.

## Check
1. Main menu: your track plays.
2. Settings > Audio > Menu music folder: A opens the folder.
3. Add or take out a file: within a few seconds the music changes.

Log lines: `Menu music: 1 custom track(s) loaded`, `[Folder] Wine: /home/...`.
