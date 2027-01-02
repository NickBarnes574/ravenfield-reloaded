// Looking through a scope of our own guns (Nick, 30 Dec 2026). What it looks like: ScopeModel.cs (tested). This puts it on the
// screen, turns the zoom ring and takes over what made the game's way "skip for a second":
//   - The game blacks the screen out when a scope comes up (ScopeBlackout). Ours opens from the middle instead.
//   - It moves the camera's angle only with the physics steps, and starts from no zoom again whenever the zoom changes. Ours is set
//     every frame, and stays small until the eye is behind the scope, so the gun never fills the screen half zoomed in.
//   - Its picture hangs on the swaying gun. Ours is drawn on the screen, and shots go exactly where the middle points.
// Zoom: D-pad up and down (hold to keep turning), the mouse wheel, or the game's own scope keys. Other guns keep the game's way.
// Anything you hold can have one: make a ScopeView, Add it, keep Raised up to date. The game switches an object of the weapon on
// (configuration.scopeAimObject) when the eye is behind it and hides the rest; list that object in Objects.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using M = RavenfieldController.ScopeModel;

namespace RavenfieldController
{
    // Draws a ScopePicture around the middle of the screen. One unit = the lens.
    internal class ScopeGraphic : Graphic
    {
        ScopePicture picture;
        public static float Radius { get { return Screen.height * M.LensHeight / 2f; } }
        public void Set(ScopePicture p) { picture = p; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (picture == null) return; float r = Radius;
            foreach (var p in picture.Points) { Color c; c.r = p.R; c.g = p.G; c.b = p.B; c.a = p.A; vh.AddVert(new Vector3(p.X * r, p.Y * r, 0f), c, Vector2.zero); }
            var t = picture.Triangles; for (int i = 0; i < t.Count; i += 3) vh.AddTriangle(t[i], t[i + 1], t[i + 2]);
        }
    }

    internal sealed class ScopeView
    {
        public Weapon W;
        public ScopeZoom Zoom;
        public List<GameObject> Objects = new List<GameObject>();                      // one of them is on = the eye is behind it
        public float Raised;                                                           // how far it is up, 0 to 1: the owner sets it every frame
        public bool Open;                                                              // while none is on you look past or through the sight itself: the gun stays, the view only comes closer
        public float Apart;                                                            // two lenses, this far from the middle; 0 = one
        public ScopePicture[] Frame;                                                   // another window than round lenses: its dark edge and the eyepiece around it
        public Func<float, float, ScopePicture> Marks;                                 // the camera's angle, a pixel in lens radii
        public Action<bool> Changed;                                                   // the eye came behind it, or left
        public bool Seen { get { foreach (var o in Objects) if (o != null && o.activeInHierarchy) return true; return false; } }
    }

    internal static class Scopes
    {
        static readonly FieldInfo zoomFov = AccessTools.Field(typeof(PlayerFpParent), "zoomFov"), normalFov = AccessTools.Field(typeof(PlayerFpParent), "normalFov"), ratio = AccessTools.Field(typeof(PlayerFpParent), "fovRatio");
        static GameObject root; static ScopeGraphic marks, shadow, housing;
        static readonly Dictionary<Weapon, ScopeView> views = new Dictionary<Weapon, ScopeView>();
        static ScopeView view, drawn;
        static float open, drawnAt; static int drawnHeight;
        static Quaternion lastTurn; static Vector2 slip;
        static float held; static bool padHeld, wasTurning;

        // The eye is behind one of our scopes.
        public static bool Up { get; private set; }
        public static bool Behind(Weapon w) { return Up && w != null && (w == view.W || w.parentWeapon == view.W); }
        public static void Add(ScopeView v) { views[v.W] = v; }
        static ScopeView Of(Weapon w) { ScopeView v; return views.Count > 0 && w != null && (views.TryGetValue(w, out v) || w.parentWeapon != null && views.TryGetValue(w.parentWeapon, out v)) ? v : null; }
        public static bool Ours(Weapon w) { return Of(w) != null; }
        // The game hands the wheel to its weapon keys a frame after Unity reports it (measured), so a turn counts for two more frames.
        static int wheelAt = -10;
        static bool WheelTurned { get { return Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f || Time.frameCount - wheelAt <= 2; } }
        // The wheel turns the zoom right now, so it must not change the weapon.
        public static bool TakesWheel { get { return CanZoom && WheelTurned; } }
        public static bool CanZoom { get { return view != null && (Up || view.Open && view.Raised > 0.9f) && view.Zoom.Variable && !MenuNav.MenuMode && !Plugin.WheelOpen; } }

        static void Hide() { var was = view; bool wasUp = Up; Up = false; view = null; if (root != null && root.activeSelf) root.SetActive(false); if (wasUp && was.Changed != null) was.Changed(false); if (wasUp) Unzoom(); }

        // The gun went away while you looked through its scope (another weapon, a vehicle, death): the game would show one more frame zoomed in.
        static void Unzoom()
        {
            var me = LocalPlayer.controller; if (me == null || me.fpParent == null || me.fpCamera == null) return;
            ratio.SetValue(me.fpParent, 0f); me.fpCamera.fieldOfView = (float)normalFov.GetValue(me.fpParent);
        }

        // Every frame, after the animations and the owners (Plugin.LateUpdate).
        public static void Tick()
        {
            if (views.Count == 0) return;
            if (views.Keys.Any(w => w == null)) foreach (var w in views.Keys.Where(w => w == null).ToList()) views.Remove(w);
            var a = LocalPlayer.actor; var now = a != null && !a.dead && !a.IsSeated() ? Of(a.activeWeapon) : null;
            if (now == null) { Hide(); return; }
            bool up = now.Seen; float raised = now.Raised; var zoom = now.Zoom;
            var me = LocalPlayer.controller; var fp = me != null ? me.fpParent : null; var cam = me != null ? me.fpCamera : null;
            if (fp == null || cam == null) { Hide(); return; }
            up &= me.GetActiveCamera() == cam;
            if (view != now) Hide();
            bool came = up && !Up, left = !up && Up; view = now; Up = up;
            float normal = (float)normalFov.GetValue(fp);
            if (came) { open = 0f; slip = Vector2.zero; lastTurn = cam.transform.rotation; Build(); if (view.Changed != null) view.Changed(true); }
            if (left && view.Changed != null) view.Changed(false);
            if (root != null && root.activeSelf != up) root.SetActive(up);
            if (CanZoom) { float turn = Input.mouseScrollDelta.y; if (Mathf.Abs(turn) > 0.01f) { wheelAt = Time.frameCount; Step(turn > 0f ? 1 : -1); } }
            zoom.Tick(Time.deltaTime);
            if (!up)
            {
                if (now.Open)
                {
                    // Every frame and gently at both ends, where the game goes in the steps of its physics.
                    if (raised > 0f) { float near = Mathf.Min(GunKitModel.Fov(zoom.Least), normal * 0.95f), part = Mathf.SmoothStep(0f, 1f, raised); zoomFov.SetValue(fp, near); ratio.SetValue(fp, part); cam.fieldOfView = Mathf.Lerp(normal, near, part); }
                    return;
                }
                zoomFov.SetValue(fp, normal * M.Raised);
                if (raised > 0f) { float part = Mathf.SmoothStep(0f, 1f, raised); ratio.SetValue(fp, part); cam.fieldOfView = Mathf.Lerp(normal, normal * M.Raised, part); }
                return;
            }
            float fov = GunKitModel.Fov(zoom.At);
            zoomFov.SetValue(fp, fov); ratio.SetValue(fp, 1f); cam.fieldOfView = fov;      // the game's own values too: it judges by them how well distant soldiers are drawn

            if (drawnAt != fov || drawn != view || drawnHeight != Screen.height)
            {
                if (drawnHeight != Screen.height) { housing.SetVerticesDirty(); shadow.SetVerticesDirty(); }
                if (drawn == null || drawn.Apart != view.Apart || drawn.Frame != view.Frame) { shadow.Set(view.Frame != null ? view.Frame[0] : M.Shadow(view.Apart)); housing.Set(view.Frame != null ? view.Frame[1] : M.Housing(view.Apart)); }
                marks.Set(view.Marks(fov, 1f / ScopeGraphic.Radius)); drawnAt = fov; drawn = view; drawnHeight = Screen.height;
            }
            // The dark edge opens up, and slips a little when the view moves or kicks.
            open = Mathf.Min(1f, open + Time.deltaTime / M.Opens);
            var d = Quaternion.Inverse(lastTurn) * cam.transform.rotation; lastTurn = cam.transform.rotation;
            var move = new Vector2(Mathf.DeltaAngle(0f, d.eulerAngles.y), -Mathf.DeltaAngle(0f, d.eulerAngles.x)) / (fov * Mathf.Max(0.001f, Time.deltaTime));
            slip = Vector2.Lerp(slip, Vector2.ClampMagnitude(move * 0.05f, 0.09f), 1f - Mathf.Exp(-9f * Time.deltaTime));
            float wide = Mathf.Lerp(0.3f, 1f, 1f - (1f - open) * (1f - open));
            var t = shadow.rectTransform; t.localScale = new Vector3(wide, wide, 1f); t.anchoredPosition = slip * ScopeGraphic.Radius;
        }

        static void Build()
        {
            if (root != null) return;
            root = new GameObject("Reloaded scope view", typeof(RectTransform)); UnityEngine.Object.DontDestroyOnLoad(root);
            var c = root.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -50;      // under the HUD and every menu
            marks = Layer("Marks"); shadow = Layer("Shadow"); housing = Layer("Eyepiece");
            drawn = null;
        }
        static ScopeGraphic Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(root.transform, false);
            var g = go.AddComponent<ScopeGraphic>(); g.raycastTarget = false; g.rectTransform.sizeDelta = Vector2.zero; return g;
        }

        static void Step(int way) { if (view.Zoom.Step(way)) ControlHints.Used(Hint.ScopeZoom); }

        // D-pad up and down on foot. True = they belong to the scope now.
        public static bool Pad(Gamepad pad, float dt)
        {
            bool mine = CanZoom;
            if (!mine)
            {
                if (wasTurning) { if (pad.Held(Btn.DUp)) pad.Consume(Btn.DUp); if (pad.Held(Btn.DDown)) pad.Consume(Btn.DDown); }      // still pressed when you stop aiming: no fire mode, no binoculars
                wasTurning = padHeld = false; return false;
            }
            wasTurning = true;
            int way = pad.Held(Btn.DUp) ? 1 : pad.Held(Btn.DDown) ? -1 : 0;
            if (pad.Pressed(Btn.DUp) || pad.Pressed(Btn.DDown)) { Step(way); held = 0f; padHeld = true; }
            else if (way != 0 && padHeld) { held += dt; if (held > M.HoldAfter) view.Zoom.Turn(way, dt); }
            else padHeld = false;
            return true;
        }

        public static class Patches
        {
            [HarmonyPrefix, HarmonyPatch(typeof(FpsActorController), "ScopeBlackout")]
            static bool Blackout() { return LocalPlayer.actor == null || Of(LocalPlayer.actor.activeWeapon) == null; }

            // The mouse wheel turns the zoom ring instead of taking another weapon.
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), "NextWeapon")]
            static bool Next(Actor __instance) { return Takes(__instance); }
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), "PreviousWeapon")]
            static bool Previous(Actor __instance) { return Takes(__instance); }
            static bool Takes(Actor a) { return a.aiControlled || !TakesWheel && !VehicleSights.TakesWheel; }

            // The game's own keys for the next and previous scope setting.
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "NextSightMode")]
            static bool More(Weapon __instance, ref bool __result) { return Key(__instance, 1, ref __result); }
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "PreviousSightMode")]
            static bool Less(Weapon __instance, ref bool __result) { return Key(__instance, -1, ref __result); }
            static bool Key(Weapon w, int way, ref bool result)
            {
                if (Of(w) == null) return true;
                if (Behind(w) && CanZoom && !WheelTurned) Step(way);
                result = false; return false;                      // nothing for the game to change
            }

            // The game shoots along the swaying gun. Behind a scope the shot goes where the middle of the picture points.
            [HarmonyPrefix, HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Straight(Weapon __instance, ref Vector3 direction, ref bool useMuzzleDirection)
            {
                if (!Behind(__instance)) return;
                direction = LocalPlayer.controller.fpCamera.transform.forward; useMuzzleDirection = false;
            }
        }
    }
}
