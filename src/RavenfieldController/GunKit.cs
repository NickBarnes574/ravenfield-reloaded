// The player's own low-poly guns with parts to choose (Nick, 29 Dec 2026, after Metal Gear Solid 5 and the Bacon Loadout
// Editor). First gun: the game's M4, the PATRIOT. Guns, parts and numbers: GunKitModel.cs (tested); models: assets/weapons,
// one file per gun and attachments.bin with everything that fits a rail or a muzzle thread, on any gun.
//
// The game's rifle stays underneath: its hands, animations, sounds and scripts do the work, only its meshes are taken off
// and ours hung on the same moving pieces (body, magazine, charging handle, launcher tube). So reloading works as before.
//   - Aiming: the game's aim pose fits its own sight. Ours sit at other heights, so the whole gun moves by the difference.
//   - Dot and ring: the game's own trick, a picture that only shows through a pane of glass.
//     What it shows is drawn for your screen (ScopeModel.Floating), and the glass has a look of its own (ScopeModel.Glass).
//   - Magnifier: swings in behind the holographic sight, then it is a scope.
//   - Scopes: the game hides the gun while you look through one, Scopes.cs draws the view and zooms.
//   - Second weapons: the game's PATRIOT GL is taken instead, with the same model on it. The M203 moves as the game's own,
//     the M320's barrel swings out instead, and the M26 is that launcher with a shotgun's numbers: its magazine follows the
//     hand, and it aims with the rifle's sight.
// Single player, your gun only. Soldiers keep the game's rifle. Everything changes on your copy, never on the prefab.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.GunKitModel;

namespace RavenfieldController
{
    internal static class GunKit
    {
        static readonly Quaternion SeatTurn = Quaternion.Euler(90f, 0f, 0f);     // our gun on the game's body: its axes are turned a quarter
        const float AimSeconds = 0.157f;                         // the game's own blend into that pose
        static readonly Dictionary<string, ScopeZoom> zooms = new Dictionary<string, ScopeZoom>();

        // Poses of the game's rifle body, from its animations: aiming, standing still, and aiming its launcher over the first mark.
        static readonly Vector3 AimPose = new Vector3(0f, -0.0753f, 0.2192f), IdlePose = new Vector3(0.0899f, -0.1048f, 0.2745f), LauncherPose = new Vector3(0.039f, -0.0725f, 0.1853f);
        const float MarkAhead = -7f;                             // metres along the body, whose front is -y
        const float LauncherTilt = 1.3f;                         // degrees between the two
        static readonly Vector3 ShellRest = new Vector3(0f, -0.2367f, -0.0424f);    // the loaded shell on the body in those animations
        const int ShotRounds = 5, ShotSpare = 25;                // the M26: a five round magazine and five more

        class Fitted
        {
            public GunSecond Kind; public Weapon Alt; public float AltAim; public bool AltMoved; public Transform Tube, Shell, Moving; public Vector3 TubeRest, MovingRest; public Renderer[] ShellLooks; public Transform UpOutside, DownOutside; public GameObject AltScope;
            public Transform Mark, Pane, Magnifier; public Vector3 MarkFar; public string MarkId; public int MarkFor; public Mesh OwnMark; public Vector3[] MarkAt; public Color[] MarkLit; public Vector2 PaneHalf; public bool Window; public float In; public bool Through;      // the floating dot or ring; the swinging magnifier
            public Binoculars.Arm Left; public Quaternion LeftUpper, LeftFore, MagRest; public Transform Mag; public float Lift; public Binoculars.Arm Right; public Quaternion RightUpper, RightFore; public bool NextUp; public float Swap; public Transform[] Loaded; public Transform Pull, Bolt, ShellOf, ShellOurs; public Vector3 PullRest; public Renderer ShellLook;      // a pump gun (Pumped)
            public Transform[] Bones; public Vector3[] RestAt, WasAt, PutAt; public Quaternion[] RestTurn, WasTurn, PutTurn; public bool Loads; public float Since, U, Mix, Raise; public Vector3 RightAt; public Quaternion RightTurn;      // a rocket from the front (Loading)
                // the left arm, and how it was left: as long as the animation hasn't moved it, it is done
            public ParticleSystem[] Empties; public float Loading; public bool Thrown, Leans;      // a bolt worked by hand (Worked)
            public GameObject[] Still, Moving2, Spares; public Transform[] Limbs, Cords; public Transform Slide; public float ShotAt = -9f; public int Had = 1;      // a crossbow (Bow): cocked and still, and the same in motion
            public Steady Steady;                                                  // the left hand stays on the gun while it comes up (Steadied)
            public Transform Swing, Drum; public GameObject[] Live, Empty; public float Turned = -1f; public int Ammo = -1, Gone, ToLoad, Home; public AudioSource Click;      // a cylinder that swings out (Cylinder)
            public readonly BurstModel Burst = new BurstModel();
            public Weapon W; public GunBuild B; public Transform Body; public Vector3 Shift; public float Aim, Reload, Plain, Pace = 1f;
            public GameObject Muzzle, MuzzleOutside, Up, Down; public bool Second, Prone; public Light Torch; public Renderer Dot; public bool Quiet; public GameObject Scope; public ScopeZoom Zoom; public ScopeView View; public float ZoomTo; public string ZoomName;
        }

        static ConfigEntry<bool> on;
        static readonly Dictionary<string, ConfigEntry<string>> saved = new Dictionary<string, ConfigEntry<string>>();
        static ConfigEntry<KeyCode> torchKey;
        static readonly Dictionary<string, GunModelFile> models = new Dictionary<string, GunModelFile>();
        static bool failed, torchOn = true; static GunSpec swapped, enemys; static Entry chosen, had;      // enemys: what an enemy gets for the gun he had (EnemyGuns)
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
        static readonly Dictionary<Weapon, Fitted> guns = new Dictionary<Weapon, Fitted>(), mates = new Dictionary<Weapon, Fitted>();      // yours, your squadmates'
        static Material dotReticle, spot, pane; static Mesh windowGlass, lensGlass;
        static Mesh disc; static ScopePicture[] screen;
        static readonly FieldInfo altSights = AccessTools.Field(typeof(Weapon), "hasAlternateSightModes"), smoothSights = AccessTools.Field(typeof(Weapon), "notifySmoothSightMode");

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Game", "CustomGuns", true, "The PATRIOT is our own low-poly M4, the SIGNAL DMR our own M21, the HMG our own M249 and the S-IND7 our own M17, the RK-44 our own AK-74, the SL-DEFENDER our own Barrett M107, the RIPCORD our own MP5, the AUTOMATICO our own Skorpion, the 76 EAGLE our own Mossberg 590A1, the DAGGER our own AT4, the SLAM-R our own RPG-7, the SUPERNOVA our own M240B, the PATRIOT TAC our own M16A4, the RECON LRR our own Dragunov SVD, the M1 GARRET our own RPD, the INGRESS 700 our own Makarov, the THUMPER our own M32, the GREASER our own PKM, the JOLT-20-S our own Mk 18, the QUICKSILVER our own AS Val, with parts you choose, a SCAR-H, a Saiga-12, a Shmel, an M24 and a crossbow of our own beside them, the squad leader kit our own binoculars and the frag grenade our own M67 (the enemy throws the RGD-5 on our own maps), and the game's remote charge our own C4, with a Claymore beside it, and an M84 stun grenade beside the smoke grenade. Off = the game's rifles. Applies the next time you get the gun.");
            foreach (var g in GunSpec.All) saved[g.Id] = c.Bind("Game", g.Setting, g.Plain, "The parts on your " + g.Name + ": sight, muzzle, barrel, under the barrel, side rail, magazine, stock, paint, magazine color. Change it in the game, on the loadout screen.");
            torchKey = c.Bind("Keyboard", "GunLightKey", KeyCode.L, "Keyboard: tap for the flashlight on your gun (or its laser, if it has no light), hold for the gun wheel. On a controller: D-pad left.");
        }

        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }
        public static bool On { get { return on != null && on.Value && !failed && !Coop; } }
        // Your build of a gun; keeping one saves it for the gun it is for.
        public static GunBuild BuildOf(GunSpec g) { return GunBuild.Parse(saved[g.Id].Value, g); }
        public static GunBuild BuildOf(Entry e) { var g = SpecOf(e); return g != null ? BuildOf(g) : null; }
        public static void Keep(GunBuild b) { saved[b.Gun.Id].Value = b.ToString(); if (b.Stats().Quiet) Silencers.NewBuild(); }
        public static GunBuild Build { get { return BuildOf(GunSpec.M4); } set { Keep(value); } }       // the M4's

        static bool Official(Entry e) { return e.sourceMod == null || e.sourceMod.isOfficialContent; }
        // Which of our guns stands in for this one of the game, or has this place of its own (null = none).
        public static GunSpec SpecOf(Entry e)
        {
            if (!On || e == null || e.prefab == null || !Official(e)) return null;
            foreach (var g in GunSpec.All) if (g.Prefab == e.prefab.name) return g;
            return null;
        }
        // The name in the lists: our guns go by their own.
        public static string Called(string name)
        {
            if (Binoculars.Called(name)) return Binoculars.Name; if (Javelin.Called(name)) return JavelinModel.Name; if (Stinger.Called(name)) return StingerModel.Name; if (Grenades.Called(name)) return GrenadeSpec.M67.Name; var gadget = Gadgets.Called(name); if (gadget != null) return gadget; var kit = SquadKit.Called(name); if (kit != null) return kit;
            if (On && WeaponManager.instance != null) foreach (var g in GunSpec.All) { var e = Of(g.Prefab); if (e != null && e.name == name) return g.Name; }
            return name;
        }
        public static bool Fits(Entry e) { return SpecOf(e) != null; }
        // The game's gun one of ours stands in for; null = ours are off, or it isn't there.
        public static Entry EntryOf(GunSpec g) { var e = On && WeaponManager.instance != null ? Of(g.Prefab) : null; return e != null && Of(g.Carrier) != null ? e : null; }
        // No army has the HMG by itself and the AK belongs to the enemy's, but ours are yours to take, the Javelin, the C4, the Claymore and the M84 with every army.
        static bool AlwaysYours(Entry e) { var g = SpecOf(e); return (g != null && g.Always || Javelin.Is(e) || Gadgets.Is(e) || Flashbang.Is(e)) && !e.hidden; }
        internal static Entry Of(string prefab) { return WeaponManager.instance.allWeapons.FirstOrDefault(e => e != null && e.prefab != null && e.prefab.name == prefab && Official(e)); }

        public static bool Dressed(Weapon w) { return w != null && (guns.ContainsKey(w) || mates.ContainsKey(w)); }
        // The build has a silencer of its own, whatever the squad's switch says.
        // Its barrel is the silencer, as on the MP5SD: the switch can't take it off.
        public static bool SilencerStays(Weapon w) { Fitted f; return w != null && (guns.TryGetValue(w, out f) || mates.TryGetValue(w, out f)) && f.B.Part(GunSlot.Barrel).Quiet; }
        public static bool OwnSilencer(Weapon w) { Fitted f; return w != null && (guns.TryGetValue(w, out f) || mates.TryGetValue(w, out f)) && f.B.Stats().Quiet; }

        // A gun of ours that fires a few rounds a pull: how many, 0 = it doesn't or is set to single shots.
        static int BurstOf(Weapon w, out Fitted f) { f = null; return w != null && w.configuration.auto && (guns.TryGetValue(w, out f) || mates.TryGetValue(w, out f)) ? f.B.Gun.Shots.Burst : 0; }
        public static int BurstSize(Weapon w) { Fitted f; return w != null && guns.TryGetValue(w, out f) ? f.B.Gun.Shots.Burst : 0; }

        // ================================================================ meshes and paint
        const string Shared = "attachments";
        static GunModelFile Model(string name)
        {
            GunModelFile g; if (models.TryGetValue(name, out g)) return g;
            using (var s = typeof(GunKit).Assembly.GetManifestResourceStream("weapons." + name + ".bin"))
            {
                var b = new byte[s.Length]; int n = 0; while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) break; n += k; }
                return models[name] = GunModelFile.Read(b);
            }
        }

        const int TexW = 512, TexH = 256, Strip = 8, Cell = 9;          // the paint picture: a strip of plain colors, the camouflage above it
        const float CamoZ = -0.45f, CamoY = -0.24f, CamoW = 0.95f, CamoH = 0.46f;    // the side of the gun it covers, metres
        static bool IsCamo(string paint) { return paint == "woodland" || paint == "desert" || paint == "snow" || paint == "night" || paint == "rust"; }

        // Paint of the gun, part of the world and not of the interface: { metal, plastic } or the three camouflage colors.
        static uint[] PaintOf(string id)
        {
            switch (id)
            {
                case "gray": return new uint[] { 0x6B7178, 0x4C5057 };
                case "tan": return new uint[] { 0x8C7A5C, 0x6E5E46 };
                case "olive": return new uint[] { 0x555C3C, 0x434A30 };
                case "woodland": return new uint[] { 0x3D4A30, 0x5B4A33, 0x23271F };
                case "desert": return new uint[] { 0xA08A66, 0x7A6446, 0xB9A988 };
                case "snow": return new uint[] { 0xC9CDD0, 0x9BA3A9, 0xE2E5E6 };
                case "night": return new uint[] { 0x1C2230, 0x2B3447, 0x12151D };
                case "rust": return new uint[] { 0x6A4632, 0x453A35, 0x7D5A41 };
                default: return null;                                                  // black: as the model comes
            }
        }
        static readonly uint[] PaintedBlack = { 0x2B2E34, 0x24262A };                     // over a gun that comes in another color

        // The colors of a paint for the customize screen, darkest use first.
        public static Color[] Colors(string id, GunBuild b)
        {
            if (id != "own") return Colors(id);
            if (b.Gun.OwnColors) { var o = Model(b.Gun.Model); var c = o.Rgb[o.Colors[b.Gun.Painted[0]]]; return new Color[] { new Color32(c[0], c[1], c[2], 255) }; }
            var g = Model(Shared); var rgb = g.Rgb[g.Colors[b[GunSlot.Stock] == "walnut" ? "wood" : b.Gun.Painted[0]]]; return new Color[] { new Color32(rgb[0], rgb[1], rgb[2], 255) };
        }
        static Color[] Colors(string id) { var c = PaintOf(id) ?? new uint[] { 0x2B2E34 }; return (IsCamo(id) ? c : c.Take(1)).Select(x => Theme.Hex((int)x)).ToArray(); }

        // What a magazine is painted in: null = as the model comes.
        static uint[] MagazineOf(string id)
        {
            switch (id)
            {
                case "black": return new uint[] { 0x26282C };
                case "gray": return new uint[] { 0x55575A };
                case "earth": return new uint[] { 0x79634A };
                case "sand": return new uint[] { 0xB49F7A };
                case "olive": return new uint[] { 0x4B5337 };
                default: return null;
            }
        }
        // The colors of a magazine color on this build, for the customize screen.
        public static Color[] MagazineColors(string id, GunBuild b)
        {
            if (id == "gun") return b[GunSlot.Paint] == "own" ? MagazineColors("own", b) : Colors(b[GunSlot.Paint]);
            string mag = b[GunSlot.Magazine]; var c = MagazineOf(id);
            if (c == null && (mag == "box" || mag == "can200" || mag == "pouch" || mag == "soft100" || mag == "akrust" || mag == "rpdbag" || mag == "pkmbox" || mag == "pkmcan" || mag == "scar20" || mag == "scar10" || b.Gun.Pistol)) { var g = Model(Shared); var rgb = g.Rgb[g.Colors[b.Gun.Pistol ? "sand" : mag == "scar20" || mag == "scar10" ? "sand2" : mag == "akrust" ? "bakelite" : mag == "pkmbox" || mag == "pkmcan" ? "olive" : mag == "box" || mag == "can200" || mag == "rpdbag" ? "drab" : "tan"]]; return new Color[] { new Color32(rgb[0], rgb[1], rgb[2], 255) }; }
            return new[] { Theme.Hex((int)(c != null ? c[0] : mag == "30" || mag == "dual" ? 0x5E4F3Cu : 0x26282Cu)) };
        }

        static readonly string[] MagazinePaint = { "metal", "poly", "tan2", "tan", "drab", "sand", "sand2", "bakelite" };
        // magazine: id is "own", a magazine color, or a paint of the gun; it covers the tan of the EPM, the M249's box and pouch, the M240B's pack and can and the floor of the M17's too.
        static Material Paint(GunSpec gun, string id, bool magazine)
        {
            Material m;
            string key = magazine ? "magazine " + id : gun.Id + " " + id; var painted = magazine ? MagazinePaint : gun.Painted;
            if (paints.TryGetValue(key, out m) && m != null) return m;
            var c = PaintOf(id); var g = Model(!magazine && gun.OwnColors ? gun.Model : Shared);      // every other model file has the same colors
            bool camo = IsCamo(id); if (id == "black" && Array.IndexOf(gun.Mounts, GunSpec.OwnPaint) >= 0) c = PaintedBlack;
            if (magazine) { var one = MagazineOf(id); if (one != null) c = one; else if (id == "own") c = null; }
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { name = "Reloaded gun " + id, wrapMode = TextureWrapMode.Clamp, filterMode = camo ? FilterMode.Bilinear : FilterMode.Point };
            var px = new Color[TexW * TexH];
            foreach (var kv in g.Colors)
            {
                var rgb = g.Rgb[kv.Value]; Color plain = new Color32(rgb[0], rgb[1], rgb[2], 255);
                if (c != null && !camo && Array.IndexOf(painted, kv.Key) >= 0) plain = Theme.Hex((int)c[(kv.Key == "poly" || kv.Key == "tube2" || kv.Key == "sand" || kv.Key == "sand2") && c.Length > 1 ? 1 : 0]);
                Cells(px, kv.Value, plain);
            }
            if (camo)
                for (int y = Strip; y < TexH; y++) for (int x = 0; x < TexW; x++)
                    px[y * TexW + x] = Theme.Hex((int)c[M.Camo(CamoZ + CamoW * x / TexW, CamoY + CamoH * (y - Strip) / (TexH - Strip))]);
            tex.SetPixels(px); tex.Apply(false, true);
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);                   // the built-in lit material, as for the drones
            m = new Material(tmp.GetComponent<Renderer>().sharedMaterial) { name = "Reloaded gun " + id, color = Color.white, mainTexture = tex };
            UnityEngine.Object.Destroy(tmp);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.28f);
            // Painted, not polished: with highlights a black gun reads as gray metal in any light (trials of 0.85.20.118 to .175).
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_GlossyReflections", 0f); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
            return paints[key] = m;
        }

        // One color in the strip, and beside it the same on worn edges.
        static void Cells(Color[] px, int color, Color plain)
        {
            for (int e = 0; e < 2; e++)
            {
                var k = plain; if (e == 1) for (int i = 0; i < 3; i++) k[i] = Mathf.Min(1f, k[i] * 1.22f + .03f);   // worn edges
                for (int x = 0; x < Cell; x++) for (int y = 0; y < Strip; y++) px[y * TexW + (color * 2 + e) * Cell + x] = k;
            }
        }

        // A piece from the gun's own model or the shared attachments. at: where it goes, so a camouflage runs on across the parts.
        static Mesh Piece(GunSpec gun, GunPlace at, bool camo)
        {
            var g = Model(gun.Model); string name = at.Name, file = gun.Model; if (gun.Also != null && !g.Pieces.ContainsKey(name)) { g = Model(gun.Also); file = gun.Also; } if (!g.Pieces.ContainsKey(name)) { g = Model(Shared); file = Shared; }
            string key = file + "/" + name + (camo ? "+" + gun.Id + at.Y.ToString("0.000") + "," + at.Z.ToString("0.000") : ""); Mesh m;
            if (meshes.TryGetValue(key, out m) && m != null) return m;
            var p = g.Pieces[name]; var painted = (name.StartsWith("mag_") ? MagazinePaint : gun.Painted).Where(g.Colors.ContainsKey).Select(x => g.Colors[x]).ToArray();
            var v = new Vector3[p.Count]; var n = new Vector3[p.Count]; var uv = new Vector2[p.Count];
            for (int i = 0; i < p.Count; i++)
            {
                v[i] = new Vector3(p.Pos[i * 3], p.Pos[i * 3 + 1], p.Pos[i * 3 + 2]);
                n[i] = new Vector3(p.Normal[i * 3], p.Normal[i * 3 + 1], p.Normal[i * 3 + 2]).normalized;
                int c = p.Color[i];
                if (camo && Array.IndexOf(painted, c / 2) >= 0)
                {
                    float up = at.Y + v[i].y + (Mathf.Abs(n[i].y) > 0.7f ? v[i].x : 0f), along = at.Z + v[i].z + (Mathf.Abs(n[i].z) > 0.7f ? v[i].x : 0f);
                    uv[i] = new Vector2(Mathf.Clamp01((along - gun.CamoFrom) / CamoW), Mathf.Lerp((Strip + 1f) / TexH, 1f, Mathf.Clamp01((up - CamoY) / CamoH)));
                }
                else uv[i] = new Vector2((c + 0.5f) * Cell / TexW, Strip * 0.5f / TexH);
            }
            m = new Mesh { name = "Reloaded gun " + name, vertices = v, normals = n, uv = uv, triangles = p.Tris };
            m.RecalculateBounds();
            return meshes[key] = m;
        }

        // A model that is not a part of a gun (Binoculars.cs), in its own colors.
        internal static bool HasPiece(string file, string name) { return Model(file).Pieces.ContainsKey(name); }
        internal static Mesh Loose(string file, string name, Func<Vector3, Vector3> turned)
        {
            var p = Model(file).Pieces[name]; var v = new Vector3[p.Count]; var n = new Vector3[p.Count]; var uv = new Vector2[p.Count];
            for (int i = 0; i < p.Count; i++)
            {
                v[i] = turned(new Vector3(p.Pos[i * 3], p.Pos[i * 3 + 1], p.Pos[i * 3 + 2])); n[i] = turned(new Vector3(p.Normal[i * 3], p.Normal[i * 3 + 1], p.Normal[i * 3 + 2]).normalized);
                uv[i] = new Vector2((p.Color[i] + 0.5f) * Cell / TexW, Strip * 0.5f / TexH);
            }
            var m = new Mesh { name = "Reloaded " + name, vertices = v, normals = n, uv = uv, triangles = p.Tris }; m.RecalculateBounds(); return m;
        }
        // The colors of a model that has a list of its own (the shared one holds 25, and the guns need most of them).
        internal static Material LoosePaint(string file)
        {
            string key = "file " + file; Material m; if (paints.TryGetValue(key, out m) && m != null) return m;
            var g = Model(file); var px = new Color[TexW * TexH]; for (int i = 0; i < g.Rgb.Count; i++) Cells(px, i, new Color32(g.Rgb[i][0], g.Rgb[i][1], g.Rgb[i][2], 255));
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { name = "Reloaded " + file, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point }; tex.SetPixels(px); tex.Apply(false, true);
            return paints[key] = new Material(PlainPaint) { name = "Reloaded " + file, mainTexture = tex };
        }
        internal static Material PlainPaint { get { return Paint(GunSpec.M4, "black", false); } }       // "black" = as the model comes

        static GameObject Hang(string piece, GunBuild b, Transform on, int layer) { return Hang(new GunPlace { Name = piece }, b, on, layer); }
        static GameObject Hang(GunPlace at, GunBuild b, Transform on, int layer)
        {
            string paint = b[GunSlot.Paint]; bool magazine = at.Name.StartsWith("mag_") && !b.Gun.OwnColors, shared = b.Gun.OwnColors && !Model(b.Gun.Model).Pieces.ContainsKey(at.Name);      // shared: a red dot on a gun with its own list keeps the colors it came with
            if (magazine && b[GunSlot.MagazineColor] != "gun") paint = b[GunSlot.MagazineColor];
            var go = new GameObject("Reloaded " + at.Name) { layer = layer };
            go.transform.SetParent(on, false); go.transform.localPosition = new Vector3(at.X, at.Y, at.Z); go.transform.localRotation = Quaternion.Euler(0f, 0f, at.Turn);
            go.AddComponent<MeshFilter>().sharedMesh = Piece(b.Gun, at, IsCamo(paint) && !shared);
            go.AddComponent<MeshRenderer>().sharedMaterial = shared ? PlainPaint : Paint(b.Gun, paint, magazine);
            return go;
        }
        static GunPlace MuzzlePlace(GunBuild b, string id) { return new GunPlace { Name = "muzzle_" + id, Z = b.Part(GunSlot.Barrel).Length }; }

        // A whole gun without a rifle of the game under it, for pictures and the loadout screen.
        // open: a cylinder swung out, with a round on its way in.
        public static GameObject Show(GunBuild b, Transform parent, int layer, bool prone = true, bool open = false)
        {
            var root = new GameObject("Reloaded gun").transform; root.SetParent(parent, false); root.gameObject.layer = layer; open &= b.Gun.Drum; var front = open ? Swinging(root, layer) : root;
            foreach (var p in b.Pieces(prone)) { var g = Hang(p, b, GunBuild.Stays(p.Name) ? root : front, layer); if (open && p.Name == GunBuild.Drum) g.transform.localRotation = Quaternion.Euler(0f, 0f, OpenTurn); }
            Hang(b.Handle, b, root, layer); if (!open) Hang("mag_" + b[GunSlot.Magazine], b, root, layer);
            if (b.Launcher) Hang(b.SecondPlace("moving_"), b, root, layer);
            Hang(MuzzlePlace(b, b[GunSlot.Muzzle]), b, front, layer);
            if (open)
            {
                for (int i = 1; i < 5; i++) Hang("round_" + b[GunSlot.Magazine], b, front, layer).transform.localPosition = V(DrumLoad.Chamber(i, OpenTurn)) - Vector3.forward * (i == 1 ? 0.1f : 0f);
                SwingTo(front, DrumLoad.Opens);
            }
            return root.gameObject;
        }

        const float OpenTurn = 30f;
        // The front half of a gun with a cylinder: all that hangs on it turns around the tube on top.
        static Transform Swinging(Transform hold, int layer) { var t = new GameObject("Reloaded front half") { layer = layer }.transform; t.SetParent(hold, false); return t; }
        static void SwingTo(Transform t, float turn) { var axis = new Vector3(0f, DrumLoad.Axis, 0f); var by = Quaternion.Euler(0f, 0f, turn); t.localRotation = by; t.localPosition = axis - by * axis; }

        static float pictureFailed = -99f;
        public static Sprite Picture(Entry e0)
        {
            var g = SpecOf(e0); if (g == null) return null; if (Time.unscaledTime - pictureFailed < 10f) return GunStage.Ready(g.Id);
            try { return GunStage.Picture(BuildOf(e0)); } catch (Exception e) { pictureFailed = Time.unscaledTime; Plugin.Log.LogWarning("[Guns] picture: " + e.Message); return GunStage.Ready(g.Id); }
        }

        // ================================================================ dressing the game's rifle
        static Transform Child(Transform t, string name) { foreach (Transform c in t) if (c.name == name) return c; return null; }

        // How the M4 lies in a hand of the game's soldiers, for a soldier on a stage (SquadStage).
        internal static Entry HandGun { get { return Of("AR-15"); } }
        internal static Vector3 InHandSeat { get { return Seat(GunSpec.M4); } }
        internal static Vector3 InHandShift(GunSpec g) { return g.Carrier != GunSpec.M4.Carrier ? new Vector3(0f, g.StageUp, g.StageFront) : Quaternion.Inverse(SeatTurn) * (Seat(g) - Seat(GunSpec.M4)); }       // another gun in the same hand, along its own axes
        internal static Quaternion InHandTurn { get { return SeatTurn; } }

        static Vector3 Seat(GunSpec g) { return new Vector3(0f, g.SeatY, g.SeatZ); }
        static Transform Holder(GunSpec g, Transform on, Vector3 rest, int layer, float scale = 1f)
        {
            var h = new GameObject("Reloaded parts") { layer = layer }.transform;
            h.SetParent(on, false); Sit(h, g, rest); if (scale != 1f) { h.localPosition /= scale; h.localScale /= scale; }
            return h;
        }

        // On the game's piece, in our own size whatever size that has.
        static void Sit(Transform t, GunSpec g, Vector3 rest, bool outside = false) { t.localPosition = (outside && g.Outside != null ? new Vector3(g.Outside[0], g.Outside[1], g.Outside[2]) : Seat(g)) / g.BodyScale - rest; t.localRotation = SeatTurn; t.localScale = Vector3.one / g.BodyScale; }

        static void Bare(Transform body, params string[] keep)
        {
            foreach (var f in body.GetComponentsInChildren<MeshFilter>(true)) if (!keep.Contains(f.name)) f.sharedMesh = null;    // the renderers stay: the game switches them on and off
        }

        static void Dress(Weapon w, Entry e, Actor a, GunBuild b)
        {
            var gun = b.Gun; int layer = w.gameObject.layer;
            var body = Child(w.transform, gun.Body ?? gun.Carrier); var original = Child(e.prefab.transform, gun.Body ?? gun.Carrier);
            if (body == null || original == null) throw new Exception("no body on " + e.prefab.name);
            Func<string, Vector3> rest = n => { var t = Child(original, n); return t != null ? t.localPosition : Vector3.zero; };
            var f = new Fitted { W = w, B = b, Body = body, Quiet = b.Stats().Quiet, Plain = w.configuration.reloadTime };      // how long its animation takes
            if (gun.Borrows) Sounds(w, Heard(gun) ?? chosen, gun); Hush(w, gun);
            Own(w, b);
            var hold = Holder(gun, body, Vector3.zero, layer);
            if (b.Second == GunSecond.Shotgun) Bare(body, "Sight", "Sight Glass"); else Bare(body, "Sight", "Sight Glass", "Grenade Shell", "Grenade Round", "Launcher Sight", "Launcher Sight Base");
            foreach (var n in gun.Loose) { var t = Child(w.transform, n); if (t != null) Bare(t); }
            var pull = Child(body, gun.Pull); var slide = pull != null ? Holder(gun, pull, rest(gun.Pull), layer, gun.PartScale) : hold;

            var front = hold; if (gun.Drum) front = f.Swing = Swinging(hold, layer);
            foreach (var p in b.Pieces(false)) { var g = Hang(p, b, p.Rides ? slide : GunBuild.Stays(p.Name) ? hold : front, layer); if (p.Name == GunBuild.Drum) f.Drum = g.transform; if (p.Name == b.Folding(false)) f.Up = g; if (p.Name == GunBuild.Magnifier) f.Magnifier = g.transform; }
            if (f.Up != null) { f.Down = Hang(b.Pieces(true).First(p => p.Name == b.Folding(true)), b, hold, layer); f.Down.SetActive(false); }
            var mag = Child(body, gun.Magazine) ?? Child(w.transform, gun.Magazine); if (gun.Drum) Chambers(f, layer); else if (gun.Rocket != null || gun.Bow > 0f) f.Loaded = new[] { Hang("mag_" + b[GunSlot.Magazine], b, hold, layer).transform }; else if (mag != null) Hang("mag_" + b[GunSlot.Magazine], b, Holder(gun, mag, rest(gun.Magazine), layer, gun.PartScale), layer); else if (gun.Pump) Hang("mag_" + b[GunSlot.Magazine], b, hold, layer);
            var handle = pull != null ? Hang(b.Handle, b, slide, layer).transform : null;
            if (gun.Pump && pull != null) Pump(f, body, pull, rest(gun.Pull), handle, hold, layer);
            Cases.On(gun.Id, w);
            if (gun.Bolt) { f.Bolt = handle ?? Hang(b.Handle, b, hold, layer).transform; f.Right = Arm(w.transform, ".R"); f.Empties = w.configuration.casingParticles; w.configuration.casingParticles = new ParticleSystem[0]; f.Thrown = true; foreach (var x in f.Empties) if (x != null && x.transform.IsChildOf(body)) x.transform.position = hold.TransformPoint(V(BoltWork.Port)); }      // the game throws it with the shot, ours comes out with the bolt
            if (gun.Bow > 0f) Strung(f, hold, layer);
            if (b.Launcher) Second(f, e, original, hold, layer);

            // The end of the barrel: our part, and the point the game fires from.
            f.Muzzle = Hang(MuzzlePlace(b, b[GunSlot.Muzzle]), b, front, layer);
            var point = w.configuration.muzzles != null && w.configuration.muzzles.Length > 0 ? w.configuration.muzzles[0] : null;
            if (point != null && point.IsChildOf(body)) point.position = hold.TransformPoint(new Vector3(0f, 0f, b.Reach));
            var behind = point != null && gun.Rocket != null && gun.BodyScale == 1f ? Child(point, "Backblast") : null; if (behind != null) behind.localPosition = new Vector3(0f, 0f, -gun.Rear);      // the smoke comes out of our end, not the game's

            Sight(f, body, pull, rest(gun.Pull), layer); if (gun.Drum) Along(f, body, "Sight", "Sight Glass", "Reloaded sight glass");
            Numbers(f);
            Extras(f, hold);
            Copy(f, e, a);
            if (gun.Front || gun.Drum || gun.Bow > 0f) Front(f, e.prefab.transform);
            if ((gun.Drum || gun.Bow > 0f) && f.Bones != null) { f.RestAt[0] = IdlePose; f.RestTurn[0] = Quaternion.Inverse(SeatTurn); }      // the PATRIOT's prefab has its hands as they stand still, but not the rifle
            if (b.LeftUp != 0f || b.LeftBack != 0f || gun.LoadFront != 0f) { f.Left = Arm(w.transform, ".L"); if (f.Left != null) { f.Left.Push = gun.PushArm; f.Left.View = w.transform; } }
            if (gun.RightUp != 0f) f.Right = Arm(w.transform, ".R");
            if (gun.Carrier == GunSpec.M4.Carrier) Steadies(f, e.prefab.transform, original, pull, rest(gun.Pull));
            if (gun.Rocket != null && gun.Rocket.Thrown) { w.reloadAudio = null; f.Pace = 1f; }      // the sound of a rocket going in
            if (b.Part(GunSlot.Stock).HandTilt != 0f) f.Right = Arm(w.transform, ".R");
            if (gun.LoadFront != 0f && mag != null && mag.parent == body) { f.Mag = mag; var still = Child(original, gun.Magazine); f.MagRest = still != null ? still.localRotation : mag.localRotation; }
            guns[w] = f;
            w.FindRenderers(false); if (f.AltScope != null) HideForAlt(f);                                                  // so hiding, showing and the scope know our pieces
            Plugin.Log.LogInfo("[Guns] " + e.name + ": " + b + ", " + hold.GetComponentsInChildren<MeshFilter>(true).Sum(x => x.sharedMesh != null ? x.sharedMesh.triangles.Length / 3 : 0) + " triangles on the body");
        }

        // A pump gun's moving pieces: what the game's animations move and ours hang on, the round in the hand, and where the empty ones fly out.
        static void Pump(Fitted f, Transform body, Transform pull, Vector3 rest, Transform bolt, Transform hold, int layer)
        {
            var g = f.B.Gun; f.Pull = pull; f.PullRest = rest; f.Bolt = bolt; f.ShellOf = Child(body, "Shell"); f.Right = Arm(f.W.transform, ".R");
            if (f.ShellOf != null)
            {
                f.ShellOurs = new GameObject("Reloaded round in the hand") { layer = layer }.transform; f.ShellOurs.SetParent(body, false); f.ShellOurs.localRotation = SeatTurn;
                f.ShellLook = Hang("shell", f.B, f.ShellOurs, layer).GetComponent<Renderer>(); f.ShellLook.forceRenderingOff = true;
            }
            var empty = f.W.configuration.casingParticles; if (g.Port != null && empty != null) foreach (var x in empty) if (x != null && x.transform.IsChildOf(body)) x.transform.position = hold.TransformPoint(new Vector3(g.Port[0], g.Port[1], g.Port[2]));
        }

        // ================================================================ the weapon under the barrel
        static readonly FieldInfo volume = AccessTools.Field(typeof(Weapon), "weaponVolume"), hidden = AccessTools.Field(typeof(Weapon), "nonScopeRenderers"), calm = AccessTools.Field(typeof(Weapon), "followupSpreadDissipateRate");

        static void Second(Fitted f, Entry e, Transform original, Transform hold, int layer)
        {
            var b = f.B; var part = b.Part(GunSlot.Under); var at = b.SecondPlace("moving_"); f.Kind = b.Second;
            f.Alt = f.W.GetComponentsInChildren<Weapon>(true).FirstOrDefault(x => x != f.W);      // the game lists it in alternativeWeapons only a moment later (Weapon.Start)
            var gl = Child(f.Body, "AR-15 Nade Launcher"); f.Tube = gl != null ? Child(gl, "AR-15 Nade Launcher Barrel") : null; f.Shell = f.Tube != null ? Child(f.Tube, "Grenade Shell") : null;
            if (f.Tube != null) f.TubeRest = Child(Child(original, gl.name), f.Tube.name).localPosition;
            if (part.Id == "launcher" && f.Tube != null) Hang(at, b, Holder(b.Gun, f.Tube, f.TubeRest + gl.localPosition, layer), layer);      // slides with the game's own barrel
            else if (part.Id == "m320")
            {
                // Its barrel turns on the hinge at the front right.
                f.Moving = new GameObject("Reloaded hinge") { layer = layer }.transform; f.Moving.SetParent(hold, false); f.Moving.localPosition = f.MovingRest = new Vector3(at.X + SecondMotion.HingeX, at.Y, at.Z + SecondMotion.HingeZ);
                Hang(at, b, f.Moving, layer).transform.localPosition = new Vector3(-SecondMotion.HingeX, 0f, -SecondMotion.HingeZ);
                if (f.Shell != null) f.ShellLooks = f.Shell.GetComponentsInChildren<Renderer>(true);
            }
            else { f.Moving = Hang(at, b, hold, layer).transform; f.MovingRest = f.Moving.localPosition; }
            if (f.Alt == null) throw new Exception("no second weapon on " + e.prefab.name);
            f.Alt.displayName = part.Name.Replace(" grenade launcher", "");      // the display has little room
             var c = f.Alt.configuration; var point = c.muzzles != null && c.muzzles.Length > 0 ? c.muzzles[0] : null;
            if (point != null && point.IsChildOf(f.Body)) point.position = hold.TransformPoint(new Vector3(at.X, at.Y - part.MuzzleDown, at.Z + part.MuzzleFront));
            if (f.Kind == GunSecond.Shotgun) Shotgun(f.Alt);
        }

        // One gun shoots like another of the game's: what flies, how it kicks and spreads.
        static void Shot(Weapon.Configuration c, Weapon.Configuration s)
        {
            c.projectilePrefab = s.projectilePrefab; c.projectilesPerShot = s.projectilesPerShot; c.spread = s.spread;
            c.kickback = s.kickback; c.randomKick = s.randomKick; c.snapMagnitude = s.snapMagnitude; c.snapDuration = s.snapDuration; c.snapFrequency = s.snapFrequency; c.rattleMagnitude = s.rattleMagnitude; c.rattleDuration = s.rattleDuration; c.rattleFrequency = s.rattleFrequency;
            c.followupSpreadGain = s.followupSpreadGain; c.followupMaxSpreadHip = s.followupMaxSpreadHip; c.followupMaxSpreadAim = s.followupMaxSpreadAim; c.followupSpreadStayTime = s.followupSpreadStayTime; c.followupSpreadDissipateTime = s.followupSpreadDissipateTime;
            c.kickbackProneMultiplier = s.kickbackProneMultiplier; c.spreadProneMultiplier = s.spreadProneMultiplier; c.followupSpreadProneMultiplier = s.followupSpreadProneMultiplier; c.snapProneMultiplier = s.snapProneMultiplier;
        }
        // Its sound. name = null: a soldier's, without the one only its shooter hears. Returns what it is, for the log.
        static string Sound(Weapon w, Weapon from, string name)
        {
            var c = w.configuration;
            calm.SetValue(w, c.followupMaxSpreadHip / Mathf.Max(0.01f, c.followupSpreadDissipateTime));      // the game works this out once, before us
            var mine = w.GetComponent<AudioSource>(); var theirs = from.GetComponent<AudioSource>();
            if (mine != null && theirs != null) { mine.clip = theirs.clip; mine.volume = theirs.volume; mine.pitch = theirs.pitch; volume.SetValue(w, theirs.volume); }
            w.audioMode = from.audioMode; w.fireClips = from.fireClips; w.fireSoundDelay = from.fireSoundDelay; w.reflectionSound = from.reflectionSound; w.reflectionVolume = from.reflectionVolume;
            w.playerFireSound = null; var bank = from.playerFireSound;
            if (name != null && bank != null && bank.transform != from.transform && bank.GetComponentInChildren<Weapon>(true) == null)
            {
                var copy = UnityEngine.Object.Instantiate(bank.gameObject, w.transform); copy.name = name; copy.SetActive(true);
                w.playerFireSound = copy.GetComponent<SoundBank>(); GameManager.SetOutputAudioMixer(w.playerFireSound.audioSource, AudioMixer.FirstPerson);
            }
            return (mine != null && mine.clip != null ? mine.clip.name : "none") + (bank != null ? " + bank" : "");
        }
        // A gun with its silencer built in, on the hands of a loud one: nobody hears it far away and there is no flash. The game fills the list of flashes when the gun is made.
        static readonly FieldInfo flashes = AccessTools.Field(typeof(Weapon), "muzzleFlash");
        static void Hush(Weapon w, GunSpec gun) { if (gun.Bow > 0f) Twang(w); if (!gun.Silent) return; w.configuration.loud = false; flashes.SetValue(w, Activator.CreateInstance(flashes.FieldType)); }
        // A crossbow's own sounds (BowModel): one for the shot, nothing that comes back from the hills, and one for the whole reload.
        static AudioClip twang, cocking;
        static AudioClip Clip(string name, float[] d) { var c = AudioClip.Create(name, d.Length, 1, BowModel.Rate, false); c.SetData(d, 0); return c; }
        static void Twang(Weapon w)
        {
            if (twang == null) twang = Clip("Reloaded crossbow shot", BowModel.Twang()); if (cocking == null) cocking = Clip("Reloaded crossbow reload", BowModel.Cocking());
            if (w.playerFireSound != null && w.playerFireSound.transform != w.transform && w.playerFireSound.transform.IsChildOf(w.transform) && w.playerFireSound.GetComponentInChildren<Weapon>(true) == null) UnityEngine.Object.Destroy(w.playerFireSound.gameObject);
            w.playerFireSound = null; w.fireClips = new AudioClip[0]; w.reflectionSound = Weapon.ReflectionSound.None; w.reflectionVolume = 0f; w.fireSoundDelay = 0f; var mine = w.GetComponent<AudioSource>();
            if (mine != null) { mine.clip = twang; mine.volume = 0.5f; mine.pitch = 1f; mine.loop = false; volume.SetValue(w, 0.5f); }
            if (w.reloadAudio != null) { w.reloadAudio.clip = cocking; w.reloadAudio.pitch = 1f; w.reloadAudio.loop = false; }
        }
        // The game's gun one of ours sounds like; null = it isn't there.
        static Entry Heard(GunSpec g) { var e = g.SoundFrom != null ? Of(g.SoundFrom) : null; return e ?? EntryOf(g); }
        // A gun on borrowed hands sounds like the game's gun it stands in for, and its round looks like that one's.
        static void Sounds(Weapon w, Entry real, GunSpec gun)
        {
            var from = real.prefab.GetComponent<Weapon>(); var c = w.configuration; var s = from.configuration;
            var round = c.projectilePrefab; Shot(c, s); if (s.projectilePrefab == null || s.projectilePrefab.GetComponent<ExplodingProjectile>() != null) c.projectilePrefab = round;      // the HMG's rounds burst, ours are plain bullets
            c.loud = s.loud; c.forceAutoReload = s.forceAutoReload; c.autoReloadDelay = s.autoReloadDelay; c.aimSensitivityMultiplier = s.aimSensitivityMultiplier; c.applyHeat = false;
            var action = w.playerFireSound; string clip = Sound(w, from, "Reloaded " + gun.Name + " sound");
            if (gun.Fifty || gun.LoadsItself) { if (w.playerFireSound != null) UnityEngine.Object.Destroy(w.playerFireSound.gameObject); w.playerFireSound = action; w.fireSoundDelay = 0f; }      // the SL-DEFENDER's is a bolt worked by hand, 0.8 s after the shot; this one loads itself, as the PATRIOT
            Plugin.Log.LogInfo("[Guns] " + gun.Name + ": sound of " + from.name + " (" + clip + ")");
        }

        // Automatic or not. An automatic's sound source plays its clip in a loop; the game sets both together (SetAutoFire), and so
        // must we: the M21 on the PATRIOT kept the loop, and one shot sounded on like a machine gun (Nick, 30 Dec 2026).
        static void Repeats(Weapon w, bool auto)
        {
            w.configuration.auto = auto; var audio = w.GetComponent<AudioSource>(); if (audio == null) return;
            if (!auto) audio.Stop(); audio.loop = auto;
        }

        // The gun's own numbers instead of the game's (GunSpec.Shots); the parts change them afterwards (Numbers).
        static void Own(Weapon w, GunBuild b, bool tell = true)
        {
            var g = b.Gun.Shots; var c = w.configuration; if (g == null) return;
            var like = b.Gun.RocketFrom != null ? Of(b.Gun.RocketFrom) : null; if (like == null && b.Gun.RocketFrom != null) throw new Exception("no " + b.Gun.RocketFrom + " to take the rocket from");
            c.projectilePrefab = Round(b, like != null ? Shell(like, b.Rocket.From) : c.projectilePrefab); if (b.Gun.Drum || b.Gun.Bow > 0f) { c.casingParticles = new ParticleSystem[0]; c.dropAmmoWhenReloading = false; }      // the empty ones stay in the cylinder
            if (b.Rocket != null && b.Rocket.Wrecks) w.name = b.Gun.Prefab + GunRocket.Wrecker; w.OnProjectilePrefabChanged(); c.projectilesPerShot = g.Pellets; w.displayName = b.Gun.Name;
            Repeats(w, g.Auto); c.cooldown = 60f / g.Rpm; c.effectiveRange = g.Reach; c.ammo = w.ammo = g.Rounds; c.spareAmmo = w.spareAmmo = g.Spare; c.resupplyNumber = g.Resupply; c.reloadTime = g.Reload; c.unholsterTime = g.Raise;
            c.kickback = g.Kick; c.randomKick = g.KickRandom; c.snapMagnitude = g.Snap; c.snapDuration = g.SnapTime; c.snapFrequency = g.SnapSpeed; c.rattleMagnitude = 0f;
            c.spread = g.Spread; c.followupSpreadGain = g.Gain; c.followupMaxSpreadHip = g.MaxHip; c.followupMaxSpreadAim = g.MaxAim; c.followupSpreadStayTime = g.Stay; c.followupSpreadDissipateTime = g.Calm;
            c.kickbackProneMultiplier = 0.6f; c.spreadProneMultiplier = 1f; c.followupSpreadProneMultiplier = 0.5f; c.snapProneMultiplier = 0.5f;
            c.kickbackProneMultiplier *= g.Prone; c.followupSpreadProneMultiplier *= g.Prone; c.snapProneMultiplier *= g.Prone;
            calm.SetValue(w, g.MaxHip / Mathf.Max(0.01f, g.Calm));      // the game works this out once, before us
            if (!tell) return; var p = c.projectilePrefab.GetComponent<Projectile>().configuration;
            Plugin.Log.LogInfo("[Guns] " + b.Gun.Name + ": own numbers, " + p.damage + " damage" + (g.Pellets > 1 ? " x " + g.Pellets : "") + ", " + p.speed + " m/s, " + Mathf.RoundToInt(60f / c.cooldown) + " rpm, " + FireModeModel.Word(c.auto, g.Burst).ToLowerInvariant() + ", " + c.ammo + "/" + c.spareAmmo + " rounds, reload " + c.reloadTime + " s");
        }

        // The round of one of the game's launchers: its first, or another it has, by name (the THUMPER's smoke).
        static GameObject Shell(Entry e, string name)
        {
            if (name == null) return e.prefab.GetComponent<Weapon>().configuration.projectilePrefab;
            var p = e.prefab.GetComponentsInChildren<Weapon>(true).Select(x => x.configuration != null ? x.configuration.projectilePrefab : null).FirstOrDefault(x => x != null && x.name == name); if (p == null) throw new Exception("no " + name + " in " + e.name); return p;
        }

        // The gun's own round: a copy of the game's, so no other gun's shots change. Kept, one for each speed.
        static readonly Dictionary<string, GameObject> rounds = new Dictionary<string, GameObject>(); static Transform store;
        static GameObject Round(GunBuild b, GameObject from)
        {
            var g = b.Gun.Shots; float speed = g.Speed * b.Stats().Speed; string key = b.Gun.Id + " " + b.Flight + speed + " " + from.GetInstanceID(); GameObject go;
            if (rounds.TryGetValue(key, out go) && go != null) return go;
            go = CopyRound(from, b.Gun.Name);
            var c = go.GetComponent<Projectile>().configuration;
            c.damage = b.Direct; c.balanceDamage = g.Balance; c.impactForce = g.Push; c.speed = speed; c.dropoffEnd = g.Far; c.lifetime = 6f;
            if (g.Hard) { var p = go.GetComponent<Projectile>(); p.autoAssignArmorDamage = false; p.armorDamage = Vehicle.ArmorRating.HeavyArms; c.piercing = true; }
            if (b.Gun.Bolt) { go.GetComponent<Projectile>().autoAssignArmorDamage = true; c.piercing = false; }      // a copy of the SL-DEFENDER's, a .50 that goes through light armor; this is an ordinary rifle round
            if (b.Gun.Rocket != null) { Flying(go, b); c.lifetime = 15f; return rounds[key] = go; }
            c.damageDropOff = Falling(g); if (b.Gun.Bow > 0f) { go.GetComponent<Projectile>().autoAssignArmorDamage = false; go.GetComponent<Projectile>().armorDamage = Vehicle.ArmorRating.SmallArms; c.piercing = false; c.gravityMultiplier = 1f; c.makesFlybySound = false; Bolts.Dress(go, Piece(b.Gun, new GunPlace { Name = b.Flight }, false), PlainPaint); }
            return rounds[key] = go;
        }
        // A launcher's rocket: our model and blast. Smoke, explosion and the sway of its flight stay those of the game's round it is copied from.
        static void Flying(GameObject go, GunBuild b)
        {
            var p = go.GetComponent<ExplodingProjectile>(); var f = go.GetComponent<MeshFilter>(); var r = go.GetComponent<MeshRenderer>(); if (p == null || f == null || r == null) throw new Exception("another kind of rocket: " + go.name);
            f.sharedMesh = Piece(b.Gun, new GunPlace { Name = b.Flight }, false); r.sharedMaterials = new[] { Paint(b.Gun, "own", false) };
            p.explosionConfiguration.damage = b.Rocket.Blast; p.explosionConfiguration.damageRange = b.Rocket.BlastRange;
            if (b.Gun.Front || b.Gun.Drum) p.configuration.gravityMultiplier = 1f;      // their sights have marks for this (ScopeModel.Pgo, Floating)
        }
        internal static GameObject CopyRound(GameObject from, string name)
        {
            if (store == null) { var s = new GameObject("Reloaded rounds"); s.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(s); store = s.transform; }      // off, so the copy itself never flies
            var go = UnityEngine.Object.Instantiate(from, store); go.name = from.name + " (" + name + ")"; return go;
        }
        // How far one of our rockets reaches against soldiers, where it says so itself (Blasts).
        internal static bool ReachOf(Weapon w, out BlastReach r)
        {
            Fitted f; r = new BlastReach(); if (w == null || !guns.TryGetValue(w, out f) && !mates.TryGetValue(w, out f) || f.B.Rocket == null || f.B.Rocket.Kill <= 0f) return false;
            r = new BlastReach(f.B.Rocket.Kill, f.B.Rocket.End); return true;
        }
        // How a round weakens on its way, for the game.
        internal static AnimationCurve Falling(GunShots g) { float fall = (g.Least - 1f) / (1f - g.Full / g.Far); return new AnimationCurve(Straight(0f, 1f, 0f, 0f), Straight(g.Full / g.Far, 1f, 0f, fall), Straight(1f, g.Least, fall, 0f)); }
        static Keyframe Straight(float x, float y, float before, float after) { return new Keyframe(x, y, before, after); }

        // The M26 shoots like the game's own shotgun: its pellets, spread, kick and sound.
        static void Shotgun(Weapon w)
        {
            var all = WeaponManager.instance.allWeapons.Where(e => e != null && e.prefab != null && Official(e)).Select(e => e.prefab.GetComponent<Weapon>()).Where(x => x != null && x.configuration != null && x.configuration.projectilesPerShot >= 5 && x.configuration.projectilePrefab != null).ToList();
            var from = all.FirstOrDefault(x => x.name.IndexOf("shotgun", StringComparison.OrdinalIgnoreCase) >= 0 || x.name.IndexOf("eagle", StringComparison.OrdinalIgnoreCase) >= 0) ?? all.FirstOrDefault();
            if (from == null) throw new Exception("no shotgun in the game to take the M26's shots from");
            var c = w.configuration; var s = from.configuration;
            Shot(c, s); w.OnProjectilePrefabChanged(); Repeats(w, false); c.cooldown = Mathf.Max(0.6f, s.cooldown);     // the bolt is worked by hand
            c.loud = true; c.ammo = w.ammo = ShotRounds; c.spareAmmo = w.spareAmmo = ShotSpare; c.resupplyNumber = ShotRounds; c.forceAutoReload = false; c.autoReloadDelay = 0f;
            var clip = Sound(w, from, "Reloaded M26 sound");
            Plugin.Log.LogInfo("[Guns] M26: shots of " + from.name + ", " + c.projectilesPerShot + " pellets, " + c.cooldown + " s between shots, sound " + clip);
        }

        // The moving part of the M320 and the M26 while the game's hand loads its launcher. After the animations.
        static void Load(Fitted f)
        {
            if (f.Moving == null || f.Tube == null) return;
            float forward = f.TubeRest.y - f.Tube.localPosition.y; bool loading = f.Alt != null && f.Alt.reloading;
            var shell = f.Shell != null ? f.Tube.localPosition + f.Shell.localPosition - ShellRest : Vector3.zero;       // on the body: y runs back, z up
            if (f.Kind == GunSecond.Shotgun)
            {
                var m = loading && f.Shell != null ? SecondMotion.Magazine(shell.x, -shell.y, -shell.z) : new float[4];
                f.Moving.localPosition = f.MovingRest + new Vector3(m[0], m[1], m[2]); f.Moving.localRotation = Quaternion.Euler(m[3], 0f, 0f);
                return;
            }
            f.Moving.localRotation = Quaternion.Euler(0f, SecondMotion.Swing(forward), 0f);
            if (f.ShellLooks != null) { bool see = loading && -shell.z > 0.02f; foreach (var r in f.ShellLooks) if (r != null) r.forceRenderingOff = !see; }     // seen in the hand, not where the slid barrel would be
        }

        // Aiming the M26: the game would show its launcher sight, we turn the gun so that the rifle's own sight is before the eye.
        static Quaternion AltTurn { get { return Quaternion.Euler(LauncherTilt, 0f, 0f); } }
        static Vector3 AltShift(Fitted f) { return AimPose + f.Shift - AltTurn * LauncherPose; }
        // Looking through a scope hides the rifle; the M26 has to hide it too.
        static void HideForAlt(Fitted f)
        {
            var all = (List<Renderer>)hidden.GetValue(f.W); if (all == null) return;
            hidden.SetValue(f.Alt, new List<Renderer>(all));
        }

        // A squadmate's gun (SquadPlan): only what others see of it, and its numbers. No second weapon under the barrel, the game's soldiers can't use one.
        static void DressMate(Weapon w, GunBuild build)
        {
            var b = build.Copy(); if (b.Second != GunSecond.None) b.Fit(GunSlot.Under, GunKitModel.None); var held = w.thirdPersonTransform; if (held == null) return;
            foreach (var x in mates.Keys.Where(x => x == null).ToList()) mates.Remove(x);
            if (b.Gun.Heavy || b.Gun.Fifty || b.Gun.LoadsItself || b.Gun.Bolt || b.Gun.Drum || b.Gun.Silent) { var real = Heard(b.Gun); if (real != null) Sound(w, real.prefab.GetComponent<Weapon>(), null); }      // a machine gun should sound like one, and so should a .50 and a grenade launcher
            Hush(w, b.Gun); Bare(held); Own(w, b); var made = Show(b, held, held.gameObject.layer, false).transform; Sit(made, b.Gun, Vector3.zero, true);
            var f = new Fitted { W = w, B = b, Body = held, Quiet = b.Stats().Quiet }; var end = Child(made, "Reloaded " + MuzzlePlace(b, b[GunSlot.Muzzle]).Name); f.MuzzleOutside = end != null ? end.gameObject : null; if (end == null) return;
            var m = w.configuration.muzzles; if (m != null && m.Length > 0 && m[0] != null && m[0].IsChildOf(held)) m[0].position = made.TransformPoint(new Vector3(0f, 0f, b.Reach));
            Numbers(f); mates[w] = f; w.FindRenderers(true);
            Plugin.Log.LogInfo("[Guns] " + (w.user != null ? w.user.name : "a squadmate") + ": " + b);
        }

        // Why a soldier of the squad with one of our launchers up doesn't fire (RocketWait), for the log. He holds it as soon as he has picked a vehicle, long before he may use it.
        static float nextWatch; static int watched; static readonly System.Reflection.FieldInfo settle = AccessTools.Field(typeof(AiActorController), "acquireTargetAction");
        static void Watch()
        {
            if (mates.Count == 0 || Time.time < nextWatch && nextWatch - Time.time < 11f || watched >= 200) return; nextWatch = Time.time + 10f;
            foreach (var x in mates)
            {
                var w = x.Key; if (w == null || x.Value.B.Gun.Rocket == null || w.user == null || w.user.dead || w.user.activeWeapon != w) continue;
                var ai = w.user.controller as AiActorController; if (ai == null || !ai.HasSpottedTarget() || ai.target.dead) continue; var t = ai.target;
                watched++; Plugin.Log.LogInfo("[Guns] " + w.user.name + ", " + x.Value.B.Gun.Name + " up, " + Vector3.Distance(w.user.Position(), t.Position()).ToString("0") + " m from " + t.name + (t.IsSeated() ? " in " + t.seat.vehicle.name : " on foot") + ": "
                    + RocketWait.Why(ai.squad == null || ai.squad.MayEngageTarget(t), w.ammo > 0 && !w.reloading, ActorManager.ActorsCanSeeEachOther(w.user, t), ((TimedAction)settle.GetValue(ai)).TrueDone(), ai.IsSprinting()));
            }
        }

        // A soldier of the squad with one of our launchers up and a vehicle in view that he may fire at.
        static bool HasShot(AiActorController ai, bool flees)
        {
            var me = ai.actor; var w = me != null ? me.activeWeapon : null; Fitted f;
            if (w == null || mates.Count == 0 || !mates.TryGetValue(w, out f) || f.B.Gun.Rocket == null || !ai.HasSpottedTarget()) return false;
            var t = ai.target; if (t.dead || !t.IsSeated()) return false;
            var leader = ai.squad != null ? ai.squad.Leader() : null; float behind = leader != null && leader.actor != null ? Vector3.Distance(me.Position(), leader.actor.Position()) : 0f;
            return RocketWait.Walks(ai.squad == null || ai.squad.MayEngageTarget(t), w.ammo > 0 && !w.reloading, ActorManager.ActorsCanSeeEachOther(me, t), flees, behind);
        }

        // An enemy's gun (EnemyGuns): one mesh for each distance, and our numbers. Nothing on it ever changes, so nothing is kept of it.
        internal static void DressEnemy(Weapon w, GunBuild b)
        {
            var held = w.thirdPersonTransform; if (held == null) return; if (b.Gun.Borrows) { var real = Heard(b.Gun); if (real != null) Sound(w, real.prefab.GetComponent<Weapon>(), null); }
            Hush(w, b.Gun); Bare(held); float reach = w.configuration.effectiveRange; Own(w, b, false); w.configuration.effectiveRange = reach;      // he opens fire from as far as with the game's, no further
            var made = new GameObject("Reloaded gun") { layer = held.gameObject.layer }.transform; made.SetParent(held, false); Sit(made, b.Gun, Vector3.zero, true);
            var lods = new LOD[EnemyGunModel.Levels]; float near = Mathf.Max(0.1f, QualitySettings.lodBias);      // the game multiplies sizes with this; our distances shouldn't move with it
            for (int i = 0; i < lods.Length; i++)
            {
                var go = new GameObject("Reloaded gun " + i) { layer = held.gameObject.layer }; go.transform.SetParent(made, false); go.AddComponent<MeshFilter>().sharedMesh = Whole(b, i);
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = b.Gun.OwnColors ? Paint(b.Gun, "own", false) : PlainPaint; lods[i] = new LOD(i < EnemyGunModel.Ends.Length ? Mathf.Min(0.9f - 0.1f * i, EnemyGunModel.Ends[i] * near) : 0f, new Renderer[] { r });
            }
            var group = made.gameObject.AddComponent<LODGroup>(); group.SetLODs(lods); group.RecalculateBounds();      // works for each camera by itself, so a scope brings the detail back
            var m = w.configuration.muzzles; if (m != null && m.Length > 0 && m[0] != null && m[0].IsChildOf(held)) m[0].position = made.TransformPoint(new Vector3(0f, 0f, b.Reach));
            Numbers(new Fitted { W = w, B = b }); w.FindRenderers(true);
        }
        // All of a gun without shared parts, in its own colors, as one mesh.
        static Mesh Whole(GunBuild b, int level)
        {
            string key = "whole " + level + " " + b; Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m;
            var all = EnemyGunModel.Pieces(b, level).Select(p => new CombineInstance { mesh = Piece(b.Gun, p, false), transform = Matrix4x4.TRS(new Vector3(p.X, p.Y, p.Z), Quaternion.Euler(0f, 0f, p.Turn), Vector3.one) }).ToArray();
            m = new Mesh { name = "Reloaded gun " + level }; m.CombineMeshes(all, true, true); m.RecalculateBounds(); return meshes[key] = m;
        }

        // Your third-person copy: a shadow, and seen by the outside camera.
        static void Copy(Fitted f, Entry e, Actor a)
        {
            var w = f.W; var b = f.B;
            Renderer[] copy;
            if (a.weaponImposterRenderers == null || !a.weaponImposterRenderers.TryGetValue(w, out copy)) return;
            var alive = copy.FirstOrDefault(r => r != null); if (alive == null || w.thirdPersonTransform == null) return;
            var hand = a.controller.TpWeaponParent(); var root = alive.transform; while (root != null && root.parent != hand) root = root.parent;
            var held = root != null ? Child(root, w.thirdPersonTransform.name) : null; if (held == null) return;
            Bare(held);
            var made = Show(b, held, held.gameObject.layer, false).transform; Sit(made, b.Gun, Vector3.zero, true);
            if (f.Loaded != null) f.Loaded = f.Loaded.Concat(new[] { Child(made, "Reloaded mag_" + b[GunSlot.Magazine]) }).ToArray();
            f.UpOutside = b.Folding(false) != null ? Child(made, "Reloaded " + b.Folding(false)) : null; var end = Child(made, "Reloaded " + MuzzlePlace(b, b[GunSlot.Muzzle]).Name); f.MuzzleOutside = end != null ? end.gameObject : null;
            if (f.UpOutside != null) { f.DownOutside = Hang(b.Pieces(true).First(p => p.Name == b.Folding(true)), b, made, held.gameObject.layer).transform; f.DownOutside.gameObject.SetActive(false); }
            var ours = made.GetComponentsInChildren<Renderer>(true);
            foreach (var r in ours) { r.shadowCastingMode = alive.shadowCastingMode; r.enabled = alive.enabled; }
            a.weaponImposterRenderers[w] = copy.Concat(ours).ToArray();
        }

        // ================================================================ sights
        // rest: where the pull lies on the body, for a sight that rides on it.
        static void Sight(Fitted f, Transform body, Transform pull, Vector3 rest, int layer)
        {
            var p = f.B.Part(GunSlot.Sight); var c = f.W.configuration; var g = f.B.Gun;
            var picture = Child(body, "Sight"); var glass = Child(body, "Sight Glass"); var from = Vector3.zero;
            var carries = g.Pistol ? pull : body;
            if (picture == null && !p.BuiltIn && carries != null)
            {
                // The game's pistol and its RK-44 have no sight to borrow these from. Same axes as on its rifle, the mark as far ahead.
                if (g.Pistol && g.PartScale != 1f) { carries = new GameObject("Reloaded sight base").transform; carries.SetParent(pull, false); carries.localPosition = -rest / g.PartScale; carries.localScale = Vector3.one / g.PartScale; }      // in metres, from the body's zero
                else if (g.Pistol) from = rest;
                else if (g.BodyScale != 1f || g.SightX != 0f) { carries = new GameObject("Reloaded sight base").transform; carries.SetParent(body, false); carries.localPosition = new Vector3(g.SightX / g.BodyScale, 0f, 0f); carries.localScale = Vector3.one / g.BodyScale; }      // in metres, on the line of sight
                picture = new GameObject("Reloaded sight mark") { layer = layer }.transform; picture.SetParent(carries, false); picture.localPosition = new Vector3(0f, MarkAhead, 0f); picture.localRotation = SeatTurn;
                picture.gameObject.AddComponent<MeshFilter>(); var lit = picture.gameObject.AddComponent<MeshRenderer>(); lit.shadowCastingMode = ShadowCastingMode.Off; lit.receiveShadows = false;
                glass = new GameObject("Reloaded sight pane") { layer = layer }.transform; glass.SetParent(carries, false); glass.localRotation = SeatTurn; glass.gameObject.AddComponent<MeshFilter>();      // only the place; what you see of it is made below
            }
            f.Shift = new Vector3(-g.BoreAside - f.B.SightX, -g.BoreAtAim - f.B.Line, g.AimFront);
            if (picture != null && glass != null)
            {
                bool small = p.Id == "pistoldot", kobra = p.Id == "kobra", window = small || kobra || p.Id == "holo" || p.Id == "holomag", see = window || p.Id == "reddot" || p.Id == "micro" || p.Id == "mp5dot" || p.Id == "m2a1";
                if (!see) { picture.GetComponent<MeshFilter>().sharedMesh = null; glass.GetComponent<MeshFilter>().sharedMesh = null; }
                else
                {
                    // Where the pane sits, from the part's zero, and half its size: the window's opening, or the inside of the tube.
                    float at = p.Id == "mp5dot" ? 0.040f : p.Id == "m2a1" ? 0.045f : small ? -0.0120f : kobra ? 0.004f : window ? -0.015f : p.Id == "micro" ? 0.020f : 0.030f, wide = small ? 0.0108f : kobra ? 0.0150f : window ? 0.0166f : p.Id == "micro" ? 0.0110f : p.Id == "m2a1" ? 0.0160f : 0.0143f, high = small ? 0.0106f : kobra ? 0.0140f : window ? 0.0150f : wide;
                    picture.localPosition = new Vector3(0f, picture.localPosition.y, g.SeatZ + f.B.Line) - from;
                    glass.localPosition = new Vector3(0f, g.SeatY - g.SightAt + p.Back + at, g.SeatZ + f.B.Line) - from;
                    glass.localScale = new Vector3(wide * 2f, high * 2f, 0.02f); if (!window) glass.GetComponent<MeshFilter>().sharedMesh = Disc();
                    var r = picture.GetComponent<MeshRenderer>();
                    // The game's own material only adds light, so its red is gone before a bright sky. Ours covers what is behind it.
                    if (dotReticle == null) dotReticle = new Material(Shader.Find("Sprites/Default")) { name = "Reloaded sight mark", color = Theme.Hex(0xFF140D) };     // the light itself
                    r.sharedMaterial = dotReticle; f.Mark = picture; f.MarkFar = picture.localPosition; f.MarkId = p.Id; f.Pane = glass; f.PaneHalf = new Vector2(wide, high); f.Window = window; Mark(f, null);
                    // What you see of the glass itself.
                    if (windowGlass == null) windowGlass = Flat(ScopeModel.Glass(true), 1f); if (lensGlass == null) lensGlass = Flat(ScopeModel.Glass(false), 1f);
                    if (pane == null) pane = new Material(Shader.Find("Sprites/Default")) { name = "Reloaded sight glass" };
                    var front = new GameObject("Reloaded sight glass") { layer = layer }.transform; front.SetParent(glass.parent, false); front.localPosition = glass.localPosition; front.localRotation = glass.localRotation; front.localScale = new Vector3(wide, high, 1f);
                    front.gameObject.AddComponent<MeshFilter>().sharedMesh = window ? windowGlass : lensGlass;
                    var look = front.gameObject.AddComponent<MeshRenderer>(); look.sharedMaterial = pane; look.shadowCastingMode = ShadowCastingMode.Off; look.receiveShadows = false;
                }
            }
            // The launcher keeps the game's own view, or its ladder sight runs off the screen under a scope's zoom.
            if (f.Alt != null) { f.Alt.useParentWeaponSightModes = false; f.Alt.configuration.aimFov = f.Kind == GunSecond.Shotgun ? M.Fov(p.Zoom[0]) : c.aimFov; }
            c.aimFov = M.Fov(p.Zoom[0]); c.sightModes = new Weapon.SightMode[0]; altSights.SetValue(f.W, false); smoothSights.SetValue(f.W, false);          // the game's second mode tilts the gun, ours don't
            string id = p.Id; bool tube = p.Scope || p.Magnifier;
            if (tube)
            {
                if (!zooms.TryGetValue(p.Id, out f.Zoom)) zooms[p.Id] = f.Zoom = new ScopeZoom(p.Zoom, p.Clicks);      // it stays where you left it
                f.Scope = Behind(f); c.scopeAimObject = f.Scope; f.Through = true;
                c.sightModes = new Weapon.SightMode[1]; altSights.SetValue(f.W, true); Zoomed(f);
            }
            f.View = new ScopeView { W = f.W, Zoom = f.Zoom ?? new ScopeZoom(p.Zoom), Open = !p.Scope, Marks = (fov, soft) => ScopeModel.Marks(id, fov, soft) }; if (tube) f.View.Objects.Add(f.Scope); Scopes.Add(f.View);
            if (p.Heat) { var view = f.View; view.Frame = screen ?? (screen = new[] { ScopeModel.WindowShadow(ScopeModel.ThermalWide, ScopeModel.ThermalHigh, ScopeModel.ThermalCorner), ScopeModel.WindowHousing(ScopeModel.ThermalWide, ScopeModel.ThermalHigh, ScopeModel.ThermalCorner) }); view.Changed = there => HeatView.Set(view, there && LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera : null, true); }
            if (f.Kind != GunSecond.Shotgun || f.Alt == null) return;
            f.Alt.configuration.sightModes = new Weapon.SightMode[0]; altSights.SetValue(f.Alt, false); smoothSights.SetValue(f.Alt, false);       // no distance marks
            if (tube) { f.AltScope = Behind(f); f.Alt.configuration.scopeAimObject = f.AltScope; f.View.Objects.Add(f.AltScope); }
        }

        // The game switches this on when the eye is behind the scope, and hides the gun. The view itself: Scopes.
        static GameObject Behind(Fitted f) { var go = new GameObject("Reloaded scope"); go.transform.SetParent(f.W.transform, false); go.SetActive(false); return go; }
        // The zoom as the game knows it: how fast you turn, and the number on the HUD.
        static void Zoomed(Fitted f)
        {
            if (f.ZoomTo != f.Zoom.To) { f.ZoomTo = f.Zoom.To; f.ZoomName = M.ZoomText(new[] { f.ZoomTo }); }
            float fov = M.Fov(f.Zoom.At); var c = f.W.configuration;
            c.sightModes[0] = new Weapon.SightMode { overrideFov = true, fov = fov, name = f.ZoomName }; if (f.AltScope != null) f.Alt.configuration.aimFov = fov;
        }

        static Mesh Disc()
        {
            if (disc != null) return disc;
            const int N = 20; var v = new Vector3[N + 1]; var t = new int[N * 3];
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N; v[i + 1] = new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, 0f); t[i * 3] = 0; t[i * 3 + 1] = (i + 1) % N + 1; t[i * 3 + 2] = i + 1; }
            disc = new Mesh { name = "Reloaded lens", vertices = v, uv = v.Select(p => new Vector2(p.x + .5f, p.y + .5f)).ToArray(), triangles = t };
            disc.RecalculateNormals(); disc.RecalculateBounds(); return disc;
        }

        // A drawn picture as a flat mesh, facing the eye. unit: metres for one of the picture's.
        static Mesh Flat(ScopePicture p, float unit)
        {
            var t = p.Triangles.ToArray(); var v = p.Points;
            for (int i = 0; i < t.Length; i += 3) { var a = v[t[i]]; var b = v[t[i + 1]]; var c = v[t[i + 2]]; if ((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) > 0f) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; } }
            var m = new Mesh { name = "Reloaded sight picture", vertices = v.Select(q => new Vector3(q.X * unit, q.Y * unit, 0f)).ToArray(), colors = v.Select(q => { Color c; c.r = q.R; c.g = q.G; c.b = q.B; c.a = q.A; return c; }).ToArray(), triangles = t };
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // The dot or ring, drawn for the size of the screen. It belongs to a point some metres ahead of the gun, so it stays on the
        // target when the gun sways. But it is light on the glass: you see it over everything behind the pane, the front sight too
        // (Nick, 30 Dec 2026). So it is put just behind the pane, on the line from your eye to that point, at the size it has there.
        static void Mark(Fitted f, Camera eye)
        {
            if (f.Mark == null) return;
            if (f.MarkFor != Screen.height)
            {
                f.MarkFor = Screen.height; if (f.OwnMark != null) UnityEngine.Object.Destroy(f.OwnMark);
                f.OwnMark = Flat(ScopeModel.Floating(f.MarkId, ScopeModel.Pixel(M.Fov(f.B.Part(GunSlot.Sight).Zoom[0]), Screen.height)), 1f);
                f.OwnMark.MarkDynamic(); f.MarkAt = f.OwnMark.vertices; f.MarkLit = f.OwnMark.colors;
                f.Mark.GetComponent<MeshFilter>().sharedMesh = f.OwnMark;
            }
            Vector3 at = f.MarkFar; float size = Mathf.Max(1f, Mathf.Abs(f.MarkFar.y)); bool through = false;
            if (eye != null)
            {
                var from = f.Mark.parent.InverseTransformPoint(eye.transform.position); float plane = f.Pane.localPosition.y + 0.004f * Mathf.Sign(f.MarkFar.y), part = (plane - from.y) / (f.MarkFar.y - from.y);
                if (part > 0.002f && part < 1f) { at = Vector3.Lerp(from, f.MarkFar, part); size = Mathf.Abs(plane - from.y); through = true; }
            }
            f.Mark.localPosition = at; f.Mark.localScale = Vector3.one * size;
            // Only what lies on the glass is lit; the edge of the pane cuts the rest off.
            var turn = f.Mark.localRotation; var mid = f.Pane.localPosition; var fresh = f.OwnMark.colors32; bool changed = false;
            for (int i = 0; i < f.MarkAt.Length; i++)
            {
                float k = 0f;
                if (through) { var q = at + turn * (f.MarkAt[i] * size); k = ScopeModel.OnGlass(f.Window, (q.x - mid.x) / f.PaneHalf.x, (q.z - mid.z) / f.PaneHalf.y); }
                Color c = Color.white; c.a = f.MarkLit[i].a * k; Color32 n = c; if (n.a != fresh[i].a || n.g != fresh[i].g) changed = true; fresh[i] = n;
            }
            if (changed) f.OwnMark.colors32 = fresh;
        }

        // The magnifier swings in and out; once it is in, the game takes you behind it as with a scope.
        static readonly FieldInfo shown = AccessTools.Field(typeof(Weapon), "showScopeObject"), aimed = AccessTools.Field(typeof(Weapon), "aimAmount");
        static void Magnify(Fitted f)
        {
            bool inside = f.Zoom.To > f.Zoom.Least * 1.01f; f.In = Mathf.MoveTowards(f.In, inside ? 1f : 0f, Time.deltaTime / M.HingeSeconds);
            f.Magnifier.localRotation = Quaternion.Euler(0f, 0f, M.HingeAngle * (1f - Mathf.SmoothStep(0f, 1f, f.In)));
            bool through = inside && f.In >= 1f; if (through == f.Through) return; f.Through = through;
            Behind(f.W, f.Scope, through, f.Aim); if (f.AltScope != null) Behind(f.Alt, f.AltScope, through, f.AltAim);
        }
        static void Behind(Weapon w, GameObject scope, bool on, float aim)
        {
            w.configuration.scopeAimObject = on ? scope : null;
            if (on) { aimed.SetValue(w, aim >= 1f ? 1f : 0f); return; }
            if ((bool)shown.GetValue(w)) { var all = (List<Renderer>)hidden.GetValue(w); if (all != null) foreach (var r in all) if (r != null) r.enabled = true; shown.SetValue(w, false); }
            scope.SetActive(false);
        }

        // ================================================================ what the parts change
        static void Numbers(Fitted f)
        {
            var c = f.W.configuration; var s = f.B.Stats();
            c.kickback *= s.Recoil; c.randomKick *= s.Recoil; c.snapMagnitude *= s.Recoil;
            c.followupMaxSpreadHip *= s.Hip; c.followupMaxSpreadAim *= s.Aim; c.spread *= s.Aim;
            c.kickbackProneMultiplier *= s.Prone; c.followupSpreadProneMultiplier *= s.Prone; c.snapProneMultiplier *= s.Prone;
            c.unholsterTime = Mathf.Max(0.3f, c.unholsterTime + s.Raise);
            f.Reload = c.reloadTime *= s.Reload;
            if (s.Rounds > 0) { c.ammo = s.Rounds; f.W.ammo = s.Rounds; }
            c.spareAmmo += s.Spare; f.W.spareAmmo += s.Spare;
        }

        static void Extras(Fitted f, Transform hold)
        {
            if (f.B.HasLaser)
            {
                if (spot == null) spot = new Material(Shader.Find("Sprites/Default")) { name = "Reloaded laser", color = Theme.Hex(0xFF2A1C) };     // the laser's own light
                var go = new GameObject("Reloaded laser dot"); go.AddComponent<MeshFilter>().sharedMesh = Disc();
                f.Dot = go.AddComponent<MeshRenderer>(); f.Dot.sharedMaterial = spot; f.Dot.shadowCastingMode = ShadowCastingMode.Off; f.Dot.enabled = false;
            }
            if (f.B.HasLight)
            {
                var go = new GameObject("Reloaded gun light"); f.Torch = go.AddComponent<Light>();
                f.Torch.type = LightType.Spot; f.Torch.spotAngle = 48f; f.Torch.range = 55f; f.Torch.intensity = 1.9f; f.Torch.color = Theme.Hex(0xFFF4DC); f.Torch.shadows = LightShadows.None; f.Torch.cullingMask = ~(1 << f.W.gameObject.layer | 1 << 18);      // not the gun and hands right behind it
                 f.Torch.enabled = false;
            }
        }

        // ---------------------------------------------------------------- flashlight
        static Fitted InHand
        {
            get { var a = LocalPlayer.actor; Fitted f; return a != null && !a.dead && a.activeWeapon != null && guns.TryGetValue(a.activeWeapon, out f) ? f : null; }
        }
        // One of ours in your hands: what hangs under its barrel is a weapon of its own, not another way to fire it.
        public static bool Holding { get { return InHand != null; } }
        public static bool HasTorch { get { var f = InHand; return f != null && f.Torch != null; } }
        public static bool TorchOn { get { return torchOn; } }
        // Every match starts with the flashlight on at night and off by day, where it shows nothing but still costs about 2 ms a frame
        // (Mountain Base, 31 Dec 2026): everything it reaches is drawn once more. After that the player's button counts.
        static GameModeBase torchFor;
        static void TorchForMatch()
        {
            var now = GameModeBase.activeGameMode; if (now == null || ReferenceEquals(now, torchFor)) return;
            torchFor = now; var p = GameManager.GameParameters(); torchOn = p != null && p.nightMode;
        }
        public static KeyCode TorchKey { get { return torchKey.Value; } }
        public static void ToggleTorch() { torchOn = !torchOn; Toast.Show(torchOn ? "Flashlight on" : "Flashlight off"); ControlHints.Used(Hint.GunWheel); }
        static bool laserOn = true;
        public static bool HasLaser { get { var f = InHand; return f != null && f.Dot != null; } }
        public static bool LaserOn { get { return laserOn; } }
        public static void ToggleLaser() { laserOn = !laserOn; Toast.Show(laserOn ? "Laser on" : "Laser off"); ControlHints.Used(Hint.GunWheel); }
        // A tap of the gun wheel's button: the light, or the laser of a gun without one.
        public static void Tap()
        {
            if (!Wheels.CanOpen() || LocalPlayer.actor.IsSeated()) return;
            if (Javelin.InHand) { Javelin.Switch(); return; }                       // no light on it: here the tap is top or direct attack
            if (HasTorch) ToggleTorch(); else if (HasLaser) ToggleLaser(); else Toast.Show("No light or laser on this gun");
        }

        // ================================================================ every frame (Plugin.LateUpdate, after the animations)
        public static void Tick()
        {
            TorchForMatch(); EmptyTubes.Tick(); Gadgets.Tick(); SquadKit.Tick(); Knife.Tick(); Flashbang.Tick(); Watch(); if (guns.Count == 0) return;
            if (guns.Keys.Any(w => w == null)) foreach (var w in guns.Keys.Where(w => w == null).ToList()) { Drop(guns[w]); guns.Remove(w); }
            var held = InHand; BoltsBack(); var main = LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera : null;
            foreach (var f in guns.Values)
            {
                var w = f.W; bool mine = f == held && w.GetActiveSubWeapon().unholstered && !w.isHidden;      // with the second weapon out the game calls the rifle itself put away
                bool aim = mine && w.aiming && !w.reloading && w.GetActiveSubWeapon() == w;
                f.Aim = Mathf.MoveTowards(f.Aim, aim ? 1f : 0f, Time.deltaTime / AimSeconds);
                bool altAim = f.Kind == GunSecond.Shotgun && mine && f.Alt != null && f.Alt.aiming && !f.Alt.reloading && w.GetActiveSubWeapon() == f.Alt;
                f.AltAim = Mathf.MoveTowards(f.AltAim, altAim ? 1f : 0f, Time.deltaTime / AimSeconds);
                float turnTo = Mathf.SmoothStep(0f, 1f, f.AltAim);
                float up = Mathf.SmoothStep(0f, 1f, f.Aim);
                w.transform.localPosition = f.Shift * up + new Vector3(f.B.RestX, f.B.RestY, f.B.RestZ) * (1f - up) + (turnTo > 0f ? AltShift(f) * turnTo : Vector3.zero);
                if (turnTo > 0f || f.AltMoved) { w.transform.localRotation = Quaternion.Slerp(Quaternion.identity, AltTurn, turnTo); f.AltMoved = turnTo > 0f; }
                Load(f); if (f.Loaded != null && f.Limbs == null) Launcher(f, f == held);
                if (f.Bones != null && (f.Mix > 0f || f.Raise > 0f)) Undo(f);
                if (f.B.Gun.Bolt) f.Loading = w.reloading && w.GetActiveSubWeapon() == w ? Mathf.Max(0f, f.Loading) + Time.deltaTime / Mathf.Max(0.3f, w.configuration.reloadTime) : -1f;
                if (f.Steady != null) Steadied(f, f == held);
                if (f.Left != null && f == held) Lift(f, w.reloading && !f.B.Gun.Thrown && f.Bones == null); if (f.B.Gun.RightUp != 0f && f.Right != null && f == held) Bring(f.Right, f.Body.forward * f.B.Gun.RightUp, Quaternion.identity, ref f.RightUpper, ref f.RightFore); if (f.Pull != null && f == held) Pumped(f, w.reloading); if (f.Right != null && f == held) Tilt(f);
                if (f.B.Gun.Bolt) Worked(f, f == held);
                if (f.Drum != null) Cylinder(f, f == held); else if (f.Limbs != null) Bow(f, f == held); else if (f.Bones != null) { Loading(f, f == held); Raising(f, f == held); }
                if (w.animator != null && w.gameObject.activeInHierarchy) w.animator.speed = w.reloading && w.GetActiveSubWeapon() == w ? f.Pace : 1f;

                if (f.View != null) f.View.Raised = Mathf.Max(f.Aim, f.AltAim);
                if (f.Magnifier != null) Magnify(f);
                if (f.Zoom != null && f == held) Zoomed(f);
                if (f == held) Mark(f, main);
                if (f.Up != null)
                {
                    bool prone = w.user != null && w.user.stance == Actor.Stance.Prone;
                    if (prone != f.Prone) { f.Prone = prone; f.Up.SetActive(!prone); f.Down.SetActive(prone); if (f.UpOutside != null) { f.UpOutside.gameObject.SetActive(!prone); f.DownOutside.gameObject.SetActive(prone); } }
                }
                if (f.Dot != null) Laser(f, laserOn && mine && !w.GetActiveSubWeapon().reloading && !LocalPlayer.controller.IsSprinting(), main);
                if (f.Torch != null)
                {
                    f.Torch.enabled = f == held && torchOn && main != null && !w.isHidden;
                    if (f.Torch.enabled) f.Torch.transform.SetPositionAndRotation(main.transform.TransformPoint(0.09f, -0.09f, 0.3f), main.transform.rotation);
                }
            }
        }

        // The left hand of borrowed animations lies where their rifle's handguard is. On a gun with another shape it is lifted to where ours has something
        // to hold: shoulder, elbow and wrist stay joined, the elbow stays on its side, the hand keeps its turn. Let go for the reload, which has its own way.
        const float LiftSeconds = 0.25f;
        static Binoculars.Arm Arm(Transform root, string side)
        {
            var a = new Binoculars.Arm { Left = side == ".L", Upper = Binoculars.Deep(root, "Arm" + side), Fore = Binoculars.Deep(root, "Arm" + side + ".001"), Hand = Binoculars.Deep(root, "Hand" + side) };
            return a.Upper != null && a.Fore != null && a.Hand != null && a.Hand.IsChildOf(a.Fore) && a.Fore.IsChildOf(a.Upper) ? a : null;
        }
        static void Lift(Fitted f, bool away)
        {
            f.Lift = Mathf.MoveTowards(f.Lift, away ? 0f : 1f, Time.deltaTime / LiftSeconds); var a = f.Left;
            var by = Moved(f) * Mathf.SmoothStep(0f, 1f, f.Lift);
            if (f.Mag != null && f.Lift < 1f) by += Loading(f, a.Hand.position) * Mathf.SmoothStep(0f, 1f, 1f - f.Lift);
            Bring(a, by, Quaternion.identity, ref f.LeftUpper, ref f.LeftFore);
        }
        static Vector3 Moved(Fitted f) { return f.Body.forward * f.B.LeftUp + f.Body.up * f.B.LeftBack + f.Body.right * f.B.Gun.LeftAside; }      // the body's forward is the gun's up, its up runs back along the gun
        // The shoulder back from where Bring pushed it, but only if it still is there. The AK's clips move the shoulder too: put back to where it was from the hip, it
        // stayed there while aiming and loading, and hand and forearm stood beside the iron sights (test of 0.85.20.497).
        static void Unpush(Binoculars.Arm a)
        {
            if (a.Pushed && a.Upper.localPosition.Equals(a.PushedTo)) a.Upper.localPosition = a.From;
            a.Pushed = false;
        }
        // A hand of the borrowed animations, moved by so much and turned. upper, fore: how the arm was left the last time.
        static void Bring(Binoculars.Arm a, Vector3 by, Quaternion turned, ref Quaternion leftUpper, ref Quaternion leftFore)
        {
            if (by == Vector3.zero) Unpush(a);
            if (by == Vector3.zero || a.Upper.localRotation == leftUpper && a.Fore.localRotation == leftFore) return;      // the animation stood still since: already moved
            // The game's clips never move the hand off its wrist, and then the animator doesn't write that place again. Ours stayed in it: with each tube of the AT4 the
            // hand was carried further out (test of 0.85.20.487). So whatever still is as we left it goes back first.
            Back(a, leftUpper, leftFore);
            a.Brought = true; a.UpperWas = a.Upper.localRotation; a.ForeWas = a.Fore.localRotation; a.HandWas = a.Hand.localPosition; a.HandTurnWas = a.Hand.localRotation;
            Unpush(a);
            var turn = turned * a.Hand.rotation; Vector3 shoulder = a.Upper.position, elbow = a.Fore.position, hand = a.Hand.position, to = hand + by;
            // Too far for the arm: the shoulder comes along, as with the Javelin; you don't see it. Much too far, and it goes down first, out of the picture (ShoulderDown).
            float reach = (Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, hand)) * JavelinModel.ArmPart, more = Vector3.Distance(shoulder, to) - reach;
            if (a.Push && more > 0f) { a.From = a.Upper.localPosition; a.Pushed = true; if (a.View != null) a.Upper.position -= a.View.up * GunKitModel.ShoulderDown(more); var way0 = to - a.Upper.position; a.Upper.position += way0.normalized * Mathf.Max(0f, way0.magnitude - reach); a.PushedTo = a.Upper.localPosition; shoulder = a.Upper.position; elbow = a.Fore.position; }
            float upper = Vector3.Distance(shoulder, elbow), fore = Vector3.Distance(elbow, hand); var way = to - shoulder; float far = Mathf.Min(way.magnitude, (upper + fore) * 0.995f); way.Normalize();
            float along = (upper * upper - fore * fore + far * far) / (2f * far); var side = Vector3.ProjectOnPlane(elbow - shoulder, way).normalized;
            var bent = shoulder + way * along + side * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            a.Upper.rotation = Quaternion.FromToRotation(elbow - shoulder, bent - shoulder) * a.Upper.rotation;
            a.Fore.rotation = Quaternion.FromToRotation(a.Hand.position - a.Fore.position, to - a.Fore.position) * a.Fore.rotation;
            a.Hand.position = to; a.Hand.rotation = turn; leftUpper = a.Upper.localRotation; leftFore = a.Fore.localRotation; a.HandAt = a.Hand.localPosition; a.HandTurn = a.Hand.localRotation;
        }

        // An arm that Bring moved, back to where the animation had it.
        static void Back(Binoculars.Arm a, Quaternion leftUpper, Quaternion leftFore)
        {
            if (!a.Brought) return;
            if (a.Upper.localRotation.Equals(leftUpper)) a.Upper.localRotation = a.UpperWas;
            if (a.Fore.localRotation.Equals(leftFore)) a.Fore.localRotation = a.ForeWas;
            if (a.Hand.localPosition.Equals(a.HandAt)) a.Hand.localPosition = a.HandWas;
            if (a.Hand.localRotation.Equals(a.HandTurn)) a.Hand.localRotation = a.HandTurnWas;
            a.Brought = false;
        }

        // While the game's rifle comes up, its left hand lets go of the handguard, pulls the charging handle right before your eye and goes back. On our guns that
        // put a large piece of arm across the picture (test of 0.85.20.492: M240B, M16A4, MP5K), and the hand went where no handle of theirs is. So on all guns in
        // the rifle's hands it stays where it holds the gun, and the handle stays closed. Bring then moves it to our gun's own place, as always.
        internal class Steady
        {
            public Binoculars.Arm Arm; public Transform[] Bones; public Vector3[] RestAt, WasAt, PutAt; public Quaternion[] RestTurn, WasTurn, PutTurn;
            public Vector3 HandAt; public Quaternion HandTurn; public float Much; public int State; public bool Rises;
        }
        static readonly List<AnimatorClipInfo> playing = new List<AnimatorClipInfo>();
        static void Steadies(Fitted f, Transform prefab, Transform body, Transform pull, Vector3 pullRest)
        {
            var arm = Arm(f.W.transform, ".L"); var like = Arm(prefab, ".L"); if (arm == null || like == null || body == null) return;
            var a = arm.Upper.GetComponentsInChildren<Transform>(true).ToList(); var b = like.Upper.GetComponentsInChildren<Transform>(true); if (!a.Select(x => x.name).SequenceEqual(b.Select(x => x.name))) { Plugin.Log.LogWarning("[Guns] " + f.B.Gun.Name + ": other hands than the game's, the left one moves while it comes up"); return; }
            var at = b.Select(x => x.localPosition).ToList(); var turn = b.Select(x => x.localRotation).ToList();
            if (pull != null) { a.Add(pull); at.Add(pullRest); turn.Add(pull.localRotation); }
            f.Steady = new Steady
            {
                Arm = arm, Bones = a.ToArray(), RestAt = at.ToArray(), RestTurn = turn.ToArray(), WasAt = new Vector3[a.Count], PutAt = new Vector3[a.Count], WasTurn = new Quaternion[a.Count], PutTurn = new Quaternion[a.Count],
                HandAt = body.InverseTransformPoint(like.Hand.position), HandTurn = Quaternion.Inverse(body.rotation) * like.Hand.rotation,
            };
        }
        static void Steadied(Fitted f, bool held)
        {
            var s = f.Steady; var w = f.W;
            if (s.Much > 0f)      // what the animator doesn't write again still is as we left it: first Bring's part back, then ours
            {
                if (f.Left != null) { Unpush(f.Left); Back(f.Left, f.LeftUpper, f.LeftFore); }
                for (int i = 0; i < s.Bones.Length; i++)
                {
                    if (s.Bones[i].localRotation.Equals(s.PutTurn[i])) s.Bones[i].localRotation = s.WasTurn[i];
                    if (s.Bones[i].localPosition.Equals(s.PutAt[i])) s.Bones[i].localPosition = s.WasAt[i];
                }
            }
            bool up = held && (!w.unholstered || Rises(w, s)) && !w.reloading;      // the animation runs on for a moment after the gun can fire
            bool rests = held && f.B.Gun.Bolt && f.Loading > BoltWork.Rests && w.ammo <= 0;      // the right hand closes the bolt (Worked)
            s.Much = up ? 1f : rests ? Mathf.MoveTowards(s.Much, 1f, Time.deltaTime / LiftSeconds) : held ? Mathf.MoveTowards(s.Much, 0f, Time.deltaTime / LiftSeconds) : 0f; if (s.Much <= 0f) return;
            for (int i = 0; i < s.Bones.Length; i++) { s.WasAt[i] = s.Bones[i].localPosition; s.WasTurn[i] = s.Bones[i].localRotation; s.Bones[i].localPosition = s.RestAt[i]; s.Bones[i].localRotation = s.RestTurn[i]; }
            Place(s.Arm, f.Body.TransformPoint(s.HandAt), f.Body.rotation * s.HandTurn, Vector3.zero, 0f); float much = Mathf.SmoothStep(0f, 1f, s.Much);
            for (int i = 0; i < s.Bones.Length; i++)
            {
                s.Bones[i].localRotation = Quaternion.Slerp(s.WasTurn[i], s.Bones[i].localRotation, much); s.Bones[i].localPosition = Vector3.Lerp(s.WasAt[i], s.Bones[i].localPosition, much);
                s.PutTurn[i] = s.Bones[i].localRotation; s.PutAt[i] = s.Bones[i].localPosition;
            }
        }
        static bool Rises(Weapon w, Steady s)
        {
            if (w.animator == null || !w.animator.isActiveAndEnabled || w.animator.layerCount == 0) return false;
            int now = w.animator.GetCurrentAnimatorStateInfo(0).fullPathHash; if (now == s.State) return s.Rises;
            playing.Clear(); w.animator.GetCurrentAnimatorClipInfo(0, playing); if (playing.Count == 0) return false;
            s.State = now; return s.Rises = playing.Any(x => x.clip != null && x.clip.name.EndsWith("Unholster"));
        }

        // The Skorpion's folded-out stock runs right over the right hand, higher than the game's gun is there, and went through it (test of 0.85.20.478). So the hand
        // turns around the trigger finger, its back end down: the finger stays on the trigger, the palm behind the grip, and the bars pass over hand and forearm.
        static void Tilt(Fitted f)
        {
            float by = f.B.Part(GunSlot.Stock).HandTilt; if (by == 0f) return;
            var turned = Quaternion.AngleAxis(-by, f.Body.right); var arm = f.Body.TransformPoint(new Vector3(0f, f.B.Gun.FingerBack, f.B.Gun.FingerUp)) - f.Right.Hand.position;      // the body's y runs back, its z up
            Bring(f.Right, arm - turned * arm, turned, ref f.RightUpper, ref f.RightFore);
        }

        // A bolt worked by hand, after the animations: theirs knows nothing of it. The bolt by BoltWork, the right hand on its knob, and the gun comes up a little and leans over so that
        // you see it, but not while you aim. Measured from the game's own clock of the last shot, so a pause or slow motion holds it too.
        static readonly FieldInfo lastShot = AccessTools.Field(typeof(Weapon), "lastFiredTimestamp");
        static void Worked(Fitted f, bool held)
        {
            var w = f.W; float since = Time.time - (float)lastShot.GetValue(w); var s = BoltWork.At(since, w.ammo, f.Loading);
            f.Bolt.localPosition = new Vector3(0f, 0f, -BoltWork.Back * s.Drawn); f.Bolt.localRotation = Quaternion.Euler(0f, 0f, BoltWork.Turn * s.Turned);
            if (since < BoltWork.Throws) f.Thrown = false;
            else if (!f.Thrown) { f.Thrown = true; if (held && since < BoltWork.Seconds) foreach (var x in f.Empties) if (x != null) x.Play(false); }

            float lean = held ? s.Lift * (1f - Mathf.SmoothStep(0f, 1f, f.Aim)) : 0f;
            if (lean > 0f || f.Leans)
            {
                f.Leans = lean > 0f; var turn = Quaternion.Euler(0f, 0f, -BoltWork.Tilt * lean); var axis = new Vector3(BoltWork.AxisX, BoltWork.AxisY, 0f);
                w.transform.localRotation = turn; w.transform.localPosition += V(BoltWork.Up) * lean + axis - turn * axis;
            }

            var a = f.Right; if (a == null) return; Unpush(a); Back(a, f.RightUpper, f.RightFore); if (!held || s.Hand <= 0f) return;
            a.Brought = true; a.UpperWas = a.Upper.localRotation; a.ForeWas = a.Fore.localRotation; a.HandWas = a.Hand.localPosition; a.HandTurnWas = a.Hand.localRotation; a.From = a.Upper.localPosition;
            var gun = f.Bolt.parent; var knob = f.Bolt.TransformPoint(V(BoltWork.Knob)) - gun.TransformVector(V(BoltWork.Hold));
            var to = Vector3.Lerp(a.Hand.position, knob, s.Hand) + gun.TransformVector(V(BoltWork.Out)) * Mathf.Sin(Mathf.PI * s.Hand);
            Place(a, to, a.Hand.rotation, a.Upper.position + w.transform.TransformVector(V(BoltWork.Shoulder)) * s.Hand, 1f);
            a.Pushed = true; a.PushedTo = a.Upper.localPosition; f.RightUpper = a.Upper.localRotation; f.RightFore = a.Fore.localRotation; a.HandAt = a.Hand.localPosition; a.HandTurn = a.Hand.localRotation;
        }

        // A pump gun after the animations. The bolt follows the forend only as far as it goes. The game lays the first round of an empty gun into a port that lies
        // higher than ours, so there the right hand and the round come down to our port. A round that is in the tube, or behind the closed bolt, is not drawn.
        const float HandNear = 0.12f, HandFar = 0.30f, RoundFar = -0.15f, RoundIn = -0.02f, InTube = -0.042f;      // on the body: how far back the hand is at the port and away from it; how high the round is on its way there; from where up it is inside the tube
        static void Pumped(Fitted f, bool loading)
        {
            var g = f.B.Gun; float back = f.Pull.localPosition.y - f.PullRest.y;      // the body's y runs back, its z up
            if (f.Bolt != null) f.Bolt.localPosition = new Vector3(0f, 0f, Mathf.Max(0f, back - g.BoltBack));
            bool open = loading && back > 0.03f;
            if (open && f.Right != null)
            {
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HandFar, HandNear, f.Body.InverseTransformPoint(f.Right.Hand.position).y)) * Mathf.InverseLerp(0.03f, 0.06f, back);
                Bring(f.Right, -f.Body.forward * g.PortUp * near, Quaternion.identity, ref f.RightUpper, ref f.RightFore);
            }
            if (f.ShellOurs == null) return;
            var at = f.ShellOf.localPosition; if (open) at.z -= g.PortUp * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RoundFar, RoundIn, at.z));
            f.ShellOurs.localPosition = at; f.ShellOurs.localRotation = f.ShellOf.localRotation * SeatTurn; f.ShellLook.forceRenderingOff = !(loading && (open || at.z < InTube));
        }

        // While it loads, the left hand carries our magazine as the animation carries the game's: moved as far as our magazine lies from the game's, and turned
        // along with it. Only once the hand is away from where it holds the gun, so it leaves and comes back there without a jump.
        const float LoadNear = 0.02f, LoadAway = 0.11f, RifleNear = -0.11f, RifleAway = -0.03f;      // how far behind the body's zero the hand is on the gun, and on the magazine, metres; Rifle: the same for the PATRIOT's hands
        static Vector3 Loading(Fitted f, Vector3 hand)
        {
            var at = f.Body.InverseTransformPoint(hand); var part = f.B.Part(GunSlot.Magazine); bool rifle = f.B.Gun.Carrier == GunSpec.M4.Carrier;
            float away = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rifle ? RifleNear : LoadNear, rifle ? RifleAway : LoadAway, at.y)), up = part.HandUp * (rifle ? 1f : GunKitModel.AtMagazine(at.x));
            return f.Body.TransformDirection(f.Mag.localRotation * Quaternion.Inverse(f.MagRest) * new Vector3(part.HandAside, -f.B.Gun.LoadFront - part.HandFront, up)) * away;
        }

        // A launcher: loaded or empty to see, and the reload of one that is thrown away.
        static void Launcher(Fitted f, bool held)
        {
            var w = f.W; var r = f.B.Gun.Rocket;
            if (r.Thrown && w.reloading && held && w.animator != null)
            {
                f.Swap += Time.deltaTime; w.transform.localPosition += new Vector3(TubeSwap.Right, -TubeSwap.Down, 0f) * TubeSwap.Away(f.Swap);
                if (!f.NextUp && TubeSwap.NextUp(f.Swap))
                {
                    f.NextUp = true; f.Pace = TubeSwap.UpPace; w.animator.Play("Unholster", 0, 0f); w.animator.Update(0f); if (w.unholsterAudio != null) w.unholsterAudio.Play();      // Update: at once, or the old tube is back in the view for a picture
                    try { EmptyTubes.Drop(Show(f.B, null, 0, false), "Reloaded mag_" + f.B[GunSlot.Magazine], f.B.Gun.Rear, LocalPlayer.controller.fpCamera.transform); } catch (Exception e) { Plugin.Log.LogWarning("[Guns] empty tube: " + e.Message); }
                }
            }
            else { f.Swap = 0f; f.NextUp = false; if (r.Thrown) f.Pace = 1f; }
            bool full = w.ammo > 0 || f.NextUp; if (f.Bones != null && f.Mix > 0f && held) return;      // the rocket is in the hand (Loading)
            foreach (var x in f.Loaded) if (x != null && x.gameObject.activeSelf != full) x.gameObject.SetActive(full);
        }

        // ---------------------------------------------------------------- the reload of a rocket that goes in from the front (FrontLoad has the moves)
        // The game's animation under it puts a round in from behind. So for the reload both arms and the gun leave it: everything starts from the prefab's own pose, which
        // is the one the hands stand still in, and is moved from there. In and out of it the two are mixed for a moment.
        static void Front(Fitted f, Transform prefab)
        {
            var mine = Child(f.W.transform, "Armature"); var rest = Child(prefab, "Armature"); var body = Child(prefab, f.Body.name); f.Left = Arm(f.W.transform, ".L"); f.Right = Arm(f.W.transform, ".R"); if (mine == null || rest == null || body == null || f.Left == null || f.Right == null) { Plugin.Log.LogWarning("[Guns] " + f.B.Gun.Name + ": other hands than the game's, its own reload stays"); return; }
            var a = mine.GetComponentsInChildren<Transform>(true); var b = rest.GetComponentsInChildren<Transform>(true); if (!a.Select(x => x.name).SequenceEqual(b.Select(x => x.name))) { Plugin.Log.LogWarning("[Guns] " + f.B.Gun.Name + ": hands changed, the game's reload stays"); return; }
            f.Bones = new[] { f.Body }.Concat(a).ToArray(); b = new[] { body }.Concat(b).ToArray(); f.RestAt = b.Select(x => x.localPosition).ToArray(); f.RestTurn = b.Select(x => x.localRotation).ToArray(); f.WasTurn = new Quaternion[b.Length]; f.PutTurn = new Quaternion[b.Length]; f.WasAt = new Vector3[b.Length]; f.PutAt = new Vector3[b.Length];
            var hand = Binoculars.Deep(rest, "Hand.R"); f.RightAt = body.InverseTransformPoint(hand.position); f.RightTurn = Quaternion.Inverse(body.rotation) * hand.rotation;
        }
        // What the animator doesn't write again still is as Loading left it (Bring has the same trouble): back to how it was, before anything looks at it.
        static void Undo(Fitted f)
        {
            for (int i = 0; i < f.Bones.Length; i++)
            {
                if (f.Bones[i].localRotation.Equals(f.PutTurn[i])) f.Bones[i].localRotation = f.WasTurn[i];
                if (f.Bones[i].localPosition.Equals(f.PutAt[i])) f.Bones[i].localPosition = f.WasAt[i];
            }
        }
        // While it comes up the game's right hand is at the sight of its own launcher, beside ours. So it stays on the grip, until the gun is up.
        static void Raising(Fitted f, bool held)
        {
            f.Raise = !held || f.Mix > 0f ? 0f : Mathf.MoveTowards(f.Raise, f.W.unholstered ? 0f : 1f, f.W.unholstered ? Time.deltaTime / LiftSeconds : 1f); if (f.Raise <= 0f) return;
            Save(f); Place(f.Right, f.Body.TransformPoint(f.RightAt), f.Body.rotation * f.RightTurn, Vector3.zero, 0f); Blend(f, Mathf.SmoothStep(0f, 1f, f.Raise));
        }
        static void Save(Fitted f) { for (int i = 0; i < f.Bones.Length; i++) { f.WasTurn[i] = f.Bones[i].localRotation; f.WasAt[i] = f.Bones[i].localPosition; } }
        static void Blend(Fitted f, float mix)
        {
            for (int i = 0; i < f.Bones.Length; i++)
            {
                f.Bones[i].localRotation = Quaternion.Slerp(f.WasTurn[i], f.Bones[i].localRotation, mix); f.Bones[i].localPosition = Vector3.Lerp(f.WasAt[i], f.Bones[i].localPosition, mix);
                f.PutTurn[i] = f.Bones[i].localRotation; f.PutAt[i] = f.Bones[i].localPosition;
            }
        }
        static Vector3 V(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static void Loading(Fitted f, bool held)
        {
            var w = f.W; bool on = w.reloading && held;
            if (on && !f.Loads) { f.Since = 0f; var sound = w.reloadAudio; if (sound != null && sound.clip != null) sound.pitch = Mathf.Clamp(sound.clip.length / Mathf.Max(0.3f, w.configuration.reloadTime), 1f, 1.3f); }      // the game's sound is longer than our reload: a little quicker, and its end runs into the next moments
            f.Loads = on; if (on) { f.Since += Time.deltaTime; f.U = Mathf.Clamp01(f.Since / Mathf.Max(0.3f, w.configuration.reloadTime)); }
            bool was = f.Mix > 0f; f.Mix = held ? Mathf.MoveTowards(f.Mix, on ? 1f : 0f, Time.deltaTime / FrontLoad.Blend) : 0f;
            var rocket = f.Loaded[0];
            if (f.Mix <= 0f) { if (!was) return; rocket.localPosition = Vector3.zero; return; }
            float u = f.U, mix = Mathf.SmoothStep(0f, 1f, f.Mix); var root = w.transform; Save(f);
            for (int i = 0; i < f.Bones.Length; i++) { f.Bones[i].localPosition = f.RestAt[i]; f.Bones[i].localRotation = f.RestTurn[i]; }

            // How the hands lie on the gun, in its own axes; then the gun goes where it is loaded and they go with it.
            var seat = Seat(f.B.Gun); var at = f.Body.TransformPoint(seat); var back = Quaternion.Inverse(f.Body.rotation * SeatTurn);
            Vector3 left = back * (f.Left.Hand.position + Moved(f) - at), right = back * (f.Right.Hand.position - at); Quaternion leftTurn = back * f.Left.Hand.rotation, rightTurn = back * f.Right.Hand.rotation;
            at = root.TransformPoint(root.InverseTransformPoint(at) + V(FrontLoad.Gun(u))); var turn = root.rotation * Quaternion.LookRotation(V(FrontLoad.Way(u)));
            f.Body.rotation = turn * Quaternion.Inverse(SeatTurn); f.Body.position = at - f.Body.rotation * seat;
            Place(f.Right, at + turn * right, turn * rightTurn, Vector3.zero, 0f);

            // The rocket, and the left hand on it or back on the grip.
            var ahead = at + turn * new Vector3(0f, 0f, FrontLoad.Ahead(u)) + root.rotation * V(FrontLoad.Below(u)); var across = Quaternion.LookRotation(Vector3.right, Vector3.forward);      // the hand turned from around an upright grip to around the rocket
            var onRocket = ahead + turn * (V(FrontLoad.Hand(u)) + across * (left - V(FrontLoad.Grip))); float k = FrontLoad.OnRocket(u);
            Place(f.Left, Vector3.Lerp(at + turn * left, onRocket, k) + root.rotation * V(FrontLoad.Swing(u)), Quaternion.Slerp(turn * leftTurn, turn * across * leftTurn, k), root.TransformPoint(V(FrontLoad.Shoulder)), FrontLoad.Reaching(u));

            Blend(f, mix);
            rocket.position = f.Body.TransformPoint(seat) + turn * new Vector3(0f, 0f, FrontLoad.Ahead(u)) + root.rotation * V(FrontLoad.Below(u));
            bool seen = w.ammo > 0 || f.Loads && FrontLoad.Seen(u), home = w.ammo > 0 || f.Loads && FrontLoad.In(u); if (rocket.gameObject.activeSelf != seen) rocket.gameObject.SetActive(seen);
            for (int i = 1; i < f.Loaded.Length; i++) if (f.Loaded[i] != null && f.Loaded[i].gameObject.activeSelf != home) f.Loaded[i].gameObject.SetActive(home);
        }
        // A hand to a place, with its turn. An arm too short brings its shoulder along, out of view; from: another place for the shoulder, by so much.
        static void Place(Binoculars.Arm a, Vector3 to, Quaternion turn, Vector3 from, float much)
        {
            Vector3 shoulder = a.Upper.position, elbow = a.Fore.position, hand = a.Hand.position; float upper = Vector3.Distance(shoulder, elbow), fore = Vector3.Distance(elbow, hand); var at = Vector3.Lerp(shoulder, from, much);
            var way = to - at; float far = way.magnitude; way /= Mathf.Max(0.001f, far); float more = Mathf.Max(0f, far - (upper + fore) * FrontLoad.ArmPart); at += way * more; far = Mathf.Max(0.05f, far - more);
            float along = (upper * upper - fore * fore + far * far) / (2f * far); var bent = at + way * along + Vector3.ProjectOnPlane(elbow - shoulder, way).normalized * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            a.Upper.rotation = Quaternion.FromToRotation(elbow - shoulder, bent - at) * a.Upper.rotation; a.Upper.position = at;
            a.Fore.rotation = Quaternion.FromToRotation(a.Hand.position - a.Fore.position, to - a.Fore.position) * a.Fore.rotation; a.Hand.position = to; a.Hand.rotation = turn;
        }

        // ---------------------------------------------------------------- a crossbow (BowLoad has the moves, BowModel the strings)
        // Cocked it is one still piece for the limbs and one for the strings, as others always see it. After the shot and until it is cocked again those give way to limbs that turn
        // and strings that are stretched between them.
        static void Strung(Fitted f, Transform hold, int layer)
        {
            Func<string, GameObject> made = n => { var t = hold.Find("Reloaded " + n); return t != null ? t.gameObject : null; }; Func<string, float, float, Transform> hang = (n, x, z) => Hang(new GunPlace { Name = n, X = x, Z = z }, f.B, hold, layer).transform;
            f.Slide = hang(f.B.Handle, 0f, 0f); f.Still = new[] { made(GunBuild.Limbs), made(GunBuild.String) }; f.Spares = Enumerable.Range(1, BowModel.Quiver).Select(i => made(GunBuild.Spare + i)).ToArray();
            f.Limbs = new[] { hang("limb_l", -BowModel.PivotX, BowModel.PivotZ), hang("limb_r", BowModel.PivotX, BowModel.PivotZ) }; f.Cords = new[] { hang("cord", 0f, 0f), hang("cord", 0f, 0f), hang("cable", 0f, 0f), hang("cable", 0f, 0f) };
            f.Moving2 = f.Limbs.Concat(f.Cords).Select(x => x.gameObject).ToArray();
        }
        static void Show(GameObject[] all, bool on) { foreach (var x in all) if (x != null && x.activeSelf != on) x.SetActive(on); }
        static void Strings(Fitted f, float bent, float middle)
        {
            bool still = bent >= 1f; Show(f.Still, still); Show(f.Moving2, !still); if (still) return;
            for (int i = 0; i < 4; i++)
            {
                int side = i % 2 == 0 ? -1 : 1; if (i < 2) f.Limbs[i].localRotation = Quaternion.Euler(0f, side * BowModel.Flex * bent, 0f);
                V3 from, to; BowModel.String(side, bent, middle, i > 1, out from, out to); var way = V(to) - V(from); var c = f.Cords[i]; c.localPosition = V(from); c.localRotation = Quaternion.LookRotation(way); c.localScale = new Vector3(1f, 1f, way.magnitude);
            }
        }
        static void Bow(Fitted f, bool held)
        {
            var w = f.W; bool on = w.reloading && held && f.Bones != null, loaded = w.ammo > 0; if (f.Had > 0 && !loaded) f.ShotAt = Time.time; f.Had = w.ammo;
            if (on && !f.Loads) f.Since = 0f; f.Loads = on; if (on) { f.Since += Time.deltaTime; f.U = Mathf.Min(1f, f.Since / Mathf.Max(0.3f, w.configuration.reloadTime)) * BowLoad.Seconds; }
            bool was = f.Mix > 0f; f.Mix = held ? Mathf.MoveTowards(f.Mix, on ? 1f : 0f, Time.deltaTime / FrontLoad.Blend) : 0f; var bolt = f.Loaded[0]; for (int i = 0; i < f.Spares.Length; i++) if (f.Spares[i] != null && f.Spares[i].activeSelf != w.spareAmmo > i) f.Spares[i].SetActive(w.spareAmmo > i);
            for (int i = 1; i < f.Loaded.Length; i++) if (f.Loaded[i] != null && f.Loaded[i].gameObject.activeSelf != loaded) f.Loaded[i].gameObject.SetActive(loaded);

            if (!on)
            {
                float bent = 1f, middle = BowModel.Cocked; if (!loaded) BowModel.Shot(Time.time - f.ShotAt, out bent, out middle); Strings(f, bent, middle);
                f.Slide.localPosition = Vector3.zero; bolt.localPosition = Vector3.zero; if (bolt.gameObject.activeSelf != loaded) bolt.gameObject.SetActive(loaded);
            }
            else
            {
                Strings(f, BowLoad.Bent(f.U), BowLoad.String(f.U)); f.Slide.localPosition = new Vector3(0f, 0f, BowLoad.Drawn(f.U)); bolt.localPosition = V(BowLoad.Bolt(f.U)); bool seen = BowLoad.Seen(f.U); if (bolt.gameObject.activeSelf != seen) bolt.gameObject.SetActive(seen);
            }
            if (f.Mix <= 0f) { if (was) w.transform.localRotation = Quaternion.identity; return; }

            // The gun comes up and leans over, turned around a point beside it; the hands go with it.
            float u = f.U, mix = Mathf.SmoothStep(0f, 1f, f.Mix), up = BowLoad.Up(u) * mix; var root = w.transform; var lean = Quaternion.Euler(0f, 0f, BowLoad.Lean * up) * Quaternion.Euler(-BowLoad.Nose * up, 0f, 0f);
            root.localRotation = lean; root.localPosition += V(BowLoad.Lift) * up + V(BowLoad.Pivot) - lean * V(BowLoad.Pivot);
            Save(f); for (int i = 0; i < f.Bones.Length; i++) { f.Bones[i].localPosition = f.RestAt[i]; f.Bones[i].localRotation = f.RestTurn[i]; }
            var at = f.Body.TransformPoint(Seat(f.B.Gun)); var turn = f.Body.rotation * SeatTurn; var back = Quaternion.Inverse(turn);
            Vector3 left = back * (f.Left.Hand.position + Moved(f) - at), right = back * (f.Right.Hand.position - at); Quaternion leftTurn = back * f.Left.Hand.rotation, rightTurn = back * f.Right.Hand.rotation;
            float r = BowLoad.Right(u), l = BowLoad.Left(u); var knob = V(BowLoad.Knob) + new Vector3(0f, 0f, BowLoad.Slide(u)) - V(BowLoad.InRight); var onBolt = V(BowLoad.Bolt(u)) + new Vector3(0f, 0f, BowModel.Cocked) + V(BowLoad.InLeft);
            Place(f.Right, at + turn * (Vector3.Lerp(right, knob, r) + V(BowLoad.RightOut) * Mathf.Sin(Mathf.PI * r)), turn * rightTurn, f.Right.Upper.position + root.TransformVector(V(BowLoad.RightShoulder)), r);
            Place(f.Left, at + turn * (Vector3.Lerp(left, onBolt, l) + V(BowLoad.LeftOut) * Mathf.Sin(Mathf.PI * l)), turn * Quaternion.Euler(0f, 0f, BowLoad.LeftTurn * l) * leftTurn, f.Left.Upper.position + root.TransformVector(V(BowLoad.LeftShoulder)), l);
            Blend(f, mix);
        }
        // No fire and no gas comes out of it, whoever holds it.
        internal static bool IsBow(Weapon w) { var p = w.configuration != null ? w.configuration.projectilePrefab : null; return p != null && p.GetComponent<BoltRound>() != null; }
        // Your crossbow, for bolts that lie around (Bolts.cs).
        static void BoltsBack() { Fitted mine = null; foreach (var f in guns.Values) if (f.Limbs != null && f.W != null) mine = f; Bolts.Tick(mine != null ? mine.W : null, mine != null ? mine.W.configuration.spareAmmo : 0); }

        // ---------------------------------------------------------------- a launcher with a cylinder (DrumLoad has the moves)
        static void Chambers(Fitted f, int layer)
        {
            f.Live = new GameObject[DrumLoad.Chambers]; f.Empty = new GameObject[DrumLoad.Chambers];
            for (int i = 0; i < DrumLoad.Chambers; i++) { f.Live[i] = Hang("round_" + f.B[GunSlot.Magazine], f.B, f.Swing, layer); f.Empty[i] = Hang(GunBuild.Empty, f.B, f.Swing, layer); f.Empty[i].SetActive(false); }
            // The THUMPER's reload: open, a round in, closed. It waits in between while the other rounds go in, each with a click of its own.
            var w = f.W; var from = Heard(f.B.Gun).prefab.GetComponent<Weapon>().reloadAudio; var sound = w.reloadAudio; if (sound == null || from == null) return;
            sound.clip = from.clip; sound.volume = from.volume; sound.pitch = from.pitch; sound.loop = false;
            if (click == null) click = Resources.FindObjectsOfTypeAll<AudioClip>().FirstOrDefault(x => x.name == "Garand Reload Single Insert"); if (click == null) return;
            f.Click = new GameObject("Reloaded click").AddComponent<AudioSource>(); f.Click.transform.SetParent(w.transform, false); f.Click.playOnAwake = false; f.Click.clip = click; f.Click.volume = sound.volume; f.Click.spatialBlend = sound.spatialBlend; f.Click.outputAudioMixerGroup = sound.outputAudioMixerGroup;
        }
        static AudioClip click;
        // What the game's rifle has for a sight mark and its glass swings out with the sight; where they lie on the body stays what it was (Mark).
        static void Along(Fitted f, Transform body, params string[] names)
        {
            var t = new GameObject("Reloaded sight base").transform; t.SetParent(body, false); t.SetParent(f.Swing, true);
            foreach (var n in names) { var x = Child(body, n); if (x != null) x.SetParent(t, false); }
        }
        // Chamber i: what you see of it, in its place in the cylinder.
        static void Chamber(Fitted f, int i, DrumLoad.Sees see)
        {
            bool live = see == DrumLoad.Sees.Round || see == DrumLoad.Sees.Coming, empty = see == DrumLoad.Sees.Case || see == DrumLoad.Sees.Falling; if (f.Live[i].activeSelf != live) f.Live[i].SetActive(live); if (f.Empty[i].activeSelf != empty) f.Empty[i].SetActive(empty);
            var t = (live ? f.Live : f.Empty)[i].transform; t.localPosition = V(DrumLoad.Chamber(i, f.Turned)); t.localRotation = Quaternion.identity;
        }
        const float TurnSpeed = 480f;                                              // degrees a second, after a shot
        static void Cylinder(Fitted f, bool held)
        {
            var w = f.W; const int all = DrumLoad.Chambers; int gone = all - Mathf.Clamp(w.ammo, 0, all); bool on = w.reloading && held && f.Bones != null && gone > 0;
            if (on && !f.Loads) { f.Since = 0f; f.Gone = gone; f.Home = 0; int n; f.ToLoad = DrumLoad.Goes(w.spareAmmo, gone, out n) ? n : 1; }
            f.Loads = on; if (on) { f.Since += Time.deltaTime; f.U = Mathf.Min(1f, f.Since / Mathf.Max(0.3f, w.configuration.reloadTime)) * DrumLoad.Seconds(f.ToLoad); }
            bool was = f.Mix > 0f; f.Mix = held ? Mathf.MoveTowards(f.Mix, on ? 1f : 0f, Time.deltaTime / FrontLoad.Blend) : 0f;
            if (f.Mix > 0f) { SwingOut(f, f.U, f.ToLoad, Mathf.SmoothStep(0f, 1f, f.Mix)); if (on) Clicks(f); f.Ammo = -1; return; }

            // Closed: it turns on by one chamber with every shot.
            if (was) SwingTo(f.Swing, 0f); float to = 60f * gone; if (f.Ammo == w.ammo && f.Turned == to) return;
            f.Turned = f.Ammo < 0 || to < f.Turned ? to : Mathf.MoveTowards(f.Turned, to, TurnSpeed * Time.deltaTime); f.Ammo = w.ammo; f.Drum.localRotation = Quaternion.Euler(0f, 0f, f.Turned);
            for (int i = 0; i < all; i++) Chamber(f, i, i < gone ? DrumLoad.Sees.Case : DrumLoad.Sees.Round);
        }
        static void Clicks(Fitted f)
        {
            int home = DrumLoad.Home(f.U, f.ToLoad); if (home > f.Home && home > 1 && f.Click != null) f.Click.Play(); f.Home = home;
            var s = f.W.reloadAudio; if (s == null || f.ToLoad < 2) return; bool waits = f.U >= DrumLoad.First + DrumLoad.Each && f.U < DrumLoad.Last(f.ToLoad); if (waits) s.Pause(); else if (f.U >= DrumLoad.Last(f.ToLoad)) s.UnPause();
        }
        // As with the rocket from the front (Loading): both arms and the gun leave the game's animation and are moved from where they stand still.
        static void SwingOut(Fitted f, float t, int n, float mix)
        {
            var root = f.W.transform; Save(f); for (int i = 0; i < f.Bones.Length; i++) { f.Bones[i].localPosition = f.RestAt[i]; f.Bones[i].localRotation = f.RestTurn[i]; }
            var seat = Seat(f.B.Gun); var at = f.Body.TransformPoint(seat); var back = Quaternion.Inverse(f.Body.rotation * SeatTurn);
            Vector3 raw = back * (f.Left.Hand.position - at), left = raw + back * Moved(f), right = back * (f.Right.Hand.position - at); Quaternion leftTurn = back * f.Left.Hand.rotation, rightTurn = back * f.Right.Hand.rotation;
            at = root.TransformPoint(root.InverseTransformPoint(at) + V(DrumLoad.Gun(t, n))); var turn = root.rotation * Quaternion.LookRotation(V(DrumLoad.Way(t, n)));
            f.Body.rotation = turn * Quaternion.Inverse(SeatTurn); f.Body.position = at - f.Body.rotation * seat; Place(f.Right, at + turn * right, turn * rightTurn, Vector3.zero, 0f);
            SwingTo(f.Swing, DrumLoad.Opens * DrumLoad.Opened(t, n)); f.Turned = DrumLoad.Turn(t, n, f.Gone); f.Drum.localRotation = Quaternion.Euler(0f, 0f, f.Turned);

            // The left hand, between the grip that swings out and the round it brings; it holds the round as it holds the M4, whose grip lies elsewhere on the game's body.
            var hand = DrumLoad.HandAt(t, n); Vector3 inHand = raw + InHandShift(f.B.Gun), grip = at + turn * (f.Swing.localPosition + f.Swing.localRotation * left);
            var on = Vector3.Lerp(RoundAt(f, root, at, turn, hand.S) + turn * (inHand - V(DrumLoad.InHand(hand.S))), RoundAt(f, root, at, turn, 0f) + turn * (inHand - V(DrumLoad.InHand(0f))), hand.Next) + root.rotation * V(hand.Left);
            Place(f.Left, Vector3.Lerp(grip, on, hand.Round), Quaternion.Slerp(turn * f.Swing.localRotation * leftTurn, turn * leftTurn, hand.Round), Vector3.zero, 0f);
            Blend(f, mix);

            for (int i = 0; i < DrumLoad.Chambers; i++)
            {
                var see = DrumLoad.Look(t, n, f.Gone, i); Chamber(f, i, see);
                if (see == DrumLoad.Sees.Coming) { var x = f.Live[i].transform; x.position = RoundAt(f, root, at, turn, (t - DrumLoad.First) / DrumLoad.Each - (i - (f.Gone - n))); x.rotation = turn; }
                if (see == DrumLoad.Sees.Falling) { var x = f.Empty[i].transform; float u = DrumLoad.Fall(t, n, f.Gone, i); x.position += turn * Vector3.back * DrumLoad.Slid(u) - root.up * DrumLoad.Dropped(u); x.rotation = turn; }
            }
        }
        static Vector3 RoundAt(Fitted f, Transform root, Vector3 at, Quaternion turn, float s) { return at + turn * (f.Swing.localPosition + f.Swing.localRotation * V(DrumLoad.In) - Vector3.forward * DrumLoad.Behind(s)) + root.rotation * V(DrumLoad.Away(s)); }

        static void Laser(Fitted f, bool lit, Camera main)
        {
            RaycastHit hit; bool show = false; Ray eye;
            if (!Crosshair.Ray(main, out eye) && main != null) eye = new Ray(main.transform.position, main.transform.forward);      // from the hip the laser lies in the crosshair
            if (lit && main != null && Physics.Raycast(eye.origin + eye.direction * 0.6f, eye.direction, out hit, 250f, ~(1 << 18 | 1 << 2), QueryTriggerInteraction.Ignore))
            {
                show = true;
                float size = 0.012f + 0.0045f * hit.distance * main.fieldOfView / 60f; var t = f.Dot.transform;      // never smaller than you can see
                t.position = hit.point - main.transform.forward * Mathf.Min(0.05f + 0.01f * hit.distance, hit.distance); t.rotation = main.transform.rotation; t.localScale = Vector3.one * size;
            }
            if (f.Dot.enabled != show) f.Dot.enabled = show;
        }

        static void Drop(Fitted f)
        {
            if (f.Dot != null) UnityEngine.Object.Destroy(f.Dot.gameObject);
            if (f.Torch != null) UnityEngine.Object.Destroy(f.Torch.gameObject);
            if (f.OwnMark != null) UnityEngine.Object.Destroy(f.OwnMark);
        }

        // The silencer switch: our own silencer at the end of the barrel instead of the general tube, and a built-on one gives way
        // to what the plain gun has there.
        public static void Quiet(Weapon w, bool quiet)
        {
            Fitted f; if (!guns.TryGetValue(w, out f) && !mates.TryGetValue(w, out f) || f.Quiet == quiet || f.B.Gun.QuietMuzzle == null) return;
            f.Quiet = quiet; string id = quiet == f.B.Stats().Quiet ? f.B[GunSlot.Muzzle] : quiet ? f.B.Gun.QuietMuzzle : new GunBuild(f.B.Gun)[GunSlot.Muzzle];
            var mesh = Piece(f.B.Gun, MuzzlePlace(f.B, id), IsCamo(f.B[GunSlot.Paint]));
            foreach (var x in new[] { f.Muzzle, f.MuzzleOutside }) if (x != null) x.GetComponent<MeshFilter>().sharedMesh = mesh;
            var m = w.configuration.muzzles; float reach = f.B.Part(GunSlot.Barrel).Length + GunKitModel.Find(GunSlot.Muzzle, id).Length;
            if (m != null && m.Length > 0 && m[0].IsChildOf(f.Body)) m[0].position = (f.Muzzle ?? f.MuzzleOutside).transform.parent.TransformPoint(new Vector3(0f, 0f, reach));
        }

        // ================================================================ game hooks
        public static class Patches
        {
            // What you may take: the army's list, and always those of ours that say so (GunSpec.Always), and the Javelin.
            [HarmonyPostfix, HarmonyPatch(typeof(LoadoutUi), "CanUseWeaponEntry")]
            static void May(Entry __0, ref bool __result) { if (!__result && AlwaysYours(__0)) __result = true; }
            [HarmonyPostfix, HarmonyPatch(typeof(WeaponSelectionUi), "ShouldRemovePlayerTeamWeapon")]
            static void Gone(Entry __0, ref bool __result) { if (__result && AlwaysYours(__0)) __result = false; }

            // With a launcher fitted you get the game's rifle that has one, and a gun on borrowed hands the rifle it borrows them from.
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Take(Actor __instance, ref Entry entry)
            {
                swapped = null; enemys = null; had = null;
                chosen = null;
                try
                {
                    enemys = EnemyGuns.For(__instance, entry); if (enemys != null) { had = entry; entry = Of(enemys.Carrier); return; }      // the enemy on our own maps
                    var high = EnemyGuns.AntiAir(__instance, entry); if (high != null) { entry = high; return; }
                    var g = SpecOf(entry); if (g == null || __instance.aiControlled && SquadPlan.BuildFor(__instance, entry, g) == null) return;
                    bool second = !__instance.aiControlled && BuildOf(g).Launcher; if (!second && !g.Borrows) return;
                    var other = Of(second ? g.SecondPrefab : g.Carrier); if (other != null) { chosen = entry; entry = other; swapped = g; }
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Guns] launcher: " + e.Message); }
            }

            [HarmonyPostfix, HarmonyPriority(Priority.First), HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                var ours = swapped ?? SpecOf(entry); swapped = null; var picked = chosen;
                var theirs = enemys; enemys = null; if (theirs != null) { if (__result != null) EnemyGuns.Give(__instance, __result, theirs, had); return; }
                if (__result == null || ours == null) return; var his = __instance.aiControlled ? SquadPlan.BuildFor(__instance, picked ?? entry, ours) : null; if (__instance.aiControlled && his == null) return;
                if (picked == null && ours.Borrows) return;                              // its hands are missing: the game's own gun
                if (picked != null) __result.weaponEntry = picked;                       // the one you chose: its picture, and what you get again after a revive
                if (his != null) { try { DressMate(__result, his); } catch (Exception e) { Plugin.Log.LogWarning("[Guns] " + __instance.name + " keeps the game's own look: " + e); } return; }
                try { Dress(__result, entry, __instance, BuildOf(ours)); }
                catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Guns] the game's own rifle until the game restarts: " + e); }
            }

            // The game sets the aiming view when you take a gun, not when you switch to its launcher and back.
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "EquipSubWeapon")]
            static void Switched(Weapon __instance)
            {
                var me = LocalPlayer.controller;
                if (LocalPlayer.actor != null && LocalPlayer.actor.activeWeapon == __instance && __instance.activeSubWeaponIndex >= 0) ControlHints.Used(Hint.Launcher);
                if (guns.Count > 0 && guns.ContainsKey(__instance) && me != null && LocalPlayer.actor != null && LocalPlayer.actor.activeWeapon == __instance) me.SetupWeaponFov(__instance);
            }

            // The gun and the weapon under it both report a sight setting to the same animations, and the scope's third step
            // would tilt the launcher to its third mark. Only the one in use speaks; the M26 has no marks.
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "UpdateSightModeAnimation")]
            static bool SightMode(Weapon __instance)
            {
                Fitted f; if (guns.Count == 0) return true;
                if (guns.TryGetValue(__instance, out f)) return __instance.activeSubWeaponIndex < 0 && !f.B.Gun.NoSightSteps;
                if (__instance.parentWeapon == null || !guns.TryGetValue(__instance.parentWeapon, out f) || f.Kind != GunSecond.Shotgun) return true;
                __instance.animator.SetInteger(Weapon.SIGHT_MODE_PARAMETER_HASH, 0); return false;
            }

            // The game looks once a frame whether the next shot is due and counts on from there, so a gun lost up to a frame a shot:
            // 720 a minute instead of 800, 605 at 30 pictures a second. Ours count on from when the shot was due.
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Due(float ___lastFiredTimestamp, out float __state) { __state = ___lastFiredTimestamp; }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Shot(Weapon __instance, ref float ___lastFiredTimestamp, float __state)
            {
                if (guns.Count == 0 || ___lastFiredTimestamp == __state || !guns.ContainsKey(__instance)) return;
                ___lastFiredTimestamp = Mathf.Clamp(__state + __instance.configuration.cooldown, ___lastFiredTimestamp - Mathf.Min(Time.deltaTime, 0.5f * __instance.configuration.cooldown), ___lastFiredTimestamp);      // after a stutter not two shots at once
            }

            // Three rounds a pull (BurstModel). The game sees an automatic that can't fire any more until the trigger is let go.
            static readonly System.Reflection.MethodInfo endLoop = AccessTools.Method(typeof(Weapon), "StopFireLoop");
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "UpdateSprintFlag")]
            static void WalkToAim(AiActorController __instance, bool ___isFleeing, ref bool __result) { if (__result && HasShot(__instance, ___isFleeing)) __result = false; }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "CanFire")]
            static void Limit(Weapon __instance, ref bool __result)
            {
                Fitted f; if (!__result) return; int n = BurstOf(__instance, out f); if (n > 0 && !f.Burst.May(n, Time.time, mates.ContainsKey(__instance))) __result = false;
            }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Count(Weapon __instance, bool __result)
            {
                Fitted f; if (!__result) return; int n = BurstOf(__instance, out f); if (n == 0) return;
                f.Burst.Shot(Time.time); if (f.Burst.Done(n)) endLoop.Invoke(__instance, null);      // the sound of an automatic is a loop
            }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "StopFire")]
            static void LetGo(Weapon __instance) { Fitted f; if (BurstOf(__instance, out f) > 0) f.Burst.Released(); }
            [HarmonyPostfix, HarmonyPatch(typeof(FpsActorController), "WantsToFire")]
            static void Finish(FpsActorController __instance, ref bool __result)
            {
                if (__result || guns.Count == 0 || !__instance.inputEnabled || GameManager.gameOver || LocalPlayer.controller != __instance || LocalPlayer.actor == null) return;
                var w = LocalPlayer.actor.activeWeapon; Fitted f; int n = BurstOf(w, out f);
                if (n > 0 && w.activeSubWeaponIndex < 0 && !w.reloading && w.ammo > 0 && f.Burst.Running(n, Time.time)) __result = true;
            }

            // A launcher's rocket or a crossbow's bolt falls on its way, so it leaves a little upward and comes down on the line of sight where its sights are set for. After Scopes.
            [HarmonyPrefix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Arc(Weapon __instance, ref Vector3 direction)
            {
                Fitted f; if (guns.Count == 0 || !guns.TryGetValue(__instance, out f) || f.B.Gun.Zero <= 0f || LocalPlayer.controller == null) return;
                var c = __instance.configuration.projectilePrefab.GetComponent<Projectile>().configuration;
                direction = Quaternion.AngleAxis(-GunRocket.Rise(c.speed, -Physics.gravity.y * c.gravityMultiplier, f.B.Gun.Zero), LocalPlayer.controller.fpCamera.transform.right) * direction;
            }

            // Two magazines taped together: every second reload is only a turn of the hand.
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "Reload")]
            static void Before(Weapon __instance, out bool __state)
            {
                Fitted f; __state = __instance.reloading;
                if (guns.Count == 0 || !guns.TryGetValue(__instance, out f)) return;
                int n; if (f.Drum != null && DrumLoad.Goes(__instance.spareAmmo, DrumLoad.Chambers - __instance.ammo, out n)) { __instance.configuration.reloadTime = f.Reload * DrumLoad.Seconds(n) / DrumLoad.Seconds(DrumLoad.Chambers); return; }      // a round for each one fired
                __instance.configuration.reloadTime = f.Reload * (f.B.Stats().EverySecondReload && f.Second ? 0.6f : f.B.Gun.Bolt && __instance.ammo > 0 ? BoltWork.Chambered : 1f);
            }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Reload")]
            static void After(Weapon __instance, bool __state)
            {
                Fitted f;
                if (guns.Count == 0 || __state || !__instance.reloading || !guns.TryGetValue(__instance, out f)) return;
                f.Second = !f.Second; if (f.B.Gun.Thrown) return;      // it has its own way (Launcher)
                f.Pace = f.Plain / Mathf.Max(0.3f, __instance.configuration.reloadTime);
            }
        }
    }
}
