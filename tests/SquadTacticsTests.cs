// Spec Ops orders for single soldiers (SquadTacticsModel.cs): the ring around a target, overwatch choices, call-backs, words.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SquadTacticsModel;

static class SquadTacticsTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL SquadTactics " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        Eq(170f, M.Wrap(-190f), "wrap"); Eq(180f, M.Wrap(-180f), "wrap edge");
        Eq(M.DefaultRadius, M.Radius(0f), "usual ring"); Eq(M.MinRadius, M.Radius(3f), "not on top of it"); Eq(M.MaxRadius, M.Radius(500f), "not across the map");

        // Three behind you, all on your side: 90 left, straight across, 90 right; with you a full circle.
        var r = M.Ring(new List<float> { 5f, -5f, 0f }, 0f);
        Eq("-90,90,180", string.Join(",", r.Select(x => (int)Math.Round(x.Bearing)).OrderBy(x => x).Select(x => x.ToString()).ToArray()), "even spacing");
        Eq(1, r.First(x => Math.Round(x.Bearing) == -90).Mate, "the left one goes left");
        Eq(0, r.First(x => Math.Round(x.Bearing) == 180).Mate, "the right one goes furthest");
        Eq(true, r.First(x => Math.Round(x.Bearing) == 180).Via.Count >= 3, "goes around, not through");
        Eq(true, r.First(x => Math.Round(x.Bearing) == 180).Via.All(v => v > 0f), "on his own side");
        // The same, seen from the south east.
        var s = M.Ring(new List<float> { 140f, 130f }, 135f);
        Eq("-105,15", string.Join(",", s.Select(x => (int)Math.Round(x.Bearing)).OrderBy(x => x).Select(x => x.ToString()).ToArray()), "turned with you");
        // Everybody gets exactly one place, whatever the numbers.
        for (int n = 1; n <= 12; n++)
        {
            var q = M.Ring(Enumerable.Range(0, n).Select(i => i * 77f % 360f).ToList(), 200f);
            Eq(n, q.Select(x => x.Mate).Distinct().Count(), "all sent " + n);
            Eq(n, q.Select(x => Math.Round(x.Bearing)).Distinct().Count(), "own places " + n);
        }
        Eq(0, M.Ring(new List<float> { 178f }, 0f)[0].Via.Count, "already there: no detour");

        Eq(true, M.Shooter(400f, 30f, false, false) > M.Shooter(150f, 5f, false, false), "the sniper goes");
        Eq(true, M.Shooter(150f, 5f, false, false) > M.Shooter(150f, 5f, true, false), "not one who holds a post");
        Eq(true, M.Shooter(150f, 5f, false, false) > M.Shooter(150f, 5f, false, true), "rather not the medic");
        Eq(true, M.Spot(15f, 30f, 100f, 300f, false) > M.Spot(0f, 10f, 100f, 300f, false), "height is worth a walk");
        Eq(true, M.Spot(0f, 0f, 100f, 300f, true) > M.Spot(0f, 0f, 100f, 300f, false), "cover");
        Eq(true, float.IsNegativeInfinity(M.Spot(5f, 0f, 10f, 300f, true)), "too close to be overwatch");
        Eq(true, float.IsNegativeInfinity(M.Spot(5f, 0f, 250f, 100f, true)), "out of reach");

        Eq(true, M.CallsBack(OrderKind.Follow, 1, 5), "follow me"); Eq(true, M.CallsBack(OrderKind.Board, 1, 5), "get in");
        Eq(false, M.CallsBack(OrderKind.Move, 2, 5), "go here moves the others"); Eq(true, M.CallsBack(OrderKind.Move, 5, 5), "go here with everybody posted");
        Eq(false, M.CallsBack(OrderKind.Follow, 0, 5), "nobody posted"); Eq(false, M.CallsBack(OrderKind.None, 5, 5), "no order");

        Eq("with the squad", M.State(null, false, 3f), "free"); Eq("on the way", M.State(PostKind.Hold, false, 3f), "walking");
        Eq("holding  ·  40 m", M.State(PostKind.Hold, true, 40.2f), "there");
        Eq("Squad: silenced weapons only", M.QuietToast(5, 5), "all"); Eq("Squad: silenced only. 1 without one holds fire", M.QuietToast(4, 5), "one without");
        Eq(null, M.PanelState(0, 0, 5), "panel as before"); Eq("2 POSTED", M.PanelState(2, 1, 5), "some"); Eq("MOVING", M.PanelState(5, 4, 5), "all, one late"); Eq("IN POSITION", M.PanelState(5, 5, 5), "all there");
        Eq(1, M.Pages(10), "one page"); Eq(2, M.Pages(11), "two pages"); Eq(1, M.Pages(0), "never none");
        float no = float.PositiveInfinity;
        Eq("1,0", J(M.Marks(new[] { new[] { 10f, 12f }, new[] { 5f, no } })), "everybody a different one");
        Eq("0,0", J(M.Marks(new[] { new[] { 10f }, new[] { 5f } })), "one enemy: both on him");
        Eq("-1,1", J(M.Marks(new[] { new[] { no, no }, new[] { no, 5f } })), "sees nobody"); Eq("-1", J(M.Marks(new[] { new float[0] })), "nobody there");
        Eq("0,4,-4,8,-8", string.Join(",", Enumerable.Range(0, 5).Select(i => M.Side(i).ToString()).ToArray()), "side by side");
        Eq("True,False,True,True,False", J(M.Covers(new[] { false, false, true, true, false })), "gunner and marksman cover");
        Eq("True,False", J(M.Covers(new[] { false, false })), "two"); Eq("True,True,False,False", J(M.Covers(new[] { true, true, true, true })), "never everybody");
        Eq(true, M.Burst(0f), "opens up"); Eq(false, M.Burst(1.5f), "pause"); Eq(true, M.Burst(2.1f), "next burst"); Eq(false, M.Burst(-0.1f), "not yet");
        Eq("covering  ·  8 m", M.State(PostKind.Cover, true, 8f), "covering");
        Eq(true, M.Seen(10f)); Eq(false, M.Seen(20f));
        Console.WriteLine("SquadTacticsTests: " + (run - failed) + "/" + run);
        return failed;
    }
    static string J<T>(IEnumerable<T> x) { return string.Join(",", x.Select(v => v.ToString()).ToArray()); }
    static void Eq(object want, object got) { Eq(want, got, "distance"); }
}
