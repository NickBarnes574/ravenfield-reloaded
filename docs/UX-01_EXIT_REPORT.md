# UX-01 Interaction Standards: exit report

Date: 11 Dec 2026. Current build: **Reloaded 0.75.8** (`54de304`, dll sha1 `febc2efb`) with RavenM `3d023d5` (unchanged). Branch `claude/project-thread-d9iy4p`. dist `8cbdaa3`.
Build in Nick's latest recording (exit review, 85 s): **0.75.7** (`9732a00`). Evidence: the pause footer reads "Ravenfield: Reloaded 0.75.7" (review frame 04), BepInEx logged "Loading [Ravenfield: Reloaded 0.75.7]", and the journey log section "Reloaded 0.75.7 journey log started 2026-12-11 13:52:23" matches the recording step for step.
Status: **closure review (section 10). Awaiting Nick's final approval. Nothing about UX-02 has started.**

Status labels used in this report: **Implemented** (code written) · **Built** (compiles) · **Automated-test verified** (pure tests) · **Manually verified in game** (Nick played it, or his journey log shows it) · **Untested**.

## 1. Summary

The approved UX-01 contract is implemented for the two pilot screens, Settings and Instant Action Match:
- Simple rows change directly: A flips a toggle, left/right step a value.
- Navigation regions stop sideways input from leaking into other panels.
- The current tab is marked in off-white, so orange only ever means focus or the primary action.
- The pause menu has one prompt bar.
- Lists restore focus to the same row, or to the row now in that position.
- The Menu button runs each screen's main action.

Three changes came from Nick while playtesting on 11 Dec:
- Match sections became enterable cards. LT/RT stayed as a shortcut.
- Settings groups are entered with A only.
- The Menu button runs the main action on every screen.

Nick deferred accept/discard for Settings to UX-02.

**Evidence is thin.** Nick played 0.75.3 for about 17 minutes, with the journey log recording. That session confirms:
- one press per toggle and per choice step;
- LT/RT region cycling, including returning to each region's last item;
- B stepping back one level;
- no errors from Reloaded in the game log.

0.75.6 was played and its Match cards failed (section 3). Nick then played **0.75.7** with the journey log on (his exit-review recording). That run confirms the Match cards, A-only Settings entry, one change per press, focus restoration and the Menu button launching from Match (section 10). 0.75.8 only hides the game's control prompt under menus; it is **untested in game**. Nick skipped the "before" runs, so the before counts come from the 0.74.8 code, not from a recording.

## 2. Baseline (acceptance item 1)

| Fact | Value |
|---|---|
| Baseline | dist 0.74.8 `f2c11d6` (contains co-op 0.71.6 `3734cd2`, transitions 0.72.x, perf 0.73.11 `512f9bb`, cameras 0.74.8). Rebuilding it gives sha1 308dbff9, the same as the shipped dll. |
| Integration | `f2c11d6` merged into the UX branch (no force push, nothing discarded). `main` is still 0.68.9, and nothing was merged into it. |
| Game | EA41 (Assembly-CSharp from `game-refs/EA41`). |
| Version lane | 0.75.x (co-op 0.71, transitions 0.72, perf 0.73, cameras 0.74). |
| Installed | Laptop: 0.75.8, dll sha1 `febc2efb`, checked after copying. Desktop: not installed from this thread (its folder isn't connected here). The updater script installs it from dist. |
| Config | No keys renamed, removed or re-defaulted. One developer key added: `Debug.UxJourneyLog` (default off; Claude switched it on in Nick's laptop config for testing). Profiles are untouched. |

## 3. What was built, release by release

| Release | Commit | Contents | Status |
|---|---|---|---|
| 0.75.0 | `c833b15` | `InteractionModel.cs` (row kinds, input outcomes, prompts, region cycling, focus fallback) with 59 tests. `Gamepad.LTPressed/RTPressed` (on at 0.6, off at 0.3). `NavRegion` plus a region filter in `MenuNav.Move`, with focus remembered per region. `UxJourney.cs` journey log. Controller spec section 2a. | Built, automated-test verified (model). In game: the log works (it recorded Nick's session). |
| 0.75.1 | `4012204` | `SettingsPanel.Direct`, `KitValueRow.Input` dispatched from MenuNav, and kind fields on `SettingDef`. Settings: A toggles, left/right step, long choices (7 or more) open an `ActionMenu` list, and a locked row explains why it's locked. Categories and rows are regions, and entering a category returns to the last row used there. | Manually verified in game (0.75.3 session): toggles and choices change with one press, and B goes from rows back to categories. Long-choice list: untested. |
| 0.75.2 | `50bee13` | Match: three regions plus footer START in Queue. LT/RT and Q/E cycle them. Direct rows. Y hop removed. Match rows carry their kind. | Manually verified in game: LT/RT cycle and return to the last item, and Game length steps with one press. Q/E: untested. |
| 0.75.3 | `d2bc58f` | `Kit.CurrentMark` (off-white) for the current tab and category. The remaining edit mode uses a doubled Accent ring instead of green. Pause: no MenuNav hint bar while the pause footer shows. `SettingsPanel.Set` falls back to the same index. F9 gallery INTERACTION tab with live rows. | Built. Nick saw it ("the white text highlighting is very subtle"). Pause single bar and gallery: not explicitly confirmed, so untested. |
| 0.75.4 | `701f588` | **Nick's change:** Match sections are cards. The screen opens on BATTLEFIELD, the D-pad moves between cards, A enters, B returns to the card, LT/RT still jump, and the section you're in gets an off-white outline. **Nick's change:** `KitScreen.Primary()`, so the Menu button runs `OnPrimary`, otherwise the screen's single primary button, and the footer shows it. The AAR runs its first action. | Built, untested. |
| 0.75.5 | `39ea5b2` | **Nick's change:** the stick no longer crosses from Settings categories to rows (A only). Also a Keep/Undo guard. | Built, untested. Guard removed in 0.75.6. |
| 0.75.6 | `085b621` | Keep/Undo guard removed (Nick deferred it to UX-02). A-only entry stays. | **Failed in game (Nick, 18:49 UTC):** the Match cards could never take the highlight. The screen opened on the first setting, B did nothing, only LT/RT changed section. Cause: MenuNav only selects an item that is on top at its centre, and each card sits behind its column's content. |
| 0.75.7 | `9732a00` | Fix: cards are checked at their 8 px padding edge (`NavRegionLink.BehindContent`), so the screen opens on the BATTLEFIELD card, the D-pad moves between cards, A enters, B returns to the card. | **Manually verified in game** (Nick's exit-review recording + journey log, section 10). |
| 0.75.8 | `54de304` | Closure fix: the game's own control prompt (`KeyboardGlyphGenerator`, e.g. "Change Scope") is hidden while pause, its confirmations, Settings, any Reloaded screen or the loadout owns input. A prompt for a player who has died meanwhile is dropped. | Built, automated tests pass, **untested in game**. **Current build.** |

Files touched: `InteractionModel.cs` (new), `NavRegion.cs` (new), `UxJourney.cs` (new), `MenuNav.cs`, `SettingsPanel.cs`, `SettingsScreen.cs`, `MatchScreen.cs`, `MatchQueue.cs`, `Gamepad.cs`, `UiInput.cs`, `Kit.cs`, `Skin.cs`, `Deploy.cs`, `Screens.cs`, `Aar.cs`, `ComponentGallery.cs`, `Plugin.cs`, `tests/InteractionTests.cs` (new), `tests/Main.cs`, `tests/run.sh`, `docs/CONTROLLER_UX_SPEC.md` (section 2a, buttons, screen rows), `docs/UI_DESIGN_SYSTEM.md` (Accent role, tabs, edit-mode wording).

## 4. Input counts

Before = 0.74.8 code (A-to-edit), counted from `MenuNav` and **not recorded**, because the before runs were skipped. After = Nick's 0.75.3 journey log (`BepInEx/ux-journeys.txt`, 474 lines, 181 inputs) where it covers the task, otherwise counted from code.

| Task | Before (code) | After | Source for "after" |
|---|---|---|---|
| Flip one focused toggle | 3 (A, →, A) | **1** | Log: Modern Menus On/Off, Auto Advance. Each D-pad press changed the value once. A redundant → on an already-On toggle changed nothing, as specified. |
| One step on a focused choice | 3 | **1** | Log: Difficulty, Map Button, Game length. |
| Three adjacent one-step changes | 11 | **5** (→ ↓ → ↓ →) | Code. Nick didn't do this exact task. |
| Switch panel on Match (settings to queue) | spatial moves, varies | **1 RT** (0.75.2/3). On 0.75.4, from a card: 1 RT, or ← → A | Log (0.75.3). 0.75.4: code. |
| Open and cancel an editor (mode picker) | A, B | A, B, with focus back on the same row | Log: Game mode → ModePicker → B → "Game mode" refocused. |
| Return from Settings | B from rows, then B from categories | Same | Log: pause → Settings → B → Pause (SETTINGS refocused) → B resumes. |
| Accidental value changes seen | n/a | **Yes, on 0.75.3:** the stick could cross from a category into rows and then change values. | Nick's report. Fixed in 0.75.5 (A only). Untested. |

Limits of the log: left-stick movement isn't logged as an input (only D-pad, buttons, triggers, keys and clicks), so value changes made with the stick show up as VALUE lines with no INPUT line. There's one recorded session, on one build.

## 5. Acceptance checklist

| # | Criterion | Result | Status |
|---|---|---|---|
| 1 | Baseline reconciled, nothing lost | See section 2. Nothing discarded, config keys unchanged. | Verified from repo and config |
| 2 | Toggle: one A changes it once, focus stays | A flips once; ←/→ set Off/On. The log shows one change per press and focus staying on the row (D-pad side). A specifically: tested in the model only. | Partly manually verified |
| 3 | Short enum/slider: one step per press, intentional repeat, up/down keeps navigating | One step per press confirmed. Repeat (0.4 s, then 0.11 s) is the existing timing. Up/down moved between rows in the log. | Manually verified (0.75.3); repeat untested |
| 4 | Focus never mutates; no change when switching regions | Focus alone never changes a value (model plus code). Stick crossing into rows on 0.75.3 led to unintended changes, fixed in 0.75.5. | Manually verified (0.75.7): every VALUE line follows a deliberate step and was set back by Nick; no change on entering, leaving or cycling regions |
| 5 | Match regions reach map, settings and queue (empty too) with visible prompts and stable focus; no tab conflict | LT/RT cycled all three and returned to the last item (log, 0.75.3, empty queue focused "Queue settings"). LB/RB tabs untouched. On 0.75.7: opens on the BATTLEFIELD card, D-pad between cards, A enters, B back to the card, RT from a card lands on each section's remembered item, empty queue reachable. | Manually verified (0.75.3, 0.75.7) |
| 6 | Complex editors keep commit/cancel, no leaks | ModePicker and MapBrowser opened and closed with focus restored (log). RenameBox and queue reorder unchanged. | Partly manually verified |
| 7 | Native settings keep apply-on-close, next-level and menu-only rules | Same `Options.Save` on close and the same lock checks (Quality Level and Full Screen still show LOCKED in a match). | Untested in game (code unchanged) |
| 8 | States distinguishable without color alone | Focus = Accent ring. Selected = check + fill (unchanged). Current tab = off-white bar + bright label. Locked = dim + "LOCKED" word + reason. Editing (legacy screens) = doubled ring + "Adjust/Done" prompts. Destructive = Danger style + confirmation where one already existed. | Built; visual check untested |
| 9 | B closes exactly one level; focus and scroll restored; safe fallback | Log: rows → categories → pause → game, one level per B. Fallback to the same row position implemented. | Partly manually verified |
| 10 | Pause has one prompt bar | MenuNav hint bar suppressed while the pause footer shows. Review frame 04 shows one footer. The game's "Change Scope" prompt over pause/Settings/dialogs is fixed in 0.75.8. | Manually verified (0.75.7, one footer); prompt fix untested |
| 11 | Keyboard/mouse, text entry, tactical, deploy and gameplay unchanged | Mouse used on the pause quit dialog (log). Arrow keys follow the same direct path as the D-pad. Tactical, deploy and gameplay code untouched except the tab underline color. | Partly verified |
| 12 | Host/guest, readiness, launches, solo without RavenM | No co-op code changed. START still goes through `CoopBridge.LaunchBlock`. Solo match started on 0.75.3 and 0.75.7 (Menu button on Match). | Solo verified; **co-op not re-run (needs both machines)** |
| 13 | Gallery shows the pilot controls and states | F9 INTERACTION tab: live `SettingsPanel` rows (toggle, short, number, long, route, locked), states, tabs, buttons. | **Untested** (not opened in any recorded session) |
| 14 | 1080p, 720p, 1280x800 and other aspects | Not tested. Layout code changes are limited to the Match section cards (8 px outside each column, inside the 24 px gap). | **Untested** |
| 15 | Same recorded tasks before and after, with input counts | See section 4: after counts partly recorded, before counts from code only. | Partly |
| 16 | Changes, tests, issues documented; approval before UX-02 | This report. | Awaiting Nick |

## 6. Automated tests

`./tests/run.sh` passes all suites on 0.75.8. The new `InteractionTests` has 59 checks covering:
- classification of each row kind, including the long-choice limit and locked rows;
- toggle explicit Off/On with no flip-back;
- A doing nothing on numbers and short choices;
- left/right ownership;
- prompts only for real actions;
- region cycling with wrap;
- focus restore by id, then index, then last row.

Existing suites (Settings, Prompt, Queue and all others) are unchanged and passing.

## 7. Deviations from the approved package

| Deviation | Why | Approved |
|---|---|---|
| Match sections are cards you enter with A (one extra press) on top of LT/RT | Nick found the caption highlight too subtle (11 Dec, after 0.75.3) | Nick, decision card 11 Dec |
| Settings: only A enters a category (right no longer does) | Nick: the stick crossing changed values by accident and he couldn't get back | Nick, 11 Dec |
| Menu button = main action on every Reloaded screen (generic fallback to the single primary button) | Nick: it was inconsistent between screens | Nick, 11 Dec |
| Accept/discard for Settings | Deferred to UX-02 (needs persistence work) | Nick, decision card 11 Dec |
| Green EDITING MATCH N band kept | It marks the confirmed selected queue entry; revisit in UX-03 | Nick, plan approval 11 Dec |
| Edit mode remains on Armies, map list settings, team editor, camera panel and the game's own sliders (doubled Accent ring, no green) | Pilot scope: Settings and Match first | Plan (section 5.4/5.5) |
| Short choices: A does nothing (no silent shortcut); 2-value choices like Day/Night flip with either direction | Spec 1 and 5 (no invisible actions) | Within the approved contract |

## 8. Known limitations and open issues

1. **0.75.8 (prompt fix) is untested in game.** Menu button on AAR, Mods and pickers is untested; it is confirmed on Match only.
2. The before counts weren't recorded, and the stick isn't logged as an input.
3. Not tested: 720p, 1280x800, 21:9, PlayStation glyphs, and keyboard Q/E.
4. Co-op: not re-tested. Host MATCH SETTINGS uses the same Match screen, so the cards apply there too. The desktop hasn't had 0.75.x installed from this thread.
5. Match "Reset all settings" (View menu) still runs without asking. That's unchanged, and noted for UX-03.
6. The generic Menu fallback clicks a screen's single orange button. A screen with two visible primary buttons and no `OnPrimary` does nothing (by design, to avoid guessing).
7. The game log has two errors that are not from Reloaded: the RavenM startup packet warning (known), and a Unity "Scene 'Mountains night' couldn't be loaded" during the 0.75.3 session. The second is probably the map's night variant; it isn't investigated, and not linked to UX-01 code.
8. PR #64 (docs, base `main`) now carries the whole 0.68.10 to 0.75.x history (now through 0.75.8) because the branch contains the dist baseline. It should be retargeted or replaced before any merge, and it is not to be merged without Nick.

## 9. Next steps (superseded by section 10)

- Play 0.75.7. The journey log is still on, so I can count from it:
  - Match cards: enter, B out, LT/RT;
  - Settings: A-only entry;
  - Menu on Play, Match, AAR, Mods and pickers;
  - pause prompt bar;
  - one 720p or 1280x800 window.
- Then approve this report, or list fixes. **UX-02 Settings Consolidation does not start until you approve.** Its list so far: accept/discard, overlaps, profile scope.

## 10. Closure review (Nick's exit review, 11 Dec)

Nick accepted the design and the observed pilot conditionally. Closure tasks and outcomes:

| Task | Outcome | Status |
|---|---|---|
| Confirm the build in the recording | 0.75.7 (`9732a00`), from the pause footer, the BepInEx log and the journey log (see the header). 0.75.6 = failed Match cards; 0.75.7 = the fix shown in the recording. | Done |
| Remove stale 0.75.6 "current build" references | Header, release table, tests, limitations and next steps updated. | Done |
| Change Scope hint over Pause, Settings, dialogs | Cause: our HUD replaces the game's prompt panel only while the HUD shows. Under menus the HUD hides, so the game's panel became visible again, and its 10 s auto-hide runs on scaled time, which stops while paused, so it never expired. Fix in 0.75.8 (presentation only, prompts are still recorded and still shown in gameplay): hidden while a menu owns input; restored on resume with the time it had left; dropped if the local player died in between (deploy screen). Deployment, tactical map and AAR use the same rule (loadout and Reloaded screens count as menus; the map is gameplay and keeps prompts). | Built, **untested in game** |
| Controller check of the pilot (0.75.7 journey log) | Match: card focus on open, D-pad between cards, A enters, B back to card (also after MapBrowser/ModePicker), RT from a card, empty Queue card reachable, Menu (Start) launched the match from Match, no unintended changes. Settings: A-only entry (VIDEO, CONTROLS, VEHICLES), toggle and choice one step per press, B back to the same category, B back to pause with SETTINGS refocused. Pause quit dialog opened on Cancel; Quit chosen deliberately. | **Manually verified in game** |
| Menu button primary actions elsewhere | Match confirmed (launch). AAR, Mods, pickers, Play: not recorded. By code, Menu only runs the top screen's own primary (`KitScreen.Primary`), so it cannot launch from under a dialog; not checked in game. | Match verified; rest **untested** |
| Keyboard and mouse | Mouse clicks on Play, Match, pause and the quit dialog appear in the 0.75.3/0.75.6/0.75.7 logs. Keyboard arrows, Enter and Q/E not recorded on 0.75.x. | Mouse partly verified; keyboard **untested** |
| Small screens (720p / 1280x800) | Not run. | **Untested** |
| Co-op host/guest (shared Match, ready, launch, return) | Not run. No co-op code changed, but per the review that is not regression coverage. The desktop has no 0.75.x yet (updater script installs it). | **Untested** |
| F9 gallery INTERACTION page | Not opened in any recorded session. | **Untested** |
| Deferred to UX-02 | Settings accept/discard, categories, persistence, overlapping settings, profile scope. | Unchanged |
| PR #64 | Stale base; not to be merged without Nick. | Unchanged |

### Remaining smoke test (about 10 minutes, journey log stays on)

1. Laptop, 0.75.8: in a match, switch weapon to a scoped rifle so "Change Scope" shows, then pause at once: no prompt over pause, Settings or the Quit dialog; resume: it comes back only if time was left.
2. Die with a prompt showing: none on the deploy screen.
3. F9 (with `Debug.ComponentGallery` on): INTERACTION page rows work with A and left/right.
4. Menu button on the AAR, Mods screen and a picker.
5. Keyboard only through Match (arrows, Enter, Q/E, Esc).
6. One windowed 1280x800 (or 720p) pass over Match and Settings.
7. Desktop: run the updater, then one co-op host/guest round: lobby, ready, start, return.

Anything not run stays labeled untested in this report.
