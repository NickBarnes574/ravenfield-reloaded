# Architecture


The consolidation work already gives this milestone most of its foundation. One new piece is needed: an in-game HUD kit beside the menu Kit. Everything else is extended, not rewritten.

**Already in place, reused as is:**

- **Menu Kit:** KitScreen stack, KitList, SettingsPanel, MapGrid, ActionMenu, RenameBox (on-screen keyboard), header tabs and prompt bar.
- **Settings registry:** one definition per setting, used from the frontend and pause. Every new HUD option is a registry entry, not a new screen.
- **Input:** UiInput (last device, key injection), UiRules (prompt order and key names), the controller spec, and MenuNav spatial focus.
- **Pure models with tests:** PauseModel, MapListModel, LoadoutRules and the rest. New screens follow the same split: a pure model with tests, plus a thin Unity view.

**Extended (shared presentation services):**

- **Theme tokens.** Today Theme.cs holds colors. It gains a type scale, spacing, status colors (good, warning, critical) and team colors. A `ThemeGui` helper hands the same tokens to IMGUI code, so wheels, reticles and markers stop carrying their own colors.
- **Icons.** One icon set for objectives, soldiers, vehicle classes, squad orders and team ownership. Each icon is one embedded PNG, usable as a Sprite (uGUI) and a Texture2D (IMGUI). Deploy, HUD, markers and the tactical map all draw from it.
- **Glyphs.** No change: the Xbox/PS art already works for both.
- **UI scale and safe area.** Two registry settings, read by the menu Kit (CanvasScaler) and the HUD kit alike.
- **Game adapters.** Small readers that turn game state into plain fact structs, as PauseMenu's ReadFacts already does: MatchFacts, PlayerFacts, VehicleFacts, SpawnFacts. Views read facts and never touch game objects, which keeps the models testable.

**New: the in-game HUD kit.** One uGUI canvas ("RF Hud") that sits under the Kit screens.

- **Elements.** Each element (health, ammo, objectives and so on) has a screen anchor, plus visibility, opacity and scale from the registry.
- **Updates.** Elements refresh their text only when a value changes, at a fixed rate (10 Hz for most).
- **Widgets.** A few shared ones: StatusPanel, Bar, Counter, Pill, PromptChip.
- **Replacing stock HUD.** The game's IngameUI can hide its 12 elements one at a time (HideElement), so we replace stock parts one by one. Turning ours off brings the stock ones back.

**IMGUI decision.** The new HUD panels use uGUI, not IMGUI. The reasons:

- IMGUI lays out every frame and allocates.
- uGUI scales with the CanvasScaler, fades with a CanvasGroup, and costs nothing when values don't change.

Reticles, markers and the radial wheels stay IMGUI, because they draw shapes at world positions every frame. They adopt Theme tokens and icons through ThemeGui in v0.50. Moving the wheels to uGUI is decided in v0.50 after a performance check, not assumed.

**What we avoid:** a generic widget framework, data binding, or a layout engine. Each new component gets built when a release needs it, and is promoted to the kit only once two screens use it.

