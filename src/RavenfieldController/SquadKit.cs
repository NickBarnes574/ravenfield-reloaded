// Our own squad kit in place of the game's four: M18 smoke grenade, medic bag, ammo can, tool kit. Looks: assets/weapons/kit.bin; rules: SquadKitModel.cs (tested).
//   - The game's stay underneath: hands, throw, sounds, smoke, healing, ammo and repair, with its numbers.
//   - The M18 flies without pin and lever, as our hand grenades. With yellow top and band it is the one that calls a vehicle in (So03Drops).
//   - A bag lands on its feet and opens once it lies still. Whoever repairs has an open tool box standing beside him.
//   - Like our guns: only in single player, off with Game.CustomGuns, and changed on copies, never on the prefab.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.SquadKitModel;

namespace RavenfieldController
{
    internal static class SquadKit
    {
        const string File = "kit", Pin = "Pin", PinOutside = "Pin.lOW";
        const int Ground = 4194305, Solid = 1 | 1 << 12;      // level geometry and terrain, as for the mines; geometry and vehicles
        class Smoke { public Mesh Body, Thrown; public GameObject Round; }
        class Box { public Actor By; public GameObject Go; public float Until; }

        static readonly Smoke[] smokes = new Smoke[2];                            // white, yellow
        static readonly GameObject[] rounds = new GameObject[4];
        static readonly Sprite[] pictures = new Sprite[4];
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly List<Box> boxes = new List<Box>();
        static Material paint; static bool failed; static int given, landed, stood;

        static bool On { get { return GunKit.On && !failed; } }
        static void Fail(string what, Exception e) { failed = true; Plugin.Log.LogWarning("[Kit] " + what + ", the game's own until it restarts: " + e); }

        // ================================================================ in the lists
        public static KitItem? KindOf(Entry e) { return !On || e == null || e.prefab == null || e.sourceMod != null && !e.sourceMod.isOfficialContent ? null : M.Of(e.prefab.name); }
        public static string Called(string name)
        {
            if (!On || WeaponManager.instance == null || string.IsNullOrEmpty(name)) return null;
            foreach (var e in WeaponManager.instance.allWeapons) if (e != null && e.name == name) { var k = KindOf(e); return k != null ? M.Name(k.Value) : null; }
            return null;
        }
        public static Sprite Picture(Entry e) { var k = KindOf(e); return k != null ? Picture(k.Value) : null; }
        static Sprite Picture(KitItem k)
        {
            int i = (int)k; if (pictures[i] == null) { var t = Glyphs.Resource(M.Picture(k)); if (t != null) pictures[i] = Kit.Sprite(t); }
            return pictures[i];
        }
        static bool Has(Actor a) { return M.Has(!a.aiControlled, GameManager.instance != null && OwnMaps.Is(GameManager.instance.lastMapEntry)); }

        // ================================================================ the models
        // A little deeper than the guns', as our grenades': held this flat under the game's sun, olive comes out pale.
        static Material Paint { get { if (paint == null) { paint = new Material(GunKit.LoosePaint(File)) { name = "Reloaded squad kit" }; float k = 0.85f; paint.color = new Color { r = k, g = k, b = k, a = 1f }; } return paint; } }

        static Vector3 Seat(KitItem k, Vector3 v) { var s = M.Seat(k, v.x, v.y, v.z); return new Vector3(s[0], s[1], s[2]); }
        static Mesh Piece(KitItem k, float aside, params string[] names)
        {
            string key = string.Join("+", names) + " " + aside; Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m;
            var parts = names.Select(n => new CombineInstance { mesh = GunKit.Loose(File, n, v => Seat(k, v)), transform = Matrix4x4.Translate(new Vector3(aside, 0f, 0f)) }).ToArray();
            m = new Mesh { name = "Reloaded " + names[0] }; m.CombineMeshes(parts, true, true); foreach (var p in parts) UnityEngine.Object.Destroy(p.mesh); return meshes[key] = m;
        }
        static Smoke SmokeOf(bool yellow)
        {
            int i = yellow ? 1 : 0; return smokes[i] ?? (smokes[i] = new Smoke { Body = Piece(KitItem.Smoke, 0f, "m18", M.Mark(yellow), "m18_lever"), Thrown = Piece(KitItem.Smoke, 0f, "m18", M.Mark(yellow)) });
        }
        // The game's pin has its own place on the grenade, which its throw moves: ours is made around that place, so it starts where it belongs.
        static Mesh PinOn(GameObject prefab, string name)
        {
            Mesh m; if (meshes.TryGetValue(name, out m) && m != null) return m;
            var t = Binoculars.Deep(prefab.transform, name); if (t == null) throw new Exception("no " + name + " on " + prefab.name);
            var at = t.localPosition; var back = Quaternion.Inverse(t.localRotation); var whole = Piece(KitItem.Smoke, 0f, "m18_pin");
            m = new Mesh { name = "Reloaded m18 pin" }; m.CombineMeshes(new[] { new CombineInstance { mesh = whole, transform = Matrix4x4.TRS(back * -at, back, Vector3.one) } }, true, true); return meshes[name] = m;
        }

        static int Reskin(Transform root, KitItem k, GameObject prefab, bool yellow)
        {
            int put = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = f.name.Replace("(Clone)", "").Trim(); Mesh mesh = null;
                if (k == KitItem.Smoke) mesh = n == "Grenade" || n == "Smoke Grenade.LOW" ? SmokeOf(yellow).Body : n == Pin || n == PinOutside ? PinOn(prefab, n) : null;
                else if (k == KitItem.Tools) mesh = n == "Wrench" ? Piece(k, 0f, "wrench") : null;
                else if (n == "Ammobox") mesh = Piece(k, M.Aside(k), M.Closed(k));
                else if (n == "Cylinder.152" || n == "Bandage") { f.sharedMesh = null; continue; }      // what lay on top of the game's box
                if (mesh == null) continue;
                f.sharedMesh = mesh; put++; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { Paint };
            }
            return put;
        }
        // For the loadout screen: a copy of the prefab.
        public static void Reskin(Transform root, Entry e) { var k = KindOf(e); if (k != null) Reskin(root, k.Value, e.prefab, false); }

        static void Dress(Weapon w, Actor a, Entry e, KitItem k, bool yellow)
        {
            var c = w.configuration; GameObject round = null;
            if (k == KitItem.Smoke) { var s = SmokeOf(yellow); round = s.Round ?? (s.Round = SmokeRound(s, e.prefab.GetComponent<Weapon>().configuration.projectilePrefab, yellow)); }
            else if (M.Bag(k)) round = rounds[(int)k] ?? (rounds[(int)k] = BagRound(k, c.projectilePrefab));
            int put = Reskin(w.transform, k, e.prefab, yellow); if (put == 0) throw new Exception("another kind of " + e.prefab.name);
            w.displayName = M.Name(k); if (Picture(k) != null) w.uiSprite = Picture(k);
            Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform, k, e.prefab, yellow);
            if (round != null) { c.projectilePrefab = round; w.OnProjectilePrefabChanged(); }
            if (given++ < 12) Plugin.Log.LogInfo("[Kit] " + (a.aiControlled ? a.name : "you") + ": " + M.Name(k) + (yellow ? ", yellow" : "") + ", " + put + " pieces");
        }
        // The smoke in your hand calls a vehicle in: yellow, like its cloud.
        public static void Marker(Weapon w)
        {
            try { if (w != null && w.user != null && KindOf(w.weaponEntry) == KitItem.Smoke) Dress(w, w.user, w.weaponEntry, KitItem.Smoke, true); } catch (Exception e) { Fail("the yellow smoke", e); }
        }

        // ================================================================ thrown
        static GameObject SmokeRound(Smoke s, GameObject from, bool yellow)
        {
            var go = GunKit.CopyRound(from, "Reloaded M18" + (yellow ? " yellow" : "")); var f = go.GetComponent<MeshFilter>(); var r = go.GetComponent<MeshRenderer>();
            if (go.GetComponent<GrenadeProjectile>() == null || f == null || r == null) throw new Exception("another kind of smoke grenade: " + from.name);
            f.sharedMesh = s.Thrown; r.sharedMaterials = new[] { Paint }; return go;
        }
        static GameObject BagRound(KitItem k, GameObject from)
        {
            var go = GunKit.CopyRound(from, "Reloaded " + M.Name(k)); var box = go.GetComponent<BoxCollider>(); var model = go.transform.Find("Model"); var f = model != null ? model.GetComponent<MeshFilter>() : null;
            if (go.GetComponent<RigidbodyProjectile>() == null || box == null || f == null) throw new Exception("another kind of bag: " + from.name);
            foreach (var x in go.GetComponentsInChildren<MeshFilter>(true)) if (x != f) x.sharedMesh = null;
            f.sharedMesh = Piece(k, 0f, M.Closed(k)); f.GetComponent<MeshRenderer>().sharedMaterials = new[] { Paint }; Piece(k, 0f, M.Open(k));      // made now, not when the first one lands
            var s = M.Size(k); box.size = new Vector3(s[0], s[1], s[2]); box.center = new Vector3(0f, f.sharedMesh.bounds.min.z + s[1] * 0.5f, 0f);      // the game's box has z up
            if (k == KitItem.Medic) go.AddComponent<MedicLanding>(); else go.AddComponent<AmmoLanding>(); return go;
        }

        internal class MedicLanding : Landing { protected override KitItem Kind { get { return KitItem.Medic; } } }
        internal class AmmoLanding : Landing { protected override KitItem Kind { get { return KitItem.Ammo; } } }
        internal abstract class Landing : MonoBehaviour
        {
            protected abstract KitItem Kind { get; }
            Rigidbody body; float still, yaw; bool open;
            void Start()
            {
                body = GetComponent<Rigidbody>(); if (body == null) { enabled = false; return; }
                var d = body.velocity; d.y = 0f; if (d.sqrMagnitude < 0.01f) { d = transform.forward; d.y = 0f; }
                yaw = (d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d).eulerAngles.y : 0f) + M.Turned(Kind); body.freezeRotation = true; transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            void FixedUpdate()
            {
                if (body == null || body.IsSleeping() && open) return;
                RaycastHit h; bool ground = Physics.Raycast(body.position, Vector3.down, out h, 0.091f + M.Foot, Ground, QueryTriggerInteraction.Ignore);
                var up = ground ? h.normal : Vector3.up; var to = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
                if (Quaternion.Angle(body.rotation, to) > 0.5f) body.MoveRotation(Quaternion.Slerp(body.rotation, to, 10f * Time.fixedDeltaTime));
                if (open) return;
                still = body.velocity.sqrMagnitude < M.Still * M.Still ? still + Time.fixedDeltaTime : 0f; if (!M.Opens(still, ground)) return;
                open = true; var model = transform.Find("Model"); if (model != null) model.GetComponent<MeshFilter>().sharedMesh = Piece(Kind, 0f, M.Open(Kind));
                if (landed++ < 10) Plugin.Log.LogInfo("[Kit] " + M.Name(Kind) + " open at " + transform.position.ToString("F1") + (ground ? ", ground " + Vector3.Angle(up, Vector3.up).ToString("0") + " degrees steep" : ", not on the ground"));
            }
        }

        // It just left the hand.
        static void Lever(GrenadeProjectile p)
        {
            if (!smokes.Any(s => s != null && s.Round != null && p.name.StartsWith(s.Round.name))) return;
            var cam = GameManager.GetMainCamera(); var t = p.transform; if (cam == null || (cam.transform.position - t.position).sqrMagnitude > GrenadeModel.LeverSeen * GrenadeModel.LeverSeen) return;
            var go = new GameObject("Reloaded m18_lever") { layer = p.gameObject.layer }; go.AddComponent<MeshFilter>().sharedMesh = Piece(KitItem.Smoke, 0f, "m18_lever"); go.AddComponent<MeshRenderer>().sharedMaterial = Paint;
            go.transform.position = t.position; go.transform.rotation = t.rotation;
            EmptyTubes.Toss(go.transform, t.forward * p.configuration.speed * 0.35f + t.up * 2f + t.right * UnityEngine.Random.Range(0.5f, 1.5f), GrenadeModel.LeverHalf, GrenadeModel.LeverLasts);
        }

        // ================================================================ the tool box
        // He works on the vehicle right now: the box stands beside him.
        public static void Works(Actor a, Vehicle v)
        {
            if (!On || a == null || v == null || a.IsSeated() || !Has(a)) return;
            try
            {
                var b = boxes.FirstOrDefault(x => x.By == a && x.Go != null); var feet = a.Position();
                if (!M.Comes(b != null, b != null ? (b.Go.transform.position - feet).magnitude : 0f)) { b.Until = Time.time + M.ToolsStay; return; }
                if (b == null) { var cam = GameManager.GetMainCamera(); if (cam == null || (cam.transform.position - feet).sqrMagnitude > M.ToolsFar * M.ToolsFar) return; }
                Vector3 at, up; var ahead = Vector3.ProjectOnPlane(v.transform.position - feet, Vector3.up); if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.ProjectOnPlane(a.transform.forward, Vector3.up); ahead.Normalize();
                var mesh = Piece(KitItem.Tools, 0f, "tools"); if (!Room(feet, ahead, mesh.bounds, out at, out up)) { if (b != null) b.Until = Time.time; return; }
                if (b == null)
                {
                    b = new Box { By = a, Go = new GameObject("Reloaded tool box") }; b.Go.AddComponent<MeshFilter>().sharedMesh = mesh; b.Go.AddComponent<MeshRenderer>().sharedMaterial = Paint; boxes.Add(b);
                    if (stood++ < 10) Plugin.Log.LogInfo("[Kit] tool box beside " + (a.aiControlled ? a.name : "you") + " at " + at.ToString("F1"));
                }
                b.Go.transform.position = at - up * mesh.bounds.min.y; b.Go.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, up), up); b.Until = Time.time + M.ToolsStay;
            }
            catch (Exception e) { Fail("the tool box", e); }
        }
        static bool Room(Vector3 feet, Vector3 ahead, Bounds size, out Vector3 at, out Vector3 up)
        {
            at = feet; up = Vector3.up; var right = Vector3.Cross(Vector3.up, ahead);
            foreach (var p in M.ToolsAt)
            {
                var over = feet + right * p[0] + ahead * p[1]; RaycastHit h; if (!Physics.Raycast(over + Vector3.up, Vector3.down, out h, 1.6f, Ground, QueryTriggerInteraction.Ignore) || h.normal.y < M.ToolsFlat || WaterLevel.IsInWater(h.point)) continue;
                var turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, h.normal), h.normal); var half = size.extents; half.y *= 0.5f;
                if (Physics.CheckBox(h.point + h.normal * (half.y + 0.06f), half, turn, Solid, QueryTriggerInteraction.Ignore) || Physics.Linecast(feet + Vector3.up, h.point + h.normal * 0.1f, Solid, QueryTriggerInteraction.Ignore)) continue;
                at = h.point; up = h.normal; return true;
            }
            return false;
        }

        // ================================================================ every frame (GunKit.Tick)
        public static void Tick()
        {
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                var b = boxes[i]; if (b.Go != null && Time.time < b.Until && On) continue;
                if (b.Go != null) UnityEngine.Object.Destroy(b.Go); boxes.RemoveAt(i);
            }
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null) return; var k = KindOf(entry); if (k == null) return;
                try { if (Has(__instance)) Dress(__result, __instance, entry, k.Value, false); } catch (Exception e) { Fail("dressing", e); }
            }

            [HarmonyPostfix, HarmonyPatch(typeof(GrenadeProjectile), "StartTravelling")]
            static void Flies(GrenadeProjectile __instance) { if (!failed) try { Lever(__instance); } catch (Exception e) { Fail("the lever", e); } }

            // Before the stroke: after it the vehicle may be whole.
            [HarmonyPrefix, HarmonyPatch(typeof(Wrench), "HitVehicle")]
            static void Strikes(Wrench __instance, RaycastHit hitInfo)
            {
                if (!On || __instance.user == null || hitInfo.collider == null) return; var v = hitInfo.collider.GetComponentInParent<Vehicle>();
                if (v == null || v.dead || v.HasDriver() && v.ownerTeam != __instance.user.team || v.health >= v.maxHealth && !OwnVehicles.Broken(v)) return;
                Works(__instance.user, v);
            }
        }
    }
}
