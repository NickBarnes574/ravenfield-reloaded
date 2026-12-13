# UX-04c Loadout editor & equipment browser: review (0.83.10)

Status: **APPROVED by Nick, 13 Dec 20:03 UTC.** Both remaining checks passed: the 0.83.10 Start / Enter behavior and
live two-machine co-op equipment selection. Checkpoint 0.83.10 (commit `0444ca7`, code `135a62e`), test DLL sha1
`757ac52c`, kept in `builds/checkpoint-0.83.10/`. Cold-open time, row prewarming and pool memory move to the Content
Loading & Performance backlog. Not merged into main (UX-04 merges after UX-04e).

Section R covers the refinement pass Nick asked for on 13 Dec 19:00 UTC (F1 to F5 after the 0.83.6 review). Section 0
is the 0.83.6 review, which still holds for everything R doesn't change. Sections 1 to 9 are the 0.83.1 review.

## R. Refinement pass (0.83.7 to 0.83.10)

**Exact build.** 0.83.10, branch `claude/project-thread-2jbwut` commit `135a62e`. Test DLL = local `testbuild-083`
commit `70550f2` (0.83.10 + Kabar [Fire] logging only; no shader fallback code), sha1
`757ac52cf3812aab857a4649c567b428482149c4`, `builds/0.83.10/`, installed and hash-checked on the laptop and the desktop
13 Dec 19:4x UTC. The captures and timings are from **0.83.9** (sha1 `086af429`, laptop under Proton, 13 Dec 19:35–19:37
UTC). 0.83.10 differs from 0.83.9 only in what Start / Enter do when focus is on the rail or a header box (R.1, F4);
every screen looks the same.

### R.1 What changed

| Item | Change | Status |
|---|---|---|
| F1 navigation | Right from a list row does nothing. Up from the header does nothing. Left from Search goes to the rail; Left/Right otherwise stays inside the header, and Right from Sort does nothing. Rail Right / list Left return to the row you left there (or equipped, first allowed, Clear filters / the active filter). The details panel is not a navigation stop | Manually verified in game (Nick's 0.83.8 run) |
| F2 performance | (a) Each item keeps its row while the picker is open, so a filter change re-binds nothing. (b) Hidden rows are no longer switched off (`SetActive`): they drop out of layout (`LayoutElement.ignoreLayout`) and become invisible and unfocusable (`CanvasGroup` alpha 0, not interactable; transparent meshes culled). (c) The rail is pooled too: the COLLECTION block is built once, tag rows are re-bound, counts update in place (0.83.9). Focus, scroll position and eligibility rules are unchanged | Measured (R.2) |
| F3 source selection | Y, F or clicking Source opens a compact SOURCE popup built from Kit parts: All packs plus every source with its item count, the current one marked Selected (green outline + check), scrolling. The list only changes when a source is picked with A or a click; B / Esc closes it with nothing changed | Manually verified in game (Nick's run; shot `equipment-source-list`) |
| F4 prompts | The A prompt names the focused action: Equip / Why not on rows, Filter on the rail, Clear filters on that button, Search / Source / Sort on the header boxes. The empty picture box is hidden when nothing is focused. 0.83.10: Start / Enter now do exactly what the EQUIP button and its footer prompt ("Enter Equip M1 GARRET") show while focus is on the rail or the header; in 0.83.9 the prompt showed but Start did nothing there. With no eligible result, Start still does nothing | Shots verified (0.83.9); the 0.83.10 Start change is built, not yet tried in game |
| F5 thumbnails | Not changed (optional). The art keeps its own black backing; see F5 in 0.5 | Unchanged |

### R.2 Performance, same collection and machine

Laptop, Windows build under Proton, 475 primary / 295 gear / 118 secondary / 126 grenade items, 1920×1080 (1280×800
within the same ranges).

| Case | Target | 0.83.6 | 0.83.8 | **0.83.9** |
|---|---|---|---|---|
| Cold open (first open of a session, 474 rows created) | < 1 s | 1342 ms | 1607 ms | **1497 ms (missed)** |
| Warm open, primary | < 200 ms | 180–565 ms | 54–259 ms | **62–154 ms** |
| Warm open, other slots (secondary / gear / grenade) | < 200 ms | 170–390 ms | 134–233 ms | **56–106 ms** |
| Filter change (tag, search, source, collection) | < 100 ms | 300–380 ms | 32–40 ms (168–199 when a favorite/recent count changed) | **34–43 ms, all cases** |
| 600-row fixture, warm | | 140–160 ms | 6–10 ms | **6–9 ms** |

- **Cold open misses the target.** All of it is creating the 474 rows once (1.28 s of the 1.5 s). The simpler
  optimizations can't remove that. The next step, if wanted, is to create the rows a few per frame in the background
  while the deploy screen is open, so the first open is warm. Full virtualization isn't needed for any other case.
- The preset slot browser has its own pool, so its first open of a session is also cold (2.5 s for 468 items in the
  tour); later opens are warm.
- **Row pool memory.** Measured with a forced collection before and after creating 474 rows: about 50 MB managed and
  5 MB native, roughly 100–120 KB per row. The managed figure still includes whatever else the game allocated in that
  frame (for example lazily loaded weapon pictures), so treat it as an upper bound. Each row is 10 UI objects.

### R.3 Verification

| Check | Result |
|---|---|
| Corrected navigation routes | Passed (Nick, 0.83.8) |
| Source selection and cancellation | Passed (Nick, journey: picked Cold War, Vietnam NATO, All packs; tour opened and cancelled it without changing the list) |
| Contextual prompts and empty states | Passed (shots: `equipment-empty` shows "Click / A Clear filters", no picture box; `equipment-rail-focus`; header prompts) |
| Comparable performance measurements | R.2 |
| Controller-only search | Nick reports it works; the journey only recorded mouse and keyboard in the browser this time, so there is no pad press count for it |
| Two-machine co-op equipment selection | Passed (Nick, 13 Dec 20:03 UTC) |
| Smoke test: deployment, preset draft editing, army grid | Passed (Nick, 0.83.8) |
| Start / Enter on the rail (0.83.10) | Passed (Nick, 13 Dec 20:03 UTC) |

Log on 0.83.8 and 0.83.9: no Reloaded errors. The errors present come from the game and Workshop weapons
(`Seat.Awake` while spawning a Workshop weapon, the FRBipod Lua script). Logs kept as `log-0.83.8.txt` and
`log-0.83.9.txt`.

### R.4 Native Linux Workshop shaders

Still **unresolved on native Linux.** Running the Windows build under Proton is a workaround that makes those Workshop
shaders render; it doesn't prove native compatibility. The shader fallback branch (`claude/project-thread-6u7oxz`)
stays unmerged and out of test builds, documented separately from UX-04c.

### R.5 Still open

- Cold open above 1 s (R.2).
- Two-machine co-op equipment selection check.
- F5 thumbnail widths / transparent art (optional).

---

## 0. Final fixes (0.83.6) and same-build results

**Exact build.** 0.83.6, branch `claude/project-thread-2jbwut` commit `e0fb5f1`. Test DLL = local `testbuild-083` commit
`5cebdff` (0.83.6 + Kabar [Fire] logging only; **no shader fallback code**), sha1 `1ad2d77c8683ea64bb952a1ae757d045ce3fa5fc`,
`builds/0.83.6/`. Installed and hash-checked on the laptop and the desktop 13 Dec 18:19 UTC. Captured on the laptop
(Windows build under Proton) 13 Dec 18:23–18:25 UTC: 74 shots, 37 per resolution, in `shots/0.83.6/`.

### 0.1 What changed

| Item | Fix | Status |
|---|---|---|
| P1 empty results | With no eligible result the details panel shows "No item selected" plus the reason ("No equipment matches these filters" / "Everything listed is not allowed here"), no picture, no stats, no comparison. EQUIP is disabled and reads just EQUIP; Start does nothing (it only acts on a focused, allowed row). CURRENTLY EQUIPPED stays as plain context. The EQUIP button only ever acts on an item the current filters list (`EquipmentList.Current`): the focused row, else the row the D-pad returns to. Changing a filter refocuses the last row, the equipped item, or the first allowed row, in that order | Manually verified in game (shot `equipment-empty`, `favorites-empty`; Nick's run) |
| P1 collection rail | All / Favorites / Recent sit in a fixed block; only GAME TAGS scrolls. The 0.83.3 scroll reset stays (tags list starts at the top on every open) | Manually verified in game (`equipment-tags-scrolled` at both sizes shows COLLECTION in place with the tag list at its end) |
| P1 navigation | Explicit D-pad rules (`EquipmentList.Direction`, called from each host's `OnDirection`): rail Right goes to the list row you left (else equipped, first allowed, or Clear filters); list Left goes to the rail row you left (else the active filter); Up from the first row or from "All" goes to Search; Down from the header goes to the list. Everything else stays spatial | Partly verified: see finding F1 |
| P2 footnote | "Browsing does not change your equipment" / preset: "Changes only this preset, not your current loadout". The verb and glyph live only in the footer prompts, which follow the active device | Manually verified in game (shots) |
| P2 comparisons | No comparison between different kinds of equipment. The kind comes only from the game's own type tags, i.e. tags carried by vanilla items (ASSAULT, MARKSMAN, ANTI ARMOR, EQUIPMENT, ...). Workshop pack-name tags (NATO, COLD WAR COLLECTION, ...) don't count. Two items with different type tags are not compared; an item with no type tag can't be told apart and still compares (`EquipmentQuery.TypeTags` / `Comparable`) | Automated-test verified (8 new checks) |
| P2 thumbnails | The game's art has its own baked black background at varying aspect ratios, so a grey Thumbnail tile around it read as mixed boxes. The art is now drawn at full thumbnail height straight on the row; the Thumbnail backing only shows when there is no art (missing picture, Nothing). No new colors, no rendering | Manually verified in game; see F5 |
| Performance logging | Every open is logged as `cold (N new rows)` or `warm`, and cold opens log the row pool's size and an approximate memory figure | Built, read from the log (0.3) |

Tests: full pure suite passes; Equipment now 69 checks (was 61).

### 0.2 Gameplay checks (Nick, 13 Dec ~18:25–18:30 UTC, laptop)

Nick reports the checks passed except co-op (the desktop was in use). From the log and the journey:

| Check | Result |
|---|---|
| Empty results and safe confirmation | Passed (Nick). Empty search shows the cleared panel, disabled EQUIP |
| Filter and region navigation | Mostly passed; see F1 |
| Real favorites and recent | Passed: Favorites (2) and Recent (8) from real picks; RK-88 equipped from Favorites |
| Equip / cancel and focus restoration | Passed: each equip returned focus to the originating strip card (RK-88, DAGGER, SPEARHEAD ×2, Binoculars); CANCEL returned to deploy with nothing changed |
| Multi-slot equipment | Passed: gear 4 opened and equipped (Minigun Support, then DAGGER) |
| Grenade and binocular selection | Passed: SPEARHEAD into the grenade slot (×2), Binoculars into the binocular slot |
| Saved preset draft isolation | Passed (Nick) |
| Keyboard-only navigation | Passed (Nick). The journey shows keyboard search typing |
| Host and guest co-op | **Not run** (desktop busy). No network code changed in UX-04c |
| Deployment and army grid regression | Passed (Nick) |

Log: no Reloaded errors. The only errors are the game's own particle-mesh warnings and RavenM's known one-off
"Packet failed to send" at startup.

### 0.3 Performance: cold vs warm, and the pool

The laptop now runs the Windows build under Proton, which loads more of Nick's Workshop content: the primary list is
**475 items** (was 113), gear 295, secondary 118, grenade 126.

| Case (1920×1080 unless noted) | Measured |
|---|---|
| Cold open, primary 475 items (474 rows created) | 1342 ms (rows 1173 ms) |
| Warm open, primary 475 items | 180–565 ms; 180–190 ms when the previous list was the same, 280–565 ms otherwise |
| Warm open, gear 295 / secondary 118 / grenade 126 / binoculars 5 | 175–390 / 260–345 / 170–185 / 89 ms |
| Filter or search change on the 475 list | 300–380 ms |
| 600-row fixture, first build / warm | 737 ms / 140–160 ms (1.8 ms of row work) |
| 1280×800, warm primary | 190–505 ms |

**Row pool memory.** The log measured about 54 MB managed + 33 MB native while creating 474 rows (67 MB + 37 MB for
599). This is an **upper bound, not a per-row cost**: the measurement counts everything allocated in that frame,
including garbage and the game's own lazy loading of weapon pictures, and garbage isn't collected in between. Each
pooled row is 10 objects (card, thumbnail, picture, name, source, state, lock, star, outline, check). A realistic
uGUI cost for that is in the low tens of KB per row, so a few MB for the pool, but this run doesn't prove it.

**Finding F2 (performance).** With 475 items, warm opens and filter changes take 0.2–0.5 s, which is noticeable.
Re-binding rows is cheap (2 ms when the list is the same). The time goes on switching hundreds of pooled rows on and off
(`SetActive`) and the full layout pass over all of them. A fix that keeps the pool and adds no virtualization: stop
toggling rows that stay hidden, and skip the layout work for rows outside the list. Not done in 0.83.6; measured only.

### 0.4 Discovery journeys (journey log, same build)

| Journey | Inputs | Notes |
|---|---|---|
| Neighbouring weapon (reference) | 5 (Y, DRight, A, DDown, A) | unchanged; same as 0.82.0 |
| From Favorites, any distance in the full list | 8 by pad: Y, DRight, A to open, then DLeft (rail), DDown (Favorites), A, DRight (first favorite), A (equip). +1 per row inside Favorites | RK-88 at 18:26 UTC |
| By search, keyboard + mouse | click Search, 4 keys ("e fe"), click DONE, click the weapon (3 clicks + 4 keys after opening) | [MOD]PEW Laser Rifle out of 475 items |
| By source, mouse | 5 clicks on Source to reach the 5th of 28 sources, then a search to narrow | Source only steps forward, one pack per press |

These show the list's discovery tools reach any item in a fixed number of inputs, while the old grid's cost grew with
distance. They don't prove an overall reduction in inputs: the neighbouring-weapon case is still 5 before and after,
and no pad-only search journey was recorded (the on-screen keyboard costs several moves per letter).

### 0.5 Findings from this run (outstanding)

- **F1 Navigation.** The new rules worked (DLeft from the list landed on the rail filter, DRight returned to the row,
  DDown from the header went to the list). Two moves stayed spatial and were unpredictable: Right from a list row went
  to Search near the top of the list and to CANCEL near the bottom, and Up or Left from the header controls landed on an
  arbitrary list row. Fix: Right in the list does nothing (A or Start equips; the mouse has the buttons), Up from the
  header does nothing, Left from Search goes to the rail.
- **F2 Performance** with a 475-item library (0.3).
- **F3 Source stepping.** Source cycles one way through 28 packs. Y / F could step back too, or open a short pick list.
- **F4 Prompt on the empty state.** The footer still reads "Click / A Equip" while CLEAR FILTERS is focused.
- **F5 Thumbnails.** Most art now reads as one black tile per row, but tiles differ in width with each picture's aspect
  ratio, and the few Workshop pictures with a transparent background (e.g. M41B in `equipment-gear`) sit straight on
  the row with no tile. Making every tile the same would need a black backing color, which the token set doesn't have.

### 0.6 Not verified

- Co-op host and guest equipment selection (desktop busy).
- Pad-only search with the on-screen keyboard (no journey).
- Sections 1–9 below are the 0.83.1 review. Its limitation 1 (rail scroll) is fixed. Its limitation 4 (shaders) is worked around by running the Windows build under Proton; native Linux shader compatibility remains unresolved (R.4). The shader fallback is no longer in test builds.

---


## 1. Build, commit, rollback

| | |
|---|---|
| Reviewed build | 0.83.1, branch `claude/project-thread-2jbwut` commit `543706b`. Test DLL = local `testbuild-0822` (0.83.1 + Kabar [Fire] logging + shader fallback 1cf3fa8), sha1 `5497af45`, `builds/0.83.1/`. Captured on the laptop 13 Dec 17:36 UTC |
| Installed now | 0.83.2 (same browser code + shader follow-up fd672d2), sha1 `b83c0f8d`, laptop + desktop |
| On the branch, not installed | 0.83.3 (`2355b64`): rail scroll reset on open (see 9) |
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

70 shots per run at 1920×1080 and 1280×800, taken by the Shift+F6 deploy tour. The zip holds the 0.83.1 run (the reviewed build) and the 0.83.0 run at 1920×1080 (before the 0.83.1 fixes).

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
