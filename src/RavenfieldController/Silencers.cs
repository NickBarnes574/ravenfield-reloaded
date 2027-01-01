// Silencers (Nick, 26 Dec): most rifles, submachine guns and pistols can take one. One switch for you and your whole squad
// (Nick, 26 Dec, after trying it per gun); whoever joins, respawns or changes guns follows it. Single player.
//
// The game has silenced guns of its own (PATRIOT TAC, S-IND7 suppressed, Quicksilver, M10) but no way to silence another.
// What makes them silent is one flag of the weapon, configuration.loud. A loud shot gives the shooter away to every enemy
// within 50 m; the AI, the mission alert and this mod's own systems all read that. So a silencer turns that flag off and
// follows the game's own rules from there: a bullet that passes close by still warns people, and so does a man who falls
// slowly. Everything is changed on the soldiers' own guns, never on the shared prefab.
//
// Sound: the game's own suppressed shots, borrowed from those guns. Look: a tube on the end of the barrel (SilencerModel).
// Which guns, the price in damage and the shape: SilencerModel.cs, tested. Logs: "[Silencer]".
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using M = RavenfieldController.SilencerModel;

namespace RavenfieldController
{
    internal static class Silencers
    {
        // The game's two suppressed sounds worth borrowing (the M10's is as loud as an ordinary gun).
        const string RifleSound = "Quicksilver", PistolSound = "S-IND7 Suppressed";

        class Part
        {
            public Weapon W; public Weapon.AudioMode Mode; public AudioClip[] Clips; public Weapon.ReflectionSound Echo; public object Flash;
            public SoundBank Bank; public float Volume, Min, Max;
        }
        class Fitted { public Actor Owner; public readonly List<Part> Parts = new List<Part>(); public readonly List<Renderer> Tubes = new List<Renderer>(); public Renderer[] Imposter; }

        // The tube for one gun, in the space of the transform it hangs on. Path = child numbers from the gun's root.
        class Shape { public Mesh Mesh; public int[] Path; }
        class Voice { public AudioClip[] Clips; public float Volume, Min, Max; }

        static ConfigEntry<KeyCode> key;
        static ConfigEntry<bool> squad;
        static readonly Dictionary<Weapon, Fitted> fitted = new Dictionary<Weapon, Fitted>();       // by the gun's root weapon
        static readonly HashSet<Weapon> parts = new HashSet<Weapon>();                              // every silenced part, for the damage
        static readonly Dictionary<GameObject, Shape> first = new Dictionary<GameObject, Shape>(), third = new Dictionary<GameObject, Shape>();
        static readonly Dictionary<string, Voice> voices = new Dictionary<string, Voice>();
        static Material material;
        static bool swapping, failed;
        static float nextLook;

        static readonly FieldInfo muzzleFlash = AccessTools.Field(typeof(Weapon), "muzzleFlash");
        static readonly FieldInfo weaponVolume = AccessTools.Field(typeof(Weapon), "weaponVolume");
        static readonly FieldInfo renderers = AccessTools.Field(typeof(Weapon), "renderers");
        static readonly FieldInfo nonScope = AccessTools.Field(typeof(Weapon), "nonScopeRenderers");

        public static void Bind(ConfigFile c)
        {
            key = c.Bind("Keyboard", "SilencerKey", KeyCode.U, "Keyboard: silencers on or off for you and your whole squad (single player). On a controller it is on the squad wheel.");
            squad = c.Bind("Game", "SquadSilencers", false, "Silencers are on for you and your squad. The game remembers the switch between matches.");
        }

        public static KeyCode Key { get { return key != null ? key.Value : KeyCode.None; } }
        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }
        public static bool On { get { return !failed && !Coop; } }

        // ================================================================ what other systems ask
        // A gun whose shots don't give the shooter away: the game's own silenced guns, or one with a silencer on.
        public static bool IsSilenced(Weapon w) { return w != null && w.configuration != null && !w.configuration.loud && IsGun(w); }

        // The gun could take one, or is silent already. Works on prefabs too.
        public static bool CanBeSilent(Weapon w) { return w != null && Fit(w) != SilencerFit.No; }
        public static SilencerFit Fit(Weapon w) { return w != null ? M.Fit(Facts(w)) : SilencerFit.No; }

        public static bool IsGun(Weapon w) { var f = Facts(w); return f.HandGun && f.Bullet; }

        // Under the switch: a silencer on every gun of his that takes one. True = he has a silenced gun. Cheap to repeat.
        public static bool TryFit(Actor a)
        {
            if (a == null || a.weapons == null) return false;
            bool any = false;
            foreach (var w in a.weapons)
            {
                if (w == null) continue;
                if ((SquadOn || Built(w)) && !fitted.ContainsKey(w) && Fit(w) == SilencerFit.Yes) Set(w, a, true);
                any |= IsSilenced(w);
            }
            return any;
        }

        // ================================================================ the switch
        // A silencer you built onto your gun is on by itself, until the switch takes it off with the squad's (Nick, 30 Dec:
        // "the squad's silencers got removed, but mine stayed on"). It comes back with the switch, a new build or the next match.
        static bool bare;
        static bool Built(Weapon w) { return GunKit.OwnSilencer(w) && (!bare || GunKit.SilencerStays(w)); }
        public static void NewBuild() { bare = false; }
        // What the switch shows: one of you has one on.
        public static bool AnyOn { get { var me = LocalPlayer.actor; return SquadOn || On && me != null && me.weapons != null && me.weapons.Any(w => w != null && Built(w) && !GunKit.SilencerStays(w)); } }      // one that is part of the gun isn't the switch's: it would never read "off"

        public static bool SquadOn { get { return On && squad != null && squad.Value; } }

        // The squad's guns change at once, the one in your hands after a moment.
        public static void SetSquad(bool on)
        {
            if (!On || on == squad.Value && bare == !on) return;
            squad.Value = on; bare = !on;
            if (!on) SquadTactics.SilencedOnly = false;        // that order without silencers would stop the squad shooting
            foreach (var a in Mates()) Follow(a);
            var me = LocalPlayer.actor;
            if (me != null && !me.dead && !swapping) Plugin.Instance.StartCoroutine(Swap(me));
            if (!on) foreach (var w in fitted.Keys.Where(w => w != null && fitted[w].Owner != me).ToList()) Set(w, fitted[w].Owner, false);   // soldiers who have left the squad since
            Plugin.Log.LogInfo("[Silencer] squad " + (on ? "on" : "off") + ": you and " + Mates().Count + " squadmate(s)");
        }

        public static void Toggle()
        {
            if (!On) return;
            SetSquad(!AnyOn); ControlHints.Used(Hint.Silencers);
            bool alone = Mates().Count == 0;
            Toast.Show(M.Told(squad.Value, alone, alone ? 0 : Mates().Count(a => !a.weapons.Any(IsSilenced))), 2.5f);
        }

        static List<Actor> Mates()
        {
            var l = new List<Actor>();
            var s = LocalPlayer.controller != null ? LocalPlayer.squad : null;
            if (s != null && s.aiMembers != null) foreach (var ai in s.aiMembers) if (ai != null && ai.actor != null && !ai.actor.dead) l.Add(ai.actor);
            return l;
        }

        // His guns as the switch says.
        static void Follow(Actor a)
        {
            if (SquadOn) TryFit(a);
            else foreach (var w in a.weapons) if (w != null && fitted.ContainsKey(w) && !Built(w)) Set(w, a, false);
        }

        // You can't shoot while your hands are at the barrel.
        static IEnumerator Swap(Actor me)
        {
            var w = me.IsSeated() ? null : Root(me.activeWeapon);
            if (w != null && w.unholstered && fitted.ContainsKey(w) != (SquadOn || Built(w)) && Fit(w) == (fitted.ContainsKey(w) ? SilencerFit.Quiet : SilencerFit.Yes))
            {
                swapping = true;
                w.LockWeapon();
                if (w.changeFireModeAudio != null) w.changeFireModeAudio.Play();
                yield return new WaitForSeconds(M.SwapSeconds);
                swapping = false;
                if (w != null) w.UnlockWeapon();
            }
            if (me != null && !me.dead) Follow(me);            // as the switch stands now
        }

        static Weapon Root(Weapon w) { while (w != null && w.parentWeapon != null) w = w.parentWeapon; return w; }
        static string NameOf(Weapon w) { return !string.IsNullOrEmpty(w.displayName) ? w.displayName : w.weaponEntry != null ? w.weaponEntry.name : "This gun"; }

        // ================================================================ every frame (Plugin.Update)
        public static void Tick()
        {
            if (!On || !GameManager.instance || !GameManager.instance.ingame) { swapping = bare = false; return; }
            var me = LocalPlayer.actor;
            if (Input.GetKeyDown(key.Value) && !MenuNav.MenuMode && Application.isFocused && !So05Drones.Piloting && me != null && !me.dead) Toggle();
            if (Time.time < nextLook && nextLook - Time.time < 1f) return;
            nextLook = Time.time + 0.5f;
            Prune();
            if (!SquadOn) { if (!bare) { foreach (var a in Mates()) TryFit(a); if (me != null && !me.dead && !swapping) TryFit(me); } return; }      // yours, back after a new build
            // New guns: recruits, specialists, a soldier you traded places with, a weapon picked up.
            foreach (var a in Mates()) TryFit(a);
            if (me != null && !me.dead && !swapping) TryFit(me);
        }

        static void Prune()
        {
            if (fitted.Keys.All(w => w != null)) return;
            foreach (var w in fitted.Keys.Where(w => w == null).ToList()) fitted.Remove(w);
            parts.RemoveWhere(w => w == null);
        }

        // ================================================================ on and off
        static GunFacts Facts(Weapon w)
        {
            var c = w.configuration; var e = Root(w).weaponEntry;
            var p = c != null && c.projectilePrefab != null ? c.projectilePrefab.GetComponent<Projectile>() : null;
            return new GunFacts
            {
                Name = e != null ? e.name : w.displayName, Loud = c == null || c.loud,
                Bullet = p != null && p.GetType() == typeof(Projectile),
                AntiTank = p != null && p.armorDamage >= Vehicle.ArmorRating.AntiTank || e != null && e.type == WeaponManager.WeaponEntry.LoadoutType.AntiArmor,
                HandGun = !w.IsMeleeWeapon() && !w.IsMountedWeapon() && !(w is ThrowableWeapon) && (e == null || e.slot == WeaponManager.WeaponSlot.Primary || e.slot == WeaponManager.WeaponSlot.Secondary),
                Pellets = c != null ? c.projectilesPerShot : 1, Made = GunKit.Dressed(w), Muzzles = c != null && c.muzzles != null ? c.muzzles.Length : 0,
            };
        }

        static void Set(Weapon w, Actor a, bool on)
        {
            if (on == fitted.ContainsKey(w)) return;
            try
            {
                if (on) Put(w, a); else Remove(w, a);
            }
            catch (Exception e)
            {
                failed = true;             // guns that have one keep it, no more are handed out
                Plugin.Log.LogWarning("[Silencer] off until the game restarts: " + NameOf(w) + ": " + e);
            }
        }

        static void Put(Weapon w, Actor a)
        {
            var f = new Fitted { Owner = a };
            var all = w.GetComponentsInChildren<Weapon>(true);
            var source = w.weaponEntry != null && w.weaponEntry.prefab != null ? w.weaponEntry.prefab.GetComponentsInChildren<Weapon>(true) : new Weapon[0];
            bool pistol = Pistol(w), workshop = w.weaponEntry != null && w.weaponEntry.sourceMod != null && !w.weaponEntry.sourceMod.isOfficialContent;
            for (int i = 0; i < all.Length; i++)
            {
                var x = all[i];
                if (Fit(x) != SilencerFit.Yes) continue;       // e.g. the grenade launcher under the barrel
                var audio = x.GetComponent<AudioSource>();
                // A gun that hasn't been drawn yet reads its volume from its AudioSource later, so both are set, from the prefab's.
                var from = source.Length == all.Length ? source[i].GetComponent<AudioSource>() : audio;
                var p = new Part { W = x, Mode = x.audioMode, Clips = x.fireClips, Echo = x.reflectionSound, Flash = muzzleFlash.GetValue(x), Bank = x.playerFireSound,
                    Volume = from != null ? from.volume : 1f, Min = audio != null ? audio.minDistance : 1f, Max = audio != null ? audio.maxDistance : 100f };
                f.Parts.Add(p);
                fitted[w] = f; parts.Add(x);
                x.configuration.loud = false;
                x.reflectionSound = Weapon.ReflectionSound.None;
                muzzleFlash.SetValue(x, Activator.CreateInstance(muzzleFlash.FieldType));    // no flash
                if (audio == null) continue;
                audio.Stop();
                var v = VoiceFor(pistol);
                if (v != null)
                {
                    x.audioMode = Weapon.AudioMode.OneShot; x.fireClips = v.Clips;
                    if (workshop) x.playerFireSound = null;    // the game's own guns only have the clatter of the bolt here, others the whole shot
                    Loudness(x, audio, v.Volume, v.Min, v.Max);
                }
                else Loudness(x, audio, p.Volume * 0.3f, p.Min, Mathf.Min(p.Max, 100f));    // those guns are missing: the same shot, faint
            }
            if (f.Parts.Count == 0) return;
            string look = "no tube";
            try { look = Dress(w, a, f, pistol); }
            catch (Exception e) { Plugin.Log.LogWarning("[Silencer] no tube on " + NameOf(w) + ": " + e); }
            Plugin.Log.LogInfo("[Silencer] on: " + a.name + ", " + NameOf(w) + " (" + look + ")");
        }

        static void Remove(Weapon w, Actor a)
        {
            var f = fitted[w];
            fitted.Remove(w);
            foreach (var p in f.Parts)
            {
                parts.Remove(p.W);
                if (p.W == null) continue;
                p.W.configuration.loud = true;
                p.W.audioMode = p.Mode; p.W.fireClips = p.Clips; p.W.reflectionSound = p.Echo; p.W.playerFireSound = p.Bank;
                muzzleFlash.SetValue(p.W, p.Flash);
                var audio = p.W.GetComponent<AudioSource>();
                if (audio != null) { audio.Stop(); Loudness(p.W, audio, p.Volume, p.Min, p.Max); }
            }
            foreach (var field in new[] { renderers, nonScope })
            {
                var l = field.GetValue(w) as List<Renderer>;
                if (l != null) l.RemoveAll(r => f.Tubes.Contains(r));
            }
            if (f.Imposter != null && a.weaponImposterRenderers != null && a.weaponImposterRenderers.ContainsKey(w)) a.weaponImposterRenderers[w] = f.Imposter;
            foreach (var r in f.Tubes) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            GunKit.Quiet(w, false);
            Plugin.Log.LogInfo("[Silencer] off: " + a.name + ", " + NameOf(w));
        }

        static bool Pistol(Weapon w) { return w.weaponEntry != null && w.weaponEntry.slot == WeaponManager.WeaponSlot.Secondary; }

        static void Loudness(Weapon w, AudioSource audio, float volume, float min, float max)
        {
            audio.volume = volume; weaponVolume.SetValue(w, volume);
            audio.minDistance = min; audio.maxDistance = max;
        }

        static Voice VoiceFor(bool pistol)
        {
            string name = pistol ? PistolSound : RifleSound;
            Voice v;
            if (voices.TryGetValue(name, out v) && v != null && v.Clips.All(c => c != null)) return v;
            v = null;
            var e = WeaponManager.instance.allWeapons.FirstOrDefault(x => x != null && x.prefab != null && (x.prefab.name == name || x.name == name));
            var w = e != null ? e.prefab.GetComponent<Weapon>() : null;
            var audio = w != null ? w.GetComponent<AudioSource>() : null;
            if (audio != null)
            {
                var clips = w.fireClips != null ? w.fireClips.Where(c => c != null).ToArray() : new AudioClip[0];
                if (clips.Length == 0 && audio.clip != null) clips = new[] { audio.clip };
                if (clips.Length > 0) v = new Voice { Clips = clips, Volume = audio.volume, Min = audio.minDistance, Max = audio.maxDistance };
            }
            if (v == null) Plugin.Log.LogWarning("[Silencer] the game's \"" + name + "\" sound is missing, silenced guns play their own shot faintly");
            voices[name] = v;
            return v;
        }

        // ================================================================ the tube on the barrel
        static string Dress(Weapon w, Actor a, Fitted f, bool pistol)
        {
            if (GunKit.Dressed(w)) { GunKit.Quiet(w, true); return "our own gun"; }
            var prefab = w.weaponEntry != null ? w.weaponEntry.prefab : null;
            if (prefab == null) return "no prefab";
            if (M.DrawnWithOne(w.weaponEntry.name)) return "has one already";
            var layer = w.thirdPersonTransform != null ? w.thirdPersonTransform.gameObject.layer : w.gameObject.layer;
            var known = renderers.GetValue(w) as List<Renderer>;
            if (a.aiControlled)
            {
                var s = Third(prefab, pistol);
                if (s == null || w.thirdPersonTransform == null) return "no barrel found";
                var r = Hang(s, w.thirdPersonTransform, layer, f);
                Join(known, r);
                return "on the barrel";
            }
            var own = First(prefab, pistol);
            if (own != null)
            {
                var at = Follow(w.transform, own.Path);
                if (at != null)
                {
                    var r = Hang(own, at, w.gameObject.layer, f);
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;     // as FindRenderers does with the gun's own
                    Join(known, r);
                    var bare = nonScope.GetValue(w) as List<Renderer>;
                    if (bare != null) bare.Add(r);
                }
            }
            // Your third-person copy: a second gun in your soldier's hands, seen as a shadow and by the outside camera.
            Renderer[] copy;
            if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy) && w.thirdPersonTransform != null)
            {
                var alive = copy.FirstOrDefault(r => r != null);
                var hand = a.controller.TpWeaponParent();
                var root = alive != null ? alive.transform : null;
                while (root != null && root.parent != hand) root = root.parent;
                Transform model = null;
                if (root != null) foreach (Transform t in root) if (t.name == w.thirdPersonTransform.name) model = t;
                var s = model != null ? Third(prefab, pistol) : null;
                if (s != null)
                {
                    var r = Hang(s, model, model.gameObject.layer, f);
                    r.shadowCastingMode = alive.shadowCastingMode; r.enabled = alive.enabled;
                    f.Imposter = copy;
                    a.weaponImposterRenderers[w] = copy.Concat(new[] { r }).ToArray();
                }
            }
            return own != null ? "on the barrel" : "no barrel found";
        }

        static void Join(List<Renderer> known, Renderer r)
        {
            if (known == null) return;
            var like = known.FirstOrDefault(x => x is MeshRenderer || x is SkinnedMeshRenderer);
            if (like != null) r.enabled = like.enabled;        // the gun may be hidden right now
            known.Add(r);
        }

        static Renderer Hang(Shape s, Transform on, int layer, Fitted f)
        {
            var go = new GameObject("Reloaded silencer") { layer = layer };
            go.transform.SetParent(on, false);
            go.AddComponent<MeshFilter>().sharedMesh = s.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat();
            f.Tubes.Add(r);
            return r;
        }

        static Material Mat()
        {
            if (material != null) return material;
            // The built-in primitive's material: the same lit shader the game's props use, without asset loading (as DroneMeshes).
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            material = new Material(tmp.GetComponent<Renderer>().sharedMaterial) { name = "Reloaded silencer", color = Theme.Hex(0x1A1A1C) };   // gunmetal, part of the world and not of the UI
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.3f);
            UnityEngine.Object.Destroy(tmp);
            return material;
        }

        static Transform Follow(Transform t, int[] path)
        {
            foreach (int i in path) { if (i >= t.childCount) return null; t = t.GetChild(i); }
            return t;
        }

        static Shape First(GameObject prefab, bool pistol)
        {
            Shape s;
            if (first.TryGetValue(prefab, out s)) return s;
            first[prefab] = null;                              // one that can't be measured isn't tried again
            var w = prefab.GetComponent<Weapon>();
            // In your hands the gun's root has size 1, whatever the prefab says.
            return first[prefab] = Measure(w, prefab.transform, prefab.transform.worldToLocalMatrix, w.configuration.muzzles, false, pistol);
        }
        static Shape Third(GameObject prefab, bool pistol)
        {
            Shape s;
            if (third.TryGetValue(prefab, out s)) return s;
            third[prefab] = null;
            var w = prefab.GetComponent<Weapon>();
            var t = w.thirdPersonTransform;
            if (t == null) return null;
            var c = w.configuration;
            // As Actor.SpawnWeapon puts it in a soldier's hands.
            var held = Matrix4x4.TRS(w.thirdPersonOffset, Quaternion.Euler(w.thirdPersonRotation), Vector3.one * w.thirdPersonScale) * t.worldToLocalMatrix;
            return third[prefab] = Measure(w, t, held, c.optionalThirdPersonMuzzles != null && c.optionalThirdPersonMuzzles.Length > 0 ? c.optionalThirdPersonMuzzles : c.muzzles, true, pistol);
        }

        // Finds the end of the barrel on the prefab, which no animation has moved, and builds the tube there. metres = prefab
        // world space to a space with the gun's size in the game. third: the tube hangs on root itself, else on the part it sits on.
        static Shape Measure(Weapon w, Transform root, Matrix4x4 metres, Transform[] muzzles, bool thirdPerson, bool pistol)
        {
            var muzzle = muzzles != null && muzzles.Length > 0 ? muzzles[0] : null;
            if (muzzle == null) return null;
            var forward = metres.MultiplyVector(muzzle.forward).normalized;
            var barrel = Matrix4x4.TRS(metres.MultiplyPoint3x4(muzzle.position), Quaternion.LookRotation(forward, metres.MultiplyVector(muzzle.up)), Vector3.one);
            var toBarrel = barrel.inverse * metres;

            var points = new List<V3>(); var owner = new List<Transform>();
            var box = new BarrelTip { From = -1 }; Transform boxed = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || !Shown(r.transform, root) || r == w.arms || Aside(w, r.transform, thirdPerson)) continue;
                var skin = r as SkinnedMeshRenderer;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = skin != null ? skin.sharedMesh : filter != null ? filter.sharedMesh : null;
                if (mesh == null) continue;
                if (!mesh.isReadable)
                {
                    V3 tip;
                    if (Front(mesh.bounds, toBarrel * r.transform.localToWorldMatrix, out tip) && (boxed == null || tip.Z > box.At.Z)) { box.At = tip; boxed = r.transform; }
                    continue;
                }
                var verts = mesh.vertices;
                var bones = skin != null ? skin.bones : null;
                var weights = bones != null && bones.Length > 0 ? mesh.boneWeights : null;
                if (weights != null && weights.Length == verts.Length)
                {
                    var bind = mesh.bindposes;
                    var pose = new Matrix4x4[bones.Length];
                    for (int i = 0; i < pose.Length; i++) pose[i] = bones[i] != null && i < bind.Length ? toBarrel * bones[i].localToWorldMatrix * bind[i] : toBarrel * r.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        int b = weights[i].boneIndex0;
                        if (b >= pose.Length) continue;
                        points.Add(Of(pose[b].MultiplyPoint3x4(verts[i]))); owner.Add(bones[b] != null ? bones[b] : r.transform);
                    }
                }
                else
                {
                    var m = toBarrel * r.transform.localToWorldMatrix;
                    foreach (var p in verts) { points.Add(Of(m.MultiplyPoint3x4(p))); owner.Add(r.transform); }
                }
            }
            var found = M.FindTip(points);
            var on = found.From >= 0 ? owner[found.From] : null;
            if (boxed != null && (on == null || box.At.Z > found.At.Z + 0.02f)) { found = new BarrelTip { At = box.At, Radius = 0.011f }; on = boxed; }
            if (on == null) return null;
            if (thirdPerson || !on.IsChildOf(root)) on = root;

            var vs = new List<V3>(); var ts = new List<int>();
            M.Build(found, pistol, vs, ts);
            var back = on.worldToLocalMatrix * metres.inverse * barrel;
            if (back.determinant < 0f) ts.Reverse();           // a mirrored part would show the tube's inside
            var made = new Mesh { name = "Reloaded silencer" };
            made.SetVertices(vs.Select(p => back.MultiplyPoint3x4(new Vector3(p.X, p.Y, p.Z))).ToList());
            made.SetTriangles(ts, 0);
            made.RecalculateNormals(); made.RecalculateBounds();

            var path = new List<int>();
            for (var t = on; t != root; t = t.parent) path.Insert(0, t.GetSiblingIndex());
            Plugin.Log.LogInfo("[Silencer] " + w.gameObject.name + (thirdPerson ? " (in others' hands)" : "") + ": barrel ends " + (found.At.Z * 100f).ToString("0") + " cm from the muzzle point, on " + on.name + (boxed == on ? " (by its box)" : ""));
            return new Shape { Mesh = made, Path = path.ToArray() };
        }
        static V3 Of(Vector3 v) { return new V3(v.x, v.y, v.z); }

        static bool Shown(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        // Not the gun itself: the scope picture, laser beams and flashes, and what soldiers' guns leave out.
        static bool Aside(Weapon w, Transform t, bool thirdPerson)
        {
            var scope = w.configuration.scopeAimObject;
            if (scope != null && t.IsChildOf(scope.transform)) return true;
            if (thirdPerson && w.cullInThirdPerson != null && w.cullInThirdPerson.Any(g => g != null && t.IsChildOf(g.transform))) return true;
            string n = t.name.ToLowerInvariant();
            return n.Contains("laser") || n.Contains("beam") || n.Contains("flash") || n.Contains("scope") || n.Contains("smoke");
        }

        static bool Front(Bounds b, Matrix4x4 m, out V3 tip)
        {
            var lo = Vector3.one * 1e9f; var hi = -lo;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            return M.BoxTip(Of(lo), Of(hi), out tip);
        }

        // ================================================================ game hooks
        public static class Patches
        {
            // Your guns come with it: every respawn, loadout change and mission. Your squad's follow within half a second (Tick).
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Weapon __result)
            {
                if (__result != null && bare) GunKit.Quiet(__result, false);
                if (__result != null && !__instance.aiControlled && (SquadOn || On && Built(__result)) && Fit(__result) == SilencerFit.Yes) Set(__result, __instance, true);
            }

            [HarmonyPostfix, HarmonyPatch(typeof(Projectile), "Damage")]
            static void Weaker(Projectile __instance, ref float __result)
            {
                if (parts.Count > 0 && __instance.sourceWeapon != null && parts.Contains(__instance.sourceWeapon)) __result *= M.DamageAt(__instance.travelDistance);
            }
        }
    }
}
