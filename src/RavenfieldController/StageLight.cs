// A preview stage's own light (29 Dec 2026). On a camera that shows something on a stage far above the map: while that camera
// draws, only its own lamps shine. The map's sun, ambient light and fog are put aside and come back right after, so a gun looks
// the same over the desert, in the woods and at night. The lamps are off the rest of the time, so stages never add up.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace RavenfieldController
{
    internal class StageLight : MonoBehaviour
    {
        // Light of the room from all sides; part of the picture, not of the interface. Bright enough that black guns keep their shapes.
        public Color Ambient = Theme.Hex(0x80858F);

        // Behind every weapon and soldier: dark, so both a black gun and a pale one stand out (the middle gray of Thumbnail hid the black ones).
        public static readonly Color Backdrop = Theme.Surface;

        readonly List<Light> lamps = new List<Light>(), dimmed = new List<Light>();
        bool on, fog; AmbientMode mode; Color sky; float strength, reflections; SphericalHarmonicsL2 probe;

        // Lamps ride with the camera: angles as seen from it.
        public void Lamp(Vector3 angles, float power)
        {
            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.localRotation = Quaternion.Euler(angles);
            l.type = LightType.Directional; l.cullingMask = GetComponent<Camera>().cullingMask; l.intensity = power; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false;
            lamps.Add(l);
        }
        // Key from the upper left, a cooler one from behind and a soft one from above: edges stand out from the background.
        // power: 1 for the game's textured guns; our plain painted ones need less, or black reads as bare metal (0.85.20.118).
        public void Studio(float power = 1f)
        {
            Lamp(new Vector3(36f, 38f, 0f), 1.35f * power); Lamp(new Vector3(18f, -140f, 0f), 0.75f * power); Lamp(new Vector3(70f, -30f, 0f), 0.45f * power);
            full = Ambient; strong = lamps.Select(l => l.intensity / power).ToArray(); Level(power);
        }
        // The same light, stronger or weaker.
        public void Level(float power)
        {
            for (int i = 0; i < strong.Length; i++) if (lamps[i] != null) lamps[i].intensity = strong[i] * power;
            Ambient = full * power; mirror = 0.35f * power * power;
        }
        float mirror = 0.35f; Color full; float[] strong = new float[0];

        void OnPreCull()
        {
            if (on) return;
            on = true; int mask = GetComponent<Camera>().cullingMask;
            for (int layer = 0; layer < 32; layer++)
            {
                if ((mask & 1 << layer) == 0) continue;
                foreach (var l in Light.GetLights(LightType.Directional, layer)) if (l != null && l.enabled && !lamps.Contains(l)) { l.enabled = false; dimmed.Add(l); }
            }
            foreach (var l in lamps) if (l != null) l.enabled = true;
            fog = RenderSettings.fog; mode = RenderSettings.ambientMode; sky = RenderSettings.ambientLight; strength = RenderSettings.ambientIntensity; reflections = RenderSettings.reflectionIntensity; probe = RenderSettings.ambientProbe;
            var flat = new SphericalHarmonicsL2(); flat.AddAmbientLight(Ambient);
            RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = flat; RenderSettings.reflectionIntensity = mirror;
        }
        void OnPostRender() { Back(); }
        void OnDisable() { Back(); }

        void Back()
        {
            if (!on) return;
            on = false;
            foreach (var l in lamps) if (l != null) l.enabled = false;
            foreach (var l in dimmed) if (l != null) l.enabled = true;
            dimmed.Clear();
            RenderSettings.fog = fog; RenderSettings.ambientMode = mode; RenderSettings.ambientLight = sky; RenderSettings.ambientIntensity = strength; RenderSettings.ambientProbe = probe; RenderSettings.reflectionIntensity = reflections;
        }
    }
}
