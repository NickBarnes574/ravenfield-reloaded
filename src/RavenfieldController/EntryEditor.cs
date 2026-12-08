// Map list editor for one map's settings, or for the list's defaults. Settings come in layers:
// list defaults (the list's own complete settings, see MapListModel.cs) -> this map. A map's rows show
// the list's value unless the map sets one (accent dot + accent value); X puts a row back. LB/RB step through
// the list's maps without leaving. Every change saves straight away.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class EntryEditor : KitScreen
    {
        public static readonly EntryEditor Instance = new EntryEditor();

        MapList list;
        MapListEntry entry;     // null = editing the list defaults
        Action onChanged;
        SettingsPanel panel;
        GameObject card;
        Image pic;
        Text mapName, info, layers, cardHint;
        int lastRow;

        protected override void Build()
        {
            var leftCol = Kit.Child("Left", Body);
            Kit.Fill(leftCol, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(760, 0));
            card = Kit.Child("RF Entry Card", leftCol.transform);
            Kit.Fill(card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -400), Vector2.zero);
            var b = Kit.MakeCard(card, Theme.Interactive);
            b.onClick.AddListener(CardClicked);
            pic = Kit.Picture(card.transform, new Vector2(6, 6), new Vector2(-6, -6), Vector2.zero, Vector2.one);
            var strip = Kit.Child("Strip", card.transform);
            Kit.Fill(strip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(6, 6), new Vector2(-6, 86));
            Kit.Img(strip, Theme.Surface, false);
            mapName = Kit.Label(strip.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-260, 0));
            cardHint = Kit.Label(strip.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-260, 0), new Vector2(-20, 0));
            info = Kit.Label(leftCol.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -640), new Vector2(0, -424));
            info.supportRichText = true; info.lineSpacing = 1.35f;
            layers = Kit.Label(leftCol.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 0), new Vector2(0, 150));
            layers.supportRichText = true; layers.lineSpacing = 1.3f;

            var rightCol = Kit.Child("Settings", Body);
            Kit.Fill(rightCol, new Vector2(0, 0), new Vector2(1, 1), new Vector2(800, 0), Vector2.zero);
            Kit.Label(rightCol.transform, "SETTINGS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            panel = new SettingsPanel(rightCol.transform);
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));
            panel.Changed = Changed;

            Kit.Button(ActionRow, "RESET ALL", Kit.Style.Secondary, ResetAll, 220);
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => Close(), 220);
        }

        // entry == null edits the list's defaults.
        public static void Show(MapList l, MapListEntry e, Action changed)
        {
            var ed = Instance;
            ed.list = l; ed.entry = e; ed.onChanged = changed;
            ed.Open();
            ed.ShowCurrent();
            ed.panel.Rows.Focus(0);
        }

        MatchSettings Layer => entry != null ? entry.Over : list.Defaults;

        // A map's changes sit on the list defaults. The list defaults are complete settings of their own
        // (nothing under them since v0.41), so that editor shows plain values with no inherited layer.
        MatchSettings Inherited => entry != null ? list.Defaults : null;

        MapEntryData Map => entry != null ? Lookup.Map(entry.Map) : list.Entries.Select(x => Lookup.Map(x.Map)).FirstOrDefault(m => m != null && !m.metaData.hasBuiltInGameMode);

        void ShowCurrent()
        {
            int idx = entry != null ? list.Entries.IndexOf(entry) : -1;
            TitleText.text = entry != null ? "MAP SETTINGS" : "LIST DEFAULTS";
            SubText.text = entry != null ? list.Name + "  ·  map " + (idx + 1) + " of " + list.Entries.Count
                                         : list.Name + "  ·  every map in this list uses these unless the map changes them";
            Kit.Clear(TabRow);
            if (entry != null && list.Entries.Count > 1)
            {
                Kit.Glyph(TabRow, "LB");
                Kit.Tab(TabRow, "PREVIOUS", false, () => OnTab(-1));
                Kit.Tab(TabRow, "NEXT", false, () => OnTab(1));
                Kit.Glyph(TabRow, "RB");
            }
            var m = entry != null ? Lookup.Map(entry.Map) : null;
            if (entry != null)
            {
                try { Kit.SetPicture(pic, m != null ? m.GetOrLoadImage() : null); } catch { Kit.SetPicture(pic, null); }
                mapName.text = Lookup.MapName(entry.Map).ToUpperInvariant();
                cardHint.text = "A  Change map";
                info.text = m != null ? Lookup.MapInfo(m) : Theme.Rich(Tokens.Colors.Danger) + "This map isn't installed.</color>";
                layers.text = "● Set for this map.  Everything else comes from the list defaults.\nX on a row puts it back.";
            }
            else
            {
                // No blank picture (spec 6.2): the list's first installed map stands for "all maps".
                var firstMap = list.Entries.Select(x => Lookup.Map(x.Map)).FirstOrDefault(x => x != null);
                try { Kit.SetPicture(pic, firstMap != null ? firstMap.GetOrLoadImage() : null); } catch { Kit.SetPicture(pic, null); }
                mapName.text = "ALL MAPS";
                cardHint.text = list.Entries.Count + (list.Entries.Count == 1 ? " map" : " maps");
                info.text = "Changes here apply to every map in <b>" + list.Name + "</b>, unless a map sets its own value.\n\n"
                          + "Order: <b>" + (list.Shuffle ? "Shuffled" : "In order") + "</b>   ·   Repeat: <b>" + (list.Repeat ? "On" : "Off") + "</b>\n(View on the list defaults row: map list settings)";
                layers.text = "These belong to this list: changing the MATCH tab doesn't change them.\nView  ·  Copy the current MATCH settings here.";
            }
            Rebuild();
        }

        void Rebuild()
        {
            string context = entry != null ? Lookup.MapName(entry.Map) + "  ·  " + list.Name : list.Name + " defaults";
            panel.Set(MatchScreen.MakeDefs(Layer, () => Map, () => panel.Refresh(), () => { Rebuild(); Changed(); }, context, Inherited));
        }

        void Changed() { onChanged?.Invoke(); }

        void CardClicked()
        {
            if (entry == null) { panel.Rows.Focus(0); return; }
            var e = entry;
            MapBrowser.Show("CHANGE MAP", "For: map " + (list.Entries.IndexOf(e) + 1) + " of " + list.Name, false, maps =>
            {
                if (maps.Count == 0) return;
                e.Map = maps[0].sceneName;
                Changed(); ShowCurrent();
                MenuNav.RequestFocus(card);
            }, e.Map);
        }

        // A map: drop its changes. The list defaults: back to the game's own defaults.
        void ResetAll()
        {
            Layer.Clear();
            Changed(); Rebuild();
            Toast.Show(entry != null ? "Using the list defaults" : "Using the game's default settings");
        }

        void ImportMatch()
        {
            list.Defaults.CopyFrom(MapLists.CurrentMatch());
            Changed(); Rebuild();
            Toast.Show("Copied your MATCH settings into " + list.Name);
        }

        // ---------- input ----------
        public override bool OnPrimary() { Close(); return true; }

        public override bool OnTab(int dir)
        {
            if (entry == null || list.Entries.Count < 2) return true;
            int i = list.Entries.IndexOf(entry);
            entry = list.Entries[(i + dir + list.Entries.Count) % list.Entries.Count];
            ShowCurrent();
            return true;
        }

        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var def = panel.DefOf(focus);
            if (def != null && pad.Pressed(Btn.X)) panel.Reset(focus);
            if (pad.Pressed(Btn.Y))
            {
                if (def != null) { lastRow = panel.Rows.IndexOf(focus); MenuNav.RequestFocus(card); }
                else panel.Rows.Focus(Mathf.Clamp(lastRow, 0, Mathf.Max(0, panel.Defs.Count - 1)));
            }
            if (pad.Pressed(Btn.Back)) Actions();
            return false;
        }

        void Actions()
        {
            var items = new List<KeyValuePair<string, Action>>();
            if (entry != null)
            {
                var e = entry;
                items.Add(new KeyValuePair<string, Action>("Change map", CardClicked));
                if (e.Over.OverrideCount > 0)
                {
                    items.Add(new KeyValuePair<string, Action>("Apply these changes to every map", () =>
                    {
                        int n = 0;
                        foreach (var o in list.Entries) if (o != e) { o.Over = MatchSettings.Merge(o.Over, e.Over); n++; }
                        Changed();
                        Toast.Show("Applied to " + n + (n == 1 ? " map" : " maps"));
                    }));
                    items.Add(new KeyValuePair<string, Action>("Make these the list defaults", () =>
                    {
                        list.Defaults.CopyFrom(MatchSettings.Merge(list.Defaults, e.Over));
                        e.Over.Clear();
                        Changed(); Rebuild();
                        Toast.Show("Saved as list defaults");
                    }));
                    items.Add(new KeyValuePair<string, Action>("Reset to list defaults", ResetAll));
                }
                items.Add(new KeyValuePair<string, Action>("Duplicate this map", () =>
                {
                    int i = list.Entries.IndexOf(e);
                    list.Entries.Insert(i + 1, e.Clone());
                    Changed();
                    Toast.Show("Duplicated  ·  RB to edit the copy");
                    ShowCurrent();
                }));
                items.Add(new KeyValuePair<string, Action>("Use a match preset's settings", () => UsePreset()));
                items.Add(new KeyValuePair<string, Action>("Edit list defaults", () => { entry = null; ShowCurrent(); panel.Rows.Focus(0); }));
            }
            else
            {
                items.Add(new KeyValuePair<string, Action>(list.Shuffle ? "Order: shuffled (play in order)" : "Order: in order (shuffle)", () => { list.Shuffle = !list.Shuffle; Changed(); ShowCurrent(); }));
                items.Add(new KeyValuePair<string, Action>(list.Repeat ? "Repeat: on (turn off)" : "Repeat: off (turn on)", () => { list.Repeat = !list.Repeat; Changed(); ShowCurrent(); }));
                items.Add(new KeyValuePair<string, Action>("Copy the current MATCH settings here", ImportMatch));
                items.Add(new KeyValuePair<string, Action>("Use a match preset's settings", () => UsePreset()));
                items.Add(new KeyValuePair<string, Action>("Reset to the game's defaults", ResetAll));
                if (list.Entries.Any(x => x.Over.OverrideCount > 0))
                    items.Add(new KeyValuePair<string, Action>("Clear changes on every map", () =>
                    {
                        foreach (var x in list.Entries) x.Over.Clear();
                        Changed();
                        Toast.Show("Every map now uses the list defaults");
                    }));
            }
            ActionMenu.Show(entry != null ? Lookup.MapName(entry.Map) : list.Name + " defaults", items);
        }

        // Take a saved match preset's settings into this layer (only where they differ from what it inherits).
        void UsePreset()
        {
            var names = MatchPresets.Names();
            if (names.Count == 0) { Toast.Show("No match presets yet  ·  save one from the MATCH tab"); return; }
            ActionMenu.Show("Use match preset", names.Select(n => new KeyValuePair<string, Action>(n, () =>
            {
                if (!MatchPresets.Load(n, out var p, out _)) return;
                p.Preset = null;
                if (entry == null) list.Defaults.CopyFrom(MatchSettings.Merge(list.Defaults, p));   // complete settings: take the preset's values
                else Layer.CopyFrom(MatchSettings.Diff(Inherited, MatchSettings.Merge(Inherited, p)));
                Changed(); Rebuild();
                Toast.Show("Using " + n);
            })).ToList());
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var def = panel.DefOf(focus);
            if (focus == card) p.Add(new KeyValuePair<string, string>("A", entry != null ? "Change map" : "Settings"));
            else if (def != null)
            {
                if (def.Change != null) p.Add(new KeyValuePair<string, string>("DLR", "Change"));
                if (def.Activate != null) p.Add(new KeyValuePair<string, string>("A", "Choose"));
                if (entry != null && def.Overridden) p.Add(new KeyValuePair<string, string>("X", "Use list default"));
                else if (entry == null && def.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset"));
            }
            p.Add(new KeyValuePair<string, string>("Y", def != null ? "Map" : "Settings"));
            p.Add(new KeyValuePair<string, string>("View", "More"));
            if (entry != null && list.Entries.Count > 1) p.Add(new KeyValuePair<string, string>("LB RB", "Other maps"));
            p.Add(new KeyValuePair<string, string>("B", "Done"));
        }
    }
}
