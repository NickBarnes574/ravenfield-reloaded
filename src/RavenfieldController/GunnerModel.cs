// A soldier behind a mounted gun (pure, tests/GunnerTests.cs). The game sends his hands to two places but moves nothing else: in the reload the box hangs out of
// his arm's reach, and his elbows stay where the animation has them, so the right wrist is bent sharply. This takes the pose the game made (as SoldierMotionModel.cs
// does: bones along their own -x, x right, y up, z ahead) and lets him lean to what he can't reach, turn his elbows in line with his hands and ease the wrist of a hand that works.
using System;

namespace RavenfieldController
{
    internal class GunnerState { public float Lean; public V3 To = new V3(0f, 0f, 1f); public bool Began; }

    internal static class GunnerModel
    {
        public const float Bends = 24f, Ahead = .12f, Sinks = .18f;      // all the way down: degrees in the back, metres at the hips. 42 degrees brought his head into the gun (0.85.20.619): better a hand short of the box for a moment
        public const float Level = 18f;                                  // what the head gives back of that, to go on looking at his hands
        public const float Speed = 3.5f;                                 // leans a second
        public const float Elbow = .7f, Sharp = 30f, Easy = 30f, Most = 60f, Low = -.3f;         // how far the elbow goes to its best place, all the way if the wrist is bent more than Sharp; a hand that holds no grip gives way beyond Easy, any hand beyond Most; elbows hang at least so far below the line from shoulder to hand
        const float Arm = .985f;                                         // of its full length: never quite straight
        static readonly V3 up = new V3(0f, 1f, 0f), fingers = new V3(-1f, 0f, 0f);

        // right, left: where the wrists should be. hips, r, p come back changed; the feet stay where they are.
        // freeR, freeL: 0 = that hand holds its grip and lies on it exactly as the game turns it, 1 = it is at work elsewhere and may turn in the wrist.
        // stoop: how far he may lean for this gun, 0 to 1. Beside a long gun on a high stand a deep bow puts his arm over his helmet (M2, 0.85.20.623).
        public static void Pose(GunnerState s, float dt, V3 right, V3 left, float freeR, float freeL, float stoop, ref V3 hips, Q4[] r, V3[] arm, V3[] p)
        {
            SoldierMotion.Place(hips, r, arm, p); const int R = SoldierMotion.HandR, L = SoldierMotion.HandL, FR = SoldierMotion.FootR, FL = SoldierMotion.FootL;
            Q4 handR = r[R], handL = r[L], solR = r[FR], solL = r[FL]; V3 footR = p[FR], footL = p[FL], kneeR = Bent(p, FR), kneeL = Bent(p, FL), wayR = Bent(p, R), wayL = Bent(p, L);

            // Where to, and how far: the least that brings both hands there, or as near as he gets.
            float shortR = Short(p[R - 2], right, arm, R), shortL = Short(p[L - 2], left, arm, L);
            var to = (right - p[R - 2]) * shortR + (left - p[L - 2]) * shortL; to.Y = 0f; float want = 0f;
            if (shortR + shortL > .004f && to.Length > 1e-4f)
            {
                to = to.Unit; s.To = s.Began && s.Lean > .05f ? (s.To + (to - s.To) * (1f - (float)Math.Exp(-10f * dt))).Unit : to;
                float best = float.MaxValue; const int steps = 12;
                for (int i = 0; i <= steps; i++)
                {
                    float gap = Gap(stoop * i / steps, s.To, hips, r, arm, p, right, left); if (gap < best - .002f) { best = gap; want = stoop * i / steps; }
                    if (gap > .004f) continue; float a = stoop * (i - 1) / steps, b = want = stoop * i / steps; for (int k = 0; k < 5 && i > 0; k++) { float m = (a + b) / 2f; if (Gap(m, s.To, hips, r, arm, p, right, left) > .004f) a = m; else want = b = m; } break;
                }
            }
            s.Lean = s.Began ? s.Lean + Math.Max(-Speed * dt, Math.Min(Speed * dt, want - s.Lean)) : want; s.Began = true;

            if (s.Lean > .001f)
            {
                var side = V3.Cross(up, s.To); hips = hips + s.To * (Ahead * s.Lean) - up * (Sinks * s.Lean * s.Lean);
                SoldierMotion.TurnFrom(1, Q4.Turn(side, Bends * s.Lean), r); SoldierMotion.TurnFrom(SoldierMotion.Neck, Q4.Turn(side, -Level * s.Lean), r); SoldierMotion.Place(hips, r, arm, p);
                SoldierMotion.Reach(FR - 2, footR, kneeR, r, arm, p); SoldierMotion.Reach(FL - 2, footL, kneeL, r, arm, p); r[FR] = solR; r[FL] = solL;
            }
            var across = (p[R - 2] - p[L - 2]).Unit; Hand(R, right, handR, freeR, wayR, across, r, arm, p); Hand(L, left, handL, freeL, wayL, across * -1f, r, arm, p);
        }

        static V3 Bent(V3[] p, int end) { return p[end - 1] - (p[end - 2] + p[end]) * .5f; }
        static float Short(V3 shoulder, V3 to, V3[] arm, int hand) { return Math.Max(0f, (to - shoulder).Length - (arm[hand - 1].Length + arm[hand].Length) * Arm); }
        // What is missing for the worse of the two hands when he leans so far.
        static float Gap(float lean, V3 to, V3 hips, Q4[] r, V3[] arm, V3[] p, V3 right, V3 left)
        {
            var turn = Q4.Turn(V3.Cross(up, to), Bends * lean); var back = p[1]; var at = back + to * (Ahead * lean) - up * (Sinks * lean * lean);
            return Math.Max(Short(at + turn * (p[SoldierMotion.HandR - 2] - back), right, arm, SoldierMotion.HandR), Short(at + turn * (p[SoldierMotion.HandL - 2] - back), left, arm, SoldierMotion.HandL));
        }

        // One arm. held: the turn of the hand on what it holds. outward: away from his other shoulder.
        static void Hand(int h, V3 to, Q4 held, float free, V3 way, V3 outward, Q4[] r, V3[] arm, V3[] p)
        {
            var line = (to - p[h - 2]).Unit; way = Off(way, line); if (way.Length < .01f) way = Off(outward - up, line); way = way.Unit;
            var best = Off(to - held * fingers * arm[h].Length - p[h - 2], line);      // the forearm in line with the hand
            if (best.Length > .03f)
            {
                best = best.Unit; float inward = V3.Dot(best, outward); if (inward < .1f) best = best + outward * (.1f - inward);      // not through his chest
                if (best.Y > Low) best.Y = Low;                                                                                       // nor up beside his head
                best = best.Unit; var some = way * (1f - Elbow) + best * Elbow; SoldierMotion.Reach(h - 2, to, some, r, arm, p); float bent = Bend(r, arm, h, held);
                if (bent > Sharp) SoldierMotion.Reach(h - 2, to, some + (best - some) * Math.Min(1f, (bent - Sharp) / 20f), r, arm, p);
            }
            else SoldierMotion.Reach(h - 2, to, way, r, arm, p);
            float bend = Bend(r, arm, h, held); float may = Most + (Easy - Most) * Math.Min(1f, free); r[h] = bend > may ? Q4.Turn(V3.Cross(held * fingers, r[h - 1] * arm[h]), bend - may) * held : held;
        }
        static V3 Off(V3 v, V3 line) { return v - line * V3.Dot(v, line); }
        // Degrees between the forearm and a hand turned like this.
        public static float Bend(Q4[] r, V3[] arm, int h, Q4 held) { float d = V3.Dot((r[h - 1] * arm[h]).Unit, held * fingers); return (float)(Math.Acos(Math.Max(-1f, Math.Min(1f, d))) * 180.0 / Math.PI); }
    }
}
