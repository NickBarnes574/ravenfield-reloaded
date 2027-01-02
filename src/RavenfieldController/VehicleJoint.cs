// A vehicle of two parts that bend in the middle (the enemy's Vityaz): where the rear one is. The front part is the game's car, springs and all; the rear one has no physics of its own and is put where a trailer on that joint would be:
// its tracks follow the joint going ahead, push it the way the steering rams hold it going back, and it lies on the ground under its own tracks. Numbers and rules only, no Unity (tests/VehicleJointTests.cs); on the vehicle: OwnTwoPart.cs.
// Space: everything of both parts is measured in ONE straight vehicle, stretched out on flat ground, zero under the middle of the front tracks. What lies behind JointZ belongs to the rear part and moves with it.
using System;

namespace RavenfieldController
{
    internal sealed partial class VehicleSpec
    {
        public float JointZ, JointY, RearZ, WholeLong, RearPitch;      // the joint; the middle of what the rear tracks stand on; both parts together (Long = the front one alone); a link of the rear tracks. JointZ 0 = one piece
        public float[] RearFeet;                                   // where its front and its back rollers stand
        public float[][] Rollers, Drums; public float DrumY;       // z of the rollers on the ground and of the drums at the ends, front part and rear part
        public bool RearLeaf;                                      // the one door at the back swings aside on its right edge; otherwise one door is a ramp
        public P3 RamFront, RamRear;                               // the two steering rams, the right one: where they hold on to each part
        public bool TwoPart { get { return JointZ != 0f; } }
        public bool Behind(float z) { return TwoPart && z < JointZ; }
        // The game's springs: under the wheels, or of two parts all under the front one.
        public P3 SpringAt(int i) { int n = Axles.Length; return TwoPart ? new P3(i < n ? -WheelX : WheelX, WheelY, Axles[i % n]) : WheelAt(i); }
    }

    internal sealed class VehicleJoint
    {
        public const float Most = 36f, MostTip = 28f, MostLean = 14f, Rams = 25f, Ease = 9f;      // degrees: how far it bends, tips and leans against the front part before the two meet; how fast the rams bend it (a second); how quickly it follows the ground
        const float Jump = 5f, Slow = .3f; const double Deg = Math.PI / 180;      // metres in one step: it was put somewhere else; below that speed the rams hold what they have
        readonly float a, b, high, wide; float x, z, atX, atZ; bool set;      // a: from the front tracks' middle back to the joint; b: on to the rear tracks' middle; x, z: where that is in the world
        public float Yaw, Pitch, Roll;      // degrees in the world: to the right, nose up, right side up
        public float Bend { get; private set; }      // the front part points this far to the right of the rear one

        public VehicleJoint(VehicleSpec s) { a = -s.JointZ; b = s.JointZ - s.RearZ; high = s.JointY; wide = s.WheelX; }

        static float Wrap(float d) { d %= 360f; return d > 180f ? d - 360f : d < -180f ? d + 360f : d; }
        static float Clamp(float v, float m) { return Math.Max(-m, Math.Min(m, v)); }
        void Put(P3 pin, float yaw) { Bend = Clamp(Wrap(yaw - Yaw), Most); Yaw = Wrap(yaw - Bend); x = pin.X - b * (float)Math.Sin(Yaw * Deg); z = pin.Z - b * (float)Math.Cos(Yaw * Deg); atX = pin.X; atZ = pin.Z; }
        public void Straight(P3 pin, float yaw, float pitch, float roll) { Yaw = yaw; Pitch = pitch; Roll = roll; set = true; Put(pin, yaw); }

        // How far it bends on a circle of that radius (around a point to the right of the front tracks; less than 0 = to the left).
        public float On(float radius)
        {
            double r = Math.Abs(radius), far = Math.Sqrt(r * r + a * a); if (r < .01) return Math.Sign(radius) * Most; return Math.Sign(radius) * Math.Min(Most, (float)((Math.Atan(a / r) + Math.Asin(Math.Min(1.0, b / far))) / Deg));
        }
        // pin: the joint in the world; yaw: where the front part points; speed: ahead, m/s; turning: degrees a second to the right.
        public void Follow(P3 pin, float yaw, float speed, float turning, float dt)
        {
            float dx = pin.X - atX, dz = pin.Z - atZ; if (!set || dx * dx + dz * dz > Jump * Jump) { Straight(pin, yaw, Pitch, Roll); return; }
            if (speed < -Slow)
            {
                float want = Math.Abs(turning) < .5f ? 0f : On(speed / (float)(turning * Deg)), step = Rams * dt; Yaw = yaw - (Bend + Clamp(want - Bend, step));      // going back the tracks would fold it up: the rams decide
            }
            else Yaw = (float)(Math.Atan2(pin.X - x, pin.Z - z) / Deg);
            Put(pin, yaw);
        }
        // The ground under its four corners (front left, front right, back left, back right), as high as the joint is in the world; frontPitch, frontRoll: how the front part lies. A side without its track stands that much lower.
        public void Lie(float pinY, float[] ground, float dropL, float dropR, float frontPitch, float frontRoll, float dt)
        {
            float l = (ground[0] + ground[2]) / 2f - dropL, r = (ground[1] + ground[3]) / 2f - dropR, k = 1f - (float)Math.Exp(-Ease * dt); float tip = (float)(Math.Atan2(pinY - high - (l + r) / 2f, b) / Deg), lean = (float)(Math.Atan2(r - l, 2f * wide) / Deg);
            Pitch += (frontPitch + Clamp(tip - frontPitch, MostTip) - Pitch) * k; Roll += (frontRoll + Clamp(lean - frontRoll, MostLean) - Roll) * k;
        }
    }
}
