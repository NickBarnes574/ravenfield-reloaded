// The on-foot crosshair (CrosshairModel.cs). Your bullets leave along the barrel, not through the middle of the screen
// (FpsActorController.UseMuzzleDirection), so the crosshair sits calmly where the barrel points and opens for whatever
// the gun does around that point: its spread, its sway, your steps. IMGUI, from Plugin.OnGUI.
using System;
using System.Collections.Generic;
using UnityEngine;
using M = RavenfieldController.CrosshairModel;

namespace RavenfieldController
{
    internal static class Crosshair
    {
        const int Solid = ~(1 << 18 | 1 << 2);      // everything but your own hands and gun, as the gun laser
        static readonly List<CrosshairBox> boxes = new List<CrosshairBox>();
        static readonly HashSet<string> told = new HashSet<string>();
        static Weapon gun; static string key; static CrosshairKind kind; static bool placed, failed, shoots;
        static Vector2 off;                          // from the middle of the screen, 1080p pixels, y down
        static float open, alpha, steady, away, still, busyAt = -9f; static Vector3 lastFrom, lastWay; static int stepped = -1;

        public static void Draw()
        {
            if (failed || Reticles.FootStyle == AimReticleStyle.None || Event.current.type != EventType.Repaint) return;
            try
            {
                if (stepped != Time.frameCount) { bool gap = Time.frameCount - stepped > 1; stepped = Time.frameCount; if (gap) alpha = 0f; Step(Time.deltaTime); }
                if (alpha <= 0f) return;
                float s = Screen.height / 1080f;
                Render(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) + off * s, s, Reticles.FootStyle, kind, Mathf.Min(open, M.Widest(off.magnitude, Reticles.Size)), alpha);
            }
            catch (Exception e) { failed = true; Plugin.Log.LogError("[Crosshair] switched off: " + e); }
        }

        // Where the crosshair is on the screen, for what has to agree with it (the gun laser). False = not shown.
        public static bool Ray(Camera cam, out Ray ray)
        {
            bool on = !failed && alpha > 0f && Time.frameCount - stepped <= 1 && cam != null; ray = new Ray();
            if (on) { float s = cam.pixelHeight / 1080f; ray = cam.ScreenPointToRay(new Vector3(cam.pixelWidth * 0.5f + off.x * s, cam.pixelHeight * 0.5f - off.y * s, 0f)); }
            return on;
        }

        static bool Wanted(Actor a, FpsActorController c, Weapon w)
        {
            if (a == null || c == null || w == null || a.dead || a.fallenOver || a.IsOnLadder() || GameManager.gameOver || GameManager.IsSpectating()) return false;
            if (a.IsSeated() && !a.seat.CanUsePersonalWeapons() || w is MountedWeapon) return false;
            if (LoadoutUi.IsOpen() || IngameMenuUi.IsOpen() || StrategyUi.IsOpen()) return false;
            if (c.GetActiveCamera() != c.fpCamera || c.IsSprinting()) return false;
            return Reticles.FootWhenAiming || !(Plugin.AimHeld || a.IsAiming() || Scopes.Up);
        }

        static void Step(float dt)
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller; var held = a != null ? a.activeWeapon : null; var w = held != null ? held.GetActiveSubWeapon() ?? held : null;
            bool on = Wanted(a, c, w); alpha = M.Show(alpha, on, dt);
            if (!on) { busyAt = Time.time; if (alpha <= 0f) placed = false; return; }       // fades where it is, as wide as it is; comes back where it belongs
            if (w != gun)
            {
                gun = w; placed = false; steady = 0f; key = (held.weaponEntry != null ? held.weaponEntry.name + " / " : "") + w.name.Replace("(Clone)", "");      // our M4 and M21 are both the game's AR-15 inside
                GunFlash flash; float blast; var e = held.weaponEntry;
                shoots = GunFx.Look(w, out flash, out blast); bool scoped = w.configuration.scopeAimObject != null || w.GetAimFov() < 25f;
                kind = M.KindOf(shoots, flash, w.configuration.auto, e != null && e.distance == WeaponManager.WeaponEntry.Distance.Short, blast, scoped);
                if (told.Add(key)) Plugin.Log.LogInfo("[Crosshair] " + key + ": " + kind);
            }
            var cam = c.fpCamera; float sway = 0f; Vector2 at; float v = a.Velocity().magnitude; bool grounded = c.OnGround() || a.IsSeated();
            if (!shoots) off = Vector2.zero;
            else
            {
                // Where the gun points once it is calm. The crosshair only ever goes there: what the barrel does meanwhile (coming up
                // after a sprint, kicking, reloading) opens it. It used to wait where it was while you fired, so a shot before the gun
                // was up left it halfway (Nick, 31 Dec).
                bool ready = held.unholstered && !held.reloading && !w.reloading; float shot = Reticles.SinceShot(w);
                if (!ready || !grounded || a.stance == Actor.Stance.Prone && v > 0.3f) busyAt = Time.time;
                Rest rest; if (!rests.TryGetValue(key, out rest)) rests[key] = rest = new Rest();
                var m = Muzzle(w); var hold = cam.transform.rotation * (c.WeaponParent() != null ? c.WeaponParent().localRotation : Quaternion.identity);
                if (m != null)
                {
                    // Only a gun that lies still shows its rest: drawing it goes on for a while after the game calls it ready.
                    Vector3 from = cam.transform.InverseTransformPoint(m.position), way = Quaternion.Inverse(hold) * m.forward;
                    still = M.Still((from - lastFrom).magnitude, (way - lastWay).magnitude, dt) ? still + dt : 0f; lastFrom = from; lastWay = way;
                    if (still > M.StillFor && M.Calm(shot, Time.time - busyAt)) rest.Learn(from, way, kind == CrosshairKind.Launcher, dt);
                }
                if (Hits(cam.transform.TransformPoint(rest.At), hold * rest.Way, cam, out at))
                {
                    float x = at.x, y = at.y; M.Keep(ref x, ref y);
                    if (!placed) { off = new Vector2(x, y); placed = true; }
                    off.x = M.Ease(off.x, x, dt, M.Settle); off.y = M.Ease(off.y, y, dt, M.Settle);
                }
                if (ready && m != null && kind != CrosshairKind.Launcher && Hits(m.position, m.forward, cam, out at)) sway = (at - off).magnitude;
                // For tuning from the log, once per gun: its rest, and a barrel that stays away from it.
                steady = v < 0.1f && shot > 1f && sway < 3f ? steady + dt : 0f; 
                if (steady > 1f && told.Add(key + " rest")) Plugin.Log.LogInfo("[Crosshair] " + key + " at rest points " + off.x.ToString("0") + ", " + off.y.ToString("0") + " px off the middle, looking " + Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x).ToString("0") + " deg down, spread " + w.GetCurrentSpreadMagnitude().ToString("0.0000"));
            }
            float spread = M.SpreadPixels(w.GetCurrentSpreadMagnitude(), cam.fieldOfView), calm = M.SpreadPixels(w.configuration.spread, cam.fieldOfView);
            open = M.Open(open, M.OpenFor(spread, sway, a.IsSeated() ? 0f : v, grounded), dt);
            // For tuning from the log, once per gun: what keeps it open when you stand still and don't fire.
            away = shoots && v < 0.1f && Reticles.SinceShot(w) > 1f && open > calm + 10f ? away + dt : 0f;
            if (away > 1f && told.Add(key + " open")) Plugin.Log.LogInfo("[Crosshair] " + key + " stays open at " + open.ToString("0") + " px: barrel " + sway.ToString("0") + " from its rest, spread " + spread.ToString("0") + " (calm " + calm.ToString("0") + "), on the ground " + grounded
                + ", reloading " + held.reloading + "/" + w.reloading + ", unholstered " + held.unholstered + "/" + w.unholstered + ", rounds " + w.ammo + ", last shot " + Reticles.SinceShot(w).ToString("0.0") + " s ago, still for " + still.ToString("0.0") + " s");
        }

        // How a gun is held when nothing moves it: its muzzle seen from the eye, and its barrel against the hold (the game's own
        // rotation of the gun by a tenth of your look up or down). Learned while it is calm; straight ahead until then.
        sealed class Rest
        {
            public Vector3 At = new Vector3(0.1f, -0.1f, 0.6f), Way = Vector3.forward; bool known;
            // Some launchers throw their round upward on purpose (Thumper 2 degrees, Hydra and Javelin more than 3): it comes down where
            // the launcher itself is pointed, so for them the hold counts and not the tube. Some Workshop guns have a muzzle that looks elsewhere.
            public void Learn(Vector3 at, Vector3 way, bool straight, float dt)
            {
                if (straight || way.z < 0.95f) way = Vector3.forward;
                float k = known ? 1f - M.Ease(1f, 0f, dt, M.LearnIn) : 1f; known = true;
                At = Vector3.Lerp(At, at, k); Way = Vector3.Slerp(Way, way, k);
            }
        }
        static readonly Dictionary<string, Rest> rests = new Dictionary<string, Rest>();

        static Transform Muzzle(Weapon w) { var ms = w.configuration.muzzles; return ms != null && ms.Length > 0 ? ms[0] : null; }

        // Where a shot from there would hit, seen from the middle of the screen.
        static bool Hits(Vector3 from, Vector3 way, Camera cam, out Vector2 at)
        {
            at = Vector2.zero; if (Vector3.Dot(way, cam.transform.forward) < 0.8f) return false;
            RaycastHit hit; float d = Physics.Raycast(from, way, out hit, 300f, Solid, QueryTriggerInteraction.Ignore) ? Mathf.Max(8f, hit.distance) : 300f;    // nearer than 8 m it would jump about
            var p = cam.WorldToViewportPoint(from + way * d); if (p.z <= 0f) return false;
            at = new Vector2((p.x - 0.5f) * 1080f * cam.aspect, (0.5f - p.y) * 1080f); return true;
        }

        // ---------------------------------------------------------------- drawing
        // c, s: screen pixels (or the settings preview's).
        internal static void Render(Vector2 c, float s, AimReticleStyle style, CrosshairKind k, float opening, float a)
        {
            if (style != AimReticleStyle.Modern) { Reticles.DrawFixed(c, s, style, a); return; }
            s *= Reticles.Size; int t = M.Thick(M.Line, s), edge = M.Thick(M.Edge, s), dot = M.Thick(M.Dot, s); if ((dot & 1) != (t & 1)) dot++;
            float half = (t & 1) * 0.5f; c = new Vector2(Mathf.Floor(c.x) + half, Mathf.Floor(c.y) + half);
            var tint = Reticles.FootTint; tint.a *= a; var dark = Theme.Shadow(0.6f * tint.a);
            M.Boxes(k, opening, s, boxes);
            foreach (var b in boxes) Fill(new Rect(c.x + b.X - edge, c.y + b.Y - edge, b.W + 2 * edge, b.H + 2 * edge), dark, 0f);
            float r = M.RingRadius(opening, s); bool ring = k == CrosshairKind.Shotgun;
            if (ring) Ring(c, r, t, edge, dark);
            Fill(new Rect(c.x - dot / 2f - edge, c.y - dot / 2f - edge, dot + 2 * edge, dot + 2 * edge), dark, dot / 2f + edge);
            foreach (var b in boxes) Fill(new Rect(c.x + b.X, c.y + b.Y, b.W, b.H), tint, 0f);
            if (ring) Ring(c, r, t, 0, tint);
            Fill(new Rect(c.x - dot / 2f, c.y - dot / 2f, dot, dot), tint, dot / 2f);
        }

        static void Fill(Rect r, Color col, float radius) { GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, col, 0f, radius); }

        // Four pieces of one ring, each seen through its own window.
        static void Ring(Vector2 c, float r, float t, float edge, Color col)
        {
            float outer = r + t / 2f + edge, side = Mathf.Round(r * M.RingSide) + edge, inner = Mathf.Floor(r * M.RingDepth - t / 2f - edge);
            float reach = Mathf.Ceil(outer) + 1f;
            Piece(new Rect(c.x - side, c.y - reach, 2 * side, reach - inner), c, outer, t + 2 * edge, col); Piece(new Rect(c.x - side, c.y + inner, 2 * side, reach - inner), c, outer, t + 2 * edge, col);
            Piece(new Rect(c.x - reach, c.y - side, reach - inner, 2 * side), c, outer, t + 2 * edge, col); Piece(new Rect(c.x + inner, c.y - side, reach - inner, 2 * side), c, outer, t + 2 * edge, col);
        }
        static void Piece(Rect window, Vector2 c, float outer, float width, Color col)
        {
            GUI.BeginClip(window);
            GUI.DrawTexture(new Rect(c.x - window.x - outer, c.y - window.y - outer, 2 * outer, 2 * outer), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, col, width, outer);
            GUI.EndClip();
        }

        // Settings preview: every weapon type in turn, opening as if you walked and fired.
        public static void DrawPreview(Rect r)
        {
            if (Reticles.FootStyle == AimReticleStyle.None) return;
            float t = Time.unscaledTime; var k = (CrosshairKind)((int)(t / 2.4f) % 6); float p = Mathf.Repeat(t, 2.4f) / 2.4f;
            float o = p < 0.35f ? 0f : p < 0.6f ? (p - 0.35f) / 0.25f : 1f - (p - 0.6f) / 0.4f;
            Render(r.center, 1f, Reticles.FootStyle, k, (k == CrosshairKind.Shotgun ? 30f : 0f) + 19f * o, 1f);
        }
    }
}
