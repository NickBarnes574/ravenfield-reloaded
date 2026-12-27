// The view straight down on the live battlefield, shared by the PDA (Pda.cs) and the mortar sight (SquadMortar.cs), one at a time.
//   - Enemies your side doesn't know about are left out of the picture (the game's minimap rule, plus whoever your squad is
//     aiming at and whoever is tagged), so looking down is never free reconnaissance.
//   - No fog, trees and buildings visible from high up, and your ears stay with your soldier.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using M = RavenfieldController.PdaModel;

namespace RavenfieldController
{
    internal static class SkyView
    {
        // Your soldier stands still and the buttons belong to the view.
        internal static bool Up { get { return Pda.Showing || SquadMortar.Showing; } }

        // The button that was held for the view doesn't fire your gun when it closes under your finger.
        static bool fireHeld;
        internal static bool SwallowsFire { get { if (fireHeld && !Input.GetMouseButton(0)) fireHeld = false; return fireHeld; } }
        internal static void HoldInputs() { Plugin.HoldInputs(); fireHeld = Input.GetMouseButton(0); }

        static Camera view;
        // The picture of this camera from now on, until Off.
        internal static void On(Camera c)
        {
            view = c;
            Scenery(true);
            Camera.onPreCull += Before; Camera.onPostRender += After;
            Look(true); Veil(true);
        }
        internal static void Off()
        {
            Camera.onPreCull -= Before; Camera.onPostRender -= After; After(null);
            Unveil(); Scenery(false);
            view = null; Around = null;
        }

        // Kept for the whole match: the game remembers every camera it has shown (PostProcessingManager).
        internal static Camera Cam(Camera old, string name)
        {
            if (old != null) return old;
            var c = new GameObject(name).AddComponent<Camera>();
            c.CopyFrom(LocalPlayer.controller.fpCamera);
            c.enabled = false; c.targetTexture = null;
            c.layerCullDistances = new float[32];
            return c;
        }

        // You keep hearing the battle where your soldier stands, not from up there.
        internal static void Ears(bool native)
        {
            var c = LocalPlayer.controller; var e = c != null ? c.audioListenerAutoParent : null;
            if (e == null) return;
            e.enabled = native;
            if (native) { e.UpdateParent(); return; }
            e.transform.SetParent(c.fpCamera.transform, false);
            e.transform.localPosition = Vector3.zero; e.transform.localRotation = Quaternion.identity;
        }

        // No fog between you and the ground, for this camera only (as the game's own minimap render does).
        static bool fog, fogTaken;
        static void Before(Camera c) { if (c == view && c != null && !fogTaken) { fogTaken = true; fog = RenderSettings.fog; RenderSettings.fog = false; } }
        static void After(Camera c) { if (fogTaken && (c == null || c == view)) { fogTaken = false; RenderSettings.fog = fog; } }

        // Trees and buildings stay visible from high up.
        // By reflection: UnityEngine.TerrainModule isn't among the build references.
        static readonly Dictionary<UnityEngine.Object, float> trees = new Dictionary<UnityEngine.Object, float>();
        static readonly Type terrain = Type.GetType("UnityEngine.Terrain, UnityEngine.TerrainModule");
        static readonly System.Reflection.PropertyInfo treeDistance = terrain != null ? terrain.GetProperty("treeDistance") : null;
        static float lod = -1f;
        internal static void Scenery(bool far)
        {
            foreach (var t in trees) if (t.Key != null) treeDistance.SetValue(t.Key, t.Value, null);
            trees.Clear();
            if (lod > 0f) { QualitySettings.lodBias = lod; lod = -1f; }
            if (!far) return;
            if (treeDistance != null) foreach (var t in UnityEngine.Object.FindObjectsOfType(terrain)) { trees[t] = (float)treeDistance.GetValue(t, null); treeDistance.SetValue(t, 99999f, null); }
            lod = QualitySettings.lodBias; QualitySettings.lodBias = lod * 4f;
        }

        // ---------- only what your side knows ----------
        internal class Contact { public float Seen; public Vector3 At; public Vehicle In; public string Art; public Color Col; }   // as he was when last seen
        internal static readonly Dictionary<Actor, Contact> contacts = new Dictionary<Actor, Contact>();
        static readonly Dictionary<Component, Renderer[]> hidden = new Dictionary<Component, Renderer[]>();
        internal static readonly HashSet<Vehicle> drawn = new HashSet<Vehicle>();
        static float nextLook, nextVeil;

        internal static void Look(bool now)
        {
            if (!now && Time.time < nextLook) return;
            nextLook = Time.time + 0.2f;
            var me = LocalPlayer.actor;
            var aimed = new HashSet<Actor>();
            foreach (var m in SquadTactics.Mates()) { var ai = m.controller as AiActorController; if (ai != null && ai.HasSpottedTarget() && ai.target != null) aimed.Add(ai.target); }
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.team == me.team || a.team < 0) continue;
                if (a.dead) { contacts.Remove(a); continue; }
                var v = a.IsSeated() ? a.seat.vehicle : null;
                if (!(a.IsHighlighted() || aimed.Contains(a) || Markers.Tagged(a, v) || v != null && v.IsHighlighted())) continue;
                Contact c;
                if (!contacts.TryGetValue(a, out c)) contacts[a] = c = new Contact();
                c.Seen = Time.time; c.At = a.CenterPosition(); c.In = v;
                Markers.LookOf(a, out c.Art, out c.Col);
            }
        }
        internal static bool Known(Actor a) { Contact c; return contacts.TryGetValue(a, out c) && Time.time - c.Seen <= M.KnownSeconds; }

        internal static Vector3? Around;                              // where your round hit: whoever is near it is in the picture
        internal static void Veil(bool now)
        {
            if (!now && Time.time < nextVeil) return;
            nextVeil = Time.time + 0.5f;                              // often enough for a new weapon or a new soldier
            var want = new HashSet<Component>();
            var me = LocalPlayer.actor;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a.team == me.team || a.team < 0 || Known(a) || Around != null && Vector3.Distance(a.Position(), Around.Value) < MortarModel.SeenAround) continue;
                want.Add(a);
                if (a.IsSeated() && a.seat.vehicle != null && !a.seat.vehicle.seats.Any(s => s != null && s.IsOccupied() && Known(s.occupant))) want.Add(a.seat.vehicle);
            }
            foreach (var x in hidden.Keys.ToList()) if (!want.Contains(x)) Show(x);
            foreach (var x in want)
            {
                Renderer[] had; hidden.TryGetValue(x, out had);
                var off = x.GetComponentsInChildren<Renderer>(true).Where(r => !r.forceRenderingOff).ToArray();
                if (off.Length == 0) continue;
                foreach (var r in off) r.forceRenderingOff = true;
                hidden[x] = had == null ? off : had.Concat(off).ToArray();
            }
        }
        static void Show(Component x) { foreach (var r in hidden[x]) if (r != null) r.forceRenderingOff = false; hidden.Remove(x); }
        internal static void Unveil() { foreach (var x in hidden.Keys.ToList()) Show(x); }
    }
}
