// UX-02 Stage A (0.76.0), read-only evidence: once per launch, when the game's Options exist, write
// BepInEx/settings-inventory.txt with every stored value (id, store, type, default, current value, scope, preview
// policy, today's and the planned controller-profile membership), the game's own options with their SCENE defaults
// (which no file holds), and the effective behavior behind the UX-02 findings. Changes nothing. Claude reads the file.
using System;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SettingsInventory
    {
        static ConfigEntry<bool> on;
        static bool done;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "SettingsInventory", true, "Developer: once per launch, write every setting with its default, value, scope and profile membership to BepInEx/settings-inventory.txt (UX-02 evidence). Read-only.");
        }

        // From Plugin.Update: waits until the game's Options have loaded their values (they do in Start).
        public static void Tick()
        {
            if (done || on == null || !on.Value) return;
            var opt = Options.instance;
            if (opt == null || Time.frameCount < 10) return;
            var toggles = opt.GetComponentsInChildren<OptionToggle>(true);
            if (toggles.Length == 0) return;
            done = true;
            try { Write(opt, toggles); }
            catch (Exception e) { Plugin.Log.LogWarning("Settings inventory failed: " + e.Message); }
        }

        static string Clean(object o) => o == null ? "" : Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture).Replace("\t", " ").Replace("\n", " ");

        static void Write(Options opt, OptionToggle[] toggles)
        {
            var sb = new StringBuilder();
            var cfg = Plugin.Cfg;
            sb.Append("# Ravenfield: Reloaded ").Append(Plugin.Version).Append(" settings inventory ").Append(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")).Append(" UTC\n");
            sb.Append("# Profiles: ").Append(Profiles.Active ?? "(none active)").Append('\n');

            sb.Append("\n[reloaded]\tid\ttype\tdefault\tvalue\tscope\tpreview\tin_profile_now\tin_profile_planned\tbound\n");
            int n = 0;
            foreach (var def in cfg.Keys.OrderBy(k => k.Section).ThenBy(k => k.Key))
            {
                var e = cfg[def];
                string id = def.Section + "." + def.Key;
                sb.Append("reloaded\t").Append(id).Append('\t').Append(e.SettingType.Name).Append('\t')
                  .Append(Clean(TomlDefault(e))).Append('\t').Append(Clean(e.GetSerializedValue())).Append('\t')
                  .Append(SettingsMeta.ScopeOf(id)).Append('\t').Append(SettingsMeta.PreviewOf(id)).Append('\t')
                  .Append(SettingsMeta.InLegacyProfile(id) ? "yes" : "no").Append('\t')
                  .Append(SettingsMeta.PadAllowlist.Contains(id) ? "yes" : "no").Append("\tyes\n");
                n++;
            }
            sb.Append("# bound keys: ").Append(n).Append(" (orphaned keys stay in the file but are not bound, so not listed)\n");

            sb.Append("\n[native]\tid\tlabel\tscene_default\tvalue\tprefs_key\n");
            foreach (var t in toggles.OrderBy(x => x.id.ToString()))
                sb.Append("native\tgame.toggle.").Append(t.id).Append('\t').Append(Clean(GameSettings.Label(t))).Append('\t').Append(t.defaultValue).Append('\t').Append(t.value).Append("\tt_").Append(t.id).Append('\n');
            foreach (var d in opt.GetComponentsInChildren<OptionDropdown>(true).OrderBy(x => x.id.ToString()))
                sb.Append("native\tgame.dropdown.").Append(d.id).Append('\t').Append(Clean(GameSettings.Label(d))).Append('\t').Append(d.defaultValue).Append('\t').Append(d.value).Append("\td_").Append(d.id).Append('\n');
            foreach (var s in opt.GetComponentsInChildren<OptionSlider>(true).OrderBy(x => x.id.ToString()))
                sb.Append("native\tgame.slider.").Append(s.id).Append('\t').Append(Clean(GameSettings.Label(s))).Append('\t').Append(Clean(s.defaultValue)).Append('\t').Append(Clean(s.value)).Append("\ts_").Append(s.id).Append('\n');

            // Effective behavior (UX-02 plan section 2).
            sb.Append("\n[effective]\twhat\tnative\treloaded\teffective\n");
            Eff(sb, "Pad aim", "ToggleAim", "Controls", "AimButton");
            Eff(sb, "Pad crouch", "ToggleCrouch", "Controls", "CrouchButton");
            bool natSprint = Options.GetToggle(OptionToggle.Id.ToggleSprint);
            bool relSprint = Bool("Controls", "SprintAutoHold");
            sb.Append("effective\tPad sprint (click to hold)\t").Append(natSprint ? "Toggle" : "Hold").Append('\t').Append(relSprint).Append('\t')
              .Append((Profiles.Ready ? relSprint : SettingsMeta.PadToggles(natSprint, relSprint)) ? "sprint holds after click" : "hold to sprint").Append('\n');
            float music = Options.GetSlider(OptionSlider.Id.MusicVolume);
            float menu = Float("Interface", "MenuMusicVolume");
            sb.Append("effective\tCustom menu music volume\t").Append(Clean(music)).Append('\t').Append(Clean(menu)).Append('\t').Append(Clean(SettingsMeta.MenuMusicVolume(music, menu))).Append('\n');
            bool natHit = Options.GetToggle(OptionToggle.Id.Hitmarkers), relHit = Bool("Hud", "ShowHitmarker");
            sb.Append("effective\tHitmarker\t").Append(natHit).Append('\t').Append(relHit).Append('\t').Append(SettingsMeta.BothGates(natHit, relHit)).Append('\n');
            bool natHint = Options.GetToggle(OptionToggle.Id.ControlHints), relHint = Bool("Hud", "ShowPrompts");
            sb.Append("effective\tControl prompts\t").Append(natHint).Append('\t').Append(relHint).Append('\t').Append(SettingsMeta.BothGates(natHint, relHint)).Append('\n');

            // Profile files on disk: how many keys each holds and how many of them are not controller values.
            string dir = Path.Combine(Paths.ConfigPath, "nick.ravenfield.controller.profiles");
            sb.Append("\n[profiles]\tfile\tkeys\tcontroller_keys\tother_keys\n");
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir, "*.txt"))
                {
                    var ids = File.ReadAllLines(f).Select(l => l.Split('\t')).Where(p => p.Length == 3).Select(p => p[0] + "." + p[1]).ToList();
                    int pad = ids.Count(SettingsMeta.PadAllowlist.Contains);
                    sb.Append("profile\t").Append(Path.GetFileName(f)).Append('\t').Append(ids.Count).Append('\t').Append(pad).Append('\t').Append(ids.Count - pad).Append('\n');
                }

            File.WriteAllText(Path.Combine(Paths.BepInExRootPath, "settings-inventory.txt"), sb.ToString());
            Plugin.Log.LogInfo("Settings inventory written (" + n + " Reloaded keys)");
        }

        static string TomlDefault(ConfigEntryBase e) => e.DefaultValue == null ? "" : TomlTypeConverter.ConvertToString(e.DefaultValue, e.SettingType);

        static void Eff(StringBuilder sb, string what, string nativeId, string sec, string key)
        {
            bool nat = Options.GetToggle((OptionToggle.Id)Enum.Parse(typeof(OptionToggle.Id), nativeId));
            string rel = Str(sec, key);
            sb.Append("effective\t").Append(what).Append('\t').Append(nat ? "Toggle" : "Hold").Append('\t').Append(rel).Append('\t')
              .Append(Profiles.Ready ? rel + " (0.76.2+: controller setting only)" : SettingsMeta.PadToggles(nat, rel == "Toggle") ? "Toggle" : "Hold").Append('\n');
        }

        static ConfigEntryBase Entry(string s, string k) { var d = new ConfigDefinition(s, k); return Plugin.Cfg.ContainsKey(d) ? Plugin.Cfg[d] : null; }
        static string Str(string s, string k) { var e = Entry(s, k); return e != null ? e.GetSerializedValue() : ""; }
        static bool Bool(string s, string k) { var e = Entry(s, k); return e != null && e.BoxedValue is bool b && b; }
        static float Float(string s, string k) { var e = Entry(s, k); return e != null && e.BoxedValue is float f ? f : 0f; }
    }
}
