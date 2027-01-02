// MUTATORS on one screen (menu rebuild step 5, Nick 2 Jan 2027, drawing 5-mutators): switches on the left, what the highlighted one
// does and its settings on the right. The set is the game's own gameInfo.activeMutators and the settings are its mutator
// configuration, both changed at once. Replaces the manager of UX-03d with its pills, filters and separate settings page.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ravenfield.Configuration;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MutatorsScreen : KitScreen
    {
        public static readonly MutatorsScreen Instance = new MutatorsScreen();
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Layout at the 1920x1080 reference body; no tokens exist for these blocks.
        const float ListW = 664f, RowH = 84f;                 // the drawing's list
        const float DescMax = 232f;                           // eight lines; a longer text is cut when settings follow
        static float X { get { return Tokens.Space.XL; } }

        KitList rows;
        KitSearch searchField; GameObject searchBox, listWrap, emptyState, detail, detailEmpty;
        Text dName, dSource, dDesc, settingsCaption;
        SettingsPanel settings;
        List<MutatorEntryData> all = new List<MutatorEntryData>(), shown = new List<MutatorEntryData>();
        HashSet<MutatorEntryData> first = new HashSet<MutatorEntryData>();      // on when the screen opened: at the top, and nothing jumps while you switch
        string search = "";
        MutatorEntryData sel; float placed = -1f; bool refocus;
        Action onDone;
        static HashSet<MutatorEntryData> Active => ArmiesScreen.Active;

        public static void Show(Action done) { Instance.onDone = done; Instance.Open(); }

        protected override void Build()
        {
            TitleText.text = "MUTATORS";
            float gap = Tokens.Metrics.ColumnGap;
            var left = Kit.Place(Kit.Child("Mutators", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0));
            KitHousing.Round(left);
            searchBox = Kit.Child("Search", left.transform);
            var h = searchBox.AddComponent<HorizontalLayoutGroup>(); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
            searchField = KitControls.SearchField(searchBox.transform, "Search mutators", "Search mutators", () => search, s => { search = (s ?? "").Trim(); List(null); });
            listWrap = Kit.Child("List", left.transform);
            rows = new KitList(listWrap.transform, "Rows", Tokens.Space.S, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            emptyState = KitControls.EmptyState(listWrap.transform, EmptyKind.Filtered, "", "", "CLEAR SEARCH", () => { search = ""; List(null); }, IconId.X, 260f);
            Kit.Fill(emptyState, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var right = Kit.Place(Kit.Child("Details", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), Vector2.zero);
            KitHousing.Round(right);
            detailEmpty = KitControls.EmptyDetail(right.transform, "No mutator selected");
            detail = Kit.Place(Kit.Child("Mutator", right.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dName = Kit.Label(detail.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(X, -66), new Vector2(-X, -16)); KitFitLabel.Attach(dName);
            dSource = Kit.Label(detail.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(X, -96), new Vector2(-X, -68));
            dDesc = Kit.Label(detail.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), Vector2.one, new Vector2(X, -200), new Vector2(-X, -112));
            dDesc.horizontalOverflow = HorizontalWrapMode.Wrap; dDesc.verticalOverflow = VerticalWrapMode.Truncate; dDesc.lineSpacing = 1.2f;
            settingsCaption = Kit.Label(detail.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
            settings = new SettingsPanel(detail.transform, true) { Direct = true };
            settings.Changed = () => UpdatePrompts();
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => Close(), 220, IconId.Check, true);
        }

        public override void OnShown()
        {
            all = ArmiesScreen.AllMutators(); first = new HashSet<MutatorEntryData>(Active);
            search = ""; sel = null;
            bool many = all.Count > MutatorView.SearchFrom;
            float pad = Tokens.Space.M, top = many ? pad + Tokens.Metrics.MinimumControlHeight + Tokens.Space.M : pad;
            searchBox.SetActive(many);
            Kit.Fill(searchBox, new Vector2(0, 1), Vector2.one, new Vector2(pad, -pad - Tokens.Metrics.MinimumControlHeight), new Vector2(-pad, -pad));
            Kit.Fill(listWrap, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -top));
            List(null);
        }

        void List(MutatorEntryData keep)
        {
            var facts = all.Select((m, i) => new MutRow { Name = m.name ?? "", Desc = m.description ?? "", Mod = m.IsOfficial() ? "" : m.GetModTitle() ?? "", First = first.Contains(m), Order = i });
            shown = MutatorView.List(facts, search).Select(r => all[r.Order]).ToList();
            rows.SetCount(shown.Count);
            searchField.Refresh();
            bool none = shown.Count == 0;
            emptyState.SetActive(none); rows.Rect.gameObject.SetActive(!none);
            if (none)
            {
                foreach (var t in emptyState.GetComponentsInChildren<Text>(true)) { if (t.name == "Title") t.text = MutatorView.EmptyTitle(all.Count); else if (t.name == "Reason") t.text = MutatorView.EmptyBody(all.Count); }
                var b = emptyState.GetComponentInChildren<Button>(true); if (b != null) b.gameObject.SetActive(all.Count > 0);
            }
            SubText.text = MutatorView.Subtitle(all.Count(m => Active.Contains(m)));
            int at = Math.Max(0, shown.IndexOf(keep));
            if (Kit.Top != this) refocus = true;
            else if (!none) rows.Focus(at);
            else { var b = emptyState.GetComponentInChildren<Button>(); if (b != null) MenuNav.RequestFocus(b.gameObject); }
            Pick(none ? null : shown[at]);
        }

        // ---------- the list ----------
        GameObject CreateRow(RectTransform parent)
        {
            var item = KitControls.ListItem(parent, "", "meta"); var go = item.gameObject;
            go.GetComponent<LayoutElement>().preferredHeight = RowH;
            item.Button.onClick.AddListener(() => { int i = rows.IndexOf(go); if (i >= 0) Toggle(shown[i]); });
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var depth = go.GetComponent<KitDepth>(); if (depth != null) depth.Row = false;     // a card, as drawn
            var m = shown[i]; var item = go.GetComponent<KitListItem>(); bool on = Active.Contains(m);
            item.Title.text = m.name;
            item.Meta.text = MutatorView.Meta(m.IsOfficial(), m.IsOfficial() || m.GetModTitle() == m.name ? "" : m.GetModTitle(), Fields(m).Count(f => !(f is MutatorConfigurationLabel)));
            KitControls.SetTrailingSwitch(item, on, false);
            item.Status.text = on ? "On" : "Off"; item.Status.color = on ? Theme.TextPrimary : Theme.TextSecondary;
        }

        void Toggle(MutatorEntryData m)
        {
            if (!Active.Remove(m)) Active.Add(m);
            rows.Refresh(); Pick(m); Caption();
            SubText.text = MutatorView.Subtitle(all.Count(x => Active.Contains(x)));
            UpdatePrompts();
        }

        // ---------- what it does, and its settings ----------
        static List<SortableConfigurationField> Fields(MutatorEntryData m)
        {
            if (m == null || m.configuration == null || !m.configuration.HasAnyFields()) return new List<SortableConfigurationField>();
            return m.configuration.GetAllFields().Where(f => f != null && !(f is MutatorConfigurationLabel && string.IsNullOrEmpty(f.displayName))).OrderBy(f => f.orderPriority).ToList();
        }

        void Pick(MutatorEntryData m)
        {
            if (m == sel && detail.activeSelf == (m != null)) return;
            sel = m; placed = -1f;
            detail.SetActive(m != null); detailEmpty.SetActive(m == null);
            if (m == null) { settings.Set(new List<SettingDef>()); return; }
            KitFitLabel.SetText(dName, m.name.ToUpperInvariant());
            dSource.text = MutatorView.Source(m.IsOfficial(), m.IsOfficial() || m.GetModTitle() == m.name ? "" : m.GetModTitle());
            dDesc.text = MutatorView.Description(m.description);
            var defs = new List<SettingDef>();
            try
            {
                var cd = ModManager.GetMutatorConfiguration(m);
                foreach (var f in Fields(m)) { var d = f is MutatorConfigurationLabel ? new SettingDef { Label = f.displayName.ToUpperInvariant(), Header = true } : Def(cd, f); if (d != null) defs.Add(d); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Settings of " + m.name + ": " + e.Message); }
            settings.Set(defs);
            Caption(); Under();
        }

        void Caption() { settingsCaption.text = MutatorView.SettingsCaption(sel != null && Active.Contains(sel)); }

        // The text takes the lines it needs, the settings the rest.
        void Under()
        {
            bool any = settings.Defs.Count > 0; float w = dDesc.rectTransform.rect.width;
            if (w == placed) return;
            placed = w;
            float y = 112f, h = any ? Mathf.Min(DescMax, Mathf.Ceil(dDesc.preferredHeight) + 4f) : 0f;
            if (any) Kit.Fill(dDesc.gameObject, new Vector2(0, 1), Vector2.one, new Vector2(X, -y - h), new Vector2(-X, -y));
            else Kit.Fill(dDesc.gameObject, Vector2.zero, Vector2.one, new Vector2(X, X), new Vector2(-X, -y));
            settingsCaption.gameObject.SetActive(any); settings.Rows.Rect.gameObject.SetActive(any);
            if (!any) return;
            y += h + Tokens.Space.XL;
            Kit.Fill(settingsCaption.gameObject, new Vector2(0, 1), Vector2.one, new Vector2(X, -y - 30), new Vector2(-X, -y));
            Kit.Fill(settings.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -y - 30 - Tokens.Space.S));
        }

        static SettingDef Def(ConfigurationData cd, SortableConfigurationField f)
        {
            string id = f.id, label = string.IsNullOrEmpty(f.displayName) ? f.id : f.displayName;
            if (f is IntegerConfigurationField fi)
                return new SettingDef { Label = label, IsNumber = true, Value = () => cd.integers.Get(id).ToString(), Change = x => cd.SetInt(id, cd.integers.Get(id) + x * Step()), Reset = () => cd.SetInt(id, fi.value) };
            if (f is FloatConfigurationField ff)
            {
                float step = Mathf.Abs(ff.value) >= 10f ? 1f : 0.1f;
                return new SettingDef { Label = label, IsNumber = true, Value = () => cd.floats.Get(id).ToString("0.##", Inv), Change = x => cd.SetFloat(id, cd.floats.Get(id) + x * step * Step()), Reset = () => cd.SetFloat(id, ff.value) };
            }
            if (f is RangeConfigurationField fr && fr.value != null)
            {
                var data = fr.value;
                float step = data.wholeNumbers ? 1f : Mathf.Max(0.01f, (data.max - data.min) / 20f);
                return new SettingDef { Label = label, IsNumber = true, Fraction = () => data.max > data.min ? (cd.ranges.Get(id) - data.min) / (data.max - data.min) : -1f,
                    SetFraction = x => { float v = data.min + Mathf.Clamp01(x) * (data.max - data.min); cd.SetRange(id, data.wholeNumbers ? Mathf.Round(v) : v); },
                    Value = () => data.wholeNumbers ? Mathf.RoundToInt(cd.ranges.Get(id)).ToString() : cd.ranges.Get(id).ToString("0.##", Inv), Change = x => cd.SetRange(id, Mathf.Clamp(cd.ranges.Get(id) + x * step, data.min, data.max)), Reset = () => cd.SetRange(id, data.value) };
            }
            if (f is BoolConfigurationField fb)
                return new SettingDef { Label = label, IsToggle = true, IsOn = () => cd.bools.Get(id), Value = () => cd.bools.Get(id) ? "On" : "Off", Change = x => cd.SetBool(id, !cd.bools.Get(id)), Reset = () => cd.SetBool(id, fb.value) };
            if (f is DropdownConfigurationField fd && fd.value != null && fd.value.labels != null && fd.value.labels.Length > 0)
            {
                var labels = fd.value.labels;
                return new SettingDef { Label = label, Choices = () => labels, ChoiceIndex = () => Mathf.Clamp(cd.dropdowns.Get(id), 0, labels.Length - 1), Value = () => labels[Mathf.Clamp(cd.dropdowns.Get(id), 0, labels.Length - 1)], Change = x => cd.SetDropdown(id, ((cd.dropdowns.Get(id) + x) % labels.Length + labels.Length) % labels.Length), Reset = () => cd.SetDropdown(id, fd.value.index) };
            }
            return null;
        }

        static float lastChange; static int held;
        static int Step()
        {
            float now = Time.unscaledTime;
            held = now - lastChange < 0.2f ? held + 1 : 0;
            lastChange = now;
            return held > 18 ? 10 : held > 6 ? 5 : 1;
        }

        // ---------- input: right goes to the settings, B comes back ----------
        bool InSettings(GameObject f) { return settings.DefOf(f) != null; }
        void ToList() { int i = shown.IndexOf(sel); if (i >= 0) rows.Focus(i); }

        public override bool OnDirection(Vector2 d)
        {
            var f = MenuNav.CurrentFocus;
            if (InSettings(f)) return settings.Direction(f, d);
            if (d.x <= 0.5f || rows.IndexOf(f) < 0) return false;
            int i = settings.Defs.FindIndex(x => !x.Header); if (i >= 0) settings.Rows.Focus(i);
            return true;
        }
        public override bool OnPrimary() { Close(); return true; }
        public override bool OnBack() { if (!InSettings(MenuNav.CurrentFocus)) return base.OnBack(); ToList(); return true; }
        public override void OnHidden() { var d = onDone; onDone = null; if (d != null) d(); }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (!pad.Pressed(Btn.X)) return false;
            var d = settings.DefOf(focus);
            if (d != null) { if (d.Reset == null) return false; d.Reset(); settings.Refresh(); Toast.Show(d.Label + " reset"); return true; }
            if (searchBox.activeSelf) searchField.Open();
            return true;
        }

        public override void Tick()
        {
            if (refocus && Kit.Top == this) { refocus = false; ToList(); }
            int i = rows.IndexOf(MenuNav.CurrentFocus);
            if (i >= 0 && i < shown.Count) Pick(shown[i]);
            if (sel != null) Under();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            int i = rows.IndexOf(focus); var d = settings.DefOf(focus);
            if (d != null) { settings.AddPrompts(p, d); if (d.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset")); }
            else if (i >= 0)
            {
                p.Add(new KeyValuePair<string, string>("A", Active.Contains(shown[i]) ? "Turn off" : "Turn on"));
                if (settings.Defs.Count > 0) p.Add(new KeyValuePair<string, string>("DRight", "Its settings"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (d == null && searchBox.activeSelf) p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("B", d != null ? "Mutators" : "Back"));
        }
    }
}
