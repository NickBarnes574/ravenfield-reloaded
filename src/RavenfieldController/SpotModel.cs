// Spotting indicators (Nick 30 Dec 2026: our own instead of the game's, and a camera must be told apart from an enemy), as numbers:
// when one shows, how full it is, when it is red, which ones fit round the crosshair. Unity-free (tests/SpotTests.cs).
// Drawing and the game's side: SpotIndicators.cs. Look: docs/spotting/SPOTTING_RUN.md.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum SpotKind { Soldier = 0, Camera = 1, Sentry = 2, Vehicle = 3 }

    // One watcher: a soldier, a vehicle's crew, a camera or a sentry gun.
    internal sealed class SpotEntry
    {
        public SpotKind Kind; public float Sure; public bool You;     // You = it is you they are noticing, not a squadmate
        public float X, Y, Z;                                         // where it is
        public float Alpha, HeardAt = -100f, SpottedAt = -100f;

        // News from the watcher. A sensor that gets surer of somebody else is not about you; while it calms down, it still is.
        public void Hear(float sure, bool you, float now)
        {
            if (you) You = true; else if (sure > Sure + 0.0001f) You = false;
            Sure = Math.Max(0f, Math.Min(1f, sure)); HeardAt = now;
            if (Sure >= 1f) SpottedAt = now;
        }
        public bool Red(float now) { return now - SpottedAt < SpotModel.RedFor; }
        public bool Fresh(float now) { return now - HeardAt < SpotModel.Silence || Red(now); }
        public float Fill(float now) { return Red(now) ? 1f : Sure; }
        // Comes in quickly, goes out softly. False = gone.
        public bool Step(float now, float dt)
        {
            bool on = Fresh(now) && (Sure > SpotModel.Least || Red(now));
            Alpha = Math.Max(0f, Math.Min(1f, Alpha + (on ? dt / SpotModel.In : -dt / SpotModel.Out)));
            return on || Alpha > 0f;
        }
    }

    internal static class SpotModel
    {
        public const float RedFor = 1.4f, Silence = 0.3f, Least = 0.02f, In = 0.12f, Out = 0.35f;
        public const int Most = 5;                    // round the crosshair, as many as the game's own
        public const float Together = 14f;            // degrees: two of a kind this close are one arrow

        // Sizes at 1080p. Art: tools/gen_spot.py draws ArtW x ArtH, its lower edge ArtFrom from the crosshair.
        public const float Radius = 200f, HalfAngle = 26f, ArtW = 200f, ArtH = 72f, ArtFrom = 166f;
        public const float Badge = 34f, BadgeAt = 236f, Triangle = 26f;

        public static bool Sensor(SpotKind k) { return k == SpotKind.Camera || k == SpotKind.Sentry; }

        // Clockwise degrees from straight ahead, for a view that looks along (fx, fz).
        public static float Angle(float fx, float fz, float dx, float dz)
        {
            double a = (Math.Atan2(dx, dz) - Math.Atan2(fx, fz)) * 180.0 / Math.PI;
            return (float)(a - 360.0 * Math.Floor((a + 180.0) / 360.0));
        }

        // The part of the art that is filled, from its middle to both ends: half its width, 0..0.5.
        public static float HalfFill(float fill)
        {
            fill = Math.Max(0f, Math.Min(1f, fill));
            return fill >= 1f ? 0.5f : (float)Math.Min(0.5, Math.Sin(HalfAngle * fill * Math.PI / 180.0) * (Radius + 8f) / ArtW);
        }

        // Which get an arrow: about you, the surest first, and no two of the same shape on top of each other.
        public static List<int> Pick(IList<SpotEntry> all, IList<float> angles, float now)
        {
            var order = new List<int>(); var got = new List<int>();
            for (int i = 0; i < all.Count; i++) if (all[i].You) order.Add(i);
            order.Sort((a, b) => { int c = all[b].Fill(now).CompareTo(all[a].Fill(now)); return c != 0 ? c : a.CompareTo(b); });
            foreach (int i in order)
            {
                if (got.Count >= Most) break;
                bool free = true;
                foreach (int j in got)
                    if (Sensor(all[i].Kind) == Sensor(all[j].Kind) && Math.Abs(Angle(0f, 1f, (float)Math.Sin((angles[i] - angles[j]) * Math.PI / 180.0), (float)Math.Cos((angles[i] - angles[j]) * Math.PI / 180.0))) < Together) { free = false; break; }
                if (free) got.Add(i);
            }
            return got;
        }
    }
}
