// Arcade HUD revision: compass + cluster layout (CompassModel.cs) and HQ radio scheduling/wording (HqRadioModel.cs).
using System;
using RavenfieldController;

static class CompassTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static string F(float v) => Math.Round(v, 2).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static int Run()
    {
        // Heading: world +Z north, clockwise.
        Eq("0", F(CompassModel.Heading(0, 0, 1, 0, 1, 0, 123)), "facing +Z is north");
        Eq("90", F(CompassModel.Heading(1, 0, 0, 0, 1, 0, 0)), "facing +X is east");
        Eq("270", F(CompassModel.Heading(-1, 0, 0, 0, 1, 0, 0)), "facing -X is west");
        Eq("180", F(CompassModel.Heading(0, -0.5f, -0.8f, 0, 1, 0, 0)), "pitched down still reads the ground direction");
        Eq("90", F(CompassModel.Heading(0.05f, -0.99f, 0, 0.99f, 0.05f, 0, 0)), "straight down: camera up gives the heading");
        Eq("270", F(CompassModel.Heading(0.05f, 0.99f, 0, 0.99f, -0.05f, 0, 0)), "straight up: reverse of camera up");
        Eq("42", F(CompassModel.Heading(0, -1, 0, 0, 0, 0, 42)), "no usable direction keeps the last heading");
        // Wrap 359 -> 000.
        Eq("2", F(CompassModel.Delta(1, 359)), "001 is 2 degrees right of 359");
        Eq("-2", F(CompassModel.Delta(359, 1)), "359 is 2 degrees left of 001");
        Eq("180", F(Math.Abs(CompassModel.Delta(0, 180))), "opposite");
        Eq("0", F(CompassModel.Wrap(360)), "360 wraps to 0");
        Eq("350", F(CompassModel.Wrap(-10)), "negative wraps");
        Eq("000°", CompassModel.HeadingText(359.7f), "359.7 rounds to 000");
        Eq("030°", CompassModel.HeadingText(30.2f), "readout three digits");
        // Offsets: 150 degree span over the tape, nothing outside.
        Eq("390", F(CompassModel.Offset(105, 30, 780).Value), "75 degrees right = tape edge");
        Eq("null", CompassModel.Offset(106, 30, 780).HasValue ? "value" : "null", "76 degrees right is outside");
        Eq("-26", F(CompassModel.Offset(355, 0, 780).Value), "across north to the left");
        Eq("True", CompassModel.LabelHidden(30, 31).ToString(), "label under the caret is hidden");
        Eq("False", CompassModel.LabelHidden(45, 31).ToString(), "label away from the caret shows");
        // Marks and labels.
        Eq("NE", CompassModel.Label(45), "intercardinal"); Eq("N", CompassModel.Label(360), "360 = N");
        Eq("15", CompassModel.Label(15), "15 numeric"); Eq("330", CompassModel.Label(330), "330 numeric");
        Eq("null", CompassModel.Label(10) ?? "null", "10 has no label");
        Eq("Cardinal", CompassModel.Mark(270).ToString(), "W cardinal"); Eq("Major", CompassModel.Mark(15).ToString(), "15 major");
        Eq("Minor", CompassModel.Mark(10).ToString(), "10 minor"); Eq("None", CompassModel.Mark(12).ToString(), "12 none");

        // Parts by mode and settings.
        var p = ClusterModel.Parts(true, true, false, true);
        Eq("True False False", p.Compass + " " + p.Row + " " + p.Divider, "Spec Ops: compass only, no row or divider");
        p = ClusterModel.Parts(true, true, true, true);
        Eq("True True True", p.Compass + " " + p.Row + " " + p.Divider, "Battle: compass + row + divider");
        p = ClusterModel.Parts(false, true, true, true);
        Eq("False True False", p.Compass + " " + p.Row + " " + p.Divider, "compass off: row alone");
        p = ClusterModel.Parts(true, false, true, true);
        Eq("True False", p.Compass + " " + p.Row, "objectives off: compass alone");
        p = ClusterModel.Parts(false, false, true, true);
        Eq("False", p.Any.ToString(), "both off: no cluster");
        p = ClusterModel.Parts(true, true, true, false);
        Eq("False True", p.Compass + " " + p.Row, "dead: score row stays, compass hides");
        Eq("0", F(ClusterModel.Height(ClusterModel.Parts(false, false, true, true), new ClusterPlan { Rows = 1 })), "nothing shown takes no space");
        Eq(F(ClusterModel.CompassH), F(ClusterModel.Height(ClusterModel.Parts(true, true, false, true), new ClusterPlan { Rows = 1 })), "Spec Ops height = compass only");

        // Responsive objectives: 1920x1080 safe width 1920, 1280x800 = 1728 canvas units.
        float sides = 220f;
        var a = ClusterModel.Plan(5, sides, true, 1920);
        Eq("780 1 False", F(a.Width) + " " + a.Rows + " " + a.Compressed, "5 objectives fit in the compass width");
        a = ClusterModel.Plan(12, sides, true, 1728);
        Eq("1 False", a.Rows + " " + a.Compressed, "12 objectives at 1280x800: one row, full size");
        Eq("True", (a.Width > ClusterModel.CompassMinW && a.Width <= ClusterModel.Cap(1728)).ToString(), "12: panel grew, under the cap");
        a = ClusterModel.Plan(16, sides, true, 1728);
        Eq("1 True", a.Rows + " " + a.Compressed, "16 at 1280x800: tighter spacing, one row");
        a = ClusterModel.Plan(24, sides, true, 1728);
        Eq("2 12,12", a.Rows + " " + string.Join(",", a.PerRow), "24 at 1280x800: two balanced rows");
        Eq("True", (a.Width <= ClusterModel.Cap(1728)).ToString(), "24: never wider than the cap");
        Eq("780", F(ClusterModel.CompassOnlyWidth(1920, 0)), "compass only, no panel: full compass width");
        Eq("780", F(ClusterModel.CompassOnlyWidth(1920, 1300)), "compass only, panel far away: unchanged");
        Eq("670", F(ClusterModel.CompassOnlyWidth(1728, 670)), "compass only at 1280x800: shrinks to clear the mission panel");
        Eq("420", F(ClusterModel.CompassOnlyWidth(1728, 200)), "compass only never below the readable floor");
        Eq("0", F(ClusterModel.CompassShift(-400, 300)), "panel far left: compass stays centered");
        Eq("50", F(ClusterModel.CompassShift(-160, 210)), "floor still under the panel: shift right just enough");
        a = ClusterModel.Plan(25, sides, true, 1728);
        Eq("13,12", string.Join(",", a.PerRow), "odd count: first row one longer");
        int total = 0; foreach (var n in ClusterModel.Plan(40, sides, true, 1728).PerRow) total += n;
        Eq("40", total.ToString(), "every objective kept in wrapped rows");
        a = ClusterModel.Plan(0, sides, true, 1920);
        Eq("780", F(a.Width), "scores only, compass width");
        Eq("1,1,1", string.Join(",", ClusterModel.Balanced(3, 3)), "balanced 3/3");

        // HQ radio wording and scheduling.
        Eq("100", HqRadioModel.RoundMeters(95).ToString(), "95 -> 100");
        Eq("90", HqRadioModel.RoundMeters(94).ToString(), "94 -> 90");
        Eq("250", HqRadioModel.RoundMeters(260).ToString(), "260 -> 250");
        Eq("500", HqRadioModel.RoundMeters(475).ToString(), "475 -> 500");
        Eq("500", HqRadioModel.RoundMeters(520).ToString(), "520 -> 500");
        Eq("north", HqRadioModel.Direction(0, 10), "+Z north"); Eq("east", HqRadioModel.Direction(10, 0), "+X east");
        Eq("southwest", HqRadioModel.Direction(-5, -5), "southwest"); Eq("north", HqRadioModel.Direction(-1, 10), "near north");
        var intel = new HqEvent { Kind = HqKind.EnemyArmor, Objective = "Farm", Meters = 300, Direction = "east", What = "armor" };
        Eq("All units, enemy armor reported 300 meters east of Farm.", HqRadioModel.Line(intel, n => 0), "intel names an objective, no 'your position'");
        intel.Meters = 50;
        Eq("All units, enemy armor reported near Farm.", HqRadioModel.Line(intel, n => 0), "intel right at the objective");
        foreach (HqKind k in Enum.GetValues(typeof(HqKind)))
            for (int i = 0; i < 4; i++)
            {
                string l = HqRadioModel.Line(new HqEvent { Kind = k, Objective = "Farm", Meters = 200, Direction = "north", What = "armor" }, n => Math.Min(i, n - 1));
                Eq("False", (l.Contains("your position") || l.Contains("o'clock")).ToString(), "shared line has no relative reference " + k + i);
            }
        Eq("False", HqRadioModel.Allowed(HqLevel.Off, HqKind.Lost).ToString(), "Off says nothing");
        Eq("False", HqRadioModel.Allowed(HqLevel.Low, HqKind.EnemyArmor).ToString(), "Low: no intel");
        Eq("True", HqRadioModel.Allowed(HqLevel.Low, HqKind.Lost).ToString(), "Low: objectives");
        Eq("True", HqRadioModel.TicketsLow(40, 200).ToString(), "under a quarter is low");
        Eq("False", HqRadioModel.TicketsLow(60, 200).ToString(), "above a quarter is not");

        var s = new HqScheduler(); s.Reset(0f);
        Eq("False warmup", s.Offer(new HqEvent { Kind = HqKind.Lost, Objective = "Farm", Time = 5 }, HqLevel.Normal, 5) + " " + s.LastReason, "warmup after match start");
        Eq("True", s.Offer(new HqEvent { Kind = HqKind.Lost, Objective = "Farm", Time = 20 }, HqLevel.Normal, 20).ToString(), "queued");
        Eq("null", (s.Next(HqLevel.Normal, 20, false) == null ? "null" : "x"), "radio busy: waits");
        var got = s.Next(HqLevel.Normal, 21, true);
        Eq("Lost", got != null ? got.Kind.ToString() : "null", "spoken when free");
        Eq("False duplicate", s.Offer(new HqEvent { Kind = HqKind.Lost, Objective = "Farm", Time = 30 }, HqLevel.Normal, 30) + " " + s.LastReason, "same news suppressed");
        Eq("True", s.Offer(new HqEvent { Kind = HqKind.Secured, Objective = "Docks", Time = 31 }, HqLevel.Normal, 31).ToString(), "other news queued");
        Eq("null", s.Next(HqLevel.Normal, 32, true) == null ? "null" : "x", "minimum gap between lines");
        Eq("null", s.Next(HqLevel.Normal, 41, true) == null ? "null" : "x", "stale after 8 s: dropped, never said late");
        Eq("0", s.Queued.ToString(), "queue empty after stale drop");
        // Several AI reporters, one contact: one report.
        s.Reset(0f);
        Eq("True", s.Offer(new HqEvent { Kind = HqKind.EnemyArmor, Objective = "Farm", ContactKey = "v1", Time = 100 }, HqLevel.Normal, 100).ToString(), "first reporter");
        Eq("False", s.Offer(new HqEvent { Kind = HqKind.EnemyArmor, Objective = "Docks", ContactKey = "v1", Time = 100.5f }, HqLevel.Normal, 100.5f).ToString(), "second reporter of the same tank");
        s.Next(HqLevel.Normal, 101, true);
        Eq("False duplicate contact", s.Offer(new HqEvent { Kind = HqKind.EnemyArmor, Objective = "Hill", ContactKey = "v1", Time = 150 }, HqLevel.Normal, 150) + " " + s.LastReason, "same tank later: still one report");
        // Bulk sync (a co-op guest's first update): no announcements.
        s.Reset(0f);
        s.Offer(new HqEvent { Kind = HqKind.Lost, Objective = "A", Time = 60 }, HqLevel.Normal, 60);
        s.Offer(new HqEvent { Kind = HqKind.Lost, Objective = "B", Time = 60.2f }, HqLevel.Normal, 60.2f);
        Eq("False burst", s.Offer(new HqEvent { Kind = HqKind.Secured, Objective = "C", Time = 60.4f }, HqLevel.Normal, 60.4f) + " " + s.LastReason, "third change in 2 s = bulk");
        Eq("0", s.Queued.ToString(), "bulk clears queued objective news");
        // Reset between matches.
        s.Offer(new HqEvent { Kind = HqKind.EnemyAir, Objective = "A", Time = 90 }, HqLevel.Normal, 90);
        s.Reset(200f);
        Eq("0", s.Queued.ToString(), "reset clears the queue");
        // Priority: lost before intel.
        s.Reset(0f);
        s.Offer(new HqEvent { Kind = HqKind.EnemyAir, Objective = "A", Time = 50 }, HqLevel.Normal, 50);
        s.Offer(new HqEvent { Kind = HqKind.Lost, Objective = "B", Time = 50 }, HqLevel.Normal, 50);
        Eq("Lost", s.Next(HqLevel.Normal, 50, true).Kind.ToString(), "priority");

        Console.WriteLine("Compass+HQ: " + (run - failed) + "/" + run);
        return failed;
    }
}
