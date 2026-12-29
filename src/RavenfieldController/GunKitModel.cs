// Guns you build yourself (Nick, 29 Dec 2026: "start with a base gun and then add attachments"): the parts, what each one
// changes, what fits together, and how a build is written down. Pure and tested (tests/GunKitTests.cs); drawing and game
// hooks are in GunKit.cs, the screen in GunScreen.cs. The strengths are our own choices, meant to be tuned.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal enum GunSlot { Sight, Muzzle, Barrel, Under, Side, Magazine, Stock, Paint, MagazineColor }

    internal class GunPart
    {
        public GunSlot Slot; public string Id, Name, Text;
        public float Recoil = 1f, Hip = 1f, Aim = 1f, Reload = 1f, Prone = 1f;    // times the gun's own
        public float Raise;                                                        // seconds added
        public int Rounds;                                                         // 0 = as the gun has
        public float[] Zoom;                                                       // sights: one or more steps
        public float Line;                                                         // sights: height of the line of sight over the bore, metres
        public bool Scope;                                                         // sights: you look through a tube, the gun is hidden
        public float Length;                                                       // barrels and muzzle parts, metres
        public bool Quiet;
        public string Short { get { return Slot == GunSlot.Sight ? GunKitModel.ZoomText(Zoom) : ""; } }
    }

    internal struct GunStats
    {
        public float Recoil, Hip, Aim, Reload, Prone, Raise; public int Rounds; public float[] Zoom; public bool Quiet, EverySecondReload;
    }

    internal static class GunKitModel
    {
        public const string None = "none";
        public static readonly string[] SlotNames = { "Sight", "Muzzle", "Barrel", "Under the barrel", "Side rail", "Magazine", "Stock", "Paint", "Magazine color" };
        public static readonly GunSlot[] PartSlots = { GunSlot.Sight, GunSlot.Muzzle, GunSlot.Barrel, GunSlot.Under, GunSlot.Side, GunSlot.Magazine, GunSlot.Stock };

        // The first of each slot is what the plain gun carries.
        public static readonly GunPart[] Parts =
        {
            new GunPart { Slot = GunSlot.Sight, Id = "holo", Name = "EXPS3 holographic sight", Zoom = new[] { 2f }, Line = 0.071f, Text = "A wide window with a ring and a dot. Quick to find your target." },
            new GunPart { Slot = GunSlot.Sight, Id = "reddot", Name = "M68 CCO red dot", Zoom = new[] { 2f }, Line = 0.070f, Raise = -0.05f, Text = "One small dot in a short tube. A little lighter." },
            new GunPart { Slot = GunSlot.Sight, Id = "irons", Name = "Folding iron sights", Zoom = new[] { 1.5f }, Line = 0.064f, Raise = -0.1f, Text = "A small folding rear sight. The lightest, with a clear view around it." },
            new GunPart { Slot = GunSlot.Sight, Id = "carry", Name = "Carry handle sight", Zoom = new[] { 1.5f }, Line = 0.064f, Raise = -0.05f, Text = "The classic carry handle with its own rear sight." },
            new GunPart { Slot = GunSlot.Sight, Id = "combat", Name = "ACOG 4×32 scope", Zoom = new[] { 4f }, Line = 0.068f, Scope = true, Raise = 0.1f, Text = "The RCO: fixed four times zoom for medium and long range. Slower to use up close." },
            new GunPart { Slot = GunSlot.Sight, Id = "scope", Name = "Variable scope", Zoom = new[] { 1.5f, 3f, 6f }, Line = 0.071f, Scope = true, Raise = 0.2f, Text = "Three zoom steps, up to six times. The heaviest sight." },

            new GunPart { Slot = GunSlot.Muzzle, Id = "hider", Name = "Flash hider", Length = 0.042f, Text = "The standard muzzle." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "silencer", Name = "Silencer", Length = 0.161f, Quiet = true, Raise = 0.05f, Text = "Your shots don't give you away. Bullets hit less hard past 40 meters." },
            new GunPart { Slot = GunSlot.Muzzle, Id = "brake", Name = "Muzzle brake", Length = 0.057f, Recoil = 0.8f, Text = "Pushes the gas sideways, so the gun kicks less." },

            new GunPart { Slot = GunSlot.Barrel, Id = "carbine", Name = "Standard barrel", Length = 0.368f, Text = "The middle ground, with the classic front sight." },
            new GunPart { Slot = GunSlot.Barrel, Id = "short", Name = "Short barrel", Length = 0.262f, Raise = -0.15f, Aim = 1.25f, Hip = 0.9f, Text = "Quick to raise indoors. Less accurate far away." },
            new GunPart { Slot = GunSlot.Barrel, Id = "long", Name = "Long barrel", Length = 0.457f, Raise = 0.15f, Aim = 0.7f, Hip = 1.1f, Text = "A long rail and a heavy barrel for accurate shots." },

            new GunPart { Slot = GunSlot.Under, Id = None, Name = "Nothing", Text = "Leave the rail free." },
            new GunPart { Slot = GunSlot.Under, Id = "vgrip", Name = "Vertical grip", Recoil = 0.85f, Text = "A firm hold that tames the recoil." },
            new GunPart { Slot = GunSlot.Under, Id = "agrip", Name = "Angled grip", Raise = -0.1f, Hip = 0.95f, Text = "Quicker to raise and swing around." },
            new GunPart { Slot = GunSlot.Under, Id = "bipod", Name = "Bipod", Prone = 0.35f, Raise = 0.1f, Text = "Folds out when you lie down. Very steady there." },
            new GunPart { Slot = GunSlot.Under, Id = "launcher", Name = "Grenade launcher", Raise = 0.2f, Text = "Switch to it as a second fire mode. Needs the standard barrel." },

            new GunPart { Slot = GunSlot.Side, Id = None, Name = "Nothing", Text = "Leave the rail free." },
            new GunPart { Slot = GunSlot.Side, Id = "laser", Name = "Laser", Hip = 0.65f, Text = "A red dot shows where you aim. Tighter shots from the hip." },
            new GunPart { Slot = GunSlot.Side, Id = "light", Name = "Flashlight", Text = "Lights up night maps and tunnels." },

            new GunPart { Slot = GunSlot.Magazine, Id = "30", Name = "EPM, 30 rounds", Text = "The Army's tan aluminum magazine." },
            new GunPart { Slot = GunSlot.Magazine, Id = "p30", Name = "PMAG, 30 rounds", Text = "Ribbed polymer with a window. Works the same." },
            new GunPart { Slot = GunSlot.Magazine, Id = "20", Name = "20 rounds", Rounds = 20, Reload = 0.85f, Raise = -0.05f, Text = "Short and light, quick to change." },
            new GunPart { Slot = GunSlot.Magazine, Id = "dual", Name = "Two taped together", Raise = 0.05f, Text = "Every second reload is much faster." },
            new GunPart { Slot = GunSlot.Magazine, Id = "drum", Name = "PMAG D-60, 60 rounds", Rounds = 60, Reload = 1.4f, Raise = 0.2f, Text = "Fire for longer. Heavy, and slow to change." },

            new GunPart { Slot = GunSlot.Stock, Id = "light", Name = "M4 stock", Text = "The standard sliding stock." },
            new GunPart { Slot = GunSlot.Stock, Id = "wide", Name = "Padded stock", Recoil = 0.85f, Raise = 0.05f, Text = "Sits firmly in the shoulder, so the gun kicks less." },
            new GunPart { Slot = GunSlot.Stock, Id = "precision", Name = "Marksman stock", Recoil = 0.75f, Aim = 0.85f, Raise = 0.15f, Text = "A raised cheek rest. The steadiest and the slowest." },

            new GunPart { Slot = GunSlot.Paint, Id = "black", Name = "Black" }, new GunPart { Slot = GunSlot.Paint, Id = "gray", Name = "Gray" },
            new GunPart { Slot = GunSlot.Paint, Id = "tan", Name = "Tan" }, new GunPart { Slot = GunSlot.Paint, Id = "olive", Name = "Olive" },
            new GunPart { Slot = GunSlot.Paint, Id = "woodland", Name = "Woodland" }, new GunPart { Slot = GunSlot.Paint, Id = "desert", Name = "Desert" },
            new GunPart { Slot = GunSlot.Paint, Id = "snow", Name = "Snow" }, new GunPart { Slot = GunSlot.Paint, Id = "night", Name = "Night" }, new GunPart { Slot = GunSlot.Paint, Id = "rust", Name = "Rust" },

            // Magazines have a color of their own (Nick, 29 Dec 2026), after the ones real magazines come in.
            new GunPart { Slot = GunSlot.MagazineColor, Id = "own", Name = "As it comes", Text = "The color this magazine is made in." },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "gun", Name = "Same as the gun", Text = "Painted together with the gun, camouflage too." },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "black", Name = "Black" }, new GunPart { Slot = GunSlot.MagazineColor, Id = "gray", Name = "Gray" },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "earth", Name = "Dark earth" }, new GunPart { Slot = GunSlot.MagazineColor, Id = "sand", Name = "Sand" },
            new GunPart { Slot = GunSlot.MagazineColor, Id = "olive", Name = "Olive" },
        };

        public static List<GunPart> For(GunSlot s) { return Parts.Where(p => p.Slot == s).ToList(); }
        public static GunPart Find(GunSlot s, string id) { return Parts.FirstOrDefault(p => p.Slot == s && p.Id == id); }

        public static string ZoomText(float[] z)
        {
            if (z == null || z.Length == 0) return "";
            Func<float, string> t = v => v.ToString("0.0", CultureInfo.InvariantCulture) + "×";
            return z.Length == 1 ? t(z[0]) : t(z[0]) + " to " + t(z[z.Length - 1]);
        }

        // Builds that come with the mod, on the Saved builds page before your own.
        public static readonly KeyValuePair<string, string>[] Ready =
        {
            Pair("Standard", "holo,hider,carbine,none,none,30,light,black,own"),
            Pair("Patrol", "carry,hider,carbine,none,none,30,light,black,own"),
            Pair("Raider", "reddot,silencer,short,vgrip,laser,p30,light,olive,earth"),
            Pair("Grenadier", "combat,brake,carbine,launcher,light,30,wide,tan,own"),
            Pair("Marksman", "scope,silencer,long,bipod,none,20,precision,woodland,gun"),
        };
        static KeyValuePair<string, string> Pair(string name, string parts) { return new KeyValuePair<string, string>(name, parts); }
        public const int MaxSaved = 20;

        // Your own builds, one per line: name, a tab, the parts. Broken lines are skipped, broken parts become standard ones.
        public static List<KeyValuePair<string, string>> ReadSaved(string text)
        {
            var l = new List<KeyValuePair<string, string>>();
            foreach (var line in (text ?? "").Split('\n'))
            {
                int i = line.IndexOf('\t'); if (i <= 0) continue;
                string name = line.Substring(0, i).Trim(); if (name.Length == 0 || l.Count >= MaxSaved) continue;
                l.Add(new KeyValuePair<string, string>(name, GunBuild.Parse(line.Substring(i + 1).Trim()).ToString()));
            }
            return l;
        }
        public static string WriteSaved(IEnumerable<KeyValuePair<string, string>> l) { return string.Concat(l.Select(k => k.Key.Replace('\t', ' ').Replace('\n', ' ') + "\t" + k.Value + "\n").ToArray()); }
        // "Build 1", "Build 2"...: the first that is free.
        public static string FreeName(IEnumerable<KeyValuePair<string, string>> l) { var used = new HashSet<string>(l.Select(k => k.Key)); int n = 1; while (used.Contains("Build " + n)) n++; return "Build " + n; }

        // One line on the build: only what differs from the standard gun.
        public static string Describe(GunBuild b)
        {
            var plain = new GunBuild(); var l = PartSlots.Where(s => b[s] != plain[s]).Select(s => b.Part(s).Name).ToList();
            return l.Count == 0 ? "The standard parts" : string.Join(", ", l.ToArray());
        }

        // Aiming angle for a zoom, as the equipment list reads it the other way round (60 / aimFov).
        public static float Fov(float zoom) { return 60f / Math.Max(0.5f, zoom); }

        // Patches of a camouflage, for a point on the gun's side (metres): three colors in low-poly fields.
        public static int Camo(float z, float y, float cell = 0.052f)
        {
            float gx = z / cell, gy = y / cell; int cx = (int)Math.Floor(gx), cy = (int)Math.Floor(gy);
            float best = 1e9f; int pick = 0;
            for (int i = cx - 1; i <= cx + 1; i++) for (int j = cy - 1; j <= cy + 1; j++)
            {
                uint h = Hash(i, j);
                float px = i + (h & 1023) / 1023f, py = j + (h >> 10 & 1023) / 1023f, d = (px - gx) * (px - gx) + (py - gy) * (py - gy);
                if (d < best) { best = d; pick = (int)((h >> 20) % 3); }
            }
            return pick;
        }
        static uint Hash(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ h >> 13) * 1274126177; return h ^ h >> 16; } }
    }

    // What sits on one gun. Never holds a combination that doesn't fit.
    internal class GunBuild
    {
        readonly string[] ids = new string[9];
        public GunBuild() { for (int i = 0; i < ids.Length; i++) ids[i] = GunKitModel.For((GunSlot)i)[0].Id; }

        public string this[GunSlot s] { get { return ids[(int)s]; } }
        public GunPart Part(GunSlot s) { return GunKitModel.Find(s, ids[(int)s]); }
        public bool Launcher { get { return this[GunSlot.Under] == "launcher"; } }

        // Fits a part. What stands in its way makes room: the launcher only goes under the standard barrel.
        public bool Fit(GunSlot s, string id)
        {
            if (GunKitModel.Find(s, id) == null) return false;
            ids[(int)s] = id;
            if (s == GunSlot.Under && id == "launcher") ids[(int)GunSlot.Barrel] = "carbine";
            if (s == GunSlot.Barrel && id != "carbine" && Launcher) ids[(int)GunSlot.Under] = GunKitModel.None;
            return true;
        }

        // What else fitting it would change, in words ("" = nothing).
        public string Also(GunSlot s, string id)
        {
            var b = Copy(); b.Fit(s, id);
            for (int i = 0; i < ids.Length; i++)
                if (i != (int)s && b.ids[i] != ids[i]) return i == (int)GunSlot.Barrel ? "Also fits the standard barrel" : "Takes the grenade launcher off";
            return "";
        }

        public GunBuild Copy() { return Parse(ToString()); }
        public override string ToString() { return string.Join(",", ids); }
        public static GunBuild Parse(string s)
        {
            var b = new GunBuild(); var a = (s ?? "").Split(',');
            for (int i = 0; i < a.Length && i < b.ids.Length; i++) b.Fit((GunSlot)i, a[i].Trim());
            return b;
        }

        public GunStats Stats()
        {
            var t = new GunStats { Recoil = 1f, Hip = 1f, Aim = 1f, Reload = 1f, Prone = 1f };
            foreach (var s in GunKitModel.PartSlots)
            {
                var p = Part(s);
                t.Recoil *= p.Recoil; t.Hip *= p.Hip; t.Aim *= p.Aim; t.Reload *= p.Reload; t.Prone *= p.Prone; t.Raise += p.Raise; t.Quiet |= p.Quiet;
                if (p.Rounds > 0) t.Rounds = p.Rounds;
                if (p.Zoom != null) t.Zoom = p.Zoom;
                t.EverySecondReload |= p.Id == "dual";
            }
            return t;
        }
        // From the bore's start at the receiver to the last bit of metal, metres.
        public float Reach { get { return Part(GunSlot.Barrel).Length + Part(GunSlot.Muzzle).Length; } }

        // The pieces of the model file this build is made of (muzzle parts sit at the end of the barrel, magazines and the
        // launcher's tube move by themselves). prone: the bipod is folded out.
        public List<string> Pieces(bool prone)
        {
            var l = new List<string> { "body", "grip", "barrel_" + this[GunSlot.Barrel], "sight_" + this[GunSlot.Sight], "stock_" + this[GunSlot.Stock] };
            string rail = this[GunSlot.Barrel] == "long" ? ".s" : ".q", under = this[GunSlot.Under], side = this[GunSlot.Side], sight = this[GunSlot.Sight];
            if (rail == ".s" && (sight == "irons" || sight == "carry")) l.Add("front_iron");
            if (Launcher) l.Add("under_launcher");
            else if (under != GunKitModel.None) l.Add("under_" + under + (under == "bipod" && !prone ? "up" : "") + rail);
            if (side != GunKitModel.None) l.Add("side_" + side + rail);
            return l;
        }
    }

    // One button for everything a gun can shoot (Nick, 29 Dec 2026: no way on the controller to reach the launcher):
    // full auto, semi-auto, then each second weapon on it, and back to the start.
    internal static class FireModeModel
    {
        public enum Step { None, Semi, Auto, NextWeapon }
        // weapon: -1 = the gun itself, else the second weapon in use. canAuto: the gun came as an automatic.
        public static Step Next(int weapon, int weapons, bool canAuto, bool auto)
        {
            if (weapon < 0 && canAuto && auto) return Step.Semi;
            if (weapons > 0) return Step.NextWeapon;
            return canAuto ? Step.Auto : Step.None;
        }
    }
}
