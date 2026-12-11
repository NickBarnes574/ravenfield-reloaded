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
    internal class SettingsTab : FrontTab
    {
        public static readonly SettingsTab Instance = new SettingsTab();
        protected override string TabName => "SETTINGS";

        static ConfigEntry<bool> showAdvanced;
        public static bool ShowAdvanced { get => showAdvanced != null && showAdvanced.Value; set { if (showAdvanced != null) showAdvanced.Value = value; } }
        public static void Bind(ConfigFile c) => showAdvanced = c.Bind("Settings", "ShowAdvanced", false, "Show fine-tuning settings in Settings.");

        // ---------- opening ----------
        bool standalone;          // opened on its own (pause menu, shortcuts) rather than as a frontend tab
        int closedFrame = -10;
        public static bool StandaloneOpen => Instance.standalone && Instance.IsOpen;
        // True while open from the pause menu, and for a frame after (so the same Esc doesn't also resume).
        public static bool BlocksPauseClose => StandaloneOpen || Time.frameCount - Instance.closedFrame <= 1;

        // Pause menu SETTINGS / View, or a shortcut. category: open on that one (null = where you left it).
        public static void OpenStandalone(string category = null)
        {
            var s = Instance;
            if (s.IsOpen) return;
            s.standalone = true;
            if (category != null) s.wantCategory = category;
            s.Open();
        }

        // In the frontend: the SETTINGS tab itself, on a category.
        public static void OpenInFrontend(string category)
        {
            var s = Instance;
            if (category != null) s.wantCategory = category;
            if (Kit.Top is FrontTab ft && ft != s) Kit.Swap(ft, s);
            else if (!s.IsOpen) OpenStandalone(category);
        }
        string wantCategory;

        public override void OnShown()
        {
            SettingsSession.Begin();   // UX-02: changes are a draft until Apply
            var inVeh = CameraSettings.Current;   // camera rows start on the vehicle type you're in (CAM-3)
            if (inVeh != null) CameraSettings.Editing = inVeh.Value;
            if (!standalone) { TitleText.text = "RAVENFIELD  " + Theme.Rich(Tokens.Colors.Accent) + "RELOADED</color>"; base.OnShown(); return; }
            TitleText.supportRichText = true;
            TitleText.text = "SETTINGS";
            SubText.fontSize = TS.Body; SubText.fontStyle = FontStyle.Normal; SubText.color = Theme.TextSecondary;   // FrontTab styles it as the version line
            SubText.text = Plugin.SettingsContext == SettingsContext.InMatch ? "Paused  ·  " + Screens.PauseInfo() : "Ravenfield and Reloaded";
            Kit.Clear(TabRow);
            Shown();
        }

        public override bool OnTab(int dir)
        {
            if (!standalone) { if (SettingsSession.Dirty) { Guard(() => base.OnTab(dir)); return true; } return base.OnTab(dir); }
            int n = cats.Count;
            Select(((cur + dir) % n + n) % n);
            MenuNav.RequestFocus(catCards[cur]);
            return true;
        }

        // UX-02: Menu (Xbox ≡, PlayStation Options, Enter) applies pending changes.
        public override bool OnPrimary()
        {
            if (SettingsSession.Dirty) { ApplyNow(); return true; }
            return standalone ? false : base.OnPrimary();
        }

        void ApplyNow()
        {
            SettingsSession.Apply();
            gameDirty = false;
            panel.Refresh();
        }

        // ---------- unsaved changes (UX-02 transaction) ----------
        Text dirtyLabel;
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

        class Cat { public string Name; public bool Reloaded; public Func<List<SettingDef>> Rows; }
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

        static readonly HashSet<OptionSlider.Id> AudioSliders = new HashSet<OptionSlider.Id> { OptionSlider.Id.SfxVolume, OptionSlider.Id.MusicVolume, OptionSlider.Id.MusicStingVolume };
        static readonly HashSet<OptionDropdown.Id> AudioDropdowns = new HashSet<OptionDropdown.Id> { OptionDropdown.Id.AudioMix, OptionDropdown.Id.AudioVoiceCount };

        protected override void BuildTab()
        {
            catCards.Clear();
            cats = new List<Cat>
            {
                new Cat { Name = "GAME", Rows = () => GameRows(0, o => !IsAudio(o)) },
                new Cat { Name = "VIDEO", Rows = () => { var l = GameRows(1, o => true); l.Add(Route("Resolution and more (game screen)", () => OpenGameOptions(1))); return l; } },
                new Cat { Name = "AUDIO & MUSIC", Rows = () => { var l = GameRows(0, IsAudio); l.AddRange(ModRows(x => x.Category == "AUDIO & MUSIC")); return l; } },
                new Cat { Name = "CONTROLS", Rows = () =>
                    {
                        var l = ModRows(x => x.Category == "CONTROLS");
                        l.Add(Route("Button layout (drawn controller)", () => { Select(cats.FindIndex(x => x.Name == LayoutCat)); FocusRows(); }));
                        l.AddRange(GameRows(2, o => true));
                        l.Add(Route("Key bindings (game screen)", () => OpenGameOptions(2)));
                        return l;
                    } },
                new Cat { Name = "AIMING", Reloaded = true, Rows = () => ModRows(x => x.Category == "AIMING") },
                new Cat { Name = "VEHICLES", Reloaded = true, Rows = () => { var l = ModRows(x => x.Category == "VEHICLES"); OverrideRows(l); return l; } },
                new Cat { Name = "HUD & RETICLES", Reloaded = true, Rows = () => ModRows(x => x.Category == "HUD & RETICLES") },
                new Cat { Name = "INTERFACE", Reloaded = true, Rows = () => ModRows(x => x.Category == "INTERFACE") },
                new Cat { Name = "MATCHES", Reloaded = true, Rows = () => ModRows(x => x.Category == "MATCHES") },
                new Cat { Name = LayoutCat, Reloaded = true, Rows = LayoutRows },
                new Cat { Name = AboutCat, Reloaded = true, Rows = AboutRows },
            };

            // UX-02: pending changes in the footer, with a clickable APPLY (Menu / Enter do the same).
            dirtyLabel = Kit.Label(ActionRow, "", TS.Body, FontStyle.Normal, Theme.Warning, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dirtyLabel.gameObject.AddComponent<LayoutElement>().preferredWidth = 300;
            applyBtn = Kit.Button(ActionRow, "APPLY", Kit.Style.Primary, () => ApplyNow(), 200).gameObject;
            applyBtn.SetActive(false);
            dirtyLabel.gameObject.SetActive(false);

            var nav = Kit.Child("Categories", Body);
            nav.AddComponent<NavRegion>().Title = "CATEGORIES";   // UX-01: the D-pad stays in the categories
            Kit.Fill(nav, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(300, 0));
            var vl = nav.AddComponent<VerticalLayoutGroup>(); vl.spacing = Tokens.Space.XS; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            for (int i = 0; i < cats.Count; i++)
            {
                int idx = i;
                var go = Kit.Child("RF Category " + cats[i].Name, nav.transform);
                go.AddComponent<LayoutElement>().preferredHeight = Tokens.Metrics.SettingsRowHeight;
                Kit.MakeCard(go, Theme.Clear).onClick.AddListener(() => { Select(idx); FocusRows(); });
                var bar = Kit.Child("Bar", go.transform);
                Kit.Fill(bar, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 10), new Vector2(4, -10));
                Kit.Img(bar, Kit.CurrentMark, false);   // UX-01: current category = neutral bar (Accent = focus)
                Kit.Label(go.transform, cats[i].Name, TS.Body, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-20, 0)).name = "Name";
                catCards.Add(go);
            }

            var rows = Kit.Child("Rows", Body);
            rows.AddComponent<NavRegion>().Title = "SETTINGS";   // ...and in the rows (left/right adjust there; B goes back)
            Kit.Fill(rows, Vector2.zero, Vector2.one, new Vector2(330, 0), new Vector2(-470, 0));
            rowsRt = (RectTransform)rows.transform;
            panel = new SettingsPanel(rows.transform) { Direct = true };   // UX-01 (v0.75.1): A toggles, left/right step
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Button layout: the drawn controller under its one row (drawn with IMGUI, from Plugin.OnGUI).
            layoutBox = (RectTransform)Kit.Child("Layout", Body).transform;
            Kit.Fill(layoutBox.gameObject, Vector2.zero, Vector2.one, new Vector2(330, 0), new Vector2(0, -84));
            Kit.Img(layoutBox.gameObject, Kit.CardHi, true);
            layoutBox.gameObject.SetActive(false);

            var d = Kit.Child("Description", Body);
            descPanel = d;
            Kit.Fill(d, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-440, 0), Vector2.zero);
            Kit.Img(d, Kit.CardHi, true);
            descTitle = Kit.Label(d.transform, "", TS.Heading, FontStyle.Bold, Theme.Text, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -80), new Vector2(-26, -24));
            descTitle.resizeTextForBestFit = true; descTitle.resizeTextMinSize = TS.ItemTitle; descTitle.resizeTextMaxSize = TS.Heading;
            descBody = Kit.Label(d.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 80), new Vector2(-26, -96));
            descBody.lineSpacing = 1.3f; descBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            descFoot = Kit.Label(d.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 24), new Vector2(-26, 76));
            descFoot.supportRichText = true; descFoot.verticalOverflow = VerticalWrapMode.Overflow;   // UX-02: a second line (applied value) grows upward
            // Live reticle preview (drawn with IMGUI over this box, like the old Mod Settings panel).
            previewBox = (RectTransform)Kit.Child("Preview", d.transform).transform;
            Kit.Fill(previewBox.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 88), new Vector2(-22, 388));
            Kit.Img(previewBox.gameObject, new Color(0.42f, 0.55f, 0.66f), true);
            var ground = Kit.Child("Ground", previewBox);
            Kit.Fill(ground, Vector2.zero, new Vector2(1, 0.38f), Vector2.zero, Vector2.zero);
            Kit.Img(ground, new Color(0.33f, 0.38f, 0.26f), true);
            previewBox.gameObject.SetActive(false);
        }

        RectTransform previewBox, layoutBox, rowsRt;
        GameObject descPanel;
        bool PreviewOn => cur >= 0 && cats[cur].Name == "HUD & RETICLES";
        const string LayoutCat = "BUTTON LAYOUT";
        bool LayoutOn => cur >= 0 && cats[cur].Name == LayoutCat;
        int layoutCtx;

        // v0.66.0 (board Safe 1): what a helper asks for first. Info rows are read-only (no Change, so no edit
        // mode); action rows use Activate with their own A prompt (actionPrompts).
        public const string AboutCat = "ABOUT";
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
                if (hud) Hud.DrawPreview(box, s.focusedId.Substring(4)); else Reticles.DrawPreview(box);
            }
            finally { GUI.matrix = old; }
        }

        protected override void Shown()
        {
            int c = cur < 0 ? 0 : cur;
            if (wantCategory != null) { int w = cats.FindIndex(x => x.Name == wantCategory); if (w >= 0) c = w; wantCategory = null; }
            cur = -1;
            Select(c);
            MenuNav.RequestFocus(catCards[c]);
        }

        public override void OnHidden()
        {
            base.OnHidden();
            SettingsSession.End();   // UX-02: anything not applied is discarded (every normal exit asked first); saves the file once
            gameDirty = false;
            try { Profiles.SaveActive(); } catch { }
            if (standalone) closedFrame = Time.frameCount;
            standalone = false;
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
            }
            Rebuild();
            panel.Rows.Scroll.verticalNormalizedPosition = 1f;
            previewBox.gameObject.SetActive(PreviewOn);
            layoutBox.gameObject.SetActive(LayoutOn);
            descPanel.SetActive(!LayoutOn);
            if (LayoutOn) { rowsRt.anchorMin = new Vector2(0, 1); rowsRt.offsetMin = new Vector2(330, -76); rowsRt.offsetMax = new Vector2(0, 0); }
            else { rowsRt.anchorMin = Vector2.zero; rowsRt.offsetMin = new Vector2(330, 0); rowsRt.offsetMax = new Vector2(-470, 0); }
            descBody.rectTransform.offsetMin = new Vector2(26, PreviewOn ? 400 : 80);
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
            string want; rowMemory.TryGetValue(cats[cur].Name, out want);
            var labels = panel.Defs.Select(x => x.Header ? null : x.Label).ToList();
            int i = InteractionModel.RestoreIndex(labels, want, -1);
            while (i >= 0 && i < panel.Defs.Count && panel.Defs[i].Header) i++;
            if (i < 0 || i >= panel.Defs.Count) i = panel.Defs.FindIndex(x => !x.Header);
            if (i >= 0) panel.Rows.Focus(i);
        }

        static SettingDef Head(string text) => new SettingDef { Label = text, Header = true };

        SettingDef Route(string label, Action a)
        {
            var d = new SettingDef { Label = label, Activate = a, Value = () => "" };
            descs[d] = "Opens another screen.";
            return d;
        }

        // ---------- the game's options ----------
        static bool IsAudio(Component o)
        {
            if (o is OptionSlider s) return AudioSliders.Contains(s.id);
            if (o is OptionDropdown d) return AudioDropdowns.Contains(d.id);
            return false;
        }

        // Fallback for what this screen doesn't cover (key bindings, resolution): Ravenfield's own Options.
        // From the pause menu it opens over the pause menu (B returns there).
        void OpenGameOptions(int tab)
        {
            if (SettingsSession.Dirty) { Guard(() => OpenGameOptions(tab)); return; }
            if (Plugin.SettingsContext == SettingsContext.InMatch || standalone)
            {
                Close();
                try { Options.Show(); Options.instance.OpenTab(tab); } catch (Exception e) { Plugin.Log.LogWarning("Options: " + e.Message); }
                return;
            }
            Frontend.Go(5);
            try { Options.instance.OpenTab(tab); } catch { }
        }

        List<SettingDef> GameRows(int tab, Func<Component, bool> want)
        {
            var list = new List<SettingDef>();
            var settings = GameSettings.Collect(tab, want, cats[cur].Name, () => gameDirty = true);
            if (settings.Count == 0) return list;
            list.Add(Head(tab == 2 ? "MOUSE" : "RAVENFIELD"));
            foreach (var st in settings) list.Add(Row(st));
            return list;
        }

        // ---------- Reloaded's config entries (from the shared registry) ----------
        List<SettingDef> ModRows(Func<Setting, bool> want)
        {
            var list = new List<SettingDef>();
            bool adv = ShowAdvanced;
            string group = null;
            foreach (var st in Plugin.Registry.All.Where(x => x.Reloaded && want(x) && (adv || !x.Advanced) && (x.Visible == null || x.Visible())).GroupBy(x => x.Group).SelectMany(g => g.OrderBy(x => x.Id.EndsWith("Controls") ? 0 : 1)))
            {
                if (st.Group != group) { group = st.Group; list.Add(Head(group.ToUpperInvariant())); }
                list.Add(Row(st));
            }
            return list;
        }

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
                var d = new SettingDef { Label = name, Value = () => "Clear", Activate = () => { CameraOverrides.Clear(key); rebuildAll = true; Toast.Show("CAMERA OVERRIDE CLEARED"); } };
                descs[d] = name + " (" + (key.StartsWith("vanilla/") ? "Ravenfield" : "Workshop " + key.Substring(0, Mathf.Max(0, slash))) + "): " + what +
                    ".\n\nA clears it. To change it, get in the vehicle and open Pause > CAMERA. Overrides are local: in co-op your partner never sees them.";
                l.Add(d);
            }
            var all = new SettingDef { Label = "Clear all overrides", Value = () => "", Activate = () => { CameraOverrides.ClearAll(); rebuildAll = true; Toast.Show("CAMERA OVERRIDES CLEARED"); } };
            descs[all] = "Removes every vehicle's own camera values; they follow their type's settings again.";
            l.Add(all);
        }

        // One row for any registry setting, whoever stores it.
        SettingDef Row(Setting st)
        {
            var d = new SettingDef
            {
                Label = st.Label,
                Value = () => st.Text,
                Change = st.Kind == SettingKind.Action ? (Action<int>)null : dir => { if (!st.TryChange(dir, Plugin.SettingsContext)) Blocked(st); else if (st.Rebuilds) rebuildKeep = st.Id; },
                Activate = st.Kind == SettingKind.Action ? st.Run : null,
                Reset = st.Kind == SettingKind.Action ? (Action)null : () => { st.TryReset(Plugin.SettingsContext); if (st.Rebuilds) rebuildKeep = st.Id; },
                IsOverridden = () => !st.IsDefault,
                IsChanged = () => SettingsSession.Changed(st.Id),
                Locked = () => st.CanChange(Plugin.SettingsContext, out string why) ? null : why,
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
            descs[d] = (st.Help ?? "") + (note.Length > 0 ? "\n\n" + note : "");
            if (st.Kind != SettingKind.Action) defaults[d] = st.DefaultText;
            ids[d] = st.Id;
            settingOf[d] = st;
            return d;
        }

        readonly Dictionary<SettingDef, Setting> settingOf = new Dictionary<SettingDef, Setting>();

        static void Blocked(Setting st)
        {
            st.CanChange(Plugin.SettingsContext, out string why);
            if (why != null) Toast.Show(why.ToUpperInvariant());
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
                    int n = Plugin.Registry.ResetCategory(cats[cur].Name, Plugin.SettingsContext);
                    if (gameDirty || n > 0) Rebuild();
                    Toast.Show(n > 0 ? cats[cur].Name + " RESET TO DEFAULTS (APPLY TO KEEP)" : "NOTHING TO RESET");
                }
            }
            else
            {
                if (resetHold > 0f && resetHold < 0.4f) panel.Reset(focus);
                resetHold = 0f;
            }
            if (pad.Pressed(Btn.Y))
            {
                ShowAdvanced = !ShowAdvanced;
                Rebuild();
                Toast.Show(ShowAdvanced ? "Advanced options shown" : "Advanced options hidden");
            }
            return false;
        }

        float resetHold;

        public override void Tick()
        {
            bool dirty = SettingsSession.Dirty;
            if (applyBtn != null && applyBtn.activeSelf != dirty) { applyBtn.SetActive(dirty); dirtyLabel.gameObject.SetActive(dirty); UpdatePrompts(); }
            if (dirty) { int n = SettingsSession.Count; dirtyLabel.text = "●  " + n + (n == 1 ? " unsaved change" : " unsaved changes"); }
            if (rebuildKeep != null) { var keep = rebuildKeep; rebuildKeep = null; RebuildKeeping(keep); }
            if (rebuildAll) { rebuildAll = false; Rebuild(); FocusRows(); }
            var f = MenuNav.CurrentFocus;
            int ci = f != null ? catCards.IndexOf(f) : -1;
            if (ci >= 0 && ci != cur) Select(ci);
            var def = panel.DefOf(f);
            if (def != null && !def.Header && cur >= 0) rowMemory[cats[cur].Name] = def.Label;
            string fid; focusedId = def != null && ids.TryGetValue(def, out fid) ? fid : null;
            if (def != null && !def.Header)
            {
                descTitle.text = def.Label;
                string s; descBody.text = descs.TryGetValue(def, out s) ? s : "";
                descFoot.text = defaults.TryGetValue(def, out s) ? "Default: " + Theme.Rich(Tokens.Colors.TextPrimary) + s + "</color>" : "";
                Setting st;
                if (settingOf.TryGetValue(def, out st) && SettingsSession.Changed(st.Id))
                    descFoot.text += "\nApplied now: " + Theme.Rich(Tokens.Colors.TextPrimary) + st.Format(SettingsSession.Draft.Committed(st)) + "</color>   ·   " + Theme.Rich(Tokens.Colors.Warning) + "unsaved</color>";
            }
            else if (ci >= 0)
            {
                descTitle.text = cats[ci].Name;
                descBody.text = cats[ci].Reloaded ? "Settings added by Ravenfield: Reloaded." : "Ravenfield's own options, with Reloaded's where they belong.";
                descFoot.text = "●  changed from default";   // same neutral dot as the rows (Accent is focus only)
            }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = panel != null ? panel.DefOf(focus) : null;
            string ap;
            if (def != null && def.Activate != null && actionPrompts.TryGetValue(def, out ap)) def.RouteLabel = ap;
            panel.AddPrompts(p, def);   // UX-01: only the actions this row really has
            if (def != null && def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset (hold: all)"));
            if (def == null) p.Add(new KeyValuePair<string, string>("A", "Open"));
            p.Add(new KeyValuePair<string, string>("Y", ShowAdvanced ? "Hide advanced" : "Show advanced"));
            p.Add(new KeyValuePair<string, string>("LB RB", standalone ? "Category" : "Tabs"));
            if (SettingsSession.Dirty) p.Add(new KeyValuePair<string, string>("Start", "Apply"));
            p.Add(new KeyValuePair<string, string>("B", def != null ? "Categories" : standalone ? (Plugin.SettingsContext == SettingsContext.InMatch ? "Pause menu" : "Back") : "Play"));
        }

        public override bool OnBack()
        {
            if (panel.DefOf(MenuNav.CurrentFocus) != null)
            {
                MenuNav.RequestFocus(catCards[cur]);
                return true;
            }
            if (SettingsSession.Dirty) { Guard(() => { if (standalone) Close(); else base.OnBack(); }); return true; }
            if (standalone) { Close(); return true; }
            return base.OnBack();
        }
    }
}
