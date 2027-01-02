// A vehicle of two tracked parts on a joint (the Vityaz; numbers: VehicleVityaz.cs, where the rear part goes: VehicleJoint.cs): a car of the game underneath the front part, and a rear part that hangs on it with everything that is on it: seats, door, boxes, tracks.
// The rear part is no body of its own for the physics: its boxes belong to the car, and each frame it is turned on the pin to where a trailer there would be and lie. So it can't swing, fall off or shake.
// Pieces of its model: hull, cover0, wheel, sprocket (the drums), track0..5 on the front part; rearhull, rear0 (the door), cover1, rtrack0..5, far_rear on the rear one, zero on the ground under the joint; ramtube, ramrod, tracklaid.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        const string RearBody = "Reloaded rear body";
        // The rear part turns about the pin; what hangs on it has its place in the straight vehicle, like everything else.
        static void Jointed(VehicleSpec s, Transform body) { Empty("rear body", Empty("rear part", body, new Vector3(0f, s.JointY, s.JointZ)), new Vector3(0f, -s.JointY, -s.JointZ)); }
        // Which of the two somebody's seat is on.
        internal static Transform BodyOf(Transform t, Transform body) { for (var q = t.parent; q != null && q != body; q = q.parent) if (q.name == RearBody) return q; return body; }

        // Both parts' tracks, and what is between them.
        static void OnTwo(VehicleSpec s, Transform body, List<Renderer> near, List<Renderer> far)
        {
            var rear = Carries(s, body, s.RearZ); var at = new Vector3(0f, 0f, s.JointZ); near.Add(Hang(s, "rearhull", rear, at)); near.Add(Hang(s, "cover1", rear, at)); far.Add(Hang(s, "far_rear", rear, at)); var run = Empty("front run", body, Vector3.zero);
            for (int i = 0; i < s.Tracks.Length; i++)
            {
                int p = i % 2; var on = p == 0 ? run : rear; float x = s.Tracks[i].X; near.Add(Hang(s, p == 0 ? "track0" : "rtrack0", on, new Vector3(x, 0f, p == 0 ? 0f : s.JointZ), "belt" + i)); int k = 0;
                foreach (float z in s.Rollers[p]) near.Add(Hang(s, "wheel", on, new Vector3(x, s.WheelY, z), "roller" + i + "_" + k++)); k = 0; foreach (float z in s.Drums[p]) near.Add(Hang(s, "sprocket", on, new Vector3(x, s.DrumY, z), "drum" + i + "_" + k++));
            }
            for (int i = 0; i < 2; i++) { var side = new Vector3(i == 0 ? -1f : 1f, 1f, 1f); near.Add(Hang(s, "ramtube", body, Vector3.Scale(V(s.RamFront), side), "ramtube" + i)); near.Add(Hang(s, "ramrod", rear, Vector3.Scale(V(s.RamRear), side), "ramrod" + i)); }
        }
    }

    internal class OwnTwoPart : OwnCar
    {
        const float Low = -.15f, High = .2f, Bare = .05f, Tube = .25f, Rod = .33f, Still = .02f, Tight = 29f;      // how far the front tracks go down and up with the springs; how thick a belt is; how much of a ram's tube is free, how long its rod is made; degrees that are not worth moving it for; from here on it turns less
        Transform rearPart, rearBody, run; VehicleJoint joint; Transform[] belts, tubes, rods; Transform[][] rollers, drums; MeshFilter[] looks; Mesh[][] links; Renderer hull, rearHull; readonly float[] ground = new float[4], lift = new float[4]; float[] gone; int[] shown; GameObject[] lying;

        protected override Transform Back { get { return rearBody; } }
        Transform On(int i) { return i % 2 == 0 ? body : rearBody; }

        protected override void Awake()
        {
            base.Awake(); rearPart = body.Find("Reloaded rear part"); rearBody = rearPart.Find("Reloaded rear body"); run = body.Find("Reloaded front run"); joint = new VehicleJoint(s); int n = s.Tracks.Length; Func<int, Transform> on = i => i % 2 == 0 ? run : rearBody;
            belts = Enumerable.Range(0, n).Select(i => on(i).Find("Reloaded belt" + i)).ToArray(); looks = belts.Select(b => b.GetComponent<MeshFilter>()).ToArray(); rollers = Enumerable.Range(0, n).Select(i => s.Rollers[i % 2].Select((z, k) => on(i).Find("Reloaded roller" + i + "_" + k)).ToArray()).ToArray(); drums = Enumerable.Range(0, n).Select(i => s.Drums[i % 2].Select((z, k) => on(i).Find("Reloaded drum" + i + "_" + k)).ToArray()).ToArray();
            links = new[] { "track", "rtrack" }.Select(t => Enumerable.Range(0, s.Phases).Select(i => OwnVehicles.Piece(s, t + i)).ToArray()).ToArray(); tubes = new[] { 0, 1 }.Select(i => body.Find("Reloaded ramtube" + i)).ToArray(); rods = new[] { 0, 1 }.Select(i => rearBody.Find("Reloaded ramrod" + i)).ToArray();
            hull = body.Find("Reloaded hull").GetComponent<Renderer>(); rearHull = rearBody.Find("Reloaded rearhull").GetComponent<Renderer>(); gone = new float[n]; shown = new int[n]; lying = new GameObject[n];
        }
        protected override void OnDestroy() { base.OnDestroy(); if (lying != null) foreach (var l in lying) if (l != null) Destroy(l, 20f); }

        protected override void Update()
        {
            base.Update(); if (dead || v.dead || Time.deltaTime <= 0f || v.rigidbody == null) return; try { Bends(Time.deltaTime); } catch (Exception e) { Off(e); }
        }
        void LateUpdate()
        {
            if (dead || v.dead || Time.deltaTime <= 0f || v.rigidbody == null || !hull.isVisible && !rearHull.isVisible) return; try { Runs(Time.deltaTime); } catch (Exception e) { Off(e); }
        }
        // Bent as far as it goes it can't turn tighter: the front part would drag the rear one sideways.
        protected override void FixedUpdate()
        {
            base.FixedUpdate(); if (dead || v == null || v.dead || v.rigidbody == null || joint == null) return; float turns = Vector3.Dot(v.rigidbody.angularVelocity, body.up); if (Mathf.Abs(joint.Bend) <= Tight || turns * joint.Bend <= 0f) return;
            v.rigidbody.AddRelativeTorque(0f, -turns * 6f * (Mathf.Abs(joint.Bend) - Tight) / (VehicleJoint.Most - Tight), 0f, ForceMode.Acceleration);
        }

        // The rear part to where its tracks are.
        void Bends(float dt)
        {
            Quaternion to; var pin = body.TransformPoint(new Vector3(0f, s.JointY, s.JointZ)); var ahead = body.forward; float pitch = Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg, yaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, roll = Mathf.Asin(Mathf.Clamp(body.right.y, -1f, 1f)) * Mathf.Rad2Deg;
            if (body.up.y < .5f) { joint.Straight(P(pin), yaw, pitch, roll); to = Quaternion.identity; }      // on its side or its roof: they stay in line
            else
            {
                joint.Follow(P(pin), yaw, v.LocalVelocity().z, v.rigidbody.angularVelocity.y * Mathf.Rad2Deg, dt); var flat = Quaternion.Euler(0f, joint.Yaw, 0f);
                for (int i = 0; i < 4; i++)
                {
                    RaycastHit h; var from = pin + flat * new Vector3(i % 2 == 0 ? -s.WheelX : s.WheelX, 0f, s.RearFeet[i / 2] - s.JointZ); ground[i] = Physics.Raycast(from + Vector3.up * 1.4f, Vector3.down, out h, 4.5f, 1) ? h.point.y : pin.y - s.JointY - 1f;
                }
                joint.Lie(pin.y, ground, State.Wheel[1] ? Bare : 0f, State.Wheel[3] ? Bare : 0f, pitch, roll, dt); to = Quaternion.Inverse(body.rotation) * Quaternion.Euler(-joint.Pitch, joint.Yaw, joint.Roll);
            }
            if (Quaternion.Angle(rearPart.localRotation, to) > Still) rearPart.localRotation = to;      // at rest its boxes stay where they are, and the car can sleep
        }

        // What is seen: the front tracks on their springs, belts and wheels running, the rams between the two.
        void Runs(float dt)
        {
            float k = 1f - Mathf.Exp(-9f * dt); for (int i = 0; i < 4; i++) { var w = springs[i]; lift[i] = Mathf.Lerp(lift[i], w.isTouchingGround ? Mathf.Clamp(w.transform.localPosition.y + s.Under - w.wheelRadius - (State.Wheel[i < 2 ? 0 : 2] ? Bare : 0f), Low, High) : Low, k); }
            float l = (lift[0] + lift[1]) / 2f, r = (lift[2] + lift[3]) / 2f, f = (lift[0] + lift[2]) / 2f, b = (lift[1] + lift[3]) / 2f; run.localPosition = new Vector3(0f, (l + r) / 2f, 0f); run.localRotation = Quaternion.Euler(-Mathf.Atan2(f - b, s.Axles[0] - s.Axles[1]) * Mathf.Rad2Deg, 0f, Mathf.Atan2(r - l, 2f * s.WheelX) * Mathf.Rad2Deg);
            for (int i = 0; i < belts.Length; i++)
            {
                if (State.Wheel[i]) continue; int p = i % 2; var at = p == 0 ? body.TransformPoint(new Vector3(s.Tracks[i].X, 0f, 0f)) : rearPart.position; float speed = Vector3.Dot(v.rigidbody.GetPointVelocity(at), On(i).forward), link = p == 0 ? s.Pitch : s.RearPitch; if (Mathf.Abs(speed) < .03f) continue;
                gone[i] = Mathf.Repeat(gone[i] + speed * dt, 1000f * link); int show = (int)Mathf.Repeat(-gone[i] / link * s.Phases, s.Phases); if (show != shown[i]) { shown[i] = show; looks[i].sharedMesh = links[p][show]; }
                foreach (var q in rollers[i]) q.Rotate(speed * dt / s.HubR * Mathf.Rad2Deg, 0f, 0f, Space.Self); foreach (var q in drums[i]) q.Rotate(speed * dt / s.SprocketR * Mathf.Rad2Deg, 0f, 0f, Space.Self);
            }
            for (int i = 0; i < 2; i++)
            {
                var way = rods[i].position - tubes[i].position; float far = way.magnitude; if (far < .1f) continue; tubes[i].rotation = Quaternion.LookRotation(way, body.up); rods[i].rotation = Quaternion.LookRotation(-way, body.up); rods[i].localScale = new Vector3(1f, 1f, Mathf.Max(.2f, (far - Tube) / Rod));
            }
        }

        // A track comes off: its belt stays on the ground where it was, and that side stands on the bare wheels.
        protected override void Off_(int i)
        {
            belts[i].gameObject.SetActive(false); Springs(i, s.HubR); Ground(i, false); var mesh = OwnVehicles.Piece(s, "tracklaid"); if (mesh == null || lying[i] != null) return;
            const float front = 1.2f, back = 3.3f; var on = On(i); var mid = on.TransformPoint(new Vector3(s.Tracks[i].X, 0f, s.Tracks[i].Z)); Vector3 a = Floor(mid + on.forward * front), b = Floor(mid - on.forward * back);
            lying[i] = new GameObject("Reloaded lying track"); lying[i].AddComponent<MeshFilter>().sharedMesh = mesh; lying[i].AddComponent<MeshRenderer>().sharedMaterial = OwnVehicles.Look(s); lying[i].transform.position = Vector3.Lerp(b, a, back / (front + back)) + Vector3.up * .01f; lying[i].transform.rotation = Quaternion.LookRotation(a - b, on.up);
        }
        // Only the front tracks stand on springs, two on each side; the rear part is set down by VehicleJoint.Lie.
        void Springs(int i, float radius) { if (i % 2 != 0) return; springs[i].wheelRadius = springs[i + 1].wheelRadius = radius; }
        protected override void Ground(int i, bool on) { foreach (var n in new[] { "Reloaded wheel box", "Reloaded wheel top" }) On(i).Find(n + i).GetComponent<Collider>().enabled = on; }
        protected override void Mended(VehiclePart p)
        {
            if (!VehicleSpec.IsWheel(p)) return; int i = p - VehiclePart.Wheel0; belts[i].gameObject.SetActive(true); Springs(i, s.WheelR); Ground(i, true); if (lying[i] != null) { Destroy(lying[i]); lying[i] = null; }
        }

        // Burnt out: the game takes the springs away. It stands on its tracks, bent as it was, dark as the rest.
        protected override void Wreck()
        {
            Sooty(); for (int i = 0; i < s.Tracks.Length; i++) { var t = OwnVehicles.Empty("track rest" + i, On(i), new Vector3(s.Tracks[i].X, .4f, s.Tracks[i].Z)); var c = t.gameObject.AddComponent<BoxCollider>(); c.size = new Vector3(s.TrackW, .8f - (State.Wheel[i] ? 2f * Bare : 0f), s.TrackLong * .65f); }
        }
    }
}
