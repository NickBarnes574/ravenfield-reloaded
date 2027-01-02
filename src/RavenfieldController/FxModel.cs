// Low-poly explosions, smoke and fire (Nick, 29 Dec 2026): the look of the loading pictures and the intro video, solid
// faceted lumps instead of soft transparent sprites. Pure (no Unity): shapes, colors and movement; LowPolyFx.cs draws
// it. tests/FxTests.cs, and tools/fx_preview renders these same numbers in Blender.
//
//   - Everything is a "puff": a lump of about 80 flat faces with a place, a size, a turn and a paint. Puffs are solid,
//     so they never fade: they grow fast and shrink away at the end.
//   - Paint is a tile in one small picture: a color row (Ramp) and a step along it. Inside a tile, across = small
//     differences between faces, up = how far the face looks down. That last one is what makes smoke glow from below
//     while its top is already dark, without a lamp per cloud.
//   - Metres, seconds, y up.
// In-world effect colors, not UI: the design tokens hold none of these.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum Ramp { Blast, Flame, Soot, Grey, White, Dust, Yellow, Green, Purple, Orange, Red, Blue, Flash, Ember, Debris, Fume, Exhaust, Blood }
    internal enum FxShape { Puff, Shard, Streak, Ring, Spike }
    // What went off (Nick, 29 Dec: every explosion its own character). Big = a mushroom cloud, Flash = a stun grenade.
    internal enum BlastKind { Shell, Frag, Rocket, Charge, Fuel, Big, Missile, Flash }

    internal static class FxPaint
    {
        public const int Steps = 32, Ramps = 18, Cell = 8, Width = Steps * Cell, Height = Ramps * Cell;

        // Ramp keys: at, r, g, b, glow 0..1 (glow = shines by itself instead of taking light).
        static readonly float[][][] keys =
        {
            /* Blast   */ new[] { K(0f, 1f, .93f, .66f, 1f), K(.10f, 1f, .78f, .32f, 1f), K(.24f, 1f, .50f, .12f, 1f), K(.38f, .86f, .27f, .06f, .92f), K(.50f, .40f, .15f, .08f, .45f), K(.62f, .23f, .16f, .14f, .14f), K(.8f, .25f, .23f, .22f, 0f), K(1f, .37f, .35f, .34f, 0f) },
            /* Flame   */ new[] { K(0f, 1f, .90f, .52f, 1f), K(.22f, 1f, .72f, .24f, 1f), K(.55f, 1f, .44f, .10f, 1f), K(.85f, .88f, .22f, .06f, .95f), K(1f, .50f, .12f, .05f, .8f) },
            /* Soot    */ new[] { K(0f, .95f, .38f, .09f, .75f), K(.12f, .60f, .24f, .09f, .5f), K(.30f, .27f, .17f, .14f, .16f), K(.5f, .22f, .205f, .20f, 0f), K(1f, .34f, .33f, .33f, 0f) },
            /* Grey    */ new[] { K(0f, .33f, .32f, .31f, 0f), K(1f, .52f, .51f, .50f, 0f) },
            /* White   */ new[] { K(0f, .78f, .79f, .80f, 0f), K(1f, .90f, .91f, .92f, 0f) },
            /* Dust: lit a little by itself, so its shaded faces stay soft and it does not read as stones */ new[] { K(0f, .45f, .36f, .26f, .12f), K(1f, .62f, .53f, .41f, .30f) },
            /* Yellow  */ Signal(1.00f, .74f, .10f),
            /* Green   */ Signal(.22f, .66f, .24f),
            /* Purple  */ Signal(.52f, .24f, .80f),
            /* Orange  */ Signal(1.00f, .36f, .07f),
            /* Red     */ Signal(.88f, .14f, .10f),
            /* Blue    */ Signal(.16f, .40f, .90f),
            /* Flash   */ new[] { K(0f, 1f, .98f, .86f, 1f), K(1f, 1f, .84f, .45f, 1f) },
            /* Ember   */ new[] { K(0f, 1f, .86f, .46f, 1f), K(.6f, 1f, .44f, .10f, 1f), K(1f, .45f, .10f, .04f, .7f) },
            /* Debris  */ new[] { K(0f, .13f, .12f, .11f, 0f), K(1f, .20f, .18f, .16f, 0f) },
            /* Fume: smoke of a burning vehicle, from the fire's glow through black to light grey as it thins out */ new[] { K(0f, .95f, .38f, .09f, .75f), K(.07f, .34f, .16f, .09f, .35f), K(.14f, .10f, .095f, .09f, 0f), K(.38f, .20f, .195f, .19f, 0f), K(.60f, .40f, .395f, .39f, 0f), K(.80f, .62f, .62f, .62f, 0f), K(1f, .80f, .80f, .81f, 0f) },
            /* Exhaust */ new[] { K(0f, 1f, .62f, .22f, 1f), K(.10f, .74f, .62f, .52f, .25f), K(.25f, .70f, .70f, .70f, 0f), K(1f, .82f, .82f, .83f, 0f) },
            /* Blood: fresh in the air, darker where it lies (BloodModel.cs) */ new[] { K(0f, .58f, .03f, .028f, .06f), K(.5f, .46f, .022f, .022f, .03f), K(.75f, .38f, .018f, .02f, 0f), K(1f, .29f, .014f, .018f, 0f) },
        };
        static float[] K(float at, float r, float g, float b, float glow) { return new[] { at, r, g, b, glow }; }
        // Colored smoke shines a little by itself, so its color stays clear in the shade (the air drop picture).
        static float[][] Signal(float r, float g, float b) { return new[] { K(0f, r, g, b, .22f), K(1f, r + (1f - r) * .14f, g + (1f - g) * .14f, b + (1f - b) * .14f, .16f) }; }

        // Where faces that look up are ahead of faces that look down along the ramp: tops cool first.
        public static float TopLead(Ramp r) { return r == Ramp.Blast ? .26f : r == Ramp.Soot ? .20f : r == Ramp.Flame ? .10f : r == Ramp.Fume ? .05f : 0f; }

        // tone 0..1 = this face's own small difference, down 0 (looks up) .. 1 (looks down). Out: r, g, b, glow.
        public static void At(Ramp ramp, float step, float tone, float down, float[] into)
        {
            var ks = keys[(int)ramp];
            float t = step + TopLead(ramp) * (1f - down) * Math.Min(1f, step * 6f);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            int i = 0; while (i < ks.Length - 2 && t > ks[i + 1][0]) i++;
            var a = ks[i]; var b = ks[i + 1];
            float f = b[0] <= a[0] ? 0f : (t - a[0]) / (b[0] - a[0]); f = f < 0f ? 0f : f > 1f ? 1f : f;
            float glow = a[4] + (b[4] - a[4]) * f;
            float m = 1f + (tone - .5f) * (glow > .6f ? .16f : .20f);
            for (int c = 0; c < 3; c++) { float v = (a[c + 1] + (b[c + 1] - a[c + 1]) * f) * m; into[c] = v < 0f ? 0f : v > 1f ? 1f : v; }
            into[3] = glow;
        }

        public static int Tile(Ramp r, float step) { int s = (int)(step * Steps); return (int)r * Steps + (s < 0 ? 0 : s >= Steps ? Steps - 1 : s); }
    }

    // A lump: flat triangles, three corners each, with the place inside a tile per face.
    internal sealed class FxMesh
    {
        public V3[] V; public float[] U, Down;      // per face: U = tone, Down = 0..1
        public int Faces { get { return V.Length / 3; } }

        public static FxMesh Lump(int seed) { return Lump(seed, .17f, 1f); }

        // An icosahedron cut once (80 faces), corners pushed in and out.
        public static FxMesh Lump(int seed, float rough, float stretch)
        {
            var r = new Random(seed * 7919 + 13);
            float p = (1f + (float)Math.Sqrt(5)) / 2f;
            var pts = new List<V3>();
            foreach (var v in new[] { new V3(-1, p, 0), new V3(1, p, 0), new V3(-1, -p, 0), new V3(1, -p, 0), new V3(0, -1, p), new V3(0, 1, p), new V3(0, -1, -p), new V3(0, 1, -p), new V3(p, 0, -1), new V3(p, 0, 1), new V3(-p, 0, -1), new V3(-p, 0, 1) }) pts.Add(v.Unit);
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var mid = new Dictionary<long, int>(); var o = new List<int>();
            for (int i = 0; i < f.Length; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(pts, mid, a, b), bc = Mid(pts, mid, b, c), ca = Mid(pts, mid, c, a);
                o.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            // A turn first, or every lump shows the same top.
            float ang = (float)(r.NextDouble() * 6.283), tilt = (float)(r.NextDouble() * 3.14);
            for (int i = 0; i < pts.Count; i++)
            {
                var v = pts[i];
                v = new V3(v.X * C(ang) + v.Z * S(ang), v.Y, v.Z * C(ang) - v.X * S(ang));
                v = new V3(v.X, v.Y * C(tilt) - v.Z * S(tilt), v.Y * S(tilt) + v.Z * C(tilt));
                v = v * (1f + ((float)r.NextDouble() * 2f - 1f) * rough);
                pts[i] = new V3(v.X, v.Y * stretch, v.Z);
            }
            return Flat(pts, o, r);
        }
        static float C(float a) { return (float)Math.Cos(a); }
        static float S(float a) { return (float)Math.Sin(a); }
        static int Mid(List<V3> p, Dictionary<long, int> seen, int a, int b)
        {
            long k = a < b ? a * 100000L + b : b * 100000L + a; int i;
            if (seen.TryGetValue(k, out i)) return i;
            p.Add(((p[a] + p[b]) * .5f).Unit); seen[k] = p.Count - 1; return p.Count - 1;
        }

        // A flat splinter for debris and sparks.
        public static FxMesh Shard(int seed)
        {
            var r = new Random(seed * 104729 + 7);
            var p = new List<V3> { new V3(0, 1f, 0), new V3(-.55f, -.6f, -.25f), new V3(.6f, -.45f, -.2f), new V3(.05f, -.5f, .4f) };
            for (int i = 0; i < 4; i++) p[i] = p[i] + new V3((float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f, (float)r.NextDouble() - .5f) * .35f;
            return Flat(p, new List<int> { 0, 2, 1, 0, 3, 2, 0, 1, 3, 1, 2, 3 }, r);
        }

        // A spark in flight: a thin needle along +z, 1 m long, thick end in front.
        public static FxMesh Streak()
        {
            var p = new List<V3> { new V3(0, 0, .5f), new V3(.07f, 0, .3f), new V3(-.036f, .06f, .3f), new V3(-.036f, -.06f, .3f), new V3(0, 0, -.5f) };
            return Flat(p, new List<int> { 0, 1, 2, 0, 2, 3, 0, 3, 1, 4, 2, 1, 4, 3, 2, 4, 1, 3 }, new Random(5));
        }

        // A jet of dust or fire: an uneven cone along +z from its root at 0 to its tip at 1.
        public static FxMesh Spike()
        {
            const int n = 6; var r = new Random(21); var p = new List<V3> { new V3(0, 0, -.10f), new V3(.03f, -.02f, 1f) }; var o = new List<int>();
            for (int i = 0; i < n; i++) { float a = i * 6.2832f / n, d = .065f + .03f * (float)r.NextDouble(); p.Add(new V3(C(a) * d, S(a) * d, .10f + .12f * (float)r.NextDouble())); }
            for (int i = 0; i < n; i++) { int a = 2 + i, b = 2 + (i + 1) % n; o.AddRange(new[] { 0, b, a, 1, a, b }); }
            var m = Flat(p, o, r); for (int i = 0; i < m.Down.Length; i++) m.Down[i] = .5f;      // it is turned every way
            return m;
        }

        // The pressure wave: a flat ring of radius 1 around +y, with a low ridge.
        public static FxMesh Ring()
        {
            const int n = 44; var r = new Random(9); var m = new FxMesh { V = new V3[n * 12], U = new float[n * 4], Down = new float[n * 4] }; int k = 0;
            for (int i = 0; i < n; i++)
            {
                V3 a = new V3(C(i * 6.2832f / n), 0, S(i * 6.2832f / n)), b = new V3(C((i + 1) * 6.2832f / n), 0, S((i + 1) * 6.2832f / n)); float tone = (float)r.NextDouble();
                V3 up = new V3(0, .022f, 0), ai = a * .955f, bi = b * .955f, at = a * .985f + up, bt = b * .985f + up;      // high enough to see from eye level
                foreach (var t in new[] { new[] { at, a, b }, new[] { at, b, bt }, new[] { ai, at, bt }, new[] { ai, bt, bi } })
                {
                    var c = V3.Cross(t[1] - t[0], t[2] - t[0]); bool flip = c.Y < 0f;       // seen from above
                    m.V[k * 3] = t[0]; m.V[k * 3 + 1] = flip ? t[2] : t[1]; m.V[k * 3 + 2] = flip ? t[1] : t[2]; m.U[k] = tone; m.Down[k] = .3f; k++;
                }
            }
            return m;
        }

        static FxMesh Flat(List<V3> p, List<int> o, Random r)
        {
            var m = new FxMesh { V = new V3[o.Count], U = new float[o.Count / 3], Down = new float[o.Count / 3] };
            var c = new V3(0, 0, 0); foreach (var v in p) c = c + v * (1f / p.Count);
            for (int i = 0; i < o.Count; i += 3)
            {
                V3 a = p[o[i]], b = p[o[i + 1]], d = p[o[i + 2]];
                var n = V3.Cross(b - a, d - a);
                if (V3.Dot(n, a - c) < 0f) { var t = b; b = d; d = t; n = n * -1f; }     // always outwards (Unity: clockwise seen from outside = this cross product)
                m.V[i] = a; m.V[i + 1] = b; m.V[i + 2] = d;
                m.U[i / 3] = (float)r.NextDouble(); m.Down[i / 3] = .5f - n.Unit.Y * .5f;
            }
            return m;
        }
    }

    internal struct Puff
    {
        public float X, Y, Z, Vx, Vy, Vz;       // place, speed
        public float Drag, Rise, Wind, Fall;    // drag 1/s towards (wind, Rise m/s); Fall = gravity share instead (debris)
        public float Size, Grow, Hold;          // full radius; seconds to grow; share of its life before it shrinks
        public float Age, Life, Delay;
        public float Step0, Step1, StepTime;    // along the ramp, and how many seconds that takes
        public float Turn, Spin, Tilt;          // degrees; the turn is around the up axis, so undersides stay undersides
        public Ramp Ramp; public FxShape Shape; public bool Ground;
        public float Smoke;                     // a burning piece: a small puff behind it every Smoke seconds
        public float SmokeIn;
        public float Curl;                      // smoke rolls: how fast the eddies around it push it, m/s
        public bool Sinks;                      // it stops climbing just before it shrinks, so the column behind it swallows it
        public bool Lands; public float Floor;  // stops where it falls
        public float CapS, CapA, CapB, CapT, CapLift, HomeX, HomeY, HomeZ;    // part of a mushroom's cap: size of the blast, place around the ring, place around its roll, slowness
        public uint Seed;                       // picks one of the lumps and keeps it
        public float Radius { get { return FxSim.SizeAt(ref this); } }
        public float Step { get { return StepTime <= 0f ? Step1 : Step0 + (Step1 - Step0) * Math.Min(1f, Age / StepTime); } }
    }

    // All puffs of a match, a fixed number: when it is full, the oldest thick smoke goes first.
    internal sealed class FxSim
    {
        public readonly Puff[] P; public int Count;
        public float WindX = .8f, WindZ = .35f;
        readonly Random r;
        uint seed = 1;
        public int Dropped;

        public FxSim(int max, int randomSeed) { P = new Puff[max]; r = new Random(randomSeed); }

        public float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
        // A fire breathes: for a moment larger lumps come out, then smaller ones, about once a second and never quite evenly. They climb as bulges.
        public float Boil() { return 1f + .24f * (float)Math.Sin(clock * 5.7f) * (.65f + .35f * (float)Math.Sin(clock * 1.9f)); }
        // The top heaves: for a few seconds the smoke reaches higher, then less high.
        public float Heave() { return 1f + .02f * (float)Math.Sin(clock * .9f); }
        public float N() { return (R(-1f, 1f) + R(-1f, 1f) + R(-1f, 1f)) * .58f; }      // about a bell, never far out

        public static float SizeAt(ref Puff p)
        {
            if (p.Age < 0f || p.Age >= p.Life) return 0f;
            float g = p.Grow <= 0f ? 1f : Math.Min(1f, p.Age / p.Grow); g = 1f - (1f - g) * (1f - g) * (1f - g);
            float s = p.Age / p.Life, h = p.Hold;
            float k = s <= h ? 1f : 1f - (s - h) / (1f - h);
            k = k <= 0f ? 0f : (float)Math.Sqrt(k) * (.55f + .45f * k);
            if (p.Curl > 0f) k *= 1f + .09f * (float)Math.Sin(p.Age * 3.1f + p.Seed * 1.7f);      // it boils
            return p.Size * (.25f + .75f * g) * k;
        }

        // A fire that changes its place (a jeep's, when you get in or out) leaves nothing behind that would drift across the view.
        public void Clear(float x, float y, float z, float r)
        {
            for (int i = 0; i < Count; i++) { float a = P[i].X - x, b = P[i].Y - y, c = P[i].Z - z; if (a * a + b * b + c * c < r * r) { P[i] = P[--Count]; i--; } }
        }

        public void Add(Puff p)
        {
            p.Age = -p.Delay; p.Seed = seed++; if (seed == 0) seed = 1;
            if (p.Life <= 0f) return;
            if (Count < P.Length) { P[Count++] = p; return; }
            int worst = -1; float w = .35f;      // never cut a fresh puff for another one
            for (int i = 0; i < Count; i += 3) { float s = P[i].Age / P[i].Life; if (s > w) { w = s; worst = i; } }
            Dropped++;
            if (worst >= 0) P[worst] = p;
        }

        // A streak points where it flies.
        public static void Aim(ref Puff p)
        {
            float flat = (float)Math.Sqrt(p.Vx * p.Vx + p.Vz * p.Vz);
            p.Turn = (float)(Math.Atan2(p.Vx, p.Vz) * 57.2958); p.Tilt = (float)(-Math.Atan2(p.Vy, flat) * 57.2958);
        }

        // The cap of a mushroom cloud: a thick ring that climbs, widens and rolls outwards over its rim. (X, Z) hold the
        // wind's push, Y the ground; the place itself is worked out from the age, so it never comes apart.
        public const float CapHigh = 2.7f;
        void Cap(ref Puff p)
        {
            float t = Math.Max(0f, p.Age) / p.CapT, e = 1f - (float)Math.Exp(-t * .95f), s = p.CapS;
            float ring = s * (.10f + .62f * e), roll = s * (.16f + .25f * e), b = p.CapB - 2.6f * (1f - (float)Math.Exp(-t * .55f));
            float out_ = Math.Max(0f, ring + roll * (float)Math.Cos(b));
            float drift = p.Age * p.Wind * .5f;
            p.X = p.HomeX + WindX * drift + out_ * (float)Math.Cos(p.CapA); p.Z = p.HomeZ + WindZ * drift + out_ * (float)Math.Sin(p.CapA);
            p.Y = p.HomeY + p.CapLift * e + s * (.35f + CapHigh * e) + roll * .8f * (float)Math.Sin(b) + .12f * s * t * .3f;
        }

        // Eddies: neighbouring puffs are pushed the same way, and the pattern climbs with the smoke, so bulges roll up a column
        // instead of every lump trembling by itself. Nick, 1 Jan: smoke "kind of hangs in the air ... shouldn't it be billowing?"
        float clock;
        void Roll(ref Puff p, float dt)
        {
            float wide = Math.Max(.6f, p.Size * 1.1f), at = (p.Y - clock * Math.Max(.5f, p.Vy) * .55f) / wide, soft = Math.Min(1f, p.Age * 1.5f), c = p.Curl * soft * dt;
            p.X += c * (float)Math.Sin(at + 1.3f * Math.Sin(p.Z / wide * .6f)); p.Z += c * (float)Math.Cos(at * .83f + p.X / wide * .5f); p.Y += c * .7f * (float)Math.Sin(at * .6f + p.X / wide * .9f + p.Z / wide * .7f);
            p.Tilt += p.Curl * 9f * (float)Math.Cos(at) * dt;
        }

        public void Step(float dt)
        {
            clock += dt; if (clock > 600f) clock -= 600f;
            for (int i = 0; i < Count; i++)
            {
                P[i].Age += dt;
                if (P[i].Age >= P[i].Life) { P[i] = P[--Count]; i--; continue; }
                if (P[i].Age < 0f) continue;
                if (P[i].Fall > 0f) P[i].Vy -= 9.81f * P[i].Fall * dt;
                float k = 1f - (float)Math.Exp(-P[i].Drag * dt);
                P[i].Vx += (WindX * P[i].Wind - P[i].Vx) * k; P[i].Vz += (WindZ * P[i].Wind - P[i].Vz) * k;
                if (P[i].Sinks && P[i].Age > P[i].Hold * P[i].Life) P[i].Vy += (P[i].Rise * .25f - P[i].Vy) * Math.Min(1f, 7f * dt);      // thins out while it still climbs, faster than it climbs (Climb), so the ones behind cover it
                else if (P[i].Fall <= 0f) P[i].Vy += (P[i].Rise - P[i].Vy) * k;
                P[i].X += P[i].Vx * dt; P[i].Y += P[i].Vy * dt; P[i].Z += P[i].Vz * dt;
                P[i].Turn += P[i].Spin * dt;
                if (P[i].Curl > 0f) Roll(ref P[i], dt);
                if (P[i].CapS > 0f) Cap(ref P[i]);
                if (P[i].Lands && P[i].Y < P[i].Floor && P[i].Vy < 0f) { P[i].Y = P[i].Floor; P[i].Vx = P[i].Vy = P[i].Vz = P[i].Spin = P[i].Fall = 0f; P[i].Smoke = 0f; }
                if (P[i].Shape == FxShape.Streak) Aim(ref P[i]);
                if (P[i].Smoke > 0f && (P[i].SmokeIn -= dt) <= 0f && P[i].Age < P[i].Life * .8f && Count < P.Length * .8f)
                {
                    P[i].SmokeIn = P[i].Smoke; float late = P[i].Age / P[i].Life;
                    Add(new Puff { X = P[i].X, Y = P[i].Y, Z = P[i].Z, Vx = P[i].Vx * .1f, Vy = P[i].Vy * .1f, Vz = P[i].Vz * .1f, Drag = 2f, Rise = .5f, Wind = .6f, Turn = R(0, 360), Tilt = R(-12, 12),
                        Size = P[i].Size * R(1.3f, 2f) * (1.1f - .6f * late), Grow = .3f, Hold = .3f, Life = R(.7f, 1.2f), StepTime = .9f, Step0 = .12f, Step1 = 1f, Ramp = Ramp.Blast });
                }
                if (P[i].Shape == FxShape.Shard) P[i].Tilt += P[i].Spin * .7f * dt;
            }
        }
    }

    // The recipes. `s` is the size of the thing in metres: the reach of an explosion, the width of a fire.
    internal static class FxRecipes
    {
        // How big to draw an explosion whose damage reaches `range` metres. The damage range itself would fill the screen
        // for grenades: between 1.1 m (autocannon rounds) and 14 m (the largest bombs).
        public static float BlastSize(float range) { return Math.Max(1.1f, Math.Min(14f, .65f + range * .30f)); }

        // Which weapon is which: the same rule as the breakable houses of our maps (BreakHouse.KindOf in the map's BreakModel.cs),
        // so that what breaks like a missile also looks like one. Change both together. type = the game's projectile class. The
        // game's own numbers don't tell: a helicopter's missile reaches 5 m, its small rockets 8 m, a hand grenade 12 m.
        static bool Named(string w, params string[] parts) { foreach (var p in parts) if (w.Contains(p) || w == p.Trim()) return true; return false; }
        public static BlastKind WeaponKind(string type, string weapon, float range)
        {
            string w = (weapon ?? "").ToLowerInvariant(); type = type ?? "";
            if (type == "RemoteDetonatedProjectile") return BlastKind.Charge;
            // One large bomb is a mushroom cloud; bomblets and the many shells of a barrage go by their size.
            if (Named(w, "bomb", "tomahawk", "cruise", "bunker")) return range >= 12f ? BlastKind.Big : BlastKind.Shell;
            if (Named(w, "strike", "artillery")) return BlastKind.Shell;
            bool rocket = type == "Rocket" || type == "TargetSeekingMissile" || type == "WireGuidedMissile";
            if (type == "TargetSeekingMissile" || type == "WireGuidedMissile" || Named(w, "missile", "hellfire", "javelin", "tow ")) return range < 2.5f ? BlastKind.Rocket : BlastKind.Missile;
            if (type == "GrenadeProjectile" || Named(w, "frag", "grenade") && !rocket) return BlastKind.Frag;
            if (type == "" && w == "" && range >= 15f) return BlastKind.Big;
            return rocket || w.Contains("rocket") ? BlastKind.Rocket : BlastKind.Shell;
        }
        // A bomber drops ten a second: one mushroom cloud for a stretch of them, the rest are ground bursts of nearly that size.
        public const float Carpet = 6.4f;
        public static bool InCarpet(float since, float apart) { return since >= 0f && since < .8f && apart < 30f; }
        // A missile is twice a rocket whatever the game says about its range, and a bomb is larger than a missile.
        public static float SizeFor(BlastKind k, float range) { float s = BlastSize(range); return k == BlastKind.Missile ? Math.Max(s, Math.Min(7f, 5.4f + range * .12f)) : k == BlastKind.Big ? Math.Max(s, 8f) : s; }

        static Puff Base(FxSim q, float x, float y, float z)
        {
            return new Puff { X = x, Y = y, Z = z, Turn = q.R(0, 360), Tilt = q.R(-12, 12), Spin = q.R(-25, 25), Hold = .55f, Grow = .2f, Life = 1f, Drag = 2f, Wind = 1f };
        }

        // What each kind looks like. Research (docs/EXPLOSION_LOOKS.md): what blows up decides the look (fuel = slow fire and
        // black smoke, high explosive = a flash, dust and metal), and the layers start a few frames apart.
        sealed class Look
        {
            public float Flash = 1f;                                        // size of the first instant
            public float Fire = 1f, FireSpeed = 1f, FireLong = 1f;          // how much fireball, how far it is thrown, how long it lasts
            public float Smoke = 1f, SmokeHigh = 1f, SmokeLong = 1f; public Ramp Ramp = Ramp.Soot;
            public float Skirt = 1f, SkirtFast = 1f;                        // dust along the ground
            public int Sparks, Chunks, Burning; public float Reach = 1f;    // needles of light, thrown pieces, burning pieces with a trail; how far
            public int Tongues = 6; public float Core = 1f;                 // how torn the fireball's outline is; its white-hot heart
            public float Pockets;                                           // share of the smoke that still burns inside
            public int Star; public int Spikes; public Ramp SpikeRamp = Ramp.Dust; public float SpikeLow;    // jets of fire, then of dust, straight out; 1 = along the ground
            public float Fan;                                               // sparks: 0 = all around, 1 = a fan away from what was hit
            public float Haze = 1f;                                         // how long the dust on the ground stays
            public float Earth;                                             // a fountain of soil
            public float Jet;                                               // fire back out of the hole it made
            public float Ring; public Ramp RingRamp = Ramp.White;           // pressure wave
        }
        static readonly Look[] looks =
        {
            /* Shell  */ new Look { Star = 5, Fire = .5f, FireSpeed = .85f, FireLong = .5f, Tongues = 5, Core = .8f, Smoke = .75f, SmokeHigh = .9f, Ramp = Ramp.Dust, Pockets = .06f, Skirt = .9f, Haze = 1.4f, Spikes = 16, SpikeRamp = Ramp.Dust, Sparks = 12, Chunks = 34, Earth = 1f, Ring = 2.2f, RingRamp = Ramp.Dust },
            /* Frag   */ new Look { Star = 10, Flash = 1.15f, Fire = .3f, FireLong = .35f, Tongues = 4, Core = .7f, Smoke = .6f, SmokeHigh = .6f, SmokeLong = .8f, Ramp = Ramp.Grey, Skirt = 1.2f, SkirtFast = 1.25f, Haze = 1.2f, Spikes = 14, SpikeLow = .5f, Sparks = 26, Chunks = 16, Reach = 1.6f },
            /* Rocket */ new Look { Star = 8, Flash = 1.1f, Fire = .7f, FireLong = .6f, Tongues = 6, Core = 1.2f, Smoke = .7f, SmokeLong = .9f, Pockets = .15f, Skirt = .7f, Haze = 1.2f, Fan = .75f, Sparks = 40, Chunks = 26, Reach = 1.3f, Jet = 1f, Ring = 1.7f, RingRamp = Ramp.Flash },
            /* Charge */ new Look { Star = 9, Flash = 1.35f, Fire = .75f, FireSpeed = 1.2f, FireLong = .45f, Tongues = 7, Core = .8f, Smoke = 1.15f, SmokeHigh = .75f, Pockets = .08f, Skirt = 1.7f, SkirtFast = 1.35f, Haze = 1.7f, Spikes = 20, SpikeLow = .35f, Sparks = 14, Chunks = 54, Reach = 1.15f, Ring = 2.5f, RingRamp = Ramp.Dust },
            /* Fuel   */ new Look { Star = 0, Flash = .8f, Fire = 1.5f, FireSpeed = .95f, FireLong = 1.35f, Tongues = 8, Core = 1.3f, Smoke = 1.35f, SmokeHigh = 1.15f, SmokeLong = 1.2f, Pockets = .3f, Skirt = .5f, Sparks = 16, Chunks = 30, Burning = 7 },
            /* Big    */ new Look { Star = 10, Flash = 1.2f, Fire = .8f, FireSpeed = .85f, FireLong = .4f, Tongues = 8, Smoke = 0f, Skirt = 1.7f, SkirtFast = 1.3f, Haze = 2f, Spikes = 24, SpikeLow = .3f, Sparks = 14, Chunks = 48, Burning = 6, Reach = 1.2f, Ring = 2.8f, RingRamp = Ramp.Dust },
            /* Missile*/ new Look { Star = 12, Flash = 1.45f, Fire = 1.45f, FireSpeed = 1.1f, FireLong = .8f, Tongues = 10, Core = 2.2f, Smoke = 1.3f, SmokeHigh = 1.12f, SmokeLong = 1.15f, Pockets = .24f, Skirt = 1.5f, SkirtFast = 1.35f, Haze = 1.6f, Spikes = 18, SpikeLow = .45f, Fan = .3f, Sparks = 46, Chunks = 64, Burning = 9, Reach = 1.35f, Earth = .5f, Jet = .8f, Ring = 2.7f, RingRamp = Ramp.Flash },
            // A stun grenade: all light. A white star and glowing magnesium flying off, no fireball, a thin white cloud that is soon gone.
            /* Flash  */ new Look { Star = 18, Flash = 2.2f, Fire = 0f, Core = 1.6f, Smoke = .3f, SmokeHigh = .5f, SmokeLong = .6f, Ramp = Ramp.White, Skirt = .35f, Haze = .6f, Sparks = 44, Reach = 1.2f, Ring = 2f, RingRamp = Ramp.Flash },
        };

        // Large explosions become a mushroom cloud whatever set them off, except burning fuel: a vehicle keeps its own look.
        public const float MushroomFrom = 6.5f;
        public static BlastKind KindFor(BlastKind k, float s) { return k == BlastKind.Fuel ? k : s >= (k == BlastKind.Charge || k == BlastKind.Missile ? 8f : MushroomFrom) ? BlastKind.Big : k; }

        // far = true: a third of the puffs, for explosions a long way off. ground: a skirt of dust and thrown earth; wet: of water.
        // (nx, ny, nz): away from what was hit.
        public static void Blast(FxSim q, BlastKind kind, float x, float y, float z, float nx, float ny, float nz, float s, bool ground, bool wet, bool far, float floor = float.NaN)
        {
            if (float.IsNaN(floor)) floor = y;      // the ground under it: a vehicle blows up a metre or two above
            kind = KindFor(kind, s); var k = looks[(int)kind];
            if (kind == BlastKind.Big && !ground && !wet) { kind = BlastKind.Fuel; k = looks[(int)kind]; }      // in the air there is no ground to rise from
            float slow = (float)Math.Sqrt(s / 4f);      // bigger = slower and longer
            // small rounds come many at a time (autocannons): fewer puffs, and gone sooner
            bool small = s < 2f; float half = far ? (small ? .2f : .4f) : small ? .45f : 1f;
            // the largest: more and relatively smaller puffs, or they look like boulders
            float big = far ? 0f : Math.Max(0f, Math.Min(1f, (s - 5f) / 9f)), fine = 1f - .28f * big; half *= 1f + .5f * big;
            // the first instant
            for (int i = 0; i < (far || small ? 1 : 3); i++)
            {
                var p = Base(q, x + q.N() * s * .15f + nx * s * .2f, y + s * .2f, z + q.N() * s * .15f + nz * s * .2f);
                p.Ramp = Ramp.Flash; p.Size = s * k.Flash * q.R(.28f, .42f); p.Grow = .05f; p.Life = .13f * slow; p.StepTime = p.Life; p.Step1 = 1f; p.Hold = .4f; q.Add(p);
            }
            if (k.Ring > 0f && !far && !small)
            {
                bool flat = ground || wet; float ax = flat ? 0f : nx, ay = flat ? 1f : ny, az = flat ? 0f : nz;
                var p = Base(q, x + ax * .15f, (flat ? floor : y) + ay * .15f, z + az * .15f); p.Shape = FxShape.Ring; p.Ramp = wet ? Ramp.White : k.RingRamp; p.Drag = 0f; p.Wind = 0f; p.Spin = 0f;
                p.Turn = (float)(Math.Atan2(ax, az) * 57.2958); p.Tilt = (float)(Math.Acos(Math.Max(-1f, Math.Min(1f, ay))) * 57.2958);
                p.Size = s * k.Ring * .85f; p.Life = .32f * slow; p.Grow = p.Life * 1.5f; p.Hold = 1f; p.Step0 = .7f; p.Step1 = 1f; p.StepTime = p.Life; q.Add(p);
            }
            // the white-hot heart, to one side: game footage shows it for a moment longer than the flash, with orange around it
            float ox = q.N() * s * .16f, oz = q.N() * s * .16f;
            for (int i = 0; i < (int)(6 * half * k.Core); i++)
            {
                var p = Base(q, x + ox + q.N() * s * .16f + nx * s * .15f, y + s * q.R(.1f, .4f), z + oz + q.N() * s * .16f + nz * s * .15f);
                p.Vy = s * q.R(.5f, 1.2f) / slow; p.Drag = 3f; p.Ramp = kind == BlastKind.Flash ? Ramp.Flash : Ramp.Blast; p.Step1 = .34f; p.Size = s * q.R(.16f, .27f) * fine; p.Grow = .1f * slow; p.Life = q.R(.35f, .6f) * slow; p.StepTime = p.Life; p.Hold = .5f; q.Add(p);
            }
            // the fireball: torn, not a dome. Tongues of different length, thick at the root and small at the tip, brake hard,
            // roll upwards and turn into smoke from the top down.
            int n = k.Fire <= 0f ? 0 : (int)(34 * half * k.Fire) + 1, tongues = far || small ? 3 : k.Tongues; float turn = q.R(0, 6.2832f);
            for (int i = 0; i < n; i++)
            {
                int c = i % tongues; float t = q.R(.12f, 1f);      // along the tongue
                float a = turn + c * 2.39996f + q.N() * .22f, up = Math.Max(.05f, .12f + .88f * ((c * .618f + .3f) % 1f) + q.N() * .10f), side = (float)Math.Sqrt(Math.Max(.05f, 1f - up * up * .8f));
                float reach = .55f + .75f * ((c * .377f + turn) % 1f), v = s * 6.4f * t * reach * k.FireSpeed / slow;
                var p = Base(q, x + ox * .5f, y + s * .12f, z + oz * .5f);
                p.Vx = ((float)Math.Cos(a) * side + nx * .7f) * v; p.Vz = ((float)Math.Sin(a) * side + nz * .7f) * v; p.Vy = (up + Math.Max(0f, ny) * .25f) * v;
                p.Drag = 4.6f / slow; p.Rise = s * q.R(.22f, .42f) / slow; p.Wind = .6f;
                p.Ramp = Ramp.Blast; p.Size = s * (.30f - .20f * t) * q.R(.75f, 1.3f) * fine * (far ? 1.6f : 1f); p.Grow = .2f * slow; p.Life = q.R(1.1f, 2.4f) * slow * k.FireLong; p.Hold = .45f;
                p.Step0 = q.R(0f, .08f) + .12f * t; p.Step1 = 1f; p.StepTime = p.Life * q.R(.75f, .95f);
                q.Add(p);
            }
            // the first instant has points: jets of fire, and on the ground jets of dust that shoot straight out and stop
            if (!far && !small)
                for (int c = 0; c < k.Star + (ground || wet ? k.Spikes : 0); c++)
                {
                    bool fire = c < k.Star; float a = turn + c * 2.39996f, up = (.10f + .85f * ((c * .618f + .1f) % 1f)) * (fire ? 1f : 1f - k.SpikeLow * .7f), side = (float)Math.Sqrt(1f - up * up);
                    var p = Base(q, x, y + s * .08f, z); p.Shape = FxShape.Spike; p.Drag = 0f; p.Wind = 0f; p.Spin = 0f;
                    p.Vx = (float)Math.Cos(a) * side + nx * (fire ? .7f : 0f); p.Vy = up; p.Vz = (float)Math.Sin(a) * side + nz * (fire ? .7f : 0f); FxSim.Aim(ref p); p.Vx = p.Vy = p.Vz = 0f;
                    p.Ramp = fire ? Ramp.Flash : wet ? Ramp.White : k.SpikeRamp == Ramp.Debris && c % 2 == 0 ? Ramp.Dust : k.SpikeRamp; p.Step0 = fire ? 0f : q.R(.5f, 1f); p.Step1 = 1f;
                    p.Size = s * (fire ? q.R(1.0f, 1.75f) : q.R(.6f, 1.25f)); p.Grow = (fire ? .06f : .11f) * slow; p.Life = (fire ? q.R(.14f, .24f) : q.R(.18f, .34f)) * slow; p.StepTime = p.Life; p.Hold = fire ? .4f : .25f; q.Add(p);
                }
            // a shaped charge: a tongue of fire back along the way it came
            if (k.Jet > 0f)
                for (int i = 0; i < (int)(12 * half) + 1; i++)
                {
                    float t = q.R(.2f, 1f), v = s * 12f * t / slow, open = .15f * t;
                    var p = Base(q, x + nx * .2f, y + s * .08f, z + nz * .2f);
                    p.Vx = (nx + q.N() * open) * v; p.Vy = (ny + q.N() * open) * v; p.Vz = (nz + q.N() * open) * v; p.Drag = 5.5f / slow; p.Rise = s * .15f; p.Wind = .6f;
                    p.Ramp = Ramp.Blast; p.Size = s * q.R(.10f, .17f) * (1.35f - .7f * t); p.Grow = .1f * slow; p.Life = q.R(.7f, 1.2f) * slow; p.Hold = .3f; p.Step1 = 1f; p.StepTime = p.Life * .9f; q.Add(p);
                }
            // the smoke that is left standing: a stem and a head that leans with the wind
            n = k.Smoke <= 0f ? 0 : (int)(74 * half * k.Smoke) + 1;
            for (int i = 0; i < n; i++)
            {
                float t = (i + q.R(0f, 1f)) / n;       // 0 = low, 1 = the head
                var p = Base(q, x + q.N() * s * .22f, y + s * .15f, z + q.N() * s * .22f); float wide = .25f + .75f * t * t;
                p.Delay = (.10f + .25f * (1f - t)) * slow; p.Vx = Near(q.N()) * s * 1.15f * wide / slow; p.Vz = Near(q.N()) * s * 1.15f * wide / slow; p.Vy = s * (.05f + 2.65f * t) * k.SmokeHigh / slow;
                p.Drag = 1.7f / slow; p.Rise = ((.5f + 1.1f * t) * Math.Min(1f, s / 3f) + s * .22f * t) * k.SmokeHigh; p.Wind = .5f + t; p.Curl = .25f + .16f * s; p.Spin = q.R(-50, 50);      // hot: it keeps climbing and rolling
                p.Ramp = k.Ramp == Ramp.Soot || i % 3 == 0 && kind != BlastKind.Flash ? Ramp.Soot : k.Ramp; p.Step0 = q.R(0f, .12f); p.Step1 = q.R(.85f, 1f); p.StepTime = 3.2f * slow;
                if (q.R(0f, 1f) < k.Pockets) { p.Ramp = Ramp.Blast; p.Step0 = q.R(.1f, .24f); p.Step1 = 1f; p.StepTime = q.R(2.2f, 3.6f) * slow; }      // still burning inside the smoke
                p.Size = s * (.12f + .085f * t) * q.R(.7f, 1.3f) * 1.25f * fine * (far ? 1.5f : 1f); p.Grow = 2.2f * slow; p.Life = (2.5f + 1.3f * t) * q.R(.92f, 1.06f) * slow * k.SmokeLong; p.Hold = .84f;      // keeps swelling while it spreads, so it stays one cloud
                q.Add(p);
            }
            if (kind == BlastKind.Big) Mushroom(q, x, y, z, s, far);
            if ((ground || wet) && (ny > .3f || kind == BlastKind.Charge || kind == BlastKind.Missile || kind == BlastKind.Big))
            {
                n = (int)(38 * half * k.Skirt);
                for (int i = 0; i < n; i++)
                {
                    float a = (i + q.R(-.4f, .4f)) * 6.2832f / n, t = q.R(.12f, 1f), v = s * 4.6f * t * k.SkirtFast / slow, big1 = s * (.36f - .20f * t) * q.R(.75f, 1.25f) * (1f - .2f * big);
                    var p = Base(q, x, floor - big1 * .74f, z);      // only its top shows: a bank of dust, not balls
                    p.Vx = (float)Math.Cos(a) * v; p.Vz = (float)Math.Sin(a) * v; p.Vy = 0f; p.Drag = 3.6f / slow; p.Rise = s * .015f; p.Ground = true;
                    p.Ramp = wet ? Ramp.White : Ramp.Dust; p.Step0 = q.R(0f, .5f); p.Step1 = 1f; p.StepTime = 2f; p.Size = big1; p.Grow = .3f * slow; p.Life = q.R(1.2f, 2.3f) * slow * k.Haze; p.Hold = .4f;
                    q.Add(p);
                }
                // a shell digs in first: soil shoots up in a narrow spray and falls back
                n = (int)(40 * half * (wet ? 1f : k.Earth));
                for (int i = 0; i < n; i++)
                {
                    float a = q.R(0, 6.2832f), t = q.R(.25f, 1f), v = (float)Math.Sqrt(2f * 9.81f * s * 3f) * t, open = q.R(.03f, .30f) * (1.3f - .7f * t);
                    var p = Base(q, x + (float)Math.Cos(a) * s * .12f, y, z + (float)Math.Sin(a) * s * .12f);
                    p.Vx = (float)Math.Cos(a) * v * open; p.Vz = (float)Math.Sin(a) * v * open; p.Vy = v; p.Fall = 1f; p.Drag = .25f; p.Wind = 0f;
                    p.Ramp = wet ? Ramp.White : i % 3 == 0 ? Ramp.Debris : Ramp.Dust; p.Step0 = q.R(0f, .4f); p.Step1 = p.Step0 + .2f; p.StepTime = 1.5f; p.Size = s * q.R(.05f, .13f) * (1.3f - .5f * t) * fine; p.Grow = .15f; p.Life = 2f * v / 9.81f * q.R(.8f, 1f) + .15f; p.Hold = .55f;
                    q.Add(p);
                }
            }
            if (far) return;
            // what flies: needles of light, pieces, burning pieces with a trail of their own
            float few = small ? .3f : 1f, far_ = (float)Math.Sqrt(s / 3f) * k.Reach;
            for (int i = 0; i < (int)(k.Sparks * few); i++)
            {
                float a = q.R(0, 6.2832f), up = q.R(.08f + .55f * k.Fan * Math.Max(0f, ny), .98f), v = q.R(14f, 30f) * far_, side = (float)Math.Sqrt(1f - up * up) * (1f - .35f * k.Fan);
                var p = Base(q, x, y + s * .1f, z); p.Shape = FxShape.Streak; p.Vx = ((float)Math.Cos(a) * side + nx * (.6f + .5f * k.Fan)) * v; p.Vz = ((float)Math.Sin(a) * side + nz * (.6f + .5f * k.Fan)) * v; p.Vy = up * v;
                p.Fall = 1f; p.Drag = 2.2f; p.Wind = 0f; p.Spin = 0f; p.Ramp = Ramp.Ember; p.Step0 = .15f; p.Step1 = 1f; p.Size = q.R(.5f, 1.2f) * (float)Math.Sqrt(s / 2.5f); p.Grow = 0f; p.Life = q.R(.45f, 1.05f) * (float)Math.Sqrt(slow); p.StepTime = p.Life * 1.2f; p.Hold = .55f; q.Add(p);
            }
            for (int i = 0; i < (int)(k.Chunks * few) + 2; i++)
            {
                float a = q.R(0, 6.2832f), v = q.R(5f, 13f) * far_, up = q.R(.35f, 1f); bool hot = i % 5 == 0;       // most are dark: they show against the fire
                var p = Base(q, x, y + s * .1f, z);
                p.Shape = FxShape.Shard; p.Vx = ((float)Math.Cos(a) * (1.1f - up * .6f) + nx) * v; p.Vz = ((float)Math.Sin(a) * (1.1f - up * .6f) + nz) * v; p.Vy = up * v;
                p.Fall = 1f; p.Drag = .35f; p.Wind = 0f; p.Spin = q.R(-700, 700); p.Tilt = q.R(0, 360); p.Lands = ground; p.Floor = floor - .05f;
                p.Ramp = hot ? Ramp.Ember : ground && kind != BlastKind.Fuel ? (i % 4 == 1 ? Ramp.Dust : Ramp.Debris) : Ramp.Debris; p.Step1 = 1f; p.Size = (hot ? .045f : .085f) * (float)Math.Sqrt(s) * q.R(.5f, 1f) * (i % 7 == 1 ? 1.6f : 1.2f); p.Grow = 0f; p.Life = q.R(1f, 2.4f) * (float)Math.Sqrt(slow); p.StepTime = p.Life; p.Hold = .7f;
                q.Add(p);
            }
            for (int i = 0; i < (int)(k.Burning * few); i++)
            {
                float a = (i + q.R(-.3f, .3f)) * 6.2832f / k.Burning, v = q.R(7f, 12f) * far_, up = q.R(.6f, 1f);
                var p = Base(q, x, y + s * .2f, z); p.Shape = FxShape.Shard; p.Vx = (float)Math.Cos(a) * v * .75f; p.Vz = (float)Math.Sin(a) * v * .75f; p.Vy = up * v; p.Fall = 1f; p.Drag = .2f; p.Wind = 0f; p.Spin = q.R(-500, 500); p.Lands = ground; p.Floor = floor - .05f;
                p.Ramp = Ramp.Ember; p.Step1 = .7f; p.Size = .12f * (float)Math.Sqrt(s) * q.R(.8f, 1.3f); p.Grow = 0f; p.Life = q.R(1.6f, 2.6f) * (float)Math.Sqrt(slow); p.StepTime = p.Life; p.Hold = .8f; p.Smoke = .07f * (float)Math.Sqrt(slow); q.Add(p);
            }
        }

        // The mushroom: a cap that climbs to about three times s and rolls over its rim, still burning inside while its top is
        // dark; under it a stem that is drawn up after it.
        static void Mushroom(FxSim q, float x, float y, float z, float s, bool far)
        {
            float slow = (float)Math.Sqrt(s / 4f); int n = far ? 26 : 64;
            for (int i = 0; i < n; i++)
            {
                var p = Base(q, x, y, z); p.HomeX = x; p.HomeY = y; p.HomeZ = z; p.Drag = 0f; p.Spin = q.R(-12, 12);
                p.CapS = s * q.R(.92f, 1.06f); p.CapT = slow; p.CapA = i * 2.39996f + q.R(-.2f, .2f); p.CapB = q.R(-.5f, 3.6f); if (i % 6 == 0) { p.CapS *= .55f; p.CapLift = s * 1.35f; }      // the middle of the cap
                p.Delay = q.R(0f, .12f) * slow;
                p.Ramp = Ramp.Blast; p.Step0 = q.R(0f, .08f); p.Step1 = 1f; p.Size = s * q.R(.19f, .33f) * (far ? 1.4f : 1f); p.Grow = 1.1f * slow; p.Life = q.R(5.6f, 6.6f) * slow; p.StepTime = p.Life * .72f; p.Hold = .72f;
                q.Add(p);
            }
            n = far ? 12 : 60;
            for (int i = 0; i < n; i++)
            {
                float t = (i + q.R(0f, 1f)) / n, a = q.R(0, 6.2832f), d = (float)Math.Sqrt(q.R(0f, 1f)) * s * (.12f + .20f * (1f - t) * (1f - t));
                var p = Base(q, x + (float)Math.Cos(a) * d, y + s * .1f, z + (float)Math.Sin(a) * d);
                float high = s * 2.8f * t, drag = .95f / slow;       // it ends `high` up, as fast as the cap climbs
                p.Vy = high * drag; p.Drag = drag; p.Rise = 0f; p.Wind = .5f * t; p.Delay = q.R(.05f, .3f) * slow;
                p.Ramp = t < .25f && i % 2 == 0 ? Ramp.Dust : Ramp.Soot; p.Step0 = q.R(0f, .1f); p.Step1 = 1f; p.StepTime = 4f * slow; p.Size = s * q.R(.13f, .22f) * (1.25f - .35f * t) * (far ? 1.4f : 1f); p.Grow = .9f * slow; p.Life = (5f + 1f * t) * q.R(.95f, 1.05f) * slow; p.Hold = .65f;
                q.Add(p);
            }
        }

        // Things that go on: called every frame, puffs per second from `rate`; `carry` keeps the fraction. Half as many
        // when the list is nearly full (a dozen burning wrecks).
        static int Due(FxSim q, ref float carry, float rate, float dt) { carry += rate * dt * (q.Count > q.P.Length * .65f ? .5f : 1f); int n = (int)carry; carry -= n; return Math.Min(n, 6); }

        // Flames of a burning thing s metres wide: pointed licks that get smaller and redder as they climb.
        public static void Flames(FxSim q, float x, float y, float z, float s, float dt, ref float carry, float vx = 0f, float vy = 0f, float vz = 0f)
        {
            for (int i = Due(q, ref carry, 22f, dt); i > 0; i--)
            {
                float a = q.R(0, 6.2832f), d = (float)Math.Sqrt(q.R(0f, 1f)) * s * .42f;
                var p = Base(q, x + (float)Math.Cos(a) * d, y + q.R(-.05f, .15f) * s, z + (float)Math.Sin(a) * d);
                float mid = 1f - d / (s * .42f);
                p.Vy = s * q.R(.5f, .9f) + .4f; p.Rise = (s * 1.25f + .8f) * (.7f + .6f * mid); p.Drag = 3f; p.Wind = .35f;
                p.Vx = -(float)Math.Cos(a) * d * .7f + vx * .85f; p.Vz = -(float)Math.Sin(a) * d * .7f + vz * .85f; p.Vy += vy * .85f;      // on a moving vehicle it streams back
                p.Ramp = Ramp.Flame; p.Step0 = (1f - mid) * .3f; p.Step1 = 1f; p.Size = s * q.R(.17f, .30f) * (.75f + .4f * mid); p.Grow = .1f; p.Hold = .12f; p.Life = q.R(.55f, 1f) * (float)Math.Sqrt(.6f + s * .4f);
                if (vx * vx + vy * vy + vz * vz > 64f) { p.Drag = 1.1f; p.Life *= .6f; }      // fast: a short closed stream, not single balls far behind
                p.StepTime = p.Life; q.Add(p);
            }
        }

        // The tall black column over a fire (the title picture). Glows from below where it starts, thins out to grey.
        public static void FireSmoke(FxSim q, float x, float y, float z, float s, float dt, ref float carry)
        {
            for (int i = Due(q, ref carry, 13f, dt); i > 0; i--)
            {
                var p = Base(q, x + q.N() * s * .16f, y + s * .75f, z + q.N() * s * .16f);
                p.Vy = 5.2f + s * 1.1f; p.Rise = 2.8f + s * .35f; p.Drag = .38f; p.Wind = 1f; p.Vx = q.N() * s * .3f; p.Vz = q.N() * s * .3f; p.Curl = .55f + .28f * s; p.Spin = q.R(-60, 60);
                p.Ramp = Ramp.Fume; p.Step0 = q.R(.03f, .11f); p.Step1 = .90f; Climb(ref p, q.R(9.7f, 9.9f) * q.Heave(), s * q.R(.95f, 1.6f) * q.Boil());
                q.Add(p);
            }
        }

        // A damaged vehicle. bad: 0 = just started to smoke (half its health gone), 1 = about to blow up. Narrow at the foot, wider
        // and wider as it climbs, like a real column (Nick, 29 Dec). Light grey for minor damage, darker with every hit, and always
        // dark near the engine and lighter the further it drifts (Nick, 1 Jan). (vx, vy, vz): how fast the vehicle moves.
        public static float SmokeTone(float bad) { return .74f - .60f * (float)Math.Pow(Math.Max(0f, Math.Min(1f, bad)), .8); }
        public static void DamageSmoke(FxSim q, float x, float y, float z, float s, float bad, float dt, ref float carry, float vx = 0f, float vy = 0f, float vz = 0f)
        {
            float fire = EngineFire(bad), lift = .8f * FireSize(fire);
            for (int i = Due(q, ref carry, 10f + 4f * bad, dt); i > 0; i--)
            {
                var p = Base(q, x + q.N() * .08f * s - vx * .12f * lift, y + lift * s, z + q.N() * .08f * s - vz * .12f * lift);      // above and behind the flames, so they show
                p.Vy = 4.4f + 3.4f * bad + vy * .25f; p.Rise = 2.5f + 1.3f * bad; p.Drag = .38f; p.Vx = q.N() * .10f * s + vx * .12f; p.Vz = q.N() * .10f * s + vz * .12f; p.Curl = .5f + .28f * s; p.Spin = q.R(-60, 60);
                p.Ramp = Ramp.Fume; p.Step0 = fire > 0f ? q.R(.03f, .26f) : SmokeTone(bad) + q.R(-.05f, .05f); p.Step1 = 1f - .10f * bad;
                Climb(ref p, (q.R(4.95f, 5.05f) + 2.6f * bad) * 1.3f * q.Heave(), s * q.R(.75f, 1.15f) * (.85f + .85f * bad) * q.Boil());
                if (vx * vx + vy * vy + vz * vz > 9f) { p.Life *= q.R(.72f, 1.1f); p.StepTime = p.Life; p.Hold = .86f; p.Sinks = false; }      // a trail has nothing behind it that would hide the old ones: it breaks up into pale tufts instead of ending in a point
                q.Add(p);
            }
        }
        // The light a fire throws (Nick, 1 Jan: "casts light from the source"). Seen at a car on fire at night (Eumr4bZTL4I): an orange pool on
        // the road about three car lengths wide, the fire truck beside it lit too. s: size of the flames. By day it only warms what is close.
        public static float FireReach(float s) { return Math.Min(40f, 7f * s + 8f); }                                // m, where it ends
        public static float FirePower(float s, bool night) { return (night ? 3.5f : 1.3f) * Math.Min(1.25f, .45f + .22f * s); }      // in the sun's units: the full moon is .58, the sun 1.1; 5 burned out light walls close by
        public static float Flicker(float t, float seed)      // .7 to 1.3: a slow swell and two quick trembles
        {
            return 1f + .11f * (float)Math.Sin(t * 2.3f + seed) + .10f * (float)Math.Sin(t * 9.1f + seed * 1.7f) + .07f * (float)Math.Sin(t * 14.7f + seed * 2.9f);
        }

        // The engine burns when the vehicle has less than a sixth of its health left: 0 = no fire, 1 = about to blow up.
        public static float FireSize(float fire) { return fire <= 0f ? 0f : .62f + .38f * fire; }      // of the vehicle's smoke size
        public const float FireFrom = .67f;
        public static float EngineFire(float bad) { return bad < FireFrom ? 0f : Math.Min(1f, .4f + .6f * (bad - FireFrom) / (1f - FireFrom)); }

        // Grows all the way up. All live about as long, so the top stays closed, and the oldest stop climbing and shrink inside
        // the full-grown ones that overtake them: the column ends in its largest lumps, never in a point.
        static float Near(float n) { return Math.Max(-1.1f, Math.Min(1.1f, n)); }      // no stray lumps beside the cloud
        static void Climb(ref Puff p, float life, float size) { p.Life = life; p.StepTime = life; p.Size = size; p.Grow = life * 1.5f; p.Hold = 1f - Math.Max(.06f, Math.Min(.28f, size / (1.3f * p.Rise) / life)); p.Sinks = true; }

        // Signal smoke: the air drop picture's color and lumps, but thin and very tall, so a pilot sees it from far away
        // (Nick, 29 Dec: thinner than a smoke grenade's cloud, easily seen from a plane or helicopter). With s = 1 about
        // 100 m tall, 2 m wide at the foot and 8 m at the top, up after 12 s.
        public static void Signal(FxSim q, Ramp ramp, float x, float y, float z, float s, float dt, ref float carry)
        {
            for (int i = Due(q, ref carry, 14f, dt); i > 0; i--)
            {
                var p = Base(q, x + q.N() * .2f * s, y + .2f * s, z + q.N() * .2f * s);
                float a = q.R(0, 6.2832f), d = (float)Math.Sqrt(q.R(0f, 1f)) * 2f * s;
                const float slow = .28f;      // it drifts d metres out from its line, mostly on the way up
                p.Vx = (float)Math.Cos(a) * d * slow; p.Vz = (float)Math.Sin(a) * d * slow; p.Vy = 8.6f * s;
                p.Rise = q.R(7.4f, 8.2f) * s; p.Drag = slow; p.Wind = .9f; p.Spin = q.R(-14, 14);
                p.Curl = .8f * s; p.Ramp = ramp; p.Step0 = q.R(0f, .6f); p.Step1 = p.Step0 + .4f; p.Life = q.R(12f, 13.5f); p.StepTime = p.Life; p.Size = s * q.R(1.7f, 3.3f); p.Grow = 13f; p.Hold = .84f;
                q.Add(p);
            }
        }

        // A smoke grenade: a wide bank of white smoke, reach metres to each side, that hides what is in it.
        public static void Screen(FxSim q, Ramp ramp, float x, float y, float z, float reach, float dt, float age, ref float carry)
        {
            // The game's smoke grenade hides things within a second, so most of the bank is there at once and is then only kept up.
            for (int i = Due(q, ref carry, age < 1.2f ? 40f : 7f, dt); i > 0; i--)
            {
                float a = q.R(0, 6.2832f), d = (float)Math.Sqrt(q.R(0.02f, 1f)) * reach * .85f, dome = 1f - d * d / (reach * reach);
                var p = Base(q, x + (float)Math.Cos(a) * d * .15f, y + .3f, z + (float)Math.Sin(a) * d * .15f);
                float go = 1.9f;      // drag: it ends d metres out, and h metres up
                float h = q.R(.05f, .78f) * dome * reach;
                p.Vx = (float)Math.Cos(a) * d * .85f * go; p.Vz = (float)Math.Sin(a) * d * .85f * go; p.Vy = h * go; p.Drag = go; p.Rise = q.R(.02f, .10f); p.Wind = .12f; p.Spin = q.R(-22, 22); p.Curl = .32f;
                p.Ramp = ramp; p.Step0 = q.R(0f, .7f); p.Step1 = p.Step0 + .3f; p.Life = q.R(7f, 10f); p.StepTime = p.Life; p.Size = reach * q.R(.30f, .48f); p.Grow = 1.1f; p.Hold = .72f;
                q.Add(p);
            }
        }

        // One puff of a rocket's trail; the caller spaces them along the way.
        public static void Trail(FxSim q, float x, float y, float z, float s)
        {
            var p = Base(q, x + q.N() * .05f, y + q.N() * .05f, z + q.N() * .05f);
            p.Rise = .5f; p.Drag = 1f; p.Wind = .4f; p.Curl = .35f; p.Ramp = Ramp.Exhaust; p.Step1 = 1f; p.Life = q.R(1.1f, 1.8f); p.StepTime = p.Life; p.Size = s * q.R(.8f, 1.25f); p.Grow = .35f; p.Hold = .35f;
            q.Add(p);
        }
    }
}
