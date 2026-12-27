// SO-11 Enhanced Spec Ops balance: runtime. Picks this mission's main threats once the map facts are known (rules in
// So11ThreatModel.cs) and hands every other part settings with only those switched on. A failure leaves the settings as
// the player set them.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So11Threats
    {
        static List<MainThreat> now = new List<MainThreat>();
        static List<MainThreat> last = new List<MainThreat>();        // the mission before, this game session
        static bool limited;

        public static void Reset() { now = new List<MainThreat>(); limited = false; }

        // Is this one of the mission's main threats? With no limit: every threat that can come.
        public static bool Has(MainThreat t) { return now.Contains(t); }
        public static float FlareWeight(string kind) { var t = So11ThreatModel.OfFlare(kind); return limited && t.HasValue && Has(t.Value) ? So11ThreatModel.MainWeight : 1f; }
        public static float DogBonus { get { return limited && Has(MainThreat.Dogs) ? So11ThreatModel.DogChance : 0f; } }

        public static So01Settings Choose(So01Settings s, So11Facts f, EnemyStyle style, int seed)
        {
            try
            {
                int n = So11ThreatModel.Limit(s.Density, s.ThreatLimit);
                now = So11ThreatModel.Pick(s, style, f, seed, s.Seed != 0 ? null : last);     // a fixed encounter seed repeats
                last = now;
                limited = n != So11ThreatModel.NoLimit;
                var can = Enum.GetValues(typeof(MainThreat)).Cast<MainThreat>().Where(t => So11ThreatModel.Available(t, s, style, f)).ToList();
                So01Director.Write("SO-11 main threats: " + So11ThreatModel.Names(now) + " (" + (limited ? "limit " + n : "no limit") + "); held back: " + So11ThreatModel.Names(can.Where(t => !now.Contains(t))));
                return limited ? So11ThreatModel.Apply(s, now) : s;
            }
            catch (Exception e)
            {
                Reset();
                So01Director.Write("SO-11 threat limit FAILED, everything that is switched on may come: " + e);
                Plugin.Log.LogWarning("[SO11] threat limit failed: " + e.Message);
                return s;
            }
        }
    }
}
