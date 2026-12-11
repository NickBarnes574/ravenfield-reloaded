# UX-02 Settings Consolidation: exit report

Baseline 0.75.8 (UX-01 closed). Final build **0.76.4.3** (commit dd05218, dll sha1 d2f3cc08), on top of main f635252
(PR 64 merged). This build includes the camera thread's 0.76.3.1 to 0.76.4.2 rows. Status labels follow CLAUDE.md:
Manually verified in game, Automated-test verified, Built (untested), Not done.

## 1. Outcome

Every Settings category is now built from one information architecture: the six approved categories plus the
Support utility, with pages, sub-pages and per-group "show more" expanders.

- Changes are a draft until Apply.
- Controller profiles hold only controller settings.
- Nick's real configuration was backed up and migrated without losing a value.

| | Before (0.74.8) | After (0.76.4.3) |
|---|---|---|
| Categories | 8 old categories + ABOUT | 6 categories + Support utility |
| Rows shown on first view | 157 (121 Reloaded + 36 Ravenfield), Y showed 45 advanced | 101, plus about 8 per vehicle type on the type tuning page; 56 advanced rows behind 15 expanders |
| Ravenfield options with real help | 0 of 36 ("Ravenfield's own option.") | 36 of 36 (27 new texts, the rest in combined rows or the pilot) |
| Keys in a controller profile | 141 (whole config) | 31 (allowlist) |
| Edits saved | each press, at once | on Apply (Menu / Start / APPLY), or "Apply & exit" |
| Hitmarker / control prompt switches | 2 + 2 (native and Reloaded, both had to be on) | 1 + 1 effective switches |
| HUD preset choices | Minimal, Standard, Detailed (= Standard), Custom | Minimal, Standard, Custom |

These counts are derived from code (SettingsLayout, UX_CURRENT_STATE inventory), not from recorded "before" journeys.
The 0.75.8 before run was skipped, so per-task press counts can't be compared.

## 2. What shipped

| Version | Content | Status |
|---|---|---|
| 0.76.0 | SettingsMeta (scope of every key, 31-key pad allowlist), settings-inventory.txt (real native defaults read at runtime) | Automated-test verified (64); inventory written on Nick's launches |
| 0.76.1 / .1.1 | Draft transaction (Live / Deferred), Apply / Discard, unsaved-changes dialog, ConfigFile.Save guard, ApplyRunner with per-store rollback and honest report | Manually verified (Apply, Discard, dialog, Start, Apply in a match); guard and rollback Automated-test verified (33 + 47) |
| 0.76.2 | Profile schema 2, staged migration with backup / validate / marker, ProfileSwitcher, independent pad aim / crouch / sprint | Migration manually verified on Nick's real files; 150 tests |
| 0.76.3 | Controls + Camera pilot pages, graphical rows (switch, bar, action chip, sub line), F9 showcase, screenshots | Manually verified (pilot approved 11 Dec 20:21 UTC) |
| 0.76.4 / .4.3 | Gameplay, HUD & Interface, Graphics, Audio, Support pages; combined hitmarker / prompt switches; HUD preset normalization; menu music "you hear"; dependencies; Reset all; confirmed page reset; review fixes | Manually verified: pages, Apply / Discard, hitmarker off really hides it; Reset all not run |

## 3. Mapping audit

- `tests/SettingsLayoutTests.cs` (1431 checks) proves the mapping:
  - All 159 inventory rows that are not camera type rows are placed exactly once.
  - Each sits on a page of its own category and agrees with CategoryFor.
  - The 61 camera type rows (6 types × 10 + helicopter follow travel) live on the type tuning page.
  - Every dependency points at a placed setting.
  - Every relocated key is on its new category's page.
- Advanced rows always sit under an expander of their own group.
- Hidden keys (97 + Debug), orphans and legacy keys were not touched. No key or default was changed.
- Fixture: `tests/config-keys.txt` (285 keys).

| Category | Shown | Advanced | Notes |
|---|---|---|---|
| Gameplay | 9 | 0 | general, equipment, comfort, match defaults |
| Controls | 28 | 13 | profiles, aiming, buttons, vibration, vehicles, tactical cursor, mouse & keyboard, Button layout page |
| Camera | 4 | 3 | + Vehicle type tuning page, Individual overrides page |
| HUD & Interface | 31 | 25 | layout, elements, feedback, reticles, markers, Spec Ops, co-op teammates, death screen, menus |
| Graphics | 4 | 11 | + Resolution route (game screen) |
| Audio | 5 | 2 | menu music shows the effective volume |
| Support | 19 | 2 | About, compatibility & fallback (16), startup, diagnostics, Reset all |

## 4. Migration evidence (Nick's laptop, 11 Dec 20:07 UTC)

- Report file: `BepInEx/ux02-migration.txt`
  - backup `ux02-backup-20261211-200717`: config + 1 profile file
  - Xbox_Series_X_Controller: schema 1, 141 rows → 31 controller rows (110 now global)
  - validated 2 files, done
- Before the real migration, a dry run on a copy found that all 110 now-global values already equalled the config.
- The only config change was Controls.CrouchButton Hold → Toggle. That keeps today's behavior, because the game's
  ToggleCrouch is on.
- Native PlayerPrefs were never written by the migration.
- Every launch since logs "Loaded controller profile ... (31 rows)" with no exceptions.
- Saved HUD preset Detailed is moved to Standard once at startup. They are identical, and it is logged. Nick's preset was already Standard.
- Rollback steps (config + PlayerPrefs) are in the backup folder's RESTORE.txt and in UX-02_PILOT_REVIEW.md.

## 5. Transaction evidence (journey log, 11 Dec 16:05 EST)

| Step | Logged |
|---|---|
| Bot difficulty Normal → Hard, B, Discard & exit | `SESSION discard 1`, config unchanged |
| Blood → Decals Only, B, Apply & exit | `SESSION apply 1` |
| Blood back, Menu (Start) | `SESSION apply 1` |
| Hold X on Gameplay | confirm dialog ("Reset 1" / Cancel, Cancel focused); Cancel chosen |
| Hitmarkers Off, Start; then in a match | `SESSION apply 2` (both stores); Nick: hitmarker gone |
| Pause > Settings in the match: Hitmarkers On, Start | `SESSION apply 2`; Options.Save in a match, no errors |

## 6. Tests

All suites pass (`./tests/run.sh`):

| Suite | Checks |
|---|---|
| SettingsLayout | 1431 |
| ProfileMigration | 150 |
| SettingsGuard | 47 |
| SettingsDraft | 33 |
| SettingsMeta | 64 |
| Settings | 204 |
| Interaction | 59 |

The rest of the repository's suites are unchanged and pass.

## 7. Known limitations and not verified

- **Not run in game:**
  - Reset all preferences.
  - A confirmed page reset (only Cancel was tried).
  - Hot-unplugging or switching pads while dirty (covered by tests only).
  - Independent pad toggles in play.
- **Resolutions:** only 1920×1080 was checked. The 720p, 1280×800, 1440p and 21:9 checks from the plan were not done.
- **Co-op:**
  - No host/guest round on 0.76.x was run. Settings stay local, and nothing new is sent over the network.
  - The desktop runs 0.76.4.2 (installed by the camera thread), so its profile migration ran there unobserved.
- **Partial-Apply failure:**
  - The rollback path is proven only in tests. It can't be provoked safely in game.
  - The report is honest: stores that failed to roll back are named, and there is no cross-store atomicity claim.
- **Native resolution / full screen:** these stay on Ravenfield's own screen (route), which keeps its confirm and revert. Full screen and Quality remain menu-only, as before.
- **Config Manager (F1):** editing settings through it during a Settings session is unsupported (documented in the plan).
- **Settings.ShowAdvanced:** the key stays bound but is unused. Expanders replaced the Y toggle; the key was kept so no key is removed.
- **Popup footer:** ActionMenu now covers the footer band. Other modal popups (pickers, CAMERA panel) were left as they were.

## 8. Deviations from the package

- Slider bars are graphical steppers beside `‹ value ›`, with direct left/right. This was Nick's 19:43 decision, which reversed plan decision 4.
- Hold X resets one page, with confirmation. The spec's separate "group reset via More menu" became the per-page reset.
- Native help texts were written by Claude from observed behavior. Ravenfield ships none.

## 9. Next

UX-03 doesn't start without Nick's approval of this report. PR 64 merged into main with 0.76.4.2.
[PR 65](https://github.com/NickBarnes574/ravenfield-reloaded/pull/65) holds 0.76.4.3 and this report, and is not merged.
