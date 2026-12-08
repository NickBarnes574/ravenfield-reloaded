# Match configuration screens vs the design system (v0.51)

Screens: Instant Action hub (Match, Map Lists, Armies & Mutators), map picker (MapGrid), game mode picker,
map list entry editor, team editor, ActionMenu / RenameBox. No approved wireframes exist for these; the
reference is the spec (docs/UI_DESIGN_SYSTEM.md 4, 6, 8.1). No in-game screenshot yet; add
`match-16x9-v0.51.png` and friends once Nick approves them.

| Item | Before | v0.51.0 | Classification |
|---|---|---|---|
| Type sizes | 11-38 px literals | Type scale tokens only (tests/font-literals.txt ratchet, 0 in these files) | Matches |
| Best-fit names | Shrank to 11-12 px | Wrap, minimum 16 | Matches (spec 4) |
| Open list / slot | Orange stripe + InteractiveSelected | Neutral stripe + InteractiveSelected | Intentional (Accent only for focus and primary action) |
| Overrides | Orange dot / orange value | "●" + white value | Matches (6.2: text or icon) |
| Mutator ON | Green pill | Selected card + "ON" in Success | Matches (6.1.1, no bright green) |
| Vehicle tiers | White / green / Eagle blue pills | Neutral pill with the word | Matches (team colors for teams only) |
| Current game mode | Orange CURRENT tag | Selected state | Matches (6.1.1) |
| Spacing and paddings | Literal pixel offsets | Unchanged | Outstanding (moved to Tokens.Space screen by screen with the frontend shell, v0.52) |
