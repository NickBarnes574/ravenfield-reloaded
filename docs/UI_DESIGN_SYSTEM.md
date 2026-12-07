# UI design system

Source of truth for colors is `src/RavenfieldController/Theme.cs`. Menu components live in `Kit.cs`; the in-game HUD kit arrives in v0.47 (see [ARCHITECTURE.md](ARCHITECTURE.md)).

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

## Rules

- Orange outline = controller focus; green = equipped or OK. They are never interchangeable.
- State is shown with an icon and a word, never color alone.
- Glyphs come from `Glyphs.cs` (Xbox / PlayStation art by Arks, credit in CREDITS.txt); key names when the last input was the keyboard.
- Bright fills don't brighten on hover (`Theme.Block`).

## Wireframes

- Frontend (v0.30 to v0.34): https://claude.ai/artifact/Fw2dyWCLXKAKW3fAFhRRsf
- Instant Action hub (v0.25 to v0.29): https://claude.ai/artifact/Ge8rSCuLu5Bta1aYEuM7u3
- In-game, v0.44 to v0.48 (deploy, equipment browser, saved loadouts, HUD, HUD settings): https://claude.ai/artifact/9GLaDg36RXBAgr3FhX1zbp
