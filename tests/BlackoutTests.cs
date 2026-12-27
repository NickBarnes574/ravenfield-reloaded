// Blackout rules (BlackoutModel.cs, TR-2 / TR-3).
using System;
using RavenfieldController;

static class BlackoutTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static BlackoutFacts F(float shown, float ready, float timeout = 8f, float reveal = -1f)
        => new BlackoutFacts { SinceShown = shown, ReadyFor = ready, Timeout = timeout, SinceReveal = reveal };

    // Drawn frames strictly between hidden and shown, plus the last one.
    static int Steps(float ms, bool wait, float dt)
    {
        var c = new CoverFade();
        c.Start(ms, wait);
        int n = 1;
        while (c.Step(dt) < 0.999f) n++;
        return n;
    }

    public static int Run()
    {
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(0f, 0f)), "just up keeps");
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(3f, 0.05f)), "ready for a frame keeps");
        Eq(BlackoutStep.Reveal, BlackoutModel.Next(F(3f, 0.1f)), "ready and settled reveals");
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(7.9f, 0f)), "not ready before timeout keeps");
        Eq(BlackoutStep.Reveal, BlackoutModel.Next(F(8f, 0f)), "timeout reveals (safety net)");
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(100f, 0f, 0f)), "no timeout keeps");
        Eq(BlackoutStep.Reveal, BlackoutModel.Next(F(3f, 0f, 8f, 0.1f)), "revealing continues");
        Eq(BlackoutStep.Done, BlackoutModel.Next(F(3f, 0f, 8f, BlackoutModel.FadeOut)), "reveal finished");
        Eq(1f, BlackoutModel.Alpha(F(1f, 0f)), "full while covering");
        Eq(true, Math.Abs(BlackoutModel.Alpha(F(1f, 0f, 8f, BlackoutModel.FadeOut / 2f)) - 0.5f) < 0.001f, "half way through the fade");
        Eq(0f, BlackoutModel.Alpha(F(1f, 0f, 8f, 1f)), "faded out");
        Eq(false, BlackoutModel.ShowText(0.5f), "no text for short waits");
        Eq(true, BlackoutModel.ShowText(0.6f), "text once it lasts");
        Eq("Deploying in 4", BlackoutModel.DeployStatus(4, true), "countdown");
        Eq("Preparing your soldier", BlackoutModel.DeployStatus(0, true), "zero seconds");
        Eq("Preparing your soldier", BlackoutModel.DeployStatus(4, false), "mode shows no time");

        // Full-screen fades (Nick 27 Dec): long frames around a scene change must not use the fade up.
        Eq(true, Steps(250f, false, 1f / 60f) >= 15, "a quarter second at 60 fps is 15 drawn steps");
        Eq(true, Steps(400f, false, 1f / 30f) >= 12, "at 30 fps it is as long");
        var c = new CoverFade();
        c.Start(400f, true);
        Eq(0f, c.Step(2.6f), "the long frame before a reveal moves nothing");
        Eq(0f, c.Step(0.016f), "one smooth frame is not enough");
        Eq(true, c.Step(0.016f) > 0f, "the second one starts the fade");
        float before = c.Step(0.016f), after = c.Step(1.5f);
        Eq(true, after - before < 0.1f, "a long frame inside the fade is one small step, not a cut");
        c.Start(400f, true);
        int waited = 0;
        while (c.Step(0.08f) <= 0f) waited++;
        Eq(true, waited >= 6 && waited <= 8, "never smooth: starts after about 0.6 s anyway");
        c.Start(400f, true);
        int n = 0;
        while (c.Step(0.3f) < 1f) n++;
        Eq(true, n <= 8, "a machine that stays very slow is not held up");
        c.Start(0f, true);
        Eq(1f, c.Step(0.016f), "animations off: at once");
        Console.WriteLine("Blackout: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
