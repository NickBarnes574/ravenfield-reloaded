using System;
using System.Linq;
using RavenfieldController;
using V = RavenfieldController.VehiclePart;
using K = RavenfieldController.VehicleShot;

// Damage by part of our own vehicles: VehicleParts.cs.
static class VehiclePartsTests
{
    static VehicleSpec A { get { return VehicleSpec.Abrams; } }
    static P3 P(float x, float y, float z) { return new P3(x, y, z); }
    static string Hit(P3 p, P3 d, float yaw, K k, bool gun = false, bool open = false) { var h = A.Hit(p, d, yaw, k, gun, open); return h.Side + " " + string.Join(",", h.Parts.Select(x => x.ToString()).ToArray()); }
    // Hits until nothing is left: a round's own damage and its blast of 300, both times the side's armor.
    static int Shots(float damage, VehicleSide s) { return (int)Math.Ceiling(A.Health / ((damage + 300f) * VehicleSpec.Armor(s))); }

    static int failed, n;
    static void check(string what, bool ok) { n++; if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }

    public static int Run(string src)
    {
        failed = n = 0;
        check("vehicle parts: armor makes the tank's own gun need six from the front, three from the side, two from behind", Shots(1200, VehicleSide.Front) == 6 && Shots(1200, VehicleSide.Side) == 3 && Shots(1200, VehicleSide.Back) == 2);
        check("vehicle parts: a shot from ahead, aside, behind, above", VehicleSpec.SideOf(P(0, 0, -1)) == VehicleSide.Front && VehicleSpec.SideOf(P(-1, 0, 0)) == VehicleSide.Side && VehicleSpec.SideOf(P(.2f, 0, 1)) == VehicleSide.Back && VehicleSpec.SideOf(P(0, -1, -.3f)) == VehicleSide.Roof);
        check("vehicle parts: a turret turned right has its front on the hull's right", VehicleSpec.SideOf(P(-1, 0, 0).Unturned(90, .25f, true)) == VehicleSide.Front && Math.Abs(P(2, 1, .25f).Unturned(90, .25f).Z - 2.25f) < .001f);

        check("vehicle parts: a shell through the turret's right side gets the gunner", Hit(P(1.69f, 1.9f, .7f), P(-1, 0, 0), 0, K.Shell).StartsWith("Side Gunner"));
        check("vehicle parts: a rocket there too, from the left it only gets the loader", Hit(P(1.69f, 1.9f, .7f), P(-1, 0, 0), 0, K.Rocket).StartsWith("Side Gunner") && Hit(P(-1.69f, 1.9f, 0), P(1, 0, 0), 0, K.Rocket) == "Side Loader");
        check("vehicle parts: from ahead a shell beside the gun gets him, a rocket doesn't", Hit(P(.58f, 1.9f, 1.95f), P(0, 0, -1), 0, K.Shell).Contains("Gunner") && !Hit(P(.58f, 1.9f, 1.95f), P(0, 0, -1), 0, K.Rocket).Contains("Gunner"));
        check("vehicle parts: he turns with the turret", Hit(P(.7f, 1.9f, -1.44f), P(0, 0, 1), 90, K.Shell).StartsWith("Side Gunner"));
        check("vehicle parts: the engine from behind and from the rear side, not from ahead", Hit(P(0, 1.1f, -3.77f), P(0, 0, 1), 0, K.Rocket) == "Back Engine" && Hit(P(1.83f, 1.1f, -2.3f), P(-1, 0, 0), 0, K.Rocket) == "Side Engine" && !Hit(P(0, 1f, 3.8f), P(0, 0, -1), 0, K.Shell).Contains("Engine"));
        check("vehicle parts: the turret's back holds the ammunition", Hit(P(0, 2f, -2.74f), P(0, 0, 1), 0, K.Rocket) == "Back Ammo" && Hit(P(0, 2.35f, -1.4f), P(0, -1, .2f), 0, K.Rocket) == "Roof Ammo");
        check("vehicle parts: low on the side breaks that track and nothing else", Hit(P(1.8f, .4f, 1), P(-1, 0, 0), 0, K.Shell) == "Side TrackR" && Hit(P(-1.8f, .4f, 1), P(1, 0, 0), 0, K.Rocket) == "Side TrackL" && Hit(P(1.8f, 1.1f, 1), P(-1, 0, 0), 0, K.Rocket) == "Side ");
        check("vehicle parts: the mount and the barrel silence the gun", Hit(P(0, 1.9f, 1.95f), P(0, 0, -1), 0, K.Rocket) == "Front Gun" && Hit(P(0, 1.9f, 4f), P(-1, 0, 0), 0, K.Shell, true) == "Side Gun" && A.Hit(P(0, 1.9f, 4f), P(-1, 0, 0), 0, K.Shell, true).Times < .5f);
        check("vehicle parts: a shell through the front plate reaches the driver", Hit(P(0, 1.1f, 3.5f), P(0, 0, -1), 0, K.Shell) == "Front Driver" && Hit(P(0, 1.1f, 3.5f), P(0, 0, -1), 0, K.Rocket) == "Front ");

        foreach (int i in new[] { 0, 1, 2 }) { var w = A.Windows[i]; var d = w.At - (w.At + w.Out * 100f); check("vehicle parts: a rifle through window " + i, A.Hit(w.At + w.Out * .05f, d, 0, K.Bullet).Window == i); }
        check("vehicle parts: a hand beside the window is armor", A.Hit(P(.14f, 1.472f, 2.45f), P(0, 0, -1), 0, K.Bullet).Parts.Count == 0 && A.Hit(P(0, 1.56f, 2.45f), P(0, 0, -1), 0, K.Bullet).Parts.Count == 0 && A.Hit(P(1.8f, 1, 0), P(-1, 0, 0), 0, K.Heavy).Parts.Count == 0);
        check("vehicle parts: not from behind", A.Hit(P(0, 1.47f, 2.3f), P(0, 0, 1), 0, K.Bullet).Parts.Count == 0);
        check("vehicle parts: one shot while he looks out", Hit(P(0, 1.6f, 2.5f), P(0, 0, -1), 0, K.Bullet, false, true) == "Front Driver" && Hit(P(.3f, 1.6f, 2.5f), P(0, 0, -1), 0, K.Bullet, false, true) == "Front ");

        var s = new VehicleState(A); string a = s.Snipe(1, false, 0), b = s.Snipe(1, false, 1);
        check("vehicle parts: a rifle breaks the glass first", a == "Window broken" && b == "Driver hit" && s.Men == 3 && !s.Drives(5) && s.Shoots(5) && s.Drives(11.1f));
        s = new VehicleState(A); check("vehicle parts: a .50 goes straight through", s.Snipe(0, true, 0) == "Driver hit");
        s = new VehicleState(A); s.Break(V.Gunner, 0); check("vehicle parts: a new gunner after ten seconds", !s.Shoots(9) && s.Drives(1) && s.Shoots(10) && s.Line(4, false) == "New gunner in 6 s" && s.Break(V.Gunner, 5) == null);
        s.Break(V.Loader, 20); check("vehicle parts: without a fourth man there is no loader to hit", s.Men == 3 && s.Break(V.Commander, 20) == "Commander hit" && s.Break(V.Commander, 21) == null && s.Men == 2);
        s.Break(V.Driver, 30); check("vehicle parts: the last man drives but can't fire", s.Men == 1 && s.Drives(41) && !s.Shoots(41) && s.Break(V.Driver, 41) == "Crew knocked out" && !s.Drives(100)); s.Taken(); check("vehicle parts: taken over it works again", s.Drives(0) && s.Shoots(0) && s.Men == 2);

        s = new VehicleState(A); s.Break(V.TrackR, 0); s.Break(V.Gun, 0); var got = V.None; float t = 0; while (got == V.None && t < 100) { t += .1f; got = s.Mend(.1f, t, true, false); }
        check("vehicle parts: the track is back after twenty quiet seconds", got == V.TrackR && t > 24.5f && t < 25.6f && s.Gun && !s.Track && s.Line(t, true) == "Main gun, repair 20 s");
        float from = t; got = V.None; while (got == V.None && t < 200) { t += .1f; got = s.Mend(.1f, t, true, true); } check("vehicle parts: a mechanic halves it", got == V.Gun && t - from > 9.5f && t - from < 10.5f && !s.Broken);
        s.Break(V.TrackL, 300); s.Mend(10, 310, true, false); s.Mend(.1f, 311, false, false); check("vehicle parts: driving off starts it again", s.Work == 0f && s.Line(311, false) == "Track, stop to repair");
        s = new VehicleState(A); check("vehicle parts: the engine stops, then burns, and can be put out", s.Break(V.Engine, 0) == "Engine hit" && !s.Drives(1) && !s.Fire && s.Break(V.Engine, 1) == "Engine on fire" && s.Mend(9, 2, true, false) == V.None && s.Mend(1.1f, 3, true, false) == V.Ammo && !s.Fire && s.Engine && VehicleState.PutOut < VehicleState.FireSeconds);
        s = new VehicleState(A); s.Break(V.Ammo, 0); check("vehicle parts: burnt ammunition stays gone, the crew lives", !s.Shoots(100) && s.Men == 4 && !s.Broken && s.Drives(0) && s.Line(1, true) == "No ammunition left");
        check("vehicle parts: a mine takes the nearer track", A.TrackNear(P(1.3f, 0, 2), .6f) == V.TrackR && A.TrackNear(P(-1.9f, .1f, -3), .6f) == V.TrackL && A.TrackNear(P(4, 0, 0), .6f) == V.None);

        // The T-72: what is different from the Abrams.
        var r = VehicleSpec.T72; Func<P3, P3, float, K, string> at = (p, d, yaw, k) => { var h = r.Hit(p, d, yaw, k); return h.Side + " " + string.Join(",", h.Parts.Select(x => x.ToString()).ToArray()); };
        check("vehicle parts: T-72, a rocket over the wheels and under the turret finds the ammunition, from both sides and however the turret stands", at(P(1.79f, .85f, .3f), P(-1, 0, 0), 0, K.Rocket) == "Side Ammo" && at(P(-1.79f, .9f, .6f), P(1, -.05f, 0), 90, K.Rocket) == "Side Ammo");
        check("vehicle parts: T-72, lower it is the track, further back the engine, from ahead it holds", at(P(1.79f, .5f, .3f), P(-1, 0, 0), 0, K.Rocket) == "Side TrackR" && at(P(1.79f, .85f, -1.7f), P(-1, 0, 0), 0, K.Rocket) == "Side Engine" && !at(P(0, .8f, 3.1f), P(0, 0, -1), 0, K.Shell).Contains("Ammo"));
        check("vehicle parts: T-72, the gunner sits left and turns with the turret, the commander right", at(P(-1.38f, 1.7f, .4f), P(1, 0, 0), 0, K.Rocket).StartsWith("Side Gunner") && at(P(1.38f, 1.7f, .4f), P(-1, 0, 0), 0, K.Rocket).StartsWith("Side Commander") && at(P(1.38f, 1.7f, .3f), P(-1, 0, 0), 180, K.Rocket).StartsWith("Side Gunner"));
        check("vehicle parts: T-72, the engine from behind, through the drums too", at(P(0, 1.25f, -3.73f), P(0, 0, 1), 0, K.Rocket) == "Back Engine" && at(P(0, .8f, -3.1f), P(0, 0, 1), 0, K.Rocket) == "Back Engine");
        check("vehicle parts: T-72, its lower front takes plain damage, the plate above half", r.Hit(P(0, .8f, 3.1f), P(0, 0, -1), 0, K.Rocket).Times == 1f && r.Hit(P(0, 1.2f, 2.6f), P(0, 0, -1), 0, K.Rocket).Times == .5f);
        check("vehicle parts: T-72, one window, and the driver's head beside the gun", r.Hit(P(.1f, 1.4f, 2.31f), P(0, 0, -1), 0, K.Bullet).Window == 0 && r.Hit(P(.3f, 1.4f, 2.31f), P(0, 0, -1), 0, K.Bullet).Window == -1 && r.Hit(P(-.26f, 1.6f, 2.3f), P(0, 0, -1), 0, K.Bullet, false, true).Parts.Contains(V.Driver));
        s = new VehicleState(r); s.Break(V.Commander, 0); s.Break(V.Gunner, 0); check("vehicle parts: T-72, three men, two hits and it stops firing", s.Men == 1 && !s.Shoots(50) && s.Drives(1) && new VehicleState(r).Break(V.Loader, 0) == null);

        float mx, mz; var low = new VehicleSpec { TurretY = 1.4f, LowFrontY = .94f, LowFrontZ = 2.5f, TrackIn = 9f, Zones = new VehicleZone[0], Windows = new VehicleWindow[0] };
        check("vehicle parts: a weak lower front takes plain damage", low.Hit(P(0, .8f, 2.9f), P(0, 0, -1), 0, K.Shell).Times == 1f && low.Hit(P(0, 1.1f, 2.6f), P(0, 0, -1), 0, K.Shell).Times == .5f && low.Hit(P(0, .8f, -2.9f), P(0, 0, 1), 0, K.Shell).Times == 2f);
        check("vehicle parts: the drawing knows where the gunner sits", A.Middle(V.Gunner, out mx, out mz) && mx > .5f && mz > .3f && !low.Middle(V.Loader, out mx, out mz));

        foreach (var v in VehicleSpec.All.Where(q => !q.Car))
        {
            check("vehicle parts: " + v.Id + " has boxes on hull, turret and gun", v.Wide > 1f && v.Long > 3f && v.Boxes.Any(q => q.On == VehicleOn.Hull) && v.Boxes.Any(q => q.On == VehicleOn.Turret) && (v.Cupola || v.Boxes.Any(q => q.On == VehicleOn.Gun)) && v.Boxes.All(q => q.X0 < q.X1 && q.Y0 < q.Y1 && q.Z0 < q.Z1));
            check("vehicle parts: " + v.Id + " complete", v.Wheels.Length > 0 && v.Zones.Any(z => z.Part == V.Engine) && v.Zones.Any(z => z.Part == V.Driver) && v.Zones.Any(z => z.Part == (v.Cupola ? V.Commander : V.Gunner)) && (v.Carrier || v.Zones.Any(z => z.Part == V.Ammo)) && v.Zones.All(z => z.X0 < z.X1 && z.Y0 < z.Y1 && z.Z0 < z.Z1) && (v.Carrier && v.RoofGunMount == null || MountSpec.All.Any(m => m.Id == v.RoofGunMount)) && (v.Missile == null || MountSpec.All.Any(m => m.Id == v.Missile.Mount) && MountSpec.All.All(m => m.Name != v.Missile.Name)));
            if (v.Carrier) check("vehicle parts: " + v.Id + " has a place for shots on every seat in the back", v.SeatTurn.Length == v.Seats.Length && v.Zones.Count(z => z.Part >= V.Passenger1) == v.Seats.Length - 1);
            string file = System.IO.Path.Combine(src, "../../assets/weapons/" + v.Model + ".bin"); var g = GunModelFile.Read(System.IO.File.ReadAllBytes(file)); var need = ("hull grilles grilles_burnt hatch head wheel idler sprocket tracklaid far_hull turret far_turret" + (v.Cupola ? "" : " mantlet barrel far_barrel")).Split(' ').Concat(Enumerable.Range(0, v.Phases).Select(i => "track" + i)).Concat(Enumerable.Range(0, v.Skirts).SelectMany(i => new[] { "skirtL" + i, "skirtR" + i })).Concat(Enumerable.Range(0, v.Windows.Length).SelectMany(i => new[] { "glass" + i, "glass" + i + "x" })).Concat(Enumerable.Range(0, v.Rear != null ? v.Rear.Length : 0).Select(i => "rear" + i)).Concat(v.Missile != null ? new[] { "launcher", "far_launcher" } : new string[0]);
            var gone = need.Where(n => !g.Pieces.ContainsKey(n)).ToArray(); check("vehicle parts: " + v.Id + "'s file has every piece" + (gone.Length > 0 ? ", missing " + string.Join(" ", gone) : ""), gone.Length == 0);
            int near = g.Pieces.Sum(p => p.Value.Tris.Length / 3 * (p.Key == "wheel" ? 2 * v.Wheels.Length : p.Key == "idler" || p.Key == "sprocket" || p.Key == "track0" ? 2 : p.Key.StartsWith("track") || p.Key.StartsWith("far_") || p.Key == "grilles_burnt" || p.Key == "head" || p.Key == "hole" || p.Key.EndsWith("x") ? 0 : 1)), away = g.Pieces.Where(p => p.Key.StartsWith("far_")).Sum(p => p.Value.Tris.Length / 3);
            check("vehicle parts: " + v.Id + " is light enough, " + near + " triangles near, " + away + " far", near < 32000 && away < 3000);
        }

        // The troop carriers.
        var br = VehicleSpec.Bradley; var bm = VehicleSpec.Bmp2; Func<VehicleSpec, P3, P3, K, string> into = (c, p, d, k) => { var h = c.Hit(p, d, 0, k); return h.Side + " " + string.Join(",", h.Parts.Select(x => x.ToString()).ToArray()); };
        check("carriers: a .50 goes through the BMP-2's side to a man on the bench, the fuel in a rear door and the engine, not through its front or turret", into(bm, P(1.57f, 1.2f, -2.05f), P(-1, 0, 0), K.Heavy) == "Side Passenger5" && into(bm, P(-.5f, 1.2f, -3.45f), P(0, 0, 1), K.Heavy) == "Back Fuel" && into(bm, P(1.57f, 1.2f, 1f), P(-1, 0, 0), K.Heavy) == "Side Engine" && bm.Hit(P(0, 1f, 3.15f), P(0, 0, -1), 0, K.Heavy).Times == 0f && into(bm, P(.8f, 2f, 0), P(-1, 0, 0), K.Heavy) == "Side ");
        check("carriers: nor does it light the BMP-2's ammunition or cut its track", into(bm, P(1.57f, .7f, -.4f), P(-1, 0, 0), K.Heavy) == "Side " && into(bm, P(1.57f, .3f, 0), P(-1, 0, 0), K.Heavy) == "Side ");
        check("carriers: the Bradley stops a .50, a small shell gets one man, a rocket finds its ammunition", into(br, P(1.64f, 1.2f, -2.18f), P(-1, 0, 0), K.Heavy) == "Side " && into(br, P(1.64f, 1.2f, -2.18f), P(-1, 0, 0), K.Cannon) == "Side Passenger5" && into(br, P(1.64f, .8f, -.3f), P(-1, 0, 0), K.Rocket) == "Side Ammo");
        check("carriers: a rifle does nothing to either but the driver's windows", into(bm, P(1.57f, 1.2f, -2.05f), P(-1, 0, 0), K.Bullet) == "Side " && Enumerable.Range(0, 3).All(i => br.Hit(br.Windows[i].At + br.Windows[i].Out * .05f, br.Windows[i].Out * -1f, 0, K.Bullet).Window == i && bm.Hit(bm.Windows[i].At + bm.Windows[i].Out * .05f, bm.Windows[i].Out * -1f, 0, K.Bullet).Window == i));
        check("carriers: a small shell does nothing to a tank's front or side but wears its track, and comes in from behind", Hit(P(0, 1.1f, 3.5f), P(0, 0, -1), 0, K.Cannon) == "Front " && Hit(P(1.8f, 1.1f, 1), P(-1, 0, 0), 0, K.Cannon) == "Side " && Hit(P(1.8f, .4f, 1), P(-1, 0, 0), 0, K.Cannon) == "Side TrackR" && Hit(P(0, 1.1f, -3.77f), P(0, 0, 1), 0, K.Cannon) == "Back Engine" && A.Hit(P(0, 1.1f, 3.5f), P(0, 0, -1), 0, K.Cannon).Times == .1f);
        check("carriers: the turret turns about its own ring, which is not in the Bradley's middle", Math.Abs(P(1.15f, 2f, -.3f).Unturned(90, -.3f, false, .15f).X - .15f) < .001f && Math.Abs(P(1.15f, 2f, -.3f).Unturned(90, -.3f, false, .15f).Z - .7f) < .001f);
        s = new VehicleState(br); int small = 0; string cut = null; while (cut == null && small < 20) { small++; cut = s.Wear(V.TrackL, K.Cannon, 0); } check("carriers: four small shells for a track, three for an engine, two for fuel", small == 4 && s.TrackL && !s.TrackR && s.Wear(V.Engine, K.Cannon, 0) == null && s.Wear(V.Engine, K.Cannon, 0) == null && s.Wear(V.Engine, K.Cannon, 0) == "Engine hit" && s.Wear(V.Fuel, K.Cannon, 0) == null && s.Wear(V.Fuel, K.Cannon, 0) != null && s.Fire);
        check("carriers: driver and six", br.SeatOf(V.Passenger1) == 1 && bm.SeatOf(V.Passenger6) == 6 && br.Seats.Length == 7 && bm.Seats.Length == 7);

        // The M113 and the MT-LB.
        var m1 = VehicleSpec.M113; var mt = VehicleSpec.Mtlb;
        check("carriers: a .50 through the M113's side gets the man behind it, in front of him the engine, from behind the fuel outside or a man through the ramp", into(m1, P(1.27f, 1.3f, -.95f), P(-1, 0, 0), K.Heavy) == "Side Passenger6" && into(m1, P(-1.27f, 1.3f, -.5f), P(1, 0, 0), K.Heavy) == "Side Passenger1" && into(m1, P(1.27f, 1.2f, 1f), P(-1, 0, 0), K.Heavy) == "Side Engine" && into(m1, P(1.05f, 1.2f, -2.84f), P(0, 0, 1), K.Heavy) == "Back Fuel" && into(m1, P(.6f, 1.2f, -2.35f), P(0, 0, 1), K.Heavy) == "Back Passenger8");
        check("carriers: its driver through the left side, and its front stops a .50", into(m1, P(-1.27f, 1.3f, .8f), P(1, 0, 0), K.Heavy) == "Side Driver" && m1.Hit(P(0, 1.4f, 1.98f), P(0, 0, -1), 0, K.Heavy).Times == 0f && m1.Hit(P(1.27f, 1.3f, -.95f), P(-1, 0, 0), 0, K.Bullet).Parts.Count == 0);
        check("carriers: the plates stop a .50, a rocket gets the man behind them, also turned", m1.Hit(P(.3f, 2.2f, .4f), P(0, 0, -1), 0, K.Heavy).Parts.Count == 0 && into(m1, P(-.49f, 2.2f, -.2f), P(1, 0, 0), K.Rocket) == "Side Commander" && m1.Hit(P(.5f, 2.2f, -.2f), P(-1, 0, 0), 90, K.Rocket).Parts.Contains(V.Commander));
        check("carriers: nobody has to be in the M113's turret for it to be whole", m1.MainGun == null && m1.SeatOf(V.Passenger1) == 2 && new VehicleState(m1).Line(0, true) == "");
        s = new VehicleState(m1); s.Break(V.Commander, 0); s.Break(V.Driver, 0); check("carriers: with one man left the M113 drives and says nothing about a gun", s.Men == 1 && s.Drives(20) && s.Line(20, true) == "");
        check("carriers: the MT-LB, a .50 into the front half of the benches gets a man, further back the fuel, behind the driver the engine", into(mt, P(-1.2f, 1.2f, -1.01f), P(1, 0, 0), K.Heavy) == "Side Passenger1" && into(mt, P(1.2f, 1.2f, -2.11f), P(-1, 0, 0), K.Heavy) == "Side Fuel" && into(mt, P(1.05f, 1.5f, -2.11f), P(-1, 0, 0), K.Heavy) == "Side Passenger7" && into(mt, P(-1.2f, 1.2f, .3f), P(1, 0, 0), K.Heavy) == "Side Engine");
        check("carriers: its turret turns about its own ring, right of the middle", mt.Hit(P(.76f, 1.7f, 1.186f), P(-1, 0, 0), 0, K.Rocket).Parts.Contains(V.Gunner) && mt.Hit(P(.43f, 1.7f, .85f), P(0, 0, 1), 180, K.Rocket).Parts.Contains(V.Gunner));
        Func<VehicleSpec, int, bool, VehicleHit> pane = (c, i, up) => c.Hit(c.Windows[i].At + new P3(0, .05f, .06f), P(0, 0, -1), 0, K.Bullet, false, up);
        s = new VehicleState(mt); check("carriers: a rifle through its left window gets the driver, through the right one the gunner, also while the driver looks out", pane(mt, 0, false).Window == 0 && pane(mt, 1, false).Window == 1 && pane(mt, 1, true).Window == 1 && mt.Hit(mt.Head + P(0, 0, .1f), P(0, 0, -1), 0, K.Bullet, false, true).Parts.Contains(V.Driver) && s.Snipe(0, false, 0) == "Window broken" && s.Snipe(0, false, 1) == "Driver hit" && new VehicleState(mt).Snipe(1, true, 2) == "Gunner hit");
        check("carriers: eight men in the back of both, and bullets from the MT-LB's gun", m1.Seats.Length == 9 && mt.Seats.Length == 9 && mt.SeatOf(V.Passenger8) == 8 && m1.SeatOf(V.Passenger8) == 9 && !mt.MainGun.Shells && !mt.MainGun.Shots.Hard);
        check("carriers: both tracks, from both sides", into(m1, P(1.27f, .4f, 0), P(-1, 0, 0), K.Rocket) == "Side TrackR" && into(mt, P(-1.425f, .4f, 0), P(1, 0, 0), K.Cannon) == "Side TrackL" && mt.TrackNear(P(1.3f, 0, 2), .6f) == V.TrackR);

        // Cars.
        var u = VehicleSpec.Uaz; var hv = VehicleSpec.Humvee; Func<VehicleSpec, P3, P3, K, string> meet = (c, p, d, k) => string.Join(",", c.Meet(p, d, 0, k).Parts.Select(x => x.ToString()).ToArray());
        check("cars: a bullet into the UAZ's tank, into the front wheel, through the radiator into the engine", meet(u, P(-.89f, .65f, 0), P(1, 0, 0), K.Bullet).StartsWith("Fuel") && meet(u, P(-.9f, .4f, 1.19f), P(1, 0, 0), K.Bullet) == "Wheel0" && meet(u, P(0, .9f, 1.84f), P(0, 0, -1), K.Bullet) == "Engine");
        check("cars: a bullet leaves the people to the game, a rocket finds who sits there", meet(u, P(-.89f, 1.1f, 0), P(1, 0, 0), K.Bullet) == "" && meet(u, P(-.89f, 1.1f, 0), P(1, 0, 0), K.Rocket) == "Driver,Passenger1" && meet(hv, P(1.08f, 1.1f, -.7f), P(-1, 0, 0), K.Rocket).StartsWith("Passenger3"));
        check("cars: the wheels are numbered left from the front, then right", meet(hv, P(-1.08f, .4f, 1.65f), P(1, 0, 0), K.Heavy) == "Wheel0" && meet(hv, P(-1.08f, .4f, -1.65f), P(1, 0, 0), K.Heavy) == "Wheel1" && meet(hv, P(1.08f, .4f, 1.65f), P(-1, 0, 0), K.Heavy) == "Wheel2" && meet(hv, P(1.08f, .4f, -1.65f), P(-1, 0, 0), K.Heavy) == "Wheel3");
        check("cars: the engine counts half more", hv.Meet(P(0, .9f, 2.2f), P(0, 0, -1), 0, K.Heavy).Times == 1.5f && hv.Meet(P(-1.08f, .4f, 1.65f), P(1, 0, 0), 0, K.Heavy).Times == 1f);
        check("cars: a blast takes the nearest wheel", hv.WheelNear(P(1.3f, .1f, 1.7f), .6f) == V.Wheel2 && hv.WheelNear(P(0, .1f, 5), .6f) == V.None && u.WheelNear(P(-.7f, 0, -1.2f), 3f) == V.Wheel1);
        s = new VehicleState(u); int shots = 0; string off = null; while (off == null && shots < 50) { shots++; off = s.Wear(V.Wheel0, K.Bullet, 0); }
        check("cars: eight rifle bullets or two of a .50 for a wheel, one rocket", shots == 8 && off == "Front left wheel off" && s.Wear(V.Wheel3, K.Heavy, 0) == null && s.Pace == .5f && s.Drives(1) && s.Wear(V.Wheel3, K.Heavy, 0) == "Rear right wheel off" && !s.Drives(1) && new VehicleState(u).Wear(V.Wheel1, K.Rocket, 0) == "Rear left wheel off");
        float w_ = 0; got = V.None; while (got == V.None && w_ < 60) { w_ += .1f; got = s.Mend(.1f, w_, true, false); } check("cars: one wheel back after twenty quiet seconds, then it drives at half speed", got == V.Wheel0 && w_ > 24.5f && w_ < 25.6f && VehicleState.Ready(got) == "Wheel back on" && s.Drives(w_) && s.Pace == .5f && s.Line(w_, true) == "Wheel off, repair 20 s" && s.Wear(V.Wheel0, K.Bullet, 60) == null);
        s = new VehicleState(u); for (int i = 0; i < 9; i++) s.Wear(V.Fuel, K.Bullet, 0); check("cars: the tenth bullet lights the tank, and it can be put out", !s.Fire && s.Wear(V.Fuel, K.Bullet, 0) == "Fuel tank on fire" && s.Fire && s.Mend(10.1f, 1, true, false) == V.Ammo && !s.Fire && s.Drives(2));
        s = new VehicleState(hv); for (int i = 0; i < 3; i++) s.Wear(V.Engine, K.Heavy, 0); check("cars: four of a .50 stop the engine, four more light it", !s.Engine && s.Wear(V.Engine, K.Heavy, 0) == "Engine hit" && !s.Drives(1) && s.Wear(V.Engine, K.Shell, 1) == "Engine on fire");
        check("cars: burning as long as it takes to put out doesn't kill a fresh one", u.FireHurts * VehicleState.PutOut < u.Health);
        check("cars: who sits where among the game's seats, with a gun and without", u.SeatOf(V.Driver) == 0 && u.SeatOf(V.Gunner) == 1 && u.SeatOf(V.Passenger1) == 2 && new VehicleSpec().SeatOf(V.Passenger1) == 1 && new VehicleSpec().SeatOf(V.Gunner) == -1);
        var j = VehicleSpec.Jeep; var jg = VehicleSpec.JeepGun;
        check("cars: the Willys, a bullet into the tank under the driver, the front wheel, through the grille into the engine, and nothing for the tank from the right", meet(j, P(-.722f, .58f, -.2f), P(1, 0, 0), K.Bullet) == "Fuel" && meet(j, P(-.71f, .4f, 1.016f), P(1, 0, 0), K.Bullet) == "Wheel0" && meet(j, P(0, .8f, 1.33f), P(0, 0, -1), K.Bullet) == "Engine" && meet(j, P(.71f, .36f, -1.016f), P(-1, 0, 0), K.Bullet) == "Wheel3");
        check("cars: the Willys, a rocket finds who sits there: two in the back, or the man at the gun", meet(j, P(-.722f, .9f, -1.1f), P(1, 0, 0), K.Rocket) == "Passenger2,Passenger3" && meet(jg, P(-.722f, .9f, -1.3f), P(1, 0, 0), K.Rocket) == "Gunner" && j.SeatOf(V.Passenger3) == 3 && j.SeatOf(V.Gunner) == -1 && jg.SeatOf(V.Passenger1) == 2);
        check("cars: the two Willys differ in the gun and the back seat only", j.Seats.Length == 4 && jg.Seats.Length == 2 && j.RoofGunMount == null && jg.RoofGunMount == "m2" && j.Health == jg.Health && VehicleSpec.Of("jeep") == j && VehicleSpec.Of("jeepgun") == jg);
        check("cars: the Willys burns no longer than it can take", j.FireHurts * VehicleState.PutOut < j.Health);
        var lm = VehicleSpec.Lmtv; var ur = VehicleSpec.Ural;
        check("cars: the LMTV, a bullet through the front grille into the engine, into the tank on the right, nothing from the left, a wheel", meet(lm, P(0, 1.35f, 3.22f), P(0, 0, -1), K.Bullet) == "Engine" && meet(lm, P(1.2f, .9f, .7f), P(-1, 0, 0), K.Bullet) == "Fuel" && meet(lm, P(-1.15f, .5f, -1.95f), P(1, 0, 0), K.Bullet) == "Wheel1");
        check("cars: the Ural, a bullet through the hood into the engine, a tank on each side, the last wheels", meet(ur, P(0, 1.45f, 3.19f), P(0, 0, -1), K.Bullet) == "Engine" && meet(ur, P(-1.205f, .9f, 0f), P(1, 0, 0), K.Bullet) == "Fuel" && meet(ur, P(1.18f, .95f, .3f), P(-1, 0, 0), K.Bullet) == "Fuel" && meet(ur, P(-1.18f, .5f, -2.813f), P(1, 0, 0), K.Bullet) == "Wheel2" && meet(ur, P(1.18f, .5f, -2.813f), P(-1, 0, 0), K.Bullet) == "Wheel5");
        foreach (var tk in new[] { lm, ur })
        {
            check("cars: " + tk.Id + " takes twelve, each seat inside the place where a shell finds him, the benches looking inward", tk.Seats.Length == 12 && tk.SeatTurn.Length == 12 && tk.Crew == 12 && Enumerable.Range(0, 12).All(i => { var z = tk.Zones.First(q => q.Part == (i == 0 ? V.Driver : V.Passenger1 + i - 1)); var p = tk.Seats[i]; return tk.SeatOf(z.Part) == i && p.X > z.X0 && p.X < z.X1 && p.Y > z.Y0 && p.Y < z.Y1 && p.Z > z.Z0 && p.Z < z.Z1 && (i < 2 ? tk.SeatTurn[i] == 0f : tk.SeatTurn[i] * p.X < 0f); }));
            check("cars: " + tk.Id + ", a rocket into the side takes one on the near bench, a tank's shell the one across from him too", meet(tk, P(-1.2f, 2.1f, tk.Seats[3].Z), P(1, 0, 0), K.Rocket) == "Passenger3" && meet(tk, P(-1.2f, 2.1f, tk.Seats[3].Z), P(1, 0, 0), K.Shell) == "Passenger3,Passenger8");
            check("cars: " + tk.Id + "'s canvas stops nothing, its frame stops a rifle", tk.Cover && tk.Boxes.Count(q => q.Name.StartsWith("cover") && q.Thin == 2) == 4 && tk.Boxes.Count(q => q.Name.StartsWith("frame") && q.Thin == 1) == 2);
            check("cars: " + tk.Id + " burns no longer than it can take", tk.FireHurts * VehicleState.PutOut < tk.Health);
        }
        check("cars: the Ural stands level: its axles carry what is right for where they are", Math.Abs(ur.Axles.Select((z, i) => z * ur.Carry[i]).Sum()) < .1f && Math.Abs(ur.Carry.Sum() - ur.Axles.Length) < .001f && ur.Carry.Length == ur.Axles.Length);
        var six = new VehicleSpec { Car = true, Axles = new[] { 2.2f, -.8f, -2.2f }, WheelX = 1f, Windows = new VehicleWindow[0] }; s = new VehicleState(six); s.Wear(V.Wheel4, K.Shell, 0); check("cars: six wheels: one less hurts less, three and it lies there", s.Wheel.Length == 6 && s.Pace > .6f && s.Wear(V.Wheel1, K.Shell, 0) == "Middle left wheel off" && s.Drives(1) && s.Wear(V.Wheel0, K.Shell, 0) != null && !s.Drives(1) && six.WheelAt(4).X == 1f && six.WheelAt(4).Z == -.8f && s.Wear(V.Wheel7, K.Shell, 0) == null);
        foreach (var v in VehicleSpec.All.Where(q => q.Car))
        {
            check("cars: " + v.Id + " complete", v.Seats.Length > 0 && v.Axles.Length > 1 && v.Zones.Any(z => z.Part == V.Engine) && v.Zones.Any(z => z.Part == V.Fuel) && v.Zones.Any(z => z.Part == V.Driver) && v.Zones.Count(z => VehicleSpec.IsWheel(z.Part)) == v.Axles.Length * 2 && v.Zones.Count(z => z.Part >= V.Passenger1) == v.Seats.Length - 1 && v.Zones.All(z => z.X0 < z.X1 && z.Y0 < z.Y1 && z.Z0 < z.Z1) && v.Boxes.All(q => q.X0 < q.X1 && q.Y0 < q.Y1 && q.Z0 < q.Z1) && (v.RoofGunMount == null || MountSpec.All.Any(q => q.Id == v.RoofGunMount)));
            check("cars: " + v.Id + "'s boxes have their names", Enumerable.Range(0, v.Axles.Length * 2).All(i => v.Boxes.Any(q => q.Name == "wheel box" + i && q.Pass && q.Thin == 0)) && Enumerable.Range(0, v.Panes).All(i => v.Boxes.Any(q => q.Name == "glass" + i && q.Pass && q.Thin == 2)) && v.Boxes.Any(q => q.Name == "engine box"));
            for (int i = 0; i < v.Axles.Length * 2; i++) { var at_ = v.WheelAt(i); var box = v.Boxes.First(q => q.Name == "wheel box" + i); check("cars: " + v.Id + "'s wheel " + i + " is where its box is", at_.X > box.X0 && at_.X < box.X1 && at_.Z > box.Z0 && at_.Z < box.Z1 && Math.Abs(at_.Y - v.WheelR) < .01f); }
            check("cars: " + v.Id + "'s solid boxes clear the ground on a bare hub", v.Boxes.Where(q => !q.Pass && q.On == VehicleOn.Hull).All(q => q.Y0 > v.WheelR - v.HubR));
            string file = System.IO.Path.Combine(src, "../../assets/weapons/" + v.Model + ".bin"); var g = GunModelFile.Read(System.IO.File.ReadAllBytes(file)); var need = "hull grilles grilles_burnt wheelL wheelR hubL hubR far_hull".Split(' ').Concat(v.Extras).Concat(v.Cover ? new[] { "cover", "far_cover" } : new string[0]).Concat(Enumerable.Range(0, v.Panes).SelectMany(i => new[] { "glass" + i, "glass" + i + "x" }));
            var gone = need.Where(q => !g.Pieces.ContainsKey(q)).ToArray(); check("cars: " + v.Id + "'s file has every piece" + (gone.Length > 0 ? ", missing " + string.Join(" ", gone) : ""), gone.Length == 0);
            int near = g.Pieces.Sum(q => q.Value.Tris.Length / 3 * (q.Key == "wheelL" || q.Key == "wheelR" || q.Key == "hubL" || q.Key == "hubR" ? v.Axles.Length : q.Key.StartsWith("far_") || q.Key == "grilles_burnt" || q.Key.EndsWith("x") ? 0 : 1)), away = g.Pieces.Where(q => q.Key.StartsWith("far_")).Sum(q => q.Value.Tris.Length / 3);
            check("cars: " + v.Id + " is light enough, " + near + " triangles near, " + away + " far", near < 20000 && away < 1000);
        }
        Console.WriteLine("vehicle parts: " + (n - failed) + "/" + n); return failed;
    }
}
