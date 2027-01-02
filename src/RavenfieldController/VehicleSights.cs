// First person in vehicles (Nick, 2 Jan 2027: "I want to redo the first person views to match the reloaded style"). Reads the seat you are in
// and shows one of three things instead of the game's own displays:
//   - at the gun of a closed turret, and as a helicopter's gunner: its sight, every vehicle its own (SightStyle). While you aim it zooms in;
//     D-pad up and down or the mouse wheel change the step, as with the scopes.
//   - at the controls of a helicopter: what the real one shows its pilot (PilotLooks.cs); the game's own ones have horizon, nose, flight path, speed and height over the view.
//     In the Huey, while you aim, the sight comes down from the roof (OwnHelis) and you look through it. The zoom itself is SeatZoom.cs.
//   - at an open gun: the crosshair you have on foot, until you look over the real sights.
// Third person is TurretSight.cs. Looks: VehicleSightModel.cs and VehicleSightScreen.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.VehicleSightModel;

namespace RavenfieldController
{
    internal static class VehicleSights
    {
        enum View { None, Gunner, Pilot, Open }
        static ConfigEntry<bool> on; static ConfigEntry<float> tube;
        static readonly FieldInfo aimField = AccessTools.Field(typeof(MountedWeapon), "aim"), baseFov = AccessTools.Field(typeof(MountedWeapon), "baseFov");
        static View view; static Seat seat; static Camera cam; static MountedWeapon gun; static SightStyle style; static bool failed;
        static readonly Dictionary<string, int> chosen = new Dictionary<string, int>();      // the step of each kind of vehicle, kept for the whole game
        static readonly List<Renderer> hidden = new List<Renderer>(); static readonly List<Canvas> blank = new List<Canvas>(); static Seat hiddenFor;
        static readonly GunnerFacts g = new GunnerFacts(); static readonly PilotFacts p = new PilotFacts(); static readonly object heat = new object();
        static ScopeZoom zoom; static float raised, normal, range, nextRange; static int wheelAt = -10; static bool wasTurning; static Vector3 hitAt;
        static Vector2 nose; static bool noseShown; static string told; static Seat bad, drawnSeat; static Camera badEye, drawnBy; static int drawn; static Matrix4x4 picture;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Reticles", "VehicleSights", true, "First person in vehicles: gunner sights, helicopter displays and the crosshair at open guns in the Reloaded style. Off = the game's own.");
            tube = c.Bind("Reticles", "SightScreenLook", 1f, new ConfigDescription("How strong the old screen look of the M1 Abrams' sight is: fine lines, a green tint and a slight curve. 0 = off.", new AcceptableValueRange<float>(0f, 1.5f)));
        }

        static View Which(out Seat s, out Camera c, out MountedWeapon w)
        {
            s = null; c = null; w = null; var a = LocalPlayer.actor; var me = LocalPlayer.controller; if (a == null || a.dead || !a.IsSeated()) { bad = drawnSeat = null; }      // looked at anew with every sitting down
            if (failed || on == null || !on.Value || a == null || a.dead || me == null || !a.IsSeated() || a.seat == null || a.seat.vehicle == null || GameManager.gameOver || GameManager.IsSpectating() || Pda.Showing || SquadMortar.Showing || So05Drones.Piloting || So05Drones.FeedShowing) return View.None;
            s = a.seat; c = me.GetActiveCamera(); if (!ReferenceEquals(bad, null)) { if (s == bad) { if (c != null && c == badEye) me.CancelOverrideCamera(); return View.None; } bad = null; } w = s.activeWeapon; if (c == null || c == s.thirdPersonCamera || s.vehicle is Airplane) return View.None;
            if (s.vehicle is Helicopter && s.IsDriverSeat()) return c == s.camera ? View.Pilot : View.None;
            if (w == null || !SeatCaps.IsWeapon(w) || !(w is MountedStabilizedTurret || w is MountedTurret || w is TankTurret) || c != w.aimCamera && c != w.overrideCamera && c != s.camera) return View.None;
            bool mounted = Mounts.SpecOf(w) != null && !Remote(s), looks = c == w.aimCamera || c == w.overrideCamera;
            if (!mounted && looks && (s.enclosed || ScreenHud(s) || InOpenTurret(s))) return View.Gunner;
            return s.enclosed && OwnNose.On(s) == null ? View.None : View.Open;      // a gunner under glass with a gun at the nose looks out past it: his crosshair, as at an open gun
        }
        // One of our mounted guns, but on the roof over a gunner who sits inside (Stryker): a sight, not an open gun.
        static bool Remote(Seat s) { if (!s.enclosed) return false; var own = s.vehicle.GetComponent<OwnParts>(); var spec = own != null ? VehicleSpec.Of(own.Id) : null; return spec != null && spec.Below; }
        static bool InOpenTurret(Seat s) { var spec = OwnVehicles.SpecOf(s.vehicle); return spec != null && spec.OpenTurret && s.IsDriverSeat(); }
        static bool ScreenHud(Seat s) { if (s.hud == null) return false; foreach (var q in s.hud.GetComponentsInChildren<Canvas>(true)) if (q.renderMode != RenderMode.WorldSpace) return true; return false; }

        // Every frame after the game's cameras and Extras (Plugin.LateUpdate).
        public static void Tick()
        {
            if (on == null || failed) return;
            try { Step(); } catch (Exception e) { failed = true; Plugin.Log.LogError("[Sights] switched off: " + e); Leave(); }
        }

        static void Leave()
        {
            VehicleSightScreen.Hide(); HeatView.Set(heat, null); if (cam != null) TubePicture.Set(cam, 0f); Unhide(); view = View.None; seat = null; cam = null; gun = null; raised = 0f; noseShown = false;
        }

        static void Step()
        {
            Seat s; Camera c; MountedWeapon w; var v = Which(out s, out c, out w);
            if (v != view || s != seat || c != cam || w != gun) { if (view != View.None) Leave(); if (v == View.None) return; view = v; seat = s; cam = c; gun = w; Enter(); }
            if (v == View.None) return;
            if (v == View.Gunner && !Checked()) return;
            if (v != View.Open) Cover();
            if (v == View.Gunner) GunnerStep(); else if (v == View.Pilot) PilotStep();
        }

        static void Enter()
        {
            nextRange = 0f; raised = 0f; g.Lead = Vector2.zero;
            if (view == View.Gunner)
            {
                var own = seat.vehicle.GetComponent<OwnParts>(); style = SightStyle.Of(own != null ? own.Id : null); normal = (float)baseFov.GetValue(gun); if (normal < 1f) normal = 60f; int i = Chosen; zoom = new ScopeZoom(new[] { style.Zoom(i) });
            }
            string t = view + " " + seat.vehicle.name + " " + (gun != null ? gun.name : "no gun") + (view == View.Gunner ? " -> " + style.Id : ""); if (t != told) { told = t; Plugin.Log.LogInfo("[Sights] " + t); }
        }
        // Once for everybody who sits down at a sight: can this camera draw at all? One without a picture crashes the game within seconds (BTR-80, 2 Jan 2027). Looked at before its first frame, and again with what it really drew with.
        // If not, the seat's view is the game's own first person camera until he leaves it.
        static bool Checked()
        {
            if (drawnSeat != seat || drawnBy != cam)
            {
                drawnSeat = seat; drawnBy = cam; drawn = 0; Camera.onPreRender -= Drawn; Camera.onPreRender += Drawn;
                foreach (var x in cam.GetComponents<PlayerRecoilCamera>()) if (x.activePlayerSeat != null && x.activePlayerSeat != seat) { x.enabled = false; Plugin.Log.LogWarning("[Sights] the camera of " + seat.vehicle.name + " listens to another seat (" + x.activePlayerSeat.name + "): its recoil is off"); }
                cam.ResetProjectionMatrix(); return Usable("sits down", cam.projectionMatrix);
            }
            if (drawn == 2) { drawn = 3; Camera.onPreRender -= Drawn; return Usable("draws", picture); }
            return true;
        }
        static void Drawn(Camera c) { if (c == drawnBy && drawn < 2) { picture = c.projectionMatrix; drawn++; } }
        static bool Usable(string when, Matrix4x4 m)
        {
            var t = cam.transform; var p = t.position; var f = t.forward; var z = t.lossyScale; string wrong = M.Unusable(p.x, p.y, p.z, f.x, f.y, f.z, z.x, z.y, z.z, cam.fieldOfView, cam.nearClipPlane, cam.farClipPlane, m.m00, m.m11, m.m22, m.m23, m.m32);
            string line = "[Sights] camera " + when + ": " + seat.vehicle.name + ", " + cam.name + " at " + p.ToString("0.00") + " looks " + f.ToString("0.00") + " scale " + z.ToString("0.00") + " angle " + cam.fieldOfView.ToString("0.0") + " planes " + cam.nearClipPlane.ToString("0.00") + " to " + cam.farClipPlane.ToString("0") + " picture " + m.m00.ToString("0.00") + " " + m.m11.ToString("0.00") + " " + m.m22.ToString("0.00") + " " + m.m23.ToString("0.00") + " " + m.m32.ToString("0.00");
            if (wrong == null) { Plugin.Log.LogInfo(line + " -> good"); return true; }
            Plugin.Log.LogError(line + " -> " + wrong + ", so the game's own view"); var s = seat; var eye = cam; Leave(); bad = s; badEye = eye; drawnSeat = null; drawnBy = null; Camera.onPreRender -= Drawn; LocalPlayer.controller.CancelOverrideCamera(); return false;
        }
        static int Chosen { get { int i; return chosen.TryGetValue(style.Id, out i) ? Mathf.Clamp(i, 0, style.Choices - 1) : 0; } set { chosen[style.Id] = Mathf.Clamp(value, 0, style.Choices - 1); } }

        // ---- the game's own displays of this seat. They stay switched on, because the sounds of a lock hang on them; only nothing of them is drawn.
        static void Cover()
        {
            if (seat.hud == null) return;
            if (hiddenFor != seat)
            {
                Unhide(); hiddenFor = seat;
                foreach (var r in seat.hud.GetComponentsInChildren<Renderer>(true)) if (r.enabled && !Laser(r.transform)) hidden.Add(r);
                foreach (var q in seat.hud.GetComponentsInChildren<Canvas>(true)) if (!Laser(q.transform)) blank.Add(q);
            }
            foreach (var r in hidden) if (r != null && r.enabled) r.enabled = false; foreach (var q in blank) if (q != null && q.enabled) q.enabled = false;      // the game switches them on again when the camera changes
        }
        static bool Laser(Transform t) { for (; t != null && t != seat.hud.transform; t = t.parent) if (t.name == "Laser Target") return true; return false; }
        static void Unhide()
        {
            foreach (var r in hidden) if (r != null) r.enabled = true;
            bool shown = true; var me = LocalPlayer.controller; if (me != null) shown = me.cameraRenderOptions.renderHUD; foreach (var q in blank) if (q != null) q.enabled = shown;
            hidden.Clear(); blank.Clear(); hiddenFor = null;
        }

        // ---- the gunner
        static bool Aiming { get { return !MenuNav.MenuMode && LocalPlayer.actor != null && LocalPlayer.actor.IsAiming(); } }
        public static bool CanZoom { get { return view == View.Gunner && style.Choices > 1 && raised > 0.5f && !MenuNav.MenuMode && !Plugin.WheelOpen; } }
        public static bool TakesWheel { get { return CanZoom && (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f || Time.frameCount - wheelAt <= 2); } }
        static void Turn(int way) { int was = Chosen; Chosen = was + way; if (Chosen != was) ControlHints.Used(Hint.ScopeZoom); }
        // D-pad up and down while you aim, one step a press. They do nothing else then, and nothing until they are let go.
        public static bool Pad(Gamepad pad)
        {
            if (!CanZoom) { if (wasTurning) { if (pad.Held(Btn.DUp)) pad.Consume(Btn.DUp); if (pad.Held(Btn.DDown)) pad.Consume(Btn.DDown); } wasTurning = false; return false; }
            wasTurning = true; if (pad.Pressed(Btn.DUp)) Turn(1); else if (pad.Pressed(Btn.DDown)) Turn(-1); return true;
        }

        // The angle of the camera, from where the game has it to the step you chose: even steps of zoom, not of degrees.
        static float Angle() { float t = Mathf.SmoothStep(0f, 1f, raised); return normal * Mathf.Pow(GunKitModel.Fov(zoom.At) / normal, t); }

        static void GunnerStep()
        {
            bool aim = Aiming; if ((float)aimField.GetValue(gun) <= 0f && raised <= 0f) normal = cam.fieldOfView;
            if (CanZoom) { float turn = Input.mouseScrollDelta.y; if (Mathf.Abs(turn) > 0.01f) { wheelAt = Time.frameCount; Turn(turn > 0f ? 1 : -1); } }
            int i = Chosen; if (zoom.To != style.Zoom(i)) { float at = zoom.At; zoom = new ScopeZoom(new[] { at, style.Zoom(i) }); zoom.Step(style.Zoom(i) > at ? 1 : -1); if (zoom.To != style.Zoom(i)) zoom = new ScopeZoom(new[] { style.Zoom(i) }); }
            zoom.Tick(Time.deltaTime); raised = Mathf.MoveTowards(raised, aim ? 1f : 0f, Time.deltaTime / 0.18f); if (raised > 0f) cam.fieldOfView = Angle();
            HeatView.Set(heat, raised > 0.5f && style.IsHeat(i) ? cam : null, true); TubePicture.Set(cam, style.Tube ? tube.Value : 0f);

            var v = seat.vehicle; Weapon w = gun.GetActiveSubWeapon() ?? gun; var kind = Reticles.KindOf(gun, v); var facts = Reticles.FactsOf(gun); var muzzle = gun.CurrentMuzzle() ?? gun.transform;
            g.Style = style; g.Raised = raised; g.Fov = cam.fieldOfView; g.Speed = facts != null && facts.Speed > 1f ? facts.Speed : 400f; g.Gravity = facts != null ? facts.Gravity : 1f; g.Straight = kind == VehicleWeaponKind.Rocket || kind == VehicleWeaponKind.Missile || g.Gravity <= 0f;
            g.Loaded = Reticles.ReadyFraction(gun); float cool = w.configuration.cooldown; bool big = cool >= M.BigGun && kind != VehicleWeaponKind.Missile; g.Since = big ? Reticles.SinceShot(w) : 99f; g.Screen = tube.Value; g.Lit = raised > 0.5f ? i + 1 : 0;
            if (Time.time >= nextRange) { nextRange = Time.time + 0.1f; Extras.HitPoint(v, new Ray(muzzle.position, muzzle.forward), 400f, out range); if (range >= 2000f) range = 0f; if (style.Open) { var own = v.GetComponent<OwnTank>(); range = own != null ? own.Ranged(muzzle.position, muzzle.forward, out flies) : 0f; } }
            g.Range = range; if (style.Open) Leads();
            g.Land = null; if (!g.Straight && range > 60f) { float u = ScopeGraphic.Radius; var at = cam.WorldToScreenPoint(muzzle.position + muzzle.forward * range + Vector3.down * (M.Drop(range, g.Speed, g.Gravity) * 0.001f * range)); if (at.z > 0f) g.Land = new[] { (at.x - Screen.width / 2f) / u, (at.y - Screen.height / 2f) / u }; }
            // The barrel may not point exactly where the camera looks: the marks go with the barrel.
            var d = cam.transform.InverseTransformDirection(muzzle.forward); float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * ScopeModel.LensHeight; g.Off = d.z > 0.1f ? new Vector2(d.x / d.z, d.y / d.z) / half : Vector2.zero; if (g.Off.magnitude < 0.004f || g.Off.magnitude > 0.55f) g.Off = Vector2.zero;
            g.Hud = Hud.VehicleHudShown; g.Plates = !g.Hud; if (g.Plates) { bool loading = g.Loaded < 0.999f; g.Gun = Reticles.NameOf(w, gun); g.State = M.State(loading, big, w.configuration.ammo > 0 ? w.ammo : -1); }
            g.Hull = !(v is Helicopter); g.Turret = Vector3.SignedAngle(Vector3.ProjectOnPlane(v.transform.forward, v.transform.up), Vector3.ProjectOnPlane(muzzle.forward, v.transform.up), v.transform.up);
            if (MenuNav.MenuMode) VehicleSightScreen.Hide(); else VehicleSightScreen.Gunner(g);
        }

        // Where the mark of a sight that leads by itself stands beside the barrels, from how the aircraft really moves: from how fast the gun turns, as the real one has it, the mark would run away from whoever follows it. Without an aircraft it stays on the barrels.
        static Vector3 flies;
        static void Leads()
        {
            float x = 0f, y = 0f; if (g.Range > 0f) { var t = cam.transform; float k = 1000f / g.Range; LeadSight.Mark(Vector3.Dot(flies, t.right) * k, Vector3.Dot(flies, t.up) * k, g.Range, g.Speed, g.Gravity, out x, out y); }
            g.Lead = Vector2.Lerp(g.Lead, new Vector2(x, y), 1f - Mathf.Exp(-Time.deltaTime / LeadSight.Settles));
        }

        // The game turns its turrets by the camera's angle right after it has set it, so it must already be ours.
        static void Aimed(MountedWeapon w) { if (view == View.Gunner && w == gun && cam != null && raised > 0f) cam.fieldOfView = Angle(); }
        static void Slower(MountedWeapon w, ref Vector2 input) { if (view == View.Gunner && w == gun && cam != null && raised > 0f && normal > 1f) input *= cam.fieldOfView / normal; }

        // ---- the pilot
        static float[] Place(Vector3 way)
        {
            var q = cam.transform.InverseTransformDirection(way); if (q.z < 0.05f) return null; float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * ScopeModel.LensHeight; return new[] { q.x / q.z / half, q.y / q.z / half };
        }
        static float heading;
        static float[] Ladder(float right, float up) { return Place(Quaternion.Euler(-up, heading + right, 0f) * Vector3.forward); }
        static readonly Func<float, float, float[]> ladder = Ladder;

        // How far the pilot's sight is down, 0 to 1: the modeled piece follows it.
        public static float PilotAim { get { return view == View.Pilot && !failed && seat != null && SeatZoom.On(cam) && SeatZoom.HasSight(seat) ? M.Down(SeatZoom.Raised) : 0f; } }
        // Guns and pods on both sides fire in turns: the aim is the middle between them, or the mark would jump from side to side.
        static Ray Aim(MountedWeapon w)
        {
            var all = w.configuration.muzzles; var one = w.CurrentMuzzle() ?? w.transform; if (all == null || all.Length < 2) return new Ray(one.position, one.forward); Vector3 at = Vector3.zero, way = Vector3.zero; int n = 0;
            foreach (var m in all) if (m != null) { at += m.position; way += m.forward; n++; } return n == 0 ? new Ray(one.position, one.forward) : new Ray(at / n, way.normalized);
        }
        // Where the pilot's weapon hits. Something right in front of the nose would pull the mark down onto the panel, so it never goes nearer than this.
        const float Nearest = 70f;
        static Vector3 PilotHit(out float near) { var r = Aim(gun); var at = Extras.HitPoint(seat.vehicle, r, 800f, out near); return near < Nearest ? r.origin + r.direction * Nearest : at; }
        static Vector2 Units(Vector3 screen) { return new Vector2(screen.x - Screen.width / 2f, screen.y - Screen.height / 2f) / ScopeGraphic.Radius; }
        static void LookStep()
        {
            var spec = SeatZoom.Spec(seat); var h = spec != null ? spec.Heli : null; p.Look = PilotLooks.Of(spec != null ? spec.Id : null); p.Ink = PilotLooks.Ink(spec != null ? spec.Id : null); p.Sighted = PilotAim > 0.5f; p.Lit = 0f; p.Mil = ScopeModel.Mil(cam.fieldOfView); p.AimShown = false; p.Glass = null;
            if (PilotLooks.OnGlass(p.Look) && h.HudGlass != null)
            {
                // The corners of the glass where the eye sees them. One of them behind it: he looks elsewhere.
                var edge = new float[h.HudGlass.Length][]; for (int i = 0; i < edge.Length; i++) { var q = cam.WorldToScreenPoint(Inside(spec, h.HudGlass[i])); if (q.z <= 0.05f) { edge = null; break; } var e = Units(q); edge[i] = new[] { e.x, e.y }; } p.Glass = edge;
            }
            if (gun == null || !SeatCaps.IsWeapon(gun)) return;
            float near; var hit = cam.WorldToScreenPoint(PilotHit(out near)); if (hit.z <= 0f) return; p.AimShown = true; p.Aim = Units(hit); p.Range = near >= 2000f ? 0f : near; p.Loaded = Reticles.ReadyFraction(gun); var kind = Reticles.KindOf(gun, seat.vehicle); p.Rocket = kind == VehicleWeaponKind.Rocket || kind == VehicleWeaponKind.Missile;
            var tint = Reticles.FootTint; p.Tint = new[] { tint.r, tint.g, tint.b }; p.Size = Reticles.Size;
            p.LensR = 0f; if (!p.Sighted) return; var glass = cam.WorldToScreenPoint(Inside(spec, h.SightGlass)); if (glass.z <= 0f) return; float r = h.SightR / glass.z / (Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * ScopeModel.LensHeight);
            p.Lens = Units(glass); p.LensR = r; p.Lit = M.InGlass((p.Aim - Units(glass)).magnitude, r, M.SightRing * p.Mil) * Mathf.Clamp01((PilotAim - 0.9f) / 0.1f);      // not before the glass is there
        }
        static Vector3 Inside(VehicleSpec s, P3 at) { return seat.vehicle.transform.TransformPoint(new Vector3(at.X, at.Y - s.Under, at.Z)); }

        static void PilotStep()
        {
            LookStep();
            var v = (Helicopter)seat.vehicle; var t = v.transform; var f = t.forward; var vel = v.rigidbody != null ? v.rigidbody.velocity : Vector3.zero; if (new Vector2(f.x, f.z).sqrMagnitude > 0.01f) heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            p.Pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg; p.At = ladder; p.Climb = vel.y; p.Heading = heading; p.Speed = vel.magnitude * 3.6f; p.Height = Mathf.Max(0f, v.altitude);
            var n = Place(f); noseShown = p.NoseShown = n != null; if (n != null) p.Nose = nose = new Vector2(n[0], n[1]);
            var flown = Place(vel.sqrMagnitude > 0.04f ? vel.normalized : f); p.PathShown = flown != null; if (flown != null) { float x = flown[0], y = flown[1]; M.Keep(ref x, ref y); p.Path = new Vector2(x, y); }
            var level = Quaternion.Euler(0f, -heading, 0f) * vel; p.Right = level.x; p.Ahead = level.z; p.Slow = new Vector2(level.x, level.z).magnitude < M.SlowBelow && v.IsAirborne();
            p.FlaresReady = v.hasCountermeasures && v.CountermeasuresAreReady(); p.Flares = !v.hasCountermeasures ? null : p.FlaresReady ? "FLARES READY" : "FLARES LOADING"; p.Ammo = null;
            if (gun != null && SeatCaps.IsWeapon(gun)) { var w = gun.GetActiveSubWeapon() ?? gun; var kind = Reticles.KindOf(gun, v); p.Ammo = M.AmmoWord(kind) + (w.reloading ? " LOADING" : w.configuration.ammo > 0 ? " " + w.ammo : ""); }
            if (p.Look != PilotLook.Full && Hud.VehicleHudShown) p.Flares = p.Ammo = null;      // the HUD says it already
            if (MenuNav.MenuMode) VehicleSightScreen.Hide(); else VehicleSightScreen.Pilot(p);
        }

        // The bottom strip of the HUD with the same numbers isn't needed then.
        public static bool ShowsFlight { get { return view == View.Pilot && !failed; } }

        // ---- what is drawn with the reticles (Plugin.OnGUI): the same marks as in third person
        public static void DrawGui()
        {
            if (view == View.None || failed || cam == null || seat == null || Event.current.type != EventType.Repaint) return;
            try
            {
                float s = Screen.height / 1080f; var mid = new Vector2(Screen.width / 2f, Screen.height / 2f);
                if (view == View.Gunner) { Reticles.DrawLock(cam, gun); return; }
                bool armed = gun != null && SeatCaps.IsWeapon(gun); Vector2 hit = Vector2.zero; bool seen = false; var kind = armed ? Reticles.KindOf(gun, seat.vehicle) : VehicleWeaponKind.Gun;
                if (armed)
                {
                    var muzzle = gun.CurrentMuzzle() ?? gun.transform; float near; var at = view == View.Pilot ? PilotHit(out near) : Extras.HitPoint(seat.vehicle, new Ray(muzzle.position, muzzle.forward), 400f, out near); Vector3 bomb; if (kind == VehicleWeaponKind.Bomb && BombSight.Impact(seat, out bomb)) at = bomb;
                    var q = cam.WorldToScreenPoint(at); seen = q.z > 0f; hit = new Vector2(q.x, Screen.height - q.y); Reticles.DrawLock(cam, gun);
                }
                if (view == View.Pilot)
                {
                    if (p.Look != PilotLook.Full) return;      // the display draws its own. One mark at a time: the nose's only where no weapon has one (two dots a degree apart, Nick's recordings of 0.85.20.579)
                    if (noseShown && !seen) TurretSight.DrawAim(mid + new Vector2(nose.x, -nose.y) * ScopeGraphic.Radius, s * 1.3f, 0f);
                    if (seen) TurretSight.DrawMark(hit, s * 1.3f, Reticles.ReadyFraction(gun), kind); return;
                }
                // At an open gun: not for the ones with a sight of their own to look through.
                if (!seen || kind == VehicleWeaponKind.Missile && OwnNose.On(seat) == null || Reticles.FootStyle == AimReticleStyle.None) return; float a = Reticles.FootWhenAiming ? 1f : 1f - Mathf.Clamp01((float)aimField.GetValue(gun) * 2f); if (a <= 0f) return;
                float since = Reticles.SinceShot(gun.GetActiveSubWeapon() ?? gun); Crosshair.Render(hit, s, Reticles.FootStyle, kind == VehicleWeaponKind.Rocket ? CrosshairKind.Launcher : CrosshairKind.MachineGun, 2f + 5f * Mathf.Clamp01(1f - since / 0.25f), a);
            }
            catch (Exception e) { failed = true; Plugin.Log.LogError("[Sights] switched off: " + e); Leave(); }
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(MountedWeapon), "Update")]
            static void Zoomed(MountedWeapon __instance) { Aimed(__instance); }
            // These two turn as fast zoomed in as not.
            [HarmonyPostfix, HarmonyPatch(typeof(TankTurret), "GetInput")]
            static void Tank(TankTurret __instance, ref Vector2 __result) { Slower(__instance, ref __result); }
            [HarmonyPostfix, HarmonyPatch(typeof(MountedTurret), "GetInput")]
            static void Mounted(MountedTurret __instance, ref Vector2 __result) { Slower(__instance, ref __result); }
        }
    }
}
