// ARMORY (menu rebuild step 6, Nick 2 Jan 2027, picture docs/ux/menus-2027/4-armory.jpg): your weapons, your squad and your vehicles
// from the main menu, before any mission. The tabs are the screens of the mission itself (LoadoutScreen, SquadScreen), so there is one
// place where each is made and nothing to learn twice. They need two things a mission has and the main menu lacks:
//   - your side and its rules: GameManager's match parameters, put back when the armory closes;
//   - what you carry: read from and written to where the game keeps it between matches (PlayerPrefs), by the game's own rules
//     (LoadoutUi.LoadSlotEntry, SaveDefaultSlotEntry). The next mission starts with it.
// It always shows the three weapons of our missions. Not in a co-op session: our guns and the chosen squad are off there.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class Armory
    {
        internal const string Title = "ARMORY", Line = "Ready before any mission";
        class Tab { public string Name; public KitScreen Screen; public Action Show; }
        static readonly List<Tab> tabs = new List<Tab>
        {
            new Tab { Name = "WEAPONS", Screen = LoadoutScreen.Instance, Show = () => LoadoutScreen.Show(0) },
            new Tab { Name = "SQUAD", Screen = SquadScreen.Instance, Show = SquadScreen.Show },
        };
        // The vehicles screen joins with one call: its screen, and how it opens with Row and Turn as its tabs.
        internal static void Add(string name, KitScreen screen, Action show) { if (!tabs.Any(t => t.Name == name)) tabs.Add(new Tab { Name = name, Screen = screen, Show = show }); }
        internal static string About { get { return LoadoutModel.ArmoryLine(tabs.Select(t => t.Name)); } }

        // ---------------------------------------------------------------- open and closed
        static bool open; static GameModeParameters before; static WeaponManager.LoadoutSet carried;
        internal static bool Open { get { return open; } }
        // The weapon and squad screens may be used: the deploy screen is up, or this is.
        internal static bool Host { get { return open || LoadoutUi.instance != null && LoadoutUi.IsOpen(); } }

        internal static bool Can
        {
            get
            {
                bool quiet; var g = GameManager.instance;
                return WeaponPicker.On && g != null && g.gameInfo != null && WeaponManager.instance != null && !GameManager.IsIngame(out quiet) && !GameManager.IsPlayingCampaign() && !(CoopBridge.Present && CoopBridge.Active);
            }
        }

        internal static void Show()
        {
            if (open || !Can) return;
            try
            {
                var p = GameModeParameters.GetDefault(); p.playerTeam = 0;
                try { p.playerHasAllWeapons = GameManager.instance.gameInfo.activeMutators.Contains(ModManager.instance.builtInMutators[0]); } catch { p.playerHasAllWeapons = false; }      // as MatchSettings.Build
                before = GameManager.instance.gameModeParameters; GameManager.instance.gameModeParameters = p; open = true;
                Load(); PresetStore.Catalog(true); tabs[0].Show();
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Armory] " + e); Kit.Pop(tabs[0].Screen); End(); Toast.Show("The armory can't open"); }
        }

        // Every frame: once none of its screens is open, all is as it was.
        internal static void Tick() { if (open && !tabs.Any(t => t.Screen.IsOpen)) End(); }
        static void End()
        {
            if (!open) return; open = false; carried = null; SquadStore.Remember();
            if (GameManager.instance != null && GameManager.instance.gameModeParameters != null && before != null && !InMatch) GameManager.instance.gameModeParameters = before;
            before = null; if (HomeScreen.Instance.IsOpen) HomeScreen.Instance.Refresh();      // the squad it shows
        }
        static bool InMatch { get { bool quiet; return GameManager.IsIngame(out quiet); } }      // a mission started from under it has its own by now

        // ---------------------------------------------------------------- the tabs
        internal static void Row(RectTransform row)
        {
            Kit.Clear(row); Kit.Glyph(row, "LB");
            foreach (var t in tabs) { var to = t; Kit.Tab(row, t.Name, t.Screen.IsOpen, () => Go(to)); }
            Kit.Glyph(row, "RB"); foreach (var b in row.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>();
        }
        internal static bool Turn(int dir) { int i = tabs.FindIndex(t => t.Screen.IsOpen); if (i >= 0) Go(tabs[(i + dir + tabs.Count) % tabs.Count]); return true; }
        static void Go(Tab to) { var from = tabs.FirstOrDefault(t => t.Screen.IsOpen); if (from != null && from != to) Kit.Swap(from.Screen, to.Screen, to.Show); }

        // ---------------------------------------------------------------- what you carry
        static readonly string[] keys = { "primary", "secondary", "gear1", "gear2", "gear3" };      // LoadoutUi.GetSlotName
        internal static Loadout<Entry> Carried { get { return open ? LoadoutDiag.Snapshot(carried) : null; } }

        static void Load()
        {
            OwnPlaces.Hide(); var l = new WeaponManager.LoadoutSet(); l.primary = Read(0, SlotKind.Primary); l.secondary = Read(1, SlotKind.Secondary); l.gear1 = Read(2, SlotKind.Gear); l.gear2 = Read(3, SlotKind.LargeGear);
            l.gear3 = l.gear2 != null && LoadoutDiag.KindOf(l.gear2) != SlotKind.LargeGear ? Read(4, SlotKind.Gear) : null; carried = l;
        }
        // The one you left there, else the first you may use, as the game does.
        static Entry Read(int slot, SlotKind kind)
        {
            var all = WeaponManager.instance.allWeapons.Where(e => e != null && ExtraSlots.CanUse(e)).ToList();
            if (!PlayerPrefs.HasKey(keys[slot])) return all.FirstOrDefault(e => LoadoutDiag.KindOf(e) == kind);
            int saved = PlayerPrefs.GetInt(keys[slot]); if (saved == -1) return null;
            var fit = all.Where(e => LoadoutDiag.KindOf(e) == kind || kind == SlotKind.LargeGear && LoadoutDiag.KindOf(e) == SlotKind.Gear).ToList(); return fit.FirstOrDefault(e => e.nameHash == saved) ?? fit.FirstOrDefault();
        }

        // Writes only what changed: a slot whose weapon isn't there now keeps what it remembers.
        internal static void Carry(Loadout<Entry> now)
        {
            if (!open) return; var was = Carried; carried = new WeaponManager.LoadoutSet { primary = now.Primary, secondary = now.Secondary, gear1 = now.Gear1, gear2 = now.Gear2, gear3 = now.Gear3 }; bool any = false;
            for (int i = 0; i < keys.Length; i++) { var e = now.Get(i); if (e == was.Get(i)) continue; PlayerPrefs.SetInt(keys[i], e != null ? e.nameHash : -1); any = true; }
            if (any) PlayerPrefs.Save();
        }

        // The weapons for a slot, without the game's picker of the deploy screen: that only adds the order of its groups.
        static readonly string[] groups = { "ASSAULT", "MARKSMAN", "CLOSE QUARTERS", "SUPPORT", "STEALTH", "HANDGUNS", "PDW", "GRENADES", "ANTI ARMOR", "EQUIPMENT" };
        internal static List<string> Groups { get { return groups.ToList(); } }
    }
}
