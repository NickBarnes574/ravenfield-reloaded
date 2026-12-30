// Developer plugin, never shipped: takes one of the game's soldiers in hand, plays every way of standing, walking and holding a gun by
// itself and writes down the pose of his bones and how much of it moves (poses.txt), plus how each gun lies in the hands (guns.txt).
// Pictures too. For a separate copy of the game, not for a player's own install. build.sh <game dir> [out dir].
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.motionlab", "Motion lab", "1.0")]
public class MotionLab : BaseUnityPlugin
{
    string dir; bool started; int errors; float since; Actor him; Transform[] bones; Camera cam; Vector3 spot;
    void Awake() { dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now); }
    void W(string s) { Logger.LogInfo(s); To("results.txt", s); }
    void To(string file, string s) { File.AppendAllText(Path.Combine(dir, file), s + "\n"); }
    void OnLog(string t, string st, LogType k) { if (k == LogType.Exception && errors++ < 30) To("results.txt", "  log: " + t + " | " + st.Replace("\n", " < ")); }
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
        while (stack.Count > 0) { object c = null; bool more = false; try { more = stack.Peek().MoveNext(); if (more) c = stack.Peek().Current; } catch (Exception e) { W("FAILED " + e); break; } if (!more) { stack.Pop(); continue; } var n = c as IEnumerator; if (n != null && !(c is CustomYieldInstruction)) { stack.Push(n); continue; } yield return c; }
        W("== done, " + errors + " errors"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".jpg"), t.EncodeToJPG(90)); Destroy(t); }
    static WaitForSecondsRealtime Wait(float s) { return new WaitForSecondsRealtime(s); }
    Vector3 Ground(Vector3 p) { RaycastHit h; return Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out h, 200f, 1) ? h.point : p; }

    static string N(float f) { return Mathf.RoundToInt(f).ToString(); }
    static Vector3 Turn(Quaternion q) { if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); float a; Vector3 x; q.ToAngleAxis(out a, out x); return a < 0.01f ? Vector3.zero : x * a; }
    static string V(Vector3 v) { return N(v.x) + " " + N(v.y) + " " + N(v.z); }
    // Hips in cm and every bone's turn in degrees (axis times angle), all seen from the soldier's feet, facing +z.
    string Pose()
    {
        var root = him.transform; var s = new StringBuilder(V(root.InverseTransformPoint(bones[0].position) * 100f));
        foreach (var b in bones) s.Append("|" + V(Turn(Quaternion.Inverse(root.rotation) * b.rotation)));
        return s.ToString();
    }

    void Set(bool moving, float x, float z, bool sprint, bool crouch, bool idle, bool reload, float aimLayer)
    {
        var a = him.animator; a.SetBool("moving", moving); a.SetFloat("movement x", x); a.SetFloat("movement y", z); a.SetBool("sprinting", sprint); a.SetBool("crouched", crouch); a.SetBool("idle", idle); a.SetBool("reloading", reload); a.SetLayerWeight(1, aimLayer);
        var ik = a.GetComponent<ActorIk>(); ik.weight = 1f; ik.turnBody = !idle; ik.aimPoint = him.transform.position + him.transform.forward * 100f;
    }
    string Clips() { var a = him.animator; var s = ""; for (int l = 0; l < a.layerCount; l++) s += " L" + l + "(" + a.GetLayerName(l) + " " + a.GetLayerWeight(l).ToString("0.0") + "): " + string.Join(", ", a.GetCurrentAnimatorClipInfo(l).Select(c => c.clip.name + " " + c.clip.length.ToString("0.00") + "s x" + c.weight.ToString("0.00")).ToArray()); return s; }

    // Plays one way of moving for two seconds after settling, says how much each part moves and how far the feet slide, keeps some poses.
    IEnumerator Case(string name, bool moving, float x, float z, bool sprint, bool crouch, bool idle, bool reload, float aimLayer, int keep, bool picture)
    {
        Set(moving, x, z, sprint, crouch, idle, reload, aimLayer); const float dt = 1f / 60f; for (int i = 0; i < 90; i++) him.animator.Update(dt);
        W("--- " + name + Clips());
        var root = him.transform; var lo = new Vector3[bones.Length]; var hi = new Vector3[bones.Length]; for (int i = 0; i < bones.Length; i++) { lo[i] = Vector3.one * 99f; hi[i] = -lo[i]; }
        var feet = new[] { 15, 18 }; var was = new Vector3[2]; var low = new[] { 99f, 99f }; var tracks = new[] { new List<Vector3>(), new List<Vector3>() }; Vector3 going = new Vector3(x, 0f, z); var w = him.activeWeapon; float worst = 0f, span = 0f;
        var info = him.animator.GetCurrentAnimatorStateInfo(0); float cycle = Mathf.Clamp(info.length, .3f, 2f); int every = Mathf.Max(1, Mathf.RoundToInt(cycle / dt / Mathf.Max(1, keep)));
        for (int f = 0; f < 120; f++)
        {
            if (keep > 0 && f % every == 0 && f / every < keep) To("poses.txt", name + "#" + f / every + " " + Pose());
            for (int i = 0; i < bones.Length; i++) { var p = root.InverseTransformPoint(bones[i].position); lo[i] = Vector3.Min(lo[i], p); hi[i] = Vector3.Max(hi[i], p); }
            for (int k = 0; k < 2; k++) { var p = root.InverseTransformPoint(bones[feet[k]].position); tracks[k].Add(p); low[k] = Mathf.Min(low[k], p.y); }
            if (w != null && w.CurrentMuzzle() != null) worst = Mathf.Max(worst, Vector3.Angle(w.CurrentMuzzle().forward, root.forward));
            span = Mathf.Max(span, Vector3.Distance(bones[8].position, bones[12].position)); him.animator.Update(dt);
        }
        float slide = 0f, n = 0f; Vector3 mean = Vector3.zero;
        for (int k = 0; k < 2; k++) for (int f = 1; f < 120; f++) if (tracks[k][f].y < low[k] + .03f && tracks[k][f - 1].y < low[k] + .03f) { var v = (tracks[k][f] - tracks[k][f - 1]) / dt; mean += v; slide += (new Vector3(v.x, 0f, v.z) + going).magnitude; n++; }
        string moves = ""; foreach (int i in new[] { 0, 1, 2, 3, 4, 7, 8, 11, 12 }) moves += " " + bones[i].name + " " + ((hi[i] - lo[i]) * 100f).ToString("0.0");
        W("  state " + info.length.ToString("0.00") + " s; moves cm:" + moves);
        W("  gun off the way he faces, at most " + worst.ToString("0.0") + " deg; hands apart at most " + (span * 100f).ToString("0") + " cm" + (n > 0f ? "; foot on the ground slides " + (slide / n).ToString("0.00") + " m/s, moves back at " + (mean / n).ToString("0.00") + " for " + going.ToString("0.0") : ""));
        if (!picture) yield break;
        for (int i = 0; i < 2; i++)
        {
            var mid = him.transform.position + Vector3.up * .95f; cam.transform.position = mid + (i == 0 ? him.transform.right * -2.6f + him.transform.forward * .5f : him.transform.forward * 2.4f + him.transform.right * 1f) + Vector3.up * .15f; cam.transform.LookAt(mid); yield return Shot(name.Replace(" ", "-") + (i == 0 ? "-side" : "-front"));
            for (int f = 0; f < 9; f++) him.animator.Update(dt);
        }
    }

    // How a gun lies in the game: in the frame of its own middle line, muzzle ahead (+z), up +y, zero = the right hand's grip.
    void Gun(Weapon w, WeaponManager.WeaponEntry e)
    {
        var m = w.CurrentMuzzle(); if (m == null || w.thirdPersonTransform == null) return;
        var hand = bones[8]; var fwd = m.forward; var rot = Quaternion.LookRotation(fwd, Vector3.up); var inv = Quaternion.Inverse(rot); Vector3 o = hand.position; var pts = new List<Vector3>(); int locked = 0;
        foreach (var r in w.thirdPersonTransform.GetComponentsInChildren<MeshFilter>(true)) { if (r.sharedMesh == null) continue; if (!r.sharedMesh.isReadable) { locked++; continue; } foreach (var v in r.sharedMesh.vertices) pts.Add(inv * (r.transform.TransformPoint(v) - o)); }
        string prof = ""; for (float z = -.4f; z < .9f; z += .1f) { var s = pts.Where(p => p.z >= z && p.z < z + .1f).ToList(); prof += s.Count == 0 ? " -" : " " + N(s.Min(p => p.y) * 100f) + "/" + N(s.Max(p => p.y) * 100f) + "/" + N(s.Average(p => p.x) * 100f); }
        To("guns.txt", e.name + " | " + e.type + " slot " + e.slot + " pose " + w.configuration.pose + " | muzzle " + V(inv * (m.position - o) * 100f) + " | left hand " + V(inv * (bones[12].position - o) * 100f) + " | locked " + locked + " | tp " + w.thirdPersonOffset.ToString("F2") + w.thirdPersonRotation.ToString("F0") + w.thirdPersonScale.ToString("0.00") + " | bottom/top/side per 10 cm from -40:" + prof);
    }

    IEnumerator Run()
    {
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 4); p.configuration.SetInt("countTeam1", 1);
        W("starting Dustbowl"); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        yield return Wait(8f); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var from = Ground(ActorManager.instance.spawnPoints[0].transform.position);
        me.SpawnAt(from + Vector3.up * .3f, Quaternion.identity, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15") });
        try { LoadoutUi.Hide(); } catch (Exception e) { W("hide: " + e.Message); }
        yield return Wait(3f); me.isInvulnerable = true;
        while (him == null && Time.realtimeSinceStartup - t0 < 200f) { him = ActorManager.instance.actors.FirstOrDefault(a => a != null && a.aiControlled && !a.dead && !a.IsSeated() && a.team == me.team); yield return null; }
        // open, flat ground if there is some near
        spot = from; float best = 99f; for (int i = 0; i < 160; i++) { var c = Ground(from + Quaternion.Euler(0f, i * 47f, 0f) * new Vector3(0f, 0f, 8f + i * .6f)); float d = 0f; for (int k = 0; k < 8; k++) { var q = c + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 3f; d = Mathf.Max(d, Mathf.Abs(Ground(q).y - c.y) + (Physics.CheckSphere(c + Vector3.up * 1.6f, 1.4f, 1) ? 5f : 0f)); } if (d < best) { best = d; spot = c; } if (best < .05f) break; }
        him.isInvulnerable = true; him.controller.enabled = false; him.SetPositionAndRotation(spot, Quaternion.Euler(0f, 30f, 0f)); yield return Wait(1f); him.enabled = false; him.SetPositionAndRotation(spot, Quaternion.Euler(0f, 30f, 0f)); him.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; him.animator.applyRootMotion = false;
        foreach (var rb in him.GetComponents<Rigidbody>()) rb.isKinematic = true;
        bones = him.skinnedRenderer.bones; W("bones: " + string.Join(", ", bones.Select(b => b.name + " < " + b.parent.name).ToArray())); W("weapon hangs on " + him.controller.WeaponParent().parent.name + " at " + him.controller.WeaponParent().localPosition.ToString("F3") + him.controller.WeaponParent().localEulerAngles.ToString("F0") + ", scale " + bones[0].lossyScale.ToString("F2"));
        W("floor to feet: " + (him.transform.position.y - spot.y).ToString("F3") + ", speeds: " + string.Join(" ", ActorManager.instance.actors.Where(a => a != null && a.aiControlled && a != him).Select(a => a.Velocity().magnitude.ToString("0.0")).ToArray()));
        for (int i = 0; i < 19; i++) W("bone " + i + " at rest from its parent, mm: " + V(bones[i].localPosition * bones[i].parent.lossyScale.x * 1000f));
        cam = new GameObject("lab camera").AddComponent<Camera>(); cam.CopyFrom(ctrl.fpCamera); cam.cullingMask = ~(1 << 5 | 1 << 18); cam.depth = 50f; cam.nearClipPlane = .05f; cam.fieldOfView = 45f; cam.enabled = true;

        var all = WeaponManager.instance.allWeapons.Where(e => e.prefab != null && e.prefab.GetComponent<Weapon>() != null).ToList();
        W("weapons by pose: " + string.Join("; ", all.GroupBy(e => e.prefab.GetComponent<Weapon>().configuration.pose).OrderBy(g => g.Key).Select(g => g.Key + ": " + g.Count() + " (" + string.Join(", ", g.Take(6).Select(e => e.name).ToArray()) + ")").ToArray()));
        var rifle = all.First(e => e.prefab.name == "AR-15"); him.EquipNewWeaponEntry(rifle, 0, true); him.activeWeapon.Show(); yield return null;
        yield return Case("stand alert", false, 0f, 0f, false, false, false, false, 1f, 1, true);
        yield return Case("stand idle", false, 0f, 0f, false, false, true, false, 1f, 1, true);
        yield return Case("walk 1", true, 0f, 1f, false, false, true, false, 1f, 0, false);
        yield return Case("walk 2 alert", true, 0f, 2f, false, false, false, false, 1f, 4, true);
        yield return Case("jog 3.2 alert", true, 0f, 3.2f, false, false, false, false, 1f, 6, true);
        yield return Case("jog 3.2 idle", true, 0f, 3.2f, false, false, true, false, 1f, 2, true);
        yield return Case("sprint 5.5", true, 0f, 5.5f, true, false, false, false, 0f, 4, true);
        yield return Case("side 1.5", true, 1.5f, 0f, false, false, false, false, 1f, 2, true);
        yield return Case("side 3", true, 3f, 0f, false, false, false, false, 1f, 0, false);
        yield return Case("back 2", true, 0f, -2f, false, false, false, false, 1f, 2, true);
        yield return Case("crouch still", false, 0f, 0f, false, true, false, false, 1f, 1, true);
        yield return Case("crouch walk 2", true, 0f, 2f, false, true, false, false, 1f, 2, true);
        yield return Case("reload", false, 0f, 0f, false, false, false, true, 1f, 2, true);
        // looking up, down and to the side
        foreach (var d in new[] { "up", "down", "right" }) { Set(false, 0f, 0f, false, false, false, false, 1f); var ik = him.animator.GetComponent<ActorIk>(); ik.aimPoint = him.transform.position + him.transform.rotation * (Quaternion.Euler(d == "up" ? -30f : d == "down" ? 30f : 0f, d == "right" ? 45f : 0f, 0f) * Vector3.forward) * 100f; for (int i = 0; i < 90; i++) him.animator.Update(1f / 60f); var want = (ik.aimPoint - him.CenterPosition()).normalized; To("poses.txt", "look " + d + "#0 " + Pose()); W("look " + d + ": gun off by " + Vector3.Angle(him.activeWeapon.CurrentMuzzle().forward, want).ToString("0.0")); }
        // the other ways of holding a weapon
        foreach (var g in all.GroupBy(e => e.prefab.GetComponent<Weapon>().configuration.pose).OrderBy(g => g.Key))
        {
            if (g.Key == rifle.prefab.GetComponent<Weapon>().configuration.pose) continue;
            him.EquipNewWeaponEntry(g.First(), 0, true); him.activeWeapon.Show(); yield return null; W("pose type " + g.Key + ": " + g.First().name);
            yield return Case("pose " + g.Key + " stand", false, 0f, 0f, false, false, false, false, 1f, 1, true);
            yield return Case("pose " + g.Key + " jog", true, 0f, 3.2f, false, false, false, false, 1f, 0, false);
        }
        int shown = 0; foreach (var e in all)
        {
            if (shown++ >= 70) break; Weapon w = null; try { w = him.EquipNewWeaponEntry(e, 0, true); him.activeWeapon.Show(); } catch (Exception x) { To("guns.txt", e.name + " failed " + x.Message); }
            yield return null; if (w == null) continue; Set(false, 0f, 0f, false, false, false, false, 1f); for (int i = 0; i < 60; i++) him.animator.Update(1f / 60f); try { Gun(w, e); } catch (Exception x) { To("guns.txt", e.name + " failed " + x.Message); }
        }
    }
}
