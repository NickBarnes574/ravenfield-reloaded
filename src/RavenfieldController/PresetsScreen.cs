// Saved loadout presets (v0.50, wireframes Loadouts / LoadoutSave / LoadoutConfirm): a modal KitScreen over
// the deploy screen, opened with View (keyboard M) or the PRESETS button in the loadout caption.
// Left: filter tabs (LB/RB: All, Compatible, This army), "+ Save current loadout", the presets. Right: the
// highlighted preset slot by slot, each slot with its state as an icon and a word (never color alone).
// A / Start applies (a confirm lists unavailable slots first; they keep the current item), Y edit (PresetEditor),
// X delete, View more (rename, duplicate, association, army default). The logic is Presets (pure,
// tested); this file reads the game (weapons, team rules, the current loadout) and draws it.
// Files: BepInEx/Reloaded/Loadouts/<id>.txt, plus _memory.txt (army defaults, last used per army).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    // Game side of presets: storage, the weapon catalog, the current army and loadout, applying.
    internal static class PresetStore
    {
        public static readonly List<LoadoutPreset> All = new List<LoadoutPreset>();
        public static PresetMemory Memory = new PresetMemory();
        static bool loaded;

        static string Folder => Path.Combine(Reloaded.Folder, "Loadouts");
        const string MemoryFile = "_memory.txt";

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            All.Clear();
            try
            {
                if (!Directory.Exists(Folder)) return;
                foreach (var f in Directory.GetFiles(Folder, "*.txt"))
                {
                    string id = Path.GetFileNameWithoutExtension(f);
                    if (Path.GetFileName(f) == MemoryFile) { Memory = PresetMemory.Parse(File.ReadAllLines(f)); continue; }
                    try { All.Add(Presets.Parse(File.ReadAllLines(f), id)); }
                    catch (Exception e) { Plugin.Log.LogWarning("[Presets] couldn't read " + f + ": " + e.Message); }
                }
                Plugin.Log.LogInfo("[Presets] loaded " + All.Count + " loadout presets");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Presets] couldn't read " + Folder + ": " + e.Message); }
        }

        public static void Save(LoadoutPreset p)
        {
            if (DeployTour.Refuse("save preset")) return;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllLines(Path.Combine(Folder, p.Id + ".txt"), Presets.Lines(p).ToArray());
                if (!All.Contains(p)) All.Add(p);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Presets] couldn't save " + p.Name + ": " + e.Message); Toast.Show("COULDN'T SAVE PRESET"); }
        }

        public static void Delete(LoadoutPreset p)
        {
            All.Remove(p);
            Memory.Forget(p.Id);
            SaveMemory();
            try { var f = Path.Combine(Folder, p.Id + ".txt"); if (File.Exists(f)) File.Delete(f); }
            catch (Exception e) { Plugin.Log.LogWarning("[Presets] couldn't delete " + p.Id + ": " + e.Message); }
        }

        public static void SaveMemory()
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllLines(Path.Combine(Folder, MemoryFile), Memory.Lines().ToArray()); }
            catch (Exception e) { Plugin.Log.LogWarning("[Presets] couldn't save " + MemoryFile + ": " + e.Message); }
        }

        public static LoadoutPreset ById(string id) => id == null ? null : All.FirstOrDefault(p => p.Id == id);

        // ---------- the player's army ----------
        public static void Army(out string key, out string label)
        {
            key = ""; label = "";
            try
            {
                int t = GameManager.PlayerTeam();
                if (t < 0 || t > 1) return;
                string file = TeamConfigPanel.loadedConfigs != null && t < TeamConfigPanel.loadedConfigs.Length ? TeamConfigPanel.loadedConfigs[t] : "";
                string name = GameManager.instance.GetTeamName(t);
                key = Presets.ArmyKey(file, name, GameManager.DEFAULT_TEAM_NAMES[t], t);
                label = Presets.ArmyLabel(file, name);
            }
            catch { }
        }

        // ---------- weapons ----------
        static readonly MethodInfo canUse = AccessTools.Method(typeof(LoadoutUi), "CanUseWeaponEntry");
        static readonly FieldInfo workshopField = AccessTools.Field(typeof(ModInformation), "workshopItemId");
        static Dictionary<string, PresetWeapon> catalog;
        static float catalogAt = -10f;

        static string Key(string name, string ws) => name + "\n" + ws;

        // Workshop ID as text ("" for official content). Read by reflection: its type lives in the Steamworks assembly.
        static string WorkshopId(Entry e)
        {
            try
            {
                var m = e.sourceMod;
                if (m == null || m == ModInformation.OfficialContent || workshopField == null) return "";
                string s = workshopField.GetValue(m)?.ToString() ?? "";
                return s == "0" ? "" : s;
            }
            catch { return ""; }
        }

        public static PresetItem ItemOf(Entry e) => e == null ? null : new PresetItem { Name = e.name ?? "", Pack = WeaponPicker.SourceName(e), WorkshopId = WorkshopId(e) };

        // Rebuilt at most every few seconds (team rules don't change while the deploy screen is up).
        public static Dictionary<string, PresetWeapon> Catalog(bool fresh = false)
        {
            if (catalog != null && !fresh && Time.unscaledTime - catalogAt < 3f) return catalog;
            catalogAt = Time.unscaledTime;
            catalog = new Dictionary<string, PresetWeapon>();
            var all = WeaponManager.instance != null ? WeaponManager.instance.allWeapons : null;
            if (all == null) return catalog;
            string army = "";
            try { int t = GameManager.PlayerTeam(); if (t >= 0) army = GameManager.instance.GetTeamName(t).ToUpperInvariant(); } catch { }
            foreach (var e in all)
            {
                if (e == null || e.prefab == null) continue;
                string k = Key(e.name ?? "", WorkshopId(e));
                if (catalog.ContainsKey(k)) continue;
                var w = new PresetWeapon
                {
                    Name = e.name ?? "", Pack = WeaponPicker.SourceName(e), WorkshopId = WorkshopId(e), Kind = (SlotKind)(int)e.slot,
                    Grenade = ExtraSlots.Accepts(ExtraSlots.Kind.Grenade, e), Binoculars = ExtraSlots.Accepts(ExtraSlots.Kind.Binoculars, e), Ref = e,
                };
                bool ok = true;
                if (canUse != null && GameManager.instance != null) { try { ok = (bool)canUse.Invoke(null, new object[] { e }); } catch { } }
                if (e.hidden) { w.Allowed = false; w.NotAllowedReason = "Not available in this match"; }
                else if (!ok) { w.Allowed = false; w.NotAllowedReason = army.Length > 0 ? "Not allowed for " + army : "Not allowed for this army"; }
                catalog[k] = w;
            }
            return catalog;
        }

        public static PresetWeapon Find(PresetItem it)
        {
            PresetWeapon w;
            return it != null && Catalog().TryGetValue(Key(it.Name, it.WorkshopId), out w) ? w : null;
        }

        // ---------- the current loadout ----------
        public static object[] CurrentSlots()
        {
            var cur = new object[LoadoutPreset.SlotCount];
            var l = LoadoutDiag.Current();
            if (l != null) for (int i = 0; i < 5; i++) cur[i] = l.Get(i);
            cur[Presets.Grenade] = ExtraSlots.GrenadeOn ? ExtraSlots.EntryFor(ExtraSlots.Kind.Grenade) : null;
            cur[Presets.Binoculars] = ExtraSlots.BinocularsOn ? ExtraSlots.EntryFor(ExtraSlots.Kind.Binoculars) : null;
            return cur;
        }

        public static PresetCheck Check(LoadoutPreset p) => Presets.Check(p, Find, CurrentSlots(), ExtraSlots.GrenadeOn, ExtraSlots.BinocularsOn);

        // A new preset from what is equipped now (extra slots only when they are switched on).
        public static LoadoutPreset FromCurrent(string name, bool forArmy)
        {
            var p = new LoadoutPreset();
            var cur = CurrentSlots();
            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                bool on = i == Presets.Grenade ? ExtraSlots.GrenadeOn : i == Presets.Binoculars ? ExtraSlots.BinocularsOn : true;
                if (!on) continue;
                p.Stored[i] = true;
                p.Items[i] = ItemOf(cur[i] as Entry);
            }
            p.Name = Presets.UniqueName(name, All);
            p.Id = Presets.NewId(p.Name, All.Select(x => x.Id));
            if (forArmy) Army(out p.ArmyKey, out p.ArmyLabel);
            return p;
        }

        // Replaces a preset's equipment with what is equipped now (same name, id and association).
        public static void ReplaceWithCurrent(LoadoutPreset p)
        {
            var n = FromCurrent(p.Name, false);
            for (int i = 0; i < LoadoutPreset.SlotCount; i++) { p.Items[i] = n.Items[i]; p.Stored[i] = n.Stored[i]; }
            Save(p);
        }

        // ---------- applying ----------
        static readonly MethodInfo updateLoadout = AccessTools.Method(typeof(LoadoutUi), "UpdateLoadout");

        // Equips what is available; unavailable slots keep the current item. Returns the slots kept.
        public static List<int> Apply(LoadoutPreset p)
        {
            var kept = new List<int>();
            if (DeployTour.Refuse("apply preset")) return kept;
            UxJourney.Note("PRESET", "apply " + p.Name);   // UX-04 journey counts
            var lo = LoadoutUi.instance;
            var cur = LoadoutDiag.Current();
            if (lo == null || cur == null) return kept;
            var c = Check(p);
            var plan = Presets.Plan(cur, c, w => (Entry)w.Ref, LoadoutDiag.KindOf, kept);
            LoadoutDiag.Log("preset " + p.Name + ": " + LoadoutDiag.Describe(cur) + " -> " + LoadoutDiag.Describe(plan));
            // The plan already follows the game's large gear rule (LoadoutRules), so the slots are set
            // together and saved the way the game saves its own picks.
            lo.loadout.primary = plan.Primary; lo.loadout.secondary = plan.Secondary;
            lo.loadout.gear1 = plan.Gear1; lo.loadout.gear2 = plan.Gear2; lo.loadout.gear3 = plan.Gear3;
            lo.SaveCurrentLoadout();
            try { updateLoadout?.Invoke(lo, null); } catch (Exception e) { Plugin.Log.LogWarning("[Presets] UpdateLoadout: " + e.Message); }
            foreach (var slot in new[] { Presets.Grenade, Presets.Binoculars })
            {
                var s = c.Slots[slot];
                if (s.State == PresetSlotState.NotSaved) continue;
                if (!s.Available) { kept.Add(slot); continue; }
                ExtraSlots.Set(slot == Presets.Grenade ? ExtraSlots.Kind.Grenade : ExtraSlots.Kind.Binoculars, s.Weapon != null ? (Entry)s.Weapon.Ref : null);
            }
            Army(out string army, out _);
            if (army.Length > 0) { Memory.LastUsed[army] = p.Id; SaveMemory(); }
            return kept;
        }

        // The army's default preset goes on at the first deploy screen of a match, when every item in it is available.
        static LoadoutUi defaultDoneFor;
        static readonly FieldInfo acceptedOnce = AccessTools.Field(typeof(LoadoutUi), "hasAcceptedLoadoutOnce");

        public static void Tick()
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo == defaultDoneFor || !LoadoutUi.IsOpen()) return;
            defaultDoneFor = lo;
            try { if (acceptedOnce != null && (bool)acceptedOnce.GetValue(lo)) return; } catch { }
            EnsureLoaded();
            Army(out string army, out string label);
            var p = ById(Memory.DefaultFor(army));
            if (p == null) return;
            var c = Check(p);
            if (c.InUse) return;
            if (!c.Compatible) { Toast.Show("DEFAULT PRESET " + p.Name.ToUpperInvariant() + ": " + c.UnavailableCount + " UNAVAILABLE, OPEN PRESETS"); return; }
            Apply(p);
            Toast.Show("DEFAULT PRESET  " + p.Name.ToUpperInvariant());
        }
    }

    internal class PresetsScreen : KitScreen
    {
        public static readonly PresetsScreen Instance = new PresetsScreen();
        protected override bool Modal => true;

        public static void Show()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) return;
            PresetStore.EnsureLoaded();
            PresetStore.Catalog(true);
            if (!Instance.IsOpen) Instance.Open();
            Instance.Rebuild(PresetStore.ById(PresetStore.Memory.LastFor(Instance.ArmyNow())));
        }

        // Layout (reference pixels). Panel = the wireframe's modal: list column + preview column.
        const float PanelW = 1640f, ListW = 700f, RowH = 84f, SlotH = 70f, Pad = 32f;
        RectTransform tabRow;
        Text title, sub, emptyText;
        KitList list;
        GameObject saveRow;
        List<LoadoutPreset> shownList = new List<LoadoutPreset>();
        PresetFilter filter = PresetFilter.All;
        string armyKey = "", armyLabel = "";
        readonly Dictionary<LoadoutPreset, PresetCheck> checks = new Dictionary<LoadoutPreset, PresetCheck>();

        // Preview
        Text pvName, pvMeta, pvSummary;
        Button applyBtn; Text applyLbl;
        class SlotRow { public GameObject go; public Image pic; public Text slot, name, note, state; }
        readonly List<SlotRow> slotRows = new List<SlotRow>();
        object previewKey = "none";

        string ArmyNow() { PresetStore.Army(out string k, out _); return k; }

        protected override void Build()
        {
            var panel = Kit.Child("Panel", Body);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = new Vector2(0.5f, 0); prt.anchorMax = new Vector2(0.5f, 1); prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, 0); prt.anchoredPosition = Vector2.zero;
            Kit.Img(panel, Theme.Background, true).raycastTarget = true;

            title = Kit.Label(panel.transform, "LOADOUT PRESETS", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(Pad, -Pad - 40), new Vector2(0, -Pad));
            sub = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(Pad, -Pad - 72), new Vector2(0, -Pad - 46));

            // Filter tabs (LB / RB) top right.
            var tr = Kit.Child("Filters", panel.transform);
            Kit.Fill(tr, new Vector2(0.4f, 1), new Vector2(1, 1), new Vector2(0, -Pad - 52), new Vector2(-Pad, -Pad));
            var hl = tr.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 6; hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            tabRow = (RectTransform)tr.transform;

            float top = Pad + 96;
            // Left: the list, with "+ Save current loadout" first.
            var left = Kit.Child("List", panel.transform);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Pad, Pad), new Vector2(Pad + ListW, -top));
            list = new KitList(left.transform, "Presets", Tokens.Metrics.CardGap, MakeRow, BindRow);
            Kit.Fill(list.Scroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            saveRow = Kit.Child("RF Save Current", list.Content);
            saveRow.AddComponent<LayoutElement>().preferredHeight = 64;
            var sb = Kit.MakeCard(saveRow, Theme.Interactive);
            sb.onClick.AddListener(() => SaveFlow());
            Kit.Label(saveRow.transform, "+  Save current loadout", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Metrics.CardPadding + 4, 0), new Vector2(-Tokens.Metrics.CardPadding, 0));
            list.Leader = saveRow;
            emptyText = Kit.Label(left.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Tokens.Space.L, -200), new Vector2(-Tokens.Space.L, -88));
            emptyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Right: preview of the highlighted preset.
            var right = Kit.Child("Preview", panel.transform);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(Pad + ListW + Tokens.Metrics.ColumnGap, Pad), new Vector2(-Pad, -top));
            Kit.Img(right, Theme.Surface, true);
            float p = Tokens.Space.XL, y = -p;
            pvName = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, y - 40), new Vector2(-p, y));
            y -= 42;
            pvMeta = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, y - 26), new Vector2(-p, y));
            y -= 26 + Tokens.Space.M;
            var div = Kit.Child("Divider", right.transform);
            Kit.Fill(div, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, y - 1), new Vector2(-p, y));
            Kit.Img(div, Theme.Divider, false);
            y -= Tokens.Space.S;
            for (int i = 0; i < LoadoutPreset.SlotCount; i++) { slotRows.Add(MakeSlotRow(right.transform, y)); y -= SlotH; }

            var bottom = Kit.Child("Bottom", right.transform);
            Kit.Fill(bottom, new Vector2(0, 0), new Vector2(1, 0), new Vector2(p, p), new Vector2(-p, p + Tokens.Metrics.PrimaryButtonHeight));
            pvSummary = Kit.Label(bottom.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.55f, 1), Vector2.zero, Vector2.zero);
            pvSummary.horizontalOverflow = HorizontalWrapMode.Wrap;
            var br = Kit.Child("Buttons", bottom.transform);
            Kit.Fill(br, new Vector2(0.55f, 0), Vector2.one, Vector2.zero, Vector2.zero);
            var bhl = br.AddComponent<HorizontalLayoutGroup>();
            bhl.childAlignment = TextAnchor.MiddleRight; bhl.childControlWidth = true; bhl.childControlHeight = true; bhl.childForceExpandWidth = false; bhl.childForceExpandHeight = true;
            applyBtn = Kit.Button(br.transform, "APPLY", Kit.Style.Primary, () => { var f = FocusedPreset() ?? previewKey as LoadoutPreset; if (f != null) ApplyFlow(f); }, 260);
            applyLbl = applyBtn.GetComponentInChildren<Text>();

            Kit.Button(ActionRow, "CLOSE", Kit.Style.Secondary, () => Close(), 200);
        }

        SlotRow MakeSlotRow(Transform parent, float y)
        {
            float p = Tokens.Space.XL;
            var r = new SlotRow();
            r.go = Kit.Child("Slot", parent);
            Kit.Fill(r.go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, y - SlotH + 6), new Vector2(-p, y));
            r.pic = Kit.Picture(r.go.transform, Vector2.zero, new Vector2(100, 0), new Vector2(0, 0), new Vector2(0, 1));
            r.slot = Kit.Label(r.go.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0.5f), new Vector2(0.72f, 1), new Vector2(116, 0), Vector2.zero);
            r.name = Kit.Label(r.go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(0.72f, 0.5f), new Vector2(116, 2), Vector2.zero);
            r.note = Kit.Label(r.go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.Warning, TextAnchor.UpperLeft, new Vector2(0, 0.5f), new Vector2(0.72f, 1), new Vector2(116, 0), Vector2.zero);
            r.state = Kit.Label(r.go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.72f, 0), Vector2.one, Vector2.zero, Vector2.zero);
            return r;
        }

        GameObject MakeRow(RectTransform parent)
        {
            var go = Kit.Child("RF Preset", parent);
            go.AddComponent<LayoutElement>().preferredHeight = RowH;
            var b = Kit.MakeCard(go, Theme.Interactive);
            b.onClick.AddListener(() => { int i = list.IndexOf(go); if (i >= 0 && i < shownList.Count) ApplyFlow(shownList[i]); });
            go.AddComponent<KitRightClick>().action = () => { int i = list.IndexOf(go); if (i >= 0 && i < shownList.Count) { MenuNav.RequestFocus(go); More(shownList[i]); } };
            float cp = Tokens.Metrics.CardPadding;
            var n = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(cp + 4, 0), new Vector2(-(cp + Tokens.Metrics.CheckIndicator + 8), -4));
            n.name = "Name";
            var s = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(cp + 4, 4), new Vector2(-cp, -2));
            s.name = "Summary";
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var p = shownList[i];
            var c = CheckOf(p);
            bool isDefault = PresetStore.Memory.DefaultFor(armyKey) == p.Id;
            go.transform.Find("Name").GetComponent<Text>().text = p.Name;
            var s = go.transform.Find("Summary").GetComponent<Text>();
            s.text = Presets.Summary(p, c, isDefault);
            s.color = c.Compatible ? Theme.TextSecondary : Theme.Warning;
            // In use = the confirmed selection (spec 6.1.1): green fill, outline and check.
            Selection.Mark(go, c.InUse, Theme.Interactive);
        }

        PresetCheck CheckOf(LoadoutPreset p)
        {
            PresetCheck c;
            if (!checks.TryGetValue(p, out c)) { c = PresetStore.Check(p); checks[p] = c; }
            return c;
        }

        // Rebuilds tabs and list; focus goes to `focus` if it's listed, else the first preset (or the save row).
        void Rebuild(LoadoutPreset focus)
        {
            PresetStore.Army(out armyKey, out armyLabel);
            checks.Clear();
            Kit.Clear(tabRow);
            Kit.Glyph(tabRow, "LB");
            foreach (PresetFilter f in Enum.GetValues(typeof(PresetFilter)))
            {
                var ff = f;
                Kit.Tab(tabRow, Presets.FilterTitle(f), f == filter, () => { filter = ff; Rebuild(FocusedPreset()); });
            }
            Kit.Glyph(tabRow, "RB");
            string def = PresetStore.Memory.DefaultFor(armyKey);
            shownList = Presets.Filter(PresetStore.All, filter, armyKey, CheckOf, def);
            list.SetCount(shownList.Count);
            sub.text = (armyLabel.Length > 0 ? armyLabel + "  ·  " : "") + PresetStore.All.Count + (PresetStore.All.Count == 1 ? " preset" : " presets") + "  ·  saved in BepInEx/Reloaded/Loadouts";
            emptyText.text = shownList.Count > 0 ? "" : PresetStore.All.Count == 0 ? "No presets yet. Save your current loadout to make one."
                : filter == PresetFilter.ThisArmy ? "No presets belong to " + (armyLabel.Length > 0 ? armyLabel : "this army") + ". Change a preset's association with View."
                : "No preset has everything available for this army.";
            int at = focus != null ? shownList.IndexOf(focus) : -1;
            if (at < 0 && shownList.Count > 0 && focus == null) at = 0;
            if (at >= 0) list.Focus(at); else MenuNav.RequestFocus(saveRow);
            previewKey = "none";
        }

        LoadoutPreset FocusedPreset()
        {
            int i = list.IndexOf(MenuNav.CurrentFocus);
            return i >= 0 && i < shownList.Count ? shownList[i] : null;
        }

        public override void Tick()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Close(); return; }
            var f = FocusedPreset();
            object key = f != null ? (object)f : MenuNav.CurrentFocus == saveRow ? (object)"current" : previewKey;
            if (key == previewKey) return;
            previewKey = key;
            if (f != null) Preview(f); else PreviewCurrent();
        }

        void Preview(LoadoutPreset p)
        {
            var c = CheckOf(p);
            bool isDefault = PresetStore.Memory.DefaultFor(armyKey) == p.Id;
            pvName.text = p.Name.ToUpperInvariant();
            pvMeta.text = Presets.AssociationText(p) + (isDefault ? "  ·  Default for " + armyLabel : "") + (c.InUse ? "  ·  In use" : "");
            bool large = c.Slots[Presets.Gear2].Weapon != null && c.Slots[Presets.Gear2].Weapon.Kind == SlotKind.LargeGear;
            for (int i = 0; i < slotRows.Count; i++)
            {
                var r = slotRows[i]; var s = c.Slots[i]; var it = p.Items[i];
                bool hide = s.State == PresetSlotState.NotSaved && !p.Stored[i] && i >= Presets.Grenade;
                bool covered = i == Presets.Gear3 && large;   // large gear takes slots 4 and 5
                r.go.SetActive(!hide && !covered);
                r.slot.text = Presets.SlotTitle(i, large && i == Presets.Gear2);
                r.name.text = !p.Stored[i] ? "Not saved" : it == null ? "Nothing" : it.Name;
                r.name.color = s.Unavailable || s.State == PresetSlotState.NotSaved ? Theme.TextSecondary : Theme.TextPrimary;
                // Unavailable: the reason takes the slot label's line.
                r.note.text = s.Unavailable ? r.slot.text + "  ·  " + s.Reason : "";
                if (s.Unavailable) r.slot.text = "";
                r.note.color = s.State == PresetSlotState.Missing ? Theme.Danger : Theme.Warning;
                SetState(r.state, s.State);
                var e = s.Weapon != null ? s.Weapon.Ref as Entry : null;
                Kit.SetPicture(r.pic, e != null ? WeaponPicker.SpriteOf(e) : it == null && p.Stored[i] ? WeaponPicker.NothingSprite : null);
            }
            int n = c.UnavailableCount;
            pvSummary.text = c.InUse ? "This preset is equipped." : n == 0 ? "Everything is available." : n + (n == 1 ? " item is" : " items are") + " unavailable. Those slots keep what you have now.";
            pvSummary.color = n == 0 ? Theme.TextSecondary : Theme.Warning;
            applyBtn.gameObject.SetActive(true);
            applyLbl.text = n == 0 ? "APPLY" : "REVIEW & APPLY";
        }

        void PreviewCurrent()
        {
            var cur = PresetStore.CurrentSlots();
            pvName.text = "YOUR CURRENT LOADOUT";
            pvMeta.text = "Save it as a preset with A";
            var lo = LoadoutDiag.Current();
            bool large = lo != null && LoadoutRules.IsLarge(LoadoutDiag.KindOf(lo.Gear2)) && lo.Gear2 != null;
            for (int i = 0; i < slotRows.Count; i++)
            {
                var r = slotRows[i];
                bool on = i == Presets.Grenade ? ExtraSlots.GrenadeOn : i == Presets.Binoculars ? ExtraSlots.BinocularsOn : true;
                r.go.SetActive(on && !(i == Presets.Gear3 && large));
                var e = cur[i] as Entry;
                r.slot.text = Presets.SlotTitle(i, large && i == Presets.Gear2);
                r.name.text = e != null ? e.name : "Nothing"; r.name.color = Theme.TextPrimary;
                r.note.text = ""; r.state.text = "";
                Kit.SetPicture(r.pic, e != null ? WeaponPicker.SpriteOf(e) : WeaponPicker.NothingSprite);
            }
            pvSummary.text = ""; applyBtn.gameObject.SetActive(false);
        }

        // Icon + word, never color alone.
        internal static void SetState(Text t, PresetSlotState s)
        {
            switch (s)
            {
                case PresetSlotState.Ok: t.text = "✓  OK"; t.color = Theme.TextPrimary; break;
                case PresetSlotState.Equipped: t.text = "✓  Equipped"; t.color = Theme.Success; break;
                case PresetSlotState.Empty: t.text = "–  Empty"; t.color = Theme.TextSecondary; break;
                case PresetSlotState.Restricted: t.text = "!  Restricted"; t.color = Theme.Warning; break;
                case PresetSlotState.Missing: t.text = "✕  Missing"; t.color = Theme.Danger; break;
                default: t.text = "Not saved"; t.color = Theme.TextDisabled; break;
            }
        }

        // ---------- actions ----------
        void ApplyFlow(LoadoutPreset p) { checks.Remove(p); QuickApply(p, () => Close()); }

        // Apply from anywhere (this screen, the deploy screen's PRESETS column, 0.82.3): equipped -> says so;
        // everything available -> applies; otherwise the confirm lists what stays. done runs after an apply.
        internal static void QuickApply(LoadoutPreset p, Action done)
        {
            if (p == null) return;
            PresetStore.EnsureLoaded();
            var c = PresetStore.Check(p);
            if (c.InUse) { Toast.Show("ALREADY EQUIPPED"); return; }
            Action apply = () =>
            {
                var kept = PresetStore.Apply(p);
                Toast.Show(kept.Count == 0 ? "PRESET APPLIED" : "PRESET APPLIED, " + kept.Count + " KEPT");
                if (done != null) done();
            };
            if (c.Compatible) { apply(); return; }
            var cur = PresetStore.CurrentSlots();
            var lines = Presets.UnavailableLines(p, c, i => cur[i] is Entry e ? e.name : "nothing");
            int avail = c.Slots.Count(s => s.Available && s.State != PresetSlotState.Equipped);
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(avail > 0 ? "Apply the " + avail + " available " + (avail == 1 ? "item" : "items") : "Apply anyway (nothing changes)", apply),
                new KeyValuePair<string, Action>("Edit preset first", () => QuickEdit(p, null)),
                new KeyValuePair<string, Action>("Cancel", null),
            };
            ActionMenu.Show("Apply \"" + p.Name + "\"?", string.Join("\n", lines.ToArray()) + "\n\nThe saved preset is not changed.", items);
        }

        // Edit a preset slot by slot (PresetEditor). Editing never applies it (D6).
        internal static void QuickEdit(LoadoutPreset p, Action<LoadoutPreset> saved)
        {
            if (p == null) return;
            PresetStore.EnsureLoaded();
            PresetStore.Catalog(true);
            if (Instance.IsOpen) { Instance.Edit(p); return; }
            PresetEditor.Edit(p, saved);
        }

        // "+ Save current loadout" from the deploy screen: the manager opens on its save flow (one save path).
        internal static void ShowAndSave()
        {
            Show();
            if (Instance.IsOpen) Instance.SaveFlow();
        }

        // Save flow (wireframe LoadoutSave): name with the on-screen keyboard, Start saves. Then the optional
        // part: all armies (default) or this army, and default for this army.
        void SaveFlow()
        {
            string suggestion = Presets.UniqueName((armyLabel.Length > 0 ? armyLabel + " " : "") + "loadout", PresetStore.All);
            RenameBox.Show("Name this preset", suggestion, name =>
            {
                name = Presets.CleanName(name);
                if (name.Length == 0) return;
                var p = PresetStore.FromCurrent(name, false);
                PresetStore.Save(p);
                Rebuild(p);
                Toast.Show("PRESET SAVED");
                if (armyKey.Length == 0) return;
                ActionMenu.Show("Optional: \"" + p.Name + "\"", "Presets are for all armies unless you choose one. An army's default goes on at the start of a match.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Done (all armies)", null),
                    new KeyValuePair<string, Action>("Only for " + armyLabel, () => SetArmy(p, true)),
                    new KeyValuePair<string, Action>("Only for " + armyLabel + ", as its default", () => { SetArmy(p, true); SetDefault(p, true); }),
                });
            }, Presets.MaxName);
        }

        // Edit (Y): slot by slot with the equipment browser (PresetEditor); saving returns here.
        void Edit(LoadoutPreset p) => PresetEditor.Edit(p, saved => Rebuild(saved));

        void Rename(LoadoutPreset p)
        {
            RenameBox.Show("Rename preset", p.Name, name =>
            {
                name = Presets.CleanName(name);
                if (name.Length == 0 || name == p.Name) return;
                p.Name = Presets.UniqueName(name, PresetStore.All, p.Id);
                PresetStore.Save(p);
                Rebuild(p);
            }, Presets.MaxName);
        }

        void Delete(LoadoutPreset p)
        {
            ActionMenu.Show("Delete \"" + p.Name + "\"?", "The preset file is removed. This can't be undone.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep it", null),
                new KeyValuePair<string, Action>("Delete preset", () =>
                {
                    int i = shownList.IndexOf(p);
                    PresetStore.Delete(p);
                    Rebuild(null);
                    if (shownList.Count > 0) list.Focus(Mathf.Clamp(i, 0, shownList.Count - 1));
                }),
            });
        }

        void SetArmy(LoadoutPreset p, bool forArmy)
        {
            if (forArmy) { p.ArmyKey = armyKey; p.ArmyLabel = armyLabel; }
            else
            {
                // A default belongs to the army it was set for; going global keeps it out of that army's default.
                if (PresetStore.Memory.DefaultFor(p.ArmyKey) == p.Id) { PresetStore.Memory.Defaults.Remove(p.ArmyKey); PresetStore.SaveMemory(); }
                p.ArmyKey = ""; p.ArmyLabel = "";
            }
            PresetStore.Save(p);
            Rebuild(p);
        }

        void SetDefault(LoadoutPreset p, bool on)
        {
            if (armyKey.Length == 0) return;
            if (on) PresetStore.Memory.Defaults[armyKey] = p.Id; else PresetStore.Memory.Defaults.Remove(armyKey);
            PresetStore.SaveMemory();
            Rebuild(p);
        }

        void More(LoadoutPreset p)
        {
            bool isDefault = armyKey.Length > 0 && PresetStore.Memory.DefaultFor(armyKey) == p.Id;
            bool mine = !p.Global && p.ArmyKey == armyKey;
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Rename", () => Rename(p)),
                new KeyValuePair<string, Action>("Change icon", () => PresetIconPicker.Show(p.Name, Presets.AssociationText(p), p.Icon, icon =>
                {
                    if (icon == TacticalIcons.Loadout(p.Icon) && p.Icon.Length > 0) return;
                    p.Icon = icon; PresetStore.Save(p); Rebuild(p); Toast.Show("ICON SAVED");
                })),
                new KeyValuePair<string, Action>("Duplicate", () => { var d = Presets.Duplicate(p, PresetStore.All); PresetStore.Save(d); Rebuild(d); }),
                new KeyValuePair<string, Action>("Replace with current loadout", () => { PresetStore.ReplaceWithCurrent(p); Rebuild(p); Toast.Show("PRESET UPDATED"); }),
            };
            if (armyKey.Length > 0)
            {
                if (p.Global) items.Add(new KeyValuePair<string, Action>("Only for " + armyLabel, () => SetArmy(p, true)));
                else items.Add(new KeyValuePair<string, Action>("For all armies" + (mine ? "" : " (now: " + Presets.AssociationText(p) + ")"), () => SetArmy(p, false)));
                if (!p.Global && !mine) items.Add(new KeyValuePair<string, Action>("Move to " + armyLabel, () => SetArmy(p, true)));
                items.Add(isDefault ? new KeyValuePair<string, Action>("Clear default for " + armyLabel, () => SetDefault(p, false))
                                    : new KeyValuePair<string, Action>("Set as default for " + armyLabel, () => SetDefault(p, true)));
            }
            items.Add(new KeyValuePair<string, Action>("Delete", () => Delete(p)));
            ActionMenu.Show(p.Name, items);
        }

        // ---------- input ----------
        public override bool OnTab(int dir)
        {
            int n = Enum.GetValues(typeof(PresetFilter)).Length;
            filter = (PresetFilter)(((int)filter + dir + n) % n);
            Rebuild(FocusedPreset());
            return true;
        }

        public override bool OnPrimary()
        {
            var p = FocusedPreset();
            if (p != null) ApplyFlow(p); else if (MenuNav.CurrentFocus == saveRow) SaveFlow();
            return true;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var p = FocusedPreset();
            if (p == null) return false;
            if (pad.Pressed(Btn.X)) Delete(p);
            else if (pad.Pressed(Btn.Y)) Edit(p);
            else if (pad.Pressed(Btn.Back)) More(p);
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            bool onPreset = FocusedPreset() != null;
            p.Add(new KeyValuePair<string, string>("A", onPreset ? "Apply" : focus == saveRow ? "Save" : "Select"));
            if (onPreset)
            {
                p.Add(new KeyValuePair<string, string>("Y", "Edit"));
                p.Add(new KeyValuePair<string, string>("X", "Delete"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
            }
            p.Add(new KeyValuePair<string, string>("LB RB", "Filter"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
