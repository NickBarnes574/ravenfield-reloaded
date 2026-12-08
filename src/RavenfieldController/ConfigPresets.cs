// GAME CONFIGURATION PRESETS (v0.63.2, board Find 1): the preset picker as a screen instead of a pop-up list.
// One row per .rgc file (saved date from the file, "your file" or the mod it came from), Vanilla pinned on top,
// the preset in use marked as selected. X search, Y sort (newest / name), View: Apply, Rename, Delete.
// Applying, saving and the list itself still go through the game's InstantActionConfigMenu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class ConfigPresets : KitScreen
    {
        public static readonly ConfigPresets Instance = new ConfigPresets();
        KitList list;
        Text searchLabel, sortLabel, countLine, expCaption, expTitle, expBody, expFile;
        List<PresetRow> all = new List<PresetRow>(), shown = new List<PresetRow>();
        string search = "";
        static bool newest = true;
        Action applied;
        bool refocus;
        const float ListW = 1050f;   // board Find 1: 700 of 1280

        protected override void Build()
        {
            var left = Kit.Child("Presets", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0));
            var bar = Kit.Child("Toolbar", left.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero);
            var hl = bar.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            searchLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Preset Search", "X", 340, OpenSearch);
            sortLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Preset Sort", "Y", 300, CycleSort);
            countLine = Kit.Label(left.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -88), new Vector2(0, -56));
            countLine.supportRichText = true;
            list = new KitList(left.transform, "Rows", 6, CreateRow, BindRow);
            Kit.Fill(list.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -96));

            var right = Kit.Child("Explain", Body);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(ListW + 60, 0), Vector2.zero);
            Kit.Img(right, Theme.Surface, true);
            expCaption = Kit.Label(right.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -52), new Vector2(-24, -22));
            expTitle = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -100), new Vector2(-24, -54));
            expBody = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -250), new Vector2(-24, -108));
            expBody.horizontalOverflow = HorizontalWrapMode.Wrap; expBody.lineSpacing = 1.25f;
            expFile = Kit.Label(right.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -320), new Vector2(-24, -260));
            expFile.horizontalOverflow = HorizontalWrapMode.Wrap;
            var save = Kit.Child("Save", right.transform);
            Kit.Fill(save, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 22), new Vector2(-22, 92));
            var sv = save.AddComponent<VerticalLayoutGroup>(); sv.childControlWidth = true; sv.childControlHeight = true; sv.childForceExpandHeight = true;
            Kit.Button(save.transform, "SAVE CURRENT SETUP AS A PRESET", Kit.Style.Secondary, () => ArmiesScreen.SaveCurrent(), 300);
        }

        // onApplied: refresh the screen underneath (ARMIES) after a preset was applied.
        public static void Show(Action onApplied)
        {
            var s = Instance;
            s.applied = onApplied;
            s.search = "";
            s.Open();
            s.TitleText.text = "GAME CONFIGURATION PRESETS";
            Kit.Clear(s.TabRow);
            s.Load();
            s.Rebuild(true);
        }

        void Load()
        {
            all.Clear();
            var names = MatchScreen.PresetNames();
            var ia = InstantActionConfigMenu.instance;
            var paths = ia != null ? ia.gameConfigurationPaths : null;
            string own = "";
            try { own = Path.GetFullPath(SaveConfigurationPage.GetFolderPath()); } catch { }
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i] == "DEFAULT (MODIFIED)") continue;
                var r = new PresetRow { Name = names[i], Option = i, Builtin = i == 0 };
                if (i > 0 && paths != null && i - 1 < paths.Count)
                {
                    var info = paths[i - 1];
                    try
                    {
                        string full = Path.GetFullPath(info.path);
                        r.Own = own.Length > 0 && full.StartsWith(own, StringComparison.OrdinalIgnoreCase);
                        if (File.Exists(full)) r.Saved = File.GetLastWriteTime(full);
                        if (!r.Own && info.sourceMod != null && !string.IsNullOrEmpty(info.sourceMod.title) && info.sourceMod.title != "Unknown" && info.sourceMod.title != "Official") r.Mod = info.sourceMod.title;
                    }
                    catch { }
                }
                all.Add(r);
            }
            SubText.text = all.Count + (all.Count == 1 ? " preset" : " presets");
        }

        string PathOf(PresetRow r)
        {
            var ia = InstantActionConfigMenu.instance;
            return ia != null && ia.gameConfigurationPaths != null && r.Option > 0 && r.Option - 1 < ia.gameConfigurationPaths.Count ? ia.gameConfigurationPaths[r.Option - 1].path : null;
        }

        static bool InUse(PresetRow r)
        {
            var label = MatchScreen.PresetLabel();
            return r.Builtin ? (string.IsNullOrEmpty(label) || label == "DEFAULT") : label == r.Name;
        }

        void Rebuild(bool focusFirst)
        {
            var keep = Focused();
            shown = PresetFind.Apply(all, search, newest);
            list.SetCount(shown.Count);
            searchLabel.text = search.Length == 0 ? MapGrid.Dim("Search presets") : "Search: " + search;
            sortLabel.text = MapGrid.Dim("Sort") + "  <b>" + PresetFind.SortName(newest) + "</b>";
            countLine.text = shown.Count == all.Count ? all.Count + " presets" : shown.Count + " of " + all.Count + " presets  ·  " + Theme.Rich(Tokens.Colors.TextPrimary) + "Search: " + search.Trim() + "</color>";
            if (shown.Count == 0) countLine.text = "No presets match \"" + search.Trim() + "\"  ·  X: change the search";
            if (Kit.Top != this) { refocus = true; return; }
            int i = keep != null && !focusFirst ? shown.IndexOf(keep) : -1;
            if (i < 0 && focusFirst) i = shown.FindIndex(InUse);
            list.Focus(Math.Max(0, i));
        }

        PresetRow Focused() { int i = list.IndexOf(MenuNav.CurrentFocus); return i >= 0 && i < shown.Count ? shown[i] : null; }

        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Preset", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 76;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(22, 0), new Vector2(-80, -6)).name = "Name";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(22, 6), new Vector2(-80, -2)).name = "Sub";
            b.onClick.AddListener(() => { int i = list.IndexOf(go); if (i >= 0 && i < shown.Count) Apply(shown[i]); });
            go.AddComponent<KitRightClick>().action = () => { int i = list.IndexOf(go); if (i >= 0 && i < shown.Count) More(shown[i]); };
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var r = shown[i];
            go.transform.Find("Name").GetComponent<Text>().text = r.Builtin ? "Vanilla" : r.Name;
            go.transform.Find("Sub").GetComponent<Text>().text = PresetFind.Line(r);
            Selection.Mark(go, InUse(r), Theme.Interactive);   // the preset in use: confirmed selection (spec 6.1.1)
        }

        void Apply(PresetRow r)
        {
            MatchScreen.ApplyPreset(r.Name, true);
            Close();
            applied?.Invoke();
        }

        void OpenSearch() { RenameBox.Show("Search presets", search, s => { search = (s ?? "").Trim(); Rebuild(false); }, 30, s => { search = s ?? ""; Rebuild(false); }); }
        void CycleSort() { newest = !newest; Rebuild(false); }

        void More(PresetRow r)
        {
            var items = new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Apply", () => Apply(r)) };
            if (r.Own && PathOf(r) != null)
            {
                items.Add(new KeyValuePair<string, Action>("Rename...", () => Rename(r)));
                items.Add(new KeyValuePair<string, Action>("Delete...", () => ActionMenu.Show("Delete " + r.Name + "?", "The preset file is deleted. This can't be undone.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>("Delete " + r.Name, () => Delete(r)),
                })));
            }
            ActionMenu.Show(r.Builtin ? "Vanilla" : r.Name, items);
        }

        void Rename(PresetRow r)
        {
            RenameBox.Show("Rename preset", r.Name, s =>
            {
                string name = PresetFind.CleanName(s);
                if (name.Length == 0 || name == r.Name) return;
                string from = PathOf(r);
                try
                {
                    string to = Path.Combine(Path.GetDirectoryName(from), name + ".rgc");
                    if (File.Exists(to)) { Toast.Show("A preset called " + name + " already exists"); return; }
                    File.Move(from, to);
                    if (File.Exists(from + ".workshopid")) File.Move(from + ".workshopid", to + ".workshopid");   // keep a Workshop link with its file
                    Toast.Show("Renamed to " + name);
                }
                catch (Exception e) { Plugin.Log.LogWarning("Rename preset: " + e.Message); Toast.Show("Couldn't rename " + r.Name); }
                Reload();
            }, 40);
        }

        void Delete(PresetRow r)
        {
            string path = PathOf(r);
            try { if (path != null && File.Exists(path)) File.Delete(path); Toast.Show("Deleted " + r.Name); }
            catch (Exception e) { Plugin.Log.LogWarning("Delete preset: " + e.Message); Toast.Show("Couldn't delete " + r.Name); }
            Reload();
        }

        // The game's own preset list is rebuilt from the folder; the label of the preset in use is kept.
        void Reload()
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia != null)
            {
                string label = MatchScreen.PresetLabel();
                try { ia.SetupGameConfigurationPaths(); } catch (Exception e) { Plugin.Log.LogWarning("Preset list: " + e.Message); }
                try { int i = MatchScreen.PresetNames().IndexOf(label); if (i >= 0) ia.loadedGameConfigsDD.SetLabelText(i); } catch { }
            }
            Load();
            Rebuild(false);
            applied?.Invoke();
        }

        public override bool OnPrimary() { var r = Focused(); if (r != null) Apply(r); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) { OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { CycleSort(); return true; }
            if (pad.Pressed(Btn.Back)) { var r = Focused(); if (r != null) More(r); return true; }
            return false;
        }

        public override void Tick()
        {
            if (refocus && Kit.Top == this) { refocus = false; list.Focus(0); }
            var r = Focused();
            if (r == null) return;
            expCaption.text = (r.Builtin ? "VANILLA" : r.Name.ToUpperInvariant());
            expTitle.text = InUse(r) ? "In use now" : r.Builtin ? "Built in" : !string.IsNullOrEmpty(r.Mod) ? "From a mod" : "Saved preset";
            expBody.text = r.Builtin ? "A goes back to the official teams with no mutators, like the game's own DEFAULT preset."
                : "A applies this preset to Instant Action: both teams (names, colors, skins, weapons, vehicles) and the mutators, like the game's own preset list.";
            string path = PathOf(r);
            expFile.text = path == null ? "" : "File: " + Path.GetFileName(path) + (r.Saved.HasValue ? "  ·  saved " + PresetFind.Stamp(r.Saved.Value) : "") + (!string.IsNullOrEmpty(r.Mod) ? "  ·  from " + r.Mod : "");
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Apply"));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("Y", "Sort"));
            if (Focused() != null) p.Add(new KeyValuePair<string, string>("View", "More"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
