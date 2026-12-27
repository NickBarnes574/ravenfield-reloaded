// SO-03 vehicle drops (So03DropModel.cs): settings, slots, kinds, canopy sizes, spot search, descent, co-op messages.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class So03DropTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }

    public static int Run()
    {
        // Settings: default Off, empty slots; round trip.
        var s = So03Settings.From(null);
        True(!s.On, "default off");
        Eq("3", s.P1.Count.ToString(), "three slots");
        Eq("0", s.Count(1).ToString(), "no picks");
        var f = new Dictionary<string, string> { { So03DropModel.KOn, "1" }, { So03DropModel.KP1, "Tank@official||Jeep@ws:12" }, { So03DropModel.KP2, "Heli@official" } };
        s = So03Settings.From(f);
        True(s.On, "on");
        Eq("Tank@official,,Jeep@ws:12", string.Join(",", s.P1.ToArray()), "p1 slots keep their place");
        Eq("2", s.Count(1).ToString(), "p1 count");
        Eq("Heli@official,,", string.Join(",", s.For(2).ToArray()), "p2 padded");
        Eq("Tank@official||Jeep@ws:12", So03DropModel.EncodeSlots(s.P1), "encode keeps gaps");
        Eq("", So03DropModel.EncodeSlots(So03DropModel.EmptySlots()), "all empty encodes to nothing");
        Eq("a|b|c", So03DropModel.EncodeSlots(new List<string> { "a", "b", "c", "d" }), "extra slots dropped");
        Eq("a/x||", So03DropModel.EncodeSlots(new List<string> { "a|x" }), "bar in a key cannot split slots");

        // Kinds.
        Eq("Parachute", So03DropModel.KindFor("Ground", false).ToString(), "ground parachutes");
        Eq("Helicopter", So03DropModel.KindFor("Helicopter", false).ToString(), "heli flown in");
        Eq("None", So03DropModel.KindFor("Plane", false).ToString(), "no planes");
        Eq("None", So03DropModel.KindFor("Turret", false).ToString(), "no turrets");
        Eq("None", So03DropModel.KindFor("Boat", false).ToString(), "no boats");
        Eq("Parachute", So03DropModel.KindFor("Boat", true).ToString(), "amphibious counts as ground");
        Eq("Planes can't be dropped", So03DropModel.NotDroppable("Plane"), "plane reason");
        True(So03DropModel.NotDroppable("Ground") == null, "ground droppable");

        // Canopies: bigger vehicle, bigger (or more) parachutes.
        Eq("1", So03DropModel.Canopies(2f, 4f, 1500f).ToString(), "jeep 1 canopy");
        Eq("2", So03DropModel.Canopies(3f, 7f, 0f).ToString(), "apc 2 canopies");
        Eq("3", So03DropModel.Canopies(3.6f, 9f, 0f).ToString(), "tank 3 canopies");
        Eq("3", So03DropModel.Canopies(2f, 4f, 45000f).ToString(), "heavy by mass");
        float small = So03DropModel.CanopyDiameter(2f, 4f, 1), big = So03DropModel.CanopyDiameter(3f, 7f, 1);
        True(big > small, "larger vehicle, larger canopy");
        True(So03DropModel.CanopyDiameter(0.5f, 0.5f, 1) >= So03DropModel.MinCanopy, "min canopy");
        True(So03DropModel.CanopyDiameter(40f, 40f, 1) <= So03DropModel.MaxCanopy, "max canopy");
        Eq("1", So03DropModel.CanopyOffsets(1, 10f).Count.ToString(), "one offset");
        var three = So03DropModel.CanopyOffsets(3, 10f);
        Eq("3", three.Count.ToString(), "three offsets");
        float minGap = float.MaxValue;
        for (int i = 0; i < three.Count; i++) for (int j = i + 1; j < three.Count; j++)
            minGap = Math.Min(minGap, (float)Math.Sqrt(Math.Pow(three[i][0] - three[j][0], 2) + Math.Pow(three[i][1] - three[j][1], 2)));
        True(minGap >= 9f, "cluster canopies barely overlap (" + minGap + ")");
        True(So03DropModel.RiserLength(10f, 3f) > 10f, "risers longer than the canopy");

        // Spot search: the smoke first, then nearest rings, never past SearchRadius.
        var spots = So03DropModel.Spots(4f);
        Eq("0,0", spots[0][0] + "," + spots[0][1], "smoke itself first");
        float last = 0f; bool ordered = true, inside = true;
        foreach (var p in spots) { float d = (float)Math.Sqrt(p[0] * p[0] + p[1] * p[1]); if (d + 0.01f < last) ordered = false; last = d; if (d > So03DropModel.SearchRadius + 0.01f) inside = false; }
        True(ordered, "nearest first");
        True(inside, "within search radius");
        True(spots.Count >= 20, "enough spots (" + spots.Count + ")");

        // Descent: free fall, steady under canopy, flare at the bottom; a 90 m drop takes about 12-16 s.
        Eq("22", So03DropModel.Speed(80f, 0.5f).ToString(), "free fall");
        Eq("7", So03DropModel.Speed(50f, 5f).ToString(), "canopy speed");
        True(So03DropModel.Speed(1f, 10f) < 4f, "flare slows touchdown");
        float h = So03DropModel.DropHeight, t = 0f;
        while (h > 0f && t < 60f) { h -= So03DropModel.Speed(h, t) * 0.02f; t += 0.02f; }
        True(t > 10f && t < 17f, "descent time " + t.ToString("0.0"));

        // Wheel availability.
        Eq("Deploy first", So03DropModel.Unavailable(false, false, false, false), "dead");
        Eq("Leave your vehicle first", So03DropModel.Unavailable(true, true, false, false), "seated");
        Eq("Another drop is under way", So03DropModel.Unavailable(true, false, true, false), "busy");
        Eq("Waiting for the host", So03DropModel.Unavailable(true, false, false, true), "guest waiting");
        True(So03DropModel.Unavailable(true, false, false, false) == null, "available");
        Eq("Drop: M1 Tank", So03DropModel.Label("M1 Tank"), "label");

        // Co-op messages.
        var cfg = So03DropModel.EncodeConfig(true, new List<string> { "A@official", "", "C@ws:5" }, new List<bool> { true, false, false });
        Eq("1;A@official||C@ws:5;1,0,0", cfg, "config encode");
        bool on; List<string> sl; List<bool> used;
        True(So03DropModel.TryDecodeConfig(cfg, out on, out sl, out used), "config decode");
        Eq("True A@official,,C@ws:5 True,False,False", on + " " + string.Join(",", sl.ToArray()) + " " + string.Join(",", used.Select(u => u.ToString()).ToArray()), "config fields");
        True(!So03DropModel.TryDecodeConfig("garbage", out on, out sl, out used), "bad config");
        True(So03DropModel.TryDecodeConfig("0;;0,0,0", out on, out sl, out used) && !on && sl.All(x => x == ""), "empty config");

        var r = new So03DropModel.Request { Seq = 4, Slot = 2, X = 10.5f, Y = -3f, Z = 1234.25f };
        Eq("4;2;10.5;-3;1234.25", r.Encode(), "request encode");
        So03DropModel.Request back;
        True(So03DropModel.Request.TryDecode(r.Encode(), out back) && back.Seq == 4 && back.Slot == 2 && Math.Abs(back.Z - 1234.25f) < 0.01f, "request round trip");
        True(!So03DropModel.Request.TryDecode("4;3;0;0;0", out back), "slot out of range");
        True(!So03DropModel.Request.TryDecode("0;1;0;0;0", out back), "seq must be positive");
        True(!So03DropModel.Request.TryDecode("", out back), "empty request");
        True(So03DropModel.IsNew(3, 4) && !So03DropModel.IsNew(4, 4), "seq newness");

        int seq; string why;
        True(So03DropModel.TryDecodeAck(So03DropModel.EncodeAck(7, ""), out seq, out why) && seq == 7 && why == "", "ack ok");
        True(So03DropModel.TryDecodeAck(So03DropModel.EncodeAck(8, "No room; here"), out seq, out why) && why == "No room, here", "ack reason");

        var fx = new List<So03DropModel.Fx> { new So03DropModel.Fx { Vehicle = 123456, Canopies = 2, Diameter = 12.2f, Riser = 15f, Top = 2.5f }, new So03DropModel.Fx { Vehicle = 9, Canopies = 1, Diameter = 7f, Riser = 8f, Top = 1f } };
        var fxs = So03DropModel.EncodeFx(fx);
        Eq("123456:2:12.2:15:2.5,9:1:7:8:1", fxs, "fx encode");
        var fb = So03DropModel.DecodeFx(fxs + ",bad");
        Eq("2", fb.Count.ToString(), "fx decode skips junk");
        Eq("123456 2", fb[0].Vehicle + " " + fb[0].Canopies, "fx fields");
        Eq("0", So03DropModel.DecodeFx("").Count.ToString(), "fx empty");

        // Signal smoke: tall and narrow, one color per kind, never forever.
        True(SignalSmokeModel.Height >= 50f && SignalSmokeModel.Height <= 80f, "column stands 50-80 m tall: " + SignalSmokeModel.Height);
        True(SignalSmokeModel.TopWidth < SignalSmokeModel.Height / 4f, "column is narrow (top " + SignalSmokeModel.TopWidth + " m)");
        True(SignalSmokeModel.MaxParticles >= SignalSmokeModel.Rate * SignalSmokeModel.Lifetime, "particle cap holds a full column");
        Eq("yellow green purple", SignalSmokeModel.ColorName(SignalKind.Vehicle) + " " + SignalSmokeModel.ColorName(SignalKind.Paras) + " " + SignalSmokeModel.ColorName(SignalKind.Air), "color names");
        var cv = SignalSmokeModel.Color(SignalKind.Vehicle); var cp = SignalSmokeModel.Color(SignalKind.Paras); var ca = SignalSmokeModel.Color(SignalKind.Air);
        True(cv[0] != cp[0] && cp[1] != ca[1] && ca[2] != cv[2], "three different colors");
        var li = SignalSmokeModel.Lighten(ca, 1f);
        True(Math.Abs(li[0] - 1f) < 1e-4 && Math.Abs(li[1] - 1f) < 1e-4, "lighten 1 = white");
        Eq("30", SignalSmokeModel.Seconds(0f).ToString(), "short call still smokes 30 s");
        Eq("45", SignalSmokeModel.Seconds(25f).ToString(), "parachute drop: arrival + 20 s");
        Eq("120", SignalSmokeModel.Seconds(400f).ToString(), "capped at 2 minutes");
        True(SignalSmokeModel.AlphaKeys[0][1] == 0f && SignalSmokeModel.AlphaKeys[SignalSmokeModel.AlphaKeys.Length - 1][1] == 0f, "puffs fade in and out");

        Console.WriteLine("So03DropTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
