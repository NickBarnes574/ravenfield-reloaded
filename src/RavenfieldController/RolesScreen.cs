// The roles of your squad during a mission (Nick, 30 Dec 2026: "just have a menu where you could assign roles to your soldiers ... as they
// get killed, they disappear from the menu, and their role becomes free ... a heck of a lot easier than having to wander around the map").
// From the squad wheel, More. The mission stands still while it is open and goes on when it closes; the change itself takes a few seconds
// of the mission. Who may do what: SquadRoles (RoleSwitch.cs). Layout: SquadColumns.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using M = RavenfieldController.SquadPlanModel;
using R = RavenfieldController.SquadRolesModel;

namespace RavenfieldController
{
    internal class RolesScreen : SquadColumns
    {
        public static readonly RolesScreen Instance = new RolesScreen(); List<Actor> team = new List<Actor>(); bool paused;

        // ---------------------------------------------------------------- the wheel
        public static WheelItem Item(List<SquadJob> free)
        {
            return new WheelItem("Roles", Request, "Pauses the mission and shows who does what, and which roles are free") { Name = "Squad roles", Sub = free.Count == 0 ? "" : R.Free(free.Count), Badge = free.Count > 0 ? free.Count.ToString() : "", Icon = TacticalArt.Art("role-squad-leader") };
        }
        // Nothing to do there right now: it doesn't count on the "More" of the wheel.
        public static bool Quiet(WheelItem x) { return x.Execute == (Action)Request && x.Badge.Length == 0; }

        public static void Request()
        {
            var me = LocalPlayer.actor; if (Instance.IsOpen || !SquadRoles.CanSwitch || me == null || me.dead || ImInsertion.Riding || StrategyUi.instance == null || LoadoutUi.IsOpen() || GameManager.gameOver || InputScope.Paused) return;
            try { if (Plugin.Instance.GameMapOpen) Plugin.Instance.ToggleGameMap(); Tactical.TakeCursor(); Instance.cur = 0; Instance.Open(); GameManager.PauseGame(); Instance.paused = true; GameplayTrace.Note("roles", "open"); }
            catch (Exception e) { Plugin.Log.LogWarning("[Roles] menu: " + e); if (Instance.IsOpen) Instance.Close(); else Tactical.GiveCursorBack(); }
        }
        internal static bool Swallows(SteelInput.KeyBinds k) { return Instance.IsOpen && k != SteelInput.KeyBinds.TogglePauseMenu; }

        protected override void Build() { base.Build(); TabRow.gameObject.SetActive(false); Kit.Label(Header, "Mission paused", Tokens.TypeScale.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(0.6f, 0), Vector2.one, Vector2.zero, Vector2.zero); }
        public override void OnShown()
        {
            team = SquadRoles.Team(); int least = R.Best(team.Select(a => R.Worth(SquadRoles.RolesOf(a))).ToList()); cur = SquadRoles.FreeRoles().Count > 0 && least >= 0 ? least : 0;      // a role to fill: start with whoever has least to give up
            base.OnShown();
        }
        public override void OnHidden() { base.OnHidden(); team.Clear(); Tactical.GiveCursorBack(); if (paused) { paused = false; GameManager.UnpauseGame(); } }

        // ---------------------------------------------------------------- the soldiers
        protected override int Lines { get { return Mathf.Min(team.Count, rows.Length); } }
        protected override bool Alive { get { var me = LocalPlayer.actor; return SquadRoles.CanSwitch && me != null && !me.dead && !GameManager.gameOver && team.Count > 0; } }
        static bool You(Actor a) { return a == LocalPlayer.actor; }
        static string Role(Actor a) { return R.Label(SquadRoles.RolesOf(a)) ?? (You(a) ? "Squad leader" : "Rifleman"); }
        static string Drawing(Actor a) { var j = R.Shown(SquadRoles.RolesOf(a)); return "tactical." + (j.HasValue ? R.Icon(j.Value) : You(a) ? "role-squad-leader" : M.Icon(SquadKind.Rifleman)); }
        static string Name(SquadJob j) { return SquadRoles.Pair(j) ? R.Label(new[] { SquadJob.Drone, SquadJob.Marksman }) : R.Name(j); }

        protected override void Head()
        {
            var mode = GameModeBase.activeGameMode as SpecOpsMode; int down = mode != null && mode.attackerActors != null ? mode.attackerActors.Count(a => a != null && a.dead) : 0;
            TitleText.text = "SQUAD ROLES"; SubText.text = M.Size(team.Count - 1) + " · " + R.Free(SquadRoles.FreeRoles().Count); caption.text = "YOUR SQUAD"; count.text = team.Count + " alive"; below.text = R.Fallen(down);
        }

        protected override void Fill(int i, Line l)
        {
            var a = team[i]; bool you = You(a); SquadJob to; float turning = SquadRoles.Changing(a, out to), left = Mathf.Clamp01(a.health / Mathf.Max(1f, a.maxHealth)); l.Icon.sprite = Icons.Get(turning >= 0f ? "tactical." + R.Icon(to) : Drawing(a));
            l.Title.rectTransform.offsetMax = new Vector2(you ? -Tokens.Space.M : -84f, 0); l.Meta.rectTransform.offsetMax = new Vector2(-116f, -2);      // the distance above, the bar below
            KitFitLabel.SetText(l.Title, turning >= 0f ? "Becomes " + Name(to).ToLowerInvariant() : Role(a)); KitFitLabel.SetText(l.Meta, you ? "You" : a.name);
            l.Far.text = you || LocalPlayer.actor == null ? "" : Vector3.Distance(a.Position(), LocalPlayer.actor.Position()).ToString("0") + " m"; l.Track.SetActive(true); l.Bar.rectTransform.anchorMax = new Vector2(left, 1f); l.Bar.color = HudModel.MemberCritical(a.health, a.dead) ? Theme.Danger : Theme.TextPrimary;
        }

        static WeaponManager.WeaponEntry Gun(Actor a, int slot) { return a.weapons != null && slot < a.weapons.Length && a.weapons[slot] != null ? a.weapons[slot].weaponEntry : null; }
        static GunBuild Parts(Actor a, WeaponManager.WeaponEntry e) { var g = GunKit.SpecOf(e); return g == null || !GunKit.Fits(e) ? null : You(a) ? GunKit.BuildOf(e) : SquadPlan.BuildFor(a, e, g) ?? new GunBuild(g); }

        protected override void Dress(int i, GearRole? look)
        {
            var a = team[i]; var t = SoldierKit.Team(GameManager.PlayerTeam()); if (t == null) { SquadStage.Set(i, null, null, null); return; } var e = Gun(a, 0) ?? Gun(a, 1); var j = R.Shown(SquadRoles.RolesOf(a));
            SquadStage.Set(i, You(a) && !look.HasValue && !j.HasValue ? SoldierKit.Mine : SoldierBuild.For(t.Faction, t.Color, look ?? (j.HasValue ? R.Gear(j.Value) : GearRole.None)), e, Parts(a, e));
        }

        protected override About Read(int i)
        {
            var a = team[i]; bool you = You(a); var jobs = SquadRoles.RolesOf(a); var k = M.KindOf(jobs); bool leads = you && jobs.Count == 0; var e = Gun(a, 0); SquadJob to; bool turning = SquadRoles.Changing(a, out to) >= 0f;
            var x = new About { Icon = Drawing(a), Title = Role(a), Name = you ? "You" : a.name, Text = turning ? (you ? "You are" : a.name + " is") + " changing to " + Name(to).ToLowerInvariant() + ". It is done a few seconds after you close this menu." : leads ? "Gives the orders. You can take a role as well." : M.Text(k), Weak = leads || turning ? "" : M.Weakness(k), Art = Picture(e, Parts(a, e)) };
            x.Fact("Primary", Plain(e, "None")); x.Fact("Secondary", Plain(Gun(a, ExtraSlots.BackSlot), "None")); x.Fact("Handgun", Plain(Gun(a, 1), "None")); if (k != SquadKind.Rifleman) x.Fact("Role gear", M.Carries(k)); return x;
        }

        // ---------------------------------------------------------------- the roles
        protected override string ListTitle(int i) { return "Role for " + (You(team[i]) ? "you" : team[i].name); }

        protected override List<Choice> Choices(int i)
        {
            var a = team[i]; bool you = You(a); string name = you ? "You" : a.name; var mine = SquadRoles.RolesOf(a); var free = SquadRoles.FreeRoles(); var l = new List<Choice>(); var last = new List<Choice>();
            foreach (var x in free)
            {
                var j = x; var who = SquadRoles.Fallen(j); l.Add(new Choice { Group = "FREE", Name = Name(j), Icon = "tactical." + R.Icon(j), Word = who == null ? "Nobody has it" : who.dead ? (You(who) ? "You" : who.name) + " is down" : "Free", Off = SquadRoles.WhyNot(a, j), Look = R.Gear(j), Note = M.Text(M.KindOf(new[] { j })) + "\n" + R.Price(name, you, mine, true), Do = () => SquadRoles.Assign(a, j) });
            }
            if (mine.Count > 0) l.Add(new Choice { Group = "FREE", Name = you ? "Squad leader only" : "Rifleman", Icon = "tactical." + (you ? "role-squad-leader" : M.Icon(SquadKind.Rifleman)), Word = "No role", Off = SquadRoles.WhyNot(a, null), Look = GearRole.None, Note = R.Price(name, you, mine, false), Do = () => SquadRoles.Assign(a, null) });
            foreach (var j in SquadRoles.Roles())
            {
                if (free.Contains(j)) continue; bool now = mine.Contains(j); var who = SquadRoles.TakenBy(j); var c = new Choice { Group = now ? "NOW" : "TAKEN", Name = Name(j), Icon = "tactical." + R.Icon(j), Now = now, Word = who == null ? "Set up" : You(who) ? "You have it" : who.name + " has it", Look = R.Gear(j), Note = M.Text(M.KindOf(new[] { j })) };
                if (!now) c.Off = SquadRoles.WhyNot(a, j) ?? "Somebody has this role"; (now ? last : l).Add(c);
            }
            if (mine.Count == 0) last.Add(new Choice { Group = "NOW", Name = you ? "Squad leader only" : "Rifleman", Icon = "tactical." + (you ? "role-squad-leader" : M.Icon(SquadKind.Rifleman)), Now = true, Look = null, Note = you ? "No role. You give the orders." : M.Text(SquadKind.Rifleman) });
            l.AddRange(last); return l;
        }

        public override bool OnPrimary() { return true; }      // nothing to confirm: every change counts at once
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v)); if (picking) { add("A", "Give this role"); add("B", "Back"); } else { add("A", "Change role"); add("B", "Back to the mission"); }
        }
    }
}
