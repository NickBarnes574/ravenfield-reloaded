using System;
using RavenfieldController;
using M = RavenfieldController.SightModel;
using V = RavenfieldController.SightModel.Viewer;
using S = RavenfieldController.SightModel.Seen;

// How far soldiers can make somebody out.
static class SightTests
{
    static int run, failed;
    static void Eq(float want, float got, string what) { run++; if (Math.Abs(want - got) > 0.01f) { failed++; Console.WriteLine("FAIL SightTests " + what + ": want [" + want + "] got [" + got + "]"); } }
    static void True(bool b, string what) { run++; if (!b) { failed++; Console.WriteLine("FAIL SightTests " + what); } }

    public static int Run()
    {
        Eq(200f, M.Limit(V.Soldier, S.Person, false, false, false, false), "a soldier by day");
        Eq(350f, M.Limit(V.Marksman, S.Person, false, false, false, false), "a marksman by day");
        Eq(120f, M.Limit(V.Soldier, S.Person, true, false, false, false), "a soldier at night");
        Eq(250f, M.Limit(V.Soldier, S.Person, false, true, false, false), "a shot");
        Eq(250f, M.Limit(V.Soldier, S.Person, true, true, false, false), "a shot at night shows as far as by day");
        Eq(200f, M.Limit(V.Soldier, S.Person, false, true, true, false), "a shot, nobody alerted yet");
        Eq(200f, M.Limit(V.Marksman, S.Person, false, true, true, false), "a shot, calm marksman");
        Eq(250f, M.Limit(V.Soldier, S.Person, false, false, false, true), "already spotted");
        Eq(250f, M.Limit(V.Soldier, S.Person, false, true, false, true), "spotted and fired don't add up"); Eq(437.5f, M.Limit(V.Marksman, S.Person, false, true, false, true), "marksman at most");
        Eq(150f, M.Limit(V.Soldier, S.Person, true, false, false, true), "already spotted at night");
        Eq(400f, M.Limit(V.Soldier, S.Vehicle, true, true, false, false), "a vehicle: lights and noise, day or night");
        Eq(600f, M.Limit(V.Crew, S.Vehicle, false, false, false, false), "tank against tank");
        foreach (V v in Enum.GetValues(typeof(V)))
        {
            Eq(float.MaxValue, M.Limit(v, S.Air, true, false, false, false), v + ": aircraft as the game does it");
            True(M.Limit(v, S.Vehicle, false, false, false, false) > M.Limit(v, S.Person, false, false, false, false), v + ": a vehicle shows farther than a person");
            foreach (bool n in new[] { false, true }) foreach (bool f in new[] { false, true }) foreach (bool k in new[] { false, true })
                True(M.Limit(v, S.Person, n, f, false, k) < 570f, v + ": never the far side of the map");
        }
        Console.WriteLine("SightTests: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
