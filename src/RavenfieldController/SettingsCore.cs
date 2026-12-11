// Shared settings registry (v0.37): one definition per setting, whoever stores it (Reloaded's BepInEx
// config or Ravenfield's own Options). Every settings screen reads these instead of keeping its own
// rules for labels, steps, ranges, value text, defaults, reset and "can this change right now".
// No Unity and no BepInEx here, so it is covered by tests/SettingsTests.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal enum SettingKind { Toggle, Choice, Number, Action }

    // Where a setting may be changed.
    internal enum SettingWhere { Anywhere, MenuOnly }

    // When a change takes effect.
    internal enum SettingTakesEffect { Now, NextSpawn, NextMatch, NextLaunch }

    // Where the settings screen is open.
    internal enum SettingsContext { Frontend, InMatch }

    internal sealed class Setting
    {
        public string Id;            // unique: "Section.Key" for Reloaded, "game.<id>" for Ravenfield's options
        public string Label, Help = "";
        public string Category;      // the settings screen category (null = not shown)
        public string Group = "";    // sub-heading inside the category
        public bool Reloaded;        // added by Reloaded (vs. Ravenfield's own option)
        public bool Advanced;        // fine-tuning, hidden unless Advanced is on
        public SettingKind Kind;
        public SettingWhere Where = SettingWhere.Anywhere;
        public SettingTakesEffect TakesEffect = SettingTakesEffect.Now;
        public string Preview;       // optional preview the screen can draw (e.g. "reticle")

        // Numbers: range and step (Step 0 = picked from the range). Whole = integers only.
        public double Min, Max = 1, Step;
        public bool Whole, HasRange;
        // Choices: option values and their names, in order. Toggle: false/true.
        public object[] Options;
        public string[] OptionNames;

        public object Store;         // UX-02: the backing store object (the BepInEx ConfigEntry), for the save guard
        public Func<object> Get;
        public Action<object> Set;
        public object Default;
        public Func<object, string> FormatValue;  // optional custom display text
        public Action Run;                         // Kind.Action: opens another screen
        public Func<bool> Visible;                 // optional: shown only while this is true (CAM-3 camera types)
        public bool Rebuilds;                      // changing it changes which rows are shown

        // ---------- rules ----------
        public double StepSize => Step > 0 ? Step : Whole ? Math.Max(1, Math.Round(StepFor(Max - Min))) : StepFor(Max - Min);

        public static double StepFor(double range)
        {
            if (range >= 200) return 5;
            if (range >= 20) return 1;
            if (range >= 2) return 0.1;
            return 0.01;
        }

        // Makes a value legal for this setting: clamps and snaps numbers, maps unknown choices to the default.
        public object Validate(object v)
        {
            switch (Kind)
            {
                case SettingKind.Toggle:
                    return v is bool ? v : Default;
                case SettingKind.Number:
                    {
                        double d;
                        try { d = Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return Default; }
                        if (double.IsNaN(d) || double.IsInfinity(d)) return Default;
                        if (HasRange) d = Math.Max(Min, Math.Min(Max, d));
                        if (Whole) d = Math.Round(d);
                        return Box(d);
                    }
                case SettingKind.Choice:
                    return Options != null && Array.IndexOf(Options, v) >= 0 ? v : Default;
            }
            return v;
        }

        object Box(double d)
        {
            var t = Default != null ? Default.GetType() : typeof(double);
            if (t == typeof(float)) return (float)d;
            if (t == typeof(int)) return (int)Math.Round(d);
            return d;
        }

        // The value one step left (-1) or right (+1). Toggles flip; choices wrap; numbers clamp.
        public object Stepped(object cur, int dir)
        {
            switch (Kind)
            {
                case SettingKind.Toggle: return !(cur is bool b && b);
                case SettingKind.Choice:
                    {
                        if (Options == null || Options.Length == 0) return cur;
                        int i = Array.IndexOf(Options, cur);
                        if (i < 0) i = 0;
                        int n = Options.Length;
                        return Options[((i + dir) % n + n) % n];
                    }
                case SettingKind.Number:
                    {
                        double s = StepSize;
                        double d = Convert.ToDouble(cur, CultureInfo.InvariantCulture);
                        double next = Math.Round((d + dir * s) / s) * s;
                        return Validate(next);
                    }
            }
            return cur;
        }

        // UX-02 slider (0.76.5): the legal value at a point along the track (0 = Min, 1 = Max), snapped to the same
        // steps left/right use, so a drag never lands between values the stepper can reach.
        public object AtFraction(double f)
        {
            if (Kind != SettingKind.Number || !HasRange) return Value;
            f = Math.Max(0, Math.Min(1, f));
            double s = StepSize, d = Min + f * (Max - Min);
            if (f >= 1) d = Max; else if (f <= 0) d = Min; else d = Math.Round(d / s) * s;
            return Validate(d);
        }

        public bool Equal(object a, object b)
        {
            if (Kind == SettingKind.Number && a != null && b != null)
                return Math.Abs(Convert.ToDouble(a, CultureInfo.InvariantCulture) - Convert.ToDouble(b, CultureInfo.InvariantCulture)) < StepSize * 0.25;
            return Equals(a, b);
        }

        // UX-02 (0.76.1): while a settings session is open, changes go through its draft. A Deferred change is
        // only in the draft until Apply, so the row shows the draft value.
        public static SettingsDraft Draft;
        public object Value { get { object v; if (Draft != null && Draft.TryGetDeferred(this, out v)) return v; return Get != null ? Get() : null; } }
        public bool IsDefault => Kind == SettingKind.Action || Equal(Value, Default);
        public string Text => Format(Value);
        public string DefaultText => Format(Default);

        public string Format(object v)
        {
            if (Kind == SettingKind.Action) return "";
            if (FormatValue != null) return FormatValue(v);
            if (v is bool b) return b ? "On" : "Off";
            if (Kind == SettingKind.Choice && Options != null && OptionNames != null)
            {
                int i = Array.IndexOf(Options, v);
                if (i >= 0 && i < OptionNames.Length) return OptionNames[i];
            }
            if (v is float || v is double)
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                return d >= 20 ? d.ToString("0", CultureInfo.InvariantCulture) : d.ToString("0.00", CultureInfo.InvariantCulture);
            }
            return v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        }

        // Can it be changed in this context? When not, why (shown to the player instead of failing silently).
        public bool CanChange(SettingsContext ctx, out string why)
        {
            why = null;
            if (Where == SettingWhere.MenuOnly && ctx == SettingsContext.InMatch) { why = "Can only be changed from the main menu."; return false; }
            return true;
        }

        // A note about when a change applies, or "" when it applies straight away.
        public string EffectNote(SettingsContext ctx)
        {
            switch (TakesEffect)
            {
                case SettingTakesEffect.NextSpawn: return ctx == SettingsContext.InMatch ? "Applies when you next deploy." : "";
                case SettingTakesEffect.NextMatch: return ctx == SettingsContext.InMatch ? "Applies from the next match." : "";
                case SettingTakesEffect.NextLaunch: return "Applies the next time the game starts.";
            }
            return "";
        }

        // Changing through these keeps every value legal and every screen in agreement.
        public bool TryChange(int dir, SettingsContext ctx) { if (Kind == SettingKind.Action) return false; return TrySet(Stepped(Value, dir), ctx); }
        public bool TrySet(object v, SettingsContext ctx)
        {
            if (!CanChange(ctx, out _) || Set == null) return false;
            if (Draft != null) Draft.Change(this, Validate(v)); else Set(Validate(v));
            return true;
        }
        public bool TryReset(SettingsContext ctx) { if (Kind == SettingKind.Action || IsDefault) return false; return TrySet(Default, ctx); }

        public override string ToString() => Id + " = " + Text;

        // "AimDownSightsMultiplier" -> "Aim Down Sights Multiplier"
        public static string Pretty(string key)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                if (i > 0 && char.IsUpper(key[i]) && !char.IsUpper(key[i - 1])) sb.Append(' ');
                sb.Append(key[i]);
            }
            return sb.ToString();
        }
    }

    // All settings, in registration order (which is display order within a category).
    internal sealed class SettingsRegistry
    {
        readonly List<Setting> all = new List<Setting>();
        readonly Dictionary<string, Setting> byId = new Dictionary<string, Setting>();

        public IReadOnlyList<Setting> All => all;

        public Setting Add(Setting s)
        {
            if (string.IsNullOrEmpty(s.Id)) throw new ArgumentException("setting without id");
            if (byId.ContainsKey(s.Id)) throw new ArgumentException("duplicate setting " + s.Id);
            all.Add(s); byId[s.Id] = s;
            return s;
        }

        public void RemoveWhere(Func<Setting, bool> pred)
        {
            foreach (var s in all.Where(pred).ToList()) { all.Remove(s); byId.Remove(s.Id); }
        }

        public Setting Find(string id) => id != null && byId.TryGetValue(id, out var s) ? s : null;

        // A category's settings, grouped in first-seen group order (Advanced ones only when asked).
        public List<Setting> InCategory(string category, bool advanced)
        {
            var list = all.Where(s => s.Category == category && (advanced || !s.Advanced)).ToList();
            var order = list.Select(s => s.Group).Distinct().ToList();
            return list.OrderBy(s => order.IndexOf(s.Group)).ToList(); // OrderBy is stable
        }

        public int ResetCategory(string category, SettingsContext ctx) => all.Where(s => s.Category == category).Count(s => s.TryReset(ctx));
    }

    // UX-02 transaction (0.76.1, approved 11 Dec): a settings session keeps a draft. Live changes are shown at once
    // (in memory only: the session stops the config file from saving) and Discard puts the committed value back;
    // Deferred changes stay in the draft until Apply. Nothing here touches disk: the adapter (SettingsSession) saves.
    internal sealed class SettingsDraft
    {
        readonly Dictionary<string, object> baseline = new Dictionary<string, object>();   // committed value, at first change
        readonly Dictionary<string, object> pending = new Dictionary<string, object>();    // draft value, only while it differs
        readonly Dictionary<string, Setting> settings = new Dictionary<string, Setting>();
        readonly List<string> order = new List<string>();

        public Func<Setting, PreviewPolicy> Policy = s => PreviewPolicy.Live;
        public Func<Setting, bool> Bypass = s => false;   // UI state (which camera type is being edited): not a change

        public int Count => pending.Count;
        public bool Dirty => pending.Count > 0;
        public bool Changed(string id) => id != null && pending.ContainsKey(id);
        public IEnumerable<Setting> Pending => order.Where(pending.ContainsKey).Select(id => settings[id]);
        public object Committed(Setting s) => s != null && baseline.TryGetValue(s.Id, out var v) ? v : s?.Get?.Invoke();

        public bool TryGetDeferred(Setting s, out object v)
        {
            v = null;
            return s != null && Policy(s) == PreviewPolicy.Deferred && pending.TryGetValue(s.Id, out v);
        }

        public void Change(Setting s, object v)
        {
            if (s == null || s.Set == null) return;
            if (Bypass(s)) { s.Set(v); return; }
            if (!baseline.ContainsKey(s.Id)) { baseline[s.Id] = s.Get != null ? s.Get() : null; settings[s.Id] = s; order.Add(s.Id); }
            if (Policy(s) == PreviewPolicy.Live) s.Set(v);
            if (s.Equal(v, baseline[s.Id])) pending.Remove(s.Id); else pending[s.Id] = v;
        }

        // Apply, step 1: Deferred values into their stores (memory). Undone by RevertDeferred if saving fails.
        public int WriteDeferred()
        {
            int n = 0;
            foreach (var s in Pending.ToList()) if (Policy(s) == PreviewPolicy.Deferred) { s.Set(pending[s.Id]); n++; }
            return n;
        }

        public void RevertDeferred()
        {
            foreach (var s in Pending.ToList()) if (Policy(s) == PreviewPolicy.Deferred) s.Set(baseline[s.Id]);
        }

        // Apply, last step: what was applied is the new committed state.
        public void Commit() { baseline.Clear(); pending.Clear(); settings.Clear(); order.Clear(); }

        // Save guard (UX-02 0.76.1.1): what a save must write instead of the previews, while changes are pending.
        public List<KeyValuePair<Setting, object>> LiveCommitted()
        {
            var l = new List<KeyValuePair<Setting, object>>();
            foreach (var s in Pending) if (Policy(s) == PreviewPolicy.Live) l.Add(new KeyValuePair<Setting, object>(s, baseline[s.Id]));
            return l;
        }

        public object DraftValue(Setting s) => s != null && pending.TryGetValue(s.Id, out var v) ? v : null;

        // Discard: Live previews back to the committed value; Deferred ones were never written.
        public void Discard()
        {
            foreach (var s in Pending.ToList()) if (Policy(s) == PreviewPolicy.Live) s.Set(baseline[s.Id]);
            Commit();
        }
    }

    // UX-02 Apply across stores (0.76.1.1, Nick 11 Dec: "restoring in-memory values alone is insufficient if a
    // preceding store was already written"). Steps run in order; when one fails, Prepare runs (puts memory back to
    // the committed values), then every step that had written - including the failed one, which may be half
    // written - rolls back in reverse order. The report says exactly what happened; nothing claims atomicity.
    internal sealed class ApplyStep
    {
        public string Name;
        public Action Write;
        public Action Rollback;
    }

    internal sealed class ApplyReport
    {
        public bool Ok;
        public string Failed;                                    // the step that threw (null = none)
        public string Error;
        public readonly List<string> Written = new List<string>();        // steps that completed
        public readonly List<string> RolledBack = new List<string>();     // steps restored to the committed values
        public readonly List<string> RollbackFailed = new List<string>(); // steps that may now hold the NEW values
        public bool Clean => Ok || RollbackFailed.Count == 0;            // false = stores may disagree
    }

    internal static class ApplyRunner
    {
        public static ApplyReport Run(IList<ApplyStep> steps, Action prepareRollback)
        {
            var r = new ApplyReport();
            int i = 0;
            for (; i < steps.Count; i++)
            {
                try { steps[i].Write(); r.Written.Add(steps[i].Name); }
                catch (Exception e) { r.Failed = steps[i].Name; r.Error = e.Message; break; }
            }
            if (r.Failed == null) { r.Ok = true; return r; }
            try { prepareRollback?.Invoke(); } catch (Exception e) { r.Error += " (and restoring memory: " + e.Message + ")"; }
            for (int j = i; j >= 0; j--)
            {
                var st = steps[j];
                if (st.Rollback == null) continue;
                try { st.Rollback(); r.RolledBack.Add(st.Name); }
                catch { r.RollbackFailed.Add(st.Name); }
            }
            return r;
        }
    }
}
