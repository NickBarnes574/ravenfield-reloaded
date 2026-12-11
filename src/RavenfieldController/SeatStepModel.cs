// D-pad seat stepping (Nick 11 Dec): D-pad left / right move to the previous / next seat you can take, wrapping
// around, instead of one fixed seat per direction. Pure, so tests/run.sh checks it; SeatStep is the game adapter.
using System;

namespace RavenfieldController
{
    internal static class SeatStepModel
    {
        // The seat index to move to from `current` going `dir` (-1 / +1), skipping seats `canTake` refuses;
        // -1 when no other seat can be taken.
        public static int Next(int count, int current, int dir, Func<int, bool> canTake)
        {
            if (count <= 1 || dir == 0) return -1;
            int step = dir > 0 ? 1 : -1;
            int start = current >= 0 && current < count ? current : (step > 0 ? -1 : count);
            for (int n = 1; n <= count; n++)
            {
                int i = ((start + step * n) % count + count) % count;
                if (i == current) continue;
                if (canTake == null || canTake(i)) return i;
            }
            return -1;
        }
    }
}
