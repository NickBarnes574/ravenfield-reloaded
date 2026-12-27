// SO-10 soldier tactics (AiTacticsModel.cs + settings key).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.AiTacticsModel;

static class AiTacticsTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }

    // Seconds of a gunner hearing n people at a distance until he is sure; -1 = never within 20 s.
    static float Until(int n, float d, float speed, bool crouched, float level)
    {
        float l = 0f;
        for (float t = 0f; t < 20f; t += M.EarTick)
        {
            float h = 0f; for (int i = 0; i < n; i++) h += M.Heard(d, M.Loudness(speed, crouched, false, false), true);
            l = M.Ear(l, h);
            if (l >= level) return t + M.EarTick;
        }
        return -1f;
    }

    static float Closest(float[][] shape)
    {
        var all = shape.Concat(new[] { new[] { 0f, 0f } }).ToList(); float best = 999f;
        for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) best = Math.Min(best, (float)Math.Sqrt(Math.Pow(all[i][0] - all[j][0], 2) + Math.Pow(all[i][1] - all[j][1], 2)));
        return best;
    }

    public static int Run()
    {
        True(So01Settings.From(null).Tactics, "on by default");
        True(!So01Settings.From(new Dictionary<string, string> { { So01Settings.KTactics, "0" } }).Tactics, "can be turned off");

        // A comrade goes down.
        True(M.Witness(60f, 0.9f, true, false), "seen in front of him");
        True(!M.Witness(60f, 0.9f, true, true), "too far at night");
        True(!M.Witness(60f, -0.5f, true, false), "behind his back");
        True(M.Witness(4f, -1f, true, false), "right behind him: he hears it");
        True(!M.Witness(4f, 1f, false, false), "never through a wall");

        // Gunners: a squad running past behind him is noticed quickly, one man sneaking isn't.
        float squad = Until(5, 8f, 5f, false, M.EarAlert), walker = Until(1, 5f, 2f, false, M.EarAlert);
        True(squad > 0f && squad <= 1.5f, "a squad running 8 m behind: " + squad + " s");
        True(walker > 1.5f && walker < 5f, "one man walking 5 m behind: " + walker + " s");
        Eq("-1", Until(6, 5f, 2f, true, M.EarLook).ToString(), "a crouched squad 5 m away is silent");
        True(Until(1, 1.5f, 2f, true, M.EarAlert) > 0f, "but not right at his back");
        Eq("-1", Until(6, 3f, 0f, false, M.EarLook).ToString(), "standing still is silent");
        Eq("-1", Until(6, 20f, 7f, false, M.EarLook).ToString(), "far away");
        True(M.Ear(0.5f, 0f) < 0.5f, "he forgets");

        // Attack, hold, fall back.
        Eq("Push", M.Decide(AiMode.Push, 999f, 4, 4, false, 999f, 2f, 999f).ToString(), "nobody shoots: go");
        Eq("Hold", M.Decide(AiMode.Push, 999f, 4, 4, true, 999f, 1f, 999f).ToString(), "even fight under fire: cover first");
        Eq("Push", M.Decide(AiMode.Push, 999f, 4, 4, true, 999f, 1.8f, 999f).ToString(), "strong enough: keep going");
        Eq("Hold", M.Decide(AiMode.Push, 999f, 3, 4, false, 1f, 1.8f, 999f).ToString(), "just lost a man");
        Eq("Push", M.Decide(AiMode.Push, 5f, 4, 4, true, 1f, 1f, 999f).ToString(), "a new attack gets its time");
        Eq("Back", M.Decide(AiMode.Hold, 1f, 2, 4, true, 1f, 0.5f, 999f).ToString(), "beaten: fall back at once");
        Eq("Hold", M.Decide(AiMode.Hold, 1f, 2, 4, true, 1f, 0.5f, 20f).ToString(), "but not again and again");
        Eq("Back,Hold", M.Decide(AiMode.Back, 5f, 2, 4, true, 1f, 0.5f, 5f) + "," + M.Decide(AiMode.Back, 15f, 2, 4, true, 1f, 0.5f, 15f), "then they defend");
        Eq("Push", M.Decide(AiMode.Hold, 9f, 4, 4, false, 999f, 1f, 999f).ToString(), "quiet again: go");
        Eq("Push", M.Decide(AiMode.Hold, 26f, 4, 4, true, 999f, 1f, 999f).ToString(), "no endless standoff");
        Eq("Hold,Push", M.Decide(AiMode.Hold, 26f, 2, 4, false, 999f, 0.5f, 30f) + "," + M.Decide(AiMode.Hold, 46f, 2, 4, false, 999f, 0.5f, 50f), "a beaten squad waits longer");
        Eq("Push", M.Decide(AiMode.Push, 999f, 1, 1, true, 999f, 2f, 999f).ToString(), "a single soldier isn't a beaten squad");
        True(M.Ratio(4, 0, 1f, 6, 1f) < 1f && M.Ratio(4, 0, 1f, 1, 1f) >= 2f && M.Ratio(4, 0, 0.2f, 4, 1f) < M.Ratio(4, 0, 1f, 4, 1f), "strength counts men, wounds and enemies in sight");
        Eq("2", M.Ratio(1, 0, 1f, 0, 1f).ToString(), "they don't know how many you are until they see you");

        // One soldier.
        Eq("|cover|back||", string.Join("|", new[] { M.Soldier(1f, false, false, 99f, 0), M.Soldier(1f, true, false, 99f, 0), M.Soldier(0.3f, true, false, 99f, 0.99), M.Soldier(0.3f, true, true, 99f, 0), M.Soldier(1f, true, false, 3f, 0) }), "calm, in the open, wounded, already in cover, just moved");
        Eq("cover", M.Soldier(0.3f, true, false, 10f, 0), "wounded, already fell back: cover");
        True(M.Spots(true).All(o => Math.Abs(o[0]) <= 90f && o[1] >= 15f), "falling back is never toward the enemy");

        // Search: every step of a line walks over new ground, everyone has his own place.
        for (int n = 3; n <= 6; n++)
        {
            float w = n * M.LineGap;
            for (int i = 1; i <= 5; i++) { var a = M.LineCenter(i - 1, w); var b = M.LineCenter(i, w); double d = Math.Sqrt(Math.Pow(a[0] - b[0], 2) + Math.Pow(a[1] - b[1], 2)); True(d >= 30 && d <= 58, n + " men, leg " + i + ": " + d.ToString("0") + " m"); }
            Eq("0", Enumerable.Range(0, n).Sum(i => M.LineOffset(i, n)).ToString(), "the line is centered");
        }
        True(M.LineCenter(7, 48f)[0] == M.LineCenter(2, 48f)[0], "a long search starts over");
        Eq("0", M.LineCenter(0, 48f)[0].ToString(), "first the place you were last seen");
        True(Enumerable.Range(0, 4).Select(i => M.Spread(i, 4, 1)[0]).Distinct().Count() == 4 && M.Spread(0, 4, 5)[1] > M.Spread(0, 4, 1)[1], "own sectors, farther each step");
        True(!M.UseLine(2, false, 0) && M.UseLine(4, false, 0.5) && !M.UseLine(4, true, 0.5), "lines in the open, sectors between houses");

        // Formations: never two men within 7 m, except the narrow one in streets (7 m behind each other).
        foreach (int n in new[] { 3, 5 }) True(Closest(M.Staggered(n)) >= 7f && Closest(M.Wedge(n)) >= 7f && Closest(M.Narrow(n)) >= 7f, "spacing for " + (n + 1) + " men: " + Closest(M.Staggered(n)) + ", " + Closest(M.Wedge(n)) + ", " + Closest(M.Narrow(n)));

        Console.WriteLine("AiTacticsTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
