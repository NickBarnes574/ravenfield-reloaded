# Infantry HUD (v0.54): deviations from the wireframe

The wireframe (in-game wireframes canvas, board "Infantry HUD", 1280x720) predates the design system tokens.

| Item | Classification | Note |
|---|---|---|
| Health bar TextPrimary, Danger under 30 (wireframe green) | Intentional | Green means confirmed selection (spec 6.1.1); red + number, not color alone. |
| Reload bar TextSecondary (wireframe amber) | Intentional | Accent is focus/primary only. |
| Slot strip as number keys (Kenney, CC0): current solid TextPrimary, others outlined TextSecondary (wireframe: text chips) | Intentional | Nick's request 2026-12-08; weapon names stay in the panel title. |
| Low magazine Warning, empty Danger | Intentional | Wireframe had no low-ammo state; the game only plays a sound. |
| Health number Heading (30), magazine Display (44) | Intentional | Spec "HUD critical number 36-44" applied to ammo; health keeps the wireframe hierarchy. |
| Panel sizes 400x76 / 400x168, margin 32 | Technically necessary | No HUD size tokens yet; HUD scale/safe area come in v0.55. |
| Squad members as weapon icon + health (wireframe colored dots) | Intentional | Keeps the game's information (weapon or vehicle, health); green/amber dots would read as selection/focus. |
| Player's current point ringed TextPrimary (wireframe Accent ring) | Intentional | Accent is focus/primary only; contested points get the static Warning ring as on the deploy map. |
| Capture label TextPrimary, Warning for contested/losing; bar in the capturing team's color (wireframe amber) | Intentional | Same Accent rule; team color matches the game's own capture widget. |
| Bar only in Battle and Point Match; other modes keep the game's banner | Technically necessary | Skirmish/Domination/Spec Ops/Haunted banners carry mode-specific information we don't read yet. |
| Battle bleed arrow and Point Match "lead to win" bar not shown | Outstanding | Lost with the game banner; add to the bar if missed. |
| Objectives bar larger than the wireframe (64 px high, 36 px dots, 30 px scores), fixed width all match | Intentional | Nick 2026-12-08 (v0.54.4). |
| Weapon panel 320x148 (was 400x168) | Intentional | Nick 2026-12-08: unused space. |
| Interaction prompt = the game's own action prompts restyled, plus Use context prompts the game lacks (Drive / Gunner seat / Passenger seat · vehicle, Climb / Get off ladder) | Intentional | Nick 2026-12-08 asked for enter-vehicle prompts (v0.54.9); same rules as the game's Use (seat under the 3 m use ray, TryGetOnLadder). |
| Two-bind prompts on keyboard show the first key only | Outstanding | The label names both actions. |
| Hitmarker = the game's own (timing, sound, Options toggle) with four TextPrimary ticks | Intentional | Keeps the game's behavior; kill vs hit distinction not available. |
| Spec Ops objectives list is the game's own while the map is open | Outstanding | v0.55.5 panel replaces it elsewhere; v0.58 tactical map has its own list (the small minimap overlay still shows the game's). |
| Spec Ops icons are drawn diamonds (no type icons, check/cross) | Technically necessary | Placeholder until Nick's icon art; ObjType is already inferred for the type icons. |
| Tracked objective is chosen on a pause-menu OBJECTIVES page (A tracks); holding View only looks | Intentional | Nick 2026-12-08: holding View and using the D-pad with the same hand was cumbersome. Tracked row uses the HUD's orange diamond + TRACKED, not the green selection mark. |
| Spec Ops panel header "MISSION OBJECTIVES" without the map name | Outstanding | Map name not read yet. |
| No objective sounds | Outstanding | Waiting for sounds (optional, plan doc). |
| Kill feed, damage direction, vignette | Outstanding | Stock, per the wireframe notes (backlog H06). |
| Vehicles | Implemented (v0.56.0) | Vehicle panel / mounted weapon / chips / flight readouts per the VehGround/VehHeli/VehPlane/VehFallback boards. |
| No throttle readout on planes (wireframe showed one) | Technically necessary | The game keeps no throttle value: Airplane reads the stick each frame. |
| Vehicle panel second line shows speed only (wireframe: "Gunner: AI") | Intentional | Seat squares already show who is aboard; one fact per line. |
| Seat squares: free = Thumbnail fill (wireframe: outline) | Technically necessary | No outline square sprite at 14 px; same meaning. |
| No in-game reference screenshot yet | Outstanding | Capture after Nick's check. |
| HUD settings as Settings rows (Show per element; opacity/size per element under Advanced) instead of the wireframe's 3-column table | Technically necessary | SettingsPanel has one value per row. |
| Live preview is a schematic (labelled boxes), not the real HUD | Intentional | Shows placement, size, opacity and safe area while every real element would need live game state. |
| Detailed preset = Standard for now | Outstanding | Gains elements (kill feed etc.) later. |
| Wheel: no B cancel prompt (wireframe shows one) | Technically necessary | B is a gameplay button while the wheel is open; cancel = stick back to centre and release, shown in the wheel centre and the prompt bar. |
| Wheel radius 300 px at 1080p (wireframe 345 equivalent) | Intentional | Keeps the HUD corners visible; same proportions. |
| Contextual squad order adds "Defend <flag>" for your own flag | Intentional | Game-supported order (SquadOrderDefend), the same as the strategy map. |
| Marker and chevron art are generated placeholders | Outstanding | Final icon art when Nick supplies it (see Spec Ops assets list). |
| No in-game reference screenshot of wheels/markers yet | Outstanding | Capture after Nick's check. |
| Tactical map: tabs in the header tab row (wireframe: top of the left column) | Intentional | Same place as every other Kit screen. |
| Tactical map: no score pill outside Spec Ops | Intentional | The objectives bar already shows it in Battle/Point Match. |
| Tactical map: cursor brackets, rings, arrows generated in code | Technically necessary | Placeholder art, same tokens; final art when Nick supplies it. |
| Tactical map: list prompt shows the D-pad, not LS | Technically necessary | Prompts must map to a keyboard key; LS has none. LS still moves the list. |
| Tactical map: vehicles are targets only when they are ours or empty at our spawns | Intentional | Don't reveal what the stock map hides. |
| No in-game reference screenshot of the tactical map yet | Outstanding | Capture after Nick's check. |
| Tactical map list rows 72 px (board R1 ~64) | Intentional | Same height as before; keeps the KitList row component unchanged. |
| Legend entry for vehicles left out | Intentional | The map's vehicle blips are the game's own; the legend only names marks Reloaded draws. |
| Wheel descriptions above the ring use the item's existing Detail text | Intentional | No new strings per item; unusable items show their reason instead. |


## v0.59 loading and death (boards Load1Map, Load2Custom, Death1Killer, Death2NoKiller)

| Item | Classification | Note |
|---|---|---|
| Mode line has no bot count or respawn wave time (board: "60 bots · respawn waves 10 s") | Intentional | Not read reliably from the game at load time; no fabricated data. |
| Team chips show the army file name only when a team file was loaded (board: "Default army") | Intentional | The game has no army name otherwise. |
| Tip is a glyph + sentence, not glyphs inline in the text | Technically necessary | uGUI Text can't hold glyph images inline. |
| Curtain stays up after the loading scene ("Starting match", 100%) until the deploy screen | Intentional | Nick's request 2026-12-08: no game screens flashing between Start match and deploy. 15 s safety timeout for modes without a deploy screen. |
| Death card in Spec Ops moves to the vertical middle on the left | Intentional | The Spec Ops objectives panel owns the top-left corner. |
| Kill cam picture 200x200 shows the game's render as-is (no splat, no zoom animation) | Intentional | Board note: the game's own render, without the paint splat. |
| No reference screenshots yet | Outstanding | Capture after Nick's check. |


## 0.85.20.66 mission HUD polish (Nick's screenshots, 27 Dec)

| Item | Classification | Note |
|---|---|---|
| Objective rows: title, then a small detail line only when there is one; names end in an ellipsis and never wrap | Intentional | Long optional objectives wrapped over the next row. |
| No "Untracked" word on the HUD rows; the hollow marker says it. The pause page and the map legend keep the word | Intentional | Repeated on every row; it took the width the names needed. |
| While a radio line shows on the left, the Dynamic list waits as one line; a held or Expanded list shows at most 4 rows and "+N more" | Intentional | List and radio together filled the whole left side. |
| Short messages use the HUD pill, Roboto and TextPrimary | Intentional | They were yellow Arial with a shadow, outside the design system. |
| All IMGUI text uses the menus' font | Intentional | IMGUI's default is Arial. |
| No reference screenshot yet | Outstanding | Capture after Nick's check. |

## Map loading screen (Nick, 27 Dec: dark behind the text and bar, the map picture in a panel, not blown up)

| Item | Classification | Note |
|---|---|---|
| Replaces board Load1Map / Load2Custom (full-screen picture under a scrim) | Intentional | Nick's request. Page = Background, text column left, picture panel right (at most 16:9), shared band below. |
| Whole picture, at most 2 times its own size, over a dimmed blurred copy | Intentional | Many Workshop pictures are small and square with the title drawn on them. |
| Official art and a map's own loading picture may fill the panel when at most 15 % is cut | Intentional | They carry no title at the edge. |
| Team chips on Surface instead of HudBacking | Technically necessary | HudBacking disappears on the dark page. |
| No in-game screenshot yet | Outstanding | The review pictures are drawn from the same measurements, not captured. |
| Notification box drawn in IMGUI, not Kit | Technically necessary | The PDA, wheels and drone view are IMGUI and would cover a uGUI box. Same tokens and icons (0.85.20.73). |
| Notification box fill is Background, not Surface | Intentional | It also shows over menu panels, which are Surface; the darker fill and its shadow keep it apart (0.85.20.73, edge replaced by the shared depth in .74). |

## Depth and motion (approved preview, 27 Dec 2026; 0.85.20.74)

| Item | Classification | Note |
|---|---|---|
| Red screen edge on a hit left out | Intentional | The game already has its own damage effect; two would stack. |
| Title font at 120% instead of the preview's 130% | Technically necessary | Larger lines no longer fit the existing title boxes and 48 px buttons. |
| Windows only dim when Menu animations is off | Technically necessary | The blur needs the one invisible first frame of the fade. |
| Game score does not animate | Intentional | It changes every few seconds in a battle, so it would never rest. |
| No in-game screenshot yet | Outstanding | Checked with a drawing made from the real shading and shadow code, not in the game. |
