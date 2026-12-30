// Who has the binoculars in Spec Ops (Nick, 30 Dec 2026: "maybe the squad leader has the binoculars. If he goes down, the RTO could take
// them"). You lead, so you start with them. When you fall and go on as a squadmate, the radio operator has them; near them the binoculars
// button gets them back, without a menu. No radio operator left: nobody has them until somebody takes that role. Only with squad
// specialists and only when you brought a radio operator; everywhere else the slot works as always.
using UnityEngine;
using M = RavenfieldController.SquadRolesModel;

namespace RavenfieldController
{
    internal static class LeaderGlass
    {
        static Actor with; static bool lost;                 // neither = you

        static bool On { get { return SquadRoles.Active && ExtraSlots.BinocularsOn && ExtraSlots.Three; } }
        public static bool Yours { get { return !On || ReferenceEquals(with, null) && !lost; } }
        // The button still works then: it asks for them.
        public static bool Elsewhere { get { return !Yours && ExtraSlots.EntryFor(ExtraSlots.Kind.Binoculars) != null; } }

        internal static void Reset() { with = null; lost = false; }

        // You fell and go on as "taken". Before the game puts you there: what you carry then is spawned at once.
        internal static void BeforeTakeover(Actor player, Actor taken)
        {
            if (!On) return;
            if (with == taken) { with = null; return; }
            if (!Yours || !SquadRoles.Brought(SquadJob.Radio)) return;
            var radio = SquadRoles.Holder(SquadJob.Radio);
            if (radio == taken) return;
            if (radio == null) { Lose(); return; }
            with = radio; Toast.Show(radio.name + " has the binoculars now", 4f); SquadRoles.Note(radio.name + " has the binoculars");
        }

        // Two living soldiers trade places: the binoculars of the one you go on as are yours.
        internal static void Swapped(Actor a, Actor b)
        {
            var me = LocalPlayer.actor;
            if (On && !ReferenceEquals(with, null) && (a == me || b == me) && with == (a == me ? b : a)) GiveTo(me);
        }

        static void Lose() { with = null; lost = true; SquadRoles.Note("nobody has the binoculars"); }

        // They go with the radio while you don't have them.
        internal static void Tick()
        {
            if (Yours) return;
            var radio = SquadRoles.Holder(SquadJob.Radio);
            if (radio != null && radio != with) { GiveTo(radio); Toast.Show(radio == LocalPlayer.actor ? "You have the binoculars" : radio.name + " has the binoculars now", 3f); }
            else if (!lost && (with == null || with.dead)) Lose();
        }

        static void GiveTo(Actor a)
        {
            bool you = a == LocalPlayer.actor; lost = false; with = you ? null : a;
            if (you) ExtraSlots.Put(a, ExtraSlots.BinocularSlot, ExtraSlots.EntryFor(ExtraSlots.Kind.Binoculars));
            SquadRoles.Note((you ? "you have" : a.name + " has") + " the binoculars");
        }

        // The binoculars button without binoculars. True = you have them now.
        internal static bool Ask()
        {
            if (!Elsewhere) { Toast.Show("No binoculars"); return false; }
            if (ReferenceEquals(with, null) || with == null) { Toast.Show("Nobody has the binoculars until somebody is the radio operator", 3f); return false; }
            string name = with.name;
            if (Vector3.Distance(with.Position(), LocalPlayer.actor.Position()) > M.GlassReach) { Toast.Show(name + " has the binoculars. Get closer and press again", 3f); return false; }
            GiveTo(LocalPlayer.actor); Toast.Show(name + " hands you the binoculars", 2.5f); return true;
        }
    }
}
