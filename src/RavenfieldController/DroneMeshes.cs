using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    // SO-05d: our own drone models, generated in code (no assets, no third-party meshes). One per type:
    //   FPV   - 7-inch X quad, open frame, battery strapped on top, up-tilted camera, warhead tube slung underneath.
    //   Bomb  - heavy hexacopter, landing skids, drop rack with the bomb visible until released.
    //   Recon - compact folding-arm quad, gimbal camera under the nose, nav lights.
    // Shapes take Nick's Workshop screenshots as a general reference for proportions only; nothing is copied or traced.
    // Built once per type and shared (meshes and materials are cached); each drone gets its own transforms.
    internal static class DroneMeshes
    {
        // World paint for a physical object (matte finishes): UI tokens where one fits, otherwise a documented exception
        // (technically necessary: the design tokens describe UI surfaces, not 3D props).
        static readonly Color Carbon = Theme.Background;
        static readonly Color Metal = Theme.Interactive;
        static readonly Color PropBlack = Theme.Surface;
        static readonly Color Olive = Theme.Hex(0x5C5F3B);     // warhead / bomb casing (olive drab)
        static readonly Color Tan = Theme.Hex(0x9C7B4E);       // FPV warhead tube (painted RPG round)
        static readonly Color Pack = Theme.Hex(0x2E5C9A);      // LiPo battery wrap
        static readonly Color Motor = Theme.Hex(0x3E6B4A);     // anodised motor bells
        static readonly Color Lens = Theme.Hex(0x10161C);      // camera glass

        internal class Parts
        {
            public Transform Body, CamMount; public Transform[] Rotors; public GameObject Payload;
        }

        // ------------------------------------------------------------------ public entry
        public static Parts Build(DroneType t, Transform parent, float size, Color teamLight)
        {
            var body = new GameObject("body").transform; body.SetParent(parent, false); body.localScale = Vector3.one * size;
            var p = new Parts { Body = body };
            switch (t)
            {
                case DroneType.Fpv: Fpv(p, teamLight); break;
                case DroneType.Bomb: Bomb(p, teamLight); break;
                default: Recon(p, teamLight); break;
            }
            return p;
        }

        // ------------------------------------------------------------------ FPV
        static void Fpv(Parts p, Color team)
        {
            var k = new Kit();
            float m = 0.115f;   // motor offset along x/z (about 330 mm motor to motor)
            k.Box(new Vector3(0f, 0f, 0f), new Vector3(0.085f, 0.006f, 0.17f), Quaternion.identity, Carbon);                  // bottom plate
            foreach (float s in new[] { 45f, -45f })
                k.Box(Vector3.zero, new Vector3(0.024f, 0.007f, 0.36f), Quaternion.Euler(0f, s, 0f), Carbon);                    // arms (one piece per diagonal)
            foreach (var c in new[] { new Vector3(0.03f, 0f, 0.045f), new Vector3(-0.03f, 0f, 0.045f), new Vector3(0.03f, 0f, -0.045f), new Vector3(-0.03f, 0f, -0.045f) })
                k.Cyl(c + new Vector3(0f, 0.017f, 0f), 0.004f, 0.03f, 6, Quaternion.identity, Metal);                            // standoffs
            k.Box(new Vector3(0f, 0.033f, 0f), new Vector3(0.07f, 0.004f, 0.11f), Quaternion.identity, Carbon);                  // top plate
            k.Box(new Vector3(0f, 0.016f, -0.005f), new Vector3(0.036f, 0.018f, 0.036f), Quaternion.identity, Motor);            // FC / ESC stack
            k.Box(new Vector3(0f, 0.056f, -0.005f), new Vector3(0.042f, 0.036f, 0.1f), Quaternion.identity, Pack);               // battery
            foreach (float z in new[] { -0.03f, 0.02f })
                k.Box(new Vector3(0f, 0.056f, z), new Vector3(0.046f, 0.04f, 0.01f), Quaternion.identity, Carbon);               // straps
            var camTilt = Quaternion.Euler(-25f, 0f, 0f);
            k.Box(new Vector3(0f, 0.016f, 0.07f), new Vector3(0.03f, 0.028f, 0.026f), camTilt, Carbon);                          // camera
            k.Cyl(new Vector3(0f, 0.02f, 0.086f), 0.009f, 0.012f, 10, camTilt * Quaternion.Euler(90f, 0f, 0f), Lens);            // lens
            k.Cyl(new Vector3(0f, 0.07f, -0.085f), 0.003f, 0.07f, 6, Quaternion.Euler(-35f, 0f, 0f), Carbon);                  // antenna
            k.Cyl(new Vector3(0f, 0.097f, -0.105f), 0.008f, 0.014f, 8, Quaternion.Euler(-35f, 0f, 0f), Carbon);                 // antenna cap
            // Warhead: a painted RPG round strapped underneath, nose forward.
            var axisZ = Quaternion.Euler(90f, 0f, 0f);
            k.Cyl(new Vector3(0f, -0.042f, 0.0f), 0.036f, 0.17f, 14, axisZ, Tan);
            k.Cone(new Vector3(0f, -0.042f, 0.085f), 0.036f, 0.075f, 14, axisZ, Tan);
            k.Cyl(new Vector3(0f, -0.042f, -0.115f), 0.018f, 0.06f, 10, axisZ, Olive);
            k.Cyl(new Vector3(0f, -0.042f, 0.135f), 0.006f, 0.03f, 6, axisZ, Metal);                                             // fuse tip
            foreach (float z in new[] { -0.05f, 0.04f })
                k.Box(new Vector3(0f, -0.02f, z), new Vector3(0.012f, 0.03f, 0.008f), Quaternion.identity, Carbon);              // mounts
            foreach (var c in Corners(m))
                k.Cyl(c + new Vector3(0f, 0.016f, 0f), 0.016f, 0.022f, 12, Quaternion.identity, Motor);                          // motors
            k.Box(new Vector3(0f, 0.012f, -0.084f), new Vector3(0.016f, 0.006f, 0.006f), Quaternion.identity, team);             // team light (rear)
            k.Make(p.Body, "frame");
            p.Rotors = Rotors(p.Body, Corners(m), 0.031f, 3, 0.088f, 0.017f);
            p.CamMount = Mount(p.Body, new Vector3(0f, 0.022f, 0.09f));
        }

        // ------------------------------------------------------------------ bomb (heavy hex)
        static void Bomb(Parts p, Color team)
        {
            var k = new Kit();
            float r = 0.42f;
            k.Cyl(new Vector3(0f, 0f, 0f), 0.13f, 0.05f, 12, Quaternion.identity, Carbon);                                       // hub
            k.Cyl(new Vector3(0f, 0.04f, 0f), 0.09f, 0.04f, 12, Quaternion.identity, Metal);                                     // electronics dome
            k.Box(new Vector3(0f, 0.085f, -0.01f), new Vector3(0.1f, 0.05f, 0.18f), Quaternion.identity, Pack);                  // battery
            k.Cyl(new Vector3(0f, 0.13f, 0.06f), 0.005f, 0.06f, 6, Quaternion.identity, Carbon);                                 // GPS mast
            k.Cyl(new Vector3(0f, 0.165f, 0.06f), 0.03f, 0.012f, 10, Quaternion.identity, Metal);                                // GPS puck
            var motors = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                float a = (30f + i * 60f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                k.Cyl(dir * (r / 2f + 0.04f), 0.014f, r - 0.05f, 8, Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f), Carbon);   // arm tube
                var mp = dir * r;
                k.Cyl(mp + new Vector3(0f, 0.02f, 0f), 0.03f, 0.035f, 12, Quaternion.identity, Motor);
                k.Box(mp + new Vector3(0f, -0.005f, 0f), new Vector3(0.05f, 0.012f, 0.05f), Quaternion.LookRotation(dir), Carbon);          // motor mount
                motors.Add(mp);
            }
            // Landing skids: two legs each side and a rail.
            foreach (float x in new[] { 0.16f, -0.16f })
            {
                foreach (float z in new[] { 0.12f, -0.12f })
                    k.Cyl(new Vector3(x * 0.85f, -0.11f, z), 0.008f, 0.2f, 6, Quaternion.Euler(0f, 0f, x > 0 ? -12f : 12f), Carbon);
                k.Cyl(new Vector3(x, -0.21f, 0f), 0.01f, 0.36f, 6, Quaternion.Euler(90f, 0f, 0f), Carbon);
            }
            k.Box(new Vector3(0f, -0.05f, 0f), new Vector3(0.09f, 0.03f, 0.09f), Quaternion.identity, Metal);                    // release rack
            k.Box(new Vector3(0f, 0.012f, -0.135f), new Vector3(0.03f, 0.012f, 0.012f), Quaternion.identity, team);              // team light
            k.Make(p.Body, "frame");
            // The bomb: its own object so it can disappear when dropped. Nose down, fins up.
            var b = new Kit();
            b.Cyl(new Vector3(0f, -0.13f, 0f), 0.04f, 0.13f, 12, Quaternion.identity, Olive);
            b.Cone(new Vector3(0f, -0.195f, 0f), 0.04f, 0.05f, 12, Quaternion.Euler(180f, 0f, 0f), Olive);
            b.Cyl(new Vector3(0f, -0.05f, 0f), 0.025f, 0.04f, 10, Quaternion.identity, Olive);
            for (int i = 0; i < 4; i++)
                b.Box(new Vector3(0f, -0.06f, 0f) + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0f, 0.035f), new Vector3(0.004f, 0.05f, 0.03f), Quaternion.Euler(0f, i * 90f, 0f), Metal);
            p.Payload = b.Make(p.Body, "bomb").gameObject;
            p.Rotors = Rotors(p.Body, motors.ToArray(), 0.045f, 2, 0.2f, 0.03f);
            p.CamMount = Mount(p.Body, new Vector3(0f, -0.04f, 0.13f));
        }

        // ------------------------------------------------------------------ recon (compact folding quad)
        static void Recon(Parts p, Color team)
        {
            var k = new Kit();
            k.Box(new Vector3(0f, 0f, 0f), new Vector3(0.09f, 0.055f, 0.19f), Quaternion.identity, Metal);                       // body
            k.Box(new Vector3(0f, 0.032f, -0.01f), new Vector3(0.075f, 0.012f, 0.15f), Quaternion.identity, Metal);              // top shell
            k.Box(new Vector3(0f, 0.004f, 0.098f), new Vector3(0.07f, 0.04f, 0.02f), Quaternion.Euler(-20f, 0f, 0f), Metal);     // nose
            k.Box(new Vector3(0f, 0.01f, 0.108f), new Vector3(0.05f, 0.012f, 0.004f), Quaternion.Euler(-20f, 0f, 0f), Lens);     // obstacle sensors
            var motors = new[] { new Vector3(0.14f, 0.012f, 0.1f), new Vector3(-0.14f, 0.012f, 0.1f), new Vector3(0.13f, 0.03f, -0.1f), new Vector3(-0.13f, 0.03f, -0.1f) };
            foreach (var mp in motors)
            {
                var from = new Vector3(Mathf.Sign(mp.x) * 0.035f, mp.y * 0.5f, mp.z * 0.5f);
                var mid = (from + mp) / 2f; var dir = mp - from;
                k.Box(mid, new Vector3(0.018f, 0.014f, dir.magnitude), Quaternion.LookRotation(dir), Metal);                     // folding arm
                k.Cyl(mp + new Vector3(0f, 0.01f, 0f), 0.013f, 0.02f, 10, Quaternion.identity, Carbon);
                if (mp.z > 0f) k.Box(mp + new Vector3(0f, -0.025f, 0f), new Vector3(0.008f, 0.035f, 0.008f), Quaternion.identity, Carbon);   // front legs
                k.Box(mp + new Vector3(0f, -0.006f, mp.z > 0 ? 0.012f : -0.012f), new Vector3(0.008f, 0.005f, 0.005f), Quaternion.identity, team);   // nav lights
            }
            // Gimbal camera under the nose.
            k.Box(new Vector3(0f, -0.035f, 0.08f), new Vector3(0.02f, 0.02f, 0.02f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, -0.052f, 0.086f), new Vector3(0.036f, 0.03f, 0.032f), Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, -0.052f, 0.104f), 0.01f, 0.008f, 10, Quaternion.Euler(90f, 0f, 0f), Lens);
            k.Box(new Vector3(0f, -0.032f, -0.075f), new Vector3(0.05f, 0.012f, 0.04f), Quaternion.identity, Carbon);            // battery latch
            k.Make(p.Body, "frame");
            p.Rotors = Rotors(p.Body, motors, 0.026f, 2, 0.12f, 0.016f);
            p.CamMount = Mount(p.Body, new Vector3(0f, -0.055f, 0.11f));
        }

        // ------------------------------------------------------------------ helpers
        static Vector3[] Corners(float m)
        {
            return new[] { new Vector3(m, 0f, m), new Vector3(-m, 0f, m), new Vector3(m, 0f, -m), new Vector3(-m, 0f, -m) };
        }

        static Transform Mount(Transform body, Vector3 at)
        {
            var t = new GameObject("camera").transform; t.SetParent(body, false); t.localPosition = at;
            return t;
        }

        // Spinning props: each its own transform (So05Drones spins them about local Y). Blades get a slight pitch.
        static Transform[] Rotors(Transform body, Vector3[] at, float height, int blades, float length, float width)
        {
            var key = blades + "/" + length + "/" + width;
            Mesh mesh;
            Material[] mats;
            if (!propCache.TryGetValue(key, out mesh))
            {
                var k = new Kit();
                k.Cyl(Vector3.zero, width * 0.45f, 0.012f, 8, Quaternion.identity, Metal);
                for (int i = 0; i < blades; i++)
                {
                    var rot = Quaternion.Euler(0f, i * 360f / blades, 0f);
                    k.Box(rot * new Vector3(0f, 0f, length / 2f), new Vector3(width, 0.002f, length), rot * Quaternion.Euler(0f, 0f, 12f), PropBlack);
                }
                mesh = k.Mesh(out mats);
                propCache[key] = mesh; propMats[key] = mats;
            }
            mats = propMats[key];
            var list = new List<Transform>();
            foreach (var a in at)
            {
                var hub = new GameObject("rotor"); hub.transform.SetParent(body, false); hub.transform.localPosition = a + new Vector3(0f, height, 0f);
                hub.AddComponent<MeshFilter>().sharedMesh = mesh;
                hub.AddComponent<MeshRenderer>().sharedMaterials = mats;
                list.Add(hub.transform);
            }
            return list.ToArray();
        }
        static readonly Dictionary<string, Mesh> propCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material[]> propMats = new Dictionary<string, Material[]>();

        static Material baseMat;
        static readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();
        static Material Mat(Color c)
        {
            Material m;
            if (matCache.TryGetValue(c, out m) && m != null) return m;
            if (baseMat == null)
            {
                // The built-in primitive's material: the same lit shader the game's props use, without asset loading.
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
                Object.Destroy(tmp);
            }
            m = new Material(baseMat) { color = c };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);   // matte plastics / carbon
            matCache[c] = m;
            return m;
        }

        // Flat-shaded mesh builder: one submesh per paint color.
        class Kit
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Color> order = new List<Color>();
            readonly Dictionary<Color, List<int>> tris = new Dictionary<Color, List<int>>();

            List<int> T(Color c)
            {
                List<int> l;
                if (!tris.TryGetValue(c, out l)) { l = new List<int>(); tris[c] = l; order.Add(c); }
                return l;
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
            {
                var nn = Vector3.Cross(b - a, c - a).normalized;
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d); n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
                var t = T(col); t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
            {
                var nn = Vector3.Cross(b - a, c - a).normalized;
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn);
                var t = T(col); t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public void Box(Vector3 c, Vector3 s, Quaternion r, Color col)
            {
                var h = s / 2f;
                var p = new Vector3[8];
                for (int i = 0; i < 8; i++) p[i] = c + r * new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                Quad(p[0], p[2], p[3], p[1], col);   // -z
                Quad(p[4], p[5], p[7], p[6], col);   // +z
                Quad(p[0], p[4], p[6], p[2], col);   // -x
                Quad(p[1], p[3], p[7], p[5], col);   // +x
                Quad(p[2], p[6], p[7], p[3], col);   // +y
                Quad(p[0], p[1], p[5], p[4], col);   // -y
            }

            // Cylinder along the rotated local Y axis, centred on c.
            public void Cyl(Vector3 c, float rad, float len, int sides, Quaternion r, Color col)
            {
                var top = c + r * new Vector3(0f, len / 2f, 0f); var bot = c - r * new Vector3(0f, len / 2f, 0f);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    var o0 = r * new Vector3(Mathf.Cos(a0) * rad, 0f, Mathf.Sin(a0) * rad);
                    var o1 = r * new Vector3(Mathf.Cos(a1) * rad, 0f, Mathf.Sin(a1) * rad);
                    Quad(bot + o0, top + o0, top + o1, bot + o1, col);
                    Tri(top, top + o1, top + o0, col);
                    Tri(bot, bot + o0, bot + o1, col);
                }
            }

            // Cone from a base at c pointing along the rotated local Y axis.
            public void Cone(Vector3 c, float rad, float len, int sides, Quaternion r, Color col)
            {
                var tip = c + r * new Vector3(0f, len, 0f);
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    var o0 = r * new Vector3(Mathf.Cos(a0) * rad, 0f, Mathf.Sin(a0) * rad);
                    var o1 = r * new Vector3(Mathf.Cos(a1) * rad, 0f, Mathf.Sin(a1) * rad);
                    Tri(c + o0, tip, c + o1, col);
                    Tri(c, c + o0, c + o1, col);
                }
            }

            public Mesh Mesh(out Material[] mats)
            {
                var mesh = new Mesh { name = "Reloaded drone part" };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(n);
                mesh.subMeshCount = order.Count;
                mats = new Material[order.Count];
                for (int i = 0; i < order.Count; i++) { mesh.SetTriangles(tris[order[i]], i); mats[i] = Mat(order[i]); }
                mesh.RecalculateBounds();
                return mesh;
            }

            public Transform Make(Transform parent, string name)
            {
                Material[] mats;
                var mesh = Mesh(out mats);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                return go.transform;
            }
        }
    }
}
