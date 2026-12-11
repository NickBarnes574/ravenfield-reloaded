using System;

static class SeatStepTests
{
    public static int Run()
    {
        int run = 0, failed = 0;
        Action<int, int, string> eq = (w, g, what) => { run++; if (w != g) { failed++; Console.WriteLine("FAIL SeatStep " + what + ": want " + w + " got " + g); } };
        Func<int, bool> all = i => true;
        eq(1, RavenfieldController.SeatStepModel.Next(4, 0, 1, all), "next");
        eq(3, RavenfieldController.SeatStepModel.Next(4, 0, -1, all), "previous wraps");
        eq(0, RavenfieldController.SeatStepModel.Next(4, 3, 1, all), "next wraps");
        eq(3, RavenfieldController.SeatStepModel.Next(4, 1, 1, i => i != 2), "skips taken");
        eq(-1, RavenfieldController.SeatStepModel.Next(4, 1, 1, i => false), "none free");
        eq(-1, RavenfieldController.SeatStepModel.Next(1, 0, 1, all), "one seat");
        eq(0, RavenfieldController.SeatStepModel.Next(2, 1, -1, all), "two seats back");
        eq(-1, RavenfieldController.SeatStepModel.Next(3, 0, 0, all), "no direction");
        Console.WriteLine("SeatStep: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
