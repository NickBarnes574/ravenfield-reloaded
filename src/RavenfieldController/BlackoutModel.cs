// Blackout rules (TR-2 / TR-3, plan https://claude.ai/artifact/9YhTXZWfK2ZSXyfpZFdXvr, "level 3" in Nick's notes).
// A near-black cover for short gameplay transitions: returning to the menu, deploying. It goes up at once (the work
// it hides starts the next frame), shows text only if it lasts, and lifts when the owner's readiness check has held
// for a moment, never because a timer ran out while the destination isn't there (the timeout is a safety net that
// lifts onto a safe screen). Pure: no Unity, tested by tests/BlackoutTests.cs.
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

    internal static class BlackoutModel
    {
        // Timing (doc section "Showcase, look and timings"; to move into the design tokens in TR-7).
        public const float TextDelay = 0.6f;     // short waits are a plain black frame, no words
        public const float FadeOut = 0.25f;      // "fade into gameplay"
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
            return Math.Max(0f, 1f - f.SinceReveal / FadeOut);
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
