# UX-04 Loadout, spawn and presets — exit report

Status: **UX-04 CLOSED.** Nick approved every stage. The last approval, for UX-04d preset management, came 13 Dec 2026 21:02 UTC, together with his go for UX-05. **Not merged into main.** A merge needs Nick's separate approval (section 5).

## 1. Checkpoint and rollback

| | |
|---|---|
| **Stable checkpoint** | **0.84.1**: code commit `2abc6d9` on `claude/project-thread-2jbwut`. This exit report commit adds docs only. Local tag `checkpoint-0.84.1`; tag pushes are refused here, so the tag is local only |
| Test DLL Nick verified | sha1 `569cb9203abbda3dc57efbaed1e386aa82385167`, built from local `testbuild-083` `7c31b8f` (= 2jbwut + Kabar `[Fire]` logging, see 5.2). Copy: `builds/checkpoint-0.84.1/RavenfieldReloaded.dll` |
| Branch-only DLL (what a merge would ship) | sha1 `e87fcbd77dfbac785657d936f3bbb3c2dde5d7e9` (Patcher `ffb8ccb3…`), built from the branch with no `[Fire]` logging. Copy: `builds/checkpoint-0.84.1/branch-only/`. Not run in game; it differs from the tested DLL only by the logging commits |
| Rollback within UX-04 | 0.83.10 (UX-04c approved, code `135a62e`, `builds/checkpoint-0.83.10/`) → 0.82.22 (UX-04b approved, `ab3aca9`, `builds/checkpoint-0.82.22/`) |
| Rollback before UX-04 | **main `25c0d93`** = checkpoint 0.81.4 (UX-03 frontend + Arcade HUD, PR 69). Earlier: `7668f61` (0.77.4.5) |
| How to roll back | Install the DLL from the chosen `builds/checkpoint-*` folder on **both** machines and restart the game fully. The co-op version check needs the same DLL on both. Preset files and `_memory.txt` keep the same format throughout UX-04, so rolling back loses no presets. Builds before 0.82 simply ignore the `icon=` line |
| Currently installed | Laptop: 0.84.1 test DLL (verified by sha1). **Desktop: 0.83.10.** The BazziteShare mount was down, so 0.84.x never reached it. Install 0.84.1 there before co-op |

## 2. What UX-04 delivered (all approved)

| Stage | Builds | Approved | Review |
|---|---|---|---|
| UX-04a plan (D0–D6) | — | 13 Dec 00:36 UTC | `docs/UX-04_PLAN.md` |
| UX-04b deployment workspace | 0.82.0–0.82.22 | 13 Dec 13:24 UTC (ten tests passed) | `docs/UX-04_DEPLOYMENT_REVIEW.md` |
| UX-04c equipment browser | 0.83.0–0.83.10 | 13 Dec 20:03 UTC (incl. final Start behavior + two-machine co-op) | `docs/UX-04c_REVIEW.md` |
| UX-04d preset management | 0.84.0–0.84.1 | 13 Dec 21:02 UTC | `docs/UX-04d_REVIEW.md` |

**UX-04b, deployment:**
- Layout: header with score bars, a large map with a blurred backdrop, and a spawn list with per-point stills and vehicle category tiles.
- A team-colored DEPLOY button. Start deploys in one press (D4). Contested points stay deployable (D3).
- The strip holds the preset card (LB/RB cycles presets) and direct slot cards.
- A white focus ring on the deploy screen only (D2, documented deviation).
- Map zoom on RS / R3; Reloaded soldier dots; focus restores the last deployed point.

**UX-04c, equipment browser:**
- A list browser with a COLLECTION rail (All / Favorites / Recent), native game tags, and a center list with thumbnails, source and equipped state.
- Real stats with units, and slot impact.
- Filters: search, Source picker and sort.
- Contextual prompts and safe empty results.
- Pooled rows and pooled rail rows. Warm open is under 200 ms and a filter change under 100 ms (475 items).

**UX-04d, preset management:**
- A list and preview workspace with icons and compatibility.
- APPLY / EDIT / DUPLICATE / MORE.
- One save form (name, icon, availability, default) with explicit duplicate-name handling (save as / replace keeping the id).
- The partial-apply explanation.
- A / X / Y / View / B mapping.

## 3. Evidence summary

- **Automated:** `./tests/run.sh` ALL PASSED at the checkpoint. Relevant suites: Deploy 102, Equipment 69, Presets 136, UiRules 425, Kit 149.
- **In game:**
  - Nick's runs on the laptop (Proton, Windows build), with logs and `ux-journeys.txt` read directly.
  - Two-machine co-op checked at 0.83.10 (equipment selection), by Nick on 13 Dec 20:03 UTC.
- **Captures:** every stage was shot at 1920×1080 and 1280×800 with Xbox, PlayStation and keyboard glyph sets.
  - `docs/ux/UX-04/UX-04_deployment_review_0.82.22.zip`
  - `UX-04c_review_0.83.10.zip`
  - `UX-04d_review_0.84.1.zip`
- **Measured journeys** (against the 0.82.0 baseline):

  | Journey | Now | 0.82.0 baseline |
  |---|---|---|
  | Same point | 1 press (Start) | 2 |
  | Weapon change, neighbor item | 5 | 5 |
  | Preset apply, deploy strip | 1 press per LB/RB step | — |
  | Preset apply, manager (pad) | 3 + D-pad moves | View + RB + 3 + A |
  | Save preset | 3 | 3 |

  Equipment browser timings: warm open 56–154 ms, filter change 34–43 ms, cold open 1.5 s (deferred, section 6).

## 4. Acceptance criteria NOT verified (explicit)

None of these is marked passed. Each is Implemented and covered by automated tests or captures where noted, but not observed in game.

**Deployment (UX-04b):**
1. DEP-01: maps with 1, 3, 4 or 10+ real spawn points. Only 0, 2 and 6 (fixture) were seen. ListView is covered by automated tests.
2. DEP-03 / DEP-06: losing the selected point while waiting, and the focus restore after respawn. Implemented in 0.82.12, never confirmed.
3. DEP-08: EMPTY slot card and multi-slot items on the strip were not captured.
4. DEP-09: 720p, 1440p, 4K and 21:9 ultrawide were not checked (only 1920×1080 and 1280×800).
5. DEP-10: Spec Ops deploy with the briefing panel was not captured in UX-04. Other modes are Battle only.
6. VEH-02: vehicle tiles changing state live; CAM-02 / CAM-03: the still picture with the setting off, a render failure, and repeated deploy/death memory were not measured.
7. PRE-02 / PRE-03: icon persistence across a restart, and preset cycling after a team switch.

**Equipment browser (UX-04c):**

8. Pad-only search with the on-screen keyboard (no journey recorded).
9. Picking for the binocular slot in game (only the grenade slot was captured).

**Preset management (UX-04d):**

10. **Two-machine co-op on 0.84.x.** The desktop isn't installed. Preset code is local only and nothing networked changed, but no co-op session was run.
11. Controller-only save, edit and duplicate. Nick's checks were mostly mouse. The pad routes are designed and their prompts captured, not measured.
12. The army default auto-apply at the first deploy of a match (`PresetStore.Tick`): code-unchanged, not exercised.
13. Applying a partly available preset in a real match. Only the display-only fixture and the confirm dialog were shown, and the apply was refused during the tour. Covered by automated tests.
14. Deploy-strip LB/RB cycling on 0.84.x. The code wasn't touched, and it was last measured at 0.83.

**Cross-cutting:**

15. No full in-game regression pass of the UX-03 screens, the Arcade HUD / compass / HQ radio, or firing during UX-04. Each stage only smoke-tested its own area. UX-05a or a merge gate should include one.
16. Native Linux (non-Proton) runs of UX-04 builds. The laptop moved to Proton at 0.83.4. The desktop still runs native Linux and was used only for the 0.83.10 co-op check.

## 5. Merge dependencies

1. **Branch:** `claude/project-thread-2jbwut` is 47+ commits ahead of main (`25c0d93`) and fast-forwardable: main is its ancestor. About 96 files change. There is **no pull request yet**. Opening one is reversible; merging needs Nick's approval.
2. **Kabar `[Fire]` logging is in test builds only.** `testbuild-083` carries PR 67's branch commits:
   - `94f7049`: the sprint-latch change, REJECTED.
   - `1c30e46`: reverts it and adds the muzzle logging.

   Net effect: logging only. Neither commit is on 2jbwut, so a merge of 2jbwut ships **without** the `[Fire]` logging. **PR 67 must stay unmerged** (Nick). The KABAR "rocket explodes behind the muzzle" bug is still open and separate.
3. **Shader fallback stays out.** `1cf3fa8`, `fd672d2`, `f923ffa` and `102e967` (branch `claude/project-thread-6u7oxz`) were confirmed absent from 2jbwut. Native Linux Workshop shader compatibility remains **UNRESOLVED** (Proton is a workaround); it is independent of UX-04.
4. **Proton loader files are not repo code.** `winhttp.dll`, `doorstop_config.ini` and the plugin-folder `SDL2.dll` come with the updater on the `dist` branch (e72c047), not with this merge.
5. **Dist / updater.** After a merge, publish the release DLL to `dist` so `reloaded-update.sh` installs the same build on both machines (co-op version check).
6. **ravenfield-coop.** UX-04 has no code dependency on it. Its own co-op branch still has no PR (Milestone 03 paused).
7. **Local-only state that a container reset loses:**
   - The tags `checkpoint-0.83.10` and `checkpoint-0.84.1`. The commits are on origin; recreate the tags with `git tag checkpoint-0.84.1 2abc6d9`.
   - The `testbuild-083` branch. Recreate it from `dc681e4` and merge 2jbwut.
   - The `checkpoint-0.82.22` tag is already gone locally. Its commit `ab3aca9` is on origin.
8. **Before merging, suggested:** install 0.84.1 on the desktop, run one two-machine co-op match (deploy, equipment change, preset apply), and do a short regression of the UX-03 screens and HUD (criteria 10 and 15).

## 6. Deferred (agreed) and carried into later milestones

- **Content Loading & Performance backlog:** equipment browser cold open (1.5 s for 475 items), row prewarming while on deploy, pool memory (about 50 MB upper bound).
- Setting label "Live spawn camera" should read "Spawn point picture" (UX-04b limitation 1).
- Soldier dots and hidden vanilla blips also apply on the minimap and tactical map. Review this in UX-05 (tactical map).
- UX-05 asks for a View tap/hold consolidation (tap = tactical map, hold = deployment). The UX-04 rule "View on Deployment opens the preset manager" must be preserved there.
