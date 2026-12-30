// Developer plugin, never shipped: a real battle with the better soldier movement off and on (docs/SOLDIER_MOTION.md). A camera follows
// soldiers from the side, takes pictures and measures: is the gun where he looks, are both hands on it, do the feet slide, does anything
// shake, what does it cost. results.txt and played.txt (poses) next to this DLL, then the game closes. For a separate copy of the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.moveslab", "Moves lab", "1.0")]
public class MovesLab : BaseUnityPlugin
{
    string dir; bool started; int errors, failed; float since; Type Moves; Camera cam; Actor star;
    static readonly Stopwatch watch = new Stopwatch(); static double spent, worst; static int ticks; static long posed; static Type moves; static System.Reflection.FieldInfo posedOf;
    void Awake() { dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now); }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    void Check(bool ok, string what) { if (!ok) failed++; W((ok ? "ok    " : "WRONG ") + what); }
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || t.Contains("Soldier movement")) && errors++ < 40) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + " | " + st.Replace("\n", " < ") + "\n"); }
    void Update()
    {
        if (started || Time.frameCount % 30 != 0) return;
        if (!GameManager.IsInMainMenu() || !ModManager.instance.contentHasFinishedLoading) { since = 0f; return; }
        since += Time.unscaledDeltaTime * 30f; if (since < 6f) return;
        started = true; StartCoroutine(Safe());
    }
    IEnumerator Safe()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Run());
        while (stack.Count > 0) { object c = null; bool more = false; try { more = stack.Peek().MoveNext(); if (more) c = stack.Peek().Current; } catch (Exception e) { W("FAILED " + e); failed++; break; } if (!more) { stack.Pop(); continue; } var n = c as IEnumerator; if (n != null && !(c is CustomYieldInstruction)) { stack.Push(n); continue; } yield return c; }
        W("== done, " + failed + " checks failed, " + errors + " log lines"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".jpg"), t.EncodeToJPG(90)); Destroy(t); }
    static WaitForSecondsRealtime Wait(float s) { return new WaitForSecondsRealtime(s); }
    static void Before() { watch.Reset(); watch.Start(); }
    static void After() { watch.Stop(); double ms = watch.Elapsed.TotalMilliseconds; spent += ms; if (ms > worst) worst = ms; ticks++; posed += (int)posedOf.GetValue(null); }
    static void Near(ref float __result) { __result = 5f; }
    bool On { set { AccessTools.Property(Moves, "Enabled").SetValue(null, value, null); } }

    // ---------------------------------------------------------------- what is measured on every soldier in the picture
    class Track { public Vector3[] Foot = new Vector3[2]; public Vector3 Gun, Hips; public float[] Low = { 9f, 9f }; public int Frame; public string How; public float Same; }
    class Sum { public int N, Feet, Shakes; public float Off, OffMost, Hands, HandsMost, Slide, Speed, Gun, Hip, Bent; public int Kept; }
    readonly Dictionary<Actor, Track> tracks = new Dictionary<Actor, Track>(); Dictionary<string, Sum> sums = new Dictionary<string, Sum>();
    static readonly HumanBodyBones[] order = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot };
    static string How(Actor a)
    {
        if (a.dead || a.fallenOver || a.IsSeated() || a.IsSwimming() || a.IsOnLadder() || a.parachuteDeployed || a.stance == Actor.Stance.Prone || a.activeWeapon == null || !a.activeWeapon.unholstered || !a.getupAction.TrueDone()) return null;
        var v = Quaternion.Inverse(a.transform.rotation) * a.Velocity(); v.y = 0f; float s = v.magnitude; string way = s < .3f ? "stands" : a.controller.UseSprintingAnimation() ? "sprints" : Mathf.Abs(v.x) > Mathf.Abs(v.z) ? "sideways" : v.z < 0f ? "backs up" : s < 2.4f ? "walks" : "jogs";
        return (a.stance == Actor.Stance.Crouch ? "crouched " : "") + way + (a.controller.IdlePose() ? ", calm" : ", alert") + (a.activeWeapon.reloading ? ", reloading" : a.activeWeapon.configuration.pose == 0 ? "" : ", weapon kind " + a.activeWeapon.configuration.pose);
    }
    static string V(Vector3 v, string f) { return v.x.ToString(f) + " " + v.y.ToString(f) + " " + v.z.ToString(f); }
    static Vector3 Turn(Quaternion q) { if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); float a; Vector3 x; q.ToAngleAxis(out a, out x); return a < .01f ? Vector3.zero : x * a; }
    static string PoseOf(Actor a) { var root = a.animator.transform; var s = new StringBuilder(V(root.InverseTransformPoint(a.animator.GetBoneTransform(order[0]).position) * 100f, "0")); foreach (var b in order) s.Append("|" + V(Turn(Quaternion.Inverse(root.rotation) * a.animator.GetBoneTransform(b).rotation), "0")); return s.ToString(); }
    void Measure(string mode, bool keep)
    {
        foreach (var a in ActorManager.instance.actors)
        {
            if (a == null || !a.aiControlled || !a.skinnedRenderer.isVisible || a.isInvisibleFollower) continue;
            var how = How(a); if (how == null) { tracks.Remove(a); continue; }
            Track t; if (!tracks.TryGetValue(a, out t)) tracks[a] = t = new Track(); bool next = t.Frame == Time.frameCount - 1 && t.How == how; t.Same = next ? t.Same + Time.deltaTime : 0f; t.How = how; t.Frame = Time.frameCount;
            var gun = a.activeWeapon.CurrentMuzzle(); var root = a.animator.transform; var foot = new[] { a.animator.GetBoneTransform(HumanBodyBones.RightFoot).position, a.animator.GetBoneTransform(HumanBodyBones.LeftFoot).position };
            var hips = root.InverseTransformPoint(a.animator.GetBoneTransform(HumanBodyBones.Hips).position); var fwd = gun != null ? gun.forward : root.forward;
            if (t.Same > .4f && Time.deltaTime > 0f)
            {
                Sum s; if (!sums.TryGetValue(how, out s)) sums[how] = s = new Sum(); s.N++; float off = Vector3.Angle(fwd, a.controller.FacingDirection()); s.Off += off; s.OffMost = Mathf.Max(s.OffMost, off);
                float hands = Vector3.Distance(a.animator.GetBoneTransform(HumanBodyBones.RightHand).position, a.animator.GetBoneTransform(HumanBodyBones.LeftHand).position); s.Hands += hands; s.HandsMost = Mathf.Max(s.HandsMost, hands); s.Speed += a.Velocity().magnitude; s.Hip += hips.y;
                float swing = Vector3.Angle(fwd, t.Gun) / Time.deltaTime; s.Gun += swing; if (swing > 700f || Vector3.Distance(hips, t.Hips) > .12f) s.Shakes++;
                for (int k = 0; k < 2; k++) { float y = root.InverseTransformPoint(foot[k]).y; t.Low[k] = Mathf.Min(t.Low[k] + .02f * Time.deltaTime, y); if (y < t.Low[k] + .025f) { var d = foot[k] - t.Foot[k]; d.y = 0f; s.Slide += d.magnitude / Time.deltaTime; s.Feet++; } }
                if (keep && s.Kept < 5 && s.N % 13 == 7) { File.AppendAllText(Path.Combine(dir, "played.txt"), mode + " " + how + "#" + s.Kept++ + " " + PoseOf(a) + "\n"); }
            }
            t.Foot = foot; t.Gun = fwd; t.Hips = hips;
        }
    }
    void Say(string mode)
    {
        foreach (var k in sums.OrderByDescending(x => x.Value.N)) { var s = k.Value; if (s.N < 60) continue; W(mode + " | " + k.Key + " | " + s.N + " | speed " + (s.Speed / s.N).ToString("0.0") + " | gun off target " + (s.Off / s.N).ToString("0.0") + " most " + s.OffMost.ToString("0") + " | hands apart cm " + (s.Hands / s.N * 100f).ToString("0") + " most " + (s.HandsMost * 100f).ToString("0") + " | feet slide " + (s.Feet > 0 ? (s.Slide / s.Feet).ToString("0.00") : "-") + " | hips " + (s.Hip / s.N * 100f).ToString("0") + " | gun swings " + (s.Gun / s.N).ToString("0") + " deg/s, jumps " + s.Shakes); }
        sums = new Dictionary<string, Sum>();
    }

    // The camera goes along with one soldier, from his side.
    void Follow() { if (star == null || cam == null) return; var mid = star.Position() + Vector3.up * .95f; cam.transform.position = Vector3.Lerp(cam.transform.position, mid + star.transform.right * -3.4f + star.transform.forward * .9f + Vector3.up * .35f, Vector3.Distance(cam.transform.position, mid) > 12f ? 1f : Time.deltaTime * 5f); cam.transform.LookAt(mid); }
    Actor Pick(string how) { return ActorManager.instance.actors.Where(a => a != null && a.aiControlled && a.activeWeapon != null && How(a) != null && (how == null || How(a).Contains(how))).OrderBy(a => UnityEngine.Random.value).FirstOrDefault(); }

    IEnumerator Battle(string mode, float seconds, bool pictures)
    {
        tracks.Clear(); var wanted = new Queue<string>(new[] { "jogs, alert", "walks", "sprints", "stands, alert", "sideways", "crouched", "jogs, calm", "stands, calm", "backs up" }); float t0 = Time.realtimeSinceStartup, change = 0f; int shot = 0; string how = null; float at = 0f;
        while (Time.realtimeSinceStartup - t0 < seconds)
        {
            if (star == null || star.dead || Time.realtimeSinceStartup > change || How(star) == null) { how = wanted.Count > 0 ? wanted.Dequeue() : null; if (how != null) wanted.Enqueue(how); star = Pick(how) ?? Pick(null); change = Time.realtimeSinceStartup + 4f; at = Time.realtimeSinceStartup + .9f; }
            Follow(); yield return new WaitForEndOfFrame(); Measure(mode, true);
            if (pictures && star != null && shot < 40 && Time.realtimeSinceStartup > at) { at = Time.realtimeSinceStartup + 1.1f; var h = How(star); if (h != null) yield return Shot("play-" + mode + "-" + (shot++).ToString("00") + "-" + h.Replace(",", "").Replace(" ", "-")); }
        }
        Say(mode);
    }
    IEnumerator Cost(string what, float seconds)
    {
        yield return Wait(1f); var ms = new List<float>(); spent = worst = 0; ticks = 0; posed = 0; float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < seconds) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
        ms.Sort(); W("cost  " + what + ": middle " + ms[ms.Count / 2].ToString("0.00") + " ms, average " + ms.Average().ToString("0.00") + ", slowest 1% " + ms[ms.Count * 99 / 100].ToString("0.0") + "; ours alone " + (spent / Math.Max(1, ticks)).ToString("0.000") + " ms a frame, most " + worst.ToString("0.00") + ", for " + ((double)posed / Math.Max(1, ticks)).ToString("0.0") + " soldiers");
    }

    IEnumerator Run()
    {
        Moves = moves = AccessTools.TypeByName("RavenfieldController.SoldierMoves"); posedOf = AccessTools.Field(Moves, "Posed"); var h = new Harmony("nick.moveslab");
        h.Patch(AccessTools.Method(Moves, "Tick"), new HarmonyMethod(typeof(MovesLab), "Before"), new HarmonyMethod(typeof(MovesLab), "After"));
        var kit = AccessTools.TypeByName("RavenfieldController.SoldierKit"); AccessTools.Method(kit, "SetTeam").Invoke(null, new object[] { 0, "eagle", "olive" }); AccessTools.Method(kit, "SetTeam").Invoke(null, new object[] { 1, "raven", "red" });
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 32); p.configuration.SetInt("countTeam1", 32);
        W("starting Dustbowl"); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        yield return Wait(8f); var me = LocalPlayer.actor; var from = ActorManager.instance.spawnPoints[0].transform.position; RaycastHit hit; if (Physics.Raycast(from + Vector3.up * 40f, Vector3.down, out hit, 200f, 1)) from = hit.point;
        me.SpawnAt(from + Vector3.up * .3f, Quaternion.identity, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15") });
        try { LoadoutUi.Hide(); } catch (Exception e) { W("hide: " + e.Message); }
        yield return Wait(10f); me.isInvulnerable = true;
        // The player's own view first, distances as they are.
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        for (int i = 0; i < 2; i++) { On = false; yield return Cost("own eyes, off", 6f); On = true; yield return Cost("own eyes, on", 6f); }
        Check(ticks > 0, "the movement runs"); yield return Shot("own-eyes");

        cam = new GameObject("lab camera").AddComponent<Camera>(); cam.CopyFrom(LocalPlayer.controller.fpCamera); cam.cullingMask = ~(1 << 5 | 1 << 18); cam.depth = 50f; cam.nearClipPlane = .05f; cam.fieldOfView = 45f; DontDestroyOnLoad(cam.gameObject);
        h.Patch(AccessTools.Method(AccessTools.TypeByName("RavenfieldController.SoldierMotion"), "Looks"), postfix: new HarmonyMethod(typeof(MovesLab), "Near"));      // the lab camera is not the player's
        Application.targetFrameRate = 60;
        On = false; yield return Wait(1f); yield return Battle("off", 75f, true); On = true; yield return Wait(1f); yield return Battle("on", 110f, true);
        // The same soldier at the same moment, off and on.
        for (int i = 0; i < 8; i++)
        {
            star = Pick(new[] { "jogs, alert", "stands, alert", "walks", "crouched", "sprints", "jogs, calm", "sideways", "stands, alert" }[i]) ?? Pick(null); if (star == null) continue; for (float s = 0f; s < 1f; s += Time.unscaledDeltaTime) { Follow(); yield return null; }
            var how = (star != null ? How(star) : null) ?? "other"; how = how.Replace(",", "").Replace(" ", "-"); Time.timeScale = .15f; yield return null; Follow(); yield return Shot("pair-" + i + "-on-" + how); On = false; yield return null; yield return null; Follow(); yield return Shot("pair-" + i + "-off-" + how); On = true; Time.timeScale = 1f; yield return Wait(.3f);
        }
        // 40 soldiers in one picture.
        Application.targetFrameRate = -1; star = null; var crowd = ActorManager.instance.actors.Where(a => a != null && a.aiControlled && !a.dead && !a.IsSeated()).Take(40).ToList(); var spot = from + new Vector3(0f, 0f, 9f);
        for (int i = 0; i < crowd.Count; i++) { crowd[i].isInvulnerable = true; crowd[i].controller.enabled = false; var q = spot + new Vector3((i % 10 - 4.5f) * 1.1f, 0f, i / 10 * 1.6f); if (Physics.Raycast(q + Vector3.up * 40f, Vector3.down, out hit, 200f, 1)) q = hit.point; crowd[i].SetPositionAndRotation(q, Quaternion.Euler(0f, 180f, 0f)); }
        var c0 = spot + new Vector3(0f, .9f, 2.5f); cam.fieldOfView = 55f; cam.transform.position = c0 + new Vector3(0f, 1.6f, -10f); cam.transform.LookAt(c0);
        for (int i = 0; i < 3; i++) { On = false; yield return Cost("crowd of " + crowd.Count + ", off", 5f); On = true; yield return Cost("crowd of " + crowd.Count + ", on", 5f); } yield return Shot("crowd-on");
        foreach (var a in crowd) if (a != null) { a.isInvulnerable = false; a.controller.enabled = true; }
        Check(!(bool)AccessTools.Field(Moves, "failed").GetValue(null), "it never stopped by an error"); Check(ticks > 0 && posed > 0, "soldiers were posed");
    }
}
