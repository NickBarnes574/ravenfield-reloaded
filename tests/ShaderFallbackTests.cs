// Workshop shader fallback rules (ShaderFallbackModel.cs).
using System;
using System.Collections.Generic;
using RavenfieldController;

static class ShaderFallbackTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        Eq(ShaderKind.ParticleAdd, ShaderFallbackModel.Classify("Legacy Shaders/Particles/Additive", "Muzzle", 3000, true), "additive particle");
        Eq(ShaderKind.ParticleBlend, ShaderFallbackModel.Classify("Particles/Alpha Blended", "Smoke", 3000, true), "blended particle");
        Eq(ShaderKind.ParticleAdd, ShaderFallbackModel.Classify("Custom/FX", "MuzzleFlash_Add", 3000, false), "custom fx named additive");
        Eq(ShaderKind.ParticleBlend, ShaderFallbackModel.Classify("Custom/Thing", "TracerStreak", 3000, false), "tracer by material name");
        Eq(ShaderKind.Cutout, ShaderFallbackModel.Classify("Nature/Tree Creator Leaves", "Bush01", 2450, false), "bush leaves");
        Eq(ShaderKind.Cutout, ShaderFallbackModel.Classify("Custom/Vegetation", "Grass", 2000, false), "vegetation");
        Eq(ShaderKind.Cutout, ShaderFallbackModel.Classify("Custom/Mystery", "Mat", 2450, false), "alpha-test queue");
        Eq(ShaderKind.Water, ShaderFallbackModel.Classify("FX/Water4", "Ocean", 3000, false), "water shader beats fx words");
        Eq(ShaderKind.Water, ShaderFallbackModel.Classify("Custom/Surface", "LakeSurface", 3000, false), "water by material name");
        Eq(ShaderKind.Transparent, ShaderFallbackModel.Classify("Custom/Glass", "Window", 3000, false), "glass");
        Eq(ShaderKind.Unlit, ShaderFallbackModel.Classify("Unlit/Texture", "Sign", 2000, false), "unlit");
        Eq(ShaderKind.Opaque, ShaderFallbackModel.Classify("Standard", "Rifle_Body", 2000, false), "opaque gun");
        Eq(ShaderKind.Opaque, ShaderFallbackModel.Classify("", "Crate", -1, false), "missing shader");
        Eq(ShaderKind.Terrain, ShaderFallbackModel.Classify("Nature/Terrain/Standard", "Terrain", 2000, false), "terrain");
        Eq(ShaderKind.Skybox, ShaderFallbackModel.Classify("Skybox/Procedural", "Sky", 1000, false), "skybox");
        Eq(ShaderKind.TreeLeaves, ShaderFallbackModel.Classify("Hidden/Nature/Tree Creator Leaves Optimized", "Optimized Leaf Material", 2000, false), "tree creator leaves");
        Eq(ShaderKind.TreeBark, ShaderFallbackModel.Classify("Hidden/Nature/Tree Creator Bark Optimized", "Optimized Bark Material", 2000, false), "tree creator bark");
        Eq(StandardMode.Cutout, ShaderFallbackModel.StandardSetup(ShaderKind.TreeLeaves), "tree leaves cut out");
        Eq(ShaderKind.TerrainGrass, ShaderFallbackModel.Classify("Hidden/TerrainEngine/Details/WavingDoublePass", "Hidden/TerrainEngine/Details/WavingDoublePass", 2450, false), "terrain grass");
        Eq(ShaderKind.TerrainGrass, ShaderFallbackModel.Classify("Hidden/TerrainEngine/Details/BillboardWavingDoublePass", "x", 2450, false), "terrain billboard grass");
        Eq(true, ShaderFallbackModel.HideWhenUnmatched(ShaderKind.TerrainGrass), "unmatched grass hidden");
        Eq(ShaderKind.Leave, ShaderFallbackModel.Classify("Hidden/TerrainEngine/Splatmap/Standard-BaseGen", "x", 2000, false), "terrain base map generator left");
        Eq(ShaderKind.Multiply, ShaderFallbackModel.Classify("Custom/Multiply No Soft", "Decal", 3000, false), "multiply");
        Eq(ShaderKind.ParticleAdd, ShaderFallbackModel.Classify("HUD/Light Always Visible", "LaserDot", 3000, false), "hud light glows");
        Eq(ShaderKind.ParticleAdd, ShaderFallbackModel.Classify("UI/Addivite Maskable", "Reticle", 3000, false), "ui additive (author's spelling)");
        Eq(ShaderKind.ParticleBlend, ShaderFallbackModel.Classify("HUD/Portal", "Scope", 3000, false), "hud portal blends");
        Eq(ShaderKind.Transparent, ShaderFallbackModel.Classify("Custom/Transparent Double Sided VertexLit", "Glass", 3000, false), "double sided transparent");
        Eq(ShaderKind.Leave, ShaderFallbackModel.Classify("Hidden/PostProcessing/Uber", "Uber", 2000, false), "hidden shaders left alone");
        Eq("Legacy Shaders/Particles/Additive", ShaderFallbackModel.Candidates(ShaderKind.ParticleAdd)[0], "additive first choice");
        Eq(false, Array.IndexOf(ShaderFallbackModel.Candidates(ShaderKind.ParticleAdd), "Sprites/Default") >= 0, "additive never alpha-blended (black boxes)");
        Eq(0, ShaderFallbackModel.Candidates(ShaderKind.Leave).Length, "leave has no candidates");
        foreach (ShaderKind k in Enum.GetValues(typeof(ShaderKind)))
            if (k != ShaderKind.Leave) Eq(true, ShaderFallbackModel.Candidates(k).Length > 0, "candidates for " + k);
        Eq(true, ShaderFallbackModel.HideWhenUnmatched(ShaderKind.ParticleAdd), "unmatched effect hidden");
        Eq(false, ShaderFallbackModel.HideWhenUnmatched(ShaderKind.Opaque), "unmatched solid left visible");
        Eq(false, ShaderFallbackModel.HideWhenUnmatched(ShaderKind.Terrain), "unmatched terrain left visible");
        Eq(StandardMode.Cutout, ShaderFallbackModel.StandardSetup(ShaderKind.Cutout), "standard cutout");
        Eq(StandardMode.Fade, ShaderFallbackModel.StandardSetup(ShaderKind.Water), "standard fade for water");
        Eq(StandardMode.None, ShaderFallbackModel.StandardSetup(ShaderKind.Opaque), "standard opaque");
        Eq(true, ShaderFallbackModel.IsWaterShaderName("Ravenfield/Water"), "water shader name");
        Eq(false, ShaderFallbackModel.IsWaterShaderName("Hidden/WaterMask"), "hidden water skipped");
        Eq("Vanilla+: 'Muzzle' 'Particles/Additive' -> 'Legacy Shaders/Particles/Additive'",
           ShaderFallbackModel.Describe("Vanilla+", "Muzzle", "Particles/Additive", "Legacy Shaders/Particles/Additive", false), "describe swap");
        Eq("map x: 'Bush' 'Leaves' -> game's own 'Leaves'", ShaderFallbackModel.Describe("map x", "Bush", "Leaves", "Leaves", false), "describe same-name");
        Eq("map x: 'Bush' (missing shader) -> hidden (no stand-in)", ShaderFallbackModel.Describe("map x", "Bush", "", "Sprites/Default", true), "describe hide");
        var s = ShaderFallbackModel.Summary(new[] { new KeyValuePair<string, bool>("A", false), new KeyValuePair<string, bool>("B", true), new KeyValuePair<string, bool>("A", true), new KeyValuePair<string, bool>("A", false) });
        Eq(2, s.Count, "summary rows");
        Eq("A: 2 swapped, 1 hidden", s[0], "summary A");
        Eq("B: 0 swapped, 1 hidden", s[1], "summary B");
        Console.WriteLine("ShaderFallback: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
