// The loadout screen (Nick, 29 Dec 2026: "pick your weapons and attachments, then deploy"). One screen for everything you
// carry, in place of the equipment list (UX-04c) and the separate customize screen: your slots along the top, the weapons
// for the current slot at the left, the weapon as a turning 3D model in the middle with its parts under it, and what it does
// at the right. A equips at once, and the Menu button deploys from anywhere in here. Your own changes only: saved presets
// keep their editor. Rules: LoadoutModel.cs. The loadout itself: WeaponPicker.Equip. Parts: GunKit, GunKitModel.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        enum Area { List, Tiles, Options }
        const int Builds = 9, TileCount = 10;                                    // tiles 0 to 8 are the gun's part slots, 9 the saved builds (one low, wide tile under them)

        // One line of the left panel: a weapon, a part, or a saved build.
        class Line { public EquipItem Item; public GunPart Part; public string Name, Build; public bool Save, Mine; }
        class RowView { public GameObject Go; public Text Title, Meta, Status; public Image Art; public Image[] Colors; }
        class Card { public GameObject Go; public Text Caption, Name; public Image Art, Bar; }
        class Kept { public List<EquipItem> Items; public List<string> Tags; }

        // Reference pixels (1920x1080) of this screen's own layout; the list is wide enough for the long names of Workshop weapons.
        const float ListW = 500f, DetailsW = 480f, Cap = 40f, StripH = 80f, RowH = 60f, TileH = 72f, WideH = 48f, ThumbW = 80f, ThumbH = 44f, CueW = 4f, GlyphW = 56f;
        const float SwatchW = 22f, SwatchH = 26f;
        const float PreviewWait = 0.12f;                                         // seconds on a weapon before its model is built

        int slot; Area area; int tile, optTile = -1; List<int> slots = new List<int>();       // slots: the part slots with a tile now
        List<Line> lines = new List<Line>(); int cur, off, visible = 1, listCur, listOff;
        readonly Dictionary<int, Kept> kept = new Dictionary<int, Kept>();
        LoadoutFilter filter; string search = ""; EquipSort sort = EquipSort.Default;
        GunBuild build; List<KeyValuePair<string, string>> mine = new List<KeyValuePair<string, string>>();

        RectTransform strip, listPanel, rowsBox, viewBox, tilesBox; Text caption, count, empty, stageNote, detailName, detailText, detailNote, searchText, filterText, sortText, deployText;
        readonly List<Card> cards = new List<Card>(); readonly List<RowView> rows = new List<RowView>(); readonly List<Card> tiles = new List<Card>();
        Image cue, flat; RawImage view; KitFacts facts; Button deploy;

        bool mouseDrives, dragging, wasTop, dirty; Vector3 lastMouse; GameObject asked, seen; float askedUntil, previewAt, lastMove; int streak;
        string previewKey = "", stageKey = "", wantedKey = ""; bool gunUp, standUp;
        static string FilePath { get { return Path.Combine(BepInEx.Paths.ConfigPath, "RavenfieldReloaded.gun-builds.txt"); } }

        public override bool OwnsRightStick { get { return true; } }

        public static void Show(int slot)
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) return;
            var s = Instance; if (s.IsOpen) { s.GoSlot(slot); return; }
            s.kept.Clear(); s.filter = null; s.search = ""; s.area = Area.List; s.optTile = -1; s.tile = 0; s.build = GunKit.Build; s.slot = WeaponPicker.Slots().Contains(slot) ? slot : 0;
            try { s.mine = File.Exists(FilePath) ? M.ReadSaved(File.ReadAllText(FilePath)).Select(k => new KeyValuePair<string, string>(k.Key, GunBuild.Parse(k.Value).ToString())).ToList() : new List<KeyValuePair<string, string>>(); } catch (Exception x) { Plugin.Log.LogWarning("[Guns] saved builds: " + x.Message); }
            s.Open();
        }

        // ---------------------------------------------------------------- building
        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap, m = Tokens.Space.M, top = -(StripH + Tokens.Space.L);
            searchText = Control("RF Search", 300, Search); filterText = Control("RF Filter", 280, PickFilter); sortText = Control("RF Sort", 220, NextSort);

            strip = (RectTransform)Kit.Place(Kit.Child("RF Slots", Body), new Vector2(0, 1), Vector2.one, new Vector2(0, -StripH), Vector2.zero).transform;
            var h = strip.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = Tokens.Metrics.CardGap; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            SideGlyph("LB");
            for (int i = 0; i < 7; i++) { int n = i; cards.Add(SlotCard(strip, () => { var l = WeaponPicker.Slots(); if (n < l.Count) GoSlot(l[n]); })); }
            SideGlyph("RB");

            var left = Kit.Place(Kit.Child("RF Loadout List", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, top)); KitHousing.Round(left); listPanel = (RectTransform)left.transform;
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), new Vector2(-120, 0));
            count = Kit.Label(left.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 1), Vector2.one, new Vector2(-120, -Cap), new Vector2(-Tokens.Space.L, 0));
            rowsBox = (RectTransform)Kit.Place(Kit.Child("Rows", left.transform), Vector2.zero, Vector2.one, new Vector2(m, m), new Vector2(-m, -Cap)).transform;
            empty = Kit.Label(rowsBox, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(m, 0), new Vector2(-m, 0)); empty.horizontalOverflow = HorizontalWrapMode.Wrap;
            var c = Kit.Child("RF Scroll cue", left.transform); cue = c.AddComponent<Image>(); cue.sprite = Skin.Pill(); cue.type = Image.Type.Sliced; cue.raycastTarget = false; cue.pixelsPerUnitMultiplier = KitModel.PillMultiplier(CueW); cue.color = Theme.Track;      // as KitScrollCue, for a list that keeps only the rows you see

            var mid = Kit.Place(Kit.Child("RF Loadout View", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), top)); KitHousing.Round(mid);
            viewBox = (RectTransform)Kit.Child("View", mid.transform).transform;
            view = Kit.Place(Kit.Child("Model", viewBox), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).AddComponent<RawImage>(); view.raycastTarget = false;
            flat = Kit.Place(Kit.Child("Picture", viewBox), new Vector2(0.15f, 0.15f), new Vector2(0.85f, 0.85f), Vector2.zero, Vector2.zero).AddComponent<Image>(); flat.raycastTarget = false; flat.preserveAspect = true;
            stageNote = Kit.Label(viewBox, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerCenter, Vector2.zero, new Vector2(1, 0), new Vector2(m, m), new Vector2(-m, m + 28));
            tilesBox = (RectTransform)Kit.Child("RF Parts", mid.transform).transform;
            for (int i = 0; i < TileCount; i++)
            {
                int n = i; var t = SlotCard(tilesBox, () => OpenTile(n)); tiles.Add(t);
                if (i == Builds)
                {
                    Kit.Fill(t.Caption.gameObject, Vector2.zero, new Vector2(0.4f, 1), new Vector2(Tokens.Space.L, 0), Vector2.zero); t.Caption.alignment = TextAnchor.MiddleLeft;
                    Kit.Fill(t.Name.gameObject, new Vector2(0.4f, 0), Vector2.one, Vector2.zero, new Vector2(-Tokens.Space.L, 0)); t.Name.alignment = TextAnchor.MiddleRight;
                }
                t.Caption.text = i < Builds ? M.SlotNames[i].ToUpperInvariant() : "SAVED BUILDS";
            }

            var right = Kit.Place(Kit.Child("RF Loadout Details", Body), new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), new Vector2(0, top)); KitHousing.Round(right);
            var colm = Kit.Child("Column", right.transform); float pad = Tokens.Space.XL; Kit.Fill(colm, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -Tokens.Space.L));
            var v = colm.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            detailName = Para(colm, 0, TS.Heading, FontStyle.Bold, Theme.TextPrimary); detailText = Para(colm, 0, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            facts = KitControls.FactRows(colm.transform, 36);                    // 36: a gun with parts has eleven facts
            detailNote = Para(colm, 0, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);

            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, MouseBack, 160);
            deploy = Kit.Button(ActionRow, "DEPLOY", Kit.Style.Primary, () => Deploy(), 340); deployText = deploy.GetComponentInChildren<Text>();
            foreach (var b in ActionRow.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>();
        }

        // Search, filter and sort: a click, or their own button on the controller, so the highlight never has to go up there.
        Text Control(string name, float width, Action click)
        {
            var go = Kit.Child(name, TabRow); var le = go.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = width; go.AddComponent<NoNavStop>();
            Kit.MakeCard(go, Theme.Surface).onClick.AddListener(() => click());
            var t = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L, 0), new Vector2(-Tokens.Space.M, 0)); KitFitLabel.Attach(t); return t;
        }

        void SideGlyph(string key)
        {
            var b = Kit.Child("RF " + key, strip); var le = b.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = GlyphW;
            var h = b.AddComponent<HorizontalLayoutGroup>(); h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            Kit.Glyph((RectTransform)b.transform, key);
        }

        static Card SlotCard(Transform on, Action click)
        {
            var c = new Card { Go = Kit.Child("RF Slot", on) }; float l = Tokens.Space.L, half = 0.6f; bool part = !(on.GetComponent<HorizontalLayoutGroup>() != null);
            var le = c.Go.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredWidth = 0f; le.minWidth = 0f;
            Kit.MakeCard(c.Go, Theme.Interactive).onClick.AddListener(() => click());
            float right = part ? -l : -(ThumbW + Tokens.Space.S);
            c.Caption = Kit.Label(c.Go.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, half), Vector2.one, new Vector2(l, 0), new Vector2(right, -Tokens.Space.XS));
            c.Name = Kit.Label(c.Go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, half), new Vector2(l, Tokens.Space.XS), new Vector2(right, 0)); KitFitLabel.Attach(c.Name);      // tall enough for two lines
            if (part) return c;
            c.Go.AddComponent<NoNavStop>();                                     // LB / RB, Tab or a click: never in the way of the list
            c.Art = Thumb(c.Go.transform, Tokens.Space.S);
            var bar = Kit.Place(Kit.Child("Current", c.Go.transform), Vector2.zero, new Vector2(1, 0), new Vector2(l, 0), new Vector2(-l, 4)); c.Bar = Kit.Img(bar, Kit.CurrentMark, false); c.Bar.raycastTarget = false;
            return c;
        }

        static Image Thumb(Transform on, float right)
        {
// Every picture on the same dark box: some weapons bring one of their own, some have none.
            var box = Kit.Place(Kit.Child("Art Box", on), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-ThumbW - right, -ThumbH / 2), new Vector2(-right, ThumbH / 2)); Kit.Img(box, Theme.Thumbnail, true).raycastTarget = false;
            var i = Kit.Place(Kit.Child("Art", box.transform), Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3)).AddComponent<Image>(); i.preserveAspect = true; i.raycastTarget = false; return i;
        }
        static void Art(Image i, Sprite s)
        {
            i.sprite = s; var box = i.transform.parent.gameObject; if (box.activeSelf != (s != null)) box.SetActive(s != null);
        }

        static Text Para(GameObject on, float min, int size, FontStyle style, Color c)
        {
            var t = Kit.Txt(Kit.Child("Line", on.transform), "", size, style, c, TextAnchor.UpperLeft); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }

        RowView MakeRow(int i)
        {
            var r = new RowView { Go = Kit.Child("RF Row", rowsBox) }; float step = RowH + Tokens.Metrics.CardGap;
            Kit.Fill(r.Go, new Vector2(0, 1), Vector2.one, new Vector2(4, -4 - i * step - RowH), new Vector2(-4, -4 - i * step));      // 4: room for the focus ring, as Kit.VLayout
            Kit.MakeCard(r.Go, Theme.Interactive).onClick.AddListener(() => { if (off + i < lines.Count) { cur = off + i; Pick(lines[cur]); } });
            r.Go.AddComponent<KitRightClick>().action = () => { if (off + i < lines.Count) { cur = off + i; Extra(lines[cur]); } };
            r.Title = Kit.Label(r.Go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.42f), Vector2.one, new Vector2(Tokens.Space.L, 0), Vector2.zero); KitFitLabel.Attach(r.Title);
            r.Meta = Kit.Label(r.Go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.42f), new Vector2(Tokens.Space.L, 0), Vector2.zero); KitFitLabel.Attach(r.Meta);
            r.Status = Kit.Label(r.Go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-170, 0), new Vector2(-CheckRoom, 0));
            r.Art = Thumb(r.Go.transform, CheckRoom); r.Colors = new Image[4];
            for (int k = 0; k < r.Colors.Length; k++) { var s = Kit.Child("Color", r.Go.transform); Kit.Fill(s, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-CheckRoom - SwatchW * (r.Colors.Length - k), -SwatchH / 2), new Vector2(-CheckRoom - SwatchW * (r.Colors.Length - k - 1), SwatchH / 2)); r.Colors[k] = Kit.Img(s, Theme.Clear, false); r.Colors[k].raycastTarget = false; }
            return r;
        }
        const float CheckRoom = Tokens.Space.M + Tokens.Metrics.CheckIndicator + Tokens.Space.S;

        // ---------------------------------------------------------------- opening and closing
        public override void OnShown()
        {
            mouseDrives = !UiInput.UsingPad; lastMouse = Input.mousePosition; wasTop = true; stageKey = wantedKey = previewKey = ""; seen = null; dragging = false; view.enabled = false; flat.enabled = false;
            Canvas.ForceUpdateCanvases(); Strip(); Fill(true); Controls();
        }

        public override void OnHidden() { StageOff(); kept.Clear(); lines.Clear(); }
        void StageOff() { if (gunUp) GunStage.Close(); if (standUp) LoadoutStand.Close(); gunUp = standUp = false; stageKey = ""; }

        void Deploy()
        {
            if (DeployTour.Refuse("deploy")) return;
            Close();
            if (!Screens.DeployStart(true) && LoadoutUi.instance != null && LoadoutUi.IsOpen()) LoadoutUi.instance.OnDeployClick();
        }

        // ---------------------------------------------------------------- the slots
        void GoSlot(int to)
        {
            if (!WeaponPicker.Slots().Contains(to)) to = 0;
            if (to != slot) { filter = null; search = ""; }
            slot = to; area = Area.List; optTile = -1; Strip(); Fill(true); Controls();
        }

        void Strip()
        {
            var l = WeaponPicker.Slots(); bool large = WeaponPicker.Large;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; bool on = i < l.Count; if (c.Go.activeSelf != on) c.Go.SetActive(on); if (!on) continue;
                var e = WeaponPicker.InSlot(l[i]); bool here = l[i] == slot;
                c.Caption.text = LoadoutModel.SlotName(l[i], large); c.Caption.color = here ? Theme.TextPrimary : Theme.TextSecondary; KitFitLabel.SetText(c.Name, e != null ? Plain(e.name) : "Nothing"); c.Name.color = e != null ? Theme.TextPrimary : Theme.TextSecondary;
                Art(c.Art, WeaponPicker.SpriteOf(e)); c.Bar.enabled = here;
            }
            TitleText.text = "LOADOUT"; string team = ""; try { team = GameManager.instance.GetTeamName(GameManager.PlayerTeam()).ToUpperInvariant(); } catch { }
            SubText.text = team.Length > 0 ? "Pick your weapons for " + team + ", then deploy" : "Pick your weapons, then deploy";
        }

        Kept Items()
        {
            int kind = slot > LoadoutRules.Gear1 && slot <= LoadoutRules.Gear3 ? LoadoutRules.Gear1 : slot; Kept k;       // the three gear slots offer the same
            if (!kept.TryGetValue(kind, out k)) { k = new Kept(); k.Items = WeaponPicker.Items(slot, out k.Tags); kept[kind] = k; }
            var now = WeaponPicker.InSlot(slot); foreach (var i in k.Items) i.Equipped = i.Nothing ? now == null : ReferenceEquals(i.Ref, now); return k;
        }

        EquipItem Equipped() { return Items().Items.FirstOrDefault(i => i.Equipped); }

        // ---------------------------------------------------------------- the left panel
        void Fill(bool toEquipped)
        {
            lines.Clear();
            if (optTile < 0)
            {
                var k = Items(); var f = filter ?? new LoadoutFilter();
                foreach (var i in EquipmentQuery.List(k.Items, f.Collection, f.Tag, f.Pack, search, sort, false)) lines.Add(new Line { Item = i, Name = i.Nothing ? "Nothing" : Plain(i.Name) });
                caption.text = LoadoutModel.ListTitle(slot); int n = lines.Count(l => !l.Item.Nothing); count.text = n.ToString(); empty.text = lines.Count == 0 || n == 0 && lines.Count <= 1 && (search.Length > 0 || filter != null && !filter.Any) ? LoadoutModel.Empty(filter, search) : "";
            }
            else
            {
                empty.text = count.text = "";
                if (optTile == Builds)
                {
                    caption.text = "SAVED BUILDS"; lines.Add(new Line { Save = true, Name = "Save this build" });
                    foreach (var k in M.SavedFor(build.Gun, mine)) lines.Add(new Line { Name = k.Key, Build = k.Value, Mine = true });
                    foreach (var k in M.ReadyFor(build.Gun)) lines.Add(new Line { Name = k.Key, Build = k.Value });
                }
                else { caption.text = M.SlotNames[optTile].ToUpperInvariant(); foreach (var p in build.Gun.Parts((GunSlot)optTile)) lines.Add(new Line { Part = p, Name = p.Name }); }
            }
            if (toEquipped) { cur = Mathf.Max(0, lines.FindIndex(On)); if (lines.Count > 0 && !On(lines[cur])) cur = lines[0].Item != null && lines[0].Item.Nothing && lines.Count > 1 ? 1 : 0; off = Mathf.Max(0, cur - visible / 2); }
            cur = Mathf.Clamp(cur, 0, Mathf.Max(0, lines.Count - 1)); Rows(cur); Tiles(); dirty = true; Ask();
        }

        bool On(Line l) { return l.Item != null ? l.Item.Equipped : l.Part != null ? build[l.Part.Slot] == l.Part.Id : l.Build != null && l.Build == build.ToString(); }

        // Only the rows you can see exist; they are filled again as the list moves. keep = the line that must stay in view, -1 = none.
        void Rows(int keep)
        {
            float step = RowH + Tokens.Metrics.CardGap; visible = Mathf.Max(1, Mathf.FloorToInt((rowsBox.rect.height - 8f + Tokens.Metrics.CardGap) / step));
            while (rows.Count < visible) rows.Add(MakeRow(rows.Count));
            var v = ListView.Make(lines.Count, visible, off, keep); off = v.Offset;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; bool on = i < visible && off + i < lines.Count; if (r.Go.activeSelf != on) r.Go.SetActive(on); if (!on) continue;
                var l = lines[off + i]; var it = l.Item; string meta = it != null ? (it.Nothing ? "Leave this slot empty" : (it.Favorite ? "★ " : "") + Plain(it.Pack)) : l.Mine ? "Yours" : l.Build != null ? "Ready made" : "";
                var art = it != null && !it.Nothing ? WeaponPicker.SpriteOf(it.Ref as Entry) : null; Art(r.Art, art); r.Status.text = l.Part != null ? l.Part.Short : "";
                var paint = l.Part == null ? new Color[0] : l.Part.Slot == GunSlot.Paint ? GunKit.Colors(l.Part.Id, build) : l.Part.Slot == GunSlot.MagazineColor ? GunKit.MagazineColors(l.Part.Id, build) : new Color[0];
                for (int k = 0; k < r.Colors.Length; k++) { int n = k - (r.Colors.Length - paint.Length); r.Colors[k].enabled = n >= 0 && n < paint.Length; if (r.Colors[k].enabled) r.Colors[k].color = paint[n]; }
                float room = -CheckRoom - (art != null ? ThumbW + Tokens.Space.S : r.Status.text.Length > 0 ? 120f : SwatchW * paint.Length);
                r.Title.rectTransform.anchorMin = new Vector2(0, meta.Length > 0 ? 0.42f : 0f); r.Title.alignment = meta.Length > 0 ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft; r.Title.rectTransform.offsetMax = new Vector2(room, 0); r.Meta.rectTransform.offsetMax = new Vector2(room, 0);
                KitFitLabel.SetText(r.Title, l.Name); KitFitLabel.SetText(r.Meta, meta);
                Selection.Mark(r.Go, On(l), Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.M, 0f));
            }
            cue.enabled = v.Overflow; if (!v.Overflow) return;
            float all = rowsBox.rect.height, size = Mathf.Max(all * v.ThumbSize, 24f), at = (all - size) * off / Mathf.Max(1, v.Count - v.Visible);
            Kit.Fill(cue.gameObject, Vector2.one, Vector2.one, new Vector2(-Tokens.Space.S, -Cap - at - size), new Vector2(-Tokens.Space.S + CueW, -Cap - at));
        }

        // ---------------------------------------------------------------- the parts under the gun
        // Only the slots this gun has a choice for get a tile (the M21 has one barrel).
        void Place()
        {
            var now = build.Gun.Slots().Select(s => (int)s).ToList(); if (now.SequenceEqual(slots)) return; slots = now;
            float g = Tokens.Metrics.CardGap, w = 1f / LoadoutModel.Columns, below = -LoadoutModel.TileRows(now.Count) * (TileH + g);
            for (int i = 0; i < Builds; i++)
            {
                int at = now.IndexOf(i), col = at % LoadoutModel.Columns, row = at / LoadoutModel.Columns; tiles[i].Go.SetActive(at >= 0); if (at < 0) continue;
                Kit.Fill(tiles[i].Go, new Vector2(col * w, 1), new Vector2((col + 1) * w, 1), new Vector2(col == 0 ? 0f : g / 2, -(row + 1) * TileH - row * g), new Vector2(col == LoadoutModel.Columns - 1 ? 0f : -g / 2, -row * (TileH + g)));
            }
            Kit.Fill(tiles[Builds].Go, new Vector2(0, 1), Vector2.one, new Vector2(0, below - WideH), new Vector2(0, below));
            if (tile != Builds && !now.Contains(tile)) tile = now.Count > 0 ? now[0] : Builds;
        }

        void Tiles()
        {
            Place();
            for (int i = 0; i < tiles.Count; i++)
            {
                string on = i < Builds ? build.Part((GunSlot)i).Name : M.ReadyFor(build.Gun).Concat(mine).Where(k => k.Value == build.ToString()).Select(k => k.Key).FirstOrDefault() ?? "Not saved";
                KitFitLabel.SetText(tiles[i].Name, on); tiles[i].Go.GetComponent<Image>().color = i == optTile ? Theme.InteractiveSelected : Theme.Interactive;
            }
        }

        void Layout(bool parts)
        {
            float s = Tokens.Space.S, h = parts ? LoadoutModel.TileRows(slots.Count) * (TileH + Tokens.Metrics.CardGap) + WideH + Tokens.Space.M : 0f;
            if (tilesBox.gameObject.activeSelf != parts) tilesBox.gameObject.SetActive(parts);
            Kit.Fill(tilesBox.gameObject, Vector2.zero, new Vector2(1, 0), new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, h));
            Kit.Fill(viewBox.gameObject, Vector2.zero, Vector2.one, new Vector2(s, parts ? h + s : s), new Vector2(-s, -s));
        }

        void EnterTiles() { area = Area.Tiles; optTile = -1; Ask(); dirty = true; }

        void OpenTile(int n)
        {
            var e = Shown(); if (e == null || !WeaponPicker.CanCustomize(e)) return;
            if (!e.Equipped && !EquipIt(e)) return;
            if (optTile < 0) { listCur = cur; listOff = off; }
            tile = n; optTile = n; area = Area.Options; Fill(true);
        }

        void CloseOptions(bool toTiles)
        {
            optTile = -1; area = toTiles ? Area.Tiles : Area.List; cur = listCur; off = listOff; Fill(false);
            int i = lines.FindIndex(On); if (i >= 0) { cur = i; Rows(cur); }
            Ask();
        }

        // ---------------------------------------------------------------- choosing
        void Pick(Line l)
        {
            bool mouse = Input.GetMouseButtonUp(0);
            if (l.Item != null) { if (l.Item.Equipped) { if (!mouse && WeaponPicker.CanCustomize(l.Item)) EnterTiles(); } else EquipIt(l.Item); return; }
            if (l.Save) { Save(); return; }
            if (l.Build != null) { build = GunBuild.Parse(l.Build, build.Gun); Keep(); Toast.Show(l.Name + " fitted"); Fill(false); return; }
            string also = build.Also(l.Part.Slot, l.Part.Id); build.Fit(l.Part.Slot, l.Part.Id); Keep(); if (also.Length > 0) Toast.Show(also);
            // A fits the part and goes back to the slots; with the mouse the parts stay, the slots are one click away anyway.
            if (mouse) Fill(false); else CloseOptions(true);
        }

        bool EquipIt(EquipItem i)
        {
            var e = i.Ref as Entry; int at = WeaponPicker.Equip(slot, e); if (at < 0) return false;
            if (at != slot) { slot = at; Toast.Show(Plain(i.Name) + " takes gear slots 4 and 5"); }
            Items(); Strip(); Rows(cur); dirty = true; return true;
        }

        void Keep() { GunKit.Keep(build); foreach (var k in kept.Values) foreach (var i in k.Items) if (WeaponPicker.CanCustomize(i)) WeaponPicker.Refresh(i); Strip(); }

        void Save()
        {
            if (mine.Count >= M.MaxSaved) { Toast.Show("You already have " + M.MaxSaved + " saved builds. Delete one first"); return; }
            RenameBox.Show("Name this build", M.FreeName(mine), s =>
            {
                s = (s ?? "").Trim(); if (s.Length == 0) return;
                mine.RemoveAll(k => k.Key == s); mine.Insert(0, new KeyValuePair<string, string>(s, build.ToString())); Write(); Fill(false); cur = Mathf.Max(0, lines.FindIndex(x => x.Mine && x.Name == s)); Rows(cur); Ask();
            }, 24);
        }

        void More(Line l)
        {
            ActionMenu.Show(l.Name, new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Name this build", l.Name, s =>
                {
                    s = (s ?? "").Trim(); int i = mine.FindIndex(k => k.Key == l.Name); if (s.Length == 0 || i < 0) return;
                    if (s != l.Name && mine.Any(k => k.Key == s)) { Toast.Show("There is already a build called " + s); return; }
                    mine[i] = new KeyValuePair<string, string>(s, l.Build); Write(); Fill(false);
                }, 24)),
                new KeyValuePair<string, Action>("Delete", () => { mine.RemoveAll(k => k.Key == l.Name); Write(); Fill(false); }),
            });
        }
        void Write() { try { File.WriteAllText(FilePath, M.WriteSaved(mine)); } catch (Exception e) { Toast.Show("Couldn't save your builds"); Plugin.Log.LogWarning("[Guns] saved builds: " + e.Message); } }

        // R3 or a right click: a favorite weapon, or what else you can do with your own build.
        void Extra(Line l)
        {
            if (l.Mine) { More(l); return; }
            if (l.Item == null || l.Item.Nothing) return;
            var e = l.Item.Ref as Entry; WeaponPicker.ToggleFavorite(e); l.Item.Favorite = WeaponPicker.IsFavorite(e);
            if (filter != null && filter.Collection == EquipmentQuery.FavTab) { if (!kept.Values.Any(k => k.Items.Any(i => i.Favorite))) filter = null; Fill(false); Controls(); } else Rows(cur);
        }

        // ---------------------------------------------------------------- search, filter, sort
        void Controls()
        {
            KitFitLabel.SetText(searchText, search.Length > 0 ? "Search: " + search : "Search"); KitFitLabel.SetText(filterText, "Filter: " + (filter != null ? filter.Name : "Everything")); KitFitLabel.SetText(sortText, "Sort: " + EquipmentQuery.SortName(sort));
        }
        void ToList() { if (optTile >= 0) CloseOptions(false); area = Area.List; }
        void Search() { ToList(); Action<string> set = s => { search = (s ?? "").Trim(); Fill(true); Controls(); }; RenameBox.Show("Search weapons", search, set, 40, set); }
        void NextSort() { ToList(); var it = cur < lines.Count ? lines[cur].Item : null; sort = EquipmentQuery.NextSort(sort); Fill(false); int i = lines.FindIndex(l => l.Item == it); if (i >= 0) { cur = i; Rows(cur); Ask(); } Controls(); }
        void PickFilter()
        {
            ToList(); var k = Items(); var all = LoadoutModel.Filters(k.Items, k.Tags); int now = Mathf.Max(0, all.FindIndex(f => f.Same(filter)));
            SourcePicker.Show(all.Select(f => f.Name).ToList(), all.Select(f => f.Count).ToList(), now, i => { filter = i == 0 ? null : all[i]; Fill(true); Controls(); }, "FILTER");
        }

        // ---------------------------------------------------------------- focus and input
        GameObject Target()
        {
            if (area == Area.Tiles) return tiles[tile].Go;
            int i = cur - off; return i >= 0 && i < rows.Count && cur < lines.Count ? rows[i].Go : null;
        }
        void Ask() { var t = Target(); if (Kit.Top != this || t == null) return; asked = t; askedUntil = Time.unscaledTime + 1f; MenuNav.RequestFocus(t); }

        // The mouse moved the highlight (MenuNav does that): follow it.
        void Follow()
        {
            var f = MenuNav.CurrentFocus;
            if (asked != null) { if (f != asked && Time.unscaledTime < askedUntil) return; asked = null; seen = f; return; }
            if (f == null || f == seen) return; seen = f;
            int r = rows.FindIndex(x => x.Go == f), t = tiles.FindIndex(x => x.Go == f);
            if (r >= 0 && off + r < lines.Count) { cur = off + r; area = optTile >= 0 ? Area.Options : Area.List; } else if (t >= 0) { tile = t; area = Area.Tiles; }
        }

        static bool Over(RectTransform r) { return RectTransformUtility.RectangleContainsScreenPoint(r, Input.mousePosition, null); }

        public override bool OnDirection(Vector2 d)
        {
            mouseDrives = false; int dx = Mathf.RoundToInt(d.x), dy = -Mathf.RoundToInt(d.y);
            if (area == Area.Tiles)
            {
                if (!tilesBox.gameObject.activeSelf) { area = Area.List; Ask(); return true; }
                int at = slots.IndexOf(tile), to = LoadoutModel.Tile(at < 0 ? slots.Count : at, slots.Count, dx, dy);
                if (to < 0) { if (optTile >= 0) area = Area.Options; else area = Area.List; } else tile = to < slots.Count ? slots[to] : Builds;
                Ask(); return true;
            }
            if (dy != 0 && lines.Count > 0)
            {
                // Held down, a long list goes by faster.
                streak = Time.unscaledTime - lastMove < 0.2f ? streak + 1 : 0; lastMove = Time.unscaledTime;
                int step = area == Area.Options || streak < 8 ? 1 : streak < 20 ? 2 : 4; cur = Mathf.Clamp(cur + dy * step, 0, lines.Count - 1); Rows(cur); Ask();
            }
            else if (dx > 0 && area == Area.List && cur < lines.Count && WeaponPicker.CanCustomize(lines[cur].Item)) { if (lines[cur].Item.Equipped || EquipIt(lines[cur].Item)) EnterTiles(); }
            else if (dx > 0 && area == Area.Options) CloseOptions(true);
            return true;
        }

        public override bool OnTab(int dir) { GoSlot(LoadoutModel.Step(WeaponPicker.Slots(), slot, dir)); return true; }
        public override bool OnPrimary() { Deploy(); return true; }
        public override bool OnBack()
        {
            if (optTile >= 0) CloseOptions(true); else if (area == Area.Tiles) { area = Area.List; int i = lines.FindIndex(On); if (i >= 0) { cur = i; Rows(cur); } Ask(); } else Close();
            return true;
        }
        void MouseBack() { if (optTile >= 0) CloseOptions(false); else Close(); }

        void Turn(float x, float y) { if (gunUp) GunStage.Turn(x, y); else if (standUp) LoadoutStand.Turn(x, y); }
        void Zoom(float d) { if (gunUp) GunStage.Zoom(d); else if (standUp) LoadoutStand.Zoom(d); }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            float dt = Time.unscaledDeltaTime; var s = pad.RightStick;
            if (s.sqrMagnitude > 0.01f) Turn(-s.x * 160f * dt, -s.y * 110f * dt);
            if (pad.RightTrigger > 0.1f) Zoom(pad.RightTrigger * 1.4f * dt); if (pad.LeftTrigger > 0.1f) Zoom(-pad.LeftTrigger * 1.4f * dt);
            var l = area != Area.Tiles && cur < lines.Count ? lines[cur] : null;
            if (pad.Pressed(Btn.X)) { if (l != null && l.Mine) More(l); else if (optTile < 0) Search(); }
            else if (pad.Pressed(Btn.Y)) { if (optTile < 0) PickFilter(); }
            else if (pad.Pressed(Btn.LStick)) { if (optTile < 0) NextSort(); }
            else if (pad.Pressed(Btn.RStick)) { if (l != null) Extra(l); }
            else if (pad.Pressed(Btn.Back)) PresetsScreen.Show();
            return false;
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Close(); return; }
            bool top = Kit.Top == this;
            if (top && !wasTop) { if (!WeaponPicker.Slots().Contains(slot)) slot = 0; build = GunKit.BuildOf(build.Gun); Strip(); Fill(false); }      // a preset may have changed everything
            wasTop = top;
            int fits = Mathf.Max(1, Mathf.FloorToInt((rowsBox.rect.height - 8f + Tokens.Metrics.CardGap) / (RowH + Tokens.Metrics.CardGap))); if (fits != visible) Rows(cur);
            if (top)
            {
                if ((Input.mousePosition - lastMouse).sqrMagnitude > 9f) { mouseDrives = true; lastMouse = Input.mousePosition; }
                Follow();
                if (!UiInput.Typing)
                {
                    float wheel = Input.mouseScrollDelta.y; bool over = Over(viewBox);
                    if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false;
                    if (dragging) Turn(Input.GetAxisRaw("Mouse X") * 6f, -Input.GetAxisRaw("Mouse Y") * 5f);
                    if (Mathf.Abs(wheel) > 0.01f) { if (over) Zoom(wheel * 0.12f); else if (Over(listPanel)) { off -= wheel > 0f ? 3 : -3; Rows(-1); mouseDrives = true; int r = rows.FindIndex(x => x.Go == MenuNav.CurrentFocus); if (r >= 0) cur = Mathf.Min(off + r, lines.Count - 1); } }
                    if (Input.GetKey(KeyCode.E)) Zoom(1.4f * Time.unscaledDeltaTime); if (Input.GetKey(KeyCode.Q)) Zoom(-1.4f * Time.unscaledDeltaTime);
                }
                string label = Screens.DeployButtonText; var fit = deployText.GetComponent<KitFitLabel>(); if (fit == null || fit.Full != label) KitFitLabel.SetText(deployText, label);
            }
            Preview();
            if (gunUp) GunStage.Tick(view); else if (standUp) LoadoutStand.Tick(view);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var l = area != Area.Tiles && cur < lines.Count ? lines[cur] : null; Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v));
            if (area == Area.Tiles) add("A", "Change"); else if (l != null)
            {
                if (l.Item == null) add("A", l.Save ? "Save" : "Fit"); else if (!l.Item.Equipped) add("A", l.Item.Nothing ? "Leave empty" : "Equip"); else if (WeaponPicker.CanCustomize(l.Item)) add("A", "Attachments");
            }
            if (optTile < 0) { add("X", "Search"); add("Y", "Filter"); add("L3|", "Sort"); if (l != null && l.Item != null && !l.Item.Nothing) add("R3|Mouse1", l.Item.Favorite ? "Unfavorite" : "Favorite"); add("View", "Presets"); }
            else if (l != null && l.Mine) add("X", "Rename or delete");
            add("Start", "Deploy"); add("B", optTile >= 0 ? "Back to the parts" : area == Area.Tiles ? "Back to the weapons" : "Map");
        }

        // ---------------------------------------------------------------- what you see and read
        // The line the preview is about: the highlighted one, but with the mouse only while it is over the list.
        Line Hot() { return area == Area.Tiles || cur >= lines.Count || mouseDrives && !Over(listPanel) ? null : lines[cur]; }
        EquipItem Shown() { var h = optTile < 0 ? Hot() : null; return h != null ? h.Item : Equipped(); }

        void Preview()
        {
            var h = Hot(); var it = Shown(); bool parts = WeaponPicker.CanCustomize(it);
            if (parts) { var g = GunKit.SpecOf(it.Ref as Entry); if (g != build.Gun) { build = GunKit.BuildOf(g); Tiles(); } }      // each gun keeps its own parts
            string key = slot + "/" + (it != null ? it.Name + it.Order : "") + "/" + (h != null ? h.Name + h.Build + (h.Part != null ? h.Part.Id : "") : "-") + "/" + area + (area == Area.Tiles ? tile : -1) + "/" + optTile + "/" + build;
            if (dirty || key != previewKey) { dirty = false; previewKey = key; Read(h, it, parts); }

            // The model: weapons after a short wait, so running down the list stays smooth; parts at once.
            var now = build; GunSlot? look = null;
            if (parts)
            {
                if (optTile >= 0 && h != null && h.Build != null) now = GunBuild.Parse(h.Build, build.Gun); else if (h != null && h.Part != null) { now = build.Copy(); now.Fit(h.Part.Slot, h.Part.Id); }
                int s = optTile; if (s >= 0 && s < Builds && s != (int)GunSlot.Paint) look = (GunSlot)s;
            }
            string weapon = it == null || it.Nothing ? "" : it.Order + it.Name, wanted = weapon + "/" + (parts ? now + "/" + look : "");
            if (wanted != wantedKey) { bool same = wantedKey.StartsWith(weapon + "/") && stageKey.StartsWith(weapon + "/"); wantedKey = wanted; previewAt = Time.unscaledTime + (same || stageKey.Length == 0 ? 0f : PreviewWait); }
            if (wanted == stageKey || Time.unscaledTime < previewAt) return;
            bool turn = !stageKey.StartsWith(weapon + "/") || !stageKey.EndsWith("/" + look); stageKey = wanted; Stage(it, parts, now, look, turn);
        }

        void Stage(EquipItem it, bool parts, GunBuild now, GunSlot? look, bool turn)
        {
            Layout(parts); var e = it != null && !it.Nothing ? it.Ref as Entry : null; bool model = false; string note = "";
            if (parts)
            {
                if (standUp) { LoadoutStand.Close(); standUp = false; }
                if (!gunUp) { Canvas.ForceUpdateCanvases(); GunStage.Open(view, now); gunUp = true; if (look.HasValue) GunStage.Set(now, look, true); } else GunStage.Set(now, look, turn);
                model = true;
            }
            else
            {
                if (gunUp) { GunStage.Close(); gunUp = false; }
                standUp = model = e != null && LoadoutStand.Show(e); if (!model) LoadoutStand.Close(); else view.color = Theme.White();
                note = e == null ? (it != null ? "This slot stays empty" : "") : "No attachments for this one yet";
            }
            view.enabled = model; flat.sprite = model ? null : WeaponPicker.SpriteOf(e); flat.enabled = flat.sprite != null; stageNote.text = note;
        }

        static string Shift(string was, string now, int better)
        {
            return was == null ? now : Theme.Rich(Tokens.Colors.TextSecondary) + was + "  ›  </color>" + Theme.Rich(better > 0 ? Tokens.Colors.Success : better < 0 ? Tokens.Colors.Warning : Tokens.Colors.TextPrimary) + now + "</color>";
        }

        void Read(Line h, EquipItem it, bool parts)
        {
            string name = it == null || it.Nothing ? "Nothing" : Plain(it.Name), text = "", note = ""; bool warn = false; var l = new List<KeyValuePair<string, string>>();
            if (parts && (optTile >= 0 || area == Area.Tiles))
            {
                var was = build; var now = build.Copy(); text = M.Describe(build);
                if (h != null && h.Build != null) { now = GunBuild.Parse(h.Build, build.Gun); name = h.Name; text = M.Describe(now); }
                else if (h != null && h.Part != null) { note = build.Also(h.Part.Slot, h.Part.Id); warn = note.Length > 0; now.Fit(h.Part.Slot, h.Part.Id); name = h.Part.Name; text = h.Part.Slot == GunSlot.Paint ? "Paint for the whole gun. It changes nothing else." : h.Part.Text ?? ""; }
                else if (h != null && h.Save) name = "Save this build";
                else was = new GunBuild(build.Gun);                                       // the slots: your gun against the plain one
                if (note.Length == 0) note = now.Launcher ? now.SecondText : h == null ? "Compared with the standard parts." : "";
                PartFacts(l, it.Ref as Entry, was, now);
            }
            else if (it != null)
            {
                var types = EquipmentQuery.TypeTags(Items().Items); var mineNow = Equipped();
                text = it.Nothing ? "This slot stays empty." : string.Join("  ·  ", new[] { it.Pack }.Concat(it.Tags).Distinct().ToArray());
                foreach (var f in LoadoutModel.Facts(it, mineNow, EquipmentQuery.Comparable(it, mineNow, types))) l.Add(new KeyValuePair<string, string>(f.Name, Shift(f.Was, f.Now, f.Better)));
                note = it.Equipped ? "" : WeaponPicker.EffectLine(slot, it.Ref as Entry); warn = note.Length > 0;
                if (note.Length == 0) note = it.Equipped && !it.Nothing ? "You carry this." : "";
            }
            detailName.text = name; detailText.text = text; facts.Set(l); detailNote.text = note; detailNote.color = warn ? Theme.Warning : Theme.TextSecondary;
        }

        // Some Workshop weapons color their names, too dark to read here.
        static string Plain(string s) { return System.Text.RegularExpressions.Regex.Replace(GunKit.Called(s ?? ""), "</?(color|size|b|i)[^>]*>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
        static string Percent(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

        // A gun with parts: every number a part can change, before and after.
        static void PartFacts(List<KeyValuePair<string, string>> l, Entry e, GunBuild was, GunBuild now)
        {
            var c = e.prefab.GetComponent<Weapon>().configuration; var it = WeaponPicker.ToItem(e, 0); var a = was.Stats(); var b = now.Stats();
            Action<string, string> plain = (k, v) => l.Add(new KeyValuePair<string, string>(k, v));
            Action<string, string, string, float> row = (k, x, y, better) => plain(k, Shift(x == y ? null : x, y, better > 0f ? 1 : better < 0f ? -1 : 0));
            Func<GunStats, int> rounds = s => s.Rounds > 0 ? s.Rounds : c.ammo; Func<GunStats, float> reload = s => c.reloadTime * s.Reload, raise = s => Mathf.Max(0.3f, c.unholsterTime + s.Raise);
            Func<float, string, string> num = (v, unit) => v.ToString("0.0#", CultureInfo.InvariantCulture) + unit;
            plain("Damage", EquipmentQuery.DamageText(it)); plain("Fire rate", EquipmentQuery.FireRateText(it));
            row("Magazine", rounds(a) + " rounds", rounds(b) + " rounds", rounds(b) - rounds(a));
            row("Reload", num(reload(a), " s"), num(reload(b), " s"), reload(a) - reload(b));
            row("Zoom", M.ZoomText(a.Zoom), M.ZoomText(b.Zoom), b.Zoom[b.Zoom.Length - 1] - a.Zoom[a.Zoom.Length - 1]);
            row("Time to raise", num(raise(a), " s"), num(raise(b), " s"), raise(a) - raise(b));
            row("Recoil", Percent(a.Recoil), Percent(b.Recoil), a.Recoil - b.Recoil);
            row("Recoil lying down", Percent(a.Recoil * a.Prone), Percent(b.Recoil * b.Prone), a.Recoil * a.Prone - b.Recoil * b.Prone);
            row("Spread from the hip", Percent(a.Hip), Percent(b.Hip), a.Hip - b.Hip);
            row("Spread aiming", Percent(a.Aim), Percent(b.Aim), a.Aim - b.Aim);
            row("Shots", a.Quiet ? "Silenced" : "Loud", b.Quiet ? "Silenced" : "Loud", a.Quiet == b.Quiet ? 0f : b.Quiet ? 1f : -1f);
        }

        // ---------------------------------------------------------------- review pictures (DeployTour, tools/loadout_lab)
        internal void TourState(string state)
        {
            mouseDrives = false; var k = Items(); var gun = k.Items.FirstOrDefault(WeaponPicker.CanCustomize);
            switch (state)
            {
                case "search": search = "gun"; Fill(true); break;
                case "empty": search = "zzz"; Fill(true); break;
                case "filter": PickFilter(); break;
                case "attachments": case "part": case "paint": case "builds":
                    if (gun == null) return;
                    cur = Mathf.Max(0, lines.FindIndex(l => l.Item == gun)); Rows(cur); if (!gun.Equipped) { dirty = true; Ask(); return; }      // the tour never equips
                    if (state == "attachments") EnterTiles(); else { OpenTile(state == "part" ? 0 : state == "paint" ? 7 : Builds); cur = Mathf.Min(3, lines.Count - 1); Rows(cur); Ask(); }
                    break;
            }
            Controls();
        }
        internal bool TourWeapon(string name) { mouseDrives = false; int i = lines.FindIndex(l => l.Item != null && l.Item.Name == name); if (i < 0) return false; cur = i; Rows(cur); Ask(); return true; }
    }
}
