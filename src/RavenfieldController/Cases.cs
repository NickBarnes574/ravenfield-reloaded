// Hangs our empty cases (CaseModel) on the particles of the game's gun under ours. Only the player's own gun throws any.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Cases
    {
        static readonly Dictionary<CaseSpec, Mesh> meshes = new Dictionary<CaseSpec, Mesh>(); static Material paint;

        public static void On(GunSpec gun, Weapon w)
        {
            var c = CaseModel.For(gun.Id); var all = w.configuration.casingParticles; if (c == null || all == null) return;
            foreach (var q in all)
            {
                var r = q != null ? q.GetComponent<ParticleSystemRenderer>() : null; if (r == null) continue;
                var main = q.main; var t = q.transform; float scale = main.scalingMode == ParticleSystemScalingMode.Hierarchy ? t.lossyScale.x : main.scalingMode == ParticleSystemScalingMode.Local ? t.localScale.x : 1f;
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = Shape(c); r.sharedMaterial = Paint; main.startSize3D = false; main.startSize = 1f / Mathf.Max(0.01f, Mathf.Abs(scale)); main.startColor = Color.white;      // our sizes are metres
            }
        }

        static Mesh Shape(CaseSpec c)
        {
            Mesh m; if (meshes.TryGetValue(c, out m) && m != null) return m; List<float> pos, u; List<int> tris; CaseModel.Build(c, out pos, out u, out tris);
            m = new Mesh { name = "Reloaded empty case" }; m.vertices = Enumerable.Range(0, pos.Count / 3).Select(i => new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2])).ToArray(); m.uv = u.Select(x => new Vector2(x, 0.5f)).ToArray();
            m.triangles = tris.ToArray(); m.RecalculateNormals(); m.RecalculateBounds(); return meshes[c] = m;
        }
        static Material Paint
        {
            get
            {
                if (paint != null) return paint; var l = CaseModel.Colors; var tex = new Texture2D(l.Length, 1, TextureFormat.RGBA32, false) { name = "Reloaded empty cases", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                tex.SetPixels32(l.Select(x => new Color32((byte)x[0], (byte)x[1], (byte)x[2], 255)).ToArray()); tex.Apply(false, true);
                return paint = new Material(GunKit.PlainPaint) { name = "Reloaded empty cases", mainTexture = tex };
            }
        }
    }
}
