// Gun sounds: picks a real recording ("bank") for each weapon from its type and stats, and builds
// the clips the game needs from single recorded shots:
//  - automatic guns in Looped audio mode get a seamless loop at the weapon's exact fire rate,
//  - everything else gets single shots (several variations for OneShot-mode guns).
// Works for vanilla and any mod weapon. sounds/guns.txt overrides the choice per weapon name.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldSounds
{
    class Guns
    {
        readonly Dictionary<string, List<AudioClip>> bank = new Dictionary<string, List<AudioClip>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<AudioClip, float[]> pcm = new Dictionary<AudioClip, float[]>();
        readonly Dictionary<string, AudioClip> made = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, string> overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, string> assigned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal float Volume = 1f;
        internal readonly Dictionary<string, AudioClip> singleFor = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);

        public int BankCount => bank.Count;

        public void Clear() { bank.Clear(); pcm.Clear(); made.Clear(); overrides.Clear(); assigned.Clear(); singleFor.Clear(); }

        public void AddBankClip(string id, AudioClip c)
        {
            if (!bank.TryGetValue(id, out var l)) bank[id] = l = new List<AudioClip>();
            l.Add(c);
        }

        public void LoadOverrides(string file)
        {
            if (!File.Exists(file)) return;
            foreach (var raw in File.ReadAllLines(file))
            {
                var line = raw.Split('#')[0].Trim();
                int eq = line.LastIndexOf('=');
                if (eq <= 0) continue;
                overrides[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
        }

        // ---------------- classification ----------------

        static readonly string[] Suppressed = { "supp", "silen", "sil.", "silent", "asd", "sup." };
        static readonly HashSet<string> HandledTypes = new HashSet<string>
            { "Weapon", "ShellLoadedWeapon", "MountedWeapon", "MountedTurret", "MountedStabilizedTurret" };

        struct Stats { public bool auto; public float cooldown; public int ammo, pellets; public string mode, refl; }

        static Stats Read(Weapon w)
        {
            var s = new Stats { mode = Traverse.Create(w).Field("audioMode").GetValue()?.ToString(),
                                refl = Traverse.Create(w).Field("reflectionSound").GetValue()?.ToString() };
            var conf = Traverse.Create(w).Field("configuration").GetValue();
            if (conf != null)
            {
                var t = Traverse.Create(conf);
                s.auto = t.Field("auto").GetValue<bool>();
                s.cooldown = t.Field("cooldown").GetValue<float>();
                s.ammo = t.Field("ammo").GetValue<int>();
                s.pellets = t.Field("projectilesPerShot").GetValue<int>();
            }
            return s;
        }

        static bool Has(string s, params string[] keys) => keys.Any(k => s.Contains(k));

        static string Pick(string name, params string[] ids) => ids[(int)((uint)name.GetHashCode() % (uint)ids.Length)];

        /// Returns "bankid" or "bankid:semitones", or null to keep the game's sound.
        internal string Classify(Weapon w, string name, string fireClip)
        {
            if (overrides.TryGetValue(name, out var o)) return o == "original" || o == "skip" ? null : o;
            if (!HandledTypes.Contains(w.GetType().Name)) return null;
            var s = Read(w);
            string n = (name + " " + fireClip).ToLowerInvariant();
            if (Has(n, Suppressed)) return null;
            float rpm = s.cooldown > 0 ? 60f / s.cooldown : 0;
            bool mounted = w.GetType().Name.StartsWith("Mounted");

            if (mounted || s.refl == "Launcher" || s.refl == "Tank")
            {
                if (s.refl == "Tank" || Has(n, "tankgun", "tank_fire", "mbt_")) return n.Contains("coax") ? "rifle_762x54" : "tank_cannon";
                if (Has(n, "rocket", "missile", "bomb", "atgm", "smaw", "javelin", "launch", "mortar", "panzer", "dagger", "scalpel",
                        "anti_materiel", "gustav", "hydra", "lancet", "kabar", "ufo", "grenade")) return null;
                if (Has(n, "autocannon", "chaingun", "antiair", "anti_air", "anti air", "mounted weapon")) return "autocannon";
                if (Has(n, "hmg")) return "rifle_3006:-4";
                if (Has(n, "minigun", "gatling")) return "rifle_762x54:-1";
                if (mounted && s.auto) return Pick(n, "rifle_762x54", "rifle_3006");
                if (mounted) return null;
                if (s.refl == "Launcher") return null;
            }
            if (s.refl == "None" || s.refl == "Auto" || s.refl == null) return null;   // mostly suppressed or odd guns
            if (s.pellets > 1 || Has(n, "shotgun", "spas", "blunder", "ithaca", "dragonsbreath", "toz"))
                return Pick(n, "shotgun_nova", "shotgun_m12", "shotgun_cd", "shotgun_mossberg");

            if (s.refl == "Handgun")
            {
                if (s.auto && rpm >= 500) return "smg_9mm:2";
                if (Has(n, "revolver", "iron", "magnum", "357", "condor")) return "revolver_38:-2";
                if (Has(n, "1911", "mk25", "45")) return "pistol_45";
                return Pick(n, "pistol_9mm", "pistol_45", "pistol_380");
            }
            if (s.refl == "RifleSmall")
            {
                if (s.auto && (rpm >= 800 || Has(n, "mac", "smg", "pp", "grease", "uzi", "mp5", "sterling", "m10", "vector", "automatico", "starling")))
                    return Has(n, "pps", "grease", "thompson") ? "smg_762t" : "smg_9mm";
                if (Has(n, "ak", "rk", "74", "sks")) return s.auto ? "rifle_762x39" : "carbine_762x39";
                if (s.auto) return Pick(n, "rifle_556", "rifle_762x39");
                return s.cooldown >= 0.5f ? "rifle_300blk" : Pick(n, "rifle_556", "carbine_762x39");
            }
            // RifleLarge
            if (s.auto) return s.ammo > 40 ? Pick(n, "rifle_762x54", "rifle_3006") + ":-1" : "rifle_3006b";
            if (Has(n, "lever", "winchester", "marlin")) return Pick(n, "lever_3030", "lever_32");
            if (Has(n, "garand")) return "rifle_3006";
            if (s.cooldown >= 0.8f) return Pick(n, "rifle_762x54", "rifle_arisaka", "rifle_3006", "rifle_3006b");
            return Pick(n, "rifle_3006b", "rifle_300blk", "carbine_762x39");
        }

        // ---------------- applying ----------------

        static AudioClip FirstClip(Weapon w, out AudioSource root)
        {
            root = w.GetComponent<AudioSource>();
            var fc = Traverse.Create(w).Field("fireClips").GetValue<AudioClip[]>();
            if (fc != null && fc.Length > 0 && fc[0] != null) return fc[0];
            return root != null ? root.clip : null;
        }

        /// Returns how many references were changed.
        internal int Apply(Weapon w, string objName, Func<AudioClip, AudioClip> orig, Action<AudioClip, AudioClip> remember)
        {
            if (bank.Count == 0) return 0;
            var first = FirstClip(w, out var root);
            if (first == null) return 0;
            if (made.ContainsValue(first)) return 0;   // already done (prefab swapped earlier)
            string choice = Classify(w, objName, orig(first).name);
            if (choice == null) return 0;
            string id = choice; float semis = 0;
            int colon = choice.IndexOf(':');
            if (colon > 0) { id = choice.Substring(0, colon); float.TryParse(choice.Substring(colon + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out semis); }
            if (!bank.TryGetValue(id, out var shots) || shots.Count == 0) { Plugin.Log.LogWarning($"{objName}: no bank '{id}'"); return 0; }

            var s = Read(w);
            float rpm = s.cooldown > 0.001f ? 60f / s.cooldown : 600f;
            int changed = 0;
            var fc = Traverse.Create(w).Field("fireClips").GetValue<AudioClip[]>();
            if (fc != null && fc.Length > 0)
            {
                for (int i = 0; i < fc.Length; i++)
                {
                    var c = Single(id, shots, i, semis);
                    if (fc[i] != null) remember(c, orig(fc[i]));
                    fc[i] = c; changed++;
                }
            }
            if (root != null && root.clip != null)
            {
                bool loop = s.mode == "Looped" && s.auto;
                var c = loop ? Loop(id, shots, rpm, semis) : Single(id, shots, 0, semis);
                remember(c, orig(root.clip));
                root.clip = c; changed++;
            }
            singleFor[objName] = Single(id, shots, 0, semis);
            assigned[objName] = $"{id}{(semis != 0 ? $" ({semis:+0;-0} st)" : "")}{(s.auto && s.mode == "Looped" ? $" loop @ {rpm:0} rpm" : "")}";
            return changed;
        }

        // ---------------- clip building ----------------

        float[] Pcm(AudioClip c)
        {
            if (pcm.TryGetValue(c, out var d)) return d;
            var raw = new float[c.samples * c.channels];
            c.GetData(raw, 0);
            // to stereo
            if (c.channels == 2) d = raw;
            else
            {
                d = new float[c.samples * 2];
                for (int i = 0; i < c.samples; i++) d[2 * i] = d[2 * i + 1] = raw[i * c.channels];
            }
            return pcm[c] = d;
        }

        static float[] Repitch(float[] st, float semis)
        {
            if (Math.Abs(semis) < 0.01f) return st;
            double r = Math.Pow(2, semis / 12.0);
            int n = st.Length / 2, m = (int)(n / r);
            var o = new float[m * 2];
            for (int i = 0; i < m; i++)
            {
                double p = i * r; int a = (int)p; float f = (float)(p - a);
                int b = Math.Min(a + 1, n - 1);
                o[2 * i] = st[2 * a] * (1 - f) + st[2 * b] * f;
                o[2 * i + 1] = st[2 * a + 1] * (1 - f) + st[2 * b + 1] * f;
            }
            return o;
        }

        AudioClip Single(string id, List<AudioClip> shots, int variant, float semis)
        {
            var src = shots[variant % shots.Count];
            string key = $"{id}#{variant % shots.Count}#{semis}";
            if (made.TryGetValue(key, out var c)) return c;
            var d = Repitch(Pcm(src), semis);
            if (Volume != 1f) d = d.Select(x => x * Volume).ToArray();
            c = AudioClip.Create($"rs_{id}_{variant % shots.Count}", d.Length / 2, 2, src.frequency, false);
            c.SetData(d, 0);
            return made[key] = c;
        }

        AudioClip Loop(string id, List<AudioClip> shots, float rpm, float semis)
        {
            int freq = shots[0].frequency;
            string key = $"{id}@{rpm:0.0}#{semis}";
            if (made.TryGetValue(key, out var c)) return c;
            double interval = 60.0 / rpm;
            int n = Math.Max(2, (int)Math.Round(1.2 / interval));
            int total = (int)Math.Round(n * interval * freq);
            var outp = new float[total * 2];
            var rng = new System.Random(id.GetHashCode() ^ (int)rpm);
            var srcs = shots.Select(x => Repitch(Pcm(x), semis)).ToList();
            for (int i = 0; i < n; i++)
            {
                var s = srcs[i % srcs.Count];
                float gain = (float)Math.Pow(10, (rng.NextDouble() * 2.4 - 1.2) / 20);
                int jitter = i == 0 ? 0 : (int)((rng.NextDouble() * 3 - 1.5) / 1000 * freq);
                int pos = ((int)Math.Round(i * interval * freq) + jitter + total) % total;
                int len = s.Length / 2;
                for (int k = 0; k < len; k++)
                {
                    int p = (pos + k) % total;
                    outp[2 * p] += s[2 * k] * gain;
                    outp[2 * p + 1] += s[2 * k + 1] * gain;
                }
            }
            // overlapping tails add up at high rpm: soft-limit back under full scale
            float peak = 0;
            foreach (var x in outp) peak = Math.Max(peak, Math.Abs(x));
            if (peak > 0.95f)
            {
                float a = 1.5f / peak, k = 0.95f / (float)Math.Tanh(1.5);
                for (int i = 0; i < outp.Length; i++) outp[i] = (float)Math.Tanh(outp[i] * a) * k;
            }
            if (Volume != 1f) for (int i = 0; i < outp.Length; i++) outp[i] *= Volume;
            c = AudioClip.Create($"rs_{id}_loop_{rpm:0}", total, 2, freq, false);
            c.SetData(outp, 0);
            return made[key] = c;
        }
    }
}
