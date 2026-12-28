// Ravenfield: Reloaded extras: startup splash image, custom main menu music from a folder, and a
// remembered default game configuration for Instant Action. None of these touch the game's files.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class Reloaded
    {
        static ConfigEntry<bool> splashOn, musicOn;
        static ConfigEntry<float> splashSeconds, musicVolume;
        internal static ConfigEntry<string> defaultConfig;
        public static string Folder => Path.Combine(Paths.BepInExRootPath, "Reloaded");
        public static string MusicFolder => Path.Combine(Folder, "MenuMusic");

        public static void Bind(ConfigFile c)
        {
            splashOn = c.Bind("Interface", "ReloadedSplash", true, "Show the Ravenfield: Reloaded splash image at startup instead of the game's intro. Put your own image at BepInEx/Reloaded/Images/splash.png (or .jpg) to replace it.");
            splashSeconds = c.Bind("Interface", "SplashSeconds", 4f, new ConfigDescription("How long the startup splash stays up (any key or A skips it).", new AcceptableValueRange<float>(1f, 10f)));
            musicOn = c.Bind("Interface", "CustomMenuMusic", true, "Reloaded's music from the intro video through the menus and the deploy screen, until shortly after you deploy. Put your own .ogg, .wav or .mp3 files into BepInEx/Reloaded/MenuMusic to replace it (they play in name order and loop). Off: the game's original menu music.");
            musicVolume = c.Bind("Interface", "MenuMusicVolume", 0.8f, new ConfigDescription("Volume of Reloaded's menu music (also follows the game's music volume).", new AcceptableValueRange<float>(0f, 1f)));
            defaultConfig = c.Bind("Game", "DefaultConfiguration", "", "Game configuration loaded automatically in Instant Action when the game starts. Empty = vanilla. Set it with the SET AS DEFAULT button next to the configuration picker.");
            try
            {
                Directory.CreateDirectory(MusicFolder);
                string readme = Path.Combine(MusicFolder, "README.txt");
                // Also replaces the text of older versions, from before Reloaded had a track of its own.
                if (!File.Exists(readme) || File.ReadAllText(readme).Contains("to get the original music back"))
                    File.WriteAllText(readme, "Drop .ogg, .wav or .mp3 files here to replace the main menu music.\nThey play in file name order and loop. Remove them to get Reloaded's own track back.\nThe main menu picks up changes by itself after a few seconds.\nVolume and on/off: Settings > Audio > Menu music.\n");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not create " + MusicFolder + ": " + e.Message); }
            CustomImages.EnsureFolder();
        }

        public static void Tick()
        {
            try { SplashTick(); } catch (Exception e) { Once("splash", e); }
            try { MusicTick(); } catch (Exception e) { Once("music", e); }
            try { DefaultConfigTick(); } catch (Exception e) { Once("config", e); }
        }

        static readonly HashSet<string> failed = new HashSet<string>();
        static void Once(string what, Exception e) { if (failed.Add(what)) Plugin.Log.LogWarning("Reloaded " + what + ": " + e); }

        // ---------- splash ----------
        static GotoMenu splashSeen;
        static bool splashDone; // only the startup intro, once per launch
        static GameObject splashCanvas;
        static RawImage splashImage;
        static float splashShown;   // seconds the splash was really on screen: a long frame (scene loading, 0.73.10) counts as 0.1 s
        static readonly MethodInfo gotoNext = AccessTools.Method(typeof(GotoMenu), "GotoNextScene");
        static GotoMenu splashObj; static float splashCheckAt;
        // The splash is still to come or up (not past a minute: then something else happened).
        public static bool SplashComing => splashOn != null && splashOn.Value && (SplashShowing || (!splashDone && MainMenu.instance == null && Time.realtimeSinceStartup < 60f));
        public static bool SplashShowing => splashCanvas != null || splashObj != null;

        static Texture2D SplashTexture()
        {
            // Images/Splash/ folder first: a random picture each launch (v0.62.1).
            try
            {
                string dir = System.IO.Path.Combine(CustomImages.Folder, "Splash");
                if (System.IO.Directory.Exists(dir))
                {
                    string pick = CustomArt.PickSplash(System.IO.Directory.GetFiles(dir), UnityEngine.Random.Range(0, int.MaxValue));
                    if (pick != null)
                    {
                        var t = Glyphs.FromBytes(System.IO.File.ReadAllBytes(pick));
                        if (t != null) { Plugin.Log.LogInfo("[Images] splash <- " + pick + " (random from Splash/)"); return t; }
                        Plugin.Log.LogWarning("[Images] could not read " + pick + " (PNG or JPG only)");
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Images] Splash folder: " + e.Message); }
            var own = CustomImages.Texture(ArtSlot.Splash);
            if (own != null) return own;
            return CustomImages.NextBuiltIn("splash.");
        }

        static void SplashTick()
        {
            if (Time.unscaledTime >= splashCheckAt) { splashCheckAt = Time.unscaledTime + 0.25f; splashObj = UnityEngine.Object.FindObjectOfType<GotoMenu>(); }
            if (!splashOn.Value) return;
            // The intro scene is the one with the game's GotoMenu timer (it shows the Early Access note).
            var splash = splashObj;
            if (splashCanvas != null && !splashLeaving && splash == null)
            {
                // The game moved on by itself (its own timer or a key press).
                splashDone = true; splashLeaving = true; leaveStart = Time.unscaledTime; fadeStart = -1f;
            }
            if (splashCanvas != null && splashLeaving) { SplashLeave(splash); return; }
            if (splash == null || splash == splashSeen || (splashDone && splashCanvas == null)) return;
            if (splashCanvas == null)
            {
                if (IntroVideo.InsteadOfSplash(splash)) return;
                var tex = SplashTexture();
                if (tex == null) { splashSeen = splash; return; }
                splashCanvas = new GameObject("Reloaded Splash", typeof(RectTransform));
                // Survives the switch to the menu, so the end of the game's intro never shows.
                UnityEngine.Object.DontDestroyOnLoad(splashCanvas);
                var cv = splashCanvas.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 32000;
                var bg = new GameObject("Black", typeof(RectTransform));
                bg.transform.SetParent(splashCanvas.transform, false);
                var brt = (RectTransform)bg.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.sizeDelta = Vector2.zero;
                bg.AddComponent<Image>().color = Color.black;
                var img = new GameObject("Image", typeof(RectTransform));
                img.transform.SetParent(splashCanvas.transform, false);
                var irt = (RectTransform)img.transform; irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.sizeDelta = Vector2.zero;
                splashGroup = splashCanvas.AddComponent<CanvasGroup>();
                splashImage = img.AddComponent<RawImage>();
                splashImage.texture = tex;
                // Fit inside the screen, keeping the picture's shape (black bars rather than crop or stretch).
                var fit = img.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = tex.width / (float)Mathf.Max(1, tex.height);
                splashShown = 0f;
            }
            splashShown += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float t = splashShown, dur = IntroVideo.SplashIsShort ? 1f : splashSeconds.Value;
            splashImage.color = Theme.White(Mathf.Clamp01(t / 0.6f));
            var pad = Plugin.Pad;
            bool skip = t > 0.3f && pad != null && pad.Connected && (pad.Pressed(Btn.A) || pad.Pressed(Btn.Start) || pad.Pressed(Btn.B));
            if (t >= dur || skip)
            {
                splashSeen = splash; splashDone = true;
                splashLeaving = true; leaveStart = Time.unscaledTime; fadeStart = -1f;
                if (gotoNext != null) gotoNext.Invoke(splash, null);
            }
        }

        // The intro video stands still on the stare: on to the menu, no splash picture any more.
        public static void OpenMenu(GotoMenu intro)
        {
            splashSeen = intro; splashDone = true;
            if (intro != null && gotoNext != null) gotoNext.Invoke(intro, null);
        }

        static bool splashLeaving;
        static float leaveStart, fadeStart;
        static CanvasGroup splashGroup;
        static readonly CoverFade splashFade = new CoverFade();

        // Hold the picture until the intro scene is gone and the menu has had a moment to appear, then fade out.
        static void SplashLeave(GotoMenu intro)
        {
            if (fadeStart < 0f)
            {
                bool introGone = intro == null || !intro.gameObject.scene.isLoaded;
                if ((introGone && MainMenu.instance != null && Time.unscaledTime - leaveStart > 0.4f) || Time.unscaledTime - leaveStart > 20f)
                {
                    fadeStart = Time.unscaledTime;
                    splashFade.Start(Kit.Animations ? Tokens.Motion.CoverOutMs : 0f, true);
                }
                return;
            }
            float t = splashFade.Step(Time.unscaledDeltaTime);
            splashGroup.alpha = 1f - MotionModel.Smooth(t);
            if (t >= 1f) { UnityEngine.Object.Destroy(splashCanvas); splashCanvas = null; splashLeaving = false; }
        }

        // ---------- menu music (played by MenuMusicPlayer) ----------
        static List<AudioClip> tracks;
        static bool loading, ownBefore;
        static MenuMusic menuPlayer;
        static readonly FolderWatch musicWatch = new FolderWatch();
        static readonly FieldInfo musicIndex = AccessTools.Field(typeof(MenuMusic), "index");
        static float musicLookAt;

        // Reloaded's own track, a file next to the plugin like the intro video. Tracks in the folder replace it.
        static string BuiltInTrack => Path.Combine(Path.GetDirectoryName(typeof(Reloaded).Assembly.Location), "menu-music.ogg");

        // Reloaded plays the music, not the game (also while the tracks are still being read).
        public static bool OwnMusic => musicOn != null && musicOn.Value && MenuMusicPlayer.Source != null && (tracks == null || tracks.Count > 0);
        // The intro video waits for this, because reading a track can cost a long frame.
        public static bool MusicReady => musicOn == null || !musicOn.Value || (tracks != null && !loading);
        // The game's music slider times Reloaded's own, on the game's volume curve.
        public static float MusicVolume => MusicModel.Slider(GameSlider(OptionSlider.Id.MusicVolume)) * musicVolume.Value;

        // Also before the game has made its options (splash, intro video).
        public static float GameSlider(OptionSlider.Id id)
        {
            try { if (Options.instance != null) return Options.GetSlider(id); } catch { }
            return PlayerPrefs.GetFloat("s_" + id, 1f);
        }

        static string[] TrackFiles()
        {
            try { var f = Array.FindAll(Directory.GetFiles(MusicFolder), MenuMusicModel.IsTrack); Array.Sort(f, StringComparer.OrdinalIgnoreCase); return f; }
            catch (Exception e) { Once("music folder", e); return new string[0]; }
        }

        static string Signature(string[] files)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var f in files) { var i = new FileInfo(f); sb.Append(i.Name).Append('|').Append(i.Exists ? i.Length : 0).Append('|').Append(i.LastWriteTimeUtc.Ticks).Append('\n'); }
            return sb.ToString();
        }

        // Tracks in the folder, for the settings row (drawn every frame, so counted once a second).
        static int trackCount; static float trackCountAt = -1f;
        public static int TrackCount
        {
            get { if (Time.unscaledTime >= trackCountAt) { trackCountAt = Time.unscaledTime + 1f; trackCount = TrackFiles().Length; } return trackCount; }
        }

        // The game's player goes on with its next index by itself once nothing plays, so stopping it starts the first clip.
        static void Restart(MenuMusic mm)
        {
            if (musicIndex != null) musicIndex.SetValue(mm, 0);
            if (mm.audio != null) mm.audio.Stop();
        }

        // After the intro video, which plays with the game's own menu music muted: from the start.
        public static void RestartMusic()
        {
            var menu = MainMenu.instance;
            if (!OwnMusic && menu != null && menu.music != null) Restart(menu.music);
        }

        static void MusicTick()
        {
            // From the first frame on, so the track is there before the intro video. Later only in the menu.
            bool look = tracks == null || (MainMenu.instance != null && !IntroVideo.Showing);
            if (look && musicOn.Value && !loading && Time.unscaledTime >= musicLookAt)
            {
                musicLookAt = Time.unscaledTime + 1.5f;
                var files = TrackFiles();
                if (files.Length == 0 && File.Exists(BuiltInTrack)) files = new[] { BuiltInTrack };
                if (musicWatch.Look(Signature(files))) Plugin.Instance.StartCoroutine(LoadTracks(files));
            }
            var menu = MainMenu.instance;
            if (menu == null || menu.music == null) return;
            var mm = menu.music;
            bool own = OwnMusic;
            if (own && (mm != menuPlayer || !ownBefore))
            {
                // The menu may be set to ambient sound instead of music: no ambience under ours.
                var sw = UnityEngine.Object.FindObjectOfType<MusicSwitch>();
                if (sw != null)
                {
                    if (sw.backgroundMusic != null) sw.backgroundMusic.SetActive(true);
                    if (sw.backgroundSound != null) sw.backgroundSound.SetActive(false);
                }
                if (mm.audio != null) mm.audio.Stop();
            }
            else if (!own && ownBefore) { for (var t = mm.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true); Restart(mm); }
            menuPlayer = mm; ownBefore = own;
        }

        static IEnumerator LoadTracks(string[] files)
        {
            loading = true;
            var list = new List<AudioClip>();
            foreach (var f in files)
            {
                AudioType type;
                switch (Path.GetExtension(f).ToLowerInvariant())
                {
                    case ".ogg": type = AudioType.OGGVORBIS; break;
                    case ".wav": type = AudioType.WAV; break;
                    case ".mp3": type = AudioType.MPEG; break;
                    default: continue;
                }
                var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(f).AbsoluteUri, type);
                yield return req.SendWebRequest();
                try
                {
                    if (req.result != UnityWebRequest.Result.Success) { Unplayable(f, req.error); continue; }
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip != null && clip.length > 0.5f) { clip.name = Path.GetFileNameWithoutExtension(f); list.Add(clip); }
                    else Unplayable(f, "empty or unsupported");
                }
                catch (Exception e) { Unplayable(f, e.Message); }
                finally { req.Dispose(); }
            }
            Plugin.Log.LogInfo("Menu music: " + list.Count + " track(s) loaded" + (list.Count > 0 ? ", first " + list[0].name : ""));
            var old = tracks;
            tracks = list;
            MenuMusicPlayer.SetTracks(list);
            if (old != null) foreach (var c in old) if (c != null) UnityEngine.Object.Destroy(c);
            loading = false;
        }

        static void Unplayable(string file, string why)
        {
            Plugin.Log.LogWarning("Menu music: could not load " + Path.GetFileName(file) + ": " + why);
            Toast.Show("Can't play " + Path.GetFileName(file) + "  ·  try it as .ogg");
        }

        // ---------- default game configuration ----------
        static bool defaultApplied;
        static InstantActionConfigMenu buttonFor;
        static Text defaultLabel;
        static Image defaultBg;

        static void DefaultConfigTick()
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null || ia.loadedGameConfigsDD == null) return;
            var dd = ia.loadedGameConfigsDD;
            if (dd.options == null || dd.options.Count == 0) return;

            // Once per session, the first time Instant Action is set up with vanilla defaults.
            if (!defaultApplied)
            {
                defaultApplied = true;
                string want = defaultConfig.Value.Trim();
                if (want.Length > 0 && !GameManager.instance.hasNonDefaultGameModeParameters && dd.GetLabelText() == dd.options[0])
                {
                    int i = dd.options.IndexOf(want);
                    if (i > 0)
                    {
                        try
                        {
                            ia.SelectGameConfiguration(want);
                            ia.LoadGameConfiguration(i);
                            Plugin.Log.LogInfo("Loaded default game configuration: " + want);
                        }
                        catch (Exception e)
                        {
                            Plugin.Log.LogWarning("Default configuration '" + want + "' failed, using vanilla: " + e.Message);
                            try { ia.LoadGameConfiguration(0); } catch { }
                        }
                    }
                    else Plugin.Log.LogWarning("Default configuration '" + want + "' not found, using vanilla.");
                }
            }

            if (buttonFor != ia) MakeDefaultButton(ia);
            if (defaultLabel != null)
            {
                string cur = dd.GetLabelText();
                bool isDefault = defaultConfig.Value.Length > 0 && cur == defaultConfig.Value;
                bool vanilla = cur == dd.options[0] || cur == "DEFAULT (MODIFIED)";
                defaultLabel.text = isDefault ? "★ DEFAULT" : vanilla ? (defaultConfig.Value.Length > 0 ? "CLEAR DEFAULT" : "VANILLA") : "SET AS DEFAULT";
                defaultLabel.color = isDefault ? Theme.OnAccent : Theme.TextPrimary;
                defaultBg.color = isDefault ? Theme.Accent : Theme.Interactive;
            }
        }

        static void MakeDefaultButton(InstantActionConfigMenu ia)
        {
            buttonFor = ia;
            var ddRt = ia.loadedGameConfigsDD.transform as RectTransform;
            if (ddRt == null || ddRt.parent == null) return;
            var go = new GameObject("Reloaded Default Config Button", typeof(RectTransform));
            go.layer = ddRt.gameObject.layer;
            go.transform.SetParent(ddRt.parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = ddRt.anchorMin; rt.anchorMax = ddRt.anchorMax; rt.pivot = ddRt.pivot;
            float h = Mathf.Max(30f, ddRt.rect.height);
            rt.sizeDelta = new Vector2(190f, h);
            // Directly below the configuration picker.
            rt.anchoredPosition = ddRt.anchoredPosition + new Vector2(0f, -(ddRt.rect.height + 8f));
            defaultBg = go.AddComponent<Image>();
            Kit.Round(defaultBg, Kit.Radius.Control);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = defaultBg;
            btn.onClick.AddListener(ToggleDefault);
            var lbl = new GameObject("Text", typeof(RectTransform));
            lbl.transform.SetParent(go.transform, false);
            var lrt = (RectTransform)lbl.transform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.sizeDelta = Vector2.zero;
            defaultLabel = lbl.AddComponent<Text>();
            var any = ddRt.GetComponentInChildren<Text>(true);
            defaultLabel.font = any != null ? any.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
            defaultLabel.fontSize = Tokens.TypeScale.SectionLabel; defaultLabel.fontStyle = FontStyle.Bold;
            defaultLabel.alignment = TextAnchor.MiddleCenter;
            defaultLabel.raycastTarget = false;
        }

        static void ToggleDefault()
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            var dd = ia.loadedGameConfigsDD;
            string cur = dd.GetLabelText();
            bool vanilla = cur == dd.options[0] || cur == "DEFAULT (MODIFIED)";
            if (vanilla || cur == defaultConfig.Value) { defaultConfig.Value = ""; Toast.Show("Default configuration cleared (vanilla)"); }
            else { defaultConfig.Value = cur; Toast.Show("Default configuration: " + cur); }
        }
    }
}
