// When the intro video plays and what ends it (IntroVideoModel.cs).
using System;
using RavenfieldController;

static class IntroVideoTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var none = new[] { "ravenfield.exe" };
        Eq(null, IntroVideoModel.WhyNot(IntroVideoMode.EveryLaunch, true, true, false, none), "every launch, seen before");
        Eq(null, IntroVideoModel.WhyNot(IntroVideoMode.FirstLaunch, false, true, false, none), "first launch");
        Eq("seen before", IntroVideoModel.WhyNot(IntroVideoMode.FirstLaunch, true, true, false, none), "first launch only, second time");
        Eq("off", IntroVideoModel.WhyNot(IntroVideoMode.Off, false, true, false, none), "off");
        Eq("no intro.webm", IntroVideoModel.WhyNot(IntroVideoMode.EveryLaunch, false, false, false, none), "file missing");
        Eq("benchmark run", IntroVideoModel.WhyNot(IntroVideoMode.EveryLaunch, false, true, true, none), "benchmark");
        Eq("-nointro", IntroVideoModel.WhyNot(IntroVideoMode.EveryLaunch, false, true, false, new[] { "x", "-NoIntro" }), "the game's own argument");
        Eq("joining a friend", IntroVideoModel.WhyNot(IntroVideoMode.EveryLaunch, false, true, false, new[] { "x", "+connect_lobby", "1" }), "Steam invite");
        Eq(null, IntroVideoModel.WhyNot(IntroVideoMode.EveryLaunch, false, true, false, null), "no arguments");

        // Logo screens, with the menu coming up under the last one.
        var f = new IntroFacts { Prepared = true, MusicReady = true, MenuReady = true };
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "logo screens first");
        f.CardsRead = true; f.MenuReady = false;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "last one up, menu still loading");
        f.SinceRead = IntroVideoModel.LoadLimit;
        Eq(IntroStep.OpenMenu, IntroVideoModel.Next(f), "loading takes too long: bring it up anyway");
        f.SinceRead = 0f; f.MenuReady = true;
        Eq(IntroStep.OpenMenu, IntroVideoModel.Next(f), "menu loaded");
        f.MenuAsked = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "menu coming up");
        f.SinceAsked = IntroVideoModel.MenuLimit;
        Eq(IntroStep.Fail, IntroVideoModel.Next(f), "the menu never comes");
        f.SinceAsked = 1f; f.MenuUp = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "the last one fades out first");
        f.CardsOver = true;
        Eq(IntroStep.Play, IntroVideoModel.Next(f), "then the video");

        f = new IntroFacts { CardsRead = true, CardsOver = true, MenuAsked = true, MenuUp = true };
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "preparing");
        f.SinceOver = IntroVideoModel.PrepareLimit;
        Eq(IntroStep.Fail, IntroVideoModel.Next(f), "never ready");
        f.Prepared = true; f.SinceOver = 1f;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "waits for the music");
        f.SinceOver = IntroVideoModel.PrepareLimit;
        Eq(IntroStep.Play, IntroVideoModel.Next(f), "ready at the last moment still plays");
        f.Playing = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "playing");
        f.SinceAdvance = IntroVideoModel.StuckLimit;
        Eq(IntroStep.Fail, IntroVideoModel.Next(f), "picture stands still");
        f.Ended = true;
        Eq(IntroStep.End, IntroVideoModel.Next(f), "ended wins over standing still");
        f.Error = true;
        Eq(IntroStep.Fail, IntroVideoModel.Next(f), "error");
        f.Pressed = true;
        Eq(IntroStep.Skip, IntroVideoModel.Next(f), "a press always wins");

        var c = new IntroCards(4);
        Eq(0f, c.Alpha, "starts black");
        c.Step(1f); Eq(1f, c.Alpha, "first one stands"); Eq(0, c.Index, "first one");
        c.Step(1.5f); Eq(1, c.Index, "second after one slot");
        c.Step(2.5f); c.Step(2.5f); Eq(3, c.Index, "last one"); Eq(false, c.Read, "not read yet");
        c.Step(1.5f); Eq(true, c.Read, "read");
        c.Step(60f); Eq(1f, c.Alpha, "stays as long as it has to"); Eq(false, c.Over, "still there");
        c.Leave(); c.Step(0.2f); Eq(true, c.Alpha > 0f && c.Alpha < 1f, "fades out"); c.Step(0.2f); Eq(true, c.Over, "over"); Eq(0f, c.Alpha, "gone");
        c = new IntroCards(4);
        c.Step(1f); c.Skip(); c.Step(0.2f); Eq(true, c.Alpha < 1f, "a press fades it at once"); c.Step(0.2f); Eq(3, c.Index, "then the last one");
        c.Step(0.36f); Eq(true, c.Read, "which needn't be read"); c.Skip(); c.Step(5f); Eq(1f, c.Alpha, "and doesn't go on a press");
        Eq(true, new IntroCards(0).Over && new IntroCards(0).Read, "none in this build");
        Console.WriteLine("Intro video: " + (run - failed) + "/" + run);
        return failed;
    }
}
