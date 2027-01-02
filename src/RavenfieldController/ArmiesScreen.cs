// UX-03d ARMIES & MUTATORS workspace (package visual 07, spec 6): the game configuration preset (load / save), two
// army cards (portrait, team color, real equipment summary; the whole card opens the existing team editor) and a
// Mutators route with the real enabled count. Done returns to the workspace it came from and never launches.
// The mutators themselves are managed on MutatorsScreen. Every change applies to the game's global game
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
}
