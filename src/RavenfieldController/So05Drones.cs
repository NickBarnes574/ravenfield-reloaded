// SO-05 Spec Ops drones (Nick 17 Dec 01:34 UTC; plan docs/so-05/SO-05_DRONES_PLAN.md; 01:52 UTC "all recommended
// with the exception that drones both player and enemy should be able to be shot down"). Rules: So05DroneModel (tested).
//
// The game has no drone (no class, prefab, weapon or sound in EA41), so the body, its flight and its buzz are ours:
// a model built from Unity primitives (no asset files) and a generated rotor loop. Everything else is native:
//   - the feed is the native camera override (FpsActorController.SetOverrideCamera, as Workshop scripts and the
//     bomber sight use); while you fly, the soldier's SteelInput is held at zero (Plugin hooks), the soldier stays put
//   - bombs and FPV blasts are the native Attack Boat mortar round (FS-01a allowlist) set off where the drone wants it
//     (native damage, friendly fire, kill credit to whoever flew it, 50 m alert); enemy bomb drones drop the army's
//     own frag grenade (native fuse, bounce, bots flee), falling back to the mortar round
//   - a drone is shootable: a native Destructible on its collider takes rifle hits like any destructible prop, and
//     explosions nearby damage it (ActorManager.Explode postfix)
//   - bots never target a drone natively (the AI targets Actors only), so D5 simulates it: bots that hear a drone look
//     at it (native SetOverrideLookTarget) and react as if under fire; alerted or hearing bots with a clear line roll
//     a small hit chance per second. Your squad does the same against enemy drones.
//   - tags are the existing Markers; reports reuse the SO-04 hunter-killer team; radio = the game's own dialog
// Player drones: Native and Enhanced Spec Ops, single player (co-op later, D9). Enemy drones: Enhanced only (already
// single player), started from So01Director. Logs: BepInEx/so05/drones-<time>.txt. A runtime exception stops the
// part that failed for this match (logged); drones already up are removed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;

namespace RavenfieldController
{
    internal static class So05Drones
    {
        const int Level = 4194305;                 // level geometry + terrain (native exfil mask)
        const int Sight = Level | (1 << 23);       // + smoke occluders (FS-01a: layer 23)
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        internal class Drone
        {
            public DroneType Type; public bool Enemy; public DroneSpec Spec; public string Name = "";
            public GameObject Go; public Transform Body, Cam; public Transform[] Rotors = new Transform[0]; public GameObject Payload; public Transform[] BombObjs = new Transform[0]; public Renderer[] Looks = new Renderer[0];
            public AudioSource Audio; public Destructible Hull; public float HullSeen;
            public Vector3 Vel; public float Yaw, Pitch, Used, Born, Ground;
            public bool Dead;
            // player
            public bool Auto, Released, Returning, Recalling; public Vector3 Target, Orbit; public float OrbitAngle; public int Bombs;
            // enemy
            public int State; public float At, Detect, LastReport = -999f, LastDrop = -999f, FollowUntil, GiveUp; public int Drops;
            public int Op = -1; public Actor Tgt; public float NextPick; public Actor Credit; public Vector3 Goal; public float GoalAt; public Vector3 Home; public bool Diving, Tagged, Glimpsed, Looking; public int Reports; public float BreakUntil = -999f;
            // IM-04: who has noticed it (until when) and who is shooting (since when), both sides
            public readonly Dictionary<AiActorController, float> Noticed = new Dictionary<AiActorController, float>(), Track = new Dictionary<AiActorController, float>();
            public float DodgeUntil, DodgeSide = 1f, LegAngle, LegEnd, PauseEnd = -1f, LoopEnd = -1f; public So05DroneModel.Leg Leg; public bool LegFollow;
            // SO-05d FPV flight (player FPV, hand flown)
            public bool Flying; public Quaternion Q = Quaternion.identity; public float Throttle;
            // 0.85.20.41: launch from your hands (third person, 10 ft climb); FPV hover/flight modes and arming
            public bool Launching, FpvFlight, Armed; public float LaunchT, Air, ArmedAt = -999f, ModeAt = -999f; public Vector3 LaunchFrom, LaunchFwd;
            public Vector3 Pos { get { return Go != null ? Go.transform.position : Vector3.zero; } }
        }

        // ================================================================ arming (as So03Drops.Arm)
        static GameModeParameters armedFor; static So05Settings armed;
        public static void Arm(GameModeParameters p, MatchSettings s)
        {
            try
            {
                bool specOps = p != null && p.gameMode != null && p.gameMode.name.Equals("spec ops", StringComparison.OrdinalIgnoreCase)
                    && p.gameMode.sourceMod != null && p.gameMode.sourceMod.isOfficialContent;
                bool fields = s != null && s.FieldsMode != null && p != null && p.gameMode != null && string.Equals(s.FieldsMode, p.gameMode.name, StringComparison.OrdinalIgnoreCase);
                armedFor = specOps ? p : null;
                armed = specOps ? So05Settings.From(fields ? s.Fields : null) : null;
            }
            catch (Exception e) { armedFor = null; armed = null; Plugin.Log.LogWarning("[SO05] arm failed: " + e.Message); }
        }
        static So05Settings ForThisMatch()
        {
            try { return armedFor != null && ReferenceEquals(GameManager.GameParameters(), armedFor) ? armed : null; } catch { return null; }
        }

        // ================================================================ match state
        static SpecOpsMode match;
        static bool playerBroken, enemyBroken;
        static string file;
        static So05Settings set;
        static readonly int[] left = new int[3];
        static Drone mine;
        internal static Transform PlayerDrone { get { return mine != null && !mine.Dead && mine.Go != null ? mine.Go.transform : null; } }   // IM-02: garrisons also react to it
        static readonly List<Drone> enemies = new List<Drone>();
        public static bool Piloting { get; private set; }
        public static bool FeedShowing { get { return lostUntil >= 0f; } }
        static float pilotHp, hitFlashUntil, pullBackAt = -1f, lostUntil = -1f, takingFireUntil, nextTag, nextSim, startedAt;
        static string lostWhy = "";
        static bool zoomToggle;
        static Camera feedCam;
        static readonly Dictionary<Actor, float> seen = new Dictionary<Actor, float>();
        static readonly Dictionary<AiActorController, float> looking = new Dictionary<AiActorController, float>();
        static readonly Dictionary<AiActorController, Drone> lookAt = new Dictionary<AiActorController, Drone>();

        class Blast { public Projectile P; public Vector3 At; public int Frame; }
        static readonly List<Blast> blasts = new List<Blast>();
        class Falling { public GameObject Go; public Vector3 Pos, Vel; public Actor Credit; public float Born; public bool Player; }
        static readonly List<Falling> falling = new List<Falling>();

        // enemy
        static So01Settings eset; static SpecOpsMode esetFor; static int density;
        static bool enemyReady;
        static readonly int[] enemyUsed = new int[3];
        static float alertSince = -1f, lastLaunch = -999f, nextLaunchCheck;
        // IM-03: the shared sighting (ImAwareness) instead of a scan of every soldier every frame.
        static Vector3 lastKnown { get { return ImAwareness.LastKnown; } }
        static bool haveLastKnown { get { return ImAwareness.HasLastKnown; } }
        public static string StealthBlock { get; private set; }

        static GameObject mortarRound, grenadeRound; static bool roundsLooked;
        static AudioClip buzz;
        static readonly List<KeyValuePair<string, string>> radio = new List<KeyValuePair<string, string>>();
        static float radioQueuedAt;

        static void Log(string s)
        {
            try
            {
                if (file == null)
                {
                    var dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "so05");
                    Directory.CreateDirectory(dir);
                    file = Path.Combine(dir, "drones-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
                    File.AppendAllText(file, "Ravenfield: Reloaded " + Plugin.Version + " SO-05 drones, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + "\n");
                }
                File.AppendAllText(file, "[" + DateTime.Now.ToString("HH:mm:ss", Inv) + "] " + s + "\n");
            }
            catch { }
        }

        static bool Coop() { try { return CoopBridge.Present && CoopBridge.Active; } catch { return false; } }

        static void Reset()
        {
            // Scene objects may already be destroyed here; cleanup failures must never stop the state reset below.
            try { StopPiloting("match ended", false); } catch { Piloting = false; }
            try { if (mine != null) Remove(mine); } catch { }
            foreach (var d in enemies) { try { Remove(d); } catch { } }
            foreach (var f in falling) { try { if (f.Go != null) UnityEngine.Object.Destroy(f.Go); } catch { } }
            try { CancelLooks(); } catch { looking.Clear(); lookAt.Clear(); }
            mine = null; owner = null; lastObsReport = -999f; enemies.Clear(); operators.Clear(); falling.Clear(); blasts.Clear(); seen.Clear(); radio.Clear();
            try { if (feedCam != null) UnityEngine.Object.Destroy(feedCam.gameObject); } catch { }
            feedCam = null;
            playerBroken = enemyBroken = false; zoomToggle = false; set = null; file = null; lostUntil = -1f; pullBackAt = -1f;
            for (int i = 0; i < 3; i++) { left[i] = 0; enemyUsed[i] = 0; kept[i].Clear(); }
            enemyReady = false; alertSince = -1f; lastLaunch = -999f; StealthBlock = null;
            roundsLooked = false; mortarRound = null; grenadeRound = null;
        }

        // From So01Director.Generate (Enhanced, single player): enemy drones for this match.
        public static void EnemyBegin(SpecOpsMode mode, So01Settings s)
        {
            if (mode == null || s == null || !s.Enhanced) return;
            eset = s; esetFor = mode; density = s.Density;
        }

        // Every frame from Plugin.Update.
        public static void Tick()
        {
            SpecOpsMode now = null;
            try
            {
                if (GameManager.instance != null && GameManager.instance.ingame && !GameManager.IsInMainMenu())
                    now = GameModeBase.activeGameMode as SpecOpsMode;
            }
            catch { now = null; }
            DroneJammers.Tick(now); SquadStealth.Tick(now);
            if (!ReferenceEquals(now, match))
            {
                // ReferenceEquals, not !=: by now the old SpecOpsMode is a destroyed Unity object and Unity's == calls it null,
                // which skipped Reset and carried enemy drone state into every later match (0.85.20.20 bug, fixed 0.85.20.21).
                if (!ReferenceEquals(match, null)) Reset();
                match = now;
                if (now != null) Begin(now);
            }
            if (match == null) return;
            if (GameManager.gameOver) { if (Piloting) StopPiloting("match over", false); return; }
            try
            {
                Blasts(); Fall();
                if (!playerBroken) UpdatePlayer();
            }
            catch (Exception e) { playerBroken = true; Log("PLAYER DRONES STOPPED for this match: " + e); Plugin.Log.LogWarning("[SO05] player drones stopped: " + e.Message); StopPiloting("error", false); if (mine != null) Remove(mine); mine = null; }
            try { if (!enemyBroken && eset != null && esetFor == match) UpdateEnemies(); }
            catch (Exception e) { enemyBroken = true; Log("ENEMY DRONES STOPPED for this match: " + e); Plugin.Log.LogWarning("[SO05] enemy drones stopped: " + e.Message); foreach (var d in enemies) Remove(d); enemies.Clear(); }
            try { SimFire(); Radio(Time.time); }
            catch (Exception e) { Log("simulated fire failed: " + e.Message); CancelLooks(); }
        }

        static void Begin(SpecOpsMode mode)
        {
            if (esetFor != mode) eset = null;
            set = ForThisMatch();
            startedAt = Time.time;
            if (set != null && set.On)
            {
                left[0] = set.Recon; left[1] = set.Bomb; left[2] = set.Fpv;
                Log("Spec Ops drones (yours): " + set + (Coop() ? " | co-op: player drones are single player only for now (D9), none offered" : " | single player"));
            }
            if (eset != null) Log("Enemy drones (Enhanced " + So01Settings.Densities[density] + "): observation " + (eset.DroneObs ? EnemyMax(DroneType.Recon) : 0)
                + ", bomb " + (eset.DroneBomb ? EnemyMax(DroneType.Bomb) : 0) + ", FPV " + (eset.DroneFpv ? EnemyMax(DroneType.Fpv) : 0));
        }

        public static bool Any { get { return match != null && !playerBroken && set != null && set.On && !Coop() && (left.Sum() > 0 || (mine != null && !mine.Dead)); } }

        internal static bool JammersOn { get { var s = ForThisMatch(); return Configured && s.Jammers; } }
        // SquadRoles: your side has drones this match.
        internal static bool Configured { get { var s = ForThisMatch(); return s != null && s.On && s.Recon + s.Bomb + s.Fpv > 0; } }

        // The soldier the drone belongs to while it is up: the squad's operator, or you (no specialists, or you have the kit).
        static Actor owner;
        // Drones flown back to the operator (27 Dec): the bombs each still carries, used first at the next launch.
        static readonly List<int>[] kept = { new List<int>(), new List<int>(), new List<int>() };

        // Nick, 27 Dec: an intact drone can fly back to its operator instead of being left or blown up.
        internal static void Recall()
        {
            if (mine == null || mine.Dead || mine.Launching || mine.Recalling) return;
            mine.Recalling = true; mine.Auto = false; mine.Returning = false; mine.Released = false;
            if (mine.Type == DroneType.Fpv) { mine.Armed = false; mine.FpvFlight = false; mine.Flying = false; }   // disarmed: it lands safely
            Log(mine.Name + ": returning to " + (owner == LocalPlayer.actor ? "you" : owner != null ? owner.name : "the operator"));
            Toast.Show(mine.Spec.Name + " returning");
        }

        static Vector3 RecallStep(Drone d, Actor op)
        {
            var hands = op.Position() + Vector3.up * 1.35f;
            var aim = hands; aim.y = So05DroneModel.RecallAim(Ground(d.Pos, hands), hands.y, d.Ground);
            if (Ground(d.Pos, hands) <= So05DroneModel.RecallLand && d.Pos.y - aim.y > 1f) return Toward(d, aim, So05DroneModel.RecallDescend * 2f, false);
            return Toward(d, aim, Ground(d.Pos, hands) > So05DroneModel.RecallLand ? d.Spec.Speed : So05DroneModel.RecallDescend * 2f, false);
        }

        static void Recover(Drone d)
        {
            int ti = (int)d.Type;
            left[ti]++;
            if (d.Type == DroneType.Bomb) kept[ti].Add(d.Bombs);
            Log(d.Name + " back with its operator" + (d.Type == DroneType.Bomb ? " (" + d.Bombs + " bombs left)" : "") + "; " + left[ti] + " left");
            if (Piloting) StopPiloting("drone recovered", false);
            Remove(d);
            mine = null;
            Toast.Show(d.Spec.Name + " recovered");
        }
        internal static Actor Owner { get { return mine != null && !mine.Dead ? owner : null; } }
        internal static void OwnerMoved(Actor a, Actor b) { if (owner == a) owner = b; else if (owner == b) owner = a; }
        internal static void BringDown(string why) { if (mine != null && !mine.Dead) Kill(mine, why, true); }

        // ================================================================ wheels
        // hasAt/at: the call-in wheel (binoculars) and the tactical map give a point the drone flies to on its own
        // (any stick input takes over); the squad wheel launches it over you.
        public static void AddItems(List<WheelItem> items, bool hasAt, Vector3 at)
        {
            if (ImInsertion.Riding) return;           // IM-05a: not before the mission is live
            if (!Any) return;
            var a = LocalPlayer.actor;
            if (mine != null && !mine.Dead)
            {
                items.Add(new WheelItem("Fly", () => StartPiloting(), "Back to the drone feed, " + (So05DroneModel.BatteryLeft(mine.Spec, mine.Used) * 100f).ToString("0") + "% battery") { Name = "Fly " + mine.Spec.Name, Icon = IconId.Drone, Enabled = a != null && !a.dead });
                if (!mine.Recalling && !mine.Launching) items.Add(new WheelItem("Return", () => Recall(), "Flies back and lands with " + (owner != null && owner != a ? "your operator" : "you") + "; you keep it" + (mine.Type == DroneType.Bomb ? " and its " + mine.Bombs + " bombs" : "")) { Name = "Return drone", Icon = TacticalArt.Art(TacticalArt.Move) });
                if (owner != null && owner != a) items.Add(new WheelItem("Land", () => BringDown("brought down"), "Your operator can move again; the drone is used up") { Name = "Bring down drone", Icon = TacticalArt.Art(TacticalArt.Move) });
                return;
            }
            foreach (DroneType t in new[] { DroneType.Recon, DroneType.Bomb, DroneType.Fpv })
            {
                int n = left[(int)t];
                if (n <= 0 && set.For(t) <= 0) continue;
                var type = t;
                string why = So05DroneModel.Unavailable(n, a != null && !a.dead, a != null && a.IsSeated(), false, Coop()) ?? SquadRoles.Block(SquadJob.Drone) ?? JamBlock();
                if (why == null && (t != DroneType.Recon) && Round(false) == null) why = "No explosive found in this game";
                items.Add(new WheelItem(So05DroneModel.Word(t), () => Launch(type, hasAt, at), So05DroneModel.Detail(t))
                {
                    Sub = why ?? (hasAt ? "flies to the marked point" : (SquadRoles.Holder(SquadJob.Drone) ?? a) != a ? "from your operator" : "lifts off over you"),
                    Enabled = why == null, Name = So05DroneModel.Of(t).Name, Badge = n.ToString(), Icon = t == DroneType.Recon ? TacticalArt.Art("role-scout") : t == DroneType.Bomb ? IconId.Bomb : IconId.Crosshair,
                });
            }
        }

        // It would lose the link in his hands.
        static string JamBlock()
        {
            var op = SquadRoles.Holder(SquadJob.Drone) ?? LocalPlayer.actor;
            return op != null && DroneJammers.Lost(op.Position()) ? (op == LocalPlayer.actor ? "Jammed here" : "Your operator is being jammed") : null;
        }

        // ================================================================ player drone
        static void Launch(DroneType t, bool hasAt, Vector3 at)
        {
            var a = LocalPlayer.actor;
            string why = So05DroneModel.Unavailable(left[(int)t], a != null && !a.dead, a != null && a.IsSeated(), mine != null && !mine.Dead, Coop()) ?? SquadRoles.Block(SquadJob.Drone) ?? JamBlock();
            if (why != null) { Toast.Show(why); return; }
            // You fly it, the squad's operator launches it (Nick, 26 Dec).
            var me = a; a = SquadRoles.Holder(SquadJob.Drone) ?? me;
            var fwd = a.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
            // 0.85.20.41: it leaves your hands (chest height, just in front), then climbs 10 ft before the feed starts.
            var start = a.Position() + Vector3.up * 1.35f + fwd * 0.75f;
            if (Physics.Linecast(a.Position() + Vector3.up * 1.35f, start + fwd * 0.3f, Level)) start = a.Position() + Vector3.up * 1.35f + fwd * 0.3f;
            var d = Build(t, false, start, a.team);
            d.Yaw = Quaternion.LookRotation(fwd).eulerAngles.y;
            d.Pitch = t == DroneType.Fpv ? So05DroneModel.FpvHoverPitch : 25f;
            d.Bombs = t == DroneType.Bomb ? So05DroneModel.BombsPerDrone : 0;
            if (kept[(int)t].Count > 0) { d.Bombs = kept[(int)t][0]; kept[(int)t].RemoveAt(0); }   // a drone that came back flies first
            // Bomb/recon: the autopilot climbs, then flies to the mark or holds; any stick takes over. FPV: starts in hover
            // (Nick, 25 Dec), unless launched at a marked point.
            d.Auto = t != DroneType.Fpv || hasAt;
            d.Target = hasAt ? at : a.Position();
            ShowBombs(d);
            mine = d; owner = a; ControlHints.Used(Hint.Drones);
            left[(int)t]--;
            Pda.Close(null);                          // launched from the PDA: straight to the feed
            try { if (TacticalScreen.Instance.IsOpen) TacticalScreen.Instance.Close(); } catch { }   // launched from the map: straight to the feed
            Log("launched " + d.Name + (hasAt ? " to the marked point " + Ground(start, at).ToString("0") + " m away" : (a == me ? " over the player" : " from " + a.name)) + "; " + left[(int)t] + " left");
            BeginLaunch(d, fwd);
        }

        // Bombs on the rack: the first n stay, the rest are gone (dropped).
        static void ShowBombs(Drone d)
        {
            for (int i = 0; i < d.BombObjs.Length; i++) if (d.BombObjs[i] != null) d.BombObjs[i].gameObject.SetActive(i < d.Bombs);
        }

        // 30 Dec (Nick: the camera clipped through the FPV): the feed never draws your own drone. Its renderers are
        // switched off just for the feed camera's render and back on after it, so everyone else still sees it.
        static bool cullHooked; static Drone hidden;
        static void HideOwn(Camera c)
        {
            if (c == null || c != feedCam || mine == null || mine.Dead || mine.Launching || hidden != null) return;
            hidden = mine;
            foreach (var r in mine.Looks) if (r != null) r.enabled = false;
        }
        static void ShowOwn(Camera c)
        {
            if (hidden == null || (c != null && c != feedCam)) return;
            foreach (var r in hidden.Looks) if (r != null) r.enabled = true;
            hidden = null;
        }

        static Camera FeedCam()
        {
            if (!cullHooked) { cullHooked = true; Camera.onPreCull += HideOwn; Camera.onPostRender += ShowOwn; }
            if (feedCam == null)
            {
                var go = new GameObject("Reloaded drone feed");
                feedCam = go.AddComponent<Camera>();
                var c = LocalPlayer.controller;
                var src = c != null && c.fpCamera != null ? c.fpCamera : Camera.main;
                if (src != null) feedCam.CopyFrom(src);
                feedCam.layerCullDistances = new float[32];      // nobody disappears with distance, as in SkyView
                feedCam.enabled = false;
            }
            return feedCam;
        }

        // 0.85.20.41 (Nick, 25 Dec): you see your soldier release the drone in third person and watch it rise 10 ft,
        // then the feed starts. Your soldier stands still meanwhile (Piloting blocks the soldier's input).
        static void BeginLaunch(Drone d, Vector3 fwd)
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (a == null || a.dead || c == null) return;
            d.Launching = true; d.LaunchT = 0f; d.LaunchFrom = d.Pos; d.LaunchFwd = fwd;
            try { owner.EmoteThrow(); } catch { }
            var cam = FeedCam();
            cam.transform.SetParent(null, false);
            cam.nearClipPlane = 0.1f;
            cam.fieldOfView = LaunchFov;
            LaunchCamera(d, owner);
            c.SetOverrideCamera(cam, CameraRenderOptions.DefaultThirdPerson);
            Piloting = true; d.Released = false;
            pilotHp = a.health; hitFlashUntil = 0f; pullBackAt = -1f; lostUntil = -1f;
            Log(d.Name + ": launching from " + (owner == a ? "your" : owner.name + "'s") + " hands");
        }

        const float LaunchFov = 60f;   // the launch shot: a plain third-person view (the game's default field of view)

        // Over the soldier's shoulder, looking at the drone as it rises; pulled in if a wall is behind you.
        static void LaunchCamera(Drone d, Actor a)
        {
            var right = Vector3.Cross(Vector3.up, d.LaunchFwd).normalized;
            var head = a.Position() + Vector3.up * 1.7f;
            var want = head - d.LaunchFwd * 3.2f + right * 0.9f + Vector3.up * 0.4f;
            RaycastHit h;
            if (Physics.SphereCast(head, 0.2f, (want - head).normalized, out h, Vector3.Distance(head, want), Level, QueryTriggerInteraction.Ignore))
                want = head + (want - head).normalized * Mathf.Max(0.4f, h.distance - 0.1f);
            feedCam.transform.position = want;
            feedCam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(head, d.Pos, 0.65f) - want);
        }

        static void LaunchStep(Drone d, Actor a, float dt)
        {
            d.LaunchT += dt;
            d.Go.transform.position = d.LaunchFrom + Vector3.up * So05DroneModel.LaunchOffset(d.LaunchT);
            d.Go.transform.rotation = Quaternion.Euler(0f, d.Yaw, 0f);
            d.Vel = Vector3.zero;
            float spin = d.LaunchT < So05DroneModel.LaunchHold ? 900f : 2600f;
            for (int i = 0; i < d.Rotors.Length; i++) if (d.Rotors[i] != null) d.Rotors[i].Rotate(0f, (i % 2 == 0 ? spin : -spin) * dt, 0f, Space.Self);
            if (d.Audio != null) d.Audio.pitch = d.LaunchT < So05DroneModel.LaunchHold ? 0.7f : 1f;
            if (feedCam != null) LaunchCamera(d, a);
            if (d.LaunchT >= So05DroneModel.LaunchSeconds)
            {
                d.Launching = false;
                RaycastHit g;
                d.Ground = Physics.Raycast(d.Pos + Vector3.up * 2f, Vector3.down, out g, 400f, Level) ? g.point.y : d.Pos.y - 3f;
                StartPiloting();
            }
        }

        static void StartPiloting()
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (mine == null || mine.Dead || a == null || a.dead || c == null) return;
            FeedCam();
            feedCam.transform.SetParent(mine.Cam, false);
            feedCam.transform.localPosition = Vector3.zero; feedCam.transform.localRotation = Quaternion.identity;
            feedCam.nearClipPlane = 0.05f;
            feedCam.fieldOfView = mine.Spec.Fov;
            c.SetOverrideCamera(feedCam, CameraRenderOptions.DefaultThirdPerson);
            Piloting = true; mine.Released = false;
            pilotHp = a.health; hitFlashUntil = 0f; pullBackAt = -1f; lostUntil = -1f;
            Log("feed on: flying " + mine.Name);
        }

        static void StopPiloting(string why, bool keepDrone)
        {
            if (!Piloting && lostUntil < 0f) return;
            Piloting = false; lostUntil = -1f; pullBackAt = -1f;
            if (mine != null) mine.Launching = false;
            try { if (LocalPlayer.controller != null && feedCam != null) LocalPlayer.controller.CancelOverrideCameraIfSetTo(feedCam); } catch { }
            if (feedCam != null) { feedCam.enabled = false; feedCam.transform.SetParent(null, false); }
            if (keepDrone && mine != null && !mine.Dead)
            {
                mine.Released = true; mine.Auto = false; mine.Orbit = mine.Pos; mine.OrbitAngle = 0f;
                if (mine.Type == DroneType.Recon) { RaycastHit h; if (Physics.Raycast(mine.Pos, Vector3.down, out h, 300f, Level)) mine.Orbit = h.point; }
            }
            Log("feed off: " + why);
        }

        // How far away it is for the radio, in signal units: the way to its operator, or a jammer near the drone.
        static float Link(Drone d, Actor op) { return Mathf.Max(op != null ? Vector3.Distance(d.Pos, op.CenterPosition()) / So05DroneModel.RangeScale(d.Type) : 0f, DroneJammers.Units(d.Pos)); }

        // The feed shows the last frame and static for a moment, then you're back in your soldier.
        static void FeedLost(string why)
        {
            if (!Piloting) return;
            Piloting = false;
            lostUntil = Time.time + 0.9f; lostWhy = why;
            if (feedCam != null) feedCam.transform.SetParent(null, true);
        }

        static void UpdatePlayer()
        {
            float t = Time.time, dt = Time.deltaTime;
            if (lostUntil >= 0f && t >= lostUntil) { lostUntil = 0f; Piloting = true; StopPiloting("feed lost: " + lostWhy, false); }
            var a = LocalPlayer.actor;
            if (mine == null) return;
            if (mine.Dead) { mine = null; return; }
            if (a == null || a.dead) { Kill(mine, "you went down", false); return; }
            if (owner == null || owner.dead) { Kill(mine, "your drone operator was killed", true); return; }
            var op = owner;                                    // signal, arming and return are measured from whoever launched it
            if (dt <= 0f) return;
            mine.Used += dt;
            if (So05DroneModel.BatteryLeft(mine.Spec, mine.Used) <= 0f) { Kill(mine, "battery empty", false); return; }
            if (CheckHull(mine)) return;
            float dist = Link(mine, op); bool jammed = DroneJammers.Lost(mine.Pos);
            if (mine.Recalling && !mine.Launching && So05DroneModel.Caught(Vector3.Distance(mine.Pos, op.Position() + Vector3.up * 1.35f))) { Recover(mine); return; }
            if (dist >= So05DroneModel.SignalLost && !mine.Returning && !mine.Recalling) 
            {
                mine.Returning = true; float away = Vector3.Distance(mine.Pos, op.CenterPosition());
                if (jammed) { if (mine.FpvFlight) SetFpvFlight(mine, false); if (!Piloting) Toast.Show("Your drone is being jammed: it flies out of there", 3.5f); }     // it comes out hovering
                Log(mine.Name + ": " + (jammed ? "jammed " : "signal lost ") + away.ToString("0") + " m away, flying back");
            }
            if (mine.Returning && dist <= So05DroneModel.SignalBack) { mine.Returning = false; mine.Auto = false; Log(mine.Name + ": signal back"); }
            if (mine.Type == DroneType.Fpv && !mine.Armed && So05DroneModel.FpvArmed(false, Mathf.Min(Vector3.Distance(mine.Pos, a.CenterPosition()), Vector3.Distance(mine.Pos, op.CenterPosition()))))
            { mine.Armed = true; mine.ArmedAt = t; Log(mine.Name + ": armed (" + So05DroneModel.FpvSafeDistance.ToString("0") + " m from you)"); }
            if (mine.Launching)
            {
                if (Piloting && !InputScope.Paused) LaunchStep(mine, op, dt);
                else if (!Piloting) mine.Launching = false;
                return;
            }

            Vector3 want;
            if (Piloting && !InputScope.Paused)
            {
                // D4: your soldier is hit: the feed flashes, and you're pulled back after 2 s.
                if (a.health < pilotHp - 0.5f) { hitFlashUntil = t + So05DroneModel.SoldierHitPullBack; if (pullBackAt < 0f) pullBackAt = t + So05DroneModel.SoldierHitPullBack; Log("your soldier was hit while flying (" + pilotHp.ToString("0") + " -> " + a.health.ToString("0") + ")"); }
                pilotHp = a.health;
                if (pullBackAt >= 0f && t >= pullBackAt) { StopPiloting("your soldier was hit", true); return; }
                want = PilotInput(mine, dt, a);
                if (mine.Dead || !Piloting) return;
                if (mine.Type == DroneType.Fpv && mine.FpvFlight && !mine.Auto && !mine.Returning && !mine.Recalling) { FpvFly(mine, dt); return; }
            }
            else want = Idle(mine, dt);
            if (mine.Recalling) want = RecallStep(mine, op);
            else if (mine.Returning && DroneJammers.Units(mine.Pos) > So05DroneModel.SignalBack) want = Toward(mine, DroneJammers.WayOut(mine.Pos), mine.Spec.Speed, true);
            else if (mine.Returning) want = Toward(mine, op.CenterPosition() + Vector3.up * 15f, mine.Spec.Speed, false);
            Move(mine, want, dt);
            if (!mine.Dead && mine.Type == DroneType.Recon && t >= nextTag) { nextTag = t + 0.25f; ReconTags(mine, 0.25f); }
        }

        static Vector3 Toward(Drone d, Vector3 p, float speed, bool keepHeight)
        {
            var to = p - d.Pos;
            if (keepHeight) to.y = 0f;
            float m = to.magnitude;
            if (m < 0.5f) return Vector3.zero;
            return to / m * Mathf.Min(speed, m * 1.5f);
        }

        static Vector3 AutoTarget(Drone d)
        {
            // Climb to launch height first, then cruise over the ground towards the mark, then hold there.
            var p = d.Target;
            float cruise = d.Type == DroneType.Fpv ? So05DroneModel.FpvCruiseHeight : So05DroneModel.CruiseHeight;
            if (Ground(d.Pos, p) > So05DroneModel.ArriveRadius) p.y = Mathf.Max(d.Ground + cruise, d.Target.y + cruise);
            else p.y = Mathf.Max(d.Target.y + cruise * 0.6f, d.Ground + So05DroneModel.MinHeight);
            if (d.Used < 2.5f) { p = d.Pos; p.y = d.Ground + So05DroneModel.LaunchHeight; }
            return p;
        }

        static Vector3 PilotInput(Drone d, float dt, Actor a)
        {
            Plugin.EnsurePolled();
            var pad = Plugin.Pad;
            bool kb = Application.isFocused;
            Vector2 ls = pad != null && pad.Connected ? pad.LeftStick : Vector2.zero, rs = pad != null && pad.Connected ? pad.RightStick : Vector2.zero;
            if (kb)
            {
                if (Input.GetKey(KeyCode.W)) ls.y += 1f; if (Input.GetKey(KeyCode.S)) ls.y -= 1f;
                if (Input.GetKey(KeyCode.D)) ls.x += 1f; if (Input.GetKey(KeyCode.A)) ls.x -= 1f;
            }
            ls = Vector2.ClampMagnitude(ls, 1f);
            // Vertical: RT up, LT down, analog (Nick, 25 Dec: same on every drone). Read as trigger values, never consumed:
            // 0.85.20.20 used held RB/LB and consumed them each frame, so a held bumper read as up after one frame.
            float climb = 0f;
            if (pad != null && pad.Connected) climb += pad.RightTrigger - pad.LeftTrigger;
            if (kb && Input.GetKey(KeyCode.Space)) climb += 1f;
            if (kb && Input.GetKey(KeyCode.LeftControl)) climb -= 1f;
            climb = Mathf.Clamp(climb, -1f, 1f);
            if (Mathf.Abs(climb) < 0.08f) climb = 0f;   // trigger rest noise; not a visual value
            // Zoom moved off LT (now down) to R3, a toggle; mouse keeps RMB hold.
            if (pad != null && pad.Pressed(Btn.RStick) && d.Type != DroneType.Fpv) zoomToggle = !zoomToggle;
            if (d.Type == DroneType.Fpv) zoomToggle = false;
            bool zoom = zoomToggle || (kb && Input.GetMouseButton(1));
            float lookScale = zoom ? 0.35f : 1f;
            bool handFpv = d.Type == DroneType.Fpv && d.FpvFlight && !d.Auto && !d.Returning && !d.Recalling;   // flight mode: FpvFly reads the sticks itself
            if (!handFpv)
            {
                d.Yaw += (rs.x * 110f * dt + (kb ? Input.GetAxis("Mouse X") * 2f : 0f)) * lookScale;
                // FPV hover: the camera is fixed (Nick, 25 Dec); RS only turns it.
                if (d.Type == DroneType.Fpv) d.Pitch = So05DroneModel.FpvHoverPitch;
                else d.Pitch = Mathf.Clamp(d.Pitch - (rs.y * 80f * dt + (kb ? Input.GetAxis("Mouse Y") * 2f : 0f)) * lookScale, -30f, 85f);
            }
            if (feedCam != null) feedCam.fieldOfView = Mathf.Lerp(feedCam.fieldOfView, zoom && d.Type != DroneType.Fpv ? So05DroneModel.ZoomFov : d.Spec.Fov, 10f * dt);

            bool action = (pad != null && pad.Pressed(Btn.RB)) || (kb && Input.GetMouseButtonDown(0));   // RB: tag / drop / detonate
            bool exit = (pad != null && pad.Pressed(Btn.B)) || (kb && Input.GetKeyDown(KeyCode.E));
            bool destruct = (pad != null && pad.Pressed(Btn.Y)) || (kb && Input.GetKeyDown(KeyCode.X));
            // FPV: X (keyboard Q) switches between hover and flight (Nick, 25 Dec).
            bool modeSwitch = d.Type == DroneType.Fpv && ((pad != null && pad.Pressed(Btn.X)) || (kb && Input.GetKeyDown(KeyCode.Q)));
            bool recall = (pad != null && pad.Pressed(Btn.A)) || (kb && Input.GetKeyDown(KeyCode.R));   // 27 Dec: back to the operator
            if (pad != null) { pad.Consume(Btn.B); pad.Consume(Btn.Y); pad.Consume(Btn.RB); pad.Consume(Btn.RStick); pad.Consume(Btn.X); pad.Consume(Btn.A); }
            if (recall) { if (d.Recalling) { d.Recalling = false; Log(d.Name + ": return cancelled"); } else Recall(); }
            if (d.Recalling && (ls.sqrMagnitude > 0.01f || Mathf.Abs(climb) > 0.01f || modeSwitch)) { d.Recalling = false; Log(d.Name + ": you took over from the return"); }

            if (ls.sqrMagnitude > 0.01f || Mathf.Abs(climb) > 0.01f || modeSwitch) { if (d.Auto) Log(d.Name + ": you took over from the autopilot"); d.Auto = false; }
            if (modeSwitch && !d.Returning) SetFpvFlight(d, !d.FpvFlight);
            if (exit) { StopPiloting("B: back to your soldier", true); return Vector3.zero; }
            if (destruct)
            {
                if (d.Type == DroneType.Fpv && d.Armed) Detonate(d, "self-destruct");
                else Kill(d, "self-destruct", true);
                return Vector3.zero;
            }
            if (action && DroneJammers.Lost(d.Pos)) Toast.Show("Jammed: no link to the drone");
            else if (action)
            {
                if (d.Type == DroneType.Recon) Markers.ToggleAtAim(Plugin.Instance.MaxMarkers);
                else if (d.Type == DroneType.Bomb) DropBomb(d);
                else if (d.Armed) { Detonate(d, "RB"); return Vector3.zero; }
                else Toast.Show("Not armed yet: fly " + So05DroneModel.FpvSafeDistance.ToString("0") + " m from your soldier");
            }
            if (d.Recalling) return Vector3.zero;   // UpdatePlayer flies it home
            if (d.Auto) return Toward(d, AutoTarget(d), d.Spec.Speed, false);
            if (handFpv) return Vector3.zero;   // flight mode: FpvFly
            // Hover (every drone, and the FPV's starting mode): LS moves, RS looks, RT/LT up and down.
            var yaw = Quaternion.Euler(0f, d.Yaw, 0f);
            bool fpv = d.Type == DroneType.Fpv;
            var v = yaw * new Vector3(ls.x, 0f, ls.y) * (fpv ? So05DroneModel.FpvHoverSpeed : d.Spec.Speed);
            v.y += climb * (fpv ? So05DroneModel.FpvHoverClimb : d.Spec.Climb);
            return v;
        }

        // Not being flown: the recon drone orbits and keeps tagging; the others hold where you left them.
        static Vector3 Idle(Drone d, float dt)
        {
            if (d.Auto) return Toward(d, AutoTarget(d), d.Spec.Speed, false);
            if (d.Released && d.Type == DroneType.Recon)
            {
                d.OrbitAngle += So05DroneModel.OrbitSpeed / So05DroneModel.OrbitRadius * dt * Mathf.Rad2Deg;
                var p = d.Orbit + Quaternion.Euler(0f, d.OrbitAngle, 0f) * Vector3.forward * So05DroneModel.OrbitRadius;
                p.y = d.Pos.y;
                var v = Toward(d, p, So05DroneModel.OrbitSpeed * 1.5f, true);
                var to = d.Orbit - d.Pos; to.y = 0f;
                if (to.sqrMagnitude > 1f) d.Yaw = Mathf.MoveTowardsAngle(d.Yaw, Quaternion.LookRotation(to).eulerAngles.y, 60f * dt);
                d.Pitch = Mathf.MoveTowards(d.Pitch, 50f, 30f * dt);
                return v;
            }
            return Vector3.zero;
        }

        static void Move(Drone d, Vector3 want, float dt)
        {
            d.Flying = false;
            float accel = d.Type == DroneType.Fpv && !d.Enemy ? (So05DroneModel.Easing(Time.time - d.ModeAt) ? So05DroneModel.FpvModeAccel * 1.6f : 45f) : 18f;
            d.Vel = Vector3.MoveTowards(d.Vel, want, accel * dt);
            var pos = d.Pos;
            var step = d.Vel * dt;
            float len = step.magnitude;
            if (len > 0.0001f)
            {
                RaycastHit h;
                if (Physics.SphereCast(pos, 0.3f, step / len, out h, len, Level, QueryTriggerInteraction.Ignore))
                {
                    float speed = d.Vel.magnitude;
                    if (d.Type == DroneType.Fpv && (d.Enemy || (d.Armed && speed > So05DroneModel.FpvArmSpeed))) { d.Go.transform.position = h.point + h.normal * 0.3f; Detonate(d, "hit " + h.collider.name + " at " + speed.ToString("0") + " m/s", -h.normal); return; }
                    if (speed > So05DroneModel.CrashSpeed && d.Type != DroneType.Fpv) { Kill(d, "crashed into " + h.collider.name + " at " + speed.ToString("0") + " m/s", true); return; }
                    step = step / len * Mathf.Max(0f, h.distance - 0.05f);
                    d.Vel = Vector3.ProjectOnPlane(d.Vel, h.normal) * 0.5f;
                }
            }
            var next = pos + step;
            RaycastHit g;
            float groundY = Physics.Raycast(next + Vector3.up * 50f, Vector3.down, out g, 400f, Level) ? g.point.y : next.y - 50f;
            try { groundY = Mathf.Max(groundY, WaterLevel.GetHeight()); } catch { }
            d.Ground = groundY;
            next.y = So05DroneModel.ClampHeight(next.y, groundY, d.Type);
            d.Go.transform.position = next;
            d.Go.transform.rotation = Quaternion.Euler(0f, d.Yaw, 0f);
            // Body tilt into the motion (look only; the camera stays level on its own pivot).
            var local = Quaternion.Inverse(d.Go.transform.rotation) * d.Vel;
            float tilt = d.Type == DroneType.Fpv ? 1.6f : 1.2f;
            d.Body.localRotation = Quaternion.Slerp(d.Body.localRotation, Quaternion.Euler(Mathf.Clamp(local.z * tilt, -30f, 30f), 0f, Mathf.Clamp(-local.x * tilt, -30f, 30f)), 6f * dt);
            if (d.Cam != null) d.Cam.localRotation = Quaternion.Euler(d.Pitch, 0f, 0f);
            float spin = 2400f + d.Vel.magnitude * 60f;
            for (int i = 0; i < d.Rotors.Length; i++) if (d.Rotors[i] != null) d.Rotors[i].Rotate(0f, (i % 2 == 0 ? spin : -spin) * dt, 0f, Space.Self);
            if (d.Audio != null)
            {
                d.Audio.pitch = 1f + Mathf.Clamp01(d.Vel.magnitude / Mathf.Max(1f, d.Spec.Speed)) * 0.35f + (d.Diving ? 0.35f : 0f);
                if (Time.frameCount % 20 == 0)
                {
                    try { var cp = GameManager.GetPlayerCameraPosition(); GameManager.UpdateSoundOutputGroupCombat(d.Audio, Vector3.Distance(cp, next), !Physics.Linecast(next, cp, Level)); } catch { }
                }
            }
            if (d.Type == DroneType.Fpv && !d.Dead && !d.Enemy && d.Armed) FpvProximity(d);
        }

        // ================================================================ 0.85.20.41: FPV hover and flight modes
        // Nick, 25 Dec: two modes rather than one combined scheme. Hover (the start) is the bomb drone's scheme (Move).
        // Flight flies like our planes (Standard scheme): LS up/down throttle (centre = cruise), LS left/right rudder,
        // RS pitch and roll; banking turns it, a dive speeds it up and a climb slows it. Keyboard: W/S throttle,
        // A/D roll, mouse pitch and rudder.
        static void SetFpvFlight(Drone d, bool flight)
        {
            if (d.FpvFlight == flight) return;
            d.FpvFlight = flight;
            d.ModeAt = Time.time;
            if (flight) SetFpvFlightInit(d);   // along the camera's view, from its current speed
            else
            {
                var e = d.Q.eulerAngles;
                d.Yaw = e.y;
                d.Pitch = So05DroneModel.FpvHoverPitch;
                d.Flying = false;   // Move eases it to a hover
            }
            Log(d.Name + ": " + (flight ? "flight" : "hover") + " mode");
        }

        static void FpvFly(Drone d, float dt)
        {
            var pad = Plugin.Pad;
            bool kb = Application.isFocused;
            bool padOk = pad != null && pad.Connected;
            Vector2 ls = padOk ? pad.LeftStick : Vector2.zero, rs = padOk ? pad.RightStick : Vector2.zero;
            float g = -Physics.gravity.y;
            if (!d.Flying) SetFpvFlightInit(d);

            float pitchIn = rs.y * (Plugin.Instance.InvertFlightPitch ? -1f : 1f), rollIn = rs.x, rudder = ls.x, throttle = ls.y;
            if (kb)
            {
                if (Input.GetKey(KeyCode.W)) throttle += 1f; if (Input.GetKey(KeyCode.S)) throttle -= 1f;
                if (Input.GetKey(KeyCode.D)) rollIn += 1f; if (Input.GetKey(KeyCode.A)) rollIn -= 1f;
                pitchIn -= Input.GetAxis("Mouse Y") * 0.5f;   // mouse forward = nose down, as the stick
                rudder += Input.GetAxis("Mouse X") * 0.4f;
            }
            pitchIn = Mathf.Clamp(pitchIn, -1f, 1f); rollIn = Mathf.Clamp(rollIn, -1f, 1f); rudder = Mathf.Clamp(rudder, -1f, 1f);

            var e = d.Q.eulerAngles;
            float bank = Mathf.DeltaAngle(0f, e.z);           // left wing up = positive (Unity z)
            float noseDown = Mathf.DeltaAngle(0f, e.x);       // nose below the horizon = positive
            float since = Time.time - d.ModeAt;
            bool easing = So05DroneModel.Easing(since);
            float rate = So05DroneModel.RateScale(since);
            float pr = So05DroneModel.Expo(pitchIn, 0.3f) * So05DroneModel.FpvPitchRate * rate * dt;
            float rr = So05DroneModel.Expo(rollIn, 0.3f) * So05DroneModel.FpvRollRate * rate * dt;
            float yr = rudder * So05DroneModel.FpvRudderRate * rate * dt - So05DroneModel.TurnRate(bank, Mathf.Max(d.Air, So05DroneModel.FpvStall), g) * dt;
            // Slow: the nose sinks towards the ground until it has speed again (not while it is still speeding up after a switch).
            if (d.Air < So05DroneModel.FpvStall && !easing) pr += (So05DroneModel.FpvStall - d.Air) * 6f * dt;
            d.Q = Quaternion.Euler(0f, yr, 0f) * d.Q * Quaternion.Euler(pr, 0f, -rr);
            e = d.Q.eulerAngles; noseDown = Mathf.DeltaAngle(0f, e.x);
            d.Yaw = e.y;

            float k = Mathf.Clamp01(since / So05DroneModel.FpvModeEase);
            d.Air = So05DroneModel.FlightSpeedStep(d.Air, So05DroneModel.FlightTargetSpeed(throttle), noseDown, g, dt,
                easing ? So05DroneModel.FpvModeAccel : So05DroneModel.FpvSpeedAccel, easing ? k : 1f);
            var fwd = d.Q * Vector3.forward;
            // The path follows the nose quickly (an arcade plane); below stall speed it also sinks.
            var wantVel = fwd * d.Air + (easing ? Vector3.zero : Vector3.down * Mathf.Max(0f, So05DroneModel.FpvStall - d.Air) * 0.8f);
            d.Vel = Vector3.Lerp(d.Vel, wantVel, 1f - Mathf.Exp(-(easing ? 2f + 4f * k : 6f) * dt));
            d.Throttle = Mathf.Clamp01((throttle + 1f) * 0.5f);

            // Move with the same collision rules as every drone: armed and fast detonates, otherwise it slides.
            var pos = d.Pos; var step = d.Vel * dt; float len = step.magnitude;
            if (len > 0.0001f)
            {
                RaycastHit h;
                if (Physics.SphereCast(pos, 0.3f, step / len, out h, len, Level, QueryTriggerInteraction.Ignore))
                {
                    float speed = d.Vel.magnitude;
                    if (d.Armed && speed > So05DroneModel.FpvArmSpeed) { d.Go.transform.position = h.point + h.normal * 0.3f; Detonate(d, "hit " + h.collider.name + " at " + speed.ToString("0") + " m/s", -h.normal); return; }
                    step = step / len * Mathf.Max(0f, h.distance - 0.05f);
                    d.Vel = Vector3.ProjectOnPlane(d.Vel, h.normal) * 0.5f;
                    d.Air = d.Vel.magnitude;
                }
            }
            var next = pos + step;
            RaycastHit gr;
            float groundY = Physics.Raycast(next + Vector3.up * 50f, Vector3.down, out gr, 400f, Level) ? gr.point.y : next.y - 50f;
            try { groundY = Mathf.Max(groundY, WaterLevel.GetHeight()); } catch { }
            d.Ground = groundY;
            float clamped = So05DroneModel.ClampHeight(next.y, groundY, d.Type);
            if (clamped != next.y && ((clamped > next.y && d.Vel.y < 0f) || (clamped < next.y && d.Vel.y > 0f))) d.Vel.y = 0f;
            next.y = clamped;
            d.Go.transform.position = next;
            d.Go.transform.rotation = d.Q;
            // Look only: the quad frame leans nose down along its path; the camera looks along the path.
            d.Body.localRotation = Quaternion.Slerp(d.Body.localRotation, Quaternion.Euler(So05DroneModel.FpvFlightBodyTilt, 0f, 0f), 6f * dt);
            if (d.Cam != null) d.Cam.localRotation = Quaternion.identity;
            float spin = 1500f + d.Throttle * 3500f;
            for (int i = 0; i < d.Rotors.Length; i++) if (d.Rotors[i] != null) d.Rotors[i].Rotate(0f, (i % 2 == 0 ? spin : -spin) * dt, 0f, Space.Self);
            if (d.Audio != null) d.Audio.pitch = 0.85f + Mathf.Clamp01(d.Air / So05DroneModel.Fpv.Speed) * 0.75f;
            if (!d.Dead && d.Armed) FpvProximity(d);
        }

        static void SetFpvFlightInit(Drone d)
        {
            d.Q = Quaternion.Euler(Mathf.Clamp(d.Pitch, -30f, 45f), d.Yaw, 0f);
            var hv = d.Vel; hv.y = 0f;
            d.Air = Mathf.Max(hv.magnitude, d.Vel.magnitude * 0.8f);   // 0.85.20.42: from its current speed, eased up (was a jump to 21 m/s)
            d.Flying = true;
        }

        static void FpvProximity(Drone d)
        {
            if (d.Vel.magnitude < 4f) return;
            var p = d.Pos;
            foreach (var x in ActorManager.instance.actors)
            {
                if (x == null || x.dead || x.team == match.attackingTeam) continue;
                if ((x.CenterPosition() - p).sqrMagnitude < 4f) { Detonate(d, "reached a soldier", x.CenterPosition() - p); return; }
            }
            foreach (var v in ActorManager.instance.vehicles)
            {
                if (v == null || v.dead || v.ownerTeam == match.attackingTeam) continue;
                if ((Markers.VehicleCenter(v) - p).sqrMagnitude > 100f) continue;
                foreach (var col in v.GetComponentsInChildren<Collider>())
                    if (col != null && col.enabled && !col.isTrigger && Vector3.Distance(col.ClosestPoint(p), p) < 1.5f) { Detonate(d, "hit " + VName(v), col.ClosestPoint(p) - p); return; }
            }
        }

        static string VName(Vehicle v) { return v == null ? "?" : v.name.Replace("(Clone)", "").Trim(); }

        // Recon (plan 3.3): enemies in view for 2 s within 150 m are tagged for 20 s (refreshed while seen).
        static void ReconTags(Drone d, float step)
        {
            var cam = d.Cam;
            if (cam == null) return;
            float half = (Piloting && feedCam != null ? feedCam.fieldOfView : 60f) * 0.5f + 5f;
            var fwd = cam.forward;
            var origin = cam.position;
            var keep = new HashSet<Actor>();
            foreach (var x in ActorManager.instance.actors)
            {
                if (x == null || x.dead || x.team == match.attackingTeam || x.team < 0) continue;
                var to = x.CenterPosition() - origin;
                if (to.magnitude > So05DroneModel.TagRange || Vector3.Angle(fwd, to) > half) continue;
                if (Physics.Linecast(origin, x.CenterPosition(), Sight)) continue;
                float s; seen.TryGetValue(x, out s); s += step; seen[x] = s; keep.Add(x);
                if (s >= So05DroneModel.TagSeconds)
                {
                    if (x.IsSeated() && x.seat.vehicle != null) Markers.TagTimed(null, x.seat.vehicle, So05DroneModel.TagLife, So05DroneModel.TagCap);
                    else Markers.TagTimed(x, null, So05DroneModel.TagLife, So05DroneModel.TagCap);
                }
            }
            foreach (var k in seen.Keys.Where(k => !keep.Contains(k)).ToList()) seen.Remove(k);
        }

        // ================================================================ munitions
        static GameObject Round(bool grenade)
        {
            if (!roundsLooked)
            {
                roundsLooked = true;
                try
                {
                    foreach (var v in ActorManager.instance.defaultVehiclePrefabs)
                    {
                        if (v == null) continue;
                        foreach (var w in v.GetComponentsInChildren<Mortar>(true))
                            if (w != null && w.configuration != null && w.configuration.projectilePrefab != null && w.configuration.projectilePrefab.GetComponent<ExplodingProjectile>() != null)
                            { if (mortarRound == null || w.configuration.projectilePrefab.name.IndexOf("Mortar", StringComparison.OrdinalIgnoreCase) >= 0) mortarRound = w.configuration.projectilePrefab; }
                    }
                }
                catch (Exception e) { Log("no mortar round: " + e.Message); }
                try
                {
                    var all = WeaponManager.instance.allWeapons.Where(x => x != null && x.prefab != null && x.prefab.GetComponent<ThrowableWeapon>() != null).ToList();
                    var frag = all.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("frag")) ?? all.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("grenade"));
                    var w = frag != null ? frag.prefab.GetComponent<Weapon>() : null;
                    if (w != null && w.configuration != null && w.configuration.projectilePrefab != null && w.configuration.projectilePrefab.GetComponent<GrenadeProjectile>() != null && w.configuration.projectilePrefab.name.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) < 0)
                        grenadeRound = w.configuration.projectilePrefab;
                }
                catch (Exception e) { Log("no frag grenade: " + e.Message); }
                Log("munitions: mortar round '" + (mortarRound != null ? mortarRound.name : "NONE") + "', grenade '" + (grenadeRound != null ? grenadeRound.name : "NONE") + "'");
            }
            return grenade ? (grenadeRound ?? mortarRound) : mortarRound;
        }

        // A native mortar round set off at a point (native explosion, sound, damage, alert, kill credit). It is fired
        // from `at` along `dir`: against a surface it hits it natively on its first frames (proper impact); in mid air
        // it is stopped where we want it two frames later, once its native Start has run (StopScripted = native Explode).
        static void Airburst(Vector3 at, Vector3 dir, Actor credit)
        {
            var prefab = Round(false);
            if (prefab == null) { Log("no mortar round: blast skipped at " + at); return; }
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.down;
            var p = ProjectilePoolManager.InstantiateProjectile(prefab, at, Quaternion.LookRotation(dir));
            if (p == null) { Log("mortar round failed to spawn"); return; }
            p.killCredit = credit; p.sourceWeapon = null;
            if (p.prefabInstanceId != 0) p.StartTravelling();
            blasts.Add(new Blast { P = p, At = at, Frame = Time.frameCount });
        }

        static void Blasts()
        {
            for (int i = blasts.Count - 1; i >= 0; i--)
            {
                var b = blasts[i];
                if (Time.frameCount < b.Frame + 2) continue;
                blasts.RemoveAt(i);
                if (b.P == null || !b.P.enabled) continue;   // already went off on contact
                b.P.transform.position = b.At;
                b.P.StopScripted(false);
            }
        }

        static void DropBomb(Drone d)
        {
            if (d.Bombs <= 0) { Toast.Show("No bombs left"); return; }
            d.Bombs--;
            GameObject go;
            var one = d.Bombs < d.BombObjs.Length ? d.BombObjs[d.Bombs] : null;
            if (one != null)
            {
                // That bomb on the rack falls (a copy at the same size); the rack shows the ones left.
                go = UnityEngine.Object.Instantiate(one.gameObject);
                go.SetActive(true);
                go.transform.localScale = d.Body.lossyScale;
                ShowBombs(d);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Strip(go);
                go.transform.localScale = new Vector3(0.09f, 0.11f, 0.09f);
                Paint(go, DroneGrey);
            }
            var f = new Falling { Go = go, Pos = d.Pos + Vector3.down * 0.25f, Vel = d.Vel, Credit = LocalPlayer.actor, Born = Time.time, Player = true };
            go.transform.position = f.Pos;
            falling.Add(f);
            float secs;
            var imp = So05DroneModel.Impact(new[] { f.Pos.x, f.Pos.y, f.Pos.z }, new[] { f.Vel.x, f.Vel.y, f.Vel.z }, d.Ground, -Physics.gravity.y, out secs);
            Log(d.Name + ": bomb away (" + d.Bombs + " left), " + (d.Pos.y - d.Ground).ToString("0") + " m up" + (imp != null ? ", lands in " + secs.ToString("0.0") + " s" : ""));
            if (d.Bombs == 0) Toast.Show("Last bomb gone. B to go back to your soldier");
        }

        static void Fall()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i];
                var prev = f.Pos;
                f.Vel += Physics.gravity * dt;
                var next = prev + f.Vel * dt;
                RaycastHit h; Vector3 at, dir = Vector3.down; bool hit = false;
                if (Physics.Linecast(prev, next, out h, ~((1 << 2) | (1 << 9)), QueryTriggerInteraction.Ignore) && !IsDrone(h.collider)) { at = h.point + h.normal * 0.3f; dir = -h.normal; hit = true; }
                else
                {
                    float water = -9999f; try { water = WaterLevel.GetHeight(); } catch { }
                    if (next.y <= water) { at = new Vector3(next.x, water + 0.2f, next.z); hit = true; } else at = next;
                }
                if (hit || Time.time - f.Born > 15f)
                {
                    falling.RemoveAt(i);
                    if (f.Go != null) UnityEngine.Object.Destroy(f.Go);
                    if (hit) { Airburst(at, dir, f.Credit); Log((f.Player ? "your" : "enemy") + " bomb hit " + (h.collider != null ? h.collider.name : "the water")); }
                    continue;
                }
                f.Pos = next;
                if (f.Go != null) { f.Go.transform.position = next; f.Go.transform.rotation = Quaternion.LookRotation(f.Vel.sqrMagnitude > 0.01f ? f.Vel : Vector3.down) * Quaternion.Euler(-90f, 0f, 0f); }   // nose (-Y) leads
            }
        }

        static bool IsDrone(Collider c)
        {
            if (c == null) return false;
            if (mine != null && mine.Go != null && c.transform.IsChildOf(mine.Go.transform)) return true;
            foreach (var d in enemies) if (d.Go != null && c.transform.IsChildOf(d.Go.transform)) return true;
            return false;
        }

        // FPV blast (D7): the native round where the drone is; a vehicle it hit takes the road-mine damage on top
        // (unarmored destroyed, armored left at about 40%).
        static void Detonate(Drone d, string why) { Detonate(d, why, Vector3.zero); }
        static void Detonate(Drone d, string why, Vector3 toward)
        {
            if (d.Dead) return;
            var at = d.Pos;
            if (toward.sqrMagnitude < 0.01f) toward = d.Vel.sqrMagnitude > 1f ? d.Vel.normalized : Vector3.down;
            Actor credit = d.Enemy ? d.Credit : LocalPlayer.actor;
            Vehicle hitV = null; float best = 3f;
            foreach (var v in ActorManager.instance.vehicles)
            {
                if (v == null || v.dead) continue;
                if ((Markers.VehicleCenter(v) - at).sqrMagnitude > 144f) continue;
                foreach (var col in v.GetComponentsInChildren<Collider>())
                {
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    float dd = Vector3.Distance(col.ClosestPoint(at), at);
                    if (dd < best) { best = dd; hitV = v; }
                }
            }
            Kill(d, "detonated (" + why + ")", false);
            Airburst(at, toward, credit);
            // Direct hit on soldiers on foot: lethal (the mortar airburst alone left the player at about half health).
            foreach (var x in ActorManager.instance.actors.ToList())
            {
                try
                {
                    if (x == null || x.dead || !So05DroneModel.FpvKills(Vector3.Distance(x.CenterPosition(), at), x.IsSeated())) continue;
                    // Scripted: the Spec Ops player's hero armor caps any one hit at 40 (0.85.20.28-31 left you alive); Scripted skips
                    // that cap but still respects real invulnerability.
                    var kill = new DamageInfo(DamageInfo.DamageSourceType.Scripted, credit, null);
                    kill.healthDamage = 10000f; kill.point = x.CenterPosition(); kill.direction = toward.normalized;
                    x.Damage(kill);
                    Log("  FPV direct hit: " + (x == LocalPlayer.actor ? "you" : x.name) + (x.dead ? " killed" : " survived"));
                }
                catch (Exception e) { Log("  FPV direct hit failed: " + e.Message); }
            }
            if (hitV != null && !hitV.dead)
            {
                bool armored = hitV.armorDamagedBy == Vehicle.ArmorRating.AntiTank;
                float before = hitV.health;
                var info = new DamageInfo(DamageInfo.DamageSourceType.Explosion, credit, null);
                info.healthDamage = So04EncounterModel.MineDamage(hitV.health, hitV.maxHealth, armored);
                hitV.Damage(info);
                Log("  FPV hit " + VName(hitV) + (armored ? " (armored)" : "") + ": health " + before.ToString("0") + " -> " + (hitV.dead ? "destroyed" : hitV.health.ToString("0")) + " of " + hitV.maxHealth.ToString("0"));
            }
        }

        // ================================================================ damage to drones
        // True when the drone died this frame. Bullets hit the native Destructible; explosions come through OnExplosion.
        static bool CheckHull(Drone d)
        {
            if (d.Hull == null) return false;
            if (d.Hull.health < d.HullSeen - 0.01f)
            {
                var src = d.Hull.lastDamageEvent.sourceActor;
                Log(d.Name + " hit by " + (src == null ? "something" : src == LocalPlayer.actor ? "you" : src.team == match.attackingTeam ? "your side" : "the enemy") + ": " + Mathf.Max(0f, d.Hull.health).ToString("0") + "/" + d.Spec.Hp.ToString("0"));
                d.HullSeen = d.Hull.health;
                if (!d.Enemy) takingFireUntil = Time.time + 1.5f;
                else if (d.Hull.health > 0f && !d.Hull.isDead) React(d, src);
            }
            if (d.Hull.health > 0f && !d.Hull.isDead) return false;
            if (d.Enemy && d.Type == DroneType.Fpv) Detonate(d, "shot down");
            else Kill(d, "shot down", true);
            return true;
        }

        // IM-04: an enemy drone that is hit jinks and climbs. Badly damaged, it goes home. An FPV just keeps coming.
        static void React(Drone d, Actor src)
        {
            if (d.Type == DroneType.Fpv) return;
            d.DodgeUntil = Time.time + So05DroneModel.DodgeSeconds; d.DodgeSide = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            if (!So05DroneModel.Leaves(d.Type, d.Hull.health, d.Spec.Hp)) return;
            d.Goal = src != null ? src.Position() : haveLastKnown ? lastKnown : d.Home;       // it flies away from there
            Leave(d, Time.time, "damaged");
        }

        // Every enemy movement except the FPV dive goes through here.
        static void Fly(Drone d, Vector3 v, float dt)
        {
            float t = Time.time;
            if (t < d.DodgeUntil)
            {
                var ahead = new Vector3(v.x, 0f, v.z); ahead = ahead.sqrMagnitude > 0.1f ? ahead.normalized : Quaternion.Euler(0f, d.Yaw, 0f) * Vector3.forward;
                float side = d.DodgeSide * ((int)((d.DodgeUntil - t) / So05DroneModel.DodgeFlip) % 2 == 0 ? 1f : -1f);
                v = Vector3.ClampMagnitude(v + Vector3.Cross(Vector3.up, ahead) * side * d.Spec.Speed + Vector3.up * d.Spec.Climb, d.Spec.Speed * 1.3f);
            }
            Move(d, v, dt);
        }

        static void Hurt(Drone d, float amount, Actor src, DamageInfo.DamageSourceType type)
        {
            if (d.Dead || d.Hull == null || d.Hull.isDead) return;
            var info = new DamageInfo(type, src, null);
            info.healthDamage = amount;
            d.Hull.Damage(info);
        }

        internal static void OnExplosion(ExplosionInfo info)
        {
            if (match == null) return;
            float r = info.configuration != null ? info.configuration.damageRange * 1.2f : 6f;
            float dmg = info.configuration != null ? info.configuration.damage : 200f;
            foreach (var d in Live())
            {
                float dist = Vector3.Distance(d.Pos, info.point);
                if (dist > r) continue;
                Hurt(d, dmg * (1f - dist / r), info.sourceActor, DamageInfo.DamageSourceType.Explosion);
            }
        }

        static IEnumerable<Drone> Live()
        {
            if (mine != null && !mine.Dead) yield return mine;
            foreach (var d in enemies) if (!d.Dead) yield return d;
        }

        // D5: bots react to drones they can hear, and alerted or hearing bots with a clear line have a small chance per
        // second to hit one. Defenders against yours, your side's AI against the enemy's.
        static void SimFire()
        {
            float t = Time.time;
            foreach (var k in looking.Where(x => x.Key == null || t >= x.Value || !lookAt.ContainsKey(x.Key) || lookAt[x.Key].Dead).Select(x => x.Key).ToList())
            {
                try { if (k != null) k.CancelOverrideLookTarget(); } catch { }
                looking.Remove(k); lookAt.Remove(k);
            }
            if (t < nextSim) return;
            nextSim = t + So05DroneModel.FireTick;
            var busy = new HashSet<AiActorController>();         // one drone per soldier at a time
            foreach (var d in Live().ToList())
            {
                if (d.Dead) continue;
                var near = new List<KeyValuePair<float, AiActorController>>();
                foreach (var x in ActorManager.instance.actors)
                {
                    if (x == null || x.dead || !x.aiControlled || x.team != (d.Enemy ? match.attackingTeam : match.defendingTeam)) continue;
                    var ai = x.controller as AiActorController;
                    if (ai == null || busy.Contains(ai)) continue;
                    var eye = x.CenterPosition() + Vector3.up * 0.5f;
                    float dist = Vector3.Distance(eye, d.Pos);
                    if (dist > So05DroneModel.FireRange) continue;
                    bool hears = dist <= d.Spec.Hearing, knows = d.Noticed.ContainsKey(ai) && d.Noticed[ai] >= t, clear = false;
                    if (!hears && !knows)
                    {
                        // The roll comes first: most soldiers then need no line check.
                        if (UnityEngine.Random.value >= So05DroneModel.NoticeChance(dist, d.Spec.Hearing, ai.IsAlert()) * So05DroneModel.FireTick) continue;
                        if (Physics.Linecast(eye, d.Pos, Sight)) continue;
                        clear = true;
                    }
                    if (!knows)
                    {
                        if (hears) try { ai.MarkTakingFireFrom((d.Pos - eye).normalized); } catch { }
                        if (!d.Enemy) Log("an enemy " + (hears ? "heard " : "saw ") + d.Name + " at " + dist.ToString("0") + " m");
                    }
                    if (hears || !knows) d.Noticed[ai] = t + So05DroneModel.NoticeSeconds;
                    if (clear || !Physics.Linecast(eye, d.Pos, Sight)) near.Add(new KeyValuePair<float, AiActorController>(dist, ai));
                }
                near.Sort((a, b) => a.Key.CompareTo(b.Key));
                var shooters = So05DroneModel.Shooters(near.Select(n => n.Value), d.Track.Keys);
                foreach (var gone in d.Track.Keys.Where(k => !shooters.Contains(k)).ToList()) d.Track.Remove(gone);
                foreach (var ai in shooters)
                {
                    busy.Add(ai);
                    if (!d.Track.ContainsKey(ai)) d.Track[ai] = t;
                    if (!looking.ContainsKey(ai)) { try { ai.SetOverrideLookTarget(d.Go.transform); looking[ai] = t + So05DroneModel.LookSeconds; lookAt[ai] = d; } catch { } }
                    if (d.Dead || t - d.Track[ai] < So05DroneModel.TrackSeconds) continue;
                    float dist = near.First(n => n.Value == ai).Key;
                    float p = So05DroneModel.HitChance(dist, d.Vel.magnitude, d.Pos.y - d.Ground);
                    if (UnityEngine.Random.value >= p * So05DroneModel.FireTick) continue;
                    d.Noticed[ai] = t + So05DroneModel.NoticeSeconds;
                    Hurt(d, So05DroneModel.HitDamage, ai.actor, DamageInfo.DamageSourceType.Projectile);
                    Log((d.Enemy ? "your side shot " : "an enemy shot ") + d.Name + " from " + dist.ToString("0") + " m (chance " + (p * 100f).ToString("0") + "%/s, " + d.Vel.magnitude.ToString("0") + " m/s)");
                }
            }
            if (mine != null && !mine.Dead) CheckHull(mine);
            foreach (var d in enemies.ToList()) if (!d.Dead) CheckHull(d);
        }

        static void CancelLooks()
        {
            foreach (var k in looking.Keys.ToList()) { try { if (k != null) k.CancelOverrideLookTarget(); } catch { } }
            looking.Clear(); lookAt.Clear();
        }

        // ================================================================ death and removal
        static void Kill(Drone d, string why, bool fall)
        {
            if (d.Dead) return;
            d.Dead = true;
            Log(d.Name + " lost: " + why + " (" + (d.Enemy ? Time.time - d.Born : d.Used).ToString("0") + " s up)");
            if (d == mine)
            {
                if (Piloting) FeedLost(why);
                Toast.Show(d.Spec.Name + ": " + why);
            }
            foreach (var k in lookAt.Where(x => x.Value == d).Select(x => x.Key).ToList())
            { try { if (k != null) k.CancelOverrideLookTarget(); } catch { } looking.Remove(k); lookAt.Remove(k); }
            if (d.Go == null) return;
            if (d.Audio != null) d.Audio.Stop();
            if (fall)
            {
                // Falls out of the sky: the same collider, now a real body, gone after a few seconds.
                var rb = d.Go.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = false; rb.useGravity = true; rb.velocity = d.Vel; rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f; }
                if (d.Cam != null && feedCam != null && feedCam.transform.parent == d.Cam) feedCam.transform.SetParent(null, true);
                UnityEngine.Object.Destroy(d.Go, 6f);
            }
            else Remove(d);
        }

        static void Remove(Drone d)
        {
            d.Dead = true;
            if (feedCam != null && d.Cam != null && feedCam.transform.parent == d.Cam) feedCam.transform.SetParent(null, true);
            if (d.Go != null) UnityEngine.Object.Destroy(d.Go);
        }

        // ================================================================ the drone body (Unity primitives, no assets)
        // Model paint reuses the dark design tokens (no new colors): body Interactive, rotors Background.
        static readonly Color DroneGrey = Theme.Interactive, RotorGrey = Theme.Background;

        static void Strip(GameObject go) { var c = go.GetComponent<Collider>(); if (c != null) UnityEngine.Object.Destroy(c); }
        static void Paint(GameObject go, Color c) { var r = go.GetComponent<Renderer>(); if (r != null) r.material.color = c; }

        static GameObject Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, Vector3 euler)
        {
            var go = GameObject.CreatePrimitive(t);
            Strip(go);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(euler);
            Paint(go, c);
            return go;
        }

        static Drone Build(DroneType t, bool enemy, Vector3 at, int team)
        {
            var spec = enemy ? So05DroneModel.EnemyOf(t) : So05DroneModel.Of(t);
            var d = new Drone { Type = t, Enemy = enemy, Spec = spec, Born = Time.time, Name = spec.Name };
            var root = new GameObject("Reloaded " + spec.Name);
            root.transform.position = at;
            d.Go = root;
            // SO-05d: our own code-built models (DroneMeshes). Slightly larger than life so they read at game distances.
            float size = t == DroneType.Fpv ? 1.6f : t == DroneType.Bomb ? 1.15f : enemy ? 2.4f : 1.9f;
            var lightCol = team == 1 ? Theme.TeamRaven : team == 0 ? Theme.TeamEagle : Theme.TeamNeutral;   // team light: yours vs theirs
            var parts = DroneMeshes.Build(t, root.transform, size, lightCol);
            d.Body = parts.Body; d.Rotors = parts.Rotors; d.Payload = parts.Payload; d.BombObjs = parts.Bombs;
            d.Looks = root.GetComponentsInChildren<Renderer>(true);
            // The camera pivot sits on the root (not the tilting body) at the model's camera position.
            var cam = new GameObject("camera").transform; cam.SetParent(root.transform, false); cam.localPosition = parts.CamMount.localPosition * size;
            d.Cam = cam;
            size = t == DroneType.Fpv ? 0.8f : enemy && t == DroneType.Recon ? 1.5f : 1f;   // collider scale as before
            // Layer 1: bullets hit it (not in the projectile ignore list) but the level masks we fly by don't see it.
            root.layer = 1;
            var sc = root.AddComponent<SphereCollider>(); sc.radius = (enemy ? 0.6f : 0.45f) * size;
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; rb.mass = 2f;
            // Native destructible: rifle hits damage it like any shootable prop (and show the native hit marker).
            var hull = root.AddComponent<Destructible>();
            hull.health = spec.Hp; hull.armorDamagedBy = Vehicle.ArmorRating.SmallArms; hull.smallArmsMultiplier = 1f; hull.heavyArmsMultiplier = 1f; hull.antiTankMultiplier = 1f;
            hull.activateOnDeath = new GameObject[0]; hull.disableOnDeath = new GameObject[0]; hull.showHitIndicator = true; hull.onlyTakesDamageFromPlayer = false;
            d.Hull = hull; d.HullSeen = spec.Hp;
            var src = root.AddComponent<AudioSource>();
            src.clip = Buzz(); src.loop = true; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f; src.maxDistance = Mathf.Max(30f, spec.Hearing * 2.2f); src.volume = enemy && t == DroneType.Fpv ? 0.8f : 0.55f; src.dopplerLevel = 0.6f;
            src.Play();
            d.Audio = src;
            return d;
        }

        // A generated rotor buzz (no asset): a few detuned saw harmonics with a little noise, one second, looped.
        static AudioClip Buzz()
        {
            if (buzz != null) return buzz;
            const int rate = 22050;
            var data = new float[rate];
            var rng = new System.Random(5);
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                p1 += 180f / rate; p2 += 184f / rate; p3 += 361f / rate;
                float s = (p1 % 1f) * 2f - 1f + ((p2 % 1f) * 2f - 1f) * 0.8f + ((p3 % 1f) * 2f - 1f) * 0.35f;
                s += ((float)rng.NextDouble() * 2f - 1f) * 0.12f;
                s *= 1f + 0.15f * Mathf.Sin(2f * Mathf.PI * 30f * i / rate);   // blade beat
                data[i] = s * 0.18f;
            }
            buzz = AudioClip.Create("Reloaded drone buzz", data.Length, 1, rate, false);
            buzz.SetData(data, 0);
            return buzz;
        }

        static float Ground(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        // ================================================================ enemy drones (Enhanced only)
        static Vector3 PlayerAim(out Vehicle v)
        {
            v = null;
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return haveLastKnown ? lastKnown : match.attackerSpawnPosition;
            if (a.IsSeated() && a.seat.vehicle != null) { v = a.seat.vehicle; return Markers.VehicleCenter(v); }
            return a.CenterPosition();
        }

        static bool ExfilApproach()
        {
            if (!So01Director.Bool(match, "exfiltrationSpawned")) return false;
            var ex = So01Director.Field(match, "exfil");
            var o = ex != null ? So01Director.Field(ex, "onApproach") : null;
            return o is bool && (bool)o;
        }

        static bool NearLz(Vector3 p)
        {
            // Before the extraction is called its landing place is still (0, 0, 0): anyone near the middle of the map counted
            // as "at the landing zone", and attack drones turned back right after launch (0.85.20.47 log).
            if (!So01Director.Bool(match, "exfiltrationSpawned")) return false;
            var ex = So01Director.Field(match, "exfil");
            var lzo = ex != null ? So01Director.Field(ex, "landingPosition") : null;
            return lzo is Vector3 && Ground((Vector3)lzo, p) < So05DroneModel.LzSafe;
        }

        static void UpdateEnemies()
        {
            float t = Time.time;
            if (!So01Director.Bool(match, "gameIsRunning")) return;
            if (!enemyReady) SetupEnemies();
            // Alerted = some defender saw one of the player's side in the last 90 s.
            float unseen = t - ImAwareness.LastSeen;
            if (alertSince < 0f && unseen < 1f) { alertSince = t; Log("enemy alerted (a defender spotted your side)"); }
            else if (alertSince >= 0f && unseen > 90f) { alertSince = -1f; Log("enemy alert faded (90 s without contact)"); }
            CheckOperators();
            if (t >= nextLaunchCheck)
            {
                nextLaunchCheck = t + 1f;
                if (operators.Any(o => !o.Lost && (o.A == null || o.A.dead))) AssignOperators(haveLastKnown ? lastKnown : match.attackerSpawnPosition);
                TryLaunch(t, DroneType.Bomb); TryLaunch(t, DroneType.Fpv);
            }
            foreach (var d in enemies.ToList())
            {
                if (d.Dead) continue;
                if (CheckHull(d)) continue;
                switch (d.Type)
                {
                    case DroneType.Recon: Observer(d, t); break;
                    case DroneType.Bomb: Bomber(d, t); break;
                    default: Kamikaze(d, t); break;
                }
            }
            enemies.RemoveAll(d => d.Dead && d.Go == null);
        }

        // ---------------------------------------------------------------- drone operators (26 Dec)
        // Nick: dedicated drone operators instead of every enemy having drones. A few native defenders (never garrison
        // soldiers, which can be taken away while unseen) are operators. Each flies one drone at a time; when one dies,
        // their drone in the air falls and they launch no more.
        internal class Operator { public Actor A; public string Name = ""; public bool Lost; public int Index; }
        static readonly List<Operator> operators = new List<Operator>();

        internal static IEnumerable<Actor> OperatorActors() { foreach (var o in operators) if (o.A != null) yield return o.A; }   // for their gear

        static bool Busy(Operator o) { return enemies.Any(e => !e.Dead && e.Op == o.Index); }

        static bool InGarrison(Actor x)
        {
            foreach (var g in So01Director.garrisons) if (g.Actors != null && g.Actors.Contains(x)) return true;
            return false;
        }

        // Unassigned slots take the defender closest to where drones are wanted, from different squads where possible.
        static void AssignOperators(Vector3 near)
        {
            foreach (var o in operators)
            {
                if (o.Lost || (o.A != null && !o.A.dead)) continue;
                Actor best = null; float bd = float.MaxValue;
                foreach (var x in ActorManager.instance.actors)
                {
                    if (x == null || x.dead || x.team != match.defendingTeam || !x.aiControlled || x.IsSeated()) continue;
                    if (operators.Any(q => q.A == x) || InGarrison(x) || RoleGear.HasRadioPack(x)) continue;     // the officer has his own job (and pack)
                    if (Ground(x.Position(), match.attackerSpawnPosition) < So05DroneModel.OperatorFromInsertion) continue;
                    var ai = x.controller as AiActorController;
                    if (ai == null || ai.squad == null) continue;
                    float dd = Ground(x.Position(), near);
                    if (operators.Any(q => q.A != null && !q.A.dead && (q.A.controller as AiActorController) != null && (q.A.controller as AiActorController).squad == ai.squad)) dd += 400f;
                    if (dd < bd) { bd = dd; best = x; }
                }
                if (best == null) return;
                o.A = best; o.Name = best.name;
                Log("drone operator " + (o.Index + 1) + ": " + o.Name + " (" + Ground(best.Position(), match.attackerSpawnPosition).ToString("0") + " m from your insertion)");
            }
        }

        static void CheckOperators()
        {
            foreach (var o in operators)
            {
                if (o.Lost || o.A == null || !o.A.dead) continue;
                o.Lost = true;
                Log("drone operator " + (o.Index + 1) + " " + o.Name + " killed: no more drones from them");
                foreach (var d in enemies.ToList()) if (!d.Dead && d.Op == o.Index) Kill(d, "its operator was killed", true);
                Say("p eyes", "Their drone operator is down.");
            }
        }

        static int EnemyMax(DroneType type) { return So07Threat.Drones(type, So05DroneModel.Count(So05DroneModel.Table(type), density)); }

        static void SetupEnemies()
        {
            enemyReady = true;
            int ops = So05DroneModel.Count(So05DroneModel.Operators, density);
            bool any = (eset.DroneObs && EnemyMax(DroneType.Recon) > 0) || (eset.DroneBomb && EnemyMax(DroneType.Bomb) > 0) || (eset.DroneFpv && EnemyMax(DroneType.Fpv) > 0);
            operators.Clear();
            if (any) for (int i = 0; i < ops; i++) operators.Add(new Operator { Index = i });
            int n = eset.DroneObs ? EnemyMax(DroneType.Recon) : 0;
            var centres = new List<KeyValuePair<string, Vector3>>();
            foreach (var g in So01Director.garrisons) if (g.Spawn != null) centres.Add(new KeyValuePair<string, Vector3>("garrison " + g.Name, g.Spawn.transform.position));
            try { if (match.activeScenarios != null) foreach (var sc in match.activeScenarios) if (sc != null && sc.spawn != null) centres.Add(new KeyValuePair<string, Vector3>("objective " + sc.spawn.shortName, sc.spawn.transform.position)); } catch { }
            centres = centres.Where(c => Ground(c.Value, match.attackerSpawnPosition) > 250f).ToList();
            if (n > 0 && centres.Count == 0) { Log("skip observation drones: no garrison or objective flag more than 250 m from insertion"); n = 0; }
            for (int i = 0; i < n; i++)
            {
                int op = So05DroneModel.ObsOperator(i, operators.Count);
                if (op < 0) { Log("observation drone " + (i + 1) + " stays grounded: every operator already flies one"); continue; }
                var c = centres[i % centres.Count];
                AssignOperators(c.Value);
                if (operators[op].A == null) { Log("observation drone " + (i + 1) + " stays grounded: no defender to fly it"); continue; }
                var at = c.Value + Vector3.up * So05DroneModel.ObsHeight + Quaternion.Euler(0f, i * 137f, 0f) * Vector3.forward * So05DroneModel.ObsOrbit;
                var d = Build(DroneType.Recon, true, at, match.defendingTeam);
                d.Home = c.Value; d.OrbitAngle = i * 137f; d.State = 0; d.LegAngle = i * 137f;
                d.Op = op; d.Credit = operators[op].A;
                enemies.Add(d); enemyUsed[0]++;
                Log("observation drone " + (i + 1) + " up over " + c.Key + ", flown by " + operators[op].Name);
            }
            Round(true);
        }

        static void Orbit(Drone d, Vector3 centre, float radius, float height, float dt)
        {
            d.OrbitAngle += d.Spec.Speed / radius * dt * Mathf.Rad2Deg;
            var p = centre + Quaternion.Euler(0f, d.OrbitAngle, 0f) * Vector3.forward * radius;
            RaycastHit g;
            float gy = Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out g, 500f, Level) ? g.point.y : centre.y;
            p.y = Mathf.Max(gy, centre.y) + height;
            var v = Toward(d, p, d.Spec.Speed, false);
            if (v.sqrMagnitude > 0.1f) d.Yaw = Mathf.MoveTowardsAngle(d.Yaw, Quaternion.LookRotation(new Vector3(v.x, 0f, v.z).sqrMagnitude > 0.01f ? new Vector3(v.x, 0f, v.z) : Vector3.forward).eulerAngles.y, 90f * dt);
            Fly(d, v, dt);
        }

        // IM-04: an observation drone flies changing legs across its area, with short loops and pauses of at most 3 s.
        static void Roam(Drone d, Vector3 centre, bool follow, float t, float dt)
        {
            if (d.Leg == null || d.LegFollow != follow || t > d.LegEnd)
            {
                d.Leg = So05DroneModel.NextLeg(d.LegAngle, follow, new[] { UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value });
                d.LegAngle = d.Leg.Angle; d.LegFollow = follow; d.LegEnd = t + So05DroneModel.LegLimit; d.PauseEnd = d.LoopEnd = -1f;
            }
            if (t < d.LoopEnd) { Orbit(d, centre, d.Leg.Radius, d.Leg.Height, dt); return; }
            if (t < d.PauseEnd) { Fly(d, Vector3.zero, dt); return; }
            if (d.LoopEnd > 0f || d.PauseEnd > 0f) { d.LegEnd = 0f; Fly(d, d.Vel, dt); return; }        // done here: next leg
            var p = centre + Quaternion.Euler(0f, d.Leg.Angle, 0f) * Vector3.forward * d.Leg.Radius;
            RaycastHit g;
            float gy = Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out g, 500f, Level) ? g.point.y : centre.y;
            p.y = Mathf.Max(gy, centre.y) + d.Leg.Height;
            if (Ground(d.Pos, p) < So05DroneModel.LegReached)
            {
                if (d.Leg.Loop > 0f) { d.LoopEnd = t + d.Leg.Loop; d.OrbitAngle = d.Leg.Angle; }
                else d.PauseEnd = t + d.Leg.Pause;
                d.LegEnd = t + So05DroneModel.LegLimit;
            }
            var v = Toward(d, p, d.Spec.Speed, false);
            if (d.Pos.y - d.Ground < 20f) v.y = Mathf.Max(v.y, d.Spec.Climb);                            // a hill in the way
            var flat = new Vector3(v.x, 0f, v.z);
            if (flat.sqrMagnitude > 0.1f) d.Yaw = Mathf.MoveTowardsAngle(d.Yaw, Quaternion.LookRotation(flat).eulerAngles.y, 90f * dt);
            Fly(d, v, dt);
        }

        // D6: an observation drone that sees you for 3 s reports you: the defenders near you are alerted, SO-04 sends its
        // hunter-killer team (where the density allows one), stealth victory is lost. It then follows your last
        // known position for a minute, reporting again every 20 s while it sees you.
        static void Observer(Drone d, float t)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Leaving(d, dt)) return;
            Vehicle v;
            var aim = PlayerAim(out v);
            bool alive = LocalPlayer.actor != null && !LocalPlayer.actor.dead;
            bool sees = alive && t >= d.BreakUntil && So05DroneModel.ObsCanSee(V3(d.Pos), V3(aim)) && !Physics.Linecast(d.Pos + Vector3.down * 0.5f, aim, Sight);
            d.Detect = sees ? d.Detect + dt : Mathf.Max(0f, d.Detect - dt * 0.5f);
            // IM-03: a short look is only a rough hint. Guards nearby get suspicious, nobody is alerted.
            if (!sees) d.Glimpsed = false; else if (d.Detect >= 1f && !d.Glimpsed) { d.Glimpsed = true; ImAwareness.Glimpse(aim); }
            if (d.Detect >= So05DroneModel.ObsDetect && t - d.LastReport >= So05DroneModel.ObsReport) Report(d, aim, t);
            if (t < d.FollowUntil && haveLastKnown) Roam(d, lastKnown, true, t, dt);
            else if (haveLastKnown && t >= d.BreakUntil && So05DroneModel.ObsLooks(Ground(d.Home, lastKnown), t - ImAwareness.LastSeen))
            {
                if (!d.Looking) { d.Looking = true; Log(d.Name + " goes to look at a contact " + Ground(d.Pos, lastKnown).ToString("0") + " m away"); }
                Roam(d, lastKnown, true, t, dt);
            }
            else { d.Looking = false; Roam(d, d.Home, false, t, dt); }
        }

        static float lastObsReport = -999f;
        static void Report(Drone d, Vector3 at, float t)
        {
            bool call = So05DroneModel.ObsCalls(t - lastObsReport);
            lastObsReport = t;
            if (t - d.LastReport > So05DroneModel.ObsFollow) d.Reports = 0;
            d.LastReport = t; d.Detect = 0f; d.FollowUntil = t + So05DroneModel.ObsFollow; d.Reports++;
            ImAwareness.DroneSighting(at);
            if (alertSince < 0f) alertSince = t;
            int alerted = 0;
            foreach (var x in ActorManager.instance.actors)
            {
                if (x == null || x.dead || x.team != match.defendingTeam || !x.aiControlled) continue;
                var ai = x.controller as AiActorController;
                if (ai == null || ai.squad == null || ai.squad.isAlert) continue;
                if (Vector3.Distance(x.Position(), at) > 200f) continue;
                try { ai.squad.SetAlert(); alerted++; } catch { }
            }
            if (StealthBlock == null) StealthBlock = d.Name + " reported you";
            Log(d.Name + " REPORTED the player at " + at + ": " + alerted + " squad member(s) within 200 m alerted; stealth victory lost");
            So04Encounters.DroneReport(at);
            if (call) Say("p eyes", "Enemy drone overhead, it's spotted you! Expect company.");
            if (So05DroneModel.ObsBreaksOff(d.Reports))
            {
                d.Reports = 0; d.FollowUntil = t; d.BreakUntil = t + So05DroneModel.ObsBreak;
                Log(d.Name + " breaks off to its own flag for " + So05DroneModel.ObsBreak.ToString("0") + " s after " + So05DroneModel.ObsReportsInARow + " reports");
            }
        }

        static void TryLaunch(float t, DroneType type)
        {
            bool on = type == DroneType.Bomb ? eset.DroneBomb : eset.DroneFpv;
            if (!on || EnemyMax(type) <= enemyUsed[(int)type]) return;
            var a = LocalPlayer.actor;
            if (a == null || a.dead || !haveLastKnown) return;
            var aim = lastKnown;                         // IM-03: they launch at the last contact, not at you
            bool exposed = !Physics.Raycast(aim + Vector3.up * 1.5f, Vector3.up, 30f, Level);
            int inAir = enemies.Count(e => !e.Dead && e.Type != DroneType.Recon);
            var why = So05DroneModel.LaunchProblem(type, density, true, enemyUsed[(int)type], inAir, alertSince >= 0f, alertSince >= 0f ? t - alertSince : 0f, t - lastLaunch, ExfilApproach(), NearLz(aim), exposed, EnemyMax(type), So07Threat.DroneCooldown);
            if (why != null) return;
            // Only from a drone operator (26 Dec), the closest free one in range of the contact.
            Operator op = null; float best = float.MaxValue;
            foreach (var o in operators)
            {
                if (o.Lost || o.A == null || o.A.dead || o.A.IsSeated()) continue;
                float dd = Vector3.Distance(o.A.Position(), aim);
                if (!So05DroneModel.OperatorCanLaunch(true, Busy(o), dd) || dd >= best) continue;
                best = dd; op = o;
            }
            if (op == null) return;
            var from = op.A;
            lastLaunch = t;
            var d = Build(type, true, from.Position() + Vector3.up * 3f, match.defendingTeam);
            d.Credit = from; d.Op = op.Index; d.Home = from.Position(); d.State = 0; d.Goal = aim; d.GoalAt = ImAwareness.LastSeen;
            enemies.Add(d); enemyUsed[(int)type]++;
            Log((type == DroneType.Bomb ? "bomb" : "FPV") + " drone launched by operator " + op.Name + " " + best.ToString("0") + " m from the last contact (" + enemyUsed[(int)type] + "/" + EnemyMax(type) + ")");
            if (type == DroneType.Fpv) Say("p eyes", "FPV drone inbound! Shoot it down or get under cover!");
            else Say("p eyes", "Enemy drone with explosives heading your way.");
        }

        static void Leave(Drone d, float t, string why)
        {
            if (d.State == 9) return;
            d.State = 9; d.Diving = false;
            Log(d.Name + " leaving: " + why);
        }

        static bool Leaving(Drone d, float dt)
        {
            if (d.State != 9) return false;
            Vehicle v;
            var away = d.Pos - d.Goal; away.y = 0f;
            if (away.sqrMagnitude < 1f) away = Vector3.forward;
            var target = d.Pos + away.normalized * 50f; target.y = d.Ground + 60f;
            Fly(d, Toward(d, target, d.Spec.Speed, false), dt);
            if (Ground(d.Pos, PlayerAim(out v)) > So05DroneModel.LeaveDistance) { Log(d.Name + " left the area"); Remove(d); }
            return true;
        }

        // 27 Dec (Nick: attack drones only ever went after the player): it picks the best target it can see among your
        // whole side, players and AI, every 2 s (So05DroneModel.TargetScore). Nothing in sight: it heads for the player
        // (the contact search in Find takes it to the last known position).
        static Vector3 PickTarget(Drone d, float t, out Vehicle v)
        {
            v = null;
            bool keep = d.Tgt != null && !d.Tgt.dead && (d.Diving || t < d.NextPick);
            if (!keep)
            {
                d.NextPick = t + So05DroneModel.TargetRepick;
                Actor best = null; float bs = 0f;
                var side = ActorManager.instance.actors.Where(x => x != null && !x.dead && x.team == match.attackingTeam).ToList();
                foreach (var x in side)
                {
                    var p = TargetPoint(x);
                    float dist = Vector3.Distance(d.Pos, p);
                    if (dist > ImAwarenessModel.DroneSight || VehicleKits.Jammed(p) || Physics.Linecast(d.Pos + Vector3.down * 0.5f, p, Sight)) continue;
                    bool seated = x.IsSeated() && x.seat.vehicle != null;
                    bool armored = seated && x.seat.vehicle.armorDamagedBy == Vehicle.ArmorRating.AntiTank;
                    bool roofed = Physics.Raycast(p + Vector3.up * 1.5f, Vector3.up, 30f, Level) || (seated && x.seat.enclosed);
                    int near = 0;
                    foreach (var y in side) if (y != x && (TargetPoint(y) - p).sqrMagnitude < 36f) near++;
                    float sc = So05DroneModel.TargetScore(d.Type == DroneType.Fpv, dist, near, seated, armored, roofed, x == LocalPlayer.actor, x == d.Tgt);
                    if (sc > bs) { bs = sc; best = x; }
                }
                if (best != d.Tgt && best != null) Log(d.Name + " picks " + Who(best) + " as its target");
                d.Tgt = best;
            }
            if (d.Tgt == null) return PlayerAim(out v);
            if (d.Tgt.IsSeated() && d.Tgt.seat.vehicle != null) v = d.Tgt.seat.vehicle;
            return TargetPoint(d.Tgt);
        }

        static Vector3 TargetPoint(Actor x) { return x.IsSeated() && x.seat.vehicle != null ? Markers.VehicleCenter(x.seat.vehicle) : x.CenterPosition(); }
        static string Who(Actor x) { return x == null ? "nobody" : x == LocalPlayer.actor ? "the player" : x.name; }
        static bool SideAlive() { return ActorManager.instance.actors.Any(x => x != null && !x.dead && x.team == match.attackingTeam); }

        // IM-03: an attack drone flies to the last contact and has to find you with its own camera. True = it sees you now.
        static bool Find(Drone d, Vector3 aim, float t, float dt)
        {
            bool sees = Vector3.Distance(d.Pos, aim) <= ImAwarenessModel.DroneSight && !VehicleKits.Jammed(aim) && !Physics.Linecast(d.Pos + Vector3.down * 0.5f, aim, Sight);
            if (sees) { d.Goal = aim; d.GoalAt = t; d.GiveUp = 0f; return true; }
            if (ImAwareness.LastSeen > d.GoalAt) { d.Goal = lastKnown; d.GoalAt = ImAwareness.LastSeen; }     // someone else sees you
            if (!d.Diving && Ground(d.Pos, d.Goal) < ImAwarenessModel.Same)
            {
                d.GiveUp += dt;
                if (d.GiveUp > ImAwarenessModel.DroneSearch) Leave(d, t, "found nobody at the last known position");
            }
            return false;
        }

        static void Bomber(Drone d, float t)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Leaving(d, dt)) return;
            if (!SideAlive()) { Leave(d, t, "nobody left to attack"); return; }
            if (ExfilApproach()) { Leave(d, t, "extraction inbound"); return; }
            Vehicle v;
            var aim = PickTarget(d, t, out v);
            bool sees = Find(d, aim, t, dt);
            if (d.State == 9) return;
            if (!sees && Ground(d.Pos, d.Goal) < ImAwarenessModel.Same) { d.At = t + So05DroneModel.BombHover; Orbit(d, d.Goal, 15f, So05DroneModel.BombHeight, dt); return; }
            aim = d.Goal;
            // IM-04: between drops it circles instead of waiting above you.
            if (d.Drops > 0 && t - d.LastDrop < So05DroneModel.BombInterval - So05DroneModel.BombReturn) { d.At = t + So05DroneModel.BombHover; Orbit(d, aim, So05DroneModel.BombLoop, So05DroneModel.BombHeight + 5f, dt); return; }
            var above = aim; above.y = Mathf.Max(aim.y, d.Ground) + So05DroneModel.BombHeight;
            float flat = Ground(d.Pos, aim);
            if (flat > So05DroneModel.WeaveFrom) above += Vector3.Cross(Vector3.up, (aim - d.Pos).normalized) * Mathf.Sin((t - d.Born) * 0.9f) * So05DroneModel.WeaveWidth;
            if (flat > 4f) { Fly(d, Toward(d, above, d.Spec.Speed, false), dt); d.At = t + So05DroneModel.BombHover; return; }
            Fly(d, Toward(d, above, 3f, false), dt);
            if (!sees) return;
            if (t < d.At || t - d.LastDrop < So05DroneModel.BombInterval) return;
            d.LastDrop = t; d.Drops++; d.At = t + So05DroneModel.BombHover;
            DropEnemy(d);
            if (d.Drops >= So05DroneModel.BombDrops) Leave(d, t, "out of grenades");
        }

        static void DropEnemy(Drone d)
        {
            var g = Round(true);
            if (g == null) return;
            if (g.GetComponent<GrenadeProjectile>() != null)
            {
                var p = ProjectilePoolManager.InstantiateProjectile(g, d.Pos + Vector3.down * 0.4f, Quaternion.LookRotation(Vector3.down));
                if (p == null) return;
                p.killCredit = d.Credit != null && !d.Credit.dead ? d.Credit : null; p.sourceWeapon = null;
                if (p.prefabInstanceId != 0) p.StartTravelling();
                Log(d.Name + " dropped a grenade (" + d.Drops + "/" + So05DroneModel.BombDrops + ") " + (d.Pos.y - d.Ground).ToString("0") + " m up");
            }
            else
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule); Strip(go); go.transform.localScale = new Vector3(0.09f, 0.11f, 0.09f); Paint(go, DroneGrey);
                var f = new Falling { Go = go, Pos = d.Pos + Vector3.down * 0.3f, Vel = d.Vel, Credit = d.Credit, Born = Time.time, Player = false };
                falling.Add(f);
                Log(d.Name + " dropped a bomb (no frag grenade in this game) (" + d.Drops + "/" + So05DroneModel.BombDrops + ")");
            }
        }

        static void Kamikaze(Drone d, float t)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Leaving(d, dt)) return;
            if (!SideAlive()) { Leave(d, t, "nobody left to attack"); return; }
            Vehicle v; RaycastHit rise;
            var aim = PickTarget(d, t, out v);
            if (ExfilApproach() || NearLz(aim)) { Leave(d, t, "extraction"); return; }
            bool sees = Find(d, aim, t, dt);
            if (d.State == 9) return;
            aim = d.Goal;                                // out of sight in the dive: it hits where it last saw you
            float dist = Vector3.Distance(d.Pos, aim);
            if (sees && !d.Diving && dist <= So05DroneModel.FpvDiveAt)
            {
                d.Diving = true;   // no automatic marker (Nick, 25 Dec: enemy drones must be spotted by you, not for you)
                Log(d.Name + " diving from " + dist.ToString("0") + " m (about " + (dist / So05DroneModel.FpvDiveSpeed).ToString("0.0") + " s warning)");
            }
            if (d.Diving)
            {
                Move(d, (aim - d.Pos).normalized * So05DroneModel.FpvDiveSpeed, dt);
                if (!d.Dead && Vector3.Distance(d.Pos, aim) <= So05DroneModel.FpvBlast) Detonate(d, (sees ? "reached " + Who(d.Tgt) : "reached where it last saw " + Who(d.Tgt)) + (v != null ? " (" + VName(v) + ")" : ""), aim - d.Pos);
                return;
            }
            if (!sees && Ground(d.Pos, d.Goal) < ImAwarenessModel.Same) { Orbit(d, d.Goal, 25f, So05DroneModel.FpvHeight, dt); return; }
            var cruise = aim; cruise.y = Mathf.Max(aim.y, d.Ground) + So05DroneModel.FpvHeight;
            var go = Toward(d, cruise, d.Spec.Speed, false);
            // Rising ground ahead: climb first (0.85.20.47: two flew into a slope within 5 s of launch).
            var ahead = new Vector3(go.x, 0f, go.z);
            if (ahead.sqrMagnitude > 1f && Physics.SphereCast(d.Pos, 0.5f, ahead, out rise, So05DroneModel.RiseAhead, Level)) go = new Vector3(ahead.x * 0.2f, d.Spec.Climb, ahead.z * 0.2f);
            Move(d, go, dt);
            if (d.Vel.sqrMagnitude > 0.5f) d.Yaw = Quaternion.LookRotation(new Vector3(d.Vel.x, 0f, d.Vel.z).sqrMagnitude > 0.01f ? new Vector3(d.Vel.x, 0f, d.Vel.z) : Vector3.forward).eulerAngles.y;
        }

        // Spotting: enemy drones are never marked automatically (0.85.20.20 marked any you could hear and see; Nick,
        // 25 Dec: they showed up already spotted). Your normal tag (aim + spot, binoculars) marks one close to the aim line.
        public static bool EnemyDroneInCone(Ray ray, float maxDist, float coneDeg, out Transform t, out string name)
        {
            t = null; name = null;
            if (match == null) return false;
            float best = coneDeg;
            foreach (var d in enemies)
            {
                if (d.Dead || d.Go == null) continue;
                var to = d.Pos - ray.origin;
                if (to.magnitude > maxDist + 2f) continue;
                float a = Vector3.Angle(ray.direction, to);
                if (a >= best || Physics.Linecast(ray.origin, d.Pos, Sight, QueryTriggerInteraction.Ignore)) continue;
                best = a; t = d.Go.transform; name = d.Spec.Short;
            }
            if (t != null) Log("you tagged " + name + " drone");
            return t != null;
        }

        static float[] V3(Vector3 v) { return new[] { v.x, v.y, v.z }; }

        // ================================================================ radio (the game's own dialog, as SO-04)
        internal static void Say(string pose, string text)
        {
            if (radio.Count == 0) radioQueuedAt = Time.time;
            if (radio.Count < 4) radio.Add(new KeyValuePair<string, string>(pose, text));
        }

        static void Radio(float t)
        {
            if (radio.Count == 0) return;
            if (t - radioQueuedAt > 20f) { radio.RemoveAt(0); radioQueuedAt = t; return; }
            if (IngameDialog.instance == null || IngameDialog.IsActorTalking()) return;
            var l = radio[0]; radio.RemoveAt(0); radioQueuedAt = t;
            string name = RadioComms.ScriptOn ? RadioScript.NameOf(RadioScript.RoleOf(l.Key, ""), "", Callsign.Value) : (l.Key == "p eyes" ? "EYES" : "HQ");
            HqRadio.Speaking = true;
            try { IngameDialog.PrintActorText(l.Key, l.Value, name ?? ""); }
            finally { HqRadio.Speaking = false; }
            IngameDialog.HideAfter(HqRadioModel.HoldSeconds(l.Value));
            Log("radio: \"" + l.Value + "\"");
        }

        public static string Summary()
        {
            if (match == null) return "";
            return "; SO-05: enemy drones " + string.Join(", ", new[] { "observation " + enemyUsed[0], "bomb " + enemyUsed[1], "FPV " + enemyUsed[2] }) + (StealthBlock != null ? ", reported the player" : "");
        }

        // ================================================================ feed HUD (IMGUI, tokens + glyph prompts)
        static Texture2D white;
        static GUIStyle big, small;
        public static void DrawGui()
        {
            if (!Piloting && lostUntil < 0f) return;
            if (white == null)
            {
                white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
                big = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.ItemTitle, fontStyle = FontStyle.Bold };
                big.normal.textColor = Theme.TextPrimary;
                small = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.Secondary };
                small.normal.textColor = Theme.TextSecondary;
            }
            float scale = Screen.height / Tokens.ReferenceHeight;
            var old = GUI.matrix; var oldC = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            var d = mine;
            float t = Time.time;
            if (lostUntil >= 0f)
            {
                Static(w, h, 0.8f);
                Centered(new Rect(0, h / 2f - 30f, w, 60f), "SIGNAL LOST", big, Theme.Danger);
                GUI.matrix = old; GUI.color = oldC;
                return;
            }
            if (d == null || d.Launching) { GUI.matrix = old; return; }   // the launch is a plain third-person shot
            var a = owner;
            float home = a != null ? Vector3.Distance(d.Pos, a.CenterPosition()) : 0f;
            float dist = Link(d, a);                                 // signal units (the FPV's static used to start at 250 m, not its own range)
            float signal = So05DroneModel.Signal(dist);
            if (signal < 1f) Static(w, h, (1f - signal) * 0.6f);
            // Soldier hit (D4) or the drone taking fire: a Danger edge.
            if (t < hitFlashUntil || t < takingFireUntil)
            {
                float k = 0.35f + 0.25f * Mathf.Sin(t * 18f);
                GUI.color = Theme.Alpha(Theme.Danger, k);
                const float e = Tokens.Space.M;
                GUI.DrawTexture(new Rect(0, 0, w, e), white); GUI.DrawTexture(new Rect(0, h - e, w, e), white);
                GUI.DrawTexture(new Rect(0, 0, e, h), white); GUI.DrawTexture(new Rect(w - e, 0, e, h), white);
                GUI.color = oldC;
            }
            // SO-05d feed screen: an FPV-style on-screen display (OSD), drawn live. Diegetic exception to the Kit styling
            // (it is the drone's camera picture): white monospace characters with a dark outline, no panels.
            DrawOsd(d, w, h, home, signal, t);
            // Bomb drone: where the bomb would land now (the native BombCamera maths).
            if (d.Type == DroneType.Bomb && d.Bombs > 0 && feedCam != null)
            {
                float secs;
                var imp = So05DroneModel.Impact(V3(d.Pos + Vector3.down * 0.25f), V3(d.Vel), d.Ground, -Physics.gravity.y, out secs);
                if (imp != null)
                {
                    var sp = feedCam.WorldToScreenPoint(new Vector3(imp[0], imp[1], imp[2]));
                    // 30 Dec (Nick: the yellow circle didn't fit the feed): a drone-app impact mark, white like the rest
                    // of the HD feed: four corner brackets, a centre cross, and the fall time under it.
                    // 31 Dec: with the camera less than straight down the point sits low in the picture, under the
                    // telemetry row and the button hints (it vanished at 60 degrees). Inside the clear area it shows
                    // as before; anywhere else an edge cue at the bottom of the clear area points down to it.
                    float px = sp.x / scale, py = (Screen.height - sp.y) / scale;
                    float bottom = HdTelemetryTop(h) - Tokens.Space.XXL * 1.6f, top = Tokens.Space.XXXL * 2.4f;
                    string when = "IMPACT " + secs.ToString("0.0", Inv) + " s";
                    if (sp.z > 0f && py >= top && py <= bottom && px >= 0f && px <= w)
                    {
                        DropMark(new Vector2(px, py), 22f, 9f);
                        HdTextCentre(new Rect(px - 80f, py + 26f, 160f, 22f), when, small, Theme.TextPrimary);
                    }
                    else
                    {
                        float ex = Mathf.Clamp(sp.z > 0f ? px : w - px, Tokens.Space.XXXL * 2f, w - Tokens.Space.XXXL * 2f);
                        DropCue(new Vector2(ex, bottom), sp.z > 0f && py < top);
                        HdTextCentre(new Rect(ex - 80f, bottom - 40f, 160f, 22f), when, small, Theme.TextPrimary);
                    }
                }
            }
            GUI.matrix = old;
            var hints = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("RB|Mouse0", d.Type == DroneType.Recon ? "Tag" : d.Type == DroneType.Bomb ? "Drop" : "Detonate"),
            };
            bool flight = d.Type == DroneType.Fpv && d.FpvFlight && !d.Auto && !d.Returning;
            if (flight)
            {
                // LS (throttle + rudder) has no prompt key under UiRules (it is the game's own aircraft left stick).
                hints.Add(new KeyValuePair<string, string>("RS|A", "Pitch / roll"));
                hints.Add(new KeyValuePair<string, string>("X|Q", "Hover mode"));
            }
            else
            {
                hints.Add(new KeyValuePair<string, string>("RT|Space", "Up"));
                hints.Add(new KeyValuePair<string, string>("LT|LeftControl", "Down"));
                if (d.Type == DroneType.Fpv) hints.Add(new KeyValuePair<string, string>("X|Q", "Flight mode"));
            }
            if (d.Type != DroneType.Fpv) hints.Add(new KeyValuePair<string, string>("R3|Mouse1", "Zoom"));
            hints.Add(new KeyValuePair<string, string>("A|R", d.Recalling ? "Cancel return" : "Return"));
            hints.Add(new KeyValuePair<string, string>("Y|X", "Self-destruct"));
            hints.Add(new KeyValuePair<string, string>("B|E", "Back to soldier"));
            ImguiKit.HintBar(hints);
            GUI.color = oldC;
        }

        static GUIStyle osd;
        // 30 Dec (Nick: polish the feed): two looks. The FPV is an analog racing feed (Betaflight-style character OSD,
        // scanlines, grain, vignette); the bomb and recon drones are digital HD feeds (clean thin text, status bar,
        // compass ribbon, gimbal and telemetry rows), like a commercial drone app. Both are the drone's own camera picture,
        // a documented diegetic exception to the Kit styling: no panels, token colours only.
        static void DrawOsd(Drone d, float w, float h, float home, float signal, float t)
        {
            if (d.Type == DroneType.Fpv) DrawFpvOsd(d, w, h, home, signal, t);
            else DrawHdOsd(d, w, h, home, signal, t);
        }

        static void DrawFpvOsd(Drone d, float w, float h, float home, float signal, float t)
        {
            if (osd == null)
            {
                osd = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.Heading, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            }
            var oldC = GUI.color;
            // Analog look: vignette, faint scanlines, grain (render-to-texture low-res was dropped: it would misplace
            // every world marker).
            Crt(w, h, signal, true);
            if (signal < 1f || (Time.frameCount % 240) < 3) Glitch(w, h, signal);
            GUI.color = oldC;

            float cell = osd.fontSize * 1.2f;   // fixed advance: OSD characters sit on a wide grid, as on a real OSD
            float lx = w * 0.09f, rx = w * 0.70f;
            float bat = So05DroneModel.BatteryLeft(d.Spec, d.Used);
            float load = d.Type == DroneType.Fpv ? d.Throttle : Mathf.Clamp01(d.Vel.magnitude / Mathf.Max(1f, d.Spec.Speed)) * 0.6f + 0.3f;
            float cellV = So05DroneModel.CellVolts(bat, load);
            float height = d.Pos.y - d.Ground, kmh = d.Vel.magnitude * 3.6f;
            bool blink = ((int)(t * 2.5f)) % 2 == 0;

            Osd(lx, h * 0.18f, "FLY " + So05DroneModel.Clock(d.Used), cell, false);
            Osd(lx, h * 0.46f, d.Type == DroneType.Fpv ? "THR " + Mathf.RoundToInt(d.Throttle * 100f).ToString("0") : "ALT " + height.ToString("0") + "M", cell, false);
            Osd(lx, h * 0.53f, d.Type == DroneType.Fpv ? "ALT " + height.ToString("0") + "M" : "SPD " + kmh.ToString("0"), cell, false);
            Osd(lx, h * 0.64f, So05DroneModel.MahUsed(d.Type, bat).ToString("0") + " MAH", cell, false);
            if (d.Type == DroneType.Fpv) Osd(lx, h * 0.71f, "SPD " + kmh.ToString("0"), cell, false);
            Osd(lx, h * 0.78f, (cellV * So05DroneModel.Cells(d.Type)).ToString("0.0", Inv) + "V", cell, false);
            Osd(lx, h * 0.85f, cellV.ToString("0.00", Inv) + "V", cell, false);

            Osd(rx, h * 0.12f, "RSSI " + So05DroneModel.Rssi(signal).ToString("00"), cell, false);
            Osd(rx, h * 0.19f, "LQ " + So05DroneModel.Lq(signal), cell, false);
            Osd(rx, h * 0.26f, "HOME " + home.ToString("0") + "M", cell, false);
            if (d.Type == DroneType.Bomb) Osd(rx, h * 0.33f, "BOMB " + d.Bombs + "/" + So05DroneModel.BombsPerDrone, cell, false);
            else if (d.Type == DroneType.Recon) Osd(rx, h * 0.33f, "TAG AUTO", cell, false);

            // Horizon: two far points on the true horizon ahead, projected; the dotted line rolls and pitches with the view.
            if (feedCam != null)
            {
                var ct = feedCam.transform;
                var flat = ct.forward; flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f)
                {
                    flat.Normalize();
                    var right = Vector3.Cross(Vector3.up, flat);
                    float scale = Screen.height / h;
                    var a = feedCam.WorldToScreenPoint(ct.position + (flat - right * 0.35f) * 1000f);
                    var b = feedCam.WorldToScreenPoint(ct.position + (flat + right * 0.35f) * 1000f);
                    if (a.z > 0f && b.z > 0f)
                    {
                        var pa = new Vector2(a.x / scale, h - a.y / scale); var pb = new Vector2(b.x / scale, h - b.y / scale);
                        var mid = (pa + pb) / 2f; var dir = (pb - pa).normalized;
                        float half = Mathf.Min(w * 0.16f, 320f);
                        for (float s = -half; s <= half; s += 34f)
                        {
                            if (Mathf.Abs(s) < 70f) continue;   // the centre stays clear for the crosshair
                            var q = mid + dir * s;
                            if (q.y < 0f || q.y > h) continue;
                            Dot(q, 7f, 4f);
                        }
                    }
                }
            }
            float cx = w / 2f, cy = h / 2f;
            // Heading (top centre) and the DVR recording mark (top left), as on a racing OSD.
            Osd(cx, h * 0.09f, Mathf.RoundToInt(Heading(d)).ToString("000") + "\u00B0", cell, true);
            if (blink) { GUI.color = Theme.Danger; GUI.DrawTexture(new Rect(lx - cell * 0.9f, h * 0.10f - cell * 0.25f, cell * 0.5f, cell * 0.5f), white, ScaleMode.StretchToFill, true, 0, Theme.Danger, 0, cell * 0.25f); GUI.color = oldC; }
            Osd(lx, h * 0.10f, "REC", cell, false);
            // Sidebars: two short dotted ladders either side of the centre, the middle tick wider (Betaflight style).
            foreach (float sx in new[] { -1f, 1f })
                for (int i = -3; i <= 3; i++)
                    Dot(new Vector2(cx + sx * w * 0.17f, cy + i * h * 0.04f), i == 0 ? 12f : 5f, 4f);
            // Battery bar under the pack voltage.
            BatteryBar(new Rect(lx, h * 0.89f, cell * 5f, cell * 0.55f), bat);
            // Centre crosshair (the OSD's small cross with a ring).
            Dot(new Vector2(cx, cy), 10f, 10f, true);
            foreach (var o in new[] { new Vector2(-24f, 0f), new Vector2(-16f, 0f), new Vector2(16f, 0f), new Vector2(24f, 0f), new Vector2(0f, -16f), new Vector2(0f, 16f) }) Dot(new Vector2(cx, cy) + o, 5f, 5f);

            // Mode and warnings.
            string mode = d.Recalling ? "RETURN" : d.Returning ? "RTH" : d.Auto ? "AUTO" : d.Type == DroneType.Fpv ? (d.FpvFlight ? "FLIGHT" : "HOVER") : "HOLD";
            Osd(cx, h * 0.79f, mode, cell * 1.15f, true);
            bool fpvSafe = d.Type == DroneType.Fpv && !d.Armed, justArmed = d.Type == DroneType.Fpv && t - d.ArmedAt < 2.5f;
            string warn = fpvSafe ? "SAFE" : justArmed ? "ARMED" : DroneJammers.Units(d.Pos) > So05DroneModel.SignalFull ? "JAMMED" : signal <= 0f ? "NO SIGNAL" : So05DroneModel.LowBattery(bat) ? "LOW BATTERY" : signal < 0.6f ? "RSSI LOW" : null;
            if (warn != null && (blink || fpvSafe || justArmed)) Osd(cx, h * 0.58f, warn, cell * 1.15f, true);
            GUI.color = oldC;
        }

        static float Heading(Drone d)
        {
            var f = feedCam != null ? feedCam.transform.forward : d.Go.transform.forward;
            f.y = 0f;
            return f.sqrMagnitude < 1e-4f ? 0f : (Quaternion.LookRotation(f).eulerAngles.y + 360f) % 360f;
        }

        static GUIStyle hd, hdSmall, hdBig;
        static void DrawHdOsd(Drone d, float w, float h, float home, float signal, float t)
        {
            if (hd == null)
            {
                hd = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.Body, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
                hdSmall = new GUIStyle(hd) { fontSize = Tokens.TypeScale.Secondary };
                hdBig = new GUIStyle(hd) { fontSize = Tokens.TypeScale.ItemTitle, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            var oldC = GUI.color;
            float cx = w / 2f, cy = h / 2f, pad = Tokens.Space.XL, row = Tokens.Space.XXL;
            float bat = So05DroneModel.BatteryLeft(d.Spec, d.Used);
            float height = d.Pos.y - d.Ground;
            var hv = d.Vel; hv.y = 0f;
            bool blink = ((int)(t * 2f)) % 2 == 0;
            Crt(w, h, signal, false);
            if (signal < 1f) Glitch(w, h, signal);

            // Status bar: a soft dark band along the top (fades down), mode left, recording centre, link and battery right.
            for (int i = 0; i < 8; i++) { GUI.color = Theme.Shadow(0.07f); GUI.DrawTexture(new Rect(0f, 0f, w, row * 2.2f * (1f - i / 8f)), white); }
            GUI.color = oldC;
            string mode = d.Recalling ? "RETURNING" : d.Returning ? "RETURN TO HOME" : d.Auto ? "AUTO" : "HOLD";
            HdText(new Rect(pad, Tokens.Space.M, 400f, row), d.Spec.Short + "  \u2022  " + mode, hd, Theme.TextPrimary);
            float recW = 170f;
            if (blink) GUI.DrawTexture(new Rect(cx - recW / 2f, Tokens.Space.M + row / 2f - 6f, 12f, 12f), white, ScaleMode.StretchToFill, true, 0, Theme.Danger, 0, 6f);
            HdText(new Rect(cx - recW / 2f + 20f, Tokens.Space.M, recW, row), "REC " + So05DroneModel.Clock(d.Used), hd, Theme.TextPrimary);
            float rx = w - pad;
            string pct = Mathf.RoundToInt(bat * 100f) + "%";
            HdTextRight(new Rect(rx - 90f, Tokens.Space.M, 90f, row), pct, hd, So05DroneModel.LowBattery(bat) ? Theme.Danger : Theme.TextPrimary);
            BatteryBar(new Rect(rx - 150f, Tokens.Space.M + row * 0.3f, 48f, row * 0.4f), bat);
            SignalBars(new Rect(rx - 230f, Tokens.Space.M + row * 0.15f, 56f, row * 0.7f), signal);

            // Compass ribbon under the bar: ticks every 15 degrees, letters at the cardinals, the home direction in Accent.
            float head = Heading(d), span = 120f, rw = Mathf.Min(w * 0.42f, 760f), ry = Tokens.Space.M + row * 1.55f;
            for (int deg = 0; deg < 360; deg += 15)
            {
                float off = Mathf.DeltaAngle(head, deg);
                if (Mathf.Abs(off) > span / 2f) continue;
                float x = cx + off / span * rw;
                bool card = deg % 90 == 0;
                GUI.color = Theme.Alpha(Theme.TextPrimary, 1f - Mathf.Abs(off) / (span / 2f) * 0.7f);
                GUI.DrawTexture(new Rect(x - 1f, ry, 2f, card ? 14f : 8f), white);
                if (card) { GUI.color = oldC; HdTextCentre(new Rect(x - 20f, ry + 14f, 40f, 22f), "NESW"[deg / 90].ToString(), hdSmall, Theme.TextPrimary); }
            }
            GUI.color = oldC;
            GUI.DrawTexture(new Rect(cx - 1.5f, ry - 6f, 3f, 24f), white, ScaleMode.StretchToFill, true, 0, Theme.TextPrimary, 0, 0);
            var op = owner;
            if (op != null)
            {
                var to = op.Position() - d.Pos; to.y = 0f;
                if (to.sqrMagnitude > 1f)
                {
                    float off = Mathf.Clamp(Mathf.DeltaAngle(head, Quaternion.LookRotation(to).eulerAngles.y), -span / 2f, span / 2f);
                    GUI.DrawTexture(new Rect(cx + off / span * rw - 6f, ry + 2f, 12f, 12f), white, ScaleMode.StretchToFill, true, 0, Theme.Accent, 0, 6f);
                }
            }

            // Gimbal pitch on the right edge: 0 at the top, straight down at the bottom.
            float gx = w - pad - 6f, gy = cy - h * 0.16f, gh = h * 0.32f, pitch = Mathf.Clamp(d.Pitch, 0f, 90f);
            GUI.DrawTexture(new Rect(gx, gy, 3f, gh), white, ScaleMode.StretchToFill, true, 0, Theme.Alpha(Theme.TextPrimary, 0.45f), 0, 1.5f);
            GUI.DrawTexture(new Rect(gx - 7f, gy + gh * pitch / 90f - 3f, 17f, 6f), white, ScaleMode.StretchToFill, true, 0, Theme.TextPrimary, 0, 3f);
            HdTextRight(new Rect(gx - 110f, gy + gh * pitch / 90f - 12f, 96f, 24f), "-" + Mathf.RoundToInt(pitch) + "\u00B0", hdSmall, Theme.TextPrimary);

            // Centre: a thin cross with a gap, corner focus brackets, the zoom level.
            float g = 10f, l = 22f;
            foreach (var r in new[] { new Rect(cx - g - l, cy - 1f, l, 2f), new Rect(cx + g, cy - 1f, l, 2f), new Rect(cx - 1f, cy - g - l, 2f, l), new Rect(cx - 1f, cy + g, 2f, l) })
            { GUI.color = Theme.Shadow(0.6f); GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), white); GUI.color = Theme.TextPrimary; GUI.DrawTexture(r, white); }
            float bw = w * 0.12f, bh = h * 0.12f, bl = 28f;
            GUI.color = Theme.Alpha(Theme.TextPrimary, 0.7f);
            foreach (float sx in new[] { -1f, 1f }) foreach (float sy in new[] { -1f, 1f })
            {
                float x = cx + sx * bw, y = cy + sy * bh;
                GUI.DrawTexture(new Rect(sx < 0 ? x : x - bl, y - 1f, bl, 2f), white);
                GUI.DrawTexture(new Rect(x - 1f, sy < 0 ? y : y - bl, 2f, bl), white);
            }
            GUI.color = oldC;
            bool zoomed = feedCam != null && feedCam.fieldOfView < d.Spec.Fov - 5f;
            if (zoomed) HdTextCentre(new Rect(cx - 60f, cy + bh + Tokens.Space.M, 120f, 26f), (d.Spec.Fov / Mathf.Max(1f, feedCam.fieldOfView)).ToString("0.0", Inv) + "x", hdSmall, Theme.Accent);

            // Telemetry row along the bottom, above the button hints: H, D, H.S, V.S like a drone app; type info right.
            float ty = HdTelemetryTop(h);
            for (int i = 0; i < 6; i++) { GUI.color = Theme.Shadow(0.06f); GUI.DrawTexture(new Rect(0f, ty - row * 0.5f + i * row * 0.35f, w, h - ty + row), white); }
            GUI.color = oldC;
            var cells = new[] { "H  " + height.ToString("0") + " m", "D  " + home.ToString("0") + " m", "H.S  " + hv.magnitude.ToString("0.0", Inv) + " m/s", "V.S  " + d.Vel.y.ToString("0.0", Inv) + " m/s" };
            float cw = 190f, x0 = cx - cw * cells.Length / 2f;
            for (int i = 0; i < cells.Length; i++) HdTextCentre(new Rect(x0 + i * cw, ty, cw, row), cells[i], hd, Theme.TextPrimary);
            string kit = d.Type == DroneType.Bomb ? "BOMBS  " + d.Bombs + " / " + So05DroneModel.BombsPerDrone : "AUTO TAG  ON";
            HdText(new Rect(pad, ty, 300f, row), kit, hd, d.Type == DroneType.Bomb && d.Bombs == 0 ? Theme.TextSecondary : Theme.TextPrimary);

            // Warnings in the middle, under the cross.
            string warn = DroneJammers.Units(d.Pos) > So05DroneModel.SignalFull ? "JAMMER NEARBY, TURN BACK" : signal <= 0f ? "NO SIGNAL" : So05DroneModel.LowBattery(bat) ? "LOW BATTERY, RETURN SOON" : signal < 0.6f ? "WEAK SIGNAL" : null;
            if (warn != null && blink) HdTextCentre(new Rect(cx - 300f, cy + h * 0.2f, 600f, 34f), warn, hdBig, Theme.Danger);
            GUI.color = oldC;
        }

        static float HdTelemetryTop(float h) { return h - Tokens.Space.XXXL * 2.4f; }

        // Off-picture impact: a small chevron (down, or up when the point is above the picture) at the edge of the clear area.
        static void DropCue(Vector2 c, bool up)
        {
            var old = GUI.color;
            for (int pass = 0; pass < 2; pass++)
            {
                GUI.color = pass == 0 ? Theme.Shadow(0.7f) : Theme.TextPrimary;
                float e = pass == 0 ? 1f : 0f;
                for (int i = 0; i < 7; i++)
                {
                    float y = up ? c.y - i * 2f : c.y + i * 2f, half = 12f - i * 1.7f;   // widest row first: V for down, ^ for up
                    GUI.DrawTexture(new Rect(c.x - half - e, y - e, 4f + 2f * e, 2f + 2f * e), white);
                    GUI.DrawTexture(new Rect(c.x + half - 4f - e, y - e, 4f + 2f * e, 2f + 2f * e), white);
                }
            }
            GUI.color = old;
        }

        // Impact mark: corner brackets (half size h, arm length l) and a small centre cross, each with a dark edge.
        static void DropMark(Vector2 c, float h, float l)
        {
            var bars = new List<Rect>();
            foreach (float sx in new[] { -1f, 1f }) foreach (float sy in new[] { -1f, 1f })
            {
                float x = c.x + sx * h, y = c.y + sy * h;
                bars.Add(new Rect(sx < 0 ? x : x - l, y - 1f, l, 2f));
                bars.Add(new Rect(x - 1f, sy < 0 ? y : y - l, 2f, l));
            }
            bars.Add(new Rect(c.x - 5f, c.y - 1f, 10f, 2f)); bars.Add(new Rect(c.x - 1f, c.y - 5f, 2f, 10f));
            var old = GUI.color;
            GUI.color = Theme.Shadow(0.7f);
            foreach (var r in bars) GUI.DrawTexture(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), white);
            GUI.color = Theme.TextPrimary;
            foreach (var r in bars) GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        static void HdText(Rect r, string s, GUIStyle st, Color c) { var a = st.alignment; st.alignment = TextAnchor.MiddleLeft; Label(r, s, st, c); st.alignment = a; }
        static void HdTextRight(Rect r, string s, GUIStyle st, Color c) { var a = st.alignment; st.alignment = TextAnchor.MiddleRight; Label(r, s, st, c); st.alignment = a; }
        static void HdTextCentre(Rect r, string s, GUIStyle st, Color c) { Centered(r, s, st, c); }

        // Battery: an outlined cell with a fill (Danger when low) and a small terminal nub.
        static void BatteryBar(Rect r, float v)
        {
            var old = GUI.color;
            GUI.color = Theme.Shadow(0.7f); GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), white);
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, Theme.TextPrimary, 2f, 2f);
            GUI.DrawTexture(new Rect(r.xMax + 1f, r.y + r.height * 0.3f, 3f, r.height * 0.4f), white, ScaleMode.StretchToFill, true, 0, Theme.TextPrimary, 0, 0);
            float f = Mathf.Clamp01(v);
            if (f > 0f) GUI.DrawTexture(new Rect(r.x + 3f, r.y + 3f, (r.width - 6f) * f, r.height - 6f), white, ScaleMode.StretchToFill, true, 0, So05DroneModel.LowBattery(v) ? Theme.Danger : Theme.TextPrimary, 0, 1f);
            GUI.color = old;
        }

        // Link strength: four rising bars, lit by signal.
        static void SignalBars(Rect r, float signal)
        {
            int lit = signal <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(signal * 4f), 1, 4);
            float bw = r.width / 4f - 3f;
            for (int i = 0; i < 4; i++)
            {
                float bh = r.height * (0.4f + 0.2f * i);
                GUI.DrawTexture(new Rect(r.x + i * (bw + 3f), r.yMax - bh, bw, bh), white, ScaleMode.StretchToFill, true, 0, i < lit ? (lit <= 1 ? Theme.Danger : Theme.TextPrimary) : Theme.Alpha(Theme.TextPrimary, 0.25f), 0, 1f);
            }
        }

        // Darkened corners: a radial texture made once (no asset), stretched over the screen.
        static Texture2D vignette;
        static void Vignette(float w, float h, float strength)
        {
            if (vignette == null)
            {
                const int n = 64;   // texture resolution: the gradient is smooth when stretched (bilinear)
                vignette = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 0.8f);
                        vignette.SetPixel(x, y, Theme.Shadow(Mathf.Clamp01((r - 0.55f) / 0.6f)));
                    }
                vignette.Apply();
            }
            var old = GUI.color;
            GUI.color = Theme.White(strength);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), vignette, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        // 30 Dec (Nick: a static / CRT filter with scan lines): a screen filter drawn over the feed. Analog (FPV): strong
        // scanlines, a slow rolling band, animated static, a faint flicker and dark rounded corners like a tube.
        // Digital (bomb, recon): fine light scanlines and a touch of sensor noise only. Static grows as the link fades.
        static Texture2D scanTex, noiseTex;
        static void Crt(float w, float h, float signal, bool analog)
        {
            if (scanTex == null)
            {
                scanTex = new Texture2D(1, 3, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                scanTex.SetPixel(0, 0, Theme.Shadow(1f)); scanTex.SetPixel(0, 1, Theme.Shadow(0.35f)); scanTex.SetPixel(0, 2, Theme.Shadow(0f));
                scanTex.Apply();
                const int n = 128;   // noise tile: drawn at random offsets each frame, so it never looks static
                noiseTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
                var rng = new System.Random(11);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float v = (float)rng.NextDouble(); noiseTex.SetPixel(x, y, v < 0.5f ? Theme.Shadow(1f - v * 2f) : Theme.White(v * 2f - 1f)); }
                noiseTex.Apply();
            }
            var old = GUI.color;
            float t = Time.time, lost = 1f - Mathf.Clamp01(signal);
            // Scanlines: one dark row every 3 (reference) pixels.
            GUI.color = Theme.White(analog ? 0.22f : 0.07f);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, w, h), scanTex, new Rect(0f, 0f, 1f, h / 3f));
            // Static: the noise tile at a random offset, a little always, much more on a weak link.
            float noise = (analog ? 0.07f : 0.025f) + lost * (analog ? 0.35f : 0.2f);
            float ox = UnityEngine.Random.value, oy = UnityEngine.Random.value, tile = analog ? 2.5f : 1.5f;   // reference px per noise pixel
            GUI.color = Theme.White(noise);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, w, h), noiseTex, new Rect(ox, oy, w / (128f * tile), h / (128f * tile)));
            if (analog)
            {
                // Rolling band: a soft brighter strip drifting down the picture every few seconds.
                float by = Mathf.Repeat(t * 0.18f, 1.3f) * h - h * 0.15f, bh = h * 0.12f;
                for (int i = 0; i < 6; i++) { GUI.color = Theme.White(0.012f); GUI.DrawTexture(new Rect(0f, by + i * bh / 12f, w, bh - i * bh / 6f), white); }
                // Flicker: the whole picture dips a little, unevenly.
                float f = 0.02f + 0.02f * Mathf.PerlinNoise(t * 9f, 0.3f);
                GUI.color = Theme.Shadow(f); GUI.DrawTexture(new Rect(0f, 0f, w, h), white);
            }
            GUI.color = old;
            Vignette(w, h, analog ? 0.85f : 0.35f);
            if (analog) TubeCorners(w, h);
        }

        // Rounded dark corners of a tube screen: quarter discs drawn with the rounded-rect texture call.
        static void TubeCorners(float w, float h)
        {
            float r = h * 0.09f;   // corner radius relative to the picture (a CRT, not a Kit panel radius)
            var c = Theme.Shadow(0.9f);
            // A frame wider than the screen with a large corner radius, drawn as a border: only the corners show.
            GUI.DrawTexture(new Rect(-r, -r, w + 2f * r, h + 2f * r), white, ScaleMode.StretchToFill, true, 0, c, r, r * 2f);
        }

        // One OSD line: characters on a fixed grid with a dark outline. centred = x is the line's centre.
        static void Osd(float x, float y, string text, float cell, bool centred)
        {
            float x0 = centred ? x - text.Length * cell / 2f : x;
            var old = osd.normal.textColor;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ') continue;
                var r = new Rect(x0 + i * cell, y - cell, cell, cell * 2f);
                string ch = text[i].ToString();
                osd.normal.textColor = Theme.Shadow(0.85f);
                GUI.Label(new Rect(r.x - 1.5f, r.y, r.width, r.height), ch, osd); GUI.Label(new Rect(r.x + 1.5f, r.y, r.width, r.height), ch, osd);
                GUI.Label(new Rect(r.x, r.y - 1.5f, r.width, r.height), ch, osd); GUI.Label(new Rect(r.x, r.y + 1.5f, r.width, r.height), ch, osd);
                osd.normal.textColor = Theme.TextPrimary;
                GUI.Label(r, ch, osd);
            }
            osd.normal.textColor = old;
        }

        // A small outlined square (horizon dots, crosshair pixels); ring = hollow.
        static void Dot(Vector2 c, float w, float h, bool ring = false)
        {
            var r = new Rect(c.x - w / 2f, c.y - h / 2f, w, h);
            GUI.color = Theme.Shadow(0.85f);
            GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), white);
            GUI.color = Theme.TextPrimary;
            if (!ring) GUI.DrawTexture(r, white);
            else
            {
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2f), white); GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), white);
                GUI.DrawTexture(new Rect(r.x, r.y, 2f, r.height), white); GUI.DrawTexture(new Rect(r.xMax - 2f, r.y, 2f, r.height), white);
            }
        }

        // Analog video break-up: a few dark horizontal tears, more as the signal fades.
        static void Glitch(float w, float h, float signal)
        {
            var rng = new System.Random(Time.frameCount / 2);
            int n = 1 + (int)((1f - Mathf.Clamp01(signal)) * 6f);
            for (int i = 0; i < n; i++)
            {
                float y = (float)rng.NextDouble() * h, x = (float)rng.NextDouble() * w * 0.5f, len = w * (0.2f + 0.6f * (float)rng.NextDouble());
                GUI.color = Theme.Shadow(0.35f + 0.3f * (float)rng.NextDouble());
                GUI.DrawTexture(new Rect(x, y, len, 2f + 3f * (float)rng.NextDouble()), white);
            }
        }

        static void Static(float w, float h, float amount)
        {
            if (amount <= 0f) return;
            var rng = new System.Random(Time.frameCount);
            for (int i = 0; i < 60; i++)
            {
                float y = (float)rng.NextDouble() * h, hh = 1f + (float)rng.NextDouble() * 4f;
                GUI.color = Theme.White(amount * (float)rng.NextDouble() * 0.5f);
                GUI.DrawTexture(new Rect(0, y, w, hh), white);
            }
            GUI.color = Theme.Alpha(Theme.Background, amount * 0.35f);
            GUI.DrawTexture(new Rect(0, 0, w, h), white);
            GUI.color = Color.white;
        }

        static void Bar(Rect r, float v, Color c)
        {
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, Theme.Track, 0, r.height / 2f);
            if (v > 0f) GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), white, ScaleMode.StretchToFill, true, 0, c, 0, r.height / 2f);
        }

        static void Label(Rect r, string s, GUIStyle st, Color c)
        {
            var old = st.normal.textColor;
            st.normal.textColor = Theme.Shadow(0.7f); GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st);
            st.normal.textColor = old;
        }

        static void Centered(Rect r, string s, GUIStyle st, Color c)
        {
            var a = st.alignment; st.alignment = TextAnchor.MiddleCenter; Label(r, s, st, c); st.alignment = a;
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.Explode), new[] { typeof(ExplosionInfo), typeof(bool) })]
            [HarmonyPostfix]
            static void Exploded(ExplosionInfo info)
            {
                try { OnExplosion(info); } catch { }
            }
        }
    }
}
