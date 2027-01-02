// Our own mounted guns on our own maps, in place of the game's emplacements (Nick, 1 Jan 2027: "we need to add mounted turrets, machine guns, anti-air").
// The game's own emplacement stays underneath: its seat, turning, heat, sound and everything its soldiers know about it. We copy its prefab once,
// take its model off, hang ours on and give it our numbers, so whatever makes a gun on one of our maps (TurretSpawner.GetPrefab) gets ours.
// Which gun, its numbers and the reload: MountModel.cs. Single player, as all our guns.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Mounts
    {
        static readonly Dictionary<string, GameObject> made = new Dictionary<string, GameObject>();
        static readonly HashSet<string> failed = new HashSet<string>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        static bool Here { get { return GunKit.On && GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry); } }

        // The prefab for a place on one of our maps, null = the game's.
        static GameObject For(int team, TurretSpawner.TurretSpawnType type)
        {
            if (!Here) return null;
            var m = MountSpec.For((MountSlot)(int)type, team == GameManager.PlayerTeam() ? MountSide.Ours : MountSide.Theirs);
            return m != null ? Prefab(m) : null;
        }

        // For a map that wants one certain gun, by the id of its MountSpec; null = there is none (yet). Called by the map plugin through reflection, so keep the name.
        internal static GameObject Named(string id) { var m = MountSpec.All.FirstOrDefault(x => x.Id == id); return m != null && Here ? Prefab(m) : null; }

        internal static GameObject Prefab(MountSpec m)
        {
            GameObject go; if (failed.Contains(m.Id)) return null; if (made.TryGetValue(m.Id, out go) && go != null) return go;
            try { return made[m.Id] = Make(m); }
            catch (Exception e) { failed.Add(m.Id); Plugin.Log.LogWarning("[Mounts] " + m.Name + " stays the game's: " + e); return null; }
        }

        static GameObject Make(MountSpec m)
        {
            var from = ActorManager.instance.defaultTurretPrefabs[(int)m.Slot]; var go = GunKit.CopyRound(from, m.Name); go.name = "Reloaded " + m.Name;      // kept switched off, like our rounds
            try
            {
                var v = go.GetComponent<Vehicle>(); var w = go.GetComponentInChildren<MountedStabilizedTurret>(true); var seat = v != null && v.seats.Count > 0 ? v.seats[0] : null;
                if (w == null || seat == null || w.bearingTransform == null || w.pitchTransform == null) throw new Exception("another kind of emplacement: " + from.name);
                v.name = m.Name; if (m.Fires != "") w.name = "Reloaded " + m.Name + " " + m.Fires; w.displayName = m.Name; v.isTurret = true;
                if (m.Tube != null) MountTubes.Make(m, v, w, seat); else if (m.Flak != null) MountFlaks.Make(m, v, w, seat); else { Dress(m, w, seat); Numbers(m, w); }
                Plugin.Log.LogInfo("[Mounts] " + m.Name + " ready, " + go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.name.StartsWith("Reloaded") && !f.name.Contains("far")).Sum(f => f.sharedMesh.triangles.Length / 3) + " triangles near, "
                    + m.Shots.Damage + " damage, " + m.Shots.Rpm + " rpm, " + m.Shots.Rounds + " rounds, reload " + m.Shots.Reload + " s, heat " + m.HeatShot + " a shot");
                return go;
            }
            catch { UnityEngine.Object.DestroyImmediate(go); throw; }
        }

        // ---------- the look ----------
        internal static Mesh Piece(MountSpec m, string name)
        {
            string key = m.Id + "/" + name; Mesh x; if (meshes.TryGetValue(key, out x) && x != null) return x;
            if (!GunKit.HasPiece(m.Model, name)) return null;      // a gun without a cover, a belt...: an empty place, nothing else changes
            return meshes[key] = GunKit.Loose(m.Model, name, p => p);
        }
        internal static Renderer Hang(MountSpec m, string piece, Transform on, Vector3 at, Material paint, int layer)
        {
            var go = new GameObject("Reloaded " + piece) { layer = layer }; go.transform.SetParent(on, false); go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = Piece(m, piece); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; return r;
        }

        // w: the game's gun, on an emplacement or, later, on a car (its jeep has the same one).
        internal static void Dress(MountSpec m, MountedStabilizedTurret w, Seat seat, bool stand = true)
        {
            var root = w.transform; var turn = w.bearingTransform; var tip = w.pitchTransform; int layer = w.gameObject.layer; var c = w.configuration;
            var hot = c.heatMaterial.HasTarget() ? c.heatMaterial.GetSharedMaterial() : null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { if (r is SkinnedMeshRenderer) r.enabled = false; else if (r is MeshRenderer && (stand || r.transform.IsChildOf(turn))) { var f = r.GetComponent<MeshFilter>(); if (f != null) f.sharedMesh = null; r.enabled = false; } }
            var animator = root.GetComponent<Animator>(); if (animator != null) UnityEngine.Object.DestroyImmediate(animator);      // it moves only the game's belt, and knows no reload

            var paint = GunKit.LoosePaint(m.Model); var hold = new GameObject(Hold) { layer = layer }.transform; hold.SetParent(tip, false); hold.localPosition = new Vector3(0f, m.Bore, 0f);
            var near = new List<Renderer>(); var far = new List<Renderer>();
            near.Add(Hang(m, "gun", hold, Vector3.zero, paint, layer)); near.Add(Hang(m, "cradle", hold, Vector3.zero, paint, layer));
            var barrel = Hang(m, "barrel", hold, Vector3.zero, paint, layer); near.Add(barrel);
            near.Add(Hang(m, "cover", hold, new Vector3(0f, m.HingeY, m.HingeZ), paint, layer)); near.Add(Hang(m, "handle", hold, Vector3.zero, paint, layer)); near.Add(Hang(m, "can", hold, Vector3.zero, paint, layer));
            for (int i = 0; i < m.BeltSteps; i++) { var b = Hang(m, "belt" + i, hold, Vector3.zero, paint, layer); b.gameObject.SetActive(i == 0); near.Add(b); }
            near.Add(Hang(m, "head", turn, new Vector3(0f, m.Bore, 0f), paint, layer)); far.Add(Hang(m, "far", hold, Vector3.zero, paint, layer));
            if (stand) { var at = new Vector3(0f, root.InverseTransformPoint(turn.position).y + m.Bore, 0f); near.Add(Hang(m, "stand", root, at, paint, layer)); far.Add(Hang(m, "far_stand", root, at, paint, layer)); }
            var lod = root.gameObject.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.055f, near.ToArray()), new LOD(.003f, far.ToArray()) }); lod.localReferencePoint = new Vector3(0f, .75f, .2f); lod.size = 2.2f;

            // The barrel glows as the game's does: its material with our colors, because that one is known to be able to.
            if (hot != null) barrel.sharedMaterial = new Material(hot) { name = "Reloaded hot barrel", mainTexture = paint.mainTexture, color = Color.white };
            c.heatMaterial = new MaterialTarget { targetRenderer = barrel, materialSlot = 0 };

            // Where it fires from, where the empty ones fall, what a bullet hits.
            c.muzzles[0].position = hold.TransformPoint(new Vector3(0f, 0f, m.Muzzle));
            if (c.casingParticles != null) foreach (var p in c.casingParticles) if (p != null) p.transform.position = hold.TransformPoint(new Vector3(m.CaseX, m.CaseY, m.CaseZ));
            if (c.overheatParticles != null) c.overheatParticles.transform.position = hold.TransformPoint(new Vector3(0f, 0f, m.Muzzle - .35f));
            foreach (var box in tip.GetComponentsInChildren<BoxCollider>(true))
            {
                float back = m.GripZ + .02f, front = m.Muzzle; var t = box.transform; var a = t.InverseTransformVector(tip.forward); int along = Mathf.Abs(a.y) > .5f ? 1 : 2;      // the game's piece lies on its back
                var mid = t.InverseTransformPoint(hold.TransformPoint(new Vector3(0f, 0f, (back + front) / 2f))); var size = box.size; size[along] = front - back; box.size = size; box.center = mid;
            }

            // The gunner: hands on our grips, and everything of his as much further back as our grips lie.
            Action<Transform, float> take = (t, s) =>
            {
                if (t == null) return; t.position = hold.TransformPoint(m.Hands != null ? OwnVehicles.V(m.Hands[s < 0f ? 0 : 1]) : new Vector3(s * (m.GripX + (m.Flat ? 0f : MountSpec.WristOut)), m.GripY + (m.Flat ? MountSpec.WristOut : 0f), m.GripZ - MountSpec.WristBack));
                if (m.Flat) t.rotation = Quaternion.AngleAxis(s * 90f, hold.forward) * t.rotation;      // round a grip that lies sideways
            };
            take(seat.handTargetL, -1f); take(seat.handTargetR, 1f);
            var behind = root.forward * m.GunnerBack; var feet = Find(tip, "StandTarget"); if (feet != null) feet.position += behind;
            if (seat.transform.IsChildOf(root)) seat.transform.position += behind;
            foreach (var n in new[] { "Camera Idle Bearing Parent", "Camera Parent" }) { var t = root.Find(n); if (t != null) t.position += behind; }
            var eye = Find(tip, "Camera Aim"); if (eye != null) eye.position = hold.TransformPoint(new Vector3(m.SightX, m.SightY, m.EyeZ));

            w.clampX.enabled = w.clampY.enabled = true; w.clampX.min = -m.Aside; w.clampX.max = m.Aside; w.clampY.min = -m.Up; w.clampY.max = m.Down;
            root.gameObject.AddComponent<MountedGun>();
        }
        internal const string Hold = "Reloaded mounted gun";
        internal static Transform Find(Transform t, string name) { foreach (var x in t.GetComponentsInChildren<Transform>(true)) if (x.name == name) return x; return null; }

        // ---------- the numbers ----------
        internal static void Numbers(MountSpec m, Weapon w)
        {
            var g = m.Shots; var c = w.configuration; if (m.Rocket != null) Launches(m, w); else { Bullets(m, w); Cases.On(m.Id, w); }
            c.auto = g.Auto; c.cooldown = 60f / g.Rpm; c.ammo = g.Rounds; c.spareAmmo = g.Spare; c.reloadTime = g.Reload; c.effectiveRange = g.Reach; c.aimFov = m.AimFov;
            c.heatGainPerShot = m.HeatShot; c.heatDrainRate = m.HeatLost;
            if (w.reloadAudio == null) Clatter(w);
        }
        internal static void Bullets(MountSpec m, Weapon w)
        {
            var g = m.Shots; var c = w.configuration; var hand = GunKit.HandGun; var from = hand != null ? hand.prefab.GetComponent<Weapon>().configuration.projectilePrefab : c.projectilePrefab;      // a plain bullet: the game's mounted gun fires small shells that burst
            var round = GunKit.CopyRound(from, m.Name); var p = round.GetComponent<Projectile>(); var x = p.configuration;
            x.damage = g.Damage; x.balanceDamage = g.Balance; x.impactForce = g.Push; x.speed = g.Speed; x.dropoffEnd = g.Far; x.lifetime = 6f;
            if (g.Hard) { p.autoAssignArmorDamage = false; p.armorDamage = Vehicle.ArmorRating.HeavyArms; x.piercing = true; }
            x.damageDropOff = GunKit.Falling(g); c.projectilePrefab = round;
        }
        // The round of one of the game's launchers, with our model and numbers (as GunKit.Flying does for those you carry), and that launcher's sound, once for each shot:
        // the emplacement's own is a loop of a machine gun.
        static void Launches(MountSpec m, Weapon w)
        {
            var like = GunKit.Of(m.RocketFrom); if (like == null) throw new Exception("no " + m.RocketFrom + " to take the round from");
            var theirs = like.prefab.GetComponent<Weapon>(); var g = m.Shots; var r = m.Rocket; var c = w.configuration; var paint = GunKit.LoosePaint(m.Model);
            var round = GunKit.CopyRound(theirs.configuration.projectilePrefab, m.Name); var p = round.GetComponent<ExplodingProjectile>(); var f = round.GetComponent<MeshFilter>(); var look = round.GetComponent<MeshRenderer>();
            if (p == null || f == null || look == null) throw new Exception("another kind of round: " + round.name);
            f.sharedMesh = Piece(m, "round"); look.sharedMaterials = new[] { paint };
            var x = p.configuration; x.damage = r.Direct > 0f ? r.Direct : g.Damage; x.balanceDamage = g.Balance; x.impactForce = g.Push; x.speed = g.Speed; x.dropoffEnd = g.Far; x.lifetime = 15f; x.damageDropOff = GunKit.Falling(g); x.gravityMultiplier = 1f;      // the lines of the sight are for this
            p.explosionConfiguration.damage = r.Blast; p.explosionConfiguration.damageRange = r.BlastRange; c.projectilePrefab = round;

            var shot = like.prefab.GetComponent<AudioSource>(); if (shot != null && shot.clip != null) { w.audioMode = Weapon.AudioMode.OneShot; w.fireClips = new[] { shot.clip }; } else Plugin.Log.LogWarning("[Mounts] " + m.Name + " sounds like a machine gun: " + m.RocketFrom + " has no sound");
            var empty = Piece(m, "empty"); if (empty == null || c.casingParticles == null) return;
            foreach (var q in c.casingParticles)
            {
                var pr = q != null ? q.GetComponent<ParticleSystemRenderer>() : null; if (pr == null) continue;
                pr.renderMode = ParticleSystemRenderMode.Mesh; pr.mesh = empty; pr.sharedMaterial = paint; var main = q.main; main.startSize = 1f;      // our models are in metres
            }
        }
        // How far soldiers are hurt around one of our launchers' rounds (Blasts).
        internal static bool ReachOf(Weapon w, out BlastReach r)
        {
            var m = w is MountedStabilizedTurret ? SpecOf(w) : null; r = new BlastReach(); if (m == null || m.Rocket == null || m.Rocket.Kill <= 0f) return false;
            r = new BlastReach(m.Rocket.Kill, m.Rocket.End); return true;
        }
        // The game's emplacement never reloads and has no sound for it: that of its belt-fed gun, heard only by who sits at ours.
        static void Clatter(Weapon w)
        {
            var hmg = GunKit.EntryOf(GunSpec.M249); var s = hmg != null ? hmg.prefab.GetComponent<Weapon>().reloadAudio : null; if (s == null || s.clip == null) return;
            var go = new GameObject("Reloaded reload sound"); go.transform.SetParent(w.transform, false); var a = go.AddComponent<AudioSource>(); a.clip = s.clip; a.volume = s.volume; a.pitch = s.pitch; a.playOnAwake = false; a.loop = false; a.spatialBlend = 0f; w.reloadAudio = a;
        }

        internal static MountSpec SpecOf(Weapon w) { foreach (var m in MountSpec.All) if (w.displayName == m.Name) return m; return null; }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(TurretSpawner), nameof(TurretSpawner.GetPrefab), new[] { typeof(int), typeof(TurretSpawner.TurretSpawnType), typeof(RarityTier) })]
            [HarmonyPrefix]
            static bool Ours(int team, TurretSpawner.TurretSpawnType type, ref GameObject __result) { var go = For(team, type); if (go == null) return true; __result = go; return false; }

            // Too near to go off: the grenade only strikes what it hits and is gone. What is left of the game's own end of a round: out of sight, its trail stopped, back to the pool later.
            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPrefix, HarmonyPriority(Priority.First)]
            static bool Dud(ExplodingProjectile __instance, Vector3 __0, ref bool __result)
            {
                var w = __instance.sourceWeapon as MountedStabilizedTurret; var m = w != null ? SpecOf(w) : null; if (m == null || m.Arms <= 0f || m.Armed(Vector3.Distance(__0, w.configuration.muzzles[0].position))) return true;
                __result = false; __instance.enabled = false; if (__instance.renderers != null) foreach (var r in __instance.renderers) if (r != null) r.enabled = false;
                if (__instance.trailParticles != null) __instance.trailParticles.Stop(); __instance.Invoke("StopSmoke", 0f); return false;
            }

            // A launcher's round falls on its way, so yours leaves a little upward and comes down on the line of sight where the sights are set for. Soldiers reckon the fall in themselves.
            [HarmonyPatch(typeof(Weapon), "SpawnProjectile")]
            [HarmonyPrefix, HarmonyPriority(Priority.High)]
            static void Arc(Weapon __instance, ref Vector3 direction)
            {
                if (!(__instance is MountedStabilizedTurret) || !__instance.UserIsPlayer()) return; var m = SpecOf(__instance); if (m == null || m.Rocket == null) return;
                var c = __instance.configuration.projectilePrefab.GetComponent<Projectile>().configuration;
                direction = Quaternion.AngleAxis(-GunRocket.Rise(c.speed, -Physics.gravity.y * c.gravityMultiplier, m.Rocket.Zero), ((MountedStabilizedTurret)__instance).pitchTransform.right) * direction;
            }
        }
    }

    // Lives on each of them: the barrel running back, the belt moving on, the reload and the hands in it.
    internal class MountedGun : MonoBehaviour
    {
        MountSpec m; MountedStabilizedTurret w; Seat seat; Transform hold, barrel, cover, handle, can, left, right; GameObject[] belts; Vector3 leftRest, rightRest; int had, step; float back, since; bool busy, some, dead, level; readonly Gunners gunner = new Gunners();

        void Start()
        {
            try
            {
                w = GetComponent<MountedStabilizedTurret>(); m = Mounts.SpecOf(w); seat = w.seat; hold = Mounts.Find(w.pitchTransform, Mounts.Hold);
                barrel = hold.Find("Reloaded barrel"); cover = hold.Find("Reloaded cover"); handle = hold.Find("Reloaded handle"); can = hold.Find("Reloaded can"); belts = Enumerable.Range(0, m.BeltSteps).Select(i => hold.Find("Reloaded belt" + i).gameObject).ToArray();
                // left: the hand for cover and can
                left = m.Mirror ? seat.handTargetR : seat.handTargetL; right = m.Mirror ? seat.handTargetL : seat.handTargetR;
                if (left != null) leftRest = hold.InverseTransformPoint(left.position); if (right != null) rightRest = hold.InverseTransformPoint(right.position); had = w.ammo;
            }
            catch (Exception e) { Off(e); }
        }
        void Off(Exception e) { dead = true; enabled = false; Plugin.Log.LogWarning("[Mounts] " + name + " no longer moves: " + e); }

        void LateUpdate()
        {
            if (dead || Time.deltaTime <= 0f) return;
            try
            {
                if (!level) { level = true; if (w.user == null) w.pitchTransform.localEulerAngles = new Vector3(-3f, 0f, 0f); }      // the game leaves it pointing halfway up; not earlier, the seat has measured its place from there
                if (w.ammo < had && !w.reloading) { back = 1f; step = (step + 1) % Mathf.Max(1, m.BeltSteps); }
                back = Mathf.MoveTowards(back, 0f, Time.deltaTime / .07f);
                if (w.reloading && !busy) { since = 0f; some = had > 0; }
                busy = w.reloading; had = w.ammo; if (busy) since += Time.deltaTime;
                var p = busy ? m.Reload.At(since / Mathf.Max(.1f, w.configuration.reloadTime), some) : MountReload.Rest(w.ammo); var r = m.Reload; float side = m.Mirror ? 1f : -1f;
                barrel.localPosition = new Vector3(0f, 0f, -back * m.Kickback); cover.localRotation = Quaternion.Euler(p.Cover * r.CoverAngle, 0f, 0f); handle.localPosition = new Vector3(0f, 0f, -p.Handle * r.Draw);
                can.localPosition = new Vector3(side * p.CanOut, -p.CanDown, 0f); if (can.gameObject.activeSelf != p.Can) can.gameObject.SetActive(p.Can);
                for (int i = 0; i < belts.Length; i++) { bool on = p.Belt && i == step; if (belts[i].activeSelf != on) belts[i].SetActive(on); }
                Vector3 latch = cover.localPosition + cover.localRotation * new Vector3(m.LatchX, m.LatchY, m.LatchZ) - Vector3.forward * .12f, box = can.localPosition + new Vector3(side * .2f, -.08f, m.BoxZ), knob = handle.localPosition + new Vector3(m.KnobX, m.KnobY, m.KnobZ);
                if (left != null) left.position = hold.TransformPoint(Vector3.Lerp(leftRest, p.LeftAt == 1 ? box : latch, p.Left)); if (right != null) right.position = hold.TransformPoint(Vector3.Lerp(rightRest, knob, p.Right));
                gunner.Tick(seat, m.Mirror ? p.Right : p.Left, m.Mirror ? p.Left : p.Right, m.Stoop);
            }
            catch (Exception e) { Off(e); }
        }
    }

    // Guards of our maps go to a gun beside them once they are alert, and leave it when there is nothing left to shoot at. The game's soldiers only do
    // so at its own flags, and our maps have none. The game walks, sits, aims and fires; we only send him and hold him there, as at a garrison's gun (ImGarrisons).
    internal static class MountCrews
    {
        sealed class Post { public Vehicle Gun; public MountSpec M; public AiActorController Ai; public float Useful, Next, Sent; public bool Sat; public string For, Told; }
        static readonly List<Post> posts = new List<Post>(); static object match; static float next; static bool off;

        public static void Tick()
        {
            if (off || Time.time < next && ReferenceEquals(match, GameModeBase.activeGameMode)) return; next = Time.time + 1f;
            try { Look(); } catch (Exception e) { off = true; foreach (var p in posts) try { Free(p); } catch { } posts.Clear(); Plugin.Log.LogWarning("[Mounts] nobody is sent to the guns any more: " + e); }
        }

        static void Look()
        {
            var so = GameModeBase.activeGameMode as SpecOpsMode;
            if (!ReferenceEquals(match, GameModeBase.activeGameMode)) { match = GameModeBase.activeGameMode; posts.Clear(); }
            if (so == null || !GunKit.On || ActorManager.instance == null || GameManager.instance == null || !OwnMaps.Is(GameManager.instance.lastMapEntry)) return;
            int team = so.defendingTeam;
            foreach (var v in ActorManager.instance.vehicles) if (v != null && v.isTurret && !v.dead && v.seats.Count > 0 && v.seats[0] != null && !posts.Any(p => p.Gun == v)) posts.Add(new Post { Gun = v, M = v.seats[0].weapons.Length > 0 ? Mounts.SpecOf(v.seats[0].weapons[0]) : null });
            posts.RemoveAll(p => { if (p.Gun != null && !p.Gun.dead) return false; Free(p); return true; });
            foreach (var p in posts)
            {
                bool useful = Useful(p, team); if (useful) p.Useful = Time.time;
                if (p.Ai != null)
                {
                    var a = p.Ai.actor; bool sits = a != null && !a.dead && a.IsSeated() && a.seat.vehicle == p.Gun;
                    if (sits && !p.Sat) { p.Sat = true; p.Ai.OverrideDefaultMovement(); p.Ai.CancelPath(isMovementOverride: true); Plugin.Log.LogInfo("[Mounts] " + a.name + " at the " + p.Gun.name); }
                    else if (sits && p.Ai.HasPath()) p.Ai.CancelPath(isMovementOverride: true);
                    bool lost = a == null || a.dead || p.Sat && !sits || !p.Sat && Time.time - p.Sent > 20f || !MountCrew.Stays(Time.time - p.Useful);
                    if (lost) { Free(p); p.Next = Time.time + MountCrew.Again; }
                    continue;
                }
                if (Time.time < p.Next || p.Gun.burning || p.Gun.ownerTeam >= 0 && p.Gun.ownerTeam != team || p.Gun.seats[0].IsOccupied() || p.Gun.AllSeatsReserved()) continue;
                var near = new List<AiActorController>(); float reach = MountCrew.Reach(p.M);
                foreach (var a in ActorManager.instance.actors)
                {
                    if (a == null || a.dead || a.team != team || !a.aiControlled || a.IsSeated() || a.fallenOver || posts.Any(x => x.Ai != null && x.Ai.actor == a)) continue;
                    var ai = a.controller as AiActorController; if (ai != null && !ai.HasTargetVehicle() && (a.Position() - p.Gun.transform.position).sqrMagnitude < reach * reach) near.Add(ai);
                }
                int i = MountCrew.Pick(near.Select(x => Vector3.Distance(x.actor.Position(), p.Gun.transform.position)).ToList(), near.Select(x => x.IsAlert()).ToList(), reach);
                if (!useful) { if (i >= 0) Tell(p, "stays empty, an alert guard is beside it but there is nobody it is for" + (p.M != null && p.M.Flak != null ? " (aircraft to " + MountCrew.FlakFarthest + " m, ground vehicles to " + MountCrew.Farthest + " m, nobody on foot)" : p.M != null && p.M.Tube != null ? " (ground vehicles to " + (p.M.Side == MountSide.Theirs ? MountCrew.TubeTheirs : MountCrew.TubeFarthest) + " m, nobody on foot)" : " within its turn and " + MountCrew.Farthest + " m")); continue; }
                if (i < 0) { Tell(p, "stays empty: " + p.For + ", but of " + near.Count + " guards within " + reach + " m none is alert"); continue; }
                p.Ai = near[i]; p.Sat = false; p.Sent = Time.time; p.Ai.GotoAndEnterVehicle(p.Gun); p.Told = null; Plugin.Log.LogInfo("[Mounts] " + p.Ai.actor.name + " sent to the " + p.Gun.name + ": " + p.For);
            }
        }
        // Once for each reason, not every second. The distance in it changes, so only the kind of reason counts.
        static void Tell(Post p, string why) { string kind = why.Substring(0, 13); if (p.Told == kind) return; p.Told = kind; Plugin.Log.LogInfo("[Mounts] " + p.Gun.name + " at " + p.Gun.transform.position.ToString("0") + " " + why); }

        // Somebody the gun is for. Who is ignored by the game's soldiers (your squad on the flight in, the crew of the helicopter that picks you up) doesn't count: nobody would fire at him.
        static bool Useful(Post p, int team)
        {
            var gun = p.Gun;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a.team == team || a.team < 0 || a.isIgnored) continue;
                var to = a.Position() - gun.transform.position; float d = to.magnitude; to.y = 0f;
                var on = a.IsSeated() ? a.seat.vehicle : null; bool rides = on != null && !on.dead && !on.isTurret, flies = on is Helicopter || on is Airplane; if (MountCrew.Useful(p.M, d, Vector3.Angle(gun.transform.forward, to), rides && !flies, rides && flies)) { p.For = (rides ? on.name : "somebody on foot") + " " + d.ToString("0") + " m away"; return true; }
            }
            return false;
        }
        static void Free(Post p)
        {
            var ai = p.Ai; bool sat = p.Sat; p.Ai = null; p.Sat = false; if (ai == null) return;
            if (sat) ai.ReleaseDefaultMovementOverride(); if (ai.actor != null && !ai.actor.dead) ai.LeaveVehicle();
        }
    }
}
