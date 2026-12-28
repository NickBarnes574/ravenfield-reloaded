// Intro video (Nick 27 Dec): BepInEx/plugins/RavenfieldReloaded/intro.webm, a drone chase rendered for this mod.
// Before it come logo screens (assets/cards), in the game's own intro scene, while the menu scene loads behind them. That
// load ends in one frame of over a second, which would freeze a video: the last logo screen stands still over it. Then
// the video plays without a break over the startup screen, while the game loads custom content underneath.
// Any button, key or click skips the logo screens (the last one stays until the menu is there), and then the video, which
// fades out into the startup screen or Home. Without the video there are no logo screens, only the splash picture as before.
// Rules in IntroVideoModel.cs (pure, tested).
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
        static float releaseUntil = -1f, muteAt, askedAt;
        static int smooth;   // short frames in a row since the menu scene came
        static GotoMenu intro;
        static IntroCards cards;
        static readonly List<RawImage> cardViews = new List<RawImage>();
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

        // In the game's intro scene: true while the video is up instead of the splash picture.
        public static bool InsteadOfSplash(GotoMenu scene)
        {
            if (root != null) return !leaving;
            if (!Wanted) return false;
            wanted = false;   // once per launch
            intro = scene;
            try { Build(); }
            catch (Exception e) { Plugin.Log.LogWarning("[Intro] " + e); Close(); return false; }
            return true;
        }

        // The game's intro scene moves on by itself, on its timer or any key. Not before the video lets it.
        public static bool HoldsMenu => root != null && !facts.MenuAsked && !leaving;

        static void Build()
        {
            root = Kit.MakeCanvas("RF Intro Video", 32010);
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

            cardViews.Clear();
            var names = CustomImages.BuiltIn("cards."); names.Sort(StringComparer.Ordinal);
            foreach (var n in names)
            {
                var tex = CustomImages.Fresh(n);
                if (tex == null) continue;
                var card = Kit.Place(Kit.Child("Logo", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).AddComponent<RawImage>();
                card.texture = tex; card.raycastTarget = false; card.color = Theme.White(0f);
                var cf = card.gameObject.AddComponent<AspectRatioFitter>();
                cf.aspectMode = AspectRatioFitter.AspectMode.FitInParent; cf.aspectRatio = tex.width / (float)Mathf.Max(1, tex.height);
                cardViews.Add(card);
            }
            cards = new IntroCards(cardViews.Count);

            sound = root.AddComponent<AudioSource>();
            sound.playOnAwake = false; sound.spatialBlend = 0f; sound.priority = 0;
            fullVolume = SavedVolume("s_SfxVolume"); sound.volume = fullVolume;   // no mixer group: the game's mixers come with the menu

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
            facts.MenuUp = facts.MenuAsked = facts.MenuReady = facts.CardsRead = facts.CardsOver = false;
            facts.SinceRead = facts.SinceAsked = facts.SinceOver = facts.SinceAdvance = 0f; smooth = 0;
            Plugin.Log.LogInfo("[Intro] preparing " + FilePath);
        }

        static float fullVolume = 1f;
        // One of the game's volume sliders as it was saved, on the game's own curve (Options.VolumeDB).
        static float SavedVolume(string key)
        {
            float db = 1f - Mathf.Pow(80f, 1f - PlayerPrefs.GetFloat(key, 1f));
            return Mathf.Clamp01(Mathf.Pow(10f, db / 20f));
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
                sound.volume = fullVolume * (1f - t);
                if (t >= 1f) Close();
                return;
            }
            if (AnyPress()) { if (cards.Over) facts.Pressed = true; else cards.Skip(); }
            float dt = Mathf.Min(Time.unscaledDeltaTime, IntroVideoModel.MaxFrame);
            CardStep(dt);
            facts.Prepared = player.isPrepared;
            facts.MusicReady = Reloaded.MusicReady;
            long frame = player.frame;
            if (facts.MenuAsked && !facts.MenuUp)
            {
                bool there = MainMenu.instance != null && (intro == null || !intro.gameObject.scene.isLoaded);
                smooth = there && Time.unscaledDeltaTime < CoverFade.SmoothFrame ? smooth + 1 : 0;
                facts.MenuUp = smooth >= 60 || (smooth >= 5 && Startup.Settled);
            }
            facts.MenuReady = MenuPreload.Ready;
            if (frame != lastFrame) { lastFrame = frame; facts.SinceAdvance = 0f; } else facts.SinceAdvance += dt;

            switch (IntroVideoModel.Next(facts))
            {
                case IntroStep.Play:
                    facts.Playing = true; facts.SinceAdvance = 0f;
                    if (player.width > 0 && player.height > 0) fit.aspectRatio = player.width / (float)player.height;
                    player.Play();
                    Plugin.Log.LogInfo("[Intro] playing " + player.width + "x" + player.height + ", " + player.frameCount + " frames, " + player.audioTrackCount + " audio track(s), black for " + facts.SinceOver.ToString("0.0") + " s");
                    try { Directory.CreateDirectory(Reloaded.Folder); File.WriteAllText(SeenPath, "The intro video has played. Delete this file to see it again with the setting on First launch.\n"); } catch { }
                    break;
                case IntroStep.OpenMenu: facts.MenuAsked = true; askedAt = Time.unscaledTime; Plugin.Log.LogInfo("[Intro] last logo screen, menu " + (facts.MenuReady ? "ready" : "still loading")); Reloaded.OpenMenu(intro); break;
                case IntroStep.Skip: skipped = true; Leave("skipped"); break;
                case IntroStep.End: Leave("done"); break;
                case IntroStep.Fail: Leave(facts.Error ? "error" : facts.Playing ? "stuck" : "not ready in time"); break;
            }
            // The texture exists once the first picture has been decoded.
            if (facts.Playing && !picture.enabled && player.texture != null && player.frame >= 0) { picture.texture = player.texture; picture.enabled = true; }
        }

        static void CardStep(float dt)
        {
            if (cards.Over) { facts.SinceOver += dt; return; }
            if (facts.MenuUp) cards.Leave();
            cards.Step(dt);
            for (int i = 0; i < cardViews.Count; i++)
            {
                float a = !cards.Over && i == cards.Index ? MotionModel.Smooth(cards.Alpha) : 0f;
                if (cardViews[i].color.a != a) cardViews[i].color = Theme.White(a);
            }
            facts.CardsRead = cards.Read; facts.CardsOver = cards.Over;
            if (facts.CardsRead) facts.SinceRead += dt;
            if (facts.MenuAsked) facts.SinceAsked += dt;
            if (!cards.Over) return;
            Plugin.Log.LogInfo("[Intro] logo screens over, menu up " + (Time.unscaledTime - askedAt).ToString("0.0") + " s after it was asked for");
            DropCards();
        }

        static void DropCards()
        {
            foreach (var c in cardViews) if (c != null) { UnityEngine.Object.Destroy(c.texture); UnityEngine.Object.Destroy(c.gameObject); }
            cardViews.Clear();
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
            DropCards();
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; player = null; sound = null;
            if (skipped) releaseUntil = Time.unscaledTime + 1f;
        }
    }
}
