// Our motorcycles (VehicleBikes.cs): the parts a shot finds, what a lost wheel does, where the springs and boxes are, the two on it, its model. How it rides: RidingTests.cs.
using System;
using System.Linq;
using RavenfieldController;
using V = RavenfieldController.VehiclePart;
using K = RavenfieldController.VehicleShot;

static class BikeTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL BikeTests " + what); } }
    static P3 P(float x, float y, float z) { return new P3(x, y, z); }
    static string Meet(VehicleSpec s, P3 p, P3 d, K k) { return string.Join(",", s.Meet(p, d, 0f, k).Parts.Select(x => x.ToString()).ToArray()); }

    public static int Run(string src)
    {
        foreach (var v in VehicleSpec.All.Where(x => x.Bike != null))
        {
            var b = v.Bike; string on = v.Id + ": ";
            check(v.Car && v.Saddle && !v.Sled && !v.Boat && VehicleSpec.Of(v.Id) == v && v.WheelCount == b.At.Length && b.R.Length == b.At.Length && b.HubR.Length == b.At.Length && b.At.Length == (b.Leans ? 2 : 3) && v.Seats.Length >= 2, on + "complete");
            check(Enumerable.Range(0, b.At.Length).All(i => { var z = v.Zones.Single(q => q.Part == V.Wheel0 + i); var p = v.WheelAt(i); return p.X > z.X0 && p.X < z.X1 && p.Y > z.Y0 && p.Y < z.Y1 && p.Z > z.Z0 && p.Z < z.Z1 && Math.Abs(p.Y - b.R[i]) < .01f && v.Boxes.Any(q => q.Name == "wheel box" + i && q.Pass && q.Thin == 0); }), on + "every wheel is where its zone is, on the ground, and has its box");
            check(new[] { V.Engine, V.Fuel, V.Driver, V.Passenger1 }.All(p => v.Zones.Count(z => z.Part == p) == 1) && v.Zones.All(z => z.X0 < z.X1 && z.Y0 < z.Y1 && z.Z0 < z.Z1) && v.Boxes.All(q => q.X0 < q.X1 && q.Y0 < q.Y1 && q.Z0 < q.Z1) && v.Boxes.Select(q => q.Name).Distinct().Count() == v.Boxes.Length && v.Boxes.Any(q => q.Name == "engine box"), on + "every part once, every box a box");
            check(Enumerable.Range(0, 2).All(i => { var z = v.Zones.Single(q => q.Part == (i == 0 ? V.Driver : V.Passenger1)); var p = v.Seats[i]; return p.X > z.X0 && p.X < z.X1 && p.Z > z.Z0 && p.Z < z.Z1 && p.Y > z.Y0 && p.Y < z.Y1; }) && v.Seats[1].Z < v.Seats[0].Z - .3f, on + "both sit where their zones are");
            check(v.FireHurts * VehicleState.PutOut < v.Health && v.Boxes.Where(q => !q.Pass).All(q => q.Thin == 2), on + "a rifle goes through all of it, and it lives through its own fire");
            check(Math.Abs(b.At[0].Z - v.Axles[0]) < .01f && Math.Abs(b.At[1].Z + v.Axles[0]) < .01f, on + "the springs stand under both wheels");
            check(b.SpringAt(true) < b.SpringAt(false) && (b.Leans ? b.Middle == 0f : Math.Sign(b.Middle) == b.Side), on + "the springs are left and right");
            if (b.Leans)
            {
                float over = BikeSpec.Lowest(v, RidingModel.Most), lies = BikeSpec.Lowest(v, BikeSpec.Lies); check(over > .02f, on + "nothing solid meets the ground at its furthest lean, " + over.ToString("0.00") + " m"); check(lies > -.25f && lies < .25f, on + "it lies on its side about on the ground, " + lies.ToString("0.00") + " m");
            }
            // the driver's own view
            const float high = 54.5f; float down = DriverView.Down(v, high), edge = down + high / 2f, wrists = DriverView.Hands(v); var eye = DriverView.Eye(v); float side = (float)(Math.Atan2(v.Grip.X, v.Bars.Z + v.Grip.Z - eye.Z) * 180 / Math.PI);
            check(wrists < edge - .5f && side < 48f && down <= DriverView.Most && eye.Z > v.Seats[1].Z + .1f, on + "he sees the bars and his hands (" + wrists.ToString("0.0") + " below level, " + side.ToString("0") + " to the side, the picture ends at " + edge.ToString("0.0") + ")");
            float flat = 132f * v.Pull, kmh = 0f; for (int i = 0; i < 6000; i++) kmh += (flat * v.Throttle(kmh, flat) - kmh) * .3f * .02f; check(Math.Abs(kmh - v.TopKmh) < 1f, on + "ends at its top speed, " + kmh.ToString("0") + " km/h");

            var g = GunModelFile.Read(System.IO.File.ReadAllBytes(System.IO.Path.Combine(src, "../../assets/weapons/" + v.Model + ".bin"))); var near = "hull grilles bars wheelF wheelR".Split(' ').Concat(b.Pieces).Concat(v.Extras).Concat(b.Leans ? new string[0] : new[] { "wheelS" }).ToArray();
            var gone = near.Concat("grilles_burnt hubF hubR far_hull".Split(' ')).Concat(b.Leans ? new string[0] : new[] { "hubS", b.FarSide }).Where(q => !g.Pieces.ContainsKey(q)).ToArray(); check(gone.Length == 0, on + "its file has every piece" + (gone.Length > 0 ? ", missing " + string.Join(" ", gone) : ""));
            if (gone.Length == 0) { int n = near.Sum(q => g.Pieces[q].Tris.Length / 3), far = g.Pieces["far_hull"].Tris.Length / 3; check(n < 20000 && far < 1000, on + "light enough, " + n + " triangles near, " + far + " far"); }

            // what a shot does
            for (int i = 0; i < 2; i++)
            {
                var s = new VehicleState(v); int k = 0; string said = null; while (said == null && k < 40) { k++; said = s.Wear(V.Wheel0 + i, K.Bullet, 0f); } check(said == (i == 0 ? "Front wheel off" : "Rear wheel off") && k >= 3 && k <= 8 && !s.Drives(1f) && s.Pace == 0f, on + said + " after " + k + " rifle bullets, and it stays where it is");
                float t = 0f; var got = V.None; while (got == V.None && t < 60f) { t += .1f; got = s.Mend(.1f, t, true, false); } check(got == V.Wheel0 + i && s.Drives(t) && s.Pace == 1f && s.Steers == 1f, on + "the wheel can be put back");
            }
            if (!b.Leans) { var s = new VehicleState(v); string said = s.Wear(V.Wheel2, K.Rocket, 0f); check(said == "Sidecar wheel off" && s.Drives(1f) && s.Pace > .2f && s.Pace < .5f && s.Steers == .5f, on + "without the sidecar's wheel it drags itself on"); }
        }
        var d = VehicleSpec.DirtBike; check(Meet(d, P(-2f, .35f, .9f), P(1, 0, 0), K.Bullet) == "Wheel0" && Meet(d, P(2f, .33f, -.9f), P(-1, 0, 0), K.Bullet) == "Wheel1" && Meet(d, P(-2f, .6f, 0f), P(1, 0, 0), K.Bullet) == "Engine" && Meet(d, P(-2f, 1f, .1f), P(1, 0, 0), K.Bullet) == "Fuel", "dirtbike: a bullet from the side into its wheels, engine and tank");
        check(Meet(d, P(-.6f, 1.3f, d.Seats[0].Z), P(1, 0, 0), K.Bullet) == "" && Meet(d, P(-.6f, 1.3f, d.Seats[0].Z), P(1, 0, 0), K.Rocket) == "Driver" && Meet(d, P(-.6f, 1.3f, d.Seats[1].Z - .05f), P(1, 0, 0), K.Rocket) == "Passenger1", "dirtbike: a bullet leaves the two on it to the game, a rocket finds them: " + Meet(d, P(-.6f, 1.3f, d.Seats[0].Z), P(1, 0, 0), K.Bullet) + "/" + Meet(d, P(-.6f, 1.3f, d.Seats[0].Z), P(1, 0, 0), K.Rocket) + "/" + Meet(d, P(-.6f, 1.3f, d.Seats[1].Z - .05f), P(1, 0, 0), K.Rocket));
        check(d.BlastTakes(P(-.3f, 0f, .9f), .6f) == V.Wheel0 && d.BlastTakes(P(.3f, 0f, -.9f), .6f) == V.Wheel1 && d.BlastTakes(P(0f, 0f, 4f), .6f) == V.None, "dirtbike: a blast takes the nearer wheel");
        // A sidecar on either side: one pair of springs under the bike, the other under the sidecar, so nothing leans.
        foreach (int s in new[] { -1, 1 }) { var b = new BikeSpec { Side = s, SideX = 1.3f }; check(!b.Leans && b.SpringAt(true) < b.SpringAt(false) && Math.Abs(b.SpringAt(s < 0)) > 1.2f && Math.Abs(b.SpringAt(s > 0)) < .2f && Math.Sign(b.Middle) == s, "a sidecar " + (s < 0 ? "on the left" : "on the right") + ": springs at " + b.SpringAt(true) + " and " + b.SpringAt(false)); }

        // The two on it: his feet on the pegs, hands on the grips, however far he sways.
        var arm = SoldierMotionTests.Arms(); const int R = SoldierMotion.HandR, L = SoldierMotion.HandL; foreach (float sway in new[] { -15f, 0f, 15f }) foreach (bool drives in new[] { true, false })
        {
            var r = SoldierMotionTests.Stand(); var hips = new V3(0f, .08f, .1f); SoldierMotion.TurnFrom(1, Q4.Turn(new V3(1f, 0f, 0f), 25f), r); var p = new V3[19]; SoldierMotion.Place(hips, r, arm, p); var q = d.Bars + d.Grip - d.Seats[0]; var peg = (drives ? d.Bike.Peg : d.Bike.PegRear) - d.Seats[drives ? 0 : 1];
            RiderModel.Pose(new V3(0f, 0f, 0f), drives, false, new V3(q.X, q.Y, q.Z), new V3(-q.X, q.Y, q.Z), ref hips, r, arm, p, new V3(peg.X, peg.Y, peg.Z), sway); string at = (drives ? "driver" : "passenger") + " swaying " + sway;
            var fr = p[SoldierMotion.FootR]; var fl = p[SoldierMotion.FootL]; check(Math.Abs(fr.X - peg.X) < .03f && Math.Abs(fl.X + peg.X) < .03f && Math.Abs(fr.Z - peg.Z) < .03f && Math.Abs(fr.Y - peg.Y - .09f) < .03f, "both feet on the pegs, " + at + ": " + fr.X + " " + fr.Y + " " + fr.Z + " for " + peg.X + " " + peg.Y + " " + peg.Z);
            if (drives) check((p[R] - new V3(q.X, q.Y, q.Z)).Length < .02f && (p[L] - new V3(-q.X, q.Y, q.Z)).Length < .02f, "both hands on the grips, " + at); float shoulders = RiderModel.Shoulders(p).X; check(sway == 0f ? Math.Abs(shoulders) < .01f : Math.Sign(shoulders) == -Math.Sign(sway), "he sways to his side, " + at + ": " + shoulders);
            for (int i = 1; i < 19; i++) if (float.IsNaN(p[i].X) || Math.Abs((p[i] - p[SoldierMotion.Parent[i]]).Length - arm[i].Length) > .002f) check(false, "bone " + i + " keeps its length, " + at);
        }
        // The man in the sidecar: sits, feet ahead, both hands on his gun as far as it turns; he takes most of its turn along.
        foreach (var v in VehicleSpec.All.Concat(new[] { VehicleBuild.Parse("dirtbike:sidecar=gun").Spec }).Where(x => x.Bike != null && x.Manned)) foreach (float yaw in new[] { -v.Aside, -v.Aside / 2f, 0f, v.Aside / 2f, v.Aside })
        {
            var m = MountSpec.All.Single(x => x.Id == v.RoofGunMount); double g = yaw * Math.PI / 180, t = -yaw * v.Bike.Follows * Math.PI / 180; Func<P3, double, P3> turned = (q, a_) => new P3((float)(q.X * Math.Cos(a_) + q.Z * Math.Sin(a_)), q.Y, (float)(-q.X * Math.Sin(a_) + q.Z * Math.Cos(a_)));
            Func<int, V3> hand = i => { var q = m.Hands != null ? m.Hands[i] : new P3((i == 0 ? -1f : 1f) * (m.GripX + MountSpec.WristOut), m.GripY, m.GripZ - MountSpec.WristBack); var on = turned(new P3(v.Ring.X, v.RoofGun.Y, v.Ring.Z) + turned(new P3(q.X + v.RoofGun.X - v.Ring.X, q.Y, q.Z + v.RoofGun.Z - v.Ring.Z), g) - v.RoofGunner, t); return new V3(on.X, on.Y, on.Z); };
            var r = SoldierMotionTests.Stand(); var hips = new V3(0f, .08f, .1f); SoldierMotion.TurnFrom(1, Q4.Turn(new V3(1f, 0f, 0f), 25f), r); var p = new V3[19]; SoldierMotion.Place(hips, r, arm, p); var feet = v.Bike.GunnerFeet - v.RoofGunner; feet.X = Math.Abs(feet.X); string at = v.Id + "'s gunner at " + yaw + " degrees";
            RiderModel.Pose(new V3(0f, 0f, 0f), true, false, hand(1), hand(0), ref hips, r, arm, p, new V3(feet.X, feet.Y, feet.Z), yaw * v.Bike.Sways, yaw * v.Bike.Twists); float offR = (p[R] - hand(1)).Length, offL = (p[L] - hand(0)).Length; check(offR < .03f && offL < .03f, "both hands on the gun, " + at + ": off by " + offL + " and " + offR);
            check(p[SoldierMotion.FootR - 1].Y > -.1f && (p[SoldierMotion.FootR] - new V3(feet.X, feet.Y + .09f, feet.Z)).Length < .03f, "his feet are ahead of him and his knees up, " + at + ": knee " + p[SoldierMotion.FootR - 1].Y); check(p[SoldierMotion.Head].Z < (v.RoofGun.Z - v.RoofGunner.Z) + m.EyeZ + .25f, "his head is behind the gun, " + at + ": " + p[SoldierMotion.Head].Z);
        }
        Console.WriteLine("BikeTests: " + run + " checks, " + failed + " failed"); return failed;
    }
}
