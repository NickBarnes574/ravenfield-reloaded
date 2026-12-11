// UX-02 transaction adapter (0.76.1, plan section 3.2, approved 11 Dec): while Settings is open, the config file
// does not save on every change (SaveOnConfigSet off), changes collect in a SettingsDraft, and only Apply writes
// them: Deferred values into their stores, the config file once, the controller profile, then the game's own
// options (Options.Save) only when one of them changed. Discard puts Live previews back. A crash while changes
// are pending leaves every file as last applied.
using System;
using System.Linq;
using System.Collections.Generic;
using BepInEx.Configuration;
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
        public static bool Applying { get => ConfigSaveGuard.Applying; private set => ConfigSaveGuard.Applying = value; }   // Apply's own saves write the new values

        public static void Begin()
        {
            if (Setting.Draft != null) return;
            Setting.Draft = new SettingsDraft
            {
                Policy = s => SettingsMeta.PreviewOf(s.Id),
                Bypass = s => SettingsMeta.ScopeOf(s.Id) == SettingScope.UiState,
            };
            var cfg = Plugin.Cfg;
            ConfigSaveGuard.Target = cfg;
            if (cfg != null) { savedFlag = cfg.SaveOnConfigSet; cfg.SaveOnConfigSet = false; }
            UxJourney.Note("SESSION", "begin");
        }

        // Apply: Reloaded's config file, then the controller profile, then the game's own options (only when one
        // changed). If a step fails, memory goes back to the committed values, every store already written (and the
        // failed one) is saved again with the committed values, and the draft stays so nothing the player chose is
        // lost. The result names what failed and whether any store could not be restored.
        public static ApplyReport LastReport { get; private set; }

        public static bool Apply()
        {
            var d = Setting.Draft;
            if (d == null || !d.Dirty) return true;
            int n = d.Count;
            bool native = d.Pending.Any(s => SettingsMeta.IsNative(s.Id));
            var steps = new List<ApplyStep>
            {
                new ApplyStep { Name = "Reloaded settings", Write = () => Plugin.Cfg.Save(), Rollback = () => Plugin.Cfg.Save() },
                new ApplyStep { Name = "controller profile", Write = () => Profiles.SaveActive(true), Rollback = () => Profiles.SaveActive(true) },
            };
            if (native && Options.instance != null)
                steps.Add(new ApplyStep { Name = "game options", Write = () => Options.instance.Save(), Rollback = () => Options.instance.Save() });
            ApplyReport r;
            Applying = true;
            try
            {
                d.WriteDeferred();
                r = ApplyRunner.Run(steps, () =>
                {
                    // Back to committed in memory: Deferred (incl. the game's options) written above, and the Live
                    // previews (the save guard writes their committed values while Applying is off).
                    d.RevertDeferred();
                    Applying = false;
                });
            }
            finally { Applying = false; }
            LastReport = r;
            if (r.Ok)
            {
                d.Commit();
                UxJourney.Note("SESSION", "apply " + n);
                Toast.Show(n == 1 ? "1 CHANGE APPLIED" : n + " CHANGES APPLIED");
                return true;
            }
            Plugin.Log.LogWarning("Settings apply failed at " + r.Failed + ": " + r.Error + ". Restored: " + string.Join(", ", r.RolledBack.ToArray())
                + (r.RollbackFailed.Count > 0 ? ". NOT restored (may hold the new values): " + string.Join(", ", r.RollbackFailed.ToArray()) : ""));
            UxJourney.Note("SESSION", "apply failed at " + r.Failed);
            Toast.Show(r.Clean ? "COULDN'T SAVE " + r.Failed.ToUpperInvariant() + ": NOTHING CHANGED, YOUR CHANGES ARE STILL HERE"
                               : "SETTINGS PARTLY SAVED (" + string.Join(", ", r.RollbackFailed.ToArray()).ToUpperInvariant() + "): SEE LOG");
            return false;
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
