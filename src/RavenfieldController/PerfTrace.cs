// PERF-0 (M04 loading performance, plan doc "Loading performance investigation"): developer-only profiler.
// Off by default ([Debug] PerfTrace). When off nothing here is patched and Tick returns at once.
// When on it times loading stages and named game, RavenM and Reloaded methods (Harmony prefix + finalizer,
// Stopwatch), catches frames over [Debug] PerfStallMs, and writes BepInEx/Reloaded/perf/perf-<time>[-tag].log.
// The F8 debug overlay shows a LOADING PROFILER panel while it is on.
// Rules: main thread only (calls from other threads are ignored); no game behavior changes; the numbers and
// words live in PerfModel (pure, tests/PerfTests.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class PerfTrace
    {
        static ConfigEntry<bool> enabled;
        static ConfigEntry<float> stallMs;
        static ConfigEntry<string> tagCfg;
        static ConfigFile config;
        public static bool On { get; private set; }

        static PerfModel model;
        static readonly Stopwatch clock = new Stopwatch();
        static StreamWriter file;
        static string filePath = "";
        static string tag = "";
        static int mainThread;
        static double lastFrameAt = -1, lastFlush;
        static int gc0, gc1, gc2;
        static Harmony harmony;
        static bool lateProbesDone;
        static readonly Dictionary<MethodBase, string> names = new Dictionary<MethodBase, string>();
        static int patched;

        // Stage tracking the adapter does itself until the transitions work exposes TransitionStages events.
        static bool settleMenu;          // ReturnToMenu: ends at the first quick frame after the menu scene loaded
        static double deployStartedAt = -1;
        static double lastLoadMs = -1;   // the latest ContentLoad or LevelLoad wall time, for the overlay
        static string lastLoadName = "";

        static double Now => clock.Elapsed.TotalMilliseconds;
        // For LoadProfile and PerfBench (PERF-01a): one clock, and their files next to this log.
        internal static double NowMs => Now;
        internal static string Stem => filePath.EndsWith(".log") ? filePath.Substring(0, filePath.Length - 4) : filePath;
        internal static void Note(string line) { if (On) { Line(line); Flush(); } }
        // Called by the freeze watch from its own thread while the main thread stands still.
        internal static string OpenProbes() { try { return model.OpenProbes(); } catch (Exception e) { return "unknown (" + e.GetType().Name + ")"; } }
        internal static int Over100 => model.Over100;
        internal static int Over250 => model.Over250;
        internal static double LongestFrameMs => model.LongestFrameMs;
        static bool Main => System.Threading.Thread.CurrentThread.ManagedThreadId == mainThread;

        public static void Bind(ConfigFile c)
        {
            config = c;
            enabled = c.Bind("Debug", "PerfTrace", false, "Developer only: time loading stages and frame stalls and write BepInEx/Reloaded/perf/perf-<time>.log. Takes effect at the next launch. F8 shows the profiler panel.");
            stallMs = c.Bind("Debug", "PerfStallMs", 50f, new ConfigDescription("Developer only: frames longer than this (ms) are logged as stalls.", new AcceptableValueRange<float>(20f, 1000f)));
            tagCfg = c.Bind("Debug", "PerfTag", "", "Developer only: label added to the perf file name (letters, digits, - and _). The launch argument -reloaded-perf-tag <tag> wins.");
        }

        public static void Init(Harmony h)
        {
            bool bench = PerfBench.Claim();   // PERF-01a: a benchmark launch is profiled whatever the setting says
            if (!bench && (enabled == null || !enabled.Value)) return;
            try
            {
                mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                clock.Start();
                model = new PerfModel { StallMs = stallMs.Value };
                tag = bench ? PerfBench.Plan.Tag : PerfModel.TagFrom(Environment.GetCommandLineArgs(), tagCfg.Value);
                var dir = Path.Combine(Path.Combine(Paths.BepInExRootPath, "Reloaded"), "perf");
                Directory.CreateDirectory(dir);
                filePath = Path.Combine(dir, PerfModel.FileName(DateTime.Now, tag));
                file = new StreamWriter(filePath, false, new UTF8Encoding(false));
                harmony = h;
                On = true;
                WriteHeader();
                bool probes = !bench || PerfBench.Plan.Probes;   // off: a benchmark launch that patches nothing for timing
                if (probes)
                {
                    ApplyProbes(GameProbes());
                    ApplyProbes(ReloadedProbes());
                    PatchStages();
                }
                else lateProbesDone = true;
                if (bench) try { FramePhase.Install(); } catch (Exception e) { Plugin.Log.LogWarning("[Perf] frame steps: " + e.Message); }
                LoadProfile.Init(h);   // PERF-01a: per-file rows and once-a-second samples
                PerfBench.Init(h);
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.activeSceneChanged += OnActiveScene;
                Application.quitting += OnQuit;
                model.BeginStage("Boot", Now, "from plugin load to the end of the first content load");
                gc0 = GC.CollectionCount(0); gc1 = GC.CollectionCount(1); gc2 = GC.CollectionCount(2);
                Plugin.Log.LogInfo("[Perf] PerfTrace on: " + patched + " probes, writing " + filePath);
                Flush();
            }
            catch (Exception e) { On = false; Plugin.Log.LogWarning("[Perf] could not start: " + e); }
        }

        // ---------- probes ----------

        struct ProbeSpec { public Type T; public string Method; public string Name; }
        static ProbeSpec P(Type t, string m, string name = null) { return new ProbeSpec { T = t, Method = m, Name = name ?? (t.Name + "." + m) }; }

        static IEnumerable<ProbeSpec> GameProbes()
        {
            var mm = typeof(ModManager);
            yield return P(mm, "OnGameManagerStart");
            yield return P(mm, "LoadDummyAsset");
            yield return P(mm, "SetupMutatorPrefabs");
            yield return P(mm, "SetupVanillaVehicleNames");
            yield return P(typeof(GameManager), "Start", "GameManager.Start (unity)");
            yield return P(typeof(MainMenu), "Start", "MainMenu.Start (unity)");
            yield return P(mm, "ReloadMods");
            yield return P(mm, "SetupModInformationList");
            yield return P(mm, "ReloadModContent");
            yield return P(mm, "RequestBundleLoad");
            yield return P(mm, "ReleaseBundleLoadAndAssignRSBundleID");
            yield return P(mm, "OnWorkerContentObjectReady");
            // PERF-01a: discovery, icons, Steam query and the parts of registering a file.
            yield return P(mm, "AddWorkshopItemAsMod");
            yield return P(mm, "QueryWorkshopItemInformation");
            yield return P(mm, "OnItemInfoQueryDone");
            yield return P(mm, "LoadTextureFile");
            yield return P(mm, "LoadWeaponContent");
            yield return P(mm, "LoadVehicleContent");
            yield return P(mm, "LoadSkinContent");
            yield return P(mm, "LoadMutatorContent");
            yield return P(mm, "PreprocessContentModPrefab");
            yield return P(mm, "SortContent");
            yield return P(typeof(SteamworksWrapper), "FetchSubscribedItems");
            yield return P(typeof(Ravenfield.Sanitization.PrefabSanitizer), "SanitizePrefabContainer");
            yield return P(typeof(WeaponManager), "CalculateWeaponNameHashes");
            yield return P(typeof(GameManager), "SetupVehiclePrefab");
            yield return P(typeof(GameManager), "SetupWeaponPrefab");
            yield return P(mm, "LoadModContentFromObject");
            yield return P(mm, "FinalizeLoadedModContent");
            yield return P(mm, "SetupLoadedMaps");
            yield return P(mm, "SpawnAllEnabledMutatorPrefabs");
            var gm = typeof(GameManager);
            yield return P(gm, "StartLevel");
            yield return P(gm, "OnLevelIndexLoaded");
            yield return P(gm, "OnLevelConstructed");
            yield return P(gm, "StartGame");
            yield return P(gm, "SetupBundleLevelPathfinding");
            yield return P(gm, "InstantiatePlayerActor");
            yield return P(gm, "SpawnAllTurrets");
            yield return P(gm, "SpawnAllVehicles");
            yield return P(gm, "OnAllContentLoaded");
            var am = typeof(ActorManager);
            yield return P(am, "StartGame");
            yield return P(am, "OnLevelLoaded");
            yield return P(am, "CreateDefaultAiActors");
            yield return P(typeof(ProjectilePoolManager), "InitializePools");
            yield return P(typeof(SpawnPointNeighborManager), "StartGame");
            yield return P(typeof(CoverManager), "StartGame");
            yield return P(typeof(OrderManager), "StartGame");
            yield return P(typeof(WeaponManager), "SetupAiWeaponEntries");
            yield return P(am, "LoadActorNameSet");
            yield return P(typeof(PostProcessingManager), "StartGame");
            yield return P(typeof(DecalManager), "StartGame");
            yield return P(typeof(TimeOfDay), "StartGame");
            yield return P(typeof(GameModeBase), "ActivateGameMode");
            yield return P(typeof(SpawnPoint), "FindNearbyStuff");
            yield return P(typeof(SpawnPoint), "OnNavmeshReady");
            yield return P(typeof(OrderManager), "RefreshAllOrders");
            yield return P(typeof(MinimapCamera), "Render");
            var pm = typeof(PathfindingManager);
            yield return P(pm, "StartGame");
            yield return P(pm, "GenerateLandingZones");
            yield return P(pm, "SetupBundleLevelPathfinding");
            yield return P(pm, "ScanCustomLevel");
            // Every game mode's own StartGame (BattleMode, SpecOpsMode, ...): GameManager calls it in the same frame.
            foreach (var t in GameModeTypes()) yield return P(t, "StartGame");
        }

        static List<Type> GameModeTypes()
        {
            var l = new List<Type>();
            try
            {
                foreach (var t in typeof(GameModeBase).Assembly.GetTypes())
                    if (t.IsSubclassOf(typeof(GameModeBase)) && t.GetMethod("StartGame", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null) != null)
                        l.Add(t);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] game modes: " + e.Message); }
            return l;
        }

        static IEnumerable<ProbeSpec> ReloadedProbes()
        {
            yield return P(typeof(Plugin), "Update", "Reloaded.Update");
            yield return P(typeof(Plugin), "LateUpdate", "Reloaded.LateUpdate");
            yield return P(typeof(Plugin), "OnGUI", "Reloaded.OnGUI");
            yield return P(typeof(Skin), "Tick", "Reloaded.Skin.Tick");
            yield return P(typeof(MenuNav), "Candidates", "Reloaded.MenuNav.Candidates");
            yield return P(typeof(MenuNav), "Update", "Reloaded.MenuNav.Update");
            yield return P(typeof(Kit), "Tick", "Reloaded.Kit.Tick");
            yield return P(typeof(Frontend), "Tick", "Reloaded.Frontend.Tick");
            yield return P(typeof(Startup), "Tick", "Reloaded.Startup.Tick");
            yield return P(typeof(Screens), "Tick", "Reloaded.Screens.Tick");
            yield return P(typeof(Hud), "Tick", "Reloaded.Hud.Tick");
            yield return P(typeof(Loading), "Tick", "Reloaded.Loading.Tick");
            yield return P(typeof(MapMarkers), "Tick", "Reloaded.MapMarkers.Tick");
            yield return P(typeof(PlayerTags), "Tick", "Reloaded.PlayerTags.Tick");
            // 0.73.2: what inside MenuNav.Update and Screens.Tick costs per frame (PERF-2).
            yield return P(typeof(MenuNav), "ModalRoot", "Reloaded.MenuNav.ModalRoot");
            yield return P(typeof(MenuNav), "MainMenuPage", "Reloaded.MenuNav.MainMenuPage");
            yield return P(typeof(MenuNav), "FollowMouse", "Reloaded.MenuNav.FollowMouse");
            yield return P(typeof(Screens), "Pause", "Reloaded.Screens.Pause");
            yield return P(typeof(Screens), "Loadout", "Reloaded.Screens.Loadout");
            yield return P(typeof(Screens), "DeployTick", "Reloaded.Screens.DeployTick");
            yield return P(typeof(PauseOrder), "Apply", "Reloaded.PauseOrder.Apply");
            yield return P(typeof(PauseLabels), "Tick", "Reloaded.PauseLabels.Tick");
        }

        // RavenM loads after Reloaded, so its probes go in on the first frames, found by name (RavenM is optional).
        static IEnumerable<ProbeSpec> RavenMProbes()
        {
            var specs = new[]
            {
                new[] { "RavenM.ModdedPrefabTagPatch", "Postfix", "RavenM.PrefabTag (content file postfix)" },
                new[] { "RavenM.AfterModsLoadedPatch", "Postfix", "RavenM.AfterModsLoaded" },
                new[] { "RavenM.FinalizeStartPatch", "Prefix", "RavenM.FinalizeStart (StartGame prefix)" },
                new[] { "RavenM.IngameNetManager", "Update", "RavenM.IngameNetManager.Update" },
                new[] { "RavenM.IngameNetManager", "LateUpdate", "RavenM.IngameNetManager.LateUpdate" },
                new[] { "RavenM.IngameNetManager", "FixedUpdate", "RavenM.IngameNetManager.FixedUpdate" },
                new[] { "RavenM.LobbySystem", "Update", "RavenM.LobbySystem.Update" },
                new[] { "RavenM.DevSession.DevSession", "Update", "RavenM.DevSession.Update" },
            };
            foreach (var s in specs)
            {
                var t = AccessTools.TypeByName(s[0]);
                if (t != null) yield return P(t, s[1], s[2]);
            }
        }

        static void ApplyProbes(IEnumerable<ProbeSpec> specs)
        {
            var pre = new HarmonyMethod(typeof(PerfTrace).GetMethod(nameof(ProbePrefix), BindingFlags.Static | BindingFlags.NonPublic)) { priority = Priority.First };
            var fin = new HarmonyMethod(typeof(PerfTrace).GetMethod(nameof(ProbeFinalizer), BindingFlags.Static | BindingFlags.NonPublic)) { priority = Priority.Last };
            foreach (var s in specs)
            {
                try
                {
                    // Every declared overload with that name (WeaponManager.SetupAiWeaponEntries has two).
                    var ms = s.T.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .Where(x => x.Name == s.Method && !x.IsAbstract && !x.IsGenericMethodDefinition).ToList();
                    if (ms.Count == 0) { Plugin.Log.LogWarning("[Perf] no method " + s.T.FullName + "." + s.Method); continue; }
                    foreach (var m in ms)
                    {
                        if (names.ContainsKey(m)) continue;
                        names[m] = ms.Count > 1 ? s.Name + "(" + m.GetParameters().Length + ")" : s.Name;
                        harmony.Patch(m, prefix: pre, finalizer: fin);
                        patched++;
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Perf] probe " + s.Name + ": " + e.Message); }
            }
        }

        static void ProbePrefix(MethodBase __originalMethod)
        {
            if (!On || !Main) return;
            string n; if (names.TryGetValue(__originalMethod, out n)) model.BeginProbe(n, Now);
        }

        static void ProbeFinalizer(MethodBase __originalMethod)
        {
            if (!On || !Main) return;
            string n; if (!names.TryGetValue(__originalMethod, out n)) return;
            string detail = null;
            try { detail = Detail(n); } catch { }
            model.EndProbe(n, Now, detail);
        }

        // A few probes say what they worked on, so the numbers can be compared between runs.
        static string Detail(string probe)
        {
            switch (probe)
            {
                case "ProjectilePoolManager.InitializePools":
                    var pools = Traverse.Create(ProjectilePoolManager.instance).Field("pools").GetValue() as System.Collections.IDictionary;
                    return pools != null ? "pools " + pools.Count + " x 32 instances" : null;
                case "ActorManager.CreateDefaultAiActors":
                    return ActorManager.instance != null && ActorManager.instance.actors != null ? "actors " + ActorManager.instance.actors.Count : null;
                case "GameManager.StartGame":
                    return "map " + SceneManager.GetActiveScene().name;
                default: return null;
            }
        }

        // ---------- stages ----------

        static void PatchStages()
        {
            var t = typeof(PerfTrace);
            Func<string, HarmonyMethod> hm = n => new HarmonyMethod(t.GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            try { harmony.Patch(AccessTools.Method(typeof(GameManager), "StartLevel"), prefix: hm(nameof(LevelRequested))); } catch (Exception e) { Plugin.Log.LogWarning("[Perf] stage StartLevel: " + e.Message); }
            try { harmony.Patch(AccessTools.Method(typeof(GameManager), "RestartLevel"), prefix: hm(nameof(LevelRestart))); } catch (Exception e) { Plugin.Log.LogWarning("[Perf] stage RestartLevel: " + e.Message); }
            try { harmony.Patch(AccessTools.Method(typeof(GameManager), "ReturnToMenu"), prefix: hm(nameof(MenuRequested))); } catch (Exception e) { Plugin.Log.LogWarning("[Perf] stage ReturnToMenu: " + e.Message); }
            try { harmony.Patch(AccessTools.Method(typeof(GameManager), "StartGame"), prefix: hm(nameof(StartGameBegin)), finalizer: hm(nameof(StartGameEnd))); } catch (Exception e) { Plugin.Log.LogWarning("[Perf] stage StartGame: " + e.Message); }
        }

        static void LevelRequested(MapEntryData entry)
        {
            if (!On) return;
            string map = "";
            try { if (entry != null) map = !string.IsNullOrEmpty(entry.metaData.displayName) ? entry.metaData.displayName : entry.sceneName; } catch { }
            Begin("LevelLoad", "map " + map + "  " + LoadSettings());
        }
        static void LevelRestart() { if (On) Begin("LevelLoad", "restart  " + LoadSettings()); }
        static void MenuRequested() { if (On) { End("DeployScreen", "left"); End("Playing"); Begin("ReturnToMenu"); } }
        static void StartGameBegin() { if (On) Begin("StartGame"); }
        static void StartGameEnd()
        {
            if (!On) return;
            End("StartGame");
            double w = End("LevelLoad");
            if (w >= 0) { lastLoadMs = w; lastLoadName = "Level load"; }
            Begin("DeployScreen");
            deployStartedAt = Now;
        }

        // From StartupPatches (content load start and end).
        public static void ContentLoadStarted(int files, long bytes)
        {
            if (!On) return;
            Begin("ContentLoad", "files " + files + "  MB " + (bytes / 1000000) + "  " + LoadSettings());
            LoadProfile.Begin();
        }
        public static void ContentLoadDone()
        {
            if (!On) return;
            LoadProfile.End();
            double w = End("ContentLoad");
            if (w >= 0) { lastLoadMs = w; lastLoadName = "Content load"; }
            End("Boot");
            WriteSummary();
        }

        static string LoadSettings()
        {
            return "loadingPriority " + Application.backgroundLoadingPriority + "  targetFps " + Application.targetFrameRate + "  vsync " + QualitySettings.vSyncCount;
        }

        public static void Begin(string stage, string detail = null) { if (On) { model.BeginStage(stage, Now, detail); Flush(); } }
        public static double End(string stage, string detail = null) { return On ? model.EndStage(stage, Now, detail) : -1; }
        public static void Mark(string what) { if (On) { Line(Sec(Now) + " mark " + what); } }

        static void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            if (!On) return;
            Mark("scene loaded " + s.name + " (" + mode + ", index " + s.buildIndex + ")");
            try { if (GameManager.IsInMainMenu() && model.IsOpen("ReturnToMenu")) settleMenu = true; } catch { }
        }
        static void OnActiveScene(Scene a, Scene b) { if (On) Mark("active scene " + a.name + " -> " + b.name); }

        static void OnQuit()
        {
            if (!On) return;
            Mark("quit");
            WriteSummary();
            LoadProfile.Close();
            try { file.Flush(); file.Close(); } catch { }
            On = false;
        }

        // ---------- per frame (first thing in Plugin.Update) ----------

        public static void Tick()
        {
            if (!On) return;
            double now = Now;
            if (lastFrameAt >= 0)
            {
                int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
                var stall = model.Frame(now - lastFrameAt, now, g0 - gc0, g1 - gc1, g2 - gc2);
                gc0 = g0; gc1 = g1; gc2 = g2;
                if (stall != null) Flush();
                double frame = now - lastFrameAt;
                if (settleMenu && frame < 34) { settleMenu = false; End("ReturnToMenu"); WriteSummary(); }
            }
            double frameMs = lastFrameAt >= 0 ? now - lastFrameAt : 0;
            lastFrameAt = now;
            LoadProfile.Tick(now, frameMs);
            PerfBench.Tick(now);
            if (!lateProbesDone && Time.frameCount > 2) { lateProbesDone = true; ApplyProbes(RavenMProbes()); Mark("probes " + patched + " (RavenM " + (AccessTools.TypeByName("RavenM.IngameNetManager") != null ? "found" : "not loaded") + ")"); try { Mark("plugins " + string.Join(", ", Chainloader.PluginInfos.Values.Select(p => p.Metadata.Name + " " + p.Metadata.Version).ToArray())); } catch { } }
            if (model.IsOpen("LevelLoad") || (model.IsOpen("DeployScreen") && now - deployStartedAt < 20000)) DeployWatch(now);
            if (model.IsOpen("DeployScreen"))
            {
                bool alive = false;
                try { alive = LocalPlayer.actor != null && !LocalPlayer.actor.dead; } catch { }
                if (alive) { End("DeployScreen", "player spawned"); Begin("Playing"); WriteSummary(); }
                else if (now - deployStartedAt > 300000) End("DeployScreen", "gave up after 300 s");
            }
            if (now - lastFlush > 1000) Flush();
        }

        // ---------- deploy input watch (0.73.6) ----------
        // Nick 11 Dec: "when the deploy screen appears I can't do anything for a few seconds" (vanilla too), while
        // frames run at ~58 fps (R4). From level load to 20 s into the deploy screen, log every change of the things
        // that decide whether input works, and every press/click with what it hit. Read-only.
        static string lastWatch = "";
        static bool padWasActive;
        static readonly List<UnityEngine.EventSystems.RaycastResult> watchHits = new List<UnityEngine.EventSystems.RaycastResult>();
        static string WatchState()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            string scope = "-";
            try { var r = InputScope.Root(); scope = r != null ? r.name : "all"; } catch { }
            bool loadout = false; try { loadout = LoadoutUi.instance != null && LoadoutUi.IsOpen(); } catch { }
            bool paused = false; try { paused = IngameMenuUi.instance != null && IngameMenuUi.IsOpen(); } catch { }
            var f = MenuNav.CurrentFocus;
            return "loadout " + (loadout ? "open" : "closed") + (paused ? " paused" : "")
                + " curtain " + (Loading.Covering ? "on" : "off") + " blackout " + (Blackout.Showing ? "on" : Blackout.BlocksInput ? "release" : "off")
                + " startup " + (Startup.BlocksInput ? "block" : "ok")
                + " cursor " + Cursor.lockState + (Cursor.visible ? "/shown" : "/hidden") + " menuMode " + (MenuNav.MenuMode ? "on" : "off")
                + " eventsys " + (es == null ? "none" : (es.transform.parent != null ? es.transform.root.name + "/" : "") + es.name + "@" + es.gameObject.scene.name + (es.isActiveAndEnabled ? "" : "(off)") + (es.currentInputModule != null ? "/" + es.currentInputModule.GetType().Name : "/no-module"))
                + " es_list " + EventSystemGuard.Describe() + " kit " + (Kit.AnyOpen ? Kit.Top.GetType().Name : "-") + " scope " + scope
                + " timeScale " + Time.timeScale.ToString("0.##") + " focus " + (f != null ? f.name : "-");
        }
        static void DeployWatch(double now)
        {
            try
            {
                string st = WatchState();
                if (st != lastWatch) { lastWatch = st; Line(Sec(now) + " watch " + st); }
                bool pad = Plugin.Pad != null && Plugin.Pad.AnyInput;
                string input = null;
                if (pad && !padWasActive) input = "pad";
                padWasActive = pad;
                if (Input.GetMouseButtonDown(0)) input = (input == null ? "" : input + "+") + "click";
                else if (Input.anyKeyDown) input = (input == null ? "" : input + "+") + "key";
                if (input == null) return;
                string hit = "-";
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es != null)
                {
                    watchHits.Clear();
                    es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = Input.mousePosition }, watchHits);
                    if (watchHits.Count > 0) { var t = watchHits[0].gameObject.transform; hit = (t.parent != null ? t.parent.name + "/" : "") + t.name + " (" + watchHits.Count + " hits)"; }
                    else hit = "nothing";
                }
                Line(Sec(now) + " input " + input + " under mouse: " + hit + "  frame_ms " + (Time.unscaledDeltaTime * 1000f).ToString("0"));
            }
            catch (Exception e) { Line(Sec(now) + " watch error " + e.Message); }
        }

        // ---------- file ----------

        static string Sec(double ms) { return (ms / 1000.0).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture); }

        static void Line(string s) { try { file.WriteLine(s); } catch { } }

        static void Flush()
        {
            if (file == null) return;
            lastFlush = Now;
            try { foreach (var l in model.Drain()) file.WriteLine(l); file.Flush(); } catch { }
        }

        static void WriteSummary()
        {
            Flush();
            try { file.Write(model.Summary(Now)); file.Flush(); } catch { }
        }

        static void WriteHeader()
        {
            var b = new StringBuilder();
            b.AppendLine("Ravenfield: Reloaded PerfTrace  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  tag " + (tag.Length > 0 ? tag : "-"));
            b.AppendLine("reloaded " + Plugin.Version + "  unity " + Application.unityVersion + "  os " + SystemInfo.operatingSystem);
            b.AppendLine("cpu " + SystemInfo.processorType + "  cores " + SystemInfo.processorCount + "  ram_mb " + SystemInfo.systemMemorySize + "  gpu " + SystemInfo.graphicsDeviceName + "  vram_mb " + SystemInfo.graphicsMemorySize);
            b.AppendLine("screen " + Screen.width + "x" + Screen.height + "  fullscreen " + Screen.fullScreenMode + "  " + LoadSettings() + "  stall_ms " + model.StallMs);
            try { b.AppendLine("plugins " + string.Join(", ", Chainloader.PluginInfos.Values.Select(p => p.Metadata.Name + " " + p.Metadata.Version).ToArray())); } catch { }
            try
            {
                var sw = new List<string>();
                foreach (var kv in config) if (kv.Key.Section == "Interface") sw.Add(kv.Key.Key + "=" + kv.Value.BoxedValue);
                b.AppendLine("interface " + string.Join(" ", sw.ToArray()));
                var fx = new List<string>();
                foreach (var kv in config)
                    if (kv.Key.Section == "Settings" && (kv.Key.Key == "LoadingFrameCap" || kv.Key.Key == "LightMenuScans"))
                        fx.Add(kv.Key.Key + "=" + kv.Value.BoxedValue);
                b.AppendLine("perf_fixes " + string.Join(" ", fx.ToArray()));
            }
            catch { }
            b.AppendLine("args " + string.Join(" ", Environment.GetCommandLineArgs().Skip(1).ToArray()));
            b.AppendLine("lines: <seconds since plugin load> stage+/stage-/probe/stall/mark ...  probes log when >= 5 ms inside a stage or >= 50 ms anywhere");
            b.AppendLine("--");
            file.Write(b.ToString());
        }

        // ---------- F8 overlay panel (Nick's concept image 7), IMGUI with design tokens ----------

        static GUIStyle label, small, title;

        public static void DrawOverlay()
        {
            if (!On || model == null) return;
            // IMGUI overlay sized from the 1080p reference like the rest of Reloaded's IMGUI (UI-0 audit).
            float s = Screen.height / 1080f;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label); small = new GUIStyle(GUI.skin.label); title = new GUIStyle(GUI.skin.label);
                title.fontStyle = FontStyle.Bold;
            }
            label.fontSize = Mathf.RoundToInt(TS.Body * s); label.normal.textColor = Theme.TextPrimary;
            small.fontSize = Mathf.RoundToInt(TS.SmallStatus * s); small.normal.textColor = Theme.TextSecondary;
            title.fontSize = Mathf.RoundToInt(TS.ItemTitle * s); title.normal.textColor = Theme.TextPrimary;
            float w = 520 * s, pad = 16 * s, x0 = Screen.width - w - 20 * s, y0 = 20 * s;
            var top = model.TopProbes(6);
            float h = pad * 2 + 40 * s + 2 * 70 * s + 30 * s + top.Count * 40 * s + 30 * s + 110 * s;
            Fill(new Rect(x0, y0, w, h), Theme.HudBacking);
            float x = x0 + pad, y = y0 + pad, iw = w - pad * 2;
            GUI.Label(new Rect(x, y, iw, 34 * s), "LOADING PROFILER", title);
            var tg = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
            GUI.Label(new Rect(x, y, iw, 34 * s), "DEV TOOLS" + (tag.Length > 0 ? "  ·  " + tag : ""), tg);
            y += 40 * s;
            string open = model.OpenStages.Count > 0 ? string.Join(", ", model.OpenStages.ToArray()) : "none";
            Tile(new Rect(x, y, iw / 2 - 4 * s, 62 * s), lastLoadMs >= 0 ? lastLoadName : "Last load", lastLoadMs >= 0 ? PerfModel.Ms(lastLoadMs) + " ms" : "-", s);
            Tile(new Rect(x + iw / 2 + 4 * s, y, iw / 2 - 4 * s, 62 * s), "Longest frame", PerfModel.Ms(model.LongestFrameMs) + " ms", s);
            y += 70 * s;
            Tile(new Rect(x, y, iw / 2 - 4 * s, 62 * s), "Main-thread work (probed)", PerfModel.Ms(model.TotalProbedMs) + " ms", s);
            Tile(new Rect(x + iw / 2 + 4 * s, y, iw / 2 - 4 * s, 62 * s), "Frames over 100 ms", model.Over100.ToString(), s);
            y += 70 * s;
            GUI.Label(new Rect(x, y, iw, 26 * s), "OPERATION BREAKDOWN  ·  open: " + open, small);
            y += 30 * s;
            double max = top.Count > 0 ? Math.Max(1, top[0].TotalMs) : 1;
            foreach (var p in top)
            {
                GUI.Label(new Rect(x, y, iw * 0.75f, 22 * s), p.Name, small);
                var rs = new GUIStyle(small) { alignment = TextAnchor.UpperRight };
                GUI.Label(new Rect(x, y, iw, 22 * s), PerfModel.Ms(p.TotalMs) + " ms", rs);
                Fill(new Rect(x, y + 24 * s, iw, 6 * s), Theme.Interactive);
                Fill(new Rect(x, y + 24 * s, (float)(iw * p.TotalMs / max), 6 * s), Theme.Accent);
                y += 40 * s;
            }
            GUI.Label(new Rect(x, y, iw, 26 * s), "RECENT FRAME TIMES  ·  lines at 16 / 33 / 100 ms", small);
            y += 30 * s;
            var g = new Rect(x, y, iw, 100 * s);
            Fill(g, Theme.Surface);
            const float cap = 200f;   // graph ceiling in ms; taller frames are clipped at the top
            foreach (var line in new[] { 16.7f, 33.3f, 100f }) Fill(new Rect(g.x, g.yMax - g.height * line / cap, g.width, Mathf.Max(1f, s)), Theme.Divider);
            var fr = model.RecentOrdered();
            float bw = g.width / fr.Length;
            for (int i = 0; i < fr.Length; i++)
            {
                if (fr[i] <= 0) continue;
                float bh = g.height * Mathf.Min(fr[i], cap) / cap;
                Fill(new Rect(g.x + i * bw, g.yMax - bh, Mathf.Max(1f, bw - 0.5f), bh), fr[i] > 50 ? Theme.Accent : Theme.TextSecondary);
            }
        }

        static void Tile(Rect r, string caption, string value, float s)
        {
            Fill(r, Theme.Surface);
            GUI.Label(new Rect(r.x + 10 * s, r.y + 4 * s, r.width - 20 * s, 24 * s), caption, small);
            GUI.Label(new Rect(r.x + 10 * s, r.y + 28 * s, r.width - 20 * s, 30 * s), value, label);
        }

        internal static void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
