// How our soldiers move on top of the game's animations (pure, tests/SoldierMotionTests.cs; docs/SOLDIER_MOTION.md).
// The game plays motion-captured legs, but its chest, arms and gun are one still picture on top, its left hand hangs in the air beside
// the gun, and the legs step shorter than the soldier travels. This takes the pose the game made, in the soldier's own frame (x right,
// y up, z ahead, metres), and changes it: hips a little higher, strides as long as the way he goes, a back that leans and turns with the
// steps, the stock at the shoulder and on target, and both hands on the gun by two-bone reach.
using System;

namespace RavenfieldController
{
    internal struct Q4
    {
        public float X, Y, Z, W;
        public Q4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static readonly Q4 One = new Q4(0f, 0f, 0f, 1f);
        public static Q4 operator *(Q4 a, Q4 b)
        {
            return new Q4(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X, a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
        }
        public static V3 operator *(Q4 q, V3 v) { var u = new V3(q.X, q.Y, q.Z); var t = V3.Cross(u, v) * 2f; return v + t * q.W + V3.Cross(u, t); }
        public Q4 Back { get { return new Q4(-X, -Y, -Z, W); } }
        public static Q4 Turn(V3 axis, float degrees) { float a = degrees * (float)Math.PI / 360f, s = (float)Math.Sin(a); axis = SoldierMotion.Unit(axis); return new Q4(axis.X * s, axis.Y * s, axis.Z * s, (float)Math.Cos(a)); }
        public Q4 Unit() { float l = (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W); return l < 1e-6f ? One : new Q4(X / l, Y / l, Z / l, W / l); }
        // The shortest turn from one direction to another.
        public static Q4 FromTo(V3 a, V3 b)
        {
            a = SoldierMotion.Unit(a); b = SoldierMotion.Unit(b); float d = V3.Dot(a, b);
            if (d < -0.9999f) return Turn(Math.Abs(a.X) < 0.9f ? V3.Cross(a, new V3(1f, 0f, 0f)) : V3.Cross(a, new V3(0f, 1f, 0f)), 180f);
            var c = V3.Cross(a, b); return new Q4(c.X, c.Y, c.Z, 1f + d).Unit();
        }
        public static Q4 Blend(Q4 a, Q4 b, float t)
        {
            float s = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0f ? -1f : 1f, u = 1f - t; t *= s;
            return new Q4(a.X * u + b.X * t, a.Y * u + b.Y * t, a.Z * u + b.Z * t, a.W * u + b.W * t).Unit();
        }
        // Looks along z with this way up.
        public static Q4 Look(V3 ahead, V3 up)
        {
            var q = FromTo(new V3(0f, 0f, 1f), ahead); var x = q * new V3(0f, 1f, 0f); ahead = SoldierMotion.Unit(ahead); up = SoldierMotion.Unit(up - ahead * V3.Dot(up, ahead));
            return FromTo2(x, up, ahead) * q;
        }
        static Q4 FromTo2(V3 a, V3 b, V3 axis) { float s = V3.Dot(V3.Cross(a, b), axis), c = V3.Dot(a, b); return Turn(axis, (float)(Math.Atan2(s, c) * 180.0 / Math.PI)); }
    }

    // How the weapon lies in the hand, measured once per weapon, in a frame looking along the barrel (z ahead, y up), zero at the right wrist.
    internal enum HoldKind { None, Rifle, Pistol }
    internal class GunHold
    {
        public HoldKind Kind;
        public Q4 InHand = Q4.One;            // that frame, seen from the hand bone
        public V3 Muzzle; public float Rear;  // the end of the stock, negative
        // What the game's weapon list says about it: pose 0 = long gun, 1 = pistol, 2 = on the shoulder, 3 = blade or tool.
        public static HoldKind Sort(int pose, bool shoots, float muzzle, float rear) { return !shoots ? HoldKind.None : pose == 1 && muzzle < 0.6f ? HoldKind.Pistol : pose == 0 && muzzle > 0.3f ? HoldKind.Rifle : HoldKind.None; }
    }

    internal struct MotionInput
    {
        public float Dt, Turned, Clip;   // Turned: degrees to the right since the last frame; Clip: metres per second the feet of the playing animation make
        public V3 Speed, Aim;         // both in the soldier's own frame
        public bool Alert, Fighting, Sprint, Crouch, Reload, Dazed; public int Shots;      // Dazed: a stun grenade went off in his face
        public float Weight;          // 0 = leave the game's pose alone
        public GunHold Gun;
    }

    // What a soldier carries over from one frame to the next.
    internal class MotionState
    {
        public float Near = 1f, Time, Up, Low = 1f, Hold, Kick, KickSpeed, LeanF, LeanS, On, Daze; public V3 Speed, Lag, LagSpeed; public bool Began;
        public readonly V3[] Slip = new V3[2], Clip = new V3[2]; public readonly float[] Floor = { 9f, 9f }, Down = new float[2]; public float Drop;       // the feet: how far each is from where the clip has it, where that was, how low it comes, how firmly it stands
        public MotionState(float start) { Time = start; }
    }

    internal static class SoldierMotion
    {
        public const int Bones = 19, Chest = 2, Neck = 3, Head = 4, HandR = 8, HandL = 12, FootR = 15, FootL = 18;
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 0, 16, 17 };
        static V3 Cross(V3 a, V3 b) { return V3.Cross(a, b); }
        static float Length(V3 a) { return a.Length; }
        public static V3 Unit(V3 a) { return a.Unit; }
        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        static float Ease(float v, float to, float rate, float dt) { return v + (to - v) * (1f - (float)Math.Exp(-rate * dt)); }
        static V3 Mix(V3 a, V3 b, float t) { return a + (b - a) * t; }

        // ---------- the skeleton ----------
        public static void Place(V3 hips, Q4[] r, V3[] arm, V3[] p) { p[0] = hips; Follow(0, r, arm, p); }
        // Where the bones that hang on this one are now. A bone always comes after the one it hangs on.
        static void Follow(int root, Q4[] r, V3[] arm, V3[] p) { int end = End[root]; for (int i = root + 1; i < end; i++) { int k = Parent[i]; p[i] = p[k] + r[k] * arm[i]; } }
        static readonly int[] End = Ends();       // the first bone that no longer hangs on this one
        static int[] Ends() { var e = new int[Bones]; for (int i = 0; i < Bones; i++) { int j = i + 1; while (j < Bones && Parent[j] >= i) j++; e[i] = j; } return e; }
        public static void TurnFrom(int root, Q4 q, Q4[] r) { int end = End[root]; for (int i = root; i < end; i++) r[i] = q * r[i]; }

        // Bends elbow or knee so that the end of the limb reaches a place; the joint keeps to the side "way" points to.
        public static void Reach(int a, V3 to, V3 way, Q4[] r, V3[] arm, V3[] p)
        {
            int b = a + 1, c = a + 2; float l1 = Length(arm[b]), l2 = Length(arm[c]); var line = to - p[a]; float d = Clamp(Length(line), Math.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.995f); var ahead = Unit(line);
            way = way - ahead * V3.Dot(way, ahead); way = Unit(way); float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d), off = (float)Math.Sqrt(Math.Max(0f, l1 * l1 - along * along));
            var joint = p[a] + ahead * along + way * off; var end = p[a] + ahead * d;
            r[a] = FromToKeep(r[a], arm[b], joint - p[a]); p[b] = p[a] + r[a] * arm[b]; r[b] = FromToKeep(r[b], arm[c], end - p[b]); p[c] = p[b] + r[b] * arm[c];
        }
        static Q4 FromToKeep(Q4 r, V3 bone, V3 to) { return Q4.FromTo(r * bone, to) * r; }

        // How much faster the game's animation should run, so that part of the missing way comes from quicker steps.
        public static float Pace(float speed, float clip) { return clip < 0.3f || speed < 0.3f ? 1f : Clamp((float)Math.Sqrt(speed / clip), 0.85f, 1.4f); }

        // How fast the feet of the game's own clips go, by the speed it plays them for (measured with tools/motion_lab).
        public static float ClipSpeed(V3 speed, bool crouch, bool sprint)
        {
            float v = (float)Math.Sqrt(speed.X * speed.X + speed.Z * speed.Z); if (v < 0.3f) return 0f;
            if (sprint) return 3.3f * Clamp(v / 5.5f, 0.5f, 1f); if (crouch) return Clamp(v * 0.64f, 0.2f, 2f);
            float ahead = v < 2f ? v * 0.685f : v < 3.2f ? 1.37f + (v - 2f) * 1.19f : 2.8f, side = v < 1.5f ? v * 0.5f : v < 3f ? 0.75f + (v - 1.5f) * 1.33f : 2.74f;
            float z = speed.Z * speed.Z / (v * v); return (speed.Z < 0f ? Math.Min(v * 0.8f, 2.4f) : ahead) * z + side * (1f - z);
        }
        // Seen in a scope a far soldier is near: how far away he looks, in metres at a 60 degree view.
        public static float Looks(float distance, float fieldOfView) { return distance * (float)Math.Tan(Clamp(fieldOfView, 1f, 170f) * Math.PI / 360.0) / 0.57735f; }

        static float TooHigh(V3 joint, V3 foot, float up, float leg) { float x = foot.X - joint.X, z = foot.Z - joint.Z; return Math.Max(0f, joint.Y + up - foot.Y - (float)Math.Sqrt(Math.Max(0.01f, leg * leg - x * x - z * z))); }

        // A foot on the ground stays where it was put down while the body goes on; in the air it swings back to where the clip wants it.
        static void Plant(MotionState s, int k, ref V3 foot, MotionInput m, float fast, V3 way, float dt, float on)
        {
            var was = s.Clip[k]; s.Clip[k] = foot; if (s.Floor[k] > 8f) { s.Floor[k] = foot.Y; return; }
            s.Floor[k] = Math.Min(s.Floor[k] + 0.05f * dt, foot.Y); if (dt <= 0f) { foot = foot + s.Slip[k] * on; return; }
            bool down = fast > 0.4f && foot.Y < s.Floor[k] + 0.05f && V3.Dot(foot - was, way) < 0f;     // low, and going back under him
            s.Down[k] = Ease(s.Down[k], down || fast <= 0.4f ? 1f : 0f, 30f, dt);
            if (down)
            {
                var stands = was + s.Slip[k]; stands = Q4.Turn(new V3(0f, 1f, 0f), -m.Turned) * stands - new V3(m.Speed.X, 0f, m.Speed.Z) * dt; var slip = stands - foot; slip.Y = 0f;
                float far = Length(slip); float most = m.Sprint ? 0.36f : 0.24f; if (far > most) slip = slip * (most / far); s.Slip[k] = slip;
            }
            else s.Slip[k] = s.Slip[k] * (float)Math.Exp(-11f * dt);
            foot = foot + s.Slip[k] * on;
        }

        // ---------- everything, once a frame ----------
        public static void Apply(MotionState s, MotionInput m, ref V3 hips, Q4[] r, V3[] arm, V3[] p)
        {
            float dt = Clamp(m.Dt, 0f, 0.05f); s.Time += dt; if (!s.Began) { s.Began = true; s.Speed = m.Speed; s.On = m.Weight; s.Floor[0] = s.Floor[1] = 9f; s.Slip[0] = s.Slip[1] = new V3(); }
            s.On = Ease(s.On, m.Weight, 8f, dt); if (s.On < 0.01f) return; float on = s.On;
            var was = s.Speed; s.Speed = Mix(s.Speed, m.Speed, 1f - (float)Math.Exp(-6f * dt)); var push = dt > 0f ? (s.Speed - was) * (1f / dt) : new V3();
            float fast = Length(s.Speed), going = Clamp(fast / 1.2f, 0f, 1f); float t = s.Time; bool rifle = m.Gun != null && m.Gun.Kind == HoldKind.Rifle, pistol = m.Gun != null && m.Gun.Kind == HoldKind.Pistol;
            Place(hips, r, arm, p);

            // Legs: the game walks with deep knees and short steps. Feet are moved around the hips, then the knees follow.
            var footR = p[FootR]; var footL = p[FootL]; var kneeR = p[FootR - 1] - Mix(p[FootR - 2], footR, 0.45f); var kneeL = p[FootL - 1] - Mix(p[FootL - 2], footL, 0.45f);
            float stride = fast < 0.4f || m.Clip < 0.3f ? 1f : Clamp(fast / (m.Clip * Pace(fast, m.Clip)), 0.85f, 1.35f); stride = 1f + (stride - 1f) * on;
            var way = fast > 0.2f ? s.Speed * (1f / fast) : new V3(); var mid = new V3(p[0].X, 0f, p[0].Z);
            footR = footR + way * (V3.Dot(footR - mid, way) * (stride - 1f)); footL = footL + way * (V3.Dot(footL - mid, way) * (stride - 1f));
            if (fast < 0.4f) { footL.Z -= 0.08f * on; footR.Z += 0.06f * on; }                       // a stance less wide
            Plant(s, 0, ref footR, m, fast, way, dt, on); Plant(s, 1, ref footL, m, fast, way, dt, on);
            s.Up = Ease(s.Up, m.Crouch ? 0f : m.Sprint ? 0.02f : 0.055f, 6f, dt);
            // A foot that stands must be in reach: the hips give way, not the foot.
            float leg = (Length(arm[FootR - 1]) + Length(arm[FootR])) * 0.985f; float drop = Math.Max(TooHigh(p[FootR - 2], footR, s.Up * on, leg) * s.Down[0], TooHigh(p[FootL - 2], footL, s.Up * on, leg) * s.Down[1]);
            s.Drop = Ease(s.Drop, Math.Min(drop, 0.09f), drop > s.Drop ? 25f : 8f, dt); hips.Y += s.Up * on - s.Drop * on;
            float step = Clamp((footR.Z - footL.Z) * way.Z + (footR.X - footL.X) * way.X, -1f, 1f);                       // which foot is ahead

            s.Daze = Ease(s.Daze, m.Dazed ? 1f : 0f, m.Dazed ? 14f : 4f, dt); float daze = s.Daze < 0.01f ? 0f : s.Daze;

            // The back: leans into the way and into speeding up or stopping, turns against the legs, breathes.
            s.LeanF = Ease(s.LeanF, Clamp(s.Speed.Z * (m.Sprint ? 1.2f : 1.7f) + push.Z * 0.9f, -7f, 13f) + (m.Alert && !m.Sprint ? 4f : 1f), 7f, dt); s.LeanS = Ease(s.LeanS, Clamp(s.Speed.X * 1.4f + push.X * 0.9f, -7f, 7f), 7f, dt);
            float breath = (float)Math.Sin(t * (1.5f + going * 1.6f)); float twist = -step * (m.Sprint ? 4f : 9f) * going;
            var right = new V3(1f, 0f, 0f); var up = new V3(0f, 1f, 0f); var front = new V3(0f, 0f, 1f);
            TurnFrom(1, Q4.Blend(Q4.One, Q4.Turn(front, -s.LeanS * 0.6f) * Q4.Turn(right, s.LeanF * 0.55f), on), r);
            TurnFrom(Chest, Q4.Blend(Q4.One, Q4.Turn(up, twist) * Q4.Turn(front, -s.LeanS * 0.4f + step * 1.5f * going) * Q4.Turn(right, s.LeanF * 0.45f - breath * 0.7f), on), r);
            if (daze > 0f) TurnFrom(1, Q4.Turn(front, (float)Math.Sin(t * 2.6f) * 7f * daze * on) * Q4.Turn(right, 11f * daze * on), r);      // bent over, unsteady on his feet
            Place(hips, r, arm, p);
            Reach(FootR - 2, footR, kneeR + front * 0.02f, r, arm, p); Reach(FootL - 2, footL, kneeL + front * 0.02f, r, arm, p);

            // Recoil and the gun's own weight: it comes a moment after the body.
            s.KickSpeed += m.Shots * 1.5f; int parts = Math.Max(1, (int)Math.Ceiling(dt * 120f)); float h = dt / parts;      // small steps: springs blow up at a low frame rate
            for (int i = 0; i < parts; i++)
            {
                s.KickSpeed += (-s.Kick * 420f - s.KickSpeed * 30f) * h; s.Kick = Clamp(s.Kick + s.KickSpeed * h, -0.01f, 0.06f);
                s.LagSpeed = s.LagSpeed + (push * -0.55f - s.Lag * 90f - s.LagSpeed * 13f) * h; s.Lag = s.Lag + s.LagSpeed * h;
            }
            float lag = Length(s.Lag); if (lag > 0.05f) s.Lag = s.Lag * (0.05f / lag);

            bool shoulder = (rifle || pistol) && m.Alert && !m.Sprint && !m.Reload;
            s.Hold = Ease(s.Hold, shoulder ? 1f : 0f, shoulder ? 9f : 7f, dt); s.Low = Ease(s.Low, m.Fighting ? 0f : 1f, m.Fighting ? 12f : 3f, dt);
            Q4 gun = m.Gun != null ? r[HandR] * m.Gun.InHand : Q4.One;
            if ((rifle || pistol) && s.Hold > 0.01f)
            {
                var sway = new V3((float)(Math.Sin(t * 0.9f) + 0.6 * Math.Sin(t * 2.3f + 1f)) * 0.006f, (float)(Math.Sin(t * 1.3f + 2f) + 0.5 * Math.Sin(t * 3.1f)) * 0.006f + breath * 0.003f, 0f);
                var see = Unit(m.Aim); see.Y += (Clamp(see.Y, -0.14f, 0.25f) - see.Y) * s.Low;      // nobody there: he looks at the slope, the gun does not
                var aim = Unit(see + sway * (1f + going) + new V3(-s.Lag.X, s.Lag.Y - step * step * 0.05f * going, 0f) * 0.8f);
                // Not shooting: the barrel sinks, but the stock stays where it is.
                var side = Unit(Cross(up, aim)); aim = Q4.Turn(side, s.Low * (m.Crouch ? 12f : pistol ? 26f : 20f) - s.Kick * 90f) * aim; side = Unit(Cross(up, aim));
                var want = Q4.Look(aim, Unit(Q4.Turn(aim, rifle ? 5f : 0f) * up)); V3 hand;
                if (rifle)
                {
                    float rear = Clamp(m.Gun.Rear, -0.30f, -0.17f); var butt = p[6] + side * -0.035f + Unit(new V3(aim.X, 0f, aim.Z)) * 0.085f + up * (0.005f - s.Low * 0.035f);
                    hand = butt - want * new V3(m.Gun.Muzzle.X, m.Gun.Muzzle.Y - 0.035f, rear);
                }
                else hand = p[Neck] + side * 0.035f + aim * 0.44f + up * (0.0f - s.Low * 0.07f) - want * new V3(m.Gun.Muzzle.X, m.Gun.Muzzle.Y - 0.05f, 0f);
                hand = hand + s.Lag * 0.5f - aim * s.Kick + up * (float)Math.Abs(step * 0.02f * going);
                float w = s.Hold * on; hand = Mix(p[HandR], hand, w); gun = Q4.Blend(gun, want, w);
                Reach(6, hand, Mix(p[7] - Mix(p[6], p[8], 0.5f), side * 0.55f - up * 0.8f - aim * 0.25f, w), r, arm, p); r[HandR] = gun * m.Gun.InHand.Back;

                // The head goes to the gun, not the gun to the face.
                float cheek = w * (1f - s.Low * 0.7f); TurnFrom(Neck, Q4.Turn(aim, -(rifle ? 9f : 3f) * cheek) * Q4.Turn(side, 7f * cheek), r);
            }

            // The left hand holds the gun wherever the right one has it.
            // A pistol only when it is held up: else the game has it at his chest, and his arm would go into it.
            // The same for a rifle that hangs beside his leg or lies against him: a hand sent there would go through his body.
            float near = 1f;
            if (rifle && s.Hold < 0.99f && m.Gun != null)
            {
                var guard = p[HandR] + gun * new V3(m.Gun.Muzzle.X, m.Gun.Muzzle.Y - 0.05f, Clamp(m.Gun.Muzzle.Z - 0.30f, 0.16f, 0.36f)); var chest = Mix(p[6], p[10], 0.5f); var across = Unit(p[6] - p[10]); var out_ = guard - chest; var ahead = Unit(Cross(across, up));
                near = Clamp((V3.Dot(out_, ahead) - 0.10f) / 0.08f, 0f, 1f) * Clamp((0.30f - V3.Dot(out_, across)) / 0.08f, 0f, 1f) * Clamp((out_.Y + 0.54f) / 0.10f, 0f, 1f);
            }
            s.Near = Ease(s.Near, near, 12f, dt); float grip = on * (1f - daze) * (pistol ? s.Hold : s.Hold + (1f - s.Hold) * s.Near);
            if ((rifle || pistol) && !m.Reload && grip > 0.01f)
            {
                var place = rifle ? new V3(m.Gun.Muzzle.X, m.Gun.Muzzle.Y - 0.038f, Clamp(m.Gun.Muzzle.Z - 0.30f, 0.16f, 0.36f)) : new V3(m.Gun.Muzzle.X - 0.02f, m.Gun.Muzzle.Y - 0.10f, 0.055f);
                var palm = Unit(rifle ? new V3(0.75f, 0.1f, 0.65f) : new V3(0.45f, 0.35f, 0.8f));                    // the way the hand points, seen from the gun
                var origin = p[HandR] + gun * place; var fingers = gun * palm; var facing = gun * Unit(new V3(0.1f, 1f, -0.1f));
                var hold = Q4.Look(fingers, facing) * LeftGrip; var wrist = origin - fingers * 0.085f - facing * 0.03f;
                // Too far for his arm: he takes the gun closer to himself.
                float reach = Length(arm[11]) + Length(arm[12]) - 0.015f; for (int k = 0; k < 6 && Length(wrist - p[10]) > reach; k++) wrist = wrist - gun * front * 0.03f;
                Reach(10, Mix(p[HandL], wrist, grip), Mix(p[11] - Mix(p[10], p[12], 0.5f), new V3(-0.45f, -1f, 0f), grip), r, arm, p); r[HandL] = Q4.Blend(r[HandL], hold, grip);
            }
            if (daze > 0f)
            {
                // Head down, the left forearm across his eyes.
                TurnFrom(Neck, Q4.Turn(right, 16f * daze * on), r); Place(hips, r, arm, p); var eyes = p[Head] + up * 0.07f + front * 0.19f + right * 0.05f;
                Reach(10, Mix(p[HandL], eyes, daze * on), Mix(p[11] - Mix(p[10], p[12], 0.5f), new V3(-1f, -0.35f, 0.35f), daze * on), r, arm, p); r[HandL] = Q4.Blend(r[HandL], r[11], daze * on);
            }
        }
        // The left hand bone, seen from a frame that looks along the fingers with the palm up: fingers run along the bone's -x, the palm looks along its -y.
        public static Q4 LeftGrip = new Q4(0.70711f, 0f, -0.70711f, 0f);
    }
}
