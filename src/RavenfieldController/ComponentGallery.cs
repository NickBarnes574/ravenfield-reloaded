// Developer-only UI component gallery (design system section 10). Renders the real Kit components and
// prompts in every state, so a token or component change can be checked without playing through menus.
// Off by default: config Debug.ComponentGallery = true, then F9 in any menu opens it.
// Static state previews (hover, pressed, focused...) use the exact colors the live components use; the
// "Live" rows are real buttons to try with the pad or mouse.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class ComponentGallery : KitScreen
    {
        public static readonly ComponentGallery Instance = new ComponentGallery();
        static readonly string[] TabNames = { "FOUNDATIONS", "CONTROLS", "INTERACTION", "GAME", "GLYPHS", "DIALOGS" };
        static readonly string[] DeviceNames = { "Auto", "Xbox", "PlayStation", "Keyboard" };
        int tab, deviceMode;
        bool longText;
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
            p.Add(new KeyValuePair<string, string>("LB RB", "Section"));
            p.Add(new KeyValuePair<string, string>("X", "Prompts: " + DeviceNames[deviceMode]));
            p.Add(new KeyValuePair<string, string>("Y", longText ? "Short text" : "Long text"));
            p.Add(new KeyValuePair<string, string>("B", "Close"));
        }

        void Rebuild()
        {
            TitleText.text = "COMPONENT GALLERY";
            SubText.text = "Developer only  ·  tokens " + Tokens.Revision + "  ·  prompts: " + DeviceNames[deviceMode];
            Kit.Clear(TabRow);
            Kit.Glyph(TabRow, "LB");
            for (int i = 0; i < TabNames.Length; i++) { int idx = i; Kit.Tab(TabRow, TabNames[i], i == tab, () => { tab = idx; Rebuild(); }); }
            Kit.Glyph(TabRow, "RB");
            Kit.Clear(content);
            switch (tab)
            {
                case 0: Foundations(); break;
                case 1: Controls(); break;
                case 2: Interaction(); break;
                case 3: Game(); break;
                case 4: GlyphSection(); break;
                default: Dialogs(); break;
            }
            scroll.verticalNormalizedPosition = 1f;
            GameObject first = null;
            foreach (var b in content.GetComponentsInChildren<Button>()) { first = b.gameObject; break; }
            if (first != null) MenuNav.RequestFocus(first);
        }

        // ---------- UX-01 interaction contract: the production SettingsPanel rows, live ----------
        SettingsPanel demo;
        bool dToggle = true; int dShort = 1, dNumber = 50, dLong = 2, dMin = 0, dMax = 150, dChanged = 70;
        static readonly string[] ShortNames = { "Short", "Normal", "Long" };
        static readonly string[] LongNames = { "White", "Green", "Yellow", "Orange", "Red", "Cyan", "Magenta", "Blue" };

        void Interaction()
        {
            var h = Kit.Txt(Kit.Child("Heading rows", content), "SETTING ROWS (live, real SettingsPanel as in Settings: graphical rows, direct input): A toggles, left/right step, A opens long choices, routes and actions", Tokens.TypeScale.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft);
            h.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            var box = Kit.Child("Rows box", content);
            box.AddComponent<LayoutElement>().preferredHeight = 16 * (Tokens.Metrics.SettingsRowHeight + 6) + 3 * 52;
            demo = new SettingsPanel(box.transform, true) { Direct = true };
            Kit.Fill(demo.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            demo.Set(new List<SettingDef>
            {
                new SettingDef { Label = "CONTROL TYPES (UX-02 variants)", Header = true },
                new SettingDef { Label = L("Toggle switch"), IsToggle = true, IsOn = () => dToggle, Value = () => dToggle ? "On" : "Off", Change = d => dToggle = !dToggle },
                new SettingDef { Label = L("Slider (left/right, hold repeats, mouse drags)"), IsNumber = true, Value = () => dNumber + "%", Fraction = () => dNumber / 200f, Change = d => dNumber = Mathf.Clamp(dNumber + d * 5, 0, 200), SetFraction = f => dNumber = Mathf.RoundToInt(f * 200f / 5f) * 5 },
                new SettingDef { Label = L("Discrete stepper"), Choices = () => ShortNames, ChoiceIndex = () => dShort, Value = () => ShortNames[dShort], Change = d => dShort = (dShort + d + 3) % 3 },
                new SettingDef { Label = L("Long choice (A opens the list)"), Choices = () => LongNames, ChoiceIndex = () => dLong, Value = () => LongNames[dLong], Change = d => dLong = (dLong + d + LongNames.Length) % LongNames.Length },
                new SettingDef { Label = L("Submenu / editor route"), RouteLabel = "Open", Value = () => "Helicopter", Activate = () => Toast.Show("ROUTE OPENED") },
                new SettingDef { Label = L("Advanced group expander"), RouteLabel = "Show", Value = () => "Show 3", Activate = () => Toast.Show("EXPANDER") },
                new SettingDef { Label = L("Action button"), IsAction = true, RouteLabel = "Clear", Value = () => "Clear", Activate = () => Toast.Show("ACTION RUN") },
                new SettingDef { Label = "SLIDER STATES (focus any row for the focused state)", Header = true },
                new SettingDef { Label = L("Slider at minimum"), IsNumber = true, Value = () => dMin + "%", Fraction = () => (dMin - 0) / 100f, Change = d => dMin = Mathf.Clamp(dMin + d * 5, 0, 100), SetFraction = f => dMin = Mathf.RoundToInt(f * 20f) * 5 },
                new SettingDef { Label = L("Slider at maximum"), IsNumber = true, Value = () => dMax + "%", Fraction = () => (dMax - 50) / 100f, Change = d => dMax = Mathf.Clamp(dMax + d * 5, 50, 150), SetFraction = f => dMax = 50 + Mathf.RoundToInt(f * 20f) * 5 },
                new SettingDef { Label = L("Slider, changed (unsaved)"), IsNumber = true, Value = () => dChanged + "%", Fraction = () => dChanged / 100f, IsChanged = () => dChanged != 50, IsOverridden = () => dChanged != 50, Change = d => dChanged = Mathf.Clamp(dChanged + d * 5, 0, 100), SetFraction = f => dChanged = Mathf.RoundToInt(f * 20f) * 5, Reset = () => dChanged = 50 },
                new SettingDef { Label = L("Slider, disabled (dependency, value kept)"), IsNumber = true, Value = () => "50%", Fraction = () => 0.5f, Change = d => { }, SetFraction = f => { }, Locked = () => "Turn on Aim assist to change its strength" },
                new SettingDef { Label = "OTHER STATES", Header = true },
                new SettingDef { Label = L("Stepper, unsaved change"), Choices = () => ShortNames, ChoiceIndex = () => 2, Value = () => ShortNames[2], IsChanged = () => true, Change = d => { } },
                new SettingDef { Label = L("Locked toggle"), IsToggle = true, IsOn = () => false, Value = () => "Off", Change = d => { }, Locked = () => "Only in the main menu" },
                new SettingDef { Label = L("Info with a second line"), Value = () => "Xbox Series X", Sub = () => "Controller settings saved for this model" },
            });

            var foot = Section("TRANSACTION FOOTER (static, UX-02): clean / dirty");
            Kit.Label(Box(foot, 300, 52, Theme.Clear).transform, "All changes saved", Tokens.TypeScale.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            foot = Row();
            Kit.Label(Box(foot, 300, 52, Theme.Clear).transform, "●  2 unsaved changes", Tokens.TypeScale.Body, FontStyle.Normal, Theme.Warning, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Button(foot, "APPLY", Kit.Style.Primary, () => Toast.Show("APPLY"), 200);

            var row = Section("STATES (static, UX-01 visual 01)");
            CardState(row, "Available", Theme.Interactive, Theme.TextPrimary, null, Theme.TextSecondary, false);
            CardState(row, "Focused", Theme.InteractiveSelected, Theme.TextPrimary, null, Theme.TextSecondary, true);
            CardState(row, "Selected", Theme.Interactive, Theme.TextPrimary, null, Theme.TextSecondary, false, true);
            row = Row();
            CardState(row, "Focused + selected", Theme.Interactive, Theme.TextPrimary, null, Theme.TextSecondary, true, true);
            CardState(row, "Disabled", Theme.InteractiveDisabled, Theme.TextDisabled, "LOCKED", Theme.TextDisabled, false);
            CardState(row, "Destructive", Theme.Interactive, Theme.Danger, "Asks first", Theme.TextSecondary, false);
            row = Section("CURRENT TAB (neutral mark) vs FOCUS (Accent ring)");
            Kit.Tab(row, "CURRENT", true, null);
            Kit.Tab(row, "OTHER", false, null);
            row = Section("BUTTONS (live)");
            Kit.Button(row, L("Primary"), Kit.Style.Primary, null, 200);
            Kit.Button(row, L("Secondary"), Kit.Style.Secondary, null, 200);
            Kit.Button(row, L("Danger"), Kit.Style.Danger, null, 200);
        }

        string L(string s) => longText ? s + " with a much longer label that has to wrap or truncate cleanly" : s;

        // ---------- building blocks ----------
        RectTransform Section(string title)
        {
            var h = Kit.Txt(Kit.Child("Heading " + title, content), title, Tokens.TypeScale.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft);
            h.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            return Row();
        }

        RectTransform Row(float height = -1f)
        {
            var go = Kit.Child("Row", content);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = Tokens.Metrics.CardGap; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            if (height > 0) go.AddComponent<LayoutElement>().preferredHeight = height;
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

        // ---------- sections ----------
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
                Kit.Label(card.transform, "#" + hex.ToString("X6"), Tokens.TypeScale.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(94, 14), new Vector2(-8, -10));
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

        void Controls()
        {
            var row = Section("BUTTONS (live)");
            foreach (Kit.Style s in Enum.GetValues(typeof(Kit.Style))) Kit.Button(row, L(s.ToString()), s, null, 200);
            row = Section("BUTTONS, DISABLED (live)");
            foreach (Kit.Style s in Enum.GetValues(typeof(Kit.Style))) Kit.Button(row, L(s.ToString()), s, null, 200).interactable = false;
            row = Section("PRIMARY BUTTON FOCUS (static)");
            // Static pictures, not focus targets: the Button component is switched off (keeps the normal tint).
            Kit.Button(row, L("Primary"), Kit.Style.Primary, null, 200).enabled = false;
            var pf = Kit.Button(row, L("Primary focused"), Kit.Style.Primary, null, 200);
            pf.enabled = false;
            PrimaryFocusRing(pf.gameObject);

            row = Section("CARD STATES (static previews)");
            CardState(row, "Default", Theme.Interactive, Theme.TextPrimary, null, Theme.TextSecondary, false);
            CardState(row, "Hover", Theme.InteractiveSelected, Theme.TextPrimary, null, Theme.TextSecondary, false);
            CardState(row, "Focused", Theme.InteractiveSelected, Theme.TextPrimary, null, Theme.TextSecondary, true);
            CardState(row, "Pressed", Theme.Thumbnail, Theme.TextPrimary, null, Theme.TextSecondary, false);
            row = Row();
            CardState(row, "Selected", Theme.Interactive, Theme.TextPrimary, null, Theme.TextSecondary, false, true);
            CardState(row, "Focused + selected", Theme.Interactive, Theme.TextPrimary, null, Theme.TextSecondary, true, true);
            CardState(row, "Equipped", Theme.Interactive, Theme.TextPrimary, "EQUIPPED", Theme.Success, false, true);
            row = Row();
            CardState(row, "Disabled", Theme.InteractiveDisabled, Theme.TextDisabled, null, Theme.TextDisabled, false);
            CardState(row, "Restricted", Theme.InteractiveDisabled, Theme.TextDisabled, "Not allowed for this army", Theme.Warning, false);
            CardState(row, "Missing", Theme.InteractiveDisabled, Theme.TextDisabled, "Missing content: mod not loaded", Theme.Danger, false);
            // UX-01: green = confirmed selection only; the remaining edit mode is the Accent ring (MenuNav draws it doubled).
            CardState(row, "Editing (legacy)", Theme.InteractiveSelected, Theme.TextPrimary, "Adjusting", Theme.TextSecondary, true, false, Theme.Accent);

            row = Section("CARDS (live: focus with the pad, hover with the mouse, A toggles selection)");
            for (int i = 0; i < 4; i++)
            {
                var go = Box(row, 260, Tokens.Metrics.LoadoutCardHeight, Theme.Interactive);
                Kit.Img(go, Theme.Interactive, true);
                var b = Kit.MakeCard(go, Theme.Interactive);
                b.interactable = i != 3;
                if (i == 1) Selection.Mark(go, true, Theme.Interactive);
                var card = go;
                if (i != 3) b.onClick.AddListener(() => Selection.Mark(card, !Selection.IsMarked(card), Theme.Interactive));
                Caption(go.transform, L(i == 3 ? "Disabled card" : "Card " + (i + 1)), Tokens.TypeScale.ItemTitle - 2, i == 3 ? Theme.TextDisabled : Theme.TextPrimary, TextAnchor.MiddleLeft);
            }

            row = Section("TABS");
            Kit.Tab(row, "SELECTED", true, null);
            Kit.Tab(row, "INACTIVE", false, null);
            Kit.Tab(row, L("ANOTHER"), false, null);

            row = Section("STATUS PILLS");
            foreach (var kv in new[] { new KeyValuePair<string, Color>("Neutral", Theme.TextSecondary), new KeyValuePair<string, Color>("Safe", Theme.Success), new KeyValuePair<string, Color>("Contested", Theme.Warning), new KeyValuePair<string, Color>("Unavailable", Theme.Danger), new KeyValuePair<string, Color>("EAGLE", Theme.TeamEagle), new KeyValuePair<string, Color>("RAVEN", Theme.TeamRaven) })
            {
                var p = Box(row, 140, 32, Theme.InteractiveSelected);
                Kit.Label(p.transform, kv.Key, Tokens.TypeScale.SmallStatus - 1, FontStyle.Normal, kv.Value, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }

            row = Section("SETTING ROWS (static)");
            SettingRow("Difficulty", "Normal", false, false);
            SettingRow(L("Aim assist strength"), "60 %", true, false);
            SettingRow("Show control hints", "On", false, true);
        }

        // Static focus ring as MenuNav draws it: 3 px right outside the card edge.
        static void FocusRing(GameObject go, Color c)
        {
            float w = Tokens.Metrics.FocusOutline;
            var o = Kit.Child("Focus", go.transform);
            Kit.Fill(o, Vector2.zero, Vector2.one, new Vector2(-w, -w), new Vector2(w, w));
            var oi = o.AddComponent<Image>(); oi.sprite = Kit.OutlineSprite(); oi.type = Image.Type.Sliced; oi.color = c; oi.raycastTarget = false;
            o.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        // Static primary focus as MenuNav draws it: a charcoal gap, then the off-white outer ring.
        static void PrimaryFocusRing(GameObject go)
        {
            float gap = Tokens.Metrics.PrimaryFocusGap, w = Tokens.Metrics.PrimaryFocusOutline, e = gap + w;
            var g = Kit.Child("Focus gap", go.transform);
            Kit.Fill(g, Vector2.zero, Vector2.one, new Vector2(-e, -e), new Vector2(e, e));
            var gi = g.AddComponent<Image>(); gi.sprite = Kit.RingSprite(e); gi.type = Image.Type.Sliced; gi.color = Theme.PrimaryFocusGap; gi.raycastTarget = false;
            g.AddComponent<LayoutElement>().ignoreLayout = true;
            var o = Kit.Child("Focus", go.transform);
            Kit.Fill(o, Vector2.zero, Vector2.one, new Vector2(-e, -e), new Vector2(e, e));
            var oi = o.AddComponent<Image>(); oi.sprite = Kit.RingSprite(w); oi.type = Image.Type.Sliced; oi.color = Theme.PrimaryFocusOutline; oi.raycastTarget = false;
            o.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        // Static Selected state; focusedToo drops the green outline (the Accent focus ring replaces it).
        static void Selected(GameObject go, Color offFill, bool focusedToo, bool checkAtLeft = false)
        {
            if (checkAtLeft) Selection.Mark(go, true, offFill, new Vector2(0, 0.5f), new Vector2(14, 0));
            else Selection.Mark(go, true, offFill);
            if (!focusedToo) return;
            var sm = go.GetComponent<SelectionMark>();
            UnityEngine.Object.Destroy(sm.outline.gameObject); sm.outline = null;
        }

        void CardState(RectTransform row, string name, Color fill, Color text, string note, Color noteColor, bool focused, bool selected = false, Color? ring = null)
        {
            var go = Box(row, 230, Tokens.Metrics.LoadoutCardHeight, fill);
            if (selected) Selected(go, fill, focused);
            if (focused)
            {
                FocusRing(go, ring ?? Theme.Accent);
            }
            Caption(go.transform, L(name), Tokens.TypeScale.Body, text, TextAnchor.UpperLeft, 4);
            if (note != null) Caption(go.transform, note, Tokens.TypeScale.SmallStatus - 3, noteColor, TextAnchor.LowerLeft);
        }

        void SettingRow(string label, string value, bool overridden, bool focused)
        {
            var r = Row(Tokens.Metrics.SettingsRowHeight);
            var go = Box(r, 1100, Tokens.Metrics.SettingsRowHeight, focused ? Theme.InteractiveSelected : Theme.Interactive);
            if (focused)
            {
                FocusRing(go, Theme.Accent);
            }
            Kit.Label(go.transform, label, Tokens.TypeScale.Body + 1, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-300, 0));
            Kit.Label(go.transform, (overridden ? "<color=#" + Tokens.Colors.Accent.ToString("X6") + ">●</color>  " : "") + "‹  " + value + "  ›", Tokens.TypeScale.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(300, 0), new Vector2(-22, 0)).supportRichText = true;
        }

        void Game()
        {
            var row = Section("OBJECTIVE MARKERS (" + Tokens.Metrics.MapMarkerDiameter + " px)");
            Marker(row, "A", Theme.TeamEagle, false, false);
            Marker(row, "B", Theme.TeamRaven, false, false);
            Marker(row, "C", Theme.TeamNeutral, false, false);
            Marker(row, "D", Theme.TeamEagle, true, false);
            Marker(row, "E", Theme.TeamNeutral, false, true);
            Marker(row, "F", Theme.TeamEagle, false, false, true);
            Marker(row, "G", Theme.TeamEagle, true, false, true);
            Marker(row, "H", new Color32(0x9B, 0x6B, 0xE0, 0xFF), false, false);   // a custom team color, as the game may supply
            var legend = Kit.Txt(Kit.Child("Legend", row), "Eagle · Raven · Neutral · selected · contested · focused · focused + selected · custom", Tokens.TypeScale.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            legend.gameObject.AddComponent<LayoutElement>().preferredWidth = 700;

            row = Section("DEPLOYMENT ROWS");
            SpawnRow(row, "A", L("Harbor"), "Safe", Theme.TextSecondary, Theme.Interactive, Theme.TextPrimary, false);
            row = Row(); SpawnRow(row, "B", "Farm", "Contested", Theme.Warning, Theme.InteractiveSelected, Theme.TextPrimary, true);
            row = Row(); SpawnRow(row, "D", "Airstrip", "Selected", Theme.TextSecondary, Theme.Interactive, Theme.TextPrimary, false, true);
            row = Row(); SpawnRow(row, "E", "Oasis", "Focused + selected", Theme.TextSecondary, Theme.Interactive, Theme.TextPrimary, true, true);
            row = Row(); SpawnRow(row, "C", "Red Base", "RAVEN", Theme.TextDisabled, Theme.InteractiveDisabled, Theme.TextDisabled, false);

            row = Section("THUMBNAILS");
            var pic = Box(row, 320, 180, Theme.Thumbnail);
            Caption(pic.transform, "No preview", Tokens.TypeScale.Secondary, Theme.TextSecondary, TextAnchor.MiddleCenter);
            var pic2 = Box(row, 320, 180, Theme.Thumbnail);
            Caption(pic2.transform, "Missing content: map not installed", Tokens.TypeScale.Secondary, Theme.Danger, TextAnchor.MiddleCenter);
        }

        // selected = green check badge (ownership fill kept); focused = Accent ring as MenuNav draws it.
        static void Marker(RectTransform row, string letter, Color c, bool selected, bool contested, bool focused = false)
        {
            float d = Tokens.Metrics.MapMarkerDiameter;
            var cell = Kit.Child("Marker " + letter, row);
            var le = cell.AddComponent<LayoutElement>(); le.preferredWidth = d + 24; le.preferredHeight = d + 24;
            if (contested || focused)
            {
                float e = focused ? Tokens.Metrics.FocusOutline : 8f;
                var ring = Kit.Child("Ring", cell.transform);
                Kit.Fill(ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-(d / 2 + e), -(d / 2 + e)), new Vector2(d / 2 + e, d / 2 + e));
                var ri = ring.AddComponent<Image>(); ri.sprite = Skin.Knob(); ri.color = focused ? Theme.Accent : Theme.Alpha(Theme.Warning, 0.35f); ri.raycastTarget = false;
            }
            var k = Kit.Child("Knob", cell.transform);
            Kit.Fill(k, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-d / 2, -d / 2), new Vector2(d / 2, d / 2));
            var ki = k.AddComponent<Image>(); ki.sprite = Skin.Knob(); ki.color = c; ki.raycastTarget = false;
            Kit.Label(k.transform, letter, Mathf.RoundToInt(d * 0.45f), FontStyle.Bold, Theme.OnMarker, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            if (selected)
            {
                float bd = Tokens.Metrics.CheckIndicator + 4, off = d / 2f - 4f;
                var badge = Kit.Child("Selected", cell.transform);
                Kit.Fill(badge, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(off - bd / 2, off - bd / 2), new Vector2(off + bd / 2, off + bd / 2));
                var bi = badge.AddComponent<Image>(); bi.sprite = Skin.Knob(); bi.color = Theme.Surface; bi.raycastTarget = false;
                var ck = Kit.Child("Check", badge.transform);
                Kit.Fill(ck, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
                var ci = ck.AddComponent<Image>(); ci.sprite = Skin.Check(); ci.color = Theme.SelectedOutline; ci.raycastTarget = false;
            }
        }

        static void SpawnRow(RectTransform row, string letter, string name, string pill, Color pillText, Color fill, Color text, bool focused, bool selected = false)
        {
            var go = Box(row, 520, 60, fill);
            if (selected) Selected(go, fill, focused, true);
            if (focused)
            {
                FocusRing(go, Theme.Accent);
            }
            var t = Kit.Label(go.transform, "<b>" + letter + "</b>  ·  " + name, Tokens.TypeScale.Body - 1, FontStyle.Normal, text, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(24 + Tokens.Metrics.CheckIndicator, 0), new Vector2(-150, 0));
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            Kit.Label(go.transform, pill, Tokens.TypeScale.SmallStatus - 2, FontStyle.Normal, pillText, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(370, 0), new Vector2(-16, 0));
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
                PromptView.Make((RectTransform)hl.transform, k, k + "  (" + PromptModel.ButtonName(k, Glyphs.Device == PromptDevice.Keyboard ? PromptDevice.Xbox : Glyphs.Device) + ")");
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

        void Dialogs()
        {
            var row = Section("DIALOGS (live)");
            Kit.Button(row, "Action menu", Kit.Style.Secondary, () => ActionMenu.Show(L("Example actions"), new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep playing", null),
                new KeyValuePair<string, Action>(L("Duplicate"), null),
                new KeyValuePair<string, Action>("Delete this list", null),
            }), 260);
            Kit.Button(row, "Text entry", Kit.Style.Secondary, () => RenameBox.Show("NAME", longText ? "A rather long map list name" : "Map list 1", s => { }), 260);
            var note = Kit.Txt(Kit.Child("Note", content), "Empty state: \"No favorites yet. R3 on a map adds it here.\"  Explain what happened and what to do.", Tokens.TypeScale.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            note.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
        }

        // UX-03a review shots (F10 while the gallery is open): one picture per page, in each prompt device on GLYPHS.
        internal List<KeyValuePair<string, Action>> ShotPlan()
        {
            var p = new List<KeyValuePair<string, Action>>();
            for (int i = 0; i < TabNames.Length; i++)
            {
                int idx = i;
                p.Add(new KeyValuePair<string, Action>("gallery-" + (i + 1) + "-" + TabNames[i], () => { tab = idx; deviceMode = 0; Glyphs.ForceDevice = null; longText = false; Rebuild(); }));
            }
            p.Add(new KeyValuePair<string, Action>("gallery-longtext-" + TabNames[1], () => { tab = 1; longText = true; Rebuild(); }));
            return p;
        }

        // F9 opens the gallery from any menu when Debug.ComponentGallery is on.
        public static void Tick()
        {
            if (Plugin.Instance == null || !Plugin.Instance.ComponentGalleryOn) return;
            if (Input.GetKeyDown(KeyCode.F9) && !Instance.IsOpen) Instance.Open();
        }
    }
}
