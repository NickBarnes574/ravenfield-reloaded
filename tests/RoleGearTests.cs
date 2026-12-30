// Role gear (RoleGearModel.cs): who wears what, the measuring of a skin, and that every item sits outside the body it is
// put on: a thin and a bulky test body, a rig in other units that faces the other way, and a skin that can't be measured.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class RoleGearTests
{
    static int run, failed;
    static void True(bool b, string what) { run++; if (!b) { failed++; Console.WriteLine("FAIL RoleGear " + what); } }
    static void Near(float want, float got, float tol, string what) { True(Math.Abs(want - got) <= tol, what + ": want " + want + " got " + got); }

    // Bone positions of the game's rig in gear space (metres).
    static V3[] Bones()
    {
        var b = new V3[GearFit.Bones];
        b[GearFit.Head] = new V3(0f, GearFit.HipsToHead, 0f); b[GearFit.Spine] = new V3(0f, 0.200f, 0f); b[GearFit.Chest] = new V3(0f, 0.448f, 0f);
        b[GearFit.ArmR] = new V3(0.162f, 0.706f, 0f); b[GearFit.ArmL] = new V3(-0.162f, 0.706f, 0f);
        return b;
    }

    // Two boxes: trunk and head. half = half depth of the trunk, r = half size of the head.
    static void Body(float half, float r, out V3[] v, out int[] t, out int[] bone)
    {
        var vs = new List<V3>(); var ts = new List<int>(); var bs = new List<int>();
        Action<V3, V3, int> box = (lo, hi, b) =>
        {
            int o = vs.Count;
            for (int i = 0; i < 8; i++) { vs.Add(new V3((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z)); bs.Add(b); }
            foreach (var q in new[] { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 }, new[] { 2, 6, 7, 3 }, new[] { 0, 1, 5, 4 } })
                ts.AddRange(new[] { o + q[0], o + q[1], o + q[2], o + q[0], o + q[2], o + q[3] });
        };
        box(new V3(-0.2f, 0f, -half), new V3(0.2f, 0.74f, half), GearFit.Chest);
        box(new V3(-r, 0.80f, -r), new V3(r, 0.80f + 2f * r + 0.02f, r), GearFit.Head);
        v = vs.ToArray(); t = ts.ToArray(); bone = bs.ToArray();
    }

    static GearSkin Skin(float half, float r)
    {
        V3[] v; int[] t, b; Body(half, r, out v, out t, out b);
        return GearSkin.From(v, t, b, Bones());
    }

    static readonly GearRole[] packOnly = { GearRole.AntiTank, GearRole.Support, GearRole.Gunner, GearRole.Mortarman, GearRole.Demolition };   // told by what they carry
    static readonly GearRole[] All = { GearRole.DroneOperator, GearRole.Observer, GearRole.Marksman, GearRole.Crew, GearRole.Pilot, GearRole.AntiTank, GearRole.Radio, GearRole.Support, GearRole.Gunner, GearRole.Engineer, GearRole.Handler, GearRole.Mortarman, GearRole.Demolition };

    public static int Run()
    {
        // ---------- who wears what ----------
        True(RoleGearModel.CrewRole(true, false, false, true) == GearRole.Crew, "tank driver");
        True(RoleGearModel.CrewRole(true, false, true, false) == GearRole.Pilot, "pilot");
        True(RoleGearModel.CrewRole(true, false, true, true) == GearRole.Pilot, "armored aircraft is still aircrew");
        True(RoleGearModel.CrewRole(false, false, true, false) == GearRole.None, "helicopter passenger");
        True(RoleGearModel.CrewRole(true, false, false, false) == GearRole.None, "jeep driver");
        True(RoleGearModel.CrewRole(true, true, false, true) == GearRole.None, "fixed gun");
        True(RoleGearModel.Pick(GearRole.Observer, GearRole.Crew, GearRole.None) == GearRole.Observer, "the mission's role wins over a seat");
        True(RoleGearModel.Pick(GearRole.None, GearRole.None, GearRole.Crew) == GearRole.Crew, "a crew that bails out keeps its gear");
        True(RoleGearModel.Pick(GearRole.None, GearRole.Pilot, GearRole.Crew) == GearRole.Pilot, "tank crew takes a helicopter");
        True(RoleGearModel.Pick(GearRole.None, GearRole.None, GearRole.Observer) == GearRole.None, "a role that ended is taken off");

        // ---------- measuring ----------
        var thin = new GearFit(Skin(0.12f, 0.11f)); var bulky = new GearFit(Skin(0.22f, 0.15f));
        True(thin.Measured && bulky.Measured, "both bodies measured");
        Near(-0.12f, thin.Back(0.1f, 0.3f, 0.6f), 0.001f, "thin back"); Near(-0.22f, bulky.Back(0.1f, 0.3f, 0.6f), 0.001f, "bulky back");
        Near(0.22f, bulky.Front(0.1f, 0.3f, 0.6f), 0.001f, "bulky chest"); Near(0.74f, thin.TopAt(0.1f, 0f), 0.001f, "shoulder");
        Near(0.11f, thin.HeadR(90f, 0f), 0.001f, "side of the head"); Near(0.15f, bulky.HeadR(180f, 0f), 0.001f, "back of the head");
        Near(-0.30f, new GearFit(Skin(0.9f, 0.11f)).Back(0.1f, 0.3f, 0.6f), 0.001f, "a cape or wing doesn't push the pack away");
        Near(0.10f, RoleGearModel.PackShift(bulky, thin), 0.001f, "radio pack moves back"); Near(0f, RoleGearModel.PackShift(thin, bulky), 0f, "radio pack never moves in");

        // ---------- the gear ----------
        foreach (var role in All)
            foreach (var body in new[] { new KeyValuePair<string, GearFit>("thin", thin), new KeyValuePair<string, GearFit>("bulky", bulky), new KeyValuePair<string, GearFit>("unmeasured", new GearFit(null)) })
            {
                var m = RoleGearModel.Build(role, body.Value); string n = role + " on " + body.Key;
                True(m.T.Count > 300 && m.T.Count / 3 < 3000, n + ": size " + m.T.Count / 3);
                True(m.V.Count == m.N.Count && m.V.Count == m.Paint.Count && m.V.Count == m.Bone.Count && m.T.All(i => i >= 0 && i < m.V.Count), n + ": lists match");
                True(m.V.All(p => !float.IsNaN(p.X + p.Y + p.Z) && Math.Abs(p.X) < 0.52f && p.Y > -0.35f && p.Y < (role == GearRole.Radio ? 2.6f : 1.5f) && Math.Abs(p.Z) < 0.75f), n + ": within reach of the body");
                True(m.N.All(p => Math.Abs(p.Length - 1f) < 0.001f), n + ": normals");
                True(m.Bone.All(b => b == GearFit.Head || b == GearFit.Chest), n + ": bones");
                True(m.Bone.Contains(GearFit.Chest) && (m.Bone.Contains(GearFit.Head) || packOnly.Contains(role)), n + ": something on the head and on the body");
            }
        // Nothing disappears inside a bulky skin: most of the gear is outside both boxes.
        foreach (var role in All)
        {
            var m = RoleGearModel.Build(role, bulky);
            int inside = m.V.Count(p => (Math.Abs(p.X) < 0.195f && p.Y < 0.735f && Math.Abs(p.Z) < 0.215f) || (Math.Abs(p.X) < 0.145f && p.Y > 0.80f && p.Y < 1.115f && Math.Abs(p.Z) < 0.145f));
            True(inside < m.V.Count * 0.25f, role + ": " + inside + " of " + m.V.Count + " points inside a bulky skin");
        }
        // Surfaces face outward (closed shapes have a positive volume).
        foreach (var role in new[] { GearRole.DroneOperator, GearRole.Observer, GearRole.AntiTank, GearRole.Radio, GearRole.Support, GearRole.Gunner, GearRole.Engineer, GearRole.Handler, GearRole.Mortarman, GearRole.Demolition })
        {
            var m = RoleGearModel.Build(role, thin); double vol = 0;
            for (int i = 0; i < m.T.Count; i += 3) vol += V3.Dot(m.V[m.T[i]], V3.Cross(m.V[m.T[i + 1]], m.V[m.T[i + 2]])) / 6.0;
            True(vol > 0.001, role + ": faces point outward (" + vol + ")");
        }

        foreach (var job in new[] { SquadJob.Drone, SquadJob.Radio, SquadJob.AntiTank, SquadJob.Mortar, SquadJob.Demolition })
        {
            var m = RoleGearModel.BuildKit(job); double vol = 0;
            for (int i = 0; i < m.T.Count; i += 3) vol += V3.Dot(m.V[m.T[i]], V3.Cross(m.V[m.T[i + 1]], m.V[m.T[i + 2]])) / 6.0;
            True(vol > 0.01 && m.V.All(p => p.Y > -0.01f), job + " kit: closed and on the ground (" + vol + ")");
        }

        foreach (var m in new[] { RoleGearModel.BuildMortar(), RoleGearModel.BuildShell() })
        {
            double vol = 0;
            for (int i = 0; i < m.T.Count; i += 3) vol += V3.Dot(m.V[m.T[i]], V3.Cross(m.V[m.T[i + 1]], m.V[m.T[i + 2]])) / 6.0;
            True(vol > 0.0005 && m.V.All(p => p.Y > -0.01f), "mortar set up: closed and on the ground (" + vol + ")");
        }

        // ---------- another rig space: centimetres, z up, turned around ----------
        V3[] v; int[] t, bn; Body(0.22f, 0.15f, out v, out t, out bn);
        Func<V3, V3> to = p => new V3(-p.X * 100f + 5f, p.Z * 100f, p.Y * 100f + 70f);
        var other = GearSkin.From(v.Select(to).ToArray(), t, bn, Bones().Select(to).ToArray());
        True(other != null, "other rig accepted"); Near(100f, other.Unit, 0.01f, "unit");
        Near(-0.22f, new GearFit(other).Back(0.1f, 0.3f, 0.6f), 0.001f, "same measurements");
        var q0 = new V3(0.1f, 0.5f, -0.3f); True((other.ToMesh(q0) - to(q0)).Length < 0.01f, "and back to its own space");
        // An older Workshop skin: the game adds the hips bone with an empty bind pose, so it reads as the mesh origin on the
        // ground. Reading it as the hips made the gear almost twice too large and too low (0.85.20.53 to .55).
        Func<V3, V3> feet = p => new V3(p.X, p.Z, p.Y + 0.688f);
        var oldBones = Bones().Select(feet).ToArray(); oldBones[GearFit.Hips] = new V3();
        var old = GearSkin.From(v.Select(feet).ToArray(), t, bn, oldBones);
        Near(1f, old.Unit, 0.01f, "older rig: true size"); True((old.Origin - new V3(0f, 0f, 0.688f)).Length < 0.01f, "older rig: hips found");
        Near(-0.22f, new GearFit(old).Back(0.1f, 0.3f, 0.6f), 0.005f, "older rig: same measurements");

        // ---------- packs: large enough to tell apart, high on the back ----------
        foreach (var role in new[] { GearRole.DroneOperator, GearRole.Observer, GearRole.AntiTank, GearRole.Radio, GearRole.Support, GearRole.Gunner, GearRole.Engineer, GearRole.Handler, GearRole.Mortarman, GearRole.Demolition })
            foreach (var body in new[] { thin, bulky })
            {
                var m = RoleGearModel.Build(role, body); float back = body.Back(0.1f, 0.38f, 0.70f);
                var pack = m.V.Where((p, i) => m.Bone[i] == GearFit.Chest && p.Z < back + 0.005f).ToList();
                float lo = pack.Min(p => p.Y), hi = pack.Max(p => p.Y), wide = pack.Max(p => p.X) - pack.Min(p => p.X);
                True(hi > 0.68f && (lo + hi) / 2f > 0.35f, role + ": the pack hangs too low, " + lo + " to " + hi);
                True(wide > 0.42f, role + ": the pack is too small to recognize, " + wide);
                True(pack.Max(p => p.Z) > back - 0.03f, role + ": a gap behind the back");
            }

        // Headgear rests on the helmet: every item's nearest point is on or inside the head surface.
        foreach (var role in new[] { GearRole.DroneOperator, GearRole.Engineer, GearRole.Crew })
            foreach (var body in new[] { thin, bulky })
            {
                var m = RoleGearModel.Build(role, body); float r = body.HeadR(0f, 34f);
                var goggles = m.V.Where((p, i) => m.Bone[i] == GearFit.Head && m.Paint[i] != GearPaint.Black && m.Paint[i] != GearPaint.Dark && V3.Dot(p - body.C, GearFit.Dir(0f, 34f)) > 0.02f).ToList();
                True(goggles.Min(p => V3.Dot(p - body.C, GearFit.Dir(0f, 34f))) < r, role + ": goggles float in front of the helmet");
                // On a helmet as wide as the goggles their outer edges touch it too (a bare head is narrower than they are;
                // the tank crew's sit on its padded helmet, a little further out).
                if (body == bulky) True(goggles.Where(p => Math.Abs(p.X) > 0.09f).Any(p => (p - body.C).Length < r + (role == GearRole.Crew ? 0.05f : 0.03f)), role + ": the edges of the goggles stand off the helmet");
            }

        True(GearSkin.From(v, t, bn, new V3[4]) == null, "a foreign rig is refused");
        True(GearSkin.From(v, t, bn, new V3[GearFit.Bones]) == null, "an empty rig is refused");

        Console.WriteLine("RoleGearTests: " + run + " run, " + failed + " failed");
        return failed;
    }
}
