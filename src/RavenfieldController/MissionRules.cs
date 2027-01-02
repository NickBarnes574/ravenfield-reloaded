// Difficulty and support of our own missions in the game: the rows on MISSIONS, and the enemy's skill (menu rebuild step 4).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class MissionRules
    {
        static readonly string[] supportGroups = { "VEHICLE DROPS", "FIRE SUPPORT", "DRONES" };

        // The rules of this match under Spec Ops, with Standard support when nobody chose any. Rules of another mode give way, as with every rule row.
        internal static void Ensure(MatchSettings s, MapEntryData map)
        {
            string mode = OwnMaps.ModeOf(map);
            if (s == null || mode == null) return;
            if (s.FieldsMode != mode) { s.Fields.Clear(); s.FieldsMode = mode; }
            if (MissionSetup.Untouched(s.Fields)) MissionSetup.SetSupport(s.Fields, MissionSetup.Standard, So03Drops.Usual);
        }

        internal static int LevelOf(MatchSettings s, MapEntryData map) { string m = OwnMaps.ModeOf(map); return s != null && m != null && s.FieldsMode == m ? MissionSetup.Level(s.Fields) : MissionSetup.Standard; }

        // Looking never changes the rules; the first choice made here does.
        internal static IEnumerable<SettingDef> Rows(MatchSettings s, Func<MapEntryData> map, Action changed)
        {
            string mode = OwnMaps.ModeOf(map());
            if (mode == null) yield break;
            Dictionary<string, string> standard = null;
            Func<IDictionary<string, string>> rules = () =>
            {
                if (s.FieldsMode == mode && !MissionSetup.Untouched(s.Fields)) return s.Fields;
                if (standard == null) MissionSetup.SetSupport(standard = new Dictionary<string, string>(), MissionSetup.Standard, So03Drops.Usual);
                return standard;
            };
            Func<int> level = () => LevelOf(s, map()), support = () => MissionSetup.Support(rules());
            Action<int> setLevel = l => { Ensure(s, map()); MissionSetup.SetLevel(s.Fields, l); }, setSupport = l => { Ensure(s, map()); MissionSetup.SetSupport(s.Fields, l, So03Drops.Usual); };
            yield return new SettingDef
            {
                Label = "Difficulty", Choices = () => MissionSetup.Levels, ChoiceIndex = level, Value = () => MissionSetup.Levels[level()],
                Change = d => setLevel((level() + d + 3) % 3), Reset = () => setLevel(MissionSetup.Standard), Sub = () => MissionSetup.About(level()),
            };
            yield return new SettingDef
            {
                // Custom is only shown, never picked: it comes from the details
                Label = "Support", Choices = () => MissionSetup.Supports.Take(support() == MissionSetup.Custom ? 4 : 3).ToArray(), ChoiceIndex = support, Value = () => MissionSetup.Supports[support()],
                Change = d => setSupport(MissionSetup.Next(support(), d)), Reset = () => setSupport(MissionSetup.Standard), Sub = () => MissionSetup.SupportAbout(support()),
            };
            yield return new SettingDef
            {
                Label = "Support details", RouteLabel = "Open", Value = () => MissionSetup.SupportLine(rules()),
                Activate = () => { Ensure(s, map()); MoreMatchSettings.Show("", s, map, changed, "SUPPORT", g => supportGroups.Contains(g), () => MissionSetup.SupportLine(rules())); },
            };
        }

        // Settings > Gameplay: the rules that stay the same from mission to mission.
        internal static MapEntryData Mission() { return OwnMaps.Is(MatchScreen.CurrentMap) ? Lookup.Map(MatchScreen.CurrentMap) : Lookup.Maps().FirstOrDefault(m => OwnMaps.Is(m)); }
        static bool SquadGroup(string g) { return g.Length > 0 && !supportGroups.Contains(g); }      // respawn time and flags, without a heading, do nothing in our missions
        static List<SettingDef> SquadRows(MatchSettings s) { bool in_ = false; return MatchScreen.MakeDefs(s, Mission, null, null, "", null, 2).Where(d => { if (d.Header) in_ = SquadGroup(d.Label); return in_ && !d.Header; }).ToList(); }
        internal static string SquadLine()
        {
            string map; var s = MatchScreen.PeekLast(out map);
            if (s == null || Mission() == null) return "Default";
            int n = SquadRows(s).Count(d => d.Differs != null && d.Differs());
            return n == 0 ? "Default" : n + " changed";
        }
        internal static void OpenSquad(Action changed)
        {
            MatchScreen.EnsureLoaded();
            if (MatchScreen.Current == null || Mission() == null) { Toast.Show("Open this from the main menu"); return; }
            MoreMatchSettings.Show("", MatchScreen.Current, Mission, () => { MatchScreen.SaveLast(); if (changed != null) changed(); }, "SQUAD RULES", SquadGroup, () => "Used from the next mission on");
        }

        // ---------- in the mission ----------
        static float next; static bool off;
        internal static void Tick()
        {
            if (off || OwnMaps.Level == MissionSetup.Standard || Time.time < next && next - Time.time < 3f) return;
            next = Time.time + 2f;
            try
            {
                var am = ActorManager.instance; var me = am != null ? am.player : null;
                if (me == null || !OwnMaps.Here) return;
                foreach (var a in am.actors)
                {
                    if (a == null || a.dead || a.team == me.team) continue;
                    var ai = a.controller as AiActorController;
                    if (ai != null) ai.skill = (AiActorController.SkillLevel)MissionSetup.Skill(OwnMaps.Level, (int)ai.skill);
                }
            }
            catch (Exception e) { off = true; Plugin.Log.LogWarning("Mission difficulty: " + e.Message); }
        }
    }
}
