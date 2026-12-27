# 0.85.20.74: depth, motion and the new title font

It builds and its automated tests pass. **Not tried in the game yet.** Contains everything from 0.85.20.73.

## What changed

- **Depth:** panels, cards and buttons are lit from above and have soft shadows. Menus show a dark, blurred picture of your map behind them. Windows blur what they cover.
- **Title font:** titles, tabs, buttons and big numbers use Barlow Condensed. Everything else stays Roboto.
- **Menu motion:** the orange outline slides, the highlighted item rises, buttons press down, pages slide in from the side of their tab.
- **In a match:** lost health drains in red, the ammo count ticks, a completed objective lights up once.
- **Off switch:** Settings, Menu animations. It turns off all motion, in the menus and in a match.

## What to try

1. Main menu: move around PLAY, open Instant Action, switch tabs with LB/RB, open the map browser and scroll fast.
2. Open a window, for example B with unsaved settings. The menu behind it should be blurred.
3. Start a match: look at the deploy screen, take some hits, fire a magazine, open the pause menu.
4. Note anything cut off, overlapping, blurry or too much. F6 takes a screenshot that Claude can read.

If something looks broken: Menu animations off removes the motion; the last build is in backups/before-0.85.20.74/.
