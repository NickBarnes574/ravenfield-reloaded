// UX-02 transaction adapter (0.76.1, plan section 3.2, approved 11 Dec): while Settings is open, the config file
// does not save on every change (SaveOnConfigSet off), changes collect in a SettingsDraft, and only Apply writes
// them: Deferred values into their stores, the config file once, the controller profile, then the game's own
// options (Options.Save) only when one of them changed. Discard puts Live previews back. A crash while changes
// are pending leaves every file as last applied.
using System;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SettingsSession
    {
        public static SettingsDraft Draft => Setting.Draft;
        public static bool Open => Setting.Draft != null;
        public static bool Dirty => Setting.Draft != null && Setting.Draft.Dirty;
        public static int Count => Setting.Draft != null ? Setting.Draft.Count : 0;
        public static bool Changed(string id) => Setting.Draft != null && Setting.Draft.Changed(id);

        static bool savedFlag = true;

        public static void Begin()
        {
            if (Setting.Draft != null) return;
            Setting.Draft = new SettingsDraft
            {
                Policy = s => SettingsMeta.PreviewOf(s.Id),
                Bypass = s => SettingsMeta.ScopeOf(s.Id) == SettingScope.UiState,
            };
            var cfg = Plugin.Cfg;
            if (cfg != null) { savedFlag = cfg.SaveOnConfigSet; cfg.SaveOnConfigSet = false; }
            UxJourney.Note("SESSION", "begin");
        }

        // Apply: true when everything was written. On failure the draft stays and the reason is shown.
        public static bool Apply()
        {
            var d = Setting.Draft;
            if (d == null || !d.Dirty) return true;
            int n = d.Count;
            bool native = d.Pending.Any(s => SettingsMeta.IsNative(s.Id));
            try
            {
                d.WriteDeferred();
                Plugin.Cfg?.Save();
            }
            catch (Exception e)
            {
                try { d.RevertDeferred(); } catch { }
                Plugin.Log.LogWarning("Settings apply failed (nothing saved): " + e.Message);
                Toast.Show("COULDN'T SAVE SETTINGS");
                return false;
            }
            bool ok = true;
            try { Profiles.SaveActive(); }
            catch (Exception e) { ok = false; Plugin.Log.LogWarning("Settings apply: controller profile not saved: " + e.Message); }
            if (native && Options.instance != null)
            {
                // The game stores and applies its own options here (and hides its own Options canvas, which is closed).
                try { Options.instance.Save(); }
                catch (Exception e) { ok = false; Plugin.Log.LogWarning("Settings apply: game options not saved: " + e.Message); }
            }
            d.Commit();
            UxJourney.Note("SESSION", "apply " + n);
            Toast.Show(ok ? (n == 1 ? "1 CHANGE APPLIED" : n + " CHANGES APPLIED") : "APPLIED, BUT SOME SETTINGS COULDN'T BE SAVED (SEE LOG)");
            return ok;
        }

        public static void Discard()
        {
            var d = Setting.Draft;
            if (d == null || !d.Dirty) return;
            int n = d.Count;
            d.Discard();
            UxJourney.Note("SESSION", "discard " + n);
        }

        // Settings closed. Every exit the player takes asks first; any other way out (a scene change, a mouse click on
        // another frontend tab) discards, so nothing reaches the files without Apply.
        public static void End()
        {
            var d = Setting.Draft;
            if (d == null) return;
            if (d.Dirty) { int n = d.Count; Discard(); Toast.Show(n == 1 ? "1 UNSAVED CHANGE DISCARDED" : n + " UNSAVED CHANGES DISCARDED"); }
            Setting.Draft = null;
            var cfg = Plugin.Cfg;
            if (cfg != null)
            {
                cfg.SaveOnConfigSet = savedFlag;
                try { cfg.Save(); } catch (Exception e) { Plugin.Log.LogWarning("Settings: config save on close: " + e.Message); }   // other writers' changes
            }
            UxJourney.Note("SESSION", "end");
        }
    }
}
