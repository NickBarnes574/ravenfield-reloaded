// Our own hand grenades in place of the game's frag grenade: the M67 for you and your side, the RGD-5 for the enemy.
// What they look like: assets/weapons/grenades.bin; what they do and who gets which: GrenadeModel.cs (tested).
//   - The game's grenade stays underneath: its hands, throw, sounds and explosion. Its left hand pulls our pin, because the pin hangs on the game's own.
//   - In flight it has no pin and no lever: the lever flies off by itself (EmptyTubes).
//   - Like our guns: only in single player, off with Game.CustomGuns, and changed on copies, never on the prefab. The smoke grenade is the game's.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.GrenadeModel;

namespace RavenfieldController
{
    internal static class Grenades
    {
        const string Prefab = "Frag", File = "grenades", Hand = "Grenade", HandPin = "Pin", Outside = "Frag_Low (LOW)", OutsidePin = "Pin.002";
        class Kind { public GrenadeSpec G; public Mesh Body, Thrown, Lever, HandPin, OutsidePin; public GameObject Round; }

        static readonly Dictionary<GrenadeSpec, Kind> kinds = new Dictionary<GrenadeSpec, Kind>();
        static Material paint; static Sprite picture; static bool failed; static int given;

        static bool On { get { return GunKit.On && !failed; } }
        public static bool Is(Entry e) { return On && e != null && e.prefab != null && e.prefab.name == Prefab && (e.sourceMod == null || e.sourceMod.isOfficialContent); }
        public static bool Called(string name)
        {
            if (!On || WeaponManager.instance == null || string.IsNullOrEmpty(name)) return false;
            foreach (var e in WeaponManager.instance.allWeapons) if (e != null && e.name == name) return Is(e);
            return false;
        }
        static Sprite PictureOf(GrenadeSpec g) { if (g == GrenadeSpec.M67) return Picture; var t = Glyphs.Resource("art." + g.Piece + ".png"); return t != null ? Kit.Sprite(t) : null; }
        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource("art.m67.png"); if (t != null) picture = Kit.Sprite(t); } return picture; } }

        // A little deeper than the guns', as the binoculars': held this flat under the game's sun, olive comes out pale.
        static Material Paint { get { if (paint == null) { paint = new Material(GunKit.LoosePaint(File)) { name = "Reloaded grenades" }; float k = 0.85f; paint.color = new Color { r = k, g = k, b = k, a = 1f }; } return paint; } }

        static Vector3 Seat(Vector3 v) { var s = M.Seat(v.x, v.y, v.z); return new Vector3(s[0], s[1], s[2]); }

        static Kind Of(GrenadeSpec g, GameObject prefab)
        {
            Kind k; if (kinds.TryGetValue(g, out k)) return k;
            k = new Kind { G = g, Thrown = GunKit.Loose(File, g.Piece, Seat), Lever = GunKit.Loose(File, g.Lever, Seat) };
            k.Body = new Mesh { name = "Reloaded " + g.Piece + " whole" };
            k.Body.CombineMeshes(new[] { new CombineInstance { mesh = k.Thrown, transform = Matrix4x4.identity }, new CombineInstance { mesh = k.Lever, transform = Matrix4x4.identity } }, true, true);
            k.HandPin = PinOn(g, prefab, HandPin); k.OutsidePin = PinOn(g, prefab, OutsidePin);
            return kinds[g] = k;
        }
        // The game's pin has its own place on the grenade, which its throw moves: ours is made around that place, so it starts where it belongs.
        static Mesh PinOn(GrenadeSpec g, GameObject prefab, string name)
        {
            var t = Binoculars.Deep(prefab.transform, name); if (t == null) throw new Exception("no " + name + " on " + prefab.name);
            var at = t.localPosition; var back = Quaternion.Inverse(t.localRotation); return GunKit.Loose(File, g.Pin, v => back * (Seat(v) - at));
        }

        static void Reskin(Transform root, Kind k)
        {
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = f.name.Trim(); var mesh = n == Hand || n == Outside ? k.Body : n == HandPin ? k.HandPin : n == OutsidePin ? k.OutsidePin : null; if (mesh == null) continue;
                f.sharedMesh = mesh; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { Paint };
            }
        }
        // For the loadout screen: a copy of the prefab.
        public static void Reskin(Transform root, Entry e) { Reskin(root, Of(GrenadeSpec.M67, e.prefab)); }

        static void Dress(Weapon w, Actor a, Entry e, GrenadeSpec g)
        {
            var k = Of(g, e.prefab); var c = w.configuration; if (k.Round == null) k.Round = Round(g, c.projectilePrefab);
            Reskin(w.transform, k); w.displayName = g.Name; var art = PictureOf(g); if (art != null) w.uiSprite = art;
            Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform, k);
            c.projectilePrefab = k.Round; c.ammo = w.ammo = GrenadeSpec.Rounds; c.spareAmmo = w.spareAmmo = GrenadeSpec.Spare; w.OnProjectilePrefabChanged();
            if (given++ < 10) Plugin.Log.LogInfo("[Grenades] " + (a.aiControlled ? a.name : "you") + ": " + g.Name + ", " + k.Body.triangles.Length / 3 + " triangles, " + g.Fuse + " s, deadly to " + g.Kill + " m");
        }

        static GameObject Round(GrenadeSpec g, GameObject from)
        {
            var go = GunKit.CopyRound(from, g.Name); var p = go.GetComponent<GrenadeProjectile>(); var f = go.GetComponent<MeshFilter>(); var r = go.GetComponent<MeshRenderer>();
            if (p == null || f == null || r == null) throw new Exception("another kind of grenade: " + from.name);
            f.sharedMesh = Of(g, null).Thrown; r.sharedMaterials = new[] { Paint }; p.configuration.lifetime = g.Fuse;
            var x = p.explosionConfiguration; x.damage = g.Damage; x.damageRange = g.End; x.infantryDamageMultiplier = 1f; x.balanceDamage = g.Push; x.balanceRange = g.PushEnd;
            x.damageFalloff = Falling(g.KillAt, g.KillShare); return go;
        }
        // Two straight lines: all in the middle, share at at (0 to 1 of its reach), nothing at the end.
        internal static AnimationCurve Falling(float at, float share)
        {
            float a = (share - 1f) / at, b = -share / (1f - at); return new AnimationCurve(new Keyframe(0f, 1f, a, a), new Keyframe(at, share, a, b), new Keyframe(1f, 0f, b, b));
        }

        // It just left the hand.
        static void Lever(GrenadeProjectile p)
        {
            foreach (var k in kinds.Values)
            {
                if (k.Round == null || !p.name.StartsWith(k.Round.name)) continue;
                var cam = GameManager.GetMainCamera(); var t = p.transform; if (cam == null || (cam.transform.position - t.position).sqrMagnitude > M.LeverSeen * M.LeverSeen) return;
                var go = new GameObject("Reloaded " + k.G.Lever) { layer = p.gameObject.layer }; go.AddComponent<MeshFilter>().sharedMesh = k.Lever; go.AddComponent<MeshRenderer>().sharedMaterial = Paint;
                go.transform.position = t.position; go.transform.rotation = t.rotation;
                EmptyTubes.Toss(go.transform, t.forward * p.configuration.speed * 0.35f + t.up * 2f + t.right * UnityEngine.Random.Range(0.5f, 1.5f), M.LeverHalf, M.LeverLasts); return;
            }
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || !Is(entry)) return;
                try
                {
                    var g = M.For(!__instance.aiControlled, GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry), __instance.team, GameManager.PlayerTeam());
                    if (g != null) Dress(__result, __instance, entry, g);
                }
                catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Grenades] the game's own until it restarts: " + e); }
            }

            [HarmonyPostfix, HarmonyPatch(typeof(GrenadeProjectile), "StartTravelling")]
            static void Flies(GrenadeProjectile __instance)
            {
                if (kinds.Count == 0 || failed) return;
                try { Lever(__instance); } catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Grenades] lever: " + e); }
            }
        }
    }
}
