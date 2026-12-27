// Fire support for Spec Ops, the pure part (tests/PdaTests.cs, runtime FireSupport.cs).
// Design approved by Nick 14 Dec (docs/fs-01): simulated off-map support, Off by default, a budget per mission, no infinite
// strikes. 26 Dec: called from the PDA, some strikes laser guided; then more types, based on the installed Workshop mod
// "Call-in Fire Support" (its drones left out), plus our own missile strike and bunker buster (docs/fs-01/FIRE_SUPPORT_TYPES.md).
//   - Guns:     artillery, mortars, rockets, smoke line, gas.
//   - Aircraft: precision strike (one guided bomb on your laser: binoculars only), strafing run, gunship, door gunners.
//   - Missiles: missile strike (one very large blast), bunker buster (goes through roofs, kills inside).
// Every number is provisional.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    // The first three keep their numbers.
    internal enum FireKind { Artillery, Smoke, Strike, Mortars, Rockets, Gas, Strafe, Gunship, DoorGuns, Missile, Buster }
    internal enum FireGroup { Guns, Aircraft, Missiles }

    // One type of support, in numbers. Barrages, missile and buster use all of them; aircraft fly the mod's own routine.
    internal class FireSpec
    {
        public string Key, Name, Word, Icon, Detail;      // match setting, full name, the one word on the ring, icon id, the plate's line
        public FireGroup Group;
        public int Calls = 1;                             // default budget
        public bool Mod;                                  // needs the Workshop mod Call-in Fire Support
        public float Delay;                               // seconds from the call to the first hit
        public int Rounds; public float Every, Spread;    // a barrage
        public float Damage, Blast;                       // health damage in the middle, 0 at Blast meters (100 = a soldier)
        public float Danger;                              // friendlies this close: ask twice
    }

    internal class FireSettings
    {
        public const string KOn = "x:fs01.on", KMax = "x:fs01.max";
        public static readonly FireKind[] Kinds = (FireKind[])Enum.GetValues(typeof(FireKind));
        public static readonly string[] Keys = AllKeys();
        public const int MaxCalls = 5, MaxLimit = 20, DefaultLimit = 6;
        public bool On;
        public readonly int[] Calls = Kinds.Select(Default).ToArray();
        public int Limit = DefaultLimit;                  // calls of any type together, per mission

        static string[] AllKeys() { var l = new List<string> { KOn, KMax }; l.AddRange(Kinds.Select(Key)); return l.ToArray(); }
        public static int Default(FireKind k) { return FireSupportModel.Spec(k).Calls; }
        public static string Key(FireKind k) { return FireSupportModel.Spec(k).Key; }
        public int Total { get { return Math.Min(Limit, Calls.Sum()); } }

        public static FireSettings From(IDictionary<string, string> f)
        {
            var s = new FireSettings();
            if (f == null) return s;
            string v;
            s.On = f.TryGetValue(KOn, out v) && v == "1";
            s.Limit = Number(f, KMax, s.Limit, 1, MaxLimit);
            foreach (var k in Kinds) s.Calls[(int)k] = Number(f, Key(k), s.Calls[(int)k], 0, MaxCalls);
            return s;
        }
        static int Number(IDictionary<string, string> f, string key, int otherwise, int min, int max)
        {
            string v; int i;
            return f.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? Math.Max(min, Math.Min(max, i)) : otherwise;
        }
        public override string ToString() { return (On ? "On" : "Off") + " (at most " + Limit + ": " + string.Join(", ", Kinds.Select(k => FireSupportModel.Word(k).ToLowerInvariant() + " " + Calls[(int)k]).ToArray()) + ")"; }
    }

    internal static class FireSupportModel
    {
        // ---------- the types ----------
        static readonly FireSpec[] specs =
        {
            new FireSpec { Key = "x:fs01.arty", Name = "Artillery", Word = "Artillery", Icon = "tactical.map-fire-support", Group = FireGroup.Guns, Detail = "Eight heavy shells around the point",
                Delay = ArtilleryDelay, Rounds = 8, Every = 0.9f, Spread = Spread, Damage = 450f, Blast = 14f, Danger = Spread + 17f },
            new FireSpec { Key = "x:fs01.smoke", Name = "Smoke line", Word = "Smoke", Icon = IconId.Cloud, Group = FireGroup.Guns, Detail = "A wall of smoke between two points", Calls = 2, Delay = SmokeDelay },
            new FireSpec { Key = "x:fs01.strike", Name = "Precision strike", Word = "Strike", Icon = IconId.Crosshair, Group = FireGroup.Aircraft, Detail = "One guided bomb: keep your laser on the target", Delay = PlaneOver, Danger = StrikeSafe },
            new FireSpec { Key = "x:fs01.mortar", Name = "Mortars", Word = "Mortars", Icon = "tactical.role-heavy-weapons", Group = FireGroup.Guns, Mod = true, Detail = "Twelve light rounds, quick and close together",
                Delay = 5f, Rounds = 12, Every = 0.6f, Spread = 12f, Damage = 250f, Blast = 8f, Danger = 24f },
            new FireSpec { Key = "x:fs01.rockets", Name = "Rocket barrage", Word = "Rockets", Icon = IconId.Flame, Group = FireGroup.Guns, Mod = true, Detail = "Twenty rockets over a wide area",
                Delay = 12f, Rounds = 20, Every = 0.25f, Spread = 35f, Damage = 400f, Blast = 12f, Danger = 52f },
            new FireSpec { Key = "x:fs01.gas", Name = "Gas mortars", Word = "Gas", Icon = IconId.Biohazard, Group = FireGroup.Guns, Mod = true, Detail = "A cloud about 80 m wide for half a minute. It hurts your squad too",
                Delay = 6f, Rounds = 3, Every = 0.6f, Spread = 12f, Damage = 0f, Blast = 2f, Danger = 65f },
            new FireSpec { Key = "x:fs01.strafe", Name = "Strafing run", Word = "Strafe", Icon = "tactical.vehicle-fighter", Group = FireGroup.Aircraft, Mod = true, Detail = "A jet rakes a long line through the point with its cannon",
                Delay = 23f, Damage = 300f, Blast = 6f, Danger = 25f },
            new FireSpec { Key = "x:fs01.gunship", Name = "Gunship", Word = "Gunship", Icon = "tactical.vehicle-attack-helicopter", Group = FireGroup.Aircraft, Mod = true, Detail = "An attack helicopter opens with rockets, then circles for about 45 seconds",
                Delay = 29f, Damage = 400f, Blast = 10f, Danger = 45f },
            new FireSpec { Key = "x:fs01.doorguns", Name = "Door gunners", Word = "Guns", Icon = "tactical.vehicle-transport-helicopter", Group = FireGroup.Aircraft, Mod = true, Detail = "A transport helicopter circles for about 70 seconds with both miniguns",
                Delay = 35f },
            new FireSpec { Key = "x:fs01.missile", Name = "Missile strike", Word = "Missile", Icon = IconId.Rocket, Group = FireGroup.Missiles, Detail = "One very large blast. Solid walls protect",
                Delay = 20f, Damage = 2500f, Blast = 45f, Danger = 65f },
            new FireSpec { Key = "x:fs01.buster", Name = "Bunker buster", Word = "Buster", Icon = IconId.Bomb, Group = FireGroup.Missiles, Detail = "Destroys the vehicle it hits. On a building it kills on every floor below",
                Delay = 14f, Damage = 1500f, Blast = 12f, Danger = 32f },
        };
        public static FireSpec Spec(FireKind k) { return specs[(int)k]; }
        public static string GroupName(FireGroup g) { return g.ToString(); }
        public static string GroupIcon(FireGroup g) { return g == FireGroup.Guns ? "tactical.map-fire-support" : g == FireGroup.Aircraft ? "tactical.map-air-support" : IconId.Rocket; }

        // ---------- artillery ----------
        public const float ArtilleryDelay = 8f, Spread = 18f;
        public const float RoundHeight = 150f;       // a round comes down from this high over the point
        // Rounds scatter evenly over the circle (square root of the radius), so the middle isn't hit more than the edge.
        public static V2 Scatter(double a, double b, float spread = Spread) { double r = spread * Math.Sqrt(a), t = b * Math.PI * 2; return new V2((float)(Math.Cos(t) * r), (float)(Math.Sin(t) * r)); }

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

        // ---------- strafing run ----------
        // The mod's jet flies along its own x axis and its rounds land from 170 m before the point to 130 m after it.
        public const float StrafeBefore = 170f, StrafeAfter = 130f;
        // How far p (relative to the point) is from the strip, for a run along `heading` (radians, x = cos, z = sin).
        public static float FromStrip(float x, float z, double heading)
        {
            double c = Math.Cos(heading), n = Math.Sin(heading), along = x * c + z * n, across = z * c - x * n;
            double past = Math.Max(0.0, Math.Max(-StrafeBefore - along, along - StrafeAfter));
            return (float)Math.Sqrt(across * across + past * past);
        }
        // The heading that keeps the strip furthest from your side.
        public static double StrafeHeading(IList<V2> friends, out float nearest)
        {
            double best = 0; nearest = -1f;
            for (int i = 0; i < 24; i++)
            {
                double h = i * Math.PI / 12;
                float n = 9999f;
                foreach (var f in friends) n = Math.Min(n, FromStrip(f.X, f.Y, h));
                if (n > nearest + 0.01f) { nearest = n; best = h; }
            }
            return best;
        }

        // ---------- missiles ----------
        public const float MissileSpeed = 260f, MissileRange = 1000f;        // seen for about four seconds
        public const float MissileSteep = 50f, BusterSteep = 82f;            // degrees below the horizon
        public const float ShakeRange = 350f;
        public static float Shake(float distance) { return distance >= ShakeRange ? 0f : 14f * (1f - distance / ShakeRange); }

        // ---------- bunker buster ----------
        public const float RoomHeight = 1.7f, BusterDepth = 16f, RoomBlast = 14f, RoomDamage = 400f, FloorEvery = 0.12f;
        // Vehicles and crates this close to the point of impact (measured to their hull, not their center) are destroyed at once,
        // whatever their health and armor. The game's own splash damage goes by the distance to the center, which let a bomber
        // that was hit dead on survive (27 Dec run).
        public const float WreckDamage = 100000f, RoomWreck = 6f;
        public static float Wreck(FireKind k) { return k == FireKind.Missile ? 12f : k == FireKind.Buster ? 5f : 0f; }
        public const int MaxFloors = 5;
        // Heights of the surfaces below the point of impact, from the roof (first) down: the floors with room to stand above them.
        public static List<int> Rooms(IList<float> heights)
        {
            var l = new List<int>();
            for (int i = 1; i < heights.Count && l.Count < MaxFloors; i++)
            {
                if (heights[0] - heights[i] > BusterDepth) break;
                if (heights[i - 1] - heights[i] >= RoomHeight) l.Add(i);
            }
            return l;
        }
        // Inside, walls don't help: what someone `d` meters away takes.
        public static float RoomHit(float d) { return d >= RoomBlast ? 0f : RoomDamage * (1f - d / RoomBlast); }

        // ---------- rules ----------
        public const float DangerArtillery = Spread + 17f, ConfirmSeconds = 6f;
        public static float Danger(FireKind k) { return Spec(k).Danger; }

        // Null = go. A close call has to be asked for twice.
        public static string Problem(FireKind k, bool configured, int left, int leftAll, string radio, bool hasPoint, bool roundFound, bool busy, bool laser)
        {
            if (!configured) return "Off in the match settings";
            if (left <= 0) return "None left";
            if (leftAll <= 0) return "No calls left in this mission";
            if (radio != null) return radio;
            if (!roundFound) return Spec(k).Mod ? NeedsMod : "This game has no round for it";
            if (busy) return "Another one is under way";
            if (k == FireKind.Strike && !laser) return "Mark it with your binoculars (hold LB)";
            return hasPoint ? null : "Aim at the ground";
        }
        public const string NeedsMod = "Needs the Workshop mod Call-in Fire Support";

        // Smoke only hides; everything else makes a stealth win impossible, like the earned call-ins.
        public static bool Combat(FireKind k) { return k != FireKind.Smoke; }

        public static string Name(FireKind k) { return Spec(k).Name; }
        public static string Word(FireKind k) { return Spec(k).Word; }   // on the ring of the icon wheels
        public static string Detail(FireKind k) { return Spec(k).Detail; }
        public static string Icon(FireKind k) { return Spec(k).Icon; }
    }
}
