// When the pictures on the custom content screen change (Nick 28 Dec: "cycle through pictures smoothly (five seconds per
// picture)"). Pure: no Unity, tested by tests/PictureCycleTests.cs.
using System;

namespace RavenfieldController
{
    // Two clocks. How long a picture has been up is real time: it is on the screen during a long loading frame too. The
    // fade moves by at most MaxFrame per frame, so a long frame can only hold it, never skip it. Unlike CoverFade it has
    // no time limit: nothing waits for it.
    internal class PictureCycle
    {
        public const float MaxFrame = 0.05f;   // at least 20 steps in a one second fade

        readonly float every, fade;   // seconds
        float shown, moved;
        public bool Fading { get; private set; }

        public PictureCycle(float everyMs, float fadeMs) { every = everyMs / 1000f; fade = fadeMs / 1000f; }

        // Time to read the next picture from the file (a frame of tens of ms): halfway, well clear of both fades.
        public bool WantsNext { get { return !Fading && shown >= every / 2f; } }

        // Once per frame with its length in seconds; ready = the next picture is loaded. How much of it shows, 0 to 1.
        // At 1 it has taken over, and the next call goes on from there.
        public float Step(float dt, bool ready)
        {
            shown += dt;
            if (!Fading)
            {
                if (!ready || shown < every) return 0f;
                Fading = true; shown = moved = 0f;   // the five seconds of the new one start with its fade
                if (fade > 0f) return 0f;
            }
            else moved += Math.Min(dt, MaxFrame);
            float t = fade <= 0f ? 1f : Math.Min(1f, moved / fade);
            if (t >= 1f) Fading = false;
            return t;
        }
    }
}
