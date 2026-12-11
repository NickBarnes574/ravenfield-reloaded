# UX-02 pilot review: Controls and Camera (0.76.3)

Build: Reloaded 0.76.3, branch `claude/project-thread-d9iy4p` (commit b5ae593), dll sha1 34befb81, installed on the laptop and published to the dist branch. Nothing has been merged to main.

**Status labels.**
- Everything below is **Built** and **Automated-test verified** where tests are named.
- None of 0.76.1 to 0.76.3 is **Manually verified in game** yet.
- The screenshots are captured automatically during your review session (see section 4).

This is the review gate you set. The remaining categories (HUD & Interface, Graphics, Audio, Gameplay, Support) stay as they are until you approve.

## 1. What changed, by release

| Release | Stage | What it does | Tests |
|---|---|---|---|
| 0.76.0 | A | Settings metadata: scope, preview policy, 31-key controller allowlist. Read-only inventory dump. | SettingsMeta 64 |
| 0.76.1 | B1 | Apply / Discard transaction. Footer count, APPLY button, unsaved-changes dialog. | SettingsDraft 33 |
| 0.76.1.1 | B1 | **Save guard.** Any save of the config file during a dirty session, including another system's explicit `Cfg.Save`, writes the committed values; previews stay in memory. **Partial-Apply recovery** across config, controller profile and the game's options. | SettingsGuard 47 (real BepInEx config file + the production Harmony patch) |
| 0.76.2 | B2 | Controller profiles schema 2: allowlist only, shared baseline, backup, staged migration. Controller aim/crouch/sprint no longer follow the game's Toggle options. | ProfileMigration 150 |
| 0.76.3 | C | New categories. Controls and Camera rebuilt. Graphical rows. F9 gallery. | SettingsLayout 537 |

All suites pass: `./tests/run.sh` reports ALL PASSED.

## 2. Transaction safety (your 19:43 points)

**Explicit saves during a dirty session.**
- A Harmony prefix on `ConfigFile.Save` (only Reloaded's file) swaps each pending Live preview for its committed value without raising `SettingChanged`, saves, then puts the preview back.
- Deferred values were never in memory, so they can't leak.
- Tested: an explicit save, save-on-set turned back on, the file after a simulated crash, Discard leaving another system's change intact, and normal saving restored after the session.

**Controller profile writes** go through the same guard. Profile files are now written through a temp file and a rename.

**Apply** runs three steps in order: Reloaded settings, controller profile, game options (only if one changed). If a step fails:
1. Memory returns to the committed values.
2. Every store already written, and the failed one, is saved again with the committed values, in reverse order.
3. The draft stays.
4. The toast and log name the failed step and say whether any store could not be restored ("partly saved").

**What is not claimed.**
- There is no cross-store atomicity.
- BepInEx's own config save truncates and rewrites the file. A crash in the middle of that write is not protected; the migration backup is the fallback.

## 3. Controller profiles and migration

**Evidence.** A dry run on a copy of your laptop files, taken before installing:
- **Xbox_Series_X_Controller:** 141 rows became 31 controller rows. The other 110 rows are now global, and all 110 were already identical to the config, so nothing is lost.
- **Config change:** only `Controls.CrouchButton` Hold → Toggle. Your game's Toggle Crouch is on, so the pad already toggled.
- **No change:** `AimButton` was already Toggle. The game's own options (PlayerPrefs) are never written by the migration.

**On your next launch** the real migration runs once, then writes `BepInEx/ux02-migration.txt` (I read it).

The backup goes to `BepInEx/config/ux02-backup-<UTC>/` and contains:
- the config file
- the profiles folder
- the vehicle camera overrides
- `native.json`
- `RESTORE.txt` with the steps

**Order and guarantees.**
- **Order:** backup (BACKUP-COMPLETE written last), staged build from the backup, validation, folder swap, config update, a second validation, then the `Profiles.Schema = 2` marker.
- **Interrupted runs:** tested at every stage, including between the two folder renames. The next launch starts over from the same original backup and ends with byte-identical results.
- **Partial v2 files:** a leftover staging folder or a v2 file with no marker never causes a skip.

**Runtime behavior** (tested):
- Switching controllers works.
- Unplugging keeps the current profile.
- Plugging the same controller back in does not reload it.
- No switch happens while changes are unsaved.
- A missing profile starts from `_shared`.
- A corrupt profile is kept aside as `.corrupt-<time>.txt` and rebuilt.
- A legacy schema-1 file applies only its controller rows.
- Profiles off means the shared controller settings are live and edited.
- Turning profiles back on loads the controller's own file and deletes nothing.
- A row a profile lacks comes from the shared baseline, never from the previous controller.

**Rollback.**
1. Close the game.
2. Copy the config and the `profiles` folder back from the backup (steps in `RESTORE.txt`).
3. Install a version before 0.76.2.

PlayerPrefs need nothing, because they were not changed.

## 4. What to try (about 10 minutes, controller, then mouse and keyboard)

1. Launch and open Settings. Categories are Gameplay, Controls, Camera, HUD & Interface, Graphics, Audio, then Support apart.
2. **Controls:** profile row ("Editing: Xbox Series X Controller"), look speed bars, Invert/Aim assist switches. Turn Aim assist off, and Aim assist strength shows Locked with the reason.
3. Open "Advanced aiming & calibration" (A), adjust one, then Hide.
4. Change three things. Check the footer count, the "● Unsaved" lines, B at the category list (dialog focused on Keep editing), and Menu to apply.
5. **Camera:** Field of view, framing, Smooth camera switches, chase lag, then Vehicle type tuning (B comes back to the route row) and Individual vehicle overrides.
6. Play a match with LT/B/L3 on the pad, and right mouse / crouch key on the keyboard. The pad follows Reloaded's Aim/Crouch rows; the keyboard follows the game's Toggle options.
7. Press F9 and open the INTERACTION tab: every row variant and both footer states.
8. Change a setting in the pause menu, then Apply. This checks the game's Options.Save in a match.

`Debug.SettingsShots` (on by default in 0.76.3) saves one screenshot per Settings page you open to `BepInEx/ux02-shots/`. I'll compare them with the package visuals afterwards, so you don't need to capture anything.

## 5. Intentional deviations from the visuals

- **Advanced tuning expands in place** inside its own group ("Advanced aiming & calibration: Show 7"), instead of the visuals' separate "Advanced calibration ›" and "Advanced chase tuning ›" pages. Routes are kept for things that are different pages: vehicle type tuning, overrides, button layout, key bindings. Either is easy to switch.
- **Colors:** the bars use a neutral fill, and the switches use restrained green when on. The design system keeps Accent (orange) for focus and primary actions only, so the visuals' orange bars and blue switches aren't used.
- **The changed marker says "● Unsaved"** rather than "Changed", because the existing dot already means "changed from default".
- **APPLY is hidden when clean**; the footer says "All changes saved" instead of showing a disabled button.

## 6. Known limitations and open items

- **Not verified in game:** 0.76.1 to 0.76.3, Options.Save during a match, independent pad toggles in play, and the real migration.
- **Compact layout:** the under-1400-px layout (help inline) is not built. At 1280×800 the canvas is 1728 units wide, so the three columns still fit, but this is unchecked. 21:9 and 16:10 are unchecked.
- **Reset:** hold X resets the rows shown on the current page (staged until Apply). There is no group or category "More" menu yet.
- **Overrides:** clearing one vehicle override is immediate, because overrides are their own file and not part of Apply. "Clear all" now asks first.
- **Other categories:** Y (show advanced) still works only in the unmigrated categories, which also keep their old layouts. Rows that moved out of the old Controls, Aiming and Vehicles categories now sit in their new homes: grenade/binocular slots in Gameplay, button hints and markers in HUD & Interface, tactical map fallback and the input focus switch in Support.
- **Profiles off** now means the shared controller settings. Before, the last controller's values stayed.
- **Config Manager (F1)** edits during a Settings session are not supported.
