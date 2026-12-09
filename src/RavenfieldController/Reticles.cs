// Vehicle reticles (IMGUI). Two markers, Modern (War Thunder-like) style by default:
//  - Aim reticle: where the camera is aiming (Modern controls). The turret turns toward it.
//  - Gun reticle: where the gun is pointing right now. Its ring fills up while the gun reloads.
// Shapes are baked once into textures from simple lines/circles, with a dark outline for contrast.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    public enum AimReticleStyle { Modern, Cross, Dot, Circle, Chevron, None }
    public enum GunReticleStyle { Modern, Ring, RingDot, Cross, Dot, None }
    public enum ReticleColour { White, Green, Yellow, Orange, Red, Cyan, Magenta }

    internal static class Reticles
    {
        static ConfigEntry<AimReticleStyle> aimStyle;
        static ConfigEntry<GunReticleStyle> gunStyle;
        static ConfigEntry<ReticleColour> colour;
        static ConfigEntry<float> size, opacity;
        static ConfigEntry<bool> reload, range, status;
        static ConfigEntry<AimReticleStyle> footStyle;
        static ConfigEntry<bool> footWhenAiming;

        public static void Bind(ConfigFile c)
        {
            aimStyle = c.Bind("Reticles", "AimReticle", AimReticleStyle.Modern, "Marks where the camera is aiming with War Thunder controls. The turret turns toward it.");
            gunStyle = c.Bind("Reticles", "GunReticle", GunReticleStyle.Modern, "Marks where your vehicle's gun is pointing in third person (all vehicles). None hides it.");
            colour = c.Bind("Reticles", "ReticleColor", ReticleColour.White, "Colour of both reticles.");
            size = c.Bind("Reticles", "ReticleSize", 1f, new ConfigDescription("Size of both reticles.", new AcceptableValueRange<float>(0.5f, 2f)));
            opacity = c.Bind("Reticles", "ReticleOpacity", 0.9f, new ConfigDescription("How solid the reticles are.", new AcceptableValueRange<float>(0.2f, 1f)));
            reload = c.Bind("Reticles", "ShowReloadProgress", true, "The gun reticle dims and fills back up while the gun reloads.");
            status = c.Bind("Reticles", "ShowVehicleStatus", true, "Show your vehicle's health and the weapon's ammo next to the gun reticle.");
            range = c.Bind("Reticles", "ShowRange", true, "Show the distance to where you're aiming next to the aim reticle.");
            footStyle = c.Bind("Reticles", "OnFootReticle", AimReticleStyle.None, "A crosshair in the middle of the screen while on foot (hip fire). None = the game's own (no crosshair). Uses the reticle color, size and opacity.");
            footWhenAiming = c.Bind("Reticles", "OnFootReticleWhenAiming", false, "Keep the on-foot crosshair while aiming down sights.");
        }

        public static bool GunEnabled => gunStyle != null && gunStyle.Value != GunReticleStyle.None;

        static Color Tint()
        {
            Color c;
            switch (colour.Value)
            {
                case ReticleColour.Green: c = new Color(0.45f, 1f, 0.45f); break;
                case ReticleColour.Yellow: c = new Color(1f, 0.92f, 0.35f); break;
                case ReticleColour.Orange: c = new Color(1f, 0.62f, 0.15f); break;
                case ReticleColour.Red: c = new Color(1f, 0.3f, 0.25f); break;
                case ReticleColour.Cyan: c = new Color(0.35f, 0.95f, 1f); break;
                case ReticleColour.Magenta: c = new Color(1f, 0.4f, 0.95f); break;
                default: c = new Color(0.96f, 0.96f, 0.94f); break;
            }
            c.a = opacity.Value;
            return c;
        }

        // ---------- shapes ----------
        // Units: the texture spans -1..1 on both axes, y up.
        class Shape
        {
            public List<Vector4> Segs = new List<Vector4>();
            public List<float> Rings = new List<float>();
            public List<float> Discs = new List<float>();
            public float RingRadius = 0.7f; // where the reload arc goes
            public Shape Seg(float x1, float y1, float x2, float y2) { Segs.Add(new Vector4(x1, y1, x2, y2)); return this; }
            public Shape Ring(float r) { Rings.Add(r); RingRadius = r; return this; }
            public Shape Disc(float r) { Discs.Add(r); return this; }
            public Shape Ticks(float from, float to)
            {
                return Seg(0, from, 0, to).Seg(0, -from, 0, -to).Seg(from, 0, to, 0).Seg(-from, 0, -to, 0);
            }
        }

        static Shape AimShape(AimReticleStyle s)
        {
            switch (s)
            {
                case AimReticleStyle.Modern: return new Shape().Ticks(0.16f, 0.42f).Disc(0.035f);
                case AimReticleStyle.Cross: return new Shape().Ticks(0.08f, 0.55f);
                case AimReticleStyle.Dot: return new Shape().Disc(0.08f);
                case AimReticleStyle.Circle: return new Shape().Ring(0.3f).Disc(0.04f);
                case AimReticleStyle.Chevron: return new Shape().Seg(-0.4f, -0.32f, 0f, 0.02f).Seg(0f, 0.02f, 0.4f, -0.32f);
            }
            return null;
        }

        static Shape GunShape(GunReticleStyle s)
        {
            switch (s)
            {
                case GunReticleStyle.Modern:
                    return new Shape().Ring(0.62f).Seg(0, 0.62f, 0, 0.44f).Seg(0, -0.62f, 0, -0.44f).Seg(0.62f, 0, 0.44f, 0).Seg(-0.62f, 0, -0.44f, 0).Disc(0.035f);
                case GunReticleStyle.Ring: return new Shape().Ring(0.5f);
                case GunReticleStyle.RingDot: return new Shape().Ring(0.5f).Disc(0.06f);
                case GunReticleStyle.Cross:
                    { var x = new Shape().Seg(0.12f, 0.12f, 0.42f, 0.42f).Seg(-0.12f, 0.12f, -0.42f, 0.42f).Seg(0.12f, -0.12f, 0.42f, -0.42f).Seg(-0.12f, -0.12f, -0.42f, -0.42f); x.RingRadius = 0.55f; return x; }
                case GunReticleStyle.Dot: { var d = new Shape().Disc(0.09f); d.RingRadius = 0.3f; return d; }
            }
            return null;
        }

        const int N = 128;
        const float LineHalf = 2.4f, OutlineExtra = 2.6f; // in texture pixels

        class Baked { public Texture2D Fill, Outline; public float RingRadius; }
        static readonly Dictionary<string, Baked> cache = new Dictionary<string, Baked>();

        static Baked Get(string key, Func<Shape> make)
        {
            if (cache.TryGetValue(key, out var b) && b.Fill != null) return b;
            var s = make();
            if (s == null) return null;
            b = new Baked { Fill = Bake(s, LineHalf), Outline = Bake(s, LineHalf + OutlineExtra), RingRadius = s.RingRadius };
            cache[key] = b;
            return b;
        }

        static Texture2D Bake(Shape s, float half)
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float k = N / 2f; // pixels per unit
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2((x + 0.5f) / k - 1f, (y + 0.5f) / k - 1f);
                    float d = 1e9f; // distance in pixels to the nearest stroke edge
                    foreach (var sg in s.Segs) d = Mathf.Min(d, SegDist(p, new Vector2(sg.x, sg.y), new Vector2(sg.z, sg.w)) * k - half);
                    foreach (var r in s.Rings) d = Mathf.Min(d, Mathf.Abs(p.magnitude - r) * k - half);
                    foreach (var r in s.Discs) d = Mathf.Min(d, (p.magnitude - r) * k - (half - LineHalf));
                    px[y * N + x] = new Color(1, 1, 1, Mathf.Clamp01(0.5f - d));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - a - ab * h).magnitude;
        }

        static void DrawBaked(Baked b, Vector2 c, float px, Color tint)
        {
            var r = new Rect(c.x - px / 2, c.y - px / 2, px, px);
            GUI.DrawTexture(r, b.Outline, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.55f * tint.a), 0, 0);
            GUI.DrawTexture(r, b.Fill, ScaleMode.StretchToFill, true, 0, tint, 0, 0);
        }

        const float BaseSize = 84f; // reticle box size in pixels at 1080p, size 1

        // ---------- public drawing ----------
        // scale: pixels per 1080p pixel (Screen.height / 1080 in game; 1 inside the scaled settings panel).
        public static void DrawAim(Vector2 c, float scale, float distance)
        {
            if (aimStyle == null || aimStyle.Value == AimReticleStyle.None) return;
            var b = Get("aim" + aimStyle.Value, () => AimShape(aimStyle.Value));
            if (b == null) return;
            float px = BaseSize * size.Value * scale;
            var tint = Tint();
            DrawBaked(b, c, px, tint);
            if (range.Value && distance > 0f)
            {
                Styles(scale);
                string s = distance.ToString("0") + " m";
                var r = new Rect(c.x + px * 0.26f, c.y + px * 0.22f, 120 * scale, 26 * scale);
                rangeStyle.normal.textColor = new Color(0, 0, 0, 0.7f * tint.a);
                GUI.Label(new Rect(r.x + 1.5f * scale, r.y + 1.5f * scale, r.width, r.height), s, rangeStyle);
                rangeStyle.normal.textColor = tint;
                GUI.Label(r, s, rangeStyle);
            }
        }

        // On-foot crosshair at the centre of the screen.
        public static void DrawOnFoot()
        {
            if (footStyle == null || footStyle.Value == AimReticleStyle.None) return;
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated() || GameManager.gameOver) return;
            if (LoadoutUi.IsOpen() || IngameMenuUi.IsOpen() || StrategyUi.IsOpen()) return;
            if (!footWhenAiming.Value && (Plugin.AimHeld || a.IsAiming())) return;
            var b = Get("aim" + footStyle.Value, () => AimShape(footStyle.Value));
            if (b == null) return;
            float px = BaseSize * 0.5f * size.Value * (Screen.height / 1080f);
            DrawBaked(b, new Vector2(Screen.width / 2f, Screen.height / 2f), px, Tint());
        }

        // progress: 1 = ready to fire, below 1 = reloading (0..1).
        public static void DrawGun(Vector2 c, float scale, float progress)
        {
            if (!GunEnabled) return;
            var b = Get("gun" + gunStyle.Value, () => GunShape(gunStyle.Value));
            if (b == null) return;
            float px = BaseSize * size.Value * scale;
            var tint = Tint();
            bool loading = reload.Value && progress < 0.999f;
            if (!loading) { DrawBaked(b, c, px, tint); return; }

            // Reloading: dim reticle plus a clockwise arc that fills from the top.
            var dim = tint; dim.a *= 0.4f;
            DrawBaked(b, c, px, dim);
            float rad = b.RingRadius * px / 2f;
            int n = 40, lit = Mathf.FloorToInt(Mathf.Clamp01(progress) * n);
            float dot = Mathf.Max(2.5f, 4.2f * scale * size.Value);
            for (int i = 0; i < lit; i++)
            {
                float a = (i + 0.5f) / n * Mathf.PI * 2f;
                var p = new Vector2(c.x + Mathf.Sin(a) * rad, c.y - Mathf.Cos(a) * rad);
                GUI.DrawTexture(new Rect(p.x - dot / 2 - 1, p.y - dot / 2 - 1, dot + 2, dot + 2), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.5f * tint.a), 0, dot / 2 + 1);
                GUI.DrawTexture(new Rect(p.x - dot / 2, p.y - dot / 2, dot, dot), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, tint, 0, dot / 2);
            }
        }

        // Vehicle health bar and ammo count beside the gun reticle.
        public static void DrawStatus(Vector2 c, float scale, Vehicle v, Weapon w)
        {
            if (status == null || !status.Value || v == null || Hud.VehicleHudShown) return;   // v0.56: the vehicle HUD shows both
            Styles(scale);
            float px = BaseSize * size.Value * scale;
            var tint = Tint();
            float x = c.x + px * 0.42f, y = c.y + px * 0.08f;
            float frac = v.maxHealth > 0f ? Mathf.Clamp01(v.health / v.maxHealth) : 1f;
            float bw = 64f * scale, bh = 5f * scale;
            var hc = Color.Lerp(new Color(1f, 0.3f, 0.25f), new Color(0.45f, 1f, 0.45f), Mathf.InverseLerp(0.25f, 0.75f, frac));
            hc.a = tint.a;
            GUI.DrawTexture(new Rect(x - 1, y - 1, bw + 2, bh + 2), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.55f * tint.a), 0, 2);
            GUI.DrawTexture(new Rect(x, y, bw * frac, bh), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, hc, 0, 2);
            if (w == null) return;
            string ammo = null;
            try
            {
                var sw = w.GetActiveSubWeapon() ?? w;
                if (sw.configuration.ammo > 0)
                    ammo = sw.configuration.spareAmmo >= 0 ? sw.ammo + " | " + sw.spareAmmo : sw.ammo.ToString();
            }
            catch { }
            if (ammo == null) return;
            var r = new Rect(x, y + bh + 3f * scale, 160 * scale, 24 * scale);
            rangeStyle.normal.textColor = new Color(0, 0, 0, 0.7f * tint.a);
            GUI.Label(new Rect(r.x + 1.5f * scale, r.y + 1.5f * scale, r.width, r.height), ammo, rangeStyle);
            rangeStyle.normal.textColor = tint;
            GUI.Label(r, ammo, rangeStyle);
        }

        // Reload state of a vehicle weapon: 1 = ready, otherwise 0..1 progress.
        static readonly System.Reflection.FieldInfo lastFired = HarmonyLib.AccessTools.Field(typeof(Weapon), "lastFiredTimestamp");
        public static float ReadyFraction(Weapon w)
        {
            try
            {
                var sw = w.GetActiveSubWeapon() ?? w;
                if (sw.reloading) return Mathf.Clamp01(sw.GetReloadProgress());
                // Single-shot guns (tank cannons) reload through their cooldown.
                float cd = sw.configuration.cooldown;
                if (cd >= 0.5f && lastFired != null)
                {
                    float since = Time.time - (float)lastFired.GetValue(sw);
                    if (since < cd) return Mathf.Clamp01(since / cd);
                }
            }
            catch { }
            return 1f;
        }

        // Settings panel preview (drawn inside the panel's scaled GUI matrix).
        public static void DrawPreview(Rect r)
        {
            float t = Time.unscaledTime;
            var c = r.center;
            DrawAim(c, 1f, 350f);
            var g = new Vector2(c.x + Mathf.Sin(t * 0.9f) * 34f, c.y + Mathf.Sin(t * 1.7f) * 12f + 6f);
            float cycle = Mathf.Repeat(t, 4f);
            DrawGun(g, 1f, cycle < 2.5f ? cycle / 2.5f : 1f);
        }

        static GUIStyle rangeStyle;
        static float rangeScale = -1f;
        static void Styles(float scale)
        {
            if (rangeStyle != null && Mathf.Approximately(rangeScale, scale)) return;
            rangeStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            rangeScale = scale;
        }
    }
}
