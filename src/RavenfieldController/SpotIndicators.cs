// Who is noticing you: replaces the game's detection arrows and blips (DetectionUi), rules and sizes in SpotModel.cs.
// An arrow round the crosshair points at the watcher and fills from its middle; a second mark stands above the watcher itself.
// Amber = noticing, red = has seen you. A soldier or a crew: curved arrow and triangle (a vehicle: its type icon). A camera or a
// sentry gun: segmented arc with an icon. Own maps report their cameras through Watch (Mountain Base 0.14.0 finds it by name).
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using M = RavenfieldController.SpotModel;

namespace RavenfieldController
{
    internal static class SpotIndicators
    {
        static readonly Dictionary<object, SpotEntry> all = new Dictionary<object, SpotEntry>();      // key: the soldier's AI, or the map's own object
        static readonly List<object> gone = new List<object>(); static readonly List<object> keys = new List<object>();
        static readonly List<SpotEntry> list = new List<SpotEntry>(); static readonly List<float> angles = new List<float>();
        static readonly HashSet<object> marked = new HashSet<object>();       // soldiers and vehicles with a mark above them
        static bool broken; static int scene = -1, stepped = -1, drawnAt = -10;

        static bool Works { get { return !broken; } }
        static void Fail(Exception e) { if (!broken) Plugin.Log.LogWarning("[Spotting] stopped, the game's own indicators are back: " + e); broken = true; all.Clear(); }

        static SpotEntry Of(object key, SpotKind kind)
        {
            int h = SceneManager.GetActiveScene().handle; if (h != scene) { scene = h; all.Clear(); }
            SpotEntry e; if (!all.TryGetValue(key, out e)) all[key] = e = new SpotEntry { Kind = kind };
            return e;
        }

        // For our own maps. DON'T RENAME: found by reflection. Call every frame while `source` sees somebody or is still unsure
        // (sure 0..1, 1 = has seen them); when the calls stop, the indicator fades. kind: 1 camera, 2 sentry gun.
        // True = shown here, so the map needs no message of its own.
        public static bool Watch(object source, int kind, Vector3 at, float sure, bool seesPlayer)
        {
            if (!Works || source == null || Plugin.Instance == null) return false;
            try
            {
                var e = Of(source, kind == 2 ? SpotKind.Sentry : SpotKind.Camera);
                e.X = at.x; e.Y = at.y; e.Z = at.z; e.Hear(sure, seesPlayer, Time.time);
                return true;
            }
            catch (Exception x) { Fail(x); return false; }
        }

        // Does this soldier or vehicle have our mark above it right now? Then its tag (Markers) waits: both stand in the same place.
        internal static bool Above(object soldierOrVehicle) { return soldierOrVehicle != null && Time.frameCount - drawnAt <= 1 && marked.Contains(soldierOrVehicle); }

        // ---------- the game's side ----------
        static void Update(float now, float dt)
        {
            int h = SceneManager.GetActiveScene().handle; if (h != scene) { scene = h; all.Clear(); }
            keys.Clear(); keys.AddRange(all.Keys); gone.Clear();
            foreach (var k in keys)
            {
                var e = all[k]; var ai = k as AiActorController;
                if (ai != null) Read(ai, e, now);
                else if (k is AiActorController) e.HeardAt = e.SpottedAt = -100f;          // destroyed
                if (!e.Step(now, dt)) gone.Add(k);
            }
            foreach (var k in gone) all.Remove(k);
        }
        static void Read(AiActorController ai, SpotEntry e, float now)
        {
            var a = ai.actor;
            if (a == null || a.dead) { e.HeardAt = e.SpottedAt = -100f; return; }
            var v = a.IsSeated() ? a.seat.vehicle : null; e.Kind = v != null ? SpotKind.Vehicle : SpotKind.Soldier;
            var p = v != null ? Markers.VehicleCenter(v) : a.CenterPosition(); e.X = p.x; e.Y = p.y; e.Z = p.z;
            if (ai.slowTargetDetection) { if (ai.targetDetectionProgress > 0f || ai.HasTarget()) e.Hear(Mathf.Min(0.999f, Mathf.Max(ai.targetDetectionProgress, M.Least + 0.01f)), e.You, now); return; }
            // He knows now. Red if it is you he has seen; alarmed by something else, the arrow just goes.
            if (e.SpottedAt < 0f && ai.GetTarget() == LocalPlayer.actor && ai.HasSpottedTarget()) e.Hear(1f, true, now);
        }

        // ---------- drawing ----------
        static Texture2D Art(string n) { return Glyphs.Resource("art.spot-" + n + ".png"); }
        static Camera Cam() { var c = LocalPlayer.controller != null ? LocalPlayer.controller.GetActiveCamera() : null; return c != null ? c : Camera.main; }

        // OnGUI, only without a menu.
        public static void Draw()
        {
            if (!Works || Event.current.type != EventType.Repaint) return;
            try
            {
                if (all.Count == 0) return;
                if (stepped != Time.frameCount) { stepped = Time.frameCount; Update(Time.time, Time.deltaTime); }
                var me = LocalPlayer.actor; var cam = Cam();
                if (all.Count == 0 || cam == null || me == null || me.dead || GameManager.IsSpectating()) return;
                drawnAt = Time.frameCount;
                var f = cam.transform.forward; if (Mathf.Abs(f.y) > 0.98f) f = cam.transform.up * -Mathf.Sign(f.y);        // looking straight up or down
                Render(cam, f, me.CenterPosition(), Time.time, Screen.height / 1080f);
            }
            catch (Exception e) { Fail(e); }
        }

        static void Render(Camera cam, Vector3 forward, Vector3 from, float now, float scale)
        {
            keys.Clear(); list.Clear(); angles.Clear(); marked.Clear();
            foreach (var kv in all) { keys.Add(kv.Key); list.Add(kv.Value); angles.Add(M.Angle(forward.x, forward.z, kv.Value.X - from.x, kv.Value.Z - from.z)); }
            var old = GUI.color;
            for (int i = 0; i < list.Count; i++) Mark(cam, keys[i], list[i], now, scale);
            foreach (int i in M.Pick(list, angles, now)) Arrow(list[i], angles[i], now, scale);
            GUI.color = old;
        }

        static Color Tint(SpotEntry e, float now) { return e.Red(now) ? Theme.Danger : Theme.Accent; }      // the colors of the tags: Accent reads on sand, Warning doesn't

        static void Arrow(SpotEntry e, float angle, float now, float s)
        {
            bool sensor = M.Sensor(e.Kind); string n = sensor ? "sensor" : "enemy"; var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            var r = new Rect(c.x - M.ArtW * 0.5f * s, c.y - (M.ArtFrom + M.ArtH) * s, M.ArtW * s, M.ArtH * s);
            var was = GUI.matrix; GUIUtility.RotateAroundPivot(angle, c);
            GUI.color = Theme.Shadow(0.55f * e.Alpha); GUI.DrawTexture(r, Art(n + "-back"));
            GUI.color = Theme.Alpha(Theme.TextPrimary, 0.38f * e.Alpha); GUI.DrawTexture(r, Art(n));
            float h = M.HalfFill(e.Fill(now));
            GUI.color = Theme.Alpha(Tint(e, now), e.Alpha);
            GUI.DrawTextureWithTexCoords(new Rect(r.x + r.width * (0.5f - h), r.y, r.width * 2f * h, r.height), Art(n), new Rect(0.5f - h, 0f, 2f * h, 1f));
            GUI.matrix = was;
            if (!sensor) return;
            float a = angle * Mathf.Deg2Rad;                                   // the icon stays upright
            Badge(new Vector2(c.x + Mathf.Sin(a) * M.BadgeAt * s, c.y - Mathf.Cos(a) * M.BadgeAt * s), IconOf(e.Kind), Tint(e, now), e.Alpha, s);
        }

        static string IconOf(SpotKind k) { return k == SpotKind.Sentry ? TacticalArt.Art(TacticalArt.Emplacement) : IconId.SecurityCamera; }

        static void Badge(Vector2 at, string icon, Color col, float alpha, float s)
        {
            float w = M.Badge * s; var r = new Rect(at.x - w / 2f, at.y - w / 2f, w, w); GUI.color = Color.white;
            Round(r, Theme.Alpha(Theme.Background, 0.85f * alpha), 0f, 6f * s);
            Round(r, Theme.Alpha(col, alpha), Mathf.Max(1f, 2f * s), 6f * s);
            var t = Icons.Tex(icon); if (t == null) return;
            float i = w * 0.72f; GUI.color = Theme.Alpha(col, alpha); GUI.DrawTexture(new Rect(at.x - i / 2f, at.y - i / 2f, i, i), t);
        }
        static void Round(Rect r, Color c, float border, float radius) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, border, radius); }

        // Above the watcher itself, while it is on the screen.
        static void Mark(Camera cam, object key, SpotEntry e, float now, float s)
        {
            var ai = key as AiActorController; Vector3 at = new Vector3(e.X, e.Y, e.Z); Vehicle v = null;
            if (ai != null)
            {
                if (!e.You || ai.actor == null) return;
                v = ai.actor.IsSeated() ? ai.actor.seat.vehicle : null;
                if (v != null) { if (marked.Contains(v)) return; at = Markers.RoofOf(v); } else at = Markers.HeadOf(ai.actor);
            }
            else at += Vector3.up * 0.35f;
            var p = VehicleMotion.WorldToScreen(cam, at); if (p.z <= 0f || p.x < 0f || p.x > Screen.width || p.y < 0f || p.y > Screen.height) return;
            if (ai != null && e.Alpha > 0.5f) marked.Add(v != null ? (object)v : ai.actor);
            var q = new Vector2(p.x, Screen.height - p.y); var col = Tint(e, now); float fill = e.Fill(now);
            if (e.Kind == SpotKind.Soldier) { Triangle(q, col, fill, e.Alpha, s); return; }
            float w = M.Badge * s, bh = 7f * s; q.y -= 2f * s;                 // a badge with a bar under it
            Badge(new Vector2(q.x, q.y - bh - 3f * s - w / 2f), v != null ? TacticalArt.Art(Markers.ArtOf(v)) : IconOf(e.Kind), col, e.Alpha, s);
            GUI.color = Color.white; var bar = new Rect(q.x - w / 2f, q.y - bh, w, bh);
            Round(bar, Theme.Alpha(Theme.Background, 0.85f * e.Alpha), 0f, 2f * s);
            float g = 1.5f * s; Round(new Rect(bar.x + g, bar.y + g, (w - 2f * g) * fill, bh - 2f * g), Theme.Alpha(col, e.Alpha), 0f, 0f);
        }

        static void Triangle(Vector2 at, Color col, float fill, float alpha, float s)
        {
            string art = TacticalArt.Art(TacticalArt.EnemySoldier); var t = Icons.Tex(art); if (t == null) return;
            float w = M.Triangle * 1.2f * s; var r = new Rect(at.x - w / 2f, at.y - w, w, w);
            var back = Icons.Tex(TacticalArt.Backing(art)); if (back != null) { GUI.color = Theme.Shadow(0.55f * alpha); GUI.DrawTexture(r, back); }
            GUI.color = Theme.Alpha(Theme.TextPrimary, 0.38f * alpha); GUI.DrawTexture(r, t);
            // Inside its outline the drawing runs from 7 to 18 of 24; it fills from the tip up.
            float y = fill >= 1f ? 1f : (7f + 11f * fill) / 24f;
            GUI.color = Theme.Alpha(col, alpha); GUI.DrawTextureWithTexCoords(new Rect(r.x, r.yMax - r.height * y, r.width, r.height * y), t, new Rect(0f, 0f, 1f, y));
            var line = Icons.Tex(TacticalArt.Art("marker-enemy-line")); if (line != null) GUI.DrawTexture(r, line);
        }

        internal static class Patches
        {
            // Called by every enemy who sees you and doesn't know you yet. False = the game's own arrow and blip stay away.
            [HarmonyPatch(typeof(DetectionUi), "StartDetection")]
            [HarmonyPrefix]
            static bool Start(AiActorController ai)
            {
                if (!Works || ai == null) return true;
                try
                {
                    var e = Of(ai, SpotKind.Soldier); e.You = true; e.HeardAt = Time.time;
                    if (e.Sure <= 0f) e.Sure = M.Least + 0.01f;                // the game hasn't counted yet: show at once
                    return false;
                }
                catch (Exception x) { Fail(x); return true; }
            }
        }
    }
}
