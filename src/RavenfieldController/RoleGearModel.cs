// Role gear (Nick, 26 Dec): soldiers with a special job wear recognisable equipment on top of whatever skin they have.
// The pure part (no Unity; unit tested in tests/RoleGearTests.cs): measure a skin, build the gear around it.
//
// Every skin in the game hangs on the same 19-bone skeleton (the renderer's bones never change, only its mesh does), so
// gear is one extra skinned mesh on those bones, like the game's own radio pack. What does differ is how thick a skin
// is. GearFit shoots rays at the skin's own triangles to find the surface of its back, chest and head, and every item
// is placed on that surface. A skin whose mesh can't be read is dressed with the default soldier's measurements.
//
// Space: metres of the default soldier, origin at the hips bone, x = his right, y = up, z = forward (Unity's handedness).
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum GearRole { None, DroneOperator, Observer, Marksman, Crew, Pilot, AntiTank, Radio, Support, Gunner, Engineer, Handler, Mortarman, Demolition }

    // Paint of the gear: one row of texels in RoleGear's palette texture, same order.
    internal enum GearPaint { Black, Dark, Metal, Olive, OliveDark, Tan, Brown, Glass, Shell, Signal, White, Green }

    internal struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float f) { return new V3(a.X * f, a.Y * f, a.Z * f); }
        public static float Dot(V3 a, V3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public float Length { get { return (float)Math.Sqrt(Dot(this, this)); } }
        public V3 Unit { get { float l = Length; return l < 1e-9f ? new V3(0f, 1f, 0f) : this * (1f / l); } }
    }

    // Three perpendicular axes: a rotation.
    internal struct Axes
    {
        public V3 R, U, F;
        public static readonly Axes World = new Axes { R = new V3(1, 0, 0), U = new V3(0, 1, 0), F = new V3(0, 0, 1) };
        // Forward is kept exactly, up as close as possible.
        public static Axes Look(V3 f, V3 up)
        {
            f = f.Unit;
            var r = V3.Cross(up, f);
            if (r.Length < 1e-4f) r = V3.Cross(Math.Abs(f.Y) < 0.9f ? new V3(0, 1, 0) : new V3(0, 0, 1), f);
            r = r.Unit;
            return new Axes { R = r, U = V3.Cross(f, r), F = f };
        }
        public V3 At(float x, float y, float z) { return R * x + U * y + F * z; }
    }

    // A skin in gear space: positions, triangles and the bone that moves each vertex most.
    internal class GearSkin
    {
        public V3[] V; public int[] T; public int[] Bone;
        // Rig facts needed to go back to the skin's mesh space.
        public V3 Origin, R, U, F; public float Unit = 1f;

        public V3 ToMesh(V3 p) { return Origin + (R * p.X + U * p.Y + F * p.Z) * Unit; }
        public V3 DirToMesh(V3 d) { return R * d.X + U * d.Y + F * d.Z; }
        V3 FromMesh(V3 m) { var d = (m - Origin) * (1f / Unit); return new V3(V3.Dot(d, R), V3.Dot(d, U), V3.Dot(d, F)); }

        // Older Workshop skins were made without the hips bone. The game adds one when it loads them, with an empty bind
        // pose, so its position reads as the ground between the feet. The spine and the head are always right.
        static V3 HipsOf(V3[] bones)
        {
            var spine = bones[GearFit.Spine]; var neck = bones[GearFit.Head] - spine;
            var want = spine - neck * GearFit.HipsBelowSpine;
            return (bones[GearFit.Hips] - want).Length < neck.Length * 0.15f ? bones[GearFit.Hips] : want;
        }

        // bones = bone positions in mesh space (from the bind poses). Null when the rig isn't the soldier rig.
        public static GearSkin From(V3[] verts, int[] tris, int[] bone, V3[] bones)
        {
            if (bones == null || bones.Length < GearFit.Bones) return null;
            var hips = HipsOf(bones);
            var up = bones[GearFit.Head] - hips;
            var right = bones[GearFit.ArmR] - bones[GearFit.ArmL];
            float len = up.Length;
            if (!(len > 1e-4f) || !(right.Length > 1e-4f) || float.IsInfinity(len)) return null;
            var s = new GearSkin { Origin = hips, U = up.Unit, Unit = len / GearFit.HipsToHead };
            right = right - s.U * V3.Dot(right, s.U);
            if (right.Length < 1e-4f * s.Unit) return null;
            s.R = right.Unit;
            s.F = V3.Cross(s.R, s.U);
            s.V = (verts ?? new V3[0]).Select(s.FromMesh).ToArray();
            s.T = tris ?? new int[0];
            s.Bone = bone ?? new int[0];
            return s;
        }
    }

    // The measured surface of one skin.
    internal class GearFit
    {
        // Bone order of the game's soldier rig (Bone .. Bone.004, Shoulder.R, Arm.R.001-003, Shoulder.L, Arm.L.001-003, legs).
        public const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4, ShoulderR = 5, ArmR = 6, ShoulderL = 9, ArmL = 10, Bones = 19;
        public const float HipsToHead = 0.812f;                  // default soldier, metres
        public const float HipsBelowSpine = 0.327f;              // hips to spine, as a part of spine to head
        public const float HeadCentre = 0.925f;                  // eye height
        // Limits keep a wing, cape or gun modelled into a skin from pushing the gear far away from the body.
        const float BackMin = 0.09f, BackMax = 0.30f, HeadMin = 0.08f, HeadMax = 0.24f;

        readonly List<V3[]> torso = new List<V3[]>(), head = new List<V3[]>(), near = new List<V3[]>();
        readonly List<V3> headDir = new List<V3>();
        readonly List<float> headCos = new List<float>();
        public bool Measured;                                     // false = defaults, the skin had nothing to measure
        public readonly V3 C = new V3(0f, HeadCentre, 0.0f);

        public GearFit(GearSkin s)
        {
            if (s == null) return;
            for (int i = 0; i + 2 < s.T.Length; i += 3)
            {
                int a = s.T[i], b = s.T[i + 1], c = s.T[i + 2];
                if (a >= s.V.Length || b >= s.V.Length || c >= s.V.Length || c >= s.Bone.Length || a >= s.Bone.Length || b >= s.Bone.Length) continue;
                var t = new[] { s.V[a], s.V[b], s.V[c] };
                if (IsHead(s.Bone[a]) && IsHead(s.Bone[b]) && IsHead(s.Bone[c])) head.Add(t);
                else if ((OnTrunk(s.Bone[a]) ? 1 : 0) + (OnTrunk(s.Bone[b]) ? 1 : 0) + (OnTrunk(s.Bone[c]) ? 1 : 0) >= 2) torso.Add(t);
            }
            Measured = head.Count > 0 && torso.Count > 0;
            if (head.Count > 0)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var t in head) foreach (var v in t) { if (v.Y < HeadCentre - 0.05f) continue; lo = Math.Min(lo, v.Z); hi = Math.Max(hi, v.Z); }
                if (hi > lo) C = new V3(0f, HeadCentre, Clamp((lo + hi) / 2f, -0.05f, 0.05f));
            }
            IndexHead();
        }
        static bool IsHead(int b) { return b == Head; }
        // Upper arms count too: many skins let them carry the top of the shoulder and part of the upper back.
        static bool OnTrunk(int b) { return b <= Neck || b == ShoulderR || b == ShoulderL || b == ArmR || b == ArmL; }
        static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

        // Farthest hit along a ray (dir is a unit vector), or -1.
        static float Cast(List<V3[]> tris, V3 o, V3 d)
        {
            float best = -1f;
            foreach (var t in tris)
            {
                V3 e1 = t[1] - t[0], e2 = t[2] - t[0], p = V3.Cross(d, e2);
                float det = V3.Dot(e1, p);
                if (det > -1e-10f && det < 1e-10f) continue;
                float inv = 1f / det; var q = o - t[0];
                float u = V3.Dot(q, p) * inv;
                if (u < -1e-4f || u > 1.0001f) continue;
                var r = V3.Cross(q, e1);
                float v = V3.Dot(d, r) * inv;
                if (v < -1e-4f || u + v > 1.0001f) continue;
                float at = V3.Dot(e2, r) * inv;
                if (at > best) best = at;
            }
            return best;
        }

        // The head is asked for in hundreds of directions from one point: skip triangles that can't lie in that direction.
        float CastHead(V3 d)
        {
            near.Clear();
            for (int i = 0; i < head.Count; i++) if (V3.Dot(d, headDir[i]) >= headCos[i]) near.Add(head[i]);
            return Cast(near, C, d);
        }
        void IndexHead()
        {
            foreach (var t in head)
            {
                V3 a = (t[0] - C).Unit, b = (t[1] - C).Unit, c = (t[2] - C).Unit, m = (a + b + c).Unit;
                float cos = Math.Min(V3.Dot(m, a), Math.Min(V3.Dot(m, b), V3.Dot(m, c)));
                headDir.Add(m); headCos.Add(cos < 0.3f ? -2f : cos - 0.002f);      // a huge or enclosing triangle is always tested
            }
        }

        // z of the back / chest surface at a point (negative = behind the spine).
        public float BackAt(float x, float y) { float h = Cast(torso, new V3(x, y, 0f), new V3(0, 0, -1)); return -Clamp(h < 0f ? 0.13f : h, BackMin * (Math.Abs(x) > 0.12f ? 0.4f : 1f), BackMax); }
        public float FrontAt(float x, float y) { float h = Cast(torso, new V3(x, y, 0f), new V3(0, 0, 1)); return Clamp(h < 0f ? 0.13f : h, 0.07f, BackMax); }
        // The flat item that lies on an area rests on its highest point.
        public float Back(float half, float y0, float y1) { float z = 0f; for (int i = -1; i <= 1; i++) for (int j = 0; j <= 3; j++) z = Math.Min(z, BackAt(i * half, y0 + (y1 - y0) * j / 3f)); return z; }
        public float Front(float half, float y0, float y1) { float z = 0f; for (int i = -1; i <= 1; i++) for (int j = 0; j <= 3; j++) z = Math.Max(z, FrontAt(i * half, y0 + (y1 - y0) * j / 3f)); return z; }
        // The chest at one side, for a small item that must not float in front of what is next to it.
        public float FrontSpot(float x, float y0, float y1) { float z = 0f; for (int j = 0; j <= 3; j++) z = Math.Max(z, FrontAt(x, y0 + (y1 - y0) * j / 3f)); return z; }
        // Top of the shoulder.
        public float TopAt(float x, float z)
        {
            float h = -1f;
            foreach (float dx in new[] { 0f, 0.02f, -0.02f }) h = Math.Max(h, Cast(torso, new V3(x + dx, 0.5f, z), new V3(0, 1, 0)));
            return 0.5f + Clamp(h < 0f ? 0.22f : h, 0.12f, 0.32f);
        }

        // The body's outline from the back over the shoulder to the chest, at x: angle -90 = straight back, 0 = up, 90 = straight ahead.
        public V3 Over(float x, float angle, float off)
        {
            var o = new V3(x, 0.52f, 0f); double a = angle * Math.PI / 180; var d = new V3(0f, (float)Math.Cos(a), (float)Math.Sin(a));
            float h = -1f;
            foreach (float dx in new[] { 0f, 0.02f, -0.02f }) h = Math.Max(h, Cast(torso, o + new V3(dx, 0f, 0f), d));
            return o + d * (Clamp(h < 0f ? 0.21f : h, 0.09f, 0.32f) + off);
        }

        // Head surface: az 0 = straight ahead, 90 = his right; el 90 = up. Degrees.
        public static V3 Dir(float az, float el)
        {
            double a = az * Math.PI / 180, e = el * Math.PI / 180;
            return new V3((float)(Math.Sin(a) * Math.Cos(e)), (float)Math.Sin(e), (float)(Math.Cos(a) * Math.Cos(e)));
        }
        float Raw(float az, float el) { float h = CastHead(Dir(az, el)); return Clamp(h < 0f ? 0.125f : h, HeadMin, HeadMax); }
        readonly Dictionary<long, float> cache = new Dictionary<long, float>();
        public float HeadR(float az, float el)
        {
            while (az > 180f) az -= 360f; while (az < -180f) az += 360f;
            long key = (long)Math.Round(az * 10f) * 100000L + (long)Math.Round(el * 10f);
            float r;
            if (cache.TryGetValue(key, out r)) return r;
            r = Raw(az, el);
            // Night vision tubes and lamps on the brow: gear goes on the helmet, not on what sticks out of it.
            if (Math.Abs(az) < 40f && el < 75f) r = Math.Min(r, (Raw(-50f, el) + Raw(50f, el)) / 2f * 1.22f);
            cache[key] = r;
            return r;
        }
        public V3 OnHead(float az, float el, float off) { return C + Dir(az, el) * (HeadR(az, el) + off); }
    }

    // What the builder produces: flat-shaded triangles with one paint and one bone per vertex.
    internal class GearMesh
    {
        public readonly List<V3> V = new List<V3>(), N = new List<V3>();
        public readonly List<int> T = new List<int>();
        public readonly List<GearPaint> Paint = new List<GearPaint>();
        public readonly List<int> Bone = new List<int>();
        public int On = GearFit.Chest;                            // bone for what is added next

        void Put(V3 p, V3 n, GearPaint c) { V.Add(p); N.Add(n); Paint.Add(c); Bone.Add(On); }
        public void Tri(V3 a, V3 b, V3 c, GearPaint col)
        {
            var x = V3.Cross(b - a, c - a);
            if (x.Length < 1e-10f) return;
            var n = x.Unit; int i = V.Count;
            Put(a, n, col); Put(b, n, col); Put(c, n, col);
            T.Add(i); T.Add(i + 1); T.Add(i + 2);
        }
        public void Quad(V3 a, V3 b, V3 c, V3 d, GearPaint col)
        {
            var x = V3.Cross(c - a, d - b);
            if (x.Length < 1e-10f) return;
            var n = x.Unit; int i = V.Count;
            Put(a, n, col); Put(b, n, col); Put(c, n, col); Put(d, n, col);
            T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3);
        }
        // Size: x, y, z along the axes. Taper shrinks the far (+z) face, for soft shapes.
        public void Box(V3 c, float sx, float sy, float sz, Axes a, GearPaint col, float taper = 1f)
        {
            var p = new V3[8];
            for (int i = 0; i < 8; i++)
            {
                float k = (i & 4) == 0 ? 1f : taper;
                p[i] = c + a.At(((i & 1) == 0 ? -0.5f : 0.5f) * sx * k, ((i & 2) == 0 ? -0.5f : 0.5f) * sy * k, ((i & 4) == 0 ? -0.5f : 0.5f) * sz);
            }
            Quad(p[0], p[2], p[3], p[1], col); Quad(p[4], p[5], p[7], p[6], col);
            Quad(p[0], p[4], p[6], p[2], col); Quad(p[1], p[3], p[7], p[5], col);
            Quad(p[2], p[6], p[7], p[3], col); Quad(p[0], p[1], p[5], p[4], col);
        }
        public void Box(V3 c, float sx, float sy, float sz, GearPaint col) { Box(c, sx, sy, sz, Axes.World, col); }
        // Round bar from a to b, radius ra at a and rb at b.
        public void Rod(V3 a, V3 b, float ra, float rb, int sides, GearPaint col)
        {
            var x = Axes.Look(b - a, new V3(0, 1, 0));
            for (int i = 0; i < sides; i++)
            {
                double t0 = i * Math.PI * 2 / sides, t1 = (i + 1) * Math.PI * 2 / sides;
                V3 d0 = x.At((float)Math.Cos(t0), (float)Math.Sin(t0), 0f), d1 = x.At((float)Math.Cos(t1), (float)Math.Sin(t1), 0f);
                Quad(a + d0 * ra, a + d1 * ra, b + d1 * rb, b + d0 * rb, col);
                Tri(a, a + d1 * ra, a + d0 * ra, col);
                Tri(b, b + d0 * rb, b + d1 * rb, col);
            }
        }
        // Flat strap through points; face = outward direction at each point.
        public void Strap(IList<V3> p, IList<V3> face, float width, float thick, GearPaint col)
        {
            for (int i = 0; i + 1 < p.Count; i++)
            {
                var d = p[i + 1] - p[i];
                if (d.Length < 1e-4f) continue;
                var a = Axes.Look(d, (face[i] + face[i + 1]).Unit);
                Box((p[i] + p[i + 1]) * 0.5f, width, thick, d.Length + thick, a, col);
            }
        }
        // Everything from vertex `from` on: scaled around a pivot, then moved.
        public void Refit(int from, V3 pivot, V3 scale, V3 move)
        {
            for (int i = from; i < V.Count; i++)
            {
                var d = V[i] - pivot; var n = N[i];
                V[i] = pivot + new V3(d.X * scale.X, d.Y * scale.Y, d.Z * scale.Z) + move;
                N[i] = new V3(n.X / scale.X, n.Y / scale.Y, n.Z / scale.Z).Unit;
            }
        }
        // Seen from both sides.
        public void Leaf(V3 a, V3 b, V3 c, V3 d, GearPaint col) { Quad(a, b, c, d, col); Quad(d, c, b, a, col); }
    }

    internal static class RoleGearModel
    {
        public const float TickSeconds = 0.5f;

        // Vehicle crews: who wears what. A crew member drives or has a mounted weapon; passengers stay infantry.
        // Open cars, boats and fixed guns have no crew look.
        public static GearRole CrewRole(bool operates, bool turret, bool aircraft, bool armored)
        {
            if (!operates || turret) return GearRole.None;
            return aircraft ? GearRole.Pilot : armored ? GearRole.Crew : GearRole.None;
        }
        // A role given by the mission always wins over a crew seat. Crews keep their gear when they bail out.
        public static GearRole Pick(GearRole mission, GearRole seat, GearRole worn)
        {
            if (mission != GearRole.None) return mission;
            if (seat != GearRole.None) return seat;
            return worn == GearRole.Crew || worn == GearRole.Pilot ? worn : GearRole.None;
        }

        // How far the game's own radio pack must move back so that it isn't inside a thicker skin. 0 = fine as it is.
        public static float PackShift(GearFit fit, GearFit normal)
        {
            float d = normal.Back(0.10f, 0.30f, 0.62f) - fit.Back(0.10f, 0.30f, 0.62f);
            return d > 0.02f ? d : 0f;
        }

        public static GearMesh Build(GearRole role, GearFit f)
        {
            var m = new GearMesh();
            switch (role)
            {
                case GearRole.DroneOperator: DroneOperator(m, f); break;
                case GearRole.Observer: Observer(m, f); break;
                case GearRole.Marksman: Marksman(m, f); break;
                case GearRole.Crew: Crew(m, f); break;
                case GearRole.Pilot: Pilot(m, f); break;
                case GearRole.AntiTank: AntiTank(m, f); break;
                case GearRole.Radio: Radio(m, f); break;
                case GearRole.Support: Support(m, f); break;
                case GearRole.Gunner: Gunner(m, f); break;
                case GearRole.Engineer: Engineer(m, f); break;
                case GearRole.Handler: Handler(m, f); break;
                case GearRole.Mortarman: Mortarman(m, f); break;
                case GearRole.Demolition: Demolition(m, f); break;
            }
            return m;
        }

        // ---------- shared pieces ----------
        static readonly V3 Up = new V3(0, 1, 0), Ahead = new V3(0, 0, 1), Behind = new V3(0, 0, -1);

        static void Shoulder(GearFit f, float x, float off, List<V3> p, List<V3> n, float from = -80f)
        {
            for (float a = from; a <= 80.1f; a += 16f)
            {
                double t = a * Math.PI / 180;
                p.Add(f.Over(x, a, off)); n.Add(new V3(0f, (float)Math.Cos(t), (float)Math.Sin(t)));
            }
        }

        // Large on purpose, so that roles can be told apart from a distance. Nick, 26 Dec: 0.8 (0.85.20.56) is too small,
        // 1.85 (0.85.20.58 to .61) a little too large. Packs are drawn around y 0.44, then enlarged and hung with the top edge at the shoulders.
        const float Large = 1.6f;
        const float PackLow = 0.12f, PackHigh = 0.72f, PackRaise = 0.025f, OwnPack = 0.24f;
        static float PackBack(GearFit f) { return f.Back(0.10f, PackLow, PackHigh); }
        static void HangPack(GearMesh m, int from, float back)
        {
            m.Refit(from, new V3(0f, 0.44f, back), new V3(Large, Large, Large), new V3(0f, PackRaise, 0f));
        }

        // Shoulder straps from the pack over the shoulder to the lower chest.
        static void PackStraps(GearMesh m, GearFit f, float yEnd, GearPaint col)
        {
            m.On = GearFit.Chest;
            if (PackBack(f) < -OwnPack) return;                    // the skin's own pack has straps already
            foreach (float x in new[] { 0.095f, -0.095f })
            {
                var p = new List<V3>(); var n = new List<V3>();
                Shoulder(f, x, 0.009f, p, n);
                for (int i = 0; i <= 3; i++) { float y = 0.50f + (yEnd - 0.50f) * i / 3f; p.Add(new V3(x, y, f.FrontAt(x, y) + 0.009f)); n.Add(Ahead); }
                m.Strap(p, n, 0.036f, 0.012f, col);
            }
        }

        // Thin neck strap down to an item on the chest.
        static void NeckStrap(GearMesh m, GearFit f, float x1, float y1, float z1, GearPaint col)
        {
            foreach (float s in new[] { 1f, -1f })
            {
                var p = new List<V3>(); var n = new List<V3>();
                Shoulder(f, s * 0.068f, 0.014f, p, n, -16f);
                p.Add(new V3(s * x1, y1, z1)); n.Add(Ahead);
                m.Strap(p, n, 0.014f, 0.006f, col);
            }
        }

        // A band around the head: elevation front and back.
        static void HeadBand(GearMesh m, GearFit f, float front, float back, float width, float off, GearPaint col, float from = 0f, float to = 360f)
        {
            var p = new List<V3>(); var n = new List<V3>();
            for (float az = from; az <= to + 0.1f; az += 12f)
            {
                float k = (1f - (float)Math.Cos(az * Math.PI / 180)) / 2f, el = front + (back - front) * k;
                p.Add(f.OnHead(az, el, off)); n.Add(GearFit.Dir(az, el));
            }
            m.Strap(p, n, width, 0.008f, col);
        }

        // Flat on the head, facing outward.
        static Axes OnHead(float az, float el) { return Axes.Look(GearFit.Dir(az, el), Up); }

        static void EarCup(GearMesh m, GearFit f, float side, float radius, GearPaint col, GearPaint pad)
        {
            float az = side * 92f, r = Math.Max(f.HeadR(az, -4f), f.HeadR(az, -14f));
            var at = f.C + GearFit.Dir(az, -8f) * r;
            var o = new V3(side, 0f, 0f);
            m.Rod(at - o * 0.01f, at + o * 0.014f, radius * 1.08f, radius * 1.08f, 12, pad);
            m.Rod(at + o * 0.014f, at + o * (0.014f + radius * 0.6f), radius, radius * 0.72f, 12, col);
        }

        static void Mic(GearMesh m, GearFit f, float side, GearPaint col)
        {
            var ear = f.OnHead(side * 88f, -14f, 0.02f);
            var mid = f.OnHead(side * 52f, -30f, 0.03f);
            var tip = f.OnHead(side * 18f, -36f, 0.022f);
            m.Rod(ear, mid, 0.004f, 0.004f, 5, col); m.Rod(mid, tip, 0.004f, 0.004f, 5, col);
            m.Rod(tip - (mid - tip).Unit * 0.012f, tip + (mid - tip).Unit * 0.012f, 0.009f, 0.009f, 6, GearPaint.Black);
        }

        // Lowest elevation of a crew helmet at an angle: open over the face, down to the neck elsewhere.
        static float Edge(float az, float brow, float neck)
        {
            float a = Math.Abs(az > 180f ? az - 360f : az);
            if (a <= 50f) return brow;
            return a >= 78f ? neck : brow + (neck - brow) * (a - 50f) / 28f;
        }

        // A helmet that follows the head it is put on, whatever it already wears.
        static void Shell(GearMesh m, GearFit f, float off, float brow, float neck, GearPaint col)
        {
            const int A = 24, E = 6;
            var g = new V3[A + 1, E + 1];
            for (int i = 0; i <= A; i++)
                for (int j = 0; j <= E; j++)
                {
                    float az = i * 360f / A, lo = Edge(az, brow, neck), el = lo + (90f - lo) * j / E;
                    // Rounded: each point takes the largest radius around it, so that no brim or corner pokes through.
                    float r = f.HeadR(j == E ? 0f : az, el);
                    if (j < E) foreach (var s in new[] { -10f, 10f }) { r = Math.Max(r, f.HeadR(az + s, el)); r = Math.Max(r, f.HeadR(az, Math.Min(89f, Math.Max(lo, el + s)))); }
                    g[i, j] = f.C + GearFit.Dir(az, el) * (r + off);
                }
            for (int i = 0; i < A; i++)
            {
                for (int j = 0; j < E; j++) m.Quad(g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1], col);
                // Rim: closes the gap to the head.
                V3 a = f.C + (g[i, 0] - f.C) * 0.86f, b = f.C + (g[i + 1, 0] - f.C) * 0.86f;
                m.Quad(a, b, g[i + 1, 0], g[i, 0], GearPaint.Black);
            }
        }

        // Centre of a wide item on the brow, sunk in until its outer edges touch the helmet: nothing floats.
        static V3 Rest(GearFit f, float el, float width, float depth)
        {
            float r = f.HeadR(0f, el), half = Math.Min(width / 2f, r * 0.9f);
            return f.C + GearFit.Dir(0f, el) * ((float)Math.Sqrt(r * r - half * half) + depth / 2f - 0.004f);
        }

        static void Goggles(GearMesh m, GearFit f, float el, float off, GearPaint frame)
        {
            var a = OnHead(0f, el);
            foreach (float s in new[] { 1f, -1f })
            {
                // One lens left, one right of the middle, each flat on the helmet.
                var side = Axes.Look((a.F + a.R * (s * 0.42f)).Unit, a.U);
                var c = Rest(f, el, 0.054f * Large, 0.03f * Large) + a.R * (s * 0.037f * Large) - a.F * (0.0076f * Large) + a.F * off;
                m.Box(c, 0.078f * Large, 0.052f * Large, 0.03f * Large, side, frame, 0.9f);
                m.Box(c + side.F * (0.016f * Large), 0.06f * Large, 0.036f * Large, 0.004f, side, GearPaint.Glass);
            }
            HeadBand(m, f, el, 6f, 0.021f * Large, off + 0.005f, GearPaint.Black);
        }

        // ---------- the roles ----------
        // Video goggles pushed up on the brow, a controller with a screen on the chest, a folded quadcopter on the pack.
        static void DroneOperator(GearMesh m, GearFit f)
        {
            m.On = GearFit.Head;
            var a = OnHead(0f, 34f); var at = Rest(f, 34f, 0.165f * Large, 0.075f * Large);
            m.Box(at, 0.165f * Large, 0.085f * Large, 0.075f * Large, a, GearPaint.Shell, 0.88f);
            m.Box(at + a.F * (0.039f * Large), 0.125f * Large, 0.05f * Large, 0.004f, a, GearPaint.Glass);
            foreach (float s in new[] { 1f, -1f })
            {
                var foot = at + (a.R * (s * 0.066f) + a.U * 0.035f) * Large;
                var tip = foot + (Up + new V3(s * 0.35f, 0f, 0f)).Unit * (0.075f * Large);
                m.Rod(foot, tip, 0.0038f * Large, 0.0038f * Large, 5, GearPaint.Black);
                m.Rod(tip, tip + (tip - foot).Unit * (0.016f * Large), 0.013f * Large, 0.013f * Large, 8, GearPaint.Black);
            }
            HeadBand(m, f, 32f, 4f, 0.027f * Large, 0.005f, GearPaint.Black);

            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f), z = back - 0.065f;
            m.Box(new V3(0f, 0.47f, z), 0.27f, 0.37f, 0.13f, Axes.Look(Behind, Up), GearPaint.OliveDark, 0.92f);
            foreach (float s in new[] { 1f, -1f }) m.Box(new V3(s * 0.15f, 0.40f, z + 0.01f), 0.05f, 0.18f, 0.09f, GearPaint.Olive);
            // The drone: X frame flat on the pack, motors and props past its edges.
            float dz = back - 0.145f; var dc = new V3(0f, 0.50f, dz); const float k = 0.145f;
            foreach (float s in new[] { 1f, -1f })
            {
                var d = new V3(s, 1f, 0f).Unit;
                m.Box(dc, 0.03f, 0.014f, k * 2.83f, Axes.Look(d, Behind), GearPaint.Black);
            }
            m.Box(dc + new V3(0, 0, -0.012f), 0.075f, 0.13f, 0.035f, GearPaint.Dark);
            m.Box(dc + new V3(0, 0.0f, -0.036f), 0.045f, 0.095f, 0.024f, GearPaint.Tan);
            foreach (float sx in new[] { 1f, -1f }) foreach (float sy in new[] { 1f, -1f })
            {
                var c = dc + new V3(sx * k, sy * k, 0f);
                m.Rod(c, c + new V3(0, 0, -0.03f), 0.017f, 0.017f, 8, GearPaint.Metal);
                var b = new V3(sx, sy * -0.35f, 0f).Unit;
                m.Box(c + new V3(0, 0, -0.033f), 0.018f, 0.004f, 0.19f, Axes.Look(b, Behind), GearPaint.Shell);
            }

            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.OliveDark);

            // Controller hanging in front of the belly, screen on top.
            float fz = f.Front(0.08f, 0.24f, 0.36f) + 0.03f; var cc = new V3(0f, 0.29f, fz);
            var tilt = Axes.Look(new V3(0f, 0.45f, 1f), Up);
            m.Box(cc, 0.19f, 0.085f, 0.045f, tilt, GearPaint.Dark, 0.92f);
            foreach (float s in new[] { 1f, -1f })
            {
                var st = cc + tilt.At(s * 0.055f, 0f, 0.022f);
                m.Rod(st, st + tilt.F * 0.022f, 0.006f, 0.009f, 6, GearPaint.Metal);
                var an = cc + tilt.At(s * 0.075f, 0.04f, 0f);
                m.Rod(an, an + new V3(s * 0.035f, 0.095f, 0.02f), 0.006f, 0.006f, 6, GearPaint.Black);
            }
            var sc = cc + tilt.At(0f, 0.075f, 0f);
            m.Box(sc, 0.125f, 0.08f, 0.014f, tilt, GearPaint.Black); m.Box(sc + tilt.F * 0.008f, 0.112f, 0.066f, 0.003f, tilt, GearPaint.Glass);
            NeckStrap(m, f, 0.085f, 0.33f, fz, GearPaint.Black);
        }

        // Forward observer: tripod and spotting scope across the back, binoculars on the chest, field phone, headset.
        static void Observer(GearMesh m, GearFit f)
        {
            m.On = GearFit.Head;
            EarCup(m, f, -1f, 0.036f * Large, GearPaint.Dark, GearPaint.Black);
            HeadBandOver(m, f, GearPaint.Black);
            Mic(m, f, -1f, GearPaint.Black);

            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f);
            m.Box(new V3(0f, 0.43f, back - 0.045f), 0.24f, 0.27f, 0.09f, Axes.Look(Behind, Up), GearPaint.Olive, 0.93f);
            m.Box(new V3(0f, 0.535f, back - 0.05f), 0.246f, 0.05f, 0.095f, GearPaint.OliveDark);
            // Tripod: folded legs, from the left hip to above the right shoulder.
            var d = new V3(0.42f, 1f, 0f).Unit; var side = new V3(1f, -0.42f, 0f).Unit;
            var mid = new V3(0.0f, 0.52f, back - 0.115f);
            for (int i = 0; i < 3; i++)
            {
                var o = side * ((i - 1) * 0.027f) + new V3(0, 0, i == 1 ? -0.018f : 0f);
                m.Rod(mid + o - d * 0.40f, mid + o + d * 0.05f, 0.009f, 0.011f, 6, GearPaint.Black);
                m.Rod(mid + o + d * 0.05f, mid + o + d * 0.36f, 0.013f, 0.013f, 6, GearPaint.Metal);
            }
            m.Box(mid + d * 0.385f, 0.075f, 0.055f, 0.055f, new Axes { R = side, U = d, F = V3.Cross(side, d) }, GearPaint.Black);
            foreach (float s in new[] { -0.2f, 0.16f }) m.Box(mid + d * s, 0.085f, 0.022f, 0.05f, new Axes { R = side, U = d, F = V3.Cross(side, d) }, GearPaint.Tan);
            // Scope next to it, big lens up.
            var sc = mid - side * 0.082f + new V3(0, 0, 0.0f);
            m.Rod(sc - d * 0.17f, sc + d * 0.10f, 0.026f, 0.03f, 10, GearPaint.Tan);
            m.Rod(sc + d * 0.10f, sc + d * 0.20f, 0.03f, 0.043f, 10, GearPaint.Tan);
            m.Rod(sc + d * 0.20f, sc + d * 0.206f, 0.037f, 0.037f, 10, GearPaint.Glass);
            m.Rod(sc - d * 0.225f, sc - d * 0.17f, 0.018f, 0.02f, 8, GearPaint.Black);

            HangPack(m, pack, back);
            PackStraps(m, f, 0.40f, GearPaint.OliveDark);

            // Binoculars hanging on the chest.
            float fz = f.Front(0.06f, 0.36f, 0.50f) + 0.036f;
            foreach (float s in new[] { 1f, -1f })
            {
                m.Rod(new V3(s * 0.036f, 0.485f, fz), new V3(s * 0.036f, 0.43f, fz), 0.021f, 0.027f, 10, GearPaint.Black);
                m.Rod(new V3(s * 0.041f, 0.43f, fz), new V3(s * 0.041f, 0.365f, fz), 0.027f, 0.036f, 10, GearPaint.Black);
                m.Rod(new V3(s * 0.041f, 0.366f, fz), new V3(s * 0.041f, 0.362f, fz), 0.03f, 0.03f, 10, GearPaint.Glass);
            }
            m.Box(new V3(0f, 0.435f, fz), 0.04f, 0.05f, 0.028f, GearPaint.Dark);
            NeckStrap(m, f, 0.05f, 0.48f, fz, GearPaint.Black);
        }

        static void HeadBandOver(GearMesh m, GearFit f, GearPaint col)
        {
            var p = new List<V3>(); var n = new List<V3>();
            for (int i = 0; i <= 8; i++)
            {
                float t = -5f + i * 23.75f;                                        // 0 = left ear, 90 = top, 185 = right
                float el = t <= 90f ? t : 180f - t, az = t <= 90f ? -92f : 92f;
                p.Add(f.OnHead(az, Math.Min(88f, el), 0.005f)); n.Add(GearFit.Dir(az, el));
            }
            m.Strap(p, n, 0.021f * Large, 0.0075f * Large, col);
        }

        // Camouflage strips over helmet, shoulders and back.
        static void Marksman(GearMesh m, GearFit f)
        {
            uint seed = 12345;
            Func<float> rnd = () => { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; };
            var cols = new[] { GearPaint.Olive, GearPaint.OliveDark, GearPaint.Tan, GearPaint.Olive, GearPaint.Brown };
            Action<V3, V3, float> strip = (at, outward, len) =>
            {
                var side = V3.Cross(outward, Up);
                side = (side.Length < 0.1f ? new V3(1, 0, 0) : side.Unit) + new V3(0f, (rnd() - 0.5f) * 0.7f, 0f);
                side = side.Unit * (0.014f + rnd() * 0.013f);
                // Falls away from the body first, then hangs.
                var fall = new V3((rnd() - 0.5f) * 0.4f, -1f, (rnd() - 0.5f) * 0.25f);
                var hang = (fall + outward * 0.42f).Unit * (len * 0.5f); var end = (fall + outward * 0.12f).Unit * (len * 0.5f);
                var a = at + outward * 0.004f; var b = a + hang; var c = b + end;
                var col = cols[(int)(rnd() * 4.999f)];
                m.Leaf(a - side, a + side, b + side, b - side, col);
                m.Leaf(b - side, b + side, c + side * 0.35f, c - side * 0.35f, col);
            };

            m.On = GearFit.Head;
            foreach (float el in new[] { 82f, 62f, 42f, 22f, 4f })
            {
                int n = el > 80f ? 6 : el > 60f ? 11 : 16;
                for (int i = 0; i < n; i++)
                {
                    float az = (i + rnd() * 0.7f) * 360f / n, away = Math.Abs(az > 180f ? az - 360f : az);
                    if (away < 62f && el < 40f) continue;                          // the face stays free
                    var d = GearFit.Dir(az, el);
                    strip(f.OnHead(az, el, 0.004f), d, away < 62f ? 0.045f + rnd() * 0.02f : 0.075f + rnd() * 0.05f);
                }
            }
            m.On = GearFit.Chest;
            // Over the shoulders.
            foreach (float z in new[] { -0.09f, -0.03f, 0.04f })
                for (float x = -0.19f; x <= 0.191f; x += 0.038f)
                {
                    if (Math.Abs(x) < 0.05f) continue;
                    float px = x + (rnd() - 0.5f) * 0.02f;
                    strip(new V3(px, f.TopAt(px, z) + 0.006f, z), new V3(px * 3f, 0.45f, z * 5f).Unit, 0.10f + rnd() * 0.06f);
                }
            // Down the back.
            for (float y = 0.70f; y > 0.2f; y -= 0.075f)
                for (float x = -0.15f; x <= 0.151f; x += 0.0375f)
                {
                    float px = x + (rnd() - 0.5f) * 0.02f, py = y + (rnd() - 0.5f) * 0.03f;
                    strip(new V3(px, py, f.BackAt(px, py) - 0.004f), new V3(px * 1.5f, 0.1f, -1f).Unit, 0.12f + rnd() * 0.07f);
                }
        }

        // Armored vehicle crew: padded black helmet with ribs and ear cups, goggles, intercom box on the chest.
        static void Crew(GearMesh m, GearFit f)
        {
            m.On = GearFit.Head;
            Shell(m, f, 0.012f, 30f, -26f, GearPaint.Dark);
            foreach (float lean in new[] { -38f, 0f, 38f })                        // padded ribs from brow to neck
            {
                var p = new List<V3>(); var n = new List<V3>();
                for (int i = 0; i <= 9; i++)
                {
                    float t = 36f + i * 17f; double tr = t * Math.PI / 180, lr = lean * Math.PI / 180;
                    var d = new V3((float)(Math.Sin(tr) * Math.Sin(lr)), (float)(Math.Sin(tr) * Math.Cos(lr)), (float)Math.Cos(tr));
                    float el = (float)(Math.Asin(d.Y) * 180 / Math.PI), az = (float)(Math.Atan2(d.X, d.Z) * 180 / Math.PI);
                    p.Add(f.OnHead(az, el, 0.02f)); n.Add(d);
                }
                m.Strap(p, n, 0.034f, 0.022f, GearPaint.Black);
            }
            foreach (float s in new[] { 1f, -1f }) EarCup(m, f, s, 0.05f, GearPaint.Black, GearPaint.Dark);
            Mic(m, f, 1f, GearPaint.Metal);
            Goggles(m, f, 44f, 0.018f, GearPaint.Tan);

            m.On = GearFit.Chest;
            float z = f.FrontSpot(0.075f, 0.50f, 0.58f);
            m.Box(new V3(0.075f, 0.54f, z + 0.016f), 0.055f, 0.075f, 0.032f, GearPaint.Black);
            m.Rod(new V3(0.075f, 0.545f, z + 0.03f), new V3(0.075f, 0.545f, z + 0.04f), 0.015f, 0.013f, 8, GearPaint.Metal);
            m.Rod(new V3(0.075f, 0.575f, z + 0.016f), new V3(0.095f, 0.69f, Math.Max(0.06f, f.FrontAt(0.095f, 0.62f))), 0.006f, 0.006f, 5, GearPaint.Black);
        }

        // Aircrew: smooth light helmet with a dark visor, survival vest with orange pull tabs.
        static void Pilot(GearMesh m, GearFit f)
        {
            m.On = GearFit.Head;
            Shell(m, f, 0.014f, 24f, -24f, GearPaint.Shell);
            // Visor: one dark curved pane over the eyes.
            const int A = 8, E = 3; var g = new V3[A + 1, E + 1];
            float reach = 0f;
            for (int i = 0; i <= A; i++) for (int j = 0; j <= E; j++) reach = Math.Max(reach, f.HeadR(-60f + i * 15f, -8f + j * 13f));
            for (int i = 0; i <= A; i++) for (int j = 0; j <= E; j++)
            {
                float az = -60f + i * 15f, el = -8f + j * 13f;
                g[i, j] = f.C + GearFit.Dir(az, el) * ((f.HeadR(az, el) + reach) / 2f + 0.024f);
            }
            for (int i = 0; i < A; i++) for (int j = 0; j < E; j++) { m.Leaf(g[i, j], g[i + 1, j], g[i + 1, j + 1], g[i, j + 1], GearPaint.Glass); }
            HeadBand(m, f, 33f, 33f, 0.03f, 0.03f, GearPaint.Dark, -60f, 60f);
            foreach (float s in new[] { 1f, -1f }) EarCup(m, f, s, 0.05f, GearPaint.Shell, GearPaint.Dark);
            Mic(m, f, 1f, GearPaint.Black);

            m.On = GearFit.Chest;
            // Life vest collar: over the shoulders and down the chest.
            foreach (float s in new[] { 1f, -1f })
            {
                var p = new List<V3>(); var n = new List<V3>();
                Shoulder(f, s * 0.08f, 0.012f, p, n, -48f);
                p.Insert(0, new V3(0f, p[0].Y, p[0].Z));
                for (int i = 0; i <= 2; i++) { float y = 0.52f - i * 0.08f; p.Add(new V3(s * 0.08f, y, f.FrontAt(s * 0.08f, y) + 0.018f)); }
                for (int i = 0; i + 1 < p.Count; i++) m.Rod(p[i], p[i + 1], 0.03f, 0.03f, 8, GearPaint.OliveDark);
                var tab = p[p.Count - 1];
                m.Box(tab + new V3(0f, -0.03f, 0.012f), 0.03f, 0.05f, 0.016f, GearPaint.Signal);
                float bz = f.Front(0.09f, 0.20f, 0.30f);
                m.Box(new V3(s * 0.085f, 0.24f, bz + 0.02f), 0.085f, 0.095f, 0.04f, GearPaint.Olive);
                m.Box(new V3(s * 0.085f, 0.275f, bz + 0.024f), 0.09f, 0.03f, 0.042f, GearPaint.OliveDark);
            }
            float hz = f.Front(0.09f, 0.20f, 0.30f);
            var r0 = new V3(-0.085f, 0.29f, hz + 0.025f);
            m.Rod(r0, r0 + new V3(-0.02f, 0.10f, 0.02f), 0.005f, 0.004f, 5, GearPaint.Black);
        }

        // ---------- your squad's specialists (Nick, 26 Dec) ----------
        // First aid sign: white cross on a green plate, facing along a.F.
        static void AidSign(GearMesh m, V3 at, Axes a, float size)
        {
            m.Box(at, size, size, 0.006f, a, GearPaint.Green);
            m.Box(at + a.F * 0.004f, size * 0.72f, size * 0.24f, 0.005f, a, GearPaint.White);
            m.Box(at + a.F * 0.0045f, size * 0.24f, size * 0.72f, 0.005f, a, GearPaint.White);
        }

        static void Headset(GearMesh m, GearFit f)
        {
            m.On = GearFit.Head;
            foreach (float s in new[] { 1f, -1f }) EarCup(m, f, s, 0.036f * Large, GearPaint.Dark, GearPaint.Black);
            HeadBandOver(m, f, GearPaint.Black);
            Mic(m, f, -1f, GearPaint.Black);
        }

        // A launcher round standing on its fins: tail tube, body, cone.
        static void Round(GearMesh m, V3 foot, V3 up, float len)
        {
            m.Rod(foot, foot + up * (len * 0.52f), 0.016f, 0.018f, 8, GearPaint.Tan);
            m.Rod(foot + up * (len * 0.52f), foot + up * (len * 0.68f), 0.02f, 0.042f, 10, GearPaint.Olive);
            m.Rod(foot + up * (len * 0.68f), foot + up * (len * 0.93f), 0.042f, 0.012f, 10, GearPaint.Olive);
            m.Rod(foot + up * (len * 0.93f), foot + up * len, 0.01f, 0.008f, 6, GearPaint.Metal);
        }

        // The tube across the back with its round baseplate, the folded legs beside it and three shells.
        static void Mortarman(GearMesh m, GearFit f)
        {
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f);
            var plate = new V3(0f, 0.41f, back - 0.004f);
            m.Rod(plate, plate + Behind * 0.035f, 0.165f, 0.165f, 20, GearPaint.OliveDark);
            m.Rod(plate + Behind * 0.035f, plate + Behind * 0.05f, 0.11f, 0.09f, 16, GearPaint.Dark);
            var d = new V3(0.36f, 1f, 0f).Unit; var side = new V3(1f, -0.36f, 0f).Unit;
            var mid = new V3(0f, 0.52f, back - 0.10f);
            m.Rod(mid - d * 0.42f, mid + d * 0.40f, 0.042f, 0.042f, 14, GearPaint.Olive);
            m.Rod(mid + d * 0.40f, mid + d * 0.43f, 0.052f, 0.052f, 14, GearPaint.Dark);        // muzzle
            m.Rod(mid + d * 0.43f, mid + d * 0.432f, 0.036f, 0.036f, 14, GearPaint.Black);
            m.Rod(mid - d * 0.46f, mid - d * 0.42f, 0.03f, 0.05f, 12, GearPaint.Dark);          // breech
            foreach (float s in new[] { -0.16f, 0.17f }) m.Rod(mid + d * s, mid + d * (s + 0.03f), 0.05f, 0.05f, 14, GearPaint.Tan);
            foreach (float o in new[] { 0.068f, 0.09f }) m.Rod(mid + side * o - d * 0.30f, mid + side * o + d * 0.22f, 0.009f, 0.009f, 6, GearPaint.Metal);
            foreach (int i in new[] { 0, 1, 2 }) Round(m, new V3(-0.21f + i * 0.066f, 0.20f - i * 0.02f, back - 0.05f), new V3(-0.05f, 1f, 0f).Unit, 0.30f);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.OliveDark);
        }

        // A satchel with six wrapped blocks of C4 behind two webbing straps, detonators wired to the firing device on top, a reel of
        // cord on one side and pliers in a pocket on the other.
        // One block, face toward `up` x `right`: wrapper folded at the ends, a label with two printed lines, tape around it.
        static void Block(GearMesh m, V3 c, float sx, float sy, float sz, Axes a)
        {
            m.Box(c, sx, sy, sz, a, GearPaint.Tan); m.Box(c, sx * 0.13f, sy * 1.03f, sz * 1.05f, a, GearPaint.Signal);
            foreach (float s in new[] { 1f, -1f }) m.Box(c + a.R * (s * sx * 0.5f), sx * 0.05f, sy * 0.80f, sz * 0.80f, a, GearPaint.Brown);
            var l = c + a.F * (sz * 0.5f) + a.R * (sx * 0.27f); m.Box(l, sx * 0.30f, sy * 0.52f, 0.004f, a, GearPaint.White);
            foreach (float s in new[] { 0.13f, -0.10f }) m.Box(l + a.U * (sy * s) + a.F * 0.002f, sx * 0.22f, sy * 0.07f, 0.003f, a, GearPaint.Black);
        }
        static void Wire(GearMesh m, float r, GearPaint col, params V3[] p) { for (int i = 0; i + 1 < p.Length; i++) m.Rod(p[i], p[i + 1], r, r, 5, col); }
        static void Demolition(GearMesh m, GearFit f)
        {
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f); var a = Axes.Look(Behind, Up);
            m.Box(new V3(0f, 0.42f, back - 0.05f), 0.34f, 0.42f, 0.10f, a, GearPaint.OliveDark, 0.96f);
            m.Box(new V3(0f, 0.215f, back - 0.055f), 0.33f, 0.03f, 0.12f, GearPaint.Olive); m.Box(new V3(0f, 0.632f, back - 0.05f), 0.33f, 0.02f, 0.11f, GearPaint.Olive);
            foreach (float x in new[] { -0.083f, 0.083f }) foreach (float y in new[] { 0.29f, 0.42f, 0.55f })
            {
                Block(m, new V3(x, y, back - 0.13f), 0.145f, 0.105f, 0.07f, a);
                m.Rod(new V3(x + 0.045f, y + 0.045f, back - 0.13f), new V3(x + 0.045f, y + 0.066f, back - 0.13f), 0.006f, 0.006f, 6, GearPaint.Metal);      // detonator
                Wire(m, 0.0035f, x < 0f ? GearPaint.Signal : GearPaint.Green, new V3(x + 0.045f, y + 0.064f, back - 0.13f), new V3(x * 0.35f, y + 0.066f, back - 0.172f), new V3(x * 0.20f, 0.60f, back - 0.18f), new V3(x * 0.45f, 0.655f, back - 0.115f));
            }
            // Webbing with buckles, across and down.
            m.Box(new V3(0f, 0.42f, back - 0.15f), 0.024f, 0.43f, 0.05f, GearPaint.Black);
            foreach (float y in new[] { 0.355f, 0.485f }) { m.Box(new V3(0f, y, back - 0.128f), 0.345f, 0.018f, 0.082f, GearPaint.Black); m.Box(new V3(0f, y, back - 0.178f), 0.04f, 0.032f, 0.012f, GearPaint.Metal); }
            // The firing device: a box with a guarded switch, a lamp, a key and a short antenna.
            m.Box(new V3(0f, 0.665f, back - 0.07f), 0.15f, 0.06f, 0.09f, GearPaint.Dark); m.Box(new V3(0f, 0.697f, back - 0.07f), 0.155f, 0.008f, 0.095f, GearPaint.Black);
            m.Box(new V3(0.035f, 0.709f, back - 0.07f), 0.034f, 0.022f, 0.034f, GearPaint.Signal); m.Rod(new V3(-0.015f, 0.70f, back - 0.09f), new V3(-0.015f, 0.71f, back - 0.09f), 0.008f, 0.007f, 6, GearPaint.Green);
            m.Rod(new V3(-0.015f, 0.70f, back - 0.05f), new V3(-0.015f, 0.72f, back - 0.05f), 0.005f, 0.005f, 6, GearPaint.Metal); m.Rod(new V3(-0.058f, 0.70f, back - 0.05f), new V3(-0.062f, 0.82f, back - 0.055f), 0.005f, 0.003f, 6, GearPaint.Black);
            // The reel on his left, the pocket on his right.
            var hub = new V3(-0.175f, 0.36f, back - 0.055f); foreach (float s in new[] { 0f, 0.036f }) m.Rod(hub - new V3(s, 0f, 0f), hub - new V3(s + 0.006f, 0f, 0f), 0.062f, 0.062f, 14, GearPaint.Dark);
            for (int i = 0; i < 3; i++) m.Rod(hub - new V3(0.006f + i * 0.010f, 0f, 0f), hub - new V3(0.015f + i * 0.010f, 0f, 0f), 0.052f, 0.052f, 14, i == 1 ? GearPaint.Signal : GearPaint.Tan);
            m.Box(new V3(0.19f, 0.33f, back - 0.055f), 0.045f, 0.16f, 0.085f, GearPaint.Olive); m.Box(new V3(0.19f, 0.405f, back - 0.055f), 0.049f, 0.03f, 0.089f, GearPaint.OliveDark);
            foreach (float s in new[] { -0.018f, 0.018f }) m.Rod(new V3(0.19f, 0.41f, back - 0.055f + s), new V3(0.19f, 0.50f, back - 0.055f + s * 1.5f), 0.009f, 0.007f, 6, GearPaint.Signal);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.OliveDark);
        }

        // Set up and ready: +z is where it fires, the origin is on the ground under the baseplate.
        public static readonly V3 MortarTilt = new V3(0f, 0.966f, 0.259f), MortarMuzzle = new V3(0f, 0.04f, -0.02f) + new V3(0f, 0.966f, 0.259f) * 1.18f;
        public static GearMesh BuildMortar()
        {
            var m = new GearMesh(); var d = MortarTilt; var foot = new V3(0f, 0.04f, -0.02f);
            m.Rod(new V3(0f, 0f, 0f), new V3(0f, 0.035f, 0f), 0.27f, 0.25f, 24, GearPaint.OliveDark);
            m.Rod(new V3(0f, 0.035f, 0f), new V3(0f, 0.07f, 0f), 0.10f, 0.07f, 14, GearPaint.Dark);
            m.Rod(foot, foot + d * 1.14f, 0.055f, 0.055f, 18, GearPaint.Olive);
            m.Rod(foot + d * 1.14f, MortarMuzzle, 0.068f, 0.068f, 18, GearPaint.Dark);
            m.Rod(MortarMuzzle, MortarMuzzle + d * 0.002f, 0.048f, 0.048f, 18, GearPaint.Black);
            m.Rod(foot + d * 0.30f, foot + d * 0.34f, 0.064f, 0.064f, 18, GearPaint.Dark);
            var collar = foot + d * 0.82f;
            m.Rod(collar - d * 0.03f, collar + d * 0.03f, 0.075f, 0.075f, 18, GearPaint.Metal);
            var yoke = collar + new V3(0f, -0.04f, 0.13f);
            m.Rod(collar, yoke, 0.022f, 0.022f, 8, GearPaint.Metal);
            foreach (float s in new[] { 1f, -1f })
            {
                var end = new V3(s * 0.30f, 0.01f, 0.62f);
                m.Rod(yoke, end, 0.018f, 0.014f, 8, GearPaint.Dark);
                m.Rod(end, end + new V3(0f, 0.02f, 0f), 0.045f, 0.04f, 10, GearPaint.Dark);
            }
            m.Rod(new V3(0.17f, 0.44f, 0.41f), new V3(-0.17f, 0.44f, 0.41f), 0.008f, 0.008f, 6, GearPaint.Metal);
            // The sight you look into, on the left of the tube.
            var eye = collar + new V3(-0.10f, 0.02f, 0f);
            m.Rod(collar, eye, 0.014f, 0.014f, 6, GearPaint.Metal);
            m.Box(eye, 0.06f, 0.09f, 0.08f, GearPaint.Black);
            m.Rod(eye + new V3(0f, 0.02f, -0.04f), eye + new V3(0f, 0.03f, -0.10f), 0.02f, 0.024f, 10, GearPaint.Dark);
            // Shell crate on the soldier's side.
            var c = new V3(0.62f, 0f, 0.62f);
            m.Box(c + new V3(0f, 0.11f, 0f), 0.46f, 0.22f, 0.30f, GearPaint.OliveDark);
            m.Box(c + new V3(0f, 0.11f, 0.152f), 0.20f, 0.06f, 0.006f, GearPaint.Signal);
            for (int i = 0; i < 6; i++) Round(m, c + new V3(-0.15f + i % 3 * 0.15f, 0.14f, i < 3 ? -0.07f : 0.07f), Up, 0.36f);
            return m;
        }
        // One round, tail at the origin, nose up.
        public static GearMesh BuildShell() { var m = new GearMesh(); Round(m, new V3(0f, 0f, 0f), Up, 0.40f); return m; }

        // Three rounds sticking out of a tall carrier on the back.
        static void AntiTank(GearMesh m, GearFit f)
        {
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f), z = back - 0.06f;
            m.Box(new V3(0f, 0.40f, z), 0.27f, 0.30f, 0.11f, Axes.Look(Behind, Up), GearPaint.OliveDark, 0.95f);
            m.Box(new V3(0f, 0.535f, z), 0.28f, 0.03f, 0.12f, GearPaint.Black);
            m.Box(new V3(0f, 0.33f, z - 0.055f), 0.28f, 0.03f, 0.012f, GearPaint.Black);
            foreach (int i in new[] { -1, 0, 1 })
                Round(m, new V3(i * 0.085f, 0.40f, z), new V3(i * 0.10f, 1f, -0.06f).Unit, 0.50f);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.OliveDark);
        }

        // A radio set with its panel up, a long whip antenna on one side and a short one on the other, headset.
        static void Radio(GearMesh m, GearFit f)
        {
            Headset(m, f);
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f), z = back - 0.07f;
            m.Box(new V3(0f, 0.44f, z), 0.29f, 0.34f, 0.14f, Axes.Look(Behind, Up), GearPaint.Olive, 0.97f);
            m.Box(new V3(0f, 0.62f, z), 0.27f, 0.03f, 0.13f, GearPaint.Dark);
            foreach (float s in new[] { 1f, -1f }) m.Box(new V3(s * 0.155f, 0.38f, z), 0.04f, 0.16f, 0.09f, GearPaint.OliveDark);
            foreach (float x in new[] { -0.06f, 0f, 0.06f }) m.Rod(new V3(x, 0.632f, z), new V3(x, 0.655f, z), 0.014f, 0.012f, 8, GearPaint.Metal);
            var a = new V3(-0.115f, 0.63f, z);
            m.Rod(a, a + new V3(0f, 0.07f, 0f), 0.013f, 0.009f, 8, GearPaint.Black);
            m.Rod(a + new V3(0f, 0.07f, 0f), a + new V3(-0.10f, 0.92f, -0.06f), 0.0065f, 0.003f, 5, GearPaint.Black);
            var b = new V3(0.115f, 0.63f, z);
            m.Rod(b, b + new V3(0.02f, 0.27f, -0.01f), 0.009f, 0.007f, 6, GearPaint.Black);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.OliveDark);
            // Handset on the strap.
            float fz = f.FrontSpot(-0.095f, 0.47f, 0.59f) + 0.024f;
            m.Box(new V3(-0.095f, 0.53f, fz), 0.032f, 0.13f, 0.026f, GearPaint.Black);
            foreach (float y in new[] { 0.475f, 0.585f }) m.Box(new V3(-0.095f, y, fz + 0.01f), 0.042f, 0.034f, 0.034f, GearPaint.Dark);
        }

        // First aid pack with the sign on its back over an ammunition box, a smaller bag with a sign on the chest.
        static void Support(GearMesh m, GearFit f)
        {
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f), z = back - 0.075f;
            var bk = Axes.Look(Behind, Up);
            // Medic pack on top, ammo box strapped under it.
            m.Box(new V3(0f, 0.505f, z), 0.30f, 0.20f, 0.15f, bk, GearPaint.Tan, 0.94f);
            m.Box(new V3(0f, 0.612f, z), 0.285f, 0.025f, 0.14f, GearPaint.Brown);
            foreach (float s in new[] { 1f, -1f }) m.Box(new V3(s * 0.168f, 0.485f, z), 0.05f, 0.12f, 0.10f, GearPaint.Brown);
            AidSign(m, new V3(0f, 0.505f, z - 0.078f), bk, 0.17f);
            var c = new V3(0f, 0.325f, back - 0.080f);
            m.Box(c, 0.34f, 0.115f, 0.14f, GearPaint.OliveDark);
            m.Box(c + new V3(0f, 0.062f, 0f), 0.35f, 0.014f, 0.15f, GearPaint.Olive);
            m.Box(c + new V3(0f, -0.005f, -0.073f), 0.22f, 0.04f, 0.004f, GearPaint.Signal);             // stencil band: ammunition
            foreach (float s in new[] { 1f, -1f }) m.Box(c + new V3(s * 0.175f, 0.02f, 0f), 0.012f, 0.05f, 0.05f, GearPaint.Metal);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.Brown);
            float fz = f.Front(0.10f, 0.26f, 0.38f) + 0.03f;
            m.Box(new V3(0.04f, 0.32f, fz), 0.17f, 0.12f, 0.055f, GearPaint.Tan);
            AidSign(m, new V3(0.04f, 0.32f, fz + 0.03f), Axes.World, 0.085f);
        }

        // A round ammunition drum on a pack frame, a cartridge belt across the chest.
        static void Gunner(GearMesh m, GearFit f)
        {
            m.On = GearFit.Chest;
            // One big round drum: nobody else has a round shape on the back.
            int pack = m.V.Count; float back = PackBack(f);
            foreach (float s in new[] { 1f, -1f }) m.Box(new V3(s * 0.09f, 0.45f, back - 0.010f), 0.022f, 0.36f, 0.022f, GearPaint.Metal);
            const float Y = 0.445f, R = 0.175f;
            m.Rod(new V3(0f, Y, back - 0.022f), new V3(0f, Y, back - 0.150f), R, R, 24, GearPaint.OliveDark);
            foreach (float z in new[] { 0.026f, 0.134f }) m.Rod(new V3(0f, Y, back - z), new V3(0f, Y, back - z - 0.012f), R + 0.008f, R + 0.008f, 24, GearPaint.Olive);
            m.Rod(new V3(0f, Y, back - 0.150f), new V3(0f, Y, back - 0.156f), 0.115f, 0.115f, 24, GearPaint.Black);
            m.Rod(new V3(0f, Y, back - 0.156f), new V3(0f, Y, back - 0.162f), 0.092f, 0.092f, 24, GearPaint.Signal);
            m.Rod(new V3(0f, Y, back - 0.162f), new V3(0f, Y, back - 0.174f), 0.060f, 0.048f, 16, GearPaint.Metal);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.OliveDark);
            // Belt from the left shoulder to the right hip, rounds side by side.
            const int N = 17; V3 last = new V3();
            var p = new List<V3>(); var n = new List<V3>();
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N, x = -0.135f + 0.27f * t, y = 0.63f - 0.40f * t;
                var at = new V3(x, y, f.FrontAt(x, y) + 0.016f);
                p.Add(at); n.Add(Ahead);
                if (i > 0)
                {
                    var along = (at - last).Unit; var across = V3.Cross(along, Ahead).Unit; var o = (at + last) * 0.5f + Ahead * 0.012f;
                    m.Rod(o - across * 0.035f, o + across * 0.018f, 0.0085f, 0.0085f, 6, GearPaint.Tan);
                    m.Rod(o + across * 0.018f, o + across * 0.042f, 0.007f, 0.002f, 6, GearPaint.Brown);
                }
                last = at;
            }
            m.Strap(p, n, 0.05f, 0.008f, GearPaint.Black);
        }

        // Tool case and a big wrench across the back, goggles, tool pouches on the belt.
        static void Engineer(GearMesh m, GearFit f)
        {
            m.On = GearFit.Head;
            Goggles(m, f, 44f, 0f, GearPaint.Signal);
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f), z = back - 0.055f;
            m.Box(new V3(0f, 0.42f, z), 0.30f, 0.30f, 0.11f, GearPaint.Dark);
            m.Box(new V3(0f, 0.50f, z), 0.306f, 0.012f, 0.114f, GearPaint.Black);
            foreach (float s in new[] { 1f, -1f }) m.Box(new V3(s * 0.09f, 0.50f, z - 0.058f), 0.03f, 0.05f, 0.01f, GearPaint.Metal);
            var d = new V3(0.62f, 1f, 0f).Unit; var side = new V3(1f, -0.62f, 0f).Unit;
            var mid = new V3(0f, 0.47f, z - 0.075f);
            var ax = new Axes { R = side, U = d, F = V3.Cross(side, d) };
            m.Box(mid, 0.042f, 0.56f, 0.018f, ax, GearPaint.Metal);
            foreach (float e in new[] { 1f, -1f })                                 // open jaws at both ends
            {
                m.Box(mid + d * (e * 0.285f), 0.10f, 0.045f, 0.026f, ax, GearPaint.Metal);
                foreach (float s in new[] { 1f, -1f }) m.Box(mid + d * (e * 0.33f) + side * (s * 0.036f), 0.028f, 0.065f, 0.026f, ax, GearPaint.Metal);
            }
            foreach (float s in new[] { -0.18f, 0.18f }) m.Box(mid + d * s, 0.06f, 0.03f, 0.03f, ax, GearPaint.Black);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.Black);
            float hz = f.Front(0.10f, 0.12f, 0.22f) + 0.022f;
            foreach (float s in new[] { 1f, -1f })
            {
                m.Box(new V3(s * 0.09f, 0.17f, hz), 0.10f, 0.11f, 0.045f, GearPaint.Brown);
                m.Rod(new V3(s * 0.11f, 0.17f, hz + 0.004f), new V3(s * 0.11f, 0.275f, hz + 0.004f), 0.009f, 0.009f, 6, GearPaint.Signal);
                m.Rod(new V3(s * 0.07f, 0.17f, hz + 0.004f), new V3(s * 0.07f, 0.255f, hz + 0.004f), 0.006f, 0.006f, 6, GearPaint.Metal);
            }
        }

        // Dog handler (SO-09): the padded bite sleeve rolled across the top of his pack, a coiled signal orange leash, a headset.
        static void Handler(GearMesh m, GearFit f)
        {
            Headset(m, f);
            m.On = GearFit.Chest;
            int pack = m.V.Count; float back = PackBack(f), z = back - 0.055f;
            m.Box(new V3(0f, 0.41f, z), 0.25f, 0.28f, 0.11f, Axes.Look(Behind, Up), GearPaint.OliveDark, 0.92f);
            var roll = new V3(0f, 0.585f, back - 0.075f);
            m.Rod(roll - new V3(0.19f, 0f, 0f), roll + new V3(0.19f, 0f, 0f), 0.072f, 0.060f, 14, GearPaint.Tan);
            foreach (float s in new[] { -0.10f, 0.09f }) m.Rod(roll + new V3(s, 0f, 0f), roll + new V3(s + 0.028f, 0f, 0f), 0.076f, 0.076f, 14, GearPaint.Brown);
            const int N = 16; var c = new V3(0f, 0.40f, z - 0.064f);
            for (int ring = 0; ring < 2; ring++)
                for (int i = 0; i < N; i++)
                {
                    double a = i * Math.PI * 2 / N, b = (i + 1) * Math.PI * 2 / N; float r = 0.095f - ring * 0.022f;
                    m.Rod(c + new V3((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, 0f), c + new V3((float)Math.Cos(b) * r, (float)Math.Sin(b) * r, 0f), 0.010f, 0.010f, 6, GearPaint.Signal);
                }
            m.Box(c + new V3(0f, 0.095f, -0.004f), 0.03f, 0.05f, 0.02f, GearPaint.Metal);
            HangPack(m, pack, back);
            PackStraps(m, f, 0.38f, GearPaint.Brown);
            float fz = f.Front(0.10f, 0.20f, 0.32f) + 0.028f;
            m.Box(new V3(0.09f, 0.25f, fz), 0.11f, 0.12f, 0.055f, GearPaint.Brown);            // treats
            m.Box(new V3(0.09f, 0.312f, fz), 0.116f, 0.014f, 0.061f, GearPaint.Black);
        }

        // ---------- equipment lying next to the body (origin on the ground, metres) ----------
        public static GearMesh BuildKit(SquadJob job)
        {
            var m = new GearMesh();
            m.Box(new V3(0f, 0.12f, 0f), 0.62f, 0.24f, 0.40f, GearPaint.OliveDark);
            m.Box(new V3(0f, 0.245f, 0f), 0.64f, 0.02f, 0.42f, GearPaint.Black);
            foreach (float s in new[] { 1f, -1f }) m.Box(new V3(s * 0.2f, 0.20f, 0.205f), 0.05f, 0.08f, 0.02f, GearPaint.Metal);
            m.Box(new V3(0f, 0.12f, 0.203f), 0.22f, 0.07f, 0.006f, GearPaint.Signal);
            if (job == SquadJob.Drone)
            {
                foreach (float s in new[] { 1f, -1f }) m.Box(new V3(0f, 0.31f, 0f), 0.04f, 0.02f, 0.56f, Axes.Look(new V3(s, 0f, 1f), Up), GearPaint.Black);
                m.Box(new V3(0f, 0.32f, 0f), 0.11f, 0.06f, 0.18f, GearPaint.Shell);
                foreach (float x in new[] { 0.198f, -0.198f }) foreach (float z in new[] { 0.198f, -0.198f })
                {
                    m.Rod(new V3(x, 0.30f, z), new V3(x, 0.35f, z), 0.022f, 0.022f, 8, GearPaint.Metal);
                    m.Box(new V3(x, 0.355f, z), 0.24f, 0.005f, 0.022f, GearPaint.Shell);
                }
            }
            else if (job == SquadJob.Radio)
            {
                m.Box(new V3(0f, 0.34f, 0f), 0.42f, 0.17f, 0.26f, GearPaint.Olive);
                m.Box(new V3(0f, 0.34f, 0.132f), 0.36f, 0.12f, 0.006f, GearPaint.Dark);
                foreach (float x in new[] { -0.1f, 0f, 0.1f }) m.Rod(new V3(x, 0.33f, 0.13f), new V3(x, 0.33f, 0.155f), 0.018f, 0.015f, 8, GearPaint.Metal);
                m.Rod(new V3(-0.17f, 0.42f, -0.08f), new V3(-0.25f, 1.45f, -0.12f), 0.009f, 0.004f, 6, GearPaint.Black);
            }
            else if (job == SquadJob.Demolition)
            {
                // Open tray: foam around six blocks, the firing device, its reel and wires.
                var flat = new Axes { R = new V3(1f, 0f, 0f), U = Behind, F = Up };                  // labels up, to be read from the front
                foreach (float s in new[] { 1f, -1f }) { m.Box(new V3(s * 0.305f, 0.275f, 0f), 0.02f, 0.05f, 0.42f, GearPaint.OliveDark); m.Box(new V3(0f, 0.275f, s * 0.205f), 0.60f, 0.05f, 0.02f, GearPaint.OliveDark); }
                m.Box(new V3(0f, 0.262f, 0f), 0.59f, 0.02f, 0.39f, GearPaint.Dark);
                foreach (float x in new[] { -0.215f, -0.055f, 0.105f }) foreach (float z in new[] { -0.095f, 0.095f })
                {
                    Block(m, new V3(x, 0.30f, z), 0.145f, 0.15f, 0.07f, flat); m.Rod(new V3(x - 0.045f, 0.33f, z), new V3(x - 0.045f, 0.36f, z), 0.007f, 0.007f, 6, GearPaint.Metal);
                    Wire(m, 0.0035f, z < 0f ? GearPaint.Signal : GearPaint.Green, new V3(x - 0.045f, 0.358f, z), new V3(x, 0.352f, z * 0.3f), new V3(0.19f, 0.348f, z * 0.2f), new V3(0.225f, 0.345f, 0.06f));
                }
                m.Box(new V3(0.24f, 0.305f, 0.09f), 0.09f, 0.08f, 0.14f, GearPaint.Dark); m.Box(new V3(0.24f, 0.352f, 0.115f), 0.036f, 0.018f, 0.04f, GearPaint.Signal); m.Rod(new V3(0.24f, 0.345f, 0.055f), new V3(0.24f, 0.355f, 0.055f), 0.009f, 0.008f, 6, GearPaint.Green);
                m.Rod(new V3(0.212f, 0.34f, 0.04f), new V3(0.205f, 0.50f, 0.03f), 0.005f, 0.003f, 6, GearPaint.Black);
                m.Rod(new V3(0.24f, 0.275f, -0.10f), new V3(0.24f, 0.282f, -0.10f), 0.062f, 0.062f, 14, GearPaint.Black); m.Rod(new V3(0.24f, 0.28f, -0.10f), new V3(0.24f, 0.325f, -0.10f), 0.048f, 0.048f, 14, GearPaint.Signal); m.Rod(new V3(0.24f, 0.322f, -0.10f), new V3(0.24f, 0.33f, -0.10f), 0.062f, 0.062f, 14, GearPaint.Black);
                // Carry handles and steel corners.
                foreach (float s in new[] { 1f, -1f })
                {
                    Wire(m, 0.009f, GearPaint.Metal, new V3(s * 0.31f, 0.15f, -0.07f), new V3(s * 0.345f, 0.13f, -0.07f), new V3(s * 0.345f, 0.13f, 0.07f), new V3(s * 0.31f, 0.15f, 0.07f));
                    foreach (float z in new[] { 1f, -1f }) m.Box(new V3(s * 0.295f, 0.03f, z * 0.185f), 0.05f, 0.05f, 0.05f, GearPaint.Metal);
                }
            }
            else if (job == SquadJob.Mortar)
            {
                m.Rod(new V3(-0.60f, 0.315f, -0.04f), new V3(0.52f, 0.315f, -0.04f), 0.06f, 0.06f, 16, GearPaint.Olive);
                m.Rod(new V3(0.52f, 0.315f, -0.04f), new V3(0.58f, 0.315f, -0.04f), 0.075f, 0.075f, 16, GearPaint.Dark);
                m.Rod(new V3(0.12f, 0.02f, 0.225f), new V3(0.12f, 0.06f, 0.31f), 0.02f, 0.02f, 6, GearPaint.Metal);
                m.Rod(new V3(-0.42f, 0.0f, 0.32f), new V3(-0.42f, 0.04f, 0.32f), 0.25f, 0.24f, 20, GearPaint.Dark);     // baseplate
                Round(m, new V3(-0.25f, 0.29f, 0.12f), new V3(1f, 0f, 0f), 0.42f);
            }
            else
            {
                m.Rod(new V3(-0.52f, 0.31f, 0.06f), new V3(0.44f, 0.31f, 0.06f), 0.05f, 0.05f, 12, GearPaint.Olive);
                m.Rod(new V3(-0.60f, 0.31f, 0.06f), new V3(-0.52f, 0.31f, 0.06f), 0.075f, 0.05f, 12, GearPaint.Dark);
                m.Box(new V3(0.08f, 0.225f, 0.06f), 0.03f, 0.10f, 0.03f, GearPaint.Black);
                m.Box(new V3(0f, 0.38f, 0.06f), 0.12f, 0.05f, 0.03f, GearPaint.Black);
                Round(m, new V3(-0.25f, 0.30f, -0.10f), new V3(1f, 0f, 0f), 0.5f);
            }
            return m;
        }
    }
}
