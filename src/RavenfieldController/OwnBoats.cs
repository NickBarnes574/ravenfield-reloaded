// Our patrol boat on the game's small one (MARLIN): the BL-680. The game's boat stays underneath: how it floats, drives and sinks, its spray, its sound, and that soldiers and the map's ways out know it as a boat.
// Its gunner comes from the game's jeep with a gun, turret, seat and cameras in one. Rules and numbers: VehicleBoats.cs; what it shares with cars (hits, glass, fire, repairs): OwnCar in OwnCars.cs; recipe: docs/VEHICLES.md.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        static bool TheirRhib(GameObject prefab) { var v = prefab != null ? prefab.GetComponent<Boat>() : null; return v != null && v.name == "MARLIN" && v.seats.Count == 5 && v.floatingSamplers.Length == 4; }

        static GameObject MakeBoat(VehicleSpec s)
        {
            var from = ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Rhib]; if (!TheirRhib(from)) throw new Exception("another kind of boat: " + (from != null ? from.name : "none"));
            var go = GunKit.CopyRound(from, s.Name); go.name = "Reloaded " + s.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            try { DressBoat(s, go); return go; } catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        static void DressBoat(VehicleSpec s, GameObject go)
        {
            var root = go.transform; var v = go.GetComponent<Boat>(); Func<P3, Vector3> at = p => root.TransformPoint(new Vector3(p.X, p.Y - s.Under, p.Z));
            var wheel = root.Find("Steering_Wheel"); if (wheel == null) throw new Exception("its wheel is not where we know it");

            // Its look and its colliders off. The see-through paint comes from the game's jeep.
            var old = root.Find("Collider Floor"); var slip = old != null && old.GetComponent<Collider>() != null ? old.GetComponent<Collider>().sharedMaterial : null; var jeep = all_(VehicleSpawner.VehicleSpawnType.Jeep); var pane = jeep != null ? jeep.transform.Find("Jeep_Windshield") : null; var clear = pane != null ? pane.GetComponent<Renderer>().sharedMaterial : null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null) UnityEngine.Object.DestroyImmediate(c);
            v.teamColorMaterials = new MaterialTarget[0]; v.name = s.Name; v.maxHealth = s.Health; v.avoidanceSize = new Vector2(s.Wide / 2f + .2f, s.Long / 2f + .25f); v.ramSize = new Vector3(s.Wide / 2f + .02f, .6f, s.Long / 2f); v.ramOffset = new Vector3(0f, .8f - s.Under, 0f); v.canFireAtOwnVehicle = false;
            v.speed = s.Push; go.GetComponent<Rigidbody>().mass = 900f;

            // What carries it: its four points under our hull, as deep as the game's. The two that lift it when it is fast, their spray and its ripples move in to a shorter and narrower boat, and lift from a lower speed on, half as hard: at its 46 km/h it runs 20 cm higher with the bow two degrees up, and doesn't fly (floatsim.py).
            for (int i = 0; i < 4; i++) v.floatingSamplers[i].position = at(FloatAt(s, i));
            foreach (var w in go.GetComponentsInChildren<WaterPlaning>(true))
            {
                bool front = w.transform.localPosition.z > 1f; var p = w.transform.localPosition; p.z = front ? 2.2f : -1.6f; w.transform.localPosition = p; w.width *= .8f; w.accelerationPerSpeed *= .5f; w.speedThreshold = front ? 5f : 8f;
                var spray = w.transform.Find("Spray Particles"); if (spray != null) { spray.localPosition = new Vector3(-1f, spray.localPosition.y, 0f); foreach (Transform other in spray) other.localPosition = new Vector3(0f, 0f, -2f); }
            }
            var ripples = root.Find("Water Ripple Particles"); if (ripples != null) ripples.localPosition = new Vector3(0f, ripples.localPosition.y, 0f);

            // ---- our look
            var body = Empty("body", root, new Vector3(0f, -s.Under, 0f)); var near = new List<Renderer>(); var far = new List<Renderer>();
            foreach (var n in new[] { "hull", "grilles", "grilles_burnt" }) near.Add(Hang(s, n, body, Vector3.zero)); body.Find("Reloaded grilles_burnt").gameObject.SetActive(false); far.Add(Hang(s, "far_hull", body, Vector3.zero));
            for (int i = 0; i < s.Chambers; i++) near.Add(Hang(s, "tube" + i, body, Vector3.zero));
            for (int i = 0; i < s.Panes; i++) { var g = Hang(s, "glass" + i, body, Vector3.zero, "pane" + i); if (clear != null) g.sharedMaterial = clear; near.Add(g); }

            // ---- seats: driver, mate, and the squad back to back. What you point at to get in reaches out over the collar, so that it works from the water and from a pier; you get out on that side, high enough for a pier.
            var seats = v.seats.ToList(); while (seats.Count < s.Seats.Length) { var x = UnityEngine.Object.Instantiate(seats[seats.Count - 1].gameObject, root).GetComponent<Seat>(); x.name = "Seat " + seats.Count; seats.Add(x); }
            for (int i = 0; i < seats.Count; i++)
            {
                var x = seats[i]; var p = s.Seats[i]; var t = x.transform; t.position = at(p); t.rotation = Quaternion.Euler(0f, s.SeatTurn[i], 0f); x.animation = Seat.SitAnimation.Chair; if (i > 0) x.type = Seat.Type.FreelookArmed; x.enclosed = false; float side = p.X < 0f ? -1f : 1f;
                var back = Quaternion.Inverse(t.rotation); x.exitOffset = back * new Vector3(side * (s.Wide / 2f + .6f - Mathf.Abs(p.X)), 1.3f - p.Y, 0f); var reach = x.GetComponent<BoxCollider>(); if (reach == null) continue;
                float z0 = i < 2 ? -.95f : p.Z - .3f, z1 = i < 2 ? 1.1f : p.Z + .3f; if (i == s.Seats.Length - 1 || i == s.Seats.Length - 2) z0 = -3.3f; var size = back * new Vector3(s.Wide / 2f + .1f, 1.5f, z1 - z0);
                reach.center = back * (at(new P3(side * (s.Wide / 4f + .05f), 1.25f, (z0 + z1) / 2f)) - t.position); reach.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }
            seats[0].camera = null;      // the game puts a camera of its own over its boat's wheel: ours is where the driver's eyes are, as in our cars
            v.seats = seats; near.Add(HandsOn(s, v, wheel, at, GameRim));

            // ---- the gun in the bow
            var turret = JeepGun(v); var gunner = v.seats[1]; near.RemoveAll(r => r == null); var top = OpenGun(s, v, turret, root, at, near, far, clear); var c_ = turret.configuration; c_.effArmored = Weapon.Effectiveness.No; c_.effUnarmored = Weapon.Effectiveness.Yes;
            MountFlaks.Chatter(turret, MountSpec.All.First(x => x.Id == s.RoofGunMount).Shots.Rpm); gunner.exitOffset = new Vector3(s.Wide / 2f + .6f, 1.3f - s.RoofGunner.Y, 0f); var use = gunner.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(0f, .9f, .7f); use.size = new Vector3(s.Wide, 1.8f, 2.3f); }

            var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, near.Where(r => r != null).ToArray()), new LOD(.0035f, far.Where(r => r != null).ToArray()) }); lod.localReferencePoint = new Vector3(0f, .6f, 0f); lod.size = s.Long;
            foreach (var b in s.Boxes) { var on = b.On == VehicleOn.Hull ? body : top; var c = Box(b.Name, on, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, slip, b.Pass); if (b.Tilt != 0f) c.transform.localRotation = Quaternion.Euler(b.Tilt, 0f, 0f); }
            v.disableOnDeath = (v.disableOnDeath ?? new GameObject[0]).Where(g => g != null).ToArray(); v.activateOnDeath = (v.activateOnDeath ?? new GameObject[0]).Where(g => g != null).ToArray();      // a piece we took away would stop the game halfway
            Burns(s, v, root, at); go.AddComponent<OwnBoat>().Id = s.Id;
            Plugin.Log.LogInfo("[Vehicles] " + s.Name + " ready, " + near.Where(r => r != null && r.gameObject.activeSelf).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " triangles near, " + far.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " far, " + v.seats.Count + " seats, clear glass: " + (clear != null));
        }
        const float GameRim = .197f;      // the wheel of the game's boat, middle to rim, by where its driver's hands are

        // Where one of the four points is that carry it, in the order of its chambers: left front, left rear, right front, right rear.
        internal static P3 FloatAt(VehicleSpec s, int i) { return new P3(i < 2 ? -s.FloatX : s.FloatX, s.Waterline - VehicleSpec.GameFloats, i % 2 == 0 ? s.FloatZ : -s.FloatZ); }

        // The gun of the game's jeep with everything that belongs to it, as this vehicle's second seat. All it points at is inside what is copied, except what the jeep switches when it is destroyed.
        static MountedStabilizedTurret JeepGun(Vehicle v)
        {
            var from = ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.JeepMachineGun]; if (!TheirJeep(from, true)) throw new Exception("another kind of jeep: " + (from != null ? from.name : "none")); var theirs = from.transform.Find("Machine Gun"); if (theirs == null) throw new Exception("its gun is not where we know it");
            var go = UnityEngine.Object.Instantiate(theirs.gameObject, v.transform); go.name = theirs.name; go.transform.localPosition = theirs.localPosition; go.transform.localRotation = theirs.localRotation; var w = go.GetComponent<MountedStabilizedTurret>(); var seat = go.GetComponentInChildren<Seat>(true); if (w == null || seat == null || seat.weapons.Length == 0 || seat.weapons[0] != w) throw new Exception("its gunner is not where we know him");
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null && !c.transform.IsChildOf(w.pitchTransform)) UnityEngine.Object.DestroyImmediate(c);
            v.seats.Insert(1, seat); return w;
        }
    }

    // Lives on each boat: its collar, how it lies in the water and how fast it is.
    internal class OwnBoat : OwnCar
    {
        const float GameDrag = .15f;      // all that holds the game's boat back straight ahead
        Boat boat; float turns; GameObject[] tube; Transform[] floats; float[] sunk = new float[4]; float quickest, toldAt;

        protected override void Awake()
        {
            base.Awake(); boat = (Boat)v; turns = boat.turnSpeed; tube = Enumerable.Range(0, s.Chambers).Select(i => body.Find("Reloaded tube" + i).gameObject).ToArray(); floats = boat.floatingSamplers;
        }
        // Its weight in the middle, low, whatever its boxes and the seats' put it at, so that it lies level; as hard to tip and turn as it is long and wide.
        protected override void Start()
        {
            base.Start(); var r = v.rigidbody; if (r == null) return; r.centerOfMass = new Vector3(0f, -boat.stability, 0f); float l = s.Long * s.Long, w = s.Wide * s.Wide; r.inertiaTensor = new Vector3((l + 1f) / 12f, (l + w) / 12f, (w + 1f) / 12f) * r.mass; r.inertiaTensorRotation = Quaternion.identity;
        }
        protected override bool Stands { get { return v.rigidbody == null || v.rigidbody.velocity.sqrMagnitude < 1f; } }      // it never lies quite still

        protected override void Update()
        {
            base.Update(); if (dead || v.dead || boat == null || Time.deltaTime <= 0f) return;
            try
            {
                float kmh = v.rigidbody != null ? Vector3.Dot(v.rigidbody.velocity, transform.forward) * 3.6f : 0f, go = State.Drives(Time.time) ? State.Pace * s.Throttle(Mathf.Max(0f, kmh) / State.Pace, s.Push / GameDrag * 3.6f) : 0f; boat.speed = s.Push * go; boat.turnSpeed = State.Engine ? 0f : turns * State.Steers;
                for (int i = 0; i < 4; i++) { float to = s.Sunk(State.Wheel, i); if (sunk[i] == to) continue; sunk[i] = Mathf.MoveTowards(sunk[i], to, Time.deltaTime * .1f); var p = OwnVehicles.FloatAt(s, i); floats[i].localPosition = new Vector3(p.X, p.Y - s.Under + sunk[i], p.Z); }      // the air goes out over two seconds
                if (Mine && kmh > quickest + 5f && Time.time > toldAt) { quickest = kmh; toldAt = Time.time + 2f; Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + kmh.ToString("0") + " km/h, in the water: " + boat.inWater + ", bow up " + (-Mathf.DeltaAngle(0f, transform.eulerAngles.x)).ToString("0.0") + " degrees"); }
            }
            catch (Exception e) { Off(e); }
        }
        // Flat chambers drag, and pull to their side.
        protected override void FixedUpdate()
        {
            if (dead || v == null || v.dead || v.rigidbody == null || State.WheelsOff == 0 || !boat.inWater) return; var w = v.rigidbody.velocity; w.y = 0f; v.rigidbody.AddForce(-w * State.Drags(w.magnitude), ForceMode.Acceleration);
            if (State.Pulls != 0f) v.rigidbody.AddRelativeTorque(0f, State.Pulls * Mathf.Clamp(v.LocalVelocity().z, -6f, 6f) * .03f, 0f, ForceMode.Acceleration);
        }

        // ---------- the collar ----------
        void Look(int i, bool flat) { var f = tube[i].GetComponent<MeshFilter>(); var m = OwnVehicles.Piece(s, "tube" + i + (flat ? "x" : "")); if (m != null) f.sharedMesh = m; }
        protected override void Off_(int i) { Look(i, true); }
        protected override void Mended(VehiclePart p) { if (VehicleSpec.IsWheel(p)) Look(p - VehiclePart.Wheel0, false); }
        // The game lets it sink; burnt, and nothing left in its collar.
        protected override void Wreck() { for (int i = 0; i < tube.Length; i++) Look(i, true); Sooty(); }
    }
}
