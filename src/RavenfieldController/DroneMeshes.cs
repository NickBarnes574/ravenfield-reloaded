using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    // SO-05d: our own drone models, generated in code (no assets, no third-party meshes). One per type:
    //   FPV   - 7-inch X quad, open frame, battery strapped on top, up-tilted camera, warhead tube slung underneath.
    //   Bomb  - heavy hexacopter, landing skids, drop rack with its bombs visible until released (one object each).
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
            public Transform Body, CamMount; public Transform[] Rotors; public GameObject Payload; public Transform[] Bombs = new Transform[0];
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

        // ------------------------------------------------------------------ models (GENERATED: do not edit by hand)
        // From tools/drone_models/spec.py (python3 tools/drone_models/emit.py writes this block; render.py draws the
        // previews). 30 Dec (Nick: more detail): separate arms, motor bells and stators, wiring, battery straps and
        // lead, camera cage, receiver whips, warhead fins and ties (FPV); folding clamps, ESCs, motor lights, braced
        // gear, a three-bomb rack and a small gimbal (bomb); hinges, sensors, vents and a 3-axis gimbal (recon).
        // BEGIN GENERATED
        static void Fpv(Parts p, Color team)
        {
            var k = new Kit();
            k.Box(new Vector3(0f, 0f, 0f), new Vector3(0.07f, 0.006f, 0.15f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0.0598f, 0f, 0.0598f), new Vector3(0.026f, 0.007f, 0.17f), E(0f, 45f, 0f), Carbon);
            k.Box(new Vector3(0.0288f, 0f, 0.0288f), new Vector3(0.036f, 0.0075f, 0.05f), E(0f, 45f, 0f), Carbon);
            k.Cyl(new Vector3(0.115f, 0f, 0.115f), 0.02f, 0.008f, 12, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0.115f, 0.009f, 0.115f), 0.0145f, 0.01f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.115f, 0.02f, 0.115f), 0.016f, 0.014f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(0.115f, 0.03f, 0.115f), 0.0045f, 0.008f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(0.0713f, 0.0055f, 0.0713f), new Vector3(0.006f, 0.003f, 0.11f), E(0f, 45f, 0f), Lens);
            k.Box(new Vector3(0.0598f, 0f, -0.0598f), new Vector3(0.026f, 0.007f, 0.17f), E(0f, 135f, 0f), Carbon);
            k.Box(new Vector3(0.0288f, 0f, -0.0288f), new Vector3(0.036f, 0.0075f, 0.05f), E(0f, 135f, 0f), Carbon);
            k.Cyl(new Vector3(0.115f, 0f, -0.115f), 0.02f, 0.008f, 12, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0.115f, 0.009f, -0.115f), 0.0145f, 0.01f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.115f, 0.02f, -0.115f), 0.016f, 0.014f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(0.115f, 0.03f, -0.115f), 0.0045f, 0.008f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(0.0713f, 0.0055f, -0.0713f), new Vector3(0.006f, 0.003f, 0.11f), E(0f, 135f, 0f), Lens);
            k.Box(new Vector3(-0.0598f, 0f, 0.0598f), new Vector3(0.026f, 0.007f, 0.17f), E(0f, -45f, 0f), Carbon);
            k.Box(new Vector3(-0.0288f, 0f, 0.0288f), new Vector3(0.036f, 0.0075f, 0.05f), E(0f, -45f, 0f), Carbon);
            k.Cyl(new Vector3(-0.115f, 0f, 0.115f), 0.02f, 0.008f, 12, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(-0.115f, 0.009f, 0.115f), 0.0145f, 0.01f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.115f, 0.02f, 0.115f), 0.016f, 0.014f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(-0.115f, 0.03f, 0.115f), 0.0045f, 0.008f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(-0.0713f, 0.0055f, 0.0713f), new Vector3(0.006f, 0.003f, 0.11f), E(0f, -45f, 0f), Lens);
            k.Box(new Vector3(-0.0598f, 0f, -0.0598f), new Vector3(0.026f, 0.007f, 0.17f), E(0f, -135f, 0f), Carbon);
            k.Box(new Vector3(-0.0288f, 0f, -0.0288f), new Vector3(0.036f, 0.0075f, 0.05f), E(0f, -135f, 0f), Carbon);
            k.Cyl(new Vector3(-0.115f, 0f, -0.115f), 0.02f, 0.008f, 12, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(-0.115f, 0.009f, -0.115f), 0.0145f, 0.01f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.115f, 0.02f, -0.115f), 0.016f, 0.014f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(-0.115f, 0.03f, -0.115f), 0.0045f, 0.008f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(-0.0713f, 0.0055f, -0.0713f), new Vector3(0.006f, 0.003f, 0.11f), E(0f, -135f, 0f), Lens);
            k.Cyl(new Vector3(0.028f, 0.019f, 0.042f), 0.0035f, 0.032f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.028f, 0.019f, 0.042f), 0.0035f, 0.032f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.028f, 0.019f, -0.042f), 0.0035f, 0.032f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.028f, 0.019f, -0.042f), 0.0035f, 0.032f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(0f, 0.036f, -0.004f), new Vector3(0.064f, 0.004f, 0.1f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.014f, -0.004f), new Vector3(0.034f, 0.008f, 0.034f), Quaternion.identity, Motor);
            k.Box(new Vector3(0f, 0.024f, -0.004f), new Vector3(0.03f, 0.006f, 0.03f), Quaternion.identity, Lens);
            k.Box(new Vector3(0f, 0.028f, 0.012f), new Vector3(0.006f, 0.003f, 0.004f), Quaternion.identity, team);
            k.Box(new Vector3(0f, 0.059f, -0.006f), new Vector3(0.042f, 0.04f, 0.098f), Quaternion.identity, Pack);
            k.Box(new Vector3(0f, 0.0795f, -0.006f), new Vector3(0.043f, 0.002f, 0.06f), Quaternion.identity, Metal);
            k.Box(new Vector3(0f, 0.059f, -0.034f), new Vector3(0.047f, 0.044f, 0.012f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.082f, -0.034f), new Vector3(0.016f, 0.004f, 0.014f), Quaternion.identity, Metal);
            k.Box(new Vector3(0f, 0.059f, 0.024f), new Vector3(0.047f, 0.044f, 0.012f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.082f, 0.024f), new Vector3(0.016f, 0.004f, 0.014f), Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.012f, 0.05f, -0.062f), 0.0035f, 0.03f, 6, E(90f, 0f, 0f), Carbon);
            k.Box(new Vector3(0.012f, 0.045f, -0.078f), new Vector3(0.016f, 0.008f, 0.01f), Quaternion.identity, Tan);
            k.Box(new Vector3(0.019f, 0.02f, 0.07f), new Vector3(0.003f, 0.032f, 0.036f), Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.019f, 0.02f, 0.07f), new Vector3(0.003f, 0.032f, 0.036f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.02f, 0.07f), new Vector3(0.028f, 0.026f, 0.026f), E(-25f, 0f, 0f), Metal);
            k.Cyl(new Vector3(0f, 0.025f, 0.085f), 0.0095f, 0.012f, 12, E(65f, 0f, 0f), Carbon);
            k.Cyl(new Vector3(0f, 0.0275f, 0.091f), 0.0065f, 0.004f, 12, E(65f, 0f, 0f), Lens);
            k.Cyl(new Vector3(0f, 0.068f, -0.082f), 0.003f, 0.06f, 6, E(-35f, 0f, 0f), Carbon);
            k.Cyl(new Vector3(0f, 0.094f, -0.1f), 0.011f, 0.012f, 10, E(-35f, 0f, 0f), Carbon);
            k.Cyl(new Vector3(0.02f, 0.05f, -0.07f), 0.0012f, 0.06f, 4, E(-50f, 0f, 35f), Lens);
            k.Cyl(new Vector3(-0.02f, 0.05f, -0.07f), 0.0012f, 0.06f, 4, E(-50f, 0f, -35f), Lens);
            k.Cyl(new Vector3(0f, -0.042f, 0.005f), 0.034f, 0.16f, 16, E(90f, 0f, 0f), Tan);
            k.Cyl(new Vector3(0f, -0.042f, 0.095f), 0.03f, 0.02f, 16, E(90f, 0f, 0f), Tan);
            k.Cone(new Vector3(0f, -0.042f, 0.105f), 0.03f, 0.06f, 16, E(90f, 0f, 0f), Tan);
            k.Cyl(new Vector3(0f, -0.042f, 0.168f), 0.006f, 0.02f, 8, E(90f, 0f, 0f), Metal);
            k.Cyl(new Vector3(0f, -0.042f, -0.1f), 0.017f, 0.05f, 10, E(90f, 0f, 0f), Olive);
            k.Cyl(new Vector3(0f, -0.042f, -0.135f), 0.012f, 0.02f, 10, E(90f, 0f, 0f), Metal);
            k.Box(new Vector3(0.017f, -0.025f, -0.128f), new Vector3(0.002f, 0.026f, 0.03f), E(0f, 0f, -45f), Olive);
            k.Box(new Vector3(0.017f, -0.059f, -0.128f), new Vector3(0.002f, 0.026f, 0.03f), E(0f, 0f, -135f), Olive);
            k.Box(new Vector3(-0.017f, -0.059f, -0.128f), new Vector3(0.002f, 0.026f, 0.03f), E(0f, 0f, -225f), Olive);
            k.Box(new Vector3(-0.017f, -0.025f, -0.128f), new Vector3(0.002f, 0.026f, 0.03f), E(0f, 0f, -315f), Olive);
            k.Cyl(new Vector3(0f, -0.042f, -0.045f), 0.0355f, 0.006f, 16, E(90f, 0f, 0f), Lens);
            k.Box(new Vector3(0f, -0.012f, -0.045f), new Vector3(0.01f, 0.028f, 0.006f), Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, -0.042f, 0.045f), 0.0355f, 0.006f, 16, E(90f, 0f, 0f), Lens);
            k.Box(new Vector3(0f, -0.012f, 0.045f), new Vector3(0.01f, 0.028f, 0.006f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.012f, -0.08f), new Vector3(0.016f, 0.006f, 0.006f), Quaternion.identity, team);
            k.Make(p.Body, "frame");
            p.Rotors = Rotors(p.Body, new[] { new Vector3(0.115f, 0f, 0.115f), new Vector3(-0.115f, 0f, 0.115f), new Vector3(0.115f, 0f, -0.115f), new Vector3(-0.115f, 0f, -0.115f) }, 0.036f, 3, 0.088f, 0.017f);
            p.CamMount = Mount(p.Body, new Vector3(0f, 0.024f, 0.092f));
        }

        static void Bomb(Parts p, Color team)
        {
            var k = new Kit();
            k.Cyl(new Vector3(0f, -0.012f, 0f), 0.13f, 0.008f, 12, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, 0.022f, 0f), 0.13f, 0.008f, 12, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, 0.005f, 0.1f), 0.006f, 0.034f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.0866f, 0.005f, 0.05f), 0.006f, 0.034f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.0866f, 0.005f, -0.05f), 0.006f, 0.034f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0f, 0.005f, -0.1f), 0.006f, 0.034f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.0866f, 0.005f, -0.05f), 0.006f, 0.034f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.0866f, 0.005f, 0.05f), 0.006f, 0.034f, 6, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0f, 0.005f, 0f), 0.07f, 0.028f, 12, Quaternion.identity, Motor);
            k.Cyl(new Vector3(0f, 0.05f, 0f), 0.085f, 0.045f, 12, Quaternion.identity, Metal);
            k.Cone(new Vector3(0f, 0.0725f, 0f), 0.085f, 0.03f, 12, Quaternion.identity, Metal);
            k.Box(new Vector3(0f, 0.112f, -0.01f), new Vector3(0.1f, 0.05f, 0.18f), Quaternion.identity, Pack);
            k.Box(new Vector3(0f, 0.112f, -0.01f), new Vector3(0.104f, 0.054f, 0.02f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.14f, -0.01f), new Vector3(0.03f, 0.004f, 0.024f), Quaternion.identity, Metal);
            k.Cyl(new Vector3(0f, 0.15f, 0.07f), 0.005f, 0.07f, 6, Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, 0.188f, 0.07f), 0.034f, 0.012f, 12, Quaternion.identity, Metal);
            k.Cone(new Vector3(0f, 0.194f, 0.07f), 0.034f, 0.008f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.07f, 0.09f, -0.09f), 0.004f, 0.09f, 6, E(-15f, 0f, 20f), Carbon);
            k.Cyl(new Vector3(0.086f, 0.133f, -0.102f), 0.006f, 0.02f, 6, E(-15f, 0f, 20f), Lens);
            k.Cyl(new Vector3(-0.07f, 0.09f, -0.09f), 0.004f, 0.09f, 6, E(-15f, 0f, -20f), Carbon);
            k.Cyl(new Vector3(-0.086f, 0.133f, -0.102f), 0.006f, 0.02f, 6, E(-15f, 0f, -20f), Lens);
            k.Cyl(new Vector3(0.13f, 0f, 0.2252f), 0.014f, 0.34f, 8, E(90f, 30f, 0f), Carbon);
            k.Cyl(new Vector3(0.075f, 0f, 0.1299f), 0.022f, 0.05f, 8, E(90f, 30f, 0f), Metal);
            k.Box(new Vector3(0.125f, 0f, 0.2165f), new Vector3(0.034f, 0.016f, 0.06f), E(0f, 30f, 0f), Lens);
            k.Box(new Vector3(0.21f, -0.004f, 0.3637f), new Vector3(0.05f, 0.012f, 0.05f), E(0f, 30f, 0f), Carbon);
            k.Cyl(new Vector3(0.21f, 0.012f, 0.3637f), 0.026f, 0.014f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.21f, 0.032f, 0.3637f), 0.03f, 0.026f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(0.21f, 0.05f, 0.3637f), 0.007f, 0.01f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(0.21f, -0.014f, 0.3637f), new Vector3(0.014f, 0.006f, 0.014f), E(0f, 30f, 0f), Lens);
            k.Cyl(new Vector3(0.26f, 0f, 0f), 0.014f, 0.34f, 8, E(90f, 90f, 0f), Carbon);
            k.Cyl(new Vector3(0.15f, 0f, 0f), 0.022f, 0.05f, 8, E(90f, 90f, 0f), Metal);
            k.Box(new Vector3(0.25f, 0f, 0f), new Vector3(0.034f, 0.016f, 0.06f), E(0f, 90f, 0f), Lens);
            k.Box(new Vector3(0.42f, -0.004f, 0f), new Vector3(0.05f, 0.012f, 0.05f), E(0f, 90f, 0f), Carbon);
            k.Cyl(new Vector3(0.42f, 0.012f, 0f), 0.026f, 0.014f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.42f, 0.032f, 0f), 0.03f, 0.026f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(0.42f, 0.05f, 0f), 0.007f, 0.01f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(0.42f, -0.014f, 0f), new Vector3(0.014f, 0.006f, 0.014f), E(0f, 90f, 0f), Lens);
            k.Cyl(new Vector3(0.13f, 0f, -0.2252f), 0.014f, 0.34f, 8, E(90f, 150f, 0f), Carbon);
            k.Cyl(new Vector3(0.075f, 0f, -0.1299f), 0.022f, 0.05f, 8, E(90f, 150f, 0f), Metal);
            k.Box(new Vector3(0.125f, 0f, -0.2165f), new Vector3(0.034f, 0.016f, 0.06f), E(0f, 150f, 0f), Lens);
            k.Box(new Vector3(0.21f, -0.004f, -0.3637f), new Vector3(0.05f, 0.012f, 0.05f), E(0f, 150f, 0f), Carbon);
            k.Cyl(new Vector3(0.21f, 0.012f, -0.3637f), 0.026f, 0.014f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.21f, 0.032f, -0.3637f), 0.03f, 0.026f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(0.21f, 0.05f, -0.3637f), 0.007f, 0.01f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(0.21f, -0.014f, -0.3637f), new Vector3(0.014f, 0.006f, 0.014f), E(0f, 150f, 0f), team);
            k.Cyl(new Vector3(-0.13f, 0f, -0.2252f), 0.014f, 0.34f, 8, E(90f, 210f, 0f), Carbon);
            k.Cyl(new Vector3(-0.075f, 0f, -0.1299f), 0.022f, 0.05f, 8, E(90f, 210f, 0f), Metal);
            k.Box(new Vector3(-0.125f, 0f, -0.2165f), new Vector3(0.034f, 0.016f, 0.06f), E(0f, 210f, 0f), Lens);
            k.Box(new Vector3(-0.21f, -0.004f, -0.3637f), new Vector3(0.05f, 0.012f, 0.05f), E(0f, 210f, 0f), Carbon);
            k.Cyl(new Vector3(-0.21f, 0.012f, -0.3637f), 0.026f, 0.014f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.21f, 0.032f, -0.3637f), 0.03f, 0.026f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(-0.21f, 0.05f, -0.3637f), 0.007f, 0.01f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(-0.21f, -0.014f, -0.3637f), new Vector3(0.014f, 0.006f, 0.014f), E(0f, 210f, 0f), team);
            k.Cyl(new Vector3(-0.26f, 0f, 0f), 0.014f, 0.34f, 8, E(90f, 270f, 0f), Carbon);
            k.Cyl(new Vector3(-0.15f, 0f, 0f), 0.022f, 0.05f, 8, E(90f, 270f, 0f), Metal);
            k.Box(new Vector3(-0.25f, 0f, 0f), new Vector3(0.034f, 0.016f, 0.06f), E(0f, 270f, 0f), Lens);
            k.Box(new Vector3(-0.42f, -0.004f, 0f), new Vector3(0.05f, 0.012f, 0.05f), E(0f, 270f, 0f), Carbon);
            k.Cyl(new Vector3(-0.42f, 0.012f, 0f), 0.026f, 0.014f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.42f, 0.032f, 0f), 0.03f, 0.026f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(-0.42f, 0.05f, 0f), 0.007f, 0.01f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(-0.42f, -0.014f, 0f), new Vector3(0.014f, 0.006f, 0.014f), E(0f, 270f, 0f), Lens);
            k.Cyl(new Vector3(-0.13f, 0f, 0.2252f), 0.014f, 0.34f, 8, E(90f, 330f, 0f), Carbon);
            k.Cyl(new Vector3(-0.075f, 0f, 0.1299f), 0.022f, 0.05f, 8, E(90f, 330f, 0f), Metal);
            k.Box(new Vector3(-0.125f, 0f, 0.2165f), new Vector3(0.034f, 0.016f, 0.06f), E(0f, 330f, 0f), Lens);
            k.Box(new Vector3(-0.21f, -0.004f, 0.3637f), new Vector3(0.05f, 0.012f, 0.05f), E(0f, 330f, 0f), Carbon);
            k.Cyl(new Vector3(-0.21f, 0.012f, 0.3637f), 0.026f, 0.014f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.21f, 0.032f, 0.3637f), 0.03f, 0.026f, 14, Quaternion.identity, Motor);
            k.Cyl(new Vector3(-0.21f, 0.05f, 0.3637f), 0.007f, 0.01f, 6, Quaternion.identity, Metal);
            k.Box(new Vector3(-0.21f, -0.014f, 0.3637f), new Vector3(0.014f, 0.006f, 0.014f), E(0f, 330f, 0f), Lens);
            k.Cyl(new Vector3(0.129f, -0.11f, 0.11f), 0.009f, 0.2f, 6, E(0f, 0f, -12f), Carbon);
            k.Cyl(new Vector3(0.129f, -0.11f, -0.11f), 0.009f, 0.2f, 6, E(0f, 0f, -12f), Carbon);
            k.Cyl(new Vector3(0.15f, -0.212f, 0f), 0.011f, 0.38f, 6, E(90f, 0f, 0f), Carbon);
            k.Cyl(new Vector3(0.15f, -0.212f, 0.19f), 0.014f, 0.02f, 8, E(90f, 0f, 0f), Lens);
            k.Cyl(new Vector3(0.15f, -0.212f, -0.19f), 0.014f, 0.02f, 8, E(90f, 0f, 0f), Lens);
            k.Cyl(new Vector3(0.129f, -0.11f, 0f), 0.006f, 0.22f, 6, E(90f, 0f, 0f), Carbon);
            k.Cyl(new Vector3(-0.129f, -0.11f, 0.11f), 0.009f, 0.2f, 6, E(0f, 0f, 12f), Carbon);
            k.Cyl(new Vector3(-0.129f, -0.11f, -0.11f), 0.009f, 0.2f, 6, E(0f, 0f, 12f), Carbon);
            k.Cyl(new Vector3(-0.15f, -0.212f, 0f), 0.011f, 0.38f, 6, E(90f, 0f, 0f), Carbon);
            k.Cyl(new Vector3(-0.15f, -0.212f, 0.19f), 0.014f, 0.02f, 8, E(90f, 0f, 0f), Lens);
            k.Cyl(new Vector3(-0.15f, -0.212f, -0.19f), 0.014f, 0.02f, 8, E(90f, 0f, 0f), Lens);
            k.Cyl(new Vector3(-0.129f, -0.11f, 0f), 0.006f, 0.22f, 6, E(90f, 0f, 0f), Carbon);
            k.Box(new Vector3(0f, -0.04f, 0f), new Vector3(0.2f, 0.014f, 0.05f), Quaternion.identity, Metal);
            k.Box(new Vector3(0f, -0.028f, -0.03f), new Vector3(0.04f, 0.02f, 0.02f), Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.07f, -0.052f, 0f), new Vector3(0.008f, 0.012f, 0.012f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, -0.052f, 0f), new Vector3(0.008f, 0.012f, 0.012f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0.07f, -0.052f, 0f), new Vector3(0.008f, 0.012f, 0.012f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, -0.025f, 0.14f), new Vector3(0.02f, 0.02f, 0.02f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, -0.045f, 0.145f), new Vector3(0.04f, 0.034f, 0.034f), Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, -0.045f, 0.164f), 0.011f, 0.006f, 12, E(90f, 0f, 0f), Lens);
            k.Make(p.Body, "frame");
            var rack = new GameObject("bombs").transform; rack.SetParent(p.Body, false);
            var bombs = new List<Transform>();
            var b0 = new Kit();
            b0.Cyl(new Vector3(-0.07f, -0.125f, 0f), 0.03f, 0.1f, 12, Quaternion.identity, Olive);
            b0.Cone(new Vector3(-0.07f, -0.175f, 0f), 0.03f, 0.045f, 12, E(180f, 0f, 0f), Olive);
            b0.Cyl(new Vector3(-0.07f, -0.2205f, 0f), 0.006f, 0.012f, 6, Quaternion.identity, Metal);
            b0.Cyl(new Vector3(-0.07f, -0.14f, 0f), 0.0305f, 0.008f, 12, Quaternion.identity, Tan);
            b0.Cyl(new Vector3(-0.07f, -0.065f, 0f), 0.018f, 0.03f, 10, Quaternion.identity, Olive);
            b0.Box(new Vector3(-0.0544f, -0.068f, 0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 45f, 0f), Metal);
            b0.Box(new Vector3(-0.0544f, -0.068f, -0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 135f, 0f), Metal);
            b0.Box(new Vector3(-0.0856f, -0.068f, -0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 225f, 0f), Metal);
            b0.Box(new Vector3(-0.0856f, -0.068f, 0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 315f, 0f), Metal);
            bombs.Add(b0.Make(rack, "bomb 1"));
            var b1 = new Kit();
            b1.Cyl(new Vector3(0f, -0.125f, 0f), 0.03f, 0.1f, 12, Quaternion.identity, Olive);
            b1.Cone(new Vector3(0f, -0.175f, 0f), 0.03f, 0.045f, 12, E(180f, 0f, 0f), Olive);
            b1.Cyl(new Vector3(0f, -0.2205f, 0f), 0.006f, 0.012f, 6, Quaternion.identity, Metal);
            b1.Cyl(new Vector3(0f, -0.14f, 0f), 0.0305f, 0.008f, 12, Quaternion.identity, Tan);
            b1.Cyl(new Vector3(0f, -0.065f, 0f), 0.018f, 0.03f, 10, Quaternion.identity, Olive);
            b1.Box(new Vector3(0.0156f, -0.068f, 0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 45f, 0f), Metal);
            b1.Box(new Vector3(0.0156f, -0.068f, -0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 135f, 0f), Metal);
            b1.Box(new Vector3(-0.0156f, -0.068f, -0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 225f, 0f), Metal);
            b1.Box(new Vector3(-0.0156f, -0.068f, 0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 315f, 0f), Metal);
            bombs.Add(b1.Make(rack, "bomb 2"));
            var b2 = new Kit();
            b2.Cyl(new Vector3(0.07f, -0.125f, 0f), 0.03f, 0.1f, 12, Quaternion.identity, Olive);
            b2.Cone(new Vector3(0.07f, -0.175f, 0f), 0.03f, 0.045f, 12, E(180f, 0f, 0f), Olive);
            b2.Cyl(new Vector3(0.07f, -0.2205f, 0f), 0.006f, 0.012f, 6, Quaternion.identity, Metal);
            b2.Cyl(new Vector3(0.07f, -0.14f, 0f), 0.0305f, 0.008f, 12, Quaternion.identity, Tan);
            b2.Cyl(new Vector3(0.07f, -0.065f, 0f), 0.018f, 0.03f, 10, Quaternion.identity, Olive);
            b2.Box(new Vector3(0.0856f, -0.068f, 0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 45f, 0f), Metal);
            b2.Box(new Vector3(0.0856f, -0.068f, -0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 135f, 0f), Metal);
            b2.Box(new Vector3(0.0544f, -0.068f, -0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 225f, 0f), Metal);
            b2.Box(new Vector3(0.0544f, -0.068f, 0.0156f), new Vector3(0.003f, 0.04f, 0.022f), E(0f, 315f, 0f), Metal);
            bombs.Add(b2.Make(rack, "bomb 3"));
            p.Payload = rack.gameObject; p.Bombs = bombs.ToArray();
            p.Rotors = Rotors(p.Body, new[] { new Vector3(0.21f, 0f, 0.3637f), new Vector3(0.42f, 0f, 0f), new Vector3(0.21f, 0f, -0.3637f), new Vector3(-0.21f, 0f, -0.3637f), new Vector3(-0.42f, 0f, 0f), new Vector3(-0.21f, 0f, 0.3637f) }, 0.045f, 2, 0.2f, 0.032f);
            p.CamMount = Mount(p.Body, new Vector3(0f, -0.045f, 0.17f));
        }

        static void Recon(Parts p, Color team)
        {
            var k = new Kit();
            k.Box(new Vector3(0f, 0f, -0.01f), new Vector3(0.09f, 0.055f, 0.17f), Quaternion.identity, Metal);
            k.Box(new Vector3(0f, 0.032f, -0.015f), new Vector3(0.075f, 0.012f, 0.14f), Quaternion.identity, Metal);
            k.Box(new Vector3(0f, 0.04f, -0.05f), new Vector3(0.06f, 0.006f, 0.06f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, 0.002f, 0.085f), new Vector3(0.074f, 0.044f, 0.04f), E(-18f, 0f, 0f), Metal);
            k.Cyl(new Vector3(0f, 0.042f, 0.03f), 0.016f, 0.01f, 12, Quaternion.identity, PropBlack);
            k.Box(new Vector3(0.0455f, 0f, -0.03f), new Vector3(0.002f, 0.02f, 0.06f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0.018f, 0.008f, 0.106f), new Vector3(0.012f, 0.012f, 0.006f), E(-18f, 0f, 0f), Lens);
            k.Box(new Vector3(0.018f, 0.006f, -0.096f), new Vector3(0.012f, 0.012f, 0.004f), Quaternion.identity, Lens);
            k.Box(new Vector3(0.03f, -0.028f, -0.02f), new Vector3(0.012f, 0.004f, 0.012f), Quaternion.identity, Lens);
            k.Box(new Vector3(-0.0455f, 0f, -0.03f), new Vector3(0.002f, 0.02f, 0.06f), Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.018f, 0.008f, 0.106f), new Vector3(0.012f, 0.012f, 0.006f), E(-18f, 0f, 0f), Lens);
            k.Box(new Vector3(-0.018f, 0.006f, -0.096f), new Vector3(0.012f, 0.012f, 0.004f), Quaternion.identity, Lens);
            k.Box(new Vector3(-0.03f, -0.028f, -0.02f), new Vector3(0.012f, 0.004f, 0.012f), Quaternion.identity, Lens);
            k.Box(new Vector3(0f, -0.018f, -0.097f), new Vector3(0.03f, 0.006f, 0.004f), Quaternion.identity, team);
            k.Cyl(new Vector3(0.045f, 0.0048f, 0.045f), 0.009f, 0.03f, 8, Quaternion.identity, Carbon);
            k.Box(new Vector3(0.0975f, 0.0084f, 0.0725f), new Vector3(0.02f, 0.014f, 0.1188f), E(-3.476f, 62.354f, 0f), Metal);
            k.Cyl(new Vector3(0.15f, 0.018f, 0.1f), 0.016f, 0.012f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.15f, 0.03f, 0.1f), 0.0135f, 0.016f, 12, Quaternion.identity, Carbon);
            k.Box(new Vector3(0.15f, -0.014f, 0.1f), new Vector3(0.008f, 0.038f, 0.008f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0.15f, 0.006f, 0.114f), new Vector3(0.008f, 0.005f, 0.005f), Quaternion.identity, team);
            k.Cyl(new Vector3(-0.045f, 0.0048f, 0.045f), 0.009f, 0.03f, 8, Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.0975f, 0.0084f, 0.0725f), new Vector3(0.02f, 0.014f, 0.1188f), E(-3.476f, -62.354f, 0f), Metal);
            k.Cyl(new Vector3(-0.15f, 0.018f, 0.1f), 0.016f, 0.012f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.15f, 0.03f, 0.1f), 0.0135f, 0.016f, 12, Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.15f, -0.014f, 0.1f), new Vector3(0.008f, 0.038f, 0.008f), Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.15f, 0.006f, 0.114f), new Vector3(0.008f, 0.005f, 0.005f), Quaternion.identity, team);
            k.Cyl(new Vector3(0.045f, 0.0128f, -0.045f), 0.009f, 0.03f, 8, Quaternion.identity, Carbon);
            k.Box(new Vector3(0.09f, 0.0224f, -0.0725f), new Vector3(0.02f, 0.014f, 0.1072f), E(-10.3168f, 121.4296f, 0f), Metal);
            k.Cyl(new Vector3(0.135f, 0.038f, -0.1f), 0.016f, 0.012f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(0.135f, 0.05f, -0.1f), 0.0135f, 0.016f, 12, Quaternion.identity, Carbon);
            k.Box(new Vector3(0.135f, 0.026f, -0.114f), new Vector3(0.008f, 0.005f, 0.005f), Quaternion.identity, Lens);
            k.Cyl(new Vector3(-0.045f, 0.0128f, -0.045f), 0.009f, 0.03f, 8, Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.09f, 0.0224f, -0.0725f), new Vector3(0.02f, 0.014f, 0.1072f), E(-10.3168f, -121.4296f, 0f), Metal);
            k.Cyl(new Vector3(-0.135f, 0.038f, -0.1f), 0.016f, 0.012f, 12, Quaternion.identity, Metal);
            k.Cyl(new Vector3(-0.135f, 0.05f, -0.1f), 0.0135f, 0.016f, 12, Quaternion.identity, Carbon);
            k.Box(new Vector3(-0.135f, 0.026f, -0.114f), new Vector3(0.008f, 0.005f, 0.005f), Quaternion.identity, Lens);
            k.Box(new Vector3(0f, -0.034f, -0.06f), new Vector3(0.05f, 0.012f, 0.03f), Quaternion.identity, Carbon);
            k.Box(new Vector3(0f, -0.032f, 0.075f), new Vector3(0.026f, 0.012f, 0.02f), Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, -0.04f, 0.075f), 0.006f, 0.012f, 8, Quaternion.identity, Metal);
            k.Box(new Vector3(0f, -0.047f, 0.075f), new Vector3(0.048f, 0.004f, 0.012f), Quaternion.identity, Metal);
            k.Box(new Vector3(0.022f, -0.06f, 0.08f), new Vector3(0.004f, 0.026f, 0.012f), Quaternion.identity, Metal);
            k.Box(new Vector3(-0.022f, -0.06f, 0.08f), new Vector3(0.004f, 0.026f, 0.012f), Quaternion.identity, Metal);
            k.Box(new Vector3(0f, -0.062f, 0.085f), new Vector3(0.036f, 0.028f, 0.032f), Quaternion.identity, Carbon);
            k.Cyl(new Vector3(0f, -0.062f, 0.103f), 0.0115f, 0.006f, 14, E(90f, 0f, 0f), Metal);
            k.Cyl(new Vector3(0f, -0.062f, 0.106f), 0.0085f, 0.002f, 14, E(90f, 0f, 0f), Lens);
            k.Make(p.Body, "frame");
            p.Rotors = Rotors(p.Body, new[] { new Vector3(0.15f, 0.012f, 0.1f), new Vector3(-0.15f, 0.012f, 0.1f), new Vector3(0.135f, 0.032f, -0.1f), new Vector3(-0.135f, 0.032f, -0.1f) }, 0.028f, 2, 0.12f, 0.016f);
            p.CamMount = Mount(p.Body, new Vector3(0f, -0.062f, 0.11f));
        }
        // END GENERATED

        // ------------------------------------------------------------------ helpers
        static Quaternion E(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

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
                    // Tapered blade: a wide root and a narrower tip, both pitched 12 degrees.
                    var rot = Quaternion.Euler(0f, i * 360f / blades + 20f, 0f);
                    k.Box(rot * new Vector3(0f, 0f, length * 0.225f), new Vector3(width, 0.002f, length * 0.45f), rot * Quaternion.Euler(0f, 0f, 12f), PropBlack);
                    k.Box(rot * new Vector3(0f, 0f, length * 0.725f), new Vector3(width * 0.62f, 0.002f, length * 0.55f), rot * Quaternion.Euler(0f, 0f, 12f), PropBlack);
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
