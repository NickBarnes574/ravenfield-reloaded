// The vehicle workbench: which parts go together, what they change, and that every build is a whole vehicle (VehicleKitModel.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RavenfieldController;
using S = RavenfieldController.KitSlot;
using V = RavenfieldController.VehiclePart;

static class VehicleKitTests
{
    static int n, failed;
    static void check(string what, bool ok) { n++; if (!ok) { failed++; Console.WriteLine("FAIL vehicle kits: " + what); } }
    static VehicleBuild B(string s) { return VehicleBuild.Parse(s); }

    public static int Run(string src)
    {
        n = failed = 0; var files = new Dictionary<string, GunModelFile>(); Func<string, GunModelFile> file = f => { GunModelFile g; return files.TryGetValue(f, out g) ? g : files[f] = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/weapons/" + f + ".bin"))); };

        // text
        check("all standard is its id alone", B("humvee").ToString() == "humvee" && B("humvee:roof=m2;cover=plates").ToString() == "humvee" && B("humvee").Standard && B("tank") == null && B("") == null);
        check("only what isn't standard, in the order of its places", B("humvee:paint=tan;roof=mk19").ToString() == "humvee:roof=mk19;paint=tan");
        check("what it doesn't know is left out", B("humvee:roof=laser;wings=big;front=guard;=;x").ToString() == "humvee:front=guard");
        check("a text that doesn't go together is put right", B("humvee:roof=tow").ToString() == "humvee:roof=tow;cover=open" && B("humvee:rack=roof").ToString() == "humvee:rack=rear" && B("humvee:load=ammo").ToString() == "humvee");

        // what goes together
        var b = B("humvee"); check("the plates don't fit around the TOW", b.Also(S.Roof, "tow").Contains("plates") && b.Standard && b.Fit(S.Roof, "tow").Contains("TOW") && b[S.Cover] == "open");
        check("the plates need a machine gun", b.Fit(S.Cover, "plates").Contains("M2") && b[S.Roof] == "m2" && b.Standard);
        b.Fit(S.Rack, "roof"); check("a roof rack takes the gun off, and brings ammunition", b[S.Roof] == "none" && b[S.Cover] == "open" && b[S.Load] == "ammo" && b[S.Rack] == "roof");
        check("a gun sends the roof rack to the rear", b.Fit(S.Roof, "mk19").Contains("rear") && b[S.Rack] == "rear" && b[S.Load] == "ammo" && b[S.Cover] == "open");
        b.Fit(S.Rack, "none"); check("without a rack nothing is on it", b[S.Load] == "none"); check("medicine brings a rack", b.Fit(S.Load, "medic").Length > 0 && b[S.Rack] == "rear"); check("an unknown part changes nothing", b.Fit(S.Roof, "x") == "" && b[S.Roof] == "mk19");

        // numbers
        var h = B("humvee:front=guard;rack=rear;load=ammo;lights=bar;electronics=jammer"); check("the patrol car is 98 km/h fast and pulls 92 %", Math.Abs(h.Spec.TopKmh - 98f) < .01f && Math.Round(h.Pull * 100f) == 92 && h.Spec.CrashShare == .5f && h.Spec.Refills && !h.Spec.Heals && h.Spec.Jams == 40f && h.Spec.Beam && h.Describe() == "Your build: 5 parts");
        check("standard is the vehicle itself", ReferenceEquals(B("humvee").Spec, VehicleSpec.Humvee) && ReferenceEquals(VehicleSpec.Of("humvee"), VehicleSpec.Humvee) && VehicleSpec.Humvee.Key == "humvee");
        check("a build is found by its text, and made once", VehicleSpec.Of(h.ToString()) == h.Spec && h.Spec.Id == "humvee" && h.Spec.Key == h.ToString() && VehicleSpec.Of("tank:x=y") == null);
        check("the standard one stays as it was", VehicleSpec.Humvee.TopKmh == 105f && VehicleSpec.Humvee.Cabin && VehicleSpec.Humvee.Boxes.Any(x => x.Name == "side L") && VehicleSpec.Humvee.RoofGunMount == "m2" && VehicleSpec.Lmtv.Seats.Length == 12 && VehicleSpec.Lmtv.Cover);
        check("your truck keeps its canvas", B("lmtv").Spec.Cover && B("lmtv").Spec.CoverStays && !B("lmtv:bed=open").Spec.Cover && !B("lmtv:bed=open").Spec.Boxes.Any(x => x.Name.StartsWith("cover")) && B("lmtv").Spec.Places == 12);
        var t = B("lmtv:bed=gun").Spec; check("gun truck: eight places, two guns, slower", t.Places == 8 && t.BedGuns.Length == 2 && t.TopKmh == 82f && t.BedGunOf(1) == 0 && t.BedGunOf(2) == 1 && t.BedGunOf(0) < 0 && t.BedGunOf(3) < 0);
        t = B("lmtv:bed=gun;ring=m2").Spec; check("with a gun on the cab its man has the passenger's place", t.Places == 8 && t.Manned && t.SeatOf(V.Gunner) == 1 && t.SeatOf(V.Passenger1) == 2 && t.Seats.Count(p => p.Z > 1f) == 1);
        check("supplies leave the two in the cab", B("lmtv:bed=supplies").Spec.Places == 2 && B("lmtv:bed=supplies").Spec.Refills && B("lmtv:bed=supplies").Spec.Heals && B("lmtv:bed=supplies").Spec.SupplyReach == 10f);
        check("no doors: nobody is behind metal, and a rifle hits the driver from the side", !B("humvee:sides=open").Spec.Cabin && !B("humvee:sides=open").Spec.Boxes.Any(x => x.Name.StartsWith("side")));
        check("the cage breaks six of ten rockets, bullets pass", B("humvee:sides=cage").Spec.CageBreaks == .6f && B("humvee:sides=cage").Spec.Boxes.Where(x => VehicleSpec.IsCage(x.Name)).All(x => x.Pass) && B("humvee:sides=cage").Spec.Boxes.Count(x => VehicleSpec.IsCage(x.Name)) == 3 && B("humvee:sides=cage;back=spare").Spec.Boxes.Count(x => VehicleSpec.IsCage(x.Name)) == 2);
        var wheel = new VehicleState(B("humvee:back=spare").Spec); wheel.Break(V.Wheel0, 0f); wheel.Break(V.Wheel1, 0f); V done = V.None; float at = 10f; while (done == V.None && at < 60f) { done = wheel.Mend(.5f, at, true, false); at += .5f; } check("the spare is on in 8 s", done == V.Wheel0 && Math.Abs(at - 18f) < .6f); at = 20f; done = V.None; while (done == V.None && at < 60f) { done = wheel.Mend(.5f, at, true, false); at += .5f; } check("the next one takes 20 s", done == V.Wheel1 && Math.Abs(at - 40f) < .6f);

        // the motorcycle
        var moto = B("dirtbike:sidecar=gun;rack=ammo").Spec; check("dirt bike with the gun: two places, three wheels, stays upright, slower", moto.Places == 2 && moto.Manned && moto.WheelCount == 3 && !moto.Bike.Leans && moto.SeatOf(V.Gunner) == 1 && moto.TopKmh == 88f && moto.Refills && new VehicleState(moto).Wheel.Length == 3);
        check("the standard one stays on two wheels", VehicleSpec.DirtBike.Bike.Leans && VehicleSpec.DirtBike.Bike.At.Length == 2 && VehicleSpec.DirtBike.WheelCount == 2 && B("dirtbike").Spec == VehicleSpec.DirtBike && B("dirtbike:exhaust=quiet").Spec.Bike.Leans && B("dirtbike:exhaust=quiet").Spec.Seen == .5f);
        check("the gunner looks past the driver and the front wheel", Math.Tan((90 - moto.Aside) * Math.PI / 180) * moto.Ring.X + moto.Ring.Z > moto.Bike.At[0].Z + moto.Bike.R[0]); check("its gun has him behind it and his feet before him", moto.RoofGun.Z - moto.RoofGunner.Z > .5f && moto.Bike.GunnerFeet.Z > moto.RoofGunner.Z + .3f);
        check("the stretcher heals, the guards halve a fall", B("dirtbike:sidecar=stretcher").Spec.Heals && !B("dirtbike:sidecar=stretcher").Spec.Manned && B("dirtbike:front=guard").Spec.Bike.FallHurts == .5f && B("dirtbike:launcher=at4").Spec.SpareRockets == 1);

        // facts
        var facts = VehicleBuild.Compare(B("humvee"), B("humvee:roof=tow"), false); Func<string, VehicleBuild.Fact> fact = name => facts.FirstOrDefault(x => x.Name == name);
        check("the TOW against the M2", fact("Gun").Now == "TOW" && fact("Gunner").Now == "Open" && fact("Gunner").Better < 0 && fact("Damage").Better > 0 && fact("Shots before reload").Now == "1" && fact("Top speed").Was == "105 km/h" && fact("Top speed").Now == "103 km/h" && fact("Seats").Name == null);
        check("nothing to say about the same", VehicleBuild.Compare(h, h, false).Count == 0 && VehicleBuild.Compare(h, h, true).Count == 3);

        // the Sno-Cat has nothing but its paint
        var cat = B("snocat:paint=orange"); check("the Sno-Cat comes white, and in five more colors", VehicleKit.Of("snocat").OnlyPaint && !VehicleKit.Of("humvee").OnlyPaint && VehicleKit.Of("snocat").Parts(S.Paint).Length == 6 && B("snocat")[S.Paint] == "white" && ReferenceEquals(B("snocat").Spec, VehicleSpec.Snocat));
        check("its paint changes nothing else", cat.Spec.Paint == "orange" && cat.Spec.TopKmh == VehicleSpec.Snocat.TopKmh && cat.Spec.Boxes.Length == VehicleSpec.Snocat.Boxes.Length && cat.Spec.Tracked && !cat.Spec.CoverStays && VehicleBuild.Compare(B("snocat"), cat, false).Count == 0 && cat.Describe() == "Rescue orange paint" && B("snocat").Describe() == "Standard");

        // every vehicle that can be built: its pieces exist, its people have room, its parts are in the right place
        var random = new Random(7); int built = 0;
        foreach (var kit in VehicleKit.All)
        {
            check(kit.Id + ": colors fit the paint picture", file(kit.File ?? VehicleSpec.Of(kit.Id).Model).Rgb.Count <= 28);
            foreach (var k in kit.Slots) { check(kit.Id + " " + k.Key + ": a choice", k.Value.Length > 1 && k.Value.Select(p => p.Id).Distinct().Count() == k.Value.Length); foreach (var p in k.Value) check(p.Name + ": no dashes, a gun that exists", !(p.Short + p.Text).Contains("—") && (p.Gun == null || MountSpec.All.Any(m => m.Id == p.Gun && m.Side == MountSide.Ours))); }
            foreach (var r in kit.Ready) check(r.Key + " is a whole build", r.Value == kit.Id || B(r.Value).ToString() == r.Value && B(r.Value).Changes().Count > 1);
            var used = new HashSet<string>();
            for (int i = 0; i < 1500; i++)
            {
                var x = new VehicleBuild(kit); foreach (var k in kit.Slots) if (random.Next(2) == 0) x.Fit(k.Key, k.Value[random.Next(k.Value.Length)].Id); string key = x.ToString(); var s = x.Spec; built++;
                if (B(key).ToString() != key) check(key + " survives the file", false);
                var all = s.KitHull.Concat(s.KitFar).Concat(s.KitTop).Concat(s.KitFork).ToList(); if (s.Bike != null && !s.Bike.Leans) { all.Add(s.Bike.Wheel(2).TrimStart('+')); all.Add(s.Bike.Wheel(2, true).TrimStart('+')); } if (s.Shield != null) all.Add(s.Shield); foreach (var v in s.Swap.Values) if (v.Length > 0) all.Add(v); if (s.BedGuns.Length > 0) all.Add("bedshield"); foreach (var q in all) { used.Add(q); if (kit.File == null || !file(kit.File).Pieces.ContainsKey(q)) check(key + " has " + q, false); } if (all.Distinct().Count() != all.Count) check(key + " hangs nothing twice", false);
                foreach (var q in s.Swap.Keys) if (!file(s.Model).Pieces.ContainsKey(q)) check(key + " swaps " + q + ", which it has", false);
                if (s.SeatTurn != null && s.SeatTurn.Length != s.Seats.Length || s.Places != s.Crew) check(key + " counts its places", false);
                for (int p = 0; p < s.Seats.Length; p++) { for (int o = 0; o < p; o++) if ((s.Seats[p] - s.Seats[o]).Length < (s.Saddle ? .34f : .45f)) check(key + ": places " + o + " and " + p + " have room", false); var part = p == 0 ? V.Driver : V.Passenger1 + p - 1; if (s.Zones.Count(z => z.Part == part) != 1 || s.SeatOf(part) != (p == 0 ? 0 : p + (s.Manned ? 1 : 0))) check(key + ": " + part + " sits there", false); else { var z = s.Zones.First(q => q.Part == part); if (s.Seats[p].X < z.X0 || s.Seats[p].X > z.X1 || s.Seats[p].Z < z.Z0 || s.Seats[p].Z > z.Z1) check(key + ": " + part + "'s box is where he sits", false); } }
                if (s.Zones.Any(z => z.Part == V.Gunner) != s.Manned || s.Zones.Count(z => VehicleSpec.IsMan(z.Part)) != s.Places) check(key + " a box for everyone", false);
                if (s.TopKmh < (s.Tracked ? 40f : 70f) || s.TopKmh > 115f || s.Pull < .55f || s.Pull > s.Pull + 1f) check(key + " still drives, " + s.TopKmh, false); if (s.Boxes.Select(q => q.Name + q.On).Distinct().Count() != s.Boxes.Length) check(key + " boxes have their own names", false);
            }
            if (kit.File == null) continue; var never = file(kit.File).Pieces.Keys.Where(q => !used.Contains(q)).ToList(); check(kit.Id + " uses all its pieces, not " + string.Join(", ", never.ToArray()), never.Count == 0);
        }
        Console.WriteLine("vehicle kits: " + (n - failed) + "/" + n + ", " + built + " builds"); return failed;
    }
}
