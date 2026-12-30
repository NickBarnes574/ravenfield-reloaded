// The demolition soldier's C4 (Nick, 30 Dec: "someone carries C4 that can blow these installations up easier than other units").
// Rules: DemolitionModel (JammerModel.cs). Who has it: SquadRoles, SquadJob.Demolition. You plant it yourself with Use while he is
// close, or send him from the squad wheel, under More. Targets: drone jammers and the air defense radar.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using M = RavenfieldController.DemolitionModel;

namespace RavenfieldController
{
    internal static class Demolition
    {
        internal class Target
        {
            public string Name = ""; public GameObject Go; public DroneJammers.Jammer Jammer;
            public bool Open { get { return Jammer != null ? Jammer.Live && Jammer.Fuse < 0f : RadarSabotage.Open == Go && Go != null; } }
            public void Plant(Actor by) { if (!Open) return; if (Jammer != null) DroneJammers.Plant(Jammer, by); else if (Take()) RadarSabotage.Plant(by); }
        }

        internal static int Left { get; private set; }
        internal static void Fill() { Left = M.Charges; }
        internal static bool Take() { if (Left <= 0) return false; Left--; return true; }

        static Actor Holder { get { return SquadRoles.Holder(SquadJob.Demolition); } }
        static float Away(Actor a, Vector3 p) { return a == null ? 0f : Vector3.Distance(a.Position(), p); }

        // You can plant one now.
        internal static bool InHand
        {
            get { var a = Holder; var me = LocalPlayer.actor; return SquadRoles.Active && me != null && M.Problem(SquadRoles.Block(SquadJob.Demolition), a != null, a == me, Away(a, me.Position()), Left) == null; }
        }

        internal static List<Target> Targets()
        {
            var l = DroneJammers.Standing.Where(j => j.Fuse < 0f).Select(j => new Target { Name = "jammer", Go = j.Go, Jammer = j }).ToList();
            if (RadarSabotage.Open != null) l.Add(new Target { Name = "radar", Go = RadarSabotage.Open });
            return l;
        }

        public static void AddItems(List<WheelItem> items)
        {
            var me = LocalPlayer.actor; var a = Holder; if (a == null || a == me) return;
            var t = Targets().OrderBy(x => Away(me, x.Go.transform.position)).FirstOrDefault(); if (t == null || Away(me, t.Go.transform.position) > M.SendRange) return;
            string why = M.Sending(SquadRoles.Block(SquadJob.Demolition), true, false, SquadRoles.Blasting(a), a.IsSeated(), Left, Away(a, t.Go.transform.position));
            items.Add(new WheelItem("C4", () => SquadRoles.SendToBlast(t), "He walks to the " + t.Name + ", plants C4 and gets clear")
                { Name = "Blow up the " + t.Name, Sub = why ?? "sends " + a.name, Enabled = why == null, Badge = Left.ToString(), Icon = TacticalArt.Art(SquadRolesModel.Icon(SquadJob.Demolition)) });
        }
    }
}
