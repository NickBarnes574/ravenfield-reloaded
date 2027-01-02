// The weapon list (Nick, 29 Dec 2026: "a list of primary weapons; the highlighted weapon shows with the current attachments, and
// you can select or edit it, then RB/LB to the next category"). First step before the deploy menu: categories along the top, the
// weapons of one category by type, the highlighted one as a turning 3D model with four facts. A selects, X opens the workbench
// (WorkbenchScreen) for a gun with parts, the Menu button goes on to the deploy menu. Rules: LoadoutModel.cs. The loadout itself:
// WeaponPicker.Equip. Models: GunStage, LoadoutStand. Opened by itself once per match (Offer), later with Y on the deploy menu.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.GunKitModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class LoadoutScreen : KitScreen
    {
        public static readonly LoadoutScreen Instance = new LoadoutScreen();

        // One line of the list: a type heading or a weapon.
        class Line { public EquipItem Item; public string Name; public bool Heading { get { return Item == null; } } }
        class RowView { public GameObject Go, Card; public Text Title, Meta, Head; public Image Art; }
        class Card { public GameObject Go; public Text Empty; public Image Art, Bar; }
        class Kept { public List<EquipItem> Items; public List<string> Tags; }

        // Reference pixels (1920x1080) of this screen's own layout; the list is wide enough for the long names of Workshop weapons.
        const float ListW = 540f, FactsW = 380f, FactsH = 4 * 40f + Tokens.Space.S, Cap = 40f, StripH = 60f, RowH = 76f, HeadH = 40f, ThumbW = 124f, ThumbH = 60f, CueW = 4f, GlyphW = 48f;
        const float CheckRoom = Tokens.Space.M + Tokens.Metrics.CheckIndicator + Tokens.Space.S;
        const float PreviewWait = 0.12f;                                         // seconds on a weapon before its model is built

        int slot, cur; float off; List<Line> lines = new List<Line>(); float[] tops = new float[1];
        readonly Dictionary<int, Kept> kept = new Dictionary<int, Kept>();
        LoadoutFilter filter; string search = "";

        RectTransform strip, listPanel, rowsBox, viewBox; Text next, caption, count, empty, stageNote, detailName, detailText, detailNote; KitFacts facts; Button find, edit; Image cue, flat; RawImage view;
        readonly RectTransform[] sides = new RectTransform[2]; readonly List<Card> cards = new List<Card>(); readonly List<RowView> rows = new List<RowView>(); readonly Dictionary<GameObject, int> at = new Dictionary<GameObject, int>();

        bool mouseDrives, dragging, wasTop, dirty; Vector3 lastMouse; GameObject asked, seen; float askedUntil, previewAt, lastMove; int streak;
        string previewKey = "", stageKey = "", wantedKey = ""; bool gunUp, standUp;

        public override bool OwnsRightStick { get { return true; } }

        public static void Show(int slot)
        {
            if (!Armory.Host) return;
            var s = Instance; if (s.IsOpen) { s.GoSlot(slot); return; }
            s.who = null; s.forSquad = SquadScreen.Instance.IsOpen; s.tab = Armory.Open && !s.forSquad; s.Start(slot);
        }

        // One of your soldiers (SquadScreen): his main weapon, a secondary on his back and a handgun, from the same list.
        internal static void ShowFor(SquadSoldier soldier) { var s = Instance; if (s.IsOpen) s.Close(); s.who = soldier; s.forSquad = true; s.tab = false; s.Start(0); }

        SquadSoldier who; bool forSquad, tab;                                         // null = you; opened from the squad screen, and back to it; the WEAPONS tab of the armory (Armory.cs)
        void Start(int slot)
        {
            var s = this;
            s.kept.Clear(); s.filter = null; s.search = ""; s.slot = s.SlotList().Contains(slot) ? slot : 0; s.Open();
        }

        List<int> SlotList() { return who != null ? new List<int> { SquadSoldier.Main, SquadSoldier.Back, SquadSoldier.Sidearm } : WeaponPicker.Slots(); }
        // His slots, as yours are numbered: the list and its name come from there.
        int Yours { get { return who != null && slot == SquadSoldier.Back ? LoadoutModel.Back : slot; } }
        Entry InSlot(int i) { return who == null ? WeaponPicker.InSlot(i) : SquadPlan.Chosen(who, i); }
        GunBuild BuildOf(Entry e) { return who == null ? GunKit.BuildOf(e) : SquadPlan.Main(who) == e ? SquadPlan.Parts(who, e) : GunKit.SpecOf(e) != null ? new GunBuild(GunKit.SpecOf(e)) : null; }

        // The first step before you deploy: the squad on a mission you bring one to, else your own weapons.
        internal static void Enter() { if (SquadPlan.Can) SquadScreen.Show(); else Show(0); }

        // Before the first deployment of a match the weapons come first; after a death it is straight to the deploy menu.
        static object offered;
        internal static void Offer()
        {
            var mode = GameModeBase.activeGameMode; if (mode == null || ReferenceEquals(offered, mode)) return;
            if (!Screens.DeployActive || !LoadoutUi.IsOpen() || Kit.AnyOpen || DeployTour.Active || Loading.Covering || IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) return;
            offered = mode; if (LocalPlayer.actor != null && LocalPlayer.actor.dead && DeployCover.IsFirst()) Enter();
        }

        // ---------------------------------------------------------------- building
        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap, m = Tokens.Space.M, top = -(StripH + Tokens.Space.L);
            strip = (RectTransform)Kit.Place(Kit.Child("RF Slots", Body), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -StripH), new Vector2(ListW, 0)).transform;
            var h = strip.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = Tokens.Space.XS; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            sides[0] = Side();
            for (int i = 0; i < 7; i++) { int n = i; cards.Add(SlotCard(() => { var l = SlotList(); if (n < l.Count) GoSlot(l[n]); })); }
            sides[1] = Side();

            var left = Kit.Place(Kit.Child("RF Loadout List", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, top)); KitHousing.Round(left); listPanel = (RectTransform)left.transform;
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), new Vector2(-240, 0)); KitFitLabel.Attach(caption);
            count = Kit.Label(left.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 1), Vector2.one, new Vector2(-240, -Cap), new Vector2(-Tokens.Space.L, 0));
            var box = Kit.Place(Kit.Child("Rows", left.transform), Vector2.zero, Vector2.one, new Vector2(m, m), new Vector2(-m, -Cap)); rowsBox = (RectTransform)box.transform; box.AddComponent<RectMask2D>();
            empty = Kit.Label(rowsBox, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(m, 0), new Vector2(-m, 0)); empty.horizontalOverflow = HorizontalWrapMode.Wrap;
            var c = Kit.Child("RF Scroll cue", left.transform); cue = c.AddComponent<Image>(); cue.sprite = Skin.Pill(); cue.type = Image.Type.Sliced; cue.raycastTarget = false; cue.pixelsPerUnitMultiplier = KitModel.PillMultiplier(CueW); cue.color = Theme.Track;      // as KitScrollCue, for a list that keeps only the rows you see

            // The weapon and its facts share one stage, so nothing stands between them.
            var mid = Kit.Place(Kit.Child("RF Loadout View", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), Vector2.zero); KitHousing.Round(mid);
            float s = Tokens.Space.S; Kit.Img(Kit.Place(Kit.Child("Stage", mid.transform), Vector2.zero, Vector2.one, new Vector2(s, s), new Vector2(-s, -s)), StageLight.Backdrop, false).raycastTarget = false;
            viewBox = (RectTransform)Kit.Place(Kit.Child("View", mid.transform), Vector2.zero, Vector2.one, new Vector2(s, s), new Vector2(-s, -(Tokens.Space.XL + FactsH))).transform;
            view = Kit.Place(Kit.Child("Model", viewBox), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).AddComponent<RawImage>(); view.raycastTarget = false;
            flat = Kit.Place(Kit.Child("Picture", viewBox), new Vector2(0.15f, 0.15f), new Vector2(0.85f, 0.85f), Vector2.zero, Vector2.zero).AddComponent<Image>(); flat.raycastTarget = false; flat.preserveAspect = true;
            stageNote = Kit.Label(viewBox, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // Above the weapon: what it is at the left, its numbers at the right. So the weapon has the whole width to itself.
            float xl = Tokens.Space.XL;
            var names = Column(mid, new Vector2(0, 1), Vector2.one, new Vector2(xl, -(xl + FactsH)), new Vector2(-(FactsW + 2 * xl), -xl)); var numbers = Column(mid, Vector2.one, Vector2.one, new Vector2(-(FactsW + xl), -(xl + FactsH)), new Vector2(-xl, -xl));
            detailName = Para(names, TS.Heading, FontStyle.Bold, Theme.TextPrimary); detailText = Para(names, TS.Secondary, FontStyle.Normal, Theme.TextSecondary); detailNote = Para(names, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            facts = KitControls.FactRows(numbers.transform, 40);

            // For the mouse; on the controller they are Y, X, B and the Menu button.
            edit = Kit.Button(ActionRow, "EDIT PARTS", Kit.Style.Secondary, Edit, 210); find = Kit.Button(ActionRow, "FIND", Kit.Style.Secondary, Find, 130);      // edit first: it comes and goes without moving the others
            next = Kit.Button(ActionRow, "NEXT: DEPLOY", Kit.Style.Primary, () => OnPrimary(), 300).GetComponentInChildren<Text>();
            foreach (var b in ActionRow.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>();      // the highlight stays in the list, also when it is empty
        }

        // The buttons beside the categories: LB and RB, or LT and RT where those change the armory's tab.
        RectTransform Side()
        {
            var b = Kit.Child("RF Side", strip); var le = b.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = GlyphW;
            var h = b.AddComponent<HorizontalLayoutGroup>(); h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            return (RectTransform)b.transform;
        }

        // A category: the picture of what you carry there.
        Card SlotCard(Action click)
        {
            var c = new Card { Go = Kit.Child("RF Slot", strip) }; var le = c.Go.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredWidth = 0f; le.minWidth = 0f;
            Kit.MakeCard(c.Go, Theme.Interactive).onClick.AddListener(() => click()); c.Go.AddComponent<NoNavStop>();      // LB / RB, Tab or a click: never in the way of the list
            c.Art = Kit.Place(Kit.Child("Art", c.Go.transform), Vector2.zero, Vector2.one, new Vector2(4, 8), new Vector2(-4, -4)).AddComponent<Image>(); c.Art.preserveAspect = true; c.Art.raycastTarget = false;
            c.Empty = Kit.Label(c.Go.transform, "Empty", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            c.Bar = Kit.Img(Kit.Place(Kit.Child("Current", c.Go.transform), Vector2.zero, new Vector2(1, 0), new Vector2(Tokens.Space.S, 0), new Vector2(-Tokens.Space.S, 4)), Kit.CurrentMark, false); c.Bar.raycastTarget = false;
            return c;
        }

        // Weapons, soldier, deploy: where you are, and a click to go there. The controller goes on with the Menu button and back with B.
        internal static void Steps(RectTransform row, int here)
        {
            Kit.Tab(row, "WEAPONS", here == 0, () => { if (here == 1) { SoldierScreen.Instance.Close(); Show(0); } });
            if (SoldierScreen.Can) Kit.Tab(row, "SOLDIER", here == 1, () => { if (here == 0) Instance.OnPrimary(); });
            Kit.Tab(row, "DEPLOY", false, () => { if (here == 1) SoldierScreen.Instance.OnPrimary(); else Instance.Close(); });
        }

        static GameObject Column(GameObject on, Vector2 min, Vector2 max, Vector2 from, Vector2 to)
        {
            var c = Kit.Place(Kit.Child("Column", on.transform), min, max, from, to); var v = c.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false; return c;
        }

        internal static Text Para(GameObject on, int size, FontStyle style, Color c)
        {
            var t = Kit.Txt(Kit.Child("Line", on.transform), "", size, style, c, TextAnchor.UpperLeft); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }

        RowView MakeRow()
        {
            var r = new RowView { Go = Kit.Child("RF Line", rowsBox) };
            r.Head = Kit.Label(r.Go.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, Tokens.Space.XS), Vector2.zero);
            r.Card = Kit.Place(Kit.Child("RF Row", r.Go.transform), Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, -Tokens.Metrics.CardGap));      // 4: room for the focus ring, as Kit.VLayout
            Kit.MakeCard(r.Card, Theme.Interactive).onClick.AddListener(() => { int i; if (at.TryGetValue(r.Card, out i)) { cur = i; Pick(); } });
            r.Card.AddComponent<KitRightClick>().action = () => { int i; if (at.TryGetValue(r.Card, out i)) { cur = i; Favorite(); } };
            r.Art = Kit.Place(Kit.Child("Art", r.Card.transform), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(Tokens.Space.S, -ThumbH / 2), new Vector2(Tokens.Space.S + ThumbW, ThumbH / 2)).AddComponent<Image>(); r.Art.preserveAspect = true; r.Art.raycastTarget = false;
            float x = Tokens.Space.S + ThumbW + Tokens.Space.L;
            r.Title = Kit.Label(r.Card.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.46f), Vector2.one, new Vector2(x, 0), new Vector2(-CheckRoom, 0)); KitFitLabel.Attach(r.Title);
            r.Meta = Kit.Label(r.Card.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.46f), new Vector2(x, 0), new Vector2(-CheckRoom, 0)); KitFitLabel.Attach(r.Meta);
            return r;
        }

        // ---------------------------------------------------------------- opening and closing
        public override void OnShown()
        {
            mouseDrives = !UiInput.UsingPad; lastMouse = Input.mousePosition; wasTop = true; stageKey = wantedKey = previewKey = ""; seen = null; dragging = false; view.enabled = false; flat.enabled = false;
            TabRow.gameObject.SetActive(!forSquad); if (tab) Armory.Row(TabRow); else { Kit.Clear(TabRow); Steps(TabRow, 0); foreach (var b in TabRow.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>(); }
            for (int i = 0; i < sides.Length; i++) { Kit.Clear(sides[i]); Kit.Glyph(sides[i], (i == 0 ? "L" : "R") + (tab ? "T" : "B")); }
            KitFitLabel.SetText(next, forSquad || tab ? "DONE" : SoldierScreen.Can ? "NEXT: SOLDIER" : "NEXT: DEPLOY");
            Canvas.ForceUpdateCanvases(); Strip(); Fill(true);
        }

        public override void OnHidden() { StageOff(); kept.Clear(); lines.Clear(); }
        void StageOff() { if (gunUp) GunStage.Close(); if (standUp) LoadoutStand.Close(); gunUp = standUp = false; stageKey = wantedKey = ""; }

        // ---------------------------------------------------------------- the categories
        void GoSlot(int to)
        {
            if (!SlotList().Contains(to)) to = 0;
            if (to != slot) { filter = null; search = ""; }
            slot = to; Strip(); Fill(true);
        }

        void Strip()
        {
            var l = SlotList();
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; bool on = i < l.Count; if (c.Go.activeSelf != on) c.Go.SetActive(on); if (!on) continue;
                bool here = l[i] == slot; var s = Picture(who != null && l[i] == SquadSoldier.Main ? SquadPlan.Main(who) : InSlot(l[i]));
                c.Art.sprite = s; c.Art.enabled = s != null; c.Art.color = Theme.White(here ? 1f : 0.55f); c.Empty.text = who != null ? "Standard" : "Empty"; c.Empty.enabled = s == null; c.Bar.enabled = here;      // 0.55: the other categories step back
            }
            if (tab) { TitleText.text = Armory.Title; SubText.text = Armory.Line; return; }
            TitleText.text = who == null ? "LOADOUT" : SquadPlanModel.Name(who.Kind).ToUpperInvariant(); SubText.text = who == null ? "Choose what you carry" : "Choose what this soldier carries";
        }

        Kept Items()
        {
            int kind = who == null && slot > LoadoutRules.Gear1 && slot <= LoadoutRules.Gear3 ? LoadoutRules.Gear1 : slot; Kept k;       // the three gear slots offer the same
            if (!kept.TryGetValue(kind, out k)) { k = new Kept(); k.Items = WeaponPicker.Items(Yours, out k.Tags); if (who != null) k.Items = k.Items.Where(ForHim).ToList(); kept[kind] = k; }
            var now = InSlot(slot); foreach (var i in k.Items) i.Equipped = i.Nothing ? now == null : ReferenceEquals(i.Ref, now); return k;
        }

        // What a soldier of the squad can use. Launchers belong to the anti-tank soldier's job.
        bool ForHim(EquipItem i) { var e = i.Ref as Entry; return i.Nothing || e != null && e.usableByAi && !i.Restricted && e.type != Entry.LoadoutType.AntiArmor; }
        Sprite Picture(Entry e) { var b = who != null && e != null ? BuildOf(e) : null; return b != null ? GunStage.Picture(b) : WeaponPicker.SpriteOf(e); }

        // ---------------------------------------------------------------- the list
        void Fill(bool toEquipped)
        {
            var was = cur < lines.Count ? lines[cur].Item : null; lines.Clear(); var k = Items(); var f = filter ?? new LoadoutFilter();
            var list = EquipmentQuery.List(k.Items, f.Collection, f.Tag, f.Pack, search, EquipSort.Default, false);
            foreach (var g in LoadoutModel.Groups(list, k.Tags, EquipmentQuery.TypeTags(k.Items), WeaponPicker.CanCustomize))
            {
                if (g.Key.Length > 0) lines.Add(new Line { Name = g.Key.ToUpperInvariant() });
                foreach (var i in g.Value) lines.Add(new Line { Item = i, Name = i.Nothing ? who != null ? "Standard" : "Leave empty" : Plain(i.Name) });
            }
            tops = new float[lines.Count + 1]; for (int i = 0; i < lines.Count; i++) tops[i + 1] = tops[i] + (lines[i].Heading ? HeadH : RowH);
            int n = list.Count(i => !i.Nothing); caption.text = search.Length > 0 ? "\"" + search.ToUpperInvariant() + "\"" : filter != null ? filter.Name.ToUpperInvariant() : LoadoutModel.CategoryName(Yours, who == null && WeaponPicker.Large, who != null || ExtraSlots.Three).ToUpperInvariant(); count.text = n.ToString(); empty.text = n == 0 ? LoadoutModel.Empty(filter, search) : "";
            int to = lines.FindIndex(l => l.Item != null && (toEquipped ? l.Item.Equipped : l.Item == was)); if (to < 0) to = lines.FindIndex(l => l.Item != null && !l.Item.Nothing); cur = Mathf.Max(0, to >= 0 ? to : lines.FindIndex(l => l.Item != null));
            if (toEquipped) off = tops[cur] - rowsBox.rect.height * 0.4f; Rows(cur); dirty = true; Ask();
        }

        // Only the rows you can see exist; they are filled again as the list moves. keep = the line that must stay in view, -1 = none.
        void Rows(int keep)
        {
            float room = rowsBox.rect.height - 8f, all = tops[lines.Count];
            if (keep >= 0 && keep < lines.Count) { off = Mathf.Max(Mathf.Min(off, tops[Mathf.Max(0, keep - 1)]), tops[Mathf.Min(lines.Count - 1, keep + 1) + 1] - room); }      // with its neighbors whole
            off = Mathf.Clamp(off, 0f, Mathf.Max(0f, all - room)); at.Clear(); int used = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (tops[i + 1] <= off || tops[i] >= off + room) continue;
                if (used == rows.Count) rows.Add(MakeRow()); var r = rows[used++]; var l = lines[i]; if (!r.Go.activeSelf) r.Go.SetActive(true);
                Kit.Fill(r.Go, new Vector2(0, 1), Vector2.one, new Vector2(0, off - tops[i + 1] - 4f), new Vector2(0, off - tops[i] - 4f));
                r.Head.enabled = l.Heading; if (r.Card.activeSelf == l.Heading) r.Card.SetActive(!l.Heading); if (l.Heading) { r.Head.text = l.Name; continue; }
                at[r.Card] = i; var it = l.Item; string meta = it.Nothing ? "" : (it.Favorite ? "★  " : "") + (WeaponPicker.CanCustomize(it) ? LoadoutModel.BuildLine(BuildOf(it.Ref as Entry), who == null) : it.Pack == "Vanilla" ? "" : Plain(it.Pack));
                r.Art.sprite = it.Nothing ? null : Picture(it.Ref as Entry); r.Art.enabled = r.Art.sprite != null;
                r.Title.rectTransform.anchorMin = new Vector2(0, meta.Length > 0 ? 0.46f : 0f); r.Title.alignment = meta.Length > 0 ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft;
                KitFitLabel.SetText(r.Title, l.Name); KitFitLabel.SetText(r.Meta, meta);
                Selection.Mark(r.Card, it.Equipped, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.M, 0f));
            }
            for (int i = used; i < rows.Count; i++) if (rows[i].Go.activeSelf) rows[i].Go.SetActive(false);
            cue.enabled = all > room + 1f; if (!cue.enabled) return;
            float size = Mathf.Max(room * room / all, 24f), y = (room - size) * off / (all - room);
            Kit.Fill(cue.gameObject, Vector2.one, Vector2.one, new Vector2(-Tokens.Space.S, -Cap - y - size), new Vector2(-Tokens.Space.S + CueW, -Cap - y));
        }

        // ---------------------------------------------------------------- choosing
        EquipItem Here { get { return cur < lines.Count ? lines[cur].Item : null; } }

        void Pick() { var i = Here; if (i != null && !i.Equipped) EquipIt(i); }

        bool EquipIt(EquipItem i)
        {
            if (who != null)
            {
                if (DeployTour.Refuse("equip a soldier")) return false;
                who.Items[slot] = i.Nothing ? null : PresetStore.ItemOf(i.Ref as Entry); if (slot == SquadSoldier.Main) who.Build = ""; SquadStore.Remember(); Items(); Strip(); Rows(cur); dirty = true; return true;
            }
            int to = WeaponPicker.Equip(slot, i.Ref as Entry); if (to < 0) return false;
            if (to != slot) { slot = to; Toast.Show(Plain(i.Name) + " takes gear slots 4 and 5"); }
            Items(); Strip(); Rows(cur); dirty = true; return true;
        }

        // The workbench for the highlighted gun; confirming there also selects the gun.
        void Edit()
        {
            var i = Here; if (i == null || i.Nothing) return;
            if (!WeaponPicker.CanCustomize(i)) { Toast.Show("No parts to change on this one yet"); return; }
            if (who != null && slot != SquadSoldier.Main) { Toast.Show("Only the main weapon of a squadmate has parts to change"); return; }
            StageOff(); view.enabled = false; var gun = i.Ref as Entry; if (who != null)
            {
                WorkbenchScreen.Show(gun, ok => { if (!IsOpen) return; Items(); Strip(); Rows(cur); dirty = true; Ask(); }, BuildOf(gun), b => { who.Items[SquadSoldier.Main] = PresetStore.ItemOf(gun); who.Build = b.ToString(); SquadStore.Remember(); });
                return;
            }
            WorkbenchScreen.Show(i.Ref as Entry, ok =>
            {
                if (!IsOpen) return; if (ok) { WeaponPicker.Refresh(i); if (!i.Equipped) EquipIt(i); }
                Strip(); Rows(cur); dirty = true; Ask();
            });
        }

        void Favorite()
        {
            var i = Here; if (i == null || i.Nothing) return;
            WeaponPicker.ToggleFavorite(i.Ref as Entry); i.Favorite = WeaponPicker.IsFavorite(i.Ref as Entry); Toast.Show(Plain(i.Name) + (i.Favorite ? " is a favorite" : " is no longer a favorite")); Rows(cur);
        }

        // Search by name, or show only one kind, pack, the favorites or the recent ones.
        void Find()
        {
            var k = Items(); var all = LoadoutModel.Filters(k.Items, k.Tags); int now = search.Length > 0 ? 0 : 1 + Mathf.Max(0, all.FindIndex(f => f.Same(filter)));
            SourcePicker.Show(new[] { "Search by name" }.Concat(all.Select(f => f.Name)).ToList(), new[] { all[0].Count }.Concat(all.Select(f => f.Count)).ToList(), now, i =>
            {
                if (i > 0) { search = ""; filter = i == 1 ? null : all[i - 1]; Fill(true); return; }
                Action<string> set = s => { filter = null; search = (s ?? "").Trim(); Fill(true); }; RenameBox.Show("Search weapons", search, set, 40, set);
            }, "FIND");
        }

        // ---------------------------------------------------------------- focus and input
        GameObject Target() { foreach (var kv in at) if (kv.Value == cur) return kv.Key; return null; }
        void Ask() { var t = Target(); if (Kit.Top != this || t == null) return; asked = t; askedUntil = Time.unscaledTime + 1f; MenuNav.RequestFocus(t); }

        // The mouse moved the highlight (MenuNav does that): follow it.
        void Follow()
        {
            var f = MenuNav.CurrentFocus; int i;
            if (asked != null) { if (f != asked && Time.unscaledTime < askedUntil) return; asked = null; seen = f; return; }
            if (f == null || f == seen) return; seen = f; if (at.TryGetValue(f, out i)) cur = i;
        }

        static bool Over(RectTransform r) { return RectTransformUtility.RectangleContainsScreenPoint(r, Input.mousePosition, null); }

        public override bool OnDirection(Vector2 d)
        {
            mouseDrives = false; int dy = -Mathf.RoundToInt(d.y); if (dy == 0 || lines.Count == 0) return true;
            // Held down, a long list goes by faster.
            streak = Time.unscaledTime - lastMove < 0.2f ? streak + 1 : 0; lastMove = Time.unscaledTime;
            for (int n = streak < 8 ? 1 : streak < 20 ? 2 : 4; n > 0; n--) { int to = LoadoutModel.Next(lines.Count, i => lines[i].Heading, cur, dy); if (to == cur) break; cur = to; }
            Rows(cur); Ask(); return true;
        }

        void Jump(int dir) { mouseDrives = false; int to = LoadoutModel.JumpGroup(lines.Count, i => lines[i].Heading, cur, dir); if (to == cur) return; cur = to; Rows(cur); Ask(); }

        public override bool OnTab(int dir) { if (tab) return Armory.Turn(dir); GoSlot(LoadoutModel.Step(SlotList(), slot, dir)); return true; }
        public override bool OnPrimary() { bool on = !forSquad && !tab && SoldierScreen.Can; Close(); if (on) SoldierScreen.Show(); return true; }

        void Turn(float x, float y) { if (gunUp) GunStage.Turn(x, y); else if (standUp) LoadoutStand.Turn(x, y); }
        void Zoom(float d) { if (gunUp) GunStage.Zoom(d); else if (standUp) LoadoutStand.Zoom(d); }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var s = pad.RightStick; if (s.sqrMagnitude > 0.01f) Turn(-s.x * 160f * Time.unscaledDeltaTime, -s.y * 110f * Time.unscaledDeltaTime);
            int r = UiInput.RegionStep(pad); if (r != 0) { if (tab) GoSlot(LoadoutModel.Step(SlotList(), slot, r)); else Jump(r); return pad.LTPressed || pad.RTPressed; }
            if (pad.Pressed(Btn.X) || !UiInput.Typing && Input.GetKeyDown(KeyCode.X)) Edit();
            else if (pad.Pressed(Btn.Y)) Find();
            else if (pad.Pressed(Btn.RStick)) Favorite();
            else if (pad.Pressed(Btn.Back) && who == null && !Armory.Open) PresetsScreen.Show();
            return false;
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            if (!Armory.Host) { if (WorkbenchScreen.Instance.IsOpen) WorkbenchScreen.Instance.Close(); Close(); return; }
            if (WorkbenchScreen.Instance.IsOpen) { wasTop = false; return; }      // it has the stage
            bool top = Kit.Top == this;
            if (top && !wasTop) { if (!SlotList().Contains(slot)) slot = 0; Strip(); Fill(false); }      // a preset may have changed everything
            wasTop = top;
            if (top)
            {
                if ((Input.mousePosition - lastMouse).sqrMagnitude > 9f) { mouseDrives = true; lastMouse = Input.mousePosition; }
                Follow();
                if (!UiInput.Typing)
                {
                    float wheel = Input.mouseScrollDelta.y; bool over = Over(viewBox);
                    if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false;
                    if (dragging) Turn(Input.GetAxisRaw("Mouse X") * 6f, -Input.GetAxisRaw("Mouse Y") * 5f);
                    if (Mathf.Abs(wheel) > 0.01f) { if (over) Zoom(wheel * 0.12f); else if (Over(listPanel)) { off -= Mathf.Sign(wheel) * RowH * 2f; Rows(-1); mouseDrives = true; int i; if (MenuNav.CurrentFocus != null && at.TryGetValue(MenuNav.CurrentFocus, out i)) cur = i; } }
                }
                bool can = WeaponPicker.CanCustomize(Here); if (edit.gameObject.activeSelf != can) edit.gameObject.SetActive(can);
            }
            Preview();
            if (gunUp) GunStage.Tick(view); else if (standUp) LoadoutStand.Tick(view);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var i = Here; Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v));
            if (i != null && !i.Equipped) add("A", tab ? "Carry this" : "Select"); if (WeaponPicker.CanCustomize(i)) add("X|X", "Edit parts");
            add("LT RT|Q E", tab ? "Category" : "Type"); add("Y|F", "Find"); if (tab) { add("LB RB", "Armory"); add("B", "Back"); return; }
            if (who == null && !Armory.Open) add("View", "Presets"); add("Start", forSquad ? "Done" : SoldierScreen.Can ? "Soldier" : "Deploy menu"); add("B", "Back");
        }

        // ---------------------------------------------------------------- what you see and read
        void Preview()
        {
            var it = Here; bool parts = WeaponPicker.CanCustomize(it); var build = parts ? BuildOf(it.Ref as Entry) : null;
            string weapon = it == null || it.Nothing ? "" : it.Order + it.Name, key = slot + "/" + weapon + "/" + build;
            if (dirty || key != previewKey) { dirty = false; previewKey = key; Read(it, build); }
            // The model comes after a short wait, so running down the list stays smooth.
            string wanted = weapon + "/" + build;
            if (wanted != wantedKey) { wantedKey = wanted; previewAt = Time.unscaledTime + (stageKey.Length == 0 ? 0f : PreviewWait); }
            if (wanted == stageKey || Time.unscaledTime < previewAt) return;
            stageKey = wanted; Stage(it, build);
        }

        void Stage(EquipItem it, GunBuild build)
        {
            bool usual = who != null && slot == SquadSoldier.Main && it != null && it.Nothing; var e = it != null && !it.Nothing ? it.Ref as Entry : usual ? SquadPlan.Main(new SquadSoldier(who.Kind)) : null;      // "Standard" shows what that is
            if (usual && GunKit.SpecOf(e) != null) build = new GunBuild(GunKit.SpecOf(e)); bool model = build != null;
            if (model)
            {
                if (standUp) { LoadoutStand.Close(); standUp = false; }
                if (!gunUp) { Canvas.ForceUpdateCanvases(); GunStage.Open(view, build); gunUp = true; } else GunStage.Set(build, null, true);
            }
            else
            {
                if (gunUp) { GunStage.Close(); gunUp = false; }
                standUp = model = e != null && LoadoutStand.Show(e); if (!model) LoadoutStand.Close(); else view.color = Theme.White();
            }
            view.enabled = model; flat.sprite = model ? null : WeaponPicker.SpriteOf(e); flat.enabled = flat.sprite != null; stageNote.text = e != null || it == null ? "" : who == null ? "This slot stays empty" : "Takes what the army gives";
        }

        static string Shift(string was, string now, int better)
        {
            return was == null ? now : Theme.Rich(Tokens.Colors.TextSecondary) + was + "  ›  </color>" + Theme.Rich(better > 0 ? Tokens.Colors.Success : better < 0 ? Tokens.Colors.Warning : Tokens.Colors.TextPrimary) + now + "</color>";
        }

        static readonly string[] Shown = { "Damage", "Fire rate", "Magazine", "Zoom" }, ShownRocket = { "Direct hit", "Rockets", "Grenades", "Next tube", "Reload", "Zoom" };      // a launcher has either the next tube or a reload (RocketFacts)

        // The four numbers that matter for choosing; the workbench has all of them.
        void Read(EquipItem it, GunBuild build)
        {
            var l = new List<KeyValuePair<string, string>>(); string note = "";
            if (it != null && !it.Nothing)
            {
                if (build != null) PartFacts(l, it.Ref as Entry, build, build); else foreach (var f in EquipmentQuery.Facts(it)) l.Add(f);
                var keys = l.Any(f => f.Key == ShownRocket[0]) ? ShownRocket : Shown; if (l.Any(f => keys.Contains(f.Key))) l = l.Where(f => keys.Contains(f.Key)).ToList(); else l = l.Take(Shown.Length).ToList();
                note = it.Equipped || who != null ? "" : WeaponPicker.EffectLine(slot, it.Ref as Entry);
            }
            detailName.text = it == null ? "" : it.Nothing ? who != null ? "Standard" : "Nothing" : Plain(it.Name); detailText.text = it == null || it.Nothing ? "" : build != null ? M.Describe(build) : string.Join("  ·  ", it.Tags.ToArray()) + (it.Pack == "Vanilla" ? "" : "\n" + Plain(it.Pack));      // the pack on its own line: a long one would leave the dot behind
            facts.Set(l); detailNote.text = note; detailNote.color = Theme.Warning;
        }

        // Some Workshop weapons color their names, too dark to read here.
        internal static string Plain(string s) { return System.Text.RegularExpressions.Regex.Replace(GunKit.Called(s ?? ""), "</?(color|size|b|i)[^>]*>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
        static string Percent(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

        // A gun with parts: every number a part can change, before and after.
        internal static void PartFacts(List<KeyValuePair<string, string>> l, Entry e, GunBuild was, GunBuild now)
        {
            var c = now.Gun.Shots; var it = WeaponPicker.ToItem(e, 0); var a = was.Stats(); var b = now.Stats();
            Action<string, string> plain = (k, v) => l.Add(new KeyValuePair<string, string>(k, v));
            Action<string, string, string, float> row = (k, x, y, better) => plain(k, Shift(x == y ? null : x, y, better > 0f ? 1 : better < 0f ? -1 : 0));
            Func<GunStats, int> rounds = s => s.Rounds > 0 ? s.Rounds : c.Rounds; Func<GunStats, float> reload = s => c.Reload * s.Reload, raise = s => Mathf.Max(0.3f, c.Raise + s.Raise), speed = s => Mathf.Round(c.Speed * s.Speed);
            Func<float, string, string> num = (v, unit) => v.ToString("0.0#", CultureInfo.InvariantCulture) + unit;
            if (now.Gun.Rocket != null) { RocketFacts(plain, row, was, now, a, b); return; }
            plain("Damage", EquipmentQuery.DamageText(it)); Func<GunStats, float> full = s => s.Quiet && !now.Gun.Silent ? Mathf.Min(c.Full, SilencerModel.NearRange) : c.Full;
            row("Full damage up to", full(a).ToString("0", CultureInfo.InvariantCulture) + " m", full(b).ToString("0", CultureInfo.InvariantCulture) + " m", full(b) - full(a));
            float far = c.Far < 100f ? 50f : 100f; Func<GunStats, float> at = s => c.Damage * c.At(far) * (s.Quiet && !now.Gun.Silent ? SilencerModel.DamageAt(far) : 1f);
            string each = c.Pellets > 1 ? " × " + c.Pellets : ""; row(far == 100f ? "Damage at 100 m" : "Damage at 50 m", Mathf.Round(at(a)).ToString("0", CultureInfo.InvariantCulture) + each, Mathf.Round(at(b)).ToString("0", CultureInfo.InvariantCulture) + each, at(b) - at(a));
            plain("Fire rate", EquipmentQuery.FireRateText(it));
            row("Bullet speed", speed(a).ToString("0", CultureInfo.InvariantCulture) + " m/s", speed(b).ToString("0", CultureInfo.InvariantCulture) + " m/s", speed(b) - speed(a));
            row("Magazine", rounds(a) + " rounds", rounds(b) + " rounds", rounds(b) - rounds(a));
            if (a.Spare != 0 || b.Spare != 0) row("Spare ammo", c.Spare + a.Spare + " rounds", c.Spare + b.Spare + " rounds", b.Spare - a.Spare);
            if (c.Each > 0f) row("Each shell you load", num(c.Each * a.Reload, " s"), num(c.Each * b.Reload, " s"), a.Reload - b.Reload);
            else row("Reload", num(reload(a), " s"), num(reload(b), " s"), reload(a) - reload(b));
            row("Zoom", M.ZoomText(a.Zoom), M.ZoomText(b.Zoom), b.Zoom[b.Zoom.Length - 1] - a.Zoom[a.Zoom.Length - 1]);
            row("Time to raise", num(raise(a), " s"), num(raise(b), " s"), raise(a) - raise(b));
            row("Recoil", Percent(a.Recoil), Percent(b.Recoil), a.Recoil - b.Recoil);
            row("Recoil lying down", Percent(a.Recoil * a.Prone), Percent(b.Recoil * b.Prone), a.Recoil * a.Prone - b.Recoil * b.Prone);
            row("Spread from the hip", Percent(a.Hip), Percent(b.Hip), a.Hip - b.Hip);
            row("Spread aiming", Percent(a.Aim), Percent(b.Aim), a.Aim - b.Aim);
            row("Shots", a.Quiet ? "Silenced" : "Loud", b.Quiet ? "Silenced" : "Loud", a.Quiet == b.Quiet ? 0f : b.Quiet ? 1f : -1f);
        }

        // A launcher: what it does to a vehicle and around it, in place of range, bullet speed and spread.
        static void RocketFacts(Action<string, string> plain, Action<string, string, string, float> row, GunBuild was, GunBuild now, GunStats a, GunStats b)
        {
            var c = now.Gun.Shots; GunRocket r = now.Gun.Rocket, x = was.Rocket, y = now.Rocket; Func<float, string> num = v => v.ToString("0.0#", CultureInfo.InvariantCulture) + " s", whole = v => v.ToString("0", CultureInfo.InvariantCulture); Func<GunStats, float> raise = s => Mathf.Max(0.3f, c.Raise + s.Raise);
            Func<GunRocket, float> kill = v => v.Kill > 0f ? v.Kill : BlastModel.RocketKill;
            Func<GunRocket, string> blast = v => v.Blast > 0f ? whole(v.Blast) + ", up to " + whole(v.BlastRange) + " m" : "Only smoke", deadly = v => v.Blast > 0f ? "up to " + whole(kill(v)) + " m" : "No";
            row("Direct hit", whole(was.Direct), whole(now.Direct), now.Direct - was.Direct); row("Blast", blast(x), blast(y), y.Blast * y.BlastRange - x.Blast * x.BlastRange);
            row("Deadly for soldiers", deadly(x), deadly(y), (y.Blast > 0f ? kill(y) : 0f) - (x.Blast > 0f ? kill(x) : 0f)); row(r.Drum ? "Grenade speed" : "Rocket speed", whole(c.Speed * a.Speed) + " m/s", whole(c.Speed * b.Speed) + " m/s", b.Speed - a.Speed); plain("Sights set for", whole(r.Zero) + " m");
            if (r.Drum) plain("Each grenade you load", num(DrumLoad.Each)); row(r.Drum ? "Grenades" : "Rockets", c.Rounds + " + " + (c.Spare + a.Spare), c.Rounds + " + " + (c.Spare + b.Spare), b.Spare - a.Spare); row(r.Thrown ? "Next tube" : "Reload", num(c.Reload * a.Reload), num(c.Reload * b.Reload), a.Reload - b.Reload);
            row("Zoom", M.ZoomText(a.Zoom), M.ZoomText(b.Zoom), b.Zoom[b.Zoom.Length - 1] - a.Zoom[a.Zoom.Length - 1]); row("Time to raise", num(raise(a)), num(raise(b)), raise(a) - raise(b));
        }

        // ---------------------------------------------------------------- review pictures (DeployTour, tools/loadout_lab)
        internal void TourState(string state)
        {
            mouseDrives = false; int gun = lines.FindIndex(l => WeaponPicker.CanCustomize(l.Item));
            switch (state)
            {
                case "search": search = "gun"; Fill(true); break;
                case "empty": search = "zzz"; Fill(true); break;
                case "filter": Find(); break;
                case "attachments": case "part": case "paint": case "builds":
                    if (gun < 0) return; cur = gun; Rows(cur); Ask(); Edit(); WorkbenchScreen.Instance.TourState(state); break;      // the tour never confirms
            }
        }
        internal bool TourWeapon(string name) { mouseDrives = false; int i = lines.FindIndex(l => l.Item != null && l.Item.Name == name); if (i < 0) return false; cur = i; Rows(cur); Ask(); return true; }
    }
}
