// Larger blasts for rockets, missiles, shells and bombs; the numbers are in BlastModel.cs.
//   - The explosion itself (ExplosionConfiguration) is never changed: our maps' breakable houses, drones, the explosion looks
//     and Workshop scripts read it. Damage is raised per target instead: the game's own hits in the Damage prefixes, targets
//     past the game's reach afterwards. Nobody is hit twice.
//   - Only soldiers and light vehicles (BlastModel.Light). Tanks and other armor, you, your squad and the shooter's own side get
//     exactly what the game gives them. Walls and hills still protect.
//   - Only rounds from a real weapon: fire support, mortar, drones and mines have their own numbers. Hand grenades and C4 too.
//   - Off in co-op: how the two computers share the damage of a round has not been tried with this.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Blasts
    {
        internal sealed class Blast { public ExplosionInfo Info; public BlastReach Reach; public int Team, Hurt, Dead; }

        static readonly HashSet<string> named = new HashSet<string>();
        static ExplodingProjectile round;      // the round going off right now
        static Blast now;                      // and its blast; null while a burning vehicle explodes inside it
        static int lines;
        static bool failed;

        static void Stop(Exception e) { failed = true; now = null; round = null; Plugin.Log.LogError("[Blast] stopped: " + e); }

        static Blast Start(ExplosionInfo info)
        {
            var p = round; round = null;      // one round, one blast
            var c = info.configuration; var w = info.sourceWeapon;
            if (p == null || c == null || w == null || info.sourceActor == null || !ReferenceEquals(p.explosionConfiguration, c)) return null;
            if (CoopBridge.Present && CoopBridge.Active) return null;
            string type = p is RemoteDetonatedProjectile ? "RemoteDetonatedProjectile" : p is TargetSeekingMissile ? "TargetSeekingMissile" : p is WireGuidedMissile ? "WireGuidedMissile" : p is Rocket ? "Rocket" : p.GetType().Name;
            var kind = FxRecipes.WeaponKind(type, w.name, c.damageRange);
            bool flies = ShotPathModel.KindOf(type, w.name, c.damageRange, p.configuration.speed) != SwayKind.None;
            var r = BlastModel.For(kind, flies, c.damage, c.damageRange, w.configuration.auto, w.configuration.cooldown); BlastReach own; if (GunKit.ReachOf(w, out own) || Mounts.ReachOf(w, out own) || OwnVehicles.ReachOf(w, out own)) r = own;      // our own rockets for soldiers
            if (named.Add(w.name))
                Plugin.Log.LogInfo("[Blast] " + w.name + " (" + type + ", " + kind + "): the game's own " + c.damage + " over " + c.damageRange + " m, x" + c.infantryDamageMultiplier + " on soldiers, at 1/2/4 m " + Own(c, 1f) + "/" + Own(c, 2f) + "/" + Own(c, 4f)
                    + (r.Any ? "; now kills to " + r.Kill + " m, hurts to " + r.End + " m" : "; left as it is"));
            return r.Any ? new Blast { Info = info, Reach = r, Team = info.sourceActor.team } : null;
        }
        static string Own(ExplodingProjectile.ExplosionConfiguration c, float at) { return (c.damage * c.infantryDamageMultiplier * c.damageFalloff.Evaluate(Mathf.Clamp01(at / c.damageRange))).ToString("0"); }

        // You, your squad and the shooter's side keep the game's own damage.
        static bool Spared(Actor a, int team)
        {
            if (a == null) return false;
            if (!a.aiControlled || a.team == team) return true;
            var squad = LocalPlayer.controller != null ? LocalPlayer.controller.playerSquad : null; var ai = a.controller as AiActorController;
            return squad != null && ai != null && ai.squad == squad;
        }
        static bool Soft(Vehicle v, int team)
        {
            if (v.dead || !v.gameObject.activeInHierarchy) return false;
            bool open = v.seats.Count > 0 && v.seats[0] != null && !v.seats[0].enclosed; var ours = OwnVehicles.SpecOf(v); if (ours != null && ours.OpenTurret) open = false;      // armor, though its gunner sits in the open
            if (!BlastModel.Light(v.IsDamagedByRating(Vehicle.ArmorRating.SmallArms), v.IsDamagedByRating(Vehicle.ArmorRating.HeavyArms), open)) return false;
            foreach (var s in v.seats) if (s != null && s.IsOccupied() && Spared(s.occupant, team)) return false;
            return true;
        }

        // The game's own rule: a soldier is covered when both the feet and the head are out of sight.
        static bool Covered(Vector3 from, Actor a)
        {
            return Physics.Linecast(from, a.Position() + new Vector3(0f, .05f, 0f), 1) && Physics.Linecast(from, a.CenterPosition() + new Vector3(0f, .5f, 0f), 1);
        }

        static void Raise(Blast b, Actor a, ref DamageInfo d)
        {
            if (a.dead || Spared(a, b.Team) || a.IsSeated() && a.seat.enclosed) return;      // behind armor the game lets no blast through
            var way = a.CenterPosition() - b.Info.point; float at = way.magnitude, want = BlastModel.Damage(b.Reach, at);
            if (want <= 0f || want <= d.healthDamage || Covered(b.Info.point, a)) return;
            float share = BlastModel.Share(b.Reach, at);
            d.healthDamage = want; d.balanceDamage = Mathf.Max(d.balanceDamage, BlastModel.Push * share);
            var push = way.normalized * b.Info.configuration.force * share;
            if (push.sqrMagnitude > d.impactForce.sqrMagnitude) d.impactForce = push;
            b.Hurt++; if (want >= a.health) b.Dead++;
        }

        static void Raise(Blast b, Vehicle v, ref DamageInfo d)
        {
            if (!Soft(v, b.Team)) return;
            var at = v.transform.position;
            float want = b.Info.configuration.damage * v.GetDamageMultiplier(b.Info.damageRating) * BlastModel.Share(b.Reach, Vector3.Distance(at, b.Info.point));
            if (want > d.healthDamage && !Physics.Linecast(b.Info.point, at, 1)) d.healthDamage = want;
        }

        static DamageInfo Fresh(Blast b, Vector3 at)
        {
            var d = new DamageInfo(DamageInfo.DamageSourceType.Explosion, b.Info.sourceActor, b.Info.sourceWeapon);
            d.isSplashDamage = true; d.point = at; d.direction = (at - b.Info.point).normalized;
            return d;
        }

        // Those the game left out because they stand past its own reach. now is null here, so the prefixes stay out of it.
        static bool Farther(Blast b)
        {
            bool hit = false; var c = b.Info.configuration; float own = Mathf.Max(c.damageRange, c.balanceRange);
            if (b.Reach.End > own)
                foreach (var a in ActorManager.AliveActorsInRange(b.Info.point, b.Reach.End + 2f))
                {
                    if (Vector3.Distance(a.CenterPosition(), b.Info.point) <= own) continue;
                    var d = Fresh(b, a.CenterPosition()); Raise(b, a, ref d);
                    if (d.healthDamage > 0f) hit |= a.Damage(d);
                }
            if (b.Reach.End > c.damageRange)
                foreach (var v in ActorManager.instance.vehicles.ToArray())
                {
                    if (v == null) continue;
                    float at = Vector3.Distance(v.transform.position, b.Info.point);
                    if (at < c.damageRange || at >= b.Reach.End || !v.IsDamagedByRating(b.Info.damageRating)) continue;
                    var d = Fresh(b, v.transform.position); Raise(b, v, ref d);
                    if (d.healthDamage > 0f) { v.Damage(d); hit = true; }
                }
            return hit;
        }

        static bool Mine(DamageInfo d) { return d.type == DamageInfo.DamageSourceType.Explosion && d.isSplashDamage && d.sourceActor == now.Info.sourceActor; }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPrefix]
            static void Going(ExplodingProjectile __instance) { round = failed ? null : __instance; }

            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPostfix]
            static void Gone() { round = null; }

            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.Explode), new[] { typeof(ExplosionInfo), typeof(bool) })]
            [HarmonyPrefix]
            static void Before(ExplosionInfo info, out Blast __state)
            {
                __state = now; now = null;
                if (!failed) try { now = Start(info); } catch (Exception e) { Stop(e); }
            }

            [HarmonyPatch(typeof(ActorManager), nameof(ActorManager.Explode), new[] { typeof(ExplosionInfo), typeof(bool) })]
            [HarmonyPostfix]
            static void After(Blast __state, ref bool __result)
            {
                var b = now; now = null;
                if (b != null && !failed)
                    try
                    {
                        if (Farther(b)) __result = true;
                        if (b.Hurt > 0 && b.Info.sourceActor == LocalPlayer.actor && lines++ < 80) Plugin.Log.LogInfo("[Blast] your " + b.Info.sourceWeapon.name + ": stronger on " + b.Hurt + " soldiers, deadly for " + b.Dead);
                    }
                    catch (Exception e) { Stop(e); }
                now = failed ? null : __state;
            }

            // First, so that everyone else who looks at the damage sees the final number.
            [HarmonyPatch(typeof(Actor), nameof(Actor.Damage))]
            [HarmonyPrefix, HarmonyPriority(Priority.First + 100)]
            static void Soldier(Actor __instance, ref DamageInfo info) { if (now == null || !Mine(info)) return; try { Raise(now, __instance, ref info); } catch (Exception e) { Stop(e); } }

            [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.Damage))]
            [HarmonyPrefix, HarmonyPriority(Priority.First + 100)]
            static void Car(Vehicle __instance, ref DamageInfo info) { if (now == null || !Mine(info)) return; try { Raise(now, __instance, ref info); } catch (Exception e) { Stop(e); } }
        }
    }
}
