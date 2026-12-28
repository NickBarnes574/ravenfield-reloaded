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

        // The stare, where the menu scene comes up.
        Eq(IntroVideoModel.BreakAt, IntroVideoModel.BreakFor(42.6), "the video with the close-up has one");
        Eq(0f, IntroVideoModel.BreakFor(29.5), "the first version has none: wait before it");
        f = new IntroFacts { Prepared = true, Playing = true, AtBreak = true };
        Eq(IntroStep.Pause, IntroVideoModel.Next(f), "the stare: wait for the menu");
        f.Paused = true; f.MenuReady = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "the sound hands over first");
        f.Still = true; f.MenuReady = false;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "menu still loading");
        f.SinceBreak = IntroVideoModel.LoadLimit;
        Eq(IntroStep.OpenMenu, IntroVideoModel.Next(f), "loading takes too long: bring it up anyway");
        f.SinceBreak = 0f; f.MenuReady = true;
        Eq(IntroStep.OpenMenu, IntroVideoModel.Next(f), "menu loaded");
        f.MenuAsked = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "menu coming up");
        f.Pressed = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "a press while it comes up waits for it");
        f.SinceBreak = IntroVideoModel.MenuLimit;
        Eq(IntroStep.Fail, IntroVideoModel.Next(f), "the menu never comes");
        f.SinceBreak = 1f; f.MenuUp = true;
        Eq(IntroStep.Skip, IntroVideoModel.Next(f), "then the press counts");
        f.Pressed = false;
        Eq(IntroStep.Resume, IntroVideoModel.Next(f), "menu up: go on");
        f.Paused = false;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "the stare comes once");

        // The start screen at the end.
        Eq(true, IntroVideoModel.TitleFor(42.4) > 41.2f && IntroVideoModel.TitleFor(42.4) < 41.5f, "just before the title fades");
        Eq(float.MaxValue, IntroVideoModel.TitleFor(29.5), "the first version has no start screen");
        f = new IntroFacts { Prepared = true, Playing = true, AtBreak = true, MenuUp = true, MenuAsked = true, AtTitle = true };
        Eq(IntroStep.Title, IntroVideoModel.Next(f), "the title is up: start screen");
        f.Waiting = true; f.SinceAdvance = 600f; f.SinceShown = 600f; f.SinceBreak = 600f;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "it waits as long as it takes");
        f.Error = true; f.Ended = true;
        Eq(IntroStep.Wait, IntroVideoModel.Next(f), "nothing but a press ends it");
        f.Pressed = true;
        Eq(IntroStep.Start, IntroVideoModel.Next(f), "a press starts");
        Console.WriteLine("Intro video: " + (run - failed) + "/" + run);
        return failed;
    }
}
