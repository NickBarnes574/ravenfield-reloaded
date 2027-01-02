// Developer plugin, never shipped: spawns the player with the PATRIOT in several builds, looks, aims, shoots and reloads by
// itself, takes real screenshots and writes results.txt next to this DLL, then closes the game. For a separate copy of the
// game, not for a player's own install. build.sh <game dir> [out dir]. GUNLAB=1,3 plays only those builds.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("nick.gunlab", "Gun lab", "1.0")]
public class GunLab : BaseUnityPlugin
{
    static bool on, aim, fire, prone; string dir; bool started; int errors; float since;
    void Awake()
    {
        dir = Path.GetDirectoryName(Info.Location); DontDestroyOnLoad(gameObject); Application.runInBackground = true; Application.logMessageReceived += OnLog; W("== start " + DateTime.Now);
        var h = new Harmony("nick.gunlab"); var t = typeof(FpsActorController);
        foreach (var n in new[] { "Aiming", "WantsToFire", "Prone", "IsSprinting" }) h.Patch(AccessTools.Method(t, n), postfix: new HarmonyMethod(typeof(GunLab), n + "Is"));
        h.Patch(AccessTools.Method(typeof(AiActorController), "WantsToFire"), postfix: new HarmonyMethod(typeof(GunLab), "TheyFire"));
    }
    // While our own vehicles are tried out the enemy holds fire, and nothing but the lab's own shots reaches the vehicle or you.
    static bool quiet; static void TheyFire(AiActorController __instance, ref bool __result) { if (quiet && __instance.actor != null && LocalPlayer.actor != null && __instance.actor.team != LocalPlayer.actor.team) __result = false; }
    static void AimingIs(ref bool __result) { if (on) __result = aim; }
    static void WantsToFireIs(ref bool __result) { if (on) __result = fire; }
    static void ProneIs(ref bool __result) { if (on) __result = prone; }
    static void IsSprintingIs(ref bool __result) { if (on) __result = false; }
    void W(string s) { Logger.LogInfo(s); File.AppendAllText(Path.Combine(dir, "results.txt"), s + "\n"); }
    void OnLog(string t, string st, LogType k) { if ((k == LogType.Exception || t.Contains("[Guns]") || t.Contains("[Mounts]") || t.Contains("[Vehicles]") || t.Contains("[Planes]") || t.Contains("[Gadgets]") || t.Contains("[Kit]") || t.Contains("[Flash]") || t.Contains("[Silencer]") || t.Contains("Guns:")) && errors++ < 80) File.AppendAllText(Path.Combine(dir, "results.txt"), "  log: " + t + (k == LogType.Exception ? " | " + st.Replace("\n", " < ") : "") + "\n"); }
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
        while (true) { object c; try { if (!r.MoveNext()) break; c = r.Current; } catch (Exception e) { W("FAILED " + e); break; } yield return c; }
        W("== done"); yield return new WaitForSecondsRealtime(1f); Application.Quit();
    }
    IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(dir, n + ".jpg"), t.EncodeToJPG(90)); Destroy(t); }

    // Turns a mounted gun. The game keeps the direction in a field of its own and puts the gun back to it in its next Update: a bullet had left by then,
    // but a wire-guided missile followed the old direction (straight ahead, one degree up) and passed over the jeep (first run, 0.85.20.518). So both are set.
    static readonly FieldInfo lookDirection = AccessTools.Field(typeof(MountedStabilizedTurret), "lookDirection");
    static void Turn(MountedStabilizedTurret w, float yaw, float pitch) { w.bearingTransform.localEulerAngles = new Vector3(0f, yaw, 0f); w.pitchTransform.localEulerAngles = new Vector3(pitch, 0f, 0f); lookDirection.SetValue(w, w.pitchTransform.rotation); }
    static void TurnTo(MountedStabilizedTurret w, Vector3 from, Vector3 to, float low) { var d = Quaternion.Inverse(w.bearingTransform.parent.rotation) * (to - from); Turn(w, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg + low); }

    // Where the mounted guns are tried out: near the start, level, nothing within 4 m (the start itself is a flagpole), and a level place for the jeep with a free way
    // to it, 0.9 m wide, and free sight from the cameras. Once for all guns of a run.
    bool picked; Vector3 stand, target; Quaternion facing; const int Solid = ~(1 << 2 | 1 << 5 | 1 << 18);
    static bool Ground(Vector3 p, float height, out RaycastHit h) { return Physics.Raycast(new Vector3(p.x, height + 150f, p.z), Vector3.down, out h, 400f, Solid, QueryTriggerInteraction.Ignore) && h.collider.gameObject.layer == 0 && Mathf.Abs(h.point.y - height) < 12f && !WaterLevel.IsInWater(h.point); }
    static bool Flat(Vector3 p, float round, float most) { for (int i = 0; i < 8; i++) { RaycastHit h; if (!Ground(p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * round, p.y, out h) || Mathf.Abs(h.point.y - p.y) > most) return false; } return true; }
    static bool Empty(Vector3 p, float round, float low) { return !Physics.CheckCapsule(p + Vector3.up * (low + round), p + Vector3.up * (low + round + 3f), round, Solid, QueryTriggerInteraction.Ignore); }
    void Pick(Vector3 from)
    {
        if (picked) return; picked = true; stand = target = from; facing = Quaternion.identity; RaycastHit h;
        foreach (float far in new[] { 120f, 90f, 60f }) for (float r = 8f; r <= 80f; r += 6f) for (int a = 0; a < 360; a += 20)
        {
            if (!Ground(from + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r, from.y, out h) || h.normal.y < .99f) continue; var s = h.point; if (!Flat(s, 1.5f, .2f) || !Empty(s, 4f, .5f)) continue;
            for (int b = 0; b < 360; b += 10)
            {
                var look = Quaternion.Euler(0f, b, 0f); if (!Ground(s + look * Vector3.forward * far, s.y, out h) || h.normal.y < .97f || !Flat(h.point, 2.5f, .4f) || !Empty(h.point, 2f, .6f)) continue;
                var eye = s + Vector3.up * 1.2f; var way = h.point + Vector3.up * .8f - eye; if (Physics.SphereCast(eye, .45f, way, out h, way.magnitude - 3f, Solid, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(s + look * new Vector3(-14f, 2f, 24f), eye, Solid, QueryTriggerInteraction.Ignore) || Physics.Linecast(s + look * new Vector3(-25f, 3f, 45f), eye, Solid, QueryTriggerInteraction.Ignore)) continue;
                Ground(s + look * Vector3.forward * far, s.y, out h); stand = s; target = h.point; facing = look; W("the guns stand " + Vector3.Distance(from, s).ToString("0") + " m from the start at " + s + ", jeep " + far + " m away"); return;
            }
        }
        W("NO CLEAR SPOT for the guns: on the start itself, pictures and shots may be blocked"); foreach (float far in new[] { 120f, 90f, 60f }) for (int b = 0; b < 360; b += 5)
        {
            var look = Quaternion.Euler(0f, b, 0f); if (!Ground(from + look * Vector3.forward * far, from.y, out h) || h.normal.y < .95f || Physics.Linecast(from + Vector3.up * 1.3f, h.point + Vector3.up, 1)) continue; target = h.point; facing = look; return;
        }
    }

    // A spot for a vehicle of ours: besides what the guns need, nothing in the way of the shots at it from the sides, the front and behind, nor where it drives. Falls back to the guns' spot.
    static bool Free(Vector3 s, Vector3 way, float far, float round)
    {
        RaycastHit h; if (!Ground(s + way * far, s.y, out h) || Mathf.Abs(h.point.y - s.y) > far * .06f + .3f) return false; Vector3 a = s + Vector3.up * (round + .25f), b = h.point + Vector3.up * (round + .25f); return !Physics.SphereCast(a, round, (b - a).normalized, out h, (b - a).magnitude, Solid, QueryTriggerInteraction.Ignore);
    }
    static bool Clear(Vector3 s, Quaternion look)
    {
        Vector3 ahead = look * Vector3.forward, right = look * Vector3.right; if (!Empty(s, 4.5f, .5f) || !Flat(s, 3.5f, .3f)) return false;
        foreach (float z in new[] { -2.5f, 0f, 2f }) if (!Free(s + ahead * z, right, 13f, .2f) || !Free(s + ahead * z, -right, 13f, .2f)) return false;
        return Free(s, -ahead, 21f, .2f) && Free(s, ahead, 31f, .2f) && Free(s, ahead, 50f, 1.4f);
    }
    // What a vehicle stands against: everything solid within a hand's breadth of its hull.
    static string Touches(Vehicle v)
    {
        var own = v.GetComponentsInChildren<Collider>().Where(x => !x.isTrigger && x.enabled && x.attachedRigidbody == v.rigidbody).ToArray(); var names = new List<string>();
        foreach (var c in own) { var box = c as BoxCollider; if (box == null) continue; var t = box.transform; foreach (var x in Physics.OverlapBox(t.TransformPoint(box.center), Vector3.Scale(box.size, t.lossyScale) / 2f + Vector3.one * .15f, t.rotation, -1, QueryTriggerInteraction.Ignore)) if (!x.transform.IsChildOf(v.transform) && x.GetComponentInParent<Actor>() != v.seats[0].occupant) { var n = x.name + " (layer " + x.gameObject.layer + ", against " + c.name + ")"; if (names.Count < 8 && !names.Any(y => y.StartsWith(x.name + " ("))) names.Add(n); } }
        return names.Count == 0 ? "nothing" : string.Join(", ", names.ToArray());
    }
    bool parked; Vector3 parkAt; Quaternion parkLook;
    // Open water for a boat: at least 2 m deep for 25 m around and 80 m ahead, the nearest such place.
    bool Afloat(Vector3 from)
    {
        float top = WaterLevel.GetHeight(); for (float r = 0f; r <= 1600f; r += 25f) for (int a = 0; a < 360; a += r < 200f ? 30 : 10)
        {
            var s = from + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r; s.y = top; if (!Deep(s)) continue;
            for (int b = 0; b < 360; b += 30) { var way = Quaternion.Euler(0f, b, 0f); bool free = true; for (float d = 10f; d <= 80f && free; d += 10f) free = Deep(s + way * Vector3.forward * d); for (int c = 0; c < 360 && free; c += 45) free = Deep(s + Quaternion.Euler(0f, c, 0f) * Vector3.forward * 20f); if (!free) continue; stand = s; facing = way; picked = false; W("the boat floats " + r.ToString("0") + " m from the start at " + s); return true; }
        }
        return false;
    }
    static bool Deep(Vector3 s) { float depth; RaycastHit h; return WaterLevel.IsInWater(s - Vector3.up * 2f, out depth) && !Physics.Raycast(s + Vector3.up * 60f, Vector3.down, out h, 62f, 1); }
    void Park(Vector3 from)
    {
        picked = false; if (parked) { stand = parkAt; facing = parkLook; return; } parked = true; RaycastHit h; for (float r = 0f; r <= 200f; r += 8f) for (int a = 0; a < 360; a += r < 60f ? 30 : 15)
        {
            if (!Ground(from + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r, from.y, out h) || h.normal.y < .99f) continue; var s = h.point;
            for (int b = 0; b < 360; b += 15) if (Clear(s, Quaternion.Euler(0f, b, 0f))) { stand = parkAt = s; facing = parkLook = Quaternion.Euler(0f, b, 0f); W("the vehicles stand " + Vector3.Distance(from, s).ToString("0") + " m from the start at " + s + ", clear all around"); return; }
        }
        W("NO CLEAR SPOT for the vehicles: on the guns' spot, something may be in the way of the shots and the drive"); Pick(from); parkAt = stand; parkLook = facing;
    }
    // One of our own vehicles by its id, on any map: OwnVehicles.Named gives none outside our own maps.
    static GameObject Ask(Type kinds, string id) { var s = AccessTools.Method(AccessTools.TypeByName("RavenfieldController.VehicleSpec"), "Of").Invoke(null, new object[] { id }); return s == null ? null : (GameObject)AccessTools.Method(kinds, "Prefab").Invoke(null, new[] { s }); }

    // The way of a guided missile: how far it is from the line of the gun, and where and on what it ended.
    bool flown;
    IEnumerator Flight(MountedStabilizedTurret w, Vehicle goal)
    {
        flown = false; WireGuidedMissile m = null; float t; for (t = 0f; t < 3f && m == null; t += Time.deltaTime) { m = FindObjectsOfType<WireGuidedMissile>().FirstOrDefault(x => x.sourceWeapon == w && x.enabled); if (m == null) yield return null; }
        if (m == null) { W("  path: no missile came out"); flown = true; yield break; }
        var muzzle = w.configuration.muzzles[0]; float told = 0f, near = float.MaxValue, last = 0f; int frames = 0; Vector3 at = m.transform.position, to = goal.transform.position + Vector3.up * .8f; W("  path: fired from " + at + ", the gun points " + Vector3.Angle(muzzle.forward, to - muzzle.position).ToString("0.00") + " degrees beside the jeep, which is " + Vector3.Distance(at, to).ToString("0") + " m away");
        for (t = 0f; t < 16f && m != null && m.enabled; t += Time.deltaTime)
        {
            at = m.transform.position; frames++; var off = muzzle.InverseTransformPoint(at); RaycastHit h; float up = Physics.Raycast(at, Vector3.down, out h, 200f, 1) ? h.distance : -1f; near = Mathf.Min(near, Vector3.Distance(at, to)); last = Time.deltaTime;
            if (off.z >= told) { told = off.z + 20f; W("  path: " + off.z.ToString("0") + " m out, " + off.x.ToString("0.00") + " m right and " + off.y.ToString("0.00") + " m above the gun's line, " + up.ToString("0.0") + " m over the ground, frame " + (last * 1000f).ToString("0") + " ms"); }
            yield return null;
        }
        if (m == null) W("  path: taken away after " + t.ToString("0.00") + " s, last at " + at);
        else { at = m.transform.position; var on = Physics.OverlapSphere(at, .6f, Solid, QueryTriggerInteraction.Ignore).Select(x => x.transform.root.name + "/" + x.name + " (layer " + x.gameObject.layer + ")").Distinct().ToArray(); W("  path: ended after " + t.ToString("0.00") + " s and " + frames + " frames at " + at + ", " + muzzle.InverseTransformPoint(at).z.ToString("0") + " m out, " + Vector3.Distance(at, to).ToString("0.0") + " m from the jeep, closest " + near.ToString("0.0") + " m, on " + (on.Length > 0 ? string.Join(", ", on) : "nothing solid") + (m.enabled ? ", STILL FLYING" : "")); }
        flown = true;
    }

    // A mounted gun of ours (GUNLAB=mount-m2; the next ones mount-<id>): from outside and far away, from the gunner's place, aiming, a burst at a jeep, the whole belt, the reload picture by picture, a soldier at it.
    IEnumerator Mount(string id, Vector3 from)
    {
        aim = fire = prone = false; W("--- mounted " + id); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var specs = AccessTools.TypeByName("RavenfieldController.MountSpec"); var mounts = AccessTools.TypeByName("RavenfieldController.Mounts");
        var spec = ((Array)AccessTools.Field(specs, "All").GetValue(null)).Cast<object>().First(x => (string)AccessTools.Field(specs, "Id").GetValue(x) == id); var prefab = (GameObject)AccessTools.Method(mounts, "Prefab").Invoke(null, new[] { spec }); if (prefab == null) { W("NO PREFAB"); yield break; }
        if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
        Pick(from); from = stand; var look = facing; var at = target;
        var gun = Instantiate(prefab, from, look).GetComponent<Vehicle>(); gun.isTurret = true; var jeep = Instantiate(ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Jeep], at + Vector3.up * .5f, look * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>();
        me.SpawnAt(from + look * new Vector3(0f, .3f, -2f), look, new WeaponManager.LoadoutSet()); bool mortal = !me.isInvulnerable; me.isInvulnerable = true; try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } yield return new WaitForSeconds(1f);      // an enemy shot the player off the second gun (0.85.20.611)
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 40f; o.depth = 50f; o.nearClipPlane = .05f; o.enabled = false;
        bool flak = AccessTools.Field(specs, "Flak").GetValue(spec) != null; float big = flak ? 1.6f : 1f;      // the anti-air guns are larger
        Func<Vector3, Vector3, string, IEnumerator> side = (p, to, n) => Side(o, from + look * (p * big), from + look * to, id + n);
        yield return side(new Vector3(-2.6f, 1.7f, 2.2f), new Vector3(0f, .8f, .1f), "-a-left"); yield return side(new Vector3(2.4f, 1.6f, -1.6f), new Vector3(0f, .9f, .1f), "-b-right"); yield return side(new Vector3(-14f, 2f, 24f), new Vector3(0f, .8f, 0f), "-c-28m"); yield return side(new Vector3(-25f, 3f, 45f), new Vector3(0f, .8f, 0f), "-d-51m");
        W("player in: " + me.EnterSeat(gun.seats[0], false)); yield return new WaitForSeconds(1.5f); var w = gun.seats[0].activeWeapon as MountedStabilizedTurret; if (w == null) { W("no weapon"); if (mortal) me.isInvulnerable = false; Destroy(o.gameObject); Remove(jeep); Remove(gun); yield break; } var c = w.configuration;
        W(w.displayName + " / " + gun.name + ": ammo " + w.ammo + "/" + w.spareAmmo + ", every " + c.cooldown + " s, reload " + c.reloadTime + ", round " + c.projectilePrefab.name + ", " + c.projectilePrefab.GetComponent<Projectile>().armorDamage + ", sound " + (w.reloadAudio != null));
        foreach (var r in gun.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && !r.name.StartsWith("Reloaded")) { var f = r.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) W("  LEFT OF THE GAME'S: " + r.name); }
        // A launcher's sights are set for one distance: lower for a jeep that stands nearer.
        var rocket = AccessTools.Field(specs, "Rocket").GetValue(spec); float low = 0f; if (rocket != null) { var rise = AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunRocket"), "Rise"); float v = c.projectilePrefab.GetComponent<Projectile>().configuration.speed, zero = (float)AccessTools.Field(rocket.GetType(), "Zero").GetValue(rocket); low = (float)rise.Invoke(null, new object[] { v, 9.81f, zero }) - (float)rise.Invoke(null, new object[] { v, 9.81f, Vector3.Distance(from, jeep.transform.position) }); W("launcher, aims " + low.ToString("0.00") + " degrees lower; sound " + w.audioMode + " " + w.fireClips.Length); }
        Action point = () => { if (jeep != null) TurnTo(w, c.muzzles[0].position, jeep.transform.position + Vector3.up * .8f, low); };
        point(); yield return null; yield return Shot(id + "-e-gunner"); aim = true; float t; for (t = 0f; t < 1.2f; t += Time.deltaTime) { point(); yield return null; } yield return Shot(id + "-f-aiming");
        float had = jeep.health; int first = w.ammo; if (first == 1) StartCoroutine(Flight(w, jeep)); fire = true;      // a launcher: no picture while the missile flies, the long frame would push it off its line
        for (t = 0f; t < (first == 1 ? .1f : .5f); t += Time.deltaTime) { point(); yield return null; } if (first == 1) fire = false; else yield return Shot(id + "-g-firing");
        for (; first == 1 ? t < 16f && !flown : t < 2.5f && !jeep.dead; t += Time.deltaTime) { point(); yield return null; } fire = false; if (first == 1) yield return Shot(id + "-g-hit"); W("jeep " + had + " to " + jeep.health + " after " + (first - w.ammo) + " rounds, dead " + jeep.dead);
        if (first == 1) for (t = 0f; t < 12f && (w.reloading || w.ammo == 0); t += Time.deltaTime) yield return null;      // a launcher loads after every shot: the next one shows it from the start
        aim = false; fire = true; yield return side(new Vector3(-1.9f, 1.9f, 1.5f), new Vector3(0f, 1.1f, 0f), "-h-firing-outside"); for (t = 0f; t < 16f && !w.reloading; t += Time.deltaTime) yield return null; fire = false; W("belt empty after " + t.ToString("0.0") + " s more, heat " + w.heat.ToString("0.00") + ", too hot " + w.isOverheating + ", reloading " + w.reloading);
        int k = 0; t = 0f; foreach (float share in new[] { .05f, .13f, .22f, .3f, .38f, .47f, .56f, .66f, .73f, .87f, .97f }) { while (t < share * c.reloadTime) { yield return null; t += Time.deltaTime; } k++; yield return Shot(id + "-i-reload-" + k.ToString("00")); yield return side(new Vector3(-1.9f, 1.9f, 1.5f), new Vector3(0f, 1.1f, -.1f), "-j-reload-" + k.ToString("00")); }
        for (; t < 12f && w.reloading; t += Time.deltaTime) yield return null; W("loaded after " + t.ToString("0.0") + " s, ammo " + w.ammo + "/" + w.spareAmmo); float sum = 0f; for (int q = 0; q < 90; q++) { yield return null; sum += Time.unscaledDeltaTime; } W("frame " + (sum / 90f * 1000f).ToString("0.0") + " ms"); if (flak) yield return Flak(id, gun, w, side, from + look * new Vector3(0f, 90f, 220f)); if (me.IsSeated()) me.LeaveSeat(false); else W("THE PLAYER IS NO LONGER ON THE GUN: dead " + me.dead); yield return new WaitForSeconds(.5f);
        var mate = ActorManager.instance.actors.FirstOrDefault(x => x != null && x != me && x.aiControlled && !x.dead); if (mate == null) W("no soldier"); else yield return Gunner(id, mate, gun.seats[0], w, o, side);
        Destroy(o.gameObject); Remove(jeep); Remove(gun); if (mortal) me.isInvulnerable = false;
    }
    // A soldier at the gun. His squad's next order takes anybody off a gun it has not claimed (Squad.IssueMovePathSegment), so he takes no orders meanwhile, as the guards on our maps (MountCrews).
    // Then his hands from near by, and his reload. He is gone afterwards, so he can't shoot at whoever tries the next gun.
    IEnumerator Gunner(string id, Actor mate, Seat seat, MountedStabilizedTurret w, Camera o, Func<Vector3, Vector3, string, IEnumerator> side)
    {
        var ai = mate.controller as AiActorController; if (mate.IsSeated()) mate.LeaveSeat(false); bool safe = mate.isInvulnerable; mate.isInvulnerable = true; if (ai != null) { ai.CancelPath(true); ai.OverrideDefaultMovement(); }
        W(mate.name + " (team " + mate.team + ", " + (ai != null && ai.squad != null && ai.squad.HasPlayerLeader() ? "your squad" : "not your squad") + ") in: " + mate.EnterSeat(seat, true)); yield return new WaitForSeconds(1.5f);
        yield return side(new Vector3(-2.2f, 1.7f, -1.9f), new Vector3(0f, 1f, -.3f), "-k-soldier-left"); yield return side(new Vector3(1.9f, 1.8f, -1.6f), new Vector3(0f, 1.1f, -.4f), "-l-soldier-right"); yield return side(new Vector3(0f, 2.2f, -2.4f), new Vector3(0f, 1.1f, -.2f), "-m-soldier-behind");
        if (seat.occupant == mate) W("hands off the grips: " + Hands(mate, seat)); else W("HE IS NOT ON THE GUN: dead " + mate.dead + ", seated " + mate.IsSeated() + ", fallen " + mate.fallenOver);
        if (seat.occupant == mate && seat.handTargetL != null && seat.handTargetR != null)
        {
            yield return Close(o, w, seat.handTargetL, new Vector3(-.5f, .3f, .15f), id + "-n-hand-left"); yield return Close(o, w, seat.handTargetR, new Vector3(.5f, .3f, .15f), id + "-o-hand-right"); yield return Close(o, w, seat.handTargetR, new Vector3(.25f, .5f, -.05f), id + "-p-hand-above"); yield return Close(o, w, seat.handTargetR, new Vector3(.5f, -.12f, .35f), id + "-r-hand-right-front");      // past his helmet
            yield return Loads(id, mate, seat, w, o);
        }
        if (ai != null) ai.ReleaseDefaultMovementOverride(); if (mate.IsSeated()) mate.LeaveSeat(false); mate.isInvulnerable = safe; if (!mate.dead) mate.KillSilently(); yield return new WaitForSeconds(.5f);
    }
    // A soldier's reload at a mounted gun, from both sides.
    IEnumerator Loads(string id, Actor mate, Seat seat, MountedStabilizedTurret w, Camera o)
    {
        for (float q = 0f; q < 12f && w.reloading; q += Time.deltaTime) yield return null;
        w.ammo = w.configuration.ammo > 1 ? 1 : 0; w.Reload(true); float began = Time.time; if (!w.reloading) W("the soldier's reload didn't start: ammo " + w.ammo + "/" + w.spareAmmo);
        else foreach (float share in new[] { .11f, .47f, .85f })      // at the cover, at the can, at the handle
        {
            while (w.reloading && seat.occupant == mate && Time.time - began < share * w.configuration.reloadTime) yield return null; if (!w.reloading || seat.occupant != mate) { W("the soldier's reload ended early, before " + share); break; }
            string n = id + "-q-soldier-reload-" + (share * 100f).ToString("00"); yield return Side(o, w.pitchTransform.position + w.pitchTransform.rotation * new Vector3(-1.1f, .7f, .7f), w.pitchTransform.position - w.pitchTransform.forward * .2f, n + "-left"); yield return Side(o, w.pitchTransform.position + w.pitchTransform.rotation * new Vector3(1.1f, .7f, .7f), w.pitchTransform.position - w.pitchTransform.forward * .2f, n + "-right");
            W("reload at " + share + ", hands off their places: " + Hands(mate, seat));
        }
        for (float q = 0f; q < 12f && w.reloading; q += Time.deltaTime) yield return null;
    }
    // One hand from near by. by: from the hand, along the gun as it points now.
    IEnumerator Close(Camera o, MountedStabilizedTurret w, Transform hand, Vector3 by, string n) { var at = hand.position + w.pitchTransform.forward * .08f; return Side(o, at + w.pitchTransform.rotation * by, at, n); }
    // One of our own vehicles (GUNLAB=vehicle-abrams): from outside, near and far, both places in it, a drive, then a fresh one for every part: a shot from outside at it, what the log says, the picture.
    static Vector2 stick; static bool driving; static void CarInputIs(ref Vector2 __result) { if (driving) __result = stick; }
    IEnumerator Tank(string id, Vector3 from)
    {
        quiet = true; aim = fire = prone = false; W("--- vehicle " + id); new Harmony("nick.gunlab.car").Patch(AccessTools.Method(typeof(FpsActorController), "CarInput"), postfix: new HarmonyMethod(typeof(GunLab), "CarInputIs")); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
        var kinds = AccessTools.TypeByName("RavenfieldController.OwnVehicles"); var parts = AccessTools.TypeByName("RavenfieldController.OwnTank"); var prefab = (GameObject)AccessTools.Method(kinds, "Prefab").Invoke(null, new[] { AccessTools.Method(AccessTools.TypeByName("RavenfieldController.VehicleSpec"), "Of").Invoke(null, new object[] { id }) }); if (prefab == null) { W("NO PREFAB"); yield break; }
        if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } Park(from); var look = facing; var at = stand;
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 45f; o.depth = 50f; o.nearClipPlane = .05f; o.enabled = false;
        Func<Vehicle> fresh = () => Instantiate(prefab, at + Vector3.up * 1.3f, look).GetComponent<Vehicle>(); var tank = fresh(); tank.gameObject.SetActive(true);
        me.SpawnAt(at + look * new Vector3(-6f, .3f, -7f), look, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AK") }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } yield return new WaitForSeconds(2.5f);
        Func<Vector3, Vector3, string, IEnumerator> side = (p, to, n) => Side(o, tank.transform.TransformPoint(p), tank.transform.TransformPoint(to), id + n);
        RaycastHit under; W("stands " + (Physics.Raycast(tank.transform.position + Vector3.up * 3f, Vector3.down, out under, 20f, 1) ? (tank.transform.position.y - under.point.y).ToString("0.00") : "?") + " m above the ground (0.96 is right), tipped " + Vector3.Angle(tank.transform.up, under.normal).ToString("0.0") + " degrees, health " + tank.health);
        yield return side(new Vector3(-5f, 2f, 7f), Vector3.zero, "-a-front"); yield return side(new Vector3(5.5f, 2.2f, -6.5f), Vector3.zero, "-b-back"); yield return side(new Vector3(-3.2f, .1f, 2.5f), new Vector3(0f, -.5f, 0f), "-c-wheels"); yield return side(new Vector3(-20f, 4f, 45f), Vector3.zero, "-d-50m"); yield return side(new Vector3(-60f, 12f, 135f), Vector3.zero, "-e-150m");
        foreach (var r in tank.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && !r.name.StartsWith("Reloaded")) { var f = r.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) W("  LEFT OF THE GAME'S: " + r.name); }
        // in it: both places, the sight, a drive of five seconds, a turn on the spot
        W("player in: " + me.EnterSeat(tank.seats[0], false)); yield return new WaitForSeconds(1.5f); yield return Shot(id + "-f-driver"); aim = true; yield return new WaitForSeconds(.8f); yield return Shot(id + "-g-sight"); aim = false; var w = tank.seats[0].activeWeapon;
        driving = true; stick = new Vector2(0f, 1f); var a = tank.transform.position; var stood = tank.transform.rotation; float top = 0f; string went = "";      // the way ahead is clear for about 30 m only (Clear), which a fast one covers in less than four seconds
        for (int i = 0; i < 8; i++) { yield return new WaitForSeconds(.5f); float kmh = tank.Velocity().magnitude * 3.6f; top = Mathf.Max(top, kmh); went += (i > 0 ? ", " : "") + Vector3.Distance(a, tank.transform.position).ToString("0") + " m " + kmh.ToString("0"); } W("  every half second, km/h: " + went + "; touches: " + Touches(tank));
        yield return Shot(id + "-h-driving"); W("four seconds ahead: " + Vector3.Distance(a, tank.transform.position).ToString("0.0") + " m, " + (tank.Velocity().magnitude * 3.6f).ToString("0") + " km/h, fastest " + top.ToString("0") + " km/h"); yield return side(new Vector3(-5f, 1f, 3f), Vector3.zero, "-i-driving-outside");
        stick = Vector2.zero; tank.transform.position = a + Vector3.up * .1f; tank.transform.rotation = stood; tank.rigidbody.velocity = tank.rigidbody.angularVelocity = Vector3.zero; yield return new WaitForSeconds(1.5f);      // back to where nothing is in its way
        stick = new Vector2(1f, 0f); yield return new WaitForSeconds(1f); var b = tank.transform.forward; yield return new WaitForSeconds(2f); W("turned on the spot: " + Vector3.Angle(b, tank.transform.forward).ToString("0") + " degrees in 2 s; touches: " + Touches(tank)); stick = Vector2.zero; yield return new WaitForSeconds(1f);
        if (w == null) W("no gun in the driver's place (right for the M113)"); else { int had = w.ammo; fire = true; yield return new WaitForSeconds(.1f); fire = false; yield return Shot(id + "-j-fired"); W("main gun " + w.ammo + " of " + had + " left, " + w.configuration.cooldown + " s between shots, loads " + w.configuration.reloadTime + " s"); float took = 0f; while (took < 15f && (w.reloading || w.ammo == 0)) { took += Time.deltaTime; yield return null; } W("ready again after " + took.ToString("0.0") + " s"); }
        if (tank.seats[0].weapons.Length > 1)
        {
            // a burst of the fast gun, then the missile: up, fired, down again
            int n0 = w.ammo; fire = true; yield return new WaitForSeconds(1f); fire = false; W("one second of fire: " + (n0 - w.ammo) + " rounds"); me.SwitchWeapon(1); yield return new WaitForSeconds(.6f); yield return side(new Vector3(-4f, 2.2f, 3f), new Vector3(0f, 1.2f, 0f), "-j1-launcher-half"); yield return new WaitForSeconds(1.5f); yield return side(new Vector3(-4f, 2.2f, 3f), new Vector3(0f, 1.2f, 0f), "-j2-launcher-up"); yield return Shot(id + "-j3-missile-sight");
            var rocket = tank.seats[0].activeWeapon; int m0 = rocket.ammo; fire = true; yield return new WaitForSeconds(.15f); fire = false; yield return Shot(id + "-j4-missile-fired"); W("missile " + rocket.displayName + ": " + m0 + " to " + rocket.ammo + ", muzzle " + (rocket.CurrentMuzzle().position - tank.transform.position).ToString("F2")); yield return new WaitForSeconds(1f); me.SwitchWeapon(0); yield return new WaitForSeconds(2f);
            for (int i = 1; i < tank.seats.Count; i++) { var q = tank.seats[i]; W("seat " + i + " at " + tank.transform.InverseTransformPoint(q.transform.position).ToString("F2") + ", weapons " + q.weapons.Length + ", camera " + (q.camera != null)); }
        }
        if (tank.seats.Count > 1)      // the Shilka has one place only
        {
        me.LeaveSeat(false); yield return new WaitForSeconds(.5f); W("player on the roof, or in the back of a carrier: " + me.EnterSeat(tank.seats[1], false)); yield return new WaitForSeconds(1.5f); yield return Shot(id + "-k-roof"); { var c = ctrl.GetActiveCamera(); var g = tank.seats[1].activeWeapon; if (g != null) W("the eye at the roof gun looks " + Vector3.Angle(c.transform.forward, g.CurrentMuzzle().forward).ToString("0.0") + " degrees off the barrel (0 is right), near " + c.nearClipPlane); } aim = true; yield return new WaitForSeconds(.8f); yield return Shot(id + "-l-roof-aim"); aim = false; fire = true; yield return new WaitForSeconds(.4f); yield return Shot(id + "-m-roof-fire"); fire = false; if (tank.seats[1].thirdPersonCamera != null) tank.seats[1].SwitchToThirdPersonCamera(); else W("no outside view at the roof gun, so you are not drawn in the next picture"); yield return side(new Vector3(-2.5f, 2.6f, 2.5f), new Vector3(0f, 1.6f, 0f), "-n-roof-outside"); tank.seats[1].SwitchToDefaultCamera(); driving = false;      // the game draws only your shadow while you look through your own eyes
        me.LeaveSeat(false); yield return new WaitForSeconds(.5f);
        yield return Crew(tank, null, me.team); var mate = crew.FirstOrDefault(); if (mate == null || !mate.EnterSeat(tank.seats[1], true)) W("NO SOLDIER at the roof gun: " + (mate == null ? "none there" : "the seat refused him")); else { yield return new WaitForSeconds(1.5f); yield return side(new Vector3(-2.5f, 2.6f, 2.5f), new Vector3(0f, 1.6f, 0f), "-o-soldier"); W("hands off the grips: " + Hands(mate, tank.seats[1])); mate.LeaveSeat(false); }
        }
        if (id == "shilka" || id == "m163") { me.LeaveSeat(false); driving = false; yield return new WaitForSeconds(.5f); yield return Hunt(id, tank, o, side, at, look); } else Remove(tank);
        yield return null;
        // one shot after the other at a fresh one, you in the driver's place: name, where it starts and where to (the ground is 0), rounds, a rifle or a tank's shell
        var spawn = AccessTools.Method(typeof(Weapon), "SpawnProjectile"); var rifle = me.activeWeapon;
        var tests = new[] { Try("track", -12f, .4f, 1f, -1.5f, .4f, 1f, 1, false), Try("front", 2f, 1.5f, 30f, .9f, .9f, 3f, 1, false), Try("driver", 0f, 1.55f, 14f, 0f, 1.472f, 2.364f, 2, true), Try("gunner", .58f, 1.9f, 25f, .58f, 1.8f, .7f, 1, false), Try("engine", 0f, 1.1f, -20f, 0f, 1f, -3f, 2, false), Try("ammunition", -.5f, 1.9f, -20f, -.5f, 1.9f, -2f, 1, false), Try("wreck", 0f, 1.1f, -20f, 0f, 1f, -3f, 6, false) };
        if (id == "t72") tests = new[] { tests[0], Try("front", .5f, 1.5f, 30f, .5f, 1.1f, 2.75f, 1, false), Try("low front", .5f, .85f, 30f, .5f, .8f, 3f, 1, false), Try("driver", 0f, 1.45f, 14f, 0f, 1.397f, 2.3f, 2, true), Try("gunner", -.58f, 1.7f, 25f, -.58f, 1.65f, .7f, 1, false), tests[4], Try("ammunition", -12f, .9f, .33f, -1.5f, .85f, .33f, 1, false), tests[6] };      // the last but one: the turret flies off
        // the troop carriers, hit by their own fast gun: how many small shells each part takes (docs/VEHICLES.md)
        if (id == "bradley") tests = new[] { Try("track", -12f, .35f, .6f, -1.5f, .35f, .6f, 4, false), Try("front", 2f, 1.5f, 30f, .5f, .9f, 3f, 3, false), Try("driver", -.5f, 2.1f, 14f, -.5f, 2f, 1.345f, 2, true), Try("gunner", -12f, 2.2f, -.45f, -.5f, 2.2f, -.45f, 1, false), Try("engine", 12f, 1.1f, 1.4f, 1f, 1.1f, 1.4f, 3, false), Try("ammunition", 12f, .8f, -.3f, 1f, .8f, -.3f, 4, false), Try("wreck", 0f, 1.2f, -20f, 0f, 1.2f, -3f, 30, false) };
        if (id == "bmp2") tests = new[] { Try("track", -12f, .35f, .6f, -1.5f, .35f, .6f, 4, false), Try("front", 2f, 1.5f, 30f, .5f, .9f, 3f, 3, false), Try("driver", -.5f, 1.95f, 14f, -.5f, 1.838f, 1.268f, 2, true), Try("gunner", -12f, 2f, -.45f, -.5f, 2f, -.45f, 1, false), Try("engine", 12f, 1f, 1.2f, 1f, 1f, 1.2f, 3, false), Try("fuel in the door", -.5f, 1.2f, -20f, -.5f, 1.2f, -3.3f, 2, false), Try("ammunition", 12f, .7f, -.5f, 1f, .7f, -.5f, 4, false) };      // the last one: the turret flies off
        // the two with thin sides and no cannon of their own: a .50 and a tank's shell come from two others that stand aside, with soldiers in the back
        Weapon fifty = null, shell = null; var lenders = new List<Vehicle>();
        if (id == "m113" || id == "mtlb" || id == "shilka" || id == "m163")
        {
            bool us = id == "m113"; foreach (var name in new[] { "jeepgun", "abrams" })
            {
                var other = Ask(kinds, name); if (other == null) { W("no " + name + " to shoot with"); continue; }
                var l = Instantiate(other, at + look * new Vector3(name == "abrams" ? 35f : 25f, 1.3f, 0f), look).GetComponent<Vehicle>(); l.gameObject.SetActive(true); lenders.Add(l); yield return null; if (name == "abrams") shell = l.seats[0].weapons[0]; else fifty = l.seats[1].weapons[0];
            }
            tests = us ? new[] { Try("track", -12f, .4f, .6f, -1.27f, .4f, .6f, 1, false), Heavy("front", 0f, 1.4f, 20f, 0f, 1.4f, 2f, 4), Heavy("a man in the back", 12f, 1.3f, -.95f, 1.2f, 1.3f, -.95f, 1), Heavy("fuel", 1.05f, 1.2f, -20f, 1.05f, 1.2f, -2.8f, 4), Heavy("engine", 12f, 1.2f, 1f, 1.2f, 1.2f, 1f, 4), Try("driver", -.56f, 1.941f, 14f, -.56f, 1.891f, 1.262f, 2, true), Try("wreck", 0f, 1.1f, -20f, 0f, 1.1f, -2.3f, 4, false) }
                       : new[] { Try("track", -12f, .4f, .6f, -1.42f, .4f, .6f, 1, false), Heavy("front", .5f, 1.2f, 20f, .5f, 1.2f, 2.3f, 4), Heavy("a man in the back", -12f, 1.2f, -1.01f, -1.2f, 1.2f, -1.01f, 1), Heavy("fuel", 12f, 1.2f, -2.11f, 1.2f, 1.2f, -2.11f, 4), Heavy("engine", -12f, 1.2f, .3f, -1.2f, 1.2f, .3f, 4), Try("driver", -.536f, 1.9f, 14f, -.536f, 1.448f, 1.825f, 2, true), Try("gunner", .536f, 1.9f, 14f, .536f, 1.448f, 1.825f, 2, true), Try("wreck", 0f, 1.1f, -20f, 0f, 1.1f, -3.1f, 4, false) };
            if (id == "shilka") tests = new[] { Try("track", -12f, .4f, .6f, -1.52f, .4f, .6f, 1, false), Heavy("front", .5f, 1.2f, 20f, .5f, 1.2f, 2.8f, 4), Heavy("a man in the turret", -12f, 2f, 0f, -1.38f, 2f, 0f, 1), Try("radar with a rifle", 0f, 3.1f, -20f, 0f, 3.1f, -1.2f, 14, true), Heavy("fuel", -12f, 1.2f, -1.6f, -1.46f, 1.2f, -1.6f, 4), Heavy("engine", 12f, 1.2f, -1.6f, 1.46f, 1.2f, -1.6f, 4), Try("driver", .07f, 1.47f, 14f, .07f, 1.47f, 2.741f, 2, true), Try("ammunition", 12f, 2f, .9f, 1.36f, 2f, .9f, 1, false), Try("wreck", 0f, 1.1f, -20f, 0f, 1.1f, -2.86f, 4, false) };
            if (id == "m163") tests = new[] { Try("track", -12f, .4f, .6f, -1.27f, .4f, .6f, 1, false), Heavy("front", .5f, 1.2f, 20f, .5f, 1.2f, 2.3f, 4), Try("turret wall with a rifle", -12f, 2.3f, -.4f, -.57f, 2.3f, -.4f, 3, true), Try("radar with a rifle", .7f, 2.72f, 20f, .7f, 2.72f, 0f, 14, true), Heavy("fuel", -12f, 1.3f, -1.6f, -1.43f, 1.3f, -1.6f, 4), Heavy("engine", 12f, 1.2f, 1f, 1.43f, 1.2f, 1f, 4), Try("driver", -.56f, 1.941f, 14f, -.56f, 1.891f, 1.262f, 2, true), Try("man at the gun with a rifle", -12f, 2.66f, -.6f, -.1f, 2.66f, -.6f, 3, true), Heavy("gunner through the wall", -12f, 2.3f, -.4f, -.57f, 2.3f, -.4f, 1), Try("wreck", 0f, 1.1f, -20f, 0f, 1.1f, -2.3f, 4, false) };      // the last but two and but one: you sit there, so YOU die
            tests = tests.Where(t => t.Rifle || (t.Heavy ? fifty : shell) != null).ToArray();
        }
        foreach (var t in tests)
        {
            tank = fresh(); tank.gameObject.SetActive(true); yield return new WaitForSeconds(2f); var riders = new List<Actor>();
            if (lenders.Count > 0) { yield return Crew(tank, null, me.team); foreach (var x in crew.Take(tank.seats.Count - 1).ToList()) if (x.EnterSeat(tank.seats[riders.Count + 1], true)) riders.Add(x); yield return new WaitForSeconds(4.5f); if (t == tests[0]) { yield return side(new Vector3(0f, 2.6f, -7f), new Vector3(0f, .3f, 0f), "-o-loaded"); for (int i = 0; i < tank.seats.Count; i++) W("seat " + i + " at " + tank.transform.InverseTransformPoint(tank.seats[i].transform.position).ToString("F2") + ", taken " + tank.seats[i].IsOccupied()); } } if (!me.EnterSeat(tank.seats[0], false)) W("  YOU COULD NOT GET IN: it belongs to side " + tank.ownerTeam + ", you are on " + me.team); yield return new WaitForSeconds(.5f); if (rifle == null) rifle = me.activeWeapon ?? me.weapons.FirstOrDefault(x => x != null); var gun = t.Rifle ? rifle : t.Heavy ? fifty : shell != null ? shell : tank.seats[0].activeWeapon; float health = tank.health; var fx = tank.GetComponent(parts);
            me.isInvulnerable = id == "m163" && t.Name != "wreck" && !t.Name.StartsWith("man at the gun") && !t.Name.StartsWith("gunner");      // you sit in the open there: the blast at the track would kill you, and nobody repairs it
            bool dish = t.Name.StartsWith("radar") || id == "m163" && (t.Name.StartsWith("man at the gun") || t.Name.StartsWith("gunner") || t.Name.StartsWith("turret wall")); var guns = tank.seats[0].weapons[0] as MountedStabilizedTurret;
            for (int i = 0; i < t.Rounds && tank != null && !tank.dead; i++)
            {
                Vector3 p = tank.transform.TransformPoint(t.From - Vector3.up * .96f), q = tank.transform.TransformPoint(t.To - Vector3.up * .96f);
                if (dish && guns != null)      // it goes round with the turret, which may look anywhere by now; and what is really met on the way
                {
                    var ring = guns.bearingTransform; var turn = ring.rotation * Quaternion.Inverse(ring.parent.rotation); p = ring.position + turn * (p - ring.position); q = ring.position + turn * (q - ring.position);
                    if (i == 0 || i == t.Rounds - 1) { RaycastHit m; bool met = Physics.Raycast(p, q - p, out m, 40f, -29755909, QueryTriggerInteraction.Collide); var st = AccessTools.Field(parts, "State").GetValue(fx); W("  round " + (i + 1) + ": turret at " + Mathf.DeltaAngle(0f, ring.localEulerAngles.y).ToString("0") + ", guns up " + (-Mathf.DeltaAngle(0f, guns.pitchTransform.localEulerAngles.x)).ToString("0") + ", meets " + (met ? m.collider.name + " after " + m.distance.ToString("0.0") + " m" : "nothing") + ", your middle at " + tank.transform.InverseTransformPoint(me.CenterPosition()).ToString("F2") + ", bullets in the dish before it " + AccessTools.Field(st.GetType(), "radarWorn").GetValue(st) + ", broken " + AccessTools.Field(st.GetType(), "Radar").GetValue(st)); }
                }
                var shot = (Projectile)spawn.Invoke(gun, new object[] { (q - p).normalized, p, false }); shot.killCredit = null; yield return new WaitForSeconds(.4f); }
            if (riders.Count > 0) W("  soldiers in it: " + riders.Count + ", alive " + riders.Count(x => x != null && !x.dead)); if (tank == null) { W(t.Name + ": gone"); continue; } var state = AccessTools.Field(parts, "State").GetValue(fx); W(t.Name + ": health " + health.ToString("0") + " to " + tank.health.ToString("0") + ", dead " + tank.dead + ", crew " + AccessTools.Field(state.GetType(), "Men").GetValue(state) + ", you " + (me.dead ? "dead" : "alive") + ", says: " + AccessTools.Property(parts, "Line").GetValue(fx, null));
            yield return Shot(id + "-p-" + t.Name + "-inside"); var eye = new Vector3(t.From.x * 2f - 4f, 2.5f, Mathf.Sign(t.From.z) * 8f); yield return side(eye, Vector3.zero, "-q-" + t.Name); if (t.Name == "track") { driving = true; stick = new Vector2(0f, 1f); var c = tank.transform.position; yield return new WaitForSeconds(2f); W("without a track: " + Vector3.Distance(c, tank.transform.position).ToString("0.0") + " m in 2 s (0 is right)"); stick = Vector2.zero; for (int i = 0; i < 7; i++) { yield return new WaitForSeconds(4f); var vel = tank.Velocity(); W("  " + (i * 4 + 4) + " s: " + AccessTools.Property(parts, "Line").GetValue(fx, null) + ", driver " + tank.HasDriver() + ", moves " + new Vector2(vel.x, vel.z).magnitude.ToString("0.00") + " across and " + vel.y.ToString("0.00") + " up, last hit " + (Time.time - (float)AccessTools.Field(state.GetType(), "Hurt").GetValue(state)).ToString("0") + " s ago"); } W("half a minute later: " + AccessTools.Property(parts, "Line").GetValue(fx, null) + " (empty = repaired)"); driving = false; yield return side(eye, Vector3.zero, "-r-repaired"); }
            me.isInvulnerable = false; if (me.IsSeated()) me.LeaveSeat(false); Remove(tank); yield return null; if (me.dead) { yield return new WaitForSeconds(1f); me.SpawnAt(at + look * new Vector3(-6f, .3f, -7f), look, new WeaponManager.LoadoutSet { primary = rifle != null ? rifle.weaponEntry : null }); try { LoadoutUi.Hide(); } catch (Exception) { } yield return new WaitForSeconds(1f); rifle = me.activeWeapon; }
        }
        foreach (var l in lenders) if (l != null) Remove(l); Free();
        Destroy(o.gameObject);
    }
    // The M163 is yours: there the helicopter is an enemy and the man at the guns yours, and first you follow a helicopter that flies across with the sight's own mark on it (Follow).
    // The Shilka and a helicopter of yours with one of your soldiers in it, 90 m up. First you at the raised guns, then an enemy alone and calm at them: it is in front, behind, out of reach, and in front with the radar broken. Nobody tells him to fire.
    IEnumerator Hunt(string id, Vehicle tank, Camera o, Func<Vector3, Vector3, string, IEnumerator> side, Vector3 at, Quaternion look)
    {
        var me = LocalPlayer.actor; var kinds = AccessTools.TypeByName("RavenfieldController.OwnVehicles"); var parts = AccessTools.TypeByName("RavenfieldController.OwnTank"); bool ours = id == "m163"; var prefab = Ask(kinds, ours ? "mi17" : "blackhawk"); var own = Ask(kinds, id);
        W("player at the guns: " + me.EnterSeat(tank.seats[0], false)); yield return new WaitForSeconds(1f); var w = tank.seats[0].activeWeapon as MountedStabilizedTurret; if (w == null) W("NO GUNS THAT TURN");
        else { Turn(w, 30f, -60f); yield return null; yield return null; yield return side(new Vector3(-5f, 2.5f, 6f), new Vector3(0f, 1f, 0f), "-k-raised"); aim = true; for (float q = 0f; q < .8f; q += Time.deltaTime) { Turn(w, 30f, -60f); yield return null; } yield return Shot(id + "-l-raised-sight"); aim = false; }
        if (ours && w != null && prefab != null) yield return Follow(id, w, prefab, o, tank, at, look);
        me.LeaveSeat(false); Remove(tank); yield return new WaitForSeconds(.5f); if (prefab == null || own == null) { W("NO HELICOPTER TO HUNT"); yield break; }
        foreach (var t in new[] { new { Name = "250 m in front", Way = 0f, Meters = 250f, Blind = false, For = 20f }, new { Name = "250 m behind", Way = 180f, Meters = 250f, Blind = false, For = 32f }, new { Name = "800 m, too far", Way = 0f, Meters = 800f, Blind = false, For = 10f }, new { Name = "250 m in front, radar broken", Way = 0f, Meters = 250f, Blind = true, For = 20f } })
        {
            foreach (var x in ActorManager.instance.actors.ToList()) if (x != null && x != me && x.aiControlled && !x.dead) x.KillSilently();      // nobody else to aim at
            if (!me.dead) me.SetPositionAndRotation(at + look * new Vector3(-10f, .3f, -12f), look); yield return new WaitForSeconds(.2f);      // you got out beside the last one, which had turned: a new one set down on you tips over or is thrown into the air
            var room = Physics.OverlapBox(at + Vector3.up * 1.8f, new Vector3(1.7f, 1.4f, 3.4f), look, -1, QueryTriggerInteraction.Ignore).Select(x => x.transform.root.name + "/" + x.name + " (layer " + x.gameObject.layer + ")").Distinct().Take(8).ToArray(); W("  where it is set down: " + (room.Length == 0 ? "nothing in the way" : string.Join(", ", room)));
            var v = Instantiate(own, at + Vector3.up * 1.3f, look).GetComponent<Vehicle>(); v.gameObject.SetActive(true); var eye = at + Vector3.up * 4f; var hangs = at + look * Quaternion.Euler(0f, t.Way, 0f) * new Vector3(0f, 90f, t.Meters);
            Func<bool> hidden = () => Physics.CheckSphere(hangs, 12f, 8388609) || new[] { -6f, 0f, 6f }.Any(x => Physics.Linecast(eye, hangs + Vector3.up * x, 8388609)); foreach (float more in new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f, 75f, -75f }) foreach (float high in new[] { 90f, 120f, 150f }) if (hidden()) hangs = at + look * Quaternion.Euler(0f, t.Way + more, 0f) * new Vector3(0f, high, t.Meters);      // the first place with a free line: hills stand about
            var heli = Instantiate(prefab, hangs, look * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>(); heli.gameObject.SetActive(true); heli.GetComponent<Rigidbody>().isKinematic = true; yield return new WaitForSeconds(1f);
            W("  before anybody gets in: moved " + Vector3.Distance(v.transform.position, at + Vector3.up * .96f).ToString("0.0") + " m, tipped " + Vector3.Angle(v.transform.up, Vector3.up).ToString("0") + ", touches " + Touches(v) + ", you are " + Vector3.Distance(me.Position(), at).ToString("0.0") + " m away");      // tilted here already: the place; only later: the man in it
            var pilot = ActorManager.instance.CreateAIActor(ours ? 1 - me.team : me.team); pilot.SpawnAt(at + look * new Vector3(-9f, .3f, -9f), look); var him = ActorManager.instance.CreateAIActor(ours ? me.team : 1 - me.team); him.SpawnAt(at + look * new Vector3(-6f, .3f, -5f), look); var ai = (AiActorController)him.controller;
            foreach (var x in new[] { pilot, him }) if (((AiActorController)x.controller).squad == null) new Squad(new List<Actor> { x }, null, null, null, 0f) { allowRequestNewOrders = false, autoAssignNewOrders = false, allowAutoLeaveVehicle = false };      // the game's own routines fail on a soldier without a squad: the search for targets, and a helicopter's pilot
            bool up = pilot.EnterSeat(heli.seats[0], true), sits = him.EnterSeat(v.seats[0], true); ai.CancelPath(true); ai.OverrideDefaultMovement(); ai.squad.SetNotAlert(false); var state = AccessTools.Field(parts, "State").GetValue(v.GetComponent(parts)); if (t.Blind) AccessTools.Field(state.GetType(), "Radar").SetValue(state, true);
            heli.health = heli.maxHealth; var gun = v.seats[0].weapons[0]; int had = gun.ammo; float s = 0f, shot = -1f, hurt = -1f, tell = 1f, empty = -1f; var sees = AccessTools.Method(typeof(AiActorController), "CanSeeActor"); W(t.Name + ": he is at the guns " + sits + ", pilot in the helicopter " + up + ", free line " + !Physics.Linecast(v.transform.position + Vector3.up * 3f, heli.transform.position - Vector3.up * 4f, 8388609)); quiet = false;
            while (s < t.For && v != null && !v.dead && heli != null && !heli.dead)
            {
                if (shot < 0f && gun.ammo < had) { shot = s; W("  " + s.ToString("0.0") + " s: FIRES"); yield return Side(o, v.transform.TransformPoint(new Vector3(-5f, 2.5f, 6f)), v.transform.TransformPoint(new Vector3(0f, 1f, 0f)), id + "-m-" + t.Name.Replace(",", "").Replace(" ", "-")); }
                if (s >= tell) { tell += 2f; var tg = ai.HasTarget() ? ai.target : null; var tip = ((MountedStabilizedTurret)gun).pitchTransform; W("  " + s.ToString("0.0") + " s: " + (him.dead ? "dead" : him.IsSeated() ? "at the guns" : "NOT at the guns") + ", target " + (tg == null ? "none" : tg == pilot ? "the pilot" : tg.name) + ", spotted " + ai.HasSpottedTarget() + ", sees him " + sees.Invoke(ai, new object[] { pilot }) + ", guns off by " + Vector3.Angle(tip.forward, heli.transform.position - tip.position).ToString("0") + " degrees, rounds " + gun.ammo + "; it moved " + Vector3.Distance(v.transform.position, at + Vector3.up * .96f).ToString("0.0") + " m, goes " + (v.Velocity().magnitude * 3.6f).ToString("0") + " km/h, tipped " + Vector3.Angle(v.transform.up, Vector3.up).ToString("0") + ", touches " + Touches(v) + ", pilot " + (pilot.dead ? "DEAD, nobody left to aim at" : "alive"));
                    if (tell < 8f) { W(Aims(ai, v, (MountedStabilizedTurret)gun, pilot, heli, look)); if (tell > 6f) yield return Side(o, v.transform.TransformPoint(new Vector3(-7f, 3f, 8f)), v.transform.TransformPoint(new Vector3(0f, 1f, 0f)), id + "-m-aims-" + t.Name.Replace(",", "").Replace(" ", "-")); } }
                if (empty < 0f && gun.ammo == 0) { empty = s; W("  " + s.ToString("0.0") + " s: EMPTY"); } if (empty >= 0f && gun.ammo > 0) { W("  " + s.ToString("0.0") + " s: loaded again after " + (s - empty).ToString("0.0") + " s"); empty = -1f; }
                if (hurt < 0f && heli != null && heli.health < heli.maxHealth) { hurt = s; W("  " + s.ToString("0.0") + " s: first hit"); } yield return null; s += Time.deltaTime;
            }
            quiet = true; W(t.Name + ": " + (t.Meters > 600f ? shot < 0f ? "ok, never fired" : "FAILED, fired from too far" : t.Blind ? shot < 0f ? "did not fire (fine without the radar)" : "fired, by the game's own rules" : shot >= 0f ? "ok" : "FAILED, never fired") + ", " + s.ToString("0.0") + " s, rounds " + (gun != null ? had - gun.ammo : 0) + ", helicopter " + (heli == null ? "gone" : heli.health.ToString("0") + " of " + heli.maxHealth.ToString("0") + (heli.dead ? ", shot down" : "")));
            ai.ReleaseDefaultMovementOverride(); if (!him.dead) him.KillSilently(); if (!pilot.dead) pilot.KillSilently(); if (heli != null) Remove(heli); if (v != null) Remove(v); yield return new WaitForSeconds(1f);
        }
    }
    // Everything between what he looks at and where the guns point, all as directions seen from the place itself (x right, y up, z ahead at the start): one of these is the first that is wrong.
    static string Aims(AiActorController ai, Vehicle v, MountedStabilizedTurret w, Actor pilot, Vehicle heli, Quaternion look)
    {
        var back = Quaternion.Inverse(look); Func<Vector3, string> way = x => (back * x.normalized).ToString("F2"); Func<string, object> f = n => { var x = AccessTools.Field(typeof(AiActorController), n); return x != null ? x.GetValue(ai) : null; }; var tip = w.pitchTransform; var from = tip.position; string lead; try { lead = ((Vector3)AccessTools.Method(typeof(AiActorController), "WeaponLead").Invoke(ai, null)).ToString("F1"); } catch (Exception e) { lead = (e.InnerException ?? e).GetType().Name; }
        return "    helicopter " + way(heli.transform.position - from) + ", pilot's body " + way(pilot.CenterPosition() - from) + " at " + Vector3.Distance(from, pilot.CenterPosition()).ToString("0") + " m, moves " + pilot.Velocity().ToString("F1") + ", lead " + lead
            + "\n    wants to look " + way((Vector3)f("targetLookDirection")) + ", looks " + way(ai.FacingDirection()) + ", guns point " + way(tip.forward) + ", muzzle " + way(w.CurrentMuzzle().forward) + ", ring ahead " + way(w.bearingTransform.forward) + ", ring up " + way(w.bearingTransform.up) + ", vehicle ahead " + way(v.transform.forward) + ", vehicle up " + way(v.transform.up) + ", at " + (back * (v.transform.position - heli.transform.position)).ToString("F0")
            + "\n    ring " + w.bearingTransform.localEulerAngles.ToString("F0") + ", guns " + tip.localEulerAngles.ToString("F0") + ", limits " + w.clampY.min + " to " + w.clampY.max + ", turns " + w.maxTurnSpeed + " a second, its man is him " + (w.user == ai.actor) + ", works " + w.isActiveAndEnabled + ", he thinks " + ai.isActiveAndEnabled + ", alert " + ai.IsAlert() + ", his weapon is it " + (ai.actor.activeWeapon == w) + ", looks at something else " + ((Transform)f("overrideLookTarget") != null) + ", menu open " + IngameMenuUi.IsOpen() + ", paused " + GameManager.IsPaused();
    }
    // You at the M163, a helicopter that flies across at 30 m/s, 250 m away: the gun is turned so that the sight's mark stays on it, two seconds to settle, then three of fire. Most shells should burst at it.
    IEnumerator Follow(string id, MountedStabilizedTurret w, GameObject prefab, Camera o, Vehicle tank, Vector3 at, Quaternion look)
    {
        var heli = Instantiate(prefab, at + look * new Vector3(-90f, 70f, 240f), look * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>(); heli.gameObject.SetActive(true); var body = heli.GetComponent<Rigidbody>(); body.useGravity = false; var sights = AccessTools.TypeByName("RavenfieldController.VehicleSights"); var facts = AccessTools.Field(sights, "g").GetValue(null); var lead = AccessTools.Field(facts.GetType(), "Lead"); var range = AccessTools.Field(facts.GetType(), "Range");
        yield return null; float had = heli.health; int rounds = w.ammo; bool shown = false; aim = true; Vector2 l = Vector2.zero;
        for (float t = 0f; t < 5f && heli != null && !heli.dead; t += Time.deltaTime)
        {
            body.velocity = look * Vector3.right * 30f; body.angularVelocity = Vector3.zero; l = (Vector2)lead.GetValue(facts); var from = w.CurrentMuzzle().position; var to = heli.transform.position; float far = Vector3.Distance(from, to); var c = LocalPlayer.controller.GetActiveCamera().transform;
            TurnTo(w, from, to - (c.right * l.x + c.up * l.y) * .001f * far, 0f); fire = t > 2f; if (t > 2.3f && !shown) { shown = true; W("  the mark " + l.ToString("F1") + " thousandths beside the barrels, range " + range.GetValue(facts) + " m, really " + far.ToString("0")); yield return Shot(id + "-l2-following"); } yield return null;
        }
        fire = aim = false; W("followed with the mark: " + (rounds - w.ammo) + " rounds, helicopter " + (heli == null ? "gone" : had.ToString("0") + " to " + heli.health.ToString("0") + (heli.dead ? ", shot down" : "")) + (heli != null && heli.health >= had ? "  FAILED, nothing hit it" : "")); if (heli != null) Remove(heli); yield return new WaitForSeconds(1f);
    }
    // Soldiers for its seats, all of one side: the car belongs to whoever gets in first. There are few about and the shots use them up, so the fallen ones come back beside it.
    List<Actor> crew; void Free() { if (crew != null) foreach (var x in crew) if (x != null && x.controller is AiActorController) ((AiActorController)x.controller).ReleaseDefaultMovementOverride(); crew = null; }
    // In the game everybody has a squad, and its search for targets and choice of weapons throw for who hasn't. Some of ours lose theirs when they get out or die and come back, so a boat's run looks again twice a second.
    static void Squaded(Actor x) { var ai = x.controller as AiActorController; if (ai != null && ai.squad == null) new Squad(new List<Actor> { x }, null, null, null, 0f) { allowRequestNewOrders = false, autoAssignNewOrders = false, allowAutoLeaveVehicle = false }; }
    int lone; void Squads() { foreach (var x in ActorManager.instance.actors) if (x != null && !x.dead && x.aiControlled && x.controller is AiActorController && ((AiActorController)x.controller).squad == null) { lone++; Squaded(x); } }
    // Where the rounds of the gun you sit at go, against the middle of what you see while aiming: a short burst, every round followed until 100 m ahead or as far as it gets.
    IEnumerator Lands(Seat seat, string name)
    {
        var gun = seat.weapons[0]; var old = new HashSet<Projectile>(FindObjectsOfType<Projectile>()); var from = new Dictionary<Projectile, KeyValuePair<Vector3, Quaternion>>(); var last = new Dictionary<Projectile, Vector3>(); var done = new List<Vector3>(); aim = fire = true; float start = Time.time; Camera eye = LocalPlayer.controller.GetActiveCamera();
        while (Time.time - start < 2.5f)
        {
            if (Time.time - start > .5f) fire = false; yield return new WaitForEndOfFrame(); eye = LocalPlayer.controller.GetActiveCamera(); if (eye == null) break;
            foreach (var p in FindObjectsOfType<Projectile>())
            {
                if (old.Contains(p) || p.sourceWeapon != gun) continue; if (!from.ContainsKey(p)) from[p] = new KeyValuePair<Vector3, Quaternion>(eye.transform.position, eye.transform.rotation); var at = Quaternion.Inverse(from[p].Value) * (p.transform.position - from[p].Key); Vector3 was;
                if (at.z >= 100f) { if (last.TryGetValue(p, out was) && at.z > was.z) at = Vector3.Lerp(was, at, (100f - was.z) / (at.z - was.z)); done.Add(at); old.Add(p); last.Remove(p); } else last[p] = at;
            }
        }
        fire = false; int far = done.Count; done.AddRange(last.Values.Where(x => x.z > 30f)); if (done.Count == 0) { W(name + ", " + gun.name + ": no round seen past 30 m (" + from.Count + " seen)"); yield break; }
        Func<Func<Vector3, float>, string> mean = g => done.Average(g).ToString("0.00"); W(name + ", " + gun.name + ": " + done.Count + " rounds, " + far + " of them followed to 100 m, on average " + mean(x => x.x) + " m right and " + mean(x => x.y) + " m up from the middle of the view at " + mean(x => x.z) + " m, spread " + (done.Max(x => x.x) - done.Min(x => x.x)).ToString("0.0") + " by " + (done.Max(x => x.y) - done.Min(x => x.y)).ToString("0.0") + " m; rounds leave " + seat.transform.root.InverseTransformPoint(gun.configuration.muzzles[0].position).ToString("F2") + ", eye " + seat.transform.root.InverseTransformPoint(eye.transform.position).ToString("F2"));
    }
    IEnumerator Crew(Vehicle car, Vector3? beside = null, int? of = null)      // beside: where they come back, for one that hangs in the air; of: which side, yours if you want to get in too
    {
        Free(); int need = car.seats.Count; var me = LocalPlayer.actor; var all = ActorManager.instance.actors.Where(x => x != null && x != me && x.aiControlled && x.controller is AiActorController).ToList(); Func<Actor, bool> fit = x => !x.dead && !x.IsSeated() && (!x.fallenOver || WaterLevel.IsInWater(x.CenterPosition()));      // who swims counts as fallen over, and a boat's crew comes back in the water: the game lets him get in, and so do we
        Func<string> count = () => all.Count + " soldiers, " + all.Count(x => x.dead) + " dead, " + all.Count(x => !x.dead && x.IsSeated()) + " in something, " + all.Count(x => !x.dead && x.fallenOver) + " lying";
        var said = count(); var side = all.GroupBy(x => x.team).OrderByDescending(x => x.Count()).Select(x => x.ToList()).FirstOrDefault() ?? new List<Actor>(); int team = of ?? (side.Count > 0 ? side[0].team : me.team); if (of != null) side = all.Where(x => x.team == team).ToList(); while (side.Count < need + 2 && side.Count < 40) { var x = ActorManager.instance.CreateAIActor(team); if (x == null) break; side.Add(x); all.Add(x); }
        int back = 0; foreach (var x in side) { if (side.Count(fit) >= need) break; if (!x.dead) continue; try { x.SpawnAt((beside ?? car.transform.position) + car.transform.rotation * new Vector3(-6f - back % 4, .5f, -8f - back / 4), car.transform.rotation); back++; } catch (Exception e) { W("  a soldier didn't come back: " + e.Message); } }
        if (back > 0) yield return new WaitForSeconds(.5f); crew = side.Where(fit).Take(need).ToList(); foreach (var x in crew) { var ai = (AiActorController)x.controller; Squaded(x);
            ai.CancelPath(true); ai.OverrideDefaultMovement(); } W("  crew: " + crew.Count + " of " + need + " (" + said + "; " + back + " came back)");
    }
    // The vehicle list and the workbench (GUNLAB=screens-vehicles), in the main menu and without a match, at three shapes of window.
    IEnumerator Screens()
    {
        Type list = AccessTools.TypeByName("RavenfieldController.VehicleListScreen"), bench = AccessTools.TypeByName("RavenfieldController.VehicleBenchScreen"); object l = AccessTools.Field(list, "Instance").GetValue(null), b = AccessTools.Field(bench, "Instance").GetValue(null);
        Action<string> look = id => AccessTools.Method(list, "TourState").Invoke(l, new object[] { id }); Action<string, string> work = (state, with) => AccessTools.Method(bench, "TourState").Invoke(b, new object[] { state, with }); Action<object> shut = s => AccessTools.Method(s.GetType(), "Close").Invoke(s, null);
        foreach (var size in new[] { new[] { 1920, 1080 }, new[] { 1680, 1050 }, new[] { 2560, 1080 } })
        {
            Screen.SetResolution(size[0], size[1], false); yield return new WaitForSecondsRealtime(1.5f); string n = "screen-" + size[0] + "x" + size[1]; W(n + ": really " + Screen.width + "x" + Screen.height);
            AccessTools.Method(list, "Show").Invoke(null, new object[] { null, null }); foreach (var id in size[1] == 1080 && size[0] == 1920 ? new[] { "humvee", "lmtv", "abrams" } : new[] { "humvee" }) { look(id); yield return new WaitForSecondsRealtime(1.2f); yield return Shot(n + "-list-" + id); }
            foreach (var t in new[] { new[] { "humvee", "parts", null }, new[] { "humvee", "roof", null }, new[] { "humvee", "paint", null }, new[] { "humvee", "builds", "humvee:roof=tow;cover=open" }, new[] { "lmtv", "bed", "lmtv:bed=gun" }, new[] { "lmtv", "parts", "lmtv:bed=gun" }, new[] { "snocat", "paint", "snocat:paint=snow" }, new[] { "snocat", "paint", "snocat:paint=orange" } })
            {
                if (size[0] != 1920 && t[1] != "parts") continue; look(t[0]); yield return null; AccessTools.Method(bench, "Show").Invoke(null, new object[] { t[0], (Action<bool>)(ok => { }) }); yield return null; work(t[1], t[2]); yield return new WaitForSecondsRealtime(1.4f); yield return Shot(n + "-bench-" + t[0] + "-" + t[1]); shut(b); yield return new WaitForSecondsRealtime(.3f);
            }
            shut(l); yield return new WaitForSecondsRealtime(.3f);
        }
        Screen.SetResolution(1920, 1080, false); yield return new WaitForSecondsRealtime(1f);
    }
    // One build of a vehicle (GUNLAB=kit-humvee:roof=tow;cover=open): from four sides, every place with you in it and its gun fired, a drive, then full of soldiers.
    IEnumerator Kitted(string build, Vector3 from, int nr)
    {
        string id = build.Split(':')[0], n = "kit" + nr + "-" + id; quiet = true; aim = fire = prone = false; W("--- kit " + nr + " " + build); var kinds = AccessTools.TypeByName("RavenfieldController.OwnVehicles"); var prefab = Ask(kinds, build); if (prefab == null) { W("NO PREFAB"); yield break; }
        new Harmony("nick.gunlab.kit" + nr).Patch(AccessTools.Method(typeof(FpsActorController), "CarInput"), postfix: new HarmonyMethod(typeof(GunLab), "CarInputIs")); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } Park(from); var look = facing; var at = stand; float big = id == "lmtv" ? 1.55f : 1f;
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 45f; o.depth = 50f; o.nearClipPlane = .05f; o.enabled = false;
        var car = Instantiate(prefab, at + Vector3.up, look).GetComponent<Vehicle>(); car.gameObject.SetActive(true); W("health " + car.health + ", " + car.seats.Count + " places, guns " + string.Join(" ", car.seats.Select(s => s.weapons == null || s.weapons.Length == 0 ? "-" : s.weapons[0].name).ToArray()));
        me.SpawnAt(at + look * new Vector3(-6f, .3f, -7f), look, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AK") }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } yield return new WaitForSeconds(2f);
        Func<Vector3, Vector3, string, IEnumerator> side = (p, to, s) => Side(o, car.transform.TransformPoint(p * big), car.transform.TransformPoint(to), n + s); W("stands tipped " + Vector3.Angle(car.transform.up, Vector3.up).ToString("0.0") + " degrees");
        yield return side(new Vector3(-4f, 1.8f, 5f), Vector3.zero, "-a-front"); yield return side(new Vector3(4.2f, 2.4f, -4.8f), Vector3.zero, "-b-back"); yield return side(new Vector3(-5.5f, 1f, 0f), Vector3.zero, "-c-side");
        for (int i = 0; i < car.seats.Count; i++)
        {
            bool sits = me.EnterSeat(car.seats[i], false); yield return new WaitForSeconds(1f); yield return Shot(n + "-d-seat" + i); var g = car.seats[i].activeWeapon; if (!sits) W("seat " + i + ": NOT POSSIBLE"); if (g == null) continue;
            aim = true; yield return new WaitForSeconds(.7f); yield return Shot(n + "-e-aim" + i); int had = g.ammo; fire = true; yield return new WaitForSeconds(.6f); fire = false; yield return Shot(n + "-f-fire" + i); aim = false; W("seat " + i + " " + g.name + ": " + (had - g.ammo) + " rounds of " + had); yield return new WaitForSeconds(.5f);
            yield return side(new Vector3(i % 2 == 0 ? 3.4f : -3.4f, 2.6f, -2.6f), new Vector3(0f, 1f, 0f), "-g-at-gun" + i);
        }
        me.EnterSeat(car.seats[0], false); driving = true; stick = new Vector2(0f, 1f); var a = car.transform.position; yield return new WaitForSeconds(4f); W("four seconds ahead: " + Vector3.Distance(a, car.transform.position).ToString("0.0") + " m, " + (car.Velocity().magnitude * 3.6f).ToString("0") + " km/h, tipped " + Vector3.Angle(car.transform.up, Vector3.up).ToString("0")); driving = false; stick = Vector2.zero; me.LeaveSeat(false); yield return new WaitForSeconds(.5f); Remove(car); yield return new WaitForSeconds(.5f);
        car = Instantiate(prefab, at + Vector3.up, look).GetComponent<Vehicle>(); car.gameObject.SetActive(true); yield return new WaitForSeconds(1.5f); yield return Crew(car); for (int i = 0; i < car.seats.Count && crew != null && i < crew.Count; i++) crew[i].EnterSeat(car.seats[i], false); yield return new WaitForSeconds(1.5f); yield return side(new Vector3(-4f, 2.4f, 4f), new Vector3(0f, .6f, 0f), "-h-crew-front"); yield return side(new Vector3(3.6f, 3f, -4f), new Vector3(0f, .6f, 0f), "-i-crew-back");
        foreach (var s in car.seats) if (s.IsOccupied()) s.occupant.LeaveSeat(false); yield return new WaitForSeconds(.3f); Free(); Remove(car); Destroy(o.gameObject); yield return new WaitForSeconds(.5f);
    }
    // One of our own cars (GUNLAB=vehicle-humvee): every place in it, a drive, then a fresh one for every part with soldiers in it.
    // The two-part carrier: how far it bends on a circle, whether it comes straight again, and whether it folds up going back. Less than 36 degrees everywhere, near 0 after the straight parts.
    IEnumerator Bends(Vehicle car, Func<Vector3, Vector3, string, IEnumerator> side, string id)
    {
        var rear = car.transform.Find("Reloaded body/Reloaded rear part"); if (rear == null) { W("NO REAR PART"); yield break; } Func<string> bent = () => "bent " + (-Mathf.DeltaAngle(0f, rear.localEulerAngles.y)).ToString("0.0") + ", tipped " + (-Mathf.DeltaAngle(0f, rear.localEulerAngles.x)).ToString("0.0") + ", leaning " + Mathf.DeltaAngle(0f, rear.localEulerAngles.z).ToString("0.0") + " degrees, " + (car.Velocity().magnitude * 3.6f).ToString("0") + " km/h, turning " + (car.rigidbody.angularVelocity.y * Mathf.Rad2Deg).ToString("0") + " degrees a second";
        foreach (var x in new[] { new { N = "circle to the right", S = new Vector2(1f, 1f), T = 6 }, new { N = "straight on", S = new Vector2(0f, 1f), T = 4 }, new { N = "straight back", S = new Vector2(0f, -1f), T = 5 }, new { N = "back to the left", S = new Vector2(-1f, -1f), T = 5 } })
        {
            stick = x.S; for (int k = 0; k < x.T; k++) { yield return new WaitForSeconds(1f); W("  " + x.N + " " + (k + 1) + " s: " + bent()); } yield return side(new Vector3(-5f, 4f, 3f), new Vector3(0f, 0f, -3.5f), "-g-" + x.N.Replace(' ', '-'));
        }
        stick = Vector2.zero; yield return new WaitForSeconds(2f); var was = rear.localRotation; var at = car.transform.position; yield return new WaitForSeconds(3f); W("  at rest for 3 s: the rear part moved " + Quaternion.Angle(was, rear.localRotation).ToString("0.00") + " degrees, the car " + Vector3.Distance(at, car.transform.position).ToString("0.000") + " m, asleep " + car.rigidbody.IsSleeping() + ", springs on the ground " + AccessTools.Method(typeof(ArcadeCar), "GetGroundedWheelsCount").Invoke(car, null));
    }
    IEnumerator Car(string id, Vector3 from)
    {
        bool bike = id == "dirtbike", moto = id == "uralmoto", sled = id == "titan" || id == "a1" || bike || moto, river = id == "socr", boat = id == "bl680" || river; float under = river ? .61f : boat ? .41f : sled ? .85f : .734f;
        quiet = true; aim = fire = prone = false; W("--- car " + id); lone = 0; if (boat) InvokeRepeating("Squads", .5f, .5f); new Harmony("nick.gunlab.car").Patch(AccessTools.Method(typeof(FpsActorController), "CarInput"), postfix: new HarmonyMethod(typeof(GunLab), "CarInputIs")); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; bool lmtv = id == "lmtv", grad = id == "grad", ural = id == "ural" || grad, truck = lmtv || ural; bool eight = id == "stryker" || id == "btr80"; bool snocat = id == "snocat", vityaz = id == "vityaz"; float big = vityaz ? 2.4f : truck || eight || river || snocat ? 1.55f : 1f;
        var kinds = AccessTools.TypeByName("RavenfieldController.OwnVehicles"); var parts = AccessTools.TypeByName("RavenfieldController.OwnCar"); var line = AccessTools.Property(AccessTools.TypeByName("RavenfieldController.OwnParts"), "Line"); var prefab = (GameObject)AccessTools.Method(kinds, "Prefab").Invoke(null, new[] { AccessTools.Method(AccessTools.TypeByName("RavenfieldController.VehicleSpec"), "Of").Invoke(null, new object[] { id }) }); if (prefab == null) { W("NO PREFAB"); yield break; }
        if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } if (!boat) Park(from); else if (!Afloat(from)) { W("no water here to put a boat on: run it on a map with a lake"); yield break; } var look = facing; var at = stand;
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 45f; o.depth = 50f; o.nearClipPlane = .05f; o.enabled = false;
        Func<Vehicle> fresh = () => { var x = Instantiate(prefab, at + Vector3.up * 1f, look).GetComponent<Vehicle>(); x.gameObject.SetActive(true); return x; }; var car = fresh(); bool armed = car.seats.Count > 1 && car.seats[1].weapons.Length > 0; Vehicle lender = null;
        me.SpawnAt(at + look * new Vector3(-6f, .3f, -7f), look, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AK") }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } yield return new WaitForSeconds(2.5f); var rifle = me.activeWeapon != null ? me.activeWeapon : me.weapons.FirstOrDefault(x => x != null); if (rifle == null) { W("no rifle to shoot with"); yield break; }      // a swimmer has put his away
        Func<Vector3, Vector3, string, IEnumerator> side = (p, to, n) => Side(o, car.transform.TransformPoint(p * big), car.transform.TransformPoint(to), id + n);      // trucks from farther away
        RaycastHit under_; W("stands " + (Physics.Raycast(car.transform.position + Vector3.up * 3f, Vector3.down, out under_, 20f, 1) ? (car.transform.position.y - under_.point.y).ToString("0.00") : "?") + " m above the ground (0.73 is right), tipped " + Vector3.Angle(car.transform.up, under_.normal).ToString("0.0") + " degrees, health " + car.health + ", seats " + car.seats.Count + ", wheels " + car.wheels.Count + ", weight at " + car.rigidbody.centerOfMass.ToString("0.00"));
        yield return side(new Vector3(-4f, 1.5f, 5f), Vector3.zero, "-a-front"); yield return side(new Vector3(4.2f, 1.7f, -4.8f), Vector3.zero, "-b-back"); yield return side(new Vector3(-2.6f, .1f, 2.6f), new Vector3(0f, -.4f, .6f), "-c-wheels"); yield return side(new Vector3(-20f, 4f, 45f), Vector3.zero, "-d-50m");
        foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && !r.name.StartsWith("Reloaded")) { var f = r.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) W("  LEFT OF THE GAME'S: " + r.name); }
        for (int i = 0; i < car.seats.Count; i++) { W("player in seat " + i + ": " + me.EnterSeat(car.seats[i], false)); yield return new WaitForSeconds(1.2f); yield return Shot(id + "-e-seat" + i); if (armed && (i == 1 || river && car.seats[i].weapons.Length > 0)) { aim = true; yield return new WaitForSeconds(.8f); yield return Shot(id + "-e-gun-aim" + (i == 1 ? "" : i.ToString())); fire = true; yield return new WaitForSeconds(.5f); yield return Shot(id + "-e-gun-fire" + (i == 1 ? "" : i.ToString())); if (boat) { fire = false; yield return new WaitForSeconds(.5f); yield return Lands(car.seats[i], "  seat " + i); } aim = fire = false; W("health after firing over its own hood: " + car.health); } me.LeaveSeat(false); yield return new WaitForSeconds(.5f); }
        me.EnterSeat(car.seats[0], false); driving = true; stick = new Vector2(0f, 1f); var a = car.transform.position; yield return new WaitForSeconds(4f); W("four seconds ahead: " + Vector3.Distance(a, car.transform.position).ToString("0.0") + " m, " + (car.Velocity().magnitude * 3.6f).ToString("0") + " km/h"); yield return side(new Vector3(-4f, 1f, 3f), Vector3.zero, "-f-driving"); if (sled) { var third = AccessTools.Field(typeof(FpsActorController), "vehicleThirdPersonCamera"); third.SetValue(ctrl, true); ctrl.ThirdPersonCamera(); yield return new WaitForSeconds(.3f); yield return side(new Vector3(-3f, 1.2f, 2.2f), new Vector3(0f, .4f, 0f), "-f-third-person"); third.SetValue(ctrl, false); ctrl.FirstPersonCamera(); yield return new WaitForSeconds(.3f); yield return Shot(id + "-f-driver"); } if (boat) { float top = 0f; for (int k = 0; k < 4; k++) { yield return new WaitForSeconds(2f); top = Mathf.Max(top, car.Velocity().magnitude * 3.6f); } W("at speed: " + top.ToString("0") + " km/h, bow up " + (-Mathf.DeltaAngle(0f, car.transform.eulerAngles.x)).ToString("0.0") + " degrees"); yield return Shot(id + "-f-helm"); } stick = new Vector2(1f, 1f); var b = car.transform.forward; for (int k = 0; k < 3; k++) { yield return new WaitForSeconds(.5f); if (truck) W("  " + (k * .5f + .5f).ToString("0.0") + " s: " + (car.Velocity().magnitude * 3.6f).ToString("0") + " km/h, turned " + Vector3.Angle(b, car.transform.forward).ToString("0") + ", turning " + (car.rigidbody.angularVelocity.y * Mathf.Rad2Deg).ToString("0") + " degrees a second, wheels on the ground " + AccessTools.Method(typeof(ArcadeCar), "GetGroundedWheelsCount").Invoke(car, null) + ", " + line.GetValue(car.GetComponent(parts), null)); } W("turned " + Vector3.Angle(b, car.transform.forward).ToString("0") + " degrees in 1.5 s, leans " + Vector3.Angle(car.transform.up, Vector3.up).ToString("0") + (car.transform.right.y < 0f ? " into the turn" : " out of the turn")); yield return side(new Vector3(-3f, .6f, 4f), Vector3.zero, "-g-turning"); if (vityaz) yield return Bends(car, side, id); stick = Vector2.zero; driving = false; me.LeaveSeat(false); yield return new WaitForSeconds(.5f); Remove(car); yield return null;
        if (truck)      // the same turn the other way after only two seconds, on ground it has just stood on: is it the truck or the place?
        {
            car = fresh(); yield return new WaitForSeconds(1.5f); me.EnterSeat(car.seats[0], false); driving = true; stick = new Vector2(0f, 1f); yield return new WaitForSeconds(2f); var c = car.transform.forward; stick = new Vector2(-1f, 1f); yield return new WaitForSeconds(1.5f); W("once more, to the left after two seconds: turned " + Vector3.Angle(c, car.transform.forward).ToString("0") + " degrees in 1.5 s (83 for the Ural in .546)"); stick = Vector2.zero; driving = false; me.LeaveSeat(false); yield return new WaitForSeconds(.5f); Remove(car); yield return null;
        }
        // rounds at a fresh one that is full of soldiers: a rifle, its own machine gun (a car without one: the M2 jeep's)
        var spawn = AccessTools.Method(typeof(Weapon), "SpawnProjectile"); bool uaz = id == "uaz", willys = id.StartsWith("jeep"); float x0 = truck ? .8f : willys ? .62f : uaz ? .73f : .91f, z0 = lmtv ? 1.95f : ural ? 2.112f : willys ? 1.016f : uaz ? 1.19f : 1.65f, seatX = lmtv ? .69f : ural ? .56f : willys ? .345f : uaz ? .38f : .69f, seatZ = lmtv ? 1.83f : ural ? .93f : willys ? -.2f : uaz ? 0f : .09f, glassY = lmtv ? 2.3f : ural ? 2.2f : willys ? 1.45f : 1.5f, gunnerZ = willys ? -1.07f : uaz ? -1.15f : -.5f, doorY = truck ? 1.85f : 1.1f, windowY = truck ? 2.25f : 1.45f, engineY = truck ? 1.35f : .9f;
        var fuel = lmtv ? Try("fuel", 9f, .9f, .7f, 0f, .9f, .7f, 15, true) : ural ? Try("fuel", -9f, .95f, -.1f, 0f, .95f, -.1f, 15, true) : uaz || willys ? Try("fuel", -9f, uaz ? .65f : .58f, seatZ, 0f, uaz ? .65f : .58f, seatZ, 15, true) : Try("fuel", 0f, .8f, -12f, 0f, .8f, -2f, 3, false);
        var tests = new[] { Try("wheel", -9f, .6f, z0, -x0, .4f, z0, 12, true), Try("wheel-50", -9f, .6f, z0, -x0, .4f, z0, 5, false), Try("windshield", -seatX, glassY + .05f, 14f, -seatX, glassY, .5f, 2, true), Try("door", -9f, doorY, seatZ, 0f, doorY, seatZ, 2, true), Try("door-50", -9f, doorY, seatZ, 0f, doorY, seatZ, 2, false), Try("window", -9f, windowY, seatZ + .1f, 0f, windowY, seatZ + .1f, 2, true), Try("engine", 0f, engineY, 15f, 0f, engineY, 1f, 16, true), Try("engine-fire", 0f, engineY, 15f, 0f, engineY, 1f, 8, false), fuel, Try("gunner", 8f, willys ? 2.5f : 2.9f, gunnerZ, 0f, willys ? 1.95f : 2.35f, gunnerZ, 2, true), Try("wreck", 0f, 1.1f, -14f, 0f, 1f, 0f, 20, false) };
        if (truck && !grad) tests = tests.Concat(new[] { Try("bench", -9f, 2.35f, lmtv ? -.565f : -1.355f, 0f, 2.35f, lmtv ? -.565f : -1.355f, 2, true) }).ToArray();      // through the canvas or between the boards at the second man on the left
        // The rocket truck: a salvo, then a .50 into its rockets, which ends it. Its own weapon is not one to try the others with.
        if (grad) { armed = false; yield return Rockets(fresh, side, c => car = c, id); tests = tests.Concat(new[] { Try("rockets", -9f, 2.4f, -2f, 0f, 2.4f, -2f, 8, true), Try("rockets-50", -9f, 2.4f, -2f, 0f, 2.4f, -2f, 8, false) }).ToArray(); }
        // The eight-wheelers: the Stryker stops everything but at its wheels and the fuel outside, and from behind while the ramp is down; the BTR-80 stops a rifle, not a .50.
        if (id == "stryker") tests = new[] { Try("wheel", -9f, .6f, 1.96f, -1.14f, .5f, 1.96f, 16, true), Try("wheel-50", -9f, .6f, -1.96f, -1.14f, .5f, -1.96f, 4, false), Try("front-50", 0f, 1.5f, 15f, 0f, 1.6f, 0f, 6, false), Try("side-50", -9f, 1.6f, -1.46f, 0f, 1.6f, -1.46f, 6, false), Try("back-50", 0f, 1.5f, -14f, -.7f, 1.6f, -2f, 6, false), Try("fuel", -9f, 1f, -2.9f, 0f, 1f, -2.9f, 3, false), Try("fuel-rifle", -9f, 1f, -2.9f, 0f, 1f, -2.9f, 12, true) };
        if (id == "btr80") tests = new[] { Try("wheel", -9f, .6f, 2.2f, -1.2f, .5f, 2.2f, 16, true), Try("wheel-50", -9f, .6f, -2.2f, -1.2f, .5f, -2.2f, 4, false), Try("windshield", -.47f, 1.8f, 14f, -.47f, 1.68f, 2.13f, 2, true), Try("front-50", 0f, 1.35f, 15f, 0f, 1.35f, 0f, 6, false), Try("side", -9f, 1.45f, -.22f, 0f, 1.45f, -.22f, 4, true), Try("side-50", -9f, 1.45f, -.22f, 0f, 1.45f, -.22f, 2, false), Try("engine", -9f, 1.2f, -2.45f, 0f, 1.2f, -2.45f, 4, false), Try("fuel", -9f, 1.6f, -3.1f, 0f, 1.6f, -3.1f, 3, false), Try("turret-50", 8f, 2.1f, .9f, 0f, 1.95f, .9f, 2, false) };
        // The snowmobiles: a ski, the track, the engine and the fuel tank from the left, the glass and the two on it.
        if (sled) { float seat = id == "a1" ? -.3f : -.03f, rear = id == "a1" ? -.72f : -.37f, low = id == "a1" ? .15f : .2f, tankZ = id == "a1" ? .2f : .4f, tankY = id == "a1" ? .6f : .75f, engineZ = id == "a1" ? .8f : .88f; tests = new[] { Try("wheel", -9f, .6f, 1f, -.48f, low, 1f, 6, true), Try("track", -9f, .6f, -.8f, 0f, low, -.8f, 16, true), Try("engine", -9f, .8f, engineZ, 0f, .55f, engineZ, 20, true), Try("fuel", -5f, 3.4f, 8f, 0f, tankY + .05f, tankZ, 11, true), Try("windshield", 0f, 1.5f, 14f, 0f, 1.1f, .7f, 2, true), Try("driver", -9f, 1.3f, seat, 0f, 1.15f, seat, 3, true), Try("passenger", -9f, 1.3f, rear, 0f, 1.2f, rear, 3, true) }; }      // the tank from ahead and above, over the hood: from the side a leg is in front of it
        // The motorcycle: a wheel, the engine, the tank and the two on it from the left; before that a ride of its own.
        if (bike) { yield return Ride(fresh, side, id); tests = new[] { Try("wheel", -9f, .6f, .85f, 0f, .4f, .85f, 8, true), Try("wheel-rear", -9f, .6f, -.85f, 0f, .4f, -.85f, 8, true), Try("engine", -9f, .8f, 0f, 0f, .6f, 0f, 20, true), Try("fuel", -5f, 3.4f, 6f, 0f, 1.02f, .15f, 11, true), Try("driver", -9f, 1.4f, -.24f, 0f, 1.3f, -.24f, 3, true), Try("passenger", -9f, 1.4f, -.62f, 0f, 1.3f, -.62f, 3, true) }; }
        // The one with the sidecar: its front and its sidecar's wheel (the second leaves it driving), engine, tank and the two on it from the left, the gunner from the right, its end.
        if (moto) tests = new[] { Try("wheel", -9f, .6f, .86f, 0f, .4f, .86f, 9, true), Try("wheel-side", 9f, .6f, -.58f, 1.12f, .4f, -.58f, 9, true), Try("engine", -9f, .7f, .1f, 0f, .42f, .1f, 20, true), Try("fuel", -5f, 3.2f, 6f, 0f, .85f, .2f, 11, true), Try("driver", -9f, 1.3f, -.33f, 0f, 1.2f, -.33f, 3, true), Try("passenger", -9f, 1.3f, -.72f, 0f, 1.2f, -.72f, 3, true), Try("gunner", 9f, 1.4f, -.6f, .55f, 1f, -.6f, 3, true), Try("wreck", 0f, .8f, -14f, 0f, .6f, 0f, 20, false) };
        // The boat: two chambers of its collar, its glass, driver, squad, engine and tank from the left, the gunner, and the end of it. Heights from the keel; the water stands .36 m up.
        if (boat) tests = new[] { Try("wheel", -9f, 1.4f, 1f, -1f, .8f, 1f, 8, true), Try("collar-rear", -9f, 1.4f, -1.5f, -1f, .8f, -1.5f, 8, true), Try("bow", 0f, 1.6f, 15f, 0f, 1f, 3.1f, 8, true), Try("windshield", -.29f, 1.9f, 14f, -.29f, 1.85f, .75f, 2, true), Try("door", -9f, 1.6f, -.47f, -.29f, 1.45f, -.47f, 2, true), Try("squad", -9f, 1.6f, -1.39f, 0f, 1.4f, -1.39f, 2, true), Try("engine", -9f, 1.3f, -2.3f, 0f, .7f, -2.3f, 18, true), Try("fuel", -9f, 1.5f, -.5f, 0f, .36f, -.5f, 12, true), Try("gunner", 8f, 1.9f, 1.31f, 0f, 1.6f, 1.31f, 2, true), Try("wreck", 0f, 1.5f, -14f, 0f, .7f, -2.5f, 24, false) };
        // The river boat: a jet from behind and from the side, the engines behind their armor (a rifle stays outside), the tank, the helmsman and the left gunner in the bow, first through their armor (it stops a rifle: nobody hurt is right) and then past it, its end. The .50 is its own M2.
        if (river) tests = new[] { Try("wheel", -.56f, 1.1f, -15f, -.56f, .56f, -4.75f, 24, true), Try("wheel-50", -9f, 1f, -4.75f, -.56f, .56f, -4.75f, 8, false), Try("engine-rifle", -9f, 1.2f, -2.6f, 0f, .7f, -2.6f, 10, true), Try("engine-50", -9f, 1.2f, -2.6f, 0f, .7f, -2.6f, 8, false), Try("fuel", -9f, 1.5f, -1f, 0f, .4f, -1f, 12, true), Try("door-armor", -9f, 2f, -.1f, .25f, 1.7f, -.1f, 2, true), Try("door", -1f, 5f, -9f, .25f, 1.7f, -.12f, 2, true), Try("gunner-armor", -9f, 2f, 2.06f, -.72f, 1.6f, 2.06f, 2, true), Try("gunner", 6f, 5f, 9f, -.72f, 1.6f, 2.06f, 2, true), Try("wreck", 0f, 1.5f, -14f, 0f, .7f, -2.5f, 40, false) };
        // The Sno-Cat: a track from the side (then it drives on three), one by the .50, two of them (stuck), glass, a door, the driver's window, engine behind the cab, the fuel in the right deck box, the gunner, a rider in the back.
        if (snocat) tests = new[] { Try("wheel", -9f, .6f, 1.9f, -.89f, .3f, 1.9f, 18, true), Try("wheel-50", 9f, .6f, -1.9f, .89f, .3f, -1.9f, 5, false), Try("windshield", -.43f, 2.3f, 14f, -.43f, 2.25f, 2f, 2, true), Try("door", -9f, 1.8f, 1.2f, 0f, 1.8f, 1.2f, 2, true), Try("window", -9f, 2.25f, 1.3f, 0f, 2.25f, 1.25f, 2, true), Try("squad", -9f, 2.35f, .3f, 0f, 2.3f, .3f, 2, true), Try("engine", 0f, 2f, -15f, 0f, 1.8f, -1.6f, 18, true), Try("engine-50", -9f, 2f, -1.6f, 0f, 1.95f, -1.6f, 8, false), Try("fuel", 9f, 1.8f, -1.5f, 0f, 1.6f, -1.5f, 12, true), Try("gunner", 8f, 3.6f, -.6f, 0f, 3.3f, -.6f, 2, true) };
        // The Vityaz, standing straight: a track of each part from the side, glass, a door, the engine behind the cab, the fuel behind that, the gunner, the second man on the rear part's left bench through the sheet metal.
        if (vityaz) tests = new[] { Try("wheel", -9f, .6f, 0f, -.85f, .3f, 0f, 18, true), Try("track-rear", -9f, .6f, -6.63f, -.85f, .3f, -6.63f, 18, true), Try("wheel-50", 9f, .6f, -6.63f, .85f, .3f, -6.63f, 5, false), Try("windshield", -.8f, 2.2f, 14f, -.8f, 2.1f, 2.4f, 2, true), Try("door", -9f, 1.7f, 2.1f, 0f, 1.7f, 2.1f, 2, true), Try("window", -9f, 2.1f, 2.15f, 0f, 2.1f, 2.1f, 2, true), Try("engine", -9f, 1.6f, .3f, 0f, 1.6f, .3f, 18, true), Try("engine-50", -9f, 1.6f, .3f, 0f, 1.6f, .3f, 8, false), Try("fuel", -9f, 1.3f, -1.2f, 0f, 1.3f, -1.2f, 12, true), Try("gunner", 8f, 3.2f, 1.99f, 0f, 2.9f, 1.99f, 2, true), Try("bench", -9f, 1.9f, -6.935f, 0f, 1.9f, -6.935f, 2, true) };
        if (!armed) { var other = Ask(kinds, "jeepgun"); if (other == null) W("no .50 to shoot with"); else { lender = Instantiate(other, at + look * new Vector3(25f, 1f, 0f), look).GetComponent<Vehicle>(); lender.gameObject.SetActive(true); yield return null; } }
        if (!armed) tests = tests.Where(t => t.Name != "gunner" && (t.Rifle || lender != null)).ToArray();
        foreach (var t in tests)
        {
            car = fresh(); yield return new WaitForSeconds(1.5f); var gun = t.Rifle ? rifle : (armed ? car : lender).seats[1].weapons[0]; if (me.IsSeated()) me.LeaveSeat(false); foreach (var x in car.seats) if (x.IsOccupied()) x.occupant.LeaveSeat(false); yield return Crew(car); var men = crew; var got = men.Select((x, i) => x.EnterSeat(car.seats[i], true)).ToList(); yield return new WaitForSeconds(1f); W(t.Name + ": in the car " + string.Join(" ", men.Select((x, i) => i + (got[i] && x.IsSeated() && x.seat == car.seats[i] ? "+" : "-" )).ToArray()) + " of " + car.seats.Count); if (t == tests[0]) { yield return side(new Vector3(-3.5f, 1.8f, 3.2f), new Vector3(0f, .5f, 0f), "-h-soldiers"); yield return side(new Vector3(2.6f, 2.6f, -3f), new Vector3(0f, .8f, -.3f), "-h-soldiers-behind"); W("hands off the grips: " + (armed && !eight && men.Count > 1 ? Hands(men[1], car.seats[1]) : "nobody")); { var roof = car.seats[1].activeWeapon as MountedStabilizedTurret; if (armed && !eight && men.Count > 1 && roof != null && car.seats[1].occupant == men[1] && car.seats[1].handTargetL != null) yield return Loads(id + "-roof", men[1], car.seats[1], roof, o); } }
            float health = car.health; var fx = car.GetComponent(parts);
            for (int i = 0; i < t.Rounds && car != null && !car.dead; i++) { Vector3 p = car.transform.TransformPoint(t.From - Vector3.up * under), q = car.transform.TransformPoint(t.To - Vector3.up * under); if (t.Name.StartsWith("rockets")) { var tip = ((MountedStabilizedTurret)car.seats[1].weapons[0]).pitchTransform; q = tip.TransformPoint(new Vector3(0f, .4f, .8f)); p = q - tip.right * 9f; if (i == 0) W("  launcher at " + Mathf.DeltaAngle(0f, tip.parent.localEulerAngles.y).ToString("0.0") + ", up " + (-Mathf.DeltaAngle(0f, tip.localEulerAngles.x)).ToString("0.0")); } int sits = t.Name.StartsWith("door") || t.Name == "window" || t.Name == "windshield" && !sled || sled && t.Name == "driver" ? 0 : sled && t.Name == "passenger" ? 1 : t.Name.StartsWith("gunner") ? (river ? 2 : 1) : -1; var body_ = sits >= 0 && sits < men.Count ? men[sits].GetComponentsInChildren<Hitbox>().OrderBy(x => x.multiplier).Select(x => x.GetComponent<Collider>()).FirstOrDefault(x => x != null && x.enabled) : null; if (body_ != null) { var to = body_.bounds.center; if (!sled) to.y = q.y; if ((sits == 0 || sled) && t.Name != "windshield") p += Vector3.Project(to - q, car.transform.forward); q = to; } var way = Physics.RaycastAll(p, q - p, 20f, -29755909, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance).ToArray(); bool free = way.Length > 0 && way[0].collider.transform.IsChildOf(car.transform); if (i == 0) W(t.Name + ": on the way " + (way.Length == 0 ? "nothing" : string.Join(", ", way.Take(8).Select(x => x.collider.name + " " + x.distance.ToString("0.00")).ToArray())) + (free ? "" : "  (NOT THE CAR FIRST: from 3 m instead)")); if (!free) p = q + (p - q).normalized * 3f; var shot = (Projectile)spawn.Invoke(gun, new object[] { (q - p).normalized, p, false }); shot.killCredit = null; yield return new WaitForSeconds(.25f); }
            if (car == null) { W(t.Name + ": gone"); continue; } W(t.Name + ": health " + health.ToString("0") + " to " + car.health.ToString("0") + ", dead " + car.dead + ", burning " + car.burning + ", soldiers dead " + string.Join(" ", men.Select((x, i) => i + (x.dead ? "+" : "-")).ToArray()) + ", tipped " + Vector3.Angle(car.transform.up, Vector3.up).ToString("0.0") + ", says: " + line.GetValue(fx, null));
            if (t.Name.StartsWith("rockets")) { yield return new WaitForSeconds(.3f); yield return side(new Vector3(-12f, 5f, 12f), new Vector3(0f, 3f, 0f), "-i-" + t.Name + "-far"); yield return new WaitForSeconds(6f); if (car != null) W("  six seconds later: dead " + car.dead + ", rockets left " + car.seats[1].weapons[0].ammo); }
            yield return side(new Vector3(-3.6f, 1.4f, 3.8f), Vector3.zero, "-i-" + t.Name); foreach (var x in men) if (x != null && x.IsSeated()) x.LeaveSeat(false);
            if (t.Name == "wheel") { me.EnterSeat(car.seats[0], true); driving = true; stick = new Vector2(0f, 1f); var h0 = car.transform.forward; yield return new WaitForSeconds(3f); W("on three wheels: " + (car.Velocity().magnitude * 3.6f).ToString("0") + " km/h" + (sled ? ", you drive " + (me.seat == car.seats[0]) + ", springs on the ground " + AccessTools.Method(typeof(ArcadeCar), "GetGroundedWheelsCount").Invoke(car, null) + ", tipped " + Vector3.Angle(car.transform.up, Vector3.up).ToString("0") + ", says: " + line.GetValue(fx, null) : "")); if (boat) { yield return new WaitForSeconds(7f); W("seven seconds later: " + (car.Velocity().magnitude * 3.6f).ToString("0") + " km/h (river boat: half of 74), turned by itself " + Vector3.SignedAngle(h0, car.transform.forward, Vector3.up).ToString("0") + " degrees (left is negative)"); } yield return Shot(id + "-j-three-wheels"); stick = Vector2.zero; yield return new WaitForSeconds(boat ? 45f : 28f); driving = false; W((boat ? "45 seconds" : "half a minute") + " later: " + line.GetValue(fx, null) + " (empty = repaired)"); yield return side(new Vector3(-3.6f, 1.4f, 3.8f), Vector3.zero, "-j-repaired"); if (me.IsSeated()) me.LeaveSeat(false); }
            // a boat's end: rifle rounds don't get it there, so the lab finishes it, and sees how it goes down (the game takes 5 to 10 s to let go of it)
            if (boat && t.Name == "wreck" && car != null) { if (!car.dead) car.Die(DamageInfo.Default); float was_ = car.transform.position.y; for (int k = 1; k <= 5 && car != null; k++) { yield return new WaitForSeconds(4f); if (car == null) { W("sinking: gone after " + k * 4 + " s"); break; } W("sinking, " + k * 4 + " s: " + (was_ - car.transform.position.y).ToString("0.0") + " m lower, tipped " + Vector3.Angle(car.transform.up, Vector3.up).ToString("0")); if (k == 1 || k == 3) yield return Side(o, new Vector3(car.transform.position.x - 5f, was_ + 2f, car.transform.position.z + 7f), new Vector3(car.transform.position.x, was_, car.transform.position.z), id + "-k-sinking" + k * 4); } }
            if (t.Name == "fuel") { yield return new WaitForSeconds(4f); yield return side(new Vector3(-3.6f, 1.4f, 3.8f), Vector3.zero, "-j-burning"); }
            if (car != null) Remove(car); yield return null;
        }
        if (boat) { CancelInvoke("Squads"); W("soldiers found without a squad and given one: " + lone); } Free();
        if (lender != null) Remove(lender);
        Destroy(o.gameObject);
    }
    // A motorcycle ridden with both sticks: a turn without and with the lean, a slide, a wheelie, a jump, too much lean without help, and getting on again. What it leans and does is in the log, pictures from outside and from its own camera.
    IEnumerator Ride(Func<Vehicle> fresh, Func<Vector3, Vector3, string, IEnumerator> side, string id)
    {
        var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var riding = AccessTools.TypeByName("RavenfieldController.Riding"); var own = AccessTools.TypeByName("RavenfieldController.OwnBike"); var tries = AccessTools.Field(riding, "Tries"); var help = (BepInEx.Configuration.ConfigEntryBase)AccessTools.Field(riding, "help").GetValue(null); var was = help.BoxedValue; var third = AccessTools.Field(typeof(FpsActorController), "vehicleThirdPersonCamera");
        var bike = fresh(); yield return new WaitForSeconds(1.5f); yield return side(new Vector3(-2.6f, .5f, 2.4f), new Vector3(0f, -.2f, 0f), "-r-parked"); var on = bike.GetComponent(own); var lean = AccessTools.Property(own, "Lean"); var down = AccessTools.Property(own, "Down"); var model = AccessTools.Property(own, "Ride").GetValue(on, null); var tip = AccessTools.Field(model.GetType(), "Tip"); me.EnterSeat(bike.seats[0], true); yield return new WaitForSeconds(.5f); third.SetValue(ctrl, true); ctrl.ThirdPersonCamera(); var h = new float[3]; tries.SetValue(null, h); driving = true;
        Action<string> tell = n => W("ride, " + n + ": " + (bike.Velocity().magnitude * 3.6f).ToString("0") + " km/h, leans " + ((float)lean.GetValue(on, null)).ToString("0") + ", wheel up " + ((float)tip.GetValue(model)).ToString("0") + ", turning " + (bike.rigidbody.angularVelocity.y * Mathf.Rad2Deg).ToString("0") + " degrees a second, slides " + bike.LocalVelocity().x.ToString("0.0") + " m/s, body tipped " + Vector3.Angle(bike.transform.up, Vector3.up).ToString("0") + ", springs on the ground " + AccessTools.Method(typeof(ArcadeCar), "GetGroundedWheelsCount").Invoke(bike, null) + ", you ride " + (me.seat == bike.seats[0]) + ", down " + down.GetValue(on, null));
        stick = new Vector2(0f, 1f); yield return new WaitForSeconds(1f); tell("one second"); yield return new WaitForSeconds(1.5f); tell("ahead"); yield return Shot(id + "-r-behind"); stick = new Vector2(1f, .5f); yield return new WaitForSeconds(1f); tell("steering only"); stick = new Vector2(0f, .6f); yield return new WaitForSeconds(.5f); stick = new Vector2(1f, .5f); h[0] = .6f; yield return new WaitForSeconds(1f); tell("steering and leaning"); yield return Shot(id + "-r-turn"); yield return side(new Vector3(-1.5f, .3f, 4.5f), new Vector3(0f, .1f, 0f), "-r-turn-front"); h[2] = 1f; yield return new WaitForSeconds(.5f); tell("rear brake"); h[2] = h[0] = 0f;
        stick = new Vector2(0f, 1f); yield return new WaitForSeconds(1f); third.SetValue(ctrl, false); ctrl.FirstPersonCamera(); stick = new Vector2(-1f, .6f); h[0] = -.6f; yield return new WaitForSeconds(.9f); yield return Shot(id + "-r-own-eyes"); third.SetValue(ctrl, true); ctrl.ThirdPersonCamera(); h[0] = 0f; stick = new Vector2(0f, -1f); yield return new WaitForSeconds(1.5f); tell("brakes"); stick = new Vector2(0f, 1f); h[1] = -1f; yield return new WaitForSeconds(1.3f); tell("wheelie"); yield return side(new Vector3(-3.5f, .5f, 1f), new Vector3(0f, .3f, 0f), "-r-wheelie"); h[1] = 0f; yield return new WaitForSeconds(.5f);
        bike.rigidbody.velocity += Vector3.up * 7f; h[1] = -.6f; h[0] = .3f; yield return new WaitForSeconds(.5f); tell("in the air"); yield return side(new Vector3(-4f, .3f, 1.5f), Vector3.zero, "-r-air"); h[0] = h[1] = 0f; yield return new WaitForSeconds(1.6f); tell("landed");
        if (me.seat != bike.seats[0]) { yield return new WaitForSeconds(3f); me.EnterSeat(bike.seats[0], true); yield return new WaitForSeconds(1.5f); } help.BoxedValue = Enum.ToObject(was.GetType(), 0); float hp = me.health; stick = new Vector2(0f, 1f); yield return new WaitForSeconds(2f); h[0] = 1f; yield return new WaitForSeconds(1.6f); tell("leaned too far, no help (down is right)"); h[0] = 0f; stick = Vector2.zero; yield return side(new Vector3(-3.5f, 1.2f, 3.5f), Vector3.zero, "-r-fall"); yield return new WaitForSeconds(3f); W("ride, after the fall: health " + hp.ToString("0") + " to " + me.health.ToString("0") + ", dead " + me.dead); yield return side(new Vector3(-2.6f, 1.2f, 2.6f), new Vector3(0f, -.4f, 0f), "-r-lies");
        W("ride, on again: " + me.EnterSeat(bike.seats[0], true)); yield return new WaitForSeconds(1.5f); tell("stood up (not down is right)"); yield return side(new Vector3(-2.6f, .8f, 2.6f), Vector3.zero, "-r-up-again"); help.BoxedValue = was; tries.SetValue(null, null); driving = false; if (me.IsSeated()) me.LeaveSeat(false); third.SetValue(ctrl, false); yield return new WaitForSeconds(.5f); Remove(bike); yield return null;
        // somebody else rides it: he sits on it and doesn't fall off
        bike = fresh(); yield return new WaitForSeconds(1f); yield return Crew(bike); for (int i = 0; i < crew.Count; i++) crew[i].EnterSeat(bike.seats[i], true); yield return new WaitForSeconds(2f); on = bike.GetComponent(own); model = AccessTools.Property(own, "Ride").GetValue(on, null); W("ride, two soldiers on it: seated " + string.Join(" ", crew.Select(x => x.IsSeated() ? "+" : "-").ToArray()) + ", down " + down.GetValue(on, null)); yield return side(new Vector3(-2.4f, .9f, 1.2f), new Vector3(0f, .1f, -.2f), "-r-two"); yield return side(new Vector3(2.4f, .6f, .2f), new Vector3(0f, .1f, -.2f), "-r-two-right"); foreach (var x in crew) if (x != null && x.IsSeated()) x.LeaveSeat(false); Remove(bike); yield return null;
    }
    // Eight rockets at a place 450 m ahead, as the map asks for them: how long it takes to aim, where they come down, what is left in the tubes, and that a second call while it fires is refused.
    IEnumerator Rockets(Func<Vehicle> fresh, Func<Vector3, Vector3, string, IEnumerator> side, Action<Vehicle> now, string id)
    {
        var grads = AccessTools.TypeByName("RavenfieldController.Grads"); var salvo = AccessTools.Method(grads, "Salvo"); var burst = AccessTools.Property(AccessTools.TypeByName("RavenfieldController.OwnVehicles"), "LastExplosion"); var truck = fresh(); now(truck); yield return new WaitForSeconds(1.5f);
        W("salvo without a crew: " + salvo.Invoke(null, new object[] { truck, truck.transform.position + truck.transform.forward * 450f, 8, 15f }) + " (0 is right)"); yield return Crew(truck); var men = crew; for (int i = 0; i < men.Count; i++) men[i].EnterSeat(truck.seats[i], true); yield return new WaitForSeconds(1f);
        W("salvo at 60 m: " + salvo.Invoke(null, new object[] { truck, truck.transform.position + truck.transform.forward * 60f, 8, 15f }) + " (0 is right)"); var to = truck.transform.position + Quaternion.Euler(0f, 20f, 0f) * truck.transform.forward * 450f; RaycastHit hit; if (Physics.Raycast(new Vector3(to.x, 900f, to.z), Vector3.down, out hit, 1500f, 1)) to = hit.point;
        var w = truck.seats[1].weapons[0]; float start = Time.time, first = 0f; int had = w.ammo; W("salvo at 450 m: " + salvo.Invoke(null, new object[] { truck, to, 8, 15f }) + " (8 is right), again at once: " + salvo.Invoke(null, new object[] { truck, to, 8, 15f }) + " (0 is right)"); var was = (Vector3)burst.GetValue(null, null); var fell = new List<string>(); bool seen = false;
        while (Time.time - start < 45f && truck != null) { if (first == 0f && w.ammo < had) { first = Time.time - start; yield return side(new Vector3(-7f, 1.5f, 7f), new Vector3(0f, 2f, 0f), "-h-salvo"); } if (!seen && w.ammo <= had - 5) { seen = true; yield return side(new Vector3(9f, 3f, -22f), new Vector3(0f, 9f, 8f), "-h-salvo-behind"); } var b = (Vector3)burst.GetValue(null, null); if (b != was) { was = b; var d = b - to; fell.Add((Time.time - start).ToString("0.0") + " s " + new Vector2(d.x, d.z).magnitude.ToString("0") + " m off"); } yield return null; }
        W("first rocket after " + first.ToString("0.0") + " s, " + had + " to " + w.ammo + " in the tubes, came down: " + string.Join(", ", fell.ToArray()) + "; truck's health " + truck.health.ToString("0") + ", tipped " + Vector3.Angle(truck.transform.up, Vector3.up).ToString("0.0")); yield return side(new Vector3(-6f, 3f, 8f), new Vector3(0f, 1.5f, -1f), "-h-empty-tubes");
        // The tubes from both ends, along the launcher as it points now: eight empty ones on the outside.
        var tip = ((MountedStabilizedTurret)w).pitchTransform; Func<Vector3, Vector3> local = p => truck.transform.InverseTransformPoint(tip.TransformPoint(p)); foreach (var end in new[] { new { Z = -6f, At = -.4f, Name = "-h-tubes-behind" }, new { Z = 8f, At = 2.6f, Name = "-h-tubes-front" } }) { var eye = local(new Vector3(.6f, .9f, end.Z)); yield return side(eye / 1.55f, local(new Vector3(0f, .4f, end.At)), end.Name); }      // `side` moves a truck's camera out by 1.55
        // What it costs: the same view with it and without.
        {
            var look = new GameObject("frame time").AddComponent<Camera>(); look.CopyFrom(LocalPlayer.controller.fpCamera); look.depth = 60f; look.transform.position = truck.transform.TransformPoint(new Vector3(-6f, 2f, 7f)); look.transform.LookAt(truck.transform.position + Vector3.up); int sync = QualitySettings.vSyncCount, cap = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var drawn = truck.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray(); var took = new List<string>();
            for (int k = 0; k < 4; k++) { bool on = k % 2 == 0; foreach (var r in drawn) if (r != null) r.enabled = on; for (int q = 0; q < 15; q++) yield return null; float sum = 0f; for (int q = 0; q < 90; q++) { yield return null; sum += Time.unscaledDeltaTime; } took.Add((on ? "with it " : "without ") + (sum / 90f * 1000f).ToString("0.0")); }
            foreach (var r in drawn) if (r != null) r.enabled = true; QualitySettings.vSyncCount = sync; Application.targetFrameRate = cap; Destroy(look.gameObject); W("frame, ms: " + string.Join(", ", took.ToArray()));
        }
        // A charge at the launcher with what is left in it: that ends it, and the rest bursts in the air above.
        {
            int left = w.ammo; was = (Vector3)burst.GetValue(null, null); var bursts = new List<string>(); var c = new ExplodingProjectile.ExplosionConfiguration().CreateSharpFalloff(1200f, 6f, 1200f, 8f, 300f); var at = tip.TransformPoint(new Vector3(-1.6f, .4f, 1f)); ActorManager.Explode(LocalPlayer.actor, null, at, c, Vehicle.ArmorRating.AntiTank, false); float t0 = Time.time; bool shown = false;
            while (Time.time - t0 < 7f && truck != null) { var b = (Vector3)burst.GetValue(null, null); if (b != was) { was = b; bursts.Add((Time.time - t0).ToString("0.0") + " s " + (b.y - truck.transform.position.y).ToString("0") + " m up"); } if (!shown && Time.time - t0 > .25f) { shown = true; yield return side(new Vector3(-14f, 6f, 14f), new Vector3(0f, 4f, 0f), "-h-charge"); } yield return null; }
            W("a charge 1.6 m from the launcher, " + left + " rockets in it: dead " + (truck == null || truck.dead) + " (True is right), bursts: " + string.Join(", ", bursts.ToArray())); if (truck != null) yield return side(new Vector3(-6f, 3f, 8f), new Vector3(0f, 1f, -1f), "-h-wreck");
        }
        foreach (var x in men) if (x != null && x.IsSeated()) x.LeaveSeat(false); Remove(truck); yield return null;
    }
    // One of our own helicopters (GUNLAB=vehicle-blackhawk): on the ground, every place in it, a take-off, then a fresh one in the air for every part with a pilot and a copilot in it.
    static object SpecOf(string id) { return AccessTools.Method(AccessTools.TypeByName("RavenfieldController.VehicleSpec"), "Of").Invoke(null, new object[] { id }); }
    static bool IsHeli(string id) { var s = SpecOf(id); return s != null && AccessTools.Field(s.GetType(), "Heli").GetValue(s) != null; }
    static Vector4 fly; [HarmonyPriority(Priority.Last)] static void HeliInputIs(ref Vector4 __result) { if (driving) __result = fly; }
    IEnumerator Heli(string id, Vector3 from)
    {
        quiet = true; aim = fire = prone = false; W("--- helicopter " + id); new Harmony("nick.gunlab.heli").Patch(AccessTools.Method(typeof(FpsActorController), "HelicopterInput"), postfix: new HarmonyMethod(typeof(GunLab), "HeliInputIs")); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; const float under = 1.9f;
        var spec = SpecOf(id); var kinds = AccessTools.TypeByName("RavenfieldController.OwnVehicles"); var parts = AccessTools.TypeByName("RavenfieldController.OwnHelicopter"); var line = AccessTools.Property(AccessTools.TypeByName("RavenfieldController.OwnParts"), "Line"); var prefab = (GameObject)AccessTools.Method(kinds, "Prefab").Invoke(null, new[] { spec }); if (prefab == null) { W("NO PREFAB"); yield break; }
        if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } Park(from); var look = facing; var at = stand;
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 45f; o.depth = 50f; o.nearClipPlane = .05f; o.enabled = false;
        Func<float, Vehicle> fresh = up => { var x = Instantiate(prefab, at + Vector3.up * (under + .2f + up), look).GetComponent<Vehicle>(); x.gameObject.SetActive(true); return x; }; var heli = fresh(0f);
        me.SpawnAt(at + look * new Vector3(-7f, .3f, -5f), look, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AK") }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } yield return new WaitForSeconds(2.5f); var rifle = me.activeWeapon;
        Func<Vector3, Vector3, string, IEnumerator> side = (p, to, n) => Side(o, heli.transform.TransformPoint(p), heli.transform.TransformPoint(to), id + n);
        RaycastHit low; W("stands " + (Physics.Raycast(heli.transform.position, Vector3.down, out low, 20f, 1) ? (heli.transform.position.y - low.point.y).ToString("0.00") : "?") + " m above the ground (1.90 is right), tipped " + Vector3.Angle(heli.transform.up, low.normal).ToString("0.0") + " degrees, health " + heli.health + ", seats " + heli.seats.Count);
        yield return side(new Vector3(-7f, 1f, 9f), Vector3.zero, "-a-front"); yield return side(new Vector3(8f, 2f, -12f), new Vector3(0f, 0f, -3f), "-b-back"); yield return side(new Vector3(-9f, 0f, 1f), new Vector3(0f, 0f, -1f), "-c-side"); yield return side(new Vector3(-20f, 4f, 50f), Vector3.zero, "-d-50m"); yield return side(new Vector3(-60f, 12f, 170f), Vector3.zero, "-e-180m");
        foreach (var r in heli.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && !r.name.StartsWith("Reloaded")) { var f = r.GetComponent<MeshFilter>(); if (f != null && f.sharedMesh != null) W("  LEFT OF THE GAME'S: " + r.name + " (right for the two blurred rotors)"); }
        for (int i = 0; i < heli.seats.Count; i++)
        {
            W("player in seat " + i + ": " + me.EnterSeat(heli.seats[i], false)); yield return new WaitForSeconds(1.2f); yield return Shot(id + "-f-seat" + i); var g = heli.seats[i].activeWeapon;
            if (g != null) { aim = true; yield return new WaitForSeconds(.8f); yield return Shot(id + "-f-aim" + i); int had = g.ammo; fire = true; yield return new WaitForSeconds(.6f); yield return Shot(id + "-f-fire" + i); aim = fire = false; W("  " + g.displayName + ": " + had + " to " + g.ammo + ", eye and barrel " + Vector3.Angle(ctrl.GetActiveCamera().transform.forward, g.CurrentMuzzle().forward).ToString("0.0") + " degrees apart, muzzle " + heli.transform.InverseTransformPoint(g.CurrentMuzzle().position).ToString("F2")); yield return side(heli.seats[i].transform.localPosition.x < 0f ? new Vector3(-5f, 1f, 3f) : new Vector3(5f, 1f, 3f), Vector3.zero, "-f-outside" + i); }
            for (int k = 1; k < heli.seats[i].weapons.Length; k++) { me.SwitchWeapon(k); yield return new WaitForSeconds(.5f); var w = heli.seats[i].activeWeapon; int had = w.ammo; fire = true; yield return new WaitForSeconds(.5f); yield return Shot(id + "-f-weapon" + i + "-" + k); fire = false; W("  " + w.displayName + ": " + had + " to " + w.ammo); }
            me.LeaveSeat(false); yield return new WaitForSeconds(.5f); W("  out at " + heli.transform.InverseTransformPoint(me.Position()).ToString("F1"));
        }
        // up, ahead, down again
        heli.engine.power = 0f; me.EnterSeat(heli.seats[0], false); driving = true; fly = new Vector4(0f, 1f, 0f, 0f); var a = heli.transform.position; yield return new WaitForSeconds(6f); W("six seconds up: " + (heli.transform.position.y - a.y).ToString("0.0") + " m, tipped " + Vector3.Angle(heli.transform.up, Vector3.up).ToString("0") + " degrees"); yield return Shot(id + "-g-flying"); yield return side(new Vector3(-8f, 1f, 12f), Vector3.zero, "-g-outside");
        fly = new Vector4(0f, .3f, 0f, .4f); yield return new WaitForSeconds(1f); fly = new Vector4(0f, .3f, 0f, 0f); yield return new WaitForSeconds(3f); W("nose down: " + (heli.Velocity().magnitude * 3.6f).ToString("0") + " km/h, tipped " + Vector3.Angle(heli.transform.up, Vector3.up).ToString("0") + " degrees"); driving = false; me.LeaveSeat(false); Remove(heli); yield return null;
        // as Mountain Base parks them: the zero .8 m above the ground. It has to get on its wheels by itself, and off the ground
        heli = Instantiate(prefab, at + Vector3.up * .8f, look).GetComponent<Vehicle>(); heli.gameObject.SetActive(true); yield return new WaitForSeconds(2f); W("parked too low: stands " + (Physics.Raycast(heli.transform.position, Vector3.down, out low, 20f, 1) ? (heli.transform.position.y - low.point.y).ToString("0.00") : "?") + " m above the ground (1.90 is right)"); yield return side(new Vector3(-9f, 0f, 1f), new Vector3(0f, 0f, -1f), "-g-parked");
        heli.engine.power = 0f; me.EnterSeat(heli.seats[0], false); driving = true; fly = new Vector4(0f, 1f, 0f, 0f); a = heli.transform.position; yield return new WaitForSeconds(4f); W("  four seconds up: " + (heli.transform.position.y - a.y).ToString("0.0") + " m"); driving = false; me.LeaveSeat(false); Remove(heli); yield return null;
        // rounds into a fresh one that hangs in the air; then it is let go, and what it does in six seconds
        rifle.configuration.spread = 0f; AccessTools.Field(typeof(Weapon), "followupSpreadMagnitude").SetValue(rifle, 0f);      // the lab's rounds go where they are sent: a hip shot's spread can miss a pane or a gearbox's edge
        var spawn = AccessTools.Method(typeof(Weapon), "SpawnProjectile"); bool bh = id == "blackhawk"; var tests = bh ? new[] { Try("pilot", .47f, 1.75f, 14f, .47f, 1.6f, 2.7f, 1, true), Try("engine", -12f, 2.5f, -.7f, -.8f, 2.5f, -.7f, 16, true), Try("engine twice", -12f, 2.5f, -.7f, -.8f, 2.5f, -.7f, 32, true), Both(Try("both engines", -12f, 2.5f, -.7f, -.8f, 2.5f, -.7f, 16, true)), Try("fuel", 12f, 1.2f, -2.2f, 0f, 1.2f, -2.2f, 20, true), Try("tail rotor", 12f, 3.6f, -9.9f, .4f, 3.6f, -9.9f, 20, true), Try("main rotor", -12f, 3.3f, 0f, 0f, 3.3f, 0f, 40, true) }
            : id == "apache" ? new[] { Try("gunner", 0f, 2.6f, 14f, 0f, 2.3f, 2.9f, 1, true), Try("pilot", 8f, 3.2f, 1.8f, 0f, 2.55f, 1.8f, 1, true), Try("engine", -12f, 2.4f, -1.2f, -1f, 2.4f, -1.2f, 16, true), Try("fuel", 12f, 1.2f, -1.7f, 0f, 1.2f, -1.7f, 20, true), Try("tail rotor", -12f, 3.13f, -9.23f, -.4f, 3.13f, -9.23f, 20, true), Try("main rotor", -12f, 3.5f, 0f, 0f, 3.5f, 0f, 50, true) }
            : id == "cobra" ? new[] { Try("gunner", 0f, 2.4f, 14f, 0f, 2f, 2.9f, 1, true), Try("pilot", 8f, 2.8f, 1.5f, 0f, 2.15f, 1.5f, 1, true), Try("engine", -12f, 2.05f, -1.2f, -.64f, 2.05f, -1.2f, 16, true), Try("fuel", 12f, 1f, -1.5f, 0f, 1f, -1.5f, 20, true), Try("tail rotor", 12f, 2.83f, -8.88f, .44f, 2.83f, -8.88f, 20, true), Try("main rotor", -12f, 3.4f, 0f, 0f, 3.4f, 0f, 40, true) }
            : id != "huey" ? Zoned(spec) : new[] { Try("pilot", .47f, 1.8f, 14f, .47f, 1.65f, 1.9f, 1, true), Try("engine", -12f, 2.2f, -1.4f, 0f, 2.2f, -1.4f, 16, true), Try("fuel", 12f, 1.1f, -1.5f, 0f, 1.1f, -1.5f, 10, true), Try("tail rotor", -12f, 3.08f, -8.64f, -.33f, 3.08f, -8.64f, 20, true), Try("main rotor", -12f, 3.2f, 0f, 0f, 3.2f, 0f, 40, true) };
        foreach (var t in tests)
        {
            heli = fresh(60f); var b = heli.GetComponent<Rigidbody>(); b.isKinematic = true; yield return new WaitForSeconds(.5f); if (me.IsSeated()) me.LeaveSeat(false); yield return Crew(heli, at); var men = crew; var got = men.Select((x, i) => x.EnterSeat(heli.seats[i], true)).ToList(); yield return new WaitForSeconds(1f); W(t.Name + ": in the helicopter " + string.Join(" ", men.Select((x, i) => i + (got[i] && x.IsSeated() && x.seat == heli.seats[i] ? "+" : "-")).ToArray()) + " of " + heli.seats.Count); var fx = heli.GetComponent(parts); float health = heli.health;
            if (t.Name == "pilot" || t.Name == "gunner")
            {
                // who sits where, how high his body goes, and what lies on the way of the shot, in order
                for (int i = 0; i < heli.seats.Count; i++) if (heli.seats[i].IsOccupied()) { float top = -99f; foreach (var c in heli.seats[i].occupant.GetComponentsInChildren<Collider>()) if (c.enabled && c.GetComponent<Hitbox>() != null) top = Mathf.Max(top, c.bounds.max.y); W("  seat " + i + ": " + heli.seats[i].occupant.name + ", enclosed " + heli.seats[i].enclosed + ", his body up to " + (top - heli.transform.position.y + under).ToString("0.00") + " m"); }
                Func<Collider, string> what = c => { var hb = c.GetComponent<Hitbox>(); var who = hb != null ? hb.parent as Actor : null; return c.name + (who != null ? " of the man in seat " + (who.IsSeated() ? who.seat.vehicle.seats.IndexOf(who.seat).ToString() : "none") : ""); };
                Vector3 p0 = heli.transform.TransformPoint(t.From - Vector3.up * under), q0 = heli.transform.TransformPoint(t.To - Vector3.up * under); W("  on the way: " + string.Join(", ", Physics.RaycastAll(p0, q0 - p0, 16f, ~0).Where(x => x.collider.gameObject.layer == 12 || x.collider.GetComponent<Hitbox>() != null).OrderBy(x => x.distance).Take(8).Select(x => x.distance.ToString("0.00") + " m " + what(x.collider)).ToArray()));
            }
            for (int i = 0; i < (t.Both ? 2 : 1) * t.Rounds && heli != null && !heli.dead; i++) { Vector3 p = heli.transform.TransformPoint(t.From - Vector3.up * under), q = heli.transform.TransformPoint(t.To - Vector3.up * under); if (i >= t.Rounds) { p = heli.transform.TransformPoint(Vector3.Scale(t.From, new Vector3(-1f, 1f, 1f)) - Vector3.up * under); q = heli.transform.TransformPoint(Vector3.Scale(t.To, new Vector3(-1f, 1f, 1f)) - Vector3.up * under); } var shot = (Projectile)spawn.Invoke(rifle, new object[] { (q - p).normalized, p, false }); shot.killCredit = null; yield return new WaitForSeconds(.06f); }
            yield return new WaitForSeconds(.2f); if (heli == null) { W(t.Name + ": gone"); continue; } W(t.Name + ": health " + health.ToString("0") + " to " + heli.health.ToString("0") + ", soldiers dead " + string.Join(" ", men.Select((x, i) => i + (x.dead ? "+" : "-")).ToArray()) + ", says: " + line.GetValue(fx, null)); yield return side(new Vector3(-8f, 2f, 10f), new Vector3(0f, 0f, -2f), "-h-" + t.Name.Replace(' ', '-'));
            b.isKinematic = false; for (int k = 1; k <= 3 && heli != null && !heli.dead; k++) { yield return new WaitForSeconds(2f); if (heli != null) W("  " + k * 2 + " s: falls " + (-heli.Velocity().y).ToString("0.0") + " m/s, turns " + (b.angularVelocity.y * Mathf.Rad2Deg).ToString("0") + " degrees/s, tipped " + Vector3.Angle(heli.transform.up, Vector3.up).ToString("0") + ", health " + heli.health.ToString("0") + ", pilot " + (heli.HasDriver() ? "yes" : "NO") + ", " + line.GetValue(fx, null)); }
            if (heli != null) yield return side(new Vector3(-8f, 2f, 10f), new Vector3(0f, 0f, -2f), "-i-" + t.Name.Replace(' ', '-')); foreach (var x in men) if (x != null && x.IsSeated()) x.LeaveSeat(false); if (heli != null) Remove(heli); yield return null;
        }
        Free(); Destroy(o.gameObject);
    }
    // Shots for a helicopter without a list of its own: at the middle of each part where its numbers say it is; the pilot from ahead and a little above, the others from the side they lie on.
    static Attempt[] Zoned(object spec)
    {
        var list = new List<Attempt>(); var zones = (Array)AccessTools.Field(spec.GetType(), "Zones").GetValue(spec); foreach (var want in new[] { "Driver", "Engine", "Fuel", "TailRotor", "MainRotor" }) foreach (var z in zones)
        {
            Func<string, float> n = k => (float)AccessTools.Field(z.GetType(), k).GetValue(z); if (AccessTools.Field(z.GetType(), "Part").GetValue(z).ToString() != want) continue;
            float x = (n("X0") + n("X1")) / 2f, y = (n("Y0") + n("Y1")) / 2f, d = (n("Z0") + n("Z1")) / 2f; list.Add(want == "Driver" ? Try("pilot", x, y + 1f, 14f, x, y + .25f, d, 1, true) : Try(want == "TailRotor" ? "tail rotor" : want == "MainRotor" ? "main rotor" : want.ToLowerInvariant(), x < 0f ? -12f : 12f, y, d, x, y, d, want == "Engine" ? 16 : want == "MainRotor" ? 50 : 20, true)); break;
        }
        return list.ToArray();
    }
    class Attempt { public string Name; public Vector3 From, To; public int Rounds; public bool Rifle, Heavy, Both; }
    static Attempt Both(Attempt a) { a.Both = true; return a; }      // as many rounds again from the other side
    static Attempt Heavy(string name, float x, float y, float z, float tx, float ty, float tz, int rounds) { var a = Try(name, x, y, z, tx, ty, tz, rounds, false); a.Heavy = true; return a; }
    static Attempt Try(string name, float x, float y, float z, float tx, float ty, float tz, int rounds, bool rifle) { return new Attempt { Name = name, From = new Vector3(x, y, z), To = new Vector3(tx, ty, tz), Rounds = rounds, Rifle = rifle }; }

    // The game keeps a list of its vehicles and trips over one that is simply destroyed. One that was shot to pieces is gone by itself after 24 s.
    static void Remove(Vehicle v)
    {
        if (v == null) return; foreach (var s in v.seats) if (s != null && s.IsOccupied()) s.occupant.LeaveSeat(false); if (ActorManager.instance.vehicles.Contains(v)) ActorManager.DropVehicle(v); Destroy(v.gameObject);
    }
    // An anti-air gun: raised as far as it goes, then three seconds at a helicopter that hangs in the air 240 m away.
    IEnumerator Flak(string id, Vehicle gun, MountedStabilizedTurret w, Func<Vector3, Vector3, string, IEnumerator> side, Vector3 at)
    {
        float t; Turn(w, 0f, w.clampY.min + 1f); yield return null; yield return null; yield return Shot(id + "-n-raised"); yield return side(new Vector3(-2.2f, 1.7f, -1.9f), new Vector3(0f, 1f, -.3f), "-o-raised-outside");
        var heli = Instantiate(ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.TransportHelicopter], at, gun.transform.rotation * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>(); var body = heli.GetComponent<Rigidbody>(); if (body != null) body.isKinematic = true; yield return null;
        Action point = () => TurnTo(w, w.pitchTransform.position, heli.transform.position, 0f);
        float had = heli.health; int first = w.ammo; aim = fire = true; for (t = 0f; t < 1f; t += Time.deltaTime) { point(); yield return null; } yield return Shot(id + "-p-at-helicopter"); W("  shells in the air: " + FindObjectsOfType<ProximityFuzeProjectile>().Length); float sum = 0f; int frames = 0;
        for (; t < 3f && !heli.dead; t += Time.deltaTime) { point(); yield return null; sum += Time.unscaledDeltaTime; frames++; } fire = aim = false; W("helicopter " + had + " to " + heli.health + " after " + (first - w.ammo) + " rounds, dead " + heli.dead + (frames > 0 ? ", frame " + (sum / frames * 1000f).ToString("0.0") + " ms" : "")); Remove(heli);
    }
    IEnumerator Side(Camera o, Vector3 p, Vector3 to, string n) { o.transform.position = p; o.transform.LookAt(to); o.enabled = true; yield return null; yield return Shot(n); o.enabled = false; }
    static string Hands(Actor a, Seat s) { var an = a.animator; if (an == null || !an.isHuman) return "unknown"; if (s.handTargetL == null || s.handTargetR == null) return "the seat has no places for hands"; return Vector3.Distance(an.GetBoneTransform(HumanBodyBones.LeftHand).position, s.handTargetL.position).ToString("0.00") + " and " + Vector3.Distance(an.GetBoneTransform(HumanBodyBones.RightHand).position, s.handTargetR.position).ToString("0.00") + " m, wrists bent " + Wrist(an, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand) + " and " + Wrist(an, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) + " degrees; " + AccessTools.Method(AccessTools.TypeByName("RavenfieldController.Gunners"), "Last").Invoke(null, null); }
    static string Wrist(Animator an, HumanBodyBones arm, HumanBodyBones hand) { var h = an.GetBoneTransform(hand); return Vector3.Angle(h.position - an.GetBoneTransform(arm).position, -h.right).ToString("0"); }      // the game's bones lie along their own -x
    // Our hand grenades (GUNLAB=grenades): in the hand, the throw picture by picture, the flight, the blast on a soldier 5 and one 9 m from it, the next one. Then the enemy's in a soldier's hand.
    IEnumerator Grenades(Vector3 from)
    {
        aim = fire = prone = false; W("--- grenades"); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var type = AccessTools.TypeByName("RavenfieldController.Grenades"); var look = Quaternion.Euler(0f, 40f, 0f);
        var e = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Frag"); W("entry " + e.name + ", ours " + AccessTools.Method(type, "Is").Invoke(null, new object[] { e }) + ", called " + AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunKit"), "Called").Invoke(null, new object[] { e.name }));
        if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
        me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
        yield return new WaitForSeconds(2.5f); var w = me.activeWeapon; if (w == null) { W("no weapon"); yield break; }
        W(w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo + ", " + w.configuration.projectilePrefab.name); foreach (var f in w.GetComponentsInChildren<MeshFilter>(true)) W("  " + f.name + ": " + (f.sharedMesh != null ? f.sharedMesh.name : "-"));
        yield return Shot("gr-a-hand");
        for (int n = 0; n < 2; n++)
        {
            fire = true; yield return new WaitForSeconds(.1f); fire = false; GrenadeProjectile p = null; float t = 0f; int k = 0;
            while (t < 1.4f) { yield return new WaitForSeconds(.12f); t += .12f; if (n == 0) yield return Shot("gr-b-throw-" + (++k).ToString("00")); if (p == null) p = FindObjectsOfType<GrenadeProjectile>().FirstOrDefault(); }
            if (p == null) { W("NOTHING THROWN"); continue; } W("thrown: " + p.name + ", mesh " + p.GetComponent<MeshFilter>().sharedMesh.name + ", fuse " + p.configuration.lifetime); W("levers " + FindObjectsOfType<MeshFilter>().Count(x => x.name.StartsWith("Reloaded") && x.name.EndsWith("_lever")));
            while (p != null && p.enabled && p.configuration.lifetime - t > .8f) { yield return null; t += Time.deltaTime; }
            var foes = ActorManager.instance.actors.Where(x => x != null && x != me && x.team != me.team).Take(1).ToArray(); var at = p.transform.position; float far = n == 0 ? 5f : 9f; W("lies " + Vector3.Distance(at, me.transform.position).ToString("0") + " m away");
            foreach (var a in foes) { if (!a.dead) a.KillSilently(); a.SpawnAt(at + look * Vector3.back * far + Vector3.up * .3f, look); } yield return Shot("gr-c-lies-" + n);
            while (p != null && p.enabled && t < 6f) { yield return null; t += Time.deltaTime; } yield return Shot("gr-d-blast-" + n); yield return new WaitForSeconds(.3f); foreach (var a in foes) W("soldier at " + Vector3.Distance(at, a.Position()).ToString("0.0") + " m: " + (a.dead ? "dead" : "health " + a.health.ToString("0")));
            W("went off " + t.ToString("0.00") + " s after the button, left " + w.ammo + "/" + w.spareAmmo); yield return Shot("gr-e-next-" + n); yield return new WaitForSeconds(1f);
        }
        // What the enemy gets on our own maps, dressed by hand here: seen close from the side.
        var foe = ActorManager.instance.actors.FirstOrDefault(x => x != null && x != me && x.team != me.team); if (foe == null) yield break; if (!foe.dead) foe.KillSilently(); yield return new WaitForSeconds(.5f);
        foe.SpawnAt(me.transform.position + look * new Vector3(.3f, .2f, 2f), look * Quaternion.Euler(0f, 180f, 0f), new WeaponManager.LoadoutSet { gear1 = e }); yield return new WaitForSeconds(.2f); var his = foe.weapons.FirstOrDefault(x => x != null); if (his == null) { W("he has none"); yield break; }
        AccessTools.Method(type, "Dress").Invoke(null, new object[] { his, foe, e, AccessTools.Field(AccessTools.TypeByName("RavenfieldController.GrenadeSpec"), "Rgd5").GetValue(null) }); W("his: " + his.displayName + ", " + his.configuration.projectilePrefab.name); yield return Shot("gr-f-enemy-1"); yield return new WaitForSeconds(.6f); yield return Shot("gr-f-enemy-2");
    }

    // Our Ka-Bar (GUNLAB=knife): an enemy with his back to you, one who is alert and faces you (two stabs), a quiet kill with a second man 4 m away whose back is turned, then the kick with nobody there. The button is the game's own Kick.
    // The first run (0.85.20.620) stabbed nobody, and no picture had him in view: nothing kept him where he was put. So they are held now, and every line says where he is from your eye.
    readonly Dictionary<Actor, Quaternion> held = new Dictionary<Actor, Quaternion>(); readonly HashSet<Actor> unaware = new HashSet<Actor>();
    IEnumerator Hold()
    {
        var turned = AccessTools.Field(typeof(AiActorController), "lookRotation");
        while (true) { foreach (var p in held) { var a = p.Key; if (a == null || a.dead || a.fallenOver) continue; var ai = (AiActorController)a.controller; ai.CancelPath(true); ai.OverrideDefaultMovement(); turned.SetValue(ai, p.Value); if (unaware.Contains(a)) ai.SetNotAlert(false); } yield return null; }
    }
    void Put(Actor a, Vector3 at, Quaternion look, bool knows)
    {
        if (!a.dead) a.KillSilently(); a.SpawnAt(at, look); var ai = (AiActorController)a.controller; ai.CancelPath(true); ai.OverrideDefaultMovement(); held[a] = look; if (knows) ai.SetAlert(); else { ai.SetNotAlert(false); unaware.Add(a); }
    }
    static string Where(FpsActorController c, Actor a, Type type)
    {
        var eye = c.fpCamera.transform; var to = a.CenterPosition() - eye.position; float up = to.y; to.y = 0f; var look = eye.forward; look.y = 0f; var ai = (AiActorController)a.controller; var his = ai.FacingDirection(); his.y = 0f; RaycastHit h; bool shut = Physics.Linecast(eye.position, a.CenterPosition(), out h, 4194305, QueryTriggerInteraction.Ignore);
        var who = (Actor)AccessTools.Method(type, "Target").Invoke(null, new object[] { c });
        return "he is " + to.magnitude.ToString("0.00") + " m away, " + up.ToString("0.00") + " m up, " + Vector3.Angle(to, look).ToString("0") + " deg beside, feet " + Vector3.Distance(a.Position(), c.actor.Position()).ToString("0.00") + " m, his back " + Vector3.Dot(to.normalized, his.normalized).ToString("0.00") + ", alert " + ai.IsAlert() + ", spotted " + ai.HasSpottedTarget() + ", speed " + a.Velocity().magnitude.ToString("0.0") + ", dead " + a.dead + ", down " + a.fallenOver + (shut ? ", BEHIND " + h.collider.name : "")
            + "; you look " + eye.forward + ", knife on " + AccessTools.Property(type, "On").GetValue(null, null) + ", ready " + AccessTools.Method(type, "Ready").Invoke(null, new object[] { c, true }) + ", reaches " + (who == null ? "nobody" : who == a ? "him" : who.name);
    }
    IEnumerator Knife(Vector3 from)
    {
        aim = fire = prone = false; W("--- knife"); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var type = AccessTools.TypeByName("RavenfieldController.Knife"); var kick = AccessTools.Method(typeof(FpsActorController), "Kick"); Pick(from); from = stand; var look = facing;
        if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { primary = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15") }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } Face(ctrl, look); yield return new WaitForSeconds(2.5f);
        var foes = ActorManager.instance.actors.Where(x => x != null && x != me && x.aiControlled && x.team >= 0 && x.team != me.team).Take(2).ToArray(); if (foes.Length < 2) { W("NOBODY TO STAB"); yield break; }
        bool safe = me.isInvulnerable; me.isInvulnerable = true; var hold = StartCoroutine(Hold());
        foreach (var how in new[] { "back", "faces", "two", "nobody" })
        {
            held.Clear(); unaware.Clear(); foreach (var a in ActorManager.AliveActorsInRange(from, 60f).ToArray()) if (a != me) a.KillSilently(); yield return new WaitForSeconds(1.2f);
            ctrl.SetPositionAndRotation(from + Vector3.up * .3f, look); Face(ctrl, look); yield return new WaitForSeconds(.5f); var foe = foes[0]; var other = foes[1];      // you stand and look first, then he is put in front of your eye
            var ahead = ctrl.fpCamera.transform.forward; ahead.y = 0f; var way = Quaternion.LookRotation(ahead); var feet = me.Position(); W(how + ": you look " + Quaternion.Angle(way, look).ToString("0") + " deg off the way picked, " + Vector3.Distance(feet, from).ToString("0.00") + " m from the spot");
            if (how != "nobody") Put(foe, feet + way * Vector3.forward * 1.5f + Vector3.up * .05f, how == "faces" ? way * Quaternion.Euler(0f, 180f, 0f) : way, how == "faces"); if (how == "two") Put(other, feet + way * new Vector3(1.5f, .05f, 5f), way, false); yield return new WaitForSeconds(.6f);
            object prompt = AccessTools.Property(type, "Prompt").GetValue(null, null); W("  prompt " + (prompt ?? "none") + (how == "nobody" ? "" : ", " + Where(ctrl, foe, type))); yield return Shot("kn-" + how + "-a-before");
            for (int n = 0; n < (how == "faces" ? 2 : 1); n++)
            {
                unaware.Clear(); if (how != "nobody") W("  press " + (n + 1) + ": " + Where(ctrl, foe, type)); ctrl.StartCoroutine((IEnumerator)kick.Invoke(ctrl, null)); W("  the knife took the button: " + AccessTools.Property(type, "Busy").GetValue(null, null)); float t = 0f; int k = 0; bool said = false;
                while (t < .75f) { yield return null; t += Time.deltaTime; if (!said && t >= .17f) { said = true; if (how != "nobody") W("  at the stab, " + t.ToString("0.00") + " s: health " + foe.health.ToString("0") + ", " + Where(ctrl, foe, type)); } if (t > k * .09f && k < 7) yield return Shot("kn-" + how + "-" + (n + 1) + "-" + (++k)); }
                W("  stab " + (n + 1) + ": " + (how == "nobody" ? "nobody there" : foe.dead ? "dead" : "health " + foe.health.ToString("0") + ", down " + foe.fallenOver)); yield return new WaitForSeconds(.5f);
            }
            if (how == "two") W("  the other man alert " + ((AiActorController)other.controller).IsAlert()); yield return Shot("kn-" + how + "-z-after"); W("  gun hidden after it: " + (me.activeWeapon != null && me.activeWeapon.GetComponentsInChildren<MeshRenderer>().All(r => r.forceRenderingOff)));
        }
        StopCoroutine(hold); foreach (var a in foes) if (a != null) ((AiActorController)a.controller).ReleaseDefaultMovementOverride(); held.Clear(); me.isInvulnerable = safe;
    }

    // Our squad kit (GUNLAB=kit): each of the four in the hand, thrown and lying there; the yellow M18; the tool box beside a damaged jeep.
    IEnumerator SquadKit(Vector3 from)
    {
        aim = fire = prone = false; W("--- squad kit"); var me = LocalPlayer.actor; var type = AccessTools.TypeByName("RavenfieldController.SquadKit"); var look = Quaternion.Euler(0f, 40f, 0f);
        var eye = new GameObject("lab eye").AddComponent<Camera>(); eye.enabled = false; eye.fieldOfView = 35f; eye.nearClipPlane = .05f; eye.depth = 50f;
        foreach (var name in new[] { "Smoke Grenade", "Smoke Grenade yellow", "Medic Bag", "Ammo Bag", "Wrench" })
        {
            string id = "kit-" + name.Replace(" ", "-").ToLower(); var e = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == name.Replace(" yellow", "")); W(name + ", called " + AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunKit"), "Called").Invoke(null, new object[] { e.name }));
            if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
            me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
            yield return new WaitForSeconds(2.5f); var w = me.activeWeapon; if (w == null) { W("no weapon"); continue; } if (name.EndsWith("yellow")) AccessTools.Method(type, "Marker").Invoke(null, new object[] { w });
            W("  " + w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo); foreach (var f in w.GetComponentsInChildren<MeshFilter>(true)) W("    " + f.name + ": " + (f.sharedMesh != null ? f.sharedMesh.name : "-")); yield return null; yield return Shot(id + "-a-hand");
            if (name == "Wrench")
            {
                var car = Instantiate(ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Jeep], me.transform.position + look * new Vector3(0f, .6f, 2.2f), look * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>(); yield return new WaitForSeconds(1.5f); car.health = car.maxHealth * .4f; float had = car.health;
                for (int i = 0; i < 3; i++) { fire = true; yield return new WaitForSeconds(.1f); fire = false; for (int k = 0; k < 3; k++) { yield return new WaitForSeconds(.25f); if (i == 0) yield return Shot(id + "-b-swing-" + k); } }
                var box = GameObject.Find("Reloaded tool box"); W("  car " + had.ToString("0") + " to " + car.health.ToString("0") + ", tool box " + (box != null ? Vector3.Distance(box.transform.position, me.Position()).ToString("0.0") + " m from you" : "MISSING"));
                if (box != null) { var p = box.transform.position; yield return Side(eye, p + Vector3.up * 1.1f - look * Vector3.forward * 1.4f, p, id + "-c-box"); yield return new WaitForSeconds(16f); W("  tool box after 16 s " + (GameObject.Find("Reloaded tool box") != null ? "STILL THERE" : "gone")); } Remove(car); continue;
            }
            fire = true; yield return new WaitForSeconds(.1f); fire = false; Projectile thrown = null; float t = 0f; int n = 0;
            while (t < 1.4f) { yield return new WaitForSeconds(.14f); t += .14f; yield return Shot(id + "-b-throw-" + (++n).ToString("00")); if (thrown == null) thrown = FindObjectsOfType<Projectile>().FirstOrDefault(x => x.name.Contains("Reloaded")); }
            if (thrown == null) { W("  NOTHING THROWN"); continue; } W("  thrown: " + thrown.name + ", levers " + FindObjectsOfType<MeshFilter>().Count(x => x.name == "Reloaded m18_lever")); yield return new WaitForSeconds(2f); if (thrown == null) { W("  GONE"); continue; }
            var at = thrown.transform.position; var mesh = thrown.GetComponentsInChildren<MeshFilter>(true).First(x => x.sharedMesh != null).sharedMesh.name; W("  lies " + Vector3.Distance(at, me.Position()).ToString("0.0") + " m away, " + mesh + ", leans " + Vector3.Angle(thrown.transform.up, Vector3.up).ToString("0"));
            yield return Side(eye, at + Vector3.up * .9f - look * Vector3.forward * 1.5f, at + Vector3.up * .05f, id + "-c-lies"); yield return new WaitForSeconds(3f); yield return Shot(id + "-d-later"); if (thrown != null) Destroy(thrown.gameObject);
        }
        Destroy(eye.gameObject);
    }

    IEnumerator Until(GameObject o, float since) { while (o != null) yield return null; W("the first M84's body went by itself " + (Time.time - since).ToString("0.0") + " s after it was thrown"); }

    // Our M84 (GUNLAB=flash): in the hand and thrown; then one among four soldiers (facing it, turned away, behind a wall, one of yours); then one in your own face.
    IEnumerator Flash(Vector3 from)
    {
        aim = fire = prone = false; W("--- M84"); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var type = AccessTools.TypeByName("RavenfieldController.Flashbang"); var isDazed = AccessTools.Method(type, "Dazed"); if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } Pick(from); from = stand; var look = facing;
        var eye = new GameObject("lab eye").AddComponent<Camera>(); eye.enabled = false; eye.fieldOfView = 45f; eye.nearClipPlane = .05f; eye.depth = 50f;
        var e = WeaponManager.instance.allWeapons.FirstOrDefault(x => x.prefab != null && (bool)AccessTools.Method(type, "Is").Invoke(null, new object[] { x })); if (e == null) { W("NO ENTRY for the M84"); yield break; }
        W("entry " + e.name + ", hidden " + e.hidden + ", slot " + e.slot + ", yours " + AccessTools.Method(typeof(LoadoutUi), "CanUseWeaponEntry").Invoke(null, new object[] { e }) + ", called " + AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunKit"), "Called").Invoke(null, new object[] { e.name }));
        me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } Face(ctrl, look); yield return new WaitForSeconds(2.5f);
        var w = me.activeWeapon; if (w == null) { W("no weapon"); yield break; } W(w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo); foreach (var f in w.GetComponentsInChildren<MeshFilter>(true)) W("  " + f.name + ": " + (f.sharedMesh != null ? f.sharedMesh.name : "-")); yield return Shot("fl-a-hand");
        GameObject first = null; float firstAt = 0f;
        for (int k = 0; k < 3; k++)
        {
            for (float wait = 0f; wait < 8f && !w.CanFire(); wait += Time.deltaTime) yield return null; me.SetHealth(100f); ctrl.SetPositionAndRotation(from + Vector3.up * .3f, look); Face(ctrl, look); yield return new WaitForSeconds(.5f);
            Func<GrenadeProjectile> flying = () => FindObjectsOfType<GrenadeProjectile>().FirstOrDefault(x => x.name.Contains("(Reloaded M84)") && x.enabled && x.gameObject != first);
            GrenadeProjectile p = null; fire = true; yield return new WaitForSeconds(.1f); fire = false; for (int q = 1; q < 20 && p == null; q++) { yield return new WaitForSeconds(.08f); if (k == 0) yield return Shot("fl-b-throw-" + q.ToString("00")); p = flying(); }
            if (p == null) { W("NOTHING THROWN: " + Ready(me, w)); continue; } float left = (float)AccessTools.Field(typeof(GrenadeProjectile), "detonationTime").GetValue(p) - p.configuration.lifetime; W("throw " + k + ", found " + (Time.time - left).ToString("0.00") + " s after it left the hand, levers " + FindObjectsOfType<MeshFilter>().Count(x => x.name == "Reloaded m84_lever")); if (k == 0) { first = p.gameObject; firstAt = left; StartCoroutine(Until(first, left)); }
            while (p != null && Time.time < left + 1.3f) yield return null; if (p == null) { W("GONE before its time"); continue; } var at = p.transform.position; RaycastHit under; if (Physics.Raycast(at, Vector3.down, out under, 60f, 1)) at = under.point + Vector3.up * .1f; var who = new List<Actor>(); GameObject wall = null; string[] names = { "facing it", "turned away", "behind a wall", "yours" };
            if (k == 1)
            {
                var foes = ActorManager.instance.actors.Where(x => x != null && x != me && x.team != me.team).Take(3).ToList(); foes.AddRange(ActorManager.instance.actors.Where(x => x != null && x != me && x.team == me.team).Take(1)); var spots = new[] { new Vector3(0f, 0f, 5f), new Vector3(3.5f, 0f, 3.5f), new Vector3(-5f, 0f, 0f), new Vector3(4f, 0f, -3f) };
                wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.layer = 0; wall.transform.position = at + look * new Vector3(-3.5f, 1f, 0f); wall.transform.rotation = look; wall.transform.localScale = new Vector3(.3f, 5f, 5f);
                for (int q = 0; q < foes.Count; q++) { if (!foes[q].dead) foes[q].KillSilently(); var g = at + look * spots[q]; RaycastHit h; if (Physics.Raycast(g + Vector3.up * 4f, Vector3.down, out h, 30f, 1)) g = h.point; var d = look * spots[q]; foes[q].SpawnAt(g + Vector3.up * .1f, Quaternion.LookRotation(q == 1 ? d : -d)); who.Add(foes[q]); }
            }
            if (k == 2) { ctrl.SetPositionAndRotation(at - look * Vector3.forward * 3f + Vector3.up * .5f, look); Face(ctrl, look); }
            // Held where everybody was put down, or it rolls on for 9 m until it goes off; and they look where the case says.
            while (p != null && Time.time < left + 1.97f)
            {
                p.transform.position = at; p.velocity = Vector3.zero;
                for (int i = 0; i < who.Count; i++) if (!who[i].dead) who[i].controller.LookAt(i == 1 ? who[i].Position() * 2f - at : at);
                yield return null;
            }
            for (int i = 0; i < who.Count; i++) { var head = who[i].CenterPosition() + Vector3.up * .5f; RaycastHit b; W("  " + names[i] + ": " + Vector3.Distance(head, at).ToString("0.0") + " m, looks " + Vector3.Angle(who[i].controller.FacingDirection(), at - head).ToString("0") + " degrees off it, between: " + (Physics.Linecast(at + Vector3.up * .1f, head, out b, 8388609) ? b.collider.name : "nothing")); }
            var spot = p != null ? p.transform.position : at;
            for (int q = 0; q < 16; q++)
            {
                if (q < 3 || q % 3 == 0) yield return Shot("fl-" + "cde"[k] + "-" + q.ToString("00"));
                if (k == 1 && (q == 1 || q == 4)) yield return Side(eye, spot + look * new Vector3(3f, 1.8f, -3f), spot + look * new Vector3(0f, 1f, 4f), "fl-d-side-" + q);
                if (q % 2 == 1) for (int i = 0; i < who.Count; i++) W("  " + (Time.time - left - 2f).ToString("0.0") + " s, " + names[i] + ": " + (who[i].dead ? "DEAD" : "health " + who[i].health.ToString("0") + ", dazed " + isDazed.Invoke(null, new object[] { who[i] }) + ", target " + ((AiActorController)who[i].controller).HasTarget() + ", speed " + who[i].Velocity().magnitude.ToString("0.0")));
                yield return new WaitForSeconds(q < 2 ? .1f : .4f);
            }
            W("  your health " + me.health.ToString("0") + ", " + Ready(me, w)); if (wall != null) Destroy(wall);
        }
        if (firstAt == 0f) W("no first one to watch"); else { while (first != null && Time.time < firstAt + 30f) yield return null; W(first != null ? "the first one is STILL THERE after " + (Time.time - firstAt).ToString("0") + " s" : "the first one is gone, see above"); } Destroy(eye.gameObject);
    }

    // Our C4 and Claymore (GUNLAB=gadgets): in the hand, putting one down, how it lies there, the firing device, the blast on soldiers in front, beside and behind; then a mine an enemy walks into.
    IEnumerator Gadgets(Vector3 from)
    {
        aim = fire = prone = false; W("--- gadgets"); var me = LocalPlayer.actor; var type = AccessTools.TypeByName("RavenfieldController.Gadgets"); var ctrl = LocalPlayer.controller; if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } Pick(from); from = stand; var look = facing; var eye = new GameObject("lab eye").AddComponent<Camera>(); eye.enabled = false; eye.fieldOfView = 40f; eye.nearClipPlane = .02f;
        foreach (string name in new[] { "C4", "Reloaded Claymore" })
        {
            bool mine = name != "C4"; string n = mine ? "ga-mine" : "ga-c4"; var e = WeaponManager.instance.allWeapons.FirstOrDefault(x => x.prefab != null && x.prefab.name == name); if (e == null) { W("NO ENTRY " + name); continue; }
            W("entry " + e.name + ", hidden " + e.hidden + ", slot " + e.slot + ", ours " + AccessTools.Method(type, "Is").Invoke(null, new object[] { e }) + ", yours " + AccessTools.Method(typeof(LoadoutUi), "CanUseWeaponEntry").Invoke(null, new object[] { e }) + ", called " + AccessTools.Method(AccessTools.TypeByName("RavenfieldController.GunKit"), "Called").Invoke(null, new object[] { e.name }));
            if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
            me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } Face(ctrl, look);
            yield return new WaitForSeconds(2.5f); var w = me.activeWeapon; if (w == null) { W("no weapon"); continue; }
            W(w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo + ", " + w.configuration.projectilePrefab.name); foreach (var f in w.GetComponentsInChildren<MeshFilter>(true)) W("  " + f.name + ": " + (f.sharedMesh != null ? f.sharedMesh.name : "-")); yield return Shot(n + "-a-hand");
            for (int k = 0; k < (mine ? 2 : 1); k++)
            {
                // On your feet, at the start, looking ahead: the blast before this one may have knocked you over, and then the weapon is away.
                if (k > 0) { float up = 0f; for (; up < 8f && (me.fallenOver || me.activeWeapon != w || !w.gameObject.activeInHierarchy); up += Time.deltaTime) yield return null; if (up > 0f) W("ready again after " + up.ToString("0.0") + " s"); ctrl.SetPositionAndRotation(from + Vector3.up * .3f, look); foreach (var a in ActorManager.AliveActorsInRange(from, 40f).ToArray()) if (a != me && a.team != me.team) a.KillSilently(); }
                Face(ctrl, look); yield return new WaitForSeconds(.5f); W("you look " + Vector3.Angle(Vector3.ProjectOnPlane(ctrl.fpCamera.transform.forward, Vector3.up), look * Vector3.forward).ToString("0") + " degrees off the lab's direction; " + Ready(me, w));
                // A charge that has gone off stays in the scene for 13 s, unseen: the first run took the spent C4 for the mine.
                Func<RemoteDetonatedProjectile> lying = () => FindObjectsOfType<RemoteDetonatedProjectile>().FirstOrDefault(x => x.name.Contains(mine ? "Reloaded Claymore" : "Reloaded C4") && x.GetComponent<MeshRenderer>().enabled);
                RemoteDetonatedProjectile p = null; fire = true; yield return new WaitForSeconds(.1f); fire = false; for (int q = 1; q < 11; q++) { yield return new WaitForSeconds(.12f); if (k == 0 && q < 7) yield return Shot(n + "-b-down-" + q); if (p == null) p = lying(); }
                if (p == null) { W("NOTHING PUT DOWN: " + Ready(me, w)); continue; } yield return new WaitForSeconds(1f); var t = p.transform; var at = t.position; var ahead = Quaternion.LookRotation(Vector3.ProjectOnPlane(mine ? t.forward : look * Vector3.forward, Vector3.up)); W("lies at " + Vector3.Distance(at, me.Position()).ToString("0.0") + " m, off your view by " + Vector3.Angle(ahead * Vector3.forward, look * Vector3.forward).ToString("0") + " degrees, " + p.name + " at " + at.ToString("F1") + ", seen " + p.GetComponent<MeshRenderer>().enabled + ", moving " + p.enabled + ", scale " + t.lossyScale.ToString("F2"));
                if (k == 0) { yield return Side(eye, at + ahead * new Vector3(.35f, .25f, .8f), at, n + "-c-front"); yield return Side(eye, at + ahead * new Vector3(-.4f, .35f, -.7f), at, n + "-c-back"); }
                // k = 0: three soldiers, then the firing device. k = 1: one is set down in front of the mine and must set it off.
                var foes = ActorManager.instance.actors.Where(x => x != null && x != me && x.team != me.team).Take(k == 0 ? 3 : 1).ToArray(); var spots = k == 1 ? new[] { new Vector3(0f, 0f, 5f) } : mine ? new[] { new Vector3(0f, 0f, 12f), new Vector3(9f, 0f, 2f), new Vector3(1f, 0f, -9f) } : new[] { new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, 14f), new Vector3(24f, 0f, 0f) };
                me.SetHealth(5000f);
                if (mine) { RaycastHit b; var back = at + ahead * new Vector3(-4f, 0f, -10f); if (Physics.Raycast(back + Vector3.up * 20f, Vector3.down, out b, 50f, 1)) back = b.point; ctrl.SetPositionAndRotation(back + Vector3.up * .3f, ahead); Face(ctrl, ahead); }      // out of its own blast
                yield return new WaitForSeconds(mine ? 3f : .5f); for (int q = 0; q < foes.Length; q++) { if (!foes[q].dead) foes[q].KillSilently(); var g = at + ahead * spots[q]; RaycastHit h; if (Physics.Raycast(g + Vector3.up * 20f, Vector3.down, out h, 50f, 1)) g = h.point; foes[q].SpawnAt(g + Vector3.up * .2f, look); }
                if (k == 0) { aim = true; yield return new WaitForSeconds(.6f); yield return Shot(n + "-d-device"); fire = true; yield return new WaitForSeconds(.1f); fire = false; for (int q = 1; q < 5; q++) { yield return Shot(n + "-e-blast-" + q); yield return new WaitForSeconds(.12f); } aim = false; } else { yield return new WaitForSeconds(.5f); yield return Shot(n + "-f-tripped"); }
                yield return new WaitForSeconds(.5f); for (int q = 0; q < foes.Length; q++) W("soldier at " + spots[q] + ": " + (foes[q].dead ? "dead" : "health " + foes[q].health.ToString("0"))); W("gone off: " + (p == null || !p.GetComponent<MeshRenderer>().enabled) + ", your health " + me.health.ToString("0") + ", left " + w.ammo + "/" + w.spareAmmo); yield return Shot(n + "-g-next-" + k); yield return new WaitForSeconds(1f);
            }
        }
        Destroy(eye.gameObject);
    }

    static void Face(FpsActorController c, Quaternion look)
    {
        var m = c.controller.m_MouseLook; AccessTools.Field(m.GetType(), "m_CharacterTargetRot").SetValue(m, look); AccessTools.Field(m.GetType(), "m_CameraTargetRot").SetValue(m, Quaternion.identity);
    }
    static string Ready(Actor me, Weapon w) { return "fallen " + me.fallenOver + ", dead " + me.dead + ", in hand " + (me.activeWeapon != null ? me.activeWeapon.displayName : "nothing") + (w == null ? ", weapon gone" : ", shown " + w.gameObject.activeInHierarchy + ", can fire " + w.CanFire() + ", aiming " + w.aiming + ", reloading " + w.reloading + ", ammo " + w.ammo + "/" + w.spareAmmo); }

    // The Javelin: carried, every view of its sight, the lock closing in, the shot, the flight from behind it, what is left of the tank, the next missile.
    IEnumerator Javelin(int nr, bool top, Vector3 from)
    {
        aim = fire = prone = false; W("--- " + nr + ": Javelin, " + (top ? "top" : "direct")); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var type = AccessTools.TypeByName("RavenfieldController.Javelin");
        var e = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Javelin"); if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
        // A direction with open ground and free sight to 260 m.
        var look = Quaternion.identity; var at = from; bool found = false; RaycastHit h;
        foreach (float far in new[] { 260f, 220f, 180f, 120f }) for (int a = 0; a < 360 && !found; a += 5)
        {
            look = Quaternion.Euler(0f, a, 0f); var q = from + look * Vector3.forward * far; if (!Physics.Raycast(q + Vector3.up * 150f, Vector3.down, out h, 400f, 1) || h.normal.y < .95f) continue; at = h.point;
            found = !Physics.Linecast(from + Vector3.up * 1.6f, at + Vector3.up * 1.5f, 1) && !Physics.Linecast(from + Vector3.up * 1.2f, at + Vector3.up * 3f, 1); if (found) W("tank " + far + " m away at " + a + " degrees");
        }
        if (!found) { W("no free sight from the spawn point"); yield break; }
        var tank = Instantiate(ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Tank], at + Vector3.up * .5f, look * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>();
        me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
        yield return new WaitForSeconds(.5f); yield return Shot(nr + "-a-raising"); yield return new WaitForSeconds(2.5f);
        var w = me.activeWeapon; if (w == null) { W("no weapon"); yield break; }
        var c = w.configuration; W(w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo + ", reload " + c.reloadTime + ", ours: " + AccessTools.Property(type, "InHand").GetValue(null)); if (w.targetTracker != null) { W("locks empty vehicles: " + w.targetTracker.lockOntoEmptyVehicles); w.targetTracker.lockOntoEmptyVehicles = true; } else W("NO TRACKER");
        foreach (var r in w.GetComponentsInChildren<Renderer>(true)) if (r.enabled && r.name.StartsWith("Reloaded") && !r.isVisible) W("  not seen: " + r.name);
        if ((bool)AccessTools.Property(type, "Top").GetValue(null) != top) AccessTools.Method(type, "Switch").Invoke(null, null);
        yield return Shot(nr + "-b-hip"); Aim(ctrl, tank); aim = true;
        float t = 0f; while (t < .25f) { t += Time.deltaTime; yield return null; } yield return Shot(nr + "-c-coming-up");
        while (t < 1.2f) { Aim(ctrl, tank); t += Time.deltaTime; yield return null; } W("looking: " + AccessTools.Property(type, "Looking").GetValue(null) + ", fov " + ctrl.fpCamera.fieldOfView + ", target " + (w.targetTracker != null && w.targetTracker.HasVehicleTarget())); yield return Shot(nr + "-d-wide");
        var zoom = AccessTools.Field(type, "zoom").GetValue(null); var step = AccessTools.Method(zoom.GetType(), "Step");
        step.Invoke(zoom, new object[] { 1 }); for (t = 0f; t < .6f; t += Time.deltaTime) { Aim(ctrl, tank); yield return null; } yield return Shot(nr + "-e-narrow");
        step.Invoke(zoom, new object[] { -1 }); step.Invoke(zoom, new object[] { -1 }); for (t = 0f; t < .6f; t += Time.deltaTime) { Aim(ctrl, tank); yield return null; } yield return Shot(nr + "-f-day");
        step.Invoke(zoom, new object[] { 1 }); for (t = 0f; t < 4f && !(w.targetTracker != null && w.targetTracker.TargetIsLocked()); t += Time.deltaTime) { Aim(ctrl, tank); yield return null; } W("locked: " + (w.targetTracker != null && w.targetTracker.TargetIsLocked()) + " after " + t.ToString("0.0") + " s more"); yield return Shot(nr + "-g-locked");
        float sum = 0f; for (int q = 0; q < 60; q++) { Aim(ctrl, tank); yield return null; sum += Time.unscaledDeltaTime; } W("frame in the heat view " + (sum / 60f * 1000f).ToString("0.0") + " ms");
        float had = tank.health; fire = true; yield return null; yield return null; fire = false; var m = FindObjectsOfType<TargetSeekingMissile>().FirstOrDefault(); W("missile: " + (m != null ? m.name : "none")); yield return Shot(nr + "-h-fired");
        var last = Vector3.zero; float high = 0f, flew = 0f; bool shot1 = false, shot2 = false; var cam = new GameObject("chase").AddComponent<Camera>(); cam.CopyFrom(ctrl.fpCamera); cam.fieldOfView = 50f; cam.depth = 50f; cam.enabled = false; aim = false;
        while (m != null && m.enabled && flew < 12f)
        {
            last = m.transform.position; high = Mathf.Max(high, last.y - from.y); cam.transform.position = m.transform.position - m.transform.forward * 3f + Vector3.up * .8f; cam.transform.rotation = m.transform.rotation;
            if (flew > .25f && !shot1) { shot1 = true; cam.enabled = true; yield return null; yield return Shot(nr + "-i-flight"); cam.enabled = false; yield return null; yield return Shot(nr + "-j-launcher-away"); } else if (flew > 2f && !shot2) { shot2 = true; cam.enabled = true; yield return null; yield return Shot(nr + "-k-flight"); cam.enabled = false; }
            flew += Time.deltaTime; yield return null;
        }
        string near = string.Join(", ", Physics.OverlapSphere(last, 3f).Select(x => x.name).Distinct().Take(6).ToArray()); W("ended " + Vector3.Distance(from, last).ToString("0") + " m out, " + (last.y - from.y).ToString("0.0") + " m above the start, beside: " + near);
        W("flew " + flew.ToString("0.0") + " s, highest " + high.ToString("0") + " m; tank " + had + " to " + (tank != null ? tank.health.ToString("0") : "gone") + ", dead " + (tank == null || tank.dead)); Destroy(cam.gameObject);
        float s = 0f; while ((w.reloading || w.ammo == 0) && s < 8f) { yield return null; s += Time.deltaTime; } W("next missile " + s.ToString("0.0") + " s later, ammo " + w.ammo + "/" + w.spareAmmo); yield return Shot(nr + "-l-loaded");
        aim = true; yield return new WaitForSeconds(1f); yield return Shot(nr + "-m-wreck-in-heat"); aim = false; yield return new WaitForSeconds(.6f);
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 40f; o.depth = 50f; o.nearClipPlane = .05f;
        foreach (var r in me.weaponImposterRenderers.ContainsKey(w) ? me.weaponImposterRenderers[w] : new Renderer[0]) if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        var at0 = me.CenterPosition(); o.transform.position = at0 + look * new Vector3(-2f, .6f, 1.5f); o.transform.LookAt(at0 + Vector3.up * .3f); yield return null; yield return Shot(nr + "-n-outside"); Destroy(o.gameObject); if (tank != null) Destroy(tank.gameObject);
    }
    // The AT4: carried, aimed at a tank 200 m away (the distance its sights are set for), the shot, the rocket from behind, the tube thrown away and the next one coming up, the second shot.
    IEnumerator At4(int nr, string build, Vector3 from)
    {
        aim = fire = prone = false; W("--- " + nr + ": " + build); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
        bool six = build.StartsWith("m32:");        // the M32: its sight is set for 100 m; first two rounds to load, then all six
        var e = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == (build.StartsWith("shmel:") ? "Reloaded RPO-A Shmel" : six ? "Thumper" : build.StartsWith("rpg7:") ? "Carl Gustav" : "SMAW")); if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
        var look = Quaternion.identity; var at = from; bool found = false; RaycastHit h;
        foreach (float far in six || build.StartsWith("shmel:") ? new[] { 100f, 110f, 90f } : new[] { 200f, 160f, 120f, 240f }) for (int a = 0; a < 360 && !found; a += 5)
        {
            look = Quaternion.Euler(0f, a, 0f); var q = from + look * Vector3.forward * far; if (!Physics.Raycast(q + Vector3.up * 150f, Vector3.down, out h, 400f, 1) || h.normal.y < .95f) continue; at = h.point;
            found = !Physics.Linecast(from + Vector3.up * 1.6f, at + Vector3.up * 1.5f, 1); if (found) W("tank " + far + " m away at " + a + " degrees");
        }
        if (!found) { W("no free sight from the spawn point"); yield break; }
        var tank = Instantiate(ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Tank], at + Vector3.up * .5f, look * Quaternion.Euler(0f, 90f, 0f)).GetComponent<Vehicle>();
        me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
        yield return new WaitForSeconds(.5f); yield return Shot(nr + "-a-raising"); yield return new WaitForSeconds(2.5f);
        var w = me.activeWeapon; if (w == null) { W("no weapon"); yield break; }
        var c = w.configuration; var hands = ctrl.fpViewModelCamera; W(w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo + ", reload " + c.reloadTime + ", round " + c.projectilePrefab.name + ", muzzle " + hands.transform.InverseTransformPoint(c.muzzles[0].position).ToString("F3"));
        foreach (var r in w.GetComponentsInChildren<Renderer>(true)) if (r.enabled && r.name.StartsWith("Reloaded") && !r.isVisible) W("  not seen: " + r.name);
        yield return Shot(nr + "-b-hip"); LeftHand(w, "first"); float t = 0f;
        for (int n = 1; n <= (build.Contains("pg7,") ? 3 : 2); n++)
        {
            aim = true; for (t = 0f; t < 1.2f; t += Time.deltaTime) { Aim(ctrl, tank); yield return null; } W("aimed: gun shift " + w.transform.localPosition.ToString("F4") + ", main fov " + ctrl.fpCamera.fieldOfView); yield return Shot(nr + "-c" + n + "-aiming");
            float had = tank.health; fire = true; yield return null; yield return null; fire = false; var m = FindObjectsOfType<ExplodingProjectile>().FirstOrDefault(x => x.enabled); W("rocket: " + (m != null ? m.name + ", ours " + string.Join(", ", m.GetComponentsInChildren<MeshFilter>().Where(x => x.sharedMesh != null).Select(x => x.sharedMesh.name).ToArray()) : "none")); yield return Shot(nr + "-d" + n + "-fired");
            var last = Vector3.zero; float flew = 0f; bool seen = false; var cam = new GameObject("chase").AddComponent<Camera>(); cam.CopyFrom(ctrl.fpCamera); cam.fieldOfView = 40f; cam.depth = 50f; cam.enabled = false; aim = false;
            while (m != null && m.enabled && flew < 5f)
            {
                last = m.transform.position; if (flew > .1f && !seen) { seen = true; cam.transform.position = last - m.transform.forward * 2.5f + Vector3.up * .5f; cam.transform.rotation = m.transform.rotation; cam.enabled = true; yield return null; yield return Shot(nr + "-e" + n + "-flight"); cam.enabled = false; }
                flew += Time.deltaTime; yield return null;
            }
            Destroy(cam.gameObject); W("flew " + flew.ToString("0.00") + " s, ended " + Vector3.Distance(from, last).ToString("0") + " m out, " + (tank != null ? (last - tank.targetLockPoint.position).ToString("F1") + " from the tank's middle; tank " + had + " to " + tank.health.ToString("0") + ", dead " + tank.dead : "tank gone"));
            if (six) w.ammo = n == 1 ? 4 : 0; if (!w.reloading && (six || w.ammo == 0)) w.Reload(); W("reloading " + w.reloading); float s = 0f; int k = 0;
            foreach (float when in six ? (n == 1 ? new[] { .2f, .4f, .6f, .8f, 1f, 1.15f, 1.3f, 1.5f, 1.7f, 1.9f, 2.1f, 2.3f, 2.5f, 2.7f, 2.9f } : new[] { .5f, 1f, 1.5f, 2f, 2.5f, 3f, 3.5f, 4f, 4.5f, 4.8f, 5f, 5.2f, 5.4f }) : build.StartsWith("rpg7:") ? new[] { .1f, .3f, .55f, 1f, 1.4f, 1.9f, 2.2f, 2.6f, 2.9f, 3.15f, 3.4f, 3.7f, 4f, 4.3f } : new[] { .2f, .45f, .6f, .74f, .9f, 1.2f, 1.5f, 1.8f, 2.2f, 2.7f }) { while (s < when) { yield return null; s += Time.deltaTime; } yield return Shot(nr + "-f" + n + "-next-" + k++.ToString("00")); W("  " + s.ToString("0.00") + " s: gun " + hands.transform.InverseTransformPoint(w.GetComponentsInChildren<Transform>(true).First(x => x.name == "Hand.R").position).ToString("F2")); }
            while ((w.reloading || w.ammo == 0) && s < 8f) { yield return null; s += Time.deltaTime; } W("next tube after " + s.ToString("0.00") + " s, ammo " + w.ammo + "/" + w.spareAmmo); yield return Shot(nr + "-g" + n + "-loaded"); LeftHand(w, "after change " + n); if (tank == null || tank.dead) break;
        }
        var drop = GameObject.Find("Reloaded empty tube"); W("empty tube: " + (drop != null ? drop.transform.position.ToString("F2") + ", player " + me.Position().ToString("F2") : "none"));
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 40f; o.depth = 50f; o.nearClipPlane = .05f;
        foreach (var r in me.weaponImposterRenderers.ContainsKey(w) ? me.weaponImposterRenderers[w] : new Renderer[0]) if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        var at0 = me.CenterPosition(); foreach (var side in new[] { new Vector3(-2.2f, .6f, 1.5f), new Vector3(2.4f, .9f, 1.2f) }) { o.transform.position = at0 + look * side; o.transform.LookAt(at0 + Vector3.up * .1f); yield return null; yield return Shot(nr + "-h-outside-" + (side.x < 0f ? "left" : "right")); }
        Destroy(o.gameObject); float sum = 0f; for (int q = 0; q < 90; q++) { yield return null; sum += Time.unscaledDeltaTime; } W("frame " + (sum / 90f * 1000f).ToString("0.0") + " ms"); Remove(tank);
    }
    // The Stinger, a skin on the HYDRA: carried, at the sight, the next one coming up, and from outside.
    IEnumerator Stinger(Vector3 from)
    {
        aim = fire = prone = false; W("--- stinger"); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller; var e = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Hydra"); if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
        var look = Quaternion.Euler(0f, 40f, 0f); me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
        yield return new WaitForSeconds(.5f); yield return Shot("stinger-a-raising"); yield return new WaitForSeconds(2.5f); var w = me.activeWeapon; if (w == null) { W("no weapon"); yield break; }
        W(w.name + " / " + w.displayName + " ammo " + w.ammo + "/" + w.spareAmmo + ", lock " + (w.targetTracker != null) + ", round " + w.configuration.projectilePrefab.name); LeftHand(w, "carried"); yield return Shot("stinger-b-hip");
        aim = true; yield return new WaitForSeconds(1f); yield return Shot("stinger-c-sight"); aim = false; yield return new WaitForSeconds(.8f);
        w.ammo = 0; w.Reload(); float s = 0f; foreach (float when in new[] { .2f, .6f, 1f, 1.5f, 2f, 2.6f }) { while (s < when) { yield return null; s += Time.deltaTime; } yield return Shot("stinger-d-next-" + when.ToString("0.0")); } while (w.reloading && s < 8f) { yield return null; s += Time.deltaTime; } W("next one after " + s.ToString("0.0") + " s, ammo " + w.ammo + "/" + w.spareAmmo); yield return Shot("stinger-e-loaded");
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(ctrl.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 40f; o.depth = 50f; o.nearClipPlane = .05f;
        foreach (var r in me.weaponImposterRenderers.ContainsKey(w) ? me.weaponImposterRenderers[w] : new Renderer[0]) if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        var at0 = me.CenterPosition(); foreach (var side in new[] { new Vector3(-2.2f, .6f, 1.5f), new Vector3(2.4f, .9f, 1.2f) }) { o.transform.position = at0 + look * side; o.transform.LookAt(at0 + Vector3.up * .1f); yield return null; yield return Shot("stinger-f-outside-" + (side.x < 0f ? "left" : "right")); } Destroy(o.gameObject);
    }
    // The Igla, the same skin on an enemy: the HYDRA in an enemy's hands, from outside.
    IEnumerator Igla(Vector3 from)
    {
        W("--- igla"); var e = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Hydra"); var look = Quaternion.Euler(0f, 40f, 0f);
        var him = ActorManager.instance.CreateAIActor(1 - GameManager.PlayerTeam()); him.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { gear1 = e }); yield return new WaitForSeconds(2f);
        var w = him.weapons.FirstOrDefault(x => x != null); if (w == null) { W("no weapon"); yield break; } him.SwitchWeapon(w.slot); yield return new WaitForSeconds(1.5f);
        W(w.name + " / " + w.displayName + ", lock " + (w.targetTracker != null) + ", piece " + string.Join(",", w.GetComponentsInChildren<MeshFilter>(true).Select(x => x.name + ":" + (x.sharedMesh != null ? x.sharedMesh.vertexCount + " " + x.sharedMesh.bounds.size.ToString("F2") : "none")).ToArray()));
        var o = new GameObject("outside").AddComponent<Camera>(); o.CopyFrom(LocalPlayer.controller.fpCamera); o.cullingMask = ~(1 << 5 | 1 << 18); o.fieldOfView = 40f; o.depth = 50f; o.nearClipPlane = .05f;
        foreach (var side in new[] { new Vector3(-2.2f, .6f, 1.5f), new Vector3(2.4f, .9f, 1.2f), new Vector3(-1.6f, .7f, -2.2f) }) { var at0 = him.CenterPosition(); var turn = Quaternion.Euler(0f, him.controller.FacingDirection() == Vector3.zero ? 40f : Quaternion.LookRotation(him.controller.FacingDirection()).eulerAngles.y, 0f); o.transform.position = at0 + turn * side; o.transform.LookAt(at0 + Vector3.up * .1f); yield return null; yield return Shot("igla-" + (side.z < 0f ? "behind" : side.x < 0f ? "left" : "right")); } Destroy(o.gameObject); if (!him.dead) him.KillSilently();
    }
    // One of our planes flying past (GUNLAB=plane-an26, plane-a10): four pictures from the ground where a soldier stands, zoomed in on it, and three from right beside it.
    IEnumerator Fly(string id, Vector3 from)
    {
        W("--- plane " + id); Park(from); var types = AccessTools.TypeByName("RavenfieldController.PlaneSpec"); var spec = AccessTools.Field(types, id == "a10" ? "A10" : "An26").GetValue(null);
        var prefab = (GameObject)AccessTools.Method(AccessTools.TypeByName("RavenfieldController.So06Support"), "Plane").Invoke(null, null); if (prefab == null) { W("NO PLANE"); yield break; }
        try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
        var main = GameManager.GetMainCamera(); var cam = new GameObject("plane lab").AddComponent<Camera>(); if (main != null) cam.CopyFrom(main); cam.depth = 90f; cam.nearClipPlane = .3f; cam.farClipPlane = 3000f;
        var plane = Instantiate(prefab, stand, facing); AccessTools.Method(AccessTools.TypeByName("RavenfieldController.OwnPlanes"), "Dress").Invoke(null, new[] { plane, spec }); float s = 0f; var show = plane.GetComponent<AirdropAnimation>();
        foreach (var r in plane.GetComponentsInChildren<MeshRenderer>()) W("  " + (r.enabled ? "seen" : "hidden") + ": " + r.name + ", " + r.bounds.size.ToString("0.0") + " m, " + r.sharedMaterial.name);
        W(plane.GetComponentsInChildren<MeshRenderer>().Any(r => r.name.StartsWith("Reloaded")) ? "ok, ours" : "FAILED, the game's plane");
        var at = stand + facing * Vector3.right * 40f + Vector3.up * 1.7f; var views = new[] { new { T = 7f, P = at, Near = false }, new { T = 9f, P = at, Near = false }, new { T = 10f, P = at, Near = false }, new { T = 11.5f, P = at, Near = false }, new { T = 12.5f, P = new Vector3(18f, -9f, 24f), Near = true }, new { T = 13.5f, P = new Vector3(-26f, 7f, 4f), Near = true }, new { T = 14.5f, P = new Vector3(8f, -14f, -26f), Near = true } }; int n = 0;
        foreach (var v in views)
        {
            while (s < v.T && plane != null) { yield return null; s += Time.deltaTime; } if (plane == null) { W("FAILED, gone after " + s + " s"); break; }
            var on = show.flightParent; cam.transform.position = v.Near ? on.TransformPoint(v.P) : v.P; cam.transform.LookAt(on.position); cam.fieldOfView = v.Near ? 55f : Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Atan(20f / Vector3.Distance(v.P, on.position)), 4f, 50f);
            W("  " + s.ToString("0.0") + " s: " + (on.position - stand).ToString("0") + " from where it drops"); yield return Shot("plane-" + id + "-" + ++n); s += Time.deltaTime;
        }
        Destroy(cam.gameObject); while (plane != null && s < 32f) { yield return null; s += Time.deltaTime; } W(plane == null ? "ok, gone after " + s.ToString("0") + " s" : "FAILED, still there");
    }
    // An enemy with a Shmel and you in a building (GUNLAB=shmel-house, only on one of our own maps). First you stay: he has to warn, aim at least 5 s and fire. Then you step out
    // after 2.5 s: no shot may come. You can't die here; what the blast would have taken from you is written down.
    IEnumerator ShmelHouse(Vector3 from)
    {
        quiet = false; aim = fire = prone = false; W("--- shmel-house"); var me = LocalPlayer.actor; var all = WeaponManager.instance.allWeapons; var ak = all.First(x => x.prefab != null && x.prefab.name == "AK"); var smaw = all.First(x => x.prefab != null && x.prefab.name == "SMAW");
        foreach (var x in ActorManager.instance.actors.ToList()) if (x != null && x != me && x.aiControlled && !x.dead) x.KillSilently();
        Vector3 inside = Vector3.zero, stands = Vector3.zero, outside = Vector3.zero; RaycastHit h; var dice = new System.Random(7); int tries = 0;
        for (; tries < 60000 && stands == Vector3.zero; tries++)
        {
            if (tries % 300 == 299) yield return null;
            var near = ActorManager.instance.spawnPoints[dice.Next(ActorManager.instance.spawnPoints.Length)].transform.position; var q = near + new Vector3((float)dice.NextDouble() * 160f - 80f, 1.5f, (float)dice.NextDouble() * 160f - 80f);
            if (!Physics.Raycast(q, Vector3.down, out h, 6f, 1) || h.normal.y < .95f) continue; var p = h.point; RaycastHit up; if (!Physics.Raycast(p + Vector3.up, Vector3.up, out up, 5f, 1) || up.distance < 1.2f || Physics.CheckSphere(p + Vector3.up, .5f, 1)) continue;
            for (int k = 0; k < 24 && stands == Vector3.zero; k++)
            {
                var way = Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward; RaycastHit g; if (!Physics.Raycast(p + way * 90f + Vector3.up * 60f, Vector3.down, out g, 140f, 1) || g.normal.y < .9f) continue;
                if (Physics.Linecast(g.point + Vector3.up * 1.6f, p + Vector3.up * 1.2f, 8388609)) continue; RaycastHit o; var step = p + way * 12f; if (!Physics.Raycast(step + Vector3.up * 3f, Vector3.down, out o, 12f, 1) || Physics.Raycast(o.point + Vector3.up, Vector3.up, 12f, 1)) continue;
                inside = p; stands = g.point; outside = o.point;
            }
        }
        if (stands == Vector3.zero) { W("FAILED, no building with a free line found"); yield break; } W("house found after " + tries + " tries at " + inside.ToString("F1") + ", he stands " + Vector3.Distance(inside, stands).ToString("0") + " m away");
        foreach (bool leaves in new[] { true, false })
        {
            if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); } me.SpawnAt(inside + Vector3.up * .2f, Quaternion.LookRotation(Vector3.ProjectOnPlane(stands - inside, Vector3.up)), new WeaponManager.LoadoutSet { primary = ak }); try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); } yield return new WaitForSeconds(1f); me.health = 1e6f;
            AccessTools.Field(AccessTools.TypeByName("RavenfieldController.EnemyGuns"), "launchers").SetValue(null, 5); AccessTools.Field(AccessTools.TypeByName("RavenfieldController.EnemyShmel"), "free").SetValue(null, -1000f);
            var him = ActorManager.instance.CreateAIActor(1 - GameManager.PlayerTeam()); him.SpawnAt(stands + Vector3.up * .3f, Quaternion.LookRotation(Vector3.ProjectOnPlane(inside - stands, Vector3.up)), new WeaponManager.LoadoutSet { primary = ak, gear1 = smaw }); him.health = 1e6f; var ai = (AiActorController)him.controller; if (ai.squad == null) new Squad(new List<Actor> { him }, null, null, null, 0f) { allowRequestNewOrders = false, autoAssignNewOrders = false };
            ai.CancelPath(true); ai.OverrideDefaultMovement(); ai.DeactivateSlowTargetDetection(); var w = him.weapons.FirstOrDefault(x => x != null && x.name.Contains("Shmel")); if (w == null) { W("FAILED, he has no Shmel (own map? guns on?): " + string.Join(", ", him.weapons.Where(x => x != null).Select(x => x.name).ToArray())); yield break; }
            string tag = "shmel-house-" + (leaves ? "leave" : "stay"); float s = 0f, up = -1f, shot = -1f, lost = 0f; bool gone = false; int had = w.ammo; W(leaves ? "you leave after 2.5 s" : "you stay");
            while (s < 30f && (shot < 0f || s < shot + 5f) && (!gone || s < up + 20f))
            {
                if (up < 0f && him.activeWeapon == w) { up = s; W("  " + s.ToString("0.0") + " s: takes it up, marked " + him.IsHighlighted()); yield return Shot(tag + "-warning"); }
                if (leaves && !gone && up >= 0f && s > up + 2.5f) { gone = true; me.SetPositionAndRotation(outside + Vector3.up * .2f, me.transform.rotation); W("  " + s.ToString("0.0") + " s: you are outside"); }
                if (w.ammo < had && shot < 0f) { shot = s; W("  " + s.ToString("0.0") + " s: FIRES, " + (s - up).ToString("0.0") + " s after the warning"); } had = w.ammo; if (me.health < 1e6f - 1f) { lost += 1e6f - me.health; me.health = 1e6f; }
                yield return null; s += Time.deltaTime;
            }
            yield return Shot(tag + "-after"); W((leaves ? up >= 0f && shot < 0f ? "ok, no shot" : up < 0f ? "FAILED, never took it up" : "FAILED, fired though you had left" : shot < 0f ? "FAILED, never fired" : shot - up < 5f ? "FAILED, too soon" : "ok") + ", you would have lost " + lost.ToString("0") + " of 100, in hand now " + (him.activeWeapon != null ? him.activeWeapon.name : "nothing"));
            if (!him.dead) him.KillSilently(); yield return new WaitForSeconds(1f);
        }
        me.health = 100f;
    }
    // An enemy with a rifle and an Igla, and your helicopter with you in it, hanging in the air (GUNLAB=igla-heli): at 144 m, at 450 m, at 560 m (he must not fire), and one that is there before he notices anybody.
    // You stay alive and the helicopter whole; what counts is when he takes the launcher up, when he fires, and the pause until the next shot.
    IEnumerator IglaHeli(Vector3 from)
    {
        quiet = false;      /* the vehicle cases keep the enemy from firing, here he has to */ aim = fire = prone = false; W("--- igla-heli"); var me = LocalPlayer.actor; var all = WeaponManager.instance.allWeapons; var hydra = all.First(x => x.prefab != null && x.prefab.name == "Hydra"); var ak = all.First(x => x.prefab != null && x.prefab.name == "AK"); Park(from); var at = stand; var look = facing;
        var prefab = (GameObject)AccessTools.Method(AccessTools.TypeByName("RavenfieldController.OwnVehicles"), "Prefab").Invoke(null, new[] { SpecOf("blackhawk") }); if (prefab == null) { W("NO PREFAB"); yield break; }
        foreach (var x in ActorManager.instance.actors.ToList()) if (x != null && x != me && x.aiControlled && !x.dead) x.KillSilently();      // nobody else to aim at
        if (me.dead) { me.SpawnAt(at + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { primary = ak }); yield return new WaitForSeconds(1f); } try { LoadoutUi.Hide(); } catch (Exception x) { W("hide: " + x.Message); }
        foreach (var t in new[] { new { Name = "144 m", Meters = 144f, Calm = false, For = 45f }, new { Name = "450 m", Meters = 450f, Calm = false, For = 45f }, new { Name = "560 m", Meters = 560f, Calm = false, For = 25f }, new { Name = "144 m, calm for ten seconds", Meters = 144f, Calm = true, For = 45f } })
        {
            // the free direction: 20 degrees up, whatever way nothing stands between
            Vector3 eye = at + Vector3.up * 1.6f, over = Vector3.zero; for (int d = 0; d < 360 && over == Vector3.zero; d += 15) { var p = eye + Quaternion.Euler(-20f, d, 0f) * Vector3.forward * t.Meters; if (!Physics.Linecast(eye, p, 8392705)) over = p; } if (over == Vector3.zero) { W(t.Name + ": NO FREE LINE"); continue; }
            var heli = Instantiate(prefab, over, Quaternion.identity).GetComponent<Vehicle>(); heli.gameObject.SetActive(true); heli.GetComponent<Rigidbody>().isKinematic = true; yield return new WaitForSeconds(.5f); if (me.IsSeated()) me.LeaveSeat(false); bool sits = me.EnterSeat(heli.seats[0], true); me.health = 1e6f; heli.health = heli.maxHealth = 1e6f;
            var him = ActorManager.instance.CreateAIActor(1 - GameManager.PlayerTeam()); him.SpawnAt(at + Vector3.up * .3f, Quaternion.LookRotation(Vector3.ProjectOnPlane(over - at, Vector3.up)), new WeaponManager.LoadoutSet { primary = ak, gear1 = hydra }); var ai = (AiActorController)him.controller; if (ai.squad == null) new Squad(new List<Actor> { him }, null, null, null, 0f) { allowRequestNewOrders = false, autoAssignNewOrders = false };      // the game's search for targets fails on a soldier without a squad
            ai.CancelPath(true); ai.OverrideDefaultMovement();
            if (t.Calm) ai.ActivateSlowTargetDetection(0f); else ai.DeactivateSlowTargetDetection(); var w = him.weapons.FirstOrDefault(x => x != null && x.weaponEntry == hydra); if (w == null) { W("no Igla"); yield break; }
            float s = 0f, shot = -1f; int had = w.ammo; bool up = false, seen = false; W(t.Name + ": you sit in it " + sits + ", he has " + string.Join(", ", him.weapons.Where(x => x != null).Select(x => x.displayName).ToArray()) + ", in hand " + (him.activeWeapon != null ? him.activeWeapon.displayName : "nothing"));
            while (s < t.For && !him.dead && heli != null)
            {
                if (t.Calm && ai.slowTargetDetection && s > 10f) { ai.DeactivateSlowTargetDetection(); W("  " + s.ToString("0.0") + " s: notices"); }
                if (!seen && ai.HasSpottedTarget()) { seen = true; W("  " + s.ToString("0.0") + " s: has a target, " + ai.target.name); }
                if (him.activeWeapon == w != up) { up = !up; W("  " + s.ToString("0.0") + " s: " + (up ? "takes the Igla up" : "puts it away")); if (up) yield return Shot("igla-heli-" + t.Meters.ToString("0") + (t.Calm ? "-calm" : "") + "-up"); }
                if (w.ammo < had) { W("  " + s.ToString("0.0") + " s: FIRES" + (shot >= 0f ? ", " + (s - shot).ToString("0.0") + " s after the last one" : "")); shot = s; yield return Shot("igla-heli-" + t.Meters.ToString("0") + (t.Calm ? "-calm" : "") + "-fires"); } had = w.ammo; yield return null; s += Time.deltaTime;
            }
            W(t.Name + ": " + (t.Meters > 500f ? shot < 0f ? "ok, never fired" : "FAILED, fired from too far" : shot >= 0f ? "ok" : "FAILED, never fired") + ", helicopter lost " + (heli != null ? (heli.maxHealth - heli.health).ToString("0") : "everything") + ", you " + (me.dead ? "FAILED, died" : !me.IsSeated() ? "FAILED, out of the seat" : me.health < 1e6f ? "FAILED, lost " + (1e6f - me.health).ToString("0") : "unhurt"));
            if (!him.dead) him.KillSilently(); me.LeaveSeat(false); Remove(heli); yield return new WaitForSeconds(1f);
        }
        me.health = 100f;
    }
    // Where the left hand is beside the right one, and how far it is off its wrist: both have to be the same after every reload.
    void LeftHand(Weapon w, string when)
    {
        var all = w.GetComponentsInChildren<Transform>(true); Transform l = all.FirstOrDefault(x => x.name == "Hand.L"), r = all.FirstOrDefault(x => x.name == "Hand.R"); if (l == null || r == null) { W("no hands"); return; }
        W("left hand, " + when + ": " + w.transform.InverseTransformVector(l.position - r.position).ToString("F3") + ", off its wrist " + l.localPosition.ToString("F4") + ", turned " + l.localEulerAngles.ToString("F1"));
    }
    static void Aim(FpsActorController c, Vehicle v)
    {
        if (v == null) return; var e = Quaternion.LookRotation(v.targetLockPoint.position - c.fpCamera.transform.position).eulerAngles; var m = c.controller.m_MouseLook;
        AccessTools.Field(m.GetType(), "m_CharacterTargetRot").SetValue(m, Quaternion.Euler(0f, e.y, 0f)); AccessTools.Field(m.GetType(), "m_CameraTargetRot").SetValue(m, Quaternion.Euler(e.x, 0f, 0f));
    }

    IEnumerator Run()
    {
        var p = GameModeParameters.GetDefault(); p.configuration.SetInt("countTeam0", 1); p.configuration.SetInt("countTeam1", 1); if (Environment.GetEnvironmentVariable("GUNLAB_NIGHT") != null) p.nightMode = true;
        var asked = Environment.GetEnvironmentVariable("GUNLAB"); if (asked != null && asked.Split(',').Contains("screens-vehicles")) { yield return Screens(); if (asked == "screens-vehicles") yield break; }
        W("starting Dustbowl"); GameManager.StartLevel(MapEntryData.CreateBasicBuiltIn("Dustbowl"), p);
        float t0 = Time.realtimeSinceStartup; while (!GameManager.instance.ingame && Time.realtimeSinceStartup - t0 < 120f) yield return null;
        yield return new WaitForSecondsRealtime(8f);
        var kit = AccessTools.TypeByName("RavenfieldController.GunKit"); var made = AccessTools.TypeByName("RavenfieldController.GunBuild");
        var parse = AccessTools.Method(made, "Parse"); var build = AccessTools.Property(kit, "Build");
        var builds = new[] {
            "holo,hider,carbine,none,none,30,light,black", "carry,hider,carbine,none,none,p30,light,black", "reddot,hider,carbine,vgrip,laser,30,light,black",
            "combat,hider,carbine,launcher,light,30,light,black", "scope,silencer,long,bipod,none,20,precision,desert", "irons,brake,long,agrip,none,drum,light,woodland",
            "holo,hider,short,m26,both,p30,light,black", "reddot,hider,carbine,m320,laser,p30,light,black", "combat,hider,long,m26,light,30,wide,tan",
            "the game's own PATRIOT", "the game's own PATRIOT GL",        // 10 and 11: to compare with, only when asked for
            "m21:art,m14hider,m21,none,none,m14,walnut,own,own", "m21:m14irons,m14hider,m21,none,none,m14short,walnut,own,own", "m21:holo,m14silencer,m21,bipod,both,m14,marksman,own,own", "m21:combat,m14hider,m21,m26,laser,m14,marksman,woodland,gun", "m21:scope,m14hider,m21,launcher,none,m14,walnut,own,own",        // 12 to 16: the M21, on the SIGNAL DMR
            "m21:m3a,m14hider,m21,bipod,none,m14,marksman,own,own", "m21:mk5,m14hider,m21,bipod,none,m14,marksman,own,own", "m21:atacr,m14hider,m21,bipod,none,m14,marksman,own,own",        // 17 to 19: long range scopes
            "micro,hider,carbine,vgrip,none,p30,light,black", "holomag,hider,carbine,none,none,p30,light,black", "specter,hider,carbine,none,none,30,light,black", "m21:holomag,m14hider,m21,m26,none,m14,marksman,own,own",        // 20 to 23: small dot, magnifier, SpecterDR, magnifier with the shotgun
            "m249:m249irons,hider,m249,none,none,box,m249,black,own", "m249:combat,hider,m249,vgrip,laser,box,m249,black,own", "m249:holo,silencer,m249short,agrip,both,pouch,para,black,own", "m249:holomag,brake,m249,none,light,box,m249,tan,sand",
            "m17:m17irons,m17muzzle,m17,none,none,m17mag,m17tan,own,own", "m17:pistoldot,m17muzzle,m17,none,pistollight,m17mag,m17tan,own,own", "m17:pistoldot,pistolsilencer,m17,none,pistollaser,m17long,m17black,night,black", "m17:m17irons,pistolsilencer,m17,none,pistollight,m17mag,m17black,black,black",
            "javelin:top", "javelin:direct",
            "ak:akirons,akbrake,ak,none,none,ak30,aksolid,black,own", "ak:kobra,akbrake,akwood,none,none,akrust,akwood,black,own", "ak:akirons,akbooster,aksu,none,none,akrust,akfold,black,own", "ak:kobra,pbs4,aksublack,akgrip,akboth,ak30,akfold,black,own",
            "ak:pso,akbrake,akwood,none,none,akrust,akwood,black,own", "ak:kashtan,akbrake,ak,akgrip,aklaser,ak45,aksolid,olive,own", "ak:holo,aksilencer,ak,vgrip,both,ak30,akfold,black,own",
            "m107:mk5,m107brake,m107,none,none,m107mag,m107stock,black,own", "m107:m107irons,m107round,m107short,none,none,m107five,m107stock,tan,own", "m107:holo,m107silencer,m107,none,none,m107mag,m107leg,woodland,gun",
            "mp5:mp5irons,mp5muzzle,mp5,none,none,mp5mag,mp5a3,black,own", "mp5:mp5irons,mp5muzzle,mp5sd,none,none,mp5mag,mp5a2,black,own", "mp5:mp5irons,mp5muzzle,mp5k,none,none,mp5short,mp5cap,black,own",
            "mp5:mp5dot,mp5silencer,mp5,none,mp5light,mp5dual,mp5in,black,own", "mp5:mp5scope,mp5muzzle,mp5slim,none,none,mp5mag,mp5a2,olive,own", "mp5:holo,mp5silencer,mp5k,vgrip,both,mp5mag,mp5in,tan,gun",
            "skorpion:skirons,skmuzzle,skorpion,none,none,sk20,skfold,black,own", "skorpion:skirons,sksilencer,skorpion,none,sklaser,sk30,skoutblack,black,own", "skorpion:micro,skmuzzle,skorpion,none,sklight,sk10,skout,olive,gun",
            "m590:m590ghost,m590muzzle,m590,none,none,m590none,m590stock,black,own", "m590:holo,m590silencer,m590stub,none,both,m590six,m590carbine,tan,own", "m590:micro,m590breacher,m590wood,none,m590laser,m590none,m590walnut,black,own", "m590:m590ghost,m590muzzle,m590,m590bayonet,none,m590six,m590pistol,black,own",
            "at4:at4irons,at4muzzle,at4,none,none,at4round,at4stock,own,own", "at4:reddot,at4muzzle,at4,none,none,at4round,at4stock,own,own", "at4:holo,at4muzzle,at4,none,none,at4round,at4stock,woodland,own",
            "rpg7:pgo,rpgmuzzle,rpg7,none,none,pg7,rpgsling,own,own", "rpg7:rpgirons,rpgmuzzle,rpg7,none,none,pg7vr,rpgsling,own,own", "rpg7:holo,rpgmuzzle,rpg7,none,none,og7,rpgsling,own,own", "rpg7:reddot,rpgmuzzle,rpg7,none,none,tbg7,rpgsling,black,own",
            "m240:m240irons,m240hider,m240,none,none,soft100,m240,black,own", "m240:pas13,m240hider,m240,vgrip,laser,soft100,m240,black,own", "m240:mgo,m240hider,m240,none,both,can200,m240,tan,sand", "m240:holo,m240silencer,m240short,agrip,light,belt50,m240slide,black,own",
            "m16:combat,hider,m16,none,none,30,m16,black,gray", "m16:carry,hider,m16round,m16bayonet,none,30,m16,black,gray", "m16:combat,hider,m16,launcher,laser,30,m16,black,gray", "m16:holomag,silencer,m16,vgrip,both,p30,light,night,gun", "m16:combat,hider,m16bare,none,none,30,m16,black,gray",
            "svd:pso,svdhider,svd,none,none,svd10,svdwood,black,own", "svd:svdirons,svdhider,svd,svdbayonet,none,svd10,svdwood,black,own", "svd:posp,svdsilencer,svdblack,svdbipod,none,svd20,svdblack,black,own", "svd:kobra,svdcone,svds,akgrip,akboth,svd10,svdfold,black,own", "svd:mk5,svdhider,svdblack,svdbipod,none,svd10,svdblack,olive,own",
            "rpd:rpdirons,rpdnut,rpd,rpdbipod,none,rpddrum,rpdwood,black,own", "rpd:rpdirons,rpdnut,rpdshort,none,none,rpdbelt,rpdwood,black,own", "rpd:kashtan,rpdnut,rpd,rpdbipod,none,rpdbag,rpdwood,black,own", "rpd:kobra,rpdnut,rpdshortblack,akgrip,akboth,rpddrum,rpdfold,black,own", "rpd:pso,rpdsilencer,rpdblack,rpdbipod,none,rpddrum,rpdblack,night,gun",
            "pm:pmirons,pmmuzzle,pm,none,none,pm8,pmbrown,black,own", "pm:pistoldot,pmmuzzle,pm,none,pmlight,pm8,pmwood,black,own", "pm:pmirons,pmsilencer,pm,none,pmlaser,pm12,pmblack,black,own", "pm:pistoldot,pmsilencer,pm,none,none,pm12,pmbrown,woodland,own",
            "m32:m2a1,m32muzzle,m32,vgrip,none,m32hedp,light,own,own", "m32:holo,m32muzzle,m32short,agrip,both,m32he,wide,black,own", "m32:micro,m32muzzle,m32,none,laser,m32smoke,light,own,own",
            "pkm:pkmirons,pkmhider,pkm,none,none,pkmbox,pkmwood,black,own", "pkm:pso,pkmhider,pkp,none,none,pkmbox,pkmblack,black,own", "pkm:kashtan,pkmhider,pkmblack,none,none,pkmcan,pkmblack,black,own", "pkm:kobra,pkmhider,pkmshort,akgrip,akboth,pkmbelt,pkmfold,black,own", "pkm:pso,pkmsilencer,pkmshort,none,none,pkmbox,pkmblack,night,gun",
            "mk18:holo,hider,mk18,none,none,p30,crane,black,own", "mk18:irons,mk18silencer,mk18black,vgrip,both,p30,light,night,gun", "mk18:reddot,hider,mk18mod0,launcher,laser,30,crane,black,own",
            "val:valirons,valmuzzle,val,none,none,val20,valfold,black,own", "val:pso,valmuzzle,val,none,none,val10,vsswood,black,own", "val:kobra,valmuzzle,val,akgrip,akboth,val30,valfold,black,own", "val:holo,valmuzzle,val,agrip,laser,val20,vssblack,woodland,own",
            "scar:combat,scarhider,scar,none,none,scar20,scar,own,own", "scar:scarirons,scarhider,scarcqc,vgrip,laser,scar10,scarslid,own,own", "scar:mk5,scarbrake,scarlong,bipod,none,scar20,scarfixed,own,own", "scar:holo,scarhider,scar,launcher,both,scar20,scar,own,own", "scar:specter,scarsilencer,scar,agrip,both,scar20,scar,night,gun",
            "saiga:saigairons,saigahider,saiga,none,none,saiga8,saigasolid,black,own", "saiga:kobra,saigabrake,saiga,akgrip,akboth,saigadrum,saigafold,black,own", "saiga:saigairons,saigachoke,saigahunt,none,none,saiga5,saigawood,black,own", "saiga:holo,saigasilencer,saigalong,vgrip,laser,saiga10,saigaslide,woodland,gun",
            "shmel:shmelirons,shmelmuzzle,shmel,none,none,shmelround,shmelsling,own,own", "shmel:reddot,shmelmuzzle,shmel,none,none,shmelround,shmelsling,tan,own",
            "m24:m3a,m24crown,m24,none,none,m24five,m24,black,own", "m24:m24irons,m24brake,m24short,none,none,m24ten,m24,olive,own", "m24:mk5,m24silencer,m24,bipod,both,m24five,m24a2,woodland,gun" };        // 113 to 115: the M24, in its own place in the list. 111 and 112: the Shmel, in its own place in the list: a tank 100 m away. 107 to 110: the Saiga-12. 102 to 106: the SCAR-H, in its own place in the list. 98 to 101: the AS Val, on the QUICKSILVER. 95 to 97: the Mk 18, on the JOLT-20-S. 90 to 94: the PKM, on the GREASER. 83 to 86: the Makarov, on the INGRESS 700. 87 to 89: the M32, on the Thumper: a tank 100 m away. 78 to 82: the RPD, on the M1 GARRET. 73 to 77: the Dragunov, on the RECON LRR. 68 to 72: the M16A4 (72: bare rails), on the PATRIOT TAC; each counts its bursts. 64 to 67: the M240B, on the SUPERNOVA; 65 looks at a soldier and a jeep or whatever stands near through the heat sight. 60 to 63: the RPG-7, on the SLAM-R. 57 to 59: the AT4, on the DAGGER. 53 to 56: the Mossberg, on the 76 EAGLE. 50 to 52: the Skorpion, on the AUTOMATICO. 44 to 49: the MP5, on the RIPCORD. 41 to 43: the Barrett M107, on the SL-DEFENDER. 34 to 40: the AK, on the RK-44. 32 and 33: the Javelin on a tank 260 m away, from above and straight. 24 to 27: the M249, on the HMG; 28 to 31: the M17, on the S-IND7
        var guns = AccessTools.Field(kit, "on").GetValue(null) as BepInEx.Configuration.ConfigEntry<bool>;
        var only = Environment.GetEnvironmentVariable("GUNLAB"); var me = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
        var entry = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15"); var gl = WeaponManager.instance.allWeapons.FirstOrDefault(x => x.prefab != null && x.prefab.name == "AR-15 GL");
        var dmr = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "DMR");
        var hmg = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Machine Gun");
        var nova = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "L85 _SA80");
        var tac = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AR-15 Spec Ops");
        var garret = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Garand");
        var greaser = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Grease Gun");
        var jolt = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Ingram M10");
        var quick = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Quicksilver");
        var scar = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Reloaded SCAR-H"); W("the SCAR-H's place: hidden " + scar.hidden + ", number " + scar.nameHash + ", in the army " + GameManager.instance.gameInfo.team[me.team].IsWeaponEntryAvailable(scar) + ", yours " + AccessTools.Method(typeof(LoadoutUi), "CanUseWeaponEntry").Invoke(null, new object[] { scar }) + ", same name " + WeaponManager.instance.allWeapons.Count(x => x.name == scar.name) + ", same number " + WeaponManager.instance.allWeapons.Count(x => x.nameHash == scar.nameHash));
        var recon = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "RFB");
        var rk = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "AK");
        var defender = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "sniper");
        var ripcord = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "PP90");
        var automatico = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Beretta");
        var eagle = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Shotgun");
        var ingress = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Walther_ppk");
        var pistol = WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "S-IND7");
        var from = ActorManager.instance.spawnPoints[0].transform.position; RaycastHit h; if (Physics.Raycast(from + Vector3.up * 60f, Vector3.down, out h, 200f, 1)) from = h.point;
        on = true;
        if (only != null) foreach (var x in only.Split(',')) if (x.StartsWith("mount-")) { guns.Value = true; yield return Mount(x.Substring(6), from); }
        if (only != null) foreach (var x in only.Split(',')) if (x.StartsWith("vehicle-")) { guns.Value = true; if (x == "vehicle-humvee" || x == "vehicle-uaz" || x == "vehicle-jeep" || x == "vehicle-jeepgun" || x == "vehicle-lmtv" || x == "vehicle-ural" || x == "vehicle-grad" || x == "vehicle-stryker" || x == "vehicle-btr80" || x == "vehicle-titan" || x == "vehicle-dirtbike" || x == "vehicle-uralmoto" || x == "vehicle-a1" || x == "vehicle-bl680" || x == "vehicle-socr" || x == "vehicle-snocat" || x == "vehicle-vityaz") yield return Car(x.Substring(8), from); else if (IsHeli(x.Substring(8))) yield return Heli(x.Substring(8), from); else yield return Tank(x.Substring(8), from); }
        int kitNr = 0; if (only != null) foreach (var x in only.Split(',')) if (x.StartsWith("kit-")) { guns.Value = true; yield return Kitted(x.Substring(4), from, ++kitNr); }
        if (only != null) foreach (var x in only.Split(',')) if (x.StartsWith("plane-")) { guns.Value = true; yield return Fly(x.Substring(6), from); }
        if (only != null && only.Split(',').Contains("gadgets")) { guns.Value = true; yield return Gadgets(from); }
        if (only != null && only.Split(',').Contains("stinger")) { guns.Value = true; yield return Stinger(from); }
        if (only != null && only.Split(',').Contains("igla")) { guns.Value = true; yield return Igla(from); }
        if (only != null && only.Split(',').Contains("igla-heli")) { guns.Value = true; yield return IglaHeli(from); }
        if (only != null && only.Split(',').Contains("shmel-house")) { guns.Value = true; yield return ShmelHouse(from); }
        if (only != null && only.Split(',').Contains("knife")) { guns.Value = true; yield return Knife(from); }
        if (only != null && only.Split(',').Contains("kit")) { guns.Value = true; yield return SquadKit(from); }
        if (only != null && only.Split(',').Contains("flash")) { guns.Value = true; yield return Flash(from); }
        if (only != null && only.Split(',').Contains("grenades")) { guns.Value = true; yield return Grenades(from); }
        for (int i = 0; i < builds.Length; i++)
        {
            if (only != null ? !only.Split(',').Contains((i + 1).ToString()) : i > 8) continue;
            bool ours = i < 9 || i > 10; guns.Value = ours;
            if (builds[i].StartsWith("javelin:")) { guns.Value = true; yield return Javelin(i + 1, builds[i] == "javelin:top", from); continue; }
            if (ours) build.SetValue(null, parse.Invoke(null, new object[] { builds[i], null }), null); aim = fire = prone = false;
            W("--- " + (i + 1) + ": " + builds[i]);
            if (builds[i].StartsWith("at4:") || builds[i].StartsWith("rpg7:") || builds[i].StartsWith("m32:") || builds[i].StartsWith("shmel:")) { yield return At4(i + 1, builds[i], from); continue; }
            if (!me.dead) { me.KillSilently(); yield return new WaitForSeconds(1f); }
            var look = Quaternion.Euler(0f, 40f, 0f);
            me.SpawnAt(from + Vector3.up * .3f, look, new WeaponManager.LoadoutSet { primary = builds[i].StartsWith("m24:") ? WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Reloaded M24") : builds[i].StartsWith("saiga:") ? WeaponManager.instance.allWeapons.First(x => x.prefab != null && x.prefab.name == "Reloaded Saiga-12") : builds[i].StartsWith("scar:") ? scar : builds[i].StartsWith("val:") ? quick : builds[i].StartsWith("mk18:") ? jolt : builds[i].StartsWith("pm:") ? ingress : builds[i].StartsWith("rpd:") ? garret : builds[i].StartsWith("pkm:") ? greaser : builds[i].StartsWith("svd:") ? recon : builds[i].StartsWith("m16:") ? tac : builds[i].StartsWith("m590:") ? eagle : builds[i].StartsWith("skorpion:") ? automatico : builds[i].StartsWith("mp5:") ? ripcord : builds[i].StartsWith("m107:") ? defender : builds[i].StartsWith("ak:") ? rk : builds[i].StartsWith("m17:") ? pistol : builds[i].StartsWith("m240:") ? nova : builds[i].StartsWith("m249:") ? hmg : builds[i].StartsWith("m21:") ? dmr : i == 10 && gl != null ? gl : entry });
            try { LoadoutUi.Hide(); } catch (Exception e) { W("hide: " + e.Message); }
            yield return new WaitForSeconds(.5f); yield return Shot(i + 1 + "-a-raising"); yield return new WaitForSeconds(2.5f);
            var w = me.activeWeapon; if (w == null) { W("no weapon"); continue; }
            var c = w.configuration; W(w.name + " ammo " + w.ammo + "/" + w.spareAmmo + ", reload " + c.reloadTime + ", raise " + c.unholsterTime + ", aimFov " + c.aimFov + ", loud " + c.loud + ", kick " + c.kickback + ", spread hip " + c.followupMaxSpreadHip + " aim " + c.followupMaxSpreadAim + " base " + c.spread + ", alternatives " + w.alternativeWeapons.Count);
            foreach (var r in w.GetComponentsInChildren<Renderer>(true)) if (r.enabled && r.name.StartsWith("Reloaded") && !r.isVisible) W("  not seen: " + r.name);
            var hands = ctrl.fpViewModelCamera; W("hands camera fov " + hands.fieldOfView + ", muzzle " + hands.transform.InverseTransformPoint(c.muzzles[0].position).ToString("F3"));
            yield return Shot(i + 1 + "-b-hip");
            fire = true; yield return new WaitForSeconds(.35f); yield return Shot(i + 1 + "-c-hip-firing"); fire = false; yield return new WaitForSeconds(1f);
            aim = true; yield return new WaitForSeconds(1f);
            W("aimed: gun shift " + w.transform.localPosition.ToString("F4") + ", hands fov " + hands.fieldOfView + ", main fov " + ctrl.fpCamera.fieldOfView); yield return Shot(i + 1 + "-d-aiming");
            fire = true; yield return new WaitForSeconds(.25f); yield return Shot(i + 1 + "-e-aim-firing"); fire = false; yield return new WaitForSeconds(.6f);
            if (w.HasAnyAltSightModes()) { w.NextSightMode(); w.NextSightMode(); ctrl.SetupWeaponFov(w); yield return new WaitForSeconds(.6f); W("sight mode " + w.GetSightMode().name); yield return Shot(i + 1 + "-f-zoomed"); }
            aim = false; yield return new WaitForSeconds(.6f);
            if (w.alternativeWeapons.Count > 0) { var tog = AccessTools.Method(AccessTools.TypeByName("RavenfieldController.FireMode"), "Toggle"); for (int q = 0; q < 2; q++) { tog.Invoke(null, null); yield return new WaitForSeconds(.8f); W("D-pad up: auto " + c.auto + ", weapon " + w.activeSubWeaponIndex); } yield return new WaitForSeconds(.8f); yield return Shot(i + 1 + "-g-launcher"); aim = true; yield return new WaitForSeconds(.8f); yield return Shot(i + 1 + "-g-launcher-aim"); fire = true; yield return new WaitForSeconds(.1f); fire = false; yield return new WaitForSeconds(1.0f); aim = false; yield return Shot(i + 1 + "-g-launcher-reload"); yield return new WaitForSeconds(3f); w.SwitchFireMode(); yield return new WaitForSeconds(1.4f); aim = true; yield return new WaitForSeconds(1f); W("rifle again: main fov " + ctrl.fpCamera.fieldOfView); yield return Shot(i + 1 + "-g-rifle-again"); aim = false; yield return new WaitForSeconds(.6f); }
            if (w.alternativeWeapons.Count > 0)
            {
                // The second weapon itself: hip, shot, through its sight, shot, loading.
                var alt = w.alternativeWeapons[0]; w.EquipSubWeapon(0); ctrl.SetupWeaponFov(w); yield return new WaitForSeconds(1.2f); yield return Shot(i + 1 + "-g1-second"); var q2 = alt.configuration;
                W("second weapon: ammo " + alt.ammo + "/" + alt.spareAmmo + ", pellets " + q2.projectilesPerShot + ", " + (q2.projectilePrefab != null ? q2.projectilePrefab.name : "no projectile") + ", cooldown " + q2.cooldown + ", reload " + q2.reloadTime + ", muzzle " + hands.transform.InverseTransformPoint(q2.muzzles[0].position).ToString("F3"));
                if (alt.ammo == 0) { alt.CancelReload(); alt.ammo = q2.ammo; yield return new WaitForSeconds(2.5f); } int had = alt.ammo; fire = true; yield return null; yield return null; yield return Shot(i + 1 + "-g2-second-firing"); fire = false; yield return new WaitForSeconds(1.2f); W("fired: ammo " + had + " to " + alt.ammo);
                if (alt.ammo == 0) { float z = 0f; while ((alt.reloading || alt.ammo == 0) && z < 6f) { yield return null; z += Time.deltaTime; } }
                if (alt.ammo == 0) alt.ammo = q2.ammo; aim = true; yield return new WaitForSeconds(1f); W("second aimed: shift " + w.transform.localPosition.ToString("F4") + ", turned " + w.transform.localEulerAngles.ToString("F2") + ", main fov " + ctrl.fpCamera.fieldOfView); yield return Shot(i + 1 + "-g3-second-aiming");
                fire = true; yield return null; yield return null; yield return Shot(i + 1 + "-g4-second-aim-firing"); fire = false; aim = false; yield return new WaitForSeconds(.6f);
                if (!alt.reloading) w.Reload(); W("second reloading " + alt.reloading); float y = 0f; int n = 0;
                foreach (float at2 in new[] { .3f, .6f, .9f, 1.2f, 1.5f, 1.8f, 2.1f, 2.6f, 3.1f }) { while (y < at2) { yield return null; y += Time.deltaTime; } yield return Shot(i + 1 + "-g5-loading-" + ++n); }
                while (alt.reloading && y < 8f) { yield return null; y += Time.deltaTime; } W("second loaded after " + y.ToString("0.00") + " s, ammo " + alt.ammo); w.EquipSubWeapon(-1); ctrl.SetupWeaponFov(w); yield return new WaitForSeconds(1f);
            }
            w.Reload(); W("reloading " + w.reloading + " in " + c.reloadTime); float s = 0f; int k = 0; foreach (float at in new[] { .25f, .45f, .7f }) { while (s < at * c.reloadTime) { yield return null; s += Time.deltaTime; } yield return Shot(i + 1 + "-h-reload" + k++); }
            while (w.reloading && s < 8f) { yield return null; s += Time.deltaTime; } W("reloaded after " + s.ToString("0.00") + " s, ammo " + w.ammo);
            if (builds[i].Contains(":pas13,"))
            {
                // The heat sight: an enemy soldier 60 m ahead, wide and narrow, then off again and the color back.
                var heat = AccessTools.TypeByName("RavenfieldController.HeatView"); Func<string> state = () => "heat " + AccessTools.Property(heat, "On").GetValue(null, null) + ", black and white " + AccessTools.Field(heat, "gray").GetValue(null) + ", color taken out " + (AccessTools.Field(heat, "saturation").GetValue(null) != null);
                var foe = ActorManager.instance.actors.FirstOrDefault(x => x != null && x != me && x.team != me.team); var ahead = me.transform.position + look * Vector3.forward * 60f; RaycastHit g; if (Physics.Raycast(ahead + Vector3.up * 60f, Vector3.down, out g, 200f, 1)) ahead = g.point;
                if (foe != null) { if (!foe.dead) foe.KillSilently(); yield return new WaitForSeconds(.5f); foe.SpawnAt(ahead + Vector3.up * .3f, look * Quaternion.Euler(0f, 180f, 0f)); } W("enemy " + (foe != null) + ", before: " + state());
                yield return new WaitForSeconds(.5f); yield return Shot(i + 1 + "-n1-without"); aim = true; yield return new WaitForSeconds(1.2f); W("through it: " + state() + ", main fov " + ctrl.fpCamera.fieldOfView); yield return Shot(i + 1 + "-n2-heat");
                w.NextSightMode(); yield return new WaitForSeconds(.8f); W("zoomed: " + state() + ", main fov " + ctrl.fpCamera.fieldOfView); yield return Shot(i + 1 + "-n3-heat-zoomed"); w.PreviousSightMode(); aim = false; yield return new WaitForSeconds(1f); W("after: " + state()); yield return Shot(i + 1 + "-n4-color-back");
            }
            if (builds[i].StartsWith("m24:"))
            {
                // The bolt after a shot, after the last round (it stays open), and the reload that closes it.
                var bolt = w.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Reloaded handle"); Func<string> at3 = () => bolt != null ? "bolt " + bolt.localPosition.z.ToString("F3") + " turned " + bolt.localEulerAngles.z.ToString("F0") + ", hand " + w.transform.InverseTransformPoint(w.GetComponentsInChildren<Transform>(true).First(x => x.name == "Hand.R").position).ToString("F3") + ", gun turned " + w.transform.localEulerAngles.z.ToString("F1") + ", cases " + w.GetComponentsInChildren<ParticleSystem>(true).Sum(x => x.particleCount) : "no bolt";
                w.CancelReload(); yield return new WaitForSeconds(1.5f); W("at rest: " + at3());
                for (int q = 2; q > 0; q--)
                {
                    w.ammo = q; fire = true; yield return new WaitForSeconds(.05f); fire = false; float e = .05f; w.CancelReload();
                    foreach (float at4 in new[] { .45f, .72f, .88f, 1f, 1.15f, 1.35f, 1.55f, 1.9f }) { while (e < at4) { yield return null; e += Time.deltaTime; } W((q == 2 ? "one round left, " : "the last round, ") + at4 + " s: " + at3()); yield return Shot(i + 1 + (q == 2 ? "-m1-bolt-" : "-m2-last-") + at4.ToString("0.00")); }
                }
                if (!w.reloading) w.Reload(); float y3 = 0f; for (int q = 1; q < 13; q++) { while (y3 < q * c.reloadTime / 12f) { yield return null; y3 += Time.deltaTime; } W("empty, loading " + y3.ToString("0.00") + " s: " + at3()); yield return Shot(i + 1 + "-m3-empty-" + q.ToString("00")); }
                while (w.reloading && y3 < 8f) { yield return null; y3 += Time.deltaTime; } yield return new WaitForSeconds(.5f); W("loaded from empty after " + y3.ToString("0.00") + " s, ammo " + w.ammo + ": " + at3()); yield return Shot(i + 1 + "-m4-closed");
            }
            if (builds[i].StartsWith("m590:"))
            {
                // The pump after a shot, and an empty gun: the first round goes into the open port, the others into the tube.
                var fore = w.transform.Find("Shotgun/Pump"); w.CancelReload(); yield return new WaitForSeconds(1.5f); w.ammo = 2; fire = true; yield return new WaitForSeconds(.1f); fire = false;
                for (int q = 1; q < 5; q++) { yield return new WaitForSeconds(.12f); W("pump " + (fore != null ? fore.localPosition.ToString("F4") : "none")); yield return Shot(i + 1 + "-m1-pump-" + q); }
                yield return new WaitForSeconds(1f); w.ammo = 0; w.Reload(); float e = 0f; for (int q = 1; q < 13; q++) { while (e < q * .2f) { yield return null; e += Time.deltaTime; } yield return Shot(i + 1 + "-m2-empty-" + q.ToString("00")); }
                while (w.reloading && e < 14f) { yield return null; e += Time.deltaTime; } W("loaded from empty after " + e.ToString("0.00") + " s, ammo " + w.ammo + "/" + w.spareAmmo + ", pump " + (fore != null ? fore.localPosition.ToString("F4") : "none")); yield return new WaitForSeconds(.6f); yield return Shot(i + 1 + "-m3-loaded");
            }
            if (builds[i].StartsWith("m16:"))
            {
                // Three rounds however long the trigger is held, three after a short tap, one in semi-auto.
                var mode = AccessTools.Method(AccessTools.TypeByName("RavenfieldController.FireMode"), "Mode"); Func<int> left = () => w.ammo; w.CancelReload(); yield return new WaitForSeconds(1f);
                w.ammo = 30; fire = true; yield return new WaitForSeconds(1f); fire = false; yield return new WaitForSeconds(.3f); W("burst, held 1 s: " + (30 - left()) + " rounds (3)");
                w.ammo = 30; fire = true; yield return new WaitForSeconds(.03f); fire = false; yield return new WaitForSeconds(.5f); W("burst, short tap: " + (30 - left()) + " rounds (3)");
                w.ammo = 30; for (int q = 0; q < 2; q++) { fire = true; yield return new WaitForSeconds(.3f); fire = false; yield return new WaitForSeconds(.2f); } W("two pulls: " + (30 - left()) + " rounds (6)");
                mode.Invoke(null, null); yield return null; w.ammo = 30; fire = true; yield return new WaitForSeconds(.6f); fire = false; yield return new WaitForSeconds(.3f); W("semi-auto, held: " + (30 - left()) + " rounds (1)"); mode.Invoke(null, null); yield return null;
                w.ammo = 30; fire = true; yield return new WaitForSeconds(.6f); fire = false; yield return new WaitForSeconds(.3f); W("burst again: " + (30 - left()) + " rounds (3)");
            }
            if (builds[i].StartsWith("m17:"))
            {
                // The last round: the slide stays open, and the longer reload closes it.
                w.ammo = 1; fire = true; yield return new WaitForSeconds(.1f); yield return Shot(i + 1 + "-k1-last-round"); fire = false; yield return new WaitForSeconds(.4f); yield return Shot(i + 1 + "-k2-empty"); var slide = w.transform.Find("Handle/Top.001"); W("empty: ammo " + w.ammo + ", slide at " + (slide != null ? slide.localPosition.ToString("F4") : "none"));
                if (!w.reloading) w.Reload(); float e = 0f; while (w.reloading && e < 8f) { yield return null; e += Time.deltaTime; } yield return new WaitForSeconds(1f); W("loaded from empty after " + e.ToString("0.00") + " s, slide at " + (slide != null ? slide.localPosition.ToString("F4") : "none")); yield return Shot(i + 1 + "-k3-loaded");
            }
            prone = true; yield return new WaitForSeconds(1.5f); yield return Shot(i + 1 + "-i-prone"); prone = false; yield return new WaitForSeconds(1f);
            var cam = new GameObject("outside").AddComponent<Camera>(); cam.CopyFrom(ctrl.fpCamera); cam.cullingMask = ~(1 << 5 | 1 << 18); cam.fieldOfView = 40f; cam.depth = 50f; cam.nearClipPlane = .05f;
            foreach (var r in me.weaponImposterRenderers.ContainsKey(w) ? me.weaponImposterRenderers[w] : new Renderer[0]) if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var at0 = me.CenterPosition(); cam.transform.position = at0 + look * new Vector3(-1.5f, .5f, 1.2f); cam.transform.LookAt(at0 + Vector3.up * .2f + look * Vector3.forward * .3f); yield return null; yield return Shot(i + 1 + "-j-outside"); Destroy(cam.gameObject);
            float sum = 0f; for (int q = 0; q < 90; q++) { yield return null; sum += Time.unscaledDeltaTime; } W("frame " + (sum / 90f * 1000f).ToString("0.0") + " ms");
        }
    }
}
