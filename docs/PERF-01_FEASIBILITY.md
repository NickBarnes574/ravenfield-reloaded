# PERF-01: Workshop content loading, feasibility

25 December 2026. Audit only: no loader code, setting or Workshop file was changed.
Audited: game EA41 (`Assembly-CSharp.dll` 51afcbb6, Unity 2020.3.49f1, Mono), Reloaded 0.85.20.21 (02280e5), RavenM fork f85faf8.

Labels used throughout:
**[V]** verified in code, logs or a measurement. **[I]** inferred from that evidence. **[S]** suspected, needs the baseline.

## Summary

- Your last two launches loaded **67 content files (1.0 GB) in 63 s (17 Dec) and 110 s (25 Dec)** on the laptop under Proton. [V] The older 18-24 s baselines were 26 files, 342 MB, on native Linux.
- The time is mostly waiting for files to be opened and unpacked **one at a time**, not game or Reloaded code. In the December runs, timed main-thread work was 1.2 s of 17.8 s (7%). [V]
- **22 of the 23 bundles I sampled are LZMA**, the slow format that must be unpacked in full on every launch. The other one is uncompressed. [V]
- Two fixes target that directly: opening several bundles at once, and keeping an LZ4 copy. Neither has been tried in the game, and the real gain depends on how long the asset-load step takes, which nobody has measured.
- Loading in the background while Home is usable is feasible. Loading each mod only when it is needed is not, short of rewriting how the game holds content.
- **Recommended next step: PERF-01a, a measurement-only build.** It changes no loading behavior and decides which fix is worth building.

## 1. Existing loading pipeline

### Sequence [V]

| Step | Where | Runs on | Notes |
|---|---|---|---|
| 1. Splash, menu scene preload | `GotoMenu`, Reloaded `MenuPreload` | async | Preload ready after 4.2 s (17 Dec) and 8.9 s (25 Dec) |
| 2. Discovery | `ModManager.OnGameManagerStart` > `ReloadMods` > `SetupModInformationList` | main thread, one frame | Staging folder, then `SteamworksWrapper.FetchSubscribedItems`; one `ModInformation` + `FolderModContent.Scan` per item, **disabled mods included**. 65 ms in December |
| 3. Mod icons | `ModInformation.TryLoadContent` > `ModManager.LoadTextureFileRoutine` | web request + main thread | One full-size `icon.png` per installed mod, all started in the same frame, disabled mods included. Not cached |
| 4. Titles, tags | `QueryWorkshopItemInformation` > `OnItemInfoQueryDone` | Steam callback | Not cached; titles show as "Workshop Item #..." until Steam answers |
| 5. Content load starts | `ReloadModContent` > `LoadAllModContent(nWorkers)` | coroutine | Active mods' `.rfc` files, largest first; workers = CPU count clamped to 1-4 |
| 6. Open bundle | `LoadModWorker.LoadContentFileAsync` > `AssetBundle.LoadFromFileAsync` | Unity background | Gate: `RequestDiskRead`, **one at a time** |
| 7. Load assets | `bundle.LoadAssetAsync<GameObject>(first asset)` | Unity background + main-thread integration | Gate: `RequestBundleLoad`, **one at a time**. Pulls in everything the root prefab references |
| 8. Script attribution | `RequestBundleLoad`, `ReleaseBundleLoadAndAssignRSBundleID` | main thread | `FindObjectsOfTypeAll<TextAsset>` before and after; new ones belong to this bundle |
| 9. Compatibility and registration | `OnWorkerContentObjectReady` > `LoadModContentFromObject` | main thread | See below |
| 10. Unload container | `bundle.Unload(false)` | main thread | Assets stay in memory |
| 11. Finish | `FinalizeLoadedModContent` | main thread | Hashes, sort, `contentHasFinishedLoading`, `OnAllContentLoaded`, `SetupLoadedMaps`; about 14 ms in December |

Maps (`.rfl`) are only listed at startup. Their bundle opens at match start (`LoadingScreen.LoadAssetBundleLevelCoroutine`), so they do not add bundle-loading time to startup. `.rfld` maps are not bundles (the one I checked is JSON).

"4 worker threads" in the game's log is misleading: they are four coroutines sharing one open slot and one load slot. [V]

### Compatibility processing inside step 9 [V]

- `ModContextPrefabVisitor`: tells components which mod they came from.
- `PrefabSanitizer`: removes components that are not on the game's allow list. **This is a safety check and should not be skipped.**
- `FixBundleShaders`: runs for every bundle on native Linux and Mac. On the Windows build (your Proton setup) it runs only when the bundle's Unity major version is not 2020. In the sample that is 3 of 23 bundles (Unity 5.6 and 2017).
- `PreprocessWeaponEntryPrefab`, `GameManager.SetupVehiclePrefab`, `RetargetSkin.Retarget`, mutator setup, and optional `.patch` animation data (`PatchData.Deserialize`).

### Existing Reloaded and RavenM code on this path [V]

| Code | Effect |
|---|---|
| `Startup` / `StartupPatches` | Progress screen. Reads loader state only |
| `PerfFixes` | 30 fps cap while loading (19.1 s vs 20.0 s at 60 fps and 24.1 s uncapped in December), lighter menu scans |
| `MenuPreload` | Menu scene loads behind the splash |
| `PerfTrace` | Off by default. Already times stages, stalls, GC and named methods |
| RavenM `ModdedPrefabTagPatch` | Postfix on `LoadModContentFromObject`: three `FindObjectsOfTypeAll` searches per file, 6-7 ms each file in December |
| RavenM `ActiveModsPatch`, `AfterModsLoadedPatch` | Swap in the host's mod list; sort skins, vehicles and mutators after loading |

### Patch points

| Target | Use | Risk |
|---|---|---|
| `LoadModWorker.LoadContentFileAsync` (iterator `MoveNext`) | Timestamps per state; swap the path given to `LoadFromFileAsync` | Medium: transpiler on a compiler-generated method |
| `LoadModWorker.state`, `EndJob`, `OnAsyncWorkerJobDone` | Per-file timing | Low |
| `ModManager.RequestDiskRead` / `ReleaseDiskRead` | Number of bundles opened at once (`workerIsReadingDisk` is a bool) | Medium: static methods polled every frame |
| `ModManager.RequestBundleLoad` | **Leave alone**, see section 7 | High |
| `ModManager.FinalizeLoadedModContent`, `contentHasFinishedLoading` | "Ready" signals | Low to read, high to fake |
| `MainMenu.OpenPageIndex`, `GoBack`, `Update` | The game's block on leaving the title page during loading | Medium |
| `ModManager.LoadTextureFile`, `OnItemInfoQueryDone` | Icon and title cache | Low |

A prefix on `AssetBundle.LoadFromFileAsync` itself is possible but affects every caller, and small wrappers can be inlined. Prefer the worker.

## 2. Bottlenecks

### Verified

1. **Bundles open one at a time.** Four workers cannot help while one holds the open slot.
2. **LZMA dominates the sample.** 23 bundles, 261 MB: 22 LZMA, 1 uncompressed (Vanilla+ base vehicles, 95 MB). Unity's manual says LZMA bundles must be decompressed before loading, and that `LoadFromFileAsync` always puts them in the in-memory cache; LZ4 and uncompressed bundles are read directly from disk.
3. **The asset-load slot was rarely contended.** With 26 files, workers asked for it 54 times: 26 grants and 28 refusals, over 512 frames. A bundle that was open almost never had to wait.
4. **Timed main-thread work is small.** 1.2 s of 17.8 s, of which registering content 0.52 s (RavenM's searches included, 0.17 s), Reloaded's per-frame work 0.37 s, script attribution about 0.05 s.
5. **Memory is large.** 4.35 GB allocated after loading 67 files. RavenM's notes record that each content reload adds gigabytes.

### Strongly suggested, not proven

6. **Opening and unpacking is the critical path.** [I] After the first file (which I take to be the 95 MB uncompressed Vanilla+ pack), the December files averaged about 16 MB/s of file size. Applying that to today's set (about 905 MB of LZMA if the unsampled files match) predicts about 59 s; the 17 Dec run took 63 s. One caveat: Unity may run opens and asset loads on the same internal thread, in which case part of that time is really asset loading.
7. **The 25 Dec run was slow for a reason other than mods.** [I] The same 67 files took 1.7x longer, and the unrelated menu preload also took twice as long (8.9 s vs 4.2 s). Power mode, heat, background activity or a cold disk cache would all fit. The logs cannot say which.

### Suspected

8. Decoding about 100 full-size icons right as the menu opens. December showed 601, 326 and 193 ms frames there, but the cause is not separated from the menu scene itself.
9. RavenM's searches getting slower with more objects: about 159,000 objects are loaded now. Likely around a second in total, not tens.
10. Main-thread integration limits (`backgroundLoadingPriority` BelowNormal, 30 fps cap). Raising the priority made no difference on native Linux because Unity refused the value there. **That has not been retested on the Windows build.**

### Unpacking test (cloud container, one 2.3 GHz Xeon core, not your laptop)

22 LZMA bundles, 166 MB on disk, 601 MB unpacked:

| | Time | Size on disk |
|---|---|---|
| LZMA unpack, 1 at a time | 5.6 s | 166 MB |
| LZMA unpack, 2 at a time | 3.0 s | |
| LZMA unpack, 4 at a time | 1.5 s | |
| LZ4 unpack | under 0.2 s | 282 MB (1.7x) |
| LZ4 high compression | similar | 237 MB (1.4x) |

This shows the format's cost and that it scales across cores. It does not show that Unity's loader scales the same way.

## 3. Proposed instrumentation (PERF-01a)

Extends `PerfTrace`; still off by default, one log per launch plus a CSV with one row per file.

| You asked for | How |
|---|---|
| Total startup, frontend usable, match launchable | Marks at process start, plugin load, splash end, content start and end, first Home frame that accepts input, first moment START works |
| Time per stage | Existing stages plus discovery, icons, Steam query, finalize |
| Per mod and per bundle | Timestamp each `LoadModWorker.state` change: wait to open, open, wait to load, load, register |
| Compression formats | Read each file's `UnityFS` header (about 100 bytes) on a worker thread |
| CPU and memory | `Process.TotalProcessorTime`, `Profiler.GetTotalAllocatedMemoryLong`, `GC.GetTotalMemory`, sampled once a second |
| Main-thread stalls | Already there (frames over 50 ms, with cause) |
| Registration time | Split into sanitize, shader fix, weapon, vehicle, skin and mutator setup, RavenM |
| Cache hit rates | Columns reserved, reported once a cache exists |
| Slot use | Percentage of time each slot is busy, and time files spend waiting |

**Open-only bench.** A developer key, pressed at Home, opens the active bundles and closes them again without loading or registering anything: one, two, then four at a time, then from temporary LZ4 copies in Reloaded's own folder. This gives the payoff of both main fixes inside the real game before the loader is touched. It needs up to about 1.6 GB of temporary disk space, which it removes.

## 4. Optimization feasibility

| # | Candidate | Feasible | Expected effect | Risk | Verdict |
|---|---|---|---|---|---|
| 1 | Metadata and icon cache | Yes | Small on total time; fewer hitches, titles shown at once | Low | Later, if icons show up in the baseline |
| 2 | Only process new or changed mods | Partly | Applies to the bundle cache, not to loaded objects, which must be recreated every launch | Low | Built into the cache |
| 3 | LZ4 bundle cache | Yes. `AssetBundle.RecompressAssetBundleAsync` is in this Unity version | **Potentially the largest on repeat launches.** Removes unpacking; asset-load time remains | Medium | **Main candidate, after the bench** |
| 3b | Uncompressed cache | Yes | Little over LZ4, at about 3.6x the size | Medium | No |
| 4 | Reuse compatibility results | Mostly no | All registration is about 3% of loading; results live in Unity objects that cannot be saved | High (skips a safety check) | No |
| 5 | Avoid redundant loading | Little to remove at startup: each file is opened once. Reloads repeat everything | Large for reloads only | High | Later, separate study |
| 6 | Content profiles | Yes, using the existing on/off flags | Roughly proportional: the Cold War Collection alone is about 300 MB, 30% of the load | Low | **Yes** |
| 7 | On-demand assets | No for weapons, vehicles, skins and mutators: the game's lists hold the prefabs directly | | Very high | No |
| 8 | Home usable while loading | Yes, with play locked until ready | **Biggest change to how long startup feels.** Total time is unchanged | Medium | **Yes** |
| 9a | Open several bundles at once | Yes if the bench confirms it | Could approach the LZ4 gain with no disk use, on first launches too | Medium | **Main candidate, after the bench** |
| 9b | Load assets of several bundles at once | No | | Breaks script and co-op attribution | No |

I am not giving a predicted new load time. The floor is the asset-load step, and it has never been measured separately.

## 5. Recommended cache architecture

Only if the bench shows LZ4 clearly beats opening several LZMA bundles at once.

- **Location:** `BepInEx/Reloaded/cache/bundles/`. Workshop folders are only ever read.
- **Contents:** LZ4 copies of LZMA `.rfc` files, plus `index.json`. Uncompressed and LZ4 originals are used as they are.
- **Built in the background** after content has loaded, one file at a time at low priority, paused during a match. The first launch is never slower. Written to a temporary name, checked, then renamed.
- **Used by** swapping only the path the worker opens. Original path, mod, file name, `.patch` lookup and all registration stay the same.
- **Never open the original and the copy together:** Unity treats them as the same bundle and refuses the second.
- **Size:** about 1.5 GB for your active mods and about 3 GB for all installed `.rfc` files [I]. Default limit 4 GB, least recently used removed first, and no building when free space is under 5 GB.
- **Settings:** cache on/off, size limit, Clear cache, and size in use, on the About & Diagnostics page.
- **Later, if wanted:** the same cache for map bundles, which would help match start. Map formats were not sampled.

Co-op note: the cache is per computer and never sent to other players.

## 6. Cache invalidation

An entry is used only if all of these match its index record:

| Check | Catches |
|---|---|
| Workshop ID, relative path, size and modified time of the original | Mod updated, replaced or repaired |
| Steam install timestamp (`GetItemInstallInfo`) | Update that kept size and time |
| Original's `UnityFS` header | Changed file with odd timestamps |
| Unity version and platform | Game engine update, switching between Proton and native |
| Cache format version | Reloaded update that changes the format (ordinary updates keep the cache) |
| Copy's size and header | Half-written or damaged copy |

- **Update:** original is loaded that launch, copy rebuilt afterwards.
- **Removed mod:** entry deleted on the next launch. **Disabled mod:** kept, subject to the size limit.
- **Failure:** if a copy does not open, the same worker opens the original, the entry is deleted and one log line is written. Repeated failures turn the cache off for the session.
- The full content hash is taken when the copy is built, and checked by a "Verify cache" action, not on every launch.

## 7. Compatibility risks

| Risk | Status | Rule |
|---|---|---|
| **Co-op vehicle order.** RavenM sends modded vehicles as a position in a list sorted by name only. Vehicles with the same name keep an order that depends on load order | [V] | Finished files must be registered in the same order as today, on every machine |
| **Co-op prefab tags.** After each file, RavenM gives every untagged prefab in memory to that file's mod | [V] | Never load assets from two bundles at once |
| **Lua scripts.** Script ownership is worked out from "what text files appeared during this load" | [V] | Same rule |
| Name clashes when several bundles are open. The game already reports this as "another .rfc file of the same name" | [V] error exists; [S] frequency | Retry a failed open alone before reporting it |
| Loadout presets use Workshop ID and weapon name | [V] | Unaffected by path changes |
| Co-op content check uses Workshop ID and Steam timestamp | [V] | Unaffected; originals are never touched |
| Joining a co-op lobby during a background load. RavenM reads the active mod list and may start a reload | [S] | Co-op stays locked until content is ready |
| Unsubscribing in Steam during loading. `ReloadMods` calls `StopAllCoroutines`, which would stop the load without finishing it | [V] in code, not reproduced | Must be handled before background loading ships |
| `OnAllContentLoaded` resets the match setup to defaults | [V] | Match setup stays locked until then |
| Platform-specific bundles. All 23 sampled target Windows | [V] | LZ4 copying keeps the contents as they are. It does **not** fix native Linux shaders, which remain unresolved |
| Unity calls off the main thread | | Worker threads only touch files and plain data. Recompression uses Unity's own async call, started from the main thread |

## 8. Benchmark methodology

**Fixed conditions:** laptop, Proton, same Reloaded and RavenM build, plugged in, same power mode, nothing else running, 1080p. The log records these, because the last two runs differ by 1.7x with identical mods.

**Sets:** 0, 25, 75 and full. The laptop has **100 Workshop folders installed, 53 mods active and 67 content files**, so a 136-mod run needs more subscriptions or a different machine. Sets are chosen for a similar mix of sizes and saved as lists of IDs, so they can be repeated.

| Case | Runs |
|---|---|
| Cold (after a reboot), each set | 3 |
| Warm (second launch onward), each set | 5 |
| One mod added, updated, removed, disabled, on the 75 set | 3 each |
| Content reload from the Mods page | 3 |
| Co-op join with matching mods, and with a different set | 2 each |

Report the median and range. A change counts only if it beats the baseline by more than the spread between runs.

"Updated" is simulated with a copied mod in the game's own staging folder, so no Workshop file is touched. That run covers the file checks; the Steam timestamp check needs a real update.

This is about 50 launches. I would build a small automatic runner (apply the set, launch, reach Home, quit) so you do not have to do them by hand. A first pass of 0, 25, 75 and full, 3 warm runs each plus one cold, is enough for the first decision.

## 9. Proposed phases

| Phase | Contents | Loader behavior | Gate |
|---|---|---|---|
| **PERF-01a** | Instrumentation, open-only bench, benchmark runner | Unchanged | Baseline report, then you choose |
| **PERF-01b** | The winner of the bench: several opens at once, or the LZ4 cache, or both. Off by default | Changes how files are opened; registration order kept | Full regression list, then on by default |
| **PERF-01c** | Home, Settings and Mods usable while content loads; play, loadouts and co-op locked with a progress line | Loading unchanged, menu gating changes | Wireframe review first |
| **PERF-01d** | Content profiles (planned earlier as Mods screen profiles, paused) | Uses existing on/off flags | Wireframes already approved |
| **PERF-01e** | Only if measured: icon and title cache, map cache, RavenM search cost | Small | Per item |

**Stop rule:** if the bench shows less than a 20% gain in total content time from both fixes, skip 01b and go straight to 01c and 01d.

## 10. Acceptance and regression criteria

**PERF-01a:** with the profiler off, no extra patches and no measurable change; with it on, under 2% added load time. Every file has a complete row.

**PERF-01b:**
- Warm median content time at least 20% lower on the full set, no set slower than its baseline beyond run-to-run spread.
- First launch and first launch after an update no slower than vanilla beyond that spread.
- No new frame over 250 ms, and peak memory no more than 10% higher.
- A dump of weapons, vehicles, turrets, skins, mutators and maps (name, mod ID, order) is **identical** with the fix on and off.
- Damaged, half-written, missing and outdated cache files all fall back to the original with no player-visible error.
- Workshop folder contents identical before and after (file list, sizes and hashes).
- Cache stays under its limit; Clear cache removes all of it.

**PERF-01c:** Home usable within 3 s of the splash ending; no way to start or join a match, or edit a loadout, before content is ready; controller, mouse and keyboard all work during loading.

**Every phase:** loadout presets resolve, Lua mutators run (LETMS and Resupply framework), modded vehicles spawn, Spec Ops and Battle start, co-op join works with modded vehicles that share a name, content reload works, and turning the setting off restores vanilla loading.

## Decision needed

Approve PERF-01a (measurement only), or change the scope. Nothing else starts until you have seen its baseline.

## Evidence and limits

- Logs: `Player.log` (25 Dec), `Player-prev.log` (17 Dec), and eight `perf-20261211-*.log` files from the December work.
- Bundle sample: 23 of the 100+ `.rfc` files installed, chosen partly by upload size. 21 of them are among your 67 active files and cover about 260 MB of the 1.0 GB; the format of the rest is an estimate.
- Not done: no game launch, no timing on your laptop for this audit, no map bundles sampled, no Bazzite data, Unity's internal threading not confirmed.
- Unity manual 2020.3: [AssetBundle compression](https://docs.unity3d.com/2020.3/Documentation/Manual/AssetBundles-Cache.html), [Using AssetBundles natively](https://docs.unity3d.com/2020.3/Documentation/Manual/AssetBundles-Native.html).
