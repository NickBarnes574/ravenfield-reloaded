// The squad you bring (Nick, 30 Dec 2026: "from the map screen to a squad screen, where you choose the soldiers you're going to bring
// with you, and then if you want to edit their loadouts you can"). First step before the deploy menu on a mission: everyone in a row,
// you on the left, the saved squads above them (LB / RB), the highlighted soldier explained below. A changes who stands there, X what
// he carries, Y saves, the Menu button goes on. Nothing has to be touched: it opens as you left it. Pictures: SquadStage.cs.
// Rules: SquadPlanModel.cs. The mission: SquadPlan.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.SquadPlanModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SquadScreen : KitScreen
    {
        public static readonly SquadScreen Instance = new SquadScreen();
        class Place { public GameObject Card, Plus; public Text Name, Gun; public Image Role; }
        class SquadTab { public GameObject Go; public Text Name; public Image Bar; public SquadSetup Squad; }

        // Reference pixels (1920x1080) of this screen's own layout.
        const float StripH = 56f, InfoH = 128f, TabW = 220f, GlyphW = 48f, HintW = 520f, NameH = 34f, GunH = 28f, Pad = 8f, RoleSize = 96f, InfoIcon = 56f, ArtW = 300f, GunW = 420f;
        readonly Place[] places = new Place[SquadStage.Places]; readonly List<SquadTab> tabs = new List<SquadTab>();
        RectTransform strip; Text hint, name, text, gun, parts; Image icon, art; RawImage view; GameObject edit, seen; int cur = 1; bool dirty, wasTop, men; Entry pictured; string picturedParts = "";

        public static void Show() { if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) return; if (!Instance.IsOpen) Instance.Open(); }

        static SquadSetup Now { get { return SquadStore.Now; } }
        static SquadSoldier At(int i) { return i > 0 ? Now.Mates[i - 1] : null; }

        // ---------------------------------------------------------------- building
        protected override void Build()
        {
            Kit.Tab(TabRow, "SQUAD", true, null); Kit.Tab(TabRow, "DEPLOY", false, () => OnPrimary()); float l = Tokens.Space.L, s = Tokens.Space.S;
            strip = (RectTransform)Kit.Place(Kit.Child("RF Squads", Body), new Vector2(0, 1), Vector2.one, new Vector2(0, -StripH), new Vector2(-HintW, 0)).transform;
            var h = strip.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = s; h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            hint = Kit.Label(Body, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.one, Vector2.one, new Vector2(-HintW, -StripH), Vector2.zero);

            var row = Kit.Place(Kit.Child("RF Squad", Body), Vector2.zero, Vector2.one, new Vector2(0, InfoH + Tokens.Space.XL), new Vector2(0, -(StripH + l))); KitHousing.Round(row);
            var line = Kit.Place(Kit.Child("Places", row.transform), Vector2.zero, Vector2.one, new Vector2(s, s), new Vector2(-s, -s)).transform; var cards = Whole("Cards", line); view = Whole("Soldiers", line).gameObject.AddComponent<RawImage>(); view.raycastTarget = false;
            view.rectTransform.offsetMin = new Vector2(0, NameH + GunH + Pad); var words = Whole("Words", line);
            for (int i = 0; i < places.Length; i++)
            {
                int n = i; var p = places[i] = new Place(); Vector2 a = new Vector2((float)i / places.Length, 0), b = new Vector2((i + 1f) / places.Length, 1);
                p.Card = Kit.Place(Kit.Child("RF Place " + i, cards), a, b, new Vector2(Pad / 2, Pad / 2), new Vector2(-Pad / 2, -Pad / 2)); Kit.MakeCard(p.Card, Theme.Interactive).onClick.AddListener(() => { cur = n; Change(); });
                p.Card.AddComponent<KitRightClick>().action = () => { cur = n; Edit(); };
                p.Plus = Kit.Place(Kit.Child("Nobody", p.Card.transform), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-RoleSize / 2, 0), new Vector2(RoleSize / 2, RoleSize)); Icons.Place(p.Plus.transform, "plus", new Vector2(0.5f, 0.5f), Vector2.zero, Tokens.Metrics.IconSize * 1.5f, Theme.TextSecondary);
                p.Role = Kit.Place(Kit.Child("Role", p.Card.transform), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-RoleSize / 2, 0), new Vector2(RoleSize / 2, RoleSize)).AddComponent<Image>(); p.Role.raycastTarget = false; p.Role.preserveAspect = true; p.Role.color = Theme.TextSecondary;
                var w = Kit.Place(Kit.Child("Words " + i, words), a, b, new Vector2(Pad, Pad), new Vector2(-Pad, 0)).transform;
                p.Name = Kit.Label(w, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerCenter, Vector2.zero, new Vector2(1, 0), new Vector2(0, GunH), new Vector2(0, GunH + NameH)); KitFitLabel.Attach(p.Name);
                p.Gun = Kit.Label(w, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, GunH)); KitFitLabel.Attach(p.Gun);
            }

            var info = Kit.Place(Kit.Child("RF Soldier", Body), Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, InfoH)).transform; KitHousing.Round(info.gameObject); float x = l + InfoIcon + l, right = ArtW + GunW + 2 * l;
            icon = Kit.Place(Kit.Child("Job", info), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(l, -InfoIcon / 2), new Vector2(l + InfoIcon, InfoIcon / 2)).AddComponent<Image>(); icon.raycastTarget = false; icon.preserveAspect = true; icon.color = Theme.TextPrimary;
            name = Kit.Label(info, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(x, 0), new Vector2(-right, 0)); TitleFont.Apply(name);
            text = Kit.Label(info, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(x, 0), new Vector2(-right, 0)); KitFitLabel.Attach(text);
            var frame = Kit.Img(Kit.Place(Kit.Child("Weapon Frame", info), new Vector2(1, 0), Vector2.one, new Vector2(-(ArtW + GunW + l), s), new Vector2(-(GunW + l), -s)), Color.black, false); frame.raycastTarget = false;      // pure black, no token: the ground most weapon pictures bring themselves, so their edge doesn't show
            art = Whole("Weapon", frame.transform).gameObject.AddComponent<Image>(); art.raycastTarget = false; art.preserveAspect = true;
            gun = Kit.Label(info, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(1, 0.5f), Vector2.one, new Vector2(-GunW, 0), new Vector2(-l, 0)); KitFitLabel.Attach(gun);
            parts = Kit.Label(info, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(-GunW, 0), new Vector2(-l, 0)); KitFitLabel.Attach(parts);

            // For the mouse; on the controller they are X, Y and the Menu button.
            Kit.Button(ActionRow, "SAVE", Kit.Style.Secondary, Save, 120); edit = Kit.Button(ActionRow, "EDIT LOADOUT", Kit.Style.Secondary, Edit, 220).gameObject; Kit.Button(ActionRow, "NEXT: DEPLOY", Kit.Style.Primary, () => OnPrimary(), 300);
            foreach (var b in ActionRow.GetComponentsInChildren<Button>().Concat(TabRow.GetComponentsInChildren<Button>())) b.gameObject.AddComponent<NoNavStop>();
        }
        static RectTransform Whole(string n, Transform on) { return (RectTransform)Kit.Place(Kit.Child(n, on), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).transform; }

        public override void OnShown() { men = SoldierKit.Team(GameManager.PlayerTeam()) != null; dirty = true; wasTop = true; Canvas.ForceUpdateCanvases(); if (men) SquadStage.Open(); Fill(); Focus(); }
        public override void OnHidden() { SquadStage.Close(); pictured = null; picturedParts = ""; }

        // ---------------------------------------------------------------- the saved squads
        // As many as fit, the one you use among them.
        void Strip()
        {
            Kit.Clear(strip); tabs.Clear(); var all = SquadStore.All; var from = SquadStore.Base; bool changed = SquadStore.Changed; int at = from != null ? all.IndexOf(from) : -1;
            float room = strip.rect.width - 2 * (GlyphW + Tokens.Space.S); int fit = Mathf.Clamp((int)(room / (TabW + Tokens.Space.S)), 1, all.Count), first = Mathf.Clamp(at - fit / 2, 0, all.Count - fit);
            Side("LB");
            for (int i = first; i < first + fit; i++)
            {
                var q = all[i]; bool here = i == at; var t = new SquadTab { Go = Kit.Child("RF Squad " + q.Name, strip), Squad = q }; var le = t.Go.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = TabW;
                Kit.MakeCard(t.Go, Theme.Interactive).onClick.AddListener(() => Take(q)); t.Go.AddComponent<NoNavStop>();
                t.Name = Kit.Label(t.Go.transform, q.Name + (here && changed ? " *" : ""), TS.Body, FontStyle.Bold, here ? Theme.TextPrimary : Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, 0), new Vector2(-Tokens.Space.S, 0)); KitFitLabel.Attach(t.Name);
                t.Bar = Kit.Img(Kit.Place(Kit.Child("Current", t.Go.transform), Vector2.zero, new Vector2(1, 0), new Vector2(Tokens.Space.S, 0), new Vector2(-Tokens.Space.S, 4)), Kit.CurrentMark, false); t.Bar.raycastTarget = false; t.Bar.enabled = here; tabs.Add(t);
            }
            Side("RB");
            hint.text = changed ? at < 0 ? "Not saved" : "Changed, not saved" : "Ready to go. Change it only if you want to.";
        }
        void Side(string key)
        {
            var b = Kit.Child("RF " + key, strip); var le = b.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = GlyphW; var h = b.AddComponent<HorizontalLayoutGroup>(); h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            Kit.Glyph((RectTransform)b.transform, key);
        }

        void Take(SquadSetup q)
        {
            if (q == SquadStore.Base && !SquadStore.Changed) return; Action go = () => { int kept = SquadStore.Take(q); if (kept > 0) Toast.Show(kept == 1 ? "1 of your weapons isn't available here, you keep the one you have" : kept + " of your weapons aren't available here, you keep the ones you have"); Fill(); Focus(); };
            if (!SquadStore.Changed) { go(); return; } var old = SquadStore.Base; var l = new List<KeyValuePair<string, Action>>();
            if (old != null) l.Add(new KeyValuePair<string, Action>("Save \"" + old.Name + "\" first", () => { SquadStore.SaveOver(old); if (q == old) { Fill(); return; } go(); }));
            else l.Add(new KeyValuePair<string, Action>("Save it as a new squad first", () => SaveNew(go)));
            l.Add(new KeyValuePair<string, Action>(q == old ? "Undo my changes" : "Go on without saving", go)); l.Add(new KeyValuePair<string, Action>("Stay here", null)); ActionMenu.Show("Your squad has changed", l);
        }

        void SaveNew(Action then) { RenameBox.Show("Name this squad", M.UniqueName("My squad", SquadStore.All), n => { var s = SquadStore.SaveNew(n); if (s == null) return; Toast.Show("Saved as " + s.Name); if (then != null) then(); else { Fill(); Focus(); } }, M.MaxName); }

        void Save()
        {
            var b = SquadStore.Base; var l = new List<KeyValuePair<string, Action>>();
            if (b != null && SquadStore.Changed) l.Add(new KeyValuePair<string, Action>("Save over \"" + b.Name + "\"", () => { SquadStore.SaveOver(b); Toast.Show("Saved " + b.Name); Fill(); Focus(); }));
            l.Add(new KeyValuePair<string, Action>("Save as a new squad", () => SaveNew(null)));
            if (b != null) l.Add(new KeyValuePair<string, Action>("Rename \"" + b.Name + "\"", () => RenameBox.Show("Rename squad", b.Name, n => { SquadStore.Rename(b, n); Fill(); Focus(); }, M.MaxName)));
            if (b != null && SquadStore.All.Count > 1) l.Add(new KeyValuePair<string, Action>("Delete \"" + b.Name + "\"", () => ActionMenu.Show("Delete " + b.Name + "?", "You keep the soldiers you see now until you take another squad.", new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Keep it", null), new KeyValuePair<string, Action>("Delete it", () => { SquadStore.Delete(b); Fill(); Focus(); }) })));
            ActionMenu.Show("Save squad", l);
        }

        // ---------------------------------------------------------------- the soldiers
        void Fill()
        {
            TitleText.text = "SQUAD"; string jam = DroneJammers.Brief, seen = SquadStealth.Brief(Now.Count); SubText.text = M.Size(Now.Count) + (seen.Length > 0 ? ". " + seen : "") + (jam.Length > 0 ? ". " + jam : "") + (men ? "" : ". To see your soldiers here, choose Eagle, Raven or Irregulars under You"); Strip(); var team = men ? SoldierKit.Team(GameManager.PlayerTeam()) : null;
            for (int i = 0; i < places.Length; i++)
            {
                var p = places[i]; var s = At(i); bool you = i == 0, none = !you && s == null; var e = you ? SquadStage.Yours : s != null ? SquadPlan.Main(s) : null;
                p.Plus.SetActive(none); p.Role.enabled = !men && !none; if (p.Role.enabled) p.Role.sprite = Icons.Get("tactical." + (you ? "role-squad-leader" : M.Icon(s.Kind)));
                KitFitLabel.SetText(p.Name, you ? "You" : none ? "Empty" : M.Name(s.Kind)); p.Name.color = none ? Theme.TextSecondary : Theme.TextPrimary; KitFitLabel.SetText(p.Gun, e != null ? LoadoutScreen.Plain(e.name) : "");
                if (men) SquadStage.Set(i, none ? null : you ? SoldierKit.Mine : SoldierBuild.For(team.Faction, team.Color, M.Gear(s.Kind)), e, s != null ? SquadPlan.Parts(s, e) : null);
            }
            dirty = true;
        }

        void Read()
        {
            var s = At(cur); bool you = cur == 0, none = !you && s == null; var e = you ? SquadStage.Yours : s != null ? SquadPlan.Main(s) : null; var b = e == null || !GunKit.Fits(e) ? null : you ? GunKit.BuildOf(e) : SquadPlan.Parts(s, e);
            icon.sprite = none ? Icons.Get("plus") : Icons.Get("tactical." + (you ? "role-squad-leader" : M.Icon(s.Kind))); icon.enabled = icon.sprite != null;
            edit.SetActive(!none); name.text = you ? "YOU" : none ? "EMPTY PLACE" : M.Name(s.Kind).ToUpperInvariant(); KitFitLabel.SetText(text, you ? "Your own weapons, parts and gear." : none ? "Nobody comes along here." : M.Text(s.Kind));
            if (e != pictured || b + "" != picturedParts) { pictured = e; picturedParts = b + ""; art.sprite = e == null ? null : b != null ? GunStage.Picture(b) : WeaponPicker.SpriteOf(e); } art.enabled = art.transform.parent.GetComponent<Image>().enabled = art.sprite != null;
            KitFitLabel.SetText(gun, e != null ? LoadoutScreen.Plain(e.name) : ""); KitFitLabel.SetText(parts, e == null ? "" : b != null ? LoadoutModel.BuildLine(b, you) : you || s.Items[SquadSoldier.Main] != null ? "Main weapon" : "Standard for the job");
        }

        void Focus() { if (Kit.Top == this) MenuNav.RequestFocus(places[cur].Card); }

        // Who stands here: your own look for you, another soldier for the others.
        void Change()
        {
            if (cur > 0) { SquadPick.Show(cur - 1); return; }
            if (SoldierScreen.Can) SoldierScreen.Show(); else LoadoutScreen.Show(0);
        }
        void Edit() { var s = At(cur); if (cur == 0) LoadoutScreen.Show(0); else if (s == null) Change(); else LoadoutScreen.ShowFor(s); }

        // ---------------------------------------------------------------- input
        public override bool OnDirection(Vector2 d) { int dx = Mathf.RoundToInt(d.x); if (dx != 0) { cur = Mathf.Clamp(cur + dx, 0, places.Length - 1); Focus(); } return true; }
        public override bool OnTab(int dir) { var all = SquadStore.All; int at = SquadStore.Base != null ? all.IndexOf(SquadStore.Base) : dir > 0 ? -1 : 0; Take(all[(at + dir + all.Count) % all.Count]); return true; }
        public override bool OnPrimary() { if (DeployTour.Refuse("confirm the squad")) return true; SquadStore.Remember(); Close(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X) || !UiInput.Typing && Input.GetKeyDown(KeyCode.X)) Edit(); else if (pad.Pressed(Btn.Y)) Save();
            return false;
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen() || !SquadPlan.Can) { Close(); return; }
            bool top = Kit.Top == this; if (top && !wasTop) { men = SoldierKit.Team(GameManager.PlayerTeam()) != null; Fill(); Focus(); } wasTop = top;
            if (top) { var f = MenuNav.CurrentFocus; int i = f == null ? -1 : Array.FindIndex(places, p => p.Card == f); if (f != seen) { seen = f; if (i >= 0 && i != cur) { cur = i; dirty = true; } } else if (i >= 0 && i != cur) Focus(); }      // the mouse moves the highlight too; a step that was not followed is asked for again
            if (men && top) SquadStage.Tick(view); else SquadStage.Rest(); view.enabled = men; if (!dirty && shownAt == cur) return; dirty = false; shownAt = cur; Read();
        }
        int shownAt = -1;

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v)); bool none = cur > 0 && At(cur) == null;
            add("A", cur == 0 ? "Change look" : none ? "Add a soldier" : "Change soldier"); if (!none) add("X|X", "Edit loadout"); add("Y", "Save squad"); add("LB RB", "Saved squads"); add("Start", "Deploy menu"); add("B", "Back");
        }
    }

    // Who takes this place: the kinds of soldier at the left, the highlighted one in the middle, what he does at the right. As SoldierScreen.
    internal class SquadPick : KitScreen
    {
        public static readonly SquadPick Instance = new SquadPick();
        const float ListW = 440f, DetailsW = 480f;      // as SoldierScreen
        int place; readonly Dictionary<GameObject, SquadKind?> rows = new Dictionary<GameObject, SquadKind?>(); GameObject shown; bool men, dragging;
        RectTransform list; ScrollRect scroll; RawImage view; Text title, text, note; KitFacts facts;
        public override bool OwnsRightStick { get { return true; } }

        public static void Show(int place) { Instance.place = place; Instance.Open(); }

        protected override void Build()
        {
            TabRow.gameObject.SetActive(false); float gap = Tokens.Metrics.ColumnGap, m = Tokens.Space.M, s = Tokens.Space.S, xl = Tokens.Space.XL;
            var left = Kit.Place(Kit.Child("RF Kinds", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0)); KitHousing.Round(left); list = Kit.VScroll(left.transform, "Rows", out scroll); Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(m, m), new Vector2(-m, -m)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);
            var mid = Kit.Place(Kit.Child("RF Kind View", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), 0)); KitHousing.Round(mid); view = Kit.Place(Kit.Child("Soldier", mid.transform), Vector2.zero, Vector2.one, new Vector2(s, s), new Vector2(-s, -s)).AddComponent<RawImage>(); view.raycastTarget = false;
            var right = Kit.Place(Kit.Child("RF Kind Details", Body), new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), Vector2.zero); KitHousing.Round(right); var col = Kit.Place(Kit.Child("Column", right.transform), Vector2.zero, Vector2.one, new Vector2(xl, xl), new Vector2(-xl, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = m; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            title = LoadoutScreen.Para(col, TS.Heading, FontStyle.Bold, Theme.TextPrimary); text = LoadoutScreen.Para(col, TS.Body, FontStyle.Normal, Theme.TextSecondary); facts = KitControls.FactRows(col.transform, 40); note = LoadoutScreen.Para(col, TS.Body, FontStyle.Normal, Theme.TextSecondary);
            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, () => OnBack(), 200).gameObject.AddComponent<NoNavStop>();
        }

        static SquadSetup Now { get { return SquadStore.Now; } }
        SquadSoldier Here { get { return Now.Mates[place]; } }

        public override void OnShown()
        {
            men = SoldierKit.Team(GameManager.PlayerTeam()) != null; shown = null; TitleText.text = "CHOOSE A SOLDIER"; SubText.text = Here != null ? "In the place of the " + M.Name(Here.Kind).ToLowerInvariant() : "For an empty place"; Kit.Clear(list); rows.Clear(); GameObject at = null;
            foreach (var k in M.Kinds) { var go = Row(k, M.Name(k), k == SquadKind.Rifleman ? "As many as you like" : Now.Has(k) ? "In your squad" : "Not coming", "tactical." + M.Icon(k)); if (Here != null && Here.Kind == k || at == null) at = go; }
            var none = Row(null, "Leave it empty", null, "x"); if (Here == null) at = none; Canvas.ForceUpdateCanvases(); view.enabled = men; MenuNav.RequestFocus(at); Kit.ScrollTo(scroll, (RectTransform)at.transform);
        }
        public override void OnHidden() { SoldierStage.Close(); }

        GameObject Row(SquadKind? k, string name, string meta, string icon)
        {
            var it = KitControls.ListItem(list, name, meta, icon); it.Title.rectTransform.offsetMax = new Vector2(-56f, it.Title.rectTransform.offsetMax.y); Selection.Mark(it.gameObject, k.HasValue ? Here != null && Here.Kind == k.Value : Here == null, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f));
            it.Button.onClick.AddListener(() => { if (DeployTour.Refuse("choose a soldier")) return; M.Choose(Now, place, k); SquadStore.Remember(); Close(); }); rows[it.gameObject] = k; return it.gameObject;
        }

        void Read(SquadKind? k)
        {
            var old = Here != null ? (SquadKind?)Here.Kind : null; var l = new List<KeyValuePair<string, string>>(); bool same = k == old, there = k.HasValue && k != SquadKind.Rifleman && Now.Has(k.Value);
            title.text = k.HasValue ? M.Name(k.Value) : "Nobody"; text.text = k.HasValue ? M.Text(k.Value) + (M.Weakness(k.Value).Length > 0 ? "\n\nWeakness: " + M.Weakness(k.Value) : "") : SquadStealth.Active ? SquadStealthModel.Nobody : "This place stays empty.";
            var s = !k.HasValue ? null : there ? Now.Mates.First(x => x != null && x.Kind == k.Value) : same ? Here : new SquadSoldier(k.Value); var e = s != null ? SquadPlan.Main(s) : null; Action<string, string> fact = (n, v) => l.Add(new KeyValuePair<string, string>(n, v)); if (e != null) fact("Main weapon", LoadoutScreen.Plain(e.name)); facts.Set(l);
            note.text = same ? "" : there ? old.HasValue ? "Already in your squad: trades places with the " + M.Name(old.Value).ToLowerInvariant() + "." : "Already in your squad: moves to this place." : old.HasValue && old != SquadKind.Rifleman ? M.Without(old.Value) : "";
            if (!men) return; var team = SoldierKit.Team(GameManager.PlayerTeam()); view.enabled = s != null; if (s == null) { SoldierStage.Close(); return; }
            SoldierStage.Set(SoldierBuild.For(team.Faction, team.Color, M.Gear(s.Kind)), null, e, SquadPlan.Parts(s, e));
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            float dt = Time.unscaledDeltaTime; if (pad.RightStick.sqrMagnitude > 0.01f) SoldierStage.Turn(-pad.RightStick.x * 160f * dt);
            if (pad.RightTrigger > 0.1f) SoldierStage.Zoom(pad.RightTrigger * 1.4f * dt); if (pad.LeftTrigger > 0.1f) SoldierStage.Zoom(-pad.LeftTrigger * 1.4f * dt); return false;
        }
        public override void Tick()
        {
            if (!IsOpen) return; if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Close(); return; } SquadKind? k;
            if (Kit.Top == this && !UiInput.Typing && men) { bool over = RectTransformUtility.RectangleContainsScreenPoint(view.rectTransform, Input.mousePosition, null); if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false; if (dragging) SoldierStage.Turn(Input.GetAxisRaw("Mouse X") * 6f); }
            var f = MenuNav.CurrentFocus; if (f != null && f != shown && rows.TryGetValue(f, out k)) { shown = f; Read(k); } if (view.enabled) SoldierStage.Tick(view);
        }
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) { p.Add(new KeyValuePair<string, string>("A", "Choose")); if (men) { p.Add(new KeyValuePair<string, string>("RS|Drag", "Turn")); p.Add(new KeyValuePair<string, string>("LT RT", "Zoom")); } p.Add(new KeyValuePair<string, string>("B", "Back")); }
    }
}
