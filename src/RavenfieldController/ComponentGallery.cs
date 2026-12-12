// Developer-only UI component gallery (design system section 10; UI Kit 2.0 production gallery, UX-03a).
// Every example here is a real production component (Kit, KitControls, SettingsPanel, ActionMenu, RenameBox,
// PromptView, Selection.Mark, Icons); focus examples are ringed by MenuNav's own ring code (FocusPreview), so
// nothing is a separately drawn approximation. Pages follow the approved HTML gallery: Foundations, Controls,
// States, Browser, List & detail, Dialogs, Glyphs. Browser and List & detail use the installed maps and
// mutators read-only; their toggles and selections are local to the gallery and never saved.
// Off by default: config Debug.ComponentGallery = true, then F9 in any menu outside a match opens it. The review key (F6) saves every page.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class ComponentGallery : KitScreen
    {
        public static readonly ComponentGallery Instance = new ComponentGallery();
        static readonly string[] TabNames = { "FOUNDATIONS", "CONTROLS", "STATES", "BROWSER", "LIST & DETAIL", "DIALOGS", "GLYPHS" };
        static readonly string[] DeviceNames = { "Auto", "Xbox", "PlayStation", "Keyboard" };
        int tab, deviceMode;
        bool longText, compact;
        RectTransform content;
        ScrollRect scroll;

        protected override void Build()
        {
            content = Kit.VScroll(Body, "Gallery", out scroll);
            Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.VLayout(content, Tokens.Space.L, 4);
        }

        public override void OnShown()
        {
            Rebuild();
            base.OnShown();
        }

        public override void OnHidden() { Glyphs.ForceDevice = null; }

        public override bool OnTab(int dir) { tab = (tab + dir + TabNames.Length) % TabNames.Length; Rebuild(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) { CycleDevice(); return false; }
            if (pad.Pressed(Btn.Y)) { longText = !longText; Rebuild(); }
            if (pad.Pressed(Btn.Back)) { compact = !compact; Rebuild(); }
            if (filters != null && (pad.LTPressed || pad.RTPressed)) { filters.Cycle(pad.LTPressed ? -1 : 1); return false; }
            return false;
        }

        void CycleDevice()
        {
            deviceMode = (deviceMode + 1) % DeviceNames.Length;
            Glyphs.ForceDevice = deviceMode == 0 ? (PromptDevice?)null : (PromptDevice)(deviceMode - 1);
            Rebuild();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (demo != null && demo.DefOf(focus) != null) demo.AddPrompts(p, demo.DefOf(focus));
            else if (focus != null && focus.GetComponent<KitSearch>() != null) p.Add(new KeyValuePair<string, string>("A", "Search"));
            else if (focus != null && focus.GetComponent<KitListItem>() != null && tab == 4) p.Add(new KeyValuePair<string, string>("A", "Toggle"));
            else if (focus != null && focus.GetComponent<KitCardTile>() != null) p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (filters != null) p.Add(new KeyValuePair<string, string>("LT", "Filter"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Section"));
            p.Add(new KeyValuePair<string, string>("X", "Prompts: " + DeviceNames[deviceMode]));
            p.Add(new KeyValuePair<string, string>("Y", longText ? "Short text" : "Long text"));
            p.Add(new KeyValuePair<string, string>("View", compact ? "Wide layout" : "Compact layout"));
            p.Add(new KeyValuePair<string, string>("B", "Close"));
        }

        void Rebuild()
        {
            TitleText.text = "COMPONENT GALLERY";
            SubText.text = "UI Kit 2.0  ·  tokens " + Tokens.Revision + "  ·  prompts: " + DeviceNames[deviceMode] + (compact ? "  ·  compact" : "") + (longText ? "  ·  long text" : "");
            Kit.Clear(TabRow);
            Kit.Glyph(TabRow, "LB");
            for (int i = 0; i < TabNames.Length; i++) { int idx = i; Kit.Tab(TabRow, TabNames[i], i == tab, () => { tab = idx; Rebuild(); }); }
            Kit.Glyph(TabRow, "RB");
            Kit.Clear(content);
            demo = null; filters = null; detail = null; tiles.Clear(); artQueue.Clear(); items.Clear();
            switch (tab)
            {
                case 0: Foundations(); break;
                case 1: Controls(); break;
                case 2: States(); break;
                case 3: Browser(); break;
                case 4: ListDetail(); break;
                case 5: Dialogs(); break;
                default: GlyphSection(); break;
            }
            scroll.verticalNormalizedPosition = 1f;
            GameObject first = null;
            foreach (var b in content.GetComponentsInChildren<Button>()) { if (!b.isActiveAndEnabled || !b.IsInteractable() || b.GetComponent<FocusPreview>() != null) continue; first = b.gameObject; break; }
            if (first != null) MenuNav.RequestFocus(first);
        }

        string L(string s) => longText ? s + " with a much longer label that has to wrap or truncate cleanly" : s;

        // ---------- building blocks (layout only; every visible control below is a production component) ----------
        RectTransform Section(string title)
        {
            var h = Kit.Txt(Kit.Child("Heading " + title, content), title, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft);
            h.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            return Row();
        }

        RectTransform Row(float height = -1f, Transform parent = null)
        {
            var go = Kit.Child("Row", parent ?? content);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = Tokens.Metrics.CardGap; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            if (height > 0) go.AddComponent<LayoutElement>().preferredHeight = height;
            return (RectTransform)go.transform;
        }

        static RectTransform Column(Transform parent, float width, float height)
        {
            var go = Kit.Child("Column", parent);
            var le = go.AddComponent<LayoutElement>();
            if (width > 0) le.preferredWidth = width; else le.flexibleWidth = 1;
            if (height > 0) le.preferredHeight = height;
            var v = go.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.M;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        static GameObject Box(RectTransform row, float w, float h, Color fill)
        {
            var go = Kit.Child("Box", row);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = w; le.preferredHeight = h;
            Kit.Img(go, fill, true);
            return go;
        }

        static Text Caption(Transform parent, string s, int size, Color c, TextAnchor a, float top = 0f)
        {
            var t = Kit.Label(parent, s, size, FontStyle.Bold, c, a, Vector2.zero, Vector2.one, new Vector2(Tokens.Metrics.CardPadding, 6), new Vector2(-Tokens.Metrics.CardPadding, -6 - top));
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        // A static state example: the real component, its Button switched off (keeps the drawn state still, not a
        // focus target); focused = MenuNav's own ring via FocusPreview.
        static void Still(GameObject go, bool focused, Color fill)
        {
            var b = go.GetComponent<Button>();
            if (b != null) b.enabled = false;
            var img = go.GetComponent<Image>(); if (img != null) img.color = fill;
            if (focused) go.AddComponent<FocusPreview>();
        }

        // ---------- pages ----------
        void Foundations()
        {
            var row = Section("COLOR TOKENS");
            int n = 0;
            foreach (var f in typeof(Tokens.Colors).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (n++ % 6 == 0 && n > 1) row = Row();
                int hex = (int)f.GetValue(null);
                var card = Box(row, 230, 92, Theme.Surface);
                var sw = Kit.Child("Swatch", card.transform);
                Kit.Fill(sw, new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 10), new Vector2(82, -10));
                Kit.Img(sw, Theme.Hex(hex), true);
                Kit.Label(card.transform, f.Name, Tokens.TypeScale.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(94, 10), new Vector2(-8, -14));
                // UI Kit 2.0 D1: confirmed selection is neutral; this token only fills the Match EDITING band (kept until UX-03).
                string note = f.Name == "SelectedSurface" ? "  ·  legacy, Match band only" : "";
                Kit.Label(card.transform, "#" + hex.ToString("X6") + note, Tokens.TypeScale.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(94, 14), new Vector2(-8, -10));
            }
            Section("SCRIMS AND BACKINGS (over a Thumbnail stripe)");
            var sr = Row(80);
            foreach (var kv in new[] { new KeyValuePair<string, Color>("ModalScrim", Theme.ModalScrim), new KeyValuePair<string, Color>("PauseScrim", Theme.PauseScrim), new KeyValuePair<string, Color>("HudBacking", Theme.HudBacking) })
            {
                var b = Box(sr, 300, 80, Theme.Thumbnail);
                var o = Kit.Child("Over", b.transform); Kit.Fill(o, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, -26));
                Kit.Img(o, kv.Value, false);
                Caption(b.transform, kv.Key, Tokens.TypeScale.SmallStatus, Theme.TextPrimary, TextAnchor.UpperLeft);
            }

            row = Section("CORNER RADII (Kit.Round: controls " + Tokens.Metrics.SmallRadius + ", panels " + Tokens.Metrics.PanelRadius + ", dialogs " + Tokens.Metrics.ModalRadius + ")");
            foreach (var kv in new[] { new KeyValuePair<string, Kit.Radius>("Control", Kit.Radius.Control), new KeyValuePair<string, Kit.Radius>("Panel", Kit.Radius.Panel), new KeyValuePair<string, Kit.Radius>("Dialog", Kit.Radius.Modal) })
            {
                var b = Box(row, 220, 96, Theme.Interactive);
                Kit.Round(b.GetComponent<Image>(), kv.Value);
                Caption(b.transform, kv.Key + "  " + Kit.RadiusOf(kv.Value), Tokens.TypeScale.Secondary, Theme.TextPrimary, TextAnchor.MiddleCenter);
            }

            row = Section("ICONS (Lucide " + "1.90.0" + ", registry ids; tinted TextPrimary / TextSecondary / Accent / Danger)");
            n = 0;
            foreach (var f in typeof(IconId).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (n++ % 8 == 0 && n > 1) row = Row();
                string id = (string)f.GetValue(null);
                var cell = Box(row, 196, 56, Theme.Surface);
                var h = cell.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(12, 8, 0, 0); h.spacing = 10; h.childAlignment = TextAnchor.MiddleLeft;
                h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
                Icons.Make(cell.transform, id, 24f, n % 4 == 1 ? Theme.TextPrimary : n % 4 == 2 ? Theme.TextSecondary : n % 4 == 3 ? Theme.Accent : Theme.Danger, "?");
                var t = Kit.Txt(Kit.Child("Id", cell.transform), id, Tokens.TypeScale.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredWidth = 140;
            }
            row = Row();
            var unk = Box(row, 420, 56, Theme.Surface);
            var uh = unk.AddComponent<HorizontalLayoutGroup>(); uh.padding = new RectOffset(12, 8, 0, 0); uh.spacing = 10; uh.childAlignment = TextAnchor.MiddleLeft;
            uh.childControlWidth = uh.childControlHeight = true; uh.childForceExpandWidth = uh.childForceExpandHeight = false;
            Icons.Make(unk.transform, "no-such-icon", 24f, Theme.TextSecondary, "?");
            var ut = Kit.Txt(Kit.Child("Id", unk.transform), "unknown id: text fallback", Tokens.TypeScale.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            ut.gameObject.AddComponent<LayoutElement>().preferredWidth = 300;

            Section("TYPE SCALE (" + Tokens.TypeScale.Family + " in the spec; the game's font here)");
            foreach (var f in typeof(Tokens.TypeScale).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.FieldType != typeof(int)) continue;
                int size = (int)f.GetValue(null);
                var t = Kit.Txt(Kit.Child("Type " + f.Name, content), L(f.Name + "  " + size), size, f.Name == "Body" || f.Name == "Secondary" ? FontStyle.Normal : FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = size * 1.5f;
            }
            Section("TEXT COLORS");
            var tr = Row(34);
            foreach (var kv in new[] { new KeyValuePair<string, Color>("Primary", Theme.TextPrimary), new KeyValuePair<string, Color>("Secondary", Theme.TextSecondary), new KeyValuePair<string, Color>("Disabled", Theme.TextDisabled), new KeyValuePair<string, Color>("Success", Theme.Success), new KeyValuePair<string, Color>("Warning", Theme.Warning), new KeyValuePair<string, Color>("Danger", Theme.Danger), new KeyValuePair<string, Color>("Accent", Theme.Accent) })
            {
                var t = Kit.Txt(Kit.Child("Text", tr), kv.Key, Tokens.TypeScale.Body, FontStyle.Normal, kv.Value, TextAnchor.MiddleLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredWidth = 160;
            }

            Section("SPACING SCALE");
            foreach (var f in typeof(Tokens.Space).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                float v = (float)f.GetValue(null);
                var r = Row(24);
                var t = Kit.Txt(Kit.Child("Name", r), f.Name + "  " + v, Tokens.TypeScale.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
                Box(r, v * 4f, 16, Theme.Accent);
            }
            Section("METRICS");
            foreach (var f in typeof(Tokens.Metrics).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var t = Kit.Txt(Kit.Child("Metric", content), f.Name + "   " + f.GetValue(null), Tokens.TypeScale.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 26;
            }
        }

        // ---------- CONTROLS: buttons, the production Settings rows (UX-01 direct input, UX-02 sliders), inputs ----------
        SettingsPanel demo;
        bool dToggle = true; int dShort = 1, dNumber = 50, dLong = 2, dMin = 0, dMax = 150, dChanged = 70;
        static readonly string[] ShortNames = { "Low", "Medium", "High" };
        static readonly string[] LongNames = { "White", "Green", "Yellow", "Orange", "Red", "Cyan", "Magenta", "Blue" };
        string query = "";
        KitFilters filters;

        void Controls()
        {
            var row = Section("BUTTONS (live)");
            Kit.Button(row, L("Primary action"), Kit.Style.Primary, () => Toast.Show("PRIMARY"), 0f);
            Kit.Button(row, L("Secondary"), Kit.Style.Secondary, null, 0f);
            Kit.Button(row, L("Outline"), Kit.Style.Outline, null, 0f);
            Kit.Button(row, L("Delete"), Kit.Style.Danger, null, 0f);
            Kit.Button(row, L("Ghost"), Kit.Style.Ghost, null, 0f);
            var dis = Kit.Button(row, L("Disabled"), Kit.Style.Secondary, null, 0f); Kit.SetEnabled(dis, false, Kit.Style.Secondary);
            row = Section("BUTTONS WITH ICONS (live)");
            Kit.Button(row, "START", Kit.Style.Primary, null, 0f, IconId.Play);
            Kit.Button(row, L("Save preset"), Kit.Style.Secondary, null, 0f, IconId.Save);
            Kit.Button(row, L("Reset to default"), Kit.Style.Outline, null, 0f, IconId.RotateCcw);
            Kit.Button(row, L("Delete list"), Kit.Style.Danger, null, 0f, IconId.Trash2);
            var di = Kit.Button(row, L("Locked"), Kit.Style.Secondary, null, 0f, IconId.Lock); Kit.SetEnabled(di, false, Kit.Style.Secondary);

            row = Section("SETTING ROWS (live, the real SettingsPanel as in Settings: A toggles, left/right steps, hold repeats, mouse drags, X resets)");
            var box = Kit.Child("Rows box", content);
            box.AddComponent<LayoutElement>().preferredHeight = 15 * (Tokens.Metrics.SettingsRowHeight + 6) + 3 * 52;
            demo = new SettingsPanel(box.transform, true) { Direct = true };
            Kit.Fill(demo.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            demo.Set(new List<SettingDef>
            {
                new SettingDef { Label = "CONTROL TYPES", Header = true },
                new SettingDef { Label = L("Auto reload"), IsToggle = true, IsOn = () => dToggle, Value = () => dToggle ? "On" : "Off", Change = d => dToggle = !dToggle },
                new SettingDef { Label = L("Music volume"), IsNumber = true, Value = () => dNumber + "%", Fraction = () => dNumber / 100f, Change = d => dNumber = Mathf.Clamp(dNumber + d * 5, 0, 100), SetFraction = f => dNumber = Mathf.RoundToInt(f * 20f) * 5, Sub = () => "Left / right adjusts directly · no edit mode" },
                new SettingDef { Label = L("Graphics quality"), Choices = () => ShortNames, ChoiceIndex = () => dShort, Value = () => ShortNames[dShort], Change = d => dShort = (dShort + d + 3) % 3 },
                new SettingDef { Label = L("Crosshair color (A opens the list)"), Choices = () => LongNames, ChoiceIndex = () => dLong, Value = () => LongNames[dLong], Change = d => dLong = (dLong + d + LongNames.Length) % LongNames.Length },
                new SettingDef { Label = L("Advanced calibration"), RouteLabel = "Open", Value = () => "", Activate = () => Toast.Show("ROUTE OPENED") },
                new SettingDef { Label = L("Vehicle type tuning"), RouteLabel = "Open", Value = () => "Helicopter", Activate = () => Toast.Show("ROUTE OPENED") },
                new SettingDef { Label = L("Clear all overrides"), IsAction = true, RouteLabel = "Clear", Value = () => "Clear", Activate = () => Toast.Show("ACTION RUN") },
                new SettingDef { Label = "SLIDER STATES", Header = true },
                new SettingDef { Label = L("Minimum"), IsNumber = true, Value = () => dMin + "%", Fraction = () => dMin / 100f, Change = d => dMin = Mathf.Clamp(dMin + d * 5, 0, 100), SetFraction = f => dMin = Mathf.RoundToInt(f * 20f) * 5 },
                new SettingDef { Label = L("Maximum"), IsNumber = true, Value = () => dMax + "%", Fraction = () => (dMax - 50) / 100f, Change = d => dMax = Mathf.Clamp(dMax + d * 5, 50, 150), SetFraction = f => dMax = 50 + Mathf.RoundToInt(f * 20f) * 5 },
                new SettingDef { Label = L("HUD scale (changed, pending Apply)"), IsNumber = true, Value = () => dChanged + "%", Fraction = () => dChanged / 100f, IsChanged = () => dChanged != 50, IsOverridden = () => dChanged != 50, Change = d => dChanged = Mathf.Clamp(dChanged + d * 5, 0, 100), SetFraction = f => dChanged = Mathf.RoundToInt(f * 20f) * 5, Reset = () => dChanged = 50 },
                new SettingDef { Label = L("Aim strength"), IsNumber = true, Value = () => "40%", Fraction = () => 0.4f, Change = d => { }, SetFraction = f => { }, Locked = () => "Enable aim assist first" },
                new SettingDef { Label = "OTHER STATES", Header = true },
                new SettingDef { Label = L("Stepper, unsaved change"), Choices = () => ShortNames, ChoiceIndex = () => 2, Value = () => ShortNames[2], IsChanged = () => true, Change = d => { } },
                new SettingDef { Label = L("Locked toggle"), IsToggle = true, IsOn = () => false, Value = () => "Off", Change = d => { }, Locked = () => "Only available in the main menu" },
                new SettingDef { Label = L("Info with a second line"), Value = () => "Xbox Series X", Sub = () => "Controller settings saved for this model" },
            });

            row = Section("SEARCH (A opens the on-screen keyboard; live filter) AND FILTER PILLS (LT / RT, click)");
            var col = Column(content, 0, -1);
            var srow = Row(Tokens.Metrics.MinimumControlHeight, col);
            KitControls.SearchField(srow, "SEARCH INSTALLED CONTENT", L("Search installed content…"), () => query, s => query = s);
            var frow = Row(Tokens.Metrics.MinimumControlHeight, col);
            filters = KitControls.FilterPills(frow, new[] { "All", "Favorites", "Recent", "Official", L("Custom") }, 0, i => Toast.Show("FILTER " + i));

            row = Section("TABS (current = off-white underline and bright label; focus = Accent ring)");
            Kit.Tab(row, "MATCH", true, null);
            Kit.Tab(row, "ROTATION", false, null);
            Kit.Tab(row, L("ARMIES & MUTATORS"), false, null);
        }

        // ---------- STATES: focus, selection, current, disabled, changed, destructive (spec 6.1.1) ----------
        void States()
        {
            var cols = Row(-1);
            var left = Column(cols, 860, -1);
            var right = Column(cols, 0, -1);
            Head(left, "FOCUS ≠ SELECTION (list items; static, ringed by MenuNav's real focus ring)");
            var it = KitControls.ListItem(left, L("Default"), "Neutral interactive surface");
            Still(it.gameObject, false, Theme.Interactive);
            it = KitControls.ListItem(left, L("Focused"), "Orange outline, no mutation");
            Still(it.gameObject, true, Theme.InteractiveSelected);
            it = KitControls.ListItem(left, L("Selected"), "Persistent confirmed choice");
            Still(it.gameObject, false, Theme.Interactive); Selection.Mark(it.gameObject, true, Theme.Interactive); it.Status.text = Theme.Rich(Tokens.Colors.Success) + "Selected</color>"; it.Status.rectTransform.offsetMax = new Vector2(-48, 0);
            it = KitControls.ListItem(left, L("Focused + selected"), "Both states remain distinguishable");
            Still(it.gameObject, true, Theme.Interactive); Selection.Mark(it.gameObject, true, Theme.Interactive); it.Status.text = Theme.Rich(Tokens.Colors.Success) + "Selected</color>"; it.Status.rectTransform.offsetMax = new Vector2(-48, 0);
            it = KitControls.ListItem(left, L("Unavailable · LOCKED"), "Only available in the main menu.", IconId.Lock);
            Still(it.gameObject, false, Theme.InteractiveDisabled); it.Title.color = Theme.TextDisabled;
            it = KitControls.ListItem(left, L("Changed · pending Apply"), "Saved value: 100%");
            Still(it.gameObject, false, Theme.Interactive); it.Status.text = Theme.Rich(Tokens.Colors.Warning) + "●  Unsaved</color>";
            it = KitControls.ListItem(left, L("Delete map list"), "Destructive: asks first, Cancel focused", IconId.Trash2);
            Still(it.gameObject, false, Theme.Interactive); it.Title.color = Theme.Danger; it.Icon.color = Theme.Danger;
            var br = Row(Tokens.Metrics.PrimaryButtonHeight + 12, left);
            var pf = Kit.Button(br, L("Focused primary"), Kit.Style.Primary, null, 0f); Still(pf.gameObject, true, Theme.Accent);
            var pn = Kit.Button(br, L("Primary"), Kit.Style.Primary, null, 0f); Still(pn.gameObject, false, Theme.Accent);
            Kit.Button(br, L("Destructive action"), Kit.Style.Danger, null, 0f);

            Head(right, "CURRENT TAB vs FOCUS");
            var tr = Row(56, right);
            Kit.Tab(tr, "MATCH", true, null);
            Kit.Tab(tr, "ROTATION", false, null);
            Kit.Tab(tr, "ARMIES", false, null);
            var focusedTab = tr.GetChild(1).gameObject; focusedTab.GetComponent<Button>().enabled = false; focusedTab.AddComponent<FocusPreview>();
            Note(right, "Neutral underline = current page; orange ring = navigation focus (here on ROTATION).");
            Head(right, "SWITCHES (production rows)");
            var sw = KitControls.ListItem(right, L("Dynamic weather"));
            Still(sw.gameObject, false, Theme.Interactive); KitControls.SetTrailingSwitch(sw, true, false); sw.Status.text = "On";
            sw = KitControls.ListItem(right, L("Enhanced blood"));
            Still(sw.gameObject, false, Theme.Interactive); KitControls.SetTrailingSwitch(sw, false, false); sw.Status.text = "Off";
            sw = KitControls.ListItem(right, L("Host-only rule"), "Locked: only the host can change it");
            Still(sw.gameObject, false, Theme.InteractiveDisabled); KitControls.SetTrailingSwitch(sw, true, true); sw.Status.text = "On"; sw.Title.color = Theme.TextDisabled;
            Head(right, "STATUS (icon + word; green only when confirmed)");
            var st = Row(32, right);
            KitControls.Status(st, StatusKind.Confirmed, "Ready");
            KitControls.Status(st, StatusKind.Pending, "Waiting for host");
            KitControls.Status(st, StatusKind.Locked, "Host only");
            st = Row(32, right);
            KitControls.Status(st, StatusKind.Warning, "Version mismatch");
            KitControls.Status(st, StatusKind.Error, "Failed to load");
            KitControls.Status(st, StatusKind.Offline, "Disconnected");
        }

        void Head(Transform parent, string s)
        {
            var h = Kit.Txt(Kit.Child("Heading", parent), s, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft);
            h.horizontalOverflow = HorizontalWrapMode.Wrap; h.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
        }
        void Note(Transform parent, string s)
        {
            var t = Kit.Txt(Kit.Child("Note", parent), s, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
        }

        // ---------- BROWSER template: filters, search, card grid of the installed maps, focused-item detail ----------
        KitDetail detail;
        readonly Dictionary<GameObject, MapEntryData> tiles = new Dictionary<GameObject, MapEntryData>();
        readonly Queue<KeyValuePair<KitCardTile, MapEntryData>> artQueue = new Queue<KeyValuePair<KitCardTile, MapEntryData>>();
        GameObject shownFocus;
        int browserFilter;
        static readonly string[] BrowserFilters = { "All", "Favorites", "Official", "Custom" };

        void Browser()
        {
            var head = Row(Tokens.Metrics.MinimumControlHeight);
            var title = Kit.Txt(Kit.Child("Title", head), "SELECT BATTLEFIELD", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            filters = KitControls.FilterPills(head, BrowserFilters, browserFilter, i => { browserFilter = i; Rebuild(); });
            var body = compact ? Column(content, 0, CompactBody) : Row(660);
            var left = Column(body, compact ? 0 : 1140, compact ? -1 : 660);
            if (compact) left.GetComponent<LayoutElement>().flexibleHeight = 1;
            var sr = Row(Tokens.Metrics.MinimumControlHeight, left);
            KitControls.SearchField(sr, "SEARCH MAPS", "Search maps…", () => query, s => { query = s; Rebuild(); });
            var grid = Kit.Child("Grid", left);
            var gle = grid.AddComponent<LayoutElement>(); gle.preferredHeight = compact ? 2 * 188 + Tokens.Space.M : 600; gle.flexibleHeight = 1;
            var gl = grid.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(compact ? 240 : 366, 188); gl.spacing = new Vector2(Tokens.Space.M, Tokens.Space.M);
            var maps = BrowserMaps();
            foreach (var m in maps.Take(compact ? 9 : 9))
            {
                var t = KitControls.CardTile(grid.transform, Lookup.MapName(m));
                tiles[t.gameObject] = m; artQueue.Enqueue(new KeyValuePair<KitCardTile, MapEntryData>(t, m));
                var tile = t.gameObject;
                t.Button.onClick.AddListener(() => { foreach (var k in tiles.Keys) Selection.Mark(k, k == tile, Theme.Interactive); });
            }
            // Fixtures, labelled as such: the honest missing-art fallback and a long custom name.
            var miss = KitControls.CardTile(grid.transform, "Example: map without preview art");
            tiles[miss.gameObject] = null;
            var lng = KitControls.CardTile(grid.transform, "Example: Operation Long Custom Map Name From A Workshop Pack (Night Edition)");
            tiles[lng.gameObject] = null;
            if (maps.Count == 0) KitControls.EmptyState(grid.transform, query.Length > 0 ? EmptyKind.Filtered : EmptyKind.Empty, query.Length > 0 ? "No maps match \"" + query + "\"" : "No maps in this filter", query.Length > 0 ? "Clear the search or pick another filter." : "Pick another filter.", query.Length > 0 ? "Clear search" : null, () => { query = ""; Rebuild(); });
            detail = KitControls.DetailPanel(body, "SELECT MAP", Kit.Style.Primary, () => Toast.Show("GALLERY: NOTHING IS CHANGED"), true, compact);
            var dle = detail.Root.gameObject.AddComponent<LayoutElement>();
            if (compact) dle.preferredHeight = CompactDetail; else { dle.preferredWidth = 640; dle.preferredHeight = 660; }
            shownFocus = null;
            ShowDetail(tiles.Keys.FirstOrDefault());
        }

        List<MapEntryData> BrowserMaps()
        {
            List<MapEntryData> all;
            try { all = Lookup.Maps(); } catch { all = new List<MapEntryData>(); }
            var favs = MatchScreen.Favorites;
            IEnumerable<MapEntryData> q = all.OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => Lookup.MapName(m));
            if (browserFilter == 1) q = q.Where(m => favs.Contains(m.sceneName));
            else if (browserFilter == 2) q = q.Where(m => m.IsOfficial());
            else if (browserFilter == 3) q = q.Where(m => !m.IsOfficial());
            if (query.Trim().Length > 0) q = q.Where(m => Lookup.MapName(m).IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
            return q.ToList();
        }

        void ShowDetail(GameObject focus)
        {
            if (detail == null || focus == shownFocus) return;
            shownFocus = focus;
            MapEntryData m;
            if (focus == null || !tiles.TryGetValue(focus, out m)) return;
            var tile = focus.GetComponent<KitCardTile>();
            if (m == null) { detail.Set(tile.Title.text, "Fixture: no real map behind this card", "Missing metadata is left out, never invented.", null); return; }
            var f = MapGrid.FactsFor(m, 0, null);
            Sprite art = null; try { art = m.GetOrLoadImage(); } catch { }
            detail.Set(Lookup.MapName(m), MapQuery.MetaLine(f) + (MapQuery.Tags(f).Length > 0 ? "    " + MapQuery.Tags(f) : ""), m.IsOfficial() ? "Official map" : (string.IsNullOrEmpty(f.Mod) ? "Custom map" : "From " + f.Mod), art);
        }

        // ---------- LIST & DETAIL template: the installed mutators (gallery-local on/off, nothing saved) ----------
        readonly List<KitListItem> items = new List<KitListItem>();
        readonly HashSet<string> localOn = new HashSet<string>();
        int listFilter;
        List<MutatorEntryData> shownMutators = new List<MutatorEntryData>();

        void ListDetail()
        {
            List<MutatorEntryData> all = (ModManager.instance != null && ModManager.instance.loadedMutators != null ? ModManager.instance.loadedMutators : new List<MutatorEntryData>())
                .Where(m => m != null && m.isVisible).OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => m.name).ToList();
            var head = Row(Tokens.Metrics.MinimumControlHeight);
            var title = Kit.Txt(Kit.Child("Title", head), "MUTATORS", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var cnt = Kit.Txt(Kit.Child("Count", head), localOn.Count + " enabled here (gallery only)", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);
            cnt.gameObject.AddComponent<LayoutElement>().preferredWidth = 360;
            var body = compact ? Column(content, 0, CompactBody) : Row(660);
            var left = Column(body, compact ? 0 : 1000, compact ? -1 : 660);
            if (compact) left.GetComponent<LayoutElement>().flexibleHeight = 1;
            var fr = Row(Tokens.Metrics.MinimumControlHeight, left);
            filters = KitControls.FilterPills(fr, new[] { "All", "Enabled", "Disabled" }, listFilter, i => { listFilter = i; Rebuild(); });
            var sr = Row(Tokens.Metrics.MinimumControlHeight, left);
            KitControls.SearchField(sr, "SEARCH MUTATORS", "Search mutators…", () => query, s => { query = s; Rebuild(); });
            shownMutators = all.Where(m => listFilter == 0 || (listFilter == 1) == localOn.Contains(m.name ?? ""))
                .Where(m => query.Trim().Length == 0 || (m.name ?? "").IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            var list = new KitList(left, "Mutators", Tokens.Space.S, r =>
            {
                var it = KitControls.ListItem(r, "", "x");
                return it.gameObject;
            }, (go, i) => BindMutator(go.GetComponent<KitListItem>(), shownMutators[i]));
            var lle = list.Rect.gameObject.AddComponent<LayoutElement>(); lle.flexibleHeight = 1; lle.preferredHeight = compact ? 240 : 500;
            list.SetCount(shownMutators.Count);
            for (int i = 0; i < list.Count; i++) items.Add(list.Row(i).GetComponent<KitListItem>());
            if (shownMutators.Count == 0)
                KitControls.EmptyState(left, all.Count == 0 ? EmptyKind.Empty : EmptyKind.Filtered,
                    all.Count == 0 ? "No mutators installed" : "Nothing matches", all.Count == 0 ? "Mutators come with Workshop content." : "Clear the search or pick another filter.",
                    all.Count == 0 ? null : "Show all", () => { query = ""; listFilter = 0; Rebuild(); });
            // The one action this gallery really supports: gallery-local on/off (nothing saved). No Configure here:
            // mutator configuration is not part of this template.
            detail = KitControls.DetailPanel(body, "ENABLE", Kit.Style.Secondary, () => ToggleShownMutator(), false, compact);
            var dle = detail.Root.gameObject.AddComponent<LayoutElement>();
            if (compact) dle.preferredHeight = CompactDetail; else { dle.preferredWidth = 780; dle.preferredHeight = 660; }
            shownFocus = null;
            ShowMutator(items.Count > 0 ? items[0].gameObject : null);
        }

        void BindMutator(KitListItem it, MutatorEntryData m)
        {
            string name = m.name ?? "";
            it.Title.text = L(name);
            it.Meta.text = m.IsOfficial() ? "Official" : (m.GetModTitle() ?? "Workshop");
            bool on = localOn.Contains(name);
            KitControls.SetTrailingSwitch(it, on, false);
            it.Status.text = on ? "On" : "Off";
            it.Button.onClick.RemoveAllListeners();
            it.Button.onClick.AddListener(() =>
            {
                if (!localOn.Remove(name)) localOn.Add(name);
                bool now = localOn.Contains(name);
                KitControls.SetTrailingSwitch(it, now, false); it.Status.text = now ? "On" : "Off";
                shownFocus = null; ShowMutator(it.gameObject);
            });
        }

        void ShowMutator(GameObject focus)
        {
            if (detail == null || focus == shownFocus) return;
            var it = focus != null ? focus.GetComponent<KitListItem>() : null;
            if (it == null) return;
            shownFocus = focus;
            int i = items.IndexOf(it);
            if (i < 0 || i >= shownMutators.Count) return;
            var m = shownMutators[i];
            bool on = localOn.Contains(m.name ?? "");
            shownMutator = i;
            detail.Set(m.name, m.IsOfficial() ? "Official" : (m.GetModTitle() ?? ""), string.IsNullOrEmpty(m.description) ? "No description." : m.description, null, false);
            Kit.Clear(detail.StatusRow);
            KitControls.Status(detail.StatusRow, on ? StatusKind.Confirmed : StatusKind.Info, on ? "Enabled" : "Disabled");
            detail.SetAction(on ? "DISABLE" : "ENABLE");
        }

        int shownMutator = -1;
        void ToggleShownMutator()
        {
            if (shownMutator < 0 || shownMutator >= items.Count) return;
            items[shownMutator].Button.onClick.Invoke();   // same path as A on the row
        }

        // Compact layouts (View): the list or grid is bounded and the detail is a band under it, all inside one
        // screen at 1080 logical height (1280x800 included), so details and the action never need a scroll.
        const float CompactBody = 700f, CompactDetail = 200f;

        // Lazy art (two pictures a frame) and the detail panel following focus (focus never changes selection).
        public override void Tick()
        {
            for (int n = 0; n < 2 && artQueue.Count > 0; n++)
            {
                var kv = artQueue.Dequeue();
                if (kv.Key == null) continue;
                Sprite s = null; try { s = kv.Value.GetOrLoadImage(); } catch { }
                KitControls.SetTileArt(kv.Key, s);
            }
            var f = MenuNav.CurrentFocus;
            if (tab == 3 && f != null && tiles.ContainsKey(f)) ShowDetail(f);
            if (tab == 4 && f != null && f.GetComponent<KitListItem>() != null) ShowMutator(f);
            if (shotScroll >= 0f && scroll != null) scroll.verticalNormalizedPosition = shotScroll;   // review-key plan: hold the page at top/bottom
        }
        float shotScroll = -1f;

        // ---------- DIALOGS and empty / missing / error states ----------
        void Dialogs()
        {
            var row = Section("DIALOGS (live: the top dialog owns input, B cancels, focus returns to the opener)");
            Kit.Button(row, "Unsaved changes", Kit.Style.Secondary, () => ActionMenu.Show("Unsaved changes", "Apply your pending settings before leaving?", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Apply & exit", null),
                new KeyValuePair<string, Action>("Discard & exit", null),
                new KeyValuePair<string, Action>("Keep editing", null),
            }, 2), 0f);
            Kit.Button(row, "Confirm delete", Kit.Style.Danger, () => ActionMenu.Show(L("Delete this map list?"), "It is removed from the rotation. This cannot be undone.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Delete this list", null),
            }, 0), 0f);
            Kit.Button(row, "Text entry", Kit.Style.Secondary, () => RenameBox.Show("NAME", longText ? "A rather long map list name" : "Map list 1", s => { }), 0f);
            row = Section("EMPTY, FILTERED, MISSING AND FAILED (production EmptyState)");
            var grid = Kit.Child("States", content);
            grid.AddComponent<LayoutElement>().preferredHeight = 560;
            var gl = grid.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(880, 270); gl.spacing = new Vector2(Tokens.Space.XL, Tokens.Space.XL);
            Panel(grid.transform, p => KitControls.EmptyState(p, EmptyKind.Empty, "No favorites yet", L("R3 on a map adds it here."), null));
            Panel(grid.transform, p => KitControls.EmptyState(p, EmptyKind.Filtered, "No maps match \"snow\"", "Clear the search or change the filters.", "Clear search", () => Toast.Show("CLEARED")));
            Panel(grid.transform, p => KitControls.EmptyState(p, EmptyKind.Missing, "Map not installed", L("This list uses a Workshop map that is not loaded."), "Remove from list", () => Toast.Show("REMOVE")));
            Panel(grid.transform, p => KitControls.EmptyState(p, EmptyKind.Failed, "Couldn't load presets", "The file could not be read. Your other settings are fine.", "Retry", () => Toast.Show("RETRY")));
        }

        static void Panel(Transform parent, Action<Transform> fill)
        {
            var p = Kit.Child("Panel", parent);
            Kit.Img(p, Theme.Surface, true);
            var v = p.AddComponent<VerticalLayoutGroup>(); v.childAlignment = TextAnchor.MiddleCenter; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
            fill(p.transform);
        }

        void GlyphSection()
        {
            var row = Section("FACE, SHOULDER AND SYSTEM BUTTONS");
            int n = 0;
            foreach (var k in new[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Start", "View", "L3", "R3", "LS", "RS", "DUp", "DDown", "DLeft", "DRight", "DLR", "DAll" })
            {
                if (n++ % 6 == 0 && n > 1) row = Row();
                var cell = Box(row, 260, 54, Theme.Surface);
                var hl = Kit.Child("Prompt", cell.transform);
                Kit.Fill(hl, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-8, 0));
                var h = hl.AddComponent<HorizontalLayoutGroup>(); h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
                // Label = the name printed on the previewed device; the Reloaded button id follows when it differs.
                var dev = Glyphs.Device;
                string printed = PromptModel.ButtonName(k, dev == PromptDevice.Keyboard ? PromptDevice.Xbox : dev);
                string label = dev == PromptDevice.Keyboard ? "for " + printed : printed == k ? printed : printed + "  (" + k + ")";
                if (PromptModel.Parts(k, dev) == null)
                    Kit.Txt(Kit.Child("Unmapped", hl.transform), printed + "  ·  not mapped on keyboard", TS.Secondary, FontStyle.Normal, Theme.TextDisabled, TextAnchor.MiddleLeft);
                else PromptView.Make((RectTransform)hl.transform, k, label);
            }
            row = Section("PROMPT FORMS");
            foreach (var kv in new[] { new KeyValuePair<string, string>("A", "Select"), new KeyValuePair<string, string>("LB RB", "Tabs"), new KeyValuePair<string, string>("LT+RB", "Zoomed free-look"), new KeyValuePair<string, string>("hold:B", "Hold to end the map list"), new KeyValuePair<string, string>("LS", "Not on keyboard: left out") })
                PromptView.Make(row, kv.Key, L(kv.Value));
            row = Section("FALLBACK (art missing: the button's printed name)");
            PromptView.Keycap(row, PromptModel.ButtonName("A", PromptDevice.PlayStation), Tokens.Metrics.GlyphVisibleHeight);
            PromptView.Keycap(row, PromptModel.ButtonName("Start", PromptDevice.Xbox), Tokens.Metrics.GlyphVisibleHeight);
            PromptView.Keycap(row, "Enter", Tokens.Metrics.GlyphVisibleHeight);
            row = Section("ON THE PRIMARY BUTTON");
            Kit.Button(row, "DEPLOY AT B", Kit.Style.Primary, null, 260);
        }

        // UX-03a review shots (review key, F6, while the gallery is open): one picture per page, plus long text and compact variants.
        internal List<KeyValuePair<string, Action>> ShotPlan()
        {
            var p = new List<KeyValuePair<string, Action>>();
            for (int i = 0; i < TabNames.Length; i++)
            {
                int idx = i;
                p.Add(new KeyValuePair<string, Action>("gallery-" + (i + 1) + "-" + TabNames[i], () => { shotScroll = 1f; tab = idx; deviceMode = 0; Glyphs.ForceDevice = null; longText = false; compact = false; query = ""; Rebuild(); }));
            }
            // the long pages again, scrolled to the end (radii and icons; switches, sliders, search and tabs)
            p.Add(new KeyValuePair<string, Action>("gallery-1-FOUNDATIONS-end", () => { tab = 0; Rebuild(); shotScroll = 0f; }));
            p.Add(new KeyValuePair<string, Action>("gallery-2-CONTROLS-end", () => { tab = 1; Rebuild(); shotScroll = 0f; }));
            p.Add(new KeyValuePair<string, Action>("gallery-3-STATES-end", () => { tab = 2; Rebuild(); shotScroll = 0f; }));
            p.Add(new KeyValuePair<string, Action>("gallery-2-CONTROLS-long", () => { shotScroll = 1f; tab = 1; longText = true; Rebuild(); }));
            p.Add(new KeyValuePair<string, Action>("gallery-4-BROWSER-compact", () => { tab = 3; longText = false; compact = true; Rebuild(); }));
            p.Add(new KeyValuePair<string, Action>("gallery-5-LIST-compact", () => { tab = 4; compact = true; Rebuild(); }));
            p.Add(new KeyValuePair<string, Action>("gallery-6-DIALOG-open", () => { tab = 5; compact = false; Rebuild(); ActionMenu.Show("Unsaved changes", "Apply your pending settings before leaving?", new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Apply & exit", null), new KeyValuePair<string, Action>("Discard & exit", null), new KeyValuePair<string, Action>("Keep editing", null) }, 2); }));
            p.Add(new KeyValuePair<string, Action>("gallery-7-GLYPHS-playstation", () => { if (ActionMenu.Instance.IsOpen) ActionMenu.Instance.Close(); tab = 6; deviceMode = 2; Glyphs.ForceDevice = PromptDevice.PlayStation; Rebuild(); }));
            p.Add(new KeyValuePair<string, Action>("gallery-7-GLYPHS-keyboard", () => { shotScroll = -1f; tab = 6; deviceMode = 3; Glyphs.ForceDevice = PromptDevice.Keyboard; Rebuild(); }));
            return p;
        }

        // F9 opens the gallery from any menu when Debug.ComponentGallery is on.
        public static void HotkeyTick()
        {
            if (Plugin.Instance == null || !Plugin.Instance.ComponentGalleryOn) return;
            // Menus only: in a match Ravenfield's own F9 toggles its AI orders debug overlay (OrderManager).
            if (GameManager.instance != null && GameManager.instance.ingame) return;
            if (Input.GetKeyDown(KeyCode.F9) && !Instance.IsOpen) Instance.Open();
        }
    }
}
