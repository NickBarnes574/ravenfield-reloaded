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

v0.51.1, from Nick's v0.51.0 screenshots (8 Dec):

| Item | v0.51.0 | v0.51.1 | Classification |
|---|---|---|---|
| Choose map grid | 3 fixed columns, ~300 px dead gap before the details pane | Cells grow to fill the row (FlexGrid; 4 columns at 1080p), card gap 8, column gap 24 | Matches (8.1: no excessive gaps) |
| Current map in the picker | Not marked | Selected state (green, check) and focused first, for Match and a map list entry | Matches (6.1.1) |
| List defaults card | Blank gray picture | The list's first installed map | Matches (6.2: no blank detail) |
| List defaults row "In order" | Sat at the top | Vertically centered | Matches |

## v0.52 frontend shell (Home, Play, Content) and the Kit page shell

| Item | Before | v0.52.0 | Classification |
|---|---|---|---|
| Page inset (all Kit screens) | 64 | Tokens.Metrics.PageInset 52 | Matches (spec 5) |
| Type sizes | 15-48 literals | Type scale only (Frontend.cs, Reloaded.cs at 0) | Matches |
| Gaps | 4-40 px literals | CardGap 8 between cards, ColumnGap 24 between columns | Matches |
| Quick Play tag, open section bar | Accent | Neutral | Intentional (Accent = focus and primary only) |
| Wordmark RELOADED | Accent (old hex) | Accent token | Intentional (brand mark; Nick chose a plain-text wordmark) |
| Card paddings, header heights | Literal offsets | Unchanged | Outstanding (low value; revisit with v0.61 integration) |
