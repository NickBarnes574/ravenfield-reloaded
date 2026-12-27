# PERF-01 baseline (25 Dec 2026)

Three launches with Nick's own mods (53 mods, 67 files, 1.0 GB) on the laptop (i5-1240P, Proton, plugged in, window focused), Reloaded 0.85.20.22.
Raw files: `ravenfield-mod/runs/perf01a-20261225/` in the project files. Every file has a complete row in all three runs.

## Where the time goes (measured)
| Part | Cold | Warm | Warm |
|---|---|---|---|
| Game process to Reloaded starting | 12.2 s | 12.4 s | 12.5 s |
| Splash and menu scene | 20.2 s | 20.6 s | 20.7 s |
| **Mod content** | **110.5 s** | **109.0 s** | **109.4 s** |
| Content done to Home usable | 1.0 s | 0.9 s | 0.9 s |
| **Total** | **143.9 s** | **142.9 s** | **143.5 s** |

Inside the content load (warm runs):
- **Opening and unpacking files: 108 s, and that slot is busy 99% of the time.** The game does it one file at a time. 63 of 67 files are LZMA and unpack to 3.3 GB in total; the 10 slowest take 51 s. The 4 uncompressed files open in about 0.1 s or less each.
- Loading assets: 51 s, overlapping the opening of later files. Two files (ebic spec oops project, inss fire support) take 8 s each.
- Registering content in the game: 1.7 s, of which RavenM's tagging is 1.0 s.
- Finding mods, icons and the Steam query: about 0.4 s.
- Disk: no visible difference between cold and warm. The script asked Linux to drop its cached copies; nothing confirms how much was dropped.
- Peak Unity memory: 4.4 GB of 31 GB. CPU: 2.2 of 16 threads busy on average.
- Profiler cost: not visible. The last launch without it (25 Dec 02:57 UTC) took 109.7 s.

## Opening several files at once (measured)
| Files at a time | All 67 files | Processor time |
|---|---|---|
| 1 | 104.4 s | 186 s |
| 2 | 52.6 s | 147 s |
| 4 | 28.2 s | 135 s |

Every file opened in all three passes. (`open-passes.csv` says 67 failed: that was a counting mistake, fixed in 0.85.20.23. The per-file rows are right.)
The game was closed from its Quit menu during the next pass. The missing parts were measured later, below.

## Opening several files and loading their assets (measured, 0.85.20.24, one pass each)
Asset loads one at a time, as the game must. All 67 files opened and loaded in every pass.

| Source | Files open at once | Loader settings | All 67 files | Asset loads alone |
|---|---|---|---|---|
| Workshop files | 1 | game's | 155.4 s | 50.5 s |
| Workshop files | 4 | game's | 60.4 s | 50.6 s |
| Workshop files | 4 | fast | 55.7 s | 47.5 s |
| Workshop files | 8 | fast | 49.4 s | 48.0 s |
| LZ4 copies | 1 | game's | 53.0 s | 50.6 s |
| LZ4 copies | 4 | fast | 46.9 s | 46.0 s |

- The first row is slower than the game's own 109 s because it does not load one file while opening the next.
- "Fast" = loading priority High, 8 ms upload slice, 64 MB upload buffer (game: BelowNormal, 2 ms, 4 MB). It saved about 3 to 5 s.
- Making the LZ4 copies took 105 s and 1.5 GB (the Workshop files are 1.0 GB). They were deleted afterwards.
- Asset loading takes 46 to 51 s whatever the source, so it is the floor for any fix that keeps one asset load at a time.
- These passes do not register content and load assets in whatever order files finish opening.

## What it means for the real loader (estimates)
In all three load runs the game loaded and registered files in exactly the same order, largest first. That order has to stay (feasibility report, section 2), so a file that opens slowly holds up the ones behind it. A model with the measured times, that fixed order and registering, which matches the measured x4 and x8 passes within 5 s when run without the fixed order:

| Change | Mod loading | Start to Home |
|---|---|---|
| Today (measured) | 109 s | 143 s |
| PERF-01b: several files at once, same order | 62 to 69 s | about 100 s |
| PERF-01b plus LZ4 cache | about 55 s | about 90 s |

**Recommendation: PERF-01b first, without a cache.** It gives most of the gain and needs no disk space, first-time conversion or cache invalidation. The cache would add roughly 10 s and can be decided after 01b has been measured in the game.

## Freezes on the splash: 2 of 7 benchmark launches
25 Dec 11:58 UTC (0.85.20.23) and 12:36 UTC (0.85.20.24) both stopped about 9 s after Reloaded started, before the menu scene began to load. The second was closed and retried by the script, and the retry finished normally.
- The freeze record says no timed method was running, so the game was not inside Reloaded's or RavenM's timed update methods. Other threads still ran.
- Nothing is logged at that moment. The bundle test had not started in either case.
- Not known: whether it needs the profiler, or can happen in a normal launch too. Nick has not reported one from normal launches.

## Still open
- On 17 Dec the same content took 63 s. The cause of the difference is not known. This processor mixes fast and slow cores, so where Linux places the unpacking thread is one candidate.
- The sets of 0, 25, 75 and all mods have not been run as load runs.
