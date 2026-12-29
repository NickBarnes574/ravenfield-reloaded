// Low-poly muzzle flashes and tracers (Nick, 29 Dec 2026: the game's own "look really bad"). Pure shapes, no Unity;
// GunFx.cs shows them. What the pictures show (sources in docs/EXPLOSION_LOOKS.md):
//   - Battlefield 6: a ragged burst, nearly white, only its edge is warm; Modern Warfare and Cold War: three to five
//     prongs that stand out around the front sight when aiming;
//   - what sits on the muzzle decides the shape: a flash hider leaves small prongs, a brake throws a large burst to the
//     sides, a .50 makes a ball as large as a man;
//   - loose bits fly ahead of the flame; it lasts one or two frames and never looks the same twice;
//   - tracers are thin, long, straight lines with a brighter head.
// Metres; the muzzle is at 0, the barrel points along +z. The colors are tiles of the effects' own paint (FxPaint).
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum GunFlash { Pistol, Rifle, MachineGun, Sniper, Shotgun, Heavy, Cannon }

    internal sealed class GunMesh
    {
        public readonly List<V3> V = new List<V3>(); public readonly List<float> Tone = new List<float>(); public readonly List<int> Tile = new List<int>();    // three corners, one tone, one tile per face
        public int Faces { get { return Tile.Count; } }
        public float Reach { get { float z = 0f; foreach (var v in V) z = Math.Max(z, v.Z); return z; } }

        void Face(V3 a, V3 b, V3 c, V3 inside, int tile, Random r)
        {
            var n = V3.Cross(b - a, c - a); if (V3.Dot(n, a - inside) < 0f) { var t = b; b = c; c = t; }
            V.Add(a); V.Add(b); V.Add(c); Tile.Add(tile); Tone.Add((float)r.NextDouble());
        }

        // A tongue of flame: a crooked spindle from `from` along `dir`, `len` long, `wide` thick at its belly; nearly white at
        // the root (`Ramp.Flash` step), `Ramp.Blast` step `tip` at the point.
        public void Tongue(V3 from, V3 dir, float len, float wide, float root, float tip, int sides, Random r)
        {
            dir = dir.Unit; V3 side = V3.Cross(dir, Math.Abs(dir.Y) < .9f ? new V3(0, 1, 0) : new V3(1, 0, 0)).Unit, up = V3.Cross(side, dir);
            float belly = .26f + .12f * (float)r.NextDouble(), turn = (float)r.NextDouble() * 6.283f;
            V3 end = from + dir * len + side * (((float)r.NextDouble() - .5f) * wide * .9f) + up * (((float)r.NextDouble() - .5f) * wide * .9f), mid = from + dir * (len * belly);
            var ring = new V3[sides]; var neck = new V3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = turn + i * 6.2832f / sides, d = wide * .5f * (.75f + .5f * (float)r.NextDouble()); var o = side * (float)Math.Cos(a) + up * (float)Math.Sin(a);
                ring[i] = mid + o * d + dir * (len * .10f * ((float)r.NextDouble() - .5f)); neck[i] = mid + dir * (len * .34f) + o * (d * .55f);
            }
            int t0 = FxPaint.Tile(Ramp.Flash, root), t1 = FxPaint.Tile(Ramp.Blast, .04f + tip * .35f), t2 = FxPaint.Tile(Ramp.Blast, tip);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Face(from, ring[i], ring[j], mid, t0, r); Face(ring[i], neck[i], neck[j], mid, t1, r); Face(ring[i], neck[j], ring[j], mid, t1, r); Face(neck[i], end, neck[j], mid, t2, r);
            }
        }

        // The burst itself: an uneven lump, nearly white, warmer towards its edge; `long_` stretches it along the barrel.
        public void Burst(V3 at, float radius, float long_, int seed, Random r)
        {
            var l = FxMesh.Lump(seed, .34f, 1f);
            for (int i = 0; i < l.V.Length; i += 3)
            {
                V3 a = Fit(l.V[i], at, radius, long_), b = Fit(l.V[i + 1], at, radius, long_), c = Fit(l.V[i + 2], at, radius, long_); float far = ((l.V[i] + l.V[i + 1] + l.V[i + 2]) * (1f / 3f)).Length;
                Face(a, b, c, at, far > 1.05f ? FxPaint.Tile(Ramp.Blast, .10f) : FxPaint.Tile(Ramp.Flash, far > .9f ? .5f : .1f), r);
            }
        }
        static V3 Fit(V3 v, V3 at, float radius, float long_) { return new V3(at.X + v.X * radius, at.Y + v.Y * radius, at.Z + v.Z * radius * long_); }

        // Loose bits ahead of the flame.
        public void Bits(int n, float near, float far, float wide, float size, Random r)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (float)r.NextDouble() * 6.283f, z = near + (far - near) * (float)r.NextDouble(), d = wide * (float)Math.Sqrt(r.NextDouble()) * z / far; var from = new V3((float)Math.Cos(a) * d, (float)Math.Sin(a) * d, z);
                Tongue(from, new V3(from.X, from.Y, z * 1.4f), size * (1.6f + 1.6f * (float)r.NextDouble()), size * .55f, .6f, .30f, 3, r);
            }
        }
    }

    internal static class GunFxModel
    {
        public const int Variants = 4;

        // How long a flash stands, seconds: about two frames, the cannon a little more.
        public static float Life(GunFlash k) { return k == GunFlash.Cannon ? .10f : k == GunFlash.Heavy || k == GunFlash.Sniper || k == GunFlash.Shotgun ? .055f : .042f; }

        public static GunMesh Flash(GunFlash k, int variant)
        {
            var r = new Random((int)k * 101 + variant * 17 + 3); var m = new GunMesh(); V3 o = new V3(0, 0, 0), ahead = new V3(0, 0, 1);
            Func<float, float, float> R = (a, b) => a + (b - a) * (float)r.NextDouble();
            // prongs: n tongues around the barrel, leaning `lean` outwards (0 = straight ahead, 1 = sideways)
            Action<int, float, float, float, float> prongs = (n, lean, len, wide, tip) =>
            {
                float t = R(0, 6.283f);
                for (int i = 0; i < n; i++)
                {
                    float a = t + i * 6.2832f / n + R(-.3f, .3f), l = lean * R(.7f, 1.25f);
                    m.Tongue(o, new V3((float)Math.Cos(a) * l, (float)Math.Sin(a) * l, 1f - l * .55f), len * R(.6f, 1.3f), wide * R(.8f, 1.2f), .3f, tip, 4, r);
                }
            };
            int seed = variant * 7 + (int)k + 1;
            switch (k)
            {
                case GunFlash.Pistol: m.Burst(new V3(0, 0, .055f), .036f, 1.4f, seed, r); prongs(5, .7f, .11f, .034f, .27f); m.Tongue(o, ahead, R(.13f, .20f), .045f, 0f, .22f, 5, r); m.Bits(2, .14f, .26f, .05f, .012f, r); break;
                case GunFlash.Rifle: m.Burst(new V3(0, 0, .075f), .046f, 1.5f, seed, r); prongs(variant % 2 == 0 ? 5 : 4, .85f, .21f, .046f, .28f); m.Tongue(o, ahead, R(.22f, .36f), .062f, 0f, .22f, 5, r); m.Bits(3, .22f, .48f, .10f, .016f, r); break;
                case GunFlash.MachineGun: m.Burst(new V3(0, 0, .14f), .092f, 1.55f, seed, r); prongs(7, .75f, .31f, .075f, .25f); m.Tongue(o, ahead, R(.38f, .58f), .11f, 0f, .20f, 5, r); m.Bits(5, .32f, .75f, .17f, .022f, r); break;
                case GunFlash.Sniper:
                    m.Burst(new V3(0, 0, .12f), .085f, 1.5f, seed, r); m.Tongue(o, ahead, R(.34f, .48f), .11f, 0f, .20f, 6, r); prongs(4, .6f, .22f, .06f, .26f);
                    foreach (float s in new[] { -1f, 1f }) { m.Burst(new V3(s * .13f, 0, .035f), .062f, 1f, seed + (s > 0 ? 3 : 5), r); m.Tongue(o, new V3(s, R(-.12f, .12f), R(.1f, .4f)), R(.34f, .48f), .115f, .1f, .26f, 5, r); m.Tongue(o, new V3(s, R(.2f, .5f), R(0f, .3f)), R(.2f, .3f), .07f, .3f, .29f, 4, r); }
                    m.Bits(4, .3f, .65f, .2f, .02f, r); break;
                case GunFlash.Shotgun: m.Burst(new V3(0, 0, .15f), .10f, 1.5f, seed, r); prongs(8, .55f, .37f, .085f, .27f); m.Tongue(o, ahead, R(.32f, .46f), .12f, 0f, .22f, 6, r); m.Bits(10, .32f, .85f, .30f, .020f, r); break;
                case GunFlash.Heavy: m.Burst(new V3(0, 0, .28f), .19f, 1.6f, seed, r); prongs(7, .75f, .62f, .15f, .25f); m.Tongue(o, ahead, R(.8f, 1.15f), .22f, 0f, .20f, 6, r); m.Bits(5, .7f, 1.5f, .3f, .045f, r); break;
                default:
                    m.Burst(new V3(0, 0, 1.2f), .85f, 1.5f, seed, r); prongs(8, .7f, 2.6f, .62f, .30f); m.Tongue(o, ahead, R(3.2f, 4.2f), .95f, 0f, .24f, 7, r);
                    foreach (float s in new[] { -1f, 1f }) { m.Burst(new V3(s * .8f, 0, .3f), .42f, 1f, seed + (s > 0 ? 3 : 5), r); m.Tongue(o, new V3(s, R(-.1f, .2f), R(.1f, .4f)), R(1.8f, 2.4f), .6f, .1f, .30f, 5, r); }
                    m.Bits(8, 2.6f, 5.2f, 1.2f, .13f, r); break;
            }
            return m;
        }

        // A tracer: a slim faceted needle, thick near its front, 1 long and 1 wide (the caller scales it), nose at 0, tail at -z.
        // Pale heart in front, the color of the round behind.
        public static GunMesh Tracer(Ramp ramp, float step)
        {
            var m = new GunMesh(); var r = new Random(4);
            m.Tongue(new V3(0, 0, 0), new V3(0, 0, -1), 1f, 1f, 0f, .1f, 5, r);
            for (int i = 0; i < m.Faces; i++) if (i % 4 != 0) m.Tile[i] = FxPaint.Tile(ramp, i % 4 == 3 ? Math.Min(1f, step + .12f) : step);
            return m;
        }

        // The gun a weapon counts as, from what the game knows of it.
        public static GunFlash KindOf(bool mounted, bool explosiveRound, float damage, int pellets, bool auto, bool sidearm, bool scoped, int magazine)
        {
            if (mounted) return explosiveRound || damage > 220f ? GunFlash.Cannon : GunFlash.Heavy;
            if (pellets > 2) return GunFlash.Shotgun;
            if (sidearm) return GunFlash.Pistol;
            if (!auto && (scoped || damage >= 90f)) return GunFlash.Sniper;
            return auto && magazine >= 60 ? GunFlash.MachineGun : GunFlash.Rifle;
        }
    }
}
