// Match settings, the Unity-free part: the fields, layering (Merge/Diff) and the key=value text form.
// MatchSettings.cs adds the game side (reading the Instant Action screen, Build, Summary).
// tests/run.sh compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace RavenfieldController
{
    internal partial class MatchSettings
    {
        public string Mode;
        public int? Length, Team, Bots0, Bots1;
        public float? Respawn;
        public bool? Night, Flags;
        public string Hour;                                                // "morning" or "evening" on our own maps, always set together with Night; null = plain day or night
        public string Preset;
        public string FieldsMode;                                          // the mode the fields below belong to
        public Dictionary<string, string> Fields = new Dictionary<string, string>();   // "i:id" / "f:" / "r:" / "b:" / "s:" / "d:"

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public MatchSettings Clone()
        {
            var c = (MatchSettings)MemberwiseClone();
            c.Fields = new Dictionary<string, string>(Fields);
            return c;
        }

        public static MatchSettings Merge(MatchSettings b, MatchSettings o)
        {
            var r = (b ?? new MatchSettings()).Clone();
            if (o == null) return r;
            if (o.Mode != null) r.Mode = o.Mode;
            if (o.Length.HasValue) r.Length = o.Length;
            if (o.Team.HasValue) r.Team = o.Team;
            if (o.Bots0.HasValue) r.Bots0 = o.Bots0;
            if (o.Bots1.HasValue) r.Bots1 = o.Bots1;
            if (o.Respawn.HasValue) r.Respawn = o.Respawn;
            if (o.Night.HasValue) { r.Night = o.Night; r.Hour = o.Hour; }
            if (o.Flags.HasValue) r.Flags = o.Flags;
            if (o.Preset != null) r.Preset = o.Preset;
            if (o.Fields.Count > 0)
            {
                // Same mode: layer key by key. Different mode: the base's fields don't apply any more.
                if (r.FieldsMode != null && string.Equals(r.FieldsMode, o.FieldsMode, StringComparison.OrdinalIgnoreCase))
                    foreach (var kv in o.Fields) r.Fields[kv.Key] = kv.Value;
                else { r.FieldsMode = o.FieldsMode; r.Fields = new Dictionary<string, string>(o.Fields); }
            }
            return r;
        }

        // The time of day as our own maps play it. Other maps only know day and night.
        public Daytime Time { get { return Night ?? false ? Daytime.Night : Hour == "morning" ? Daytime.Morning : Hour == "evening" ? Daytime.Evening : Daytime.Day; } }
        public void SetTime(Daytime t) { Night = t == Daytime.Night; Hour = t == Daytime.Morning ? "morning" : t == Daytime.Evening ? "evening" : null; }
        public string TimeWord(bool own) { return own ? Time.ToString() : Night ?? false ? "Night" : "Day"; }

        // Only what "full" sets differently from "b" (both effective settings).
        public static MatchSettings Diff(MatchSettings b, MatchSettings full)
        {
            b = b ?? new MatchSettings();
            var d = new MatchSettings();
            if (full.Mode != null && full.Mode != b.Mode) d.Mode = full.Mode;
            if (full.Length.HasValue && full.Length != b.Length) d.Length = full.Length;
            if (full.Team.HasValue && full.Team != b.Team) d.Team = full.Team;
            if (full.Bots0.HasValue && full.Bots0 != b.Bots0) d.Bots0 = full.Bots0;
            if (full.Bots1.HasValue && full.Bots1 != b.Bots1) d.Bots1 = full.Bots1;
            if (full.Respawn.HasValue && full.Respawn != b.Respawn) d.Respawn = full.Respawn;
            if (full.Night.HasValue && (full.Night != b.Night || full.Hour != b.Hour)) { d.Night = full.Night; d.Hour = full.Hour; }
            if (full.Flags.HasValue && full.Flags != b.Flags) d.Flags = full.Flags;
            if (full.FieldsMode != null)
            {
                bool same = string.Equals(full.FieldsMode, b.FieldsMode, StringComparison.OrdinalIgnoreCase);
                foreach (var kv in full.Fields)
                    if (!same || !b.Fields.TryGetValue(kv.Key, out var v) || v != kv.Value) d.Fields[kv.Key] = kv.Value;
                if (d.Fields.Count > 0) d.FieldsMode = full.FieldsMode;
            }
            return d;
        }

        // Forget every setting (in place, so screens holding this object see it).
        public void Clear()
        {
            Mode = null; Length = Team = Bots0 = Bots1 = null; Respawn = null; Night = Flags = null; Hour = null; Preset = null;
            FieldsMode = null; Fields.Clear();
        }

        // Copy every setting from o (in place).
        public void CopyFrom(MatchSettings o)
        {
            Mode = o.Mode; Length = o.Length; Team = o.Team; Bots0 = o.Bots0; Bots1 = o.Bots1; Respawn = o.Respawn;
            Night = o.Night; Hour = o.Hour; Flags = o.Flags; Preset = o.Preset; FieldsMode = o.FieldsMode; Fields = new Dictionary<string, string>(o.Fields);
        }

        public int OverrideCount =>
            (Mode != null ? 1 : 0) + (Length.HasValue ? 1 : 0) + (Team.HasValue ? 1 : 0) + (Bots0.HasValue ? 1 : 0) + (Bots1.HasValue ? 1 : 0)
            + (Respawn.HasValue ? 1 : 0) + (Night.HasValue ? 1 : 0) + (Flags.HasValue ? 1 : 0) + (Preset != null ? 1 : 0) + Fields.Count;

        // ---------- text form: one "key=value" per line, with a prefix ----------
        public void Write(List<string> lines, string p)
        {
            if (Mode != null) lines.Add(p + "mode=" + Mode);
            if (Length.HasValue) lines.Add(p + "length=" + Length.Value);
            if (Team.HasValue) lines.Add(p + "team=" + Team.Value);
            if (Bots0.HasValue) lines.Add(p + "bots0=" + Bots0.Value);
            if (Bots1.HasValue) lines.Add(p + "bots1=" + Bots1.Value);
            if (Respawn.HasValue) lines.Add(p + "respawn=" + Respawn.Value.ToString(Inv));
            if (Night.HasValue) { lines.Add(p + "night=" + (Night.Value ? 1 : 0)); if (Hour != null) lines.Add(p + "hour=" + Hour); }
            if (Flags.HasValue) lines.Add(p + "flags=" + (Flags.Value ? 1 : 0));
            if (Preset != null) lines.Add(p + "preset=" + Preset);
            if (Fields.Count > 0)
            {
                lines.Add(p + "fieldsmode=" + (FieldsMode ?? ""));
                foreach (var kv in Fields) lines.Add(p + "field." + kv.Key + "=" + kv.Value);
            }
        }

        public bool Read(string key, string v)
        {
            int i; float f;
            switch (key)
            {
                case "mode": Mode = v; return true;
                case "length": if (int.TryParse(v, out i)) Length = i; return true;
                case "team": if (int.TryParse(v, out i)) Team = i; return true;
                case "bots0": if (int.TryParse(v, out i)) Bots0 = i; return true;
                case "bots1": if (int.TryParse(v, out i)) Bots1 = i; return true;
                case "respawn": if (float.TryParse(v, NumberStyles.Float, Inv, out f)) Respawn = f; return true;
                case "night": Night = v == "1" || v == "true"; return true;
                case "hour": Hour = v == "morning" || v == "evening" ? v : null; return true;
                case "flags": Flags = v == "1" || v == "true"; return true;
                case "preset": Preset = v; return true;
                case "fieldsmode": FieldsMode = v; return true;
            }
            if (key.StartsWith("field.")) { Fields[key.Substring(6)] = v; return true; }
            return false;
        }
    }
}
