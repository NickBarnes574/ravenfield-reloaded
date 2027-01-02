// Draws the two marks of a turret you turn by looking (tanks, mounted guns, door guns with War Thunder controls), third person.
// Numbers and shapes: TurretSightModel.cs. TankControls knows where you look, Extras where the gun points.
using System;
using System.Collections.Generic;
using UnityEngine;
using C = RavenfieldController.CrosshairModel;
using M = RavenfieldController.TurretSightModel;

namespace RavenfieldController
{
    internal static class TurretSight
    {
        static readonly List<CrosshairBox> boxes = new List<CrosshairBox>();
        static readonly Dictionary<int, Texture2D> baked = new Dictionary<int, Texture2D>();       // for one size at a time
        static float bakedFor = -1f, closed; static bool laid; static int lastFrame = -10;

        // Whole pixels, and both marks on the same kind of pixel, so that they fit together.
        static Vector2 Snap(Vector2 c, float s) { float half = (C.Thick(C.Line, s) & 1) * 0.5f; return new Vector2(Mathf.Floor(c.x) + half, Mathf.Floor(c.y) + half); }
        static void Fill(Rect r, Color col, float radius) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, col, 0f, radius); }
        static Color Dark(Color tint) { return Theme.Shadow(0.6f * tint.a); }

        static void Dot(Vector2 c, float s, Color tint)
        {
            int edge = C.Thick(C.Edge, s), dot = C.Thick(C.Dot, s); if ((dot & 1) != (C.Thick(C.Line, s) & 1)) dot++;
            Fill(new Rect(c.x - dot / 2f - edge, c.y - dot / 2f - edge, dot + 2 * edge, dot + 2 * edge), Dark(tint), dot / 2f + edge);
            Fill(new Rect(c.x - dot / 2f, c.y - dot / 2f, dot, dot), tint, dot / 2f);
        }

        static void Strokes(Vector2 c, float s, Color tint)
        {
            int edge = C.Thick(C.Edge, s); var dark = Dark(tint);
            foreach (var b in boxes) Fill(new Rect(c.x + b.X - edge, c.y + b.Y - edge, b.W + 2 * edge, b.H + 2 * edge), dark, 0f);
            foreach (var b in boxes) Fill(new Rect(c.x + b.X, c.y + b.Y, b.W, b.H), tint, 0f);
        }

        // Where you look. s = screen pixels per 1080p pixel, distance 0 = nothing there (the sky).
        public static void DrawAim(Vector2 c, float s, float distance)
        {
            float k = s * Reticles.Size; var tint = Reticles.FootTint; c = Snap(c, k);
            M.AimBoxes(k, boxes); Strokes(c, k, tint); Dot(c, k, tint);
            if (distance > 0f && Reticles.ShowsRange) Reticles.Words(new Vector2(c.x, c.y + M.RangeAt * k), s, distance.ToString("0") + " m");
        }

        // Where the gun points: `apart` pixels from where you look. progress: 1 = loaded, below = loading.
        public static void DrawGun(Vector2 c, Vector2 look, float s, float progress, VehicleWeaponKind kind)
        {
            float k = s * Reticles.Size, apart = (c - look).magnitude / Mathf.Max(0.01f, s);
            if (Time.frameCount - lastFrame > 2) { laid = false; closed = 0f; }
            if (Time.frameCount != lastFrame) { laid = M.Laid(laid, apart); closed = M.Close(closed, laid, Time.unscaledDeltaTime); } lastFrame = Time.frameCount;
            Mark(laid && apart < M.Same ? look : c, k, closed, progress, kind);
        }

        // Alone, where the weapon of an aircraft hits (VehicleSights).
        public static void DrawMark(Vector2 c, float s, float progress, VehicleWeaponKind kind) { Mark(c, s * Reticles.Size, 0f, progress, kind); }

        static void Mark(Vector2 c, float k, float shut, float progress, VehicleWeaponKind kind)
        {
            var tint = Reticles.FootTint; c = Snap(c, k); bool loading = Reticles.ShowsReload && progress < 0.999f;
            // Rockets and missiles: the launcher's four corners, as on foot. While loading everything is the ring that fills.
            if (!loading && (kind == VehicleWeaponKind.Rocket || kind == VehicleWeaponKind.Missile)) { C.Boxes(CrosshairKind.Launcher, M.Ring - C.Gap(CrosshairKind.Launcher) - 3f * shut, k, boxes); Strokes(c, k, tint); Dot(c, k, tint); return; }
            int step = loading ? 100 + M.LoadStep(progress) : M.GapStep(shut);
            Put(c, Get(step * 2 + 1, k), Dark(tint)); Put(c, Get(step * 2, k), tint); Dot(c, k, tint);
        }

        // The gun is out of the picture: an arrow beside your mark shows which way it points. barrel = its direction as the camera sees it.
        public static void DrawPointer(Vector2 look, float s, Vector3 barrel)
        {
            float k = s * Reticles.Size, a = M.PointerAngle(barrel.x, barrel.y, barrel.z); var tint = Reticles.FootTint; look = Snap(look, k); lastFrame = Time.frameCount; laid = false; closed = 0f;
            var was = GUI.matrix; GUIUtility.RotateAroundPivot(a, look); var at = look + new Vector2(M.Pointer * k, 0f);
            Put(at, Get(1001, k), Dark(tint)); Put(at, Get(1000, k), tint); GUI.matrix = was;
        }

        static void Put(Vector2 c, Texture2D t, Color col) { GUI.DrawTexture(new Rect(c.x - t.width / 2f, c.y - t.height / 2f, t.width, t.height), t, ScaleMode.StretchToFill, true, 0f, col, 0f, 0f); }

        // One picture a shape, drawn at the size it is shown in. Even numbers the shape, odd ones its dark rim.
        static Texture2D Get(int id, float k)
        {
            if (!Mathf.Approximately(k, bakedFor)) { foreach (var old in baked.Values) if (old != null) UnityEngine.Object.Destroy(old); baked.Clear(); bakedFor = k; }
            Texture2D t; if (baked.TryGetValue(id, out t) && t != null) return t;
            int line = C.Thick(C.Line, k), edge = (id & 1) * C.Thick(C.Edge, k), what = id / 2; bool arrow = id >= 1000;
            float r = Mathf.Round(M.Ring * k), size = M.PointerSize * k; int n = 2 * Mathf.CeilToInt((arrow ? size : r) + line / 2f + C.Thick(C.Edge, k) + 1f) + (line & 1);      // odd lines: a pixel in the middle
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n / 2f, dy = n / 2f - y - 0.5f, a;       // the texture's first row is the lowest
                if (arrow) a = M.Arrow(dx, dy, size, line, edge);
                else if (what >= 100) a = Mathf.Max(M.Dim * M.Quarters(dx, dy, r, line, edge, M.ClosedHalf), edge > 0 ? 0f : M.Loaded(dx, dy, r, line, (what - 100) / (float)M.LoadSteps));
                else a = M.Quarters(dx, dy, r, line, edge, Mathf.Lerp(M.OpenHalf, M.ClosedHalf, what / (float)M.GapSteps));
                px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * a));
            }
            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px); t.Apply(); return baked[id] = t;
        }

        // Settings preview: you look somewhere else, the ring follows, closes, fires and loads again.
        public static void DrawPreview(Rect r)
        {
            float p = Mathf.Repeat(Time.unscaledTime, 6f), off = p < 2f ? 1f - Mathf.SmoothStep(0f, 1f, p / 2f) : 0f, side = Mathf.Repeat(Time.unscaledTime, 12f) < 6f ? 1f : -1f;
            var look = r.center; if (Reticles.AimModern) DrawAim(look, 1f, 350f);
            if (Reticles.GunModern) Mark(look + new Vector2(side * 90f * off, 14f * off), Reticles.Size, Mathf.Clamp01((p - 1.9f) / 0.2f), p < 3f ? 1f : Mathf.Clamp01((p - 3f) / 2.5f), VehicleWeaponKind.Gun);
        }
    }
}
