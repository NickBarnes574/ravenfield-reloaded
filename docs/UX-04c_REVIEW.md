# UX-04c Loadout editor & equipment browser: review (0.83.1)

Status: **built, captured in game, not yet accepted.** STOPPED for Nick's review. No 0.84 work, no merge.

## 1. Build, commit, rollback

| | |
|---|---|
| Reviewed build | 0.83.1, branch `claude/project-thread-2jbwut` commit `0.83.1 UX-04c: pooled list rows...`. Test DLL = local `testbuild-0822` (0.83.1 + Kabar [Fire] logging + shader fallback 1cf3fa8), sha1 `5497af45`, `builds/0.83.1/`. Captured on the laptop 13 Dec 17:36 UTC |
| Installed now | 0.83.2 (same browser code + shader follow-up fd672d2), sha1 `b83c0f8d`, laptop + desktop |
| On the branch, not installed | 0.83.3: rail scroll reset on open (see 7) |
| Rollback | Deployment checkpoint 0.82.22 = commit `ab3aca9`, DLL `builds/checkpoint-0.82.22/`. Rolling back the DLL doesn't touch user files. 0.83 adds no new config files and changes no file formats |

## 2. What was built, and deviations

**Reconciling the Rev 2 editor with the accepted strip.** Each deploy strip card already opens its own slot directly: primary, secondary, gear 3, gear 4+5 (one card when large gear is equipped), plus the grenade and binocular extra slots. So no separate live loadout editor (visual 04) was added for ordinary changes: Y, move to the card, A opens the browser for that slot. The dedicated editor stays where it does a separate job, editing a **saved preset** on a draft (PresetEditor). Its slot picker now uses the same list browser, labelled "PUT IN PRESET", with a footnote that the current loadout doesn't change.

**Equipment browser (visual 03), `EquipmentList.cs`:**
- **Left rail.** COLLECTION (All / Favorites / Recent, with counts) and GAME TAGS (All tags plus the game's own weapon tags, in game order). These are separate filters, and no tags were invented.
- **Toolbar.** Search, Source (Workshop or mod pack, a separate control from tags) and Sort. Sort is remembered for the session.
- **List rows.** The game's own weapon picture on a Thumbnail backing, name and source pack. The state column shows **Equipped** (green outline + check, Selection.Mark), **★** for a favorite, and **not allowed** (dimmed, lock icon, the team rule's reason as text). The focused row has the orange MenuNav ring, and focused + equipped shows both.
- **Details.** FOCUSED ITEM name, source and tags, a large picture, a state line, then **real stats as label/value rows with units**: damage per hit (× pellets), rpm, fire mode, rounds, spare rounds, reload in s, zoom ×. Stats the weapon doesn't list are left out. Below that: CURRENTLY EQUIPPED, **Slot impact** (the game's own rule, e.g. "Large: takes gear slots 4 + 5, removes AMMO BAG, removes ERYX"), and the existing real-value comparison line.
- **No relative stat bars** in the player and preset browsers. The army editor keeps the accepted grid (`EquipmentView`) unchanged. Both views share `EquipItem`, `EquipmentQuery` (pure, tested) and the WeaponPicker helpers.
- **Empty and filtered states.** These use KitControls.EmptyState with a CLEAR FILTERS action. When the filters hide the equipped item, a "Clear filters" row sits at the top of the list.

**Interaction.**
- Focus, search and filter never equip. A, a click or EQUIP <NAME> equips **once** through the game's `WeaponSelected` and returns focus to the originating slot.
- B, Esc or Backspace cancel through the game's `CancelWeaponSelection`. Start equips the focused row.
- LB/RB step the game tag, X searches, Y steps the source, LT/Q sorts, R3 or right-click toggles favorite, and View shows or hides not-allowed items.
- The footer uses the shared prompt system, so glyphs follow the active device.

**Preserved:** native slots and eligibility (`LoadoutRules`), large gear across two slots, the extra grenade and binocular slots, army restrictions, automatic loadout memory, presets independent of the current loadout, and co-op (no network changes).

**Deviations, for approval:**
1. The search, source and sort controls sit in the header's right-aligned control row, as on other Kit screens, instead of under the title as in visual 03.
2. A CANCEL button sits next to EQUIP. Visual 03 has only EQUIP. It's there so the mouse has a clickable cancel.
3. No live loadout editor screen (visual 04), for the reason given above.
4. The list keeps the "Nothing" row first, where the game allows an empty slot.
5. The rail's selected filter uses the Selected look (green outline + check), as visual 03's "Selected" label suggests. Rail tags are shown as the game spells them, mostly upper case.

## 3. Weapon-change input counts

Same task each time: change the primary to a neighbouring weapon and return to deploy.

| Build | Presses | Source |
|---|---|---|
| 0.82.0 (before UX-04) | 5: DDown, DLeft, A, DLeft, A | journey, 13 Dec 01:17 UTC |
| 0.83.0 / 0.83.1 | 5: Y (loadout strip, preset card), DRight (primary card), A (browser opens on the equipped row), DDown, A (equips, focus back on the card) | journey, 13 Dec 17:2x UTC (Nick's run, PATRIOT) |

General case on 0.83: **4 + k**, where k is the number of rows between the equipped item and the target. The grid it replaces moved in two dimensions, so a far item could take fewer steps there. The list makes up for that with **LB/RB** (one press per game tag) and **X** search. Opening a slot now starts on the equipped row every time.

## 4. Automated tests

- The full pure suite passes (`CORE=... ./tests/run.sh`: ALL PASSED).
- Equipment is now 61 checks, up from 32. The new checks cover:
  - collection × tag × source × search combinations;
  - rail tag order and counts;
  - restricted items last;
  - the equipped item hidden by filters;
  - each empty-state message;
  - facts with units and unknown fields left out;
  - the item count line.
- Deploy 102 and ShaderFallback 53 also pass.
- In-game checks are listed separately in 9.

## 5. Screenshots, 6. glyphs, 7. states, 8. filters

70 shots per run at 1920×1080 and 1280×800, taken by the Shift+F6 deploy tour. The zip holds the 0.83.1 run (the reviewed build) and the 0.83.0 run (before the 0.83.1 fixes).

- **Glyphs:** `equipment-glyphs-xbox`, `-ps4`, `-pc` (keyboard/mouse), plus the deploy-page glyph set.
- **Slot states:** `equipment-primary`, `-secondary`, `-gear`, `-gear-large` (THUMPER focused with its slot impact), `-extra-grenade`, `preset-slot-browser`.
- **List states:** `-tag`, `-search`, `-source`, `-favorites`, `-favorites-empty`, `-recent`, `-empty`, `-restricted` (not-allowed row focused: lock, reason, EQUIP button reads NOT ALLOWED), `-filter-hides-equipped` (Clear filters row on top), `-large` (600-row list).
- The favorites, recent and restricted states use **display-only fixtures**: in-memory flags on that one picker's items. Nothing is saved, and the next open reads real data again. The tour equipped nothing (log: no EQUIP from the tour, no loadout change).

## Performance (brief: measure before caching)

| Case | 0.83.0 (rows rebuilt each time) | 0.83.1 (rows pooled and re-bound) |
|---|---|---|
| Primary, 113 items, 1920×1080 | 150–180 ms | first open 167 ms, then 28–55 ms |
| Primary, 113 items, 1280×800 | 300–550 ms | 124–176 ms |
| Filter / search change | 16–70 ms | 1–20 ms of row work |
| 600-row list (Workshop-size fixture) | 738 ms | first build 318–938 ms, **re-bound 1.6–1.8 ms of row work (37–59 ms total)** |

Building the item data from the game takes 1–5 ms, and pictures are the game's existing sprites, so nothing is generated. The cost was creating the UI rows, which is why pooling, not caching, is the fix. Rows are kept for the session: after the 600-row test the pool holds 599 hidden rows, which is small in memory. Full virtualization (only visible rows) is not needed at these numbers. It would also complicate MenuNav stepping, so it's left out unless a much bigger library measures slow.

## 9. Manual verification and known limitations

**Observed in game (Nick's runs, logs and journeys read):**
- Tour on 0.83.0 and 0.83.1: every state opened, log clean of Reloaded errors. The only NullReferenceException comes from the game's own `Destructible.Die`, not Reloaded.
- A real strip weapon change: A on PATRIOT equipped it once, focus returned to the slot card, and the browser opened on the equipped row.
- Glyph sets switch correctly in the footer for Xbox, PlayStation and keyboard.

**Not yet verified in game:**
- Co-op guest picking (no network code changed).
- Picking for the binocular slot (the grenade slot was captured).
- Keyboard-only search and source keys (they share the deploy key mapping; prompts showed Del / F).
- 0.83.3's rail scroll reset.

**Known limitations:**
1. The 0.83.1 shots show the rail scrolled down, which hides COLLECTION. It kept the previous picker's scroll. Fixed in 0.83.3, built but not installed.
2. Weapons that list no stats show "Stats: this item lists none".
3. The first open of a session pays the full row-creation cost, about 135 ms for 113 rows at 1080p.
4. Separate thread: pink Workshop shaders on native Linux. A fix is in 0.83.2 and is being verified by that thread.
