// Blackout rules (TR-2 / TR-3, plan https://claude.ai/artifact/9YhTXZWfK2ZSXyfpZFdXvr, "level 3" in Nick's notes).
// A near-black cover for short gameplay transitions: returning to the menu, deploying. It goes up at once (the work
// it hides starts the next frame), shows text only if it lasts, and lifts when the owner's readiness check has held
// for a moment, never because a timer ran out while the destination isn't there (the timeout is a safety net that
// lifts onto a safe screen). CoverFade is the clock of every full-screen fade (splash, loading screens, blackout). Pure: no Unity, tested by tests/BlackoutTests.cs.
using System;

namespace RavenfieldController
{
    internal enum BlackoutStep { Keep, Reveal, Done }

    internal class BlackoutFacts
    {
        public float SinceShown;   // seconds since the cover went up
        public float ReadyFor;     // seconds the owner's readiness check has held (0 = not ready)
        public float Timeout;      // seconds after which the cover lifts anyway (safety net); <= 0 = never
        public float SinceReveal;  // seconds since the reveal started; < 0 = not revealing
    }

    // Progress of one full-screen fade, 0 to 1. Scene changes come with frames of 0.2 to 3 s; on the wall clock those used
    // up the whole fade, so the screens simply cut (Nick 27 Dec: "there is no transition"). Here a frame moves the fade by
    // at most MaxFrame however long it took, and a fade that uncovers a screen first waits for the long frames to end.
    internal class CoverFade
    {
        public const float MaxFrame = 1f / 30f;
        public const float SmoothFrame = 0.05f;   // a frame this short counts as smooth
        public const int SmoothFrames = 2;        // this many in a row end the wait
        public const float MaxWait = 0.6f;        // never wait longer than this for them
        public const float MaxTotal = 2f;         // a machine that stays slow doesn't get a slow-motion fade
        const float LongFrame = 0.25f;            // most that one frame counts toward the two limits

        float ms, moved, total;
        bool wait;
        int smooth;

        public void Start(float milliseconds, bool waitForSmooth)
        {
            ms = milliseconds; wait = waitForSmooth;
            moved = total = 0f; smooth = 0;
        }

        // Once per frame, with that frame's length in seconds.
        public float Step(float dt)
        {
            if (ms <= 0f) return 1f;
            total += Math.Min(dt, LongFrame);
            if (wait)
            {
                smooth = dt <= SmoothFrame ? smooth + 1 : 0;
                if (smooth < SmoothFrames && total < MaxWait) return 0f;
                wait = false;
            }
            moved += Math.Min(dt, MaxFrame);
            return total >= MaxTotal ? 1f : Math.Min(1f, moved * 1000f / ms);
        }
    }

    internal static class BlackoutModel
    {
        // Timing (doc section "Showcase, look and timings"; to move into the design tokens in TR-7).
        public const float TextDelay = 0.6f;     // short waits are a plain black frame, no words
        public const float FadeOut = Tokens.Motion.CoverOutMs / 1000f;
        public const float ReadySettle = 0.1f;   // the destination must stay ready this long (a frame or two)

        public static BlackoutStep Next(BlackoutFacts f)
        {
            if (f.SinceReveal >= 0f) return f.SinceReveal >= FadeOut ? BlackoutStep.Done : BlackoutStep.Reveal;
            if (f.ReadyFor >= ReadySettle) return BlackoutStep.Reveal;
            if (f.Timeout > 0f && f.SinceShown >= f.Timeout) return BlackoutStep.Reveal;
            return BlackoutStep.Keep;
        }

        public static float Alpha(BlackoutFacts f)
        {
            if (f.SinceReveal < 0f) return 1f;
            return 1f - MotionModel.Smooth(f.SinceReveal / FadeOut);
        }

        public static bool ShowText(float sinceShown) => sinceShown >= TextDelay;

        // "Deploying in 4" from the game's own respawn countdown; no number when the game shows none.
        public static string DeployStatus(int seconds, bool showTime)
        {
            if (!showTime || seconds <= 0) return "Preparing your soldier";
            return "Deploying in " + seconds;
        }
    }
}
