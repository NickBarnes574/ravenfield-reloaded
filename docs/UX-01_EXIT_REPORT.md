# UX-01 Interaction Standards: exit report

Date: 11 Dec 2026. Final UX-01 build: **Reloaded 0.75.7** (`9732a00`) with RavenM `3d023d5` (unchanged). Branch `claude/project-thread-d9iy4p`. dist `da8a23d`.
Status: **awaiting Nick's review. Nothing about UX-02 has started.**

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

Nick also gave two pieces of feedback that changed the design. Builds 0.75.5 to 0.75.7 are **untested in game**. 0.75.6 was played and showed a Match card bug (below), fixed in 0.75.7. Nick skipped the "before" runs, so the before counts come from the 0.74.8 code, not from a recording.

## 2. Baseline (acceptance item 1)

| Fact | Value |
|---|---|
| Baseline | dist 0.74.8 `f2c11d6` (contains co-op 0.71.6 `3734cd2`, transitions 0.72.x, perf 0.73.11 `512f9bb`, cameras 0.74.8). Rebuilding it gives sha1 308dbff9, the same as the shipped dll. |
| Integration | `f2c11d6` merged into the UX branch (no force push, nothing discarded). `main` is still 0.68.9, and nothing was merged into it. |
| Game | EA41 (Assembly-CSharp from `game-refs/EA41`). |
| Version lane | 0.75.x (co-op 0.71, transitions 0.72, perf 0.73, cameras 0.74). |
| Installed | Laptop: 0.75.7, dll sha1 `37938782`, checked after copying. Desktop: not installed from this thread (its folder isn't connected here). The updater script installs it from dist. |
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
| 0.75.7 | `9732a00` | Fix: cards are checked at their 8 px padding edge (`NavRegionLink.BehindContent`), so the screen opens on the BATTLEFIELD card, the D-pad moves between cards, A enters, B returns to the card. | Built, automated tests pass, untested in game. **Current build.** |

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
| 4 | Focus never mutates; no change when switching regions | Focus alone never changes a value (model plus code). Stick crossing into rows on 0.75.3 led to unintended changes, fixed in 0.75.5. | Untested after the fix |
| 5 | Match regions reach map, settings and queue (empty too) with visible prompts and stable focus; no tab conflict | LT/RT cycled all three and returned to the last item (log, 0.75.3, empty queue focused "Queue settings"). LB/RB tabs untouched. Cards (0.75.4) untested. | Manually verified (0.75.3); cards untested |
| 6 | Complex editors keep commit/cancel, no leaks | ModePicker and MapBrowser opened and closed with focus restored (log). RenameBox and queue reorder unchanged. | Partly manually verified |
| 7 | Native settings keep apply-on-close, next-level and menu-only rules | Same `Options.Save` on close and the same lock checks (Quality Level and Full Screen still show LOCKED in a match). | Untested in game (code unchanged) |
| 8 | States distinguishable without color alone | Focus = Accent ring. Selected = check + fill (unchanged). Current tab = off-white bar + bright label. Locked = dim + "LOCKED" word + reason. Editing (legacy screens) = doubled ring + "Adjust/Done" prompts. Destructive = Danger style + confirmation where one already existed. | Built; visual check untested |
| 9 | B closes exactly one level; focus and scroll restored; safe fallback | Log: rows → categories → pause → game, one level per B. Fallback to the same row position implemented. | Partly manually verified |
| 10 | Pause has one prompt bar | MenuNav hint bar suppressed while the pause footer shows. | Untested |
| 11 | Keyboard/mouse, text entry, tactical, deploy and gameplay unchanged | Mouse used on the pause quit dialog (log). Arrow keys follow the same direct path as the D-pad. Tactical, deploy and gameplay code untouched except the tab underline color. | Partly verified |
| 12 | Host/guest, readiness, launches, solo without RavenM | No co-op code changed. START still goes through `CoopBridge.LaunchBlock`. Nick started a solo match on 0.75.3 (log: Match → Game → Deploy). | Solo verified; co-op untested |
| 13 | Gallery shows the pilot controls and states | F9 INTERACTION tab: live `SettingsPanel` rows (toggle, short, number, long, route, locked), states, tabs, buttons. | Built, untested (needs Debug.ComponentGallery) |
| 14 | 1080p, 720p, 1280x800 and other aspects | Not tested. Layout code changes are limited to the Match section cards (8 px outside each column, inside the 24 px gap). | **Untested** |
| 15 | Same recorded tasks before and after, with input counts | See section 4: after counts partly recorded, before counts from code only. | Partly |
| 16 | Changes, tests, issues documented; approval before UX-02 | This report. | Awaiting Nick |

## 6. Automated tests

`./tests/run.sh` passes all suites on 0.75.7. The new `InteractionTests` has 59 checks covering:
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

1. **0.75.7 is untested in game**: Match cards (broken on 0.75.6, fixed here), Menu button everywhere, and A-only Settings entry.
2. The before counts weren't recorded, and the stick isn't logged as an input.
3. Not tested: 720p, 1280x800, 21:9, PlayStation glyphs, and keyboard Q/E.
4. Co-op: not re-tested. Host MATCH SETTINGS uses the same Match screen, so the cards apply there too. The desktop hasn't had 0.75.x installed from this thread.
5. Match "Reset all settings" (View menu) still runs without asking. That's unchanged, and noted for UX-03.
6. The generic Menu fallback clicks a screen's single orange button. A screen with two visible primary buttons and no `OnPrimary` does nothing (by design, to avoid guessing).
7. The game log has two errors that are not from Reloaded: the RavenM startup packet warning (known), and a Unity "Scene 'Mountains night' couldn't be loaded" during the 0.75.3 session. The second is probably the map's night variant; it isn't investigated, and not linked to UX-01 code.
8. PR #64 (docs, base `main`) now carries the whole 0.68.10 to 0.75.6 history (now through 0.75.7) because the branch contains the dist baseline. It should be retargeted or replaced before any merge, and it is not to be merged without Nick.

## 9. Next steps (need Nick)

- Play 0.75.7. The journey log is still on, so I can count from it:
  - Match cards: enter, B out, LT/RT;
  - Settings: A-only entry;
  - Menu on Play, Match, AAR, Mods and pickers;
  - pause prompt bar;
  - one 720p or 1280x800 window.
- Then approve this report, or list fixes. **UX-02 Settings Consolidation does not start until you approve.** Its list so far: accept/discard, overlaps, profile scope.
