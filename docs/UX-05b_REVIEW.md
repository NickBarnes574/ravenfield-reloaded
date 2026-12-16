# UX-05b Input foundation and View button: review and checkpoint

Status: **accepted by Nick 14 Dec 15:31 UTC** ("good with moving to the next part of UX-05"). Checkpoint **0.85.0.2**.
Labels follow CLAUDE.md (Implemented / Built / Manually verified in game / Automated-test verified / Untested).

## 1. Build, commit, rollback

| | |
|---|---|
| Checkpoint | **0.85.0.2**, commit `e76100e` on `claude/project-thread-xli58f` (local tag `checkpoint-0.85.0.2`) |
| DLL | sha1 `86eb859ad106f3a239904af1ac5f293e2dd2b1d2`, `builds/0.85.0.2/`, installed on the laptop 14 Dec 15:1x UTC (sha1 verified) |
| History | 0.85.0 `ab7545a` → 0.85.0.1 `ec6b2d6` (hint pad-only, tour NRE, trace) → 0.85.0.2 `e76100e` (wall-clock hold) |
| Basis | UX-04 checkpoint 0.84.1 (`2abc6d9`) + UX-04 exit docs + the UX-05a developer diagnostics (Shift+F6 gameplay tour, input trace, bindings dump; dev only, no gameplay effect) |
| Rollback | 0.84.1 (`builds/checkpoint-0.84.1/`) → 0.83.10 → 0.82.22 → main `25c0d93` |
| Tests | `./tests/run.sh` ALL PASSED (new TapHold suite; Loading tips/death prompt updated) |
| Not merged | No PR. Desktop not updated (BazziteShare mount down) |

## 2. What changed (Implemented, Built)

- `TapHoldModel` (pure): one press resolves to exactly one Tap, Hold or Cancel. Hold fires once at the threshold while still down; a context change (foot / seated / dead), a menu taking over, focus loss or a disconnect cancels; after Hold or Cancel the press is ignored until release; a button already down when watching starts is not a press. 0.85.0.2 measures the hold on `Time.realtimeSinceStartup` (see 4.1).
- `ViewRouting` (pure): gameplay View = tap Tactical map / hold 0.40 s Deployment; death card press = Deployment at once; full map open = close on press; wheel open = ignored. Menus keep their meanings (deploy: presets, pause: Settings, Kit screens: More).
- **Consumed-until-release at pad level** (`Gamepad.Consume`): a press that opened or closed something reads as up everywhere (no Held, Pressed or Released) until physically released. Focus loss and a disconnect consume what was held.
- D1: no pad Spec Ops peek; tactical map opens on OBJECTIVES (already so); Tab keyboard peek and HUD mission panel unchanged.
- D2: on-foot D-pad up = fire mode on press. Seated D-pad up (seat 1, seat wheel) unchanged.
- D3: TacticalMap off + MapButton Toggle: tap = game map, hold = deployment. MapButton **Hold (legacy)**: map while View is held, hold D-pad up = deployment. No saved setting changed; Settings label "View button (tactical map off)" and description explain both.
- D6: transient hold hint (pill + Accent progress bar) after 0.12 s of a pending hold, pad only; opening Deployment never respawns (RESPAWN keeps its confirm).
- Labels: controller layout (View "Tactical map (hold: deploy)", D-pad up "Fire mode"), Controls reference, death card (View = Change loadout / Deploy screen; RT Redeploy unchanged), loading tips, the game's own "Change Loadout" prompt (hold View), mission preset description.

## 3. Verification

| Check | Status | Evidence |
|---|---|---|
| Tap View → Tactical map once, on release (taps 33-217 ms) | Manually verified (trace 0.85.0, 0.85.0.1) | `[view] tap after … -> tactical request` |
| View in Tactical map closes; press consumed, release swallowed | Manually verified | `tactical close (press consumed)` + `up Back … (consumed, swallowed)` |
| Hold on foot → Deployment once, release swallowed, presets not opened | Manually verified | `hold 400 ms in foot -> OpenLoadout`, release swallowed in deploy |
| Hold seated → Deployment | Manually verified (0.85.0.1) | `hold 400 ms in seated` |
| Death card View → Deployment at once, release swallowed | Manually verified (twice) | `death card press -> OpenLoadout (press consumed)` |
| Fresh View in Deployment → presets; in pause → Settings | Manually verified | PresetsScreen / SettingsTab contexts |
| RT on death card → redeploy unchanged | Manually verified | RT on deathcard, next frames on foot |
| D-pad up fire mode on press; seated seat 1 / step / seat wheel | Manually verified | `[firemode] DUp press`; seat wheel open/cancel |
| Exact boundary, repeated presses, cancel on context change / menu / focus loss | Automated-test verified | `tests/TapHoldTests.cs` |
| Context-change cancel in game, full map closed with View | Untested in game (Nick closed the map from the wheel) | — |
| 0.85.0.2 wall-clock timing feel | Untested in game (installed, no run since) | — |
| Keyboard bindings unchanged | Code-read (no SteelInput bind touched; hint pad-only) | — |
| Two-machine co-op | **Untested** (desktop mount down) | — |
| Shots 1080 + 800, Xbox / PS4 / PC glyphs | Captured (0.85.0 tour) | `shots/0.85.0/` |

## 4. Findings and deviations

1. **Frame-time sum ran slow (fixed in 0.85.0.2, unverified).** On the Proton laptop, summed `Time.unscaledDeltaTime` was about half of `Time.unscaledTime` (a hold counted 400 ms at 783 ms of game clock; a 717 ms press counted as a 317 ms tap). 0.85.0.2 uses the wall clock and the trace now logs both (`rt`, `dt`) to confirm. **Other holds (wheels 0.22 s, X use/exit, B prone, D-pad down) still sum frame time**; UX-05c should move them onto the same model.
2. Hold hint on keyboard showed an invented "M" (0.85.0); fixed (pad only).
3. PS4 "Share" glyph is tiny in the hold hint, death card and diagram (existing glyph asset). Outstanding, glyph art.
4. Tour artefacts: the second Battle tour stopped when the player died (fixed NRE); the full-map step shows HUD only.
5. Deviation (documented): the legacy hold-map mode keeps hold D-pad up for Deployment (D3 reconciliation), so D2 applies only outside it.
