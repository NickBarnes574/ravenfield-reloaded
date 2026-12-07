# Equipment browser vs the approved wireframe (v0.49)

Reference: the "v0.45 Equipment browser" board on the in-game wireframes canvas (now release v0.49).
No in-game screenshot yet; add `browser-16x9-v0.49.png` once Nick approves one.

| Item | Wireframe | v0.49.0 | Classification |
|---|---|---|---|
| Header | Slot title, team + equipped, search / pack / sort controls right | Same; controls are clickable cards | Matches |
| Category tabs | LB ... RB glyphs bracket the row | Tabs row; LB RB shown in the footer | Intentional (standard Kit tab pattern; footer has the keys) |
| Count | "42 weapons · 3 hidden by team rules" | Same, in the subtitle | Matches |
| Not-allowed weapons | One dimmed card in the grid | Hidden by default, View shows them dimmed at the end with the reason | Intentional (most packs have far more not-allowed than allowed weapons; Nick confirmed the list should be the team's weapons) |
| Equipped | Green EQUIPPED badge | Selected state (green fill, outline, check) + EQUIPPED label | Intentional (spec 6.1.1, decided after the wireframe) |
| Favorite | Amber star | Same | Matches |
| Details stats | Damage, fire rate, magazine, reload bars, range class | Damage, fire rate, magazine, reload, zoom bars; "not listed" for missing | Technically necessary (the game has no range class; zoom is real data) |
| Compare | "Compared with 308 Jaeger: +2.3× fire rate, −45% damage" | Same format, colorless text | Intentional (no red/green-only meaning) |
| Team editor context | A toggles allowed, View = bulk actions | Same view in team mode (v0.49.1); LT/RT categories because LB/RB are the editor pages; X = rarity like the vehicles page; search/pack/sort in the View menu and the toolbar | Intentional (consistent with the team editor's vehicles page) |
