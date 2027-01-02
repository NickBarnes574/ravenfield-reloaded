using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RavenfieldController;

// UX-02 0.76.0: every stored key has an owner (scope) and a preview policy; the controller profile allowlist
// holds only controller values; the effective-behavior rules behind the UX-02 findings.
static class SettingsMetaTests
{
    public static int Run(string src)
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL SettingsMeta " + what + ": want " + w + " got " + g); } };

        // The 0.75.8 key list (264 keys, bound + orphaned) and every literal Bind in the source.
        string fixture = Path.Combine(src, "..", "..", "tests", "config-keys.txt");
        var keys = File.ReadAllLines(fixture).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
        eq(334, keys.Count, "fixture size (Interface.LongShadows + Interface.EdgeSmoothing + 264 at 0.75.8 + Debug.SettingsInventory + Profiles.Schema + Debug.SettingsShots + 12 first-person camera rows in 0.76.3.1 + 6 third-person motion rows in 0.76.4.1 + Debug.ReviewShots/ReviewShotKey in 0.77.0 + Debug.ReviewResolutions in 0.79.1 + 8 compass / HQ radio / HUD shot rows in the Arcade HUD revision + Interface.DeploySpawnPreview in UX-04 + Debug.InputTrace in UX-05a + Game.FavoriteVehicles/RecentVehicles in UX-V01b + Controls.WheelDeadzone in UX-05c + Reticles.ThirdPersonUnzoomed/LockMarkers in Lucide Tactical 2.0 + Interface.FasterModLoading in PERF-01b + Interface.RoleGear + Keyboard.SwitchSoldierKey + Keyboard.SendSoldierKey/SquadTacticsKey + Keyboard.SilencerKey + Game.SquadSilencers + Keyboard.PdaKey + Hud.FirstTimeHints + Interface.MenuSoundVolume/Hud.QuietPanels + Interface.IntroVideo + Interface.LowPolyEffects + Game.CustomGuns/GunPatriot + Keyboard.GunLightKey + Game.SoldierGear + Game.SpecOpsInfil + Interface.SoldierMotion + Loadout.BackWeapon + Reticles.VehicleSights/SightScreenLook - Game.MutatorFilters in the menu rebuild)");
        var known = new HashSet<string>(keys);
        var bind = new Regex("Bind(<[^>]+>)?\\(\\s*\"([A-Za-z]+)\",\\s*\"([A-Za-z0-9_]+)\"");
        foreach (var f in Directory.GetFiles(src, "*.cs"))
            foreach (Match m in bind.Matches(File.ReadAllText(f)))
            {
                string id = m.Groups[2].Value + "." + m.Groups[3].Value;
                if (id == "Hud.Show") continue;   // prefix of the computed Hud.Show<Element> keys
                if (!known.Contains(id)) eq("in tests/config-keys.txt", id, "new key needs a scope (" + Path.GetFileName(f) + ")");
            }

        // Every key gets a scope; the counts match the reconciled tables (UX-02 plan section 1).
        var by = keys.GroupBy(SettingsMeta.ScopeOf).ToDictionary(g => g.Key, g => g.Count());
        Func<SettingScope, int> n = s => by.TryGetValue(s, out var c) ? c : 0;
        eq(30, n(SettingScope.Orphan), "orphans (Controls.LeanButtons since the PDA took the D-pad)");
        eq(31, n(SettingScope.Pad), "pad allowlist all present");
        eq(SettingsMeta.PadAllowlist.Count, n(SettingScope.Pad), "allowlist = pad scope");
        eq(true, n(SettingScope.Legacy) >= 9 + 28, "legacy (9 Vehicles + 28 old Camera keys)");
        eq(true, n(SettingScope.StoredData) >= 12, "stored data");

        // Allowlist: controller values only.
        foreach (var id in SettingsMeta.PadAllowlist)
        {
            string s = SettingsMeta.Section(id);
            eq(true, s == "Look" || s == "Sticks" || s == "Rumble" || s == "Controls" || s == "Vehicles", "allowlisted section " + id);
        }
        foreach (var id in new[] { "Game.FavoriteWeapons", "Game.RecentMaps", "Loadout.GrenadeSlotWeapon", "Keyboard.GrenadeKey", "Hud.HudScale",
                                   "Interface.MenuScale", "Reticles.ReticleColor", "MapLists.AutoAdvance", "Camera.HelicopterCamFOV", "Vehicles.PlaneControls" })
            eq(false, SettingsMeta.PadAllowlist.Contains(id), "global, not in a pad profile: " + id);
        eq(SettingScope.StoredData, SettingsMeta.ScopeOf("Game.FavoriteWeapons"), "favorites are stored data");
        eq(SettingScope.UiState, SettingsMeta.ScopeOf("Camera.Editing"), "camera type selector is UI state");
        eq(SettingScope.Developer, SettingsMeta.ScopeOf("Debug.UxJourneyLog"), "journey log is developer");
        eq(SettingScope.Global, SettingsMeta.ScopeOf("game.toggle.ToggleAim"), "native option is global");

        // Today's profile copies global data (the leak UX-02 removes).
        int leak = keys.Count(k => SettingsMeta.InLegacyProfile(k) && SettingsMeta.ScopeOf(k) != SettingScope.Pad);
        eq(true, leak > 100, "legacy profile copies non-controller keys (" + leak + ")");

        // Preview policy.
        eq(PreviewPolicy.Live, SettingsMeta.PreviewOf("Look.YawSpeed"), "sensitivity previews live");
        eq(PreviewPolicy.Live, SettingsMeta.PreviewOf("Hud.HudScale"), "HUD scale previews live");
        eq(PreviewPolicy.Deferred, SettingsMeta.PreviewOf("Interface.ReloadedFrontend"), "frontend switch waits for Apply");
        eq(PreviewPolicy.Deferred, SettingsMeta.PreviewOf("Controls.PerControllerProfiles"), "profile switch waits for Apply");
        eq(PreviewPolicy.Deferred, SettingsMeta.PreviewOf("game.slider.MusicVolume"), "native options wait for Apply");
        eq(PreviewPolicy.Deferred, SettingsMeta.PreviewOf("Game.FavoriteMaps"), "stored data is never previewed");

        // Effective behavior.
        eq(true, SettingsMeta.PadToggles(true, false), "native toggle on + Reloaded Hold = pad toggles (laptop crouch)");
        eq(false, SettingsMeta.PadToggles(false, false), "both hold");
        eq(true, SettingsMeta.PadToggles(false, true), "Reloaded toggle");
        eq(0f, SettingsMeta.MenuMusicVolume(0f, 0.8f), "menu music silent at game music 0");
        eq(0.4f, SettingsMeta.MenuMusicVolume(0.5f, 0.8f), "menu music product");
        eq(false, SettingsMeta.BothGates(false, true), "hitmarker needs the game's option too");

        Console.WriteLine("SettingsMeta: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
