// Developer plugin, never shipped: plays every low-poly effect in a real match by itself, takes pictures and writes
// results.txt next to this DLL, then closes the game. For a separate copy of the game, not for a player's own install.
// Everything is set off through the game's own code (ActorManager.Explode, a thrown smoke grenade, a wrecked vehicle),
// once with the game's own effects and once with ours. build.sh <game dir>
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.fxlab", "FX lab", "1.0")]
public class FxLab : BaseUnityPlugin
{
    string dir; bool started;
    void Awake() { dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now); }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    int errors;
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || t.Contains("[FX]")) && errors++ < 40) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + (k == LogType.Exception ? " | " + st.Replace("\n", " < ") : "") + "\n"); }

    float since;
    void Update()
    {
        if (started || Time.frameCount % 30 != 0) return;
        if (!GameManager.IsInMainMenu() || !ModManager.instance.contentHasFinishedLoading) { since = 0f; return; }
        since += Time.unscaledDeltaTime * 30f; if (since < 6f) return;
        started = true; StartCoroutine(Safe());
    }
    IEnumerator Safe()
    {
        var r = Run();
        while (true)
        {
            object c; try { if (!r.MoveNext()) break; c = r.Current; } catch (Exception e) { W("FAILED " + e); break; }
            yield return c;
        }
        W("== done"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }

    Camera cam; RenderTexture rt; Texture2D tex; Vector3 spot;
    void Look(float back, float up, float aim) { cam.transform.position = spot + new Vector3(0f, up, -back); cam.transform.LookAt(spot + Vector3.up * aim); }
    void Shot(string name)
    {
        cam.targetTexture = rt; cam.Render(); var o = RenderTexture.active; RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = o; cam.targetTexture = null;
        File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
    }
    static ExplodingProjectile.ExplosionConfiguration Blast(float range) { return new ExplodingProjectile.ExplosionConfiguration().CreateLinearFalloff(100f, range, 100f, range, 100f); }

    IEnumerator Run()
    {
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 2); p.configuration.SetInt("countTeam1", 2);
        var e = MapEntryData.CreateBasicBuiltIn("Dustbowl");
        W("starting Dustbowl"); GameManager.StartLevel(e, p);
        float t0 = Time.realtimeSinceStartup;
        while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        yield return new WaitForSecondsRealtime(8f);
        W("in the match: " + GameManager.instance.ingame + ", " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsDeviceType + ", color space " + QualitySettings.activeColorSpace);
        // Open, flat ground near a flag.
        var f = ActorManager.instance.spawnPoints[0].transform.position; float best = 1e9f; spot = f;
        for (int i = 0; i < 1500; i++)
        {
            var c = f + Quaternion.Euler(0, i * 37f, 0) * Vector3.forward * (15f + i * .12f); RaycastHit h; if (!Physics.Raycast(c + Vector3.up * 80f, Vector3.down, out h, 200f, 1)) continue;
            float bad = 0f; for (int k = 0; k < 12; k++) { RaycastHit g; var q = h.point + Quaternion.Euler(0, k * 30f, 0) * Vector3.forward * (k % 2 == 0 ? 8f : 20f); if (!Physics.Raycast(q + Vector3.up * 40f, Vector3.down, out g, 120f, 1)) { bad += 50f; continue; } bad += Mathf.Abs(g.point.y - h.point.y); }
            // nothing between the camera and the spot, the vehicle's place included
            foreach (var side in new[] { 0f, 30f }) foreach (float back in new[] { 13f, 22f, 38f, 60f }) if (Physics.Linecast(h.point + new Vector3(side, 3f, -back), h.point + new Vector3(side, 2f, 0f), ~0, QueryTriggerInteraction.Ignore)) bad += back == 60f ? 10f : 25f;
            if (Physics.CheckSphere(h.point + new Vector3(30f, 4f, 0f), 3f, ~0, QueryTriggerInteraction.Ignore)) bad += 40f;
            if (bad < best) { best = bad; spot = h.point; }
        }
        W("spot " + spot + " unevenness " + best);
        var go = new GameObject("FX lab camera"); cam = go.AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 55f; cam.farClipPlane = 2000f; cam.nearClipPlane = .1f; cam.allowHDR = true; cam.cullingMask = ~(1 << 5);
        var fx = AccessTools.TypeByName("RavenfieldController.LowPolyFx"); var watcher = fx != null ? AccessTools.Field(fx, "Watcher") : null; if (watcher != null) watcher.SetValue(null, cam); else W("no Watcher: explosions may be drawn as distant ones");
        rt = new RenderTexture(1280, 720, 24); tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        ConfigEntryBase on = null; foreach (var i in BepInEx.Bootstrap.Chainloader.PluginInfos.Values) if (i.Instance != null) foreach (var k in i.Instance.Config.Keys) if (k.Key == "LowPolyEffects") on = i.Instance.Config[k];
        if (on == null) { W("no LowPolyEffects setting"); yield break; }
        foreach (bool ours in Environment.GetEnvironmentVariable("FXLAB_BOTH") != null ? new[] { false, true } : new[] { true })
        {
            on.BoxedValue = ours; string n = ours ? "ours " : "game "; yield return new WaitForSeconds(1f);
            // a frag grenade, a tank shell, a bomb: the real rounds where there are some
            Look(13f, 2.2f, 2.6f); Throw("frag", 3f); yield return Shots(n + "grenade", .05f, .15f, .25f, .6f, 1.5f, 3f); yield return new WaitForSeconds(3f);
            Look(85f, 3f, 24f); ActorManager.Explode(null, null, spot + Vector3.up * .3f, Blast(45f), Vehicle.ArmorRating.AntiTank, false); if (!ours) ActorManager.CreateExplosionEffect(spot, Vector3.up, 3f);
            yield return Shots(n + "bomb", .1f, .25f, .5f, 1.5f, 4f, 7f); yield return new WaitForSeconds(6f);
            if (ours) yield return Signals();
            Look(22f, 2.5f, 3f); Throw("smoke", .5f); yield return Shots(n + "smoke", 1f, 5f, 12f); if (thrown != null) Destroy(thrown.gameObject);      // or its cloud hides the rockets
            var v = VehicleSpawner.SpawnVehicleAt(spot + Vector3.right * 30f + Vector3.up, Quaternion.Euler(0, 40, 0), 1, VehicleSpawner.VehicleSpawnType.Jeep, RarityTier.Common, RarityTierFallback.LowerThenHigher, false);
            W(n + "vehicle " + (v != null ? v.name : "none"));
            if (v != null)
            {
                var was = spot; spot += Vector3.right * 30f; yield return new WaitForSeconds(2f); spot.y = v.transform.position.y; Look(17f, 2.4f, 4.5f);
                v.Damage(DamageInfo.DefaultDamage(v.maxHealth * .6f)); yield return Shots(n + "damaged", 3f);
                v.burnTime = 4f; v.Damage(DamageInfo.DefaultDamage(v.maxHealth * 2f)); yield return Shots(n + "burning", 3f);
                float w = 0f; while (v != null && !v.dead && w < 30f) { w += Time.deltaTime; yield return null; }
                W("burnt for " + (w + 3f).ToString("0.0") + " s, dead " + (v != null && v.dead)); yield return Shots(n + "wreck", .6f, .75f, 1.1f, 2f, 8f);
                spot = was;
            }
            // real rounds in flight, then where they hit: infantry rocket, wire-guided missile, tank shell, C4 (Reloaded's mines are made of it)
            foreach (var kind in new[] { "rocket", "missile", "c4", "shell" })
            {
                var pf = Round(kind); W(n + kind + " " + (pf != null ? pf.name + " (" + pf.GetType().Name + ", blast " + ((ExplodingProjectile)pf).explosionConfiguration.damageRange + " m)" : "none")); if (pf == null) continue;
                Look(kind == "c4" ? 18f : kind == "shell" ? 60f : 11f, 2.4f, kind == "shell" ? 14f : 2.2f); var from = kind == "c4" ? spot + Vector3.up * .1f : spot + new Vector3(-55f, 7f, 0f);
                var o = Instantiate(pf.gameObject, from, Quaternion.LookRotation(kind == "c4" ? Vector3.down : spot - from)).GetComponent<ExplodingProjectile>();
                var sticky = o as RemoteDetonatedProjectile;
                try { o.StartTravelling(); } catch (NullReferenceException) { }      // a wire-guided one looks for the launcher that fired it
                if (sticky != null) { sticky.enabled = false; sticky.transform.rotation = Quaternion.LookRotation(Vector3.up); yield return new WaitForSeconds(.5f); sticky.Detonate(); }
                else if (o is WireGuidedMissile) ((WireGuidedMissile)o).controlLossDistance = -1f;      // no launcher here: it flies straight on
                bool flew = false; float ft = 0f;
                while (sticky == null && o != null && ft < 6f)
                {
                    if (!o.enabled) break;
                    if (!flew && (o.transform.position - from).magnitude > 38f) { flew = true; Shot(n + kind + " flying"); }
                    yield return null; ft += Time.deltaTime;
                }
                W("  flew " + ft.ToString("0.0") + " s"); yield return Shots(n + kind, .06f, .14f, .22f, .4f, .9f); yield return new WaitForSeconds(kind == "shell" ? 14f : 5f);
            }
            // how expensive: the same storm of explosions, frame time with the camera on
            Look(60f, 6f, 6f); cam.enabled = true; float sum = 0f, worst = 0f; int frames = 0;
            for (float t = 0f; t < 8f; t += Time.deltaTime)
            {
                if (frames % 12 == 0) ActorManager.Explode(null, null, spot + new Vector3(UnityEngine.Random.Range(-30f, 30f), .3f, UnityEngine.Random.Range(-10f, 30f)), Blast(9f), Vehicle.ArmorRating.AntiTank, false);
                if (frames % 12 == 0 && !ours) ActorManager.CreateExplosionEffect(spot + new Vector3(UnityEngine.Random.Range(-30f, 30f), .3f, UnityEngine.Random.Range(-10f, 30f)), Vector3.up, 2f);
                yield return null; float d = Time.unscaledDeltaTime * 1000f; frames++; sum += d; worst = Mathf.Max(worst, d);
            }
            Shot(n + "storm"); cam.enabled = false;
            W(n + "storm: " + (sum / frames).ToString("0.0") + " ms a frame, worst " + worst.ToString("0.0") + " ms, " + frames + " frames");
            yield return new WaitForSeconds(8f);
        }
    }
    // Reloaded's signal smoke through its own code: from the ground and from a helicopter's height.
    IEnumerator Signals()
    {
        var t = AccessTools.TypeByName("RavenfieldController.SignalSmoke"); var m = t != null ? AccessTools.Method(t, "Spawn") : null; if (m == null) { W("no signal smoke"); yield break; }
        for (int i = 0; i < 3; i++) m.Invoke(null, new object[] { spot + new Vector3(i * 90f - 90f, 0f, i == 1 ? 0f : 40f), Enum.ToObject(m.GetParameters()[1].ParameterType, i), 25f });
        Look(110f, 3f, 48f); yield return Shots("ours signal ground", 4f, 14f);
        cam.transform.position = spot + new Vector3(30f, 120f, -320f); cam.transform.LookAt(spot + Vector3.up * 45f); yield return Shots("ours signal air", .1f);
        cam.transform.position = spot + new Vector3(60f, 200f, -800f); cam.transform.LookAt(spot + Vector3.up * 45f); yield return Shots("ours signal air far", .1f);
        yield return new WaitForSeconds(24f);
    }
    static Projectile Round(string kind)
    {
        if (kind == "c4") { var so = Resources.FindObjectsOfTypeAll<RemoteDetonatedProjectile>().FirstOrDefault(); return so; }
        foreach (var p in Resources.FindObjectsOfTypeAll<ExplodingProjectile>().Where(x => !x.gameObject.scene.IsValid() && x.explosionConfiguration != null && x.explosionConfiguration.damage > 20f).OrderBy(x => x.name))
        {
            var t = p.GetType();
            if (kind == "rocket" && t == typeof(Rocket)) return p;
            if (kind == "missile" && t == typeof(WireGuidedMissile)) return p;
            if (kind == "shell" && t == typeof(ExplodingProjectile)) return p;
        }
        return null;
    }
    IEnumerator Shots(string name, params float[] at)
    {
        float t = 0f; foreach (var a in at) { while (t < a) { yield return null; t += Time.deltaTime; } Shot(name + " " + a.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)); }
    }
    // Drops a real grenade at the spot. Waits for nothing: the fuse is cut to a tenth of a second.
    GrenadeProjectile thrown;
    void Throw(string word, float up)
    {
        var w = WeaponManager.instance.allWeapons.FirstOrDefault(x => x.prefab != null && x.name.ToLowerInvariant().Contains(word) && Proj(x) != null);
        if (w == null) { W("no " + word + " grenade"); return; }
        var g = Instantiate(Proj(w).gameObject, spot + Vector3.up * .15f, Quaternion.LookRotation(Vector3.up)).GetComponent<GrenadeProjectile>();
        W("grenade " + w.name); g.enabled = true; thrown = g;
        AccessTools.Method(typeof(GrenadeProjectile), "Explode").Invoke(g, null);
    }
    static GrenadeProjectile Proj(WeaponManager.WeaponEntry x) { var w = x.prefab.GetComponent<Weapon>(); var c = w != null ? w.configuration : null; return c != null && c.projectilePrefab != null ? c.projectilePrefab.GetComponent<GrenadeProjectile>() : null; }
}
