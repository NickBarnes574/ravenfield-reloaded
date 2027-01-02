// Our own soldiers: factions, colors and swappable gear, and which model pieces a choice is made of (docs/CUSTOM_SOLDIERS.md).
// Pure rules, no Unity: tests/SoldierKitTests.cs. The running part is SoldierKit.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RavenfieldController
{
    internal enum SoldierSlot { Faction, Color, Headgear, Eyewear, Vest, Pack, Pads }

    internal class SoldierPart
    {
        public readonly string Key, Name, Text;
        public SoldierPart(string key, string name, string text) { Key = key; Name = name; Text = text; }
    }

    // Which soldiers a side wears, as kept in the config: one of ours, the game's own soldier, or another pack's skin.
    // Nick, 31 Dec 2026: the blue side is "the green guys" and the red side "the new red uniformed guys" unless someone picks others.
    internal class SideSoldiers
    {
        public string Faction, Color;                // ours, else null
        public bool Game;                            // the game's own soldier, picked on purpose
        public string Folder, Skin;      // another pack's
        public bool Ours { get { return Faction != null; } }

        public static SideSoldiers Of(string faction, string color) { return new SideSoldiers { Faction = faction, Color = color }; }
        public static SideSoldiers Default(int team) { return team == 1 ? Of("raven", "red") : Of("eagle", "olive"); }
        public string Write() { return Ours ? Faction + "," + Color : Game ? "game" : "skin|" + (Folder ?? "").Replace('|', ' ') + "|" + Skin; }
        public static SideSoldiers Read(string s, int team)
        {
            s = (s ?? "").Trim(); if (s == "game") return new SideSoldiers { Game = true };
            if (s.StartsWith("skin|"))
            {
                var p = s.Split(new[] { '|' }, 3);
                return p.Length == 3 && p[2].Length > 0 ? new SideSoldiers { Folder = p[1], Skin = p[2] } : Default(team);
            }
            var k = s.Split(',');
            return k.Length == 2 && SoldierBuild.Find(SoldierSlot.Faction, k[0]) != null && SoldierBuild.Find(SoldierSlot.Color, k[1]) != null ? Of(k[0], k[1]) : Default(team);
        }
    }

    // Winter uniforms (Nick, 2 Jan 2027, for the Arctic radar map): the player's side in white, the enemy in pale gray with helmet and trim in
    // his color, because all white he is hard to see. Gear keeps the team's color. The paints are color tables of their own in soldiers.bin.
    internal static class SoldierWinter
    {
        public static string Paints(string color, bool enemy) { return color + (enemy ? "/pale" : "/white"); }
        public static bool Enemy(int team, int playerTeam) { return playerTeam == 1 ? team == 0 : team == 1; }      // watching: the red side
    }

    // One choice per slot. Never changes: With() gives a new one.
    internal class SoldierBuild
    {
        static readonly Dictionary<SoldierSlot, SoldierPart[]> parts = new Dictionary<SoldierSlot, SoldierPart[]>
        {
            { SoldierSlot.Faction, new[] {
                new SoldierPart("eagle", "Eagle", "Regular army: combat helmet, goggles, plate vest, knee and elbow pads."),
                new SoldierPart("raven", "Raven", "Long field coats, crested steel helmets and gas masks."),
                new SoldierPart("irregulars", "Irregulars", "Light gear: caps and berets, sunglasses, a chest rig and a scarf.") } },
            { SoldierSlot.Color, new[] {
                new SoldierPart("olive", "Olive", "Olive drab."), new SoldierPart("tan", "Tan", "Desert tan."), new SoldierPart("orange", "Orange", "Soft orange."),
                new SoldierPart("red", "Red", "Soft red."), new SoldierPart("blue", "Blue", "Soft blue."), new SoldierPart("gray", "Gray", "Light gray.") } },
            { SoldierSlot.Headgear, new[] {
                new SoldierPart("pasgt", "ACH helmet", "Cloth cover, band and chin strap."),
                new SoldierPart("fast", "FAST helmet", "High cut, with rails, a headset and a counterweight."),
                new SoldierPart("steel", "Steel helmet", "Riveted, with a crest and a badge."),
                new SoldierPart("cap", "Field cap", "A soft cap with a short bill."),
                new SoldierPart("beret", "Beret", "With a badge on the side."),
                new SoldierPart("boonie", "Boonie hat", "Wide soft brim."),
                new SoldierPart("boonie+", "Boonie hat with strips", "Cloth strips break up its outline."),
                new SoldierPart("hood", "Hood", "Covers the head, leaves the face free."),
                new SoldierPart("hood+", "Hood with strips", "Cloth strips break up its outline."),
                new SoldierPart("none", "Balaclava only", "Nothing over the balaclava.") } },
            { SoldierSlot.Eyewear, new[] {
                new SoldierPart("none", "Nothing", "Only the eye slit of the balaclava."),
                new SoldierPart("visor", "Goggles", "Wide goggles with tinted glass."),
                new SoldierPart("glasses", "Sunglasses", "Light and dark."),
                new SoldierPart("lenses", "Round goggles", "Amber glass in brass and leather."),
                new SoldierPart("mask", "Gas mask", "Round goggles and two filters."),
                new SoldierPart("goggles", "Orange goggles, pushed up", "Worn on a helmet or cap."),
                new SoldierPart("fpv", "Video goggles", "The drone operator's, one dark box with four antennas."),
                new SoldierPart("headset", "Peltor headset", "Hearing protection with a microphone.") } },
            { SoldierSlot.Vest, new[] {
                new SoldierPart("plate", "Vest", "Plate vest with magazines and a handheld radio."),
                new SoldierPart("rig", "Chest rig and scarf", "Magazines on leather straps, a grenade and a scarf."),
                new SoldierPart("coat", "Field coat", "Brass buttons, high collar, leather harness and gaiters.") } },
            { SoldierSlot.Pack, new[] {
                new SoldierPart("small", "Small pack", "The rifleman's pack."),
                new SoldierPart("bedroll", "Pack with bedroll", "A small pack with a rolled blanket on top."),
                new SoldierPart("ammo", "Ammo drum", "The machine gunner's drum, box and cartridge belt."),
                new SoldierPart("drone", "Drone", "A light drone on a dark pack, and its controller."),
                new SoldierPart("ghillie", "Cloth strips", "The marksman's cape: strips over the shoulders and back."),
                new SoldierPart("medic", "Medical pack", "White cross on green, and white armbands."),
                new SoldierPart("radio", "Radio", "Green set with dials, a tall antenna and a handset."),
                new SoldierPart("rockets", "Rockets", "Three big rockets in a quiver."),
                new SoldierPart("tools", "Tools", "Black tool box, big wrench and orange cable."),
                new SoldierPart("mortar", "Mortar", "Tube, base plate and two shells."),
                new SoldierPart("demolition", "Demolition charges", "Six blocks of C4, a reel of cord and the firing device."),
                new SoldierPart("none", "Nothing", "No pack.") } },
            { SoldierSlot.Pads, new[] { new SoldierPart("none", "Nothing", "No pads."), new SoldierPart("pads", "Knee and elbow pads", "Hard pads on straps.") } },
        };
        const float BackShift = -0.026f;             // the vest is this much thicker behind than the coat and the rig: packs move in

        readonly string[] keys;
        SoldierBuild(string[] k) { keys = k; }

        public static IEnumerable<SoldierSlot> AllSlots { get { return parts.Keys; } }
        public static IEnumerable<SoldierPart> All(SoldierSlot s) { return parts[s]; }
        public static SoldierPart Find(SoldierSlot s, string key) { return parts[s].FirstOrDefault(p => p.Key == key); }
        public static string Name(SoldierSlot s, string key) { var p = Find(s, key); return p != null ? p.Name : key; }
        public static string Text(SoldierSlot s, string key) { var p = Find(s, key); return p != null ? p.Text : ""; }

        public string this[SoldierSlot s] { get { return keys[(int)s]; } }
        public string Faction { get { return keys[0]; } }
        public string Color { get { return keys[1]; } }

        // The faction's own soldier, before anyone changes a part.
        public static SoldierBuild Of(string faction, string color)
        {
            if (Find(SoldierSlot.Color, color) == null) color = "olive";
            if (faction == "raven") return new SoldierBuild(new[] { "raven", color, "steel", "mask", "coat", "small", "none" });
            if (faction == "irregulars") return new SoldierBuild(new[] { "irregulars", color, "cap", "glasses", "rig", "bedroll", "none" });
            return new SoldierBuild(new[] { "eagle", color, "pasgt", "visor", "plate", "small", "pads" });
        }

        // What can't be worn together with the rest of this build.
        public bool Fits(SoldierSlot s, string key)
        {
            if (Find(s, key) == null) return false;
            string head = this[SoldierSlot.Headgear];
            if (s == SoldierSlot.Eyewear && key == "goggles") return head == "pasgt" || head == "fast" || head == "steel" || head == "cap";
            if (s == SoldierSlot.Eyewear && key == "headset") return !head.StartsWith("hood") && head != "fast";      // that helmet has its own
            if (s == SoldierSlot.Eyewear && key == "fpv") return !head.StartsWith("boonie");        // its brim would go through them; a cap is worn backwards
            if (s == SoldierSlot.Pads && key == "pads") return this[SoldierSlot.Vest] != "coat";
            return true;
        }

        public IEnumerable<SoldierPart> Parts(SoldierSlot s) { return parts[s].Where(p => Fits(s, p.Key)); }
        public IEnumerable<SoldierSlot> Slots() { return parts.Keys.Where(s => Parts(s).Count() > 1); }

        // A new faction brings its own headgear, eyewear, vest and pads; color and pack stay. What no longer fits comes off.
        public SoldierBuild With(SoldierSlot s, string key)
        {
            if (Find(s, key) == null || this[s] == key) return this;
            string[] k;
            if (s == SoldierSlot.Faction)
            {
                k = (string[])Of(key, Color).keys.Clone();
                string pack = this[SoldierSlot.Pack];
                if (pack != Of(Faction, Color)[SoldierSlot.Pack]) k[(int)SoldierSlot.Pack] = pack;      // one you picked, not the faction's
            }
            else
            {
                if (!Fits(s, key)) return this;
                k = (string[])keys.Clone(); k[(int)s] = key;
            }
            return Tidy(k);
        }

        static SoldierBuild Tidy(string[] k)
        {
            var b = new SoldierBuild(k);
            foreach (var s in new[] { SoldierSlot.Eyewear, SoldierSlot.Pads }) if (!b.Fits(s, b[s])) k[(int)s] = "none";
            return b;
        }

        // The same soldier in another team's faction and color, wearing his own parts.
        public SoldierBuild InTeam(string faction, string color)
        {
            var k = (string[])keys.Clone();
            if (Find(SoldierSlot.Faction, faction) != null) k[0] = faction;
            if (Find(SoldierSlot.Color, color) != null) k[1] = color;
            return new SoldierBuild(k);
        }

        public string Write() { return string.Join(",", keys); }
        public override string ToString() { return Write(); }

        // Anything unknown falls back to the faction's own part, so an old or hand-edited setting never breaks.
        public static SoldierBuild Read(string text)
        {
            var t = (text ?? "").Split(',').Select(x => x.Trim()).ToArray();
            var k = (string[])Of(t[0], t.Length > 1 ? t[1] : "").keys.Clone();
            for (int i = 2; i < k.Length && i < t.Length; i++) if (Find((SoldierSlot)i, t[i]) != null) k[i] = t[i];
            return Tidy(k);
        }

        // ---------- roles ----------
        // The gear of a job. False: that job keeps the older add-on gear (RoleGear), over a soldier without a pack.
        public static bool Covers(GearRole r)
        {
            switch (r) { case GearRole.Observer: case GearRole.Crew: case GearRole.Pilot: case GearRole.Handler: return false; default: return true; }
        }

        public static SoldierBuild For(string faction, string color, GearRole r)
        {
            var b = Of(faction, color); bool raven = b.Faction == "raven", light = b.Faction == "irregulars";
            string head = b[SoldierSlot.Headgear], eyes = b[SoldierSlot.Eyewear], pack = b[SoldierSlot.Pack];
            if (head == "pasgt" && (r == GearRole.Gunner || r == GearRole.DroneOperator || r == GearRole.Support || r == GearRole.Radio || r == GearRole.AntiTank || r == GearRole.Demolition)) head = "fast";
            switch (r)
            {
                case GearRole.Gunner: pack = "ammo"; if (light) head = "beret"; break;
                case GearRole.DroneOperator: pack = "drone"; eyes = "fpv"; break;
                case GearRole.Marksman: pack = "ghillie"; head = raven ? "hood+" : "boonie+"; eyes = raven ? "lenses" : "none"; break;
                case GearRole.Support: pack = "medic"; break;
                case GearRole.Radio: pack = "radio"; if (light) head = "boonie"; if (light) eyes = "headset"; break;
                case GearRole.AntiTank: pack = "rockets"; if (light) head = "beret"; break;
                case GearRole.Engineer: pack = "tools"; eyes = "goggles"; break;
                case GearRole.Mortarman: pack = "mortar"; if (light) head = "boonie"; break;
                case GearRole.Crew: case GearRole.Pilot: pack = head = eyes = "none"; break;         // they bring their own helmets
                case GearRole.Observer: case GearRole.Handler: pack = "none"; break;
                case GearRole.Demolition: pack = "demolition"; break;
            }
            var k = (string[])b.keys.Clone();
            k[(int)SoldierSlot.Headgear] = head; k[(int)SoldierSlot.Eyewear] = eyes; k[(int)SoldierSlot.Pack] = pack;
            return Tidy(k);
        }

        public SoldierBuild NoPack() { return With(SoldierSlot.Pack, "none"); }

        // ---------- pieces of the model file ----------
        // name -> how far back it moves (the pack lies against the vest).
        public List<KeyValuePair<string, float>> Pieces()
        {
            string head = this[SoldierSlot.Headgear], eyes = this[SoldierSlot.Eyewear], vest = this[SoldierSlot.Vest], pack = this[SoldierSlot.Pack];
            var l = new List<string> { "body", "v:" + vest };
            if (vest != "coat") l.Add("cargo");
            if (this[SoldierSlot.Pads] == "pads") l.Add("pads");
            if (head != "none") { l.Add("h:" + head.TrimEnd('+') + (head == "cap" && eyes == "fpv" ? "@fpv" : "")); if (head.EndsWith("+")) l.Add("h:" + head.TrimEnd('+') + "+strips"); }
            if (eyes == "goggles") l.Add("e:goggles@" + head); else if (eyes != "none") l.Add("e:" + eyes);
            if (pack != "none" && pack != "ghillie") l.Add("p:" + pack);
            switch (pack)
            {
                case "bedroll": l.Add("p:small"); break;
                case "ammo": case "radio": l.Add("p:" + pack + "!" + vest); break;
                case "medic": l.Add("p:medic#"); if (vest == "plate") l.Add("p:medic!plate"); break;
                case "drone": case "tools": case "mortar": case "ghillie": case "demolition": l.Add("p:" + pack + "#"); break;
            }
            return l.Select(n => new KeyValuePair<string, float>(n, n[0] == 'p' && n[1] == ':' && n.IndexOf('!') < 0 && n.IndexOf('#') < 0 && vest != "plate" ? BackShift : 0f)).ToList();
        }

        // Level of detail: 0 near, 1 middle, 2 far, 3 distant. Size on screen counts, so a scope brings the detail back and a picture of
        // 1080 lines keeps it half as far again as one of 720. The gap keeps a soldier from flickering between two levels.
        public const int Levels = 4;
        static readonly float[] LevelEnds = { 8f, 16f, 45f };                        // meters at 720 lines and 60 degrees: a soldier of 140, 70 and 25 pixels
        const float LevelGap = 1.2f;
        public static int Level(float metres, float fovDegrees, int lines, int was)
        {
            double seen = metres * Math.Tan(Math.Max(1f, fovDegrees) * Math.PI / 360.0) / Math.Tan(30 * Math.PI / 180.0) * 720.0 / Math.Max(720, Math.Min(1080, lines));
            int l = 0; while (l < LevelEnds.Length && seen >= LevelEnds[l] * (was >= 0 && was <= l ? LevelGap : 1f)) l++;
            return l;
        }
    }

    internal class SoldierPiece { public int Count; public float[] Pos; public sbyte[] Normal; public byte[] Color, Shade, Bone, Weight; public ushort[] Tris; }

    // assets/soldiers/soldiers.bin, written by docs/soldiers/source-2/export6.py from our own models. Space: the game's soldier mesh (z up, facing -y).
    internal class SoldierModelFile
    {
        public int Paints, Shades;                                                                       // paints per color, each from its darkest to its lightest shade; a vertex holds a paint and a shade between 0 and 255
        public readonly Dictionary<string, byte[]> Colors = new Dictionary<string, byte[]>();            // color -> rgb, shade by shade
        public readonly float[][] Pose = new float[19][];                                                // the preview pose: 3 x 4 per bone
        public readonly float[] Gun = new float[6];                                                      // where it holds a gun, and which way it points
        public readonly Dictionary<string, SoldierPiece[]> Pieces = new Dictionary<string, SoldierPiece[]>();     // near, middle, far, distant

        public static SoldierModelFile Read(byte[] data)
        {
            var g = new SoldierModelFile();
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (new string(r.ReadChars(4)) != "RFSK" || r.ReadUInt16() != 3) throw new InvalidDataException("not a soldier model");
                g.Paints = r.ReadUInt16(); g.Shades = r.ReadUInt16(); int colors = r.ReadUInt16();
                for (int i = 0; i < colors; i++) { var n = new string(r.ReadChars(r.ReadByte())); g.Colors[n] = r.ReadBytes(g.Paints * g.Shades * 3); }
                for (int b = 0; b < 19; b++) { g.Pose[b] = new float[12]; for (int i = 0; i < 12; i++) g.Pose[b][i] = r.ReadSingle(); }
                for (int i = 0; i < 6; i++) g.Gun[i] = r.ReadSingle();
                int pieces = r.ReadUInt16();
                for (int k = 0; k < pieces; k++)
                {
                    var name = new string(r.ReadChars(r.ReadByte())); var levels = new SoldierPiece[SoldierBuild.Levels];
                    for (int l = 0; l < SoldierBuild.Levels; l++)
                    {
                        int n = r.ReadUInt16(), t = r.ReadInt32();
                        var p = levels[l] = new SoldierPiece { Count = n, Pos = new float[n * 3], Normal = new sbyte[n * 3], Color = new byte[n], Shade = new byte[n], Bone = new byte[n * 4], Weight = new byte[n * 4], Tris = new ushort[t] };
                        for (int i = 0; i < n; i++)
                        {
                            for (int c = 0; c < 3; c++) p.Pos[i * 3 + c] = r.ReadSingle();
                            for (int c = 0; c < 3; c++) p.Normal[i * 3 + c] = r.ReadSByte();
                            p.Color[i] = r.ReadByte(); p.Shade[i] = r.ReadByte();
                            for (int c = 0; c < 4; c++) p.Bone[i * 4 + c] = r.ReadByte();
                            for (int c = 0; c < 4; c++) p.Weight[i * 4 + c] = r.ReadByte();
                        }
                        for (int i = 0; i < t; i++) p.Tris[i] = r.ReadUInt16();
                    }
                    g.Pieces[name] = levels;
                }
            }
            return g;
        }
    }
}
