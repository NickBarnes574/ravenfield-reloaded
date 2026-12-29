// Developer plugin, never shipped: plays the loadout screen by itself (weapons, parts, slots, filter, deploy), takes real
// screenshots and writes results.txt next to this DLL, then closes the game. For a separate copy of the game, not for a
// player's own install. build.sh <game dir> [out dir]. Runs under the same lab.sh as tools/gun_lab.
// With a file only.txt next to this DLL (one weapon name per line) it shows just those weapons, from both sides, logs how each is
// built (Facts) and stops: a short run for a weapon that stands wrong on the loadout screen.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

[BepInPlugin("nick.loadoutlab", "Loadout lab", "1.0")]
public class LoadoutLab : BaseUnityPlugin
{
    string dir; bool started; int errors, failed; float since; Type T, Nav, Picker; object S;
    void Awake() { dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now); }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || t.Contains("[Loadout] m") || t.Contains("MISMATCH") || t.Contains("[Guns]")) && errors++ < 80) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + (k == LogType.Exception ? " | " + st.Replace("\n", " < ") : "") + "\n"); }
    void Update()
    {
        if (started || Time.frameCount % 30 != 0) return;
        if (!GameManager.IsInMainMenu() || !ModManager.instance.contentHasFinishedLoading) { since = 0f; return; }
        since += Time.unscaledDeltaTime * 30f; if (since < 6f) return;
        started = true; StartCoroutine(Safe());
    }
    IEnumerator Safe()
    {
        var r = Run(); var stack = new Stack<IEnumerator>(); stack.Push(r);
        while (stack.Count > 0) { object c = null; bool more = false; try { more = stack.Peek().MoveNext(); if (more) c = stack.Peek().Current; } catch (Exception e) { W("FAILED " + e); failed++; break; } if (!more) { stack.Pop(); continue; } var n = c as IEnumerator; if (n != null && !(c is CustomYieldInstruction)) { stack.Push(n); continue; } yield return c; }
        W("== done, " + failed + " checks failed, " + errors + " log lines"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".jpg"), t.EncodeToJPG(90)); Destroy(t); }
    static WaitForSecondsRealtime Wait(float s) { return new WaitForSecondsRealtime(s); }
    void Check(bool ok, string what) { if (!ok) failed++; W((ok ? "ok    " : "WRONG ") + what); }

    object Get(string f) { return AccessTools.Field(T, f).GetValue(S); }
    object Do(string m, params object[] a) { return AccessTools.Method(T, m).Invoke(S, a); }
    bool Open { get { return (bool)AccessTools.Property(T, "IsOpen").GetValue(S, null); } }
    void Dir(float x, float y) { Do("OnDirection", new Vector2(x, y)); }
    GameObject Focus { get { return AccessTools.Property(Nav, "CurrentFocus").GetValue(null, null) as GameObject; } }
    // As A on the controller: a click on what has the highlight.
    void A() { var f = Focus; var b = f != null ? f.GetComponent<Button>() : null; if (b == null) { W("WRONG nothing to press"); failed++; } else b.onClick.Invoke(); }
    string Area { get { return Get("area").ToString(); } }
    string InSlot(int s) { var e = AccessTools.Method(Picker, "InSlot").Invoke(null, new object[] { s }) as WeaponManager.WeaponEntry; return e != null ? e.name : "nothing"; }
    string Stand { get { return (bool)Get("gunUp") ? "gun with parts" : (bool)Get("standUp") ? "3D model" : "flat picture"; } }

    // Through every part tile of a gun with the controller's moves, down to the saved builds and back up to the list.
    IEnumerator Walk(string gun, int parts, bool barrel)
    {
        const int builds = 9; Do("TourWeapon", gun); yield return Wait(1f); Dir(1, 0); yield return Wait(.8f); Check(Area == "Tiles" && InSlot(0) == gun, gun + ": right goes to its parts"); if (Area != "Tiles") yield break;
        var tiles = ((IList)Get("tiles")).Cast<object>().Select(t => (GameObject)AccessTools.Field(t.GetType(), "Go").GetValue(t)).ToList(); var caps = ((IList)Get("tiles")).Cast<object>().Select(t => ((Text)AccessTools.Field(t.GetType(), "Caption").GetValue(t)).text).ToList();
        var up = Enumerable.Range(0, tiles.Count).Where(i => i != builds && tiles[i].activeInHierarchy).ToList(); Check(up.Count == parts, gun + ": " + up.Count + " part tiles: " + string.Join(", ", up.Select(i => caps[i]).ToArray())); Check(up.Any(i => caps[i] == "BARREL") == barrel, gun + (barrel ? ": has a Barrel tile" : ": no Barrel tile"));
        Func<GameObject, Rect> at = g => { var c = new Vector3[4]; ((RectTransform)g.transform).GetWorldCorners(c); return new Rect(c[0], c[2] - c[0]); };
        var wide = at(tiles[builds]); Check(tiles[builds].activeInHierarchy && up.All(i => at(tiles[i]).yMin >= wide.yMax) && wide.width > at(tiles[up[0]]).width * 2.5f, gun + ": SAVED BUILDS lies wide under them");
        var seen = new List<int>(); bool lit = true, home = true; Func<int> now = () => (int)Get("tile"); yield return Shot("28-" + gun.Replace(' ', '_') + "-parts");
        for (int row = 0; row < 6 && now() != builds; row++)
        {
            int first = now(), steps = 0; seen.Add(first); lit &= Focus == tiles[first];
            for (; steps < 5; steps++) { int was = now(); Dir(1, 0); yield return Wait(.25f); if (now() == was) break; seen.Add(now()); lit &= Focus == tiles[now()]; }
            for (; steps > 0; steps--) { Dir(-1, 0); yield return Wait(.2f); } home &= Area == "Tiles" && now() == first; Dir(0, -1); yield return Wait(.25f);
        }
        Check(seen.Count == up.Count && seen.OrderBy(i => i).SequenceEqual(up), gun + ": right and down reach every tile once: " + string.Join(", ", seen.Select(i => caps[i]).ToArray())); Check(home, gun + ": left goes back along each row");
        Check(now() == builds && Area == "Tiles" && Focus == tiles[builds] && lit, gun + ": down ends on SAVED BUILDS, the highlight went along"); yield return Shot("28-" + gun.Replace(' ', '_') + "-builds");
        int ups = 0; while (ups < 6 && now() != up[0]) { Dir(0, 1); yield return Wait(.25f); ups++; } Check(now() == up[0] && Focus == tiles[up[0]], gun + ": up goes back to the first tile, " + ups + " steps");
        Dir(-1, 0); yield return Wait(.5f); Check(Area == "List" && InSlot(0) == gun && Focus != null && Focus.name == "RF Row", gun + ": left goes back to the weapons");
    }

    // The short run: the weapons in only.txt.
    IEnumerator Only(List<string> want)
    {
        var stand = AccessTools.TypeByName("RavenfieldController.LoadoutStand"); var turn = AccessTools.Method(stand, "Turn"); var done = new HashSet<string>();
        for (int slot = 0; slot < 7; slot++)
        {
            Do("GoSlot", slot); yield return Wait(.3f); if ((int)Get("slot") != slot) continue;
            var raw = ((IList)Get("lines")).Cast<object>().Select(l => AccessTools.Field(l.GetType(), "Item").GetValue(l)).Select(i => (string)AccessTools.Field(i.GetType(), "Name").GetValue(i)).ToList();
            foreach (var n in raw)
            {
                if (n == null || !want.Contains(n) || !done.Add(n)) continue;
                Do("TourWeapon", n); yield return Wait(.8f); string file = "o-" + n.Replace(' ', '_') + "-"; W("## " + n + ", screen slot " + slot + ", " + Stand);
                try { Facts(n, AccessTools.Field(stand, "model").GetValue(null) as GameObject, (Vector3)AccessTools.Field(stand, "size").GetValue(null)); } catch (Exception e) { W("facts failed: " + e); }
                yield return Shot(file + "a"); turn.Invoke(null, new object[] { 180f, 0f }); yield return Wait(1f); yield return Shot(file + "b"); turn.Invoke(null, new object[] { -180f, 0f });
            }
        }
        foreach (var n in want.Where(n => !done.Contains(n))) Check(false, "not in any slot: " + n);
    }
    static string V(Vector3 v) { return v.ToString("F2"); }
    static string PathOf(Transform t, Transform top) { if (t == null) return "none"; if (t == top) return "(root)"; string s = t.name; for (t = t.parent; t != null && t != top; t = t.parent) s = t.name + "/" + s; return t == null ? "OUTSIDE:" + s : s; }
    // The prefab as it comes and what the stand made of it. Directions and places are seen from the prefab's root.
    void Facts(string name, GameObject model, Vector3 size)
    {
        var e = WeaponManager.instance.allWeapons.First(x => x.name == name || model != null && model.name == "RF " + x.name); var root = e.prefab.transform; var w = e.prefab.GetComponent<Weapon>(); var body = w.thirdPersonTransform;
        W("  weapon slot " + e.slot + ", body " + PathOf(body, root) + ", held: rotation " + V(w.thirdPersonRotation) + " offset " + V(w.thirdPersonOffset) + " scale " + w.thirdPersonScale + ", body turned " + V((Quaternion.Inverse(root.rotation) * body.rotation).eulerAngles) + " size " + V(body.lossyScale) + ", root turned " + V(root.eulerAngles));
        foreach (var set in new[] { w.configuration.muzzles, w.configuration.optionalThirdPersonMuzzles }) foreach (var m in set ?? new Transform[0])
            if (m != null) W("  " + (set == w.configuration.muzzles ? "muzzle " : "third person muzzle ") + PathOf(m, root) + " at " + V(root.InverseTransformPoint(m.position)) + " points " + V(root.InverseTransformDirection(m.forward)) + (m.IsChildOf(body) ? ", in the body" : ""));
        foreach (var a in e.prefab.GetComponentsInChildren<Animator>(true)) W("  animator " + PathOf(a.transform, root) + (body.IsChildOf(a.transform) ? ", over the body" : ""));
        var cull = (w.cullInThirdPerson ?? new GameObject[0]).Where(g => g != null).ToList(); var mine = model != null ? model.GetComponentsInChildren<Renderer>(true).ToList() : new List<Renderer>();
        foreach (var r in e.prefab.GetComponentsInChildren<Renderer>(true))
        {
            var skin = r as SkinnedMeshRenderer; if (skin == null && !(r is MeshRenderer)) continue; var f = r.GetComponent<MeshFilter>(); var mesh = skin != null ? skin.sharedMesh : f != null ? f.sharedMesh : null; string path = PathOf(r.transform, root);
            bool inside = r.transform.IsChildOf(body); var by = cull.FirstOrDefault(g => r.transform.IsChildOf(g.transform)); var its = model != null ? mine.FirstOrDefault(x => PathOf(x.transform, model.transform) == path) : null;
            string why = its == null ? "gone" : its.enabled && its.gameObject.activeInHierarchy ? "shown" : !inside ? "hidden, not in the body" : by != null ? "hidden, culled by " + by.name : !r.enabled ? "hidden, off in the prefab" : its.enabled ? "hidden, inactive object" : "hidden, too far from the rest (Box) or no mesh";
            W("    " + why + ": " + path + (skin != null ? " [skinned, root bone " + PathOf(skin.rootBone, root) + "]" : "") + " " + (mesh != null ? mesh.name + " " + mesh.vertexCount + " points" : "no mesh") + (its != null && its.enabled ? ", on the stand at " + V(its.bounds.center - model.transform.parent.position) + " size " + V(its.bounds.size) : ""));
        }
        W("  stand: size " + V(size) + (model != null ? ", turned " + V(model.transform.eulerAngles) + ", scale " + model.transform.localScale.x.ToString("F2") : "")); var note = AccessTools.Field(AccessTools.TypeByName("RavenfieldController.LoadoutStand"), "Note"); if (note != null) W("  " + note.GetValue(null));
    }

    IEnumerator Run()
    {
        T = AccessTools.TypeByName("RavenfieldController.LoadoutScreen"); Nav = AccessTools.TypeByName("RavenfieldController.MenuNav"); Picker = AccessTools.TypeByName("RavenfieldController.WeaponPicker"); S = AccessTools.Field(T, "Instance").GetValue(null);
        var glyphs = AccessTools.Field(AccessTools.TypeByName("RavenfieldController.Glyphs"), "ForceDevice"); glyphs.SetValue(null, Enum.ToObject(AccessTools.TypeByName("RavenfieldController.PromptDevice"), 0));
        var kit = AccessTools.TypeByName("RavenfieldController.GunKit"); AccessTools.Property(kit, "Build").SetValue(null, AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunBuild"), "Parse").Invoke(null, new object[] { "", null }), null);      // always from the plain gun
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 4); p.configuration.SetInt("countTeam1", 4);
        W("starting Dustbowl, screen " + Screen.width + "x" + Screen.height); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        t0 = Time.realtimeSinceStartup; while (!LoadoutUi.IsOpen() && Time.realtimeSinceStartup - t0 < 60f) yield return null;
        yield return Wait(6f); Check(LoadoutUi.IsOpen(), "deploy screen is up"); yield return Shot("00-deploy");

        var sw = System.Diagnostics.Stopwatch.StartNew(); AccessTools.Method(T, "Show").Invoke(null, new object[] { 0 }); W("opened in " + sw.ElapsedMilliseconds + " ms"); yield return Wait(1.5f);
        Check(Open, "the loadout screen is open"); Check(Focus != null && Focus.name == "RF Row", "the highlight is on a weapon"); yield return Shot("01-primary");
        string only = Path.Combine(dir, "only.txt"); if (File.Exists(only)) { yield return Only(File.ReadAllLines(only).Select(l => l.Trim()).Where(l => l != "").ToList()); yield break; }
        // Every weapon in every slot as a 3D model: which ones stay flat.
        for (int slot = 0; slot < 7; slot++)
        {
            Do("GoSlot", slot); yield return Wait(.3f); if ((int)Get("slot") != slot) { W("slot " + slot + " is not there now"); continue; }
            var lines = (IList)Get("lines"); var names = new List<string>(); foreach (var l in lines) names.Add((string)AccessTools.Field(l.GetType(), "Name").GetValue(l));
            var raw = lines.Cast<object>().Select(l => AccessTools.Field(l.GetType(), "Item").GetValue(l)).Select(i => (string)AccessTools.Field(i.GetType(), "Name").GetValue(i)).ToList();
            float worst = 0f; int seen = 0; var flat = new List<string>();
            foreach (var n in raw.Skip(1))
            {
                Do("TourWeapon", n); t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < .32f) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                if (Stand == "flat picture") flat.Add(n); if (seen++ < 120) yield return Shot("w" + slot + "-" + seen.ToString("00"));
            }
            W("slot " + slot + ": " + names.Count + " lines, flat: " + string.Join(", ", flat.ToArray()) + ", slowest frame " + (worst * 1000f).ToString("0") + " ms");
        }
        // Pick another primary with A, then the M4 and its parts, as with the controller.
        Do("GoSlot", 0); yield return Wait(.6f); string had = InSlot(0);
        Dir(0, -1); yield return Wait(.6f); Dir(0, -1); yield return Wait(.6f); yield return Shot("10-other-compared"); A(); yield return Wait(.6f); Check(InSlot(0) != had, "A equips at once: " + had + " to " + InSlot(0)); yield return Shot("11-equipped");
        Check(Area == "List" && Open, "still on the list after equipping");
        var own = ((IList)Get("lines")).Cast<object>().Select(l => AccessTools.Field(l.GetType(), "Item").GetValue(l)).Where(i => (bool)AccessTools.Method(Picker, "CanCustomize").Invoke(null, new[] { i })).Select(i => (string)AccessTools.Field(i.GetType(), "Name").GetValue(i)).ToList();
        W("guns with parts: " + string.Join(", ", own.ToArray())); string gunName = own.First(n => n.Contains("PATRIOT"));
        foreach (var n in own.Where(n => n != gunName).Concat(new[] { gunName })) yield return Walk(n, n == gunName ? 9 : 8, n == gunName);      // the PATRIOT last: the rest goes on with it
        Do("TourWeapon", gunName); yield return Wait(1.2f); yield return Shot("20-gun"); Dir(1, 0); yield return Wait(.8f); Check(Area == "Tiles" && InSlot(0) == gunName, "right: carries " + InSlot(0) + " and is on the parts"); yield return Shot("21-parts");
        Check(Focus != null && Focus.name == "RF Slot", "the highlight is on a part slot");
        A(); yield return Wait(.8f); Check(Area == "Options", "A opens the sights"); Dir(0, -1); yield return Wait(.6f); Dir(0, -1); yield return Wait(1f); yield return Shot("22-sights");
        string before = Get("build").ToString(); A(); yield return Wait(.9f); Check(Get("build").ToString() != before && Area == "Tiles", "A fits it and goes back to the parts: " + Get("build")); yield return Shot("23-sight-fitted");
        Dir(1, 0); yield return Wait(.3f); Dir(0, -1); yield return Wait(.5f); A(); yield return Wait(.6f); Dir(0, -1); yield return Wait(1f); yield return Shot("24-side"); Do("OnBack"); yield return Wait(.5f); Check(Area == "Tiles", "B goes back to the parts");
        Do("OpenTile", 7); yield return Wait(.5f); Dir(0, -1); Dir(0, -1); yield return Wait(1f); yield return Shot("25-paint"); Do("OnBack"); yield return Wait(.4f);
        Do("OpenTile", 8); yield return Wait(.5f); Dir(0, -1); Dir(0, -1); Dir(0, -1); yield return Wait(1f); yield return Shot("26-magazine-color"); Do("OnBack"); yield return Wait(.4f); Do("OpenTile", 9); yield return Wait(.5f); Dir(0, -1); Dir(0, -1); yield return Wait(1f); yield return Shot("27-builds"); Do("OnBack"); yield return Wait(.4f); Do("OnBack"); yield return Wait(.5f); Check(Area == "List" && Open, "B again goes to the weapons");
        // Slots, filter, search.
        Do("OnTab", 1); yield return Wait(1f); yield return Shot("30-secondary"); Check((int)Get("slot") == 1, "RB goes to the secondary weapon");
        Do("OnTab", 1); yield return Wait(1f); yield return Shot("31-gear"); Do("GoSlot", 0); yield return Wait(.5f); Do("PickFilter"); yield return Wait(.7f); yield return Shot("32-filter");
        var fp = AccessTools.TypeByName("RavenfieldController.SourcePicker"); AccessTools.Method(fp, "Close").Invoke(AccessTools.Field(fp, "Instance").GetValue(null), null); yield return Wait(.5f); Check(Focus != null && Focus.name == "RF Row", "back on the list after the filter");
        Do("TourState", "empty"); yield return Wait(.6f); yield return Shot("33-nothing-found"); Do("GoSlot", 1); Do("GoSlot", 0); yield return Wait(.5f);
        glyphs.SetValue(null, Enum.ToObject(AccessTools.TypeByName("RavenfieldController.PromptDevice"), 2)); yield return Wait(.8f); yield return Shot("40-keyboard");
        foreach (var size in new[] { new[] { 1280, 800 }, new[] { 1920, 1080 }, new[] { 1720, 720 } }) { Screen.SetResolution(size[0], size[1], false); yield return Wait(2f); Dir(1, 0); yield return Wait(.8f); yield return Shot("41-" + size[0] + "x" + size[1]); W("size " + Screen.width + "x" + Screen.height); Do("OnBack"); yield return Wait(.3f); }
        Screen.SetResolution(1280, 720, false); yield return Wait(1.5f);
        glyphs.SetValue(null, null);
        // B to the map and in again, then deploy from inside the parts.
        Do("OnBack"); yield return Wait(.8f); Check(!Open && LoadoutUi.IsOpen(), "B from the weapons goes to the map"); yield return Shot("50-map");
        LoadoutUi.instance.GetType(); AccessTools.Method(typeof(LoadoutUi), "OpenWeaponSelector").Invoke(LoadoutUi.instance, new object[] { 1 }); yield return Wait(.8f); Check(Open && (int)Get("slot") == 1, "a slot on the map opens the same screen there");
        Do("GoSlot", 0); yield return Wait(.5f); Dir(1, 0); yield return Wait(.5f); Do("OnPrimary"); yield return Wait(.2f); Check(!Open, "the Menu button leaves the screen");
        t0 = Time.realtimeSinceStartup; while ((LocalPlayer.actor.dead || LocalPlayer.actor.activeWeapon == null) && Time.realtimeSinceStartup - t0 < 40f) yield return null; yield return Wait(3f);
        var w = LocalPlayer.actor.activeWeapon; Check(!LocalPlayer.actor.dead && w != null && w.weaponEntry != null && w.weaponEntry.name == gunName, "deployed with " + (w != null && w.weaponEntry != null ? w.weaponEntry.name : "nothing")); yield return Shot("51-deployed");
    }
}
