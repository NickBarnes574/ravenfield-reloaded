// Co-op player identification (Nick 11 Dec, proposal https://claude.ai/artifact/P6fmbM8QTmjhTJtkhP3PuA): pure rules
// for the world-space marker above a human teammate. Distances are playtest starting values, scaled by the player's
// maximum marker distance setting. No Unity: tests in tests/PlayerTagTests.cs.
using System;

namespace RavenfieldController
{
    public enum NameTags { Contextual, IconOnly, AlwaysShowNames, Off }

    public struct TagLook
    {
        public float Icon;     // icon opacity 0..1 (0 = hidden)
        public float Scale;    // icon size factor (1 = full)
        public float Name;     // name pill opacity 0..1
        public bool Distance;  // show "NN m" under the diamond
    }

    public static class PlayerTagModel
    {
        public const float NameRange = 20f;      // name + icon inside this (Contextual)
        public const float FullRange = 100f;     // full-size icon inside this
        public const float FarScale = 0.6f, FarAlpha = 0.4f;   // at the maximum distance
        public const float LookAngle = 3f;       // degrees from the crosshair that reveal the name
        public const float FadeSeconds = 0.25f;

        // What the marker should look like now. visible = not behind terrain/buildings (or through-obstacles is on);
        // aimed = the player is looking at this teammate.
        public static TagLook Target(float dist, bool visible, bool aimed, NameTags mode, float maxDist, bool showDistance)
        {
            var t = new TagLook { Scale = 1f };
            if (mode == NameTags.Off || !visible || dist < 0f) return t;
            maxDist = Math.Max(10f, maxDist);
            if (dist > maxDist) return t;
            float full = Math.Min(FullRange, maxDist * 0.5f);   // a short maximum still keeps a fade band
            if (dist <= full) t.Icon = 1f;
            else
            {
                float k = (dist - full) / (maxDist - full);      // 0 at full, 1 at the maximum
                t.Icon = 1f + (FarAlpha - 1f) * k;
                t.Scale = 1f + (FarScale - 1f) * k;
            }
            bool name = mode == NameTags.AlwaysShowNames || (mode == NameTags.Contextual && (dist <= NameRange || aimed));
            t.Name = name ? 1f : 0f;
            t.Distance = showDistance;
            return t;
        }

        // Looking at a teammate: within LookAngle of the crosshair, widened up close so a body-sized target counts.
        public static bool Aimed(float angleDeg, float dist)
        {
            float body = dist > 0.1f ? (float)(Math.Atan2(1.0, dist) * 180.0 / Math.PI) : 90f;
            return angleDeg <= Math.Max(LookAngle, body);
        }

        // Smooth change toward a target: the whole 0..1 range takes FadeSeconds.
        public static float Approach(float cur, float target, float dt)
        {
            float step = dt / FadeSeconds;
            if (cur < target) return Math.Min(target, cur + step);
            return Math.Max(target, cur - step);
        }

        public static string DistanceText(float dist) { return ((int)Math.Round(dist)) + " m"; }

        // Long Steam names: ellipsis past max characters.
        public static string Clip(string name, int max)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = name.Trim();
            return name.Length <= max ? name : name.Substring(0, Math.Max(1, max - 1)).TrimEnd() + "…";
        }
    }
}
