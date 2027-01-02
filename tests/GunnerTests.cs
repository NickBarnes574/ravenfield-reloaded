// The soldier behind a mounted gun: he leans to what he can't reach, stays as he is when he can, and his wrists are easier than the game leaves them.
using System;
using RavenfieldController;

static class GunnerTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL GunnerTests " + what); } }
    static float Gap(V3 a, V3 b) { return (a - b).Length; }

    static bool Same(Q4 a, Q4 b) { return Math.Abs(a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W) > .99999f; }

    public static int Run()
    {
        var arm = SoldierMotionTests.Arms(); const int R = SoldierMotion.HandR, L = SoldierMotion.HandL; var hips0 = new V3(0f, .72f, 0f);
        var plain = new V3[19]; var r0 = SoldierMotionTests.Stand(); SoldierMotion.Place(hips0, r0, arm, plain); var gripR = plain[R - 2] + new V3(-.04f, -.15f, .36f); var gripL = plain[L - 2] + new V3(.04f, -.15f, .36f);
        r0[R] = SoldierMotionTests.Along(new V3(-.2f, .1f, 1f)); r0[L] = SoldierMotionTests.Along(new V3(.2f, .1f, 1f));
        Func<GunnerState, float, V3, V3, int, Q4[]> go = null; V3[] p = null; V3 hips = hips0; float freeR = 0f, freeL = 0f, stoop = 1f;
        go = (s, dt, a, b, n) => { Q4[] r = null; for (int i = 0; i < n; i++) { r = (Q4[])r0.Clone(); hips = hips0; p = new V3[19]; GunnerModel.Pose(s, dt, a, b, freeR, freeL, stoop, ref hips, r, arm, p); } return r; };

        var rest = new GunnerState(); var q = go(rest, 1f / 60f, gripR, gripL, 60); var held = p;
        check(rest.Lean == 0f && Gap(hips, hips0) < 1e-4f && Gap(p[SoldierMotion.Head], plain[SoldierMotion.Head]) < 1e-4f, "on the grips he stands as the game has him");
        check(Gap(p[R], gripR) < .003f && Gap(p[L], gripL) < .003f, "both hands on the grips"); check(Same(q[R], r0[R]) && Same(q[L], r0[L]), "and turned as the grips want them"); check(Math.Abs(p[R - 1].X + p[L - 1].X) < .002f && Math.Abs(p[R - 1].Y - p[L - 1].Y) < .002f, "both elbows alike");

        // The box of the M2 and the drum of the AGS-17: the lab of 0.85.20.613 says .28 m out of reach. Both sides, low and high.
        foreach (float side in new[] { -1f, 1f }) foreach (float drop in new[] { .2f, .4f, .5f }) foreach (float away in new[] { .1f, .16f, .28f })
        {
            int h = side > 0f ? R : L, o = side > 0f ? L : R; var from = plain[h - 2]; float reach = (arm[h - 1].Length + arm[h].Length) * .985f + away, wide = .1f; var to = from + new V3(side * wide, -drop, (float)Math.Sqrt(reach * reach - drop * drop - wide * wide));
            var s = new GunnerState(); q = go(s, 1f / 60f, side > 0f ? to : gripR, side > 0f ? gripL : to, 90); string at = " side " + side + " drop " + drop + " away " + away + ": ";
            check(Gap(p[h], to) < (away > .2f ? .09f : .012f), "the hand gets there," + at + Gap(p[h], to) + " lean " + s.Lean); check(p[SoldierMotion.Head].Z - plain[SoldierMotion.Head].Z < .42f, "his head stays behind the gun," + at + (p[SoldierMotion.Head].Z - plain[SoldierMotion.Head].Z)); check(Gap(p[o], side > 0f ? gripL : gripR) < .012f, "the other stays on its grip," + at + Gap(p[o], side > 0f ? gripL : gripR));
            check(Gap(p[SoldierMotion.FootR], plain[SoldierMotion.FootR]) < .003f && Gap(p[SoldierMotion.FootL], plain[SoldierMotion.FootL]) < .003f, "his feet stay," + at); check(s.Lean > .05f, "he leans," + at + s.Lean);
            for (int i = 1; i < 19; i++) if (float.IsNaN(p[i].X) || Math.Abs(Gap(p[i], p[SoldierMotion.Parent[i]]) - arm[i].Length) > .002f) check(false, "bone " + i + " keeps its length," + at);
            q = go(s, 1f / 60f, gripR, gripL, 60); check(s.Lean == 0f && Gap(p[R], held[R]) < .003f, "and stands up again," + at + s.Lean);
        }
        // Much too far: as near as he gets, nothing breaks, and no jump on the way there.
        {
            var s = new GunnerState(); V3 last = new V3(); float most = 0f; for (int i = 0; i < 120; i++) { float t = Math.Min(1f, i / 30f); go(s, 1f / 60f, gripR, gripL + new V3(-.1f, -.45f, .55f) * t, 1); if (i > 0) most = Math.Max(most, Gap(p[L], last)); last = p[L]; }
            check(!float.IsNaN(last.X) && s.Lean <= 1f, "out of reach for good"); check(most < .05f, "the hand moves without a jump: " + most);
        }
        // A gun he may hardly lean for: the hand stops short, the other keeps its grip, the head stays up and no elbow rises over its shoulder.
        foreach (float side in new[] { -1f, 1f })
        {
            stoop = .4f; freeL = side < 0f ? 1f : 0f; freeR = 1f - freeL; int h = side > 0f ? R : L, o = side > 0f ? L : R; var to = plain[h - 2] + new V3(side * .1f, -.4f, .6f); var s = new GunnerState(); q = go(s, 1f / 60f, side > 0f ? to : gripR, side > 0f ? gripL : to, 90); stoop = 1f; freeL = freeR = 0f;
            check(s.Lean <= .401f && Gap(p[h], to) < Gap(plain[h - 2], to) - .48f + .01f, "goes toward the box: " + Gap(p[h], to)); check(Gap(p[o], side > 0f ? gripL : gripR) < .005f, "the other on its grip"); check(hips0.Y - hips.Y < .04f && p[SoldierMotion.Head].Y > plain[SoldierMotion.Head].Y - .1f, "not into his knees");
            check(p[h - 1].Y < p[h - 2].Y && p[o - 1].Y < p[o - 2].Y, "elbows below the shoulders"); check(GunnerModel.Bend(q, arm, h, q[h]) < GunnerModel.Easy + .5f && GunnerModel.Bend(q, arm, o, q[o]) < GunnerModel.Most + .5f, "no sharp wrist");
        }
        // A grip near to him, held straight ahead with the forearm from below: the elbow goes out and up, the wrist is easier.
        {
            gripR = plain[R - 2] + new V3(0f, -.08f, .28f); gripL = plain[L - 2] + new V3(0f, -.08f, .28f);
            foreach (float inward in new[] { .3f, .8f, 1.5f })
            {
                var s = new GunnerState(); r0 = SoldierMotionTests.Stand(); SoldierMotion.Place(hips0, r0, arm, plain); SoldierMotion.Reach(R - 2, gripR, new V3(0f, -1f, 0f), r0, arm, plain); var hand = SoldierMotionTests.Along(new V3(-inward, .1f, 1f)); r0[R] = hand; r0[L] = SoldierMotionTests.Along(new V3(inward, .1f, 1f));
                float was = GunnerModel.Bend(r0, arm, R, hand); q = go(s, 1f / 60f, gripR, gripL, 1); float now = GunnerModel.Bend(q, arm, R, q[R]);
                check(now < was && (was < 40f || now < was - 12f), "the wrist is easier, hand turned in by " + inward + ": " + was + " to " + now); check(Same(q[R], hand), "the hand lies on its grip"); check(Gap(p[R], gripR) < .003f, "and is still there");
                freeR = 1f; q = go(s, 1f / 60f, gripR, gripL, 1); freeR = 0f; check(GunnerModel.Bend(q, arm, R, q[R]) < GunnerModel.Easy + .5f, "a hand at work never bends sharply"); check(Gap(p[R], gripR) < .003f, "and is where it works");
            }
        }
        Console.WriteLine("GunnerTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
