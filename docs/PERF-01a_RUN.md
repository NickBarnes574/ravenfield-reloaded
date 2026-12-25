# PERF-01a: measuring Workshop loading

Status: Implemented, built, automated-test verified (models), script tested against a stand-in game. Not yet run in the real game.
Loading itself is unchanged. With `[Debug] PerfTrace` off and no benchmark order waiting, nothing is patched.

## Run it
1. Close Ravenfield, plug the laptop in and leave Steam open.
2. In a terminal:
   `python3 ~/.steam/debian-installation/steamapps/common/Ravenfield/BepInEx/Reloaded/perf/reloaded-bench.py --quick`
3. Leave the laptop alone. The game opens and closes by itself; Ctrl+C stops at any time.
   If the game freezes, the script closes it after 90 seconds and tries that launch once more.

`--quick` is 4 launches: your own mods once cold and twice warm, then the bundle test. Without it there are 21:
no mods, 25, your own, 75 and all installed, each 1 cold and 3 warm, then the bundle test.

## What is written (`BepInEx/Reloaded/perf/`)
| File | Content |
|---|---|
| `runs.csv` | one line per launch: start to Home, content load, how busy both loading slots were, stalls, CPU, memory |
| `perf-*-files.csv` | one line per content file: waiting, opening, waiting, loading, registering, compression |
| `perf-*-samples.csv` | CPU, memory, frames and window focus once a second |
| `perf-*-open.csv`, `open-tests.csv` | bundle test, per file and per pass |
| `conditions.csv` | power profile, mains, temperature, load and free memory before each launch |
| `sets/` | which mods each set held |

## Limits
- End times are when the game noticed, once a frame (33 ms at the loading frame cap), not when Unity's thread finished.
- Drop runs with unfocused samples or 1 fps frames: a covered or blanked window slows loading.
- LZ4 files are unpacked while assets are read, not while opening, so every bundle pass also loads the main asset, one at a time (an addition to the plan in PERF-01_FEASIBILITY.md section 3). The opening-only passes ran on 25 Dec with 0.85.20.22.
- Adding, updating or removing one mod is not a separate case yet: today every launch loads everything again. It matters once there is a cache.
- "Cold" drops the Workshop and game files from Linux's file cache. The drive's own cache is not controlled.
