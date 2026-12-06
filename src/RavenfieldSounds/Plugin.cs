// Ravenfield Sounds: replaces weapon and vehicle sounds with audio files from a folder.
//
// How it works
// - Every weapon, vehicle and projectile in Ravenfield plays sounds from AudioClips that are
//   referenced by fields (Weapon.fireClips, Weapon.reloadAudio, Vehicle.engine.throttleAudioSource...)
//   or by AudioSource components on the prefab.
// - "Dump" walks all of those and writes sound-dump.txt (what plays where, clip names).
// - "Replace" loads sounds/**.ogg|.wav and swaps every AudioClip whose name matches the file name.
//   A file in sounds/<ObjectName>/ only applies to that weapon or vehicle (for clip names that
//   several mods share). Clips are swapped on the existing AudioSources, so the game's own audio
//   logic (fire loops, pitch from engine speed, the controller mod's semi-auto fade) keeps working.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace RavenfieldSounds
{
    [BepInPlugin(Guid, "Ravenfield Sounds", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nick.ravenfield.sounds";
        public const string Version = "0.2.1";

        internal static Plugin Instance;
        internal static BepInEx.Logging.ManualLogSource Log;

        ConfigEntry<bool> replaceSounds, autoDump, gunSounds;
        ConfigEntry<float> gunVolume;
        internal readonly Guns guns = new Guns();
        ConfigEntry<KeyboardShortcut> dumpKey, reloadKey;

        string pluginDir, soundsDir;
        // clip name -> replacement (global), and object name -> (clip name -> replacement)
        readonly Dictionary<string, AudioClip> global = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Dictionary<string, AudioClip>> perObject =
            new Dictionary<string, Dictionary<string, AudioClip>>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<AudioClip> ours = new HashSet<AudioClip>();
        bool loaded, dumpedThisSession;
        int swaps;

        void Awake()
        {
            Instance = this;
            Log = Logger;
            pluginDir = Path.GetDirectoryName(Info.Location);
            soundsDir = Path.Combine(pluginDir, "sounds");
            Directory.CreateDirectory(soundsDir);

            replaceSounds = Config.Bind("General", "Enabled", true, "Replace sounds with files from the sounds folder.");
            gunSounds = Config.Bind("General", "RealGunSounds", true,
                "Give guns real recorded gunshots (picked per weapon from its type and stats, loops built at its fire rate). sounds/guns.txt overrides the pick.");
            gunVolume = Config.Bind("General", "GunVolume", 1f, new ConfigDescription("Volume of the real gunshots.", new AcceptableValueRange<float>(0.2f, 2f)));
            autoDump = Config.Bind("General", "AutoDump", true,
                "Write sound-dump.txt (every weapon and vehicle sound in the game) once per session, a few seconds after a match starts.");
            dumpKey = Config.Bind("General", "DumpKey", new KeyboardShortcut(KeyCode.F9), "Write sound-dump.txt now.");
            reloadKey = Config.Bind("General", "ReloadKey", new KeyboardShortcut(KeyCode.F9, KeyCode.LeftShift),
                "Reload the sounds folder (for trying out new files without restarting).");

            new Harmony(Guid).PatchAll(typeof(Hooks));
            SceneManager.sceneLoaded += (s, m) => StartCoroutine(AfterSceneLoad(s));
            StartCoroutine(LoadAll());
            Log.LogInfo($"Ravenfield Sounds {Version}: sounds folder {soundsDir}");
        }

        /// For other mods (the controller mod's semi-auto mode): a single recorded shot for this weapon,
        /// or null when the weapon keeps the game's own sound.
        public static AudioClip GetSingleShot(Weapon weapon)
        {
            if (Instance == null || weapon == null || !Instance.gunSounds.Value) return null;
            return Instance.guns.singleFor.TryGetValue(DisplayName(weapon), out var c) ? c : null;
        }

        void Update()
        {
            if (reloadKey.Value.IsDown()) { StartCoroutine(LoadAll()); return; }
            if (dumpKey.Value.IsDown()) Dump();
        }

        IEnumerator AfterSceneLoad(Scene s)
        {
            yield return new WaitForSeconds(1f);
            ApplyAll();
            // A match is running once actors exist; dump then so mod weapons/vehicles are loaded.
            if (autoDump.Value && !dumpedThisSession && GameTypes.Actor != null &&
                Resources.FindObjectsOfTypeAll(GameTypes.Actor).Length > 0)
            {
                yield return new WaitForSeconds(4f);
                Dump();
            }
        }

        // ---------------- loading ----------------

        static readonly string[] Exts = { ".ogg", ".wav" };

        IEnumerator LoadAll()
        {
            loaded = false;
            // Old clips are kept alive (not destroyed) so anything still pointing at them stays valid;
            // ApplyAll below restores originals for files that were removed.
            ours.Clear(); global.Clear(); perObject.Clear(); guns.Clear();
            guns.Volume = gunVolume.Value;
            guns.LoadOverrides(Path.Combine(soundsDir, "guns.txt"));
            var files = Directory.GetFiles(soundsDir, "*.*", SearchOption.AllDirectories)
                .Where(f => Exts.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
            int ok = 0;
            foreach (var f in files)
            {
                var type = Path.GetExtension(f).ToLowerInvariant() == ".ogg" ? AudioType.OGGVORBIS : AudioType.WAV;
                using (var req = UnityWebRequestMultimedia.GetAudioClip(new Uri(f).AbsoluteUri, type))
                {
                    ((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = false;
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) { Log.LogWarning($"Can't load {f}: {req.error}"); continue; }
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip == null) { Log.LogWarning($"Can't decode {f}"); continue; }
                    string key = Path.GetFileNameWithoutExtension(f);
                    clip.name = key;
                    ours.Add(clip);
                    string rel = f.Substring(soundsDir.Length).TrimStart('/', '\\');
                    string dir = Path.GetDirectoryName(rel);
                    var parts = rel.Split('/', '\\');
                    if (parts.Length == 3 && parts[0] == "bank") { guns.AddBankClip(parts[1], clip); ok++; continue; }
                    // sounds/<anything>/<clip>.ogg is global unless the folder is named @<ObjectName>
                    string folder = string.IsNullOrEmpty(dir) ? "" : Path.GetFileName(dir);
                    if (folder.StartsWith("@"))
                    {
                        string obj = folder.Substring(1);
                        if (!perObject.TryGetValue(obj, out var map)) perObject[obj] = map = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
                        map[key] = clip;
                    }
                    else global[key] = clip;
                    ok++;
                }
            }
            loaded = true;
            Log.LogInfo($"Loaded {ok}/{files.Count} sounds ({global.Count} global, {perObject.Count} object folders, {guns.BankCount} gun banks)");
            ApplyAll();
        }

        // ---------------- applying ----------------

        // Original clips by (object, path) so a reload can restore what a removed file replaced.
        readonly Dictionary<AudioClip, AudioClip> originalOf = new Dictionary<AudioClip, AudioClip>();

        AudioClip Lookup(string objName, AudioClip clip)
        {
            if (clip == null) return null;
            var orig = Orig(clip);
            AudioClip rep = null;
            if (objName != null && perObject.TryGetValue(objName, out var map)) map.TryGetValue(orig.name, out rep);
            if (rep == null) global.TryGetValue(orig.name, out rep);
            if (rep == null || rep == clip) return null;
            originalOf[rep] = orig;
            return rep;
        }

        internal void ApplyAll()
        {
            if (!loaded || !replaceSounds.Value) return;
            swaps = 0;
            foreach (var t in GameTypes.Roots)
                if (t != null)
                    foreach (var o in Resources.FindObjectsOfTypeAll(t)) Apply((Component)o);
            if (swaps > 0) Log.LogInfo($"Swapped {swaps} sound references");
        }

        internal void Apply(Component root)
        {
            if (!loaded || !replaceSounds.Value || root == null) return;
            string obj = ObjectName(root);
            if (gunSounds.Value && root is Weapon w)
                swaps += guns.Apply(w, DisplayName(root), Orig, (gen, o) => originalOf[gen] = o);
            Walk(root, 0, (holder, field, clip, setter) =>
            {
                var rep = Lookup(obj, clip);
                if (rep != null) { setter(rep); swaps++; }
            });
            foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
            {
                var rep = Lookup(obj, src.clip);
                if (rep == null) continue;
                bool playing = src.isPlaying && src.loop;
                src.clip = rep; swaps++;
                if (playing) src.Play();
            }
        }

        static string DisplayName(Component c)
        {
            string obj = ObjectName(c);
            return obj != c.gameObject.name ? obj + " > " + c.gameObject.name : obj;
        }

        static string ObjectName(Component c)
        {
            var t = c.transform;
            while (t.parent != null && GameTypes.IsRoot(t.parent)) t = t.parent;
            return t.gameObject.name.Replace("(Clone)", "").Trim();
        }

        // ---------------- reflection walk ----------------

        delegate void ClipVisitor(object holder, string path, AudioClip clip, Action<AudioClip> set);

        static readonly Dictionary<Type, FieldInfo[]> fieldCache = new Dictionary<Type, FieldInfo[]>();

        static FieldInfo[] Fields(Type t)
        {
            if (fieldCache.TryGetValue(t, out var fs)) return fs;
            var list = new List<FieldInfo>();
            for (var tt = t; tt != null && tt != typeof(MonoBehaviour) && tt != typeof(object); tt = tt.BaseType)
                foreach (var f in tt.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (Interesting(f.FieldType)) list.Add(f);
            return fieldCache[t] = list.ToArray();
        }

        static bool Interesting(Type ft) =>
            ft == typeof(AudioClip) || ft == typeof(AudioClip[]) || ft == typeof(AudioSource) || ft == typeof(AudioSource[]) ||
            (ft.Assembly == GameTypes.Game && ft.IsClass && !typeof(UnityEngine.Object).IsAssignableFrom(ft)) ||
            (GameTypes.SoundBank != null && ft == GameTypes.SoundBank);

        static void Walk(object o, int depth, ClipVisitor v, string prefix = "")
        {
            if (o == null || depth > 3) return;
            foreach (var f in Fields(o.GetType()))
            {
                object val;
                try { val = f.GetValue(o); } catch { continue; }
                if (val == null) continue;
                string path = prefix + f.Name;
                if (val is AudioClip clip) v(o, path, clip, c => f.SetValue(o, c));
                else if (val is AudioClip[] arr) { for (int i = 0; i < arr.Length; i++) { int j = i; v(o, $"{path}[{i}]", arr[i], c => arr[j] = c); } }
                else if (val is AudioSource src) { if (src != null) v(src, path + ".clip", src.clip, c => SetSourceClip(src, c)); }
                else if (val is AudioSource[] srcs) { for (int i = 0; i < srcs.Length; i++) { var s = srcs[i]; if (s != null) v(s, $"{path}[{i}].clip", s.clip, c => SetSourceClip(s, c)); } }
                else if (val is UnityEngine.Object uo) { if (uo != null && depth < 1) Walk(uo, depth + 1, v, path + "."); }   // SoundBank
                else if (!f.FieldType.IsValueType) Walk(val, depth + 1, v, path + ".");                                      // Vehicle.Engine etc.
            }
        }

        static void SetSourceClip(AudioSource s, AudioClip c)
        {
            bool playing = s.isPlaying && s.loop;
            s.clip = c;
            if (playing) s.Play();
        }

        // ---------------- dump ----------------

        internal void Dump()
        {
            dumpedThisSession = true;
            var sb = new StringBuilder();
            sb.AppendLine($"# Ravenfield Sounds {Version} sound dump, {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine("# Drop <clip name>.ogg or .wav in the sounds folder to replace a clip everywhere,");
            sb.AppendLine("# or in sounds/@<Object name>/ to replace it only for that weapon or vehicle.");
            var seen = new HashSet<string>();
            var clipUse = new Dictionary<string, int>();
            foreach (var t in GameTypes.Roots)
            {
                if (t == null) continue;
                var objs = Resources.FindObjectsOfTypeAll(t).Cast<Component>()
                    .Where(c => c != null && !c.gameObject.name.EndsWith("(Clone)"))
                    .OrderBy(c => c.gameObject.name).ToList();
                sb.AppendLine().AppendLine($"######## {t.Name} ({objs.Count})");
                foreach (var c in objs)
                {
                    string obj = ObjectName(c);
                    string id = $"{c.GetType().Name}/{obj}/{c.gameObject.name}";
                    if (!seen.Add(id)) continue;
                    var lines = new List<string>();
                    var seenSrc = new HashSet<AudioSource>();
                    Walk(c, 0, (holder, path, clip, set) =>
                    {
                        if (holder is AudioSource hs) seenSrc.Add(hs);
                        lines.Add($"    {path} = {Describe(clip)}");
                        if (clip != null) { var n = Orig(clip).name; clipUse[n] = clipUse.TryGetValue(n, out var k) ? k + 1 : 1; }
                    });
                    foreach (var src in c.GetComponentsInChildren<AudioSource>(true))
                        if (!seenSrc.Contains(src) && src.clip != null)
                            lines.Add($"    (AudioSource on {RelPath(c.transform, src.transform)}) = {Describe(src.clip)}{(src.loop ? " loop" : "")}");
                    if (lines.Count == 0) continue;
                    string disp = DisplayName(c);
                    string gun = guns.assigned.TryGetValue(disp, out var g) ? "  GUN SOUND: " + g : "";
                    sb.AppendLine($"[{c.GetType().Name}] {disp}{Extra(c)}{gun}");
                    foreach (var l in lines) sb.AppendLine(l);
                }
            }
            sb.AppendLine().AppendLine("######## Clip names used by more than one object (a global replacement hits all of them)");
            foreach (var kv in clipUse.Where(kv => kv.Value > 1).OrderByDescending(kv => kv.Value))
                sb.AppendLine($"    {kv.Key}: {kv.Value}");
            string path0 = Path.Combine(pluginDir, "sound-dump.txt");
            File.WriteAllText(path0, sb.ToString());
            Log.LogInfo($"Wrote {path0}");
        }

        AudioClip Orig(AudioClip c) => originalOf.TryGetValue(c, out var o) ? o : c;

        string Describe(AudioClip c)
        {
            if (c == null) return "(none)";
            var o = Orig(c);
            string s = $"{o.name} ({o.length:0.00}s, {o.channels}ch, {o.frequency}Hz)";
            return o != c ? s + " -> REPLACED by " + c.name : s;
        }

        static string Extra(Component c)
        {
            if (GameTypes.Weapon == null || !GameTypes.Weapon.IsInstanceOfType(c)) return "";
            object mode = AccessTools.Field(GameTypes.Weapon, "audioMode")?.GetValue(c);
            object refl = AccessTools.Field(GameTypes.Weapon, "reflectionSound")?.GetValue(c);
            string fire = "";
            var conf = AccessTools.Field(GameTypes.Weapon, "configuration")?.GetValue(c);
            if (conf != null)
            {
                var ct = conf.GetType();
                object auto = AccessTools.Field(ct, "auto")?.GetValue(conf);
                object cd = AccessTools.Field(ct, "cooldown")?.GetValue(conf);
                object ammo = AccessTools.Field(ct, "ammo")?.GetValue(conf);
                object pps = AccessTools.Field(ct, "projectilesPerShot")?.GetValue(conf);
                float cdf = cd is float f ? f : 0f;
                fire = $", auto={auto}, cooldown={cdf:0.000}s (~{(cdf > 0 ? 60f / cdf : 0):0} rpm), ammo={ammo}, pellets={pps}";
            }
            return $"  [audioMode={mode}, reflection={refl}{fire}]";
        }

        static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (; t != null && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return parts.Count == 0 ? "root" : string.Join("/", parts);
        }
    }

    static class GameTypes
    {
        internal static readonly Assembly Game = typeof(Weapon).Assembly;
        internal static readonly Type Weapon = typeof(global::Weapon);
        internal static readonly Type Vehicle = typeof(global::Vehicle);
        internal static readonly Type Projectile = typeof(global::Projectile);
        internal static readonly Type SoundBank = typeof(global::SoundBank);
        internal static readonly Type Actor = typeof(global::Actor);
        internal static readonly Type[] Roots = { Weapon, Vehicle, Projectile };
        internal static bool IsRoot(Transform t) => Roots.Any(r => t.GetComponent(r) != null);
    }

    static class Hooks
    {
        // Prefabs are swapped on scene load; these catch weapons/vehicles that mods load later.
        [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "Awake")]
        static void WeaponAwake(Weapon __instance) => Plugin.Instance?.Apply(__instance);

        [HarmonyPostfix, HarmonyPatch(typeof(Vehicle), "Awake")]
        static void VehicleAwake(Vehicle __instance) => Plugin.Instance?.Apply(__instance);
    }
}
