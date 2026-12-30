// Bigger squads get noticed sooner (Nick, 30 Dec 2026: "risk vs reward ... make sacrifices and strategic decisions"; he chose this one
// on the decision card). Pure rules, no Unity: tests/SquadStealthTests.cs. In the game: SquadStealth.cs.
// Someone who doesn't know about you sees a group from farther away and makes it out faster the more of you stand together. Four
// together = the game's own values. Only soldiers close to each other count, so you can leave the others behind and go in with two.
// The numbers are provisional.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal static class SquadStealthModel
    {
        public const string KOn = "x:so01.squadsize";     // Spec Ops match rule, default On ("0" = off)
        public const float Together = 40f;                // meters: closer than this is one group
        public const float Tick = 0.5f;                   // seconds between two counts
        public const int Normal = 4, Most = 8;            // people, you included
        const float Step = 0.1f;

        // How much farther and faster a group of this many people is noticed: 1 = 0.7, 4 = 1, 8 = 1.4.
        public static float Factor(int people) { return 1f + (Math.Max(1, Math.Min(Most, people)) - Normal) * Step; }

        // For each soldier: how many stand together with him, himself included. at = x, z.
        public static int[] Groups(IList<float[]> at)
        {
            var r = new int[at.Count];
            for (int i = 0; i < r.Length; i++)
                foreach (var o in at) { float x = o[0] - at[i][0], z = o[1] - at[i][1]; if (x * x + z * z <= Together * Together) r[i]++; }
            return r;
        }

        // Squad screen, native = the game's own distance for a guard. Rounded, because patrols and marksmen see farther.
        public static string Brief(int people, float native) { return "Guards notice you together from about " + (int)(Math.Round(native * Factor(people) / 5f) * 5) + " m"; }
        public const string Nobody = "This place stays empty. A smaller squad is harder to notice.";
        public const string On = "Unaware enemies see a big group from farther away. Leave soldiers behind to sneak in";
        public const string Off = "Enemies notice a big group no sooner than a small one";
    }
}
