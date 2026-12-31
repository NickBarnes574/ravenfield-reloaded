// TEAM FILES (v0.64.2, board Army 3): load a team file (.rtc) into one team, or save the team as one.
// Same layout as the preset screen (ConfigPresets): rows with saved date / mod, X search, Y sort, View: Rename / Delete.
// A on a row asks what to load: the whole team, or only its skin, weapons or vehicles (the game's right-click menu).
// Files are read and written the way the game's TeamConfig / SaveConfigurationPage do it (SerializedTeamInfo JSON).
// Deviation from board Army 3: the "what to load" choices open as an ActionMenu on A instead of a second focus
// column; the side panel shows what the focused file holds.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class TeamFilesScreen : KitScreen
    {
        public static readonly TeamFilesScreen Instance = new TeamFilesScreen();
        KitList list;
        Text searchLabel, sortLabel, countLine, expCaption, expTitle, expBody, expFile;
        readonly List<TeamFileRow> all = new List<TeamFileRow>();
        List<TeamFileRow> shown = new List<TeamFileRow>();
        readonly List<InstantActionConfigMenu.ConfigurationFileInfo> files = new List<InstantActionConfigMenu.ConfigurationFileInfo>();
        readonly Dictionary<string, string> contents = new Dictionary<string, string>();
        string search = "";
        static bool newest = true;
        int team;
        Action changed;
        bool refocus;
        TeamFileRow shownExplain;
        const float ListW = 1050f;   // same split as the preset screen (board Find 1)

        static string TeamName(int t) => GameManager.instance.GetTeamName(t).ToUpperInvariant();

        protected override void Build()
        {
            var left = Kit.Child("Files", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0));
            var bar = Kit.Child("Toolbar", left.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero);
            var hl = bar.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            searchLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Team File Search", "X", 340, OpenSearch);
            sortLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Team File Sort", "Y", 300, CycleSort);
            countLine = Kit.Label(left.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -88), new Vector2(0, -56));
            list = new KitList(left.transform, "Rows", 6, CreateRow, BindRow);
            Kit.Fill(list.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -96));

            var right = Kit.Child("Explain", Body);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(ListW + 60, 0), Vector2.zero);
            KitHousing.Round(right);
            expCaption = Kit.Label(right.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -52), new Vector2(-24, -22));
            expTitle = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -100), new Vector2(-24, -54));
            expBody = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -300), new Vector2(-24, -108));
            expBody.horizontalOverflow = HorizontalWrapMode.Wrap; expBody.lineSpacing = 1.4f;
            expFile = Kit.Label(right.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -420), new Vector2(-24, -310));
            expFile.horizontalOverflow = HorizontalWrapMode.Wrap;
            var save = Kit.Child("Save", right.transform);
            Kit.Fill(save, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 22), new Vector2(-22, 92));
            var sv = save.AddComponent<VerticalLayoutGroup>(); sv.childControlWidth = true; sv.childControlHeight = true; sv.childForceExpandHeight = true;
            Kit.Button(save.transform, "SAVE THIS TEAM AS A FILE", Kit.Style.Secondary, () => Save(team, () => { Load(); Rebuild(false); changed?.Invoke(); }), 300);
        }

        // onChanged: refresh the team editor underneath after something was loaded, saved, renamed or deleted.
        public static void Show(int team, Action onChanged)
        {
            var s = Instance;
            s.team = Mathf.Clamp(team, 0, 1);
            s.changed = onChanged;
            s.search = "";
            s.Open();
            s.TitleText.text = "TEAM FILES";
            Kit.Clear(s.TabRow);
            s.Load();
            s.Rebuild(true);
        }

        // ---------- files ----------
        static string Folder() { try { return SaveConfigurationPage.GetFolderPath(); } catch { return ""; } }

        static string FileName(string path)
        {
            string n = Path.GetFileName(path ?? "");
            return n.EndsWith(".rtc", StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - 4) : n;
        }

        void Load()
        {
            all.Clear(); files.Clear(); contents.Clear(); shownExplain = null;
            all.Add(new TeamFileRow { Name = TeamFiles.DefaultName(team), Builtin = true });
            string folder = Folder(), own = "";
            try { own = Path.GetFullPath(folder); } catch { }
            List<InstantActionConfigMenu.ConfigurationFileInfo> found = null;
            try { found = InstantActionConfigMenu.GetConfigFiles(folder, true, true); } catch (Exception e) { Plugin.Log.LogWarning("Team files: " + e.Message); }
            foreach (var info in found ?? new List<InstantActionConfigMenu.ConfigurationFileInfo>())
            {
                if (info.path == null || !info.path.EndsWith(".rtc")) continue;   // same test as the game's TeamConfig
                var r = new TeamFileRow { Name = FileName(info.path), Index = files.Count };
                try
                {
                    string full = Path.GetFullPath(info.path);
                    r.Own = own.Length > 0 && full.StartsWith(own, StringComparison.OrdinalIgnoreCase);
                    if (File.Exists(full)) r.Saved = File.GetLastWriteTime(full);
                    if (!r.Own && info.sourceMod != null && !string.IsNullOrEmpty(info.sourceMod.title)) r.Mod = info.sourceMod.title;
                }
                catch { }
                files.Add(info);
                all.Add(r);
            }
            SubText.text = "Load into " + TeamName(team) + "  ·  " + (all.Count - 1) + (all.Count == 2 ? " file" : " files");
        }

        string PathOf(TeamFileRow r) => r != null && r.Index >= 0 && r.Index < files.Count ? files[r.Index].path : null;

        static bool InUse(TeamFileRow r, int team)
        {
            string loaded = "";
            try { loaded = TeamConfigPanel.loadedConfigs[team]; } catch { }
            return r.Builtin ? false : !string.IsNullOrEmpty(loaded) && loaded == r.Name;
        }

        void Rebuild(bool focusFirst)
        {
            var keep = Focused();
            shown = TeamFiles.Apply(all, search, newest);
            list.SetCount(shown.Count);
            searchLabel.text = search.Length == 0 ? MapGrid.Dim("Search team files") : "Search: " + search;
            sortLabel.text = MapGrid.Dim("Sort") + "  <b>" + PresetFind.SortName(newest) + "</b>";
            countLine.text = TeamFiles.CountLine(shown.Count(r => !r.Builtin), all.Count - 1, search);
            if (Kit.Top != this) { refocus = true; return; }
            int i = keep != null && !focusFirst ? shown.IndexOf(keep) : -1;
            if (i < 0 && focusFirst) i = shown.FindIndex(r => InUse(r, team));
            list.Focus(Math.Max(0, i));
        }

        TeamFileRow Focused() { int i = list.IndexOf(MenuNav.CurrentFocus); return i >= 0 && i < shown.Count ? shown[i] : null; }

        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Team File", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 76;
            var b = Kit.MakeCard(go, Theme.Interactive);
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(22, 0), new Vector2(-80, -6)).name = "Name";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(22, 6), new Vector2(-80, -2)).name = "Sub";
            b.onClick.AddListener(() => { int i = list.IndexOf(go); if (i >= 0 && i < shown.Count) AskLoad(shown[i]); });
            go.AddComponent<KitRightClick>().action = () => { int i = list.IndexOf(go); if (i >= 0 && i < shown.Count) More(shown[i]); };
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var r = shown[i];
            go.transform.Find("Name").GetComponent<Text>().text = r.Name;
            go.transform.Find("Sub").GetComponent<Text>().text = TeamFiles.Line(r);
            Selection.Mark(go, InUse(r, team), Theme.Interactive);   // the file this team was loaded from (spec 6.1.1)
        }

        // ---------- load ----------
        void AskLoad(TeamFileRow r)
        {
            var items = new List<KeyValuePair<string, Action>>();
            foreach (var part in TeamFiles.Parts)
            {
                var p = part;
                items.Add(new KeyValuePair<string, Action>(TeamFiles.PartLabel(p), () => LoadInto(r, p)));
            }
            ActionMenu.Show(TeamFiles.LoadHeading(r.Name, TeamName(team)),
                "Whole team: " + TeamFiles.PartWhat(TeamPart.Whole).ToLowerInvariant() + ". The other choices replace only that part.", items);
        }

        void LoadInto(TeamFileRow r, TeamPart part)
        {
            var gi = GameManager.instance.gameInfo;
            string skipped = null;
            try
            {
                if (r.Builtin) LoadDefault(part);
                else
                {
                    string path = PathOf(r);
                    var ser = JsonUtility.FromJson<SerializedTeamInfo>(File.ReadAllText(path));
                    var info = ser.Deserialize();
                    skipped = TeamFiles.Skipped(MissingWeapons(ser, info), MissingVehicles(ser, info));
                    var cur = gi.team[team];
                    if (part == TeamPart.Whole)
                    {
                        // The game's TeamConfig.LoadTeam: the file's team replaces this one and becomes "loaded".
                        gi.team[team] = info;
                        GameManager.instance.SetTeamColor(team, info.teamColor);
                        GameManager.instance.SetTeamName(team, info.teamName);
                        TeamConfigPanel.loadedConfigs[team] = r.Name;
                        InstantActionConfigMenu.LoadedTeamConfig(team);
                        try { if (TeamConfigPanel.instance != null) TeamConfigPanel.instance.SetLoadedConfigLabel(team, r.Name); } catch { }
                    }
                    else
                    {
                        InstantActionConfigMenu.SetTeamDirty(team, true);
                        if (part == TeamPart.Skin) cur.skin = info.skin;
                        else if (part == TeamPart.Weapons)
                        {
                            cur.ClearWeaponEntries();
                            foreach (var tw in info.availableWeapons.AllAsTieredWeaponEntries()) cur.AddWeaponEntry(tw.entry, tw.tier);
                        }
                        else CopyVehicles(info, cur);
                    }
                }
                if (!r.Builtin && (part == TeamPart.Whole || part == TeamPart.Skin)) SoldierSides.Remember(team);
                try { GamePreview.UpdatePreview(); } catch { }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Load team file: " + e.Message); Toast.Show("Couldn't load " + r.Name); return; }
            Close();
            changed?.Invoke();
            Toast.Show(TeamName(team) + ": " + (part == TeamPart.Whole ? "loaded " : TeamFiles.PartLabel(part).ToLowerInvariant() + " from ") + r.Name);
            if (skipped != null) ActionMenu.Show("Loaded " + r.Name, skipped, new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("OK", null) });
        }

        void LoadDefault(TeamPart part)
        {
            var cur = GameManager.instance.gameInfo.team[team];
            if (part == TeamPart.Whole)
            {
                cur.LoadDefault(team); SoldierSides.Reset(team);
                TeamConfigPanel.loadedConfigs[team] = "";
                InstantActionConfigMenu.LoadedTeamConfig(team);
                try { if (TeamConfigPanel.instance != null) TeamConfigPanel.instance.SetLoadedConfigLabel(team, ""); } catch { }
                return;
            }
            // The game's LoadSkinOnly / LoadWeaponsOnly / LoadVehiclesOnly with the DEFAULT entry.
            InstantActionConfigMenu.SetTeamDirty(team, true);
            if (part == TeamPart.Skin) SoldierSides.Reset(team);
            else if (part == TeamPart.Weapons) { cur.ClearWeaponEntries(); cur.AddDefaultWeapons(); }
            else cur.AddOfficialVehicles();
        }

        static void CopyVehicles(TeamInfo from, TeamInfo to)
        {
            to.ClearVehicles(); to.ClearTurrets();
            foreach (VehicleSpawner.VehicleSpawnType t in Enum.GetValues(typeof(VehicleSpawner.VehicleSpawnType)))
                foreach (RarityTier tier in RarityTierUtils.AllTiers())
                    foreach (var v in from.vehicleSlot[t].GetVehiclesInTier(tier).ToList())
                        if (v != null && v.prefab != null) to.AddVehicle(t, tier, v);   // skip what didn't resolve (mod missing)
            foreach (TurretSpawner.TurretSpawnType t in Enum.GetValues(typeof(TurretSpawner.TurretSpawnType)))
                foreach (RarityTier tier in RarityTierUtils.AllTiers())
                    foreach (var v in from.turretSlot[t].GetVehiclesInTier(tier).ToList())
                        if (v != null && v.prefab != null) to.AddTurret(t, tier, v);
        }

        static List<string> MissingWeapons(SerializedTeamInfo ser, TeamInfo info)
        {
            var have = new HashSet<string>(info.availableWeapons.All().Where(w => w != null).Select(w => w.name));
            return (ser.availableWeapons ?? new SerializedTeamInfo.SerializedWeaponEntry[0]).Where(w => w != null && !have.Contains(w.name)).Select(w => w.name).ToList();
        }

        static List<string> MissingVehicles(SerializedTeamInfo ser, TeamInfo info)
        {
            var have = new HashSet<string>();
            foreach (var v in info.AllVehicles().Concat(info.AllTurrets())) if (v != null && v.prefab != null) have.Add(v.prefab.name);
            var names = (ser.vehicleConfiguration ?? new SerializedTeamInfo.SerializedVehicleSwitch[0]).Select(v => v.name)
                .Concat((ser.turretConfiguration ?? new SerializedTeamInfo.SerializedTurretSwitch[0]).Select(v => v.name));
            return names.Where(n => !string.IsNullOrEmpty(n) && !have.Contains(n)).ToList();
        }

        // ---------- save ----------
        // Name on the on-screen keyboard; asks before replacing a file. Written like the game's SaveTeamConfig.
        public static void Save(int team, Action done)
        {
            string loaded = "";
            try { loaded = TeamConfigPanel.loadedConfigs[team]; } catch { }
            RenameBox.Show("Save " + TeamName(team) + " as a team file", TeamFiles.SuggestName(loaded, GameManager.instance.GetTeamName(team)), s =>
            {
                string name = PresetFind.CleanName(s);
                if (name.Length == 0) return;
                string path = Folder() + name + ".rtc";
                if (File.Exists(path))
                    ActionMenu.Show("Replace " + name + "?", "A team file with this name already exists. Saving replaces it.", new List<KeyValuePair<string, Action>>
                    {
                        new KeyValuePair<string, Action>("Cancel", null),
                        new KeyValuePair<string, Action>("Replace " + name, () => Write(team, name, path, done)),
                    });
                else Write(team, name, path, done);
            }, 40);
        }

        static void Write(int team, string name, string path, Action done)
        {
            try
            {
                string folder = Folder();
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                new SerializedTeamInfo(GameManager.instance.gameInfo.team[team]).WriteToFile(path);
                TeamConfigPanel.loadedConfigs[team] = name;
                InstantActionConfigMenu.SetTeamDirty(team, false);
                try { if (TeamConfigPanel.instance != null) { TeamConfigPanel.instance.UpdateSaveDropdowns(); TeamConfigPanel.instance.SetLoadedConfigLabel(team, name); } } catch { }
                Toast.Show("Saved " + name);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Save team file: " + e.Message); Toast.Show("Couldn't save " + name); }
            done?.Invoke();
        }

        // ---------- rename / delete (own files only) ----------
        void More(TeamFileRow r)
        {
            var items = new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Load...", () => AskLoad(r)) };
            if (r.Own && PathOf(r) != null)
            {
                items.Add(new KeyValuePair<string, Action>("Rename...", () => Rename(r)));
                items.Add(new KeyValuePair<string, Action>("Delete...", () => ActionMenu.Show("Delete " + r.Name + "?", "The team file is deleted. This can't be undone.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>("Delete " + r.Name, () => Delete(r)),
                })));
            }
            ActionMenu.Show(r.Name, items);
        }

        void Rename(TeamFileRow r)
        {
            RenameBox.Show("Rename team file", r.Name, s =>
            {
                string name = PresetFind.CleanName(s);
                if (name.Length == 0 || name == r.Name) return;
                string from = PathOf(r);
                try
                {
                    string to = Path.Combine(Path.GetDirectoryName(from), name + ".rtc");
                    if (File.Exists(to)) { Toast.Show("A team file called " + name + " already exists"); return; }
                    File.Move(from, to);
                    if (File.Exists(from + ".workshopid")) File.Move(from + ".workshopid", to + ".workshopid");   // keep a Workshop link with its file
                    for (int t = 0; t < 2; t++) if (TeamConfigPanel.loadedConfigs[t] == r.Name) TeamConfigPanel.loadedConfigs[t] = name;
                    Toast.Show("Renamed to " + name);
                }
                catch (Exception e) { Plugin.Log.LogWarning("Rename team file: " + e.Message); Toast.Show("Couldn't rename " + r.Name); }
                Reload();
            }, 40);
        }

        void Delete(TeamFileRow r)
        {
            string path = PathOf(r);
            try
            {
                if (path != null && File.Exists(path)) File.Delete(path);
                // Like the game's DeleteSave: a team loaded from this file is no longer linked to it.
                for (int t = 0; t < 2; t++)
                    if (TeamConfigPanel.loadedConfigs[t] == r.Name) { TeamConfigPanel.loadedConfigs[t] = ""; GameManager.instance.gameInfo.team[t].isConnectedToGameConfig = false; }
                Toast.Show("Deleted " + r.Name);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Delete team file: " + e.Message); Toast.Show("Couldn't delete " + r.Name); }
            Reload();
        }

        void Reload()
        {
            try { if (TeamConfigPanel.instance != null) TeamConfigPanel.instance.UpdateSaveDropdowns(); } catch { }
            Load();
            Rebuild(false);
            changed?.Invoke();
        }

        // ---------- side panel ----------
        string Contents(TeamFileRow r)
        {
            string path = PathOf(r);
            if (path == null) return "";
            if (contents.TryGetValue(path, out var c)) return c;
            try
            {
                var ser = JsonUtility.FromJson<SerializedTeamInfo>(File.ReadAllText(path));
                c = TeamFiles.Contents(ser.teamName, ser.skin != null ? ser.skin.name : "", ser.availableWeapons == null ? 0 : ser.availableWeapons.Length,
                    ser.vehicleConfiguration == null ? 0 : ser.vehicleConfiguration.Length, ser.turretConfiguration == null ? 0 : ser.turretConfiguration.Length);
            }
            catch (Exception e) { c = "This file couldn't be read."; Plugin.Log.LogWarning("Team file " + path + ": " + e.Message); }
            contents[path] = c;
            return c;
        }

        // ---------- input ----------
        public override bool OnPrimary() { var r = Focused(); if (r != null) AskLoad(r); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.X)) { OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { CycleSort(); return true; }
            if (pad.Pressed(Btn.Back)) { var r = Focused(); if (r != null) More(r); return true; }
            return false;
        }

        void OpenSearch() { RenameBox.Show("Search team files", search, s => { search = (s ?? "").Trim(); Rebuild(false); }, 30, s => { search = s ?? ""; Rebuild(false); }); }
        void CycleSort() { newest = !newest; Rebuild(false); }

        public override void Tick()
        {
            if (refocus && Kit.Top == this) { refocus = false; list.Focus(0); }
            var r = Focused();
            if (r == null || r == shownExplain) return;
            shownExplain = r;
            expCaption.text = r.Name.ToUpperInvariant();
            expTitle.text = InUse(r, team) ? "Loaded now" : r.Builtin ? "Built in" : !string.IsNullOrEmpty(r.Mod) ? "From a mod" : "Team file";
            expBody.text = r.Builtin ? "The official " + (team == 0 ? "Eagle" : "Raven") + " team: default name, color, skin, weapons and vehicles." : Contents(r);
            string path = PathOf(r);
            expFile.text = path == null ? "A chooses: whole team, skin only, weapons only or vehicles only."
                : "File: " + Path.GetFileName(path) + (r.Saved.HasValue ? "  ·  saved " + PresetFind.Stamp(r.Saved.Value) : "") + (!string.IsNullOrEmpty(r.Mod) ? "  ·  from " + r.Mod : "")
                  + "\nA chooses: whole team, skin only, weapons only or vehicles only.";
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Load"));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("Y", "Sort"));
            var r = Focused();
            if (r != null) p.Add(new KeyValuePair<string, string>("View", r.Own ? "Rename / Delete" : "More"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
