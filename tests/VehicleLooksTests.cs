// How our own vehicles show in lists, on the map and above them (VehicleLooks.cs), and that every one of our guns and vehicles has its picture.
using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class VehicleLooksTests
{
    static int n, failed;
    static void check(string what, bool ok) { n++; if (!ok) { failed++; Console.WriteLine("FAIL: " + what); } }
    static bool Png(string file, int w, int h)
    {
        if (!File.Exists(file)) return false; var b = File.ReadAllBytes(file);
        return b.Length > 24 && b[1] == 'P' && b[2] == 'N' && (b[18] << 8 | b[19]) == w && (b[22] << 8 | b[23]) == h;
    }
    public static int Run(string src)
    {
        string assets = Path.Combine(src, "../../assets/"); var kinds = "Tank Apc JeepMachineGun Jeep TransportHelicopter AttackHelicopter Quad Rhib".Split(' ');
        foreach (var s in VehicleSpec.All)
        {
            check(s.Id + " has its picture", Png(assets + "art/vehicles/" + s.Id + ".png", 768, 512) && VehicleLooks.Picture(s) == "art.vehicles." + s.Id + ".png");
            check(s.Id + "'s icon is there", File.Exists(assets + "icons/tactical/" + VehicleLooks.Icon(s) + ".png"));
            check(s.Id + " has a shape on the map", MapMarkerModel.KindOfSpawn(VehicleLooks.Kind(s)) != null);
        }
        foreach (var g in GunSpec.All) check(g.Id + " has its picture", Png(assets + "art/guns/" + g.Id + ".png", 768, 384));
        foreach (var g in GrenadeSpec.All) check(g.Name + " has its picture", Png(assets + "art/" + g.Piece + ".png", 768, 384));
        foreach (var yours in new[] { true, false }) foreach (var k in kinds) foreach (var s in VehicleLooks.For(k, yours, true))
            check(s.Id + " counts as what it stands in for", VehicleLooks.Kind(s) == k);
        check("no side gets the other's", !kinds.SelectMany(k => VehicleLooks.For(k, true, true)).Intersect(kinds.SelectMany(k => VehicleLooks.For(k, false, true))).Any());
        check("snowmobiles only in the snow, the dirt bike where there is none", VehicleLooks.For("Quad", true, false).Single() == VehicleSpec.DirtBike && VehicleLooks.For("Quad", false, false).Length == 0 && VehicleLooks.For("Quad", true, true)[0] == VehicleSpec.Titan && VehicleLooks.For("Quad", false, true)[0] == VehicleSpec.A1);
        check("the Sno-Cat only comes in the snow, beside the Humvee, and never for the enemy", VehicleLooks.For("JeepMachineGun", true, true).SequenceEqual(new[] { VehicleSpec.Humvee, VehicleSpec.Snocat }) && VehicleLooks.For("JeepMachineGun", true, false).Single() == VehicleSpec.Humvee && !kinds.Any(k => VehicleLooks.For(k, false, true).Contains(VehicleSpec.Snocat)));
        check("the Vityaz only comes in the snow, beside the Ural, and never for you", VehicleLooks.For("Jeep", false, true).SequenceEqual(new[] { VehicleSpec.Ural, VehicleSpec.Vityaz }) && VehicleLooks.For("Jeep", false, false).Single() == VehicleSpec.Ural && !kinds.Any(k => VehicleLooks.For(k, true, true).Contains(VehicleSpec.Vityaz)) && VehicleLooks.Icon(VehicleSpec.Vityaz) == "vehicle-transport-truck");
        check("the enemy's transport helicopter is the Mi-17, and no planes", VehicleLooks.For("TransportHelicopter", false, true).Single() == VehicleSpec.Mi17 && VehicleLooks.For("AttackPlane", true, true).Length == 0);
        check("the enemy's small boat is the BL-680, yours the SOC-R", VehicleLooks.For("Rhib", false, false)[0] == VehicleSpec.Bl680 && VehicleLooks.For("Rhib", true, false).Single() == VehicleSpec.Socr && VehicleLooks.Icon(VehicleSpec.Socr) == "vehicle-patrol-boat" && VehicleLooks.Icon(VehicleSpec.Bl680) == "vehicle-patrol-boat");
        check("finer icons", VehicleLooks.Icon(VehicleSpec.Bradley) == "vehicle-ifv" && VehicleLooks.Icon(VehicleSpec.M113) == "vehicle-apc" && VehicleLooks.Icon(VehicleSpec.Ural) == "vehicle-transport-truck" && VehicleLooks.Icon(VehicleSpec.Jeep) == "vehicle-jeep" && VehicleLooks.Icon(VehicleSpec.JeepGun) == "vehicle-armed-jeep");
        check("the M163 only stands where a map asks for it", VehicleLooks.Kind(VehicleSpec.M163) == "Apc" && !kinds.Any(k => VehicleLooks.For(k, true, true).Concat(VehicleLooks.For(k, false, true)).Contains(VehicleSpec.M163)));
        check("the Shilka only stands where a map asks for it", VehicleLooks.Kind(VehicleSpec.Shilka) == "Apc" && !kinds.Any(k => VehicleLooks.For(k, true, true).Concat(VehicleLooks.For(k, false, true)).Contains(VehicleSpec.Shilka)));
        check("what comes in a game vehicle's place, in words", VehicleLooks.Called(VehicleLooks.For("Tank", false, false)) == "T-72" && VehicleLooks.Called(VehicleLooks.For("Apc", true, false)) == "M2 BRADLEY + 2 more" && VehicleLooks.Listed(VehicleLooks.For("Apc", true, false)) == "M2 BRADLEY, M113 or STRYKER" && VehicleLooks.Listed(VehicleLooks.For("Tank", true, false)) == "M1 ABRAMS");
        byte r = 120, g1 = 60, b = 0, a = 255; PictureCut.Solid(ref r, ref g1, ref b, ref a); check("a dim spot becomes a thin one, and lies on black as before", a == 120 && r == 255 && g1 * a / 255 == 59 && b == 0);
        r = g1 = b = 4; a = 255; check("the sheet is found", PictureCut.OnBlack(r, g1, b, a) && !PictureCut.OnBlack(r, g1, b, 0) && !PictureCut.OnBlack(40, 4, 4, 255)); PictureCut.Solid(ref r, ref g1, ref b, ref a); check("the sheet goes", a == 0);
        Console.WriteLine("vehicle looks: " + (n - failed) + "/" + n); return failed;
    }
}
