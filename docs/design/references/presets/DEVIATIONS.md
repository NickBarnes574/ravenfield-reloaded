# Loadout presets vs the approved wireframes (v0.50)

References: the "Loadouts", "LoadoutSave" and "LoadoutConfirm" boards on the in-game wireframes canvas (planned
as v0.46, now release v0.50). No in-game screenshot yet; add `presets-16x9-v0.50.png` once Nick approves one.

| Item | Wireframe | v0.50.0 | Classification |
|---|---|---|---|
| Layout | Modal over deploy, preset list left, slot-by-slot preview right | Same | Matches |
| Filters | ALL PRESETS / COMPATIBLE / THIS ARMY on LB/RB | Same, tabs top right with LB RB glyphs | Matches |
| Save row | "+ Save current loadout" (View) | First row of the list, A saves; View is More on a preset | Intentional (View already means More on presets; the row is one press away) |
| States | OK / equipped / restricted / missing / default / in use, icon + word | Slot states ✓ OK, ✓ Equipped, – Empty, ! Restricted, ✕ Missing, Not saved; list summary says Default, In use, Compatible or "N unavailable" | Matches |
| In use | Highlighted row | Selected state (green fill, outline, check) | Intentional (spec 6.1.1) |
| Save modal | Name field + closed Optional section (association, default), Start saves | Name keyboard (Start saves), then an optional menu: all armies (default), only this army, this army's default | Technically necessary (RenameBox is the shared text entry; the optional choices follow it as an ActionMenu) |
| Confirm | APPLY "X"?, unavailable items with what is kept, A apply N available / Y edit first / B cancel | Same text in an ActionMenu; options are buttons (A on the focused one) | Intentional (shared ActionMenu) |
| Edit (Y) | Edit preset slots | v0.50.1: EDIT PRESET modal (name + slot rows); A opens the equipment browser for the slot, X empties it, Start saves, B asks before discarding. Weapons the army doesn't allow are pickable with a note (presets can be for other armies). Replace with current loadout stays in More | Matches |
| Army not found | Marked when a team is renamed or its file deleted | Shows the saved army label; not checked against installed team files | Outstanding |
