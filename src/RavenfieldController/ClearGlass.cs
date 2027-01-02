// The game's glass is clear paint that mirrors the sky: a fifth of what you see through it is blue (Nick, 2 Jan 2027: nobody should have to break the glass to see better). So whoever sits in one of our vehicles and looks out in
// first person has panes with next to nothing on them; from outside, it stays the game's glass. docs/VEHICLES.md, "Glass".
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal class ClearGlass : MonoBehaviour
    {
        // A trace of neutral shade, so that a whole pane can still be told from a missing one. No light and no mirror on it: it neither shines by day nor glows at night. Both faces of a pane are drawn, so it counts twice.
        const float Trace = .02f, Edge = .07f;      // the splinters of a broken pane show a little more
        static Material clear, splinter;
        Vehicle v; Renderer[] panes; MeshFilter[] shapes; Mesh[] whole; Material[] glass; bool was;

        internal static void For(Vehicle v)
        {
            var found = new List<Renderer>();
            foreach (var r in v.GetComponentsInChildren<MeshRenderer>(true)) if ((r.name.StartsWith("Reloaded pane") || r.name == "Reloaded port") && r.sharedMaterial != null) found.Add(r);
            if (found.Count == 0) return;
            if (clear == null) { var see = Shader.Find("Sprites/Default"); if (see == null) { Plugin.Log.LogWarning("[Vehicles] no clear glass: its shader is missing"); return; } var c = Color.black; c.a = Trace; clear = new Material(see) { name = "Reloaded clear glass", color = c }; c = Color.gray; c.a = Edge; splinter = new Material(see) { name = "Reloaded splinters", color = c }; }
            var g = v.gameObject.AddComponent<ClearGlass>(); int n = found.Count; g.v = v; g.panes = found.ToArray(); g.shapes = new MeshFilter[n]; g.whole = new Mesh[n]; g.glass = new Material[n];
            for (int i = 0; i < n; i++) { g.shapes[i] = found[i].GetComponent<MeshFilter>(); g.whole[i] = g.shapes[i].sharedMesh; g.glass[i] = found[i].sharedMaterial; }
        }

        // The player sits in it, in any seat, and looks out in first person.
        internal static bool LooksOut(Vehicle v) { var a = LocalPlayer.actor; var me = LocalPlayer.controller; return a != null && me != null && !a.dead && !v.dead && a.seat != null && a.seat.vehicle == v && !me.UseThirdPersonVehicleCamera(); }

        void LateUpdate()
        {
            if (panes == null) return; bool see = LooksOut(v); if (!see && !was) return; was = see;
            for (int i = 0; i < panes.Length; i++) { if (panes[i] == null) continue; var m = !see ? glass[i] : shapes[i].sharedMesh == whole[i] ? clear : splinter; if (panes[i].sharedMaterial != m) panes[i].sharedMaterial = m; }
        }
    }
}
