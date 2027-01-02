// Dresses a copy of the game's Skirmish plane as one of ours, on our own maps only. It keeps flying, sounding and smoking by itself
// (AirdropAnimation); only what you see is changed. If anything is missing the game's plane stays as it is.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class OwnPlanes
    {
        const float GameBlade = 1.322f;      // half the width of the game's propeller mesh: what its blur picture is sized for
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        static bool Here { get { return GunKit.On && GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry); } }
        static Mesh Piece(PlaneSpec s, string name) { string key = s.Model + "/" + name; Mesh m; return meshes.TryGetValue(key, out m) && m != null ? m : meshes[key] = GunKit.Loose(s.Model, name, p => p); }

        internal static void Dress(GameObject plane, PlaneSpec s)
        {
            if (plane == null || !Here) return;
            var made = new List<GameObject>();
            try
            {
                var show = plane.GetComponent<AirdropAnimation>(); var on = show != null ? show.flightParent : null;
                if (on == null) throw new Exception("no flight parent");
                var body = on.Find("Skytrain"); var props = on.Cast<Transform>().Where(t => t.name.StartsWith("Propeller_Front")).ToArray();
                if (body == null || props.Length < s.Hubs.Length) throw new Exception("another plane than expected");
                var hull = Hang(s, "hull", on, body.gameObject.layer, made); hull.localPosition = Vector3.down * s.Down;
                // The game's propellers turn by themselves and carry the blur: they move to our hubs and get our blades.
                var blades = new List<Transform>();
                for (int i = 0; i < s.Hubs.Length; i++) blades.Add(Hang(s, "prop", props[i], props[i].gameObject.layer, made));

                // Everything of ours is there: now the game's goes. Its jump smoke and sounds stay.
                body.GetComponent<MeshRenderer>().enabled = false;
                for (int i = 0; i < props.Length; i++)
                {
                    if (i >= s.Hubs.Length) { props[i].gameObject.SetActive(false); continue; }
                    var h = s.Hubs[i]; float size = s.Radius / GameBlade; var t = props[i];
                    t.localPosition = new Vector3(h.X, h.Y - s.Down, h.Z); t.localScale = Vector3.one * size;
                    var old = t.Find("Propeller Blades"); if (old != null) old.gameObject.SetActive(false);
                    var b = blades[i]; b.localScale = Vector3.one / size; b.localRotation = Quaternion.Inverse(t.localRotation);      // theirs are turned over, ours point to the nose
                }
                var engine = on.GetComponent<AudioSource>(); if (engine != null) engine.pitch = s.Pitch;
                Plugin.Log.LogInfo("[Planes] " + s.Id + " flies, " + s.Hubs.Length + " propellers");
            }
            catch (Exception e)
            {
                foreach (var g in made) if (g != null) UnityEngine.Object.Destroy(g);
                Plugin.Log.LogWarning("[Planes] " + s.Id + " not used, the game's plane flies: " + e.Message);
            }
        }

        static Transform Hang(PlaneSpec s, string piece, Transform on, int layer, List<GameObject> made)
        {
            var mesh = Piece(s, piece); var go = new GameObject("Reloaded " + s.Id + " " + piece) { layer = layer }; made.Add(go);
            go.transform.SetParent(on, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = GunKit.LoosePaint(s.Model);
            return go.transform;
        }
    }
}
