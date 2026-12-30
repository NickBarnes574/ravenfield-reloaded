// IM-05a helicopter insertion (ImInsertionModel.cs): landing zones, route height, seats, giving up.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.ImInsertionModel;

static class ImInsertionTests
{
    static int run, failed;
    static void Eq(string want, string got, string what) { run++; if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void True(bool ok, string what) { Eq("True", ok.ToString(), what); }
    static ImZone Z(float objective, float flag = 250f, float native = 0f) { return new ImZone { Objective = objective, Flag = flag, Native = native }; }
    static ImSeat S(bool driver = false, bool gun = false, bool closed = false) { return new ImSeat { Driver = driver, Gun = gun, Enclosed = closed }; }
    static string Seats(List<int> l) { return l == null ? "none" : string.Join(",", l.Select(x => x.ToString()).ToArray()); }

    public static int Run()
    {
        run = failed = 0;
        // Settings: on foot unless chosen.
        Eq("0", So01Settings.From(null).Insertion.ToString(), "default on foot");
        Eq("1", So01Settings.From(new Dictionary<string, string> { { M.Key, "1" } }).Insertion.ToString(), "helicopter chosen");
        Eq("0", So01Settings.From(new Dictionary<string, string> { { M.Key, "7" } }).Insertion.ToString(), "unknown value = on foot");
        Eq("2,3", So01Settings.From(new Dictionary<string, string> { { M.Key, "2" } }).Insertion + "," + So01Settings.From(new Dictionary<string, string> { { M.Key, "3" } }).Insertion, "parachute and automatic");
        Eq(M.Methods.Length.ToString(), M.About.Length.ToString(), "every method is explained");
        Eq("1,2,4,1,4,0,2", string.Join(",", new[] { M.Resolve(3, true, true, true, 0.1), M.Resolve(3, true, true, true, 0.5), M.Resolve(3, true, true, true, 1.0), M.Resolve(3, true, false, false, 0.9), M.Resolve(3, false, true, true, 0.1), M.Resolve(3, false, true, false, 0.5), M.Resolve(2, true, true, true, 0.9) }.Select(x => x.ToString()).ToArray()), "automatic: only what the map allows");
        Eq("2,4,1,1", string.Join(",", new[] { M.Resolve(3, true, true, true, 0.1, 1), M.Resolve(3, true, true, true, 0.9, 1), M.Resolve(3, true, true, true, 0.1, 4), M.Resolve(3, true, false, false, 0.5, 1) }.Select(x => x.ToString()).ToArray()), "automatic: not the same twice in a row unless it is the only one");
        True(M.Order.OrderBy(x => x).SequenceEqual(Enumerable.Range(0, M.Methods.Length)), "every method is listed once");

        // Drive-in.
        int cars;
        Eq("1x1", M.Cars(new List<int> { 3, 8, 12 }, 7, out cars) + "x" + cars, "one vehicle when it fits, the smallest");
        Eq("1x2", M.Cars(new List<int> { 3, 4 }, 7, out cars) + "x" + cars, "two when needed");
        Eq("-1x0", M.Cars(new List<int> { 1, 2 }, 7, out cars) + "x" + cars, "too many people");
        Eq("0:0 0:1 0:2 0:3 1:0 1:1 1:2", string.Join(" ", M.Fill(4, 7).Select(x => x[0] + ":" + x[1]).ToArray()), "you in the first vehicle");
        var none = new List<float[]>(); var way = new List<float[]> { new[] { 0f, 0f, 0f }, new[] { 300f, 0f, 0f } };
        True(M.RoadProblem(way, none, none) == null, "a good road");
        True(M.RoadProblem(null, none, none) != null && M.RoadProblem(new List<float[]> { new[] { 0f, 0f, 0f }, new[] { 50f, 0f, 0f } }, none, none) != null, "no road or hardly any");
        True(M.RoadProblem(way, new List<float[]> { new[] { 150f, 0f, 50f } }, none) != null && M.RoadProblem(way, none, new List<float[]> { new[] { 150f, 0f, 110f } }) != null, "not past a flag or an objective");
        True(M.Arrived(8f, 9f) && M.Arrived(25f, 0f) && !M.Arrived(25f, 5f), "there, or standing close by");
        True(M.DriveGiveUp(20f, 3f, 300f) == null && M.DriveGiveUp(20f, 16f, 300f) != null && M.DriveGiveUp(131f, 1f, 300f) != null, "stuck or too slow");
        True(!M.CarGone(50f, 20f, false) && M.CarGone(130f, 20f, false) && !M.CarGone(130f, 60f, true) && M.CarGone(50f, 151f, true), "vehicles vanish out of sight");

        // Parachute.
        Eq("0|50|100", M.Higher(20f, 10f) + "|" + M.Higher(120f, 10f) + "|" + M.Higher(900f, 10f), "the plane climbs over hills, within reason");
        True(M.DescentLimit(100f) > 100f / M.FallSpeed + 10f && M.DescentLimit(200f) < 40f, "time for the way down");
        True(M.ExitAt(0) == 0f && M.ExitAt(6) > M.ExitAt(5) && M.ExitAt(6) < 1f, "one after another, you first");
        True(M.LaneStep * 6 + 5f < M.SquadSpread, "the whole line may land");
        True((M.StickStep - M.LaneStep) * 6 / 7f < (M.PlaneHeight - 45f) / M.FallSpeed + 1f, "the last one can reach his place in the line");
        True(M.TrackCost(0, 300f) < M.TrackCost(1, 0f), "ground to land on before low hills");
        True(M.Open(false, 60f) && !M.Open(true, 0.1f) && !M.Open(false, 0.5f) && M.Open(true, 40f), "the canopy is not opened again on the ground");
        True(M.BadLanding(false, false, 0.5f, true, 20f) == null, "a normal landing");
        True(new[] { M.BadLanding(true, false, 0f, true, 0f), M.BadLanding(false, true, 0f, true, 0f), M.BadLanding(false, false, -1f, true, 0f), M.BadLanding(false, false, 9f, true, 0f), M.BadLanding(false, false, 0f, false, 0f), M.BadLanding(false, false, 0f, true, 90f) }.All(x => x != null), "every bad landing is corrected");

        // Zones.
        True(M.ZoneProblem(Z(220f)) == null, "a good zone");
        True(M.ZoneProblem(Z(149f)) != null && M.ZoneProblem(Z(220f, 99f)) != null, "never beside an objective or a flag");
        True(M.ZoneProblem(Z(220f, 66f), 150f, 65f) == null && M.ZoneProblem(Z(220f, 64f), 150f, 65f) != null, "small map: as close to a flag as the game's own start");
        Eq("65,50,100", M.Relaxed(65f, 100f, 50f) + "," + M.Relaxed(20f, 100f, 50f) + "," + M.Relaxed(300f, 100f, 50f), "never closer than the floor, never stricter than the rule");
        var slope = Z(220f); slope.Flat = false; True(M.ZoneProblem(slope) != null && M.ZoneProblem(slope, M.ObjectiveClear, M.FlagClear, true) == null, "a slope is fine for parachutes only");
        var z = Z(220f); z.Water = true; Eq("in water", M.ZoneProblem(z), "water");
        z = Z(220f); z.Clear = false; Eq("blocked from above", M.ZoneProblem(z), "trees or roofs");
        z = Z(220f); z.Walkable = false; True(M.ZoneProblem(z) != null, "an island is no start");
        True(M.ZoneScore(Z(250f)) > M.ZoneScore(Z(155f)) && M.ZoneScore(Z(250f)) > M.ZoneScore(Z(1200f)), "200 to 300 m from an objective is best");
        True(M.ZoneScore(Z(250f, 250f, 50f)) > M.ZoneScore(Z(250f, 250f, 600f)), "then the one nearest to the game's own start");
        var pts = M.SearchPoints();
        True(pts[0][0] == 0f && pts.All(p => Math.Sqrt(p[0] * p[0] + p[1] * p[1]) <= M.SearchRadius + 1f) && pts.Count > 300, "own search covers the area, middle first");

        // Route: the hillside that stopped 4 of 20 probe flights.
        int n = (int)(M.StartDistance / M.SampleStep) + 1;
        var flat = Enumerable.Repeat(10f, n).ToList();
        Eq("70", M.RouteLimit(flat, 10f).ToString(), "flat ground: 60 m up");
        var hill = flat.ToList(); hill[50] = 130f;
        Eq("170", M.RouteLimit(hill, 10f).ToString(), "a hill 500 m out: 40 m above its top");
        var near = flat.ToList(); near[15] = 130f;
        True(M.RouteCost(flat, 10f) < M.RouteCost(hill, 10f) && M.RouteCost(hill, 10f) < M.RouteCost(near, 10f), "a hill close to the zone is worst");
        Eq("80|190", M.HoldHeight(70f, 10f) + "|" + M.HoldHeight(170f, 0f), "holds above the limit over a valley");

        // Seats.
        var native = new List<ImSeat> { S(driver: true), S(gun: true), S(gun: true), S(), S(), S(closed: true), S() };
        Eq("3,4,6,5", Seats(M.Seats(native, 4)), "open passenger seats first, you in the first one");
        Eq("3,4,6,5,1", Seats(M.Seats(native, 5)), "guns only when needed");
        Eq("none", Seats(M.Seats(native, 7)), "too small");

        // Giving up.
        True(M.GiveUp(50f, 20f, 60f) == null, "a normal landing: 30 s after the landing order");
        True(M.GiveUp(66f, 20f, 0f) != null, "hangs over the zone");
        True(M.GiveUp(20f, -1f, 13f) != null && M.GiveUp(20f, -1f, 5f) == null, "stuck at a hillside");
        True(M.GiveUp(111f, 90f, 0f) != null, "never longer than 110 s");
        True(M.Misplaced(200f, 0f) && M.Misplaced(5f, 60f) && !M.Misplaced(8f, 1f), "who is put down again");
        True(!M.Gone(200f, 20f) && M.Gone(701f, 20f) && M.Gone(100f, 91f), "helicopter removed far away or after 90 s");
        True(!M.Gone(100f, 91f, true) && M.Gone(100f, 181f, true), "a stuck one does not vanish in view, but goes in the end");
        True(M.AlsoGood(1f, 0.95f, 80f) && !M.AlsoGood(1f, 0.8f, 80f) && !M.AlsoGood(1f, 1f, 30f), "landing varies between about equal zones that are apart");

        Console.WriteLine("ImInsertion: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
