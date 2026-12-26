// Fire support for Spec Ops, the pure part (tests/FireSupportTests.cs, runtime FireSupport.cs).
// Design approved by Nick 14 Dec (docs/fs-01): simulated off-map support that fires the game's own rounds, Off by default,
// a budget per mission, no infinite strikes; 26 Dec: called from the PDA, and some strikes must be laser guided.
//   - Artillery:        a barrage on the point.                    PDA, or binoculars + LB.
//   - Smoke line:       canisters in a row between two points.     PDA (a single screen across the view from binoculars).
//   - Precision strike: one guided bomb, on your laser.            Binoculars + LB only: you must see the target.
// Every number is provisional.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RavenfieldController
{
    internal enum FireKind { Artillery, Smoke, Strike }

    internal class FireSettings
    {
        public const string KOn = "x:fs01.on", KArtillery = "x:fs01.arty", KSmoke = "x:fs01.smoke", KStrike = "x:fs01.strike";
        public static readonly string[] Keys = { KOn, KArtillery, KSmoke, KStrike };
        public const int MaxCalls = 5;
        public bool On;
        public readonly int[] Calls = { 1, 2, 1 };

        public static int Default(FireKind k) { return k == FireKind.Smoke ? 2 : 1; }
        public static string Key(FireKind k) { return k == FireKind.Artillery ? KArtillery : k == FireKind.Smoke ? KSmoke : KStrike; }
        public int Total { get { return Calls[0] + Calls[1] + Calls[2]; } }

        public static FireSettings From(IDictionary<string, string> f)
        {
            var s = new FireSettings();
            if (f == null) return s;
            string v; int i;
            s.On = f.TryGetValue(KOn, out v) && v == "1";
            foreach (FireKind k in new[] { FireKind.Artillery, FireKind.Smoke, FireKind.Strike })
                if (f.TryGetValue(Key(k), out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) s.Calls[(int)k] = Math.Max(0, Math.Min(MaxCalls, i));
            return s;
        }
        public override string ToString() { return (On ? "On" : "Off") + " (artillery " + Calls[0] + ", smoke " + Calls[1] + ", precision strike " + Calls[2] + ")"; }
    }

    internal static class FireSupportModel
    {
        // ---------- artillery ----------
        public const int Rounds = 8;
        public const float ArtilleryDelay = 8f, RoundEvery = 0.9f, Spread = 18f;
        public const float RoundHeight = 150f, RoundSlant = 25f;     // fired from this high, this far off to the side
        // Rounds scatter evenly over the circle (square root of the radius), so the middle isn't hit more than the edge.
        public static V2 Scatter(double a, double b) { double r = Spread * Math.Sqrt(a), t = b * Math.PI * 2; return new V2((float)(Math.Cos(t) * r), (float)(Math.Sin(t) * r)); }

        // ---------- smoke ----------
        public const float SmokeDelay = 5f, CanisterGap = 9f, SmokeMax = 54f, SmokeDefault = 27f, CanisterEvery = 0.25f, CanisterHeight = 60f;
        public static float SmokeLength(float length) { return length < CanisterGap ? 0f : Math.Min(length, SmokeMax); }
        // Distances along the line; one canister for a point.
        public static List<float> Canisters(float length)
        {
            var l = new List<float>();
            float len = SmokeLength(length);
            int n = 1 + (int)Math.Ceiling(len / CanisterGap - 0.001f);
            for (int i = 0; i < n; i++) l.Add(n == 1 ? 0f : len * i / (n - 1));
            return l;
        }

        // ---------- precision strike ----------
        // The Skirmish plane is over its target 10 s after it appears and flies 100 m/s; the bomb leaves it early enough to fall there.
        public const float PlaneOver = 10f, ReleaseAt = 5f;
        public const float LaserPatience = 2f;       // glancing away this long before the release is fine
        public const float LaserJump = 40f;          // a spot further than this from the last one is another target: the bomb keeps the old one
        public const float LaserRange = 1500f;
        public const float SteerMax = 130f;          // meters per second sideways
        public const float StrikeSafe = 60f;

        // Seconds until something falling at vy (up = positive) has dropped `height`; g positive.
        public static float FallTime(float height, float vy, float g)
        {
            if (height <= 0f || g <= 0f) return 0f;
            return (float)((vy + Math.Sqrt(vy * vy + 2.0 * g * height)) / g);
        }

        // Sideways speed that brings the bomb over the spot a little before it lands, so the last bit is steep.
        public const float Early = 0.8f;
        public static V2 Steer(float dx, float dz, float seconds)
        {
            seconds = Math.Max(0.05f, seconds * Early);
            var v = new V2(dx / seconds, dz / seconds);
            return v.Length > SteerMax ? v * (SteerMax / v.Length) : v;
        }

        // ---------- rules ----------
        public const float DangerArtillery = Spread + 17f, ConfirmSeconds = 6f;
        public static float Danger(FireKind k) { return k == FireKind.Artillery ? DangerArtillery : k == FireKind.Strike ? StrikeSafe : 0f; }

        // Null = go. A close call has to be asked for twice.
        public static string Problem(FireKind k, bool configured, int left, string radio, bool hasPoint, bool roundFound, bool busy, bool laser)
        {
            if (!configured) return "Off in the match settings";
            if (left <= 0) return "None left";
            if (radio != null) return radio;
            if (!roundFound) return "This game has no round for it";
            if (busy) return "Another call is under way";
            if (k == FireKind.Strike && !laser) return "Mark it with your binoculars (hold LB)";
            return hasPoint ? null : "Aim at the ground";
        }

        // Smoke only hides; the other two make a stealth win impossible, like the earned call-ins.
        public static bool Combat(FireKind k) { return k != FireKind.Smoke; }

        public static string Name(FireKind k) { return k == FireKind.Artillery ? "Artillery" : k == FireKind.Smoke ? "Smoke line" : "Precision strike"; }
        public static string Word(FireKind k) { return k == FireKind.Artillery ? "Artillery" : k == FireKind.Smoke ? "Smoke" : "Strike"; }   // on the ring of the icon wheels
        public static string Detail(FireKind k)
        {
            return k == FireKind.Artillery ? "Eight rounds around the point" : k == FireKind.Smoke ? "A wall of smoke between two points" : "One guided bomb: keep your laser on the target";
        }
        public static string Icon(FireKind k) { return k == FireKind.Artillery ? "map-fire-support" : k == FireKind.Smoke ? "map-danger-zone" : "map-air-support"; }
    }
}
