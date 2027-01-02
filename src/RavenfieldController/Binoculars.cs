// Our own binoculars in the hands and before the eyes, in place of the game's squad leader kit (its radio stays out of sight).
// What they look like: assets/weapons/binoculars.bin; the marks, the display and the poses: BinocularModel.cs (tested); the view and
// the zoom: Scopes.cs. Everything the binoculars did stays where it is: tagging and the slot (ExtraSlots), call-ins (So02Rewards),
// the strike's laser (FireSupport).
//   - The game's kit stays underneath as the thing you hold, so taking it, dropping it and the rest of the game work as before.
//   - Its animations hold the binoculars in one hand. Ours are held in both: the binoculars go where the pose says, our gloved hands are
//     closed around them, and the game's arms reach there from the shoulders (two bones, elbows out and down). After the game's animations.
//   - Like our guns: only in single player, off with Game.CustomGuns, and changed on copies, never on the prefab.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.BinocularModel;

namespace RavenfieldController
{
    internal static class Binoculars
    {
        public const string Name = "BINOCULARS";
        const string Prefab = "Strategy Kit", Body = "Binocs", Radio = "Radio", View = "Binocs Scope";
        static readonly Quaternion MeshTurn = Quaternion.Euler(-90f, 0f, 0f);       // the game's model lies on its back

        // The arms are the game's own, up to the wrist; the hands are our gloves, part of the model (docs/weapons/source/gloves.py): with the
        // game's hands, two lumps lay on the tubes. The right wrist, on the binoculars; which way the elbow points; the bones at rest,
        // from the game's rig (docs/weapons/source/pose.py). The left ones are mirrored.
        static readonly Vector3 WristAt = new Vector3(0.092f, -0.074f, -0.058f), Elbow = new Vector3(0.55f, -1f, -0.25f);
        static readonly Quaternion[] Rest = { new Quaternion(-0.2304f, 0.0889f, 0.7730f, 0.5845f), new Quaternion(-0.7093f, 0.4244f, 0.3502f, 0.4406f), new Quaternion(-0.6592f, 0.4588f, 0.3038f, 0.5125f) };       // upper arm, forearm, wrist

        internal class Arm { public bool Left, Push, Pushed; public Transform Upper, Fore, Wrist, Hand, View; public float A, B; public Vector3 From, PushedTo, HandAt, HandWas; public Quaternion HandTurn, HandTurnWas, UpperWas, ForeWas; public bool Brought; }      // Push: its shoulder may come forward for a hand that is far out (GunKit.Bring), From: where it was, PushedTo: where it went. HandAt, HandTurn: how Bring left the hand; ...Was: how the animation had the arm
        class Pair { public Weapon W; public Transform Glasses, Outside; public Arm[] Arms; public ScopeView View; public ScopeZoom Zoom; public float Aim, Taken, Run; }

        static readonly List<Pair> pairs = new List<Pair>();
        static ScopeZoom zoom;                                       // stays where you left it
        static Mesh mesh; static readonly Mesh[] gloves = new Mesh[2]; static Material paint; static Sprite picture; static bool failed;
        static GameObject display; static ScopeGraphic digits; static float nextReading, shownRange = float.NaN, shownZoom;

        static bool On { get { return GunKit.On && !failed; } }
        public static bool Is(Entry e) { return On && e != null && e.prefab != null && e.prefab.name == Prefab && (e.sourceMod == null || e.sourceMod.isOfficialContent); }
        public static bool Called(string name)
        {
            if (!On || WeaponManager.instance == null || string.IsNullOrEmpty(name)) return false;
            foreach (var e in WeaponManager.instance.allWeapons) if (e != null && e.name == name) return Is(e);
            return false;
        }
        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource("art.binoculars.png"); if (t != null) picture = Kit.Sprite(t); } return picture; } }

        // Our model in place of the game's, on anything made from the kit: yours, your outside copy, a soldier's, the one on the stage.
        public static void Reskin(Transform root)
        {
            if (mesh == null) mesh = GunKit.Loose("binoculars", "binoculars", Lying);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.name == Radio) { f.sharedMesh = null; continue; }
                if (f.name != Body) continue;
                f.sharedMesh = mesh; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { Paint };
            }
        }

        static Vector3 Lying(Vector3 v) { return new Vector3(v.x, -v.z, v.y); }
        // The paint of our guns, a little deeper: held this flat under the game's sun, olive and leather come out pale.
        static Material Paint { get { if (paint == null) { paint = new Material(GunKit.PlainPaint) { name = "Reloaded binoculars" }; float k = 0.80f; paint.color = new Color { r = k, g = k, b = k, a = 1f }; } return paint; } }

        static void Gloves(Pair p)
        {
            for (int i = 0; i < 2; i++)
            {
                string piece = i == 0 ? "glove_r" : "glove_l"; if (gloves[i] == null) gloves[i] = GunKit.Loose("binoculars", piece, Lying);
                var go = new GameObject("Reloaded " + piece) { layer = p.Glasses.gameObject.layer }; go.transform.SetParent(p.Glasses, false);
                go.AddComponent<MeshFilter>().sharedMesh = gloves[i]; go.AddComponent<MeshRenderer>().sharedMaterial = Paint;
            }
            p.W.FindRenderers(false);                                         // so hiding, showing and the view know them
        }

        internal static Transform Deep(Transform t, string name) { return t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name); }

        static readonly FieldInfo altSights = AccessTools.Field(typeof(Weapon), "hasAlternateSightModes");
        static void Dress(Weapon w, Actor a)
        {
            Reskin(w.transform); w.displayName = "Binoculars"; w.uiSprite = Picture;
            Renderer[] copy;
            if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform);
            if (a.aiControlled) return;
            var outside = a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy) ? copy.FirstOrDefault(r => r != null && r.name == Body) : null;
            var p = new Pair { Outside = outside != null ? outside.transform : null, W = w, Glasses = Deep(w.transform, Body), Zoom = zoom ?? (zoom = new ScopeZoom(M.Zoom)) };
            var arms = new[] { Find(w.transform, false), Find(w.transform, true) };
            if (p.Glasses != null && arms.All(x => x != null)) { p.Arms = arms; Gloves(p); } else Plugin.Log.LogWarning("[Binoculars] these hands are not the game's: its own pose stays");

            // The game switches this object on when they are at your eyes. Its own black picture and numbers stay off.
            var c = w.configuration; var seen = c.scopeAimObject; if (seen == null) throw new Exception("no view on " + w.name);
            foreach (var f in seen.GetComponentsInChildren<MeshFilter>(true)) f.sharedMesh = null;
            foreach (var x in seen.GetComponentsInChildren<Canvas>(true)) x.enabled = false;
            c.sightModes = new Weapon.SightMode[1]; altSights.SetValue(w, true); Zoomed(p);
            p.View = new ScopeView { W = w, Zoom = p.Zoom, Apart = M.Apart, Marks = M.Marks, Changed = Show }; p.View.Objects.Add(seen); Scopes.Add(p.View);
            pairs.Add(p);
            Plugin.Log.LogInfo("[Binoculars] ours, " + mesh.triangles.Length / 3 + " triangles, " + (p.Arms != null ? "both hands" : "the game's hands"));
        }

        static void Zoomed(Pair p) { p.W.configuration.sightModes[0] = new Weapon.SightMode { overrideFov = true, fov = GunKitModel.Fov(p.Zoom.At), name = GunKitModel.ZoomText(new[] { p.Zoom.To }) }; }

        // ================================================================ the hands
        internal static Arm Find(Transform root, bool left)
        {
            string s = left ? "L" : "R"; var a = new Arm { Left = left, Upper = Deep(root, "Arm." + s), Fore = Deep(root, "Arm." + s + ".001"), Wrist = Deep(root, "Wrist." + s), Hand = Deep(root, "Hand." + s) };
            if (a.Upper == null || a.Fore == null || a.Wrist == null || a.Hand == null) return null;
            a.A = Vector3.Distance(a.Upper.position, a.Fore.position); a.B = Vector3.Distance(a.Fore.position, a.Wrist.position) + Vector3.Distance(a.Wrist.position, a.Hand.position); return a;
        }

        static Vector3 Mirror(Vector3 v) { return new Vector3(-v.x, v.y, v.z); }
        internal static Quaternion Mirror(Quaternion q) { return new Quaternion(q.x, -q.y, -q.z, q.w) * new Quaternion(0f, 0f, 1f, 0f); }     // a left bone is its right one in a mirror, turned half around

        static void Reach(Arm a, Transform root, Vector3 at, Quaternion turn)
        {
            Stretch(a, root, at + turn * (a.Left ? Mirror(WristAt) : WristAt));
            a.Hand.localScale = Vector3.one * 0.001f;                         // the game's hand goes into the cuff. Every frame: its animations set the size too (.271 showed both)
        }
        // The arm from its shoulder to a hand there, in the weapon's own space. The hand's turn is the caller's (Javelin.cs holds its grips this way too).
        internal static void Stretch(Arm a, Transform root, Vector3 hand)
        {
            var from = root.InverseTransformPoint(a.Upper.position); var d = hand - from; float far = Mathf.Max(0.05f, d.magnitude), l = Mathf.Min(far, (a.A + a.B) * 0.995f); var u = d / far;
            float along = (a.A * a.A - a.B * a.B + l * l) / (2f * l), side = Mathf.Sqrt(Mathf.Max(0f, a.A * a.A - along * along));
            var pole = a.Left ? Mirror(Elbow) : Elbow; pole = (pole - Vector3.Dot(pole, u) * u).normalized; var elbow = from + u * along + pole * side;
            Func<int, Quaternion> rest = i => a.Left ? Mirror(Rest[i]) : Rest[i];
            var upper = Point(rest(0), elbow - from); var fore = Point(rest(1), hand - elbow); var wrist = fore * Quaternion.Inverse(rest(1)) * rest(2); var w = root.rotation;
            a.Upper.rotation = w * upper; a.Fore.rotation = w * fore; a.Wrist.rotation = w * wrist; a.Hand.position = root.TransformPoint(hand);
        }
        // Seen from outside: between the soldier's two hands, wherever their animation has them. The game hangs its kit on the right wrist.
        static void Carry(Transform t, Actor a)
        {
            var an = a.animator; if (an == null || !an.isHuman) return;
            var l = an.GetBoneTransform(HumanBodyBones.LeftHand); var r = an.GetBoneTransform(HumanBodyBones.RightHand); if (l == null || r == null) return;
            var ahead = Vector3.ProjectOnPlane(a.controller.FacingDirection(), Vector3.up); if (ahead.sqrMagnitude < 0.01f) return; ahead.Normalize();
            t.position = (l.position + r.position) * 0.5f + ahead * M.Before + Vector3.up * M.Above; t.rotation = Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(8f, 0f, 0f) * MeshTurn;
        }
        static Quaternion Point(Quaternion rest, Vector3 to) { return Quaternion.FromToRotation(rest * Vector3.left, to) * rest; }      // a bone lies along its -x

        // ================================================================ every frame (Plugin.LateUpdate: after the animations, before Scopes)
        public static void Tick()
        {
            if (pairs.Count == 0) return;
            pairs.RemoveAll(p => p.W == null); var a = LocalPlayer.actor; bool any = false;
            foreach (var p in pairs)
            {
                var w = p.W; bool held = a != null && !a.dead && a.activeWeapon == w && w.gameObject.activeInHierarchy;
                if (!held) { p.Aim = p.Taken = p.Run = 0f; p.View.Raised = 0f; continue; }
                any = true;
                p.Taken = Mathf.MoveTowards(p.Taken, 1f, Time.deltaTime / Mathf.Clamp(w.configuration.unholsterTime, 0.25f, 0.45f));
                p.Aim = Mathf.MoveTowards(p.Aim, w.aiming ? 1f : 0f, Time.deltaTime * 6f);                 // as fast as the game brings the eye behind them
                p.Run = Mathf.MoveTowards(p.Run, LocalPlayer.controller != null && LocalPlayer.controller.IsSprinting() ? 1f : 0f, Time.deltaTime * 4f);
                p.View.Raised = p.Aim; Zoomed(p);
                if (p.Outside != null) Carry(p.Outside, a);
                if (p.Arms == null || p.Glasses == null) continue;
                var h = M.Hold(p.Taken, p.Aim, p.Run); var at = new Vector3(h.X, h.Y, h.Z); var turn = Quaternion.Euler(h.Down, h.Turn, h.Tilt); var root = w.transform;
                p.Glasses.position = root.TransformPoint(at); p.Glasses.rotation = root.rotation * turn * MeshTurn;
                foreach (var arm in p.Arms) Reach(arm, root, at, turn);
            }
            if (display != null && display.activeSelf) { if (!any) Show(false); else Read(); }
        }

        // ================================================================ the rangefinder
        static void Show(bool on)
        {
            if (display == null)
            {
                if (!on) return;
                display = new GameObject("Reloaded binocular display", typeof(RectTransform)); UnityEngine.Object.DontDestroyOnLoad(display);
                var c = display.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -49;       // right above the view of Scopes
                var go = new GameObject("Digits", typeof(RectTransform)); go.transform.SetParent(display.transform, false);
                digits = go.AddComponent<ScopeGraphic>(); digits.raycastTarget = false; digits.rectTransform.sizeDelta = Vector2.zero;
            }
            if (display.activeSelf != on) display.SetActive(on);
            if (on) { nextReading = 0f; shownRange = float.NaN; }
        }

        static void Read()
        {
            float to = zoom.To; if (Time.time < nextReading && to == shownZoom) return;
            nextReading = Time.time + M.Every; float r = Range();
            if (to == shownZoom && Mathf.Round(r) == shownRange) return;
            shownRange = Mathf.Round(r); shownZoom = to; digits.Set(M.Display(r, to, 1f / ScopeGraphic.Radius));
        }

        // To whatever is in the middle: ground, water, vehicles, soldiers. -1 = nothing.
        internal static float Range()
        {
            var cam = GameManager.GetMainCamera(); var me = LocalPlayer.actor; if (cam == null || me == null) return -1f;
            var ray = new Ray(cam.transform.position, cam.transform.forward); float best = M.Farthest; bool ok = false; RaycastHit water;
            foreach (var h in Physics.RaycastAll(ray, M.Farthest, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= best || h.collider.transform.IsChildOf(me.transform) || h.collider.GetComponentInParent<Projectile>() != null) continue;
                best = h.distance; ok = true;
            }
            if (WaterLevel.Raycast(ray, out water) && water.distance < best) { best = water.distance; ok = true; }
            return ok ? best : -1f;
        }

        public static class Patches
        {
            // "Change Scope" with a mouse button: not how ours zoom, and it lies on the distance. Ours has its own hint (ControlHints).
            [HarmonyPrefix, HarmonyPatch(typeof(KeyboardGlyphGenerator), "ShowCompoundBind")]
            static bool NoScopeKeys(string __2)
            {
                if (__2 != "Change Scope" || LocalPlayer.actor == null || !Scopes.Ours(LocalPlayer.actor.activeWeapon)) return true;
                FpsActorController.controlHints.aimMode.Reset(); return false;      // the game shows it once: keep that for its own guns
            }

            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || !Is(entry)) return;
                try { Dress(__result, __instance); }
                catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Binoculars] the game's own until it restarts: " + e); }
            }
        }
    }
}
