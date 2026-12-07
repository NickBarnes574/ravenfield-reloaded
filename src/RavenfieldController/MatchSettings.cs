// Match settings, independent of any UI: used for single matches, map list defaults and per-map
// overrides. Every field is optional; Merge layers an override on top of its defaults, and Build turns
// the result into the game's own GameModeParameters for a map.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Ravenfield.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class MatchSettings
    {
        public string Mode;
        public int? Length, Team, Bots0, Bots1;
        public float? Respawn;
        public bool? Night, Flags;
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
            if (o.Night.HasValue) r.Night = o.Night;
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
            if (full.Night.HasValue && full.Night != b.Night) d.Night = full.Night;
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
            Mode = null; Length = Team = Bots0 = Bots1 = null; Respawn = null; Night = Flags = null; Preset = null;
            FieldsMode = null; Fields.Clear();
        }

        // Copy every setting from o (in place).
        public void CopyFrom(MatchSettings o)
        {
            Mode = o.Mode; Length = o.Length; Team = o.Team; Bots0 = o.Bots0; Bots1 = o.Bots1; Respawn = o.Respawn;
            Night = o.Night; Flags = o.Flags; Preset = o.Preset; FieldsMode = o.FieldsMode; Fields = new Dictionary<string, string>(o.Fields);
        }

        // A short line naming what this layer sets, e.g. "Battle · Night · 40/40 bots · 2 mode settings".
        public string Summary(int max = 4)
        {
            var parts = new List<string>();
            if (Mode != null) parts.Add(Mode);
            if (Night.HasValue) parts.Add(Night.Value ? "Night" : "Day");
            if (Bots0.HasValue || Bots1.HasValue) parts.Add((Bots0.HasValue ? Bots0.Value.ToString() : "auto") + "/" + (Bots1.HasValue ? Bots1.Value.ToString() : "auto") + " bots");
            if (Respawn.HasValue) parts.Add(Mathf.RoundToInt(Respawn.Value) + " s respawn");
            if (Team.HasValue) { try { parts.Add(Team.Value < 0 ? "Spectate" : GameManager.instance.GetTeamName(Team.Value)); } catch { } }
            if (Length.HasValue) parts.Add("length set");
            if (Flags.HasValue) parts.Add(Flags.Value ? "flags on" : "flags off");
            if (Fields.Count > 0) parts.Add(Fields.Count + (Fields.Count == 1 ? " mode setting" : " mode settings"));
            if (parts.Count > max) { int more = parts.Count - (max - 1); parts = parts.Take(max - 1).ToList(); parts.Add("+" + more + " more"); }
            return string.Join("  ·  ", parts.ToArray());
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
            if (Night.HasValue) lines.Add(p + "night=" + (Night.Value ? 1 : 0));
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
                case "flags": Flags = v == "1" || v == "true"; return true;
                case "preset": Preset = v; return true;
                case "fieldsmode": FieldsMode = v; return true;
            }
            if (key.StartsWith("field.")) { Fields[key.Substring(6)] = v; return true; }
            return false;
        }

        // ---------- from the game's Instant Action screen ----------
        static FieldInfo F(string n) => AccessTools.Field(typeof(InstantActionConfigMenu), n);
        static readonly FieldInfo fTeam = F("playerTeamDD"), fBots0 = F("botAmountEagleIF"), fBots1 = F("botAmountRavenIF"),
            fRespawn = F("respawnTimeIF"), fFlags = F("configFlagsToggle"), fLength = F("gameLengthDD"), fManual = F("botAmountChangedManually");

        public static MatchSettings FromInstantAction(InstantActionConfigMenu ia)
        {
            var s = new MatchSettings();
            if (ia == null) return s;
            try
            {
                if (ia.selectedGameMode != null) s.Mode = ia.selectedGameMode.name;
                var team = fTeam?.GetValue(ia) as TMP_Dropdown;
                if (team != null) s.Team = team.value >= 2 || team.value < 0 ? -1 : team.value;
                var len = fLength?.GetValue(ia) as TMP_Dropdown;
                if (len != null) s.Length = len.value;
                // Bots only count as chosen when the player typed them; otherwise each map uses its suggestion.
                bool manual = fManual != null && (bool)fManual.GetValue(ia);
                if (manual)
                {
                    if (fBots0?.GetValue(ia) is TMP_InputField b0 && int.TryParse(b0.text, out int n0)) s.Bots0 = n0;
                    if (fBots1?.GetValue(ia) is TMP_InputField b1 && int.TryParse(b1.text, out int n1)) s.Bots1 = n1;
                }
                if (fRespawn?.GetValue(ia) is TMP_InputField rs && int.TryParse(rs.text, out int r)) s.Respawn = r;
                if (fFlags?.GetValue(ia) is Toggle fl) s.Flags = fl.isOn;
                if (PreviewTerrain.instance != null) s.Night = PreviewTerrain.instance.isNight;
                var c = ia.gameModeConfiguration;
                if (c != null)
                {
                    s.FieldsMode = s.Mode;
                    foreach (var kv in c.integers) if (!IsCommon(kv.Key)) s.Fields["i:" + kv.Key] = kv.Value.ToString(Inv);
                    foreach (var kv in c.floats) if (!IsCommon(kv.Key)) s.Fields["f:" + kv.Key] = kv.Value.ToString(Inv);
                    foreach (var kv in c.ranges) s.Fields["r:" + kv.Key] = kv.Value.ToString(Inv);
                    foreach (var kv in c.bools) s.Fields["b:" + kv.Key] = kv.Value ? "1" : "0";
                    foreach (var kv in c.strings) s.Fields["s:" + kv.Key] = kv.Value ?? "";
                    foreach (var kv in c.dropdowns) if (!IsCommon(kv.Key)) s.Fields["d:" + kv.Key] = kv.Value.ToString(Inv);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("MatchSettings from Instant Action: " + e.Message); }
            return s;
        }

        static bool IsCommon(string id) => id == "countTeam0" || id == "countTeam1" || id == "respawnTime" || id == "gameLength";

        // ---------- to the game's parameters ----------
        public GameModeParameters Build(MapEntryData map)
        {
            var mode = Lookup.Mode(Mode) ?? GameManager.GetDefaultGameMode();
            var p = new GameModeParameters
            {
                gameMode = mode,
                playerTeam = Team ?? 0,
                nightMode = Night ?? false,
                configFlags = (Flags ?? false) && mode.canConfigureFlags,
            };
            p.configuration = new ConfigurationData(mode.configuration);
            if (FieldsMode != null && string.Equals(FieldsMode, mode.name, StringComparison.OrdinalIgnoreCase))
                foreach (var kv in Fields) ApplyField(p.configuration, kv.Key, kv.Value);
            int suggested = map != null ? map.metaData.suggestedBots / 2 : 15;
            p.configuration.SetInt("countTeam0", Bots0 ?? suggested);
            p.configuration.SetInt("countTeam1", Bots1 ?? suggested);
            p.configuration.SetFloat("respawnTime", Mathf.Clamp(Respawn ?? 5f, 1f, 120f));
            p.configuration.SetDropdown("gameLength", Length ?? 1);
            try { p.playerHasAllWeapons = GameManager.instance.gameInfo.activeMutators.Contains(ModManager.instance.builtInMutators[0]); } catch { }
            if (mode.sourceMod.isOfficialContent && mode.name.Equals("haunted", StringComparison.InvariantCultureIgnoreCase)) p.nightMode = true;
            return p;
        }

        static void ApplyField(ConfigurationData c, string key, string v)
        {
            if (key.Length < 3) return;
            string id = key.Substring(2);
            int i; float f;
            switch (key[0])
            {
                case 'i': if (int.TryParse(v, NumberStyles.Integer, Inv, out i)) c.SetInt(id, i); break;
                case 'f': if (float.TryParse(v, NumberStyles.Float, Inv, out f)) c.SetFloat(id, f); break;
                case 'r': if (float.TryParse(v, NumberStyles.Float, Inv, out f)) c.SetRange(id, f); break;
                case 'b': c.SetBool(id, v == "1"); break;
                case 's': c.SetString(id, v); break;
                case 'd': if (int.TryParse(v, NumberStyles.Integer, Inv, out i)) c.SetDropdown(id, i); break;
            }
        }
    }

    // Game data lookups shared by the rebuilt screens.
    internal static class Lookup
    {
        public static List<MapEntryData> Maps()
        {
            var list = new List<MapEntryData>();
            try
            {
                foreach (var m in ModManager.AllBuiltInMaps()) if (m != null && m.metaData.visibleInInstantAction) list.Add(m);
                foreach (var m in ModManager.AllCustomMaps())
                {
                    if (m == null) continue;
                    try { m.GetOrLoadMetadata(); } catch { }
                    if (m.metaData.visibleInInstantAction) list.Add(m);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Map list: " + e.Message); }
            return list;
        }

        public static MapEntryData Map(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return null;
            foreach (var m in ModManager.AllAvailableMaps())
                if (m != null && string.Equals(m.sceneName, scene, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        public static string MapName(MapEntryData m)
        {
            if (m == null) return "?";
            string n = m.metaData.displayName;
            return string.IsNullOrEmpty(n) ? Path.GetFileNameWithoutExtension(m.sceneName) : n;
        }
        public static string MapName(string scene) { var m = Map(scene); return m != null ? MapName(m) : Path.GetFileNameWithoutExtension(scene ?? "?") + " (missing)"; }

        public static List<GameModeInfo> Modes() => GameManager.AvailableGameModes().Where(x => x != null).ToList();
        public static GameModeInfo Mode(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var m in Modes()) if (string.Equals(m.name, name, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }
        public static bool Scripted(string scene) { var m = Map(scene); return m != null && m.metaData.hasBuiltInGameMode; }

        // What each official mode is about (the game itself has no descriptions). Mod modes get a generic text.
        public static string[] ModeAbout(GameModeInfo m)
        {
            string n = m != null ? m.name.ToLowerInvariant() : "";
            bool official = m != null && m.sourceMod != null && m.sourceMod.isOfficialContent;
            if (official)
                switch (n)
                {
                    case "battle": return new[] { "WEAR DOWN THE ENEMY'S BATTALIONS",
                        "Both teams start with battalions of reinforcements. Every soldier a team loses drains its battalion strength, so trading well matters as much as taking ground. Flags decide where the front line is and where you can spawn.",
                        "Destroy every enemy battalion", "Yes, until your team runs out of battalions" };
                    case "point match": return new[] { "HOLD FLAGS, RACK UP POINTS",
                        "Kills score points for your team, and each kill is worth more the more flags you hold. Spread out, hold ground and let the score climb. Respawns never run out, so the pressure keeps up all match.",
                        "Reach the target score first, or capture every flag", "Unlimited" };
                    case "domination": return new[] { "FIGHT OVER THREE ACTIVE FLAGS",
                        "Only a few flags are live at a time. Holding them fills your domination bar, and when it fills the enemy loses a battalion and new flags are picked. The fight keeps moving around the map.",
                        "Destroy every enemy battalion", "Yes, until your team runs out of battalions" };
                    case "skirmish": return new[] { "NO RESPAWNS, EVERY LIFE COUNTS",
                        "There are no normal respawns. When you go down you take over a surviving teammate, and airborne reinforcements drop in once your side gets thin. Slower, more careful fights.",
                        "Wipe out the enemy, or fill the flag score first", "Only with airborne reinforcements" };
                    case "haunted": return new[] { "SURVIVE THE NIGHT",
                        "You and three squadmates hold out against waves of skeletons at night. Kills push the waves forward, each one tougher than the last.",
                        "Survive every wave", "None: if you die, it's over" };
                    case "spec ops": return new[] { "SMALL SQUAD, STEALTH OBJECTIVES",
                        "Lead a small squad behind enemy lines and complete every objective, such as clearing a camp or taking out the commander. Getting spotted raises the alarm and brings reinforcements.",
                        "Complete all objectives", "None: if you die, the mission fails" };
                }
            return new[] { official ? "OFFICIAL MODE" : "MOD GAME MODE",
                "A game mode" + (m != null && m.sourceMod != null && !official ? " from " + m.sourceMod.title : "") + ". Its rules come from the mode itself.", "See the mode's description", "Depends on the mode" };
        }

        // Settings a mode shows (common ones it allows plus its own fields), for the mode browser.
        public static List<string> ModeSettings(GameModeInfo m)
        {
            var list = new List<string>();
            var c = m != null ? m.configuration : null;
            if (c == null) return list;
            if (c.showGameLengthConfig) list.Add("Game length");
            if (c.showBotCountConfig) list.Add("Bots per team");
            if (c.showRespawnTimeConfig) list.Add("Respawn time");
            if (m.canConfigureFlags) list.Add("Configure flags");
            Action<IEnumerable<SortableConfigurationField>> add = fs => { if (fs != null) foreach (var f in fs) if (f != null && !string.IsNullOrEmpty(f.displayName)) list.Add(f.displayName); };
            add(c.integers); add(c.floats); add(c.ranges); add(c.bools); add(c.dropdowns); add(c.strings);
            return list;
        }

        public static string MapInfo(MapEntryData m)
        {
            if (m == null) return "";
            var md = m.metaData;
            var v = new List<string>();
            if (md.hasGroundVehicles) v.Add("ground");
            if (md.hasAirVehicles) v.Add("air");
            if (md.hasNavalVehicles) v.Add("naval");
            var lines = new List<string>
            {
                Row("Source", m.IsOfficial() ? "Official" : m.GetModTitle()),
                Row("Suggested bots", md.suggestedBots.ToString()),
                Row("Vehicles", v.Count > 0 ? string.Join(", ", v.ToArray()) : "none"),
                Row("Biome", Nice(md.mapBiome.ToString()) + "  ·  " + Nice(md.mapTerrain.ToString())),
                Row("Game modes", md.hasBuiltInGameMode ? "Map's own (scripted)" : "Any"),
            };
            return string.Join("\n", lines.ToArray());
        }
        static string Row(string k, string v) => "<color=#9aa0aa>" + k + "</color>   " + v;
        static string Nice(string s) => s.Length == 0 ? s : s.Substring(0, 1) + s.Substring(1).ToLowerInvariant();
    }
}
