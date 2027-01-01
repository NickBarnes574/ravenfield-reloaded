// The on-foot crosshair (Nick 31 Dec 2026: a modern one, by weapon type and by what you are doing), as numbers: which shape a
// weapon gets, how far it opens, when it fades, and where its strokes lie. Unity-free (tests/CrosshairTests.cs).
// Drawing and the game's side: Crosshair.cs. Approved pictures: docs/crosshair/.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum CrosshairKind { Rifle, Small, MachineGun, Shotgun, Launcher, Dot }

    // A filled box in whole pixels from the crosshair's middle, y down. The middle is a pixel corner or a pixel's middle, so both sides match.
    internal struct CrosshairBox { public float X, Y, W, H; }

    internal static class CrosshairModel
    {
        // Pixels at 1080p. The spotting indicators start at 186 from the middle of the screen (SpotModel): everything here stays inside Room.
        public const float Room = 176f, Line = 3f, Dot = 4f, Edge = 1f, MostOff = 90f, MostOpen = 80f, WalkOpen = 7f, AirOpen = 12f, RingLeast = 16f;
        public const float RingSide = 0.49f, RingDepth = 0.87f;        // each quarter of the ring runs 29 degrees to both sides: its sine and cosine
        public const float OpenIn = 0.03f, CloseIn = 0.11f, Fade = 0.10f, Settle = 0.15f, LearnIn = 0.3f, AfterShot = 0.5f, AfterMove = 0.7f, StillFor = 0.25f;     // seconds

        // gun = it fires bullets or rockets (false: knife, grenade, tool). flash = what the gun effects take it for, without its silencer.
        // The effects call every hard-hitting single shot a sniper: with a warhead it is a launcher (Carl Gustav), without a scope a rifle (Garand).
        public static CrosshairKind KindOf(bool gun, GunFlash flash, bool auto, bool shortRange, float blast, bool scoped)
        {
            if (!gun) return CrosshairKind.Dot;
            switch (flash)
            {
                case GunFlash.Shotgun: return CrosshairKind.Shotgun;
                case GunFlash.Launcher: case GunFlash.Rocket: case GunFlash.Cannon: return CrosshairKind.Launcher;
                case GunFlash.Sniper: return blast > 1f ? CrosshairKind.Launcher : scoped ? CrosshairKind.Dot : CrosshairKind.Rifle;
                case GunFlash.MachineGun: case GunFlash.Heavy: return CrosshairKind.MachineGun;
                case GunFlash.Pistol: return CrosshairKind.Small;
                default: return auto && shortRange ? CrosshairKind.Small : CrosshairKind.Rifle;
            }
        }

        // From the middle to where the strokes begin (ring and corners: to their line), closed.
        public static float Gap(CrosshairKind k) { return k == CrosshairKind.Rifle ? 9f : k == CrosshairKind.Small ? 11f : k == CrosshairKind.MachineGun ? 14f : k == CrosshairKind.Launcher ? 24f : 0f; }
        public static float Length(CrosshairKind k) { return k == CrosshairKind.Rifle ? 12f : k == CrosshairKind.Small ? 7f : k == CrosshairKind.MachineGun ? 16f : k == CrosshairKind.Launcher ? 9f : 0f; }

        // How far off the middle a shot can land, 1080p pixels. The game adds up to `spread` sideways to a direction of length 1.
        public static float SpreadPixels(float spread, float fov) { return Math.Max(0f, spread) * 540f / (float)Math.Tan(Math.Max(1f, fov) * Math.PI / 360.0); }

        // spread, sway: pixels at 1080p; speed: metres a second.
        public static float OpenFor(float spread, float sway, float speed, bool grounded)
        {
            return Math.Min(MostOpen, spread + sway + (grounded ? WalkOpen * Math.Min(1f, Math.Max(0f, speed - 0.3f) / 3f) : AirOpen));
        }

        // The widest it may open at 1080p, so that it stays clear of the spotting indicators wherever it sits. The longest strokes reach 32 further.
        public static float Widest(float off, float size) { return Math.Max(0f, Math.Min(MostOpen, (Room - off) / Math.Max(1f, size) - 32f)); }

        // Moves toward the goal: about two thirds of the way in `time` seconds, the same at any frame rate.
        public static float Ease(float at, float goal, float dt, float time) { return goal + (at - goal) * (float)Math.Exp(-Math.Max(0f, dt) / time); }
        public static float Open(float at, float goal, float dt) { return Ease(at, goal, dt, goal > at ? OpenIn : CloseIn); }
        public static float Show(float alpha, bool on, float dt) { return Math.Max(0f, Math.Min(1f, alpha + (on ? dt : -dt) / Fade)); }

        // Is the gun lying calmly, so that its rest can be read? Seconds since the last shot, and since it was last raised, reloaded, aimed or carried at a run.
        public static bool Calm(float sinceShot, float sinceMoved) { return sinceShot > AfterShot && sinceMoved > AfterMove; }

        // moved: metres the muzzle went since the last frame; turned: how far the barrel turned, radians. Walking and drawing are faster.
        public static bool Still(float moved, float turned, float dt) { return moved <= 0.05f * dt && turned <= 0.02f * dt; }

        // The point the barrel looks at, kept near the middle of the screen.
        public static void Keep(ref float x, ref float y)
        {
            float d = (float)Math.Sqrt(x * x + y * y); if (d <= MostOff) return;
            x *= MostOff / d; y *= MostOff / d;
        }

        public static float RingRadius(float open, float scale) { return (float)Math.Round(Math.Min(MostOpen, Math.Max(RingLeast, open)) * scale); }
        public static int Thick(float px, float scale) { return Math.Max(1, (int)Math.Round(px * scale)); }

        // The straight strokes, scale = screen pixels per 1080p pixel. The ring is drawn by Crosshair.cs.
        public static void Boxes(CrosshairKind k, float open, float scale, List<CrosshairBox> into)
        {
            into.Clear(); if (k == CrosshairKind.Dot || k == CrosshairKind.Shotgun) return;
            float t = Thick(Line, scale), h = t / 2f, g = h + Math.Max(1f, (float)Math.Round((Gap(k) + open - Line / 2f) * scale)), l = Math.Max(2f, (float)Math.Round(Length(k) * scale));
            if (k == CrosshairKind.Launcher)
            {
                foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                {
                    // the line's outer edge is g + t; the upright one stops where the flat one begins
                    into.Add(Box(sx, sy, g + t - l, g, g + t, g + t)); into.Add(Box(sx, sy, g, g + t - l, g + t, g));
                }
                return;
            }
            into.Add(new CrosshairBox { X = g, Y = -h, W = l, H = t }); into.Add(new CrosshairBox { X = -g - l, Y = -h, W = l, H = t });
            into.Add(new CrosshairBox { X = -h, Y = g, W = t, H = l }); into.Add(new CrosshairBox { X = -h, Y = -g - l, W = t, H = l });
        }

        static CrosshairBox Box(int sx, int sy, float x1, float y1, float x2, float y2)
        {
            return new CrosshairBox { X = sx > 0 ? x1 : -x2, Y = sy > 0 ? y1 : -y2, W = x2 - x1, H = y2 - y1 };
        }
    }
}
