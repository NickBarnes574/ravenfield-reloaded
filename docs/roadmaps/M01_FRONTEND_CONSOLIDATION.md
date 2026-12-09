# Claude handoff — Milestone 01: Frontend Consolidation

## Context and scope

Ravenfield: Reloaded is now ready for the Frontend Consolidation milestone. The original modernization, Gameplay & Presentation Polish and final gameplay refinement pass are no longer the focus. I am happy with the overall design direction and want to simplify the frontend based on how I actually use the game.

I've attached `ROADMAP.md` and `Reloaded_Frontend_Visuals.zip`. Read both, including the archive README, and inspect the individual mockups in `01_frontend_consolidation/`. These are the target design direction for this milestone. The `02_future_coop/` images are explicitly deferred references; do not implement the Co-op selection screens, host/join flow, lobby, networking, or even a nonfunctional Co-op tab now.

Use the current repository as the technical source of truth. The older design system's Home/Play/Content/Settings navigation is intentionally superseded by this frontend direction. Preserve the current approved styling, shared theme, monochrome glyph assets, settings, gameplay behavior and UI primitives. The mockups are not pixel-perfect hardcoded layouts, and sample data is illustrative only.

I want this to be a consolidation of existing functionality, not another broad rewrite. Before coding, audit the current version and routes, report what already exists, identify dependencies and persistence risks, and outline small implementation slices. Flag genuine design conflicts or irreversible migration choices for review. For ordinary implementation decisions, use the established patterns. Start work only on Milestone 01; do not advance to networking until I approve the milestone after playtesting.

## 1. Main navigation and Play landing (FE-02)

Reference: `01_play_landing.png`.

The current Home menu is rarely used, and the Content tab duplicates functionality available elsewhere. The standalone Map Lists Play card is no longer useful once the queue is integrated into Instant Action.

Change top-level navigation to:

- PLAY — default landing after startup.
- MODS — installed mod management, Workshop access and Map Editor access.
- SETTINGS — existing unified settings interface.

Remove the Home dashboard and Content hub as separate destinations. Remove the Map Lists Play card. Keep two Play cards: Instant Action and Campaign. Instant Action may be visually dominant (roughly two-thirds of the usable width) as in the mockup; use the existing custom artwork. Campaign continues to route to the existing campaign functionality. Do not redesign Campaign, Settings, or the existing army/team editor in this pass.

For now, selecting Instant Action opens the Match tab directly. Retain Quick Play as the existing fast, standalone solo launch using the real last-match configuration, without requiring Home. Keep access to an explicit Quit action or existing quit confirmation, and ensure B/Esc at the root behaves consistently. If Quick Play is also bound to the Menu button, its action must be context-aware; it must not accidentally launch during dialogs or editing. Handle a missing or invalid last match gracefully.

Audit all routes that previously returned to Home, opened Content, launched Map Lists, or used a Home shortcut. Redirect them to their natural new destinations. Preserve functionality and avoid orphaned screens. In particular, map favorites/recent history remain in the map browser, saved configurations in appropriate configuration menus, saved Map Lists in the queue interface, Workshop/Map Editor in Mods.

## 2. Consolidate Instant Action (FE-03)

References: `02_match_empty.png`, `03_match_populated.png`, `04_match_edit.png`.

Combine the current Match and Map Lists tabs into one Match screen. The new tabs in the current solo build are **MATCH** and **ARMIES & MUTATORS** only. The screen should be a unified session builder with three clearly defined columns:

- Left: Battlefield (approximately 32% of available content width).
- Center: Match Settings (approximately 35%).
- Right: Match Queue (approximately 33%).

Treat these ratios as starting points excluding gutters; adapt to the actual text and resolution. Keep the existing header, footer and tab styling. Do not make rows too small just to fit all settings on a single page. Scroll the relevant content region independently, while keeping important navigation and launch actions available.

### Battlefield

Remove the standalone metadata and Recently Played shortcuts below the selected map: source, suggested bots, vehicle categories, biome, setting, supported modes and recent-map buttons. Keep this information in the shared map browser where it is actually useful. Do not remove compatibility checks, map data, favorites or recent tracking behind the scenes. Suggested bot counts may inform existing automatic bot settings where supported.

Enlarge the map artwork vertically as illustrated. Use an aspect-preserving cover crop, never stretching. If cropping makes landscape thumbnails unrecognizable or loses important content, use a shorter preview and intentional empty space. Retain the map name, Change Map action and subtle favorite state/action if appropriate. Do not add other filler content. Use actual thumbnails and a graceful missing-art fallback.

### Match Settings

Reuse existing MatchSettings and settings components, or their current equivalents, instead of duplicating the rules. Retain existing settings, match presets and mode-specific settings, including settings only shown for appropriate game modes. Keep match configuration and army/mutator configuration connected. Retain the existing behavior of remembered settings and default game configurations. Do not silently change a preset or a queued entry when adjusting the draft.

Ensure long settings labels, values and Workshop names are readable. Group mode-specific options below general match settings; make the middle column scrollable if needed. Keep a clear Add to Queue action for the fully configured draft.

### Match Queue

The right column is always present, including an empty state. Show numbered entries with actual map preview/name and a compact summary of the effective mode/time/configuration where relevant. Keep rows concise, with a distinct active editing indicator separate from navigation focus. Handle long queues through scrolling; keep the queue count and management controls accessible.

The queue must retain the useful existing Map List functionality: add maps, add configured matches, edit per-entry settings, remove, reorder, load/save reusable lists, manage list defaults and applicable playback options. Reuse existing persistence and progression systems. Do not introduce a second map-rotation engine.

## 3. State and persistence contract (FE-04)

References: `04_match_edit.png`, `06_load_saved_list.png`, `07_save_new_list.png`, `08_queue_settings.png`.

The interface must explicitly distinguish these concepts:

- **Standalone match draft:** the map and settings currently being configured for a single match.
- **Working queue:** an ordered set of upcoming match entries for this session, including its own defaults and playback settings.
- **Saved Map List:** a reusable persisted rotation with defaults, per-entry overrides and supported playback settings.
- **Queue-entry edit:** temporary state for modifying one specific entry using the same Battlefield and Match Settings columns.

Use a stable entry identity so reordering, removal, duplicate map names and UI rebuilds do not lose focus or edit the wrong match. A repeated map is a valid separate queue entry.

### Adding, editing and launch behavior

- Add to Queue captures the current configured match's effective settings (including mode-specific settings and applicable config association). Later standalone draft changes must not retroactively alter it. Reuse existing default/override semantics where possible; preserve inheritance intentionally within a list, not through hidden references to the live draft.
- The shared browser's Add Maps action can add multiple maps using explicitly defined queue defaults. Make that context clear. If the current implementation cannot support both add paths without ambiguity, propose the minimal coherent behavior before changing it.
- Selecting a queue row opens an explicit **EDITING MATCH N** state and populates the left/center columns. Save Changes commits only that entry; Cancel discards edits and restores the previous standalone draft and focus. When editing, avoid accidental launching of the draft or queue; use a predictable Save/Cancel decision if leaving the screen or changing tabs would otherwise lose work. Mode changes must not reset navigation to another column.
- Reordering must preserve the selected entry's identity. Removing an entry restores sensible focus to a neighboring entry or the empty-state action. Use current controller interaction rules; suggested shortcuts are A Edit, X Remove, Y Move, View More only when relevant. Confirm destructive saved-list actions.
- **START MATCH** launches only the standalone draft, never appends it or clears the queue. With an empty queue it is the primary action.
- **START QUEUE (N)** launches exactly the queued entries (no implicit draft insertion). With a populated queue it is the primary action, while Start Match remains a separate available action. Disable or hide Start Queue when empty. In edit mode resolve edits before launch. Keep Menu shortcut behavior predictable and match the on-screen footer.

### Saved Map Lists and queue settings

Loading a saved list copies it to the working queue. It does not establish an autosave link to the original list. Warn before replacing unsaved queue changes. Provide explicit Save As / Update existing list actions, plus existing rename/delete management in a contextual dialog or equivalent; preserve existing names, order, defaults, overrides and playback settings. A saved list changes only when explicitly saved/updated (or explicitly renamed/deleted). Handle duplicate names and missing content gracefully. Do not silently overwrite a saved list or clear user data.

Maintain existing list defaults as an explicit concept. Preserve per-map override/reset behavior and any supported apply-to-all/promote-to-default behavior. Resolve effective values consistently when displaying, editing and launching. Do not make a saved list depend on future standalone draft changes. Existing legacy lists that inherit draft settings may need a migration; inspect actual version/formats and preserve their effective values where recoverable, back up files before writing, make migration idempotent, and report ambiguous cases instead of guessing. Do not replace existing serialization without a demonstrated need. Use stable content IDs where supported; handle missing maps/mods without silently substituting them.

Queue Settings should expose supported session-level options such as auto-advance, order/shuffle and repeat, independent of per-match settings. Preserve existing semantics, countdown and end-of-list behavior. Do not invent options just because they are illustrated. Prefer a working queue that remains available during the frontend session and after returning from matches; determine existing persistence behavior and avoid introducing unintended cross-launch state changes. Saved lists are persistent. Document the chosen working-queue lifetime.

## 4. Shared map browser (FE-05)

Reference: `05_shared_map_browser.png`.

Consolidate map browsing rather than maintaining independent map grids for each route. Reuse the existing browser, filters, metadata and artwork where practical. Adapt its context and confirm action for changing the standalone map, replacing the map of an edited queue entry, and adding maps to a queue. The browser should make the current purpose obvious.

Retain All, Favorites, Recent, Official, Custom and Scripted categories where supported, search, sort/filter, map details, and favorite toggling. Do not invent map metadata or compatibility. Show the selected/focused map clearly, with scroll-to-focus. A confirmed standalone replacement returns to the original Match context; a queue entry replacement affects only that entry; queue additions do not change the standalone map. Cancel restores the caller's previous context and focus without committing unintended edits. For batch addition, define confirm/cancel semantics clearly and show the count; do not assume a particular existing multiselect implementation.

Keep focus/category and scroll position predictable on returning; ensure the previously selected item is visible. Handle empty categories, missing maps, long names, large Workshop libraries and missing thumbnails. Avoid rebuilding expensive textures or all grid elements on each input if existing caching/reuse can help.

## 5. Mods and configuration management (FE-06)

Reference: `09_mods_direct_manager.png`.

The Mods tab should open directly into the installed-mod manager, not another collection of hub cards. Preserve actual enable/disable behavior, supported search/filter/sort, reload/restart requirements, and existing mod detail controls. Make Workshop and Map Editor accessible as secondary actions. Do not reproduce the mockup's fictitious mod names or counts; use real game data and expose external actions honestly.

Retain saved game configurations and army/mutator presets through Armies & Mutators, and match presets through Match where appropriate. Audit what Content's Saved Configs page actually manages before removing it; preserve each distinct management operation via a clear route. Keep the existing unified settings and controller bindings. If a vanilla fallback is still required, preserve it deliberately and block hidden screen input.

## 6. Match lifecycle (FE-07)

Reuse existing gameplay, deployment, radio communications, tactical map, pause, results, retry/replay and AAR systems. This is not another gameplay polish task. Audit all entry/exit paths so standalone matches, Quick Play and queued sessions still launch with their correct configuration, and return to the appropriate consolidated screen.

Preserve existing queue auto-advance, skip, repeat/shuffle, failure/retry and final-match handling where supported. Restart/retry the current match without unintended advancement; advance the queue once per accepted transition; distinguish ending a match from ending a queue. Returning to setup should preserve the working queue and not implicitly overwrite a saved list. Test what happens if a map or required mod becomes unavailable. Do not change game rules to fit the new presentation.

## 7. Interaction and visual standards

Follow the current approved UI design system and shared theme/glyph registry (use the actual repo versions; the archived specification describes Roboto, charcoal surfaces, amber accent, monochrome controller glyphs and distinct selected/focused states). Update the frontend screen-pattern section to document the newly approved hierarchy. Reuse shared Kit/KitScreen/KitList/SettingsPanel/MapGrid/MatchSettings or their successors where present; inspect rather than assuming historical names are current.

Use consistent spacing, typography, card sizes, column gutters and footer alignment. Primary action uses amber with a contrasting focus treatment (white/neutral outline if necessary); normal focus and persistent selected/edited states must remain distinguishable. Avoid redundant labels and decorative chrome. Make the entire relevant card interactive; do not create redundant nested focus targets. Bind prompts to actual actions and current input device, using the existing colorless assets. No placeholder glyphs in the implementation when real glyphs are available.

Controller requirements: LB/RB reliably cycle top-level or current-screen tabs; directional input navigates without accidentally editing unrelated values; mode/filter controls preserve context; focus moves naturally between columns and returns to the initiating element after modal/browser close. Modal screens own input, including mouse, controller and keyboard; hidden/underlying UI must not highlight or react. Do not let a UI rebuild reset focus to the top-left item. Support keyboard/mouse as first-class input and keep Back/cancel behavior consistent with existing pause bindings.

Validate 1920×1080 reference layout and available test resolutions/UI scales (e.g. 1280×720, 1280×800, 2560×1440, ultrawide). Use responsive anchors and independent scroll regions; do not stretch artwork, overlap footers or truncate essential controls. Actual manual coverage must be reported; target resolutions are not claims of verified support.

## 8. Implementation slices and deliverables

Please break this milestone into small, independently testable changes. Suggested order (adjust if the audit identifies dependencies):

1. FE-01 — baseline inventory, route/data audit, migration and rollback plan. Review the visuals and compare them to the current design system; identify any conflict needing my decision.
2. FE-02 / FE-06 — simplify Play/Mods/Settings shell and redirect routes while retaining existing functionality. Keep legacy routes internally if temporarily needed; remove dead routes only after replacements work.
3. FE-03 / FE-04 — establish shared draft/queue/edit state, safe saved-list semantics and three-column Match UI. Implement and test empty/populated/editing states, saved-list dialogs and queue settings. Isolate testable state and persistence logic from Unity UI code.
4. FE-05 — integrate the shared map browser into every relevant caller; preserve filters, favorites and history.
5. FE-07 — connect launch/return routes, regression-test, remove unused frontend code only after parity, update docs and changelog.

Do not implement all changes as a single unreviewable rewrite. Keep a known-good revision/build and backups of affected user data. Use existing project build/test/versioning conventions; no predetermined version number. Preserve current stable gameplay functionality. If an older architecture assumption is no longer true, adjust to actual code and explain the change.

For each slice, provide the version/revision, what changed, affected files/systems, automated test results, manual in-game verification results (if you actually performed them), remaining risks and a short manual test list for me. Clearly separate Implemented, Built, Automated-test verified and Manually verified in game; label untested items. Screenshots show visual appearance, not gameplay verification. Supply screenshots of the actual implemented frontend compared with the supplied references when possible.

## 9. Acceptance checklist

### Navigation and existing functionality

- [ ] Startup lands on Play. Play/Mods/Settings work; no redundant Home or Content destinations.
- [ ] Instant Action enters Match directly with only Match and Armies & Mutators tabs. Campaign, Settings, Mods, Workshop, Map Editor and Quit remain reachable.
- [ ] Quick Play works from the intended context and has a safe invalid/missing last-match state.
- [ ] Existing army/mutator configurations, presets, favorites, recent maps and list-management operations remain available; no data loss on upgrade.

### Match and queue

- [ ] Empty/populated queue layouts match the intended direction; map metadata/recent buttons removed only from Match.
- [ ] General and mode-specific settings behave correctly; long settings lists scroll.
- [ ] Add configured draft, add maps, edit/cancel/save entries, reorder and remove; duplicate map entries work independently.
- [ ] Changing a draft does not alter prior queue entries; editing one entry does not alter the standalone draft or other entries unexpectedly.
- [ ] Load saved list, edit working copy, cancel replacement, save new list, explicitly update existing, rename/delete and restart; original list unchanged unless explicitly saved/managed.
- [ ] Defaults, overrides, resets and existing playback settings resolve correctly; old-format/missing-content handling tested.
- [ ] Standalone Start Match and Start Queue launch exactly the intended content and preserve the other state; empty queue cannot launch.

### Browser, input and presentation

- [ ] Browser works for all caller contexts, including cancel; actual map filtering, search, favorites and history work.
- [ ] Controller and keyboard/mouse complete every principal flow; LB/RB tabs, focus after reorders/rebuilds and modal close work; no underlying input leakage.
- [ ] Footer shows only relevant commands; primary button focus is unmistakable; long map names, missing thumbnails, large libraries/queues and small UI scales do not clip essential information.

### Lifecycle and regression

- [ ] Play one standalone match and a multi-map queue with different modes/settings. Verify settings reach actual gameplay.
- [ ] Exercise retry, replay, advance/skip, auto-advance on/off, return to setup and queue completion; no double advancement or unexpected data writes.
- [ ] Smoke-test recent gameplay fixes (pause/controls, vehicle capability HUD, helicopter aim, Spec Ops radio communications, squad HUD), plus deployment/loadout, tactical map and settings. Do not reopen their design absent a regression.
- [ ] Existing automated tests and new pure-state/persistence tests pass; builds and manual checks recorded with actual environment and limitations.
- [ ] No Co-op UI, host/join code or networking exposed in production. Future visual references remain documentation only.

## 10. Future direction — do not implement now

After the frontend is consolidated, I want a separate Co-op Technical Foundation milestone to prove real multiplayer gameplay before building production menus. Once functional, Instant Action will open a two-card **Single Player / Co-op** selection screen. Selecting Co-op opens a second two-card **Host Session / Join Session** screen. A successful host/join enters the same Instant Action configuration with the Co-op tab visible; solo has no Co-op tab. Host controls shared match/queue/configuration, guests view shared state and ready up, and lobbies persist across matches. Campaign remains solo. The five future visuals are information architecture, not approved networking features or player-count guarantees.

For now, keep separation of concerns between UI, configuration, queue state and launch lifecycle so we can add a session context later. Do not prebuild speculative networking abstractions or rework stable systems solely for future Co-op.

**Overall objective:** fewer redundant routes, less noise, quick match/queue setup, clean controller-first interaction and preservation of the stable Reloaded experience. Start by auditing and presenting the proposed implementation slices against the attached mockups, then implement the immediate milestone incrementally. Stop at the Frontend Consolidation exit gate and report readiness for my playtest/approval. Do not start Milestone 02 until I explicitly approve.
