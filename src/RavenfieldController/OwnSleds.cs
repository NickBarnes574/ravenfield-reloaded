// Our snowmobiles on the game's two-seat quad (PROWLER): the TITAN and the A-1. The quad stays underneath: its four springs (two under the skis, two under the track), its engine's sound, driving and seats. The driver sits at the
// bars as on the quad; the passenger, who looks backward there, looks ahead here and keeps his own gun. Rules and numbers: VehicleSleds.cs; what cars share (hits, glass, fire, repairs): OwnCar in OwnCars.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        static bool TheirQuad(GameObject prefab) { var v = prefab != null ? prefab.GetComponent<ArcadeCar>() : null; return v != null && !v.tankTurning && v.name == "PROWLER" && v.seats.Count == 2; }

        // Snow maps: the quad becomes a snowmobile there and nowhere else. The map's plugin says so once, through reflection, when it makes its map entry, so keep the name.
        static readonly HashSet<string> snow = new HashSet<string>();
        public static void SetSnowmobiles(string scene, bool on) { if (string.IsNullOrEmpty(scene)) return; if (on) snow.Add(scene); else snow.Remove(scene); }
        internal static bool Snow { get { var m = GameManager.instance != null ? GameManager.instance.lastMapEntry : null; return m != null && m.sceneName != null && snow.Contains(m.sceneName); } }

        static GameObject MakeSled(VehicleSpec s)
        {
            var from = ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Quad]; if (!TheirQuad(from)) throw new Exception("another kind of quad: " + (from != null ? from.name : "none"));
            var go = GunKit.CopyRound(from, s.Name); go.name = "Reloaded " + s.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            try { DressSled(s, go); return go; } catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        static void DressSled(VehicleSpec s, GameObject go)
        {
            var root = go.transform; var v = go.GetComponent<ArcadeCar>(); Func<P3, Vector3> at = p => root.TransformPoint(new Vector3(p.X, p.Y - s.Under, p.Z));
            var ends = go.GetComponentsInChildren<CarWheel>(true); var bars = go.GetComponentInChildren<SteeringWheel>(true); if (ends.Length != 4) throw new Exception(ends.Length + " wheels"); if (bars == null || bars.transform.parent == root) throw new Exception("its handlebar is not where we know it");

            // Its look and its colliders off. The see-through paint comes from the game's jeep.
            var box = root.Find("Collider"); var slip = box != null && box.GetComponent<Collider>() != null ? box.GetComponent<Collider>().sharedMaterial : null; var jeep = all_(VehicleSpawner.VehicleSpawnType.Jeep); var pane = jeep != null ? jeep.transform.Find("Jeep_Windshield") : null; var clear = pane != null ? pane.GetComponent<Renderer>().sharedMaterial : null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null) UnityEngine.Object.DestroyImmediate(c);
            v.teamColorMaterials = new MaterialTarget[0]; v.name = s.Name; v.maxHealth = s.Health; v.avoidanceSize = new Vector2(s.Wide / 2f + .2f, s.Long / 2f + .25f); v.ramSize = new Vector3(s.Wide / 2f + .02f, .6f, s.Long / 2f); v.ramOffset = new Vector3(0f, .7f - s.Under, 0f);
            v.acceleration *= s.Pull; v.reverseAcceleration *= s.Pull; v.baseTurnTorque *= s.Turning; v.speedTurnTorque *= s.Turning; v.slideDrag *= s.Slide; v.canFireAtOwnVehicle = false;

            // ---- our look
            var body = Empty("body", root, new Vector3(0f, -s.Under, 0f)); var near = new List<Renderer>(); var far = new List<Renderer>();
            foreach (var n in new[] { "hull", "grilles", "grilles_burnt" }) near.Add(Hang(s, n, body, Vector3.zero)); body.Find("Reloaded grilles_burnt").gameObject.SetActive(false); near.Add(Hang(s, "track0", body, Vector3.zero, "track")); far.Add(Hang(s, "far_hull", body, Vector3.zero));
            for (int i = 0; i < s.Panes; i++) { var g = Hang(s, "glass" + i, body, Vector3.zero, "pane" + i); if (clear != null) g.sharedMaterial = clear; near.Add(g); }

            // Springs: the front two under the skis' bolts, which they carry and steer, the rear two under the track. At rest they are as far in as four of them are under 9.81.
            foreach (var w in ends)
            {
                bool left = w.transform.localPosition.x < 0f, front = w.transform.localPosition.z > 0f; float reach = w.suspensionHeight + s.WheelR, rest = 1f - 9.81f / (ends.Length * w.suspensionAcceleration), z = s.Axles[0]; w.wheelRadius = s.WheelR;
                w.transform.localPosition = new Vector3((left ? -1f : 1f) * (front ? s.WheelX : s.SpringX), -s.Under + rest * reach - w.suspensionHeight, front ? z : -z); w.rotate = false; w.turnAngle = front ? s.SkiTurn : 0f; if (!front) continue;
                w.wheelModel.localPosition = Vector3.zero; var r = Hang(s, left ? "skiL" : "skiR", w.wheelModel, Vector3.zero, "wheel" + (left ? 0 : 1)); r.transform.rotation = Quaternion.identity; r.transform.position = w.transform.position + Vector3.up * (s.WheelY - s.WheelR); near.Add(r);      // the game holds the wheel's middle one radius over the snow, the bolt sits lower
            }

            // Handlebar: it turns about its post, which leans back to the driver, and his hands go with it.
            var post = bars.transform.parent; var hands = new[] { v.seats[0].handTargetL, v.seats[0].handTargetR }; var held = hands.Select(h => h != null ? h.rotation : Quaternion.identity).ToArray(); post.position = at(s.Bars); post.rotation = Quaternion.Euler(-90f - s.BarsTilt, 0f, 0f); bars.transform.localPosition = Vector3.zero; bars.transform.localRotation = Quaternion.identity; bars.maxRotation = s.SkiTurn;
            for (int i = 0; i < 2; i++) if (hands[i] != null) { hands[i].SetParent(bars.transform, true); hands[i].position = at(new P3(s.Bars.X + (i == 0 ? -s.Grip.X : s.Grip.X), s.Bars.Y + s.Grip.Y, s.Bars.Z + s.Grip.Z)); hands[i].rotation = held[i]; }
            var grip = Hang(s, "bars", bars.transform, Vector3.zero); grip.transform.rotation = Quaternion.identity; near.Add(grip);

            // ---- seats
            for (int i = 0; i < 2; i++)
            {
                var x = v.seats[i]; var p = s.Seats[i]; x.transform.position = at(p); x.transform.rotation = Quaternion.identity; x.animation = Seat.SitAnimation.Quad; x.exitOffset = new Vector3((i == 0 ? -1f : 1f) * (s.Wide / 2f + .6f), Mathf.Min(0f, .9f - p.Y), 0f);
                var door = x.GetComponent<BoxCollider>(); if (door != null) { door.center = new Vector3(0f, .2f, i == 0 ? .4f : -.3f); door.size = new Vector3(.9f, 1.2f, i == 0 ? 1.1f : .9f); }      // you point at the front half to drive, at the rear one to ride along
            }
            v.seats[1].type = Seat.Type.FreelookArmed;

            var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, near.Where(r => r != null).ToArray()), new LOD(.0035f, far.Where(r => r != null).ToArray()) }); lod.localReferencePoint = new Vector3(0f, -.15f, 0f); lod.size = 5f;
            foreach (var b in s.Boxes) { var c = Box(b.Name, body, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, slip, b.Pass); if (b.Tilt != 0f) c.transform.localRotation = Quaternion.Euler(b.Tilt, 0f, 0f); }
            Burns(s, v, root, at); go.AddComponent<OwnSled>().Id = s.Id;
            Plugin.Log.LogInfo("[Vehicles] " + s.Name + " ready, " + near.Where(r => r != null && r.gameObject.activeSelf).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " triangles near, " + far.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " far, clear glass: " + (clear != null));
        }
    }

    // Lives on each snowmobile: a car whose wheels are skis, with one track behind them.
    internal class OwnSled : OwnCar
    {
        readonly Rider[] riders = { new Rider(), new Rider() };
        static readonly Vector3 room = new Vector3(.2f, 0f, -.18f);      // while you drive and look out yourself, whoever rides behind sits this much out of the way: your eyes are where his gun and arms would be
        const float Aside = .24f, Over = .06f;      // while you ride behind, you sit this much to the right and higher: otherwise all you see is the driver's helmet
        MeshFilter track; Mesh[] links; GameObject lying; float run; int shown; Vector3 behind;

        protected override void Awake()
        {
            base.Awake(); track = body.Find("Reloaded track").GetComponent<MeshFilter>(); links = Enumerable.Range(0, s.Phases).Select(i => OwnVehicles.Piece(s, "track" + i)).ToArray(); behind = v.seats[1].transform.localPosition;
        }
        // Its weight lies in the middle between the springs and not where its boxes and the two seats' put it, so it stands level.
        protected override void Start()
        {
            base.Start(); if (car == null) return; var c = new Vector3(0f, .5f - s.Under, 0f); Weigh(c, c - new Vector3(0f, car.extraStability, 0f));
        }
        protected override void OnDestroy() { base.OnDestroy(); if (lying != null) Destroy(lying, 20f); }

        protected override void Update()
        {
            base.Update(); if (dead || v.dead || Time.deltaTime <= 0f) return;
            try
            {
                bool you = v.seats[1].IsOccupied() && !v.seats[1].occupant.aiControlled; var to = behind + (you ? new Vector3(Aside, Over, 0f) : Yours0 ? room : Vector3.zero); if (v.seats[1].transform.localPosition != to) v.seats[1].transform.localPosition = to;
                float speed = State.TrackL || v.rigidbody == null ? 0f : v.LocalVelocity().z; if (Mathf.Abs(speed) < .03f) return; run += speed * Time.deltaTime;
                int k = (int)Mathf.Repeat(run / s.Pitch * s.Phases, s.Phases); if (k != shown) { shown = k; track.sharedMesh = links[k]; }
            }
            catch (Exception e) { Off(e); }
        }

        bool Yours0 { get { return ClearGlass.LooksOut(v) && LocalPlayer.actor.seat == v.seats[0]; } }      // you drive, and see it with your own eyes
        void LateUpdate()
        {
            if (dead || v.dead) return; try { riders[0].Tick(v.seats[0], true, Yours0); riders[1].Tick(v.seats[1], false, false); } catch (Exception e) { Off(e); }
        }

        // The game drives only while three of its four springs touch the ground. Without a ski it is low in one corner and stood still on uneven ground (the A-1's first run, 0.85.20.622), so there its track pushes on by itself, at a crawl.
        protected override void FixedUpdate()
        {
            base.FixedUpdate(); if (dead || v.dead || car == null || v.rigidbody == null || State.WheelsOff == 0 || !v.HasDriver() || !State.Drives(Time.time)) return;
            float ask = v.Driver().controller.CarInput().y; int down = v.wheels.Count(w => w.isTouchingGround); float push = State.Crawls(down, ask, v.LocalVelocity().z, car.acceleration); if (push != 0f) v.rigidbody.AddForce(transform.forward * push, ForceMode.Acceleration);
        }

        // The track comes off and lies behind it in its rut.
        protected override void Torn()
        {
            track.gameObject.SetActive(false); var mesh = OwnVehicles.Piece(s, "tracklaid"); if (mesh == null || lying != null) return; Vector3 a = Floor(body.TransformPoint(new Vector3(0f, 0f, -s.Long * .3f))), b = Floor(body.TransformPoint(new Vector3(0f, 0f, -s.Long * .3f - 3.9f)));
            lying = new GameObject("Reloaded lying track"); lying.AddComponent<MeshFilter>().sharedMesh = mesh; lying.AddComponent<MeshRenderer>().sharedMaterial = GunKit.LoosePaint(s.Model); lying.transform.position = a; lying.transform.rotation = Quaternion.LookRotation((a - b).normalized, body.up);
        }
        protected override void Mended(VehiclePart p)
        {
            base.Mended(p); if (p != VehiclePart.TrackL) return; track.gameObject.SetActive(true); if (lying != null) { Destroy(lying); lying = null; }
        }

        // Burnt out: the game takes the springs away with what hangs on them, so the skis it still had lie under it.
        protected override void Wreck()
        {
            Sooty(); for (int i = 0; i < State.Wheel.Length; i++)
            {
                var at = OwnVehicles.V(s.WheelAt(i)); if (!State.Wheel[i]) { var r = OwnVehicles.Hang(s, i == 0 ? "skiL" : "skiR", body, at, "burnt ski" + i); if (r != null) r.sharedMaterial = OwnVehicles.Burnt(s); }
                var g = OwnVehicles.Empty("ski box" + i, body, at); var c = g.gameObject.AddComponent<SphereCollider>(); c.radius = s.WheelY;
            }
            var t = OwnVehicles.Empty("track rest", body, new Vector3(0f, .15f, -s.Axles[0])); var b = t.gameObject.AddComponent<BoxCollider>(); b.size = new Vector3(s.TrackW, .3f, 1f);
        }
    }
}
