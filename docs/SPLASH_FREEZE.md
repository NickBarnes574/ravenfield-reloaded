# Splash freeze
Status 25 Dec: cause not known. Test build 0.85.20.26 Implemented, Built; script checked with a stand-in game; **untested in game**.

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
