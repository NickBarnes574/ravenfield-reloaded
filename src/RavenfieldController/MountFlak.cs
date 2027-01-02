// Our mounted anti-air guns, ZU-23-2 and M167, on the game's own anti-air emplacement. What stays the game's: its round that bursts beside an aircraft
// (ProximityFuzeProjectile), its seat and how soldiers use it. We swap the looks, move the points and set the numbers (MountModel.cs).
// Other than on the other guns the gunner sits and turns with it, and looks through a sight that tips with the gun but stays in front of his head.
// Called by Mounts, which owns the prefab.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class MountFlaks
    {
        internal const string Sight = "Reloaded sight point";

        // v is our own copy of the game's emplacement. Everything is measured from the ground under the axis it turns about.
        internal static void Make(MountSpec m, Vehicle v, MountedStabilizedTurret w, Seat seat)
        {
            var b = m.Flak; var root = w.transform; var turn = w.bearingTransform; var tip = w.pitchTransform; int layer = w.gameObject.layer; var c = w.configuration;
            foreach (var r in v.GetComponentsInChildren<MeshRenderer>(true)) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var x in turn.GetComponentsInChildren<AimingWheel>(true)) UnityEngine.Object.DestroyImmediate(x);      // the game's handwheels; ours turn in MountedFlak

            var ground = v.transform.position; turn.position = ground; tip.localPosition = new Vector3(0f, b.Axis, b.AxisZ);
            var paint = GunKit.LoosePaint(m.Model); var hold = new GameObject(Mounts.Hold) { layer = layer }.transform; hold.SetParent(tip, false);
            var sight = new GameObject(Sight) { layer = layer }.transform; sight.SetParent(turn, false); sight.localPosition = new Vector3(b.SightX, m.SightY, b.SightZ);
            var near = new List<Renderer> { Mounts.Hang(m, "stand", root, root.InverseTransformPoint(ground), paint, layer), Mounts.Hang(m, "head", turn, Vector3.zero, paint, layer), Mounts.Hang(m, "gun", hold, Vector3.zero, paint, layer),
                Mounts.Hang(m, "barrel", hold, new Vector3(-b.Apart, 0f, 0f), paint, layer), Mounts.Hang(m, "sight", sight, Vector3.zero, paint, layer) };
            if (b.Barrels > 1) near.Add(Mounts.Hang(m, "barrel2", hold, new Vector3(b.Apart, 0f, 0f), paint, layer));
            if (b.Boxes) { near.Add(Mounts.Hang(m, "can", hold, Vector3.zero, paint, layer)); near.Add(Mounts.Hang(m, "can2", hold, Vector3.zero, paint, layer)); }
            if (b.Wheels) { near.Add(Mounts.Hang(m, "wheel_turn", turn, new Vector3(b.TurnX, b.TurnY, b.TurnZ), paint, layer)); near.Add(Mounts.Hang(m, "wheel_tip", turn, new Vector3(b.TipX, b.TipY, b.TipZ), paint, layer)); }
            var far = new List<Renderer> { Mounts.Hang(m, "far", hold, Vector3.zero, paint, layer), Mounts.Hang(m, "far_head", turn, Vector3.zero, paint, layer), Mounts.Hang(m, "far_stand", root, root.InverseTransformPoint(ground), paint, layer) };
            var lod = root.gameObject.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.085f, near.ToArray()), new LOD(.0045f, far.ToArray()) }); lod.localReferencePoint = root.InverseTransformPoint(ground + Vector3.up * .9f); lod.size = 3.4f;      // the same distances as the smaller guns
            v.disableOnDeath = (v.disableOnDeath ?? new GameObject[0]).Concat(new[] { hold.gameObject }).ToArray();      // shot to pieces, only the mount stays, as with the game's

            // One muzzle for each barrel; the game takes turns between them. Each has its own flash, a copy of the game's.
            var first = c.muzzles[0]; first.SetParent(hold, true); first.position = hold.TransformPoint(new Vector3(-b.Apart, 0f, m.Muzzle)); var all = new List<Transform> { first };
            if (b.Barrels > 1) { var other = UnityEngine.Object.Instantiate(first.gameObject, hold).transform; other.name = first.name + " 2"; other.localRotation = first.localRotation; other.localPosition = new Vector3(b.Apart, 0f, m.Muzzle); all.Add(other); }
            c.muzzles = all.ToArray(); c.fireFromAllMuzzles = false;

            // What a bullet hits: gun and mount. And where you can get in: anywhere around it.
            foreach (var s in tip.GetComponentsInChildren<BoxCollider>(true)) Box(s, hold, new Vector3(-b.GunW / 2f, -.15f, -.5f), new Vector3(b.GunW / 2f, .15f, m.Muzzle - .1f));
            foreach (var s in turn.GetComponentsInChildren<BoxCollider>(true)) if (!s.transform.IsChildOf(tip) && !s.transform.IsChildOf(seat.transform)) Box(s, turn, new Vector3(-b.BodyW / 2f, 0f, b.BodyBack), new Vector3(b.BodyW / 2f, b.BodyTop, b.BodyFront));
            seat.transform.position = turn.TransformPoint(new Vector3(b.SeatX, b.SeatY, b.SeatZ)); var use = seat.GetComponent<BoxCollider>(); if (use != null) Box(use, turn, new Vector3(-1.1f, .1f, -1.5f), new Vector3(1.1f, 1.9f, .9f));

            seat.handTargetL = Hand(turn, MountedFlak.Left(m, 0f), new Quaternion(.5f, -.5f, .5f, .5f), "Hand Target L", layer); seat.handTargetR = Hand(turn, MountedFlak.Right(m, 0f), new Quaternion(.5f, .5f, -.5f, .5f), "Hand Target R", layer);
            var eye = Mounts.Find(tip, "Camera Parent"); if (eye == null) throw new Exception("no camera on the emplacement"); eye.SetParent(sight, true); eye.localRotation = Quaternion.identity; eye.localPosition = new Vector3(0f, b.EyeY, m.EyeZ);

            w.clampX.enabled = m.Aside < 180f; w.clampX.min = -m.Aside; w.clampX.max = m.Aside; w.clampY.enabled = true; w.clampY.min = -m.Up; w.clampY.max = m.Down;
            Numbers(m, w); Cases.On(m.Id, w); Sound(m, w); root.gameObject.AddComponent<MountedFlak>();
        }

        // From one corner to the other, in the space of another part: the game's pieces lie on their backs.
        static void Box(BoxCollider s, Transform on, Vector3 low, Vector3 high)
        {
            var t = s.transform; s.center = t.InverseTransformPoint(on.TransformPoint((low + high) / 2f)); var size = t.InverseTransformVector(on.TransformVector(high - low)); s.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        // Held as the game's gunner holds its machine gun (see MountTubes.Hand).
        static Transform Hand(Transform on, Vector3 at, Quaternion held, string name, int layer)
        {
            var t = new GameObject(name) { layer = layer }.transform; t.SetParent(on, false); t.localPosition = at; t.localRotation = new Quaternion(-.70711f, 0f, 0f, .70711f) * held; return t;
        }

        static void Numbers(MountSpec m, Weapon w)
        {
            var g = m.Shots; var b = m.Flak; var c = w.configuration; var round = GunKit.CopyRound(c.projectilePrefab, m.Name); var p = round.GetComponent<ProximityFuzeProjectile>(); if (p == null) throw new Exception("another kind of round: " + c.projectilePrefab.name);
            var x = p.configuration; x.damage = g.Damage; x.balanceDamage = g.Balance; x.impactForce = g.Push; x.speed = g.Speed;
            p.detonationDistance = b.Fuse; p.distanceWobbleGain = .5f; p.autoExplodeDistance = b.Ends; p.autoAssignArmorDamage = false; p.armorDamage = Vehicle.ArmorRating.HeavyArms;
            var e = p.explosionConfiguration; e.damage = b.Blast; e.damageRange = b.BlastRange; e.balanceRange = b.BlastRange; e.infantryDamageMultiplier = b.Soldiers; c.projectilePrefab = round;
            c.auto = true; c.cooldown = 60f / g.Rpm; c.ammo = g.Rounds; c.spareAmmo = g.Spare; c.reloadTime = g.Reload; c.effectiveRange = g.Reach; c.aimFov = m.AimFov; c.applyHeat = false;
            c.effInfantry = c.effInfantryGroup = c.effArmored = Weapon.Effectiveness.No; c.effUnarmored = Weapon.Effectiveness.Yes; c.effAir = c.effAirFastMover = Weapon.Effectiveness.Preferred;      // soldiers keep it for aircraft and light vehicles
        }

        // The game's own gun fires 4 rounds a second, ours far more: the loop of one of its faster guns, played at our rate.
        static void Sound(MountSpec m, Weapon w)
        {
            var to = w.GetComponent<AudioSource>(); var from = Loop(m.Flak.SoundFrom, m.Flak.SoundRpm); if (to == null || from == null) { Plugin.Log.LogWarning("[Mounts] " + m.Name + " sounds like the game's anti-air gun"); return; }
            var a = from.GetComponent<AudioSource>(); to.clip = a.clip; to.volume = a.volume; to.pitch = a.pitch * m.Shots.Rpm / (60f / from.configuration.cooldown); w.audioMode = Weapon.AudioMode.Looped;
            Plugin.Log.LogInfo("[Mounts] " + m.Name + " sounds like " + from.name + " (" + a.clip.name + ") at " + to.pitch.ToString("0.00"));
        }
        // A light machine gun in a turret that has the sound of something heavier: the loop of the gun on the game's tank, at this rate. whirrs: barrels that turn, the loop of our M167.
        internal static void Chatter(Weapon w, float rpm, bool whirrs = false)
        {
            var to = w.GetComponent<AudioSource>(); var from = whirrs ? Loop(FlakSound.Helicopter, 1200f) : Loop(FlakSound.Tank, 857f); if (to == null || from == null) { Plugin.Log.LogWarning("[Mounts] " + w.name + " keeps the sound of the game's autocannon"); return; }
            var a = from.GetComponent<AudioSource>(); to.clip = a.clip; to.volume = a.volume; to.pitch = a.pitch * rpm * from.configuration.cooldown / 60f; w.audioMode = Weapon.AudioMode.Looped;
        }
        static Weapon Loop(FlakSound of, float rpm)
        {
            var type = of == FlakSound.Helicopter ? VehicleSpawner.VehicleSpawnType.TransportHelicopter : VehicleSpawner.VehicleSpawnType.Tank; var go = ActorManager.instance.defaultVehiclePrefabs[(int)type]; if (go == null) return null;
            return go.GetComponentsInChildren<Weapon>(true).FirstOrDefault(x => x.configuration.auto && x.configuration.cooldown > 0f && Mathf.Abs(60f / x.configuration.cooldown - rpm) < 60f && x.audioMode == Weapon.AudioMode.Looped && x.GetComponent<AudioSource>() != null && x.GetComponent<AudioSource>().clip != null);
        }
    }

    // Lives on each of them: barrels, handwheels, the sight in front of the gunner's head, the boxes and the hands.
    internal class MountedFlak : MonoBehaviour
    {
        MountSpec m; MountedStabilizedTurret w; Transform hold, sight, turnWheel, tipWheel, left, right; Transform[] barrels, boxes; float[] back; int had; float since, speed, angle, shot = -9f; bool busy, level, dead;

        // Where the wrists are, from the ground under the gun: on the knobs of the handwheels, which go round with them, or on two fixed grips.
        static Vector3 Knob(float x, float y, float z, float turned, float side) { float a = turned * Mathf.Deg2Rad; return new Vector3(x - Mathf.Sin(a) * MountFlak.KnobR + side * MountSpec.WristOut, y + Mathf.Cos(a) * MountFlak.KnobR, z + MountFlak.KnobZ - MountSpec.WristBack); }
        internal static Vector3 Left(MountSpec m, float tipped) { var b = m.Flak; return b.Wheels ? Knob(b.TipX, b.TipY, b.TipZ, tipped, -1f) : new Vector3(-m.GripX - MountSpec.WristOut, m.GripY, m.GripZ - MountSpec.WristBack); }
        internal static Vector3 Right(MountSpec m, float turned) { var b = m.Flak; return b.Wheels ? Knob(b.TurnX, b.TurnY, b.TurnZ, turned, 1f) : new Vector3(m.GripX + MountSpec.WristOut, m.GripY, m.GripZ - MountSpec.WristBack); }

        void Start()
        {
            try
            {
                w = GetComponent<MountedStabilizedTurret>(); m = Mounts.SpecOf(w); var b = m.Flak; var turn = w.bearingTransform; hold = Mounts.Find(w.pitchTransform, Mounts.Hold); sight = turn.Find(MountFlaks.Sight);
                barrels = (b.Barrels > 1 ? new[] { "barrel", "barrel2" } : new[] { "barrel" }).Select(n => hold.Find("Reloaded " + n)).ToArray(); back = new float[barrels.Length];
                boxes = b.Boxes ? new[] { hold.Find("Reloaded can"), hold.Find("Reloaded can2") } : new Transform[0]; if (b.Wheels) { turnWheel = turn.Find("Reloaded wheel_turn"); tipWheel = turn.Find("Reloaded wheel_tip"); }
                left = w.seat.handTargetL; right = w.seat.handTargetR; had = w.ammo;
            }
            catch (Exception e) { Off(e); }
        }
        void Off(Exception e) { dead = true; enabled = false; Plugin.Log.LogWarning("[Mounts] " + name + " no longer moves: " + e); }

        void LateUpdate()
        {
            if (dead || Time.deltaTime <= 0f) return;
            try
            {
                var tip = w.pitchTransform; var turn = w.bearingTransform; var b = m.Flak;
                if (!level) { level = true; if (w.user == null) tip.localEulerAngles = new Vector3(-8f, 0f, 0f); }      // the game leaves it in the middle of how far it tips
                sight.localRotation = tip.localRotation;
                if (w.ammo < had && !w.reloading) { shot = Time.time; int n = barrels.Length; back[(w.currentMuzzleIndex + n - 1) % n] = 1f; if (had - w.ammo > 1) back[w.currentMuzzleIndex % n] = 1f; }      // the game has gone on to the next one already
                had = w.ammo;
                if (b.Spin > 0f)
                {
                    speed = Mathf.MoveTowards(speed, Time.time - shot < .15f ? b.Spin : 0f, Time.deltaTime * b.Spin * (Time.time - shot < .15f ? 4f : .8f));
                    if (speed > 0f) { angle = Mathf.Repeat(angle + speed * Time.deltaTime, 360f); barrels[0].localRotation = Quaternion.Euler(0f, 0f, angle); }
                }
                else for (int i = 0; i < barrels.Length; i++) { back[i] = Mathf.MoveTowards(back[i], 0f, Time.deltaTime / .1f); barrels[i].localPosition = new Vector3(i == 0 ? -b.Apart : b.Apart, 0f, -back[i] * m.Kickback); }

                float tipped = Mathf.DeltaAngle(0f, tip.localEulerAngles.x) * MountFlak.Gear, turned = Mathf.DeltaAngle(0f, turn.localEulerAngles.y) * MountFlak.Gear;
                if (b.Wheels) { turnWheel.localRotation = Quaternion.Euler(0f, 0f, turned); tipWheel.localRotation = Quaternion.Euler(0f, 0f, tipped); right.localPosition = Right(m, turned); }
                if (boxes.Length == 0) return;

                if (w.reloading && !busy) since = 0f; busy = w.reloading; if (busy) since += Time.deltaTime;
                var p = busy ? FlakReload.At(since / Mathf.Max(.1f, w.configuration.reloadTime)) : new FlakPose { Box = true }; var down = hold.InverseTransformDirection(turn.up) * (-FlakReload.Off(p.Away) * b.BoxDrop); float aside = FlakReload.Out(p.Away) * b.BoxAside;
                for (int i = 0; i < boxes.Length; i++) { boxes[i].localPosition = down + new Vector3(i == 0 ? -aside : aside, 0f, 0f); if (boxes[i].gameObject.activeSelf != p.Box) boxes[i].gameObject.SetActive(p.Box); }
                var box = turn.InverseTransformPoint(boxes[0].TransformPoint(new Vector3(b.BoxX, b.BoxY, b.BoxZ))) + new Vector3(0f, 0f, -b.BoxReach); left.localPosition = Vector3.Lerp(Left(m, tipped), box, p.Hand);
            }
            catch (Exception e) { Off(e); }
        }
    }
}
