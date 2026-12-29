// Low-poly muzzle flashes and tracers (Nick, 29 Dec 2026: the game's own "look really bad"). Pure shapes, no Unity;
// GunFx.cs shows them. Seen in Battlefield, Call of Duty and slow motion footage (docs/EXPLOSION_LOOKS.md):
//   - a flash hider (rifles) forks the flame into a few petals, with a pale core straight ahead;
//   - a muzzle brake (sniper rifles) throws it to both sides;
//   - a machine gun has a long thin tongue and an orange root;
//   - a flash lasts one or two frames and never looks the same twice: a few variants, turned at random.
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

        // A tongue of flame: a crooked spindle from `from` along `dir`, `len` long, `wide` thick at its belly; pale at the
        // root, `Ramp.Blast` step `tip` at the point.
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
            int t0 = FxPaint.Tile(Ramp.Blast, root), t1 = FxPaint.Tile(Ramp.Blast, root + (tip - root) * .45f), t2 = FxPaint.Tile(Ramp.Blast, tip);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Face(from, ring[i], ring[j], mid, t0, r); Face(ring[i], neck[i], neck[j], mid, t1, r); Face(ring[i], neck[j], ring[j], mid, t1, r); Face(neck[i], end, neck[j], mid, t2, r);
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
            // petals: n tongues around the barrel, leaning `lean` outwards (0 = straight ahead, 1 = sideways)
            Action<int, float, float, float, float, float> petals = (n, lean, len, wide, root, tip) =>
            {
                float t = R(0, 6.283f);
                for (int i = 0; i < n; i++)
                {
                    float a = t + i * 6.2832f / n + R(-.25f, .25f), l = lean * R(.75f, 1.2f);
                    m.Tongue(o, new V3((float)Math.Cos(a) * l, (float)Math.Sin(a) * l, 1f - l * .55f), len * R(.7f, 1.2f), wide * R(.8f, 1.2f), root, tip, 4, r);
                }
            };
            switch (k)
            {
                case GunFlash.Pistol: m.Tongue(o, ahead, R(.17f, .24f), .075f, 0f, .16f, 5, r); petals(3, .75f, .10f, .040f, .14f, .30f); break;
                case GunFlash.Rifle: m.Tongue(o, ahead, R(.30f, .44f), .085f, 0f, .14f, 5, r); petals(variant % 2 == 0 ? 5 : 4, .62f, .23f, .060f, .12f, .32f); break;
                case GunFlash.MachineGun: m.Tongue(o, ahead, R(.55f, .75f), .095f, 0f, .16f, 5, r); petals(4, .5f, .26f, .075f, .16f, .34f); petals(3, .9f, .12f, .05f, .24f, .38f); break;
                case GunFlash.Sniper:
                    m.Tongue(o, ahead, R(.45f, .6f), .12f, 0f, .15f, 6, r);
                    foreach (float s in new[] { -1f, 1f }) { m.Tongue(o, new V3(s, R(-.12f, .12f), R(.15f, .45f)), R(.38f, .52f), .14f, .06f, .30f, 5, r); m.Tongue(o, new V3(s, R(.25f, .5f), R(0f, .3f)), R(.2f, .3f), .08f, .16f, .34f, 4, r); }
                    break;
                case GunFlash.Shotgun: m.Tongue(o, ahead, R(.40f, .52f), .17f, 0f, .18f, 6, r); petals(6, .55f, .34f, .11f, .12f, .36f); break;
                case GunFlash.Heavy: m.Tongue(o, ahead, R(1.0f, 1.35f), .22f, 0f, .16f, 6, r); petals(5, .6f, .55f, .16f, .12f, .34f); petals(4, .95f, .28f, .10f, .24f, .40f); break;
                default: m.Tongue(o, ahead, R(3.6f, 4.6f), 1.1f, 0f, .16f, 7, r); petals(6, .5f, 2.4f, .7f, .10f, .34f); foreach (float s in new[] { -1f, 1f }) m.Tongue(o, new V3(s, R(-.1f, .2f), R(.1f, .4f)), R(1.8f, 2.4f), .6f, .08f, .34f, 5, r); break;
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
