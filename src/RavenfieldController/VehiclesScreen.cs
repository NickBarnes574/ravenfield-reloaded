// The Vehicles window (Nick, 27 Dec 05:32 UTC: "an actual window where you can more easily work with vehicles and squad members
// rather than trying to do it all through radials"). Opened from the Vehicles entry of the squad wheel.
//   left  = the vehicles around you, the chosen one marked, who is in it below,
//   right = your squad: choosing a soldier sends them into the chosen vehicle, or calls them out of it.
// D-pad up/down moves in a column, left/right changes column, LB/RB takes another vehicle from either column, X = everybody
// in, Y = everybody out. Nothing closes the window but B, View, death or the end of the match, so several soldiers go in a row.
// The battle goes on behind it, as with the tactical map. Who may go where is decided in SquadVehicles; words in its model.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using M = RavenfieldController.SquadVehiclesModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class VehiclesScreen : KitScreen
    {
        public static readonly VehiclesScreen Instance = new VehiclesScreen();
        protected override bool Modal => true;      // the battlefield stays visible around it

        List<Vehicle> vehicles = new List<Vehicle>();
        List<Actor> mates = new List<Actor>();
        Vehicle chosen;
        float readAt;
        int mate;                                   // the squad row to come back to

        KitList vehicleList, squadList;
        Text squadCaption, inside, coming;
        GameObject noVehicles, noSquad;
        Button allIn, allOut;

        // A dialog of its own size, no token for it: fits 16:10, the narrowest canvas (1728 wide), with room for seven soldiers.
        const float PanelW = 1480f, PanelH = 800f, Top = 132f, DetailH = 128f, ButtonH = 56f;

        // ---------- open / close ----------
        public static void Request()
        {
            if (Instance.IsOpen || !SquadVehicles.WindowAllowed || StrategyUi.instance == null || LoadoutUi.IsOpen() || GameManager.gameOver) return;
            try { Tactical.TakeCursor(); Instance.Open(); ControlHints.Used(Hint.Vehicles); GameplayTrace.Note("vehicles", "open"); }
            catch (Exception e) { Plugin.Log.LogWarning("[Vehicles] window: " + e); if (Instance.IsOpen) Instance.Close(); else Tactical.GiveCursorBack(); }
        }

        // The game's own keys (Use, Fire...) do nothing while it is open: F and the mouse belong to the window.
        internal static bool Swallows(SteelInput.KeyBinds k) { return Instance.IsOpen && k != SteelInput.KeyBinds.TogglePauseMenu; }

        public override void OnShown()
        {
            if (Plugin.Instance.GameMapOpen) Plugin.Instance.ToggleGameMap();
            vehicles.Clear(); chosen = null; mate = 0;
            Read();
            chosen = SquadVehicles.First(vehicles);
            Read();
            vehicleList.Focus(Mathf.Max(0, vehicles.IndexOf(chosen)));
        }

        public override void OnHidden() { vehicles.Clear(); mates.Clear(); chosen = null; Tactical.GiveCursorBack(); }

        // ---------- layout ----------
        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(PanelW, PanelH);
            Kit.Round(Kit.Img(p, Theme.Surface, true), Kit.Radius.Modal);
            float pad = Tokens.Space.XXL;
            Kit.Label(p.transform, "VEHICLES", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -72), new Vector2(-pad, -28));

            var left = Column(p.transform, "Vehicles", 0f, 0.5f, pad, -Tokens.Metrics.ColumnGap / 2f);
            Caption(left).text = "NEARBY";
            vehicleList = new KitList(left, "Vehicle Rows", Tokens.Metrics.CardGap, r => TacticalScreen.MakeRow(r, Tokens.Metrics.IconSize, go => ChooseVehicle(vehicleList.IndexOf(go))), BindVehicle);
            Kit.Fill(vehicleList.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, DetailH + Tokens.Space.M), new Vector2(0, -40));
            var d = Kit.Child("Details", left);
            Kit.Fill(d, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, DetailH));
            Kit.Round(Kit.Img(d, Theme.Background, true), Kit.Radius.Panel);
            inside = Line(d.transform, -DetailH / 2f, -Tokens.Metrics.CardPadding / 2f); coming = Line(d.transform, -DetailH + Tokens.Metrics.CardPadding / 2f, -DetailH / 2f);
            noVehicles = Empty(left, "No vehicle nearby", "Nothing your squad can use within " + M.ListRange.ToString("0") + " m.");

            var right = Column(p.transform, "Squad", 0.5f, 1f, Tokens.Metrics.ColumnGap / 2f, -pad);
            squadCaption = Caption(right);
            squadList = new KitList(right, "Squad Rows", Tokens.Metrics.CardGap, r => TacticalScreen.MakeRow(r, Tokens.Metrics.IconSize, go => ChooseMate(squadList.IndexOf(go))), BindMate);
            Kit.Fill(squadList.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, ButtonH + Tokens.Space.M), new Vector2(0, -40));
            noSquad = Empty(right, "No squad", "Nobody is with you right now.");
            allIn = Action(right, "Everybody in", TacticalArt.Board, 0f, 0.5f, AllIn);
            allOut = Action(right, "Everybody out", TacticalArt.Exit, 0.5f, 1f, AllOut);
        }

        static RectTransform Column(Transform p, string name, float from, float to, float l, float r)
        {
            var go = Kit.Child(name, p);
            Kit.Fill(go, new Vector2(from, 0), new Vector2(to, 1), new Vector2(l, Tokens.Space.XXL), new Vector2(r, -Top + 40f));
            return (RectTransform)go.transform;
        }
        static Text Caption(Transform p) { return Kit.Label(p, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -32), Vector2.zero); }
        static Text Line(Transform p, float bottom, float top)
        {
            float x = Tokens.Metrics.CardPadding;
            var t = Kit.Label(p, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, bottom), new Vector2(-x, top));
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }
        static GameObject Empty(Transform p, string title, string why)
        {
            var go = KitControls.EmptyState(p, EmptyKind.Empty, title, why);
            Kit.Fill(go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -240), new Vector2(0, -40));
            go.SetActive(false);
            return go;
        }
        static Button Action(Transform p, string label, string art, float from, float to, Action act)
        {
            var b = Kit.Button(p, label, Kit.Style.Secondary, act, 220f, TacticalArt.Art(art), true);
            float half = Tokens.Metrics.CardGap / 2f;
            Kit.Fill(b.gameObject, new Vector2(from, 0), new Vector2(to, 0), new Vector2(from > 0f ? half : 0f, 0), new Vector2(to < 1f ? -half : 0f, ButtonH));
            b.gameObject.AddComponent<NoNavStop>();      // X and Y on the pad; the mouse clicks them
            return b;
        }

        // ---------- data ----------
        void Read()
        {
            readAt = Time.unscaledTime + 0.25f;
            int was = vehicles.IndexOf(chosen);
            bool onVehicles = vehicleList.IndexOf(MenuNav.CurrentFocus) >= 0, onSquad = squadList.IndexOf(MenuNav.CurrentFocus) >= 0;
            var focused = mate >= 0 && mate < mates.Count ? mates[mate] : null;
            vehicles = M.Steady(vehicles, SquadVehicles.Nearby());
            mates = M.Steady(mates, SquadTactics.Mates());
            if (!vehicles.Contains(chosen)) chosen = vehicles.Count == 0 ? null : vehicles[Mathf.Clamp(was, 0, vehicles.Count - 1)];
            int now = mates.IndexOf(focused);
            bool moved = now != mate && focused != null;
            mate = Mathf.Clamp(now >= 0 ? now : mate, 0, Mathf.Max(0, mates.Count - 1));
            vehicleList.SetCount(vehicles.Count); squadList.SetCount(mates.Count);
            // A vehicle or a soldier dropped out: the ring stays with the one it was on.
            if (onVehicles && UiInput.UsingPad && vehicles.IndexOf(chosen) != vehicleList.IndexOf(MenuNav.CurrentFocus)) { if (chosen != null) vehicleList.Focus(vehicles.IndexOf(chosen)); else squadList.Focus(mate); }
            else if (onSquad && moved && UiInput.UsingPad) { if (mates.Count > 0) squadList.Focus(mate); else vehicleList.Focus(vehicles.IndexOf(chosen)); }
            Show(noVehicles, vehicles.Count == 0); Show(noSquad, mates.Count == 0);

            squadCaption.text = "SQUAD" + (chosen != null ? "  ·  INTO " + (SquadVehicles.Yours(chosen) ? "YOUR " : "THE ") + Tactical.VehicleName(chosen).ToUpperInvariant() : "");
            string white = Theme.Rich(Tokens.Colors.TextPrimary);
            inside.text = chosen == null ? "" : "In it  " + white + M.Names(chosen.seats.Where(s => s != null && s.IsOccupied()).Select(s => s.occupant == LocalPlayer.actor ? "You" : s.occupant.name).ToList()) + "</color>";
            coming.text = chosen == null ? "" : "On the way  " + white + M.Names(mates.Where(a => SquadVehicles.Where(a, chosen) == MateAt.Coming).Select(a => a.name).ToList()) + "</color>";
            Kit.SetEnabled(allIn, WhyNotAllIn() == null, Kit.Style.Secondary);
            Kit.SetEnabled(allOut, AnyInside(), Kit.Style.Secondary);
        }
        static void Show(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

        bool AnyInside() { return mates.Any(a => a != null && SquadVehicles.Riding(a)); }
        string WhyNotAllIn()
        {
            if (chosen == null) return "No vehicle nearby";
            if (mates.Count == 0) return "Nobody is with you";
            if (mates.All(a => M.Here(SquadVehicles.Where(a, chosen)))) return "They are all in it";
            return SquadVehicles.Free(chosen) == 0 ? "It is full" : null;
        }

        // ---------- rows ----------
        void BindVehicle(GameObject go, int i)
        {
            var v = vehicles[i];
            bool yours = SquadVehicles.Yours(v);
            var to = v.transform.position - LocalPlayer.actor.Position(); to.y = 0f;
            var cam = LocalPlayer.controller.GetActiveCamera();
            var look = cam != null ? cam.transform.forward : LocalPlayer.actor.transform.forward; look.y = 0f;
            string where = yours ? "You are in it" : to.magnitude.ToString("0") + " m " + M.Bearing(Vector3.SignedAngle(look, to, Vector3.up));
            int n = SquadVehicles.Riders(v);
            TacticalScreen.FillRow(go, TacticalArt.Art(Markers.ArtOf(v)), Tactical.VehicleName(v), true, where + "  ·  " + M.Seats(v.seats.Count - v.EmptySeats(), v.seats.Count),
                n > 0 ? n + " of yours" : "", v.maxHealth > 0f ? Mathf.Clamp01(v.health / v.maxHealth) : 0f);
            Mark(go, v == chosen);
        }

        void BindMate(GameObject go, int i)
        {
            var a = mates[i];
            var at = SquadVehicles.Where(a, chosen);
            string why = SquadVehicles.WhyNot(a, chosen), job = SquadRoles.JobName(a);
            string state = why != null && why != M.Full ? why : M.StateText(at, a.IsSeated() ? Tactical.VehicleName(a.seat.vehicle) : "", SquadTactics.PostOf(a) != null);
            TacticalScreen.FillRow(go, SquadRoles.IconOf(a) ?? IconId.User, a.name, why == null, (job != null ? job + "  ·  " : "") + state,
                chosen == null || at == MateAt.In ? "" : Vector3.Distance(a.Position(), chosen.transform.position).ToString("0") + " m to it", a.maxHealth > 0f ? Mathf.Clamp01(a.health / a.maxHealth) : 0f);
            Mark(go, M.Here(at));
        }

        // The check sits on the icon: the right corner holds the distance.
        static void Mark(GameObject row, bool on) { Selection.Mark(row, on, Theme.Interactive, new Vector2(0, 0.5f), new Vector2(28, -16)); }

        // ---------- choosing ----------
        void Take(int i)
        {
            if (i < 0 || i >= vehicles.Count) return;
            chosen = vehicles[i];
            Read();
        }

        // A click chooses; A also goes over to the squad, because moving there already chose it.
        void ChooseVehicle(int i)
        {
            Take(i);
            if (UiInput.UsingPad && mates.Count > 0) squadList.Focus(mate);
        }

        void ChooseMate(int i)
        {
            if (i < 0 || i >= mates.Count || chosen == null) return;
            mate = i;
            string why = SquadVehicles.WhyNot(mates[i], chosen);
            if (why != null) Toast.Show(mates[i].name + ": " + why, 2f); else { SquadVehicles.Toggle(mates[i], chosen); Plugin.Rumble(0.15f, 0.3f, 60); }
            Read();
        }

        void AllIn()
        {
            string why = WhyNotAllIn();
            if (why != null) Toast.Show(why, 2f); else SquadVehicles.BoardAll(chosen);
            Read();
        }

        void AllOut()
        {
            Toast.Show(SquadVehicles.LeaveAll() ? "Squad: getting out" : "Nobody is in a vehicle", 2f);
            Read();
        }

        // ---------- input ----------
        bool OnSquad { get { return squadList.IndexOf(MenuNav.CurrentFocus) >= 0; } }

        public override bool OnDirection(Vector2 d)
        {
            bool squad = OnSquad;
            if (squad) mate = squadList.IndexOf(MenuNav.CurrentFocus);
            if (d.x < 0f && vehicles.Count > 0) vehicleList.Focus(Mathf.Max(0, vehicles.IndexOf(chosen)));
            else if (d.x > 0f && mates.Count > 0) squadList.Focus(mate);
            else if (d.y != 0f && squad) { mate = Mathf.Clamp(mate + (d.y > 0f ? -1 : 1), 0, mates.Count - 1); squadList.Focus(mate); }
            else if (d.y != 0f && vehicles.Count > 0)
            {
                Take(Mathf.Clamp(vehicles.IndexOf(chosen) + (d.y > 0f ? -1 : 1), 0, vehicles.Count - 1));
                vehicleList.Focus(vehicles.IndexOf(chosen));
            }
            return true;
        }

        public override bool OnTab(int dir)
        {
            if (vehicles.Count < 2) return true;
            bool squad = OnSquad;
            Take((vehicles.IndexOf(chosen) + dir + vehicles.Count) % vehicles.Count);
            if (!squad) vehicleList.Focus(vehicles.IndexOf(chosen)); else Kit.ScrollTo(vehicleList.Scroll, (RectTransform)vehicleList.Row(vehicles.IndexOf(chosen)).transform);
            return true;
        }

        // Enter on the keyboard chooses the highlighted row, like a click. The window has no main action for the Menu button.
        public override bool OnPrimary()
        {
            if (UiInput.UsingPad) return true;
            if (OnSquad) ChooseMate(squadList.IndexOf(MenuNav.CurrentFocus)); else ChooseVehicle(vehicleList.IndexOf(MenuNav.CurrentFocus));
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) AllIn();
            else if (pad.Pressed(Btn.Y)) AllOut();
            else if (pad.Pressed(Btn.Back)) { pad.Consume(Btn.Back); Close(); return true; }
            return false;
        }

        public override void Tick()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || GameManager.gameOver || !SquadVehicles.WindowAllowed || !StrategyUi.IsOpen()) { Close(); return; }
            if (Time.unscaledTime >= readAt) Read();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            int i = squadList.IndexOf(focus);
            if (i >= 0 && i < mates.Count) { if (SquadVehicles.WhyNot(mates[i], chosen) == null) p.Add(new KeyValuePair<string, string>("A", M.Verb(SquadVehicles.Where(mates[i], chosen)))); }
            else if (vehicles.Count > 0) p.Add(new KeyValuePair<string, string>("A", UiInput.UsingPad ? "Pick who gets in" : "Choose"));
            if (WhyNotAllIn() == null) p.Add(new KeyValuePair<string, string>("X", "Everybody in"));
            if (AnyInside()) p.Add(new KeyValuePair<string, string>("Y", "Everybody out"));
            if (vehicles.Count > 1) p.Add(new KeyValuePair<string, string>("LB RB", "Vehicle"));
            p.Add(new KeyValuePair<string, string>("B", "Close"));
        }
    }
}
