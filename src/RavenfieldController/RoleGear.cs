// Role gear, the running part (rules and shapes: RoleGearModel.cs). Purely visual: no colliders, no change to how a
// soldier sees, fights or gets hit, and no new soldiers. Twice a second every soldier's job is read from the systems that
// own it, and what he wears is brought in line:
//   - drone operator (So05Drones), garrison observer / mortar spotter and marksman (So01Director) in Enhanced Spec Ops;
//   - armored vehicle crews and aircrew of both teams in every mode, from the moment they take a crew seat;
//   - the officer and the Comm. Officer target already wear the game's own radio pack; it is only moved back when a skin
//     is so thick that the pack would sit inside it.
//   - your own squad's specialists in Spec Ops (SquadRoles); the rest of your squad is left alone.
// The gear is an extra skinned mesh on the soldier's skeleton, listed as one of the game's
// actor accessories, so the game itself swaps it to the ragdoll when he falls.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class RoleGear
    {
        class Worn { public GearRole Role; public Mesh Skin; public Renderer Body, Rag; public bool Died; }

        // World paint (matte cloth, rubber, metal): the design tokens describe UI surfaces, not 3D props. Order = GearPaint.
        static readonly int[] Paint = { 0x16181A, 0x2B2F31, 0x6E7376, 0x5C5F3B, 0x3B4029, 0x9C8259, 0x5A4632, 0x1C3A4A, 0xB9BDB4, 0xC8641E, 0xE2E3DD, 0x1F7A4A };
        static readonly GearRole[] Roles = { GearRole.DroneOperator, GearRole.Observer, GearRole.Marksman, GearRole.Crew, GearRole.Pilot, GearRole.AntiTank, GearRole.Radio, GearRole.Support, GearRole.Gunner, GearRole.Engineer, GearRole.Handler, GearRole.Mortarman, GearRole.Demolition };

        static ConfigEntry<bool> on;
        static readonly Dictionary<Actor, Worn> worn = new Dictionary<Actor, Worn>();
        static readonly Dictionary<Actor, GearRole> jobs = new Dictionary<Actor, GearRole>();
        static readonly Dictionary<Mesh, GearSkin> skins = new Dictionary<Mesh, GearSkin>();
        static readonly Dictionary<Mesh, GearFit> fits = new Dictionary<Mesh, GearFit>();
        static readonly Dictionary<Mesh, Dictionary<GearRole, Mesh>> built = new Dictionary<Mesh, Dictionary<GearRole, Mesh>>();
        static readonly Dictionary<Mesh, Mesh> packs = new Dictionary<Mesh, Mesh>();        // skin -> radio pack moved back (null = fits)
        static readonly HashSet<Mesh> movedPacks = new HashSet<Mesh>();
        static readonly int[] given = new int[Enum.GetValues(typeof(GearRole)).Length];
        static Material material;
        static GameModeBase match;
        static float next;
        static bool broken;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Interface", "RoleGear", true, "Soldiers with a special job wear matching gear on top of their skin: enemy drone operators, observers and marksmen, your squad's specialists, vehicle crews and pilots. Looks only.");
        }

        public static void Tick()
        {
            if (broken || on == null) return;
            if (Time.time < next && Time.time > next - 5f) return;
            next = Time.time + RoleGearModel.TickSeconds;
            try
            {
                var now = GameModeBase.activeGameMode;
                if (!ReferenceEquals(now, match)) { Summary(); match = now; Forget(); }
                if (match == null || ActorManager.instance == null || ActorManager.instance.actors == null) return;
                if (!on.Value) { if (worn.Count > 0) { foreach (var p in worn) if (p.Key != null) Strip(p.Key, p.Value); worn.Clear(); } return; }
                Jobs();
                foreach (var a in ActorManager.instance.actors) if (a != null) Dress(a);
            }
            catch (Exception e) { broken = true; Plugin.Log.LogWarning("[Gear] stopped: " + e); }
        }

        // ---------- who does what ----------
        static void Jobs()
        {
            jobs.Clear();
            if (!(match is SpecOpsMode)) return;
            foreach (var g in So01Director.garrisons)
            {
                if (g.Marksman != null) jobs[g.Marksman] = GearRole.Marksman;
                if (g.Observer != null) jobs[g.Observer] = GearRole.Observer;
            }
            foreach (var a in So05Drones.OperatorActors()) if (a != null) jobs[a] = GearRole.DroneOperator;
            foreach (var a in So09Dogs.Handlers()) jobs[a] = GearRole.Handler;
            SquadRoles.Gear(jobs);
        }

        static GearRole Seat(Actor a)
        {
            if (!a.IsSeated()) return GearRole.None;
            var s = a.seat; var v = s.vehicle;
            if (v == null) return GearRole.None;
            return RoleGearModel.CrewRole(s.IsDriverSeat() || s.HasAnyMountedWeapons(), v.isTurret, v.IsAircraft(), v.targetType == Actor.TargetType.Armored);
        }

        static void Dress(Actor a)
        {
            if (!a.aiControlled) return;
            Worn w; worn.TryGetValue(a, out w);
            if (a.dead)
            {
                // The body keeps its gear until the game takes the body away.
                if (w == null) return;
                w.Died = true;
                if (!a.ragdoll.ragdollObject.activeInHierarchy) { Strip(a, w); worn.Remove(a); }
                return;
            }
            if (w != null && w.Died) { Strip(a, w); worn.Remove(a); w = null; }      // the same soldier object, a new life
            if (!a.isRendered || a.skinnedRenderer == null) { if (w != null) { Strip(a, w); worn.Remove(a); } return; }

            GearRole job; jobs.TryGetValue(a, out job);
            bool mine = LocalPlayer.controller != null && LocalPlayer.squad != null && a.controller.GetSquad() == LocalPlayer.squad;
            var role = mine ? job : RoleGearModel.Pick(job, Seat(a), w != null ? w.Role : GearRole.None);   // your squad: specialists only, never crew gear
            known[a] = role;
            if (SoldierKit.Shows(a, role)) role = GearRole.None;                      // our own soldiers wear their job already
            bool leans = SoldierKit.Leans(a); if (leans && GearRoles.OnBack(role)) role = GearRole.None;      // off while he leans back in one of our vehicles
            if (a.accessoryRenderer.Count > 0) { FitRadioPack(a); var pack = RadioPack; if (pack != null && pack.mesh != null) foreach (var r in a.accessoryRenderer) { var s = r as SkinnedMeshRenderer; if (s != null && (s.sharedMesh == pack.mesh || movedPacks.Contains(s.sharedMesh)) && s.forceRenderingOff != leans) s.forceRenderingOff = leans; } }
            if (w != null && w.Role == role && w.Skin == SoldierKit.Full(a.skinnedRenderer.sharedMesh)) return;
            if (role != GearRole.None && !Ready(SoldierKit.Full(a.skinnedRenderer.sharedMesh), role)) return;      // as he is until it is measured
            if (w != null) { Strip(a, w); worn.Remove(a); }
            if (role != GearRole.None) Wear(a, role);
        }

        // What he does, whether or not he wears add-on gear for it.
        static readonly Dictionary<Actor, GearRole> known = new Dictionary<Actor, GearRole>();
        public static GearRole RoleOf(Actor a) { GearRole r; return a != null && known.TryGetValue(a, out r) ? r : GearRole.None; }

        // ---------- on and off ----------
        static void Wear(Actor a, GearRole role)
        {
            var skin = SoldierKit.Full(a.skinnedRenderer.sharedMesh);      // our soldiers change to simpler models far away, the gear stays
            var mesh = Gear(skin, role);
            var w = new Worn { Role = role, Skin = skin };
            if (mesh != null)
            {
                a.AddAccessory(new ActorAccessory(mesh, new[] { Mat() }));
                w.Body = Finish(a.accessoryRenderer); w.Rag = Finish(a.accessoryRagdollRenderer);
                if (given[(int)role]++ == 0)
                    Plugin.Log.LogInfo("[Gear] first " + role + ": " + a.name + ", team " + a.team + ", skin mesh '" + (skin != null ? skin.name : "none") + "'" + (Own(skin) ? "" : " can't be measured, default soldier's fit"));
            }
            worn[a] = w;
        }

        // His equipment is taken off (someone else has the role now).
        public static void TakeOff(Actor a)
        {
            Worn w;
            if (a != null) SoldierKit.TakePack(a);
            if (a == null || !worn.TryGetValue(a, out w)) return;
            Strip(a, w); worn.Remove(a);
        }

        // Any small object of ours lying in the world.
        internal static GameObject Prop(GearMesh g, string name, Vector3 at, Quaternion turn)
        {
            var m = new Mesh { name = name };
            m.vertices = g.V.Select(U).ToArray(); m.normals = g.N.Select(U).ToArray();
            m.uv = g.Paint.Select(p => new Vector2(((int)p + 0.5f) / Paint.Length, 0.5f)).ToArray();
            m.triangles = g.T.ToArray(); m.RecalculateBounds();
            var go = new GameObject(m.name);
            go.transform.position = at; go.transform.rotation = turn;
            go.AddComponent<MeshFilter>().mesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat();
            return go;
        }

        static Renderer Finish(List<Renderer> list)
        {
            var r = (SkinnedMeshRenderer)list[list.Count - 1];
            r.name = "Reloaded role gear";
            r.sharedMaterials = new[] { Mat() };                                      // one shared material instead of a copy per soldier
            var b = r.localBounds; b.Expand(0.6f); r.localBounds = b;                 // antennas and tripods reach past the body
            return r;
        }

        static void Strip(Actor a, Worn w)
        {
            if (w.Body != null) { a.accessoryRenderer.Remove(w.Body); UnityEngine.Object.Destroy(w.Body.gameObject); }
            if (w.Rag != null) { a.accessoryRagdollRenderer.Remove(w.Rag); UnityEngine.Object.Destroy(w.Rag.gameObject); }
            w.Body = w.Rag = null;
        }

        // ---------- the game's radio pack ----------
        static ActorAccessory RadioPack { get { var so = match as SpecOpsMode; return so != null ? so.commOfficerAccessory : null; } }

        public static bool HasRadioPack(Actor a)
        {
            var p = (GameModeBase.activeGameMode as SpecOpsMode)?.commOfficerAccessory;
            return p != null && p.mesh != null && a.accessoryRenderer != null
                && a.accessoryRenderer.Any(r => { var s = r as SkinnedMeshRenderer; return s != null && (s.sharedMesh == p.mesh || movedPacks.Contains(s.sharedMesh)); });
        }

        static void FitRadioPack(Actor a)
        {
            var pack = RadioPack;
            if (pack == null || pack.mesh == null) return;
            foreach (var r in a.accessoryRenderer.Concat(a.accessoryRagdollRenderer))
            {
                var s = r as SkinnedMeshRenderer;
                if (s == null || s.sharedMesh != pack.mesh) continue;
                var skin = SoldierKit.Full(a.skinnedRenderer.sharedMesh); if (!Ready(skin, GearRole.None)) return;
                var moved = MovedPack(skin, pack.mesh);
                if (moved != null) s.sharedMesh = moved;
            }
        }

        static Mesh MovedPack(Mesh skin, Mesh pack)
        {
            Mesh m;
            if (skin == null || packs.TryGetValue(skin, out m)) return skin == null ? null : packs[skin];
            packs[skin] = null;
            if (!pack.isReadable || !Own(skin)) return null;
            float d = RoleGearModel.PackShift(Fit(skin), Fit(Default));
            var rig = Rig(pack);
            if (d <= 0f || rig == null) return null;
            m = UnityEngine.Object.Instantiate(pack);
            m.name = pack.name + " (moved back)";
            var by = U(rig.DirToMesh(new V3(0f, 0f, -1f))) * (d * rig.Unit);
            m.vertices = pack.vertices.Select(v => v + by).ToArray();
            m.RecalculateBounds();
            movedPacks.Add(m);
            Plugin.Log.LogInfo("[Gear] radio pack moved back " + (d * 100f).ToString("0") + " cm for skin mesh '" + skin.name + "'");
            return packs[skin] = m;
        }

        // ---------- meshes ----------
        static Vector3 U(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static V3 G(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static Mesh Default { get { var s = ActorManager.instance.defaultActorSkin; return s != null && s.characterSkin != null ? s.characterSkin.mesh : null; } }

        // The skin itself can be measured (readable mesh on the soldier rig).
        static bool Own(Mesh skin) { return Skin(skin) != null; }

        static V3[] BonesOf(Mesh mesh) { return mesh.bindposes.Select(b => G(b.inverse.MultiplyPoint3x4(Vector3.zero))).ToArray(); }
        static GearSkin Rig(Mesh mesh) { return Rig(mesh.vertices, mesh.triangles, mesh.boneWeights, BonesOf(mesh)); }
        static GearSkin Rig(Vector3[] at, int[] tris, BoneWeight[] weights, V3[] bones) { return GearSkin.From(at.Select(G).ToArray(), tris, weights.Select(Main).ToArray(), bones); }

        // Measuring one of our detailed soldiers and fitting gear to him takes half a second (the first enemy pilot held the
        // game up that long), so it is done beside the game: false until it is there, asked again at the next look.
        class Measuring { public GearRole Role; public GearSkin Rig; public GearFit Fit; public GearMesh Shape; public volatile bool Done; public Exception Wrong; }
        static readonly Dictionary<Mesh, Measuring> measuring = new Dictionary<Mesh, Measuring>();
        static Mesh shapeFor; static GearRole shapeRole; static GearMesh shape;      // the last one that came back, for Gear right after

        static bool Ready(Mesh skin, GearRole role)
        {
            if (skin == null) return true;
            Measuring j;
            if (measuring.TryGetValue(skin, out j))
            {
                if (!j.Done) return false;
                measuring.Remove(skin);
                if (j.Wrong != null) { Plugin.Log.LogInfo("[Gear] skin mesh '" + skin.name + "': " + j.Wrong.Message); skins[skin] = null; return true; }
                skins[skin] = j.Rig; fits[skin] = j.Fit; shapeFor = skin; shapeRole = j.Role; shape = j.Shape;
            }
            GearSkin rig; bool known = skins.TryGetValue(skin, out rig); GearFit fit = null; if (known) fits.TryGetValue(skin, out fit);
            if (known && (rig == null || fit != null && (role == GearRole.None || Built(skin, role) || shapeFor == skin && shapeRole == role && shape != null))) return true;
            if (!skin.isReadable) { skins[skin] = null; return true; }
            j = measuring[skin] = new Measuring { Role = role, Rig = rig, Fit = fit }; var job = j;
            var at = known ? null : skin.vertices; var tris = known ? null : skin.triangles; var weights = known ? null : skin.boneWeights; var bones = known ? null : BonesOf(skin);
            System.Threading.ThreadPool.QueueUserWorkItem(x =>
            {
                try
                {
                    if (job.Rig == null) job.Rig = Rig(at, tris, weights, bones);
                    if (job.Fit == null) job.Fit = new GearFit(job.Rig);
                    if (job.Rig != null && job.Role != GearRole.None) job.Shape = RoleGearModel.Build(job.Role, job.Fit);
                }
                catch (Exception e) { job.Wrong = e; }
                job.Done = true;
            });
            return false;
        }
        static bool Built(Mesh skin, GearRole role) { Dictionary<GearRole, Mesh> set; Mesh m; return built.TryGetValue(skin, out set) && set.TryGetValue(role, out m) && m != null; }
        static int Main(BoneWeight w)
        {
            int i = w.boneIndex0; float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; i = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; i = w.boneIndex2; }
            return w.weight3 > best ? w.boneIndex3 : i;
        }

        static GearSkin Skin(Mesh mesh)
        {
            if (mesh == null) return null;
            GearSkin s;
            if (skins.TryGetValue(mesh, out s)) return s;
            try { s = mesh.isReadable ? Rig(mesh) : null; } catch (Exception e) { Plugin.Log.LogInfo("[Gear] skin mesh '" + mesh.name + "': " + e.Message); s = null; }
            return skins[mesh] = s;
        }

        static GearFit Fit(Mesh mesh)
        {
            GearFit f;
            if (mesh == null) return new GearFit(null);
            if (!fits.TryGetValue(mesh, out f)) fits[mesh] = f = new GearFit(Skin(mesh));
            return f;
        }

        static Mesh Gear(Mesh skin, GearRole role)
        {
            var source = Own(skin) ? skin : Default;             // same skeleton either way, only the thickness differs
            var rig = Skin(source);
            if (rig == null) return null;
            Dictionary<GearRole, Mesh> set;
            if (!built.TryGetValue(source, out set)) built[source] = set = new Dictionary<GearRole, Mesh>();
            Mesh m;
            if (set.TryGetValue(role, out m) && m != null) return m;
            var g = shapeFor == source && shapeRole == role && shape != null ? shape : RoleGearModel.Build(role, Fit(source));
            shapeFor = null; shape = null;
            m = new Mesh { name = "Reloaded gear " + role };
            m.vertices = g.V.Select(v => U(rig.ToMesh(v))).ToArray();
            m.normals = g.N.Select(v => U(rig.DirToMesh(v))).ToArray();
            m.uv = g.Paint.Select(p => new Vector2(((int)p + 0.5f) / Paint.Length, 0.5f)).ToArray();
            m.boneWeights = g.Bone.Select(b => new BoneWeight { boneIndex0 = b, weight0 = 1f }).ToArray();
            m.bindposes = source.bindposes;
            m.triangles = g.T.ToArray();
            m.RecalculateBounds();
            return set[role] = m;
        }

        static Material Mat()
        {
            if (material != null) return material;
            // The built-in primitive's lit material, as for the drones: no asset loading.
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            material = new Material(tmp.GetComponent<Renderer>().sharedMaterial) { name = "Reloaded role gear", color = Color.white };
            UnityEngine.Object.Destroy(tmp);
            var tex = new Texture2D(Paint.Length, 1, TextureFormat.RGBA32, false) { name = "Reloaded role gear", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < Paint.Length; i++) tex.SetPixel(i, 0, Theme.Hex(Paint[i]));
            tex.Apply(false, true);
            material.mainTexture = tex;
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.15f);
            return material;
        }

        // ---------- between matches ----------
        static void Summary()
        {
            if (given.Sum() > 0) Plugin.Log.LogInfo("[Gear] last match: " + string.Join(", ", Roles.Select(r => r + " " + given[(int)r]).ToArray()));
            Array.Clear(given, 0, given.Length);
        }

        static void Forget()
        {
            worn.Clear(); jobs.Clear(); known.Clear(); measuring.Clear(); shapeFor = null; shape = null;
            // Skins of mods that were unloaded.
            foreach (var k in built.Keys.Where(k => k == null).ToList()) { foreach (var m in built[k].Values) if (m != null) UnityEngine.Object.Destroy(m); built.Remove(k); }
            foreach (var k in packs.Keys.Where(k => k == null).ToList()) { if (packs[k] != null) { movedPacks.Remove(packs[k]); UnityEngine.Object.Destroy(packs[k]); } packs.Remove(k); }
            foreach (var k in skins.Keys.Where(k => k == null).ToList()) skins.Remove(k);
            foreach (var k in fits.Keys.Where(k => k == null).ToList()) fits.Remove(k);
        }
    }
}
