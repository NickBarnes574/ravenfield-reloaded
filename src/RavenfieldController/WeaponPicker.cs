// Weapon picking glue (Interface.ModernWeaponPicker): the loadout screen (LoadoutScreen, a KitScreen) takes the place of the
// game's weapon pickers. This file turns game weapons into EquipItems (EquipmentQuery) and puts a pick into its slot through
// the game's own LoadoutUi.WeaponSelected, so loadouts, team rules and mods behave as before. The game's pickers never show:
// whatever still opens one lands on our screen, at the same slot.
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

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Interface", "ModernWeaponPicker", true, "One loadout screen for weapons and their attachments, with search, filters, favorites and a 3D view (needs Rebuilt Screens). Off keeps the game's picker.");
            favorites = c.Bind("Game", "FavoriteWeapons", "", "Favorite weapons (names separated by |). Toggle with R3, or right-click a card.");
            recent = c.Bind("Game", "RecentWeapons", "", "Recently picked weapons, newest first (names separated by |). Shown by the Recent filter.");
            on.SettingChanged += (s, e) => { if (Active) LoadoutScreen.Instance.Close(); };
        }

        public static bool Active => LoadoutScreen.Instance.IsOpen;
        public static bool On => Skin.RebuiltScreens && on != null && on.Value;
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
        }

        // ---------- per frame ----------
        public static void Tick()
        {
            if (!On) { if (Active) LoadoutScreen.Instance.Close(); RestoreGame(); return; }
            WeaponSelectionUi open = null; var lo = LoadoutUi.instance;
            if (lo != null)
                foreach (var w in new[] { lo.primaryWeaponSelection, lo.secondaryWeaponSelection, lo.gearWeaponSelection })
                {
                    if (w == null) continue;
                    // The game's pickers stay invisible all the time, so they never flash up before ours.
                    var cg = w.GetComponent<CanvasGroup>() ?? w.gameObject.AddComponent<CanvasGroup>();
                    if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false; if (!hiddenAll.Contains(cg)) hiddenAll.Add(cg); }
                    if (open == null && LoadoutUi.IsOpen() && w.gameObject.activeInHierarchy) open = w;
                }
            if (open == null) { LoadoutScreen.Offer(); return; }
            // Opened past LoadoutUi.OpenWeaponSelector (a map's script): the same slot on our screen.
            int slot = Mathf.Clamp(LoadoutDiag.TargetSlot(), 0, LoadoutRules.Gear3);
            lo.CancelWeaponSelection();
            LoadoutScreen.Show(slot);
        }

        static void RestoreGame()
        {
            foreach (var cg in hiddenAll) if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = true; cg.interactable = true; }
            hiddenAll.Clear();
        }

        // ---------- slots ----------
        static ExtraSlots.Kind KindOf(int slot) => slot == LoadoutModel.Grenade ? ExtraSlots.Kind.Grenade : slot == LoadoutModel.Binoculars ? ExtraSlots.Kind.Binoculars : slot == LoadoutModel.Back ? ExtraSlots.Kind.Back : ExtraSlots.Kind.None;
        internal static bool Large { get { var l = LoadoutDiag.Current(); return l != null && LoadoutRules.IsLarge(LoadoutDiag.KindOf(l.Gear2)); } }
        internal static List<int> Slots() => ExtraSlots.Three ? LoadoutModel.Three(ExtraSlots.GrenadeOn, ExtraSlots.BinocularsOn) : LoadoutModel.Slots(Large, ExtraSlots.GrenadeOn, ExtraSlots.BinocularsOn);

        // What the slot holds, from the game's own loadout.
        internal static Entry InSlot(int slot)
        {
            var kind = KindOf(slot); if (kind != ExtraSlots.Kind.None) return ExtraSlots.EntryFor(kind);
            var l = LoadoutDiag.Current(); return l != null ? l.Get(slot) : null;
        }

        // What may go in the slot, NOTHING first.
        internal static List<EquipItem> Items(int slot, out List<string> tagOrder)
        {
            var lo = LoadoutUi.instance; var kind = KindOf(slot);
            if (lo == null) return BuildItems(slot == LoadoutRules.Primary || slot == LoadoutModel.Back ? WeaponManager.WeaponSlot.Primary : slot == LoadoutRules.Secondary ? WeaponManager.WeaponSlot.Secondary : WeaponManager.WeaponSlot.Gear, Armory.Groups, e => !ExtraSlots.CanUse(e), e => ExtraSlots.Accepts(kind, e), InSlot(slot), true, out tagOrder);      // the armory
            var w = slot == LoadoutRules.Primary || slot == LoadoutModel.Back ? lo.primaryWeaponSelection : slot == LoadoutRules.Secondary ? lo.secondaryWeaponSelection : lo.gearWeaponSelection;
            return BuildItems(w, e => ExtraSlots.Accepts(kind, e), InSlot(slot), true, out tagOrder);
        }

        // What else picking this changes (large gear, moved or removed gear), from the game's own rules.
        internal static string EffectLine(int slot, Entry e)
        {
            if (slot < LoadoutRules.Gear1 || slot > LoadoutRules.Gear3 || e == InSlot(slot)) return "";
            try { return LoadoutRules.Effect(LoadoutDiag.Current(), slot, e, LoadoutDiag.KindOf, x => x == null ? "NOTHING" : x.name.ToUpperInvariant()); }
            catch { return ""; }
        }

        static readonly FieldInfo targetSlotField = AccessTools.Field(typeof(LoadoutUi), "targetSlot");

        // Puts a weapon (null = nothing) in a slot: the only path that changes the loadout. Returns the slot it ended up in, -1 = refused.
        internal static int Equip(int slot, Entry entry)
        {
            var lo = LoadoutUi.instance; if (DeployTour.Refuse("equip") || lo == null && !Armory.Open) return -1;
            UxJourney.Note("EQUIP", entry != null ? entry.name : "nothing");   // UX-04 journey counts
            var kind = KindOf(slot); int landed = slot;
            if (kind != ExtraSlots.Kind.None) ExtraSlots.Set(kind, entry);
            else
            {
                if (entry != null && !LoadoutRules.Eligible(slot, LoadoutDiag.KindOf(entry).Value))
                {
                    LoadoutDiag.Mismatch("refused " + entry.name + " (" + entry.slot + ") for " + LoadoutRules.SlotLabel(slot));
                    Toast.Show("Can't go in this slot");
                    return -1;
                }
                var predicted = LoadoutDiag.Current();
                if (predicted != null) LoadoutRules.Apply(predicted, slot, entry, LoadoutDiag.KindOf);
                LoadoutDiag.Log("select " + LoadoutDiag.Name(entry) + " for " + LoadoutRules.SlotLabel(slot) + "; before " + LoadoutDiag.Describe(LoadoutDiag.Current()));
                if (lo == null) Armory.Carry(predicted);
                else { targetSlotField.SetValue(lo, slot); try { lo.WeaponSelected(entry); } finally { targetSlotField.SetValue(lo, -1); } }
                var after = LoadoutDiag.Current();
                LoadoutDiag.Log("after  " + LoadoutDiag.Describe(after));
                if (predicted != null && !predicted.SameAs(after)) LoadoutDiag.Mismatch("expected " + LoadoutDiag.Describe(predicted));
                landed = LoadoutModel.Landed(after, slot, entry);
            }
            if (entry != null) recent.Value = EquipmentQuery.AddRecent(recent.Value, entry.name);
            return landed;
        }

        // Every weapon the game's picker w would list (its slot type and tags), as browser items, NOTHING first.
        // Hidden and tale weapons stay out. Weapons the team's rules remove are Restricted when markRestricted,
        // else they get a Note (preset editing: a preset may hold weapons another army can use).
        internal static List<EquipItem> BuildItems(WeaponSelectionUi w, Func<Entry, bool> accept, Entry equipped, bool markRestricted, out List<string> tagOrder) { return BuildItems(w.slot, w.defaultTags, e => Removed(w, e), accept, equipped, markRestricted, out tagOrder); }
        static List<EquipItem> BuildItems(WeaponManager.WeaponSlot slot, List<string> order, Func<Entry, bool> removed, Func<Entry, bool> accept, Entry equipped, bool markRestricted, out List<string> tagOrder)
        {
            var tagged = WeaponManager.GetWeaponTagDictionary(slot, order, out var tags, false, !Armory.Open && GameManager.AllowTaleContent());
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
                        it = Item(e, items.Count, team, removed);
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

        static EquipItem Item(Entry e, int order, string team, Func<Entry, bool> removed)
        {
            var it = new EquipItem { Name = e.name, Shown = GunKit.Called(e.name), Pack = SourceName(e), Order = order, Ref = e }; if (it.Pack == "Vanilla" && it.Shown != it.Name) it.Pack = "Reloaded";      // one of ours in its place
            if (removed != null && removed(e)) { it.Restricted = true; it.RestrictReason = team.Length > 0 ? "Not allowed for " + team : "Not allowed for this team"; }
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
            if (Binoculars.Is(e)) { it.Damage = it.FireRate = it.Reload = null; it.Magazine = it.Spare = null; it.Auto = null; it.Sound = null; it.Zoom = BinocularModel.Zoom[BinocularModel.Zoom.Length - 1]; }      // nothing it fires
            if (Javelin.Is(e)) { it.Damage = JavelinModel.DamageTop; it.Pellets = 1; it.Magazine = 1; it.Spare = JavelinModel.Spare; it.Reload = JavelinModel.Reload; it.Zoom = JavelinModel.Narrow; }
            if (Grenades.Is(e)) { it.Damage = GrenadeSpec.M67.Damage; it.Pellets = 1; it.FireRate = it.Reload = null; it.Auto = null; it.Sound = null; it.Zoom = null; it.Magazine = GrenadeSpec.Rounds; it.Spare = GrenadeSpec.Spare; }
            if (Flashbang.Is(e)) { it.Damage = it.FireRate = it.Reload = it.Zoom = null; it.Auto = null; it.Sound = null; it.Magazine = FlashModel.Rounds; it.Spare = FlashModel.Spare; }      // hurts nobody
            var gadget = Gadgets.KindOf(e); if (gadget != null) { bool c4 = gadget == GadgetKind.C4; it.Damage = c4 ? GadgetModel.C4Damage : GadgetModel.Damage; it.Pellets = 1; it.FireRate = it.Reload = null; it.Auto = null; it.Sound = null; it.Zoom = null; it.Magazine = GadgetModel.Rounds; it.Spare = c4 ? GadgetModel.C4Spare : GadgetModel.Spare; }
            return it;
        }

        static bool Removed(WeaponSelectionUi w, Entry e)
        {
            try { return shouldRemove != null && (bool)shouldRemove.Invoke(w, new object[] { e }); }
            catch { return false; }
        }

        // A gun with your parts: what the list says is what you get.
        static void Built(EquipItem it, Entry e)
        {
            if (!GunKit.Fits(e)) return;
            var s = GunKit.BuildOf(e).Stats();
            var g = GunKit.SpecOf(e).Shots;      // our gun's own numbers
            it.Damage = GunKit.BuildOf(e).Direct; it.Pellets = g.Pellets; it.FireRate = g.Rpm; it.Auto = g.Auto; it.Burst = g.Burst; it.Spare = g.Spare + s.Spare;
            it.Magazine = s.Rounds > 0 ? s.Rounds : g.Rounds; it.Reload = g.Reload * s.Reload; it.Zoom = s.Zoom[s.Zoom.Length - 1];
            if (GunKit.SpecOf(e).Rocket != null && !GunKit.SpecOf(e).Drum) it.FireRate = null;      // one shot, then the reload
            if (s.Quiet) it.Sound = "Silencer fitted";
        }

        // A gun with parts to choose (GunKit), where its model can be shown.
        internal static bool CanCustomize(EquipItem it) { return it != null && !it.Restricted && GunKit.Fits(it.Ref as Entry) && MatchPreviewRig.Usable; }
        internal static void Refresh(EquipItem it) { Built(it, it.Ref as Entry); }      // after its parts changed

        internal static string SourceName(Entry e)
        {
            if (e.sourceMod == null || e.sourceMod == ModInformation.OfficialContent) return "Vanilla";
            return string.IsNullOrEmpty(e.sourceMod.title) ? "Mod" : e.sourceMod.title;
        }

        // The game draws loadout buttons from the prefab's sprite; the entry's copy can be missing for mod weapons.
        internal static Sprite SpriteOf(Entry e)
        {
            if (e == null) return null;
            if (GunKit.Fits(e)) { var own = GunKit.Picture(e); if (own != null) return own; }      // your own gun as you built it
            if (Binoculars.Is(e) && Binoculars.Picture != null) return Binoculars.Picture;
            if (Javelin.Is(e) && Javelin.Picture != null) return Javelin.Picture;
            if (Stinger.Is(e) && Stinger.Picture != null) return Stinger.Picture;
            if (Gadgets.Is(e) && Gadgets.Picture(e) != null) return Gadgets.Picture(e);
            if (Grenades.Is(e) && Grenades.Picture != null) return Grenades.Picture;
            if (Flashbang.Is(e) && Flashbang.Picture != null) return Flashbang.Picture;
            var kit = SquadKit.Picture(e); if (kit != null) return kit;
            if (e.uiSprite != null) return Cut(e.uiSprite);
            var w = e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
            return w != null ? Cut(w.uiSprite) : null;
        }

        // The game draws its weapons in white on a black sheet. Here they lie on panels beside ours, so the black goes: how bright a spot is, is how solid it is. Once per picture.
        static readonly Dictionary<Sprite, Sprite> cuts = new Dictionary<Sprite, Sprite>(); const int CutWide = 512;
        static Sprite Cut(Sprite s)
        {
            if (s == null) return null; Sprite had; if (cuts.TryGetValue(s, out had) && had != null) return had;
            var cut = s; RenderTexture rt = null; var active = RenderTexture.active;
            try
            {
                var src = s.texture; var r = s.packed ? s.textureRect : s.rect; float k = Mathf.Min(1f, CutWide / r.width); int w = Mathf.Max(1, Mathf.RoundToInt(r.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(r.height * k));
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, rt, new Vector2(r.width / src.width, r.height / src.height), new Vector2(r.x / src.width, r.y / src.height));
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Reloaded cut " + s.name, wrapMode = TextureWrapMode.Clamp }; RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                var px = t.GetPixels32();
                if (PictureCut.OnBlack(px[0].r, px[0].g, px[0].b, px[0].a) && PictureCut.OnBlack(px[w - 1].r, px[w - 1].g, px[w - 1].b, px[w - 1].a) && PictureCut.OnBlack(px[w * h - 1].r, px[w * h - 1].g, px[w * h - 1].b, px[w * h - 1].a))
                {
                    for (int i = 0; i < px.Length; i++) PictureCut.Solid(ref px[i].r, ref px[i].g, ref px[i].b, ref px[i].a);
                    t.SetPixels32(px); t.Apply(false, true); cut = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
                }
                else UnityEngine.Object.Destroy(t);      // a mod's picture with a ground of its own, or none
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[Pictures] " + s.name + " keeps its sheet: " + ex.Message); }
            finally { RenderTexture.active = active; if (rt != null) RenderTexture.ReleaseTemporary(rt); }
            return cuts[s] = cut;
        }

        internal static Sprite NothingSprite => LoadoutUi.instance != null ? LoadoutUi.instance.nothingSprite : null;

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
