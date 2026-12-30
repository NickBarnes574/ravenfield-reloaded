# Three weapon slots and role switching: rules and test run

Nick, 30 Dec 2026: "a primary weapon, secondary, and a hand gun ... whatever MGS5 does", "basically anyone can switch roles if someone
dies", "a switch for allow role switching", and "just have a menu where you could assign roles to your soldiers ... as they get killed, they
disappear from the menu, and their role becomes free".
Status: Built (0.85.20.340), Automated-test verified. **Untested in game.** Single-player Spec Ops with Squad specialists on. Battles keep their
loadout. The menus are in since 0.85.20.350: Squad wheel, More, Roles during a mission (`RolesScreen.cs`), and the squad screen before it (`SquadScreen.cs`), both on `SquadColumns.cs`.

**Weapon slots.** Primary, secondary on the back (any long gun but no launcher), handgun; grenade and binoculars as before. Launcher, bags, tools
and C4 come with the role. The secondary starts empty. Saved squads and loadouts keep their old gear for battles; nothing is deleted.

**Roles.**
- A role is free when its soldier falls or changes to another one. Any living soldier can have it, you included, wherever they are.
- A change takes 5 seconds, standing still for squadmates, and only on foot. The old role is free from the start of the change.
- Nothing is refilled: weapons come with the rounds that were left, and drones, charges, shells and calls count for the whole mission.
- Every role exists once, and only the ones you brought. The marksman who flies the drones is one role.
- A revived soldier has the role back unless somebody took it.
- A squadmate fights with the machine gun or marksman rifle as main weapon. You get it on your back; your own secondary returns when you give the role up.
- "Allow role switching" (match settings, after Squad specialists), default On. Off: a role is only back with its soldier.

**Binoculars.** Yours. When you fall and go on as a squadmate, the radio operator has them; within 12 m the binoculars button gets them back. No radio
operator left: nobody has them until somebody takes that role. A squad that never had a radio operator keeps them with you.

**For the menu** (SquadRoles, RoleSwitch.cs): `Team()`, `Roles()`, `FreeRoles()`, `RolesOf(actor)`, `Pair(job)`, `CanSwitch`, `WhyNot(actor, job or null)`,
`Assign(actor, job or null)`, `Changing(actor, out job)`. Null = rifleman. Words: `SquadRolesModel.Label`, `Name`, `Icon`, `Offer`.

## Test run
1. Loadout before a mission: three weapon slots. Put a sniper rifle on your back. In a battle: gear slots as before, same gear as before.
2. In the mission: next weapon goes through all three, the gun is in your hands properly.
3. Load an old saved squad: no "changed" mark right after loading.
4. Let the radio operator fall. Call-ins say why they're off. Squad wheel, More, Roles, a soldier, Radio operator, then B: the soldier stands still for 5 s, then call-ins work.
5. Give the medic and the mechanic role to someone: do they throw bags and repair?
6. Give the launcher to someone after two rockets were used: two fewer.
7. Give the machine gun to someone, then switch to that soldier and back.
8. Fall yourself with a radio operator alive: the binoculars button near them, and from far away.
9. Revive a soldier whose role was given away: a plain soldier, no second launcher.
10. "Allow role switching" off: no roles under More, the message says to revive.

## Known limits
- Not in co-op. You can move while your own change runs. No role change while the soldier flies a drone.
- Packing up the mortar without a mortarman nearby still gives it to you on top of your own role.

Code: SquadRolesModel.cs (rules and words, tests/SquadRolesTests.cs), RoleSwitch.cs, SquadRoles.cs, LeaderGlass.cs, CarriedGun.cs, ExtraSlots.cs, SquadPlan.cs.
Logs: "[Roles]" in LogOutput.log.

## The menus (0.85.20.350)

1. Squad screen: the column has eight places, empty ones at the end say "Add a soldier". Add one, change a role, trade two roles, leave a place empty. The soldier in front follows the highlight and shows the role you look at.
2. Y: the saved squads. Take one, change something, take another (it asks first), save yours, rename it, delete it.
3. In the mission: Roles stops everything, B lets it go on at normal speed. Health and distance are right, the dead are gone, their roles are under FREE.
4. Two changes in one visit, then B: both take 5 s side by side. A gray role says who has it.
5. Mouse and keyboard only, a small squad, all eight, and nobody but you. 1280x800, 1920x1080, 1720x720.
