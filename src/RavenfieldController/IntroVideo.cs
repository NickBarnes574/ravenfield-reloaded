// Intro video (Nick 27 Dec): BepInEx/plugins/RavenfieldReloaded/intro.webm, a drone chase rendered for this mod.
// It is the first thing on screen, in the game's own intro scene, while the menu scene loads behind it. That load ends
// in a freeze of over two seconds, so the video waits for it on a picture that stands still anyway: a soldier staring at
// the drone. A paused video has no sound, so the buzz in that moment is a sound of its own (assets/video/stare.pcm).
// It ends on a start screen: the title stays on black with "Press Start" (or the key) until any press, with the music on.
// Any button, key or click skips the video, which fades out into the splash picture (menu not there yet), the startup
// screen or Home. Without the video: the splash picture as before. Rules in IntroVideoModel.cs (pure, tested).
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
        static AudioSource sound, buzz;
        static float handover;   // 0 = the video is heard, 1 = the buzz of the stare
        const float HandoverTime = 0.08f;
        static readonly IntroFacts facts = new IntroFacts();
        static long lastFrame;
        static bool leaving, skipped;
        static float releaseUntil = -1f, muteAt, askedAt, stareFrom;
        static int smooth;   // short frames in a row since the menu scene came
        static GotoMenu intro;
        static readonly CoverFade fade = new CoverFade();
        static readonly List<AudioSource> muted = new List<AudioSource>();

        public static bool Showing => root != null;
        // For the menu music, which starts with the video and is quieter under it.
        public static bool Playing => root != null && facts.Playing && !facts.Waiting && !leaving;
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
        // It was skipped before the menu was there: the splash picture only has to bridge the rest of that load.
        public static bool SplashIsShort => skipped;

        static void Build()
        {
            // Above the splash (32000), which it fades into when it is skipped early.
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

            sound = root.AddComponent<AudioSource>();
            sound.playOnAwake = false; sound.spatialBlend = 0f; sound.priority = 0;
            fullVolume = Level * SavedVolume("s_SfxVolume"); sound.volume = fullVolume;   // no mixer group: the game's mixers come with the menu

            buzz = root.AddComponent<AudioSource>();
            buzz.playOnAwake = false; buzz.spatialBlend = 0f; buzz.priority = 0; buzz.loop = true; buzz.volume = 0f;
            buzz.clip = Stare(); handover = 0f;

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
            facts.MenuUp = facts.MenuAsked = facts.MenuReady = facts.AtBreak = facts.Paused = facts.Still = facts.AtTitle = facts.Waiting = false; prompt = null;
            facts.SinceShown = facts.SinceAdvance = facts.SinceBreak = 0f; smooth = 0;
            Plugin.Log.LogInfo("[Intro] preparing " + FilePath);
        }

        // Mono, 16 bit, 24 kHz, no header.
        static AudioClip Stare()
        {
            using (var s = typeof(IntroVideo).Assembly.GetManifestResourceStream("video.stare.pcm"))
            {
                if (s == null) return null;
                var ms = new MemoryStream(); s.CopyTo(ms);
                var b = ms.ToArray(); var v = new float[b.Length / 2];
                for (int i = 0; i < v.Length; i++) v[i] = BitConverter.ToInt16(b, i * 2) / 32768f;
                var clip = AudioClip.Create("stare", v.Length, 1, 24000, false);
                clip.SetData(v, 0);
                return clip;
            }
        }

        static CanvasGroup prompt;
        static float promptFor;
        // Under the title: Start on the controller, Space on the keyboard. It changes with the device in use. Any press counts.
        static void StartPrompt()
        {
            var row = Kit.Place(Kit.Child("Start", picture.transform), new Vector2(0.5f, 0.245f), new Vector2(0.5f, 0.245f), new Vector2(-300f, -20f), new Vector2(300f, 20f));
            prompt = row.AddComponent<CanvasGroup>(); prompt.alpha = 0f; promptFor = 0f;
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = Tokens.Space.S; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            row.transform.localScale = Vector3.one * 2.2f;
            Word(row, "Press"); PromptView.Make((RectTransform)row.transform, "Start|Space", null); Word(row, "to start");
        }
        static void Word(GameObject row, string s)
        {
            var t = Kit.Txt(Kit.Child(s, row.transform), s, Tokens.TypeScale.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter);
            t.gameObject.AddComponent<LayoutElement>().preferredWidth = t.preferredWidth + 2;
        }
        static void PromptStep()
        {
            promptFor += Mathf.Min(Time.unscaledDeltaTime, IntroVideoModel.MaxFrame);
            float a = MotionModel.Smooth(Mathf.Clamp01(promptFor / 0.6f));
            if (Kit.Animations) a *= 0.75f + 0.25f * Mathf.Cos(Mathf.Max(0f, promptFor - 0.6f) * 2.6f);   // breathes slowly
            prompt.alpha = a;
        }

        // Into the stare and out of it, one sound fades over into the other. The picture is held once the video is silent.
        static void Handover()
        {
            float to = facts.Paused ? 1f : 0f;
            if (handover == to) return;
            handover = Mathf.MoveTowards(handover, to, Time.unscaledDeltaTime / HandoverTime);
            sound.volume = fullVolume * (1f - handover); buzz.volume = fullVolume * handover;
            if (handover >= 1f) { player.Pause(); facts.Still = true; }
            if (handover <= 0f) buzz.Stop();
        }

        const float Level = 0.6f;   // the film's own sound, so that the music comes through (Nick, 28 Dec)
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
                sound.volume = fullVolume * (1f - t) * (1f - handover); buzz.volume = fullVolume * (1f - t) * handover;
                if (t >= 1f) Close();
                return;
            }
            if (AnyPress()) facts.Pressed = true;
            float dt = Mathf.Min(Time.unscaledDeltaTime, IntroVideoModel.MaxFrame);
            facts.SinceShown += dt;
            Handover();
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
            facts.AtBreak = player.time >= IntroVideoModel.BreakFor(player.length);
            facts.AtTitle = player.time >= IntroVideoModel.TitleFor(player.length);
            if (facts.Waiting) { facts.SinceAdvance = 0f; PromptStep(); }
            if (facts.Paused || facts.MenuAsked) facts.SinceBreak += dt;
            if (facts.Paused) facts.SinceAdvance = 0f;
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
                case IntroStep.Pause: facts.Paused = true; facts.Still = false; stareFrom = Time.realtimeSinceStartup; buzz.Play(); Plugin.Log.LogInfo("[Intro] stare at frame " + frame + ", menu " + (facts.MenuReady ? "ready" : "still loading")); break;
                case IntroStep.OpenMenu: facts.MenuAsked = true; askedAt = Time.unscaledTime; Reloaded.OpenMenu(intro); break;
                case IntroStep.Resume: facts.Paused = false; player.Play(); Plugin.Log.LogInfo("[Intro] menu up after " + (Time.unscaledTime - askedAt).ToString("0.00") + " s, stare " + (Time.realtimeSinceStartup - stareFrom).ToString("0.00") + " s, going on"); break;
                case IntroStep.Title: facts.Waiting = true; player.Pause(); StartPrompt(); Plugin.Log.LogInfo("[Intro] start screen at frame " + frame); break;
                case IntroStep.Start: skipped = true; Leave("started after " + promptFor.ToString("0.0") + " s"); break;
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
                if (a != sound && a != buzz && a != MenuMusicPlayer.Source && !a.mute) { a.mute = true; muted.Add(a); }
        }

        static void Close()
        {
            foreach (var a in muted) if (a != null) a.mute = false;
            muted.Clear();
            Reloaded.RestartMusic();
            if (player != null) player.Stop();
            if (buzz != null && buzz.clip != null) UnityEngine.Object.Destroy(buzz.clip);
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; player = null; sound = null; buzz = null;
            if (skipped) releaseUntil = Time.unscaledTime + 1f;
        }
    }
}
