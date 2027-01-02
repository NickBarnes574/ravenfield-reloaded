// The parts of our own vehicles that you choose in the vehicle workbench (Nick, 2 Jan 2027: "a vehicle edit screen like the weapon edit screen, where we can swap out vehicles weapons, covered vs uncovered trucks, attachments for
// vehicles and such, modifications and things like roof racks"). Which there are, what each changes, which go together, and what a vehicle with them is. No Unity in here (tests/VehicleKitTests.cs). The Humvee and the LMTV first.
// On the vehicle: OwnVehicleKits.cs. The screens: VehicleListScreen.cs, VehicleBenchScreen.cs. Models: assets/weapons/<id>_kit.bin. Recipe for the next vehicle: docs/VEHICLES.md.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum KitSlot { Roof, Cover, Sides, Front, Rack, Load, Back, Lights, Electronics, Snorkel, Bed, Ring, CabRack, Sidecar, Exhaust, Bags, Launcher, Paint }

    // One choice for a place. Kmh: what it does to the top speed; Pull: to how hard the engine pulls, as a share. A gun: the MountSpec's id.
    internal sealed class KitPart
    {
        public readonly string Id, Name, Short, Text; public float Kmh, Pull = 1f; public string Gun;
        public KitPart(string id, string name, string brief, string text) { Id = id; Name = name; Short = brief; Text = text; }
    }

    // The places of one vehicle and what goes there, the standard part first.
    internal sealed class VehicleKit
    {
        public string Id, Kind, Text, File, Word = "car"; public readonly List<KeyValuePair<KitSlot, KitPart[]>> Slots = new List<KeyValuePair<KitSlot, KitPart[]>>();
        public KitPart[] Parts(KitSlot s) { foreach (var k in Slots) if (k.Key == s) return k.Value; return new KitPart[0]; }
        public bool Has(KitSlot s) { return Parts(s).Length > 0; }
        VehicleKit Add(KitSlot s, params KitPart[] p) { Slots.Add(new KeyValuePair<KitSlot, KitPart[]>(s, p)); return this; }

        public static string SlotName(KitSlot s)
        {
            switch (s)
            {
                case KitSlot.Roof: return "Roof weapon"; case KitSlot.Cover: return "Gunner cover"; case KitSlot.Load: return "On the rack"; case KitSlot.Bed: return "Cargo bed"; case KitSlot.Ring: return "Cab gun"; case KitSlot.CabRack: return "Cab roof"; case KitSlot.Launcher: return "Spare rocket";
                default: return s.ToString();
            }
        }

        static KitPart P(string id, string name, string brief, string text, float kmh = 0f, float pull = 1f, string gun = null) { return new KitPart(id, name, brief, text) { Kmh = kmh, Pull = pull, Gun = gun }; }
        static KitPart[] Paints() { return new[] { P("olive", "Olive", "", ""), P("tan", "Tan", "", ""), P("woodland", "Woodland", "", ""), P("winter", "Winter white", "", "") }; }

        static VehicleKit Humvee()
        {
            return new VehicleKit { Id = "humvee", Kind = "Light vehicle", File = "humvee_kit", Text = "Fast car for five with a gun on the roof." }
                .Add(KitSlot.Roof, P("m2", "M2 Browning", ".50 machine gun, good against cars", "Goes through car doors and thin walls, and reaches farthest.", gun: "m2"),
                    P("mk19", "Mk 19", "40 mm grenades, good against groups", "Six grenades a second. Aim above far targets: they fall quickly.", -1f, gun: "mk19"),
                    P("m240b", "M240B", "Light machine gun, 200 rounds", "Fires longer without a break than the others. Stopped by anything thicker than a car door.", 1f, gun: "m240b"),
                    P("tow", "TOW", "Guided missile, good against tanks", "Keep the sight on the target until the missile hits. One shot, then a reload.", -4f, gun: "tow"),
                    P("none", "No weapon", "Closed hatch, room for a roof rack", "The hatch is shut and nobody stands on the roof.", 3f))
                .Add(KitSlot.Cover, P("plates", "Steel plates", "Stop rifles from ahead", "Steel around the gunner, with two windows to look through."), P("open", "No plates", "Lighter, the gunner stands open", "Nothing between the gunner and the enemy.", 2f))
                .Add(KitSlot.Sides, P("doors", "Steel doors", "Stop rifles", "Stop rifle rounds and blasts outside. A .50 goes through."), P("open", "No doors", "Lighter, everyone sits open", "Everyone can shoot to the sides, and everyone can be hit.", 2f), P("cage", "Rocket cage", "Breaks up many rockets", "Steel slats around the doors. Six of ten rockets break on them and do little. Bullets pass between the slats.", -4f, .97f))
                .Add(KitSlot.Front, P("bumper", "Plain bumper", "", "The bumper it comes with."), P("guard", "Brush guard and winch", "Half the damage in a crash", "Steel tubes before the lamps and the grille.", -2f, .98f))
                .Add(KitSlot.Rack, P("none", "Nothing", "", "No rack."), P("rear", "Rear rack", "Over the back of the car", "Holds ammunition or medicine for the squad. Fits with every gun.", -2f, .985f), P("roof", "Roof rack", "Over the whole roof", "Holds ammunition or medicine for the squad. Only fits without a gun on the roof.", -2f, .985f))
                .Add(KitSlot.Load, P("none", "Nothing", "Only the crew’s bags", "Nothing for the squad."), P("ammo", "Ammunition", "Refills the squad", "While the car stands, your side takes ammunition from it, up to 6 m away.", -2f, .97f), P("medic", "Medicine", "Heals the squad", "While the car stands, your side is healed beside it, up to 6 m away.", -1f, .985f))
                .Add(KitSlot.Back, P("none", "Nothing", "", "Nothing on the back."), P("spare", "Spare wheel", "First wheel back on in 8 s", "The first wheel you lose is back on after 8 seconds instead of 20.", -1f, .99f))
                .Add(KitSlot.Lights, P("none", "None", "", "Only its own lamps."), P("bar", "Light bar", "Lights the way at night", "A wide beam ahead on dark maps. Enemies notice you sooner there."))
                .Add(KitSlot.Electronics, P("none", "None", "", "No electronics."), P("jammer", "Drone jammer", "Enemy drones stay away", "Enemy drones don’t attack anything within 40 m of the car.", -1f, .985f))
                .Add(KitSlot.Snorkel, P("none", "None", "", "The engine breathes at the hood."), P("snorkel", "Snorkel", "Drives through deeper water", "The engine keeps air in water up to the windows."))
                .Add(KitSlot.Paint, Paints());
        }
        static VehicleKit Lmtv()
        {
            return new VehicleKit { Id = "lmtv", Kind = "Truck", Word = "truck", File = "lmtv_kit", Text = "Truck for twelve. Slow, and its metal stops little." }
                .Add(KitSlot.Bed, P("canvas", "Canvas cover", "Hides ten soldiers, stops no bullets", "Enemies can’t see who sits in the back."), P("open", "Open bed", "Ten soldiers can shoot out", "No roof, and nothing to hide behind."),
                    P("supplies", "Supplies", "Ammunition and medicine, no benches", "While the truck stands, your side takes ammunition and medicine from it, up to 10 m away.", -6f, .9f),
                    P("gun", "Gun truck", "Steel walls and two .50 guns", "Two M2 on posts, one to each side. Four soldiers still sit between them.", -12f, .85f))
                .Add(KitSlot.Ring, P("none", "None", "Plain roof", "No gun on the cab."), P("m2", "M2 Browning", ".50 machine gun over the cab", "A ring in the roof. Its gunner takes the front passenger’s place.", 0f, 1f, "m2"), P("mk19", "Mk 19", "40 mm grenades over the cab", "A ring in the roof. Its gunner takes the front passenger’s place.", -1f, 1f, "mk19"))
                .Add(KitSlot.Front, P("bumper", "Plain bumper", "", "The bumper it comes with."), P("guard", "Brush guard", "Half the damage in a crash", "Steel tubes before the lamps and the grille.", -1f, .985f))
                .Add(KitSlot.CabRack, P("none", "Nothing", "", "No rack."), P("rack", "Cab rack, ammunition", "Refills the squad", "While the truck stands, your side takes ammunition from it, up to 6 m away. Half as wide beside a gun.", -1f, .985f))
                .Add(KitSlot.Lights, P("none", "None", "", "Only its own lamps."), P("bar", "Light bar", "Lights the way at night", "A wide beam ahead on dark maps. Enemies notice you sooner there."))
                .Add(KitSlot.Electronics, P("none", "None", "", "No electronics."), P("jammer", "Drone jammer", "Enemy drones stay away", "Enemy drones don’t attack anything within 40 m of the truck.", -1f, .99f))
                .Add(KitSlot.Paint, Paints());
        }
        // The motorcycle. Its kit's sidecar hangs on the right, the launcher on the left.
        static VehicleKit DirtBike()
        {
            return new VehicleKit { Id = "dirtbike", Kind = "Motorcycle", Word = "motorcycle", File = "dirtbike_kit", Text = "Fast motorcycle for two. You lean it into the turns with the right stick." }
                .Add(KitSlot.Sidecar, P("none", "No sidecar", "Two wheels, leans into turns", "You lean it yourself, and you can fall."),
                    P("gun", "Sidecar with M240B", "A gunner beside you", "Three wheels: it stays upright, drives like a car and never falls. The gunner turns 50 degrees each way.", -25f, .8f, "m240b"),
                    P("stretcher", "Sidecar with stretcher", "Heals the squad", "Three wheels: it stays upright, drives like a car and never falls. While it stands, your side is healed beside it, up to 6 m away.", -20f, .85f))
                .Add(KitSlot.Rack, P("none", "Passenger seat", "Somebody rides behind you", "Your passenger can shoot while you ride."), P("ammo", "Rack with ammunition", "Refills the squad, no passenger", "While it stands, your side takes ammunition from it, up to 6 m away. It takes the passenger’s place.", -2f, .97f))
                .Add(KitSlot.Exhaust, P("standard", "Standard exhaust", "", "The one it comes with."), P("quiet", "Quiet exhaust", "Enemies notice you later", "In Spec Ops, enemies who don’t know about you notice you from half as far while you ride.", -3f, .95f))
                .Add(KitSlot.Front, P("none", "No guards", "", "Nothing before your hands and the engine."), P("guard", "Hand guards and crash bars", "Half the damage in a fall", "A fall or a crash costs you and the bike half as much.", -2f, .985f))
                .Add(KitSlot.Bags, P("none", "Nothing", "", "No bags."), P("tools", "Bags with tools", "First wheel back on in 8 s", "The first wheel you lose is back on after 8 seconds instead of 20.", -1f, .985f))
                .Add(KitSlot.Launcher, P("none", "Nothing", "", "No rocket."), P("at4", "AT4 on the left side", "One more rocket", "While it stands, the first soldier beside it who has fired a rocket takes this one.", -1f, .985f))
                .Add(KitSlot.Paint, Paints());
        }
        // Nick, 2 Jan 2027, about the Sno-Cat: "let's also have different color skins as well". Only its paint to choose until it gets parts.
        static VehicleKit Snocat()
        {
            return new VehicleKit { Id = "snocat", Kind = "Snow vehicle", Word = "Sno-Cat", Text = "Four tracks for deep snow. Seats seven, with a gun on the roof." }
                .Add(KitSlot.Paint, P("white", "Winter white", "", ""), P("snow", "Snow camouflage", "", ""), P("drab", "Olive", "", ""), P("woodland", "Woodland", "", ""), P("orange", "Rescue orange", "", ""), P("gray", "Gray", "", ""));
        }
        public bool OnlyPaint { get { return Slots.Count == 1 && Slots[0].Key == KitSlot.Paint; } }
        static VehicleKit[] all; public static VehicleKit[] All { get { return all ?? (all = new[] { Humvee(), Lmtv(), DirtBike(), Snocat() }); } }
        public static VehicleKit Of(string id) { foreach (var k in All) if (k.Id == id) return k; return null; }

        // Ready made ones, for SAVED BUILDS.
        static readonly string[][] ready =
        {
            new[] { "Standard", "humvee" }, new[] { "Standard", "lmtv" }, new[] { "Standard", "dirtbike" }, new[] { "Standard", "snocat" },
            new[] { "Patrol", "humvee:front=guard;rack=rear;load=ammo;lights=bar;electronics=jammer" }, new[] { "Scout", "humvee:roof=none;sides=open;rack=roof;load=ammo;snorkel=snorkel" },
            new[] { "Tank hunter", "humvee:roof=tow;cover=open;sides=cage;back=spare" }, new[] { "Support", "humvee:roof=mk19;rack=rear;load=medic;back=spare" },
            new[] { "Open transport", "lmtv:bed=open;front=guard;cabrack=rack" }, new[] { "Supply truck", "lmtv:bed=supplies;ring=mk19" }, new[] { "Gun truck", "lmtv:bed=gun;ring=m2;front=guard" },
            new[] { "Scout", "dirtbike:exhaust=quiet;front=guard;bags=tools" }, new[] { "Gun sidecar", "dirtbike:sidecar=gun;front=guard;bags=tools" }, new[] { "Medic", "dirtbike:sidecar=stretcher;rack=ammo" }, new[] { "Tank hunter", "dirtbike:exhaust=quiet;bags=tools;launcher=at4" },
        };
        public IEnumerable<KeyValuePair<string, string>> Ready { get { foreach (var r in ready) if (r[1] == Id || r[1].StartsWith(Id + ":")) yield return new KeyValuePair<string, string>(r[0], VehicleBuild.Parse(r[1]).ToString()); } }
    }

    // One vehicle with the parts you chose. As text: "humvee:roof=tow;cover=open", only what isn't standard; all standard = its id alone.
    internal sealed class VehicleBuild
    {
        public readonly VehicleKit Kit; readonly Dictionary<KitSlot, string> fitted = new Dictionary<KitSlot, string>();
        public VehicleBuild(VehicleKit k) { Kit = k; }
        public VehicleBuild Copy() { var b = new VehicleBuild(Kit); foreach (var k in fitted) b.fitted[k.Key] = k.Value; return b; }
        public string this[KitSlot s] { get { string v; return fitted.TryGetValue(s, out v) ? v : Kit.Has(s) ? Kit.Parts(s)[0].Id : ""; } }
        public KitPart Part(KitSlot s) { string id = this[s]; return Kit.Parts(s).FirstOrDefault(p => p.Id == id); }
        public bool Standard { get { return fitted.Count == 0; } }
        void Put(KitSlot s, string id) { var all = Kit.Parts(s); if (!all.Any(p => p.Id == id)) return; if (all[0].Id == id) fitted.Remove(s); else fitted[s] = id; }

        // Fits it, and what has to go or come with it. Returns a line about that, or "".
        public string Fit(KitSlot s, string id)
        {
            if (!Kit.Parts(s).Any(p => p.Id == id)) return ""; Put(s, id); string note = ""; bool gun = Kit.Id == "humvee" && this[KitSlot.Roof] != "none", plates = gun && this[KitSlot.Roof] != "tow";
            if (Kit.Id != "humvee") return "";
            if (s == KitSlot.Cover && id == "plates" && !plates) { Put(KitSlot.Roof, "m2"); gun = plates = true; note = "The plates need a machine gun, so the M2 Browning is back on the roof."; }
            if (s == KitSlot.Roof && !plates && this[KitSlot.Cover] == "plates") { Put(KitSlot.Cover, "open"); if (id == "tow") note = "The steel plates don’t fit around the TOW."; }
            if (this[KitSlot.Rack] == "roof" && gun) { if (s == KitSlot.Rack) { Put(KitSlot.Roof, "none"); Put(KitSlot.Cover, "open"); note = "The gun comes off, a roof rack needs the whole roof."; } else { Put(KitSlot.Rack, "rear"); note = Join(note, "The roof rack moves to the rear, the gun needs the roof."); } }
            if (s == KitSlot.Load && id != "none" && this[KitSlot.Rack] == "none") { Put(KitSlot.Rack, "rear"); note = "A rear rack comes with it."; }
            if (s == KitSlot.Rack && id == "none" && this[KitSlot.Load] != "none") { Put(KitSlot.Load, "none"); note = "What is on the rack goes with it."; }
            if (s == KitSlot.Rack && id != "none" && this[KitSlot.Load] == "none") { Put(KitSlot.Load, "ammo"); note = Join(note, "It comes with ammunition on it."); }
            return note;
        }
        static string Join(string a, string b) { return a.Length > 0 ? a + " " + b : b; }
        // What fitting it would say, without doing it.
        public string Also(KitSlot s, string id) { return Copy().Fit(s, id); }

        public override string ToString() { var l = Kit.Slots.Where(k => fitted.ContainsKey(k.Key)).Select(k => k.Key.ToString().ToLowerInvariant() + "=" + fitted[k.Key]).ToArray(); return l.Length == 0 ? Kit.Id : Kit.Id + ":" + string.Join(";", l); }
        // null = no such vehicle. What it doesn't know (an older or newer version's) is left out, and what doesn't go together is put right.
        public static VehicleBuild Parse(string text)
        {
            text = (text ?? "").Trim(); int at = text.IndexOf(':'); var kit = VehicleKit.Of(at < 0 ? text : text.Substring(0, at)); if (kit == null) return null; var b = new VehicleBuild(kit); if (at < 0) return b;
            foreach (var bit in text.Substring(at + 1).Split(';')) { int e = bit.IndexOf('='); if (e < 1) continue; foreach (var k in kit.Slots) if (string.Equals(k.Key.ToString(), bit.Substring(0, e).Trim(), StringComparison.OrdinalIgnoreCase)) b.Put(k.Key, bit.Substring(e + 1).Trim()); }
            if (kit.Id == "humvee") { bool gun = b[KitSlot.Roof] != "none"; if ((!gun || b[KitSlot.Roof] == "tow") && b[KitSlot.Cover] == "plates") b.Put(KitSlot.Cover, "open"); if (gun && b[KitSlot.Rack] == "roof") b.Put(KitSlot.Rack, "rear"); if (b[KitSlot.Rack] == "none") b.Put(KitSlot.Load, "none"); }
            return b;
        }

        // The parts that aren't standard, for the list beside the vehicle; its paint last.
        public List<string> Changes() { var l = new List<string>(); foreach (var k in Kit.Slots) { if (!fitted.ContainsKey(k.Key)) continue; var p = Part(k.Key); l.Add(k.Key == KitSlot.Load ? "On the rack: " + Low(p.Name) : k.Key == KitSlot.Paint ? p.Name + " paint" : p.Id == "none" ? "No " + Low(VehicleKit.SlotName(k.Key)) : k.Key == KitSlot.Ring ? p.Name + " on the cab" : p.Name); } return l; }
        static string Low(string s) { return s.Length > 1 && char.IsUpper(s[1]) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }
        public string Describe() { int n = Changes().Count; return n == 0 ? "Standard" : Kit.OnlyPaint ? Changes()[0] : "Your build: " + n + (n == 1 ? " part" : " parts"); }

        float Sum(Func<KitPart, float> of) { return Kit.Slots.Sum(k => of(Part(k.Key))); }
        public float Kmh { get { return Sum(p => p.Kmh); } }
        public float Pull { get { float f = 1f; foreach (var k in Kit.Slots) f *= Part(k.Key).Pull; return f; } }

        // ---- the vehicle with them
        static readonly Dictionary<string, VehicleSpec> specs = new Dictionary<string, VehicleSpec>();
        public VehicleSpec Spec { get { string key = ToString(); VehicleSpec s; if (!specs.TryGetValue(key, out s)) { if (specs.Count > 200) specs.Clear(); specs[key] = s = VehicleSpec.Built(this); } return s; } }

        // ---- what the screens say: name, before, after, better (+1), worse (-1) or neither
        public struct Fact { public string Name, Was, Now; public int Better; }
        static string Gun(VehicleSpec s) { var m = s.RoofGunMount != null ? MountSpec.All.First(x => x.Id == s.RoofGunMount) : null; return m != null ? m.Name : "None"; }
        static string Seen_(VehicleSpec s) { return s.Seen < 1f ? "Half as far" : "Normal"; }
        static string Gain(VehicleSpec s) { return s.Refills && s.Heals ? "Ammunition, medicine" : s.Refills ? "Ammunition" : s.Heals ? "Medicine" : "None"; }
        // all: also those that stay the same and matter for the vehicle as a whole.
        public static List<Fact> Compare(VehicleBuild was, VehicleBuild now, bool all)
        {
            var l = new List<Fact>(); VehicleSpec a = was.Spec, b = now.Spec; Action<string, string, string, int> add = (n, x, y, k) => { if (x != y || all && (n == "Seats" || n == "Health" || n == "Top speed")) l.Add(new Fact { Name = n, Was = x, Now = y, Better = x == y ? 0 : k }); };
            if (b.Bike != null) { add("Balance", a.Bike.Leans ? "Yours to hold" : "Never falls", b.Bike.Leans ? "Yours to hold" : "Never falls", 0); add("Damage in a fall", Share(a.Bike.FallHurts), Share(b.Bike.FallHurts), b.Bike.FallHurts < a.Bike.FallHurts ? 1 : -1); }
            add("Noticed from", Seen_(a), Seen_(b), b.Seen < a.Seen ? 1 : -1); add("Spare rockets", N(a.SpareRockets), N(b.SpareRockets), b.SpareRockets > a.SpareRockets ? 1 : -1);
            add("Gun", Gun(a), Gun(b), 0); MountSpec g = a.RoofGunMount != null ? MountSpec.All.First(x => x.Id == a.RoofGunMount) : null, h = b.RoofGunMount != null ? MountSpec.All.First(x => x.Id == b.RoofGunMount) : null;
            if (g != null && h != null && g != h)
            {
                add("Damage", N(Hit(g)), N(Hit(h)), Hit(h) >= Hit(g) ? 1 : -1); add("Shots before reload", N(g.Shots.Rounds), N(h.Shots.Rounds), h.Shots.Rounds >= g.Shots.Rounds ? 1 : -1); add("Reload", N(g.Shots.Reload) + " s", N(h.Shots.Reload) + " s", h.Shots.Reload <= g.Shots.Reload ? 1 : -1);
            }
            if (now.Kit.Id == "humvee" && a.RoofGunMount != null && b.RoofGunMount != null) add("Gunner", was[KitSlot.Cover] == "plates" ? "Behind steel" : "Open", now[KitSlot.Cover] == "plates" ? "Behind steel" : "Open", now[KitSlot.Cover] == "plates" ? 1 : -1);
            add("Seats", N(a.Places), N(b.Places), b.Places > a.Places ? 1 : -1); add("Guns in the bed", a.BedGuns.Length == 0 ? "None" : a.BedGuns.Length + " × M2", b.BedGuns.Length == 0 ? "None" : b.BedGuns.Length + " × M2", b.BedGuns.Length > 0 ? 1 : -1);
            if (now.Kit.Id == "lmtv") add("Soldiers in the back", Back(was), Back(now), now[KitSlot.Bed] == "canvas" || now[KitSlot.Bed] == "gun" ? 1 : -1); else add("Doors", Doors(was), Doors(now), now[KitSlot.Sides] == "open" ? -1 : 1);
            add("Health", N(a.Health), N(b.Health), 0); add("Top speed", N(a.TopKmh) + " km/h", N(b.TopKmh) + " km/h", b.TopKmh > a.TopKmh ? 1 : -1); add("Pull", Share(was.Pull), Share(now.Pull), now.Pull > was.Pull ? 1 : -1);
            add("Crash damage", Share(a.CrashShare), Share(b.CrashShare), b.CrashShare < a.CrashShare ? 1 : -1); add("Rockets broken up", Share(a.CageBreaks), Share(b.CageBreaks), b.CageBreaks > a.CageBreaks ? 1 : -1); add("For the squad", Gain(a), Gain(b), b.Refills || b.Heals ? 1 : -1);
            add("First wheel", N(a.FirstWheel) + " s", N(b.FirstWheel) + " s", b.FirstWheel < a.FirstWheel ? 1 : -1); add("Enemy drones", a.Jams > 0f ? "Kept away" : "Normal", b.Jams > 0f ? "Kept away" : "Normal", b.Jams > 0f ? 1 : -1); add("Deep water", a.Wades ? "Up to the windows" : "Normal", b.Wades ? "Up to the windows" : "Normal", b.Wades ? 1 : -1); add("Light at night", a.Beam ? "Wide beam" : "None", b.Beam ? "Wide beam" : "None", b.Beam ? 1 : -1);
            return l;
        }
        // "105 km/h" before "98 km/h" is just "105".
        public static string Bare(string was, string now) { int a = was.LastIndexOf(' '), b = now.LastIndexOf(' '); return a > 0 && b > 0 && was.Substring(a) == now.Substring(b) && char.IsDigit(was[0]) ? was.Substring(0, a) : was; }
        static string Back(VehicleBuild b) { string s = b[KitSlot.Bed]; return s == "canvas" ? "Hidden" : s == "open" ? "Open" : s == "gun" ? "Behind steel" : "None"; }
        static string Doors(VehicleBuild b) { string s = b[KitSlot.Sides]; return s == "doors" ? "Steel" : s == "cage" ? "Steel and slats" : "None"; }
        static float Hit(MountSpec m) { return m.Rocket != null ? m.Rocket.Direct + m.Rocket.Blast : m.Shots.Damage; }
        static string N(float v) { return Math.Round(v).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); }
        static string Share(float v) { return Math.Round(v * 100f) + "%"; }
    }

    // Your vehicles in the list of the armory, by type. Those without a kit are only there to look at, until theirs is made.
    internal sealed class VehicleShelf
    {
        public readonly string Group, Text; public readonly VehicleSpec Spec; VehicleShelf(string group, VehicleSpec s, string text) { Group = group; Spec = s; Text = text; }
        static VehicleShelf[] all;
        public static VehicleShelf[] All
        {
            get
            {
                return all ?? (all = new[]
                {
                    new VehicleShelf("LIGHT VEHICLES", VehicleSpec.Humvee, VehicleKit.Of("humvee").Text), new VehicleShelf("LIGHT VEHICLES", VehicleSpec.Jeep, "Small, quick car for four. Everyone sits in the open."), new VehicleShelf("LIGHT VEHICLES", VehicleSpec.DirtBike, VehicleKit.Of("dirtbike").Text), new VehicleShelf("LIGHT VEHICLES", VehicleSpec.Titan, "Snowmobile for two, on maps with snow."), new VehicleShelf("LIGHT VEHICLES", VehicleSpec.Snocat, VehicleKit.Of("snocat").Text + " On maps with snow."),
                    new VehicleShelf("TRUCKS", VehicleSpec.Lmtv, VehicleKit.Of("lmtv").Text),
                    new VehicleShelf("ARMOR", VehicleSpec.M113, "Carries a squad behind metal that stops rifles."), new VehicleShelf("ARMOR", VehicleSpec.Stryker, "Eight wheels, a squad in the back and a gun on the roof."), new VehicleShelf("ARMOR", VehicleSpec.Bradley, "A fast cannon, missiles and room for a squad."), new VehicleShelf("ARMOR", VehicleSpec.Abrams, "The heaviest gun and the thickest armor you have."),
                    new VehicleShelf("HELICOPTERS", VehicleSpec.BlackHawk, "Carries a squad, with a gun at each door."), new VehicleShelf("HELICOPTERS", VehicleSpec.Huey, "Older and lighter, with door guns and rockets."), new VehicleShelf("HELICOPTERS", VehicleSpec.LittleBird, "Small and quick, hard to hit."), new VehicleShelf("HELICOPTERS", VehicleSpec.Apache, "Missiles against tanks, a cannon that follows the gunner’s eyes."), new VehicleShelf("HELICOPTERS", VehicleSpec.Cobra, "Narrow attack helicopter with a cannon and missiles."),
                    new VehicleShelf("BOATS", VehicleSpec.Socr, "River boat with five guns."),
                });
            }
        }
        // The first of the next type, in that direction; round and round.
        public static int Next(int from, int way)
        {
            int n = All.Length, i = from; string g = All[from].Group; do i = (i + way + n) % n; while (All[i].Group == g && i != from); if (way < 0) while (i > 0 && All[i - 1].Group == All[i].Group) i--; return i;
        }
        public static List<KeyValuePair<string, string>> Facts(VehicleSpec s)
        {
            var l = new List<KeyValuePair<string, string>>(); Action<string, string> add = (k, v) => l.Add(new KeyValuePair<string, string>(k, v)); bool kit = VehicleKit.Of(s.Id) != null; var m = s.RoofGunMount != null ? MountSpec.All.First(x => x.Id == s.RoofGunMount) : null;
            if (kit || m != null) add(s.Id == "lmtv" ? "Cab gun" : s.Bike != null ? "Sidecar gun" : "Roof weapon", m != null ? m.Name : "None"); if (s.Car && s.Seats != null && s.MainGun == null) add("Seats", s.Places.ToString()); add("Health", s.Health.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)); if (s.TopKmh > 0f) add("Top speed", Math.Round(s.TopKmh) + " km/h"); return l;
        }
    }

    // A gun on a post in the bed: where, which way it looks while nobody turns it (degrees to the right), and where its man stands, from the post and turned with it.
    internal sealed class BedGun
    { 
        public P3 At; public float Yaw, Aside = 70f; public const float Behind = .75f; const float Feet = 1.62f;      // At: the bore over the post
        public P3 Man { get { double a = Yaw * Math.PI / 180; return new P3(At.X - Behind * (float)Math.Sin(a), Feet, At.Z - Behind * (float)Math.Cos(a)); } }
    }

    internal sealed partial class VehicleSpec
    {
        // ---- a vehicle with parts of its own choice. Key names it everywhere a prefab, a picture or a wreck's paint is kept; Id stays the kind of vehicle it is.
        public string Build; public string Key { get { return Build ?? Id; } }
        public string KitFile; public Dictionary<string, string> Swap = new Dictionary<string, string>();      // pieces of its own model that are replaced by one of the kit's; "" = left out
        public string[] KitHull = new string[0], KitFar = new string[0], KitTop = new string[0], KitFork = new string[0]; public string Shield;      // more pieces of the kit: on the hull near and far, on what turns with the roof gun, on a motorcycle's handlebar, and the gun's own shield (its zero on the bore)
        public BedGun[] BedGuns = new BedGun[0];
        public string Paint = "olive";
        public bool CoverStays;                                    // never without its canvas
        public bool Refills, Heals, Wades, Beam; public int SpareRockets; public float Seen = 1f, SupplyReach = 6f, CrashShare = 1f, CageBreaks, Jams, FirstWheel = VehicleState.RepairSeconds;      // CageBreaks: how many of the rockets that meet the cage break on it; Jams: how far drones keep away, m; Seen: from how far enemies who don't know about it notice it, as a share
        public const float Caged = .15f;                           // what is left of the damage of a rocket that broke on the cage
        public int Places { get { return Seats.Length + (Manned ? 1 : 0); } }

        // Where a part of this vehicle's look comes from: its own model or the kit's. false = it isn't there.
        public bool Locate(ref string piece, out string file)
        {
            file = Model; if (piece.StartsWith("+")) { piece = piece.Substring(1); file = KitFile; return file != null; }
            string to; if (!Swap.TryGetValue(piece, out to)) return true; piece = to; file = KitFile; return to.Length > 0;
        }

        static VehicleBox Steel(string name, float x0, float x1, float y0, float y1, float z0, float z1, int thin = 2) { return new VehicleBox(name, VehicleOn.Hull, x0, x1, y0, y1, z0, z1, false, 0f, thin); }
        static VehicleBox Slats(string name, float x0, float x1, float y0, float y1, float z0, float z1) { return new VehicleBox(name, VehicleOn.Hull, x0, x1, y0, y1, z0, z1, true); }      // shots only, and bullets go on
        public static bool IsCage(string box) { return box.StartsWith("cage"); }

        public static VehicleSpec Built(VehicleBuild b)
        {
            var from = Of(b.Kit.Id); if (b.Standard && b.Kit.Id != "lmtv") return from; var s = (VehicleSpec)from.MemberwiseClone(); s.Build = b.Standard ? b.Kit.Id + ":" : b.ToString(); s.KitFile = b.Kit.File; s.Swap = new Dictionary<string, string>(); s.Paint = b[KitSlot.Paint]; s.TopKmh += b.Kmh; s.Pull *= b.Pull;
            var boxes = new List<VehicleBox>(s.Boxes); var near = new List<string>(); var far = new List<string>(); var top = new List<string>();
            if (b[KitSlot.Front] == "guard") { if (s.Bike == null) near.Add("guard"); s.CrashShare = .5f; }
            if (b[KitSlot.Electronics] == "jammer") s.Jams = 40f; s.Beam = b[KitSlot.Lights] == "bar";
            if (s.Bike != null) BikeWith(s, b, boxes, near, far); else if (b.Kit.Id == "humvee") HumveeWith(s, b, boxes, near, far, top); else if (b.Kit.Id == "lmtv") LmtvWith(s, b, boxes, near, far, top);
            s.Boxes = boxes.ToArray(); s.KitHull = near.ToArray(); s.KitFar = far.ToArray(); s.KitTop = top.ToArray(); return s;
        }

        static void HumveeWith(VehicleSpec s, VehicleBuild b, List<VehicleBox> boxes, List<string> near, List<string> far, List<string> top)
        {
            string gun = b.Part(KitSlot.Roof).Gun, rack = b[KitSlot.Rack], load = b[KitSlot.Load], sides = b[KitSlot.Sides]; const float axis = 2.12f;      // the height the M2 tips about, over the steel ring
            if (gun == null)
            {
                s.RoofGunMount = null; s.Crew = 4; near.Add("hatch"); s.Zones = s.Zones.Where(z => z.Part != VehiclePart.Gunner).ToArray();
            }
            else
            {
                s.RoofGunMount = gun; var m = MountSpec.All.First(x => x.Id == gun); s.RoofGun = new P3(0f, axis + m.Bore, .24f);
                if (gun == "tow") { s.RoofGun = new P3(0f, 2.31f, .18f); s.RoofGunner = new P3(m.Tube.SeatX, 1.12f, .18f + m.Tube.SeatZ); top.Add("towpost"); }
            }
            if (b[KitSlot.Cover] == "open") { s.Swap["turret"] = "turret_open"; s.Swap["far_turret"] = "far_turret_open"; s.Swap["port"] = ""; boxes.RemoveAll(x => x.On == VehicleOn.Turret); }
            if (sides == "open")
            {
                s.Swap["hull"] = "hull_open"; s.Cabin = false; boxes.RemoveAll(x => x.Name == "side L" || x.Name == "side R"); boxes.Add(Steel("sill L", -1.08f, -.95f, .5f, .66f, -1.12f, .98f)); boxes.Add(Steel("sill R", .95f, 1.08f, .5f, .66f, -1.12f, .98f));
            }
            bool spare = b[KitSlot.Back] == "spare"; if (spare) { near.Add("spare_back"); s.FirstWheel = 8f; boxes.Add(Steel("spare box", -.8f, .14f, .54f, 1.48f, -2.83f, -2.5f, 1)); s.Long = Math.Max(s.Long, 5.4f); }
            if (sides == "cage")
            {
                near.Add("cage"); far.Add("far_cage"); s.CageBreaks = .6f; s.Wide = 2.5f; boxes.Add(Slats("cage L", -1.24f, -1.18f, .62f, 1.72f, -1.15f, .82f)); boxes.Add(Slats("cage R", 1.18f, 1.24f, .62f, 1.72f, -1.15f, .82f));
                if (!spare) { near.Add("cage_back"); boxes.Add(Slats("cage back", -1f, 1f, .62f, 1.42f, -2.66f, -2.6f)); }
            }
            if (b[KitSlot.Front] == "guard") boxes.Add(new VehicleBox("guard box", VehicleOn.Hull, -.92f, .92f, .6f, 1.2f, 2.34f, 2.5f, false, 0f, 2));
            if (rack != "none")
            {
                bool roof = rack == "roof"; near.Add(roof ? "roofrack" : "rearrack"); far.Add(roof ? "far_roofrack" : "far_rearrack"); if (load != "none") near.Add((roof ? "roofrack_" : "rearrack_") + load); s.Refills = load == "ammo"; s.Heals = load == "medic";
                boxes.Add(roof ? Steel("rack box", -.83f, .83f, 1.92f, 2.22f, -1.03f, .69f) : Steel("rack box", -.82f, .82f, 1.79f, 2.08f, -2.38f, -1.12f));
            }
            if (s.Beam) near.Add(rack == "roof" ? "lights_high" : "lights"); if (s.Jams > 0f) near.Add(rack == "rear" ? "jammer_high" : "jammer"); if (b[KitSlot.Snorkel] == "snorkel") { near.Add("snorkel"); s.Wades = true; }
        }

        // The dirt bike. Measures of the sidecar: dirtbike.py, its middle line .9 m to the right.
        static void BikeWith(VehicleSpec s, VehicleBuild b, List<VehicleBox> boxes, List<string> near, List<string> far)
        {
            var k = s.Bike = s.Bike.Copy(); string side = b[KitSlot.Sidecar]; const float x = .9f; var zones = new List<VehicleZone>(s.Zones);
            if (side != "none")
            {
                bool gun = side == "gun"; k.Side = 1; k.SideX = 1.33f; k.Third = "+"; k.At = k.At.Concat(new[] { new P3(1.33f, .332f, -.33f) }).ToArray(); k.R = k.R.Concat(new[] { .332f }).ToArray(); k.HubR = k.HubR.Concat(new[] { .266f }).ToArray();
                near.Add(gun ? "car" : "bed"); far.Add(gun ? "far_car" : "far_bed"); zones.Add(Zone(VehiclePart.Wheel2, 1260, 1400, 0, 664, -662, 2)); boxes.Add(new VehicleBox("wheel box2", VehicleOn.Hull, 1.27f, 1.39f, .02f, .64f, -.65f, -.01f, true)); s.Wide = 1.9f;
                boxes.Add(Steel("sidecar", x - .28f, x + .28f, .33f, gun ? .7f : .47f, -.82f, gun ? .8f : .88f)); boxes.Add(Steel("sidecar frame", .1f, x - .28f, .29f, .4f, -.42f, .4f)); boxes.Add(Steel("sidecar axle", x + .28f, 1.27f, .29f, .4f, -.38f, -.1f));
                if (gun)
                {
                    var m = MountSpec.All.First(q => q.Id == b.Part(KitSlot.Sidecar).Gun); s.RoofGunMount = m.Id; s.Ring = new P3(x, 1.4f, .41f); s.RoofGun = new P3(x, 1.06f + m.Bore, .41f); s.RoofGunner = new P3(x, .52f, -.2f); k.GunnerFeet = new P3(x + .11f, .38f, .24f); s.Aside = 50f; s.GunUp = 35f; s.GunDown = 12f; s.EyeUp = .16f; s.Crew++; s.Health += 150f;
                    near.Add("post"); zones.Add(Zone(VehiclePart.Gunner, 670, 1130, 480, 1450, -430, 30)); boxes.Add(Steel("sidecar boxes", x - .22f, x + .22f, .8f, .96f, -.76f, -.48f));
                }
                else s.Heals = true;
            }
            if (b[KitSlot.Rack] == "ammo") { near.Add("gear"); s.Refills = true; s.Seats = s.Seats.Take(1).ToArray(); s.Crew--; zones.RemoveAll(z => z.Part == VehiclePart.Passenger1); boxes.Add(Steel("rack box", -.13f, .13f, 1.01f, 1.22f, -1.04f, -.56f)); }
            if (b[KitSlot.Exhaust] == "quiet") { s.Swap["muffler"] = "mufflerq"; s.Seen = .5f; }
            if (b[KitSlot.Front] == "guard") { s.KitFork = new[] { "guards" }; near.Add("crash"); k.FallHurts = .5f; }
            if (b[KitSlot.Bags] == "tools") { near.Add("bags"); s.FirstWheel = 8f; }
            if (b[KitSlot.Launcher] == "at4") { near.Add("tube"); s.SpareRockets = 1; }
            s.Zones = zones.ToArray();
        }
        static void LmtvWith(VehicleSpec s, VehicleBuild b, List<VehicleBox> boxes, List<string> near, List<string> far, List<string> top)
        {
            string bed = b[KitSlot.Bed], gun = b.Part(KitSlot.Ring).Gun; bool ring = gun != null, rack = b[KitSlot.CabRack] == "rack"; s.CoverStays = true;
            if (bed != "canvas") { s.Cover = false; boxes.RemoveAll(x => x.Name.StartsWith("cover")); }
            var seats = new List<P3> { s.Seats[0] }; var turn = new List<float> { 0f }; Action<float, float, float, float> sit = (x, y, z, t) => { seats.Add(new P3(x, y, z)); turn.Add(t); };
            if (bed == "gun") { s.BedGuns = new[] { new BedGun { At = new P3(.7f, 2.87f, -.2f), Yaw = 62f }, new BedGun { At = new P3(-.7f, 2.87f, -2.1f), Yaw = -112f } }; foreach (var g in s.BedGuns) { seats.Add(g.Man); turn.Add(g.Yaw); } }
            if (!ring) { seats.Add(s.Seats[1]); turn.Add(0f); }
            if (bed == "gun") { foreach (float z in new[] { .085f, -.565f }) sit(-.9f, 1.815f, z, 90f); foreach (float z in new[] { -1.865f, -2.515f }) sit(.9f, 1.815f, z, -90f); }
            else if (bed != "supplies") for (int i = 2; i < s.Seats.Length; i++) { seats.Add(s.Seats[i]); turn.Add(s.SeatTurn[i]); }
            s.Seats = seats.ToArray(); s.SeatTurn = turn.ToArray(); s.Crew = s.Seats.Length + (ring ? 1 : 0);
            if (ring)
            {
                var m = MountSpec.All.First(x => x.Id == gun); s.RoofGunMount = gun; s.Ring = new P3(.43f, 1.4f, 1.9f); s.RoofGun = new P3(.43f, 3.09f + m.Bore, 2.25f); s.RoofGunner = new P3(.43f, 1.935f, 1.58f); s.EyeUp = .05f; s.GunUp = 45f; s.GunDown = 15f; s.Shield = "cabshield"; near.Add("cabring"); s.TurretY = 2.8f;
            }
            // Who sits where, for a shell that comes in: a box around each place, sitting or standing.
            var zones = s.Zones.Where(z => !IsMan(z.Part) || z.Part == VehiclePart.Driver).ToList(); if (ring) zones.Add(new VehicleZone(VehiclePart.Gunner, true, 190, 670, 1935, 3700, 1400, 1760));
            for (int i = 1; i < s.Seats.Length; i++) { var p = s.Seats[i]; bool stands = s.BedGunOf(i) >= 0; int x = (int)Math.Round(p.X * 1000f), y = (int)Math.Round(p.Y * 1000f), z = (int)Math.Round(p.Z * 1000f); zones.Add(new VehicleZone(VehiclePart.Passenger1 + i - 1, false, x - 230, x + 230, y - 40, y + (stands ? 1760 : p.Y < 1.7f ? 970 : 860), z - 230, z + 230)); }
            s.Zones = zones.ToArray();
            if (bed == "supplies" || bed == "gun") s.Swap["hull"] = "hull_flat";
            if (bed == "supplies") { near.Add("supplies"); far.Add("far_supplies"); s.Refills = s.Heals = true; s.SupplyReach = 10f; boxes.Add(Steel("supplies box", -.87f, 1f, 1.43f, 1.98f, -2.57f, .54f)); }
            if (bed == "gun")
            {
                near.Add("bedarmor"); near.Add("posts"); far.Add("far_bedarmor"); boxes.Add(Steel("bed wall L", -1.25f, -1.222f, 1.5f, 2.56f, -3.19f, .726f, 1)); boxes.Add(Steel("bed wall R", 1.222f, 1.25f, 1.5f, 2.56f, -3.19f, .726f, 1));
                boxes.Add(Steel("bed wall back", -1.222f, 1.222f, 1.5f, 2.56f, -3.19f, -3.164f, 1)); boxes.Add(Steel("bed wall front", -1.222f, 1.222f, 1.5f, 2.56f, .7f, .726f, 1));
            }
            if (rack) { near.Add(ring ? "cabrack_half" : "cabrack"); far.Add(ring ? "far_cabrack_half" : "far_cabrack"); s.Refills = true; boxes.Add(Steel("rack box", -.96f, ring ? -.12f : .96f, 2.9f, 3.18f, 1.48f, 2.78f)); }
            if (b[KitSlot.Front] == "guard") boxes.Add(Steel("guard box", -1.1f, 1.1f, .9f, 1.85f, 3.39f, 3.46f));
            if (s.Beam) near.Add(rack && !ring ? "lights_high" : "lights"); if (s.Jams > 0f) near.Add(rack ? "jammer_high" : "jammer");
        }

        // The vehicle as the gun on that post sees it, looking ahead: what OpenGun needs.
        public VehicleSpec BedGunSpec(int i)
        {
            var g = BedGuns[i]; var s = (VehicleSpec)MemberwiseClone(); s.RoofGunMount = "m2"; s.Ring = new P3(g.At.X, 1.4f, g.At.Z); s.RoofGun = g.At; var m = g.Man; s.RoofGunner = new P3(g.At.X, m.Y, g.At.Z - BedGun.Behind);
            s.Aside = g.Aside; s.GunUp = 45f; s.GunDown = 15f; s.EyeUp = .2f; s.Shield = "bedshield"; s.KitTop = new string[0]; s.Swap = new Dictionary<string, string>(Swap) { { "turret", "" }, { "far_turret", "" }, { "port", "" } }; return s;
        }
        // Which of the guns in the bed the man on this place of `Seats` has; -1 = none. They come right after the driver.
        public int BedGunOf(int place) { return place >= 1 && place <= BedGuns.Length ? place - 1 : -1; }
    }
}
