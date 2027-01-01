// Low-poly explosions, smoke and fire (FxModel.cs): shapes, paint, limits, how long and how big things get.
using System;
using System.Linq;
using RavenfieldController;

static class FxTests
{
    static int run, failed;
    static void True(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL FxTests " + what); } }
    delegate void Emit(FxSim q, float dt, float t);
    // Runs a recipe and returns the highest point and the widest reach (centers) that thick puffs get to.
    static float[] Play(Emit e, float seconds, out FxSim q)
    {
        q = new FxSim(1500, 3); float top = 0f, wide = 0f; const float dt = .02f;
        for (float t = 0f; t < seconds; t += dt)
        {
            e(q, dt, t); q.Step(dt);
            for (int i = 0; i < q.Count; i++) if (q.P[i].Shape == FxShape.Puff && FxSim.SizeAt(ref q.P[i]) > .1f) { top = Math.Max(top, q.P[i].Y); wide = Math.Max(wide, Math.Abs(q.P[i].X)); }
        }
        return new[] { top, wide };
    }

    public static int Run()
    {
        // Smoke of a damaged vehicle: larger higher up, and larger the worse it is.
        {
            float[] top = new float[2];
            for (int b = 0; b < 2; b++)
            {
                var sm = new FxSim(600, 5); float due = 0f; for (float t = 0f; t < 9f; t += .02f) { FxRecipes.DamageSmoke(sm, 0, 0, 0, 2f, b, .02f, ref due); sm.Step(.02f); }
                float hi = 0f; for (int i = 0; i < sm.Count; i++) hi = Math.Max(hi, sm.P[i].Y);
                float low = 0f, up = 0f; int nl = 0, nu = 0; for (int i = 0; i < sm.Count; i++) { float r = FxSim.SizeAt(ref sm.P[i]), h = sm.P[i].Y / hi; if (h < .25f) { low += r; nl++; } else if (h > .5f && h < .8f) { up += r; nu++; } }
                // The top: over two more seconds a lump's height below the top the column is as wide as a large lump (no point, no loose balls). Until .451 the topmost lump itself had to be large; now lumps thin out while they still climb (test in the game, 1 Jan), so a small one may show on top of a large one.
                float worst = 99f; for (int n = 0; n < 100; n++)
                {
                    FxRecipes.DamageSmoke(sm, 0, 0, 0, 2f, b, .02f, ref due); sm.Step(.02f); float tip = 0f;
                    for (int i = 0; i < sm.Count; i++) { float r = FxSim.SizeAt(ref sm.P[i]); if (r > .05f) tip = Math.Max(tip, sm.P[i].Y + r); }
                    float mid = 1.2f + 1.3f * b, at1 = tip - mid, wide = 0f; for (int i = 0; i < sm.Count; i++) { float r = FxSim.SizeAt(ref sm.P[i]), d = sm.P[i].Y - at1; if (Math.Abs(d) < r) wide = Math.Max(wide, (float)Math.Sqrt(r * r - d * d)); }
                    worst = Math.Min(worst, wide);
                }
                Console.WriteLine("  smoke top: smallest " + worst.ToString("0.00") + " m, middle " + (up / nu).ToString("0.00") + " m"); True(worst > .7f * up / nu, "the top never ends in a point");
                True(up / nu > 1.5f * low / nl, "damage smoke widens as it climbs"); top[b] = up / nu;
            }
            True(top[1] > 1.4f * top[0], "worse damage, larger smoke");
        }
        // Nick, 1 Jan: smoke must not hang in the air. Everywhere in a column it climbs, and its outline changes from moment to moment.
        {
            var sm = new FxSim(900, 5); float due = 0f; for (float t = 0f; t < 14f; t += .02f) { FxRecipes.DamageSmoke(sm, 0, 0, 0, 2f, .5f, .02f, ref due); sm.Step(.02f); }
            float slow = 99f; for (int i = 0; i < sm.Count; i++) if (sm.P[i].Age < .6f * sm.P[i].Life) slow = Math.Min(slow, sm.P[i].Vy); True(slow > 2.4f, "smoke keeps climbing: " + slow);
            slow = 99f; for (int i = 0; i < sm.Count; i++) slow = Math.Min(slow, sm.P[i].Vy); True(slow > .5f, "still climbs while it thins out: " + slow);
            int had = sm.Count; sm.Clear(0, 0, 0, 2f); bool near = false; for (int i = 0; i < sm.Count; i++) near |= sm.P[i].X * sm.P[i].X + sm.P[i].Y * sm.P[i].Y + sm.P[i].Z * sm.P[i].Z < 4f; True(sm.Count < had && sm.Count > had / 2 && !near, "a moved fire leaves nothing at its old place");
            var edge = new float[2][]; for (int k = 0; k < 2; k++) { edge[k] = new float[20]; for (int i = 0; i < sm.Count; i++) { float r = FxSim.SizeAt(ref sm.P[i]); int h = (int)sm.P[i].Y; if (h >= 2 && h < 20) edge[k][h] = Math.Max(edge[k][h], sm.P[i].X + r); } for (float t = 0f; t < .5f; t += .02f) { FxRecipes.DamageSmoke(sm, 0, 0, 0, 2f, .5f, .02f, ref due); sm.Step(.02f); } }
            float moved = 0f; for (int h = 2; h < 20; h++) moved += Math.Abs(edge[0][h] - edge[1][h]) / 18f; Console.WriteLine("  smoke outline moves " + moved.ToString("0.00") + " m in half a second"); True(moved > .2f, "the outline billows");
        }
        // Nick, 1 Jan: a burning vehicle lights up its surroundings at night.
        {
            float lo = 9f, hi = 0f; for (float t = 0f; t < 30f; t += .01f) { float f = FxRecipes.Flicker(t, 3f); lo = Math.Min(lo, f); hi = Math.Max(hi, f); } True(lo > .7f && hi < 1.3f && hi - lo > .25f, "the fire flickers, never goes dark: " + lo + " to " + hi);
            for (float s = 1f; s < 5f; s += .5f) { True(FxRecipes.FirePower(s, true) > 2.5f * FxRecipes.FirePower(s, false), "brighter at night"); True(FxRecipes.FireReach(s + .5f) > FxRecipes.FireReach(s), "larger fire, wider light"); }
            // On flat ground, as the game's point light falls off: brighter than the full moon (.58 * sin 36 = .34) at 5 m, gone by 20 m.
            float r = FxRecipes.FireReach(2.6f), up = 2.6f * .7f + .8f; float[] on = new float[2]; for (int i = 0; i < 2; i++) { float d = new[] { 5f, 20f }[i], far2 = d * d + up * up; on[i] = FxRecipes.FirePower(2.6f, true) * up / (float)Math.Sqrt(far2) / (1f + 25f * far2 / (r * r)); } Console.WriteLine("  firelight on the ground at 5 and 20 m: " + on[0].ToString("0.00") + ", " + on[1].ToString("0.00")); True(on[0] > .5f && on[1] < .1f, "a pool of light around the fire");
        }
        // Nick, 1 Jan: light grey for minor damage, darker with the damage, lighter as it drifts off, an engine fire near the end.
        {
            var lo = new float[4]; var hi = new float[4]; float before = 9f; bool darker = true, lighter = true;
            for (float b = 0f; b <= 1.001f; b += .1f)
            {
                FxPaint.At(Ramp.Fume, FxRecipes.SmokeTone(b), .5f, .5f, lo); FxPaint.At(Ramp.Fume, 1f - .1f * b, .5f, .5f, hi); darker &= lo[0] < before; before = lo[0]; lighter &= hi[0] > lo[0] + .12f && hi[0] > .6f;
            }
            True(darker, "more damage, darker smoke"); True(lighter, "smoke gets lighter as it thins out"); True(before < .15f, "black at the end");
            FxPaint.At(Ramp.Fume, FxRecipes.SmokeTone(0f), .5f, .5f, lo); True(lo[0] > .5f, "light grey at first: " + lo[0]);
            True(FxRecipes.EngineFire(.5f) == 0f && FxRecipes.EngineFire(.7f) > .3f && FxRecipes.EngineFire(1f) == 1f, "engine fire only when nearly destroyed");
        }
        for (int k = 1; k <= 4; k++)
        {
            var m = FxMesh.Lump(k);
            True(m.Faces == 80, "80 faces"); True(m.V.All(v => v.Length > .75f && v.Length < 1.25f), "about 1 m radius");
            bool outward = true;
            for (int i = 0; i < m.V.Length; i += 3) if (V3.Dot(V3.Cross(m.V[i + 1] - m.V[i], m.V[i + 2] - m.V[i]), m.V[i]) <= 0f) outward = false;
            True(outward, "faces look outwards"); True(m.Down.Any(d => d > .9f) && m.Down.Any(d => d < .1f), "tops and undersides");
        }
        // Paint: every tile is a real color; smoke over a fire is dark on top and still glows underneath.
        var c = new float[4]; bool ok = true;
        foreach (Ramp r in Enum.GetValues(typeof(Ramp))) for (int s = 0; s <= 32; s++) { FxPaint.At(r, s / 32f, 1f, .5f, c); ok &= c.All(v => v >= 0f && v <= 1f); }
        True(ok, "colors in range"); True(Enum.GetValues(typeof(Ramp)).Length == FxPaint.Ramps, "one row per ramp");
        FxPaint.At(Ramp.Soot, .15f, .5f, 1f, c); float under = c[3]; FxPaint.At(Ramp.Soot, .15f, .5f, 0f, c); True(under > c[3] + .15f, "glows from below");
        FxPaint.At(Ramp.Blast, 1f, .5f, 1f, c); True(c[3] == 0f, "ends as plain smoke");
        True(FxPaint.Tile(Ramp.Exhaust, 1f) == FxPaint.Steps * FxPaint.Ramps - 1 && FxPaint.Tile(Ramp.Blast, 0f) == 0 && FxPaint.Tile(Ramp.Flame, -1f) == 32, "tiles stay in their row");
        // Sizes.
        True(FxRecipes.BlastSize(0f) == 1.1f && FxRecipes.BlastSize(500f) == 14f && FxRecipes.BlastSize(12f) > FxRecipes.BlastSize(6f), "blast size limits");
        FxSim q;
        foreach (BlastKind kind in Enum.GetValues(typeof(BlastKind))) foreach (float s in new[] { 1.2f, 3f, 5f, 14f })
        {
            if (kind == BlastKind.Missile && s < 5f) continue;      // never that small (SizeFor)
            bool cloud = FxRecipes.KindFor(kind, s) == BlastKind.Big;
            var g = Play((x, dt, t) => { if (t == 0f) FxRecipes.Blast(x, kind, 0, 0, 0, 0, 1, 0, s, true, false, false); }, 16f, out q);
            True(q.Count == 0, kind + " of " + s + " m is gone after 16 s"); True(g[0] > s * 1.1f && g[0] < s * 5.5f, kind + " height " + s + ": " + g[0]); True(g[1] < s * 5.5f, kind + " stays near " + s + ": " + g[1]);
            if (cloud) True(g[0] > s * 2.6f, "mushroom stands tall " + s + ": " + g[0]);
            FxSim now; Play((x, dt, t) => { if (t == 0f) FxRecipes.Blast(x, kind, 0, 0, 0, 0, 1, 0, s, true, false, false); }, 1f, out now); True(now.Count < 460, kind + " puffs " + now.Count);
        }
        // Nick, 1 Jan: missile and rocket explosions looked the same. The game's numbers for a helicopter: missile 5 m, rocket 8 m.
        True(FxRecipes.WeaponKind("TargetSeekingMissile", "Missile Weapon", 5f) == BlastKind.Missile && FxRecipes.WeaponKind("Rocket", "Rocket Weapon", 8f) == BlastKind.Rocket, "missile and rocket told apart");
        True(FxRecipes.WeaponKind("WireGuidedMissile", "TOW", 6f) == BlastKind.Missile && FxRecipes.WeaponKind("Rocket", "Hellfire", 6f) == BlastKind.Missile && FxRecipes.WeaponKind("TargetSeekingMissile", "Micro missile", 1.5f) == BlastKind.Rocket, "other missiles");
        True(FxRecipes.WeaponKind("GrenadeProjectile", "Frag(Clone)", 12f) == BlastKind.Frag && FxRecipes.WeaponKind("RemoteDetonatedProjectile", "C4", 16f) == BlastKind.Charge && FxRecipes.WeaponKind("", "Tank cannon", 9f) == BlastKind.Shell && FxRecipes.WeaponKind("TargetSeekingMissile", "Tomahawk", 30f) == BlastKind.Big, "the rest");
        True(FxRecipes.WeaponKind("", "Bomb Weapon", 17f) == BlastKind.Big && FxRecipes.SizeFor(BlastKind.Big, 17f) > FxRecipes.SizeFor(BlastKind.Missile, 17f) && FxRecipes.WeaponKind("", "Cluster bomb", 5f) == BlastKind.Shell && FxRecipes.WeaponKind("", "Artillery", 14f) == BlastKind.Shell, "a bomb is larger than a missile");
        True(FxRecipes.KindFor(BlastKind.Shell, FxRecipes.Carpet) == BlastKind.Shell && FxRecipes.InCarpet(.1f, 6f) && !FxRecipes.InCarpet(.1f, 60f) && !FxRecipes.InCarpet(2f, 6f) && !FxRecipes.InCarpet(-5f, 0f), "a carpet of bombs is not a row of mushrooms");
        True(FxRecipes.SizeFor(BlastKind.Missile, 5f) > 1.9f * FxRecipes.SizeFor(BlastKind.Rocket, 8f), "a missile is about twice a rocket"); True(FxRecipes.KindFor(BlastKind.Missile, 7f) == BlastKind.Missile, "a missile keeps its own look"); True(FxRecipes.KindFor(BlastKind.Missile, 9f) == BlastKind.Big, "unless it is a cruise missile");
        True(FxRecipes.KindFor(BlastKind.Shell, 14f) == BlastKind.Big && FxRecipes.KindFor(BlastKind.Fuel, 14f) == BlastKind.Fuel && FxRecipes.KindFor(BlastKind.Frag, 3f) == BlastKind.Frag, "only large blasts become mushrooms");
        foreach (var m in new[] { FxMesh.Streak(), FxMesh.Ring(), FxMesh.Spike() }) True(m.V.All(v => v.Length < 1.05f) && m.Down.Length == m.Faces, "streak and ring meshes");
        q = new FxSim(50, 1); q.Add(new Puff { Shape = FxShape.Shard, Y = 2f, Fall = 1f, Life = 5f, Size = .1f, Hold = 1f, Lands = true, Floor = .5f }); for (int i = 0; i < 100; i++) q.Step(.02f); True(q.P[0].Y == .5f, "pieces stay where they fall");
        var sig = Play((x, dt, t) => { FxRecipes.Signal(x, Ramp.Orange, 0, 0, 0, 1f, dt, ref carry); }, 25f, out q);
        True(sig[0] > 85f && sig[0] < 120f, "signal column height " + sig[0]); True(sig[1] < 14f, "signal column stays narrow, wind included: " + sig[1]); True(q.Count < 210, "signal puffs " + q.Count);
        carry = 0f; var bank = Play((x, dt, t) => FxRecipes.Screen(x, Ramp.White, 0, 0, 0, 6f, dt, t, ref carry), 15f, out q);
        True(bank[1] > 3.5f && bank[1] < 8f, "smoke bank reach " + bank[1]); True(q.Count < 110, "bank puffs " + q.Count);
        // It hides a standing soldier's surroundings soon: after 1.5 s something thick covers most of a 9 m wide, 3 m high view.
        carry = 0f; Play((x, dt, t) => FxRecipes.Screen(x, Ramp.White, 0, 0, 0, 6f, dt, t, ref carry), 1.5f, out q);
        int hid = 0, all = 0; for (float vx = -4.5f; vx <= 4.5f; vx += .5f) for (float vy = .5f; vy <= 3f; vy += .5f) { all++; for (int i = 0; i < q.Count; i++) { float rr = FxSim.SizeAt(ref q.P[i]) * .9f; if ((q.P[i].X - vx) * (q.P[i].X - vx) + (q.P[i].Y - vy) * (q.P[i].Y - vy) < rr * rr) { hid++; break; } } }
        True(hid > all * .9f, "smoke bank hides after 1.5 s: " + hid + " of " + all);
        // Never more than fits, never a broken number; a full list still takes new explosions.
        q = new FxSim(400, 1); float a1 = 0f, a2 = 0f;
        for (int i = 0; i < 600; i++) { if (i % 10 == 0) FxRecipes.Blast(q, BlastKind.Shell, i, 0, 0, 0, 1, 0, 4f, true, false, false); FxRecipes.Flames(q, 0, 0, 0, 3f, .02f, ref a1); FxRecipes.FireSmoke(q, 0, 0, 0, 3f, .02f, ref a2); q.Step(.02f); }
        True(q.Count <= 400, "limit"); True(q.P.Take(q.Count).All(p => !float.IsNaN(p.X + p.Y + p.Z + p.Size)), "numbers"); True(q.P.Take(q.Count).Any(p => p.X > 500f), "new ones still show when it is full");
        Console.WriteLine("FxTests: " + (run - failed) + "/" + run);
        return failed;
    }
    static float carry;
}
