// The PDA beacon (Nick, 27 Dec 01:19 UTC: "they can't just blow up all the objectives without moving at all"), the pure
// part. Runtime in Beacon.cs, tests in tests/PdaTests.cs. Distances are meters.
//   - One per mission. The radio operator carries it; you set it up where you stand, pick it up and move it as often as you like.
//   - The PDA opens only within its range, looks only at what is within its range, and fire support lands only there.
using System;

namespace RavenfieldController
{
    internal enum BeaconState { Carried, Linking, Online }
    internal enum BeaconAct { SetUp, PickUp, TooFar, OperatorFar }

    internal static class BeaconModel
    {
        // Missions start 320 m or more from the nearest objective (his logs of 26 Dec), so nothing can be hit from the landing
        // zone. Small maps get a smaller range for the same reason.
        public const float RangeMax = 250f, RangeMin = 120f, MapShare = 0.4f;
        public const float LinkSeconds = 4f;
        public const float CarrierRange = 40f;      // the radio operator has to be about this close to hand it over
        public const float PickUpRange = 5f;

        public static float Range(float mapHalf) { return Math.Max(RangeMin, Math.Min(RangeMax, mapHalf * MapShare)); }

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
