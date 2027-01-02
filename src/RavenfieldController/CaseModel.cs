// The empty cases our guns throw out: what each gun fires, in real sizes, and their shape. The game's own are black blocks a few times too big
// (gun lab on the laptop, .510). No Unity in here (tests/GunKitTests.cs); Cases.cs hangs them on the game's particles.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal sealed class CaseSpec
    {
        public float Length, Width, Neck, Shoulder;      // metres; Neck: width in front of the shoulder, Shoulder: where it starts, as a part of the length
        public bool Hull, Steel;                         // a shotgun's red plastic on a brass base; a Russian steel case
        public CaseSpec(float length, float width, float neck = 0f, float shoulder = 1f) { Length = length / 1000f; Width = width / 1000f; Neck = (neck > 0f ? neck : width) / 1000f; Shoulder = shoulder; }
    }

    internal static class CaseModel
    {
        static readonly CaseSpec c556 = new CaseSpec(45f, 9.6f, 6.4f, 0.80f), c762 = new CaseSpec(51f, 11.9f, 8.7f, 0.77f), c50 = new CaseSpec(99f, 20.4f, 14.2f, 0.77f), c9 = new CaseSpec(19f, 9.9f), c32 = new CaseSpec(17f, 8.5f),
            c545 = new CaseSpec(40f, 10f, 6.3f, 0.77f) { Steel = true }, c54 = new CaseSpec(54f, 13.5f, 8.5f, 0.72f) { Steel = true }, c39 = new CaseSpec(39f, 11.3f, 8.6f, 0.78f) { Steel = true }, c939 = new CaseSpec(39f, 11.3f, 10f, 0.80f) { Steel = true }, c18 = new CaseSpec(18f, 9.9f) { Steel = true },
            c12 = new CaseSpec(70f, 22f) { Hull = true }, c127 = new CaseSpec(108f, 21.8f, 14f, 0.77f) { Steel = true }, c20 = new CaseSpec(102f, 29.5f, 21f, 0.78f), c23 = new CaseSpec(152f, 34.5f, 24f, 0.78f) { Steel = true };
        static readonly Dictionary<string, CaseSpec> cases = new Dictionary<string, CaseSpec>
        {
            { "m4", c556 }, { "m16", c556 }, { "mk18", c556 }, { "m249", c556 }, { "m21", c762 }, { "m240", c762 }, { "scar", c762 }, { "m24", c762 }, { "m107", c50 }, { "m17", c9 }, { "mp5", c9 }, { "skorpion", c32 },
            { "ak", c545 }, { "svd", c54 }, { "pkm", c54 }, { "rpd", c39 }, { "val", c939 }, { "pm", c18 }, { "m590", c12 }, { "saiga", c12 },
            { "m2", c50 }, { "dshk", c127 }, { "pkb", c54 }, { "pku", c54 }, { "m240b", c762 }, { "m167", c20 }, { "zu23", c23 },      // mounted (MountModel.cs); the launchers bring their own
        };
        // null: launchers, and the M32, whose empty cases stay in the cylinder.
        public static CaseSpec For(string gun) { CaseSpec c; return cases.TryGetValue(gun, out c) ? c : null; }

        // Colors along the texture, and where each lies.
        public static readonly int[][] Colors = { new[] { 196, 158, 84 }, new[] { 122, 104, 78 }, new[] { 150, 38, 32 }, new[] { 44, 38, 30 } };      // brass, lacquered steel, red plastic, the dark inside
        const int Brass = 0, Steel = 1, Red = 2, Dark = 3;
        public static float At(int color) { return (color + 0.5f) / Colors.Length; }

        // Turned around z, the middle at zero, the open end in front. Each band is a ring of flat faces, as our other models are.
        public const int Sides = 8;
        public static void Build(CaseSpec c, out List<float> pos, out List<float> u, out List<int> tris)
        {
            pos = new List<float>(); u = new List<float>(); tris = new List<int>(); float r = c.Width / 2f, n = c.Neck / 2f, l = c.Length; int skin = c.Hull ? Red : c.Steel ? Steel : Brass, foot = c.Steel ? Steel : Brass;
            Band(pos, u, tris, 0f, 0f, r, 0f, foot, l);                                                        // the base
            if (c.Hull) { Band(pos, u, tris, r, 0f, r, 0.25f * l, foot, l); Band(pos, u, tris, r * 0.95f, 0.25f * l, r * 0.95f, l, skin, l); n = r * 0.95f; }
            else
            {
                float s = c.Shoulder * l; Band(pos, u, tris, r, 0f, c.Shoulder < 1f ? r * 0.95f : n, s, skin, l);
                if (c.Shoulder < 1f) { Band(pos, u, tris, r * 0.95f, s, n, s + 0.07f * l, skin, l); Band(pos, u, tris, n, s + 0.07f * l, n, l, skin, l); }
            }
            Band(pos, u, tris, n, l, 0f, l * 0.96f, Dark, l);                                                  // looks hollow
        }
        static void Band(List<float> pos, List<float> u, List<int> tris, float r0, float z0, float r1, float z1, int color, float l)
        {
            for (int i = 0; i < Sides; i++)
            {
                double a = 2 * Math.PI * i / Sides, b = 2 * Math.PI * (i + 1) / Sides; int k = pos.Count / 3;
                Put(pos, r0, a, z0 - l / 2f); Put(pos, r0, b, z0 - l / 2f); Put(pos, r1, b, z1 - l / 2f); Put(pos, r1, a, z1 - l / 2f); for (int j = 0; j < 4; j++) u.Add(At(color));
                if (r0 > 0f) { tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); } if (r1 > 0f) { tris.Add(k); tris.Add(k + 2); tris.Add(k + 3); }      // a disc: one triangle each
            }
        }
        static void Put(List<float> pos, float r, double a, float z) { pos.Add((float)(r * Math.Cos(a))); pos.Add((float)(r * Math.Sin(a))); pos.Add(z); }
    }
}
