# PERF-01b: unpack several mods at once (0.85.20.25)
Status: Implemented, Built, pure rules Automated-test verified (LoadAhead 238/238). **Untested in game.**

**What changes.** While the game loads custom content, up to 4 files are unpacked at once (fewer on small processors) and at most 8 files, or 400 MB of Workshop files (less with little memory), wait opened. The game's own loader then takes them one by one in its own order, loads one file's assets at a time and registers them itself.

**Off switch.** Settings, Support & Troubleshooting, STARTUP, "Faster mod loading" (`Interface.FasterModLoading`, on by default). Used at the next launch or content reload.

**When the game's own loading is used instead**
- One file: not opened yet, header not readable, opening it early failed, or it contains the same inner file as another active mod.
- The whole load: switched off, the game's loader changed after an update, strict version filter on, a real bundle with an unreadable file list, or the previous load never finished (crash, freeze or force close). The last one lasts one launch.

**Measure it.** Close the game, then:

    python3 ~/.steam/debian-installation/steamapps/common/Ravenfield/BepInEx/Reloaded/perf/reloaded-bench.py --compare

Four launches, about 9 minutes: the game's own loading and faster loading, each once cold and once warm. At the end it prints both times and whether every launch loaded identical content: files, Lua scripts per file, weapons, vehicles, turrets, skins, mutators and RavenM's co-op tags, in order.

**Not covered by the benchmark:** a match with modded weapons and vehicles, a content reload from the Mods screen, and co-op.
