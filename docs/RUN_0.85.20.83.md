# 0.85.20.83: fades between screens

Status: Built, Automated-test verified (fade timing). Untested in game.

Every full-screen change now fades: the old screen goes to dark (0.25 s), the game changes scene, the new screen fades in (0.4 s) once the long loading frames are over. Before, those frames used the fade up, so it looked like a cut.

Also in this build: enemies no longer throw an error when the soldier they were noticing goes down.

## Check
1. Start the game and watch splash, custom content screen, Home.
2. Start a Spec Ops match: menu, loading screen, deploy screen, insertion.
3. Finish or end the mission and go back to the main menu.

Log lines: `[Blackout] up: start match`, `first deploy`, `leave match`, `leave report`, `return to menu`. Settings > Interface > Menu animations turns the fades off.
