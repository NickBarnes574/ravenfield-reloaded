// A small turret with a fast gun, and a guided missile beside it, on any of our vehicles (Nick, 2 Jan 2027: Bradley and BMP-2; also meant for a heavy machine gun or a turret with one man).
// The weapon is the autocannon of the game's armored carrier: its automatic fire, loop of sound, reload and cameras stay. A vehicle made from something else gets a copy of it. The missile is the
// game's wire-guided one, with the look and the hit of our mounted launchers (MountModel.cs). Numbers: VehicleGun and VehicleMissile in VehicleCarriers.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        const string CannonTurret = "Autocannon Tower Parent";
        static bool TheirApc(GameObject prefab) { var v = prefab != null ? prefab.GetComponent<ArcadeCar>() : null; return v != null && v.name == "MUDSKIPPER" && prefab.transform.Find(CannonTurret) != null; }
        static GameObject GameApc() { var go = ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Apc]; if (!TheirApc(go)) throw new Exception("another kind of carrier: " + (go != null ? go.name : "none")); return go; }

        // Puts the turret, its gun and, if the vehicle has one, its launcher on this seat. near, far: gets what belongs to the two detail levels. Uses Ring, Trunnion, MuzzleZ, Sight, Up, Down and TurnSpeed.
        internal static MountedStabilizedTurret SmallTurret(VehicleSpec s, Vehicle v, Seat seat, Func<P3, Vector3> at, List<Renderer> near, List<Renderer> far)
        {
            var main = seat.weapons != null && seat.weapons.Length > 0 ? seat.weapons[0] as MountedStabilizedTurret : null; if (main == null || !main.bearingTransform.name.StartsWith(CannonTurret)) main = Bring(v, seat);
            var turn = main.bearingTransform; var tip = main.pitchTransform; var muzzle = main.configuration.muzzles[0]; var eye = main.aimCamera != null ? main.aimCamera.transform : null; var above = seat.thirdPersonCamera; var aboveAt = above != null ? above.transform.position : Vector3.zero;
            turn.position = at(s.Ring); turn.localRotation = Quaternion.identity; var chain = new List<Transform>(); for (var t = tip; t != null && t != turn; t = t.parent) chain.Insert(0, t); string lay = string.Join(", ", chain.Select(t => t.name + " " + t.localEulerAngles.ToString("0")).ToArray());
            var aboveTurn = above != null ? above.transform.rotation : Quaternion.identity; foreach (var t in chain) t.rotation = v.transform.rotation;      // from the top down, as in RoofGun: some of these joints lie on their back, and a parent turned afterwards takes the gun along. The barrel's end, set below, hid it: what the game turns the gun by looked at the ground, so no soldier could aim (0.85.20.612)
            tip.position = at(s.Trunnion); Plugin.Log.LogInfo("[Vehicles] " + s.Name + ": joints of its gun straightened: " + lay);
            muzzle.position = at(new P3(s.Trunnion.X, s.Trunnion.Y, s.MuzzleZ)); muzzle.rotation = v.transform.rotation; if (eye != null) { eye.position = at(s.Sight); eye.rotation = v.transform.rotation; } if (above != null) { above.transform.position = aboveAt + new Vector3(0f, .3f, -.6f); above.transform.rotation = aboveTurn; }
            main.displayName = s.MainGun.Name; main.useMaxTurnSpeed = true; main.maxTurnSpeed = s.TurnSpeed; main.clampX.enabled = s.Aside > 0f; main.clampX.min = -s.Aside; main.clampX.max = s.Aside; main.clampY.enabled = true; main.clampY.min = -s.Up; main.clampY.max = s.Down; if (s.Rockets) Rockets(s, main); else Fast(s.MainGun, main);

            var top = Empty("turret", turn, new Vector3(0f, -s.Ring.Y, 0f)); var gun = Empty("gun", tip, Vector3.zero);      // turret pieces have their y from the ground
            near.Add(Hang(s, "turret", top, Vector3.zero)); near.Add(Hang(s, "mantlet", gun, Vector3.zero)); near.Add(Hang(s, "barrel", gun, Vector3.zero)); far.Add(Hang(s, "far_turret", top, Vector3.zero)); far.Add(Hang(s, "far_barrel", gun, Vector3.zero));
            if (s.Rockets) { var r = Hang(s, "rocket", gun, Vector3.zero, "rockets"); if (r != null) r.GetComponent<MeshFilter>().sharedMesh = Loaded(s, GradModel.Full(s.Tubes.Length, 0, s.Tubes.Length)); near.Add(r); if (above != null) above.transform.position += new Vector3(0f, 1f, -2f); }      // he sees over the launcher
            if (s.MainGun.Muzzles != null) Muzzles(s.MainGun, main, v.transform);
            if (s.Radar) AntiAir(s, main, turn, top, eye, near, far);
            if (s.Missile == null) return main;
            var launcher = Empty("launcher", top, V(s.Missile.At)); near.Add(Hang(s, "launcher", launcher, Vector3.zero, "launcher look")); far.Add(Hang(s, "far_launcher", launcher, Vector3.zero)); seat.weapons = new MountedWeapon[] { main, Missile(s.Missile, main, v, launcher, at(s.Ring)) };
            return main;
        }

        // One muzzle for each barrel, each with the game's flash; they fire in turns.
        static void Muzzles(VehicleGun g, MountedStabilizedTurret w, Transform root)
        {
            var c = w.configuration; var first = c.muzzles[0]; var tip = w.pitchTransform; var all = new Transform[g.Muzzles.Length];
            for (int i = 0; i < all.Length; i++) { var m = i == 0 ? first : UnityEngine.Object.Instantiate(first.gameObject, first.parent).transform; if (i > 0) m.name = first.name + " " + (i + 1); all[i] = m; }
            for (int i = 0; i < all.Length; i++) { all[i].position = tip.position + root.rotation * V(g.Muzzles[i]); all[i].rotation = root.rotation; } c.muzzles = all; c.fireFromAllMuzzles = false;
        }

        // The Shilka's dish on its arms, and its sight: up to 85 degrees it would dive into the turret if it tipped with the guns, so the eye stays on the roof and only looks where they point (OwnTank.LateUpdate).
        internal const string RadarPiece = "radar", FarRadar = "far_radar", Gaze = "gaze";
        static void AntiAir(VehicleSpec s, MountedStabilizedTurret w, Transform turn, Transform top, Transform eye, List<Renderer> near, List<Renderer> far)
        {
            near.Add(Hang(s, "arms", top, Vector3.zero)); near.Add(Hang(s, "radar", top, V(s.RadarAt), RadarPiece)); far.Add(Hang(s, "far_radar", top, V(s.RadarAt), FarRadar));
            if (eye == null) return; var gaze = Empty(Gaze, turn, Vector3.zero); gaze.position = s.SightAxis.Y > 0f ? turn.position + V(s.SightAxis - s.Ring) : eye.position; gaze.rotation = eye.rotation; eye.SetParent(gaze, true); near.Add(Hang(s, "sight", gaze, Vector3.zero));      // one in front of his eye, in the open, tips with the gun and takes the eye along
        }
        // Its round, whole and with the radar broken: then it has no distance to burst at and has to hit. The same numbers as on our mounted anti-air guns (MountFlak.cs).
        static readonly Dictionary<string, GameObject[]> flak = new Dictionary<string, GameObject[]>();
        internal static GameObject AirRound(VehicleGun g, bool blind)
        {
            GameObject[] both; if (flak.TryGetValue(g.Name, out both) && both[0] != null && both[1] != null) return both[blind ? 1 : 0];
            var from = ActorManager.instance.defaultTurretPrefabs[(int)MountSlot.AntiAir]; var gun = from != null ? from.GetComponentInChildren<MountedStabilizedTurret>(true) : null; if (gun == null || gun.configuration.projectilePrefab.GetComponent<ProximityFuzeProjectile>() == null) throw new Exception("another kind of anti-air emplacement"); both = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                var round = both[i] = GunKit.CopyRound(gun.configuration.projectilePrefab, g.Name + (i == 1 ? " blind" : "")); var p = round.GetComponent<ProximityFuzeProjectile>(); var x = g.Shots; var q = p.configuration; q.damage = x.Damage; q.balanceDamage = x.Balance; q.impactForce = x.Push; q.speed = x.Speed;
                p.detonationDistance = i == 1 ? AntiAirRadar.BlindFuse : g.Fuse; p.distanceWobbleGain = .5f; p.autoExplodeDistance = g.Ends; p.autoAssignArmorDamage = false; p.armorDamage = Vehicle.ArmorRating.HeavyArms; var e = p.explosionConfiguration; e.damage = g.Blast; e.damageRange = e.balanceRange = g.BlastRange; e.infantryDamageMultiplier = g.Soldiers;
            }
            flak[g.Name] = both; return both[blind ? 1 : 0];
        }

        // The game's turret for a vehicle that is not made from its carrier.
        static MountedStabilizedTurret Bring(Vehicle v, Seat seat)
        {
            var from = GameApc(); var theirs = from.GetComponent<Vehicle>().seats[0]; var go = UnityEngine.Object.Instantiate(from.transform.Find(CannonTurret).gameObject, v.transform); go.name = CannonTurret;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            // Only the turret is copied, so what on it points at the rest of the carrier still points at the game's own. Its camera waits for somebody in that driver's seat before it works out its picture, and drew with an empty one:
            // a yellow haze, hundreds of "view frustum" lines, and the game crashed after a few seconds (BTR-80, 0.85.20.546). It listens to our seat now. The range finder wrote into the carrier's display.
            foreach (var x in go.GetComponentsInChildren<PlayerRecoilCamera>(true)) { x.activePlayerSeat = seat; x.cameraHud = null; } foreach (var x in go.GetComponentsInChildren<Rangefinder>(true)) UnityEngine.Object.DestroyImmediate(x);
            var thrown = go.transform.Find(Thrown); if (thrown != null) { if (v.activateOnDeath != null) v.activateOnDeath = v.activateOnDeath.Concat(new[] { thrown.gameObject }).ToArray(); }
            var w = go.GetComponentsInChildren<MountedStabilizedTurret>(true).First(); seat.weapons = new MountedWeapon[] { w }; seat.type = theirs.type; seat.camera = w.aimCamera; var above = Mounts.Find(go.transform, "TP Camera"); seat.thirdPersonCamera = above != null ? above.GetComponent<Camera>() : null;
            v.disableOnDeath = (v.disableOnDeath ?? new GameObject[0]).Concat(new[] { go }).ToArray(); return w;
        }
        const string Thrown = "Autocannon_Tower Destroyed";      // what the game throws off in its place

        static void Fast(VehicleGun g, MountedStabilizedTurret w)
        {
            var x = g.Shots; var c = w.configuration; var sound = w.GetComponent<AudioSource>(); if (sound != null) sound.pitch *= x.Rpm * c.cooldown / 60f;      // the loop has the game's own rate in it
            if (g.Fuse > 0f)
            {
                c.projectilePrefab = AirRound(g, false); MountFlaks.Chatter(w, x.Rpm, g.Spin > 0f); c.applyHeat = false; c.diffAir = c.diffAirFastMover = Weapon.Difficulty.Easy;
                c.effAir = c.effAirFastMover = Weapon.Effectiveness.Preferred; c.effUnarmored = c.effInfantry = c.effInfantryGroup = Weapon.Effectiveness.Yes; c.effArmored = Weapon.Effectiveness.No;      // aircraft first, then whoever comes near; its shells do nothing to a tank
            }
            else if (g.Shells)
            {
                var round = GunKit.CopyRound(c.projectilePrefab, g.Name); var p = round.GetComponent<ExplodingProjectile>(); if (p == null) throw new Exception("another kind of round: " + round.name);
                var q = p.configuration; q.damage = x.Damage; q.balanceDamage = x.Balance; q.impactForce = x.Push; q.speed = x.Speed; q.dropoffEnd = x.Far; q.damageDropOff = GunKit.Falling(x); p.explosionConfiguration.damage = g.Blast; p.explosionConfiguration.damageRange = g.BlastRange; c.projectilePrefab = round;
                c.effArmored = Weapon.Effectiveness.Yes; c.effUnarmored = Weapon.Effectiveness.Preferred;
            }
            else { Mounts.Bullets(new MountSpec { Id = g.Name, Name = g.Name, Shots = x }, w); if (!x.Hard) MountFlaks.Chatter(w, x.Rpm); c.effArmored = x.Hard ? Weapon.Effectiveness.Yes : Weapon.Effectiveness.No; c.effUnarmored = Weapon.Effectiveness.Yes; }
            c.auto = x.Auto; c.cooldown = 60f / x.Rpm; c.ammo = x.Rounds; c.spareAmmo = x.Spare; c.reloadTime = x.Reload; c.effectiveRange = x.Reach; c.aimFov = g.AimFov;
        }

        // The second weapon of the same seat. It turns something invisible in step with the gun (OwnTank), because the game steers each of a seat's weapons by itself; what counts is its muzzle, on the launcher.
        static MountedStabilizedTurret Missile(VehicleMissile m, MountedStabilizedTurret main, Vehicle v, Transform launcher, Vector3 ring)
        {
            var mount = MountSpec.All.First(x => x.Id == m.Mount); var go = UnityEngine.Object.Instantiate(ActorManager.instance.defaultTurretPrefabs[(int)MountSlot.AntiTank], v.transform); go.name = "Reloaded missile " + m.Name; go.SetActive(true);
            var w = go.GetComponentInChildren<MountedStabilizedTurret>(true); if (w == null || w.bearingTransform == null || w.pitchTransform == null) throw new Exception("another kind of missile launcher: " + go.name);
            MountTubes.Numbers(mount, w); var muzzle = Empty("missile muzzle", launcher, V(m.Muzzle)); w.configuration.muzzles = new[] { muzzle };
            foreach (var seat in go.GetComponentsInChildren<Seat>(true)) UnityEngine.Object.DestroyImmediate(seat.gameObject); var car = go.GetComponent<Vehicle>(); if (car != null) UnityEngine.Object.DestroyImmediate(car);
            foreach (var x in go.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(x.gameObject); foreach (var x in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(x); foreach (var x in go.GetComponentsInChildren<MeshRenderer>(true)) x.enabled = false;
            go.transform.position = ring; go.transform.rotation = v.transform.rotation; w.bearingTransform.localPosition = Vector3.zero; w.bearingTransform.localRotation = Quaternion.identity; w.pitchTransform.localPosition = Vector3.zero; w.pitchTransform.localRotation = Quaternion.identity;
            w.displayName = m.Name; w.aimCamera = main.aimCamera; w.overrideCamera = null; w.clampX = main.clampX; w.clampY = main.clampY; w.clampNotch = new MountedStabilizedTurret.ClampYNotch[0]; w.useMaxTurnSpeed = true; w.maxTurnSpeed = main.maxTurnSpeed;
            var c = w.configuration; c.ammo = m.Rounds; c.reloadTime = m.Reload; c.cooldown = 2f; c.effArmored = Weapon.Effectiveness.Preferred; c.effUnarmored = Weapon.Effectiveness.No;      // soldiers use it on what has armor, the gun on everything else
            return w;
        }

        // ---------- the carrier's seats ----------
        // The driver has the gun; the game's second turret goes unless there is a gun of ours on the roof; the others sit in the back where the numbers say, and get out behind it.
        static void Benches(VehicleSpec s, Vehicle v, Func<P3, Vector3> at)
        {
            var root = v.transform; bool roof = s.RoofGunMount != null; var rider = v.seats[2];
            if (!roof) { var x = v.seats[1]; var w = x.weapons.Length > 0 ? x.weapons[0] as MountedStabilizedTurret : null; x.weapons = new MountedWeapon[0]; x.type = rider.type; x.camera = rider.camera; x.thirdPersonCamera = null; x.hud = null; if (w != null) UnityEngine.Object.DestroyImmediate(w.bearingTransform.gameObject); }
            if (s.MainGun == null) { var x = v.seats[0]; var w = x.weapons.Length > 0 ? x.weapons[0] as MountedStabilizedTurret : null; x.weapons = new MountedWeapon[0]; x.type = rider.type; x.camera = rider.camera; x.thirdPersonCamera = null; x.hud = null; if (w != null) { var gone = w.bearingTransform.gameObject; v.disableOnDeath = v.disableOnDeath.Where(g => g != gone).ToArray(); v.activateOnDeath = v.activateOnDeath.Where(g => g != null && !g.transform.IsChildOf(gone.transform)).ToArray(); UnityEngine.Object.DestroyImmediate(gone); } }
            if (s.MainGun == null) Eyes(v.seats[0], rider.camera, root, at(s.DriverEye));
            var gunner = roof ? v.seats[1] : null; var seats = v.seats.Where(x => x != gunner).ToList(); while (seats.Count < s.Seats.Length) { var x = UnityEngine.Object.Instantiate(rider.gameObject, root).GetComponent<Seat>(); x.name = "Passenger Seat (" + seats.Count + ")"; seats.Add(x); }
            var middle = at(new P3(0f, 1.3f, 0f)); var around = new Vector3(s.Wide + .7f, 2.2f, s.Long + .6f);
            for (int i = 0; i < seats.Count; i++)
            {
                bool used = i < s.Seats.Length; seats[i].gameObject.SetActive(used); if (!used) continue; var x = seats[i]; var p = s.Seats[i]; x.transform.position = at(p); x.transform.rotation = Quaternion.Euler(0f, s.SeatTurn != null ? s.SeatTurn[i] : 0f, 0f); var back = Quaternion.Inverse(x.transform.rotation);
                x.exitOffset = back * (i == 0 ? new Vector3(-(s.Wide / 2f + .7f) - p.X, 0f, 0f) : new Vector3((p.X < 0f ? -.5f : .5f) - p.X, 0f, -s.Long / 2f - .9f - .5f * ((i - 1) % 3) - p.Z));
                var door = x.GetComponent<BoxCollider>(); if (door != null) { var size = back * around; door.center = back * (middle - x.transform.position); door.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)); }      // you can get in from everywhere around it, as with the game's
            }
            var list = seats.Take(s.Seats.Length).ToList(); if (roof) list.Insert(1, gunner); v.seats = list;
        }

        // Whoever drives an anti-air vehicle with an open turret sits in that turret: seen, turning with it, both hands at the gun, and not behind armor (as RoofGun). Where he gets out is kept beside the hull by OwnTank.
        internal static void InTurret(VehicleSpec s, Vehicle v, Transform turn, Func<P3, Vector3> at)
        {
            var x = v.seats[0]; x.transform.SetParent(turn, false); x.transform.position = at(s.Seats[0]); x.transform.rotation = Quaternion.identity; x.enclosed = false; x.animation = Seat.SitAnimation.Chair; x.soundMuffle = Seat.SoundMuffle.Off;
            var door = x.GetComponent<BoxCollider>(); if (door != null) { float side = (s.Wide + s.Long) / 2f + .7f; door.center = at(new P3(s.Ring.X, 1.3f, s.Ring.Z)) - x.transform.position; door.size = new Vector3(side, 2.2f, side); }      // it turns with him, so it is as long as wide
            var flat = new Quaternion(-.7071f, 0f, 0f, .7071f); var g = s.Grips; x.handTargetL = Empty("hand L", turn, Vector3.zero); x.handTargetR = Empty("hand R", turn, Vector3.zero);
            x.handTargetL.position = at(new P3(-g.X - MountSpec.WristOut, g.Y, g.Z - MountSpec.WristBack)); x.handTargetR.position = at(new P3(g.X + MountSpec.WristOut, g.Y, g.Z - MountSpec.WristBack)); x.handTargetL.rotation = flat * new Quaternion(.5f, -.5f, .5f, .5f); x.handTargetR.rotation = flat * new Quaternion(.5f, .5f, -.5f, .5f);      // as the M167's
            if (x.camera != null) x.camera.nearClipPlane = .1f;      // his sight is a hand's breadth before his eye
        }

        // A driver without a gun: the game's riders see the carrier from behind, with a camera that turns with the player. He gets one of those as his outside view, and one at his own place, looking around in the same way.
        static void Eyes(Seat x, Camera riders, Transform root, Vector3 eye)
        {
            x.type = Seat.Type.FreelookUnarmed; x.camera = null; x.thirdPersonCamera = null; if (riders == null) return;      // both hands on the sticks
            var place = Empty("driver's eye", root, Vector3.zero); place.position = eye; place.rotation = root.rotation;
            var inside = UnityEngine.Object.Instantiate(riders.gameObject, place); inside.name = "Reloaded driver camera"; inside.transform.localPosition = Vector3.zero; inside.transform.localRotation = Quaternion.identity; x.camera = inside.GetComponent<Camera>(); if (inside.GetComponent<ThirdPersonCameraLook>() == null) inside.AddComponent<ThirdPersonCameraLook>();
            var shows = inside.GetComponent<CameraOverrideRenderOptions>(); if (shows != null) UnityEngine.Object.DestroyImmediate(shows);      // what a view from outside draws, such as himself
            x.camera.nearClipPlane = .1f; x.camera.enabled = false;
            var behind = UnityEngine.Object.Instantiate(riders.gameObject, riders.transform.parent); behind.name = "Reloaded driver camera behind"; behind.transform.localPosition = riders.transform.localPosition; behind.transform.localRotation = riders.transform.localRotation; x.thirdPersonCamera = behind.GetComponent<Camera>(); x.thirdPersonCamera.enabled = false;
        }

        // Driving: as a tank turns, with its own push. It swims as the game's does.
        static void OnTracks(VehicleSpec s, ArcadeCar v)
        {
            v.tankTurning = true; v.acceleration = s.Push; v.reverseAcceleration = s.PushBack; v.baseTurnTorque = s.TurnPush; v.speedTurnTorque = .01f; v.topSpeed = s.Push * 1.2f; v.slideDrag = 7f; v.brakeDrag = .8f; v.driftByBrake = false; if (s.ThinSides) v.armorDamagedBy = Vehicle.ArmorRating.HeavyArms;
            var wheels = v.GetComponentsInChildren<CarWheel>(true); float front = s.Wheels[0] + .1f, back = s.Wheels[s.Wheels.Length - 1] - .1f, most = wheels.Max(w => Mathf.Abs(w.transform.localPosition.z));
            foreach (var w in wheels)
            {
                w.suspensionHeight = .3f; w.wheelRadius = .5f; float rest = (1f - 9.81f / (wheels.Length * w.suspensionAcceleration)) * (w.suspensionHeight + w.wheelRadius), z = w.transform.localPosition.z / most;      // how long spring and wheel are under its weight
                w.transform.localPosition = new Vector3(Mathf.Sign(w.transform.localPosition.x) * s.TrackX, rest - w.suspensionHeight - Ground, z > 0f ? z * front : -z * back); w.turnAngle = 0f;
            }
            var floats = v.GetComponent<FloatingRigidbody>(); if (floats != null) foreach (var t in floats.floatingSamplers) if (t != null) t.localPosition = new Vector3(t.localPosition.x, .1f, t.localPosition.z);      // our hull lies higher over the game's zero
        }
    }
}
