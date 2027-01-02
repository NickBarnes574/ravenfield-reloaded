// Which soldiers each side wears (Nick, 31 Dec 2026: blue "the green guys", red "the new red uniformed guys"). The game keeps a skin
// inside its army presets and starts with the last preset, so an old one from another pack came back every time. Here the last choice
// a player made wins: the soldier page, the match setup, the army editor or a team file. Presets change weapons and vehicles only.
// Rules: SideSoldiers in SoldierKitModel.cs. A campaign and a co-op host's armies are left alone.
using System;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SoldierSides
    {
        static readonly ConfigEntry<string>[] kept = new ConfigEntry<string>[2];
        static readonly bool[] waiting = new bool[2];      // to be put on as soon as its skin is loaded
        static GameInfoContainer seen; static GameModeBase told;

        public static void Bind(ConfigFile c)
        {
            const string what = "The soldiers of the {0} side: faction,color (such as raven,red), game = the game's own soldier, or another pack's skin as the army editor writes it.";
            kept[0] = c.Bind("Game", "BlueSoldiers", SideSoldiers.Default(0).Write(), string.Format(what, "blue"));
            kept[1] = c.Bind("Game", "RedSoldiers", SideSoldiers.Default(1).Write(), string.Format(what, "red"));
        }

        static TeamInfo Info(int team) { var g = GameManager.instance; return g != null && g.gameInfo != null ? g.gameInfo.team[team] : null; }
        public static SoldierBuild DefaultOf(int team) { var d = SideSoldiers.Default(team); return SoldierBuild.Of(d.Faction, d.Color); }
        public static string Label(int team) { var t = Info(team); return t == null || t.skin == null ? "The game's own soldier" : t.skin.name; }

        // What this team wears now is what the player wants from now on.
        public static void Remember(int team)
        {
            var t = Info(team); if (t == null) return; var s = t.skin; var b = SoldierKit.Team(team); waiting[team] = false;
            var n = b != null ? SideSoldiers.Of(b.Faction, b.Color) : s == null || string.IsNullOrEmpty(s.name) ? new SideSoldiers { Game = true }
                : new SideSoldiers { Skin = s.name, Folder = s.sourceMod != null ? s.sourceMod.directoryName : "" };
            kept[team].Value = n.Write();
        }
        public static void Reset(int team)
        {
            kept[team].Value = SideSoldiers.Default(team).Write(); if (!Wear(team)) waiting[team] = true;
            try { GamePreview.UpdatePreview(); } catch { }
        }

        // False while its skin is not there (content still loading, or the pack is gone).
        static bool Wear(int team)
        {
            var t = Info(team); if (t == null) return false; var n = SideSoldiers.Read(kept[team].Value, team);
            if (n.Game) { t.skin = null; return true; }
            var s = n.Ours ? SoldierKit.Skin(n.Faction, n.Color) : ModManager.instance == null || ModManager.instance.actorSkins == null ? null
                : ModManager.instance.actorSkins.FirstOrDefault(x => x != null && x.name == n.Skin && x.sourceMod != null && (x.sourceMod.directoryName ?? "") == n.Folder);
            if (s == null) return false;
            t.skin = s; return true;
        }
        static bool Campaign { get { return GameManager.IsPlayingCampaign(); } }
        static void Again() { waiting[0] = waiting[1] = true; Put(); }
        static void Put() { for (int t = 0; t < 2; t++) if (waiting[t] && Wear(t)) waiting[t] = false; }

        public static void Tick()
        {
            var g = GameManager.instance; if (g == null || g.gameInfo == null) return;
            if (!ReferenceEquals(seen, g.gameInfo)) { seen = g.gameInfo; if (!Campaign) Again(); }      // the game started or left a campaign: fresh armies
            var now = GameModeBase.activeGameMode;
            if (now == null) { told = null; if ((waiting[0] || waiting[1]) && !Campaign) Put(); return; }
            if (ReferenceEquals(told, now) || ActorManager.instance == null || ActorManager.instance.actorSkin == null) return;
            told = now; var w = ActorManager.instance.actorSkin;
            Plugin.Log.LogInfo("[Soldiers] blue wears " + Worn(w[0]) + ", red wears " + Worn(w[1]) + " (kept: " + kept[0].Value + " / " + kept[1].Value + ")");
        }
        static string Worn(ActorSkin s) { return s == null ? "nothing yet" : ReferenceEquals(s, ActorManager.instance.defaultActorSkin) ? "the game's own soldier" : s.name; }

        public static class Patches
        {
            // A finalizer: with the game's own page never opened a preset can stop halfway with an error, after it has changed the soldiers.
            [HarmonyFinalizer, HarmonyPatch(typeof(InstantActionConfigMenu), "LoadGameConfiguration")]
            static void Preset() { try { if (!Campaign) { Again(); GamePreview.UpdatePreview(); } } catch (Exception e) { Plugin.Log.LogWarning("[Soldiers] preset: " + e.Message); } }

            // The Instant Action page sets the game's own armies the first time it starts up, without a preset.
            [HarmonyPostfix, HarmonyPatch(typeof(GameInfoContainer), "LoadOfficial")]
            static void Official(GameInfoContainer __instance) { try { var g = GameManager.instance; if (g != null && ReferenceEquals(g.gameInfo, __instance) && !Campaign) Again(); } catch (Exception e) { Plugin.Log.LogWarning("[Soldiers] armies: " + e.Message); } }

            // The game's own skin picker counts as a choice too.
            [HarmonyPostfix, HarmonyPatch(typeof(SkinEntryObject), "Select")]
            static void Picked() { try { Remember(TeamConfigPanel.pickingTeam); } catch (Exception e) { Plugin.Log.LogWarning("[Soldiers] pick: " + e.Message); } }

            // The soldiers kept here do not make the vanilla armies "modified".
            [HarmonyPrefix, HarmonyPatch(typeof(InstantActionConfigMenu), "IsDefaultTeamDirty")]
            static void Hide(int team, out ActorSkin __state) { var t = Info(team); __state = t != null ? t.skin : null; if (t != null && SoldierKit.Team(team) != null) t.skin = null; }
            [HarmonyFinalizer, HarmonyPatch(typeof(InstantActionConfigMenu), "IsDefaultTeamDirty")]
            static void Unhide(int team, ActorSkin __state) { var t = Info(team); if (t != null) t.skin = __state; }

            // A kept skin whose pack is gone by the time a match starts: the side's default, for this match only.
            [HarmonyPrefix, HarmonyPatch(typeof(ActorManager), "StartGame")]
            static void Start()
            {
                try
                {
                    if (Campaign) return; Put();
                    for (int t = 0; t < 2; t++) if (waiting[t]) { var d = SideSoldiers.Default(t); var s = SoldierKit.Skin(d.Faction, d.Color); if (s != null) Info(t).skin = s; Plugin.Log.LogWarning("[Soldiers] skin not found: " + kept[t].Value); }
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Soldiers] start: " + e.Message); }
            }
            [HarmonyPostfix, HarmonyPatch(typeof(ActorManager), "StartGame")]
            static void Winter() { try { if (!Campaign) SoldierKit.DressTeams(); } catch (Exception e) { Plugin.Log.LogWarning("[Soldiers] winter: " + e.Message); } }
        }
    }
}
