// The one Settings screen (v0.33, unified in v0.38): the frontend SETTINGS tab, and the same screen
// opened on its own from the pause menu (SETTINGS / View) or from shortcuts. One list for the game's own
// options and Reloaded's, by category, all from the shared registry (SettingsCore / ModSettings /
// GameSettings). Settings that can't change right now (in a match) are dimmed with the reason.
// Game options are edited through their OptionToggle/OptionDropdown/OptionSlider components (value +
// valueChanged, then Options.Save when the tab closes), so the game applies and stores them as usual.
// Reloaded rows are the BepInEx config entries the Mod Settings panel shows. A dot marks a value that
// differs from its default; X resets it.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SettingsTab : KitScreen
    {
        public static readonly SettingsTab Instance = new SettingsTab();

        static ConfigEntry<bool> showAdvanced;
        public static bool ShowAdvanced { get => showAdvanced != null && showAdvanced.Value; set { if (showAdvanced != null) showAdvanced.Value = value; } }
        public static void Bind(ConfigFile c) => showAdvanced = c.Bind("Settings", "ShowAdvanced", false, "Show fine-tuning settings in Settings.");

        // ---------- opening ----------
        int closedFrame = -10;
        public static bool StandaloneOpen => Instance.IsOpen;
        // True while open from the pause menu, and for a frame after (so the same Esc doesn't also resume).
        public static bool BlocksPauseClose => StandaloneOpen || Time.frameCount - Instance.closedFrame <= 1;

        // Home, pause menu SETTINGS / View, or a shortcut. category: open on that one (null = where you left it).
        public static void OpenStandalone(string category = null)
        {
            var s = Instance;
            if (s.IsOpen) return;
            if (category != null) s.wantCategory = category;
            s.Open();
        }

        string wantCategory;

        public override void OnShown()
        {
            SettingsSession.Begin();   // UX-02: changes are a draft until Apply
            var inVeh = CameraSettings.Current;   // camera rows start on the vehicle type you're in (CAM-3)
            if (inVeh != null) CameraSettings.Editing = inVeh.Value;
            TitleText.text = "SETTINGS";
            SubText.text = Plugin.SettingsContext == SettingsContext.InMatch ? "Paused  ·  " + Screens.PauseInfo() : "Ravenfield and Reloaded";
            Kit.Clear(TabRow);
            Shown();
        }

        public override bool OnTab(int dir)
        {
            int n = cats.Count;
            Select(((cur + dir) % n + n) % n);
            MenuNav.RequestFocus(catCards[cur]);
            return true;
        }

        // UX-02: Menu (Xbox ≡, PlayStation Options, Enter) applies pending changes.
        public override bool OnPrimary()
        {
            if (SettingsSession.Dirty) { ApplyNow(); return true; }
            return false;
        }

        void ApplyNow()
        {
            SettingsSession.Apply();
            gameDirty = false;
            panel.Refresh();
        }

        // ---------- unsaved changes (UX-02 transaction) ----------
        GameObject dirtyLabel;   // KitControls.Status
        GameObject applyBtn;

        // Leaving Settings with changes: Apply & exit / Discard & exit / Keep editing (focused, so A never loses work).
        void Guard(Action leave)
        {
            int n = SettingsSession.Count;
            ActionMenu.Show("Unsaved changes", (n == 1 ? "You have 1 unsaved change." : "You have " + n + " unsaved changes.") + " Apply before leaving Settings?",
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Apply & exit", () => { ApplyNow(); if (!SettingsSession.Dirty) leave(); }),
                    new KeyValuePair<string, Action>("Discard & exit", () => { SettingsSession.Discard(); Rebuild(); leave(); }),
                    new KeyValuePair<string, Action>("Keep editing", null),
                }, 2);
        }

        class Cat { public string Name; public bool Reloaded, Pilot, Utility; public Func<List<SettingDef>> Rows; }
        List<Cat> cats;
        readonly List<GameObject> catCards = new List<GameObject>();
        int cur = -1;
        SettingsPanel panel;
        Text descTitle, descBody, descFoot;
        bool gameDirty;
        readonly Dictionary<SettingDef, string> descs = new Dictionary<SettingDef, string>();
        readonly Dictionary<SettingDef, string> defaults = new Dictionary<SettingDef, string>();
        readonly Dictionary<SettingDef, string> ids = new Dictionary<SettingDef, string>();
        string focusedId;   // registry id of the focused row (picks the HUD or the reticle preview)


        protected override void Build()
        {
            catCards.Clear();
            // UX-02: the approved categories, every one built from SettingsLayout pages (0.76.3 pilot: Controls and
            // Camera; 0.76.4 stage D: the rest). Support is a utility, set apart in the list.
            cats = SettingsLayout.Categories.Select(n => new Cat { Name = n, Pilot = true, Utility = n == SettingsLayout.Support, Rows = () => PageRows(page) }).ToList();

            // UX-02: pending changes in the footer, with a clickable APPLY (Menu / Enter do the same).
            // UI Kit 2.0 pilot: the footer state is the shared Status component (icon + label), not a bare label.
            dirtyLabel = KitControls.Status(ActionRow, StatusKind.Confirmed, "All changes saved");
            applyBtn = Kit.Button(ActionRow, "APPLY", Kit.Style.Primary, () => ApplyNow(), 200).gameObject;
            applyBtn.SetActive(false);
            // the label always shows: "All changes saved" when clean (UX-02 visual 01)

            var nav = Kit.Child("Categories", Body);
            nav.AddComponent<NavRegion>().Title = "CATEGORIES";   // UX-01: the D-pad stays in the categories
            Kit.Fill(nav, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(300, 0));
            var vl = nav.AddComponent<VerticalLayoutGroup>(); vl.spacing = Tokens.Space.XS; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            int np = (int)KitHousing.Pad; vl.padding = new RectOffset(np, np, np, np);
            KitHousing.Round(nav, "CATEGORIES");
            for (int i = 0; i < cats.Count; i++)
            {
                int idx = i;
                if (cats[i].Utility) Kit.Child("Gap", nav.transform).AddComponent<LayoutElement>().preferredHeight = Tokens.Space.XL;   // Support is a utility, apart from the categories
                var go = Kit.Child("RF Category " + cats[i].Name, nav.transform);
                go.AddComponent<LayoutElement>().preferredHeight = Tokens.Metrics.SettingsRowHeight;
                Kit.MakeCard(go, Theme.Clear).onClick.AddListener(() => { Select(idx); FocusRows(); });
                var bar = Kit.Child("Bar", go.transform);
                Kit.Fill(bar, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 10), new Vector2(4, -10));
                Kit.Img(bar, Kit.CurrentMark, false);   // UX-01: current category = neutral bar (Accent = focus)
                // UI Kit 2.0 pilot: each category leads with its Lucide icon (registry ids, see SettingsLayout.Icon).
                var ic = Icons.Place(go.transform, SettingsLayout.IconOf(cats[i].Name), new Vector2(0, 0.5f), new Vector2(20 + 12, 0), 24, Theme.TextSecondary);
                if (ic != null) ic.gameObject.name = "Icon";
                Kit.Label(go.transform, cats[i].Name, cats[i].Utility ? TS.Secondary : TS.Body, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(ic != null ? 20 + 12 + 24 + Tokens.Space.M : 20, 0), new Vector2(-20, 0)).name = "Name";
                var nm = go.transform.Find("Name").GetComponent<Text>();   // long names (SUPPORT & TROUBLESHOOTING) shrink to fit the rail
                nm.rectTransform.offsetMax = new Vector2(-CountW, 0);
                Kit.Label(go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-CountW, 0), new Vector2(-Tokens.Space.M, 0)).name = "Count";
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = TS.SectionLabel; nm.resizeTextMaxSize = nm.fontSize; nm.horizontalOverflow = HorizontalWrapMode.Wrap;
                catCards.Add(go);
            }

            countNote = Kit.Label(nav.transform, "Numbers: changed settings", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, new Vector2(1, 0), new Vector2(Tokens.Space.L, Tokens.Space.M), new Vector2(-Tokens.Space.M, 40));
            countNote.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var rows = Kit.Child("Rows", Body);
            rows.AddComponent<NavRegion>().Title = "SETTINGS";   // ...and in the rows (left/right adjust there; B goes back)
            Kit.Fill(rows, Vector2.zero, Vector2.one, new Vector2(330, 0), new Vector2(-470, 0));
            rowsRt = (RectTransform)rows.transform;
            rowsHousing = KitHousing.Round(rows, "SETTINGS");
            panel = new SettingsPanel(rows.transform, true) { Direct = true };   // UX-01 (v0.75.1): A toggles, left/right step
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -KitHousing.Pad));

            // Button layout: the drawn controller under its one row (drawn with IMGUI, from Plugin.OnGUI).
            layoutBox = (RectTransform)Kit.Child("Layout", Body).transform;
            Kit.Fill(layoutBox.gameObject, Vector2.zero, Vector2.one, new Vector2(330, 0), new Vector2(0, -84));
            KitHousing.Round(layoutBox.gameObject);
            layoutBox.gameObject.SetActive(false);

            var d = Kit.Child("Description", Body);
            descPanel = d;
            Kit.Fill(d, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-440, 0), Vector2.zero);
            KitHousing.Round(d, "ABOUT THIS SETTING");
            descTitle = Kit.Label(d.transform, "", TS.Heading, FontStyle.Bold, Theme.Text, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -80), new Vector2(-26, -24));
            descTitle.resizeTextForBestFit = true; descTitle.resizeTextMinSize = TS.ItemTitle; descTitle.resizeTextMaxSize = TitleFont.Size(TS.Heading);
            descBody = Kit.Label(d.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 80), new Vector2(-26, -96));
            descBody.lineSpacing = 1.3f; descBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            descBody.verticalOverflow = VerticalWrapMode.Truncate; descBody.resizeTextForBestFit = true; descBody.resizeTextMinSize = TS.SmallStatus; descBody.resizeTextMaxSize = TS.Body;   // a long help text stays above the facts
            descFoot = Kit.Label(d.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 24), new Vector2(-26, 76));
            descFoot.supportRichText = true; descFoot.verticalOverflow = VerticalWrapMode.Overflow;   // UX-02: a second line (applied value) grows upward
            // What the setting is when nobody touched it, and how far it goes.
            var fw = Kit.Child("Facts", d.transform);
            factsBox = (RectTransform)fw.transform;
            facts = KitControls.FactRows(fw.transform);
            Kit.Fill(facts.Root.gameObject, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, FactsH));
            // Live reticle preview (drawn with IMGUI over this box, like the old Mod Settings panel).
            previewBox = (RectTransform)Kit.Child("Preview", d.transform).transform;
            Kit.Fill(previewBox.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 88), new Vector2(-22, 88 + PreviewH));
            Kit.Img(previewBox.gameObject, new Color(0.42f, 0.55f, 0.66f), true);
            var ground = Kit.Child("Ground", previewBox);
            Kit.Fill(ground, Vector2.zero, new Vector2(1, 0.38f), Vector2.zero, Vector2.zero);
            Kit.Img(ground, new Color(0.33f, 0.38f, 0.26f), true);
            previewBox.gameObject.SetActive(false);
        }

        RectTransform previewBox, layoutBox, rowsRt, factsBox;
        KitFacts facts;
        Text countNote;
        const float PreviewH = 223f;   // 16:9 in the panel's width, as the screen it stands for
        const float CountW = 44f, FactsH = 84f;   // room for a two-digit number; two fact rows

        // ---------- changed settings per category ----------
        List<Setting> countNatives;     // the game's options, read once per visit
        float countAt;

        // How many settings of a category (and the pages under it) differ from their default. A switch that stands for two
        // stores counts once.
        int Changed(string pg, HashSet<string> seen)
        {
            if (!seen.Add("page " + pg)) return 0;
            int n = 0;
            foreach (var it in SettingsLayout.Page(pg))
            {
                if (it.Kind == PageItemKind.Route) { n += Changed(it.Page, seen); continue; }
                string[] pair;
                if (it.Kind == PageItemKind.Special && SettingsLayout.Combined.TryGetValue(it.Id, out pair)) { if (pair.Any(id => Differs(id, seen))) n++; }
                else if (it.Kind == PageItemKind.Setting && Differs(it.Id, seen)) n++;
            }
            if (pg == SettingsLayout.CameraTypes) n += TypeRows(false).Concat(TypeRows(true)).Count(x => Differs(x.Id, seen));
            return n;
        }

        bool Differs(string id, HashSet<string> seen)
        {
            if (!seen.Add(id) || SettingsMeta.ScopeOf(id) == SettingScope.UiState) return false;
            var st = Plugin.Registry.All.FirstOrDefault(x => x.Id == id) ?? countNatives.FirstOrDefault(x => x.Id == id);
            return st != null && (st.Visible == null || st.Visible()) && !st.IsDefault;
        }

        void UpdateCounts()
        {
            countAt = Time.unscaledTime + 0.5f;
            bool any = false;
            try
            {
                if (countNatives == null)
                {
                    countNatives = new List<Setting>();
                    for (int tab = 0; tab <= 2; tab++) countNatives.AddRange(GameSettings.Collect(tab, o => true, "", () => { }));
                }
                for (int i = 0; i < cats.Count; i++)
                {
                    int n = Changed(cats[i].Name, new HashSet<string>());
                    any |= n > 0;
                    var t = catCards[i].transform.Find("Count").GetComponent<Text>();
                    string s = n > 0 ? n.ToString() : "";
                    if (t.text != s) t.text = s;
                }
            }
            catch (Exception e) { countAt = float.MaxValue; Plugin.Log.LogWarning("Settings counts: " + e.Message); }
            countNote.enabled = any;
        }

        static string RangeText(Setting st)
        {
            if (st == null) return null;
            if (st.Kind == SettingKind.Number && st.HasRange) return st.Format(st.Validate(st.Min)) + " to " + st.Format(st.Validate(st.Max));
            if (st.Kind == SettingKind.Choice && st.Options != null) return st.Options.Length + " choices";
            return null;
        }

        GameObject descPanel, rowsHousing;
        bool PreviewOn => cur >= 0 && cats[cur].Name == SettingsLayout.Hud;
        bool LayoutOn => page == SettingsLayout.ControlsLayout;
        int layoutCtx;

        // v0.66.0 (board Safe 1): what a helper asks for first. Info rows are read-only (no Change, so no edit
        // mode); action rows use Activate with their own A prompt (actionPrompts).
        public const string AboutCat = SettingsLayout.Support;
        readonly Dictionary<SettingDef, string> actionPrompts = new Dictionary<SettingDef, string>();

        SettingDef Info(string label, Func<string> value, string desc)
        {
            var d = new SettingDef { Label = label, Value = value };
            descs[d] = desc;
            return d;
        }

        SettingDef Act(string label, Func<string> value, string prompt, Action a, string desc)
        {
            var d = new SettingDef { Label = label, Value = value, Activate = a };
            descs[d] = desc; actionPrompts[d] = prompt;
            return d;
        }

        List<SettingDef> AboutRows()
        {
            actionPrompts.Clear();
            var f = Diagnostics.Collect();
            return new List<SettingDef>
            {
                Head("VERSION"),
                Info("Ravenfield: Reloaded", () => f.Version, "The version of Reloaded you're running. Problem reports start with it."),
                Info("Game", () => AboutModel.GameLine(f), "Ravenfield's own build number, as the game reports it."),
                Info("System", () => AboutModel.SystemLine(f), "Your operating system and the BepInEx version that loads Reloaded."),
                Head("CONTROLLER"),
                Info("Controller support", () => AboutModel.SdlLine(f), AboutModel.SdlHelp(f)),
                Info("Controllers connected", () => AboutModel.PadsLine(f), "The controller Reloaded is reading now" + (f.PadType.Length > 0 ? " (" + f.PadType + ")." : ".")),
                Head("CONTENT"),
                Info("Mods on", () => AboutModel.ModsLine(f), "Mods that are on, how many content files they load, and how long the last content load took."),
                Head("HELP"),
                Act("Log file", () => "BepInEx/LogOutput.log", "Open folder", Diagnostics.OpenLogFolder,
                    "The game and Reloaded write what went wrong here. A opens the folder in your file manager, so you can send the file to whoever is helping you.\n\nFull path\n" + f.LogPath),
                Act("Copy a problem report", () => "Version, controllers, mods, last errors", "Copy", Diagnostics.CopyReport,
                    "Copies everything on this page, the mods that are on and the last " + AboutModel.MaxProblems + " warnings and errors as plain text, and saves it as BepInEx/Reloaded/problem-report.txt. Paste it into a message to whoever is helping you."),
            };
        }

        List<SettingDef> LayoutRows()
        {
            var d = new SettingDef
            {
                Label = "Showing",
                Value = () => Layouts.CtxNames[layoutCtx],
                Change = dir => layoutCtx = ((layoutCtx + dir) % Layouts.CtxNames.Length + Layouts.CtxNames.Length) % Layouts.CtxNames.Length,
            };
            descs[d] = "Every button for on foot, vehicles, aircraft and menus. Button art: Arks @ScissorMarks (arks.itch.io).";
            return new List<SettingDef> { d };
        }

        static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);   // screen-space overlay: world = screen pixels
            return new Rect(c[0].x, Screen.height - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
        }

        // From Plugin.OnGUI: the animated reticles over the preview box.
        public static void DrawPreview()
        {
            var s = Instance;
            if (s.layoutBox != null && Kit.Top == s && s.layoutBox.gameObject.activeInHierarchy)
            {
                var lr = ScreenRect(s.layoutBox);
                float lk = Screen.height / 1080f;
                var om = GUI.matrix;
                GUI.matrix = Matrix4x4.Scale(new Vector3(lk, lk, 1));
                try { Layouts.DrawPage(new Rect(lr.x / lk + 24, lr.y / lk + 20, lr.width / lk - 48, lr.height / lk - 36), s.layoutCtx); }
                finally { GUI.matrix = om; }
                return;
            }
            if (s.previewBox == null || Kit.Top != s || !s.previewBox.gameObject.activeInHierarchy) return;
            var r = ScreenRect(s.previewBox);
            float k = Screen.height / 1080f;
            var old = GUI.matrix;
            // Reticles draw at 1080p sizes; scale about the box so they match the rest of the screen.
            GUI.matrix = Matrix4x4.TRS(new Vector3(r.center.x, r.center.y, 0), Quaternion.identity, new Vector3(k, k, 1)) * Matrix4x4.TRS(new Vector3(-r.center.x, -r.center.y, 0), Quaternion.identity, Vector3.one);
            // HUD rows (v0.55.1): a live miniature of the HUD layout instead of the reticles.
            bool hud = s.focusedId != null && s.focusedId.StartsWith("Hud.");
            try
            {
                var box = new Rect(r.center.x - r.width / (2 * k), r.center.y - r.height / (2 * k), r.width / k, r.height / k);
                if (hud) Hud.DrawPreview(box, s.focusedId.Substring(4)); else if (s.focusedId != null && (s.focusedId == "Reticles.Crosshair" || s.focusedId.StartsWith("Reticles.OnFoot"))) Crosshair.DrawPreview(box); else Reticles.DrawPreview(box);
            }
            finally { GUI.matrix = old; }
        }

        void Shown()
        {
            int c = cur < 0 ? 0 : cur;
            if (wantCategory != null) { int w = cats.FindIndex(x => x.Name == wantCategory); if (w >= 0) c = w; wantCategory = null; }
            cur = -1; countNatives = null; countAt = 0f;
            Select(c);
            MenuNav.RequestFocus(catCards[c]);
        }

        public override void OnHidden()
        {
            SettingsSession.End();   // UX-02: anything not applied is discarded (every normal exit asked first); saves the file once
            gameDirty = false;
            try { Profiles.SaveActive(); } catch { }
            closedFrame = Time.frameCount;
        }

        void Select(int i)
        {
            if (i == cur) return;
            cur = i;
            for (int j = 0; j < catCards.Count; j++)
            {
                bool on = j == i;
                catCards[j].GetComponent<Image>().color = on ? Kit.CardOn : Theme.Clear;
                catCards[j].transform.Find("Bar").gameObject.SetActive(on);
                catCards[j].transform.Find("Name").GetComponent<Text>().color = on ? Theme.Text : Theme.TextSecondary;
                var ic = catCards[j].transform.Find("Icon");
                if (ic != null) ic.GetComponent<Image>().color = on ? Theme.TextPrimary : Theme.TextSecondary;
            }
            page = cats[i].Pilot ? cats[i].Name : null;
            KitHousing.Title(rowsHousing, cats[i].Name);
            Rebuild();
            panel.Rows.Scroll.verticalNormalizedPosition = 1f;
            UpdateLayoutMode();
        }

        static KeyValuePair<string, string> Fact(string label, string value) => new KeyValuePair<string, string>(label, value);
        string factDefault, factRange;
        void ShowFacts(string def, string range)
        {
            if (def == factDefault && range == factRange) return;
            factDefault = def; factRange = range;
            var l = new List<KeyValuePair<string, string>>();
            if (def != null) l.Add(Fact("Default", def));
            if (range != null) l.Add(Fact("Range", range));
            facts.Set(l);
        }

        void UpdateLayoutMode()
        {
            previewBox.gameObject.SetActive(PreviewOn);
            layoutBox.gameObject.SetActive(LayoutOn);
            descPanel.SetActive(!LayoutOn);
            if (LayoutOn) { rowsRt.anchorMin = new Vector2(0, 1); rowsRt.offsetMin = new Vector2(330, -76); rowsRt.offsetMax = new Vector2(0, 0); }
            else { rowsRt.anchorMin = Vector2.zero; rowsRt.offsetMin = new Vector2(330, 0); rowsRt.offsetMax = new Vector2(-470, 0); }
            float low = PreviewOn ? 88 + PreviewH + Tokens.Space.M : 100;
            Kit.Fill(factsBox.gameObject, Vector2.zero, new Vector2(1, 0), new Vector2(26, low), new Vector2(-26, low + FactsH));
            descBody.rectTransform.offsetMin = new Vector2(26, low + FactsH + Tokens.Space.M);
        }

        void Rebuild()
        {
            descs.Clear(); defaults.Clear(); ids.Clear();
            List<SettingDef> defs;
            try { defs = cats[cur].Rows(); }
            catch (Exception e) { Plugin.Log.LogWarning("Settings " + cats[cur].Name + ": " + e); defs = new List<SettingDef>(); }
            if (defs.Count == 0) defs.Add(new SettingDef { Label = "Nothing here yet", Header = true });
            panel.Set(defs);
        }

        // Rebuild the rows (another camera type's rows were picked) and keep the focus on the same setting.
        string rebuildKeep;   // set by a row change, done in Tick (not while the panel handles input)
        void RebuildKeeping(string id)
        {
            Rebuild();
            int i = panel.Defs.FindIndex(x => ids.TryGetValue(x, out var v) && v == id);
            if (i >= 0) panel.Rows.Focus(i);
        }

        // A on a category: back to the row last used in it (UX-01: remembered row and scroll).
        readonly Dictionary<string, string> rowMemory = new Dictionary<string, string>();
        void FocusRows()
        {
            string want; rowMemory.TryGetValue(MemoryKey, out want);
            var labels = panel.Defs.Select(x => x.Header ? null : x.Label).ToList();
            int i = InteractionModel.RestoreIndex(labels, want, -1);
            while (i >= 0 && i < panel.Defs.Count && panel.Defs[i].Header) i++;
            if (i < 0 || i >= panel.Defs.Count) i = panel.Defs.FindIndex(x => !x.Header);
            if (i >= 0) panel.Rows.Focus(i);
        }

        static SettingDef Head(string text) => new SettingDef { Label = text, Header = true };

        // CAM-5: the per-vehicle camera overrides made from Pause > CAMERA, each clearable here (A).
        bool rebuildAll;
        void OverrideRows(List<SettingDef> l)
        {
            int n = CameraOverrides.Count;
            if (n == 0) return;
            l.Add(Head("VEHICLE CAMERA OVERRIDES (" + n + ")"));
            foreach (var kv in CameraOverrides.Entries)
            {
                string key = kv.Key;
                int slash = key.IndexOf('/');
                string name = slash >= 0 ? key.Substring(slash + 1) : key;
                string what = CamOverrideModel.Describe(kv.Value, (f, v) => ModSettings.FormatFloat(CamOverrideModel.FormatKeys[(int)f], v));
                var d = new SettingDef { Label = name, Value = () => "Clear", IsAction = true, RouteLabel = "Clear", Sub = () => what, Activate = () => { CameraOverrides.Clear(key); rebuildAll = true; Toast.Show("Camera override cleared"); } };
                descs[d] = name + " (" + (key.StartsWith("vanilla/") ? "Ravenfield" : "Workshop " + key.Substring(0, Mathf.Max(0, slash))) + "): " + what +
                    ".\n\nA clears it. To change it, get in the vehicle and open Pause > CAMERA. Overrides are local: in co-op your partner never sees them.";
                l.Add(d);
            }
            var all = new SettingDef { Label = "Clear all overrides", Value = () => "Clear all", IsAction = true, RouteLabel = "Clear all", Activate = () => ActionMenu.Show("Clear all overrides", "Remove the camera values saved for all " + n + " vehicles? They follow their type's settings again. This saves at once (overrides are their own file, not part of Apply).",
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Clear all", () => { CameraOverrides.ClearAll(); rebuildAll = true; Toast.Show("Camera overrides cleared"); }),
                    new KeyValuePair<string, Action>("Cancel", null),
                }, 1) };
            descs[all] = "Removes every vehicle's own camera values; they follow their type's settings again.";
            l.Add(all);
        }

        // One row for any registry setting, whoever stores it.
        SettingDef Row(Setting st) => Row(st, null);

        SettingDef Row(Setting st, string label)
        {
            var d = new SettingDef
            {
                Label = label ?? st.Label,
                Value = () => st.Text,
                Change = st.Kind == SettingKind.Action ? (Action<int>)null : dir =>
                {
                    string dep = SettingsLayout.Blocked(st.Id, DependencyValue);   // mouse and keyboard reach Change directly
                    if (dep != null) { Toast.Show(dep); return; }
                    if (!st.TryChange(dir, Plugin.SettingsContext)) Blocked(st); else if (st.Rebuilds) rebuildKeep = st.Id;
                },
                Activate = st.Kind == SettingKind.Action ? st.Run : null,
                Reset = st.Kind == SettingKind.Action ? (Action)null : () => { st.TryReset(Plugin.SettingsContext); if (st.Rebuilds) rebuildKeep = st.Id; },
                IsOverridden = () => !st.IsDefault,
                IsChanged = () => SettingsSession.Changed(st.Id),
                Locked = () => st.CanChange(Plugin.SettingsContext, out string why) ? SettingsLayout.Blocked(st.Id, DependencyValue) : why,
                Fraction = () => FractionOf(st),
                SetFraction = st.Kind == SettingKind.Number && st.HasRange ? (Action<float>)(f =>
                {
                    string dep = SettingsLayout.Blocked(st.Id, DependencyValue);
                    if (dep != null) { Toast.Show(dep); return; }
                    var to = st.AtFraction(f);
                    if (!st.Equal(st.Value, to) && !st.TrySet(to, Plugin.SettingsContext)) Blocked(st);
                }) : null,
                IsToggle = st.Kind == SettingKind.Toggle,
                IsNumber = st.Kind == SettingKind.Number,
                IsOn = () => st.Value is bool b && b,
            };
            if (st.Kind == SettingKind.Choice && st.Options != null)
            {
                d.Choices = () => st.Options.Select(o => st.Format(o)).ToArray();
                d.ChoiceIndex = () => Array.IndexOf(st.Options, st.Value);
            }
            string note = st.EffectNote(Plugin.SettingsContext);
            st.CanChange(Plugin.SettingsContext, out string lockWhy);
            if (lockWhy != null) note = (note.Length > 0 ? note + " " : "") + "Locked: " + lockWhy;
            string help = st.Help ?? "", nh;
            if (SettingsLayout.NativeHelp.TryGetValue(st.Id, out nh)) help = nh;
            descs[d] = help + (note.Length > 0 ? "\n\n" + note : "") + "\n\n" + ScopeLine(st);
            if (st.Kind != SettingKind.Action && SettingsMeta.ScopeOf(st.Id) != SettingScope.UiState) defaults[d] = st.DefaultText;   // a view picker has no default worth showing
            ids[d] = st.Id;
            settingOf[d] = st;
            return d;
        }

        readonly Dictionary<SettingDef, Setting> settingOf = new Dictionary<SettingDef, Setting>();

        static object DependencyValue(string id) { var o = Plugin.Registry.All.FirstOrDefault(x => x.Id == id); return o != null ? o.Value : null; }
        // ---------- UX-02 pilot pages (Controls, Camera) ----------
        string page;                                             // current page of a pilot category (root = its name)
        static readonly HashSet<string> expanded = new HashSet<string>();   // open "advanced" groups (UI state, this launch)
        bool rebuildSoon;                                        // set by a row's action, done in Tick
        List<Setting> natives;                                   // the game's options, collected once per rebuild


        Setting Find(string id)
        {
            if (id.StartsWith("game."))
            {
                if (natives == null)
                {
                    natives = new List<Setting>();
                    for (int tab = 0; tab <= 2; tab++) natives.AddRange(GameSettings.Collect(tab, o => true, cats[cur].Name, () => gameDirty = true));
                }
                return natives.FirstOrDefault(x => x.Id == id);
            }
            return Plugin.Registry.All.FirstOrDefault(x => x.Id == id);
        }

        List<SettingDef> PageRows(string pg)
        {
            natives = null;
            var l = new List<SettingDef>();
            if (SettingsLayout.Parent(pg) != null && pg != SettingsLayout.ControlsLayout) l.Add(Head(SettingsLayout.Crumb(pg)));   // the layout page has one row above the drawing
            var items = SettingsLayout.Page(pg);
            foreach (var it in items)
            {
                if (it.Advanced && !expanded.Contains(it.Group)) continue;
                switch (it.Kind)
                {
                    case PageItemKind.Header: l.Add(Head(it.Text)); break;
                    case PageItemKind.Setting:
                        {
                            var st = Find(it.Id);
                            if (st == null || (st.Visible != null && !st.Visible())) break;
                            var row = Row(st, it.Text);
                            if (it.Id == "Interface.MenuMusicVolume") row.Sub = MenuMusicSub;
                            l.Add(row);
                            break;
                        }
                    case PageItemKind.Route: l.Add(PageRoute(it)); break;
                    case PageItemKind.Expander:
                        {
                            int n = items.Count(x => x.Advanced && x.Group == it.Group && Find(x.Id) != null);
                            if (it.Group == "typeaim") n = TypeRows(true).Count;
                            if (n == 0) break;
                            l.Add(Expander(it, n));
                            if (it.Group == "typeaim" && expanded.Contains(it.Group)) foreach (var st in TypeRows(true)) l.Add(Row(st, null));
                            break;
                        }
                    case PageItemKind.Special: Special(it, l); break;
                }
            }
            return l;
        }

        static List<Setting> TypeRows(bool advanced) => Plugin.Registry.All.Where(x => x.Reloaded && SettingsLayout.IsCameraTypeRow(x.Id)
            && SettingsLayout.IsCameraTypeAdvanced(x.Id) == advanced && (x.Visible == null || x.Visible())).ToList();

        SettingDef Expander(PageItem it, int n)
        {
            bool open = expanded.Contains(it.Group);
            string g = it.Group;
            var d = new SettingDef { Label = it.Text, Value = () => open ? "Hide" : "Show " + n, RouteLabel = open ? "Hide" : "Show",
                Activate = () => { if (!expanded.Remove(g)) expanded.Add(g); rebuildSoon = true; } };
            descs[d] = (open ? "Hides" : "Shows") + " the " + n + " fine-tuning settings of this group, right below this row. They keep their values while hidden.";
            return d;
        }

        SettingDef PageRoute(PageItem it)
        {
            string target = it.Page;
            Func<string> value = () => "";
            string desc = "Opens " + SettingsLayout.Title(target).ToLowerInvariant() + ". B comes back here.";
            if (target == SettingsLayout.CameraTypes)
            {
                value = () => CameraModel.TypeName(CameraSettings.Editing);
                desc = "Distance, height, field of view and zoom for each of the six vehicle types. Opens on the type you're editing (in a vehicle: the one you're in).";
            }
            else if (target == SettingsLayout.CameraOverrides)
            {
                value = () => { int n = CameraOverrides.Count; return n == 0 ? "None" : n + " saved"; };
                desc = "Camera values saved for one vehicle from Pause > CAMERA. Review or clear them here. Overrides are local: in co-op your partner never sees them.";
            }
            else if (target == SettingsLayout.ControlsLayout) desc = "Every button for on foot, vehicles, aircraft and menus, drawn on your controller. The same reference as Pause > CONTROLS.";
            else if (target == SettingsLayout.KeyBinds)
            {
                value = () => { int n = KeyBindModel.Rows.Count(KeyBindings.Changed); return n == 0 ? "Default" : n + " changed"; };
                desc = "The keyboard and mouse keys for everything you do on foot and in vehicles.";
            }
            else if (target == SettingsLayout.ScreenSizes)
            {
                value = () => ScreenSizes.Now.ToString();
                desc = "How sharp the picture is. Your screen's own size looks best; a smaller one runs faster.";
            }
            var d = new SettingDef { Label = it.Text, Value = value, RouteLabel = target == SettingsLayout.CameraOverrides ? "Manage" : "Open", Activate = () => GoPage(target) };
            if (target == SettingsLayout.ScreenSizes) d.Locked = ScreenSizes.Locked;
            descs[d] = desc;
            return d;
        }

        // Keys are saved the moment they're pressed (like the game did), so they're no draft and Apply has nothing to do.
        void KeyRows(List<SettingDef> l)
        {
            string g = null;
            foreach (var r in KeyBindModel.Rows)
            {
                var row = r;
                if (r.Group != g) { g = r.Group; l.Add(Head(g)); }
                var d = new SettingDef
                {
                    Label = r.Label, Value = () => KeyBindings.Shown(row), IsAction = true, RouteLabel = "Change key",
                    Reset = () => KeyBindings.Reset(row), IsOverridden = () => KeyBindings.Changed(row),
                    Sub = () => { var c = KeyBindModel.Clashes(row, KeyBindings.Key); return c.Count == 0 ? null : "Also: " + string.Join(", ", c.Select(x => x.Label).ToArray()); },
                };
                // Back to this row whichever way it was pressed, and whether a key was taken or not.
                d.Activate = () =>
                {
                    int at = panel.Defs.IndexOf(d);
                    KeyCapture.Show(row, () => { panel.Refresh(); panel.Rows.Focus(at); });
                    KeyCapture.Instance.returnFocus = panel.Rows.Row(at);
                };
                descs[d] = "A, then press the new key. It's saved at once.\n\nX puts the standard key back.";
                defaults[d] = KeyBindings.DefaultShown(row);
                l.Add(d);
            }
        }

        void SizeRows(List<SettingDef> l)
        {
            int sw = Display.main.systemWidth, sh = Display.main.systemHeight;
            var all = ScreenSizes.All();
            foreach (bool fits in new[] { true, false })
            {
                var some = all.Where(x => ScreenSizeModel.SameShape(x, sw, sh) == fits).ToList();
                if (some.Count == 0) continue;
                l.Add(Head(fits ? "FITS YOUR SCREEN" : "OTHER SHAPES"));
                foreach (var x in some)
                {
                    var size = x;
                    var d = new SettingDef
                    {
                        Label = size.ToString(), IsAction = true, RouteLabel = "Use",
                        Value = () => ScreenSizes.Now.Is(size.W, size.H) ? "In use" : "Use",
                        Sub = () => size.Is(sw, sh) ? "Your screen's own size" : null,
                        Activate = () => ScreenSizes.Try(size, () => rebuildSoon = true),
                        Locked = ScreenSizes.Locked,
                    };
                    descs[d] = "A tries it. You then have 15 seconds to keep it, or it goes back by itself." + (fits ? "" : "\n\nThis shape doesn't match your screen, so you get black bars or a stretched picture.");
                    l.Add(d);
                }
            }
        }

        void Special(PageItem it, List<SettingDef> l)
        {
            switch (it.Id)
            {
                case "ProfileEditing":
                    {
                        var d = new SettingDef { Label = it.Text, Value = () => Profiles.EditingLabel };
                        descs[d] = "Controller settings on this page (look, sticks, buttons, vibration, flight pitch and turret speeds) belong to this controller. Everything else (camera, HUD, graphics, audio, your saved content) is the same for every controller.\n\nWith Separate controller profiles off, every controller uses the shared controller settings.";
                        l.Add(d);
                        break;
                    }
                case "SquadRules":
                    {
                        var d = new SettingDef { Label = it.Text, Value = MissionRules.SquadLine, RouteLabel = "Open", Activate = () => MissionRules.OpenSquad(() => panel.Refresh()) };
                        descs[d] = "Taking over and reviving squadmates, roles, the mortar, the PDA and what else stays the same from mission to mission. Saved at once, and used from the next mission on.";
                        l.Add(d);
                        break;
                    }
                case "KeyRows": KeyRows(l); break;
                case "SizeRows": SizeRows(l); break;
                case "LayoutShowing": l.AddRange(LayoutRows()); break;
                case "Hitmarkers":
                case "ControlHints": { var d = CombinedRow(it.Id, it.Text); if (d != null) l.Add(d); break; }
                case "MusicFolder":
                    {
                        var d = new SettingDef { Label = it.Text, Value = () => MenuMusicModel.Label(Reloaded.TrackCount), IsAction = true, RouteLabel = "Open folder", Activate = () => Folders.Open(Reloaded.MusicFolder, "the menu music folder") };
                        descs[d] = "Opens the folder in your file manager. Put .ogg, .wav or .mp3 files in it, or take them out.\n\nThe main menu picks up changes by itself after a few seconds. Several tracks play in file name order and start over. With no tracks, Reloaded's own track plays.\n\nFull path\n" + Reloaded.MusicFolder;
                        l.Add(d);
                        break;
                    }
                case "HintsAgain":
                    {
                        var d = new SettingDef { Label = it.Text, Value = () => ControlHints.Progress, IsAction = true, RouteLabel = "Reset", Activate = () => { ControlHints.ShowAgain(); rebuildAll = true; Toast.Show("First-time hints will show again"); } };
                        descs[d] = "Each hint shows once, the first time you can use that control in a quiet moment. Controls you already used count as shown.\n\nThis starts them all over again. It works at once, without Apply.";
                        l.Add(d);
                        break;
                    }
                case "About": l.AddRange(AboutRows()); break;
                case "Mods":
                    {
                        // Menu rebuild step 2: the Mods tab of the old main menu.
                        var d = new SettingDef { Label = it.Text, Value = () => "Open", RouteLabel = "Open", Activate = () => ModsTab.Instance.Open(), Locked = () => Plugin.SettingsContext == SettingsContext.InMatch ? "Only in the main menu" : null };
                        descs[d] = "Workshop mods: what each one brings, switching them on and off, and the way to the Workshop and the game's map editor.";
                        l.Add(d);
                        break;
                    }
                case "ResetAll":
                    {
                        var d = new SettingDef { Label = it.Text, Value = () => "Reset…", IsAction = true, RouteLabel = "Reset", Activate = ResetAll };
                        descs[d] = "Every setting in every category back to its default, after you confirm. Nothing is saved until you Apply, and Discard undoes it.\n\nKept: controller profiles, favorites, loadouts, map lists, filters and vehicle camera overrides. Separate controller profiles stays as it is.";
                        l.Add(d);
                        break;
                    }
                case "CameraTypeRows": foreach (var st in TypeRows(false)) l.Add(Row(st, null)); break;
                case "CameraOverrideRows":
                    {
                        int before = l.Count;
                        OverrideRows(l);
                        if (l.Count == before)
                        {
                            var d = new SettingDef { Label = "No vehicle overrides", Value = () => "" };
                            descs[d] = "Get in a vehicle, open Pause > CAMERA and choose \"This vehicle\" to give one vehicle its own camera. It shows up here.";
                            l.Add(d);
                        }
                        break;
                    }
            }
        }

        void GoPage(string target)
        {
            page = target;
            Rebuild();
            panel.Rows.Scroll.verticalNormalizedPosition = 1f;
            UpdateLayoutMode();
            FocusRows();
        }

        // B on a sub-page row: one level up, onto the route row that opened it.
        bool PageBack()
        {
            string parent = page != null ? SettingsLayout.Parent(page) : null;
            if (parent == null) return false;
            string from = SettingsLayout.Title(page);
            page = parent;
            Rebuild();
            UpdateLayoutMode();
            int i = panel.Defs.FindIndex(x => !x.Header && x.Label.ToUpperInvariant() == from);
            if (i < 0) i = panel.Defs.FindIndex(x => !x.Header);
            if (i >= 0) panel.Rows.Focus(i);
            return true;
        }

        // Package: keep the game music x menu music multiplier, and say what you actually hear.
        string MenuMusicSub()
        {
            var music = Find("game.slider.MusicVolume"); var menu = Find("Interface.MenuMusicVolume");
            if (music == null || menu == null) return null;
            float m, r;
            try { m = Convert.ToSingle(music.Value); r = Convert.ToSingle(menu.Value); } catch { return null; }
            if (music.Max > 1.5) m = (float)((m - music.Min) / (music.Max - music.Min));
            float eff = SettingsMeta.MenuMusicVolume(m, r);
            return eff <= 0f ? "Silent: Music volume is 0" : "You hear " + Mathf.RoundToInt(eff * 100f) + "%  (Music " + music.Text + " × " + menu.Text + ")";
        }

        string MemoryKey => cats[cur].Name + "|" + page;

        static float FractionOf(Setting st)
        {
            if (st.Kind != SettingKind.Number || !st.HasRange || st.Max <= st.Min) return -1f;
            try { return (float)((Convert.ToDouble(st.Value, System.Globalization.CultureInfo.InvariantCulture) - st.Min) / (st.Max - st.Min)); }
            catch { return -1f; }
        }

        // Help panel: who the value belongs to and when it takes effect.
        static string ScopeLine(Setting st)
        {
            switch (SettingsMeta.ScopeOf(st.Id))
            {
                case SettingScope.Pad: return "Saved for: " + Profiles.EditingLabel;
                case SettingScope.UiState: return "Only picks what this page shows; not a setting.";
            }
            if (SettingsMeta.IsNative(st.Id)) return "Ravenfield's own option, saved by the game on Apply. Same for every controller.";
            return "Same for every controller.";
        }


        static void Blocked(Setting st)
        {
            st.CanChange(Plugin.SettingsContext, out string why);
            if (why != null) Toast.Show(why);
        }

        // ---------- input ----------
        // v0.75.5 (Nick 11 Dec): only A enters a category's rows; the stick never crosses from the categories.
        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            // X: reset the highlighted setting. Hold X: reset the whole category.
            if (pad.Held(Btn.X))
            {
                if (resetHold >= 0f) resetHold += Time.unscaledDeltaTime;
                if (resetHold > 1f)
                {
                    resetHold = -1f;
                    ResetPage();
                }
            }
            else
            {
                if (resetHold > 0f && resetHold < 0.4f) panel.Reset(focus);
                resetHold = 0f;
            }
            return false;
        }

        float resetHold;

        // UX-02 (spec: group/category reset with confirmation): hold X asks, then resets what this page shows as draft
        // edits (Apply keeps them, Discard undoes them). Stored data and view pickers are never rows here.
        List<SettingDef> Resettable() => panel.Defs.Where(x => !x.Header && x.Reset != null && x.IsOverridden != null && x.IsOverridden()
            && !(ids.TryGetValue(x, out var id) && SettingsMeta.ScopeOf(id) == SettingScope.UiState)).ToList();

        void ResetPage()
        {
            var rows = Resettable();
            string what = page != null && SettingsLayout.Parent(page) != null ? SettingsLayout.Title(page) : cats[cur].Name;
            if (rows.Count == 0) { Toast.Show("Nothing to reset on this page"); return; }
            if (page == SettingsLayout.KeyBinds)
            {
                ActionMenu.Show("Reset key bindings", "Put the standard keys back for all " + rows.Count + " changed actions? This is saved at once.",
                    new List<KeyValuePair<string, Action>>
                    {
                        new KeyValuePair<string, Action>("Reset keys", () => { KeyBindings.ResetAll(); rebuildSoon = true; Toast.Show("Standard keys are back"); }),
                        new KeyValuePair<string, Action>("Cancel", null),
                    }, 1);
                return;
            }
            ActionMenu.Show("Reset " + what, "Set " + rows.Count + (rows.Count == 1 ? " setting" : " settings") + " on this page back to default? Nothing is saved until you Apply; Discard undoes it." +
                (rows.Any(x => ids.TryGetValue(x, out var i) && SettingsMeta.ScopeOf(i) == SettingScope.Pad) ? "\n\nController settings reset for " + Profiles.EditingLabel + "." : ""),
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Reset " + rows.Count, () =>
                    {
                        int n = 0;
                        foreach (var d in rows) { d.Reset(); if (!d.IsOverridden()) n++; }
                        rebuildSoon = true;
                        Toast.Show(n > 0 ? what + ": " + n + " reset to default (apply to keep)" : "Nothing could be reset here");
                    }),
                    new KeyValuePair<string, Action>("Cancel", null),
                }, 1);
        }

        // Support > Reset all preferences: every Reloaded preference (controller settings of the profile being edited)
        // and Ravenfield's own options, as draft edits. Saved content is never touched: controller profile files,
        // favorites, loadouts, map lists, filters, vehicle camera overrides and compatibility data are other stores.
        void ResetAll()
        {
            Find("game.");   // collect the game's options
            var all = Plugin.Registry.All.Where(x => x.Reloaded && x.Kind != SettingKind.Action && x.Id != "Controls.PerControllerProfiles"
                && (SettingsMeta.ScopeOf(x.Id) == SettingScope.Global || SettingsMeta.ScopeOf(x.Id) == SettingScope.Pad)).ToList();
            if (natives != null) all.AddRange(natives.Where(x => x.Kind != SettingKind.Action));
            var todo = all.Where(x => !x.IsDefault).ToList();
            if (todo.Count == 0) { Toast.Show("Everything is already at default"); return; }
            ActionMenu.Show("Reset all preferences", "Set " + todo.Count + (todo.Count == 1 ? " setting" : " settings") + " in every category back to default? Nothing is saved until you Apply; Discard undoes it.\n\n" +
                "Controller settings reset for " + Profiles.EditingLabel + ". Kept: controller profiles, favorites, loadouts, map lists, filters and vehicle camera overrides.",
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Reset " + todo.Count, () =>
                    {
                        int n = 0, locked = 0;
                        foreach (var st in todo) { if (st.TryReset(Plugin.SettingsContext)) n++; else if (!st.IsDefault) locked++; }
                        rebuildAll = true;
                        Toast.Show(n + " reset to default (apply to keep)" + (locked > 0 ? "  ·  " + locked + " can only change in the menu" : ""));
                    }),
                    new KeyValuePair<string, Action>("Cancel", null),
                }, 1);
        }

        // One row for two stores (SettingsLayout.Combined): On only when both are on; changing it sets both.
        SettingDef CombinedRow(string name, string label)
        {
            var parts = SettingsLayout.Combined[name].Select(Find).Where(x => x != null).ToList();
            if (parts.Count == 0) return null;
            Func<bool> on = () => parts.All(x => x.Value is bool b && b);
            var d = new SettingDef
            {
                Label = label,
                Value = () => on() ? "On" : "Off",
                Change = dir =>
                {
                    bool to = !on();
                    foreach (var st in parts) if (!st.Equal(st.Value, to) && !st.TrySet(to, Plugin.SettingsContext)) Blocked(st);
                },
                Reset = () => { foreach (var st in parts) st.TryReset(Plugin.SettingsContext); },
                IsOverridden = () => parts.Any(x => !x.IsDefault),
                IsChanged = () => parts.Any(x => SettingsSession.Changed(x.Id)),
                Locked = () => { foreach (var st in parts) { string why; if (!st.CanChange(Plugin.SettingsContext, out why)) return why; } return null; },
                Fraction = () => -1f,
                IsToggle = true,
                IsOn = on,
            };
            string what = name == "Hitmarkers" ? "the hitmarker when your shots hit" : "the prompt for what you can do next (enter a vehicle, climb a ladder)";
            descs[d] = "Shows " + what + ". One switch for both HUDs: Reloaded's and Ravenfield's own (used when the Reloaded HUD is off in Support).\n\n" +
                "It reads On only when both were on; changing it sets both. Stored now: " + string.Join(", ", parts.Select(x => (x.Reloaded ? "Reloaded " : "Ravenfield ") + x.Text).ToArray()) + ".\n\nSame for every controller.";
            defaults[d] = parts.All(x => x.Default is bool b && b) ? "On" : "Off";
            ids[d] = parts.Last().Id;   // the Reloaded store picks the HUD preview
            return d;
        }

        public override void Tick()
        {
            bool dirty = SettingsSession.Dirty;
            if (applyBtn != null && applyBtn.activeSelf != dirty) { applyBtn.SetActive(dirty); dirtyLabel.gameObject.SetActive(true); UpdatePrompts(); }
            if (dirtyLabel != null)
            {
                int n = SettingsSession.Count;
                if (dirty) KitControls.SetStatus(dirtyLabel, StatusKind.Pending, n + (n == 1 ? " unsaved change" : " unsaved changes"), Theme.Warning);
                else KitControls.SetStatus(dirtyLabel, StatusKind.Confirmed, "All changes saved", Theme.TextSecondary);
            }
            if (rebuildKeep != null) { var keep = rebuildKeep; rebuildKeep = null; RebuildKeeping(keep); }
            if (rebuildAll) { rebuildAll = false; Rebuild(); FocusRows(); }
            if (rebuildSoon) { rebuildSoon = false; Rebuild(); }
            if (cur >= 0) SettingsShots.Seen(cats[cur].Name + "-" + (page ?? "") + "-" + string.Join("+", expanded.OrderBy(x => x).ToArray()) + (SettingsSession.Dirty ? "-dirty" : "") + (ActionMenu.Instance.IsOpen ? "-dialog" : ""));
            if (Time.unscaledTime >= countAt) UpdateCounts();
            var f = MenuNav.CurrentFocus;
            int ci = f != null ? catCards.IndexOf(f) : -1;
            if (ci >= 0 && ci != cur) Select(ci);
            var def = panel.DefOf(f);
            if (def != null && !def.Header && cur >= 0) rowMemory[MemoryKey] = def.Label;
            string fid; focusedId = def != null && ids.TryGetValue(def, out fid) ? fid : null;
            if (def != null && !def.Header)
            {
                descTitle.text = def.Label;
                string s; descBody.text = descs.TryGetValue(def, out s) ? s : "";
                descFoot.text = "";
                Setting st;
                settingOf.TryGetValue(def, out st);
                ShowFacts(defaults.TryGetValue(def, out s) ? s : null, RangeText(st));
                if (settingOf.TryGetValue(def, out st) && SettingsSession.Changed(st.Id))
                    descFoot.text = "Applied now: " + Theme.Rich(Tokens.Colors.TextPrimary) + st.Format(SettingsSession.Draft.Committed(st)) + "</color>   ·   " + Theme.Rich(Tokens.Colors.Warning) + "unsaved</color>";
            }
            else if (ci >= 0)
            {
                descTitle.text = cats[ci].Name;
                ShowFacts(null, null);
                descBody.text = CategoryHelp(cats[ci].Name);
                descFoot.text = "●  changed from default";   // same neutral dot as the rows (Accent is focus only)
            }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = panel != null ? panel.DefOf(focus) : null;
            string ap;
            if (def != null && def.Activate != null && actionPrompts.TryGetValue(def, out ap)) def.RouteLabel = ap;
            panel.AddPrompts(p, def);   // UX-01: only the actions this row really has
            if (def != null && def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset (hold: page)"));
            if (def == null) p.Add(new KeyValuePair<string, string>("A", "Open"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Category"));
            if (SettingsSession.Dirty) p.Add(new KeyValuePair<string, string>("Start", "Apply"));
            p.Add(new KeyValuePair<string, string>("B", def != null ? (page != null && SettingsLayout.Parent(page) != null ? "Back" : "Categories") : Plugin.SettingsContext == SettingsContext.InMatch ? "Pause menu" : "Back"));
        }

        static string CategoryHelp(string cat)
        {
            switch (cat)
            {
                case SettingsLayout.Controls: return "How the controller, mouse and keyboard play: look speed, buttons, vibration, vehicle controls and the tactical map cursor.\n\nEditing: " + Profiles.EditingLabel + ".";
                case SettingsLayout.Camera: return "Field of view on foot, and how vehicle cameras follow: framing, lag, each vehicle type's distance and zoom, and single-vehicle overrides.";
                case SettingsLayout.Support: return "Version, logs and problem reports, switches for falling back to Ravenfield's own screens, and Reset all preferences.";
                case SettingsLayout.Gameplay: return "Bots, equipment slots, blood, and what happens when a match ends.";
                case SettingsLayout.Hud: return "What the HUD shows and how big it is, feedback like hitmarkers and prompts, reticles, markers, Spec Ops and co-op help, and menu size.";
                case SettingsLayout.Graphics: return "Quality, display and rendering detail.";
                case SettingsLayout.Audio: return "Effects and music volume, your own menu music, and output.";
            }
            return "";
        }

        public override bool OnBack()
        {
            if (panel.DefOf(MenuNav.CurrentFocus) != null)
            {
                if (PageBack()) return true;   // a sub-page: one level up
                MenuNav.RequestFocus(catCards[cur]);
                return true;
            }
            if (SettingsSession.Dirty) { Guard(() => Close()); return true; }
            Close();
            return true;
        }
    }
}