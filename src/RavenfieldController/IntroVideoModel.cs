// Intro video rules (IntroVideo.cs): when it plays and what ends it. Pure: no Unity, tested by tests/IntroVideoTests.cs.
using System;

namespace RavenfieldController
{
    // Names are what the config file and the settings row show ("Every launch", "First launch", "Off").
    internal enum IntroVideoMode { EveryLaunch, FirstLaunch, Off }

    internal enum IntroStep { Wait, Play, Pause, OpenMenu, Resume, Title, Start, Skip, End, Fail }

    internal class IntroFacts
    {
        public bool Prepared;       // the first picture is ready
        public bool MusicReady;     // the track that starts with it has been read
        public bool Playing;        // Play was called
        public bool Error;          // the player reported one
        public bool Ended;          // the last frame was reached
        public bool Pressed;        // any button, key or click
        public bool MenuUp;         // the menu scene is there and its long frames are over
        public bool MenuAsked;      // the menu scene was told to come up
        public bool MenuReady;      // it has loaded far enough to come up at once
        public bool AtBreak;        // the video has reached the stare, a picture that stands still
        public bool Paused;         // and waits there
        public bool Still;          // its sound has handed over to the one that goes on through the wait
        public bool AtTitle;        // the title has stood on black for a while, just before it would fade
        public bool Waiting;        // start screen: the title stays, and it waits for a press
        public float SinceBreak;    // seconds since then
        public float SinceShown;    // seconds since the black screen before the video went up (long frames count as 0.1 s)
        public float SinceAdvance;  // seconds since the picture last moved on (same clock)
    }

    internal static class IntroVideoModel
    {
        public const string File = "intro.webm";
        public const float PrepareLimit = 6f;   // black for longer than this: go on without it
        public const float MusicLimit = 3f;     // most it waits for the music
        public const float StuckLimit = 3f;     // a picture that stands still this long: go on
        // The soldier stares at the drone here (seconds, picture 268), and the picture stands still anyway. It waits there
        // while the menu scene comes up, in one or two frames of over two seconds that would freeze a moving picture.
        public const float BreakAt = 304f / 24f;
        const float WithBreak = 40f;            // a video shorter than this has no such moment: it waits before its first picture
        public static float BreakFor(double length) { return length >= WithBreak ? BreakAt : 0f; }
        // The title stands on black for 2.4 s and would fade in the last 0.9 s. The start screen takes over just before that.
        public static float TitleFor(double length) { return length >= WithBreak ? (float)length - 1f : float.MaxValue; }
        public const float LoadLimit = 8f;      // the stare longer than this: bring the menu up as far as it is
        public const float MenuLimit = 25f;     // it never came up: go on
        public const float MaxFrame = 0.1f;     // most that one frame counts toward the limits above

        // Null = play it, otherwise the reason for the log.
        public static string WhyNot(IntroVideoMode mode, bool seen, bool fileThere, bool benchmark, string[] args)
        {
            if (mode == IntroVideoMode.Off) return "off";
            if (mode == IntroVideoMode.FirstLaunch && seen) return "seen before";
            if (!fileThere) return "no " + File;
            if (benchmark) return "benchmark run";
            if (args != null)
                foreach (var a in args)
                {
                    if (string.Equals(a, "-nointro", StringComparison.OrdinalIgnoreCase)) return "-nointro";
                    if (string.Equals(a, "+connect_lobby", StringComparison.OrdinalIgnoreCase)) return "joining a friend";   // Steam invite
                }
            return null;
        }

        public static IntroStep Next(IntroFacts f)
        {
            // Start screen: for as long as it takes. Nothing else ends it.
            if (f.Waiting) return f.Pressed ? IntroStep.Start : IntroStep.Wait;
            // The menu is on its way: nothing can be shown or left before it is there.
            if (f.MenuAsked && !f.MenuUp) return f.SinceBreak >= MenuLimit ? IntroStep.Fail : IntroStep.Wait;
            if (f.Pressed) return IntroStep.Skip;
            if (f.Error) return IntroStep.Fail;
            if (!f.Playing)
            {
                if (f.Prepared && (f.MusicReady || f.SinceShown >= MusicLimit)) return IntroStep.Play;
                return f.SinceShown >= PrepareLimit ? IntroStep.Fail : IntroStep.Wait;
            }
            if (f.Paused)
            {
                if (f.MenuUp) return IntroStep.Resume;
                if (!f.Still) return IntroStep.Wait;
                return f.MenuReady || f.SinceBreak >= LoadLimit ? IntroStep.OpenMenu : IntroStep.Wait;
            }
            if (f.Ended) return IntroStep.End;
            if (f.AtBreak && !f.MenuUp) return IntroStep.Pause;
            if (f.AtTitle) return IntroStep.Title;
            return f.SinceAdvance >= StuckLimit ? IntroStep.Fail : IntroStep.Wait;
        }
    }
}
