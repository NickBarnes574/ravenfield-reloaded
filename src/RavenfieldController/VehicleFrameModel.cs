// Vehicle camera frame (CAM-0, Nick 2026-12-11): how big a vehicle's body is, measured in the vehicle's own
// space so the answer no longer depends on which way it faced when you got in. Unity-free so tests/run.sh checks
// it; VehicleFrame (the adapter) turns colliders and meshes into FramePart boxes and caches the result per vehicle.
//
// Rules: triggers, disabled parts, rotors/propellers, seat HUDs and effects never count. Small parts that stick out
// of the main body (antennas, cables, long barrels) are dropped. Colliders and meshes are measured separately and
// cross-checked; when they disagree the colliders win unless they are over 4x the meshes' volume (a huge helper
// collider), and confidence drops. Nothing usable -> Valid false, and the cameras keep their old behavior.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    // Axis-aligned box in vehicle-local space: centre and full size, metres.
    internal struct Box3
    {
        public float Cx, Cy, Cz, Sx, Sy, Sz;
        public Box3(float cx, float cy, float cz, float sx, float sy, float sz) { Cx = cx; Cy = cy; Cz = cz; Sx = sx; Sy = sy; Sz = sz; }
        public float MinX => Cx - Sx / 2f; public float MaxX => Cx + Sx / 2f;
        public float MinY => Cy - Sy / 2f; public float MaxY => Cy + Sy / 2f;
        public float MinZ => Cz - Sz / 2f; public float MaxZ => Cz + Sz / 2f;
        public float Volume => Math.Max(Sx, 0.01f) * Math.Max(Sy, 0.01f) * Math.Max(Sz, 0.01f);
        public float MaxDim => Math.Max(Sx, Math.Max(Sy, Sz));
        public static Box3 FromMinMax(float x0, float y0, float z0, float x1, float y1, float z1) =>
            new Box3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f, x1 - x0, y1 - y0, z1 - z0);
        public Box3 Union(Box3 o) => FromMinMax(Math.Min(MinX, o.MinX), Math.Min(MinY, o.MinY), Math.Min(MinZ, o.MinZ),
            Math.Max(MaxX, o.MaxX), Math.Max(MaxY, o.MaxY), Math.Max(MaxZ, o.MaxZ));
        // Grown by a share of its own size on every side.
        public Box3 Grown(float share) => new Box3(Cx, Cy, Cz, Sx * (1f + 2f * share), Sy * (1f + 2f * share), Sz * (1f + 2f * share));
        public bool Contains(Box3 o) => o.MinX >= MinX && o.MaxX <= MaxX && o.MinY >= MinY && o.MaxY <= MaxY && o.MinZ >= MinZ && o.MaxZ <= MaxZ;
        public override string ToString() => Sx.ToString("0.0") + " x " + Sy.ToString("0.0") + " x " + Sz.ToString("0.0") + " m";
    }

    internal enum FramePartKind { Collider, Mesh }

    internal struct FramePart
    {
        public Box3 Box;
        public FramePartKind Kind;
        public bool Trigger, Disabled, Rotor, Hud, Effect;
        public FramePart(FramePartKind kind, Box3 box) { Kind = kind; Box = box; Trigger = Disabled = Rotor = Hud = Effect = false; }
    }

    internal sealed class FrameResult
    {
        public bool Valid;
        public Box3 Body;
        public float Confidence;          // 0..1
        public string Source = "none";    // colliders | meshes | colliders+meshes
        public int Used, Dropped, Skipped; // parts in the body / small parts sticking out / triggers, rotors, ...
        public readonly List<string> Notes = new List<string>();
        public float FootprintRadius => Valid ? (float)Math.Sqrt(Body.Sx * Body.Sx + Body.Sz * Body.Sz) / 2f : 0f;
        public float Radius => Valid ? (float)Math.Sqrt(Body.Sx * Body.Sx + Body.Sy * Body.Sy + Body.Sz * Body.Sz) / 2f : 0f;
    }

    internal static class VehicleFrameModel
    {
        public const float MinSize = 0.3f, MaxSize = 120f;   // any body axis outside this is not a believable vehicle
        public const float KeepShare = 0.02f;                // parts at least 2% of the biggest part's volume always count
        public const float NearShare = 0.25f;                // smaller parts count only within 25% of the body's size
        public const float AgreeRatio = 2f;                  // colliders vs meshes, per axis
        public const float CollidersTooBig = 4f;             // colliders lose only when over 4x the meshes' volume

        public static FrameResult Measure(IList<FramePart> parts)
        {
            var r = new FrameResult();
            var cols = new List<Box3>(); var meshes = new List<Box3>();
            foreach (var p in parts)
            {
                if (p.Trigger || p.Disabled || p.Rotor || p.Hud || p.Effect || p.Box.MaxDim < 0.05f) { r.Skipped++; continue; }
                (p.Kind == FramePartKind.Collider ? cols : meshes).Add(p.Box);
            }
            int dc, dm;
            Box3 c, m;
            bool hc = Core(cols, out c, out dc) && Sane(c);
            bool hm = Core(meshes, out m, out dm) && Sane(m);
            if (cols.Count > 0 && !hc) r.Notes.Add("colliders give no believable size");
            if (meshes.Count > 0 && !hm) r.Notes.Add("meshes give no believable size");

            if (hc && hm)
            {
                if (Agree(c, m)) { r.Body = c; r.Source = "colliders+meshes"; r.Confidence = 1f; r.Used = cols.Count - dc; r.Dropped = dc; }
                else
                {
                    // Colliders are the physical body; meshes win only when the colliders are far bigger (a huge helper
                    // collider). Report data (11 Dec): oversized meshes are common (effect quads up to 100 m on MG
                    // vehicles), while a bomber's wing colliders were correctly wider than its meshes.
                    bool useCols = c.Volume <= m.Volume * CollidersTooBig;
                    r.Body = useCols ? c : m; r.Source = useCols ? "colliders" : "meshes"; r.Confidence = 0.6f;
                    r.Used = useCols ? cols.Count - dc : meshes.Count - dm; r.Dropped = useCols ? dc : dm;
                    r.Notes.Add("colliders (" + c + ") and meshes (" + m + ") disagree: using the smaller");
                }
            }
            else if (hc) { r.Body = c; r.Source = "colliders"; r.Confidence = 0.75f; r.Used = cols.Count - dc; r.Dropped = dc; }
            else if (hm) { r.Body = m; r.Source = "meshes"; r.Confidence = 0.6f; r.Used = meshes.Count - dm; r.Dropped = dm; r.Notes.Add("no usable colliders"); }
            else { r.Notes.Add("nothing measurable"); return r; }
            r.Valid = true;
            return r;
        }

        // The main body: big parts always, small parts only when they sit near what is already in.
        static bool Core(List<Box3> boxes, out Box3 body, out int dropped)
        {
            body = default(Box3); dropped = 0;
            if (boxes.Count == 0) return false;
            var sorted = new List<Box3>(boxes);
            sorted.Sort((a, b) => b.Volume.CompareTo(a.Volume));
            float big = sorted[0].Volume;
            body = sorted[0];
            for (int i = 1; i < sorted.Count; i++)
            {
                var b = sorted[i];
                if (b.Volume >= big * KeepShare || body.Grown(NearShare).Contains(b)) body = body.Union(b);
                else dropped++;
            }
            return true;
        }

        static bool Sane(Box3 b) => b.Sx >= MinSize && b.Sy >= MinSize * 0.5f && b.Sz >= MinSize && b.MaxDim <= MaxSize;

        static bool Agree(Box3 a, Box3 b) => Within(a.Sx, b.Sx) && Within(a.Sy, b.Sy) && Within(a.Sz, b.Sz);
        static bool Within(float a, float b) { float lo = Math.Min(a, b), hi = Math.Max(a, b); return lo > 0f && hi / lo <= AgreeRatio; }

        // Definition key for the cache and (later) per-vehicle overrides: same vehicle on every spawn, nothing else.
        public static string Key(string modId, string prefabName)
        {
            string n = string.IsNullOrEmpty(prefabName) ? "?" : prefabName.Replace("(Clone)", "").Trim();
            return (string.IsNullOrEmpty(modId) ? "vanilla" : modId) + "/" + n;
        }
    }
}
