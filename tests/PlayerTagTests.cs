// Tests for co-op player identification rules (PlayerTagModel.cs). Run: ./tests/run.sh
using System;
using RavenfieldController;

static class PlayerTagTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL PlayerTag " + what + ": want " + want + ", got " + got); }
    }
    static void Near(float want, float got, string what) { Eq(true, Math.Abs(want - got) < 0.01f, what + " (" + got + ")"); }

    public static int Run()
    {
        var c = NameTags.Contextual;
        var t = PlayerTagModel.Target(10f, true, false, c, 200f, false);
        Near(1f, t.Icon, "10 m icon"); Near(1f, t.Name, "10 m name"); Near(1f, t.Scale, "10 m scale");
        t = PlayerTagModel.Target(20f, true, false, c, 200f, false); Near(1f, t.Name, "20 m name (edge)");
        t = PlayerTagModel.Target(50f, true, false, c, 200f, false);
        Near(1f, t.Icon, "50 m icon"); Near(0f, t.Name, "50 m no name");
        t = PlayerTagModel.Target(50f, true, true, c, 200f, false); Near(1f, t.Name, "50 m looked at: name");
        t = PlayerTagModel.Target(100f, true, false, c, 200f, false); Near(1f, t.Icon, "100 m full"); Near(1f, t.Scale, "100 m full size");
        t = PlayerTagModel.Target(150f, true, false, c, 200f, false); Near(0.7f, t.Icon, "150 m half fade"); Near(0.8f, t.Scale, "150 m half size");
        t = PlayerTagModel.Target(200f, true, false, c, 200f, false); Near(0.4f, t.Icon, "200 m far alpha"); Near(0.6f, t.Scale, "200 m far size");
        t = PlayerTagModel.Target(201f, true, true, c, 200f, false); Near(0f, t.Icon, "past max hidden"); Near(0f, t.Name, "past max no name even looked at");
        t = PlayerTagModel.Target(30f, false, true, c, 200f, false); Near(0f, t.Icon, "behind a wall hidden"); Near(0f, t.Name, "behind a wall no name");
        t = PlayerTagModel.Target(60f, true, false, NameTags.AlwaysShowNames, 200f, false); Near(1f, t.Name, "always: name at 60 m");
        t = PlayerTagModel.Target(5f, true, true, NameTags.IconOnly, 200f, false); Near(1f, t.Icon, "icon only: icon"); Near(0f, t.Name, "icon only: never a name");
        t = PlayerTagModel.Target(5f, true, true, NameTags.Off, 200f, true); Near(0f, t.Icon, "off: nothing"); Eq(false, t.Distance, "off: no distance");
        t = PlayerTagModel.Target(40f, true, false, c, 200f, true); Eq(true, t.Distance, "distance setting on");
        t = PlayerTagModel.Target(40f, true, false, c, 60f, false); Near(0.8f, t.Icon, "max 60: fading starts at 30, 40 m is a third in");
        t = PlayerTagModel.Target(25f, true, false, c, 60f, false); Near(1f, t.Icon, "max 60: 25 m full");
        t = PlayerTagModel.Target(60f, true, false, c, 60f, false); Near(0.4f, t.Icon, "max 60: at max far alpha");
        t = PlayerTagModel.Target(450f, true, false, c, 500f, false); Eq(true, t.Icon > 0.4f && t.Icon < 0.5f, "max 500: 450 m nearly far");

        Eq(true, PlayerTagModel.Aimed(2f, 80f), "2 deg at 80 m: looking");
        Eq(false, PlayerTagModel.Aimed(5f, 80f), "5 deg at 80 m: not looking");
        Eq(true, PlayerTagModel.Aimed(10f, 5f), "10 deg at 5 m: body fills it");

        Near(0.4f, PlayerTagModel.Approach(0f, 1f, 0.1f), "fade in 0.1 s");
        Near(1f, PlayerTagModel.Approach(0.9f, 1f, 0.1f), "fade in clamps");
        Near(0.6f, PlayerTagModel.Approach(1f, 0f, 0.1f), "fade out 0.1 s");
        Near(0.5f, PlayerTagModel.Approach(0.5f, 0.5f, 0.1f), "settled");

        Eq("45 m", PlayerTagModel.DistanceText(45.4f), "distance text");
        Eq("twolf_linz9", PlayerTagModel.Clip("twolf_linz9", 18), "short name kept");
        Eq("JakefromStateBarn…", PlayerTagModel.Clip("JakefromStateBarnes", 18), "long name clipped");
        Eq("", PlayerTagModel.Clip(null, 18), "null name");

        Console.WriteLine("PlayerTag: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
