# Enemy tags without text: test run

Implemented, Built, Automated-test verified (rules and icons). **Untested in game.**

`tags.png`: the real icons and colors at game size (enlarged) over grass, sky and sand, drawn outside the game.

| | |
|---|---|
| White | has not noticed anything, or nobody is aboard |
| Amber | on alert or looking |
| Red | fighting: has a target or is being shot at |

Outside Spec Ops the game keeps every soldier on alert, so tags there are amber or red. Drones and mines are always red.
Your own spots and marked friendly vehicles keep their label and distance.

## What to look at

1. Spec Ops, tag a calm guard with the binoculars: white triangle above his head, no text. Let him notice you: amber, then red.
2. Break contact: does he go back to amber, and white once the garrison stands down?
3. Tag a turret, a car, a tank and a helicopter: right icon, sitting above it and not on it? One icon per vehicle, however many are aboard?
4. Many tags at once (marksman, recon drone): readable?

Logs: `[Tags] <vehicle>: <icon>` in BepInEx/LogOutput.log, once per vehicle.
Known limit: a co-op guest sees white and amber only; the host does not send who is fighting.
