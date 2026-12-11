// First-person vehicle motion (Nick 11 Dec): the view lifts and dips over bumps and jumps, leans into turns, pitches
// under braking and acceleration, compresses under G in aircraft, sways in helicopters and heaves on boats.
// Render-only: VehicleMotion (adapter) moves the camera just before it draws and puts it back after the frame, so
// aim, physics and gun sights never see it. Pure (no Unity): tests/run.sh checks the rules.
//
// Input: the vehicle's acceleration in its own frame (x right, y up, z forward; gravity NOT included, so a vehicle
// resting or flying level reads zero and free fall reads y = -9.8), its turn rate and speed, sampled every physics
// step. Output: a small pose offset in the vehicle frame (metres, degrees), already scaled by strength and aim.
using System;

namespace RavenfieldController
{
    internal struct MotionPose
    {
        public float X, Y, Z;              // metres: right, up, forward (vehicle frame)
        public float Pitch, Yaw, Roll;     // degrees: pitch + = look down, yaw + = look right, roll + = lean left
        public float Magnitude => Math.Abs(X) + Math.Abs(Y) + Math.Abs(Z) + (Math.Abs(Pitch) + Math.Abs(Yaw) + Math.Abs(Roll)) * 0.02f;
    }

    // How one vehicle type moves: gains per m/s^2 (or per rad/s for yaw), the spring's feel, and shake.
    internal struct MotionTuning
    {
        public float Lift, Surge, Lean;        // metres per m/s^2: up / forward / sideways
        public float PitchAccel, PitchLift;    // degrees per m/s^2 of forward / vertical acceleration
        public float Roll, YawLag;             // degrees per m/s^2 sideways; degrees per rad/s of turn rate
        public float Freq, Damping;            // spring: Hz and damping ratio (lower = bouncier)
        public float Shake, SpeedShake, Idle;  // degrees per m/s^2 of rough-ground jolts; per m/s of speed; always
        public MotionTuning(float lift, float surge, float lean, float pitchAccel, float pitchLift, float roll, float yawLag,
            float freq, float damping, float shake, float speedShake, float idle)
        {
            Lift = lift; Surge = surge; Lean = lean; PitchAccel = pitchAccel; PitchLift = pitchLift; Roll = roll; YawLag = yawLag;
            Freq = freq; Damping = damping; Shake = shake; SpeedShake = speedShake; Idle = idle;
        }
    }

    // A damped spring that chases a target (semi-implicit Euler, sub-stepped so long frames stay stable).
    internal struct MotionSpring
    {
        public float Pos, Vel;
        public void Step(float target, float freq, float damping, float dt)
        {
            float w = (float)(2.0 * Math.PI * freq);
            int n = dt > 0.01f ? (int)Math.Ceiling(dt / 0.01f) : 1;
            if (n > 20) n = 20;
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                Vel += (w * w * (target - Pos) - 2f * damping * w * Vel) * h;
                Pos += Vel * h;
            }
        }
    }

    internal sealed class VehicleMotionModel
    {
        // Limits, so a crash or a landing never throws the view far (metres / degrees).
        public const float MaxUp = 0.08f, MaxDown = 0.14f, MaxSide = 0.07f, MaxForward = 0.07f, MaxAngle = 3f, MaxShake = 1.2f;
        // Accelerations above this in one step are teleports, respawns or seat swaps, not motion.
        public const float MaxSample = 400f;
        // How much of the motion is left at full LT zoom.
        public const float AimKeep = 0.2f;

        public static MotionTuning Tuning(VehCategory c)
        {
            switch (c)
            {
                //                                lift    surge   lean    pAcc  pLift roll  yawLag freq damp  shake  speed  idle
                case VehCategory.Light:      return new MotionTuning(0.008f, 0.004f, 0.005f, 0.12f, 0.04f, 0.15f, 0f,   2.6f, 0.35f, 0.04f, 0.004f, 0f);
                case VehCategory.Armored:    return new MotionTuning(0.006f, 0.004f, 0.004f, 0.10f, 0.03f, 0.10f, 0f,   2.0f, 0.50f, 0.03f, 0.003f, 0.04f);
                case VehCategory.Plane:      return new MotionTuning(0.004f, 0.002f, 0.003f, 0.05f, 0.05f, 0.05f, 0.6f, 1.6f, 0.70f, 0.01f, 0.002f, 0.02f);
                case VehCategory.Helicopter: return new MotionTuning(0.006f, 0.004f, 0.006f, 0.08f, 0.03f, 0.12f, 1.5f, 1.3f, 0.55f, 0.02f, 0.002f, 0.08f);
                case VehCategory.Boat:       return new MotionTuning(0.010f, 0.004f, 0.006f, 0.10f, 0.05f, 0.15f, 1.0f, 1.0f, 0.40f, 0.03f, 0.002f, 0f);
                default:                     return new MotionTuning(0.004f, 0.002f, 0.002f, 0.05f, 0.02f, 0.05f, 0f,   3.0f, 0.60f, 0.02f, 0f,     0f);
            }
        }

        // Smoothed inputs (per physics step).
        float ax, ay, az, slowY, jolt, yawRate, speed;
        MotionSpring sx, sy, sz, sp, sr, syaw;
        MotionSpring tx, ty, tz;   // third person
        float time;
        public bool Primed;

        public void Reset()
        {
            ax = ay = az = slowY = jolt = yawRate = speed = 0f;
            sx = sy = sz = sp = sr = syaw = default(MotionSpring);
            tx = ty = tz = default(MotionSpring);
            Primed = false;
        }

        // One physics step. Returns false (and ignores it) for a teleport-sized jump.
        public bool Sample(float accX, float accY, float accZ, float turnRate, float spd, float dt)
        {
            if (dt <= 0f) return false;
            if (Math.Abs(accX) + Math.Abs(accY) + Math.Abs(accZ) > MaxSample) return false;
            float k = Ease(dt, 0.04f);       // light filter: physics steps are noisy
            ax += (accX - ax) * k; ay += (accY - ay) * k; az += (accZ - az) * k;
            slowY += (accY - slowY) * Ease(dt, 0.25f);
            // Jolts: how far vertical acceleration departs from its slow average (rough ground, chop), decaying.
            float hp = Math.Abs(accY - slowY);
            jolt += (hp - jolt) * Ease(dt, hp > jolt ? 0.03f : 0.2f);
            yawRate += (turnRate - yawRate) * Ease(dt, 0.08f);
            speed = spd;
            Primed = true;
            return true;
        }

        // One rendered frame: steps the springs toward the targets and returns the pose to apply.
        // strength = CameraModel.MotionStrength; aimT = 0..1 first-person zoom blend (LT).
        public MotionPose Step(VehCategory c, float strength, float aimT, float dt)
        {
            var t = Tuning(c);
            if (dt > 0f) time += dt;
            if (time > 10000f) time -= 10000f;
            float y = Clamp(-ay * t.Lift, -MaxDown, MaxUp);
            float z = Clamp(-az * t.Surge, -MaxForward, MaxForward);
            float x = Clamp(-ax * t.Lean, -MaxSide, MaxSide);
            float pitch = Clamp(-az * t.PitchAccel + ay * t.PitchLift, -MaxAngle, MaxAngle);
            float roll = Clamp(ax * t.Roll, -MaxAngle, MaxAngle);
            float yaw = Clamp(-yawRate * t.YawLag, -MaxAngle, MaxAngle);
            if (dt > 0f)
            {
                sx.Step(x, t.Freq, t.Damping, dt); sy.Step(y, t.Freq, t.Damping, dt); sz.Step(z, t.Freq, t.Damping, dt);
                sp.Step(pitch, t.Freq, t.Damping, dt); sr.Step(roll, t.Freq, t.Damping, dt); syaw.Step(yaw, t.Freq * 0.8f, Math.Max(0.6f, t.Damping), dt);
            }
            float shake = Clamp(jolt * t.Shake + Math.Abs(speed) * t.SpeedShake + t.Idle, 0f, MaxShake);
            float s = Math.Max(0f, strength) * (1f - (1f - AimKeep) * Clamp(aimT, 0f, 1f));
            var o = new MotionPose
            {
                X = sx.Pos * s, Y = (sy.Pos + shake * 0.01f * Noise(time, 0.7f)) * s, Z = sz.Pos * s,
                Pitch = Clamp(sp.Pos + shake * Noise(time, 0f), -MaxAngle, MaxAngle) * s,
                Yaw = Clamp(syaw.Pos + shake * 0.5f * Noise(time, 2.1f), -MaxAngle, MaxAngle) * s,
                Roll = Clamp(sr.Pos + shake * 0.6f * Noise(time, 4.3f), -MaxAngle, MaxAngle) * s,
            };
            return o;
        }

        // Screen views (Nick 11 Dec): tanks, APCs and turrets show a camera feed on a screen, so the operator's head
        // bobs in front of a still picture. No lean, tilt or perspective change: the whole picture shifts on screen.
        // The body pose maps to a shift (fraction of the screen; + = picture moves right / up): the head drops on a
        // landing, so the picture jumps up; braking throws the head forward and down, so the picture rises.
        public const float MaxScreenShift = 0.03f;
        public static bool IsScreenView(VehCategory c, bool vehicleCamera) => vehicleCamera && (c == VehCategory.Armored || c == VehCategory.Emplacement);
        public static void ScreenShift(MotionPose p, out float sx, out float sy)
        {
            sy = Clamp(-p.Y * 0.25f + p.Pitch * 0.004f, -MaxScreenShift, MaxScreenShift);
            sx = Clamp(-p.X * 0.25f - p.Yaw * 0.004f, -MaxScreenShift, MaxScreenShift);
        }

        // Third person (Nick 11 Dec): lighter. No lean, pitch or sway (the chase camera already trails the vehicle);
        // only jolts: the camera dips on landings and impacts, floats a little in the air, is pushed back under
        // acceleration / G, and shakes on rough ground. Larger in metres than first person, because the camera is
        // several metres away. Rotation is shake only.
        public const float MaxUp3 = 0.3f, MaxDown3 = 0.6f, MaxSide3 = 0.3f, MaxBack3 = 0.6f, MaxShake3 = 1f;
        public MotionPose StepThird(VehCategory c, float strength, float aimT, float dt)
        {
            var t = Tuning(c);
            if (dt > 0f) time += dt;
            if (time > 10000f) time -= 10000f;
            float y = Clamp(-ay * t.Lift * 6f, -MaxDown3, MaxUp3);
            float z = Clamp(-az * t.Surge * 10f, -MaxBack3, MaxBack3);
            float x = Clamp(-ax * t.Lean * 4f, -MaxSide3, MaxSide3);
            float freq = t.Freq * 1.2f, damp = Math.Max(0.45f, t.Damping);
            if (dt > 0f) { tx.Step(x, freq, damp, dt); ty.Step(y, freq, damp, dt); tz.Step(z, freq, damp, dt); }
            float shake = Clamp(jolt * t.Shake, 0f, MaxShake3);
            float s = Math.Max(0f, strength) * (1f - (1f - AimKeep) * Clamp(aimT, 0f, 1f));
            return new MotionPose
            {
                X = tx.Pos * s, Y = (ty.Pos + shake * 0.02f * Noise(time, 0.7f)) * s, Z = tz.Pos * s,
                Pitch = shake * Noise(time, 0f) * s, Yaw = shake * 0.5f * Noise(time, 2.1f) * s, Roll = shake * 0.3f * Noise(time, 4.3f) * s,
            };
        }

        // Shake: a few unrelated sines, so it never settles into an obvious rhythm. -1..1.
        public static float Noise(float t, float phase) =>
            (float)(Math.Sin(t * 23.0 + phase) * 0.5 + Math.Sin(t * 37.3 + phase * 1.7) * 0.3 + Math.Sin(t * 61.1 + phase * 2.9) * 0.2);

        static float Ease(float dt, float tau) => tau <= 0f ? 1f : (float)(1.0 - Math.Exp(-dt / tau));
        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
