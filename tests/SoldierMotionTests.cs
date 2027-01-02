using System;
using RavenfieldController;

static class SoldierMotionTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL SoldierMotionTests " + what); } }
    static float Gap(V3 a, V3 b) { return (a - b).Length; }

    // A made-up soldier: bones along their own -x like the game's, standing with bent knees and the arms half ahead.
    static readonly V3[] arm = Arms();
    internal static V3[] Arms()
    {
        var a = new V3[19]; float[] len = { 0f, .2f, .24f, .29f, .06f, 0f, .12f, .23f, .25f, 0f, .12f, .23f, .25f, 0f, .38f, .47f, 0f, .38f, .47f };
        for (int i = 1; i < 19; i++) a[i] = new V3(-len[i], 0f, 0f);
        a[5] = new V3(-.26f, 0f, .08f); a[9] = new V3(-.26f, 0f, -.08f); a[13] = new V3(0f, 0f, .10f); a[16] = new V3(0f, 0f, -.10f); return a;
    }
    internal static Q4 Along(V3 d) { return Q4.FromTo(new V3(-1f, 0f, 0f), d); }
    internal static Q4[] Stand()
    {
        var r = new Q4[19]; var up = Q4.Look(new V3(0f, 0f, 1f), new V3(0f, 1f, 0f)) * Along(new V3(0f, 1f, 0f)); up = Q4.Turn(new V3(0f, 1f, 0f), V3.Dot(up * new V3(0f, 0f, 1f), new V3(1f, 0f, 0f)) > .9f ? 0f : 90f) * up;
        for (int i = 0; i < 5; i++) r[i] = up;
        r[5] = Along(new V3(1f, 0f, 0f)); r[9] = Along(new V3(-1f, 0f, 0f));
        r[6] = Along(new V3(.2f, -.8f, .4f)); r[7] = Along(new V3(-.3f, -.1f, .9f)); r[8] = Along(new V3(0f, 0f, 1f));
        r[10] = Along(new V3(-.2f, -.8f, .4f)); r[11] = Along(new V3(.3f, -.1f, .9f)); r[12] = Along(new V3(0f, 0f, 1f));
        foreach (int k in new[] { 13, 16 }) { r[k] = Along(new V3(0f, -.9f, .43f)); r[k + 1] = Along(new V3(0f, -.95f, -.3f)); r[k + 2] = Along(new V3(0f, 0f, 1f)); }
        return r;
    }

    static V3[] Go(MotionInput m, int frames, out Q4[] r, MotionState s = null)
    {
        s = s ?? new MotionState(3f); var p = new V3[19]; r = null; var hips = new V3();
        for (int i = 0; i < frames; i++) { hips = new V3(0f, .72f, 0f); r = Stand(); SoldierMotion.Apply(s, m, ref hips, r, arm, p); }
        SoldierMotion.Place(hips, r, arm, p); return p;
    }

    public static int Run()
    {
        var q = Q4.Turn(new V3(0f, 1f, 0f), 90f); check(Gap(q * new V3(0f, 0f, 1f), new V3(1f, 0f, 0f)) < 1e-4f, "a right turn turns right");
        check(Gap((q * q.Back) * new V3(1f, 2f, 3f), new V3(1f, 2f, 3f)) < 1e-4f, "there and back");
        var l = Q4.Look(new V3(0f, 0f, -1f), new V3(0f, 1f, 0f)); check(Gap(l * new V3(0f, 0f, 1f), new V3(0f, 0f, -1f)) < 1e-3f && Gap(l * new V3(0f, 1f, 0f), new V3(0f, 1f, 0f)) < 1e-3f, "looks straight back");

        check(GunHold.Sort(0, true, .7f, -.2f) == HoldKind.Rifle && GunHold.Sort(1, true, .3f, -.05f) == HoldKind.Pistol, "rifles and pistols");
        check(GunHold.Sort(0, false, .7f, 0f) == HoldKind.None && GunHold.Sort(0, true, .1f, 0f) == HoldKind.None && GunHold.Sort(2, true, .7f, 0f) == HoldKind.None && GunHold.Sort(3, true, .7f, 0f) == HoldKind.None, "grenades, bags, launchers and blades keep the game's hands");

        // feet of the clips against the way he goes
        check(Math.Abs(SoldierMotion.ClipSpeed(new V3(0f, 0f, 2f), false, false) - 1.37f) < .01f && Math.Abs(SoldierMotion.ClipSpeed(new V3(0f, 0f, 3.2f), false, false) - 2.8f) < .02f, "measured clips");
        check(SoldierMotion.ClipSpeed(new V3(), false, false) == 0f && SoldierMotion.Pace(0f, 0f) == 1f, "standing still");
        for (float v = .3f; v < 8f; v += .1f) for (int d = 0; d < 360; d += 15) foreach (bool c in new[] { false, true })
        {
            var s = new V3((float)Math.Sin(d * Math.PI / 180) * v, 0f, (float)Math.Cos(d * Math.PI / 180) * v); float k = SoldierMotion.ClipSpeed(s, c, false), pace = SoldierMotion.Pace(v, k);
            if (float.IsNaN(k) || k < 0f || pace < .85f || pace > 1.401f) { check(false, "pace at " + v + " toward " + d); break; }
        }
        {
            // A stun grenade: arm over the eyes, head down, and himself again a second or two later.
            var m = new MotionInput { Dt = 1f / 60f, Aim = new V3(0f, 0f, 1f), Alert = true, Weight = 1f, Dazed = true }; var s = new MotionState(3f); Q4[] r; var p = Go(m, 60, out r, s); var eyes = p[SoldierMotion.Head] + new V3(.05f, .07f, .19f);
            check(Gap(p[SoldierMotion.HandL], eyes) < .03f, "dazed: the left hand in front of his eyes, " + Gap(p[SoldierMotion.HandL], eyes)); m.Dazed = false; var recovered = Go(m, 180, out r, s); var never = Go(m, 180, out r, new MotionState(3f)); check(Gap(recovered[SoldierMotion.HandL], never[SoldierMotion.HandL]) < .03f, "over it");
        }
        check(Math.Abs(SoldierMotion.Looks(50f, 60f) - 50f) < .1f && SoldierMotion.Looks(200f, 10f) < 40f, "a scope brings soldiers near");

        var gun = new GunHold { Kind = HoldKind.Rifle, InHand = Q4.Look(new V3(-1f, 0f, 0f), new V3(0f, 1f, 0f)), Muzzle = new V3(-.04f, .14f, .7f), Rear = -.2f };
        foreach (float yaw in new[] { -50f, 0f, 50f }) foreach (float pitch in new[] { -40f, 0f, 40f }) foreach (float v in new[] { 0f, 3f })
        {
            var aim = Q4.Turn(new V3(0f, 1f, 0f), yaw) * (Q4.Turn(new V3(1f, 0f, 0f), pitch) * new V3(0f, 0f, 1f)); Q4[] r; string at = " yaw " + yaw + " pitch " + pitch + " speed " + v;
            var p = Go(new MotionInput { Dt = 1f / 60f, Speed = new V3(0f, 0f, v), Clip = v * .8f, Aim = aim, Alert = true, Fighting = true, Weight = 1f, Gun = gun }, 120, out r);
            var barrel = r[8] * gun.InHand * new V3(0f, 0f, 1f); check(V3.Dot(barrel, aim) > .998f, "the gun is on the target," + at);
            for (int i = 1; i < 19; i++) if (Math.Abs(Gap(p[i], p[SoldierMotion.Parent[i]]) - arm[i].Length) > .002f || float.IsNaN(p[i].X)) check(false, "bone " + i + " keeps its length," + at);
            check(Gap(p[8], p[12]) < .55f && Gap(p[8], p[12]) > .1f, "both hands on the gun," + at + ": " + Gap(p[8], p[12]));
        }
        Q4[] rr; var still = new MotionInput { Dt = 1f / 60f, Aim = new V3(0f, 0f, 1f), Alert = true, Weight = 1f, Gun = gun };
        var a = Go(still, 120, out rr); check((rr[8] * gun.InHand * new V3(0f, 0f, 1f)).Y < -.2f, "the barrel is low when nobody is there");
        var plain = new V3[19]; SoldierMotion.Place(new V3(0f, .72f, 0f), Stand(), arm, plain);
        check(Math.Abs(a[15].Y - plain[15].Y) < .02f && Math.Abs(a[18].Y - plain[18].Y) < .02f, "feet stay on the ground"); check(a[0].Y > plain[0].Y + .04f, "he stands up straighter");
        // a clip whose feet go back slower than he walks: the foot on the ground stays put anyway, also while he turns
        foreach (float v in new[] { 1.5f, 3.2f }) foreach (float turning in new[] { 0f, 60f }) foreach (float dt in new[] { 1f / 60f, 1f / 25f })
        {
            var s = new MotionState(0f); var last = new V3[2]; float slide = 0f, before = 0f; int n = 0; var m = new MotionInput { Dt = dt, Turned = turning * dt, Speed = new V3(0f, 0f, v), Clip = v * .75f, Aim = new V3(0f, 0f, 1f), Alert = true, Weight = 1f, Gun = gun };
            for (int i = 0; i < (int)(4f / dt); i++)
            {
                var r0 = Stand(); var hip = new V3(0f, .80f, 0f); var q0 = new V3[19]; SoldierMotion.Place(hip, r0, arm, q0); var low = new bool[2];
                for (int k = 0; k < 2; k++) { float ph = (i * dt / .7f + k * .5f) % 1f, reach = v * .75f * .35f / 2f; low[k] = ph > .06f && ph < .44f; float z = ph < .5f ? reach - ph * 4f * reach : -reach + (ph - .5f) * 4f * reach, y = .08f + (ph < .5f ? 0f : .14f * (float)Math.Sin((ph - .5f) * 2 * Math.PI)); SoldierMotion.Reach(13 + k * 3, new V3(k == 0 ? .1f : -.1f, y, z), new V3(0f, 0f, 1f), r0, arm, q0); }
                var clip = new[] { q0[15], q0[18] }; SoldierMotion.Apply(s, m, ref hip, r0, arm, q0); SoldierMotion.Place(hip, r0, arm, q0);
                for (int k = 0; k < 2; k++)
                {
                    var f = q0[15 + k * 3]; if (low[k] && i * dt > 1.5f) { var stays = Q4.Turn(new V3(0f, 1f, 0f), -m.Turned) * last[k] - m.Speed * dt; var d = f - stays; d.Y = 0f; slide += d.Length / dt; before += v * .25f; n++; }
                    last[k] = f;
                }
            }
            check(slide / n < .12f + v * .03f, "feet stand still at " + v + " m/s, turning " + turning + ", " + 1f / dt + " fps: " + slide / n + " m/s, clip alone " + before / n);
        }
        if (Environment.GetEnvironmentVariable("MOTION_COST") != null)
        {
            var s = new MotionState(0f); var p = new V3[19]; var r0 = Stand(); var c = new Q4[19]; var w = System.Diagnostics.Stopwatch.StartNew(); still.Fighting = true; still.Weight = 1f;
            for (int i = 0; i < 20000; i++) { Array.Copy(r0, c, 19); var hip = new V3(0f, .72f, 0f); SoldierMotion.Apply(s, still, ref hip, c, arm, p); } Console.WriteLine("one soldier: " + w.Elapsed.TotalMilliseconds / 20.0 + " microseconds"); still.Fighting = false;
        }
        // a pistol nobody holds up: the left arm stays where the game has it
        var small = new GunHold { Kind = HoldKind.Pistol, InHand = gun.InHand, Muzzle = new V3(-.03f, .12f, .25f), Rear = -.05f }; still.Gun = small; still.Alert = false; var calm = Go(still, 60, out rr);
        check(Gap(calm[12] - calm[2], plain[12] - plain[2]) < .06f, "calm with a pistol the left hand stays: " + Gap(calm[12] - calm[2], plain[12] - plain[2]));
        still.Alert = true; still.Fighting = true; var up2 = Go(still, 120, out rr); check(Gap(up2[8], up2[12]) < .2f, "a pistol held up has both hands: " + Gap(up2[8], up2[12])); still.Fighting = false; still.Gun = gun;
        // a rifle that hangs down beside his leg: the left arm is not sent through him
        var hang = new GunHold { Kind = HoldKind.Rifle, InHand = Q4.Look(new V3(-.3f, -.95f, 0f), new V3(0f, 0f, 1f)), Muzzle = gun.Muzzle, Rear = -.2f }; var turned = Stand(); hang.InHand = turned[8].Back * Q4.Look(new V3(.1f, -1f, .1f), new V3(0f, 0f, 1f)); still.Gun = hang; still.Alert = true; still.Sprint = true; var low2 = Go(still, 60, out rr); still.Gun = null; var bare = Go(still, 60, out rr);
        check(Gap(low2[12], bare[12]) < .02f, "a rifle beside the leg leaves the left arm: " + Gap(low2[12], bare[12])); still.Sprint = false; still.Gun = gun;
        // left alone
        still.Weight = 0f; var off = Go(still, 30, out rr); for (int i = 0; i < 19; i++) if (Gap(off[i], plain[i]) > 1e-4f) { check(false, "weight 0 leaves bone " + i); break; }
        // recoil comes and goes, also at a poor frame rate
        foreach (float dt in new[] { 1f / 144f, 1f / 60f, 1f / 20f })
        {
            var s = new MotionState(0f); var m = still; m.Weight = 1f; m.Fighting = true; m.Dt = dt; Go(m, (int)(2f / dt), out rr, s); float most = 0f; m.Shots = 1; Go(m, 1, out rr, s); m.Shots = 0;
            for (int i = 0; i < (int)(1f / dt); i++) { Go(m, 1, out rr, s); most = Math.Max(most, s.Kick); if (float.IsNaN(s.Kick)) break; }
            check(most > .003f && most <= .06f && Math.Abs(s.Kick) < .002f, "recoil at " + 1f / dt + " fps: most " + most + ", then " + s.Kick);
            m.Speed = new V3(0f, 0f, 5f); for (int i = 0; i < 60; i++) { m.Speed = new V3(0f, 0f, i % 20 < 10 ? 5f : 0f); Go(m, 1, out rr, s); }
            check(s.Lag.Length < .051f && Math.Abs(s.LeanF) < 20f, "stop and go stays calm at " + 1f / dt + " fps");
        }
        Console.WriteLine("SoldierMotionTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
