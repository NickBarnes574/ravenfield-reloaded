// Deploy screen input (Nick 11 Dec: "when the deploy screen appears I can't do anything for 5-6 s", vanilla too).
// Runs d1-d3 (PerfTrace watch): the map's own EventSystem exists, but Unity's static list of EventSystems still
// holds a destroyed one at the front, and EventSystem.current is just "the first in the list", so it reads as none
// for ~8 s: uGUI (mouse) and MenuNav (pad, needs EventSystem.current) ignore all input until something reorders it.
// This drops destroyed entries from that list as soon as current reads as destroyed. Fallback: in a match with no
// live EventSystem at all, add a plain one (EventSystem + StandaloneInputModule) and remove it when another is up.
// [Settings] EventSystemGuard turns it off.
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RavenfieldController
{
    internal static class EventSystemGuard
    {
        static ConfigEntry<bool> enabled;
        static GameObject ours;
        static float checkAt;
        static readonly FieldInfo listField = AccessTools.Field(typeof(EventSystem), "m_EventSystems");

        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Settings", "EventSystemGuard", true, "Input fix: when a match starts before the game's own UI input system exists (the first seconds of the deploy screen), add a temporary one so mouse and controller work at once.");
        }

        public static void Tick()
        {
            if (enabled == null || !enabled.Value) { if (ours != null) Remove("switched off"); return; }
            if (Time.unscaledTime < checkAt) return;
            checkAt = Time.unscaledTime + 0.1f;
            try
            {
                // d3: Unity's list of EventSystems kept a destroyed one at the front, and EventSystem.current is
                // simply "the first in the list", so it read as none although the match's own EventSystem was there.
                // Dropping dead entries lets the real one take over at once.
                if ((object)EventSystem.current != null && EventSystem.current == null)
                {
                    int dropped = DropDestroyed();
                    if (dropped > 0)
                    {
                        Plugin.Log.LogInfo("[Input] dropped " + dropped + " destroyed EventSystem(s); current is now " + Name(EventSystem.current));
                        PerfTrace.Mark("event system guard: dropped " + dropped + " destroyed; now " + Describe());
                    }
                }
                if (ours != null)
                {
                    if (OthersEnabled() > 0) Remove("another EventSystem is up: " + Describe());
                    return;
                }
                bool inMatch = GameManager.instance != null && GameManager.instance.ingame;
                if (!inMatch || EventSystem.current != null || OthersEnabled() > 0) return;
                ours = new GameObject("RF EventSystem");
                ours.AddComponent<EventSystem>();
                ours.AddComponent<StandaloneInputModule>();
                Plugin.Log.LogInfo("[Input] no EventSystem in the match yet: added a temporary one");
                PerfTrace.Mark("event system guard: added; now " + Describe() + "; current " + Name(EventSystem.current));
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Input] event system guard: " + e.Message); checkAt = Time.unscaledTime + 5f; }
        }

        static int DropDestroyed()
        {
            var list = listField != null ? listField.GetValue(null) as List<EventSystem> : null;
            if (list == null) return 0;
            return list.RemoveAll(es => (object)es == null || es == null);
        }

        static int OthersEnabled()
        {
            var list = listField != null ? listField.GetValue(null) as List<EventSystem> : null;
            if (list == null) return 0;
            int n = 0;
            foreach (var es in list) if (es != null && es.isActiveAndEnabled && es.gameObject != ours) n++;
            return n;
        }

        // Diagnostics (d2: the guard flipped every 0.1 s while EventSystem.current stayed null): what the list holds.
        internal static string Describe()
        {
            var list = listField != null ? listField.GetValue(null) as List<EventSystem> : null;
            if (list == null) return "no list";
            var parts = new List<string>();
            foreach (var es in list)
            {
                if ((object)es == null) { parts.Add("(null ref)"); continue; }
                if (es == null) { parts.Add("(destroyed)"); continue; }
                parts.Add((es.gameObject == ours ? "OURS " : "") + es.name + "@" + es.gameObject.scene.name + (es.isActiveAndEnabled ? "" : "(off)"));
            }
            return list.Count + " [" + string.Join(", ", parts.ToArray()) + "]";
        }
        static string Name(EventSystem es) { return (object)es == null ? "null" : es == null ? "destroyed" : es.name; }

        static void Remove(string why)
        {
            Object.Destroy(ours);
            ours = null;
            Plugin.Log.LogInfo("[Input] temporary EventSystem removed: " + why);
            PerfTrace.Mark("event system guard: removed (" + why + ")");
        }
    }
}
