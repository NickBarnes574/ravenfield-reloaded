// Our own soldiers in the game (rules and parts: SoldierKitModel.cs, docs/CUSTOM_SOLDIERS.md). Purely visual.
// Every faction in every color is one more soldier skin in the game's own list, so a team wears it like any other skin and team
// files keep it by name. On such a team each soldier then wears the gear of his job, you wear your own, and soldiers far away get
// a simpler model. It only changes the mesh on the game's soldier: skeleton, hitboxes and the fallen body are the game's.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using LoadoutType = WeaponManager.WeaponEntry.LoadoutType;

namespace RavenfieldController
{
    internal static class SoldierKit
    {
        const float TickSeconds = 0.25f;

        static ConfigEntry<string> gear;
        static SoldierModelFile file;
        static bool failed;
        static readonly List<ActorSkin> skins = new List<ActorSkin>();
        static readonly Dictionary<ActorSkin, SoldierBuild> plain = new Dictionary<ActorSkin, SoldierBuild>();   // our skins, and whose they are
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
        static readonly Dictionary<Actor, int> levels = new Dictionary<Actor, int>();
        static readonly HashSet<Actor> bare = new HashSet<Actor>();                    // someone took his pack
        static Matrix4x4[] bind;
        static GameModeBase match;
        static float next;
        static int budget;

        public static void Bind(ConfigFile c)
        {
            gear = c.Bind("Game", "SoldierGear", "", "The gear on your own soldier, on a team that wears our soldiers: faction, color, headgear, eyewear, vest, pack, pads. Empty = your faction's own gear.");
        }

        // ================================================================ for the screens
        // Your own soldier. On a team of ours he has its faction and color; the parts are yours.
        public static SoldierBuild Mine
        {
            get
            {
                var team = Team(GameManager.PlayerTeam());
                if (string.IsNullOrEmpty(gear.Value)) return team ?? SoldierBuild.Of("eagle", "olive");
                var b = SoldierBuild.Read(gear.Value);
                return team != null ? b.InTeam(team.Faction, team.Color) : b;
            }
        }
        public static void Keep(SoldierBuild b) { gear.Value = b.Write(); }
        public static void Reset() { gear.Value = ""; }
        public static string GearText { get { return gear.Value ?? ""; } set { gear.Value = value ?? ""; } }      // the saved squads keep it, "" = the faction's own

        // The faction and color a team wears, null when it wears another skin.
        public static SoldierBuild Team(int team)
        {
            var gi = GameManager.instance != null ? GameManager.instance.gameInfo : null;
            return gi != null && team >= 0 && team < gi.team.Length ? Whose(gi.team[team].skin) : null;
        }
        public static void SetTeam(int team, string faction, string color)
        {
            var s = Skin(faction, color); if (s == null || team < 0 || team > 1) return;
            GameManager.instance.gameInfo.team[team].skin = s; SoldierSides.Remember(team);
            if (GameModeBase.activeGameMode != null && ActorManager.instance != null && ActorManager.instance.actorSkin != null) ActorManager.SetGlobalTeamSkin(team, Dressed(team, s));
        }
        public static ActorSkin Skin(string faction, string color)
        {
            Register();
            return skins.FirstOrDefault(s => plain[s].Faction == faction && plain[s].Color == color);
        }
        public static Color Rgb(string color) { return Paint(color, 0); }

        // Your soldier standing still with his hands where a gun goes: a plain object without game scripts, for a preview. "Gun" is where
        // the gun lies. The caller destroys it; the mesh is his alone, so destroy that too (it is on the MeshFilter).
        public static GameObject Stage(SoldierBuild b, bool enemy = false)
        {
            if (!Ready()) return null;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var p in b.Pieces())
            {
                var g = file.Pieces[p.Key][0]; int first = v.Count;
                for (int i = 0; i < g.Count; i++)
                {
                    var at = At(g, i, p.Value); var up = Normal(g, i); Vector3 q = Vector3.zero, m = Vector3.zero;
                    for (int k = 0; k < 4; k++)
                    {
                        float w = g.Weight[i * 4 + k] / 255f; if (w <= 0f) continue;
                        var t = file.Pose[g.Bone[i * 4 + k]];
                        q += w * new Vector3(t[0] * at.x + t[1] * at.y + t[2] * at.z + t[3], t[4] * at.x + t[5] * at.y + t[6] * at.z + t[7], t[8] * at.x + t[9] * at.y + t[10] * at.z + t[11]);
                        m += w * new Vector3(t[0] * up.x + t[1] * up.y + t[2] * up.z, t[4] * up.x + t[5] * up.y + t[6] * up.z, t[8] * up.x + t[9] * up.y + t[10] * up.z);
                    }
                    v.Add(Stand(q)); n.Add(Stand(m).normalized); uv.Add(Uv(g, i));
                }
                foreach (var t in g.Tris) tris.Add(first + t);
            }
            var mesh = new Mesh { name = "Reloaded soldier preview", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            var go = new GameObject("Reloaded soldier");
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = Material(Winter ? SoldierWinter.Paints(b.Color, enemy) : b.Color);
            var gun = new GameObject("Gun").transform; gun.SetParent(go.transform, false);
            var f = file.Gun; gun.localPosition = Stand(new Vector3(f[0], f[1], f[2])); gun.localRotation = Quaternion.LookRotation(Stand(new Vector3(f[3], f[4], f[5])), Vector3.up);
            return go;
        }
        static Vector3 Stand(Vector3 v) { return new Vector3(v.x, v.z, -v.y); }        // mesh space (z up, facing -y) to a standing object

        // ================================================================ winter
        // Only on a snow map, and only in the match: the army keeps its usual skin, so nothing of this is ever saved.
        static readonly Dictionary<string, ActorSkin> winter = new Dictionary<string, ActorSkin>();
        static bool Winter { get { return GameModeBase.activeGameMode != null && OwnMaps.Winter; } }
        static ActorSkin Dressed(int team, ActorSkin s)
        {
            var b = Whose(s); if (b == null || !OwnMaps.Winter) return s;                // another pack's soldiers stay as they are
            var paints = SoldierWinter.Paints(b.Color, SoldierWinter.Enemy(team, GameManager.PlayerTeam())); var key = b.Faction + " " + paints;
            ActorSkin w; if (winter.TryGetValue(key, out w)) return w;
            var own = ActorManager.instance.defaultActorSkin;
            w = new ActorSkin { name = s.name + ", winter", sourceMod = s.sourceMod, rigSettings = s.rigSettings, characterSkin = new ActorSkin.MeshSkin(s.characterSkin.mesh, new[] { Material(paints) }, -1),
                armSkin = Sleeves(own.armSkin, paints), kickLegSkin = Sleeves(own.kickLegSkin, paints) };
            plain[w] = b; return winter[key] = w;
        }
        // At the start of a match, once the teams have their skins and before anyone is there.
        public static void DressTeams()
        {
            var am = ActorManager.instance; if (!OwnMaps.Winter || am == null || am.actorSkin == null || !Ready()) return;
            for (int t = 0; t < 2; t++) { var s = Dressed(t, am.actorSkin[t]); if (s != am.actorSkin[t]) ActorManager.SetGlobalTeamSkin(t, s); }
        }

        // ================================================================ the skins
        static SoldierBuild Whose(ActorSkin s) { SoldierBuild b; return s != null && plain.TryGetValue(s, out b) ? b : null; }

        static bool Ready()
        {
            if (failed) return false;
            if (file != null) return true;
            try
            {
                var am = ActorManager.instance; if (am == null || am.defaultActorSkin == null || am.defaultActorSkin.characterSkin == null) return false;
                var own = am.defaultActorSkin.characterSkin; bind = own.mesh.bindposes;
                if (bind.Length != 19 || own.materials.Length == 0) throw new Exception("the game's soldier has " + bind.Length + " bones, not 19");
                using (var s = typeof(SoldierKit).Assembly.GetManifestResourceStream("soldiers.soldiers.bin"))
                {
                    var b = new byte[s.Length]; int n = 0; while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) break; n += k; }
                    file = SoldierModelFile.Read(b);
                }
                foreach (var f in SoldierBuild.All(SoldierSlot.Faction)) foreach (var c in SoldierBuild.All(SoldierSlot.Color))
                {
                    var b = SoldierBuild.Of(f.Key, c.Key);
                    var skin = new ActorSkin
                    {
                        name = f.Name + ", " + c.Name.ToLowerInvariant(), sourceMod = ModInformation.OfficialContent,
                        characterSkin = new ActorSkin.MeshSkin(MeshOf(b, 0), new[] { Material(c.Key) }, -1),
                        armSkin = Sleeves(am.defaultActorSkin.armSkin, c.Key), kickLegSkin = Sleeves(am.defaultActorSkin.kickLegSkin, c.Key),
                        rigSettings = new ActorSkin.RigSettings { version = ActorSkin.RigSettings.RigVersion.Unity_2020 },
                    };
                    skins.Add(skin); plain[skin] = b;
                }
                Plugin.Log.LogInfo("[Soldiers] " + skins.Count + " soldier skins ready, " + file.Pieces.Count + " pieces");
                return true;
            }
            catch (Exception e) { Fail(e); return false; }
        }
        static void Fail(Exception e) { failed = true; Plugin.Log.LogWarning("[Soldiers] off: " + e); }

        // The game's first-person arms and leg, in the uniform's color.
        static ActorSkin.MeshSkin Sleeves(ActorSkin.MeshSkin s, string color)
        {
            if (s == null || s.mesh == null) return s;
            var m = (Material[])s.materials.Clone();
            if (s.teamMaterial >= 0 && s.teamMaterial < m.Length)
                m[s.teamMaterial] = new Material(m[s.teamMaterial] != null ? m[s.teamMaterial] : Material(color)) { name = "Reloaded sleeve " + color, color = Paint(color, 0), mainTexture = null };
            return new ActorSkin.MeshSkin(s.mesh, m, -1);
        }

        // The game empties its list when it reloads content, so this runs again and again and mostly does nothing.
        static void Register()
        {
            if (!Ready()) return;
            var list = ModManager.instance != null ? ModManager.instance.actorSkins : null;
            if (list != null && !list.Contains(skins[0])) list.AddRange(skins);
        }

        // ================================================================ models
        static Vector3 At(SoldierPiece g, int i, float back) { return new Vector3(g.Pos[i * 3], g.Pos[i * 3 + 1] + back, g.Pos[i * 3 + 2]); }
        static Vector3 Normal(SoldierPiece g, int i) { return new Vector3(g.Normal[i * 3], g.Normal[i * 3 + 1], g.Normal[i * 3 + 2]).normalized; }
        // Across: the paint. Up: its shade, smooth from corner to corner (texel centers, so neither paints nor ends mix).
        static Vector2 Uv(SoldierPiece g, int i) { return new Vector2((g.Color[i] + 0.5f) / file.Paints, (g.Shade[i] / 255f * (file.Shades - 1) + 0.5f) / file.Shades); }
        static Color Paint(string color, int paint)
        {
            byte[] c; if (!Ready() && file == null || !file.Colors.TryGetValue(color, out c)) return Color.gray;
            int i = (file.Shades / 2 * file.Paints + paint) * 3; return new Color32(c[i], c[i + 1], c[i + 2], 255);
        }

        static Material Material(string color)
        {
            Material m; if (paints.TryGetValue(color, out m) && m != null) return m;
            var c = file.Colors[color];
            var tex = new Texture2D(file.Paints, file.Shades, TextureFormat.RGBA32, false) { name = "Reloaded soldier " + color, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < file.Shades; y++) for (int x = 0; x < file.Paints; x++) { int i = (y * file.Paints + x) * 3; tex.SetPixel(x, y, new Color32(c[i], c[i + 1], c[i + 2], 255)); }
            tex.Apply(false, true);
            // a copy of the game's own soldier material: same shader, so night vision's glow keeps working
            m = new Material(ActorManager.instance.defaultActorSkin.characterSkin.materials[0]) { name = "Reloaded soldier " + color, color = Color.white, mainTexture = tex };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
            // cloth has no shine: the game's sun laid a pale film over every color
            m.SetFloat("_Metallic", 0f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_GlossyReflections", 0f); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            return paints[color] = m;
        }

        // The mesh does not know its color, so one is shared by all colors.
        static readonly string[] LevelNames = { "near ", "middle ", "far ", "distant " };
        static string KeyOf(SoldierBuild b, int level) { return LevelNames[level] + string.Join(" ", b.Pieces().Select(p => p.Key).ToArray()); }
        // The numbers of a mesh, put together away from the game's own thread: 60,000 corners would hold a frame up.
        class Model { public Vector3[] V, N; public Vector2[] Uv; public BoneWeight[] W; public int[] Tris; public Bounds Box; public volatile bool Done; public volatile Exception Wrong; }
        static readonly Dictionary<string, Model> making = new Dictionary<string, Model>();

        static void Make(Model o, List<KeyValuePair<string, float>> pieces, int level)
        {
            int count = pieces.Sum(p => file.Pieces[p.Key][level].Count), at = 0, ti = 0;
            var v = o.V = new Vector3[count]; var n = o.N = new Vector3[count]; var uv = o.Uv = new Vector2[count]; var w = o.W = new BoneWeight[count];
            var tris = o.Tris = new int[pieces.Sum(p => file.Pieces[p.Key][level].Tris.Length)]; Vector3 lo = Vector3.one * 9f, hi = -lo;
            foreach (var p in pieces)
            {
                var g = file.Pieces[p.Key][level];
                foreach (var t in g.Tris) tris[ti++] = at + t;
                for (int i = 0; i < g.Count; i++, at++)
                {
                    v[at] = At(g, i, p.Value); n[at] = Normal(g, i); uv[at] = Uv(g, i); int k = i * 4; lo = Vector3.Min(lo, v[at]); hi = Vector3.Max(hi, v[at]);
                    w[at] = new BoneWeight { boneIndex0 = g.Bone[k], boneIndex1 = g.Bone[k + 1], boneIndex2 = g.Bone[k + 2], boneIndex3 = g.Bone[k + 3],
                        weight0 = g.Weight[k] / 255f, weight1 = g.Weight[k + 1] / 255f, weight2 = g.Weight[k + 2] / 255f, weight3 = g.Weight[k + 3] / 255f };
                }
            }
            o.Box = new Bounds((lo + hi) * 0.5f, hi - lo);
        }
        static Mesh Finish(string key, Model o)
        {
            var m = new Mesh { name = "Reloaded soldier " + key, indexFormat = o.V.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, vertices = o.V, normals = o.N, uv = o.Uv, boneWeights = o.W, bindposes = bind };
            m.SetTriangles(o.Tris, 0, false); m.bounds = o.Box;
            UnityEngine.Object.DontDestroyOnLoad(m);
            keys[m] = key; return meshes[key] = m;
        }
        // The detailed model of the same soldier: add-on gear is measured on it, whatever level he wears. Any other mesh is its own.
        static readonly Dictionary<Mesh, string> keys = new Dictionary<Mesh, string>();
        public static Mesh Full(Mesh m)
        {
            string k; Mesh near; if (m == null || !keys.TryGetValue(m, out k)) return m;
            return meshes.TryGetValue(LevelNames[0] + k.Substring(k.IndexOf(' ') + 1), out near) && near != null ? near : m;
        }
        static Mesh MeshOf(SoldierBuild b, int level)
        {
            var key = KeyOf(b, level); Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m;
            var o = new Model(); Make(o, b.Pieces(), level); return Finish(key, o);
        }
        // The same without waiting: null until it is there. He keeps what he wears so long.
        static Mesh Later(SoldierBuild b, int level, string key)
        {
            Model o;
            if (!making.TryGetValue(key, out o))
            {
                o = making[key] = new Model(); var job = o; var pieces = b.Pieces();
                System.Threading.ThreadPool.QueueUserWorkItem(x => { try { Make(job, pieces, level); } catch (Exception e) { job.Wrong = e; } job.Done = true; });
                return null;
            }
            if (!o.Done || budget-- <= 0) return null;                                   // one new model at a time, the rest next time round
            making.Remove(key); if (o.Wrong != null) throw o.Wrong;
            return Finish(key, o);
        }

        // ================================================================ in the match
        // Who a soldier belongs to, null when he wears any other skin (his own, a Workshop one, the game's).
        static SoldierBuild Ours(Actor a)
        {
            if (failed || file == null || a == null || a.team < 0 || a.team > 1) return null;
            if (a.overrideActorSkin != null) return Whose(a.overrideActorSkin);
            var am = ActorManager.instance; return am.actorSkin != null ? Whose(am.actorSkin[a.team]) : null;
        }
        // The add-on gear (RoleGear) stays off a soldier of ours whose own model already shows his job.
        public static bool Shows(Actor a, GearRole r) { return r != GearRole.None && SoldierBuild.Covers(r) && Ours(a) != null; }
        public static void TakePack(Actor a) { if (Ours(a) != null) { bare.Add(a); Dress(a, true); } }

        public static void Tick()
        {
            if (failed || Time.unscaledTime < next && Time.unscaledTime > next - 5f) return;
            next = Time.unscaledTime + (making.Count > 0 ? 0.05f : TickSeconds);          // some wait for their gear: look more often, still one model at a time
            try
            {
                Register();
                var now = GameModeBase.activeGameMode;
                if (!ReferenceEquals(now, match)) { match = now; levels.Clear(); bare.Clear(); }
                if (match == null || file == null || ActorManager.instance == null || ActorManager.instance.actors == null) return;
                budget = 1;
                foreach (var a in ActorManager.instance.actors) if (a != null) Dress(a, false);
            }
            catch (Exception e) { Fail(e); }
        }

        // The job says it first; without one, what he carries.
        static GearRole Job(Actor a)
        {
            var r = RoleGear.RoleOf(a); if (r != GearRole.None || a.weapons == null) return r;
            foreach (var w in a.weapons)
            {
                if (w == null || w.weaponEntry == null) continue;
                switch (w.weaponEntry.type)
                {
                    case LoadoutType.AntiArmor: if (a.actorIndex % 3 == 0) return GearRole.AntiTank; break;   // the game hands launchers to nearly half of them; as many rocket packs look all the same
                    case LoadoutType.ResupplyHealth: return GearRole.Support;
                    case LoadoutType.ResupplyAmmo: return GearRole.Gunner;
                    case LoadoutType.Repair: return GearRole.Engineer;
                }
            }
            return GearRole.None;
        }

        // In a seat with a backrest in one of our vehicles the pack is off: it would stick out through the backrest (the medic's box in the UAZ).
        internal static bool Leans(Actor a) { var x = a.seat; if (a.dead || x == null) return false; var o = OwnVehicles.Of(x.vehicle); return o != null && (x.animation == Seat.SitAnimation.Chair || o.State != null && o.State.Spec.Saddle && x == x.vehicle.seats[0]); }      // on a snowmobile the other man is right behind him

        static void Dress(Actor a, bool now)
        {
            var team = Ours(a); if (team == null || a.skinnedRenderer == null) return;
            if (a.dead && !now) { levels.Remove(a); return; }                              // a body keeps what he wore
            if (!a.dead && !now && bare.Contains(a) && RoleGear.RoleOf(a) != GearRole.None) bare.Remove(a);   // a new life or a new job
            SoldierBuild b; GearRole role = GearRole.None;
            if (!a.aiControlled) b = Mine.InTeam(team.Faction, team.Color);
            else { role = Job(a); b = SoldierBuild.For(team.Faction, team.Color, role); }
            if (bare.Contains(a) || RoleGear.HasRadioPack(a) || Leans(a)) b = b.NoPack();

            int was; if (!levels.TryGetValue(a, out was)) was = -1;
            int level = levels[a] = Level(a, was); Mesh m;
            if (level > 0 && !SoldierBuild.Covers(role) && (!meshes.TryGetValue(KeyOf(b, 0), out m) || m == null)) level = 0;      // add-on gear is measured on the near model: that one first
            var key = KeyOf(b, level);
            if (!meshes.TryGetValue(key, out m) || m == null)
            {
                m = now ? MeshOf(b, level) : Later(b, level, key);
                if (m == null) return;
            }
            if (a.skinnedRenderer.sharedMesh != m) a.skinnedRenderer.sharedMesh = m;
            if (a.skinnedRendererRagdoll != null && a.skinnedRendererRagdoll.sharedMesh != m) a.skinnedRendererRagdoll.sharedMesh = m;
        }

        // For the test labs: how many living soldiers of ours wear which level, and their triangles.
        public static string Count()
        {
            var n = new int[SoldierBuild.Levels]; long tris = 0; int seen = 0;
            foreach (var a in levels.Keys)
            {
                string k; var m = a != null && !a.dead && a.skinnedRenderer != null ? a.skinnedRenderer.sharedMesh : null; if (m == null || !keys.TryGetValue(m, out k)) continue;
                for (int i = 0; i < n.Length; i++) if (k.StartsWith(LevelNames[i])) n[i]++;
                if (a.skinnedRenderer.isVisible) { seen++; tris += m.GetIndexCount(0) / 3; }
            }
            return string.Join(", ", n.Select((x, i) => LevelNames[i] + x).ToArray()) + "; " + seen + " drawn, " + tris + " triangles";
        }

        static int Level(Actor a, int was)
        {
            var c = FpsActorController.instance != null ? FpsActorController.instance.GetActiveCamera() : null; if (c == null) c = Camera.main;
            return c == null ? 0 : SoldierBuild.Level(Vector3.Distance(c.transform.position, a.Position()), c.fieldOfView, Screen.height, was);
        }

        public static class Patches
        {
            // Our skins are in the list before the game sorts it and reads team files.
            [HarmonyPrefix, HarmonyPatch(typeof(ModManager), "SortContent")]
            static void Sort() { try { Register(); } catch (Exception e) { Fail(e); } }
        }
    }
}
