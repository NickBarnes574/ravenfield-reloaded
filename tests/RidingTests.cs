// How a motorcycle rides: each rule on its own, then a few seconds of riding with the sticks held.
using System;
using RavenfieldController;

static class RidingTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL RidingTests " + what); } }
    static RideAsk Ask(float steer, float lean, float weight = 0f, float gas = .5f, float brake = 0f, bool rear = false, bool alone = false) { return new RideAsk { Steer = steer, Lean = lean, Weight = weight, Gas = gas, Brake = brake, Rear = rear, Alone = alone }; }
    static RideFelt Felt(float speed, bool ground = true, float roll = 0f, float pitch = 0f, float lost = 0f) { return new RideFelt { Speed = speed, Ground = ground, Roll = roll, Pitch = pitch, Lost = lost }; }
    // Holds the sticks for some seconds at one speed.
    static string Hold(RidingModel m, RideAsk a, float speed, RidingHelp help, float seconds) { string fell = null; for (float t = 0f; t < seconds && fell == null; t += .02f) fell = m.Step(a, Felt(speed), help, .02f); return fell; }

    public static int Run()
    {
        const RidingHelp off = RidingHelp.Off, on = RidingHelp.On, full = RidingHelp.Full; var m = new RidingModel();
        foreach (float v in new[] { 6f, 12f, 20f, 30f })
        {
            string at = " at " + (v * 3.6f).ToString("0") + " km/h"; float best = RidingModel.Cap(v);
            m.Reset(); check(Hold(m, Ask(1f, 0f), v, on, 2f) == null, "steering alone never throws him off," + at); float alone = m.Turn, half = m.Lean; check(alone > best * .6f && alone < best * .9f && half > 5f, "steering alone with help: it leans half and runs wide," + at + ": " + alone / best);
            m.Reset(); Hold(m, Ask(1f, .5f), v, on, 2f); check(m.Turn > alone * 1.1f && m.Turn < best * 1.15f, "leaning into it turns tighter," + at + ": " + m.Turn / best); float good = m.Hold; check(good > .95f, "and holds," + at + ": " + good);
            m.Reset(); Hold(m, Ask(1f, -1f), v, on, 2f); check(m.Turn < alone * .8f && m.Hold < good, "leaning out of it runs wide and slides," + at);
            m.Reset(); Hold(m, Ask(1f, 0f), v, off, 2f); check(Math.Abs(m.Lean) < .5f && m.Turn < alone, "without help it stays upright until he leans," + at);
            m.Reset(); check(Hold(m, Ask(1f, 0f), v, full, 2f) == null && Math.Abs(m.Turn / best - 1f) < .1f && m.Hold > .9f, "with full help steering is enough," + at + ": " + m.Turn / best);
            m.Reset(); Hold(m, Ask(1f, 0f, alone: true), v, on, 2f); check(Math.Abs(m.Turn / best - 1f) < .1f, "and on the keyboard," + at); float keys = m.Turn; m.Reset(); Hold(m, Ask(1f, 1f, alone: true), v, on, 2f); check(m.Turn >= keys, "Q and E still do something," + at);
            m.Reset(); Hold(m, Ask(-1f, -.5f), v, on, 2f); check(m.Turn < 0f && m.Lean < 0f && Math.Abs(m.Lean) <= RidingModel.Most, "the same to the left," + at);
            check(v * best <= RidingModel.Holds + .01f, "never more than the ground holds," + at);
        }
        m.Reset(); Hold(m, Ask(1f, 1f), 0f, on, 1f); check(Math.Abs(m.Turn) < .01f && m.Lean < 12f, "standing still it neither turns nor lies down: " + m.Lean); m.Reset(); Hold(m, Ask(1f, 0f), -3f, on, 1f); check(m.Turn < 0f, "backward it turns the other way, as a car does");
        // rear brake, brakes, weight
        m.Reset(); Hold(m, Ask(1f, .5f), 15f, on, 1f); float turn = m.Turn, hold = m.Hold; Hold(m, Ask(1f, .5f, rear: true), 15f, on, .2f); check(m.Turn > turn && m.Hold < hold * .4f && m.Stop > 3f, "the rear brake swings the back out and slows it"); check(Hold(m, Ask(1f, .5f), 15f, on, .2f) == null && m.Hold > .9f, "and it holds again when he lets go");
        m.Reset(); Hold(m, Ask(0f, 0f, 0f, 0f, 1f), 15f, on, .1f); check(m.Stop > 8f && m.Stop < 10f, "brakes: 50 km/h to nothing in two seconds"); m.Reset(); Hold(m, Ask(0f, 0f, 0f, 0f, 1f), .2f, on, .1f); check(m.Stop == 0f, "no brake once it stands: then it goes backward");
        m.Reset(); check(Hold(m, Ask(0f, 0f, -1f, 1f), 8f, on, 6f) == null && m.Tip > 30f, "weight back and gas: a wheelie, and help keeps it there: " + m.Tip); Hold(m, Ask(0f, 0f, 0f, 1f), 8f, on, 1f); check(m.Tip < 2f, "it comes down when he moves ahead");
        m.Reset(); check(Hold(m, Ask(0f, 0f, -1f, 1f), 8f, off, 6f) == "Flipped over backward", "without help he falls off behind"); m.Reset(); check(Hold(m, Ask(0f, 0f, -.7f, 1f), 8f, off, 6f) == null && m.Tip > 20f, "but not with care"); m.Reset(); check(Hold(m, Ask(0f, 0f, 1f, 0f, 1f), 15f, off, 3f) == "Over the handlebar", "without help, full brake and all the weight ahead"); m.Reset(); check(Hold(m, Ask(0f, 0f, 1f, 0f, 1f), 15f, on, 3f) == null, "with help not");
        m.Reset(); check(Hold(m, Ask(0f, 1f), 15f, off, 3f) == "Leaned too far", "without help, all the way over and not steering"); m.Reset(); check(Hold(m, Ask(1f, .9f), 15f, off, 5f) == null, "without help, over in a real turn is fine"); m.Reset(); check(Hold(m, Ask(0f, 1f), 15f, on, 5f) == null, "with help neither");
        // jumps
        foreach (var h in new[] { off, on, full })
        {
            Func<float, float, string> land = (roll, pitch) => { m.Reset(); for (int i = 0; i < 50; i++) m.Step(Ask(0f, 0f), Felt(15f, false), h, .02f); string r = m.Step(Ask(0f, 0f), Felt(15f, true, roll, pitch), h, .02f); check(m.Landed, "it knows it landed"); return r; };
            check(land(0f, 0f) == null && land(10f, 15f) == null && land(-10f, -15f) == null, "a fair landing, help " + h); bool down = h != full; check((land(60f, 0f) != null) == down && (land(-60f, 0f) != null) == down && (land(0f, -60f) != null) == down && (land(0f, 80f) != null) == down, "a bad landing, help " + h);
            m.Reset(); check((m.Step(Ask(0f, 0f), Felt(15f, true, 0f, 0f, 12f), h, .02f) != null) == down, "into a wall, help " + h);
        }
        m.Reset(); for (int i = 0; i < 8; i++) m.Step(Ask(0f, 0f), Felt(15f, false), off, .02f); check(m.Step(Ask(0f, 0f), Felt(15f, true, 60f), off, .02f) == null && !m.Landed, "a bump is no jump");
        float up, over; RidingModel.InAir(Ask(0f, 0f, -1f), 0f, 0f, on, out up, out over); check(up > 1f && over == 0f, "weight back lifts the front in the air"); RidingModel.InAir(Ask(0f, 1f), 0f, 0f, on, out up, out over); check(over > 1f, "leaning rolls it"); RidingModel.InAir(Ask(0f, 0f), 30f, -30f, on, out up, out over); check(up > 0f && over < 0f, "with help it comes level"); RidingModel.InAir(Ask(0f, 0f), 30f, -30f, off, out up, out over); check(up == 0f && over == 0f, "without help it stays as it is");
        check(RidingModel.Hurts(3f, 100f) == 0f && RidingModel.Hurts(20f, 100f) > 20f && RidingModel.Hurts(60f, 100f) <= 40f && RidingModel.Hurts(60f, 20f) == 15f && RidingModel.Hurts(60f, 4f) == 0f, "a fall hurts and never kills");
        Console.WriteLine("RidingTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
