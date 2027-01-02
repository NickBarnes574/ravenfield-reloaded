// Our own M84 stun grenade, with a place of its own in the lists (OwnPlaces.cs). Looks: assets/weapons/flash.bin; rules: FlashModel.cs (tested).
//   - The game's smoke grenade is underneath: its hands, throw and flight. It never smokes: our own fuse (Fuse) sets off the flash instead.
//   - Hurts nobody. Soldiers of both sides who are close see nobody, hold their fire and stumble with an arm over their eyes (SoldierMoves). You see white and hear a ringing.
//   - It is loud: like every explosion of the game it alarms everybody within 50 m.
//   - Like our guns: single player only, off with Game.CustomGuns, yours only, and changed on copies, never on the prefab.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.FlashModel;

namespace RavenfieldController
{
    internal static class Flashbang
    {
        const string File = "flash", Pin = "Pin", PinOutside = "Pin.lOW";
        const int Sight = 8388609, Walls = 1;                      // the game's own sight test; level geometry
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<Actor, float> dazed = new Dictionary<Actor, float>();      // until when
        static readonly MethodInfo dropTarget = AccessTools.Method(typeof(AiActorController), "DropTarget");
        static Material paint; static GameObject round; static Sprite picture; static bool failed;
        static float light, lightAt = -99f, bang, bangAt = -99f; static AudioSource ring; static AudioLowPassFilter muffled;

        static void Fail(string what, Exception e) { failed = true; dazed.Clear(); Recover(); Plugin.Log.LogWarning("[Flash] " + what + ", no M84 until the game restarts: " + e); }

        // ================================================================ in the lists
        public static bool Is(Entry e) { return GunKit.On && !failed && e != null && e.prefab != null && e.prefab.name == M.OwnPrefab; }
        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource("art.m84.png"); if (t != null) picture = Kit.Sprite(t); } return picture; } }

        // ================================================================ the model
        // A little deeper than the guns', as our other grenades'.
        static Material Paint { get { if (paint == null) { paint = new Material(GunKit.LoosePaint(File)) { name = "Reloaded M84" }; float k = 0.85f; paint.color = new Color { r = k, g = k, b = k, a = 1f }; } return paint; } }
        static Vector3 Seat(Vector3 v) { var s = GrenadeModel.Seat(v.x, v.y, v.z); return new Vector3(s[0], s[1], s[2]); }
        static Mesh Piece(string name) { Mesh m; if (meshes.TryGetValue(name, out m) && m != null) return m; return meshes[name] = GunKit.Loose(File, name, Seat); }
        static Mesh Whole()
        {
            Mesh m; if (meshes.TryGetValue("whole", out m) && m != null) return m; m = new Mesh { name = "Reloaded m84 whole" };
            m.CombineMeshes(new[] { new CombineInstance { mesh = Piece("m84"), transform = Matrix4x4.identity }, new CombineInstance { mesh = Piece("m84_lever"), transform = Matrix4x4.identity } }, true, true); return meshes["whole"] = m;
        }
        // The game's pin has its own place on the grenade, which its throw moves: ours is made around that place, so it starts where it belongs.
        static Mesh PinOn(GameObject prefab, string name)
        {
            Mesh m; if (meshes.TryGetValue(name, out m) && m != null) return m;
            var t = Binoculars.Deep(prefab.transform, name); if (t == null) throw new Exception("no " + name + " on " + prefab.name);
            var at = t.localPosition; var back = Quaternion.Inverse(t.localRotation); return meshes[name] = GunKit.Loose(File, "m84_pin", v => back * (Seat(v) - at));
        }
        static int Reskin(Transform root, GameObject prefab)
        {
            int put = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = f.name.Replace("(Clone)", "").Trim(); var mesh = n == "Grenade" || n == "Smoke Grenade.LOW" ? Whole() : n == Pin || n == PinOutside ? PinOn(prefab, n) : null; if (mesh == null) continue;
                f.sharedMesh = mesh; put++; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { Paint };
            }
            return put;
        }
        // For the loadout screen: a copy of the prefab.
        public static void Reskin(Transform root, Entry e) { if (Is(e)) Reskin(root, e.prefab); }

        static void Dress(Weapon w, Actor a, Entry e)
        {
            var c = w.configuration; if (round == null) round = Round(c.projectilePrefab); int put = Reskin(w.transform, e.prefab); if (put == 0) throw new Exception("another kind of smoke grenade");
            w.displayName = M.Name; if (Picture != null) w.uiSprite = Picture;
            Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform, e.prefab);
            c.projectilePrefab = round; c.ammo = w.ammo = M.Rounds; c.spareAmmo = w.spareAmmo = M.Spare; w.OnProjectilePrefabChanged();
            Plugin.Log.LogInfo("[Flash] you: " + M.Name + ", " + put + " pieces, " + w.ammo + " + " + w.spareAmmo);
        }

        static GameObject Round(GameObject from)
        {
            var go = GunKit.CopyRound(from, "Reloaded " + M.Name); var p = go.GetComponent<GrenadeProjectile>(); var f = go.GetComponent<MeshFilter>(); var r = go.GetComponent<MeshRenderer>();
            if (p == null || f == null || r == null) throw new Exception("another kind of smoke grenade: " + from.name);
            f.sharedMesh = Piece("m84"); r.sharedMaterials = new[] { Paint }; p.configuration.lifetime = M.Fuse;
            // Its bang is the frag grenade's, higher and shorter.
            var frag = WeaponManager.instance.allWeapons.FirstOrDefault(e => e != null && e.prefab != null && e.prefab.name == "Frag"); var shot = frag != null ? frag.prefab.GetComponent<Weapon>().configuration.projectilePrefab : null;
            var theirs = shot != null ? shot.GetComponent<AudioSource>() : null; var ours = go.GetComponent<AudioSource>(); if (ours == null) ours = go.AddComponent<AudioSource>(); ours.playOnAwake = ours.loop = false;
            if (theirs != null)
            {
                ours.clip = theirs.clip; ours.volume = theirs.volume; ours.spatialBlend = theirs.spatialBlend; ours.rolloffMode = theirs.rolloffMode; ours.minDistance = theirs.minDistance; ours.maxDistance = theirs.maxDistance; ours.dopplerLevel = 0f; ours.outputAudioMixerGroup = theirs.outputAudioMixerGroup;
                if (theirs.rolloffMode == AudioRolloffMode.Custom) ours.SetCustomCurve(AudioSourceCurveType.CustomRolloff, theirs.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }
            else ours.clip = null;
            go.AddComponent<Burning>(); return go;
        }

        // ================================================================ thrown
        internal class Burning : MonoBehaviour
        {
            GrenadeProjectile p; float at; bool off;
            void Start() { p = GetComponent<GrenadeProjectile>(); at = Time.time + M.Fuse; }
            void Update()
            {
                if (p == null || Time.time < at) return;
                if (!off) { off = true; try { Off(p); } catch (Exception e) { Fail("the flash", e); } at = Time.time + 3f; return; }      // the steel body rolls on for a moment, then lies there
                if (p.enabled) { p.enabled = false; at = Time.time + M.Lies; return; }
                Destroy(gameObject);
            }
        }

        static ExplodingProjectile.ExplosionConfiguration harmless;
        static void Off(GrenadeProjectile p)
        {
            var at = p.transform.position + Vector3.up * 0.1f; var by = p.killCredit; var me = LocalPlayer.actor; var ears = GameManager.GetPlayerCameraPosition();
            LowPolyFx.AddBlast(at, Vector3.up, 2.6f, BlastKind.Flash); MuzzleFlashManager.RegisterLightFlash(at, Vector3.Distance(at, ears), by != null && !by.aiControlled, 40f);
            var s = p.GetComponent<AudioSource>(); if (s != null && s.clip != null) { GameManager.UpdateSoundOutputGroupCombat(s, Vector3.Distance(at, ears), !Physics.Linecast(at, ears, Sight)); s.pitch = UnityEngine.Random.Range(1.3f, 1.4f); s.Play(); }
            bool room = Physics.Raycast(at, Vector3.up, 6f, Walls, QueryTriggerInteraction.Ignore); var who = new System.Text.StringBuilder();
            foreach (var a in ActorManager.AliveActorsInRange(at, M.Reach).ToArray())
            {
                if (a == null || a.dead) continue; bool you = ReferenceEquals(a, me);
                if (a.IsSeated() && a.seat.enclosed) { who.Append("\n[Flash]   " + a.name + ": inside a vehicle"); continue; }
                var cam = you && LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera : null; var eye = cam != null ? cam.transform.position : a.CenterPosition() + Vector3.up * 0.5f; var looks = cam != null ? cam.transform.forward : a.controller.FacingDirection();
                float d = Vector3.Distance(at, eye); bool clear = !Physics.Linecast(at, eye, Sight, QueryTriggerInteraction.Ignore); float l = M.Light(d, Vector3.Dot(looks.normalized, (at - eye).normalized), clear, room), b = M.Bang(d, clear, room), t = 0f;
                if (you) Hit(l, b); else { t = M.Dazed(l, b, by != null && a.team == by.team); if (t > 0f) Daze(a, t, at); }
                who.Append("\n[Flash]   " + (you ? "you" : a.name + " (team " + a.team + ")") + ": " + d.ToString("0.0") + " m, " + (clear ? "in sight" : "behind something") + ", light " + l.ToString("0.00") + ", bang " + b.ToString("0.00") + (you ? "" : ", " + t.ToString("0.0") + " s"));
            }
            Plugin.Log.LogInfo("[Flash] went off at " + at.ToString("F1") + (room ? " in a room" : " in the open") + (who.Length == 0 ? ", nobody near" : "") + who);
            // The game's own explosion without any force: it alarms everybody who hears it.
            if (harmless == null) { var none = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0f)); harmless = new ExplodingProjectile.ExplosionConfiguration { damage = 0f, balanceDamage = 0f, force = 0f, damageRange = 0.01f, balanceRange = 0.01f, infantryDamageMultiplier = 0f, damageFalloff = none, balanceFalloff = none }; }
            ActorManager.Explode(by, p.sourceWeapon, at, harmless, Vehicle.ArmorRating.SmallArms, false);
        }

        // It just left the hand: no smoke, and its lever flies off.
        static void Leaves(GrenadeProjectile p)
        {
            if (round == null || !p.name.StartsWith(round.name)) return;
            p.CancelInvoke("Explode"); p.CancelInvoke("ArmGround"); p.onlyDetonateOnGround = false;
            var t = p.transform; var go = new GameObject("Reloaded m84_lever") { layer = p.gameObject.layer }; go.AddComponent<MeshFilter>().sharedMesh = Piece("m84_lever"); go.AddComponent<MeshRenderer>().sharedMaterial = Paint;
            go.transform.position = t.position; go.transform.rotation = t.rotation;
            EmptyTubes.Toss(go.transform, t.forward * p.configuration.speed * 0.35f + t.up * 2f + t.right * UnityEngine.Random.Range(0.5f, 1.5f), GrenadeModel.LeverHalf, GrenadeModel.LeverLasts);
        }

        // ================================================================ soldiers
        // Blind and deaf right now. Asked for every soldier every frame, so the empty case comes first.
        public static bool Dazed(Actor a) { float until; return dazed.Count > 0 && a != null && dazed.TryGetValue(a, out until) && Time.time < until; }

        static void Daze(Actor a, float seconds, Vector3 from)
        {
            var ai = a.controller as AiActorController; if (ai == null) return; float until; if (dazed.TryGetValue(a, out until) && until > Time.time + seconds) return;
            dazed[a] = Time.time + seconds; if (ai.HasTarget()) dropTarget.Invoke(ai, null);
            var away = Vector3.ProjectOnPlane(a.CenterPosition() - from, Vector3.up); if (away.sqrMagnitude < 0.01f) away = a.transform.forward;      // turns from it, not quite the right way
            ai.LookAt(a.Position() + Quaternion.Euler(0f, UnityEngine.Random.Range(-70f, 70f), 0f) * away.normalized * 10f); ai.DisableAutoLookAround(seconds);
        }

        // ================================================================ you
        static void Hit(float l, float b)
        {
            float t = Time.time; if (M.White(l, 0f) >= M.White(light, t - lightAt) && l >= M.Least) { light = l; lightAt = t; } if (b >= M.Deaf(bang, t - bangAt) && b >= M.Least) { bang = b; bangAt = t; }
        }
        static void Recover() { light = bang = 0f; Listen(0f); }

        static void Listen(float deaf)
        {
            if (deaf <= 0f) { if (muffled != null) UnityEngine.Object.Destroy(muffled); muffled = null; if (ring != null && ring.isPlaying) ring.Stop(); return; }
            if (muffled == null || !muffled.gameObject.activeInHierarchy)
            {
                if (muffled != null) UnityEngine.Object.Destroy(muffled); var l = UnityEngine.Object.FindObjectsOfType<AudioListener>().FirstOrDefault(x => x.enabled); muffled = l != null ? l.gameObject.AddComponent<AudioLowPassFilter>() : null;
            }
            if (muffled != null) muffled.cutoffFrequency = M.Cutoff(deaf);
            if (ring == null)
            {
                var go = new GameObject("Reloaded ringing ears"); UnityEngine.Object.DontDestroyOnLoad(go); ring = go.AddComponent<AudioSource>(); ring.playOnAwake = false; ring.loop = true; ring.spatialBlend = 0f; ring.bypassListenerEffects = true;
            }
            if (ring.clip == null) { var d = M.Ring(); ring.clip = AudioClip.Create("Reloaded ringing", d.Length, 1, M.Rate, false); ring.clip.SetData(d, 0); }
            ring.outputAudioMixerGroup = GameManager.instance != null ? GameManager.instance.masterMixerGroup : null; ring.volume = Time.timeScale > 0f ? 0.22f * deaf : 0f; if (!ring.isPlaying) ring.Play();
        }

        // ================================================================ every frame (GunKit.Tick)
        public static void Tick()
        {
            if (dazed.Count == 0 && bang <= 0f && light <= 0f || failed) return;
            try
            {
                if (dazed.Count > 0) foreach (var a in dazed.Keys.Where(a => a == null || a.dead || Time.time >= dazed[a]).ToList()) dazed.Remove(a);
                var me = LocalPlayer.actor; if (me == null || me.dead) { if (bang > 0f || light > 0f) Recover(); return; }
                if (light > 0f && M.White(light, Time.time - lightAt) <= 0f) light = 0f;
                if (bang > 0f) { float deaf = M.Deaf(bang, Time.time - bangAt); if (deaf <= 0f) bang = 0f; Listen(deaf); }
            }
            catch (Exception e) { Fail("watching", e); }
        }

        // Over everything you see of the match, under the menus (Plugin.OnGUI).
        public static void DrawGui()
        {
            if (light <= 0f || Event.current.type != EventType.Repaint) return; float w = M.White(light, Time.time - lightAt); if (w <= 0f) return;
            var was = GUI.color; var c = Color.white; c.a = w; GUI.color = c; GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = was;
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || __instance.aiControlled || !Is(entry)) return;
                try { Dress(__result, __instance, entry); } catch (Exception e) { Fail("dressing", e); }
            }

            [HarmonyPostfix, HarmonyPatch(typeof(GrenadeProjectile), "StartTravelling")]
            static void Flies(GrenadeProjectile __instance) { if (round != null && !failed) try { Leaves(__instance); } catch (Exception e) { Fail("throwing", e); } }

            // He sees nobody, so he has nobody to shoot at.
            [HarmonyPrefix, HarmonyPatch(typeof(ActorManager), "GetNextTargetOfActor")]
            static bool Sees(Actor actor, ref Actor __result) { if (!Dazed(actor)) return true; __result = null; return false; }

            // He stumbles on.
            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "Velocity")]
            static void Goes(AiActorController __instance, ref Vector3 __result) { if (dazed.Count > 0 && Dazed(__instance.actor)) __result *= M.Slow; }
        }
    }
}
