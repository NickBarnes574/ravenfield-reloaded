# UX-03b Match and Rotation pilot: review pack

Status: **UX-03b pilot CLOSED.** Nick approved the design on 12 Dec 02:57 UTC, including the deviations in section 6 and the shared MenuNav focus fix. He confirmed all seven section 8 checks on 0.78.7 on 12 Dec 03:04 UTC. UX-03c has started. Stage D has not been started. Nothing is merged into main.

- Branch `claude/project-thread-1hxc7s` (base main 7668f61 = 0.77.4.5)
- Pilot build **0.78.7**: commit 5fb76f3, dll sha1 4cd63080, dist 509a793. It is installed on the laptop (sha checked). It is 0.78.6 plus the hover guard, and Nick verified it in game.
- Plan: B0 plan doc (approved 12 Dec 00:09 UTC)
- Package: `Reloaded_UX-03_Frontend_APPROVED.zip` (DESIGN_SPECIFICATION, IMPLEMENTATION_HANDOFF, ACCEPTANCE_CRITERIA, Visuals 01-14)

## 1. Releases

| Version | Commit | Content |
|---|---|---|
| 0.78.0 | 926dafe | Pure `WorkspaceModel` (tabs, primary actions, solo-only rotation gate, Done origin, return routing, rotation state words) with 57 tests. Undo for rotation remove. Map lists keep unknown lines (rule, default, entry and top-level lines are written back). |
| 0.78.1-0.78.4 | 48f0826 | Instant Action tabs Match / Rotation · N / Armies & Mutators. Shared `MatchBuilder` (Battlefield and Match Settings regions) used by Match and the entry editor. Nested More Match Settings. Rotation workspace. Dedicated entry editor. Armies & Mutators gets DONE. `MapLists.Start` refuses in co-op. The co-op lobby START MATCH launches the standalone match only. `MatchQueue.cs` removed. |
| 0.78.5 | b185bd2 | Fixes from the 1080p captures: Start Rotation (N) no longer wraps; the reason line shows only when Start Rotation is disabled; detail line spacing. |
| 0.78.6 | 60d06e0 | Fixes from the 1280×800 captures (section 4). |
| 0.78.7 | 5fb76f3 | Hover guard from the focus audit (section 7): the mouse only takes focus where the stick could. |

## 2. Captures

| Screen | 1920×1080 | 1280×800 |
|---|---|---|
| Match | 0.78.4 | 0.78.5 |
| More Match Settings | (not captured) | 0.78.5 |
| Rotation with entries | 0.78.4 | 0.78.5 |
| Entry editor | 0.78.4 | 0.78.5 |
| Save / Discard / Keep editing guard | 0.78.4 | 0.78.5 |
| Empty rotation | (not captured) | 0.78.5 |
| Armies & Mutators (DONE) | (not captured) | 0.78.5 |

Captures are in the project folder `docs/ux/UX-03/shots/0.78.4-1920x1080/` and `docs/ux/UX-03/shots/0.78.5-1280x800/`. No 0.78.6 captures exist yet. The 0.78.6 changes are small (section 4).

## 3. Verification

Status labels follow CLAUDE.md.

| Item | Status | Evidence |
|---|---|---|
| WorkspaceModel rules (primary, gates, Done origin, return routing, state words) | Automated-test verified | `tests/WorkspaceTests.cs` 57/57. Full `tests/run.sh` ALL PASSED on 0.78.6. |
| Unknown map-list lines survive load and save | Automated-test verified | MapListTests 41/41 |
| Undo remove | Automated-test verified. Menu item shown in game. | QueueTests. Journey log: "Undo remove" appears after a remove. |
| Start Match always standalone, with rotation entries present | Manually verified in game | 0.78.4: 3 entries queued, "Match: Coastline (Spec Ops)". 0.78.5: the same with 2 entries. |
| Co-op host: Rotation tab visible; Start Rotation disabled; lobby START MATCH launches the standalone match | Manually verified in game (host side) | 0.78.5 journey: Start Rotation (2) was clicked about 15 times with no launch. The lobby START MATCH then gave Lobby → Loading with the peer joined, standalone Coastline, and 2 entries left in the rotation. The guest side was not observed. |
| Entry editor guard (Save / Discard / Keep editing, Keep editing focused) and pending count | Manually verified in game | Shots at both resolutions. Journey: Discard returned to the Rotation tab. |
| Clear the rotation, with confirm (Cancel first); empty state | Manually verified in game | Journey and the 1280×800 shot |
| LB/RB and Tab across the three workspaces; B from Rotation returns to Play | Manually verified in game | Journey |
| Armies & Mutators shows DONE | Manually verified (visual) | 1280×800 shot. DONE was not pressed, so the return to origin is untested. |
| More Match Settings (nested rules, Configure flags, Teammates slider) | Manually verified (visual) | 1280×800 shot. Changed-from-default marking is untested in game. |
| Logs | Clean | No Reloaded warnings or errors in either run. Only vanilla font-atlas and shader lines, plus RavenM's startup packet line. |
| 0.78.6 and 0.78.7 fixes, hover focus (details follow, Del on the hovered row, Undo remove, pad from hover, disabled Start Rotation, modal ownership, empty-state buttons, subtitle) | Manually verified in game | Nick confirmed all seven section 8 checks on 0.78.7 (12 Dec 03:04 UTC) |
| Saved lists: Load / Save as / Update, with overwrite and dirty-replace confirms | Built, Untested | No saved-list action was taken in game. Use a disposable list when testing. |
| Change map, Duplicate, Move (Y and Ctrl+Up/Down), Add Maps vs Add to Rotation toasts | Built, Untested (only partly seen) | Menu items were seen in the journey. |
| Rotation playback end to end (Start Rotation in solo, return to the Rotation tab after the AAR) | Built, Untested | |

## 4. Found in the 1280×800 review, fixed in 0.78.6

1. **The details panel showed MATCH 01 while the ring was on 02**, and EDIT MATCH then opened Match 01. The cause was in MenuNav: mouse hover moved the ring but not `MenuNav.CurrentFocus`, which screens read. Now hover updates `CurrentFocus` and the region memory as well. This is a shared MenuNav fix, so on every screen the mouse-hovered item is now "the focused item" for keyboard shortcuts too. That matches what the ring shows.
2. **Empty rotation actions**: ADD MAPS had no icon and a different width from LOAD SAVED LIST. Both are now 280 px with icons. `KitControls.EmptyState` gained optional `actionIcon` and `actionWidth` parameters; its defaults are unchanged.
3. **More Match Settings subtitle** said "X resets a rule" while the keyboard footer showed Del. The subtitle no longer names a key; the footer names it for the active device.

## 5. Known limitations

- **Armies & Mutators still has pad-only hint text** ("A to pick another", "A to edit") under keyboard. This is pre-existing and belongs to Stage D (Armies & Mutators screen).
- **A disabled Start Rotation does nothing on click.** The reason ("Rotation playback is available in solo sessions only." / "Add at least one match to start.") shows beside it. Nick clicked it repeatedly in co-op, so a toast on click may help. This has not been changed, because it is a Kit interaction convention.
- **Rotation entries all play the live Armies & Mutators.** Stored preset references are kept, not shown (Decision 2). Per-entry armies remains a possible future feature.
- **Co-op rotation playback** is an outstanding future item (Decision 1).
- **The working rotation is session-only** (kept until you quit), as approved.
- **No 1920×1080 shots exist for** More Match Settings, the empty rotation or Armies & Mutators.
- **Co-op was observed on the host only.**
- **16:10 and 21:9**: only 1280×800 (16:10) was checked; 21:9 was not.

## 6. Material deviations (beyond those Nick approved 12 Dec)

- **Rotation tab label.** The tab is "ROTATION · N". This is the uppercase house style for tabs; the package shows "Rotation (N)".
- **Entry editor tabs.** The workspace tabs stay visible in the entry editor, and switching tabs runs the dirty guard first.
- **The MenuNav hover fix (section 4.1)** is cross-screen behavior, needed for details panels to follow the mouse.

## 7. Shared hover-focus change: audit

**Change.** `MenuNav.FollowMouse` already moved the ring (MenuNav's own `focus`) to the selectable under a moving mouse. A uses that `focus` for Click, and `KitScreen.OnInput` receives it too. Screens that read `MenuNav.CurrentFocus` did not see the move. 0.78.6 keeps the two in step, and also records the region memory. 0.78.7 accepts a hovered item only if `IsUsable` passes, which is the test the stick uses: active, interactable, inside the open modal, visible in its scroll viewport, and non-zero size.

The audit is a code read of every `MenuNav.CurrentFocus` reader (27 files). It has not been run in game yet.

| Area | Before 0.78.6 (mouse hover) | Now |
|---|---|---|
| Contextual actions (A, Click, OnInput, right-click) | A and OnInput acted on the hovered item; `CurrentFocus` readers acted on the last stick item | All act on the item under the ring. Right-click still targets the row clicked. |
| Keyboard shortcuts on the focused item (Del/X remove, F/Y move, Ctrl+Up/Down, R reset in Camera Tune, M More) | Could hit a different row than the ring showed | Hit the ringed row |
| Footer prompts (`Kit` Prompts(CurrentFocus)) | Showed the stick item's prompts | Show the hovered item's prompts |
| Details panels (Rotation, Armies, Mods, Presets, Team files, Deploy spawn, Briefing, Pickers) | Stayed on the stick item | Follow the ring |
| `OnDirection` / `SettingsPanel.Direction` | Left/right after a hover changed the old row's value | Change the ringed row |
| Region memory (LT/RT, Q/E) | Returned to the stick item | Returns to the hovered item |
| Duplicate entries | Rows map to WorkingQueue ids by row index, and each duplicate has its own id. The bug was the stale `CurrentFocus`, not the identity. | Two Coastline entries resolve to their own ids (MATCH 01 / 02); tested again in section 8 |
| Modal input ownership | A hover hit a modal's blocker first and stopped, so nothing changed | Unchanged, and doubly guarded: `IsUsable` rejects anything outside the modal root |
| Disabled controls | A hovered disabled button took the ring, then lost it after 0.25 s to the top-left default | Hover leaves the ring where it is |
| Controller navigation | The stick moved from the hovered item (the `focus` already followed the mouse) | Unchanged. A pad user who doesn't touch the mouse sees no difference, because hover needs mouse movement of more than 3 px or a click. |
| AAR countdown pause | It pauses only after a click, wheel or stick move within 0.3 s, never on mouse drift | Unchanged |
| `Kit.Push` returnFocus | Returned to the stick item | Returns to the ringed item |

**Residual (accepted):** mouse movement still moves focus while a value row is in edit mode (`editing`); that was true before 0.78.6 and the edit ends as it did.

## 8. Verification still needed on 0.78.7 (Nick)

1. Rotation with 2 entries of the same map: hover 02 with the mouse. The details should show MATCH 02, and EDIT MATCH should open Match 02.
2. Hover row 02, then press Del (keyboard). The toast should say "Removed match 02 (...)". More (M), then Undo remove, should put it back in place 02.
3. Hover a row, then use a pad (D-pad down). The ring should move from the hovered row.
4. In the co-op lobby or with an empty rotation, hover the disabled Start Rotation. The ring must not jump.
5. Open View/More (the ActionMenu) and move the mouse over the screen behind it. The ring must stay inside the menu.
6. Empty rotation: ADD MAPS and LOAD SAVED LIST have the same width and both have icons.
7. More Match Settings subtitle: no "X resets"; the footer names the reset key.

## 9. Next (approved 12 Dec 02:57 UTC, after the section 8 check)

UX-03c: map browser and saved map lists. It keeps the persistence formats and the standalone draft, the working rotation, saved lists and stable entry identities. It carries these approved refinements, which are not a pilot redesign:
- **Button alignment.** A shared centered icon-and-label alignment variant.
- **Rotation details.** Structured label/value rows.
- **Match rules.** Only the rules relevant to the selected mode.
- **Launch reasons.** A more prominent disabled-launch reason.
- **Battlefield data.** Real metadata and team colors where available.
- **Architecture.** Direct navigation and Kit 2.0 stay as they are.

No Stage D and no merge without Nick's approval.
