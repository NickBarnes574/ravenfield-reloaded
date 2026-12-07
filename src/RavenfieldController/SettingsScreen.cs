// Frontend SETTINGS tab (v0.33): one list for the game's own options and Reloaded's, by category.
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

namespace RavenfieldController
{
    internal class SettingsTab : FrontTab
    {
        public static readonly SettingsTab Instance = new SettingsTab();
        protected override string TabName => "SETTINGS";

        class Cat { public string Name; public bool Reloaded; public Func<List<SettingDef>> Rows; }
        List<Cat> cats;
        readonly List<GameObject> catCards = new List<GameObject>();
        int cur = -1;
        SettingsPanel panel;
        Text descTitle, descBody, descFoot;
        bool gameDirty;
        readonly Dictionary<SettingDef, string> descs = new Dictionary<SettingDef, string>();
        readonly Dictionary<SettingDef, string> defaults = new Dictionary<SettingDef, string>();

        static readonly HashSet<OptionSlider.Id> AudioSliders = new HashSet<OptionSlider.Id> { OptionSlider.Id.SfxVolume, OptionSlider.Id.MusicVolume, OptionSlider.Id.MusicStingVolume };
        static readonly HashSet<OptionDropdown.Id> AudioDropdowns = new HashSet<OptionDropdown.Id> { OptionDropdown.Id.AudioMix, OptionDropdown.Id.AudioVoiceCount };
        static readonly string[] MusicKeys = { "CustomMenuMusic", "MenuMusicVolume" };

        protected override void BuildTab()
        {
            cats = new List<Cat>
            {
                new Cat { Name = "GAME", Rows = () => GameRows(0, o => !IsAudio(o)) },
                new Cat { Name = "VIDEO", Rows = () => { var l = GameRows(1, o => true); l.Add(Route("Resolution and more (game screen)", () => OpenGameOptions(1))); return l; } },
                new Cat { Name = "AUDIO & MUSIC", Rows = () => { var l = GameRows(0, IsAudio); l.AddRange(ModRows(e => e.Definition.Section == "Interface" && MusicKeys.Contains(e.Definition.Key))); return l; } },
                new Cat { Name = "CONTROLS", Rows = () =>
                    {
                        var l = ModRows(e => e.Definition.Section == "Controls" || e.Definition.Section == "Rumble");
                        l.Add(Route("Button layout (drawn controller)", () => { if (Plugin.Settings != null) Plugin.Settings.OpenTab("LAYOUT"); }));
                        l.AddRange(GameRows(2, o => true));
                        l.Add(Route("Key bindings (game screen)", () => OpenGameOptions(2)));
                        return l;
                    } },
                new Cat { Name = "AIMING", Reloaded = true, Rows = () => ModRows(e => e.Definition.Section == "Look" || e.Definition.Section == "Sticks") },
                new Cat { Name = "VEHICLES", Reloaded = true, Rows = () => ModRows(e => e.Definition.Section == "Vehicles" || e.Definition.Section == "Markers") },
                new Cat { Name = "HUD & RETICLES", Reloaded = true, Rows = () => ModRows(e => e.Definition.Section == "Reticles") },
                new Cat { Name = "INTERFACE", Reloaded = true, Rows = () => ModRows(e => e.Definition.Section == "Interface" && !MusicKeys.Contains(e.Definition.Key)) },
                new Cat { Name = "MATCHES", Reloaded = true, Rows = () => ModRows(e => e.Definition.Section == "MapLists") },
            };

            var nav = Kit.Child("Categories", Body);
            Kit.Fill(nav, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(300, 0));
            var vl = nav.AddComponent<VerticalLayoutGroup>(); vl.spacing = 4; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;
            for (int i = 0; i < cats.Count; i++)
            {
                int idx = i;
                var go = Kit.Child("RF Category " + cats[i].Name, nav.transform);
                go.AddComponent<LayoutElement>().preferredHeight = 58;
                Kit.MakeCard(go, new Color(1, 1, 1, 0f)).onClick.AddListener(() => { Select(idx); FocusRows(); });
                var bar = Kit.Child("Bar", go.transform);
                Kit.Fill(bar, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 10), new Vector2(4, -10));
                Kit.Img(bar, Theme.Accent, false);
                Kit.Label(go.transform, cats[i].Name, 19, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-100, 0)).name = "Name";
                if (cats[i].Reloaded)
                {
                    var tag = Kit.Child("Badge", go.transform);
                    Kit.Fill(tag, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-96, -12), new Vector2(-10, 12));
                    Kit.Img(tag, Theme.Alpha(Theme.Accent, 0.14f), true);
                    Kit.Label(tag.transform, "RELOADED", 11, FontStyle.Bold, Theme.Accent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                }
                catCards.Add(go);
            }

            var rows = Kit.Child("Rows", Body);
            Kit.Fill(rows, Vector2.zero, Vector2.one, new Vector2(330, 0), new Vector2(-470, 0));
            panel = new SettingsPanel(rows.transform);
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var d = Kit.Child("Description", Body);
            Kit.Fill(d, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-440, 0), Vector2.zero);
            Kit.Img(d, Kit.CardHi, true);
            descTitle = Kit.Label(d.transform, "", 24, FontStyle.Bold, Theme.Text, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -80), new Vector2(-26, -24));
            descTitle.resizeTextForBestFit = true; descTitle.resizeTextMinSize = 16; descTitle.resizeTextMaxSize = 24;
            descBody = Kit.Label(d.transform, "", 20, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 80), new Vector2(-26, -96));
            descBody.lineSpacing = 1.3f;
            descFoot = Kit.Label(d.transform, "", 18, FontStyle.Normal, Kit.Dim, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 24), new Vector2(-26, 76));
            descFoot.supportRichText = true;
            // Live reticle preview (drawn with IMGUI over this box, like the old Mod Settings panel).
            previewBox = (RectTransform)Kit.Child("Preview", d.transform).transform;
            Kit.Fill(previewBox.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 88), new Vector2(-22, 388));
            Kit.Img(previewBox.gameObject, new Color(0.42f, 0.55f, 0.66f), true);
            var ground = Kit.Child("Ground", previewBox);
            Kit.Fill(ground, Vector2.zero, new Vector2(1, 0.38f), Vector2.zero, Vector2.zero);
            Kit.Img(ground, new Color(0.33f, 0.38f, 0.26f), true);
            previewBox.gameObject.SetActive(false);
        }

        RectTransform previewBox;
        bool PreviewOn => cur >= 0 && cats[cur].Name == "HUD & RETICLES";

        // From Plugin.OnGUI: the animated reticles over the preview box.
        public static void DrawPreview()
        {
            var s = Instance;
            if (s.previewBox == null || Kit.Top != s || !s.previewBox.gameObject.activeInHierarchy || Plugin.SettingsOpen) return;
            var c = new Vector3[4];
            s.previewBox.GetWorldCorners(c);   // screen-space overlay: world = screen pixels
            var r = new Rect(c[0].x, Screen.height - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
            float k = Screen.height / 1080f;
            var old = GUI.matrix;
            // Reticles draw at 1080p sizes; scale about the box so they match the rest of the screen.
            GUI.matrix = Matrix4x4.TRS(new Vector3(r.center.x, r.center.y, 0), Quaternion.identity, new Vector3(k, k, 1)) * Matrix4x4.TRS(new Vector3(-r.center.x, -r.center.y, 0), Quaternion.identity, Vector3.one);
            try { Reticles.DrawPreview(new Rect(r.center.x - r.width / (2 * k), r.center.y - r.height / (2 * k), r.width / k, r.height / k)); }
            finally { GUI.matrix = old; }
        }

        protected override void Shown()
        {
            int c = cur < 0 ? 0 : cur;
            cur = -1;
            Select(c);
            MenuNav.RequestFocus(catCards[c]);
        }

        public override void OnHidden()
        {
            base.OnHidden();
            if (gameDirty && Options.instance != null) { try { Options.instance.Save(); } catch (Exception e) { Plugin.Log.LogWarning("Options save: " + e.Message); } }
            gameDirty = false;
            try { Plugin.Cfg?.Save(); Profiles.SaveActive(); } catch { }
        }

        void Select(int i)
        {
            if (i == cur) return;
            cur = i;
            for (int j = 0; j < catCards.Count; j++)
            {
                bool on = j == i;
                catCards[j].GetComponent<Image>().color = on ? Kit.CardOn : new Color(1, 1, 1, 0f);
                catCards[j].transform.Find("Bar").gameObject.SetActive(on);
                catCards[j].transform.Find("Name").GetComponent<Text>().color = on ? Theme.Text : Theme.TextSecondary;
            }
            Rebuild();
            panel.Rows.Scroll.verticalNormalizedPosition = 1f;
            previewBox.gameObject.SetActive(PreviewOn);
            descBody.rectTransform.offsetMin = new Vector2(26, PreviewOn ? 400 : 80);
        }

        void Rebuild()
        {
            descs.Clear(); defaults.Clear();
            List<SettingDef> defs;
            try { defs = cats[cur].Rows(); }
            catch (Exception e) { Plugin.Log.LogWarning("Settings " + cats[cur].Name + ": " + e); defs = new List<SettingDef>(); }
            if (defs.Count == 0) defs.Add(new SettingDef { Label = "Nothing here yet", Header = true });
            panel.Set(defs);
        }

        void FocusRows()
        {
            int first = panel.Defs.FindIndex(x => !x.Header);
            if (first >= 0) panel.Rows.Focus(first);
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

        static void OpenGameOptions(int tab)
        {
            Frontend.Go(5);
            try { Options.instance.OpenTab(tab); } catch { }
        }

        static string Lbl(Component o)
        {
            var t = o.GetComponent<Text>();
            var s = t != null ? t.text.Replace("\n", " ").Trim() : o.name;
            return s;
        }

        List<SettingDef> GameRows(int tab, Func<Component, bool> want)
        {
            var list = new List<SettingDef>();
            var opt = Options.instance;
            if (opt == null) return list;
            var canvas = tab == 0 ? opt.gameOptions : tab == 1 ? opt.videoOptions : opt.inputOptions;
            if (canvas == null) return list;
            var items = canvas.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(m => m is OptionToggle || m is OptionDropdown || m is OptionSlider)
                .Where(m => want(m))
                .OrderByDescending(m => ((RectTransform)m.transform).position.y)
                .ToList();
            if (tab == 2) items = items.Where(m => m is OptionSlider s && s.id != OptionSlider.Id.JoystickDeadzone).ToList();
            if (items.Count == 0) return list;
            list.Add(Head(tab == 2 ? "MOUSE" : "RAVENFIELD"));
            foreach (var m in items)
            {
                SettingDef d = null;
                if (m is OptionToggle t) d = ToggleRow(t);
                else if (m is OptionDropdown dd) d = DropdownRow(dd);
                else if (m is OptionSlider sl) d = SliderRow(sl);
                if (d == null) continue;
                descs[d] = "Ravenfield's own option.";
                list.Add(d);
            }
            return list;
        }

        SettingDef ToggleRow(OptionToggle o)
        {
            var ui = o.GetComponentInChildren<Toggle>(true);
            Action<bool> set = v => { o.value = v; o.valueChanged = true; if (ui != null) ui.SetIsOnWithoutNotify(v); gameDirty = true; };
            var d = new SettingDef { Label = Lbl(o), Value = () => o.value ? "On" : "Off", Change = _ => set(!o.value), Reset = () => set(o.defaultValue), IsOverridden = () => o.value != o.defaultValue };
            defaults[d] = o.defaultValue ? "On" : "Off";
            return d;
        }

        SettingDef DropdownRow(OptionDropdown o)
        {
            var ui = o.GetComponentInChildren<Dropdown>(true);
            if (ui == null || ui.options.Count == 0) return null;
            Func<int, string> name = i => i >= 0 && i < ui.options.Count ? ui.options[i].text : i.ToString();
            Action<int> set = v => { o.value = v; o.valueChanged = true; ui.SetValueWithoutNotify(v); gameDirty = true; };
            int n = ui.options.Count;
            var d = new SettingDef { Label = Lbl(o), Value = () => name(o.value), Change = dir => set(((o.value + dir) % n + n) % n), Reset = () => set(o.defaultValue), IsOverridden = () => o.value != o.defaultValue };
            defaults[d] = name(o.defaultValue);
            return d;
        }

        SettingDef SliderRow(OptionSlider o)
        {
            var ui = o.GetComponentInChildren<Slider>(true);
            if (ui == null) return null;
            float min = ui.minValue, max = ui.maxValue;
            float step = ui.wholeNumbers ? Mathf.Max(1f, Mathf.Round((max - min) / 20f)) : (max - min) / 20f;
            Func<float, string> show = v => ui.wholeNumbers || max > 2f ? Mathf.RoundToInt(v).ToString() : Mathf.RoundToInt((v - min) / (max - min) * 100f) + "%";
            Action<float> set = v => { v = Mathf.Clamp(v, min, max); if (ui.wholeNumbers) v = Mathf.Round(v); o.value = v; o.valueChanged = true; ui.SetValueWithoutNotify(v); gameDirty = true; };
            var d = new SettingDef { Label = Lbl(o), Value = () => show(o.value), Change = dir => set(o.value + dir * step), Reset = () => set(o.defaultValue), IsOverridden = () => Mathf.Abs(o.value - o.defaultValue) > step * 0.25f };
            defaults[d] = show(o.defaultValue);
            return d;
        }

        // ---------- Reloaded's config entries ----------
        List<SettingDef> ModRows(Func<ConfigEntryBase, bool> want)
        {
            var list = new List<SettingDef>();
            var cfg = Plugin.Cfg;
            if (cfg == null) return list;
            bool adv = Plugin.Settings != null && Plugin.Settings.ShowAdvanced;
            var entries = cfg.Keys.Select(k => cfg[k])
                .Where(e => want(e) && (adv || !SettingsUi.IsAdvanced(e)))
                .Where(e => e.SettingType == typeof(bool) || e.SettingType == typeof(float) || e.SettingType == typeof(int) || e.SettingType.IsEnum)
                .ToList();
            string group = null;
            foreach (var g in entries.GroupBy(e => SettingsUi.GroupOf(e).Item1))
            {
                var ordered = g.OrderBy(e => e.Definition.Key.EndsWith("Controls") ? 0 : 1).ToList();
                if (g.Key != group) { group = g.Key; list.Add(Head(g.Key.ToUpperInvariant() + "   ·   RELOADED")); }
                foreach (var e in ordered)
                {
                    var entry = e;
                    var d = new SettingDef
                    {
                        Label = SettingsUi.Pretty(e.Definition.Key),
                        Value = () => SettingsUi.Show(entry),
                        Change = dir => SettingsUi.Adjust(entry, dir),
                        Reset = () => entry.BoxedValue = entry.DefaultValue,
                        IsOverridden = () => !SettingsUi.IsDefault(entry),
                    };
                    descs[d] = e.Description.Description;
                    defaults[d] = SettingsUi.ShowValueOf(entry, entry.DefaultValue);
                    list.Add(d);
                }
            }
            return list;
        }

        // ---------- input ----------
        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) panel.Reset(focus);
            if (pad.Pressed(Btn.Y) && Plugin.Settings != null)
            {
                Plugin.Settings.ShowAdvanced = !Plugin.Settings.ShowAdvanced;
                Rebuild();
                Toast.Show(Plugin.Settings.ShowAdvanced ? "Advanced options shown" : "Advanced options hidden");
            }
            return false;
        }

        public override void Tick()
        {
            var f = MenuNav.CurrentFocus;
            int ci = f != null ? catCards.IndexOf(f) : -1;
            if (ci >= 0 && ci != cur) Select(ci);
            if (Kit.Top == this && Input.GetKeyDown(KeyCode.Delete)) panel.Reset(f);
            var def = panel.DefOf(f);
            if (def != null && !def.Header)
            {
                descTitle.text = def.Label;
                string s; descBody.text = descs.TryGetValue(def, out s) ? s : "";
                descFoot.text = defaults.TryGetValue(def, out s) ? "Default: <color=#F2F3F5>" + s + "</color>" : "";
            }
            else if (ci >= 0)
            {
                descTitle.text = cats[ci].Name;
                descBody.text = cats[ci].Reloaded ? "Settings added by Ravenfield: Reloaded." : "Ravenfield's own options, with Reloaded's where they belong.";
                descFoot.text = "<color=#FFAA2B>●</color> changed from default";
            }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = panel != null ? panel.DefOf(focus) : null;
            if (def != null && def.Change != null) p.Add(new KeyValuePair<string, string>("DLR", "Change"));
            if (def != null && def.Activate != null) p.Add(new KeyValuePair<string, string>("A", "Open"));
            if (def != null && def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset"));
            if (def == null) p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("Y", Plugin.Settings != null && Plugin.Settings.ShowAdvanced ? "Hide advanced" : "Show advanced"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("B", def != null ? "Categories" : "Home"));
        }

        public override bool OnBack()
        {
            if (panel.DefOf(MenuNav.CurrentFocus) != null) { MenuNav.RequestFocus(catCards[cur]); return true; }
            return base.OnBack();
        }
    }
}
