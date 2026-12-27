// Pilot rescue and radar sabotage (SideOpsModel.cs): switches, chance, places, the pilot's states, texts, rewards.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SideOpsModel;

static class SideOpsTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool b, string what) { Eq("True", b.ToString(), what); }

    static So01Settings Set(int density) { return new So01Settings { Enhanced = true, Density = density }; }
    static SideSpot Good() { return new SideSpot { Gap = 0.2f, Insertion = 500f, Objective = 400f, Flag = 120f, Player = 400f }; }
    static string Spot(Action<SideSpot> change, bool wreck = true) { var s = Good(); change(s); return M.SpotProblem(s, wreck) ?? "ok"; }
    static So01Flag F(int i, float ins = 600f, float scen = 500f, bool isScen = false, bool active = true, float gap = 0f)
    { return new So01Flag { Index = i, Name = "F" + i, DistInsertion = ins, DistScenario = scen, IsScenario = isScen, Active = active, NavmeshGap = gap }; }

    static string Next(PilotState s, bool down = false, bool up = false, bool aboard = false, bool fly = true, float to = 300f, bool landed = false, bool failedFlight = false)
    { return M.Next(s, down, up, aboard, fly, to, landed, failedFlight).ToString(); }

    public static int Run()
    {
        // Switches: default On in Enhanced, off with "0".
        var s = So01Settings.From(new Dictionary<string, string> { { So01Settings.KMission, "1" }, { So01Settings.KDensity, "1" } });
        True(s.Pilot && s.Radar, "default on");
        s = So01Settings.From(new Dictionary<string, string> { { So01Settings.KPilot, "0" }, { So01Settings.KRadar, "0" } });
        True(!s.Pilot && !s.Radar, "switched off");
        Eq("", M.Problem(Set(1), true, false, false) ?? "", "Standard");
        Eq("not on Relaxed", M.Problem(Set(0), true, false, false), "Relaxed");
        Eq("off in Advanced", M.Problem(Set(2), false, false, false), "off");
        Eq("tiny map", M.Problem(Set(2), true, true, false), "tiny");
        Eq("not available in co-op yet", M.Problem(Set(2), true, false, true), "co-op");
        Eq("Mission is Native", M.Problem(new So01Settings { Density = 2 }, true, false, false), "Native");

        // Chance: Standard never both, Brutal sometimes; about half and more; a switch that is off is off.
        int[] both = new int[3], pilots = new int[3], radars = new int[3];
        for (int d = 0; d < 3; d++)
            for (int i = 0; i < 4000; i++)
            {
                bool p, r; M.Roll(d, true, true, new Random(i), out p, out r);
                if (p && r) both[d]++; if (p) pilots[d]++; if (r) radars[d]++;
            }
        Eq("0 0 0", pilots[0] + " " + radars[0] + " " + both[0], "Relaxed never");
        Eq("0", both[1].ToString(), "Standard never both");
        True(both[2] > 1000 && both[2] < 1900, "Brutal both " + both[2]);
        True(pilots[1] > 1300 && pilots[1] < 1700 && radars[1] > 1300 && radars[1] < 1700, "Standard " + pilots[1] + " " + radars[1]);
        for (int i = 0; i < 200; i++) { bool p, r; M.Roll(2, false, true, new Random(i), out p, out r); if (p) { True(false, "pilot switched off"); break; } }

        // Places.
        Eq("ok", Spot(x => { }), "good spot");
        Eq("too close to the insertion", Spot(x => x.Insertion = 100f), "insertion");
        Eq("too close to an objective", Spot(x => x.Objective = 100f), "objective");
        Eq("too close to a flag", Spot(x => x.Flag = 20f), "wreck at a flag");
        Eq("ok", Spot(x => x.Flag = 20f, false), "radar at a flag");
        Eq("too close to you", Spot(x => x.Player = 80f), "player");
        Eq("no walkable ground", Spot(x => x.Gap = -1f), "navmesh");
        Eq("no way on foot", Spot(x => x.SameArea = false), "island");
        Eq("water", Spot(x => x.Water = true), "water");
        Eq("under a roof", Spot(x => x.Roof = 5f), "roof");
        Eq("not flat", Spot(x => x.Slope = 2f, false), "radar slope");
        Eq("ok", Spot(x => x.Slope = 2f), "wreck slope");
        Eq("no room", Spot(x => x.Clear = false), "room");
        Eq("in your sight", Spot(x => x.Seen = true), "seen");

        // The radar's flag: guarded ones first, never an objective, never near the insertion.
        var flags = new List<So01Flag> { F(0), F(1, 100f), F(2, 600f, 500f, true), F(3, 600f, 50f), F(4, 600f, 500f, false, false), F(5, 600f, 500f, false, true, -1f), F(6), F(7) };
        for (int i = 0; i < 20; i++)
        {
            var l = M.RadarFlags(flags, new[] { 7 }, new Random(i));
            Eq("0,6,7", string.Join(",", l.OrderBy(x => x).Select(x => x.ToString()).ToArray()), "radar flags");
            Eq("7", l[0].ToString(), "guarded flag first");
        }
        Eq("0 2 5", M.Fit(5, 56, 56) + " " + M.Fit(5, 54, 56) + " " + M.Fit(5, 30, 56), "room for guards");
        Eq("0", M.Fit(5, 60, 56).ToString(), "over the limit");

        // The pilot.
        Eq("Down", Next(PilotState.Down, true), "lies there, no hurry");
        Eq("Escort", Next(PilotState.Down, false, true), "up");
        Eq("Lost", Next(PilotState.Escort, true, true), "falls again");
        Eq("Lost", Next(PilotState.Boarding, true, true), "falls at the helicopter");
        Eq("Escort", Next(PilotState.Escort, false, true, to: 10f), "at the pickup, helicopter not down yet");
        Eq("Boarding", Next(PilotState.Escort, false, true, to: 40f, landed: true), "helicopter there");
        Eq("Escort", Next(PilotState.Escort, false, true, to: 90f, landed: true), "too far to walk alone");
        Eq("Rescued", Next(PilotState.Boarding, false, true, true, to: 5f, landed: true), "aboard");
        Eq("Rescued", Next(PilotState.Escort, false, true, true, to: 900f), "home with the extraction");
        Eq("Rescued", Next(PilotState.Escort, false, true, fly: false, to: 20f), "no landing zone: the place is enough");
        Eq("Rescued", Next(PilotState.Escort, false, true, to: 20f, failedFlight: true), "helicopter turned back");
        Eq("Escort", Next(PilotState.Escort, false, true, to: 80f, failedFlight: true), "helicopter turned back, not there yet");
        Eq("Rescued", Next(PilotState.Rescued, true, true), "stays rescued");
        Eq("Lost", Next(PilotState.Lost, false, true, true), "stays lost");
        True(M.Follows(20f, 10f) && !M.Follows(8f, 10f) && !M.Follows(20f, 2f), "follow");
        True(M.PickupMin > M.CallReach && M.BoardFar > M.BoardReach && M.CallReach > M.BoardFar, "distances fit together");

        // Texts: all optional, and in the panel they split into a title and a detail.
        foreach (PilotState p in Enum.GetValues(typeof(PilotState))) True(M.PilotText(p, "Viper", 210f, false, false).StartsWith("Optional: "), "optional " + p);
        string a, b;
        ObjectiveModel.Parts(M.PilotText(PilotState.Escort, "Viper", 210f, false, false), out a, out b);
        Eq("Bring Viper to the pickup|Optional  ·  225 m to go", a + "|" + b, "escort");
        ObjectiveModel.Parts(M.PilotText(PilotState.Escort, "Viper", 210f, true, false), out a, out b);
        Eq("Optional  ·  helicopter on the way", b, "helicopter");
        ObjectiveModel.Parts(M.PilotText(PilotState.Escort, "Viper", 210f, true, true), out a, out b);
        Eq("Take Viper home|Optional  ·  he leaves with you", a + "|" + b, "extraction called");
        Eq("Destroy", ObjectiveModel.TypeOf(M.RadarText(false, -1f, "Mill")).ToString(), "radar icon");
        Eq("Optional: Get away from the radar, 13 s", M.RadarText(false, 12.2f, "Mill"), "fuse");
        Eq("Optional: Radar at Mill destroyed", M.RadarText(true, -1f, "Mill"), "destroyed");
        True(M.RadarNews(true).Contains("aircraft") && !M.RadarNews(false).Contains("aircraft"), "no promise about aircraft that weren't coming");

        // The charge: beside it and looking its way.
        True(M.AtHand(1.5f, 0.3f, 20f) && !M.AtHand(3f, 0f, 0f) && !M.AtHand(1.5f, 0f, 120f) && M.AtHand(0.5f, 0f, 120f) && !M.AtHand(1f, 4f, 0f), "at hand");
        True(M.BlastDamage * M.TankShare > M.RadarHealth, "one charge is enough");

        Eq("cas paras", So02RewardModel.Earned("pilot", true)[0] + " " + So02RewardModel.Earned("radar", false)[0], "rewards");

        Console.WriteLine("SideOps: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
