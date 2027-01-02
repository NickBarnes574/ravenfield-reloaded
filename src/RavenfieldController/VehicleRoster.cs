// UX-V01b-2..4 (Nick 14 Dec): the army VEHICLES workspace, the shared vehicle browser in ASSIGN context, and the
// copy-roster preview. Native model: every slot is a pool of vehicles with rarity tiers (VehicleQuery, audit sec 2).
// - VehicleRoster (inside TeamEditor's VEHICLES tab): 14 persistent slot cards in native groups, re-bound in place
//   (no rebuild on navigation). A = change vehicle (browser), X = manage pool, View = more, Y = other army (slot kept,
//   handled by TeamEditor), LB/RB stay the editor tabs. Focus returns to the slot after every browser / menu.
// - VehicleBrowser (KitScreen): EquipmentList + VehicleSource. ASSIGN: A replaces the pool with that vehicle
//   (single or empty pool at once, mixed pool after a confirm). ADD TO MIX: A adds it at Common. R3 favorite,
//   X search, Y source, LT sort, LB/RB vehicle type, View = more (add to mix, show locked). B cancels: no change.
// - CopyRosterDialog: before/after per slot, explicit destination, optional turrets, Cancel / Copy.
// Every change goes into GameManager.gameInfo.team[t] like the rest of the team editor (same owner, same dirty flag).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class VehicleRoster
    {
        readonly KitScreen host;
        readonly Action<int> dirty;           // team index -> the editor's Dirty for that team
        int team, slot;
        const float CardW = 300f, CardH = 112f, ThumbW = 96f, PanelW = 530f;   // reference px; cards narrow at 16:10 (FitGrid); square thumb (card height - 16)

        class Card { public GameObject go; public Image pic, back; public Text slotName, vehicle, line; public VehicleSlotDef def; public GameObject mainPrefab; }
        readonly List<Card> cards = new List<Card>();
        readonly Dictionary<GameObject, int> cardIndex = new Dictionary<GameObject, int>();
        RectTransform armyRow;
        Text pSlot, pLine, pPool, pNote;
        Image pArt, pBack; GameObject pArtBox;
        Button changeBtn, manageBtn, mixBtn;
        int shownSlot = -1;
        readonly List<GridLayoutGroup> grids = new List<GridLayoutGroup>();
        RectTransform gridArea; float gridWidth = -1f;
        bool refocus;

        public VehicleRoster(KitScreen host, Transform page, Action<int> dirty)
        {
            this.host = host; this.dirty = dirty;
            // Army chips (Y switches, like the rest of the team editor).
            var ar = Kit.Child("RF Roster Armies", page);
            Kit.Fill(ar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), new Vector2(-(PanelW + Tokens.Metrics.ColumnGap), 0));
            var hl = ar.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            armyRow = (RectTransform)ar.transform;

            var left = Kit.Child("RF Roster", page);
            Kit.Fill(left, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-(PanelW + Tokens.Metrics.ColumnGap), -(48 + Tokens.Space.M)));
            var content = Kit.VScroll(left.transform, "Groups", out var sr);
            gridArea = (RectTransform)left.transform;
            Kit.Fill(sr.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.VLayout(content, Tokens.Space.S, 0);
            string group = null; RectTransform grid = null;
            foreach (var def in VehicleCatalog.Slots)
            {
                if (def.Group != group)
                {
                    group = def.Group;
                    var cap = Kit.Child("Caption " + group, content);
                    cap.AddComponent<LayoutElement>().preferredHeight = 30;
                    Kit.Txt(cap, group, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft).rectTransform.offsetMin = new Vector2(4, 4);
                    var g = Kit.Child("Grid " + group, content);
                    grid = (RectTransform)g.transform;
                    var gl = Kit.Grid(grid, new Vector2(CardW, CardH), Tokens.Metrics.CardGap);
                    gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
                    grids.Add(gl);
                    var fit = g.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }
                cards.Add(MakeCard(grid, def));
            }
            BuildPanel(page);
            VehicleArt.Ready += p => { if (host.IsOpen) foreach (var c in cards) if (c.mainPrefab == p) BindCard(c); if (p != null && shownSlot >= 0 && cards[shownSlot].mainPrefab == p) shownSlot = -1; };
        }

        Card MakeCard(RectTransform grid, VehicleSlotDef def)
        {
            var c = new Card { def = def };
            var go = c.go = Kit.Child("RF Roster " + def.Name, grid);
            var b = Kit.MakeCard(go, Theme.Interactive);
            int idx = cards.Count;
            b.onClick.AddListener(() => { slot = idx; OpenBrowser(VehicleBrowser.Mode.Assign); });
            go.AddComponent<KitRightClick>().action = () => { slot = idx; ManagePool(); };
            cardIndex[go] = idx;
            var th = Kit.Child("Thumb", go.transform);
            Kit.Fill(th, new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 8), new Vector2(8 + ThumbW, -8));
            c.back = Kit.Img(th, Theme.Thumbnail, true); c.back.raycastTarget = false;
            var pic = Kit.Child("Pic", th.transform);
            Kit.Fill(pic, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            c.pic = Kit.Img(pic, Theme.White(), false); c.pic.preserveAspect = true; c.pic.raycastTarget = false;
            float x = 8 + ThumbW + Tokens.Space.M;
            c.slotName = Kit.Label(go.transform, def.Name.ToUpperInvariant(), TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, -34), new Vector2(-8, -8));
            KitFitLabel.Attach(c.slotName);
            c.vehicle = Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(x, -18), new Vector2(-8, 16));
            KitFitLabel.Attach(c.vehicle);
            c.line = Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(x, 8), new Vector2(-8, 36));
            KitFitLabel.Attach(c.line);
            return c;
        }

        void BuildPanel(Transform page)
        {
            var dp = Kit.Child("RF Roster Details", page);
            Kit.Fill(dp, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-PanelW, 0), Vector2.zero);
            KitHousing.Round(dp);
            var col = Kit.Child("Column", dp.transform);
            float pad = Tokens.Space.XL;
            Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.XS;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            Line(col, "FOCUSED SLOT", 26, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary);
            pSlot = Line(col, "", 40, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            pArtBox = Kit.Child("Art", col.transform);
            var ale = pArtBox.AddComponent<LayoutElement>(); ale.preferredHeight = 200; ale.minHeight = 160;
            ale.flexibleHeight = 1;   // 0.85.0.104 (Nick): the picture takes the spare height above the buttons
            pBack = Kit.Img(pArtBox, Theme.Thumbnail, true);
            var im = Kit.Child("Sprite", pArtBox.transform);
            Kit.Fill(im, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            pArt = Kit.Img(im, Theme.White(), false); pArt.preserveAspect = true;
            pLine = Line(col, "", 30, TS.Body, FontStyle.Bold, Theme.TextPrimary);
            pPool = Line(col, "", 30, TS.Secondary, FontStyle.Normal, Theme.TextPrimary);
            pPool.supportRichText = true;
            pNote = Line(col, "", 30, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary);
            // 0.85.0.97 shots: a pool list of 3 overlapped the roll note; these two lines take their text's height.
            pPool.GetComponent<LayoutElement>().preferredHeight = -1; pNote.GetComponent<LayoutElement>().preferredHeight = -1;
            Kit.Child("Space", col.transform).AddComponent<LayoutElement>().preferredHeight = Tokens.Space.M;
            changeBtn = Kit.Button(col.transform, "CHANGE VEHICLE", Kit.Style.Primary, () => OpenBrowser(VehicleBrowser.Mode.Assign), 300);
            manageBtn = Kit.Button(col.transform, "MANAGE POOL", Kit.Style.Secondary, ManagePool, 300);
            mixBtn = Kit.Button(col.transform, "ADD TO MIX", Kit.Style.Secondary, () => OpenBrowser(VehicleBrowser.Mode.AddToMix), 300);
        }

        static Text Line(GameObject col, string text, float h, int size, FontStyle style, Color c)
        {
            var go = Kit.Child("Line", col.transform);
            go.AddComponent<LayoutElement>().preferredHeight = h;
            var t = Kit.Txt(go, text, size, style, c, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;   // Truncate draws nothing if a line is taller
            return t;
        }

        // Pool names: two different vehicles with the same display name (the M1 Abrams pack has three) get their
        // prefab name added, so the pool list and menus tell them apart.
        static List<string> Names(List<PoolEntry> pool, List<VehicleInfo> infos)
        {
            var l = new List<string>();
            foreach (var e in pool)
            {
                string n = e.Name;
                if (pool.Count(x => x.Name == e.Name) > 1)
                {
                    var vi = infos.FirstOrDefault(i => VehicleCatalog.Key(i) == e.Key);
                    if (vi != null && vi.prefab != null) n += " (" + vi.prefab.name + ")";
                }
                l.Add(n);
            }
            return l;
        }

        // ---------- showing ----------
        VehicleSlotDef Def => VehicleCatalog.Slots[slot];
        string TeamName(int t) => GameManager.instance.GetTeamName(t);

        public void Show(int t, bool focus)
        {
            team = t;
            Kit.Clear(armyRow);
            for (int i = 0; i < 2; i++) { int idx = i; Kit.Tab(armyRow, TeamName(i), i == team, () => { if (idx != team) SwitchArmy(); }); }
            Kit.Glyph(armyRow, "Y");
            foreach (var c in cards) BindCard(c);
            shownSlot = -1;
            if (focus) FocusSlot();
        }

        public Action SwitchArmy = () => { };      // the editor's SwitchTeam (keeps the tab; roster keeps the slot)

        public void FocusSlot() { if (slot >= 0 && slot < cards.Count) MenuNav.RequestFocus(cards[slot].go); }

        void BindCard(Card c)
        {
            var pool = VehicleCatalog.Pool(team, c.def);
            var infos = VehicleCatalog.PoolInfos(team, c.def);
            var main = VehicleQuery.MainOf(pool);
            var mi = main != null ? infos.FirstOrDefault(i => VehicleCatalog.Key(i) == main.Key) : null;
            c.mainPrefab = VehicleCatalog.Look(mi, team);
            var art = VehicleArt.Thumb(c.mainPrefab);
            if (art == null && c.mainPrefab != null) VehicleArt.Want(c.mainPrefab, false);
            c.pic.sprite = art ?? Icons.Get(c.def.Category);
            c.pic.enabled = c.pic.sprite != null;
            c.pic.color = Theme.White(pool.Count == 0 ? 0.35f : 1f);
            KitFitLabel.SetText(c.vehicle, main != null ? main.Name : "Not assigned");
            c.vehicle.color = main != null ? Theme.TextPrimary : Theme.TextSecondary;
            KitFitLabel.SetText(c.line, pool.Count <= 1 ? (pool.Count == 0 ? "None · maps spawn nothing" : "Only this vehicle") : "Mix of " + pool.Count + " vehicles");
            c.line.color = pool.Count == 0 ? Theme.Danger : Theme.TextSecondary;
        }

        void BindPanel()
        {
            var pool = VehicleCatalog.Pool(team, Def);
            var infos = VehicleCatalog.PoolInfos(team, Def);
            var main = VehicleQuery.MainOf(pool);
            var mi = main != null ? infos.FirstOrDefault(i => VehicleCatalog.Key(i) == main.Key) : null;
            pSlot.text = Def.Name;
            var look = VehicleCatalog.Look(mi, team); var art = look != null ? VehicleArt.Detail(look) : null;
            if (look != null) VehicleArt.Want(look, true);
            pArt.sprite = art ?? Icons.Get(Def.Category);
            pArt.enabled = pArt.sprite != null; pArt.color = Theme.White(pool.Count == 0 ? 0.35f : 1f);
            pBack.enabled = art == null;
            float inset = art == null ? 48f : 0f;   // a category icon stays icon-sized inside the box; a render fills it
            pArt.rectTransform.offsetMin = new Vector2(inset, inset); pArt.rectTransform.offsetMax = new Vector2(-inset, -inset);   // 0.85.0.105 shots: the render has its own backdrop; the box behind it showed as bars (same rule as the browser)
            pLine.text = VehicleQuery.PoolLine(pool);
            pLine.color = pool.Count == 0 ? Theme.Danger : Theme.TextPrimary;
            string sec = Theme.Rich(Tokens.Colors.TextSecondary);
            var names = Names(pool, infos);
            pPool.text = pool.Count == 0 ? sec + "If this slot stays empty, " + TeamName(team) + " gets no " + Def.Name.ToLowerInvariant() + " on any map.</color>"
                : string.Join("\n", pool.Select((e, i) => names[i] + "  " + sec + VehicleQuery.TierName(e.Tier) + "</color>").ToArray());
            var ours = VehicleCatalog.Ours(mi, team); pNote.text = pool.Count != 1 ? VehicleQuery.RollNote : ours == null ? "" : (ours.Length > 1 ? "Our maps: any of " + VehicleLooks.Listed(ours) + ". " : "") + "The game's maps: " + (mi.name ?? mi.prefab.name) + ".";
            manageBtn.interactable = true;
        }

        // ---------- per frame / input ----------
        // 0.85.0.99 shots: at 1280x800 the fourth card of a row was cut off. Cards narrow to keep 4 per row
        // (the labels already shrink to fit); 300 px stays the width where there is room.
        void FitGrid()
        {
            float w = gridArea.rect.width;
            if (Mathf.Abs(w - gridWidth) < 1f || w <= 0f) return;
            gridWidth = w;
            float gap = Tokens.Metrics.CardGap, scrollbar = 24f;   // scrollbar gutter of Kit.VScroll
            float cw = Mathf.Min(CardW, Mathf.Floor((w - scrollbar - 3 * gap) / 4f));
            foreach (var g in grids) g.cellSize = new Vector2(cw, CardH);
        }

        public void Tick()
        {
            FitGrid();
            VehicleArt.Tick();
            var f = MenuNav.CurrentFocus;
            if (f != null && cardIndex.TryGetValue(f, out var i)) slot = i;
            if (slot != shownSlot) { shownSlot = slot; BindPanel(); }
            if (refocus && Kit.Top == host) { refocus = false; FocusSlot(); }
        }

        public bool OnCard(GameObject f) => f != null && cardIndex.ContainsKey(f);

        // 0.85.0.95 run: Right on the last card of a row went up to the IDENTITY tab. Right from a row's last card
        // goes to the slot panel's buttons, Left from a button returns to the slot.
        public bool Direction(GameObject f, Vector2 d)
        {
            if (f == null) return false;
            if (d.x > 0.5f && cardIndex.ContainsKey(f))
            {
                var t = f.transform; int i = t.GetSiblingIndex();
                if (i % 4 == 3 || i == t.parent.childCount - 1) { MenuNav.RequestFocus(changeBtn.gameObject); return true; }
                return false;
            }
            if (d.x < -0.5f && (f == changeBtn.gameObject || f == manageBtn.gameObject || f == mixBtn.gameObject)) { FocusSlot(); return true; }
            return false;
        }

        public void OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) ManagePool();
            else if (pad.Pressed(Btn.Back)) More();
        }

        public void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", OnCard(focus) ? "Change vehicle" : "Select"));
            p.Add(new KeyValuePair<string, string>("X", "Manage pool"));
            p.Add(new KeyValuePair<string, string>("View", "More"));
        }

        // ---------- browser ----------
        void OpenBrowser(VehicleBrowser.Mode mode)
        {
            int s = slot;
            VehicleBrowser.Instance.Show(team, Def, mode, it => Picked(s, mode, it), () => Returned(s));
        }

        void Returned(int s) { slot = s; Refresh(); refocus = true; }

        // true = done (the browser closes); false = stay in the browser (a confirm is open, or nothing to do).
        bool Picked(int s, VehicleBrowser.Mode mode, EquipItem it)
        {
            var vi = it.Ref as VehicleInfo; if (vi == null) return false;
            var def = VehicleCatalog.Slots[s];
            var pool = VehicleCatalog.Pool(team, def);
            if (mode == VehicleBrowser.Mode.AddToMix)
            {
                if (pool.Any(e => e.Key == it.Key)) { Toast.Show(it.Name + " is already in " + def.Name); return false; }
                Add(def, vi, RarityTier.Common);
                VehicleStore.PushRecent(it.Key);
                Toast.Show("Added " + it.Name + " to " + def.Name + " (Common)");
                return true;
            }
            switch (VehicleQuery.Assign(pool, it.Key))
            {
                case AssignKind.Same: Toast.Show(it.Name + " is already the only vehicle in " + def.Name); return true;
                case AssignKind.Direct: Replace(def, vi); VehicleStore.PushRecent(it.Key); Toast.Show(def.Name + ": " + it.Name); return true;
                default:
                    var q = VehicleQuery.ReplaceConfirm(def.Name, pool, it.Name);
                    ActionMenu.Show(q[0], q[1], new List<KeyValuePair<string, Action>>
                    {
                        new KeyValuePair<string, Action>("Cancel", null),
                        new KeyValuePair<string, Action>(q[2], () => { Replace(def, vi); VehicleStore.PushRecent(it.Key); Toast.Show(def.Name + ": " + it.Name); VehicleBrowser.Instance.Done(); }),
                    });
                    return false;
            }
        }

        // ---------- changes (the only writers; all through TeamInfo like the stock screens) ----------
        TeamInfo Info => GameManager.instance.gameInfo.team[team];

        void Remove(VehicleSlotDef d, VehicleInfo v) { if (d.Turret) Info.RemoveTurret(d.T, v); else Info.RemoveVehicle(d.V, v); }
        void Add(VehicleSlotDef d, VehicleInfo v, RarityTier t)
        {
            Remove(d, v);
            if (d.Turret) Info.AddTurret(d.T, t, v); else Info.AddVehicle(d.V, t, v);
            dirty(team);
        }
        void Replace(VehicleSlotDef d, VehicleInfo v)
        {
            foreach (var x in VehicleCatalog.PoolInfos(team, d)) Remove(d, x);
            Add(d, v, RarityTier.Common);
        }
        void Clear(VehicleSlotDef d) { foreach (var x in VehicleCatalog.PoolInfos(team, d)) Remove(d, x); dirty(team); }

        public void Refresh() { foreach (var c in cards) BindCard(c); shownSlot = -1; }

        // ---------- manage pool (D1: mixed pools are first-class) ----------
        void ManagePool()
        {
            var d = Def; int s = slot;
            var pool = VehicleCatalog.Pool(team, d);
            var infos = VehicleCatalog.PoolInfos(team, d);
            var items = new List<KeyValuePair<string, Action>>();
            var names = Names(pool, infos);
            for (int n = 0; n < pool.Count; n++)
            {
                var e = pool[n];
                var vi = infos.FirstOrDefault(i => VehicleCatalog.Key(i) == e.Key);
                if (vi == null) continue;
                var entry = e;
                // 0.85.0.95 run: the tier menu behind a vehicle row was not discoverable; the row says what A does.
                items.Add(new KeyValuePair<string, Action>(names[n] + "  ·  " + VehicleQuery.TierName(e.Tier) + "  ›", () => Member(s, vi, entry, pool.Count)));
            }
            items.Add(new KeyValuePair<string, Action>("Add to mix...", () => { slot = s; OpenBrowser(VehicleBrowser.Mode.AddToMix); }));
            if (pool.Count > 0)
                items.Add(new KeyValuePair<string, Action>("Clear slot", () =>
                {
                    var q = VehicleQuery.ClearConfirm(d.Name, pool.Count, TeamName(team));
                    Ask(q, () => { Clear(d); Toast.Show(d.Name + " cleared"); });
                }));
            items.Add(new KeyValuePair<string, Action>("Done", null));
            ActionMenu.Show(d.Name + "  ·  " + TeamName(team), VehicleQuery.PoolLine(pool) + (pool.Count == 0 ? "" : "\nPick a vehicle to change how common it is, or to remove it.") + (pool.Count > 1 ? "\n" + VehicleQuery.RollNote : ""), items);
            refocus = true;
        }

        void Member(int s, VehicleInfo vi, PoolEntry e, int count)
        {
            var d = VehicleCatalog.Slots[s];
            var items = new List<KeyValuePair<string, Action>>();
            for (int t = 0; t < 3; t++)
            {
                int tier = t;
                items.Add(new KeyValuePair<string, Action>(VehicleQuery.TierName(t) + (t == e.Tier ? "  (now)" : ""), () =>
                {
                    if (tier != e.Tier) { Add(d, vi, (RarityTier)tier); Toast.Show(e.Name + ": " + VehicleQuery.TierName(tier)); }
                    Refresh(); slot = s; ManagePool();
                }));
            }
            items.Add(new KeyValuePair<string, Action>("Remove from slot", () =>
            {
                Action run = () => { Remove(d, vi); dirty(team); Toast.Show("Removed " + e.Name + " from " + d.Name); Refresh(); slot = s; ManagePool(); };
                if (count <= 1) Ask(VehicleQuery.RemoveLastConfirm(d.Name, e.Name, TeamName(team)), run); else run();
            }));
            items.Add(new KeyValuePair<string, Action>("Back", () => { slot = s; ManagePool(); }));
            ActionMenu.Show(e.Name, "How common it is in " + d.Name + ", or remove it.", items);
        }

        void Ask(string[] q, Action run)
        {
            ActionMenu.Show(q[0], q[1], new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", () => { Refresh(); refocus = true; }),
                new KeyValuePair<string, Action>(q[2], () => { run(); Refresh(); refocus = true; }),
            });
        }

        void More()
        {
            int other = 1 - team;
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Manage pool...", ManagePool),
                new KeyValuePair<string, Action>("Add to mix...", () => OpenBrowser(VehicleBrowser.Mode.AddToMix)),
                new KeyValuePair<string, Action>("Copy vehicle roster...", () => CopyRosterDialog.Show(team, other, (from, to, turrets) => { Refresh(); refocus = true; }, () => { refocus = true; })),
                new KeyValuePair<string, Action>("Reset all slots to the official vehicles", () =>
                    Ask(new[] { "Reset all vehicle slots?", "Every vehicle and turret slot of " + TeamName(team) + " goes back to the official vehicles. Names, colors, skins and weapons stay.", "Reset slots" },
                        () => { Info.AddOfficialVehicles(); dirty(team); Toast.Show("Official vehicles restored"); })),
            };
            ActionMenu.Show("Vehicles  ·  " + TeamName(team), items);
            refocus = true;
        }

        // ---------- UX-V01a/b capture tour (developer-only) ----------
        internal int ReviewFocus(int t, string slotName)
        {
            team = t; int i = VehicleCatalog.Slots.FindIndex(x => x.Name == slotName); slot = i < 0 ? 0 : i;
            Show(team, true);
            return cards.Count;
        }
        internal void ReviewManage() => ManagePool();
        internal void ReviewMore() => More();
        internal void ReviewBrowser(VehicleBrowser.Mode mode) => OpenBrowser(mode);
    }

    internal class VehicleBrowser : KitScreen
    {
        public enum Mode { Assign, AddToMix, Spawn, Pick }
        public static readonly VehicleBrowser Instance = new VehicleBrowser();
        internal EquipmentList view;
        Func<EquipItem, bool> picked; Action returned;
        Mode mode; int team; VehicleSlotDef def;
        bool ltWas; int wantFrame;
        Button mixBtn;

        protected override void Build()
        {
            view = new EquipmentList(this, Body, TabRow, VehicleSource.Instance);
            view.SubText = SubText;
            EquipmentList.KeepClearOfToolbar(SubText);
            view.Footnote = "Browsing does not change the army";
            view.OnPick = it => { if (picked != null && picked(it)) Done(); };
            view.OnSecondary = it => ToggleFav(it);
            Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => Close(), 200);
            mixBtn = Kit.Button(ActionRow, "ADD TO MIX", Kit.Style.Secondary, () => { var it = view.Current; if (it != null) PickMix(it); }, 260);
            view.EquipButton = Kit.Button(ActionRow, "ASSIGN", Kit.Style.Primary, () => view.Pick(view.Current), 380);
            VehicleArt.Ready += p =>
            {
                if (!IsOpen || p == null) return;
                foreach (var it in view.Items) if (VehicleCatalog.Look(it) == p) view.RefreshArt(it);
            };
        }

        public void Show(int t, VehicleSlotDef slot, Mode m, Func<EquipItem, bool> onPick, Action onReturn)
        {
            team = t; def = slot; mode = m; picked = onPick; returned = onReturn;
            if (!IsOpen) Open();
            view.SetCaptions("IN THIS SLOT NOW", "This slot"); view.ImpactIsGood = null;
            VehicleSource.Instance.Words.HiddenRule = "locked (View shows them)"; VehicleSource.Instance.Words.ShownRule = "locked (shown dimmed)";
            view.Footnote = "Browsing does not change the army";
            string tn = GameManager.instance.GetTeamName(t);
            // 0.85.0.99 shots: "SELECT VEHICLE / ATTACK HELICOPTER" ran under the toolbar at 1280x800. The slot is the
            // title; the mode is in the subtitle and on the primary button.
            TitleText.text = slot.Name.ToUpperInvariant();
            var pool = VehicleCatalog.Pool(t, slot);
            view.EquipVerb = m == Mode.Assign ? "ASSIGN" : "ADD TO MIX";
            view.BaseContext = tn + "  ·  " + slot.Name + "  ·  " + (m == Mode.Assign ? "Select vehicle: replaces this slot only" : "Add to mix: joins this slot's pool");
            mixBtn.gameObject.SetActive(m == Mode.Assign);
            VehicleSource.Instance.PoolText = VehicleQuery.Short(pool);
            VehicleSource.Instance.ImpactOf = it => Impact(it, pool);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var items = VehicleCatalog.Items(t, slot);
            double itemsMs = sw.Elapsed.TotalMilliseconds;
            view.Load(items, VehicleCatalog.TagOrder(), slot.Name);
            view.LogOpen("vehicle " + slot.Name, itemsMs);
            wantFrame = 0;
        }

        // ---------- UX-V01c SPAWN context (pause > SANDBOX > VEHICLE SPAWNER) ----------
        readonly Dictionary<GameObject, SpawnPlan> plans = new Dictionary<GameObject, SpawnPlan>();

        public void ShowSpawn(Action onReturn) => ShowSpawn(onReturn, null);
        public void ShowSpawn(Action onReturn, string startTag)
        {
            mode = Mode.Spawn; def = null; returned = onReturn; plans.Clear();
            team = LocalPlayer.actor != null ? LocalPlayer.actor.team : 0;
            picked = it => { Confirm(it); return false; };   // the browser stays open behind the confirmation
            if (!IsOpen) Open();
            TitleText.text = "VEHICLE SPAWNER";
            view.EquipVerb = "SPAWN";
            mixBtn.gameObject.SetActive(false);
            view.Footnote = "Spawning never changes your army";
            view.SetCaptions("SPAWNED THIS MATCH", "Spawn location");
            VehicleSource.Instance.Words.HiddenRule = "can't be spawned (View shows them)"; VehicleSource.Instance.Words.ShownRule = "can't be spawned (shown dimmed)";
            VehicleSource.Instance.PoolText = SandboxSpawner.LimitsLine();
            VehicleSource.Instance.ImpactOf = it => { var p = PlanFor(it); return p == null ? "" : p.Ok ? p.Where : p.Reason; };
            view.ImpactIsGood = it => { var p = PlanFor(it); return p != null && p.Ok; };
            SpawnContextLine();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var items = VehicleCatalog.SpawnItems(true);
            double itemsMs = sw.Elapsed.TotalMilliseconds;
            view.Load(items, VehicleCatalog.TagOrder(), startTag);
            view.LogOpen("vehicle spawner", itemsMs);
            wantFrame = 0;
        }

        // ---------- SO-03 PICK context (Spec Ops match settings > VEHICLE DROPS): choose a vehicle, change nothing ----------
        // whyNot: null = can be chosen, else the reason it is shown dimmed. The browser closes on a pick.
        public void ShowPick(string title, string context, Func<EquipItem, string> whyNot, Func<EquipItem, string> impact, Func<EquipItem, bool> onPick, Action onReturn)
        {
            mode = Mode.Pick; def = null; returned = onReturn; picked = onPick; team = 0;
            if (!IsOpen) Open();
            TitleText.text = title;
            view.EquipVerb = "CHOOSE";
            mixBtn.gameObject.SetActive(false);
            view.Footnote = "Choosing a drop never changes your army";
            view.SetCaptions("CHOSEN", "Delivery");
            VehicleSource.Instance.Words.HiddenRule = "can't be dropped (View shows them)"; VehicleSource.Instance.Words.ShownRule = "can't be dropped (shown dimmed)";
            VehicleSource.Instance.PoolText = "";
            VehicleSource.Instance.ImpactOf = it => impact != null ? impact(it) ?? "" : "";
            view.ImpactIsGood = it => it != null && !it.Restricted;
            view.BaseContext = context;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var items = VehicleCatalog.SpawnItems();
            foreach (var it in items)
            {
                if (it.Restricted) continue;
                string why = whyNot != null ? whyNot(it) : null;
                if (why != null) { it.Restricted = true; it.RestrictReason = why; }
            }
            double itemsMs = sw.Elapsed.TotalMilliseconds;
            view.Load(items, VehicleCatalog.TagOrder(), null);
            view.LogOpen("vehicle drop picker", itemsMs);
            wantFrame = 0;
        }

        // Short: the subtitle sits level with the search box since the header strip (27 Dec), so it has to fit beside it.
        // The limits are in the details panel (SPAWNED THIS MATCH) and on the confirmation.
        void SpawnContextLine()
        {
            var c = SandboxSpawner.Context();
            view.BaseContext = "Sandbox  ·  " + (string.IsNullOrEmpty(c.ModeName) ? "Battle" : c.ModeName);
        }

        // Placement preview per vehicle, measured once per opening (the game is paused: nothing moves).
        SpawnPlan PlanFor(EquipItem it)
        {
            var p = (it?.Ref as VehicleInfo)?.prefab;
            if (p == null) return null;
            if (!plans.TryGetValue(p, out var plan)) { plan = SandboxSpawner.Plan(p); plans[p] = plan; }
            return plan;
        }

        // Capture tour: the confirmation for the first listed vehicle of a kind (display only; SPAWN is never pressed).
        internal bool ReviewConfirm(SpawnKind kind, bool blockedFixture)
        {
            foreach (var it in view.Items)
            {
                var p = (it.Ref as VehicleInfo)?.prefab;
                if (p == null || it.Restricted || SandboxSpawner.Kind(p) != kind) continue;
                var plan = PlanFor(it);
                if (blockedFixture) plan = new SpawnPlan { Prefab = p, Kind = kind, Ok = false, Reason = VehicleSpawnModel.NoSpotReason(kind, new[] { "actors" }) + " (capture fixture)" };
                SpawnConfirmDialog.Show(it, plan, v => { });
                return true;
            }
            return false;
        }

        void Confirm(EquipItem it)
        {
            if (it == null || it.Restricted) return;
            var plan = PlanFor(it);
            if (plan == null) return;
            SpawnConfirmDialog.Show(it, plan, v =>
            {
                plans.Clear();   // the world changed (a vehicle stands there now)
                VehicleStore.PushRecent(it.Key);
                VehicleSource.Instance.PoolText = SandboxSpawner.LimitsLine();
                Done();
            });
        }

        string Impact(EquipItem it, List<PoolEntry> pool)
        {
            if (mode == Mode.AddToMix) return pool.Any(e => e.Key == it.Key) ? "Already in this slot" : "Joins " + def.Name + " at Common";
            switch (VehicleQuery.Assign(pool, it.Key))
            {
                case AssignKind.Same: return "Already the only vehicle here";
                case AssignKind.Direct: return pool.Count == 0 ? "Fills the empty slot" : "Replaces " + pool[0].Name;
                default: return "Replaces " + pool.Count + " vehicles (asks first)";
            }
        }

        void PickMix(EquipItem it)
        {
            var keep = mode; mode = Mode.AddToMix;
            var pool = VehicleCatalog.Pool(team, def);
            if (pool.Any(e => e.Key == it.Key)) { Toast.Show(it.Name + " is already in " + def.Name); mode = keep; return; }
            var vi = it.Ref as VehicleInfo;
            if (vi == null || it.Restricted) { mode = keep; return; }
            var ti = GameManager.instance.gameInfo.team[team];
            if (def.Turret) ti.AddTurret(def.T, RarityTier.Common, vi); else ti.AddVehicle(def.V, RarityTier.Common, vi);
            try { InstantActionConfigMenu.SetTeamDirty(team, true); } catch { }
            VehicleStore.PushRecent(it.Key);
            Toast.Show("Added " + it.Name + " to " + def.Name + " (Common)");
            Done();
        }

        void ToggleFav(EquipItem it)
        {
            if (it == null || string.IsNullOrEmpty(it.Key)) return;
            bool on = VehicleStore.ToggleFavorite(it.Key);
            view.SetFavoriteRef(it.Ref, on);
        }

        public void Done() { if (IsOpen) Close(); }

        public override void OnHidden() { VehicleArt.ClearQueue(); var r = returned; returned = null; r?.Invoke(); }

        public override bool OnTab(int dir) { view.CycleTag(dir); return true; }
        public override bool OnPrimary() { var it = view.Focused() ?? view.Current; if (it != null) view.Pick(it); return true; }
        public override bool OnDirection(Vector2 d) => view.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Back)) { More(); return true; }
            return EquipInput.Handle(view, pad, ref ltWas, true);
        }

        void More()
        {
            var it = view.Current;
            var items = new List<KeyValuePair<string, Action>>();
            if (mode == Mode.Spawn) { MoreSpawn(it); return; }
            if (mode == Mode.Assign && it != null) items.Add(new KeyValuePair<string, Action>("Add " + it.Name + " to the mix", () => PickMix(it)));
            if (view.HasRestricted) items.Add(new KeyValuePair<string, Action>(view.ShowingRestricted ? "Hide locked vehicles" : "Show locked vehicles", () => view.ToggleRestricted()));
            items.Add(new KeyValuePair<string, Action>("Search...", () => view.OpenSearch()));
            if (view.HasPacks) items.Add(new KeyValuePair<string, Action>("Choose source...", () => view.CyclePack()));
            ActionMenu.Show("Vehicles" + (def != null ? "  ·  " + def.Name : ""), items);
        }

        void MoreSpawn(EquipItem it)
        {
            var items = new List<KeyValuePair<string, Action>>();
            if (view.HasRestricted) items.Add(new KeyValuePair<string, Action>(view.ShowingRestricted ? "Hide vehicles you can't spawn" : "Show vehicles you can't spawn", () => view.ToggleRestricted()));
            items.Add(new KeyValuePair<string, Action>("Search...", () => view.OpenSearch()));
            if (view.HasPacks) items.Add(new KeyValuePair<string, Action>("Choose source...", () => view.CyclePack()));
            ActionMenu.Show("Vehicle spawner", items);
        }

        public override void Tick()
        {
            if (Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.Q)) view.CycleSort();
            view.Tick();
            // Progressive art: the rows on screen, nearest the top first (the focused row's detail art is asked by the details).
            if (Time.frameCount >= wantFrame)
            {
                wantFrame = Time.frameCount + 10;
                var vis = view.VisibleItems();
                for (int i = vis.Count - 1; i >= 0; i--) { var p = VehicleCatalog.Look(vis[i]); if (p != null && VehicleArt.Thumb(p) == null) VehicleArt.Want(p, false); }
            }
            VehicleArt.Tick();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            EquipInput.Prompts(view, p, mode == Mode.Spawn ? "Spawn" : mode == Mode.Pick ? "Choose" : mode == Mode.Assign ? "Assign" : "Add to mix", false);
            p.Insert(Math.Max(0, p.Count - 1), new KeyValuePair<string, string>("View", "More"));
        }
    }

    // Copy roster (Nick 14 Dec): explicit destination, optional turrets, before/after preview, Cancel / Copy.
    // Only vehicle (and, if chosen, turret) slots of the destination change.
    internal class CopyRosterDialog : KitScreen
    {
        public static readonly CopyRosterDialog Instance = new CopyRosterDialog();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;
        int from, to; bool turrets;
        Action<int, int, bool> done; Action cancelled;
        Text heading, summary; RectTransform rows; Button dirBtn, turretBtn, copyBtn;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1180, 860);
            KitHousing.Round(p);
            heading = Kit.Label(p.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Tokens.Space.XL, -72), new Vector2(-Tokens.Space.XL, -Tokens.Space.L));
            var bar = Kit.Child("Options", p.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Tokens.Space.XL, -136), new Vector2(-Tokens.Space.XL, -84));
            var hl = bar.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.M; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            dirBtn = Kit.Button(bar.transform, "", Kit.Style.Secondary, () => { int t = from; from = to; to = t; Bind(); }, 440);
            turretBtn = Kit.Button(bar.transform, "", Kit.Style.Secondary, () => { turrets = !turrets; Bind(); }, 360);
            var list = Kit.VScroll(p.transform, "Rows", out var sr);
            Kit.Fill(sr.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.XL, 150), new Vector2(-Tokens.Space.XL, -150));
            Kit.VLayout(list, 2, 0);
            rows = list;
            summary = Kit.Label(p.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Tokens.Space.XL, 92), new Vector2(-Tokens.Space.XL, 140));
            summary.horizontalOverflow = HorizontalWrapMode.Wrap;
            var act = Kit.Child("Actions", p.transform);
            Kit.Fill(act, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Tokens.Space.XL, Tokens.Space.L), new Vector2(-Tokens.Space.XL, 80));
            var al = act.AddComponent<HorizontalLayoutGroup>(); al.spacing = Tokens.Space.M; al.childAlignment = TextAnchor.MiddleRight; al.childControlWidth = true; al.childControlHeight = true; al.childForceExpandWidth = false; al.childForceExpandHeight = true;
            Kit.Button(act.transform, "CANCEL", Kit.Style.Secondary, Cancel, 200);
            copyBtn = Kit.Button(act.transform, "COPY", Kit.Style.Primary, Copy, 280);
        }

        public static void Show(int fromTeam, int toTeam, Action<int, int, bool> onDone, Action onCancel)
        {
            var d = Instance;
            d.from = fromTeam; d.to = toTeam; d.turrets = false; d.done = onDone; d.cancelled = onCancel;
            d.Open();
            d.Bind();
            MenuNav.RequestFocus(d.dirBtn.gameObject);
        }

        string N(int t) => GameManager.instance.GetTeamName(t);

        Dictionary<string, IList<PoolEntry>> Pools(int t)
        {
            var d = new Dictionary<string, IList<PoolEntry>>();
            foreach (var s in VehicleCatalog.Slots) d[s.Name] = VehicleCatalog.Pool(t, s);
            return d;
        }

        List<CopyRow> preview;
        void Bind()
        {
            heading.text = "COPY VEHICLE ROSTER";
            dirBtn.GetComponentInChildren<Text>().text = "From " + N(from) + "  →  to " + N(to) + "   (swap)";
            turretBtn.GetComponentInChildren<Text>().text = "Turrets: " + (turrets ? "copy too" : "keep " + N(to) + "'s");
            var names = VehicleCatalog.Slots.Select(s => s.Name).ToList();
            var tset = new HashSet<string>(VehicleCatalog.Slots.Where(s => s.Turret).Select(s => s.Name));
            preview = VehicleQuery.CopyPreview(names, tset, Pools(from), Pools(to), turrets);
            Kit.Clear(rows);
            string sec = Theme.Rich(Tokens.Colors.TextSecondary);
            foreach (var r in preview)
            {
                var go = Kit.Child("Row " + r.Slot, rows);
                go.AddComponent<LayoutElement>().preferredHeight = 40;
                Kit.Img(go, r.Changed ? Theme.Interactive : Theme.Surface, true).raycastTarget = false;
                Kit.Label(go.transform, r.Slot, TS.Secondary, FontStyle.Bold, r.Changed ? Theme.TextPrimary : Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.24f, 1), new Vector2(12, 0), Vector2.zero);
                var t = Kit.Label(go.transform, r.Changed ? sec + r.Before + "</color>  →  " + r.After : sec + r.Before + "  (no change)</color>", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0.24f, 0), new Vector2(1, 1), new Vector2(8, 0), new Vector2(-12, 0));
                t.supportRichText = true; KitFitLabel.Attach(t);
            }
            summary.text = VehicleQuery.CopySummary(preview, N(from), N(to), turrets);
            copyBtn.interactable = preview.Any(r => r.Changed);
        }

        void Copy()
        {
            if (preview == null || !preview.Any(r => r.Changed)) return;
            var src = GameManager.instance.gameInfo.team[from]; var dst = GameManager.instance.gameInfo.team[to];
            foreach (var s in VehicleCatalog.Slots)
            {
                if (s.Turret && !turrets) continue;
                foreach (var v in VehicleCatalog.PoolInfos(to, s)) { if (s.Turret) dst.RemoveTurret(s.T, v); else dst.RemoveVehicle(s.V, v); }
                foreach (RarityTier tier in RarityTierUtils.AllTiers())
                    foreach (var v in (s.Turret ? src.turretSlot[s.T] : src.vehicleSlot[s.V]).GetVehiclesInTier(tier).ToList())
                        if (s.Turret) dst.AddTurret(s.T, tier, v); else dst.AddVehicle(s.V, tier, v);
            }
            try { InstantActionConfigMenu.SetTeamDirty(to, true); } catch { }
            Toast.Show("Copied " + N(from) + "'s vehicles" + (turrets ? " and turrets" : "") + " to " + N(to));
            var cb = done; int f = from, t = to; bool tu = turrets;
            Close();
            cb?.Invoke(f, t, tu);
        }

        void Cancel() { var cb = cancelled; Close(); cb?.Invoke(); }
        public override bool OnBack() { Cancel(); return true; }
        public override bool OnPrimary() { Copy(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("Start", "Copy"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
