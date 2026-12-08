// ARMIES & MUTATORS tab of the Instant Action hub. Left: the game configuration preset (.rgc: teams +
// mutators) and both teams; their weapon/vehicle editing stays on the game's own team screen. Right:
// every mutator as one row (A toggles, View or X configures). Changes apply to the game's global game
// info straight away, exactly like the stock screen.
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
    internal class ArmiesScreen : KitScreen
    {
        public static readonly ArmiesScreen Instance = new ArmiesScreen();

        GameObject presetCard;
        Text presetName, presetSub, mutCount, detailName, detailText;
        readonly GameObject[] teamCards = new GameObject[2];
        readonly Text[] teamName = new Text[2], teamSub = new Text[2];
        readonly Image[] teamSwatch = new Image[2];
        KitList rows;
        List<MutatorEntryData> mutators = new List<MutatorEntryData>();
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
            var note = Kit.Label(leftCol.transform, "A on a team edits its name, color, skin, weapons and vehicles.\nSave a whole setup as a preset with View.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -590), new Vector2(0, -510));
            note.lineSpacing = 1.3f;
            detailName = Kit.Label(leftCol.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 180), new Vector2(0, 220));
            detailText = Kit.Label(leftCol.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 0), new Vector2(0, 176));
            detailText.lineSpacing = 1.3f;

            var rightCol = Kit.Child("Mutators", Body);
            Kit.Fill(rightCol, new Vector2(0, 0), new Vector2(1, 1), new Vector2(660, 0), Vector2.zero);
            mutCount = Kit.Label(rightCol.transform, "MUTATORS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            rows = new KitList(rightCol.transform, "Rows", 6, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));

            Kit.Button(ActionRow, "SAVE AS PRESET", Kit.Style.Secondary, SavePreset, 260);
            Kit.Button(ActionRow, "START MATCH", Kit.Style.Primary, () => OnPrimary(), 280);
        }

        public override void OnShown()
        {
            SubText.text = "Who fights, with what, and the rules that change the game.";
            MatchScreen.BuildHubTabs(TabRow, this);
            mutators = (ModManager.instance != null && ModManager.instance.loadedMutators != null ? ModManager.instance.loadedMutators : new List<MutatorEntryData>())
                .Where(m => m != null && m.isVisible).OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => m.name).ToList();
            rows.SetCount(mutators.Count);
            RefreshLeft();
            MenuNav.RequestFocus(presetCard);
        }

        static HashSet<MutatorEntryData> Active => GameManager.instance.gameInfo.activeMutators;

        void RefreshLeft()
        {
            var label = MatchScreen.PresetLabel();
            presetName.text = string.IsNullOrEmpty(label) || label == "DEFAULT" ? "Vanilla" : label;
            presetSub.text = label != null && label.Contains("MODIFIED") ? "Changed since loading  ·  A to pick another" : "A to pick a preset  ·  View to save one";
            for (int t = 0; t < 2; t++)
            {
                var info = GameManager.instance.gameInfo.team[t];
                teamName[t].text = GameManager.instance.GetTeamName(t).ToUpperInvariant();
                teamSwatch[t].color = info.teamColor;
                int w = 0, v = 0;
                try { w = info.availableWeapons.All().Count(); v = info.AllVehicles().Count() + info.AllTurrets().Count(); } catch { }
                teamSub[t].text = w + " weapons  ·  " + v + " vehicles and turrets  ·  A to edit";
            }
            int n = Active.Count;
            mutCount.text = "MUTATORS  ·  " + (n == 0 ? "none on" : n + " on");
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
            rows.Refresh(); RefreshLeft();
        }

        void Configure(MutatorEntryData m)
        {
            if (m.configuration == null || !m.configuration.HasAnyFields()) { Toast.Show(m.name + " has no settings"); return; }
            if (!Active.Contains(m)) Toggle(m);
            MutatorSettings.Show(m, () => rows.Refresh());
        }

        void PickPreset()
        {
            var items = MatchScreen.PresetNames().Where(n => n != "DEFAULT (MODIFIED)")
                .Select(n => new KeyValuePair<string, Action>(n == "DEFAULT" ? "Vanilla (official teams, no mutators)" : n, () => { MatchScreen.ApplyPreset(n, true); RefreshLeft(); rows.Refresh(); MenuNav.RequestFocus(presetCard); })).ToList();
            items.Add(new KeyValuePair<string, Action>("Save the current setup as a preset", SavePreset));
            ActionMenu.Show("Game configuration preset", items);
        }

        // Saving uses the game's own save page; the hub comes back on this tab afterwards.
        void SavePreset()
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            MatchScreen.ReopenTab = this;
            Kit.CloseAll();
            ia.SaveGameConfig();
        }

        void EditTeam(int team)
        {
            TeamEditor.Show(team, () => { RefreshLeft(); rows.Refresh(); });
        }

        public override bool OnTab(int dir) { MatchScreen.HubTab(this, dir); return true; }
        public override bool OnPrimary() { MatchScreen.EnsureLoaded(); MatchScreen.StartMatch(); return true; }
        public override bool OnBack() { MatchScreen.LeaveHub(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            int i = rows.IndexOf(focus);
            if (i >= 0 && (pad.Pressed(Btn.X) || pad.Pressed(Btn.Back))) Configure(mutators[i]);
            else if (pad.Pressed(Btn.Back)) PickPreset();
            return false;
        }

        public override void Tick()
        {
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
                if (mutators[i].configuration != null && mutators[i].configuration.HasAnyFields()) p.Add(new KeyValuePair<string, string>("X", "Settings"));
            }
            else if (focus == presetCard) { p.Add(new KeyValuePair<string, string>("A", "Pick preset")); p.Add(new KeyValuePair<string, string>("View", "Presets")); }
            else if (focus == teamCards[0] || focus == teamCards[1]) p.Add(new KeyValuePair<string, string>("A", "Edit team"));
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("Start", "Start match"));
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
            if (def != null && def.Change != null) p.Add(new KeyValuePair<string, string>("DLR", "Change"));
            if (def != null && def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset"));
            p.Add(new KeyValuePair<string, string>("B", "Done"));
        }
    }
}
