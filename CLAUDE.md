# Ravenfield: Reloaded, development guidelines

Controller-first BepInEx mod for Ravenfield (Unity 2020.3 Mono). Build with `./build.sh <game dir>`,
run pure tests with `./tests/run.sh`, package with `./package.sh <game dir>`.

## Working rules

- Small, independently testable releases. Label status strictly: Implemented / Built /
  Manually verified in game / Automated-test verified / Untested. Compiling is not in-game verification.
- Mouse and keyboard must keep working on every screen. No flash of stock-style menus.
- Keep game-state reading (facts/adapters, pure models with tests) separate from presentation.
- New `[HarmonyPatch]` classes must be added to `Plugin.cs` PatchAll. The compiler is mcs: no local functions, no `AccessTools.FieldRef` (crashes the game).
- US spelling ("Favorite").

## UI development (design system)

The authoritative spec is [docs/UI_DESIGN_SYSTEM.md](docs/UI_DESIGN_SYSTEM.md) with tokens in
[docs/ui-design-tokens.json](docs/ui-design-tokens.json). Controller behavior is in
[docs/CONTROLLER_UX_SPEC.md](docs/CONTROLLER_UX_SPEC.md).

- Consult the design system before implementing UI changes.
- Token values live only in docs/ui-design-tokens.json; regenerate Tokens.cs with `python3 tools/gen_tokens.py`. Use the
  spec names on `Theme` (Background, Surface, Interactive, ...). `tests/color-literals.txt` ceilings may only go down.
- Reuse existing components (Kit, KitList, SettingsPanel, ActionMenu, RenameBox, MapGrid) and semantic tokens.
- UI Kit 2.0 is accepted (UX-03a, 0.77.4.5): build new interfaces from the production components (Kit, KitControls)
  and design tokens. No per-screen styling overrides, and do not reopen the Kit 2.0 design.
- Depth, motion and the title font are shared (spec 1.3, 4, 9; Nick 27 Dec): `Kit.Round` shades and shadows, `KitMotion`,
  `HudMotion` and `Kit.StartIntro` move, `TitleFont` sets titles. No screen adds its own. All motion obeys `Kit.Animations`.
- Avoid hardcoded visual values (colors, sizes, spacing) unless technically necessary, and say why in a comment.
- Do not introduce new colors, typography, icons or interaction conventions arbitrarily.
- Preserve consistent controller navigation (A confirm, B back, LB/RB tabs, View actions, Menu primary).
- Focus and confirmed selection are independent states (spec 6.1.1, UI Kit 2.0 D1): focus = InteractiveSelected
  fill + Accent ring outside (MenuNav); selection = neutral fill + green outline inside + check (`Selection.Mark`).
  Focused + selected shows both. Markers keep team colors: check badge + Accent ring.
- Corner radii via `Kit.Round` (controls 8, panels 12, dialogs 16); general icons via `Icons` (Lucide, pinned),
  never by upstream file name; controller glyphs stay in `Glyphs`.
- Glyphs are monochrome and must reflect the real binding for the active device.
- Keep presentation logic separate from game logic. Do not mix gameplay changes into a visual pass.
- Avoid duplicating existing functionality.
- Document intentional deviations from the spec or wireframe.
- Update the design system and token file only when an approved design decision changes. If a reference
  and the spec disagree, ask Nick; do not invent a third style.
- IMGUI is fine for frequently updated overlays, but it must use the same tokens and glyphs.
- New assets need a verified license and a row in [docs/design/ASSET_CREDITS.md](docs/design/ASSET_CREDITS.md).

## Visual acceptance (every significant UI change)

Check palette compliance, typography, spacing and alignment, component reuse, focus visibility,
selected vs focused, glyph consistency, readability, responsive layout (16:9, 16:10, 21:9),
accessibility, controller-only use, mouse and keyboard, consistency with adjacent screens, and
fidelity to the approved wireframe. Capture a screenshot, compare it with the reference in
`docs/design/references/`, and classify each difference as intentional, technically necessary or
outstanding (see section 11 of the spec). A screen is not visually complete because it compiles or works.
