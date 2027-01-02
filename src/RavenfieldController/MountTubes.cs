// Our mounted missile launchers, TOW and Kornet, on the game's own anti-tank emplacement. Its missile stays as it is: steered by wire, it follows the
// sight until it hits. So do its sight picture, sounds and seat. We swap the looks, move the points and set the hit and the reload (MountModel.cs).
// Other than the machine gun it has no hand points, and the gunner stands beside the tube. Called by Mounts, which owns the prefab.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class MountTubes
    {
        // v is our own copy of the game's emplacement.
        internal static void Make(MountSpec m, Vehicle v, MountedStabilizedTurret w, Seat seat)
        {
            var b = m.Tube; var root = w.transform; var turn = w.bearingTransform; var tip = w.pitchTransform; int layer = w.gameObject.layer; var c = w.configuration;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }

            tip.localPosition = new Vector3(0f, b.Axis - root.InverseTransformPoint(turn.position).y, 0f);
            var paint = GunKit.LoosePaint(m.Model); var hold = new GameObject(Mounts.Hold) { layer = layer }.transform; hold.SetParent(tip, false); hold.localPosition = new Vector3(0f, m.Bore, 0f);
            var can = Mounts.Hang(m, "can", hold, Vector3.zero, paint, layer);      // the cap goes with it, so it hangs on it
            var near = new List<Renderer> { Mounts.Hang(m, "gun", hold, Vector3.zero, paint, layer), can, Mounts.Hang(m, "load", can.transform, Vector3.zero, paint, layer), Mounts.Hang(m, "cover", hold, new Vector3(b.ClampX, m.HingeY, m.HingeZ), paint, layer),
                Mounts.Hang(m, "head", turn, tip.localPosition + new Vector3(0f, m.Bore, 0f), paint, layer), Mounts.Hang(m, "stand", root, new Vector3(0f, b.Axis + m.Bore, 0f), paint, layer) };
            var far = new List<Renderer> { Mounts.Hang(m, "far", hold, Vector3.zero, paint, layer), Mounts.Hang(m, "far_stand", root, new Vector3(0f, b.Axis + m.Bore, 0f), paint, layer) };
            var lod = root.gameObject.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, near.ToArray()), new LOD(.003f, far.ToArray()) }); lod.localReferencePoint = new Vector3(0f, .8f, .2f); lod.size = 2.4f;
            v.disableOnDeath = (v.disableOnDeath ?? new GameObject[0]).Concat(new[] { hold.gameObject }).ToArray();      // shot to pieces, only the tripod stays, as with the game's

            // Where it fires from, and what a bullet hits: the tube (the game's capsule) and the sight (its box).
            c.muzzles[0].position = hold.TransformPoint(new Vector3(0f, 0f, m.Muzzle));
            foreach (var s in tip.GetComponentsInChildren<CapsuleCollider>(true))
            {
                var t = s.transform; float front = m.Muzzle - .05f; var along = t.InverseTransformVector(tip.forward); s.direction = Mathf.Abs(along.y) > .5f ? 1 : 2;
                s.center = t.InverseTransformPoint(hold.TransformPoint(new Vector3(0f, 0f, (front + b.Back) / 2f))); s.height = front - b.Back; s.radius = b.Wide;
            }
            foreach (var s in tip.GetComponentsInChildren<BoxCollider>(true))
            {
                var t = s.transform; s.center = t.InverseTransformPoint(hold.TransformPoint(new Vector3(b.EyeX, b.BoxY, b.BoxZ)));
                var size = t.InverseTransformVector(tip.TransformVector(new Vector3(b.BoxW, b.BoxH, b.BoxL))); s.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }

            // The gunner. The place where you can get in stays around the launcher, whatever side he stands on.
            var was = seat.transform.localPosition; var now = new Vector3(b.SeatX, was.y, b.SeatZ); seat.transform.localPosition = now; var use = seat.GetComponent<BoxCollider>(); if (use != null) use.center -= now - was;
            seat.handTargetL = Hand(m, hold, -1f, new Quaternion(.5f, -.5f, .5f, .5f), layer); seat.handTargetR = Hand(m, hold, 1f, new Quaternion(.5f, .5f, -.5f, .5f), layer);
            var eye = Mounts.Find(tip, "Camera Parent"); if (eye == null) throw new Exception("no camera on the emplacement"); eye.position = hold.TransformPoint(new Vector3(b.EyeX, m.SightY, b.EyeZ));

            w.clampX.enabled = m.Aside < 180f; w.clampX.min = -m.Aside; w.clampX.max = m.Aside; w.clampY.enabled = true; w.clampY.min = -m.Up; w.clampY.max = m.Down;
            Numbers(m, w); root.gameObject.AddComponent<MountedTube>();
        }

        // As the game's gunner holds the grips of its machine gun (the turn of its two hand points, which hang on a piece that lies on its back).
        static Transform Hand(MountSpec m, Transform hold, float side, Quaternion held, int layer)
        {
            var t = new GameObject(side < 0f ? "Hand Target L" : "Hand Target R") { layer = layer }.transform; t.SetParent(hold, false);
            t.localPosition = new Vector3(m.GripX + side * (m.Tube.Apart + MountSpec.WristOut), m.GripY, m.GripZ - MountSpec.WristBack); t.localRotation = new Quaternion(-.70711f, 0f, 0f, .70711f) * held; return t;
        }

        internal static void Numbers(MountSpec m, Weapon w)
        {
            var g = m.Shots; var c = w.configuration; var round = GunKit.CopyRound(c.projectilePrefab, m.Name); var p = round.GetComponent<WireGuidedMissile>(); var f = round.GetComponent<MeshFilter>(); var r = round.GetComponent<MeshRenderer>();
            if (p == null || f == null || r == null) throw new Exception("another kind of missile: " + c.projectilePrefab.name);
            f.sharedMesh = Mounts.Piece(m, "missile"); r.sharedMaterials = new[] { GunKit.LoosePaint(m.Model) };
            var x = p.configuration; x.damage = g.Damage; x.balanceDamage = g.Balance; x.impactForce = g.Push; x.speed = g.Speed; c.projectilePrefab = round;      // blast, steering and how long it flies stay the game's
            c.auto = false; c.ammo = g.Rounds; c.spareAmmo = g.Spare; c.reloadTime = g.Reload; c.effectiveRange = g.Reach; c.aimFov = m.AimFov;
            c.effInfantry = c.effInfantryGroup = Weapon.Effectiveness.No; if (!m.Tube.Air) c.effAir = c.effAirFastMover = Weapon.Effectiveness.No;      // no soldier spends a missile on a man on foot, and the enemy's none on your helicopter
        }

        // Where one of our missiles ended, for the log: how far out, how far from the line the gun points along by then, and on what.
        static int told;
        internal static void Ended(ExplodingProjectile p)
        {
            try
            {
                var w = p is WireGuidedMissile ? p.sourceWeapon as MountedStabilizedTurret : null; if (w == null || Long(w) <= 0f || told++ > 60) return;
                var at = p.transform.position; var off = w.configuration.muzzles[0].InverseTransformPoint(at); var on = new List<string>();
                foreach (var c in Physics.OverlapSphere(at, .6f, ~0, QueryTriggerInteraction.Ignore)) { var v = c.GetComponentInParent<Vehicle>(); string n = v != null ? v.name + " (health " + v.health.ToString("0") + ")" : c.name; if (!on.Contains(n) && on.Count < 4) on.Add(n); }
                Plugin.Log.LogInfo("[Mounts] " + w.displayName + " missile of " + (p.killCredit == null ? "nobody" : p.killCredit.aiControlled ? p.killCredit.name : "you") + " ended " + off.z.ToString("0") + " m out, " + off.x.ToString("0.0") + " m right and " + off.y.ToString("0.0") + " m above the line of the launcher, on " + (on.Count > 0 ? string.Join(", ", on.ToArray()) : "nothing"));
            }
            catch (Exception e) { told = 1000; Plugin.Log.LogWarning("[Mounts] no more lines about missiles: " + e.Message); }
        }

        // From the muzzle to the rear end, for the blast out of the back (GunFx); 0 = not ours.
        static readonly Dictionary<Weapon, float> length = new Dictionary<Weapon, float>();
        internal static float Long(Weapon w)
        {
            float l; if (length.TryGetValue(w, out l)) return l; if (length.Count > 200) length.Clear();
            var m = w is MountedStabilizedTurret ? Mounts.SpecOf(w) : null; return length[w] = m != null && m.Tube != null ? m.Muzzle - m.Tube.Back : 0f;
        }
    }

    // Lives on each of them: the empty container out, the next one in, the clamp and the hand that does it.
    internal class MountedTube : MonoBehaviour
    {
        MountSpec m; MountedStabilizedTurret w; Transform hold, can, cover, hand; GameObject load; Vector3 rest; float since; bool busy, level, dead;

        void Start()
        {
            try
            {
                w = GetComponent<MountedStabilizedTurret>(); m = Mounts.SpecOf(w); hold = Mounts.Find(w.pitchTransform, Mounts.Hold); can = hold.Find("Reloaded can"); load = can.Find("Reloaded load").gameObject; cover = hold.Find("Reloaded cover");
                hand = m.Tube.Loader < 0 ? w.seat.handTargetL : w.seat.handTargetR; rest = hand.localPosition;
            }
            catch (Exception e) { Off(e); }
        }
        void Off(Exception e) { dead = true; enabled = false; Plugin.Log.LogWarning("[Mounts] " + name + " no longer moves: " + e); }

        void LateUpdate()
        {
            if (dead || Time.deltaTime <= 0f) return;
            try
            {
                if (!level) { level = true; if (w.user == null) w.pitchTransform.localEulerAngles = new Vector3(-1f, 0f, 0f); }      // the game leaves it in the middle of how far it tips
                if (w.reloading && !busy) since = 0f; busy = w.reloading; if (busy) since += Time.deltaTime;
                var b = m.Tube; var p = busy ? b.Reload.At(since / Mathf.Max(.1f, w.configuration.reloadTime)) : TubeReload.Rest(w.ammo != 0); float off = TubeReload.Off(p.Away);
                can.localPosition = new Vector3(off * b.Aside, -off * b.Drop, -TubeReload.Out(p.Away) * b.Slide); cover.localRotation = Quaternion.Euler(b.Sideways ? 0f : p.Clamp * b.Clamp, 0f, b.Sideways ? p.Clamp * b.Clamp : 0f);
                if (can.gameObject.activeSelf != p.Can) can.gameObject.SetActive(p.Can); if (load.activeSelf != p.Load) load.SetActive(p.Load);
                hand.localPosition = Vector3.Lerp(rest, can.localPosition + new Vector3(b.HoldX, b.HoldY, b.HoldZ), p.Hand);
            }
            catch (Exception e) { Off(e); }
        }
    }
}
