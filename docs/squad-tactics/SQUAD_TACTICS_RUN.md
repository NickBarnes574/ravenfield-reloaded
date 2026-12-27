# Squad tactics: test run for 0.85.20.60

Spec Ops, single player, Native and Enhanced. Status: Implemented, Built, Automated-test verified (rules only). **Untested in game.**

**Controller (0.85.20.62):** hold LB for the command wheel: icons with one word, and sub-wheels behind the ones with a small arrow
(Tactics, Soldiers, Support, Drones, More). Aim where you mean before you open it; it also works with the binoculars up.
Point at Tactics a moment, or press A, or let go of LB on it. Then point again and let go (or press A). B goes back.
**Keyboard:** hold J for the same wheel or K for single soldiers, point with the mouse, release. Both keys are in the config file.
Picture: [command-wheel.png](command-wheel.png) (drawn offline with the same sizes, not a screenshot).

Look at: can you read it at a glance, does a sub-wheel open by accident while you sweep past it (0.35 s), and does the quick way
work: flick at Drones, let go, flick at a drone, press A?

| Order | What happens |
|---|---|
| Ambush (on my shot) | Everybody picks an enemy of his own and waits. They fire when you do, or when somebody shoots at you first. |
| Quiet (silenced only) | Only silenced weapons and knives. Everybody whose gun can take a silencer puts one on; whoever still has none holds fire. |
| Overwatch | The marksman, or else the best shot, finds a spot with a view of where you aim, covers it, and marks the enemies he sees. |
| Suppress | The machine gunner fires at the spot in bursts for 20 seconds, which keeps enemies there down, and stops when one of yours is in the way. |
| Surround | A ring around the spot, or around the objective you aim at. They walk around it, not through it. You keep your side. |
| Split | Half covers, half moves where you aim, then the first half follows. |
| Retreat | Everybody runs to where you aim without fighting and holds there. |
| Pick a soldier | He goes where you aim, takes cover if there is some, and stays. Point at his post and pick him again to call him back. |

**Follow me**, **Board** and **Regroup** end all posts. **Go** moves only those without a post.

## What to look at

1. Send one soldier 20 m, then 100 m away. Does he arrive, face the right way and stay in a fight? Follow me brings him back.
2. A roof or upper floor: does he get there, or stop below?
3. Surround a camp that hasn't noticed you. Does the ring close ("in position") without giving you away?
4. On my shot with two or more enemies in view: nobody fires early, and all fire with you.
5. Suppress a window and a ridge. Does he hit it, and stop when you cross the line?
6. Overwatch: is the spot he picks sensible?
7. Split in two over open ground, and fall back during a fight.
8. Drones, medic and ammo bags, soldier switch and the extraction helicopter with some soldiers posted.

Logs: "[Orders]" in BepInEx/LogOutput.log and "orders:" in BepInEx/so01/enhanced-*.txt. Claude reads these from the laptop.

## Choices and limits

- Posted soldiers stay unnoticed by unalerted enemies until one is within 15 m, like the game does for soldiers near you.
- A posted support soldier still throws bags to whoever is close, but doesn't walk to others.
- A drone in the air keeps its operator where he is, whatever the order.
- Squad tactics are off in co-op and outside Spec Ops.
