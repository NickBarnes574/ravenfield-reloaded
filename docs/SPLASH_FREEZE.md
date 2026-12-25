# Splash freeze
Status 25 Dec: trigger found with 0.85.20.26, fix in 0.85.20.27 verified in game by the check run. Starting UnityExplorer with F7 is **untested**.

**Seen:** 3 of 12 benchmark launches (0.85.20.23, .24, .25) stopped for good about 10 s after Reloaded started. No error is logged and no timed method is running. In all three the same things had just happened:
1. The profiler had patched RavenM's methods while the game was running (benchmark launches only).
2. UnityExplorer had finished creating its windows.
3. A frame of about 0.15 s followed. The menu preload had not started yet.

**Not known:** whether a normal launch can freeze. Point 1 does not happen there.

**Test:** `reloaded-bench.py --freeze`, 30 short launches without mods, about 25 minutes, in turn:

| Kind | What differs |
|---|---|
| normal | same as the earlier benchmark launches |
| no-explorer | UnityExplorer's DLL is renamed for the launch and put back afterwards |
| no-probes | nothing is patched for timing, close to a normal launch |

If a kind really freezes 1 time in 4, ten launches without a freeze would happen by luck about 6% of the time.

**For each freeze it saves:** the step of Unity's frame that was running (`perf-*-freeze.txt`), what every thread of the game was doing (`freeze-*/threads.csv`), and Unity's and BepInEx's logs. The script then closes the game and goes on.

## Result of the test, 25 Dec 13:30-13:54 UTC (0.85.20.26)
| Kind | Froze for good | Longest single frame in the others |
|---|---|---|
| normal (UnityExplorer and profiler) | **4 of 10** | 2.0 to 2.1 s |
| no-explorer | 0 of 10 | 1.3 to 1.5 s |
| no-probes (close to everyday) | 0 of 10 | **8.3 to 8.6 s, every time** |

**Two different problems, both started by UnityExplorer building its windows about a second after the start.**

1. **Everyday launches: the splash stands still for about 8.4 s, then goes on.** UnityExplorer loads a bundle on the main thread. Unity first finishes all background loading, which at that moment is the whole menu scene (Reloaded's menu preload). Verified: the 8.4 s frame begins about half a second after the preload starts and ends with the preload at 90%, and UniverseLib's code loads its bundle at that point.
2. **Benchmark launches: a freeze for good, 7 of 22 so far.** The profiler delays the frames, so UnityExplorer comes before the preload. All 4 recorded freezes stopped at the same place, frame 7, in `TimeUpdate.WaitForLastPresentationAndUpdateTime`: Unity waits for the previous picture to reach the screen. All threads of the game are idle and the thread that hands pictures to the display (`dxvk-submit`) is waiting for an answer. So the picture got stuck between Proton's graphics layer and the desktop. Why is not known; it only happened with UnityExplorer and the profiler together.

## Fix (0.85.20.27)
UnityExplorer no longer starts by itself. It waits until F7 (its own key) is pressed after the mods have loaded; press F7 again to open it. The tool and its settings are not changed. Nothing changes for players without it.

The second problem's root cause, in the graphics layer or desktop, is outside the mod. The fix removes what triggered it here.

**Check:** `reloaded-bench.py --freeze-check`, 12 short launches, about 10 minutes: ten of the kind that froze and two of the everyday kind. At the old rate (7 of 22), ten launches without a freeze would happen by luck about 2% of the time.

## Result of the check, 25 Dec 14:32-14:41 UTC (0.85.20.27)
| Kind | Froze for good | Longest single frame | Start to Home without mods |
|---|---|---|---|
| normal, before / after | 4 of 10 / **0 of 10** | 2.1 s / 1.4 s | 34 s / 32 s |
| no-probes (everyday), before / after | 0 of 10 / 0 of 2 | 8.6 s / **1.4 s** | 30 s / 27 s |

The remaining 1.4 s pause is the menu scene becoming active.
