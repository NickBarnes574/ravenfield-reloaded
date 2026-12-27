// Depth, motion and title font rules (DepthModel.cs). With DEPTH_PNG=<file> also draws a sample with the real geometry.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;

static class DepthTests
{
    static int run, failed;
    static void Check(bool ok, string what) { run++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }
    static bool Near(float a, float b) => Math.Abs(a - b) < 1e-3f;

    public static int Run()
    {
        // Atlas: solid middle and straight edges, round corners, repeated padding, no light below the top corners.
        int F = DepthModel.FillX, P = DepthModel.Pad, T = DepthModel.Tile;
        Check(DepthModel.Pixel(F + 32, P + 32) == 1f && DepthModel.Pixel(F + 32, P) == 1f, "fill is solid to its straight edges");
        Check(DepthModel.Pixel(F, P) == 0f, "fill corner is cut");
        Check(DepthModel.Pixel(F + 32, 0) == DepthModel.Pixel(F + 32, P), "edge pixels repeat into the padding");
        Check(DepthModel.Pixel(DepthModel.ShadowX, P + 32) < 0.02f && DepthModel.Pixel(DepthModel.ShadowX + 32, P + 32) == 1f, "shadow fades to nothing");
        Check(DepthModel.Pixel(DepthModel.LightX + 32, P + T - 1) == 1f && DepthModel.Pixel(DepthModel.LightX + 32, P + T - 8) == 0f && DepthModel.Pixel(DepthModel.LightX, P + 20) == 0f, "light only along the top edge");

        // Shadow quads: around the rect by blur, lower by drop, without the middle.
        var q = new List<DepthQuad>();
        DepthModel.AddShadow(q, 0, 0, 200, 60, 8, 6, 2, 0.5f);
        Check(q.Count == 8 && Near(q.Min(x => x.X0), -6) && Near(q.Max(x => x.X1), 206) && Near(q.Min(x => x.Y0), -8) && Near(q.Max(x => x.Y1), 64), "item shadow extents");
        Check(q.All(x => x.X1 > x.X0 && x.Y1 > x.Y0 && x.U0 >= 0 && x.U1 <= 1 && x.V0 >= 0 && x.V1 <= 1), "shadow quads are well formed");
        q.Clear(); DepthModel.AddShadow(q, 0, 0, 24, 24, 8, 40, 16, 1f);
        Check(q.Count > 0 && q.All(x => x.X1 > x.X0 && x.Y1 > x.Y0), "a small item with a wide shadow does not fold over");
        // Nothing of the missing middle may show: the hole stays under the item for every level.
        foreach (DepthLevel l in Enum.GetValues(typeof(DepthLevel)))
            foreach (float lift in new[] { 0f, 0.5f, 1f })
            {
                float blur, drop, a; DepthModel.ShadowOf(l, lift, out blur, out drop, out a);
                Check(blur >= drop && a > 0 && a < 1, l + " shadow hole stays under the item");
            }
        q.Clear(); DepthModel.AddShadow(q, 0, 0, 200, 60, 10, 18, 7, 0.5f, true);
        Check(q.All(x => !(x.X0 < 100 && x.X1 > 100 && x.Y0 < 30 && x.Y1 > 30) && !(Math.Min(x.X1, 200) - Math.Max(x.X0, 0) > 3.01f && Math.Min(x.Y1, 60) - Math.Max(x.Y0, 0) > 0.01f)), "a see-through panel has no shadow behind it");
        Check(Near(q.Min(x => x.X0), -18) && Near(q.Max(x => x.Y1), 71) && q.All(x => x.U0 < x.U1 && x.V0 < x.V1), "and keeps the shadow around it");
        q.Clear(); DepthModel.AddLight(q, 0, 0, 200, 60, KitModel.Multiplier(8), 0.1f);
        Check(q.Count == 3 && Near(q.Max(x => x.Y1), 60) && q.Min(x => x.Y0) > 40, "light covers the top strip only");

        // Shading: lighter above, darker below, and never past white.
        Check(DepthModel.Shade(0.2f, 1, false) > 0.2f && DepthModel.Shade(0.2f, 0, false) < 0.2f && DepthModel.Shade(1f, 1, true) <= 1f, "light comes from above");
        Check(DepthModel.LevelOf(8) == DepthLevel.Item && DepthModel.LevelOf(12) == DepthLevel.Panel && DepthModel.LevelOf(16) == DepthLevel.Window, "levels follow the corner radii");

        // Motion.
        Check(MotionModel.Ease(0) == 0 && MotionModel.Ease(1) == 1 && MotionModel.Ease(0.5f) > 0.8f, "ease out");
        Check(Near(MotionModel.Step(0, true, 0.12f, 120), 1) && Near(MotionModel.Step(0.5f, false, 0.03f, 120), 0.25f), "step");
        Check(MotionModel.Press(0) == 1 && MotionModel.Press(0.05f) == 1 && MotionModel.Press(0.2f) == 0 && MotionModel.Press(-1) == 0, "press is down at once and over in 120 ms");
        Check(MotionModel.Side(0, 1) == 1 && MotionModel.Side(2, 0) == -1 && MotionModel.Side(-1, 1) == 0, "page side");
        Check(MotionModel.Drain(0.8f, 0.5f, 0) == 0.8f && MotionModel.Drain(0.8f, 0.5f, 0.7f) == 0.5f && MotionModel.Drain(0.3f, 0.5f, 0) == 0.5f, "health drains to the new value within 0.7 s");
        float last = 1f; bool falls = true;
        for (float t = 0; t < 1; t += 0.02f) { float v = MotionModel.Drain(0.9f, 0.2f, t); if (v > last) falls = false; last = v; }
        Check(falls, "health never drains upward");
        Check(MotionModel.Fade(0, 100) == 1 && MotionModel.Fade(0.1f, 100) == 0, "fade");

        // Title font.
        Check(TitleModel.Covers("START MATCH") && TitleModel.Covers("Île d'Été  ★") && TitleModel.Covers("<color=#FFAA2F>RELOADED</color>") && TitleModel.Covers(""), "Latin titles use the title font");
        Check(!TitleModel.Covers("Сталинград") && !TitleModel.Covers("沙漠") && !TitleModel.Covers("★") && !TitleModel.Covers("∞"), "other alphabets and lone symbols stay in Roboto");
        Check(TitleModel.Size(30) == 36 && TitleModel.Size(44) == 53, "title sizes");
        Check(TitleModel.NumberWidth(3, 53) > TitleModel.NumberWidth(2, 53), "number width");

        string png = Environment.GetEnvironmentVariable("DEPTH_PNG");
        if (!string.IsNullOrEmpty(png)) Draw(png);
        Console.WriteLine("Depth: " + (run - failed) + "/" + run);
        return failed;
    }

    // A picture of the real meshes (PPM): page, panel, resting, raised and orange items.
    const int W = 900, H = 420;
    static float[,,] img;
    static void Draw(string file)
    {
        img = new float[H, W, 3];
        Fill(0, 0, W, H, Tokens.Colors.Background);
        Item(40, 40, 480, 340, 12, Tokens.Colors.Surface, 0, 1);
        Item(64, 270, 432, 60, 8, Tokens.Colors.Interactive, 0, 1);
        Item(64, 194, 432, 60, 8, Tokens.Colors.InteractiveSelected, 1, 1);
        Item(64, 126, 432, 60, 8, Tokens.Colors.Interactive, 0, 1);
        Item(64, 62, 200, 48, 8, Tokens.Colors.Accent, 0, 1);
        Item(580, 90, 260, 240, 16, Tokens.Colors.Surface, 0, 1);
        Fill(560, 0, 340, 60, 0x9AA5B0);
        Item(580, 10, 200, 40, 8, Tokens.Colors.Surface, 0, 0.85f);
        using (var s = new FileStream(file, FileMode.Create))
        {
            var head = System.Text.Encoding.ASCII.GetBytes("P6 " + W + " " + H + " 255\n"); s.Write(head, 0, head.Length);
            for (int y = H - 1; y >= 0; y--) for (int x = 0; x < W; x++) for (int c = 0; c < 3; c++) s.WriteByte((byte)Math.Max(0, Math.Min(255, img[y, x, c] * 255 + 0.5f)));
        }
    }
    static float Ch(int rgb, int c) => ((rgb >> (16 - 8 * c)) & 255) / 255f;
    static void Blend(int x, int y, float r, float g, float b, float a)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        img[y, x, 0] += (r - img[y, x, 0]) * a; img[y, x, 1] += (g - img[y, x, 1]) * a; img[y, x, 2] += (b - img[y, x, 2]) * a;
    }
    static void Fill(int x, int y, int w, int h, int rgb) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Blend(i, j, Ch(rgb, 0), Ch(rgb, 1), Ch(rgb, 2), 1); }
    static float Tex(float u, float v)
    {
        float x = u * DepthModel.AtlasW - 0.5f, y = v * DepthModel.AtlasH - 0.5f; int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); float fx = x - x0, fy = y - y0;
        Func<int, int, float> p = (i, j) => DepthModel.Pixel(Math.Max(0, Math.Min(DepthModel.AtlasW - 1, i)), Math.Max(0, Math.Min(DepthModel.AtlasH - 1, j)));
        return (p(x0, y0) * (1 - fx) + p(x0 + 1, y0) * fx) * (1 - fy) + (p(x0, y0 + 1) * (1 - fx) + p(x0 + 1, y0 + 1) * fx) * fy;
    }
    static void Quads(List<DepthQuad> q, float c)
    {
        foreach (var d in q)
            for (int j = (int)Math.Ceiling(d.Y0 - 0.5f); j + 0.5f < d.Y1; j++)
                for (int i = (int)Math.Ceiling(d.X0 - 0.5f); i + 0.5f < d.X1; i++)
                    Blend(i, j, c, c, c, d.A * Tex(d.U0 + (i + 0.5f - d.X0) / (d.X1 - d.X0) * (d.U1 - d.U0), d.V0 + (j + 0.5f - d.Y0) / (d.Y1 - d.Y0) * (d.V1 - d.V0)));
    }
    static void Item(int x, int y, int w, int h, float radius, int rgb, float lift, float alpha)
    {
        bool bright = DepthModel.Bright(Ch(rgb, 0), Ch(rgb, 1), Ch(rgb, 2));
        float blur, drop, a; DepthModel.ShadowOf(DepthModel.LevelOf(radius), lift, out blur, out drop, out a);
        var q = new List<DepthQuad>(); DepthModel.AddShadow(q, x, y, x + w, y + h, radius, blur, drop, a * alpha, alpha < 0.99f); Quads(q, 0);
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                float dx = Math.Max(0, Math.Max(radius - i - 0.5f, i + 0.5f - (w - radius))), dy = Math.Max(0, Math.Max(radius - j - 0.5f, j + 0.5f - (h - radius)));
                float cover = Math.Max(0, Math.Min(1, radius - (float)Math.Sqrt(dx * dx + dy * dy) + 0.5f)), t = (j + 0.5f) / h;
                Blend(x + i, y + j, DepthModel.Shade(Ch(rgb, 0), t, bright), DepthModel.Shade(Ch(rgb, 1), t, bright), DepthModel.Shade(Ch(rgb, 2), t, bright), cover * alpha);
            }
        q.Clear(); DepthModel.AddLight(q, x, y, x + w, y + h, KitModel.Multiplier(radius), (bright ? Tokens.Depth.EdgeLightBright : Tokens.Depth.EdgeLight) * alpha); Quads(q, 1);
    }
}
