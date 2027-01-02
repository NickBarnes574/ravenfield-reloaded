// Our own grappling hook, with a place of its own in the lists (OwnPlaces.cs). Looks: assets/weapons/hook.bin; rules: RopeModel.cs (tested); the rope it leaves: Rope.cs.
//   - The game's smoke grenade is underneath: its hands and its throw. What leaves the hand is ours (Flying): it goes to the edge you aimed at and hangs the rope there.
//   - With the aim button held you see where it would hang, and read why it won't. It is only thrown where it holds, so no hook is ever lost.
//   - It makes no noise the enemy hears.
//   - Like our guns: single player only, off with Game.CustomGuns, yours only, and changed on copies, never on the prefab.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.RopeModel;

namespace RavenfieldController
{
    internal static class Grapnel
    {
        static bool failed; static Sprite picture; static GameObject round; static Material mark; static AudioClip clank; static Mesh none;
        static Rope.Hold hold, shown; static GameObject ghost; static float nextLook; static bool aims;

        static void Fail(string what, Exception e) { failed = true; Hide(); Plugin.Log.LogWarning("[Rope] " + what + ", no grappling hook until the game restarts: " + e); }

        // ================================================================ in the lists
        public static bool Is(Entry e) { return GunKit.On && !failed && e != null && e.prefab != null && e.prefab.name == M.OwnPrefab; }
        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource("art.hook.png"); if (t != null) picture = Kit.Sprite(t); } return picture; } }

        // ================================================================ the model
        // The fist closes around the shaft, where the game's grenade has its middle; the points look ahead.
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Mesh InHand { get { Mesh m; if (meshes.TryGetValue("hand", out m) && m != null) return m; return meshes["hand"] = GunKit.Loose(M.File, "hook", v => new Vector3(v.z, v.x, v.y - 0.03f)); } }
        static int Reskin(Transform root)
        {
            int put = 0; if (none == null) none = new Mesh { name = "Reloaded nothing" };
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = f.name.Replace("(Clone)", "").Trim(); bool body = n == "Grenade" || n == "Smoke Grenade.LOW"; if (!body && n != "Pin" && n != "Pin.lOW") continue;      // it has no pin
                f.sharedMesh = body ? InHand : none; put++; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { GunKit.LoosePaint(M.File) };
            }
            return put;
        }
        // For the loadout screen: a copy of the prefab.
        public static void Reskin(Transform root, Entry e) { if (Is(e)) Reskin(root); }

        static void Dress(Weapon w, Actor a)
        {
            var c = w.configuration; if (round == null) round = GunKit.CopyRound(c.projectilePrefab, "Reloaded " + M.Name); int put = Reskin(w.transform); if (put == 0) throw new Exception("another kind of smoke grenade");
            w.displayName = M.Name; if (Picture != null) w.uiSprite = Picture; Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform);
            c.projectilePrefab = round; c.ammo = w.ammo = M.Rounds; c.spareAmmo = w.spareAmmo = M.Spare; w.OnProjectilePrefabChanged(); Plugin.Log.LogInfo("[Rope] you: " + M.Name + ", " + put + " pieces, " + w.ammo + " + " + w.spareAmmo);
        }
        static bool Ours(Weapon w) { return w != null && round != null && w.configuration != null && ReferenceEquals(w.configuration.projectilePrefab, round); }

        // ================================================================ where it would hang
        internal static bool InHandNow { get { var a = LocalPlayer.actor; return !failed && round != null && a != null && !a.dead && !a.IsSeated() && !a.IsOnLadder() && Ours(a.activeWeapon) && a.activeWeapon.unholstered; } }
        internal static bool Holds { get { return hold != null && hold.Not == null; } }
        // Under the crosshair, next to the button.
        internal static string Prompt
        {
            get
            {
                if (!InHandNow || hold == null) return null; if (!aims) return "Show where the hook holds"; if (hold.Not != null) return hold.Not;
                return "Throw, " + hold.High.ToString("0") + " m" + (hold.Far != null ? " and down the other side" : "") + (hold.Squad ? "" : ", your squad can't follow");
            }
        }

        static void Look()
        {
            var cam = LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera : null; if (cam == null) return;
            hold = Rope.Find(cam.transform.position, cam.transform.forward);
            if (!aims || hold.Not != null) { Hide(); return; } if (shown != null && ghost != null && (shown.Edge - hold.Edge).sqrMagnitude < 0.02f && (shown.Foot - hold.Foot).sqrMagnitude < 0.1f) return;
            Hide(); shown = hold; if (mark == null) mark = new Material(Shader.Find("Sprites/Default")) { name = "Reloaded rope mark", color = Theme.Accent }; ghost = Rope.Shape(hold, mark); ghost.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static void Hide() { shown = null; if (ghost != null) Rope.Gone(ghost); ghost = null; }

        // ================================================================ every frame (GunKit.Tick)
        public static void Tick()
        {
            if (round == null || failed) return;
            try
            {
                if (!InHandNow) { if (hold != null) { hold = null; Hide(); } return; }
                bool now = LocalPlayer.controller.Aiming(); if (now == aims && Time.time < nextLook) return; aims = now; nextLook = Time.time + 0.1f; Look();
            }
            catch (Exception e) { Fail("looking for an edge", e); }
        }

        // ================================================================ thrown
        // The hook in the air with the rope behind it, which runs out of your hand.
        internal class Flying : MonoBehaviour
        {
            internal Rope.Hold To; internal Vector3 From; float t, last; Transform[] rope; const int Bits = 8;
            void Start()
            {
                gameObject.AddComponent<MeshFilter>().sharedMesh = Rope.Piece("hook"); gameObject.AddComponent<MeshRenderer>().sharedMaterial = GunKit.LoosePaint(M.File); rope = new Transform[Bits]; last = M.Flight(Vector3.Distance(From, End));
                for (int i = 0; i < Bits; i++) { var b = new GameObject("rope") { layer = gameObject.layer }; b.AddComponent<MeshFilter>().sharedMesh = Rope.Piece("rope_bit"); b.AddComponent<MeshRenderer>().sharedMaterial = GunKit.LoosePaint(M.File); rope[i] = b.transform; } Update();
            }
            Vector3 End { get { return To.Edge + To.Into * (To.Far != null ? 0.05f : 0.55f) + Vector3.up * 0.1f; } }
            Vector3 At(float k) { return Vector3.Lerp(From, End, k) + Vector3.up * M.Arc(Vector3.Distance(From, End), k); }
            void Update()
            {
                t += Time.deltaTime; float k = Mathf.Clamp01(t / last); var at = At(k); var way = At(Mathf.Min(1f, k + 0.02f)) - at; transform.position = at; if (way.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, t * 200f, 0f);
                var a = LocalPlayer.actor; var hand = a != null ? a.CenterPosition() + Vector3.up * 0.2f : From; float sag = Vector3.Distance(hand, at) * 0.06f;
                for (int i = 0; i < Bits; i++) { float p = i / (float)Bits, q = (i + 1f) / Bits; var b = Vector3.Lerp(hand, at, p) - Vector3.up * 4f * p * (1f - p) * sag; var c = Vector3.Lerp(hand, at, q) - Vector3.up * 4f * q * (1f - q) * sag; var d = c - b; if (d.sqrMagnitude < 1e-6f) continue; rope[i].position = b; rope[i].rotation = Quaternion.LookRotation(d); rope[i].localScale = new Vector3(1f, 1f, d.magnitude / 0.1f); }
                if (k < 1f) return; Sound(End); Rope.Hang(To); Destroy(gameObject);
            }
            void OnDestroy() { if (rope != null) foreach (var b in rope) if (b != null) Destroy(b.gameObject); }
        }

        static void Sound(Vector3 at)
        {
            if (clank == null) { var d = M.Clank(); clank = AudioClip.Create("Reloaded hook", d.Length, 1, M.Rate, false); clank.SetData(d, 0); }
            var go = new GameObject("Reloaded hook lands"); go.transform.position = at; var s = go.AddComponent<AudioSource>(); s.clip = clank; s.spatialBlend = 1f; s.minDistance = 4f; s.maxDistance = 80f; s.volume = 0.7f; s.outputAudioMixerGroup = GameManager.instance != null ? GameManager.instance.masterMixerGroup : null; s.Play(); UnityEngine.Object.Destroy(go, 1f);
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || __instance.aiControlled || !Is(entry)) return;
                try { Dress(__result, __instance); } catch (Exception e) { Fail("dressing", e); }
            }

            // Only where it holds.
            [HarmonyPostfix, HarmonyPatch(typeof(ThrowableWeapon), "CanFire")]
            static void Thrown(ThrowableWeapon __instance, ref bool __result) { if (__result && !failed && Ours(__instance) && !Holds) __result = false; }

            // It just left the hand: the game's grenade goes, our hook flies.
            [HarmonyPostfix, HarmonyPatch(typeof(GrenadeProjectile), "StartTravelling")]
            static void Flies(GrenadeProjectile __instance)
            {
                if (round == null || !__instance.name.StartsWith(round.name)) return;
                try
                {
                    __instance.CancelInvoke(); __instance.enabled = false; var from = __instance.transform.position; UnityEngine.Object.Destroy(__instance.gameObject); var to = last; if (to == null) return;
                    var go = new GameObject("Reloaded hook flies"); go.transform.position = from; var f = go.AddComponent<Flying>(); f.From = from; f.To = to; last = null;
                }
                catch (Exception e) { Fail("throwing", e); }
            }

            // The throw takes a moment: it goes where you aimed when you pressed.
            [HarmonyPrefix, HarmonyPatch(typeof(ThrowableWeapon), "Fire")]
            static void Pressed(ThrowableWeapon __instance) { if (Holds && Ours(__instance) && __instance.CanFire()) last = hold; }
        }
        static Rope.Hold last;
    }
}
