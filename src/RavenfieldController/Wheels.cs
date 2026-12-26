// Builds the weapon / seat / squad wheels from the game's live state.
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Wheels
    {
        public static bool CanOpen()
        {
            var actor = LocalPlayer.actor;
            if (actor == null || actor.dead || LocalPlayer.controller == null) return false;
            if (LoadoutUi.IsOpen() || StrategyUi.IsOpen() || IngameMenuUi.IsOpen() || Options.IsOpen()) return false;
            if (ImInsertion.Riding) return false;     // IM-05a: no squad orders or support calls before the mission is live
            if (So05Drones.Piloting) return false;   // SO-05: LB/RB fly the drone
            if (Pda.Showing) return false;            // LB/RB open the PDA's own wheels
            if (SquadSwitch.Gliding) return false;   // on the way to another soldier
            return true;
        }

        static string Clean(string name) => string.IsNullOrEmpty(name) ? "" : name.Replace("(Clone)", "").Trim();

        static string WeaponName(Weapon w)
        {
            if (w == null) return "";
            if (!string.IsNullOrEmpty(w.displayName)) return w.displayName;
            return Clean(w.gameObject.name);
        }

        public static void BuildWeaponWheel(Wheel wheel, string button)
        {
            var actor = LocalPlayer.actor;
            var items = new List<WheelItem>();
            if (actor.IsSeated() && actor.seat.vehicle != null)
            {
                // UX-05c (D7): role labels (Driver/Pilot, Gunner N, Passenger N) and icons, driver first, then gunners,
                // then passengers; the vehicle's own seat names stay in the description for Workshop vehicles.
                var veh = actor.seat.vehicle;
                var seats = veh.seats;
                bool air = veh is Airplane || veh is Plane || veh is Helicopter;
                var roles = new WheelModel.SeatRole[seats.Count];
                for (int i = 0; i < seats.Count; i++) roles[i] = RoleOf(seats[i]);
                var labels = WheelModel.SeatLabels(roles, air);
                foreach (int i in WheelModel.SeatOrder(roles))
                {
                    int idx = i;
                    var seat = seats[i];
                    bool mine = seat == actor.seat;
                    var occ = seat.IsOccupied() ? seat.occupant : null;
                    string who = mine ? "you" : occ == null ? "free" : occ.aiControlled ? "AI  ·  swap" : "player";
                    string raw = Clean(seat.gameObject.name);
                    string detail = mine ? "You are here" : occ == null ? "Move to this seat" : occ.aiControlled ? "Swap with the AI" : "Taken by a player";
                    if (!string.IsNullOrEmpty(raw) && raw != labels[i]) detail += "  ·  " + raw;
                    items.Add(new WheelItem(labels[i], () => actor.SwitchSeat(idx, true), detail)
                        { Sub = who, Current = mine, Enabled = mine || occ == null || occ.aiControlled, Icon = WheelModel.SeatIcon(roles[i], air) });
                }
                wheel.Style(270f, 0.5f, false);    // board Wheel R3: seat wheel; UX-05c 0.85.1.1: thicker ring so role labels fit
                wheel.Open(WheelModel.WheelLabel(VehicleName(veh)).Length > 0 ? "Seats  ·  " + VehicleName(veh) : "Seats", items, button);
                return;
            }
            for (int i = 0; i < actor.weapons.Length; i++)
            {
                var w = actor.weapons[i];
                if (w == null) continue;
                int slot = i;
                bool equipped = w == actor.activeWeapon;
                bool grenade = i == ExtraSlots.GrenadeSlot, bino = i == ExtraSlots.BinocularSlot;
                string prefix = grenade ? "G " : bino ? "" : (i + 1) + " ";
                string detail = equipped ? "Equipped: switch fire mode" : grenade ? "Grenade slot" : bino ? "Binoculars slot" : "Slot " + (i + 1);
                int spare = w.HasInfiniteSpareAmmo() ? -1 : w.spareAmmo;
                Sprite art = null;
                try { art = w.weaponEntry != null ? WeaponPicker.SpriteOf(w.weaponEntry) : w.uiSprite; } catch { }
                items.Add(new WheelItem(prefix + WheelModel.WheelLabel(WeaponName(w)), () => actor.SwitchWeapon(slot), detail) { Sub = WheelModel.AmmoLine(w.ammo, spare), Current = equipped, Art = art });
            }
            // Always there and always last, so the weapons keep their places.
            if (Silencers.On)
            {
                var w = Silencers.InHand; bool on = Silencers.IsFitted(w); string no = Silencers.Blocked(w);
                items.Add(new WheelItem(on ? "Remove silencer" : "Silencer", Silencers.Toggle, w == null ? "Take a gun in hand first" : no != null ? WeaponName(w) + ": " + no : on ? "Loud again, full damage far away" : "Enemies won't hear you, less damage far away")
                    { Sub = no ?? WheelModel.WheelLabel(WeaponName(w)), Enabled = no == null, Icon = IconId.VolumeX });
            }
            wheel.Style(310f, 0.5f, true);     // Nick 2026-12-08: thicker ring so the ammo line fits; UX-05c: and the weapon art + 2-line names
            wheel.Open("Weapons", items, button);
        }

        // UX-05a gameplay tour: a seat wheel with N seats, for vehicles you aren't in. Labels say it is a fixture;
        // nothing runs (no Execute) and the wheel is closed, never confirmed, by the tour.
        public static void TourSeatFixture(Wheel wheel, int n)
        {
            if (wheel == null) return;
            var items = new List<WheelItem>();
            for (int i = 0; i < n; i++)
            {
                string label = i == 0 ? "Driver" : i == 1 ? "Gunner" : "Passenger " + (i - 1);
                bool mine = i == 0, ai = i == 1 || i == 3, human = i == 4;
                string who = mine ? "you" : human ? "player" : ai ? "AI  ·  swap" : "free";
                string detail = mine ? "You are here" : human ? "Taken by a player" : ai ? "Swap with the AI" : "Move to seat " + (i + 1);
                items.Add(new WheelItem(label, null, detail + "  (fixture, " + n + " seats)") { Sub = who, Current = mine, Enabled = !human });
            }
            wheel.Style(270f, 0.5f, false);
            wheel.Open("Seats (fixture " + n + ")", items, "DUp");
        }

        // Contextual orders (v0.57, T03): the first item follows what you aim at when the wheel opens. An enemy or
        // neutral flag = Capture (the game's SquadOrderAttack), your own flag = Defend (SquadOrderDefend), a vehicle
        // nobody else is in = Board (SquadOrderCommandeerVehicle), ground or water = Go here (the game's own aimed order).
        // A neutral marker shows the target while the wheel is open (Markers.Preview).
        public static void BuildSquadWheel(Wheel wheel, string button)
        {
            // Nick 16 Dec: Spec Ops call-ins (close air support, paratroopers) are marked with the binoculars: with them
            // up, LB opens the call-in wheel aimed where they look.
            if (ExtraSlots.BinocularsUp && (So02Rewards.AnyAimed || So05Drones.Any || FireSupport.Any)) { So02Rewards.BuildCallInWheel(wheel, button); SoldierPage(wheel, button); return; }
            var ctrl = LocalPlayer.controller;
            var actor = LocalPlayer.actor;
            var squad = ctrl.playerSquad;
            bool hasSquad = squad != null && squad.members.Count > 1;
            var items = new List<WheelItem>();

            Vector3 at; CapturePoint flag; Vehicle veh;
            var aim = AimTarget(actor, out at, out flag, out veh);
            string name = aim == SquadAim.Vehicle ? VehicleName(veh) : flag != null ? WheelModel.FlagName(Screens.LetterOf(flag), flag.shortName) : "";
            var go = new WheelItem(WheelModel.GoLabel(aim, name), () =>
            {
                switch (aim)
                {
                    case SquadAim.EnemyFlag: ctrl.SquadOrderAttack(flag); break;
                    case SquadAim.OwnFlag: ctrl.SquadOrderDefend(flag); break;
                    case SquadAim.Vehicle: ctrl.SquadOrderCommandeerVehicle(veh); break;
                    default:
                        // The point locked when the wheel opened (same ray as the game's IssueSquadRaycastOrder),
                        // so moving while picking never changes where the squad goes.
                        Call(ctrl, "PlayDirectAnimation"); ctrl.SquadOrderGoto(at); break;
                }
                Markers.PreviewOrdered();
                Toast.Show("Squad: " + WheelModel.GoLabel(aim, name));
            }, WheelModel.GoDetail(aim, name)) { Sub = hasSquad ? WheelModel.GoSub(aim) : "no squad", Enabled = WheelModel.GoEnabled(aim, hasSquad),
                Icon = TacticalArt.Art(aim == SquadAim.EnemyFlag ? TacticalArt.Capture : aim == SquadAim.OwnFlag ? TacticalArt.Defend : aim == SquadAim.Vehicle ? TacticalArt.Board : TacticalArt.Move) };   // Lucide Tactical 2.0 orders
            items.Add(go);
            Markers.Preview(aim == SquadAim.Vehicle ? Markers.VehicleCenter(veh) : flag != null ? flag.transform.position : at, WheelModel.GoLabel(aim, name), aim != SquadAim.Nothing);
            wheel.OnClose = Markers.ClearPreview;

            items.Add(new WheelItem("Follow me", () => { ctrl.SquadOrderRegroup(); Toast.Show("Squad: Follow me"); }, "Regroup on you") { Sub = hasSquad ? "regroup" : "no squad", Enabled = hasSquad, Icon = TacticalArt.Art(TacticalArt.Follow) });
            bool canRecruit = RecruitTarget(actor, ctrl) != null;
            items.Add(new WheelItem("Recruit", () =>
            {
                if ((bool)Call(ctrl, "CallToSquad")) Call(ctrl, "PlayCallAnimation");
            }, "Add the soldier you're aiming at") { Sub = canRecruit ? "the soldier you aim at" : "aim at a soldier", Enabled = canRecruit, Icon = TacticalArt.Art(TacticalArt.Recruit) });

            // UX-05c (D7): fixed slots. Hold fire and the vehicle order are always there (disabled with a reason when
            // they don't apply), so every item keeps its place on the ring.
            bool holding = squad != null && squad.engagementRule == Squad.EngagementRule.HoldFire;
            items.Add(new WheelItem(holding ? "Fire at will" : "Hold fire",
                () => { if (squad != null) squad.engagementRule = holding ? Squad.EngagementRule.FireAtWill : Squad.EngagementRule.HoldFire; },
                holding ? "Squad is holding fire" : "Squad stops shooting")
                { Sub = !hasSquad ? "no squad" : holding ? "squad holds fire" : "squad fires at will", Enabled = hasSquad, Icon = TacticalArt.Art(holding ? TacticalArt.Attack : TacticalArt.Hold) });

            if (actor.IsSeated() && actor.seat.vehicle != null)
            {
                var v = actor.seat.vehicle;
                items.Add(new WheelItem("Get in", () => ctrl.SquadOrderEnterVehicle(v), "Squad boards your vehicle") { Sub = hasSquad ? VehicleName(v) : "no squad", Enabled = hasSquad, Icon = TacticalArt.Art(TacticalArt.Board) });
            }
            else if (squad != null && squad.squadVehicle != null)
            {
                var v = squad.squadVehicle;
                items.Add(new WheelItem("Get out", () => ctrl.SquadOrderExitVehicle(v), "Squad leaves its vehicle") { Sub = VehicleName(v), Enabled = hasSquad, Icon = TacticalArt.Art(TacticalArt.Exit) });
            }
            else items.Add(new WheelItem("Get in", null, "Board a vehicle first, then order the squad in") { Sub = hasSquad ? "you're on foot" : "no squad", Enabled = false, Icon = TacticalArt.Art(TacticalArt.Board) });

            // SO-02b/c (Nick 16 Dec): Spec Ops side objective rewards, aimed with the point this wheel locked on open.
            So02Rewards.AddHint(items);   // call-ins moved to binoculars + LB (Nick 16 Dec): a disabled line says so
            SquadRoles.AddItems(items);  // kits to recover, repairs (Nick, 26 Dec)
            So03Drops.AddItems(items);   // SO-03: vehicle drops chosen in the Spec Ops match settings
            So05Drones.AddItems(items, false, Vector3.zero);   // SO-05: drones lift off over you (binoculars + LB flies them to a mark)

            // Nick 2026-12-08 (v0.58.2): View opens the tactical map, so the game's own big map lives here.
            if (Tactical.Enabled)
            {
                bool open = Plugin.Instance.GameMapOpen;
                items.Add(new WheelItem(open ? "Close full map" : "Full map", () => Plugin.Instance.ToggleGameMap(), open ? "Close the full map (View also closes it)" : "Full map, keep playing") { Icon = IconId.Map });
            }
            if (Pda.Offered)
            {
                string why = Pda.Why();
                items.Add(new WheelItem("PDA", () => Pda.TryOpen(), "Live view from above: orders, waypoints and support (View)") { Sub = why ?? "", Enabled = why == null, Icon = TacticalArt.Art("role-communications") });
            }
            items.Add(new WheelItem(Tactical.Enabled ? "Tactical map" : "Squad map", () => { if (Tactical.Enabled) Tactical.Request(); else StrategyUi.Show(); }, Tactical.Enabled ? (Pda.Offered ? "Objectives and squad orders" : "Objectives and squad orders (View)") : "Open the strategy map") { Icon = IconId.Compass });
            wheel.Style(290f, 0.52f, false);   // board Wheel R1; UX-05c 0.85.1.1: thicker ring so labels fit (Nick 14 Dec)
            wheel.Open(WheelModel.SquadTitle(squad != null ? squad.members.Count - 1 : 0), items, button);
            SoldierPage(wheel, button);
        }

        // Spec Ops: RB turns the squad (or call-in) wheel over to squad tactics, then to single soldiers, and back.
        static void SoldierPage(Wheel wheel, string button)
        {
            if (!wheel.IsOpen || !SquadTactics.Available) return;
            wheel.Page = () => BuildTacticsWheel(wheel, button, false);
            wheel.PageName = "Squad tactics";
        }

        // Aimed like the squad order. Without a button (keyboard key) there is no other page.
        public static void BuildTacticsWheel(Wheel wheel, string button, bool single)
        {
            Vector3 at; CapturePoint flag; Vehicle veh;
            var aim = AimTarget(LocalPlayer.actor, out at, out flag, out veh);
            var back = button.Length > 0 ? (System.Action)(() => BuildSquadWheel(wheel, button)) : null;
            if (single) SquadTactics.BuildSoldiers(wheel, button, 0, at, flag, aim != SquadAim.Nothing, back);
            else SquadTactics.BuildWheel(wheel, button, at, flag, aim != SquadAim.Nothing, back);
        }

        static WheelModel.SeatRole RoleOf(Seat seat)
        {
            if (seat == null) return WheelModel.SeatRole.Passenger;
            if (seat.IsDriverSeat()) return WheelModel.SeatRole.Driver;
            int active;
            foreach (var m in SeatCaps.Mounted(seat, out active)) if (SeatCapsModel.Offensive(m)) return WheelModel.SeatRole.Gunner;
            return WheelModel.SeatRole.Passenger;
        }

        static string VehicleName(Vehicle v)
        {
            if (v == null) return "";
            string n = Clean(v.gameObject.name);
            return n.Length > 18 ? n.Substring(0, 18) : n;
        }

        // Same aim ray as the game's own aimed squad order (IssueSquadRaycastOrder): camera forward, water counts.
        static SquadAim AimTarget(Actor me, out Vector3 at, out CapturePoint flag, out Vehicle veh)
        {
            at = Vector3.zero; flag = null; veh = null;
            var cam = GameManager.GetMainCamera();
            if (cam == null) return SquadAim.Nothing;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit water, ground;
            bool w = WaterLevel.Raycast(ray, out water);
            bool g = Physics.Raycast(ray, out ground, 999999f, 1);
            if (w && (!g || water.distance < ground.distance)) { ground = water; g = true; }

            // A vehicle under the crosshair (any layer) that nobody on the other team holds.
            RaycastHit hv;
            if (Physics.Raycast(ray, out hv, 400f, ~0, QueryTriggerInteraction.Ignore))
            {
                var v = hv.collider.GetComponentInParent<Vehicle>();
                bool mine = me.IsSeated() && me.seat.vehicle == v;
                if (v != null && !v.dead && !mine && (v.ownerTeam < 0 || v.ownerTeam == me.team) && HasFreeSeat(v)) { veh = v; at = hv.point; return SquadAim.Vehicle; }
            }
            if (!g) return SquadAim.Nothing;
            at = ground.point;

            var am = ActorManager.instance;
            if (am != null && am.spawnPoints != null)
                foreach (var sp in am.spawnPoints)
                {
                    var c = sp as CapturePoint;
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    var d = at - c.transform.position;
                    if (!WheelModel.OnFlag(d.x, d.z, c.captureRange)) continue;
                    flag = c;
                    return c.owner == me.team ? SquadAim.OwnFlag : SquadAim.EnemyFlag;
                }
            return SquadAim.Ground;
        }

        static bool HasFreeSeat(Vehicle v)
        {
            foreach (var s in v.seats) if (s != null && !s.IsOccupied()) return true;
            return false;
        }

        // The game's CallToSquad test without its side effect, to dim Recruit when nobody is aimed at.
        static Actor RecruitTarget(Actor me, FpsActorController ctrl)
        {
            var cam = GameManager.GetMainCamera();
            if (cam == null || ctrl.playerSquad == null) return null;
            float best = 60f; Actor found = null;
            foreach (var a in ActorManager.AliveActorsOnTeam(me.team))
            {
                if (a == me || ctrl.playerSquad.members.Contains(a.controller)) continue;
                var ai = a.controller as AiActorController;
                if (ai != null && !ai.modifier.canJoinPlayerSquad) continue;
                float t = SMath.LineVsPointClosestT(cam.transform.position, cam.transform.forward, a.CenterPosition());
                if (Vector3.Distance(cam.transform.position + cam.transform.forward * t, a.CenterPosition()) < 2f && t > 0.5f && t < best
                    && !Physics.Linecast(cam.transform.position, a.CenterPosition(), 1)) { best = t; found = a; }
            }
            return found;
        }

        static object Call(object target, string method) => AccessTools.Method(target.GetType(), method).Invoke(target, null);
    }
}
