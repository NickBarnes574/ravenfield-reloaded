// Quiet sounds for moving, selecting, going back, changing a value or page, starting, and "not possible" in the menus
// (Nick 27 Dec 2026). MenuNav says what happened; at most one sound a frame. Nothing here plays during play: MenuNav only
// runs while a menu owns the input. Volume: Interface.MenuSoundVolume (0 = off), on top of the game's effects volume.
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class UiSounds
    {
        static ConfigEntry<int> volume;
        static readonly Dictionary<UiSound, AudioClip> clips = new Dictionary<UiSound, AudioClip>();
        static AudioSource source;
        static UiSound pending;
        static bool broken;

        public static void Bind(ConfigFile c)
        {
            volume = c.Bind("Interface", "MenuSoundVolume", 60, new ConfigDescription("Volume of the menu sounds (moving, selecting, going back). 0 = off. Also follows the game's effects volume.", new AcceptableValueRange<int>(0, 100)));
            // The game resets its audio when the output settings change, which empties generated clips.
            AudioSettings.OnAudioConfigurationChanged += changed => clips.Clear();
        }

        public static void Play(UiSound s) { if (s > pending) pending = s; }

        // Once a frame, after MenuNav (Plugin.Update).
        public static void Flush()
        {
            var s = pending; pending = UiSound.None;
            if (s == UiSound.None || broken || volume == null || volume.Value <= 0) return;
            try
            {
                if (source == null)
                {
                    var go = new GameObject("RF Menu Sounds");
                    Object.DontDestroyOnLoad(go);
                    source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false; source.spatialBlend = 0f; source.priority = 0;
                    source.ignoreListenerPause = true;     // the pause menu pauses the rest
                    source.ignoreListenerVolume = true;    // the map is silent until you deploy (MenuMusicPlayer)
                }
                // While the map is held silent, past the game's mixer, with the effects volume applied here.
                bool around = MenuMusicPlayer.MapHeld;
                source.outputAudioMixerGroup = around || GameManager.instance == null ? null : GameManager.instance.masterMixerGroup;
                AudioClip clip;
                if (!clips.TryGetValue(s, out clip) || clip == null)
                {
                    var data = UiSoundModel.Samples(s);
                    clips[s] = clip = AudioClip.Create("Reloaded menu " + s, data.Length, 1, UiSoundModel.Rate, false);
                    clip.SetData(data, 0);
                }
                source.PlayOneShot(clip, UiSoundModel.Gain(volume.Value) * (around ? MusicModel.Slider(Reloaded.GameSlider(OptionSlider.Id.SfxVolume)) : 1f));
            }
            catch (System.Exception e) { broken = true; Plugin.Log.LogWarning("[Sounds] menu sounds off: " + e.Message); }
        }
    }
}
