// D-pad seat stepping adapter. One entry point, Request(actor, dir), so co-op can put the host in charge of which
// seat is free (the co-op thread prefixes it with Harmony): keep it a plain static method.
using System.Runtime.CompilerServices;

namespace RavenfieldController
{
    internal static class SeatStep
    {
        // Moves the actor to the previous (-1) or next (+1) seat it can take: free, or an AI to swap with where the
        // vehicle allows swaps. Returns true when a seat change was started.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Request(Actor actor, int dir)
        {
            if (actor == null || !actor.IsSeated() || actor.seat == null || actor.seat.vehicle == null) return false;
            var v = actor.seat.vehicle;
            if (!v.allowPlayerSeatChange || v.seats == null) return false;
            bool swap = v.allowPlayerSeatSwap;
            int cur = v.seats.IndexOf(actor.seat);
            int to = SeatStepModel.Next(v.seats.Count, cur, dir, i =>
            {
                var s = v.seats[i];
                if (s == null) return false;
                if (!s.IsOccupied()) return true;
                return swap && s.occupant != null && s.occupant.aiControlled;
            });
            if (to < 0) { Toast.Show("NO OTHER SEAT FREE"); return false; }
            return actor.SwitchSeat(to, true);
        }
    }
}
