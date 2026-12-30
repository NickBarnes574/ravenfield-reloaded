// SO-05 drones (So05DroneModel.cs + the So05Settings and So01Settings SO-05 keys): settings, signal, height, battery,
// bomb impact maths, shoot-down chances (D5), enemy drone tables (D8), observation sight (D6), launch rules, wheel text.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class So05DroneTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL So05 " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }
    static void Near(float want, float got, string what) { run++; if (Math.Abs(want - got) > 0.01f) { failed++; Console.WriteLine("FAIL So05 " + what + ": want " + want + " got " + got); } }

    public static int Run()
    {
        // Player settings (D3): off by default, 2 of each, 0..5, junk falls back to the default.
        var s = So05Settings.From(null);
        True(!s.On && s.Recon == 2 && s.Bomb == 2 && s.Fpv == 2, "defaults: off, 2 each");
        s = So05Settings.From(new Dictionary<string, string> { { So05Settings.KOn, "1" }, { So05Settings.KRecon, "0" }, { So05Settings.KBomb, "9" }, { So05Settings.KFpv, "x" } });
        True(s.On, "on");
        Eq("0", s.Recon.ToString(), "zero recon kept");
        Eq("5", s.Bomb.ToString(), "charges clamp at 5");
        Eq("2", s.Fpv.ToString(), "junk -> default");
        Eq("7", s.Total.ToString(), "total");
        Eq("5", s.For(DroneType.Bomb).ToString(), "For(bomb)");
        True(So05Settings.Keys.All(k => k.StartsWith("x:so05.")), "player keys are Reloaded fields");
        Eq("On (recon 0, bomb 5, FPV 2, jammers)", s.ToString(), "summary");

        // Enemy toggles (D8): default On in Enhanced, "0" = off; separate keys from the player's.
        var e = So01Settings.From(null);
        True(e.DroneObs && e.DroneBomb && e.DroneFpv, "enemy drones default on");
        e = So01Settings.From(new Dictionary<string, string> { { So01Settings.KMission, "1" }, { So01Settings.KDroneFpv, "0" } });
        True(e.DroneObs && e.DroneBomb && !e.DroneFpv, "FPV off only");
        True(e.ToString().Contains("FPV off") && e.ToString().Contains("obs on"), "summary names enemy drones");
        Eq("3", So01Settings.So05Keys.Length.ToString(), "three enemy keys");
        True(So01Settings.So05Keys.Intersect(So05Settings.Keys).Count() == 0, "enemy and player keys differ");

        // Specs: FPV fastest and shortest battery; yours take 4 simulated hits (D5: harder to hit, not invulnerable).
        True(So05DroneModel.Fpv.Speed > So05DroneModel.Recon.Speed && So05DroneModel.Fpv.Battery < So05DroneModel.Bomb.Battery, "FPV fast, short battery");
        Eq("4", (So05DroneModel.Recon.Hp / So05DroneModel.HitDamage).ToString(), "recon: 4 hits");
        Eq("2", (So05DroneModel.Fpv.Hp / So05DroneModel.HitDamage).ToString(), "your FPV: 2 hits");
        True(So05DroneModel.Recon.Hearing < So05DroneModel.Bomb.Hearing, "recon is the quiet one");
        True(So05DroneModel.EnemyFpvSpec.Hp <= So05DroneModel.HitDamage, "enemy FPV dies to one hit");

        // Signal: full to 250 m, half at 275, none at 300; bars.
        Near(1f, So05DroneModel.Signal(100f), "signal near");
        Near(0.5f, So05DroneModel.Signal(275f), "signal half");
        Near(0f, So05DroneModel.Signal(300f), "signal lost");
        Near(0f, So05DroneModel.Signal(999f), "signal far");
        Eq("4,3,2,1,0", string.Join(",", new[] { 1f, 0.8f, 0.5f, 0.1f, 0f }.Select(x => So05DroneModel.SignalBars(x).ToString()).ToArray()), "signal bars");
        True(So05DroneModel.SignalBack < So05DroneModel.SignalLost, "control back inside the lost line");

        // Height: 3 m floor (FPV 0.5 m), 120 m ceiling over the ground under the drone.
        Near(13f, So05DroneModel.ClampHeight(5f, 10f, DroneType.Recon), "floor");
        Near(10.5f, So05DroneModel.ClampHeight(5f, 10f, DroneType.Fpv), "FPV floor");
        Near(130f, So05DroneModel.ClampHeight(500f, 10f, DroneType.Bomb), "ceiling");
        Near(50f, So05DroneModel.ClampHeight(50f, 10f, DroneType.Bomb), "free between");

        // Battery.
        Near(1f, So05DroneModel.BatteryLeft(So05DroneModel.Recon, 0f), "full");
        Near(0.5f, So05DroneModel.BatteryLeft(So05DroneModel.Recon, 75f), "half");
        Near(0f, So05DroneModel.BatteryLeft(So05DroneModel.Fpv, 999f), "empty");

        // Bomb impact: from 19.62 m at rest, g 9.81 -> 2 s, straight down; moving 5 m/s -> 10 m ahead.
        float secs;
        var p = So05DroneModel.Impact(new[] { 0f, 19.62f, 0f }, new[] { 0f, 0f, 0f }, 0f, 9.81f, out secs);
        Near(2f, secs, "fall time");
        Near(0f, p[0], "straight down");
        p = So05DroneModel.Impact(new[] { 0f, 19.62f, 0f }, new[] { 0f, 0f, 5f }, 0f, 9.81f, out secs);
        Near(10f, p[2], "leads with speed");
        p = So05DroneModel.Impact(new[] { 0f, 10f, 0f }, new[] { 0f, 0f, 0f }, 2f, 9.81f, out secs);
        Near(2f, p[1], "lands on the ground height");
        True(So05DroneModel.Impact(new[] { 0f, 1f, 0f }, new[] { 0f, 0f, 0f }, 5f, 9.81f, out secs) == null, "below ground: no impact");
        p = So05DroneModel.Impact(new[] { 0f, 10f, 0f }, new[] { 0f, 4f, 0f }, 0f, 9.81f, out secs);
        True(secs > Math.Sqrt(2 * 10 / 9.81), "climbing drone: falls later");

        // D5 shoot-down chance: small, falls with distance, halves when fast or high, zero out of range.
        float close = So05DroneModel.HitChance(10f, 2f, 20f), far = So05DroneModel.HitChance(120f, 2f, 20f);
        True(close > far && close <= 0.08f, "closer is likelier, never above 8%/s");
        Near(So05DroneModel.HitChance(10f, 0f, 20f) / 2f, So05DroneModel.HitChance(10f, 10f, 20f), "the bomb drone's top speed halves it");
        True(So05DroneModel.HitChance(10f, 5f, 20f) < So05DroneModel.HitChance(10f, 0f, 20f), "any speed helps");
        True(So05DroneModel.HitChance(10f, 40f, 20f) > 0.02f, "never untouchable");

        // IM-04: noticing, two shooters, and what that does to a drone's life.
        Near(1f, So05DroneModel.NoticeChance(40f, 40f, false), "heard: noticed");
        True(So05DroneModel.NoticeChance(60f, 40f, true) > So05DroneModel.NoticeChance(60f, 40f, false) && So05DroneModel.NoticeChance(60f, 40f, false) > 0f, "alert soldiers spot it sooner");
        Near(0f, So05DroneModel.NoticeChance(80f, 40f, true), "too far to notice");
        Eq("c,a", string.Join(",", So05DroneModel.Shooters(new[] { "a", "b", "c", "d" }, new List<string> { "c", "x" }).ToArray()), "keeps who follows it, then the nearest");
        Eq("1", So05DroneModel.Shooters(new[] { "a" }, new List<string>()).Count.ToString(), "one soldier, one shooter");
        float hover = Life(5, 0f), moving = Life(5, 8f), one = Life(1, 0f);
        Console.WriteLine("So05 bomb drone at 50 m, average life: hover " + hover.ToString("0") + " s, at 8 m/s " + moving.ToString("0") + " s (before IM-04: 15 s with 5 soldiers); one soldier " + one.ToString("0") + " s");
        True(hover > 33f && hover < 48f, "hovering near five soldiers: about 40 s");
        True(moving > hover * 1.4f, "moving lasts clearly longer");
        True(hover < 90f, "it can still be shot down");

        // IM-04: flying.
        True(So05DroneModel.ObsLooks(300f, 10f) && !So05DroneModel.ObsLooks(400f, 10f) && !So05DroneModel.ObsLooks(300f, 60f), "looks at fresh contacts in its area only");
        True(!So05DroneModel.ObsBreaksOff(2) && So05DroneModel.ObsBreaksOff(3), "breaks off after three reports in a row");
        True(!So05DroneModel.ObsCalls(20f) && So05DroneModel.ObsCalls(1000f), "the radio call is for a new sighting");
        True(So05DroneModel.Leaves(DroneType.Recon, 10f, 60f) && So05DroneModel.Leaves(DroneType.Bomb, 40f, 90f), "badly damaged: goes home");
        True(!So05DroneModel.Leaves(DroneType.Recon, 35f, 60f) && !So05DroneModel.Leaves(DroneType.Fpv, 5f, 20f) && !So05DroneModel.Leaves(DroneType.Bomb, 0f, 90f), "first hit, FPV and wreck: no");
        var rnd = new Random(7); float ang = 0f; bool ok = true, loops = false, pauses = false;
        for (int i = 0; i < 500; i++)
        {
            bool fol = i % 2 == 0;
            var leg = So05DroneModel.NextLeg(ang, fol, new[] { (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble() });
            float turn = ((leg.Angle - ang) % 360f + 360f) % 360f;
            if (turn < 99f || turn > 261f || leg.Height < 40f || leg.Height > 70f || leg.Pause > 3f || leg.Radius > 85f || (leg.Pause > 0f && leg.Loop > 0f)) ok = false;
            if (fol && !So05DroneModel.ObsCanSee(new[] { leg.Radius, leg.Height, 0f }, new[] { 0f, 0f, 0f })) ok = false;
            loops |= leg.Loop > 0f; pauses |= leg.Pause > 0f; ang = leg.Angle;
        }
        True(ok && loops && pauses, "legs: 40-70 m up, pauses of 3 s at most, and following it can see the contact");
        True(So05DroneModel.BombHover <= 2f && So05DroneModel.BombReturn < So05DroneModel.BombInterval, "bomb drone: short stop above you");
        Near(close / 2f, So05DroneModel.HitChance(10f, 2f, 80f), "high halves it");
        Near(0f, So05DroneModel.HitChance(150f, 2f, 20f), "out of range");
        Near(0f, So05DroneModel.HitChance(-1f, 2f, 20f), "bad distance");

        // D8 enemy tables: Light obs only; Standard + bomb; Heavy 2 obs + bomb + 2 FPV; clamps.
        Eq("1,0,0", Mix(0), "light mix");
        Eq("1,1,0", Mix(1), "standard mix");
        Eq("2,1,2", Mix(2), "heavy mix");
        Eq("2,1,2", Mix(7), "density clamps high");
        Eq("1,0,0", Mix(-2), "density clamps low");
        Eq("2", So05DroneModel.MaxEnemyInAir.ToString(), "2 in the air at once");

        // D6 observation sight: within 80 m, inside a 60-degree cone below it.
        True(So05DroneModel.ObsCanSee(new[] { 0f, 45f, 0f }, new[] { 0f, 0f, 0f }), "straight below");
        True(So05DroneModel.ObsCanSee(new[] { 0f, 45f, 0f }, new[] { 40f, 0f, 0f }), "41.6 degrees off: seen");
        True(!So05DroneModel.ObsCanSee(new[] { 0f, 45f, 0f }, new[] { 79f, 0f, 0f }), "60.3 degrees off: not seen");
        True(!So05DroneModel.ObsCanSee(new[] { 0f, 85f, 0f }, new[] { 0f, 0f, 0f }), "85 m: out of range");
        True(!So05DroneModel.ObsCanSee(new[] { 0f, 0f, 0f }, new[] { 0f, 10f, 0f }), "above it: not seen");

        // Launch rules (null = go).
        Func<DroneType, int, int, int, bool, float, float, bool, bool, bool, string> L = (t, d, used, air, alerted, sinceAlert, sinceLast, exfil, lz, exposed) =>
            So05DroneModel.LaunchProblem(t, d, true, used, air, alerted, sinceAlert, sinceLast, exfil, lz, exposed);
        True(L(DroneType.Bomb, 1, 0, 0, true, 120f, 999f, false, false, true) == null, "standard bomb drone: go");
        True(L(DroneType.Bomb, 0, 0, 0, true, 120f, 999f, false, false, true).Contains("none"), "light: no bomb drone");
        True(L(DroneType.Fpv, 1, 0, 0, true, 120f, 999f, false, false, true).Contains("none"), "standard: no FPV");
        True(L(DroneType.Fpv, 2, 0, 0, true, 120f, 999f, false, false, true) == null, "heavy FPV: go");
        True(L(DroneType.Fpv, 2, 2, 0, true, 120f, 999f, false, false, true).Contains("limit"), "FPV limit");
        True(L(DroneType.Bomb, 2, 0, 2, true, 120f, 999f, false, false, true).Contains("air"), "two in the air");
        True(L(DroneType.Bomb, 2, 0, 0, false, 0f, 999f, false, false, true).Contains("not alerted"), "needs alert");
        True(L(DroneType.Bomb, 2, 0, 0, true, 30f, 999f, false, false, true).Contains("waits"), "60 s after alert");
        True(L(DroneType.Bomb, 2, 0, 0, true, 120f, 10f, false, false, true) == "cooldown", "cooldown between launches");
        True(L(DroneType.Bomb, 2, 0, 0, true, 120f, 999f, true, false, true).Contains("extraction"), "never on the exfil approach");
        True(L(DroneType.Bomb, 2, 0, 0, true, 120f, 999f, false, true, true).Contains("landing zone"), "never at the LZ");
        True(L(DroneType.Fpv, 2, 0, 0, true, 120f, 999f, false, false, false).Contains("cover"), "FPV waits for you to leave cover");
        True(L(DroneType.Bomb, 2, 0, 0, true, 120f, 999f, false, false, false) == null, "bomb drone comes anyway (then waits above)");
        True(So05DroneModel.LaunchProblem(DroneType.Bomb, 2, false, 0, 0, true, 120f, 999f, false, false, true) == "toggle off", "toggle off");
        True(So05DroneModel.DiveWarningSeconds >= 3.5f, "FPV dive gives about 4 s warning");
        // SO-05d: FPV flight model and the feed screen values.
        True(Math.Abs(So05DroneModel.Expo(1f, 0.45f) - 1f) < 1e-4f && Math.Abs(So05DroneModel.Expo(-1f, 0.45f) + 1f) < 1e-4f, "expo keeps full rate at full stick");
        True(So05DroneModel.Expo(0.3f, 0.45f) < 0.3f, "expo softens small inputs");
        True(So05DroneModel.Fpv.Speed >= 40f, "FPV autopilot speed matches the new flight model");
        True(So05DroneModel.RangeScale(DroneType.Fpv) == 4f && So05DroneModel.RangeScale(DroneType.Bomb) == 2f && So05DroneModel.RangeScale(DroneType.Recon) == 2f, "0.85.20.42: every link reaches twice as far (FPV 1200 m, others 600 m)");
        True(So05DroneModel.Easing(0f) && So05DroneModel.Easing(2.9f) && !So05DroneModel.Easing(3f) && !So05DroneModel.Easing(-1f), "a mode switch eases for 3 s");
        True(So05DroneModel.RateScale(0f) < 0.5f && So05DroneModel.RateScale(3f) == 1f && So05DroneModel.RateScale(-1f) == 1f, "rotation rates build up after a switch");
        float ez = 16f; for (int i = 0; i < 50; i++) ez = So05DroneModel.FlightSpeedStep(ez, 26f, 0f, 9.81f, 0.02f, So05DroneModel.FpvModeAccel, 0f);
        True(ez > 16f && ez < 22f, "into flight: speed builds gradually (" + ez.ToString("0.0") + " m/s after 1 s)");
        True(Math.Abs(So05DroneModel.CellVolts(1f, 0f) - 4.2f) < 0.01f, "full LiPo cell 4.20 V");
        True(So05DroneModel.CellVolts(0.1f, 0f) < 3.7f && So05DroneModel.CellVolts(0f, 1f) >= 3.0f, "near empty sags, floor 3.0 V");
        True(So05DroneModel.CellVolts(0.5f, 1f) < So05DroneModel.CellVolts(0.5f, 0f), "load sags the voltage");
        True(So05DroneModel.MahUsed(DroneType.Fpv, 1f) == 0 && So05DroneModel.MahUsed(DroneType.Fpv, 0f) == 1300, "mAh used counts up to the pack size");
        True(So05DroneModel.Clock(84.9f) == "01:24" && So05DroneModel.Clock(-3f) == "00:00", "flight clock mm:ss");
        True(So05DroneModel.Rssi(1f) == 99 && So05DroneModel.Rssi(0f) == 0, "RSSI 0-99");
        True(So05DroneModel.Lq(1f) == "9:99" && So05DroneModel.Lq(0f) == "0:00", "LQ");
        True(So05DroneModel.LowBattery(0.15f) && !So05DroneModel.LowBattery(0.5f), "low battery under 20 %");
        // 0.85.20.41: launch from your hands, FPV hover + flight modes.
        True(So05DroneModel.LaunchOffset(0f) == 0f && So05DroneModel.LaunchOffset(So05DroneModel.LaunchHold) == 0f, "the drone stays in your hands during the throw");
        True(Math.Abs(So05DroneModel.LaunchOffset(So05DroneModel.LaunchSeconds) - 3.05f) < 1e-3f, "it rises 10 ft before the feed");
        True(So05DroneModel.LaunchOffset(1f) > 0f && So05DroneModel.LaunchOffset(1f) < 3.05f, "rises smoothly");
        True(So05DroneModel.LaunchHold + So05DroneModel.LaunchClimb <= So05DroneModel.LaunchSeconds, "the feed starts after the climb");
        True(!So05DroneModel.FpvArmed(false, 3f) && So05DroneModel.FpvArmed(false, 10f) && So05DroneModel.FpvArmed(true, 2f), "FPV arms 10 m from you and stays armed");
        True(So05DroneModel.FlightTargetSpeed(0f) == So05DroneModel.FpvFlightCruise, "centred throttle = cruise");
        True(So05DroneModel.FlightTargetSpeed(1f) == So05DroneModel.Fpv.Speed && So05DroneModel.FlightTargetSpeed(-1f) == So05DroneModel.FpvFlightMin, "full throttle = top speed, back = slow");
        float sp = 26f; for (int i = 0; i < 300; i++) sp = So05DroneModel.FlightSpeedStep(sp, 40f, 0f, 9.81f, 0.02f);
        True(Math.Abs(sp - 40f) < 0.5f, "level flight settles at the throttle's speed");
        True(So05DroneModel.FlightSpeedStep(30f, 30f, 45f, 9.81f, 1f) > 30f && So05DroneModel.FlightSpeedStep(30f, 30f, -45f, 9.81f, 1f) < 30f, "a dive speeds up, a climb slows down");
        True(So05DroneModel.FlightSpeedStep(54f, 40f, 90f, 9.81f, 5f) <= So05DroneModel.FpvTopSpeed, "a dive tops out");
        True(So05DroneModel.TurnRate(0f, 30f, 9.81f) == 0f && So05DroneModel.TurnRate(45f, 26f, 9.81f) > 15f && So05DroneModel.TurnRate(-45f, 26f, 9.81f) < -15f, "banking turns it");
        True(So05DroneModel.TurnRate(45f, 15f, 9.81f) > So05DroneModel.TurnRate(45f, 35f, 9.81f), "turns tighter when slow");
        True(So05DroneModel.FpvHoverSpeed < So05DroneModel.Fpv.Speed && So05DroneModel.FpvHoverSpeed > So05DroneModel.Bomb.Speed, "hover is slower than flight, quicker than the bomb drone");
        // 27 Dec: 3 bombs, return to the operator.
        True(So05DroneModel.BombsPerDrone == 3, "bomb drone carries 3 bombs");
        True(Math.Abs(So05DroneModel.RecallAim(50f, 101.3f, 100f) - 116.3f) < 1e-3f, "far away: it comes back at 15 m above the operator");
        True(So05DroneModel.RecallAim(5f, 101.3f, 100f) == 101.3f, "close: it comes down to the operator's hands");
        True(So05DroneModel.Caught(2f) && !So05DroneModel.Caught(4f), "caught within 2.5 m");
        // 27 Dec: attack drones pick the better target, player or AI.
        Func<bool, float, int, bool, bool, bool, bool, bool, float> TS = So05DroneModel.TargetScore;
        True(TS(true, 50f, 2, false, false, false, false, false) > TS(true, 50f, 0, false, false, false, true, false), "a group of three AI beats a lone player");
        True(TS(true, 50f, 0, false, false, false, true, false) > TS(true, 50f, 0, false, false, false, false, false), "alone, the player counts a bit more than one AI");
        True(TS(false, 50f, 0, false, false, true, true, false) < 0f && TS(true, 50f, 0, false, false, true, true, false) > 0f, "a bomb can't reach under a roof, an FPV can");
        True(TS(true, 50f, 0, true, false, false, false, false) > TS(true, 50f, 0, true, true, false, false, false), "FPV prefers a soft vehicle to armor");
        True(TS(true, 40f, 0, false, false, false, false, false) > TS(true, 120f, 0, false, false, false, false, false), "nearer is better");
        True(TS(true, 60f, 0, false, false, false, false, true) > TS(true, 50f, 0, false, false, false, false, false), "the current target keeps a margin");
        // 26 Dec: dedicated drone operators.
        True(So05DroneModel.Count(So05DroneModel.Operators, 0) == 1 && So05DroneModel.Count(So05DroneModel.Operators, 1) == 2 && So05DroneModel.Count(So05DroneModel.Operators, 2) == 3, "1/2/3 drone operators (Light/Standard/Heavy)");
        True(So05DroneModel.ObsOperator(0, 2) == 0 && So05DroneModel.ObsOperator(1, 2) == 1 && So05DroneModel.ObsOperator(2, 2) == -1 && So05DroneModel.ObsOperator(0, 0) == -1, "one observation drone per operator, extras stay grounded");
        True(So05DroneModel.OperatorCanLaunch(true, false, 200f), "a free operator in range launches");
        True(!So05DroneModel.OperatorCanLaunch(false, false, 200f) && !So05DroneModel.OperatorCanLaunch(true, true, 200f), "dead or busy operators don't");
        True(!So05DroneModel.OperatorCanLaunch(true, false, 30f) && !So05DroneModel.OperatorCanLaunch(true, false, 600f), "not right next to the contact, not too far away");
        True(So05DroneModel.FpvKills(2f, false), "FPV detonating at 2 m kills a soldier on foot");
        True(!So05DroneModel.FpvKills(2f, true), "seated soldiers are covered by vehicle damage, not the direct hit");
        True(!So05DroneModel.FpvKills(4f, false), "beyond 3 m only the blast applies");
        True(So05DroneModel.FpvKillRadius > So05DroneModel.FpvBlast, "the dive detonates inside the kill radius");

        // Wheel: why a launch is greyed out.
        True(So05DroneModel.Unavailable(2, true, false, false, false) == null, "can launch");
        Eq("Single player only for now", So05DroneModel.Unavailable(2, true, false, false, true), "co-op");
        Eq("None left", So05DroneModel.Unavailable(0, true, false, false, false), "none left");
        Eq("A drone is already up", So05DroneModel.Unavailable(2, true, false, true, false), "one at a time");
        Eq("Get out of the vehicle first", So05DroneModel.Unavailable(2, true, true, false, false), "seated");
        Eq("You're down", So05DroneModel.Unavailable(2, false, false, false, false), "dead");
        Eq("Launch recon drone", So05DroneModel.Label(DroneType.Recon), "label");
        True(So05DroneModel.Detail(DroneType.Bomb).StartsWith(So05DroneModel.BombsPerDrone + " bombs"), "bomb detail");

        Console.WriteLine("So05DroneTests: " + run + " run, " + failed + " failed");
        return failed;
    }

    // Average seconds until a drone with 100 health is down, 50 m from n soldiers who hear it at once.
    static float Life(int n, float speed)
    {
        var r = new Random(11); double sum = 0; const int Runs = 4000;
        int shooters = So05DroneModel.Shooters(Enumerable.Range(0, n), new List<int>()).Count;
        for (int k = 0; k < Runs; k++)
        {
            float hp = 100f, t = So05DroneModel.TrackSeconds;
            while (hp > 0f) { for (int i = 0; i < shooters; i++) if (r.NextDouble() < So05DroneModel.HitChance(50f, speed, 30f) * So05DroneModel.FireTick) hp -= So05DroneModel.HitDamage; t += So05DroneModel.FireTick; }
            sum += t;
        }
        return (float)(sum / Runs);
    }

    static string Mix(int d)
    {
        return So05DroneModel.Count(So05DroneModel.EnemyObs, d) + "," + So05DroneModel.Count(So05DroneModel.EnemyBomb, d) + "," + So05DroneModel.Count(So05DroneModel.EnemyFpv, d);
    }
}
