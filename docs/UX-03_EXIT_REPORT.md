# UX-03 Frontend Redesign: exit report

Status: **Waiting for Nick's final UX-03 acceptance.** Nothing has been merged into main, and UX-04 has not been started.

Labels follow CLAUDE.md:
- **Automated**: automated-test verified.
- **Observed**: manually verified in game, with evidence (logs, journey or shots) read by Claude from Nick's machines.
- **User-reported**: Nick reported the result, but there is no log or shot of it.
- **Untested**: built but not seen working in game.

## 1. Build and commits

| Build | Commit (branch `claude/project-thread-1hxc7s`) | DLL sha1 | Status |
|---|---|---|---|
| **0.81.0** UX-03e refinements | `7859191` | `20470ee9` | **Validation build.** It ran in game as combined **0.81.0.90** (`7859191` + arcade HUD `8da320c`, sha1 `0e160ca0`) on both the laptop and the desktop, 12 Dec 08:43 to 09:01 local. |
| 0.81.1 NEXT MAP in the pause menu (Nick's 13:53 request) | `1cdfd80` | `484a3b00` | Automated (Pause 39/39). Installed as combined 0.81.1.91 on both machines at 14:02 UTC. **Untested** in game. |
| 0.81.2 live lobby first-focus keep-alive | `bbb4911` | `4b2efb18` | Automated (all suites). The HUD thread built combined 0.81.2.91 (sha1 `83d7dec2`), which is not installed yet. **Untested** in game. |

- Base: main `7668f61` (UI Kit 2.0 checkpoint 0.77.4.5).
- The branch also contains two fixes that Nick verified on 12 Dec: the AAR underwater tint fix (`d813de4`) and the deploy-loader fix (`3654c44`).
- From 0.81.0 to 0.81.2 only `CoopLobby.cs`, `Extras.cs`, `PauseModel.cs` and `Plugin.cs` changed. Every other screen in this report is the same code that ran in the validation run.
- The arcade HUD and radio work is kept outside this milestone. It exists only in the combined test builds made by the HUD thread, never in this branch.
- Plain DLLs are in the project folder under `builds/0.81.0/`, `0.81.1/` and `0.81.2/`.

## 2. Automated regression (0.81.2, `tests/run.sh`)

**ALL PASSED.** The build compiles with 17 warnings, all of them pre-existing CS0649 warnings for unassigned fact fields.

The suites most relevant to UX-03:

| Suite | Result |
|---|---|
| Workspace (Match / Rotation / Done / launch rules) | 78 checks, 0 failed |
| StageD (army cards, mutator views, lobby model incl. `StartPrompt`, Play model) | 80/80 |
| Queue | 60/60 |
| MapLists | 53 |
| MapQuery | 63/63 |
| Find | 39/39 |
| Pause (incl. NEXT MAP label/confirm/order) | 39 |
| Kit | 101 |
| UiRules | 404 |
| Tokens | 377 |
| Prompts | 39 |
| CoopEntry / CoopMatch / CoopLoad / CoopInsert | 77 / 54 / 29 / 30 |
| Settings / SettingsMeta / SettingsDraft / SettingsGuard / SettingsLayout / ProfileMigration | 207 / 64 / 33 / 47 / 1439 / 150 |
| Aar / AarList | 57 / 70 |

All other suites passed too: Loadout, Keyboard, Spawn, Equipment, Presets, Art, HUD, Objective, Vehicle, Wheel, Tactical, Loading, Startup, Briefing, Army, Mods, About, SeatCaps, RadioScript, Camera, ControlsRef, PlayerTag, MapMarker, Blackout, Perf, VehicleFrame, SeatStep, CamOverride, Motion and Interaction.

## 3. UX-03e refinements

| Refinement | Result | Evidence |
|---|---|---|
| Live lobby first focus without mouse interference | **0.81.0: not fixed.** In the live host lobby the ring landed on the LOBBY tab about 1.5 s after opening, even though first focus is now chosen from `LobbyModel` (journey 08:58 session). **0.81.2 keeps asking for the first focus for up to 3 s** while focus is on the tab row or nowhere, and stops on any mouse move. Untested. | journey; preview lobbies start correctly (tour) |
| Mutator config persistence across a restart, without loading a preset | **Observed (indirect) + user-reported.** Session 08:31: How Big 4 → 4.4. After the restart, the tour shows "1 enabled of 11", and the preset bar shows "DEFAULT (MODIFIED)". No preset was loaded in between. Nick: "Nothing felt off". | `010-armies-mutators`, `011-mutators-all` shots; journey |
| Focus back to SAVE PRESET after the game's save page | **Observed** | journey 126.21 "ArmiesScreen FOCUS SAVE PRESET" |
| Long Workshop mod names | **Observed.** "SteelFront: Project Raven (Official Vehicles, Skins, Weapons mod)" wraps to two clean lines in the details at both resolutions. | `022` / `059-mods-long-name` |
| Honest footer prompts for a blocked launch | **Observed (visual).** In the live host lobby with the guest ready, "Start match" shows next to an enabled START. Blocked states omit the prompt (`LobbyModel.StartPrompt`, automated). The Play footer shows Quick Play only when that row can launch. | `lobby-live-host`, `014`–`019` lobby previews |
| Understated empty details (mutator manager, saved lists) | **Observed.** The mutator manager shows "No mutator selected" when a filter leaves no rows. Saved Map Lists shows its empty-list state ("No saved map lists yet") with "No list selected" in the details (correction 12 Dec: an earlier version of this report wrongly said this state wasn't captured). | `013` / `050-mutators-filtered-empty`, `009` / `046-saved-lists` |
| Simpler army summary | **Observed.** The rows now read Soldiers "Default", Weapons "148 · 114 from mods", Vehicles "14", with empty slots mentioned only when there are some. | `010` / `047-armies-mutators`; StageD tests |
| NEXT MAP (added after Nick's 13:53 note; END MAP LIST unchanged) | **Automated, untested in game** | PauseTests |

## 4. Acceptance criteria coverage

Evidence from earlier stages is reused where the code hasn't changed since. The stage reviews are `UX-03b_PILOT_REVIEW.md`, `UX-03c_REVIEW.md` and `UX-03d_REVIEW.md`; Nick approved each one.

| AC | Status | Evidence |
|---|---|---|
| 01 Baseline / plan reconciled | **Done** | B0 plan doc approved 12 Dec 00:09 UTC; `UX-03d_PLAN.md` reconciliation |
| 02 Match defaults, no queue column, Start Match always single | **Observed + Automated** | 0.78.4/0.78.5 launches with 2–3 rotation entries stayed standalone; Workspace tests; final shots `002` / `039` |
| 03 Start Rotation plays working entries only; empty disabled with reason | **Observed + Automated** | 0.78.7 checks; 0.81.0.90 run started a 2-entry rotation; Workspace tests |
| 04 Add configured match, count updates, no auto tab switch | **Observed** (UX-03b approval) + Automated | 0.78.x journeys; Nick's pilot approval |
| 05 Dedicated entry editor: save/cancel/dirty guard, stable entry id | **Observed** + Automated | Save/Discard/Keep guard shots; 0.78.7 checks 1–2 (duplicate maps) |
| 06 Empty/populated/long/missing rotations; remove/reorder/reset; focus | **Observed** (empty, populated, clear, remove + undo); Move by keyboard **partly seen** | UX-03b sec 3 + sec 8 |
| 07 Pilot captures both resolutions; owner approval before C/D | **Done** | Nick approved pilot 02:57 UTC, closed 03:04 UTC |
| 08 Shared browser: standalone and replace; batch mark/add/cancel; selection vs focus | **Observed** | UX-03c acceptance (7 tests); final shots `004`, `007`, `008` |
| 09 Search/filter/sort/favorites/recent/random; long names; no overflow | **Observed** | UX-03c acceptance; fact-row clip fixed in 0.79.1 |
| 10 Saved lists: load copy, dirty confirm, save as/update/rename/delete; old files intact | **Observed** | UX-03c sec 3 journey + acceptance; original list backed up |
| 11 Army overview, team editor + presets, Done returns origin | **Observed** | UX-03d sec 7.2; SAVE PRESET focus fix observed on 0.81.0.90 |
| 12 Mutator search/filter/toggle/count/config; persistence | **Observed** (UX-03d 7.2) + **indirect** persistence (sec 3) | shots `011`–`013` |
| 13 Co-op host/join, ready/unready, blockers, host launch, guest read-only, return | **Observed** (both machines). The guest leaving the lobby was not seen in the logs. | sec 5 |
| 14 Play routes, Quick Play summary/launch, fallbacks | **Observed** (Quick Play launch, UX-03d). Campaign route and native fallback: **not exercised** in UX-03. | `020` / `057-play` |
| 15 Mods: enable/disable, reload, Workshop/Editor, no data loss | **Observed** (Workshop, Map Editor, navigation; long names). Enable/disable is the existing v0.65 screen and was not re-exercised in UX-03. | UX-03d 7.2 |
| 16 Lifecycle: rotation advance exactly once, final entry, return | **Partly.** A rotation started and END MAP LIST ended it at 1 of 2, which Nick observed. Advancing to map 2, the final entry and NEXT MAP are **untested** on the final build. The AAR list flow itself was verified on 0.62.x and is unchanged apart from the tint fix. | journey; Nick's 13:53 note |
| 17 Controller contract, prompts, one input owner, modal isolation, mouse/keyboard parity | **Observed** | 0.78.7 hover/modal checks; UX-03d pad and mouse passes; glyph gallery shots for Xbox/PS/keyboard |
| 18 1920×1080 and 1280×800 same build; other sizes | **Observed** for 1080p and 800p (74 tour shots + 4 live). **Untested**: 720p, 1440p, 21:9, large UI scale. | sec 6 |
| 19 UX-01/02 and UI Kit regressions | **Automated** (settings, profile, kit, token suites). No settings code changed since the 0.77.4.5 checkpoint. The HUD thread's settings captures on the same build were taken, but Apply/Discard was not re-run in UX-03e. | `git diff 7668f61..bbb4911` |
| 20 Full suite, exact build, limitations, performance, shots, exit report, owner acceptance | **This report.** Performance was **not measured** in UX-03. Owner acceptance is pending. | |

## 5. Live co-op (0.81.0.90, laptop host + desktop guest, 08:58 local)

| Step | Result |
|---|---|
| Host session, guest joins with matching version | **Observed** (after the HUD thread brought the desktop to 0.81.0.90) |
| Guest readies up; host START enabled with "Start match" prompt | **Observed** (live host shot) |
| Host launches Spec Ops (Citadel); insert; squads split | **Observed** (both logs) |
| END MISSION returns both players to the lobby | **Observed** (both logs: Returning → Lobby) |
| Guest leave / disconnect | **Not seen** in the logs |
| Logs | No Reloaded errors on either machine. RavenM logged the known "Packet failed to send: k_EResultInvalidParam" line, and the desktop logged k_EResultNoConnection at match end. Neither is new. |

## 6. Final same-build screenshots

The zip holds 78 shots from build 0.81.0.90:

- `1920x1080/` (37) and `1280x800/` (37): one capture tour run (Shift+F6). It covers Match, More Match Settings, three browser modes, Rotation, the entry editor, Saved Lists, Armies & Mutators, the mutator manager (three filter states), six lobby previews, Play, Mods (including the long name) and the Kit gallery. Numbering starts at 002 because the rotation wasn't empty, so the tour skipped the empty-rotation shot.
- `live/`: the live host lobby (laptop) and the live guest lobby (desktop), at both resolutions.

0.81.1 and 0.81.2 change no captured screen; NEXT MAP appears only in a running map list's pause menu.

## 7. Known limitations and deferred items

1. **NEXT MAP and rotation advance** (AC16) are untested in game. A short check is needed: start a 2-map rotation, pause, NEXT MAP, confirm.
2. **The live lobby first-focus fix** (0.81.2) is untested. Check: open a live lobby and use only the pad.
3. The guest leaving the lobby was not observed.
4. 720p, 1440p, 21:9 and large UI scale were not captured.
5. No performance measurement was made for the new screens.
6. Co-op rotation stays out of scope. Start Rotation is disabled in co-op, by decision.
7. Entries' stored presets are not applied; all entries use the live Armies & Mutators, by decision. Per-entry armies are future work.
8. The capture tour (Shift+F6) stays as a developer-only tool. It doesn't save files, and it restores the resolution and screen afterwards.
9. The Kabar rocket launcher bug is being handled separately, outside UX-03.
10. The arcade HUD and radio work is not part of this branch.

## 8. Next

Stop for Nick's final UX-03 acceptance. After that: open the PR to main (no merge without approval), then UX-04 only when Nick says go.
