// How the two on a snowmobile sit (pure, tests/RiderTests.cs). The game's pose is made for its quad: hips well ahead of the seat and the back bent over the handlebar, which here is less than half as far away. So the driver hung with his chest
// over the bars, his arms folded, and the passenger had his face in the driver's back. This takes the pose the game made (bones along their own -x, x right, y up, z ahead) and sits him up over his seat: the driver leans ahead just as far as his arms need to hold the grips,
// the passenger's arms and gun move with his shoulders and point where they pointed. When you drive and look out yourself, only your arms are drawn: then the shoulders go down and back, beside your eyes, so that the arms reach out to the bars from
// outside the picture, not from two cut ends in the middle of it.
using System;

namespace RavenfieldController
{
    internal static class RiderModel
    {
        public const float Hips = .02f, Lean = 2f, Most = .35f, Far = 50f;      // the hips, ahead of the seat's middle; how far he still leans ahead, degrees; the hips move no further than this; the furthest the driver leans
        static readonly V3 right = new V3(1f, 0f, 0f), up = new V3(0f, 1f, 0f), ahead = new V3(0f, 0f, 1f); const float Ankle = .09f;

        // peg: where his right foot's sole goes, from the seat; null = his feet stay. sway: his back to the left, twist: his back turned to the right over hips that stay, degrees.
        // seat: its middle. yours: you look out of his eyes. grips: where the driver's wrists belong; not for the passenger. hips, r, p come back changed; the feet stay where they are, as far as his legs reach.
        public static void Pose(V3 seat, bool drives, bool yours, V3 gripR, V3 gripL, ref V3 hips, Q4[] r, V3[] arm, V3[] p, V3? peg = null, float sway = 0f, float twist = 0f)
        {
            const int R = SoldierMotion.HandR, L = SoldierMotion.HandL, FR = SoldierMotion.FootR, FL = SoldierMotion.FootL; SoldierMotion.Place(hips, r, arm, p);
            Q4 handR = r[R], handL = r[L], solR = r[FR], solL = r[FL]; V3 footR = p[FR], footL = p[FL], kneeR = Bent(p, FR), kneeL = Bent(p, FL), wayR = Bent(p, R), wayL = Bent(p, L), wasR = p[R], wasL = p[L], was = Shoulders(p);

            hips.Z += Math.Max(-Most, Math.Min(Most, seat.Z + Hips - hips.Z)); SoldierMotion.Place(hips, r, arm, p);
            var up_ = Shoulders(p) - p[1]; float bent = (float)(Math.Atan2(up_.Z, up_.Y) * 180.0 / Math.PI), turn = Lean - bent;
            if (drives && !yours) for (float lean = Lean; lean <= Far; lean += 1f) { turn = lean - bent; var q = Q4.Turn(up, twist) * Q4.Turn(ahead, sway) * Q4.Turn(right, turn); if (Reaches(p[1] + q * (p[R - 2] - p[1]), gripR, arm, R) && Reaches(p[1] + q * (p[L - 2] - p[1]), gripL, arm, L)) break; }
            SoldierMotion.TurnFrom(1, Q4.Turn(right, turn), r); SoldierMotion.TurnFrom(SoldierMotion.Neck, Q4.Turn(right, -turn), r); SoldierMotion.Place(hips, r, arm, p);      // he goes on looking where he looked
            if (sway != 0f) { SoldierMotion.TurnFrom(1, Q4.Turn(ahead, sway), r); SoldierMotion.Place(hips, r, arm, p); }      // he stays more upright than the bike he leans
            if (twist != 0f) { SoldierMotion.TurnFrom(1, Q4.Turn(up, twist), r); SoldierMotion.Place(hips, r, arm, p); }
            if (drives && yours)
            {
                float side = Math.Abs(gripR.X) - Math.Abs(p[R - 2].X), long_ = (arm[R - 1].Length + arm[R].Length) * .93f, d = (float)Math.Sqrt(Math.Max(.01f, long_ * long_ - side * side)); var to = (gripR + gripL) * .5f + new V3(0f, .42f, -.907f) * d; to = to - Shoulders(p); to.X = 0f; hips = hips + to; SoldierMotion.Place(hips, r, arm, p);
            }
            if (peg != null)
            {
                var on = peg.Value + up * Ankle; footR = on; footL = new V3(-on.X, on.Y, on.Z); kneeR = ahead + up + right * .35f; kneeL = ahead + up - right * .35f;      // on a motorcycle his feet are on its pegs, his knees at the tank
            }
            SoldierMotion.Reach(FR - 2, footR, kneeR, r, arm, p); SoldierMotion.Reach(FL - 2, footL, kneeL, r, arm, p); r[FR] = solR; r[FL] = solL;

            var moved = Shoulders(p) - was; if (drives) { wayR = right * .5f - up; wayL = right * -.5f - up; } else { gripR = wasR + moved; gripL = wasL + moved; }
            SoldierMotion.Reach(R - 2, gripR, wayR, r, arm, p); SoldierMotion.Reach(L - 2, gripL, wayL, r, arm, p); r[R] = handR; r[L] = handL; SoldierMotion.Place(hips, r, arm, p);
        }
        static bool Reaches(V3 shoulder, V3 to, V3[] arm, int hand) { return (to - shoulder).Length < (arm[hand - 1].Length + arm[hand].Length) * .985f; }
        public static V3 Shoulders(V3[] p) { return (p[SoldierMotion.HandR - 2] + p[SoldierMotion.HandL - 2]) * .5f; }
        static V3 Bent(V3[] p, int end) { return p[end - 1] - (p[end - 2] + p[end]) * .5f; }
    }
}
