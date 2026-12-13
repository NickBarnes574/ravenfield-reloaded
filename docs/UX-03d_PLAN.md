# UX-03d technical reconciliation

Baseline: UX-03c checkpoint 0.79.1 (`9f0c19a`). References: package visuals 01, 07, 08, 11, 12 and 13, spec sections 2, 6 and 7.
UX-03d builds are 0.80.x. Rules: no networking, gameplay or picker changes (pickers are UX-04). Mutator, preset and team persistence stay as they are. No merge.

## 1. Current state vs target

| Screen | Today (code) | Target | Gap |
|---|---|---|---|
| Armies & Mutators (`ArmiesScreen.cs`) | Left column: preset card, two small team cards (color swatch, "N weapons · N vehicles · A to edit"), a hardcoded "A on a team..." note. Right column: the whole mutator list (search X, filters Y, ON/OFF pills, View = settings). Footer: SAVE AS PRESET + DONE. | Visual 07: a preset bar (name + Load preset / Save preset), two large army cards (team color title and rule, Eagle/Raven portrait, facts), a Mutators bar (enabled count + Manage mutators), Done. | Rebuild the layout. The mutator list moves to its own screen. Remove the hardcoded note. |
| Mutator manager | (inside Armies) | Visual 08: All / Enabled / Disabled pills, search, rows with a production Switch, detail pane (name, source, status, description, Configure only when the mutator has settings), Done returns to Armies. | New `MutatorsScreen`. It reuses `MutFind` / `MutFilter`, `MutatorSettings` and the same `activeMutators` set. |
| Co-op lobby (`CoopLobby.cs`) | PLAYERS (avatar rows) + SESSION facts (connection/address/teams) + NEXT MATCH card. Footer: CLOSE/LEAVE + START/READY. Launch blocker only implied by a dimmed START. | Visuals 11/12: PARTY (host "Session owner", guest ready state, connection status, ownership note, Leave session...) and SESSION CONFIGURATION (map art, name, summary line, Match setup row: host "Edit ›", guest "Host only"). Status line above the footer with the real blocker. One primary: START MATCH (host) / READY UP or NOT READY (guest). | Re-layout plus a visible blocker. The texts come from a pure `LobbyModel` with tests. Gates, readiness guard, publish and leave logic stay unchanged. |
| Play (`Frontend.cs PlayTab`) | Two art cards. QUICK PLAY is a footer button that appears only after a match. | Visual 01: keep both cards and the art. Quick Play becomes a visible row ("Quick Play · Last solo match … Map / Mode ›"); when it can't run, a disabled row says why. | Small change. |
| Mods (`ModsTab` + `ModsView`) | Already list + details + search/filter. Workshop "↗" text arrow and Map Editor buttons. | Visual 13: minor polish only. | Use the Lucide `external-link` / `map` icons on centered icon buttons instead of the text arrow. No other changes. |

## 2. Data actually available (no invented fields)

- **Army facts:**
  - Soldiers = the team's skin (`TeamInfo.skin.name`, "Default" if none).
  - Weapons = `availableWeapons.All()` count, plus how many come from mods.
  - Vehicles = vehicles in the vehicle and turret slots, as `N in X of Y slots`.
  - Team file = `TeamConfigPanel.loadedConfigs[t]` and whether it has changed.
  - The same counting as the team editor's SUMMARY, moved into one shared helper.
- **Portraits:** the existing `assets/portraits/squad_blue.jpg` / `squad_red.jpg` (Nick's art, already credited). They are used for teams 0 and 1 whatever their colors. The card's title and rule take the real team color.
- **Mutators:**
  - name, description, Official or mod title, enabled (`gameInfo.activeMutators`), and whether it has settings (`configuration.HasAnyFields`).
  - There is no category or preview image, so the detail shows the source instead of a fake category, and has no preview box.
- **Lobby:**
  - everything comes from the existing `CoopBridge` (role, peers, names, ready, ping, phase, LAN address, `LaunchBlock`, host match info).

## 3. Planned slices

1. **0.80.0 Models and tests.**
   - `ArmyFacts` (summary rows per team).
   - `MutatorView`: pill filter, count line, "focus the nearest row after a toggle hides the row".
   - `LobbyModel`: party rows, connection line, blocker/status text, primary label, Match setup value.
   - `PlayModel.QuickPlayLine`.
2. **0.80.1 Armies & Mutators overview + MutatorsScreen.**
   - Whole army card = one focus route that opens the existing TeamEditor.
   - Load preset = the existing ConfigPresets screen. Save preset = the existing game save page (unchanged).
   - Manage mutators opens MutatorsScreen. Done still returns to the origin workspace.
3. **0.80.2 Co-op lobby re-layout.**
   - Same gates (`CoopBridge.LaunchBlock`), the same ready guard, guests unchanged (no settings tabs).
   - Rotation stays solo-only.
4. **0.80.3 Play Quick Play row, Mods icon buttons.**
5. **0.80.4 Capture tour + review.**
   - The tour adds Armies, Mutators (All / Enabled / filtered-empty), Play, Mods.
   - **Lobby previews:** the lobby can be shown from sample data (host waiting / host ready / guest not ready / guest ready). This is developer-only, used only by the tour, and no session is created.
   - **In a real session,** Shift+F6 on the lobby captures the real lobby at both resolutions (host and guest each press it on their own machine).
   - Output: UX-03d_REVIEW.md, shots, and one zip.

## 4. Deviations I plan (material)

1. Army cards: the whole card is the Customize route, as spec 6 says ("avoid nested redundant focus"). Visual 07's separate Customize army button becomes the card's action label.
2. The Soldiers row shows the real skin name instead of visual 07's "Custom". A Team file row is kept, because the team-file feature exists today.
3. The mutator manager keeps the existing Y Sort & filter panel for sort, source and has-settings. The State filter moves to the All / Enabled / Disabled pills, and its value is still stored in the same `Game.MutatorFilters` key.
4. Visual 08's "Mutator preview" box is left out: mutators have no preview art.
5. In the lobby, Leave session moves into the PARTY panel, as visuals 11/12 show. The footer keeps only the primary action.
6. The capture tour's lobby previews use sample data. Real host and guest shots need a live session.
