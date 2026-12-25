// PERF-01b: writes down everything a content load registered, in order, so that two benchmark launches can be compared:
// files, the Lua scripts tied to each file, weapons, vehicles, turrets, skins, mutators and RavenM's co-op tags.
// Only in a benchmark launch; reads only. The same mods must give the same text whichever way they were loaded.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ContentPrint
    {
        static readonly List<string> files = new List<string>();
        static readonly List<string> scripts = new List<string>();   // of the file being loaded now
        static FieldInfo fSources, fAsset, fId;
        static int seen;

        public static void Init(Harmony h)
        {
            try
            {
                fSources = AccessTools.Field(typeof(ModManager), "textAssetSources");
                var source = fSources.FieldType.GetGenericArguments()[0];
                fAsset = AccessTools.Field(source, "textAsset"); fId = AccessTools.Field(source, "bundleId");
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.ReloadModContent)), postfix: new HarmonyMethod(typeof(ContentPrint), nameof(Begin)));
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.ReleaseBundleLoadAndAssignRSBundleID)), postfix: new HarmonyMethod(typeof(ContentPrint), nameof(Collect)));
                h.Patch(AccessTools.Method(typeof(ModManager), nameof(ModManager.OnWorkerContentObjectReady)), postfix: new HarmonyMethod(typeof(ContentPrint), nameof(FileReady)));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] content list: " + e.Message); }
        }

        static void Begin() { files.Clear(); scripts.Clear(); seen = 0; }

        // The scripts the game has just tied to a bundle. "other" would be a script tied to a different file.
        static void Collect(int bundleId)
        {
            try
            {
                var all = (System.Collections.IList)fSources.GetValue(ModManager.instance);
                for (; seen < all.Count; seen++)
                {
                    var asset = ((WeakReference)fAsset.GetValue(all[seen])).Target as TextAsset;
                    scripts.Add((asset != null ? asset.name : "?") + ((int)fId.GetValue(all[seen]) == bundleId ? "" : " (other)"));
                }
            }
            catch (Exception e) { scripts.Add("error " + e.GetType().Name); }
        }

        static void FileReady(ModContentInformation contentInfo)
        {
            Collect(contentInfo.bundleId);
            scripts.Sort(string.CompareOrdinal);
            files.Add(Mod(contentInfo.sourceMod) + " | " + Path.GetFileName(contentInfo.bundlePath) + " | " + string.Join(", ", scripts.ToArray()));
            scripts.Clear();
        }

        static string Mod(ModInformation m) { return m == null ? "-" : LoadProfile.Key(m); }
        static string Name(UnityEngine.Object o) { return o != null ? o.name : "-"; }

        // Returns a short checksum of the list, "" when it could not be made.
        public static string Write(string path)
        {
            try
            {
                var mm = ModManager.instance;
                var b = new List<string>();
                Add(b, "files", files);
                Add(b, "weapons", WeaponManager.instance.allWeapons.Select(w => w.name + " | " + Mod(w.sourceMod) + " | " + w.nameHash + " | " + Name(w.prefab)));
                foreach (var kv in mm.vehiclePrefabs) Add(b, "vehicles " + kv.Key, kv.Value.Select(v => Name(v)));
                foreach (var kv in mm.turretPrefabs) Add(b, "turrets " + kv.Key, kv.Value.Select(v => Name(v)));
                Add(b, "skins", mm.actorSkins.Select(s => s.name + " | " + Mod(s.sourceMod)));
                Add(b, "mutators", mm.loadedMutators.Select(m => m.name + " | " + Mod(m.sourceMod)));
                Tags(b);
                string text = string.Join("\n", b.ToArray()) + "\n";
                File.WriteAllText(path, text, new UTF8Encoding(false));
                using (var sha = SHA1.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 12).ToLowerInvariant();
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Perf] content list: " + e); return ""; }
        }

        static void Add(List<string> b, string title, IEnumerable<string> lines)
        {
            var l = lines.ToList();
            b.Add("## " + title + " (" + l.Count + ")");
            b.AddRange(l);
        }

        // Which mod RavenM tied each modded prefab to; the order of Unity's search means nothing, so sorted.
        static void Tags(List<string> b)
        {
            var t = AccessTools.TypeByName("RavenM.PrefabTag");
            if (t == null) return;
            var hash = AccessTools.Field(t, "NameHash"); var mod = AccessTools.Field(t, "Mod");
            var l = new List<string>();
            foreach (var o in Resources.FindObjectsOfTypeAll(t))
            {
                var c = o as Component;
                if (c == null || c.gameObject.scene.IsValid()) continue;   // a copy in the scene, not a prefab
                l.Add(c.name + " | " + mod.GetValue(o) + " | " + hash.GetValue(o));
            }
            l.Sort(string.CompareOrdinal);
            Add(b, "co-op tags", l);
        }
    }
}
