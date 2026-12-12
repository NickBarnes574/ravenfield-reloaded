# UX-03d review: Armies & Mutators, Mutator manager, Co-op lobby, Play and Mods

Build captured: **0.80.0** (branch `claude/project-thread-1hxc7s`, `966af7e`, dll sha1 2d924388, dist `65a9800`), Nick's run on 12 Dec 2026, 07:32 to 07:41 local.
Build under review: **0.80.1** (`abf890e`, dll sha1 1573e15c, dist `c292280`). It is 0.80.0 plus five small fixes found in those shots (section 4).
0.80.1 is installed on the laptop and the desktop (sha1 checked on both). Nick captured it and ran his functional pass on 12 Dec, 07:58 to 08:13 local (section 7).
Visual status: **APPROVED by Nick, 12 Dec 2026 12:55 UTC.** That covers Armies & Mutators, the mutator manager, the co-op lobby, Play and Mods, plus all six deviations in section 3. No further structural redesign. Stage D closes once Nick accepts section 7.
Baseline: UX-03c checkpoint 0.79.1. Plan: [UX-03d_PLAN.md](UX-03d_PLAN.md). Not merged into main. UX-03e and UX-04 have not started.

## 1. Scope delivered

| Area | What | Status |
|---|---|---|
| Armies & Mutators overview (visual 07) | Preset bar: game configuration name, LOAD PRESET, SAVE PRESET. Two army cards: team name and rule in the team color, Eagle/Raven portrait, heading, then Soldiers / Weapons / Vehicles fact rows with real counts. A Mutators bar shows the enabled count and MANAGE MUTATORS. Scope note, DONE back to the origin workspace. | Built; tour shots both res (0.80.0). Name color fixed in 0.80.1 (untested) |
| Army editors | The whole card opens the existing TeamEditor (no new editor). | Built, untested in game on 0.80.x |
| Mutator manager (visual 08) | All / Enabled / Disabled pills, search, rows with the Kit Switch, detail pane (name, source, prominent status, description, settings note, CONFIGURE only when the mutator has settings). Empty, filtered-empty and no-mutators states with a Clear action. Toggling a row that the filter hides moves focus to the nearest row. | Built; shots both res; StageD tests |
| Mutator persistence | Same `activeMutators` set, same `Game.MutatorFilters` key for the pills, same MutatorSettings screen, presets unchanged | Automated-test verified (model); in game untested |
| Co-op lobby (visuals 11, 12) | PARTY panel: avatars, Session owner, guest ready state, connection and ping, ownership note, LEAVE/CLOSE SESSION. SESSION CONFIGURATION panel: map art, name, summary, Match setup row (host "Edit ›", guest read-only "Host only"). Status line shows the real launch blocker. One primary (START MATCH / READY UP / NOT READY). Gates, ready guard, publish/leave and solo-only rotation are unchanged; no networking changes. | **Live host and live guest captured** (laptop host, desktop guest, 0.80.0); 6 preview states both res |
| Play (visual 01) | Both art cards kept. Quick Play is a visible row ("Quick Play · Last solo match … Map / Mode ›"). It is disabled with a reason when it can't run. QUIT stays. | 1280x800 shot correct; the 1080p shot caught the wrong screen (tour bug, fixed 0.80.1) |
| Mods (visual 13) | WORKSHOP and MAP EDITOR as centered Lucide icon buttons (external-link, map). Nothing else changed apart from the 0.80.1 title fit. | Shots both res |
| Capture tour | Adds Armies, Mutators x3, 6 lobby previews, Play, Mods. In a live session, Shift+F6 on the lobby captures only the real lobby (each player presses it on their own machine). | Manually verified: 74 shots + live host 2 + live guest 2, resolution restored |

## 2. Evidence (all in the zip)

- `1920x1080/` and `1280x800/`: the laptop tour, 0.80.0, 37 shots each, plus `lobby-live-host`.
- `desktop-guest/`: the desktop's live guest lobby at both resolutions, 0.80.0.
- Logs: there are no Reloaded errors or exceptions on either machine. Laptop: `[ReviewShots] done: 74 shots`, then 2. Desktop: 2. The other log lines are the usual RavenM and Unity noise, plus one RavenM line, `Packet failed to send: k_EResultInvalidParam`, on both machines. That line was already there before UX-03d and nothing in the lobby failed.
- Live session: the desktop joined as guest (11 Workshop mods matched, no content reload). The lobby showed the real names, avatars, ping 50 ms and "Not ready". The host's START was blocked with "Waiting for twolf_linz9 to be ready".

## 3. Deviations (for approval)

1. **Army card:** the whole card is one focus route that opens Customize army. Visual 07's separate button is shown as the card's action strip (spec 6: no nested focus).
2. **Soldiers row:** shows the real skin name ("Default skin"), not "Custom". The heading shows the team file name ("Default army").
3. **Mutator filters:** the pills own the State filter. Sort, Source and Has settings stay in the existing SORT & FILTER panel (Y).
4. **No mutator preview box:** mutators have no preview art.
5. **Leave session** sits in the PARTY panel. The footer has only the primary action.
6. **Lobby previews** use sample names ("Host player", "Guest player") and are developer-only. The real host and guest lobby are in the live shots.

## 4. Found in the 0.80.0 shots, fixed in 0.80.1 (untested)

| Shot | Problem | Fix |
|---|---|---|
| armies-mutators | EAGLE title and rule drawn in the game's raw pure blue, hard to read on the card | Uses the token team colors (`Screens.TeamColorOf`, the same as Match and Deploy) |
| lobby (blocked START) | Grey label on the dimmed orange fill was almost unreadable | A blocked START uses the Secondary fill; the status line still gives the reason |
| lobby-live-host | With START blocked, the first focus fell onto the LOBBY tab | First focus: START when usable, otherwise Match setup (host) or Leave (guest) |
| mods | A long mod name wrapped into the Source row | The name now shrinks to fit (best fit can only shrink when the text may not overflow) |
| play (1080p) | The tour captured the Single player / Co-op choice: opening PLAY replayed "back from the hub". After the tour, Esc from Match also landed on no screen, because PLAY had been removed from under Instant Action | The tour raises PLAY for the shot and then puts it back in place, restoring the hub-return state |

## 5. Known limitations / outstanding

- When nothing matches, the mutator detail pane is blank.
- The lobby footer still shows "Start match" when START is blocked. Pressing it shows the blocker as a toast.
- Guest READY UP stays available while the host edits the match (unchanged gate behavior).
- Not exercised in game on 0.80.x: toggling mutators, CONFIGURE, LOAD/SAVE PRESET, opening TeamEditor from a card, guest READY UP / NOT READY, host START with a ready guest, the Quick Play row. These are for your functional pass.
- Visual 08 categories don't exist in game data; the source is shown instead.

## 6. Suggested checks for your pass (0.80.1)

1. Armies & Mutators: the EAGLE/RAVEN names are readable. A card opens Customize army, and B comes back.
2. Manage mutators: switch one on, check the Enabled pill, search, then Clear. CONFIGURE appears only on mutators with settings. DONE returns, and the count on the Mutators bar updates.
3. Load preset, then save preset, both from the bar.
4. Co-op (laptop host, desktop guest): the guest presses READY UP, the host's START becomes orange and launches. The guest's Match setup row can't be focused.
5. Play: the Quick Play row works after a solo match. Mods: the Workshop and Map Editor buttons open.
6. Optional: Shift+F6 again on Instant Action (and on each lobby) to capture 0.80.1.

## 7. 0.80.1 verification and Nick's functional pass (12 Dec, 07:58 to 08:13 local)

Evidence:
- Laptop journey log (three sessions, including a restart) and BepInEx logs from both machines.
- 0.80.1 tour: 74 shots, plus live host and live guest shots at both resolutions (in `UX-03d_review_0.80.1.zip`).
- Neither machine logged a Reloaded error or exception.

### 7.1 The five 0.80.1 fixes

| Fix | Result | Evidence |
|---|---|---|
| Army names and rules use token team colors | **Verified** | 0.80.1 armies shots at both resolutions: EAGLE #5B9AF5, RAVEN #E45454 |
| Blocked START uses the Secondary fill | **Verified** | live host shot: "START MATCH" is readable on the grey fill; the status line says "Waiting for twolf_linz9 to be ready" |
| Lobby first focus on a usable control | **Partly verified.** Preview lobbies start on Match setup (journey). In the live host lobby the ring sat on the LOBBY tab. Most likely the mouse was resting there after Nick clicked HOST SESSION and the LOBBY tab. Because of that, the live first-focus check still uses the button state from the first frame. | journey 232.47 and 352.83 to 353.09; carried into UX-03e (decide with LobbyModel, not with the button) |
| Mods long names shrink | **Not seen**: the long-name mod wasn't selected in the 0.80.1 shots. Nick reported no problem. | mods shots |
| Tour raises PLAY in place | **Verified** | play shot = PLAY tab with the Quick Play row. After the tour, Esc from Match went back one screen to the Single player / Co-op choice and then to PLAY (journey 189.80 and 199.96). On 0.80.0 it landed on no screen. |

### 7.2 Functional results

| Area | What happened | Result |
|---|---|---|
| Army editor navigation and focus restore | EAGLE card → TeamEditor → B → back on Armies with focus on EAGLE | **Manually verified** |
| Mutator manager | Toggled rows with A. Searched through the on-screen keyboard and cleared it. CONFIGURE opened only on mutators with settings: Crosshair (Red 100 → 97 → 100) and Big Head Mode (How Big 4 → 4.4, by mouse). Done and B return to the manager, with focus on the same row, and on to Armies with focus on Mutators. In MutatorSettings the first B ends slider editing and doesn't close the screen (existing behavior). | **Manually verified** (Nick: passed) |
| Enabled count | Updates on return to Armies | Manually verified (Nick: passed) |
| Mutator persistence over a restart | Nick restarted and reported no problem. The restarted tour shows "None enabled of 11", but the last action before the restart was LOAD PRESET Vanilla+, which replaces the mutator set, so the shot neither confirms nor contradicts persistence. | Reported passed by Nick |
| Presets | SAVE PRESET opened the game's own save page and returned to Armies. LOAD PRESET → ConfigPresets → Vanilla+ → back with focus on LOAD PRESET. After the restart, the bar reads "Vanilla": the game doesn't keep the loaded preset's name between runs. | **Manually verified.** Note: after SAVE PRESET focus returns to the EAGLE card instead of SAVE PRESET (UX-03e) |
| Live co-op readiness | Guest READY UP, then NOT READY. The host changed the map (Citadel) and time (Night): the guest log shows "host changed the match: ready cleared", and the guest sees the warning "The host changed the match. Check it and ready up again." | **Manually verified** |
| Configuration sync | The guest lobby shows Citadel, Battle, Night, bots 16/16, Short, 5 s respawn, Team EAGLE, the same as the host | **Manually verified** (live shots, both machines) |
| Host authority | Guest Match setup row: "Host only", read-only. Guest has no hub tabs. | Manually verified (shots; Nick: passed) |
| Launch gate | START stays blocked while the guest isn't ready (live shot). Once the guest readied up again, the host's START launched the match (Nick checked, 12 Dec 13:19 UTC; it isn't in the staged logs because they were read before the launch). | **Manually verified** |
| Quick Play | From PLAY: Quick Play row → match → deploy | **Manually verified** |
| Mods navigation | RB to Mods; WORKSHOP pressed; MAP EDITOR opened the game's editor and returned to Mods with focus on MAP EDITOR; B → PLAY | **Manually verified** |
| Capture tour state | The tour rotation samples were cleared afterwards (live lobby tab "ROTATION · 0"). Resolution and screen were restored. PLAY was kept under Instant Action. | **Manually verified** |

### 7.3 Carried into UX-03e (no new design cycle)

- Consistent empty-details treatment for the mutator manager and saved map lists (Nick).
- Simpler army summary wording where it repeats (Nick).
- Footer prompts that describe a blocked primary honestly, for example the lobby "Start match" prompt while START is blocked (Nick).
- Consistent styling, focus behavior and readable text (Nick). This includes:
  - the live lobby first focus decided by LobbyModel;
  - focus returning to SAVE PRESET after the game's save page.
