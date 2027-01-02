// Saved loadout presets (v0.50), pure model, no Unity: the preset file format, army association keys,
// checking a preset against what is installed and allowed now (slot by slot), filters, and the plan for
// applying one. Applying never changes the saved preset: unavailable slots keep the current item and
// a preset whose weapons are gone (removed pack, Workshop item) stays saved, naming what is missing.
// The game side (PresetsScreen.cs) supplies the weapon catalog and does the picks. Covered by
// tests/PresetTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RavenfieldController
{
    // One saved weapon: name plus where it came from, so a missing one can be named and matched again
    // when its pack comes back. Matching is exact (name and Workshop ID); nothing is substituted.
    internal sealed class PresetItem
    {
        public string Name = "", Pack = "", WorkshopId = "";
        public PresetItem Clone() => (PresetItem)MemberwiseClone();
        public bool SameAs(PresetItem o) => o != null && o.Name == Name && o.WorkshopId == WorkshopId;
    }

    internal sealed class LoadoutPreset
    {
        public const int SlotCount = 8;
        public string Id = "", Name = "", ArmyKey = "", ArmyLabel = "";
        // Cosmetic icon id from TacticalIcons ("loadout.recon"); "" = none stored (shows loadout.custom). Optional
        // "icon=" line: older builds ignore it, older files simply have none.
        public string Icon = "";
        // Per slot: Stored = the preset sets this slot; Items[i] null = NOTHING. Extra slots (grenade,
        // binoculars) are only stored when they were switched on at save time.
        public readonly PresetItem[] Items = new PresetItem[SlotCount];
        public readonly bool[] Stored = new bool[SlotCount];
        public bool Global => ArmyKey.Length == 0;

        public LoadoutPreset Clone()
        {
            var p = new LoadoutPreset { Id = Id, Name = Name, ArmyKey = ArmyKey, ArmyLabel = ArmyLabel, Icon = Icon };
            for (int i = 0; i < SlotCount; i++) { p.Items[i] = Items[i] != null ? Items[i].Clone() : null; p.Stored[i] = Stored[i]; }
            return p;
        }
    }

    // A weapon that exists in this game session, as the resolver sees it.
    internal sealed class PresetWeapon
    {
        public string Name = "", Pack = "", WorkshopId = "";
        public SlotKind Kind;
        public bool Allowed = true;          // the player's team rules allow it
        public string NotAllowedReason = "";
        public bool Grenade, Binoculars;     // fits the mod's extra slots
        public bool Launcher;                // anti-tank: comes with a job in Spec Ops, never as a second weapon
        public bool Light;                   // but this launcher is small enough for anyone
        public object Ref;
    }

    internal enum PresetSlotState { Ok, Equipped, Empty, Restricted, Missing, NotSaved }

    internal sealed class ResolvedSlot
    {
        public PresetSlotState State;
        public string Reason = "";
        public PresetWeapon Weapon;          // set for Ok / Equipped / Restricted
        public bool Available => State == PresetSlotState.Ok || State == PresetSlotState.Equipped || State == PresetSlotState.Empty;
        public bool Unavailable => State == PresetSlotState.Restricted || State == PresetSlotState.Missing;
    }

    internal sealed class PresetCheck
    {
        public readonly ResolvedSlot[] Slots = new ResolvedSlot[LoadoutPreset.SlotCount];
        public int UnavailableCount => Slots.Count(s => s.Unavailable);
        public int AvailableCount => Slots.Count(s => s.Available);
        public bool Compatible => UnavailableCount == 0;
        // In use: every slot the preset sets already holds that item.
        public bool InUse => Slots.All(s => s.State == PresetSlotState.NotSaved || s.State == PresetSlotState.Equipped);
    }

    internal enum PresetFilter { All, Compatible, ThisArmy }

    internal enum PresetNameState { Ok, Empty, Duplicate }

    // UX-04d: the one save form's choices (name, cosmetic icon, availability, army default). Equipment is not part
    // of the form: it comes from the current loadout or the preset being duplicated.
    internal sealed class PresetForm
    {
        public string Name = "", Icon = "";
        public bool ForArmy, Default;
        public PresetForm Clone() => (PresetForm)MemberwiseClone();
        public bool SameAs(PresetForm o) => o != null && o.Name == Name && o.Icon == Icon && o.ForArmy == ForArmy && o.Default == Default;
    }

    internal static class Presets
    {
        public const int Primary = 0, Secondary = 1, Gear1 = 2, Gear2 = 3, Gear3 = 4, Grenade = 5, Binoculars = 6, Back = 7;
        public static readonly string[] SlotKeys = { "primary", "secondary", "gear1", "gear2", "gear3", "grenade", "binoculars", "back" };

        // The slots you have now. three = Spec Ops: no gear, a second weapon on your back instead. What the others hold stays saved.
        public static bool SlotOn(int slot, bool grenade, bool binoculars, bool three)
        {
            if (slot == Grenade) return grenade; if (slot == Binoculars) return binoculars;
            return slot == Back ? three : !three || slot < Gear1;
        }
        public const string NothingValue = "-";
        public const int MaxName = 32;

        public static string SlotTitle(int slot, bool large, bool three = false)
        {
            if (three && slot == Secondary) return "HANDGUN";
            switch (slot)
            {
                case Back: return "SECONDARY";
                case Primary: return "PRIMARY";
                case Secondary: return "SECONDARY";
                case Gear1: return "GEAR 3";
                case Gear2: return large ? "LARGE GEAR 4+5" : "GEAR 4";
                case Gear3: return "GEAR 5";
                case Grenade: return "GRENADE";
                default: return "BINOCULARS";
            }
        }

        // ---------- army association ----------
        // Ravenfield has no permanent army ID. In order: the team file it was loaded from, a custom team
        // name, then the side for the default EAGLE / RAVEN teams.
        public static string ArmyKey(string teamFile, string teamName, string defaultName, int side)
        {
            if (!string.IsNullOrEmpty(teamFile)) return "file:" + teamFile.Trim().ToLowerInvariant();
            string n = (teamName ?? "").Trim();
            if (n.Length > 0 && !string.Equals(n, defaultName, StringComparison.OrdinalIgnoreCase)) return "name:" + n.ToLowerInvariant();
            return "side:" + side;
        }

        public static string ArmyLabel(string teamFile, string teamName)
        {
            string n = (teamName ?? "").Trim().ToUpperInvariant();
            if (!string.IsNullOrEmpty(teamFile) && !string.Equals(teamFile.Trim(), n, StringComparison.OrdinalIgnoreCase))
                return n.Length > 0 ? n + " (" + teamFile.Trim() + ")" : teamFile.Trim();
            return n;
        }

        public static string AssociationText(LoadoutPreset p) => p.Global ? "All armies" : (p.ArmyLabel.Length > 0 ? p.ArmyLabel : "One army");

        // ---------- checking ----------
        // find: the installed weapon with exactly this name and Workshop ID (null if none). current: the
        // items in the slots now (null = nothing), compared by reference.
        public static PresetCheck Check(LoadoutPreset p, Func<PresetItem, PresetWeapon> find, object[] current, bool grenadeOn, bool binocularsOn, bool three = false)
        {
            var c = new PresetCheck();
            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                var r = new ResolvedSlot();
                c.Slots[i] = r;
                object cur = current != null && i < current.Length ? current[i] : null;
                bool slotOn = SlotOn(i, grenadeOn, binocularsOn, three);
                if (!p.Stored[i] || !slotOn) { r.State = PresetSlotState.NotSaved; r.Reason = p.Stored[i] ? "Slot switched off" : "Not saved"; continue; }
                var it = p.Items[i];
                if (it == null) { r.State = cur == null ? PresetSlotState.Equipped : PresetSlotState.Empty; continue; }
                var w = find(it);
                if (w == null) { r.State = PresetSlotState.Missing; r.Reason = MissingReason(it); continue; }
                r.Weapon = w;
                if (!Fits(i, w)) { r.State = PresetSlotState.Restricted; r.Reason = "Doesn't fit this slot now"; continue; }
                if (!w.Allowed) { r.State = PresetSlotState.Restricted; r.Reason = w.NotAllowedReason.Length > 0 ? w.NotAllowedReason : "Not allowed for this army"; continue; }
                r.State = cur != null && ReferenceEquals(cur, w.Ref) ? PresetSlotState.Equipped : PresetSlotState.Ok;
            }
            return c;
        }

        static string MissingReason(PresetItem it)
        {
            if (it.WorkshopId.Length > 0) return "Not installed (" + (it.Pack.Length > 0 ? it.Pack + ", " : "") + "Workshop " + it.WorkshopId + ")";
            return it.Pack.Length > 0 && it.Pack != "Vanilla" ? "Not installed (" + it.Pack + ")" : "Not installed";
        }

        public static bool Fits(int slot, PresetWeapon w)
        {
            if (slot == Grenade) return w.Grenade;
            if (slot == Binoculars) return w.Binoculars;
            if (slot == Back) return w.Kind == SlotKind.Primary && !w.Launcher || w.Light;
            if (slot == Gear1) return w.Kind == SlotKind.Gear;   // the game moves large gear out of gear 3
            return LoadoutRules.Eligible(slot, w.Kind);
        }

        public static string StateWord(PresetSlotState s)
        {
            switch (s)
            {
                case PresetSlotState.Ok: return "OK";
                case PresetSlotState.Equipped: return "Equipped";
                case PresetSlotState.Empty: return "Empty";
                case PresetSlotState.Restricted: return "Restricted";
                case PresetSlotState.Missing: return "Missing";
                default: return "Not saved";
            }
        }

        // One line under a preset's name: association, then its state (words, never color alone).
        public static string Summary(LoadoutPreset p, PresetCheck c, bool isDefault)
        {
            var parts = new List<string> { AssociationText(p) };
            if (isDefault) parts.Add("Default");
            if (c.InUse) parts.Add("In use");
            else if (c.Compatible) parts.Add("Compatible");
            else parts.Add(c.UnavailableCount + " unavailable");
            return string.Join("  ·  ", parts.ToArray());
        }

        // ---------- list ----------
        // Army default first, then by name. An association never hides a preset from All.
        public static List<LoadoutPreset> Filter(IEnumerable<LoadoutPreset> all, PresetFilter f, string armyKey, Func<LoadoutPreset, PresetCheck> check, string defaultId)
        {
            var l = all.Where(p =>
                f == PresetFilter.All ||
                (f == PresetFilter.ThisArmy && !p.Global && p.ArmyKey == armyKey) ||
                (f == PresetFilter.Compatible && check(p).Compatible)).ToList();
            return l.OrderBy(p => p.Id == defaultId ? 0 : 1).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
        }

        // The deploy screen's PRESETS column (0.82.3): the presets this army can use (all-army ones and its own),
        // in the manager's order (the army default first, then by name).
        public static List<LoadoutPreset> ForDeploy(IEnumerable<LoadoutPreset> all, string armyKey, string defaultId)
            => all.Where(p => p.Global || p.ArmyKey == armyKey)
                  .OrderBy(p => p.Id == defaultId ? 0 : 1).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();

        // Deploy LOADOUT PRESET selector (0.82.5): the card's two lines. active = index of the equipped preset, -1 = none.
        public static void SelectorText(int count, int active, string activeName, out string name, out string sub)
        {
            if (count == 0) { name = "No presets yet"; sub = "Save this loadout in Manage presets"; return; }
            if (active < 0) { name = "Custom loadout"; sub = count + (count == 1 ? " preset" : " presets") + "  ·  not saved"; return; }
            name = (activeName ?? "").ToUpperInvariant();
            sub = (active + 1) + " / " + count;
        }

        // LB (-1) / RB (+1) from the equipped preset, wrapping. From none: RB the first, LB the last. -1 = no presets.
        public static int StepIndex(int count, int active, int dir)
        {
            if (count <= 0) return -1;
            if (active < 0 || active >= count) return dir < 0 ? count - 1 : 0;
            return ((active + (dir < 0 ? -1 : 1)) % count + count) % count;
        }

        public static string FilterTitle(PresetFilter f) => f == PresetFilter.All ? "ALL PRESETS" : f == PresetFilter.Compatible ? "COMPATIBLE" : "THIS ARMY";

        // ---------- applying ----------
        // What the five game slots become: available preset items replace the current ones, unavailable
        // ones keep the current item. Large gear in gear 4 takes gear 5 as well (the game's rule), so a
        // preset gear 5 that can't fit next to a kept large item is reported as kept too.
        public static Loadout<T> Plan<T>(Loadout<T> current, PresetCheck c, Func<PresetWeapon, T> refOf, Func<T, SlotKind?> kindOf, List<int> kept) where T : class
        {
            var l = current.Clone();
            for (int i = Primary; i <= Gear3; i++)
            {
                var s = c.Slots[i];
                if (s.State == PresetSlotState.NotSaved) continue;
                if (!s.Available) { if (kept != null) kept.Add(i); continue; }
                Set(l, i, s.Weapon != null ? refOf(s.Weapon) : null);
            }
            if (LoadoutRules.IsLarge(kindOf(l.Gear2)) && l.Gear3 != null)
            {
                if (kept != null && c.Slots[Gear3].Available && c.Slots[Gear3].Weapon != null && !kept.Contains(Gear3)) kept.Add(Gear3);
                l.Gear3 = null;
            }
            return l;
        }

        static void Set<T>(Loadout<T> l, int slot, T v) where T : class
        {
            switch (slot)
            {
                case Primary: l.Primary = v; break;
                case Secondary: l.Secondary = v; break;
                case Gear1: l.Gear1 = v; break;
                case Gear2: l.Gear2 = v; break;
                default: l.Gear3 = v; break;
            }
        }

        // Confirm text: which slots keep the current item, and why.
        public static List<string> UnavailableLines(LoadoutPreset p, PresetCheck c, Func<int, string> currentName, bool three = false)
        {
            var lines = new List<string>();
            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                var s = c.Slots[i];
                if (!s.Unavailable) continue;
                lines.Add(SlotTitle(i, false, three) + ": " + p.Items[i].Name + "  -  " + s.Reason + ". Keeps " + currentName(i) + ".");
            }
            return lines;
        }

        // ---------- editing ----------
        // Puts an item (null = NOTHING) in a preset slot. Large gear in gear 4 takes gear 5 too, like the game.
        public static void SetSlot(LoadoutPreset p, int slot, PresetItem it, bool large)
        {
            p.Stored[slot] = true;
            p.Items[slot] = it != null ? it.Clone() : null;
            if (slot == Gear2 && large) { p.Stored[Gear3] = true; p.Items[Gear3] = null; }
        }

        // Which weapons the editor offers for a slot. Gear 5 can't be picked next to large gear in gear 4.
        public static bool EditorAccepts(int slot, PresetWeapon w, bool gear2Large)
        {
            if (slot == Gear3 && gear2Large) return false;
            if (slot == Gear3) return w.Kind == SlotKind.Gear;
            return Fits(slot, w);
        }

        public static bool SameContent(LoadoutPreset a, LoadoutPreset b) =>
            a != null && b != null && string.Join("\n", Lines(a).ToArray()) == string.Join("\n", Lines(b).ToArray());

        // ---------- names and ids ----------
        public static string CleanName(string n)
        {
            n = (n ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
            return n.Length > MaxName ? n.Substring(0, MaxName).Trim() : n;
        }

        public static string UniqueName(string wanted, IEnumerable<LoadoutPreset> all, string exceptId = null)
        {
            var names = new HashSet<string>(all.Where(p => p.Id != exceptId).Select(p => p.Name.ToLowerInvariant()));
            string n = CleanName(wanted);
            if (n.Length == 0) n = "Loadout";
            if (!names.Contains(n.ToLowerInvariant())) return n;
            // "Alpha 2" taken -> "Alpha 3", not "Alpha 2 2" (0.84.1, seen in the UX-04d shots).
            int start = 2, sp = n.LastIndexOf(' '), num;
            if (sp > 0 && int.TryParse(n.Substring(sp + 1), out num) && num >= 1 && num < 1000) { n = n.Substring(0, sp); start = num + 1; }
            for (int k = start; ; k++)
            {
                string c = n + " " + k;
                if (!names.Contains(c.ToLowerInvariant())) return c;
            }
        }

        // UX-04d: a name is checked, never silently changed. Empty after cleaning, or used by another preset
        // (case-insensitive; exceptId = the preset being renamed or edited) -> the form says so and SAVE asks.
        public static PresetNameState NameState(string name, IEnumerable<LoadoutPreset> all, string exceptId, out LoadoutPreset clash)
        {
            clash = null;
            string n = CleanName(name);
            if (n.Length == 0) return PresetNameState.Empty;
            clash = all.FirstOrDefault(p => p.Id != exceptId && string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase));
            return clash != null ? PresetNameState.Duplicate : PresetNameState.Ok;
        }

        // UX-04d single save form: the preset it saves. equipment = the slots to store (the current loadout, or the
        // preset being duplicated); replace = an existing preset the player chose to overwrite (its id, file and
        // default / last-used pointers stay; name, icon, availability and equipment become the form's). Otherwise a
        // new preset with a new id; the caller resolves a clashing name first (replace or UniqueName).
        public static LoadoutPreset FromForm(LoadoutPreset equipment, PresetForm f, string armyKey, string armyLabel, IEnumerable<LoadoutPreset> all, LoadoutPreset replace)
        {
            var list = all.ToList();
            var p = replace ?? new LoadoutPreset();
            p.Name = CleanName(f.Name);
            if (p.Name.Length == 0) p.Name = UniqueName("Loadout", list, replace != null ? replace.Id : null);
            if (replace == null) p.Id = NewId(p.Name, list.Select(x => x.Id));
            p.Icon = f.Icon ?? "";
            bool forArmy = f.ForArmy && !string.IsNullOrEmpty(armyKey);
            p.ArmyKey = forArmy ? armyKey : "";
            p.ArmyLabel = forArmy ? (armyLabel ?? "") : "";
            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                if (replace != null && equipment != null && !equipment.Stored[i]) continue;      // a slot you don't have now keeps what the preset says
                p.Items[i] = equipment != null && equipment.Items[i] != null ? equipment.Items[i].Clone() : null;
                p.Stored[i] = equipment != null && equipment.Stored[i];
            }
            return p;
        }

        // The form's DEFAULT switch for the player's army: on points the army's default at the preset; off clears it
        // only when it pointed at this preset (another preset's default is left alone).
        public static void ApplyDefault(PresetMemory m, string armyKey, string id, bool on)
        {
            if (m == null || string.IsNullOrEmpty(armyKey) || string.IsNullOrEmpty(id)) return;
            if (on) m.Defaults[armyKey] = id;
            else if (m.DefaultFor(armyKey) == id) m.Defaults.Remove(armyKey);
        }

        // File-safe id from the name, unique among the given ids.
        public static string NewId(string name, IEnumerable<string> ids)
        {
            var sb = new StringBuilder();
            foreach (char ch in (name ?? "").ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                if (sb.Length >= 24) break;
            }
            string b = sb.ToString().Trim('-');
            if (b.Length == 0) b = "loadout";
            var used = new HashSet<string>(ids);
            if (!used.Contains(b)) return b;
            for (int k = 2; ; k++) if (!used.Contains(b + "-" + k)) return b + "-" + k;
        }

        public static LoadoutPreset Duplicate(LoadoutPreset p, IEnumerable<LoadoutPreset> all)
        {
            var list = all.ToList();
            var d = p.Clone();
            d.Name = UniqueName(p.Name + " copy", list);
            d.Id = NewId(d.Name, list.Select(x => x.Id));
            return d;
        }

        // ---------- file format (key=value, like map lists) ----------
        public static List<string> Lines(LoadoutPreset p)
        {
            var l = new List<string> { "# Ravenfield: Reloaded loadout preset", "version=1", "name=" + p.Name };
            if (!string.IsNullOrEmpty(p.Icon)) l.Add("icon=" + p.Icon);
            if (!p.Global) { l.Add("army=" + p.ArmyKey); l.Add("armyLabel=" + p.ArmyLabel); }
            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                if (!p.Stored[i]) continue;
                var it = p.Items[i];
                l.Add("slot." + SlotKeys[i] + "=" + (it == null ? NothingValue : it.Name));
                if (it != null && it.Pack.Length > 0) l.Add("pack." + SlotKeys[i] + "=" + it.Pack);
                if (it != null && it.WorkshopId.Length > 0) l.Add("workshop." + SlotKeys[i] + "=" + it.WorkshopId);
            }
            return l;
        }

        public static LoadoutPreset Parse(IEnumerable<string> lines, string id)
        {
            var p = new LoadoutPreset { Id = id, Name = id };
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                if (k == "name") p.Name = CleanName(v);
                else if (k == "army") p.ArmyKey = v;
                else if (k == "armyLabel") p.ArmyLabel = v;
                else if (k == "icon") p.Icon = v;   // kept as written, even unknown: TacticalIcons.Loadout shows Custom
                else
                {
                    int dot = k.IndexOf('.');
                    if (dot < 0) continue;
                    int slot = Array.IndexOf(SlotKeys, k.Substring(dot + 1));
                    if (slot < 0) continue;
                    string kind = k.Substring(0, dot);
                    if (kind == "slot")
                    {
                        p.Stored[slot] = true;
                        p.Items[slot] = v == NothingValue || v.Length == 0 ? null : new PresetItem { Name = v };
                    }
                    else if (kind == "pack" && p.Items[slot] != null) p.Items[slot].Pack = v;
                    else if (kind == "workshop" && p.Items[slot] != null) p.Items[slot].WorkshopId = v;
                }
            }
            return p;
        }
    }

    // Defaults per army and the last preset used per army (one small state file).
    internal sealed class PresetMemory
    {
        public readonly Dictionary<string, string> Defaults = new Dictionary<string, string>();
        public readonly Dictionary<string, string> LastUsed = new Dictionary<string, string>();

        public string DefaultFor(string army) { string id; return army != null && Defaults.TryGetValue(army, out id) ? id : null; }
        public string LastFor(string army) { string id; return army != null && LastUsed.TryGetValue(army, out id) ? id : null; }

        // A deleted preset leaves no default or last-used pointer behind.
        public void Forget(string id)
        {
            foreach (var k in Defaults.Where(kv => kv.Value == id).Select(kv => kv.Key).ToList()) Defaults.Remove(k);
            foreach (var k in LastUsed.Where(kv => kv.Value == id).Select(kv => kv.Key).ToList()) LastUsed.Remove(k);
        }

        public List<string> Lines()
        {
            var l = new List<string> { "# Ravenfield: Reloaded loadout preset defaults and last used, per army", "version=1" };
            foreach (var kv in Defaults.OrderBy(k => k.Key, StringComparer.Ordinal)) l.Add("default=" + kv.Key + "|" + kv.Value);
            foreach (var kv in LastUsed.OrderBy(k => k.Key, StringComparer.Ordinal)) l.Add("last=" + kv.Key + "|" + kv.Value);
            return l;
        }

        public static PresetMemory Parse(IEnumerable<string> lines)
        {
            var m = new PresetMemory();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith("#") || eq < 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                int bar = v.LastIndexOf('|');
                if (bar <= 0 || bar == v.Length - 1) continue;
                if (k == "default") m.Defaults[v.Substring(0, bar)] = v.Substring(bar + 1);
                else if (k == "last") m.LastUsed[v.Substring(0, bar)] = v.Substring(bar + 1);
            }
            return m;
        }
    }
}
