# Squad tactics: test run for 0.85.20.60

Spec Ops, single player, Native and Enhanced. Status: Implemented, Built, Automated-test verified (rules only). **Untested in game.**

**Controller:** hold LB as usual. RB turns the wheel over: squad orders, squad tactics, single soldiers. Aim where you mean before
you open it. It also works with the binoculars up.
**Keyboard:** hold J for squad tactics or K for single soldiers, point with the mouse, release. Both keys are in the config file.

| Order | What happens |
|---|---|
| On my shot | Everybody picks an enemy of his own and waits. They fire when you do, or when somebody shoots at you first. |
| Silenced only | Only silenced weapons and knives. Everybody whose gun can take a silencer puts one on; whoever still has none holds fire. |
| Overwatch | The marksman, or else the best shot, finds a spot with a view of where you aim, covers it, and marks the enemies he sees. |
| Suppress | The machine gunner fires at the spot in bursts for 20 seconds, which keeps enemies there down, and stops when one of yours is in the way. |
| Surround | A ring around the spot, or around the objective you aim at. They walk around it, not through it. You keep your side. |
| Split in two | Half covers, half moves where you aim, then the first half follows. |
| Fall back | Everybody runs to where you aim without fighting and holds there. |
| Pick a soldier | He goes where you aim, takes cover if there is some, and stays. Point at his post and pick him again to call him back. |

**Follow me**, **Get in** and **Everyone back** end all posts. **Go here** moves only those without a post.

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
