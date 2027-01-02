// What the menus say about Reloaded's own missions (menu rebuild step 2, Nick 2 Jan 2027). The rules themselves live in the
// map's plugin; its goals are repeated here word for word. A map without a line here shows its cover picture and its name. Pure.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal struct MissionGoal { public int Place; public string Text; }   // Place = its number on the drawn map

    internal sealed class MissionInfo
    {
        public string Name;         // the map's display name
        public string Short;        // Home, one line
        public string About;        // Missions
        public string Map;          // the drawn map, a built-in picture; null = the cover
        public MissionGoal[] Goals = new MissionGoal[0];
    }

    internal static class MissionModel
    {
        static readonly MissionInfo[] all =
        {
            new MissionInfo
            {
                Name = "Mountain Base", Map = "art.map-mountain-base.jpg",
                Short = "Take the launch codes from the vault and stop the missile.",
                About = "An enemy base inside a mountain. A missile is ready, and the alarm starts its countdown.",
                Goals = new[] { new MissionGoal { Place = 1, Text = "Take the launch codes from the vault" }, new MissionGoal { Place = 13, Text = "Stop the missile launch" } },
            },
            new MissionInfo { Name = "Arctic Radar Station", Short = "An enemy radar station on a frozen fjord.", About = "An enemy radar station on a frozen fjord." },
        };

        public static MissionInfo Of(string mapName)
        {
            foreach (var m in all) if (string.Equals(m.Name, mapName, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        // The line under a mission's name. last = when it was played last, null = never.
        public static string Line(DateTime? last, bool won, DateTime now)
        {
            if (last == null) return "Not played yet";
            var d = last.Value;
            string day = d.Date == now.Date ? "today" : d.Date == now.Date.AddDays(-1) ? "yesterday" : d.ToString(d.Year == now.Year ? "d MMM" : "d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
            return (won ? "Completed " : "Played ") + day;
        }

        // The mission shown first: the one played last if it is ours, else the first one.
        public static int First(IList<string> scenes, string last) { int i = last != null ? scenes.IndexOf(last) : -1; return i >= 0 ? i : 0; }

        // Home's first line: what it starts, or why it can't. own = the first of our missions (a start before anything was played).
        public static string Start(string lastName, bool installed, string time, string own, bool coop, out bool can)
        {
            can = false;
            if (coop) return "Leave the co-op session first";
            if (installed) { can = true; return lastName + (string.IsNullOrEmpty(time) ? "" : "  ·  " + time); }
            if (own != null) { can = true; return own + "  ·  Day"; }
            return lastName != null ? lastName + " isn't installed" : "Choose a mission first";
        }
    }
}
