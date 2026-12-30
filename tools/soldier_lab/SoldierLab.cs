// Developer plugin, never shipped: lines up our own soldiers (every faction, every job, near and far version), takes real
// screenshots, compares the cost with the game's soldiers and writes results.txt next to this DLL, then closes the game. For a
// separate copy of the game, not for a player's own install. build.sh <game dir> [out dir]. Runs under the same lab.sh as gun_lab.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.soldierlab", "Soldier lab", "1.0")]
public class SoldierLab : BaseUnityPlugin
{
    static bool? near;
    string dir; bool started; int errors, failed; float since; Type Kit, Build, Role; Camera cam; Vector3 spot; readonly List<Actor> line = new List<Actor>(); readonly List<Vector3> places = new List<Vector3>(); Quaternion facing = Quaternion.identity;

    void Awake()
    {
        dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now);
    }
    static void CloseIs(ref bool __result) { if (near.HasValue) __result = near.Value; }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || t.Contains("[Soldiers]") || t.Contains("[Gear]")) && errors++ < 80) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + (k == LogType.Exception ? " | " + st.Replace("\n", " < ") : "") + "\n"); }
    void Check(bool ok, string what) { if (!ok) failed++; W((ok ? "ok    " : "WRONG ") + what); }
    void Update()
    {
        if (started || Time.frameCount % 30 != 0) return;
        if (!GameManager.IsInMainMenu() || !ModManager.instance.contentHasFinishedLoading) { since = 0f; return; }
        since += Time.unscaledDeltaTime * 30f; if (since < 6f) return;
        started = true; StartCoroutine(Safe());
    }
    void LateUpdate()
    {
        for (int i = 0; i < line.Count; i++) if (line[i] != null && !line[i].dead) line[i].SetPositionAndRotation(places[i], facing);
    }
    IEnumerator Safe()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Run());
        while (stack.Count > 0) { object c = null; bool more = false; try { more = stack.Peek().MoveNext(); if (more) c = stack.Peek().Current; } catch (Exception e) { W("FAILED " + e); failed++; break; } if (!more) { stack.Pop(); continue; } var n = c as IEnumerator; if (n != null && !(c is CustomYieldInstruction)) { stack.Push(n); continue; } yield return c; }
        W("== done, " + failed + " checks failed, " + errors + " log lines"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".jpg"), t.EncodeToJPG(90)); Destroy(t); }
    static WaitForSecondsRealtime Wait(float s) { return new WaitForSecondsRealtime(s); }

    Vector3 Ground(Vector3 p) { RaycastHit h; return Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out h, 200f, 1) ? h.point : p; }
    void Look(Vector3 at, Vector3 from, float fov) { cam.enabled = true; cam.fieldOfView = fov; cam.transform.position = from; cam.transform.LookAt(at); }
    static object Part(Type t, string name) { return Enum.Parse(t, name); }
    void Wear(int team, string faction, string color) { AccessTools.Method(Kit, "SetTeam").Invoke(null, new object[] { team, faction, color }); }
    List<Actor> Bots(int team, int n) { return ActorManager.instance.actors.Where(a => a != null && a.aiControlled && a.team == team && !a.dead && !a.IsSeated()).Take(n).ToList(); }
    static string MeshName(Actor a) { var m = a.skinnedRenderer.sharedMesh; return m == null ? "none" : m.name; }

    // Stands these soldiers in rows, faces to the camera, and keeps them there.
    void Rows(List<Actor> who, int wide, float step)
    {
        line.Clear(); places.Clear();
        for (int i = 0; i < who.Count; i++) { line.Add(who[i]); places.Add(Ground(spot + new Vector3((i % wide - (Mathf.Min(wide, who.Count) - 1) * .5f) * step, 0f, i / wide * 1.6f))); if (who[i].controller is AiActorController) who[i].controller.enabled = false; }
    }
    void Free() { foreach (var a in line) if (a != null && a.controller != null) a.controller.enabled = true; line.Clear(); places.Clear(); }

    IEnumerator Cost(string what, float seconds)
    {
        yield return Wait(2.5f); var ms = new List<float>(); float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < seconds) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
        ms.Sort(); W("cost  " + what + ": middle " + ms[ms.Count / 2].ToString("0.0") + " ms, average " + ms.Average().ToString("0.0") + ", slowest 1% " + ms[ms.Count * 99 / 100].ToString("0.0") + ", " + ms.Count + " frames");
    }

    IEnumerator Run()
    {
        Kit = AccessTools.TypeByName("RavenfieldController.SoldierKit"); Build = AccessTools.TypeByName("RavenfieldController.SoldierBuild"); Role = AccessTools.TypeByName("RavenfieldController.GearRole");
        var h = new Harmony("nick.soldierlab"); h.Patch(AccessTools.Method(Kit, "Close"), postfix: new HarmonyMethod(typeof(SoldierLab), "CloseIs"));
        var ours = ModManager.instance.actorSkins.Where(s => s != null && s.characterSkin != null && s.characterSkin.mesh != null && s.characterSkin.mesh.name.StartsWith("Reloaded soldier")).ToList();
        Check(ours.Count == 18, ours.Count + " of our skins in the game's list of " + ModManager.instance.actorSkins.Count);
        Wear(0, "eagle", "olive"); Wear(1, "raven", "red");
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 32); p.configuration.SetInt("countTeam1", 32);
        W("starting Dustbowl"); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        yield return Wait(8f);
        var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var from = Ground(ActorManager.instance.spawnPoints[0].transform.position);
        me.SpawnAt(from + Vector3.up * .3f, Quaternion.Euler(0f, 40f, 0f), new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15") });
        try { LoadoutUi.Hide(); } catch (Exception e) { W("hide: " + e.Message); }
        yield return Wait(12f);
        W("wearing: " + string.Join(" | ", ActorManager.instance.actors.Where(a => a != null).GroupBy(a => a.team + " " + (a.aiControlled ? "" : "(you) ") + MeshName(a)).Select(g => g.Count() + "x " + g.Key).ToArray()));
        Check(ActorManager.instance.actors.Where(a => a != null && !a.dead).All(a => MeshName(a).StartsWith("Reloaded soldier")), "every living soldier wears ours");

        cam = new GameObject("lab camera").AddComponent<Camera>(); cam.CopyFrom(ctrl.fpCamera); cam.cullingMask = ~(1 << 5 | 1 << 18); cam.depth = 50f; cam.nearClipPlane = .05f; DontDestroyOnLoad(cam.gameObject);
        yield return Shot("0-first-person-behind-lab"); cam.enabled = false; yield return Shot("0-first-person");
        spot = Ground(from + Quaternion.Euler(0f, 40f, 0f) * new Vector3(0f, 0f, 9f)); facing = Quaternion.Euler(0f, 180f, 0f);

        // You, from outside, with your own parts.
        near = true; var at0 = me.CenterPosition(); Look(at0 + Vector3.up * .15f, at0 + Quaternion.Euler(0f, 40f, 0f) * new Vector3(-1.3f, .5f, 2.2f), 45f); yield return Wait(.6f); yield return Shot("1-you"); W("you wear " + MeshName(me));

        // Every faction in a line: what the game's own jobs put on them, then the same line with the far version, then from behind.
        var rounds = new[] { new[] { "eagle", "olive" }, new[] { "raven", "red" }, new[] { "irregulars", "orange" }, new[] { "eagle", "blue" }, new[] { "raven", "gray" }, new[] { "irregulars", "tan" } };
        for (int r = 0; r < rounds.Length; r++)
        {
            var name = "2-" + rounds[r][0] + "-" + rounds[r][1]; Wear(0, rounds[r][0], rounds[r][1]);
            float w0 = Time.realtimeSinceStartup; while (Bots(0, 7).Count < 7 && Time.realtimeSinceStartup - w0 < 20f) yield return null;
            var who = Bots(0, 7); Rows(who, 7, 1.15f); near = true; yield return Wait(4f);
            var mid = spot + Vector3.up * .95f;
            Look(mid, mid + new Vector3(0f, .35f, -6.5f), 40f); yield return Wait(.3f); yield return Shot(name + "-front"); W(name + ": " + string.Join(" | ", who.Select(MeshName).ToArray()));
            Look(mid, mid + new Vector3(0f, .5f, 6.5f), 40f); yield return Wait(.3f); yield return Shot(name + "-back");
            Look(places[3] + Vector3.up * 1.35f, places[3] + new Vector3(.7f, 1.6f, -1.9f), 40f); yield return Wait(.3f); yield return Shot(name + "-close");
            if (r < 3)
            {
                near = false; yield return Wait(4f); Look(mid, mid + new Vector3(0f, .35f, -6.5f), 40f); yield return Wait(.3f); yield return Shot(name + "-far-version"); near = true; yield return Wait(3f);
                var fallen = who[3]; fallen.KillSilently(); who[2].KnockOver(Vector3.back * 200f); yield return Wait(1.6f); Look(places[3] + Vector3.up * .3f, places[3] + new Vector3(1f, 2f, -3f), 45f); yield return Wait(.2f); yield return Shot(name + "-fallen"); W("fallen wears " + (fallen.skinnedRendererRagdoll.sharedMesh != null ? fallen.skinnedRendererRagdoll.sharedMesh.name : "none"));
            }
            Free();
        }

        // Every job, on objects made for the menus: no game scripts, the same models.
        var made = new List<GameObject>(); var jobsOf = Enum.GetNames(Role).Where(n => (bool)AccessTools.Method(Build, "Covers").Invoke(null, new[] { Part(Role, n) })).ToArray();
        foreach (var f in new[] { "eagle/olive", "raven/red", "irregulars/orange" })
        {
            var k = f.Split('/');
            for (int i = 0; i < jobsOf.Length; i++)
            {
                var b = AccessTools.Method(Build, "For").Invoke(null, new[] { k[0], k[1], Part(Role, jobsOf[i]) });
                var go = AccessTools.Method(Kit, "Stage").Invoke(null, new[] { b }) as GameObject; if (go == null) { Check(false, "preview " + f + " " + jobsOf[i]); continue; }
                go.transform.position = Ground(spot + new Vector3((i - (jobsOf.Length - 1) * .5f) * 1.15f, 0f, 0f)); go.transform.rotation = facing; made.Add(go);
            }
            var mid = spot + Vector3.up * .95f; Look(mid, mid + new Vector3(0f, .4f, -8f), 40f); yield return Wait(.3f); yield return Shot("3-jobs-" + k[0]);
            Look(mid, mid + new Vector3(0f, .6f, 8f), 40f); yield return Wait(.3f); yield return Shot("3-jobs-" + k[0] + "-back");
            foreach (var go in made) { Destroy(go.GetComponent<MeshFilter>().sharedMesh); Destroy(go); } made.Clear();
        }
        W("jobs left to right (seen from the front, mirrored): " + string.Join(", ", jobsOf));

        // What it costs: the same 40 soldiers standing close to the camera, in the game's model, ours near, ours far, twice over.
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var stock = ActorManager.instance.defaultActorSkin;
        Wear(0, "eagle", "olive"); Wear(1, "raven", "red"); yield return Wait(12f);
        var crowd = Bots(0, 20).Concat(Bots(1, 20)).ToList(); Rows(crowd, 10, 1.1f); W("crowd of " + crowd.Count); foreach (var a in crowd) a.isInvulnerable = true;
        var c0 = spot + new Vector3(0f, .9f, 2.5f); Look(c0, c0 + new Vector3(0f, 1.6f, -10f), 55f);
        for (int turn = 0; turn < 2; turn++)
        {
            ActorManager.SetGlobalTeamSkin(0, stock); ActorManager.SetGlobalTeamSkin(1, stock); yield return Cost("game's own soldiers", 6f); if (turn == 0) yield return Shot("4-crowd-game");
            near = true; Wear(0, "eagle", "olive"); Wear(1, "raven", "red"); yield return Wait(8f); yield return Cost("ours, near version", 6f); if (turn == 0) yield return Shot("4-crowd-ours");
            near = false; yield return Wait(8f); yield return Cost("ours, far version", 6f);
        }
        foreach (var a in crowd) if (a != null) a.isInvulnerable = false; Free(); near = null;

        // A real battle from the player's own eyes, near and far chosen by distance.
        cam.enabled = false;
        for (int turn = 0; turn < 2; turn++)
        {
            ActorManager.SetGlobalTeamSkin(0, stock); ActorManager.SetGlobalTeamSkin(1, stock); yield return Cost("battle, game's own", 10f);
            Wear(0, "eagle", "olive"); Wear(1, "raven", "red"); yield return Wait(6f); yield return Cost("battle, ours", 10f);
        }
        yield return Shot("5-battle");
        W("wearing: " + string.Join(" | ", ActorManager.instance.actors.Where(a => a != null).GroupBy(a => a.team + " " + (MeshName(a).Contains("soldier far") ? "far" : "near")).Select(g => g.Count() + "x " + g.Key).ToArray()));
    }
}
