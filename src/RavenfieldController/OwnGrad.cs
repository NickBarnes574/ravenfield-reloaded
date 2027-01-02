// The enemy's rocket truck (Nick, 2 Jan 2027: BM-21 Grad, a sabotage target). Its forty tubes empty one after the other, its crew fires only when the map asks for it (Grads.Salvo), and whatever ends it while rockets are in it sets them off.
// A rocket of a salvo is a real one: it leaves its tube, flies the whole way in a high arc and bursts where it lands. Rules and numbers: VehicleRockets.cs. Our own maps only, single player.
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    // For the map plugin, which calls it through reflection: keep the names and the parameters.
    internal static class Grads
    {
        // Sends this many rockets to that place, spread over so many metres around it. Returns how many will go: 0 = no launcher, a wreck, nobody at it, yours, empty, busy, or the place is too near, too far or out of its reach.
        internal static int Salvo(Vehicle grad, Vector3 at, int rockets, float spread) { var t = grad != null ? grad.GetComponent<OwnGrad>() : null; return t != null ? t.Salvo(at, rockets, spread) : 0; }
        // Is there anything left of it that can still fire?
        internal static bool Ready(Vehicle grad) { var t = grad != null ? grad.GetComponent<OwnGrad>() : null; return t != null && t.Ready; }
    }

    internal static partial class OwnVehicles
    {
        // The turret's weapon becomes a rocket launcher: the round and the sound of the game's shoulder launcher with our rocket's look, as the mounted launchers do it (Mounts.Launches), and a muzzle in every tube.
        static void Rockets(VehicleSpec s, MountedStabilizedTurret w)
        {
            var g = s.MainGun; var x = g.Shots; var c = w.configuration; var like = GunKit.Of(RocketFrom); if (like == null) throw new Exception("no " + RocketFrom + " to take the rocket from");
            var round = GunKit.CopyRound(like.prefab.GetComponent<Weapon>().configuration.projectilePrefab, g.Name); var p = round.GetComponent<ExplodingProjectile>(); var f = round.GetComponent<MeshFilter>(); var look = round.GetComponent<MeshRenderer>();
            if (p == null || f == null || look == null) throw new Exception("another kind of rocket: " + round.name); f.sharedMesh = Piece(s, "round"); look.sharedMaterials = new[] { GunKit.LoosePaint(s.Model) };
            var q = p.configuration; q.damage = x.Damage; q.balanceDamage = x.Balance; q.impactForce = x.Push; q.speed = x.Speed; q.dropoffEnd = x.Far; q.damageDropOff = GunKit.Falling(x); q.gravityMultiplier = 1f; q.lifetime = GradModel.Flies; p.explosionConfiguration.damage = g.Blast; p.explosionConfiguration.damageRange = g.BlastRange; c.projectilePrefab = round;
            // Soldiers never pick it for what they see: they would fire all of it across the yard.
            c.effInfantry = c.effInfantryGroup = c.effUnarmored = c.effArmored = c.effAir = c.effAirFastMover = Weapon.Effectiveness.No;
            c.auto = x.Auto; c.cooldown = 60f / x.Rpm; c.ammo = x.Rounds; c.spareAmmo = x.Spare; c.reloadTime = x.Reload; c.effectiveRange = x.Reach; c.aimFov = g.AimFov; c.spread = .004f; c.casingParticles = new ParticleSystem[0];
            var shot = like.prefab.GetComponent<AudioSource>(); if (shot != null && shot.clip != null) { w.audioMode = Weapon.AudioMode.OneShot; w.fireClips = new[] { shot.clip }; } else Plugin.Log.LogWarning("[Vehicles] " + s.Name + " sounds like a cannon: " + RocketFrom + " has no sound");

            var first = c.muzzles[0]; var all = new Transform[s.Tubes.Length];
            for (int i = 0; i < all.Length; i++) { var t = i == 0 ? first : new GameObject("Reloaded tube " + i) { layer = first.gameObject.layer }.transform; t.SetParent(w.pitchTransform, false); t.localPosition = V(s.Tubes[i]); t.localRotation = Quaternion.identity; all[i] = t; }
            c.muzzles = all; w.clampNotch = new[] { new MountedStabilizedTurret.ClampYNotch { type = MountedStabilizedTurret.ClampYNotch.Type.AffectMax, bearingAngle = 0f, notchWidth = 64f, notchSlopeWidth = 14f, notchHeight = GradModel.OverCab } };      // no rocket goes into its own cab
        }
        const string RocketFrom = "SMAW";
        // What shows of the rockets in those tubes, in one piece. Zero on the launcher's axis.
        internal static Mesh Loaded(VehicleSpec s, bool[] full)
        {
            var one = Piece(s, "rocket"); if (one == null) return null; var l = new List<CombineInstance>(); for (int i = 0; i < full.Length; i++) if (full[i]) l.Add(new CombineInstance { mesh = one, transform = Matrix4x4.Translate(new Vector3(s.Tubes[i].X, s.Tubes[i].Y, 0f)) });
            var m = new Mesh { name = s.Id + " rockets" }; m.CombineMeshes(l.ToArray(), true, true); return m;
        }
        // How far its rockets reach against soldiers (Blasts).
        internal static bool ReachOf(Weapon w, out BlastReach r)
        {
            r = new BlastReach(); var m = w as MountedWeapon; if (Live.Count == 0 || m == null || m.seat == null) return false; var s = SpecOf(m.seat.vehicle); if (s == null || !s.Rockets) return false; r = new BlastReach(GradModel.KillsTo, GradModel.HurtsTo); return true;
        }
    }

    // Lives on it, beside what every car of ours does.
    internal sealed class OwnGrad : OwnCar
    {
        const int Level = 1;      // the ground and the buildings
        static readonly System.Reflection.FieldInfo looks = AccessTools.Field(typeof(MountedStabilizedTurret), "lookDirection");
        MountedStabilizedTurret w; MeshFilter load; Mesh mine; int shownLeft = -1, shownNext = -1; bool firing, blown; float yaw, pitch, emptyAt = -1f, turnsAt; bool ours, turnsMax, holdsX, holdsY, clampsX; MountedStabilizedTurret.ClampYNotch[] notch; Actor who; Vector3 speed; bool aimed;

        protected override void Awake()
        {
            base.Awake(); w = (MountedStabilizedTurret)v.seats[1].weapons[0]; var t = Mounts.Find(w.pitchTransform, "Reloaded rockets"); load = t != null ? t.GetComponent<MeshFilter>() : null; w.onSpawnProjectiles.AddListener(Left_); ActorManager.instance.OnExplosion.AddListener(Heard);
            turnsMax = w.useMaxTurnSpeed; turnsAt = w.maxTurnSpeed; holdsX = w.stabilizeX; holdsY = w.stabilizeY; clampsX = w.clampX.enabled; notch = w.clampNotch;
        }
        // The game starts a turret in the middle of its way, which would be halfway up. It stands as it drives.
        protected override void Start() { base.Start(); w.bearingTransform.localRotation = w.pitchTransform.localRotation = Quaternion.identity; looks.SetValue(w, w.pitchTransform.rotation); }
        protected override void OnDestroy() { base.OnDestroy(); if (ActorManager.instance != null) ActorManager.instance.OnExplosion.RemoveListener(Heard); if (mine != null) Destroy(mine); }

        int Left { get { return Mathf.Max(0, w.ammo); } }
        bool Bots { get { var a = v.seats[1].occupant; return a != null && !a.dead && a.aiControlled; } }
        internal bool Ready { get { return !dead && !v.dead && !blown; } }
        // No soldier fires it by himself; a salvo doesn't ask.
        internal override bool Silent(MountedWeapon x) { return Bots; }

        // ---------- a salvo ----------
        internal int Salvo(Vector3 at, int rockets, float spread)
        {
            int n = Mathf.Min(rockets, Left); if (!Ready || firing || n <= 0 || w.reloading || v.burning || !Bots) return 0; var from = w.pitchTransform.position; var to = at - from; float up = to.y; to.y = 0f; float away = to.magnitude;
            if (away < GradModel.Nearest || away > GradModel.Farthest) return 0; float turn = Vector3.SignedAngle(Flat(body.forward), to, Vector3.up); if (Mathf.Abs(turn) > s.Aside + 10f) return 0;
            float angle = GradModel.Angles[0], v0 = 0f, flies = 0f; bool found = false; foreach (float a in GradModel.Angles) if (GradModel.Throws(away, up, a, -Physics.gravity.y, out v0, out flies) && Clears(from, to, away, up, a)) { angle = a; found = true; break; } if (!found) { Plugin.Log.LogInfo("[Vehicles] " + v.name + ": a hill is in the way"); return 0; }
            StartCoroutine(Fires(at, n, spread, turn, angle)); Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + n + " rockets over " + away.ToString("0") + " m, " + angle + " degrees up, " + v0.ToString("0") + " m/s, " + flies.ToString("0") + " s on their way"); return n;
        }
        static Vector3 Flat(Vector3 d) { d.y = 0f; return d; }
        static bool Clears(Vector3 from, Vector3 to, float away, float up, float angle)
        {
            const int Steps = 24; var last = from; for (int i = 1; i < Steps; i++) { float k = i / (float)Steps; var p = from + to * k + Vector3.up * GradModel.Height(away, up, angle, k); if (i > 1 && Physics.Linecast(last, p, Level, QueryTriggerInteraction.Ignore)) return false; last = p; } return true;
        }
        IEnumerator Fires(Vector3 at, int n, float spread, float turn, float angle)
        {
            firing = true; float until = Time.time + 20f;
            while (Time.time < until && Ready && Bots && (Mathf.Abs(yaw - turn) > .2f || Mathf.Abs(pitch - angle) > .2f)) { yaw = Mathf.MoveTowards(yaw, turn, s.TurnSpeed * Time.deltaTime); pitch = Mathf.MoveTowards(pitch, angle, s.TurnSpeed * Time.deltaTime); yield return null; }
            for (int i = 0; i < n && Ready && Bots && Left > 0; i++)
            {
                var tube = w.CurrentMuzzle().position; var o = UnityEngine.Random.insideUnitCircle * spread; var goal = at + new Vector3(o.x, 0f, o.y); var to = goal - tube; float up = to.y, v0, flies; to.y = 0f;
                if (GradModel.Throws(to.magnitude, up, angle, -Physics.gravity.y, out v0, out flies)) { speed = (to.normalized * Mathf.Cos(angle * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(angle * Mathf.Deg2Rad)) * v0; aimed = true; w.Fire(w.pitchTransform.forward, true, true); aimed = false; }
                yield return new WaitForSeconds(GradModel.Between * UnityEngine.Random.Range(.85f, 1.2f));
            }
            firing = false;
        }
        // The game has just sent a rocket out at its usual speed; ours goes where the salvo wants it.
        void Left_(Projectile[] shots) { if (!aimed) return; foreach (var p in shots) if (p != null) p.velocity = speed; }

        // ---------- each frame ----------
        // While soldiers man it the game must not turn it at all. It would lift it over the cab in every Update and we would put it back in LateUpdate, and a shot that flies in between would meet a launcher 14 degrees above the one you see.
        void Hold(bool us)
        {
            if (ours == us) return; ours = us; w.useMaxTurnSpeed = us || turnsMax; w.maxTurnSpeed = us ? 0f : turnsAt; w.stabilizeX = !us && holdsX; w.stabilizeY = !us && holdsY; w.clampX.enabled = !us && clampsX; w.clampNotch = us ? new MountedStabilizedTurret.ClampYNotch[0] : notch;
        }
        void LateUpdate()
        {
            if (dead || v == null || v.dead || Time.deltaTime <= 0f) return;
            try
            {
                Hold(Bots); bool empty = v.seats[1].occupant == null;
                if (!firing && (empty || ours && v.Velocity().magnitude > 1.5f)) { yaw = Mathf.MoveTowards(yaw, 0f, s.TurnSpeed * Time.deltaTime); pitch = Mathf.MoveTowards(pitch, 0f, s.TurnSpeed * Time.deltaTime); }      // it drives with the launcher flat, and lies down again when its gunner leaves
                if (ours || empty)      // it points where we want, not at whom they see
                {
                    w.bearingTransform.localRotation = Quaternion.Euler(0f, yaw, 0f); w.pitchTransform.localRotation = Quaternion.Euler(-pitch, 0f, 0f); looks.SetValue(w, w.pitchTransform.rotation);
                    if (!ours || Left > 0 || w.reloading) emptyAt = -1f; else if (emptyAt < 0f) emptyAt = Time.time; else if (Time.time - emptyAt > GradModel.Refill) { w.InstantlyReload(); emptyAt = -1f; }
                }
                else { yaw = Mathf.DeltaAngle(0f, w.bearingTransform.localEulerAngles.y); pitch = -Mathf.DeltaAngle(0f, w.pitchTransform.localEulerAngles.x); }
                Show();
            }
            catch (Exception e) { Off(e); }
        }
        void Show()
        {
            int next = w.currentMuzzleIndex; if (load == null || Left == shownLeft && next == shownNext) return; shownLeft = Left; shownNext = next; if (mine != null) Destroy(mine); mine = OwnVehicles.Loaded(s, GradModel.Full(s.Tubes.Length, next, Left)); load.sharedMesh = mine;
        }

        // ---------- what sets its rockets off ----------
        // A hit that goes in where they are: a rocket, a shell, or enough of a .50.
        protected override void Loads(DamageInfo info) { who = info.sourceActor; v.Die(info); }
        protected override bool IsLoad(Collider c) { return c.transform.IsChildOf(w.pitchTransform); }
        internal override void Damaged(ref DamageInfo info)
        {
            if (info.sourceActor != null) who = info.sourceActor; if (dead || v.dead) return; base.Damaged(ref info);
            if (info.type == DamageInfo.DamageSourceType.StickyExplosive && !v.dead && Near(OwnVehicles.LastExplosion) <= GradModel.SetsOff) { Tell("Rockets set off", info, "Your truck: "); info.healthDamage = Mathf.Max(info.healthDamage, v.health + 1f); }      // the game ends it with this same blast
        }
        // How far that place is from the launcher.
        float Near(Vector3 at) { var c = w.pitchTransform.InverseTransformPoint(at); return (new Vector3(Mathf.Clamp(c.x, -.79f, .79f), Mathf.Clamp(c.y, 0f, .7f), Mathf.Clamp(c.z, -.38f, 2.62f)) - c).magnitude; }
        // An explosion anywhere. The game weighs one by how far it is from the truck's middle, and the launcher lies three metres behind that: a charge right beside it did next to nothing (0.85.20.613). What counts is what arrives at the launcher.
        void Heard(ExplosionInfo x)
        {
            if (dead || v == null || v.dead || blown || Left == 0 || x.configuration == null) return;
            try
            {
                float away = Near(x.point); var c = x.configuration; if (away > GradModel.SetsOff || away >= c.damageRange || !v.IsDamagedByRating(x.damageRating) || c.damage * c.damageFalloff.Evaluate(away / c.damageRange) < GradModel.Enough) return;
                if (Physics.Linecast(x.point + Vector3.up * .2f, w.pitchTransform.TransformPoint(new Vector3(0f, .4f, 1f)), Level, QueryTriggerInteraction.Ignore)) return;      // behind a wall or a rock
                var info = new DamageInfo(DamageInfo.DamageSourceType.Explosion, x.sourceActor, x.sourceWeapon) { point = x.point }; Tell("Rockets set off", info, "Your truck: "); Loads(info);
            }
            catch (Exception e) { Off(e); }
        }
        protected override void Wreck()
        {
            base.Wreck(); if (blown) return; blown = true; firing = false; StopAllCoroutines(); int left = Left; if (left > 0) StartCoroutine(Blows(left)); else Bent(false);
        }
        // All at once, then those that were thrown clear burst in the air above it.
        IEnumerator Blows(int left)
        {
            yield return new WaitForSeconds(.12f); var middle = w.pitchTransform.TransformPoint(new Vector3(0f, .4f, 1f)); float share = GradModel.LoadShare(left, s.Tubes.Length); Burst(middle, GradModel.Load * share, GradModel.LoadRange * Mathf.Lerp(.7f, 1f, share)); Bent(true); if (load != null) load.sharedMesh = null;
            Plugin.Log.LogInfo("[Vehicles] " + v.name + ": " + left + " rockets went off"); int more = Mathf.Min(6, left / 4);
            for (int i = 0; i < more; i++) { yield return new WaitForSeconds(UnityEngine.Random.Range(.25f, .9f)); var o = UnityEngine.Random.insideUnitCircle * 7f; Burst(middle + new Vector3(o.x, UnityEngine.Random.Range(6f, 16f), o.y), 60f, 4f); }
        }
        void Burst(Vector3 at, float damage, float range)
        {
            var c = new ExplodingProjectile.ExplosionConfiguration().CreateSharpFalloff(damage, range, 500f, range * 1.3f, 900f); ActorManager.Explode(who != null ? who : v.seats[1].occupant, null, at, c, Vehicle.ArmorRating.AntiTank, false);
        }
        // The launcher hangs over its broken mount.
        void Bent(bool far) { w.pitchTransform.localRotation = Quaternion.Euler(far ? -24f : -8f, 0f, far ? 9f : 3f); w.bearingTransform.localRotation *= Quaternion.Euler(0f, far ? 14f : 4f, far ? -5f : -2f); }
    }
}
