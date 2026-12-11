# UX-02 Settings Consolidation: reconciliation and technical plan

Date: 11 Dec 2026. Baseline: **Reloaded 0.75.8** (`54de304`), RavenM `3d023d5`, EA41. Branch `claude/project-thread-d9iy4p`.
Status: **plan for review. No UX-02 code has been written.** The eight design decisions are approved; this document is the technical plan Nick asked to review first.

Evidence used: the approved package (design spec, both CSVs, 6 visuals, prompt, acceptance criteria), `UX_CURRENT_STATE.md` (0.74.8), `UX-01_EXIT_REPORT.md`, the repository at `54de304`, and read-only copies of the laptop's `nick.ravenfield.controller.cfg`, pad profile `Xbox_Series_X_Controller.txt`, `RavenfieldReloaded.vehicle-cameras.json` and Unity `prefs` (11 Dec). Nothing on the laptop was changed.

## 1. Reconciliation result

| Check | Result |
|---|---|
| Registered rows | **202 = 202.** 166 Reloaded rows and 36 native rows; every CSV identifier matches a live key. The 42 camera rows resolve to `Camera.<Type>Cam<Row>` (for example `Camera.HelicopterCamFOV`; `Light vehicle` = `Light`). |
| Added since the inventory | **One hidden key:** `Debug.UxJourneyLog` (UX-01, default off). No visible rows added. |
| Removed since the inventory | None. |
| Changed since the inventory | No key, default, range, category, Advanced flag, apply timing or menu-only rule changed (`git diff f2c11d6..54de304` on ModSettings, SettingsCore, GameSettings, Profiles, every `Bind`). UX-01 changed only how rows are operated (direct toggles/steps, A-only category entry). |
| Hidden entries | **98 = 97 + UxJourneyLog.** 69 bound but not shown (stored data, legacy migration sources, developer), 29 orphans (in the file, no longer read). All preserved. |
| Key source of truth | Every `Bind` in source (145 literal + computed camera/HUD loops) is present in the laptop cfg with its type and default. |

Reconciled tables (verified ids, store, type, code default, laptop value, profile membership today and proposed): `docs/ux/UX-02/SETTINGS_RECONCILED.csv` and `HIDDEN_RECONCILED.csv` in project files.

Corrections to the package:
- **Native defaults** are not in any file. The game reads `PlayerPrefs` with the scene component's `defaultValue` as fallback (`OptionToggle.Load`). They can only be verified at runtime; Stage A dumps them.
- The visuals use blue switch toggles and continuous slider bars. The design system has neither (toggles show `‹ On ›`, numbers step). Per "visuals are intent", the plan uses existing `KitValueRow` rows. A slider bar is a new component and is **not** planned unless you ask for it.
- "HUD opacity", "Safe area", "Vehicle HUD" in visual 03 are real keys (`Hud.HudOpacity`, `Hud.SafeArea`, `Hud.VehicleHud`); nothing in the visuals requires an invented setting.

## 2. What the code actually does today (verified)

### Storage

| Store | What | When written |
|---|---|---|
| BepInEx cfg `nick.ravenfield.controller.cfg` | All 166 Reloaded rows + 98 hidden | **On every change.** `SaveOnConfigSet` is on (never disabled), so each left/right press rewrites the file. Again on Settings close. |
| Pad profile `…controller.profiles/<pad>.txt` | Copy of the cfg minus sections Settings, Debug, Camera | On pad change, Settings close, quit. Loaded when a different pad model connects. |
| Unity PlayerPrefs (`prefs` on Linux) | 36 native rows (`d_`/`t_`/`s_`) | `Options.Save()` when Settings closes (only if a native row changed). Also saves key bindings (`SteelInput.SaveConfiguration`) and re-applies all options; in a match it hides the game's own Options canvas. |
| `RavenfieldReloaded.vehicle-cameras.json` | Per-vehicle camera overrides | From the pause CAMERA panel. |
| `BepInEx/Reloaded/…`, `RavenM.cfg` | Map lists, presets, co-op | Not settings; untouched by UX-02. |
| Other writers | `ExtraSlots` calls `Cfg.Save()`; the BepInEx Configuration Manager (F1) is installed and writes the same cfg | Outside any settings session. |

### Behavior findings that drive the plan

1. **Pad profiles leak global data (high).** A profile is "everything except Settings/Debug/Camera". Nick's Xbox profile holds 141 keys; **90 should be global**: favorites, recents, map/mod/mutator filters, last map list, Spec Ops callsign (Game), loadout slot weapons (Loadout), keyboard keys, all HUD, reticles, interface, map lists, markers. Connecting a second pad model would load that pad's older favorites and HUD. A profile missing a key keeps the previous pad's value.
2. **Toggle rows that lie (high).** Pad aim/crouch/sprint only follow Reloaded's row while the game's own toggle is off (`Plugin.cs:332/416/486`). On the laptop, native *Toggle Crouch* is **On** and Reloaded *Crouch Button* is **Hold**: the pad actually toggles, while Settings says Hold.
3. **Menu music is silent while the row says 80%.** `MenuMusicVolume` is multiplied by the game's music volume, which is 0 on the laptop.
4. **HUD preset Detailed = Standard** (`HudLayout.Shows`), so normalizing Detailed to Standard changes nothing effective.
5. **Hitmarkers and prompts have two gates**: native `t_Hitmarkers` / `t_ControlHints` and Reloaded `Hud.ShowHitmarker` / `Hud.ShowPrompts` (AND).
6. Reloaded changes apply live today (readers read `ConfigEntry.Value` each frame); native changes already wait for `Options.Save`. So "live preview" exists for Reloaded rows; what's missing is a draft and a revert.

## 3. Architecture

### 3.1 Settings metadata (one table, pure)
`SettingsMeta.cs`: one entry per id (all 202 rows + 98 hidden), holding category/group, Advanced, scope (Global / Pad / Stored data / Developer / Legacy), preview policy (Live / Deferred), apply timing, menu-only reason, dependency (`DependsOn` + reason text), and help. `ModSettings` reads it instead of its switch statements. A test fails if any bound key has no entry, so a new key can't slip in unclassified.

### 3.2 Transaction (pure model + thin adapter)
- `SettingsDraftModel` (pure, tested): baseline and draft values by id, `Dirty`, `Changed(id)`, `Discard()`, `Plan()` (ordered writes per store), `Commit(results)`. Reset = a draft edit; "revert to committed" is separate.
- `SettingsSession` (adapter), opened with the Settings screen:
  - Sets the cfg's `SaveOnConfigSet = false` for the session, so nothing reaches disk until Apply. A crash while dirty leaves the files as last applied.
  - **Live** rows (most Reloaded rows: sensitivities, HUD, reticles, camera) write the in-memory value for preview; Discard puts the baseline back.
  - **Deferred** rows (menu-only screens, next-launch, profile switch, frontend/fallback switches, native rows) keep their value only in the draft until Apply.
  - Native rows already wait: Discard restores `value` and clears `valueChanged`.
- **Apply** (Menu, or "Apply & exit"): validate all → write Deferred values → `cfg.Save()` once → write the pad profile (allowlist) → `Options.Save()` only if a native row changed → new baseline, stay in Settings. If a write throws: keep the draft, show what failed, put the cfg back to the last good values. No claim of cross-store atomicity.
- **Exit**: clean B leaves. Dirty B at category level opens `ActionMenu` "Apply & exit / Discard & exit / Keep editing", focused on Keep editing. B inside a group still steps out one level.
- While dirty, a pad model change is held until the session ends (no silent profile swap). Other writers keep working: Discard reverts only drafted ids, then saves the file so their changes persist.
- UI: "n unsaved changes" in the header, a "Changed" marker on rows (dot + word, not color only), Menu prompt "Apply" only when dirty and valid.

### 3.3 Controller profile isolation
- **Allowlist by id** (31 keys proposed): Look (10), Sticks deadzones/swap (3), Rumble (2), pad button behavior (aim, crouch, prone, sprint, auto sprint, lean, map, wheel hold: 8), tactical cursor tuning (4), invert flight pitch, plane assist strength, turret traverse/elevation speeds (4). Everything else is global, including camera, HUD, favorites, loadout slot weapons, keyboard keys, and the vehicle control *modes* (see decision 1).
- New schema: `profiles/v2/<pad>.txt` with a header line `# reloaded-profile 2`, allowlisted keys only, type-checked on load.
- **Shared baseline** `profiles/v2/_shared.txt`: used when profiles are off, and to fill any key a pad file lacks (no leak from the previous pad).
- Settings shows "Editing: Xbox Series X" or "Editing: shared controller settings" in the Controls category and help panel.

### 3.4 Effective-behavior consolidation (Controls pilot)
Aim, crouch and sprint get one row per device where they differ: the game's own toggle governs keyboard and mouse; Reloaded's row governs the pad, which then no longer depends on the native toggle. Migration sets each pad row to what the pad **actually does today** (laptop: Crouch becomes Toggle), so nothing changes in play. Needs verification in Stage B: the native toggle logic sits inside the game's input path, so the pad must still behave as Hold when the native toggle is on (tests with all 2×2 combinations plus prone).

## 4. Migration and rollback
1. **Backup before anything is written:** on first run of 0.76.x, copy byte-for-byte `nick.ravenfield.controller.cfg`, the whole profiles folder and `vehicle-cameras.json` to `BepInEx/config/ux02-backup-<UTC time>/`, plus `native.json` holding the native values UX-02 may change (toggle aim/crouch/sprint, hitmarkers, control hints), read through `PlayerPrefs` so it works on Windows/macOS too.
2. **Migrate:**
   - copy allowlisted keys from each legacy profile into v2;
   - write `_shared.txt` from the current live values;
   - set the pad aim/crouch/sprint rows to their effective values;
   - Detailed → Standard only where `Matches(Standard)` holds;
   - mark the hidden key `Settings.Ux02Migrated = 1`.
   No key is deleted or renamed, and orphans stay.
3. **Idempotent:** the marker and the existing v2 files skip all steps. A failure before the marker leaves the backup and the untouched originals; the next launch retries.
4. **Rollback:** legacy profile files are never rewritten, so installing 0.75.8 again works as before. A Support row "Restore settings from backup" is **not** planned (scope); restore = copy the backup folder back (documented in the exit report).
5. **Proof before touching real data:** migration runs in tests against **synthetic** fixtures modeled on the laptop files (no real paths, names or recents, since the repo is public): two pad models, a missing profile, a corrupt profile, profiles off, a second run, and a crash between steps. Only after that does it run on the laptop, and I diff the backup against the result.

## 5. Incremental plan (0.76.x lane)

| Release | Stage | Contents | Verification |
|---|---|---|---|
| 0.76.0 | A, read-only | `SettingsMeta` table + coverage test; `Debug.SettingsInventory` dump to `BepInEx/settings-inventory.txt` (every id, store, scene default, current, effective value, profile scope). No behavior change. | Tests; one launch on the laptop proves native scene defaults and effective values. |
| 0.76.1 | B1 | Transaction model + session on the **current** categories: draft, Live/Deferred, Apply (Menu), dirty exit dialog, Changed markers, header count, pad switch held while dirty. | Model tests (apply, discard, repeated apply, validation failure, partial failure); journey log; laptop run. |
| 0.76.2 | B2 | Profile v2 allowlist, shared baseline, backup + migration, effective aim/crouch/sprint rows. | Fixture tests (list in section 4); real migration on the laptop with the backup diffed; play test of hold/toggle combos. |
| 0.76.3 | C, pilot | New category list (Gameplay, Controls, Camera, HUD & Interface, Graphics, Audio + Support). **Controls and Camera** rebuilt with groups, route rows for Advanced calibration / button layout / vehicle type tuning / overrides / advanced chase tuning, help + dependency panel, compact layout under ~1400 px wide (help inline). The other categories keep today's contents under their new names for the pilot. F9 gallery: transaction states. | **Your pilot review** at 1080p and 1280×800, controller and keyboard/mouse. No further categories until you approve. |
| 0.76.4 | D | HUD & Interface (hitmarker/prompt gates as one effective row, preset normalization), Graphics, Audio (music explanation), Gameplay, Support utility (About, Compatibility & fallback, Startup, Diagnostics, Reset all with confirmation). Resets per row/group/all. | Tests; journeys; reset scope checks. |
| 0.76.5 | E | Full mapping audit (every id → location), recorded task journeys, resolutions (720p, 1280×800, 1440p, 21:9), co-op host/guest round, solo without RavenM, `UX-02_EXIT_REPORT.md`. | Your acceptance. |

Before/after counts: the package wants recorded journeys, not estimates. If you do the seven package tasks once on 0.75.8 with the journey log on (change sensitivity, FOV, HUD scale, audio, find a binding, reset one, exit; about 5 minutes), I'll have real "before" numbers. Otherwise "before" will be counted from code and labeled as such.

## 6. Decisions I need (recommendations first)
1. **Vehicle control modes** (Plane/Helicopter/Ground: Legacy/Standard/War Thunder) also choose the camera style, so **keep them global**, not per pad. Invert pitch, assist strength and turret speeds are per pad.
2. **Pad aim/crouch/sprint independent of the game's toggles**, migrated to today's effective behavior (laptop: pad crouch becomes Toggle, as it already behaves). Keyboard keeps the game's toggles.
3. **Pilot layout:** the other four categories keep their current rows under the new names until stage D (rather than leaving them on the old category list during the pilot).
4. **No slider bars**: numbers stay `‹ value ›` steppers as in UX-01, not the visuals' bars and blue switches.

## 7. Risks
- `Options.Save` re-applies every native option and hides the game's Options canvas in a match; calling it on Apply while staying in Settings is new. Verify in pause and the main menu (Stage B1).
- Turning off `SaveOnConfigSet` for a session affects every writer of that cfg; covered by saving the file after Discard and by re-enabling on every exit path (including quitting from pause).
- Making pad toggles independent of the native toggle may need input emulation if the game's toggle runs inside `SteelInput`; if it can't be done cleanly, I'll bring it back to you before changing behavior.
- The BepInEx Configuration Manager (F1) writes the same cfg outside a session; it stays unsupported for settings edits during a session (documented).
- Co-op: settings stay local, nothing is sent over the network, and the host's match authority is unchanged. The desktop needs the same migration (it runs on first launch there too).
