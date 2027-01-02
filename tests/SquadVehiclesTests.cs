// The squad and vehicles (SquadVehiclesModel.cs): who rides where, who gets out, who steps aside.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.SquadVehiclesModel;

static class SquadVehiclesTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL SquadVehicles " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static string Go(int[] free, params float[][] metres) { return string.Join(",", M.Assign(metres.ToList(), free.ToList()).Select(x => x.ToString()).ToArray()); }
    static float[] F(params float[] f) { return f; }

    public static int Run()
    {
        // Second vehicles.
        Eq(true, M.Suits(SpawnKind.Ground, SpawnKind.Ground, false), "car and car"); Eq(false, M.Suits(SpawnKind.Ground, SpawnKind.Boat, false), "no boat after a car");
        Eq(false, M.Suits(SpawnKind.Ground, SpawnKind.Helicopter, false), "no helicopter after a car"); Eq(true, M.Suits(SpawnKind.Boat, SpawnKind.Boat, false), "boats");
        Eq(false, M.Suits(SpawnKind.Boat, SpawnKind.Ground, false), "no car after a boat"); Eq(true, M.Suits(SpawnKind.Boat, SpawnKind.Ground, true), "amphibious goes with a boat");
        Eq(false, M.Suits(SpawnKind.Helicopter, SpawnKind.Helicopter, false), "an AI pilot never lands"); Eq(false, M.Suits(SpawnKind.Plane, SpawnKind.Plane, false), "planes alone");

        // Seats.
        Eq("0,0", Go(new[] { 3 }, F(5), F(8)), "room for all");
        Eq("-1,0", Go(new[] { 1 }, F(9), F(5)), "the nearest gets the seat");
        Eq("0,1,1", Go(new[] { 1, 4 }, F(2, 30), F(6, 28), F(7, 25)), "the rest share another one");
        Eq("0,2,2", Go(new[] { 1, 1, 2 }, F(2, 9, 9), F(6, 5, 20), F(7, 5, 20)), "one that takes both beats two");
        Eq("0,-1", Go(new[] { 1, 4 }, F(2, 80), F(6, 75)), "too far to walk");
        Eq("1,-1", Go(new[] { 0, 1 }, F(2, 30), F(6, 32)), "yours is full"); Eq("", Go(new[] { 3 }), "nobody");
        Eq("-1", Go(new int[0], new float[0]), "no vehicle");

        Eq(true, M.ComesAlong(true, F(200)), "following"); Eq(true, M.ComesAlong(false, F(20, 40)), "sent somewhere close"); Eq(false, M.ComesAlong(false, F(20, 90)), "sent away: keeps the order"); Eq(false, M.ComesAlong(false, F()), "nobody");
        Eq(true, M.GetsOut(true, true), "with you, whatever you said before"); Eq(true, M.GetsOut(false, false), "the second vehicle too"); Eq(false, M.GetsOut(false, true), "the tank you manned stays manned");
        Eq(true, M.AimMeansOut(2, 2, 0), "all inside"); Eq(false, M.AimMeansOut(2, 2, 1), "one still outside"); Eq(true, M.AimMeansOut(2, 0, 3), "full"); Eq(false, M.AimMeansOut(0, 4, 0), "empty");
        Eq("Squad: 3 getting in, 2 taking the JEEP", M.EnterToast(3, 2, "the JEEP", 0), "toast"); Eq(null, M.EnterToast(0, 0, "", 0), "nothing to say"); Eq("Squad: no room for 2", M.EnterToast(0, 0, "", 2), "no room");
        Eq("empty, 1 seat", M.Seats(0, 1), "seats"); Eq("2 of 4 seats taken", M.Seats(2, 4), "seats taken");

        // The pickup: whose seat is needed stays at home, the pilot never.
        Eq(2, M.CrewKept(12, 2, 8), "room for both gunners"); Eq(1, M.CrewKept(12, 2, 10), "one gunner"); Eq(0, M.CrewKept(8, 3, 8), "the game's helicopter: the pilot alone"); Eq(3, M.CrewKept(8, 3, 4), "a small squad");

        // Out of the way: half a vehicle is 1.2 x 2.5 m.
        Func<float, float, float, bool, M.Step, M.Step> y = (side, ahead, speed, idle, before) => M.Yield(side, ahead, 1.2f, 2.5f, speed, idle, before);
        Eq(M.Step.Right, y(0.5f, 10f, 8f, false, M.Step.None), "in front, right of the middle"); Eq(M.Step.Left, y(-1.5f, 10f, 8f, false, M.Step.None), "left of it");
        Eq(M.Step.None, y(0.5f, 40f, 8f, false, M.Step.None), "far ahead"); Eq(M.Step.None, y(0.5f, -5f, 8f, false, M.Step.None), "already past");
        Eq(M.Step.Hold, y(3.5f, 10f, 8f, false, M.Step.None), "next to the path: don't walk in"); Eq(M.Step.None, y(9f, 10f, 8f, false, M.Step.None), "well clear");
        Eq(M.Step.Left, y(0.2f, 5f, 8f, false, M.Step.Left), "keeps his side"); Eq(M.Step.Right, y(2.6f, 5f, 8f, false, M.Step.Right), "all the way out");
        Eq(M.Step.Right, y(0.5f, -6f, 0f, true, M.Step.None), "standing behind a parked one"); Eq(M.Step.None, y(0.5f, -6f, 0f, false, M.Step.None), "walking past a parked one"); Eq(M.Step.None, y(3.5f, 5f, 0f, true, M.Step.None), "beside a parked one");
        Eq(10f, M.Beside(10f, 1.2f, 1), "far enough"); Eq(true, M.Beside(0f, 1.2f, 1) < -5f && M.Beside(0f, 1.2f, 2) > 5f, "right behind: both sides"); Eq(true, M.Beside(-1f, 1.2f, 2) < -5f, "his own side");

        // The window.
        Func<string, string, string> keep = (shown, now) => string.Join("", M.Steady(shown.Select(c => c.ToString()).ToList(), now.Select(c => c.ToString()).ToList()).ToArray());
        Eq("abc", keep("", "abc"), "first look"); Eq("abc", keep("abc", "cab"), "rows stay put"); Eq("acd", keep("abc", "dca"), "one gone, a new one at the end"); Eq("", keep("ab", ""), "all gone");
        Eq("ahead,to the right,behind you,to the left,behind you", string.Join(",", new[] { -20f, 90f, 170f, -90f, -180f }.Select(M.Bearing).ToArray()), "where it stands");
        Eq("Get in,Get out,Call back,Get in,Get in", string.Join(",", new[] { MateAt.Foot, MateAt.In, MateAt.Coming, MateAt.Other, MateAt.ToOther }.Select(M.Verb).ToArray()), "what A does");
        Eq(true, M.Here(MateAt.In) && M.Here(MateAt.Coming) && !M.Here(MateAt.Other), "marked");
        Eq("in the JEEP|at a post|on foot", M.StateText(MateAt.Other, "JEEP", true) + "|" + M.StateText(MateAt.Foot, "", true) + "|" + M.StateText(MateAt.Foot, "", false), "state");
        Eq("nobody|You, Miller", M.Names(new List<string>()) + "|" + M.Names(new List<string> { "You", "Miller" }), "names");
        Eq("Exit|Get out of JEEP", WheelModel.GoWord(SquadAim.VehicleOut) + "|" + WheelModel.GoLabel(SquadAim.VehicleOut, "JEEP"), "aimed at yours");

        Console.WriteLine("SquadVehiclesTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
