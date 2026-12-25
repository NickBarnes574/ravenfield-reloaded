# PERF-01b: unpack several mods at once (0.85.20.25)
Status: Implemented, Built, pure rules Automated-test verified (LoadAhead 238/238). Loading and identical content verified in game by the 25 Dec benchmark. A match, a content reload and co-op are **untested**.

**What changes.** While the game loads custom content, up to 4 files are unpacked at once (fewer on small processors) and at most 8 files, or 400 MB of Workshop files (less with little memory), wait opened. The game's own loader then takes them one by one in its own order, loads one file's assets at a time and registers them itself.

**Off switch.** Settings, Support & Troubleshooting, STARTUP, "Faster mod loading" (`Interface.FasterModLoading`, on by default). Used at the next launch or content reload.

**When the game's own loading is used instead**
- One file: not opened yet, header not readable, opening it early failed, or it contains the same inner file as another active mod.
- The whole load: switched off, the game's loader changed after an update, strict version filter on, a real bundle with an unreadable file list, or the previous load never finished (crash, freeze or force close). The last one lasts one launch.

**Measure it.** Close the game, then:

    python3 ~/.steam/debian-installation/steamapps/common/Ravenfield/BepInEx/Reloaded/perf/reloaded-bench.py --compare

Four launches, about 9 minutes: the game's own loading and faster loading, each once cold and once warm. At the end it prints both times and whether every launch loaded identical content: files, Lua scripts per file, weapons, vehicles, turrets, skins, mutators and RavenM's co-op tags, in order.

**Not covered by the benchmark:** a match with modded weapons and vehicles, a content reload from the Mods screen, and co-op.

## Result, 25 Dec 13:00-13:12 UTC (laptop, 53 mods, 67 files, 1.0 GB, one launch each)
| Launch | Loading | Mods | Start to Home | Processor time | Peak Unity memory |
|---|---|---|---|---|---|
| cold | the game's own | 111.1 s | 145.6 s | 301 s | 4.37 GB |
| cold | faster | 64.3 s | 100.2 s | 269 s | 4.38 GB |
| warm | faster | 64.0 s | 99.5 s | 269 s | 4.38 GB |
| warm | the game's own | 110.9 s | 146.2 s | 300 s | 4.37 GB |

- Mod loading takes 42% less time and the whole start 46 s less. The estimate was 62 to 69 s.
- The content lists of all four launches are the same, byte for byte: 67 files with their scripts, 283 weapons, 259 vehicle entries, 18 turret entries, 12 skins, 15 mutators and 528 co-op tags.
- All 67 files were opened ahead and taken in order. No timeouts, no content problems. At most 316 MB of Workshop files waited opened.
- Asset loading is now the limit: 52 s of the 64 s.
- A fifth launch (the first try at "warm, faster") froze on the splash and was closed and repeated by the script. See below: it stopped before mod loading begins.

## The splash freeze: 3 of 12 benchmark launches so far
All three stopped at the same point: about 10 s after Reloaded started, in the first frames after UnityExplorer finished creating its windows, and before Reloaded's menu preload started. Mod loading starts about 11 s later, so PERF-01b did not run yet in the frozen launch. The cause is not known. UnityExplorer is a suspect because of the timing only.
