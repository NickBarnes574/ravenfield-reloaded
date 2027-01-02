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
    internal enum GunFlash { Pistol, Rifle, MachineGun, Sniper, Shotgun, Heavy, Cannon, Silenced, Launcher, Rocket, Backblast }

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

    // Hot gas: thin, see-through lumps that shoot out, stop almost at once, spread and fade. The first moment they glow.
    internal struct GasPuff { public V3 At, V; public float Drag, Lift, From, To, Life, Age, Thick, Hot, Turn, Tilt, Spin, Dark; public int Mesh; }
    internal sealed class GasSim
    {
        public readonly GasPuff[] P; public int Count; readonly Random r;
        public GasSim(int most, int seed) { P = new GasPuff[most]; r = new Random(seed); }
        public float R(float a, float b) { return a + (b - a) * (float)r.NextDouble(); }
        public float N() { return R(-1f, 1f) + R(-1f, 1f); }
        public int Next() { return r.Next(1 << 20); }
        public void Add(GasPuff p) { if (Count < P.Length) P[Count++] = p; }
        public void Step(float dt)
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                P[i].Age += dt; if (P[i].Age >= P[i].Life) { P[i] = P[--Count]; continue; }
                float k = (float)Math.Exp(-P[i].Drag * dt); P[i].At = P[i].At + P[i].V * ((1f - k) / P[i].Drag) + new V3(0, P[i].Lift * dt, 0); P[i].V = P[i].V * k; P[i].Turn += P[i].Spin * dt;
            }
        }
        public static float SizeAt(ref GasPuff p) { float t = p.Age / p.Life; return p.From + (p.To - p.From) * (float)Math.Sqrt(t); }
        // r, g, b, glow (0 = lit by the sun), how solid
        public static void LookAt(ref GasPuff p, float[] o)
        {
            float t = p.Age / p.Life, h = Math.Max(0f, 1f - p.Age / p.Hot), c = .80f - .42f * p.Dark;
            o[0] = c + (1f - c) * h; o[1] = c * .985f + (.80f - c * .985f) * h; o[2] = c * .96f + (.55f - c * .96f) * h; o[3] = h * .65f;
            o[4] = p.Thick * (1f - t) * (1f - t * .35f);
        }
    }

    internal static class GunFxModel
    {
        public const int Variants = 4;

        // How long a flash stands, seconds: about two frames, the cannon a little more.
        public static float Life(GunFlash k) { return k == GunFlash.Cannon || k == GunFlash.Backblast ? .10f : k == GunFlash.Silenced ? .03f : k == GunFlash.Heavy || k == GunFlash.Sniper || k == GunFlash.Shotgun ? .055f : .042f; }

        public static GunMesh Flash(GunFlash k, int variant)
        {
            var r = new Random((int)k * 101 + variant * 17 + 3); var m = new GunMesh(); V3 o = new V3(0, 0, 0), ahead = new V3(0, 0, 1);
            Func<float, float, float> R = (a, b) => a + (b - a) * (float)r.NextDouble();
            // one crooked lick of flame ahead and a few much shorter, uneven ones: no star around the muzzle, that looks drawn
            Action<float, float, int> lick = (len, wide, more) =>
            {
                m.Tongue(new V3(0, 0, len * .04f), new V3(R(-.08f, .08f), R(-.08f, .08f), 1f), len * R(.7f, 1.15f), wide, 0f, .20f, 6, r);
                for (int i = 0; i < more; i++) { float t = R(0, 6.283f), l = R(.15f, .45f); m.Tongue(new V3(0, 0, len * .03f), new V3((float)Math.Cos(t) * l, (float)Math.Sin(t) * l, 1f), len * R(.25f, .7f), wide * R(.35f, .65f), .2f, .26f, 4, r); }
            };
            int seed = variant * 7 + (int)k + 1;
            switch (k)
            {
                case GunFlash.Pistol: lick(.075f, .024f, 2); break;
                case GunFlash.Rifle: lick(.13f, .032f, 3); break;
                case GunFlash.MachineGun: lick(.21f, .055f, 4); m.Bits(2, .2f, .45f, .10f, .012f, r); break;
                case GunFlash.Sniper: lick(.22f, .07f, 2); foreach (float s in new[] { -1f, 1f }) m.Tongue(o, new V3(s, R(-.1f, .25f), R(.1f, .5f)), R(.12f, .24f), .05f, .1f, .26f, 4, r); break;
                case GunFlash.Shotgun: lick(.25f, .085f, 4); m.Bits(7, .30f, .95f, .20f, .013f, r); break;
                case GunFlash.Heavy: lick(.55f, .14f, 4); m.Bits(3, .5f, 1.1f, .2f, .03f, r); break;
                case GunFlash.Silenced: lick(.045f, .018f, 1); break;
                case GunFlash.Launcher: lick(.06f, .035f, 2); break;
                case GunFlash.Rocket: lick(.16f, .07f, 3); break;
                case GunFlash.Backblast: lick(1.15f, .26f, 4); m.Bits(5, .9f, 2.2f, .4f, .035f, r); break;
                default: m.Burst(new V3(0, 0, .75f), .42f, 1.8f, seed, r); lick(2.1f, .62f, 5); m.Bits(5, 1.8f, 3.6f, .7f, .07f, r); break;
            }
            return m;
        }

        // Every third round of an automatic gun is a tracer; the others are only a faint streak.
        public static bool IsTracer(GunFlash k, int shot) { return k == GunFlash.Cannon || (k == GunFlash.Rifle || k == GunFlash.MachineGun || k == GunFlash.Heavy) && shot % 3 == 2; }

        // How often a shot shows any flame at all. Most of what a gun gives off is hot gas and smoke (Nick, 29 Dec: "a lot of
        // times you don't always see a muzzle flash, it's more of a smokey hot burst of gas").
        public static float Chance(GunFlash k, float sinceLast)
        {
            switch (k)
            {
                case GunFlash.Silenced: return sinceLast > 1.5f ? .5f : .04f;       // the first shot burns the air inside
                case GunFlash.Pistol: return .40f;
                case GunFlash.Rifle: return .35f;
                case GunFlash.MachineGun: return .50f;
                case GunFlash.Sniper: return .60f;
                case GunFlash.Shotgun: return .65f;
                case GunFlash.Heavy: return .70f;
                case GunFlash.Launcher: return .10f;
                case GunFlash.Rocket: return .35f;
                default: return 1f;
            }
        }

        // The gas of a shot. (x, y, z) = the muzzle, d = where it points. Backblast: from the rear end, d pointing backwards.
        // share: far away or in a big fight fewer, larger puffs do.
        // up: any direction across the barrel, a sniper's brake blows to both sides of it.
        public static void Gas(GasSim q, GunFlash k, V3 at, V3 d, V3 up, float share = 1f, float heat = .1f)
        {
            int n; float from, to, go, life, open, thick;
            switch (k)
            {
                case GunFlash.Silenced: n = 3; from = .012f; to = .060f; go = 9f; life = .45f; open = .07f; thick = .20f; break;
                case GunFlash.Pistol: n = 3; from = .012f; to = .055f; go = 17f; life = .17f; open = .11f; thick = .20f; break;
                case GunFlash.Rifle: n = 4; from = .014f; to = .075f; go = 26f; life = .19f; open = .10f; thick = .18f; break;
                case GunFlash.MachineGun: n = 5; from = .018f; to = .10f; go = 28f; life = .23f; open = .11f; thick = .20f; break;
                case GunFlash.Sniper: n = 11; from = .022f; to = .15f; go = 32f; life = .45f; open = .10f; thick = .24f; break;
                case GunFlash.Shotgun: n = 9; from = .025f; to = .15f; go = 28f; life = .45f; open = .13f; thick = .25f; break;
                case GunFlash.Heavy: n = 7; from = .05f; to = .28f; go = 34f; life = .36f; open = .12f; thick = .26f; break;
                case GunFlash.Launcher: n = 8; from = .03f; to = .15f; go = 14f; life = .60f; open = .16f; thick = .26f; break;
                case GunFlash.Rocket: n = 9; from = .05f; to = .26f; go = 13f; life = .80f; open = .28f; thick = .32f; break;
                case GunFlash.Backblast: n = 44; from = .10f; to = .85f; go = 46f; life = 1.1f; open = .15f; thick = .46f; break;
                default: n = 46; from = .22f; to = 1.5f; go = 55f; life = 1.6f; open = .17f; thick = .50f; break;
            }
            bool small = Small(k);
            if (small) thick *= .75f + .6f * heat;
            if (share < 1f) { n = Math.Max(2, (int)(n * share)); to *= 1.25f; }
            V3 side = V3.Cross(up, d).Unit; up = V3.Cross(d, side);
            for (int i = 0; i < n; i++)
            {
                float t = (i + q.R(.1f, 1f)) / n, w = open * (1.3f - .7f * t); var way = d + side * (q.N() * w) + up * (q.N() * w); float v = go * (.12f + .88f * t);
                if (k == GunFlash.Sniper && i % 2 == 0 || k == GunFlash.Cannon && i % 4 == 0) { way = side * (i % 4 == 0 && i % 8 < 4 ? 1f : i % 4 == 2 ? -1f : i % 8 < 4 ? 1f : -1f) + d * q.R(-.1f, .4f) + up * q.R(-.2f, .3f); v *= .6f; }
                q.Add(new GasPuff { At = at + way * (from * 1.2f), V = way * v, Drag = small ? 13f : 10f, Lift = .10f + to * .5f, From = from * q.R(.7f, 1.2f), To = to * q.R(.6f, 1.25f) * (.55f + .45f * t), Life = life * q.R(.65f, 1.15f), Thick = thick, Hot = Math.Min(.07f, life * .06f + .010f),
                    Turn = q.R(0, 360), Tilt = q.R(-40, 40), Spin = q.R(-60, 60), Dark = k == GunFlash.Cannon || k == GunFlash.Backblast ? q.R(0f, .5f) : q.R(0f, .2f), Mesh = q.Next() % 4 });
            }
            // Sustained fire: what the shots leave behind hangs in the air in front of the gun.
            if (small && heat > .3f && q.R(0f, 1f) < heat)
                q.Add(new GasPuff { At = at + d * q.R(.05f, .45f), V = d * q.R(1f, 3f) + side * (q.N() * .25f) + up * q.R(.1f, .5f), Drag = 3f, Lift = .28f, From = from * 2f, To = to * q.R(1.6f, 2.6f), Life = q.R(.7f, 1.3f) * (.6f + .6f * heat), Thick = .13f * heat, Hot = .001f,
                    Turn = q.R(0, 360), Tilt = q.R(-40, 40), Spin = q.R(-40, 40), Dark = q.R(0f, .3f), Mesh = q.Next() % 4 });
        }
        static bool Small(GunFlash k) { return k <= GunFlash.Heavy || k == GunFlash.Silenced; }

        // How hot a barrel is, 0 to 1: a shot or two leave nearly nothing, about two seconds of automatic fire all of it.
        public static float Heat(float heat, float since, GunFlash k) { return Math.Min(1f, Cool(heat, since) + (k == GunFlash.Shotgun || k == GunFlash.Sniper ? .16f : .075f)); }
        public static float Cool(float heat, float since) { return heat * (float)Math.Exp(-Math.Max(0f, since) / 1.8f); }

        // The thin line that curls up from a hot muzzle once the shooting stops.
        public static void Wisp(GasSim q, V3 at, float heat, float k)
        {
            q.Add(new GasPuff { At = at, V = new V3(q.N() * .05f, .22f, q.N() * .05f) * k, Drag = 1.5f, Lift = .30f * k, From = .006f * k, To = q.R(.035f, .06f) * k, Life = q.R(.8f, 1.4f), Thick = .32f * heat, Hot = .001f, Turn = q.R(0, 360), Tilt = q.R(-40, 40), Spin = q.R(-60, 60), Dark = q.R(0f, .2f), Mesh = q.Next() % 4 });
        }

        // Fast gas is drawn out along its way, that is what makes it look shot out: how many times longer than wide.
        public static float Stretch(float speed) { return 1f + Math.Min(3.2f, speed * .22f); }

        // Your own shots seen from behind the gun: the same gas right in front of your eyes must not hide what you aim at.
        // How much of it there is, how solid, how long it stays.
        public static void InView(GunFlash k, bool mounted, bool aiming, bool scope, out float share, out float thick, out float life)
        {
            share = 1f; thick = 1f; life = 1f;
            bool big = k == GunFlash.Cannon || k == GunFlash.Heavy && mounted;
            if (big) { share = .35f; thick = .30f; life = .35f; }
            else if (scope) { share = .3f; thick = .22f; life = .4f; }
            else if (aiming && (k == GunFlash.Launcher || k == GunFlash.Rocket || k == GunFlash.Shotgun || k == GunFlash.Sniper)) { share = .7f; thick = .35f; life = .6f; }
            else if (k == GunFlash.Heavy) { share = .8f; thick = .75f; life = .7f; }      // a heavy machine gun in your hands
            else if (aiming) { thick = 1.15f; life = .85f; }       // a rifle's small puff may be seen (at .7 it was hardly there, 29 Dec)
        }

        // The dust a backblast or a cannon sweeps off the ground below it: solid lumps with the explosions' other puffs.
        public static void Dust(FxSim q, GunFlash k, float x, float floor, float z, float dx, float dz)
        {
            bool tank = k == GunFlash.Cannon;
            for (int i = 0; i < 16; i++)
            {
                float a = q.R(0, 6.2832f), t = q.R(.2f, 1f), away = tank ? .8f : 1.6f, s = (tank ? .5f : .26f) * q.R(.5f, 1.2f);
                q.Add(new Puff { X = x + dx * away, Y = floor - s * .55f, Z = z + dz * away, Vx = ((float)Math.Cos(a) * .8f + dx) * 11f * t, Vz = ((float)Math.Sin(a) * .8f + dz) * 11f * t, Drag = 3.4f, Rise = .05f, Wind = .4f, Turn = q.R(0, 360), Size = s, Grow = .25f, Hold = .3f, Life = q.R(.8f, 1.5f), Ramp = Ramp.Dust, Step0 = q.R(0f, .5f), Step1 = 1f, StepTime = 1.4f, Delay = .02f });
            }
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

        // The gun a weapon counts as, from what the game knows of it. rocket: it drives itself; blast: how far its round's
        // explosion reaches (0 = a bullet).
        public static GunFlash KindOf(bool silenced, bool mounted, bool rocket, float blast, float speed, float damage, int pellets, bool auto, bool sidearm, int magazine)
        {
            if (silenced) return GunFlash.Silenced;
            if (rocket) return GunFlash.Rocket;
            if (blast > 1f) return speed < 150f ? GunFlash.Launcher : auto ? GunFlash.Heavy : mounted ? GunFlash.Cannon : GunFlash.Sniper;
            if (mounted) return damage > 220f && !auto ? GunFlash.Cannon : damage < 60f ? GunFlash.MachineGun : GunFlash.Heavy;
            if (pellets > 2) return GunFlash.Shotgun;
            if (sidearm) return GunFlash.Pistol;
            if (!auto && damage >= 80f) return GunFlash.Sniper;      // the game's own line for a sniper rifle
            return auto && magazine >= 60 ? GunFlash.MachineGun : GunFlash.Rifle;
        }

        // A round in flight: how thick it has to be to stay about one dot of the screen wide.
        public static float Wide(bool tracer, float away) { return Math.Min(.55f, Math.Max(tracer ? .040f : .026f, away * (tracer ? .0046f : .0036f))); }
        // The thin line a mounted gun's shell leaves. How long a piece of it stays, in seconds (0 = none: too slow for one, or it has a motor). Also behind the grenades of the Mk 19 and the AGS-17, so that you see where they come from ...
        public static float LineLife(GunFlash k, float speed) { return speed < 150f ? 0f : k == GunFlash.Cannon ? 1.1f : k == GunFlash.Heavy || k == GunFlash.MachineGun ? .45f : 0f; }
        // ... how well it can be seen (1 = solid), gone at the end of its life ...
        public static float LineThick(GunFlash k, float age, float life) { return life <= 0f ? 0f : (k == GunFlash.Cannon ? .5f : .3f) * Math.Max(0f, Math.Min(1f, 1f - age / life)); }
        // ... and how wide: about two dots of the screen, a little wider as it drifts apart.
        public static float LineWide(float away, float age) { return Math.Min(.5f, Math.Max(.02f, away * .0022f)) + Math.Max(0f, age) * .05f; }
        public static float Long(bool tracer, float speed, float flown) { return Math.Min(flown, speed * (tracer ? .018f : .012f)); }
    }
}
