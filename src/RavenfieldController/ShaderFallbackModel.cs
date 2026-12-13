// Picks a stand-in for a Workshop material whose shader can't run on this graphics API (0.83.1).
// Workshop bundles built on Windows often hold only DirectX shader code, so on native Linux (OpenGL) those
// materials draw pink or not at all. Pure rules (no Unity): ShaderFix does the reading and swapping.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum ShaderKind { ParticleAdd, ParticleBlend, Multiply, Cutout, TreeLeaves, TreeBark, TerrainGrass, Water, Transparent, Unlit, Opaque, Terrain, Skybox, Leave }

    // How ShaderFix must set the material up after the swap, when the stand-in is the Standard shader.
    internal enum StandardMode { None, Cutout, Fade }

    internal static class ShaderFallbackModel
    {
        // Name of the always-present shader used to hide a material that has no sensible stand-in
        // (drawn with zero alpha, so spawned copies are hidden too).
        public const string HideShader = "Sprites/Default";

        static bool Has(string s, params string[] words)
        {
            foreach (var w in words) if (s.IndexOf(w, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // shaderName: the broken shader's name ("" when unknown). materialName helps when the shader name says nothing
        // (e.g. "Custom/MyShader" on "Bush_Leaves"). hasTintColor: the material has _TintColor (legacy particle shaders).
        public static ShaderKind Classify(string shaderName, string materialName, int renderQueue, bool hasTintColor)
        {
            string s = (shaderName ?? "").ToLowerInvariant(), m = (materialName ?? "").ToLowerInvariant();
            // Terrain trees made with Unity's Tree Creator use these hidden "optimized" shaders (Wooded Hills bushes).
            if (s.StartsWith("hidden/nature/tree creator leaves", StringComparison.Ordinal)) return ShaderKind.TreeLeaves;
            if (s.StartsWith("hidden/nature/tree creator bark", StringComparison.Ordinal)) return ShaderKind.TreeBark;
            // Terrain grass and detail meshes: the terrain engine looks these up by name, and a Workshop bundle's
            // DirectX-only copy can win, turning every grass quad pink (Wooded Hills).
            if (s.StartsWith("hidden/terrainengine/details/", StringComparison.Ordinal)) return ShaderKind.TerrainGrass;
            if (s.StartsWith("hidden/", StringComparison.Ordinal)) return ShaderKind.Leave;   // post effects, terrain internals: not ours
            if (Has(s, "multiply")) return ShaderKind.Multiply;
            // HUD and UI effect shaders in weapon packs (laser dots, sight glows, scope portals) draw as glows.
            if (s.StartsWith("hud/", StringComparison.Ordinal) || s.StartsWith("ui/", StringComparison.Ordinal))
                return Has(s, "add", "light", "glow") ? ShaderKind.ParticleAdd : ShaderKind.ParticleBlend;
            if (Has(s, "skybox")) return ShaderKind.Skybox;
            if (Has(s, "terrain")) return ShaderKind.Terrain;
            if (Has(s, "water", "ocean") || Has(m, "water", "ocean", "lake", "river")) return ShaderKind.Water;
            string both = s + " " + m;
            if (Has(s, "particle") || hasTintColor || Has(both, "muzzle", "tracer", "smoke", "spark", "flare", "trail", "flash", "beam", "/fx", "fx/", "vfx"))
                return Has(s, "add", "glow") || (!Has(s, "blend") && Has(m, "add", "glow")) ? ShaderKind.ParticleAdd : ShaderKind.ParticleBlend;
            if (Has(both, "leaf", "leaves", "foliage", "grass", "bush", "vegetation", "plant", "cutout", "alphatest", "alpha test", "fern", "shrub") || (renderQueue >= 2450 && renderQueue < 2500))
                return ShaderKind.Cutout;
            if (Has(s, "transparent", "fade", "glass") || renderQueue >= 2500) return ShaderKind.Transparent;
            if (Has(s, "unlit")) return ShaderKind.Unlit;
            return ShaderKind.Opaque;
        }

        // Stand-ins to try, best first. ShaderFix uses the first one this build has and can run. The same-named shader
        // (the game's own Linux copy) is always tried before these. Empty: leave the material alone.
        public static string[] Candidates(ShaderKind k)
        {
            switch (k)
            {
                case ShaderKind.ParticleAdd:
                    return new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Legacy Shaders/Particles/Additive (Soft)" };
                case ShaderKind.ParticleBlend:
                    return new[] { "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Mobile/Particles/Alpha Blended", "Legacy Shaders/Particles/Alpha Blended Premultiply", "Sprites/Default" };
                case ShaderKind.Multiply:
                    return new[] { "Legacy Shaders/Particles/Multiply", "Particles/Multiply", "Mobile/Particles/Multiply", "Projector/Multiply" };
                case ShaderKind.TreeLeaves:
                    return new[] { "Nature/Tree Creator Leaves Fast", "Legacy Shaders/Transparent/Cutout/Diffuse", "Legacy Shaders/Transparent/Cutout/VertexLit", "Unlit/Transparent Cutout", "Standard" };
                case ShaderKind.TerrainGrass:
                    return new[] { "Legacy Shaders/Transparent/Cutout/Diffuse", "Legacy Shaders/Transparent/Cutout/VertexLit", "Unlit/Transparent Cutout", "Standard" };
                case ShaderKind.TreeBark:
                    return new[] { "Nature/Tree Creator Bark", "Legacy Shaders/Diffuse", "Standard" };
                case ShaderKind.Cutout:
                    return new[] { "Legacy Shaders/Transparent/Cutout/Diffuse", "Legacy Shaders/Transparent/Cutout/VertexLit", "Unlit/Transparent Cutout", "Standard" };
                case ShaderKind.Water:
                    return new[] { "Legacy Shaders/Transparent/Specular", "Legacy Shaders/Transparent/Diffuse", "Unlit/Transparent", "Standard", "Sprites/Default" };
                case ShaderKind.Transparent:
                    return new[] { "Legacy Shaders/Transparent/Diffuse", "Unlit/Transparent", "Standard", "Sprites/Default" };
                case ShaderKind.Unlit:
                    return new[] { "Unlit/Texture", "Unlit/Color", "Standard", "Legacy Shaders/Diffuse" };
                case ShaderKind.Opaque:
                    return new[] { "Standard", "Legacy Shaders/Diffuse", "Legacy Shaders/VertexLit" };
                case ShaderKind.Terrain:
                    return new[] { "Nature/Terrain/Standard", "Nature/Terrain/Diffuse" };
                case ShaderKind.Skybox:
                    return new[] { "Skybox/Procedural", "Skybox/6 Sided", "Skybox/Cubemap" };
                default:
                    return new string[0];
            }
        }

        // True when a material of this kind should be hidden rather than left pink when no stand-in exists.
        // Additive effects drawn with an alpha-blended shader show as black boxes, so they are hidden too.
        public static bool HideWhenUnmatched(ShaderKind k)
        {
            return k == ShaderKind.ParticleAdd || k == ShaderKind.ParticleBlend || k == ShaderKind.Multiply || k == ShaderKind.Cutout || k == ShaderKind.TreeLeaves || k == ShaderKind.TerrainGrass || k == ShaderKind.Transparent || k == ShaderKind.Water;
        }

        // Standard needs its blend mode set up by hand when it stands in for see-through materials.
        public static StandardMode StandardSetup(ShaderKind k)
        {
            if (k == ShaderKind.Cutout || k == ShaderKind.TreeLeaves || k == ShaderKind.TerrainGrass) return StandardMode.Cutout;
            if (k == ShaderKind.Water || k == ShaderKind.Transparent || k == ShaderKind.ParticleBlend) return StandardMode.Fade;
            return StandardMode.None;
        }

        // A game-supplied water shader beats the generic stand-ins (Ravenfield's own water, if this build has one).
        public static bool IsWaterShaderName(string name)
        {
            var s = (name ?? "").ToLowerInvariant();
            return s.IndexOf("water", StringComparison.Ordinal) >= 0 && !s.StartsWith("hidden/", StringComparison.Ordinal);
        }

        // One log line per swap: "[Shaders] Wooded Hills: 'Bush01' 'Nature/Leaves' (DirectX only) -> 'Legacy Shaders/...'".
        public static string Describe(string source, string material, string oldShader, string newShader, bool hidden)
        {
            string from = string.IsNullOrEmpty(oldShader) ? "(missing shader)" : "'" + oldShader + "'";
            string to = hidden ? "hidden (no stand-in)" : newShader == oldShader ? "game's own '" + newShader + "'" : "'" + newShader + "'";
            return (string.IsNullOrEmpty(source) ? "?" : source) + ": '" + material + "' " + from + " -> " + to;
        }

        // Summary per source, e.g. "Vanilla+: 12 swapped, 2 hidden".
        public static List<string> Summary(IEnumerable<KeyValuePair<string, bool>> swaps)
        {
            var order = new List<string>();
            var sw = new Dictionary<string, int>(); var hid = new Dictionary<string, int>();
            foreach (var p in swaps)
            {
                string k = string.IsNullOrEmpty(p.Key) ? "?" : p.Key;
                if (!sw.ContainsKey(k)) { order.Add(k); sw[k] = 0; hid[k] = 0; }
                if (p.Value) hid[k]++; else sw[k]++;
            }
            var lines = new List<string>();
            foreach (var k in order) lines.Add(k + ": " + sw[k] + " swapped, " + hid[k] + " hidden");
            return lines;
        }
    }
}
