# Ravenfield: Reloaded — UI Design System

**Revision:** 2.1 · 27 December 2026 (depth, motion and title font; 2.0 was the UI Kit 2.0 of 11 December 2026, rev 0.1 of 7 December 2026)  
**Status:** Proposed baseline for owner approval; not a claim about the current implementation.  
**Audience:** Reloaded developers, UI designers and AI coding agents.

## 1. Purpose and authority

Reloaded should feel like a cohesive, modern, controller-first edition of Ravenfield. The target is a restrained tactical interface: charcoal surfaces with quiet depth (1.3), muted team colors, readable typography, restrained amber accents, and real game artwork where it helps the player make a decision. It should be comfortable on a television as well as a desktop monitor.

The design system is the source of truth for visual implementation. The preferred deploy wireframe (`image(20261207-190907).webp`, 1286 × 727) is the initial visual reference. The actual deploy screenshot (`image(20261207-190859).webp`) is a comparison, not a target. The v0.35 screenshot archives establish existing patterns to preserve, not a requirement to reproduce old inconsistencies. The loadout preset wireframe (`image(20261207-175605).webp`) is the reference for two-column preset dialogs.

When an approved mockup and this specification differ, flag the discrepancy and ask the owner to decide; do not invent a third style. Once approved, change tokens centrally, not independently per screen. Separate visual changes from changes in game behavior. No new screen-specific colors, fonts or interaction patterns without documenting a reason.

### 1.1 Historical observations

The 26 screenshots in the three v0.35 archives show a coherent dark frontend, horizontal navigation tabs, persistent footer prompts, map imagery, settings rows and a useful map/mode detail pane. Preserve those structures. The historical in-game screenshots show legacy Options, IMGUI settings, pause, vanilla HUD and death presentation with different density, opacity and styling. Those are candidates for convergence, not current bug claims. The later deploy comparison shows why shared tokens matter: blue gradient, saturated team markers, oversized primary action and a distant location-details panel depart from the preferred wireframe. This review is visual; the six archived recordings and current source code were not audited for this revision.

### 1.2 Reloaded UI Kit 2.0 (approved by Nick, 11 December 2026)

The approved UI Kit 2.0 package (design specification, component contracts, `design-tokens.json`, HTML gallery and renders; copy in the project files `docs/ux/UX-03a/package/`) supersedes older visual targets where it is specific, and does not change accepted UX-01/UX-02 behavior. Reconciliation (UX-03a plan, decisions D1-D4 approved 11 Dec 2026): token values merged into `docs/ui-design-tokens.json` rev 2.0 (one theme, applied everywhere); D1 confirmed selection keeps a neutral surface with the green outline and check (6.1.1); D2 ordinary Settings rows keep the compact inline slider with Kit 2.0 track, thumb, fill and switch styling (a stacked slider is allowed later in specialized editors); D3 general icons are Lucide 1.90.0 through the `Icons` registry (7.5); D4 structural redesign only in the F9 gallery and the Settings pilot. Corner radii: controls 8, panels 12, dialogs 16 (`Kit.Round`).

### 1.3 Depth, motion and title font (approved by Nick, 27 December 2026)

Nick found the menus and the in-match interface too flat and without transitions, and approved a playable preview with these rules ("Approve it all"; copy in the project files `docs/ux/depth-motion/`). They replace the older "flat, no gradients", "Roboto only" and "140 ms fade" rules. Color meanings, layouts, spacing, corner radii, icons and contrast targets stay. Values: `depth` and `motion` in `docs/ui-design-tokens.json`.

- **One light, from above.** Panels, cards and buttons go from slightly lighter at the top to about 10% darker at the bottom, with a 1 px light top edge. Never two hues. Drawn by `KitDepth`, which `Kit.Round` adds to every rounded image; no screen draws its own shading. Clipping shapes and items under 20 px stay flat.
- **Three soft shadows:** resting item, highlighted item, window (panels have their own quiet one). Black only. The orange focus outline has a faint glow; nothing else glows.
- **Behind the menus** (`KitBackdrop`): full-screen pages show the chosen map's picture, blurred, at 20% over Background with darker edges. Windows dim (72%) and blur what they cover; the blur is made once, when the window opens.
- **Fonts:** see 4. **Motion:** see 9.

## 2. Visual principles

1. **Quiet depth, not flashy:** opaque charcoal for full-screen menus, lit from above (1.3); no colored or two-hue gradients, bevels, neon glows, ornamental textures or colored full-screen team washes.
2. **Content first:** map art, weapons, skins and vehicles provide visual identity. Chrome should stay quiet.
3. **Amber means action/focus:** never flood large cards with orange; reserve solid amber for primary actions and narrow indicators.
4. **Readable at distance:** concise copy, consistent type hierarchy, large enough controls, no low-contrast essential information.
5. **Controller first, not controller only:** every workflow must work with pad, keyboard and mouse, with context-aware prompts.
6. **One visual language, many contexts:** menus, deploy, pause, HUD, tactical maps and overlays share tokens even when rendering technologies differ.
7. **Honest game state:** never invent metadata, statistics, compatible equipment, loading percentages or actionable states.

## 3. Color tokens

All colors below are sRGB HEX. Opaque unless explicitly stated. The first surface tokens are directly supported by dominant flat pixel values in the preferred deploy reference; other colors are normalized design choices (not exact pixel measurements). The older v0.35 theme is superseded only after owner approval and a coordinated migration. Do not treat its #101319 background or previous brown focus fills as additional defaults.

| Token | HEX | Usage |
|---|---|---|
| Background | `#171A1F` | Full-screen menus, deploy, solid backdrops |
| Surface | `#21242C` | Details panels, modal body, map frame |
| Interactive | `#2E333D` | Standard cards, settings rows, available locations |
| InteractiveSelected | `#393E4A` | Focused/hovered/raised neutral surface (despite the name: focus, not confirmed selection) |
| InteractiveDisabled | `#232830` | Unavailable locations and disabled rows |
| SelectedSurface | `#243D30` | Muted green band of the Match screen's EDITING state only (kept until UX-03). Since Kit 2.0 confirmed selection keeps the neutral fill (6.1.1) |
| SelectedOutline | `#4BDA80` | Confirmed selection outline and checkmark (same value as Success, separate meaning) |
| Thumbnail | `#464E59` | Neutral equipment image backing, placeholder |
| Divider | `#393E4A` | Separators, subtle panel borders |
| TextPrimary | `#F2F3F5` | Titles, names, main values |
| TextSecondary | `#A1A8B3` | Labels, metadata, help |
| TextDisabled | `#686E78` | Disabled/non-actionable text only |
| Accent | `#FFAA2F` | Primary button, focus outline, tracked Spec Ops objective (filled diamond on a dark backing + CURRENT word; approved by Nick 2026-12-08, renamed from TRACKED in v0.65.2) |
| OnAccent | `#171A1F` | Primary button text, marker letters |
| Success | `#4BDA80` | Enabled, equipped, successful status |
| Warning | `#E6B76A` | Restricted, contested, requires attention |
| Danger | `#E45454` | Destructive actions and errors |
| TeamEagle | `#5B9AF5` | Default Eagle ownership |
| TeamRaven | `#E45454` | Default Raven ownership |
| TeamNeutral | `#A1A8B3` | Neutral ownership |
| OnMarker | `#171A1F` | Objective letters on default team markers |
| PrimaryFocusOutline | `#F2F3F5` | Outer focus ring on a focused primary (Accent-filled) button only (6.1.2) |
| PrimaryFocusGap | `#171A1F` | Charcoal gap between a primary button and its focus ring (6.1.2) |
| SwitchOn | `#5B9AF5` | Switch on, slider fill (Kit 2.0). Its own token: not team ownership, never focus |
| Track | `#464E59` | Empty slider track, switch-off track (Kit 2.0) |
| Current | `#F2F3F5` | Navigation-current underline/bar (tab, category, section); `Kit.CurrentMark` |

Semantic tokens remain distinct even when values coincide (Danger and TeamRaven, TextSecondary and TeamNeutral). Custom faction colors should be resolved from game configuration where reliable, with contrast-aware marker lettering and a neutral outline when needed. Do not conflate friendly with Eagle: friendliness depends on the player's team. Use text, shapes or icons alongside color for ownership, restrictions and focus.

### 3.1 Compositing

- Full-screen menus: opaque Background, no scene visible underneath.
- Modal scrim: Background at approximately 72% opacity, over the active screen; modal itself opaque Surface.
- Pause: opaque sidebar, gameplay dimmed approximately 45% behind it; no arbitrary blue tint.
- HUD: Surface or Background at 75–90% opacity as needed for legibility; opacity preference changes backing, not critical text by default.
- Unity: parse sRGB tokens centrally; check project color space and actual rendered screenshots. Avoid double gamma conversion, inherited CanvasGroup alpha, unexpected material tint and button transition overrides.

### 3.2 Contrast

Target at least 4.5:1 for essential normal-size text, 3:1 for large text and meaningful UI outlines. TextDisabled is deliberately low emphasis and must not be the only explanation of an unavailable action; use TextSecondary for important reasons. Check custom team colors, HUD against bright sky/snow and dark terrain, and monochrome glyphs against both dark and amber surfaces. Never depend on red/green alone.

## 4. Typography

Two fonts (27 December 2026, no third). **Barlow Condensed SemiBold** (`TitleFont`) for Display and Heading text, tabs, buttons and big numbers; it is narrow, so it is set at 120% of the size in the table (`titlePercent`) and still takes less width than bold Roboto. `Kit.Txt` applies it to bold text of Heading size and up; `Kit.Tab` and `Kit.Button` to their labels; other code calls `TitleFont.Apply`, and `TitleFont.Size` when it sets a title's size itself. **Roboto** (Unity legacy Text) for everything else, and for titles with letters Barlow lacks (Cyrillic, Chinese). A counter in the title font keeps room for its widest digit, because its digits differ in width. Use regular and bold weights consistently; avoid synthetic letter spacing where the renderer makes it unreliable. The asset packs' own glyph artwork uses Open Sans Semibold; this does not require changing the UI font.

Sizes are proposed logical pixels on a 1920 × 1080 reference canvas, not hardcoded physical pixels. Scale through the existing layout system.

| Style | Size | Weight | Usage |
|---|---:|---|---|
| Display | 44 | Bold | Screen titles, major results |
| Heading | 30 | Bold | Panel titles, map name |
| Item title | 22 | Bold | Weapon names, route cards, important location names |
| Body / value | 20 | Regular / bold value | Settings, labels, selectable rows |
| Secondary | 17 | Regular | Descriptions, metadata, footer labels |
| Section label | 16 | Bold | Short uppercase labels |
| Small status | 16 | Regular | Pills and short secondary hints |
| HUD critical number | 36–44 | Bold | Health/ammo/score when appropriate |

Use uppercase for screen titles, short section labels, tabs and primary actions; title/sentence case for weapon names, map names, locations, descriptions and settings. Preserve content names when capitalization is meaningful. Prefer tabular figures where supported, otherwise stable value widths. Wrap descriptions; ellipsize only when full text is available in a detail view. No critical text smaller than 16 logical pixels in standard mode. Test actual readability before increasing density.

## 5. Layout and sizing

Use a 1920 × 1080 reference grid, responsive anchors and flexible content regions. Suggested spacing scale: 4, 8, 12, 16, 24, 32, 48. At 1080p, default page inset 48–56; column gap 32 (room for two housings, 8.4.3); card padding 12–16; card gap 8; corner radius 8 for controls, 12 for panels, 16 for dialogs (Kit 2.0; `Kit.Round` scales the one generated rounded sprite, no texture per radius); minimum control height 48; focus outline 2–3. Footer height approximately 72–84 with a consistent separator where appropriate.

| Component | Reference size |
|---|---|
| Settings / deployment row | 58–64 high |
| Loadout card | 80–86 high; large gear may be taller |
| Primary action | 64–68 high; content width + 48–64 horizontal padding |
| Standard controller glyph | 28–32 visible height |
| Compact inline glyph | 22–26 visible height |
| Tactical objective marker | 40–44 diameter on map; smaller in score strip |

Use separate layout rules for full-screen menus and HUD. Maintain aspect ratio of thumbnails, artwork and maps; never stretch to fill. Scroll content within its region, keeping headers and footer actions visible. Make grids adapt column count to available width. Test 1280×720, 1920×1080, 2560×1440, 1280×800 and ultrawide; use safe areas, text scale and HUD scale, with reflow instead of clipping. These are test targets, not claims of supported resolutions.

## 6. Components and visual states

### 6.1 Buttons and cards

- Primary: Accent fill, OnAccent text; one dominant primary action per context. Secondary: InteractiveSelected fill, TextPrimary. Ghost: transparent or Surface with readable label. Danger: neutral surface with Danger label/icon or explicit confirmation action, not every destructive shortcut bright red.
- Default interactive card: Interactive. Hover: neutral InteractiveSelected. Focus and selection are independent states (see 6.1.1). Disabled: InteractiveDisabled, no focus for non-actionable items unless focus is necessary to explain restriction. Pressed: subtle darker or lighter neutral change and a 60 ms push down (9); no bouncy scaling.
- Equipped/in use: the Selected state below (check + optional label). Warning: label and icon, not amber fill over the whole card. Missing content: explicit reason, not a blank thumbnail.
- For a focused amber primary button, use the primary focus ring in 6.1.2 (an Accent ring would disappear against the fill).

### 6.1.1 Focus and selection states (owner decision, 2026-12-07)

Focus = where the controller/keyboard highlight is now. Selection = a confirmed choice (A / click). They are independent and can coexist on the same item.

| State | Fill | Outline | Indicator | Text |
|---|---|---|---|---|
| Default | Interactive `#2E333D` | none | none | TextPrimary |
| Focused | InteractiveSelected `#393E4A` | Accent `#FFAA2F`, focusOutline (3), outside the card | none | TextPrimary |
| Selected | the card's own neutral fill (Kit 2.0 D1) | SelectedOutline `#4BDA80`, selectedOutline (2), inside the card edge | green checkmark (checkIndicator 20) | TextPrimary (off-white kept) |
| Focused + selected | the card's own neutral fill | green outline inside + Accent focus ring outside (both shown) | green checkmark | TextPrimary |

Revised by UI Kit 2.0 (D1, Nick 11 Dec 2026): the muted green fill of the 7 Dec decision is replaced by the neutral surface; the orange focus ring stays distinct when an item is focused and selected.

- Use it for confirmed choices only: chosen deployment point, equipped weapons in a picker, active skin, chosen vehicle, applied loadout preset, the current option in a choice list. A slot showing what is equipped (deploy loadout cards) is not a selection and stays Default.
- Battlefield markers keep their team ownership fill. The confirmed deployment point gets a small green check badge; navigation focus is an Accent outer ring.
- No green fills, glows or animation. Green is only a thin outline, the check and the confirmed-status word.

### 6.1.2 Primary button focus (owner decision, 2026-12-08)

A focused primary button keeps its Accent `#FFAA2F` fill and OnAccent `#171A1F` text. Its focus is an off-white PrimaryFocusOutline `#F2F3F5` outer ring, primaryFocusOutline (3) px, separated from the button by a charcoal PrimaryFocusGap `#161A1E` gap, primaryFocusGap (3) px, at 1080p. Corners stay concentric with the button. It applies to every Accent-filled button (deploy, dialogs, pickers, settings, AAR); MenuNav detects them by their rendered fill. Other focus states are unchanged (Accent ring, 6.1.1). Unfocused primary buttons get no ring.

### 6.2 Tabs, settings, lists and dialogs

Tabs: uppercase label, neutral active surface and thin off-white underline (`Kit.CurrentMark`, UX-01 decision 4, 11 Dec 2026: Accent is focus and primary only); inactive text secondary. LB/RB glyphs bracket the row. Scroll overflow to keep active tab visible. Settings rows: left label, right value; optional secondary description. UX-01 (approved 11 Dec 2026): simple rows change directly (A toggles, left/right step; see CONTROLLER_UX_SPEC 2a); explicit navigation regions, not an edit mode, keep sideways adjustment from competing with spatial navigation. Green is never an editing indicator. Mark edited/inherited/reset states with text or an icon. Toggle: neutral OFF, restrained green ON plus written state. UX-02 (approved 11 Dec 2026, Nick's clarification 4): Settings rows keep differentiated graphical variants on the same row component (`SettingsPanel` with `graphic: true`, input contract unchanged): toggle = switch (Kit 2.0: 58 × 32 pill, Track off, SwitchOn on, white thumb) beside the written On/Off; bounded number = slider (revised by Nick 11 Dec 2026 after UX-02 approval, replacing the graphical stepper): 320 px Track-coloured track 8 high, SwitchOn fill to the value, 22 px white thumb (Kit 2.0; was Divider/TextSecondary/20 in 0.76.5), and the value with its unit as text beside it, no chevrons; left/right step it directly by the setting's own increment, holding repeats (0.4 s, then every 0.11 s), up/down keep navigating, the mouse clicks or drags the track (snapped to the same increments, `Setting.AtFraction`), no separate adjustment mode; disabled = whole slider dimmed plus `Locked: reason`; X resets it like any row; unbounded numbers keep `‹ value ›`; enumerated choices stay steppers and Booleans stay switches; short choice = `‹ value ›`; long choice = `‹ value ›` with A opening the list; route = `value ›`; advanced group expander = `Show n ›`; action = a Divider chip with the action word; a second line under the label carries `● Unsaved` (Warning), `Locked: reason` or context. Accent stays focus/primary only. Blue (SwitchOn) is used for switch and slider fill since Kit 2.0, never for focus or team identity on controls. Persistent lists restore selection by stable item ID and preserve scroll on rebuild. Modal: title, optional summary, body, footer actions; clear cancel and confirmation; isolate underlying input. Empty states must explain what happened and offer an appropriate action. No blank detail pane when data is absent.

### 6.3 Footer and prompts

Use one shared prompt bar, anchored at the bottom and adapted to the active screen. Render actual bindings with glyph + short verb, e.g. A Select, X Loadout, Y Spawn points, View Presets, B Back. Hide irrelevant prompts. Do not display controller prompts on noninteractive loading screens. Mouse/keyboard gets keycaps based on actual bindings. Primary button may include its glyph; don't duplicate the same action in the footer unless needed for discoverability. Footer labels use sentence case.

## 7. Controller glyphs and graphics

### 7.1 Supplied packs: selected baseline

Both ZIPs include PNG and SVG artwork by Arks @Scissormarks. Their READMEs describe 480×480 PNG variants and matching SVGs (Xbox: 228 inputs; PS4: 113 inputs). The sampled asset contact sheets confirm monochrome variants. Use the Xbox and PS4 monochrome styles throughout, not colored ABXY or colored PlayStation symbols. Suggested initial file choices below are real archive basenames; the exact normal/pressed variant pairing is a proposed convention and should be verified in game.

| Semantic input | Xbox PNG basename | PS4 PNG basename |
|---|---|---|
| South / confirm (default) | `button_xbox_digital_a_8.png` | `Button - PS Cross White 1.png` |
| East / back (default) | `button_xbox_digital_b_8.png` | `Button - PS Circle White 1.png` |
| West / secondary | `button_xbox_digital_x_8.png` | `Button - PS Square White 1.png` |
| North / tertiary | `button_xbox_digital_y_8.png` | `Button - PS Triangle White 1.png` |
| Menu / primary action | `button_xbox_digital_menu_1.png` | `Button - PS Options.png` |
| View / context menu | `button_xbox_digital_view_1.png` | `Button - PS Share.png` (only if mapped to Share) |

Xbox ABXY files are in `Digital Buttons/ABXY`, Menu/View in `Digital Buttons/System`; PS4 face buttons are in `Main Buttons`, Options/Share in `Other Inputs`. Use matching monochrome shoulder, trigger, stick and D-pad assets from the relevant folders. Xbox `_8` is a simple dark face with white letter and rim; PS4 `White 1` matches that visual language. Avoid Xbox legacy START/BACK artwork on an Xbox Series pad. Never substitute Share for a touchpad press unless the binding actually matches.

### 7.2 Rendering and integration

Keep original SVGs as source assets if the license permits; use exported PNG sprites or an existing supported SVG pipeline at runtime. Normalize visible bounds, not just transparent 480×480 canvas sizes. Preserve aspect ratio; shoulder/trigger glyphs may be wider than face buttons. Use alpha-aware import, predictable filtering and sufficient resolution for UI scale. Do not tint complete multi-tone sprites orange or black; use a separately authored high-contrast variant when needed on a primary button. The Menu icon is three horizontal lines, not the literal word START. For hold actions add a short Hold label and progress ring if useful; do not use color alone.

One semantic glyph resolver maps the actual binding, controller family and input device to a sprite. All menus, HUD prompts, vehicle hints, wheels, tutorials and layout diagrams consume it. Device switching must update artwork without rebuilding or losing focus. Unknown devices use a neutral text fallback. Use existing SDL2/controller identification and verify PlayStation behavior instead of assuming it works.

### 7.3 Asset recommendations

| Asset family | Recommendation | Priority |
|---|---|---|
| UI action icons | Small original or consistently licensed 24×24 outline set: gear, back, search, filter, star, add, remove, duplicate, reorder, check, lock, warning, refresh, play, save, edit, folder | High |
| Tactical symbols | Original filled circles with objective letters; contested ring, selected ring, spawn eligibility, squad, infantry, vehicle class silhouettes | High |
| Equipment previews | Existing Ravenfield weapon sprites, transparent neutral backing; vehicle and skin thumbnails with consistent crop and lighting where possible | High |
| Controller layouts | Consistent Xbox and PlayStation diagrams with callouts using the same glyph resolver; original schematic or appropriately licensed art | Medium |
| Brand | Compact Reloaded wordmark, monochrome mark and small version label; reserve detailed splash art for startup | Medium |
| Destination artwork | Actual game screenshots or owner-created gameplay compositions for Instant Action, Map Lists; no generic photorealistic military stock | Medium |
| Empty/loading graphics | Neutral image placeholder, missing-content icon, simple indeterminate loader | High |
| Audio | Optional short soft navigation, confirm, cancel and error cues; independent volume, no audio spam on scrolling | Later |

Use one outline icon family (roughly 2 px stroke on a 24 px grid, consistent caps); tactical map symbols can use solid silhouettes for distance readability. Avoid mixing emoji, font symbols, pixel art and unrelated icon packs. Keep existing game art where permitted; use original vector graphics for new symbols. Do not fetch random graphics and assume redistribution rights.

**Tactical graphics (Lucide Tactical 2.0, Nick 15 Dec 2026).** Domain symbols come from Nick's Lucide Tactical 2.0 library (assets/tactical, rendered by tools/gen_tactical.py, loaded as `tactical.<name>` through `Icons`); general interface icons stay Lucide 1.90.0 (7.5) and controller glyphs stay in `Glyphs`. Stable Reloaded ids (`loadout.*`, `vehicle.*`) resolve to library art in `TacticalArt`. Uses: preset role icons, vehicle category icons (deploy, vehicle browser; Tier 2 silhouettes when a vehicle has no rendered picture), squad and tactical-map order icons (`command-*`), aircraft/binocular markers (waypoint, NATO friendly unit frame; tagged enemies see below), the Spec Ops objective marker (`map-objective-primary`, tracked = Accent, pending = TextPrimary; replaces the placeholder diamond), and vehicle weapon reticles (gun, rocket, missile, bomb; a separate zoomed drawing; lock acquiring/locked markers) drawn 1:1 at 1080p over their own backing (black, 55 %). Markers over the world always draw the library backing first. The corner/big map keeps its top-down heading silhouettes (the library's vehicle icons are side views and can't show heading). Art is pure white, tinted with tokens; no team colours or states are baked in.

**Tagged enemies (Nick 26 Dec 2026, after Sniper Elite 4 and 5).** Icon only, never text or distance. Soldier = filled downward triangle (`marker-enemy`) above the head; vehicle, aircraft, boat and turret = its type icon above the roof; drone = `marker-drone`; mine = `map-danger-zone` (marked by itself once you or a squadmate notice it, within 80 m and never as an arrow at the screen edge; tagged with binoculars, at any distance). Color = alert status: TextPrimary unaware (or nobody aboard), Accent on alert or looking, Danger fighting; a vehicle takes its most alert crew member, neutral vehicles TeamNeutral, drones and mines always Danger. Accent rather than Warning because Warning is unreadable at this size over sand and dry grass; this is Accent's only use besides focus, primary and the tracked objective. `Markers.LookOf` gives icon and color for any enemy; use it wherever an enemy is drawn.

**On-foot crosshair (Nick 31 Dec 2026).** Reticle color (default white, never Accent or Danger: those belong to the spotting indicators), dark edge. At 1080p: strokes 3 px, dot 4 px, edge 1 px, all within 176 px of the middle. Shape by weapon type (four lines, ring, corners, dot), opening = where shots can land. Hidden while sprinting and aiming. Numbers in `CrosshairModel`, pictures in docs/crosshair/.

**Turret marks (Nick 2 Jan 2027: "the War Thunder type reticles where one follows the turret", in the current style).** Third person, every turret you turn by looking (tanks, mounted guns, door guns with War Thunder controls), zoomed or not, whatever "Vehicle reticle when not zoomed" says. Strokes, dot, dark edge and color of the on-foot crosshair. Where you look: four lines and a dot in the middle of the screen, the distance under them. Where the gun points: a ring (radius 24) with gaps that follows the turret; it closes when the gun is there. While loading it goes dim and fills clockwise. Rockets and missiles: the launcher's corners in place of the ring. Gun out of the picture: a small arrow beside the lines (58 from the middle, white; the spotting arrows are larger, colored and at 200). Aircraft keep the Lucide Tactical reticles. Numbers in `TurretSightModel`, pictures in docs/turret-marks/.

**First person in vehicles (Nick 2 Jan 2027: "redo the first person views to match the reloaded style"; pictures in docs/vehicle-sights/ of the project files).** One mark language with third person: four lines and a dot, a ring that fills while loading, corners for rockets and missiles, white with a dark edge; amber only for the one mark that moves, where the shell lands at the measured distance.
- Gunner: every vehicle has a sight of its own (`SightStyle`), the Abrams a wide window with an old tube screen (fine lines, green tint, slight curve; strength is a setting), the Stryker a flat screen, all others a round eyepiece. "It just needs to be subtle, not like reducing your viewing area to show off the tank internals": windows fill about 90 % of the screen, round ones its whole height, and the turret around them is dark and quiet (`docs/design/vehicle-sights/finish.py`). Aiming steps through the zooms; words keep clear of the HUD's compass and panels, and the gun's name and the small hull drawing show only when the HUD is off.
  - The M163's gunner sits in the open: no eyepiece around the view (`SightStyle.Open`), four short white lines where the barrels point and one amber mark that leads by itself, a dot in a ring of six diamonds.
- Helicopter pilot (Nick, 2 Jan 2027): each helicopter shows what the real one shows, and no more (`PilotLooks`). One mark where the weapon hits, nothing else over the panel. Ammunition and flares only while the HUD is off.
  - Huey: no display; white mark. LT: the sight on the roof comes down first, then the view goes 2.5X into it; inside its glass only the lit reticle as in Digital Combat Simulator (Nick, 2 Jan 2027; red was wrong): ring of 50 mil, four T, small ring of 10 mil, `PilotLooks.Pale`, where the shots go.
  - Little Bird: mark, flight path circle and level in the pale orange of the Huey's sight (`PilotLooks.Ink`, Nick, 2 Jan 2027). Black Hawk: the same in white without a mark (its pilot fires nothing).
  - SuperCobra and Apache: on the head-up display's glass (`HeliSpec.HudGlass`), cut at the edge: reticle, flight path, heading, height, distance, in `PilotLooks.Green`.
  - Mi-24: on its gun sight's glass, as in Digital Combat Simulator: amber grid (two rings, ticked cross lines), cross with a gap and a distance arc that is thick where the weapon reaches well, `PilotLooks.Amber`. No flight data.
  - All of them (Nick, 2 Jan 2027: more contrast, a subtle glow on everything, no weak symbols): every line goes through `HudLight` (dark edge, glow, line; never under two pixels at 720 lines), words through `GlowText`, the glass is tinted (`PilotLooks.Glass`), marks have a least size on the screen. New symbols use these, no lines of their own.
  - The real Apache has an eyepiece instead; Nick chose the glass (2 Jan 2027).
  - The game's own helicopters: horizon and ten degree marks, lines at the nose, flight path circle, drift line below 8 m/s, speed, height and climb over the view.
- LT zooms in every first person seat. Seats whose weapon brings no zoom (helicopter pilots and copilots) get 2X from `SeatZoom`.
- Open guns: the on-foot crosshair where the barrel points, nothing while you look over the real sights.
- These are things in the world, like scopes, so their screens have colors of their own (`VehicleSightModel`), not interface tokens.

**Spotting indicators (Nick 30 Dec 2026: our own instead of the game's, cameras told apart from enemies).** Shape says who, color says how far: Accent while noticing (the same step as an amber tag), Danger once seen. Round the crosshair (radius 200) an arc points at the watcher and fills from its middle to both ends: soldier or crew = a curved arrow with a point; camera or sentry gun = five segments between end brackets with an upright icon in a badge (34, radius 6: too small for the control radius). Above the watcher: the enemy triangle filling from its tip, or the badge with a bar under it (a vehicle shows its type icon). No text. `SpotModel` has the sizes, `SpotIndicators.Watch` takes reports from our own maps.

### 7.4 Attribution and licensing

The supplied READMEs request attribution as **UI Elements — Mikkel Julian 'Arks' Petersen (Arks @Scissormarks)** and identify `https://arks.itch.io`, `https://arks.itch.io/xbox-buttons`, `https://arks.itch.io/ps4-buttons`. Xbox and PlayStation trademark notices are included in the respective READMEs. Preserve these notices in the asset credits. The READMEs do not establish a complete redistribution license; verify the purchase/license terms before committing raw premium files to a public repository, redistributing source art or shipping a release. This document does not include copies of premium glyphs. Record source, author, version, license, modifications and attribution for each external asset.

## 8. Screen patterns

### 8.1 Frontend and match configuration

(Superseded by Milestone 01, 9 Dec 2026: the shell is PLAY / MODS / SETTINGS, Instant Action is MATCH / ARMIES & MUTATORS, and the Match screen is Battlefield | Match Settings | Match Queue; see section 8.6.) Previously: Retain Home / Play / Content / Settings shell; direct routes reuse existing screens. Home emphasizes Quick Play, recent/favorite content and map lists; management shortcuts remain secondary. Play uses consistent route cards with meaningful game art and fallbacks. Content and map browser share filters, grids and details pane; prevent excessive gaps by adjusting columns. Instant Action uses map preview, grouped settings, contextual actions and same footer. Map Lists use persistent rows, list defaults and per-map override indicators; don't change saved defaults silently. Team editor uses team color as a small identifier, not full-page fill. Settings uses one interface from both frontend and pause; retain meaningful previews and explain unavailable settings. Legacy screens should be adapted gradually and identified as compatibility fallbacks when unavoidable.

### 8.2 Deployment — initial reference implementation

Three columns: approximately 25% loadout, 48% battlefield, 27% locations, excluding gutters. At 1080p use roughly 48–56 px inset and 32 px gaps (8.4.3). Title and match subtitle top left, mode tabs where implemented, compact match status top right. Full-screen Background with no gradients. Loadout cards: thumbnail backing, small slot label above bold weapon name, large gear occupancy stated explicitly, grenade/binocular side-by-side, presets anchored near bottom of left column. Actual map imagery remains central and aspect-correct. Map legend and objective markers share team tokens; marker letters dark on default colors; ownership fill retained, green check badge on the confirmed point, Accent ring for focus. Do not draw a generic grid over the actual map just because the wireframe uses a placeholder.

Location rows show `B · Farm` (actual name), neutral background, short contextual pills. Selected row uses the Selected state (SelectedSurface, green outline, check) and focus the Accent ring (6.1.1); unavailable rows use InteractiveDisabled and muted names, with readable reason. Selected-location panel immediately follows the list (use a bounded scroll region if long), not anchored far away. Distinguish selected spawn from controller focus per 6.1.1: both may be visible at once. Show real vehicles and status only. Bottom-right primary action is compact `[Menu glyph] DEPLOY AT B`, not the full location name. Preserve voluntary respawn confirmation and game-specific restrictions. Footer uses actual control mapping. Deployment/Battle Plan tabs reuse standard tab pattern and retain functionality.

### 8.3 Loadout presets and equipment pickers

Use two-column list and slot-by-slot detail preview for presets. Global by default, optional army/config association if stable identity exists; compatibility is validated dynamically against team rules and installed content. Show in use, restricted and missing states distinctly. Preserve original saved preset when resolving missing items; confirm before applying incomplete presets. For equipment browsers, reuse grid, details and filtering components where practical; preview/focus must never equip an item. Distinguish equipped from highlighted. Provide meaningful missing-art placeholders. Large equipment explicitly shows occupied slots. No misleading weapon statistics.

### 8.4 Pause, HUD and tactical interface

Pause sidebar: dark opaque panel, restrained scene scrim, consistent icons, one Settings route. Match context and map list progress can be displayed unobtrusively. HUD should use small dark translucent panels, clear numbers, limited chrome, stable anchors and minimal animation. Health/ammo/equipment are visually prioritized; objective/score panels adapt to actual game mode. Vehicle HUD adds only reliable instrument data and falls back gracefully for custom content. Use same markers for tactical and deploy maps; radial wheels use neutral segments and amber selection, readable labels, clear cancel center. Radial wheels (approved 2026-12-08, boards Wheel R1-R3): an open-center thin ring (inner radius 72% of outer; weapon wheel 65% so the ammo line fits), charcoal Surface segments at about 80% opacity with a small gap, off-white labels, the highlighted segment outlined in Accent (no fill), no filled center and no text over the aim point; title and the highlighted item's one-line description above the ring, instructions in the prompt bar. Sizes at 1080p: squad 260, weapon 260, seat 220, tactical map order wheel 105. A world-targeted order shows a ground ring with "order · distance" in the open center, locked when the wheel opens; no valid ground = dashed Danger ring with a cross. Do not force conversion from IMGUI to uGUI if the existing rendering approach performs better; share visual tokens regardless. HUD presets, opacity and scale should use unified settings. Hide irrelevant widgets on death, deploy, pause or cinematic transitions.

#### 8.4.1 HUD hierarchy (approved by Nick 2026-12-09, gameplay UI refinement)

Rule: if information does not help an immediate decision, it is not shown permanently.

| Level | When it shows | Examples |
|---|---|---|
| Essential | Always | Player or vehicle health, ammo of a real weapon, current objective |
| Contextual | While it applies to the current seat or situation | Weapon panel only in seats with a real weapon (never for a horn), countermeasures only when the vehicle has them and you drive, seat dots |
| Event-driven | Briefly when it changes (about 2 s), or while it matters | Gear (also while low), airbrake while on, auto-hover, radio comms, hit marker |
| Warning | Always while active, in every HUD mode | Missile lock, locking on, critical health |
| Optional | Behind a setting (Vehicle HUD: Detailed) | Speed, altitude, climb; ground vehicles get speed only |
| On demand | When the player asks | Tactical map, Controls reference, scoreboard |

What a seat shows comes from one shared capability source (SeatCaps, v0.67.0), never from vehicle or weapon names.

#### 8.4.2 Worn housings (approved by Nick 2026-12-27, "Rugged housings")

The main HUD panels are small worn devices, like the Spec Ops PDA: painted metal, rubber corners, screws, a title stamped into the band, dark glass inside.

- Housings: Mission, Field comms, Squad with your health (or the vehicle's) under it, Weapon with its slots (in vehicles the countermeasures, gear, airbrake and hover over it). Strips, without a title: compass with the score row, flight readouts.
- Plain panels stay plain: prompts, warnings, capture progress, notifications, world markers. Menus: 8.4.3. A short message has no device.
- Code: `HudHousing` and `HudCell` (HudFrame.cs), sizes in `HudFrameModel`, pictures from `tools/gen_hud.py`. The picture is cut, never stretched. No panel draws its own metal.
- The glass is Background at the HUD opacity setting; the housing itself is always solid. Text never sits on the metal, except the title, button hints and lamp of the band.
- Rows are 46 high: icon, bold name (Secondary), one grey line (SmallStatus), a 3 unit bar where there is something to measure.
- A lamp only lights for something that is on: green = a radio line on the air, amber = a squadmate badly hurt.
- Squad and health share one housing. It takes its size from the Health setting (Squad's when Health is hidden); each part keeps its own opacity. When the squad goes quiet its part closes and your health stays.
- Titles in the band are the title font at SmallStatus, an exception to "title font from Heading up".
- Reference: `docs/design/references/hud-rugged.png` (rendered from the mod's own code in a Unity player, over game screenshots).

#### 8.4.3 Worn housings in the menus (approved by Nick 2026-12-27, "Yes that looks great")

- The page header (title, line under it, tabs) sits in a strip. Every column, panel, window and pop-up has a housing round it: `KitHousing.Round`. With a title in the band only where the panel has no heading of its own.
- The metal lies outside the panel's rect (13 units, 25 above a titled one), in the gaps. So neighbours are at least `columnGap` (32) apart and nothing inside moves. Screens never draw or offset metal themselves.
- A panel that is itself one control uses `KitHousing.Card`: the focus outline goes round the metal. A picture card uses `KitHousing.Inside`.
- The glass is Background at the `menuGlass` opacity. List rows lie on it with a hairline between them and no fill; the highlighted row gets the InteractiveSelected fill and the Accent outline. Rows with a state of their own (on, off, selected) keep it.
- Footer prompts, footer buttons and controls inside a panel stay plain. No line above the footer.
- Pause menu: one housing as tall as its list, icons on the entries, and beside it Mission (objectives), Squad and This mission (time, your kills, your deaths) in the HUD's own cells. They show nothing the HUD doesn't, and give way to CONTROLS and CAMERA.
- Main menu: Quick Play is a strip with the map's picture, what will be played and how that match last ended.
- Settings: each category shows how many of its settings differ from default; the description names the default and the range.
- Panels larger than the drawn picture repeat its edges, every other one mirrored (`HudFrameModel.Cut`).
- Reference: `docs/design/references/menus-rugged.png` (rendered from the mod's own code).

#### 8.4.4 Service Record (approved by Nick 2026-12-27, "Yeah that looks good")

- Replaces the Campaign card on PLAY; the mod's menus no longer lead to the campaign screens.
- Card: artwork only, built as the Instant Action card (Nick 27 Dec: "I don't need to see the stats from the card"). Dog tags on a personnel file (`art/service-record.jpg`). The numbers are on the screen.
- Screen: Totals and Favorites, Matches, This match. LB/RB filters by mode when more than one was played. View or right-click: remove a match, start over.
- The match list is minimal on purpose: result mark, map, mode, when. No pictures, no numbers and no hairlines (`KitDepth.NoLine`, only here). Everything else belongs in This match.
- Only what the game reported is shown: no line for an unknown time, objectives or weapon.
- References: `docs/design/references/service-record-card.png` (card) and `service-record.png` (screen; its card is the old one) (rendered from the mod's own code, made-up matches).

#### 8.4.5 Splash and loading screens (approved by Nick 2026-12-27, "Yes that looks great let's do it")

- Art style: scenes rendered from the game's own low-poly models, dark and cool with one warm light. Splash = night raid with the title top left in the title font. Instant Action card = dusk assault (since 2 Jan 2027 with our own soldiers and vehicles only). Custom content = hangar.
- Variety (Nick 27 Dec: "so that it's not always the same"): 10 splash pictures (`assets/splash/`) and 10 for custom content (`assets/art/loading-*`). One at random every start, never the last one again (`CustomArt.PickNext`). A new picture only needs its file in that folder: splash 1920 x 1080 with the title top left, loading 1920 x 800 without text.
- Both loading screens share one worn strip (`LoadingBand`): what is loading, the percentage, a 6 px Accent bar, facts below. The version line stays plain under it.
- Custom content: header strip as on Home, the picture in a housing, the strip. The picture changes every five seconds, the new one fading in over the last for a second (`pictureMs`, `pictureFadeMs`, `PictureCycle`; Nick 28 Dec 2026: "should cycle through pictures smoothly (five seconds per picture)"). All ten show before one comes back. It stands still while problems lie over it, and the five seconds start when the intro video is gone. Long loading frames hold the fade, they never skip it. Menu animations off: it changes at once. Details and problems lie over the picture.
- Map: details housing left (name, mode, both armies with portraits, match facts, one control tip), map picture right in its own housing. The whole picture always shows, at most twice its own size, over a blurred copy of itself.
- Facts only say what the match says (`LoadingModel.Facts`). Spec Ops has no bot count or respawn row. Steps: Map, Battlefield, Deploy.
- References: `docs/design/references/loading-content.png` and `loading-map.png` (rendered from the mod's own code, made-up match data).

### 8.5 Match lifecycle

Loading: real map art and mode/configuration context, genuine progress or an indeterminate indicator. Death: compact reason/timer if reliable, fast access to deploy, no invented killer information. Victory/defeat: mode-aware result, reliable statistics, replay/edit/return actions and map list advancement. Maintain the same visual hierarchy and input prompts across transitions.

### 8.6 Frontend IA after Milestone 01 (v0.68, Nick 9 Dec 2026)

- Top tabs: PLAY (landing: Instant Action ~2/3, Service Record; QUIT and QUICK PLAY in the footer; B quits), MODS (installed mods directly, WORKSHOP and MAP EDITOR), SETTINGS.
- Instant Action tabs: MATCH and ARMIES & MUTATORS.
- Match: BATTLEFIELD (cover-cropped art, name, A change map, R3 favorite) | MATCH SETTINGS (scrolling rows, + ADD TO QUEUE) | MATCH QUEUE (numbered rows or a drawn empty state, Queue settings).
- One START (Nick 9 Dec): plays the queue when it has matches ("START (N)"), otherwise the match set up on the screen. Matches are added only with + ADD TO QUEUE. Armies & mutators lives on its own tab, not in Match Settings.
- The queue lives in memory for the game session. No load/save of lists on this screen (Nick 9 Dec: visual noise he won't use); older saved list files are left on disk.
- Editing a queued match or the queue defaults happens in place: EDITING MATCH N on a confirmed-selection (green) band, the row marked selected, footer CANCEL + SAVE CHANGES, and a Save / Discard / Keep editing guard on anything that would leave the edit. Not Accent.
- The shared map browser states its purpose ("For: Standalone match", "For: match N in the queue") and its confirm (SELECT MAP, REPLACE MAP). Cancel returns focus to the caller.
- Deviation from mock 05: the confirm button sits in the footer action row (as every KitScreen), not inside the details pane.

### 8.7 Simpler menus (approved by Nick 2 Jan 2027, "Build them as drawn")

Replaces the PLAY / MODS / SETTINGS tabs and the PLAY cards of 8.6, and the Quick Play strip and the two card pictures of 8.4.
Drawings: project files `docs/ux/menus-2027/`.

- Home (`HomeScreen`): a list, no tabs. START MISSION (the last mission with its choices, else the first), MISSIONS, CO-OP (only with the co-op mod), ARMORY, SERVICE RECORD, SETTINGS, QUIT. The squad stands in the middle, the next mission on the right.
- Missions (`MissionsScreen`): our missions as picture cards, the drawn map, goals and choices, START MISSION. The game's and Workshop maps are behind the one line "Other maps", which opens the Match screen of 8.6.
- Get Ready (`GetReady.cs`): SQUAD and MAP tabs with one header and the accent DEPLOY at the same place. The deploy screen has the header strip of every other page now (all modes); the time and progress block waits until the mission runs.
- Picture cards in a list switch `KitDepth.Row` off, so an unselected card keeps its fill.
- Mods, Workshop and the map editor are opened from Settings > Support (`ModsTab`), not during a match.
- No original game screens for resolution, window mode, key bindings and saving: they are Settings pages and our own dialogs.
- Different from the drawings for now: the armory's weapons tab is the loadout screen of the mission (name and facts above the weapon, category pictures above the list) instead of a third layout; squad rules are one row in Settings > Gameplay that opens their list. Kept on purpose: "Support details" below Support says what the choice brings and opens the single rules; an own mix reads Custom.
- Armory (`Armory.cs`): WEAPONS and SQUAD from the main menu, VEHICLES when its screen joins (`Armory.Add`). The same screens as before a mission, in a page titled ARMORY: LB/RB change the tab, LT/RT the weapon category, B goes back to Home; no deploy. What you choose is saved at once where the next mission reads it. Not offered in a co-op session.
- Mutators (`MutatorsScreen`): switches on the left, the highlighted one's text and settings on the right, all changed at once. Right goes to the settings, B comes back. The ones that are on stand first when the screen opens and nothing moves while you switch. A search field only with more than eight of them. Replaces the pills, filters and settings page of the UX-03d manager.
- Difficulty and Support (`MissionSetup`, `MissionRules`): only for our own missions, Standard unless chosen. Relaxed, Standard, Brutal set `OwnMaps.Level`, which the map's plugin reads (guards, reinforcements, countdown, cameras), and the enemy's skill. None, Standard, Full write the fire support, drone and vehicle drop rules.

## 9. Interaction and motion

A confirm/select; B back/cancel; LB/RB major tabs; LT/RT secondary categories when used; View contextual actions; Menu screen primary action only when valid. X/Y are contextual but should be consistent within comparable screens. D-pad/left stick navigate; right stick scrolls where appropriate. Explicit navigation regions separate adjustment from spatial navigation (UX-01); simple values change directly. Restore original focus on return; no input leakage into hidden vanilla canvases; auto-scroll focused item into view. Destructive actions require appropriate confirmation. Show actual bindings, not assumed labels.

Motion (approved 27 December 2026, values in `motion`; easing: fast first, then settling):

| What | Motion |
|---|---|
| Focus outline | Slides from the last item to the new one in 120 ms (`MenuNav.Slide`) |
| Highlighted control | Rises 3 px with a deeper shadow; its picture grows 3.5% (`KitMotion`). Panels only deepen their shadow |
| Press | Down for 60 ms. The action runs at once and never waits |
| Page | Slides 28 px from the side of its tab and fades in, 200 ms; opened pages come from the right, going back from the left |
| Window | Grows from 96% and fades in, 140 ms |
| Whole screen (splash, loading, menu, deploy, back to the menu) | The old screen fades to dark in 250 ms, then the change is made, then the new one fades in over 400 ms (`Blackout.Through`, `CoverFade`; Nick, 27 December 2026: "There also needs to be a smooth transition"). Long loading frames don't use the fade up, and a screen is uncovered only once frames are smooth again (at most 0.6 s) |
| In a match | Only a value that just changed moves, at most 0.7 s: lost health drains in red, the health number flashes, the ammo count ticks, a completed objective lights up once (`HudMotion`, `Objectives.TickFlash`) |

Input works from the first frame of every transition, except while the whole screen changes. A co-op session cuts to the loading screen at once, because the other player's game follows. No looping or pulsing widgets. The Menu animations setting (`Interface.MenuAnimations`) turns all of it off, in the menus and in a match; windows then only dim. Gameplay feedback never blocks aim or navigation.

## 10. Implementation and migration guidance

- Audit existing `Theme.cs`, KitScreen, KitList, SettingsPanel, MapGrid, glyph handling and current HUD renderers before changing code. Names come from historical documentation; verify current paths/interfaces.
- Centralize semantic tokens and metrics. Keep game-state data/adapters separate from presentation. Shared primitives should be consumed by both Kit and legacy adapters where practical; do not create a new framework merely for visual parity.
- Adopt deploy as pilot; compare with approved reference, then migrate menu shell, cards, buttons, settings, prompts, pickers, pause, tactical HUD and legacy adapters incrementally. Preserve user settings and functionality. Avoid sweeping recolor without checking all affected screens.
- Proposed repository structure (adapt to existing conventions): `docs/UI_DESIGN_SYSTEM.md`, `docs/ui-design-tokens.json`, `docs/design/references/`, `docs/design/ASSET_CREDITS.md`, existing runtime theme and glyph registry. JSON is a companion design reference, not automatically a runtime dependency.
- Add a developer-only component gallery or screenshot fixture with all states, themes, glyph families, long labels and missing art; keep off by default in releases.

## 11. Acceptance and visual regression checklist

Before calling a screen complete:

- [ ] Compare a screenshot at matching aspect ratio with its approved reference; inspect solid interior pixels for unexpected tint or alpha.
- [ ] All UI colors use semantic tokens; no gradients beyond the shared shading (1.3), no hardcoded pure red/blue, or brown focus fills.
- [ ] Text hierarchy, padding, card density, marker sizing and footer alignment match component rules.
- [ ] Default, hover, focus, selected, pressed, disabled, equipped, missing and error states are visually distinct.
- [ ] Actual game art is preserved; aspect ratios correct; missing art has fallback.
- [ ] All controller glyphs are monochrome and correspond to real bindings; keyboard/mouse variants work.
- [ ] Pad-only workflow, focus restore, scrolling, modal input isolation, back and primary actions work.
- [ ] Long names, empty and large lists, missing mod content and custom team colors handled.
- [ ] 720p/1080p, 16:10, ultrawide and larger text/HUD scale tested or explicitly marked untested.
- [ ] HUD readable over bright and dark terrain; no redundant vanilla overlay or gameplay input blocked.
- [ ] No regression to actual game logic, loadout rules, map lists, settings persistence or input.
- [ ] Differences from reference documented as approved, necessary or outstanding; compile status is not in-game verification.

## 12. Open design decisions

Owner approval needed: final palette migration scope (deploy first recommended), glyph variant pairing for pressed/hold states, asset redistribution rights, brand wordmark, exact UI scaling range, accessibility options, and how aggressively to modernize legacy HUD/menus. All sizes and non-sampled tokens are initial design recommendations. The current source and newest runtime build were not inspected; reconcile this document against actual architecture before implementation.

## 13. Handoff instruction for coding agents

Read this specification and the approved reference before editing UI. Treat its tokens and component rules as constraints, not inspiration. Inspect existing shared components before adding new ones. If a reference cannot be faithfully reproduced due to Unity/game limitations, report the concrete limitation and proposed compromise. Implement in small testable steps; capture screenshots, compare against the reference, report deviations and distinguish implemented/built/tested. Do not introduce unrelated gameplay changes in a visual pass. Update this document and companion tokens only after design changes are approved.

