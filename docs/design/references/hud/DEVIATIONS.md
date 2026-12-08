# Infantry HUD (v0.54): deviations from the wireframe

The wireframe (in-game wireframes canvas, board "Infantry HUD", 1280x720) predates the design system tokens.

| Item | Classification | Note |
|---|---|---|
| Health bar TextPrimary, Danger under 30 (wireframe green) | Intentional | Green means confirmed selection (spec 6.1.1); red + number, not color alone. |
| Reload bar TextSecondary (wireframe amber) | Intentional | Accent is focus/primary only. |
| Slot strip as number keys (Kenney, CC0): current solid TextPrimary, others outlined TextSecondary (wireframe: text chips) | Intentional | Nick's request 2026-12-08; weapon names stay in the panel title. |
| Low magazine Warning, empty Danger | Intentional | Wireframe had no low-ammo state; the game only plays a sound. |
| Health number Heading (30), magazine Display (44) | Intentional | Spec "HUD critical number 36-44" applied to ammo; health keeps the wireframe hierarchy. |
| Panel sizes 400x76 / 400x168, margin 32 | Technically necessary | No HUD size tokens yet; HUD scale/safe area come in v0.55. |
| Squad members as weapon icon + health (wireframe colored dots) | Intentional | Keeps the game's information (weapon or vehicle, health); green/amber dots would read as selection/focus. |
| Player's current point ringed TextPrimary (wireframe Accent ring) | Intentional | Accent is focus/primary only; contested points get the static Warning ring as on the deploy map. |
| Capture label TextPrimary, Warning for contested/losing; bar in the capturing team's color (wireframe amber) | Intentional | Same Accent rule; team color matches the game's own capture widget. |
| Bar only in Battle and Point Match; other modes keep the game's banner | Technically necessary | Skirmish/Domination/Spec Ops/Haunted banners carry mode-specific information we don't read yet. |
| Battle bleed arrow and Point Match "lead to win" bar not shown | Outstanding | Lost with the game banner; add to the bar if missed. |
| Objectives bar larger than the wireframe (64 px high, 36 px dots, 30 px scores), fixed width all match | Intentional | Nick 2026-12-08 (v0.54.4). |
| Weapon panel 320x148 (was 400x168) | Intentional | Nick 2026-12-08: unused space. |
| Interaction prompt = the game's own action prompts restyled, plus Use context prompts the game lacks (Drive / Gunner seat / Passenger seat · vehicle, Climb / Get off ladder) | Intentional | Nick 2026-12-08 asked for enter-vehicle prompts (v0.54.9); same rules as the game's Use (seat under the 3 m use ray, TryGetOnLadder). |
| Two-bind prompts on keyboard show the first key only | Outstanding | The label names both actions. |
| Hitmarker = the game's own (timing, sound, Options toggle) with four TextPrimary ticks | Intentional | Keeps the game's behavior; kill vs hit distinction not available. |
| Spec Ops objectives list is the game's own while the map is open | Outstanding | v0.55.5 panel replaces it elsewhere; map list in v0.58. |
| Spec Ops icons are drawn diamonds (no type icons, check/cross) | Technically necessary | Placeholder until Nick's icon art; ObjType is already inferred for the type icons. |
| Tracked objective changes with D-pad up/down while View is held (wireframe: focus ring on rows, A tracks) | Intentional | Gameplay keeps running while the panel is open, so no menu focus; the A-tracks list comes with the map in v0.58. Seated: list only, no cycling (D-pad up = seat wheel). |
| Spec Ops panel header "MISSION OBJECTIVES" without the map name | Outstanding | Map name not read yet. |
| No objective sounds | Outstanding | Waiting for sounds (optional, plan doc). |
| Kill feed, damage direction, vignette | Outstanding | Stock, per the wireframe notes (backlog H06). |
| Vehicles | Outstanding | Stock HUD while seated until v0.56. |
| No in-game reference screenshot yet | Outstanding | Capture after Nick's check. |
| HUD settings as Settings rows (Show per element; opacity/size per element under Advanced) instead of the wireframe's 3-column table | Technically necessary | SettingsPanel has one value per row. |
| Live preview is a schematic (labelled boxes), not the real HUD | Intentional | Shows placement, size, opacity and safe area while every real element would need live game state. |
| Detailed preset = Standard for now | Outstanding | Gains elements (kill feed etc.) later. |
