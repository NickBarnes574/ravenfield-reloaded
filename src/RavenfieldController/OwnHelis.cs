// Our own helicopters on our own maps (Nick, 2 Jan 2027): the UH-60L Black Hawk in place of your side's transport helicopter, the armed UH-1H Huey, the Apache or the SuperCobra in place of its attack helicopter. Pilots behind glass, a copilot who takes over,
// engines, rotors and tanks that can be shot. The game's transport helicopter stays underneath both: flying, seats, sound, flares, miniguns at the sides; the Huey's rockets come from its attack helicopter, and so does a gun under the nose (OwnHelisNose.cs).
// Rules and numbers: VehicleHelis.cs; recipe: docs/VEHICLES.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        static bool TheirHeli(GameObject prefab, string name) { var v = prefab != null ? prefab.GetComponent<Helicopter>() : null; return v != null && v.name == name; }
        const string TheirTransport = "BLACKBIRD", TheirAttack = "RAPTOR";

        static GameObject MakeHeli(VehicleSpec s)
        {
            var all = ActorManager.instance.defaultVehiclePrefabs; var from = all[(int)VehicleSpawner.VehicleSpawnType.TransportHelicopter]; var attack = all[(int)VehicleSpawner.VehicleSpawnType.AttackHelicopter];
            if (!TheirHeli(from, TheirTransport) || s.Heli.Attack && !TheirHeli(attack, TheirAttack)) throw new Exception("another kind of helicopter: " + (from != null ? from.name : "none"));
            var go = GunKit.CopyRound(from, s.Name); go.name = "Reloaded " + s.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            try { DressHeli(s, go, attack != null ? attack.GetComponent<Helicopter>() : null); return go; } catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        static void DressHeli(VehicleSpec s, GameObject go, Helicopter attack)
        {
            var root = go.transform; var v = go.GetComponent<Helicopter>(); var h = s.Heli; Func<P3, Vector3> at = p => root.TransformPoint(new Vector3(p.X, p.Y - s.Under, p.Z));
            if (v.seats.Count < 8 || v.seats[1].weapons.Length == 0 || v.seats[2].weapons.Length == 0) throw new Exception("its seats are not the ones we know"); while (v.seats.Count < h.Crew.Length) { var x = UnityEngine.Object.Instantiate(v.seats[7].gameObject, root).GetComponent<Seat>(); x.name = "Seat " + v.seats.Count; v.seats.Add(x); }      // more on the benches than in the game's

            // Its look and its colliders off, except the blurred rotors, the seats and what it stands on.
            var turns = root.Find("Rotor").GetComponent<Rotor>(); var tail = root.Find("Tail Rotor Parent").GetComponent<Rotor>(); var blurs = new[] { turns.blurredRotorRenderer, tail.blurredRotorRenderer }; var old = root.Find("Helicopter_Glass"); var clear = old != null ? old.GetComponent<Renderer>().sharedMaterial : null;
            if (blurs.Any(b => b == null)) throw new Exception("its rotors are not the ones we know");
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if ((r is MeshRenderer || r is SkinnedMeshRenderer) && !blurs.Contains(r)) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            var front = root.Find("Front Wheels Collider"); var back = root.Find("Back Wheel Collider"); foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null && c.transform != front && c.transform != back) UnityEngine.Object.DestroyImmediate(c);
            Leg(front, h.Gear, 0, s.Under, h.FrontWeight); Leg(back, h.Gear, 3, s.Under, HeliSpec.GearWeight - h.FrontWeight);
            v.teamColorMaterials = new MaterialTarget[0]; v.name = s.Name; v.maxHealth = s.Health; v.avoidanceSize = new Vector2(Mathf.Min(h.RotorR, 6f), s.Long / 2f + .5f); v.ramSize = new Vector3(s.Wide / 2f, .9f, 3f); v.ramOffset = new Vector3(0f, 1.3f - s.Under, 1f); v.canFireAtOwnVehicle = false; v.manouverability = h.Agile;

            // ---- our look
            var body = Empty("body", root, new Vector3(0f, -s.Under, 0f)); var near = new List<Renderer> { Hang(s, "hull", body, Vector3.zero) }; var far = new List<Renderer> { Hang(s, "far_hull", body, Vector3.zero) };
            near.Add(Hang(s, "cabin", body, Vector3.zero)); if (h.Inside != null)
            {
                // No part of the distances below: it is off until the player sits in there. Only what the eyes in there can see is in the file, so its shadows come from both sides of each face.
                var t = Empty("inside", body, Vector3.zero).gameObject; t.AddComponent<MeshFilter>().sharedMesh = Inside(h.Inside); var r = t.AddComponent<MeshRenderer>(); r.sharedMaterial = GunKit.LoosePaint(h.Inside); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided; t.SetActive(false);
                if (h.Sight != null)
                {
                    var fixed_ = SightPiece(h, "bracket", t.transform, V(h.SightHinge)); var swings = SightPiece(h, "sight", t.transform, V(h.SightHinge)); SightPiece(h, "sightglass", swings, Vector3.zero, "pane sight"); fixed_.name = "Reloaded sight bracket"; HangSight(swings, h, 0f);
                }
            }
            for (int i = 0; i < s.Panes; i++) { var g = Hang(s, "glass" + i, body, Vector3.zero, "pane" + i); if (g != null && clear != null) g.sharedMaterial = clear; near.Add(g); }

            for (int i = 0; i < h.Fans.Length; i++) { var place = Empty("fan place" + i, body, V(h.Fans[i].At)); place.localRotation = Quaternion.Euler(h.Fans[i].Pitch, h.Fans[i].Yaw, 0f); near.Add(Hang(s, "fan", place, Vector3.zero)); }

            // Both rotors turn with the game's engine, and become a blur as its own do.
            Spins(s, turns, at(h.Hub), Quaternion.identity, new Vector3(0f, 1000f, 0f), "rotorhead", "blades", Quaternion.identity, 2.06f * h.RotorR, new Vector3(0f, .05f, 0f), Quaternion.Euler(-90f, 0f, 0f));
            Spins(s, tail, at(h.TailHub), Quaternion.LookRotation(V(h.TailAxis)), new Vector3(0f, 0f, -1000f), "tailhead", "tailblades", Quaternion.FromToRotation(Vector3.right, Vector3.forward), 2.13f * h.TailR, Vector3.zero, Quaternion.Euler(0f, h.TailHub.X * h.TailAxis.X > 0f ? 180f : 0f, 0f));      // its blur looks outward

            // ---- seats, in the game's order: pilot, both gunners, copilot, the others
            float beside = s.Wide / 2f + 1.1f; for (int i = 0; i < v.seats.Count; i++)
            {
                var x = v.seats[i]; if (i >= h.Crew.Length) { x.gameObject.SetActive(false); continue; } var p = h.Seats[i]; bool gun = h.DoorGuns.Any(g => g.Who == h.Crew[i]), pilot = h.Crew[i] == VehiclePart.Driver || h.Crew[i] == h.SecondPilot;
                x.transform.SetParent(root, false); x.transform.position = at(p); x.transform.rotation = Quaternion.Euler(0f, h.SeatTurn[i], 0f); var unturn = Quaternion.Inverse(x.transform.rotation); bool middle = Mathf.Abs(p.X) < .15f; float out_ = p.X < 0f || middle && i % 2 == 1 ? -1f : 1f;      // in the middle, one behind the other: in from both sides, the pilot out to the right, the gunner to the left
                 x.exitOffset = unturn * new Vector3(out_ * beside - p.X, Mathf.Min(0f, .9f - p.Y), 0f); x.hud = null; x.animation = Seat.SitAnimation.Chair;
                if (pilot) { x.enclosed = true; x.enclosedDamagedByDirectFire = true; x.soundMuffle = Seat.SoundMuffle.On; } else if (gun) { x.enclosed = false; x.soundMuffle = Seat.SoundMuffle.Off; }
                var door = x.GetComponent<BoxCollider>(); if (door != null) { var size = unturn * new Vector3(middle ? beside * 2f - .4f : pilot || gun ? 1.5f : .8f, middle ? 2.6f : 1.8f, middle ? 1f : pilot || gun ? 1.2f : 1.4f); door.center = unturn * new Vector3(middle ? 0f : out_ * (pilot || gun ? .45f : .1f), middle ? -.25f : .35f, pilot || gun ? 0f : .35f); door.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)); }
            }
            foreach (var x in v.seats.Skip(h.Crew.Length)) { foreach (var w in x.weapons) if (w != null) UnityEngine.Object.DestroyImmediate(w.gameObject); x.weapons = new MountedWeapon[0]; }      // the gun of a seat we don't have
            var riding = v.seats[3].type; v.seats = v.seats.Take(h.Crew.Length).ToList(); Eye(v.seats[0], at(h.PilotEye)); int second = s.SeatOf(h.SecondPilot); if (second > 0) Eye(v.seats[second], at(h.SecondEye)); var display = root.Find("Pilot HUD"); if (display != null) display.gameObject.SetActive(false);
            foreach (var g in h.DoorGuns) near.Add(DoorGun(s, v, g, at));
            if (h.Attack) Attacks(s, v, attack, at);      // while the game's door guns are still there: the fixed guns are made from one
            for (int i = 1; i <= 2 && i < v.seats.Count; i++) if (!h.DoorGuns.Any(g => g.Who == h.Crew[i])) { var x = v.seats[i]; foreach (var m in x.GetComponents<MonoBehaviour>()) if (m != null && !(m is Seat)) UnityEngine.Object.DestroyImmediate(m); var mount = x.weapons[0].transform; x.weapons = new MountedWeapon[0]; x.type = riding; x.handTargetL = x.handTargetR = null; if (x.camera != null && h.Crew[i] == h.SecondPilot) x.camera.transform.SetParent(root, true); else x.camera = null; UnityEngine.Object.DestroyImmediate(mount.gameObject); }      // no gun in that door
            if (h.NoseGun != null) NoseGun(s, v, attack, at, body, near); Unled(go);

            var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.085f, near.Where(r => r != null).ToArray()), new LOD(.0035f, far.Where(r => r != null).ToArray()) }); lod.localReferencePoint = new Vector3(0f, 0f, -3f); lod.size = s.Long;      // the far one from about 150 m

            // ---- what a shot and the world meet
            foreach (var b in s.Met) { var c = Box(b.Name, body, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, null, b.Pass); if (b.Tilt != 0f) c.transform.localRotation = Quaternion.Euler(b.Tilt, 0f, 0f); }
            foreach (var p in new[] { v.smokeParticles, v.fireParticles }) if (p != null) p.transform.position = at(s.Smoke);
            v.disableOnDeath = v.disableOnDeath.Where(g => g != null).ToArray(); v.activateOnDeath = v.activateOnDeath.Where(g => g != null).ToArray();
            go.AddComponent<OwnHelicopter>().Id = s.Id;
            Plugin.Log.LogInfo("[Vehicles] " + s.Name + " ready, " + near.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " triangles near, " + far.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " far, " + v.seats.Count + " seats, clear glass: " + (clear != null));
        }

        // The pilot's sight (HeliSpec.Sight). It hangs in the detailed cockpit, so it is seen only from in there; its glass counts as a pane and is clear like the others (ClearGlass.cs).
        static Transform SightPiece(HeliSpec h, string piece, Transform on, Vector3 at, string name = null)
        {
            var t = Empty(name ?? piece, on, at); t.gameObject.AddComponent<MeshFilter>().sharedMesh = GunKit.Loose(h.Sight, piece, p => p); var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = GunKit.LoosePaint(h.Sight); if (name != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return t;
        }
        // down: 0 folded up under the roof, 1 in front of his eye
        internal static void HangSight(Transform t, HeliSpec h, float down) { t.localRotation = Quaternion.AngleAxis(h.Folded(down, false), Vector3.forward) * Quaternion.AngleAxis(h.Folded(down, true), Vector3.up); }

        static Mesh Inside(string file) { string key = file + "/inside"; Mesh m; return meshes.TryGetValue(key, out m) && m != null ? m : meshes[key] = GunKit.Loose(file, "inside", p => p); }

        // A door gun's camera goes between two places on its gun. Where that gun is gone and the camera stayed for the second pilot, it would fail in every frame: it stays where Eye put it.
        static void Unled(GameObject go) { foreach (var a in go.GetComponentsInChildren<AimTransform>(true)) if (a.idleTransform == null || a.aimTransform == null) UnityEngine.Object.DestroyImmediate(a); }

        // What it stands on: a lying capsule of its own weight, held by a joint. Wheels or skids.
        static void Leg(Transform t, float[] gear, int i, float under, float weight)
        {
            if (t == null) return; t.localPosition = new Vector3(0f, gear[i + 1] - under, gear[i]); var c = t.GetComponent<CapsuleCollider>(); if (c != null) { c.center = Vector3.zero; c.radius = gear[i + 1]; c.height = gear[i + 2]; } var j = t.GetComponent<Joint>(); if (j != null) { j.anchor = Vector3.zero; j.autoConfigureConnectedAnchor = true; } var b = t.GetComponent<Rigidbody>(); if (b != null) b.mass = weight;
        }
        static void Spins(VehicleSpec s, Rotor r, Vector3 hub, Quaternion axis, Vector3 speed, string head, string blades, Quaternion lie, float blur, Vector3 blurAt, Quaternion blurLie)
        {
            var t = r.transform; t.position = hub; t.rotation = axis; r.rotationSpeed = speed; var b = r.blurredRotorRenderer.transform; b.SetParent(t, false); b.localPosition = blurAt; b.localRotation = blurLie; b.localScale = Vector3.one * blur;
            foreach (var n in new[] { head, blades }) { var x = Hang(s, n, t, Vector3.zero); if (x == null) throw new Exception("no " + n); x.transform.localRotation = lie; if (n == blades) r.solidRotorRenderer = x; }
        }
        static void Eye(Seat x, Vector3 at) { if (x.camera == null) return; var t = x.camera.transform; t.position = at; t.rotation = x.transform.rotation; x.camera.nearClipPlane = .1f; }

        // The game's minigun at the side with our look, where ours tips and turns. Its gunner sits still and looks along it: his eyes go round with the gun.
        static Renderer DoorGun(VehicleSpec s, Vehicle v, HeliGun g, Func<P3, Vector3> at)
        {
            SideGun(v.seats[s.SeatOf(g.Who)], g, at); return Hang(s, g.Piece, ((MountedStabilizedTurret)v.seats[s.SeatOf(g.Who)].weapons[0]).pitchTransform, Vector3.zero);
        }
        static void SideGun(Seat seat, HeliGun g, Func<P3, Vector3> at)
        {
            var w = seat.weapons[0] as MountedStabilizedTurret; if (w == null) throw new Exception("its door gun is another kind"); var turn = w.bearingTransform; var tip = w.pitchTransform; var mount = w.transform; var flat = Quaternion.Euler(0f, g.Turn, 0f);
            foreach (var m in seat.GetComponents<MonoBehaviour>()) if (m != null && !(m is Seat)) UnityEngine.Object.DestroyImmediate(m);      // it followed the game's gun
            mount.rotation = flat; turn.localRotation = Quaternion.identity; tip.localRotation = Quaternion.identity; turn.localPosition = tip.localPosition = Vector3.zero; if (tip.parent != turn) throw new Exception("its door gun hangs otherwise"); mount.position = at(g.At);
            w.clampX.enabled = true; w.clampX.min = -g.Aside; w.clampX.max = g.Aside; w.clampY.enabled = true; w.clampY.min = -g.Up; w.clampY.max = g.Down; w.displayName = g.Name; w.configuration.muzzles = new[] { w.configuration.muzzles[0] }; if (g.Cooldown > 0f) w.configuration.cooldown = g.Cooldown;
            var muzzle = w.configuration.muzzles[0]; muzzle.position = tip.position + flat * Vector3.forward * g.Muzzle; muzzle.rotation = flat;
            var idle = Mounts.Find(mount, "Camera Idle"); var aim = Mounts.Find(mount, "Camera Aim"); var rig = idle != null ? idle.parent : null; if (rig != null && rig != mount) foreach (var m in rig.GetComponents<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(m);
            var eye = flat * Quaternion.identity; foreach (var t in new[] { idle, aim }) if (t != null) { foreach (var m in t.GetComponents<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(m); t.SetParent(tip, false); t.rotation = eye; } if (idle != null) idle.position = at(g.Eye); if (aim != null) aim.localPosition = new Vector3(0f, g.SightY, g.SightZ);
            if (seat.camera != null) { var c = seat.camera.transform; c.position = at(g.Eye); c.rotation = eye; seat.camera.nearClipPlane = .1f; }
            foreach (var hand in new[] { seat.handTargetL, seat.handTargetR }) if (hand != null) hand.position = tip.TransformPoint(g.Hands != null ? OwnVehicles.V(g.Hands[hand == seat.handTargetL ? 0 : 1]) : new Vector3((hand == seat.handTargetL ? -1f : 1f) * g.GripX, -.01f, -.43f));      // on its grips
        }

        // ---------- rockets and fixed guns ----------
        static void Attacks(VehicleSpec s, Helicopter v, Helicopter attack, Func<P3, Vector3> at)
        {
            var h = s.Heli; var theirs = attack.seats[0]; var rockets = theirs.weapons.First(x => x != null && x.name == "Rocket Weapon"); var seat = v.seats[0]; var list = new List<MountedWeapon>();
            if (h.Pods.Length > 0)
            {
                var go = UnityEngine.Object.Instantiate(rockets.gameObject, v.transform); go.name = "Rocket Weapon"; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; var w = go.GetComponent<MountedWeapon>(); w.aimCamera = null; w.overrideCamera = null; w.displayName = "ROCKETS"; list.Add(w); Muzzles(w, h.Pods, at);
            }
            if (h.FixedGuns.Length > 0) list.Add(FixedGun(v, h, at));
            seat.weapons = list.ToArray(); seat.type = theirs.type; v.aiType = attack.aiType; v.aiUseStrategy = attack.aiUseStrategy; v.aiUseToDefendPoint = attack.aiUseToDefendPoint; v.minCrewCount = attack.minCrewCount; v.roamCompleteDistance = attack.roamCompleteDistance; v.targetSize = attack.targetSize; v.driverHaltStrategy = attack.driverHaltStrategy; v.extraForceWhenStopping = attack.extraForceWhenStopping; v.groundEffectAcceleration = attack.groundEffectAcceleration; v.canCapturePoints = attack.canCapturePoints;
        }
        // One muzzle after the other, straight ahead and a little down, as the game's pods.
        static void Muzzles(Weapon w, P3[] to, Func<P3, Vector3> at)
        {
            var have = w.configuration.muzzles.ToList(); while (have.Count < to.Length) { var t = UnityEngine.Object.Instantiate(have[0].gameObject, have[0].parent).transform; t.name = have[0].name + " " + have.Count; have.Add(t); } w.configuration.muzzles = have.Take(to.Length).ToArray();
            for (int i = 0; i < to.Length; i++) { have[i].position = at(to[i]); have[i].rotation = Quaternion.Euler(1f, 0f, 0f); }
        }
        // A door gun's weapon without what turns it: the same numbers, sound and flash, pointing ahead.
        static MountedWeapon FixedGun(Helicopter v, HeliSpec h, Func<P3, Vector3> at)
        {
            var from = v.seats[1].weapons[0] as MountedStabilizedTurret; var go = UnityEngine.Object.Instantiate(from.gameObject, v.transform); go.name = "Fixed Guns"; go.transform.localRotation = Quaternion.identity; foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) UnityEngine.Object.DestroyImmediate(r); foreach (var x in go.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(x.gameObject); foreach (var x in go.GetComponentsInChildren<Seat>(true)) UnityEngine.Object.DestroyImmediate(x.gameObject); foreach (var x in go.GetComponentsInChildren<SpinWhenHoldingFire>(true)) UnityEngine.Object.DestroyImmediate(x);      // it asks the turret, which goes
            var turret = go.GetComponent<MountedStabilizedTurret>(); var w = go.AddComponent<MountedWeapon>(); for (var t = typeof(MountedWeapon); t != null && typeof(Weapon).IsAssignableFrom(t); t = t.BaseType) foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) if (!f.IsInitOnly && (f.IsPublic || f.GetCustomAttributes(typeof(SerializeField), true).Length > 0)) f.SetValue(w, f.GetValue(turret));
            UnityEngine.Object.DestroyImmediate(turret); w.aimCamera = null; w.overrideCamera = null; w.displayName = "MINIGUNS"; Muzzles(w, h.FixedGuns, at); return w;
        }
    }

    // A helicopter's zero is 1.9 m above its wheels, and whoever puts one on the ground may not know: Mountain Base parked the Mi-24 some 40 cm deep in its airfield, and Nick could not lift off (0.85.20.565, Nick, 2 Jan 2027).
    // So every helicopter on our maps looks where its lowest parts are when it appears, and again when somebody takes the stick, and gets on its wheels.
    internal class OnItsWheels : MonoBehaviour
    {
        const int Ground = 4194305; const float Above = 2.5f, Deepest = 4f;      // the game's own mask; from how high over its zero it looks down; deeper than that it isn't ours to fix
        Helicopter v; bool manned;
        void Start() { v = GetComponent<Helicopter>(); Lift(.05f); }
        void FixedUpdate() { if (v == null || v.dead) return; bool now = v.HasDriver(); if (now && !manned) { Lift(.25f); Say(); } manned = now; }
        // for the log: how high the zero is over the ground when a pilot sits down (1.9 on its wheels)
        void Say()
        {
            float low = float.MaxValue; foreach (var hit in Physics.RaycastAll(transform.position + Vector3.up * Above, Vector3.down, 30f, Ground, QueryTriggerInteraction.Ignore)) if (hit.collider.GetComponentInParent<Vehicle>() == null) low = Mathf.Min(low, hit.distance - Above);
            Plugin.Log.LogInfo("[Vehicles] pilot in " + v.name + ": zero " + (low > 100f ? "over 27" : low.ToString("0.00")) + " m above the ground");
        }
        void Lift(float least)
        {
            if (v == null || v.rigidbody == null || v.rigidbody.velocity.sqrMagnitude > 4f) return; Physics.SyncTransforms(); float from = transform.position.y + Above, deep = 0f;
            foreach (var c in GetComponentsInChildren<Collider>())
            {
                if (!c.enabled || c.isTrigger || c.GetComponentInParent<Actor>() != null || c.GetComponentInParent<Seat>() != null) continue; var b = c.bounds;      // a seat's box can hang half a meter under the wheels (Mi-24, Huey)
                foreach (var hit in Physics.RaycastAll(new Vector3(b.center.x, from, b.center.z), Vector3.down, Above + Deepest, Ground, QueryTriggerInteraction.Ignore)) if (hit.collider.GetComponentInParent<Vehicle>() == null) deep = Mathf.Max(deep, hit.point.y - b.min.y);
            }
            if (deep < least || deep > Deepest) return; transform.position += Vector3.up * (deep + .05f); Physics.SyncTransforms();
            foreach (var b in GetComponentsInChildren<Rigidbody>()) if (!b.isKinematic && b.GetComponentInParent<Actor>() == null) { b.velocity = Vector3.zero; b.angularVelocity = Vector3.zero; } Plugin.Log.LogInfo("[Vehicles] " + v.name + " was " + deep.ToString("0.00") + " m in the ground, set on its wheels");
        }
    }

    // Lives on each helicopter: what is broken and how it flies with that.
    internal class OwnHelicopter : OwnParts
    {
        static readonly FieldInfo driverInput = AccessTools.Field(typeof(Vehicle), "driverInput");
        Helicopter heli; HeliSpec h; Rotor main, tail; GameObject[] mainParts, tailParts; Transform[] fans; float force, agile, ground, lift, spare, pilotless, fan; bool lit, seen, air; Actor pilot; DamageInfo who;

        void Awake()
        {
            Start_(); heli = (Helicopter)v; h = s.Heli; force = heli.rotorForce; agile = heli.manouverability; ground = heli.groundEffectAcceleration; lift = heli.aerodynamicLift; main = transform.Find("Rotor").GetComponent<Rotor>(); tail = transform.Find("Tail Rotor Parent").GetComponent<Rotor>();
            fans = Enumerable.Range(0, h.Fans.Length).Select(i => body.Find("Reloaded fan place" + i + "/Reloaded fan")).Where(t => t != null).ToArray(); mainParts = Turning(main); tailParts = Turning(tail); var b = GetComponent<Rigidbody>(); if (b != null) b.centerOfMass = new Vector3(0f, HeliSpec.MiddleY - s.Under, HeliSpec.MiddleZ); spare = HeliSpec.FlareSeconds;      // its boxes weigh as much in the tail as in the cabin: it would hang on its rotor tail down
        }
        // In the cockpit of one of ours that still flies or stands: a shut seat. Shot_: whom we are taking out of it right now (he leaves the seat before he dies).
        internal static Actor Shot_; internal static bool Inside(Seat x) { return x != null && x.enclosed && x.vehicle != null && !x.vehicle.dead && OwnVehicles.Of(x.vehicle) is OwnHelicopter; }
        static GameObject[] Turning(Rotor r) { return new[] { r.solidRotorRenderer.gameObject, r.blurredRotorRenderer.gameObject }; }
        void OnDestroy() { if (!ReferenceEquals(v, null)) OwnVehicles.Live.Remove(v); }
        VehicleBox BoxOf(Collider c) { foreach (var b in s.Met) if (c.name.Length == b.Name.Length + 9 && c.name.EndsWith(b.Name)) return b; return null; }
        protected override bool Stands { get { return base.Stands && !air; } }

        // ---------- hits ----------
        // Its skin stops no bullet: what it met on its way is counted once, and it goes on to whoever sits in the open.
        internal override bool Through(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind)
        {
            if (dead || v.dead) return false; var b = BoxOf(hit.collider); if (b == null || b.Thin < (kind == VehicleShot.Heavy ? 1 : 2)) return false;
            bool first = !Again(p), glass = b.Name.StartsWith("glass"), pane = glass || VehicleSpec.IsOpen(b.Name); var info = InfoOf(p, hit, way); if (glass) Crack(b.Name[5] - '0', hit.collider, info); if (!first) { if (pane || !ended) Count(p, hit, way, kind, info, pane); return !Stopped(kind); }
            Count(p, hit, way, kind, info, pane);
            if (v.IsDamagedByRating(p.armorDamage)) { frame = Time.frameCount; v.Damage(new DamageInfo(DamageInfo.DamageSourceType.Projectile, p.killCredit, p.sourceWeapon) { healthDamage = p.Damage() * v.GetDamageMultiplier(p.armorDamage), point = hit.point, direction = way }); }
            return !Stopped(kind);
        }
        // The game's bodies are bigger than the men in our cockpits: in the Mi-24 the gunner's stood in the way of the shot at the pilot above him (0.85.20.555). So the places decide whom a bullet gets, and it goes on past
        // anybody else's body. Who is met is dead if it came through glass or through nothing; through the skin he has the game's wound, and is named all the same.
        internal override bool Beside(Actor a, RaycastHit hit, Vector3 way)
        {
            if (dead || v.dead) return false; var who = s.PilotOn(P(body.InverseTransformPoint(hit.point - way * .6f)), P(body.InverseTransformDirection(way))); int i = s.SeatOf(who); return who != VehiclePart.None && i >= 0 && i < v.seats.Count && v.seats[i].IsOccupied() && !ReferenceEquals(v.seats[i].occupant, a);
        }
        internal override void Body(Projectile p, Actor a, RaycastHit hit, Vector3 way)
        {
            if (EnemyIgla.Spares(p.sourceWeapon, v)) return; int i = v.seats.IndexOf(a.seat); if (dead || v.dead || i < 0 || i >= h.Crew.Length || h.Crew[i] != VehiclePart.Driver && h.Crew[i] != h.SecondPilot) return; var info = InfoOf(p, hit, way); if (!Again(p) || paned) Man(h.Crew[i], info); else Tell(Named(h.Crew[i]), info, "Your helicopter: ");
        }
        static string Named(VehiclePart part) { return part == VehiclePart.Driver ? "Pilot hit" : part == VehiclePart.Copilot ? "Copilot hit" : part == VehiclePart.Gunner || part == VehiclePart.GunnerR ? "Gunner hit" : "Passenger hit"; }
        internal override void Shot(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind)
        {
            if (dead || v.dead) return; frame = Time.frameCount; times = 1f; if (kind <= VehicleShot.Heavy && Again(p)) { times = 0f; return; }      // counted where it came in
            var b = BoxOf(hit.collider); bool glass = b != null && b.Name.StartsWith("glass"); var info = InfoOf(p, hit, way); Count(p, hit, way, kind, info, glass || b != null && VehicleSpec.IsOpen(b.Name)); if (glass) Crack(b.Name[5] - '0', hit.collider, info);
        }
        // again: a bullet that was counted at the skin comes to the next box: the pilots behind a window are new, a part only if it has not ended in one or in a man yet.
        bool ended, paned, manned;      // paned: it came through a window or an open door; manned: it killed somebody
        // A rifle's bullet stays in the first man it kills: one shot at the Apache's gunner also got the pilot behind him (0.85.20.558). A .50 goes on.
        bool Stopped(VehicleShot kind) { return manned && kind < VehicleShot.Heavy; }
        void Count(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind, DamageInfo info, bool glass)
        {
            if (!Again(p)) ended = paned = manned = false; Met(p); if (glass) paned = true; var m = s.HeliMeet(P(body.InverseTransformPoint(hit.point)), P(body.InverseTransformDirection(way)), kind, glass); times = m.Times;
            if (kind >= VehicleShot.Heavy) Plugin.Log.LogInfo("[Vehicles] " + v.name + " hit by a " + kind.ToString().ToLowerInvariant() + ", " + hit.collider.name.Replace("Reloaded ", "") + (m.Parts.Count > 0 ? ", " + string.Join(" and ", m.Parts.Select(x => x.ToString()).ToArray()) : ""));
            bool over = ended; foreach (var part in m.Parts) { if (v.dead) return; if (VehicleSpec.IsHeliMan(part)) Man(part, info); else if (!over) Break(part, State.HeliWear(part, kind, Time.time), info); } if (m.Parts.Any(x => !VehicleSpec.IsHeliMan(x))) ended = true;
        }
        internal override void Damaged(ref DamageInfo info) { if (!dead && !v.dead && info.type == DamageInfo.DamageSourceType.Projectile && frame == Time.frameCount) info.healthDamage *= times; }

        void Man(VehiclePart part, DamageInfo info)
        {
            if (EnemyIgla.Spares(info.sourceWeapon, v)) return; int i = s.SeatOf(part); if (i < 0 || i >= v.seats.Count || !v.seats[i].IsOccupied() || v.isInvulnerable) return;      // an Igla's hit: whoever sits there lives while the helicopter does bool player = !v.seats[i].occupant.aiControlled; if (player && v.isInvulnerable) return;
            Tell(Named(part), info, "Your helicopter: "); Shot_ = Inside(v.seats[i]) ? v.seats[i].occupant : null; try { Kill(v.seats[i], info); } finally { Shot_ = null; } ended = manned = true;
        }
        void Crack(int i, Collider pane, DamageInfo info)
        {
            pane.enabled = false; if (i >= State.Glass.Length || State.Glass[i]) return; State.Glass[i] = true; var t = body.Find("Reloaded pane" + i); if (t != null) t.GetComponent<MeshFilter>().sharedMesh = OwnVehicles.Piece(s, "glass" + i + "x");
        }

        void Break(VehiclePart part, string say, DamageInfo info)
        {
            if (say == null || v.isInvulnerable) return; who = info; Tell(say, info, "Your helicopter: ");
            if (part == VehiclePart.MainRotor) Lose(main, mainParts, true, Vector3.up * 5f); else if (part == VehiclePart.TailRotor) Lose(tail, tailParts, true, body.TransformDirection(OwnVehicles.V(h.TailAxis)) * 6f);
            else if (v.smokeParticles != null && part != VehiclePart.Fuel && part != VehiclePart.Ammo) v.smokeParticles.transform.position = body.TransformPoint(new Vector3(part == VehiclePart.EngineR ? Mathf.Abs(s.Smoke.X) : h.Engines > 1 ? -Mathf.Abs(s.Smoke.X) : s.Smoke.X, s.Smoke.Y, s.Smoke.Z));
            if (State.Fire && v.fireParticles != null) v.fireParticles.transform.position = part == VehiclePart.Fuel || part == VehiclePart.Ammo ? body.TransformPoint(OwnVehicles.V(part == VehiclePart.Ammo ? s.AmmoFire : h.FuelFire)) : v.smokeParticles != null ? v.smokeParticles.transform.position : body.TransformPoint(OwnVehicles.V(s.Smoke));
        }
        // A rotor comes off, or is put back on.
        void Lose(Rotor r, GameObject[] parts, bool gone, Vector3 push)
        {
            r.enabled = !gone; if (gone) FlyingPart.Throw(parts[0].GetComponent<MeshFilter>().sharedMesh, GunKit.LoosePaint(s.Model), parts[0].transform, v.Velocity() + push); foreach (var g in parts) g.SetActive(!gone);
        }

        // ---------- each frame ----------
        // The detailed cockpit while he sits in any of its seats and looks out in first person; from outside, through a drone or the PDA, and in a wreck the plain one.
        internal static bool LitInside(Vector3 flash, bool mounted)
        {
            var a = LocalPlayer.actor; var x = a != null && a.seat != null ? a.seat.vehicle : null; if (x == null || x.GetComponent<OwnHelicopter>() == null || !ClearGlass.LooksOut(x)) return false;
            var eye = LocalPlayer.controller.GetActiveCamera(); return eye != null && HeliSpec.FlashReaches(Vector3.Distance(eye.transform.position, flash), mounted);
        }
        GameObject inside, cabin; Transform sight; bool looked;
        void LateUpdate()
        {
            if (inside == null && looked) return; if (!looked) { looked = true; var t = body.Find("Reloaded inside"); inside = t != null ? t.gameObject : null; t = body.Find("Reloaded cabin"); cabin = t != null ? t.gameObject : null; if (inside == null) return; if (h.Sight != null) sight = inside.transform.Find("Reloaded sight"); }
            bool see = ClearGlass.LooksOut(v); if (see) { var eye = LocalPlayer.controller.GetActiveCamera(); see = eye != null && eye.transform.IsChildOf(transform); }
            if (see && sight != null) OwnVehicles.HangSight(sight, h, v.seats[0].occupant == LocalPlayer.actor ? VehicleSights.PilotAim : 0f);
            if (inside.activeSelf == see) return; inside.SetActive(see); if (cabin != null) cabin.SetActive(!see);
        }
        void Update()
        {
            if (dead || Time.deltaTime <= 0f) return;
            try
            {
                if (v.dead) { if (!wreck) { Sooty(); Flies(0f, 0f); } return; } if (fans.Length > 0) { fan = HeliSpec.FanTurns(fan, v.engine.power, Time.deltaTime); foreach (var t in fans) t.Rotate(0f, 0f, HeliSpec.FanSpeed * fan * Time.deltaTime, Space.Self); } float now = Time.time; bool stands = Stands, mechanic = now - MechanicAt < 3f; Crew(now);
                if (v.HasDriver() || mechanic) { var done = State.Mend(Time.deltaTime, now, stands, mechanic); string ready = VehicleState.Ready(done); if (done == VehiclePart.MainRotor) Lose(main, mainParts, false, Vector3.zero); if (done == VehiclePart.TailRotor) Lose(tail, tailParts, false, Vector3.zero); if (ready != null) Say(ready); }
                Burns(); if (v.smokeParticles != null && State.EnginesLost > 0 && !v.smokeParticles.isPlaying) v.smokeParticles.Play(); else if (v.smokeParticles != null && State.EnginesLost == 0 && v.smokeParticles.isPlaying && v.health >= v.maxHealth * .5f) v.smokeParticles.Stop();
            }
            catch (Exception e) { Off(e); }
        }
        // Our fire eats it up while it still flies; the game's own begins when there is nothing left.
        void Burns()
        {
            if (v.burning) return; if (State.Fire != lit) { lit = State.Fire; if (v.fireParticles != null) { if (lit) v.fireParticles.Play(); else v.fireParticles.Stop(); } if (v.fireAlarmSound != null) { if (lit && Mine) v.fireAlarmSound.Play(); else v.fireAlarmSound.Stop(); } }
            if (!lit || v.isInvulnerable) return; v.health -= HeliSpec.FireHurts * Time.deltaTime; if (v.health <= 1f) { v.health = 0f; v.OnVehicleDisabled(who); }
        }
        // The pilot is dead: the copilot has it after a moment. Who just gets out leaves it standing.
        void Crew(float now)
        {
            if (v.HasDriver()) { pilot = v.Driver(); seen = true; pilotless = 0f; return; } if (!seen) return; if (pilot != null && !pilot.dead) { seen = false; return; }
            int i = s.SeatOf(h.SecondPilot); var x = i > 0 && i < v.seats.Count ? v.seats[i] : null; if (x == null || !x.IsOccupied()) { seen = false; return; } if (pilotless <= 0f) { pilotless = now; return; } if (now - pilotless < HeliSpec.TakeOver) return;
            var next = x.occupant; seen = false; pilotless = 0f; if (next.SwitchSeat(0, false)) Say(next.aiControlled ? h.SecondPilot == VehiclePart.Gunner ? "The gunner takes over" : "The copilot takes over" : "You have the controls");
        }

        void Flies(float pull, float turn) { heli.rotorForce = force * pull; heli.groundEffectAcceleration = pull < 1f ? 0f : ground; heli.manouverability = agile * turn; heli.aerodynamicLift = State.MainRotor ? 0f : lift; }

        void FixedUpdate()
        {
            if (dead || v == null || v.dead || v.rigidbody == null) return;
            try
            {
                var b = v.rigidbody; bool manned = v.HasDriver(); air = !Physics.Raycast(transform.position, Vector3.down, s.Under + 1.2f, 1);      // the game's own look down meets the floor of its cabin
                float pull = State.MainRotor ? 0f : HeliSpec.Pull(h.Engines, State.EnginesLost); Flies(pull, State.MainRotor ? .12f : State.Glides ? .8f : 1f); if (v.burning) return;
                var up = (transform.up + transform.forward * .05f).normalized; up = (up - .05f * Vector3.Project(up, Vector3.up)).normalized; var holds = up * (-Physics.gravity.y - .5f);      // what the game's rotor carries with the stick in the middle
                if (State.MainRotor) { if (manned) b.AddForce(-holds, ForceMode.Acceleration); b.angularDrag = .4f; return; }
                if (!manned) { if (pilotless > 0f && air && !State.Glides) b.AddForce(Vector3.up * (-Physics.gravity.y - .8f), ForceMode.Acceleration); }      // the rotor still turns while the copilot reaches for the stick
                else if (State.Glides) Glide(b, ((Vector4)driverInput.GetValue(v)).y);
                else { spare = HeliSpec.FlareSeconds; if (State.EnginesLost > 0) b.AddForce(Vector3.down * .35f, ForceMode.Acceleration); }
                if (State.TailRotor && air) { b.maxAngularVelocity = 3f; b.AddRelativeTorque(0f, HeliSpec.Spin(b.velocity.magnitude) * (State.Glides ? .4f : 1f), 0f, ForceMode.Acceleration); } else b.maxAngularVelocity = 1.5f;
            }
            catch (Exception e) { Off(e); }
        }
        // No engine: the air keeps the rotor turning, and it comes down at a speed the pilot has in hand; pulling up just above the ground softens the landing once.
        void Glide(Rigidbody b, float stick)
        {
            float want = -HeliSpec.Sinks(stick), a = Mathf.Clamp((want - b.velocity.y) * 1.2f, -3f, 5f); if (HeliSpec.Flares(stick, heli.altitude, spare)) { spare -= Time.fixedDeltaTime; a = Mathf.Max(a, 0f) + HeliSpec.FlareForce * Mathf.Clamp01(-b.velocity.y / 4f); } b.AddForce(Vector3.up * a, ForceMode.Acceleration);
        }
        protected override void Mended(VehiclePart p) { }
    }
}
