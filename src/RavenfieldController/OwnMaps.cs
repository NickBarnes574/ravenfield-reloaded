// Maps that belong to Ravenfield: Reloaded itself (first one: Mountain Base, made by its own map plugin). They come in through the
// game's list of custom maps with Reloaded as their source; here is what the screens and the match need to know about them.
using System;
using UnityEngine;

namespace RavenfieldController
{
    internal static class OwnMaps
    {
        public static bool Is(MapEntryData m) { try { return m != null && m.sourceMod != null && !m.IsOfficial() && m.sourceMod.title == MapQuery.OwnSource; } catch { return false; } }
        public static bool Is(string scene) => !string.IsNullOrEmpty(scene) && Is(Lookup.Map(scene));

        public static bool Any() { foreach (var m in Lookup.Maps()) if (Is(m)) return true; return false; }

        // Snow: both sides wear winter uniforms there (SoldierKit). The map's plugin says so once, when it makes its map entry.
        static readonly System.Collections.Generic.HashSet<string> winter = new System.Collections.Generic.HashSet<string>();
        public static void SetWinter(string scene, bool on) { if (string.IsNullOrEmpty(scene)) return; if (on) winter.Add(scene); else winter.Remove(scene); }
        public static bool Winter { get { var m = GameManager.instance != null ? GameManager.instance.lastMapEntry : null; return m != null && m.sceneName != null && winter.Contains(m.sceneName) && Is(m); } }

        // How hard the mission is: 0 Relaxed, 1 Standard, 2 Brutal (MissionSetup). The map's plugin reads it when the mission starts.
        public static int Level { get; internal set; } = MissionSetup.Standard;
        public static bool Here { get { return GameManager.instance != null && Is(GameManager.instance.lastMapEntry); } }

        // They are built round one mission, so they always play Spec Ops, whatever the match settings or a rotation say.
        public static string ModeOf(MapEntryData m)
        {
            if (!Is(m)) return null;
            try { return GameModeInfo.officialSpecOps != null ? GameModeInfo.officialSpecOps.name : null; } catch { return null; }
        }
        public static string Mode(MapEntryData m, string chosen) => ModeOf(m) ?? chosen;
        public static string Mode(string scene, string chosen) => Mode(Lookup.Map(scene), chosen);
    }
}
