# Ravenfield: Reloaded — Frontend visual references

These are static 1920 × 1080 proposed UI mockups, not screenshots of an implemented feature. The visual tokens and Roboto typography follow the supplied UI_DESIGN_SYSTEM.md. The navigation direction intentionally supersedes that document's older Home / Play / Content / Settings hierarchy. The previews reuse the supplied Play artwork and map images cropped from existing game screenshots; controller glyphs are simplified monochrome stand-ins, to be replaced by the existing glyph registry in implementation. Example saved lists, mods, player names, counts and networking controls are illustrative.

## 01_frontend_consolidation — immediate next milestone

| Image | Intent |
|---|---|
| 01_play_landing | Play becomes the default landing tab; remove Home, Content and standalone Map Lists card. Instant Action and Campaign remain. The wider Instant Action card is a proposed layout choice. |
| 02_match_empty | One screen with Battlefield, Match Settings and Match Queue. No map metadata or recent shortcuts beneath the map. Start Match is primary. |
| 03_match_populated | Queue is visible alongside ordinary match setup. Start Queue is primary when populated; Start Match remains distinct. The current Glacier draft is not part of the queue unless explicitly added. |
| 04_match_edit | Reuse the map and settings columns to edit a queue entry; explicit Save Changes / Cancel. The editing entry is labeled separately from navigation focus. |
| 05_shared_map_browser | One browser reused across contexts; metadata, recent maps and favorites live here. Change title/context and primary action for adding/replacing maps. |
| 06_load_saved_list | Load a saved list into the working queue; warn before replacing unsaved edits. Do not silently overwrite a saved list. |
| 07_save_new_list | Explicitly save the working queue under a new name. Existing list management and explicit updates remain available through appropriate contextual actions. |
| 08_queue_settings | Session-level playback settings, separate from each match's settings. Preserve existing list defaults and overrides; reconcile exact semantics with the current implementation. |
| 09_mods_direct_manager | Open directly to installed mods, with Workshop and Map Editor utility actions; sample data only. Preserve real mod management functionality. |

Settings and Armies & Mutators are intentionally not redesigned. Before multiplayer exists, Instant Action opens directly into Match; do not add nonfunctional Co-op cards or tabs.

## 02_future_coop — deferred reference only

| Image | Intent |
|---|---|
| 10_select_play_mode | After Co-op becomes functional, Instant Action opens a two-card selection screen: Single Player / Co-op. Solo leads directly to Match with no Co-op tab. |
| 11_select_host_or_join | Co-op opens an equivalent Host Session / Join Session selection screen. |
| 12_host_lobby | Successful host creation opens the Co-op tab; persistent lobby and shared match setup. Player count, visibility, invites, join-in-progress and other controls are conceptual, not confirmed networking capabilities. |
| 13_host_match | Host can edit shared match configuration and queue. Active session visible in header. |
| 14_guest_match | Guest sees host configuration and queue read-only, with Ready Up and Leave Session controls. Actual permission and readiness rules need technical validation. |

Co-op feasibility, transport, join mechanism, player limits, content compatibility and synchronization must be established in the technical foundation milestone before production integration. These concepts show information architecture only.

## Cross-screen behavior

- A selects, B backs out; real controller bindings and monochrome asset glyphs should be used. Context-specific footer actions must follow actual focused element. Preserve controller and keyboard/mouse support.
- Queue entries and standalone draft have distinct editing state. Loading a saved list copies it into the working queue; saved files change only through explicit save/update actions. Start Match does not clear or append to the queue. Start Queue does not implicitly add the draft.
- Full-height map cards use a cover crop, never stretching; revert to a shorter landscape preview if the crop harms the content. No unnecessary filler below the art.
- Preserve map lists, presets, recent/favorites, mod compatibility, AAR and progression. Reuse existing shared components and settings; examples do not authorize removing existing functionality.
- Layout proportions, focus placement, and illustrative data are proposed visual choices; review at different resolutions and UI scales. No runtime behavior or source code was tested by these mockups.
