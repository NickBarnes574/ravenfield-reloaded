// Our motorcycles on the game's two-seat quad (PROWLER), as the snowmobiles are. The quad's body stays upright underneath: four springs, its engine, its sound, its driving. What one sees leans: bike, riders, and everything a shot can meet
// hang on "body", which turns about the line where the wheels touch the ground. RidingModel.cs says how far, and what that does; Riding.cs reads the sticks and keys and does the camera. Rules and numbers: VehicleBikes.cs; what cars share: OwnCar.
// A bot drives it as the car it is for the game, and leans as the turn asks; only losing a wheel throws him off. With a sidecar nobody leans and nobody falls. docs/VEHICLES.md, "Motorcycles".
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        static GameObject MakeBike(VehicleSpec s)
        {
            var from = ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Quad]; if (!TheirQuad(from)) throw new Exception("another kind of quad: " + (from != null ? from.name : "none"));
            var go = GunKit.CopyRound(from, s.Name); go.name = "Reloaded " + s.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            try { DressBike(s, go); return go; } catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        static void DressBike(VehicleSpec s, GameObject go)
        {
            var b = s.Bike; var root = go.transform; var v = go.GetComponent<ArcadeCar>(); Func<P3, Vector3> at = p => root.TransformPoint(new Vector3(p.X, p.Y - s.Under, p.Z));
            var ends = go.GetComponentsInChildren<CarWheel>(true); var bars = go.GetComponentInChildren<SteeringWheel>(true); if (ends.Length != 4) throw new Exception(ends.Length + " wheels"); if (bars == null || bars.transform.parent == root) throw new Exception("its handlebar is not where we know it");

            // Its look and its colliders off.
            var box = root.Find("Collider"); var slip = box != null && box.GetComponent<Collider>() != null ? box.GetComponent<Collider>().sharedMaterial : null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null) UnityEngine.Object.DestroyImmediate(c);
            float middle = b.Leans ? 0f : b.Side * b.SideX / 2f; v.teamColorMaterials = new MaterialTarget[0]; v.name = s.Name; v.maxHealth = s.Health; v.avoidanceSize = new Vector2(s.Wide / 2f + .25f, s.Long / 2f + .25f); v.ramSize = new Vector3(s.Wide / 2f, .5f, s.Long / 2f); v.ramOffset = new Vector3(middle, .7f - s.Under, 0f);
            v.acceleration *= s.Pull; v.reverseAcceleration *= s.Pull * .5f; v.baseTurnTorque *= s.Turning; v.speedTurnTorque *= s.Turning; v.canFireAtOwnVehicle = false; if (!b.Leans) v.avoidanceSize.x = b.SideX + .2f;

            // ---- our look: all of it on the body, which leans
            var body = Empty("body", root, new Vector3(0f, -s.Under, 0f)); var near = new List<Renderer>(); var far = new List<Renderer>();
            foreach (var n in new[] { "hull", "grilles", "grilles_burnt" }.Concat(b.Pieces)) near.Add(Hang(s, n, body, Vector3.zero)); body.Find("Reloaded grilles_burnt").gameObject.SetActive(false); far.Add(Hang(s, "far_hull", body, Vector3.zero)); Kitted(s, v, body, near, far); if (b.FarSide != null) far.Add(Hang(s, b.FarSide, body, Vector3.zero));

            // The springs: short posts under the wheels' axles. At rest they are as far in as four of them are under 9.81.
            foreach (var w in ends)
            {
                bool left = w.transform.localPosition.x < 0f, front = w.transform.localPosition.z > 0f; float reach = w.suspensionHeight + s.WheelR, rest = 1f - 9.81f / (ends.Length * w.suspensionAcceleration); w.wheelRadius = s.WheelR; w.rotate = false; w.turnAngle = 0f;
                w.transform.localPosition = new Vector3(b.SpringAt(left), -s.Under + rest * reach - w.suspensionHeight, front ? s.Axles[0] : -s.Axles[0]);
            }

            // Handlebar and fork: one piece, turning about the steering head, and the front wheel in it. His hands go with it.
            var post = bars.transform.parent; if (post.parent != body) post.SetParent(body, true); var hands = new[] { v.seats[0].handTargetL, v.seats[0].handTargetR }; var held = hands.Select(h => h != null ? h.rotation : Quaternion.identity).ToArray(); post.position = at(s.Bars); post.rotation = Quaternion.Euler(-90f - s.BarsTilt, 0f, 0f); bars.transform.localPosition = Vector3.zero; bars.transform.localRotation = Quaternion.identity; bars.maxRotation = s.SkiTurn;
            for (int i = 0; i < 2; i++) if (hands[i] != null) { hands[i].SetParent(bars.transform, true); hands[i].position = at(new P3(s.Bars.X + (i == 0 ? -s.Grip.X : s.Grip.X), s.Bars.Y + s.Grip.Y, s.Bars.Z + s.Grip.Z)); hands[i].rotation = held[i]; }
            var fork = Empty("fork", bars.transform, Vector3.zero); fork.rotation = Quaternion.identity; near.Add(Hang(s, "bars", fork, Vector3.zero)); foreach (var n in s.Extras.Concat(s.KitFork.Select(x => "+" + x))) near.Add(Hang(s, n, fork, Vector3.zero));
            for (int i = 0; i < b.At.Length; i++)
            {
                var on = i == 0 ? fork : body; var p = i == 0 ? V(b.At[i] - s.Bars) : V(b.At[i]); near.Add(Hang(s, b.Wheel(i), on, p, "wheel" + i)); var hub = Hang(s, b.Wheel(i, true), on, p, "hub" + i); near.Add(hub); hub.gameObject.SetActive(false);
            }

            // ---- seats
            if (s.Seats.Length < 2) { UnityEngine.Object.DestroyImmediate(v.seats[1].gameObject); v.seats.RemoveAt(1); }
            for (int i = 0; i < v.seats.Count; i++)
            {
                var x = v.seats[i]; var p = s.Seats[i]; x.transform.SetParent(body, true); x.transform.position = at(p); x.transform.rotation = Quaternion.identity; x.animation = Seat.SitAnimation.Quad; x.exitOffset = new Vector3((i == 0 ? -1f : 1f) * (b.Side == (i == 0 ? -1 : 1) ? -1f : 1f) * .95f, Mathf.Min(0f, .9f - p.Y), 0f);      // never out into the sidecar
                var door = x.GetComponent<BoxCollider>(); if (door != null) { door.center = new Vector3(0f, -.1f, i == 0 ? .45f : -.25f); door.size = new Vector3(.8f, 1.4f, i == 0 ? 1.3f : .8f); }      // you point at the front half to drive, at the rear one to ride along
            }
            if (v.seats.Count > 1) v.seats[1].type = Seat.Type.FreelookArmed; if (s.Manned) Gunner(s, v, root, body, at, near, far);

            var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, near.Where(r => r != null).ToArray()), new LOD(.0035f, far.Where(r => r != null).ToArray()) }); lod.localReferencePoint = new Vector3(middle, -.15f, 0f); lod.size = 4f;
            foreach (var x in s.Boxes) { var c = Box(x.Name, body, x.X0, x.X1, x.Y0, x.Y1, x.Z0, x.Z1, slip, x.Pass); if (x.Tilt != 0f) c.transform.localRotation = Quaternion.Euler(x.Tilt, 0f, 0f); }
            Burns(s, v, root, at); go.AddComponent<OwnBike>().Id = s.Key;
            Plugin.Log.LogInfo("[Vehicles] " + s.Name + " ready, " + near.Where(r => r != null && r.gameObject.activeSelf).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " triangles near, " + far.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " far");
        }
    }

    internal static partial class OwnVehicles
    {
        // The man in the sidecar and his gun: the jeep's gun as on a boat, but he sits, his feet under the nose, and takes along only a part of his gun's turn (OwnBike).
        static void Gunner(VehicleSpec s, Vehicle v, Transform root, Transform body, Func<P3, Vector3> at, List<Renderer> near, List<Renderer> far)
        {
            var w = JeepGun(v); OpenGun(s, v, w, root, at, near, far, null); w.transform.SetParent(body, true); var seat = v.seats[1]; seat.transform.SetParent(body, true); seat.transform.position = at(s.RoofGunner); seat.transform.rotation = Quaternion.identity; seat.animation = Seat.SitAnimation.Quad;
            seat.exitOffset = new Vector3(s.Bike.Side * (s.Bike.SideX - Mathf.Abs(s.RoofGunner.X) + .7f), .2f, 0f); var use = seat.GetComponent<BoxCollider>(); if (use != null) { use.center = new Vector3(0f, .4f, .1f); use.size = new Vector3(.75f, 1.3f, 1.5f); }
        }
    }

    // Lives on each motorcycle.
    internal class OwnBike : OwnCar
    {
        readonly Rider[] riders = { new Rider(), new Rider(), new Rider() }; readonly RidingModel ride = new RidingModel();
        static readonly Vector3 room = new Vector3(.2f, 0f, -.12f);      // as on a snowmobile: while you drive and look out yourself, whoever sits behind makes room
        const float Aside = .24f, Over = .08f, UpIn = .9f, DownIn = .4f;      // while you ride behind, you sit this much to the right and higher; seconds to stand it up, and to lie down
        Seat rides; BikeSpec b; SteeringWheel bars; CarWheel[] posts; GameObject[] hubs; Transform[] turning; float[] rest; Vector3[] outs; Vector3 behind, flat; float[] spun = new float[3]; float slides, lying, side = 1f, lost, shown, sag, sagBack;

        internal bool Down { get; private set; }      // it lies on its side
        internal BikeSpec Frame { get { return b; } } internal RidingModel Ride { get { return ride; } } internal VehicleSpec Spec_ { get { return s; } }
        internal float Lean { get { return shown; } } internal bool Dead { get { return dead || v == null || v.dead; } }

        protected override void Awake()
        {
            base.Awake(); b = s.Bike; bars = GetComponentInChildren<SteeringWheel>(true); hubs = new GameObject[b.At.Length]; turning = new Transform[b.At.Length]; rest = new float[b.At.Length];
            for (int i = 0; i < b.At.Length; i++) { turning[i] = Mounts.Find(body, "Reloaded wheel" + i); wheels[i] = turning[i].gameObject; hubs[i] = Mounts.Find(body, "Reloaded hub" + i).gameObject; rest[i] = turning[i].localPosition.y; }
            posts = GetComponentsInChildren<CarWheel>(true); slides = car.slideDrag; outs = v.seats.Select(x => Quaternion.Inverse(transform.rotation) * x.transform.rotation * x.exitOffset).ToArray(); int last = s.SeatOf(VehiclePart.Passenger1); if (s.Seats.Length > 1 && last < v.seats.Count) { rides = v.seats[last]; behind = rides.transform.localPosition; } shown = b.Leans ? BikeSpec.Stands : 0f;
        }
        // Its weight midway between the springs and low; as hard to turn and tip as something of its length with a rider on it.
        protected override void Start()
        {
            base.Start(); var c = new Vector3(b.Middle, .48f - s.Under, 0f); Weigh(c, c); var r = v.rigidbody; if (r == null) return; float wide = b.Leans ? .25f : .6f; r.inertiaTensor = new Vector3(.55f, .6f, wide) * r.mass; r.inertiaTensorRotation = Quaternion.identity;
        }

        bool You { get { return v.HasDriver() && !v.Driver().aiControlled; } }
        internal bool Yours { get { return b.Leans && !Dead && LocalPlayer.actor != null && !LocalPlayer.actor.dead && v.seats[0].occupant == LocalPlayer.actor; } }      // you ride it, leaning and all
        int Touching(bool front) { int n = 0; foreach (var w in posts) if (w != null && w.isTouchingGround && w.transform.localPosition.z > 0f == front) n++; return n; }

        // ---------- riding ----------
        protected override void FixedUpdate()
        {
            if (Dead || v.rigidbody == null) return; try { Rides(Time.fixedDeltaTime); } catch (Exception e) { Off(e); }
        }
        void Rides(float dt)
        {
            var r = v.rigidbody; if (State.WheelsOff > 0 || State.Engine) { var w = r.velocity; w.y = 0f; r.AddForce(-w * State.Drags(w.magnitude), ForceMode.Acceleration); }
            if (!b.Leans) { if (State.Wheel.Length > 2 && State.Wheel[2]) r.AddRelativeTorque(0f, b.Side * Mathf.Clamp(v.LocalVelocity().z, -6f, 6f) * .3f, 0f, ForceMode.Acceleration); return; }      // pulls to the side that drags

            int front = Touching(true), rear = Touching(false); bool ground = front + rear >= 2; var up = Vector3.up; RaycastHit under; if (Physics.Raycast(transform.position, Vector3.down, out under, 6f, 1)) up = under.normal;
            var local = v.LocalAngularVelocity(); var speed = v.LocalVelocity(); var t = transform;
            // Two wheels don't stand by themselves, and this body never leans: it is held upright against the ground.
            if (ground) { float tipped = Vector3.Dot(Vector3.Cross(t.up, up), t.forward); r.AddTorque(t.forward * (tipped * 60f - Vector3.Dot(r.angularVelocity, t.forward) * 9f), ForceMode.Acceleration); }

            var now = r.velocity; now.y = 0f; float drop = flat.magnitude - now.magnitude; flat = now; lost = lost * .8f + Mathf.Max(0f, drop - 20f * dt);
            if (Down) { r.AddForce(-now * 3f, ForceMode.Acceleration); r.AddTorque(-r.angularVelocity * 4f, ForceMode.Acceleration); car.slideDrag = slides; return; }
            if (!You) { car.slideDrag = slides; ride.Lean += (v.HasDriver() && ground ? Mathf.Clamp(RidingModel.Needs(speed.z, local.y), -RidingModel.Most, RidingModel.Most) - ride.Lean : -ride.Lean) * Mathf.Min(1f, 5f * dt); ride.Tip *= 1f - Mathf.Min(1f, 5f * dt); return; }

            var ask = Riding.Ask(v.Driver()); var f = new RideFelt { Speed = speed.z, Side = speed.x, Ground = ground, Lost = lost, Roll = -Mathf.Asin(Mathf.Clamp(Vector3.Dot(t.right, up), -1f, 1f)) * Mathf.Rad2Deg, Pitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(t.forward, up), -1f, 1f)) * Mathf.Rad2Deg };
            if (Vector3.Dot(t.up, up) < 0f) f.Roll = 180f; if (lying > .25f) return; string fell = ride.Step(ask, f, Riding.Help, dt); if (fell != null) { Falls(fell, f.Roll); return; } car.slideDrag = slides * ride.Hold;
            if (!ground)
            {
                float nose, over; RidingModel.InAir(ask, f.Roll, f.Pitch, Riding.Help, out nose, out over); if (front + rear > 0) return; r.AddRelativeTorque((-nose - local.x) * 6f, -local.y * 2f, (-over - local.z) * 6f, ForceMode.Acceleration); return;
            }
            // Steering: the game's own turning is off while you ride (Update), its drag on turning is still there.
            r.AddRelativeTorque(0f, (ride.Turn - local.y) * 8f + ride.Turn * car.groundAngularDrag, 0f, ForceMode.Acceleration);
            if (ride.Stop > 0f) r.AddForce(-t.forward * Mathf.Sign(speed.z) * Mathf.Min(ride.Stop, Mathf.Abs(speed.z) / dt), ForceMode.Acceleration);
        }

        // Down it goes: everybody off, and it stays on its side until somebody gets on again.
        void Falls(string why, float roll = 0f)
        {
            if (Down || !b.Leans) return; float with = Mathf.Abs(roll) > 15f ? roll : Mathf.Abs(shown) > 3f ? shown : UnityEngine.Random.value - .5f; side = with < 0f ? -1f : 1f; Down = true; ride.Reset(); lost = 0f; var go = v.Velocity(); bool yours = Mine; Plugin.Log.LogInfo("[Vehicles] " + v.name + " down at " + (go.magnitude * 3.6f).ToString("0") + " km/h: " + why);
            foreach (var x in v.seats.ToArray())
            {
                if (!x.IsOccupied()) continue; var a = x.occupant; float hurt = RidingModel.Hurts(go.magnitude, a.health) * b.FallHurts; a.KnockOver(go.normalized * 60f + Vector3.up * 50f); if (hurt > 0f && !a.dead) a.Damage(new DamageInfo(DamageInfo.DamageSourceType.FallDamage, null, null) { healthDamage = hurt, point = a.CenterPosition(), direction = Vector3.down });
            }
            if (yours) { Toast.Show(why + ". Get on again to pick it up", 3.5f); Plugin.Rumble(.9f, .7f, 250); }
        }

        // ---------- each frame ----------
        protected override void Update()
        {
            base.Update(); if (Dead || Time.deltaTime <= 0f) return;
            try
            {
                float dt = Time.deltaTime; bool someone = v.HasDriver(); if (Down && someone) { Down = false; ride.Reset(); } lying = Mathf.MoveTowards(lying, Down ? 1f : 0f, dt / (Down ? DownIn : UpIn));
                if (lying > .25f) Drive(0f, 0f); else if (b.Leans && someone && You) { car.baseTurnTorque = car.speedTurnTorque = 0f; car.acceleration *= ride.Push; }
                float speed = v.LocalVelocity().z; if (bars != null) bars.maxRotation = s.SkiTurn / (1f + Mathf.Abs(speed) / (b.Leans ? 6f : 14f)); Poses(speed, dt); Seats();
                if (s.Manned) v.seats[1].transform.localRotation = Quaternion.Euler(0f, TurretYaw * b.Follows, 0f);
                if (rides != null) { bool you = rides.IsOccupied() && !rides.occupant.aiControlled; var to = behind + (you ? new Vector3(Aside, Over, 0f) : Out ? room : Vector3.zero); if (rides.transform.localPosition != to) rides.transform.localPosition = to; }
            }
            catch (Exception e) { Off(e); }
        }

        void Poses(float speed, float dt)
        {
            // Lean, and a wheel in the air, about the wheel that stays down.
            float stand = v.HasDriver() ? ride.Lean : Mathf.Abs(speed) > 1f ? 0f : BikeSpec.Stands; shown += (stand - shown) * (1f - Mathf.Exp(-dt * (v.HasDriver() ? 14f : 4f))); float lie = Mathf.SmoothStep(0f, 1f, lying), lean = b.Leans ? Mathf.Lerp(shown, side * BikeSpec.Lies, lie) : 0f, tip = ride.Tip * (1f - lie);
            // Each end rides on its two springs, and lower on a bare hub.
            float f = Mathf.Lerp(sag, State.Wheel[0] ? b.HubR[0] - b.R[0] : 0f, Mathf.Min(1f, dt * 8f)), r = Mathf.Lerp(sagBack, State.Wheel[1] ? b.HubR[1] - b.R[1] : 0f, Mathf.Min(1f, dt * 8f)); sag = f; sagBack = r; float long_ = b.At[0].Z - b.At[1].Z; tip += Mathf.Atan2(f - r, long_) * Mathf.Rad2Deg;
            var turn = Quaternion.Euler(-tip, 0f, 0f); var foot = new Vector3(0f, 0f, ride.Tip >= 0f ? b.At[1].Z : b.At[0].Z); body.localPosition = new Vector3(0f, -s.Under + (ride.Tip >= 0f ? r : f) + lie * BikeSpec.Sinks, 0f) + foot - turn * foot; body.localRotation = turn * Quaternion.Euler(0f, 0f, -lean);
            for (int i = 0; i < turning.Length; i++)
            {
                if (State.Wheel[i]) continue; float in_ = 0f; int n = 0; bool front = i == 0; foreach (var w in posts) if (w != null && w.transform.localPosition.z > 0f == front && (b.Leans || (Mathf.Abs(w.transform.localPosition.x) > .5f) == (i == 2))) { in_ += w.isTouchingGround ? w.transform.localPosition.y + s.Under - s.WheelR : -.07f; n++; }
                var p = turning[i].localPosition; p.y = Mathf.MoveTowards(p.y, rest[i] + (n > 0 ? Mathf.Clamp(in_ / n, -.09f, .12f) : 0f), dt * 1.5f); turning[i].localPosition = p; spun[i] = Mathf.Repeat(spun[i] + speed / b.R[i] * Mathf.Rad2Deg * dt, 360f); turning[i].localRotation = Quaternion.Euler(spun[i], 0f, 0f);
            }
        }
        // They get off beside it, however far it leans.
        void Seats() { if (!b.Leans) return; for (int i = 0; i < v.seats.Count && i < outs.Length; i++) v.seats[i].exitOffset = Quaternion.Inverse(v.seats[i].transform.rotation) * transform.rotation * outs[i]; }

        internal bool Out { get { return ClearGlass.LooksOut(v) && LocalPlayer.actor.seat == v.seats[0]; } }      // you drive, and see it with your own eyes
        void LateUpdate()
        {
            if (Dead) return;
            try
            {
                var feet = b.Peg - s.Seats[0]; riders[0].Tick(v.seats[0], true, Out, feet, b.Leans ? -shown * .3f : 0f); if (rides != null) riders[1].Tick(rides, false, false, b.PegRear - s.Seats[1]);
                if (s.Manned) { var g = v.seats[1]; if (!(ClearGlass.LooksOut(v) && LocalPlayer.actor.seat == g)) riders[2].Tick(g, true, false, new P3(Mathf.Abs(b.GunnerFeet.X - s.RoofGunner.X), b.GunnerFeet.Y - s.RoofGunner.Y, b.GunnerFeet.Z - s.RoofGunner.Z), TurretYaw * b.Sways, TurretYaw * b.Twists); } if (Yours) Riding.Looks(this, Out);
            }
            catch (Exception e) { Off(e); }
        }

        // ---------- damage ----------
        protected override void Off_(int i)
        {
            var w = wheels[i]; if (w == null) return; FlyingPart.Throw(w.GetComponent<MeshFilter>().sharedMesh, GunKit.LoosePaint(s.Model), w.transform, v.Velocity() + body.right * UnityEngine.Random.Range(-2.5f, 2.5f) + Vector3.up * UnityEngine.Random.Range(2f, 4f)); w.SetActive(false); hubs[i].SetActive(true); Rolls(i, false); if (i < 2) Falls((i == 0 ? "Front" : "Rear") + " wheel off");
        }
        void Rolls(int i, bool on) { var t = body.Find("Reloaded wheel box" + i); if (t != null) t.GetComponent<Collider>().enabled = on; }
        protected override void Mended(VehiclePart p) { if (!VehicleSpec.IsWheel(p)) return; int i = p - VehiclePart.Wheel0; if (wheels[i] == null) return; wheels[i].SetActive(true); hubs[i].SetActive(false); Rolls(i, true); }

        // Burnt out: it lies on its side, dark, on its own boxes (the game takes the springs away).
        protected override void Wreck()
        {
            Sooty(); if (b.Leans) body.localRotation = Quaternion.Euler(0f, 0f, -side * BikeSpec.Lies); for (int i = 0; i < b.At.Length; i++) { var g = OwnVehicles.Empty("hub box" + i, body, OwnVehicles.V(b.At[i])); var c = g.gameObject.AddComponent<SphereCollider>(); c.radius = b.HubR[i] * .8f; }
        }
    }
}
