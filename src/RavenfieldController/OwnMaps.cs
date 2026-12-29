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
