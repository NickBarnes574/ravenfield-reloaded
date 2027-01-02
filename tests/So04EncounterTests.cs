// SO-04 enemy encounters and road mines (So04EncounterModel.cs + the So01Settings SO-04 keys): settings, road spots,
// mine lines, ambush spots, mine damage (D3), contact tracking, response eligibility, mortar bracketing and safety.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class So04EncounterTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }
    static float[] P(float x, float z) { return new[] { x, 0f, z }; }

    public static int Run()
    {
        // Settings (D8): every SO-04 toggle defaults On, "0" turns one off, the rest stay on.
        var s = So01Settings.From(null);
        True(s.Mines && s.Ambushes && s.Hunters && s.Counters && s.Spotters && s.ExfilAmbush, "SO-04 defaults on");
        s = So01Settings.From(new Dictionary<string, string> { { So01Settings.KMission, "1" }, { So01Settings.KMines, "0" }, { So01Settings.KSpotter, "0" } });
        True(!s.Mines && !s.Spotters && s.Ambushes && s.Hunters && s.Counters && s.ExfilAmbush, "two off, rest on");
        True(s.ToString().Contains("mines off") && s.ToString().Contains("road ambush on"), "summary names SO-04 toggles");
        Eq("6", So01Settings.So04Keys.Length.ToString(), "six SO-04 keys");
        True(So01Settings.So04Keys.All(k => k.StartsWith("x:so04.")), "keys are Reloaded fields");

        // Density tables (plan section 4).
        Eq("0,1,2", string.Join(",", So04EncounterModel.AmbushMax.Select(x => x.ToString()).ToArray()), "ambushes");
        Eq("1,2,4", string.Join(",", So04EncounterModel.MineLines.Select(x => x.ToString()).ToArray()), "mine lines");
        Eq("4,12,20", string.Join(",", So04EncounterModel.ResponseBudget.Select(x => x.ToString()).ToArray()), "response budget");
        Eq("0,4,8", string.Join(",", So04EncounterModel.AmbushBudget.Select(x => x.ToString()).ToArray()), "setup budget increase");
        Eq("0,1,2", string.Join(",", So04EncounterModel.SpotterMax.Select(x => x.ToString()).ToArray()), "spotters");
        Eq("2", So04EncounterModel.Of(So04EncounterModel.AmbushMax, 9).ToString(), "density clamps high");
        Eq("0", So04EncounterModel.Of(So04EncounterModel.AmbushMax, -3).ToString(), "density clamps low");
        True(So04EncounterModel.AmbushBudget.Select((b, i) => b >= So04EncounterModel.AmbushMax[i] * So04EncounterModel.SquadBots).All(x => x), "ambush budget fits its squads");

        // Road spots: a straight 2 km car loop along x, insertion at the origin.
        var loop = new List<float[]> { P(0, 0), P(2000, 0) };
        var loops = new List<IList<float[]>> { loop };
        var notes = new List<string>();
        var spots = So04EncounterModel.RoadSpots(loops, P(0, 0), new List<float[]>(), new List<float[]>(), 100f, 4, new Random(1), notes);
        Eq("4", spots.Count.ToString(), "four spots on a long loop");
        True(spots.All(x => So04EncounterModel.Ground(x.Pos, P(0, 0)) >= So04EncounterModel.RoadInsertionClear), "insertion clearance");
        bool spaced = true;
        for (int i = 0; i < spots.Count; i++) for (int j = i + 1; j < spots.Count; j++) if (So04EncounterModel.Ground(spots[i].Pos, spots[j].Pos) < So04EncounterModel.RoadSpacing) spaced = false;
        True(spaced, "spacing between spots");
        True(spots.All(x => Math.Abs(x.Dir[0]) > 0.99f), "direction along the loop");
        // Same seed, same spots; other seed, other spots.
        var again = So04EncounterModel.RoadSpots(loops, P(0, 0), null, null, 100f, 4, new Random(1), null);
        Eq(string.Join(";", spots.Select(x => x.ToString()).ToArray()), string.Join(";", again.Select(x => x.ToString()).ToArray()), "seeded");
        // Flags and exclusions.
        var flagged = So04EncounterModel.RoadSpots(loops, P(0, 0), new List<float[]> { P(1000, 0) }, new List<float[]> { P(1500, 0) }, 100f, 20, new Random(2), null);
        True(flagged.All(x => So04EncounterModel.Ground(x.Pos, P(1000, 0)) >= So04EncounterModel.RoadFlagClear), "flag clearance");
        True(flagged.All(x => So04EncounterModel.Ground(x.Pos, P(1500, 0)) >= 100f), "exclusion (steal start / LZ)");
        // Short loop near insertion: nothing, with a note.
        notes.Clear();
        var none = So04EncounterModel.RoadSpots(new List<IList<float[]>> { new List<float[]> { P(0, 0), P(200, 0) } }, P(0, 0), null, null, 100f, 2, new Random(3), notes);
        Eq("0", none.Count.ToString(), "no spot near insertion");
        True(notes.Count == 1 && notes[0].Contains("found 0"), "note says why");
        notes.Clear();
        Eq("0", So04EncounterModel.RoadSpots(new List<IList<float[]>>(), P(0, 0), null, null, 100f, 2, new Random(3), notes).Count.ToString(), "no car loop");
        True(notes.Count == 1 && notes[0].Contains("no road a car can take"), "no car loop note");
        Eq("0", So04EncounterModel.RoadSpots(loops, P(0, 0), null, null, 100f, 0, new Random(3), null).Count.ToString(), "none wanted");
        // Closed loop: the last segment (back to the start) is used too.
        var square = new List<float[]> { P(1000, 1000), P(1400, 1000), P(1400, 1400), P(1000, 1400) };
        var sq = So04EncounterModel.RoadSpots(new List<IList<float[]>> { square }, P(0, 0), null, null, 100f, 30, new Random(4), null);
        True(sq.Any(x => Math.Abs(x.Pos[0] - 1000f) < 0.01f && x.Pos[2] > 1000f && x.Pos[2] < 1400f), "closing segment sampled");

        // Mine line across the road.
        var spot = new So04RoadSpot { Pos = P(500, 0), Dir = new[] { 1f, 0f, 0f } };
        var line = So04EncounterModel.MineLine(spot);
        Eq("5", line.Count.ToString(), "five mines");
        Eq("500,500,500,500,500", string.Join(",", line.Select(m => m[0].ToString("0")).ToArray()), "across the road (same x)");
        Eq("-6.4,-3.2,0.0,3.2,6.4", string.Join(",", line.Select(m => m[2].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).ToArray()), "3.2 m apart, wider than a road");
        // An open road (insertion to objective): no closing segment back to the start.
        var open = So04EncounterModel.RoadSpots(new List<IList<float[]>> { new List<float[]> { P(1000, 1000), P(1400, 1000), P(1400, 1400) } }, P(0, 0), null, null, 100f, 30, new Random(4), null, false);
        True(open.Count > 0 && open.All(x => Math.Abs(x.Pos[2] - 1000f) < 0.01f || Math.Abs(x.Pos[0] - 1400f) < 0.01f), "spots stay on the road");
        // The narrow stretch is taken first.
        for (int k = 0; k < 10; k++)
        {
            var tight = So04EncounterModel.RoadSpots(loops, P(0, 0), null, null, 100f, 1, new Random(k), null, false, x => x.Pos[0] > 1000f ? 24f : 6f);
            True(tight.Count == 1 && tight[0].Pos[0] <= 1000f, "narrow place first, seed " + k);
        }
        // Ambush spot: beside the road, 15-30 m.
        var rng = new Random(5);
        for (int i = 0; i < 20; i++)
        {
            var a = So04EncounterModel.AmbushSpot(spot, rng);
            float off = Math.Abs(a[2]);
            if (Math.Abs(a[0] - 500f) > 0.01f || off < 15f || off > 30f) { True(false, "ambush offset " + a[0] + "," + a[2]); break; }
        }
        True(true, "ambush spots beside the road");

        // Mine damage (D3).
        Eq("2000", So04EncounterModel.MineDamage(1000f, 1000f, false).ToString("0"), "unarmored destroyed");
        Eq("600", So04EncounterModel.MineDamage(1000f, 1000f, true).ToString("0"), "armored left at 40%");
        Eq("100", So04EncounterModel.MineDamage(500f, 1000f, true).ToString("0"), "damaged armored to 40%");
        Eq("250", So04EncounterModel.MineDamage(300f, 1000f, true).ToString("0"), "armored under 40% loses a quarter");

        // Contact: gaps under 20 s keep it running; a longer gap resets.
        var c = new So04Contact();
        c.Feed(0f, true); c.Feed(10f, false); c.Feed(15f, true);
        Eq("15", c.Seconds(15f).ToString("0"), "contact runs through a short gap");
        c.Feed(40f, false);
        Eq("0", c.Seconds(40f).ToString("0"), "long gap resets");
        c.Feed(50f, true);
        Eq("0", c.Seconds(50f).ToString("0"), "new contact starts at zero");
        c.Feed(60f, true); c.Feed(70f, true); c.Feed(80f, true);
        Eq("30", c.Seconds(80f).ToString("0"), "new contact counts");
        c.Feed(101f, true);
        Eq("0", c.Seconds(101f).ToString("0"), "a gap over 20 s between sightings restarts");

        // Hunter-killer eligibility.
        True(So04EncounterModel.HunterProblem(0, true, 0, 500f, -1f, 999f, false) != null, "no hunter on Light");
        True(So04EncounterModel.HunterProblem(1, true, 0, 500f, -1f, 89f, false) != null, "Standard needs 90 s");
        Eq("", So04EncounterModel.HunterProblem(1, true, 0, 500f, -1f, 90f, false) ?? "", "Standard at 90 s");
        Eq("", So04EncounterModel.HunterProblem(2, true, 0, 500f, -1f, 60f, false) ?? "", "Heavy at 60 s");
        True(So04EncounterModel.HunterProblem(1, true, 1, 900f, -1f, 999f, false) != null, "Standard once");
        True(So04EncounterModel.HunterProblem(2, true, 1, 600f, 400f, 999f, false) != null, "Heavy: 5 min gap");
        Eq("", So04EncounterModel.HunterProblem(2, true, 1, 800f, 400f, 999f, false) ?? "", "Heavy second after the gap");
        True(So04EncounterModel.HunterProblem(2, true, 0, 800f, -1f, 999f, true) != null, "never after exfil");
        True(So04EncounterModel.HunterProblem(2, false, 0, 800f, -1f, 999f, false) != null, "off");

        // Counterattack and exfil ambush eligibility.
        Eq("", So04EncounterModel.CounterProblem(0, true, 0, false, false) ?? "", "Light counterattack");
        True(So04EncounterModel.CounterProblem(0, true, 1, false, false) != null, "Light once");
        Eq("", So04EncounterModel.CounterProblem(2, true, 1, false, false) ?? "", "Heavy twice");
        True(So04EncounterModel.CounterProblem(1, true, 0, true, false) != null, "never in the endgame");
        True(So04EncounterModel.CounterProblem(1, true, 0, false, true) != null, "never after exfil");
        True(So04EncounterModel.ExfilProblem(0, true, 0, false) != null, "no exfil ambush on Light");
        Eq("", So04EncounterModel.ExfilProblem(1, true, 0, false) ?? "", "Standard exfil ambush");
        True(So04EncounterModel.ExfilProblem(2, true, 1, false) != null, "exfil ambush once");
        True(So04EncounterModel.InBand(300f, 300f, 600f) && !So04EncounterModel.InBand(299f, 300f, 600f) && !So04EncounterModel.InBand(601f, 300f, 600f), "band");
        True(So04EncounterModel.CounterChance[0] < So04EncounterModel.CounterChance[1] && So04EncounterModel.CounterChance[2] == 1f, "chances by density");

        // Hunters on motorcycles.
        True(So04EncounterModel.RideProblem(0f, 0, 5f, 5f, true) != null, "no motorcycles on Light");
        Eq("", So04EncounterModel.RideProblem(.5f, 1, 20f, 30f, true) ?? "", "they ride");
        True(So04EncounterModel.RideProblem(.7f, 1, 20f, 30f, true) != null, "not every time");
        True(So04EncounterModel.RideProblem(0f, 2, -1f, 5f, true) != null && So04EncounterModel.RideProblem(0f, 2, 5f, 200f, true) != null && So04EncounterModel.RideProblem(0f, 2, 5f, 5f, false) != null, "only where a road goes");
        Eq(So04EncounterModel.SquadBots.ToString(), (So04EncounterModel.RiderBikes * So04EncounterModel.RiderCrew).ToString(), "as many as on foot");
        True(So04EncounterModel.GetsOff(25f, 5f) && So04EncounterModel.GetsOff(200f, 95f) && !So04EncounterModel.GetsOff(200f, 5f), "get off at the place or when it takes too long");

        // Mortar spotter: rounds walk in, then the salvo ends.
        Eq("30,20,12,12,12,12,-1", string.Join(",", Enumerable.Range(0, 7).Select(i => So04EncounterModel.Spread(i).ToString("0")).ToArray()), "bracketing");
        var r2 = new Random(6);
        bool inRing = true;
        for (int i = 0; i < 50; i++)
        {
            var p = So04EncounterModel.Impact(P(0, 0), 20f, r2);
            float d = So04EncounterModel.Ground(p, P(0, 0));
            if (d < 12f - 0.01f || d > 20f + 0.01f) inRing = false;
        }
        True(inRing, "impact 60-100% of the spread");
        var defenders = new List<float[]> { P(100, 0) };
        True(So04EncounterModel.ImpactProblem(P(110, 0), defenders, P(1000, 0), 600f, null) != null, "never near a defender");
        Eq("", So04EncounterModel.ImpactProblem(P(130, 0), defenders, P(1000, 0), 600f, null) ?? "", "clear of defenders");
        True(So04EncounterModel.ImpactProblem(P(1050, 0), defenders, P(1000, 0), 30f, null) != null, "first minute near insertion");
        Eq("", So04EncounterModel.ImpactProblem(P(1050, 0), defenders, P(1000, 0), 90f, null) ?? "", "after the first minute");
        True(So04EncounterModel.ImpactProblem(P(500, 0), defenders, P(1000, 0), 600f, P(520, 0)) != null, "never at the exfil LZ");

        Console.WriteLine("So04EncounterTests: " + (run - failed) + "/" + run);
        return failed + MinefieldTests.Run();
    }
}
