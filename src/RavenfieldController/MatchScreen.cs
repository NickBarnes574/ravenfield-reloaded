// Match tab of the Instant Action hub (v0.26): replaces the game's Instant Action form.
// Left: the map card (A opens the map browser) and recently played maps. Right: one settings list with
// common settings, the Armies & mutators preset and the selected mode's own settings, all changed in
// place with left/right. Settings are remembered between sessions (BepInEx/Reloaded/last-match.txt),
// Map Lists inherit them, and Quick Play on the main menu relaunches the last match.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Ravenfield.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class SettingDef
    {
        public string Label;
        public bool Header;
        public Func<string> Value;
        public Action<int> Change;      // left/right (and mouse clicks)
        public Action Activate;         // A (pickers); defaults to Change(+1)
        public Action Reset;            // X
        public bool Overridden;         // drawn in accent (used by map list entries later)
    }

    internal class MatchScreen : KitScreen
    {
        public static readonly MatchScreen Instance = new MatchScreen();
        static ConfigEntry<bool> modern;
        static ConfigEntry<string> favorites, recent;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static MatchSettings Current;
        public static string CurrentMap;
        static bool loaded;
        static string File => Path.Combine(Reloaded.Folder, "last-match.txt");

        public static void Bind(ConfigFile c)
        {
            modern = c.Bind("Interface", "ModernMatchSetup", true, "Instant Action opens the rebuilt match setup (Match and Map Lists tabs). Off keeps the game's own Instant Action screen.");
            favorites = c.Bind("Game", "FavoriteMaps", "", "Favorite maps (scene names separated by |). Toggle with R3 or right-click in the map browser.");
            recent = c.Bind("Game", "RecentMaps", "", "Recently played maps, newest first.");
        }

        public static bool Enabled => modern.Value && Skin.RebuiltScreens;
        public static HashSet<string> Favorites => new HashSet<string>((favorites.Value ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        public static void ToggleFavorite(string scene)
        {
            var f = Favorites;
            if (!f.Remove(scene)) f.Add(scene);
            favorites.Value = string.Join("|", f.ToArray());
        }
        public static List<string> Recent => (recent.Value ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        static void PushRecent(string scene)
        {
            var r = Recent; r.RemoveAll(x => string.Equals(x, scene, StringComparison.OrdinalIgnoreCase)); r.Insert(0, scene);
            recent.Value = string.Join("|", r.Take(8).ToArray());
        }

        // ================= state and persistence =================
        static readonly FieldInfo fSelectedMap = AccessTools.Field(typeof(InstantActionConfigMenu), "selectedMap");
        static readonly FieldInfo fLength = AccessTools.Field(typeof(InstantActionConfigMenu), "gameLengthDD");

        public static void EnsureLoaded()
        {
            if (loaded) return;
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            loaded = true;
            Current = null;
            try
            {
                if (System.IO.File.Exists(File))
                {
                    var s = new MatchSettings();
                    foreach (var raw in System.IO.File.ReadAllLines(File))
                    {
                        int eq = raw.IndexOf('=');
                        if (eq < 0 || raw.StartsWith("#")) continue;
                        string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                        if (k == "map") CurrentMap = v; else s.Read(k, v);
                    }
                    Current = s;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("last-match: " + e.Message); }
            if (Current == null) Current = MatchSettings.FromInstantAction(ia);
            if (Lookup.Map(CurrentMap) == null)
            {
                var m = fSelectedMap?.GetValue(ia) as MapEntryData;
                CurrentMap = m != null ? m.sceneName : Lookup.Maps().Select(x => x.sceneName).FirstOrDefault();
            }
            // The remembered Armies & mutators preset.
            if (!string.IsNullOrEmpty(Current.Preset)) ApplyPreset(Current.Preset, false);
        }

        public static void SaveLast()
        {
            try
            {
                Directory.CreateDirectory(Reloaded.Folder);
                var lines = new List<string> { "# Ravenfield: Reloaded last match", "map=" + CurrentMap };
                Current.Write(lines, "");
                System.IO.File.WriteAllLines(File, lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("last-match save: " + e.Message); }
        }

        public static bool HasLast => System.IO.File.Exists(File);
        public static string LastSummary()
        {
            try
            {
                string map = null, mode = null;
                foreach (var raw in System.IO.File.ReadAllLines(File))
                {
                    if (raw.StartsWith("map=")) map = raw.Substring(4);
                    else if (raw.StartsWith("mode=")) mode = raw.Substring(5);
                }
                return Lookup.MapName(map) + (mode != null ? "  ·  " + mode : "");
            }
            catch { return ""; }
        }

        // ================= presets (the game's configurations) =================
        static List<string> PresetNames()
        {
            var ia = InstantActionConfigMenu.instance;
            return ia != null && ia.loadedGameConfigsDD != null ? new List<string>(ia.loadedGameConfigsDD.options) : new List<string>();
        }
        static string PresetLabel()
        {
            var ia = InstantActionConfigMenu.instance;
            return ia != null && ia.loadedGameConfigsDD != null ? ia.loadedGameConfigsDD.GetLabelText() : "";
        }
        static void ApplyPreset(string name, bool toast)
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            var opts = PresetNames();
            int i = opts.IndexOf(name);
            if (i < 0) { if (toast) Toast.Show("Preset not found: " + name); return; }
            try
            {
                if (i == 0) ia.LoadGameConfiguration(0);
                else { ia.SelectGameConfiguration(name); ia.LoadGameConfiguration(i); }
                Current.Preset = i == 0 ? null : name;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Preset " + name + ": " + e.Message); }
        }

        // ================= screen =================
        Image mapPic;
        Text mapName, mapInfo;
        GameObject mapCard;
        RectTransform recentRow;
        KitList rows;
        readonly List<SettingDef> defs = new List<SettingDef>();
        int heldSteps; float lastChange;

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            var leftCol = Kit.Child("Left", Body);
            Kit.Fill(leftCol, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(760, 0));
            mapCard = Kit.Child("RF Map Card", leftCol.transform);
            Kit.Fill(mapCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -470), Vector2.zero);
            var b = Kit.MakeCard(mapCard, Kit.Card);
            b.onClick.AddListener(ChooseMap);
            mapPic = Kit.Picture(mapCard.transform, new Vector2(6, 6), new Vector2(-6, -6), Vector2.zero, Vector2.one);
            var strip = Kit.Child("Strip", mapCard.transform);
            Kit.Fill(strip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 86));
            Kit.Img(strip, new Color(0.04f, 0.045f, 0.06f, 0.88f), false);
            mapName = Kit.Label(strip.transform, "", 36, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-260, 0));
            var hint = Kit.Child("Hint", strip.transform);
            Kit.Fill(hint, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-250, 0), new Vector2(-16, 0));
            var hl = hint.AddComponent<HorizontalLayoutGroup>(); hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 8; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            Kit.Prompt((RectTransform)hint.transform, "A", "Change map", Plugin.Pad != null && Plugin.Pad.Connected);
            mapInfo = Kit.Label(leftCol.transform, "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -660), new Vector2(0, -490));
            mapInfo.supportRichText = true; mapInfo.lineSpacing = 1.35f;
            Kit.Label(leftCol.transform, "RECENTLY PLAYED", 17, FontStyle.Bold, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 70), new Vector2(0, 100));
            var rr = Kit.Child("Recent", leftCol.transform);
            Kit.Fill(rr, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 62));
            var rhl = rr.AddComponent<HorizontalLayoutGroup>(); rhl.spacing = 10; rhl.childControlWidth = true; rhl.childControlHeight = true; rhl.childForceExpandWidth = true; rhl.childForceExpandHeight = true;
            recentRow = (RectTransform)rr.transform;

            var rightCol = Kit.Child("Settings", Body);
            Kit.Fill(rightCol, new Vector2(0, 0), new Vector2(1, 1), new Vector2(800, 0), Vector2.zero);
            Kit.Label(rightCol.transform, "MATCH SETTINGS", 17, FontStyle.Bold, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            rows = new KitList(rightCol.transform, "Rows", 6, CreateRow, (go, i) => BindRow(go, defs[i]));
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));

            Kit.Button(ActionRow, "ADD TO MAP LIST", Kit.Style.Secondary, AddToMapList, 260);
            Kit.Button(ActionRow, "START MATCH", Kit.Style.Primary, () => OnPrimary(), 280);
        }

        public static void BuildHubTabs(RectTransform row, bool match, Action other)
        {
            Kit.Clear(row);
            Kit.Glyph(row, "LB");
            Kit.Tab(row, "MATCH", match, match ? (Action)null : other);
            Kit.Tab(row, "MAP LISTS", !match, match ? other : null);
            Kit.Glyph(row, "RB");
        }

        public override void OnShown()
        {
            EnsureLoaded();
            SubText.text = "Set up a match and play. Your settings are remembered for next time.";
            BuildHubTabs(TabRow, true, () => Kit.Swap(this, MapListsScreen.Instance));
            RefreshMap();
            Rebuild();
            MenuNav.RequestFocus(mapCard);
        }

        void RefreshMap()
        {
            var m = Lookup.Map(CurrentMap);
            try { Kit.SetPicture(mapPic, m != null ? m.GetOrLoadImage() : null); } catch { Kit.SetPicture(mapPic, null); }
            mapName.text = (m != null ? Lookup.MapName(m) : "Choose a map").ToUpperInvariant() + (m != null && Favorites.Contains(m.sceneName) ? "  ★" : "");
            mapInfo.text = Lookup.MapInfo(m);
            Kit.Clear(recentRow);
            foreach (var scene in Recent.Where(s => !string.Equals(s, CurrentMap, StringComparison.OrdinalIgnoreCase) && Lookup.Map(s) != null).Take(3))
            {
                var sc = scene;
                var go = Kit.Child("RF Recent " + scene, recentRow);
                var b = Kit.MakeCard(go, Kit.Card);
                b.onClick.AddListener(() => { CurrentMap = sc; RefreshMap(); Rebuild(); MenuNav.RequestFocus(mapCard); });
                var t = Kit.Label(go.transform, Lookup.MapName(scene), 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = 18;
            }
        }

        // ---------- rows ----------
        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Setting", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 58;
            var b = Kit.MakeCard(go, Kit.Card);
            Kit.Label(go.transform, "", 21, FontStyle.Normal, new Color(0.85f, 0.87f, 0.9f), TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-380, 0)).name = "Label";
            Kit.Label(go.transform, "", 21, FontStyle.Bold, Color.white, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-420, 0), new Vector2(-22, 0)).name = "Value";
            b.onClick.AddListener(() => { var d = DefOf(go); if (d == null) return; if (d.Activate != null) d.Activate(); else if (d.Change != null) { d.Change(1); rows.Refresh(); } });
            go.AddComponent<KitRightClick>().action = () => { var d = DefOf(go); if (d != null && d.Change != null) { d.Change(-1); rows.Refresh(); } };
            return go;
        }

        int lastRow;
        SettingDef DefOf(GameObject go) { int i = rows.IndexOf(go); return i >= 0 ? defs[i] : null; }

        void BindRow(GameObject go, SettingDef d)
        {
            var label = go.transform.Find("Label").GetComponent<Text>();
            var value = go.transform.Find("Value").GetComponent<Text>();
            var img = go.GetComponent<Image>();
            var b = go.GetComponent<Button>();
            go.GetComponent<LayoutElement>().preferredHeight = d.Header ? 52 : 58;
            if (d.Header)
            {
                label.text = d.Label; label.fontSize = 17; label.fontStyle = FontStyle.Bold; label.color = Kit.Dim; label.alignment = TextAnchor.LowerLeft;
                value.text = ""; img.color = new Color(0, 0, 0, 0); b.interactable = false;
                return;
            }
            b.interactable = true; img.color = Kit.Card;
            label.text = d.Label; label.fontSize = 21; label.fontStyle = FontStyle.Normal; label.color = new Color(0.85f, 0.87f, 0.9f); label.alignment = TextAnchor.MiddleLeft;
            string v = d.Value != null ? d.Value() : "";
            value.text = d.Activate != null ? v + "  ›" : d.Change != null ? "‹  " + v + "  ›" : v;
            value.color = d.Overridden ? Kit.Accent : Color.white;
        }

        void Rebuild()
        {
            var focusLabel = DefOf(MenuNav.CurrentFocus)?.Label;
            defs.Clear();
            defs.AddRange(MakeDefs(Current, () => Lookup.Map(CurrentMap), () => { rows.Refresh(); }, () => Rebuild(), "Match"));
            rows.SetCount(defs.Count);
            if (focusLabel != null) { int i = defs.FindIndex(d => d.Label == focusLabel); if (i >= 0) MenuNav.RequestFocus(rows.Row(i)); }
        }

        static string[] LengthLabels()
        {
            var ia = InstantActionConfigMenu.instance;
            var dd = ia != null ? fLength?.GetValue(ia) as TMP_Dropdown : null;
            if (dd != null && dd.options.Count > 0) return dd.options.Select(o => o.text).ToArray();
            return new[] { "Short", "Normal", "Long", "Very long" };
        }

        static int Wrap(int v, int n) => ((v % n) + n) % n;

        // Setting rows for a MatchSettings. Reused by the map list entry editor later.
        public static List<SettingDef> MakeDefs(MatchSettings s, Func<MapEntryData> map, Action refresh, Action rebuild, string context)
        {
            var list = new List<SettingDef>();
            var mode = Lookup.Mode(s.Mode) ?? GameManager.GetDefaultGameMode();
            var cfg = mode.configuration;
            bool scripted = map() != null && map().metaData.hasBuiltInGameMode;

            list.Add(new SettingDef
            {
                Label = "Game mode",
                Value = () => scripted ? "Map's own mode" : mode.name,
                Activate = scripted ? (Action)(() => Toast.Show("This map uses its own game mode")) : () => ModePicker.Show("For: " + context, s.Mode, m =>
                {
                    s.Mode = m.name;
                    if (s.FieldsMode != null && s.FieldsMode != m.name) { s.Fields.Clear(); s.FieldsMode = null; }
                    rebuild();
                }),
            });
            if (cfg == null || cfg.showGameLengthConfig)
            {
                var labels = LengthLabels();
                list.Add(new SettingDef { Label = "Game length", Value = () => labels[Mathf.Clamp(s.Length ?? 1, 0, labels.Length - 1)], Change = d => s.Length = Wrap((s.Length ?? 1) + d, labels.Length), Reset = () => s.Length = null });
            }
            list.Add(new SettingDef
            {
                Label = "Player team",
                Value = () => { int t = s.Team ?? 0; return t < 0 ? "Spectate" : GameManager.instance.GetTeamName(t); },
                Change = d => { int t = s.Team ?? 0; int idx = t < 0 ? 2 : t; idx = Wrap(idx + d, 3); s.Team = idx == 2 ? -1 : idx; },
                Reset = () => s.Team = null,
            });
            if (cfg == null || cfg.showBotCountConfig)
            {
                for (int team = 0; team < 2; team++)
                {
                    int tm = team;
                    Func<int> suggested = () => map() != null ? map().metaData.suggestedBots / 2 : 15;
                    list.Add(new SettingDef
                    {
                        Label = "Bots: " + GameManager.instance.GetTeamName(tm),
                        Value = () => { int? v = tm == 0 ? s.Bots0 : s.Bots1; return v.HasValue ? v.Value.ToString() : "Auto (" + suggested() + ")"; },
                        Change = d =>
                        {
                            int v = (tm == 0 ? s.Bots0 : s.Bots1) ?? suggested();
                            v = Mathf.Clamp(v + d * Instance.Step(), 0, 250);
                            if (tm == 0) s.Bots0 = v; else s.Bots1 = v;
                        },
                        Reset = () => { if (tm == 0) s.Bots0 = null; else s.Bots1 = null; },
                    });
                }
            }
            if (cfg == null || cfg.showRespawnTimeConfig)
                list.Add(new SettingDef { Label = "Respawn time", Value = () => Mathf.RoundToInt(s.Respawn ?? 5f) + " s", Change = d => s.Respawn = Mathf.Clamp(Mathf.RoundToInt(s.Respawn ?? 5f) + d * Instance.Step(), 1, 120), Reset = () => s.Respawn = null });
            bool haunted = mode.name.Equals("haunted", StringComparison.InvariantCultureIgnoreCase);
            list.Add(new SettingDef { Label = "Time of day", Value = () => haunted ? "Night (always)" : (s.Night ?? false) ? "Night" : "Day", Change = haunted ? (Action<int>)null : d => s.Night = !(s.Night ?? false), Reset = () => s.Night = null });
            if (mode.canConfigureFlags)
                list.Add(new SettingDef { Label = "Configure flags", Value = () => (s.Flags ?? false) ? "On" : "Off", Change = d => s.Flags = !(s.Flags ?? false), Reset = () => s.Flags = null });
            if (context == "Match")
                list.Add(new SettingDef
                {
                    Label = "Armies & mutators",
                    Value = () => { var l = PresetLabel(); return l == "DEFAULT" ? "Vanilla" : l; },
                    Activate = () =>
                    {
                        var items = PresetNames().Select(n => new KeyValuePair<string, Action>(n == "DEFAULT" ? "Vanilla" : n, () => { ApplyPreset(n, true); refresh(); })).ToList();
                        items.Add(new KeyValuePair<string, Action>("Edit teams and mutators (game screen)", ClassicSetup));
                        ActionMenu.Show("Armies & mutators preset", items);
                    },
                });

            // The mode's own settings.
            if (cfg != null && !scripted)
            {
                var fields = new List<SortableConfigurationField>();
                Action<IEnumerable<SortableConfigurationField>> add = fs => { if (fs != null) foreach (var f in fs) if (f != null && !string.IsNullOrEmpty(f.displayName)) fields.Add(f); };
                add(cfg.integers); add(cfg.floats); add(cfg.ranges); add(cfg.bools); add(cfg.dropdowns);
                fields = fields.OrderBy(f => f.orderPriority).ToList();
                if (fields.Count > 0) list.Add(new SettingDef { Label = mode.name.ToUpperInvariant() + " SETTINGS", Header = true });
                foreach (var f in fields) { var d = FieldDef(s, mode, f); if (d != null) list.Add(d); }
            }
            return list;
        }

        static SettingDef FieldDef(MatchSettings s, GameModeInfo mode, SortableConfigurationField f)
        {
            Func<string, string> get = key => s.FieldsMode == mode.name && s.Fields.TryGetValue(key, out var v) ? v : null;
            Action<string, string> set = (key, v) =>
            {
                if (s.FieldsMode != mode.name) { s.Fields.Clear(); s.FieldsMode = mode.name; }
                if (v == null) s.Fields.Remove(key); else s.Fields[key] = v;
            };
            if (f is IntegerConfigurationField fi)
            {
                string key = "i:" + f.id;
                Func<int> cur = () => int.TryParse(get(key), NumberStyles.Integer, Inv, out int v) ? v : fi.value;
                return new SettingDef { Label = f.displayName, Value = () => cur().ToString(), Change = d => set(key, Mathf.Max(0, cur() + d * Instance.Step()).ToString(Inv)), Reset = () => set(key, null) };
            }
            if (f is FloatConfigurationField ff)
            {
                string key = "f:" + f.id;
                Func<float> cur = () => float.TryParse(get(key), NumberStyles.Float, Inv, out float v) ? v : ff.value;
                float step = Mathf.Abs(ff.value) >= 10f ? 1f : 0.1f;
                return new SettingDef { Label = f.displayName, Value = () => cur().ToString("0.##", Inv), Change = d => set(key, Mathf.Max(0f, cur() + d * step * Instance.Step()).ToString(Inv)), Reset = () => set(key, null) };
            }
            if (f is RangeConfigurationField fr && fr.value != null)
            {
                string key = "r:" + f.id;
                var data = fr.value;
                Func<float> cur = () => float.TryParse(get(key), NumberStyles.Float, Inv, out float v) ? v : data.value;
                float step = data.wholeNumbers ? 1f : Mathf.Max(0.01f, (data.max - data.min) / 20f);
                return new SettingDef { Label = f.displayName, Value = () => data.wholeNumbers ? Mathf.RoundToInt(cur()).ToString() : cur().ToString("0.##", Inv), Change = d => set(key, Mathf.Clamp(cur() + d * step, data.min, data.max).ToString(Inv)), Reset = () => set(key, null) };
            }
            if (f is BoolConfigurationField fb)
            {
                string key = "b:" + f.id;
                Func<bool> cur = () => { var v = get(key); return v != null ? v == "1" : fb.value; };
                return new SettingDef { Label = f.displayName, Value = () => cur() ? "On" : "Off", Change = d => set(key, cur() ? "0" : "1"), Reset = () => set(key, null) };
            }
            if (f is DropdownConfigurationField fd && fd.value != null && fd.value.labels != null && fd.value.labels.Length > 0)
            {
                string key = "d:" + f.id;
                var labels = fd.value.labels;
                Func<int> cur = () => int.TryParse(get(key), NumberStyles.Integer, Inv, out int v) ? v : fd.value.index;
                return new SettingDef { Label = f.displayName, Value = () => labels[Mathf.Clamp(cur(), 0, labels.Length - 1)], Change = d => set(key, Wrap(cur() + d, labels.Length).ToString(Inv)), Reset = () => set(key, null) };
            }
            return null;
        }

        // Held direction speeds number changes up: 1, then 5, then 10 per step.
        int Step()
        {
            float now = Time.unscaledTime;
            heldSteps = now - lastChange < 0.2f ? heldSteps + 1 : 0;
            lastChange = now;
            return heldSteps > 18 ? 10 : heldSteps > 6 ? 5 : 1;
        }

        // ---------- actions ----------
        void ChooseMap()
        {
            MapBrowser.Show("CHOOSE MAP", "For: Match", false, maps =>
            {
                if (maps.Count == 0) return;
                CurrentMap = maps[0].sceneName;
                RefreshMap(); Rebuild();
                MenuNav.RequestFocus(mapCard);
            });
        }

        void AddToMapList()
        {
            var lists = MapLists.LoadAll();
            var items = new List<KeyValuePair<string, Action>>();
            Action<MapList> add = l =>
            {
                var o = Current.Clone(); o.Preset = null;
                l.Entries.Add(new MapListEntry { Map = CurrentMap, Over = o });
                MapLists.Save(l, lists);
                Toast.Show("Added " + Lookup.MapName(CurrentMap) + " to " + l.Name);
            };
            foreach (var l in lists) { var ll = l; items.Add(new KeyValuePair<string, Action>(l.Name + "  (" + l.Entries.Count + ")", () => add(ll))); }
            items.Add(new KeyValuePair<string, Action>("+ New map list", () =>
            {
                int n = 1; while (lists.Any(x => x.Name == "Map list " + n)) n++;
                var l = new MapList { Name = "Map list " + n }; lists.Add(l); add(l);
            }));
            ActionMenu.Show("Add " + Lookup.MapName(CurrentMap) + " to", items);
        }

        static void ClassicSetup()
        {
            classic = true;
            Kit.CloseAll();
            Toast.Show("Game's Instant Action screen  ·  MODERN SETUP returns");
        }

        public static void StartMatch()
        {
            var map = Lookup.Map(CurrentMap);
            if (map == null) { Toast.Show("Choose a map first"); return; }
            Current.Preset = PresetLabel() == "DEFAULT" ? null : PresetLabel();
            SaveLast();
            PushRecent(map.sceneName);
            Kit.CloseAll();
            Plugin.Log.LogInfo("Match: " + Lookup.MapName(map) + " (" + (Current.Mode ?? "default mode") + ")");
            GameManager.StartLevel(map, Current.Build(map));
        }

        public override bool OnPrimary() { StartMatch(); return true; }
        public override bool OnTab(int dir) { Kit.Swap(this, MapListsScreen.Instance); return true; }
        public override bool OnBack() { LeaveHub(); return true; }

        public static void LeaveHub()
        {
            Kit.CloseAll();
            if (MainMenu.instance != null) MainMenu.instance.GoBack();
        }

        public override bool OnDirection(Vector2 d)
        {
            if (d.x == 0f) return false;
            var def = DefOf(MenuNav.CurrentFocus);
            if (def == null || def.Change == null) return false;
            def.Change(d.x > 0 ? 1 : -1);
            rows.Refresh();
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var def = DefOf(focus);
            if (def != null && pad.Pressed(Btn.X) && def.Reset != null) { def.Reset(); rows.Refresh(); Toast.Show(def.Label + " reset"); }
            if (focus == mapCard && pad.Pressed(Btn.RStick)) { ToggleFavorite(CurrentMap); RefreshMap(); }
            // Y hops between the map side and the settings list, so left/right on a value row never
            // has to double as "go to the map".
            if (pad.Pressed(Btn.Y))
            {
                if (def != null) { lastRow = rows.IndexOf(focus); MenuNav.RequestFocus(mapCard); }
                else rows.Focus(Mathf.Clamp(lastRow, 0, defs.Count - 1));
            }
            if (pad.Pressed(Btn.Back))
                ActionMenu.Show("Match", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Add to map list", AddToMapList),
                    new KeyValuePair<string, Action>("Reset all settings", () => { var m = Current.Mode; Current = new MatchSettings { Mode = m }; Rebuild(); }),
                    new KeyValuePair<string, Action>("Edit teams and mutators (game screen)", ClassicSetup),
                });
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = DefOf(focus);
            if (focus == mapCard) { p.Add(new KeyValuePair<string, string>("A", "Change map")); p.Add(new KeyValuePair<string, string>("R3", "Favorite")); }
            else if (def != null)
            {
                if (def.Change != null) p.Add(new KeyValuePair<string, string>("DLR", "Change"));
                if (def.Activate != null) p.Add(new KeyValuePair<string, string>("A", "Choose"));
                if (def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("Y", def != null ? "Map" : "Settings"));
            p.Add(new KeyValuePair<string, string>("View", "More"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Map Lists"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }

        // ================= opening with Instant Action =================
        static bool classic;
        static bool wasActive;
        static InstantActionConfigMenu modernButtonFor;

        // Quick Play opens Instant Action only to start a match; don't show the hub over it.
        public static void SuppressAutoOpen() { classic = true; }

        public static void UpdateHub()
        {
            var ia = InstantActionConfigMenu.instance;
            bool active = ia != null && ia.isActiveAndEnabled;
            if (!active) { wasActive = false; classic = false; return; }
            if (!Enabled) return;
            EnsureModernButton(ia);
            // Open the hub when Instant Action appears (unless the player chose the game's screen).
            if (!wasActive && !classic && !Kit.AnyOpen) { wasActive = true; Instance.Open(); }
            wasActive = true;
        }

        static void EnsureModernButton(InstantActionConfigMenu ia)
        {
            var btn = MapLists.MenuButton;
            if (btn == null || modernButtonFor == ia) return;
            modernButtonFor = ia;
            var t = btn.GetComponentInChildren<Text>();
            if (t != null) t.text = "MODERN SETUP";
            var b = btn.GetComponent<Button>();
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => { classic = false; Instance.Open(); });
        }
    }

    // Quick Play: a main menu button that relaunches the last match.
    internal static class QuickPlay
    {
        static GameObject button;
        static Text sub;
        static bool pending; static float pendingAt;

        public static void Tick()
        {
            var menu = MainMenu.instance;
            if (menu == null || !MatchScreen.Enabled) { if (button != null) button.SetActive(false); return; }
            var container = menu.transform.Find("Menu Panel/Menu Container");
            if (container != null && button == null) Make(container);
            if (button != null)
            {
                bool show = container != null && container.gameObject.activeInHierarchy && MatchScreen.HasLast && !Kit.AnyOpen;
                if (button.activeSelf != show) button.SetActive(show);
                if (show) PlaceQuickPlay();
                if (show && sub != null && Time.frameCount % 60 == 0) sub.text = MatchScreen.LastSummary();
            }
            // After opening Instant Action (so presets and defaults are loaded), start the remembered match.
            if (pending)
            {
                var ia = InstantActionConfigMenu.instance;
                if (Time.unscaledTime > pendingAt + 10f) pending = false;
                else if (ia != null && ia.isActiveAndEnabled && Time.unscaledTime > pendingAt + 0.5f)
                {
                    pending = false;
                    MatchScreen.EnsureLoaded();
                    MatchScreen.StartMatch();
                }
            }
        }

        static void Make(Transform container)
        {
            var play = container.Find("Play Button") as RectTransform;
            var crt = container as RectTransform;
            if (play == null || crt == null) return;
            button = new GameObject("RF Quick Play", typeof(RectTransform));
            button.layer = container.gameObject.layer;
            button.transform.SetParent(container.parent, false);
            var rt = (RectTransform)button.transform;
            // Fixed size, placed just above the menu buttons. Anchored to a point in the parent so the
            // container's own (stretching) anchors can't blow it up.
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0f);
            float w = (play.rect.width > 10f ? play.rect.width : 437f);
            rt.sizeDelta = new Vector2(w, 92f);
            PlaceQuickPlay();
            var b = Kit.MakeCard(button, Kit.Accent);
            b.onClick.AddListener(Go);
            Kit.Label(button.transform, "QUICK PLAY", 30, FontStyle.Bold, Kit.Dark, TextAnchor.LowerCenter, new Vector2(0, 0.45f), Vector2.one, Vector2.zero, new Vector2(0, -8));
            sub = Kit.Label(button.transform, MatchScreen.LastSummary(), 18, FontStyle.Bold, new Color(0.1f, 0.1f, 0.12f, 0.8f), TextAnchor.UpperCenter, Vector2.zero, new Vector2(1, 0.45f), new Vector2(10, 6), new Vector2(-10, 0));
        }

        // Above the top-most active button of the main menu container, in the parent's space.
        static void PlaceQuickPlay()
        {
            var menu = MainMenu.instance;
            var container = menu != null ? menu.transform.Find("Menu Panel/Menu Container") as RectTransform : null;
            if (container == null || button == null) return;
            var parent = (RectTransform)button.transform.parent;
            float top = float.MinValue, cx = 0f;
            var corners = new Vector3[4];
            foreach (RectTransform c in container)
            {
                if (!c.gameObject.activeInHierarchy) continue;
                c.GetWorldCorners(corners);
                var tl = parent.InverseTransformPoint(corners[1]);
                var br = parent.InverseTransformPoint(corners[3]);
                if (tl.y > top) { top = tl.y; cx = (tl.x + br.x) / 2f; }
            }
            if (top == float.MinValue) return;
            var rt = (RectTransform)button.transform;
            // Parent-local point -> anchoredPosition relative to the parent's centre.
            var centre = parent.rect.center;
            rt.anchoredPosition = new Vector2(cx - centre.x, top - centre.y + 16f);
        }

        static void Go()
        {
            var menu = MainMenu.instance;
            if (menu == null) return;
            pending = true; pendingAt = Time.unscaledTime;
            MatchScreen.SuppressAutoOpen();
            menu.OpenPageIndex(3);
        }
    }
}
