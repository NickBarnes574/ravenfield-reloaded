# UX-03d review: Armies & Mutators, Mutator manager, Co-op lobby, Play and Mods

Build captured: **0.80.0** (branch `claude/project-thread-1hxc7s`, `966af7e`, dll sha1 2d924388, dist `65a9800`), Nick's run on 12 Dec 2026, 07:32 to 07:41 local.
Build under review: **0.80.1** (`abf890e`, dll sha1 1573e15c, dist `c292280`). It is 0.80.0 plus five small fixes found in those shots (section 4).
0.80.1 is installed on the laptop and the desktop (sha1 checked on both). It is **not captured yet**.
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
