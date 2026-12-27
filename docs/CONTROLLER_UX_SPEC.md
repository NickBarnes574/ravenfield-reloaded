# Controller interaction spec (v0.39, keyboard v0.40)

These are the rules every menu screen in Ravenfield: Reloaded follows. A new screen is built on `KitScreen` (Kit.cs) and gets most of this for free. Where a rule is enforced by code or tests, that is noted.

## 1. Buttons

| Button | Meaning | Keyboard / mouse |
|---|---|---|
| A | Activate the highlighted item: choose, open, toggle | Click |
| B | Leave: close the open dropdown, list or screen. Never changes anything by itself | Esc |
| X | The highlighted item's second action. On a setting row this is always **Reset** | Delete |
| Y | A screen action: jump between panes, show advanced, add to a list, switch team | F |
| View | **More**: an action menu for the highlighted item or the screen | M (right-click on list rows) |
| Start (Menu) | The screen's main action: Start match, Deploy, Save, Add. UX-01 (v0.75.4, Nick 11 Dec): on every Reloaded screen; a screen's `OnPrimary` wins, otherwise its one visible primary (Accent) button runs, and the footer shows it. Screens with no main action (Settings, references) do nothing | Enter |
| LB / RB | The screen's top tab row (wraps around) | Tab / Shift+Tab |
| LT / RT | A second tab row, only on screens that already use LB/RB (Content's map categories). Match (UX-01 pilot, v0.75.2): previous / next navigation region | Q / E |
| R3 | Favorite the highlighted map or weapon | Right-click |
| D-pad / left stick | Move the highlight. Left/right change a `‹ value ›` row only in edit mode (A first) | Arrow keys (change the value directly) |
| Right stick | Scroll the list under the highlight | Mouse wheel |

Rules:
- Hold actions (hold X to reset a whole category) always also have a tap action on the same button, and the prompt says both, for example "Reset (hold: all)".
- Destructive actions (remove a map from a list, delete a list) either have undo (Y, for a few seconds) or ask first in an action menu.
- Keyboard keys are produced by `UiInput`, which turns Delete, F, M and the arrow keys into the controller buttons while a Reloaded screen is open and no text box has focus. Screens therefore handle the controller button only. A test fails if a screen reads one of those keys directly, since it would then act twice.

## 2. Navigating versus editing

- Moving the highlight never changes a value.
- Sliders (UX-02 follow-up, Nick 11 Dec 2026): bounded number rows in Settings are sliders (track, fill, thumb, value; no chevrons). Left/right (D-pad, stick, arrow keys) change the focused slider by one increment, held = repeat; up/down move to the next row; the mouse clicks or drags the track. There is no adjustment mode; locked sliders refuse input and show why; X resets to default as on any row; every change is a draft until Apply.
- (Screens not yet migrated to section 2a.) A Reloaded settings row that shows `‹ value ›` needs A to start editing (v0.63.0, Nick's decision 8 Dec 2026), like the game's own sliders: green outline while editing, the footer shows only "Adjust" and "Done", left/right change the value, and A, B or up/down stop editing (the value stays). Outside edit mode left/right only move the highlight, so moving across a row never changes it. Keyboard: the arrow keys still change the value directly; mouse: click / right-click step it. A row that shows `value ›` opens a picker with A. A row that shows `LOCKED` can't be changed here, and A or left/right shows the reason.
- The game's own sliders and number boxes (inside the game's Options screen) need A to start editing. They show a green outline while editing, and A, B or up/down stop editing.
- On screens that put a big card next to a list of settings (the map list editor), Y jumps between them. That way, reaching the card never means pressing left on a value row. MATCH uses regions instead (v0.75.2): LT/RT, no Y hop.

## 2a. UX-01 interaction contract (approved by Nick 11 Dec 2026, rolling out from v0.75)

Source: `Reloaded_UX-01_Interaction_Standards_APPROVED` (DESIGN_SPECIFICATION.md, visuals 01-03). It replaces the
A-to-edit rule of section 2 screen by screen; until a screen is migrated, section 2 still describes it.
The rules are data in `InteractionModel.cs` (tests/InteractionTests.cs).

| Row (`InteractionModel.RowKind`) | A | Left / right | Prompt |
|---|---|---|---|
| Toggle | Flips it, once per press | Left = Off, right = On (no change if it already is) | A Turn on / Turn off |
| Short choice (up to 6 options) | Nothing | Step; held input repeats (0.4 s, then 0.11 s) | ←→ Change |
| Number | Nothing | Step; held input repeats | ←→ Change |
| Long choice (7+ options) | Opens the list of choices | Step | A Choose, ←→ Change |
| Route (`value ›`) | Opens its picker or screen | Nothing | A + the screen's label |
| Locked | Shows why | Shows why | A Why locked |

- Focus alone never changes a value. Up/down always move within the list. Left/right on a value row never move focus.
- **Navigation regions** (`NavRegion`): while the highlight is inside a region, the D-pad and stick stay inside it.
  Leaving is explicit: Settings = A/right on a category enters its rows, B returns to the categories; Match
  (pilot) = LT/RT (Q/E) cycle Battlefield, Match Settings and Queue. Each region remembers its last highlight.
- Complex edits (text, key capture, reorder, destructive confirmation) keep an explicit editor with a title and
  its own prompts; B cancels it. Green never means "editing": green + check = confirmed selection only.
- Rollout: v0.75.0 foundations (no visible change), v0.75.1 Settings, v0.75.2 Match regions, v0.75.3 states,
  pause prompts, focus restore. Other screens keep section 2 until a later work package migrates them.

## 3. Focus

- **On open**, every screen chooses its first highlight in `OnShown`: the first category, the map card, the first list entry, or the item that was highlighted last time (the frontend tabs remember theirs).
- **On close**, focus returns to what opened the screen (`Kit.Push` saves it, `Kit.Pop` restores it). The weapon picker returns to the slot button that opened it.
- **After an edit**, the list keeps the same row object highlighted (`KitList` re-binds rows instead of rebuilding them). After a removal, the next row is highlighted, or the previous one if the last row was removed.
- **Fallback.** If the highlighted item disappears, MenuNav waits up to 1.5 s for a requested focus. After that, it picks the top-left item. A fallback seen in practice is a bug in the screen.
- **Auto-scroll.** Moving or requesting focus scrolls the item into view, horizontally too.

## 4. Prompts

- Every Reloaded screen has a footer with prompts for the highlighted item and the screen. The prompts are sorted into one standard order (`UiRules.Ordered`): A, left/right, up/down, X, Y, R3, View, LT/RT, LB/RB, Start, B.
- Labels say what happens: "Reset", "Remove", "Add to list", not "Action". B's label names where you go when that isn't obvious ("Home", "Pause menu", "Categories"). It says "Cancel" when leaving discards a choice, and "Done" in editors that save as you go.
- A test checks that every prompt uses a key with a keyboard equivalent.

## 5. Mouse, keyboard and controller

- The last device used wins (`UiInput.UsingPad`). Any pad input switches to the controller. A mouse move, click or wheel, or a key press, switches to mouse and keyboard.
- With the controller, prompts show the pad's glyphs (Xbox or PlayStation art), and the game screens show the bottom hint bar.
- With mouse and keyboard, prompts show key names ("Del", "Tab", "Esc"). The game-screen hint bar is hidden. Everything is clickable, and the highlight follows the mouse.
- Mouse and keyboard keep working with no controller connected, on Linux, Windows and macOS.

## 6. Screens underneath

- Reloaded screens are separate canvases above the game's. The game's screens keep running underneath, so their input must be blocked while ours are open:
  - The main menu's own Esc handling is off while a Reloaded screen is open (`UiInputPatches.MainMenuUpdate`).
  - The pause menu can't be closed (Esc, Start) while any Reloaded screen is open over it (Settings, a confirmation), or in the frame one closes (`UiInputPatches.KeepPauseUnderScreens`).
  - The game's sub-canvases that draw on top (for example the main menu BACK button) are switched off while a Reloaded screen is open (`Kit.HideGameOverlays`).
  - The game's weapon pickers stay at alpha 0 under ours. MenuNav only targets items that are visible and on top (a raycast check), so hidden game buttons can't be reached.
- Kit screens survive scene loads. They are closed when the main menu gives way to a level. Screens opened during a match, such as Settings from the pause menu, are left alone (the v0.38.1 fix).

## 7. Text entry

- Every name (map lists, match presets, team names) is typed in one screen with an on-screen keyboard (`RenameBox` in Pickers.cs; the text rules are in `KeyboardModel`, which has tests).
- Pad: A types the highlighted key, X deletes (hold to keep deleting), Y adds a space, L3 toggles shift (it stays on until pressed again), Start finishes, B cancels.
- Keyboard: just type. Backspace or Delete deletes, Enter finishes, Esc cancels. F and M type letters here instead of acting as Y and View. The mouse clicks keys.
- When there's already a name (a rename or a suggested name), the highlight starts on DONE, so A accepts it. With no name, it starts on the first letter.
- `Show(heading, value, onDone, maxLength, onChanged)`: onChanged sees every edit, so a later search box can filter as you type.
- Rules: no leading or double spaces from the space key, a length limit (40 by default), and the result is trimmed. An empty result changes nothing.

## 8. Screen checklist

The screens below were walked against this spec for v0.39. Where a screen deviates on purpose, the deviation is listed.

| Screen | Notes |
|---|---|
| Frontend Home / Play / Content | B on Home asks to quit. LT/RT (Q/E) = map categories in Content |
| Settings (frontend and pause) | UX-01 direct controls (v0.75.1, section 2a): A toggles, left/right step, A on a long choice opens the list. Two regions: only A enters a category's rows, at the row last used there (v0.75.5: the stick never crosses); B from a row goes back to the categories. Accept/discard of changes is deferred to UX-02 (Nick 11 Dec). X reset, hold X reset category, Y advanced |
| MATCH / MAP LISTS / ARMIES hub | LB/RB swap hub tabs. MATCH SETTINGS (UX-01 pilot, v0.75.2; cards v0.75.4, Nick 11 Dec): three section cards BATTLEFIELD, MATCH SETTINGS, QUEUE (+ footer START/SAVE/CANCEL in Queue). The screen opens on the BATTLEFIELD card; the D-pad moves between the cards, A enters one (its last highlight), B goes back to its card, B on the cards leaves. LT/RT (Q/E) jump straight into the previous/next section. Inside a section the D-pad stays there and rows are direct (section 2a); the section you are in has an off-white outline. X = Reset on rows. Other hub tabs: Y = map card versus settings |
| Battlefield panel (0.85.20.73, Nick 27 Dec: "select one or the other") | The whole BATTLEFIELD panel is one button: A or a click anywhere on it opens the map browser, R3 or right click is Favorite, B leaves the screen. "CHANGE MAP" on it is a label. LT/RT land on the panel. MATCH SETTINGS still opens with A, because it holds several rows. Replaces the "A enters it" step above for this panel; same in the rotation entry editor. |
| Notifications (0.85.20.73, Nick 27 Dec) | One box for every event message: controller connected / disconnected, who you play now, squad orders, refusals, saves, and the game's own overlay text. Icon tile, title, optional second line; at most three, newest at the bottom, just above the prompts. A new message about the same thing replaces the old one in place. Messages wait while a loading screen covers the game. Sentence case. Rules: `NoticeModel.cs`; look: `Notifications.cs`. |
| Closing a wheel (0.85.20.75, Nick 27 Dec) | The stick that picked does nothing until it has been back in the middle, or is pushed clearly the other way. Every wheel, and whatever opens from one. `StickLatch`, `Gamepad.HoldStick`. |
| Menu sounds (0.85.20.75, Nick 27 Dec) | Quiet generated sounds, only while a menu owns the input: move, change a value, change page (LB/RB, LT/RT), select, back, start, not possible (a warning message). One per frame, the most important wins. Settings > Audio > Menu sound volume, 0 = off. `UiSoundModel.cs`, `UiSounds.cs`. |
| Quiet panels in Spec Ops (0.85.20.75, Nick 27 Dec) | The one-line objective and the squad panel fade out 8 s after their last news and return at once with the next. News: an objective changed, another order, a soldier hurt, down or back up (healing isn't). They stay up while somebody is badly hurt. LB, View, Tab, the squad key, the map and the pause menu bring both back. An objective panel mode other than Dynamic never fades. World markers stay. Setting: Hud.QuietPanels, on. |
| Map list editor | X remove (undo with Y), Y move/grab, Ctrl+↑↓ moves with the keyboard |
| Team editor | Y = other team. Weapons: X = how common. Vehicles (v0.64.0): X = search, R3 / right-click = how common, LT/RT (Q/E) = MADE FOR THIS SLOT / ALL VEHICLES (v0.64.1) |
| Pickers (map, mode, action menu) | B = Cancel/Back. In the map browser, X = random map |
| Text entry (on-screen keyboard) | X delete, Y space, L3 shift: a modal with no tab row, so these follow the console keyboard convention |
| Weapon picker (not a Kit screen yet) | Has its own CANCEL button and Backspace, because Esc belongs to the game's pause menu. Moving it onto KitScreen is left for a later release (it overlays a live game screen, so it needs its own in-game test pass) |
| Pause menu (game screen, restyled) | Resume, Settings, Restart, Quit to menu, Quit game. Restart and both quits ask first ("Keep playing" is the default). B resumes |
| Deploy / loadout (game screen, restyled) | X = loadout, Y = spawn list, View = loadout presets, Start = Deploy |
| View in gameplay (UX-05b, 0.85.0, Nick 13 Dec D1-D3/D6/D10) | Tap (release before 0.40 s) = Tactical map; hold 0.40 s = Deployment & loadout, once, on foot or in a vehicle (opening it never respawns; RESPAWN keeps its confirm); death card: a press = Deployment at once (RT Redeploy unchanged); full map or tactical map open: a press closes it. Every press that opens or closes something is consumed until release (`Gamepad.Consume`), so the screen on top never sees it; a context change (died, got in or out), a menu, focus loss or a disconnect cancels a pending press. A transient hint with a progress bar shows after 0.12 s of a hold. Spec Ops: no pad peek; the tactical map opens on OBJECTIVES (Tab still peeks on the keyboard). D-pad up on foot = fire mode on press. Tactical map off: tap = Ravenfield's map, hold = deployment; with Map button = Hold (legacy) the map shows while View is held and hold D-pad up opens deployment. Menus keep their View meanings (deploy: presets, pause: Settings, Kit screens: More). Rules: `TapHoldModel.cs` |
| Silencers (single player, 0.85.20.62, Nick 26 Dec) | One switch for you and your whole squad, on the squad wheel (hold LB), marked while on; replaces the per-gun item of 0.85.20.60 on the weapon wheel. Recruits, respawns, new guns and soldiers you trade places with follow it, and it is remembered between matches. Your gun can't fire for 0.7 s. The order "Silenced only" turns it on; turning it off ends that order. Guns that can't take one stay loud, and the toast counts those soldiers. Weapon panel shows SILENCED before the fire mode. Keyboard: U (Keyboard.SilencerKey). Not in co-op. Rules: `SilencerModel.cs` |
| Soldier wheel (Spec Ops, 0.85.20.55, Nick 26 Dec) | On foot in single player Spec Ops with a living squadmate, D-pad up is dual-purpose (D10 rule: never both): tap = fire mode on release, hold 0.22 s = soldier wheel, matching hold D-pad up = seat wheel in vehicles. Everywhere else on foot it stays fire mode on press (D2). Everybody in roster order, you included with the current mark, so a soldier keeps his slot; weapon picture, job or weapon, name and health; unusable ones say why. Same input lock and cancel rules as the other gameplay wheels. Keyboard: hold H (Keyboard.SwitchSoldierKey), the mouse points instead of looking. Legacy hold-map mode keeps hold D-pad up = deployment. Rules: `SquadSwitchModel.cs` |
| Revive (Spec Ops, Nick 27 Dec) | On foot in single player Spec Ops, at the body of a soldier who can still be revived: hold Use (hold X, or the keyboard's Use key) for 2 s; letting go cancels and uses nothing. Same button as getting in and picking up, and the body only takes it when it is what the prompt names. While you are down and a squadmate is on the way, pressing Use takes over a squadmate instead of waiting. Rules: `ReviveModel.cs` |
| First-time hints (Nick 27 Dec: "a quick introduction") | A card at the bottom center (`ImguiKit.HintCard`: button and title, one line of help, HudBacking, panel radius), once per control ever, for the device in use: revive, going too far from the beacon, squad wheel, vehicles, beacon, PDA, support, drones, switching soldier, silencers. Only when that control works right now, after 8 quiet seconds (nobody shoots, no menu, wheel, message, prompt or radio line, not aiming), at most one per 45 s, up for 9 s. A fight, a menu or a hold prompt removes it at once; seen for under 3 s it comes back later. Using the control counts as shown, so call `ControlHints.Used` where a control does its work. A new control gets a value in `Hint`, words and a spec in `HintModel.cs`, and its condition in `ControlHints.Works`. Settings > HUD: First-time hints (On), Show first-time hints again. A key that is held is written `pad|hold:Key` |
| Command wheel (hold LB, Nick 26 Dec: "too difficult to read because it's text") | Icon wheel (`Wheel.StyleIcons`): a 56 px icon and one word per slot, full name and one line of description on the plate under the ring, a number on the icon where something runs out, green check = on, chevron = opens a sub-wheel, lock = unusable (the plate says why). Spec Ops places are fixed: Go / Capture / Defend / Board, Follow, Tactics, Soldiers, Support, Drones, Vehicles (opens a window, see below; Silencers moved to More), More; elsewhere Go, Follow, Recruit, Hold, Vehicles, Silencers, maps. Support and Drones are left out when the match has none. New orders go into a sub-wheel, the first ring stays at eight. Sub-wheels: point at the slot for 0.35 s, or press A or RB, or let go of LB on it: then it stays open without LB, and A, or pressing and releasing LB again, chooses (6 s untouched closes it). The stick must pass the centre before it picks on a sub-wheel. B goes back one wheel, then cancels. Replaces RB = next page. Strikes under Support only say to use the binoculars (binoculars + LB = the same icon wheel aimed at the mark, with Drones, Tactics and Soldiers). Keyboard: hold J = this wheel, K = Soldiers; the mouse points. The PDA and tactical map order wheels use the same style (tactical map 200 px outer). Deviation: supersedes the fixed squad wheel slots and text labels of UX-05c below; weapon, seat and soldier-switch wheels keep their names. Rules: `WheelNav` in `WheelModel.cs` |
| Vehicles window (single player, Nick 27 Dec 05:32 UTC: "an actual window where you can more easily work with vehicles and squad members") | The Vehicles slot of the command wheel opens a dialog over the battlefield; it replaces the Vehicles sub-wheels of 0.85.20.68. Left: up to 7 vehicles within 150 m (yours first, then those with your people in them, then the nearest) with type picture, name, distance and direction, seats, how many of yours, damage; below them who is in the chosen one and who is on the way. Right: the squad with job, state, distance to the chosen vehicle and health; green outline and check = in it or on the way. D-pad up/down moves in a column (on the left that also chooses the vehicle), left/right changes column and comes back to the same row, LB/RB (Tab) takes another vehicle from either column. A on a vehicle goes to the squad, A on a soldier = Get in / Get out / Call back. X (Del) = Everybody in, Y (F) = Everybody out of every vehicle; both are also buttons for the mouse. B or View closes. It stays open after a choice, and rows keep their place while it is open. The battle goes on, as with the tactical map; death or the end of the match closes it. Mouse: click a vehicle to choose it, click a soldier to send or call out; hovering never changes the chosen vehicle. Keyboard: arrows and Enter. The game ignores its own keys (Use, Fire) while it is open. Aiming still works and is forgiving: looking roughly at a vehicle is enough, and at one with your people in it the first slot says Exit. Automatic: the squad gets in with you, whoever has no seat takes another vehicle that can go where yours goes, and everybody gets out when you do, except soldiers you placed yourself or put in another vehicle. Deviation: the check badge sits on the row's icon, because the distance is in the right corner. Rules: `SquadVehiclesModel.cs` |
| Mortar sight (single player, 0.85.20.70, Nick 27 Dec: "almost like a bomb sight on an old WW2 bomber") | Set up from the command wheel, Support, Mortar. Use beside it opens the sight. LS (or RS) aims, LT held = closer, RT = fire, one shell per press, Y = pack up, B = leave. The camera ride after a shot is skipped with RT, A or X; RS (mouse) turns the camera around the round during the flight and at the impact (0.85.20.71). Inner ring = kills, outer ring = hurts. Keyboard: WASD or mouse, right mouse, left mouse, G, E, Space skips. Friendly soldiers in the blast: warning color, and a second press within 3 s. Deviation: the surround is plain black, not a surface token, because it stands for the inside of the eyepiece. Rules: `MortarModel.cs` |
| Gameplay wheels (UX-05c, 0.85.1, Nick 13 Dec D7/D10) | Open-centre wheels kept (open past 0.22 s hold). While a wheel is open every other pad action is held back: A/X/Y/LB/RB/D-pad/L3/R3/View do nothing and are consumed until released, RT/LT do not fire or aim until released and pressed again (no stuck triggers). B cancels (no crouch, no flares); Start cancels it and still opens Pause; death, leaving or losing the vehicle cancels it (0.85.1.5). Centre release, or releasing on a disabled slot, cancels; a disabled slot shows a lock and its reason but is never selected. Pick distance is a setting (Controls > Wheel pick distance, 0.3-0.8, default 0.5); slots keep the highlight for 8 degrees past their edge. Squad wheel slots are fixed (Go, Follow, Recruit, Hold fire, Vehicle, Full map, Tactical map); unavailable ones stay in place, disabled. Seat wheel: driver/pilot first, then gunners, then passengers; labels by role ("Gunner 2" only when repeated), game seat name as detail. Weapon wheel shows the weapon art. The chosen slot is a solid Accent fill with dark OnAccent text (0.85.1.1, Nick 14 Dec; deviation from the outline-only wheel focus and the Kit focus ring, gameplay wheels and the tactical order wheel only); pointing at an unusable slot only outlines it. Labels are sized per slot (one line, else two balanced lines, else ellipsis) and the rings are thicker (squad 290, seats 270, weapons 310, tactical order wheel 190 px outer at 1080p, was 105). The title and description plate sits under the ring (0.85.1.2; above it covered the objective banner; deviation from board Wheel R1). Keyboard and mouse bindings unchanged |
| Tactical map (v0.58, replaces the squad map) | Only for looking where the PDA can take orders (Nick 27 Dec 05:32 UTC: wheel = quick orders, PDA = planning, map = looking): objectives, tracking, squad, zoom and centering stay; A on the map, LB, X, Y and mouse clicks on the map only say where orders are given, and the footer leaves them out. The map keeps its orders where a far place could not be ordered otherwise: Battle and other modes, co-op, PDA off, radio operator down, you sit in a vehicle, or you are out of the beacon's reach (`TacticalModel.PdaTakesOrders`, decided when the map opens). A beacon that is not set up yet does not bring them back. The order controls below apply there. Tap View opens it in play (UX-05b), View or M again or B closes (Nick 2026-12-08, v0.58.1); the squad wheel keeps a Tactical map item and has Map for the game's own big map (v0.58.2; View closes that map too). Two contexts picked by the input you touch: LS / D-pad = list, RS = map cursor (A = Move here). Hold LB = contextual order wheel at the highlighted item or the cursor (flick RS, release LB; centre = cancel; B cancels). RB cycles OBJECTIVES / SQUAD (Spec Ops only; no prompt with one tab). Y Follow me, X Hold fire / Fire at will, LT/RT zoom, R3 center on you, B back. Mouse: hover = cursor, left click = Move here, right click = wheel (click to pick), scroll = zoom. Deviations: LB is not "previous tab" here (Nick 2026-12-08: same convention as the gameplay squad wheel); RS moves the cursor instead of scrolling; the list prompt shows the D-pad (LS has no keyboard key) |
