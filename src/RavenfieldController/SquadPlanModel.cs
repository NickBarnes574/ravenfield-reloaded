// The squad you bring on a Spec Ops mission and the saved squads (Nick, 30 Dec 2026: "choose the soldiers you're going to bring with
// you, and then if you want to edit their loadouts you can ... presets, so that you're not forced to set up each soldier"). Pure rules,
// no Unity: tests/SquadPlanTests.cs. Bringing them: SquadPlan.cs. Screen: SquadScreen.cs. Jobs: SquadRolesModel.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // Who can stand in a place. Every specialist once, riflemen as many as you like.
    internal enum SquadKind { Gunner, Marksman, Support, Radio, AntiTank, Mechanic, Mortarman, Demolition, Rifleman }

    // One soldier. A weapon that is null = his own pick: what the army and his job give him.
    internal sealed class SquadSoldier
    {
        public const int Slots = 4, Main = 0, Sidearm = 1, Gear = 2, Back = 3;      // Gear: from before 0.85.20.340, stays in the file and is not used
        public SquadKind Kind = SquadKind.Rifleman;
        public readonly PresetItem[] Items = new PresetItem[Slots];
        public string Build = "";                    // the parts on his main weapon, "" = its standard ones
        public SquadSoldier() { }
        public SquadSoldier(SquadKind k) { Kind = k; }
        public SquadSoldier Clone() { var s = new SquadSoldier(Kind) { Build = Build }; for (int i = 0; i < Slots; i++) s.Items[i] = Items[i] != null ? Items[i].Clone() : null; return s; }
        public bool Plain { get { return Items[Main] == null && Items[Sidearm] == null && Items[Back] == null && Build.Length == 0; } }
    }

    // A squad: seven places next to you, null = nobody. Yours = your own weapons, parts and gear, null = leave them as they are.
    internal sealed class SquadSetup
    {
        public const int Places = 7;
        public string Id = "", Name = "";
        public readonly SquadSoldier[] Mates = new SquadSoldier[Places];
        public LoadoutPreset Yours; public string YourGear; public readonly List<string> YourBuilds = new List<string>();
        public int Count { get { return Mates.Count(m => m != null); } }
        public bool Has(SquadKind k) { return Mates.Any(m => m != null && m.Kind == k); }

        public SquadSetup Clone()
        {
            var s = new SquadSetup { Id = Id, Name = Name, Yours = Yours != null ? Yours.Clone() : null, YourGear = YourGear }; s.YourBuilds.AddRange(YourBuilds);
            for (int i = 0; i < Places; i++) s.Mates[i] = Mates[i] != null ? Mates[i].Clone() : null; return s;
        }
    }

    internal static class SquadPlanModel
    {
        public const int MaxName = 24;
        public static readonly SquadKind[] Kinds = (SquadKind[])Enum.GetValues(typeof(SquadKind));

        // ---------- the soldiers ----------
        public static SquadJob[] Jobs(SquadKind k)
        {
            switch (k)
            {
                case SquadKind.Gunner: return new[] { SquadJob.Gunner };
                case SquadKind.Marksman: return new[] { SquadJob.Drone, SquadJob.Marksman };
                case SquadKind.Support: return new[] { SquadJob.Support };
                case SquadKind.Radio: return new[] { SquadJob.Radio };
                case SquadKind.AntiTank: return new[] { SquadJob.AntiTank };
                case SquadKind.Mechanic: return new[] { SquadJob.Engineer };
                case SquadKind.Mortarman: return new[] { SquadJob.Mortar };
                case SquadKind.Demolition: return new[] { SquadJob.Demolition };
                default: return new SquadJob[0];
            }
        }
        public static string Name(SquadKind k) { return k == SquadKind.Rifleman ? "Rifleman" : SquadRolesModel.Label(Jobs(k)); }
        public static string Icon(SquadKind k) { return k == SquadKind.Rifleman ? "role-assault" : SquadRolesModel.Icon(k == SquadKind.Marksman ? SquadJob.Marksman : Jobs(k)[0]); }
        public static GearRole Gear(SquadKind k) { return k == SquadKind.Rifleman ? GearRole.None : SquadRolesModel.Gear(Jobs(k)[0]); }

        // What he does, for someone who has never seen him.
        public static string Text(SquadKind k)
        {
            switch (k)
            {
                case SquadKind.Gunner: return "Keeps enemies behind their cover with long bursts, so you can move.";
                case SquadKind.Marksman: return "Marks enemies from far away and flies the drones.";
                case SquadKind.Support: return "Throws medic and ammo bags to whoever needs them.";
                case SquadKind.Radio: return "Calls supply drops, strikes and support for you.";
                case SquadKind.AntiTank: return "Carries the launcher and lays mines.";
                case SquadKind.Mechanic: return "Repairs your vehicles.";
                case SquadKind.Mortarman: return "Sets up the mortar for you to aim.";
                case SquadKind.Demolition: return "Blows up jammers and radars with C4, faster than anyone else.";
                default: return "No special job. One more gun in the fight.";
            }
        }
        // What he costs you (Nick, 30 Dec: "risk vs reward ... sacrifices and strategic decisions"). Only what the game really does.
        public static string Weakness(SquadKind k)
        {
            switch (k)
            {
                case SquadKind.Gunner: return "Long bursts tell the enemy where you are.";
                case SquadKind.Marksman: return "Jammers keep the drones out, the enemy can shoot them down, and he stands still while one is up.";
                case SquadKind.Support: return "Adds little firepower, and has to walk up to whoever needs help.";
                case SquadKind.Radio: return "Support only reaches as far as the beacon, and the calls run out.";
                case SquadKind.AntiTank: return "Few rockets, and little use without vehicles to hit.";
                case SquadKind.Mechanic: return "Little use when you go on foot.";
                case SquadKind.Mortarman: return "Needs open, flat ground, can't hit anything close, and the shells run out.";
                case SquadKind.Demolition: return "Has to walk right up to the target, with " + DemolitionModel.Charges + " charges for the whole mission.";
                default: return "";
            }
        }
        // What the squad has to do without when nobody of this kind comes along.
        public static string Without(SquadKind k)
        {
            switch (k)
            {
                case SquadKind.Gunner: return "Without a machine gunner nobody keeps enemies down for you.";
                case SquadKind.Marksman: return "Without a marksman you have no drones, and nobody marks enemies for you.";
                case SquadKind.Support: return "Without a support soldier nobody throws medic or ammo bags.";
                case SquadKind.Radio: return "Without a radio operator you can't call drops, strikes or support.";
                case SquadKind.AntiTank: return "Without an anti-tank soldier the squad has no launcher.";
                case SquadKind.Mechanic: return "Without a mechanic nobody repairs your vehicles.";
                case SquadKind.Mortarman: return "Without a mortarman there is no mortar.";
                case SquadKind.Demolition: return "Without a demolition soldier it takes much longer to get rid of a drone jammer.";
                default: return "";
            }
        }
        // Under a wheel item that needs a soldier who stayed at home.
        public static string LeftBehind(SquadJob j) { return "No " + SquadRolesModel.Name(j).ToLowerInvariant() + " in your squad"; }

        // ---------- choosing ----------
        // Puts a soldier in a place. A specialist who already has another place trades with whoever stood here.
        public static void Choose(SquadSetup s, int place, SquadKind? kind)
        {
            if (place < 0 || place >= SquadSetup.Places) return;
            if (!kind.HasValue) { s.Mates[place] = null; return; }
            if (s.Mates[place] != null && s.Mates[place].Kind == kind.Value) return;
            int other = kind.Value == SquadKind.Rifleman ? -1 : Array.FindIndex(s.Mates, m => m != null && m.Kind == kind.Value);
            var old = s.Mates[place]; s.Mates[place] = other >= 0 ? s.Mates[other] : new SquadSoldier(kind.Value); if (other >= 0) s.Mates[other] = old;
        }

        // The empty places last, so the column on the screen has no holes (0.85.20.350).
        public static SquadSetup Gather(SquadSetup s) { var l = s.Mates.Where(m => m != null).ToList(); for (int i = 0; i < SquadSetup.Places; i++) s.Mates[i] = i < l.Count ? l[i] : null; return s; }

        // The other way around: the soldier who fits what somebody does now. Nothing = a rifleman.
        public static SquadKind KindOf(ICollection<SquadJob> jobs)
        {
            var j = SquadRolesModel.Shown(jobs); if (!j.HasValue) return SquadKind.Rifleman; return Kinds.First(k => Jobs(k).Contains(j.Value));
        }

        // What comes with the job, on top of the weapons.
        public static string Carries(SquadKind k)
        {
            switch (k)
            {
                case SquadKind.Gunner: return "Machine gun";
                case SquadKind.Marksman: return "Drones";
                case SquadKind.Support: return "Medic and ammo bags";
                case SquadKind.Radio: return "Radio, beacon";
                case SquadKind.AntiTank: return "Launcher, mines";
                case SquadKind.Mechanic: return "Wrench";
                case SquadKind.Mortarman: return "Mortar";
                case SquadKind.Demolition: return DemolitionModel.Charges + " C4 charges";
                default: return "None";
            }
        }

        // Mate index per job, for the mission: -1 = nobody. mates = the soldiers who came, in order.
        public static int[] Assign(IList<SquadSoldier> mates, bool drone, bool radio, bool mortar, bool demolition = true)
        {
            var r = new int[SquadRolesModel.Count]; for (int i = 0; i < r.Length; i++) r[i] = -1;
            for (int i = 0; i < mates.Count; i++) foreach (var j in Jobs(mates[i].Kind))
                if (r[(int)j] < 0 && (j != SquadJob.Drone || drone) && (j != SquadJob.Radio || radio) && (j != SquadJob.Mortar || mortar) && (j != SquadJob.Demolition || demolition)) r[(int)j] = i;
            return r;
        }

        // ---------- the squads that are there from the start ----------
        static SquadSetup Of(string id, string name, params SquadKind[] kinds)
        {
            var s = new SquadSetup { Id = id, Name = name }; for (int i = 0; i < kinds.Length; i++) s.Mates[i] = new SquadSoldier(kinds[i]); return s;
        }
        public static List<SquadSetup> Starters()
        {
            return new List<SquadSetup>
            {
                Of("full-squad", "Full squad", SquadKind.Gunner, SquadKind.Marksman, SquadKind.Support, SquadKind.Radio, SquadKind.AntiTank, SquadKind.Mechanic, SquadKind.Mortarman),
                Of("quiet-recon", "Quiet recon", SquadKind.Marksman, SquadKind.Radio, SquadKind.Support),
                Of("tank-hunters", "Tank hunters", SquadKind.AntiTank, SquadKind.Mechanic, SquadKind.Support, SquadKind.Gunner, SquadKind.Rifleman),
            };
        }

        // One line for the list of saved squads: what the starters are for, as long as nobody changed who comes.
        public static string About(SquadSetup s)
        {
            var start = Starters().FirstOrDefault(x => x.Id == s.Id); if (start == null || !Who(start).SequenceEqual(Who(s))) return "Saved by you";
            return s.Id == "full-squad" ? "Every role except demolition" : s.Id == "quiet-recon" ? "Small and quiet, with drones and strikes" : "Launcher, mines and repairs";
        }
        static IEnumerable<SquadKind> Who(SquadSetup s) { return s.Mates.Where(m => m != null).Select(m => m.Kind); }

        // "4 of 8", you included.
        // The main menu: what comes along on the next mission.
        public static string Line(SquadSetup s) { return s.Count == 0 ? "Only you" : s.Name + ", " + (s.Count + 1) + " soldiers"; }
        public static string Places(int mates) { return mates + 1 + " of " + (SquadSetup.Places + 1); }

        // ---------- the file ----------
        const string Split = "\t";
        static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '); }
        static string Write(PresetItem i) { return i == null ? "" : Clean(i.Name) + Split + Clean(i.Pack) + Split + Clean(i.WorkshopId); }
        static PresetItem Item(string s) { var t = s.Split('\t'); return t[0].Trim().Length == 0 ? null : new PresetItem { Name = t[0].Trim(), Pack = t.Length > 1 ? t[1] : "", WorkshopId = t.Length > 2 ? t[2] : "" }; }
        static readonly string[] ItemKeys = { "main", "sidearm", "gear", "back" };

        public static List<string> Lines(SquadSetup s)
        {
            var l = new List<string> { "# Ravenfield: Reloaded squad", "name=" + Clean(s.Name) };
            if (s.Yours != null)
            {
                for (int i = 0; i < LoadoutPreset.SlotCount; i++) if (s.Yours.Stored[i]) l.Add("you." + Presets.SlotKeys[i] + "=" + Write(s.Yours.Items[i]));
                foreach (var b in s.YourBuilds) l.Add("you.build=" + Clean(b));
                if (s.YourGear != null) l.Add("you.look=" + Clean(s.YourGear));
            }
            for (int i = 0; i < SquadSetup.Places; i++)
            {
                var m = s.Mates[i]; if (m == null) continue; string k = (i + 1) + ".";
                l.Add(k + "soldier=" + m.Kind); for (int j = 0; j < SquadSoldier.Slots; j++) if (m.Items[j] != null) l.Add(k + ItemKeys[j] + "=" + Write(m.Items[j]));
                if (m.Build.Length > 0) l.Add(k + "build=" + Clean(m.Build));
            }
            return l;
        }

        // Anything unknown is skipped, and a second specialist of one kind becomes a rifleman, so an edited file never breaks.
        public static SquadSetup Parse(IEnumerable<string> lines, string id)
        {
            var s = new SquadSetup { Id = id, Name = id };
            foreach (var raw in lines)
            {
                if (raw.StartsWith("#")) continue; int eq = raw.IndexOf('='); if (eq < 1) continue;
                string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1);
                if (k == "name") { var n = CleanName(v); if (n.Length > 0) s.Name = n; continue; }
                int dot = k.IndexOf('.'); if (dot < 1) continue; string who = k.Substring(0, dot), what = k.Substring(dot + 1);
                if (who == "you")
                {
                    if (what == "look") { s.YourGear = v; continue; }
                    if (what == "build") { s.YourBuilds.Add(v); continue; }
                    int slot = Array.IndexOf(Presets.SlotKeys, what); if (slot < 0) continue;
                    if (s.Yours == null) s.Yours = new LoadoutPreset(); s.Yours.Stored[slot] = true; s.Yours.Items[slot] = Item(v); continue;
                }
                int place; if (!int.TryParse(who, out place) || place < 1 || place > SquadSetup.Places) continue; place--;
                if (what == "soldier")
                {
                    SquadKind kind; try { kind = (SquadKind)Enum.Parse(typeof(SquadKind), v.Trim(), true); } catch { continue; }
                    if (!Kinds.Contains(kind)) continue;
                    s.Mates[place] = null; s.Mates[place] = new SquadSoldier(kind != SquadKind.Rifleman && s.Has(kind) ? SquadKind.Rifleman : kind); continue;
                }
                if (s.Mates[place] == null) continue;
                if (what == "build") { s.Mates[place].Build = v.Trim(); continue; }
                int j = Array.IndexOf(ItemKeys, what); if (j >= 0) s.Mates[place].Items[j] = Item(v);
            }
            return s;
        }

        // The same soldiers with the same things. A squad that says nothing about you fits whatever you carry, and gear doesn't count: only
        // battles use it. A squad from before the weapon on your back says nothing about that one.
        static readonly string[] battleOnly = { "you.gear1=", "you.gear2=", "you.gear3=" };
        public static bool Same(SquadSetup a, SquadSetup b)
        {
            if (a == null || b == null) return false; Func<string, bool> mates;
            mates = x => x.Length > 1 && char.IsDigit(x[0]) && !x.Substring(1).StartsWith(".gear=");
            a = Gather(a.Clone()); b = Gather(b.Clone());
            if (!Lines(a).Where(mates).SequenceEqual(Lines(b).Where(mates))) return false; if (a.Yours == null || b.Yours == null) return true;
            bool back = a.Yours.Stored[Presets.Back] && b.Yours.Stored[Presets.Back];
            Func<string, bool> you = x => x.StartsWith("you.") && !battleOnly.Any(x.StartsWith) && (back || !x.StartsWith("you.back="));
            return Lines(a).Where(you).SequenceEqual(Lines(b).Where(you));
        }

        // ---------- names ----------
        public static string CleanName(string n) { n = Clean(n).Trim(); return n.Length > MaxName ? n.Substring(0, MaxName).Trim() : n; }
        public static string UniqueName(string wanted, IEnumerable<SquadSetup> all, string except = null)
        {
            var taken = new HashSet<string>(all.Where(x => x.Id != except).Select(x => x.Name.ToLowerInvariant())); string n = CleanName(wanted); if (n.Length == 0) n = "My squad";
            if (!taken.Contains(n.ToLowerInvariant())) return n;
            for (int k = 2; ; k++) { string tail = " " + k, c = (n.Length + tail.Length > MaxName ? n.Substring(0, MaxName - tail.Length).Trim() : n) + tail; if (!taken.Contains(c.ToLowerInvariant())) return c; }
        }
        public static string NewId(string name, IEnumerable<string> taken)
        {
            var t = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase); string id = new string(CleanName(name).ToLowerInvariant().Select(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' ? c : '-').ToArray()).Trim('-');
            if (id.Length == 0) id = "squad"; string u = id; for (int k = 2; t.Contains(u); k++) u = id + "-" + k; return u;
        }

        // "You and 3 soldiers", "Only you".
        public static string Size(int mates) { return mates == 0 ? "Only you" : mates == 1 ? "You and 1 soldier" : "You and " + mates + " soldiers"; }
    }
}
