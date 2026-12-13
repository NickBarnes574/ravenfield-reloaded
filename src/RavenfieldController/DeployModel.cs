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
            if (p == null) return "CHOOSE A SPAWN POINT";
            return verb + " AT " + p.Letter;
        }

        // Summary panel line under the destination's name.
        public static string Summary(IList<DeployPoint> list, DeployFacts f)
        {
            string blocked = Blocked(list, f);
            if (blocked != null) return blocked;
            if (f.SpecOps) return "Squad inserts at the mission start";
            return f.ConfirmedId == null ? "Default spawn point (A on a row to choose)" : "Ready to deploy";
        }
    }
}
