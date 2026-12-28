// Loads the user's own artwork from BepInEx/Reloaded/Images (see CustomArt). Reloads a file when it changes.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RavenfieldController
{
    internal static class CustomImages
    {
        class Entry { public string Path; public DateTime Stamp; public Texture2D Tex; public Sprite Sprite; }
        static readonly Dictionary<ArtSlot, Entry> cache = new Dictionary<ArtSlot, Entry>();

        public static string Folder => Path.Combine(Reloaded.Folder, "Images");

        public static void EnsureFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string readme = Path.Combine(Folder, "README.txt");
                // Rewritten when it predates a listed name (0.85.20.82: pictures change every start).
                if (!File.Exists(readme) || !File.ReadAllText(readme).Contains("every start")) File.WriteAllText(readme, CustomArt.Readme);
                Directory.CreateDirectory(Path.Combine(Folder, "Splash"));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not create " + Folder + ": " + e.Message); }
        }

        // The built-in splash and loading pictures (assets/splash, assets/art/loading-*): another one every start.
        public static Texture2D NextBuiltIn(string prefix) { string name; return NextBuiltIn(prefix, out name); }

        public static List<string> BuiltIn(string prefix)
        {
            var names = new List<string>();
            foreach (var n in typeof(CustomImages).Assembly.GetManifestResourceNames()) if (n.StartsWith(prefix, StringComparison.Ordinal)) names.Add(n);
            return names;
        }

        // Read again every time, for a caller that destroys it afterwards (Glyphs.Resource keeps what it reads).
        public static Texture2D Fresh(string resource)
        {
            using (var s = typeof(CustomImages).Assembly.GetManifestResourceStream(resource))
            {
                if (s == null) return null;
                var ms = new MemoryStream();
                s.CopyTo(ms);
                return Glyphs.FromBytes(ms.ToArray());
            }
        }

        public static Texture2D NextBuiltIn(string prefix, out string pick)
        {
            string file = Path.Combine(Reloaded.Folder, "last-" + prefix.TrimEnd('.', '-').Replace('.', '-') + ".txt"), last = "";
            try { if (File.Exists(file)) last = File.ReadAllText(file).Trim(); } catch { }
            var names = BuiltIn(prefix);
            pick = CustomArt.PickNext(names, last, new System.Random().Next());
            if (pick == null) return null;
            try { Directory.CreateDirectory(Reloaded.Folder); File.WriteAllText(file, pick); } catch (Exception e) { Plugin.Log.LogWarning("[Images] " + file + ": " + e.Message); }
            Plugin.Log.LogInfo("[Images] " + pick + " (1 of " + names.Count + ")");
            return Glyphs.Resource(pick);
        }

        public static Texture2D Texture(ArtSlot s)
        {
            var e = Get(s);
            return e != null ? e.Tex : null;
        }

        // Built-in card art (Nick 10 Dec: his laptop art became the default, embedded as art.<name>.jpg).
        // A file in Images/ still wins; null for slots without built-in art.
        static readonly Dictionary<ArtSlot, Sprite> builtIn = new Dictionary<ArtSlot, Sprite>();
        public static Sprite BuiltInSprite(ArtSlot s)
        {
            Sprite sp;
            if (builtIn.TryGetValue(s, out sp) && sp != null) return sp;
            string res = s == ArtSlot.InstantAction ? "art.instant-action.jpg" : s == ArtSlot.ServiceRecord ? "art.service-record.jpg" : null;
            if (res == null) return null;
            var t = Glyphs.Resource(res);
            if (t == null) return null;
            sp = UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
            builtIn[s] = sp;
            return sp;
        }

        public static Sprite Sprite(ArtSlot s)
        {
            var e = Get(s);
            if (e == null) return null;
            if (e.Sprite == null) e.Sprite = UnityEngine.Sprite.Create(e.Tex, new Rect(0, 0, e.Tex.width, e.Tex.height), new Vector2(0.5f, 0.5f));
            return e.Sprite;
        }

        static Entry Get(ArtSlot s)
        {
            string path = null;
            foreach (var p in CustomArt.Candidates(Reloaded.Folder, s))
                if (File.Exists(p) && new FileInfo(p).Length >= CustomArt.SmallestPicture) { path = p; break; }
            Entry old;
            cache.TryGetValue(s, out old);
            if (path == null) { Drop(s, old); return null; }
            DateTime stamp;
            try { stamp = File.GetLastWriteTimeUtc(path); } catch { return old; }
            if (old != null && old.Path == path && old.Stamp == stamp) return old;
            Drop(s, old);
            Texture2D t = null;
            try { t = Glyphs.FromBytes(File.ReadAllBytes(path)); } catch (Exception ex) { Plugin.Log.LogWarning("[Images] " + path + ": " + ex.Message); }
            if (t == null) { Plugin.Log.LogWarning("[Images] could not read " + path + " (PNG or JPG only)"); return null; }
            var e = new Entry { Path = path, Stamp = stamp, Tex = t };
            cache[s] = e;
            Plugin.Log.LogInfo("[Images] " + CustomArt.BaseName(s) + " <- " + path + " (" + t.width + "x" + t.height + ")");
            return e;
        }

        static void Drop(ArtSlot s, Entry e)
        {
            if (e == null) return;
            cache.Remove(s);
            // Cards still showing the old sprite keep their reference until rebuilt, so only the cache is cleared.
        }
    }
}
