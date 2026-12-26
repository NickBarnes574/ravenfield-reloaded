# Silencers: test run for 0.85.20.60

Single player, every mode. Status: Implemented, Built, Automated-test verified (rules, fit and shape). **Untested in game.**

**What the game had:** four silenced guns (PATRIOT TAC, S-IND7 suppressed, Quicksilver, M10) and no way to silence another one.

**Controller:** hold Y, the last item of the weapon wheel is the silencer. **Keyboard:** U.

- Fits rifles, submachine guns, machine guns, sniper rifles and pistols, from the game and from the Workshop. Not on shotguns,
  revolvers, launchers and mounted guns.
- Enemies don't hear the shot and there is no muzzle flash. As with the game's own silenced guns, a bullet that passes within
  5 m still warns them, and they still see you.
- The price: full damage up to 40 m, a fifth less from 80 m on.
- The game remembers which guns you keep a silencer on, for every respawn and mission.
- Squad: if your main weapon is silenced when a Spec Ops mission starts, your squadmates come with silencers too. The marksman
  always has one. The order "Silenced only" puts one on everybody whose gun takes it.

`fit.png` shows the silencer (red here, dark metal in the game) on the real models of Workshop and stock guns, placed by the
mod's own code. Many Workshop guns have their muzzle point up to 0.9 m in front of the barrel; the silencer sits on the barrel.
The bodies of most stock guns could not be drawn outside the game; there the position comes from the model's outer box.

## What to look at

1. AK, AR-15, the sniper rifle and two of your Workshop guns: does the silencer sit on the barrel, in your hands and in third person?
2. Does it sound like a silenced gun? Workshop guns may have extra sounds of their own.
3. Shoot one of a pair of guards who stand well apart. The other should not come to you.
4. Start a Spec Ops mission with a silenced rifle: do all squadmates have silencers?
5. Switch soldiers and take over after a death: does the gun keep its silencer?

Logs: `[Silencer]` in BepInEx/LogOutput.log.
