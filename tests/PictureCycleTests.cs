// The changing pictures on the custom content screen (PictureCycleModel.cs, CustomArt.After).
using System;
using System.Collections.Generic;
using RavenfieldController;

static class PictureCycleTests
{
    static int run, failed;
    static void Ok(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }

    public static int Run()
    {
        // 30 fps for a minute: a change every five seconds, each fade one second.
        var c = new PictureCycle(5000, 1000);
        var starts = new List<float>(); float now = 0f, began = 0f; bool was = false;
        for (int i = 0; i < 1800; i++)
        {
            now += 1f / 30f; float t = c.Step(1f / 30f, true);
            if (c.Fading && !was) { starts.Add(now); began = now; }
            if (t >= 1f) Ok(Math.Abs(now - began - 1f) < 0.1f, "fade takes a second, took " + (now - began));
            was = c.Fading;
        }
        Ok(starts.Count == 11 || starts.Count == 12, "changes in a minute: " + starts.Count);
        for (int i = 1; i < starts.Count; i++) Ok(Math.Abs(starts[i] - starts[i - 1] - 5f) < 0.1f, "five seconds each, was " + (starts[i] - starts[i - 1]));

        // A three second frame in the middle of a fade holds it: no step larger than a twentieth.
        c = new PictureCycle(5000, 1000); float prev = 0f, biggest = 0f; int n = 0;
        for (float t = 0f; t < 1f && n < 1000; n++) { t = c.Step(n % 10 == 5 ? 3f : 1f / 30f, true); biggest = Math.Max(biggest, t - prev); prev = t; }
        Ok(prev >= 1f, "ends"); Ok(biggest <= 0.0501f, "long frames don't skip the fade: " + biggest);

        // Steadily slow frames: still a fade, only longer.
        c = new PictureCycle(5000, 1000); prev = 0f; n = 0; int steps = 0;
        for (float t = 0f; t < 1f && n < 1000; n++) { t = c.Step(0.2f, true); if (t > prev) steps++; prev = t; }
        Ok(steps >= 19, "slow machine: " + steps + " steps");

        // The next picture is asked for halfway, and nothing changes until it is there.
        c = new PictureCycle(5000, 1000);
        c.Step(2.4f, false); Ok(!c.WantsNext, "not yet"); c.Step(0.2f, false); Ok(c.WantsNext, "halfway");
        for (int i = 0; i < 100; i++) Ok(c.Step(1f, false) == 0f && !c.Fading, "waits for the picture");
        c.Step(0.01f, true); Ok(c.Fading && !c.WantsNext, "starts when it is there");

        // Menu animations off: changes at once, still every five seconds.
        c = new PictureCycle(5000, 0);
        Ok(c.Step(4.9f, true) == 0f && c.Step(0.2f, true) == 1f && !c.Fading && c.Step(4.9f, true) == 0f, "no fade");

        // Order: every other picture once, the first one last.
        var names = new[] { "a", "b", "c", "d", "e" };
        for (int s = 0; s < 20; s++)
        {
            var l = CustomArt.After(names, "c", new Random(s));
            Ok(l.Count == 5 && l[4] == "c" && new HashSet<string>(l).Count == 5, "round " + string.Join("", l.ToArray()));
        }
        Ok(CustomArt.After(new[] { "a" }, "a", new Random(1)).Count == 0, "one picture: nothing to change to");
        Ok(CustomArt.After(new string[0], null, new Random(1)).Count == 0, "no pictures");
        Console.WriteLine("picture cycle: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
