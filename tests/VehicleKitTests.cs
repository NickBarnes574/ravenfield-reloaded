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

        // the MRZR: the whole squad, or a gun, freight or stretchers in the bed
        var z8 = B("mrzr").Spec; check("MRZR: eight places, the passenger has the M240B and stays in his seat", z8 == VehicleSpec.Mrzr && z8.Places == 8 && z8.Crew == 8 && z8.BedGunOf(1) == 0 && z8.BedGuns[0].Gun == "m240b" && z8.BedGuns[0].Sits && (z8.BedGuns[0].Man - z8.Seats[1]).Length < .001f && z8.BedGunSpec(0).RoofGunMount == "m240b" && z8.BedGunSpec(0).Shield == null);
        check("MRZR: the passenger reaches the grips wherever the gun points", Enumerable.Range(0, 24).All(i => { float yaw = -35f + 5f * i; double a = yaw * Math.PI / 180; var m = MountSpec.All.First(x => x.Id == "m240b"); var grip = new P3(.455f + m.GripZ * (float)Math.Sin(a), 1.35f, .64f + m.GripZ * (float)Math.Cos(a)); return (grip - new P3(.3f, 1.1f, .155f)).Length < .62f; }));
        foreach (var id in new[] { "m2", "mk19", "tow" }) { var g5 = B("mrzr:bed=" + id).Spec; check("MRZR with the " + id + ": five people, its gunner stays in the bed", g5.Places == 5 && g5.SeatOf(V.Gunner) == 1 && g5.SeatOf(V.Passenger1) == 2 && Enumerable.Range(-22, 45).Where(i => Math.Abs(i * 5f) <= g5.Aside).All(i => { var at_ = g5.GunnerAt(i * 5f); return Math.Abs(at_.X) < .622f && at_.Z < -.8f && at_.Z > -1.7f; }) && g5.Aside == (id == "tow" ? 80f : 110f)); }
        check("MRZR: freight and stretchers help, four people", B("mrzr:bed=ammo").Spec.Refills && B("mrzr:bed=litter").Spec.Heals && B("mrzr:bed=litter").Spec.Places == 4 && B("mrzr:bed=ammo;front=rack").Spec.Heals);
        check("MRZR: a spare wheel needs a closed tailgate", B("mrzr:back=spare").ToString() == "mrzr" && B("mrzr:bed=open;back=spare").Spec.FirstWheel == 8f); var zb = B("mrzr"); check("MRZR: fitting the spare takes the seats out and says so", zb.Fit(KitSlot.Back, "spare").Length > 0 && zb[KitSlot.Bed] == "open"); check("MRZR: and the seats take it off again", zb.Fit(KitSlot.Bed, "seats").Length > 0 && zb.Standard);
        zb = B("mrzr:bed=m2"); check("MRZR: a roof rack or a gun in the bed", zb.Fit(KitSlot.Canopy, "rack").Length > 0 && zb[KitSlot.Bed] == "open" && zb.Fit(KitSlot.Bed, "tow").Length > 0 && zb[KitSlot.Canopy] == "none" && zb[KitSlot.Bed] == "tow");

        // facts
        var facts = VehicleBuild.Compare(B("humvee"), B("humvee:roof=tow"), false); Func<string, VehicleBuild.Fact> fact = name => facts.FirstOrDefault(x => x.Name == name);
        check("the TOW against the M2", fact("Gun").Now == "TOW" && fact("Gunner").Now == "Open" && fact("Gunner").Better < 0 && fact("Damage").Better > 0 && fact("Shots before reload").Now == "1" && fact("Top speed").Was == "105 km/h" && fact("Top speed").Now == "103 km/h" && fact("Seats").Name == null);
        check("nothing to say about the same", VehicleBuild.Compare(h, h, false).Count == 0 && VehicleBuild.Compare(h, h, true).Count == 3);

        // every vehicle that can be built: its pieces exist, its people have room, its parts are in the right place
        Func<VehicleSpec, int, P3> sits = (s, i) => { double a = s.SeatTurn != null ? s.SeatTurn[i] * Math.PI / 180 : 0; var p = s.Seats[i]; return s.Floors == null ? p : new P3(p.X + .1f * (float)Math.Sin(a), p.Y, p.Z + .1f * (float)Math.Cos(a)); };      // the game's men sit .1 m ahead of their seat: that counts where they sit back to back
        var random = new Random(7); int built = 0;
        foreach (var kit in VehicleKit.All)
        {
            check(kit.Id + ": colors fit the paint picture", file(kit.File).Rgb.Count <= 28);
            foreach (var k in kit.Slots) { check(kit.Id + " " + k.Key + ": a choice", k.Value.Length > 1 && k.Value.Select(p => p.Id).Distinct().Count() == k.Value.Length); foreach (var p in k.Value) check(p.Name + ": no dashes, a gun that exists", !(p.Short + p.Text).Contains("—") && (p.Gun == null || MountSpec.All.Any(m => m.Id == p.Gun && m.Side == MountSide.Ours))); }
            foreach (var r in kit.Ready) check(r.Key + " is a whole build", r.Value == kit.Id || B(r.Value).ToString() == r.Value && B(r.Value).Changes().Count > 1);
            var used = new HashSet<string>();
            for (int i = 0; i < 1500; i++)
            {
                var x = new VehicleBuild(kit); foreach (var k in kit.Slots) if (random.Next(2) == 0) x.Fit(k.Key, k.Value[random.Next(k.Value.Length)].Id); string key = x.ToString(); var s = x.Spec; built++;
                if (B(key).ToString() != key) check(key + " survives the file", false);
                var all = s.KitHull.Concat(s.KitFar).Concat(s.KitTop).ToList(); if (s.Shield != null) all.Add(s.Shield); foreach (var v in s.Swap.Values) if (v.Length > 0) all.Add(v); all.AddRange(s.BedGuns.Where(q => q.Shield != null).Select(q => q.Shield).Distinct()); foreach (var q in all) { used.Add(q); if (!file(kit.File).Pieces.ContainsKey(q)) check(key + " has " + q, false); } if (all.Distinct().Count() != all.Count) check(key + " hangs nothing twice", false);
                foreach (var q in s.Swap.Keys) if (!file(s.Model).Pieces.ContainsKey(q)) check(key + " swaps " + q + ", which it has", false);
                if (s.SeatTurn != null && s.SeatTurn.Length != s.Seats.Length || s.Places != s.Crew) check(key + " counts its places", false);
                for (int p = 0; p < s.Seats.Length; p++) { for (int o = 0; o < p; o++) if ((sits(s, p) - sits(s, o)).Length < .45f) check(key + ": places " + o + " and " + p + " have room", false); var part = p == 0 ? V.Driver : V.Passenger1 + p - 1; if (s.Zones.Count(z => z.Part == part) != 1 || s.SeatOf(part) != (p == 0 ? 0 : p + (s.Manned ? 1 : 0))) check(key + ": " + part + " sits there", false); else { var z = s.Zones.First(q => q.Part == part); if (s.Seats[p].X < z.X0 || s.Seats[p].X > z.X1 || s.Seats[p].Z < z.Z0 || s.Seats[p].Z > z.Z1) check(key + ": " + part + "'s box is where he sits", false); } }
                if (s.Zones.Any(z => z.Part == V.Gunner) != s.Manned || s.Zones.Count(z => VehicleSpec.IsMan(z.Part)) != s.Places) check(key + " a box for everyone", false);
                if (s.TopKmh < 70f || s.TopKmh > 115f || s.Pull < .55f || s.Pull > s.Pull + 1f) check(key + " still drives, " + s.TopKmh, false); if (s.Boxes.Select(q => q.Name + q.On).Distinct().Count() != s.Boxes.Length) check(key + " boxes have their own names", false);
            }
            var never = file(kit.File).Pieces.Keys.Where(q => !used.Contains(q)).ToList(); check(kit.Id + " uses all its pieces, not " + string.Join(", ", never.ToArray()), never.Count == 0);
        }
        Console.WriteLine("vehicle kits: " + (n - failed) + "/" + n + ", " + built + " builds"); return failed;
    }
}
