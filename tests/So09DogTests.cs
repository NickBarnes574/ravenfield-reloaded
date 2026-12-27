// SO-09 attack dogs: trigger, scent, senses, the generated body, its poses and its sounds (So09DogModel.cs, So09DogMesh.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.So09DogModel;

static class So09DogTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static void True(bool c, string what) { Eq("True", c.ToString(), what); }

    static V3 Rot(float x, float y, float z, V3 v)          // Unity's Euler: z, then x, then y
    {
        double d = Math.PI / 180, a = z * d, X = v.X * Math.Cos(a) - v.Y * Math.Sin(a), Y = v.X * Math.Sin(a) + v.Y * Math.Cos(a), Z = v.Z;
        a = x * d; double Y2 = Y * Math.Cos(a) - Z * Math.Sin(a), Z2 = Y * Math.Sin(a) + Z * Math.Cos(a);
        a = y * d; return new V3((float)(X * Math.Cos(a) + Z2 * Math.Sin(a)), (float)Y2, (float)(-X * Math.Sin(a) + Z2 * Math.Cos(a)));
    }
    static V3 World(DogPose p, int b, V3 v)
    {
        while (b >= 0) { v = Rot(p.X[b], p.Y[b], p.Z[b] + (b == 0 ? p.Lean : 0f), v); int u = DogRig.Parent[b]; v = v + DogRig.At[b] - (u < 0 ? new V3(0, -p.Height, 0) : DogRig.At[u]); b = u; }
        return v;
    }
    static V3 Vertex(DogMesh m, DogPose p, int i)
    {
        return World(p, m.B0[i], m.V[i] - DogRig.At[m.B0[i]]) * m.W0[i] + World(p, m.B1[i], m.V[i] - DogRig.At[m.B1[i]]) * (1f - m.W0[i]);
    }

    public static int Run()
    {
        // ---------- setting ----------
        True(So01Settings.From(null).Dogs, "on by default");
        True(!So01Settings.From(new Dictionary<string, string> { { So01Settings.KDogs, "0" } }).Dogs, "key off");

        // ---------- the trigger ----------
        Func<float, float, string> p = (contact, unseen) => M.Problem(true, 1, 0, false, contact, unseen, 9999f, false, false);
        True(p(20f, 60f) == null, "seen for a while, then lost: may come");
        True(p(3f, 60f) != null, "a glimpse is not enough"); True(p(20f, 5f) != null, "they still see you"); True(p(20f, 900f) != null, "never seen or long ago");
        True(M.Problem(true, 1, 1, false, 20f, 60f, 9999f, false, false) != null, "one a mission on Standard"); True(M.Problem(true, 2, 1, false, 20f, 60f, 9999f, false, false) == null, "a second on Heavy");
        True(M.Problem(true, 2, 1, false, 20f, 60f, 60f, false, false) != null, "not two in a row"); True(M.Problem(true, 1, 0, false, 20f, 60f, 9999f, true, false) != null, "not during the extraction");
        True(M.Problem(true, 1, 0, false, 20f, 60f, 9999f, false, true) != null, "one roll each time they lose you"); True(M.Problem(false, 1, 0, false, 20f, 60f, 9999f, false, false) != null, "off");
        for (int d = 0; d < 3; d++) { True(M.ChanceNow(d, 0) < 0.7f, "not every time, density " + d); True(M.ChanceNow(d, 4) == 1f, "but it comes in the end"); }

        // ---------- handlers on duty from the start ----------
        var none = So11ThreatModel.Apply(So01Settings.From(null), new List<MainThreat> { MainThreat.Drones });
        True(!none.Dogs && none.DogWatch, "on duty even when dogs are no main threat of the mission");
        True(!So01Settings.From(new Dictionary<string, string> { { So01Settings.KDogs, "0" } }).DogWatch, "one switch for both");
        var luck = new Random(5);
        for (int d = 0; d < 3; d++)
        {
            int with = 0, most = 0; for (int i = 0; i < 2000; i++) { int c = M.WatchDogs(d, false, luck.NextDouble); if (c > 0) with++; most = Math.Max(most, c); }
            True(with >= 1500, "most missions have one, difficulty " + d + " (" + with + " of 2000)"); Eq((d + 1).ToString(), most.ToString(), "at most, difficulty " + d);
        }
        Eq("1", M.WatchDogs(2, true, () => 0.0).ToString(), "one on a tiny map"); Eq("0", M.WatchDogs(0, false, () => 0.99).ToString(), "sometimes none");
        True(M.WatchNotices(18f, true, false) && !M.WatchNotices(18f, true, true) && M.WatchNotices(9f, true, true) && !M.WatchNotices(9f, false, false) && M.WatchNotices(4f, false, false) && !M.WatchNotices(4f, false, true), "a calm dog's senses, standing and prone");
        True(M.WatchSight < M.SightRange && M.WatchSense < M.SenseRange, "less than a hunting dog's");
        True(M.WatchNeed(1f) >= 1f && M.WatchNeed(20f) > M.WatchNeed(8f) && M.WatchNeed(500f) <= 4.01f, "it growls before it is sure, longer when you are far");

        // ---------- scent ----------
        var s = new ScentTrail(); ScentTrail.Mark m;
        True(!s.Freshest(0, 0, 0, 0, -999f, out m), "nothing to smell");
        for (int i = 0; i <= 25; i++) s.Walk(i * 4f, 0f, 0f, i);                   // 100 m straight ahead
        float x = 0f, at = -999f; int steps = 0;
        while (s.Freshest(x, 0, 0, 30f, at, out m) && steps++ < 50) { True(m.At > at, "always fresher"); True(Math.Abs(m.X - x) <= M.Nose, "within reach of the nose"); x = m.X; at = m.At; }
        Eq("100", x.ToString("0"), "the trail leads to where they went"); True(steps < 15, "without stopping at every step");
        True(!s.Freshest(100f, 0, 40f, 30f, -999f, out m), "40 m beside the trail there is nothing");
        True(!s.Freshest(100f, 0, 0, 30f + M.ScentLife, -999f, out m), "it fades");
        int n = s.Count; s.Walk(100.5f, 0f, 0f, 40f); Eq(n.ToString(), s.Count.ToString(), "standing still adds no marks"); s.Freshest(100f, 0, 0, 41f, -999f, out m); Eq("40", m.At.ToString("0"), "but stays fresh");
        s.Walk(100f, 0f, 30f, 60f); s.Freshest(100f, 0, 0, 61f, 40f, out m); True(m.At <= 40f, "a gap wider than the nose (water, a ride) ends the trail");
        s.Walk(0f, 0f, 0f, M.ScentLife * 3f); Eq("1", s.Count.ToString(), "old marks are thrown away");

        // ---------- senses, waiting, biting ----------
        True(M.Notices(30f, true) && !M.Notices(30f, false) && M.Notices(6f, false) && !M.Notices(60f, true), "senses");
        True(M.Waits(false, 17f) && M.Waits(true, 12f) && !M.Waits(true, 8f) && !M.Waits(false, 12f), "waits for the handler");
        True(M.OutOfReach(true, false, 1f, 0f, 0f) && M.OutOfReach(false, true, 1f, 0f, 0f) && M.OutOfReach(false, false, 2f, 3f, 0f) && M.OutOfReach(false, false, 9f, 0f, 6f) && !M.OutOfReach(false, false, 1f, 0.4f, 0f), "out of reach");
        True(Math.Ceiling(100f / M.BiteDamage) >= 5, "nobody dies of one or two bites"); True(M.BiteWind >= 0.3f && M.AlertSeconds >= 1f, "there is time to react");
        True(M.SquadHit(10f, true) > M.SquadHit(35f, true) && M.SquadHit(41f, true) == 0f && M.SquadHit(20f, false) < M.SquadHit(20f, true), "squad fire");
        True(M.Rammed(1f) == 0f && M.Rammed(10f) > M.Health, "a car kills it, a parked one doesn't");

        // ---------- the body ----------
        True(DogRig.Parent.Length == DogRig.Count && DogRig.At.Length == DogRig.Count, "rig size");
        for (int i = 1; i < DogRig.Count; i++) True(DogRig.Parent[i] >= 0 && DogRig.Parent[i] < i, "parents come first");
        foreach (int team in new[] { 0, 1 })
        {
            var g = DogMesh.Build(team);
            True(g.T.Count / 3 > 500 && g.T.Count / 3 < 2500, "triangles " + g.T.Count / 3);
            True(g.V.Count == g.N.Count && g.V.Count == g.Paint.Count && g.V.Count == g.B0.Count && g.V.Count == g.B1.Count && g.V.Count == g.W0.Count, "lists match");
            True(g.B0.Concat(g.B1).All(b => b >= 0 && b < DogRig.Count) && g.W0.All(w => w >= 0f && w <= 1f), "bones and weights");
            True(g.V.Min(v => v.Y) > -0.02f && g.V.Min(v => v.Y) < 0.02f && g.V.Max(v => v.Y) < 1.15f && g.V.Max(v => Math.Abs(v.X)) < 0.2f, "stands on the ground, the size of a dog");
            True(g.Paint.Contains(team == 1 ? DogPaint.TeamRed : DogPaint.TeamBlue) && !g.Paint.Contains(team == 1 ? DogPaint.TeamBlue : DogPaint.TeamRed), "its own team's stripe");
            double vol = 0; for (int i = 0; i < g.T.Count; i += 3) vol += V3.Dot(g.V[g.T[i]], V3.Cross(g.V[g.T[i + 1]], g.V[g.T[i + 2]])) / 6.0;
            True(vol > 0.02, "faces point outward (" + vol + ")");
        }

        // ---------- poses ----------
        var mesh = DogMesh.Build(0); var pose = new DogPose();
        foreach (DogMove move in Enum.GetValues(typeof(DogMove)))
            for (int i = 0; i < 24; i++)
            {
                float k = i / 24f; DogAnim.Pose(move, k, k * 7f, k, pose);
                True(pose.X.Concat(pose.Y).Concat(pose.Z).All(a => !float.IsNaN(a) && Math.Abs(a) < 200f), move + " angles at " + k);
                float low = Enumerable.Range(0, mesh.V.Count / 3).Min(j => Vertex(mesh, pose, j * 3).Y);
                if (move != DogMove.Bite) True(low > -0.09f && low < 0.16f, move + " at " + k.ToString("0.00") + ": lowest point " + low.ToString("0.000"));
            }
        // A foot on the ground stays where it is while the dog walks over it.
        foreach (var move in new[] { DogMove.Walk, DogMove.Trot })
        {
            float lo = 9f, hi = -9f; int count = 0;
            for (int i = 0; i < 40; i++)
            {
                float c = i / 40f; DogAnim.Pose(move, c, 0f, 0f, pose); var f = World(pose, DogRig.HindL + 3, new V3());
                if (c > 0.05f && c < 0.42f) { float z = f.Z + c * DogAnim.Stride(move); lo = Math.Min(lo, z); hi = Math.Max(hi, z); count++; }
            }
            True(count > 5 && hi - lo < 0.08f, move + ": the hind foot slides " + (hi - lo).ToString("0.000") + " m");
        }
        True(DogAnim.Gait(0f) == DogMove.Stand && DogAnim.Gait(1f) == DogMove.Walk && DogAnim.Gait(3.4f) == DogMove.Trot && DogAnim.Gait(8.5f) == DogMove.Run, "gaits");
        DogPose a1 = new DogPose(), b1 = new DogPose(); a1.X[2] = 10f; b1.X[2] = 30f; b1.Lean = 80f; DogPose.Blend(a1, b1, 0.5f, a1); True(a1.X[2] == 20f && a1.Lean == 40f, "blend, also into itself");

        // ---------- sounds ----------
        foreach (M.Sound v in Enum.GetValues(typeof(M.Sound)))
        {
            var d = M.Voice(v, 11);
            True(d.All(q => !float.IsNaN(q) && Math.Abs(q) <= 0.91f) && d.Max(q => Math.Abs(q)) > 0.85f, v + " is loud enough and never clips");
            True(Math.Abs(d[0]) < 0.1f && Math.Abs(d[d.Length - 1]) < 0.1f, v + " starts and ends without a click");
        }

        Console.WriteLine("So09DogTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
