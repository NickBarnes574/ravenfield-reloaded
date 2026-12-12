# UX-03c review: Map Browser and Saved Map Lists

Build under review: **0.79.1** (branch `claude/project-thread-1hxc7s`, a64fa14; dll sha1 12f3c9d9; dist 9ae5249).
It includes 0.79.0.1 (AAR underwater tint) and 0.79.0.2 (deploy cover / Start pause), both manually verified by Nick on 12 Dec.
Status: **STOPPED for Nick's review.** No Stage D, no merge, no UX-04.

## 1. Scope delivered (0.79.0, fixes in 0.79.1)

| Area | What | Status |
|---|---|---|
| Shared map browser | One screen, three callers: Select Battlefield (standalone), Replace Map (entry), Add Maps to Rotation (batch) | Manually verified (viewed, both resolutions) |
| Batch add | A marks; ADD SELECTED (N) commits only marked maps in mark order; disabled with a reason when nothing is marked; B with marks asks first | Manually verified (marks, count, discard prompt) |
| Map details | Picture, name, source, label/value fact rows, focus note (Current selection / Marked / Not marked) | Fact rows clipped on 0.79.0, **fixed 0.79.1, verified in 0.79.1 shots** |
| Map cards | Title-case names, metadata line, no GND/AIR tags | Manually verified (viewed) |
| Saved Map Lists screen | Load copy (dirty confirm), Save as new (refuses taken names), Update existing (source list only), Rename, Delete (confirm); X delete / Y rename on rows | See section 3 |
| Safe writes | Temp file + move; rename never overwrites another list and deletes the old file last; unknown lines kept | Automated-test verified (MapListTests 53 on a temp folder) |
| Pilot refinements | Centered icon+label buttons, Rotation details as fact rows with only the mode's rules, prominent launch reason, battlefield metadata line, team colors | Manually verified (viewed) |
| Capture tour (temporary) | Shift+F6 on Match/Rotation/Armies: every UX-03 screen + F9 gallery at each `Debug.ReviewResolutions`, then restores resolution, screen and rotation | Manually verified (50 shots, 23:07 run, resolution restored) |

## 2. Evidence

- Shots: `docs/ux/UX-03/shots/0.79.1-1920x1080/` and `0.79.1-1280x800/` (project folder; full set of 50 on the laptop under `BepInEx/ux03a-shots/0.79.1/`).
- 0.79.0.2 shots (before the fact-row fix): laptop `BepInEx/ux03a-shots/0.79.0.2/`.
- Log (0.79.1 session): no Reloaded errors or exceptions; `[ReviewShots] done: 50 shots`.

## 3. Saved-list actions (journey log, 0.79.1 session, 23:05 local)

| Action | Result |
|---|---|
| Rename (Y on the row, keyboard F) | Map list 1 renamed to Map list 2 |
| Load copy | Rotation became 3 matches; survived leaving to the menu and back |
| Delete, Cancel | Nothing deleted |
| Update existing, confirm | Map list 2 updated from the working rotation |
| Delete, confirm | Map list 2 deleted; screen shows the empty state |
| Save as new | **Not exercised** (no name box opened) |

Nick's original `Map list 1.txt` is backed up at `BepInEx/Reloaded/MapLists-backup-before-0.79.0/` on the laptop and in the project `backups/maplists-before-0.79.0/`.

## 4. Deviations (for approval)

1. Batch add commits in **mark order**, not grid order.
2. Random in single pick only **focuses** the map (A still chooses); in batch it marks it.
3. At 1280x800 the browser keeps the side details panel (logical width 1728 at match-height scaling).
4. Save as new **refuses** a taken name and reopens the name box (no overwrite path; Update existing is the only overwrite, and only for the source list).
5. Capture tour is developer-only and temporary; remove after UX-03e.

## 5. Known limitations / outstanding

- Save as new not yet tried in game.
- Saved Map Lists with no lists: right panel is blank (no hint), and the disabled LOAD COPY uses the Kit disabled primary style (low contrast by design).
- Co-op rotation stays out of scope (Start Rotation disabled in co-op).
