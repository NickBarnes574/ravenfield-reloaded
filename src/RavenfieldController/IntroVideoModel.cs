// Intro video rules (IntroVideo.cs): when it plays and what ends it. Pure: no Unity, tested by tests/IntroVideoTests.cs.
using System;

namespace RavenfieldController
{
    // Names are what the config file and the settings row show ("Every launch", "First launch", "Off").
    internal enum IntroVideoMode { EveryLaunch, FirstLaunch, Off }

    internal enum IntroStep { Wait, OpenMenu, Play, Skip, End, Fail }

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
        public bool CardsRead;      // the last logo screen stands still and can be read
        public bool CardsOver;      // and has faded away
        public float SinceRead;     // seconds since CardsRead (long frames count as 0.1 s)
        public float SinceAsked;    // seconds since MenuAsked
        public float SinceOver;     // seconds since CardsOver
        public float SinceAdvance;  // seconds since the picture last moved on (same clock)
    }

    internal static class IntroVideoModel
    {
        public const string File = "intro.webm";
        public const float PrepareLimit = 3f;   // black for longer than this: go on without it
        public const float MusicLimit = 2f;     // most it waits for the music
        public const float StuckLimit = 3f;     // a picture that stands still this long: go on
        public const float LoadLimit = 8f;      // last logo screen up for longer than this: bring the menu up as far as it is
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
            // Logo screens first. The menu comes up under the last one, in one frame of over a second: it stands still anyway.
            if (!f.MenuAsked) return f.CardsRead && (f.MenuReady || f.SinceRead >= LoadLimit) ? IntroStep.OpenMenu : IntroStep.Wait;
            if (!f.MenuUp) return f.SinceAsked >= MenuLimit ? IntroStep.Fail : IntroStep.Wait;
            if (!f.CardsOver) return IntroStep.Wait;
            if (f.Pressed) return IntroStep.Skip;
            if (f.Error) return IntroStep.Fail;
            if (!f.Playing)
            {
                if (f.Prepared && (f.MusicReady || f.SinceOver >= MusicLimit)) return IntroStep.Play;
                return f.SinceOver >= PrepareLimit ? IntroStep.Fail : IntroStep.Wait;
            }
            if (f.Ended) return IntroStep.End;
            return f.SinceAdvance >= StuckLimit ? IntroStep.Fail : IntroStep.Wait;
        }
    }

    // The logo screens: each fades in, stands and fades out. The last one stays until it is told to leave.
    internal class IntroCards
    {
        public const float Slot = 2.5f, Fade = 0.35f, LastRead = 1.5f;
        readonly int count;
        float t, outAt = Slot - Fade;
        bool skip;
        public int Index { get; private set; }
        public bool Over { get; private set; }
        public IntroCards(int count) { this.count = count; Over = count == 0; }

        bool Last { get { return Index == count - 1; } }
        // Up long enough to be read. After a skip, as soon as it stands.
        public bool Read { get { return Over || (Last && t >= (skip ? Fade : LastRead)); } }

        public float Alpha
        {
            get
            {
                if (Over) return 0f;
                float a = Math.Min(1f, t / Fade);
                return leaving || !Last ? Math.Max(0f, Math.Min(a, 1f - (t - outAt) / Fade)) : a;
            }
        }

        bool leaving;
        public void Step(float dt)
        {
            if (Over) return;
            t += dt;
            if (Last) { if (leaving && t >= outAt + Fade) Over = true; return; }
            if (t < outAt + Fade) return;
            Index = skip ? count - 1 : Index + 1;
            t = 0f; outAt = Slot - Fade;
        }

        // A press: this one fades now, the next is the last.
        public void Skip()
        {
            if (Over || skip) return;
            skip = true;
            if (!Last) outAt = Math.Min(outAt, Math.Max(t, Fade));
        }

        public void Leave()
        {
            if (Over || leaving) return;
            leaving = true; outAt = Math.Max(t, Fade);
        }
    }
}
