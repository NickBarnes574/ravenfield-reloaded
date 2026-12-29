// Weapon picking glue (Interface.ModernWeaponPicker): when the game opens one of its weapon pickers on the
// loadout screen, the Reloaded equipment browser (EquipmentBrowser, a KitScreen) opens over it instead.
// The game's picker stays alive but invisible. Picking calls the game's own LoadoutUi.WeaponSelected /
// CancelWeaponSelection, so loadouts, team rules and mods behave as before (and the v0.36 fixes hold).
// This file turns game weapons into EquipItems (EquipmentQuery) and owns open/confirm/cancel/focus.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class WeaponPicker
    {
        static ConfigEntry<bool> on;
        static ConfigEntry<string> favorites, recent;
        static readonly MethodInfo shouldRemove = AccessTools.Method(typeof(WeaponSelectionUi), "ShouldRemoveWeapon");
        static readonly FieldInfo currentEntryField = AccessTools.Field(typeof(WeaponSelectionUi), "currentEntry");

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Interface", "ModernWeaponPicker", true, "Equipment browser with search, sorting, favorites, recent picks, a weapon pack filter and a details panel (needs Rebuilt Screens). Off keeps the game's picker.");
            favorites = c.Bind("Game", "FavoriteWeapons", "", "Favorite weapons (names separated by |). Toggle with R3, or right-click a card.");
            recent = c.Bind("Game", "RecentWeapons", "", "Recently picked weapons, newest first (names separated by |). Shown in the browser's Recent tab.");
            on.SettingChanged += (s, e) => Close();
        }

        public static bool Active => EquipmentBrowser.Instance.IsOpen;

        // ---------- state ----------
        static WeaponSelectionUi ui;
        static Entry equipped;
        static int targetSlot = -1;                 // LoadoutUi slot being picked for (0-4), -1 = mod's extra slot
        static Loadout<Entry> before;               // the loadout when the picker opened
        static GameObject returnFocus;              // the slot button that opened the picker
        static readonly List<CanvasGroup> hiddenAll = new List<CanvasGroup>();

        static HashSet<string> Favs => new HashSet<string>((favorites.Value ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        internal static bool IsFavorite(Entry e) => e != null && Favs.Contains(e.name);
        static void SetFav(Entry e, bool fav)
        {
            var f = Favs; if (fav) f.Add(e.name); else f.Remove(e.name);
            favorites.Value = string.Join("|", f.ToArray());
        }
        internal static void ToggleFavorite(Entry e)
        {
            if (e == null) return;
            bool fav = !IsFavorite(e);
            SetFav(e, fav);
            EquipmentBrowser.Instance.SetFavorite(e, fav);
        }

        // ---------- per frame ----------
        public static void Tick()
        {
            if (!Skin.RebuiltScreens || !on.Value) { if (Active) Close(); RestoreGame(); return; }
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
            if (open == null) { if (Active || ui != null) Close(); return; }
            if (!Active || ui != open) Open(open);
            if (Kit.Top == EquipmentBrowser.Instance && !UiInput.Typing && Input.GetKeyDown(KeyCode.Backspace)) Cancel();
        }

        static void RestoreGame()
        {
            foreach (var cg in hiddenAll) if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = true; cg.interactable = true; }
            hiddenAll.Clear();
        }

        static void Close()
        {
            bool was = ui != null || Active;
            ui = null;
            if (EquipmentBrowser.Instance.IsOpen) EquipmentBrowser.Instance.Close();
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
            if (go != null && go.activeInHierarchy) { MenuNav.RequestFocus(go); LoadoutDiag.Log("focus back to " + go.name); }
            returnFocus = null;
        }

        static string SlotTitle()
        {
            if (targetSlot < 0) return ExtraSlots.pending != ExtraSlots.Kind.None ? ExtraSlots.Title(ExtraSlots.pending) : "?";
            return LoadoutRules.SlotLabel(targetSlot);
        }

        // Picking: the only path that changes the loadout (highlighting/previewing only updates the details pane).
        internal static void Confirm(Entry entry)
        {
            if (DeployTour.Refuse("equip")) return;
            UxJourney.Note("EQUIP", entry != null ? entry.name : "nothing");   // UX-04 journey counts
            var lo = LoadoutUi.instance;
            if (lo == null || ui == null) return;
            var extra = ExtraSlots.pending;
            if (extra == ExtraSlots.Kind.None)
            {
                int slot = LoadoutDiag.TargetSlot();
                if (slot != targetSlot) LoadoutDiag.Mismatch("picker opened for slot " + targetSlot + " but the game now targets " + slot);
                if (entry != null && !LoadoutRules.Eligible(slot, LoadoutDiag.KindOf(entry).Value))
                {
                    LoadoutDiag.Mismatch("refused " + entry.name + " (" + entry.slot + ") for " + LoadoutRules.SlotLabel(slot));
                    Toast.Show("Can't go in this slot");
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
            if (entry != null) recent.Value = EquipmentQuery.AddRecent(recent.Value, entry.name);
            Close();
        }

        // ---------- opening ----------
        static void Open(WeaponSelectionUi w)
        {
            ui = w;
            if (!Active) returnFocus = MenuNav.CurrentFocus;
            var extra = ExtraSlots.pending; // picking for the mod's grenade / binoculars slot
            targetSlot = extra != ExtraSlots.Kind.None ? -1 : LoadoutDiag.TargetSlot();
            before = LoadoutDiag.Current();
            // What's in the slot comes from the game's loadout. (WeaponSelectionUi.currentEntry is only
            // ever set once, for the primary picker, at match start, so it can't be trusted.)
            equipped = extra != ExtraSlots.Kind.None ? ExtraSlots.PendingEquipped : before != null && targetSlot >= 0 ? before.Get(targetSlot) : null;
            var gameEntry = currentEntryField != null ? currentEntryField.GetValue(w) as Entry : null;
            LoadoutDiag.Log("open " + SlotTitle() + " picker (" + w.name + ", slot type " + w.slot + "), in slot: " + LoadoutDiag.Name(equipped)
                + ", game picker's entry: " + LoadoutDiag.Name(gameEntry) + ", loadout " + LoadoutDiag.Describe(before) + ", from " + (returnFocus != null ? returnFocus.name : "-"));

            string team = TeamName();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var items = BuildItems(w, e => ExtraSlots.Accepts(extra, e), equipped, true, out var tagOrder);
            double buildMs = sw.Elapsed.TotalMilliseconds;

            string title = extra != ExtraSlots.Kind.None ? ExtraSlots.Title(extra) : targetSlot <= LoadoutRules.Secondary ? SlotName(w.slot) : "GEAR  ·  SLOT " + (targetSlot + 1);
            string context = (team.Length > 0 ? team + "  ·  " : "") + "equipped: " + (equipped != null ? equipped.name : "nothing");
            EquipmentBrowser.Instance.Show(title, context, items, tagOrder);
            EquipmentBrowser.Instance.View.LogOpen(SlotTitle(), buildMs);
        }

        // Every weapon the game's picker w would list (its slot type and tags), as browser items, NOTHING first.
        // Hidden and tale weapons stay out. Weapons the team's rules remove are Restricted when markRestricted,
        // else they get a Note (preset editing: a preset may hold weapons another army can use).
        internal static List<EquipItem> BuildItems(WeaponSelectionUi w, Func<Entry, bool> accept, Entry equipped, bool markRestricted, out List<string> tagOrder)
        {
            var tagged = WeaponManager.GetWeaponTagDictionary(w.slot, w.defaultTags, out var tags, false, GameManager.AllowTaleContent());
            var items = new List<EquipItem>();
            var byEntry = new Dictionary<Entry, EquipItem>();
            var favSet = Favs;
            var rec = EquipmentQuery.ParseRecent(recent.Value);
            string team = TeamName();
            tagOrder = new List<string>();
            foreach (var t in tags)
            {
                foreach (var e in tagged[t])
                {
                    if (e == null || e.hidden || e.isTaleWeapon || !accept(e)) continue;
                    if (!byEntry.TryGetValue(e, out var it))
                    {
                        it = Item(e, items.Count, team, w);
                        if (!markRestricted && it.Restricted) { it.Restricted = false; it.Note = it.RestrictReason; it.RestrictReason = ""; }
                        it.Favorite = favSet.Contains(e.name);
                        it.RecentRank = rec.IndexOf(e.name);
                        it.Equipped = e == equipped;
                        byEntry[e] = it; items.Add(it);
                    }
                    if (!it.Tags.Contains(t)) it.Tags.Add(t);
                    if (!tagOrder.Contains(t)) tagOrder.Add(t);
                }
            }
            items.Insert(0, new EquipItem { Name = "NOTHING", Nothing = true, Order = -1, Equipped = equipped == null });
            return items;
        }

        static string TeamName()
        {
            try { int t = GameManager.PlayerTeam(); if (t >= 0) return GameManager.instance.GetTeamName(t).ToUpperInvariant(); } catch { }
            return "";
        }

        static EquipItem Item(Entry e, int order, string team, WeaponSelectionUi w)
        {
            var it = new EquipItem { Name = e.name, Pack = SourceName(e), Order = order, Ref = e };
            if (Removed(w, e)) { it.Restricted = true; it.RestrictReason = team.Length > 0 ? "Not allowed for " + team : "Not allowed for this team"; }
            try
            {
                var wp = e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
                var c = wp != null ? wp.configuration : null;
                if (c != null)
                {
                    if (c.projectilePrefab != null)
                    {
                        var p = c.projectilePrefab.GetComponent<Projectile>();
                        if (p != null && p.configuration != null && p.configuration.damage > 0f) it.Damage = p.configuration.damage;
                    }
                    it.Pellets = Mathf.Max(1, c.projectilesPerShot);
                    if (c.cooldown > 0.001f) it.FireRate = 60f / c.cooldown;
                    it.Auto = c.auto;
                    it.Sound = SilencerModel.EquipmentLine(Silencers.Fit(wp), Silencers.IsGun(wp));
                    if (c.ammo > 0) it.Magazine = c.ammo;
                    if (c.spareAmmo > 0) it.Spare = c.spareAmmo;
                    if (c.reloadTime > 0f) it.Reload = c.reloadTime;
                    if (c.aimFov > 0f && c.aimFov < 45f) it.Zoom = 60f / c.aimFov;
                }
            }
            catch { }
            Built(it, e);
            return it;
        }

        static bool Removed(WeaponSelectionUi w, Entry e)
        {
            try { return shouldRemove != null && (bool)shouldRemove.Invoke(w, new object[] { e }); }
            catch { return false; }
        }

        // The PATRIOT with your parts: what the list says is what you get.
        static void Built(EquipItem it, Entry e)
        {
            if (!GunKit.Fits(e)) return;
            var s = GunKit.Build.Stats(); var c = e.prefab.GetComponent<Weapon>().configuration;
            it.Magazine = s.Rounds > 0 ? s.Rounds : c.ammo; it.Reload = c.reloadTime * s.Reload; it.Zoom = s.Zoom[s.Zoom.Length - 1];
            if (s.Quiet) it.Sound = "Silencer fitted";
        }

        // Customize (GunScreen) from the list: the row and the details follow the new build.
        internal static bool CanCustomize(EquipItem it) { return it != null && !it.Restricted && GunKit.Fits(it.Ref as Entry) && MatchPreviewRig.Usable; }
        internal static void Customize(EquipItem it)
        {
            if (!CanCustomize(it)) return;
            var e = it.Ref as Entry;
            GunScreen.Show(e, () => Confirm(e), () => { Built(it, e); var v = EquipmentBrowser.Instance.View; if (v != null) v.RefreshArt(it); });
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

        // The game draws loadout buttons from the prefab's sprite; the entry's copy can be missing for mod weapons.
        internal static Sprite SpriteOf(Entry e)
        {
            if (e == null) return null;
            if (GunKit.Fits(e)) { var own = GunKit.Picture(); if (own != null) return own; }      // your own gun as you built it
            if (e.uiSprite != null) return e.uiSprite;
            var w = e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
            return w != null ? w.uiSprite : null;
        }

        internal static Sprite NothingSprite => LoadoutUi.instance != null ? LoadoutUi.instance.nothingSprite : null;

        // What else picking this changes (large gear, moved/removed gear), from the game's own rules.
        internal static string EffectLine(Entry e)
        {
            if (targetSlot < LoadoutRules.Gear1 || before == null || e == equipped) return "";
            try { return LoadoutRules.Effect(before, targetSlot, e, LoadoutDiag.KindOf, x => x == null ? "NOTHING" : x.name.ToUpperInvariant()); }
            catch { return ""; }
        }

        // A weapon as a browser item with its stats (team editor; no team rules applied).
        internal static EquipItem ToItem(Entry e, int order) => Item(e, order, "", null);

        // Plain stats text.
        internal static string Stats(Entry e)
        {
            if (e == null) return "";
            var it = Item(e, 0, "", null);
            Func<string, string, string> Row = (k, v) => "<color=#" + Tokens.Colors.TextSecondary.ToString("X6") + ">" + k + "</color>   " + v;
            var lines = new List<string>
            {
                Row("Damage", EquipmentQuery.DamageText(it)),
                Row("Fire rate", EquipmentQuery.FireRateText(it)),
                Row("Magazine", EquipmentQuery.MagazineText(it)),
                Row("Reload", EquipmentQuery.ReloadText(it)),
            };
            if (it.Zoom.HasValue) lines.Add(Row("Zoom", EquipmentQuery.ZoomText(it)));
            return string.Join("\n", lines.ToArray());
        }
    }
}
