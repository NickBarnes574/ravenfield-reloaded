// Intro video (Nick 27 Dec): BepInEx/plugins/RavenfieldReloaded/intro.webm, a drone chase rendered for this mod.
// The splash picture stays up while the menu scene loads (that ends in one frame of over a second, which would
// freeze a video), fades to black, and the video then plays over the startup screen while the game loads custom content underneath. Any
// button, key or click skips it. It fades out into whatever is there by then: the startup screen or Home. If the
// file is missing or can't be played, the launch goes on as without it. Rules in IntroVideoModel.cs (pure, tested).
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace RavenfieldController
{
    internal static class IntroVideo
    {
        static ConfigEntry<IntroVideoMode> mode;
        public static void Bind(ConfigFile c)
        {
            mode = c.Bind("Interface", "IntroVideo", IntroVideoMode.EveryLaunch, "Intro video at startup, while custom content loads. Any button skips it. FirstLaunch: only until it has played once.");
        }

        static string FilePath => Path.Combine(Path.GetDirectoryName(typeof(IntroVideo).Assembly.Location), IntroVideoModel.File);
        static string SeenPath => Path.Combine(Reloaded.Folder, "intro-seen.txt");

        static bool decided, wanted;
        static GameObject root;
        static CanvasGroup group;
        static RawImage picture;
        static AspectRatioFitter fit;
        static VideoPlayer player;
        static AudioSource sound;
        static readonly IntroFacts facts = new IntroFacts();
        static long lastFrame;
        static bool leaving, skipped;
        static float releaseUntil = -1f, muteAt;
        static readonly CoverFade fade = new CoverFade();
        static readonly List<AudioSource> muted = new List<AudioSource>();

        public static bool Showing => root != null;
        // For the menu music, which starts with the video and is quieter under it.
        public static bool Playing => root != null && facts.Playing && !leaving;
        public static bool Pending => root != null ? !facts.Playing && !leaving : Reloaded.SplashComing && Wanted;
        // Nothing underneath gets the press that skips it, nor the rest of that press.
        public static bool BlocksInput => root != null || releaseUntil >= 0f;
        public static bool HidesOverlays => root != null && group.alpha > 0.5f;

        // Decided once, while the splash is up.
        static bool Wanted
        {
            get
            {
                if (decided) return wanted;
                decided = true;
                bool seen = false, there = false;
                try { seen = File.Exists(SeenPath); there = File.Exists(FilePath); } catch { }
                string why = IntroVideoModel.WhyNot(mode.Value, seen, there, PerfBench.Running, Environment.GetCommandLineArgs());
                wanted = why == null;
                if (!wanted) Plugin.Log.LogInfo("[Intro] not playing: " + why);
                return wanted;
            }
        }

        // A press on the splash picture skips both.
        public static void SplashSkipped()
        {
            if (Wanted) Plugin.Log.LogInfo("[Intro] skipped on the splash");
            wanted = false;
        }

        // The splash is about to fade out and the menu scene is there: black underneath it, so the picture fades into that.
        public static void SplashLeaving()
        {
            if (!Wanted || root != null) return;
            wanted = false;   // once per launch
            try { Build(); }
            catch (Exception e) { Plugin.Log.LogWarning("[Intro] " + e); Close(); }
        }

        static void Build()
        {
            // Above the startup screen (31500), below the splash (32000).
            root = Kit.MakeCanvas("RF Intro Video", 31900);
            UnityEngine.Object.DontDestroyOnLoad(root);
            group = root.AddComponent<CanvasGroup>();
            var bg = Kit.Place(Kit.Child("Black", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(bg, Color.black, false).raycastTarget = true;   // swallows clicks on whatever is underneath
            var img = Kit.Place(Kit.Child("Picture", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            picture = img.AddComponent<RawImage>();
            picture.raycastTarget = false; picture.enabled = false;
            fit = img.AddComponent<AspectRatioFitter>();   // black bars rather than crop or stretch, like the splash
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;

            sound = root.AddComponent<AudioSource>();
            sound.playOnAwake = false; sound.spatialBlend = 0f; sound.priority = 0;
            if (GameManager.instance != null) sound.outputAudioMixerGroup = GameManager.instance.masterMixerGroup;

            player = root.AddComponent<VideoPlayer>();
            player.playOnAwake = false; player.isLooping = false; player.waitForFirstFrame = true; player.skipOnDrop = true;
            player.renderMode = VideoRenderMode.APIOnly;
            player.source = VideoSource.Url;
            player.url = FilePath;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;   // Direct isn't there on every system
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, sound);
            player.errorReceived += (p, m) => { facts.Error = true; Plugin.Log.LogWarning("[Intro] " + m); };
            player.loopPointReached += p => facts.Ended = true;
            player.Prepare();

            lastFrame = -1; muteAt = 0f; leaving = skipped = false;
            facts.Prepared = facts.Playing = facts.Error = facts.Ended = facts.Pressed = false;
            facts.SinceShown = facts.SinceAdvance = 0f;
            Plugin.Log.LogInfo("[Intro] preparing " + FilePath);
        }

        static bool AnyPress()
        {
            var pad = Plugin.Pad;
            return Input.anyKeyDown || (pad != null && pad.Connected && pad.AnyButtonPressed);
        }

        public static void Tick()
        {
            if (root == null)
            {
                if (releaseUntil >= 0f && ((!Plugin.Pad.AnyInput && !Input.anyKey) || Time.unscaledTime > releaseUntil)) releaseUntil = -1f;
                return;
            }
            try { Step(); }
            catch (Exception e) { Plugin.Log.LogWarning("[Intro] " + e); Close(); }
        }

        static void Step()
        {
            MuteOthers();
            if (leaving)
            {
                float t = fade.Step(Time.unscaledDeltaTime);
                group.alpha = 1f - MotionModel.Smooth(t);
                sound.volume = 1f - t;
                if (t >= 1f) Close();
                return;
            }
            // Nothing counts, and the video doesn't start, before the splash picture has faded away over it.
            if (AnyPress()) facts.Pressed = true;
            if (Reloaded.SplashShowing && !facts.Pressed) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, IntroVideoModel.MaxFrame);
            facts.SinceShown += dt;
            facts.Prepared = player.isPrepared;
            facts.MusicReady = Reloaded.MusicReady;
            long frame = player.frame;
            if (frame != lastFrame) { lastFrame = frame; facts.SinceAdvance = 0f; } else facts.SinceAdvance += dt;

            switch (IntroVideoModel.Next(facts))
            {
                case IntroStep.Play:
                    facts.Playing = true; facts.SinceAdvance = 0f;
                    if (player.width > 0 && player.height > 0) fit.aspectRatio = player.width / (float)player.height;
                    player.Play();
                    Plugin.Log.LogInfo("[Intro] playing " + player.width + "x" + player.height + ", " + player.frameCount + " frames, " + player.audioTrackCount + " audio track(s), black for " + facts.SinceShown.ToString("0.0") + " s");
                    try { Directory.CreateDirectory(Reloaded.Folder); File.WriteAllText(SeenPath, "The intro video has played. Delete this file to see it again with the setting on First launch.\n"); } catch { }
                    break;
                case IntroStep.Skip: skipped = true; Leave("skipped"); break;
                case IntroStep.End: Leave("done"); break;
                case IntroStep.Fail: Leave(facts.Error ? "error" : facts.Playing ? "stuck" : "not ready in time"); break;
            }
            // The texture exists once the first picture has been decoded.
            if (facts.Playing && !picture.enabled && player.texture != null && player.frame >= 0) { picture.texture = player.texture; picture.enabled = true; }
        }

        static void Leave(string why)
        {
            leaving = true;
            fade.Start(Kit.Animations ? Tokens.Motion.CoverOutMs : 0f, false);
            Plugin.Log.LogInfo("[Intro] " + why + " at frame " + player.frame + ", " + player.time.ToString("0.0") + " s");
        }

        // The menu underneath has its own music and ambience. New sources can appear while it loads.
        static void MuteOthers()
        {
            if (Time.unscaledTime < muteAt) return;
            muteAt = Time.unscaledTime + 0.25f;
            foreach (var a in UnityEngine.Object.FindObjectsOfType<AudioSource>())
                if (a != sound && a != MenuMusicPlayer.Source && !a.mute) { a.mute = true; muted.Add(a); }
        }

        static void Close()
        {
            foreach (var a in muted) if (a != null) a.mute = false;
            muted.Clear();
            Reloaded.RestartMusic();
            if (player != null) player.Stop();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; player = null; sound = null;
            if (skipped) releaseUntil = Time.unscaledTime + 1f;
        }
    }
}
