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

    public static int Run()
    {
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(0f, 0f)), "just up keeps");
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(3f, 0.05f)), "ready for a frame keeps");
        Eq(BlackoutStep.Reveal, BlackoutModel.Next(F(3f, 0.1f)), "ready and settled reveals");
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(7.9f, 0f)), "not ready before timeout keeps");
        Eq(BlackoutStep.Reveal, BlackoutModel.Next(F(8f, 0f)), "timeout reveals (safety net)");
        Eq(BlackoutStep.Keep, BlackoutModel.Next(F(100f, 0f, 0f)), "no timeout keeps");
        Eq(BlackoutStep.Reveal, BlackoutModel.Next(F(3f, 0f, 8f, 0.1f)), "revealing continues");
        Eq(BlackoutStep.Done, BlackoutModel.Next(F(3f, 0f, 8f, 0.25f)), "reveal finished");
        Eq(1f, BlackoutModel.Alpha(F(1f, 0f)), "full while covering");
        Eq(true, Math.Abs(BlackoutModel.Alpha(F(1f, 0f, 8f, 0.125f)) - 0.5f) < 0.001f, "half way through the fade");
        Eq(0f, BlackoutModel.Alpha(F(1f, 0f, 8f, 1f)), "faded out");
        Eq(false, BlackoutModel.ShowText(0.5f), "no text for short waits");
        Eq(true, BlackoutModel.ShowText(0.6f), "text once it lasts");
        Eq("Deploying in 4", BlackoutModel.DeployStatus(4, true), "countdown");
        Eq("Preparing your soldier", BlackoutModel.DeployStatus(0, true), "zero seconds");
        Eq("Preparing your soldier", BlackoutModel.DeployStatus(4, false), "mode shows no time");
        Console.WriteLine("Blackout: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
