// UX-03b (0.78.2): the Battlefield + Match Settings construction shared by the Match workspace and the rotation
// entry editor (Nick 12 Dec: "share their Battlefield and Match Settings construction wherever possible").
// Two regions on Surface panels (UI Kit 2.0): the D-pad moves between the panels, A enters one, B steps back out,
// LT/RT jump straight to the other (UX-01 Match pilot contract). Battlefield is one button since 27 Dec. Only common rules are listed; the rest are
// on More Match Settings. The builder edits whatever MatchSettings its owner hands it: the standalone draft on
// Match, a temporary entry draft in the editor. It never launches anything.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MatchBuilder
    {
        // What the builder works on (set by the owner before Refresh).
        public Func<MatchSettings> Settings;
        public Func<string> Map;              // scene name; null for the rotation defaults (no map)
        public Action<string> SetMap;
        public Func<string> Context;           // "Standalone match", "Rotation / Edit Match 02"
        public Func<bool> HasMap = () => true;  // false: rotation defaults (no battlefield map)
        public Func<int> EntryIndex;             // UX-03c: the rotation entry being edited (null = the standalone match)
        public Action Changed;                 // any value or map change (owner refreshes its footer)

        public NavRegion[] Regions;
        public GameObject[] Cards;
        GameObject changeMapFace;              // the "CHANGE MAP" button's look; the whole Battlefield panel is the button
        public SettingsPanel Panel;
        public RectTransform SettingsBottom;   // owner's area under the list (buttons, status lines)
        public Text BattleCaption, SettingsCaption;
        Image mapPic;
        GameObject fallback;
        Text mapName, mapSub;
        GameObject[] activeRings;
        readonly KitScreen owner;

        // Left panel width as a share of the body, as the approved board (02/04): about 42 / 58.
        const float Split = 0.42f;

        public MatchBuilder(KitScreen owner) { this.owner = owner; }

        // bottomHeight: room the owner needs under the settings list.
        public void Build(RectTransform body, float bottomHeight)
        {
            float g = Tokens.Metrics.ColumnGap / 2f, pad = Tokens.Space.XL, cap = 40f;

            // ---------- Battlefield ----------
            var left = Kit.Child("Battlefield", body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(Split, 1), Vector2.zero, new Vector2(-g, 0));
            BattleCaption = Kit.Label(left.transform, "BATTLEFIELD", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 32), new Vector2(-pad, -pad));
            // Bottom stack, from the bottom: Change Map (control height), map source, map name.
            float btn = Tokens.Metrics.MinimumControlHeight + 8, subH = 30, nameH = 52, gap = Tokens.Space.M;
            var bwrap = Kit.Child("Change Map", left.transform);
            Kit.Fill(bwrap, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + btn));
            var bh = bwrap.AddComponent<HorizontalLayoutGroup>(); bh.childControlWidth = bh.childControlHeight = true; bh.childForceExpandWidth = bh.childForceExpandHeight = true;
            var cb = Kit.Button(bwrap.transform, "CHANGE MAP", Kit.Style.Secondary, ChooseMap, 0f, IconId.Map, true);
            cb.GetComponent<LayoutElement>().flexibleWidth = 1;
            cb.enabled = false;                    // only its look: see the Battlefield card below
            changeMapFace = cb.gameObject;
            float y = pad + btn + gap;
            mapSub = Kit.Label(left.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, y), new Vector2(-pad, y + subH));
            KitFitLabel.Attach(mapSub);   // metadata line: wraps, then ellipsizes within the panel
            y += subH;
            mapName = Kit.Label(left.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, y), new Vector2(-pad, y + nameH));
            mapName.horizontalOverflow = HorizontalWrapMode.Wrap; mapName.verticalOverflow = VerticalWrapMode.Truncate;
            KitFitLabel.Attach(mapName);   // long names wrap, then ellipsize (shared overflow fitting)
            y += nameH + gap;
            // The art takes the rest: cover-cropped, aspect preserved (Kit.Picture), rounded control corners.
            mapPic = Kit.Picture(left.transform, new Vector2(pad, y), new Vector2(-pad, -pad - cap), Vector2.zero, Vector2.one);
            Kit.ShowWhole(mapPic);
            Kit.Round(mapPic.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
            fallback = Kit.Child("No preview", mapPic.transform.parent);
            Kit.Fill(fallback, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fv = fallback.AddComponent<VerticalLayoutGroup>(); fv.childAlignment = TextAnchor.MiddleCenter; fv.spacing = Tokens.Space.S;
            fv.childControlWidth = fv.childControlHeight = true; fv.childForceExpandWidth = fv.childForceExpandHeight = false;
            Icons.Make(fallback.transform, IconId.Image, Tokens.Metrics.IconSize, Theme.TextSecondary);
            var ft = Kit.Txt(Kit.Child("Text", fallback.transform), "No preview", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter);
            ft.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;

            // ---------- Match Settings ----------
            var right = Kit.Child("Settings", body);
            Kit.Fill(right, new Vector2(Split, 0), new Vector2(1, 1), new Vector2(g, 0), Vector2.zero);
            SettingsCaption = Kit.Label(right.transform, "MATCH SETTINGS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -pad - 32), new Vector2(-pad, -pad));
            Panel = new SettingsPanel(right.transform, true);
            Panel.Direct = true;   // UX-01: A toggles, left/right steps, no edit mode
            Panel.Changed = () => Changed?.Invoke();
            Kit.Fill(Panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(pad, pad + bottomHeight + (bottomHeight > 0 ? gap : 0)), new Vector2(-pad, -pad - cap));
            var bottom = Kit.Child("Bottom", right.transform);
            Kit.Fill(bottom, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + bottomHeight));
            SettingsBottom = (RectTransform)bottom.transform;

            // ---------- regions + panel cards (UX-01 v0.75.4 contract) ----------
            Regions = new[] { Region(left, "BATTLEFIELD", BattleCaption), Region(right, "MATCH SETTINGS", SettingsCaption) };
            var sections = Kit.Child("Sections", body).AddComponent<NavRegion>();
            sections.Title = "SECTIONS";
            Cards = new GameObject[Regions.Length];
            activeRings = new GameObject[Regions.Length];
            for (int i = 0; i < Regions.Length; i++) Cards[i] = SectionCard(Regions[i], sections, i);
            // Battlefield holds one action, so its panel is the button (Nick 27 Dec: "select one or the other"): one press or
            // click anywhere on it opens the map browser, and nothing inside it takes the focus or the mouse.
            Cards[0].GetComponent<KitDepth>().Zoom = mapPic.transform;   // the picture belongs to the panel, not to its card
            Cards[0].AddComponent<KitRightClick>().action = ToggleFavorite;   // = R3
            foreach (var x in left.GetComponentsInChildren<Graphic>(true)) if (x.gameObject != Cards[0]) x.raycastTarget = false;
        }

        static NavRegion Region(GameObject col, string title, Text caption)
        {
            var r = col.AddComponent<NavRegion>();
            r.Title = title; r.Caption = caption;
            return r;
        }

        // A flat Surface panel (radius 12) behind the region: the panel-level focus target. Clicking its empty area
        // enters the region. While the highlight is inside, a neutral outline says which region is current.
        GameObject SectionCard(NavRegion r, NavRegion sections, int i)
        {
            var go = Kit.Child("RF Section " + r.Title, r.transform);
            go.transform.SetAsFirstSibling();
            Kit.Fill(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var b = Kit.MakeCard(go, Theme.Surface);
            Kit.Round(go.GetComponent<Image>(), Kit.Radius.Panel);
            KitHousing.Card(go);
            b.onClick.AddListener(() => { if (i == 0) ChooseMap(); else Enter(i); });
            var link = go.AddComponent<NavRegionLink>(); link.Region = sections; link.BehindContent = true;
            var ring = Kit.Child("Active", go.transform);
            Kit.Fill(ring, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var ri = ring.AddComponent<Image>(); ri.sprite = Kit.RingFor(go, 2f); ri.type = Image.Type.Sliced; ri.color = Kit.CurrentMark; ri.raycastTarget = false;
            activeRings[i] = ring;
            ring.SetActive(false);
            return go;
        }

        // Battlefield is a single target (its card); Match Settings has rows to go into.
        public void Enter(int i) { if (i == 0) { if (HasMap()) MenuNav.RequestFocus(Cards[0]); } else if (i >= 0 && i < Regions.Length) MenuNav.FocusRegion(Regions[i]); }
        public int CardOf(GameObject f) => Cards == null ? -1 : Array.IndexOf(Cards, f);
        public int SectionOf(GameObject f) { int c = CardOf(f); return c >= 0 ? c : Array.IndexOf(Regions, MenuNav.RegionOf(f)); }
        public bool OnCards => CardOf(MenuNav.CurrentFocus) >= 0;
        public bool InSection => Array.IndexOf(Regions, MenuNav.CurrentRegion) >= 0;

        public void CycleRegion(int dir)
        {
            int next = InteractionModel.CycleRegion(SectionOf(MenuNav.CurrentFocus), Regions.Length, dir);
            if (next >= 0) Enter(next);
        }

        // B inside a region: back to its panel. Returns false on the panels (the owner decides what B does there).
        public bool BackToCard()
        {
            int sec = Array.IndexOf(Regions, MenuNav.CurrentRegion);
            if (sec < 0) return false;
            MenuNav.RequestFocus(Cards[sec]);
            return true;
        }

        public void FocusStart() => MenuNav.RequestFocus(Cards[0]);
        public void FocusSettings() { Enter(1); }

        public void Tick()
        {
            var on = MenuNav.CurrentRegion;
            for (int i = 0; i < Regions.Length; i++)
            {
                var r = Regions[i];
                if (r.Caption != null) r.Caption.color = r == on || MenuNav.CurrentFocus == Cards[i] ? Theme.TextPrimary : Theme.TextSecondary;
                if (activeRings[i].activeSelf != (r == on)) activeRings[i].SetActive(r == on);
            }
        }

        // ---------- content ----------
        public void Refresh() { RefreshMap(); Rebuild(); }

        public void RefreshMap()
        {
            bool has = HasMap();
            var m = has ? Lookup.Map(Map()) : null;
            Sprite art = null;
            try { art = m != null ? m.GetOrLoadImage() : null; } catch { }
            Kit.SetPicture(mapPic, art); Kit.FillFrame(mapPic, OwnMaps.Is(m));
            KitBackdrop.Show(art);
            fallback.SetActive(art == null);
            if (!has)
            {
                mapName.text = "Rotation defaults";
                mapSub.text = "Used by maps added with Add Maps";
            }
            else
            {
                mapName.text = m != null ? Lookup.MapName(m) + (MatchScreen.Favorites.Contains(m.sceneName) ? "  ★" : "") : Map() != null ? Lookup.MapName(Map()) : "Choose a map";
                mapSub.text = m == null ? (Map() != null ? "Not installed" : "") : MapSource(m);
            }
            changeMapFace.SetActive(has);
            Cards[0].GetComponent<Button>().interactable = has;    // rotation defaults: nothing to pick here
        }

        // Only what the content says: the game's own flag for official content (nothing inferred from the name).
        static string MapSource(MapEntryData m)
        {
            try
            {
                return MapQuery.BattlefieldLine(MapGrid.FactsFor(m, 0, null));   // UX-03c: real metadata (Nick 12 Dec)
            }
            catch { return ""; }
        }

        public void Rebuild()
        {
            var s = Settings();
            Func<MapEntryData> map = () => HasMap() ? Lookup.Map(Map()) : null;
            var defs = MatchScreen.MakeDefs(s, map, () => Panel.Refresh(), () => { Rebuild(); Changed?.Invoke(); }, Context(), null, 1);
            var more = MatchScreen.MoreRow(s, map, OpenMore);
            if (MatchScreen.MakeDefs(s, map, null, null, "", null, 2).Any(d => !d.Header)) defs.Add(more);
            Panel.Set(defs);
        }

        void OpenMore()
        {
            var s = Settings();
            MoreMatchSettings.Show(Context(), s, () => HasMap() ? Lookup.Map(Map()) : null, () => { Rebuild(); Changed?.Invoke(); });
        }

        void ChooseMap()
        {
            if (!HasMap()) return;
            var caller = EntryIndex != null ? BrowserCaller.Entry : BrowserCaller.Standalone;
            MapBrowser.ShowFor(caller, EntryIndex != null ? EntryIndex() : -1, maps =>
            {
                if (maps.Count == 0) return;
                SetMap(maps[0].sceneName);
                Refresh(); Changed?.Invoke();
                MenuNav.RequestFocus(Cards[0]);
            }, Map(), () => MenuNav.RequestFocus(Cards[0]));
        }

        public void ToggleFavorite()
        {
            var m = HasMap() ? Map() : null;
            if (m == null || Lookup.Map(m) == null) return;
            MatchScreen.ToggleFavorite(m);
            RefreshMap();
            Toast.Show(MatchScreen.Favorites.Contains(m) ? "Added to favorites" : "Removed from favorites");
        }

        // ---------- input ----------
        // Region shortcuts, X reset, R3 favorite. Returns true when the press was used.
        public bool OnInput(Gamepad pad, GameObject focus)
        {
            int rs = UiInput.RegionStep(pad);
            if (rs != 0) { CycleRegion(rs); return true; }
            var def = Panel.DefOf(focus);
            if (def != null && pad.Pressed(Btn.X) && def.Reset != null) { def.Reset(); Rebuild(); Changed?.Invoke(); Toast.Show(def.Label + " reset"); return true; }
            if (pad.Pressed(Btn.RStick) && CardOf(focus) == 0) { ToggleFavorite(); return true; }
            return false;
        }

        public bool OnDirection(Vector2 d) => Panel.Direction(MenuNav.CurrentFocus, d);

        // Prompts for the focused item inside the regions. Returns false when the focus isn't in them.
        public bool Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (CardOf(focus) == 0) { p.Add(new KeyValuePair<string, string>("A", "Change map")); p.Add(new KeyValuePair<string, string>("R3", "Favorite")); return true; }
            if (CardOf(focus) > 0) { p.Add(new KeyValuePair<string, string>("A", "Open")); return true; }
            var def = Panel.DefOf(focus);
            if (def != null)
            {
                Panel.AddPrompts(p, def);
                if (def.Reset != null && !def.Header) p.Add(new KeyValuePair<string, string>("X", "Reset"));
                return true;
            }
            return false;
        }
    }

    // UX-03b: More Match Settings, a nested screen over Match or the entry editor (B returns). It edits the same
    // MatchSettings as its opener, live, and never launches. Rows that differ from the default say so.
    internal class MoreMatchSettings : KitScreen
    {
        public static readonly MoreMatchSettings Instance = new MoreMatchSettings();
        SettingsPanel panel;
        List<SettingDef> all = new List<SettingDef>();      // with the rows of a closed group
        MatchSettings s;
        Func<MapEntryData> map;
        Action onDone;
        Func<string, bool> groups;      // only the rows under these headings ("" = before the first); null = all
        Func<string> line;              // the line under the title then

        protected override void Build()
        {
            var col = Kit.Child("Rules", Body);
            Kit.Fill(col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            KitHousing.Round(col);
            float pad = Tokens.Space.XL;
            panel = new SettingsPanel(col.transform, true);
            panel.Direct = true;
            panel.Changed = () => onDone?.Invoke();
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => Close(), 220);
        }

        public static void Show(string context, MatchSettings s, Func<MapEntryData> map, Action onDone, string title = "MORE MATCH SETTINGS", Func<string, bool> groups = null, Func<string> line = null)
        {
            var i = Instance;
            i.s = s; i.map = map; i.onDone = onDone; i.groups = groups; i.line = line;
            i.Open();
            i.TitleText.text = title;
            Kit.Clear(i.TabRow);
            i.Rebuild();
            i.panel.Rows.Focus(i.FirstRow());
        }

        void Rebuild()
        {
            var defs = MatchScreen.MakeDefs(s, map, () => panel.Refresh(), () => { Rebuild(); onDone?.Invoke(); }, "", null, 2);
            if (groups != null) { bool on = groups(""); defs = defs.Where(d => { if (d.Header) on = groups(d.Label); return on; }).ToList(); }
            all = defs;
            panel.Set(defs.Where(d => !d.Hidden));
            var rows = defs.Where(d => !d.Header).ToList();
            var m = map();
            var mode = Lookup.Mode(OwnMaps.Mode(m, s.Mode)) ?? GameManager.GetDefaultGameMode();
            string modeName = m != null && m.metaData.hasBuiltInGameMode ? "Map's own mode" : mode != null ? mode.name : "";
            SubText.text = line != null ? line() : WorkspaceModel.MoreSummary(modeName, rows.Count, rows.Count(d => d.Differs != null && d.Differs()));   // the footer names the reset key for the active device (0.78.5 showed "X" beside a Del prompt)
        }

        int FirstRow() { for (int k = 0; k < panel.Defs.Count; k++) if (!panel.Defs[k].Header) return k; return 0; }

        // Capture tour (SO-01b): focus a row by its label so the shot shows it (scrolls the list).
        public static void FocusLabel(string label)
        {
            var i = Instance;
            if (i.panel == null) return;
            for (int k = 0; k < i.panel.Defs.Count; k++) if (!i.panel.Defs[k].Header && i.panel.Defs[k].Label == label) { i.panel.Rows.Focus(k); return; }
        }

        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var def = panel.DefOf(focus);
            if (def != null && pad.Pressed(Btn.X) && def.Reset != null) { def.Reset(); Rebuild(); onDone?.Invoke(); Toast.Show(def.Label + " reset to default"); return true; }
            return false;
        }

        public override void Tick()
        {
            // Keep the summary line current after left/right changes.
            if (Time.frameCount % 15 == 0 && s != null)
            {
                var rows = all.Where(d => !d.Header).ToList();
                int changed = rows.Count(d => d.Differs != null && d.Differs());
                var m = map();
                var mode = Lookup.Mode(OwnMaps.Mode(m, s.Mode)) ?? GameManager.GetDefaultGameMode();
                string modeName = m != null && m.metaData.hasBuiltInGameMode ? "Map's own mode" : mode != null ? mode.name : "";
                string t = line != null ? line() : WorkspaceModel.MoreSummary(modeName, rows.Count, changed);   // the footer names the reset key for the active device (0.78.5 showed "X" beside a Del prompt)
                if (SubText.text != t) { SubText.text = t; panel.Refresh(); }
            }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = panel.DefOf(focus);
            if (def != null) { panel.AddPrompts(p, def); if (def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset")); }
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
