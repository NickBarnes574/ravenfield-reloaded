// Our own C4 charge in place of the game's, and a Claymore with a place of its own in the lists. Looks: assets/weapons/gadgets.bin; rules: GadgetModel.cs (tested).
//   - Both are the game's remote charge underneath (RemoteDetonatorWeapon): its hands, throw, firing device, sounds and explosion. Fire puts one down,
//     aim brings the firing device up, fire then sets off all of that kind.
//   - C4 is thrown and sticks to what it hits, as before. The mine is never thrown: it is put on the ground in front of you, its front where you look.
//   - The mine also goes off by itself when an enemy on foot walks in front of it. The game's explosion is only its small blast all around; the fan
//     of steel balls in front is added here.
//   - Like our guns: single player only, off with Game.CustomGuns, yours only, and changed on copies, never on the prefab.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.GadgetModel;

namespace RavenfieldController
{
    internal static class Gadgets
    {
        internal const string Prefab = "C4"; const string File = "gadgets", Pack = "C4", Sender = "Detonator", Lever = "Clacker", Outside = "C4 Projectile", LampName = "Reloaded lamp";
        class Kind { public Mesh Hand, Sender, Lever, Placed, Lamp; public GameObject Round; }
        class Live { public GadgetKind K; public RemoteDetonatedProjectile P; public Renderer Lamp; public float Since; public string Said; public bool Done, Tripped; }

        static readonly Dictionary<GadgetKind, Kind> kinds = new Dictionary<GadgetKind, Kind>();
        static readonly List<Live> live = new List<Live>();
        static readonly Sprite[] pictures = new Sprite[2];
        static readonly MethodInfo stick = AccessTools.Method(typeof(RemoteDetonatedProjectile), "Stick");
        static readonly FieldInfo isDetonated = AccessTools.Field(typeof(RemoteDetonatedProjectile), "isDetonated");
        const int Ground = 4194305;              // level geometry and terrain, as for the mines (Minefields)
        static Material paint; static bool failed; static float nextTrip, saidAt = -9f;

        static bool On { get { return GunKit.On && !failed; } }
        static void Fail(string what, Exception e) { failed = true; Plugin.Log.LogWarning("[Gadgets] " + what + ", the game's own until it restarts: " + e); }

        // ================================================================ in the lists
        public static GadgetKind? KindOf(Entry e)
        {
            if (!On || e == null || e.prefab == null || e.sourceMod != null && !e.sourceMod.isOfficialContent) return null;
            return e.prefab.name == Prefab ? GadgetKind.C4 : e.prefab.name == M.OwnPrefab ? (GadgetKind?)GadgetKind.Claymore : null;
        }
        public static bool Is(Entry e) { return KindOf(e) != null; }
        public static string Called(string name)
        {
            if (!On || WeaponManager.instance == null || string.IsNullOrEmpty(name)) return null;
            foreach (var e in WeaponManager.instance.allWeapons) if (e != null && e.name == name) { var k = KindOf(e); return k != null ? M.Name(k.Value) : null; }
            return null;
        }
        public static Sprite Picture(Entry e) { var k = KindOf(e); return k != null ? Picture(k.Value) : null; }
        static Sprite Picture(GadgetKind k)
        {
            int i = (int)k; if (pictures[i] == null) { var t = Glyphs.Resource(k == GadgetKind.C4 ? "art.c4.png" : "art.claymore.png"); if (t != null) pictures[i] = Kit.Sprite(t); }
            return pictures[i];
        }

        // ================================================================ the models
        // A little deeper than the guns', as the binoculars': held this flat under the game's sun, olive comes out pale.
        static Material Paint { get { if (paint == null) { paint = new Material(GunKit.LoosePaint(File)) { name = "Reloaded gadgets" }; float k = 0.85f; paint.color = new Color { r = k, g = k, b = k, a = 1f }; } return paint; } }

        static Mesh Piece(float[] seat, params string[] names)
        {
            var parts = names.Select(n => new CombineInstance { mesh = GunKit.Loose(File, n, v => new Vector3(v.x * seat[0], v.y * seat[1], v.z * seat[2])), transform = Matrix4x4.Translate(new Vector3(seat[3], seat[4], seat[5])) }).ToArray();
            var m = new Mesh { name = "Reloaded " + names[0] }; m.CombineMeshes(parts, true, true); foreach (var p in parts) UnityEngine.Object.Destroy(p.mesh); return m;
        }
        static readonly float[] AsIs = { 1f, 1f, 1f, 0f, 0f, 0f };
        static Kind Of(GadgetKind g)
        {
            Kind k; if (kinds.TryGetValue(g, out k)) return k;
            var hand = M.InHand(g); var placed = M.Placed(g);
            k = g == GadgetKind.C4
                ? new Kind { Hand = Piece(hand, "c4", "c4_lamp"), Sender = Piece(AsIs, "c4_det", "c4_detlamp"), Lever = Piece(AsIs, "c4_lever"), Placed = Piece(placed, "c4"), Lamp = Piece(placed, "c4_lamp") }
                : new Kind { Hand = Piece(hand, "clay", "clay_folded"), Sender = Piece(AsIs, "clay_det"), Lever = Piece(AsIs, "clay_lever"), Placed = Piece(placed, "clay", "clay_legs") };
            return kinds[g] = k;
        }

        static void Reskin(Transform root, Kind k)
        {
            // The game's pack blinks with its second material, which ours doesn't have.
            foreach (var b in root.GetComponentsInChildren<EmissionBlink>(true)) UnityEngine.Object.DestroyImmediate(b);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = f.name.Replace("(Clone)", "").Trim(); var mesh = n == Pack ? k.Hand : n == Sender ? k.Sender : n == Lever ? k.Lever : n.StartsWith(Outside) ? k.Placed : null; if (mesh == null) continue;
                f.sharedMesh = mesh; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { Paint };
            }
        }

        static void Dress(Weapon w, Actor a, GadgetKind g)
        {
            var k = Of(g); var c = w.configuration; if (k.Round == null) k.Round = Round(g, k, c.projectilePrefab);
            Reskin(w.transform, k); w.displayName = M.Name(g); if (Picture(g) != null) w.uiSprite = Picture(g);
            Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform, k);
            c.projectilePrefab = k.Round; if (g == GadgetKind.Claymore) { c.ammo = w.ammo = M.Rounds; c.spareAmmo = w.spareAmmo = M.Spare; } w.OnProjectilePrefabChanged();
            Plugin.Log.LogInfo("[Gadgets] you: " + M.Name(g) + ", " + k.Hand.triangles.Length / 3 + " triangles, " + w.ammo + " + " + w.spareAmmo);
        }

        static GameObject Round(GadgetKind g, Kind k, GameObject from)
        {
            var go = GunKit.CopyRound(from, "Reloaded " + M.Name(g)); var p = go.GetComponent<RemoteDetonatedProjectile>(); var own = go.GetComponent<MeshRenderer>();
            if (p == null || own == null || stick == null) throw new Exception("another kind of charge: " + from.name);
            Reskin(go.transform, k); var looks = new List<Renderer> { own };
            if (k.Lamp != null)
            {
                var l = new GameObject(LampName) { layer = go.layer }; l.transform.SetParent(go.transform, false); l.AddComponent<MeshFilter>().sharedMesh = k.Lamp; var r = l.AddComponent<MeshRenderer>(); r.sharedMaterial = Paint; looks.Add(r);
            }
            p.renderers = looks.ToArray();        // the game hides these when it goes off
            if (g == GadgetKind.Claymore)
            {
                p.stickRotationOffset = Vector3.zero; var x = p.explosionConfiguration = new ExplodingProjectile.ExplosionConfiguration { force = p.explosionConfiguration.force };
                x.damage = M.Damage; x.damageRange = M.BackEnd; x.infantryDamageMultiplier = 1f; x.balanceDamage = M.Push; x.balanceRange = M.PushEnd;
                x.damageFalloff = Grenades.Falling(M.BackKill / M.BackEnd, GrenadeSpec.Soldier / M.Damage); x.balanceFalloff = Grenades.Falling(0.5f, 0.5f);
            }
            return go;
        }

        // ================================================================ putting one down
        static bool Spot(Actor a, out RaycastHit hit, out Vector3 ahead)
        {
            hit = new RaycastHit(); var cam = LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera : null; var eye = cam != null ? cam.transform : a.transform;
            ahead = Vector3.ProjectOnPlane(eye.forward, Vector3.up); if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.ProjectOnPlane(eye.up, Vector3.up); ahead.Normalize(); noStand = "";      // looking straight down, the top of the view is ahead
            foreach (float far in M.Reach)
            {
                var over = a.Position() + ahead * far; bool there = Physics.Raycast(over + Vector3.up * M.Above, Vector3.down, out hit, M.Above + M.Below, Ground, QueryTriggerInteraction.Ignore);
                bool wall = there && Physics.Linecast(a.CenterPosition(), hit.point + hit.normal * M.Stands * 2f, Ground, QueryTriggerInteraction.Ignore);
                string not = M.NoStand(there, there ? hit.normal.y : 0f, there && WaterLevel.IsInWater(hit.point), wall); if (not == null) return true;
                noStand += (noStand == "" ? "" : ", ") + far.ToString("0.0") + " m: " + not;
            }
            return false;
        }
        static string noStand;      // for the log
        static RaycastHit lastHit; static Vector3 lastAhead;      // from the press of the button: you may have walked on before it leaves the hand

        static bool Yours(Weapon w, GadgetKind g) { return w != null && w.user != null && !w.user.aiControlled && KindOf(w.weaponEntry) == g; }
        static GadgetKind? RoundOf(Projectile p) { foreach (var k in kinds) if (k.Value.Round != null && p.name.StartsWith(k.Value.Round.name)) return k.Key; return null; }

        static void Down(RemoteDetonatedProjectile p)
        {
            var g = RoundOf(p); if (g == null) return;
            if (g == GadgetKind.Claymore)
            {
                RaycastHit h; Vector3 ahead; var a = p.killCredit; if (a == null || !Spot(a, out h, out ahead)) { h = lastHit; ahead = lastAhead; }
                if (h.collider == null) { p.transform.position = h.point; p.enabled = false; } else stick.Invoke(p, new object[] { h });      // what it stood on may have just been blown up
                p.transform.position = h.point + h.normal * M.Stands; p.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, h.normal), h.normal);
            }
            var lamp = p.transform.Find(LampName); live.RemoveAll(x => x.P == null || x.Done); live.Add(new Live { K = g.Value, P = p, Lamp = lamp != null ? lamp.GetComponent<Renderer>() : null, Since = Time.time });
            var same = live.Where(x => x.K == g.Value).ToList(); if (same.Count > M.Most) { var old = same[0]; live.Remove(old); var w = old.P.sourceWeapon as RemoteDetonatorWeapon; if (w != null) w.DeregisterProjectile(old.P); UnityEngine.Object.Destroy(old.P.gameObject); }
            Plugin.Log.LogInfo("[Gadgets] " + M.Name(g.Value) + " put down" + (g == GadgetKind.Claymore ? " at " + p.transform.position.ToString("F1") + " facing " + p.transform.eulerAngles.y.ToString("0") : ""));
        }

        // ================================================================ going off
        static float Angle(Transform mine, Vector3 to) { return Vector3.Angle(Vector3.ProjectOnPlane(mine.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up)); }
        // The game's own rule: covered when both the feet and the head are out of sight.
        static bool Covered(Vector3 from, Actor a) { var head = !a.aiControlled && LocalPlayer.controller != null ? LocalPlayer.controller.fpCamera.transform.position : a.CenterPosition() + Vector3.up * 0.5f; return Physics.Linecast(from, a.Position() + Vector3.up * 0.05f, 1) && Physics.Linecast(from, head, 1); }

        static void Fan(RemoteDetonatedProjectile p, Transform mine, Vector3 from)
        {
            int hurt = 0, dead = 0; var by = p.killCredit; var who = new System.Text.StringBuilder();
            foreach (var a in ActorManager.AliveActorsInRange(from, M.End + 2f).ToArray())
            {
                if (a == null || a.dead) continue;
                var to = a.CenterPosition() - from; float off = Angle(mine, to), share = M.Share(to.magnitude, off, to.y); string spared = a.IsSeated() && a.seat.enclosed ? "inside a vehicle" : M.Spared(to.magnitude, off, to.y) ?? (Covered(from, a) ? "behind cover" : null);
                who.Append("\n[Gadgets]   " + a.name + " (team " + a.team + "): " + to.magnitude.ToString("0.0") + " m, " + off.ToString("0") + " degrees off, " + to.y.ToString("0.0") + " m up, " + (spared ?? "hit for " + (M.Damage * share).ToString("0"))); if (spared != null) continue;
                if (a.aiControlled && by != null && a.team == by.team) share *= M.Friends;
                var d = new DamageInfo(DamageInfo.DamageSourceType.Explosion, by, p.sourceWeapon) { healthDamage = M.Damage * share, balanceDamage = M.Push * share, isSplashDamage = true, point = a.CenterPosition(), direction = to.normalized, impactForce = to.normalized * p.explosionConfiguration.force * share };
                a.Damage(d); hurt++; if (a.dead) dead++;
            }
            foreach (var v in ActorManager.instance.vehicles.ToArray())
            {
                if (v == null || v.dead || !v.gameObject.activeInHierarchy || !v.IsDamagedByRating(Vehicle.ArmorRating.SmallArms)) continue;
                var at = v.rigidbody != null ? v.rigidbody.worldCenterOfMass : v.transform.position; var to = at - from; float share = M.Share(to.magnitude, Angle(mine, to), to.y); if (share <= 0f || Physics.Linecast(from, at, 1)) continue;
                v.Damage(new DamageInfo(DamageInfo.DamageSourceType.Explosion, by, p.sourceWeapon) { healthDamage = M.Soft * share, isSplashDamage = true, point = at, direction = to.normalized });
            }
            Plugin.Log.LogInfo("[Gadgets] Claymore went off: " + hurt + " hit in front, " + dead + " killed, at " + from.ToString("F1") + " facing " + mine.eulerAngles.y.ToString("0") + (who.Length == 0 ? ", nobody within " + (M.End + 2f) + " m" : "") + who);
        }

        static void Trip()
        {
            foreach (var l in live.ToArray())
            {
                if (l.Done || l.K != GadgetKind.Claymore || l.P == null || l.P.killCredit == null || Time.time - l.Since < M.Arms) continue;
                var t = l.P.transform; var from = t.position + Vector3.up * 0.1f;
                foreach (var a in ActorManager.AliveActorsInRange(from, M.TripTo + 1.5f))
                {
                    if (a == null || a.dead || a.team == l.P.killCredit.team || a.IsSeated() || a.parachuteDeployed) continue;
                    var to = a.Position() - t.position; var flat = new Vector3(to.x, 0f, to.z);
                    if (!M.Trips(Time.time - l.Since, flat.magnitude, Angle(t, to), to.y) || Covered(from, a))
                    {
                        string why = a.name + " " + (M.Ignored(flat.magnitude, Angle(t, to), to.y) ?? "behind cover"); if (why == l.Said) continue;      // once for each reason, not ten times a second
                        l.Said = why; Plugin.Log.LogInfo("[Gadgets] Claymore not tripped by " + why + ": " + flat.magnitude.ToString("0.0") + " m, " + Angle(t, to).ToString("0") + " degrees off, " + to.y.ToString("0.0") + " m up"); continue;
                    }
                    l.Tripped = true; Plugin.Log.LogInfo("[Gadgets] Claymore tripped by " + a.name + ", " + flat.magnitude.ToString("0.0") + " m"); l.P.Detonate(); break;
                }
            }
        }

        // ================================================================ every frame (GunKit.Tick)
        public static void Tick()
        {
            if (live.Count == 0 || failed) return;
            try
            {
                live.RemoveAll(l => l.P == null || l.Done);                    // gone off, or gone with its map
                foreach (var l in live)
                {
                    if (l.Lamp != null) l.Lamp.enabled = M.Lit(Time.time - l.Since);
                    // You died or changed your loadout: what lies out there listens to the firing device you have now.
                    if (l.P.sourceWeapon != null) continue;
                    var me = LocalPlayer.actor; if (me == null || me.dead || l.P.killCredit != me) continue;
                    var w = me.weapons.FirstOrDefault(x => Yours(x, l.K)) as RemoteDetonatorWeapon; if (w != null) { l.P.sourceWeapon = w; w.RegisterProjectile(l.P); }
                }
                if (Time.time >= nextTrip) { nextTrip = Time.time + 0.1f; Trip(); }
            }
            catch (Exception e) { Fail("watching", e); }
        }

        // The firing device is in your hand and something waits for it (ControlHints).
        public static bool CanSetOff { get { var a = LocalPlayer.actor; if (live.Count == 0 || a == null || a.dead || a.IsSeated()) return false; foreach (var l in live) if (!l.Done && l.P != null && l.P.sourceWeapon != null && l.P.sourceWeapon == a.activeWeapon) return true; return false; } }

        // Charges in the grenade slot: its button takes them in your hands, and again puts them away. A quick throw would leave no way to set them off.
        public static bool InGrenadeSlot(Actor a) { return ExtraSlots.GrenadeOn && a.weapons.Length > ExtraSlots.GrenadeSlot && a.weapons[ExtraSlots.GrenadeSlot] is RemoteDetonatorWeapon; }
        public static void TakeOrPutAway(Actor a) { if (a.activeWeaponSlot == ExtraSlots.GrenadeSlot) ExtraSlots.ReturnToMain(a); else ExtraSlots.RequestSwitch(ExtraSlots.GrenadeSlot); }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || __instance.aiControlled) return; var g = KindOf(entry); if (g == null) return;
                try { Dress(__result, __instance, g.Value); } catch (Exception e) { Fail("dressing", e); }
            }

            // No mine where it can't stand: say so and keep it.
            [HarmonyPrefix, HarmonyPatch(typeof(RemoteDetonatorWeapon), "Fire")]
            static bool Room(RemoteDetonatorWeapon __instance, ref bool __result)
            {
                if (failed || __instance.aiming || !Yours(__instance, GadgetKind.Claymore) || !__instance.CanFire()) return true;
                RaycastHit h; Vector3 ahead; if (Spot(__instance.user, out h, out ahead)) { lastHit = h; lastAhead = ahead; return true; }
                if (Time.time - saidAt > 1.5f) { saidAt = Time.time; Toast.Show(M.NoRoom); Plugin.Log.LogInfo("[Gadgets] Claymore kept, nowhere to stand: " + noStand); }
                __result = false; return false;
            }

            [HarmonyPostfix, HarmonyPatch(typeof(RemoteDetonatedProjectile), "StartTravelling")]
            static void Leaves(RemoteDetonatedProjectile __instance) { if (kinds.Count > 0 && !failed) try { Down(__instance); } catch (Exception e) { Fail("putting one down", e); } }

            [HarmonyPrefix, HarmonyPatch(typeof(RemoteDetonatedProjectile), "Detonate")]
            static void Before(RemoteDetonatedProjectile __instance, out Live __state)
            {
                __state = null; if (live.Count == 0 || failed || (bool)isDetonated.GetValue(__instance)) return;
                __state = live.FirstOrDefault(x => x.P == __instance); if (__state != null) __state.Done = true;
            }
            [HarmonyPostfix, HarmonyPatch(typeof(RemoteDetonatedProjectile), "Detonate")]
            static void Off(RemoteDetonatedProjectile __instance, Live __state)
            {
                if (__state == null) return;
                if (!__state.Tripped) ControlHints.Used(Hint.SetOff);
                if (__state.K == GadgetKind.Claymore) try { Fan(__instance, __instance.transform, __instance.transform.position); } catch (Exception e) { Fail("the blast", e); }
            }
        }
    }
}
