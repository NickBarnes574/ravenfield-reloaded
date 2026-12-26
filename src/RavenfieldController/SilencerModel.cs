// Silencers (Nick, 26 Dec): the pure part, no Unity; unit tested in tests/SilencerTests.cs.
//   - which guns can take one, and what to say about the ones that can't;
//   - what a silencer costs: full damage up close, a little less far away;
//   - where the barrel ends. The muzzle point of many Workshop guns floats up to 0.9 m in front of the barrel, so the
//     silencer is placed on the gun's own mesh and never on that point alone;
//   - the silencer's mesh.
// Barrel space: metres, origin at the muzzle point, x = right, y = up, z = the way the bullet goes.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // What decides whether a gun takes a silencer.
    internal class GunFacts
    {
        public string Name = "";
        public bool Loud = true;        // the game's own flag: enemies hear and see the shot
        public bool Bullet;             // fires the game's plain bullets, not rockets, shells or grenades
        public bool HandGun;            // carried in the primary or secondary slot, not mounted, thrown or a blade
        public bool AntiTank;
        public int Pellets = 1, Muzzles = 1;
    }

    internal enum SilencerFit { Yes, Quiet, No }

    // The front end of a barrel. From = index of the point that decided it, -1 = nothing found.
    internal struct BarrelTip { public V3 At; public float Radius; public int From; }

    internal static class SilencerModel
    {
        public const float SwapSeconds = 0.7f;
        // The price: a silenced bullet is as strong as before up to NearRange and loses a fifth by FarRange.
        public const float NearRange = 40f, FarRange = 80f, FarDamage = 0.8f;

        public const float LongLength = 0.19f, ShortLength = 0.14f;    // rifle and pistol silencers
        const float Overlap = 0.015f;                                  // slides this far over the barrel
        const float MinRadius = 0.0165f, MaxRadius = 0.024f;
        const int Sides = 12;

        static readonly string[] Revolvers = { "revolver", "magnum", "python", "anaconda", "peacemaker" };   // the gap at the cylinder is loud anyway

        public static SilencerFit Fit(GunFacts g)
        {
            if (g == null || !g.HandGun || !g.Bullet) return SilencerFit.No;
            if (!g.Loud) return SilencerFit.Quiet;
            if (g.AntiTank || g.Pellets != 1 || g.Muzzles != 1) return SilencerFit.No;
            string n = (g.Name ?? "").ToLowerInvariant();
            return Revolvers.Any(n.Contains) ? SilencerFit.No : SilencerFit.Yes;
        }

        // A gun drawn with a silencer already doesn't get a second one on top; it only goes quiet.
        public static bool DrawnWithOne(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return n.Contains("suppress") || n.Contains("silence");
        }

        public static float DamageAt(float metres)
        {
            if (metres <= NearRange) return 1f;
            if (metres >= FarRange) return FarDamage;
            return 1f + (FarDamage - 1f) * (metres - NearRange) / (FarRange - NearRange);
        }

        // The weapon wheel's line under the item: why it can't be used, or what it does.
        public static string Why(SilencerFit fit) { return fit == SilencerFit.Quiet ? "already silent" : fit == SilencerFit.No ? "doesn't fit" : ""; }
        public static string EquipmentLine(SilencerFit fit, bool gun) { return !gun ? null : fit == SilencerFit.Quiet ? "Silenced" : fit == SilencerFit.Yes ? "Loud, takes a silencer" : "Loud"; }

        // ---------- the guns you keep a silencer on (names separated by |, like the favorites) ----------
        public static List<string> Names(string saved) { return (saved ?? "").Split('|').Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().ToList(); }
        public static string With(string saved, string name, bool on)
        {
            var l = Names(saved);
            name = (name ?? "").Replace("|", " ").Trim();
            l.Remove(name);
            if (on && name.Length > 0) l.Add(name);
            return string.Join("|", l.ToArray());
        }
        public static bool Has(string saved, string name) { return Names(saved).Contains((name ?? "").Replace("|", " ").Trim()); }

        // ---------- where the barrel ends ----------
        const float Behind = -1.5f, Ahead = 0.35f;     // how far from the muzzle point the barrel may end
        const float OnAxis = 0.045f;                   // points this close to the bullet's line are the barrel
        const float OffAxis = 0.25f;                   // a separate third-person model can sit beside the line
        const float Ring = 0.015f;

        public static BarrelTip FindTip(IList<V3> points)
        {
            var none = new BarrelTip { From = -1, Radius = 0.01f };
            int best = Foremost(points, OnAxis);
            bool aligned = best >= 0;
            if (!aligned) best = Foremost(points, OffAxis);
            if (best < 0) return none;
            var tip = points[best];
            float cx = aligned ? 0f : tip.X, cy = aligned ? 0f : tip.Y;
            float x0 = tip.X, x1 = tip.X, y0 = tip.Y, y1 = tip.Y;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (p.Z < tip.Z - Ring || p.Z > tip.Z || Off(p.X - cx, p.Y - cy) > OnAxis) continue;
                x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y);
            }
            float radius = Math.Max(x1 - x0, y1 - y0) / 2f, mx = (x0 + x1) / 2f, my = (y0 + y1) / 2f;
            // A pistol's slide or a front sight makes the ring lopsided: then the bullet's own line is the better guess.
            bool barrel = radius <= 0.018f && radius > 0.002f;
            if (aligned && !barrel && x0 <= 0f && x1 >= 0f && y0 <= 0f && y1 >= 0f) { mx = 0f; my = 0f; }
            return new BarrelTip { At = new V3(mx, my, tip.Z), Radius = radius, From = best };
        }

        static int Foremost(IList<V3> points, float reach)
        {
            int best = -1;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (p.Z < Behind || p.Z > Ahead || Off(p.X, p.Y) > reach) continue;
                if (best < 0 || p.Z > points[best].Z) best = i;
            }
            return best;
        }
        static float Off(float x, float y) { return (float)Math.Sqrt(x * x + y * y); }

        // A mesh the game won't let us read still has a box. If the bullet's line runs through it, its front is the barrel's end.
        public static bool BoxTip(V3 min, V3 max, out V3 tip)
        {
            tip = new V3(0f, 0f, max.Z);
            return min.X <= 0.02f && max.X >= -0.02f && min.Y <= 0.02f && max.Y >= -0.02f && max.Z >= Behind && max.Z <= Ahead;
        }

        // ---------- the mesh ----------
        public static float RadiusFor(float barrel) { return Math.Max(MinRadius, Math.Min(MaxRadius, barrel * 1.15f)); }

        // A tube with a collar, a bevelled front and a bore. Every face has its own vertices: flat shading like the game's guns.
        public static void Build(BarrelTip tip, bool pistol, List<V3> v, List<int> t)
        {
            float r = RadiusFor(tip.Radius), len = pistol ? ShortLength : LongLength, z = tip.At.Z - Overlap;
            float[] zs = { 0f, 0f, 0.022f, 0.026f, len - 0.006f, len, len, len - 0.02f };
            float[] rs = { 0f, r * 0.86f, r * 0.86f, r, r, r * 0.84f, r * 0.34f, r * 0.3f };
            for (int s = 0; s + 1 < zs.Length; s++)
                for (int i = 0; i < Sides; i++)
                {
                    V3 a = Point(tip.At, i, rs[s], z + zs[s]), b = Point(tip.At, i + 1, rs[s], z + zs[s]);
                    V3 c = Point(tip.At, i + 1, rs[s + 1], z + zs[s + 1]), d = Point(tip.At, i, rs[s + 1], z + zs[s + 1]);
                    if (rs[s] > 0f) Face(v, t, a, b, c);
                    Face(v, t, a, c, d);
                }
            for (int i = 0; i < Sides; i++)              // the bottom of the bore
                Face(v, t, Point(tip.At, i, rs[7], z + zs[7]), Point(tip.At, i + 1, rs[7], z + zs[7]), new V3(tip.At.X, tip.At.Y, z + zs[7]));
        }

        static V3 Point(V3 c, int i, float r, float z)
        {
            double a = 2.0 * Math.PI * (i % Sides) / Sides;
            return new V3(c.X + r * (float)Math.Cos(a), c.Y + r * (float)Math.Sin(a), z);
        }

        // Unity shows the side from which the corners run clockwise.
        static void Face(List<V3> v, List<int> t, V3 a, V3 b, V3 c)
        {
            int n = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(n); t.Add(n + 1); t.Add(n + 2);
        }
    }
}
