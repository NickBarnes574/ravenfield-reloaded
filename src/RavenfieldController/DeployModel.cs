// UX-04 B1 (0.82.1): the deployment workspace's rules, Unity-free so tests/run.sh checks them (tests/DeployTests.cs).
// Deploy.cs reads the game into SpawnFacts / DeployFacts and draws what this returns. Native rules stay native:
// eligibility is SpawnModel.CanDeploy (owner is your team, contested included); the destination with nothing
// chosen is the game's own default (MinimapUi.SelectedSpawnPoint); the deploy click itself is the game's.
// Spec: docs/ux/UX-04/package (revision 2), decisions D1-D4 approved by Nick 13 Dec.
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // Regions of the deployment workspace, in LT/RT order (D1).
    internal enum DeployRegion { Presets, Map, List, Loadout }

    // One spawn point as the workspace sees it.
    internal class DeployPoint
    {
        public string Id = "";        // stable identity (letter + name); survives list rebuilds
        public string Letter = "", Name = "";
        public SpawnFacts Facts = new SpawnFacts();
        public bool Active = true;    // the game has it enabled
        public float X, Z;            // world position (ground plane): nearest-point fallback
    }

    // How a list row or map marker shows (focus and confirmed selection are independent, spec 6.1.1 / D2).
    internal struct PointLook
    {
        public bool Focused, Selected, Available;
        public bool Warning;          // contested: deployable, with a warning (D3)
        public string Reason;         // why not available (null when available)
    }

    internal class DeployFacts
    {
        public bool CanPick = true;               // MinimapUi.playerCanSelectSpawnPoint
        public bool Alive;                        // deploying while alive = respawn (asks first)
        public bool SpecOps;                      // Spec Ops: briefing instead of the list, no spawn points
        public bool CoopBlocking;                 // co-op loading barrier holds the first deploy
        public bool PickerOpen, ModalOpen, Paused, BattlePlanTab, Typing;
        public string ConfirmedId;                // the point the player chose (null = none)
        public string DefaultId;                  // the game's default destination (null = none)
        // 0.82.12 (Nick: losing a point or pressing respawn lost his place): the point the player last deployed at,
        // remembered by us (the game clears its selection after a spawn), and where it is.
        public string PreferredId;
        public bool ConfirmedFresh;               // ConfirmedId was picked after that deploy (not left over)
        public bool HasPreferredPos;
        public float PreferredX, PreferredZ;
    }

    internal static class DeployModel
    {
        // ---------- list contents ----------

        // The spawn list: friendly points only (D3: enemy and neutral stay on the map, never as actions), in letter
        // order. Inactive points are left out.
        public static List<DeployPoint> ListPoints(IEnumerable<DeployPoint> all)
        {
            return all.Where(p => p != null && p.Active && p.Facts.Owner == p.Facts.PlayerTeam)
                      .OrderBy(p => p.Letter.Length).ThenBy(p => p.Letter, System.StringComparer.Ordinal).ToList();
        }

        public static string Id(string letter, string name) => (letter ?? "") + "|" + (name ?? "");

        // ---------- states ----------

        public static PointLook Look(DeployPoint p, string focusedId, string destinationId, bool canPick)
        {
            var l = new PointLook();
            l.Focused = p.Id == focusedId;
            l.Selected = p.Id == destinationId;
            bool own = SpawnModel.CanDeploy(p.Facts);
            l.Available = own && canPick && p.Active;
            l.Warning = own && p.Facts.Contested;
            l.Reason = l.Available ? null : !p.Active ? "Not available" : !own ? (p.Facts.Owner < 0 ? "Neutral" : "Enemy held") : "Spawn choice locked";
            return l;
        }

        // Second line of a list row: "Ready", "Contested · deployable", "Front line · 2 vehicles".
        public static string RowStatus(SpawnFacts f)
        {
            var parts = new List<string>();
            if (f.Owner != f.PlayerTeam) parts.Add(f.Owner < 0 ? "Neutral" : "Enemy held");
            else if (f.Contested) parts.Add("Contested · deployable");
            else parts.Add(f.FrontLine ? "Front line" : "Ready");
            int n = f.Vehicles.Count;
            if (n > 0 && f.Owner == f.PlayerTeam) parts.Add(n == 1 ? "1 vehicle" : n + " vehicles");
            return string.Join(" · ", parts.ToArray());
        }

        // ---------- destination ----------

        // Where Deploy sends you: the confirmed point while it is still eligible, else the game's default. A
        // confirmed point that became ineligible is never swapped silently: Lost says so and blocks deploy (D3).
        public static string Destination(IList<DeployPoint> list, DeployFacts f, out bool lost)
        {
            lost = false;
            if (f.ConfirmedId != null)
            {
                var c = list.FirstOrDefault(p => p.Id == f.ConfirmedId);
                if (c != null && SpawnModel.CanDeploy(c.Facts) && c.Active) return c.Id;
                lost = true;
                return null;
            }
            if (f.DefaultId != null && list.Any(p => p.Id == f.DefaultId)) return f.DefaultId;
            return null;
        }

        // ---------- initial focus ----------

        // The list row focused when ordinary deployment opens: the destination, else the first available row.
        // -1 = no row (Spec Ops, or no eligible point): the screen focuses its first available action.
        public static int InitialRow(IList<DeployPoint> list, DeployFacts f)
        {
            if (f.SpecOps || list.Count == 0) return -1;
            bool lost;
            string dest = Destination(list, f, out lost);
            // A live choice (still deployable) wins; otherwise the point he last deployed at, if still available.
            if (dest != null && f.ConfirmedId != null && (f.ConfirmedFresh || f.PreferredId == null)) for (int i = 0; i < list.Count; i++) if (list[i].Id == dest) return i;
            if (f.PreferredId != null)
                for (int i = 0; i < list.Count; i++)
                    if (list[i].Id == f.PreferredId && list[i].Active && Look(list[i], null, null, f.CanPick).Available) return i;
            // That point was lost: the available point nearest to it, so he stays where he was fighting.
            if (f.HasPreferredPos && (lost || f.PreferredId != null))
            {
                int best = -1; float bd = float.MaxValue;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!list[i].Active || !Look(list[i], null, null, f.CanPick).Available) continue;
                    float dx = list[i].X - f.PreferredX, dz = list[i].Z - f.PreferredZ, d = dx * dx + dz * dz;
                    if (d < bd) { bd = d; best = i; }
                }
                if (best >= 0) return best;
            }
            for (int i = 0; i < list.Count; i++) if (list[i].Id == dest) return i;
            for (int i = 0; i < list.Count; i++) if (Look(list[i], null, null, f.CanPick).Available) return i;
            return -1;
        }

        // ---------- regions (D1) ----------

        // Regions LT/RT cycle through, in screen order (0.82.3, Nick's review: PRESETS | BATTLEFIELD | SPAWN POINTS
        // across, YOUR LOADOUT below; RT moves right). The map is skipped when it offers nothing to do there (Spec Ops,
        // no points on it); the list is skipped when it has no rows (Spec Ops shows its briefing there instead).
        public static List<DeployRegion> Regions(int listRows, bool loadoutShown, int mapPoints, bool specOps, bool presetsShown = false)
        {
            var r = new List<DeployRegion>();
            if (presetsShown) r.Add(DeployRegion.Presets);
            if (!specOps && mapPoints > 0) r.Add(DeployRegion.Map);
            if (listRows > 0 || specOps) r.Add(DeployRegion.List);
            if (loadoutShown) r.Add(DeployRegion.Loadout);
            return r;
        }

        public static DeployRegion? Cycle(IList<DeployRegion> regions, DeployRegion? cur, int dir)
        {
            if (regions.Count == 0) return null;
            int i = cur.HasValue ? regions.IndexOf(cur.Value) : -1;
            int n = InteractionModel.CycleRegion(i, regions.Count, dir);
            return n < 0 ? (DeployRegion?)null : regions[n];
        }

        // ---------- deploy gate (D4) ----------

        // Whether the Menu/Start shortcut may act on the deployment workspace at all: never through a picker, a
        // dialog or other Reloaded screen, the pause menu, the Battle Plan tab or a text field (no leaks).
        public static bool ShortcutOwned(DeployFacts f) => !f.PickerOpen && !f.ModalOpen && !f.Paused && !f.BattlePlanTab && !f.Typing;

        // Why deploy is blocked right now, or null when the game's deploy may be called. The game still applies
        // its own wave timer after the click; the alive respawn confirm and the co-op barrier stay in DeployPatches.
        public static string Blocked(IList<DeployPoint> list, DeployFacts f)
        {
            if (f.SpecOps) return null;   // Spec Ops inserts at the mode's point (READY), no spawn list
            bool lost;
            string dest = Destination(list, f, out lost);
            if (lost) return "Your spawn point was lost. Choose another";
            if (dest == null) return "No spawn point available";
            return null;
        }

        // Primary button label: "DEPLOY AT F", "RESPAWN AT F", "DEPLOY" (Spec Ops), "CHOOSE A SPAWN POINT".
        public static string PrimaryLabel(IList<DeployPoint> list, DeployFacts f)
        {
            string verb = f.Alive ? "RESPAWN" : "DEPLOY";
            if (f.SpecOps) return verb;
            bool lost;
            string dest = Destination(list, f, out lost);
            var p = dest != null ? list.FirstOrDefault(x => x.Id == dest) : null;
            if (p == null) return list == null || list.Count == 0 ? "NO SPAWN AVAILABLE" : "CHOOSE A SPAWN POINT";
            return verb + " AT " + p.Letter;
        }

        // Summary panel line under the destination's name.
        public static string Summary(IList<DeployPoint> list, DeployFacts f)
        {
            string blocked = Blocked(list, f);
            if (blocked != null) return blocked;
            if (f.SpecOps) return "Squad inserts at the mission start";
            return f.ConfirmedId == null ? "Default spawn point, or choose one in the list" : "Ready to deploy";
        }
    }
    // Deployment refinement (13 Dec proposal): the shared tactical icon registry ids (art in assets/icons/loadout and
    // assets/icons/vehicle, loaded through Icons like the Lucide set) and the rules that pick them. Ids are stable:
    // presets store them ("icon=loadout.recon"), so never rename one.
    internal sealed class VehicleTile { public string Id = "", Label = ""; public int Count; }
    internal sealed class VehicleSummary
    {
        public readonly List<VehicleTile> Tiles = new List<VehicleTile>();
        public int OverflowTypes, OverflowCount, Total;
        public List<VehicleTile> All = new List<VehicleTile>();   // every category, for the mouse tooltip
        public string TotalText => Total + " total";
    }

    internal static class TacticalIcons
    {
        public const string CustomLoadout = "loadout.custom", OtherVehicle = "vehicle.other";
        // The picker's order (visual 04): four per row.
        public static readonly string[] LoadoutIds = {
            "loadout.assault", "loadout.recon", "loadout.medic", "loadout.support",
            "loadout.engineer", "loadout.anti_tank", "loadout.demolition", "loadout.heavy",
            "loadout.special_ops", "loadout.squad_leader", "loadout.pilot", "loadout.crewman",
            "loadout.scout", "loadout.marksman", "loadout.custom", "loadout.infantry" };

        // Proposal 7 order: ground transport, APC/IFV, tank, fixed wing, transport heli, attack heli, boat, other.
        public static readonly string[] VehicleIds = {
            "vehicle.transport", "vehicle.apc_ifv", "vehicle.tank", "vehicle.attack_plane",
            "vehicle.transport_heli", "vehicle.attack_heli", "vehicle.boat", OtherVehicle };

        // A stored id, or the generic Custom icon for none / unknown (old presets, typos, removed art).
        public static string Loadout(string id) => id != null && System.Array.IndexOf(LoadoutIds, id) >= 0 ? id : CustomLoadout;

        // "loadout.anti_tank" -> "Anti Tank", "vehicle.apc_ifv" -> "APC / IFV".
        public static string Label(string id)
        {
            if (id == "vehicle.apc_ifv") return "APC / IFV";
            if (id == "vehicle.attack_plane") return "Plane";
            if (id == "vehicle.transport") return "Light vehicle";
            if (string.IsNullOrEmpty(id)) return "";
            int dot = id.IndexOf('.');
            var words = id.Substring(dot + 1).Split('_');
            for (int i = 0; i < words.Length; i++) if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }

        // One word for the ring of the icon wheels.
        public static string Word(string id)
        {
            switch (id)
            {
                case "vehicle.transport": return "Car";
                case "vehicle.apc_ifv": return "APC";
                case "vehicle.tank": return "Tank";
                case "vehicle.attack_plane": return "Plane";
                case "vehicle.transport_heli": return "Helicopter";
                case "vehicle.attack_heli": return "Gunship";
                case "vehicle.boat": return "Boat";
                default: return "Vehicle";
            }
        }

        // The game's VehicleSpawner.VehicleSpawnType (11 values in EA41). Modded vehicles are placed in these same
        // slots by team files, so the type is the classification; anything else (a future value) is Other.
        public static string VehicleCategory(string spawnType)
        {
            switch (spawnType)
            {
                case "Jeep": case "JeepMachineGun": case "Quad": return "vehicle.transport";
                case "Apc": return "vehicle.apc_ifv";
                case "Tank": return "vehicle.tank";
                case "AttackPlane": case "BomberPlane": return "vehicle.attack_plane";
                case "TransportHelicopter": return "vehicle.transport_heli";
                case "AttackHelicopter": return "vehicle.attack_heli";
                case "Rhib": case "AttackBoat": return "vehicle.boat";
                default: return OtherVehicle;
            }
        }

        // Up to maxTiles categories show; with more, maxTiles - 1 show plus "+N TYPES" (N = categories left out).
        // Total always counts every vehicle, the hidden categories included.
        public static VehicleSummary Summarize(IEnumerable<string> spawnTypes, int maxTiles = 5)
        {
            var s = new VehicleSummary();
            var counts = new Dictionary<string, int>();
            if (spawnTypes != null)
                foreach (var t in spawnTypes) { var c = VehicleCategory(t); int n; counts.TryGetValue(c, out n); counts[c] = n + 1; s.Total++; }
            foreach (var id in VehicleIds)
            {
                int n;
                if (counts.TryGetValue(id, out n)) s.All.Add(new VehicleTile { Id = id, Label = Label(id), Count = n });
            }
            int show = s.All.Count <= maxTiles ? s.All.Count : System.Math.Max(0, maxTiles - 1);
            for (int i = 0; i < s.All.Count; i++)
            {
                if (i < show) s.Tiles.Add(s.All[i]);
                else { s.OverflowTypes++; s.OverflowCount += s.All[i].Count; }
            }
            return s;
        }

        // "Tank ×2  ·  Plane ×1": the mouse tooltip / accessible text for every category.
        public static string Describe(VehicleSummary s) =>
            s.All.Count == 0 ? "No vehicles available" : string.Join("  ·  ", s.All.Select(t => t.Label + " ×" + t.Count).ToArray());
    }

    // Spawn list viewport (proposal 5): fixed rows, offset clamped, focused row kept in view, chevrons and a
    // proportional thumb only when rows overflow.
    internal struct ListView
    {
        public int Offset, Visible, Count;
        public bool Up => Offset > 0;
        public bool Down => Offset + Visible < Count;
        public bool Overflow => Count > Visible;
        public int Below => System.Math.Max(0, Count - Offset - Visible);
        public int Above => Offset;
        public float ThumbSize => Count <= 0 ? 1f : System.Math.Min(1f, Visible / (float)Count);
        public float ThumbStart => Count <= Visible ? 0f : Offset / (float)Count;

        public static ListView Make(int count, int visible, int offset, int keepIndex)
        {
            var v = new ListView { Count = System.Math.Max(0, count), Visible = System.Math.Max(1, visible) };
            int max = System.Math.Max(0, v.Count - v.Visible);
            if (keepIndex >= 0 && keepIndex < v.Count)
            {
                if (keepIndex < offset) offset = keepIndex;
                else if (keepIndex >= offset + v.Visible) offset = keepIndex - v.Visible + 1;
            }
            v.Offset = System.Math.Min(System.Math.Max(0, offset), max);
            return v;
        }
    }
}
