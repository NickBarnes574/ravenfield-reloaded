// How far soldiers can make somebody out (Nick, 1 Jan 2027: "enemy and friendly AI can spot each other from miles away, which needs
// to be fixed"). Pure rules, no Unity: tests/SightTests.cs. In the game: Sight.cs.
// The game's own limit is 1000 m (500 m for alerted Spec Ops enemies), somebody who has just fired has no limit at all, and fog does
// the rest. On a clear map like Mountain Base the fog does nothing, so everybody saw everybody. The numbers are provisional.
using System;

namespace RavenfieldController
{
    internal static class SightModel
    {
        public enum Viewer { Soldier, Marksman, Crew, Aircraft }     // Crew = in a ground vehicle, a boat or at a mounted gun
        public enum Seen { Person, Vehicle, Air }

        public const float Soldier = 200f, Marksman = 350f, Crew = 250f, Aircraft = 450f;      // meters, a person by day
        public const float VehicleFromFoot = 400f, VehicleFromVehicle = 600f, VehicleFromAir = 1000f;
        public const float Night = 0.6f;                  // a person who doesn't fire, at night
        public const float Shot = 1.25f;                  // somebody who has just fired: smoke and flash, at night too
        public const float CalmShot = 200f;               // the same for someone who doesn't know about the enemy yet
        public const float Keep = 1.25f;                  // somebody already spotted stays in sight a little farther, so nobody flickers

        // Meters. calm = doesn't know about the enemy yet: below this the game's own shorter distance (100 m by day) still counts.
        public static float Limit(Viewer who, Seen what, bool night, bool fired, bool calm, bool spotted)
        {
            if (what == Seen.Air) return float.MaxValue;  // the game's own
            float m;
            if (what == Seen.Vehicle) m = who == Viewer.Aircraft ? VehicleFromAir : who == Viewer.Crew ? VehicleFromVehicle : VehicleFromFoot;
            else
            {
                m = who == Viewer.Aircraft ? Aircraft : who == Viewer.Crew ? Crew : who == Viewer.Marksman ? Marksman : Soldier;
                if (fired && calm) return Math.Min(m, CalmShot);
                if (fired) return m * Math.Max(Shot, spotted ? Keep : 1f);      // never both: stacked, a marksman saw 547 m and a helicopter 703 m
                if (night) m *= Night;
            }
            return spotted ? m * Keep : m;
        }
    }
}
