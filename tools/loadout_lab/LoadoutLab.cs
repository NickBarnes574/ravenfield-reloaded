// Developer plugin, never shipped: plays the loadout screen by itself (weapon list, workbench, deploy menu; with specops.txt a Spec Ops mission
// with the squad screen and every way in, "1 Island" in it = go in by 1 on Island; with all.txt every weapon), takes real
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
    string InSlot(int s) { var e = AccessTools.Method(Picker, "InSlot").Invoke(null, new object[] { s }) as WeaponManager.WeaponEntry; return e != null ? e.name : "nothing"; }
    string Stand { get { return (bool)Get("gunUp") ? "gun with parts" : (bool)Get("standUp") ? "3D model" : "flat picture"; } }

    // The short run: the weapons in only.txt.
    IEnumerator Only(List<string> want)
    {
        var stand = AccessTools.TypeByName("RavenfieldController.LoadoutStand"); var turn = AccessTools.Method(stand, "Turn"); var done = new HashSet<string>();
        for (int slot = 0; slot < 8; slot++)
        {
            Do("GoSlot", slot); yield return Wait(.3f); if ((int)Get("slot") != slot) continue;
            var raw = ((IList)Get("lines")).Cast<object>().Select(l => AccessTools.Field(l.GetType(), "Item").GetValue(l)).Where(i => i != null).Select(i => (string)AccessTools.Field(i.GetType(), "Name").GetValue(i)).ToList();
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
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 4); p.configuration.SetInt("countTeam1", 4); string map = "Dustbowl";
        bool spec = File.Exists(Path.Combine(dir, "specops.txt"));
        if (spec)
        {
            var words = File.ReadAllText(Path.Combine(dir, "specops.txt")).Trim().Split(' '); if (words.Length > 1) map = words[1];
            var ms = AccessTools.TypeByName("RavenfieldController.MatchSettings"); var o = Activator.CreateInstance(ms); AccessTools.Field(ms, "Mode").SetValue(o, "Spec Ops"); AccessTools.Field(ms, "FieldsMode").SetValue(o, "Spec Ops"); AccessTools.Field(ms, "Fields").SetValue(o, new Dictionary<string, string> { { "x:so01.mission", "1" } });
            p = (GameModeParameters)AccessTools.Method(ms, "Build").Invoke(o, new object[] { MapEntryData.CreateBasicBuiltIn(map) }); W("mode " + p.gameMode.name);
        }
        W("starting " + map + ", screen " + Screen.width + "x" + Screen.height); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn(map), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        t0 = Time.realtimeSinceStartup; while (!LoadoutUi.IsOpen() && Time.realtimeSinceStartup - t0 < 60f) yield return null;
        yield return Wait(6f); Check(LoadoutUi.IsOpen(), "deploy screen is up");
        if (spec) { yield return Squad(map); yield break; }
        Check(Open, "the weapon list came first by itself"); if (!Open) { yield return Shot("00-not-offered"); AccessTools.Method(T, "Show").Invoke(null, new object[] { 0 }); yield return Wait(1.5f); }
        Check(Focus != null && Focus.name == "RF Row", "the highlight is on a weapon"); yield return Shot("01-primary");
        string only = Path.Combine(dir, "only.txt"); if (File.Exists(only)) { yield return Only(File.ReadAllLines(only).Select(l => l.Trim()).Where(l => l != "").ToList()); yield break; }
        // Every weapon in every category as a 3D model: which ones stay flat.
        bool all = File.Exists(Path.Combine(dir, "all.txt"));
        for (int slot = 0; all && slot < 8; slot++)
        {
            Do("GoSlot", slot); yield return Wait(.3f); if ((int)Get("slot") != slot) { W("slot " + slot + " is not there now"); continue; }
            var raw = Items().Select(Name).ToList(); float worst = 0f; int seen = 0; var flat = new List<string>();
            foreach (var n in raw)
            {
                Do("TourWeapon", n); t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < .32f) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                if (Stand == "flat picture") flat.Add(n); if (seen++ < 120) yield return Shot("w" + slot + "-" + seen.ToString("00"));
            }
            W("slot " + slot + ": " + raw.Count + " weapons, flat: " + string.Join(", ", flat.ToArray()) + ", slowest frame " + (worst * 1000f).ToString("0") + " ms");
        }
        // The controller's way: down the list, the next type, select, the categories.
        Do("GoSlot", 0); yield return Wait(.6f); string had = InSlot(0); int from = Cur;
        Dir(0, -1); yield return Wait(.6f); Dir(0, -1); yield return Wait(.8f); Check(Cur > from && Focus != null && Focus.name == "RF Row", "down goes on in the list, never onto a heading: " + from + " to " + Cur); yield return Shot("10-another-weapon");
        A(); yield return Wait(.6f); Check(InSlot(0) != had && Open, "A selects it: " + had + " to " + InSlot(0)); yield return Shot("11-selected");
        int was = Cur; Do("Jump", 1); yield return Wait(.9f); Check(Cur != was, "RT goes to the next type: line " + was + " to " + Cur); yield return Shot("12-next-type"); Do("Jump", -1); yield return Wait(.4f);
        for (int i = 1; i < 8; i++) { Do("OnTab", 1); yield return Wait(1f); yield return Shot("13-category-" + Get("slot")); } Do("GoSlot", 0); yield return Wait(.5f);
        Do("Find"); yield return Wait(.7f); yield return Shot("14-find"); var fp = AccessTools.TypeByName("RavenfieldController.SourcePicker"); AccessTools.Method(fp, "Close").Invoke(AccessTools.Field(fp, "Instance").GetValue(null), null); yield return Wait(.5f); Check(Focus != null && Focus.name == "RF Row", "back on the list after Find");
        Do("TourState", "empty"); yield return Wait(.6f); yield return Shot("15-nothing-found"); Do("GoSlot", 1); Do("GoSlot", 0); yield return Wait(.5f);

        // The workbench, for every gun with parts.
        var own = Items().Where(i => (bool)AccessTools.Method(Picker, "CanCustomize").Invoke(null, new[] { i })).Select(Name).ToList(); W("guns with parts: " + string.Join(", ", own.ToArray())); string gunName = own.First(n => n.Contains("PATRIOT"));
        foreach (var n in own.OrderBy(x => x == gunName ? 1 : 0)) yield return Bench(n);

        glyphs.SetValue(null, Enum.ToObject(AccessTools.TypeByName("RavenfieldController.PromptDevice"), 2)); yield return Wait(.8f); yield return Shot("40-keyboard");
        foreach (var size in new[] { new[] { 1280, 800 }, new[] { 1920, 1080 }, new[] { 1720, 720 } })
        {
            Screen.SetResolution(size[0], size[1], false); yield return Wait(2f); yield return Shot("41-list-" + size[0] + "x" + size[1]); Do("Edit"); yield return Wait(1.2f); yield return Shot("42-workbench-" + size[0] + "x" + size[1]); BDo("OnBack"); yield return Wait(.6f);
            Do("OnPrimary"); yield return Wait(1f); yield return Shot("44-soldier-" + size[0] + "x" + size[1]); SDo("OnPrimary"); yield return Wait(.8f); yield return Shot("43-deploy-" + size[0] + "x" + size[1]); AccessTools.Method(T, "Show").Invoke(null, new object[] { 0 }); yield return Wait(1f);
        }
        Screen.SetResolution(1280, 720, false); yield return Wait(1.5f); glyphs.SetValue(null, null);
        Do("OnPrimary"); yield return Wait(1.2f); yield return Soldier();
        SDo("OnPrimary"); yield return Wait(.9f); Check(!Open && !SOpen && LoadoutUi.IsOpen(), "the Menu button goes on to the deploy menu"); yield return Shot("50-deploy");
        yield return Wait(1f); Check(!Open, "the list does not come back by itself");
        AccessTools.Method(AccessTools.TypeByName("RavenfieldController.Screens"), "DeployStart").Invoke(null, new object[] { true }); W("deployed");
        t0 = Time.realtimeSinceStartup; float ride = 40f; bool shot = false; while ((LocalPlayer.actor.dead || LocalPlayer.actor.activeWeapon == null) && Time.realtimeSinceStartup - t0 < ride) { if (!shot && Time.realtimeSinceStartup - t0 > 12f) { shot = true; yield return Shot("51-on-the-way"); } yield return null; }
        yield return Wait(3f); W("in after " + (Time.realtimeSinceStartup - t0).ToString("0") + " s"); var w = LocalPlayer.actor.activeWeapon; Check(!LocalPlayer.actor.dead && w != null && w.weaponEntry != null && w.weaponEntry.name == gunName, "in with " + (w != null && w.weaponEntry != null ? w.weaponEntry.name : "nothing")); yield return Shot("52-in"); W("  team skin " + GameManager.instance.gameInfo.team[GameManager.PlayerTeam()].skin.name);
        // After a death it is straight to the deploy menu.
        LocalPlayer.actor.KillSilently(); t0 = Time.realtimeSinceStartup; while (!LoadoutUi.IsOpen() && Time.realtimeSinceStartup - t0 < 25f) { if (Time.realtimeSinceStartup - t0 > 8f) LoadoutUi.Show(false); yield return null; } yield return Wait(2f); Check(LoadoutUi.IsOpen() && !Open, "after a death: the deploy menu, not the list"); yield return Shot("53-after-death");
    }

    int Cur { get { return (int)Get("cur"); } }
    static string Name(object item) { return (string)AccessTools.Field(item.GetType(), "Name").GetValue(item); }
    List<object> Items() { return ((IList)Get("lines")).Cast<object>().Select(l => AccessTools.Field(l.GetType(), "Item").GetValue(l)).Where(i => i != null && !(bool)AccessTools.Field(i.GetType(), "Nothing").GetValue(i)).ToList(); }

    Type BT { get { return AccessTools.TypeByName("RavenfieldController.WorkbenchScreen"); } }
    object BS { get { return AccessTools.Field(BT, "Instance").GetValue(null); } }
    object BGet(string f) { return AccessTools.Field(BT, f).GetValue(BS); }
    object BDo(string m, params object[] a) { return AccessTools.Method(BT, m).Invoke(BS, a); }
    bool BOpen { get { return (bool)AccessTools.Property(BT, "IsOpen").GetValue(BS, null); } }
    string Kept(string gun) { var e = WeaponManager.instance.allWeapons.First(x => x.name == gun); return AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunKit"), "BuildOf", new[] { typeof(WeaponManager.WeaponEntry) }).Invoke(null, new object[] { e }).ToString(); }
    GameObject BRow(Func<object, bool> which) { foreach (DictionaryEntry kv in (IDictionary)BGet("rows")) if (which(kv.Value)) return (GameObject)kv.Key; return null; }
    static object Of(object row, string f) { return AccessTools.Field(row.GetType(), f).GetValue(row); }

    IEnumerator Bench(string gun)
    {
        string g = gun.Replace(' ', '_'); Do("TourWeapon", gun); yield return Wait(1f); yield return Shot("20-" + g + "-list"); string before = Kept(gun), carried = InSlot(0);
        Do("Edit"); yield return Wait(1.3f); Check(BOpen, gun + ": X opens the workbench"); if (!BOpen) yield break; Check(Focus != null && Focus.name.StartsWith("RF Item"), gun + ": the highlight is on a part"); yield return Shot("21-" + g + "-parts");
        W("  " + ((IDictionary)BGet("rows")).Count + " part rows");
        A(); yield return Wait(1f); yield return Shot("22-" + g + "-choices"); var other = BRow(r => Of(r, "Part") != null && !BGet("build").ToString().Contains((string)Of(Of(r, "Part"), "Id"))); Check(other != null, gun + ": there is another part to fit"); if (other != null) { other.GetComponent<Button>().onClick.Invoke(); yield return Wait(1f); }
        string now = BGet("build").ToString(); Check(now != before && Kept(gun) == before, gun + ": fitting a part changes the draft only: " + now); yield return Shot("23-" + g + "-fitted");
        BDo("OnTab", 1); yield return Wait(1f); yield return Shot("24-" + g + "-paint"); BDo("OnTab", 1); yield return Wait(1f); yield return Shot("25-" + g + "-builds"); BDo("OnTab", 1); yield return Wait(.6f);
        BDo("OnBack"); yield return Wait(.8f); yield return Shot("26-" + g + "-keep"); var am = AccessTools.TypeByName("RavenfieldController.ActionMenu"); var menu = AccessTools.Field(am, "Instance").GetValue(null); Check((bool)AccessTools.Property(am, "IsOpen").GetValue(menu, null), gun + ": B with changes asks first");
        var leave = ((GameObject)AccessTools.Field(am, "Root").GetValue(menu)).GetComponentsInChildren<Button>().FirstOrDefault(b => b.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("Leave"))); Check(leave != null, "there is a way out without changes"); if (leave != null) leave.onClick.Invoke(); yield return Wait(1f);
        Check(!BOpen && Open && Kept(gun) == before && InSlot(0) == carried, gun + ": left without changes, nothing kept"); Check(Focus != null && Focus.name == "RF Row", gun + ": the highlight is back on the list");
        Do("Edit"); yield return Wait(1f); A(); yield return Wait(.6f); other = BRow(r => Of(r, "Part") != null && !BGet("build").ToString().Contains((string)Of(Of(r, "Part"), "Id"))); if (other != null) other.GetComponent<Button>().onClick.Invoke(); yield return Wait(.8f); now = BGet("build").ToString(); BDo("OnPrimary"); yield return Wait(1.2f);
        Check(!BOpen && Open && Kept(gun) == now && InSlot(0) == gun, gun + ": confirmed, kept and carried"); yield return Shot("27-" + g + "-confirmed");
    }

    Type ST { get { return AccessTools.TypeByName("RavenfieldController.SoldierScreen"); } }
    object SS { get { return AccessTools.Field(ST, "Instance").GetValue(null); } }
    object SDo(string m, params object[] a) { return AccessTools.Method(ST, m).Invoke(SS, a); }
    bool SOpen { get { return (bool)AccessTools.Property(ST, "IsOpen").GetValue(SS, null); } }
    GameObject SRow(string slot, string key) { foreach (DictionaryEntry kv in (IDictionary)AccessTools.Field(ST, "rows").GetValue(SS)) { var p = Of(kv.Value, "Part"); if (Of(kv.Value, "Slot").ToString() == slot && !(bool)Of(kv.Value, "Reset") && (key == null ? p == null : p != null && (string)Of(p, "Key") == key)) return (GameObject)kv.Key; } return null; }
    IEnumerator Take(string slot, string key)
    {
        var r = SRow(slot, null); if (SRow(slot, key) == null) { Check(r != null, "soldier: " + slot + " is in the list"); if (r == null) yield break; r.GetComponent<Button>().onClick.Invoke(); yield return Wait(.9f); } yield return Shot("46-soldier-" + slot);
        r = SRow(slot, key); Check(r != null, "soldier: " + slot + " has " + key); if (r == null) yield break; r.GetComponent<Button>().onClick.Invoke(); yield return Wait(1f); yield return Shot("47-soldier-" + slot + "-" + key.Replace('+', '_'));
    }
    // The soldier page: a faction, a color and gear, kept only when going on.
    IEnumerator Soldier()
    {
        Check(SOpen && !Open, "the Menu button goes on to the soldier"); if (!SOpen) yield break; yield return Shot("45-soldier");
        yield return Take("Faction", "raven"); yield return Take("Color", "tan"); yield return Take("Headgear", "hood"); yield return Take("Pack", "radio"); yield return Take("Vest", "plate"); yield return Take("Eyewear", "none"); W("  soldier " + AccessTools.Field(ST, "build").GetValue(SS));
        SDo("OnBack"); yield return Wait(.8f); yield return Shot("48-soldier-keep"); var am = AccessTools.TypeByName("RavenfieldController.ActionMenu"); var menu = AccessTools.Field(am, "Instance").GetValue(null); Check((bool)AccessTools.Property(am, "IsOpen").GetValue(menu, null), "soldier: B with changes asks first");
        var leave = ((GameObject)AccessTools.Field(am, "Root").GetValue(menu)).GetComponentsInChildren<Button>().FirstOrDefault(b => b.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("Leave"))); if (leave != null) leave.onClick.Invoke();
        yield return Wait(1f); Check(Open && !SOpen, "B goes back to the weapons"); Do("OnPrimary"); yield return Wait(1f); W("  after B " + AccessTools.Field(ST, "build").GetValue(SS)); yield return Take("Faction", "eagle"); yield return Take("Color", "red"); yield return Take("Color", "olive"); yield return Take("Color", "blue"); yield return Take("Headgear", "beret");
    }

    // The squad screen (specops.txt; a word "few" at the end of it goes in with three soldiers, "alone" with nobody).
    static Type Of(string n) { return AccessTools.TypeByName("RavenfieldController." + n); }
    static object The(string n) { return AccessTools.Field(Of(n), "Instance").GetValue(null); }
    static bool Up(string n) { return (bool)AccessTools.Property(Of(n), "IsOpen").GetValue(The(n), null); }
    static object Call(string n, string m, params object[] a) { return AccessTools.Method(Of(n), m).Invoke(The(n), a); }
    static object Store(string p) { var f = AccessTools.Field(Of("SquadStore"), p); return f != null ? f.GetValue(null) : AccessTools.Property(Of("SquadStore"), p).GetValue(null, null); }
    static Array Mates { get { return (Array)AccessTools.Field(Of("SquadSetup"), "Mates").GetValue(Store("Now")); } }
    static string Kind(object m) { return m == null ? "nobody" : AccessTools.Field(m.GetType(), "Kind").GetValue(m).ToString(); }
    static string Line { get { return AccessTools.Field(Of("SquadSetup"), "Name").GetValue(Store("Now")) + ((bool)Store("Changed") ? " (changed)" : "") + ": " + string.Join(", ", Mates.Cast<object>().Select(Kind).ToArray()); } }
    static string MainOf(object m) { var e = AccessTools.Method(Of("SquadPlan"), "Main").Invoke(null, new[] { m }) as WeaponManager.WeaponEntry; return e != null ? e.name : "nothing"; }
    void Stand2(int i) { AccessTools.Field(Of("SquadScreen"), "cur").SetValue(The("SquadScreen"), i); Call("SquadScreen", "Focus"); }
    // Presses the entry of the open menu that starts with this.
    IEnumerator Menu(string start)
    {
        yield return Wait(.6f); Check(Up("ActionMenu"), "a menu is open for: " + start); if (!Up("ActionMenu")) yield break;
        var b = ((GameObject)AccessTools.Field(Of("ActionMenu"), "Root").GetValue(The("ActionMenu"))).GetComponentsInChildren<Button>().FirstOrDefault(x => x.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith(start))); Check(b != null, "it has: " + start); if (b != null) b.onClick.Invoke(); yield return Wait(.9f);
    }
    // The list of roles at the right of the squad screen and the role menu.
    static bool Picking(string screen) { return (bool)AccessTools.Field(Of(screen), "picking").GetValue(The(screen)); }
    static IList Choices(string screen) { return (IList)AccessTools.Field(Of("SquadColumns"), "choices").GetValue(The(screen)); }
    static string Get(object c, string f) { return (AccessTools.Field(c.GetType(), f).GetValue(c) ?? "").ToString(); }
    static GameObject CardOf(string screen, string name) { var l = Choices(screen); for (int i = 0; i < l.Count; i++) if (Get(l[i], "Name") == name) return (GameObject)((IList)AccessTools.Field(Of("SquadColumns"), "cards").GetValue(The(screen)))[i]; return null; }
    static string NameOf(string kind) { return kind == "nobody" ? "Leave this place empty" : (string)AccessTools.Method(Of("SquadPlanModel"), "Name").Invoke(null, new[] { Enum.Parse(Of("SquadKind"), kind) }); }
    void Tell(string screen) { foreach (var c in Choices(screen)) W("    " + Get(c, "Group") + " | " + Get(c, "Name") + " | " + Get(c, "Word") + (Get(c, "Now") == "True" ? " | now" : "") + (Get(c, "Off").Length > 0 ? " | off: " + Get(c, "Off") : "")); }
    IEnumerator Pick(int place, string kind)
    {
        string sq = "SquadScreen"; Stand2(place); yield return Wait(.4f); A(); yield return Wait(1f); Check(Picking(sq), "A opens the roles for place " + place); if (!Picking(sq)) yield break; Tell(sq); yield return Shot("72-roles-" + place);
        var row = CardOf(sq, NameOf(kind)); Check(row != null, "the list has " + kind); if (row == null) yield break; AccessTools.Method(Nav, "RequestFocus").Invoke(null, new object[] { row }); yield return Wait(1f); yield return Shot("73-role-" + place + "-" + kind); row.GetComponent<Button>().onClick.Invoke(); yield return Wait(1f);
        var all = Mates.Cast<object>().Select(Kind).ToList(); int empty = all.IndexOf("nobody"); Check(!Picking(sq) && Up(sq) && (kind == "nobody" || all.Contains(kind)) && (empty < 0 || all.Skip(empty).All(k => k == "nobody")), "gave " + kind + ", no holes: " + Line); Check(Focus != null && Focus.name.StartsWith("RF Place"), "the highlight is back in the column");
    }
    // Takes a saved squad through the list behind Y.
    IEnumerator Saved(string name, string shot)
    {
        Call("SquadScreen", "Saved"); yield return Wait(.9f); Check(Up("SavedSquads"), "Y opens the saved squads"); if (!Up("SavedSquads")) yield break; yield return Shot(shot); GameObject row = null; foreach (DictionaryEntry kv in (IDictionary)AccessTools.Field(Of("SavedSquads"), "rows").GetValue(The("SavedSquads"))) if (Get(kv.Value, "Name") == name) row = (GameObject)kv.Key;
        Check(row != null, "it lists " + name); if (row != null) row.GetComponent<Button>().onClick.Invoke(); yield return Wait(.8f); if (Up("ActionMenu")) yield return Menu("Go on without"); Check(!Up("SavedSquads") && Line.StartsWith(name), "took it: " + Line);
    }
    // The role menu in the mission: open it, look at it, give a free role away, close it, and see that the mission goes on.
    IEnumerator Roles(string tag, bool give)
    {
        string rs = "RolesScreen"; AccessTools.Method(Of(rs), "Request").Invoke(null, null); yield return Wait(1f); Check(Up(rs), "the role menu opens"); if (!Up(rs)) yield break; Check(Time.timeScale == 0f, "the mission stands still"); yield return Shot(tag + "-squad"); var team = ((IList)AccessTools.Field(Of(rs), "team").GetValue(The(rs))).Cast<Actor>().ToList(); W("  " + team.Count + " in the menu: " + string.Join(", ", team.Select(a => a.name).ToArray()));
        int cur = (int)AccessTools.Field(Of(rs), "cur").GetValue(The(rs)); var who = team[cur]; Call(rs, "Pick"); yield return Wait(.9f); Check(Picking(rs), "the roles for " + who.name); Tell(rs); yield return Shot(tag + "-roles"); string to = null;
        foreach (var c in Choices(rs)) if (Get(c, "Group") == "FREE" && Get(c, "Off").Length == 0 && Get(c, "Word") != "No role") { to = Get(c, "Name"); break; }
        if (give) { Check(to != null, "a role is free: " + to); if (to != null) { CardOf(rs, to).GetComponent<Button>().onClick.Invoke(); yield return Wait(1f); yield return Shot(tag + "-given"); } }
        for (int i = 0; i < 3 && Up(rs); i++) { Call(rs, "OnBack"); yield return Wait(.5f); } Check(!Up(rs) && Time.timeScale > 0f, "closed, and the mission goes on at " + Time.timeScale); if (!give || to == null) yield break;
        yield return Wait(7f); var roles = ((IEnumerable)AccessTools.Method(Of("SquadRoles"), "RolesOf").Invoke(null, new object[] { who })).Cast<object>().Select(x => x.ToString()).ToArray(); Check(roles.Length > 0, who.name + " (" + to + ") now has: " + string.Join(", ", roles)); yield return Shot(tag + "-after");
    }
    // The gun wheel with the highlight on Silencers, to see that its line fits.
    IEnumerator Wheel(string shot)
    {
        var plugin = AccessTools.Field(Of("Plugin"), "Instance").GetValue(null); var wheel = AccessTools.Property(Of("Plugin"), "GameWheel").GetValue(plugin, null); AccessTools.Method(Of("Wheels"), "BuildGunWheel").Invoke(null, new object[] { wheel, "" });
        for (int i = 0; i < 12; i++) { AccessTools.Field(wheel.GetType(), "Selected").SetValue(wheel, 3); AccessTools.Field(wheel.GetType(), "hovered").SetValue(wheel, 3); yield return null; }
        yield return Shot(shot); AccessTools.Method(wheel.GetType(), "Close").Invoke(wheel, new object[AccessTools.Method(wheel.GetType(), "Close").GetParameters().Length]); yield return Wait(.3f);
    }
    IEnumerator Squad(string map)
    {
        string words = File.ReadAllText(Path.Combine(dir, "specops.txt")); bool few = words.Contains("few"), alone = words.Contains("alone"); string sq = "SquadScreen";
        Check(Up(sq) && !Open, "the squad came first by itself"); if (!Up(sq)) { yield return Shot("70-not-offered"); yield break; } yield return Shot("70-squad"); W("  " + Line);
        Check(Focus != null && Focus.name.StartsWith("RF Place"), "the highlight is on a soldier"); for (int i = 1; i < 8; i++) W("  place " + i + ": " + Kind(Mates.GetValue(i - 1)) + (Mates.GetValue(i - 1) != null ? " with " + MainOf(Mates.GetValue(i - 1)) : ""));
        foreach (int i in new[] { 0, 3, 7 }) { Stand2(i); yield return Wait(.6f); yield return Shot("71-place-" + i); }
        yield return Saved("Quiet recon", "74-saved"); yield return Wait(.6f); yield return Shot("74-quiet-recon"); yield return Saved("Tank hunters", "74-saved-2"); yield return Shot("74-tank-hunters"); yield return Saved("Full squad", "74-saved-3"); Check(!(bool)Store("Changed"), "a squad just taken counts as unchanged: " + Line);
        yield return Pick(2, "Rifleman"); yield return Pick(3, "nobody"); yield return Pick(7, "Demolition"); yield return Pick(3, "Marksman"); yield return Pick(1, "Radio"); Check((bool)Store("Changed"), "changing a soldier counts as a change"); yield return Wait(.5f); yield return Shot("75-changed");
        // A soldier's own weapon and parts.
        Stand2(2); yield return Wait(.3f); Call(sq, "Edit"); yield return Wait(1.2f); Check(Open, "X opens his weapon list"); yield return Shot("76-his-weapons"); string mine = InSlot(0), gun = Items().Where(i => (bool)AccessTools.Method(Picker, "CanCustomize").Invoke(null, new[] { i })).Select(Name).FirstOrDefault(n => n.Contains("PATRIOT")); Check(gun != null, "he can have the M4");
        if (gun != null)
        {
            string kept = Kept(gun); Do("TourWeapon", gun); yield return Wait(.8f); A(); yield return Wait(.7f); Check(MainOf(Mates.GetValue(1)) == gun, "he takes " + MainOf(Mates.GetValue(1))); Check(InSlot(0) == mine, "you keep " + InSlot(0));
            Do("Edit"); yield return Wait(1.2f); Check(BOpen, "the workbench opens for him"); if (BOpen) { A(); yield return Wait(.9f); var other = BRow(r => Of(r, "Part") != null && !BGet("build").ToString().Contains((string)Of(Of(r, "Part"), "Id"))); if (other != null) other.GetComponent<Button>().onClick.Invoke(); yield return Wait(.8f); yield return Shot("77-his-parts"); string now = BGet("build").ToString(); BDo("OnPrimary"); yield return Wait(1.1f); var m = Mates.GetValue(1); Check((string)AccessTools.Field(m.GetType(), "Build").GetValue(m) == now, "his gun has the parts: " + now); Check(Kept(gun) == kept, "your own gun is as it was"); }
        }
        Do("OnTab", 1); yield return Wait(.9f); yield return Shot("78-his-sidearm"); Do("OnTab", 1); yield return Wait(.9f); yield return Shot("78-his-gear"); Do("OnPrimary"); yield return Wait(1.1f); Check(Up(sq) && !Open && !SOpen, "back on the squad"); yield return Shot("79-squad-after");
        // You: weapons, look.
        Stand2(0); yield return Wait(.3f); Call(sq, "Edit"); yield return Wait(1f); Check(Open, "X opens your weapon list"); yield return Shot("80-your-weapons"); Do("OnPrimary"); yield return Wait(1f); Check(Up(sq) && !SOpen, "and back to the squad, not to the soldier page"); A(); yield return Wait(1.1f); Check(SOpen, "A opens your look"); yield return Shot("81-your-look"); if (SOpen) SDo("OnPrimary"); yield return Wait(1f); Check(Up(sq) && !SOpen, "back on the squad after your look");
        // Saving, switching and coming back.
        string made = null; var saved = AccessTools.Method(Of("SquadStore"), "SaveNew").Invoke(null, new object[] { "Lab squad" }); Check(saved != null && !(bool)Store("Changed"), "saved: " + Line); made = Line; Call(sq, "Refresh"); yield return Wait(.6f); yield return Shot("82-saved-new"); yield return Saved("Quiet recon", "82-list"); yield return Saved("Lab squad", "82-list-2"); Check(Line == made, "and back: " + Line);
        Call(sq, "Saved"); yield return Wait(.8f); var kept2 = ((IList)Store("All")).Cast<object>().First(x => Get(x, "Name") == "Lab squad"); Call("SavedSquads", "More", kept2); yield return Wait(.7f); yield return Shot("83-rename-delete"); yield return Menu("Delete"); yield return Shot("84-delete"); yield return Menu("Delete it"); saved = kept2; Call("SavedSquads", "Close"); yield return Wait(.6f); Check(!((IList)Store("All")).Contains(saved), "the lab's squad is gone again");
        var glyphs = AccessTools.Field(Of("Glyphs"), "ForceDevice"); glyphs.SetValue(null, Enum.ToObject(Of("PromptDevice"), 2)); yield return Wait(.8f); yield return Shot("85-keyboard"); glyphs.SetValue(null, Enum.ToObject(Of("PromptDevice"), 0));
        foreach (var size in new[] { new[] { 1280, 800 }, new[] { 1920, 1080 }, new[] { 1720, 720 } }) { Screen.SetResolution(size[0], size[1], false); yield return Wait(2f); yield return Shot("86-squad-" + size[0] + "x" + size[1]); } Screen.SetResolution(1280, 720, false); yield return Wait(1.5f);
        if (few || alone) { var a = Mates; for (int i = 0; i < a.Length; i++) if (alone || i != 0 && i != 1 && i != 2) a.SetValue(null, i); Call(sq, "Refresh"); yield return Wait(.8f); yield return Shot("87-small-squad"); }
        var chosen = Mates.Cast<object>().Where(m => m != null).ToList(); W("  going in: " + Line);
        Call(sq, "OnPrimary"); yield return Wait(1f); Check(!Up(sq) && !Open && LoadoutUi.IsOpen(), "the Menu button goes on to the deploy menu"); yield return Shot("88-deploy"); yield return Infil();
        AccessTools.Method(Of("Screens"), "DeployStart").Invoke(null, new object[] { true }); W("deployed"); var mode = (SpecOpsMode)GameModeBase.activeGameMode; var runs = AccessTools.Field(typeof(SpecOpsMode), "gameIsRunning"); float t0 = Time.realtimeSinceStartup; bool shot = false;
        while ((LocalPlayer.actor.dead || LocalPlayer.actor.activeWeapon == null || !(bool)runs.GetValue(mode)) && Time.realtimeSinceStartup - t0 < 200f) { if (!shot && Time.realtimeSinceStartup - t0 > 12f) { shot = true; yield return Shot("89-on-the-way"); } yield return null; }
        yield return Wait(4f); W("in after " + (Time.realtimeSinceStartup - t0).ToString("0") + " s"); Check(!LocalPlayer.actor.dead, "you are in"); var men = mode.attackerActors.Where(a => a != null && a.aiControlled).ToList(); Check(men.Count == chosen.Count, chosen.Count + " chosen, " + men.Count + " came");
        for (int i = 0; i < men.Count; i++)
        {
            var guns = men[i].weapons.Where(w => w != null && w.weaponEntry != null).Select(w => w.weaponEntry).ToList(); string want = i < chosen.Count ? MainOf(chosen[i]) : "?"; Check(!men[i].dead && guns.Any(g => g.name == want), "soldier " + (i + 1) + " (" + (i < chosen.Count ? Kind(chosen[i]) : "?") + ") alive with " + want + ": " + string.Join(", ", guns.Select(g => g.name).ToArray()) + ", " + Vector3.Distance(men[i].Position(), LocalPlayer.actor.Position()).ToString("0") + " m away");
            Check((i < chosen.Count && Kind(chosen[i]) == "AntiTank") == guns.Any(g => g.type == WeaponManager.WeaponEntry.LoadoutType.AntiArmor), "a launcher only with the anti-tank soldier");
        }
        W("  alive on your side: " + ActorManager.AliveActorsOnTeam(GameManager.PlayerTeam()).Count); yield return Shot("90-in");
        var cam = Camera.main; for (int i = 0; cam != null && i < Mathf.Min(men.Count, 4); i++) { var o = new GameObject("Lab camera").AddComponent<Camera>(); o.CopyFrom(cam); o.depth = 90; o.fieldOfView = 40f; var at = men[i].Position() + Vector3.up; o.transform.position = at + men[i].transform.forward * 3f + men[i].transform.right * 1.5f + Vector3.up * .4f; o.transform.LookAt(at); yield return Wait(.2f); yield return Shot("91-soldier-" + (i + 1)); Destroy(o.gameObject); }
        // The silencer switch: off for all of you, and saving a build without a silencer must not turn it on again.
        var quiet = Of("Silencers"); Func<bool> any = () => (bool)AccessTools.Property(quiet, "AnyOn").GetValue(null, null);
        W("  silencers " + (any() ? "on" : "off")); if (!any()) { AccessTools.Method(quiet, "Toggle").Invoke(null, null); yield return Wait(4f); } Check(any(), "silencers on for all of you"); yield return Wheel("94-wheel-on"); AccessTools.Method(quiet, "Toggle").Invoke(null, null); yield return Wait(4f);
        Check(!any(), "silencers off for all of you"); Check(LocalPlayer.actor.dead || !LocalPlayer.actor.weapons.Concat(men.Where(x => !x.dead).SelectMany(x => x.weapons)).Any(x => x != null && (bool)AccessTools.Method(quiet, "IsSilenced").Invoke(null, new object[] { x })), "nobody's gun is silent now"); yield return Wheel("95-wheel-off");
        var spec21 = AccessTools.Field(Of("GunSpec"), "M21").GetValue(null); string old21 = AccessTools.Method(Of("GunKit"), "BuildOf", new[] { Of("GunSpec") }).Invoke(null, new[] { spec21 }).ToString(); Action<string> keep = t => AccessTools.Method(Of("GunKit"), "Keep").Invoke(null, new[] { AccessTools.Method(Of("GunBuild"), "Parse").Invoke(null, new object[] { t, spec21 }) });
        keep("m21:art,m14hider,m21,none,none,m14,walnut,own,own"); yield return Wait(1f); Check(!any(), "saving an M21 without a silencer leaves the switch off"); keep(old21);
        yield return Wait(30f); Check((bool)runs.GetValue(mode), "the mission still runs half a minute later"); yield return Shot("92-later");
        // The role menu: everybody there, then with one soldier lost.
        yield return Roles("96-all", false); if (men.Count(x => !x.dead) > 1) { var lost = men.First(x => !x.dead); W("  " + lost.name + " falls"); lost.KillSilently(); yield return Wait(2f); yield return Roles("97-one-down", true); } Check((bool)runs.GetValue(mode), "the mission still runs");
        // A death of yours must not bring the squad screen back.
        LocalPlayer.actor.KillSilently(); yield return Wait(8f); Check(!Up(sq) && !Open, "no squad screen after a death"); yield return Shot("93-after-death");
    }

    // Spec Ops: every way in, what the map says about it, then the one named in specops.txt.
    IEnumerator Infil()
    {
        var I = AccessTools.TypeByName("RavenfieldController.ImInsertion"); var so = (SpecOpsMode)GameModeBase.activeGameMode; var at = AccessTools.Field(typeof(SpecOpsMode), "attackerSpawnPosition");
        Check((bool)AccessTools.Property(I, "Choosable").GetValue(null, null), "the way in can be chosen"); int want = 1; int.TryParse(File.ReadAllText(Path.Combine(dir, "specops.txt")).Trim().Split(' ')[0], out want);
        var spots = new HashSet<string>(); Func<int> blips = () => MinimapUi.instance.minimap.transform.Cast<Transform>().Count(t => t.name == "Scripted Blip" && t.gameObject.activeSelf); int marks = blips();
        foreach (int m in new[] { 0, 4, 1, 2, want })
        {
            string why = (string)AccessTools.Method(I, "Problem").Invoke(null, new object[] { m }); bool ok = (bool)AccessTools.Method(I, "Choose", new[] { typeof(int), typeof(bool) }).Invoke(null, new object[] { m, true }); yield return Wait(.9f); int now = (int)AccessTools.Property(I, "Method").GetValue(null, null);
            W("  way " + m + ": " + (why ?? "open") + ", start " + ((Vector3)at.GetValue(so)).ToString("0")); Check(ok == (why == null) && (!ok || now == m), "way " + m + (ok ? " chosen" : " refused")); Check(blips() == marks, "still " + marks + " marks on the map: " + blips()); spots.Add(((Vector3)at.GetValue(so)).ToString("0")); yield return Shot("60-infil-" + m);
        }
        W("  " + spots.Count + " different start points");      // one when every other way is closed
    }
}
