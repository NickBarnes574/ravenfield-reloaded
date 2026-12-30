// The player's own low-poly guns with parts to choose (Nick, 29 Dec 2026, after Metal Gear Solid 5 and the Bacon Loadout
// Editor). First gun: the game's M4, the PATRIOT. Guns, parts and numbers: GunKitModel.cs (tested); models: assets/weapons,
// one file per gun and attachments.bin with everything that fits a rail or a muzzle thread, on any gun.
//
// The game's rifle stays underneath: its hands, animations, sounds and scripts do the work, only its meshes are taken off
// and ours hung on the same moving pieces (body, magazine, charging handle, launcher tube). So reloading works as before.
//   - Aiming: the game's aim pose fits its own sight. Ours sit at other heights, so the whole gun moves by the difference.
//   - Dot and ring: the game's own trick, a picture far ahead that only shows through a pane of glass.
//   - Scopes: the game's way too, a black mask with a hole that replaces the gun while you look through it.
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
        const float ScopeAhead = 0.4f, ScopeHole = 0.19f, ScopeFar = 3f;        // the mask, as far away as the game's; farther when zoomed in

        // Poses of the game's rifle body, from its animations: aiming, and aiming its launcher over the first mark.
        static readonly Vector3 AimPose = new Vector3(0f, -0.0753f, 0.2192f), LauncherPose = new Vector3(0.039f, -0.0725f, 0.1853f);
        const float LauncherTilt = 1.3f;                         // degrees between the two
        static readonly Vector3 ShellRest = new Vector3(0f, -0.2367f, -0.0424f);    // the loaded shell on the body in those animations
        const int ShotRounds = 5, ShotSpare = 25;                // the M26: a five round magazine and five more

        class Fitted
        {
            public GunSecond Kind; public Weapon Alt; public float AltAim; public bool AltMoved; public Transform Tube, Shell, Moving; public Vector3 TubeRest, MovingRest; public Renderer[] ShellLooks; public Transform AltScope, UpOutside, DownOutside;
            public Weapon W; public GunBuild B; public Transform Body; public Vector3 Shift; public float Aim, Reload, Plain, Pace = 1f;
            public GameObject Muzzle, MuzzleOutside, Up, Down; public bool Second, Prone; public Light Torch; public Renderer Dot; public bool Quiet; public Transform Scope;
        }

        static ConfigEntry<bool> on;
        static readonly Dictionary<string, ConfigEntry<string>> saved = new Dictionary<string, ConfigEntry<string>>();
        static ConfigEntry<KeyCode> torchKey;
        static readonly Dictionary<string, GunModelFile> models = new Dictionary<string, GunModelFile>();
        static bool failed, torchOn = true; static GunSpec swapped; static Entry chosen;
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
        static readonly Dictionary<Weapon, Fitted> guns = new Dictionary<Weapon, Fitted>(), mates = new Dictionary<Weapon, Fitted>();      // yours, your squadmates'
        static Material dotReticle, black, amber, spot;
        static Mesh disc;
        static readonly FieldInfo altSights = AccessTools.Field(typeof(Weapon), "hasAlternateSightModes"), smoothSights = AccessTools.Field(typeof(Weapon), "notifySmoothSightMode");

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Game", "CustomGuns", true, "The PATRIOT is our own low-poly M4 and the SIGNAL DMR our own M21, with parts you choose. Off = the game's rifles. Applies the next time you get the gun.");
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
        // Which of our guns stands in for this one of the game (null = none).
        public static GunSpec SpecOf(Entry e)
        {
            if (!On || e == null || e.prefab == null || !Official(e)) return null;
            foreach (var g in GunSpec.All) if (g.Prefab == e.prefab.name) return g;
            return null;
        }
        // The name in the lists: our guns go by their own.
        public static string Called(string name)
        {
            if (On && WeaponManager.instance != null) foreach (var g in GunSpec.All) { var e = Of(g.Prefab); if (e != null && e.name == name) return g.Name; }
            return name;
        }
        public static bool Fits(Entry e) { return SpecOf(e) != null; }
        static Entry Of(string prefab) { return WeaponManager.instance.allWeapons.FirstOrDefault(e => e != null && e.prefab != null && e.prefab.name == prefab && Official(e)); }

        public static bool Dressed(Weapon w) { return w != null && (guns.ContainsKey(w) || mates.ContainsKey(w)); }
        // The build has a silencer of its own, whatever the squad's switch says.
        public static bool OwnSilencer(Weapon w) { Fitted f; return w != null && (guns.TryGetValue(w, out f) || mates.TryGetValue(w, out f)) && f.B.Stats().Quiet; }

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

        const int TexW = 512, TexH = 256, Strip = 8, Cell = 12;         // the paint picture: a strip of plain colors, the camouflage above it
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

        // The colors of a paint for the customize screen, darkest use first.
        public static Color[] Colors(string id, GunBuild b)
        {
            if (id != "own") return Colors(id);
            var g = Model(Shared); var rgb = g.Rgb[g.Colors[b[GunSlot.Stock] == "walnut" ? "wood" : "olive"]]; return new Color[] { new Color32(rgb[0], rgb[1], rgb[2], 255) };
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
            string mag = b[GunSlot.Magazine]; var c = MagazineOf(id) ?? new uint[] { mag == "30" || mag == "dual" ? 0x5E4F3Cu : 0x26282Cu };
            return new[] { Theme.Hex((int)c[0]) };
        }

        static readonly string[] MagazinePaint = { "metal", "poly", "tan2" };
        // magazine: id is "own", a magazine color, or a paint of the gun; it covers the tan of the EPM too.
        static Material Paint(GunSpec gun, string id, bool magazine)
        {
            Material m;
            string key = magazine ? "magazine " + id : gun.Id + " " + id; var painted = magazine ? MagazinePaint : gun.Painted;
            if (paints.TryGetValue(key, out m) && m != null) return m;
            var c = PaintOf(id); var g = Model(Shared);      // every model file has the same colors
            bool camo = IsCamo(id);
            if (magazine) { var one = MagazineOf(id); if (one != null) c = one; else if (id == "own") c = null; }
            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { name = "Reloaded gun " + id, wrapMode = TextureWrapMode.Clamp, filterMode = camo ? FilterMode.Bilinear : FilterMode.Point };
            var px = new Color[TexW * TexH];
            foreach (var kv in g.Colors)
            {
                var rgb = g.Rgb[kv.Value]; Color plain = new Color32(rgb[0], rgb[1], rgb[2], 255);
                if (c != null && !camo && Array.IndexOf(painted, kv.Key) >= 0) plain = Theme.Hex((int)c[kv.Key == "poly" && c.Length > 1 ? 1 : 0]);
                for (int e = 0; e < 2; e++)
                {
                    var k = plain; if (e == 1) for (int i = 0; i < 3; i++) k[i] = Mathf.Min(1f, k[i] * 1.22f + .03f);   // worn edges
                    for (int x = 0; x < Cell; x++) for (int y = 0; y < Strip; y++) px[y * TexW + (kv.Value * 2 + e) * Cell + x] = k;
                }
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

        // A piece from the gun's own model or the shared attachments. at: where it goes, so a camouflage runs on across the parts.
        static Mesh Piece(GunSpec gun, GunPlace at, bool camo)
        {
            var g = Model(gun.Model); string name = at.Name, file = gun.Model; if (!g.Pieces.ContainsKey(name)) { g = Model(Shared); file = Shared; }
            string key = file + "/" + name + (camo ? "+" + gun.Id + at.Y.ToString("0.000") + "," + at.Z.ToString("0.000") : ""); Mesh m;
            if (meshes.TryGetValue(key, out m) && m != null) return m;
            var p = g.Pieces[name]; var painted = (name.StartsWith("mag_") ? MagazinePaint : gun.Painted).Select(x => g.Colors[x]).ToArray();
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

        static GameObject Hang(string piece, GunBuild b, Transform on, int layer) { return Hang(new GunPlace { Name = piece }, b, on, layer); }
        static GameObject Hang(GunPlace at, GunBuild b, Transform on, int layer)
        {
            string paint = b[GunSlot.Paint]; bool magazine = at.Name.StartsWith("mag_");
            if (magazine && b[GunSlot.MagazineColor] != "gun") paint = b[GunSlot.MagazineColor];
            var go = new GameObject("Reloaded " + at.Name) { layer = layer };
            go.transform.SetParent(on, false); go.transform.localPosition = new Vector3(at.X, at.Y, at.Z); go.transform.localRotation = Quaternion.Euler(0f, 0f, at.Turn);
            go.AddComponent<MeshFilter>().sharedMesh = Piece(b.Gun, at, IsCamo(paint));
            go.AddComponent<MeshRenderer>().sharedMaterial = Paint(b.Gun, paint, magazine);
            return go;
        }
        static GunPlace MuzzlePlace(GunBuild b, string id) { return new GunPlace { Name = "muzzle_" + id, Z = b.Part(GunSlot.Barrel).Length }; }

        // A whole gun without a rifle of the game under it, for pictures and the loadout screen.
        public static GameObject Show(GunBuild b, Transform parent, int layer, bool prone = true)
        {
            var root = new GameObject("Reloaded gun").transform; root.SetParent(parent, false); root.gameObject.layer = layer;
            foreach (var p in b.Pieces(prone)) Hang(p, b, root, layer);
            Hang("handle", b, root, layer); Hang("mag_" + b[GunSlot.Magazine], b, root, layer);
            if (b.Launcher) Hang(b.SecondPlace("moving_"), b, root, layer);
            Hang(MuzzlePlace(b, b[GunSlot.Muzzle]), b, root, layer);
            return root.gameObject;
        }

        static float pictureFailed = -99f;
        public static Sprite Picture(Entry e0)
        {
            if (Time.unscaledTime - pictureFailed < 10f) return null;
            try { return GunStage.Picture(BuildOf(e0)); } catch (Exception e) { pictureFailed = Time.unscaledTime; Plugin.Log.LogWarning("[Guns] picture: " + e.Message); return null; }
        }

        // ================================================================ dressing the game's rifle
        static Transform Child(Transform t, string name) { foreach (Transform c in t) if (c.name == name) return c; return null; }

        // How the M4 lies in a hand of the game's soldiers, for a soldier on a stage (SquadStage).
        internal static Entry HandGun { get { return Of("AR-15"); } }
        internal static Vector3 InHandSeat { get { return Seat(GunSpec.M4); } }
        internal static Quaternion InHandTurn { get { return SeatTurn; } }

        static Vector3 Seat(GunSpec g) { return new Vector3(0f, g.SeatY, g.SeatZ); }
        static Transform Holder(GunSpec g, Transform on, Vector3 rest, int layer)
        {
            var h = new GameObject("Reloaded parts") { layer = layer }.transform;
            h.SetParent(on, false); h.localPosition = Seat(g) - rest; h.localRotation = SeatTurn;
            return h;
        }

        static void Bare(Transform body, params string[] keep)
        {
            foreach (var f in body.GetComponentsInChildren<MeshFilter>(true)) if (!keep.Contains(f.name)) f.sharedMesh = null;    // the renderers stay: the game switches them on and off
        }

        static void Dress(Weapon w, Entry e, Actor a, GunBuild b)
        {
            var gun = b.Gun; int layer = w.gameObject.layer;
            var body = Child(w.transform, gun.Carrier); var original = Child(e.prefab.transform, gun.Carrier);
            if (body == null || original == null) throw new Exception("no body on " + e.prefab.name);
            Func<string, Vector3> rest = n => { var t = Child(original, n); return t != null ? t.localPosition : Vector3.zero; };
            var f = new Fitted { W = w, B = b, Body = body, Quiet = b.Stats().Quiet, Plain = w.configuration.reloadTime };      // how long its animation takes
            if (gun.Borrows) Sounds(w, chosen, gun);
            Own(w, b);
            var hold = Holder(gun, body, Vector3.zero, layer);
            if (b.Second == GunSecond.Shotgun) Bare(body, "Sight", "Sight Glass"); else Bare(body, "Sight", "Sight Glass", "Grenade Shell", "Grenade Round", "Launcher Sight", "Launcher Sight Base");

            foreach (var p in b.Pieces(false)) { var g = Hang(p, b, hold, layer); if (p.Name == "under_bipodup") f.Up = g; }
            if (f.Up != null) { f.Down = Hang(b.Pieces(true).First(p => p.Name == "under_bipod"), b, hold, layer); f.Down.SetActive(false); }
            var mag = Child(body, gun.Magazine); if (mag != null) Hang("mag_" + b[GunSlot.Magazine], b, Holder(gun, mag, rest(gun.Magazine), layer), layer);
            var pull = Child(body, gun.Pull); if (pull != null) Hang("handle", b, Holder(gun, pull, rest(gun.Pull), layer), layer);
            if (b.Launcher) Second(f, e, original, hold, layer);

            // The end of the barrel: our part, and the point the game fires from.
            f.Muzzle = Hang(MuzzlePlace(b, b[GunSlot.Muzzle]), b, hold, layer);
            var point = w.configuration.muzzles != null && w.configuration.muzzles.Length > 0 ? w.configuration.muzzles[0] : null;
            if (point != null && point.IsChildOf(body)) point.position = hold.TransformPoint(new Vector3(0f, 0f, b.Reach));

            Sight(f, body, layer);
            Numbers(f);
            Extras(f, hold);
            Copy(f, e, a);
            guns[w] = f;
            w.FindRenderers(false); if (f.AltScope != null) HideForAlt(f);                                                  // so hiding, showing and the scope know our pieces
            Plugin.Log.LogInfo("[Guns] " + e.name + ": " + b + ", " + hold.GetComponentsInChildren<MeshFilter>(true).Sum(x => x.sharedMesh != null ? x.sharedMesh.triangles.Length / 3 : 0) + " triangles on the body");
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
        // Its sound. Returns what it is, for the log.
        static string Sound(Weapon w, Weapon from, string name)
        {
            var c = w.configuration;
            calm.SetValue(w, c.followupMaxSpreadHip / Mathf.Max(0.01f, c.followupSpreadDissipateTime));      // the game works this out once, before us
            var mine = w.GetComponent<AudioSource>(); var theirs = from.GetComponent<AudioSource>();
            if (mine != null && theirs != null) { mine.clip = theirs.clip; mine.volume = theirs.volume; mine.pitch = theirs.pitch; volume.SetValue(w, theirs.volume); }
            w.audioMode = from.audioMode; w.fireClips = from.fireClips; w.fireSoundDelay = from.fireSoundDelay; w.reflectionSound = from.reflectionSound; w.reflectionVolume = from.reflectionVolume;
            w.playerFireSound = null; var bank = from.playerFireSound;
            if (bank != null && bank.transform != from.transform && bank.GetComponentInChildren<Weapon>(true) == null)
            {
                var copy = UnityEngine.Object.Instantiate(bank.gameObject, w.transform); copy.name = name; copy.SetActive(true);
                w.playerFireSound = copy.GetComponent<SoundBank>(); GameManager.SetOutputAudioMixer(w.playerFireSound.audioSource, AudioMixer.FirstPerson);
            }
            return (mine != null && mine.clip != null ? mine.clip.name : "none") + (bank != null ? " + bank" : "");
        }
        // A gun on borrowed hands sounds like the game's gun it stands in for, and its round looks like that one's.
        static void Sounds(Weapon w, Entry real, GunSpec gun)
        {
            var from = real.prefab.GetComponent<Weapon>(); var c = w.configuration; var s = from.configuration;
            Shot(c, s); c.loud = s.loud; c.forceAutoReload = s.forceAutoReload; c.autoReloadDelay = s.autoReloadDelay; c.aimSensitivityMultiplier = s.aimSensitivityMultiplier; c.applyHeat = false;
            string clip = Sound(w, from, "Reloaded " + gun.Name + " sound");
            Plugin.Log.LogInfo("[Guns] " + gun.Name + ": sound of " + from.name + " (" + clip + ")");
        }

        // The gun's own numbers instead of the game's (GunSpec.Shots); the parts change them afterwards (Numbers).
        static void Own(Weapon w, GunBuild b)
        {
            var g = b.Gun.Shots; var c = w.configuration; if (g == null) return;
            c.projectilePrefab = Round(b, c.projectilePrefab); w.OnProjectilePrefabChanged(); c.projectilesPerShot = 1; w.displayName = b.Gun.Name;
            c.auto = g.Auto; c.cooldown = 60f / g.Rpm; c.effectiveRange = g.Reach; c.ammo = w.ammo = g.Rounds; c.spareAmmo = w.spareAmmo = g.Spare; c.resupplyNumber = g.Resupply; c.reloadTime = g.Reload; c.unholsterTime = g.Raise;
            c.kickback = g.Kick; c.randomKick = g.KickRandom; c.snapMagnitude = g.Snap; c.snapDuration = g.SnapTime; c.snapFrequency = g.SnapSpeed; c.rattleMagnitude = 0f;
            c.spread = g.Spread; c.followupSpreadGain = g.Gain; c.followupMaxSpreadHip = g.MaxHip; c.followupMaxSpreadAim = g.MaxAim; c.followupSpreadStayTime = g.Stay; c.followupSpreadDissipateTime = g.Calm;
            c.kickbackProneMultiplier = 0.6f; c.spreadProneMultiplier = 1f; c.followupSpreadProneMultiplier = 0.5f; c.snapProneMultiplier = 0.5f;
            calm.SetValue(w, g.MaxHip / Mathf.Max(0.01f, g.Calm));      // the game works this out once, before us
            var p = c.projectilePrefab.GetComponent<Projectile>().configuration;
            Plugin.Log.LogInfo("[Guns] " + b.Gun.Name + ": own numbers, " + p.damage + " damage, " + p.speed + " m/s, " + Mathf.RoundToInt(60f / c.cooldown) + " rpm, " + (c.auto ? "full auto" : "semi-auto") + ", " + c.ammo + "/" + c.spareAmmo + " rounds, reload " + c.reloadTime + " s");
        }

        // The gun's own round: a copy of the game's, so no other gun's shots change. Kept, one for each speed.
        static readonly Dictionary<string, GameObject> rounds = new Dictionary<string, GameObject>(); static Transform store;
        static GameObject Round(GunBuild b, GameObject from)
        {
            var g = b.Gun.Shots; float speed = g.Speed * b.Stats().Speed; string key = b.Gun.Id + " " + speed + " " + from.GetInstanceID(); GameObject go;
            if (rounds.TryGetValue(key, out go) && go != null) return go;
            if (store == null) { var s = new GameObject("Reloaded rounds"); s.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(s); store = s.transform; }      // off, so the copy itself never flies
            go = UnityEngine.Object.Instantiate(from, store); go.name = from.name + " (" + b.Gun.Name + ")";
            var c = go.GetComponent<Projectile>().configuration;
            c.damage = g.Damage; c.balanceDamage = g.Balance; c.impactForce = g.Push; c.speed = speed; c.dropoffEnd = g.Far; c.lifetime = 6f;
            c.damageDropOff = new AnimationCurve(Straight(0f, 1f, 0f, 0f), Straight(g.Full / g.Far, 1f, 0f, (g.Least - 1f) / (1f - g.Full / g.Far)), Straight(1f, g.Least, (g.Least - 1f) / (1f - g.Full / g.Far), 0f));
            return rounds[key] = go;
        }
        static Keyframe Straight(float x, float y, float before, float after) { return new Keyframe(x, y, before, after); }

        // The M26 shoots like the game's own shotgun: its pellets, spread, kick and sound.
        static void Shotgun(Weapon w)
        {
            var all = WeaponManager.instance.allWeapons.Where(e => e != null && e.prefab != null && Official(e)).Select(e => e.prefab.GetComponent<Weapon>()).Where(x => x != null && x.configuration != null && x.configuration.projectilesPerShot >= 5 && x.configuration.projectilePrefab != null).ToList();
            var from = all.FirstOrDefault(x => x.name.IndexOf("shotgun", StringComparison.OrdinalIgnoreCase) >= 0 || x.name.IndexOf("eagle", StringComparison.OrdinalIgnoreCase) >= 0) ?? all.FirstOrDefault();
            if (from == null) throw new Exception("no shotgun in the game to take the M26's shots from");
            var c = w.configuration; var s = from.configuration;
            Shot(c, s); w.OnProjectilePrefabChanged(); c.auto = false; c.cooldown = Mathf.Max(0.6f, s.cooldown);     // the bolt is worked by hand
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
            var masks = f.AltScope.GetComponentsInChildren<Renderer>(true); all.RemoveAll(r => masks.Contains(r)); hidden.SetValue(f.Alt, new List<Renderer>(all));
        }

        // A squadmate's gun (SquadPlan): only what others see of it, and its numbers. No second weapon under the barrel, the game's soldiers can't use one.
        static void DressMate(Weapon w, GunBuild build)
        {
            var b = build.Copy(); if (b.Second != GunSecond.None) b.Fit(GunSlot.Under, GunKitModel.None); var held = w.thirdPersonTransform; if (held == null) return;
            foreach (var x in mates.Keys.Where(x => x == null).ToList()) mates.Remove(x);
            Bare(held); Own(w, b); var made = Show(b, held, held.gameObject.layer, false).transform; made.localPosition = Seat(b.Gun); made.localRotation = SeatTurn;
            var f = new Fitted { W = w, B = b, Body = held, Quiet = b.Stats().Quiet }; var end = Child(made, "Reloaded " + MuzzlePlace(b, b[GunSlot.Muzzle]).Name); f.MuzzleOutside = end != null ? end.gameObject : null; if (end == null) return;
            var m = w.configuration.muzzles; if (m != null && m.Length > 0 && m[0] != null && m[0].IsChildOf(held)) m[0].position = made.TransformPoint(new Vector3(0f, 0f, b.Reach));
            Numbers(f); mates[w] = f; w.FindRenderers(true);
            Plugin.Log.LogInfo("[Guns] " + (w.user != null ? w.user.name : "a squadmate") + ": " + b);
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
            var made = Show(b, held, held.gameObject.layer, false).transform; made.localPosition = Seat(b.Gun); made.localRotation = SeatTurn;
            f.UpOutside = Child(made, "Reloaded under_bipodup"); var end = Child(made, "Reloaded " + MuzzlePlace(b, b[GunSlot.Muzzle]).Name); f.MuzzleOutside = end != null ? end.gameObject : null;
            if (f.UpOutside != null) { f.DownOutside = Hang(b.Pieces(true).First(p => p.Name == "under_bipod"), b, made, held.gameObject.layer).transform; f.DownOutside.gameObject.SetActive(false); }
            var ours = made.GetComponentsInChildren<Renderer>(true);
            foreach (var r in ours) { r.shadowCastingMode = alive.shadowCastingMode; r.enabled = alive.enabled; }
            a.weaponImposterRenderers[w] = copy.Concat(ours).ToArray();
        }

        // ================================================================ sights
        static void Sight(Fitted f, Transform body, int layer)
        {
            var p = f.B.Part(GunSlot.Sight); var c = f.W.configuration; var g = f.B.Gun;
            var picture = Child(body, "Sight"); var glass = Child(body, "Sight Glass");
            bool see = p.Id == "holo" || p.Id == "reddot";
            f.Shift = new Vector3(0f, -g.BoreAtAim - f.B.Line, 0f);
            if (picture != null && glass != null)
            {
                if (!see) { picture.GetComponent<MeshFilter>().sharedMesh = null; glass.GetComponent<MeshFilter>().sharedMesh = null; }
                else
                {
                    picture.localPosition = new Vector3(0f, picture.localPosition.y, g.SeatZ + f.B.Line);
                    glass.localPosition = new Vector3(0f, g.SeatY - g.SightAt + p.Back + (p.Id == "holo" ? -0.015f : 0.030f), g.SeatZ + f.B.Line);
                    glass.localScale = p.Id == "holo" ? new Vector3(0.0325f, 0.030f, 0.02f) : new Vector3(0.0286f, 0.0286f, 0.02f);
                    if (p.Id == "reddot")
                    {
                        glass.GetComponent<MeshFilter>().sharedMesh = Disc();
                        var r = picture.GetComponent<MeshRenderer>();
                        if (dotReticle == null) dotReticle = new Material(r.sharedMaterial) { name = "Reloaded red dot", mainTexture = DotPicture() };
                        r.sharedMaterial = dotReticle;
                    }
                }
            }
            // Zoom, and the steps of the variable scope as the game's sight modes (Next/Previous scope).
            // The launcher keeps the game's own view, or its ladder sight runs off the screen under a scope's zoom.
            if (f.Alt != null) { f.Alt.useParentWeaponSightModes = false; f.Alt.configuration.aimFov = f.Kind == GunSecond.Shotgun ? M.Fov(p.Zoom[0]) : c.aimFov; }
            c.aimFov = M.Fov(p.Zoom[0]);
            bool steps = p.Zoom.Length > 1;
            c.sightModes = steps ? p.Zoom.Select(z => new Weapon.SightMode { overrideFov = true, fov = M.Fov(z), name = M.ZoomText(new[] { z }) }).ToArray() : new Weapon.SightMode[0];
            altSights.SetValue(f.W, steps); smoothSights.SetValue(f.W, false);          // the game's second mode tilts the gun, ours don't
            if (p.Scope) { f.Scope = Mask(f, p.Id, layer); c.scopeAimObject = f.Scope.gameObject; }
            if (f.Kind != GunSecond.Shotgun || f.Alt == null) return;
            f.Alt.configuration.sightModes = new Weapon.SightMode[0]; altSights.SetValue(f.Alt, false); smoothSights.SetValue(f.Alt, false);       // no distance marks
            if (p.Scope)
            {
                var back = Quaternion.Inverse(AltTurn); f.AltScope = Mask(f, p.Id, layer); f.Alt.configuration.scopeAimObject = f.AltScope.gameObject;
                f.AltScope.localPosition = back * (new Vector3(0f, 0f, ScopeAhead) - AltShift(f)); f.AltScope.localRotation = back;
            }
        }

        static Mesh Disc()
        {
            if (disc != null) return disc;
            const int N = 20; var v = new Vector3[N + 1]; var t = new int[N * 3];
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N; v[i + 1] = new Vector3(Mathf.Cos(a) * .5f, Mathf.Sin(a) * .5f, 0f); t[i * 3] = 0; t[i * 3 + 1] = (i + 1) % N + 1; t[i * 3 + 2] = i + 1; }
            disc = new Mesh { name = "Reloaded lens", vertices = v, uv = v.Select(p => new Vector2(p.x + .5f, p.y + .5f)).ToArray(), triangles = t };
            disc.RecalculateNormals(); disc.RecalculateBounds(); return disc;
        }

        static Texture2D DotPicture()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Reloaded red dot", wrapMode = TextureWrapMode.Clamp }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f)), k = Mathf.Clamp01(6.5f - d) + 0.18f * Mathf.Clamp01(1f - d / 22f);
                Color lit = Theme.Hex(0xFF140D) * k; lit.a = k; px[y * N + x] = lit;     // the light of the dot itself
            }
            t.SetPixels(px); t.Apply(true, true); return t;
        }

        // The view through a scope: black all around a round hole, thin black lines, one amber mark.
        static Transform Mask(Fitted f, string id, int layer)
        {
            if (black == null)
            {
                black = new Material(Shader.Find("Sprites/Default")) { name = "Reloaded scope", color = Color.black };      // the sniper's own scope material needs its picture, without one it draws nothing
                amber = new Material(Shader.Find("Sprites/Default")) { name = "Reloaded scope mark", color = Theme.Hex(0xE23A1E) };      // lit scope mark, part of the world
            }
            var root = new GameObject("Reloaded scope") { layer = layer }; root.transform.SetParent(f.W.transform, false);
            root.transform.localPosition = new Vector3(0f, 0f, ScopeAhead) - f.Shift;
            var v = new List<Vector3>(); var t = new List<int>(); const int N = 72; float R = ScopeHole;
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); int k = v.Count, q = (i + 1) % N * 2;
                v.Add(d * R); v.Add(d * 1.6f); t.AddRange(new[] { k, q, k + 1, k + 1, q, q + 1 });
            }
            Action<float, float, float, float> line = (x0, x1, y0, y1) => { int k = v.Count; v.Add(new Vector3(x0, y0, 0)); v.Add(new Vector3(x0, y1, 0)); v.Add(new Vector3(x1, y1, 0)); v.Add(new Vector3(x1, y0, 0)); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); };
            float w = R * 0.0035f;
            if (id == "combat")
            {
                line(-R, -R * .23f, -w, w); line(R * .23f, R, -w, w); line(-w, w, -R, -R * .2f);
                for (int i = 0; i < 4; i++) { float half = R * (.105f - .02f * i), y = -R * (.2f + .145f * i); line(-half, half, y - w, y + w); }
            }
            else
            {
                float thick = R * .012f;
                line(-R, -R * .5f, -thick, thick); line(R * .5f, R, -thick, thick); line(-thick, thick, -R, -R * .5f);
                line(-R * .5f, -R * .03f, -w, w); line(R * .03f, R * .5f, -w, w); line(-w, w, -R * .5f, -R * .03f); line(-w, w, R * .03f, R * .4f);
                for (int i = 1; i < 5; i++) { float at = R * .1f * i, h = R * .018f; line(at - w, at + w, -h, h); line(-at - w, -at + w, -h, h); line(-h, h, -at - w, -at + w); }
            }
            Plate("mask", v, t, black, root.transform, layer);
            v = new List<Vector3>(); t = new List<int>();
            if (id == "combat")
                foreach (float s in new[] { -1f, 1f }) { int k = v.Count; float h = R * .085f, x = s * R * .038f, th = R * .013f; v.Add(new Vector3(0, 0, 0)); v.Add(new Vector3(x, -h, 0)); v.Add(new Vector3(x - s * th, -h, 0)); v.Add(new Vector3(0, -th * 2.4f, 0)); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 1, k, k + 2, k + 3, k, k + 3, k + 2 }); }
            else line(-R * .008f, R * .008f, -R * .008f, R * .008f);
            Plate("mark", v, t, amber, root.transform, layer).transform.localPosition = new Vector3(0f, 0f, -0.002f);
            root.SetActive(false);
            return root.transform;
        }

        static GameObject Plate(string name, List<Vector3> v, List<int> t, Material m, Transform on, int layer)
        {
            var go = new GameObject(name) { layer = layer }; go.transform.SetParent(on, false);
            var mesh = new Mesh { name = "Reloaded scope " + name }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.colors = v.Select(x => Color.white).ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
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
        public static bool HasTorch { get { var f = InHand; return f != null && f.Torch != null; } }
        public static bool TorchOn { get { return torchOn; } }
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
            if (HasTorch) ToggleTorch(); else if (HasLaser) ToggleLaser(); else Toast.Show("No light or laser on this gun");
        }

        // ================================================================ every frame (Plugin.LateUpdate, after the animations)
        public static void Tick()
        {
            if (guns.Count == 0) return;
            if (guns.Keys.Any(w => w == null)) foreach (var w in guns.Keys.Where(w => w == null).ToList()) { Drop(guns[w]); guns.Remove(w); }
            var held = InHand; var main = LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera : null;
            foreach (var f in guns.Values)
            {
                var w = f.W; bool mine = f == held && w.GetActiveSubWeapon().unholstered && !w.isHidden;      // with the second weapon out the game calls the rifle itself put away
                bool aim = mine && w.aiming && !w.reloading && w.GetActiveSubWeapon() == w;
                f.Aim = Mathf.MoveTowards(f.Aim, aim ? 1f : 0f, Time.deltaTime / AimSeconds);
                bool altAim = f.Kind == GunSecond.Shotgun && mine && f.Alt != null && f.Alt.aiming && !f.Alt.reloading && w.GetActiveSubWeapon() == f.Alt;
                f.AltAim = Mathf.MoveTowards(f.AltAim, altAim ? 1f : 0f, Time.deltaTime / AimSeconds);
                float turnTo = Mathf.SmoothStep(0f, 1f, f.AltAim);
                w.transform.localPosition = f.Shift * Mathf.SmoothStep(0f, 1f, f.Aim) + (turnTo > 0f ? AltShift(f) * turnTo : Vector3.zero);
                if (turnTo > 0f || f.AltMoved) { w.transform.localRotation = Quaternion.Slerp(Quaternion.identity, AltTurn, turnTo); f.AltMoved = turnTo > 0f; }
                Load(f);
                if (w.animator != null && w.gameObject.activeInHierarchy) w.animator.speed = w.reloading && w.GetActiveSubWeapon() == w ? f.Pace : 1f;

                // The hole fills the same part of the screen at every zoom: the eye sees less of the world, so the mask shrinks with it.
                foreach (var scope in new[] { f.Scope, f.AltScope })
                {
                    if (scope == null || !scope.gameObject.activeInHierarchy || LocalPlayer.controller == null || LocalPlayer.controller.fpViewModelCamera == null) continue;
                    // Zoomed in it moves away instead of shrinking: a line a tenth of a millimetre wide is lost to rounding far from the middle of the map (9x, 0.85.20.176).
                    var eye = LocalPlayer.controller.fpViewModelCamera; float tan = Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    float ahead = Mathf.Clamp(ScopeAhead * 0.5f / tan, ScopeAhead, Mathf.Max(ScopeAhead, Mathf.Min(ScopeFar, eye.farClipPlane * 0.8f))), k = ahead * tan * 0.92f / ScopeHole;
                    if (scope == f.Scope) scope.localPosition = new Vector3(0f, 0f, ahead) - f.Shift; else scope.localPosition = Quaternion.Inverse(AltTurn) * (new Vector3(0f, 0f, ahead) - AltShift(f));
                    scope.localScale = new Vector3(k, k, 1f);
                }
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

        static void Laser(Fitted f, bool lit, Camera main)
        {
            RaycastHit hit; bool show = false;
            if (lit && main != null && Physics.Raycast(main.transform.position + main.transform.forward * 0.6f, main.transform.forward, out hit, 250f, ~(1 << 18 | 1 << 2), QueryTriggerInteraction.Ignore))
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
        }

        // The silencer switch: our own silencer at the end of the barrel instead of the general tube, and a built-on one gives way
        // to what the plain gun has there.
        public static void Quiet(Weapon w, bool quiet)
        {
            Fitted f; if (!guns.TryGetValue(w, out f) && !mates.TryGetValue(w, out f) || f.Quiet == quiet) return;
            f.Quiet = quiet; string id = quiet == f.B.Stats().Quiet ? f.B[GunSlot.Muzzle] : quiet ? f.B.Gun.QuietMuzzle : new GunBuild(f.B.Gun)[GunSlot.Muzzle];
            var mesh = Piece(f.B.Gun, MuzzlePlace(f.B, id), IsCamo(f.B[GunSlot.Paint]));
            foreach (var x in new[] { f.Muzzle, f.MuzzleOutside }) if (x != null) x.GetComponent<MeshFilter>().sharedMesh = mesh;
            var m = w.configuration.muzzles; float reach = f.B.Part(GunSlot.Barrel).Length + GunKitModel.Find(GunSlot.Muzzle, id).Length;
            if (m != null && m.Length > 0 && m[0].IsChildOf(f.Body)) m[0].position = (f.Muzzle ?? f.MuzzleOutside).transform.parent.TransformPoint(new Vector3(0f, 0f, reach));
        }

        // ================================================================ game hooks
        public static class Patches
        {
            // With a launcher fitted you get the game's rifle that has one, and a gun on borrowed hands the rifle it borrows them from.
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Take(Actor __instance, ref Entry entry)
            {
                swapped = null;
                chosen = null;
                try
                {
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
                if (guns.TryGetValue(__instance, out f)) return __instance.activeSubWeaponIndex < 0;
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

            // Two magazines taped together: every second reload is only a turn of the hand.
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "Reload")]
            static void Before(Weapon __instance, out bool __state)
            {
                Fitted f; __state = __instance.reloading;
                if (guns.Count == 0 || !guns.TryGetValue(__instance, out f)) return;
                __instance.configuration.reloadTime = f.Reload * (f.B.Stats().EverySecondReload && f.Second ? 0.6f : 1f);
            }
            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Reload")]
            static void After(Weapon __instance, bool __state)
            {
                Fitted f;
                if (guns.Count == 0 || __state || !__instance.reloading || !guns.TryGetValue(__instance, out f)) return;
                f.Pace = f.Plain / Mathf.Max(0.3f, __instance.configuration.reloadTime); f.Second = !f.Second;
            }
        }
    }
}
