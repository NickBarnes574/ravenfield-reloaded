# UX-04 Loadout, spawn and presets: technical reconciliation and plan (UX-04a)

Status: **Plan for approval. No code has been written.** Source: `Reloaded_UX-04_Controller_First_Proposal.zip` (revision 2), copied to `docs/ux/UX-04/package/`. Baseline: UX-03 branch at 0.81.3 (`1ecce7b`). The Arcade HUD (PR 68) is not merged yet.

## 0. Progress (roadmap)

| Stage | Builds | Status |
|---|---|---|
| UX-04a plan | — | Approved 13 Dec 00:36 UTC (D0–D6) |
| UX-04b deployment | 0.82.0–0.82.22 | **Approved** 13 Dec 13:24 UTC. Checkpoint 0.82.22, commit `ab3aca9`, DLL `builds/checkpoint-0.82.22/`. Review `docs/UX-04_DEPLOYMENT_REVIEW.md` |
| UX-04c equipment browser | 0.83.0–0.83.10 | **Approved** 13 Dec 20:03 UTC (all checks passed incl. final Start behavior and two-machine co-op). Checkpoint 0.83.10, commit `0444ca7` (code `135a62e`), test DLL sha1 `757ac52c`, `builds/checkpoint-0.83.10/`. Review `docs/UX-04c_REVIEW.md` |
| UX-04d preset management | 0.84.0–0.84.1 | **Approved** 13 Dec 21:02 UTC. Checkpoint 0.84.1, code `2abc6d9`, test DLL sha1 `569cb920`, `builds/checkpoint-0.84.1/`. Review `docs/UX-04d_REVIEW.md` |
| UX-04 exit | — | **UX-04 closed** 13 Dec 21:02 UTC (Nick went straight to UX-05; no UX-04e). Exit report `docs/UX-04_EXIT_REPORT.md`. Not merged into main |

Deferred from UX-04c to the Content Loading & Performance backlog (Nick, 13 Dec): equipment browser cold open (1.5 s for
475 items), row prewarming, pool memory. Native Linux Workshop shader compatibility stays unresolved and documented
separately (Proton is a workaround).

## 1. Verdict

Every part of the proposal can be built with Kit 2.0, MenuNav regions and the game's own deploy calls. Nothing needs new networking, new gameplay or a new spawning rule. Three things in the visuals clash with native rules or the accepted spec, and those are listed as decisions in section 6:

- **Contested points.** The visual shows a contested point as "unavailable". The game lets you deploy at a contested friendly point, so the list will say Contested but keep it deployable.
- **LT/RT.** On the deploy screen LT/RT zoom the map today. Using them for regions means zoom moves to another input.
- **White map focus ring.** This is a map-only exception to the accepted orange focus ring, so it needs your sign-off (CLAUDE.md: ask, don't invent).

**Spawn preview:** not supported. Ravenfield has no spawn camera, so a preview would be a new camera system. The plan doesn't build one, as the package asks.

## 2. What the game actually does (read from EA41 code)

| Topic | Native behavior | Consequence for UX-04 |
|---|---|---|
| Deploy button | `LoadoutUi.OnDeployClick`: when alive it kills the player and stays on the deploy tab. When dead it hides the screen and sets `hasAcceptedLoadoutAfterDeath`. The actual spawn happens at the next spawn wave (`allowAutoWaveRespawn`). | Menu deploy just calls this, so timers and waves stay native. Alive = RESPAWN, which keeps the existing confirm. |
| Destination | `MinimapUi.SelectedSpawnPoint()`: the chosen point if it's ours, otherwise the first front-line friendly point in array order. If the chosen point is lost while you wait, the game **reopens the deploy screen** rather than switching points. | Matches the spec ("never silently change destination"). The deploy button must name the real fallback point when nothing has been chosen (it already does). |
| Choosing | `MinimapUi.SelectSpawnPoint(sp)` only sets the field. `playerCanSelectSpawnPoint` gates it. | One confirmed identity for the list, the map and the button already exists. |
| Eligibility | Reloaded `SpawnModel.CanDeploy` = owner is your team. Contested friendly points are deployable. | The list doesn't invent restrictions (decision D3). |
| Death card | Reloaded death card: RT = Redeploy at the same point without opening the deploy screen. Hold D-pad up = change loadout (opens deploy). | The 1-press ordinary respawn already exists and stays. |
| Battle Plan | `LoadoutUi.ShowTacticsTab`. The minimap is re-pinned to the strategy screen. LB/RB switch tabs. | Unchanged. Map zoom resets on tab switch (existing patch). |
| Picker | Slot buttons open the game's `WeaponSelectionUi`. Reloaded's `EquipmentBrowser` (KitScreen) covers it, and picking calls `LoadoutUi.WeaponSelected` / `CancelWeaponSelection`. The game hides the map while a picker is open. | A loadout editor can stack on the same Kit path. Equip semantics don't change. |
| Large gear | The game swaps gear 4 and 5 for one large button when large gear is equipped. | The strip and editor show one "Gear 4 + 5" row from the game's real slot state. |
| Extra slots | Reloaded grenade (5) and binocular (6) slots, each optional (`Loadout.*SlotWeapon`). | Shown only when enabled. |
| Equipment data | `EquipItem`: damage, pellets, fire rate, magazine, spare ammo, reload, zoom, auto. Each is null when the weapon doesn't list it. Tags = the game's weapon tags. Pack = source. | Enough for real fact rows. No invented categories. |
| Presets | `BepInEx/Reloaded/Loadouts/<id>.txt` plus `_memory.txt` (army defaults, last used). Applying never changes the saved file. Unavailable slots keep the current item after a confirm. The editor already uses a draft with Save/Cancel and a discard guard. | Formats stay as they are. Most of the D workflow exists. The gaps are the save flow and the layout. |
| Co-op | `CoopLoad` holds the first deploy behind the loading barrier (a prefix on `OnDeployClick`). Spec Ops insert = READY. Loadout and spawn are local to each player. | Menu deploy must go through the same prefix. No network change. |

## 3. Current controller bindings on the deploy screen

A select · X jump to loadout · Y jump to spawn list (Spec Ops: mission) · View presets (keyboard M) · LT/RT map zoom (keyboard Q/E, mouse wheel) · Start focuses DEPLOY first, then a second Start deploys · Enter on the keyboard deploys directly · LB/RB Deploy / Battle Plan · B: alive closes the screen, dead opens pause. Initial focus is MenuNav's generic default (the top-most, then left-most control), not the spawn list.

## 4. Baseline input counts (derived from code, to be confirmed from your journey log)

Counted as controller presses from the screen opening. n = rows between the focused row and the target, k/m = D-pad steps.

| Journey | Today | Proposed target |
|---|---|---|
| J1 Ordinary respawn, same point | Death card: **RT = 1**. From the deploy screen: **Start, Start = 2** (Enter = 1 on keyboard) | Death card 1 (unchanged). Deploy screen: **Start = 1** |
| J2 Alternate spawn | Y, n×D-pad, A, Start, Start = **4 + n**. Without Y the route crosses the map. | n×D-pad, A, Start = **2 + n** (list focused on entry) |
| J3 Change one weapon | X, k×D-pad, A, then in the browser LB/RB t + m×D-pad, A, then Start, Start = **5 + k + t + m** | RT to the strip, k×D-pad, A, m×D-pad, A, Start = **4 + k + m** (t falls if tags are a side rail) |
| J4 Apply existing preset | View, p×D-pad, A (+1 confirm if a slot is unavailable), Start, Start = **4 + p** | View, p×D-pad, A, Start = **3 + p** |

These numbers come from reading the code. Before any UI change, 0.82.0 records the real counts from the journey log (`ux-journeys.txt`, with UX-01 INPUT/FOCUS/SCREEN events) on a short baseline run of the four journeys. If your existing log already holds deploy sessions, I'll take the numbers from there instead.

## 5. Plan (small builds, stop at each gate)

| Build | Content | Gate |
|---|---|---|
| **0.82.0 B0** | No UI change. In-match capture tour (Shift+F6 on the deploy screen: Deploy, Battle Plan, equipment browser, presets, preset editor, at 1920×1080 and 1280×800, then restores everything). Baseline journey run → before counts + before shots. | Baseline zip |
| **0.82.1 B1** | `DeployModel` (pure, tested): regions, focus vs confirmed state per spawn row and marker, initial focus rule (last confirmed valid point → native default → first available action with a reason), deploy-gate reasons, list contents and order. | Tests |
| **0.82.2 B2 pilot** | Deployment layout per visuals 01/02: header (title, Deploy/Battle Plan tabs, score), map left, spawn list + selected-spawn summary right, compact loadout strip below, one footer. List-first focus on every entry and after death. LT/RT regions (List / Loadout strip / Map, Map skipped when not useful). Start deploys directly (respawn keeps its confirm, co-op barrier kept). A on a strip slot opens that slot's picker. Y opens the loadout editor (placeholder = the existing slot path until C). View opens presets. Marker states: focused, selected, both, unavailable with reason. Spec Ops keeps its briefing in the list area. Same-build captures at both resolutions, after counts. | **STOP for review** |
| 0.83.x C | Loadout editor (visual 04: ordered native slots, large gear row, extra slots, A opens picker and returns to the same row, Done/B back to origin). Equipment list (visual 03): list rows with thumbnail, name and source; left rail Collection (All / Favorites / Recent) + Game tags; Source and Sort as separate controls; search; current vs focused; details as real fact rows; A equips once, B cancels. A list mode of `EquipmentView`, so the team editor's grid stays as accepted. Measure open time with a large library before changing caching. | Review |
| 0.84.x D | Preset manager per visual 05 (list + preview, explicit Apply, Edit / Rename / Duplicate / Delete as visible actions). One Save form (name + army scope + default) replaces keyboard → optional dialog. Missing/restricted slots stated before apply. Disposable preset fixtures, legacy files and `_memory.txt` checked. | Review |
| 0.85.x E | Full regression against acceptance criteria 1–10, two-machine co-op, both resolutions, final counts, `UX-04_EXIT_REPORT.md`. | Final acceptance |

Out of scope throughout: classes, progression, squad or vehicle spawning, Battle Plan/Tactical Map merge, HUD, networking.

## 6. Decisions needed

- **D0 Base.** UX-03 (branch, no PR yet) and the HUD (PR 68) are both unmerged. *Recommend:* merge both into main first, so UX-04 starts from the post-merge checkpoint the package assumes.
- **D1 Region shortcuts.** *Recommend:* LT/RT cycle List / Loadout / Map, the same as the UX-01 Match pilot. Zoom moves to the right stick (up/down) while the map region is active. The mouse wheel keeps zooming. Keyboard Q/E become region keys (as on Match) and +/− zoom. *Alternative:* keep LT/RT zoom and use Y loadout + X map focus.
- **D2 Map marker focus.** *Recommend:* approve the white map-only focus ring + white selected check as a documented exception, because an orange ring is hard to tell from the red team's markers. The list keeps orange focus + the green Selected label.
- **D3 Contested points.** *Recommend:* show a "Contested" warning but keep them deployable (native rule). The list shows friendly points only. Enemy and neutral points stay on the map as non-actions.
- **D4 Start = deploy in one press.** *Recommend:* yes. While alive it opens the existing Respawn confirm.
- **D5 Equipment details.** *Recommend:* real values with units as label/value rows. Drop today's relative stat bars, which are scaled to the best item in the list and could read as an invented rating.
- **D6 Save preset.** *Recommend:* one form (Name opens the keyboard, army scope selector, Save/Cancel), replacing keyboard-then-dialog.
