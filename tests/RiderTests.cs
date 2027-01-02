// The two on a snowmobile sit up over their seats, whatever pose the game has for its quad: bent far ahead, hips ahead of the seat.
using System;
using RavenfieldController;

static class RiderTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL RiderTests " + what); } }
    static float Gap(V3 a, V3 b) { return (a - b).Length; }
    static bool Same(Q4 a, Q4 b) { return Math.Abs(a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W) > .99999f; }

    public static int Run()
    {
        var arm = SoldierMotionTests.Arms(); const int R = SoldierMotion.HandR, L = SoldierMotion.HandL; var seat = new V3(0f, 0f, 0f);
        foreach (var spec in new[] { VehicleSpec.Titan, VehicleSpec.A1 }) foreach (float bent in new[] { 0f, 25f, 45f }) foreach (float ahead in new[] { -.1f, .1f, .25f }) foreach (int kind in new[] { 0, 1, 2 })
        {
            bool drives = kind < 2, yours = kind == 1; string at = " " + spec.Id + " bent " + bent + " hips " + ahead + (drives ? (yours ? " you" : " driver") : " passenger"); var r = SoldierMotionTests.Stand(); var hips = new V3(0f, .08f, ahead); SoldierMotion.TurnFrom(1, Q4.Turn(new V3(1f, 0f, 0f), bent), r);
            foreach (int k in new[] { 13, 16 }) { float side = k == 16 ? 1f : -1f; r[k] = SoldierMotionTests.Along(new V3(.4f * side, -.25f, .9f)); r[k + 1] = SoldierMotionTests.Along(new V3(0f, -.95f, -.1f)); }
            var was = new V3[19]; SoldierMotion.Place(hips, r, arm, was); var r0 = (Q4[])r.Clone(); var p = new V3[19]; var g = spec.Bars + spec.Grip - spec.Seats[0]; var gripR = new V3(g.X, g.Y, g.Z); var gripL = new V3(-g.X, g.Y, g.Z);
            RiderModel.Pose(seat, drives, yours, gripR, gripL, ref hips, r, arm, p); var mid = RiderModel.Shoulders(p); var eye = new V3(spec.Eyes.X, spec.Eyes.Y, spec.Eyes.Z);
            if (!yours) check(Math.Abs(mid.Z) < (drives ? .45f : .1f) && Math.Abs(hips.Z - RiderModel.Hips) < .05f, "he sits up over his seat," + at + ": shoulders " + mid.Z + ", hips " + hips.Z);
            check(Same(r[R], r0[R]) && Same(r[L], r0[L]) && Same(r[SoldierMotion.Head], r0[SoldierMotion.Head]), "hands and head point where they pointed," + at);
            if (drives) { check(Gap(p[R], gripR) < .01f && Gap(p[L], gripL) < .01f, "both hands reach the grips," + at + ": " + Gap(p[R], gripR) + " " + Gap(p[L], gripL)); check(p[R - 1].X > .1f && p[L - 1].X < -.1f, "his elbows are at his sides," + at); }
            else { var moved = mid - RiderModel.Shoulders(was); check(Gap(p[R], was[R] + moved) < .01f && Gap(p[L], was[L] + moved) < .01f, "the gun moves with his shoulders," + at); }
            if (!yours) check(Gap(p[SoldierMotion.FootR], was[SoldierMotion.FootR]) < .02f && Gap(p[SoldierMotion.FootL], was[SoldierMotion.FootL]) < .02f, "his feet stay," + at);
            for (int i = 1; i < 19; i++) if (float.IsNaN(p[i].X) || Math.Abs(Gap(p[i], p[SoldierMotion.Parent[i]]) - arm[i].Length) > .002f) check(false, "bone " + i + " keeps its length," + at);
            // The open ends of his sleeves (only his arms are drawn) lie outside the picture: more than 43 degrees to the side at 16:9.
            if (yours) foreach (int h in new[] { R, L }) { var d = p[h - 2] - eye; check(d.Z < .02f || Math.Atan2(Math.Abs(d.X), d.Z) * 57.3 > 43, "his shoulders are outside his own picture," + at + ": " + d.X + " " + d.Z); }
        }
        Console.WriteLine("RiderTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
