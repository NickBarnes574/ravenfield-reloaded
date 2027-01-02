// Saved loadout presets (v0.50; UX-04d preset manager 0.84.0): a modal KitScreen over the deploy screen, opened
// with View (keyboard M), the deploy preset card or the briefing's PRESETS button.
// Left: filter tabs (LB/RB: All, Compatible, This army), "+ Save current loadout", the presets (icon, name, state),
// and an empty state with an action when nothing is listed. Right: the highlighted preset (icon, name, army,
// compatibility) slot by slot with the real artwork, each slot's state as an icon and a word, and explicit APPLY /
// EDIT / DUPLICATE / MORE buttons. Browsing never changes the loadout. A / Start applies (a partly available preset
// explains first what can't be applied; those slots keep the current item and the file keeps every item), X edits
// (PresetEditor: a draft, never the current loadout), Y saves the current loadout (PresetSaveForm, the one save
// form), View more (duplicate, rename, icon, replace, association, army default, delete). The logic is Presets
// (pure, tested); this file reads the game (weapons, team rules, the current loadout) and draws it.
// Files: BepInEx/Reloaded/Loadouts/<id>.txt, plus _memory.txt (army defaults, last used per army). Unchanged formats.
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
            catch (Exception e) { Plugin.Log.LogWarning("[Presets] couldn't save " + p.Name + ": " + e.Message); Toast.Show("Couldn't save preset"); }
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
            OwnPlaces.Hide(); var all = WeaponManager.instance != null ? WeaponManager.instance.allWeapons : null;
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
                    Launcher = e.type == Entry.LoadoutType.AntiArmor, Grenade = ExtraSlots.Accepts(ExtraSlots.Kind.Grenade, e), Binoculars = ExtraSlots.Accepts(ExtraSlots.Kind.Binoculars, e), Ref = e,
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
            cur[Presets.Back] = ExtraSlots.EntryFor(ExtraSlots.Kind.Back);
            return cur;
        }

        public static PresetCheck Check(LoadoutPreset p) => Presets.Check(p, Find, CurrentSlots(), ExtraSlots.GrenadeOn, ExtraSlots.BinocularsOn, ExtraSlots.Three);
        internal static bool SlotOn(int slot) => Presets.SlotOn(slot, ExtraSlots.GrenadeOn, ExtraSlots.BinocularsOn, ExtraSlots.Three);

        // A new preset from what is equipped now (extra slots only when they are switched on).
        public static LoadoutPreset FromCurrent(string name, bool forArmy)
        {
            var p = new LoadoutPreset();
            var cur = CurrentSlots();
            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                if (!SlotOn(i)) continue;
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
            for (int i = 0; i < LoadoutPreset.SlotCount; i++) { if (!n.Stored[i]) continue; p.Items[i] = n.Items[i]; p.Stored[i] = true; }      // a slot you don't have now keeps what the preset says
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
            if (lo == null && !Armory.Open || cur == null) return kept;
            var c = Check(p);
            var plan = Presets.Plan(cur, c, w => (Entry)w.Ref, LoadoutDiag.KindOf, kept);
            LoadoutDiag.Log("preset " + p.Name + ": " + LoadoutDiag.Describe(cur) + " -> " + LoadoutDiag.Describe(plan));
            // The plan already follows the game's large gear rule (LoadoutRules), so the slots are set
            // together and saved the way the game saves its own picks.
            if (lo == null) Armory.Carry(plan);
            else
            {
                lo.loadout.primary = plan.Primary; lo.loadout.secondary = plan.Secondary;
                lo.loadout.gear1 = plan.Gear1; lo.loadout.gear2 = plan.Gear2; lo.loadout.gear3 = plan.Gear3;
                lo.SaveCurrentLoadout();
                try { updateLoadout?.Invoke(lo, null); } catch (Exception e) { Plugin.Log.LogWarning("[Presets] UpdateLoadout: " + e.Message); }
            }
            foreach (var slot in new[] { Presets.Grenade, Presets.Binoculars, Presets.Back })
            {
                var s = c.Slots[slot];
                if (s.State == PresetSlotState.NotSaved) continue;
                if (!s.Available) { kept.Add(slot); continue; }
                ExtraSlots.Set(slot == Presets.Grenade ? ExtraSlots.Kind.Grenade : slot == Presets.Back ? ExtraSlots.Kind.Back : ExtraSlots.Kind.Binoculars, s.Weapon != null ? (Entry)s.Weapon.Ref : null);
            }
            Army(out string army, out _);
            if (army.Length > 0 && p.Id.Length > 0) { Memory.LastUsed[army] = p.Id; SaveMemory(); }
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
            if (!c.Compatible) { Toast.Show("Default preset " + p.Name + ": " + c.UnavailableCount + " unavailable, open presets"); return; }
            Apply(p);
            Toast.Show("Default preset: " + p.Name);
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

        // Layout (reference pixels). Panel = list column + preview column.
        const float PanelW = 1640f, ListW = 700f, RowH = 84f, SlotH = 60f, Pad = 32f, RowIcon = 40f, PvIcon = 56f;
        RectTransform tabRow;
        Text title, sub;
        KitList list;
        GameObject saveRow, emptyHolder;
        List<LoadoutPreset> shownList = new List<LoadoutPreset>();
        PresetFilter filter = PresetFilter.All;
        string armyKey = "", armyLabel = "";
        readonly Dictionary<LoadoutPreset, PresetCheck> checks = new Dictionary<LoadoutPreset, PresetCheck>();
        List<LoadoutPreset> tourFixture;   // capture tour only: display-only presets instead of the saved ones (never saved)

        // Preview
        Image pvIcon;
        Text pvName, pvMeta, pvSummary;
        GameObject pvStatus;
        Button applyBtn, editBtn, dupBtn, moreBtn, saveCurBtn; Text applyLbl;
        class SlotRow { public GameObject go; public Image pic; public Text slot, name, note, state; }
        readonly List<SlotRow> slotRows = new List<SlotRow>();
        object previewKey = "none";

        string ArmyNow() { PresetStore.Army(out string k, out _); return k; }
        List<LoadoutPreset> Source => tourFixture ?? PresetStore.All;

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
            // Left: the list, with "+ Save current loadout" first and the empty state after the rows.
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
            emptyHolder = Kit.Child("RF Empty Holder", list.Content);
            Kit.VLayout((RectTransform)emptyHolder.transform, 0, 0);
            list.Trailer = emptyHolder;

            // Right: preview of the highlighted preset (or of the current loadout on the save row).
            var right = Kit.Child("Preview", panel.transform);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(Pad + ListW + Tokens.Metrics.ColumnGap, Pad), new Vector2(-Pad, -top));
            KitHousing.Round(right);
            float p = Tokens.Space.XL, y = -p;
            pvIcon = Icons.Place(right.transform, TacticalIcons.CustomLoadout, new Vector2(0, 1), new Vector2(p, y - 34), PvIcon, Theme.TextPrimary);
            if (pvIcon != null) pvIcon.rectTransform.pivot = new Vector2(0, 0.5f);
            float tx = p + PvIcon + Tokens.Space.M;
            pvName = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(tx, y - 40), new Vector2(-p - 260, y));
            KitFitLabel.Attach(pvName);
            pvMeta = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(tx, y - 68), new Vector2(-p, y - 42));
            // Compatibility status, top right (icon + word, never color alone).
            var st = Kit.Child("Status", right.transform);
            Kit.Fill(st, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-p - 260, y - 34), new Vector2(-p, y));
            var shl = st.AddComponent<HorizontalLayoutGroup>();
            shl.childAlignment = TextAnchor.MiddleRight; shl.childControlWidth = true; shl.childControlHeight = true; shl.childForceExpandWidth = false; shl.childForceExpandHeight = false;
            pvStatus = KitControls.Status(st.transform, StatusKind.Confirmed, "Compatible");
            y -= 68 + Tokens.Space.M;
            var div = Kit.Child("Divider", right.transform);
            Kit.Fill(div, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, y - 1), new Vector2(-p, y));
            Kit.Img(div, Theme.Divider, false);
            y -= Tokens.Space.S;
            float bottomH = Tokens.Metrics.PrimaryButtonHeight + 44;
            var slots = Kit.Child("Slots", right.transform);
            Kit.Fill(slots, Vector2.zero, Vector2.one, new Vector2(p, p + bottomH), new Vector2(-p, y));
            var svl = slots.AddComponent<VerticalLayoutGroup>();
            svl.spacing = 0; svl.childControlWidth = true; svl.childControlHeight = true; svl.childForceExpandHeight = false; svl.childForceExpandWidth = true;
            for (int i = 0; i < LoadoutPreset.SlotCount; i++) slotRows.Add(MakeSlotRow(slots.transform));
            slotRows[Presets.Back].go.transform.SetSiblingIndex(1);      // under the primary

            pvSummary = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(p, p + Tokens.Metrics.PrimaryButtonHeight + 8), new Vector2(-p, p + bottomH));
            pvSummary.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Explicit actions for the previewed preset (mouse); the controller has A / X / View for the same (UX-04d).
            var br = Kit.Child("Buttons", right.transform);
            Kit.Fill(br, new Vector2(0, 0), new Vector2(1, 0), new Vector2(p, p), new Vector2(-p, p + Tokens.Metrics.PrimaryButtonHeight));
            var bhl = br.AddComponent<HorizontalLayoutGroup>();
            bhl.childAlignment = TextAnchor.MiddleRight; bhl.spacing = Tokens.Space.M; bhl.childControlWidth = true; bhl.childControlHeight = true; bhl.childForceExpandWidth = false; bhl.childForceExpandHeight = true;
            moreBtn = Kit.Button(br.transform, "MORE", Kit.Style.Secondary, () => { var f = Previewed(); if (f != null) More(f); }, 140);
            dupBtn = Kit.Button(br.transform, "DUPLICATE", Kit.Style.Secondary, () => { var f = Previewed(); if (f != null) Duplicate(f); }, 190);
            editBtn = Kit.Button(br.transform, "EDIT", Kit.Style.Secondary, () => { var f = Previewed(); if (f != null) Edit(f); }, 140);
            applyBtn = Kit.Button(br.transform, "APPLY", Kit.Style.Primary, () => { var f = Previewed(); if (f != null) ApplyFlow(f); }, 260);
            applyLbl = applyBtn.GetComponentInChildren<Text>();
            saveCurBtn = Kit.Button(br.transform, "SAVE AS PRESET", Kit.Style.Primary, () => SaveFlow(), 300);

            Kit.Button(ActionRow, "CLOSE", Kit.Style.Secondary, () => Close(), 200);
        }

        static SlotRow MakeSlotRow(Transform parent)
        {
            var r = new SlotRow();
            r.go = Kit.Child("Slot", parent);
            r.go.AddComponent<LayoutElement>().preferredHeight = SlotH;
            r.pic = Kit.Picture(r.go.transform, new Vector2(0, 4), new Vector2(96, -4), new Vector2(0, 0), new Vector2(0, 1));
            r.slot = Kit.Label(r.go.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.72f, 1), new Vector2(112, 2), new Vector2(0, -4));
            r.name = Kit.Label(r.go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(0.72f, 0.5f), new Vector2(112, 4), new Vector2(0, -2));
            r.note = Kit.Label(r.go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.Warning, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(112, 2), new Vector2(0, -4));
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
            float cp = Tokens.Metrics.CardPadding, tx = cp + 4 + RowIcon + Tokens.Space.M;
            var ic = Icons.Place(go.transform, TacticalIcons.CustomLoadout, new Vector2(0, 0.5f), new Vector2(cp + 4, 0), RowIcon, Theme.TextPrimary);
            if (ic != null) { ic.rectTransform.pivot = new Vector2(0, 0.5f); ic.name = "Icon"; }
            var n = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(tx, 0), new Vector2(-(cp + Tokens.Metrics.CheckIndicator + 8), -4));
            n.name = "Name";
            var s = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(tx, 4), new Vector2(-cp, -2));
            s.name = "Summary";
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var p = shownList[i];
            var c = CheckOf(p);
            bool isDefault = PresetStore.Memory.DefaultFor(armyKey) == p.Id;
            go.transform.Find("Name").GetComponent<Text>().text = p.Name;
            var ic = go.transform.Find("Icon");
            if (ic != null) { var sp = Icons.Get(TacticalIcons.Loadout(p.Icon)); var img = ic.GetComponent<Image>(); if (sp != null && img.sprite != sp) img.sprite = sp; }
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
            var src = Source;
            string def = PresetStore.Memory.DefaultFor(armyKey);
            shownList = Presets.Filter(src, filter, armyKey, CheckOf, def);
            list.SetCount(shownList.Count);
            sub.text = (armyLabel.Length > 0 ? armyLabel + "  ·  " : "") + src.Count + (src.Count == 1 ? " preset" : " presets") + "  ·  saved in BepInEx/Reloaded/Loadouts";
            BuildEmpty(src.Count);
            int at = focus != null ? shownList.IndexOf(focus) : -1;
            if (at < 0 && shownList.Count > 0 && focus == null) at = 0;
            if (at >= 0) list.Focus(at); else MenuNav.RequestFocus(saveRow);
            previewKey = "none";
        }

        // Empty states (UX-04d): no presets at all (action: save the current loadout) or none in this filter (action: show all).
        void BuildEmpty(int total)
        {
            Kit.Clear(emptyHolder.transform);
            bool empty = shownList.Count == 0;
            emptyHolder.SetActive(empty);
            if (!empty) return;
            GameObject es;
            if (total == 0)
                es = KitControls.EmptyState(emptyHolder.transform, EmptyKind.Empty, "No saved presets yet", "Save your current loadout to reuse it on any deploy screen. Saving never changes what you have equipped.", "SAVE CURRENT LOADOUT", () => SaveFlow(), IconId.Save, 340);
            else if (filter == PresetFilter.ThisArmy)
                es = KitControls.EmptyState(emptyHolder.transform, EmptyKind.Filtered, "No presets for " + (armyLabel.Length > 0 ? armyLabel : "this army"), "Make a preset army-only with More, or when you save one.", "SHOW ALL PRESETS", () => { filter = PresetFilter.All; Rebuild(null); }, null, 300);
            else
                es = KitControls.EmptyState(emptyHolder.transform, EmptyKind.Filtered, "No preset has everything available", "Presets with missing or restricted items are under ALL PRESETS. Applying one explains what stays.", "SHOW ALL PRESETS", () => { filter = PresetFilter.All; Rebuild(null); }, null, 300);
            es.AddComponent<LayoutElement>().minHeight = 320;
        }

        LoadoutPreset FocusedPreset()
        {
            int i = list.IndexOf(MenuNav.CurrentFocus);
            return i >= 0 && i < shownList.Count ? shownList[i] : null;
        }

        // The preset the preview shows (the buttons act on it, also when the mouse moved focus away).
        LoadoutPreset Previewed() => FocusedPreset() ?? previewKey as LoadoutPreset;

        public override void Tick()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Close(); return; }
            var f = FocusedPreset();
            object key = f != null ? (object)f : MenuNav.CurrentFocus == saveRow || shownList.Count == 0 ? (object)"current" : previewKey;
            if (key == previewKey) return;
            previewKey = key;
            if (f != null) Preview(f); else if (key is LoadoutPreset lp) Preview(lp); else PreviewCurrent();
        }

        void SetIcon(string id)
        {
            if (pvIcon == null) return;
            var sp = Icons.Get(TacticalIcons.Loadout(id));
            if (sp != null) pvIcon.sprite = sp;
        }

        void ShowButtons(bool preset)
        {
            foreach (var b in new[] { applyBtn, editBtn, dupBtn, moreBtn }) b.gameObject.SetActive(preset);
            saveCurBtn.gameObject.SetActive(!preset);
        }

        void Preview(LoadoutPreset p)
        {
            var c = CheckOf(p);
            bool isDefault = PresetStore.Memory.DefaultFor(armyKey) == p.Id;
            SetIcon(p.Icon);
            pvName.text = p.Name.ToUpperInvariant();
            pvMeta.text = Presets.AssociationText(p) + (isDefault ? "  ·  Default for " + armyLabel : "") + (c.InUse ? "  ·  In use" : "");
            int n = c.UnavailableCount;
            pvStatus.SetActive(true);
            KitControls.SetStatus(pvStatus, c.InUse ? StatusKind.Confirmed : n == 0 ? StatusKind.Confirmed : StatusKind.Warning,
                c.InUse ? "Equipped" : n == 0 ? "Compatible" : n + " unavailable");
            bool large = c.Slots[Presets.Gear2].Weapon != null && c.Slots[Presets.Gear2].Weapon.Kind == SlotKind.LargeGear;
            for (int i = 0; i < slotRows.Count; i++)
            {
                var r = slotRows[i]; var s = c.Slots[i]; var it = p.Items[i];
                bool hide = s.State == PresetSlotState.NotSaved && (!p.Stored[i] && i >= Presets.Grenade || (i < Presets.Grenade || i == Presets.Back) && !PresetStore.SlotOn(i));
                bool covered = i == Presets.Gear3 && large;   // large gear takes slots 4 and 5
                bool show = !hide && !covered;
                if (r.go.activeSelf != show) r.go.SetActive(show);
                r.slot.text = Presets.SlotTitle(i, large && i == Presets.Gear2, ExtraSlots.Three);
                r.name.text = !p.Stored[i] ? "Not saved (keeps the current item)" : it == null ? "Nothing" : GunKit.Called(it.Name);
                r.name.color = s.Unavailable || s.State == PresetSlotState.NotSaved ? Theme.TextSecondary : Theme.TextPrimary;
                // Unavailable: the reason takes the slot label's line.
                r.note.text = s.Unavailable ? r.slot.text + "  ·  " + s.Reason : "";
                if (s.Unavailable) r.slot.text = "";
                r.note.color = s.State == PresetSlotState.Missing ? Theme.Danger : Theme.Warning;
                SetState(r.state, s.State);
                var e = s.Weapon != null ? s.Weapon.Ref as Entry : null;
                Kit.SetPicture(r.pic, e != null ? WeaponPicker.SpriteOf(e) : it == null && p.Stored[i] ? WeaponPicker.NothingSprite : null);
            }
            pvSummary.text = c.InUse ? "This preset is equipped." : n == 0 ? "Everything is available. Applying changes your current loadout, not the preset."
                : n + (n == 1 ? " item is" : " items are") + " unavailable. Applying keeps your current item in " + (n == 1 ? "that slot" : "those slots") + "; the preset keeps " + (n == 1 ? "it" : "them") + ".";
            pvSummary.color = n == 0 ? Theme.TextSecondary : Theme.Warning;
            ShowButtons(true);
            applyLbl.text = c.InUse ? "EQUIPPED" : n == 0 ? "APPLY" : "REVIEW & APPLY";
            Kit.SetEnabled(applyBtn, !c.InUse, Kit.Style.Primary);   // 0.84.1: nothing to apply when it is already equipped
        }

        void PreviewCurrent()
        {
            var cur = PresetStore.CurrentSlots();
            SetIcon(TacticalIcons.CustomLoadout);
            pvName.text = "YOUR CURRENT LOADOUT";
            pvMeta.text = "What you have equipped now";
            pvStatus.SetActive(false);
            var lo = LoadoutDiag.Current();
            bool large = lo != null && LoadoutRules.IsLarge(LoadoutDiag.KindOf(lo.Gear2)) && lo.Gear2 != null;
            for (int i = 0; i < slotRows.Count; i++)
            {
                var r = slotRows[i];
                bool on = PresetStore.SlotOn(i);
                bool show = on && !(i == Presets.Gear3 && large);
                if (r.go.activeSelf != show) r.go.SetActive(show);
                var e = cur[i] as Entry;
                r.slot.text = Presets.SlotTitle(i, large && i == Presets.Gear2, ExtraSlots.Three);
                r.name.text = e != null ? GunKit.Called(e.name) : "Nothing"; r.name.color = Theme.TextPrimary;
                r.note.text = ""; r.state.text = "";
                Kit.SetPicture(r.pic, e != null ? WeaponPicker.SpriteOf(e) : WeaponPicker.NothingSprite);
            }
            pvSummary.text = "Save it as a preset to reuse it. The weapons themselves are chosen in the weapon list.";
            pvSummary.color = Theme.TextSecondary;
            ShowButtons(false);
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

        // Apply from anywhere (this screen, the deploy screen's preset card): equipped -> says so; everything
        // available -> applies; otherwise the confirm lists what can't be applied, what stays, and that the saved
        // preset keeps everything. done runs after an apply. Applying never writes the preset file.
        internal static void QuickApply(LoadoutPreset p, Action done)
        {
            if (p == null) return;
            PresetStore.EnsureLoaded();
            var c = PresetStore.Check(p);
            if (c.InUse) { Toast.Show("Already equipped"); return; }
            Action apply = () =>
            {
                var kept = PresetStore.Apply(p);
                Toast.Show(kept.Count == 0 ? "Preset applied" : "Preset applied, " + kept.Count + " kept");
                if (done != null) done();
            };
            if (c.Compatible) { apply(); return; }
            ApplyConfirm(p, c, apply);
        }

        static void ApplyConfirm(LoadoutPreset p, PresetCheck c, Action apply)
        {
            var cur = PresetStore.CurrentSlots();
            var lines = Presets.UnavailableLines(p, c, i => cur[i] is Entry e ? GunKit.Called(e.name) : "nothing", ExtraSlots.Three);
            int avail = c.Slots.Count(s => s.Available && s.State != PresetSlotState.Equipped);
            int n = c.UnavailableCount;
            string head = n + (n == 1 ? " item can't be applied" : " items can't be applied") + " here. " + (n == 1 ? "That slot keeps" : "Those slots keep") + " what you have now:";
            string tail = "The saved preset is not changed: it keeps every item, so they apply again when the pack is back or the army allows them.";
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(avail > 0 ? "Apply the " + avail + " available " + (avail == 1 ? "item" : "items") : "Apply anyway (nothing changes)", apply),
                new KeyValuePair<string, Action>("Edit preset first", () => QuickEdit(p, null)),
                new KeyValuePair<string, Action>("Cancel", null),
            };
            ActionMenu.Show("Apply \"" + p.Name + "\"?", head + "\n" + string.Join("\n", lines.ToArray()) + "\n\n" + tail, items);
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

        // "+ Save current loadout" from the deploy screen: the manager opens on the save form (one save path).
        internal static void ShowAndSave()
        {
            Show();
            if (Instance.IsOpen) Instance.SaveFlow();
        }

        // UX-04d: the one save form, filled from the current loadout.
        void SaveFlow()
        {
            string suggestion = Presets.UniqueName((armyLabel.Length > 0 ? armyLabel + " " : "") + "loadout", Source);
            var eq = PresetStore.FromCurrent(suggestion, false);
            PresetSaveForm.Show("SAVE CURRENT LOADOUT", eq, new PresetForm { Name = suggestion }, armyKey, armyLabel, saved => Rebuild(saved));
        }

        // DUPLICATE: the same form, filled from the preset (its equipment, icon and army; missing items stay).
        void Duplicate(LoadoutPreset p)
        {
            bool other = !p.Global && p.ArmyKey != armyKey;
            var f = new PresetForm { Name = Presets.UniqueName(p.Name + " copy", PresetStore.All), Icon = p.Icon, ForArmy = !p.Global };
            PresetSaveForm.Show("DUPLICATE PRESET", p, f, other ? p.ArmyKey : armyKey, other ? p.ArmyLabel : armyLabel, saved => Rebuild(saved));
        }

        // Edit (X): slot by slot with the equipment browser (PresetEditor); saving returns here.
        void Edit(LoadoutPreset p) => PresetEditor.Edit(p, saved => Rebuild(saved));

        void Rename(LoadoutPreset p) => RenameStep(p, p.Name);

        void RenameStep(LoadoutPreset p, string start)
        {
            RenameBox.Show("Rename preset", start, name =>
            {
                name = Presets.CleanName(name);
                if (name.Length == 0 || name == p.Name) return;
                LoadoutPreset clash;
                if (Presets.NameState(name, PresetStore.All, p.Id, out clash) == PresetNameState.Duplicate)
                {
                    string free = Presets.UniqueName(name, PresetStore.All, p.Id);
                    string typed = name;
                    ActionMenu.Show("\"" + clash.Name + "\" already exists", "Two presets can't share a name. Renaming never replaces another preset.", new List<KeyValuePair<string, Action>>
                    {
                        new KeyValuePair<string, Action>("Use \"" + free + "\"", () => DoRename(p, free)),
                        new KeyValuePair<string, Action>("Choose another name", () => RenameStep(p, typed)),
                        new KeyValuePair<string, Action>("Cancel", null),
                    });
                    return;
                }
                DoRename(p, name);
            }, Presets.MaxName);
        }

        void DoRename(LoadoutPreset p, string name)
        {
            p.Name = name;
            PresetStore.Save(p);
            Rebuild(p);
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

        void ReplaceWithCurrent(LoadoutPreset p)
        {
            ActionMenu.Show("Replace \"" + p.Name + "\"?", "Its equipment becomes your current loadout. Name, icon, army and default stay. This can't be undone.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep it", null),
                new KeyValuePair<string, Action>("Replace with current loadout", () => { PresetStore.ReplaceWithCurrent(p); Rebuild(p); Toast.Show("Preset updated"); }),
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
            Presets.ApplyDefault(PresetStore.Memory, armyKey, p.Id, on);
            PresetStore.SaveMemory();
            Rebuild(p);
        }

        // View / MORE: contextual management (Apply, Edit and Save current have their own buttons).
        void More(LoadoutPreset p)
        {
            bool isDefault = armyKey.Length > 0 && PresetStore.Memory.DefaultFor(armyKey) == p.Id;
            bool mine = !p.Global && p.ArmyKey == armyKey;
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Duplicate", () => Duplicate(p)),
                new KeyValuePair<string, Action>("Rename", () => Rename(p)),
                new KeyValuePair<string, Action>("Change icon", () => PresetIconPicker.Show(p.Name, Presets.AssociationText(p), p.Icon, icon =>
                {
                    if (icon == TacticalIcons.Loadout(p.Icon) && p.Icon.Length > 0) return;
                    p.Icon = icon; PresetStore.Save(p); Rebuild(p); Toast.Show("Icon saved");
                })),
                new KeyValuePair<string, Action>("Replace with current loadout", () => ReplaceWithCurrent(p)),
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

        // ---------- capture tour (display only; Base closes the screen, OnHidden drops the fixture) ----------
        internal void TourState(string state)
        {
            if (state == "empty") { tourFixture = new List<LoadoutPreset>(); filter = PresetFilter.All; Rebuild(null); return; }
            if (state == "filtered-empty") { tourFixture = new List<LoadoutPreset>(PresetStore.All); filter = PresetFilter.ThisArmy; tourFixture.RemoveAll(x => !x.Global && x.ArmyKey == armyKey); Rebuild(null); return; }
            if (state == "incompatible" || state == "apply-confirm")
            {
                var bad = TourIncompatible();
                tourFixture = new List<LoadoutPreset>(PresetStore.All) { bad };
                filter = PresetFilter.All;
                Rebuild(bad);
                if (state == "apply-confirm") { checks.Remove(bad); ApplyConfirm(bad, PresetStore.Check(bad), null); }
                return;
            }
            if (state == "more") { var p = FocusedPreset(); if (p != null) More(p); return; }
            if (state == "save-row") { MenuNav.RequestFocus(saveRow); return; }
            if (state == "save-form") { SaveFlow(); return; }
            if (state == "save-duplicate")
            {
                var taken = PresetStore.All.Count > 0 ? PresetStore.All[0].Name : "Assault";
                var eq = PresetStore.FromCurrent(taken, false);
                PresetSaveForm.Show("SAVE CURRENT LOADOUT", eq, new PresetForm { Name = taken, Icon = "loadout.assault", Default = armyKey.Length > 0 }, armyKey, armyLabel, null);
                return;
            }
        }

        // A display-only preset: the current primary (OK), a weapon from a removed pack (missing) and, when this army
        // bans something, a restricted weapon. Never saved (the tour refuses saving and applying).
        LoadoutPreset TourIncompatible()
        {
            var cur = PresetStore.CurrentSlots();
            var p = new LoadoutPreset { Id = "tour-incompatible", Name = "Tour: Partly unavailable", Icon = "loadout.recon" };
            p.Stored[Presets.Primary] = true; p.Items[Presets.Primary] = PresetStore.ItemOf(cur[Presets.Primary] as Entry);
            p.Stored[Presets.Secondary] = true; p.Items[Presets.Secondary] = new PresetItem { Name = "Removed Pistol", Pack = "Removed Pack", WorkshopId = "999" };
            var banned = PresetStore.Catalog().Values.FirstOrDefault(w => !w.Allowed && w.Kind == SlotKind.Gear);
            p.Stored[Presets.Gear1] = true; p.Items[Presets.Gear1] = banned != null ? new PresetItem { Name = banned.Name, Pack = banned.Pack, WorkshopId = banned.WorkshopId } : null;
            p.Stored[Presets.Gear2] = true; p.Items[Presets.Gear2] = PresetStore.ItemOf(cur[Presets.Gear2] as Entry);
            p.Stored[Presets.Gear3] = true; p.Items[Presets.Gear3] = PresetStore.ItemOf(cur[Presets.Gear3] as Entry);
            return p;
        }

        public override void OnHidden() { if (tourFixture != null) filter = PresetFilter.All; tourFixture = null; }

        // ---------- input (UX-04d: A apply, X edit, Y save current, View more, LB / RB filter, B back) ----------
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
            else return false;
            return true;
        }

        // The preview is not a navigation region (as the UX-04c browser's details): Left / Right on the list stay put.
        public override bool OnDirection(Vector2 d)
        {
            var f = MenuNav.CurrentFocus;
            if (Mathf.Abs(d.x) > Mathf.Abs(d.y) && (FocusedPreset() != null || f == saveRow)) return true;
            return false;
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Y)) { SaveFlow(); return true; }
            var p = FocusedPreset();
            if (p == null) return false;
            if (pad.Pressed(Btn.X)) { Edit(p); return true; }
            if (pad.Pressed(Btn.Back)) { More(p); return true; }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            bool onPreset = FocusedPreset() != null;
            bool inUse = onPreset && CheckOf(FocusedPreset()).InUse;
            if (!inUse) p.Add(new KeyValuePair<string, string>("A", onPreset ? "Apply" : focus == saveRow ? "Save current" : "Select"));
            if (onPreset)
            {
                p.Add(new KeyValuePair<string, string>("X", "Edit"));
                p.Add(new KeyValuePair<string, string>("View", "More"));
            }
            p.Add(new KeyValuePair<string, string>("Y", "Save current"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Filter"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
