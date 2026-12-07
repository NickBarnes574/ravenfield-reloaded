# UI implementation notes (current code, pre-migration)

The authoritative spec is [UI_DESIGN_SYSTEM.md](../UI_DESIGN_SYSTEM.md) with tokens in [ui-design-tokens.json](../ui-design-tokens.json). This file records what the code does today and is retired as screens migrate (see the v0.45+ roadmap).

Source of truth for colors is `src/RavenfieldController/Theme.cs`. Menu components live in `Kit.cs`; the in-game HUD kit arrives in v0.47 (see [ARCHITECTURE.md](../ARCHITECTURE.md)).

## Color tokens

| Token | Hex | Use |
| --- | --- | --- |
| Background | #101319 | Screen background |
| Surface | #1B2028 | Panels |
| Interactive | #2A2F3A | Cards, rows, buttons |
| InteractiveHi | #363C49 | Focused or hovered fill |
| Accent | #FFAA2B | Controller focus, primary action |
| Success | #4BDA80 | Equipped, OK |
| Destructive | #E55353 | Delete, missing |
| Text | #F2F3F5 | Main text |
| TextSecondary | #A1A8B3 | Secondary text |
| TextDim | #8B929E | Hints |
| Disabled | #454C59 | Disabled |

Planned in v0.44 to v0.48: a type scale, spacing steps, status tokens (good, warning, critical), team colors, one shared icon set, UI scale and safe area.

## In-match tokens (Theme.Tactical)

In-match screens use a flatter, more muted palette from Nick's v0.44 wireframe spec. The deploy screen uses it first; the HUD, tactical map and match screens will follow. Menu screens keep the palette above.

| Token | Hex | Use |
| --- | --- | --- |
| Screen | #161A1E | Flat screen background |
| Panel | #21242C | Map panel, selected-location panel, match status |
| Card | #2E343D | Loadout cards, available deployment points |
| CardUnavailable | #232830 | Deployment points you can't use |
| CardSelected | #393E4A | Selected point (thin #FFAA2F outline), hover |
| Thumb | #464E59 | Weapon thumbnail boxes |
| Text / TextSecondary / TextDisabled | #F2F3F5 / #A1A8B3 / #686E78 | |
| Eagle / Raven / Neutral | #5B9AF5 / #E45454 / #A1A8B3 | Objective markers. Custom team colors are shown as chosen. |
| Accent | #FFAA2F | Deploy button, selected ring |
| OnColor | #171A1F | Letters on markers, text on the accent button |

Objective marker: a flat disc in the owner color with a dark letter. The selected marker gets an orange outer ring and keeps its owner color. The same marker is used on the map and in the match status pill.

Controller glyphs: gray face buttons (no colored letters) from the same Arks pack, for Xbox and PlayStation.

## Rules

- Orange outline = controller focus; green = equipped or OK. They are never interchangeable.
- State is shown with an icon and a word, never color alone.
- Glyphs come from `Glyphs.cs` (Xbox / PlayStation art by Arks, credit in CREDITS.txt); key names when the last input was the keyboard.
- Bright fills don't brighten on hover (`Theme.Block`).

## Wireframes

- Frontend (v0.30 to v0.34): https://claude.ai/artifact/Fw2dyWCLXKAKW3fAFhRRsf
- Instant Action hub (v0.25 to v0.29): https://claude.ai/artifact/Ge8rSCuLu5Bta1aYEuM7u3
- In-game, v0.44 to v0.48 (deploy, equipment browser, saved loadouts, HUD, HUD settings): https://claude.ai/artifact/9GLaDg36RXBAgr3FhX1zbp
