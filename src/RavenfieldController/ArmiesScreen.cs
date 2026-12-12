// ARMIES & MUTATORS tab of the Instant Action hub. Left: the game configuration preset (.rgc: teams +
// mutators) and both teams; their weapon/vehicle editing stays on the game's own team screen. Right:
// every mutator as one row (A toggles, View or X configures). Changes apply to the game's global game
// info straight away, exactly like the stock screen.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Ravenfield.Configuration;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class ArmiesScreen : KitScreen
    {
        public static readonly ArmiesScreen Instance = new ArmiesScreen();

        GameObject presetCard;
        Text presetName, presetSub, mutCount, detailName, detailText;
        readonly GameObject[] teamCards = new GameObject[2];
        readonly Text[] teamName = new Text[2], teamSub = new Text[2];
        readonly Image[] teamSwatch = new Image[2];
        KitList rows;
        List<MutatorEntryData> mutators = new List<MutatorEntryData>();   // the ones shown (search / filters applied)
        List<MutatorEntryData> allMutators = new List<MutatorEntryData>();
        Text searchLabel, filterLabel;
        string search = "";
        bool refocus;
        static ConfigEntry<string> savedFilter;
        static MutFilter filter;
        static MutFilter Filter { get { if (filter == null) filter = MutFilter.Read(savedFilter != null ? savedFilter.Value : ""); return filter; } }
        public static void Bind(ConfigFile c) { savedFilter = c.Bind("Game", "MutatorFilters", "", "Mutator sort and filters on the ARMIES tab (Y)."); }
        public static bool OpenPresetsOnShow;   // Content > Saved configs: open the preset screen over this tab
        MutatorEntryData shown;

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            var leftCol = Kit.Child("Left", Body);
            Kit.Fill(leftCol, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(620, 0));
            Kit.Label(leftCol.transform, "GAME CONFIGURATION", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            presetCard = Kit.Child("RF Preset Card", leftCol.transform);
            Kit.Fill(presetCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -150), new Vector2(0, -40));
            Kit.MakeCard(presetCard, Theme.Interactive).onClick.AddListener(PickPreset);
            presetName = Kit.Label(presetCard.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(24, 0), new Vector2(-24, -6));
            presetSub = Kit.Label(presetCard.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(24, 6), new Vector2(-24, -4));

            Kit.Label(leftCol.transform, "TEAMS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -200), new Vector2(0, -170));
            for (int t = 0; t < 2; t++)
            {
                int team = t;
                var c = Kit.Child("RF Team " + t, leftCol.transform);
                float top = -210 - t * 140;
                Kit.Fill(c, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - 124), new Vector2(0, top));
                Kit.MakeCard(c, Theme.Interactive).onClick.AddListener(() => EditTeam(team));
                var sw = Kit.Child("Swatch", c.transform);
                Kit.Fill(sw, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 12), new Vector2(8, -12));
                teamSwatch[t] = Kit.Img(sw, Theme.TextPrimary, true);
                teamName[t] = Kit.Label(c.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(28, 0), new Vector2(-24, -6));
                teamSub[t] = Kit.Label(c.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(28, 6), new Vector2(-24, -4));
                teamCards[t] = c;
            }
            var note = Kit.Label(leftCol.transform, "A on a team edits its name, color, skin, weapons and vehicles.\nA on the preset card lists, applies, renames and saves presets.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -590), new Vector2(0, -510));
            note.lineSpacing = 1.3f;
            detailName = Kit.Label(leftCol.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 180), new Vector2(0, 220));
            detailText = Kit.Label(leftCol.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 0), new Vector2(0, 176));
            detailText.lineSpacing = 1.3f;

            var rightCol = Kit.Child("Mutators", Body);
            Kit.Fill(rightCol, new Vector2(0, 0), new Vector2(1, 1), new Vector2(660, 0), Vector2.zero);
            // v0.63.2 (board Find 2): X search and Y sort & filter, as in the map browsers.
            var bar = Kit.Child("Toolbar", rightCol.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero);
            var bhl = bar.AddComponent<HorizontalLayoutGroup>(); bhl.spacing = Tokens.Space.S; bhl.childControlWidth = true; bhl.childControlHeight = true; bhl.childForceExpandWidth = false; bhl.childForceExpandHeight = true; bhl.childAlignment = TextAnchor.MiddleLeft;
            searchLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Mutator Search", "X", 340, OpenSearch);
            filterLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Mutator Filters", "Y", 440, OpenFilters);
            mutCount = Kit.Label(rightCol.transform, "MUTATORS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -88), new Vector2(0, -56));
            mutCount.supportRichText = true;
            rows = new KitList(rightCol.transform, "Rows", 6, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -96));

            Kit.Button(ActionRow, "SAVE AS PRESET", Kit.Style.Secondary, SavePreset, 260);
            // UX-03b: Done returns to the workspace this was opened from; Armies & Mutators never launches.
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => OnPrimary(), 220, IconId.Check, true);
        }

        public override void OnShown()
        {
            SubText.text = "Who fights, with what, and the rules that change the game.";
            MatchScreen.BuildHubTabs(TabRow, this);
            allMutators = (ModManager.instance != null && ModManager.instance.loadedMutators != null ? ModManager.instance.loadedMutators : new List<MutatorEntryData>())
                .Where(m => m != null && m.isVisible).OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => m.name).ToList();
            search = "";   // the search starts empty each time; sort and filters are kept
            ApplyFind();
            RefreshLeft();
            MenuNav.RequestFocus(presetCard);
            if (OpenPresetsOnShow) { OpenPresetsOnShow = false; PickPreset(); }
        }

        // ---------- mutator search and filters (v0.63.2) ----------
        void ApplyFind()
        {
            var act = Active;
            var facts = allMutators.Select((m, i) => new KeyValuePair<MutRow, MutatorEntryData>(new MutRow
            {
                Name = m.name ?? "", Desc = m.description ?? "", Official = m.IsOfficial(), Mod = m.IsOfficial() ? "" : (m.GetModTitle() ?? ""),
                On = act.Contains(m), HasSettings = m.configuration != null && m.configuration.HasAnyFields(), Order = i,
            }, m)).ToList();
            var map = facts.ToDictionary(kv => kv.Key, kv => kv.Value);
            mutators = MutFind.Apply(map.Keys, search, Filter).Select(r => map[r]).ToList();
            rows.SetCount(mutators.Count);
            UpdateFindLabels();
            if (Kit.Top != this) refocus = true;
        }

        void UpdateFindLabels()
        {
            searchLabel.text = search.Length == 0 ? MapGrid.Dim("Search mutators") : "Search: " + search;
            int n = Filter.Count;
            filterLabel.text = MapGrid.Dim("Sort") + "  <b>" + MutFind.SortName(Filter.Sort) + "</b>  " + MapGrid.Dim("·  Filters") + (n > 0 ? "  <b>" + n + "</b>" : "");
            string active = MutFind.ActiveLine(search, Filter);
            mutCount.text = MutFind.CountLine(mutators.Count, allMutators.Count, Active.Count, active.Length > 0 ? Theme.Rich(Tokens.Colors.TextPrimary) + active + "</color>" : "");
            if (mutators.Count == 0 && allMutators.Count > 0) mutCount.text += "  ·  nothing matches: X search, Y filters";
        }

        void OpenSearch() { RenameBox.Show("Search mutators", search, s => { search = (s ?? "").Trim(); ApplyFind(); }, 30, s => { search = s ?? ""; ApplyFind(); }); }

        static SettingDef Header(string t) => new SettingDef { Label = t, Header = true };

        void OpenFilters()
        {
            FilterPanel.Show(FilterDefs, () => { if (savedFilter != null) savedFilter.Value = Filter.Write(); ApplyFind(); },
                () => { search = ""; filter = new MutFilter(); if (savedFilter != null) savedFilter.Value = ""; Toast.Show("Search and filters cleared"); ApplyFind(); },
                () => mutators.Count == allMutators.Count ? allMutators.Count + " mutators" : mutators.Count + " of " + allMutators.Count + " mutators");
        }

        List<SettingDef> FilterDefs()
        {
            var f = Filter;
            var sorts = (MutSort[])Enum.GetValues(typeof(MutSort));
            var sources = FindText.WithMods(allMutators.Where(m => !m.IsOfficial()).Select(m => m.GetModTitle()));
            return new List<SettingDef>
            {
                Header("SORT"),
                new SettingDef { Label = "Sort by", Value = () => MutFind.SortName(f.Sort), Change = x => { int i = Array.IndexOf(sorts, f.Sort); f.Sort = sorts[((i + x) % sorts.Length + sorts.Length) % sorts.Length]; }, Reset = () => f.Sort = MutSort.Default, IsOverridden = () => f.Sort != MutSort.Default },
                Header("FILTERS"),
                new SettingDef { Label = "Source", Value = () => MutFind.SourceName(f.Source), Change = x => f.Source = FindText.Step(sources, f.Source, x), Reset = () => f.Source = "", IsOverridden = () => f.Source != "" },
                new SettingDef { Label = "State", Value = () => MutFind.StateName(f.State), Change = x => f.State = FindText.Step(MutFind.States, f.State, x), Reset = () => f.State = "", IsOverridden = () => f.State != "" },
                new SettingDef { Label = "Settings", Value = () => MutFind.SettingsName(f.Settings), Change = x => f.Settings = FindText.Step(MutFind.SettingsChoices, f.Settings, x), Reset = () => f.Settings = "", IsOverridden = () => f.Settings != "" },
            };
        }

        static HashSet<MutatorEntryData> Active => GameManager.instance.gameInfo.activeMutators;

        void RefreshLeft()
        {
            var label = MatchScreen.PresetLabel();
            presetName.text = string.IsNullOrEmpty(label) || label == "DEFAULT" ? "Vanilla" : label;
            presetSub.text = label != null && label.Contains("MODIFIED") ? "Changed since loading  ·  A to pick another" : "A for presets: apply, rename, save";
            for (int t = 0; t < 2; t++)
            {
                var info = GameManager.instance.gameInfo.team[t];
                teamName[t].text = GameManager.instance.GetTeamName(t).ToUpperInvariant();
                teamSwatch[t].color = info.teamColor;
                int w = 0, v = 0;
                try { w = info.availableWeapons.All().Count(); v = info.AllVehicles().Count() + info.AllTurrets().Count(); } catch { }
                string loaded = ""; bool dirty = false;
                try { loaded = TeamConfigPanel.loadedConfigs[t]; dirty = InstantActionConfigMenu.isTeamDirty[t]; } catch { }
                teamSub[t].text = TeamFiles.CardLine(loaded, dirty, w, v);   // v0.64.3: the team file it came from
            }
            UpdateFindLabels();
        }

        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Mutator", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 76;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(22, 0), new Vector2(-170, -6)).name = "Name";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(22, 6), new Vector2(-170, -2)).name = "Sub";
            var pill = Kit.Child("Pill", go.transform);
            Kit.Fill(pill, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-140, -20), new Vector2(-22, 20));
            Kit.Img(pill, Theme.Thumbnail, true);
            Kit.Label(pill.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).name = "State";
            b.onClick.AddListener(() => { int i = rows.IndexOf(go); if (i >= 0) Toggle(mutators[i]); });
            go.AddComponent<KitRightClick>().action = () => { int i = rows.IndexOf(go); if (i >= 0) Configure(mutators[i]); };
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var m = mutators[i];
            bool on = Active.Contains(m);
            go.transform.Find("Name").GetComponent<Text>().text = m.name;
            bool cfg = m.configuration != null && m.configuration.HasAnyFields();
            go.transform.Find("Sub").GetComponent<Text>().text = (m.IsOfficial() ? "Official" : m.GetModTitle()) + (cfg ? "  ·  has settings" : "");
            // ON: written state in Success on the selected card (no green fill); OFF: neutral pill.
            go.transform.Find("Pill").GetComponent<Image>().color = on ? Theme.Clear : Theme.Thumbnail;
            var st = go.transform.Find("Pill/State").GetComponent<Text>();
            st.text = on ? "ON" : "OFF"; st.color = on ? Theme.Success : Theme.TextSecondary;
            // Active mutator = selected; the check sits left of the ON/OFF pill.
            Selection.Mark(go, on, Theme.Interactive, new Vector2(1, 0.5f), new Vector2(-152, 0));
        }

        void Toggle(MutatorEntryData m)
        {
            if (Active.Contains(m)) Active.Remove(m); else Active.Add(m);
            rows.Refresh(); RefreshLeft();   // the row stays even if an On/Off filter no longer matches it (it would jump away)
        }

        void Configure(MutatorEntryData m)
        {
            if (m.configuration == null || !m.configuration.HasAnyFields()) { Toast.Show(m.name + " has no settings"); return; }
            if (!Active.Contains(m)) Toggle(m);
            MutatorSettings.Show(m, () => rows.Refresh());
        }

        // v0.63.2 (board Find 1): the preset screen instead of a pop-up list.
        void PickPreset()
        {
            ConfigPresets.Show(() => { ApplyFind(); RefreshLeft(); MenuNav.RequestFocus(presetCard); });
        }

        void SavePreset() => SaveCurrent();

        // Saving uses the game's own save page; the hub comes back on this tab afterwards.
        internal static void SaveCurrent()
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            MatchScreen.ReopenTab = Instance;
            Kit.CloseAll();
            ia.SaveGameConfig();
        }

        void EditTeam(int team)
        {
            TeamEditor.Show(team, () => { RefreshLeft(); rows.Refresh(); });
        }

        public override bool OnTab(int dir) { MatchScreen.HubTab(this, dir); return true; }
        public override bool OnPrimary() { MatchScreen.DoneFromArmies(this); return true; }
        public override bool OnBack() { MatchScreen.BackFromHub(this); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            // v0.63.2: X search and Y sort & filter; mutator settings are View only.
            if (pad.Pressed(Btn.X)) { OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { OpenFilters(); return true; }
            int i = rows.IndexOf(focus);
            if (i >= 0 && pad.Pressed(Btn.Back)) Configure(mutators[i]);
            else if (pad.Pressed(Btn.Back)) PickPreset();
            return false;
        }

        public override void Tick()
        {
            if (refocus && Kit.Top == this) { refocus = false; MenuNav.RequestFocus(rows.Count > 0 ? rows.Row(0) : presetCard); }
            int i = rows.IndexOf(MenuNav.CurrentFocus);
            var m = i >= 0 ? mutators[i] : null;
            if (m == shown) return;
            shown = m;
            detailName.text = m != null ? m.name.ToUpperInvariant() : "";
            detailText.text = m != null ? (string.IsNullOrEmpty(m.description) ? "No description." : m.description) : "";
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            int i = rows.IndexOf(focus);
            if (i >= 0)
            {
                p.Add(new KeyValuePair<string, string>("A", Active.Contains(mutators[i]) ? "Turn off" : "Turn on"));
                if (mutators[i].configuration != null && mutators[i].configuration.HasAnyFields()) p.Add(new KeyValuePair<string, string>("View", "Settings"));
            }
            else if (focus == presetCard) { p.Add(new KeyValuePair<string, string>("A", "Pick preset")); p.Add(new KeyValuePair<string, string>("View", "Presets")); }
            else if (focus == teamCards[0] || focus == teamCards[1]) p.Add(new KeyValuePair<string, string>("A", "Edit team"));
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("Y", "Sort & filter"));
            p.Add(new KeyValuePair<string, string>("Start", "Done"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }

    // One mutator's settings, edited live in the game's mutator configuration.
    internal class MutatorSettings : KitScreen
    {
        public static readonly MutatorSettings Instance = new MutatorSettings();
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        SettingsPanel panel;
        Action onDone;

        protected override void Build()
        {
            var col = Kit.Child("Settings", Body);
            Kit.Fill(col, new Vector2(0.18f, 0), new Vector2(0.82f, 1), Vector2.zero, Vector2.zero);
            panel = new SettingsPanel(col.transform);
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => Close(), 220);
        }

        public static void Show(MutatorEntryData m, Action done)
        {
            var s = Instance;
            s.onDone = done;
            s.Open();
            s.TitleText.text = m.name.ToUpperInvariant();
            s.SubText.text = "Mutator settings  ·  saved with presets";
            var cd = ModManager.GetMutatorConfiguration(m);
            var defs = new List<SettingDef>();
            foreach (var f in m.configuration.GetAllFields().OrderBy(f => f.orderPriority))
            {
                if (f == null) continue;
                if (f is MutatorConfigurationLabel) { if (!string.IsNullOrEmpty(f.displayName)) defs.Add(new SettingDef { Label = f.displayName.ToUpperInvariant(), Header = true }); continue; }
                var d = Def(cd, f);
                if (d != null) defs.Add(d);
            }
            s.panel.Set(defs);
            s.panel.Rows.Focus(0);
        }

        static SettingDef Def(ConfigurationData cd, SortableConfigurationField f)
        {
            string id = f.id, label = string.IsNullOrEmpty(f.displayName) ? f.id : f.displayName;
            if (f is IntegerConfigurationField fi)
                return new SettingDef { Label = label, Value = () => cd.integers.Get(id).ToString(), Change = x => cd.SetInt(id, cd.integers.Get(id) + x * Step()), Reset = () => cd.SetInt(id, fi.value) };
            if (f is FloatConfigurationField ff)
            {
                float step = Mathf.Abs(ff.value) >= 10f ? 1f : 0.1f;
                return new SettingDef { Label = label, Value = () => cd.floats.Get(id).ToString("0.##", Inv), Change = x => cd.SetFloat(id, cd.floats.Get(id) + x * step * Step()), Reset = () => cd.SetFloat(id, ff.value) };
            }
            if (f is RangeConfigurationField fr && fr.value != null)
            {
                var data = fr.value;
                float step = data.wholeNumbers ? 1f : Mathf.Max(0.01f, (data.max - data.min) / 20f);
                return new SettingDef { Label = label, Value = () => data.wholeNumbers ? Mathf.RoundToInt(cd.ranges.Get(id)).ToString() : cd.ranges.Get(id).ToString("0.##", Inv), Change = x => cd.SetRange(id, Mathf.Clamp(cd.ranges.Get(id) + x * step, data.min, data.max)), Reset = () => cd.SetRange(id, data.value) };
            }
            if (f is BoolConfigurationField fb)
                return new SettingDef { Label = label, Value = () => cd.bools.Get(id) ? "On" : "Off", Change = x => cd.SetBool(id, !cd.bools.Get(id)), Reset = () => cd.SetBool(id, fb.value) };
            if (f is DropdownConfigurationField fd && fd.value != null && fd.value.labels != null && fd.value.labels.Length > 0)
            {
                var labels = fd.value.labels;
                return new SettingDef { Label = label, Value = () => labels[Mathf.Clamp(cd.dropdowns.Get(id), 0, labels.Length - 1)], Change = x => cd.SetDropdown(id, ((cd.dropdowns.Get(id) + x) % labels.Length + labels.Length) % labels.Length), Reset = () => cd.SetDropdown(id, fd.value.index) };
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

        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);
        public override bool OnPrimary() { Close(); return true; }
        public override void OnHidden() { onDone?.Invoke(); }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) panel.Reset(focus);
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = panel.DefOf(focus);
            SettingsPanel.AddPrompt(p, def);
            if (def != null && def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset"));
            p.Add(new KeyValuePair<string, string>("B", "Done"));
        }
    }
}
