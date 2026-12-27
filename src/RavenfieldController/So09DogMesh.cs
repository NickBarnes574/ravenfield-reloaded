// SO-09 attack dog: the body and how it moves (pure, no Unity; tests/So09DogTests.cs). The game has no animal at all, so
// the dog is ours: a low-poly shepherd built here from rings around a skeleton, like the soldiers' role gear, and poses
// calculated from its speed. No model, animation or texture file from anyone else.
// Metres, x right, y up, z ahead, the ground under the middle of the dog is 0. Every bone is upright in the bind pose.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum DogPaint { Tan, TanDark, Black, Cream, Nose, Tongue, Eye, Harness, Strap, TeamBlue, TeamRed }
    internal enum DogMove { Stand, Sniff, Walk, Trot, Run, Sit, Bark, Bite, Dead }

    internal class DogPose
    {
        public readonly float[] X = new float[DogRig.Count], Y = new float[DogRig.Count], Z = new float[DogRig.Count];   // degrees, Unity's Euler
        public float Height, Lean;        // the pelvis: metres above or below the bind pose; roll on its side (dead)

        public static void Blend(DogPose a, DogPose b, float k, DogPose into)
        {
            for (int i = 0; i < DogRig.Count; i++)
            {
                into.X[i] = a.X[i] + (b.X[i] - a.X[i]) * k; into.Y[i] = a.Y[i] + (b.Y[i] - a.Y[i]) * k; into.Z[i] = a.Z[i] + (b.Z[i] - a.Z[i]) * k;
            }
            into.Height = a.Height + (b.Height - a.Height) * k; into.Lean = a.Lean + (b.Lean - a.Lean) * k;
        }
    }

    internal static class DogRig
    {
        public const int Pelvis = 0, Chest = 1, Neck = 2, Head = 3, Jaw = 4, Tail = 5, TailTip = 6, FrontL = 7, FrontR = 10, HindL = 13, HindR = 17, Count = 21;
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 0, 5, 1, 7, 8, 1, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19 };
        const float FX = 0.085f, HX = 0.085f;
        public static readonly V3[] At =
        {
            new V3(0, 0.60f, -0.30f), new V3(0, 0.61f, 0.00f), new V3(0, 0.63f, 0.27f), new V3(0, 0.86f, 0.43f), new V3(0, 0.835f, 0.49f),
            new V3(0, 0.62f, -0.44f), new V3(0, 0.45f, -0.56f),
            new V3(-FX, 0.50f, 0.25f), new V3(-FX, 0.36f, 0.17f), new V3(-FX, 0.09f, 0.20f),
            new V3(FX, 0.50f, 0.25f), new V3(FX, 0.36f, 0.17f), new V3(FX, 0.09f, 0.20f),
            new V3(-HX, 0.54f, -0.33f), new V3(-HX, 0.36f, -0.26f), new V3(-HX, 0.20f, -0.45f), new V3(-HX, 0.05f, -0.42f),
            new V3(HX, 0.54f, -0.33f), new V3(HX, 0.36f, -0.26f), new V3(HX, 0.20f, -0.45f), new V3(HX, 0.05f, -0.42f),
        };
    }

    internal class DogMesh
    {
        public readonly List<V3> V = new List<V3>(), N = new List<V3>();
        public readonly List<int> T = new List<int>(), B0 = new List<int>(), B1 = new List<int>();
        public readonly List<float> W0 = new List<float>();
        public readonly List<DogPaint> Paint = new List<DogPaint>();

        class Ring { public V3 C; public float Hw, Hh; public int A, B; public float W; public V3 R, U; }
        const int Sides = 10;

        void Put(V3 p, V3 n, DogPaint c, Ring r) { V.Add(p); N.Add(n); Paint.Add(c); B0.Add(r.A); B1.Add(r.B); W0.Add(r.W); }
        void Face(V3 a, V3 b, V3 c, Ring ra, Ring rb, Ring rc, DogPaint col)
        {
            var x = V3.Cross(b - a, c - a);
            if (x.Length < 1e-9f) return;
            int i = V.Count; var n = x.Unit;
            Put(a, n, col, ra); Put(b, n, col, rb); Put(c, n, col, rc);
            T.Add(i); T.Add(i + 1); T.Add(i + 2);
        }

        static Ring R(float y, float z, float hw, float hh, int a, int b = -1, float w = 1f, float x = 0f)
        {
            return new Ring { C = new V3(x, y, z), Hw = hw, Hh = hh, A = a, B = b < 0 ? a : b, W = w };
        }

        static V3 On(Ring r, int i)
        {
            double t = (i + 0.5) * Math.PI * 2 / Sides;
            return r.C + r.R * ((float)Math.Cos(t) * r.Hw) + r.U * ((float)Math.Sin(t) * r.Hh);
        }

        // Head and muzzle a little larger than life: it has to read as a shepherd from 50 m.
        const float HeadSize = 1.16f;
        void Enlarge(int from) { for (int i = from; i < V.Count; i++) V[i] = DogRig.At[DogRig.Head] + (V[i] - DogRig.At[DogRig.Head]) * HeadSize; }

        // A closed tube through the rings. paint(ring, height on the ring: -1 below to 1 above) colors each face.
        void Loft(IList<Ring> r, Func<int, float, DogPaint> paint)
        {
            for (int i = 0; i < r.Count; i++)
            {
                var d = (r[Math.Min(i + 1, r.Count - 1)].C - r[Math.Max(i - 1, 0)].C).Unit;
                r[i].R = new V3(1, 0, 0); r[i].U = V3.Cross(d, r[i].R);      // every tube lies along the middle plane, so rings never twist
            }
            for (int i = 0; i + 1 < r.Count; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int q = (s + 1) % Sides;
                    var c = paint(i, (float)Math.Sin((s + 1.0) * Math.PI * 2 / Sides));
                    V3 a = On(r[i], s), b = On(r[i], q), e = On(r[i + 1], q), f = On(r[i + 1], s);
                    Face(a, b, e, r[i], r[i], r[i + 1], c); Face(a, e, f, r[i], r[i + 1], r[i + 1], c);
                }
            Ring p = r[0], l = r[r.Count - 1];
            for (int s = 0; s < Sides; s++)
            {
                int q = (s + 1) % Sides; float h = (float)Math.Sin((s + 1.0) * Math.PI * 2 / Sides);
                Face(p.C, On(p, q), On(p, s), p, p, p, paint(0, h));
                Face(l.C, On(l, s), On(l, q), l, l, l, paint(r.Count - 2, h));
            }
        }

        void Box(V3 c, float sx, float sy, float sz, DogPaint col, int bone)
        {
            var r = new Ring { A = bone, B = bone, W = 1f };
            var p = new V3[8];
            for (int i = 0; i < 8; i++) p[i] = c + new V3((i & 1) == 0 ? -sx / 2 : sx / 2, (i & 2) == 0 ? -sy / 2 : sy / 2, (i & 4) == 0 ? -sz / 2 : sz / 2);
            foreach (var f in new[] { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 }, new[] { 2, 6, 7, 3 }, new[] { 0, 1, 5, 4 } })
            {
                Face(p[f[0]], p[f[1]], p[f[2]], r, r, r, col); Face(p[f[0]], p[f[2]], p[f[3]], r, r, r, col);
            }
        }

        // team 0 = Eagle blue, 1 = Raven red: the stripe on the harness.
        public static DogMesh Build(int team)
        {
            var m = new DogMesh();
            const int P = DogRig.Pelvis, C = DogRig.Chest, K = DogRig.Neck, H = DogRig.Head;
            // Trunk: rump, loin with a tucked belly, deep chest. Black saddle on top, tan sides, cream belly.
            m.Loft(new[]
            {
                R(0.605f, -0.475f, 0.045f, 0.055f, P), R(0.590f, -0.43f, 0.088f, 0.100f, P), R(0.580f, -0.33f, 0.112f, 0.128f, P), R(0.590f, -0.20f, 0.108f, 0.116f, P, C, 0.75f),
                R(0.595f, -0.07f, 0.104f, 0.112f, P, C, 0.4f), R(0.575f, 0.06f, 0.120f, 0.142f, C), R(0.565f, 0.18f, 0.128f, 0.162f, C), R(0.585f, 0.29f, 0.112f, 0.142f, C, K, 0.85f), R(0.620f, 0.36f, 0.070f, 0.092f, C, K, 0.6f),
            }, (i, h) => h > 0.45f ? DogPaint.Black : h > -0.3f ? (i < 2 ? DogPaint.TanDark : DogPaint.Tan) : i >= 5 ? DogPaint.TanDark : DogPaint.Cream);
            // Neck with a thick ruff.
            m.Loft(new[] { R(0.600f, 0.20f, 0.108f, 0.130f, C), R(0.690f, 0.30f, 0.104f, 0.132f, K, C, 0.7f), R(0.780f, 0.375f, 0.092f, 0.112f, K), R(0.860f, 0.43f, 0.076f, 0.086f, K, H, 0.4f) },
                (i, h) => h > 0.3f ? DogPaint.Black : h > -0.6f ? DogPaint.TanDark : DogPaint.Cream);
            int head = m.V.Count;
            // Skull, brow, muzzle with the dark mask.
            m.Loft(new[] { R(0.880f, 0.375f, 0.040f, 0.045f, H), R(0.888f, 0.41f, 0.072f, 0.070f, H), R(0.890f, 0.47f, 0.078f, 0.072f, H), R(0.882f, 0.53f, 0.064f, 0.060f, H), R(0.862f, 0.565f, 0.048f, 0.044f, H), R(0.856f, 0.64f, 0.041f, 0.037f, H), R(0.853f, 0.695f, 0.031f, 0.029f, H) },
                (i, h) => i >= 3 ? DogPaint.Black : h > 0.5f ? DogPaint.TanDark : DogPaint.Tan);
            m.Loft(new[] { R(0.838f, 0.47f, 0.040f, 0.022f, DogRig.Jaw), R(0.824f, 0.55f, 0.034f, 0.018f, DogRig.Jaw), R(0.822f, 0.63f, 0.027f, 0.014f, DogRig.Jaw), R(0.826f, 0.68f, 0.017f, 0.010f, DogRig.Jaw) },
                (i, h) => h > 0.5f && i > 0 ? DogPaint.Tongue : DogPaint.Black);
            m.Box(new V3(0, 0.868f, 0.706f), 0.030f, 0.022f, 0.022f, DogPaint.Nose, H);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(new V3(s * 0.052f, 0.905f, 0.532f), 0.022f, 0.018f, 0.018f, DogPaint.Eye, H);
                // Upright ears, a little forward.
                var ear = new Ring { A = H, B = H, W = 1f };
                V3 tip = new V3(s * 0.066f, 1.040f, 0.468f), a = new V3(s * 0.020f, 0.945f, 0.465f), b = new V3(s * 0.080f, 0.925f, 0.470f), c = new V3(s * 0.050f, 0.940f, 0.415f);
                if (s < 0) { var t = a; a = b; b = t; }
                m.Face(a, tip, b, ear, ear, ear, DogPaint.TanDark); m.Face(b, tip, a, ear, ear, ear, DogPaint.TanDark);
                m.Face(b, tip, c, ear, ear, ear, DogPaint.Black); m.Face(c, tip, a, ear, ear, ear, DogPaint.Black);
            }
            m.Enlarge(head);
            // Bushy tail, hanging.
            m.Loft(new[] { R(0.625f, -0.43f, 0.034f, 0.036f, DogRig.Tail, P, 0.6f), R(0.560f, -0.50f, 0.040f, 0.044f, DogRig.Tail), R(0.450f, -0.56f, 0.046f, 0.050f, DogRig.Tail, DogRig.TailTip, 0.5f), R(0.330f, -0.585f, 0.038f, 0.040f, DogRig.TailTip), R(0.230f, -0.560f, 0.012f, 0.012f, DogRig.TailTip) },
                (i, h) => h < -0.2f || i >= 2 ? DogPaint.Black : DogPaint.TanDark);
            foreach (int side in new[] { -1, 1 })
            {
                int f = side < 0 ? DogRig.FrontL : DogRig.FrontR, h = side < 0 ? DogRig.HindL : DogRig.HindR; float x = side * 0.085f;
                m.Loft(new[] { R(0.590f, 0.225f, 0.040f, 0.075f, f, C, 0.4f, x), R(0.500f, 0.225f, 0.046f, 0.074f, f, C, 0.85f, x), R(0.400f, 0.190f, 0.038f, 0.052f, f, f + 1, 0.7f, x), R(0.340f, 0.175f, 0.036f, 0.042f, f + 1, f, 0.8f, x), R(0.200f, 0.190f, 0.029f, 0.032f, f + 1, -1, 1f, x), R(0.095f, 0.200f, 0.030f, 0.032f, f + 1, f + 2, 0.5f, x), R(0.050f, 0.212f, 0.030f, 0.034f, f + 2, -1, 1f, x) },
                    (i, y) => i < 1 ? DogPaint.TanDark : DogPaint.Tan);
                m.Paw(x, 0.225f, f + 2);
                m.Loft(new[] { R(0.610f, -0.335f, 0.040f, 0.095f, h, P, 0.4f, x), R(0.510f, -0.320f, 0.052f, 0.108f, h, P, 0.85f, x), R(0.420f, -0.290f, 0.046f, 0.082f, h, -1, 1f, x), R(0.345f, -0.285f, 0.041f, 0.060f, h + 1, h, 0.7f, x), R(0.270f, -0.365f, 0.032f, 0.044f, h + 1, -1, 1f, x), R(0.205f, -0.440f, 0.028f, 0.038f, h + 1, h + 2, 0.5f, x), R(0.140f, -0.445f, 0.026f, 0.030f, h + 2, -1, 1f, x), R(0.055f, -0.425f, 0.030f, 0.033f, h + 2, h + 3, 0.5f, x) },
                    (i, y) => i < 2 ? DogPaint.TanDark : DogPaint.Tan);
                m.Paw(x, -0.400f, h + 3);
            }
            // Working harness: a vest around the chest with a handle and the team's stripe, so nobody takes it for a stray.
            m.Loft(new[] { R(0.578f, 0.035f, 0.128f, 0.150f, C), R(0.573f, 0.045f, 0.134f, 0.158f, C), R(0.566f, 0.185f, 0.138f, 0.172f, C), R(0.568f, 0.195f, 0.130f, 0.164f, C) },
                (i, h) => h < -0.75f ? DogPaint.Strap : DogPaint.Harness);
            m.Loft(new[] { R(0.572f, 0.090f, 0.138f, 0.163f, C), R(0.572f, 0.092f, 0.141f, 0.167f, C), R(0.569f, 0.124f, 0.142f, 0.170f, C), R(0.569f, 0.126f, 0.139f, 0.166f, C) },
                (i, h) => team == 1 ? DogPaint.TeamRed : team == 0 ? DogPaint.TeamBlue : DogPaint.Strap);
            m.Box(new V3(0, 0.762f, 0.105f), 0.022f, 0.014f, 0.110f, DogPaint.Strap, C);
            m.Box(new V3(0, 0.745f, 0.055f), 0.022f, 0.034f, 0.012f, DogPaint.Strap, C); m.Box(new V3(0, 0.745f, 0.155f), 0.022f, 0.034f, 0.012f, DogPaint.Strap, C);
            m.Loft(new[] { R(0.742f, 0.338f, 0.103f, 0.127f, K), R(0.762f, 0.355f, 0.100f, 0.123f, K) }, (i, h) => DogPaint.Strap);   // collar
            return m;
        }

        void Paw(float x, float z, int bone)
        {
            Loft(new[] { R(0.026f, z - 0.035f, 0.030f, 0.026f, bone, -1, 1f, x), R(0.028f, z + 0.015f, 0.037f, 0.028f, bone, -1, 1f, x), R(0.020f, z + 0.055f, 0.030f, 0.020f, bone, -1, 1f, x) }, (i, h) => DogPaint.Tan);
        }
    }

    internal static class DogAnim
    {
        const float Deg = 180f / (float)Math.PI;
        static float Sin(float turns) { return (float)Math.Sin(turns * Math.PI * 2); }
        static float Frac(float v) { return v - (float)Math.Floor(v); }
        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

        // Metres travelled in one full cycle of the legs, so the feet stay where they are put.
        public static float Stride(DogMove m) { return m == DogMove.Run ? 3.4f : m == DogMove.Trot ? 1.35f : 0.85f; }
        public static DogMove Gait(float speed) { return speed < 0.15f ? DogMove.Stand : speed < 1.7f ? DogMove.Walk : speed < 5f ? DogMove.Trot : DogMove.Run; }

        // Leg order: front left, front right, hind left, hind right.
        static readonly float[] WalkAt = { 0.25f, 0.75f, 0f, 0.5f }, TrotAt = { 0.5f, 0f, 0f, 0.5f }, RunAt = { 0.50f, 0.62f, 0f, 0.12f };

        // Angle that turns a bind direction (y, z) into another one, about the x axis (Unity: positive = nose down).
        static float Turn(float by, float bz, float y, float z) { return (float)(Math.Atan2(z, y) - Math.Atan2(bz, by)); }
        static float Wrap(float a) { while (a > Math.PI) a -= (float)Math.PI * 2; while (a < -Math.PI) a += (float)Math.PI * 2; return a; }

        // World rotation about x and position (y, z) of a bone, in the dog's own space.
        static void World(DogPose p, int bone, out float a, out float y, out float z)
        {
            if (bone == 0) { a = p.X[0] / Deg; y = DogRig.At[0].Y + p.Height; z = DogRig.At[0].Z; return; }
            int up = DogRig.Parent[bone]; float pa, py, pz; World(p, up, out pa, out py, out pz);
            float dy = DogRig.At[bone].Y - DogRig.At[up].Y, dz = DogRig.At[bone].Z - DogRig.At[up].Z;
            float c = (float)Math.Cos(pa), s = (float)Math.Sin(pa);
            y = py + dy * c - dz * s; z = pz + dy * s + dz * c; a = pa + p.X[bone] / Deg;
        }

        // Puts a foot at (y, z) in the dog's space; foot = how far the paw tips (degrees), pastern = lean of the hind foot bone.
        static void Reach(DogPose p, int leg, bool hind, float y, float z, float pastern, float foot)
        {
            float pa, hy, hz; World(p, leg, out pa, out hy, out hz);       // p.X[leg] is 0 here: pa is the parent's turn
            int mid = leg + 1, end = leg + 2;
            float ty = y, tz = z, lift = 0f;
            var A = DogRig.At;
            if (hind)
            {
                lift = pastern / Deg;                                       // the bone from the hock to the paw
                float by = A[leg + 2].Y - A[leg + 3].Y, bz = A[leg + 2].Z - A[leg + 3].Z, c = (float)Math.Cos(lift), s = (float)Math.Sin(lift);
                ty = y + by * c - bz * s; tz = z + by * s + bz * c;
            }
            float ay = A[mid].Y - A[leg].Y, az = A[mid].Z - A[leg].Z, by2 = A[end].Y - A[mid].Y, bz2 = A[end].Z - A[mid].Z;
            float l1 = (float)Math.Sqrt(ay * ay + az * az), l2 = (float)Math.Sqrt(by2 * by2 + bz2 * bz2);
            float dy = ty - hy, dz = tz - hz, d = Clamp((float)Math.Sqrt(dy * dy + dz * dz), Math.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.995f);
            float dir = (float)Math.Atan2(dz, dy), k = (float)Math.Acos(Clamp((l1 * l1 + d * d - l2 * l2) / (2 * l1 * d), -1f, 1f));
            // The elbow points back, the knee forward. Angles grow from up (y) toward ahead (z); a leg hangs at 180 degrees.
            float down = dir < 0 ? dir + (float)Math.PI * 2 : dir, first = hind ? down - k : down + k;
            float my = hy + (float)Math.Cos(first) * l1, mz = hz + (float)Math.Sin(first) * l1;
            float ey = hy + (float)Math.Cos(dir) * d, ez = hz + (float)Math.Sin(dir) * d;
            float w1 = Wrap(Turn(ay, az, my - hy, mz - hz)), w2 = Wrap(Turn(by2, bz2, ey - my, ez - mz));
            p.X[leg] = Wrap(w1 - pa) * Deg; p.X[mid] = Wrap(w2 - w1) * Deg;
            if (hind) { p.X[end] = Wrap(lift - w2) * Deg; p.X[leg + 3] = Wrap(foot / Deg - lift) * Deg; }
            else p.X[end] = Wrap(foot / Deg - w2) * Deg;
        }

        static void Feet(DogPose p, DogMove m, float cycle)
        {
            float duty = m == DogMove.Run ? 0.30f : m == DogMove.Trot ? 0.5f : 0.64f, half = Stride(m) * duty / 2f, up = m == DogMove.Run ? 0.17f : m == DogMove.Trot ? 0.10f : 0.07f;
            if (m == DogMove.Run) half *= 0.62f;                            // the body flies between steps
            var at = m == DogMove.Run ? RunAt : m == DogMove.Trot ? TrotAt : WalkAt;
            for (int i = 0; i < 4; i++)
            {
                bool hind = i >= 2; int leg = i == 0 ? DogRig.FrontL : i == 1 ? DogRig.FrontR : i == 2 ? DogRig.HindL : DogRig.HindR;
                var rest = DogRig.At[hind ? leg + 3 : leg + 2]; float f = Frac(cycle + at[i]), z, y = rest.Y, tip = 0f;
                if (f < duty) { float k = f / duty; z = half - 2f * half * k; tip = k > 0.75f ? (k - 0.75f) * 120f : 0f; y += tip * 0.0012f; }
                else { float k = (f - duty) / (1f - duty), e = k * k * (3f - 2f * k); z = -half + 2f * half * e; y += up * (float)Math.Sin(Math.PI * k); tip = 55f * (float)Math.Sin(Math.PI * Math.Min(1f, k * 1.25f)); }
                Reach(p, leg, hind, y, rest.Z + (hind ? 0.02f : 0.03f) + z, hind ? tip * 0.5f - z * 60f : 0f, tip);
            }
        }

        static void Stand(DogPose p, float back)
        {
            for (int i = 0; i < 4; i++)
            {
                bool hind = i >= 2; int leg = i == 0 ? DogRig.FrontL : i == 1 ? DogRig.FrontR : i == 2 ? DogRig.HindL : DogRig.HindR;
                var rest = DogRig.At[hind ? leg + 3 : leg + 2];
                Reach(p, leg, hind, rest.Y, rest.Z + (hind ? back : 0f), 0f, 0f);
            }
        }

        // cycle = turns of the legs (distance / Stride); t = seconds, for breathing, sniffing and the tail; k = 0..1 progress of a bite or death.
        public static void Pose(DogMove m, float cycle, float t, float k, DogPose p)
        {
            for (int i = 0; i < DogRig.Count; i++) p.X[i] = p.Y[i] = p.Z[i] = 0f;
            p.Height = p.Lean = 0f;
            float breath = Sin(t * 0.9f);
            switch (m)
            {
                case DogMove.Walk: case DogMove.Trot:
                    float bob = m == DogMove.Trot ? 0.016f : 0.008f;
                    p.Height = -0.015f + bob * Sin(cycle * 2f); p.Y[DogRig.Pelvis] = 3f * Sin(cycle); p.Y[DogRig.Chest] = -5f * Sin(cycle);
                    p.X[DogRig.Neck] = 14f + 3f * Sin(cycle * 2f); p.X[DogRig.Head] = -10f; p.X[DogRig.Tail] = 18f; p.Y[DogRig.Tail] = 14f * Sin(cycle); p.X[DogRig.TailTip] = 10f;
                    p.X[DogRig.Jaw] = m == DogMove.Trot ? 14f + 4f * Sin(t * 2.5f) : 3f;
                    Feet(p, m, cycle); break;
                case DogMove.Sniff:
                    p.Height = -0.045f; p.X[DogRig.Pelvis] = 5f; p.X[DogRig.Chest] = 8f; p.X[DogRig.Neck] = 78f + 5f * Sin(t * 0.7f); p.X[DogRig.Head] = -48f + 4f * Sin(t * 5f); p.Y[DogRig.Neck] = 13f * Sin(t * 0.55f);
                    p.X[DogRig.Tail] = 35f; p.Y[DogRig.Tail] = 22f * Sin(t * 1.6f);
                    Feet(p, DogMove.Walk, cycle); break;
                case DogMove.Run:
                    float flex = Sin(cycle + 0.08f);
                    p.Height = -0.055f + 0.035f * Sin(cycle + 0.3f); p.X[DogRig.Pelvis] = 6f * flex; p.X[DogRig.Chest] = -9f * flex;
                    p.X[DogRig.Neck] = 34f + 6f * flex; p.X[DogRig.Head] = -30f; p.X[DogRig.Jaw] = 16f; p.X[DogRig.Tail] = 68f + 8f * flex; p.X[DogRig.TailTip] = 12f;
                    Feet(p, m, cycle); break;
                case DogMove.Sit:
                    p.Height = -0.335f; p.X[DogRig.Pelvis] = -40f; p.X[DogRig.Chest] = -8f + breath; p.X[DogRig.Neck] = 34f; p.X[DogRig.Head] = 13f + 2f * breath; p.X[DogRig.Jaw] = 14f + 4f * Sin(t * 2.5f);
                    p.X[DogRig.Tail] = 98f; p.X[DogRig.TailTip] = 12f; p.Y[DogRig.Tail] = 10f * Sin(t * 1.2f);
                    foreach (int leg in new[] { DogRig.FrontL, DogRig.FrontR }) Reach(p, leg, false, DogRig.At[leg + 2].Y, 0.06f, 0f, 0f);
                    foreach (int leg in new[] { DogRig.HindL, DogRig.HindR }) Reach(p, leg, true, DogRig.At[leg + 3].Y, -0.10f, -72f, 0f);
                    break;
                case DogMove.Bark:
                    float woof = (float)Math.Pow(Math.Max(0f, Sin(t * 2.2f)), 0.6);
                    p.Height = -0.02f; p.X[DogRig.Pelvis] = 2f - 5f * woof; p.X[DogRig.Neck] = 6f - 16f * woof; p.X[DogRig.Head] = 2f - 8f * woof; p.X[DogRig.Jaw] = 34f * woof;
                    p.X[DogRig.Tail] = 72f; p.Y[DogRig.Tail] = 8f * Sin(t * 3f);
                    Stand(p, 0f); break;
                case DogMove.Bite:
                    float up = (float)Math.Sin(Math.PI * Clamp(k, 0f, 1f));
                    p.Height = 0.06f * up; p.X[DogRig.Pelvis] = -30f * up; p.X[DogRig.Neck] = 24f; p.X[DogRig.Head] = 4f - 14f * up; p.X[DogRig.Jaw] = k < 0.55f ? 42f * up : 6f; p.X[DogRig.Tail] = 60f;
                    Stand(p, 0f);
                    p.X[DogRig.FrontL] -= 45f * up; p.X[DogRig.FrontR] -= 60f * up; break;
                case DogMove.Dead:
                    // On its side, legs loose.
                    p.Lean = 88f * k; p.Height = -0.475f * k; p.X[DogRig.Neck] = 25f * k; p.X[DogRig.Head] = 8f * k; p.X[DogRig.Jaw] = 14f * k; p.X[DogRig.Tail] = 35f * k; p.X[DogRig.Chest] = 6f * k;
                    Stand(p, 0f);
                    p.X[DogRig.FrontL] -= 28f * k; p.X[DogRig.FrontR] -= 12f * k; p.X[DogRig.HindL] += 16f * k; p.X[DogRig.HindR] += 4f * k; break;
                default:
                    p.X[DogRig.Chest] = 0.8f * breath; p.X[DogRig.Neck] = 2f * Sin(t * 0.31f); p.Y[DogRig.Neck] = 16f * Sin(t * 0.17f); p.Y[DogRig.Head] = 10f * Sin(t * 0.23f); p.X[DogRig.Jaw] = 10f + 4f * Sin(t * 2.2f);
                    p.X[DogRig.Tail] = 8f; p.Y[DogRig.Tail] = 12f * Sin(t * 0.8f);
                    Stand(p, 0f); break;
            }
        }
    }
}
