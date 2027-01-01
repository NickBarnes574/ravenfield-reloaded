// The workbench: change the parts of one gun, then confirm (Nick, 29 Dec 2026: "I really liked the other loadout editor much
// better"). It is the customize screen of 0.85.20.115, opened from the weapon list (LoadoutScreen). Three tabs: PARTS (the slots,
// then the parts of one slot), PAINT and SAVED BUILDS. The gun in the middle is the real model; moving over a part shows it on
// the gun and what it changes, A or a click fits it. Nothing is kept until CONFIRM; Back leaves the gun as it was. Parts and
// numbers: GunKitModel.cs. Drawing: GunKit.Show, GunStage.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.GunKitModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class WorkbenchScreen : KitScreen
    {
        public static readonly WorkbenchScreen Instance = new WorkbenchScreen();
        enum Page { Parts, Paint, Builds }
        static readonly string[] PageNames = { "PARTS", "PAINT", "SAVED BUILDS" };
        class Row { public GunSlot Slot; public GunPart Part; public string Name, Build; public bool Save, Mine; }

        const float ListW = 440f, DetailsW = 480f, Cap = 40f;      // reference pixels, as the equipment list's rail and details
        Entry entry; Action<bool> done; Action<GunBuild> keep; string before; bool confirmed;
        Page page; GunSlot? open; GunBuild build;
        readonly Dictionary<GameObject, Row> rows = new Dictionary<GameObject, Row>();
        RectTransform list; ScrollRect scroll; Text caption, detailName, detailText, detailNote; KitFacts facts; RawImage view; Row shown; bool dirty; bool dragging;
        List<KeyValuePair<string, string>> mine = new List<KeyValuePair<string, string>>();
        static string FilePath { get { return Path.Combine(BepInEx.Paths.ConfigPath, "RavenfieldReloaded.gun-builds.txt"); } }

        public override bool OwnsRightStick { get { return true; } }

        // done: called when it closes; true = the build was confirmed and kept, false = left without changes.
        // start, keep: a squadmate's gun has parts of its own (SquadPlan); without them it is yours.
        public static void Show(Entry e, Action<bool> done, GunBuild start = null, Action<GunBuild> keep = null)
        {
            var s = Instance; s.entry = e; s.done = done; s.confirmed = false; s.page = Page.Parts; s.open = null; s.build = (start ?? GunKit.BuildOf(e)).Copy(); s.keep = keep; s.before = s.build.ToString();
            try { s.mine = File.Exists(FilePath) ? M.ReadSaved(File.ReadAllText(FilePath)).Select(k => new KeyValuePair<string, string>(k.Key, GunBuild.Parse(k.Value).ToString())).ToList() : new List<KeyValuePair<string, string>>(); } catch (Exception x) { Plugin.Log.LogWarning("[Guns] saved builds: " + x.Message); }
            s.Open();
        }

        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap;
            var left = Kit.Child("RF Gun List", Body); Kit.Fill(left, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0)); KitHousing.Round(left);
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), Vector2.zero);
            list = Kit.VScroll(left.transform, "Rows", out scroll);
            Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);

            var mid = Kit.Child("RF Gun View", Body); Kit.Fill(mid, Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), 0)); KitHousing.Round(mid);
            var pic = Kit.Place(Kit.Child("Gun", mid.transform), Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, Tokens.Space.S), new Vector2(-Tokens.Space.S, -Tokens.Space.S));
            view = pic.AddComponent<RawImage>(); view.raycastTarget = false;

            var right = Kit.Child("RF Gun Details", Body); Kit.Fill(right, new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), Vector2.zero); KitHousing.Round(right);
            var col = Kit.Child("Column", right.transform); float pad = Tokens.Space.XL; Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            detailName = Line(col, 0, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            detailText = Line(col, 62, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            facts = KitControls.FactRows(col.transform, 36);
            detailNote = Line(col, 0, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);

            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, () => OnBack(), 200);
            Kit.Button(ActionRow, "CONFIRM", Kit.Style.Primary, () => OnPrimary(), 340);
        }

        static Text Line(GameObject on, float min, int size, FontStyle style, Color c)
        {
            var t = Kit.Txt(Kit.Child("Line", on.transform), "", size, style, c, TextAnchor.UpperLeft); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (min > 0f) t.gameObject.AddComponent<LayoutElement>().minHeight = min; return t;
        }

        public override void OnShown() { Canvas.ForceUpdateCanvases(); GunStage.Open(view, build); Rebuild(null); }
        public override void OnHidden() { GunStage.Close(); var d = done; done = null; if (d != null) d(confirmed); }

        // ---------------------------------------------------------------- the list
        void Rebuild(Func<Row, bool> focus)
        {
            TitleText.text = "WORKBENCH"; SubText.text = Called + (page != Page.Parts ? "" : open.HasValue ? "  ·  " + build.Gun.SlotName(open.Value) : "  ·  " + M.Describe(build));
            Kit.Clear(TabRow); Kit.Glyph(TabRow, "LB");
            for (int i = 0; i < PageNames.Length; i++) { var to = (Page)i; Kit.Tab(TabRow, PageNames[i], to == page, () => Go(to)); }
            Kit.Glyph(TabRow, "RB");
            Kit.Clear(list); rows.Clear(); GameObject first = null, wanted = null, fitted = null;
            var made = new List<Row>();
            if (page == Page.Parts && !open.HasValue) { caption.text = "PARTS"; foreach (var s in build.Gun.Slots().Where(s => s != GunSlot.Paint && (s != GunSlot.Sides || build.HasLaser || build.HasLight))) made.Add(new Row { Slot = s }); }
            else if (page == Page.Builds)
            {
                caption.text = "SAVED BUILDS"; made.Add(new Row { Save = true, Name = "Save this build" });
                foreach (var k in M.SavedFor(build.Gun, mine)) made.Add(new Row { Name = k.Key, Build = k.Value, Mine = true });
                foreach (var k in M.ReadyFor(build.Gun)) made.Add(new Row { Name = k.Key, Build = k.Value });
            }
            else { var s = page == Page.Paint ? GunSlot.Paint : open.Value; caption.text = build.Gun.SlotName(s).ToUpperInvariant(); foreach (var p in build.Gun.Parts(s)) made.Add(new Row { Slot = s, Part = p }); }
            foreach (var r in made)
            {
                var row = r; KitListItem it;
                if (r.Save) it = KitControls.ListItem(list, r.Name, null, IconId.Save);
                else if (r.Build != null) it = KitControls.ListItem(list, r.Name, r.Mine ? "Yours" : "Ready made");
                else if (r.Part != null) { it = KitControls.ListItem(list, r.Part.Name); it.Status.text = r.Part.Short; }
                else it = KitControls.ListItem(list, build.Part(r.Slot).Name, build.Gun.SlotName(r.Slot));
                bool on = r.Part != null ? build[r.Slot] == r.Part.Id : r.Build != null && r.Build == build.ToString();
                var go = it.gameObject;
                it.Title.rectTransform.offsetMax = new Vector2(r.Part != null ? -120f : -56f, it.Title.rectTransform.offsetMax.y);      // long part names; the check and the zoom stay free
                if (on) it.Status.rectTransform.offsetMax = new Vector2(-48f, 0f);
                if (r.Part != null && (r.Slot == GunSlot.Paint || r.Slot == GunSlot.MagazineColor)) Swatch(go.transform, r.Slot == GunSlot.Paint ? GunKit.Colors(r.Part.Id, build) : GunKit.MagazineColors(r.Part.Id, build));
                Selection.Mark(go, on, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f));
                it.Button.onClick.AddListener(() => Pick(row));
                rows[go] = r; if (first == null) first = go; if (on && fitted == null) fitted = go; if (focus != null && focus(r)) wanted = go;
            }
            shown = null; dirty = true; Canvas.ForceUpdateCanvases();
            var f = wanted ?? fitted ?? first; if (Kit.Top == this && f != null) { MenuNav.RequestFocus(f); Kit.ScrollTo(scroll, (RectTransform)f.transform); }
        }

        // The colors of a paint, at the right of its row, left of the check.
        static void Swatch(Transform row, Color[] c)
        {
            const float W = 28f, H = 28f;
            for (int i = 0; i < c.Length; i++) { var s = Kit.Child("Color", row); Kit.Fill(s, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-52f - W * (c.Length - i), -H / 2), new Vector2(-52f - W * (c.Length - i - 1), H / 2)); Kit.Img(s, c[i], false).raycastTarget = false; }
        }

        void Go(Page p) { if (p == page) return; page = p; open = null; GunStage.Set(build, null, true); Rebuild(null); }

        void Pick(Row r)
        {
            if (r.Save) { Save(); return; }
            if (r.Build != null) { build = GunBuild.Parse(r.Build, build.Gun); Toast.Show(r.Name + " fitted"); Rebuild(x => x.Name == r.Name); return; }
            if (r.Part == null) { open = r.Slot; GunStage.Set(build, open, true); Rebuild(null); return; }
            string also = build.Also(r.Slot, r.Part.Id); build.Fit(r.Slot, r.Part.Id); if (also.Length > 0) Toast.Show(also);
            if (page == Page.Paint) Rebuild(x => x.Part == r.Part); else CloseSlot();
        }

        void CloseSlot() { var s = open; open = null; GunStage.Set(build, null, true); Rebuild(x => s.HasValue && x.Slot == s.Value); }
        bool Changed { get { return build.ToString() != before; } }
        string Called { get { return LoadoutScreen.Plain(entry.name); } }

        void Save()
        {
            if (mine.Count >= M.MaxSaved) { Toast.Show("You already have " + M.MaxSaved + " saved builds. Delete one first"); return; }
            RenameBox.Show("Name this build", M.FreeName(mine), s =>
            {
                s = (s ?? "").Trim(); if (s.Length == 0) return;
                mine.RemoveAll(k => k.Key == s); mine.Insert(0, new KeyValuePair<string, string>(s, build.ToString())); Write(); Rebuild(x => x.Mine && x.Name == s);
            }, 24);
        }

        void More(Row r)
        {
            ActionMenu.Show(r.Name, new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Name this build", r.Name, s =>
                {
                    s = (s ?? "").Trim(); int i = mine.FindIndex(k => k.Key == r.Name); if (s.Length == 0 || i < 0) return;
                    if (s != r.Name && mine.Any(k => k.Key == s)) { Toast.Show("There is already a build called " + s); return; }
                    mine[i] = new KeyValuePair<string, string>(s, r.Build); Write(); Rebuild(x => x.Mine && x.Name == s);
                }, 24)),
                new KeyValuePair<string, Action>("Delete", () => { mine.RemoveAll(k => k.Key == r.Name); Write(); Rebuild(null); }),
            });
        }

        void Write() { try { File.WriteAllText(FilePath, M.WriteSaved(mine)); } catch (Exception e) { Toast.Show("Couldn't save your builds"); Plugin.Log.LogWarning("[Guns] saved builds: " + e.Message); } }

        // ---------------------------------------------------------------- input
        Row Focused() { Row r; var f = MenuNav.CurrentFocus; return f != null && rows.TryGetValue(f, out r) ? r : null; }

        public override bool OnBack()
        {
            if (open.HasValue) { CloseSlot(); return true; }
            if (!Changed) { Close(); return true; }
            ActionMenu.Show("Keep your changes?", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep them", () => OnPrimary()),
                new KeyValuePair<string, Action>("Leave without changes", Close),
            });
            return true;
        }
        public override bool OnTab(int dir) { Go((Page)(((int)page + dir + PageNames.Length) % PageNames.Length)); return true; }
        public override bool OnPrimary() { if (DeployTour.Refuse("confirm a build")) return true; confirmed = true; if (keep != null) keep(build); else GunKit.Keep(build); Close(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            float dt = Time.unscaledDeltaTime; var s = pad.RightStick;
            if (s.sqrMagnitude > 0.01f) GunStage.Turn(-s.x * 160f * dt, -s.y * 110f * dt);
            if (pad.RightTrigger > 0.1f) GunStage.Zoom(pad.RightTrigger * 1.4f * dt); if (pad.LeftTrigger > 0.1f) GunStage.Zoom(-pad.LeftTrigger * 1.4f * dt);
            if (pad.Pressed(Btn.X)) Extra(focus);
            return false;
        }

        void Extra(GameObject focus) { Row r; if (focus != null && rows.TryGetValue(focus, out r) && r.Mine) More(r); }

        public override void Tick()
        {
            if (!IsOpen) return;
            GunStage.Tick(view);
            if (Kit.Top == this && !UiInput.Typing)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(view.rectTransform, Input.mousePosition, null);
                if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false;
                if (dragging) GunStage.Turn(Input.GetAxisRaw("Mouse X") * 6f, -Input.GetAxisRaw("Mouse Y") * 5f);
                if (over && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) GunStage.Zoom(Input.mouseScrollDelta.y * 0.12f);
                if (Input.GetKey(KeyCode.E)) GunStage.Zoom(1.4f * Time.unscaledDeltaTime); if (Input.GetKey(KeyCode.Q)) GunStage.Zoom(-1.4f * Time.unscaledDeltaTime);
            }
            var r = Focused(); if (r == null || r == shown && !dirty) return;
            shown = r; dirty = false; Detail(r);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var r = Focused();
            if (r != null) p.Add(new KeyValuePair<string, string>("A", r.Save ? "Save" : r.Build != null ? "Fit" : r.Part == null ? "Change" : page == Page.Paint ? "Paint" : "Fit"));
            if (r != null && r.Mine) p.Add(new KeyValuePair<string, string>("X", "Rename or delete"));
            p.Add(new KeyValuePair<string, string>("RS|Drag", "Turn")); p.Add(new KeyValuePair<string, string>("LT RT", "Zoom"));
            p.Add(new KeyValuePair<string, string>("Start", "Confirm")); p.Add(new KeyValuePair<string, string>("B", open.HasValue ? "Back to parts" : "Back"));
        }

        // ---------------------------------------------------------------- what the focused row would do
        void Detail(Row r)
        {
            var was = build; var now = build.Copy(); string name = Called, text = M.Describe(build), note = "";
            if (r.Build != null) { now = GunBuild.Parse(r.Build, build.Gun); name = r.Name; text = M.Describe(now); }
            else if (r.Part != null) { note = build.Also(r.Slot, r.Part.Id); now.Fit(r.Slot, r.Part.Id); name = r.Part.Name; text = r.Slot == GunSlot.Paint ? "Paint for the whole gun. It changes nothing else." : r.Part.Text; }
            else if (r.Save) { name = "Save this build"; }
            else was = new GunBuild(build.Gun);                                                           // the slots: your gun against the plain one
            detailName.text = name; detailText.text = text;
            detailNote.text = note.Length > 0 ? note : r.Part == null && r.Build == null ? keep != null ? "Compared with the standard parts. This soldier brings it like this." : "Compared with the standard parts. You carry it like this from your next deployment." : now.Launcher ? now.SecondText : "";
            detailNote.color = note.Length > 0 ? Theme.Warning : Theme.TextSecondary;
            var l = new List<KeyValuePair<string, string>>(); LoadoutScreen.PartFacts(l, entry, was, now); facts.Set(l);
            GunStage.Set(now, page == Page.Parts ? open : null, false);
        }

        // ---------------------------------------------------------------- review pictures (DeployTour, tools/loadout_lab)
        internal void TourState(string state)
        {
            page = state == "paint" ? Page.Paint : state == "builds" ? Page.Builds : Page.Parts; open = state == "part" ? GunSlot.Sight : (GunSlot?)null; GunStage.Set(build, open, true); Rebuild(null);
        }
    }
}
