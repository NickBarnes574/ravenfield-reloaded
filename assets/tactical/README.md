# Lucide Tactical 2.0

Graphics library for Ravenfield: Reloaded. 136 assets in three tiers plus vehicle reticles, drawn as an extension of the Lucide icon set: flat, single-colour, white on transparent, tinted in the engine.

Open `Catalog.html` to browse and search everything. `Sheets/` has one preview image per collection.

## What is approved and what is not

- **38 assets are the ones you approved** in the proofs of concept. They are unchanged, with one exception: on `vehicle-attack-helicopter-large` the tail-rotor ring was 0.5 units wider than the canvas and was being clipped at the left edge, so its radius went from 9.5 to 8.
- **98 assets are new** in this release and you have not reviewed them. They follow the approved rules, but treat them as a first pass. The catalog and the manifest mark each asset `approved` or `new`.
- **7 of the Tier 1 icons are Lucide's own**, reused unmodified where Lucide already says the thing: Scout / recon (`binoculars`), Engineer (`wrench`), Attack (`swords`), Follow (`footprints`), Hold position (`hand`), Naval support (`anchor`), Danger zone (`triangle-alert`). See `LICENSE-Lucide.txt`.

## Contents

| Collection | Folder | Count | Canvas |
|---|---|---|---|
| Tier 1 vehicle icons | `SVG/tier1-icons/vehicles` | 17 | 24 × 24 |
| Tier 1 loadout and role icons | `SVG/tier1-icons/loadout` | 15 | 24 × 24 |
| Tier 1 tactical map and command icons | `SVG/tier1-icons/tactical` | 30 | 24 × 24 |
| Tier 2 vehicle silhouettes | `SVG/tier2-selection/vehicles` | 17 | 128 × 64 |
| Tier 2 weapons | `SVG/tier2-selection/weapons` | 11 | 96 × 32 |
| Tier 2 equipment | `SVG/tier2-selection/equipment` | 13 | 64 × 64 |
| Tier 3 menu graphics | `SVG/tier3-menu` | 23 (two layer files each) | 96 × 96 |
| Vehicle reticles and lock markers | `SVG/reticles` (+ `backing/`) | 10 | 128 × 128 |

169 SVG files and 599 PNG files. PNGs are in `PNG-128`, `PNG-256` and `PNG-512` with the same folder layout, plus `PNG-1024` for menu graphics. Each PNG fits its longest side to the folder's number.

| File | What it is |
|---|---|
| `Catalog.html` | Searchable catalog with collection and review filters, a tint picker and a light-background toggle |
| `Sheets/` | Eight preview sheets (PNG) and `Preview_Sheets.html` |
| `Style_Guide.html`, `Style_Guide.png` | Visual style guide |
| `manifest.json`, `manifest.csv` | Name, label, tier, category, folder, review status, source, canvas, use, file paths, PNG sizes, notes |
| `MIGRATION.md`, `migration.csv` | Where each of the 205 assets of the 1.x library went |
| `UNITY.md` | Import and implementation notes |
| `tools/` | The Python scripts that generate every file |

## Not verified

- **Nothing has been imported into Unity.** `UNITY.md` lists the SVG features to check.
- **Reticles have not been seen over Ravenfield footage.** The backdrops on the reticle sheet are flat scenes I drew.
- The new assets have only been checked by me, at their intended sizes and in the four tints.

## Decisions I made that you may want to change

- Friendly, enemy and unknown markers use the NATO frame shapes (rectangle, diamond, quatrefoil), and Infantry, Armor and Reconnaissance use the NATO unit symbols inside a rectangle.
- No per-platform reticle variants: the four weapon types read the same from any vehicle.
- "Deployable equipment" is drawn as sandbag cover with a marker flag.
- "Pilot" is drawn as pilot's wings; "Heavy weapons" as one large shell; "Downed teammate" as a pulse line in a ring.
- Weapon, Vehicle and Equipment Selection share one layout (the item between previous and next) and differ only in the item.

## Weaker drawings

`vehicle-quad-bike` (Tier 1) can read as a motorbike at 16 px. `role-support` at 16 px still reads as a box with a handle. `equipment-night-vision` is the most abstract of the equipment set. `weapon-pistol` has a blocky trigger guard.
