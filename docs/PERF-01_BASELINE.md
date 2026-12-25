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
The game was closed from its Quit menu during the next pass, so the rest is missing: a repeat, assets loaded without other work alongside, and LZ4 copies.

## What it means (estimates)
A simple model of the loader, fed with these per-file times, gives 110 s for today's behavior against 109 s measured. With the same model:

| Change | Content load | Assumes |
|---|---|---|
| Today | 109 s | measured |
| Open 4 at a time | about 69 s | asset loads as slow as today |
| Opening nearly free (LZ4 cache) | about 55 s | same |

- Once files open in parallel, loading assets one at a time (51 s) is the next limit. It must stay one at a time (feasibility report, section 2), so it has to get faster, not wider.
- Whether it can is unknown. Unity's loader is held to a time slice per frame at the current priority; giving it more is cheap to try.

## Still open
- The bundle test in 0.85.20.24 measures the open points: opening 1, 4 and 8 at a time with asset loads one at a time, more loader time per frame, and LZ4 copies.
- On 17 Dec the same content took 63 s. The cause of the difference is not known. This processor mixes fast and slow cores, so where Linux places the unpacking thread is one candidate.
- The sets of 0, 25, 75 and all mods have not been run as load runs.

## Second bundle test, 25 Dec 11:58 UTC (0.85.20.23): froze, no results
The game stopped 9 to 10 seconds after Reloaded started, on the splash, before the menu scene began to load and before any bundle test code ran. The four launches before it passed the same point. No error was logged, and the logs do not show what it was doing. The part of 0.85.20.23 that differs from 0.85.20.22 had not run yet, so this can be a rare freeze of the profiler, of another plugin or of the game under Proton; one case cannot tell.
0.85.20.24 writes `perf-*-freeze.txt` when no frame runs for 15 seconds, the script closes a frozen game after 90 seconds and retries once.
