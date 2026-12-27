// MODS section of CONTENT (v0.65.0, board Mods 1). Replaces the route to the game's reskinned mod page.
// One row per mod the game lists (ModManager.mods, minus the ones it hides): icon, where it comes from, what it
// adds, On (confirmed selection) / Off / Problem / Downloading. A turns a mod on or off with the game's own
// ToggleEnabled (saved in PlayerPrefs the same way). X search, Y sort & filter, LT/RT ALL / ON / OFF / PROBLEMS,
// View: more. Counts only come from what the game knows; nothing is guessed for mods that aren't loaded.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class ModsView
    {
        public GameObject Root, Details;
        readonly KitScreen owner;
        KitList list;
        Text searchLabel, filterLabel, countLine, emptyTitle, emptyHint, dName, dRows, dDesc;
        RawImage dIcon;
        RectTransform chipRow;
        GameObject empty;
        readonly List<ModRow> all = new List<ModRow>();
        List<ModRow> shown = new List<ModRow>();
        readonly Dictionary<ModRow, ModInformation> mods = new Dictionary<ModRow, ModInformation>();
        string search = "";
        int chip;
        bool refocus;
        ModRow shownDetail;
        GameObject main, bar;
        Text barTitle;

        // v0.65.3 (board Mods 2): mods turned on/off since content last loaded. Static: kept between visits.
        public static readonly ModChanges Changes = new ModChanges();
        static int epoch, seenEpoch;
        const float BarH = 76f;   // two text lines + the button (no bar-height token)
        public static void ContentReloaded() { Changes.Clear(); epoch++; }

        static ConfigEntry<string> saved;
        static ModFilter filter;
        static ModFilter Filter { get { if (filter == null) filter = ModFilter.Read(saved != null ? saved.Value : ""); return filter; } }
        public static void Bind(ConfigFile c) { saved = c.Bind("Game", "ModFilters", "", "MODS sort and filters (Y in Content > Mods)."); }

        public ModsView(KitScreen owner, Transform body, float left, float detailsW, float gap)
        {
            this.owner = owner;
            Root = Kit.Child("Mods", body);
            Kit.Fill(Root, new Vector2(0, 0), new Vector2(1, 1), new Vector2(left, 0), new Vector2(-(detailsW + gap), 0));
            BuildBar();
            main = Kit.Child("Main", Root.transform);
            Kit.Fill(main, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bar = Kit.Child("Toolbar", main.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero);
            var hl = bar.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true; hl.childAlignment = TextAnchor.MiddleLeft;
            searchLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Mod Search", "X", 320, OpenSearch);
            filterLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Mod Filters", "Y", 400, OpenFilters);
            var cr = Kit.Child("Chips", main.transform);
            Kit.Fill(cr, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -100), new Vector2(0, -58));
            var chl = cr.AddComponent<HorizontalLayoutGroup>(); chl.spacing = 4; chl.childControlWidth = true; chl.childControlHeight = true; chl.childForceExpandWidth = false; chl.childForceExpandHeight = true; chl.childAlignment = TextAnchor.MiddleLeft;
            chipRow = (RectTransform)cr.transform;
            countLine = Kit.Label(main.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -136), new Vector2(0, -106));
            countLine.supportRichText = true;
            var panel = Kit.Child("List Panel", main.transform);
            Kit.Fill(panel, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -156));
            KitHousing.Round(panel);
            list = new KitList(main.transform, "Rows", Tokens.Metrics.CardGap, CreateRow, BindRow);
            Kit.Fill(list.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -156 - KitHousing.Pad));
            empty = Kit.Child("Empty", main.transform);
            Kit.Fill(empty, new Vector2(0, 1), new Vector2(1, 1), new Vector2(KitHousing.Pad, -318), new Vector2(-KitHousing.Pad, -156 - KitHousing.Pad));
            Kit.Img(empty, Theme.Surface, true);
            emptyTitle = Kit.Label(empty.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(24, 0), new Vector2(-24, -12));
            emptyHint = Kit.Label(empty.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(24, 12), new Vector2(-24, -4));
            emptyHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            empty.SetActive(false);

            Details = Kit.Child("Mod Details", body);
            Kit.Fill(Details, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-detailsW, 0), Vector2.zero);
            KitHousing.Round(Details);
            var ib = Kit.Child("Icon", Details.transform);
            Kit.Fill(ib, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -220), Vector2.zero);
            Kit.Img(ib, Theme.Thumbnail, true);
            ib.AddComponent<RectMask2D>();
            var ii = Kit.Child("Image", ib.transform);
            Kit.Fill(ii, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dIcon = ii.AddComponent<RawImage>(); dIcon.raycastTarget = false;
            var fit = ii.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 1f;   // mod icons are square previews
            dName = Kit.Label(Details.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -290), new Vector2(-24, -236));
            dName.horizontalOverflow = HorizontalWrapMode.Wrap; dName.resizeTextForBestFit = true; dName.resizeTextMinSize = TS.ItemTitle; dName.resizeTextMaxSize = TitleFont.Size(TS.Heading);
            dName.verticalOverflow = VerticalWrapMode.Truncate;   // best fit only shrinks when it may not overflow (0.80.0: long names ran into Source)
            dRows = Kit.Label(Details.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -460), new Vector2(-24, -300));
            dRows.supportRichText = true; dRows.lineSpacing = 1.4f; dRows.horizontalOverflow = HorizontalWrapMode.Wrap;
            dDesc = Kit.Label(Details.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(24, 24), new Vector2(-24, -470));
            dDesc.horizontalOverflow = HorizontalWrapMode.Wrap; dDesc.verticalOverflow = VerticalWrapMode.Truncate; dDesc.lineSpacing = 1.25f;
            SetActive(false);
        }

        // "N changes need a content reload" over the list: Warning stripe (spec: Warning = needs attention),
        // RELOAD CONTENT primary button (Menu does the same).
        void BuildBar()
        {
            bar = Kit.Child("Reload Bar", Root.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -BarH), Vector2.zero);
            Kit.Img(bar, Theme.Surface, true);
            var stripe = Kit.Child("Stripe", bar.transform);
            Kit.Fill(stripe, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0));
            Kit.Img(stripe, Theme.Warning, false);
            barTitle = Kit.Label(bar.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(20, 0), new Vector2(-280, -8));
            var hint = Kit.Label(bar.transform, ModChanges.BarHint, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(20, 8), new Vector2(-280, -2));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            var bh = Kit.Child("Button", bar.transform);
            Kit.Fill(bh, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-264, -24), new Vector2(-14, 24));
            var b = Kit.Button(bh.transform, "RELOAD CONTENT", Kit.Style.Primary, ReloadContent, 240);
            b.gameObject.name = "RF Mods Reload";
            Kit.Fill(b.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bar.SetActive(false);
        }

        void UpdateBar()
        {
            int n = Changes.Count;
            bool on = n > 0;
            if (bar.activeSelf != on) bar.SetActive(on);
            barTitle.text = ModChanges.BarTitle(n);
            ((RectTransform)main.transform).offsetMax = new Vector2(0, on ? -(BarH + Tokens.Metrics.CardGap) : 0);
        }

        public void SetActive(bool on) { Root.SetActive(on); Details.SetActive(on); }
        public bool Active => Root.activeSelf;

        // ---------- data ----------
        public void Load(bool resetSearch)
        {
            if (resetSearch) search = "";
            all.Clear(); mods.Clear(); shownDetail = null; seenEpoch = epoch;
            var mm = ModManager.instance;
            if (mm == null || mm.mods == null) { Rebuild(true); return; }
            // What each loaded mod adds, counted from the game's own content lists.
            var weapons = new Dictionary<ModInformation, int>(); var vehicles = new Dictionary<ModInformation, int>();
            var skins = new Dictionary<ModInformation, int>(); var mutators = new Dictionary<ModInformation, int>();
            Action<Dictionary<ModInformation, int>, ModInformation> add = (d, m) => { if (m == null) return; d.TryGetValue(m, out var n); d[m] = n + 1; };
            try { if (WeaponManager.instance != null) foreach (var w in WeaponManager.instance.allWeapons) if (w != null && !w.hidden) add(weapons, w.sourceMod); } catch { }
            try { foreach (var p in ModManager.AllVehiclePrefabs()) add(vehicles, ModManager.GetVehiclePrefabSourceMod(p)); } catch { }
            try { foreach (var p in ModManager.AllTurretPrefabs()) add(vehicles, ModManager.GetVehiclePrefabSourceMod(p)); } catch { }
            try { if (mm.actorSkins != null) foreach (var s in mm.actorSkins) if (s != null) add(skins, s.sourceMod); } catch { }
            try { if (mm.loadedMutators != null) foreach (var m in mm.loadedMutators) if (m != null) add(mutators, m.sourceMod); } catch { }
            int order = 0;
            foreach (var m in mm.mods)
            {
                if (m == null || m.hideInModList || m.isOfficialContent) continue;
                var r = new ModRow { Name = string.IsNullOrEmpty(m.title) ? "Untitled mod" : m.title, Desc = m.description ?? "", Order = order++ };
                try
                {
                    r.Workshop = m.IsWorkshopItem();
                    r.Key = r.Workshop ? "W" + WorkshopId(m) : "S" + m.title;   // as the game's EnableWMod_ / EnableSMod_ keys
                    r.On = m.enabled;
                    r.Error = m.contentError;
                    r.Downloading = m.IsDownloadingContent();
                    r.Loaded = m.IsActive() && (weapons.ContainsKey(m) || vehicles.ContainsKey(m) || skins.ContainsKey(m) || mutators.ContainsKey(m));
                    if (m.content != null) { r.Maps = m.content.GetPlayableMaps().Count; r.GameContent = m.content.HasGameContent(); }
                    weapons.TryGetValue(m, out r.Weapons); vehicles.TryGetValue(m, out r.Vehicles);
                    skins.TryGetValue(m, out r.Skins); mutators.TryGetValue(m, out r.Mutators);
                    r.Campaigns = m.campaignContentMods != null ? m.campaignContentMods.Count : 0;
                    if (m.fileCreatedTime > System.DateTime.MinValue && m.fileCreatedTime.Year > 2000) r.Added = m.fileCreatedTime;
                }
                catch (Exception e) { Plugin.Log.LogWarning("Mods: " + r.Name + ": " + e.Message); }
                all.Add(r); mods[r] = m;
            }
            Rebuild(true);
        }

        void Rebuild(bool focusFirst)
        {
            UpdateBar();
            var keep = Focused();
            shown = ModFind.Apply(all, search, chip, Filter);
            list.SetCount(shown.Count);
            searchLabel.text = search.Length == 0 ? MapGrid.Dim("Search mods") : "Search: " + search;
            int n = Filter.Count;
            filterLabel.text = MapGrid.Dim("Sort") + "  <b>" + ModFind.SortName(Filter.Sort) + "</b>  " + MapGrid.Dim("·  Filters") + (n > 0 ? "  <b>" + n + "</b>" : "");
            Kit.Clear(chipRow);
            Kit.Glyph(chipRow, "LT");
            for (int i = 0; i < ModFind.Chips.Length; i++) { int idx = i; Kit.Tab(chipRow, ModFind.Chips[i], i == chip, () => SetChip(idx)); }
            Kit.Glyph(chipRow, "RT");
            string active = ModFind.ActiveLine(search, chip, Filter);
            countLine.text = ModFind.CountLine(shown.Count, all, active.Length > 0 ? Theme.Rich(Tokens.Colors.TextPrimary) + active + "</color>" : "");
            empty.SetActive(shown.Count == 0);
            emptyTitle.text = ModFind.EmptyTitle(all); emptyHint.text = ModFind.EmptyHint(all);
            shownDetail = null;
            if (shown.Count == 0) ShowDetail(null);
            if (Kit.Top != owner) { refocus = true; return; }
            int i2 = keep != null && !focusFirst ? shown.IndexOf(keep) : -1;
            if (shown.Count > 0) list.Focus(Math.Max(0, i2));
        }

        ModRow Focused() { int i = list.IndexOf(MenuNav.CurrentFocus); return i >= 0 && i < shown.Count ? shown[i] : null; }
        public bool Owns(GameObject focus) => list.IndexOf(focus) >= 0;
        public GameObject FirstRow() { list.Focus(0); return MenuNav.CurrentFocus; }

        // Dev capture tour: focus the shown mod with the longest name (long-name detail check, UX-03e).
        internal void FocusLongestName()
        {
            int best = -1;
            for (int i = 0; i < shown.Count; i++) if (best < 0 || shown[i].Name.Length > shown[best].Name.Length) best = i;
            if (best >= 0) list.Focus(best);
        }

        // ---------- rows ----------
        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Mod", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 76;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var ic = Kit.Child("Icon", go.transform);
            Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -26), new Vector2(64, 26));
            Kit.Img(ic, Theme.Thumbnail, true);
            var raw = Kit.Child("Image", ic.transform);
            Kit.Fill(raw, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            raw.AddComponent<RawImage>().raycastTarget = false;
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(80, 0), new Vector2(-220, -6)).name = "Name";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(80, 6), new Vector2(-220, -2)).name = "Sub";
            var pill = Kit.Child("Pill", go.transform);
            Kit.Fill(pill, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-206, -15), new Vector2(-56, 15));
            Kit.Img(pill, Theme.Thumbnail, true);
            Kit.Label(pill.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).name = "T";
            b.onClick.AddListener(() => { int i = list.IndexOf(go); if (i >= 0 && i < shown.Count) Toggle(shown[i]); });
            go.AddComponent<KitRightClick>().action = () => { int i = list.IndexOf(go); if (i >= 0 && i < shown.Count) More(shown[i]); };
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var r = shown[i];
            mods.TryGetValue(r, out var m);
            var name = go.transform.Find("Name").GetComponent<Text>();
            name.text = r.Name;
            name.color = r.On || r.Error ? Theme.TextPrimary : Theme.TextSecondary;
            var sub = go.transform.Find("Sub").GetComponent<Text>();
            sub.supportRichText = true;
            sub.text = ModFind.Line(r) + (Changes.Has(r.Key) ? "   " + Theme.Rich(Tokens.Colors.Warning) + ModChanges.RowTag + "</color>" : "");
            var raw = go.transform.Find("Icon/Image").GetComponent<RawImage>();
            Texture2D tex = null; try { tex = m != null ? m.iconTexture : null; } catch { }
            raw.texture = tex; raw.color = tex == null ? Theme.White(0f) : (r.On ? Theme.White() : Theme.White(0.45f));
            string st = ModFind.State(r);
            var pill = go.transform.Find("Pill");
            pill.GetComponent<Image>().color = st == "PROBLEM" ? Theme.Warning : Theme.Thumbnail;
            var t = pill.Find("T").GetComponent<Text>();
            t.text = st; t.color = st == "PROBLEM" ? Theme.OnAccent : st == "ON" ? Theme.TextPrimary : Theme.TextSecondary;
            Selection.Mark(go, st == "ON", Theme.Interactive);   // on = confirmed selection (spec 6.1.1)
        }

        // ---------- actions ----------
        void Toggle(ModRow r)
        {
            if (!mods.TryGetValue(r, out var m) || r.Downloading) return;
            try { m.ToggleEnabled(); } catch (Exception e) { Plugin.Log.LogWarning("Toggle mod: " + e.Message); Toast.Show("Couldn't change " + r.Name); return; }
            r.On = m.enabled;
            // Game content (weapons, vehicles, skins, mutators) only changes when content reloads: the bar says so.
            // Mods that aren't loaded yet but have game content also count (r.GameContent comes from their files).
            Changes.Toggle(r.Key, r.GameContent || r.Loaded);
            UpdateBar();
            list.Refresh();
            shownDetail = null;
            countLine.text = ModFind.CountLine(shown.Count, all, ModFind.ActiveLine(search, chip, Filter));
            Toast.Show(r.Name + (r.On ? " on" : " off"));
        }

        void More(ModRow r)
        {
            mods.TryGetValue(r, out var m);
            var items = new List<KeyValuePair<string, Action>>();
            if (!r.Downloading) items.Add(new KeyValuePair<string, Action>(ModFind.Action(r), () => Toggle(r)));
            if (m != null && r.Workshop) items.Add(new KeyValuePair<string, Action>("Open Workshop page", () => OpenWorkshop(m)));
            items.Add(new KeyValuePair<string, Action>("Reload content now", ReloadContent));
            if (search.Length > 0 || chip > 0 || Filter.Count > 0) items.Add(new KeyValuePair<string, Action>("Clear search and filters", ClearAll));
            ActionMenu.Show(r.Name, items);
        }

        static void OpenWorkshop(ModInformation m)
        {
            string url = "http://steamcommunity.com/sharedfiles/filedetails/?id=" + WorkshopId(m);   // the game's ModPanel link
            try { if (GameManager.IsConnectedToSteam()) GameManager.instance.steamworks.OpenUrl(url); else Application.OpenURL(url); }
            catch { Application.OpenURL(url); }
        }

        // workshopItemId is a Steamworks struct; read its number by reflection so the build needs no Steamworks reference.
        static readonly System.Reflection.FieldInfo fWorkshopId = HarmonyLib.AccessTools.Field(typeof(ModInformation), "workshopItemId");
        public static ulong WorkshopId(ModInformation m)
        {
            try
            {
                object id = fWorkshopId != null ? fWorkshopId.GetValue(m) : null;
                var f = id != null ? id.GetType().GetField("m_PublishedFileId") : null;
                return f != null ? (ulong)f.GetValue(id) : 0UL;
            }
            catch { return 0UL; }
        }

        // The game's ModPage.ReloadModContentButtonPressed path; Startup shows the RELOADING screen (v0.62.2).
        public static void ReloadContent()
        {
            try { ModManager.instance.ReloadModContent(); } catch (Exception e) { Plugin.Log.LogWarning("Reload content: " + e.Message); Toast.Show("Couldn't reload content"); }
        }

        void OpenSearch() { RenameBox.Show("Search mods", search, s => { search = (s ?? "").Trim(); Rebuild(false); }, 30, s => { search = s ?? ""; Rebuild(false); }); }

        void OpenFilters()
        {
            FilterPanel.Show(FilterDefs, () => { if (saved != null) saved.Value = Filter.Write(); Rebuild(false); }, ClearAll,
                () => shown.Count == all.Count ? all.Count + " mods" : shown.Count + " of " + all.Count + " mods");
        }

        void ClearAll()
        {
            search = ""; chip = 0; filter = new ModFilter();
            if (saved != null) saved.Value = "";
            Toast.Show("Search and filters cleared");
            Rebuild(true);
        }

        static SettingDef Header(string t) => new SettingDef { Label = t, Header = true };

        List<SettingDef> FilterDefs()
        {
            var f = Filter;
            var sorts = (ModSort[])Enum.GetValues(typeof(ModSort));
            return new List<SettingDef>
            {
                Header("SORT"),
                new SettingDef { Label = "Sort by", Value = () => ModFind.SortName(f.Sort), Change = x => { int i = Array.IndexOf(sorts, f.Sort); f.Sort = sorts[((i + x) % sorts.Length + sorts.Length) % sorts.Length]; }, Reset = () => f.Sort = ModSort.Name, IsOverridden = () => f.Sort != ModSort.Name },
                Header("FILTERS"),
                new SettingDef { Label = "Source", Value = () => ModFind.SourceName(f.Source), Change = x => f.Source = FindText.Step(ModFind.Sources, f.Source, x), Reset = () => f.Source = "", IsOverridden = () => f.Source != "" },
                new SettingDef { Label = "Adds", Value = () => ModFind.AddsName(f.Adds), Change = x => f.Adds = FindText.Step(ModFind.AddsChoices, f.Adds, x), Reset = () => f.Adds = "", IsOverridden = () => f.Adds != "" },
            };
        }

        void SetChip(int c) { chip = ((c % ModFind.Chips.Length) + ModFind.Chips.Length) % ModFind.Chips.Length; Rebuild(true); }

        // ---------- details ----------
        void ShowDetail(ModRow r)
        {
            mods.TryGetValue(r ?? new ModRow(), out var m);
            Texture2D tex = null; try { tex = m != null ? m.iconTexture : null; } catch { }
            dIcon.texture = tex; dIcon.color = tex == null ? Theme.White(0f) : Theme.White();
            if (r == null) { dName.text = ""; dRows.text = ""; dDesc.text = ""; return; }
            dName.text = r.Name;
            string sec = Theme.Rich(Tokens.Colors.TextSecondary);
            string c = ModFind.Contents(r);
            dRows.text = sec + "Source</color>   " + (r.Workshop ? "Steam Workshop" : "Local mod") + "\n"
                + sec + "Status</color>   " + ModChanges.Status(r, Changes.Has(r.Key)) + "\n"
                + sec + "Contains</color>   " + (c.Length > 0 ? c : r.GameContent ? "Shown after it's loaded" : "Nothing the game lists")
                + (r.Added.HasValue ? "\n" + sec + "Added</color>   " + ModFind.Date(r.Added.Value) : "");
            dDesc.text = r.Error ? "The game couldn't load this mod's content. It may need a newer game version, or its files may be damaged. Unsubscribing and subscribing again on the Workshop re-downloads it.\n\n" + r.Desc : r.Desc;
        }

        // ---------- screen hooks (ModsTab forwards these) ----------
        public bool OnInput(Gamepad pad, GameObject focus, ref bool ltWas, ref bool rtWas)
        {
            bool lt = pad.LTHeld, rt = pad.RTHeld;
            if (lt && !ltWas) SetChip(chip - 1);
            if (rt && !rtWas) SetChip(chip + 1);
            ltWas = lt; rtWas = rt;
            if (pad.Pressed(Btn.X)) { OpenSearch(); return true; }
            if (pad.Pressed(Btn.Y)) { OpenFilters(); return true; }
            if (pad.Pressed(Btn.Back))
            {
                var r = Focused();
                if (r != null) More(r);
                else if (shown.Count == 0 && all.Count > 0) ClearAll();
                return true;
            }
            return false;
        }

        public void Tick()
        {
            if (seenEpoch != epoch && !Startup.Showing) { Load(false); return; }   // content reloaded: fresh counts, bar gone
            if (Kit.Top == owner && !UiInput.Typing && Input.GetKeyDown(KeyCode.Q)) SetChip(chip - 1);
            else if (Kit.Top == owner && !UiInput.Typing && Input.GetKeyDown(KeyCode.E)) SetChip(chip + 1);
            if (refocus && Kit.Top == owner) { refocus = false; if (shown.Count > 0) list.Focus(0); }
            var r = Focused();
            if (r != null && r != shownDetail) { shownDetail = r; ShowDetail(r); }
        }

        public void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var r = Focused();
            if (r != null) p.Add(new KeyValuePair<string, string>("A", ModFind.Action(r)));
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("X", "Search"));
            p.Add(new KeyValuePair<string, string>("Y", "Sort & filter"));
            p.Add(new KeyValuePair<string, string>("LT RT", "Show"));
            if (r != null) p.Add(new KeyValuePair<string, string>("View", "More"));
            else if (shown.Count == 0 && all.Count > 0) p.Add(new KeyValuePair<string, string>("View", "Clear all"));
            if (Changes.Count > 0) p.Add(new KeyValuePair<string, string>("Start", "Reload content"));
        }

        // Leaving MODS with changes waiting asks once (board Mods 2): Reload now / Later. then runs after either.
        public static bool AskReload(Action then)
        {
            if (!Changes.ShouldAsk) return false;
            Changes.Asked = true;
            int n = Changes.Count;
            ActionMenu.Show(ModChanges.AskTitle, ModChanges.AskText(n), new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(ModChanges.ReloadNow, () => { if (then != null) then(); ReloadContent(); }),
                new KeyValuePair<string, Action>(ModChanges.Later, () => { if (then != null) then(); }),
            });
            return true;
        }

        // ModsTab closed (B, LB/RB, a tab click): ask over the next screen.
        static bool askNext;
        public static void AskAfterLeave() { if (Changes.ShouldAsk) askNext = true; }
        public static void TickGlobal()
        {
            if (!askNext) return;
            askNext = false;
            bool ingame = false;
            try { ingame = GameManager.instance != null && GameManager.IsIngame(out _); } catch { }
            if (Kit.Top == null || ingame || Startup.Showing) return;   // started a match: Later (the game's behavior)
            AskReload(null);
        }
    }
}
