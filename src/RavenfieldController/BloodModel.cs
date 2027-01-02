// Blood in Reloaded's low-poly look (Nick, 2 Jan 2027: "redo the blood instead of using the vanilla blood effects. Blood should be
// red on both sides"). Pure (no Unity): shapes, colors and movement; Blood.cs hooks it to the game. tests/BloodTests.cs, and
// tools/blood_preview renders these same numbers in Blender. The look and its references: docs/BLOOD_LOOK.md.
//
//   - Spray: a short burst the way the bullet flies, a little back towards the shooter. Small solid lumps and needles, gone in half a second.
//   - Drops fly in an arc. Where each one lands is worked out the moment it leaves, so a drop costs nothing while it flies.
//   - Stains: flat ragged splashes with small islands around them, laid onto the ground corner by corner. Solid paint, no transparency.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // The game's setting "Blood", in its own order.
    internal enum BloodAmount { Full, Reduced, StainsOnly, HitsOnly, None }

    internal enum BloodMark { Splash, Spot, Pool }

    // A splash on a flat sheet: across = X, the way the blood flew = Y, main part about 1 wide to each side.
    internal sealed class BloodShape
    {
        public const int MaxFaces = 40;
        public float[] X, Y; public int[] Hub;      // points; Hub = the middle of the island a point belongs to (itself for a middle)
        public int[] Tris; public float[] Tone;
        public int Faces { get { return Tris.Length / 3; } }

        // Splash: torn, with islands. Spot: one drop, a small one beside it. Pool: a smooth, closed outline.
        public static BloodShape Make(int seed, BloodMark kind)
        {
            var r = new Random(seed * 6151 + 11); var x = new List<float>(); var y = new List<float>(); var hub = new List<int>(); var t = new List<int>();
            float turn = (float)r.NextDouble() * 6.28f;
            Island(r, x, y, hub, t, 0f, 0f, kind == BloodMark.Spot ? 7 : kind == BloodMark.Pool ? 12 : 16, 0f, kind, turn);
            int more = kind == BloodMark.Pool ? 0 : kind == BloodMark.Spot ? 1 + r.Next(2) : 5 + r.Next(2);
            for (int i = 0; i < more; i++)
            {
                // most of them ahead of the splash: it was flying
                float a = (float)(r.NextDouble() * 2 - 1) * (i % 3 == 2 ? 3.1f : 1.0f), d = 1.02f + .75f * (float)r.NextDouble() * (i % 3 == 2 ? .4f : 1f), s = (kind == BloodMark.Spot ? .16f : .07f) + .11f * (float)r.NextDouble();
                Island(r, x, y, hub, t, (float)Math.Sin(a) * d, (float)Math.Cos(a) * d, 4, s, kind, a);
            }
            var b = new BloodShape { X = x.ToArray(), Y = y.ToArray(), Hub = hub.ToArray(), Tris = t.ToArray(), Tone = new float[t.Count / 3] };
            for (int i = 0; i < b.Tone.Length; i++) b.Tone[i] = (float)r.NextDouble();
            return b;
        }
        static void Island(Random r, List<float> x, List<float> y, List<int> hub, List<int> t, float cx, float cy, int n, float size, BloodMark kind, float turn)
        {
            int c = x.Count; bool finger = false; x.Add(cx); y.Add(cy); hub.Add(c);
            for (int i = 0; i < n; i++)
            {
                float a = turn + (i + (float)(r.NextDouble() - .5) * .5f) * 6.2832f / n, d, px, py;
                if (size > 0f) { px = (float)Math.Cos(i * 1.5708f) * size * .75f; py = (float)Math.Sin(i * 1.5708f) * size * 1.5f; float s = (float)Math.Sin(turn), k = (float)Math.Cos(turn); x.Add(cx + px * k + py * s); y.Add(cy - px * s + py * k); }      // a small kite that points away from the splash
                else
                {
                    // a splash runs out into a few fingers, never two side by side and never evenly: an even one looks like a star
                    finger = kind == BloodMark.Splash && !finger && r.NextDouble() < .42;
                    d = finger ? .86f + .30f * (float)r.NextDouble() : kind == BloodMark.Splash ? .48f + .20f * (float)r.NextDouble() : .78f + .22f * (float)r.NextDouble();
                    x.Add((float)Math.Sin(a) * d); y.Add((float)Math.Cos(a) * d);
                }
                hub.Add(c); t.Add(c); t.Add(c + 1 + i); t.Add(c + 1 + (i + 1) % n);
            }
        }
    }

    internal static class BloodModel
    {
        // What is solid there: true = hit within `length` along the unit vector `way`.
        public delegate bool Probe(V3 from, V3 way, float length, out V3 at, out V3 normal);

        const float Gravity = 9.81f;
        public const float Near = 120f, Far = 300f;       // m: all of it, then one lump and one stain, then nothing
        public const float InFace = .75f;                 // m: closer to your own eyes no spray, it would fill the picture
        public static int Shown(BloodAmount a, int drops) { return a == BloodAmount.Full || a == BloodAmount.Reduced ? Math.Min(drops, 8) : 0; }
        public static bool Pools(BloodAmount a) { return a == BloodAmount.Full || a == BloodAmount.Reduced || a == BloodAmount.StainsOnly; }

        // strength: about .5 for a pistol round, 1 for a rifle round, 1.6 for the largest.
        public static float Strength(int drops) { return Math.Max(.5f, Math.Min(1.6f, .4f + drops * .15f)); }

        static V3 Cone(FxSim q, V3 dir, float wide) { return (dir + new V3(q.R(-1f, 1f), q.R(-1f, 1f), q.R(-1f, 1f)) * wide).Unit; }

        public static void Spray(FxSim q, Ramp ramp, V3 at, V3 dir, float s, bool far)
        {
            float size = (float)Math.Sqrt(s);
            if (far) { q.Add(Lump(q, ramp, at, dir * 1.5f, .2f * size, .3f)); return; }
            // the instant of the hit, then a torn cloud that runs out ahead and sinks: many small pieces, few lumps, or it looks like red balls
            q.Add(Lump(q, ramp, at, dir * .6f, .085f * size, .12f));
            int n = (int)Math.Round(4 + 3 * s);
            for (int i = 0; i < n; i++) q.Add(Lump(q, ramp, at + dir * (.05f * i * size), Cone(q, dir, .30f) * (q.R(1.2f, 3.6f) * size), q.R(.026f, .050f) * size, q.R(.2f, .36f)));
            n = (int)Math.Round(12 + 10 * s);
            for (int i = 0; i < n; i++)
            {
                float k = (i + .5f) / n; var p = Lump(q, ramp, at, Cone(q, dir, .40f) * ((1.8f + 7f * k) * size), q.R(.028f, .060f) * size * (1.3f - .6f * k), q.R(.28f, .5f));      // the ones in front are fast and small
                p.Shape = FxShape.Shard; p.Spin = q.R(-500, 500); p.Drag = 5f; q.Add(p);
            }
            for (int i = 0; i < 2; i++) q.Add(Lump(q, ramp, at - dir * .08f, Cone(q, dir * -1f, .5f) * q.R(1f, 2.2f), q.R(.025f, .04f) * size, q.R(.18f, .3f)));
            n = (int)Math.Round(4 + 4 * s);
            for (int i = 0; i < n; i++)
            {
                bool back = i % 5 == 4; var v = Cone(q, back ? dir * -1f : dir, back ? .6f : .42f) * (q.R(3.5f, 8f) * size * (back ? .5f : 1f));
                var p = new Puff { X = at.X, Y = at.Y, Z = at.Z, Vx = v.X, Vy = v.Y + .6f, Vz = v.Z, Drag = 1.2f, Fall = 1f, Size = q.R(.12f, .26f) * size, Grow = .05f, Hold = .5f, Life = q.R(.2f, .38f), Step0 = 0f, Step1 = .4f, StepTime = .3f, Ramp = ramp, Shape = FxShape.Streak };
                FxSim.Aim(ref p); q.Add(p);
            }
        }
        static Puff Lump(FxSim q, Ramp ramp, V3 at, V3 v, float size, float life)
        {
            return new Puff { X = at.X, Y = at.Y, Z = at.Z, Vx = v.X, Vy = v.Y, Vz = v.Z, Drag = 6f, Rise = -.9f, Wind = .3f, Size = size, Grow = .09f, Hold = .25f, Life = life, Step0 = q.R(0f, .25f), Step1 = .6f, StepTime = life,
                Turn = q.R(0, 360), Tilt = q.R(-90, 90), Spin = q.R(-90, 90), Ramp = ramp, Shape = FxShape.Puff };
        }

        // How a drop leaves: mostly ahead, some up, some just falling.
        public static V3 Throw(FxSim q, V3 dir, float s)
        {
            float v = q.R(.3f, 3.6f) * (float)Math.Sqrt(s);
            return Cone(q, dir, .45f) * v + new V3(q.R(-.5f, .5f), q.R(-.2f, 1.7f), q.R(-.5f, .5f));
        }

        public static bool Land(V3 from, V3 v, Probe solid, out V3 at, out V3 normal, out float time, out V3 speed)
        {
            const float dt = .09f; time = 0f; speed = v; at = from; normal = new V3(0, 1f, 0);
            for (int i = 0; i < 14; i++)
            {
                var step = speed * dt + new V3(0, -.5f * Gravity * dt * dt, 0); float len = step.Length; V3 hit, n;
                if (len > 1e-4f && solid(at, step * (1f / len), len, out hit, out n)) { time += dt * (hit - at).Length / len; at = hit; normal = n; return true; }
                at = at + step; speed.Y -= Gravity * dt; time += dt;
            }
            return false;
        }
        public static void Drop(FxSim q, Ramp ramp, V3 from, V3 v, float time)
        {
            if (time < .04f) return;
            q.Add(new Puff { X = from.X, Y = from.Y, Z = from.Z, Vx = v.X, Vy = v.Y, Vz = v.Z, Fall = 1f, Size = q.R(.018f, .034f), Hold = .98f, Life = time, Step1 = .5f, Turn = q.R(0, 360), Tilt = q.R(-90, 90), Ramp = ramp, Shape = FxShape.Puff });
        }

        // How large the mark of one drop is, half its width in metres. The first of a hit is the splash, the others are spots around it.
        public static float SpotSize(FxSim q, int index, float s) { return index == 0 ? q.R(.20f, .30f) * (float)Math.Sqrt(s) : q.R(.05f, .12f); }
        public static float PoolSize(FxSim q) { return q.R(.42f, .62f); }
        public const float PoolTime = 9f, PoolFrom = 1.2f, PoolLatest = 4.5f;
        public static float PoolShare(float age) { float k = Math.Max(0f, Math.Min(1f, age / PoolTime)); return 1f - (1f - k) * (1f - k); }

        // Blood that flew flat leaves a long mark, blood that fell a round one.
        public static float Stretch(V3 normal, V3 speed, out V3 along)
        {
            var flat = speed - normal * V3.Dot(speed, normal); float f = flat.Length, into = Math.Max(.1f, Math.Abs(V3.Dot(speed, normal)));
            if (f < .05f) { flat = V3.Cross(normal, Math.Abs(normal.Y) > .9f ? new V3(1f, 0, 0) : new V3(0, 1f, 0)); along = flat.Unit; return 1f; }
            along = flat * (1f / f); return Math.Min(1.9f, 1f + .6f * f / into);
        }

        public const float Above = .015f;      // m over the ground: the smallest that does not flicker
        // Lays a splash onto what is there. Every corner looks for the ground itself; where there is none (the edge of a wall) the stain
        // ends. Returns false when nothing of it holds.
        // layer: marks lie on top of each other, each a hair higher, or they flicker through one another.
        public const int Layers = 12; const float Layer = .0012f;
        public static bool Lay(BloodShape b, V3 c, V3 n, V3 along, float size, float stretch, Probe solid, V3[] into, int layer)
        {
            var side = V3.Cross(n, along).Unit; float deep = .12f + size * .5f, above = Above + Layer * (layer % Layers); bool any = false;
            for (int i = 0; i < b.X.Length; i++)
            {
                int hub = b.Hub[i]; var mid = into[hub];
                if (i != hub && float.IsNaN(mid.X)) { into[i] = mid; continue; }
                var want = c + side * (b.X[i] * size) + along * (b.Y[i] * size * stretch); V3 at, m; into[i] = new V3(float.NaN, 0, 0);
                if (i != hub && hub != 0) { into[i] = mid + (want - (c + side * (b.X[hub] * size) + along * (b.Y[hub] * size * stretch))); continue; }      // small islands: one look is enough
                for (int k = 0; k < 2 && float.IsNaN(into[i].X); k++)
                {
                    if (k == 1) { if (i == hub) break; want = (want + c) * .5f; }
                    if (solid(want + n * deep, n * -1f, deep * 2f, out at, out m) && V3.Dot(m, n) > .5f) into[i] = at + m * above;
                }
                if (float.IsNaN(into[i].X)) { if (i == hub) { if (i == 0) return false; } else into[i] = mid; }
                any = true;
            }
            return any;
        }
    }
}
