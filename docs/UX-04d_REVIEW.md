# UX-04d Preset Management — review (0.84.1)

Status: **APPROVED by Nick, 13 Dec 2026 21:02 UTC** (with his go for UX-05). Checkpoint 0.84.1. Not merged into main; see `docs/UX-04_EXIT_REPORT.md`.

## 1. Build, commit, rollback

| | |
|---|---|
| Build under review | **0.84.1**, DLL sha1 `569cb920…` (`builds/0.84.1/`), installed on the laptop 13 Dec 20:3x UTC (verified by sha1) |
| Code | `claude/project-thread-2jbwut` 2abc6d9 (0.84.0 = 1e7c82a); test build = local `testbuild-083` 7c31b8f (adds Kabar `[Fire]` logging only) |
| Rollback checkpoint | **0.83.10** (UX-04c approved): code 135a62e, docs 3208cdc, local tag `checkpoint-0.83.10`, DLL `builds/checkpoint-0.83.10/` |
| Desktop | **Not installed**: the BazziteShare sshfs mount was down for both installs. Copy the same DLL before any co-op session |
| Evidence | `shots/0.84.1/` (36 shots, 1920×1080 + 1280×800, same build), `shots/0.84.0/` (first run), `log-0.84.x.txt`, `journeys-0.84.x.txt` |

## 2. Implementation summary

**Preset manager (PresetsScreen).** List on the left, preview on the right (brief: dedicated list-and-preview workspace).
- Rows show the preset's custom loadout icon, name, army association and state (Compatible / N unavailable / In use with the selection mark).
- The preview has the icon, name, association, default marker and a compatibility status (icon + word: Equipped / Compatible / N unavailable). Each slot shows real equipment artwork and its state as an icon and a word. Hidden slots collapse (large gear covers 4+5, extra slots that are off).
- Explicit buttons: **APPLY** (primary; REVIEW & APPLY when partly unavailable; disabled **EQUIPPED** when already in use), **EDIT**, **DUPLICATE**, **MORE**. On "+ Save current loadout" the preview shows the current loadout with **SAVE AS PRESET**.
- Empty states (Kit `EmptyState`): no presets at all, with a SAVE CURRENT LOADOUT action; a filter with no results, with a SHOW ALL PRESETS action.
- Browsing never changes the loadout. Applying is the only path that does, and it never writes the preset file.

**One save form (new PresetSaveForm).** Used by Y, "+ Save current loadout" (manager and deploy), the empty state's button and DUPLICATE.
- Rows: NAME (on-screen keyboard), ICON (existing PresetIconPicker), ONLY FOR <ARMY> switch, DEFAULT FOR <ARMY> switch. The army rows are hidden when the army is unknown, and the default row is hidden when the preset is limited to another army.
- The right column shows exactly what will be saved, with artwork and states.
- SAVE (Start) / CANCEL (B). B asks first if anything changed. Nothing is written before SAVE.
- **Duplicate names** are flagged on the NAME row straight away. SAVE then asks **Save as "<free name>"** / **Replace "<existing>"** / **Back to the form**. Replace overwrites that preset's equipment, icon and availability, but keeps its id, its file, its army default and its last-used pointer.
- No more keyboard-then-optional-dialog chain (the old SaveFlow), and no silent renames anywhere: the editor and Rename now ask too.

**State ownership.** The four states the brief names are kept separate:
- **Current loadout:** the game's `LoadoutUi` plus extra slots. Changed only by Apply or the deploy strip.
- **Saved presets:** `PresetStore.All` and the files.
- **Focused preview:** read-only; `PresetCheck` is computed per preset.
- **Drafts:** `PresetEditor` works on a clone, and the save form has its own copy of the equipment plus a `PresetForm`.

**Compatibility.**
- Before applying a partly available preset, a confirm says how many items can't be applied, and lists each one with its reason and what the slot keeps. It ends: "The saved preset is not changed: it keeps every item, so they apply again when the pack is back or the army allows them". The choices are Apply the N available items / Edit preset first / Cancel.
- Missing and restricted references stay in files: checking, applying, editing and duplicating never drop them (tests below).
- Native slot rules are unchanged: large gear spans 4+5, and the grenade and binocular slots are only stored when switched on (`Presets.Plan` / `LoadoutRules`).

**Pure model (LoadoutPresets.cs, tested):**
- `Presets.NameState`: empty or duplicate, case-insensitive, excluding the preset's own id.
- `PresetForm` with `SameAs`, used for the dirty check.
- `Presets.FromForm`: new preset, or overwrite that keeps the id.
- `Presets.ApplyDefault`.
- `UniqueName` counts on: "X 2" taken gives "X 3", not "X 2 2".

**File formats:** unchanged (`<id>.txt` key=value, `_memory.txt` default=/last=).

## 3. Controller and keyboard mapping

| Input | Preset manager | Save form | Editor (unchanged) |
|---|---|---|---|
| A (Click) | Apply focused preset; on "+ Save current" opens the form | Rename / Choose icon / Toggle | Change slot |
| X (Del) | Edit | – | Empty slot |
| Y (F) | Save current loadout (anywhere on the screen) | – | – |
| View (M) | More: Duplicate, Rename, Change icon, Replace with current loadout, availability, army default, Delete | – | – |
| Start (Enter) | Apply / Review & apply | Save | Save |
| LB / RB (Tab) | Filter: All / Compatible / This army | – | – |
| B (Esc) | Back to deploy | Cancel (asks if changed) | Cancel (asks if changed) |

- On the deploy screen nothing changed: LB/RB still cycle presets, View opens the manager, and the strip stays the live loadout editor.
- After Apply the manager closes and focus returns to where it was opened. Spawn selection is never touched.
- After Save, Duplicate, Edit, Replace or Delete, focus lands on the affected preset (or its neighbor after Delete).

## 4. Documented deviations

1. **X = Edit, Y = Save current** (was Y edit, X delete), following the brief's preference. **Delete moved into More** behind its existing confirm. Keyboard keeps the global map (X=Del, Y=F, View=M), so the footer reads "Del Edit" and "F Save current". This is technically necessary: one shared key map (UiRules). Changing it would affect every screen.
2. **DUPLICATE opens the save form** (prefilled "<name> copy", same icon and army, missing items kept) rather than copying silently. This is intentional: the brief's single creation form and explicit names.
3. **Preview buttons are mouse targets. The D-pad stays in the list**, and Left/Right on a row do nothing. Same rule as the UX-04c details panel ("not a navigation region"). Every button has a face button: A / X / View, with Duplicate in More.
4. **Apply closes the manager** (unchanged from 0.83). The player is back on deploy, ready to deploy.
5. **Replace with current loadout (More)** now asks first. It used to overwrite immediately.

## 5. Automated tests

- `./tests/run.sh`: **ALL PASSED** on 0.84.1. Presets **136/136**, UiRules 425, Equipment 69, everything else unchanged.
- New checks:
  - Name check: blank, duplicate ignoring case and spaces, own name allowed.
  - Form: name cleaned, new id, icon, only-for-army, no army known gives all armies, equipment copied (no shared items), unsaved slots stay unsaved.
  - Overwrite: same object, **id kept**, typed name, new equipment, no extra preset.
  - Default switch: set, clearing another preset's default leaves it alone, cleared, no army means no default.
  - Dirty check.
  - **Legacy v0.50 file round trip byte for byte**, including missing and restricted items. Checking and editing a copy keep missing refs and Workshop ids.
  - **Legacy `_memory.txt`** default and last-used parse, with junk lines dropped.
  - Numbered unique names.

## 6. States and screenshots (0.84.1, both resolutions)

`presets` (populated, in-use preset shows EQUIPPED disabled), `presets-glyphs-xbox`, `-ps4`, `-pc`, `presets-current-loadout`, `presets-more`, `presets-incompatible` (missing + restricted + equipped rows), `presets-apply-confirm`, `presets-empty`, `presets-filtered-empty`, `preset-save-form`, `preset-save-form-glyphs-ps4`, `preset-save-duplicate` (inline warning + default on), `preset-save-replace-confirm`, `preset-editor`, `preset-slot-browser`, `preset-icon-picker`, plus `deploy` for context.

- The incompatible preset is a display-only fixture: the current primary, a "Removed Pistol" from a removed pack, and a gear item the army bans. The save and apply dialogs are shown but never confirmed (the tour refuses both).
- `presets-glyphs-pc` matches `presets`, because the active device was already keyboard/mouse.
- **New tour mode:** Shift+F6 while the preset manager is open shoots only these states (about 40 s).

## 7. Legacy and automatic memory compatibility

Checked on Nick's real files after the 0.84.1 session:
- `eagle-loadout.txt` ("ASSAULT", written on 12 Dec before UX-04d, with `icon=`) loads and applies unchanged.
- The replaced preset `eagle-loadout-3-copy.txt` kept its file name and id: the replace wrote into it, and no new file appeared.
- `_memory.txt` still records `last=side:0|eagle-loadout-3-copy`, so automatic loadout memory works. The manager opens on the last used preset.
- The army-default auto-apply at the first deploy (`PresetStore.Tick`) is code-unchanged. It was not exercised this session.

## 8. Measured journeys (ux-journeys.txt)

| Journey | Input (measured) | Baseline 0.82.0 |
|---|---|---|
| Apply a preset from the manager (pad) | Y (strip), A (preset card), A (row): **3** presses, plus D-pad moves to the row | View + RB + 3 + A |
| Apply a preset (mouse) | 2 clicks (preset card, row) | – |
| Save current loadout (mouse) | 3 clicks (open, "+ Save current", SAVE) | save preset 3 |
| Save current loadout (pad, by design) | View, Y, Start = **3** (not separately measured this session) | 3 |
| Name clash, save as free name (mouse) | open form, rename (keyboard), SAVE, "Save as": 4 clicks + typing | – |
| Name clash, **replace** (mouse) | form, rename, SAVE, "Replace": measured in the 0.84.1 session (focus returned to the replaced preset) | – |
| Duplicate (mouse) | DUPLICATE, SAVE: 2 clicks | – |
| Edit one slot (mouse) | EDIT, slot, item, SAVE: 4 clicks | – |

Deploy LB/RB quick cycling is unchanged and still one press per preset. That code was untouched; LB/RB use was not re-measured this session.

## 9. Manual verification and known limitations

**Manually verified in game** (Nick, laptop, Proton, 0.84.0 and 0.84.1):
- save current;
- duplicate name, both save-as and replace;
- duplicate;
- edit one slot (the draft does not change the loadout);
- apply, compatible and in use;
- filters LB/RB;
- B back to deploy;
- both capture tours.

The log has no Reloaded errors. The 61 exception lines are Workshop Lua (Z6 Barrel Rotate) and game Seat.Awake.

**Fixed after 0.84.0** (seen in its shots):
- The save-form preview name was blank (its rect was shorter than one Heading line).
- The manager's footer prompts showed through the save form and the editor (now covered).
- APPLY was active on an equipped preset.
- Names like "EAGLE loadout 2 2".

**Known limitations / not verified:**
- **Two-machine co-op not run on 0.84.x.** The desktop isn't installed yet. Presets are local only and nothing networked changed, but check that the co-op version matches before playing.
- Most of Nick's checks were mouse. Controller-only save and edit are designed and the prompts are shot, but they were not separately measured.
- Army default auto-apply and the restricted/missing apply path in a real match were not exercised (covered by tests and the fixture shots).
- The keyboard map reads "Del Edit" (deviation 1).
- ActionMenu dialogs don't scroll. A preset with many unavailable items makes a tall confirm (7 slots max fits at 1280×800).
- Unchanged and out of scope:
  - Cold open of the equipment browser stays in the Content Loading & Performance backlog.
  - Native Linux Workshop shader compatibility remains **UNRESOLVED**: Proton is a workaround, not a fix. This is independent of UX-04.
