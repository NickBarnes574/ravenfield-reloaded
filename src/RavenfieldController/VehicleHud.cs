// Vehicle HUD (v0.56; minimal pass v0.67.1, boards Veh 1-3 approved by Nick 2026-12-09). Seated, the Reloaded HUD shows:
//  - the vehicle panel bottom left, in place of Health: name + seat dots, seat role, health % + bar
//  - the weapon panel bottom right only when the seat has a real weapon (SeatCaps; horns don't count)
//  - contextual / event-driven chips above it: countermeasures (B), gear and auto-hover on change, airbrake while on
//  - warnings top center (missile lock, locking on), always
//  - telemetry bottom center only with Vehicle HUD = Detailed: speed, altitude, climb/heading; ground = speed only
// The game's VehicleInfo element is hidden (Hud.Replaced), its screen-space helicopter/plane HUD numbers are
// faded out, and the reticle-side vehicle status (Reticles.DrawStatus) steps aside. Rules are in VehicleModel.cs.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Hud
    {
        const float VehicleH = 61f;           // icon, name, role + seat dots, health % + bar
        const float WarnW = 230f;
        const float FlightH = 36f;
        const float SeatBox = 11f;

        static GameObject vehiclePart, chipPart, chipLine, warnPanel, warnGlyph;
        static CanvasGroup vehicleGroup, chipGroup;
        static HudHousing flight;
        // The vehicle's systems, in the order they sit in the row.
        enum Chip { Countermeasures, Gear, Airbrake, Hover }
        static readonly HudCell[] chips = new HudCell[4]; static readonly GameObject[] chipLines = new GameObject[3];
        static GameObject cmGlyph; static int chipCount, shownChips = -1;
        static Text vehCaption, vehName, vehHealth, vehMore, warnLabel, warnHint;
        static Image vehIcon;
        static BepInEx.Configuration.ConfigEntry<VehicleHudDetail> vehicleDetail;
        static bool Detailed => vehicleDetail != null && vehicleDetail.Value == VehicleHudDetail.Detailed;
        static Image vehFill;
        static HudDamage vehDamage;
        static readonly Image[] seatBoxes = new Image[VehicleModel.MaxSeatsShown];
        static readonly Text[] flightLabels = new Text[3], flightValues = new Text[3];
        static readonly string[] fl = new string[3], fv = new string[3];
        // True while our vehicle panel is up (Reticles skips its own health/ammo then).
        public static bool VehicleHudShown => Enabled && root != null && root.activeSelf && facts.Seated;

        // ---------- facts ----------
        static void ReadSeated(HudFacts f, Actor a)
        {
            var seat = a.seat;
            var v = seat != null ? seat.vehicle : null;
            var vf = f.Veh;
            if (v == null) { f.SeatWeapon = false; return; }
            vf.Kind = KindOf(v);
            vf.Name = v.name ?? "";
            vf.Driver = seat.IsDriverSeat();
            vf.Armed = SeatCaps.Current.OffensiveCount > 0;
            vf.Health = v.health; vf.MaxHealth = v.maxHealth;
            vf.SeatCount = v.seats != null ? v.seats.Count : 0;
            vf.MySeat = -1;
            for (int i = 0; i < vf.SeatCount && i < VehicleModel.MaxSeatsShown; i++)
            {
                var s = v.seats[i];
                vf.Taken[i] = s != null && s.IsOccupied();
                if (s == seat) vf.MySeat = i;
            }
            var vel = v.Velocity();
            vf.Climb = vel.y;
            vf.Speed = vf.Kind == VehicleKind.Plane ? Mathf.Max(0f, v.LocalVelocity().z) : new Vector3(vel.x, 0f, vel.z).magnitude;
            var fwd = v.transform.forward;
            vf.Heading = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            vf.Countermeasures = SeatCaps.Current.Countermeasures;
            if (vf.Countermeasures)
            {
                vf.CmReady = v.CountermeasuresAreReady();
                vf.CmRatio = v.GetCountermeasureCooldownRatio();
                vf.CmCooldown = v.countermeasuresCooldown;
            }
            var heli = v as Helicopter;
            var plane = v as Airplane;
            vf.Altitude = heli != null ? heli.altitude : plane != null ? plane.altitude : 0f;
            vf.GearDown = plane != null && !plane.gearsRetracted;
            vf.Airbrake = plane != null && plane.airbrake;
            vf.AutoHover = heli != null && vf.Driver && LocalPlayer.controller != null && LocalPlayer.controller.helicopterAutoHoverEnabled;
            vf.Tracked = v.IsBeingTrackedByMissile();
            vf.Locking = !vf.Tracked && v.IsBeingLocked();

            // Weapon panel: the seat's real mounted weapon, else your own (passenger seats that allow it).
            // Horns are mounted "weapons" in the game; SeatCaps leaves them out (v0.67.0).
            var caps = SeatCaps.Current;
            Weapon w = null;
            if (caps.ActiveOffensive)
            {
                w = seat.activeWeapon;
                f.ActiveSlot = -1; slotNames = true;
                for (int i = 0; i < f.Slots.Length; i++) { f.Slots[i] = null; slotArt[i] = null; }
                if (caps.CanSelectWeapon)   // one gun: no strip
                {
                    int k = 0;
                    for (int i = 0; i < seat.weapons.Length && k < f.Slots.Length; i++)
                    {
                        var m = seat.weapons[i];
                        if (!SeatCaps.IsWeapon(m)) continue;
                        if (m == seat.activeWeapon) f.ActiveSlot = k;
                        f.Slots[k++] = m.displayName;
                    }
                }
            }
            else if (caps.PersonalWeapon)
            {
                w = a.activeWeapon.GetActiveSubWeapon();
                ReadSlots(f, a);
            }
            f.SeatWeapon = w != null;
            ReadWeapon(f, w);
        }

        static VehicleKind KindOf(Vehicle v)
        {
            if (v.isTurret) return VehicleKind.Turret;
            if (v is Helicopter) return VehicleKind.Helicopter;
            if (v is Airplane || v is Plane) return VehicleKind.Plane;
            if (v is Boat) return VehicleKind.Boat;
            if (v is Tank) return VehicleKind.Tank;
            if (v is Car || v is ArcadeCar) return VehicleKind.Car;
            return VehicleKind.Vehicle;   // modded or unusual vehicles: the generic panel only
        }

        // ---------- build ----------
        static void BuildVehicle(Transform t)
        {
            var vp = vehiclePart = Bottom("Vehicle", left.Face, VehicleH); vehicleGroup = Group(vp);
            vehIcon = PartIcon(vp.transform, null, 32f);
            vehName = PartText(vp.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, 7f);
            KitFitLabel.Attach(vehName);
            var row = Kit.Child("Role", vp.transform);
            Kit.Fill(row, new Vector2(0, 1), new Vector2(1, 1), new Vector2(HudCell.TextX, -51f), new Vector2(-100f, -29f));
            var sl = row.AddComponent<HorizontalLayoutGroup>(); sl.spacing = Tokens.Space.XS; sl.childAlignment = TextAnchor.MiddleLeft;
            sl.childControlWidth = sl.childControlHeight = true; sl.childForceExpandWidth = sl.childForceExpandHeight = false;
            vehCaption = Kit.Txt(Kit.Child("Text", row.transform), "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            Kit.Child("Gap", row.transform).AddComponent<LayoutElement>().preferredWidth = Tokens.Space.XS;
            for (int i = 0; i < seatBoxes.Length; i++)
            {
                var b = Kit.Child("Seat " + (i + 1), row.transform);
                var le = b.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = SeatBox;
                seatBoxes[i] = b.AddComponent<Image>(); seatBoxes[i].raycastTarget = false; seatBoxes[i].sprite = Kit.DotSprite();
                b.SetActive(false);
            }
            vehMore = Kit.Txt(Kit.Child("More", row.transform), "", TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            vehHealth = PartNumber(vp.transform);
            vehFill = Bar(vp.transform, new Vector2(HudCell.TextX, 4), new Vector2(-HudCell.Right, 4 + HudCell.BarH), Theme.TextPrimary);
            vehDamage = new HudDamage(vehFill, vehHealth);
            vp.SetActive(false);
            BuildOutline(t);

            // Flight readouts, bottom center.
            flight = Housing("RF Hud Flight", t, HousingKind.Strip, new Vector2(0.5f, 0), new Vector2(0, Inset), null);
            for (int i = 0; i < 3; i++)
            {
                flightLabels[i] = Kit.Label(flight.Face, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
                flightValues[i] = Kit.Label(flight.Face, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            }
            flight.Go.SetActive(false);

            // Systems row, over the weapon: countermeasures always, the others while they are news.
            chipPart = Kit.Child("Systems", right.Face); chipGroup = Group(chipPart);
            HudCell.At(chipPart, 0f, 0f, RightW, HudCell.H);
            chipLine = HudCell.Line1(chipPart.transform, 6f, HudCell.H, RightW - 12f, 1f);
            for (int i = 0; i < chipLines.Length; i++) chipLines[i] = HudCell.Line1(chipPart.transform, 0f, 6f, 1f, HudCell.H - 12f);
            string[] names = { "Flares", "Gear", "Airbrake", "Hover" }, icons = { "flame", "plane", "arrow-down", TacticalArt.Art("map-air-support") };
            for (int i = 0; i < chips.Length; i++)
            {
                var c = chips[i] = HudCell.Make(names[i], chipPart.transform, 24f, false);
                c.Name.text = names[i]; c.Icon.sprite = Icons.Get(icons[i]);
                if (i != (int)Chip.Countermeasures) c.Track.SetActive(false);
                c.Go.SetActive(false);
            }
            chips[(int)Chip.Airbrake].Line.text = "On";
            cmGlyph = GlyphSlot(chips[(int)Chip.Countermeasures].Go.transform, 26f);

            // Warning (always shown, both HUD modes): top center, below the score bar. Danger fill.
            warnPanel = Kit.Child("RF Hud Vehicle Warning", t);
            var wrt = (RectTransform)warnPanel.transform;
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 1f);
            wrt.anchoredPosition = new Vector2(0, -(Inset + BarH + Tokens.Space.XXL)); wrt.sizeDelta = new Vector2(WarnW, HudCell.H);
            Kit.Img(warnPanel, Theme.Danger, true);
            PartIcon(warnPanel.transform, Icons.Get("alert-triangle"), 24f).rectTransform.anchoredPosition -= new Vector2(0f, 2f);
            warnLabel = PartText(warnPanel.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, 2f);
            warnHint = PartText(warnPanel.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextPrimary, 21f);
            warnGlyph = GlyphSlot(warnPanel.transform, 26f);
            warnPanel.SetActive(false);
        }

        // The countermeasures button at the right end of a cell.
        static GameObject GlyphSlot(Transform parent, float size)
        {
            var go = Kit.Place(Kit.Child("Button", parent), new Vector2(1, 0), new Vector2(1, 1), new Vector2(-80f, 0f), new Vector2(-10f, 0f));
            var l = go.AddComponent<HorizontalLayoutGroup>(); l.childAlignment = TextAnchor.MiddleRight;
            l.childControlWidth = l.childControlHeight = true; l.childForceExpandWidth = l.childForceExpandHeight = false;
            PromptView.Make((RectTransform)go.transform, "B|" + (KeyFor(SteelInput.KeyBinds.Countermeasures) ?? "None"), null, size);
            return go;
        }

        // Shows the systems in m (bits of Chip), sharing the row.
        static void ShowChips(int m)
        {
            if (m == shownChips) return;
            shownChips = m; chipCount = 0;
            for (int i = 0; i < chips.Length; i++) if ((m & 1 << i) != 0) chipCount++;
            float w = RightW / Mathf.Max(2, chipCount); int k = 0;
            for (int i = 0; i < chips.Length; i++)
            {
                bool on = (m & 1 << i) != 0; var c = chips[i];
                c.Go.SetActive(on);
                if (!on) continue;
                HudCell.At(c.Go, k++ * w, 0f, w, HudCell.H);
                bool icon = chipCount < 3 && c.Icon.sprite != null;   // three share the row: words only
                c.Icon.gameObject.SetActive(icon);
                float x = icon ? HudCell.TextX : HudCell.Right;
                foreach (var t in new[] { c.Name, c.Line }) t.rectTransform.offsetMin = new Vector2(x, t.rectTransform.offsetMin.y);
                var tr = (RectTransform)c.Track.transform; tr.offsetMin = new Vector2(x, tr.offsetMin.y);
            }
            for (int i = 0; i < chipLines.Length; i++) { chipLines[i].SetActive(i + 1 < Mathf.Max(2, chipCount)); HudCell.At(chipLines[i], (i + 1) * w, 6f, 1f, HudCell.H - 12f); }
        }

        // ---------- refresh ----------
        static int shownVehHealth = -1, shownSeats = -1, shownMySeat = -2, shownSeatMask = -1;
        static string shownCaption, shownVehName, shownCm, shownVehWarn, shownHint;
        // Event-driven chips (v0.67.1): last value and when it changed; primed = first read after getting in (no event).
        static bool evPrimed, evGear, evHover; static float gearAt = -10000f, hoverAt = -10000f;
        static VehicleKind shownKind = (VehicleKind)(-1);
        static readonly string[] shownFlight = new string[3];
        static int shownCount = -1;

        static void SeatedMode(bool on)
        {
            vehiclePart.SetActive(on);
            flight.Go.SetActive(false);
            if (!on && warnPanel != null) warnPanel.SetActive(false);
            if (!on) RefreshOutline(false, false);
            ShowChips(0);
            shownKind = (VehicleKind)(-1); shownCaption = shownVehName = shownCm = shownVehWarn = null; evPrimed = false; gearAt = hoverAt = -10000f; shownVehHealth = shownSeats = shownSeatMask = -1; shownMySeat = -2;
            for (int i = 0; i < 3; i++) shownFlight[i] = null;
            shownCount = -1;
        }

        static void RefreshSeated(HudFacts f)
        {
            var v = f.Veh;
            string cap = VehicleModel.Caption(v);
            if (cap != shownCaption) { shownCaption = cap; vehCaption.text = cap; }
            if (!ReferenceEquals(v.Name, shownVehName))
            {
                shownVehName = v.Name; vehDamage.Reset(); KitFitLabel.SetText(vehName, v.Name);
                var ve = LocalPlayer.actor != null && LocalPlayer.actor.seat != null ? LocalPlayer.actor.seat.vehicle : null;
                vehIcon.sprite = ve != null ? Icons.Get(TacticalArt.Art(Markers.ArtOf(ve))) : null; vehIcon.enabled = vehIcon.sprite != null;
            }
            int hp = VehicleModel.HealthPercent(v);
            if (hp != shownVehHealth)
            {
                shownVehHealth = hp;
                bool low = VehicleModel.HealthLow(v);
                vehHealth.text = VehicleModel.HealthText(v);
                vehFill.color = low ? Theme.Danger : Theme.TextPrimary;
                vehFill.fillAmount = VehicleModel.HealthFraction(v);
            }
            vehDamage.Tick(vehFill.fillAmount, VehicleModel.HealthLow(v));   // also the number's color

            // Seat squares: you = TextPrimary solid, taken = TextSecondary solid, free = Thumbnail.
            int n = VehicleModel.SeatsShown(v), mask = 0;
            for (int i = 0; i < n; i++) if (v.Taken[i]) mask |= 1 << i;
            if (n != shownSeats || v.MySeat != shownMySeat || mask != shownSeatMask)
            {
                shownSeats = n; shownMySeat = v.MySeat; shownSeatMask = mask;
                for (int i = 0; i < seatBoxes.Length; i++)
                {
                    bool on = i < n && n > 1;   // one-seat vehicles: no squares
                    if (seatBoxes[i].gameObject.activeSelf != on) seatBoxes[i].gameObject.SetActive(on);
                    if (!on) continue;
                    bool free = i != v.MySeat && !v.Taken[i];
                    seatBoxes[i].sprite = Kit.DotSprite(free ? 2f : 0f);   // you = white dot, taken = grey dot, free = ring
                    seatBoxes[i].color = i == v.MySeat ? Theme.TextPrimary : v.Taken[i] ? Theme.TextSecondary : Theme.TextDisabled;
                }
                vehMore.text = VehicleModel.MoreSeats(v);
            }

            // Flight readouts.
            int count = VehicleModel.Readouts(v, fl, fv, Detailed);
            bool flightOn = count > 0 && !f.MapOpen && !VehicleSights.ShowsFlight;
            Active(flight.Go, flightOn);
            if (v.Kind != shownKind || count != shownCount)
            {
                shownKind = v.Kind; shownCount = count;
                float x = Tokens.Space.M;
                for (int i = 0; i < 3; i++)
                {
                    shownFlight[i] = null;
                    Active(flightLabels[i].gameObject, i < count); Active(flightValues[i].gameObject, i < count);
                    if (i >= count) continue;
                    // Each number has room for its widest value, so nothing moves while it counts.
                    flightLabels[i].text = fl[i]; float lw = flightLabels[i].preferredWidth;
                    flightValues[i].text = VehicleModel.Widest(fl[i]); float vw = flightValues[i].preferredWidth;
                    Kit.Fill(flightLabels[i].gameObject, Vector2.zero, new Vector2(0, 1), new Vector2(x, 0), new Vector2(x + lw, 0)); x += lw + Tokens.Space.S;
                    Kit.Fill(flightValues[i].gameObject, Vector2.zero, new Vector2(0, 1), new Vector2(x, 0), new Vector2(x + vw, 0)); x += vw + (i < count - 1 ? Tokens.Space.L : 0f);
                }
                flight.Size(x + Tokens.Space.M, FlightH);
            }
            for (int i = 0; i < count; i++) if (fv[i] != shownFlight[i]) { shownFlight[i] = fv[i]; flightValues[i].text = fv[i]; }

            if (f.SeatWeapon) RefreshWeapon(f);

            // Countermeasures: ready, or the seconds left with a bar that fills up.
            if (v.Countermeasures)
            {
                var c = chips[(int)Chip.Countermeasures];
                string cm = VehicleModel.CmState(v);
                if (cm != shownCm) { shownCm = cm; KitFitLabel.SetText(c.Name, VehicleModel.CmName(v)); KitFitLabel.SetText(c.Line, cm); c.Line.color = v.CmReady ? Theme.Success : Theme.TextSecondary; }
                c.Fill.fillAmount = VehicleModel.CmFraction(v);
                var bc = v.CmReady ? Theme.TextPrimary : Theme.TextSecondary;
                if (c.Fill.color != bc) c.Fill.color = bc;
            }
            // Event-driven: gear and auto-hover show for a moment when they change (gear also while low), airbrake while on.
            float now = Time.unscaledTime;
            if (!evPrimed) { evPrimed = true; evGear = v.GearDown; evHover = v.AutoHover; }
            if (v.GearDown != evGear) { evGear = v.GearDown; gearAt = now; }
            if (v.AutoHover != evHover) { evHover = v.AutoHover; hoverAt = now; }
            bool plane = v.Kind == VehicleKind.Plane, heli = v.Kind == VehicleKind.Helicopter;
            bool gearOn = plane && VehicleModel.EventShown(gearAt, now, VehicleModel.GearSticky(v));
            bool brakeOn = plane && v.Airbrake;
            bool hoverOn = heli && v.Driver && VehicleModel.EventShown(hoverAt, now, false);
            KitFitLabel.SetText(chips[(int)Chip.Gear].Line, VehicleModel.GearText(v));
            KitFitLabel.SetText(chips[(int)Chip.Hover].Line, VehicleModel.HoverText(v));
            ShowChips((v.Countermeasures ? 1 : 0) | (gearOn ? 2 : 0) | (brakeOn ? 4 : 0) | (hoverOn ? 8 : 0));

            // Warnings: always, both modes (not while the map covers the screen).
            ((RectTransform)warnPanel.transform).anchoredPosition = new Vector2(0, -(BelowCapture + Tokens.Space.S));   // under the top cluster + capture panel
            string warn = f.MapOpen ? null : VehicleModel.Warning(v);
            if (!ReferenceEquals(warn, shownVehWarn))
            {
                shownVehWarn = warn;
                warnPanel.SetActive(warn != null);
                if (warn != null) { warnLabel.text = warn; warnPanel.GetComponent<Image>().color = v.Tracked ? Theme.Danger : Theme.Warning; }
            }
            string hint = warn != null ? VehicleModel.WarningHint(v) : null;
            if (hint != shownHint)
            {
                shownHint = hint; warnHint.text = hint ?? "";
                Active(warnGlyph, hint != null && v.CmReady);
                warnLabel.rectTransform.anchoredPosition = new Vector2(warnLabel.rectTransform.anchoredPosition.x, hint != null ? -13f : -HudCell.H / 2f);
            }

            RefreshSquad(f);
            RefreshOutline(true, f.MapOpen);
        }

        // ---------- the game's own aircraft HUD numbers ----------
        static Vehicle cockpitFor;
        static readonly List<CanvasGroup> cockpitFaded = new List<CanvasGroup>();

        // Fades the helicopter / plane HUD numbers (HelicopterHud, PlaneHud) while our readouts show. Only
        // screen-space ones: a HUD drawn inside the cockpit model is part of the vehicle and stays.
        static void CockpitHud(bool hide)
        {
            var a = LocalPlayer.actor;
            var v = hide && a != null && a.seat != null ? a.seat.vehicle : null;
            if (v == cockpitFor) return;
            foreach (var cg in cockpitFaded) if (cg != null) cg.alpha = 1f;
            cockpitFaded.Clear();
            cockpitFor = v;
            if (v == null) return;
            foreach (var h in v.GetComponentsInChildren<HelicopterHud>(true)) Fade(h.gameObject);
            foreach (var h in v.GetComponentsInChildren<PlaneHud>(true)) Fade(h.gameObject);
        }

        static void Fade(GameObject go)
        {
            var cv = go.GetComponentInParent<Canvas>();
            if (cv != null && cv.renderMode == RenderMode.WorldSpace) return;
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cockpitFaded.Add(cg);
        }
    }
}
