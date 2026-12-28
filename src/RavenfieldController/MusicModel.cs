// When the menu music plays and when the map may be heard (Nick 28 Dec 2026): the music starts with the intro video
// and goes on through menus, loading and the deploy screen until TailSeconds after you deploy. The map is silent from
// the moment a level starts loading until you deploy. Pure: no Unity, tested by tests/MusicTests.cs.
using System;

namespace RavenfieldController
{
    // Start = before the menu scene (splash, intro video). Away = in play, the map editor, a scene without a match.
    internal enum MusicPhase { Start, Menu, Loading, Deploy, Tail, Away }

    internal enum MusicScene { Start, Menu, Loading, Level, Other }

    internal class MusicFacts
    {
        public MusicScene Scene;
        public bool LevelStarting;   // a level start, restart or next map was asked for since the last step
        public bool CurtainUp;       // the loading screen covers everything
        public bool DeployOpen;      // the deploy screen is up
        public bool Accepted;        // the first deploy of this match was pressed
        public bool Alive;           // the player is in the world with the HUD on
        public bool InsertionCamera; // Spec Ops' own insertion shows (plane, helicopter)
        public bool NoPlayer;        // spectating, or the match is over
        public bool PauseMenu;
        public float Dt;             // real seconds since the last step
    }

    internal sealed class MusicModel
    {
        public const float TailSeconds = 7f;     // full volume after deploying (Nick: "7 seconds or so")
        public const float TailFade = 3f;        // then out
        public const float VideoGain = 0.6f;     // under the intro video's own sound
        public const float VideoRise = 1.5f;     // back to full once the video is over
        public const float WorldFadeIn = 1f;     // map sound after deploying
        public const float AliveSettle = 0.75f;  // the player can look alive for a frame while the match starts
        public const float NoScreen = 20f;       // a match that never opens a deploy screen or a player: don't stay silent
        const float MenuPassThrough = 10f;       // a restart goes through the menu scene
        const float Handover = 0.5f;
        const float MenuStart = 3f;              // a start is asked for in the menu, which stays a frame or two

        public MusicPhase Phase { get; private set; }
        public float Gain { get; private set; } = 1f;    // music: 0-1, from the video and the tail
        public float World { get; private set; } = 1f;   // map sound: 0-1

        float since, alive, idle;

        public bool MapHeld => Phase == MusicPhase.Loading || Phase == MusicPhase.Deploy;
        public bool Wanted => Phase != MusicPhase.Away;

        void Go(MusicPhase p) { if (p != Phase) { Phase = p; since = alive = idle = 0f; } }

        public void Step(MusicFacts f, bool video)
        {
            float dt = Math.Max(0f, f.Dt);
            since += dt;
            if (f.LevelStarting) { Go(MusicPhase.Loading); since = 0f; }
            switch (f.Scene)
            {
                case MusicScene.Start: if (Phase != MusicPhase.Start) Go(MusicPhase.Start); break;
                case MusicScene.Loading: Go(MusicPhase.Loading); break;
                case MusicScene.Menu:
                    if (Phase == MusicPhase.Loading && (since < MenuStart || (f.CurtainUp && since < MenuPassThrough))) break;
                    Go(MusicPhase.Menu); break;
                case MusicScene.Level:
                    if (Phase == MusicPhase.Tail || Phase == MusicPhase.Away) break;
                    // The old match is still there for a frame after its restart was asked for.
                    if (Phase == MusicPhase.Loading && since < Handover) break;
                    if (Phase != MusicPhase.Loading || !f.CurtainUp) Go(MusicPhase.Deploy);
                    if (Phase == MusicPhase.Deploy && Deployed(f, dt)) Go(MusicPhase.Tail);
                    break;
                default: if (Phase != MusicPhase.Away) Go(MusicPhase.Away); break;
            }
            if (Phase == MusicPhase.Tail && since >= TailSeconds + TailFade) Go(MusicPhase.Away);

            if (Phase == MusicPhase.Tail) Gain = Math.Min(Gain, Math.Max(0f, Math.Min(1f, 1f - (since - TailSeconds) / TailFade)));
            else if (video) Gain = VideoGain;
            else if (Phase == MusicPhase.Away) Gain = 0f;
            else Gain = Math.Min(1f, Math.Max(Gain, VideoGain) + dt * (1f - VideoGain) / VideoRise);
            World = MapHeld ? 0f : Math.Min(1f, World + Math.Min(dt, 0.1f) / WorldFadeIn);
        }

        bool Deployed(MusicFacts f, float dt)
        {
            if (f.DeployOpen) { alive = idle = 0f; return false; }
            if (f.NoPlayer) return true;
            if (f.Accepted && (f.InsertionCamera || f.Alive)) return true;
            alive = f.Alive ? alive + dt : 0f;                     // maps that put you in without a deploy screen
            if (alive >= AliveSettle) return true;
            idle = f.PauseMenu || f.Accepted ? 0f : idle + dt;     // accepted: waiting for the spawn wave
            return idle >= NoScreen;
        }

        // The game's own curve for its volume sliders (Options.VolumeDB), as a factor.
        public static float Slider(float v)
        {
            if (v <= 0f) return 0f;
            return (float)Math.Pow(10.0, -(Math.Pow(80.0, 1.0 - Math.Min(1f, v)) - 1.0) / 20.0);
        }
    }
}
