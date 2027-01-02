// Yours: the MRZR-D4, a light open buggy for the whole squad (approved as an idea by Nick, 2 Jan 2027; "carries the whole squad, and would be fun in the vehicle editor with different guns and racks"). mrzr.py, in docs/vehicles/source of the project files.
// Driver, a passenger with an M240B on a swing arm, two behind them, four in the bed: two look out to the sides, two back. In the workbench the bed takes a gun, freight or stretchers instead. Everyone in the open, a rifle goes through all of it.
// The engine lies under the bed, the fuel under the front passenger. No windshield. Numbers only, no Unity; on the vehicle: OwnCars.cs, OwnVehicleKits.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal sealed partial class VehicleKit
    {
        static VehicleKit Mrzr()
        {
            return new VehicleKit { Id = "mrzr", Kind = "Light vehicle", File = "mrzr_kit", Text = "Small, open buggy that carries eight. It stops no bullets." }
                .Add(KitSlot.Bed, P("seats", "Four seats", "Room for the whole squad", "Two look out to the sides, two to the back. All of them can shoot."),
                    P("m2", "M2 Browning", ".50 machine gun, good against cars", "On a post in the bed. Goes through car doors and thin walls, and reaches farthest.", -4f, .95f, "m2"), P("mk19", "Mk 19", "40 mm grenades, good against groups", "On a post in the bed. Aim above far targets: the grenades fall quickly.", -4f, .95f, "mk19"),
                    P("tow", "TOW", "Guided missile, good against tanks", "Keep the sight on the target until the missile hits. One shot, then a reload.", -5f, .94f, "tow"), P("ammo", "Ammunition", "Refills the squad", "While the buggy stands, your side takes ammunition from it, up to 6 m away.", -6f, .92f),
                    P("litter", "Two stretchers", "Heals the squad", "Stretchers and medicine. While the buggy stands, your side is healed beside it, up to 6 m away."), P("open", "Empty bed", "Lighter and faster", "Nothing in the bed.", 4f, 1.04f))
                .Add(KitSlot.Arm, P("m240b", "M240B", "Machine gun for the front passenger", "On a swing arm. It covers the front and the right side.", gun: "m240b"), P("none", "No weapon", "The passenger uses their own gun", "The arm comes off.", 1f))
                .Add(KitSlot.Canopy, P("none", "Open cage", "", "Only the steel tubes."), P("cloth", "Camouflage cloth", "Only changes the look", "Cloth laced to the cage. It stops nothing."), P("rack", "Roof rack, ammunition", "Refills the squad", "While the buggy stands, your side takes ammunition from it, up to 6 m away. Doesn’t fit with a gun in the bed.", -2f, .97f))
                .Add(KitSlot.Front, P("none", "Plain hood", "", "Nothing on the hood."), P("rack", "Hood rack, medicine", "Heals the squad", "While the buggy stands, your side is healed beside it, up to 6 m away.", -1f, .985f))
                .Add(KitSlot.Sides, P("none", "Nothing", "", "Nothing outside."), P("packs", "Packs outside", "Only changes the look", "The crew’s bags on the walls of the bed. They don’t fit beside seats or stretchers."))
                .Add(KitSlot.Back, P("none", "Nothing", "", "Nothing on the back."), P("spare", "Spare wheel", "First wheel back on in 8 s", "The first wheel you lose is back on after 8 seconds instead of 20. Needs a closed tailgate.", -1f, .99f))
                .Add(KitSlot.Lights, P("none", "None", "", "Only its own lamps."), P("bar", "Light bar", "Lights the way at night", "A wide beam ahead on dark maps. Enemies notice you sooner there."))
                .Add(KitSlot.Electronics, P("none", "None", "", "No electronics."), P("jammer", "Drone jammer", "Enemy drones stay away", "Enemy drones don’t attack anything within 40 m of the buggy.", -1f, .985f))
                .Add(KitSlot.Paint, Paints());
        }
    }

    internal sealed partial class VehicleBuild
    {
        // The MRZR: its tailgate is open for the seats and the stretchers, and a gun in the bed needs the space over the cage. What you just chose stays, the other goes.
        string FitMrzr(KitSlot s)
        {
            string note = ""; bool closed = this[KitSlot.Bed] != "seats" && this[KitSlot.Bed] != "litter", outside = this[KitSlot.Back] == "spare" || this[KitSlot.Sides] == "packs";
            if (!closed && outside)
            {
                if (s == KitSlot.Back || s == KitSlot.Sides) { note = (s == KitSlot.Back ? "The spare wheel needs a closed tailgate" : "The packs hang where people sit or lie") + (this[KitSlot.Bed] == "seats" ? ", so the four seats come out." : ", so the stretchers come out."); Put(KitSlot.Bed, "open"); }
                else { note = this[KitSlot.Back] == "spare" && this[KitSlot.Sides] == "packs" ? "The spare wheel and the packs come off." : this[KitSlot.Back] == "spare" ? "The spare wheel comes off, the tailgate is open now." : "The packs come off, they are in the way."; Put(KitSlot.Back, "none"); Put(KitSlot.Sides, "none"); }
            }
            if (Part(KitSlot.Bed).Gun != null && this[KitSlot.Canopy] == "rack") { if (s == KitSlot.Canopy) { Put(KitSlot.Bed, "open"); note = Join(note, "The gun in the bed comes off, the rack is in its way."); } else { Put(KitSlot.Canopy, "none"); note = Join(note, "The roof rack comes off, it is in the gun’s way."); } }
            return note;
        }
    }

    internal sealed partial class VehicleSpec
    {
        static VehicleZone[] MrzrZones()
        {
            return new[]
            {
                Zone(VehiclePart.Engine, -330, 300, 400, 752, -1480, -930), Zone(VehiclePart.Fuel, 95, 505, 372, 565, -65, 460), Zone(VehiclePart.Driver, -520, -80, 590, 1540, -150, 370), Zone(VehiclePart.Passenger1, 80, 520, 590, 1540, -150, 370),
                Zone(VehiclePart.Passenger2, -520, -80, 620, 1570, -830, -310), Zone(VehiclePart.Passenger3, 80, 520, 620, 1570, -830, -310), Zone(VehiclePart.Passenger4, -460, -10, 900, 1860, -1230, -770), Zone(VehiclePart.Passenger5, 10, 460, 900, 1860, -1230, -770),
                Zone(VehiclePart.Passenger6, -520, -60, 900, 1860, -1700, -1240), Zone(VehiclePart.Passenger7, 60, 520, 900, 1860, -1700, -1240),
                Zone(VehiclePart.Wheel0, -756, -526, 0, 660, 1029, 1689), Zone(VehiclePart.Wheel1, -756, -526, 0, 660, -1689, -1029), Zone(VehiclePart.Wheel2, 526, 756, 0, 660, 1029, 1689), Zone(VehiclePart.Wheel3, 526, 756, 0, 660, -1689, -1029),
            };
        }
        static VehicleBox[] MrzrBoxes()
        {
            VehicleOn h = VehicleOn.Hull; return new[]
            {
                new VehicleBox("floor", h, -.58f, .58f, .346f, .372f, -.85f, .83f, thin: 2), new VehicleBox("sill L", h, -.7f, -.58f, .35f, .58f, -.85f, .845f, thin: 2), new VehicleBox("sill R", h, .58f, .7f, .35f, .58f, -.85f, .845f, thin: 2),
                new VehicleBox("hood back", h, -.69f, .69f, 1.15f, 1.25f, .8f, 1.2f, thin: 2), new VehicleBox("hood front", h, -.58f, .58f, 1.06f, 1.16f, 1.2f, 1.7f, thin: 2), new VehicleBox("dashboard", h, -.64f, .64f, .96f, 1.2f, .69f, .8f, thin: 2),
                new VehicleBox("front side L", h, -.706f, -.66f, .69f, 1.15f, .74f, .92f, thin: 2), new VehicleBox("front side R", h, .66f, .706f, .69f, 1.15f, .74f, .92f, thin: 2), new VehicleBox("grille", h, -.48f, .48f, .72f, 1.06f, 1.69f, 1.75f, thin: 2), new VehicleBox("winch", h, -.25f, .25f, .5f, .72f, 1.56f, 1.8f, thin: 1),
                new VehicleBox("bed floor", h, -.622f, .622f, .776f, .8f, -1.692f, -.838f, thin: 2), new VehicleBox("bed side L", h, -.642f, -.622f, .715f, .905f, -1.692f, -.838f, thin: 2), new VehicleBox("bed side R", h, .622f, .642f, .715f, .905f, -1.692f, -.838f, thin: 2), new VehicleBox("bed back", h, -.622f, .622f, .715f, .8f, -1.706f, -1.68f, thin: 2),
                // the cage: what it stands on when it rolls over
                new VehicleBox("cage rail L", h, -.556f, -.5f, 1.8f, 1.855f, -.73f, .03f, thin: 1), new VehicleBox("cage rail R", h, .5f, .556f, 1.8f, 1.855f, -.73f, .03f, thin: 1), new VehicleBox("cage front", h, -.53f, .53f, 1.73f, 1.78f, .48f, .53f, thin: 1), new VehicleBox("cage rear", h, -.53f, .53f, 1.8f, 1.855f, -.73f, -.675f, thin: 1),
                new VehicleBox("engine box", h, -.3f, .27f, .42f, .69f, -1.45f, -.95f, true),
                new VehicleBox("wheel box0", h, -.756f, -.526f, .05f, .61f, 1.079f, 1.639f, true), new VehicleBox("wheel box1", h, -.756f, -.526f, .05f, .61f, -1.639f, -1.079f, true), new VehicleBox("wheel box2", h, .526f, .756f, .05f, .61f, 1.079f, 1.639f, true), new VehicleBox("wheel box3", h, .526f, .756f, .05f, .61f, -1.639f, -1.079f, true),
            };
        }
        public static readonly VehicleSpec Mrzr = new VehicleSpec
        {
            Id = "mrzr", Name = "MRZR-D4", Model = "mrzr", Car = true, Under = .734f, Health = 750f, FireHurts = 40f, Crew = 8, Extras = new[] { "bed_seats", "gunarm" },
            WheelX = .641f, WheelY = .33f, Axles = new[] { 1.359f, -1.359f }, WheelR = .33f, HubR = .105f, Panes = 0, Windows = new VehicleWindow[0], TopKmh = 96f, Steering = new P3(-.3f, 1.085f, .56f), SteerRim = .178f, SteerTilt = 38f,      // 60 mph: Claude's number, Polaris's sheet gives none
            Seats = new[] { new P3(-.3f, .59f, .055f), new P3(.3f, .59f, .055f), new P3(-.3f, .62f, -.63f), new P3(.3f, .62f, -.63f), new P3(-.125f, .915f, -1f), new P3(.125f, .915f, -1f), new P3(-.29f, .915f, -1.36f), new P3(.29f, .915f, -1.36f) }, SeatTurn = new[] { 0f, 0f, 0f, 0f, -90f, 90f, 180f, 180f },
            Floor = .372f, Floors = new[] { .372f, .372f, .372f, .372f, .606f, .606f, .8f, .8f },      // in the bed: a step before the rear wheel, the folded tailgate
            BedGuns = new[] { new BedGun { Gun = "m240b", Shield = null, Sits = true, At = new P3(.455f, 1.38f, .64f), Place = new P3(.3f, .59f, .055f), Left = 35f, Right = 80f, Up = 30f, Down = 12f, EyeUp = .05f } },
            Ring = new P3(0f, 1.4f, -1.09f), TurretY = 1.7f, Zones = MrzrZones(), Boxes = MrzrBoxes(), Wide = 1.511f, Long = 3.7f, Smoke = new P3(0f, .95f, -1.3f), AmmoFire = new P3(.3f, .6f, .2f),
        };

        static void MrzrWith(VehicleSpec s, VehicleBuild b, List<VehicleBox> boxes, List<string> near, List<string> far, List<string> top)
        {
            string bed = b[KitSlot.Bed], gun = b.Part(KitSlot.Bed).Gun;
            if (b[KitSlot.Arm] == "none") { s.BedGuns = new BedGun[0]; s.Swap["gunarm"] = ""; }
            if (bed != "seats")
            {
                s.Swap["bed_seats"] = ""; s.Seats = s.Seats.Take(4).ToArray(); s.SeatTurn = s.SeatTurn.Take(4).ToArray(); s.Floors = s.Floors.Take(4).ToArray(); s.Crew = gun != null ? 5 : 4; var men = s.Zones.Where(z => !IsMan(z.Part) || z.Part == VehiclePart.Driver || z.Part <= VehiclePart.Passenger3 && z.Part >= VehiclePart.Passenger1).ToList();
                near.Add(gun != null ? gun == "tow" ? "bed_post_tow" : "bed_post" : bed == "ammo" ? "bed_cargo" : "bed_" + bed); far.Add("far_walls"); boxes.Add(Steel("bed wall L", -.642f, -.622f, .905f, 1.318f, -1.692f, -.842f)); boxes.Add(Steel("bed wall R", .622f, .642f, .905f, 1.318f, -1.692f, -.842f));
                if (bed != "litter") boxes.Add(Steel("tailgate", -.622f, .622f, .806f, 1.318f, -1.706f, -1.686f)); else { s.Heals = true; s.Long = 4.4f; }
                if (bed == "ammo") { s.Refills = true; far.Add("far_cargo"); boxes.Add(Steel("load", -.59f, .59f, .81f, 1.26f, -1.64f, -.87f)); }
                if (gun != null)
                {
                    var m = MountSpec.All.First(x => x.Id == gun); s.RoofGunMount = gun; s.Aside = 110f; s.GunUp = 45f; s.GunDown = 12f; s.EyeUp = .2f; men.Add(Zone(VehiclePart.Gunner, -240, 240, 812, 2570, -1780, -1420, true));      // farther round he would stand among those before the bed
                    if (gun == "tow") { s.RoofGun = new P3(0f, 2.01f + m.Bore, -.84f); s.RoofGunner = new P3(m.Tube.SeatX, .812f, -.84f + m.Tube.SeatZ); s.Aside = 80f; top.Add("bedarm_tow"); } else { s.RoofGun = new P3(0f, 1.95f + m.Bore, -.84f); s.RoofGunner = new P3(0f, .812f, -1.6f); top.Add("bedarm"); }
                }
                s.Zones = men.ToArray();
            }
            string over = b[KitSlot.Canopy]; if (over == "cloth") near.Add("roof"); if (over == "rack") { near.Add("roofrack"); far.Add("far_roofrack"); s.Refills = true; boxes.Add(Steel("rack box", -.54f, .54f, 1.88f, 2.1f, -.74f, .33f)); }
            if (b[KitSlot.Front] == "rack") { near.Add("noserack"); s.Heals = true; } if (b[KitSlot.Sides] == "packs") near.Add("packs");
            if (b[KitSlot.Back] == "spare") { near.Add("spare_back"); s.FirstWheel = 8f; s.Long = 4f; boxes.Add(Steel("spare box", -.58f, .08f, .82f, 1.48f, -1.975f, -1.74f, 1)); }
            if (s.Beam) near.Add("lights"); if (s.Jams > 0f) near.Add("jammer");
        }
    }
}
