// Builds the weapon / seat / squad wheels from the game's live state.
using System.Collections.Generic;
using System.Linq;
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
            if (SkyView.Up) return false;             // LB/RB open the PDA's own wheels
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

        // The command wheel (Nick, 26 Dec): an icon and one word each, and sub-wheels for everything there is more of.
        // The places are fixed: in Spec Ops Go, Follow, Tactics, Soldiers, Support, Drones, Silencers, More; elsewhere
        // Go, Follow, Recruit, Fire, Board, Silencers, Map, Tactical. Unusable items stay, with a lock and the reason.
        // A new order goes into the list of its sub-wheel; the first ring stays at eight.
        // Go is contextual (v0.57, T03), by what you aim at when the wheel opens. An enemy or neutral flag = Capture (the
        // game's SquadOrderAttack), your own flag = Defend, a vehicle nobody else is in = Board, ground or water = Go
        // (the game's own aimed order). A neutral marker shows the target while the wheel is open (Markers.Preview).
        public static void BuildSquadWheel(Wheel wheel, string button)
        {
            // Nick 16 Dec: Spec Ops call-ins (close air support, paratroopers) are marked with the binoculars: with them
            // up, LB opens the call-in wheel aimed where they look.
            if (ExtraSlots.BinocularsUp && (So02Rewards.AnyAimed || So05Drones.Any || FireSupport.Any)) { So02Rewards.BuildCallInWheel(wheel, button); return; }
            ControlHints.Used(Hint.SquadWheel);
            var ctrl = LocalPlayer.controller;
            var actor = LocalPlayer.actor;
            var squad = ctrl.playerSquad;
            bool hasSquad = HasSquad;
            var items = new List<WheelItem>();

            Vector3 at; CapturePoint flag; Vehicle veh;
            var aim = AimTarget(actor, out at, out flag, out veh);
            string name = veh != null ? VehicleName(veh) : flag != null ? WheelModel.FlagName(Screens.LetterOf(flag), flag.shortName) : "";
            items.Add(new WheelItem(WheelModel.GoWord(aim), () =>
            {
                switch (aim)
                {
                    case SquadAim.EnemyFlag: ctrl.SquadOrderAttack(flag); break;
                    case SquadAim.OwnFlag: ctrl.SquadOrderDefend(flag); break;
                    case SquadAim.Vehicle: SquadVehicles.Order(veh); break;
                    case SquadAim.VehicleOut: SquadVehicles.GetOut(veh); break;
                    default:
                        // The point locked when the wheel opened (same ray as the game's IssueSquadRaycastOrder),
                        // so moving while picking never changes where the squad goes.
                        Call(ctrl, "PlayDirectAnimation"); ctrl.SquadOrderGoto(at); break;
                }
                Markers.PreviewOrdered();
                if (veh == null) Toast.Show("Squad: " + WheelModel.GoLabel(aim, name));     // vehicles say who gets in
            }, WheelModel.GoDetail(aim, name)) { Name = WheelModel.GoLabel(aim, name), Sub = hasSquad ? WheelModel.GoSub(aim) : "No squad", Enabled = WheelModel.GoEnabled(aim, hasSquad),
                Icon = TacticalArt.Art(aim == SquadAim.EnemyFlag ? TacticalArt.Capture : aim == SquadAim.OwnFlag ? TacticalArt.Defend : aim == SquadAim.Vehicle ? TacticalArt.Board : aim == SquadAim.VehicleOut ? TacticalArt.Exit : TacticalArt.Move) });   // Lucide Tactical 2.0 orders
            Markers.Preview(veh != null ? Markers.VehicleCenter(veh) : flag != null ? flag.transform.position : at, WheelModel.GoLabel(aim, name), aim != SquadAim.Nothing);
            wheel.OnClose = Markers.ClearPreview;
            items.Add(new WheelItem("Follow", () => { ctrl.SquadOrderRegroup(); Toast.Show("Squad: Follow me"); }, "The squad comes back to you") { Name = "Follow me", Sub = "No squad", Enabled = hasSquad, Icon = TacticalArt.Art(TacticalArt.Follow) });

            bool canRecruit = RecruitTarget(actor, ctrl) != null;
            var recruit = new WheelItem("Recruit", () =>
            {
                if ((bool)Call(ctrl, "CallToSquad")) Call(ctrl, "PlayCallAnimation");
            }, "Adds the soldier you aim at") { Sub = "Aim at a soldier", Enabled = canRecruit, Icon = TacticalArt.Art(TacticalArt.Recruit) };
            if (GameModeBase.activeGameMode is SpecOpsMode && !(CoopBridge.Present && CoopBridge.Active))   // the same places when nobody is left
            {
                AddTactics(wheel, items, at, flag, aim != SquadAim.Nothing);
                var support = Support();
                if (support.Count > 0) items.Add(WheelItem.Group("Support", TacticalArt.Art("map-fire-support"), "Strikes, the mortar, reinforcements and vehicle drops", WheelItem.Fold(support)));
                var drones = new List<WheelItem>();
                So05Drones.AddItems(drones, false, Vector3.zero);   // SO-05: drones lift off over you (binoculars + LB flies them to a mark)
                if (drones.Count > 0) items.Add(Drones(drones));
                items.Add(SquadVehicles.Item());                    // Nick, 27 Dec: in and out without aiming
                var more = new List<WheelItem>();
                Revive.AddItems(more);                              // send someone to a soldier who is down (Nick, 27 Dec)
                Demolition.AddItems(more);                          // send the C4 to a jammer or radar (Nick, 30 Dec)
                SquadRoles.AddItems(more);                          // roles to fill, repairs (Nick, 26 Dec)
                int now = more.Count(x => x.Enabled && !RolesScreen.Quiet(x));
                if (Silencers.On) more.Add(SilencerItem()); more.Add(recruit);
                AddMaps(more);
                items.Add(new WheelItem("More", null, now > 0 ? "Someone to revive, a role to fill, a repair, silencers, recruit, maps" : "Roles, silencers, recruit, maps")
                    { Icon = IconId.Ellipsis, Badge = now > 0 ? now.ToString() : "", Children = WheelItem.Fold(more) });
            }
            else
            {
                items.Add(recruit);
                items.Add(FireItem());
                items.Add(SquadVehicles.Item());
                if (Silencers.On) items.Add(SilencerItem());
                So03Drops.AddItems(items);                          // co-op Spec Ops: vehicle drops
                So05Drones.AddItems(items, false, Vector3.zero);
                AddMaps(items);
            }
            wheel.StyleIcons();
            wheel.Open(WheelModel.SquadTitle(squad != null ? squad.members.Count - 1 : 0), items, button);
        }

        static bool HasSquad { get { var s = LocalPlayer.controller.playerSquad; return s != null && s.members.Count > 1; } }

        // Hold fire / fire at will.
        internal static WheelItem FireItem()
        {
            var squad = LocalPlayer.controller.playerSquad;
            bool holding = squad != null && squad.engagementRule == Squad.EngagementRule.HoldFire;
            return new WheelItem(holding ? "Fire" : "Hold", () =>
            {
                squad.engagementRule = holding ? Squad.EngagementRule.FireAtWill : Squad.EngagementRule.HoldFire;
                Toast.Show(holding ? "Squad: fire at will" : "Squad: holding fire");
            }, holding ? "The squad is holding fire. Lets them shoot again" : "The squad stops shooting")
            { Name = holding ? "Fire at will" : "Hold fire", Sub = "No squad", Enabled = HasSquad, Icon = TacticalArt.Art(holding ? TacticalArt.Attack : TacticalArt.Hold) };
        }

        // Everything on the gun in your hands (Nick, 29 Dec: "Should we make a radial menu for those?"). Fixed places, on foot.
        public static void BuildGunWheel(Wheel wheel, string button)
        {
            var w = LocalPlayer.actor.activeWeapon; bool light = GunKit.HasTorch, laser = GunKit.HasLaser, second = FireMode.OnSecond;
            var items = new List<WheelItem>
            {
                new WheelItem("Light", GunKit.ToggleTorch, GunKit.TorchOn ? "On. Turn the flashlight on your gun off" : "Off. Turn the flashlight on your gun on") { Name = "Flashlight", Sub = "Not on this gun", Enabled = light, Current = light && GunKit.TorchOn, Icon = IconId.Flashlight },
                new WheelItem("Laser", GunKit.ToggleLaser, GunKit.LaserOn ? "On. Turn the laser off" : "Off. Turn the laser on") { Sub = "Not on this gun", Enabled = laser, Current = laser && GunKit.LaserOn, Icon = IconId.Crosshair },
                new WheelItem("Fire mode", FireMode.Mode, second ? "Back to the gun itself" : GunKit.BurstSize(w) > 0 ? "Single shots or " + GunKit.BurstSize(w) + " a pull" : "Semi-auto or full auto") { Sub = "Not a gun", Enabled = w != null && Silencers.IsGun(w), Icon = IconId.Flame },
                new WheelItem("Launcher", FireMode.SecondWeapon, second ? "In use. Back to the gun itself" : "Use the second weapon on this gun") { Name = FireMode.HasSecond ? w.alternativeWeapons[0].displayName : null, Sub = "Not on this gun", Enabled = FireMode.HasSecond, Current = second, Icon = IconId.Bomb },
            };
            if (Javelin.InHand) items[2] = new WheelItem("Attack", Javelin.Switch, Javelin.Top ? "From above. Switch to straight at the target" : "Straight at the target. Switch to from above") { Name = Javelin.Top ? "Top attack" : "Direct attack", Icon = IconId.Crosshair };
            var quiet = SilencerItem(); quiet.Enabled = Silencers.On; quiet.Sub = "Not in co-op"; items.Add(quiet);
            wheel.StyleIcons();
            wheel.Open("Gun", items, button);
            ControlHints.Used(Hint.GunWheel);
        }

        // Nick, 26 Dec: one switch for you and the whole squad, not one per gun.
        static WheelItem SilencerItem()
        {
            bool quiet = Silencers.AnyOn;
            return new WheelItem("Silencers", Silencers.Toggle, quiet ? "On. Take them off: loud again, full damage far away" : "Off. Put them on: enemies won't hear you, less damage far away") { Current = quiet, Icon = IconId.VolumeX };
        }

        static void AddMaps(List<WheelItem> items)
        {
            if (Pda.Offered)
            {
                string why = Pda.Why();
                items.Add(new WheelItem("PDA", () => Pda.TryOpen(), "Live view from above: orders, waypoints and support (D-pad right)") { Sub = why ?? "", Enabled = why == null, Icon = TacticalArt.Art("role-communications") });
                string no = Beacon.Why();
                items.Add(new WheelItem("Beacon", Beacon.Use, "The PDA and fire support only reach " + Beacon.Range.ToString("0") + " m around it (hold D-pad right)")
                    { Name = Beacon.Placed ? "Pick up the beacon" : "Set up the beacon here", Sub = no ?? "", Enabled = no == null, Icon = TacticalArt.Art(TacticalArt.Waypoint) });
            }
            // Nick 2026-12-08 (v0.58.2): View opens the tactical map, so the game's own big map lives here.
            if (Tactical.Enabled)
            {
                bool open = Plugin.Instance.GameMapOpen;
                items.Add(new WheelItem("Map", () => Plugin.Instance.ToggleGameMap(), open ? "Close the full map (View also closes it)" : "Full map, keep playing") { Name = open ? "Close full map" : "Full map", Current = open, Icon = IconId.Map });
                items.Add(new WheelItem("Tactical", () => Tactical.Request(), Pda.TakesOrders ? "Objectives, flags and where your squad is (View)" : "Objectives, flags and squad orders (View)") { Name = "Tactical map", Icon = IconId.Compass });
            }
            else items.Add(new WheelItem("Map", () => StrategyUi.Show(), "Open the strategy map") { Name = "Squad map", Icon = IconId.Compass });
        }

        // Strikes and reinforcements are marked with the binoculars (Nick 16 Dec), so here they only say how; vehicle
        // drops start with a smoke grenade.
        static List<WheelItem> Support()
        {
            var items = new List<WheelItem>();
            So02Rewards.AddItems(items, true, LocalPlayer.actor.Position(), "wheel");
            FireSupport.AddItems(items, true, LocalPlayer.actor.Position(), true);
            ByBinoculars(items);
            SquadMortar.AddItems(items);   // the mortarman's tube (Nick, 27 Dec)
            So03Drops.AddItems(items);   // SO-03: vehicle drops chosen in the Spec Ops match settings
            return items;
        }

        static void ByBinoculars(List<WheelItem> items)
        {
            foreach (var i in items)
            {
                if (i.IsGroup) { ByBinoculars(i.Children); continue; }
                i.Enabled = false; i.Execute = null; i.Sub = "Raise your binoculars and hold LB to mark the spot";
            }
        }

        internal static WheelItem Drones(List<WheelItem> drones) { return WheelItem.Group("Drones", IconId.Drone, "Pick a drone to launch, or fly the one that is up", drones); }

        // Tactics and single soldiers, aimed at the point the wheel locked on open.
        internal static void AddTactics(Wheel wheel, List<WheelItem> items, Vector3 at, SpawnPoint flag, bool ground)
        {
            string none = SquadTactics.Mates().Count > 0 ? null : "Nobody left";
            items.Add(new WheelItem("Tactics", null, "Overwatch, suppress, surround, split, retreat, fire orders") { Icon = TacticalArt.Art("role-squad-leader"), Sub = none ?? "", Enabled = none == null, Children = none == null ? SquadTactics.Tactics(at, flag, ground) : new List<WheelItem>() });
            items.Add(new WheelItem("Soldiers", null, "Send one soldier where you aim") { Icon = IconId.Users, Sub = none ?? "", Enabled = none == null, Children = none == null ? SquadTactics.Soldiers(at, ground) : new List<WheelItem>() });
            SquadTactics.Showing = true;
            wheel.OnClose = () => { SquadTactics.Showing = false; Markers.ClearPreview(); };
        }

        // Keyboard: straight to the single soldiers.
        public static void BuildSoldierWheel(Wheel wheel, string button)
        {
            Vector3 at; CapturePoint flag; Vehicle veh;
            bool ground = AimTarget(LocalPlayer.actor, out at, out flag, out veh) != SquadAim.Nothing;
            Markers.Preview(at, "Here", ground);
            SquadTactics.Showing = true;
            wheel.OnClose = () => { SquadTactics.Showing = false; Markers.ClearPreview(); };
            wheel.StyleIcons();
            wheel.Open("Soldiers", SquadTactics.Soldiers(at, ground), button);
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
            var own = OwnVehicles.SpecOf(v); if (own != null) return own.Name;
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
                if (v != null && !v.dead && !mine && (v.ownerTeam < 0 || v.ownerTeam == me.team) && (HasFreeSeat(v) || SquadVehicles.Riders(v) > 0)) { veh = v; at = hv.point; return SquadVehicles.AimMeansOut(v) ? SquadAim.VehicleOut : SquadAim.Vehicle; }
            }
            var close = SquadVehicles.Near(ray, g ? ground.distance : float.MaxValue);     // roughly at it is enough (Nick, 27 Dec: "finicky")
            if (close != null && (SquadVehicles.AimMeansOut(close) || HasFreeSeat(close))) { veh = close; at = close.transform.position; return SquadVehicles.AimMeansOut(close) ? SquadAim.VehicleOut : SquadAim.Vehicle; }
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
