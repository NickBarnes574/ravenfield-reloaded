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

        foreach (var v in VehicleSpec.All)
        {
            check("vehicle parts: " + v.Id + " has boxes on hull, turret and gun", v.Wide > 1f && v.Long > 3f && v.Boxes.Any(q => q.On == VehicleOn.Hull) && v.Boxes.Any(q => q.On == VehicleOn.Turret) && v.Boxes.Any(q => q.On == VehicleOn.Gun) && v.Boxes.All(q => q.X0 < q.X1 && q.Y0 < q.Y1 && q.Z0 < q.Z1));
            check("vehicle parts: " + v.Id + " complete", v.Wheels.Length > 0 && v.Zones.Any(z => z.Part == V.Engine) && v.Zones.Any(z => z.Part == V.Driver) && v.Zones.Any(z => z.Part == V.Gunner) && v.Zones.Any(z => z.Part == V.Ammo) && v.Zones.All(z => z.X0 < z.X1 && z.Y0 < z.Y1 && z.Z0 < z.Z1) && MountSpec.All.Any(m => m.Id == v.RoofGunMount));
            string file = System.IO.Path.Combine(src, "../../assets/weapons/" + v.Model + ".bin"); var g = GunModelFile.Read(System.IO.File.ReadAllBytes(file)); var need = ("hull grilles grilles_burnt hatch head wheel idler sprocket tracklaid far_hull turret far_turret mantlet barrel far_barrel").Split(' ').Concat(Enumerable.Range(0, v.Phases).Select(i => "track" + i)).Concat(Enumerable.Range(0, v.Skirts).SelectMany(i => new[] { "skirtL" + i, "skirtR" + i })).Concat(Enumerable.Range(0, v.Windows.Length).SelectMany(i => new[] { "glass" + i, "glass" + i + "x" }));
            var gone = need.Where(n => !g.Pieces.ContainsKey(n)).ToArray(); check("vehicle parts: " + v.Id + "'s file has every piece" + (gone.Length > 0 ? ", missing " + string.Join(" ", gone) : ""), gone.Length == 0);
            int near = g.Pieces.Sum(p => p.Value.Tris.Length / 3 * (p.Key == "wheel" ? 2 * v.Wheels.Length : p.Key == "idler" || p.Key == "sprocket" || p.Key == "track0" ? 2 : p.Key.StartsWith("track") || p.Key.StartsWith("far_") || p.Key == "grilles_burnt" || p.Key == "head" || p.Key == "hole" || p.Key.EndsWith("x") ? 0 : 1)), away = g.Pieces.Where(p => p.Key.StartsWith("far_")).Sum(p => p.Value.Tris.Length / 3);
            check("vehicle parts: " + v.Id + " is light enough, " + near + " triangles near, " + away + " far", near < 32000 && away < 3000);
        }
        Console.WriteLine("vehicle parts: " + (n - failed) + "/" + n); return failed;
    }
}
