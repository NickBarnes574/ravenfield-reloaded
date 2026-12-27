// Per-vehicle camera overrides (CAM-5, Nick 11 Dec): values set for one vehicle from Pause > CAMERA, on top of its
// type's settings. Stored as a small JSON object in BepInEx/config/RavenfieldReloaded.vehicle-cameras.json:
//   { "vanilla/RAPTOR": { "distance": 1.1, "height": 0.5 }, ... }
// Pure (no Unity), so tests/run.sh checks the rules and the file format. Local only: never sent in co-op.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RavenfieldController
{
    internal enum CamField { Distance, Height, Side, ThirdFov, FirstFov, AimZoom, AimDistance, AimHeight, FirstAimZoom, Motion, ThirdMotion, AimAngle }

    internal sealed class CamOverride
    {
        public readonly float[] V = NewValues();
        static float[] NewValues() { var v = new float[FieldCount]; for (int i = 0; i < v.Length; i++) v[i] = float.NaN; return v; }
        public const int FieldCount = 12;
        public bool Has(CamField f) => !float.IsNaN(V[(int)f]);
        public float Get(CamField f) => V[(int)f];
        public void Set(CamField f, float v) => V[(int)f] = v;
        public void Clear(CamField f) => V[(int)f] = float.NaN;
        public bool Any { get { foreach (var x in V) if (!float.IsNaN(x)) return true; return false; } }
    }

    internal static class CamOverrideModel
    {
        public static readonly string[] Names = { "distance", "height", "side", "thirdFov", "firstFov", "aimZoom", "aimDistance", "aimHeight", "firstAimZoom", "motion", "thirdMotion", "aimAngle" };
        // Config-style key suffix per field, so ModSettings.FormatFloat formats values the same way as Settings.
        public static readonly string[] FormatKeys = { "CamDistance", "CamHeight", "CamSide", "CamFOV", "CamFirstPersonFOV", "CamAimZoom", "CamAimDistance", "CamAimHeight", "CamFirstAimZoom", "CamMotion", "CamThirdMotion", "CamAimAngle" };
        public static readonly string[] Labels = { "Third-person distance", "Third-person height", "Side offset", "Third-person FOV", "First-person FOV", "Aim zoom, third person", "Aim distance", "Aim height", "Aim zoom, first person", "First-person motion", "Third-person motion", "Aim angle" };
        public static readonly float[] Min = { 0.3f, -3f, -4f, 0f, -30f, 0.2f, 0.3f, -2f, 0.2f, 0f, 0f, -15f };
        public static readonly float[] Max = { 3f, 6f, 4f, 150f, 30f, 1f, 1.5f, 6f, 3f, 3f, 3f, 30f };
        public static readonly float[] Step = { 0.05f, 0.1f, 0.1f, 1f, 1f, 0.05f, 0.05f, 0.1f, 0.1f, 1f, 1f, 1f };

        public static float Value(CamProfile p, CamField f)
        {
            switch (f)
            {
                case CamField.Distance: return p.ThirdDistance; case CamField.Height: return p.ThirdHeight; case CamField.Side: return p.Side;
                case CamField.ThirdFov: return p.ThirdFov; case CamField.FirstFov: return p.FirstFovDelta; case CamField.AimZoom: return p.AimZoom;
                case CamField.AimDistance: return p.AimDistance; case CamField.FirstAimZoom: return p.FirstAimZoom <= 0f ? 1f : p.FirstAimZoom;
                case CamField.Motion: return (float)(int)p.Motion; case CamField.ThirdMotion: return (float)(int)p.ThirdMotion; case CamField.AimAngle: return p.AimAngle; default: return p.AimHeight;
            }
        }
        // Motion is stored in overrides as its index (0 Off .. 3 High).
        public static CamMotion MotionOf(float v) { int i = (int)Math.Round(v); return (CamMotion)(i < 0 ? 0 : i > 3 ? 3 : i); }

        public static CamProfile With(CamProfile p, CamField f, float v)
        {
            switch (f)
            {
                case CamField.Distance: p.ThirdDistance = v; break; case CamField.Height: p.ThirdHeight = v; break; case CamField.Side: p.Side = v; break;
                case CamField.ThirdFov: p.ThirdFov = v; break; case CamField.FirstFov: p.FirstFovDelta = v; break; case CamField.AimZoom: p.AimZoom = v; break;
                case CamField.AimDistance: p.AimDistance = v; break; case CamField.FirstAimZoom: p.FirstAimZoom = v; break;
                case CamField.Motion: p.Motion = MotionOf(v); break; case CamField.ThirdMotion: p.ThirdMotion = MotionOf(v); break; case CamField.AimAngle: p.AimAngle = v; break; default: p.AimHeight = v; break;
            }
            return p;
        }

        public static CamProfile Apply(CamProfile p, CamOverride o)
        {
            if (o == null) return p;
            for (int i = 0; i < CamOverride.FieldCount; i++) if (o.Has((CamField)i)) p = With(p, (CamField)i, o.Get((CamField)i));
            return p;
        }

        // One step of a value: clamped and snapped to the step. Third-person FOV 0 = the game's, so stepping from 0
        // starts at `fromGame` (the current horizontal FOV); stepping below Min+step goes back to 0.
        public static float Stepped(CamField f, float cur, int dir, float fromGame)
        {
            int i = (int)f;
            if (f == CamField.ThirdFov)
            {
                if (cur <= 0f) return dir > 0 ? (float)Math.Round(Math.Max(30f, fromGame) + 1f) : 0f;
                float n = (float)Math.Round(cur + dir);
                return n < 30f ? 0f : Math.Min(Max[i], n);
            }
            float s = Step[i];
            float v = (float)(Math.Round((cur + dir * s) / s) * s);
            return v < Min[i] ? Min[i] : v > Max[i] ? Max[i] : v;
        }

        // Short summary for the Settings list: "distance 110%, height +0.5 m".
        public static string Describe(CamOverride o, Func<CamField, float, string> fmt)
        {
            var parts = new List<string>();
            for (int i = 0; i < CamOverride.FieldCount; i++)
                if (o.Has((CamField)i)) parts.Add(Labels[i].ToLowerInvariant().Replace("third-person ", "") + " " + fmt((CamField)i, o.Get((CamField)i)));
            return string.Join(", ", parts.ToArray());
        }

        // ---------- file ----------
        public static string Write(IDictionary<string, CamOverride> all)
        {
            var sb = new StringBuilder("{\n");
            var keys = new List<string>(all.Keys); keys.Sort(StringComparer.Ordinal);
            bool first = true;
            foreach (var k in keys)
            {
                var o = all[k]; if (o == null || !o.Any) continue;
                if (!first) sb.Append(",\n"); first = false;
                sb.Append("  ").Append(Quote(k)).Append(": {");
                bool f1 = true;
                for (int i = 0; i < CamOverride.FieldCount; i++)
                {
                    if (!o.Has((CamField)i)) continue;
                    if (!f1) sb.Append(", "); f1 = false;
                    sb.Append(Quote(Names[i])).Append(": ").Append(o.V[i].ToString("0.###", CultureInfo.InvariantCulture));
                }
                sb.Append("}");
            }
            return sb.Append("\n}\n").ToString();
        }

        static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        // Reads the file's shape (an object of objects of numbers); unknown fields are ignored, a broken file gives
        // what was read before the error (never throws).
        public static Dictionary<string, CamOverride> Parse(string text)
        {
            var all = new Dictionary<string, CamOverride>();
            if (string.IsNullOrEmpty(text)) return all;
            int p = 0;
            try
            {
                if (!Expect(text, ref p, '{')) return all;
                while (true)
                {
                    Skip(text, ref p);
                    if (p < text.Length && text[p] == '}') break;
                    string key = ReadString(text, ref p);
                    if (key == null || !Expect(text, ref p, ':') || !Expect(text, ref p, '{')) break;
                    var o = new CamOverride();
                    while (true)
                    {
                        Skip(text, ref p);
                        if (p < text.Length && text[p] == '}') { p++; break; }
                        string name = ReadString(text, ref p);
                        if (name == null || !Expect(text, ref p, ':')) return all;
                        Skip(text, ref p);
                        int s = p;
                        while (p < text.Length && "+-.0123456789eE".IndexOf(text[p]) >= 0) p++;
                        float v;
                        if (float.TryParse(text.Substring(s, p - s), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                        {
                            int i = Array.IndexOf(Names, name);
                            if (i >= 0 && !float.IsNaN(v) && !float.IsInfinity(v)) o.V[i] = v < Min[i] ? Min[i] : v > Max[i] ? Max[i] : v;
                        }
                        Skip(text, ref p);
                        if (p < text.Length && text[p] == ',') p++;
                    }
                    if (o.Any) all[key] = o;
                    Skip(text, ref p);
                    if (p < text.Length && text[p] == ',') { p++; continue; }
                }
            }
            catch { }
            return all;
        }

        static void Skip(string t, ref int p) { while (p < t.Length && char.IsWhiteSpace(t[p])) p++; }
        static bool Expect(string t, ref int p, char c) { Skip(t, ref p); if (p < t.Length && t[p] == c) { p++; return true; } return false; }
        static string ReadString(string t, ref int p)
        {
            Skip(t, ref p);
            if (p >= t.Length || t[p] != '"') return null;
            p++;
            var sb = new StringBuilder();
            while (p < t.Length && t[p] != '"')
            {
                if (t[p] == '\\' && p + 1 < t.Length) p++;
                sb.Append(t[p]); p++;
            }
            p++;
            return sb.ToString();
        }
    }
}
