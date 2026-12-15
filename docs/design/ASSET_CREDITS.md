# Asset credits and redistribution

| Asset | Source | License | Redistribution | Where used |
|---|---|---|---|---|
| Xbox button prompts ("UI Elements") | Mikkel Julian 'Arks' Petersen, https://arks.itch.io/xbox-buttons | CC BY 4.0 (store page) | Allowed with credit | assets/glyphs/xbox |
| PlayStation button prompts | Arks, https://arks.itch.io/ps4-buttons | CC BY 4.0 (store page) | Allowed with credit | assets/glyphs/ps |
| Controller line art | Gamepad Line Art Pack | CC0 1.0 (assets/pads/LICENSE.txt) | Allowed | Button layout page |
| HUD slot number keys (keyboard_N, keyboard_N_outline) | Kenney Input Prompts, https://kenney.nl/assets/input-prompts (supplied by Nick as SVG, rendered to 128 px PNG) | CC0 1.0 (Kenney asset page; identified by the pack's file names) | Allowed, credit optional | assets/slots |
| Radio portraits (control, command, overwatch, squad_blue, squad_red, pilot) | Made by Nick with ChatGPT image generation, supplied 2026-12-09 (6 PNGs, resized to 256 px JPG) | Nick's own (AI-generated for this mod) | Allowed (Nick confirmed 2026-12-09) | assets/portraits, Spec Ops radio comms |
| Splash (splash/reloaded.jpg) and PLAY card art (art/instant-action.jpg, art/campaign.jpg) | Nick's own artwork from his laptop's BepInEx/Reloaded/Images, made the default 2026-12-10 (PNG converted to JPG) | Nick's own (origin to confirm) | Allowed (Nick asked to ship it as default, 2026-12-10) | Startup splash, PLAY tab cards |
| Interface icons (49: 39 UI Kit 2.0 + 10 UX-05c wheel order and seat icons) | Lucide 1.90.0, https://github.com/lucide-icons/lucide tag 1.90.0 (commit a0a9aa6, 10 Dec 2026); SVGs in assets/icons/src, rendered to 128 px PNG by tools/gen_icons.py | ISC (Lucide Icons and Contributors) + MIT for Feather-derived icons (Cole Bemis); full text assets/icons/LICENSE, shipped as LUCIDE-LICENSE.txt | Allowed with the notice | assets/icons (registry icons.json: Reloaded ids -> upstream names; 3 renamed upstream: check-circle -> circle-check-big, alert-triangle -> triangle-exclamation-point, trash-2 -> trash) |
| Tactical icons: 16 loadout (preset identity) + 8 vehicle category (UX-04) | Drafts in Nick's Reloaded_Deployment_Proposal package (13 Dec 2026); SVG masters in assets/icons/src-reloaded, supplied 128 px PNGs recolored white for runtime tint | Nick's own (made for this project; origin to confirm) | Allowed (Nick supplied them for import, 13 Dec 2026) | assets/icons/loadout, assets/icons/vehicle (ids loadout.* / vehicle.*, TacticalIcons) |

Rules:
- Commit only the individual sprites the mod uses, never a whole purchased pack.
- Every asset gets a row here and a line in `assets/CREDITS.txt` (shipped in the release zip).
- An asset with an unverified license is not added until the license is checked.
- Xbox, PlayStation and DualSense are trademarks of their owners; the mod is not affiliated with them.
