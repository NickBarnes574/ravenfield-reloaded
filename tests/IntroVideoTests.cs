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

        var f = new IntroFacts();
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "preparing");
        f.SinceShown = IntroVideoModel.PrepareLimit;
        Eq(IntroStep.Fail, IntroVideoModel.Next(f), "never ready");
        f.Prepared = true; f.SinceShown = 1f;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "waits for the music");
        f.MusicReady = true;
        Eq(IntroStep.Play, IntroVideoModel.Next(f), "music ready");
        f.MusicReady = false; f.SinceShown = IntroVideoModel.PrepareLimit;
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
        Eq(IntroStep.Skip, IntroVideoModel.Next(new IntroFacts { Pressed = true }), "a press while preparing");
        Console.WriteLine("Intro video: " + (run - failed) + "/" + run);
        return failed;
    }
}
