// SO-01a Enhanced Spec Ops capability probe: pure eligibility rules (no Unity, unit tested in tests/So01ProbeTests.cs).
// The probe only READS native Spec Ops facts and runs them through these rules to report which MVP encounters
// (outpost garrison, extra infantry patrol, marksman/observer, foot QRF) a map would support and why others are skipped.
// Every number here is a PROVISIONAL balancing value (Nick, 14 Dec): the probe results decide the SO-01b values.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal class So01Flag
    {
        public int Index;
        public string Name = "";
        public bool Active = true;
        public bool IsScenario;
        public string ScenarioType = "";
        public int ContainerPoints;          // map-authored spawn positions under spawnpointContainer (0 = none)
        public float NavmeshGap = -1f;       // worst distance (m) from a sampled spawn position to the infantry navmesh; -1 = unknown
        public bool LandToScenario;          // native HasLandConnection to at least one scenario flag
        public float DistInsertion;          // ground distance to the insertion point (m)
        public float DistScenario;           // ground distance to the nearest scenario flag (m), 0 when it is one
        public int Turrets;                  // TurretSpawners assigned to the flag
        public int TurretsActive;            // of those, active for the defending team right now
        public int Lzs;                      // helicopter landing zones near the flag
    }

    internal class So01Loop
    {
        public string Type = "";             // Infantry / Car / Boat (PathfindingBox.Type name)
        public int Points;
        public float Length;                 // closed loop length (m)
        public float StartDistInsertion = 99999f;  // ground distance from insertion to the native patrol start (farthest waypoint)
    }

    internal class So01Mission
    {
        public bool TinyMap;
        public bool Coop;
        public int NativeDefendersAlive;     // defending-team actors alive when the probe ran (native scenarios + patrols + mutators)
        public int ArmyFarSniper;            // defending-army AI weapons with distance Far and role Sniper
        public int ArmyFar;                  // defending-army AI weapons with distance Far (any role)
        public int ArmyAttackHelis;          // entries in the defending army's AttackHelicopter slot
    }

    internal class So01Verdict
    {
        public string Encounter = "";        // garrison / patrol / marksman / observer / qrf-source
        public string Target = "";           // flag name or loop
        public bool Eligible;
        public string Reason = "";           // why not (or a note when eligible)
        public override string ToString() { return (Eligible ? "ELIGIBLE " : "skip     ") + Encounter + " @ " + Target + (Reason != "" ? "  (" + Reason + ")" : ""); }
    }

    internal class So01Preview
    {
        public int Budget;                   // extra defenders Light density may add on this map (live budget at probe time)
        public int Garrisons;
        public int Patrols;
        public int ExtraBots;
        public string Marksman = "";
        public string Note = "";
    }

    internal static class So01ProbeModel
    {
        // Provisional values (SO-01 doc sec 2 and 3; Nick: "treat caps as provisional").
        public const float InsertionClear = 150f;     // no encounter this close to insertion
        public const float QrfMinInsertion = 200f;    // a QRF source flag must be at least this far from insertion
        public const float RelevantRange = 600f;      // flags farther than this from every scenario are used last
        public const float NavmeshTolerance = 3f;     // a spawn position this close to the infantry navmesh is preferred
        public const int GarrisonBots = 3;
        public const int PatrolBots = 4;
        public const int MaxExtraPatrols = 2;
        public const int LightExtra = 6;              // Light density: at most this many extra defenders
        public const int CapSingle = 56;              // total living defender cap, single player (was 40 until 0.85.20.21: long native missions start with 31-37 defenders, which left Enhanced no room)
        public const int CapCoop = 32;                // total living defender cap, co-op host

        public static bool Far(So01Flag f) { return f.DistScenario > RelevantRange; }

        public static So01Verdict Garrison(So01Flag f)
        {
            var v = new So01Verdict { Encounter = "garrison", Target = f.Name };
            if (!f.Active) v.Reason = "flag inactive";
            else if (f.IsScenario) v.Reason = "native objective flag (" + f.ScenarioType + ")";
            else if (f.DistInsertion < InsertionClear) v.Reason = "within " + InsertionClear + " m of insertion (" + f.DistInsertion.ToString("0") + " m)";
            else if (!f.LandToScenario) v.Reason = "no land connection to an objective flag";
            else
            {
                v.Eligible = true;
                var notes = new List<string>();
                // Nick 25 Dec: any flag soldiers can spawn at in Battle, inside buildings too. Battle checks neither of these.
                if (f.NavmeshGap > NavmeshTolerance) notes.Add("some spawn positions " + f.NavmeshGap.ToString("0.0") + " m off the infantry navmesh");
                if (Far(f)) notes.Add("far from every objective (" + f.DistScenario.ToString("0") + " m): only after the closer flags");
                if (f.ContainerPoints == 0) notes.Add("no authored spawn positions, native random capture-zone points");
                if (f.TurretsActive > 0) notes.Add(f.TurretsActive + " active turret(s) to man");
                v.Reason = string.Join("; ", notes.ToArray());
            }
            return v;
        }

        public static So01Verdict QrfSource(So01Flag f)
        {
            var g = Garrison(f);
            var v = new So01Verdict { Encounter = "qrf-source", Target = f.Name, Eligible = g.Eligible, Reason = g.Reason };
            if (g.Eligible && f.DistInsertion < QrfMinInsertion) { v.Eligible = false; v.Reason = "closer than " + QrfMinInsertion + " m to insertion"; }
            else if (g.Eligible) v.Reason = "line of sight to attackers checked at runtime";
            return v;
        }

        public static List<So01Verdict> Patrols(IList<So01Loop> loops)
        {
            var r = new List<So01Verdict>();
            foreach (var type in new[] { "Infantry", "Car", "Boat" })
            {
                var l = loops.FirstOrDefault(x => x.Type == type);
                var v = new So01Verdict { Encounter = type == "Infantry" ? "patrol" : type.ToLowerInvariant() + "-patrol (deferred)", Target = type + " loop" };
                if (l == null) v.Reason = "native generator registered no " + type.ToLowerInvariant() + " loop";
                else if (l.Points < 2) v.Reason = "loop has " + l.Points + " point(s)";
                else if (type != "Infantry") v.Reason = "loop exists (" + l.Points + " pts, " + l.Length.ToString("0") + " m); not in the MVP";
                else { v.Eligible = true; v.Reason = l.Points + " pts, " + l.Length.ToString("0") + " m, up to " + MaxExtraPatrols + " extra"; }
                r.Add(v);
            }
            return r;
        }

        public static string MarksmanRole(So01Mission m)
        {
            if (m.ArmyFarSniper > 0) return "marksman (" + m.ArmyFarSniper + " long-range sniper weapon(s) in the army)";
            if (m.ArmyFar > 0) return "long-range rifleman (no sniper-role weapon, " + m.ArmyFar + " Far weapon(s))";
            return "degraded to rifleman (no Far weapon in the army)";
        }

        public static int Cap(So01Mission m) { return m.Coop ? CapCoop : CapSingle; }

        public static int LiveBudget(So01Mission m, int density)
        {
            int room = Cap(m) - m.NativeDefendersAlive;
            int extra = m.Coop ? (int)Math.Floor(density * 0.75) : density;
            return Math.Max(0, Math.Min(extra, room));
        }

        // What SO-01b at Light density would create on this map, given the verdicts. Garrisons nearest to an objective
        // first, then extra patrols, each only while the live budget allows (same order SO-01b would use).
        public static So01Preview PreviewLight(So01Mission m, IList<So01Flag> flags, IList<So01Loop> loops)
        {
            var p = new So01Preview { Budget = LiveBudget(m, LightExtra), Marksman = MarksmanRole(m) };
            int left = p.Budget;
            int maxGarrisons = m.TinyMap ? 1 : 2;
            foreach (var f in flags.Where(x => Garrison(x).Eligible).OrderBy(x => x.DistScenario).ThenBy(x => x.Index))
            {
                if (p.Garrisons >= maxGarrisons || left < GarrisonBots) break;
                p.Garrisons++; left -= GarrisonBots;
            }
            bool infantry = Patrols(loops).Any(v => v.Eligible && v.Encounter == "patrol");
            while (infantry && p.Patrols < MaxExtraPatrols && left >= PatrolBots) { p.Patrols++; left -= PatrolBots; }
            p.ExtraBots = p.Budget - left;
            if (p.Budget == 0) p.Note = "no budget: " + m.NativeDefendersAlive + " defenders alive vs cap " + Cap(m);
            else if (p.Garrisons == 0 && p.Patrols == 0) p.Note = "nothing eligible: map stays native";
            return p;
        }
    }
}
