// The small drawing of your own tank or car beside the vehicle panel: seen from above, front up, the turret turned as it is. Grey = fine, yellow = broken and can be
// mended (or a new man on his way), red = lost. Beside it the one line that says what holds you up. Only in vehicles with parts (OwnVehicles.cs).
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Hud
    {
        const float OutlineH = 88f, OutlineW = 60f, OutlineText = 150f, OutlineM = 10.5f;      // OutlineM: units for a metre, so that eight metres of tank fill the height
        static HudHousing outline; static RectTransform outlineTurret; static Text outlineLine; static Image oHull, oTrackL, oTrackR, oEngine, oTurret, oAmmo, oGun, oDriver, oGunner, oCommander, oLoader; static readonly Image[] oWheels = new Image[8], oSeats = new Image[12], oFuel = new Image[2]; static string shownOutline; static VehicleSpec drawn;

        static Image OutlinePart(Transform on, float x, float z, float w, float l, bool dot = false)
        {
            var go = Kit.Child("Part", on); var t = (RectTransform)go.transform; t.anchorMin = t.anchorMax = t.pivot = new Vector2(.5f, .5f); t.anchoredPosition = new Vector2(x, z) * OutlineM; t.sizeDelta = new Vector2(w, l) * OutlineM;
            var i = go.AddComponent<Image>(); i.raycastTarget = false; if (dot) i.sprite = Kit.DotSprite(); return i;
        }

        static void BuildOutline(Transform t)
        {
            outline = Housing("RF Hud Vehicle Parts", t, HousingKind.Strip, new Vector2(0, 0), new Vector2(Inset, Inset), null);
            var tank = Kit.Child("Tank", outline.Face); var rt = (RectTransform)tank.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, .5f); rt.pivot = new Vector2(.5f, .5f); rt.anchoredPosition = new Vector2(OutlineW / 2f, 0f); rt.sizeDelta = Vector2.zero;
            oTrackL = OutlinePart(tank.transform, -1.45f, 0f, .62f, 7.2f); oTrackR = OutlinePart(tank.transform, 1.45f, 0f, .62f, 7.2f); oHull = OutlinePart(tank.transform, 0f, 0f, 2.1f, 7.6f); oEngine = OutlinePart(tank.transform, 0f, -2.85f, 1.8f, 1.3f); oDriver = OutlinePart(tank.transform, 0f, 2.75f, .7f, .7f, true);
            for (int i = 0; i < oFuel.Length; i++) oFuel[i] = OutlinePart(tank.transform, 0f, 0f, .5f, .7f); for (int i = 0; i < oWheels.Length; i++) oWheels[i] = OutlinePart(tank.transform, 0f, 0f, .4f, .95f); for (int i = 0; i < oSeats.Length; i++) oSeats[i] = OutlinePart(tank.transform, 0f, 0f, .6f, .6f, true);      // cars only
            var turret = Kit.Child("Turret", tank.transform); outlineTurret = (RectTransform)turret.transform; outlineTurret.anchorMin = outlineTurret.anchorMax = outlineTurret.pivot = new Vector2(.5f, .5f); outlineTurret.sizeDelta = Vector2.zero; outlineTurret.anchoredPosition = new Vector2(0f, .25f * OutlineM);
            oGun = OutlinePart(turret.transform, 0f, 2.7f, .34f, 3.4f); oTurret = OutlinePart(turret.transform, 0f, -.1f, 2.5f, 2.5f); oAmmo = OutlinePart(turret.transform, 0f, -1.75f, 2.3f, .75f);
            oGunner = OutlinePart(turret.transform, .62f, .55f, .7f, .7f, true); oCommander = OutlinePart(turret.transform, .62f, -.5f, .7f, .7f, true); oLoader = OutlinePart(turret.transform, -.6f, -.1f, .7f, .7f, true);
            outlineLine = Kit.Label(outline.Face, "", TS.SmallStatus, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(OutlineW + Tokens.Space.S, 0f), new Vector2(-Tokens.Space.S, 0f));
            outline.Go.SetActive(false);
        }

        // The crew, engine and ammunition where this one has them.
        static void PlaceOutline(VehicleSpec s)
        {
            if (drawn == s) return; drawn = s; var whole = (RectTransform)outlineTurret.parent; bool heli = s.Heli != null; whole.localScale = Vector3.one * (heli ? HeliShare : s.Bike != null && !s.Bike.Leans ? 1.1f : s.Saddle ? SledShare : s.Jets ? JetShare : s.TwoPart ? TwoShare : 1f); whole.anchoredPosition = new Vector2(OutlineW / 2f, heli ? HeliBack * OutlineM * HeliShare : s.TwoPart ? -s.JointZ * OutlineM * TwoShare : 0f);
            oAmmo.transform.SetParent(outlineTurret, false); oAmmo.transform.SetSiblingIndex(2); Active(oGun.gameObject, true); ((RectTransform)oAmmo.transform).sizeDelta = new Vector2(2.3f, .75f) * OutlineM; if (heli) { ShapeHeli(s); return; } Shape(s); oGunner.transform.SetParent(s.Below ? outlineTurret.parent : outlineTurret, false); outlineTurret.anchoredPosition = new Vector2(s.Ring.X, s.Ring.Z) * OutlineM;
            var parts = new[] { VehiclePart.Driver, VehiclePart.Engine, VehiclePart.Gunner, VehiclePart.Commander, VehiclePart.Loader, VehiclePart.Ammo }; var on = new[] { oDriver, oEngine, oGunner, oCommander, oLoader, oAmmo };
            for (int i = 0; i < parts.Length; i++) { float x, z; if (s.Middle(parts[i], out x, out z)) ((RectTransform)on[i].transform).anchoredPosition = new Vector2(x, z) * OutlineM; Active(on[i].gameObject, s.Middle(parts[i], out x, out z)); }
        }

        // A helicopter: longer than any car, so drawn smaller. Cabin, boom, tail rotor, and its rotor's middle as the round in front of the engines.
        const float HeliShare = .5f, HeliBack = 2.9f;      // share of OutlineM; metres from the mast to the middle of the whole
        const float JetShare = .75f;      // ten metres of river boat
        const float TwoShare = .56f;      // the Vityaz: 13.6 metres, its joint in the middle
        const float SledShare = 1.8f;      // three metres of snowmobile, drawn larger
        static void ShapeHeli(VehicleSpec s)
        {
            var h = s.Heli; foreach (var i in oWheels) Active(i.gameObject, false); foreach (var i in oSeats) Active(i.gameObject, false); foreach (var i in new[] { oDriver, oGunner, oCommander, oLoader, oGun }) Active(i.gameObject, false); foreach (var i in new[] { oTrackL, oTrackR, oAmmo, oEngine }) Active(i.gameObject, true); Active(outlineTurret.gameObject, true); outlineTurret.anchoredPosition = new Vector2(h.Hub.X, h.Hub.Z) * OutlineM;
            At(oHull, 0f, .9f, s.Wide, 6.6f); At(oTrackL, 0f, (h.TailHub.Z - 2.4f) / 2f, .8f, -h.TailHub.Z - 2.4f); At(oTrackR, h.TailHub.X, h.TailHub.Z, .5f, h.TailR * 2f); At(oTurret, 0f, 0f, 1.3f, 1.3f);
            float x, z; foreach (var e in new[] { VehiclePart.Engine, VehiclePart.EngineR }) { var i = e == VehiclePart.Engine ? oEngine : oAmmo; bool on = s.Middle(e, out x, out z); if (i == oAmmo) i.transform.SetParent(oHull.transform.parent, false); Active(i.gameObject, on); if (on) At(i, x, Mathf.Min(z, -1.3f), .7f, 1.7f); }
            int n = 0; foreach (var f in s.Zones) if (f.Part == VehiclePart.Fuel && n < oFuel.Length) At(oFuel[n++], (f.X0 + f.X1) / 2f, (f.Z0 + f.Z1) / 2f - .9f, f.X1 - f.X0, f.Z1 - f.Z0); for (int i = 0; i < oFuel.Length; i++) Active(oFuel[i].gameObject, i < n);
            for (int i = 0; i < h.Crew.Length && i < oSeats.Length; i++) { Active(oSeats[i].gameObject, true); At(oSeats[i], h.Seats[i].X, h.Seats[i].Z, .75f, .75f); }
        }
        static void PaintHeli(OwnParts t, VehicleState s)
        {
            Paint(oTrackL, Mendable(s.TailRotor, Theme.TextDisabled)); Paint(oTrackR, Mendable(s.TailRotor, Theme.TextSecondary)); Paint(oTurret, Mendable(s.MainRotor, Theme.TextSecondary)); Paint(oAmmo, s.Fire ? Theme.Danger : Mendable(s.EngineR, Theme.TextSecondary)); foreach (var f in oFuel) Paint(f, s.Fire ? Theme.Danger : Theme.TextSecondary);
            for (int i = 0; i < s.Spec.Heli.Crew.Length && i < oSeats.Length; i++) Paint(oSeats[i], Taken(t.Car, i));
        }

        static void At(Image i, float x, float z, float w, float l) { var t = (RectTransform)i.transform; t.anchoredPosition = new Vector2(x, z) * OutlineM; t.sizeDelta = new Vector2(w, l) * OutlineM; }
        // A car: its wheels in place of the tracks, a seat for everybody, the tanks for its fuel, and a turret only as big as the gunner's place.
        static void Shape(VehicleSpec s)
        {
            bool car = s.Car, gun = s.Manned, riders = car || s.Carrier; Active(oTrackL.gameObject, !car); Active(oTrackR.gameObject, !car); Active(outlineTurret.gameObject, !car || gun); At(oHull, 0f, 0f, s.Bike != null ? .3f : car ? s.Wide - .5f : 2.1f, car ? s.Long : s.Carrier ? s.Long : 7.6f); At(oEngine, 0f, -2.85f, car || s.Carrier ? 1f : 1.8f, car ? 1f : 1.3f); At(oTurret, 0f, car ? 0f : -.1f, car ? .9f : 2.5f, car ? .9f : 2.5f); At(oGun, 0f, car ? 1f : 2.7f, car ? .2f : .34f, car ? 1.2f : 3.4f);
            for (int i = 0; i < oWheels.Length; i++) { bool on = car && i < s.WheelCount; Active(oWheels[i].gameObject, on); if (on) { var p = s.WheelAt(i); At(oWheels[i], p.X, p.Z, s.Boat ? s.ChamberSize[i].X : s.Bike != null ? .16f : s.Tracked ? s.TrackW : .4f, s.Boat ? s.ChamberSize[i].Z : s.Tracked ? s.TrackLong : s.WheelR * 2f); } } if (s.Jets) At(oHull, 0f, .4f, 2.5f, 9f); else if (s.Boat) At(oHull, 0f, -.3f, 1.5f, 5.5f);      // a boat: its collar all around
            for (int i = 0; i < oSeats.Length; i++) { bool on = riders && i + 1 < s.Seats.Length; Active(oSeats[i].gameObject, on); if (on) At(oSeats[i], s.Seats[i + 1].X, s.Seats[i + 1].Z, .6f, .6f); }
            if (s.Carrier)      // as wide as its own tracks and turret, so that a small one hides nobody
            {
                float w = .9f; foreach (var b in s.Boxes) if (b.On == VehicleOn.Turret && !b.Pass) w = Mathf.Max(w, b.X1 - b.X0); w = Mathf.Min(w, 1.8f); float tip = s.MuzzleZ - s.Ring.Z, from = w / 2f - .1f, mid = (s.SprocketZ + s.IdlerZ) / 2f, l = Mathf.Abs(s.SprocketZ - s.IdlerZ) + s.IdlerR * 2f;
                At(oTurret, 0f, 0f, w, w); At(oGun, 0f, s.MainGun != null ? (tip + from) / 2f : 0f, .28f, s.MainGun != null ? tip - from : .28f);
                At(oHull, 0f, 0f, Mathf.Min(2.1f, s.TrackIn * 2f), s.Long); At(oTrackL, -s.TrackX, mid, s.TrackW + .1f, l); At(oTrackR, s.TrackX, mid, s.TrackW + .1f, l);
            }
            else { At(oTrackL, -1.45f, 0f, .62f, 7.2f); At(oTrackR, 1.45f, 0f, .62f, 7.2f); }
            if (s.TwoPart) { float back = s.Long - s.WholeLong; Active(oTrackR.gameObject, true); At(oTrackR, 0f, s.JointZ * 2f - .2f, s.Wide - .5f, -back - .95f); }      // its rear part, drawn straight behind the front one
            if (s.Sled) foreach (var z in s.Zones) if (z.Part == VehiclePart.TrackL) { Active(oTrackL.gameObject, true); At(oTrackL, 0f, (z.Z0 + z.Z1) / 2f, z.X1 - z.X0, z.Z1 - z.Z0); At(oHull, 0f, z.Z1 + .35f, .8f, .9f); foreach (var i in oSeats) ((RectTransform)i.transform).sizeDelta = Vector2.one * .36f * OutlineM; }      // the hood in front, the track behind it under the two
            ((RectTransform)oDriver.transform).sizeDelta = Vector2.one * (s.Saddle ? .36f : .7f) * OutlineM;
            int n = 0; if (riders) foreach (var z in s.Zones) if (z.Part == VehiclePart.Fuel && n < oFuel.Length) At(oFuel[n++], (z.X0 + z.X1) / 2f, (z.Z0 + z.Z1) / 2f, z.X1 - z.X0, z.Z1 - z.Z0); for (int i = 0; i < oFuel.Length; i++) Active(oFuel[i].gameObject, i < n);
        }
        // Everybody who is in it; the places nobody sits in are not drawn darker.
        static Color Taken(Vehicle v, int seat) { return seat >= 0 && seat < v.seats.Count && v.seats[seat].IsOccupied() ? Theme.Background : Theme.TextSecondary; }
        static void PaintCar(OwnParts t, VehicleState s)
        {
            var v = t.Car; var c = s.Spec; for (int i = 0; i < s.Wheel.Length && i < oWheels.Length; i++) Paint(oWheels[i], Mendable(s.Wheel[i], Theme.TextSecondary)); foreach (var f in oFuel) Paint(f, s.Fire ? Theme.Danger : Theme.TextSecondary);
            Paint(oDriver, Taken(v, 0)); Paint(oGunner, Taken(v, c.SeatOf(VehiclePart.Gunner))); for (int i = 0; i + 1 < c.Seats.Length && i < oSeats.Length; i++) Paint(oSeats[i], Taken(v, c.SeatOf(VehiclePart.Passenger1 + i)));
        }

        static void Paint(Image i, Color c) { if (i.color != c) i.color = c; }
        static Color Mendable(bool broken, Color fine) { return broken ? Theme.Warning : fine; }

        static void RefreshOutline(bool seated, bool mapOpen)
        {
            if (outline == null) return; var t = seated && !mapOpen && Shown(HudElement.Health) && !So05Drones.Piloting ? OwnParts.Yours : null; var s = t != null ? t.State : null; Active(outline.Go, s != null); if (s == null) { shownOutline = null; return; }
            Size(outline, HudElement.Health); outline.Rt.anchoredPosition = new Vector2(Inset + left.OuterWidth * left.Rt.localScale.x + Tokens.Space.S, Inset); float now = Time.time;
            string line = t.Line; if (line != shownOutline) { shownOutline = line; outlineLine.text = line; outline.Size(line == "" ? OutlineW : OutlineW + OutlineText, OutlineH); }
            PlaceOutline(s.Spec);
            if (s.Spec.Heli != null) { Paint(oHull, Theme.TextDisabled); Paint(oEngine, s.Fire ? Theme.Danger : Mendable(s.Engine, Theme.TextSecondary)); PaintHeli(t, s); return; }
            Paint(oHull, Theme.TextDisabled); Paint(oTurret, Theme.TextSecondary); Paint(oTrackL, Mendable(s.TrackL, Theme.TextSecondary)); Paint(oTrackR, s.Spec.TwoPart ? Theme.TextDisabled : Mendable(s.TrackR, Theme.TextSecondary));
            Paint(oEngine, s.Fire ? Theme.Danger : Mendable(s.Engine, Theme.TextSecondary)); Paint(oGun, Mendable(s.Gun, Theme.TextSecondary)); Paint(oAmmo, s.Ammo ? Theme.Danger : Theme.TextDisabled);
            if (s.Spec.Car) PaintCar(t, s); else {
            if (s.Spec.Carrier) { foreach (var f in oFuel) Paint(f, s.Fire ? Theme.Danger : Theme.TextSecondary); for (int i = 0; i + 1 < s.Spec.Seats.Length && i < oSeats.Length; i++) Paint(oSeats[i], Taken(t.Car, s.Spec.SeatOf(VehiclePart.Passenger1 + i))); }
            Paint(oDriver, s.Men < 1 ? Theme.Danger : Mendable(now < s.DriverAt, Theme.Background)); Paint(oGunner, s.Men < 2 ? Theme.Danger : Mendable(now < s.GunnerAt, Theme.Background)); Paint(oCommander, s.Men < 3 ? Theme.Danger : Theme.Background); Paint(oLoader, s.Men < 4 ? Theme.Danger : Theme.Background); }
            var turn = Quaternion.Euler(0f, 0f, -t.TurretYaw); if (outlineTurret.localRotation != turn) outlineTurret.localRotation = turn;
        }
    }
}
