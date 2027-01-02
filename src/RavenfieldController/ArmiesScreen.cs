// UX-03d ARMIES & MUTATORS workspace (package visual 07, spec 6): the game configuration preset (load / save), two
// army cards (portrait, team color, real equipment summary; the whole card opens the existing team editor) and a
// Mutators route with the real enabled count. Done returns to the workspace it came from and never launches.
// The mutators themselves are managed on MutatorsScreen (visual 08). Every change applies to the game's global game
// info straight away, exactly like the stock screen (no new persistence).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        Text presetName;
        readonly GameObject[] teamCards = new GameObject[2];
        readonly Text[] teamName = new Text[2], teamHeading = new Text[2];
        readonly Image[] teamRule = new Image[2];
        readonly KitFacts[] teamFacts = new KitFacts[2];
        GameObject mutatorCard; Text mutatorLine;
        Button loadBtn, saveBtn;
        static ConfigEntry<string> savedFilter;
        internal static ConfigEntry<string> SavedFilter => savedFilter;
        public static void Bind(ConfigFile c) { savedFilter = c.Bind("Game", "MutatorFilters", "", "Mutator sort and filters on the ARMIES tab (Y)."); }
        public static bool OpenPresetsOnShow;   // Content > Saved configs: open the preset screen over this tab
        internal static readonly string[] Portraits = { "portraits.squad_blue.jpg", "portraits.squad_red.jpg" };   // Nick's art (ASSET_CREDITS)

        // Layout at the 1920x1080 reference body (~770 high); no tokens exist for these blocks.
        const float BarH = 96f, PortraitMax = 300f, Pad = 24f;

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            float gap = Tokens.Metrics.ColumnGap;

            // ---------- game configuration preset ----------
            var bar = Kit.Child("Game configuration", Body);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -BarH), Vector2.zero);
            KitHousing.Round(bar);
            Kit.Label(bar.transform, "GAME CONFIGURATION", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.6f, 1), new Vector2(Pad, 2), new Vector2(0, -10));
            presetName = Kit.Label(bar.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(0.6f, 0.5f), new Vector2(Pad, 6), new Vector2(0, -2));
            KitFitLabel.Attach(presetName);
            var bb = Kit.Child("Preset actions", bar.transform);
            Kit.Fill(bb, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-560, 16), new Vector2(-16, -16));
            var bh = bb.AddComponent<HorizontalLayoutGroup>(); bh.spacing = Tokens.Space.M; bh.childAlignment = TextAnchor.MiddleRight;
            bh.childControlWidth = bh.childControlHeight = true; bh.childForceExpandWidth = bh.childForceExpandHeight = true;
            loadBtn = Kit.Button(bb.transform, "LOAD PRESET", Kit.Style.Secondary, PickPreset, 0f, IconId.Folder, true);
            saveBtn = Kit.Button(bb.transform, "SAVE PRESET", Kit.Style.Secondary, () => SaveCurrent(Refresh), 0f, IconId.Save, true);

            // ---------- two army cards ----------
            for (int t = 0; t < 2; t++)
            {
                int team = t;
                var c = Kit.Child("RF Army " + t, Body);
                Kit.Fill(c, new Vector2(t * 0.5f, 0), new Vector2(t * 0.5f + 0.5f, 1), new Vector2(t == 0 ? 0 : gap / 2, BarH + 40 + gap), new Vector2(t == 0 ? -gap / 2 : 0, -BarH - gap));
                Kit.MakeCard(c, Theme.Surface).onClick.AddListener(() => EditTeam(team));
                Kit.Round(c.GetComponent<Image>(), Kit.Radius.Panel);
                KitHousing.Card(c);
                teamName[t] = Kit.Label(c.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 44), new Vector2(-Pad, -Pad));
                var rule = Kit.Child("Team rule", c.transform);
                Kit.Fill(rule, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 54), new Vector2(-Pad, -Pad - 51));
                teamRule[t] = Kit.Img(rule, Theme.TextPrimary, false); teamRule[t].raycastTarget = false;
                // Portrait: square, top left under the rule, at most PortraitMax.
                var pw = Kit.Child("Portrait", c.transform);
                Kit.Fill(pw, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Pad, -Pad - 70 - PortraitMax), new Vector2(Pad + PortraitMax, -Pad - 70));
                var pic = Kit.Picture(pw.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
                Kit.Round(pic.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
                Kit.SetPicture(pic, Kit.Sprite(Glyphs.Resource(Portraits[t])));
                float x = Pad + PortraitMax + Pad;
                teamHeading[t] = Kit.Label(c.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, -Pad - 70 - 40), new Vector2(-Pad, -Pad - 70));
                KitFitLabel.Attach(teamHeading[t]);
                var fw = Kit.Child("Facts", c.transform);
                Kit.Fill(fw, new Vector2(0, 0), new Vector2(1, 1), new Vector2(x, Pad + 64), new Vector2(-Pad, -Pad - 70 - 52));
                teamFacts[t] = KitControls.FactRows(fw.transform);
                var fr = teamFacts[t].Root;
                fr.anchorMin = new Vector2(0, 1); fr.anchorMax = new Vector2(1, 1); fr.pivot = new Vector2(0.5f, 1); fr.anchoredPosition = Vector2.zero;
                fr.sizeDelta = new Vector2(0, fr.sizeDelta.y);   // Kit.Child starts 100 wide (the 0.79.0 clipping bug)
                fr.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                fw.AddComponent<RectMask2D>();
                ActionStrip(c.transform, ArmyCard.Action, new Vector2(x, Pad), new Vector2(-Pad, Pad + 52));
                teamCards[t] = c;
            }

            // ---------- mutators route ----------
            mutatorCard = Kit.Child("RF Mutators", Body);
            Kit.Fill(mutatorCard, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 40), new Vector2(0, 40 + BarH));
            Kit.MakeCard(mutatorCard, Theme.Surface).onClick.AddListener(OpenMutators);
            Kit.Round(mutatorCard.GetComponent<Image>(), Kit.Radius.Panel);
            KitHousing.Card(mutatorCard);
            Icons.Place(mutatorCard.transform, IconId.Puzzle, new Vector2(0, 0.5f), new Vector2(Pad, 0), Tokens.Metrics.IconSize, Theme.TextSecondary);
            float mx = Pad + Tokens.Metrics.IconSize + Tokens.Space.L;
            Kit.Label(mutatorCard.transform, "Mutators", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.7f, 1), new Vector2(mx, 2), new Vector2(0, -10));
            mutatorLine = Kit.Label(mutatorCard.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(0.7f, 0.5f), new Vector2(mx, 6), new Vector2(0, -2));
            ActionStrip(mutatorCard.transform, "Manage mutators", new Vector2(-380, 20), new Vector2(-20, -20), new Vector2(1, 0), new Vector2(1, 1));

            // Scope: what these settings apply to (spec 6: explicit current configuration scope).
            var sw = Kit.Child("Scope", Body);
            Kit.Fill(sw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, -6), new Vector2(0, 24));
            Kit.Fill(KitControls.Status(sw.transform, StatusKind.Info, "Shared by the standalone match and every rotation match. Changes apply straight away."), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // UX-03b: Done returns to the workspace this was opened from; Armies & Mutators never launches.
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => OnPrimary(), 220, IconId.Check, true);
        }

        // The card's action, drawn as a control strip inside the one focusable card (spec 6: no nested focus).
        static void ActionStrip(Transform card, string label, Vector2 offMin, Vector2 offMax, Vector2? aMin = null, Vector2? aMax = null)
        {
            var s = Kit.Child("Action", card);
            Kit.Fill(s, aMin ?? new Vector2(0, 0), aMax ?? new Vector2(1, 0), offMin, offMax);
            var img = Kit.Img(s, Theme.Interactive, false); img.raycastTarget = false;
            Kit.Round(img, Kit.Radius.Control);
            var h = s.AddComponent<HorizontalLayoutGroup>(); h.childAlignment = TextAnchor.MiddleCenter; h.spacing = Tokens.Space.S;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            var t = Kit.Txt(Kit.Child("Text", s.transform), label.ToUpperInvariant(), TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter);
            t.raycastTarget = false;
            t.gameObject.AddComponent<LayoutElement>().preferredWidth = t.preferredWidth;
            var ic = Icons.Make(s.transform, IconId.ChevronRight, 22f, Theme.TextPrimary);
            if (ic != null) { var ii = ic.GetComponent<Image>(); if (ii != null) ii.raycastTarget = false; }
        }

        public override void OnShown()
        {
            SubText.text = "Configure the opposing forces and the rules every match uses.";
            MatchScreen.BuildHubTabs(TabRow, this);
            Refresh();
            // Back from the game's save page: focus returns to SAVE PRESET (UX-03e), otherwise the first army.
            MenuNav.RequestFocus(teamCards[0]);
            if (OpenPresetsOnShow) { OpenPresetsOnShow = false; PickPreset(); }
        }

        internal static HashSet<MutatorEntryData> Active => GameManager.instance.gameInfo.activeMutators;
        internal static List<MutatorEntryData> AllMutators()
        {
            return (ModManager.instance != null && ModManager.instance.loadedMutators != null ? ModManager.instance.loadedMutators : new List<MutatorEntryData>())
                .Where(m => m != null && m.isVisible).OrderBy(m => m.IsOfficial() ? 0 : 1).ThenBy(m => m.name).ToList();
        }

        void Refresh()
        {
            KitFitLabel.SetText(presetName, ArmyCard.PresetName(MatchScreen.PresetLabel()));
            for (int t = 0; t < 2; t++)
            {
                var info = GameManager.instance.gameInfo.team[t];
                teamName[t].text = GameManager.instance.GetTeamName(t).ToUpperInvariant();
                teamName[t].color = Screens.TeamColorOf(t);   // token colors for vanilla teams (the raw game blue is unreadable on Surface)
                teamRule[t].color = Screens.TeamColorOf(t);
                var a = TeamEditor.FactsOf(t);
                KitFitLabel.SetText(teamHeading[t], ArmyCard.Heading(a));
                teamFacts[t].Set(ArmyCard.Rows(a));
            }
            int on = 0, total = 0;
            try { var all = AllMutators(); total = all.Count; on = all.Count(m => Active.Contains(m)); } catch { }
            mutatorLine.text = ArmyCard.MutatorLine(on, total);
        }

        // v0.63.2: the preset screen instead of a pop-up list.
        void PickPreset()
        {
            ConfigPresets.Show(() => { Refresh(); MenuNav.RequestFocus(loadBtn.gameObject); });
        }

        // Our own name box instead of the game's save page (menu rebuild step 1). The file is the game's: the same
        // folder and format, with both armies inside it, so a later change to a team file leaves the preset alone.
        internal static void SaveCurrent(Action saved)
        {
            if (InstantActionConfigMenu.instance == null) return;
            string label = MatchScreen.PresetLabel();
            string name = string.IsNullOrEmpty(label) || label.StartsWith("DEFAULT") ? "My setup" : label;
            RenameBox.Show("Save this setup as", name, s =>
            {
                string n = PresetFind.CleanName(s);
                if (n.Length == 0) { Toast.Show("Use letters or numbers for the name"); return; }
                string path = Path.Combine(SaveConfigurationPage.GetFolderPath(), n + ".rgc");
                if (!File.Exists(path)) { Write(n, path, saved); return; }
                ActionMenu.Show("Replace " + n + "?", "There is already a preset with this name. Its old armies and mutators are lost.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>("Replace", () => Write(n, path, saved)),
                });
            });
        }

        static void Write(string name, string path, Action saved)
        {
            try
            {
                var info = GameManager.instance.gameInfo;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var g = new SerializedGameInfo(info, null) { team0UnlinkedInfo = new SerializedTeamInfo(info.team[0]), team1UnlinkedInfo = new SerializedTeamInfo(info.team[1]) };
                g.WriteToFile(path);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Save preset: " + e); Toast.Show("Couldn't save " + name); return; }
            try
            {
                var ia = InstantActionConfigMenu.instance;
                for (int i = 0; i < InstantActionConfigMenu.gameConfigConnectedTeams.Length; i++) InstantActionConfigMenu.gameConfigConnectedTeams[i] = "";
                ia.SetupGameConfigurationPaths();
                ia.SelectGameConfiguration(name);
                InstantActionConfigMenu.gameConfigDirty = false;
                MatchScreen.Current.Preset = name;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Preset list after saving: " + e.Message); }
            Toast.Show("Saved as " + name);
            saved?.Invoke();
        }

        void EditTeam(int team)
        {
            TeamEditor.Show(team, () => { Refresh(); MenuNav.RequestFocus(teamCards[team]); });
        }

        void OpenMutators()
        {
            MutatorsScreen.Show(() => { Refresh(); MenuNav.RequestFocus(mutatorCard); });
        }

        public override bool OnTab(int dir) { MatchScreen.HubTab(this, dir); return true; }
        public override bool OnPrimary() { MatchScreen.DoneFromArmies(this); return true; }
        public override bool OnBack() { MatchScreen.BackFromHub(this); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (focus == teamCards[0] || focus == teamCards[1]) p.Add(new KeyValuePair<string, string>("A", "Customize army"));
            else if (focus == mutatorCard) p.Add(new KeyValuePair<string, string>("A", "Manage mutators"));
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Workspaces"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }

    // UX-03d MUTATORS (package visual 08, spec 6): search, All / Enabled / Disabled pills, rows with the production
    // Switch (A toggles directly, no edit mode), and a detail pane that follows focus with the real description and
    // Configure only where the mutator has settings. Done / B return to Armies & Mutators. The enabled set is the game's
    // own gameInfo.activeMutators (no transaction, as before); sort and the source / has-settings filters keep their
    // stored key (Game.MutatorFilters), the pills own its State part.
    internal class MutatorsScreen : KitScreen
    {
        public static readonly MutatorsScreen Instance = new MutatorsScreen();

        KitList rows;
        KitSearch searchField;
        KitFilters pills;
        Text countLine, dName, dSource, dDesc;
        GameObject dStatus, dNote, emptyState, detailBody, listWrap, detailEmpty;
        Button configureBtn, filtersBtn;
        List<MutatorEntryData> all = new List<MutatorEntryData>(), shown = new List<MutatorEntryData>();
        string search = "";
        MutatorEntryData detailFor; bool detailOn; bool refocus;
        Action onDone;
        static MutFilter filter;
        static MutFilter Filter { get { if (filter == null) filter = MutFilter.Read(ArmiesScreen.SavedFilter != null ? ArmiesScreen.SavedFilter.Value : ""); return filter; } }
        static void SaveFilter() { if (ArmiesScreen.SavedFilter != null) ArmiesScreen.SavedFilter.Value = Filter.Write(); }
        const float Split = 0.6f;   // visual 08
        static HashSet<MutatorEntryData> Active => ArmiesScreen.Active;

        public static void Show(Action done) { Instance.onDone = done; Instance.Open(); }

        protected override void Build()
        {
            TitleText.text = "MUTATORS";
            float g = Tokens.Metrics.ColumnGap / 2f, pad = Tokens.Space.XL, ctl = Tokens.Metrics.MinimumControlHeight;

            var left = Kit.Child("Mutator list", Body);
            Kit.Fill(left, Vector2.zero, new Vector2(Split, 1), Vector2.zero, new Vector2(-g, 0));
            // Pills + sort/filter on one line, search under it.
            var top = Kit.Child("Filters", left.transform);
            Kit.Fill(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -ctl), Vector2.zero);
            var th = top.AddComponent<HorizontalLayoutGroup>(); th.spacing = Tokens.Space.S; th.childAlignment = TextAnchor.MiddleLeft;
            th.childControlWidth = th.childControlHeight = true; th.childForceExpandWidth = th.childForceExpandHeight = false;
            pills = KitControls.FilterPills(top.transform, MutatorView.Pills, MutatorView.PillOf(Filter.State), PickPill);
            var spacer = Kit.Child("Spacer", top.transform); spacer.AddComponent<LayoutElement>().flexibleWidth = 1;
            filtersBtn = Kit.Button(top.transform, "SORT & FILTER", Kit.Style.Secondary, OpenFilters, 0f, IconId.ListFilter, true);
            var sw = Kit.Child("Search", left.transform);
            Kit.Fill(sw, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -2 * ctl - Tokens.Space.M), new Vector2(0, -ctl - Tokens.Space.M));
            var sh = sw.AddComponent<HorizontalLayoutGroup>(); sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandWidth = sh.childForceExpandHeight = true;
            searchField = KitControls.SearchField(sw.transform, "Search mutators", "Search mutators", () => search, s => { search = (s ?? "").Trim(); Apply(true); });
            countLine = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -2 * ctl - Tokens.Space.M - 40), new Vector2(0, -2 * ctl - Tokens.Space.M - 8));
            listWrap = Kit.Child("Rows", left.transform);
            Kit.Fill(listWrap, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -2 * ctl - Tokens.Space.M - 48));
            KitHousing.Round(listWrap);
            var lw = Kit.Child("List", listWrap.transform);
            Kit.Fill(lw, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Tokens.Space.M));
            rows = new KitList(lw.transform, "Mutators", Tokens.Space.S, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // ---------- detail ----------
            var right = Kit.Child("Mutator details", Body);
            Kit.Fill(right, new Vector2(Split, 0), Vector2.one, new Vector2(g, 0), Vector2.zero);
            KitHousing.Round(right);
            detailEmpty = KitControls.EmptyDetail(right.transform, "No mutator selected");
            detailBody = Kit.Child("Body", right.transform);
            Kit.Fill(detailBody, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dName = Kit.Label(detailBody.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 44), new Vector2(-pad, -pad));
            KitFitLabel.Attach(dName);
            dSource = Kit.Label(detailBody.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 76), new Vector2(-pad, -pad - 48));
            var stw = Kit.Child("Status", detailBody.transform);
            Kit.Fill(stw, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 120), new Vector2(-pad, -pad - 88));
            dStatus = KitControls.Status(stw.transform, StatusKind.Confirmed, "", true);
            Kit.Fill(dStatus, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            float btn = ctl + 8;
            dDesc = Kit.Label(detailBody.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(pad, pad + btn + Tokens.Space.M + 40), new Vector2(-pad, -pad - 140));
            dDesc.horizontalOverflow = HorizontalWrapMode.Wrap; dDesc.verticalOverflow = VerticalWrapMode.Truncate; dDesc.lineSpacing = 1.2f;
            var nw = Kit.Child("Note", detailBody.transform);
            Kit.Fill(nw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad + btn + Tokens.Space.M), new Vector2(-pad, pad + btn + Tokens.Space.M + 30));
            dNote = KitControls.Status(nw.transform, StatusKind.Info, "");
            Kit.Fill(dNote, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var cw = Kit.Child("Configure", detailBody.transform);
            Kit.Fill(cw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + btn));
            var ch = cw.AddComponent<HorizontalLayoutGroup>(); ch.childControlWidth = ch.childControlHeight = true; ch.childForceExpandWidth = ch.childForceExpandHeight = true;
            configureBtn = Kit.Button(cw.transform, "CONFIGURE", Kit.Style.Secondary, () => Configure(detailFor), 0f, IconId.SlidersHorizontal, true);

            emptyState = KitControls.EmptyState(listWrap.transform, EmptyKind.Filtered, "", "", "CLEAR SEARCH AND FILTERS", ClearAll, IconId.X, 320f);
            Kit.Fill(emptyState, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => OnPrimary(), 220, IconId.Check, true);
        }

        public override void OnShown()
        {
            all = ArmiesScreen.AllMutators();
            search = "";   // the search starts empty each time; pills, sort and filters are kept
            pills.Set(MutatorView.PillOf(Filter.State), false);
            Apply(true);
        }

        // Rebuilds the shown list. keepFocus: focus the same mutator if still shown, else the nearest row (spec 6).
        void Apply(bool first = false, MutatorEntryData keep = null, int oldIndex = -1)
        {
            var facts = all.Select((m, i) => new KeyValuePair<MutRow, MutatorEntryData>(new MutRow
            {
                Name = m.name ?? "", Desc = m.description ?? "", Official = m.IsOfficial(), Mod = m.IsOfficial() ? "" : (m.GetModTitle() ?? ""),
                On = Active.Contains(m), HasSettings = HasSettings(m), Order = i,
            }, m)).ToList();
            var map = facts.ToDictionary(kv => kv.Key, kv => kv.Value);
            shown = MutFind.Apply(map.Keys, search, Filter).Select(r => map[r]).ToList();
            rows.SetCount(shown.Count);
            searchField.Refresh();
            int other = (Filter.Source.Length > 0 ? 1 : 0) + (Filter.Settings.Length > 0 ? 1 : 0);
            var empty = MutatorView.Empty(all.Count, shown.Count, pills.Current, !FindText.Empty(search), other);
            bool none = empty != MutEmpty.None;
            emptyState.SetActive(none);
            rows.Rect.gameObject.SetActive(!none);
            if (none) SetEmpty(empty);
            countLine.text = MutatorView.CountLine(shown.Count, all.Count).ToUpperInvariant() + (Filter.Sort != MutSort.Default ? "  ·  " + MutFind.SortName(Filter.Sort).ToUpperInvariant() : "") + (other > 0 ? "  ·  " + other + (other == 1 ? " FILTER" : " FILTERS") : "");
            SubText.text = MutatorView.Subtitle(all.Count(m => Active.Contains(m)));
            int fi = keep != null ? shown.IndexOf(keep) : -1;
            if (fi < 0) fi = MutatorView.NextFocus(first ? 0 : oldIndex, shown.Count);
            if (Kit.Top == this)
            {
                if (fi >= 0) rows.Focus(fi);
                else
                {
                    var eb = none && empty == MutEmpty.NoMatch ? emptyState.GetComponentInChildren<Button>() : null;
                    MenuNav.RequestFocus(eb != null ? eb.gameObject : pills.Pills[0].gameObject);
                }
            }
            else refocus = true;
            detailFor = null;
            ShowDetail(fi >= 0 ? shown[fi] : null);
        }

        void SetEmpty(MutEmpty e)
        {
            foreach (var t in emptyState.GetComponentsInChildren<Text>(true))
            {
                if (t.name == "Title") t.text = MutatorView.EmptyTitle(e);
                else if (t.name == "Reason") t.text = MutatorView.EmptyBody(e);
            }
            var b = emptyState.GetComponentInChildren<Button>(true);
            if (b != null) b.gameObject.SetActive(e == MutEmpty.NoMatch);
        }

        static bool HasSettings(MutatorEntryData m) => m != null && m.configuration != null && m.configuration.HasAnyFields();

        void ShowDetail(MutatorEntryData m)
        {
            bool on = m != null && Active.Contains(m);
            if (m == detailFor && on == detailOn && detailBody.activeSelf == (m != null)) return;
            detailFor = m; detailOn = on;
            detailBody.SetActive(m != null);
            detailEmpty.SetActive(m == null);
            if (m == null) return;
            KitFitLabel.SetText(dName, m.name);
            dSource.text = MutatorView.Source(m.IsOfficial(), m.IsOfficial() ? "" : m.GetModTitle());
            KitControls.SetStatus(dStatus, on ? StatusKind.Confirmed : StatusKind.Info, MutatorView.StatusText(on));
            dDesc.text = MutatorView.Description(m.description);
            bool cfg = HasSettings(m);
            KitControls.SetStatus(dNote, StatusKind.Info, MutatorView.SettingsNote(cfg, on));
            configureBtn.transform.parent.gameObject.SetActive(cfg);   // spec 6: Configure only when supported
        }

        GameObject CreateRow(RectTransform parent)
        {
            var item = KitControls.ListItem(parent, "", "meta");
            var go = item.gameObject;
            item.Button.onClick.AddListener(() => { int i = rows.IndexOf(go); if (i >= 0) Toggle(shown[i], i); });
            go.AddComponent<KitRightClick>().action = () => { int i = rows.IndexOf(go); if (i >= 0) Configure(shown[i]); };
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var m = shown[i];
            var item = go.GetComponent<KitListItem>();
            bool on = Active.Contains(m);
            item.Title.text = m.name;
            item.Meta.text = MutatorView.Source(m.IsOfficial(), m.IsOfficial() ? "" : m.GetModTitle()) + (HasSettings(m) ? "  ·  has settings" : "");
            KitControls.SetTrailingSwitch(item, on, false);
            item.Status.text = on ? "On" : "Off";   // the words beside the switch carry the state (spec 6.2)
            item.Status.color = on ? Theme.TextPrimary : Theme.TextSecondary;
        }

        void Toggle(MutatorEntryData m, int index)
        {
            if (Active.Contains(m)) Active.Remove(m); else Active.Add(m);
            // In a filtered view the toggled row may leave the list: focus the nearest remaining one (spec 6).
            Apply(false, m, index);
        }

        void Configure(MutatorEntryData m)
        {
            if (m == null) return;
            if (!HasSettings(m)) { Toast.Show(m.name + " has no settings"); return; }
            int i = shown.IndexOf(m);
            if (!Active.Contains(m)) Active.Add(m);
            MutatorSettings.Show(m, () => Apply(false, m, i));
        }

        void PickPill(int p)
        {
            Filter.State = MutatorView.StateOf(p);
            SaveFilter();
            Apply(true);
        }

        void ClearAll()
        {
            search = ""; filter = new MutFilter(); SaveFilter();
            pills.Set(0, false);
            Toast.Show("Search and filters cleared");
            Apply(true);
        }

        void OpenSearch() => searchField.Open();

        static SettingDef Header(string t) => new SettingDef { Label = t, Header = true };

        void OpenFilters()
        {
            FilterPanel.Show(FilterDefs, () => { SaveFilter(); Apply(true); }, ClearAll,
                () => shown.Count == all.Count ? all.Count + " mutators" : shown.Count + " of " + all.Count + " mutators");
        }

        List<SettingDef> FilterDefs()
        {
            var f = Filter;
            var sorts = (MutSort[])Enum.GetValues(typeof(MutSort));
            var sources = FindText.WithMods(all.Where(m => !m.IsOfficial()).Select(m => m.GetModTitle()));
            return new List<SettingDef>
            {
                Header("SORT"),
                new SettingDef { Label = "Sort by", Value = () => MutFind.SortName(f.Sort), Change = x => { int i = Array.IndexOf(sorts, f.Sort); f.Sort = sorts[((i + x) % sorts.Length + sorts.Length) % sorts.Length]; }, Reset = () => f.Sort = MutSort.Default, IsOverridden = () => f.Sort != MutSort.Default },
                Header("FILTERS"),
                new SettingDef { Label = "Source", Value = () => MutFind.SourceName(f.Source), Change = x => f.Source = FindText.Step(sources, f.Source, x), Reset = () => f.Source = "", IsOverridden = () => f.Source != "" },
                new SettingDef { Label = "Settings", Value = () => MutFind.SettingsName(f.Settings), Change = x => f.Settings = FindText.Step(MutFind.SettingsChoices, f.Settings, x), Reset = () => f.Settings = "", IsOverridden = () => f.Settings != "" },
            };
        }

        // Capture tour only: show a pill / search without storing it (Game.MutatorFilters is left as it was).
        string reviewKeep; bool reviewing;
        internal void ReviewView(int pill, string q)
        {
            if (!reviewing) { reviewKeep = Filter.State; reviewing = true; }
            Filter.State = MutatorView.StateOf(pill); search = q ?? "";
            pills.Set(pill, false);
            Apply(true);
        }

        public override bool OnPrimary() { Close(); return true; }
        public override void OnHidden()
        {
            if (reviewing) { Filter.State = reviewKeep; reviewing = false; search = ""; }
            var d = onDone; onDone = null; d?.Invoke();
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) { OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { OpenFilters(); return true; }
            int i = rows.IndexOf(focus);
            if (i >= 0 && pad.Pressed(Btn.Back)) { Configure(shown[i]); return true; }
            return false;
        }

        public override void Tick()
        {
            if (refocus && Kit.Top == this) { refocus = false; if (shown.Count > 0) rows.Focus(0); }
            int i = rows.IndexOf(MenuNav.CurrentFocus);
            if (i >= 0 && i < shown.Count) ShowDetail(shown[i]);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            int i = rows.IndexOf(focus);
            if (i >= 0)
            {
                p.Add(new KeyValuePair<string, string>("A", Active.Contains(shown[i]) ? "Turn off" : "Turn on"));
                if (HasSettings(shown[i])) p.Add(new KeyValuePair<string, string>("View", "Configure"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("Y", "Sort & filter"));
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
            KitHousing.Round(col);
            panel = new SettingsPanel(col.transform);
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -KitHousing.Pad));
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
