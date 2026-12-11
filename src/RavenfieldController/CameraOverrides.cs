// Per-vehicle camera overrides (CAM-5): load / save BepInEx/config/RavenfieldReloaded.vehicle-cameras.json, keyed by
// VehicleFrame.KeyOf (mod + prefab). Rules and file format: CameraOverrideModel. Local only.
using System.Collections.Generic;
using System.IO;

namespace RavenfieldController
{
    internal static class CameraOverrides
    {
        static Dictionary<string, CamOverride> all;
        static bool dirty;
        static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, "RavenfieldReloaded.vehicle-cameras.json");

        static Dictionary<string, CamOverride> All
        {
            get
            {
                if (all != null) return all;
                try { all = File.Exists(FilePath) ? CamOverrideModel.Parse(File.ReadAllText(FilePath)) : new Dictionary<string, CamOverride>(); }
                catch (System.Exception e) { Plugin.Log.LogWarning("[Camera] reading vehicle overrides failed: " + e.Message); all = new Dictionary<string, CamOverride>(); }
                return all;
            }
        }

        public static IEnumerable<KeyValuePair<string, CamOverride>> Entries { get { foreach (var kv in All) if (kv.Value.Any) yield return kv; } }
        public static int Count { get { int n = 0; foreach (var kv in All) if (kv.Value.Any) n++; return n; } }

        public static CamOverride For(Vehicle v)
        {
            if (v == null) return null;
            CamOverride o;
            return All.TryGetValue(VehicleFrame.KeyOf(v), out o) && o.Any ? o : null;
        }

        public static CamOverride Edit(Vehicle v)
        {
            string k = VehicleFrame.KeyOf(v);
            CamOverride o;
            if (!All.TryGetValue(k, out o)) { o = new CamOverride(); All[k] = o; }
            dirty = true;
            return o;
        }

        public static void Clear(string key) { if (All.Remove(key)) { dirty = true; Save(); } }
        public static void ClearAll() { if (All.Count > 0) { All.Clear(); dirty = true; Save(); } }
        public static void Touch() => dirty = true;

        public static void Save()
        {
            if (!dirty) return;
            dirty = false;
            try { File.WriteAllText(FilePath, CamOverrideModel.Write(All)); Plugin.Log.LogInfo("[Camera] saved " + Count + " vehicle camera override(s)"); }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Camera] saving vehicle overrides failed: " + e.Message); }
        }
    }
}
