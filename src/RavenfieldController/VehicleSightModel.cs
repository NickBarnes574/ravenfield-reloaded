// First person views of vehicles (Nick 2 Jan 2027: "for helicopter and turrets like the tanks and such, I want to redo the first person
// views to match the reloaded style"): what is drawn in a tank's or a helicopter gunner's sight and before a pilot's eyes. The marks are
// those of the third person view (TurretSightModel): four lines and a dot, a ring that fills while the gun loads. Unity-free
// (tests/VehicleSightTests.cs). One unit = the radius of a round scope's lens, as in ScopeModel.
using System;

namespace RavenfieldController
{
    internal enum SightGlass { Window, Round }                              // our side's wide window; the other side's round eyepiece

    internal static class VehicleSightModel
    {
        public static readonly float[] White = { 0.96f, 0.96f, 0.94f }, Dark = { 0.02f, 0.03f, 0.03f };      // the reticles' white; the screen's own, like the other sights

        // The picture around the sight (assets/art/sight-*.png, source in docs/design/vehicle-sights): this many pixels a unit, its hole half this size.
        public const float PicturePixels = 497f, HoleWide = 1.69f, HoleHigh = 0.959f, HoleCorner = 0.21f, HoleRound = 1.001f;
        public const float Back = 0.975f, Near = 1.025f;                    // leaning back; the eye on the sight while you aim
        public static float Lean(float raised) { return Back + (Near - Back) * raised; }
        // A window fills any screen: as much wider as the screen is than 16:9. A round eyepiece stays round.
        public static float Stretch(SightGlass g, float aspect) { return g == SightGlass.Round ? 1f : aspect / (16f / 9f); }
        public static float HalfWide(SightGlass g) { return g == SightGlass.Round ? HoleRound : HoleWide; }
        public static float HalfHigh(SightGlass g) { return g == SightGlass.Round ? HoleRound : HoleHigh; }
        public static float Corner(SightGlass g) { return g == SightGlass.Round ? HoleRound : HoleCorner; }
        // The dark edge of the glass, over the seam to the picture around it.
        public static ScopePicture Shade(SightGlass g, float w, float h, float r)
        {
            var p = new ScopePicture(); float d = Math.Min(0.20f, r * 0.95f), e = d * 0.35f; p.Window(w, h, r, -d, -e, 0f, 0f, 0f, 0.14f); p.Window(w, h, r, -e, 0f, 0f, 0f, 0.14f, 0.80f); p.Window(w, h, r, 0f, 0.02f, 0f, 0f, 0.80f, 0f); return p;
        }

        // How long the gun's blow is felt, seconds since the shot (big guns only). turn in degrees, x and y in units; smoke and dust 0..1.
        public const float JoltFor = 0.45f, SmokeFor = 2.2f, BigGun = 1.5f;
        public static void Jolt(float since, out float turn, out float x, out float y, out float smoke, out float dust)
        {
            turn = x = y = smoke = dust = 0f; if (since < 0f) return;
            if (since < JoltFor) { float k = 1f - since / JoltFor, s = k * k * (float)Math.Cos(since * 32f); turn = -1.6f * s; x = -0.030f * s; y = 0.038f * s; }
            if (since < SmokeFor) { float k = 1f - since / SmokeFor; smoke = k * k; dust = since < 0.9f ? (1f - since / 0.9f) : 0f; }
        }
        // What the blow shakes loose: smoke from the muzzle before the glass, dust inside.
        public static ScopePicture Smoke() { var p = new ScopePicture(); var r = new Random(4); float[] c = { 0.70f, 0.66f, 0.58f }; for (int i = 0; i < 16; i++) p.Glow((float)r.NextDouble() * 1.9f - 0.95f, -0.55f + (float)r.NextDouble() * 0.55f, 0.22f + 0.22f * (float)r.NextDouble(), c, 0.30f); return p; }
        public static ScopePicture Dust() { var p = new ScopePicture(); var r = new Random(9); float[] c = { 0.9f, 0.84f, 0.7f }; for (int i = 0; i < 80; i++) p.Glow((float)r.NextDouble() * 3.8f - 1.9f, (float)r.NextDouble() * 2.1f - 1.05f, 0.004f + 0.010f * (float)Math.Pow(r.NextDouble(), 2), c, 0.6f); return p; }

        // Glass that has been outside: specks, a few hairlines, dust in the corners. w, h = half the opening (the round one: w = h).
        public static ScopePicture Worn(SightGlass g, float w, float h, float amount)
        {
            var p = new ScopePicture(); var r = new Random(g == SightGlass.Round ? 11 : 5); float[] dust = { 0.62f, 0.55f, 0.42f }; Func<float> u = () => (float)r.NextDouble() * 2f - 1f;
            for (int i = 0; i < 70; i++) { float x = u(), y = u(), d = g == SightGlass.Round ? x * x + y * y : Math.Max(x * x, y * y); if (d > 0.9f || d < 0.12f) continue; p.Glow(x * w, y * h, 0.008f + 0.03f * (float)Math.Pow(r.NextDouble(), 3), r.Next(3) == 0 ? White : Dark, 0.30f * amount * (0.4f + d)); }
            for (int i = 0; i < 9; i++) { float x = u() * w * 0.75f, y = u() * h * 0.75f, a = u() * 3f, l = 0.05f + 0.12f * (float)r.NextDouble(); if (x * x + y * y < 0.10f || g == SightGlass.Round && x * x + y * y > 0.4f) continue; float bx = x + (float)Math.Cos(a) * l, by = y + (float)Math.Sin(a) * l; p.Line(x, y, bx, by, 0.0011f, White, 0.22f * amount); }
            for (int i = 0; i < 10; i++) { float a = i * 0.628f + u() * 0.3f; p.Glow((float)Math.Cos(a) * w * 0.80f, (float)Math.Sin(a) * h * 0.80f, 0.17f, dust, 0.22f * amount); }
            return p;
        }

        // The Abrams' sight is a tube screen: fine dark lines across everything, a shine in one corner. pixel = a screen pixel in units.
        public static ScopePicture Lines(float w, float h, float corner, float pixel, float strength)
        {
            var p = new ScopePicture(); float step = pixel * Math.Max(3, (int)Math.Round(0.0081f / pixel)), thick = step * 0.5f;
            for (float y = -h; y < h; y += step) { float l = Across(w, h, corner, y + thick / 2f); Bar(p, l, y, y + thick, Dark, 0.20f * strength, 0.20f * strength); }
            p.Glow(-w * 0.62f, h * 0.62f, 0.55f, White, 0.075f * strength); return p;
        }
        // The bright band that runs down the tube: at 0..1 of the way.
        public static ScopePicture Band(float w, float h, float corner, float at, float strength)
        {
            var p = new ScopePicture(); float b = h - 2f * h * (at - (float)Math.Floor(at));
            for (int i = 0; i < 2; i++) { float y0 = b + (i == 0 ? 0f : -0.16f), y1 = b + (i == 0 ? 0.03f : 0f), a = 0.07f * strength; if (y0 < -h || y1 > h) continue; Bar(p, Math.Min(Across(w, h, corner, y0), Across(w, h, corner, y1)), y0, y1, Phosphor, i == 0 ? a : 0f, i == 0 ? 0f : a); }
            return p;
        }
        public static readonly float[] Phosphor = { 0.72f, 1f, 0.80f };
        // Half the opening's width at that height.
        public static float Across(float w, float h, float corner, float y) { float d = Math.Abs(y) - (h - corner); if (d <= 0f) return w; if (d >= corner) return w - corner; return w - corner + (float)Math.Sqrt(corner * corner - d * d); }
        static void Bar(ScopePicture p, float l, float y0, float y1, float[] c, float a0, float a1)
        {
            int n = p.Points.Count; foreach (var q in new[] { new[] { -l, y0, a0 }, new[] { l, y0, a0 }, new[] { l, y1, a1 }, new[] { -l, y1, a1 } }) p.Points.Add(new ScopePoint { X = q[0], Y = q[1], R = c[0], G = c[1], B = c[2], A = q[2] });
            foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) p.Triangles.Add(n + i);
        }
        // The tube's curve: where in the picture a point of the glass looks. Nothing moves in the middle, so the aim stays true.
        // x, y: as on a 16:9 screen, so that the edge of the glass never looks past the picture.
        public static float Bulge(float x, float y, float strength = 1f) { return 1f + 0.035f * Math.Min(1.05f, strength) * (x * x + y * y); }

        // How far under the line of the barrel a shell is at that distance, in thousandths of it. The game: a straight shot that falls.
        public static float Drop(float metres, float speed, float gravity) { float t = metres / Math.Max(1f, speed); return metres < 1f ? 0f : 0.5f * 9.81f * gravity * t * t / metres * 1000f; }

        static void Both(ScopePicture p, float x0, float y0, float x1, float y1, float half, float a = 1f, float[] tint = null)
        {
            p.Line(x0, y0, x1, y1, half + 0.0032f, Dark, 0.5f * a); p.Line(x0, y0, x1, y1, half, tint ?? White, a);
        }

        // The gunner's marks. mil: a thousandth in units (ScopeModel.Mil). loaded 0..1. straight: a missile, it doesn't fall. land: where it hits at the distance measured right now, null = nothing came back.
        public static ScopePicture Gunner(float soft, float mil, float speed, float gravity, float loaded, bool straight, float[] land)
        {
            var p = new ScopePicture { Soft = soft }; float w = Math.Max(0.0026f, soft * 0.6f);
            // Four long lines, open in the middle.
            foreach (int s in new[] { -1, 1 }) { Both(p, s * 0.13f, 0f, s * 0.44f, 0f, w); for (int i = 1; i <= 3; i++) Both(p, s * (0.13f + i * 0.08f), -0.012f, s * (0.13f + i * 0.08f), 0.012f, w * 0.8f); }
            Both(p, 0f, 0.13f, 0f, 0.26f, w);
            // The shell falls: one short step for every hundred metres, where it will hit. Only below the ring, so zoomed in.
            float last = -1f, told = -1f;
            if (!straight) for (int h = 2; h <= 8; h++)
            {
                float y = -Drop(h * 100f, speed, gravity) * mil; if (-y > 0.62f) break; if (-y < 0.11f || last > 0f && -y - last < 0.024f) continue; last = -y;
                float l = h % 2 == 0 ? 0.045f : 0.025f; Both(p, -l, y, l, y, w * 0.8f); if (h % 2 == 0 && (told < 0f || -y - told > 0.055f)) { told = -y; p.Number(h, l + 0.040f, y, 0.042f, w * 0.7f + 0.0026f, Dark, 0.35f); p.Number(h, l + 0.040f, y, 0.042f, w * 0.7f, White); }
            }
            Ring(p, 0f, 0f, 0.088f, w * 1.25f, loaded); p.Dot(0f, 0f, 0.0085f, Dark, 0.6f); p.Dot(0f, 0f, 0.0058f, White);
            // Where it hits at the distance measured right now: put this on the target.
            if (land != null && land[1] < -0.016f && land[1] > -0.62f && Math.Abs(land[0]) < 0.62f) foreach (var pass in new[] { true, false }) foreach (int s in new[] { -1, 1 }) p.Line(land[0], land[1], land[0] + s * 0.032f, land[1] - 0.032f, w * 1.7f + (pass ? 0.0035f : 0f), pass ? Dark : Amber, pass ? 0.6f : 1f);
            return p;
        }
        public static readonly float[] Amber = { 0.902f, 0.718f, 0.416f };      // Theme.Warning: the one mark that moves

        // An anti-air gun's: rings to lead an aircraft by (AntiAirRadar.Rings): put the one with its speed on it, flying towards the middle, and shells and aircraft meet. The smallest shows the loading; lines point in from all four sides.
        public const float LeadMost = 0.66f;      // a wider ring would lie on the words
        public static float LeadRing(float crossing, float speed, float mil) { return AntiAirRadar.Lead(crossing, speed) * mil; }
        public static ScopePicture Flak(float soft, float mil, float speed, float loaded)
        {
            var p = new ScopePicture { Soft = soft }; float w = Math.Max(0.0024f, soft * 0.6f), last = 0f, inner = 0f; double down = -Math.PI / 4.0;
            foreach (float v in AntiAirRadar.Rings)
            {
                float r = LeadRing(v, speed, mil); if (r > LeadMost) break; Ring(p, 0f, 0f, r, last == 0f ? w * 1.25f : w * 0.9f, last == 0f ? loaded : 1f); if (last == 0f) inner = r;
                if (r - last > 0.07f) { float x = (float)Math.Cos(down) * (r + 0.040f), y = (float)Math.Sin(down) * (r + 0.040f); p.Number((int)v, x, y, 0.042f, w * 0.7f + 0.0026f, Dark, 0.35f); p.Number((int)v, x, y, 0.042f, w * 0.7f, White); } last = r;
            }
            foreach (int s in new[] { -1, 1 }) { Both(p, s * (last + 0.03f), 0f, s * (last + 0.16f), 0f, w); Both(p, 0f, s * (last + 0.03f), 0f, s * (last + 0.10f), w); if (inner > 0.06f) Both(p, s * inner * 0.45f, 0f, s * inner, 0f, w * 0.8f); }
            p.Dot(0f, 0f, 0.0085f, Dark, 0.6f); p.Dot(0f, 0f, 0.0058f, White); return p;
        }

        // The M163's, whose mark moves: what stands still are four short lines where the barrels point, and the mark is a dot in a ring of six diamonds, as in an old fighter's sight. The ring fits a helicopter at the distance the radar measures;
        // without one it is as wide as `Plain`. While the next belt goes in the diamonds light up one after the other. Put it on the aircraft and keep it there.
        public const float Plain = 0.10f, DiamondsLeast = 0.07f, DiamondsMost = 0.30f;
        public static float Diamonds(float metres, float mil) { return metres <= 0f ? Plain : Math.Max(DiamondsLeast, Math.Min(DiamondsMost, LeadSight.Ring(metres) * mil)); }
        public static ScopePicture Bore(float soft) { var p = new ScopePicture { Soft = soft }; float w = Math.Max(0.0022f, soft * 0.55f); foreach (int s in new[] { -1, 1 }) { Both(p, s * 0.022f, 0f, s * 0.05f, 0f, w); Both(p, 0f, s * 0.022f, 0f, s * 0.05f, w); } return p; }
        public static ScopePicture Gyro(float soft, float r, float loaded)
        {
            var p = new ScopePicture { Soft = soft }; float k = 0.011f; int lit = loaded >= 1f ? 6 : (int)(loaded * 6f);
            foreach (bool dark in new[] { true, false })
            {
                for (int i = 0; i < 6; i++) { double a = Math.PI / 2.0 - i * Math.PI / 3.0; Diamond(p, r * (float)Math.Cos(a), r * (float)Math.Sin(a), dark ? k + 0.0042f : k, dark ? Dark : PilotLooks.Amber, (dark ? 0.55f : 1f) * (i < lit ? 1f : 0.3f)); }
                p.Dot(0f, 0f, dark ? 0.0092f : 0.0060f, dark ? Dark : PilotLooks.Amber, dark ? 0.6f : 1f);
            }
            return p;
        }
        static void Diamond(ScopePicture p, float x, float y, float k, float[] c, float a)
        {
            int n = p.Points.Count; foreach (var q in new[] { new[] { 0f, k * 1.25f }, new[] { k, 0f }, new[] { 0f, -k * 1.25f }, new[] { -k, 0f } }) p.Points.Add(new ScopePoint { X = x + q[0], Y = y + q[1], R = c[0], G = c[1], B = c[2], A = a }); foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) p.Triangles.Add(n + i);
        }

        // The ring around the middle: whole when loaded; dim with the loaded part bright, clockwise from the top.
        public static void Ring(ScopePicture p, float x, float y, float r, float half, float loaded)
        {
            var c = new ScopePicture { Soft = p.Soft }; bool full = loaded >= 1f; float top = (float)Math.PI / 2f, turn = 2f * (float)Math.PI;
            c.Arc(r, 0f, turn, half + 0.0032f, Dark, full ? 0.5f : 0.25f); c.Arc(r, 0f, turn, half, White, full ? 1f : 0.35f); if (!full && loaded > 0f) c.Arc(r, top, top - turn * loaded, half, White);
            int n = p.Points.Count; foreach (var q in c.Points) { var t = q; t.X += x; t.Y += y; p.Points.Add(t); } foreach (int i in c.Triangles) p.Triangles.Add(i + n);
        }

        // From above: the gun always points up, the hull under it lies as it lies. turret = how far the turret is turned to the right of the hull, degrees.
        public static void Hull(ScopePicture p, float x, float y, float size, float turret)
        {
            double a = -turret * Math.PI / 180.0; float c = (float)Math.Cos(a), s = (float)Math.Sin(a), w = 0.0032f; Func<float, float, float[]> at = (u, v) => new[] { x + (u * c + v * s) * size, y + (-u * s + v * c) * size };
            var k = new[] { at(-0.5f, -1f), at(0.5f, -1f), at(0.5f, 0.85f), at(0.3f, 1f), at(-0.3f, 1f), at(-0.5f, 0.85f) };
            for (int i = 0; i < k.Length; i++) { var q = k[(i + 1) % k.Length]; p.Line(k[i][0], k[i][1], q[0], q[1], w + 0.003f, Dark, 0.5f); } for (int i = 0; i < k.Length; i++) { var q = k[(i + 1) % k.Length]; p.Line(k[i][0], k[i][1], q[0], q[1], w, White, 0.75f); } var e0 = at(-0.3f, -0.72f); var e1 = at(0.3f, -0.72f); p.Line(e0[0], e0[1], e1[0], e1[1], w, White, 0.75f);
            p.Dot(x, y, size * 0.36f, White); p.Line(x, y, x, y + size * 1.25f, 0.0062f, White);
        }

        // Where the helicopter really flies, whatever its nose does: a small closed circle with wings and a fin. The game's own display has it (HeadingGuide), for landing and turns.
        public static void FlightPath(ScopePicture p, float x, float y, float[] c = null) { PilotLooks.Path(p, 0.030f, x, y, c ?? White); }
        // Slow, for landing: which way it slides over the ground, as seen from above (up = forward). right and ahead in metres a second.
        public static void Drift(ScopePicture p, float right, float ahead)
        {
            float l = (float)Math.Sqrt(right * right + ahead * ahead), k = l > 8f ? 8f / l : 1f, x = right * k * 0.030f, y = ahead * k * 0.030f; if (l < 0.2f) return;
            var h = new HudLight(p.Soft); h.Line(0f, 0f, x, y, 0.0038f, White); h.Dot(x, y, 0.0125f, White); h.Into(p);
        }

        // Before the pilot's eyes: the horizon and a step every ten degrees, where they really are. The nose and where the weapon hits are drawn by TurretSight.
        // at: where a direction is on the screen, in units: degrees right of the nose, degrees above the horizon; null = behind you. pitch: the nose, up.
        // climb: metres a second; the bar stays beside the height, and goes with it.
        public static ScopePicture Pilot(float soft, float pitch, Func<float, float, float[]> at, float climb)
        {
            var p = new ScopePicture { Soft = soft }; float w = 0.0030f; var l = new HudLight(soft);
            int from = (int)Math.Round(pitch / 10f);
            for (int h = from - 3; h <= from + 3; h++)
            {
                if (Math.Abs(h) > 8) continue; bool flat = h == 0;
                foreach (int k in new[] { -1, 1 })
                {
                    var a = at(k * 7f, h * 10f); var b = at(k * (flat ? 14f : 9.7f), h * 10f); if (!Seen(a) || !Seen(b)) continue;
                    l.Line(a[0], a[1], b[0], b[1], flat ? w : w * 0.8f, White, flat ? 1f : 0.7f);
                    if (flat) { var c = at(k * 7f, -1f); if (c != null) l.Line(a[0], a[1], c[0], c[1], w, White); }      // the short ends point at the ground
                }
            }
            // Climbing or sinking: a bar beside the height, from its middle.
            const float X = 0.60f; l.Line(X, -0.16f, X, 0.16f, w * 0.8f, White, 0.7f); l.Line(X - 0.012f, 0f, X + 0.012f, 0f, w, White); float v1 = Math.Max(-1f, Math.Min(1f, climb / 10f)) * 0.16f; if (Math.Abs(v1) > 0.004f) l.Line(X, 0f, X, v1, 0.0075f, White);
            l.Into(p); return p;
        }
        // ---------- LT in the pilot's seat ----------
        public const float ZoomTime = 0.18f, SightTime = 0.5f, PilotZoom = 2f, SightZoom = 2.5f;      // seconds all the way; how many times nearer
        public static float Zoomed(float fov, float times) { return (float)(Math.Atan(Math.Tan(fov * Math.PI / 360.0) / times) * 360.0 / Math.PI); }
        static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }
        public static float Down(float raised) { return Smooth(raised / 0.6f); }               // the sight swings down first
        public static float Into(float raised) { return Smooth((raised - 0.4f) / 0.6f); }      // the view goes in while it arrives
        public const float SightRing = 25f;              // the lit ring of the Huey's sight, mil (PilotLooks.Reflex)
        // The light is only in the glass: it goes as the ring reaches the rim. apart: from the middle of the glass to the aim; all in units.
        public static float InGlass(float apart, float glass, float ring) { float room = glass - ring; return room <= 0f ? 0f : Math.Max(0f, Math.Min(1f, (room - apart) / (0.15f * glass) + 1f)); }

        static bool Seen(float[] q) { return q != null && Math.Abs(q[0]) < 1.1f && Math.Abs(q[1]) < 0.62f; }

        // The flight path stays in the picture: out of it, it waits at the edge.
        public static void Keep(ref float x, ref float y) { float l = (float)Math.Sqrt(x * x / (0.95f * 0.95f) + y * y / (0.72f * 0.72f)); if (l > 1f) { x /= l; y /= l; } }
        public const float SlowBelow = 8f;              // metres a second over the ground: below it the drift line shows

        // What is wrong with a camera, or null. m..: its picture's own numbers (width, height, depth, depth, perspective); one of them zero and nothing can be drawn.
        public static string Unusable(float x, float y, float z, float fx, float fy, float fz, float sx, float sy, float sz, float angle, float near, float far, float m00, float m11, float m22, float m23, float m32)
        {
            foreach (float q in new[] { x, y, z, fx, fy, fz, sx, sy, sz, angle, near, far, m00, m11, m22, m23, m32 }) if (float.IsNaN(q) || float.IsInfinity(q)) return "not a number";
            if (Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z))) > 100000f) return "far outside the map"; if (fx * fx + fy * fy + fz * fz < 0.5f) return "no direction"; if (Math.Abs(sx) < 0.001f || Math.Abs(sy) < 0.001f || Math.Abs(sz) < 0.001f) return "no size";
            if (angle < 0.5f || angle > 170f) return "a wrong angle"; if (near < 0.001f || far <= near) return "wrong planes"; if (Math.Abs(m00) < 0.0001f || Math.Abs(m11) < 0.0001f || Math.Abs(m23) < 0.0001f || Math.Abs(m32) < 0.0001f) return "an empty picture"; return null;
        }

        // Where the views have numbers and words, each as left, bottom, right, top in units. What else is drawn over the world keeps its own text off them.
        public static readonly float[][] PilotWords = { new[] { -0.82f, -0.24f, -0.46f, 0.06f }, new[] { 0.56f, -0.24f, 0.88f, 0.06f } };
        public static readonly float[][] PlainWords = { new[] { 0.52f, -0.17f, 0.88f, -0.02f } };      // ours, while the HUD with the same words is off: on the right in the windshield, off the panel
        public static float[][] GunnerWords(int steps, float wordY, float rangeY) { float half = (steps - 1) * 0.13f + 0.115f; return new[] { new[] { -half, wordY - 0.055f, half, wordY + 0.055f }, new[] { -0.13f, rangeY - 0.055f, 0.13f, rangeY + 0.055f } }; }
        public static bool Covers(float[][] words, float left, float bottom, float right, float top)
        {
            if (words != null) foreach (var w in words) if (left < w[2] && right > w[0] && bottom < w[3] && top > w[1]) return true; return false;
        }

        // A message beside the glass instead of over it: to the side with more room, no further out than it can go.
        public static float Beside(float[] pane, float middle, float half, float bottom, float top)
        {
            if (top < pane[1] || bottom > pane[3] || middle + half < pane[0] || middle - half > pane[2]) return middle; float gap = 0.03f, left = pane[0] - gap - half, right = pane[2] + gap + half; return middle - left <= right - middle ? left : right;
        }
        // Nothing moved by as much as a quarter of a pixel (the first number is a pixel).
        public static bool Same(float[] a, float[] b)
        {
            if (a == null || a.Length != b.Length) return false; float least = b[0] * 0.25f; for (int i = 0; i < b.Length; i++) if (Math.Abs(a[i] - b[i]) > (i == 1 ? b[1] * 0.0005f : least)) return false; return true;
        }

        public static string AmmoWord(VehicleWeaponKind k) { return k == VehicleWeaponKind.Rocket ? "ROCKETS" : k == VehicleWeaponKind.Missile ? "MISSILES" : k == VehicleWeaponKind.Bomb ? "BOMBS" : "GUN"; }
        // The line under the gun's name. big: one shell at a time. ammo below 0 = without end.
        public static string State(bool loading, bool big, int ammo) { return loading ? "LOADING" : big ? "LOADED" : ammo < 0 ? "READY" : ammo + (ammo == 1 ? " ROUND" : " ROUNDS"); }
        public static string Range(float metres) { return metres <= 0f || metres >= 2000f ? "--- m" : metres.ToString("0") + " m"; }
    }

    // The M163's sight works out by itself how far ahead of an aircraft to aim: the radar tells it how far that is and how it moves. So you keep its mark on the aircraft, not the barrels.
    internal static class LeadSight
    {
        public const float Within = 8f, Most = 130f, Settles = .15f, Span = 14f;      // how near to its middle the radar looks for one, degrees; the longest lead, thousandths; how long the mark takes to get there, s; the size of aircraft its ring fits, metres
        // Where the mark stands beside the line of the barrels, thousandths to the right and up. right, up: how fast the aircraft crosses, thousandths a second. So with the mark on it the barrels point ahead of it.
        public static void Mark(float right, float up, float metres, float shell, float gravity, out float x, out float y)
        {
            float t = shell <= 0f || metres <= 0f ? 0f : metres / shell; x = -right * t; y = -up * t; float l = (float)Math.Sqrt(x * x + y * y); if (l > Most) { x *= Most / l; y *= Most / l; }
            y -= VehicleSightModel.Drop(metres, shell, gravity);
        }
        // Half of what an aircraft of that size takes up at that distance, thousandths.
        public static float Ring(float metres) { return metres <= 0f ? 0f : Span / 2f / metres * 1000f; }
    }

    // Every vehicle looks through a sight of its own (Nick 2 Jan 2027: not all in the Abrams' style). The first step is the view while you don't aim.
    internal sealed class SightStyle
    {
        public string Id; public SightGlass Glass = SightGlass.Round; public bool Tube, Heat, Lead, Open; public float Dirt = 0.9f, Corner = -1f;      // Lead: rings to lead aircraft by, in place of the gunner's marks. Corner: of the glass, where it isn't the usual one. Open: no eyepiece around it, he looks through a glass of its own in the open, whose mark leads by itself (LeadSight)
        public float[] Steps;                       // what aiming offers; with Heat the last one again as a heat picture
        public int Choices { get { return Steps.Length + (Heat ? 1 : 0); } }
        public bool IsHeat(int i) { return Heat && i == Steps.Length; }
        public float Zoom(int i) { return Steps[Math.Max(0, Math.Min(Steps.Length - 1, i))]; }
        public string[] Names { get { var n = new string[Choices + 1]; n[0] = "1X"; for (int i = 0; i < Steps.Length; i++) n[i + 1] = Steps[i].ToString("0") + "X"; if (Heat) n[n.Length - 1] = "HEAT"; return n; } }

        // Steps: the Bradley's from its manual, the T-72's known; the others rounded from memory. Anything else (the game's own tanks, a helicopter's gunner) has the Abrams' screen.
        static readonly SightStyle[] All =
        {
            new SightStyle { Id = "abrams", Glass = SightGlass.Window, Tube = true, Heat = true, Dirt = 0.5f, Steps = new[] { 3f, 10f } },
            new SightStyle { Id = "t72", Steps = new[] { 8f } },
            new SightStyle { Id = "bradley", Heat = true, Dirt = 0.6f, Steps = new[] { 4f, 12f } },
            new SightStyle { Id = "bmp2", Steps = new[] { 6f } },
            new SightStyle { Id = "btr80", Steps = new[] { 4f } },
            new SightStyle { Id = "mtlb", Steps = new[] { 3f } },
            new SightStyle { Id = "shilka", Lead = true, Steps = new[] { 2f, 5f } },
            new SightStyle { Id = "m163", Open = true, Steps = new[] { 2f } },
            new SightStyle { Id = "stryker", Glass = SightGlass.Window, Heat = true, Dirt = 0.25f, Corner = 0.075f, Steps = new[] { 3f, 10f } },
            // Helicopter gunners.
            new SightStyle { Id = "apache", Glass = SightGlass.Window, Heat = true, Dirt = 0.25f, Corner = 0.075f, Steps = new[] { 4f, 12f } },
            new SightStyle { Id = "cobra", Heat = true, Dirt = 0.5f, Steps = new[] { 2f, 13f } },
            new SightStyle { Id = "mi24", Steps = new[] { 3f, 10f } },
            new SightStyle { Id = "littlebird", Glass = SightGlass.Window, Heat = true, Dirt = 0.15f, Corner = 0.055f, Steps = new[] { 4f, 12f } },      // its copilot's camera screen
        };
        public static SightStyle Of(string id) { foreach (var s in All) if (s.Id == id) return s; return All[0]; }
        public static System.Collections.Generic.IEnumerable<SightStyle> Every { get { return All; } }
    }
}
