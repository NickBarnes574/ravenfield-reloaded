// Our own Stinger in place of the game's HYDRA: only how it looks, its name and its picture (Nick, 1 Jan 2027). Everything it does stays the
// game's: lock, tones, the sight's picture, missile, numbers, reload. Model: assets/weapons/stinger.bin (docs/weapons/source/stinger.py, expsti.py).
// The mesh of the game's launcher is replaced where it hangs, so its animations carry ours. The HYDRA is held by two grips at the front, ours by a
// pistol grip and under the gripstock: both arms reach there, as with the Javelin, after the game's animations.
// Like our guns: only in single player and off with Game.CustomGuns.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.StingerModel;

namespace RavenfieldController
{
    internal static class Stinger
    {
        const string Prefab = "Hydra", Body = "Javelin";                          // the game built its HYDRA from the SCALPEL's launcher
        class Tube { public Weapon W; public Transform Body; public Binoculars.Arm Right, Left; public Vector3 RightFrom, LeftFrom; }

        static readonly List<Tube> tubes = new List<Tube>(); static bool failed; static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>(); static Sprite picture;
        static readonly Quaternion Lying = Quaternion.Euler(90f, 0f, 0f);         // the game's launcher lies on its back: front -y, top z

        static bool On { get { return GunKit.On && !failed; } }
        public static bool Is(Entry e) { return On && e != null && e.prefab != null && e.prefab.name == Prefab && (e.sourceMod == null || e.sourceMod.isOfficialContent); }
        public static bool Called(string name)
        {
            if (!On || WeaponManager.instance == null || string.IsNullOrEmpty(name)) return false;
            foreach (var e in WeaponManager.instance.allWeapons) if (e != null && e.name == name) return Is(e);
            return false;
        }
        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource("art.stinger.png"); if (t != null) picture = Kit.Sprite(t); } return picture; } }

        static Vector3 V(float[] v) { return new Vector3(v[0], v[1], v[2]); }
        static Quaternion Q(float[] q) { return new Quaternion(q[0], q[1], q[2], q[3]); }

        // size: of the game's piece where it is shown, so ours keeps its own.
        static Mesh Made(bool others, float size)
        {
            string key = (others ? "outside " : "hands ") + size.ToString("0.000"); Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m; var seat = Lying * V(others ? M.Outside : M.Seat);
            m = GunKit.Loose(M.File, M.Piece, v => Lying * v); var at = m.vertices; for (int i = 0; i < at.Length; i++) at[i] = (at[i] + seat) / size; m.vertices = at; m.RecalculateBounds(); return meshes[key] = m;
        }
        static bool Put(Transform root, bool others, float size = 0f)
        {
            bool any = false;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>(); if (f.name != Body && f.name != Body + "(Clone)" || r == null) continue;
                f.sharedMesh = Made(others, size > 0f ? size : Mathf.Max(0.01f, f.transform.localScale.x)); r.sharedMaterials = new[] { GunKit.LoosePaint(M.File) }; any = true;
            }
            return any;
        }
        // For the stage of the loadout screen.
        public static void Reskin(Transform root) { Put(root, true); }

        static void Dress(Weapon w, Actor a)
        {
            if (!Put(w.transform, a.aiControlled, a.aiControlled ? w.thirdPersonScale : 0f)) throw new Exception("not the launcher we know: " + w.name);
            w.displayName = M.Name; if (Picture != null) w.uiSprite = Picture;
            if (a.aiControlled) return;
            Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Put(r.transform, true, w.thirdPersonScale);
            var t = new Tube { W = w, Right = Binoculars.Find(w.transform, false), Left = Binoculars.Find(w.transform, true) };
            foreach (Transform c in w.transform) if (c.name == Body) t.Body = c;
            if (t.Right != null && t.Left != null && t.Body != null) { t.RightFrom = t.Right.Upper.localPosition; t.LeftFrom = t.Left.Upper.localPosition; tubes.Add(t); }
            else Plugin.Log.LogWarning("[Stinger] these hands are not the game's: its own pose stays");
            Plugin.Log.LogInfo("[Stinger] ours on the HYDRA, " + (w.targetTracker != null || w.GetComponentInChildren<TargetTracker>(true) != null ? "its lock" : "NO LOCK") + ", " + (t.Body != null && t.Right != null ? "both hands" : "the game's hands"));
        }

        // Every frame, after the animations (Plugin.LateUpdate).
        public static void Tick()
        {
            if (tubes.Count == 0) return; tubes.RemoveAll(x => x.W == null);
            foreach (var t in tubes)
            {
                if (!t.W.gameObject.activeInHierarchy) continue; var turn = t.Body.rotation * Lying; var at = t.Body.position + turn * V(M.Seat);
                Javelin.Hold(t.Right, t.RightFrom, t.W.transform, at + turn * V(M.RightHand), turn * Q(M.RightTurn));
                Javelin.Hold(t.Left, t.LeftFrom, t.W.transform, at + turn * V(M.LeftHand), turn * Q(M.LeftTurn));
            }
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || !Is(entry)) return;
                try { Dress(__result, __instance); }
                catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Stinger] the game's own until it restarts: " + e); }
            }
        }
    }
}
