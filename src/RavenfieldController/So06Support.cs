// SO-06 Enhanced Spec Ops enemy support flares: runtime (single player, Mission = Enhanced only). Pure rules and numbers
// are in So06SupportModel.cs; run list docs/so-06/SO-06_RUN.md. Nick 25 Dec.
//   - Every enemy flare goes through SpecOpsMode.FireFlare. Here it becomes a call: the soldier holds a burning flare in
//     its color for a few seconds (a copy of the game's own flare effect), then it goes up. Kill or knock him down first
//     and nothing is called.
//   - red    = the native reaction (patrols investigate, once per match the transport helicopter). Untouched.
//   - green  = paratroopers: the game's own Skirmish plane (SkirmishMode.airdropPrefab) and the Skirmish jump
//              (100 m up, 40 m line, knocked out of the plane, own parachutes) near where you were last seen.
//   - yellow = an army vehicle (machine gun jeep or APC slot) with crew, driving in from an unseen car waypoint.
//   - purple = the army's attack helicopter (the So01 patrol recipe), leaves after a while or when exfil is called.
//   - Alerted patrols and encounter squads in contact for 10 s may fire a flare too, for special support only.
//   - Support heads for the last seen position (native Move), then native search and destroy once it sees the player.
// Never touched: objectives, scenarios, exfil, navmesh. All toggles off = the game's own flares, no wind-up.
// Every actor joins a Squad or is removed; a runtime failure stops SO-06 for the match and native flares take over.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;
using M = RavenfieldController.So06SupportModel;

namespace RavenfieldController
{
    internal static class So06Support
    {
        // ---------- hooks for SO-07 (enemy style, alert level): null = neutral. Set after StartGame, cleared by SO-07. ----------
        internal static Func<string, float> KindWeight;     // kind id -> weight multiplier, 0 = never
        internal static Func<float> CooldownScale;          // 1 = native 120 s, lower = faster
        internal static Func<int> ExtraCalls;               // added to the special call limits of the mission
        internal static int CallsMade;                      // support really created this match
        internal static event Action<string> CallSucceeded; // kind id, when it is created

        class WindUp { public Actor Actor; public SpawnPoint Spawn; public So06Call Call; public float At; public GameObject Cue; public Transform Hand; public string Who = ""; }
        class Pending { public string Kind = ""; public float At; public bool Fails; public Vector3 Aim; }
        class Drop { public Vector3 Point, Dir; public float JumpAt; }
        class Group
        {
            public string Kind = "", Name = "";
            public Squad Squad; public List<Actor> Actors = new List<Actor>(); public Vehicle Vehicle;
            public float Born, NextRefresh, OrderSeenAt, OnStationAt = -1f, LeftAt = -1f, ChuteBy = -1f;
            public Vector3 Aim;
            public bool Hunting, Returned, Landed;
            public int Step; public float Turn;             // SO-07 search of the last known position
            public bool Alive { get { return Squad != null && Squad.members != null && Squad.members.Count > 0; } }
        }

        static SpecOpsMode so;
        static So01Settings set;
        static int density, callsUp;
        static System.Random rng;
        static bool active, broken, passing, prefabLooked;
        static So01Ledger ledger;
        static WindUp wind;
        static float holdUntil, playStart = -1f, nextScan, nextCue;
        // IM-03: the shared sighting (ImAwareness). lastSeen < 0 = nobody has seen the team yet.
        static float lastSeen { get { return ImAwareness.LastSeen; } }
        static Vector3 lastKnown { get { return ImAwareness.LastKnown; } }
        static string lastKind;
        static GameObject plane;
        static readonly List<Pending> pending = new List<Pending>();
        static readonly List<Drop> drops = new List<Drop>();
        static readonly List<Group> groups = new List<Group>();
        static readonly Dictionary<string, int> used = new Dictionary<string, int>();
        static readonly HashSet<string> explained = new HashSet<string>();
        static readonly Dictionary<Squad, float> contactSince = new Dictionary<Squad, float>();
        static readonly List<KeyValuePair<Vector3, Quaternion>> roads = new List<KeyValuePair<Vector3, Quaternion>>();
        static int stopped, unanswered;
        static readonly System.Reflection.FieldInfo cooldown = AccessTools.Field(typeof(SpecOpsMode), "flareCooldown"), activeFlare = AccessTools.Field(typeof(SpecOpsMode), "activeFlare");

        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] " + s); }
        static float[] F(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static float Ground(Vector3 a, Vector3 b) { return So01Director.Ground(a, b); }
        static bool Exfil { get { return So01Director.Bool(so, "exfiltrationSpawned"); } }
        static int Extra { get { return ExtraCalls != null ? Math.Max(0, ExtraCalls()) : 0; } }
        public static bool Busy { get { return active && !broken && (wind != null || Time.time < holdUntil); } }

        public static void Reset()
        {
            if (wind != null && wind.Cue != null) UnityEngine.Object.Destroy(wind.Cue);
            so = null; set = null; active = broken = passing = prefabLooked = false; ledger = null; wind = null; plane = null;
            pending.Clear(); drops.Clear(); groups.Clear(); used.Clear(); explained.Clear(); contactSince.Clear(); roads.Clear();
            callsUp = stopped = unanswered = CallsMade = 0; holdUntil = nextScan = nextCue = 0f; playStart = -1f; lastKind = null;
        }

        public static void Begin(SpecOpsMode mode, So01Settings s, List<So01Loop> loops, List<List<Vector3>> loopPaths, int seed)
        {
            if (mode == null || s == null || !s.Enhanced) return;
            if (!s.FlareParas && !s.FlareVehicles && !s.FlareAir) { So01Director.Write("SO-06 support flares: all off, native flares"); return; }
            so = mode; set = s; density = s.Density; rng = new System.Random(seed ^ 0x606);
            ledger = new So01Ledger { Budget = M.Budget(density, 0) };
            for (int i = 0; i < loops.Count && i < loopPaths.Count; i++)
            {
                if (loops[i].Type != "Car") continue;
                var p = loopPaths[i];
                for (int k = 0; k < p.Count; k++)
                {
                    var d = (p[(k + 1) % p.Count] - p[k]).ToGround();
                    if (d.sqrMagnitude > 1f) roads.Add(new KeyValuePair<Vector3, Quaternion>(p[k], Quaternion.LookRotation(d)));
                }
            }
            int fromLoops = roads.Count;
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                if (sp == null || sp.vehicleSpawners == null) continue;
                foreach (var v in sp.vehicleSpawners)
                    if (v != null && (v.typeToSpawn == VehicleSpawner.VehicleSpawnType.Jeep || v.typeToSpawn == VehicleSpawner.VehicleSpawnType.JeepMachineGun || v.typeToSpawn == VehicleSpawner.VehicleSpawnType.Apc || v.typeToSpawn == VehicleSpawner.VehicleSpawnType.Tank))
                        roads.Add(new KeyValuePair<Vector3, Quaternion>(v.transform.position, v.transform.rotation));
            }
            active = true;
            So01Director.Write("SO-06 support flares: paratroopers " + s.FlareParas + ", vehicles " + s.FlareVehicles + ", air " + s.FlareAir + "; up to " + M.Of(M.CallMax, density) + " special call(s), "
                + ledger.Budget + " actors; vehicle starts " + roads.Count + " (" + fromLoops + " car waypoints)");
        }

        static void Stop(string what, Exception e)
        {
            broken = true;
            ClearCue();
            Log("SO-06 FAILED in " + what + ", native flares from here on: " + e + ". Created so far stay with native AI: " + groups.Count + " group(s)");
            Plugin.Log.LogWarning("[SO06] " + what + " failed, stopped: " + e.Message);
        }

        // ---------- the flare: wind-up, stop, launch ----------
        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(SpecOpsMode), nameof(SpecOpsMode.FireFlare))]
            [HarmonyPrefix]
            static bool Fire(SpecOpsMode __instance, Actor actor, SpawnPoint spawn)
            {
                if (passing || !active || broken || __instance != so || actor == null || spawn == null) return true;
                try
                {
                    if (so.FlareIsOnCooldown()) return true;       // native does nothing then
                    if (!Busy) Start(actor, spawn, true);
                    return false;                                  // it goes up after the wind-up
                }
                catch (Exception e) { Stop("flare", e); return true; }
            }
        }

        static bool Start(Actor actor, SpawnPoint spawn, bool native)
        {
            var why = new List<string>();
            var ok = Eligible(why);
            var call = M.Pick(ok, native, density, KindWeight, lastKind, M.Of(M.CallMax, density) + Extra - callsUp, rng);
            if (call == null) return false;
            float dur = M.WindUp(rng);
            wind = new WindUp { Actor = actor, Spawn = spawn, Call = call, At = Time.time + dur, Who = actor.name + " near " + spawn.shortName };
            MakeCue();
            Log("flare: " + wind.Who + (native ? "" : " (patrol)") + " lights a " + M.ColorName(call.Kinds[0]) + " flare, fires in " + dur.ToString("0.0") + " s: " + call + (why.Count > 0 ? "  | not possible: " + string.Join("; ", why.ToArray()) : ""));
            So04Encounters.Say("p eyes", M.WindUpLine);
            return true;
        }

        static void MakeCue()
        {
            try
            {
                var fx = so.flarePrefab != null ? so.flarePrefab.GetComponentInChildren<FlareEffect>(true) : null;
                if (fx == null || fx.activatedObject == null) return;
                var go = UnityEngine.Object.Instantiate(fx.activatedObject);   // inactive in the prefab: set up before it wakes
                foreach (var f in go.GetComponentsInChildren<FlareFlicker>(true)) f.fadeInTime = 0.3f;
                foreach (var l in go.GetComponentsInChildren<Light>(true)) l.range = 25f;
                foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) a.volume = 0.6f;
                foreach (var p in Particles(go)) Set(p, "startSize", (float)Get(p, "startSize") * 0.12f);   // 12 m glow -> about 1.4 m
                Tint(go, M.FlareColor(wind.Call.Kinds[0]));
                try { wind.Hand = wind.Actor.ragdoll.HumanBoneTransformActive(HumanBodyBones.RightHand); } catch { }
                wind.Cue = go;
                MoveCue();
                go.SetActive(true);
            }
            catch (Exception e) { Log("flare cue failed (the flare still works): " + e.Message); }
        }

        static void MoveCue()
        {
            if (wind == null || wind.Cue == null || wind.Actor == null) return;
            wind.Cue.transform.position = wind.Hand != null ? wind.Hand.position : wind.Actor.CenterPosition() + Vector3.up * 0.4f;
        }

        static void ClearCue() { if (wind != null && wind.Cue != null) UnityEngine.Object.Destroy(wind.Cue); }

        static void UpdateWind(float t)
        {
            if (wind == null) return;
            var a = wind.Actor;
            if (a == null || a.dead || a.fallenOver)
            {
                stopped++;
                Log("flare STOPPED: " + wind.Who + " was " + (a != null && !a.dead ? "knocked down" : "killed") + " " + Mathf.Max(0f, wind.At - t).ToString("0.0") + " s before firing (" + wind.Call + ")");
                So04Encounters.Unsay(M.WindUpLine);
                So04Encounters.Say("p eyes", M.StoppedLine);
                ClearCue(); wind = null; holdUntil = t + M.StoppedHold;
                return;
            }
            MoveCue();
            if (t < wind.At) return;
            var w = wind;
            ClearCue(); wind = null;
            So04Encounters.Unsay(M.WindUpLine);
            Launch(w, t);
        }

        static void Launch(WindUp w, float t)
        {
            bool red = w.Call.Kinds.Contains(M.Patrols);
            var special = w.Call.Kinds.Where(k => k != M.Patrols).ToList();
            var pos = w.Actor.CenterPosition() + new Vector3(0f, 0.3f, 0f);
            passing = true;
            try { so.FireFlare(w.Actor, red ? w.Spawn : null); }   // native: flare, sound, cooldown; with a flag also the patrol reaction
            finally { passing = false; }
            var cd = (TimedAction)cooldown.GetValue(so);      // a struct: change a copy and store it back
            cd.StartLifetime(M.Cooldown(CooldownScale != null ? CooldownScale() : 1f));
            cooldown.SetValue(so, cd);
            for (int i = 0; i < special.Count; i++)
            {
                var up = activeFlare.GetValue(so) as GameObject;
                if (i == 0 && !red) Tint(up, M.FlareColor(special[i]));
                else Tint(UnityEngine.Object.Instantiate(so.flarePrefab, pos, Quaternion.identity), M.FlareColor(special[i]));   // a double call = two flares
                callsUp++;
                int n; used.TryGetValue(special[i], out n); used[special[i]] = n + 1;
                lastKind = special[i];
                pending.Add(new Pending { Kind = special[i], Fails = w.Call.Fails, At = t + (w.Call.Fails ? M.UnansweredAfter : M.AnswerDelay + i * 4f), Aim = Aim(w.Actor) });
                So04Encounters.Say("p eyes", M.Line(special[i], explained.Add(special[i])));
            }
            Log("flare UP from " + w.Who + ": " + w.Call + "; special calls " + callsUp + "/" + (M.Of(M.CallMax, density) + Extra));
        }

        static Vector3 Aim(Actor from) { return lastSeen >= 0f && Time.time - lastSeen < 60f ? lastKnown : from != null ? from.Position() : lastKnown; }

        // The particle module isn't referenced by the build: ParticleSystem through reflection (startColor, startSize and
        // colorOverLifetime.color checked against the game's own 2020.3 module).
        static IEnumerable<Component> Particles(GameObject go) { return go.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Name == "ParticleSystem"); }
        static object Get(object o, string p) { return o.GetType().GetProperty(p).GetValue(o, null); }
        static void Set(object o, string p, object v) { o.GetType().GetProperty(p).SetValue(o, v, null); }

        static Color Rgb(float[] c, float k, float a) { Color r = Color.white; r.r = c[0] * k; r.g = c[1] * k; r.b = c[2] * k; r.a = a; return r; }

        static void Tint(GameObject go, float[] c)
        {
            if (go == null || c == null) return;     // red: the native flare as it is
            try
            {
                foreach (var l in go.GetComponentsInChildren<Light>(true)) l.color = Rgb(c, 1f, 1f);
                foreach (var p in Particles(go))
                {
                    if (p.gameObject.name.IndexOf("Smoke", StringComparison.OrdinalIgnoreCase) < 0) { Set(p, "startColor", Rgb(c, 1f, 1f)); continue; }
                    // The smoke trail fades from a red tint to grey: same fade, our color.
                    var g = new Gradient();
                    g.SetKeys(new[] { new GradientColorKey(Rgb(c, 0.9f, 1f), 0f), new GradientColorKey(Color.grey, 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                    var col = Get(p, "colorOverLifetime");
                    var prop = col.GetType().GetProperty("color");
                    prop.SetValue(col, Activator.CreateInstance(prop.PropertyType, g), null);
                }
            }
            catch (Exception e) { Log("flare tint failed: " + e.Message); }
        }

        // ---------- what could be called right now ----------
        static bool On(string kind) { return kind == M.Paras ? set.FlareParas : kind == M.Vehicle ? set.FlareVehicles : set.FlareAir; }

        static int Living() { return groups.Sum(g => g.Actors.Count(a => a != null && !a.dead)); }

        static string Room(int bots)
        {
            ledger.Budget = M.Budget(density, Extra);
            ledger.Living = Living();
            return ledger.Admit(bots, So01Director.DefendersCounted(so.defendingTeam), So01ProbeModel.CapSingle);
        }

        static List<string> Eligible(List<string> notes)
        {
            var r = new List<string>();
            var aim = Aim(null);
            foreach (var k in M.Specials)
            {
                int n; used.TryGetValue(k, out n);
                string why = M.Problem(k, density, On(k), n, callsUp, Extra, Exfil) ?? (k != M.Vehicle && RadarSabotage.Down ? "their radar is destroyed" : null) ?? Room(M.Bots(k, density));
                if (why == null && lastSeen < 0f) why = "player never seen";
                if (why == null)
                {
                    Vector3 q, d; Quaternion rot; VehicleInfo info;
                    if (k == M.Paras) FindDrop(aim, out q, out d, out why);
                    else if (k == M.Vehicle) { if (!FindStart(aim, out q, out rot)) why = "no unseen vehicle start in range"; else if (RollVehicle(out info) == null) why = "no jeep or APC in the army"; }
                    else why = AirProblem();
                }
                if (why == null) r.Add(k); else notes.Add(k + ": " + why);
            }
            return r;
        }

        // ---------- live ----------
        public static void Update(SpecOpsMode mode)
        {
            if (!active || broken || mode == null || mode != so) return;
            try
            {
                float t = Time.time;
                if (playStart < 0f) { if (So01Director.Bool(so, "gameIsRunning")) playStart = t; else return; }
                UpdateWind(t);
                if (t >= nextScan) { nextScan = t + 1f; Scan(t); }
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    var p = pending[i];
                    if (t < p.At) continue;
                    pending.RemoveAt(i);
                    if (p.Fails) { unanswered++; Log(p.Kind + " call unanswered (rolled)"); So04Encounters.Say("p eyes", M.UnansweredLine); continue; }
                    if (Exfil) { Log(p.Kind + " call dropped: exfil called meanwhile"); continue; }
                    if (p.Kind != M.Vehicle && RadarSabotage.Down) { unanswered++; Log(p.Kind + " call unanswered: their radar is destroyed"); So04Encounters.Say("p eyes", M.UnansweredLine); continue; }
                    var aim = lastSeen > 0f ? lastKnown : p.Aim;
                    string why = p.Kind == M.Paras ? StartDrop(aim, t) : p.Kind == M.Vehicle ? CreateVehicle(aim, t) : CreateAir(aim, t);
                    if (why != null) { Log(p.Kind + " call came to nothing: " + why); So04Encounters.Say("p eyes", M.UnansweredLine); }
                }
                for (int i = drops.Count - 1; i >= 0; i--) if (t >= drops[i].JumpAt) { var d = drops[i]; drops.RemoveAt(i); Jump(d, t); }
                foreach (var g in groups) UpdateGroup(g, t);
            }
            catch (Exception e) { Stop("update", e); }
        }

        static bool Sees(AiActorController ai) { return ai != null && ai.target != null && ai.target.team == so.attackingTeam && ai.HasSpottedTarget(); }

        // Last seen position, and patrols or encounter squads that have been in contact long enough to call support.
        static void Scan(float t)
        {
            var inContact = ImAwareness.Seeing;
            foreach (var s in contactSince.Keys.ToList()) if (!inContact.Contains(s)) contactSince.Remove(s);
            foreach (var s in inContact) if (!contactSince.ContainsKey(s)) contactSince[s] = t;
            if (Busy || t < nextCue || t - playStart < M.FirstMinute || Exfil || so.FlareIsOnCooldown()) return;
            if (callsUp >= M.Of(M.CallMax, density) + Extra) return;
            foreach (var kv in contactSince)
            {
                if (t - kv.Value < M.ContactBeforeCall || !kv.Key.isAlert || groups.Any(g => g.Squad == kv.Key)) continue;
                var who = kv.Key.aiMembers.Where(ai => ai != null && ai.actor != null && !ai.actor.dead && !ai.actor.fallenOver && !ai.actor.IsSeated() && !ai.actor.parachuteDeployed
                    && !Physics.Raycast(ai.actor.CenterPosition(), Vector3.up, 9999f, 2232321)).OrderBy(ai => Sees(ai) ? 1 : 0).FirstOrDefault();
                if (who == null) continue;
                nextCue = t + 10f;                                    // checks cost raycasts: not every second
                Start(who.actor, Nearest(who.actor.Position()), false);
                return;
            }
        }

        static SpawnPoint Nearest(Vector3 p)
        {
            SpawnPoint best = null; float bd = float.MaxValue;
            foreach (var sp in ActorManager.instance.spawnPoints) { if (sp == null) continue; float d = Ground(sp.transform.position, p); if (d < bd) { bd = d; best = sp; } }
            return best;
        }

        static Order MoveOrder(Vector3 p)
        {
            var o = new Order(Order.OrderType.Move, null, null, enabled: true);
            o.SetOverrideTargetPosition(p);
            return o;
        }

        static void Add(Group g, float t)
        {
            g.Born = t; g.NextRefresh = t + M.Refresh; g.OrderSeenAt = lastSeen;
            g.Squad.allowRequestNewOrders = false;
            g.Squad.SetAlert();
            ledger.Record(g.Actors.Count);
            groups.Add(g);
            CallsMade++;
            Log(g.Name + ". SO-06 ledger " + ledger.Created + "/" + ledger.Budget);
            if (CallSucceeded != null) { try { CallSucceeded(g.Kind); } catch (Exception e) { Log("CallSucceeded listener failed: " + e.Message); } }
        }

        static void RemoveAll(List<Actor> made, Vehicle v)
        {
            foreach (var a in made) { try { if (a != null && !a.dead) a.KillSilently(); } catch { } }
            try { if (v != null) UnityEngine.Object.Destroy(v.gameObject); } catch { }
        }

        static void UpdateGroup(Group g, float t)
        {
            if (g.LeftAt >= 0f) { UpdateLeaving(g, t); return; }
            if (g.Kind == M.Air)
            {
                if (g.Vehicle == null || g.Vehicle.dead) { if (!g.Returned) { g.Returned = true; Log("called attack helicopter shot down"); } return; }
                if (g.OnStationAt < 0f && (Ground(g.Vehicle.transform.position, g.Aim) <= M.AirOnStation || t - g.Born > M.AirMaxTransit)) { g.OnStationAt = t; Log("called attack helicopter on station"); }
                if (Exfil || RadarSabotage.Down || (g.OnStationAt >= 0f && t - g.OnStationAt >= M.AirStation)) { Leave(g, t); return; }
            }
            if (!g.Alive || g.Returned) return;
            if (g.ChuteBy >= 0f)
            {
                if (t >= g.ChuteBy)
                {
                    g.ChuteBy = -1f; int forced = 0;
                    foreach (var a in g.Actors)
                    {
                        if (a == null || a.dead || a.parachuteDeployed) continue;
                        if (Physics.Raycast(a.CenterPosition(), Vector3.down, 6f, 2232321)) continue;     // already down
                        a.DeployParachute(); forced++;
                    }
                    if (forced > 0) Log("opened " + forced + " parachute(s)");
                }
                return;
            }
            if (g.Kind == M.Paras && !g.Landed)
            {
                if (g.Actors.Any(a => a != null && !a.dead && a.parachuteDeployed)) return;
                g.Landed = true;
                Log("paratroopers landed: " + g.Actors.Count(a => a != null && !a.dead) + "/" + g.Actors.Count + " alive, " + (t - g.Born).ToString("0") + " s after the jump");
            }
            if (!g.Hunting && g.Squad.AnyMemberHasSpottedTarget())
            {
                // The native patrol reaction (SpecOpsPatrol.SearchAndDestroy).
                g.Hunting = true;
                foreach (var ai in g.Squad.aiMembers) { ai.modifier.canSprint = true; ai.modifier.maxDetectionDistance = SpecOpsMode.ALERT_DETECTION_DISTANCE; }
                var o = new Order(Order.OrderType.Attack, null, null, enabled: true);
                o.targetSquad = so.attackerSquad;
                g.Squad.AssignOrder(o); g.Squad.SetAlert();
                Log(g.Kind + " support found the player: native search and destroy");
                return;
            }
            // SO-07: the native attack order always knows where the team is. Unseen for a while, they search instead.
            if (g.Hunting && g.Kind != M.Air && So07Threat.Searching && t - lastSeen > So07ThreatModel.LoseSight && !g.Squad.AnyMemberHasSpottedTarget())
            {
                g.Hunting = false; g.OrderSeenAt = lastSeen; g.Aim = lastKnown; g.Step = 0; g.Turn = (float)(rng.NextDouble() * 6.28); g.NextRefresh = t + So07ThreatModel.SearchStep;
                g.Squad.AssignOrder(MoveOrder(lastKnown));
                Log(g.Kind + " support lost sight of the player: searching the last known position");
                return;
            }
            if (t < g.NextRefresh) return;
            g.NextRefresh = t + M.Refresh;
            if (g.Kind != M.Air && t - Mathf.Max(lastSeen, g.Born) >= M.Lose)
            {
                g.Returned = true;
                var f = Nearest(g.Squad.Leader().actor.Position());
                g.Squad.AssignOrder(new Order(Order.OrderType.Defend, f, f, enabled: true));
                g.Squad.SetNotAlert(limitSpeed: true);
                Log(g.Kind + " support lost the player for " + M.Lose + " s: defends " + f.shortName);
            }
            else if (!g.Hunting && lastSeen > g.OrderSeenAt && (Ground(lastKnown, g.Aim) > ImAwarenessModel.Same || t - lastSeen < 3f && g.Squad.OrderIsDone())) { g.OrderSeenAt = lastSeen; g.Aim = lastKnown; g.Step = 0; g.Squad.AssignOrder(MoveOrder(lastKnown)); }
            else if (!g.Hunting && g.Kind == M.Paras && So07Threat.Searching && lastSeen > 0f && g.Step < So07ThreatModel.SearchSteps - 1)
            {
                g.NextRefresh = t + So07ThreatModel.SearchStep;
                ++g.Step;
                if (!AiTactics.SearchStep(g.Squad, lastKnown, g.Step)) g.Squad.AssignOrder(MoveOrder(So07Threat.SearchPoint(lastKnown, g.Step, g.Turn)));
            }
        }

        // ---------- green: paratroopers ----------
        internal static GameObject Plane()
        {
            if (prefabLooked) return plane;
            prefabLooked = true;
            try
            {
                GameObject mode = GameModeInfo.officialSkirmish != null ? GameModeInfo.officialSkirmish.prefab : null;
                if (mode == null && GameManager.instance.officialGameModes != null)
                    foreach (var gm in GameManager.instance.officialGameModes) if (gm != null && gm.prefab != null && gm.prefab.GetComponent<SkirmishMode>() != null) { mode = gm.prefab; break; }
                var sk = mode != null ? mode.GetComponent<SkirmishMode>() : null;
                plane = sk != null ? sk.airdropPrefab : null;
            }
            catch (Exception e) { Log("Skirmish plane not found: " + e.Message); }
            return plane;
        }

        static bool Down(Vector3 from, float len, out RaycastHit h) { return Physics.Raycast(new Ray(from, Vector3.down), out h, len, 2232321); }

        static bool FindDrop(Vector3 aim, out Vector3 q, out Vector3 dir, out string why)
        {
            q = aim; dir = Vector3.forward; why = "no spot";
            for (int i = 0; i < 16; i++)
            {
                var c = M.DropCandidate(F(aim), rng);
                float gap = So01Director.SnapWalkable(new Vector3(c[0], c[1], c[2]), out q);
                double yaw = rng.NextDouble() * Math.PI * 2;
                dir = new Vector3((float)Math.Cos(yaw), 0f, (float)Math.Sin(yaw));
                bool water = gap >= 0f && WaterLevel.IsInWater(q + Vector3.up * 0.3f);
                float roof = 0f, rise = 0f;
                RaycastHit h;
                if (Down(q + Vector3.up * M.DropHeight, M.DropHeight + 2f, out h)) roof = h.point.y - q.y;
                for (int k = -1; k <= 1; k += 2)
                {
                    // Both ends of the jump line; the push carries them on, so look a little further along.
                    var p = q + dir * (k < 0 ? -M.DropSpread * 0.5f : M.DropSpread);
                    if (Down(p + Vector3.up * M.DropHeight, M.DropHeight + 50f, out h)) rise = Mathf.Max(rise, h.point.y - q.y);
                }
                why = M.DropProblem(gap, water, roof, rise, Ground(q, aim), Ground(q, so.attackerSpawnPosition), Time.time - playStart);
                if (why == null) return true;
            }
            why = "no landing spot near the player (" + why + ")";
            return false;
        }

        static string StartDrop(Vector3 aim, float t)
        {
            Vector3 q, dir; string why = Room(M.Bots(M.Paras, density));
            if (why != null) return why;
            if (!FindDrop(aim, out q, out dir, out why)) return why;
            var p = Plane();
            if (p != null) OwnPlanes.Dress(UnityEngine.Object.Instantiate(p, q, Quaternion.LookRotation(dir)), PlaneSpec.An26);   // flies itself, own smoke and sound, removes itself after 30 s
            drops.Add(new Drop { Point = q, Dir = dir, JumpAt = t + M.JumpAfter });
            Log("paratroopers: plane " + (p != null ? "inbound" : "NOT available, jump without it") + ", drop " + Ground(q, aim).ToString("0") + " m from the last seen position, jump in " + M.JumpAfter + " s");
            return null;
        }

        static void Jump(Drop d, float t)
        {
            int n = M.Bots(M.Paras, density);
            var why = Room(n);
            if (why != null) { Log("paratroopers did not jump: " + why); return; }
            var made = new List<Actor>();
            Squad sq;
            try
            {
                var rot = Quaternion.LookRotation(d.Dir);
                var a0 = d.Point + Vector3.up * M.DropHeight - d.Dir * (M.DropSpread * 0.5f);
                for (int i = 0; i < n; i++)
                {
                    var a = ActorManager.instance.CreateAIActor(so.defendingTeam);
                    made.Add(a);
                    a.SpawnAt(a0 + d.Dir * (M.DropSpread * i / Mathf.Max(1, n - 1)), rot);
                    a.KnockOver(d.Dir * M.KnockForce);     // native: out of the plane, the AI opens the chute itself
                }
                sq = new Squad(made, Nearest(d.Point), MoveOrder(lastSeen >= 0f ? lastKnown : d.Point), null, 0f);
            }
            catch (Exception e) { RemoveAll(made, null); ledger.Disable("paratroopers: " + e.GetType().Name); Log("paratroopers FAILED: " + e); return; }
            Add(new Group { Kind = M.Paras, Name = "paratroopers: " + n + " jumped", Squad = sq, Actors = made, Aim = d.Point, ChuteBy = t + M.ForceChuteAfter }, t);
        }

        // ---------- yellow: vehicle ----------
        static Vehicle RollVehicle(out VehicleInfo info)
        {
            var apc = VehicleSpawner.VehicleSpawnType.Apc; var jeep = VehicleSpawner.VehicleSpawnType.JeepMachineGun;
            bool heavy = rng.NextDouble() < M.Of(M.ApcChance, density);
            foreach (var type in heavy ? new[] { apc, jeep } : new[] { jeep, apc })
            {
                info = GameManager.instance.gameInfo.team[so.defendingTeam].vehicleSlot[type].RollVehicle(RarityTier.Common, RarityTier.Common, RarityTier.Rare, rollHigherTiers: true);
                var v = info != null && info.prefab != null ? info.prefab.GetComponent<Vehicle>() : null;
                if (v != null && !(v is Helicopter) && !(v is Airplane) && !(v is Boat) && v.seats != null && v.seats.Count > 0 && v.seats.All(x => x != null)) { info = new VehicleInfo(OwnVehicles.Ours(info.prefab, so.defendingTeam), info.sourceMod); return info.prefab.GetComponent<Vehicle>(); }      // our own car instead of the game's
            }
            info = null;
            return null;
        }

        static bool FindStart(Vector3 aim, out Vector3 pos, out Quaternion rot)
        {
            pos = aim; rot = Quaternion.identity;
            var dist = roads.Select(r => Ground(r.Key, aim)).ToList();
            var blocked = roads.Select(r => Ground(r.Key, so.attackerSpawnPosition) < M.InsertionClear).ToList();
            for (int tries = 0; tries < 8; tries++)
            {
                int i = M.VehicleStart(dist, blocked);
                if (i < 0) return false;
                var p = roads[i].Key;
                bool taken = ActorManager.instance.vehicles.Any(v => v != null && Vector3.Distance(v.transform.position, p) < 9f);
                if (!taken && !So04Encounters.Seen(p)) { pos = p; rot = roads[i].Value; return true; }
                blocked[i] = true;
            }
            return false;
        }

        static string CreateVehicle(Vector3 aim, float t)
        {
            Vector3 pos; Quaternion rot; VehicleInfo info;
            var pre = RollVehicle(out info);
            if (pre == null) return "no jeep or APC in the army";
            if (!FindStart(aim, out pos, out rot)) return "no unseen vehicle start in range";
            int n = Math.Min(pre.seats.Count, M.VehicleCrew);
            var why = Room(n);
            if (why != null) return why;
            var made = new List<Actor>(); Vehicle v = null; Squad sq;
            try
            {
                v = UnityEngine.Object.Instantiate(info.prefab, pos + Vector3.up * 0.5f, rot).GetComponent<Vehicle>();
                Crew(v, Enumerable.Range(0, n), pos, rot, made);
                sq = new Squad(made, Nearest(pos), MoveOrder(aim), v, 0f);
            }
            catch (Exception e) { RemoveAll(made, v); ledger.Disable("vehicle: " + e.GetType().Name); Log("vehicle support FAILED: " + e); return "failed"; }
            Add(new Group { Kind = M.Vehicle, Name = "vehicle support: " + info.prefab.name + ", crew " + n + ", " + Ground(pos, aim).ToString("0") + " m out", Squad = sq, Actors = made, Vehicle = v, Aim = aim }, t);
            return null;
        }

        static void Crew(Vehicle v, IEnumerable<int> seats, Vector3 pos, Quaternion rot, List<Actor> made)
        {
            foreach (int i in seats)
            {
                var a = ActorManager.instance.CreateAIActor(so.defendingTeam);
                made.Add(a);
                a.SpawnAt(pos, rot);
                if (!a.EnterSeat(v.seats[i], kickOutOccupant: false)) throw new Exception("crew could not take seat " + i);
            }
        }

        // ---------- purple: attack helicopter ----------
        static string AirProblem()
        {
            if (So01Director.HeliUp || groups.Any(g => g.Kind == M.Air && g.Vehicle != null && !g.Vehicle.dead)) return "an attack helicopter is already up";
            try { if (GameManager.instance.gameInfo.team[so.defendingTeam].vehicleSlot[VehicleSpawner.VehicleSpawnType.AttackHelicopter].All().Any(x => x != null && x.prefab != null && x.prefab.GetComponent<Helicopter>() != null)) return null; }
            catch { }
            return "no attack helicopter in the army";
        }

        static string CreateAir(Vector3 aim, float t)
        {
            var why = AirProblem();
            if (why != null) return why;
            var info = GameManager.instance.gameInfo.team[so.defendingTeam].vehicleSlot[VehicleSpawner.VehicleSpawnType.AttackHelicopter].RollVehicle(RarityTier.Common, RarityTier.Common, RarityTier.Rare, rollHigherTiers: true);
            if (info != null && info.prefab != null) info = new VehicleInfo(OwnVehicles.Ours(info.prefab, so.defendingTeam), info.sourceMod);      // our own helicopter instead of the game's
            var pre = info != null && info.prefab != null ? info.prefab.GetComponent<Helicopter>() : null;
            if (pre == null || pre.seats == null || pre.seats.Count == 0 || pre.seats.Any(x => x == null)) return "no usable attack helicopter rolled";
            var seats = So01DirectorModel.HeliCrew(pre.seats.Select(x => x.HasAnyMountedWeapons()).ToList());
            why = Room(seats.Count);
            if (why != null) return why;
            double a = rng.NextDouble() * Math.PI * 2;
            var dir = new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a));
            var pos = aim + dir * M.AirDistance;
            pos.y = ExfilHelicopter.CalculateFlightAltitudeLimit(pos, aim) + 80f;
            var rot = Quaternion.LookRotation(-dir);
            var made = new List<Actor>(); Vehicle v = null; Squad sq;
            try
            {
                v = UnityEngine.Object.Instantiate(info.prefab, pos, rot).GetComponent<Vehicle>();
                Crew(v, seats, pos, rot, made);
                foreach (var c in made) ((AiActorController)c.controller).targetFlightHeight = 60f;
                sq = new Squad(made, Nearest(aim), MoveOrder(aim), v, 0f);
            }
            catch (Exception e) { RemoveAll(made, v); ledger.Disable("air: " + e.GetType().Name); Log("air support FAILED: " + e); return "failed"; }
            Add(new Group { Kind = M.Air, Name = "air support: " + info.prefab.name + ", crew " + made.Count, Squad = sq, Actors = made, Vehicle = v, Aim = aim }, t);
            return null;
        }

        static void Leave(Group g, float t)
        {
            g.LeftAt = t;
            if (g.Alive)
            {
                foreach (var ai in g.Squad.aiMembers) ai.modifier.maxDetectionDistance = -100000f;   // blind: it flies off
                var d = (g.Vehicle.transform.position - lastKnown).ToGround();
                if (d.sqrMagnitude < 1f) d = Vector3.forward;
                g.Squad.SetNotAlert(limitSpeed: false);
                g.Squad.AssignOrder(MoveOrder(g.Vehicle.transform.position + d.normalized * 3000f));
            }
            Log("called attack helicopter leaves (" + (Exfil ? "exfil called" : RadarSabotage.Down ? "their radar is destroyed" : "time up") + ")");
        }

        static void UpdateLeaving(Group g, float t)
        {
            if (g.Vehicle == null || g.Vehicle.dead) return;
            if (t - g.LeftAt < 90f && Ground(g.Vehicle.transform.position, lastKnown) < 2500f) return;
            if (g.Vehicle.seats.Any(s => s != null && s.occupant != null && s.occupant.team == so.attackingTeam)) return;   // never remove it under the player
            if (LocalPlayer.actor != null && Ground(g.Vehicle.transform.position, LocalPlayer.actor.Position()) < 600f) return;   // crash-landed or stuck nearby: leave it
            var v = g.Vehicle; g.Vehicle = null;
            RemoveAll(g.Actors, v);
            Log("called attack helicopter gone");
        }

        // ---------- queries for the director ----------
        public static string AlertGroup()
        {
            if (!active) return null;
            var g = groups.FirstOrDefault(x => x.LeftAt < 0f && x.Alive && x.Squad.isAlert);
            return g != null ? "called " + g.Kind + " support" : null;
        }

        public static string Summary()
        {
            if (!active) return "";
            return "; SO-06: special calls " + callsUp + " (created " + CallsMade + ", unanswered " + unanswered + "), flares stopped " + stopped
                + (groups.Count > 0 ? ", " + string.Join(", ", groups.Select(g => g.Kind + " " + g.Actors.Count(a => a != null && !a.dead) + "/" + g.Actors.Count + " alive").ToArray()) : "") + (broken ? ", STOPPED after a failure" : "");
        }
    }
}
