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
        const float VehicleH = 100f;          // v0.67.1 board Veh 1: name + seat dots, role, health % + bar
        const float WarnW = 300f, WarnH = 44f;
        const float FlightW = 480f, FlightH = 76f;
        const float SeatBox = 14f;

        static GameObject vehiclePanel, flightPanel, vehicleChips, cmChip, gearChip, brakeChip, hoverChip, warnPanel;
        static Text vehCaption, vehName, vehHealth, vehMore, cmLabel, gearLabel, hoverLabel, warnLabel;
        static BepInEx.Configuration.ConfigEntry<VehicleHudDetail> vehicleDetail;
        static bool Detailed => vehicleDetail != null && vehicleDetail.Value == VehicleHudDetail.Detailed;
        static Image vehFill;
        static HudDamage vehDamage;
        static readonly Image[] seatBoxes = new Image[VehicleModel.MaxSeatsShown];
        static readonly Text[] flightLabels = new Text[3], flightValues = new Text[3];
        static readonly string[] fl = new string[3], fv = new string[3];
        static float layoutHealthScale = 1f, layoutWeaponScale = 1f;
        static bool seatedShown;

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
                f.ActiveSlot = -1;
                for (int i = 0; i < f.Slots.Length; i++) f.Slots[i] = null;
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
            float pad = Tokens.Metrics.CardPadding;
            var vp = vehiclePanel = Panel("RF Hud Vehicle", t, new Vector2(0, 0), new Vector2(Inset, Inset), new Vector2(PanelW, VehicleH));
            // Row 1: name (left) + seat dots (right). Row 2: seat role. Row 3: health % + bar.
            vehName = Kit.Label(vp.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -38), new Vector2(-170, -8));
            var seats = Kit.Child("Seats", vp.transform);
            Kit.Fill(seats, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-170, -36), new Vector2(-pad, -10));
            var sl = seats.AddComponent<HorizontalLayoutGroup>(); sl.spacing = Tokens.Space.XS; sl.childAlignment = TextAnchor.MiddleRight;
            sl.childControlWidth = sl.childControlHeight = true; sl.childForceExpandWidth = sl.childForceExpandHeight = false;
            for (int i = 0; i < seatBoxes.Length; i++)
            {
                var b = Kit.Child("Seat " + (i + 1), seats.transform);
                var le = b.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = SeatBox;
                seatBoxes[i] = b.AddComponent<Image>(); seatBoxes[i].raycastTarget = false; seatBoxes[i].sprite = Kit.DotSprite();
                b.SetActive(false);
            }
            vehMore = Kit.Txt(Kit.Child("More", seats.transform), "", TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight);
            vehCaption = Kit.Label(vp.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -60), new Vector2(-pad, -38));
            vehHealth = Kit.Label(vp.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0, 0), new Vector2(pad, pad - 4), new Vector2(pad + 84, pad + 30));
            vehFill = Bar(vp.transform, new Vector2(pad + 92, pad + 10), new Vector2(-pad, pad + 16), Theme.TextPrimary);
            vehDamage = new HudDamage(vehFill, vehHealth);
            vp.SetActive(false);

            // Flight readouts, bottom center (aircraft only).
            flightPanel = Panel("RF Hud Flight", t, new Vector2(0.5f, 0), new Vector2(0, Inset), new Vector2(FlightW, FlightH));
            var row = Kit.Child("Readouts", flightPanel.transform);
            Kit.Fill(row, Vector2.zero, Vector2.one, new Vector2(pad + 4, 0), new Vector2(-pad, 0));
            var rl = row.AddComponent<HorizontalLayoutGroup>(); rl.spacing = Tokens.Space.XL; rl.childAlignment = TextAnchor.MiddleLeft;
            rl.childControlWidth = rl.childControlHeight = true; rl.childForceExpandWidth = true; rl.childForceExpandHeight = false;
            for (int i = 0; i < 3; i++)
            {
                var col = Kit.Child("Readout " + (i + 1), row.transform);
                col.AddComponent<LayoutElement>().preferredHeight = FlightH - 16;
                flightLabels[i] = Kit.Label(col.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.55f), Vector2.one, Vector2.zero, Vector2.zero);
                flightValues[i] = Kit.Label(col.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.55f), Vector2.zero, Vector2.zero);
            }
            flightPanel.SetActive(false);

            // Vehicle chips, above the weapon panel (or at the bottom when the seat has no weapon).
            vehicleChips = Kit.Child("RF Hud Vehicle Chips", t);
            var crt = (RectTransform)vehicleChips.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1, 0);
            crt.anchoredPosition = new Vector2(-Inset, Inset + WeaponH + Tokens.Metrics.CardGap); crt.sizeDelta = new Vector2(PanelW * 1.5f, 44);
            var cl = vehicleChips.AddComponent<HorizontalLayoutGroup>(); cl.spacing = Tokens.Metrics.CardGap; cl.childAlignment = TextAnchor.LowerRight;
            cl.childControlWidth = cl.childControlHeight = true; cl.childForceExpandWidth = cl.childForceExpandHeight = false;
            Text unused;
            string cmKey = KeyFor(SteelInput.KeyBinds.Countermeasures);
            cmChip = Chip(vehicleChips.transform, "B|" + (cmKey ?? "None"), out cmLabel);
            cmLabel.supportRichText = true;
            gearChip = Chip(vehicleChips.transform, null, out gearLabel);
            brakeChip = Chip(vehicleChips.transform, null, out unused); unused.text = "AIRBRAKE";
            hoverChip = Chip(vehicleChips.transform, null, out hoverLabel);
            gearChip.SetActive(false); brakeChip.SetActive(false); hoverChip.SetActive(false);
            vehicleChips.SetActive(false);

            // Warning (always shown, both HUD modes): top center, below the score bar. Danger fill.
            warnPanel = Kit.Child("RF Hud Vehicle Warning", t);
            var wrt = (RectTransform)warnPanel.transform;
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 1f);
            wrt.anchoredPosition = new Vector2(0, -(Inset + BarH + Tokens.Space.XXL)); wrt.sizeDelta = new Vector2(WarnW, WarnH);
            Kit.Img(warnPanel, Theme.Danger, true);
            warnLabel = Kit.Label(warnPanel.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            warnPanel.SetActive(false);
        }

        // ---------- refresh ----------
        static int shownVehHealth = -1, shownSeats = -1, shownMySeat = -2, shownSeatMask = -1;
        static string shownCaption, shownVehName, shownCm, shownVehWarn;
        // Event-driven chips (v0.67.1): last value and when it changed; primed = first read after getting in (no event).
        static bool evPrimed, evGear, evHover; static float gearAt = -10000f, hoverAt = -10000f;
        static VehicleKind shownKind = (VehicleKind)(-1);
        static bool shownCmOn, shownGear, shownBrake, shownHover, shownSeatWeapon, shownChipsLow;
        static readonly string[] shownFlight = new string[3];
        static int shownCount = -1;

        static void SeatedMode(bool on)
        {
            seatedShown = on;
            vehiclePanel.SetActive(on);
            flightPanel.SetActive(false);
            vehicleChips.SetActive(on);
            if (!on && warnPanel != null) warnPanel.SetActive(false);
            shownKind = (VehicleKind)(-1); shownCaption = shownVehName = shownCm = shownVehWarn = null; evPrimed = false; gearAt = hoverAt = -10000f; shownVehHealth = shownSeats = shownSeatMask = -1; shownMySeat = -2;
            shownSeatWeapon = !on; shownChipsLow = false;
            for (int i = 0; i < 3; i++) shownFlight[i] = null;
            shownCount = -1;
            StackSquad();
        }

        // Squad panel sits on whatever is bottom left (health on foot, the taller vehicle panel seated).
        static void StackSquad()
        {
            if (squadPanel == null) return;
            float h = seatedShown ? VehicleH : HealthH;
            ((RectTransform)squadPanel.transform).anchoredPosition = new Vector2(Inset, Inset + h * layoutHealthScale + Tokens.Metrics.CardGap);
        }

        static void RefreshSeated(HudFacts f)
        {
            var v = f.Veh;
            string cap = VehicleModel.Caption(v);
            if (cap != shownCaption) { shownCaption = cap; vehCaption.text = cap; }
            if (!ReferenceEquals(v.Name, shownVehName)) { shownVehName = v.Name; vehDamage.Reset(); vehName.text = HudModel.Short(v.Name, 22); }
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
            bool flightOn = count > 0 && !f.MapOpen;
            if (flightPanel.activeSelf != flightOn) flightPanel.SetActive(flightOn);
            if (v.Kind != shownKind || count != shownCount) { shownKind = v.Kind; shownCount = count; for (int i = 0; i < 3; i++) { flightLabels[i].text = i < count ? fl[i] : ""; shownFlight[i] = null; } }
            for (int i = 0; i < count; i++) if (fv[i] != shownFlight[i]) { shownFlight[i] = fv[i]; flightValues[i].text = fv[i]; }

            // Weapon panel (the map slides over the right half: weapon and chips step aside).
            bool wOn = f.SeatWeapon && !f.MapOpen;
            if (weaponPanel.activeSelf != wOn) weaponPanel.SetActive(wOn);
            if (f.SeatWeapon) RefreshWeapon(f);
            if (vehicleChips.activeSelf != !f.MapOpen) vehicleChips.SetActive(!f.MapOpen);
            if (f.SeatWeapon != shownSeatWeapon)
            {
                shownSeatWeapon = f.SeatWeapon;
                ((RectTransform)vehicleChips.transform).anchoredPosition = new Vector2(-Inset, Inset + (f.SeatWeapon ? WeaponH * layoutWeaponScale + Tokens.Metrics.CardGap : 0f));
            }

            // Chips.
            if (v.Countermeasures != shownCmOn) { shownCmOn = v.Countermeasures; cmChip.SetActive(v.Countermeasures); shownCm = null; }
            if (v.Countermeasures)
            {
                string cm = VehicleModel.CmName(v) + "  " + Theme.Rich(v.CmReady ? Tokens.Colors.Success : Tokens.Colors.TextSecondary) + VehicleModel.CmState(v) + "</color>";
                if (cm != shownCm) { shownCm = cm; cmLabel.text = cm; }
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
            if (gearOn != shownGear) { shownGear = gearOn; gearChip.SetActive(gearOn); }
            if (gearOn) { string g = VehicleModel.GearText(v); if (gearLabel.text != g) gearLabel.text = g; }
            if (brakeOn != shownBrake) { shownBrake = brakeOn; brakeChip.SetActive(brakeOn); }
            if (hoverOn != shownHover) { shownHover = hoverOn; hoverChip.SetActive(hoverOn); }
            if (hoverOn) { string h = VehicleModel.HoverText(v); if (hoverLabel.text != h) hoverLabel.text = h; }

            // Warnings: always, both modes (not while the map covers the screen).
            ((RectTransform)warnPanel.transform).anchoredPosition = new Vector2(0, -(BelowCapture + Tokens.Space.S));   // under the top cluster + capture panel
            string warn = f.MapOpen ? null : VehicleModel.Warning(v);
            if (!ReferenceEquals(warn, shownVehWarn))
            {
                shownVehWarn = warn;
                warnPanel.SetActive(warn != null);
                if (warn != null) { warnLabel.text = warn; warnPanel.GetComponent<Image>().color = v.Tracked ? Theme.Danger : Theme.Warning; }
            }

            RefreshSquad(f);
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
