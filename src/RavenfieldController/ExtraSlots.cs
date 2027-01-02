// Extra loadout slots for the player (both optional):
//  - Grenade slot (6th slot): grenades only. RB / the grenade key throws from it. The game's own
//    next/previous weapon (Y, mouse wheel) only cycles slots 1-5, so it's skipped there for free.
//  - Binoculars slot (7th slot): d-pad down tap / the binoculars key raises and lowers them; RT or a
//    left click while they're up tags what you look at (the same markers as in aircraft).
// The slots live at the end of Actor.weapons (resized from 5 to 7 for the player only) and are filled
// with the game's own SpawnWeapon right after it spawns the normal loadout.
using System;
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
    internal static class ExtraSlots
    {
        public const int GrenadeSlot = 5, BinocularSlot = 6, Count = 7;
        public enum Kind { None, Grenade, Binoculars, Back }

        static ConfigEntry<bool> grenadeOn, binocOn;
        static ConfigEntry<string> grenadeWeapon, binocWeapon, backWeapon;
        static ConfigEntry<string> WeaponOf(Kind k) { return k == Kind.Grenade ? grenadeWeapon : k == Kind.Back ? backWeapon : binocWeapon; }
        // Spec Ops with specialists: a primary, a second weapon on your back (the game's third slot) and a handgun.
        public const int BackSlot = 2;
        public static bool Three { get { return SquadPlan.For(GameModeBase.activeGameMode); } }
        static ConfigEntry<KeyCode> grenadeKey, binocKey;
        public static bool GrenadeOn => grenadeOn != null && grenadeOn.Value;
        public static bool BinocularsOn => binocOn != null && binocOn.Value;
        public static KeyCode GrenadeKey => grenadeKey.Value;
        public static KeyCode BinocularsKey => binocKey.Value;

        public static void Bind(ConfigFile c)
        {
            grenadeOn = c.Bind("Controls", "GrenadeSlot", true, "An extra loadout slot just for grenades. RB (keyboard: G) throws from it; Y and the mouse wheel skip it when switching weapons. Pick the grenade on the deploy screen. With C4 or Claymores in it, the button takes them in your hands and puts them away again.");
            binocOn = c.Bind("Controls", "BinocularSlot", true, "An extra loadout slot for binoculars. Tap d-pad down (keyboard: B) to raise or lower them, then RT (left click) tags what you look at, like aircraft markers. Hold d-pad down to go prone.");
            grenadeKey = c.Bind("Keyboard", "GrenadeKey", KeyCode.G, "Keyboard: quick grenade from the grenade slot (hold to aim, release to throw).");
            binocKey = c.Bind("Keyboard", "BinocularsKey", KeyCode.B, "Keyboard: raise or lower the binoculars.");
            grenadeWeapon = c.Bind("Loadout", "GrenadeSlotWeapon", "", "Weapon in the grenade slot. Empty = the first frag grenade found, NONE = nothing.");
            binocWeapon = c.Bind("Loadout", "BinocularSlotWeapon", "", "Weapon in the binoculars slot. Empty = the first binoculars found, NONE = nothing.");
            backWeapon = c.Bind("Loadout", "BackWeapon", "", "Spec Ops: the secondary weapon on your back. Empty or NONE = nothing.");
            grenadeOn.SettingChanged += (s, e) => Screens.RestoreAll();
            binocOn.SettingChanged += (s, e) => Screens.RestoreAll();
        }

        public static string Title(Kind k) => k == Kind.Grenade ? "GRENADE" : k == Kind.Back ? "SECONDARY" : "BINOCULARS";

        // ---------- entries ----------
        static bool IsGrenade(Entry e) => e != null && e.prefab != null && e.prefab.GetComponent<ThrowableWeapon>() != null;
        static bool IsBinoculars(Entry e)
        {
            if (e == null || e.prefab == null) return false;
            if (e.prefab.GetComponent<SquadLeaderKit>() != null) return true; // the game's own binoculars
            string n = (e.name ?? "").ToLowerInvariant();
            return n.Contains("binoc") || n.Contains("rangefinder") || n.Contains("spotting") || n.Contains("designator");
        }
        static bool? anyBinoculars;
        static bool AnyBinoculars()
        {
            if (anyBinoculars == null && WeaponManager.instance != null && WeaponManager.instance.allWeapons != null)
                anyBinoculars = WeaponManager.instance.allWeapons.Any(IsBinoculars);
            return anyBinoculars ?? false;
        }

        // What may go in the slot. With no binoculars installed at all, the binoculars slot takes any gear.
        public static bool Accepts(Kind k, Entry e)
        {
            if (e == null) return true;
            if (k == Kind.Grenade) return IsGrenade(e);
            if (k == Kind.Back) return e.slot == WeaponManager.WeaponSlot.Primary && e.type != Entry.LoadoutType.AntiArmor || GunKit.Light(e);      // the small launcher too, for any role
            if (k == Kind.Binoculars) return IsBinoculars(e) || (!AnyBinoculars() && e.slot >= WeaponManager.WeaponSlot.Gear);
            return true;
        }

        public static Entry EntryFor(Kind k)
        {
            var cfg = WeaponOf(k);
            string v = cfg.Value ?? "";
            if (v == "NONE" || k == Kind.Back && v.Length == 0) return null;
            var all = WeaponManager.instance != null ? WeaponManager.instance.allWeapons : null;
            if (all == null) return null;
            if (v.Length > 0)
            {
                // Same team rules as the game's own slots: a weapon your team can't use falls back to the default.
                var chosen = all.FirstOrDefault(x => x != null && x.prefab != null && x.name == v && Accepts(k, x) && CanUse(x));
                if (chosen != null) return chosen;
            }
            if (k == Kind.Back) return null;
            var c = all.Where(x => x != null && !x.hidden && x.prefab != null && (k == Kind.Grenade ? IsGrenade(x) : IsBinoculars(x)) && CanUse(x)).ToList();
            if (k == Kind.Grenade)
                return c.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("frag")) ?? c.FirstOrDefault(x => x.name.ToLowerInvariant().Contains("grenade")) ?? c.FirstOrDefault();
            return c.FirstOrDefault();
        }

        // The game's own rule for what the player may carry (team weapon list, "player has all weapons").
        static readonly MethodInfo canUse = AccessTools.Method(typeof(LoadoutUi), "CanUseWeaponEntry");
        static bool CanUse(Entry e)
        {
            if (canUse == null || GameManager.instance == null) return true;
            try { return (bool)canUse.Invoke(null, new object[] { e }); } catch { return true; }
        }

        // Diagnostics: the extra slots hold what the deploy screen shows.
        public static void CheckSpawn(Actor a)
        {
            if (a.weapons.Length < Count) return;
            for (int i = 0; i < 2; i++)
            {
                var k = i == 0 ? Kind.Grenade : Kind.Binoculars;
                bool enabled = k == Kind.Grenade ? GrenadeOn : BinocularsOn && LeaderGlass.Yours;
                var want = enabled ? EntryFor(k) : null;
                var w = a.weapons[i == 0 ? GrenadeSlot : BinocularSlot];
                var got = w != null ? w.weaponEntry : null;
                if (want != got) LoadoutDiag.Mismatch(Title(k) + " slot: deploy screen shows " + LoadoutDiag.Name(want) + ", spawned " + LoadoutDiag.Name(got));
            }
        }

        static void Save(Kind k, Entry e)
        {
            var cfg = WeaponOf(k);
            cfg.Value = e == null ? "NONE" : e.name;
            Plugin.Cfg?.Save();
        }

        // ---------- spawning ----------
        static readonly MethodInfo spawnWeapon = AccessTools.Method(typeof(Actor), "SpawnWeapon");
        static bool spawnErrLogged;

        public static bool IsPlayer(Actor a) => a != null && !a.aiControlled;

        public static void AfterLoadout(Actor a)
        {
            if (!IsPlayer(a)) return;
            if (a.weapons.Length < Count) { var w = a.weapons; Array.Resize(ref w, Count); a.weapons = w; }
            Fill(a, GrenadeSlot, GrenadeOn ? EntryFor(Kind.Grenade) : null);
            Fill(a, BinocularSlot, BinocularsOn && LeaderGlass.Yours ? EntryFor(Kind.Binoculars) : null);
        }

        // What you carry into a Spec Ops mission. A copy: your saved loadout keeps its gear for the battles.
        internal static WeaponManager.LoadoutSet ForSpecOps(WeaponManager.LoadoutSet l)
        {
            var full = l ?? (LoadoutUi.instance != null ? LoadoutUi.instance.loadout : null);
            return full == null ? null : new WeaponManager.LoadoutSet { primary = full.primary, secondary = full.secondary, gear1 = EntryFor(Kind.Back) };
        }

        static void Fill(Actor a, int slot, Entry e)
        {
            if (a.weapons[slot] != null) a.DropWeapon(slot);
            a.weapons[slot] = null;
            if (e == null || spawnWeapon == null) return;
            try { spawnWeapon.Invoke(a, new object[] { e, slot }); }
            catch (Exception ex)
            {
                a.weapons[slot] = null;
                if (!spawnErrLogged) { spawnErrLogged = true; Plugin.Log.LogWarning("Extra slot " + (slot + 1) + " (" + e.name + "): " + ex); }
            }
        }

        // SO-03: put a weapon (or nothing) in an extra slot of the player now; the new weapon, or null.
        internal static Weapon Put(Actor a, int slot, Entry e)
        {
            if (a == null || slot >= a.weapons.Length) return null;
            if (a.activeWeaponSlot == slot && a.activeWeapon == a.weapons[slot] && a.weapons[slot] != null) { int m = MainSlot(a); if (m >= 0) a.SwitchWeapon(m); }
            Fill(a, slot, e);
            return a.weapons[slot];
        }

        public static void AfterDeath(Actor a)
        {
            if (!IsPlayer(a)) return;
            for (int i = GrenadeSlot; i < a.weapons.Length; i++) a.DropWeapon(i);
        }

        // ---------- switching ----------
        static int requested = -1, lastMain;
        static bool fireWas;

        public static void RequestSwitch(int slot) { requested = slot; }

        internal static int MainSlot(Actor a)
        {
            if (lastMain >= 0 && lastMain < GrenadeSlot && a.weapons[lastMain] != null) return lastMain;
            for (int i = 0; i < GrenadeSlot; i++) if (a.weapons[i] != null) return i;
            return -1;
        }

        // Back from a grenade/binoculars slot to the weapon you had before.
        public static void ReturnToMain(Actor a)
        {
            int s = MainSlot(a);
            if (s >= 0) a.SwitchWeapon(s);
        }

        public static bool BinocularsUp
        {
            get
            {
                var a = LocalPlayer.actor;
                return a != null && !a.dead && !a.IsSeated() && a.weapons.Length > BinocularSlot && a.weapons[BinocularSlot] != null
                    && a.activeWeaponSlot == BinocularSlot && a.activeWeapon == a.weapons[BinocularSlot];
            }
        }

        // The game's binoculars (SquadLeaderKit) open the squad map when fired; while they're up, fire tags instead.
        static int suppressFrame = -1; static bool suppress;
        public static bool SuppressFire
        {
            get
            {
                if (suppressFrame != Time.frameCount) { suppressFrame = Time.frameCount; suppress = BinocularsOn && BinocularsUp && Plugin.MarkersEnabled; }
                return suppress;
            }
        }

        public static bool HasBinoculars
        {
            get
            {
                var a = LocalPlayer.actor;
                return BinocularsOn && a != null && a.weapons.Length > BinocularSlot && a.weapons[BinocularSlot] != null;
            }
        }

        public static void ToggleBinoculars()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated()) return;
            if (!HasBinoculars && !LeaderGlass.Ask()) return;      // the radio operator hands them over when close, and they come up at once
            if (a.activeWeaponSlot == BinocularSlot) RequestSwitch(MainSlot(a));
            else RequestSwitch(BinocularSlot);
        }

        // Every frame (Plugin.LateUpdate): keyboard keys, pending switches, binocular tagging.
        public static void Tick(bool menu)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated()) { requested = -1; fireWas = true; return; }
            if (a.activeWeaponSlot < GrenadeSlot) lastMain = a.activeWeaponSlot;
            if (!menu && BinocularsOn && Input.GetKeyDown(binocKey.Value)) ToggleBinoculars();
            if (requested >= 0)
            {
                int s = requested; requested = -1;
                if (s < a.weapons.Length && a.weapons[s] != null && a.activeWeapon != a.weapons[s]) a.SwitchWeapon(s);
            }
            // Tag with RT / left click while the binoculars are up.
            var pad = Plugin.Pad;
            bool fire = !menu && ((pad != null && pad.Connected && pad.RTHeld && !Plugin.FireLocked) || Input.GetMouseButton(0));   // UX-05c: a trigger held over a wheel waits for its release
            if (fire && !fireWas && BinocularsUp && Plugin.MarkersEnabled) Plugin.Instance.MarkerTap();
            fireWas = fire;
        }

        // ---------- loadout screen ----------
        internal static Kind pending;
        static readonly FieldInfo targetSlotField = AccessTools.Field(typeof(LoadoutUi), "targetSlot");

        public static void OpenPicker(Kind k)
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo.gearWeaponSelection == null) return;
            if (WeaponPicker.On) { LoadoutScreen.Show(k == Kind.Grenade ? GrenadeSlot : BinocularSlot); return; }
            targetSlotField?.SetValue(lo, -1); // the game's WeaponSelected then changes none of its own slots
            pending = k;
            LoadoutDiag.Log("open " + Title(k) + " picker, current " + LoadoutDiag.Name(EntryFor(k)));
            lo.gearWeaponSelection.Show(EntryFor(k));
            lo.SetLoadoutVisible(false);
            lo.SetMinimapVisible(false);
        }

        // Called before the game's LoadoutUi.WeaponSelected.
        public static void Picked(Entry e)
        {
            if (pending == Kind.None) return;
            var k = pending; pending = Kind.None;
            if (!Accepts(k, e)) { LoadoutDiag.Log("refused " + LoadoutDiag.Name(e) + " for " + Title(k)); Toast.Show(k == Kind.Grenade ? "Grenades only" : "Binoculars only"); return; }
            LoadoutDiag.Log("picked " + LoadoutDiag.Name(e) + " for " + Title(k));
            Set(k, e);
        }

        // Puts e in the slot (saved in the config); already deployed, it is swapped in at once
        // (like the game does for its slots at a resupply crate). Also used by loadout presets.
        public static void Set(Kind k, Entry e)
        {
            Save(k, e);
            var a = LocalPlayer.actor;
            if (a != null && !a.dead && a.weapons.Length >= Count && !a.IsSeated())
            {
                if (k == Kind.Back) { if (Three) SquadRoles.ChangeBack(a, e); return; }
                if (k == Kind.Binoculars && !LeaderGlass.Yours) return;
                int slot = k == Kind.Grenade ? GrenadeSlot : BinocularSlot;
                if (a.activeWeaponSlot == slot) ReturnToMain(a);
                Fill(a, slot, e);
            }
        }

        public static void Cancelled() { if (pending != Kind.None) LoadoutDiag.Log("cancelled " + Title(pending) + " picker"); pending = Kind.None; }

        // Builds the two extra slot buttons next to the game's ones (deploy layout). Returns them in order.
        public static System.Collections.Generic.List<RectTransform> MakeButtons(RectTransform template, System.Collections.Generic.List<GameObject> created)
        {
            var list = new System.Collections.Generic.List<RectTransform>();
            buttons[0] = buttons[1] = null;
            if (template == null) return list;
            if (GrenadeOn) list.Add(MakeButton(template, Kind.Grenade, created));
            if (BinocularsOn) list.Add(MakeButton(template, Kind.Binoculars, created));
            UpdateButtons();
            return list;
        }

        static readonly SlotButton[] buttons = new SlotButton[2];
        class SlotButton { public Kind kind; public Image image; public Text name, caption; }

        static RectTransform MakeButton(RectTransform template, Kind k, System.Collections.Generic.List<GameObject> created)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject, template.parent, false);
            go.name = "RF " + Title(k) + " Slot";
            created.Add(go);
            // Strip the game's click handling (persistent listeners can't be removed) and add our own button.
            foreach (var comp in go.GetComponents<Component>())
                if (comp is Selectable || comp is EventTrigger || comp is IPointerClickHandler || comp is IPointerDownHandler)
                    UnityEngine.Object.DestroyImmediate(comp);
            var bg = go.GetComponent<Image>();
            var b = go.AddComponent<Button>();
            b.targetGraphic = bg;
            var src = template.GetComponent<Selectable>();
            if (src != null) b.colors = src.colors;
            b.onClick.AddListener(() => OpenPicker(k));
            go.SetActive(true);
            var cap = go.transform.Find("RF Caption");
            var capText = cap != null ? cap.GetComponentInChildren<Text>() : null;
            if (capText != null) capText.text = Title(k) + "   " + (k == Kind.Grenade ? "6" : "7");
            var sb = new SlotButton { kind = k, caption = capText, image = go.transform.Find("Image")?.GetComponent<Image>(), name = go.transform.Find("Text")?.GetComponent<Text>() };
            buttons[k == Kind.Grenade ? 0 : 1] = sb;
            return (RectTransform)go.transform;
        }

        // How many grenades the weapon carries (loaded + spare), from its prefab.
        static int GrenadeCount(WeaponManager.WeaponEntry e)
        {
            try
            {
                var w = e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
                if (w == null || w.configuration == null) return 1;
                return Mathf.Max(1, w.configuration.ammo + Mathf.Max(0, w.configuration.spareAmmo));
            }
            catch { return 1; }
        }

        public static void UpdateButtons()
        {
            foreach (var sb in buttons)
            {
                if (sb == null) continue;
                var e = EntryFor(sb.kind);
                if (sb.image != null)
                {
                    var spr = e != null ? WeaponPicker.SpriteOf(e) : LoadoutUi.instance != null ? LoadoutUi.instance.nothingSprite : null;
                    if (sb.image.sprite != spr) sb.image.sprite = spr;
                    sb.image.enabled = spr != null;
                }
                if (sb.name != null)
                {
                    string t = e != null ? SpawnModel.WithCount(GunKit.Called(e.name), sb.kind == Kind.Grenade ? GrenadeCount(e) : 1) : "Nothing";
                    if (sb.name.text != t) sb.name.text = t;
                }
                if (sb.caption != null)
                {
                    // Just the slot name: the shortcut text didn't fit (Nick, v0.44.3).
                    string c = Title(sb.kind);
                    if (sb.caption.text != c) sb.caption.text = c;
                }
            }
        }
    }

    [HarmonyPatch]
    internal static class ExtraSlotPatches
    {
        [HarmonyPatch(typeof(Actor), "SpawnLoadoutWeapons")]
        [HarmonyPostfix]
        static void Spawned(Actor __instance, WeaponManager.LoadoutSet loadout)
        {
            try { ExtraSlots.AfterLoadout(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("Extra slots: " + e); }
            LoadoutDiag.CheckSpawn(__instance, loadout);
        }

        [HarmonyPatch(typeof(Actor), "Die")]
        [HarmonyPostfix]
        static void Died(Actor __instance)
        {
            try { ExtraSlots.AfterDeath(__instance); } catch { }
        }

        [HarmonyPatch(typeof(Actor), nameof(Actor.ResupplyAmmo))]
        [HarmonyPostfix]
        static void Resupplied(Actor __instance, ref bool __result)
        {
            if (!ExtraSlots.IsPlayer(__instance) || __instance.dead) return;
            bool any = false;
            for (int i = ExtraSlots.GrenadeSlot; i < __instance.weapons.Length; i++)
                if (__instance.weapons[i] != null) any |= __instance.weapons[i].Resupply();
            if (any) { __result = true; __instance.AmmoChanged(); }
        }

        // Next/previous weapon from a grenade or binoculars slot goes back to your last weapon.
        [HarmonyPatch(typeof(Actor), nameof(Actor.NextWeapon))]
        [HarmonyPrefix]
        static bool Next(Actor __instance) => Cycle(__instance);

        [HarmonyPatch(typeof(Actor), nameof(Actor.PreviousWeapon))]
        [HarmonyPrefix]
        static bool Previous(Actor __instance) => Cycle(__instance);

        static bool Cycle(Actor a)
        {
            if (!ExtraSlots.IsPlayer(a) || a.IsSeated() || a.activeWeaponSlot < ExtraSlots.GrenadeSlot) return true;
            if (Scopes.TakesWheel) return false;              // the binoculars zoom with it
            ExtraSlots.ReturnToMain(a);
            return false;
        }

        [HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.WeaponSelected))]
        [HarmonyPrefix]
        static void Selected(WeaponManager.WeaponEntry entry) => ExtraSlots.Picked(entry);

        [HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.CancelWeaponSelection))]
        [HarmonyPrefix]
        static void Cancel() => ExtraSlots.Cancelled();

        [HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.OpenWeaponSelector))]
        [HarmonyPrefix]
        static bool OpenGame(int slot)
        {
            ExtraSlots.Cancelled();
            if (!WeaponPicker.On) return true;
            LoadoutScreen.Show(slot);          // our loadout screen instead of the game's picker
            return false;
        }
    }
}
