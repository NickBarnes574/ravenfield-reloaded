// Intro video rules (IntroVideo.cs): when it plays and what ends it. Pure: no Unity, tested by tests/IntroVideoTests.cs.
using System;

namespace RavenfieldController
{
    // Names are what the config file and the settings row show ("Every launch", "First launch", "Off").
    internal enum IntroVideoMode { EveryLaunch, FirstLaunch, Off }

    internal enum IntroStep { Wait, Play, Skip, End, Fail }

    internal class IntroFacts
    {
        public bool Prepared;       // the first picture is ready
        public bool MusicReady;     // the track that starts with it has been read
        public bool Playing;        // Play was called
        public bool Error;          // the player reported one
        public bool Ended;          // the last frame was reached
        public bool Pressed;        // any button, key or click
        public float SinceShown;    // seconds since the black screen went up (long frames count as 0.1 s)
        public float SinceAdvance;  // seconds since the picture last moved on (same clock)
    }

    internal static class IntroVideoModel
    {
        public const string File = "intro.webm";
        public const float PrepareLimit = 6f;   // black for longer than this: go on without it
        public const float MusicLimit = 3f;     // most it waits for the music
        public const float StuckLimit = 3f;     // a picture that stands still this long: go on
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
            if (f.Pressed) return IntroStep.Skip;
            if (f.Error) return IntroStep.Fail;
            if (!f.Playing)
            {
                if (f.Prepared && (f.MusicReady || f.SinceShown >= MusicLimit)) return IntroStep.Play;
                return f.SinceShown >= PrepareLimit ? IntroStep.Fail : IntroStep.Wait;
            }
            if (f.Ended) return IntroStep.End;
            return f.SinceAdvance >= StuckLimit ? IntroStep.Fail : IntroStep.Wait;
        }
    }
}
