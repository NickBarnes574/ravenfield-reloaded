// The squad you bring (Nick, 30 Dec 2026: "from the map screen to a squad screen, where you choose the soldiers you're going to bring
// with you, and then if you want to edit their loadouts you can"), as a column since 0.85.20.350 ("just a vertical bar on the left where
// you can select one and assign it role from an available list"). First step before the deploy menu on a mission. The column always has
// eight places, so it shows the size of the squad by itself. A = role, X = what he carries, Y = the saved squads (SavedSquads.cs), LB/RB =
// the map, Menu = deploy (one page with it since 2 Jan 2027: GetReady.cs; a tab of the armory on the main menu: Armory.cs). Nothing has to be touched: it opens as you left it. Layout: SquadColumns.cs. Rules: SquadPlanModel.cs. The mission: SquadPlan.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.SquadPlanModel;

namespace RavenfieldController
{
    internal class SquadScreen : SquadColumns
    {
        public static readonly SquadScreen Instance = new SquadScreen(); GameObject edit; Text deploy;
        public static void Show() { if (!Armory.Host) return; if (!Instance.IsOpen) { Instance.cur = 0; Instance.Open(); } }

        static SquadSetup Now { get { return SquadStore.Now; } }
        static SquadSoldier At(int i) { return i > 0 ? Now.Mates[i - 1] : null; }
        // The empty places are last, so his place is the number the game gives him.
        static string Called(int i) { return RadioScript.ActorName(Callsign.Effective(GameModeBase.activeGameMode as SpecOpsMode), i); }

        protected override void Build()
        {
            base.Build();
            // For the mouse; on the controller they are Y, X and the Menu button.
            Kit.Button(ActionRow, "SAVED SQUADS", Kit.Style.Secondary, Saved, 220); edit = Kit.Button(ActionRow, "EDIT LOADOUT", Kit.Style.Secondary, Edit, 220).gameObject; deploy = Kit.Button(ActionRow, "DEPLOY", Kit.Style.Primary, () => OnPrimary(), 260).GetComponentInChildren<Text>();
            foreach (var b in ActionRow.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>();
        }
        public override void OnShown()
        {
            M.Gather(Now); if (Armory.Open) Armory.Row(TabRow); else { Kit.Clear(TabRow); Screens.ReadyTabs(TabRow, true); }
            KitFitLabel.SetText(deploy, Armory.Open ? "DONE" : "DEPLOY"); base.OnShown();
        }

        // ---------------------------------------------------------------- the soldiers
        protected override int Lines { get { return rows.Length; } }
        protected override bool Alive { get { return Armory.Open || Armory.Host && SquadPlan.Can; } }
        protected override Color Ground(int i) { return i > 0 && At(i) == null ? Theme.Surface : Theme.Interactive; }

        protected override void Head()
        {
            TitleText.text = Armory.Open ? Armory.Title : "GET READY"; SubText.text = Armory.Open ? Armory.Line : Screens.ReadyLine();
            var b = SquadStore.Base; caption.text = b == null ? "YOUR SQUAD" : b.Name.ToUpperInvariant() + (SquadStore.Changed ? ", CHANGED" : ""); count.text = M.Places(Now.Count);
        }

        protected override void Fill(int i, Line l)
        {
            var s = At(i); bool you = i == 0, none = !you && s == null; var e = you ? SquadStage.Yours : s != null ? SquadPlan.Main(s) : null;
            l.Icon.sprite = Icons.Get(none ? "plus" : "tactical." + (you ? "role-squad-leader" : M.Icon(s.Kind))); KitFitLabel.SetText(l.Title, you ? "Squad leader" : none ? "Add a soldier" : M.Name(s.Kind));
            KitFitLabel.SetText(l.Meta, none ? "" : (you ? "You" : Called(i)) + (e != null ? " · " + LoadoutScreen.Plain(e.name) : "")); if (none) l.Icon.color = l.Title.color = Theme.TextSecondary;
        }

        protected override void Dress(int i, GearRole? look)
        {
            var s = At(i); var team = SoldierKit.Team(GameManager.PlayerTeam()); if (i > 0 && s == null && !look.HasValue || team == null) { SquadStage.Set(i, null, null, null); return; }
            var e = i == 0 ? SquadStage.Yours : SquadPlan.Main(s ?? new SquadSoldier()); SquadStage.Set(i, i == 0 ? SoldierKit.Mine : SoldierBuild.For(team.Faction, team.Color, look ?? M.Gear(s.Kind)), e, i == 0 ? null : SquadPlan.Parts(s ?? new SquadSoldier(), e));
        }

        protected override About Read(int i)
        {
            var s = At(i); bool you = i == 0, none = !you && s == null; edit.SetActive(!none);
            if (none) return new About { Icon = "plus", Title = "Add a soldier", Name = "This place is empty", Text = SquadStealth.Active ? SquadStealthModel.Nobody : "Nobody comes along here." };
            var e = you ? SquadStage.Yours : SquadPlan.Main(s); var a = new About { Icon = "tactical." + (you ? "role-squad-leader" : M.Icon(s.Kind)), Title = you ? "Squad leader" : M.Name(s.Kind), Name = you ? "You" : Called(i), Text = you ? "Gives the orders and looks through the binoculars." : M.Text(s.Kind), Weak = you ? "" : M.Weakness(s.Kind) };
            a.Art = Picture(e, e == null || !GunKit.Fits(e) ? null : you ? GunKit.BuildOf(e) : SquadPlan.Parts(s, e));
            a.Fact("Primary", Plain(you ? WeaponPicker.InSlot(0) : e, "None")); a.Fact("Secondary", Plain(you ? WeaponPicker.InSlot(LoadoutModel.Back) : SquadPlan.Chosen(s, SquadSoldier.Back), "None")); a.Fact("Handgun", Plain(you ? WeaponPicker.InSlot(1) : SquadPlan.Chosen(s, SquadSoldier.Sidearm), you ? "None" : "Standard"));
            if (you || s.Kind != SquadKind.Rifleman) a.Fact("Role gear", you ? "Binoculars" : M.Carries(s.Kind)); return a;
        }

        // ---------------------------------------------------------------- the roles
        protected override void Press(int i) { if (i > 0) { Pick(); return; } if (SoldierScreen.Can) SoldierScreen.Show(); else LoadoutScreen.Show(0); }
        protected override string ListTitle(int i) { return At(i) == null ? "Add a soldier" : "Role for " + Called(i); }

        protected override List<Choice> Choices(int i)
        {
            var l = new List<Choice>(); if (i == 0) return l; var here = At(i); int place = i - 1;
            foreach (var x in M.Kinds.OrderBy(k => k != SquadKind.Rifleman && Now.Has(k) ? 1 : 0))
            {
                var k = x; bool plain = k == SquadKind.Rifleman, there = !plain && Now.Has(k), now = here != null && here.Kind == k; if (there && here == null) continue;
                var c = new Choice { Group = there ? "IN YOUR SQUAD, TRADES PLACES" : "NOT IN YOUR SQUAD", Name = M.Name(k), Icon = "tactical." + M.Icon(k), Now = now, Word = plain ? "As many as you like" : there ? Called(Array.FindIndex(Now.Mates, m => m != null && m.Kind == k) + 1) : "Free", Look = M.Gear(k), Do = () => Give(place, k) };
                c.Note = M.Text(k) + (M.Weakness(k).Length > 0 ? " " + M.Weakness(k) : "") + (!now && !there && here != null && M.Without(here.Kind).Length > 0 ? "\n" + M.Without(here.Kind) : ""); l.Add(c);
            }
            if (here != null) l.Add(new Choice { Group = "", Name = "Leave this place empty", Icon = "x", Note = (SquadStealth.Active ? SquadStealthModel.Nobody : "Nobody comes along here.") + (M.Without(here.Kind).Length > 0 ? "\n" + M.Without(here.Kind) : ""), Do = () => Give(place, null) });
            return l;
        }
        void Give(int place, SquadKind? k)
        {
            if (DeployTour.Refuse("choose a soldier")) return; M.Choose(Now, place, k); var made = Now.Mates[place]; M.Gather(Now); SquadStore.Remember(); if (made != null) cur = Array.IndexOf(Now.Mates, made) + 1;
        }

        void Edit() { var s = At(cur); if (cur == 0) LoadoutScreen.Show(0); else if (s != null) LoadoutScreen.ShowFor(s); }
        protected override void Second(int i) { Edit(); }
        void Saved() { SavedSquads.Instance.Open(); }

        // ---------------------------------------------------------------- input
        public override bool OnPrimary() { if (Armory.Open) Close(); else if (!DeployTour.Refuse("deploy")) Screens.ReadyDeploy(); return true; }
        public override bool OnTab(int dir) { if (Armory.Open) return Armory.Turn(dir); Screens.ReadyMap(); return true; }
        protected override bool Leave() { if (Armory.Open) Close(); else Screens.ReadyPause(); return true; }
        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X) || !UiInput.Typing && Input.GetKeyDown(KeyCode.X)) { if (!picking) Edit(); } else if (pad.Pressed(Btn.Y)) { Unpick(); Saved(); }
            return false;
        }
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v)); bool none = cur > 0 && At(cur) == null;
            if (picking) { add("A", none ? "Add this soldier" : "Give this role"); if (!Armory.Open) add("Start", "Deploy"); add("B", "Back"); return; }
            add("A", cur == 0 ? "Change look" : none ? "Add a soldier" : "Change role"); if (!none) add("X|X", "Edit loadout"); add("Y|F", "Saved squads"); add("LB RB", Armory.Open ? "Armory" : "Squad or map"); if (!Armory.Open) add("Start", "Deploy"); add("B", Armory.Open ? "Back" : "Menu");
        }
    }
}
