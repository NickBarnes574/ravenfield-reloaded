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

- MenuNav draws the focus outline only (accent, 3 px) right outside the visible card, with the card's corner
  radius + 3 (`MenuNav.FocusRect`: Skin.Round corner 14, Knob = disc, other sliced sprites use their border).
  The focused component shows its own InteractiveSelected fill (Selectable highlighted/selected colors).
- Confirmed selection (v0.48.2, spec 6.1.1): `Selection.Mark(card, on, offFill[, anchor, pos])` sets the
  SelectedSurface fill and adds a 2 px SelectedOutline ring (`Kit.RingSprite`) and a 20 px check (`Skin.Check`).
  `SelectionMark` hides the green ring while the card has MenuNav focus, so focused + selected = green fill + check
  + Accent ring. Used by: deploy rows (check before the letter), deploy map (check badge on the marker),
  weapon picker equipped card, team editor skin / enabled weapons / enabled vehicles, active mutators, picked maps.
- Not selections (stay neutral + stripe/underline): tabs, the current category in Settings, the open map list and
  vehicle slot in master/detail screens, deploy loadout slots (they show what is equipped, not a choice).
- Kit buttons: Primary = Accent fill + OnAccent text; Danger = neutral Interactive fill + Danger text; Ghost = no fill.

## Components (since v0.47)

- `Theme.Block` tints are exact token ratios: hover and controller focus (EventSystem selected) turn an Interactive
  fill into InteractiveSelected, pressed into Thumbnail, disabled into InteractiveDisabled. Bright fills (accent)
  keep their color and show focus through the outline.
- Kit buttons: Primary = Accent + OnAccent text; Secondary = InteractiveSelected; Danger = InteractiveSelected + Danger
  text; Ghost = no fill. Labels use the Body size. Kit headers: Display title in TextPrimary, Body subtitle.
- Selected chips and tabs: InteractiveSelected surface + thin accent underline. No orange fills, no accent bars
  under titles (pause menu, weapon picker).
- Weapon cards: no rarity strip (tier is in the details pane); equipped = "EQUIPPED" label in Success in place of the
  pack name, no green border or fill.
- `Kit.OutlineSprite()`: the 3 px focus ring as a 9-sliced sprite, for static state previews.

## Component gallery (since v0.47)

- Config `Debug.ComponentGallery` (default false). When on, F9 in any menu opens it.
- Sections (LB/RB): Foundations (color tokens with hex, scrims, type scale, text colors, spacing, metrics), Controls
  (live buttons and cards, static state previews for default/hover/focused/pressed/selected/disabled/equipped/
  restricted/missing/editing, tabs, status pills, setting rows), Game (objective markers incl. selected, contested and
  a custom team color, deployment rows, thumbnail placeholders), Glyphs (every button, prompt forms, fallbacks),
  Dialogs (live action menu and text entry).
- X cycles prompts Auto / Xbox / PlayStation / Keyboard (`Glyphs.ForceDevice`, cleared on close). Y toggles long text.
- Gallery screenshots become references in `docs/design/references/gallery/` once approved.

## Not yet on tokens

- Font sizes and spacing inside individual screens: still literals. Kit's shared pieces use the type scale since
  v0.47; screens move over in v0.48 (deploy) and v0.51 to v0.53 (match config, frontend, pause and settings).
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
