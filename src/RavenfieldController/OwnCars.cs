// Our own cars and trucks on our own maps (Nick, 2 Jan 2027): the Humvee for your side, the UAZ for the enemy's, in place of the game's jeep with a gun; the Willys and the LMTV for yours, the Ural for theirs without one. Wheels that can be shot off, people who are
// hit through doors and glass, an engine in front, fuel that burns. The game's jeep stays underneath: driving, seats, sound. Rules and numbers: VehicleCars.cs; recipe: docs/VEHICLES.md.
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        static bool TheirJeep(GameObject prefab, bool gun) { var v = prefab != null ? prefab.GetComponent<ArcadeCar>() : null; return v != null && !v.tankTurning && v.name == "RAZORBACK" && v.seats.Count > 1 && v.seats.Any(x => x != null && x.weapons.Length > 0 && x.weapons[0] is MountedStabilizedTurret) == gun; }

        // A car with a gun is made from the game's jeep with one, a car without from the plain one.
        static GameObject MakeCar(VehicleSpec s)
        {
            bool gun = s.RoofGunMount != null && Mount(s.RoofGunMount).Tube == null; var all = ActorManager.instance.defaultVehiclePrefabs; var from = all[(int)(gun ? VehicleSpawner.VehicleSpawnType.JeepMachineGun : VehicleSpawner.VehicleSpawnType.Jeep)]; if (!TheirJeep(from, gun)) throw new Exception("another kind of jeep: " + (from != null ? from.name : "none"));
            var go = GunKit.CopyRound(from, s.Name); go.name = "Reloaded " + s.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            try { DressCar(s, go, gun); return go; } catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        static void DressCar(VehicleSpec s, GameObject go, bool gun)
        {
            var root = go.transform; var v = go.GetComponent<ArcadeCar>(); var turret = gun ? v.seats.First(x => x.weapons.Length > 0).weapons[0] as MountedStabilizedTurret : null; if (gun && v.seats[1].weapons.Length == 0) throw new Exception("its gunner has another seat");
            Func<P3, Vector3> at = p => root.TransformPoint(new Vector3(p.X, p.Y - s.Under, p.Z));

            // Its look and its colliders off, except what the gun and the seats need; its windshield's see-through paint is ours now.
            var box = root.Find("Hitbox"); var slip = box != null && box.GetComponent<Collider>() != null ? box.GetComponent<Collider>().sharedMaterial : null; var old = root.Find("Jeep_Windshield"); var clear = old != null ? old.GetComponent<Renderer>().sharedMaterial : null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var n in new[] { "Hitbox Windshield", "Hitbox", "Hitbox Cans", "Hitbox Wheel", "Hitbox Wheel 2" }) { var t = root.Find(n); if (t != null) t.gameObject.SetActive(false); }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null && (!gun || !c.transform.IsChildOf(turret.pitchTransform))) UnityEngine.Object.DestroyImmediate(c);
            v.teamColorMaterials = new MaterialTarget[0]; v.name = s.Name; v.maxHealth = s.Health; v.avoidanceSize = new Vector2(s.Wide / 2f + .2f, s.Long / 2f + .25f); v.ramSize = new Vector3(s.Wide / 2f + .02f, .8f, s.Long / 2f); v.ramOffset = new Vector3(0f, .9f - s.Under, 0f);
            v.acceleration *= s.Pull; v.reverseAcceleration *= s.Pull; v.baseTurnTorque *= s.Turning; v.speedTurnTorque *= s.Turning; v.extraStability += s.Steady; if (s.Mass != 1f) go.GetComponent<Rigidbody>().mass *= s.Mass; if (s.StopsHeavy) { v.armorDamagedBy = Vehicle.ArmorRating.AntiTank; v.targetType = Actor.TargetType.Armored; } v.canFireAtOwnVehicle = false;      // whoever shoots from it shoots past its own pillars and plates

            // ---- our look
            var body = Empty("body", root, new Vector3(0f, -s.Under, 0f)); var near = new List<Renderer>(); var far = new List<Renderer>(); Transform top = null, tip = null; if (s.TwoPart) Jointed(s, body);
            foreach (var n in new[] { "hull", "grilles", "grilles_burnt", "spare" }.Concat(s.Extras)) near.Add(Hang(s, n, body, Vector3.zero)); Kitted(s, v, body, near, far); if (s.Cover) { near.Add(Hang(s, "cover", body, Vector3.zero)); far.Add(Hang(s, "far_cover", body, Vector3.zero)); } body.Find("Reloaded grilles_burnt").gameObject.SetActive(false); far.Add(Hang(s, "far_hull", body, Vector3.zero)); if (s.Rear != null) for (int i = 0; i < s.Rear.Length; i++) near.Add(Hang(s, "rear" + i, Carries(s, body, s.Rear[i].Z), V(s.Rear[i])));
            for (int i = 0; i < s.Panes; i++) { var g = Hang(s, "glass" + i, body, Vector3.zero, "pane" + i); if (clear != null) g.sharedMaterial = clear; near.Add(g); }

            // Its wheels and their springs where ours are; more axles than two get copies. Ours hang under what the game turns and steers.
            int axles = s.Axles.Length; var wheelOf = new CarWheel[axles * 2]; var ends = go.GetComponentsInChildren<CarWheel>(true); if (ends.Length != 4) throw new Exception(ends.Length + " wheels");
            for (int i = 0; i < axles * 2; i++)
            {
                bool left = i < axles; int a = i % axles; var w = ends.First(q => q.transform.localPosition.x < 0f == left && q.transform.localPosition.z > 0f == (a < s.Steered && a < axles - 1)); if (a > 0 && a < axles - 1) { w = UnityEngine.Object.Instantiate(w.gameObject, root).GetComponent<CarWheel>(); w.name = "Wheel (" + i + ")"; v.disableOnDeath = v.disableOnDeath.Concat(new[] { w.gameObject }).ToArray(); } wheelOf[i] = w;
            }
            for (int i = 0; i < axles * 2; i++)
            {
                var w = wheelOf[i]; bool left = i < axles; string side = left ? "L" : "R"; var z = s.SpringAt(i); w.suspensionAcceleration *= 2f / axles * (s.Carry != null ? s.Carry[i % axles] : 1f); w.suspensionDrag *= s.Damping; w.suspensionHeight = s.Spring; w.wheelRadius = s.WheelR; if (i % axles > 0 && i % axles < s.Steered) w.turnAngle *= .62f; w.transform.localPosition = new Vector3(z.X, -s.Under + Rest * (w.suspensionHeight + s.WheelR) - w.suspensionHeight, z.Z);
                if (s.Tracked) { w.name = "Track spring " + i; w.rotate = false; w.turnAngle = 0f; Empty("wheel" + i, w.transform, Vector3.zero); continue; }      // only a spring: the track hangs on its axle, see OwnTracked
                foreach (var n in new[] { "wheel", "hub" }) { var r = Hang(s, n + side, w.wheelModel, Vector3.zero, n + i); r.transform.rotation = Quaternion.identity; near.Add(r); }
            }

            if (s.TwoPart) OnTwo(s, body, near, far); else if (s.Tracked) OnFour(s, body, near);

            // ---- seats: driver, gunner, the others. The game's jeep has two more in the back, switched off.
            var seats = v.seats.Where(x => x != (gun ? v.seats[1] : null)).ToList(); foreach (var n in new[] { "Back Seat", "Back Seat 2" }) { var t = root.Find(n); var x = t != null ? t.GetComponent<Seat>() : null; if (x != null && !seats.Contains(x)) seats.Add(x); }
            while (seats.Count < s.Seats.Length) { var x = UnityEngine.Object.Instantiate(seats[seats.Count - 1].gameObject, root).GetComponent<Seat>(); x.name = "Seat " + seats.Count; seats.Add(x); }
            for (int i = 0; i < seats.Count; i++)
            {
                bool used = i < s.Seats.Length; seats[i].gameObject.SetActive(used); if (!used) continue; var x = seats[i]; var p = s.Seats[i]; x.transform.position = at(p); x.transform.rotation = Quaternion.Euler(0f, s.SeatTurn != null ? s.SeatTurn[i] : 0f, 0f); x.exitOffset = Quaternion.Inverse(x.transform.rotation) * new Vector3((p.X < 0f ? -1f : 1f) * (s.Wide / 2f + .6f - Mathf.Abs(p.X)), Mathf.Min(0f, 1f - p.Y), 0f);      // from a high seat down beside it, not out into the air
                if (s.Behind(p.Z)) x.transform.SetParent(Carries(s, body, p.Z), true); var way = s.DoorOf(i); if (way != null) Through(way, i, x, at);
                if (s.Cabin) { x.enclosed = true; x.enclosedDamagedByDirectFire = true; x.soundMuffle = Seat.SoundMuffle.Off; if (s.Plates) x.type = Seat.Type.FreelookUnarmed; }      // nobody shoots out through armor
                var door = x.GetComponent<BoxCollider>(); if (door != null && way == null) { bool across = Mathf.Abs(x.transform.forward.x) > .5f; door.center = Quaternion.Inverse(x.transform.rotation) * new Vector3(p.X < 0f ? -.3f : .3f, .18f, across ? 0f : .05f); door.size = across ? new Vector3(.62f, 1.6f, 1.1f) : new Vector3(1.1f, 1.6f, .9f); }      // on a bench the next one sits .65 m on
            }
            var list = seats.Take(s.Seats.Length).ToList(); if (gun) list.Insert(1, v.seats[1]); v.seats = list; var wheel = root.Find("Steering_Wheel"); if (wheel != null)
            {
                near.Add(HandsOn(s, v, wheel, at));
            }

            // ---- the gun and who stands at it
            if (gun)
            {
                top = OpenGun(s, v, turret, root, at, near, far, clear);
            }
            else if (s.RoofGunMount != null) top = TubeGun(s, v, root, at, near, far);
            for (int i = 0; i < s.BedGuns.Length; i++) BedGun(s, v, i, root, at, near, far);
            if (s.MainGun != null)
            {
                var seat = UnityEngine.Object.Instantiate((v.seats.Count > 1 ? v.seats[v.seats.Count - 1] : seats[1]).gameObject, root).GetComponent<Seat>(); seat.gameObject.SetActive(true); seat.name = "Gunner Seat"; seat.transform.position = at(s.RoofGunner); seat.transform.rotation = Quaternion.identity; v.seats.Insert(1, seat);
                turret = SmallTurret(s, v, seat, at, near, far); var turn = turret.bearingTransform; if (!s.Below) seat.transform.SetParent(turn, true); top = turn.Find("Reloaded turret"); tip = turret.pitchTransform.Find("Reloaded gun"); Beside(s, seat);
                // The turret stays on a wreck, dark as the rest.
                v.disableOnDeath = v.disableOnDeath.Where(g => g != null && g.transform != turn).ToArray(); v.activateOnDeath = v.activateOnDeath.Where(g => g != null && g.name != Thrown).ToArray(); var thrown = Mounts.Find(root, Thrown); if (thrown != null) thrown.gameObject.SetActive(false);
            }
            var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, near.Where(r => r != null).ToArray()), new LOD(.0035f, far.Where(r => r != null).ToArray()) }); lod.localReferencePoint = new Vector3(0f, .4f, s.JointZ); lod.size = Mathf.Max(5f, s.Long, s.WholeLong);

            // ---- what a shot and the world meet
            foreach (var b in s.Boxes) { var on = b.On == VehicleOn.Hull ? Carries(s, body, (b.Z0 + b.Z1) / 2f) : b.On == VehicleOn.Gun ? tip : top; if (on == null) continue; var c = Box(b.Name, on, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, slip, b.Pass); if (b.Tilt != 0f) c.transform.localRotation = Quaternion.Euler(b.Tilt, 0f, 0f); }

            // Smoke over the engine; the jeep never burns, so the fire is the tank's.
            Burns(s, v, root, at);
            if (s.Rockets) go.AddComponent<OwnGrad>().Id = s.Key; else if (s.TwoPart) go.AddComponent<OwnTwoPart>().Id = s.Key; else if (s.Tracked) go.AddComponent<OwnTracked>().Id = s.Key; else go.AddComponent<OwnCar>().Id = s.Key;
            Plugin.Log.LogInfo("[Vehicles] " + s.Name + (s.Build != null ? " (" + s.Key + ")" : "") + " ready, " + near.Where(r => r != null && r.gameObject.activeSelf).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " triangles near, " + far.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " far, " + v.seats.Count + " seats, clear glass: " + (clear != null));
        }
        // The steering wheel: ours turns with the game's, and the driver's hands are on our rim: the jeep's leans 45 degrees and is .227 m wide from the middle. `theirs`: how wide the game's is.
        static Renderer HandsOn(VehicleSpec s, Vehicle v, Transform wheel, Func<P3, Vector3> at, float theirs = VehicleSpec.RimUsual)
        {
            wheel.position = at(s.Steering); var turns = wheel.GetComponent<SteeringWheel>(); if (turns != null && DriverView.Has(s)) turns.maxRotation = DriverView.Turn; wheel.localRotation = Quaternion.Euler(-s.SteerTilt, 180f, 0f); var rim = Hang(s, "steer", wheel, Vector3.zero); if (rim != null) rim.transform.rotation = Quaternion.identity;
            foreach (var h in new[] { v.seats[0].handTargetL, v.seats[0].handTargetR }) if (h != null && h.parent == wheel) { var p = h.localPosition; float k = s.SteerRim / theirs; var along = Quaternion.Euler(0f, 0f, DriverView.Has(s) ? (p.x > 0f ? DriverView.HandsAt : 180f - DriverView.HandsAt) - Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg : 0f); h.localPosition = along * new Vector3(p.x * k, p.y * k, p.z); h.localRotation = along * h.localRotation; }      // further up the rim, where he sees them
            return rim;
        }
        // The gun in the open and who stands at it: the game's turret of its jeep, with our gun, our mount and his eyes behind it. Returns what turns with it.
        static Transform OpenGun(VehicleSpec s, Vehicle v, MountedStabilizedTurret turret, Transform root, Func<P3, Vector3> at, List<Renderer> near, List<Renderer> far, Material clear)
        {
            var seat = v.seats[1]; foreach (var m in seat.GetComponents<MonoBehaviour>()) if (m != null && !(m is Seat)) UnityEngine.Object.DestroyImmediate(m);      // it followed the game's gun; ours carries it along
            var eyes = seat.camera; var idle = Mounts.Find(turret.transform, "Camera Idle"); var aim = Mounts.Find(turret.transform, "Camera Aim"); var rig = eyes != null ? eyes.transform.parent : null; seat.camera = null;      // the game moves its camera between those two places: we move the places
            RoofGun(s, v, turret, root, at, null, s.Ring); seat.camera = eyes; seat.exitOffset = new Vector3(s.Wide / 2f + .6f, Mathf.Min(0f, 1f - s.RoofGunner.Y), 0f); turret.clampX.enabled = s.Aside > 0f; turret.clampX.min = -s.Aside; turret.clampX.max = s.Aside; turret.clampY.min = -s.GunUp; turret.clampY.max = s.GunDown;
            var use = seat.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(0f, .9f, 0f); use.size = new Vector3(1f, 1.8f, .9f); }
            var mount = MountSpec.All.First(x => x.Id == s.RoofGunMount); var hold = Mounts.Find(turret.pitchTransform, Mounts.Hold); var eye = hold.TransformPoint(new Vector3(0f, mount.SightY, mount.EyeZ));
            if (aim != null) { aim.SetParent(turret.pitchTransform, false); aim.position = eye; aim.rotation = Quaternion.identity; }
            if (idle != null) { foreach (var m in idle.GetComponents<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(m); idle.SetParent(turret.pitchTransform, false); idle.position = eye + new Vector3(0f, s.EyeUp, -.06f); idle.rotation = Quaternion.identity; }
            if (rig != null) { rig.position = idle != null ? idle.position : eye; rig.rotation = Quaternion.identity; }

            if (s.Below) GunnerBelow(s, v, seat, turret, at, idle, aim, rig);

            var top = Empty("turret", turret.bearingTransform, Vector3.zero); top.position = new Vector3(at(s.Ring).x, -s.Under, at(s.Ring).z); near.Add(Hang(s, "turret", top, Vector3.zero)); far.Add(Hang(s, "far_turret", top, Vector3.zero)); var port = Hang(s, "port", top, Vector3.zero); if (port != null && clear != null) port.sharedMaterial = clear; near.Add(port);
            foreach (var n in s.KitTop) near.Add(Hang(s, "+" + n, top, Vector3.zero)); if (s.Shield != null) near.Add(Hang(s, "+" + s.Shield, turret.pitchTransform, new Vector3(0f, mount.Bore, 0f)));      // the gun's own shield tips with it
            return top;
        }
        // Smoke and fire where its engine is.
        static void Burns(VehicleSpec s, Vehicle v, Transform root, Func<P3, Vector3> at)
        {
            if (v.smokeParticles != null) v.smokeParticles.transform.position = at(s.Smoke); var tank = all_(VehicleSpawner.VehicleSpawnType.Tank); if (v.fireParticles == null && tank != null && tank.fireParticles != null)
            {
                var f = UnityEngine.Object.Instantiate(tank.fireParticles.gameObject, root); f.name = "Reloaded fire"; f.transform.position = at(s.Smoke); f.transform.localScale = tank.fireParticles.transform.localScale * .6f; v.fireParticles = f.GetComponent<ParticleSystem>();
            }
        }
        // Into and out of something with walls: whoever gets in looks at its door, whoever gets out stands outside it (the game goes level from the seat to there, then down to the ground).
        static void Through(VehicleDoor d, int place, Seat x, Func<P3, Vector3> at)
        {
            var t = x.transform; var back = Quaternion.Inverse(t.rotation); x.exitOffset = back * (at(d.Exit(place)) - t.position); var box = x.GetComponent<BoxCollider>(); if (box == null) return;
            var size = back * new Vector3(d.X1 - d.X0, d.Y1 - d.Y0, d.Z1 - d.Z0); box.center = back * (at(new P3((d.X0 + d.X1) / 2f, (d.Y0 + d.Y1) / 2f, (d.Z0 + d.Z1) / 2f)) - t.position); box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        // A gunner who sits inside: no hands on the gun, and he gets in and out over the right side.
        static void Beside(VehicleSpec s, Seat seat)
        {
            seat.animation = Seat.SitAnimation.Chair; seat.handTargetL = seat.handTargetR = null; seat.enclosed = true; seat.enclosedDamagedByDirectFire = true; seat.soundMuffle = Seat.SoundMuffle.Off; seat.exitOffset = new Vector3(s.Wide / 2f + .7f - s.RoofGunner.X, -s.RoofGunner.Y - .3f, 0f);
            var use = seat.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(s.Below ? s.Wide / 4f : 0f, .7f, 0f); use.size = new Vector3(s.Below ? s.Wide / 2f + .4f : s.Wide + .4f, 1.4f, 1.1f); }
        }
        // His gun is on the roof and he under it: the seat stays with the hull, his eyes are the sight that tips and turns with the gun.
        static void GunnerBelow(VehicleSpec s, Vehicle v, Seat seat, MountedStabilizedTurret w, Func<P3, Vector3> at, Transform idle, Transform aim, Transform rig)
        {
            seat.transform.SetParent(v.transform, false); seat.transform.position = at(s.RoofGunner); seat.transform.rotation = Quaternion.identity; Beside(s, seat);
            foreach (var t in new[] { rig != seat.transform && rig != v.transform ? rig : null, idle, aim }) if (t != null) { t.SetParent(w.pitchTransform, false); t.position = at(s.Sight); t.rotation = Quaternion.identity; }
            // What he sees is this camera, aiming or not. It sits beside the muzzle (Sight), so the barrel isn't in the picture.
            if (seat.camera != null) { w.aimCamera = seat.camera; seat.camera.nearClipPlane = .1f; foreach (var x in seat.camera.GetComponents<PlayerRecoilCamera>()) UnityEngine.Object.DestroyImmediate(x); }
            var yoke = Mounts.Find(w.bearingTransform, "Reloaded head"); if (yoke != null) yoke.gameObject.SetActive(false);      // the mount is ours
        }
        const float Rest = .902f;      // how much of a spring and its wheel is left under the car's weight: 9.81 over four springs of 25
        static Vehicle all_(VehicleSpawner.VehicleSpawnType type) { var go = ActorManager.instance.defaultVehiclePrefabs[(int)type]; return go != null ? go.GetComponent<Vehicle>() : null; }
    }

    // Lives on each car: its wheels, glass, fuel and fire.
    internal class OwnCar : OwnParts
    {
        protected CarWheel[] springs; protected GameObject[] wheels; GameObject spare; Transform turn; GameObject shatter;

        protected virtual void Awake()
        {
            Start_(); int n = State.Wheel.Length; var over = body.Find("Reloaded " + VehicleSpec.Periscopes); scopes = over != null ? over.GetComponent<Renderer>() : null; springs = new CarWheel[n]; wheels = new GameObject[n]; foreach (var w in GetComponentsInChildren<CarWheel>(true)) for (int i = 0; i < n; i++) { var t = Mounts.Find(w.transform, "Reloaded wheel" + i); if (t != null) { springs[i] = w; wheels[i] = t.gameObject; } }
            var x = body.Find("Reloaded spare"); spare = x != null ? x.gameObject : null; x = transform.Find("Windshield Shatter Effect"); shatter = x != null ? x.gameObject : null; FindRear(); if (s.Manned) turn = ((MountedStabilizedTurret)v.seats[1].weapons[0]).bearingTransform; int first = s.Manned ? 1 : 0; guns = v.seats.Where((q, k) => k == first && first == 1 || k > first && k <= first + s.BedGuns.Length).ToArray(); gunOut = guns.Select(q => q.exitOffset).ToArray();
        }
        Seat[] guns = new Seat[0]; Vector3[] gunOut; Renderer scopes; bool caged;      // guns: the places that turn with a gun
        static readonly System.Reflection.FieldInfo inAir = AccessTools.Field(typeof(ArcadeCar), "centerOfMassAir"), onGround = AccessTools.Field(typeof(ArcadeCar), "centerOfMassGrounded");
        // The game reads where the weight is when the car appears, so this comes after it.
        protected void Weigh(Vector3 inTheAir, Vector3 grounded) { if (car == null || inAir == null || onGround == null) return; inAir.SetValue(car, inTheAir); onGround.SetValue(car, grounded); v.rigidbody.centerOfMass = inTheAir; }
        void Balance()
        {
            if (car == null || s.Saddle || s.Axles == null) return; var at = OwnVehicles.V(s.Weight) - new Vector3(0f, s.Under, 0f); Weigh(at, at); v.rigidbody.inertiaTensor = OwnVehicles.V(s.Spread) * v.rigidbody.mass; v.rigidbody.inertiaTensorRotation = Quaternion.identity;
        }
        // Every second truck drives without its canvas.
        protected virtual void Start()
        {
            Balance(); if (!s.Cover || s.CoverStays || UnityEngine.Random.value < .5f) return; foreach (Transform t in body) if (t.name.StartsWith("Reloaded cover") || t.name == "Reloaded far_cover") t.gameObject.SetActive(false);
        }
        protected virtual void OnDestroy() { if (!ReferenceEquals(v, null)) OwnVehicles.Live.Remove(v); }

        internal override float TurretYaw { get { return turn != null ? Mathf.DeltaAngle(0f, turn.localEulerAngles.y + s.RoofTurn) : 0f; } }
        VehicleBox BoxOf(Collider c) { foreach (var b in s.Boxes) if (c.name.Length == b.Name.Length + 9 && c.name.EndsWith(b.Name)) return b; return null; }

        // ---------- hits ----------
        protected virtual Transform Back { get { return null; } }      // the rear part of one that bends in the middle (OwnTwoPart)
        // A bullet at one of its boxes: true = it goes on through it.
        internal override bool Through(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind)
        {
            if (dead || v.dead) return false; var b = BoxOf(hit.collider); if (b != null && VehicleSpec.IsCage(b.Name) && kind <= VehicleShot.Heavy) return true; if (b == null || b.Thin < (kind == VehicleShot.Heavy ? 1 : 2)) return false;
            bool first = !Again(p); var info = InfoOf(p, hit, way); if (b.Name.StartsWith("glass")) Crack(b.Name[5] - '0', hit.collider, info); if (!first) return true;
            Count(p, hit, way, kind, info);
            if (v.IsDamagedByRating(p.armorDamage)) { frame = Time.frameCount; v.Damage(new DamageInfo(DamageInfo.DamageSourceType.Projectile, p.killCredit, p.sourceWeapon) { healthDamage = p.Damage() * v.GetDamageMultiplier(p.armorDamage), point = hit.point, direction = way }); }
            return true;
        }

        // The game is about to let it burst or stop here.
        internal override void Shot(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind)
        {
            if (dead || v.dead) return; frame = Time.frameCount; times = 1f; caged = false; bool small = kind <= VehicleShot.Heavy; if (small && Again(p)) { times = 0f; return; }      // counted where it came in
            var b = BoxOf(hit.collider); if (small && (b == null || b.Thin > 0 || !b.Pass || b.On != VehicleOn.Hull)) { if (s.Plates) times = 0f; return; }      // the metal stopped it; only the engine and the wheels are open to it
            if (b != null && kind == VehicleShot.Rocket && VehicleSpec.IsCage(b.Name) && UnityEngine.Random.value < s.CageBreaks) { caged = true; times = VehicleSpec.Caged; Tell("Rocket broke on the cage", InfoOf(p, hit, way), ""); return; }
            var info = InfoOf(p, hit, way); Count(p, hit, way, kind, info); if (b != null && b.Name.StartsWith("glass")) Crack(b.Name[5] - '0', hit.collider, info);
        }

        void Count(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind, DamageInfo info)
        {
            Met(p); var h = Back == null ? s.Meet(P(body.InverseTransformPoint(hit.point)), P(body.InverseTransformDirection(way)), TurretYaw, kind) : s.Meet(P(body.InverseTransformPoint(hit.point)), P(body.InverseTransformDirection(way)), TurretYaw, kind, P(Back.InverseTransformPoint(hit.point)), P(Back.InverseTransformDirection(way))); if (kind >= VehicleShot.Heavy && IsLoad(hit.collider) && !h.Parts.Contains(VehiclePart.Ammo)) h.Parts.Insert(0, VehiclePart.Ammo); times = h.Times;
            if (kind >= VehicleShot.Heavy) Plugin.Log.LogInfo("[Vehicles] " + v.name + " hit by a " + kind.ToString().ToLowerInvariant() + ", " + hit.collider.name.Replace("Reloaded ", "") + ", damage x" + h.Times + (h.Parts.Count > 0 ? ", " + string.Join(" and ", h.Parts.Select(x => x.ToString()).ToArray()) : ""));
            foreach (var part in h.Parts) { if (v.dead) return; if (VehicleSpec.IsMan(part)) Man(part, info); else Break(part, State.Wear(part, kind, Time.time), info); }
        }

        internal override void Damaged(ref DamageInfo info)
        {
            if (dead || v.dead) return; bool now = frame == Time.frameCount;
            if (info.type == DamageInfo.DamageSourceType.Projectile || caged && now && info.type == DamageInfo.DamageSourceType.Explosion) { if (now) info.healthDamage *= times; return; }
            bool mine = info.type == DamageInfo.DamageSourceType.StickyExplosive; if (!mine && (info.type != DamageInfo.DamageSourceType.Explosion || now || info.healthDamage < 100f)) return;
            var wheel = s.BlastTakes(P(body.InverseTransformPoint(OwnVehicles.LastExplosion)), mine ? 3f : .6f, Back != null ? P(Back.InverseTransformPoint(OwnVehicles.LastExplosion)) : (P3?)null); if (wheel != VehiclePart.None) Break(wheel, State.Wear(wheel, VehicleShot.Shell, Time.time), info);
        }

        // A shell went through where somebody sits.
        void Man(VehiclePart part, DamageInfo info) { int i = s.SeatOf(part); if (i < 0 || i >= v.seats.Count || !v.seats[i].IsOccupied()) return; Tell(part == VehiclePart.Driver ? "Driver hit" : part == VehiclePart.Gunner ? "Gunner hit" : "Passenger hit", info, Yours_); Kill(v.seats[i], info); }

        void Crack(int i, Collider pane, DamageInfo info)
        {
            pane.enabled = false; if (i >= State.Glass.Length || State.Glass[i]) return; State.Glass[i] = true; body.Find("Reloaded pane" + i).GetComponent<MeshFilter>().sharedMesh = OwnVehicles.Piece(s, "glass" + i + "x"); Plugin.Log.LogInfo("[Vehicles] " + v.name + ": windshield broken");
            if (shatter != null) { shatter.SetActive(false); shatter.transform.position = pane.transform.position; shatter.SetActive(true); }
        }

        void Break(VehiclePart part, string say, DamageInfo info)
        {
            if (say == null) return; if (part == VehiclePart.Ammo) say = "Rockets hit"; Tell(say, info, Yours_); if (part == VehiclePart.Ammo) { Loads(info); return; } if (VehicleSpec.IsWheel(part)) { Off_(part - VehiclePart.Wheel0); return; } if (part == VehiclePart.TrackL) { Torn(); return; }
            if (part == VehiclePart.Engine) { body.Find("Reloaded grilles").gameObject.SetActive(false); body.Find("Reloaded grilles_burnt").gameObject.SetActive(true); }
            if (State.Fire && v.fireParticles != null) { var p = part == VehiclePart.Engine ? s.Smoke : s.AmmoFire; v.fireParticles.transform.position = body.TransformPoint(OwnVehicles.V(p)); } Light(info);
        }

        protected virtual void Torn() { }
        // A truck with rockets on it (OwnGrad): is that box part of the launcher, and what happens when they are hit.
        protected virtual bool IsLoad(Collider c) { return false; }
        protected virtual void Loads(DamageInfo info) { }
        // The wheel flies off and the car stands on what is left: the game's spring reaches down only as far as that.
        protected virtual void Off_(int i)
        {
            var w = wheels[i]; if (w == null) return; w.SetActive(false); springs[i].wheelRadius = s.HubR; Ground(i, false);
            FlyingPart.Throw(w.GetComponent<MeshFilter>().sharedMesh, OwnVehicles.Look(s), w.transform, v.Velocity() + body.right * (i < s.Axles.Length ? -1f : 1f) * UnityEngine.Random.Range(2f, 4f) + Vector3.up * UnityEngine.Random.Range(2f, 4f));
        }
        string Yours_ { get { return s.Boat ? "Your boat: " : "Your car: "; } }
        protected virtual void Ground(int i, bool on) { var t = body.Find("Reloaded wheel box" + i); if (t != null) t.GetComponent<Collider>().enabled = on; }
        protected override void Mended(VehiclePart p)
        {
            if (!VehicleSpec.IsWheel(p)) return; int i = p - VehiclePart.Wheel0; if (wheels[i] == null) return; wheels[i].SetActive(true); springs[i].wheelRadius = s.WheelR; Ground(i, true); if (spare != null) spare.SetActive(false); if (s.FirstWheel < VehicleState.RepairSeconds) { var at = body.Find("Reloaded spare box"); if (at != null) at.gameObject.SetActive(false); }      // the first one is the spare
        }

        // ---------- each frame ----------
        protected virtual void Update()
        {
            if (dead || Time.deltaTime <= 0f) return;
            try
            {
                if (scopes != null) { var me = LocalPlayer.actor; bool inside = !v.dead && me != null && !me.dead && me.seat == v.seats[0] && LocalPlayer.controller != null && !LocalPlayer.controller.UseThirdPersonVehicleCamera(); if (scopes.enabled == inside) scopes.enabled = !inside; }
                if (v.dead) { if (!wreck) Wreck(); return; } float now = Time.time; Tend(v.HasDriver(), now - MechanicAt < 3f, Stands, now); if (v.dead) return;
                float go = State.Drives(now) ? State.Pace : 0f; Drive(go, State.Steers); Smoke(); if (rear.Length > 0) Doors(now); for (int i = 0; i < guns.Length; i++) guns[i].exitOffset = Quaternion.Inverse(guns[i].transform.rotation) * body.rotation * gunOut[i];      // he gets out beside the car wherever the gun points
            }
            catch (Exception e) { Off(e); }
        }

        // A bare hub drags: it pulls to that side and slows down. With half the wheels gone it is stuck; without an engine it rolls out.
        protected virtual void FixedUpdate()
        {
            if (dead || v == null || v.dead || v.rigidbody == null) return; int off = State.WheelsOff, n = s.Axles.Length; if (off == 0 && !State.Engine && !State.TrackL) return; var w = v.rigidbody.velocity; w.y = 0f; v.rigidbody.AddForce(-w * State.Drags(w.magnitude), ForceMode.Acceleration);
            if (off == 1) { bool left = Array.IndexOf(State.Wheel, true) < n; v.rigidbody.AddRelativeTorque(0f, (left ? -1f : 1f) * Mathf.Clamp(v.LocalVelocity().z, -6f, 6f) * (s.Sled ? .3f : .12f), 0f, ForceMode.Acceleration); }
        }

        // Burnt out: dark, on its hubs (the game takes the wheels away).
        protected virtual void Wreck()
        {
            Sooty(); for (int i = 0; i < State.Wheel.Length; i++)
            {
                var at = OwnVehicles.V(s.WheelAt(i)); var r = OwnVehicles.Hang(s, i < s.Axles.Length ? "hubL" : "hubR", body, at, "burnt hub" + i); if (r != null) r.sharedMaterial = OwnVehicles.Burnt(s);
                var g = OwnVehicles.Empty("hub box" + i, body, at); var c = g.gameObject.AddComponent<SphereCollider>(); c.radius = s.HubR;
            }
        }
    }
}
