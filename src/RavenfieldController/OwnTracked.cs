// A vehicle on separate tracks (the Sno-Cat; rules and numbers: VehicleSnocat.cs): a car whose "wheels" are whole tracks, two to an axle. The game's four springs carry it and steer it as they do its jeep; what is seen of the tracks
// hangs on axles of our own, which follow the springs, lean when one side stands higher, and turn against each other in a curve. Each track rocks about its axle with the ground under it.
// Pieces of its model: axle0, axle1 (zero on the ground under the middle), pod (plate and rollers; zero on the axle, outside to +x), sprocket, track0..5 (the belt, zero on the axle), tracklaid (the belt on the ground).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        // What the axle or track that stands there hangs on: the one place that decides it, for a vehicle of more than one part.
        internal static Transform Carries(VehicleSpec s, Transform body, float z) { return s.Behind(z) ? body.Find("Reloaded rear part").Find(RearBody) : body; }
        // Its axles and tracks, at rest. Each axle turns and leans about its own middle, each track rocks at its end.
        internal static void OnFour(VehicleSpec s, Transform body, List<Renderer> near)
        {
            int n = s.Axles.Length; for (int a = 0; a < n; a++)
            {
                var axle = Empty("axle turn" + a, Carries(s, body, s.Axles[a]), new Vector3(0f, s.PivotY, s.Axles[a])); near.Add(Hang(s, "axle" + a, axle, new Vector3(0f, -s.PivotY, 0f)));
                foreach (int i in new[] { a, a + n })
                {
                    var rock = Empty("rock" + i, axle, new Vector3(s.Tracks[i].X, 0f, s.Tracks[i].Z - s.Axles[a])); var pod = Hang(s, "pod", rock, Vector3.zero, "pod" + i); if (i < n) pod.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); near.Add(pod);
                    near.Add(Hang(s, "sprocket", rock, Vector3.zero, "sprocket" + i)); near.Add(Hang(s, "track0", rock, Vector3.zero, "belt" + i));
                }
            }
        }
    }

    internal class OwnTracked : OwnCar
    {
        const float Low = -.2f, High = .28f, Feel = .85f, Ease = 9f, TurnEase = 2.2f, Bare = .075f;      // how far an axle goes down and up; how far ahead and behind a track feels the ground; how quickly it follows; how thick a belt is
        Transform[] axles, rocks, belts, sprockets; MeshFilter[] looks; Mesh[] links; Renderer hull; float[] lift, rock, run; int[] shown; float turned; GameObject[] lying;

        protected override void Awake()
        {
            base.Awake(); int n = s.Tracks.Length; axles = Enumerable.Range(0, s.Axles.Length).Select(a => OwnVehicles.Carries(s, body, s.Axles[a]).Find("Reloaded axle turn" + a)).ToArray(); rocks = Enumerable.Range(0, n).Select(i => axles[i % axles.Length].Find("Reloaded rock" + i)).ToArray();
            belts = Enumerable.Range(0, n).Select(i => rocks[i].Find("Reloaded belt" + i)).ToArray(); sprockets = Enumerable.Range(0, n).Select(i => rocks[i].Find("Reloaded sprocket" + i)).ToArray(); looks = belts.Select(b => b.GetComponent<MeshFilter>()).ToArray();
            links = Enumerable.Range(0, s.Phases).Select(i => OwnVehicles.Piece(s, "track" + i)).ToArray(); hull = body.Find("Reloaded hull").GetComponent<Renderer>(); lift = new float[n]; rock = new float[n]; run = new float[n]; shown = new int[n]; lying = new GameObject[n];
        }
        protected override void OnDestroy() { base.OnDestroy(); if (lying != null) foreach (var l in lying) if (l != null) Destroy(l, 20f); }

        void LateUpdate()
        {
            if (dead || v.dead || Time.deltaTime <= 0f || !hull.isVisible) return; try { Follow(Time.deltaTime); } catch (Exception e) { Off(e); }
        }

        void Follow(float dt)
        {
            int n = axles.Length; float k = 1f - Mathf.Exp(-Ease * dt), ask = v.HasDriver() ? Mathf.Clamp(v.Driver().controller.CarInput().x, -1f, 1f) : 0f; turned = Mathf.MoveTowards(turned, ask, TurnEase * dt); bool moves = v.rigidbody != null && !v.rigidbody.IsSleeping();
            for (int i = 0; i < rocks.Length; i++)
            {
                if (!moves) continue; var w = springs[i]; float ground = w.transform.localPosition.y + s.Under - w.wheelRadius - (State.Wheel[i] ? Bare : 0f); lift[i] = Mathf.Lerp(lift[i], Mathf.Clamp(w.isTouchingGround ? ground : Low, Low, High), k);
                // The ground ahead of its middle and behind it, along the way it points.
                var mid = Foot(i); var ahead = axles[i % n].forward * Feel; float a, b; rock[i] = Mathf.Lerp(rock[i], Under(On(i), mid + ahead, out a) && Under(On(i), mid - ahead, out b) ? Mathf.Clamp(Mathf.Atan2(a - b, 2f * Feel) * Mathf.Rad2Deg, -s.Rocks, s.Rocks) : 0f, k);
            }
            for (int a = 0; a < n; a++)
            {
                float l = lift[a], r = lift[a + n]; axles[a].localPosition = new Vector3(0f, s.PivotY + (l + r) / 2f, s.Axles[a]); axles[a].localRotation = Quaternion.Euler(0f, turned * s.TrackTurn * (s.Axles[a] > 0f ? 1f : -1f), Mathf.Atan2(r - l, 2f * s.WheelX) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < rocks.Length; i++)
            {
                rocks[i].localRotation = Quaternion.Euler(-rock[i], 0f, 0f); if (v.rigidbody == null) continue; float speed = State.Wheel[i] ? 0f : Vector3.Dot(v.rigidbody.GetPointVelocity(rocks[i].position), rocks[i].forward); if (Mathf.Abs(speed) < .03f) continue;
                run[i] = Mathf.Repeat(run[i] + speed * dt, 1000f * s.Pitch); int at = (int)Mathf.Repeat(-run[i] / s.Pitch * s.Phases, s.Phases); if (at != shown[i]) { shown[i] = at; looks[i].sharedMesh = links[at]; } sprockets[i].Rotate(speed * dt / s.SprocketR * Mathf.Rad2Deg, 0f, 0f, Space.Self);      // the belt lies still on the ground, so its lower run goes back against the hull
            }
        }
        Transform On(int i) { return OwnVehicles.Carries(s, body, s.Tracks[i].Z); }
        Vector3 Foot(int i) { return On(i).TransformPoint(new Vector3(s.Tracks[i].X, 0f, s.Tracks[i].Z)); }      // on the ground under its middle
        // How high the ground is there, seen from the body; false = none within reach.
        static bool Under(Transform on, Vector3 p, out float y)
        {
            RaycastHit h; bool met = Physics.Raycast(p + on.up * .8f, -on.up, out h, 1.5f, 1); y = met ? .8f - h.distance : 0f; return met;
        }

        // A track comes off: its belt stays on the ground where it was, and that corner stands on the bare rollers.
        protected override void Off_(int i)
        {
            belts[i].gameObject.SetActive(false); springs[i].wheelRadius = s.HubR; Ground(i, false); var mesh = OwnVehicles.Piece(s, "tracklaid"); if (mesh == null || lying[i] != null) return;
            var mid = Foot(i); var ahead = axles[i % axles.Length].forward; Vector3 a = Floor(mid + ahead), b = Floor(mid - ahead * 2f); var way = (a - b).normalized;
            lying[i] = new GameObject("Reloaded lying track"); lying[i].AddComponent<MeshFilter>().sharedMesh = mesh; lying[i].AddComponent<MeshRenderer>().sharedMaterial = OwnVehicles.Look(s); lying[i].transform.position = Vector3.Lerp(b, a, 2f / 3f) + Vector3.up * .01f; lying[i].transform.rotation = Quaternion.LookRotation(way, body.up);
        }
        protected override void Ground(int i, bool on) { base.Ground(i, on); On(i).Find("Reloaded wheel top" + i).GetComponent<Collider>().enabled = on; }
        protected override void Mended(VehiclePart p)
        {
            base.Mended(p); if (!VehicleSpec.IsWheel(p)) return; int i = p - VehiclePart.Wheel0; belts[i].gameObject.SetActive(true); if (lying[i] != null) { Destroy(lying[i]); lying[i] = null; }
        }

        // Burnt out: the game takes the springs away. It stands on its tracks, dark as the rest.
        protected override void Wreck()
        {
            Sooty(); for (int i = 0; i < rocks.Length; i++) { var t = OwnVehicles.Empty("track rest" + i, On(i), new Vector3(s.Tracks[i].X, s.PivotY / 2f + .05f, s.Tracks[i].Z)); var c = t.gameObject.AddComponent<BoxCollider>(); c.size = new Vector3(s.TrackW, s.PivotY - (State.Wheel[i] ? Bare : 0f), s.TrackLong * .7f); }
        }
    }
}
