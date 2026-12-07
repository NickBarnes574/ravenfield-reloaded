# UI implementation notes

The authoritative spec is [UI_DESIGN_SYSTEM.md](../UI_DESIGN_SYSTEM.md) with tokens in
[ui-design-tokens.json](../ui-design-tokens.json). This file records how the code implements it.

## Tokens (since v0.45)

- `docs/ui-design-tokens.json` is the only place token values are written.
- `tools/gen_tokens.py` generates `src/RavenfieldController/Tokens.cs` (pure C#: hex ints, sizes, opacities, motion).
  Run it after an approved token change; `tests/TokenTests.cs` fails if the two disagree.
- `Theme.cs` turns tokens into Unity Colors under the spec's names (Background, Surface, Interactive,
  InteractiveSelected, InteractiveDisabled, Thumbnail, Divider, TextPrimary/Secondary/Disabled, Accent, OnAccent,
  Success, Warning, Danger, TeamEagle/Raven/Neutral, OnMarker) plus ModalScrim, PauseScrim, HudBacking.
- One palette for every screen. Legacy names (`Theme.InteractiveHi`, `Destructive`, `Text`, `TextDim`, `Disabled`,
  `Theme.Tactical.*`, `Skin.*`, `Kit.*` colors) are aliases of the spec tokens; new code uses the spec names.
- Technical colors that are not design colors: `Theme.White(a)` (tint that keeps a sprite's pixels), `Theme.Clear`,
  `Theme.RaycastOnly`, `Theme.Shadow(a)`.
- `tests/color-literals.txt` caps `new Color(` literals per file and may only go down. What remains: texture masks
  (SetPixel), the reticle preview scene, and gameplay overlays (wheels, markers, reticles, the button layout page),
  which migrate in v0.46 (glyphs) and v0.57 (wheels and markers).
- Kit's screen fade uses `Tokens.Motion.TransitionMs`; MenuNav's focus outline uses `Tokens.Metrics.FocusOutline`.

## Focus and selection

- MenuNav draws the focus outline only (accent, 3 px). The focused component shows its own InteractiveSelected
  fill (Selectable highlighted/selected colors). No tinted focus fill (it read as brown).
- Kit buttons: Primary = Accent fill + OnAccent text; Danger = neutral Interactive fill + Danger text; Ghost = no fill.

## Not yet on tokens

- Font sizes and spacing: still literals per screen. They move to the type scale and spacing scale with the
  component library (v0.47) and the deploy reference (v0.48).
- Deploy metrics (page inset 52, marker 42, rows 58 to 64, deploy button 64 to 68): v0.48.

## Glyphs and prompts (since v0.46)

- `PromptModel.cs` (pure, tested) turns a prompt spec into parts for the current device (`Glyphs.Device`:
  Xbox, PlayStation, or Keyboard after mouse/keyboard input). Spec: `"A"`, `"LB RB"` (side by side), `"LT+RB"`
  (combo), `"hold:B"` (hold). On keyboard each button maps through `UiRules.Keyboard`; a prompt with no key is
  left out. Missing art falls back to a keycap with the button's printed name (Cross, Options, L1, Menu...).
- `PromptView` (uGUI: Kit footers, tab-row LB/RB) and `ImguiKit.HintBar` (game menus, deploy footer) both draw
  from it: glyphs at `GlyphVisibleHeight` (30), keycaps on Thumbnail, "Hold" and "+" in secondary text.
  PromptView redraws itself when the device or controller family changes.
- Menu prompts use the fixed buttons of the controller spec. Gameplay prompts (HUD, v0.54) will read the
  player's pad layout and bound keys.
- Deploy button: Menu glyph on a controller, an "Enter" keycap on keyboard; Enter deploys (R06).
- The button layout page's fallback chips are colorless (no green/red/blue/yellow ABXY).

- Arks sprites in `assets/glyphs/{xbox,ps}` with the white outline stripped (Nick, v0.44.3). Any new glyph gets
  the same treatment. Credits in [ASSET_CREDITS.md](ASSET_CREDITS.md).
