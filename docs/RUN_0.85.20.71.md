# 0.85.20.71: stronger mortar, soldiers visible from above, camera you can turn

It builds and its automated tests pass. **Not tried in the game yet.** Contains everything from 0.85.20.70. Single player.

## What changed

- **Mortar damage:** kills within about 10 m, hurts up to 14 m. One hit or close miss destroys a jeep, armor takes two hits.
- **Soldiers in the sight:** unknown enemies were left out of the picture on purpose. That rule is gone in the mortar sight and in the
  PDA. Icons still appear only for enemies your side knows about. The sight also starts closer.
- **Camera:** right stick or mouse turns it around the shell during the flight and at the impact.
- **Drone view:** it never had that rule. Its camera now also ignores any distance limit for small objects.
- **PDA:** no more hundreds of warnings in the log while the game is loading.

## What to try

docs/mortar/MORTAR_RUN.md, "What to try in .71". Claude reads the logs: every hit now logs who was in the blast and what each vehicle lost.
