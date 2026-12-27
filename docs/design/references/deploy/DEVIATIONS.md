# Deploy screen vs the approved wireframe (v0.48)

Reference: Nick's deploy wireframe (design system section 1) and spec section 8.2.
`deploy-16x9-v0.44.3.png` is the last in-game screenshot Nick approved ("looks much better"); a v0.48 screenshot
replaces it once Nick approves v0.48.

| Item | Spec / wireframe | v0.48 | Classification |
|---|---|---|---|
| Page inset | 48 to 56 (token 52) | 52 | Matches |
| Columns | 25 / 48 / 27 of content | 25 / 48 / 27 (SpawnModel.Columns, tested) | Matches |
| Card gap | 8 | 8 | Matches |
| Loadout cards | 80 to 86 high | 84 (large gear 120, grenade/binoculars 72 side by side) | Matches; large and half slots intentional (spec allows taller large gear) |
| Deployment rows | 58 to 64 | 60 | Matches |
| Map markers | 40 to 44 | 42, dark letter, ownership fill; green check badge on the selected point, Accent ring on focus (v0.48.2) | Matches |
| Contested | Warning, no pulse | static Warning ring + "Contested" note | Matches |
| Primary action | 64 to 68 high, compact | 66, "[Menu] DEPLOY AT B" / "[Enter] ..." | Matches |
| Respawn while alive | Neutral surface + Danger label | InteractiveSelected fill, red RESPAWN label, confirm dialog kept | Matches |
| Typography | Roboto, display 44, item title 22, body 20, section 16 | Token sizes; the game's font, not Roboto | Technically necessary (game font; legacy Text has no letter spacing) |
| Slot and panel captions | Section label 16 | 14 bold uppercase | Intentional: two-line cards fit 84 px with a 22 px weapon name |
| Loadout presets | Anchored near the bottom of the left column | Not yet | Outstanding: saved loadouts are v0.50 |
| Footer | A Select, X Loadout, Y Spawn points, View Presets, B Back | Same minus View Presets | Outstanding: arrives with presets (v0.50) |
| Map art | Placeholder grid in wireframe | Real minimap | Intentional (spec: keep actual map imagery) |
| Focus vs selection | Distinct (spec 6.1.1) | Selected row: SelectedSurface + 2 px green outline + check; focus: 3 px Accent ring; both: green + check + Accent ring (v0.48.2) | Matches |
| Match status pill | Compact, top right | 62 high, scores 22 bold, markers 32, time 20 (v0.48.1, Nick asked for it a little larger) | Intentional |
| Selected-location panel | Shows the selected spawn | Always the deploy target; moving focus no longer changes it (v0.48.1) | Matches |
| Focus ring | Thin accent outline on the component | 3 px ring right outside the card edge, corner radius = card radius + 3 (v0.48.1, all menus) | Matches |
| Vehicle chips | Real vehicles | Wrap onto a second line when they don't fit (v0.48.2) | Matches |
| Spec Ops briefing rows (0.85.20.66) | 62 px, state word and distance on the right | 58 px in a scrolling list: name over "state, distance, detail" | Technically necessary: the panel lost height to the loadout strip in 0.82 |
| Spec Ops callsign card (0.85.20.66) | Squad dots row | One line: "You are Red-1, 6 squad members, Ready" | Technically necessary: same height loss |
