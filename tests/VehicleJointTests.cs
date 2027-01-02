// Where the rear part of a vehicle on a joint goes (VehicleJoint.cs), and the Vityaz's numbers: hits on either part, its tracks, its door.
using System;
using System.Linq;
using RavenfieldController;
using V = RavenfieldController.VehiclePart;
using K = RavenfieldController.VehicleShot;

static class VehicleJointTests
{
    static int n, failed;
    static void check(string what, bool ok) { n++; if (!ok) { failed++; Console.WriteLine("FAIL: " + what); } }
    static P3 P(float x, float y, float z) { return new P3(x, y, z); }
    const double Deg = Math.PI / 180;
    // Drives the front part: speed m/s, turning degrees a second. Returns how far the front one points from the rear one.
    sealed class Drive
    {
        public readonly VehicleSpec S = VehicleSpec.Vityaz; public readonly VehicleJoint J; public double X, Z, Yaw; public float Worst;
        public Drive() { J = new VehicleJoint(S); J.Straight(Pin, 0f, 0f, 0f); }
        public P3 Pin { get { return new P3((float)(X + S.JointZ * Math.Sin(Yaw * Deg)), S.JointY, (float)(Z + S.JointZ * Math.Cos(Yaw * Deg))); } }
        public void Go(float speed, float turning, float seconds, float dt = .02f) { for (float t = 0f; t < seconds; t += dt) { Yaw += turning * dt; X += Math.Sin(Yaw * Deg) * speed * dt; Z += Math.Cos(Yaw * Deg) * speed * dt; float was = J.Yaw; J.Follow(Pin, (float)Yaw, speed, turning, dt); float d = Math.Abs(J.Yaw - was); if (d > 180f) d = 360f - d; Worst = Math.Max(Worst, d / dt); } }
    }
    public static int Run(string src)
    {
        var s = VehicleSpec.Vityaz;
        // ---- the joint
        { var d = new Drive(); d.Go(10f, 0f, 3f); check("joint: straight ahead it stays straight", Math.Abs(d.J.Bend) < .01f); d.Go(5f, 20f, 8f); float want = d.J.On(5f / (float)(20 * Deg)); check("joint: on a circle it bends as far as the circle asks, " + d.J.Bend.ToString("0.0") + " of " + want.ToString("0.0"), d.J.Bend > 10f && Math.Abs(d.J.Bend - want) < 1f); d.Go(5f, 0f, 6f); check("joint: and is straight again after it, " + d.J.Bend.ToString("0.0"), Math.Abs(d.J.Bend) < 1f); }
        { var d = new Drive(); d.Go(5f, -20f, 8f); check("joint: to the left the other way", d.J.Bend < -10f); d.Go(-4f, 0f, 3f); check("joint: backing up straight the rams straighten it, it doesn't fold, " + d.J.Bend.ToString("0.0"), Math.Abs(d.J.Bend) < .5f); d.Go(-3f, 12f, 8f); check("joint: backing up on a circle it bends with it, " + d.J.Bend.ToString("0.0"), Math.Abs(d.J.Bend - d.J.On(-3f / (float)(12 * Deg))) < .5f && Math.Abs(d.J.Bend) > 5f); check("joint: it never whips round, " + d.Worst.ToString("0") + " degrees a second at most", d.Worst < 60f); }
        { var d = new Drive(); d.Go(1f, 60f, 3f); check("joint: turned on the spot it stops where the parts would meet", d.J.Bend <= VehicleJoint.Most + .01f && d.J.Bend > VehicleJoint.Most - 1f); d.X += 300; d.J.Follow(d.Pin, (float)d.Yaw, 0f, 0f, .02f); check("joint: put somewhere else it is straight", Math.Abs(d.J.Bend) < .01f); }
        { var d = new Drive(); d.Yaw = 179; d.J.Straight(d.Pin, 179f, 0f, 0f); d.Go(5f, 10f, 1f); check("joint: nothing jumps where south is", d.Worst < 30f && d.J.Bend > 0f && d.J.Bend < 15f); }
        check("joint: a wide curve bends it little, left is less than nothing", new VehicleJoint(s).On(100f) < 5f && new VehicleJoint(s).On(-20f) < -15f && new VehicleJoint(s).On(3f) == VehicleJoint.Most);
        { float r = 30f; while (new VehicleJoint(s).On(r) < VehicleJoint.Most) r -= .1f; check("joint: the tightest circle is about ten metres, " + r.ToString("0.0"), r > 8f && r < 12f); }
        {
            var j = new VehicleJoint(s); j.Straight(P(0f, .76f, -3.485f), 0f, 0f, 0f); Action<float[], float, float> lie = (g, l, r) => { for (int i = 0; i < 200; i++) j.Lie(.76f, g, l, r, 0f, 0f, .02f); };
            lie(new[] { 0f, 0f, 0f, 0f }, 0f, 0f); check("joint: level on level ground", Math.Abs(j.Pitch) < .01f && Math.Abs(j.Roll) < .01f); lie(new[] { -.5f, -.5f, -1f, -1f }, 0f, 0f); check("joint: nose up where the ground falls away behind, and the tracks reach it", j.Pitch > 12f && j.Pitch < 15f);
            lie(new[] { -9f, -9f, -9f, -9f }, 0f, 0f); check("joint: no further than the parts allow", Math.Abs(j.Pitch - VehicleJoint.MostTip) < .1f); lie(new[] { 0f, .3f, 0f, .3f }, 0f, 0f); check("joint: right side up where the ground is higher there", j.Roll > 9f && j.Roll < 11f); lie(new[] { 0f, 0f, 0f, 0f }, .05f, 0f); check("joint: the side without a track hangs", j.Roll > 1f && j.Roll < 3f);
        }
        // ---- its numbers
        Func<P3, P3, K, string> meet = (p, d, k) => string.Join(" ", s.Meet(p, d, 0f, k).Parts.Select(q => q.ToString()).ToArray());
        check("vityaz: thirteen people, twelve sit, ten of them in the rear part", s.Places == 13 && s.Crew == 13 && s.Seats.Count(q => s.Behind(q.Z)) == 10 && s.Seats.Where(q => s.Behind(q.Z)).Select((q, i) => s.SeatTurn[i + 2] == (q.X < 0f ? 90f : -90f)).All(q => q));
        check("vityaz: its springs are all under the front part, its tracks under both", Enumerable.Range(0, 4).All(i => !s.Behind(s.SpringAt(i).Z) && (s.SpringAt(i).X < 0f) == (i < 2)) && s.Tracks.Select(q => s.Behind(q.Z)).SequenceEqual(new[] { false, true, false, true }) && VehicleSpec.Snocat.SpringAt(1).Z == VehicleSpec.Snocat.WheelAt(1).Z);
        check("vityaz: no box lies across the joint, and no zone", s.Boxes.All(q => q.Z0 > s.JointZ || q.Z1 < s.JointZ) && s.Zones.All(q => q.Z0 > s.JointZ || q.Z1 < s.JointZ));
        check("vityaz: each track is hit from its side", meet(P(-1.5f, .3f, 1f), P(1, 0, 0), K.Bullet) == "Wheel0" && meet(P(-1.5f, .3f, -6f), P(1, 0, 0), K.Bullet) == "Wheel1" && meet(P(1.5f, .3f, 1f), P(-1, 0, 0), K.Bullet) == "Wheel2" && meet(P(1.5f, .7f, -9f), P(-1, 0, 0), K.Bullet) == "Wheel3" && meet(P(-1.5f, .3f, -3.4f), P(1, 0, 0), K.Bullet) == "");
        check("vityaz: a rifle reaches the engine through the side, the fuel lies behind it, a rocket finds the squad", meet(P(-1.4f, 1.6f, .3f), P(1, 0, 0), K.Bullet) == "Engine" && meet(P(-1.4f, 1.3f, -1.2f), P(1, 0, 0), K.Bullet) == "Fuel" && meet(P(-1.4f, 1.9f, -7.685f), P(1, 0, 0), K.Rocket) == "Passenger4" && meet(P(1.4f, 1.9f, -9.185f), P(-1, 0, 0), K.Rocket) == "Passenger11");
        // bent 30 degrees to the right: the rear part's left track middle, as the world has it, is found in its own space and not in the front one's
        {
            double a = 30 * Deg; var at = P(-1.5f, .3f, s.RearZ); var way = P(1, 0, 0); Func<P3, bool, P3> world = (q, dir) => { float x = q.X, z = dir ? q.Z : q.Z - s.JointZ; return P((float)(x * Math.Cos(a) - z * Math.Sin(a)), q.Y, (float)(x * Math.Sin(a) + z * Math.Cos(a)) + (dir ? 0f : s.JointZ)); };
            var front = s.Meet(world(at, false), world(way, true), 0f, K.Bullet, at, way); check("vityaz: bent, a shot at the rear part is counted there", front.Parts.Count == 1 && front.Parts[0] == V.Wheel1); var blast = world(P(-1f, 0f, -8f), false); check("vityaz: a mine too", s.BlastTakes(blast, .6f, P(-1f, 0f, -8f)) == V.Wheel1 && s.BlastTakes(P(1f, 0f, 1.5f), .6f, P(9f, 0f, 9f)) == V.Wheel2);
        }
        { var st = new VehicleState(s); check("vityaz: one track off it drives on, two off it is stuck", st.Wear(V.Wheel1, K.Rocket, 0) == "Rear left track off" && st.Drives(1) && st.Wear(V.Wheel2, K.Rocket, 0) == "Front right track off" && !st.Drives(1)); }
        { var door = s.DoorOf(7); check("vityaz: the squad gets out at the back, the two in front don't, and nobody stands in the other", door != null && s.DoorOf(0) == null && s.DoorOf(1) == null && Enumerable.Range(2, 10).All(i => s.DoorOf(i) == door && door.Exit(i).Z < -10.8f) && Enumerable.Range(2, 10).Select(i => door.Exit(i)).Select(q => q.X + "/" + q.Z).Distinct().Count() == 10); }
        check("vityaz: every seat has a roof, and the gunner stands in its hole", s.Seats.All(q => s.RoofOver(q) > q.Y + .9f) && s.Boxes.Where(q => q.Name.StartsWith("roof")).All(q => s.RoofGunner.X + .24f < q.X0 || s.RoofGunner.X - .24f > q.X1 || s.RoofGunner.Z + .18f < q.Z0 || s.RoofGunner.Z - .18f > q.Z1));
        check("vityaz: its sheet metal stops no rifle", s.Boxes.Where(q => !q.Pass && q.Y0 > 1.05f && q.Name != "nose low").All(q => q.Thin == 2));
        // ---- its file
        {
            var g = GunModelFile.Read(System.IO.File.ReadAllBytes(System.IO.Path.Combine(src, "../../assets/weapons/vityaz.bin"))); var gone = "hull grilles grilles_burnt rearhull rear0 cover0 cover1 steer wheel sprocket ramtube ramrod turret tracklaid far_hull far_rear far_turret".Split(' ').Concat(Enumerable.Range(0, 6).SelectMany(i => new[] { "track" + i, "rtrack" + i })).Where(q => !g.Pieces.ContainsKey(q)).ToArray(); check("vityaz: its file has every piece" + (gone.Length > 0 ? ", missing " + string.Join(" ", gone) : ""), gone.Length == 0);
            Func<string, int> tris = q => g.Pieces[q].Tris.Length / 3; int near = "hull grilles rearhull rear0 cover0 cover1 steer turret glass0 glass1 glass2 glass3 glass4".Split(' ').Sum(tris) + s.Rollers.Sum(q => q.Length) * 2 * tris("wheel") + 8 * tris("sprocket") + 2 * (tris("ramtube") + tris("ramrod") + tris("track0") + tris("rtrack0")), away = tris("far_hull") + tris("far_rear") + tris("far_turret");
            check("vityaz: light enough for 13.6 metres, " + near + " triangles near, " + away + " far", near < 36500 && away < 4100); check("vityaz: its colors fit the paint picture", g.Rgb.Count <= 28);
        }
        Console.WriteLine("vehicle joint: " + (n - failed) + "/" + n); return failed;
    }
}
