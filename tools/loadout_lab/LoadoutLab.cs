// Developer plugin, never shipped: plays the loadout screen by itself (weapons, parts, slots, filter, deploy), takes real
// screenshots and writes results.txt next to this DLL, then closes the game. For a separate copy of the game, not for a
// player's own install. build.sh <game dir> [out dir]. Runs under the same lab.sh as tools/gun_lab.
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
        var gun = ((IList)Get("lines")).Cast<object>().Select(l => AccessTools.Field(l.GetType(), "Item").GetValue(l)).First(i => (bool)AccessTools.Method(Picker, "CanCustomize").Invoke(null, new[] { i })); string gunName = (string)AccessTools.Field(gun.GetType(), "Name").GetValue(gun);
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
