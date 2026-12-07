// Rebuilt weapon picker (Interface.ModernWeaponPicker): a card grid with category tabs, a weapon
// source filter and favorites, plus a details panel for the highlighted weapon. Drawn on its own
// canvas over the game's picker (which is hidden while ours is up); picking calls the game's own
// LoadoutUi.WeaponSelected / CancelWeaponSelection, so loadouts, team rules and mods behave as before.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    // Right-click a weapon card to favorite it (a plain component, so controller navigation never stops on it).
    internal class FavClick : MonoBehaviour, IPointerClickHandler
    {
        public Entry entry;
        public void OnPointerClick(PointerEventData d) { if (d.button == PointerEventData.InputButton.Right) WeaponPicker.ToggleFavorite(entry); }
    }

    internal static class WeaponPicker
    {
        static ConfigEntry<bool> on;
        static ConfigEntry<string> favorites;
        static readonly MethodInfo shouldRemove = AccessTools.Method(typeof(WeaponSelectionUi), "ShouldRemoveWeapon");
        static readonly FieldInfo currentEntryField = AccessTools.Field(typeof(WeaponSelectionUi), "currentEntry");

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Interface", "ModernWeaponPicker", true, "Weapon picker with a card grid, details panel, favorites and a weapon pack filter (needs Rebuilt Screens). Off keeps the game's picker.");
            favorites = c.Bind("Game", "FavoriteWeapons", "", "Favorite weapons (names separated by |). Toggle with R3, or right-click a card.");
            on.SettingChanged += (s, e) => Close();
        }

        public static bool Active => root != null && root.activeSelf;

        // ---------- state ----------
        static GameObject root;
        static WeaponSelectionUi ui;
        static CanvasGroup hiddenGame;
        static Font font;
        static Text title, subtitle, detailName, detailMeta, detailStats, detailTags;
        static Image detailImage;
        static RectTransform tabContent, chipContent, gridContent;
        static ScrollRect gridScroll;
        static readonly List<string> tabNames = new List<string>();
        static readonly Dictionary<string, List<Entry>> tabEntries = new Dictionary<string, List<Entry>>();
        static readonly List<string> sources = new List<string>();
        static int tab, source;
        static Entry equipped;
        static int targetSlot = -1;                 // LoadoutUi slot being picked for (0-4), -1 = mod's extra slot
        static Loadout<Entry> before;               // the loadout when the picker opened
        static GameObject returnFocus;              // the slot button that opened the picker
        static Text emptyText, effectText;
        static readonly Dictionary<GameObject, Entry> cardEntry = new Dictionary<GameObject, Entry>();
        static readonly HashSet<GameObject> cardSet = new HashSet<GameObject>();
        const string AllTab = "ALL", FavTab = "★ FAVORITES", AllSources = "ALL PACKS";

        static HashSet<string> Favs => new HashSet<string>((favorites.Value ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        static void SetFav(Entry e, bool fav)
        {
            var f = Favs; if (fav) f.Add(e.name); else f.Remove(e.name);
            favorites.Value = string.Join("|", f.ToArray());
        }

        // ---------- per frame ----------
        public static void Tick()
        {
            if (!Skin.RebuiltScreens || !on.Value) { if (root != null) Close(); RestoreGame(); return; }
            WeaponSelectionUi open = null;
            if (LoadoutUi.instance != null)
                foreach (var w in new[] { LoadoutUi.instance.primaryWeaponSelection, LoadoutUi.instance.secondaryWeaponSelection, LoadoutUi.instance.gearWeaponSelection })
                {
                    if (w == null) continue;
                    // The game's pickers stay invisible all the time, so they never flash up before ours.
                    var cg = w.GetComponent<CanvasGroup>() ?? w.gameObject.AddComponent<CanvasGroup>();
                    if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false; if (!hiddenAll.Contains(cg)) hiddenAll.Add(cg); }
                    if (open == null && LoadoutUi.IsOpen() && w.gameObject.activeInHierarchy) open = w;
                }
            if (open == null) { if (Active) Close(); return; }
            if (!Active || ui != open) Open(open);
            UpdateDetails();
            if (Input.GetKeyDown(KeyCode.Backspace)) { Cancel(); return; }
            var pad = Plugin.Pad;
            if (pad != null && pad.Connected)
            {
                if (pad.Pressed(Btn.Y)) CycleSource();
                if (pad.Pressed(Btn.RStick) && MenuNav.CurrentFocus != null && cardEntry.TryGetValue(MenuNav.CurrentFocus, out var fe) && fe != null)
                { SetFav(fe, !Favs.Contains(fe.name)); RebuildKeepFocus(fe); }
            }
        }

        static readonly List<CanvasGroup> hiddenAll = new List<CanvasGroup>();
        static void RestoreGame()
        {
            foreach (var cg in hiddenAll) if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = true; cg.interactable = true; }
            hiddenAll.Clear();
        }

        static void Close()
        {
            bool was = Active;
            hiddenGame = null;
            if (root != null) root.SetActive(false);
            ui = null;
            if (was) RestoreFocus();
        }

        public static void Cancel()
        {
            LoadoutDiag.Log("cancel " + SlotTitle() + " (loadout unchanged: " + LoadoutDiag.Describe(LoadoutDiag.Current()) + ")");
            if (LoadoutUi.instance != null) LoadoutUi.instance.CancelWeaponSelection();
            Close();
        }

        // Back to the slot you opened the picker from. Large gear swaps the game's gear 4/5 buttons for one
        // big button, so fall back to whichever of those is showing now.
        static void RestoreFocus()
        {
            var lo = LoadoutUi.instance;
            GameObject go = returnFocus;
            if ((go == null || !go.activeInHierarchy) && lo != null && targetSlot >= LoadoutRules.Gear1)
            {
                if (lo.largeGear2Button != null && lo.largeGear2Button.gameObject.activeInHierarchy && targetSlot != LoadoutRules.Gear1) go = lo.largeGear2Button.gameObject;
                else if (lo.gear2Button != null && lo.gear2Button.gameObject.activeInHierarchy) go = lo.gear2Button.gameObject;
            }
            if (go != null) { MenuNav.RequestFocus(go); LoadoutDiag.Log("focus back to " + go.name); }
            returnFocus = null;
        }

        static string SlotTitle()
        {
            if (targetSlot < 0) return ExtraSlots.pending != ExtraSlots.Kind.None ? ExtraSlots.Title(ExtraSlots.pending) : "?";
            return LoadoutRules.SlotLabel(targetSlot);
        }

        // Picking: the only path that changes the loadout (highlighting/previewing only updates the details pane).
        static void Confirm(Entry entry)
        {
            var lo = LoadoutUi.instance;
            if (lo == null || !Active) return;
            var extra = ExtraSlots.pending;
            if (extra == ExtraSlots.Kind.None)
            {
                int slot = LoadoutDiag.TargetSlot();
                if (slot != targetSlot) LoadoutDiag.Mismatch("picker opened for slot " + targetSlot + " but the game now targets " + slot);
                if (entry != null && !LoadoutRules.Eligible(slot, LoadoutDiag.KindOf(entry).Value))
                {
                    LoadoutDiag.Mismatch("refused " + entry.name + " (" + entry.slot + ") for " + LoadoutRules.SlotLabel(slot));
                    Toast.Show("CAN'T GO IN THIS SLOT");
                    return;
                }
                var predicted = LoadoutDiag.Current();
                if (predicted != null) LoadoutRules.Apply(predicted, slot, entry, LoadoutDiag.KindOf);
                LoadoutDiag.Log("select " + LoadoutDiag.Name(entry) + " for " + LoadoutRules.SlotLabel(slot) + "; before " + LoadoutDiag.Describe(LoadoutDiag.Current()));
                lo.WeaponSelected(entry);
                var after = LoadoutDiag.Current();
                LoadoutDiag.Log("after  " + LoadoutDiag.Describe(after));
                if (predicted != null && !predicted.SameAs(after)) LoadoutDiag.Mismatch("expected " + LoadoutDiag.Describe(predicted));
            }
            else lo.WeaponSelected(entry); // ExtraSlots.Picked (prefix) logs and saves it
            Close();
        }

        // ---------- data ----------
        static void Open(WeaponSelectionUi w)
        {
            ui = w;
            shownAny = false; // the details pane is redrawn for every opening (it may be a fresh UI after a map change)
            returnFocus = MenuNav.CurrentFocus;
            var extra = ExtraSlots.pending; // picking for the mod's grenade / binoculars slot
            targetSlot = extra != ExtraSlots.Kind.None ? -1 : LoadoutDiag.TargetSlot();
            before = LoadoutDiag.Current();
            // What's in the slot comes from the game's loadout. (WeaponSelectionUi.currentEntry is only
            // ever set once, for the primary picker, at match start, so it can't be trusted.)
            equipped = extra != ExtraSlots.Kind.None ? ExtraSlots.PendingEquipped : before != null && targetSlot >= 0 ? before.Get(targetSlot) : null;
            var gameEntry = currentEntryField != null ? currentEntryField.GetValue(w) as Entry : null;
            LoadoutDiag.Log("open " + SlotTitle() + " picker (" + w.name + ", slot type " + w.slot + "), in slot: " + LoadoutDiag.Name(equipped)
                + ", game picker's entry: " + LoadoutDiag.Name(gameEntry) + ", loadout " + LoadoutDiag.Describe(before) + ", from " + (returnFocus != null ? returnFocus.name : "-"));
            tabNames.Clear(); tabEntries.Clear(); sources.Clear();
            var tagged = WeaponManager.GetWeaponTagDictionary(w.slot, w.defaultTags, out var tags, false, GameManager.AllowTaleContent());
            var all = new List<Entry>();
            foreach (var t in tags)
            {
                var list = tagged[t].Where(e => e != null && !Removed(w, e) && ExtraSlots.Accepts(extra, e)).ToList();
                if (list.Count == 0) continue;
                tabNames.Add(t); tabEntries[t] = list;
                foreach (var e in list) if (!all.Contains(e)) all.Add(e);
            }
            tabNames.Insert(0, AllTab); tabEntries[AllTab] = all;
            var favSet = Favs;
            var favList = all.Where(e => favSet.Contains(e.name)).ToList();
            if (favList.Count > 0) { tabNames.Insert(0, FavTab); tabEntries[FavTab] = favList; }
            sources.Add(AllSources);
            foreach (var e in all) { string s = SourceName(e); if (!sources.Contains(s)) sources.Add(s); }
            source = 0;
            tab = tabNames.IndexOf(AllTab);
            if (equipped != null)
                for (int i = 0; i < tabNames.Count; i++)
                    if (tabNames[i] != AllTab && tabNames[i] != FavTab && tabEntries[tabNames[i]].Contains(equipped)) { tab = i; break; }

            EnsureUi();
            root.SetActive(true);
            // Hide the game's picker underneath (kept alive: its code still runs).
            hiddenGame = w.GetComponent<CanvasGroup>() ?? w.gameObject.AddComponent<CanvasGroup>();
            hiddenGame.alpha = 0f; hiddenGame.blocksRaycasts = false; hiddenGame.interactable = false;

            title.text = extra != ExtraSlots.Kind.None ? ExtraSlots.Title(extra) : targetSlot <= LoadoutRules.Secondary ? SlotName(w.slot) : "GEAR  ·  SLOT " + (targetSlot + 1);
            BuildTabs(); BuildChips(); BuildGrid();
            FocusEquipped();
        }

        static bool Removed(WeaponSelectionUi w, Entry e)
        {
            try { return shouldRemove != null && (bool)shouldRemove.Invoke(w, new object[] { e }); }
            catch { return false; }
        }

        internal static string SourceName(Entry e)
        {
            if (e.sourceMod == null || e.sourceMod == ModInformation.OfficialContent) return "Vanilla";
            return string.IsNullOrEmpty(e.sourceMod.title) ? "Mod" : e.sourceMod.title;
        }

        internal static string SlotName(WeaponManager.WeaponSlot s)
        {
            switch (s)
            {
                case WeaponManager.WeaponSlot.Primary: return "PRIMARY WEAPON";
                case WeaponManager.WeaponSlot.Secondary: return "SECONDARY WEAPON";
                case WeaponManager.WeaponSlot.LargeGear: return "LARGE GEAR";
                default: return "GEAR";
            }
        }

        static IEnumerable<Entry> Visible()
        {
            var list = tabEntries[tabNames[tab]];
            return source == 0 ? list : list.Where(e => SourceName(e) == sources[source]);
        }

        // ---------- building ----------
        static void EnsureUi()
        {
            if (root != null) return;
            root = new GameObject("RF Weapon Picker", typeof(RectTransform));
            var cv = root.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 12;
            var sc = root.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            var anyText = LoadoutUi.instance != null ? LoadoutUi.instance.GetComponentInChildren<Text>(true) : null;
            font = anyText != null ? anyText.font : Resources.GetBuiltinResource<Font>("Arial.ttf");

            var bg = Child("Backdrop", root.transform);
            Fill(bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Img(bg, new Color(0.04f, 0.045f, 0.06f, 0.97f), false).raycastTarget = true;

            var t = Child("Title", root.transform);
            Fill(t, new Vector2(0, 1), new Vector2(0.65f, 1), new Vector2(64, -96), new Vector2(0, -36));
            title = Txt(t, "", 44, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var accent = Child("Accent", root.transform);
            Fill(accent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(66, -106), new Vector2(130, -101));
            Img(accent, Skin.Accent, true);
            var st = Child("Subtitle", root.transform);
            Fill(st, new Vector2(0, 1), new Vector2(0.65f, 1), new Vector2(64, -140), new Vector2(0, -110));
            subtitle = Txt(st, "", 19, FontStyle.Normal, new Color(0.75f, 0.77f, 0.8f), TextAnchor.UpperLeft);

            tabContent = HScroll("Tabs", new Vector2(48, -206), new Vector2(-640, -150));
            chipContent = HScroll("Packs", new Vector2(48, -254), new Vector2(-640, -214));

            // Grid.
            var gridPanel = Child("Grid", root.transform);
            Fill(gridPanel, new Vector2(0, 0), new Vector2(1, 1), new Vector2(48, 96), new Vector2(-640, -266));
            var vp = Child("Viewport", gridPanel.transform);
            Fill(vp, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>();
            Img(vp, new Color(0, 0, 0, 0.001f), false).raycastTarget = true;
            var content = Child("Content", vp.transform);
            gridContent = (RectTransform)content.transform;
            gridContent.anchorMin = new Vector2(0, 1); gridContent.anchorMax = new Vector2(1, 1); gridContent.pivot = new Vector2(0.5f, 1);
            gridContent.anchoredPosition = Vector2.zero; gridContent.sizeDelta = Vector2.zero;
            var gl = content.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(236, 172); gl.spacing = new Vector2(14, 14); gl.padding = new RectOffset(4, 4, 6, 6);
            gl.constraint = GridLayoutGroup.Constraint.Flexible;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            gridScroll = gridPanel.AddComponent<ScrollRect>();
            gridScroll.viewport = (RectTransform)vp.transform; gridScroll.content = gridContent;
            gridScroll.horizontal = false; gridScroll.movementType = ScrollRect.MovementType.Clamped; gridScroll.scrollSensitivity = 40f;
            var et = Child("Empty", gridPanel.transform);
            Fill(et, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -260), new Vector2(0, -200));
            emptyText = Txt(et, "", 20, FontStyle.Normal, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter);

            // Cancel for mouse users (controller: B, keyboard: Backspace). Esc is left alone: the game opens the pause menu with it.
            var cancel = Child("RF Cancel", root.transform);
            Fill(cancel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-268, -112), new Vector2(-48, -60));
            var cimg = Img(cancel, Theme.Interactive, true); cimg.raycastTarget = true;
            var cb = cancel.AddComponent<Button>(); cb.targetGraphic = cimg; Theme.Apply(cb, cimg.color);
            cb.onClick.AddListener(() => Cancel());
            var ct = Child("Text", cancel.transform);
            Fill(ct, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Txt(ct, "CANCEL", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

            // Details panel.
            var dp = Child("Details", root.transform);
            Fill(dp, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-600, 96), new Vector2(-48, -150));
            Img(dp, new Color(Skin.Panel.r, Skin.Panel.g, Skin.Panel.b, 1f), true);
            var di = Child("Image", dp.transform);
            Fill(di, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -270), new Vector2(-28, -28));
            detailImage = Img(di, Color.white, false); detailImage.preserveAspect = true;
            var dn = Child("Name", dp.transform);
            Fill(dn, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -330), new Vector2(-28, -284));
            detailName = Txt(dn, "", 34, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            var dm = Child("Meta", dp.transform);
            Fill(dm, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -364), new Vector2(-28, -334));
            detailMeta = Txt(dm, "", 18, FontStyle.Normal, new Color(0.75f, 0.77f, 0.8f), TextAnchor.UpperLeft);
            var de = Child("Effect", dp.transform);
            Fill(de, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -410), new Vector2(-28, -370));
            effectText = Txt(de, "", 17, FontStyle.Bold, Skin.Accent, TextAnchor.UpperLeft);
            effectText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ds = Child("Stats", dp.transform);
            Fill(ds, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -650), new Vector2(-28, -420));
            detailStats = Txt(ds, "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            detailStats.lineSpacing = 1.25f; detailStats.supportRichText = true;
            var dt = Child("Tags", dp.transform);
            Fill(dt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 24), new Vector2(-28, 80));
            detailTags = Txt(dt, "", 16, FontStyle.Normal, new Color(0.6f, 0.62f, 0.66f), TextAnchor.LowerLeft);
            detailTags.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        static RectTransform HScroll(string name, Vector2 offMin, Vector2 offMax)
        {
            var panel = Child(name, root.transform);
            Fill(panel, new Vector2(0, 1), new Vector2(1, 1), offMin, offMax);
            var vp = Child("Viewport", panel.transform);
            Fill(vp, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>();
            Img(vp, new Color(0, 0, 0, 0.001f), false).raycastTarget = true;
            var content = Child("Content", vp.transform);
            var rt = (RectTransform)content.transform;
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
            var hl = content.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            content.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = panel.AddComponent<ScrollRect>();
            sr.viewport = (RectTransform)vp.transform; sr.content = rt; sr.vertical = false; sr.horizontal = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;
            return rt;
        }

        static void Clear(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--) { var c = rt.GetChild(i).gameObject; c.SetActive(false); UnityEngine.Object.Destroy(c); }
        }

        static void BuildTabs()
        {
            Clear(tabContent);
            for (int i = 0; i < tabNames.Count; i++)
            {
                int idx = i;
                var go = Pill(tabContent, tabNames[i], 20, i == tab, () => { tab = idx; BuildTabs(); BuildGrid(); FocusTab(); }, true);
                go.name = "RF Tab " + tabNames[i];
            }
        }

        static void BuildChips()
        {
            Clear(chipContent);
            for (int i = 0; i < sources.Count; i++)
            {
                int idx = i;
                Pill(chipContent, sources[i], 15, i == source, () => { source = idx; BuildChips(); BuildGrid(); }, false);
            }
        }

        static void CycleSource()
        {
            if (sources.Count < 2) return;
            source = (source + 1) % sources.Count;
            BuildChips(); BuildGrid(); FocusFirst();
        }

        public static void CycleTab(int dir)
        {
            if (tabNames.Count < 2) return;
            tab = (tab + dir + tabNames.Count) % tabNames.Count;
            BuildTabs(); BuildGrid(); FocusFirst();
            // Bring the tab into view.
            var tr = tabContent.childCount > tab ? tabContent.GetChild(tab) as RectTransform : null;
            var sr = tabContent.GetComponentInParent<ScrollRect>();
            if (tr != null && sr != null)
            {
                Canvas.ForceUpdateCanvases();
                float vw = sr.viewport.rect.width, cw = tabContent.rect.width;
                if (cw > vw) sr.horizontalNormalizedPosition = Mathf.Clamp01((tr.anchoredPosition.x - vw / 2f) / (cw - vw));
            }
        }

        static GameObject Pill(RectTransform parent, string label, int size, bool selected, Action click, bool tabStyle)
        {
            var go = Child("Pill", parent);
            var le = go.AddComponent<LayoutElement>();
            var img = Img(go, tabStyle ? new Color(1, 1, 1, selected ? 0.15f : 0.045f) : (selected ? Theme.Accent : new Color(1, 1, 1, 0.1f)), true);
            img.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            Theme.Apply(b, img.color);
            b.onClick.AddListener(() => click());
            var t = Child("Text", go.transform);
            Fill(t, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-18, 0));
            var txt = Txt(t, label, size, FontStyle.Bold, tabStyle ? (selected ? Color.white : new Color(1, 1, 1, 0.5f)) : (selected ? new Color(0.07f, 0.07f, 0.08f) : new Color(1, 1, 1, 0.8f)), TextAnchor.MiddleCenter);
            le.preferredWidth = Mathf.Max(tabStyle ? 140 : 90, txt.preferredWidth + 40);
            if (tabStyle)
            {
                // Underline named like the game's so the shared tab logic can read it.
                var u = Child("Selection Panel", go.transform);
                Fill(u, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 2), new Vector2(-14, 6));
                var ui2 = Img(u, Skin.Accent, true); ui2.enabled = selected;
            }
            return go;
        }

        static void BuildGrid()
        {
            Clear(gridContent);
            cardEntry.Clear(); cardSet.Clear();
            var favSet = Favs;
            int count = 0;
            AddCard(null, favSet);
            foreach (var e in Visible()) { AddCard(e, favSet); count++; }
            emptyText.text = count == 0 ? (source > 0 ? "No " + sources[source] + " weapons in " + tabNames[tab] + ".  Y: next weapon pack" : "No weapons here.") : "";
            subtitle.text = count + (count == 1 ? " weapon" : " weapons") + (source > 0 ? "  ·  " + sources[source] : "") + (equipped != null ? "  ·  equipped: " + equipped.name : "");
            gridScroll.verticalNormalizedPosition = 1f;
        }

        static void AddCard(Entry e, HashSet<string> favSet)
        {
            var go = Child(e == null ? "RF Card NOTHING" : "RF Card " + e.name, gridContent);
            bool isEquipped = e == equipped && (e != null || equipped == null);
            var bg = Img(go, Theme.Interactive, true); bg.raycastTarget = true;
            var b = go.AddComponent<Button>(); b.targetGraphic = bg;
            Theme.Apply(b, bg.color);
            var entry = e;
            b.onClick.AddListener(() => Confirm(entry));

            var im = Child("Image", go.transform);
            Fill(im, new Vector2(0, 0.28f), new Vector2(1, 1), new Vector2(18, 0), new Vector2(-18, -26));
            var image = Img(im, Color.white, false); image.preserveAspect = true;
            image.sprite = e != null ? SpriteOf(e) : LoadoutUi.instance != null ? LoadoutUi.instance.nothingSprite : null;
            if (image.sprite == null) image.enabled = false;

            var nm = Child("Name", go.transform);
            Fill(nm, new Vector2(0, 0), new Vector2(1, 0.28f), new Vector2(14, 8), new Vector2(-14, 0));
            var name = Txt(nm, e != null ? e.name.ToUpperInvariant() : "NOTHING", 17, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            name.horizontalOverflow = HorizontalWrapMode.Wrap; name.resizeTextForBestFit = true; name.resizeTextMinSize = 11; name.resizeTextMaxSize = 17;

            if (e != null)
            {
                // Rarity strip along the bottom.
                var rs = Child("Rarity", go.transform);
                Fill(rs, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 0), new Vector2(-14, 4));
                Img(rs, RarityColour(e), true);
                string src = SourceName(e);
                if (src != "Vanilla")
                {
                    var sg = Child("Source", go.transform);
                    Fill(sg, new Vector2(0, 1), new Vector2(0.75f, 1), new Vector2(12, -24), new Vector2(0, -6));
                    var stx = Txt(sg, src, 12, FontStyle.Normal, new Color(1, 1, 1, 0.45f), TextAnchor.UpperLeft);
                    stx.horizontalOverflow = HorizontalWrapMode.Wrap;
                }
                // Favorite star: just an indicator (R3, or right-click the card, toggles it).
                var star = Child("Fav", go.transform);
                Fill(star, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-38, -36), new Vector2(-6, -4));
                go.AddComponent<FavClick>().entry = entry;
                var stt = Child("Star", star.transform);
                Fill(stt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                bool fav = favSet.Contains(e.name);
                Txt(stt, fav ? "★" : "☆", 22, FontStyle.Normal, fav ? Skin.Accent : new Color(1, 1, 1, 0.25f), TextAnchor.MiddleCenter);
            }
            if (isEquipped)
            {
                var border = Child("Equipped", go.transform);
                Fill(border, Vector2.zero, Vector2.one, new Vector2(-3, -3), new Vector2(3, 3));
                // Green, so "in this slot" never looks like the orange controller highlight.
                var bi = Img(border, Theme.Success, false); bi.sprite = OutlineSprite(); bi.type = Image.Type.Sliced;
                var tag = Child("EquippedTag", go.transform);
                Fill(tag, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -30), new Vector2(110, -8));
                Img(tag, Theme.Success, true);
                var tt = Child("Text", tag.transform);
                Fill(tt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Txt(tt, "EQUIPPED", 12, FontStyle.Bold, new Color(0.07f, 0.07f, 0.08f), TextAnchor.MiddleCenter);
            }
            cardEntry[go] = e; cardSet.Add(go);
        }

        static Color RarityColour(Entry e)
        {
            int t = (int)e.modifiedTier;
            try { if (ColorScheme.rarityColors != null && t >= 0 && t < ColorScheme.rarityColors.Length) return ColorScheme.rarityColors[t]; } catch { }
            return new Color(0.6f, 0.6f, 0.6f);
        }

        static Sprite outline;
        static Sprite OutlineSprite()
        {
            if (outline != null) return outline;
            const int n = 64; const float r = 16f, w = 3f;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy); // distance past the inner corner circle
                    float edge = r - d;                    // >0 inside the rounded rect
                    float a = Mathf.Clamp01(edge + 0.5f) * Mathf.Clamp01(w - edge + 0.5f);
                    // straight edges
                    if (dx == 0f && dy == 0f) { float e2 = Mathf.Min(Mathf.Min(x + 0.5f, n - x - 0.5f), Mathf.Min(y + 0.5f, n - y - 0.5f)); a = Mathf.Clamp01(w - e2 + 0.5f); }
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            outline = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
            return outline;
        }

        // ---------- focus and details ----------
        static void FocusEquipped()
        {
            foreach (var kv in cardEntry) if (kv.Value == equipped) { MenuNav.RequestFocus(kv.Key); return; }
            FocusFirst();
        }

        static void FocusFirst()
        {
            // First real weapon (index 1 skips NOTHING) or NOTHING when the list is empty.
            GameObject first = null;
            for (int i = 0; i < gridContent.childCount; i++)
            {
                var go = gridContent.GetChild(i).gameObject;
                if (!cardEntry.ContainsKey(go)) continue;
                if (first == null) first = go;
                if (cardEntry[go] != null) { first = go; break; }
            }
            if (first != null) MenuNav.RequestFocus(first);
        }

        internal static void ToggleFavorite(Entry e) { if (e == null) return; SetFav(e, !Favs.Contains(e.name)); RebuildKeepFocus(e); }

        static void RebuildKeepFocus(Entry keep)
        {
            float pos = gridScroll.verticalNormalizedPosition;
            var favSet = Favs;
            var favList = tabEntries[AllTab].Where(e => favSet.Contains(e.name)).ToList();
            string cur = tabNames[tab];
            tabNames.Remove(FavTab); tabEntries.Remove(FavTab);
            if (favList.Count > 0) { tabNames.Insert(0, FavTab); tabEntries[FavTab] = favList; }
            tab = Mathf.Max(0, tabNames.IndexOf(cur));
            if (tabNames.IndexOf(cur) < 0) tab = tabNames.IndexOf(AllTab);
            BuildTabs(); BuildGrid();
            gridScroll.verticalNormalizedPosition = pos;
            foreach (var kv in cardEntry) if (kv.Value == keep) { MenuNav.RequestFocus(kv.Key); return; }
            FocusFirst();
        }

        static Entry shown; static bool shownAny;
        static void UpdateDetails()
        {
            Entry e = equipped;
            var f = MenuNav.CurrentFocus;
            if (f != null)
            {
                var card = f.transform;
                while (card != null && !cardSet.Contains(card.gameObject)) card = card.parent;
                if (card != null) e = cardEntry[card.gameObject];
            }
            if (shownAny && e == shown) return;
            shown = e; shownAny = true;
            effectText.text = EffectLine(e);
            if (e == null)
            {
                detailImage.sprite = LoadoutUi.instance != null ? LoadoutUi.instance.nothingSprite : null;
                detailImage.enabled = detailImage.sprite != null;
                detailName.text = "NOTHING"; detailMeta.text = "Leave this slot empty"; detailStats.text = ""; detailTags.text = "";
                return;
            }
            var spr = SpriteOf(e);
            detailImage.sprite = spr; detailImage.enabled = spr != null;
            detailName.text = e.name.ToUpperInvariant();
            detailMeta.text = e.modifiedTier + "  ·  " + SourceName(e) + (e == equipped ? "  ·  EQUIPPED" : "") + (Favs.Contains(e.name) ? "  ·  ★" : "");
            detailStats.text = Stats(e);
            detailTags.text = e.tags != null && e.tags.Length > 0 ? string.Join("  ·  ", e.tags.Select(x => x.ToUpperInvariant()).ToArray()) : "";
        }

        // A clicked tab is rebuilt, so keep the highlight on the new copy of it.
        static void FocusTab() { if (tabContent.childCount > tab) MenuNav.RequestFocus(tabContent.GetChild(tabContent.childCount - tabNames.Count + tab).gameObject); }

        // The game draws loadout buttons from the prefab's sprite; the entry's copy can be missing for mod weapons.
        internal static Sprite SpriteOf(Entry e)
        {
            if (e == null) return null;
            if (e.uiSprite != null) return e.uiSprite;
            var w = e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
            return w != null ? w.uiSprite : null;
        }

        // What else picking this changes (large gear, moved/removed gear), from the game's own rules.
        static string EffectLine(Entry e)
        {
            if (targetSlot < LoadoutRules.Gear1 || before == null || e == equipped) return "";
            try { return LoadoutRules.Effect(before, targetSlot, e, LoadoutDiag.KindOf, x => x == null ? "NOTHING" : x.name.ToUpperInvariant()); }
            catch { return ""; }
        }

        internal static string Stats(Entry e)
        {
            try
            {
                var w = e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
                if (w == null || w.configuration == null) return "";
                var c = w.configuration;
                var lines = new List<string>();
                Func<string, string, string> Row = (k, v) => "<color=#9aa0aa>" + k + "</color>   " + v;
                if (c.projectilePrefab != null)
                {
                    var p = c.projectilePrefab.GetComponent<Projectile>();
                    if (p != null && p.configuration != null)
                        lines.Add(Row("Damage", Mathf.RoundToInt(p.configuration.damage) + (c.projectilesPerShot > 1 ? " × " + c.projectilesPerShot : "")));
                }
                if (c.cooldown > 0.001f) lines.Add(Row("Fire rate", Mathf.RoundToInt(60f / c.cooldown) + " rpm  (" + (c.auto ? "auto" : "semi") + ")"));
                lines.Add(Row("Magazine", c.ammo + (c.spareAmmo > 0 ? "  /  " + c.spareAmmo + " spare" : "")));
                lines.Add(Row("Reload", c.reloadTime.ToString("0.0") + " s"));
                if (c.aimFov > 0f && c.aimFov < 45f) lines.Add(Row("Zoom", (60f / c.aimFov).ToString("0.0") + "×"));
                return string.Join("\n", lines.ToArray());
            }
            catch { return ""; }
        }

        // ---------- tiny UI helpers ----------
        static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
        static void Fill(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f); rt.offsetMin = offMin; rt.offsetMax = offMax;
        }
        static Image Img(GameObject go, Color c, bool rounded)
        {
            var i = go.AddComponent<Image>();
            if (rounded) { i.sprite = Skin.Round(); i.type = Image.Type.Sliced; }
            i.color = c; i.raycastTarget = false;
            return i;
        }
        static Text Txt(GameObject go, string s, int size, FontStyle style, Color c, TextAnchor a)
        {
            var t = go.AddComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.fontStyle = style; t.color = c; t.alignment = a;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }
    }
}
