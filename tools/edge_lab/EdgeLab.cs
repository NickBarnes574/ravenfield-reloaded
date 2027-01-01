// Developer plugin, never shipped: compares edge smoothing levels. Starts Mountain Base's walk-around (or Dustbowl without that plugin), stands at the bridge with
// the view held still, and for each level writes a picture and the frame time, twice over, then closes the game. Writes results.txt and pictures next to this DLL.
// For a separate copy of the game, not for a player's own install. build.sh <game dir> [out dir]
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.edgelab", "Edge lab", "1.0")]
public class EdgeLab : BaseUnityPlugin
{
    string dir; bool started; int errors, wrong; float since; static bool hold; static Vector3 at; static Quaternion look;
    void Awake()
    {
        dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now);
        Camera.onPreCull += c => { var l = LocalPlayer.controller; if (hold && l != null && c == l.fpCamera) c.transform.SetPositionAndRotation(at, look); };     // the same picture every time
    }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || k == LogType.Error || t.Contains("[Edges]")) && errors++ < 60) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + "\n"); }
    void Update()
    {
        if (started || Time.frameCount % 30 != 0) return;
        if (!GameManager.IsInMainMenu() || !ModManager.instance.contentHasFinishedLoading) { since = 0f; return; }
        since += Time.unscaledDeltaTime * 30f; if (since < 6f) return; started = true; StartCoroutine(Safe());
    }
    IEnumerator Safe()
    {
        var r = Run(); while (true) { object c; try { if (!r.MoveNext()) break; c = r.Current; } catch (Exception e) { wrong++; W("FAILED " + e); break; } yield return c; }
        hold = false; W("== done, " + wrong + " wrong"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".png"), t.EncodeToPNG()); Destroy(t); }
    static Type Mod(string n) { return AccessTools.TypeByName("RavenfieldController." + n); }
    IEnumerator Time_(string name)
    {
        yield return new WaitForSecondsRealtime(1.5f); var f = new List<float>(); float end = Time.realtimeSinceStartup + 5f;
        while (Time.realtimeSinceStartup < end) { yield return null; f.Add(Time.unscaledDeltaTime * 1000f); }
        f.Sort(); W("  " + name + ": middle " + f[f.Count / 2].ToString("0.00") + " ms, average " + f.Average().ToString("0.00") + ", 95% " + f[f.Count * 95 / 100].ToString("0.00") + " (" + f.Count + " frames, Unity says " + QualitySettings.antiAliasing + "x)");
    }

    IEnumerator Run()
    {
        var level = (ConfigEntryBase)AccessTools.Field(Mod("EdgeSmoothing"), "level").GetValue(null); Type et = level.SettingType; object before = level.BoxedValue;
        var map = AccessTools.TypeByName("MountainBaseTest.Plugin");
        if (map != null) AccessTools.Method(map, "Begin").Invoke(AccessTools.Field(map, "I").GetValue(null), new object[] { false, true, false });
        else { var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 4); p.configuration.SetInt("countTeam1", 4); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p); }
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 180f) yield return null;
        yield return new WaitForSecondsRealtime(10f);
        var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
        var from = map != null ? new Vector3(-471f, 0f, -128f) : ActorManager.instance.spawnPoints[0].transform.position; var to = map != null ? new Vector3(-430f, 0f, -92f) : from + new Vector3(30f, 0f, 30f);
        RaycastHit h; if (Physics.Raycast(new Vector3(from.x, 600f, from.z), Vector3.down, out h, 900f, 1)) from = h.point;
        var turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(to - from, Vector3.up));
        if (me.dead) me.SpawnAt(from + Vector3.up * .3f, turn); else me.SetPositionAndRotation(from + Vector3.up * .3f, turn);
        try { LoadoutUi.Hide(); } catch { }
        yield return new WaitForSecondsRealtime(3f); at = from + Vector3.up * 1.7f; look = turn; hold = true;
        foreach (var c in Camera.allCameras.OrderBy(c => c.depth)) W("  camera " + c.depth + " " + c.name + ", msaa " + c.allowMSAA + ", hdr " + c.allowHDR + ", path " + c.actualRenderingPath + ", clear " + c.clearFlags + ", to " + (c.targetTexture != null ? c.targetTexture.name : "screen"));
        W("screen " + Screen.width + "x" + Screen.height + ", " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceType + ", vsync " + QualitySettings.vSyncCount + ", quality " + QualitySettings.GetQualityLevel());
        int vs = QualitySettings.vSyncCount, cap = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        var aa = (OptionDropdown)((System.Collections.IDictionary)AccessTools.Field(typeof(Options), "dropdownOptions").GetValue(Options.instance))[OptionDropdown.Id.AntiAliasing]; int aa0 = aa.value;
        for (int round = 1; round <= 2; round++)
            foreach (var n in new[] { "Off", "X2", "X4", "X8", "Off+filter", "X4+filter" })
            {
                level.BoxedValue = Enum.Parse(et, n.Split('+')[0]); aa.value = n.EndsWith("filter") ? 4 : 0; PostProcessingManager.OnOptionsApplied();
                yield return Time_(n); if (round == 1) yield return Shot(n.Replace("+", "-"));
            }
        // Windows blur what lies behind them, and looking through a sight changes the picture: both with smoothing on.
        level.BoxedValue = Enum.Parse(et, "X4"); aa.value = 0; PostProcessingManager.OnOptionsApplied(); yield return new WaitForSecondsRealtime(1f);
        try { IngameMenuUi.Show(); } catch (Exception e) { W("pause: " + e.Message); } yield return new WaitForSecondsRealtime(1.5f); yield return Shot("X4-pause"); try { IngameMenuUi.Hide(); } catch (Exception e) { W("pause: " + e.Message); }
        aa.value = aa0; PostProcessingManager.OnOptionsApplied(); level.BoxedValue = before; QualitySettings.vSyncCount = vs; Application.targetFrameRate = cap;
    }
}
