// Developer plugin, never shipped: takes out our own binoculars, walks, runs, looks through them, turns the zoom, tags, and photographs all of it, then closes the
// game. Writes results.txt and pictures next to this DLL. For a separate copy of the game, not for a player's own install.
// build.sh <game dir> [out dir]
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.binocularlab", "Binocular lab", "1.0")]
public class BinocularLab : BaseUnityPlugin
{
    static bool on, aim, run; string dir; bool started; int errors, wrong; float since;
    void Awake()
    {
        dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now);
        var h = new Harmony("nick.binocularlab"); foreach (var n in new[] { "Aiming", "WantsToFire", "IsSprinting" }) h.Patch(AccessTools.Method(typeof(FpsActorController), n), postfix: new HarmonyMethod(typeof(BinocularLab), n + "Is"));
    }
    static void AimingIs(ref bool __result) { if (on) __result = aim; }
    static void WantsToFireIs(ref bool __result) { if (on) __result = false; }
    static void IsSprintingIs(ref bool __result) { if (on) __result = run; }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    void Check(bool ok, string s) { if (!ok) wrong++; W((ok ? "ok    " : "WRONG ") + s); }
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || t.Contains("[Binoculars]") || t.Contains("Binoculars:") || t.Contains("Scopes:") || t.Contains("[Loadout] m")) && errors++ < 60) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + (k == LogType.Exception ? " | " + st.Replace("\n", " < ") : "") + "\n"); }
    void Update()
    {
        if (started || Time.frameCount % 30 != 0) return;
        if (!GameManager.IsInMainMenu() || !ModManager.instance.contentHasFinishedLoading) { since = 0f; return; }
        since += Time.unscaledDeltaTime * 30f; if (since < 6f) return; started = true; StartCoroutine(Safe());
    }
    IEnumerator Safe()
    {
        var r = Run(); while (true) { object c; try { if (!r.MoveNext()) break; c = r.Current; } catch (Exception e) { wrong++; W("FAILED " + e); break; } yield return c; }
        W("== done, " + wrong + " wrong"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".jpg"), t.EncodeToJPG(92)); Destroy(t); }
    static Type Mod(string n) { return AccessTools.TypeByName("RavenfieldController." + n); }

    IEnumerator Run()
    {
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 4); p.configuration.SetInt("countTeam1", 4);
        GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        yield return new WaitForSecondsRealtime(8f);
        var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var glasses = Mod("Binoculars"); var scopes = Mod("Scopes"); var slots = Mod("ExtraSlots");
        // The weapon list, at the binoculars.
        try { AccessTools.Method(Mod("LoadoutScreen"), "Show", new[] { typeof(int) }).Invoke(null, new object[] { 6 }); } catch (Exception e) { W("weapon list: " + e); }
        yield return new WaitForSecondsRealtime(2.5f); yield return Shot("1-weapon-list");
        try { var s = UnityEngine.Object.FindObjectOfType(Mod("LoadoutScreen")) as Component; if (s != null) s.gameObject.SetActive(false); LoadoutUi.Hide(); } catch (Exception e) { W("hide: " + e.Message); }

        var gun = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15");
        var from = ActorManager.instance.spawnPoints[0].transform.position; RaycastHit h; if (Physics.Raycast(from + Vector3.up * 60f, Vector3.down, out h, 200f, 1)) from = h.point;
        on = true; if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
        var look = Quaternion.Euler(0f, 40f, 0f); me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { primary = gun }); try { LoadoutUi.Hide(); } catch { }
        yield return new WaitForSeconds(3f); yield return Shot("2-rifle");
        var w = me.weapons.Length > 6 ? me.weapons[6] : null; Check(w is SquadLeaderKit, "binoculars in their slot: " + (w != null ? w.name + ", called " + w.displayName : "none")); if (w == null) yield break;
        AccessTools.Method(slots, "ToggleBinoculars").Invoke(null, null);
        yield return new WaitForSeconds(.22f); yield return Shot("3-raising"); yield return new WaitForSeconds(1.2f); yield return Shot("4-in-hands");
        Check(me.activeWeapon == w, "taken out"); var body = w.GetComponentsInChildren<Transform>(true).First(x => x.name == "Binocs"); var mf = body.GetComponent<MeshFilter>(); Check(mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Reloaded"), "our model: " + (mf.sharedMesh != null ? mf.sharedMesh.name : "none"));
        Check(w.GetComponentsInChildren<Transform>(true).Count(x => x.name.StartsWith("Reloaded glove")) == 2, "our gloves"); foreach (var s in new[] { "Hand.R", "Hand.L" }) { var b = w.GetComponentsInChildren<Transform>(true).First(x => x.name == s); Check(b.lossyScale.magnitude < .01f, "the game's " + s + " is hidden, size " + b.lossyScale.magnitude.ToString("0.000")); } foreach (var s in new[] { "Hand.R", "Hand.L", "Arm.R", "Arm.L" }) { var b = w.GetComponentsInChildren<Transform>(true).First(x => x.name == s); W("  " + s + " at " + w.transform.InverseTransformPoint(b.position).ToString("F3")); }
        W("  binoculars at " + w.transform.InverseTransformPoint(body.position).ToString("F3") + ", hands camera " + ctrl.fpViewModelCamera.fieldOfView);
        run = true; yield return new WaitForSeconds(.8f); yield return Shot("5-running"); run = false; yield return new WaitForSeconds(.6f);
        var camera = ctrl.fpCamera; float before = camera.fieldOfView; aim = true; yield return new WaitForSeconds(.07f); yield return Shot("6-to-the-eyes"); W("  view on the way " + camera.fieldOfView);
        float darkest = 1f; for (int i = 0; i < 12; i++) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); float sum = 0f; for (int q = 0; q < 100; q++) sum += t.GetPixel(t.width * (40 + q % 10 * 2) / 100, t.height * (40 + q / 10 * 2) / 100).grayscale; darkest = Mathf.Min(darkest, sum / 100f); Destroy(t); }
        Check(darkest > .05f, "no black moment, darkest middle " + darkest.ToString("0.00")); yield return new WaitForSeconds(.5f); yield return Shot("7-through-4x");
        Check((bool)AccessTools.Property(scopes, "Up").GetValue(null, null), "the view is up, camera " + before + " to " + camera.fieldOfView); Check((bool)AccessTools.Property(slots, "BinocularsUp").GetValue(null, null), "tagging and call-ins see them raised");
        var step = AccessTools.Method(scopes, "Step"); foreach (var n in new[] { "6x", "8x", "12x" }) { step.Invoke(null, new object[] { 1 }); yield return new WaitForSeconds(.8f); W("  " + n + ": camera " + camera.fieldOfView); yield return Shot("8-through-" + n); }
        Check(Mathf.Abs(camera.fieldOfView - 5f) < .1f, "12 times is a camera angle of 5 degrees");
        // Turn to a soldier or vehicle in sight and tag it.
        Vector3? at = null; foreach (var a in ActorManager.instance.actors.Where(a => a != null && a != me && !a.dead).OrderBy(a => Vector3.Distance(a.Position(), me.Position()))) { var to = a.CenterPosition() - camera.transform.position; if (to.magnitude > 25f && !Physics.Raycast(camera.transform.position, to.normalized, to.magnitude - 1.5f, 1)) { at = a.CenterPosition(); W("  somebody at " + to.magnitude.ToString("0") + " m, team " + a.team); break; } }
        if (at != null) { try { var e = Quaternion.LookRotation(at.Value - camera.transform.position).eulerAngles; var m = ctrl.controller.m_MouseLook; AccessTools.Field(m.GetType(), "m_CharacterTargetRot").SetValue(m, Quaternion.Euler(0f, e.y, 0f)); AccessTools.Field(m.GetType(), "m_CameraTargetRot").SetValue(m, Quaternion.Euler(Mathf.DeltaAngle(0f, e.x), 0f, 0f)); } catch (Exception x) { W("look: " + x.Message); } yield return new WaitForSeconds(.3f); yield return Shot("9-on-somebody"); }
        try { AccessTools.Method(Mod("Plugin"), "MarkerTap").Invoke(AccessTools.Field(Mod("Plugin"), "Instance").GetValue(null), null); } catch (Exception e) { W("tag: " + e.Message); } yield return new WaitForSeconds(.4f); yield return Shot("10-tagged");
        aim = false; yield return new WaitForSeconds(1f); Check(!(bool)AccessTools.Property(scopes, "Up").GetValue(null, null) && Mathf.Abs(camera.fieldOfView - before) < 1f, "down again, camera " + camera.fieldOfView); yield return Shot("11-down-again");
        // What others see.
        var cam = new GameObject("outside").AddComponent<Camera>(); cam.CopyFrom(camera); cam.cullingMask = ~(1 << 5 | 1 << 18); cam.fieldOfView = 40f; cam.depth = 50f; cam.nearClipPlane = .05f;
        foreach (var r in me.weaponImposterRenderers.ContainsKey(w) ? me.weaponImposterRenderers[w] : new Renderer[0]) if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        var body2 = me.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => !r.transform.IsChildOf(w.transform)).ToDictionary(r => r, r => new System.Collections.Generic.KeyValuePair<bool, UnityEngine.Rendering.ShadowCastingMode>(r.enabled, r.shadowCastingMode));
        foreach (var r in body2.Keys) { r.enabled = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }     // your own body is only a shadow to you
        var c0 = me.CenterPosition(); var f = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized; cam.transform.position = c0 + f * 1.5f + Vector3.Cross(Vector3.up, f) * -1f + Vector3.up * .5f; cam.transform.LookAt(c0 + Vector3.up * .2f); yield return null; yield return Shot("12-outside");
        var an = me.animator; var glassesOut = me.weaponImposterRenderers.ContainsKey(w) ? me.weaponImposterRenderers[w].FirstOrDefault(x => x != null && x.name == "Binocs") : null; Func<Vector3, string> near = x => me.transform.InverseTransformPoint(x).ToString("F3");
        foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal }) { var x = an.GetBoneTransform(b); W("  outside " + b + (x != null ? " at " + near(x.position) + " turned " + (Quaternion.Inverse(me.transform.rotation) * x.rotation).eulerAngles.ToString("F0") : " none")); }
        if (glassesOut != null) W("  outside binoculars at " + near(glassesOut.transform.position) + " size " + glassesOut.transform.lossyScale.ToString("F2") + " under " + glassesOut.transform.parent.name); Check(glassesOut != null, "the outside copy");
        cam.transform.position = c0 + f * 1.6f + Vector3.up * .55f; cam.transform.LookAt(c0 + Vector3.up * .3f); yield return null; yield return Shot("12-outside-front");
        cam.transform.position = c0 + Vector3.Cross(Vector3.up, f) * 1.6f + f * .3f + Vector3.up * .4f; cam.transform.LookAt(c0 + f * .2f + Vector3.up * .3f); yield return null; yield return Shot("12-outside-side"); Destroy(cam.gameObject);
        foreach (var r in body2) if (r.Key != null) { r.Key.enabled = r.Value.Key; r.Key.shadowCastingMode = r.Value.Value; }
        float sum2 = 0f; for (int q = 0; q < 90; q++) { yield return null; sum2 += Time.unscaledDeltaTime; } W("frame " + (sum2 / 90f * 1000f).ToString("0.0") + " ms");
        AccessTools.Method(slots, "ToggleBinoculars").Invoke(null, null); yield return new WaitForSeconds(1.5f); Check(me.activeWeapon != w, "put away, holding " + me.activeWeapon.name); yield return Shot("13-rifle-again");
    }
}
