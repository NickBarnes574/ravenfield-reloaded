// The parts you chose in the vehicle workbench, on the real vehicle: covers, racks, cages, the gun on the roof, the guns in a truck's bed, paint, and what they do (VehicleKitModel.cs has the rules and numbers).
// A build counts for every vehicle of that kind on your side, from the next one that appears. The enemy's never have any. Single player, as all our own vehicles.
// If a build can't be put together, the standard vehicle comes instead and the log says why.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class VehicleKits
    {
        static readonly Dictionary<string, ConfigEntry<string>> saved = new Dictionary<string, ConfigEntry<string>>();
        internal static void Bind(ConfigFile file)
        {
            foreach (var k in VehicleKit.All) saved[k.Id] = file.Bind("Vehicles", k.Id, k.Id, "The parts of your " + VehicleSpec.Of(k.Id).Name + ", chosen in the vehicle workbench. All standard = " + k.Id);
        }
        // A copy, so a screen can change it without keeping it.
        internal static VehicleBuild BuildOf(string id) { var k = VehicleKit.Of(id); if (k == null) return null; ConfigEntry<string> e; var b = saved.TryGetValue(id, out e) ? VehicleBuild.Parse(e.Value) : null; return b != null && b.Kit == k ? b.Copy() : new VehicleBuild(k); }
        internal static void Keep(VehicleBuild b) { ConfigEntry<string> e; if (saved.TryGetValue(b.Kit.Id, out e)) e.Value = b.ToString(); Plugin.Log.LogInfo("[Vehicles] your " + b.Kit.Id + " from now on: " + b); }

        // What comes when your side gets one of these.
        internal static VehicleSpec Chosen(VehicleSpec s)
        {
            if (s == null || s.Build != null || VehicleKit.Of(s.Id) == null || CoopBridge.Present && CoopBridge.Active) return s;
            try { return BuildOf(s.Id).Spec; } catch (Exception e) { Plugin.Log.LogWarning("[Vehicles] " + s.Id + " stays standard: " + e); return s; }
        }

        // ---------- jammers ----------
        static readonly List<VehicleAid> jammers = new List<VehicleAid>();
        internal static void Jams(VehicleAid a, bool on) { jammers.Remove(a); if (on) jammers.Add(a); }
        // Is that place near one of your vehicles with a working jammer? Asked by the enemy's drones (So05Drones).
        internal static bool Jammed(Vector3 p) { foreach (var j in jammers) if (j != null && j.Jams(p)) return true; return false; }
    }

    internal static partial class OwnVehicles
    {
        static MountSpec Mount(string id) { return MountSpec.All.First(x => x.Id == id); }

        // The kit's pieces on the hull; the gun's own are OpenGun's and TubeGun's. Called by DressCar.
        static void Kitted(VehicleSpec s, Vehicle v, Transform body, List<Renderer> near, List<Renderer> far)
        {
            if (s.Build == null) return; foreach (var n in s.KitHull) near.Add(Hang(s, "+" + n, body, Vector3.zero, n == "spare_back" ? "spare" : n)); foreach (var n in s.KitFar) far.Add(Hang(s, "+" + n, body, Vector3.zero)); v.crashDamageMultiplier *= s.CrashShare;
            if (s.Wades) Deeper(v); if (s.Refills || s.Heals || s.Jams > 0f || s.Beam) v.gameObject.AddComponent<VehicleAid>();
        }
        // It floats as soon as the water lifts it, and then it can't drive. With a snorkel the points the water lifts it by are higher, so the wheels stay on the ground longer.
        const float Higher = .6f;
        static void Deeper(Vehicle v)
        {
            var f = v.GetComponent<FloatingRigidbody>(); if (f == null || f.floatingSamplers == null) return; var root = v.transform;
            f.floatingSamplers = f.floatingSamplers.Where(t => t != null).Select((t, i) => Empty("float " + i, root, root.InverseTransformPoint(t.position) + new Vector3(0f, Higher, 0f))).ToArray();
        }

        // A missile launcher on the roof: our whole emplacement without its tripod, its post on the ring. Everything of it turns about the middle of the ring.
        static Transform TubeGun(VehicleSpec s, Vehicle v, Transform root, Func<P3, Vector3> at, List<Renderer> near, List<Renderer> far)
        {
            var m = Mount(s.RoofGunMount); var from = Mounts.Prefab(m); if (from == null) throw new Exception("no " + m.Name); var go = UnityEngine.Object.Instantiate(from, root); go.name = "Reloaded " + m.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            var w = go.GetComponentInChildren<MountedStabilizedTurret>(true); var old = go.GetComponent<Vehicle>(); var seat = old.seats[0]; var turn = w.bearingTransform; var tip = w.pitchTransform; var hold = Mounts.Find(tip, Mounts.Hold); if (!tip.IsChildOf(turn) || turn == go.transform) throw new Exception("its launcher is built differently");
            foreach (var n in new[] { "Reloaded stand", "Reloaded far_stand" }) { var t = Mounts.Find(go.transform, n); if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject); }
            foreach (var l in go.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(l);      // the car's own takes them
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null && !c.transform.IsChildOf(tip)) UnityEngine.Object.DestroyImmediate(c);
            UnityEngine.Object.DestroyImmediate(old); var rb = go.GetComponent<Rigidbody>(); if (rb != null) UnityEngine.Object.DestroyImmediate(rb);
            if (!seat.transform.IsChildOf(turn)) seat.transform.SetParent(turn, true);
            var chain = new List<Transform>(); for (var t = tip; t != null && t != go.transform; t = t.parent) chain.Insert(0, t); foreach (var t in chain) t.rotation = Quaternion.identity;
            turn.position = at(new P3(s.Ring.X, s.RoofGun.Y - m.Bore, s.Ring.Z)); tip.position = at(new P3(s.RoofGun.X, s.RoofGun.Y - m.Bore, s.RoofGun.Z)); var yoke = Mounts.Find(turn, "Reloaded head"); if (yoke != null) yoke.position = at(s.RoofGun);
            seat.transform.position = at(s.RoofGunner); seat.transform.rotation = Quaternion.identity; seat.enclosed = false; seat.soundMuffle = Seat.SoundMuffle.Off; seat.exitOffset = new Vector3(s.Wide / 2f + .6f, 0f, 0f); var use = seat.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(0f, .9f, 0f); use.size = new Vector3(1f, 1.8f, .9f); }
            v.seats.Insert(1, seat); v.disableOnDeath = (v.disableOnDeath ?? new GameObject[0]).Concat(new[] { hold.gameObject }).ToArray();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) if (r.enabled && r.name.StartsWith("Reloaded")) (r.name.StartsWith("Reloaded far") ? far : near).Add(r);
            var top = Empty("turret", turn, Vector3.zero); top.position = new Vector3(at(s.Ring).x, -s.Under, at(s.Ring).z); near.Add(Hang(s, "turret", top, Vector3.zero)); far.Add(Hang(s, "far_turret", top, Vector3.zero)); foreach (var n in s.KitTop) near.Add(Hang(s, "+" + n, top, Vector3.zero)); if (s.Aside > 0f) { w.clampX.enabled = true; w.clampX.min = -s.Aside; w.clampX.max = s.Aside; } return top;
        }

        // A gun on a post in the bed: the jeep's gun as on a boat, built looking ahead and turned to its side once it is whole. Its man takes the place that was kept for him.
        static void BedGun(VehicleSpec s, Vehicle v, int i, Transform root, Func<P3, Vector3> at, List<Renderer> near, List<Renderer> far)
        {
            var g = s.BedGuns[i]; var sub = s.BedGunSpec(i); var w = JeepGun(v); var round = Empty("bed gun " + i, root, Vector3.zero); round.position = at(new P3(g.At.X, 0f, g.At.Z)); w.transform.SetParent(round, true); OpenGun(sub, v, w, root, at, near, far, null); var seat = v.seats[1]; v.seats.RemoveAt(1);
            if (g.Sits) Seated(s, v, g, w, seat, root, at); else { seat.exitOffset = new Vector3((g.At.X < 0f ? -1f : 1f) * (s.Wide / 2f + .6f) - g.Man.X, 1f - g.Man.Y, 0f); var use = seat.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(0f, .9f, .75f); use.size = new Vector3(1f, 1.8f, 2f); } }
            round.localRotation = Quaternion.Euler(0f, g.Yaw, 0f); int place = 1 + i + (s.Manned ? 1 : 0); var kept = v.seats[place]; v.seats[place] = seat; UnityEngine.Object.DestroyImmediate(kept.gameObject);
        }
        // He stays in his seat while the gun swings: his hands are on its grips, his eyes behind it.
        static void Seated(VehicleSpec s, Vehicle v, BedGun g, MountedStabilizedTurret w, Seat seat, Transform root, Func<P3, Vector3> at)
        {
            foreach (var n in new[] { "Camera Idle", "Camera Aim" }) { var t = Mounts.Find(w.transform, n); if (t != null) t.SetParent(w.pitchTransform, true); } var eye = seat.camera != null ? seat.camera.transform : null; var rig = eye != null ? eye.parent : null;
            if (eye != null) { if (rig != null && rig != seat.transform && rig != v.transform && rig != root && !rig.IsChildOf(w.pitchTransform)) rig.SetParent(w.pitchTransform, true); else if (!eye.IsChildOf(w.pitchTransform)) eye.SetParent(w.pitchTransform, true); }
            seat.transform.SetParent(root, true); seat.transform.position = at(g.Place); seat.transform.rotation = Quaternion.identity; seat.animation = Seat.SitAnimation.Chair; w.clampX.enabled = true; w.clampX.min = -g.Left; w.clampX.max = g.Right;
            float side = g.Place.X < 0f ? -1f : 1f; seat.exitOffset = new Vector3(side * (s.Wide / 2f + .6f) - g.Place.X, Mathf.Min(0f, 1f - g.Place.Y), 0f); var use = seat.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(side * .3f, .18f, .05f); use.size = new Vector3(1.1f, 1.6f, .9f); }
        }
    }

    // On a vehicle with such parts: refills and heals your side while it stands, keeps drones away, lights the way at night.
    internal class VehicleAid : MonoBehaviour
    {
        const float Every = 4f, Stands = 1f;      // seconds between two helpings, as the game's crates; slower than this it counts as standing, m/s
        Vehicle v; OwnParts own; VehicleSpec s; float next; Light beam; bool night, dead; int helped;

        void Start()
        {
            try
            {
                v = GetComponent<Vehicle>(); own = GetComponent<OwnParts>(); s = OwnVehicles.SpecOf(v); if (s == null) { enabled = false; return; } next = Time.time + UnityEngine.Random.value * Every; if (s.Jams > 0f) VehicleKits.Jams(this, true); night = GameManager.GameParameters().nightMode;
                if (s.Beam && night)
                {
                    var body = transform.Find("Reloaded body"); var bar = body != null ? body.Find("Reloaded lights") ?? body.Find("Reloaded lights_high") : null; if (bar == null) return; var b = bar.GetComponent<MeshFilter>().sharedMesh.bounds;
                    var go = new GameObject("Reloaded beam"); go.transform.SetParent(body, false); go.transform.localPosition = b.center + new Vector3(0f, 0f, b.extents.z + .05f); go.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
                    beam = go.AddComponent<Light>(); beam.type = LightType.Spot; beam.range = 70f; beam.spotAngle = 75f; beam.intensity = 2.4f; beam.color = Theme.Hex(0xF2F4EA); beam.shadows = LightShadows.None; beam.enabled = false;      // the lamps' own color
                }
            }
            catch (Exception e) { Off(e); }
        }
        void OnDestroy() { VehicleKits.Jams(this, false); }
        void Off(Exception e) { dead = true; Plugin.Log.LogWarning("[Vehicles] " + name + ": its parts no longer help: " + e); }

        internal bool Jams(Vector3 p) { return !dead && v != null && !v.dead && (own == null || !own.State.Engine) && (p - transform.position).sqrMagnitude < s.Jams * s.Jams; }      // it runs on the engine

        void Update()
        {
            if (dead || s == null || v == null) return; if (beam != null) { bool on = !v.dead && v.HasDriver(); if (beam.enabled != on) beam.enabled = on; } if (Time.time < next) return; next = Time.time + Every; if (v.dead) return;
            try { if (beam != null && beam.enabled) v.Driver().Highlight(Every + 1f); if ((s.Refills || s.Heals) && (v.rigidbody == null || v.rigidbody.velocity.sqrMagnitude < Stands * Stands)) Help(); } catch (Exception e) { Off(e); }      // who drives with the lights on is seen from farther away, as somebody who fires
        }
        void Help()
        {
            int team = GameManager.PlayerTeam(); if (v.seats.Any(x => x != null && x.IsOccupied() && x.occupant.team != team)) return;      // taken by the enemy
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a.team != team || a.fallenOver || (a.Position() - transform.position).sqrMagnitude > (s.SupplyReach + 1f) * (s.SupplyReach + 1f) || a.IsSeated() && a.seat.vehicle != v) continue; bool did = false;
                if (s.Heals && a.health < a.maxHealth) did = a.ResupplyHealth(); if (s.Refills && Short(a)) did |= a.ResupplyAmmo(); if (did && helped++ < 20) Plugin.Log.LogInfo("[Vehicles] " + v.name + " helped " + (a.aiControlled ? a.name : "you"));
            }
        }
        static bool Short(Actor a) { foreach (var w in a.weapons) if (w != null && w.configuration.spareAmmo > 0 && w.spareAmmo >= 0 && w.spareAmmo < w.configuration.spareAmmo) return true; return false; }
    }

    // A vehicle that only stands there to be looked at, put together from its pieces: the workbench and the list. Needs no match and nothing of the game's.
    internal static class VehicleFigure
    {
        internal static GameObject Make(VehicleSpec s, Transform on, int layer)
        {
            var root = new GameObject("Reloaded figure " + s.Key); root.transform.SetParent(on, false); var body = root.transform; Func<string, Vector3, Transform, Renderer> hang = (n, p, t) => OwnVehicles.Hang(s, n, t, p);
            foreach (var n in new[] { "hull", "grilles", "spare" }.Concat(s.Extras)) hang(n, Vector3.zero, body); if (s.Cover) hang("cover", Vector3.zero, body); foreach (var n in s.KitHull) hang("+" + n, Vector3.zero, body); if (s.Rear != null) for (int i = 0; i < s.Rear.Length; i++) hang("rear" + i, OwnVehicles.V(s.Rear[i]), body);
            for (int i = 0; i < s.Panes; i++) hang("glass" + i, Vector3.zero, body); for (int i = 0; i < s.Axles.Length * 2; i++) { string side = i < s.Axles.Length ? "L" : "R"; var p = OwnVehicles.V(s.WheelAt(i)); hang("wheel" + side, p, body); hang("hub" + side, p, body); }
            var steer = hang("steer", OwnVehicles.V(s.Steering), body); if (steer != null) steer.transform.localRotation = Quaternion.identity;
            if (s.RoofGunMount != null) { var top = OwnVehicles.Empty("top", body, new Vector3(s.Ring.X, 0f, s.Ring.Z)); hang("turret", Vector3.zero, top); hang("port", Vector3.zero, top); foreach (var n in s.KitTop) hang("+" + n, Vector3.zero, top); Gun(s, s.RoofGunMount, s.RoofGun, 0f, s.Shield, body); }
            for (int i = 0; i < s.BedGuns.Length; i++) Gun(s, s.BedGuns[i].Gun, s.BedGuns[i].At, s.BedGuns[i].Yaw, s.BedGuns[i].Shield, body);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; return root;
        }
        static void Gun(VehicleSpec s, string id, P3 bore, float yaw, string shield, Transform body)
        {
            var m = MountSpec.All.First(x => x.Id == id); var paint = GunKit.LoosePaint(m.Model); var hold = OwnVehicles.Empty("gun", body, OwnVehicles.V(bore)); hold.localRotation = Quaternion.Euler(0f, yaw, 0f); float clamp = m.Tube != null ? m.Tube.ClampX : 0f;
            foreach (var n in new[] { "gun", "cradle", "barrel", "handle", "can", "belt0", "load", "head" }) if (Mounts.Piece(m, n) != null) Mounts.Hang(m, n, hold, Vector3.zero, paint, OwnVehicles.Layer);
            if (Mounts.Piece(m, "cover") != null) Mounts.Hang(m, "cover", hold, new Vector3(clamp, m.HingeY, m.HingeZ), paint, OwnVehicles.Layer); if (shield != null) OwnVehicles.Hang(s, "+" + shield, hold, Vector3.zero);
        }
    }
}
