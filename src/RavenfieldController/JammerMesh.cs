// The drone jammer and the planted C4 as low-poly models (Nick, 30 Dec 2026, about the first ones: "Maybe a bit more detail, but yeah
// looks really good"). Pure geometry in the gear's paint, metres, origin on the ground; the panel looks toward +z. The parts that move or
// go away are separate: the mast falls over, the ropes disappear. Placing and lamps: DroneJammers.cs. Tests: tests/JammerTests.cs.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal static class JammerMesh
    {
        public const float MastFoot = 1.09f, Top = 2.24f;              // the mast stands on the lid; the lamp's height on the mast
        public static readonly V3 ChargeLamp = new V3(0.082f, 0.034f, -0.062f);
        static readonly V3 Up = new V3(0, 1, 0), X = new V3(1, 0, 0), Z = new V3(0, 0, 1);
        static V3 P(float x, float y, float z) { return new V3(x, y, z); }
        static V3 Turn(V3 p, float degrees) { double a = degrees * Math.PI / 180; float s = (float)Math.Sin(a), c = (float)Math.Cos(a); return new V3(p.X * c + p.Z * s, p.Y, p.Z * c - p.X * s); }

        // ---------------------------------------------------------------- shapes
        static void Face(GearMesh m, V3 middle, V3 a, V3 b, V3 c, V3 d, GearPaint col)
        {
            if (V3.Dot(V3.Cross(c - a, d - b), (a + b + c + d) * 0.25f - middle) > 0f) m.Quad(a, b, c, d, col); else m.Quad(d, c, b, a, col);
        }
        // An upright box whose corners and upper edge are cut off.
        static void Block(GearMesh m, V3 c, float sx, float sy, float sz, float cut, GearPaint col)
        {
            Func<float, float, V3[]> ring = (y, inset) =>
            {
                float x = sx / 2f - inset, z = sz / 2f - inset;
                return new[] { c + P(x - cut, y, z), c + P(x, y, z - cut), c + P(x, y, cut - z), c + P(x - cut, y, -z), c + P(cut - x, y, -z), c + P(-x, y, cut - z), c + P(-x, y, z - cut), c + P(cut - x, y, z) };
            };
            var low = ring(-sy / 2f, 0f); var mid = ring(sy / 2f - cut, 0f); var top = ring(sy / 2f, cut * 0.8f); V3 roof = c + P(0f, sy / 2f, 0f), floor = c - P(0f, sy / 2f, 0f);
            for (int i = 0; i < 8; i++)
            {
                int k = (i + 1) % 8; Face(m, c, low[i], low[k], mid[k], mid[i], col); Face(m, c, mid[i], mid[k], top[k], top[i], col);
                m.Tri(roof, top[i], top[k], col); m.Tri(floor, low[k], low[i], col);
            }
        }
        static void Line(GearMesh m, float r, GearPaint col, params V3[] p) { for (int i = 0; i + 1 < p.Length; i++) m.Rod(p[i], p[i + 1], r, r, 6, col); }
        // A cable that hangs between two points.
        static void Cable(GearMesh m, V3 a, V3 b, float sag, float r, GearPaint col)
        {
            const int N = 7; var last = a;
            for (int i = 1; i <= N; i++) { float t = i / (float)N; var p = a + (b - a) * t - Up * (sag * 4f * t * (1f - t)); m.Rod(last, p, r, r, 6, col); last = p; }
        }
        // Slots of a vent, on a side that looks along `outward`.
        static void Vent(GearMesh m, V3 c, V3 along, V3 outward, float wide, float high, int slots)
        {
            var a = Axes.Look(outward, Up); m.Box(c, wide + 0.04f, high + 0.04f, 0.012f, a, GearPaint.Dark);
            for (int i = 0; i < slots; i++) m.Box(c + Up * (high * ((i + 0.5f) / slots - 0.5f)) + outward * 0.008f, wide, high / slots * 0.5f, 0.012f, a, GearPaint.Black);
        }
        static void Bolt(GearMesh m, V3 at, V3 outward, float r = 0.012f) { m.Rod(at, at + outward * 0.01f, r, r * 0.8f, 6, GearPaint.Metal); }

        // ---------------------------------------------------------------- the ground part
        public static GearMesh Base()
        {
            var m = new GearMesh();
            Cabinet(m); Panel(m); Generator(m);
            // From the generator into the side of the cabinet, and the earth wire with its spike.
            Cable(m, P(0.90f, 0.42f, 0.235f), P(0.57f, 0.36f, 0.16f), 0.16f, 0.016f, GearPaint.Black);
            Cable(m, P(0.90f, 0.34f, 0.235f), P(0.57f, 0.36f, 0.06f), 0.20f, 0.013f, GearPaint.Signal);
            Cable(m, P(-0.56f, 0.32f, -0.1f), P(-0.92f, 0.16f, -0.34f), 0.10f, 0.008f, GearPaint.Green);
            m.Rod(P(-0.92f, -0.1f, -0.34f), P(-0.92f, 0.2f, -0.34f), 0.012f, 0.012f, 6, GearPaint.Metal); m.Rod(P(-0.92f, 0.2f, -0.34f), P(-0.92f, 0.215f, -0.34f), 0.022f, 0.02f, 8, GearPaint.Metal);
            // Sandbags on the feet, so the wind doesn't take it.
            Bag(m, P(-0.40f, 0.08f, 0.50f), 8f); Bag(m, P(0.02f, 0.08f, 0.53f), -5f); Bag(m, P(-0.21f, 0.21f, 0.50f), 3f); Bag(m, P(-0.36f, 0.08f, -0.50f), -7f); Bag(m, P(0.10f, 0.08f, -0.52f), 5f);
            return m;
        }

        static void Bag(GearMesh m, V3 c, float turn)
        {
            var along = Turn(X, turn); var a = Axes.Look(Up, Turn(Z, turn));       // tapered up and down: a soft, full bag
            m.Box(c + Up * 0.035f, 0.40f, 0.23f, 0.07f, a, GearPaint.Tan, 0.80f); m.Box(c - Up * 0.035f, 0.40f, 0.23f, 0.07f, Axes.Look(Up * -1f, Turn(Z, turn)), GearPaint.Tan, 0.88f);
            foreach (float s in new[] { 1f, -1f }) m.Box(c + along * (s * 0.205f), 0.05f, 0.12f, 0.025f, a, GearPaint.Brown);
        }

        static void Cabinet(GearMesh m)
        {
            Block(m, P(0f, 0.61f, 0f), 1.1f, 0.78f, 0.7f, 0.035f, GearPaint.Dark);
            // Lid with a rubber seal, stiffening ribs and the plate the mast stands on.
            m.Box(P(0f, 0.985f, 0f), 1.12f, 0.02f, 0.72f, GearPaint.Black); Block(m, P(0f, 1.025f, 0f), 1.16f, 0.07f, 0.76f, 0.025f, GearPaint.Dark);
            foreach (float x in new[] { -0.44f, -0.3f, 0.3f, 0.44f }) m.Box(P(x, 1.063f, 0f), 0.045f, 0.012f, 0.56f, GearPaint.Black);
            m.Rod(P(0f, 1.055f, 0f), P(0f, 1.085f, 0f), 0.17f, 0.155f, 12, GearPaint.Metal);
            for (int i = 0; i < 6; i++) Bolt(m, P(0f, 1.076f, 0f) + Turn(X * 0.13f, i * 60f), Up);
            // Steel corners.
            foreach (float x in new[] { 1f, -1f }) foreach (float z in new[] { 1f, -1f }) foreach (float y in new[] { 0.27f, 0.93f })
            {
                m.Box(P(x * 0.515f, y, z * 0.352f), 0.075f, 0.075f, 0.012f, GearPaint.Metal); m.Box(P(x * 0.552f, y, z * 0.315f), 0.012f, 0.075f, 0.075f, GearPaint.Metal);
            }
            // Latches in front, hinges behind.
            foreach (float x in new[] { -0.36f, 0.36f })
            {
                m.Box(P(x, 0.95f, 0.362f), 0.075f, 0.09f, 0.02f, GearPaint.Metal); m.Box(P(x, 0.985f, 0.38f), 0.045f, 0.05f, 0.02f, GearPaint.Black);
                m.Rod(P(x - 0.06f, 0.985f, -0.37f), P(x + 0.06f, 0.985f, -0.37f), 0.018f, 0.018f, 8, GearPaint.Metal);
            }
            // Sides: a folding handle, a vent, plugs on the right where the generator's cables go in.
            foreach (float s in new[] { 1f, -1f })
            {
                float x = s * 0.55f; var o = X * s;
                Line(m, 0.013f, GearPaint.Metal, P(x, 0.80f, -0.14f), P(x + s * 0.055f, 0.80f, -0.14f), P(x + s * 0.055f, 0.80f, 0.14f), P(x, 0.80f, 0.14f));
                foreach (float z in new[] { -0.14f, 0.14f }) m.Box(P(x, 0.80f, z), 0.02f, 0.07f, 0.05f, GearPaint.Metal);
                Vent(m, P(x + s * 0.004f, 0.58f, -0.06f), Z, o, 0.34f, 0.20f, 5);
            }
            m.Box(P(0.556f, 0.36f, 0.11f), 0.014f, 0.09f, 0.20f, GearPaint.Metal); foreach (float z in new[] { 0.16f, 0.06f }) m.Rod(P(0.556f, 0.36f, z), P(0.60f, 0.36f, z), 0.028f, 0.024f, 8, GearPaint.Black);
            // Behind: cooling ribs and two fans.
            for (int i = 0; i < 9; i++) m.Box(P(-0.44f + i * 0.045f, 0.62f, -0.37f), 0.014f, 0.46f, 0.05f, GearPaint.Black);
            foreach (float y in new[] { 0.48f, 0.76f })
            {
                m.Box(P(0.25f, y, -0.356f), 0.25f, 0.25f, 0.014f, GearPaint.Metal); m.Rod(P(0.25f, y, -0.362f), P(0.25f, y, -0.372f), 0.108f, 0.108f, 14, GearPaint.Black);
                for (int i = 0; i < 3; i++) { double a = i * Math.PI / 3; var d = P((float)Math.Cos(a), (float)Math.Sin(a), 0f) * 0.11f; m.Rod(P(0.25f, y, -0.376f) - d, P(0.25f, y, -0.376f) + d, 0.005f, 0.005f, 4, GearPaint.Metal); }
                m.Rod(P(0.25f, y, -0.37f), P(0.25f, y, -0.385f), 0.03f, 0.025f, 8, GearPaint.Metal);
            }
            // Legs with round feet and a cross brace on each end.
            foreach (float x in new[] { 0.46f, -0.46f })
            {
                foreach (float z in new[] { 0.26f, -0.26f })
                {
                    m.Rod(P(x, 0.03f, z), P(x, 0.24f, z), 0.028f, 0.028f, 8, GearPaint.Metal); m.Rod(P(x, 0.13f, z), P(x, 0.24f, z), 0.038f, 0.038f, 8, GearPaint.Dark);
                    m.Rod(P(x, -0.02f, z), P(x, 0.035f, z), 0.085f, 0.06f, 10, GearPaint.Metal);
                }
                Line(m, 0.009f, GearPaint.Metal, P(x, 0.06f, 0.26f), P(x, 0.22f, -0.26f)); Line(m, 0.009f, GearPaint.Metal, P(x, 0.06f, -0.26f), P(x, 0.22f, 0.26f));
            }
        }

        // The front: a recessed panel with a screen, a row of level meters, switches, knobs and the antenna plugs.
        static void Panel(GearMesh m)
        {
            const float z = 0.352f; m.Box(P(0f, 0.63f, z), 0.86f, 0.52f, 0.014f, GearPaint.Black);
            foreach (float y in new[] { 0.375f, 0.885f }) m.Box(P(0f, y, z + 0.012f), 0.90f, 0.03f, 0.035f, GearPaint.Metal);
            foreach (float x in new[] { -0.435f, 0.435f }) m.Box(P(x, 0.63f, z + 0.012f), 0.03f, 0.54f, 0.035f, GearPaint.Metal);
            // Screen with a spectrum on it: the bars are what it drowns out.
            m.Box(P(-0.21f, 0.73f, z + 0.012f), 0.36f, 0.24f, 0.02f, GearPaint.Dark); m.Box(P(-0.21f, 0.735f, z + 0.024f), 0.31f, 0.18f, 0.006f, GearPaint.Glass);
            var bars = new[] { 0.03f, 0.05f, 0.04f, 0.11f, 0.14f, 0.12f, 0.06f, 0.04f, 0.09f, 0.05f };
            for (int i = 0; i < bars.Length; i++) m.Box(P(-0.336f + i * 0.028f, 0.655f + bars[i] / 2f, z + 0.029f), 0.016f, bars[i], 0.004f, i > 2 && i < 6 ? GearPaint.Signal : GearPaint.Green);
            // Four channels: a name plate, a meter and a switch each, one per antenna.
            for (int i = 0; i < 4; i++)
            {
                float x = 0.065f + i * 0.095f; m.Box(P(x, 0.735f, z + 0.012f), 0.08f, 0.24f, 0.014f, GearPaint.Dark); m.Box(P(x, 0.835f, z + 0.021f), 0.05f, 0.018f, 0.004f, GearPaint.White);
                for (int k = 0; k < 5; k++) m.Box(P(x, 0.725f + k * 0.019f, z + 0.021f), 0.04f, 0.011f, 0.006f, k == 4 ? GearPaint.Signal : k < 3 + i % 2 ? GearPaint.Green : GearPaint.Black);
                m.Rod(P(x, 0.665f, z + 0.018f), P(x, 0.665f, z + 0.026f), 0.017f, 0.017f, 8, GearPaint.Metal); m.Rod(P(x, 0.665f, z + 0.024f), P(x, 0.683f, z + 0.052f), 0.006f, 0.008f, 6, GearPaint.Metal);
            }
            // Below: knobs, the main switch under its guard, the antenna plugs.
            for (int i = 0; i < 3; i++)
            {
                float x = -0.35f + i * 0.085f; m.Rod(P(x, 0.545f, z + 0.005f), P(x, 0.545f, z + 0.014f), 0.034f, 0.034f, 12, GearPaint.Metal); m.Rod(P(x, 0.545f, z + 0.012f), P(x, 0.545f, z + 0.045f), 0.026f, 0.021f, 10, GearPaint.Dark);
                m.Box(P(x, 0.557f, z + 0.047f), 0.005f, 0.02f, 0.004f, GearPaint.White);
            }
            m.Box(P(-0.085f, 0.545f, z + 0.012f), 0.09f, 0.09f, 0.014f, GearPaint.Metal); m.Box(P(-0.085f, 0.555f, z + 0.034f), 0.045f, 0.06f, 0.035f, GearPaint.Signal);
            for (int i = 0; i < 4; i++) { float x = 0.065f + i * 0.095f; m.Rod(P(x, 0.545f, z), P(x, 0.545f, z + 0.03f), 0.026f, 0.026f, 8, GearPaint.Metal); m.Rod(P(x, 0.545f, z + 0.03f), P(x, 0.545f, z + 0.065f), 0.02f, 0.017f, 8, GearPaint.Black); }
            // The four antenna leads run along the bottom to the left and up to the lid.
            for (int i = 0; i < 4; i++)
            {
                float x = 0.065f + i * 0.095f, y = 0.47f - i * 0.018f, r = 0.0075f;
                Line(m, r, GearPaint.Black, P(x, 0.545f, z + 0.06f), P(x, y, z + 0.05f), P(-0.47f - i * 0.018f, y, z + 0.05f), P(-0.47f - i * 0.018f, 1.02f, z + 0.05f), P(-0.40f - i * 0.018f, 1.085f, z - 0.02f), P(-0.05f, 1.09f, 0.10f - i * 0.02f));
            }
            m.Box(P(-0.488f, 0.80f, z + 0.045f), 0.09f, 0.03f, 0.03f, GearPaint.Metal);     // clip that holds them
            // Warning plate with slanted stripes.
            m.Box(P(0.20f, 0.305f, z + 0.002f), 0.40f, 0.045f, 0.012f, GearPaint.Signal); for (int i = 0; i < 7; i++) m.Box(P(0.035f + i * 0.055f, 0.305f, z + 0.009f), 0.02f, 0.046f, 0.004f, Slant, GearPaint.Black);
            foreach (float x in new[] { -0.41f, 0.41f }) foreach (float y in new[] { 0.40f, 0.86f }) Bolt(m, P(x, y, z + 0.005f), Z);
        }
        static Axes Slant { get { var r = P(0.94f, 0.34f, 0f).Unit; return new Axes { R = r, U = V3.Cross(Z, r), F = Z }; } }

        // A field generator: engine and alternator in a tube frame, the tank on top.
        static void Generator(GearMesh m)
        {
            const float x = 1.06f; var no = GearPaint.Metal;
            foreach (float z in new[] { -0.25f, 0.25f })
            {
                Line(m, 0.018f, GearPaint.Dark, P(x - 0.32f, 0.06f, z), P(x + 0.32f, 0.06f, z), P(x + 0.32f, 0.58f, z), P(x - 0.32f, 0.58f, z), P(x - 0.32f, 0.06f, z));
                foreach (float s in new[] { 0.26f, -0.26f }) m.Rod(P(x + s, -0.02f, z), P(x + s, 0.05f, z), 0.035f, 0.03f, 8, GearPaint.Black);
            }
            foreach (float s in new[] { 0.32f, -0.32f }) foreach (float y in new[] { 0.06f, 0.58f }) Line(m, 0.018f, GearPaint.Dark, P(x + s, y, -0.25f), P(x + s, y, 0.25f));
            Block(m, P(x, 0.525f, 0f), 0.52f, 0.15f, 0.40f, 0.03f, GearPaint.OliveDark);                          // tank
            m.Rod(P(x - 0.12f, 0.59f, 0f), P(x - 0.12f, 0.625f, 0f), 0.045f, 0.04f, 10, GearPaint.Black); m.Box(P(x + 0.10f, 0.603f, 0f), 0.09f, 0.008f, 0.05f, GearPaint.White);
            m.Rod(P(x - 0.26f, 0.25f, 0f), P(x - 0.02f, 0.25f, 0f), 0.145f, 0.145f, 14, GearPaint.Dark); for (int i = 0; i < 4; i++) m.Rod(P(x - 0.235f + i * 0.055f, 0.25f, 0f), P(x - 0.215f + i * 0.055f, 0.25f, 0f), 0.153f, 0.153f, 14, GearPaint.Black);   // alternator
            m.Box(P(x + 0.12f, 0.23f, 0f), 0.24f, 0.28f, 0.26f, GearPaint.OliveDark); for (int i = 0; i < 6; i++) m.Box(P(x + 0.12f, 0.29f + i * 0.025f, 0f), 0.27f, 0.010f, 0.30f, no);      // engine with its cooling fins
            m.Rod(P(x + 0.25f, 0.22f, 0f), P(x + 0.285f, 0.22f, 0f), 0.11f, 0.10f, 14, GearPaint.Black); m.Rod(P(x + 0.285f, 0.22f, 0f), P(x + 0.30f, 0.22f, 0f), 0.05f, 0.045f, 10, no);   // starter
            m.Box(P(x + 0.30f, 0.30f, 0.05f), 0.02f, 0.02f, 0.07f, GearPaint.Signal);
            Line(m, 0.018f, GearPaint.Brown, P(x + 0.18f, 0.32f, -0.13f), P(x + 0.18f, 0.32f, -0.20f), P(x + 0.18f, 0.44f, -0.20f));
            m.Rod(P(x + 0.18f, 0.40f, -0.215f), P(x + 0.18f, 0.68f, -0.215f), 0.045f, 0.045f, 10, GearPaint.Brown); m.Rod(P(x + 0.18f, 0.68f, -0.215f), P(x + 0.18f, 0.78f, -0.215f), 0.02f, 0.02f, 8, GearPaint.Black); m.Rod(P(x + 0.18f, 0.775f, -0.215f), P(x + 0.215f, 0.80f, -0.215f), 0.022f, 0.022f, 8, GearPaint.Black);   // exhaust
            // Its own small panel toward the front.
            m.Box(P(x - 0.10f, 0.36f, 0.225f), 0.30f, 0.18f, 0.03f, GearPaint.Dark); m.Rod(P(x - 0.02f, 0.39f, 0.238f), P(x - 0.02f, 0.39f, 0.25f), 0.032f, 0.032f, 12, GearPaint.White); m.Box(P(x - 0.015f, 0.397f, 0.251f), 0.005f, 0.028f, 0.004f, GearPaint.Black);
            foreach (float y in new[] { 0.42f, 0.34f }) m.Rod(P(0.90f, y, 0.235f), P(0.90f, y, 0.262f), 0.024f, 0.022f, 8, GearPaint.Black);
            m.Box(P(x - 0.02f, 0.315f, 0.243f), 0.05f, 0.03f, 0.012f, GearPaint.Signal);
        }

        // ---------------------------------------------------------------- the mast, from its foot up
        public static GearMesh Mast()
        {
            var m = new GearMesh();
            // Three tubes that slide into each other, each held by a clamp.
            var y = new[] { 0f, 0.62f, 1.16f, 2.12f }; var r = new[] { 0.062f, 0.050f, 0.038f };
            for (int i = 0; i < 3; i++)
            {
                m.Rod(P(0f, y[i], 0f), P(0f, y[i + 1], 0f), r[i], r[i], 12, i == 1 ? GearPaint.Metal : GearPaint.Dark); if (i == 0) continue;
                m.Rod(P(0f, y[i] - 0.05f, 0f), P(0f, y[i] + 0.02f, 0f), r[i - 1] + 0.012f, r[i - 1] + 0.012f, 12, GearPaint.Black);
                m.Rod(P(0.05f, y[i] - 0.015f, 0f), P(0.13f, y[i] - 0.015f, 0f), 0.009f, 0.009f, 6, GearPaint.Metal); m.Rod(P(0.13f, y[i] - 0.015f, 0f), P(0.15f, y[i] - 0.015f, 0f), 0.02f, 0.02f, 8, GearPaint.Black);
            }
            m.Rod(P(0f, 0f, 0f), P(0f, 0.07f, 0f), 0.10f, 0.075f, 12, GearPaint.Black);
            m.Rod(P(0f, RopeHigh - 0.02f, 0f), P(0f, RopeHigh + 0.02f, 0f), 0.075f, 0.075f, 12, GearPaint.Metal);            // ring for the ropes
            // The leads wind up the mast to the splitter box.
            for (int k = 0; k < 2; k++)
            {
                var last = Turn(P(0.074f, 0.02f, 0f), k * 180f);
                for (int i = 1; i <= 22; i++) { float h = 0.02f + i * 0.052f; var p = Turn(P(h < 0.62f ? 0.07f : 0.058f, h, 0f), k * 180f + i * 33f); m.Rod(last, p, 0.008f, 0.008f, 5, GearPaint.Black); last = p; }
            }
            m.Box(P(0f, 1.20f, 0f), 0.17f, 0.10f, 0.17f, GearPaint.Dark); m.Box(P(0f, 1.255f, 0f), 0.19f, 0.014f, 0.19f, GearPaint.Black);
            for (int i = 0; i < 4; i++) Antenna(m, i * 90f);
            // Two thin rods between the flat antennas, and the cage around the lamp.
            foreach (float a in new[] { 45f, 225f })
            {
                var foot = Turn(P(0f, 1.98f, 0.10f), a); Line(m, 0.01f, GearPaint.Metal, P(0f, 1.98f, 0f), foot); m.Rod(foot, foot + Up * 0.05f, 0.016f, 0.012f, 8, GearPaint.Black); m.Rod(foot + Up * 0.05f, foot + Up * 0.52f, 0.006f, 0.0035f, 5, GearPaint.Black);
            }
            m.Rod(P(0f, 2.12f, 0f), P(0f, 2.165f, 0f), 0.065f, 0.055f, 12, GearPaint.Black);
            for (int i = 0; i < 4; i++) Line(m, 0.005f, GearPaint.Metal, Turn(P(0.06f, 2.15f, 0f), i * 90f + 45f), Turn(P(0.085f, Top, 0f), i * 90f + 45f), Turn(P(0.055f, Top + 0.08f, 0f), i * 90f + 45f), P(0f, Top + 0.095f, 0f));
            return m;
        }

        // A flat antenna: housing, frame, ribs, and two arms that hold it at the mast.
        static void Antenna(GearMesh m, float turn)
        {
            Func<float, float, float, V3> at = (x, y, z) => Turn(P(x, y, z), turn); var a = new Axes { R = Turn(X, turn), U = Up, F = Turn(Z, turn) };
            m.Box(at(0f, 1.62f, 0.235f), 0.29f, 0.78f, 0.045f, a, GearPaint.Dark); m.Box(at(0f, 1.62f, 0.272f), 0.27f, 0.75f, 0.035f, a, GearPaint.Olive, 0.90f);
            foreach (float s in new[] { 1f, -1f }) { m.Box(at(s * 0.15f, 1.62f, 0.24f), 0.018f, 0.82f, 0.07f, a, GearPaint.Black); m.Box(at(0f, 1.62f + s * 0.40f, 0.24f), 0.31f, 0.018f, 0.07f, a, GearPaint.Black); }
            foreach (float y in new[] { 1.42f, 1.62f, 1.82f }) m.Box(at(0f, y, 0.291f), 0.20f, 0.012f, 0.008f, a, GearPaint.Dark);
            m.Box(at(0f, 1.94f, 0.289f), 0.09f, 0.035f, 0.006f, a, GearPaint.Signal);
            foreach (float y in new[] { 1.40f, 1.84f })
            {
                m.Rod(at(0f, y - 0.03f, 0f), at(0f, y + 0.03f, 0f), 0.05f, 0.05f, 10, GearPaint.Metal);
                foreach (float s in new[] { 1f, -1f }) Line(m, 0.009f, GearPaint.Metal, at(s * 0.03f, y, 0.03f), at(s * 0.07f, y, 0.215f));
                m.Box(at(0f, y, 0.212f), 0.19f, 0.04f, 0.014f, a, GearPaint.Metal);
            }
            // Its lead, with a drip loop under the housing.
            Cable(m, at(0f, 1.215f, 0.08f), at(0.06f, 1.24f, 0.235f), 0.06f, 0.008f, GearPaint.Black); m.Rod(at(0.06f, 1.19f, 0.235f), at(0.06f, 1.25f, 0.235f), 0.014f, 0.014f, 8, GearPaint.Metal);
        }

        // ---------------------------------------------------------------- the ropes
        public const float RopeHigh = 0.95f, StakeOut = 1.45f;          // stakes stay inside the ground that was checked (JammerModel.Ring)
        public static GearMesh Ropes()
        {
            var m = new GearMesh();
            foreach (float a in new[] { 150f, 215f, 290f })             // clear of the panel and of the generator
            {
                var from = Turn(P(0f, MastFoot + RopeHigh, 0.075f), a); var stake = Turn(P(0f, 0.09f, StakeOut), a); var to = stake - from;
                m.Rod(from, stake, 0.006f, 0.006f, 4, GearPaint.Tan); m.Rod(from + to * 0.72f, from + to * 0.80f, 0.014f, 0.014f, 6, GearPaint.Metal);
                m.Rod(Turn(P(0f, -0.18f, StakeOut - 0.10f), a), Turn(P(0f, 0.13f, StakeOut + 0.02f), a), 0.008f, 0.014f, 6, GearPaint.Metal);
                m.Box(from + to * 0.55f, 0.05f, 0.09f, 0.004f, Axes.Look(Turn(X, a), Up), GearPaint.Signal);       // so nobody trips over it
            }
            return m;
        }

        // ---------------------------------------------------------------- the C4 on its target: -z looks at whoever planted it
        public static GearMesh Charge()
        {
            var m = new GearMesh();
            foreach (float x in new[] { -0.066f, 0.066f }) { m.Box(P(x, 0f, 0f), 0.126f, 0.16f, 0.07f, GearPaint.Tan); m.Box(P(x, -0.045f, -0.036f), 0.09f, 0.03f, 0.004f, GearPaint.White); m.Box(P(x, -0.041f, -0.0385f), 0.07f, 0.005f, 0.003f, GearPaint.Black); m.Box(P(x, -0.051f, -0.0385f), 0.05f, 0.005f, 0.003f, GearPaint.Black); }
            foreach (float y in new[] { -0.012f, 0.066f }) m.Box(P(0f, y, 0f), 0.27f, 0.02f, 0.078f, GearPaint.Black);
            foreach (float x in new[] { 1f, -1f }) m.Box(P(x * 0.125f, 0f, 0.03f), 0.04f, 0.185f, 0.02f, GearPaint.Dark);                      // magnets
            m.Box(P(0.02f, 0.027f, -0.046f), 0.17f, 0.075f, 0.026f, GearPaint.Dark); m.Box(P(-0.012f, 0.032f, -0.060f), 0.085f, 0.042f, 0.006f, GearPaint.Black);
            for (int i = 0; i < 4; i++) m.Box(P(-0.042f + i * 0.02f, 0.032f, -0.064f), 0.012f, 0.026f, 0.003f, GearPaint.Signal);                  // the count
            foreach (float y in new[] { 0.045f, 0.018f }) m.Rod(P(0.082f, y - 0.011f, -0.058f), P(0.082f, y - 0.011f, -0.064f), 0.008f, 0.007f, 6, GearPaint.Metal);
            // Two detonators and their wires.
            int n = 0; foreach (float x in new[] { -0.085f, 0.05f })
            {
                m.Rod(P(x, 0.075f, -0.01f), P(x, 0.115f, -0.01f), 0.009f, 0.009f, 8, GearPaint.Metal); Line(m, 0.004f, n++ == 0 ? GearPaint.Signal : GearPaint.Green, P(x, 0.115f, -0.01f), P(x + 0.012f, 0.132f, -0.028f), P(x + 0.024f, 0.10f, -0.05f), P(x + 0.03f, 0.06f, -0.05f));
            }
            return m;
        }
    }
}
