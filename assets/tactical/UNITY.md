# Unity implementation notes

**None of this has been tested in Unity.** I had no Unity editor or Ravenfield build to import into. The asset facts below (sizes, layers, SVG features) are checked against the files; the Unity settings are what I would start from, to be confirmed in your project.

## Which files to import

The PNG exports are the safe route: they need no extra package and behave like any other UI sprite. Use the SVGs if your project already has Unity's Vector Graphics package and you want resolution independence.

| Collection | Suggested import | Why |
|---|---|---|
| Tier 1 icons | `PNG-128` | Shown at 16 to 48 px; a 128 px source with mip maps covers that range on high-DPI screens |
| Tier 2 vehicles, weapons, equipment | `PNG-256` or `PNG-512` | Shown at 64 to 256 px wide |
| Tier 3 menu graphics | `PNG-512` or `PNG-1024`, the `-main` and `-tone` files | Shown at 64 to 512 px. `-preview` files are for reference only |
| Reticles | `PNG-128` | Shown 1:1; do not scale |

PNG sizes fit the longest side to the folder's number, so `PNG-256` weapons are 256 × 85 and vehicles 256 × 128. Exact sizes are in `manifest.json` and `manifest.csv`.

## Texture settings to start from

- Texture Type: Sprite (2D and UI). Sprite Mode: Single. Mesh Type: Full Rect.
- sRGB on, Alpha Is Transparency on.
- Compression: None for Tier 1 and reticles (compression artefacts show on thin white lines).
- Filter: Bilinear. Generate Mip Maps on for anything drawn smaller than its source; off for reticles.
- Reticles: no mip maps, no compression, and draw at exactly 128 × 128 screen pixels.

## Tinting

Every file is pure white (#FFFFFF) on transparent, so `Image.color` (or the sprite renderer colour) gives the final colour directly. Nothing is greyscale, so there is no multiply behaviour to account for. Team colours, hover and selection states are yours to apply; none are baked in.

## Menu graphics: two layers

Stack two `Image` components with identical RectTransforms: `name-tone` underneath, `name-main` on top. Tint the tone layer either with the same colour at about 42% alpha, or with a second colour at full alpha. Both files share one 96 × 96 canvas, so they register without offsets.

## Reticles

- The aim point is the exact centre of the 128 × 128 canvas (64, 64). Anchor and pivot at the centre, position (0, 0), no scaling.
- 128 is even, so the centre falls on a pixel boundary. That matches a 1920 × 1080 screen, whose centre is also a boundary. On a canvas with an odd pixel dimension the reticle will sit half a pixel off and blur; snap the RectTransform to whole pixels.
- Draw `name-backing` first in black at about 55% alpha, then the reticle in the runtime tint. The backing is the same geometry with a 5 px stroke.
- `reticle-lock-acquiring` and `reticle-lock-locked` are separate markers that code positions on the target. Position, scale, tracking and lock state are code, not art.
- Use the `-zoom` file when the camera is zoomed; they are different drawings, not scaled copies.
- Reticles were only checked against flat stand-in backdrops, not Ravenfield footage. Check them in game over sky, snow and sand before relying on the 55% backing value.

## If you import the SVGs

All files are standalone: no fonts, text, images, masks, clip paths, filters or external references. Stroke colour, width (2), round caps and round joins are set once on the root `<svg>` element and inherited, so an importer must honour inherited presentation attributes. Three features are worth checking in your importer:

| Feature | Files | Which |
|---|---|---|
| `fill-rule="evenodd"` (cut-outs in solid shapes) | 74 | All Tier 2 files, and the solid parts of menu graphics |
| `stroke-dasharray` (dashed routes, chains) | 8 | `menu-campaign-tone.svg`, `menu-cooperative-play-main.svg`, `menu-map-playlists-tone.svg`, `menu-map-selection-tone.svg`, `menu-missing-content-tone.svg`, `menu-mission-briefing-tone.svg`, `menu-no-results-tone.svg`, `menu-single-player-tone.svg` |
| `transform` on a group (rotation) | 2 | `menu-cooperative-play-main.svg`, `menu-cooperative-play-tone.svg` |

If any of these import wrongly, use the PNG for that file. Tier 1 icons and reticles use none of the three.

## Naming in code

Asset names are stable identifiers: lower-case words joined by hyphens, with a prefix for the kind (`vehicle-`, `role-`, `command-`, `map-`, `weapon-`, `equipment-`, `menu-`, `reticle-`). A Tier 2 vehicle is its Tier 1 name plus `-large`, so one lookup key can address both.
