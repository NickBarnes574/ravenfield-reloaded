// Plays the menu music on its own audio source, which no scene change touches, and keeps the map silent until you
// deploy (rules: MusicModel.cs). Why the map used to cut in and out: its sounds start with the scene, the game mutes
// its mixer one step later (OnPrepareSwitchLevel) and opens it again a frame after that (OnIngameLevelStarted),
// all while the loading or deploy screen is up. Two locks now hold it: the game's own "Zero" mix, which every later
// request waits behind, and the listener volume for sounds that don't go through the game's mixer.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class MenuMusicPlayer
    {
        static readonly MusicModel model = new MusicModel();
        static readonly MusicFacts facts = new MusicFacts();
        static AudioSource source;
        static AudioListener ears;       // used only while no scene has a listener of its own
        static AudioClip[] list = new AudioClip[0];
        static int index;
        static bool started, held, levelStarting, applying;
        static AudioManager.AudioSnapshot? asked;   // the mix the game wanted while it was held
        static float earsAt, heardAt = -1f, worldSet = 1f;
        static string heardWhat;
        static readonly float[] buffer = new float[512];

        public static AudioSource Source => source;
        // The map is silent: menu sounds have to go around the same locks.
        public static bool MapHeld => held;

        public static void Init()
        {
            var go = new GameObject("RF Menu Music");
            UnityEngine.Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0f; source.priority = 0; source.loop = false;
            source.ignoreListenerPause = true;    // loading and the pause menu pause the rest
            source.ignoreListenerVolume = true;
            source.bypassEffects = source.bypassListenerEffects = source.bypassReverbZones = true;
            ears = go.AddComponent<AudioListener>();
            ears.enabled = false;
            SceneManager.sceneLoaded += (s, m) => { try { Ears(); } catch { } };
        }

        // New tracks: from the first one. The old clips may be destroyed after this.
        public static void SetTracks(List<AudioClip> tracks)
        {
            if (source != null) { source.Stop(); source.clip = null; }
            list = tracks != null ? tracks.ToArray() : new AudioClip[0];
            index = 0; started = false;
        }

        // Prefixes on the game's level start, restart and return to the menu: the sound of the old scene ends here, and the
        // next frame blocks. The map's first sounds start inside that frame.
        public static void LevelStarting()
        {
            if (source == null) return;
            levelStarting = true;
            Hold();
            TakeEars();
        }
        public static void LeavingMatch() => TakeEars();

        static MusicScene Scene()
        {
            int b = SceneManager.GetActiveScene().buildIndex;
            if (b == 0) return MusicScene.Start;
            if (b == 1) return MusicScene.Menu;
            if (b == 2) return MusicScene.Loading;
            if (GameManager.instance == null) return MusicScene.Other;
            if (GameManager.IsInMainMenu()) return MusicScene.Menu;
            bool none;
            return GameManager.IsIngame(out none) && !none && !GameManager.IsInMapEditor() ? MusicScene.Level : MusicScene.Other;
        }

        static void Look()
        {
            facts.Scene = Scene();
            facts.Dt = Time.unscaledDeltaTime;
            facts.LevelStarting = levelStarting; levelStarting = false;
            facts.CurtainUp = Loading.Covering;
            facts.DeployOpen = facts.Accepted = facts.Alive = facts.InsertionCamera = facts.NoPlayer = facts.PauseMenu = false;
            if (facts.Scene != MusicScene.Level || LoadoutUi.instance == null) return;
            facts.DeployOpen = LoadoutUi.IsOpen();
            facts.Accepted = !DeployCover.IsFirst();
            facts.NoPlayer = GameManager.IsSpectating() || GameManager.gameOver;
            facts.PauseMenu = IngameMenuUi.instance != null && IngameMenuUi.IsOpen();
            var a = LocalPlayer.actor;
            facts.Alive = a != null && !a.dead && IngameUI.instance != null && IngameUI.IsVisible();
            var c = LocalPlayer.controller as FpsActorController;
            if (c != null && GameModeBase.activeGameMode is SpecOpsMode && c.IsUsingOverrideCamera())
            {
                var cam = c.GetActiveCamera();
                facts.InsertionCamera = cam != null && (SceneryCamera.instance == null || cam != SceneryCamera.instance.camera);
            }
        }

        public static void Tick()
        {
            if (source == null) return;
            try { Step(); }
            catch (Exception e)
            {
                // Never leave the game silent.
                Plugin.Log.LogWarning("[Music] off: " + e);
                if (held) { held = false; Mix(asked ?? AudioManager.AudioSnapshot.Default, 0f); }
                AudioListener.volume = 1f;
                UnityEngine.Object.Destroy(source.gameObject); source = null; ears = null;
            }
        }

        static void Step()
        {
            Look();
            var before = model.Phase;
            model.Step(facts, IntroVideo.Playing);
            if (model.MapHeld) Hold(); else Release();
            if (model.Phase != before)
            {
                heardWhat = model.Phase.ToString(); heardAt = Time.unscaledTime + 2f;
                Plugin.Log.LogInfo("[Music] " + before + " -> " + model.Phase + ", " + Now());
            }
            if (Time.unscaledTime >= earsAt) { earsAt = Time.unscaledTime + 0.25f; Ears(); }
            Music();
            if (heardAt >= 0f && Time.unscaledTime >= heardAt)
            {
                heardAt = -1f;
                Plugin.Log.LogInfo("[Music] " + heardWhat + " after 2 s: " + Now() + ", music level " + Level(true) + ", everything " + Level(false) + ", map " + (held ? "silent" : "at " + model.World.ToString("0.00")));
            }
        }

        static string Now() => source.clip == null || !source.isPlaying ? "no music" : source.clip.name + " at " + source.time.ToString("0.0") + " s, volume " + source.volume.ToString("0.00");

        static string Level(bool own)
        {
            float peak = 0f;
            if (own) { if (source.isPlaying) source.GetOutputData(buffer, 0); else return "0"; } else AudioListener.GetOutputData(buffer, 0);
            foreach (var x in buffer) peak = Mathf.Max(peak, Mathf.Abs(x));
            return peak.ToString("0.000");
        }

        static void Music()
        {
            bool play = Reloaded.OwnMusic && list.Length > 0 && model.Wanted && !IntroVideo.Pending;
            if (!play)
            {
                if (started) { source.Stop(); started = false; }
                return;
            }
            source.volume = Reloaded.MusicVolume * model.Gain;
            if (source.isPlaying) return;
            // The first track, the next one, or the same again after the audio output was changed.
            if (!started) index = 0; else index = (index + 1) % list.Length;
            started = true;
            source.clip = list[index];
            source.time = 0f;
            source.Play();
        }

        // ---------- the map ----------
        static void Hold()
        {
            if (held) return;
            AudioListener.volume = worldSet = 0f;
            held = true; asked = null;
            Mix(AudioManager.AudioSnapshot.Zero, 0f);
        }

        static void Release()
        {
            if (held)
            {
                held = false;
                Mix(asked ?? AudioManager.AudioSnapshot.Default, MusicModel.WorldFadeIn);
            }
            if (worldSet != model.World) AudioListener.volume = worldSet = model.World;   // only while it changes
        }

        static void Mix(AudioManager.AudioSnapshot s, float seconds)
        {
            if (AudioManager.instance == null) return;
            applying = true;
            try { AudioManager.TransitionToSnapshot(s, seconds); } finally { applying = false; }
        }

        // ---------- listener ----------
        // Nothing is heard without one, and scenes come and go: the deploy camera switches its own off, and none exists
        // while a scene is swapped.
        static void Ears()
        {
            if (ears == null) return;
            // The intro and loading scenes are only passed through: their own ends when they do.
            if (facts.Scene == MusicScene.Loading || facts.Scene == MusicScene.Start) { if (Scene() == facts.Scene) { TakeEars(); return; } }
            bool other = false;
            foreach (var l in UnityEngine.Object.FindObjectsOfType<AudioListener>()) if (l != ears && l.enabled) { other = true; break; }
            if (ears.enabled == other) ears.enabled = !other;
        }

        // This scene is about to go: listen here already, so the music has no gap while the next one loads.
        static void TakeEars()
        {
            if (ears == null) return;
            foreach (var l in UnityEngine.Object.FindObjectsOfType<AudioListener>()) if (l != ears) l.enabled = false;
            ears.enabled = true;
        }

        internal static class Patches
        {
            // The game's own menu music player: quiet while this one plays.
            [HarmonyPrefix, HarmonyPatch(typeof(MenuMusic), "Play")]
            static bool Play() => !Reloaded.OwnMusic;
            [HarmonyPrefix, HarmonyPatch(typeof(MenuMusic), "Update")]
            static bool Update() => !Reloaded.OwnMusic;

            // Every mix change of the game goes through here (level start, spawn, map triggers).
            [HarmonyPrefix, HarmonyPatch(typeof(AudioManager), nameof(AudioManager.TransitionToSnapshot))]
            static bool Snapshot(AudioManager.AudioSnapshot snapshot)
            {
                if (!held || applying) return true;
                if (snapshot != AudioManager.AudioSnapshot.Zero) asked = snapshot;
                return false;
            }
        }
    }
}
