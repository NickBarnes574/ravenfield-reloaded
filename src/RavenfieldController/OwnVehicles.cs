// Our own vehicles on our own maps, in place of the game's (Nick, 1 and 2 Jan 2027), with damage by part. The M1 Abrams is the first, the T-72 is the enemy's; docs/VEHICLES.md is the recipe.
// Cars (Humvee, UAZ, Willys jeep): OwnCars.cs, on the game's jeep. The Willys with a gun ("jeepgun") is there for maps that ask for it: your side's jeep with a gun is the Humvee.
// Trucks (LMTV, Ural-4320): cars with three axles at most and twelve seats. The Ural has the place of the enemy's jeep without a gun; the LMTV comes with a squad too big for a car (ImInsertionDrive) and where a map asks for "lmtv".
// The game's tank stays underneath: driving, its two seats, sound, heat, what soldiers know about it. We copy its prefab once, take its look and its
// colliders off and put ours on. Rules and numbers: VehicleParts.cs. Single player, as all our own things.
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
        static readonly Dictionary<string, GameObject> made = new Dictionary<string, GameObject>();
        static readonly HashSet<string> failed = new HashSet<string>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> burnt = new Dictionary<string, Material>();
        internal static readonly Dictionary<Vehicle, OwnParts> Live = new Dictionary<Vehicle, OwnParts>();
        internal const float Ground = .96f;      // how deep under the game's own zero its tank stands on the ground: wheels at -.55, radius .47, sunk in a little by its weight
        internal const int Layer = Vehicle.LAYER;

        static bool Here { get { return GunKit.On && GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry); } }
        static bool Theirs(GameObject prefab) { var v = prefab != null ? prefab.GetComponent<ArcadeCar>() : null; return v != null && v.tankTurning && v.name == "RHINO"; }

        // Which of the game's this is, among those we have our own for.
        static bool KindOf(GameObject prefab, out VehicleSpawner.VehicleSpawnType type) { type = VehicleSpawner.VehicleSpawnType.Tank; if (Theirs(prefab)) return true; type = VehicleSpawner.VehicleSpawnType.Apc; if (TheirApc(prefab)) return true; type = VehicleSpawner.VehicleSpawnType.JeepMachineGun; if (TheirJeep(prefab, true)) return true; type = VehicleSpawner.VehicleSpawnType.TransportHelicopter; if (TheirHeli(prefab, TheirTransport)) return true; type = VehicleSpawner.VehicleSpawnType.AttackHelicopter; if (TheirHeli(prefab, TheirAttack)) return true; type = VehicleSpawner.VehicleSpawnType.Quad; if (TheirQuad(prefab)) return true; type = VehicleSpawner.VehicleSpawnType.Rhib; if (TheirRhib(prefab)) return true; type = VehicleSpawner.VehicleSpawnType.Jeep; return TheirJeep(prefab, false); }
        // What a side gets for it; null = the game's. Later vehicles: by side and kind here.
        static VehicleSpec For(int team, VehicleSpawner.VehicleSpawnType type)
        {
            var of = Here ? VehicleLooks.For(type.ToString(), team == GameManager.PlayerTeam(), Snow) : null; return of == null || of.Length == 0 ? null : of[UnityEngine.Random.Range(0, of.Length)];      // a side with more than one of a kind gets any of them
        }
        // For the lists: those of ours that your side can get for this one of the game's; null = none, the game's stays.
        internal static VehicleSpec[] Instead(GameObject prefab) { VehicleSpawner.VehicleSpawnType type; if (!Here || !KindOf(prefab, out type)) return null; var of = VehicleLooks.For(type.ToString(), true, Snow); return of.Length > 0 ? of : null; }
        // The same for the menus, before a map is chosen: what that side meets on our maps. Snowmobiles are left out, only a map with snow has them.
        internal static VehicleSpec[] Meets(GameObject prefab, bool yours) { VehicleSpawner.VehicleSpawnType type; if (!GunKit.On || !KindOf(prefab, out type)) return null; var of = VehicleLooks.For(type.ToString(), yours, false); return of.Length > 0 ? of : null; }
        // Which of ours a prefab or a vehicle is; null = none of ours.
        internal static VehicleSpec SpecOf(GameObject go) { var t = go != null ? go.GetComponent<OwnParts>() : null; return t != null ? VehicleSpec.Of(t.Id) : null; }
        internal static VehicleSpec SpecOf(Vehicle v) { return v != null ? SpecOf(v.gameObject) : null; }
        // For a prefab picked from a list, by whatever makes a vehicle past the game's spawners: the vehicle spawner and the drops (your side), convoys and support (the enemy's).
        internal static GameObject Ours(GameObject prefab) { return Ours(prefab, GameManager.PlayerTeam()); }
        internal static GameObject Ours(GameObject prefab, int team) { VehicleSpawner.VehicleSpawnType type; if (!KindOf(prefab, out type)) return prefab; var s = For(team, type); return (s != null ? Prefab(s) : null) ?? prefab; }
        // For a map that wants one certain vehicle, by the id of its VehicleSpec; null = there is none (yet), or not here. Called by the map plugin through reflection, so keep the name.
        internal static GameObject Named(string id) { var s = VehicleSpec.Of(id); return s != null && Here ? Prefab(VehicleKits.Chosen(s)) : null; }

        internal static GameObject Prefab(VehicleSpec s)
        {
            GameObject go; if (failed.Contains(s.Key)) return s.Build != null ? Prefab(VehicleSpec.Of(s.Id)) : null; if (made.TryGetValue(s.Key, out go) && go != null) return go;
            try { return made[s.Key] = Make(s); }
            catch (Exception e) { failed.Add(s.Key); Plugin.Log.LogWarning("[Vehicles] " + s.Name + (s.Build != null ? " stays standard, its build " + s.Key + " doesn't work: " : " stays the game's: ") + e); return s.Build != null ? Prefab(VehicleSpec.Of(s.Id)) : null; }
        }

        // Those the vehicle spawner lists, made one at a time while the pause menu is open: its first opening took half a second (2 Jan 2027).
        static VehicleSpec[] listed;
        internal static void Warm()
        {
            if (Time.frameCount % 3 != 0 || !Here || IngameMenuUi.instance == null || !IngameMenuUi.IsOpen()) return;
            bool snow = Snow; if (listed == null || listedSnow != snow) { listedSnow = snow; listed = Enum.GetNames(typeof(VehicleSpawner.VehicleSpawnType)).SelectMany(k => VehicleLooks.For(k, true, snow)).Concat(new[] { VehicleSpec.Lmtv }).Distinct().ToArray(); }
            foreach (var l in listed) { var s = VehicleKits.Chosen(l); GameObject go; if (failed.Contains(s.Key) || made.TryGetValue(s.Key, out go) && go != null) continue; Prefab(s); return; }
        }
        static bool listedSnow;

        // ---------- pieces ----------
        // By the file they come from and the paint, so the builds of one vehicle share what they have in common. origin: which file a mesh came from, for the soot on a wreck.
        static readonly Dictionary<Mesh, string> origin = new Dictionary<Mesh, string>();
        internal static Mesh Piece(VehicleSpec s, string name)
        {
            string file; if (!s.Locate(ref name, out file)) return null; string key = file + "/" + name + (GunKit.VehicleCamo(s.Paint) ? "+" + s.Paint : ""); Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m;
            if (!GunKit.HasPiece(file, name)) return null; m = GunKit.VehiclePiece(file, name, s.Paint); origin[m] = file; return meshes[key] = m;
        }
        internal static Material Look(VehicleSpec s, string piece = "hull") { string file; return GunKit.VehiclePaint(s.Locate(ref piece, out file) ? file : s.Model, s.Paint); }
        internal static Material Burnt(VehicleSpec s, Mesh of = null)
        {
            string file; if (of == null || !origin.TryGetValue(of, out file)) file = s.Model; string key = file + "+" + s.Paint; Material m; if (burnt.TryGetValue(key, out m) && m != null) return m; const float k = .22f;      // the same colors through soot
            return burnt[key] = new Material(GunKit.VehiclePaint(file, s.Paint)) { name = "Reloaded burnt " + key, color = new Color { r = k, g = k, b = k, a = 1f } };
        }
        internal static Transform Empty(string name, Transform on, Vector3 at) { var t = new GameObject("Reloaded " + name) { layer = Layer }.transform; t.SetParent(on, false); t.localPosition = at; return t; }
        internal static Renderer Hang(VehicleSpec s, string piece, Transform on, Vector3 at, string name = null)
        {
            var mesh = Piece(s, piece); if (mesh == null) return null; var t = Empty(name ?? piece.TrimStart('+'), on, at);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = Look(s, piece); return r;
        }
        static BoxCollider Box(string name, Transform on, float x0, float x1, float y0, float y1, float z0, float z1, PhysicMaterial slip, bool pass = false)
        {
            var t = Empty(name, on, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f)); var c = t.gameObject.AddComponent<BoxCollider>(); c.size = new Vector3(x1 - x0, y1 - y0, z1 - z0); c.sharedMaterial = slip; c.isTrigger = pass; return c;
        }
        internal static Vector3 V(P3 p) { return new Vector3(p.X, p.Y, p.Z); }

        // ---------- the prefab ----------
        static GameObject Make(VehicleSpec s)
        {
            if (s.Bike != null) return MakeBike(s); if (s.Sled) return MakeSled(s); if (s.Boat) return MakeBoat(s); if (s.Car) return MakeCar(s); if (s.Heli != null) return MakeHeli(s);
            var from = s.Carrier ? GameApc() : ActorManager.instance.defaultVehiclePrefabs[(int)VehicleSpawner.VehicleSpawnType.Tank]; if (!s.Carrier && !Theirs(from)) throw new Exception("another kind of tank: " + (from != null ? from.name : "none"));
            var go = GunKit.CopyRound(from, s.Name); go.name = "Reloaded " + s.Name; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;      // kept switched off; at zero, so that places in the world are places on the tank
            try { Dress(s, go); return go; } catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        static void Dress(VehicleSpec s, GameObject go)
        {
            var root = go.transform; var v = go.GetComponent<ArcadeCar>(); var main = v.seats[0].weapons[0] as MountedStabilizedTurret; var roof = v.seats[1].weapons[0] as MountedStabilizedTurret; bool small = s.Carrier;
            if (main == null || roof == null || main.bearingTransform == null || roof.pitchTransform == null) throw new Exception("its guns are not where we know them");
            Func<P3, Vector3> at = p => root.TransformPoint(new Vector3(p.X, p.Y - Ground, p.Z));

            // Its look and its colliders off; what lies on the ground when it is a wreck stays.
            var slip = (root.Find("Collider") != null ? root.Find("Collider").GetComponent<Collider>() : null)?.sharedMaterial;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r is MeshRenderer || r is SkinnedMeshRenderer) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; }
            var wreck = root.Find("Collider High Friction Bottom"); var gunBox = Mounts.Find(roof.pitchTransform, "Cylinder_020");
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c.GetComponent<Seat>() == null && c.transform != wreck && c.transform != gunBox) UnityEngine.Object.DestroyImmediate(c);
            if (wreck != null) { wreck.localPosition = new Vector3(0f, .5f - Ground, 0f); var b = wreck.GetComponent<BoxCollider>(); if (b != null) { b.center = Vector3.zero; b.size = new Vector3(s.Wide - .16f, .95f, s.Long - 1.52f); } }
            else { var b = Box("wreck box", root, -s.Wide / 2f + .08f, s.Wide / 2f - .08f, .03f - Ground, .9f - Ground, -s.Long / 2f + .76f, s.Long / 2f - .76f, null).gameObject; b.SetActive(false); v.activateOnDeath = v.activateOnDeath.Concat(new[] { b }).ToArray(); }      // the carrier's springs are gone then: this keeps it off the ground
            v.teamColorMaterials = new MaterialTarget[0]; v.name = s.Name; v.maxHealth = s.Health; v.avoidanceSize = new Vector2(s.Wide / 2f + .12f, s.Long / 2f + .14f); v.ramSize = new Vector3(s.Wide / 2f + .02f, .8f, s.Long / 2f - .16f);

            var body = Empty("body", root, new Vector3(0f, -Ground, 0f)); var near = new List<Renderer>(); var far = new List<Renderer>(); Transform turn = null, top = null, gun = null, launcher = null;
            if (small)
            {
                Benches(s, v, at); OnTracks(s, v); main = s.MainGun != null ? SmallTurret(s, v, v.seats[0], at, near, far) : null; if (main != null) { turn = main.bearingTransform; top = turn.Find("Reloaded turret"); gun = main.pitchTransform.Find("Reloaded gun"); launcher = top.Find("Reloaded launcher"); if (s.OpenTurret) InTurret(s, v, turn, at); }
            }
            else
            {
            // Where it turns, tips, fires from and looks out. The camera above it keeps its place behind the turret.
            turn = main.bearingTransform; var tip = main.pitchTransform; var muzzle = main.configuration.muzzles[0]; var eye = main.aimCamera != null ? main.aimCamera.transform : null; var above = v.seats[0].thirdPersonCamera; var aboveAt = above != null ? above.transform.position : Vector3.zero;
            turn.position = at(s.Ring); turn.localRotation = Quaternion.identity; tip.position = at(s.Trunnion); tip.localRotation = Quaternion.identity; muzzle.position = at(new P3(s.Trunnion.X, s.Trunnion.Y, s.MuzzleZ)); if (eye != null) eye.position = at(s.Sight); if (above != null) above.transform.position = aboveAt + new Vector3(0f, .4f, -1.2f);
            if (Vector3.Angle(muzzle.forward, root.forward) > 1f) throw new Exception("its gun points elsewhere");
            main.displayName = s.GunName; main.maxTurnSpeed = s.TurnSpeed; main.clampY.enabled = true; main.clampY.min = -s.Up; main.clampY.max = s.Down;
            top = Empty("turret", turn, new Vector3(0f, -s.Ring.Y, 0f)); gun = Empty("gun", tip, Vector3.zero);      // turret pieces have their y from the ground
            foreach (var n in new[] { "turret", "panel0", "panel1", "hole" }) near.Add(Hang(s, n, top, Vector3.zero)); var hole = top.Find("Reloaded hole"); if (hole != null) hole.gameObject.SetActive(false);
            near.Add(Hang(s, "mantlet", gun, Vector3.zero)); near.Add(Hang(s, "barrel", gun, Vector3.zero)); far.Add(Hang(s, "far_turret", top, Vector3.zero)); far.Add(Hang(s, "far_barrel", gun, Vector3.zero));
            }
            if (main != null) main.clampNotch = new[] { new MountedStabilizedTurret.ClampYNotch { type = MountedStabilizedTurret.ClampYNotch.Type.AffectMax, bearingAngle = 180f, notchWidth = 32f, notchSlopeWidth = 14f, notchHeight = s.Down - 1f } };      // it can't point down over the engine deck

            // ---- our look
            foreach (var n in new[] { "hull", "grilles", "grilles_burnt" }) near.Add(Hang(s, n, body, Vector3.zero)); body.Find("Reloaded grilles_burnt").gameObject.SetActive(false);
            var ringHole = Hang(s, "ringhole", body, Vector3.zero); if (ringHole != null) { near.Add(ringHole); ringHole.gameObject.SetActive(false); }
            near.Add(Hang(s, "hatch", body, V(s.Hatch))); var head = Hang(s, "head", body, V(s.Head) - new Vector3(0f, .1f, 0f)); near.Add(head);
            for (int i = 0; i < s.Windows.Length; i++) near.Add(Hang(s, "glass" + i, body, Vector3.zero));
            foreach (var side in new[] { "L", "R" })
            {
                float x = side == "L" ? -s.TrackX : s.TrackX; for (int i = 0; i < s.Skirts; i++) near.Add(Hang(s, "skirt" + side + i, body, Vector3.zero)); near.Add(Hang(s, "track0", body, new Vector3(x, 0f, 0f), "track" + side));
                for (int i = 0; i < s.Wheels.Length; i++) near.Add(Hang(s, "wheel", body, new Vector3(x, s.WheelY, s.Wheels[i]), "wheel" + side + i)); near.Add(Hang(s, "idler", body, new Vector3(x, s.IdlerY, s.IdlerZ), "idler" + side)); near.Add(Hang(s, "sprocket", body, new Vector3(x, s.SprocketY, s.SprocketZ), "sprocket" + side));
            }
            far.Add(Hang(s, "far_hull", body, Vector3.zero)); if (s.Rear != null) for (int i = 0; i < s.Rear.Length; i++) near.Add(Hang(s, "rear" + i, body, V(s.Rear[i])));
            var lod = go.AddComponent<LODGroup>(); lod.localReferencePoint = new Vector3(0f, .4f, 0f); lod.size = 8f;      // the far one from about 125 m

            // ---- what a shot and the world meet
            foreach (var b in s.Boxes) { var on = b.On == VehicleOn.Hull ? body : b.On == VehicleOn.Turret ? top : b.On == VehicleOn.Launcher ? launcher : gun; if (on == null) continue; var c = Box(b.Name, on, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, slip, b.Pass); if (b.Tilt != 0f) c.transform.localRotation = Quaternion.Euler(b.Tilt, 0f, 0f); }
            Box("head box", head != null ? head.transform : body, -.2f, .2f, -.05f, .3f, -.2f, .2f, slip, true); if (head != null) head.gameObject.SetActive(false);

            // Its springs where our tracks are.
            if (!small) foreach (var w in go.GetComponentsInChildren<CarWheel>(true)) { var p = w.transform.localPosition; p.x = Mathf.Sign(p.x) * s.TrackX; p.z *= .98f; w.transform.localPosition = p; }

            // Smoke and fire over the engine, and a second fire for the ammunition.
            foreach (var p in new[] { v.smokeParticles, v.fireParticles }) if (p != null) p.transform.position = at(s.Smoke);
            if (v.fireParticles != null) { var f = UnityEngine.Object.Instantiate(v.fireParticles.gameObject, top ?? body); f.name = "Reloaded ammunition fire"; f.transform.position = at(s.AmmoFire); foreach (var a in f.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.DestroyImmediate(a); }

            if (turn == null) { } else if (s.TurretFlies) Flying(s, v); else
            {
                // Its turret stays on when it is destroyed: the ammunition has its own way out.
                v.disableOnDeath = v.disableOnDeath.Where(g => g != null && g.transform != turn).ToArray(); v.activateOnDeath = v.activateOnDeath.Where(g => g != null && g.name != "Tower Death" && g.name != Thrown).ToArray(); var death = Mounts.Find(root, "Tower Death") ?? Mounts.Find(root, Thrown); if (death != null) death.gameObject.SetActive(false);
            }
            if (s.RoofGunMount != null) RoofGun(s, v, roof, root, at, gunBox, s.Cupola ? s.Ring : s.RoofGunner);
            if (s.Cupola)      // the ring around that gun, with its plates, turns with it
            {
                top = Empty("turret", roof.bearingTransform, Vector3.zero); top.position = at(new P3(s.Ring.X, 0f, s.Ring.Z)); near.Add(Hang(s, "turret", top, Vector3.zero)); far.Add(Hang(s, "far_turret", top, Vector3.zero));
                foreach (var b in s.Boxes) if (b.On == VehicleOn.Turret) Box(b.Name, top, b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1, slip, b.Pass);
            }
            lod.SetLODs(new[] { new LOD(.055f, near.Where(r => r != null).ToArray()), new LOD(.0035f, far.Where(r => r != null).ToArray()) });
            v.disableOnDeath = v.disableOnDeath.Where(g => g != null).ToArray(); v.activateOnDeath = v.activateOnDeath.Where(g => g != null).ToArray();      // a piece we took away would stop the game halfway
            go.AddComponent<OwnTank>().Id = s.Id;
            Plugin.Log.LogInfo("[Vehicles] " + s.Name + " ready, " + near.Where(r => r != null && r.gameObject.activeSelf).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " triangles near, " + far.Where(r => r != null).Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3) + " far, shots meet trigger boxes: " + Physics.queriesHitTriggers);
        }

        // The game's turret that is thrown off, with our look.
        static void Flying(VehicleSpec s, Vehicle v)
        {
            var death = v.activateOnDeath.FirstOrDefault(g => g != null && (g.name == "Tower Death" || g.name == Thrown)); if (death == null) return; var t = death.transform; t.position = ((MountedStabilizedTurret)v.seats[0].weapons[0]).bearingTransform.position; t.rotation = Quaternion.identity;
            foreach (var n in new[] { "turret", "mantlet", "barrel", "launcher" }) { var r = Hang(s, n, t, n == "launcher" ? V(s.Missile != null ? s.Missile.At : new P3()) - new Vector3(0f, s.Ring.Y, 0f) : n == "turret" ? new Vector3(0f, -s.Ring.Y, 0f) : V(s.Trunnion - s.Ring)); if (r != null) r.sharedMaterial = Burnt(s); }
            float r_ = s.Carrier ? .8f : 1.3f; Box("thrown box", t, -r_, r_, .1f, s.Carrier ? .45f : .85f, -r_, r_, null);
        }

        // Our mounted gun on the roof, and a man who stands in the hatch behind it: seen, and not behind armor.
        // axis: what it turns about.
        static void RoofGun(VehicleSpec s, Vehicle v, MountedStabilizedTurret w, Transform root, Func<P3, Vector3> at, Transform gunBox, P3 axis)
        {
            var m = MountSpec.All.First(x => x.Id == s.RoofGunMount); var seat = v.seats[1]; var turn = w.bearingTransform; var tip = w.pitchTransform; var pivot = new P3(axis.X, s.RoofGun.Y - m.Bore, axis.Z); bool inside = w.transform.IsChildOf(tip) && w.transform != tip; var above = inside && seat.thirdPersonCamera != null ? seat.thirdPersonCamera.transform : null; var aboveAt = above != null ? above.position - tip.position : Vector3.zero; var aboveTurn = above != null ? above.rotation : Quaternion.identity;      // the carrier's weapon hangs on what it tips, the others' carry it
            if (turn != w.transform && turn.IsChildOf(w.transform)) { w.transform.rotation = Quaternion.identity; w.transform.position = at(pivot); } turn.position = at(pivot); turn.rotation = Quaternion.identity; w.transform.rotation = Quaternion.identity; w.transform.position = turn.position; var chain = new List<Transform>(); for (var t = tip; t != null && t != w.transform && t != turn; t = t.parent) chain.Insert(0, t); foreach (var t in chain) t.rotation = Quaternion.identity;      // from the top down: a parent turned afterwards would take the gun along, and his eye and hands, placed by it below, would be a quarter turn off once the game has straightened it (he saw only the roof, 0.85.20.530)
            tip.position = at(new P3(s.RoofGun.X, s.RoofGun.Y - m.Bore, s.RoofGun.Z)); if (inside) { w.transform.rotation = Quaternion.identity; w.transform.position = tip.position; w.configuration.muzzles[0].rotation = Quaternion.identity; } if (above != null) { above.position = tip.position + aboveAt; above.rotation = aboveTurn; } if (gunBox != null) { gunBox.localPosition = new Vector3(0f, m.Bore, 0f); var b = gunBox.GetComponent<BoxCollider>(); if (b != null) { b.center = Vector3.zero; b.size = new Vector3(.2f, .2f, .2f); } }

            // His place turns with the gun. The box you look at to get in stays over the whole turret.
            seat.transform.SetParent(turn, false); seat.transform.position = at(s.RoofGunner); seat.transform.rotation = Quaternion.identity; var door = seat.GetComponent<BoxCollider>(); if (door != null) { door.center = new Vector3(-s.RoofGunner.X, .6f, 0f); door.size = new Vector3(3f, 1.8f, 3.4f); }
            seat.enclosed = false; seat.animation = Seat.SitAnimation.Standing; seat.hud = null; seat.soundMuffle = Seat.SoundMuffle.Off; seat.exitOffset = new Vector3(2.6f, 0f, 0f);
            seat.handTargetL = Empty("hand L", tip, Vector3.zero); seat.handTargetR = Empty("hand R", tip, Vector3.zero); var flat = new Quaternion(-.7071f, 0f, 0f, .7071f); seat.handTargetL.rotation = flat * new Quaternion(.5f, -.5f, .5f, .5f); seat.handTargetR.rotation = flat * new Quaternion(.5f, .5f, -.5f, .5f);      // as the game's emplacement has them

            w.displayName = m.Name; Mounts.Dress(m, w, seat, false); w.clampX.enabled = false; w.clampY.min = -38f; w.clampY.max = 12f; Mounts.Numbers(m, w);
            var yoke = turn.Find("Reloaded head"); if (yoke != null) yoke.position = at(s.RoofGun);      // it stands in front of him, not where he turns
            if (seat.camera != null) { var c = seat.camera.transform; c.SetParent(tip, false); c.position = Mounts.Find(tip, Mounts.Hold).TransformPoint(new Vector3(0f, m.SightY, m.EyeZ)); c.rotation = Quaternion.identity;
                // As the game has it at its open guns: it may come close to the gun, zooms when he aims, and the picture doesn't slip away from the sights with every round.
                seat.camera.nearClipPlane = .1f; w.aimCamera = seat.camera; foreach (var x in seat.camera.GetComponents<PlayerRecoilCamera>()) UnityEngine.Object.DestroyImmediate(x);
            }
        }

        // ---------- shots ----------
        internal static OwnParts Of(Vehicle v) { OwnParts t; return v != null && Live.Count > 0 && Live.TryGetValue(v, out t) && t != null ? t : null; }
        internal static bool Broken(Vehicle v) { var t = Of(v); return t != null && (t.State.Broken || t.State.Fire); }      // for the squad's mechanic: something to do though its health is full
        static Seat Free(VehicleSpec s, Seat x)
        {
            var all = x.vehicle.seats; int at = all.IndexOf(x), place = s.PlaceOf(at); var d = place >= 0 ? s.DoorOf(place) : null; if (d == null && !s.Carrier && s.Heli == null) return x;
            for (int i = 0; i < all.Count; i++) { int p = s.PlaceOf(i); if ((d != null ? p >= 0 && d.Takes(p) : i > 0) && all[i] != null && all[i].gameObject.activeSelf && !all[i].IsOccupied()) return all[i]; } return x;
        }
        static readonly FieldInfo lastExplosion = AccessTools.Field(typeof(ActorManager), "lastExplosion");
        internal static Vector3 LastExplosion { get { return lastExplosion != null ? ((ExplosionInfo)lastExplosion.GetValue(ActorManager.instance)).point : Vector3.zero; } }

        static VehicleShot KindOf(Projectile p)
        {
            if (p.armorDamage == Vehicle.ArmorRating.SmallArms) return VehicleShot.Bullet; if (p.armorDamage == Vehicle.ArmorRating.HeavyArms) return VehicleShot.Heavy;
            return !(p is Rocket) && p.sourceWeapon is MountedWeapon && p.configuration.speed >= 300f ? p.configuration.damage < 300f ? VehicleShot.Cannon : VehicleShot.Shell : VehicleShot.Rocket;      // the game's own tank shell flies 400 m/s
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(VehicleSpawner), nameof(VehicleSpawner.RollPrefab))]
            [HarmonyPostfix]
            static void Instead(int team, ref GameObject __result) { __result = OwnVehicles.Ours(__result, team); }

            // The game tells a vehicle only that it was hit, not where: here is the last place that knows.
            [HarmonyPatch(typeof(Projectile), "Hit")]
            [HarmonyPrefix]
            static void Where(Projectile __instance, Ray ray, RaycastHit hitInfo)
            {
                if (Live.Count == 0 || hitInfo.collider == null) return; if (hitInfo.collider.gameObject.layer != Layer) { Actor a; var h = Sitting(hitInfo.collider, out a); if (h != null) try { h.Body(__instance, a, hitInfo, ray.direction); } catch (Exception e) { h.Off(e); } return; }
                var t = Of(hitInfo.collider.GetComponentInParent<Vehicle>()); if (t == null || EnemyIgla.Spent(__instance.sourceWeapon, t.GetComponent<Vehicle>())) return;
                try { t.Shot(__instance, hitInfo, ray.direction, KindOf(__instance)); } catch (Exception e) { t.Off(e); }
            }

            // Whose body that is, if he sits behind metal or glass in one of ours.
            static OwnParts Sitting(Collider c, out Actor a) { a = null; if (!Hitbox.IsHitboxLayer(c.gameObject.layer)) return null; var h = c.GetComponent<Hitbox>(); a = h != null ? h.parent as Actor : null; return a != null && !a.dead && a.IsSeated() && a.seat.enclosed ? Of(a.seat.vehicle) : null; }

            // A bullet that goes through a car's sheet metal or glass: what it broke is counted, and the game gets what it meets behind.
            [HarmonyPatch(typeof(Projectile), nameof(Projectile.ProjectileRaycast))]
            [HarmonyPostfix]
            static void On(Projectile __instance, Ray ray, ref RaycastHit hitInfo, float distance, int mask, ref bool __result)
            {
                if (!__result || Live.Count == 0 || __instance is ExplodingProjectile || __instance.armorDamage > Vehicle.ArmorRating.HeavyArms) return; if (hitInfo.collider == null) return;
                Actor a = null; bool box = hitInfo.collider.gameObject.layer == Layer; var t = box ? Of(hitInfo.collider.GetComponentInParent<Vehicle>()) : Sitting(hitInfo.collider, out a); if (t == null) return; bool through; try { through = box ? t.Through(__instance, hitInfo, ray.direction, KindOf(__instance)) : t.Beside(a, hitInfo, ray.direction); } catch (Exception e) { t.Off(e); return; } if (!through) return;
                const float step = .01f; float gone = hitInfo.distance + step; var from = ray.origin + ray.direction * gone; if (gone >= distance) { hitInfo = new RaycastHit(); __result = false; return; }
                RaycastHit next; __result = __instance.ProjectileRaycast(new Ray(from, ray.direction), out next, distance - gone, mask); hitInfo = next;      // comes by here again for the next wall
            }

            [HarmonyPatch(typeof(Helicopter), "Awake")]
            [HarmonyPostfix]
            static void Appears(Helicopter __instance) { if (Here && __instance.GetComponent<OnItsWheels>() == null) __instance.gameObject.AddComponent<OnItsWheels>(); }

            [HarmonyPatch(typeof(MuzzleFlashManager), nameof(MuzzleFlashManager.RegisterMuzzleFlash))]
            [HarmonyPrefix]
            static bool NoFlashInside(Vector3 position, bool isMountedWeapon) { return !OwnHelicopter.LitInside(position, isMountedWeapon); }
            // A rocket carries a light of its own, without shadows too, and it goes on as the rocket leaves: off for the whole flight of one fired that near. The next flight of the same rocket switches it on again itself.
            [HarmonyPatch(typeof(Rocket), nameof(Rocket.StartTravelling))]
            [HarmonyPostfix]
            static void NoRocketLightInside(Rocket __instance, Light ___light) { if (___light != null && OwnHelicopter.LitInside(__instance.transform.position, true)) ___light.enabled = false; }

            // Who dies behind a helicopter's glass: the game puts his body outside, where it hangs at the shut cockpit, and the other pilot needs the seat. So it is put out of sight.
            [HarmonyPatch(typeof(Actor), "Die")]
            [HarmonyPrefix]
            static void Dies(Actor __instance, bool isSilentKill, out bool __state) { __state = !isSilentKill && Live.Count > 0 && (OwnHelicopter.Inside(__instance.seat) || ReferenceEquals(OwnHelicopter.Shot_, __instance)); }
            [HarmonyPatch(typeof(Actor), "Die")]
            [HarmonyPostfix]
            static void Died(Actor __instance, bool __state) { if (__state && __instance.aiControlled && __instance.dead && Revive.Away(__instance)) __instance.ragdoll.DisableAnimatedAndRagdollObjects(); }

            [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.Damage))]
            [HarmonyPrefix]
            static void HowMuch(Vehicle __instance, ref DamageInfo info) { var t = Of(__instance); if (t == null || EnemyIgla.Spent(info.sourceWeapon, __instance)) return; try { t.Damaged(ref info); } catch (Exception e) { t.Off(e); } }

            [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.Repair))]
            [HarmonyPostfix]
            static void Mechanic(Vehicle __instance, float amount) { var t = Of(__instance); if (t != null && amount > 0f) t.MechanicAt = Time.time; }

            // Several seats behind one door: you look at all of them at once, so a taken one means the next free one, and nobody is thrown out while there is room.
            [HarmonyPatch(typeof(FpsActorController), "SampleUseRay")]
            [HarmonyPostfix]
            static void NextFree(ref Seat ___useRayHoverSeat) { if (Live.Count == 0 || ___useRayHoverSeat == null || !___useRayHoverSeat.IsOccupied()) return; var t = Of(___useRayHoverSeat.vehicle); if (t != null) ___useRayHoverSeat = Free(t.State.Spec, ___useRayHoverSeat); }

            // What the radar holds stays the gunner's target, and he sees it (OwnTank.Watch).
            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.GetNextTargetOfActor))]
            [HarmonyPostfix]
            static void ByRadar(Actor __0, ref Actor __result) { var x = OwnTank.Held(__0); if (x != null) __result = x; }
            [HarmonyPatch(typeof(AiActorController), "CanSeeActor")]
            [HarmonyPostfix]
            static void OnRadar(AiActorController __instance, Actor __0, ref bool __result) { if (!__result && __0 != null && ReferenceEquals(OwnTank.Held(__instance.actor), __0)) __result = true; }

            [HarmonyPatch(typeof(MountedWeapon), nameof(MountedWeapon.CanFire))]
            [HarmonyPostfix]
            static void Silent(MountedWeapon __instance, ref bool __result) { if (!__result || Live.Count == 0 || __instance.seat == null) return; var t = Of(__instance.seat.vehicle); if (t != null && t.Silent(__instance)) __result = false; }
        }
    }

    // What tanks and cars of ours have in common: what is broken, who mends it, the fire.
    internal abstract class OwnParts : MonoBehaviour
    {
        public string Id; internal VehicleState State; internal float MechanicAt = -100f; protected VehicleSpec s; protected Vehicle v; protected ArcadeCar car; protected Transform body; protected bool dead, ownFire, wreck; protected float burn, accel, back, turnA, turnB, times = 1f; protected int frame = -1; DamageInfo lit;

        internal abstract void Shot(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind);
        internal abstract void Damaged(ref DamageInfo info);
        // A bullet at the body of somebody who sits inside: true = it was meant for another and goes on past him. And when it does stop in him.
        internal virtual bool Beside(Actor a, RaycastHit hit, Vector3 way) { return false; }
        internal virtual void Body(Projectile p, Actor a, RaycastHit hit, Vector3 way) { }
        internal virtual bool Through(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind) { return false; }      // a bullet at one of its boxes: true = it goes on through it
        // Is that the round that came in a moment ago, on its way through? The game uses its bullets again, so a fast gun's next one can be the same object: when it runs out tells them apart.
        static readonly System.Reflection.FieldInfo runsOut = AccessTools.Field(typeof(Projectile), "expireTime"); Projectile last; float lastAt = -1f, lastOut;
        protected bool Again(Projectile p) { return ReferenceEquals(last, p) && Time.time - lastAt < .2f && (float)runsOut.GetValue(p) == lastOut; }
        protected void Met(Projectile p) { last = p; lastAt = Time.time; lastOut = (float)runsOut.GetValue(p); }
        internal virtual bool Silent(MountedWeapon w) { return false; }
        internal virtual float TurretYaw { get { return 0f; } } internal Vehicle Car { get { return v; } }
        protected abstract void Mended(VehiclePart p);
        protected void Start_() { v = GetComponent<Vehicle>(); car = v as ArcadeCar; s = VehicleSpec.Of(Id); State = new VehicleState(s); body = transform.Find("Reloaded body"); if (car != null) { accel = car.acceleration; back = car.reverseAcceleration; turnA = car.baseTurnTorque; turnB = car.speedTurnTorque; } burn = v.burnTime; OwnVehicles.Live[v] = this; SeatRoom.For(v, body, s); SeatLegs.For(v, body, s); SeatGuns.For(v, body, s); ClearGlass.For(v); DriverArms.For(v, s); }
        protected void Drive(float share, float turn) { if (car == null) return; car.acceleration = accel * share * (s.TopKmh > 0f && v.rigidbody != null && car.groundDrag > 0f ? s.Throttle(Vector3.Dot(v.rigidbody.velocity, transform.forward) * 3.6f, accel / car.groundDrag * 3.6f) : 1f); car.reverseAcceleration = back * share; car.baseTurnTorque = turnA * turn; car.speedTurnTorque = turnB * turn; }
        internal void Off(Exception e) { if (dead) return; dead = true; Plugin.Log.LogWarning("[Vehicles] " + name + " has no parts any more: " + e); if (v != null) Drive(1f, 1f); }

        protected virtual bool Stands { get { return v.rigidbody == null || v.rigidbody.velocity.sqrMagnitude < .25f; } }
        protected bool Mine { get { return v.playerIsInside; } }
        protected static P3 P(Vector3 a) { return new P3(a.x, a.y, a.z); }
        protected static void Kill(Seat seat, DamageInfo info) { var a = seat.occupant; a.LeaveSeat(false); a.Kill(info); }
        protected static Vector3 Floor(Vector3 p) { RaycastHit h; return Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out h, 4f, 1) ? h.point : p; }
        protected void Say(string what) { Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + what); if (Mine) Toast.Show(what, 2.5f); }
        // Something broke: you hear of it if it was you, or if it is yours.
        protected void Tell(string what, DamageInfo info, string yours) { bool byYou = info.sourceActor != null && !info.sourceActor.aiControlled; if (byYou || Mine) Toast.Show((Mine && !byYou ? yours : "") + what, 2.5f); Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + what); }
        protected static DamageInfo InfoOf(Projectile p, RaycastHit hit, Vector3 way) { return new DamageInfo(DamageInfo.DamageSourceType.Projectile, p.killCredit, p.sourceWeapon) { healthDamage = 500f, isPiercing = true, point = hit.point, direction = way, impactForce = way * 100f }; }

        protected void Light(DamageInfo info) { if (!State.Fire || v.burning) return; lit = info; ownFire = true; v.burnTime = VehicleState.FireSeconds; v.StartBurning(info); }
        // Our fire, and the crew or the mechanic mending it.
        protected void Tend(bool someone, bool mechanic, bool stands, float now)
        {
            if (ownFire && !v.burning) { ownFire = false; v.burnTime = burn; if (State.Fire) { State.Fire = false; State.Work = 0f; Say("Fire put out"); } }
            bool lost = ownFire && v.health <= 1f;      // burnt too long: nobody gets this one out any more
            if (lost && s.Car) { v.Die(lit); return; }
            if ((someone || mechanic) && !lost)
            {
                var done = State.Mend(Time.deltaTime, now, stands, mechanic); string ready = VehicleState.Ready(done, s.Sled, s.Boat, s.Jets, s.Tracked);
                if (done == VehiclePart.Ammo) { ownFire = false; float h = v.health; for (int i = 0; i < 3 && v.burning; i++) v.Repair(0f); v.health = h; v.burnTime = burn; } else if (done != VehiclePart.None) Mended(done);
                if (ready != null) Say(ready);
            }
            if (ownFire && v.burning) v.health = Mathf.Max(1f, v.health - s.FireHurts * Time.deltaTime);
        }
        protected Transform[] rear = new Transform[0]; float rearOpen, rearUntil; int riders; Collider rampBox;
        protected void FindRear() { rear = Enumerable.Range(0, s.Rear != null ? s.Rear.Length : 0).Select(i => OwnVehicles.Carries(s, body, s.Rear[i].Z).Find("Reloaded rear" + i)).ToArray(); var t = s.Car && rear.Length > 0 ? body.Find("Reloaded ramp box") : null; rampBox = t != null ? t.GetComponent<Collider>() : null; }
        // Ramp or doors open for a moment when somebody in the back gets in or out.
        protected void Doors(float now)
        {
            int n = 0; for (int i = s.Manned ? 2 : 1; i < v.seats.Count; i++) if (v.seats[i].IsOccupied()) n++; if (n != riders) { riders = n; rearUntil = now + 4f; } float want = now < rearUntil && v.rigidbody != null && v.rigidbody.velocity.sqrMagnitude < 9f ? 1f : 0f; if (rearOpen == want) return;
            rearOpen = Mathf.MoveTowards(rearOpen, want, Time.deltaTime / .9f); float a = s.RearOpens * Mathf.SmoothStep(0f, 1f, rearOpen); for (int i = 0; i < rear.Length; i++) if (rear[i] != null) rear[i].localRotation = rear.Length == 1 && !s.RearLeaf ? Quaternion.Euler(-a, 0f, 0f) : Quaternion.Euler(0f, i == 0 && !s.RearLeaf ? a : -a, 0f);
            if (rampBox != null) rampBox.enabled = rearOpen < .5f;      // while it is down nothing covers them
        }
        protected void Smoke() { if (v.smokeParticles != null && State.Engine && !v.smokeParticles.isPlaying) v.smokeParticles.Play(); else if (v.smokeParticles != null && !State.Engine && v.smokeParticles.isPlaying && v.health >= v.maxHealth * .5f) v.smokeParticles.Stop(); }
        protected void Sooty() { wreck = true; State.Fire = false; foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("Reloaded")) { var f = r.GetComponent<MeshFilter>(); r.sharedMaterial = OwnVehicles.Burnt(s, f != null ? f.sharedMesh : null); } }

        internal static OwnParts Yours { get { var a = LocalPlayer.actor; return a != null && a.seat != null ? OwnVehicles.Of(a.seat.vehicle) : null; } }
        internal string Line { get { return dead ? "" : ownFire && v.health <= 1f ? "Burning out, get out" : State.Line(Time.time, Stands); } }
    }

    // Lives on each tank: its looks, its crew and their hatches.
    internal class OwnTank : OwnParts
    {
        MountedStabilizedTurret main, missile;
        Transform top, hatch, head, barrel; MeshFilter[] tracks; Transform[][] wheels; GameObject[] glass, skirts; Mesh[] links; Transform launcher; float raised; ParticleSystem ammoFire; readonly GameObject[] lying = new GameObject[2]; readonly float[] run = new float[2]; readonly int[] shown = { 0, 0 };
        Renderer[] roofGun = new Renderer[0]; bool roofHidden; float open, alertAt = -100f, recoil, ammoOut; int had; Actor roofMan, gunMan; float spin, turned, firedAt = -9f; AiActorController ai;

        void Awake()
        {
            Start_(); var ws = v.seats[0].weapons; main = ws.Length > 0 ? (MountedStabilizedTurret)ws[0] : null; missile = s.Missile != null && ws.Length > 1 ? (MountedStabilizedTurret)ws[1] : null; launcher = Mounts.Find(transform, "Reloaded launcher"); FindRear(); top = Mounts.Find(transform, "Reloaded turret");
            hatch = body.Find("Reloaded hatch"); head = body.Find("Reloaded head"); barrel = main != null ? Mounts.Find(main.pitchTransform, "Reloaded barrel") : null; tracks = new[] { body.Find("Reloaded trackL").GetComponent<MeshFilter>(), body.Find("Reloaded trackR").GetComponent<MeshFilter>() };
            links = Enumerable.Range(0, s.Phases).Select(i => OwnVehicles.Piece(s, "track" + i)).ToArray(); wheels = new[] { "L", "R" }.Select(x => Enumerable.Range(0, s.Wheels.Length).Select(i => body.Find("Reloaded wheel" + x + i)).Concat(new[] { body.Find("Reloaded idler" + x), body.Find("Reloaded sprocket" + x) }).ToArray()).ToArray();
            glass = Enumerable.Range(0, s.Windows.Length).Select(i => body.Find("Reloaded glass" + i).gameObject).ToArray(); skirts = new[] { "L0", "L1", "R0", "R1" }.Select(x => body.Find("Reloaded skirt" + x)).Select(x => x != null ? x.gameObject : null).ToArray();
            var f = Mounts.Find(transform, "Reloaded ammunition fire"); ammoFire = f != null ? f.GetComponent<ParticleSystem>() : null;
            if (main != null && s.RoofGunMount != null && v.seats[1].weapons.Length > 0) { var w = v.seats[1].weapons[0] as MountedStabilizedTurret; if (w != null) roofGun = w.bearingTransform.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Reloaded") && (r.transform.IsChildOf(w.pitchTransform) || r.name == "Reloaded head")).ToArray(); }
            had = main != null ? main.configuration.ammo : 0; if (s.Radar) FindRadar();
            if (main != null) { float off = Quaternion.Angle(main.pitchTransform.parent.rotation, main.bearingTransform.rotation); if (off > 1f) Plugin.Log.LogWarning("[Vehicles] " + s.Name + ": its gun hangs " + off.ToString("0") + " degrees crooked, soldiers can't aim it"); }
        }
        void OnDestroy() { if (!ReferenceEquals(v, null)) OwnVehicles.Live.Remove(v); Lost(); foreach (var g in lying) if (g != null) Destroy(g, 20f); }

        float Yaw { get { var t = main != null ? main.bearingTransform : s.Cupola && top != null ? top.parent : null; return t != null ? Mathf.DeltaAngle(0f, t.localEulerAngles.y) : 0f; } }
        string Yours_ { get { return s.Carrier ? "Your carrier: " : "Your tank: "; } }

        // ---------- hits ----------
        internal override void Shot(Projectile p, RaycastHit hit, Vector3 way, VehicleShot kind)
        {
            if (dead || v.dead) return; string box = hit.collider.name; var h = s.Hit(P(body.InverseTransformPoint(hit.point)), P(body.InverseTransformDirection(way)), Yaw, kind, box.StartsWith("Reloaded barrel box"), open > .5f); times = h.Times; frame = Time.frameCount; alertAt = Time.time;
            var info = InfoOf(p, hit, way);
            if (kind >= VehicleShot.Rocket) Plugin.Log.LogInfo("[Vehicles] " + v.name + " hit by a " + kind.ToString().ToLowerInvariant() + " from the " + h.Side.ToString().ToLowerInvariant() + ", " + box.Replace("Reloaded ", "") + ", damage x" + h.Times + (h.Parts.Count > 0 ? ", " + string.Join(" and ", h.Parts.Select(x => x.ToString()).ToArray()) : ""));
            foreach (var part in h.Parts)
            {
                if (v.dead) return; if (part >= VehiclePart.Passenger1 && part <= VehiclePart.Passenger11) Man(part, info);
                else if (kind == VehicleShot.Cannon || kind == VehicleShot.Heavy ? Wears(part) : kind == VehicleShot.Bullet && part == VehiclePart.Radar) Did(part, State.Wear(part, kind, Time.time), info, -1);      // small rounds wear it down
                else Break(part, info, h.Window, kind != VehicleShot.Bullet);
            }
        }

        static bool Wears(VehiclePart p) { return p == VehiclePart.TrackL || p == VehiclePart.TrackR || p == VehiclePart.Engine || p == VehiclePart.Gun || p == VehiclePart.Ammo || p == VehiclePart.Fuel || p == VehiclePart.Radar; }
        // Somebody in the back: only who really sits there.
        void Man(VehiclePart part, DamageInfo info) { int i = s.SeatOf(part); if (i < 0 || i >= v.seats.Count || !v.seats[i].IsOccupied()) return; Tell("Passenger hit", info, Yours_); Kill(v.seats[i], info); }

        // What the game is about to take off. A round's direct hit and its blast both count by the side it came from.
        internal override void Damaged(ref DamageInfo info)
        {
            if (dead || v.dead) return; var way = info.direction; alertAt = Time.time; bool now = frame == Time.frameCount;
            if (info.type == DamageInfo.DamageSourceType.Projectile) { if (now) info.healthDamage *= times; return; }
            if (info.type == DamageInfo.DamageSourceType.StickyExplosive) { Mine_(info); return; }
            if (info.type != DamageInfo.DamageSourceType.Explosion) return;
            if (now) { info.healthDamage *= times; return; }
            info.healthDamage *= VehicleSpec.Armor(VehicleSpec.SideOf(P(body.InverseTransformDirection(way)))); if (info.healthDamage < 150f) return;
            var track = s.TrackNear(P(body.InverseTransformPoint(OwnVehicles.LastExplosion)), .5f); if (track != VehiclePart.None) Break(track, info, -1, true);
        }
        void Mine_(DamageInfo info) { var at = P(body.InverseTransformPoint(OwnVehicles.LastExplosion)); var track = s.TrackNear(at, 3f); Break(track != VehiclePart.None ? track : VehiclePart.TrackL, info, -1, true); }

        void Break(VehiclePart part, DamageInfo info, int window, bool heavy)
        {
            float now = Time.time; Did(part, part == VehiclePart.Window ? State.Snipe(window, heavy, now) : State.Break(part, now), info, window);
        }
        void Did(VehiclePart part, string say, DamageInfo info, int window)
        {
            if (say == null) return; Tell(say, info, Yours_); Plugin.Log.LogInfo("[Vehicles]   " + State.Men + " men left");
            switch (part)
            {
                case VehiclePart.TrackL: Drop(0); break;
                case VehiclePart.TrackR: Drop(1); break;
                case VehiclePart.Engine: body.Find("Reloaded grilles").gameObject.SetActive(false); body.Find("Reloaded grilles_burnt").gameObject.SetActive(true); FireAt(s.Smoke); Light(info); break;
                case VehiclePart.Fuel: FireAt(s.FuelFire); Light(info); break;
                case VehiclePart.Ammo: if (s.TurretFlies) { v.Die(info); return; } Blow(); break;
                case VehiclePart.Window: glass[window].GetComponent<MeshFilter>().sharedMesh = OwnVehicles.Piece(s, "glass" + window + "x"); break;
                case VehiclePart.Gunner: if (s.OpenTurret && v.seats[0].IsOccupied()) { gunMan = null; Kill(v.seats[0], info); } break;      // he is really there
                case VehiclePart.Commander: if (s.RoofGunMount != null && v.seats[1].IsOccupied()) { roofMan = null; Kill(v.seats[1], info); } break;
            }
            if (State.Men == 0) { roofMan = null; for (int i = 0; i < v.seats.Count; i++) if (v.seats[i].IsOccupied() && (!s.Carrier || i == 0 || i == 1 && s.RoofGunMount != null)) Kill(v.seats[i], info); }      // the soldiers in a carrier's back are not its crew
        }
        void FireAt(P3 p) { if (s.Carrier && State.Fire && v.fireParticles != null) v.fireParticles.transform.position = body.TransformPoint(OwnVehicles.V(p)); }

        // The track comes off and stays behind on the ground; the first side plates go with it.
        void Drop(int i)
        {
            tracks[i].gameObject.SetActive(false); float x = (i == 0 ? -1f : 1f) * (s.TrackX + .25f); Vector3 a = Floor(body.TransformPoint(new Vector3(x, 0f, 1.2f))), b = Floor(body.TransformPoint(new Vector3(x, 0f, -5.3f)));
            var mesh = OwnVehicles.Piece(s, "tracklaid"); if (mesh != null && lying[i] == null) { var g = lying[i] = new GameObject("Reloaded lying track"); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = GunKit.LoosePaint(s.Model); var way = (a - b).normalized; g.transform.rotation = Quaternion.LookRotation(way, body.up); g.transform.position = a - way * 1.2f; }
            for (int k = 0; k < 2; k++) { var p = skirts[i * 2 + k]; if (p != null && p.activeSelf) { p.SetActive(false); FlyingPart.Throw(p.GetComponent<MeshFilter>().sharedMesh, GunKit.LoosePaint(s.Model), p.transform, v.Velocity() + body.right * (i == 0 ? -1f : 1f) * UnityEngine.Random.Range(1.5f, 3f) + Vector3.up * 2f); } }
        }

        // The lids over the ammunition fly off and it burns out upward.
        void Blow()
        {
            foreach (var n in new[] { "panel0", "panel1" }) { var p = top.Find("Reloaded " + n); if (p == null || !p.gameObject.activeSelf) continue; p.gameObject.SetActive(false); FlyingPart.Throw(p.GetComponent<MeshFilter>().sharedMesh, GunKit.LoosePaint(s.Model), p, v.Velocity() + Vector3.up * UnityEngine.Random.Range(11f, 14f) + top.right * (n == "panel0" ? -1f : 1f) * UnityEngine.Random.Range(1f, 4f)); }
            var hole = top.Find("Reloaded hole"); if (hole != null) hole.gameObject.SetActive(true); if (ammoFire != null) { ammoFire.Play(); ammoOut = Time.time + 14f; }
        }

        internal override bool Silent(MountedWeapon w) { return !dead && (ReferenceEquals(w, main) && !State.Shoots(Time.time) || ReferenceEquals(w, missile) && (!State.Shoots(Time.time) || raised < 1f)); }

        // ---------- each frame ----------
        void Update()
        {
            if (dead || Time.deltaTime <= 0f) return;
            try { if (v.dead) { if (!wreck) Wreck(); return; } Crew(); Look(); } catch (Exception e) { Off(e); }
        }

        void Crew()
        {
            float now = Time.time; bool stands = Stands, mechanic = now - MechanicAt < 3f;
            if (v.HasDriver()) State.Taken(); var d = v.HasDriver() ? v.Driver() : null; if (ai == null || d == null || ai.actor != d) ai = d != null ? d.controller as AiActorController : null;
            // Who sits in an open turret is the gunner: shot over its wall, the next one needs a moment. And he gets out beside the hull, wherever the turret points.
            if (s.OpenTurret)
            {
                var x = v.seats[0]; if (gunMan != null && !x.IsOccupied() && gunMan.dead) { string say = State.Break(VehiclePart.Gunner, now); if (say != null) Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + say + " in the open turret"); } if (x.occupant != null && gunMan == null && State.Men == 1) State.Men = 2; gunMan = x.occupant;      // whoever gets in is its next gunner
                x.exitOffset = Quaternion.Inverse(Quaternion.Euler(0f, Yaw, 0f)) * new Vector3(-(s.Wide / 2f + 1f), .9f - s.Seats[0].Y, 0f);      // his seat goes round with the turret, up to .3 m nearer: never so near that he pushes the hull
            }
            // Whoever stands at the gun on the roof is the commander.
            var man = s.RoofGunMount != null ? v.seats[1].occupant : null; if (roofMan != null && man == null && roofMan.dead) { string say = State.Break(VehiclePart.Commander, now); if (say != null) Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + say + " at the gun on the roof"); } roofMan = man;

            bool someone = d != null; for (int i = 1; i < v.seats.Count && !someone; i++) someone = v.seats[i].IsOccupied(); Tend(someone, mechanic, stands, now);      // anybody in it mends it, also with the driver's place empty: otherwise whoever is alone at the roof gun reads "repair 20 s" for ever
            bool go = State.Drives(now); Drive(go ? 1f : 0f, go ? 1f : 0f); if (main != null) main.maxTurnSpeed = State.Aims(now) ? s.TurnSpeed : 0f; if (missile != null) Missiles(d); if (s.Radar) Watch(d, now); if (rear.Length > 0) Doors(now);
            Smoke();
            if (ammoOut > 0f && now > ammoOut) { ammoOut = 0f; ammoFire.Stop(); }
        }

        // The launcher is up while the missile is chosen. Soldiers go back to the gun while the next one is loaded.
        void Missiles(Actor d)
        {
            missile.maxTurnSpeed = main.maxTurnSpeed; missile.bearingTransform.localRotation = main.bearingTransform.localRotation; missile.pitchTransform.localRotation = main.pitchTransform.localRotation;
            bool chosen = ReferenceEquals(v.seats[0].activeWeapon, missile); raised = s.Missile.Swings <= 0f ? 1f : Mathf.MoveTowards(raised, chosen ? 1f : 0f, Time.deltaTime / VehicleMissile.Seconds); float k = Mathf.SmoothStep(0f, 1f, raised), tip = Mathf.DeltaAngle(0f, main.pitchTransform.localEulerAngles.x);
            launcher.localRotation = Quaternion.Euler(tip * k, 0f, 0f) * Quaternion.Euler(0f, 0f, -s.Missile.Swings * k);
            if (missile.ammo < hadMissiles) { flies = true; fliesUntil = Time.time + 4f; } hadMissiles = missile.ammo; if (Time.time > fliesUntil) flies = false;      // it is steered until it hits, so he keeps his sight on it for that long
            bool loading = missile.reloading || missile.ammo == 0; missile.configuration.effArmored = loading ? Weapon.Effectiveness.No : Weapon.Effectiveness.Preferred; if (chosen && loading && d != null && d.aiControlled && !flies) d.SwitchWeapon(0);
        }
        bool flies; float fliesUntil; int hadMissiles;

        // ---------- the radar of an anti-air vehicle ----------
        Transform dish, farDish, gaze; bool blind; float nextLook, lean; Vehicle seen; static readonly MethodInfo setTarget = AccessTools.Method(typeof(AiActorController), "SetTarget");
        void FindRadar() { dish = top.Find("Reloaded " + OwnVehicles.RadarPiece); farDish = top.Find("Reloaded " + OwnVehicles.FarRadar); gaze = Mounts.Find(transform, "Reloaded " + OwnVehicles.Gaze); }
        // The game's soldiers only see what is before them, a vehicle within 300 m, and a calm guard takes his time. Its dish sees an aircraft all around and farther, unless it stays low or behind a hill, and wakes its crew.
        // The game takes a soldier's target away again in the next frame if its own search for targets didn't find it, and he fires only at what that search saw. So what the dish sees is held here, and the two answers below (Held) say so.
        void Watch(Actor d, float now)
        {
            if (blind != State.Radar) { blind = State.Radar; Lost(); main.configuration.projectilePrefab = OwnVehicles.AirRound(s.MainGun, blind); }
            if (now < nextLook) return; nextLook = now + AntiAirRadar.Every; if (blind || ai == null || d == null || d.dead || Flashbang.Dazed(d) || !State.Aims(now)) { Lost(); return; }
            Vehicle best = null; float near = float.MaxValue, metres = 0f; var from = dish != null ? dish.position : transform.position + Vector3.up * 3f;
            foreach (var x in ActorManager.instance.vehicles)
            {
                if (x == null || x.dead || !x.IsAircraft() || x.ownerTeam == d.team || !x.AnySeatsTaken()) continue; var at = x.transform.position; float far = Vector3.Distance(from, at), counts = AntiAirRadar.Counts(far, x == seen); if (counts >= near) continue;
                RaycastHit h; float high = Physics.Raycast(at, Vector3.down, out h, 300f, 1) ? h.distance : 300f; if (!AntiAirRadar.Finds(far, high) || Physics.Linecast(from, at, out h, Walls)) continue; near = counts; metres = far; best = x;
            }
            var who = best == null ? null : best.HasDriver() ? best.Driver() : best.seats.Where(q => q.IsOccupied()).Select(q => q.occupant).FirstOrDefault(); if (who == null || who.dead || who.isIgnored) { Lost(); return; }
            if (ai.squad != null && (ai.slowTargetDetection || !ai.IsAlert())) ai.squad.SetAlert(); if (!ReferenceEquals(holder, d)) Lost(); holder = d; held[d] = new KeyValuePair<Actor, float>(who, now + AntiAirRadar.Lasts); setTarget.Invoke(ai, new object[] { who });
            if (seen != best) { seen = best; Plugin.Log.LogInfo("[Vehicles] " + v.name + "'s radar finds " + best.name + " at " + metres.ToString("0") + " m, target " + ai.HasSpottedTarget()); }
        }
        static readonly Dictionary<Actor, KeyValuePair<Actor, float>> held = new Dictionary<Actor, KeyValuePair<Actor, float>>(); Actor holder;
        void Lost() { seen = null; if (!ReferenceEquals(holder, null)) { held.Remove(holder); holder = null; } }
        // Whom the radar holds for this man at the guns; null = nobody, or he no longer sits there.
        internal static Actor Held(Actor a)
        {
            KeyValuePair<Actor, float> x; if (held.Count == 0 || ReferenceEquals(a, null) || !held.TryGetValue(a, out x)) return null;
            if (Time.time > x.Value) { held.Remove(a); return null; } return !a.dead && a.IsSeated() && !Flashbang.Dazed(a) && x.Key != null && !x.Key.dead && x.Key.IsSeated() ? x.Key : null;
        }
        // For its own sight: how far the aircraft is that the dish is pointed at, and how it moves; 0 = none there, or the radar is broken.
        internal float Ranged(Vector3 from, Vector3 way, out Vector3 moves)
        {
            moves = Vector3.zero; if (!s.Radar || State.Radar) return 0f; float best = LeadSight.Within, far = 0f; RaycastHit h;
            foreach (var x in ActorManager.instance.vehicles) { if (x == null || x == v || x.dead || !x.IsAircraft()) continue; var to = x.transform.position - from; float off = Vector3.Angle(way, to); if (off >= best || to.magnitude > AntiAirRadar.Reach || Physics.Linecast(from, x.transform.position, out h, Walls)) continue; best = off; far = to.magnitude; moves = x.Velocity(); } return far;
        }
        const int Walls = 8388609;      // what the game's soldiers can't see through
        // After the game has turned the guns: the gunner's eye looks where they point, from its place on the roof, and the dish follows them up.
        void LateUpdate()
        {
            if (dead || !s.Radar || v.dead || main == null) return; var tip = main.pitchTransform; if (gaze != null) gaze.rotation = tip.rotation; float up = -Mathf.DeltaAngle(0f, (Quaternion.Inverse(top.rotation) * tip.rotation).eulerAngles.x);
            lean = Mathf.MoveTowards(lean, AntiAirRadar.Lean(up, State.Radar), Time.deltaTime * 90f); var q = Quaternion.Euler(-lean, 0f, 0f); if (dish != null) dish.localRotation = q; if (farDish != null) farDish.localRotation = q;
        }

        protected override void Mended(VehiclePart p) { if (p != VehiclePart.TrackL && p != VehiclePart.TrackR) return; int i = p == VehiclePart.TrackL ? 0 : 1; tracks[i].gameObject.SetActive(true); if (lying[i] != null) Destroy(lying[i]); }

        void FixedUpdate() { if (!dead && v != null && !v.dead && v.rigidbody != null && !State.Drives(Time.time)) { var w = v.rigidbody.velocity; w.y = 0f; v.rigidbody.AddForce(-w * (w.sqrMagnitude > 4f ? 2.5f : 8f), ForceMode.Acceleration); } }      // nothing turns any more: it comes to a stop, and stays there though the driver keeps trying (that lets go of the brakes, and a creeping tank is never repaired)

        void Look()
        {
            float now = Time.time, dt = Time.deltaTime;
            // Its barrel hung into the gunner's picture from above: the sight sits right under it. Only its shadow stays while you look through there.
            bool sight = roofGun.Length > 0 && Mine && main.aimCamera != null && LocalPlayer.controller != null && LocalPlayer.controller.GetActiveCamera() == main.aimCamera;
            if (sight != roofHidden) { roofHidden = sight; foreach (var r in roofGun) if (r != null) r.shadowCastingMode = sight ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }
            // Wheels and links run with the ground under each side.
            for (int i = 0; i < 2; i++)
            {
                if (i == 0 ? State.TrackL : State.TrackR) continue; float speed = v.rigidbody != null ? Vector3.Dot(transform.forward, v.rigidbody.GetPointVelocity(tracks[i].transform.position)) : 0f; if (Mathf.Abs(speed) < .03f) continue; run[i] += speed * dt;
                foreach (var w in wheels[i]) if (w != null) w.Rotate(speed * dt / (w == wheels[i][wheels[i].Length - 1] ? s.SprocketR : w == wheels[i][wheels[i].Length - 2] ? s.IdlerR : s.WheelR) * Mathf.Rad2Deg, 0f, 0f, Space.Self);
                int k = (int)Mathf.Repeat(-run[i] / s.Pitch * s.Phases, s.Phases); if (k != shown[i]) { shown[i] = k; tracks[i].sharedMesh = links[k]; }
            }
            if (main != null) { if (main.ammo < had) { recoil = 1f; firedAt = now; } had = main.ammo; } recoil = Mathf.MoveTowards(recoil, 0f, dt / s.RecoilTime); if (barrel != null) barrel.localPosition = new Vector3(0f, 0f, -s.Recoil * recoil * recoil);

            // Six barrels that turn: up to speed at once, slowly to a stop (as MountedFlak).
            if (barrel != null && s.MainGun != null && s.MainGun.Spin > 0f) { bool fires = now - firedAt < .15f; spin = Mathf.MoveTowards(spin, fires ? s.MainGun.Spin : 0f, dt * s.MainGun.Spin * (fires ? 4f : .8f)); if (spin > 0f) { turned = Mathf.Repeat(turned + spin * dt, 360f); barrel.localRotation = Quaternion.Euler(0f, 0f, turned); } }

            // While nothing is going on the driver looks out of his hatch. In your own tank, and once anybody is alert, it is shut.
            bool calm = ai != null && now - alertAt > 25f && !ai.IsAlert() && !ai.HasTarget() && State.Men > 0 && now >= State.DriverAt && !Mine; float want = calm ? 1f : 0f;
            if (open != want)
            {
                open = Mathf.MoveTowards(open, want, dt / (calm ? 1.2f : .5f)); hatch.localRotation = Quaternion.Euler(OwnVehicles.V(s.HatchOpens) * Mathf.SmoothStep(0f, 1f, open)); bool out_ = open > .5f; if (head.gameObject.activeSelf != out_) head.gameObject.SetActive(out_); if (!s.GlassStays) foreach (var g in glass) if (g.activeSelf != open < .05f) g.SetActive(open < .05f);
            }
        }

        // Burnt out: dark, the gun sunk, the turret a little askew.
        void Wreck()
        {
            Sooty(); head.gameObject.SetActive(false); if (ammoFire != null) ammoFire.Stop();
            var ringHole = body.Find("Reloaded ringhole"); if (s.TurretFlies) { if (ringHole != null) ringHole.gameObject.SetActive(true); return; } if (main == null) return; main.bearingTransform.localRotation *= Quaternion.Euler(1.5f, 4f, 2f); main.pitchTransform.localRotation = Quaternion.Euler(7f, 0f, 0f);
        }

        internal override float TurretYaw { get { return Yaw; } }
    }

    // A plate that was blown off: flies, turns, lies still, and is gone after a minute. No collider, it only looks for the ground.
    internal class FlyingPart : MonoBehaviour
    {
        Vector3 speed, spin; bool down; float half;
        internal static void Throw(Mesh mesh, Material paint, Transform from, Vector3 speed)
        {
            var c = mesh.bounds.center; var go = new GameObject("Reloaded flying part"); go.transform.position = from.TransformPoint(c); go.transform.rotation = from.rotation; var look = new GameObject("Look"); look.transform.SetParent(go.transform, false); look.transform.localPosition = -c; look.AddComponent<MeshFilter>().sharedMesh = mesh; look.AddComponent<MeshRenderer>().sharedMaterial = paint;
            var f = go.AddComponent<FlyingPart>(); f.speed = speed; f.spin = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(120f, 300f); f.half = Mathf.Min(mesh.bounds.extents.x, mesh.bounds.extents.y); Destroy(go, 60f);
        }
        void Update()
        {
            if (down) return; float dt = Time.deltaTime; speed += Physics.gravity * dt; var step = speed * dt; RaycastHit h;
            if (speed.y < 0f && Physics.Raycast(transform.position, step.normalized, out h, step.magnitude + half, 1))
            {
                down = true; transform.position = h.point + h.normal * (half + .01f); var b = transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh.bounds.extents;      // it ends up flat: its thinnest side up
                transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, h.normal).sqrMagnitude > .01f ? Vector3.ProjectOnPlane(transform.forward, h.normal) : Vector3.ProjectOnPlane(Vector3.forward, h.normal), h.normal) * (b.x < b.y ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity); return;
            }
            transform.position += step; transform.Rotate(spin * dt, Space.World);
        }
    }
}
