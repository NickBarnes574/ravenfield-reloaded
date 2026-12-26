# Silencers: test run for 0.85.20.62

Single player, every mode. Status: Implemented, Built, Automated-test verified (rules, fit and shape). **Untested in game.**

**What the game had:** four silenced guns (PATRIOT TAC, S-IND7 suppressed, Quicksilver, M10) and no way to silence another one.

**One switch for you and your whole squad.** Controller: hold LB, "Silencers" on the squad wheel. Keyboard: U. The game remembers
it between matches; recruits, respawned soldiers and new guns follow it.

- Fits rifles, submachine guns, machine guns, sniper rifles and pistols, from the game and from the Workshop. Not on shotguns,
  revolvers, launchers and mounted guns.
- Enemies don't hear the shot and there is no muzzle flash. As with the game's own silenced guns, a bullet that passes within
  5 m still warns them, and they still see you.
- The price: full damage up to 40 m, a fifth less from 80 m on.
- The marksman follows the switch like everybody else.
- The order "Silenced only" turns silencers on. Turning them off ends that order.

`fit.png` shows the silencer (red here, dark metal in the game) on the real models of Workshop and stock guns, placed by the
mod's own code. Many Workshop guns have their muzzle point up to 0.9 m in front of the barrel; the silencer sits on the barrel.
The bodies of most stock guns could not be drawn outside the game; there the position comes from the model's outer box.

## What to look at

1. AK, AR-15, the sniper rifle and two of your Workshop guns: does the silencer sit on the barrel, in your hands and in third person?
2. Does it sound like a silenced gun? Workshop guns may have extra sounds of their own.
3. Shoot one of a pair of guards who stand well apart. The other should not come to you.
4. Turn the switch on and off with a squad: does everybody change, and does the gun in your hands follow after a moment?
5. Switch soldiers, take over after a death, and start the next mission: is the switch still as you left it?

Logs: `[Silencer]` in BepInEx/LogOutput.log.
