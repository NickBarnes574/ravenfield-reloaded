# UX-03b Match and Rotation pilot: review pack

Status: **pilot complete, STOPPED for Nick's review.** UX-03c, D and E have not been started. Nothing is merged into main.

- Branch `claude/project-thread-1hxc7s` (base main 7668f61 = 0.77.4.5)
- Pilot build **0.78.6**: commit 60d06e0, dll sha1 af00e3cd, dist ec2125c. It is installed on the laptop (sha checked) and has not been run in game yet.
- Plan: B0 plan doc (approved 12 Dec 00:09 UTC)
- Package: `Reloaded_UX-03_Frontend_APPROVED.zip` (DESIGN_SPECIFICATION, IMPLEMENTATION_HANDOFF, ACCEPTANCE_CRITERIA, Visuals 01-14)

## 1. Releases

| Version | Commit | Content |
|---|---|---|
| 0.78.0 | 926dafe | Pure `WorkspaceModel` (tabs, primary actions, solo-only rotation gate, Done origin, return routing, rotation state words) with 57 tests. Undo for rotation remove. Map lists keep unknown lines (rule, default, entry and top-level lines are written back). |
| 0.78.1-0.78.4 | 48f0826 | Instant Action tabs Match / Rotation · N / Armies & Mutators. Shared `MatchBuilder` (Battlefield and Match Settings regions) used by Match and the entry editor. Nested More Match Settings. Rotation workspace. Dedicated entry editor. Armies & Mutators gets DONE. `MapLists.Start` refuses in co-op. The co-op lobby START MATCH launches the standalone match only. `MatchQueue.cs` removed. |
| 0.78.5 | b185bd2 | Fixes from the 1080p captures: Start Rotation (N) no longer wraps; the reason line shows only when Start Rotation is disabled; detail line spacing. |
| 0.78.6 | 60d06e0 | Fixes from the 1280×800 captures (section 4). |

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
| 0.78.6 fixes | Built, Untested | Nothing has been run on 0.78.6 yet. |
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

## 7. Next

Waiting on Nick's pilot verdict. After approval: UX-03c (map browser and saved lists), then D, then E with `UX-03_EXIT_REPORT.md`. Nothing is merged and nothing starts before that.
