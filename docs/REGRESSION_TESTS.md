# Regression tests

Run `./tests/run.sh` (pure logic, mono) on every change. Run the manual checklist below before every release: with the pad first, then the starred items with mouse and keyboard. Afterwards search `BepInEx/LogOutput.log` for `MISMATCH`; any hit is a failure.

Verification labels: Implemented, Built, Manually verified in game, Automated-test verified, Untested. Compiling, or a screen that looks right, is not verification.

## Loadout and weapon selection

For each slot: open the picker, check which card is focused and marked EQUIPPED, change the weapon, cancel once, and deploy.

- [ ] Primary: the picker opens on the equipped weapon's category; that card is focused and green EQUIPPED
- [ ] Primary: after changing it, reopening shows the new weapon as EQUIPPED
- [ ] Secondary, gear 3, 4 and 5: EQUIPPED is the real item, not NOTHING
- [ ] Details pane shows the image and name on the first open of a second match
- [ ] Moving the highlight over many cards, then B, leaves the loadout unchanged
- [ ] After each pick and each cancel, the highlight is back on the slot you opened
- [ ] Large gear from gear 4, 3 and 5, and back to a small item: the column and focus are correct
- [ ] Category LB/RB, weapon pack Y, favorite R3; an empty pack shows the message
- [ ] Grenade and binocular slots list only their kind; NOTHING empties them in game
- [ ] Deploy: the weapons in hand match every row on the deploy screen
- [ ] Change the loadout while alive, then RESPAWN: the new loadout spawns
- [ ] Restricted team weapons are not listed, including in extra slots
- [ ] * Mouse: click to pick, CANCEL button, right-click favorite, wheel scroll; Backspace cancels

## Frontend and navigation

- [ ] Home, Play, Content and Settings tabs with LB/RB; B on Home asks to quit
- [ ] Quick Play, Edit match and Map list shortcuts land on the right screen and back
- [ ] Content: map library categories, play now, set up, add to map list, favorite
- [ ] * Mouse hover and click everywhere above; no flash of stock menus between screens

## Settings

- [ ] Every category opens; values change only in edit mode or on left/right rows; reset restores the default
- [ ] Values persist after a game restart
- [ ] In game: pause, Settings, back returns to the pause menu with focus on the same entry

## Match configuration and map lists

- [ ] MATCH tab: change every row; start a match; settings are remembered next launch
- [ ] Armies & mutators: team editor tabs, presets save and load
- [ ] Map list: create, rename, add, reorder, remove, per-map overrides, list defaults
- [ ] Changing the MATCH tab does not change a saved list
- [ ] Run a list: match end, countdown, auto-advance, skip, end early, repeat, shuffle, return to frontend

## Deploy, gameplay and pause

- [ ] Spawn list and map markers; X jumps to the loadout, Y to the spawn points; deploy at the chosen point
- [ ] On foot: move, look, fire, aim, grenade, binoculars, weapon wheel, squad wheel
- [ ] Vehicles: ground, helicopter, plane, boat; seats; free-look
- [ ] Pause: resume, settings, restart, quit to menu (each confirms); B resumes; THIS MATCH info is right
- [ ] * Keyboard and mouse play a full match with no controller connected

## v0.44 Deploy screen

- [ ] Dying opens the new deploy screen with no flash of the stock layout; so does the first deploy at match start
- [ ] Solid theme background (no level behind); the game mode score banner is hidden while the screen is up and back after deploying
- [ ] Header: DEPLOY, then mode, map, night and (in a map list) "map N of M, next: X"; score pill top right: team scores, one lettered dot per point in its owner color, time
- [ ] BATTLE PLAN / DEPLOYMENT tabs sit in the header and still switch (click and LB/RB)
- [ ] Captions YOUR LOADOUT (X glyph with a pad), BATTLEFIELD (LT RT zoom), DEPLOYMENT POINTS (Y glyph)
- [ ] Loadout column: thumbnail rows; picking large gear shows one taller row captioned LARGE GEAR 4 + 5; picking small gear again brings back two rows; grenade and binoculars side by side
- [ ] Grenade and binocular rows still present and pickable
- [ ] Spawn rows: owner dot, "A · Name", chips (Front line, N vehicles, Contested in orange, owner for other teams); enemy points dimmed and not selectable
- [ ] Map markers are team-colored dots with the letter inside; contested ones have a pulsing orange ring; the chosen one has the accent ring; legend bottom right
- [ ] Selected panel shows the highlighted point (row or marker) or, with nothing highlighted, the deploy point: name, status, vehicles by type
- [ ] Deploy button bottom right, sized to its label: [Menu glyph] DEPLOY AT B; spawns there (pad Start/A and mouse)
- [ ] While alive (open the loadout screen in a match): button reads RESPAWN in red, no target text; pressing it asks "Respawn now?", Keep playing does nothing, Respawn kills and shows deploy
- [ ] Zoom: RT/LT, E/Q and the mouse wheel over the map step 1x, 1.5x, 2x, 3x; the view follows the highlighted point and never shows past the map edge; markers stay the same size
- [ ] After deploying, the in-game minimap corner is normal size (no leftover zoom), and so is the strategy map
- [ ] 16:9, 16:10 and 21:9 windows: columns don't overlap and the map stays square
- [ ] Footer (pad): A Select, X Loadout, Y Spawn points, LB RB Battle plan, B Back, left-aligned at the bottom, level with the deploy button
- [ ] Colors match the wireframe palette (docs/UI_DESIGN_SYSTEM.md, In-match tokens); other screens unchanged
- [ ] Face-button glyphs are gray (no green A / red B) everywhere, Xbox and PlayStation
- [ ] All v0.36 loadout checks above still pass

New releases add their own section here.

## v0.45 Design tokens

- [ ] Main menu, Play, Content, Settings: background is flat #161A1E (slightly lighter and grayer than before), cards #2E343D, focused card #393E4A with a thin orange outline, no brown or orange-tinted focus fill.
- [ ] Kit buttons: primary orange with dark text; Delete/Danger buttons gray with red text (no red fill).
- [ ] Modal dialogs (action menu, rename box) dim the screen behind them.
- [ ] Pause menu: dim scrim over the game, side panel #21242C, no orange edge line.
- [ ] Weapon picker: background, tabs and details pane use the same palette; favorite star orange, others gray.
- [ ] Map lists, match setup, armies, team editor: no translucent white cards; tier pills readable.
- [ ] Game menus reskinned by Skin (Options, Instant Action): pressed buttons gray, not orange; slider tracks visible.
- [ ] Deploy screen unchanged from v0.44.3 except hovered/focused spawn rows use #393E4A.
- [ ] `./tests/run.sh` passes (token file and Tokens.cs agree; literal ceilings hold).

## v0.46 Glyph system

- [ ] Kit screens (frontend, settings, match setup): footer prompts show controller glyphs with a pad, keycaps (Click, Esc, Tab, F, Del, M, Enter) after using mouse or keyboard, and switch back when the pad is used. No restart needed.
- [ ] Tab rows (LB / RB beside the tabs) switch to a single Tab keycap on keyboard.
- [ ] PlayStation pad: Cross/Circle/Square/Triangle, L1/R1 glyphs everywhere, including the IMGUI bar over game menus.
- [ ] Game menus (pause, options, weapon picker): bottom bar glyphs are the same size (30) as in Kit footers.
- [ ] Deploy: with keyboard the button reads "[Enter] DEPLOY AT X" with no empty gap; Enter deploys (respawn confirm still appears when alive). With a pad the Menu glyph is back.
- [ ] Settings > Button layout: no colored ABXY chips anywhere.

## v0.47 Components and gallery

- [ ] Hover a card with the mouse and focus one with the pad: both turn #393E4A; focus also has the thin orange outline. No brighter-than-spec hover.
- [ ] Secondary buttons (action menu entries, Cancel) are #393E4A; Delete/Quit entries have red text, no red fill.
- [ ] Weapon picker: no orange underline under the title, ALL PACKS chip is gray with a thin orange underline when selected, no white bars on cards, equipped card says EQUIPPED in green text (no green border or pill).
- [ ] Pause menu: no orange bar under PAUSED.
- [ ] Kit screen titles slightly smaller (44) and off-white.
- [ ] Gallery: set Debug.ComponentGallery = true, press F9 in a menu. All five sections render; X cycles Xbox/PlayStation/Keyboard prompts; Y toggles long text; B closes; the prompt override is gone after closing.
- [ ] Gallery off by default: F9 does nothing.

## v0.48 Deploy reference

- [ ] Margins slightly wider (52), columns still 25/48/27, 8 px gaps between loadout cards.
- [ ] Weapon names larger (22), slot captions readable, grenade/binocular names fit.
- [ ] Spawn rows a little taller (60); chips readable; Title Case names.
- [ ] Map markers bigger (42) with dark letters; amber ring on the selected one; contested points have a still amber halo and a "Contested" note.
- [ ] Deploy button taller (66). While alive it is gray with a red RESPAWN label; the respawn confirm still appears.
- [ ] Selected-location panel fits its text with and without vehicles.
- [ ] Compare a 16:9 screenshot with docs/design/references/deploy/ and DEVIATIONS.md.
- [ ] v0.48.1: score pill larger (62 high, 22 px scores, 32 px markers).
- [ ] v0.48.1: moving the highlight over spawn rows or markers does not change the selected-location panel; pressing A on a point does.
- [ ] v0.48.1: the focus ring hugs cards and buttons on every menu (no gap, same corner rounding); map markers get a round ring.
- [ ] v0.48.1: keyboard mode shows the Enter keycap before "DEPLOY AT B" without overlap.
- [ ] v0.48.2: deploy: the chosen point's row is muted green with a green outline and check; moving focus onto it swaps the green outline for the orange ring, keeps the green fill and check.
- [ ] v0.48.2: deploy map: chosen marker keeps its team color plus a small green check badge; focused marker gets an orange ring.
- [ ] v0.48.2: long vehicle lists in the selected-location panel wrap onto a second line.
- [ ] v0.48.2: weapon picker: equipped card green + check (left of the star) + EQUIPPED label.
- [ ] v0.48.2: team editor: chosen skin, enabled weapons and vehicles are green with checks; mutators screen: active mutators green with a check left of ON.
- [ ] v0.48.2: map list map picker: picked maps green with a check.
- [ ] v0.48.2: gallery (F9) CONTROLS: Selected / Focused + selected / Equipped previews; live card 2 starts selected, A toggles.

## v0.49 Equipment browser

- [ ] Opening any loadout slot (primary, secondary, gear 3-5, large gear, grenade, binoculars) shows the browser with no flash of the game's picker; title names the slot.
- [ ] Starts on the equipped weapon's category, focused on it; equipped card is green with a check and EQUIPPED.
- [ ] A / click equips; same results as v0.36 (large gear moves, gear 4/5 swaps); focus returns to the slot.
- [ ] B, Esc, Backspace and the CANCEL button cancel; Esc does not also open the pause menu.
- [ ] LB/RB (Tab) cycle categories; Favorites and Recent tabs appear when they have weapons.
- [ ] X (Del) opens the search keyboard; results update while typing; clearing the search restores the list; focus lands on a card after closing.
- [ ] Y (F) cycles weapon packs; LT (Q) cycles sorting (Default, Name, Damage, Fire rate, Magazine, Reload).
- [ ] R3 / right-click toggles favorite; star and tabs update; focus stays.
- [ ] View (M) shows / hides weapons the team doesn't allow (dimmed, "Not allowed for EAGLE"); A on one only shows the reason.
- [ ] Details pane: image, pack, stat bars, "not listed" for missing stats, compare line against the equipped weapon, large gear effect line.
- [ ] Recent tab lists the last picks, newest first.
- [ ] Mouse: header Search / Pack / Sort controls click; wheel scrolls the grid.
- [ ] v0.49.1 team editor WEAPONS: same browser; on = green + check with rarity on the card; A on/off, X / right-click rarity; LT/RT (Q/E) categories ALL, ON, PRIMARY, SECONDARY, GEAR; View menu: search, pack, sort, bulk on/off/common, reset, copy; Y switches team and keeps the category; mouse toolbar works.

## v0.50 Saved loadouts

- [ ] Deploy screen: View (keyboard M) or the PRESETS button in the YOUR LOADOUT caption opens LOADOUT PRESETS; the footer shows View Presets. Not while paused.
- [ ] First open: "+ Save current loadout" and "No presets yet". A on it: name keyboard with a suggested name, Start saves, then the optional menu: all armies / only for this army / this army's default.
- [ ] Preview pane follows the highlight: slot rows with image, name and state as icon + word (OK, Equipped, Empty, Restricted, Missing, Not saved); large gear shows as LARGE GEAR 4+5; on the save row it shows the current loadout.
- [ ] The preset that matches the current loadout is green with a check ("In use"); focus on it shows the Accent ring, not the green one.
- [ ] A / Start / click / APPLY on a compatible preset equips it, closes, and the deploy slots show it; Enter then deploys with it. Grenade and binoculars change too.
- [ ] A preset with a weapon the army doesn't allow or a removed pack: summary in amber, REVIEW & APPLY; the confirm lists each slot, the reason and what it keeps; "Apply the N available items" keeps those slots; the preset file is unchanged afterwards.
- [ ] LB/RB (Tab) filter All / Compatible / This army; empty filters explain themselves.
- [ ] Y Edit: replace with current loadout, rename. X Delete asks first. View / right-click More: rename, duplicate, replace, association, set or clear the army default, delete.
- [ ] Army default: start a new match with that army; the default goes on at the first deploy screen (toast), or a toast says it has unavailable items.
- [ ] Last used: reopening the screen focuses the preset applied last for this army.
- [ ] Files: BepInEx/Reloaded/Loadouts/<name>.txt per preset and _memory.txt; deleting a file in a session leaves the rest working.
- [ ] Mouse and keyboard: rows click to apply, right-click opens More, Del / F / M / Tab / Enter / Esc work; B / Esc closes back to deploy without opening the pause menu.
- [ ] v0.50.1 Y Edit (and "Edit preset first" in the confirm): EDIT PRESET with name and slot rows; A on a slot opens the browser for that slot only (gear 3 and 5 no large gear, gear 5 hidden next to large gear, grenade/binocular slots their own items); not-allowed weapons listed with a note and pickable; picking returns to the row; X / right-click empties; Start / SAVE saves; B with changes asks Keep editing / Save / Discard; the current loadout never changes until you apply.

## v0.51 Match configuration on the design system

- [ ] Instant Action hub (Match, Map Lists, Armies & Mutators), map picker, game mode picker, map list entry editor and team editor: text sizes follow the type scale (titles 30, item names 22, body 20, secondary 17, labels 16); nothing critical smaller than 16; long map, skin and vehicle names wrap instead of shrinking.
- [ ] No orange outside focus rings, primary buttons and favorite stars: the open map list and vehicle slot have a thin neutral marker; map entry numbers, the list defaults gear icon and override summaries are neutral.
- [ ] Overrides: "●" before the setting name (settings rows) or the summary (map entries); values stay readable white.
- [ ] Mutators: active = green Selected card with check and a green "ON" word, no green pill; inactive = neutral "OFF" pill.
- [ ] Team editor vehicles: tier pills neutral with the word (Common / Uncommon / Rare); details pane text the same; open slot marker neutral.
- [ ] Game mode picker: the current mode is the Selected state (green fill, outline, check), not an orange CURRENT tag.
- [ ] Map list auto-advance toggle: ON = muted green fill + "ON" text; OFF = neutral. Moving a map entry: neutral highlight + "MOVING".
- [ ] Controller, mouse and keyboard work as before on every one of these screens.
- [ ] v0.51.1 Choose map: cards fill the row up to the details pane (4 columns at 1080p, also at 16:10 and 21:9); the current map is green with a check and focused first; list defaults card shows the first map, "In order" centered.

## v0.52 Frontend shell on the design system

- [ ] Every Reloaded screen (frontend tabs, IA hub, pickers, browser, presets) sits 52 px from the screen edges (was 64); headers, tabs, footer prompts and action buttons line up with the content.
- [ ] Home: Quick Play card label neutral ("QUICK PLAY · your last match"), map name 44, recent/favorite tiles and shortcuts 8 px apart, right column 24 px from the left column; tile names wrap at 16+.
- [ ] Play: route cards 24 px apart, titles readable.
- [ ] Content: open section has a neutral bar (no orange); 24 px between sections, grid and details; the library grid fills its column (no dead gap).
- [ ] Wordmark "RAVENFIELD RELOADED" with RELOADED in Accent; version note bottom right.
- [ ] Controller, mouse and keyboard as before; no flash of the stock menu.

## v0.52.1 custom artwork

- [ ] First start creates `BepInEx/Reloaded/Images/README.txt`.
- [ ] `Images/splash.png` (or .jpg) replaces the startup splash; without it the built-in splash shows.
- [ ] The old `BepInEx/Reloaded/splash.png` still works when `Images/splash.*` is absent.
- [ ] `instant-action.png`, `map-lists.png` replace the PLAY tab card pictures; deleting a file brings the default back.
- [ ] Replacing a file while the game runs shows the new picture the next time the PLAY tab opens.
- [ ] An unreadable file logs `[Images] could not read` and the default stays.

## v0.53 pause and Settings on tokens

- [ ] Pause: sidebar title PAUSED at Display size, subtitle, buttons 60 px with 8 px gaps, THIS MATCH block still below the buttons at 16:9, 16:10 and 21:9 (no overlap).
- [ ] Pause footer reads "Ravenfield: Reloaded 0.53.0".
- [ ] Pause scrim ~45% Background, no tint; Settings from pause still covers the pause panel.
- [ ] Settings: category rows 60 px, description title/body/footer readable; "● changed from default" is neutral (no orange).
- [ ] Settings frontend title keeps the orange RELOADED wordmark.
- [ ] Mouse, keyboard and pad navigation unchanged on pause and Settings.

## v0.54.0 infantry HUD (health, weapon, extras)

- [ ] On foot: Reloaded health panel bottom left, weapon panel bottom right, grenade/binocular chips above it; the game's health and weapon panels are gone.
- [ ] Health number and bar match the game (min 1); under 30 both turn Danger red.
- [ ] Magazine / spare match the game for rifle, pistol, launcher, medkit/ammo bag; infinite shows ∞; empty magazine Danger, under a quarter Warning.
- [ ] Mode caption shows the sight mode name on weapons with several, else AUTO/SEMI; nothing for single-shot.
- [ ] Reload bar appears only while reloading (standard reload), fills, then hides.
- [ ] Slot strip shows filled slots 1-5, current one on a neutral chip; switching weapons (Y, wheel, 1-5) moves it.
- [ ] Grenade chip count drops when throwing and refills on resupply; chips hide when the slot is off or empty.
- [ ] Chip glyphs: RB / D-pad down on Xbox and PlayStation art; G / B keycaps on keyboard (or the keys set in the config).
- [ ] Entering a vehicle: our HUD hides, the game's comes back; leaving: ours returns. Same on death, deploy, pause, Kit screens.
- [ ] Settings > HUD & RETICLES > HUD > Reloaded HUD off: the game's HUD returns at once.
- [ ] New match / map list next map: still correct (stock elements hidden again).
- [ ] 16:9, 16:10, 21:9: panels stay in the corners, nothing clipped.

## v0.54.1 squad panel, map, Spec Ops objectives

- [ ] With AI squad members (Spec Ops, or recruit in a normal match): squad panel above health with "SQUAD · FOLLOW / GO TO / HOLD", LB glyph, one cell per member (weapon icon or vehicle blip + health, Danger under 30), "+N" past 8. The game's squad icons and label at the bottom left are gone.
- [ ] Squad orders from the squad wheel update the title.
- [ ] No squad: no panel. In a vehicle: the game's squad panel returns.
- [ ] Map open (View): weapon panel and chips hide, nothing shows through the map; they return when it closes.
- [ ] Spec Ops: with the map open the objectives list shows (with lines to the map); keyboard Tab still shows it as before.

## v0.54.2 slot number keys

- [ ] Weapon panel slot strip shows number keys only (1-5, empty slots left out); current slot solid white, others outlined gray.
- [ ] Switching weapons moves the solid key; keys are crisp at 1080p and 1440p.

## v0.54.3 objectives bar and capture progress

- [ ] Battle: top-center bar shows tickets per team, armies left as pips (filled on the outside), one lettered dot per capture point in team colors; the game's score banner is gone while on foot.
- [ ] Point Match: bar shows both scores and the flags; game banner hidden.
- [ ] Letters on the bar match the deploy screen's letters.
- [ ] Standing in a point: white ring on its dot; capture panel under the bar reads CAPTURING / NEUTRALIZING / HOLDING, bar fills in the capturing team's color; the game's own capture widget is hidden.
- [ ] Equal numbers: CONTESTED in Warning; outnumbered on your point: LOSING in Warning; a contested point elsewhere gets a Warning ring.
- [ ] Skirmish, Domination, Spec Ops, Haunted: game banner stays, no bar; capture panel still works where there are capture points.
- [ ] Map open: bar and capture panel hide; closing the map brings them back.
- [ ] Deploy screen, death, vehicles, pause, Hud.ReloadedHud off: game banner comes back (deploy keeps hiding it as before).
- [ ] 16:9, 16:10, 21:9: bar stays centered, nothing overlaps the kill feed.

## v0.54.4 objectives bar feedback

- [ ] Battle: the game's infantry/flag panel under the bar is gone while on foot, and back on the deploy screen restore paths (death, vehicle, HUD off).
- [ ] Bar is larger (64 px, 36 px dots) and keeps the same width as tickets go from 3 to 2 to 1 digits.
- [ ] Weapon panel is narrower (320) with no overlap between name, ammo, reload bar and slot keys; long names end in an ellipsis.

## v0.54.5 game banner really hidden

- [ ] Battle and Point Match: the game's top banner is gone while on foot (faded, not disabled: GameManager re-enables the canvas every frame); it returns on the deploy screen exits, death, vehicles and with the HUD off, and F-key/photo-mode UI toggles still work.
- [ ] Weapons whose sight mode has the weapon's own name show AUTO/SEMI instead of the name twice.

## v0.54.6 objectives bar in vehicles

- [ ] Getting into a car, helicopter, plane or boat keeps our objectives bar and capture panel; the game's banner stays hidden; health/weapon/squad panels hide and the game's vehicle HUD shows.
- [ ] Getting out brings our on-foot panels back (weapon panel still hidden while the map is open).

## v0.54.7 objectives bar while dead

- [ ] Dying: our bar stays (kill cam, "Oopsie"), the game's banner stays hidden; deploy screen as before; respawning keeps the bar.
- [ ] Hiding the player HUD with the game's own toggle hides the bar too.

## v0.54.8 action prompts and hitmarker

- [ ] Weapon with fire modes picked up: "Change Fire Mode" chip lower center with the D-pad up glyph on pad, the bound key on keyboard; the game's keyboard-glyph panel is not visible.
- [ ] Spec Ops C4 on a locked vehicle: "Plant Timed Explosive (30s)" with Hold + X on pad, the Use key on keyboard.
- [ ] Dead: "Respawn" / "Change Loadout" prompts show with RT / Hold D-pad up.
- [ ] Missile / scope prompts: LT + RS combination; scope change shows its label (no pad bind).
- [ ] Switching pad <-> keyboard redraws the glyphs. Prompt disappears when the game hides it (auto-hide 10 s).
- [ ] Hitmarker shows four white ticks, same timing and sound; Options hitmarker toggle still works; HUD off restores the game's hitmarker.
- [ ] Hud.ReloadedHud off: the game's own prompt panel shows again.

## v0.54.9 Use context prompts

- [ ] Looking at a vehicle seat within 3 m: "Drive <vehicle>" / "Gunner seat · <vehicle>" / "Passenger seat · <vehicle>" with Hold + X (keyboard: the Use key); holding it enters that seat.
- [ ] Seat with a friendly AI: "(take over)"; locked (Spec Ops) vehicle: the game's C4 prompt instead; enemy-occupied seat: nothing.
- [ ] Facing a ladder within 3 m: "Climb ladder"; on it: "Get off ladder".
- [ ] No context prompt in vehicles, with the map open, or while the game shows its own prompt.

## v0.55.0 HUD settings

- [ ] Settings > HUD & RETICLES: groups HUD, HUD layout (preset, scale, opacity, safe area), HUD elements (Show rows; opacity/size with Advanced).
- [ ] Preset Minimal: only weapon panel (plus prompts/hitmarker when they happen); Standard: everything; changing one Show row flips the preset to Custom; picking a preset resets the rows.
- [ ] HUD scale 75 / 100 / 150: panels grow from their corners, chips above weapon and squad above health move with them, capture panel stays under the bar; no overlap at 16:9, 16:10, 21:9.
- [ ] HUD opacity 0 and 100: panel backgrounds only (text stays solid). Safe area 5%: everything moves in from all edges.
- [ ] Hitmarker opacity/size apply; HUD off restores the game's hitmarker size.
- [ ] Settings persist across restarts.

## v0.55.1 HUD preview and menu scale

- [ ] Settings > HUD & RETICLES on a HUD row: the preview box shows a miniature 16:9 screen with every shown element in place; the focused row's element has the Accent outline; changing Show/opacity/size/HUD scale/opacity updates it live; Safe area shows a dashed box (Accent while focused). Reticle rows still show the animated reticles.
- [ ] Hidden element being edited: dashed Accent outline where it would be. HUD off: "Reloaded HUD off".
- [ ] Interface > Menu Scale 85 / 100 / 115: all Reloaded screens (frontend, Settings, pickers, pause screens) resize live; nothing clipped at 115% on 16:9 and 16:10; game screens unchanged.

## v0.55.5 Spec Ops mission panel

- [ ] Spec Ops start: no notifications for the opening objectives; the nearest objective with a location is TRACKED (orange filled diamond, Accent word); others Pending (white outline diamond) with distance.
- [ ] Standard preset (Dynamic): the full list top left for 5 s after any change, then one line (tracked name, "450 m · 1 of 4 complete"); same width both ways, nothing resizes as distances change.
- [ ] Pad: tap View = map toggles open/closed; hold View = full list with the hint "Track another in the pause menu · OBJECTIVES"; D-pad keeps its normal actions; release View: no map.
- [ ] Keyboard: hold Tab = full list (the game's own list stays hidden). M still opens the map.
- [ ] Map open: our panel steps aside and the game's list with lines to the map shows (as in v0.54.1).
- [ ] Complete an objective: top-center "OBJECTIVE COMPLETE" (green) + name + "Next: …" when auto-track picked the next one; new/failed objectives get NEW OBJECTIVE / OBJECTIVE FAILED (red); several at once queue 4 s each.
- [ ] Mission end: MISSION COMPLETE / MISSION FAILED note (if the HUD is still up).
- [ ] Settings > HUD & RETICLES > Spec Ops objectives: Immersive = nothing until View/Tab held, no notifications, no auto-track; Assisted = list always; editing a row flips the preset to Custom. Preview box shows where the panel sits.
- [ ] HUD element "Objectives and score" off: panel and notes hidden, holding View/Tab still shows the list; its opacity/size apply to the panel.
- [ ] Other modes (Battle, Point Match, Skirmish): View behaves as before (MapButton hold/toggle), no panel.
- [ ] Restart the mission: the panel resets (no stale objectives, no notes for the new opening list).

## v0.55.6 Objectives in the pause menu

- [ ] Spec Ops pause menu: OBJECTIVES (flag icon) under SETTINGS; not shown in other modes.
- [ ] OBJECTIVES page: every objective with diamond, distance, state word; focus starts on the tracked one; A on a pending objective tracks it (orange diamond + TRACKED), A on a complete one shows a toast; B returns to the pause menu (doesn't resume). Mouse click tracks too.
- [ ] After resuming, the HUD panel shows the new tracked objective.
- [ ] Pause THIS MATCH in Battle: a long Score value wraps under itself and Flags/Time stay on their own lines.

## v0.55.8 Tracked objective world marker

- [ ] Tracked objective with a location: orange diamond on it in the world with the distance under it ("470 m"), on foot and in vehicles; follows smoothly while turning.
- [ ] Off screen (sides, above, below, behind): orange chevron at the screen edge pointing toward it, distance just inside; turning around moves it the right way; straight behind points down.
- [ ] Hidden while the map is open, while dead, with Immersive preset or Settings > Spec Ops objectives > Mission Marker off (preset turns Custom); Safe area 5%: chevron stays inside.
- [ ] Changing the tracked objective in the pause menu moves the marker.

## v0.56.0 Vehicle HUD

- [ ] Tank / car driver: vehicle panel bottom left (TANK · DRIVER, seat squares, name, health %, km/h), stock vehicle info hidden; health under 30% turns Danger; squad panel sits above it.
- [ ] Gunner seat: weapon panel shows the mounted weapon (ammo, spare, reload bar), number strip when the seat has 2+ weapons; switching weapons updates it.
- [ ] Unarmed seat (driver of a jeep, passenger): no weapon panel, chips drop to the bottom right. Passenger who can shoot: your own weapon and slots.
- [ ] Countermeasures (driver of an armed vehicle/aircraft): chip "B Flares/Smoke READY" (Success), then the cooldown in seconds counting down; keyboard shows the bound key.
- [ ] Helicopter pilot: flight readouts bottom center SPEED km/h, ALTITUDE m, CLIMB m/s; AUTO-HOVER chip when on; the game's own screen-space helicopter numbers are gone; cockpit (in-model) displays untouched.
- [ ] Plane pilot: SPEED, ALTITUDE, HEADING (000-359°); GEAR DOWN chip while the gear is out, AIRBRAKE while braking.
- [ ] Boat: BOAT caption + speed line. Modded/unknown vehicle: VEHICLE caption, panel + mounted weapon only. Turret: TURRET · GUNNER.
- [ ] Reticle-side health bar / ammo next to the vehicle reticle is gone while the HUD shows; back with Reloaded HUD off.
- [ ] Map open: weapon panel, chips and flight readouts step aside. Leaving the vehicle: infantry HUD returns, no leftovers; HUD off: game vehicle info and aircraft numbers come back.
- [ ] HUD settings: Health element hides/scales the vehicle panel, Weapon the weapon panel + flight readouts, Extras the vehicle chips.

## v0.57.0 Wheels and markers

- [ ] Hold Y on foot: weapon wheel as ring segments (Surface), highlighted one Accent with dark text, equipped weapon with a green check, ammo under each name; release picks, stick back to centre + release cancels; prompt bar shows RS / Y (PlayStation glyphs on a PS pad).
- [ ] Hold D-pad up in a vehicle: seat wheel, your seat checked, "AI · swap" / "free" / "player" under each; a seat taken by a player is dimmed and can't be highlighted.
- [ ] Hold LB: squad wheel titled "SQUAD · n". Aim at an enemy/neutral flag: first item "Capture B" and a grey marker on the flag; release sends the squad (strategy map shows an attack marker). Own flag: "Defend B". Empty friendly vehicle: "Board <name>", squad takes it. Ground: "Go here". Sky: dimmed "Go here". Preview marker disappears when the wheel closes.
- [ ] Recruit is dimmed ("aim at a soldier") unless you aim at a friendly soldier who can join; then it works as before.
- [ ] Aircraft spots (tap LB / X): your spots white outline diamond + number + distance, enemy vehicles red and larger, enemy soldiers red and smaller, friendly vehicles team blue/red; off screen a chevron at the edge in the same color with the label; lifetime fade still works; double tap clears.
- [ ] Spec Ops: tracked objective unchanged (orange diamond + distance, orange chevron). Other pending objectives with a position: small grey outline diamonds, name + distance only near the crosshair, no chevrons; completed ones vanish.
- [ ] Settings > HUD > Spec Ops objectives: Mission Markers Off / Tracked / All; Immersive preset sets Off, Standard/Assisted set All; changing it alone shows Custom.

## v0.57.1 Weapon wheel on the left stick

- [ ] Hold Y on foot: the wheel is picked with the LEFT stick (prompt shows LS), you stop walking while it is open, the right stick does nothing. Walking forward while opening it does not pre-pick the top item: the stick must come back to the centre first.
- [ ] LB squad wheel and D-pad-up seat wheel still use the right stick.

## v0.58.0 Tactical map

- [ ] Open the squad map (LB wheel > Squad map, or the game's squad map key): the TACTICAL MAP screen shows, no flash of the stock strategy screen; the game minimap sits on the right with flags (lettered, team colors, faint capture-area rings), you (arrow), squad dots, north arrow and legend. Closing (B, Esc or the key again) puts the minimap back in the HUD corner, unchanged.
- [ ] Spec Ops: opens on OBJECTIVES with the tracked objective highlighted; RB switches to SQUAD and back; RB glyph next to the tabs. Battle / Point Match: no tabs, no RB prompt, squad list only.
- [ ] Objective markers on the map = HUD icons: pending off-white outline diamond, tracked solid orange, done green check, failed red cross. A on a pending objective tracks it (HUD marker and pause page follow); A on a done/failed one shows a toast.
- [ ] List context (LS / D-pad): dashed focus ring on the highlighted entry; the map pans only as far as needed to keep it in view; zoom and position are kept.
- [ ] Map context (push RS): list highlight dims, cursor brackets appear; stick drift does not move it; near a flag/objective/vehicle the cursor snaps (bigger brackets + chip "Flag C  neutral · 290 m") and lets go once pushed clearly away; near the viewport edge the map pans; LT/RT zoom around the cursor; R3 centres on you. Moving LS / D-pad returns to the list with the old highlight.
- [ ] A on the map (with a squad): "Squad: Move" toast, dashed line from you to the destination + ring; squad heads there (check the HUD squad panel). No squad: nothing happens, empty "No squad yet" panel on SQUAD.
- [ ] Hold LB (with a squad): small wheel next to the target, kept inside the map. Enemy/neutral flag: Capture, Move here. Own flag: Defend, Move here. Vehicle: Board, Move here. Objective / ground: Move here. Flick RS + release LB orders; centre + release or B cancels; list highlight and cursor don't move while it is open; no double orders; no gameplay leaking (no firing, no jumping).
- [ ] LB on a list entry orders at that entry (objective location / member position).
- [ ] Y = Follow me (order line goes away, SQUAD ORDER shows "Follow me"); X toggles Hold fire / Fire at will (details line + gameplay squad wheel agree).
- [ ] SQUAD tab rows: name, weapon, health bar (red under 30%), state (following / moving / holding / in combat / in vehicle / down); details: current order with distance, rules of engagement, squad vehicle.
- [ ] Orders given from the gameplay squad wheel or the stock map (setting off) show the same current order on the tactical map.
- [ ] Mouse + keyboard: hover moves the cursor, left click = Move here, right click opens the wheel (click to pick, right click/Esc cancels), scroll zooms; list rows clickable; Esc closes.
- [ ] Edge cases: dying, match end or a flag/vehicle vanishing while open closes or refuses cleanly ("That flag is gone"); pause menu can't open on top; 16:9, 16:10, 21:9 layouts; Settings > Controls > Tactical map (TacticalMap off = stock map back; cursor speed, deadzone, snapping, snap distance take effect).

## v0.58.1 View opens the tactical map

- [ ] On foot and in vehicles: press View, the tactical map opens; View again closes it; B also closes it; it doesn't reopen on the same press. LB wheel > Squad map still opens it.
- [ ] Spec Ops: tap View opens the tactical map, holding View still shows the objectives panel and does not open the map.
- [ ] Keyboard: M closes the open tactical map. Settings > Controls > Tactical map off: View is the stock map button again (Map Button hold/toggle).
- [ ] Deploy screen: View still opens loadout presets (not the map).

## v0.58.2 Game map on the wheel, clearer objective diamonds

- [ ] Hold LB: squad wheel has "Map" (opens the game's own big map) and "Tactical map". With the big map open the item reads "Close map"; View also closes it (and does not open the tactical map on that press). Opening the tactical map closes the big map.
- [ ] Settings > Controls > Tactical map off: no "Map" item, "Squad map" as before, View = map button.
- [ ] Spec Ops: untracked pending objectives = larger off-white outline diamond on a dark backing, easy to see against bright rock and sky.

## v0.58.3 Open-center wheels, tactical map layout

- [ ] Hold LB on foot: thin ring, empty center (reticle and ground visible through it), title + description above the ring, highlighted command outlined orange (no fill), no subtitles under commands; prompt bar shows RS Pick / LB Release / center = cancel.
- [ ] Squad wheel target: ground ring + "Go here · 85 m" (or "Capture B · 140 m") at the aim point inside the open center; walking with LS while picking doesn't move it; the squad goes to that exact point; "Squad: Go here" toast and the ring fades. Aim at the sky: dashed red ring + cross + "No valid ground", Go here dimmed. Pointing at Recruit when not possible shows "aim at a soldier" above the ring.
- [ ] Map / Tactical map items show "Full map, keep playing" / "Objectives and squad orders (View)" when pointed at.
- [ ] Hold Y: weapon wheel thicker ring (65%) with ammo under each name, equipped weapon checked. Hold D-pad up in a vehicle: seat wheel smaller (220), occupant info in the description.
- [ ] Tactical map: square frame around the map with an even thin border, centered right of the list, no wide empty sides (16:9, 16:10, 21:9). Legend above the frame, left-aligned, only this tab's entries; hidden while the order wheel is open. North arrow inside the map's top-left corner. No MISSION PROGRESS top right; the list caption count updates when an objective completes.
- [ ] Details panel directly under the list (list scrolls when long): name, state (Tracked orange / Complete green) · distance, "Progress 1 of 3" only when the objective text has a count. Squad tab: order · distance, rules of engagement, squad vehicle; hidden with no squad.
- [ ] OBJECTIVES tab: capture areas faint, flag knobs small and dimmed, a knob under an objective diamond hidden. SQUAD tab / Battle: flags at full strength.
- [ ] Map order wheel: small open ring (snapped target visible through the hole), title above.
- [ ] Footer: list context = Select, Track, Order here, Map cursor, Follow me, Hold fire, RB tab, B Close; map context = Cursor, Move here, Orders, Zoom, Center on you, B Close; wheel = Pick, Release to order, Cancel. No overlap at 16:10 or Menu Scale 115 (trailing prompts drop instead). Other Kit screens' footers unchanged.

## v0.58.4 Secondary objective markers on View

- [ ] Spec Ops: untracked objective diamonds appear only while View is held (or Tab on keyboard), never with a name or distance; the tracked orange marker and its chevron stay as before.

## v0.58.5 Plain full map

- [ ] Spec Ops: LB wheel > Map shows only the map, no OBJECTIVES list and no lines/distance markers from the game's objective UI. With the tactical map setting off, the game's list returns over the map as before.


## v0.59.0 Loading curtain and death card

Loading (Interface > ReloadedLoading on):
- [ ] Start a match from Instant Action: the Reloaded loading screen appears at once and stays up with no game loading screen, black frames, stock scoreboard / OBJECTIVES flash or pre-deploy world showing, until the deploy screen is ready; then it fades.
- [ ] Map name, mode · Day/Night, both teams (army file name when one was loaded), map list line only when a map list runs. Map picture behind (Workshop map without a picture: plain background).
- [ ] Status and percent are the game's own; after the map loads the status reads "Starting match" at 100%.
- [ ] Controller tip with the right glyphs for Xbox / PlayStation; no tip card on keyboard.
- [ ] Spec Ops: same, the curtain only fades at the deploy screen (no "New objective" world view first).
- [ ] Restart from the pause menu: the curtain covers the menu pass-through as well.
- [ ] Next map of a running map list: same as starting a match.
- [ ] Setting off: the game's own loading screen as before.
- [ ] BepInEx log has "[Loading] curtain up" and "[Loading] curtain fades: deploy after N s".

Death (Hud > DeathCard on):
- [ ] Killed by an enemy: card top-left with killer name, team color bar, kill cam picture, weapon · distance · vehicle; no "KILLED BY" text, paint splat or "Info about stuff" from the game.
- [ ] Fall / own grenade: "YOU DIED", "No killer reported", neutral bar, no picture, no "OOPSIE...".
- [ ] Countdown panel: "Redeploy at B" + "When you are ready" until RT, then "in N s" counting down; no spawn chosen = "No spawn chosen / Open the deploy screen". Panel doesn't change width as seconds tick.
- [ ] RT redeploys and hold D-pad up opens the deploy screen exactly as before (prompts match).
- [ ] Card hides on deploy screen, pause, game over and when alive again. Spec Ops: card sits mid-left under the objectives panel.
- [ ] KillCamPicture off: card without the picture. DeathCard off: game's kill camera and countdown as before.

## v0.59.1 Curtain waits for the real deploy screen; Spec Ops insertion point

- [ ] Spec Ops start: no glimpse of the map/world between the loading screen and the deploy screen. Log: "curtain fades: deploy" about 1 s later than in v0.59.0.
- [ ] Battle start: same, curtain fades straight onto the deploy screen.
- [ ] Spec Ops deploy screen: SELECTED LOCATION reads "Insertion point" / "Your squad inserts at the arrow on the map" instead of "No deployment point". Battle with no point chosen still says "No deployment point".

## v0.60.0 After Action Report (single matches)

- [ ] Battle (Conquest/Point Match), win: victory camera plays, then about 6 s after the result the AFTER ACTION REPORT opens: green VICTORY, line, score card (team names in team colors, scores, "tickets left"/"points", flag dots), tiles (kills, deaths, best streak, vehicles, time). Log: "[AAR] match ended, winner N: report", "[AAR] report opened after 6.0 s".
- [ ] Any of A, B, Start, Enter, Space, Esc or click after the first second opens it sooner.
- [ ] The game does NOT return to the menu by itself while the report waits.
- [ ] Loss: red DEFEAT; actions Retry, End game (Retry focused).
- [ ] Play again / Retry restarts the same map with the same mode, armies and mutators (no menu). End game returns to the main menu. Only one action fires even when pressed twice quickly.
- [ ] B does nothing on the report. Mouse click on an action works.
- [ ] Spec Ops success: MISSION COMPLETE with the objective list (check / cross / pending, progress), "Retry mission" detail "Same map and settings. The mission may differ". Spec Ops death -> MISSION FAILED after the defeat sequence.
- [ ] Map list running: old countdown bar unchanged, no report. Campaign: unchanged. Setting Interface > AfterActionReport off: vanilla flow.
- [ ] No stray pause menu or other Reloaded screen on top of the report; restart from the report shows the Reloaded loading curtain.

## v0.60.1 No game VICTORY / DEFEAT overlay over the report

- [ ] Battle and Spec Ops, win and loss: the victory camera plays without the big white VICTORY/DEFEAT text and line, the screen never fades to black, and the report is fully bright.
- [ ] Map list running or Interface > AfterActionReport off: the game's VICTORY/DEFEAT text and fade still appear as before.

## v0.60.2 Pad and mouse work on the report

- [ ] When the report opens, the first action has the focus ring; D-pad/LS moves between Retry and End game, A activates.
- [ ] Mouse cursor is visible; hover and click on an action work.
- [ ] After Retry, the new match has the cursor locked again (mouse look works).

## v0.60.3 Longer victory camera, report fades in

- [ ] Without pressing anything, the victory camera plays about 10 s, then the report fades in over about 0.8 s (no cut). Log: "report opened after 10.0 s".
- [ ] Pressing a button after the first second still opens it sooner, with the same fade.

## v0.61.0 Reloaded startup screen

- [ ] Launch with Workshop content: splash, then a cross-fade into the dark screen with the RAVENFIELD RELOADED wordmark top-left (same place as Home) and the version line bottom-right. No Ravenfield logo, particles or blue bars at any point.
- [ ] Band: LOADING CUSTOM CONTENT, status "Reading/Loading <mod>  ·  N of 4 loading at once", percent, thin orange bar, "X of Y files  ·  a of b GB". Percent climbs to 100; log "[Startup] loading N content files, S".
- [ ] Then PREPARING INTERFACE with a moving segment (no percent), then Home appears without the wordmark jumping. Log "[Startup] into Home after ...".
- [ ] No content mods: straight to Home, no bar stage.
- [ ] A mod with a load error (or the memory/version warnings): LOADED WITH N PROBLEMS panel, Danger rows for skipped items, Warning rows for advice; A / Enter / click Continue goes to Home; Y Version guide only with the version warning. The game's own error dialog never shows.
- [ ] Interface > ReloadedStartup off: the game's loading dialog as before.
- [ ] 16:9, 16:10, 21:9: band and wordmark stay inside the page inset.
- [ ] Startup time about the same as v0.60.3 ("Mod Content loaded in" line in the Unity log).

## v0.61.1 Input isolation, Back on deploy, pause labels

- [ ] Pause over deploy (Start): D-pad / stick only moves within the pause buttons; no ring on deploy points, loadout cards or empty spots; mouse hover and clicks on the deploy screen do nothing; LT/RT and Q/E/wheel don't zoom the map; X / Y / View do nothing.
- [ ] Close pause (B, Start, Resume): the deploy screen gets back the element that had focus before.
- [ ] Settings from pause, then back: pause focus returns to Settings. Confirmation from pause: only its two buttons are reachable, Cancel focused; B cancels and focus returns to the pause button.
- [ ] Labels: from deploy RESUME DEPLOYMENT, in play RESUME GAME; RESTART MATCH / RESTART MISSION; END MATCH / END MISSION / END MAP LIST; QUIT GAME.
- [ ] Confirmations: "End match?" with what is lost and kept, map list version names the position; End / Quit in red, Cancel first.
- [ ] B on deploy: before the first deploy or while dead -> pause menu; alive -> back to the game; weapon picker / presets open -> back to deploy. Escape on keyboard the same.
- [ ] No single press acts twice (closing a dialog with A never also clicks the pause button under it).

## v0.61.2 Primary button focus ring

- [ ] Focus the DEPLOY button, a dialog's primary button (preset Save, AAR Retry, settings Apply), and a picker primary: orange fill and dark text unchanged, plus a charcoal gap and an off-white outer ring, corners concentric. Readable at 1080p and on a bright map background.
- [ ] Secondary / card / row focus is still the orange ring. Editing a slider still shows the green ring.
- [ ] Mouse hover on a primary button shows no ring (mouse mode).
- [ ] Component gallery: "PRIMARY BUTTON FOCUS (static)" shows plain and focused primary side by side; METRICS lists primaryFocusOutline 3 and primaryFocusGap 3.

## v0.61.3 Deploy fixes

- [ ] Pick a large gear item (e.g. a launcher that takes 4 + 5): the LARGE GEAR 4 + 5 card shows its name and picture; switching back to two small gear items shows both names.
- [ ] DEPLOYMENT / BATTLE PLAN tabs: flat tabs (no grey card), selected one in off-white on a raised fill with the orange underline, the other in grey; no dimming fade. LB/RB, click and A still switch, and the Battle Plan panel still works.
- [ ] Map frame hugs the square map with the same padding on all four sides, legend (team names) right-aligned above the frame; at 16:9, 16:10, 21:9; zoom (LT/RT, Q/E) stays inside the frame.
- [ ] Points you can't deploy at (enemy, neutral, otherwise blocked) are never focused, neither in the list nor on the map; moving with D-pad/LS skips them. Mouse clicks on them do nothing. A point that becomes available (captured) becomes focusable within a second.
- [ ] Weapon picker open: map frame and legend hidden as before.

## v0.61.4 Large gear name

- [ ] LARGE GEAR 4 + 5 card shows the weapon name between the caption and "Takes both gear slots", no overlap, at 16:9 / 16:10 / 21:9.

## v0.61.5 Confirmations over the pause menu

- [ ] Pause (on deploy and in play) -> Quit game / End mission / Restart: the confirmation draws above the dimmed pause menu (not dimmed itself), Cancel has the focus ring, D-pad moves to the red action, A and mouse clicks work, B cancels back to the pause button.
- [ ] Respawn confirmation on deploy (alive, not paused) still works.

## v0.62.0 Spec Ops deploy briefing

- [ ] Start a Spec Ops mission: the deploy screen shows MISSION PROGRESS (0 / N, green bar) top right instead of the team names and flag dots; the clock stays.
- [ ] Map caption AREA OF OPERATIONS; no flag markers or team legend on the map; the game's insertion arrow still shows; objectives drawn with the HUD icons (hollow diamond, orange tracked, green check, red cross), staying put and keeping their size when zooming (LT/RT, Q/E, wheel).
- [ ] Right column MISSION OBJECTIVES: one card per objective with status line (Pending / "x / y destroyed" / Completed / Failed), TRACKED tag in orange, distance from the insertion point. Y focuses the tracked objective; the footer reads A Track; A or a click tracks it (HUD, tactical map and pause OBJECTIVES page agree). A dashed-free white ring marks the focused objective on the map.
- [ ] INSERTION POINT card "Predetermined insertion" with the nearest objective distance; YOUR SQUAD card "3 squad members" with blue dots and Ready. Neither card takes focus.
- [ ] Button reads INSERT (RESPAWN with the confirm when alive). Insert works as before.
- [ ] Before any objectives exist: no rows, progress 0 / 0, nothing broken.
- [ ] LOADOUT PRESETS card at the bottom of the loadout column (all modes): A / click / View / M open presets; hidden while a weapon picker is open. The small PRESETS button next to YOUR LOADOUT is gone.
- [ ] Battle / other modes: deploy screen as in v0.61.5 (BATTLEFIELD, DEPLOYMENT POINTS, flags, team pill).
- [ ] After inserting, no objective icons left on the in-game minimap.

## v0.62.1 Startup details panel, random splash folder

- [ ] Launch with content mods: the band shows "View  Details" (M on keyboard) at the right of the facts line during LOADING CUSTOM CONTENT only.
- [ ] View / M / Tab / click shows LOADING DETAILS at the right above the band: one row per game loader (file, mod, Reading from disk / Loading assets / Waiting..., its own orange bar), counts "N done · N waiting · N problems", grey raw state line. Press again hides it; label switches Details / Hide details.
- [ ] Interface > StartupDetails on: the panel is open from the start of every launch.
- [ ] Problems panel still replaces it when there are problems; Preparing stage shows no panel or prompt.
- [ ] BepInEx/Reloaded/Images/Splash/ exists after a launch; README mentions it. Put 2-3 PNG/JPG files there: each launch shows one at random (log "[Images] splash <- ... (random from Splash/)"). Empty folder: Images/splash.png, else the built-in art, as before.

## v0.62.2 Content reload from the Mods page

- [ ] Content tab / Mods page: toggle a content mod, press Reload content: the dark Reloaded screen with RELOADING CUSTOM CONTENT, real percent and files, View/M/Tab details. The game's blue dialog never shows. Log "[Startup] content reload from the Mods page" ... "[Startup] reload done".
- [ ] When done it fades back to the same page (no Home jump); pad and keyboard work there again. Nothing underneath reacts to presses while it loads.
- [ ] A mod with a load error during the reload: LOADED WITH N PROBLEMS, A continues back to the page.
- [ ] Interface > ReloadedStartup off: the game's own dialog as before.
- [ ] A second reload in the same session works the same.

## v0.62.3 After Action Report for map lists (boards AAR 5-7)

- [ ] Map list of 3+ maps, first match ends (any result): the report opens like a single match, with MAP LIST · name · map 1 of N top right and the strip under the outcome (map 1 green or red, the rest grey, 1 bold). The old bottom countdown bar never shows.
- [ ] Right column: UP NEXT card (next map picture, name, mode line, "Next map in 15 s" with a white bar). Next map is focused. When the countdown ends the next map loads once (log "Map list: next map ...").
- [ ] D-pad / stick / arrow down to another action, or X / Delete: bar turns grey, "II Paused. The next map waits for you.", X prompt reads Resume, the Pause card reads Resume countdown. X or Resume continues from where it stopped. Mouse movement alone never pauses.
- [ ] A on Next map before the countdown ends: one transition only (no double load).
- [ ] Retry this map / Play this map again: same map again, the pause menu and the next report still say map 2 of N; after it the strip shows that entry's newest result.
- [ ] End map list: confirm (Cancel first). Cancel returns to the report, still paused. End map list shows MAP LIST ENDED with "Maps played k / N", victories, defeats, session time, rows with Not played for the rest.
- [ ] Last map of a non-repeating list: actions Finish map list and Retry this map, no countdown. Finish: MAP LIST COMPLETE, one row per entry, a retried entry says "2 attempts" and counts once in Victories / Defeats.
- [ ] Summary actions: Replay map list (map 1 loads, new strip, attempts reset), Edit map list (Instant Action opens on Map Lists with that list selected), End session (back to Instant Action, no "Map list ended" toast). B does nothing on the report or the summary.
- [ ] Map Lists > Auto advance off: the up next card has no bar and no Pause action or X prompt; nothing moves on until an action.
- [ ] Interface > AfterActionReport off: the old victory bar for lists as in v0.62.2.
- [ ] Spec Ops list entries: objectives card, then strip; mouse and keyboard work throughout.

## v0.62.4 Change map and Edit match settings on the report

- [ ] Single match, victory: actions Play again, Change map, Edit match settings, End game. Defeat: Retry, Edit match settings, Change map, End game.
- [ ] Change map: CHANGE MAP grid over the report, current map marked, LB/RB categories, X random. B returns to the report (still on its actions). Picking a map loads it once with the same mode, settings, armies and mutators (log "[AAR] ChangeMap -> ...").
- [ ] After Change map, Instant Action's MATCH tab shows the new map, and it is first in RECENT.
- [ ] Edit match settings: back to Instant Action on the MATCH tab with this match's map and the settings it started with.
- [ ] Spec Ops: both actions work the same; mouse and keyboard work in the grid.
- [ ] Map list matches: unchanged (Next map, Retry, Pause, End map list).

## v0.62.5 Detailed tabs on the report (board AAR 8)

- [ ] Report header shows LB RESULTS PERSONAL SQUAD RB (SQUAD only when you led a squad at the end). LB/RB and clicking a tab switch; footer shows LB RB Tabs, and A Select only on RESULTS.
- [ ] PERSONAL: 3-column stat grid (kills, deaths, kills per death, longest streak, long-range kills "100 m or more", close-combat kills "3 m or less", vehicles destroyed with ground / air / naval, flags held at the end "x of y", friendly fire kills); numbers match the game. Playing as Raven: flags count Raven's flags. Spec Ops: no flags tile. Squad preview on the right.
- [ ] SQUAD: one row per current squad member with "K · D" from the scoreboard.
- [ ] Back on RESULTS the actions are focused again and work.
- [ ] Map list report: switching tabs pauses the countdown; X still resumes. Summary has no tabs.

## v0.62.6 Map list rules (boards Rules 1-3)

- [ ] Map Lists: View on the list defaults row opens MAP LIST SETTINGS (the list's View menu has "Map list settings" instead of the old Order / Repeat items). Rows: Order, Repeat, Countdown, After a victory, After a defeat (+ Retries when Retry), After the last map. Left/right changes, X resets, a changed row shows the dot. The right panel explains the focused row. Mouse clicks work. Start or DONE closes.
- [ ] Changes are saved in the list file (rule.* lines) and survive a restart. The defaults row line lists non-default rules.
- [ ] Default rules: lists play exactly as in v0.62.5.
- [ ] After a defeat = Retry this map (3 attempts): lose map 2, the report shows RETRYING · ATTEMPT 2 OF 3, Retry this map first and focused, "Retrying in N s"; when it ends the same map loads. After the third loss: Next map first, "... 3 of 3 attempts used". The summary row says "3 attempts".
- [ ] After a victory = Wait for me: no countdown and no Pause action; "Waiting for you · list rule: wait after a victory".
- [ ] Countdown 30 s on a list with global auto-advance off: the report counts 30 s. Countdown Off: always waits.
- [ ] After the last map = Back to Instant Action: Finish map list goes to Instant Action (no summary).
- [ ] Old list files without rules still load.

## v0.62.7 Match loading on the shared band (board Startup 6)

- [ ] Start a match: map picture with the scrim, map name, mode line and team chips above the band; the band shows LOADING MAP, the game's own status, a large percent and the thin Accent bar, version line bottom right (same place as the startup screen).
- [ ] After the level loads, PREPARING BATTLEFIELD / Starting match until the deploy screen; the curtain fades as in v0.62.6 (no world or stock scoreboard flash).
- [ ] Retry / Restart: RESTARTING briefly, then LOADING MAP.
- [ ] Map list match: caption "MAP LIST: NAME · MAP 2 OF 5" above the map name.
- [ ] Controller tip (pad only) sits under the bar with its glyph; no tip on keyboard.
- [ ] Startup and Mods-page content reload look exactly as in v0.62.6 (band, details panel, problems).

## v0.63.0 Edit mode on value rows (Nick, 8 Dec)

- [ ] Settings, MATCH, map list editor, list defaults, MAP LIST SETTINGS, Armies, team editor name rows: on a `‹ value ›` row the footer says A Change; left/right moves the highlight (or does nothing), never changes the value.
- [ ] A starts editing: green outline, footer only D-pad Adjust / A Done; left/right change the value with hold-repeat; A, B or up/down stop editing and keep the value; B does not leave the screen.
- [ ] Rows that open a picker (`value ›`) still open with A; LOCKED rows still explain why on A.
- [ ] Keyboard: arrow keys still change values directly; mouse click / right-click still step values.
- [ ] The game's own Options sliders work as before.

## v0.63.1 Map discovery (boards Discover 1-4)

- [ ] Content > Map library and every map browser (MATCH map, map list Add maps, AAR Change map): toolbar with X Search and Y Sort & filter above the grid; both clickable.
- [ ] X: on-screen keyboard; the grid filters as you type (name, mod title, biome and terrain words); Done keeps it, the toolbar shows it; focus returns to the first map.
- [ ] Y: SORT & FILTER panel on the right, grid dimmed but live behind it; rows need A to edit; X resets a row; View clears search + filters; B / Y close.
- [ ] Count line "N of M maps" names the active search / filters; maps with unknown metadata appear only under Any.
- [ ] Cards: metadata line (biome · terrain · bots, unknown left out) + GND / AIR / SEA tags.
- [ ] Missing pictures: mod icon with a "Mod icon" caption, else initials + "No preview"; same in the details pane.
- [ ] Nothing matches: empty panel says what hides the maps with Y / View / X prompts; View clears.
- [ ] Sort and filters survive a restart; the search starts empty each time a map screen opens.
- [ ] Library: A Play now, View menu still has Set up / Add to list; map browser: View = Random. Mouse + keyboard (Delete = search, F = filters) work.

## v0.63.2 Search for presets, mutators and skins (boards Find 1-3)

- [ ] ARMIES: A on the preset card (or Content > Saved configs) opens GAME CONFIGURATION PRESETS: Vanilla on top, one row per preset with saved date / "your file" / "From mod", the one in use marked.
- [ ] Presets: X search, Y sort (Newest first / Name A–Z), A applies and returns to ARMIES with the teams updated; View: Apply, Rename (your files), Delete (asks first, Cancel first); Save button opens the game's save page and comes back to ARMIES.
- [ ] Mutators: X search (name, description, mod), Y Sort & filter (Sort, Source, State, Settings; rows need A); count line "MUTATORS · 3 of 37 · ... · 1 on"; View opens a mutator's settings (X no longer does); filters remembered after restart, search empty on each visit.
- [ ] Team editor IDENTITY: X searches skins, LT / RT (Q / E) switch ALL / OFFICIAL / MODS; cards show the mod; "Rendering preview" until the picture appears; Y still switches team.

## v0.63.3 Edit mode everywhere (Nick's video, 8 Dec)

- [ ] MATCH: left/right on Game length, Player team, Time of day, Configure flags, Teammates etc. never change the value; A starts editing (green outline), then left/right change it; A/B/up/down stop.
- [ ] Same on Settings, map list editor/defaults, MAP LIST SETTINGS, mutator settings, team editor rows, Sort & filter panels.
- [ ] LOCKED rows: left/right do nothing with the pad; A explains why.

## v0.64.0 Vehicles tab on the browser layout (board Army 1)

- [ ] Team editor > VEHICLES: slot list shows "N on" per slot; a slot with nothing on shows "0 on · none spawn".
- [ ] Toolbar "X Search vehicles" above the cards; count line "TANK · 3 on · 5 vehicles".
- [ ] X (pad), Delete (keyboard) or a click opens the on-screen keyboard; typing filters live by name and mod; count line says "2 of 5 vehicles · Search: ...".
- [ ] Search stays while moving between slots; it is empty again the next time the team editor opens.
- [ ] Nothing matches: panel "No vehicles in Tank match ..." with the hint; focus goes back to the slot list.
- [ ] A turns a vehicle on/off; R3 (pad) or right-click (mouse) cycles Common / Uncommon / Rare; the pill, count line and slot count update.
- [ ] Details pane: Slot, Source, Spawns lines.
- [ ] View: with a search the first two items say "Turn on / off the N shown" and only touch those.
- [ ] Footer: A On/off, X Search, R3 How common on a card; A Select, X Search on a slot row.

## v0.64.1 Any vehicle in any slot (board Army 2)

- [ ] VEHICLES opens on MADE FOR THIS SLOT every time the team editor opens; LT/RT (pad), Q/E (keyboard) or a click on the chips switch to ALL VEHICLES and back; the view is kept while moving between slots.
- [ ] ALL VEHICLES in a vehicle slot lists every vehicle (own type first, then the others by slot); a turret slot reads ALL TURRETS and lists only turrets. Never a turret in a vehicle slot or the other way round.
- [ ] Vehicles from another type show a "MADE FOR: ..." pill on the card; turning one on works and the slot count updates.
- [ ] Details: Made for row, Also in row (other slots it is on in, with how common), and the plain-words note for another type.
- [ ] In a match: a vehicle put in another type's slot spawns at that slot's spawn points (e.g. a helicopter at a tank spawn).
- [ ] Count line ends "· All vehicles"; View bulk items say "the N shown".

## v0.64.2 Team files (board Army 3)

- [ ] Team editor > IDENTITY: "Team file" row shows the file the team came from ("None" if none, "· changed" after edits). A opens TEAM FILES; View saves. MORE has "Save as a team file" (mouse).
- [ ] TEAM FILES: Default Eagle/Raven pinned on top, then files newest first (Y: Name A–Z); rows say "Saved <date> · your file" or "From mod: ...". X searches names and mods. The file the team was loaded from is marked selected.
- [ ] Side panel shows the file's team name, skin, weapon / vehicle / turret counts.
- [ ] A: menu Whole team / Skin only / Weapons only / Vehicles only; each replaces only that part; whole team also takes name and color and the row now says the file name.
- [ ] A file with weapons/vehicles from a mod that isn't installed: loads the rest, then a box lists what wasn't found.
- [ ] Save: on-screen keyboard suggests the loaded file name or the team name; an existing name asks "Replace ...?" with Cancel first. The game's own team screen dropdown lists the new file.
- [ ] View on your own file: Rename (keeps .workshopid), Delete (asks, Cancel first). Mod files only offer Load.
- [ ] Mouse: click a row = load menu, right-click = more; keyboard Delete = search.

## v0.64.3 Team preview and summary (board Army 4)

- [ ] IDENTITY: the game's team preview (both teams) shows above the skin search, with a caption naming this team's skin and color; changing skin or color updates it within half a second.
- [ ] SUMMARY under the rows: skin, weapons on (and how many from mods), vehicles on in N of 14 slots; updates after changes and after loading a team file.
- [ ] ARMIES team cards start with the team file name ("Desert Eagles · changed ...") when the team came from a file; no file = as before.
- [ ] 16:9, 16:10, 21:9: preview fills its box without stretching (cropped, not squashed).

## v0.65.0 MODS section (board Mods 1)

- [ ] CONTENT > MODS (and Home's Mods card) open the Reloaded MODS section, never the game's mod page; MAP LIBRARY switches back. The open section has the neutral marker.
- [ ] One row per mod the game lists: icon (or empty tile), name, "Workshop / Local mod · what it adds", ON (green outline + check) / OFF (dimmed) / PROBLEM (Warning) / DOWNLOADING.
- [ ] A (or click) turns a mod on/off; the setting survives a restart (the game's own preference). A toast says when content must reload (View > Reload content now).
- [ ] X search (name, description); Y Sort & filter (Sort by Name / Newest / On first, Source, Adds) with X reset row, View clear all; remembered between launches. LT/RT (Q/E) ALL / ON / OFF / PROBLEMS.
- [ ] Count line "24 mods · 21 on · 2 off · 1 problem" and what narrows it; nothing matches = panel with what to do, View clears all.
- [ ] Details: icon, Source, Status, Contains (only what the game knows), Added, description. Problem mods explain what to try.
- [ ] View: Turn on/off, Open Workshop page (Workshop mods), Reload content now (RELOADING screen), Clear search and filters. Right-click = View.

## v0.65.1 Deploy after a map change (Nick 8 Dec: map list battle -> Spec Ops briefing was empty)

- [ ] Map list with a Battle map then a Spec Ops map: the Spec Ops deploy shows objectives, insertion line, squad and MISSION PROGRESS.
- [ ] Spec Ops -> Battle -> Spec Ops in one list, and Restart: deploy points list and briefing both correct each time.

## v0.65.2 Current objective (Nick 8 Dec: solid orange on dark, untrack, CURRENT / UNTRACKED, distances while holding View)

- [ ] Spec Ops: the current objective's world marker is a solid orange diamond on a dark diamond backing, with its distance below.
- [ ] Hold View: untracked objectives on screen show the hollow white diamond on dark with their distance below.
- [ ] Pause > OBJECTIVES: labels read CURRENT and Untracked; A on an untracked row says "Make current" and switches (only one current); A on the current row says "Untrack" and leaves none current.
- [ ] After untracking, completing objectives or new ones appearing doesn't pick a current one for you; picking one again brings back auto-next on completion.
- [ ] Tactical map Objectives tab and deploy briefing: same toggle on A / click, legend says Untracked / Current.
- [ ] Mouse: clicking rows does the same as A.

## v0.65.3 Mods: changes waiting for a content reload (board Mods 2)

- [ ] Content > Mods: turning a mod with weapons/vehicles/skins/mutators on or off shows the bar "1 change needs a content reload" (Warning stripe) and "• changed" on its row; details Status says it loads / stays loaded until content reloads.
- [ ] Turning the same mod back removes the change; with none left the bar disappears.
- [ ] Maps-only mods never show the bar.
- [ ] Menu (or the RELOAD CONTENT button, mouse too) runs the RELOADING screen; afterwards the bar is gone and the counts are fresh.
- [ ] With changes waiting, leaving MODS (B, LB/RB, tab click, MAP LIBRARY section) asks once: Reload now / Later. Later keeps the bar; returning and leaving again doesn't ask again until a new change.
- [ ] Play now from the library with changes waiting: no ask during the match start.

## v0.66.0 Settings > ABOUT, problem report, SDL missing bar (boards Safe 1, Safe 5)

- [ ] Settings has ABOUT as the last category: version, game build, system + BepInEx, controller support (SDL version), controller connected, mods on with files and load time.
- [ ] Info rows don't change with left/right and show no edit outline; the right panel explains each row.
- [ ] Log file: A ("Open folder") opens BepInEx in the file manager (or the toast shows the path).
- [ ] Copy a problem report: A copies plain text (paste it somewhere) and writes BepInEx/Reloaded/problem-report.txt with mods and recent warnings.
- [ ] Same page from the pause menu (View > Settings > ABOUT) during a match.
- [ ] With SDL2 removed/renamed: Home shows "Controller support is off" with DETAILS (opens ABOUT) and DISMISS (hides it until restart); keyboard and mouse work. Put SDL2 back afterwards.

## v0.67.0 Seat capabilities (horns are not weapons) + control mode names

- [ ] Unarmed car / ATV / truck (e.g. Skirmisher GP) driver: no gun reticle, no weapon panel, no "1 / ∞"; vehicle health still shows. RT still honks.
- [ ] Same car: in-vehicle hints show RT "Horn", no Next weapon, no Countermeasures; right stick orbits the chase camera (Standard mode).
- [ ] Car passenger: health only. Passenger seat that allows your own gun: your weapon panel and on-foot crosshair.
- [ ] Armed jeep: driver seat (horn) shows no weapon; gunner seat shows reticle, ammo and the gun's own name.
- [ ] Tank driver and gunner, boat gunner, emplacement: reticle + ammo; weapon strip only with 2+ real weapons (horn never in it).
- [ ] Armed helicopter pilot: reticle + ammo, flares chip. Unarmed helicopter pilot: no reticle, no ammo.
- [ ] Switching seats (D-pad) updates reticle, weapon panel and hints immediately, both ways.
- [ ] Hover-over prompt on a car's driver seat says "Drive", gunner seats say "Gunner seat".
- [ ] Settings > Controls: control modes read Legacy / Standard / War Thunder for ground, planes and helicopters; descriptions match. Existing config values keep working (no reset).
- [ ] Fresh config (delete the .cfg): planes and helicopters default to Standard, ground vehicles to War Thunder.

## v0.67.1 Minimal vehicle HUD (boards Veh 1-3)

- [ ] Bottom left in every vehicle: name, seat dots on the right (you white, taken grey, free ring), seat role (DRIVER / PILOT / GUNNER / PASSENGER), health % and bar. No "TANK ·" caption, no speed line.
- [ ] No permanent chip row: no Seats chip; flares/smoke chip only when the vehicle has them and you drive.
- [ ] Plane: lowering or raising gear shows GEAR DOWN / GEAR UP for about 2 s; GEAR DOWN stays while below ~40 m; AIRBRAKE shows while held. Never in ground vehicles or helicopters.
- [ ] Helicopter pilot: toggling auto-hover shows AUTO-HOVER ON / OFF for about 2 s.
- [ ] Getting in a vehicle doesn't flash gear / auto-hover chips.
- [ ] Missile tracking: red MISSILE LOCK top center; being locked: amber LOCKING ON. Both in Minimal and Detailed, any seat.
- [ ] Settings > HUD & RETICLES > HUD layout > Vehicle HUD: Minimal hides the bottom-center strip; Detailed shows speed / altitude / climb (helicopter), speed / altitude / heading (plane), speed only (car, tank, boat), nothing on emplacements.
- [ ] Squad panel still sits above the vehicle panel; tactical map open hides the weapon panel and chips as before.

## v0.67.2 Squad HUD (board Squad 1)

- [ ] On foot and in vehicles: squad panel shows SQUAD · FOLLOWING / MOVING / HOLDING with the LB prompt; order changes update the word.
- [ ] Each member: team-color dot (blue for Eagle, red for Raven, custom team colors respected), grey cross, health number. No weapon or vehicle icons.
- [ ] A member under 30 health: red number, dot stays team color.
- [ ] A dead member (if the game keeps them in the squad): dimmed with a dash.
- [ ] 1-5 members: one row. 6-8: two rows and the panel grows upward without covering the vehicle / health panel. 9+: "+N".
- [ ] HUD element Squad opacity / scale settings still apply.

## v0.67.3 Pause sidebar (board Ref 1)

- [ ] Sidebar flush to top, left and bottom, square outer corners; buttons rounded; PAUSED with mode and map under it; no THIS MATCH block; no icons.
- [ ] Groups with gaps: RESUME / CONTROLS / SETTINGS (+ OBJECTIVES in Spec Ops), then RESTART / END MATCH, then QUIT. Map-list labels (e.g. NEXT MAP) still apply.
- [ ] Footer: A Select, B Resume, View Settings (keyboard: Enter / Esc), version below.
- [ ] CONTROLS opens the Controls reference (v0.67.12); B returns to pause with focus restored.
- [ ] Restart / End match / Quit still ask with the game's confirm dialogs.
- [ ] Opened from the deploy screen, in Battle, in Spec Ops, in a map list: same layout, right buttons.
- [ ] Mouse: hover and click every button; D-pad / stick moves through the groups in order.

## v0.67.5 Spec Ops radio comms (boards Radio 1, Radio 2)

- [ ] Spec Ops: radio lines appear in our panel directly under the objective panel (left edge, same width), speaker name in grey caps, text typing out, portrait animating; the game's own box never shows.
- [ ] Blips, voice timing, auto-hide and back-to-back lines behave exactly as before (lines replace in place).
- [ ] Long lines wrap; the panel is sized for the whole line before it finishes typing.
- [ ] Objective panel expanded (hold View / Tab) or minimal: the radio panel moves with it and stays under it.
- [ ] Intro (before you spawn), black fades and the ending: the panel is bottom center, wider.
- [ ] A line with no portrait: no empty box; text uses the full width.
- [ ] Settings > HUD & RETICLES > Spec Ops objectives > Radio Comms Off: the game's own dialog box is back, unchanged.
- [ ] Restart a mission and play a second mission: lines still show, no leftover panel from the previous level.
- [ ] A Workshop / Ravenscript mission that prints dialog gets the same panel.

## v0.67.7 Radio card, portraits, script, callsign (boards Radio 3, Radio 4, Briefing 4)

- [ ] Gameplay: the radio is a vertical card under the objective panel (portrait 112 px on top, name, then the line), 300 px wide at 1080p; height follows the line.
- [ ] Intro / ending: bottom center, horizontal, 96 px portrait.
- [ ] Speakers show Nick's portraits: BADGER-6 (HQ), MISFIT-3 (was EYES), squad mates CALLSIGN-2.. (blue / red helmet by side), DUSTOFF (exfil pilot), ROMEO-6 (HQ on the red side). Grain still plays over them.
- [ ] Custom-skin squad portraits ("p runtime") and non-Spec Ops dialog keep the game's own animated portrait and words.
- [ ] Every Spec Ops line reads the new script (BepInEx log "[Radio] script:" for each swap); no line shows "EYES", "HQ" or "TALON" when a callsign is set.
- [ ] Deploy (Spec Ops): the CALLSIGN card is reachable with Y then down past the objectives; A or a click opens the on-screen keyboard; footer shows "A Edit callsign" while it has focus; keyboard typing works too.
- [ ] Callsign VIPER: you are VIPER-1, squad VIPER-2..4 in the kill feed, scoreboard, squad HUD and radio; HQ says "Viper, Badger-6...".
- [ ] Empty callsign: names are the game's own (TALON-n or team name), radio uses the team name.
- [ ] Callsign survives a restart and a game restart (config Game.SpecOpsCallsign).
- [ ] Settings > Spec Ops objectives > Radio Script Off: the game's names, faces and lines come back; Radio Comms Off: vanilla box (script still applies unless Radio Script is off too).

## v0.67.8 Radio device (Nick's mock, 9 Dec)

- [ ] The radio is a field-radio card (320 px at 1080p): FIELD COMMS + green LIVE dot and signal bars; portrait on a framed screen with corner brackets and grain; name (large) with role on the right (COMMAND / RECONNAISSANCE / AIR SUPPORT / FIRETEAM); line in an inset text window (at least 3 lines tall, sized for the whole line before it types); footer waveform (moves while typing), ENCRYPTED CHANNEL, lock.
- [ ] Same device bottom center in intros, endings and black screens; under the objective panel in play.
- [ ] A speaker without our portrait shows the game's animated one on the screen.
- [ ] The card slides in (from the left in play, from below at bottom center) and fades out, never pops; back-to-back lines stay up (v0.67.9.2).
- [ ] Restart mission (pause or map Retry): the next mission's lines show cleanly, no doubled name/text, portrait not covered by static (v0.67.8.1).
- [ ] Die: the card moves bottom center and stays readable above the closing eyelids / fade (v0.67.8.1).

## v0.67.9 One weapon box (Nick 9 Dec)

- [ ] On foot: only the weapon panel bottom right; no grenade chip and no squad leader kit (binoculars) chip above it.
- [ ] Grenades show inside the weapon panel, right end of the ammo row: RB glyph (G on keyboard) + "FRAG ×2"; dims at 0; hidden when the grenade slot is off.
- [ ] Long grenade names are shortened and never overlap a 3-digit magazine.
- [ ] Binoculars still work on D-pad down / B.

## v0.67.10 Helicopter aim camera (Standard controls)

- [ ] Helicopter, Standard controls, third person, hold LT: camera moves in closer (0.6x distance, like aiming down sights) and up, the helicopter sits in the lower part of the screen and looks bigger, zoom 0.8x FOV; the reticle (true muzzle aim) is clear above the helicopter.
- [ ] Release LT: smooth return (~0.45 s, same going in) to the normal chase view; no snap.
- [ ] Gunner seats with a third-person camera: same; first person and RB free-look orbit unchanged.
- [ ] Small (Wasp-size) and large / Workshop helicopters both frame well (raise scales with distance and FOV).
- [ ] Terrain: camera never clips into hills while aiming near the ground.
- [ ] Planes, ground vehicles and War Thunder helicopter controls unchanged (planes keep the 0.45 zoom).
- [ ] Advanced settings: Heli Aim Height / Distance / Zoom change it live.

## v0.67.11 Camera settings per vehicle class (Nick 9 Dec)

- [ ] Settings > VEHICLES has four groups: Helicopter / Plane / Ground vehicle / Boat camera, each with First-person FOV, Third-person FOV, Aim FOV (0 = Game default), Third-person distance (x), Third-person height (m), Aim distance (x), Aim height (m).
- [ ] The old Custom FOV / Zoom FOV / chase distance / Land camera height rows are gone; their values carried over once (BepInEx log "[Camera] carried over").
- [ ] Each FOV applies live in its view: first person (own camera and gun cameras), third person, and while holding LT (both views).
- [ ] Distance and height apply in Standard, War Thunder and Legacy third person; aim distance / height blend in with LT in Standard and War Thunder (Legacy has no third-person aim).
- [ ] Helicopter defaults keep Nick's aim view (in to 0.6x, up 1.25 m); other classes look exactly as before with defaults.
- [ ] Boats use the Boat group, emplacements and turrets the Ground group.

## v0.67.12 Pause Controls reference (board Ref 2)

- [ ] Pause > CONTROLS opens a panel right of the sidebar (sidebar unchanged, CONTROLS keeps its Accent ring); 16:9, 16:10 and 21:9 fit.
- [ ] Opens on the current tab: on foot INFANTRY, car / tank / boat / turret GROUND, helicopter HELICOPTER, plane AIRCRAFT; dead or deploying INFANTRY.
- [ ] LB / RB switch tabs and wrap; clicking a tab switches; hover tints unselected tabs; "Your current context" only on the opened tab.
- [ ] Controller: pad art (Xbox or PlayStation by device) with a card per button and leader lines; labels match Settings > BUTTON LAYOUT and change with Standard / War Thunder modes.
- [ ] SQUAD tab: LB, RS, View cards plus the SQUAD WHEEL card (Move / attack ..., Follow me, Recruit, Hold fire, Get in / out, maps).
- [ ] Keyboard and mouse (touch the mouse): each tab lists the game's actions with the keys bound in the game's options; rebinding a key in the game's options shows the new key; unbound shows "Not bound". Switching back to the pad redraws the diagram.
- [ ] B / Esc closes; focus back on CONTROLS; Esc doesn't also resume the match. Pause buttons can't be clicked while the panel is open.

## Gameplay UI refinement (v0.67.x), planned checks for later releases

- [ ] Pause: opened on foot, in each vehicle type, in Spec Ops (Objectives item), in Battle, in the map list flow; Resume / Controls / Settings / Restart / End match / Quit and their confirm dialogs; Back returns focus correctly; mouse works.
- [ ] Vehicle HUD Minimal / Detailed in every vehicle type and seat; no aircraft telemetry on ground vehicles; missile warning always; gear / airbrake / auto-hover appear only on change.
- [ ] Helicopter aim camera (Standard): aim raises and tilts the camera, release blends back; free look, first person and War Thunder mode unchanged; small and large (Workshop) helicopters frame correctly; reticle marks the real impact point.
- [ ] Radio comms: lines during gameplay under the objective panel, intro and ending lines bottom center, no vanilla box at the same time, long and back-to-back lines, missing portrait shows the generic icon, audio and timing unchanged.
- [ ] Squad HUD: team-color dots, monochrome cross and health number, red number when critical, dimmed dead members, FOLLOWING / MOVING / HOLDING, LB prompt, 8 members + "+N".

## Milestone 01 Frontend Consolidation

### v0.68.0 Play / Mods / Settings shell (mocks 01, 09)

- [ ] Startup (after the splash and loading) lands on PLAY. Tabs are PLAY / MODS / SETTINGS only; LB/RB (Q/E) cycle and wrap; clicking a tab works.
- [ ] PLAY: Instant Action card about two thirds wide with your custom art when set, Service Record the rest (0.85.20.79); Instant Action opens the Match tab.
- [ ] Menu = Quick Play (relaunches the last match); with no last match there is no Quick Play prompt or button and Menu opens Match. QUICK PLAY and QUIT buttons work with the mouse.
- [ ] B (Esc) on PLAY asks to quit (Cancel keeps you there); B on MODS or SETTINGS goes to PLAY.
- [ ] Version shows under the wordmark on every tab; Settings opened from the pause menu still shows its own subtitle.
- [ ] SDL missing (rename libSDL2 to test): the warning bar shows on PLAY; DETAILS opens Settings > ABOUT; DISMISS hides it for the session.
- [ ] MODS: the mod list opens directly (search X, sort and filter Y, LT/RT ALL / ON / OFF / PROBLEMS, A toggles, details pane); WORKSHOP opens Steam; MAP EDITOR starts the editor.
- [ ] MODS: toggling a mod shows the reload bar; Menu reloads; leaving MODS with changes asks Reload now / Later.
- [ ] Armies & Mutators presets (old Content > Saved configs) still reachable: Instant Action > ARMIES & MUTATORS.
- [ ] BepInEx/Reloaded/backup-before-v0.68/ holds MapLists, MatchPresets and last-match.txt after the first launch, and is not rewritten on later launches.

### v0.68.2 Three-column Match (mocks 02, 03, 06, 07, 08)
- [ ] Instant Action tabs are MATCH and ARMIES & MUTATORS only; LB/RB cycles them.
- [ ] Columns: BATTLEFIELD (cover-cropped art, name, A Change map, R3 favorite) | MATCH SETTINGS (scrolls, + ADD TO QUEUE at the bottom) | MATCH QUEUE, at 16:9, 16:10 and 21:9.
- [ ] Empty queue: empty card, START MATCH is the only (primary) footer button; Start plays the draft.
- [ ] ADD TO QUEUE adds the draft as match N (toast, row focused); changing the draft afterwards does not change the entry.
- [ ] ADD MAPS (multi-select) adds maps with the queue defaults; the first add copies the draft into the defaults.
- [ ] With entries: START QUEUE (N) appears and is primary, START MATCH turns secondary; Start (Menu) plays the queue; START MATCH still plays only the draft.
- [ ] Row: A edits (changes mark the queue unsaved), X removes (focus moves to the next row), Y grabs, D-pad moves, A/Y/B drop; View: change map, move to top/bottom, duplicate, remove. Mouse: click edits, right click = More. Ctrl+Up/Down moves.
- [ ] LOAD LIST replaces the queue with a copy; with unsaved changes it asks first. The saved list file does not change until SAVE LIST.
- [ ] SAVE LIST: Update <loaded> or Save as new; a name clash offers "Save as X 2" / Replace / Cancel. Manage: rename, copy, delete with confirm.
- [ ] Queue settings: QUEUE SETTINGS screen with Order, Repeat, Auto-advance (global), countdown/after-match rules and Defaults for added maps; nothing is written to a list file.
- [ ] Summary > Edit list returns to MATCH with the queue still there.
- [ ] Mouse and keyboard work in all three columns; no stock menu flash.

### v0.68.3 Edit queued matches in place (mocks 04, 05)
- [ ] A on a queue row: the row turns green (selected, check), the center reads EDITING MATCH N on a green band, Battlefield shows that match's map, ADD TO QUEUE hides, footer = CANCEL + SAVE CHANGES.
- [ ] SAVE CHANGES (or Menu) writes only that entry; other entries and the draft are unchanged; toast "Saved changes to match N".
- [ ] CANCEL (or B) with no changes ends the edit at once; with changes it asks Save changes / Discard changes / Keep editing.
- [ ] Leave guard also on: LB/RB tabs, another row, ADD MAPS, LOAD/SAVE LIST, Queue settings, X/Y/View on rows, game screen.
- [ ] After the edit the draft (map + settings) is exactly as before.
- [ ] Queue settings > Defaults for added maps: EDITING QUEUE DEFAULTS, Battlefield shows QUEUE DEFAULTS (A toasts, no map); saving changes the defaults, not queued matches.
- [ ] Quick Play while an edit is open plays the draft, not the edit.

### v0.68.4 Shared map browser contexts (mock 05)
- [ ] Battlefield A: CHOOSE MAP "For: Standalone match", footer SELECT MAP; picking changes only the draft map; B returns focus to the map card.
- [ ] While editing match N: "For: match N in the queue · replaces only its map", REPLACE MAP; the draft map is unchanged after Save/Cancel.
- [ ] Queue row View > Change map: REPLACE MAP; only that entry's map changes, its settings stay; B returns focus to the row.
- [ ] ADD MAPS: context names the queue defaults; A ticks, Start / ADD N MAPS adds them; B with ticks asks "Discard N selected maps?"; B returns focus to ADD MAPS; the draft map doesn't change.
- [ ] Categories, search, sort & filter, R3 favorite and Random still work in every context; mouse click on the footer confirm uses the last highlighted map.

### v0.68.5 Lifecycle routes and cleanup
- [ ] Old HOME, CONTENT and MAP LISTS screens are gone; no route opens them (main menu, Instant Action, AAR, summary, pause, settings Back).
- [ ] Queue run > summary > Edit queue: back on MATCH with the same queue (and its unsaved state). Back to Instant Action / End session: MATCH, queue kept.
- [ ] The game's own Instant Action screen button (MODERN SETUP) opens MATCH.
- [ ] QUIT with an unsaved queue warns ("Quit without saving the queue"); with a clean or empty queue the normal confirm shows.
- [ ] Older checks that name the Content tab, Home or the Map Lists screen now apply to MODS, PLAY and the Match queue.

### v0.68.6 Match screen trims (Nick 9 Dec review)
- [ ] No ADD MAPS button; + ADD TO QUEUE is the only way to add. Queue settings has no "Defaults for added maps" row.
- [ ] One footer button: START with an empty queue (plays the match set up), START (N) with N queued (plays the queue). Menu does the same.
- [ ] Match Settings has no Armies & mutators row (the ARMIES & MUTATORS tab and View > game screen remain).
- [ ] Empty queue: centered list-plus mark, "No matches queued", one line of text; count reads "0 matches".

### v0.68.7 No saved lists on the Match screen (Nick 9 Dec)
- [ ] Queue column = rows (or empty state) and Queue settings only; no LOAD LIST / SAVE LIST.
- [ ] Row View menu has "Clear the queue..." with a confirm.
- [ ] QUIT shows the plain confirm (no queue warning). Existing files in BepInEx/config map lists are untouched.

### v0.69.0 Co-op entry screens (Milestone 03 COOP-01b, visuals 10 + 11)
- [ ] Without RavenM installed: PLAY > INSTANT ACTION opens the MATCH hub directly, as before.
- [ ] With RavenM: INSTANT ACTION opens "INSTANT ACTION / Choose how you want to play." with SINGLE PLAYER (focused) and CO-OP cards; no tabs.
- [ ] SINGLE PLAYER opens the hub; B from the hub returns to PLAY and reopens the choice with SINGLE PLAYER focused.
- [ ] CO-OP opens "CO-OP" with HOST SESSION | JOIN SESSION; B returns to the first choice with CO-OP focused; B again returns to PLAY.
- [ ] HOST SESSION: session screen HOSTING, this computer's LAN address + port, waiting dots; SET UP MATCH opens the hub; CLOSE SESSION asks first.
- [ ] JOIN SESSION: HOST ADDRESS + PORT rows (A edits with the on-screen keyboard), last address remembered; bad input shows a red reason and focuses the field.
- [ ] Join a host: CONNECTING then CONNECTED with the host's name and ping. CANCEL while connecting stops it. Unreachable host / refused / host closed show a plain reason; TRY AGAIN returns to the form.
- [ ] While a session is running: QUICK PLAY hidden, Menu on PLAY shows "Quick Play is for solo matches", INSTANT ACTION opens the session screen.
- [ ] Session lost while elsewhere in the menus: a "Co-op: ..." message shows for a few seconds.
- [ ] Mouse and keyboard: cards and rows click, Esc goes back, typing works in the address keyboard.
- [ ] Ordinary startup: nothing listens until HOST SESSION or JOIN SESSION is chosen (RavenM [DevSession] Enabled only shows the F10 diagnostics panel).

### v0.69.1 Co-op lobby (COOP-02a, visual 12 adapted: two players, direct LAN)
- [ ] HOST SESSION opens the hub on CO-OP: tabs MATCH | CO-OP (1) | ARMIES & MUTATORS; subtitle "Hosting · waiting for a guest"; open slot shows the LAN address + port.
- [ ] Guest joins: host roster shows the guest's name, ping and NOT READY; tab reads CO-OP (2). Guest lands on its own CO-OP tab after CONNECTING.
- [ ] Guest READY / NOT READY (button or Menu) shows on the host within a second. Host START: refused with a reason while the guest is missing or not ready; starts with a ready guest. Readiness clears when the match loads.
- [ ] Guest START (Match / Armies tabs) is refused: "The host starts the match."
- [ ] NEXT MATCH card (host) shows the set-up match, or the queue's first match + count; A opens MATCH.
- [ ] B on MATCH / ARMIES goes to CO-OP; B on CO-OP asks to close (host) / leave (guest); after closing, the hub returns to PLAY and the other player gets a message.
- [ ] Host closes the session mid-match: the match ends for both (decision 5).
- [ ] Solo: hub has no CO-OP tab; START works as before.

### v0.69.5 Co-op mod compatibility (COOP-02b)
- [ ] Guest missing a host Workshop mod (or older version): join ends on "MODS DON'T MATCH" with the mods listed by name; nothing downloads by itself.
- [ ] DOWNLOAD N MODS subscribes + downloads with progress; afterwards "Mods downloaded" + JOIN AGAIN joins the same host (or "restart the game" when a mod was updated).
- [ ] A mod newer on the guest: listed as "the host must update", no download button. TRY AGAIN returns to the join form.
- [ ] Refused after reaching the CO-OP tab: PLAY reopens the mod list (no plain error message instead).

### v0.69.10 Host's match on the guest's lobby (COOP-03)
- [ ] Guest NEXT MATCH card shows the host's map (picture when the guest has it), mode, day/night, bots, length, respawn, team; with a queue: "HOST'S QUEUE · FIRST MATCH" + "N queued matches".
- [ ] Host on MATCH SETTINGS or ARMIES & MUTATORS: guest card says "The host is changing the match." READY still works.
- [ ] Ready guest, host changes only bots/length/respawn/night and returns to LOBBY: guest stays READY.
- [ ] Ready guest, host changes map, mode or team and returns to LOBBY: guest READY clears once, note "The host changed the match...". Readying again clears the note.
- [ ] Host changes map and changes it back before returning: guest stays READY.
- [ ] Focus ring: none over the content-loading screen; it disappears with a closing screen. Lobby player rows are not focusable.

### v0.69.11 Co-op loading barrier (COOP-04a) + host back to the lobby
- [ ] One player loads first: its deploy screen shows "Waiting for <name> to finish loading" with both players (READY / LOADING · N s); DEPLOY says the same in a toast and does nothing.
- [ ] Both loaded: the panel goes away, both deploy normally.
- [ ] Host waiting 15 s: asked "<guest> is still loading": Keep waiting asks again 15 s later; Start without <guest> lets the host deploy; the guest drops in when loaded.
- [ ] The guest is never asked; a guest that leaves while loading lifts the wait.
- [ ] Host End match (pause): host returns to the LOBBY tab (not the main menu), guest to its lobby; no AAR. Guest never shows "host is changing the match" while the host is on the main menu or AAR.

### v0.70.0 Co-op player identification: world markers (proposal P6fmbM8QTmjhTJtkhP3PuA)
- [ ] No green RavenM name tags anywhere. Teammate: white outlined diamond (square, not stretched at 16:9/16:10/21:9 or 1440p) over the head; none over yourself or any AI.
- [ ] Contextual: name pill within ~20 m or when the crosshair is on them; diamond only 20-100 m; smaller + fainter 100-200 m; gone past 200 m; changes fade (no popping).
- [ ] Behind a hill or building: no diamond (setting "through obstacles" brings it back).
- [ ] Never over: deploy screen, loading, pause, tactical map, big map (M / wheel Map), AAR, Spec Ops intro/ending fades, any Reloaded screen.
- [ ] Dead / not yet deployed teammate: no diamond; respawn brings it back; in a vehicle it follows the seat; guest leaving removes it; solo match: none.
- [ ] Settings > HUD > Co-op teammates: Name tags (Contextual / Icon only / Always show names / Off), max distance, show distance, through obstacles.

### v0.70.1 Co-op map markers, vehicle icons, tactical CO-OP PLAYERS
- [ ] Corner map, deploy map, tactical map, big map: you = white arrow (dark edge) turning with your facing; teammate = team-colored arrow with white outline + name pill (long names end in …), shown at any distance.
- [ ] Your AI squad: team dots with white outlines (tactical map no longer draws its own you/squad marks twice).
- [ ] Vehicles: Reloaded icons (car, tank, helicopter, plane, boat, other) pointing where the vehicle faces. You aboard = white; teammate aboard = team color + white outline + their name (their arrow hides while seated); AI or empty = team color, dark edge; neutral = gray. Same vehicles as the game showed before (no extra enemy intel).
- [ ] Icons stay square and readable on the small corner map and the full tactical map at any zoom; HUD > Map markers: both settings off bring back the game's blips.
- [ ] Tactical map in co-op: CO-OP PLAYERS above YOUR SQUAD: you first, then teammates; name, YOU/TEAMMATE · On foot / In <vehicle> / Dead, health number + bar (red under 30%). Solo: no section, squad list as before.

### v0.74.0 Vehicle camera CAM-0 diagnostics + CAM-1 fixes (plan QnWTepv4BRjHZJ32G664af)
- [ ] First match after launch: BepInEx/vehicle-camera-report.txt lists every loaded vehicle (key, body size, confidence, native chase cameras); log "[Cam] report: N vehicles".
- [ ] Every vehicle or seat entered logs one "[Cam] enter ..." line (key, body, confidence, source, native 3rd-person cameras).
- [ ] F8 while seated: Camera page (key, class, body, confidence, native 3rd, prefs, wanted/used distance, own body / blocked / clear); gizmos: body box (Accent), body centre, camera line (green clear, yellow blocked).
- [ ] Large helicopter (Standard, third person): the camera is never inside the tail or fuselage; LT aim view still moves in and up like before.
- [ ] War Thunder ground: the same tank frames the same however it faced when you got in; very large vehicles (over ~24 m) are no longer framed like a 9 m tank.
- [ ] Near walls, trees, under bridges, in hangars: camera pulls in at once, eases back out over about half a second (no pop), never shows through thin walls or edges. War Thunder flight now has this too.
- [ ] Gunner optics, TOW and sight cameras keep their native zoom even with a class first-person FOV set; the seat's own view still uses the class FOV.
- [ ] LT aim view blends at the same speed in Standard, War Thunder ground and War Thunder flight (helicopters ~0.45 s, others 0.2 s); right mouse also zooms in War Thunder modes.
- [ ] No camera jitter at high frame rates in War Thunder ground (pivot follows the interpolated vehicle).
- [ ] After a map change or restart, chase cameras behave as on first entry.

### v0.74.2 Vehicle camera CAM-2 adaptive framing
- [ ] First launch on 0.74.2: log "[Camera] Adaptive framing: ..." once; every class's third-person distance shows 100% and height its default (old values kept in Camera.PreAdaptive). Second launch: no reset.
- [ ] Mod Settings > VEHICLES: Camera framing Adaptive / Native; distance values read as percentages.
- [ ] Adaptive, Standard: a quad bike, a jeep, a main battle tank and a large helicopter fill about the same part of the screen; the camera orbits the body centre (not the tail or the gun mount).
- [ ] Adaptive, War Thunder ground and flight: the distance follows the vehicle's size (large vehicles further, small closer); aim line still passes over the roof.
- [ ] Distance 50% / 150% moves the camera in and out from the automatic distance, live.
- [ ] Native: cameras as in 0.74.1 (authors' positions).
- [ ] F8 while seated: "Framing: Adaptive <category> <m> @ <fov>" or "Native (setting / fallback ...)"; [Cam] enter line has category and framing.
- [ ] Vehicles that couldn't be measured (confidence under 0.5) fall back to the native camera.
- [ ] LT aim view, right-stick orbit, RB free-look, clearance (walls, hangars) still work in Adaptive.

### v0.74.3 Helicopter camera follows travel (CAM-2.1)
- [ ] Standard camera, helicopter, flying forward nose-down: the camera looks ahead along the flight path, not at the ground; heading still follows the nose.
- [ ] Hovering: camera close to level; climbing or diving: camera pitches with the motion (capped at 45 degrees).
- [ ] Holding LT: the camera blends back to the nose so the reticle and nose line up as before; releasing LT returns to travel.
- [ ] Mod Settings > VEHICLES > Heli follow travel Off: old nose-following camera.
- [ ] Planes, ground vehicles and War Thunder modes unchanged.

### v0.74.4 Camera settings by vehicle type (CAM-3, wireframes 4gXAsna3gg1VmFJ5vmah7d)
- [ ] First launch on 0.74.4: log "[Camera] vehicle types: carried over from the 4 classes ..." once; Helicopter keeps its distance/aim values, Armored/Light/Emplacement take the old Ground values, old third-person FOV converted to horizontal (90 vertical -> 121), first-person FOV back to Native.
- [ ] Settings > VEHICLES: CAMERA group (Camera framing, Editing), then only the edited type's rows (Third-person distance %, height, Third-person FOV, First-person FOV "Native ±°", Aim zoom (LT) %; Helicopter adds Follow travel), then ALL VEHICLES Chase camera lag. Old Heli/Plane/Ground/Boat rows gone.
- [ ] Changing Editing swaps the rows at once and the focus stays on Editing (pad left/right and mouse).
- [ ] Opening Settings from the pause menu while in a vehicle starts Editing on that vehicle's type.
- [ ] Y Show advanced adds Aim distance and Aim height for the type (plus the old lag rows).
- [ ] First-person FOV +10: the seat's own view widens; gunner sights / TOW keep their zoom; LT zoom in first person keeps its ratio.
- [ ] Third-person FOV set (e.g. 100°) looks the same width on 16:9 and 21:9 horizontally.
- [ ] Chase camera lag Tight/Loose changes how far the Standard chase camera trails.
- [ ] Connect or switch controllers: camera rows don't change (no longer stored per controller).

### v0.74.5 D-pad seat stepping + smooth camera switches (CAM-6)
- [ ] In a vehicle: D-pad right = next seat you can take, D-pad left = previous, wrapping round; seats taken by other players are skipped; AI seats swap where the vehicle allows. No other seat: toast "NO OTHER SEAT FREE". D-pad up tap = seat 1, hold = seat wheel (unchanged); D-pad down does nothing in vehicles now.
- [ ] Button hints and the Controls reference show "Previous / next seat" for D-pad left/right.
- [ ] Switching seats, toggling first/third person (R3), getting in and getting out ease over ~0.35 s instead of cutting; respawning still cuts.
- [ ] Gun sights / TOW / optic views still cut in and out (exact view).
- [ ] Aiming and firing right after a switch hit where the reticle points (blend is render-only).
- [ ] Settings > VEHICLES > Camera: Smooth camera switches Off restores cuts. F8 camera page shows "Transitions: N (last a -> b)".

### v0.74.6 Per-vehicle camera tuning (CAM-5, wireframes boards 4-6)
- [ ] Pause menu shows CAMERA (after CONTROLS) only while in a vehicle; on foot it's hidden.
- [ ] CAMERA opens a panel on the right; the game view stays visible beside it and changes show live (Standard, War Thunder ground, War Thunder flight, Legacy).
- [ ] Applies to: This vehicle (default) / All <type>s. This vehicle rows read "Type (...)" until changed, then show ● and the vehicle's value; Side offset only for This vehicle.
- [ ] Hold LT (or right mouse): the view switches to the aim view and Aim distance / Aim height rows appear; release hides them.
- [ ] Y (or V) toggles first / third person; first-person FOV changes are visible in first person; sights keep their zoom.
- [ ] X (or R) resets the focused row (vehicle: back to Type; type: back to default).
- [ ] B closes; BepInEx/config/RavenfieldReloaded.vehicle-cameras.json holds the override (key vanilla/<prefab> or <workshop id>/<prefab>); log "[Camera] saved N vehicle camera override(s)".
- [ ] Getting in the same vehicle type elsewhere / next match keeps the override; other vehicles of the type unaffected.
- [ ] Settings > VEHICLES lists VEHICLE CAMERA OVERRIDES (n) with A = clear, plus Clear all overrides; the description says what each sets.
- [ ] Co-op: the guest's overrides don't change the host's view.

### v0.74.7 Pause > CAMERA without the dark scrim
- [ ] Opening Pause > CAMERA removes the pause darkening so the vehicle shows at true brightness; closing the panel (B) brings it back; other pause pages unchanged.

### v0.74.8 Sky follows the third-person camera
- [ ] Third person (Standard, War Thunder ground, War Thunder flight, Legacy): turning, orbiting, LT zoom and camera switches move the sky and far scenery exactly with the world (no swimming or lag), on maps with a skybox and on night maps.
- [ ] First person and gun sights unchanged; smoothing feels the same as 0.74.7 (camera step still runs once per frame).

## v0.76.3.1 First-person vehicle motion + first-person aim zoom (Nick 11 Dec)

- [ ] Settings > Camera > Vehicle type tuning: each type shows "Aim zoom, third person", "Aim zoom, first person" (Native) and "First-person motion" (Medium; Emplacement Off).
- [ ] Jeep/quad, first person, rough ground and jumps: view dips on landings, floats in the air, leans out of turns, pitches down when braking. Off = fixed view.
- [ ] Tank: heavier, slower movement plus a faint engine rumble.
- [ ] Plane: hard pull compresses the view down; level flight is steady.
- [ ] Helicopter: small rotor vibration, view lags a little behind yaw.
- [ ] Boat: heave and roll on waves.
- [ ] Hold LT: motion eases to ~20%; gun sights / optic cameras never move.
- [ ] Aim zoom, first person ×2: LT zooms about twice as much as before; Native = unchanged; third-person zoom unaffected.
- [ ] Pause > CAMERA: the two first-person rows and motion are there, for this vehicle and all of the type.
- [ ] F8: "Motion:" line shows type, level and the current offset.

## v0.76.4.1 Third-person motion (Nick 11 Dec)

- [ ] Settings > Camera > Vehicle type tuning: "Third-person motion" after "Aim zoom, third person" (Low; Emplacement Off). Same row in Pause > CAMERA.
- [ ] Jeep jump landing in third person: a short thump down; rough ground: light shake; smooth road: steady.
- [ ] Hard acceleration / plane pull: camera eases back a little, no lean or tilt.
- [ ] Hold LT: jolts ease to ~20%. Off = the old smooth camera.
- [ ] F8 "Motion:" line reads "third person, <type>, <level>".

## v0.76.4.2 Screen views for tanks, APCs and turrets (Nick 11 Dec)

- [ ] Tank / APC seat camera (driver or gunner), first person: the picture bobs as a whole (up on landings, small shake on rough ground), never leans, tilts or sways. F8 "Motion:" ends with ", screen".
- [ ] APC passenger using their own eyes (no seat camera): normal head motion (lean, pitch).
- [ ] Jeep / boat / aircraft first person: unchanged from 0.76.3.1.
- [ ] Sky moves with the picture (no seam between sky and ground while bobbing).

## 0.85.20.73 notification box and Change map
- [ ] Unplug or turn off the controller in a match and in a menu: "Controller disconnected" box; turn it on: "Controller connected" with its name. One box, not two.
- [ ] Switch to another squadmate: "You are <name>, <job>" in the box. Two squad orders in a row: the second replaces the first in place.
- [ ] Battle: capturing a flag shows the game's text in the box ("Eagle captured ..."), and no second text from the game.
- [ ] The box is readable over the PDA, a wheel and the pause menu, and never shows on a loading screen.
- [ ] Match screen: one highlight on the map panel, A opens the map browser at once, picking or B returns to the panel. Click anywhere on the panel does the same, right click and R3 = favorite. D-pad right, LT/RT and B still work.
- [ ] Rotation entry editor: the same; with Rotation defaults the map panel can't be highlighted.

## 0.85.20.74 depth, motion and title font
- [ ] Log has "[Font] title font ready" and no "[Backdrop]" or "[Font]" warning.
- [ ] PLAY, Match, Rotation, Settings, map browser: titles, tabs and buttons in the narrow font; no label cut off or overlapping. A Workshop map with a long name still fits.
- [ ] Panels and buttons lit from above with soft shadows; no square edges, seams or cut-off shadows in scrolling lists.
- [ ] D-pad: the outline slides, the item rises, map cards' pictures grow a little. Fast scrolling stays exact. Mouse hover does the same.
- [ ] LB/RB: the page comes from the side of the tab. A pressed during the slide works. B: the page under it comes from the left.
- [ ] A window (delete, unsaved changes, rename): what is behind is blurred, right way up, no orange outline in the blur.
- [ ] Pause menu, deploy screen and the game's own Options: same look, nothing out of place.
- [ ] Match: a hit leaves red that drains, the number flashes; ammo count ticks and the reserve beside it does not shift; a completed objective lights up green once.
- [ ] Bright map (snow, desert): HUD panels readable, no dark ring inside them.
- [ ] Settings, Menu animations off: nothing moves, in the menus and in a match.

## 0.85.20.75 menu sounds, quiet panels, clearer buttons
- [ ] Menus and the pause menu: moving, A, B, LB/RB, changing a value and START each have their own quiet sound; a refused action has a low one. Mouse hover and click too. No sounds from normal play.
- [ ] Settings > Audio > Menu sound volume: 0 is silent. Changing Output mix doesn't silence the sounds.
- [ ] Spec Ops: after about 8 s with nothing new the objective line and squad panel are gone; LB, View or a hit on a squadmate brings them back. Objective markers in the world stay.
- [ ] Settings > HUD > Hide quiet panels off: both stay. Battle: never fades.
- [ ] LB, RB, LT, RT, LS/RS press and D-pad prompts are easy to read at 1280x720, Xbox and PlayStation.
- [ ] Every wheel (weapons, squad, soldiers, seats, PDA orders and support, mortar, strikes): let go of the button with the stick still pushed: the camera, sight or cursor stays still until the stick has been back in the middle, then works as before. The other stick is never affected.

- Title font: after a start, LogOutput.log says "[Font] title font ready", and menu titles are drawn in Barlow Condensed (narrow), not Roboto and not white boxes. After changing the .ttf, run `python3 tools/make_font_bundle.py`.

## 0.85.20.77 rugged HUD
- [ ] On foot, helicopter, plane, tank, passenger seat: every housing closes tightly round what it shows, no empty glass, no text on the metal except the title band.
- [ ] Spec Ops quiet panels: the squad part empties, then the housing closes to your health; LB opens it again. With a badly hurt squadmate it stays and the lamp is amber.
- [ ] Mission list: 1 to 8 rows, "+n more", counted objectives have a bar, a finished one lights up green once. Dynamic: back to one row after 5 s.
- [ ] Radio: short and long lines fit, side and center; the old text never shows twice; restart the mission and hear another line.
- [ ] Weapon slots: pictures with a controller, with numbers on the keyboard; modded weapon without a picture shows its name; no grenade = no grenade cell.
- [ ] HUD settings: hide Health, Squad, Weapon, Extras and Compass one at a time; size 75 and 150; panel opacity 0 and 100 (the metal stays solid). The preview matches.
- [ ] Map open: the right housing, compass and mission step aside as before.
- [ ] Battle and Point Match: score row under the compass, many flags wrap inside the strip, capture progress below it.


## 0.85.20.78 rugged menus
- [ ] Every menu page, window and pop-up: worn frames, no overlapping metal, nothing cut off, at 16:9, 16:10 and 21:9.
- [ ] Focus: the amber outline goes round the whole frame of Battlefield, the armies, Mutators, Single player / Co-op and Quick Play, and is not cut off in any list. Mouse hover does the same.
- [ ] Quick Play: after a solo match it shows its map, mode, day or night and result; after a match in another mode the old result is gone; without a match it says why it can't run.
- [ ] Settings: change a value: the category's number goes up, reset brings it down. Default and Range are right for a number, a choice and a switch.
- [ ] Pause in Spec Ops: objectives, squad and numbers match the HUD; CONTROLS and CAMERA cover their place and they come back. In Battle: no Mission panel. Without a squad: no Squad panel.
- [ ] Pause with every entry (vehicle, map list, sandbox): the list ends above the prompts.
- [ ] Deploy: map, spawn list and loadout strip don't touch; markers on the map sit where they should; presets and pickers open over them.
- [ ] After-action report (Spec Ops, Battle, map list), death card, loading problems and details.

## 0.85.20.79 Service Record

- [ ] The card shows the dog tags picture and no numbers. Before the first match the screen says "No matches yet"; B closes it. (0.85.20.81)
- [ ] Finish a Spec Ops mission and a Battle: both are on the screen, with the right result, kills and time. The log has one `[Record] saved` line per match.
- [ ] Favorite weapon has its picture; kills with a Workshop weapon count too.
- [ ] Map list and co-op matches count once each. A match left early doesn't count. After action report off: still counted.
- [ ] LB/RB filters by mode: totals, favorites and list all change.
- [ ] View > Remove this match: gone from the list and the totals, also after a restart. Cancel changes nothing.
- [ ] * Mouse: click the card, click a match, wheel scroll, right-click a match, BACK.

## 0.85.20.80 Splash, Instant Action card and loading screens

- [ ] Start the game: the new splash shows (own files in Images/ still win)
- [ ] Custom content loading: hangar picture, bar moves, View opens Details over the picture, B closes it
- [ ] A damaged or old mod: the problems panel lies over the picture, A continues
- [ ] PLAY: new Instant Action picture
- [ ] Load an official and a Workshop map: whole picture in its panel, name, mode, armies and facts match the match that was set up
- [ ] Spec Ops: no bot count and no respawn row
- [ ] Steps go Map, Battlefield, Deploy; restart and the next map of a queue still work
- [ ] * Keyboard shows its own keys in the tip and prompts

## 0.85.20.82 Ten splash and ten loading pictures

- [ ] Start the game three times: another splash and another loading picture each time. The log has `[Images] splash.<name> (1 of 10)` and `[Images] art.loading-<name> (1 of 10)`.
- [ ] An own Images/splash.png or a picture in Images/Splash/ still wins; an empty splash.png doesn't.

## 0.85.20.83 Fades between screens

- [ ] Play a Spec Ops mission until several squadmates have gone down: the log has no NullReferenceException with `AiActorController.OnDetectedEnemy`. Enemies still notice you and switch weapons (a launcher against vehicles).
- [ ] Start the game: the splash fades into the custom content screen, that one fades into Home. No cut, no flash of the game's own menu.
- [ ] Start a match (Match, Quick Play, a map queue): menu to dark, loading screen fades in, then fades into the deploy screen.
- [ ] Deploy: deploy screen to dark, then into the match (Spec Ops: into the insertion). Markers and crosshair don't show over the dark screen.
- [ ] Pause > End match, Restart, Next map: the pause menu fades to dark. Home fades in with its page already in place.
- [ ] After action report: Main menu, Play again, Change map, Edit settings, next map.
- [ ] Pressing A or Start twice during a fade does nothing twice.
- [ ] Menu animations off: every change is at once, nothing gets stuck.
- [ ] Mods > Reload content: the loading screen fades in over the page and out again.
- [ ] * Co-op: start, restart and leaving still work for both players (no fade before the loading screen there).

## 0.85.20.84 Menu music folder

- [ ] Main menu with one .ogg in BepInEx/Reloaded/MenuMusic: it plays, and starts over at the end.
- [ ] Settings > Audio > Menu music folder: the value matches the files; A and a mouse click open the folder in the desktop's own file manager (Proton, native Linux, Windows, Mac). Also from the pause menu.
- [ ] With the menu open, add a second track: the music starts over with both, in name order. Take all out: the original music plays.
- [ ] An .mp3 plays. A broken file shows a message and the others still play.
- [ ] Your menu music off: original music. On again: your track.
- [ ] After a match, the menu music starts from the first track.
- [ ] Support > Log file: Open folder works too.

## 0.85.20.85 Intro video

- [ ] Start the game: splash picture, fade to black, then the video with sound while custom content loads. It ends on the title over black and fades into the startup screen or Home. The menu music starts after it, not under it.
- [ ] A controller button, a trigger, a key and a click each skip it (a stick does not). The same press does nothing on the screen underneath, also when the startup screen waits with Continue.
- [ ] A press on the splash picture skips the picture and the video.
- [ ] Settings > Support > Intro video: Every launch, First launch (not again once it has played), Off. Locked while Reloaded splash is off.
- [ ] Without `intro.webm` next to the plugin, or with a broken one: startup as before. The log says why (`[Intro] ...`).
- [ ] Accepting a Steam co-op invite that starts the game: no video.
- [ ] Few or no mods: Home is ready under the video and takes no input until it is over.

## Next build after 0.85.20.85: changing pictures while custom content loads

- [ ] With many mods, skip the intro video: the picture on the loading screen changes every five seconds, one fading into the next. No jump, no dark gap, no picture twice within ten.
- [ ] The bar and the numbers keep moving during a fade; the loading time is the same as before.
- [ ] The log has `[Startup] the picture changed N times`, about one per five seconds after the video.
- [ ] Details (View) stays readable over the changing pictures. With a problem list open the picture stands still.
- [ ] Mods > Reload content: changes there too. Menu animations off: changes at once.

## Intro video first, no splash picture before it
- [ ] Start the game: the video is the first thing on screen. No splash picture.
- [ ] After the zoom on the smoker he stares for about 3 seconds while the menu comes up. The buzz and the music go on without a click or a gap. Then back to the two soldiers. No black screen.
- [ ] At the end the title stays on black. "Press [Start] to start" comes in below it (the Space key without a controller; it changes with the device in use). It waits, also after custom content has loaded, and the music plays. Any press goes to the startup screen or Home.
- [ ] The video comes up from black, picture and sound. The zoom on the soldier's face ends on blue and pink speed lines, which stand still until the menu is up. The menu music can be heard under the whole film.
- [ ] Press a button in the first 12 seconds: a splash picture until the menu is there, then the startup screen or Home.
- [ ] Press a button during the stare: it goes on to the startup screen or Home once the menu is there.
- [ ] Intro video Off, or without `intro.webm`: splash picture as before.

## 0.85.20.86 Music from the intro to the drop

- [ ] Start the game: the music starts with the intro video, a little quieter under it, and doesn't restart when the video ends or is skipped. Same with the video off: it starts with the splash.
- [ ] Menu, start a match, loading, deploy screen: one track without a gap or a restart.
- [ ] Loading and deploy screen on an official map, a Workshop map and a map made in the editor: no map sound, not even for a moment. Menu clicks can still be heard.
- [ ] Deploy in Spec Ops (plane, helicopter), Battle and Skirmish: map sound fades in, music goes on about 7 s and fades out.
- [ ] Die and respawn: the map is heard on the deploy screen, no music.
- [ ] Restart, next map, end match: music comes back with the loading screen or the menu, the old match is silent at once.
- [ ] Pause menu on the deploy screen: music goes on. Spectating: sound comes in.
- [ ] Map editor: no music, its sounds work.
- [ ] Reloaded menu music off: the game's own music in the menu, still no map sound before deploying.
- [ ] Music volume and Menu music volume change the music at once or after Apply.
- [ ] * Co-op: host and guest hear the map only after their own deploy.

## Blast reach (0.85.20.433)
- [ ] Helicopter rockets, a shoulder launcher, a helicopter missile and a tank shell into the ground 2 to 3 m from an enemy soldier: dead with one. About 6 m with a rocket: hurt and knocked over, dead with the second.
- [ ] An enemy behind a wall or a ridge is still safe. A tank takes the same damage as before; an enemy jeep takes more from a near miss.
- [ ] An enemy rocket near you or your squad hurts as much as before. Your own rocket near you too.
- [ ] Log: one "[Blast]" line per weapon with the game's own numbers and the new reach, no "[Blast] stopped".

## Turret marks (2 Jan 2027, UNTESTED IN GAME)

- [ ] Tank, third person, not zoomed: four lines and a dot in the middle with the distance, a ring with gaps that follows the turret and closes when the gun is there. Same while holding LT.
- [ ] Look behind you: a small arrow beside the lines shows which way the gun points until the ring comes into the picture.
- [ ] Fire the main gun: the ring goes dim and fills clockwise until the next shell is loaded.
- [ ] Gun behind a wall or a rise: the ring lies on what the shell would hit. Against the sky it still closes round the dot.
- [ ] Driving over bumps with the gun on target: the ring does not flicker between open and closed.
- [ ] Mounted gun and roof gun: the same marks. First person, cars without a gun, planes and helicopters as the pilot: as before.
- [ ] Settings > reticles: the preview shows both marks; other styles of Aim reticle and Gun reticle still draw their old shapes; None hides them.


## First person in vehicles (2 Jan 2027, UNTESTED IN GAME)

- [ ] Abrams, first person: wide sight with fine screen lines and a slight curve, not darker than the world around it in third person. The setting "Old screen look of the Abrams' sight" at 0 takes the lines and the curve away.
- [ ] Hold LT: zooms in smoothly. D-pad up and down or the wheel: 3X, 10X, HEAT; neither changes the seat or the weapon. Let go: 1X. The step is kept until next time.
- [ ] The turret turns slowly enough at 10X to aim at 300 m; at 1X as fast as before.
- [ ] Put the amber arrow on a tank at 200 to 400 m and fire: the shell lands there. The shot shakes the sight for a moment, smoke and dust fade, the ring fills.
- [ ] T-72, Bradley, BMP-2, BTR-80, MT-LB: round sight, each with other things around it. Stryker: flat screen.
- [ ] Shilka: round sight with a radar screen at its left and three rings to lead by; at 2X and 5X the rings keep meaning the same speed.
- [ ] M163: no eyepiece; the amber mark jumps onto its lead when an aircraft is near the middle, and shells burst at an aircraft that flies across while the mark is kept on it. Diamonds light up one by one while loading. With the dish shot off the mark stays on the barrels and the distance reads "--- m".
- [ ] M163: a rifle kills the man at the gun over the turret's wall; get out with the turret turned to each side: you stand beside the hull.
- [ ] Shilka with an enemy in it, calm: a helicopter of yours in the air within 600 m is fired at from any side, one behind a hill or just over the ground is not. With the dish shot off it does not find you all around, and no shell bursts beside you.
- [ ] HEAT: soldiers and vehicles bright; off again after letting go, in third person and after getting out.
- [ ] Helicopter as the pilot: none of the game's own displays, horizon level in turns, the winged circle shows where you go, drift line when slow. Lock warnings are still heard. Free look: the marks stay on the world.
- [ ] Pilot of each of our helicopters: SuperCobra, Apache and Mi-24 have symbols only on their glass, cut at its edge, also in free look, with first person motion and in turns; the Mi-24's arc gets longer with the distance; Little Bird mark, circle and level; Black Hawk circle and level; Huey only the mark. Rockets and bullets land at the mark. Nobody has two marks. The game's own helicopters as before.
- [ ] Little Bird as the copilot: LT shows the camera's picture inside its own dark screen with gray and green buttons, 1X/4X/12X/HEAT change, the missile flies to the reticle; the word MISSILES stays on its plate (Apache too). Without LT only one mark.
- [ ] SuperCobra and Apache with LT: a message that appears stands beside the glass, not over its numbers; the Mi-24's and the Huey's reticle follow without lag in turns and change with the distance (they are built again only when something changed).
- [ ] Pilot displays at 1280x720 and 1920x1080 over snow, bright sky, forest and at night: every symbol and number reads at a glance, with a slight glow; the tint ends exactly at the rim of the glass (SuperCobra, Apache, Mi-24, Huey's sight). With a wreck or wall right in front of the nose the mark stays above the panel.
- [ ] Huey as the pilot: no speed, height or climb bar, and the weapon mark lies well above the panel, also in fast flight. Hold LT: the sight comes down, then the view goes in, the pale ring sits in the glass and bullets and rockets land there. Change the weapon or reload with LT held: the sight stays down. Let go: all back, no jump in the angle. Same with toggled aim, and after changing to third person and back while LT is held.
- [ ] LT in first person as pilot and copilot of each helicopter, as pilot with no weapon (Black Hawk), car driver, passenger, airplane: zooms in and back. Then with a first person FOV and zoom setting other than the standard: the angle doesn't grow with every boarding.
- [ ] Helicopter's gunner: the Abrams' sight without the hull. Door guns, roof guns, tripods: crosshair until you aim. TOW and Kornet: only their own sight.
- [ ] Get out, die, change seats, switch to third person and back, pause: nothing of the sight is left on the screen, the camera's angle is back to normal.
- [ ] Helicopter as the pilot, turn so that the objective marker passes over the speed and the height: its distance goes away there and the mark is faint; beside them both are back. The same at a gunner's zoom words and distance.
- [ ] Helicopter as the pilot, any mode: the squad panel fades away after a few seconds without news and comes back with LB; not with "Hide quiet panels" off.
- [ ] "Reloaded views inside vehicles" off: the game's own displays are back.
- [ ] Log: one "[Sights]" line per seat, no "switched off" and no "no tube look".

## Reference pictures

- [ ] The controller's Share button saves a picture in a match, in a vehicle and in a menu: "Picture saved", and the file is in `BepInEx/reference-pictures/<version>/`
- [ ] Several pictures in a row: the message of the one before is not in the next picture
- [ ] Turn the controller off and on: Share still works (the log says `[Share] listening on event...` again)
- [ ] The first start of another build deletes the older build's pictures, and nothing else in BepInEx
- [ ] Hold Share for half a second: "REC" with the time shows top right; the next press stops it and "Recording saved" shows
- [ ] The recording (`.avi`, same folder) plays with game sound in step with the picture, also across a pause, a death and a map change
- [ ] Quitting the game while recording keeps the recording
- [ ] * F6 does the same as Share, tap and hold

## The enemy's Shmel (our own maps)

- [ ] Hide in a house in sight of an enemy with a Shmel: the radio warns you, he is marked, and the shot comes 5 s later at the earliest
- [ ] Leave the house after the warning: no shot, and he takes his rifle again
- [ ] The rocket breaks the wall wider than an RPG does, and nobody of his own side stands in it
- [ ] In the open he never fires it at you

## The M72 LAW

- [ ] Taking it out: the back tube slides out, then the sights spring up; both hands stay on the tube
- [ ] After the shot the tube is thrown away and the next one is pulled open
- [ ] A tank takes four, an APC two; the AT4 still takes two and one
- [ ] Spec Ops: it is in the second gun's list for every role, yours and a squadmate's; the AT4 is not
- [ ] A soldier with a LAW on the back takes over the anti-tank role, and gives it back: both launchers are where they belong
- [ ] A saved loadout with a LAW on the back comes back as it was saved
- [ ] Battles: it takes one gear place, so a second gear item still fits
