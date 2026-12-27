// The PDA beacon (Nick, 27 Dec 01:19 UTC: "they can't just blow up all the objectives without moving at all"), the pure
// part. Runtime in Beacon.cs, tests in tests/PdaTests.cs. Distances are meters.
//   - One per mission. The radio operator carries it; you set it up where you stand, pick it up and move it as often as you like.
//   - The PDA opens only within its range, looks only at what is within its range, and fire support lands only there.
using System;

namespace RavenfieldController
{
    internal enum BeaconState { Carried, Linking, Online }
    internal enum BeaconAct { SetUp, PickUp, TooFar, OperatorFar }

    // Use picks it up on the press. One that began elsewhere (getting out of a vehicle, taking over a soldier) doesn't count, and
    // what is left of the press after picking it up does nothing else.
    internal sealed class BeaconGrab
    {
        bool fresh = true;
        public bool Spent { get; private set; }

        // True = pick it up now.
        public bool Update(bool atHand, bool down)
        {
            if (!down) { fresh = true; Spent = false; return false; }
            bool go = fresh && atHand;
            fresh = false;
            if (go) Spent = true;
            return go;
        }
    }

    internal static class BeaconModel
    {
        // 500 m is Nick's number (27 Dec 01:26 UTC; 250 m felt really short). Small maps get less, or one beacon would cover them.
        public const float RangeMax = 500f, RangeMin = 240f, MapShare = 0.8f;
        public const float LinkSeconds = 4f;
        public const float CarrierRange = 40f;      // the radio operator has to be about this close to hand it over
        public const float PickUpRange = 5f;
        public const float UseReach = 2.5f, UseHeight = 2f, UseAngle = 60f;     // Use (hold X): next to it and looking its way

        // Would Use pick it up from here? flat and height = from your feet to it, angle = between your view and it.
        public static bool AtHand(float flat, float height, float angle)
        {
            return flat <= UseReach && Math.Abs(height) <= UseHeight && (flat <= 0.8f || angle <= UseAngle);
        }

        public static float Range(float mapHalf) { return Math.Max(RangeMin, Math.Min(RangeMax, mapHalf * MapShare)); }

        // Half the map's width. size = the minimap camera's own half height when it is orthographic, 0 when it isn't: Workshop maps
        // can have a perspective one (Spencer Mill's), which sees this much from its height above the ground. flags = half the
        // distance between the outermost flags, a map is never smaller than that.
        public static float MapHalf(float size, float height, float fov, float flags)
        {
            float seen = size > 0f ? size : height > 0f && fov > 0f && fov < 170f ? height * (float)Math.Tan(fov * Math.PI / 360.0) : 0f;
            float half = Math.Max(seen, flags);
            return half > 1f ? half : 400f;
        }

        // What holding the button does. carrier = meters to the radio operator (0 = you, or nobody in particular has it).
        public static BeaconAct Act(BeaconState s, float carrier, float beacon)
        {
            if (s == BeaconState.Carried) return carrier <= CarrierRange ? BeaconAct.SetUp : BeaconAct.OperatorFar;
            return beacon <= PickUpRange ? BeaconAct.PickUp : BeaconAct.TooFar;
        }

        // Why the PDA can't be used where you stand, null = go ahead. button = "hold D-pad right" or "hold P".
        public static string Block(BeaconState s, float away, float range, string button)
        {
            if (s == BeaconState.Carried) return "Set up the beacon first (" + button + ")";
            if (s == BeaconState.Linking) return "The beacon is still linking";
            return away <= range ? null : "The beacon is " + Meters(away) + " m away, it reaches " + Meters(range) + " m";
        }

        // Why a call can't land there, null = go ahead.
        public static string Reach(BeaconState s, bool hasPoint, float away, float range)
        {
            if (s == BeaconState.Carried) return "Set up the beacon first";
            if (s == BeaconState.Linking) return "The beacon is still linking";
            return !hasPoint || away <= range + 1f ? null : "Out of the beacon's range, " + Meters(away - range) + " m too far";
        }

        // Keeps the middle of the view inside the circle.
        public static V2 Keep(V2 fromBeacon, float range)
        {
            float m = fromBeacon.Length;
            return m <= range ? fromBeacon : fromBeacon * (range / m);
        }

        static string Meters(float m) { return Math.Ceiling(m).ToString("0"); }
    }
}
