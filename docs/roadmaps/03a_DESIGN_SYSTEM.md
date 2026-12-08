# Roadmap 03a: Design system first (renumbering, 7 Dec 2026)

Nick asked for a formal UI design system before continuing the modernization roadmap
([review and plan](https://claude.ai/artifact/YGv4CDizomqwxpc3HgVNFr), approved 7 Dec 2026). The design-system
releases go first, and every later release moves back. Roadmap 03, 04 and 05 keep their content; only the
numbers change, as below. The master backlog's Target column uses the new numbers.

| New | Release | Old number |
|---|---|---|
| v0.44 | Deploy screen (done) | v0.44 |
| v0.45 | Design tokens (done) | new |
| v0.46 | Glyph and prompt system (done) | new |
| v0.47 | Component library and developer gallery | new |
| v0.48 | Deploy reference implementation + reference screenshots | new |
| v0.49 | Equipment browser | v0.45 |
| v0.50 | Saved loadouts | v0.46 |
| v0.51 | Match configuration screens on the components | new |
| v0.52 | Frontend shell on the components | new |
| v0.53 | Pause and Settings on the components | new |
| v0.54 | Infantry HUD | v0.47 |
| v0.55 | HUD settings, scale, safe area | v0.48 |
| v0.55.5 | Spec Ops mission panel, tracking, notifications, immersion presets | new |
| v0.56 | Vehicle HUD | v0.49 |
| v0.57 | Wheels and markers (incl. Spec Ops objective world markers) | v0.50 |
| v0.58 | Tactical map (incl. Spec Ops objective list, A tracks). v0.58.0 built from boards Tac01-Tac12 (approved 2026-12-08) | v0.51 |
| v0.59 | Loading and death. v0.59.0 built from boards Load1Map, Load2Custom, Death1Killer, Death2NoKiller (approved 2026-12-08); also fixes the flashes of game screens between Start match and deploy | v0.52 |
| v0.60 | Results and map list flow. Boards AAR 1-8 approved 2026-12-08 (plan https://claude.ai/artifact/2rpP9jMej5y4imUQDrPCSr). v0.60.0 built: After Action Report for single matches; v0.60.1 hides the game's VICTORY/DEFEAT overlay and fade to black under the report; v0.60.2 frees the cursor so pad and mouse reach the report; v0.60.3 opens it after 10 s with a 0.8 s fade-in; next: map lists, change map / edit / summary, list policies | v0.53 |
| v0.61 | Startup and content loading (L07; boards Startup 1-6 approved 2026-12-08 with dark revision, plan https://claude.ai/artifact/H68Fxz93NFTiG6Ljb2cgQd). v0.61.0 built: startup screen; v0.61.1-0.61.5 input/focus pass (input scope, deploy Back rules, pause labels and confirmations, primary focus ring, deploy fixes), merged 2026-12-08. v0.62.1 details panel + random splash folder; v0.62.2 Mods-page content reload on the same screen. Later: match curtain onto the shared component | v0.54 |
| v0.62 | Spec Ops deploy briefing (D10; Nick added to the timeline 2026-12-08): deploy screen in Spec Ops shows the mission briefing (objectives with the tracked one, insertion point, squad, mission progress). Boards Briefing 1-3 approved 2026-12-08 (AREA OF OPERATIONS, presets button under the loadout, squad dots). v0.62.0 built | new |
| v0.63 to v0.69 | Roadmap 04, frontend and product polish | v0.55 to v0.62 |
| v0.70 to v0.71 | Roadmap 05, release readiness (beta candidate = v0.71) | v0.63 to v0.64 |

## Spec Ops mission interface (Nick, 2026-12-08)

Plan: https://claude.ai/artifact/RkYQ66SENSRcbBaghLHTaT. Wireframes: SpecOps boards on the wireframes canvas. Nick chose the split: model, panel, notifications and presets in v0.55.5; world markers in v0.57; tactical map integration in v0.58. Visual details (tracked color, panel button) are still under review. Backlog T08 to T11.
