// Mines in Enhanced Spec Ops, the running part (single player; rules in MinefieldModel.cs).
//   - A mine is the native Spec Ops C4 (SpecOpsMode.c4ProjectilePrefab, for its blast, sound and splash), stuck to the ground
//     with the native RemoteDetonatedProjectile.Stick, under a mine model of our own.
//   - Anti-tank: a ground vehicle with somebody of the other side aboard drives over it. Bouncing: a soldier of the other side
//     steps on it; it clicks, jumps up and goes off about a second later. Never its own side.
//   - Yours to notice: mines close to you or a squadmate, in view, are marked; squadmates then walk around them. Binoculars
//     mark them from far away. A shot from you or any explosion that isn't its owner's within 4 m clears one.
//   - Anti-tank soldiers (yours: the squad's specialist) walk a few meters, kneel, and leave a pair.
// Exceptions stop the mines for this match (logged); mines already laid stay but do nothing.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.MinefieldModel;

namespace RavenfieldController
{
    internal static class Minefields
    {
        const int Level = 4194305;        // level geometry + terrain (native exfil mask)

        class Mine
        {
            public MineKind Kind; public int Team; public Actor By;
            public RemoteDetonatedProjectile C4; public GameObject Body; public Destructible Hull;
            public Vector3 Pos, Up; public int Line = -1;
            public bool Gone, Noticed, Tagged;
            public float SteppedAt = -1f; public string Who = "";
        }

        // One soldier on his way to lay a pair.
        class Job
        {
            public AiActorController Ai; public Actor Enemy; public MineKind Kind; public bool Mate, HadPath, OnRoad;
            public Vector3 Goal, Dest; public float[] Dir; public float Since, KneltAt = -1f, NextGoto; public int Serial;
        }

        static SpecOpsMode so;
        static int density;
        static System.Random rng;
        static bool enemyLays = true;     // SO-11: false when mines are not one of this mission's main threats (only your squad lays them)
        static bool active, warned, fieldsLaid, saidNoticed;
        static float playStart = -1f, nextSteps, nextLook, nextJobs, enemyNext, mateNext, heldSince, nearest = float.MaxValue;
        static Vector3 heldAt;
        static int roadMines, fieldMines, enemyMines, mateMines, wentOff, cleared;
        static readonly List<Mine> mines = new List<Mine>();
        static readonly List<Job> jobs = new List<Job>();
        static readonly List<ExplosionInfo> blasts = new List<ExplosionInfo>();
        static readonly Dictionary<Actor, int[]> loads = new Dictionary<Actor, int[]>();   // enemy soldiers: loads left per kind
        static readonly int[] squadLoads = new int[2];                                       // goes with the launcher, whoever has it
        static readonly Dictionary<Vehicle, Collider[]> hulls = new Dictionary<Vehicle, Collider[]>();
        static List<IList<float[]>> roads = new List<IList<float[]>>();
        static bool detonating;
        static readonly System.Reflection.MethodInfo stick = AccessTools.Method(typeof(RemoteDetonatedProjectile), "Stick");

        static float[] F(Vector3 v) { return new[] { v.x, v.y, v.z }; }
        static Vector3 V(float[] f) { return new Vector3(f[0], f[1], f[2]); }
        static float Flat(Vector3 a, Vector3 b) { return So01Director.Ground(a, b); }
        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] mines: " + s); }

        // ================================================================ a match
        public static void Reset()
        {
            foreach (var j in jobs.ToList()) End(j, null);
            foreach (var m in mines) if (m.Body != null) UnityEngine.Object.Destroy(m.Body);
            mines.Clear(); jobs.Clear(); blasts.Clear(); loads.Clear(); hulls.Clear(); roads = new List<IList<float[]>>();
            so = null; active = warned = fieldsLaid = saidNoticed = detonating = false;
            playStart = -1f; nextSteps = nextLook = nextJobs = enemyNext = mateNext = heldSince = 0f; nearest = float.MaxValue;
            roadMines = fieldMines = enemyMines = mateMines = wentOff = cleared = 0;
            squadLoads[0] = squadLoads[1] = M.SquadLoads;
        }

        // Before the road lines are laid (So04Encounters.Road).
        public static void Begin(SpecOpsMode mode, int dens, int seed, bool enemy)
        {
            if (mode.c4ProjectilePrefab == null) { So01Director.Write("  skip mines: the native Spec Ops C4 prefab is missing"); return; }
            so = mode; density = dens; enemyLays = enemy; rng = new System.Random(seed ^ 0x3114E5); active = true;
        }

        // The match these mines belong to is still on (nothing tells us when it is left).
        static bool On { get { return active && so != null && ReferenceEquals(so, GameModeBase.activeGameMode); } }

        static void Stop(string what, Exception e)
        {
            active = false;
            Log("FAILED in " + what + ", no more mines this match: " + e);
            Plugin.Log.LogWarning("[Mines] " + what + " failed, stopped: " + e.Message);
            foreach (var j in jobs.ToList()) try { End(j, null); } catch { }
            jobs.Clear();
        }

        public static void Update(SpecOpsMode mode)
        {
            if (!On || mode != so || GameManager.gameOver) return;
            try
            {
                float t = Time.time;
                if (playStart < 0f)
                {
                    if (!So01Director.Bool(so, "gameIsRunning")) return;
                    playStart = t;
                }
                var me = LocalPlayer.actor;
                if (!fieldsLaid && !ImInsertion.Riding && me != null && !me.dead && !me.parachuteDeployed && t - playStart > 1f) LayFields(me);
                if (!warned && fieldsLaid && t - playStart > 8f)
                {
                    warned = true;
                    var line = M.Warning(roadMines > 0, fieldMines > 0);
                    if (line != null) So04Encounters.Say("p advisor", line);
                }
                Blasts();
                Jumping(t);
                if (t >= nextSteps) { nextSteps = t + 0.1f; Steps(t); }
                if (t >= nextLook) { nextLook = t + 0.25f; Look(me); }
                if (t >= nextJobs) { nextJobs = t + 0.25f; Jobs(t, me); }
            }
            catch (Exception e) { Stop("update", e); }
        }

        public static string Summary()
        {
            return "mines " + mines.Count + " (roads " + roadMines + ", objectives " + fieldMines + ", enemy soldiers " + enemyMines + ", your squad " + mateMines + "), went off " + wentOff + ", cleared " + cleared
                + ", noticed " + mines.Count(m => m.Noticed) + (nearest < float.MaxValue ? ", closest you came " + nearest.ToString("0") + " m" : "");
        }

        // ================================================================ laying
        static bool Ground(Vector3 p, float above, out RaycastHit h) { return Physics.Raycast(p + Vector3.up * above, Vector3.down, out h, above + 4f, Level, QueryTriggerInteraction.Ignore); }

        // The ground a car (or a soldier) stands on there. The height we come in with is only a guess between two path points.
        static bool Floor(Vector3 p, bool car, out RaycastHit h)
        {
            h = new RaycastHit();
            Vector3 q = p; uint area;
            for (int i = 0; i < 3; i++)                        // closest in 3D: on a slope it takes the right height to find the spot itself
            {
                p.y = q.y;
                if (car ? !So08Road.Snap(p, out q, out area) : So01Director.SnapWalkable(p, out q) < 0f) return false;
            }
            if (Flat(p, q) > (car ? 1f : 4f)) return false;
            return Ground(q, 2.5f, out h) && h.normal.y > 0.7f && !WaterLevel.IsInWater(h.point);
        }

        static void Lay(MineKind kind, int team, Actor by, RaycastHit hit, int line)
        {
            var go = UnityEngine.Object.Instantiate(so.c4ProjectilePrefab, hit.point + hit.normal * 0.05f, Quaternion.LookRotation(-hit.normal));
            var c4 = go.GetComponent<RemoteDetonatedProjectile>();
            if (c4 == null || stick == null) { UnityEngine.Object.Destroy(go); throw new InvalidOperationException("the native C4 has no RemoteDetonatedProjectile.Stick"); }
            c4.killCredit = by;
            c4.StartTravelling();                              // sets the side; its own blast is weaker on that side (native)
            stick.Invoke(c4, new object[] { hit });            // and stops it right here, before it ever moves
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            if (kind == MineKind.Bouncing)
                c4.explosionConfiguration = new ExplodingProjectile.ExplosionConfiguration().CreateLinearFalloff(M.Damage, M.DamageRange, M.Balance, M.BalanceRange, M.Force);
            var body = RoleGear.Prop(M.Build(kind), "Reloaded mine " + kind, hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            var m = new Mine { Kind = kind, Team = team, By = by, C4 = c4, Body = body, Pos = hit.point, Up = hit.normal, Line = line };
            if (team != so.attackingTeam)
            {
                // Yours to shoot, like an enemy drone's hull: on layer 1 bullets hit it and the level masks don't see it.
                body.layer = 1;
                body.AddComponent<SphereCollider>().radius = 0.2f;
                var hull = m.Hull = body.AddComponent<Destructible>();
                hull.health = 20f; hull.armorDamagedBy = Vehicle.ArmorRating.SmallArms; hull.onlyTakesDamageFromPlayer = true;
                hull.activateOnDeath = new GameObject[0]; hull.disableOnDeath = new GameObject[0];
            }
            mines.Add(m);
        }

        internal static void SetRoads(List<IList<float[]>> r) { roads = r; }

        public static void LayLine(So04RoadSpot spot, int line)
        {
            if (!active) return;
            int n = 0;
            foreach (var p in So04EncounterModel.MineLine(spot))
            {
                RaycastHit h;
                if (!Floor(V(p), true, out h)) continue;
                Lay(MineKind.AntiTank, so.defendingTeam, null, h, line);
                n++;
            }
            roadMines += n;
            So01Director.Write("  laid mine line " + line + " (" + n + " of " + So04EncounterModel.MinesPerLine + " anti-tank mines) at " + spot);
        }

        static void LayFields(Actor me)
        {
            fieldsLaid = true;
            if (!enemyLays) return;
            int want = So07Threat.MineLines(So04EncounterModel.Of(M.Fields, density)), done = 0;
            if (so.activeScenarios == null) return;
            var from = me.Position();
            var clear = new List<Vector3>();                   // nothing where helicopters land or an objective vehicle stands
            foreach (var sp in ActorManager.instance.spawnPoints) if (sp != null) foreach (var lz in sp.GetAllHelicopterLandingZones()) clear.Add(lz.position);
            clear.AddRange(So02Side.StealStarts());
            foreach (var sc in so.activeScenarios.Where(x => x != null && x.spawn != null).OrderBy(x => Flat(x.spawn.transform.position, from)).ToList())
            {
                if (done >= want) break;
                int n = 0;
                foreach (var p in M.Field(F(sc.spawn.transform.position), F(from), rng))
                {
                    RaycastHit h;
                    if (Flat(V(p), from) < M.FieldFromYou || !Floor(V(p), false, out h) || Taken(h.point, 3f) || clear.Any(c => Flat(c, h.point) < M.FieldClear)) continue;
                    Lay(MineKind.Bouncing, so.defendingTeam, null, h, -1);
                    n++;
                }
                Log(n + " bouncing mines in front of " + sc.spawn.shortName + ", " + Flat(sc.spawn.transform.position, from).ToString("0") + " m from you");
                fieldMines += n;
                if (n > 0) done++;
            }
        }

        static bool Taken(Vector3 p, float within) { return mines.Any(m => !m.Gone && Flat(m.Pos, p) < within); }

        // ================================================================ going off
        // A ground vehicle with somebody of the other side aboard. The insertion's drivers know the way.
        static bool RunsOver(Vehicle v, int mineTeam)
        {
            foreach (var s in v.seats) if (s != null && s.occupant != null && !s.occupant.dead && M.SetsOff(mineTeam, s.occupant.team)) return true;
            return false;
        }
        static bool OnWheels(Vehicle v) { return v != null && !v.dead && !v.isTurret && !v.IsAircraft() && !(v is Boat) && !ImInsertion.Owns(v); }

        internal static bool Near(Vector3 p, float metres) { foreach (var m in mines) if (!m.Gone && So01Director.Ground(m.Pos, p) < metres) return true; return false; }

        internal static Collider[] Hull(Vehicle v)
        {
            Collider[] c;
            if (!hulls.TryGetValue(v, out c)) { c = v.GetComponentsInChildren<Collider>().Where(x => x != null && !x.isTrigger).ToArray(); hulls[v] = c; }
            return c;
        }

        static void Steps(float t)
        {
            if (mines.Count == 0) return;
            foreach (var m in mines)
            {
                if (m.Gone) continue;
                if (m.C4 == null) { m.Gone = true; if (m.Body != null) UnityEngine.Object.Destroy(m.Body); Log("a mine was removed by the game"); continue; }
                if (m.Hull != null && m.Hull.isDead) { cleared++; Blow(m, null, "shot by you"); continue; }
                if (m.SteppedAt >= 0f) continue;
                if (m.Kind == MineKind.AntiTank)
                {
                    foreach (var v in ActorManager.instance.vehicles)
                    {
                        if (!OnWheels(v)) continue;
                        var c = v.rigidbody != null ? v.rigidbody.worldCenterOfMass : v.transform.position;
                        if ((m.Pos - c).sqrMagnitude > 144f || !RunsOver(v, m.Team)) continue;
                        float best = float.MaxValue;
                        foreach (var col in Hull(v)) { if (col == null || !col.enabled) continue; best = Mathf.Min(best, Vector3.Distance(col.ClosestPoint(m.Pos), m.Pos)); }
                        if (best <= So04EncounterModel.MineTrigger) { Blow(m, v, "driven over"); break; }
                    }
                    continue;
                }
                foreach (var a in ActorManager.instance.actors)
                {
                    if (a == null || a.dead || !M.SetsOff(m.Team, a.team)) continue;
                    var p = a.Position();
                    if (Mathf.Abs(p.y - m.Pos.y) > M.StepHeight || Flat(p, m.Pos) > M.StepRadius || a.IsSeated() || a.parachuteDeployed) continue;
                    if (M.StepsAround(m.Noticed, a.team == so.attackingTeam, !a.aiControlled)) continue;
                    m.SteppedAt = t; m.Who = a.aiControlled ? a.name : "you";
                    Click(m.Body);
                    break;
                }
            }
        }

        // The click, the jump, the blast.
        static void Jumping(float t)
        {
            foreach (var m in mines)
            {
                if (m.Gone || m.SteppedAt < 0f || m.C4 == null) continue;
                float up = M.Rise(t - m.SteppedAt);
                if (up <= 0f) continue;
                var at = m.Pos + Vector3.up * (M.JumpHeight * up);
                if (m.Body != null) m.Body.transform.position = at;
                if (up < 1f) continue;
                m.C4.transform.position = at;
                Blow(m, null, "stepped on by " + m.Who);
            }
        }

        static void Blow(Mine m, Vehicle v, string why)
        {
            m.Gone = true;
            wentOff++;
            float before = v != null ? v.health : 0f;
            detonating = true;                         // its own blast never sets off the mines next to it
            try { if (m.C4 != null) m.C4.Detonate(); }
            finally { detonating = false; }
            if (m.Body != null) UnityEngine.Object.Destroy(m.Body);
            string dmg = "";
            if (v != null && !v.dead)
            {
                bool armored = v.armorDamagedBy == Vehicle.ArmorRating.AntiTank;
                var info = new DamageInfo(DamageInfo.DamageSourceType.StickyExplosive, m.By, null);
                info.healthDamage = So04EncounterModel.MineDamage(v.health, v.maxHealth, armored);
                v.Damage(info);
                dmg = ", " + v.name.Replace("(Clone)", "").Trim() + (armored ? " (armored)" : "") + " health " + before.ToString("0") + " -> " + (v.dead ? "destroyed" : v.health.ToString("0")) + " of " + v.maxHealth.ToString("0");
            }
            Log((m.Team == so.attackingTeam ? "one of yours" : m.Line >= 0 ? "enemy, line " + m.Line : "enemy") + " (" + m.Kind + ") " + why + dmg);
            if (m.Line >= 0) So04Encounters.MineWentOff(m.Line);
        }

        // Handled a frame later, never inside the game's own explosion.
        internal static void OnExplosion(ExplosionInfo info)
        {
            if (On && !detonating && mines.Count > 0 && blasts.Count < 32) blasts.Add(info);
        }

        static void Blasts()
        {
            if (blasts.Count == 0) return;
            var now = blasts.ToList(); blasts.Clear();
            foreach (var b in now)
                foreach (var m in mines)
                {
                    float d = Vector3.Distance(m.Pos, b.point);
                    if (m.Gone || !M.Clears(m.Team, b.sourceActor != null ? b.sourceActor.team : -1, d)) continue;
                    cleared++;
                    Blow(m, null, "set off by an explosion " + d.ToString("0.0") + " m away");
                }
        }

        static AudioClip click;
        static void Click(GameObject on)
        {
            if (on == null) return;
            if (click == null)
            {
                // Two short metallic ticks (generated, no asset).
                const int rate = 22050;
                var data = new float[rate / 5];
                for (int i = 0; i < data.Length; i++)
                {
                    float s = i / (float)rate, u = s < 0.09f ? s : s - 0.09f;
                    data[i] = Mathf.Exp(-u * 90f) * (Mathf.Sin(2f * Mathf.PI * 3100f * u) * 0.6f + Mathf.Sin(2f * Mathf.PI * 4700f * u) * 0.4f) * 0.8f;
                }
                click = AudioClip.Create("Reloaded mine click", data.Length, 1, rate, false);
                click.SetData(data, 0);
            }
            var src = on.AddComponent<AudioSource>();
            src.clip = click; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 30f; src.volume = 1f;
            src.Play();
        }

        // ================================================================ noticing
        static void Look(Actor me)
        {
            if (me == null || me.dead) return;
            var cam = LocalPlayer.controller != null ? LocalPlayer.controller.GetActiveCamera() : null;
            var at = me.CenterPosition() + Vector3.up * 0.5f;
            var v = me.IsSeated() ? me.seat.vehicle : null;
            float far = v == null ? M.SeeOnFoot : OnWheels(v) ? M.SeeDriving : 0f;
            foreach (var m in mines)
            {
                if (m.Gone || m.Team == so.attackingTeam) continue;
                float d = Vector3.Distance(at, m.Pos);
                nearest = Mathf.Min(nearest, d);
                if (m.Noticed) continue;
                var top = m.Pos + m.Up * 0.25f;
                string who = null;
                if (d <= far && cam != null && Vector3.Angle(cam.transform.forward, top - cam.transform.position) <= M.SeeAngle && Clear(at, top)) who = "you";
                else if (LocalPlayer.squad != null)
                    foreach (var ai in LocalPlayer.squad.aiMembers)
                    {
                        var a = ai != null ? ai.actor : null;
                        if (a == null || a.dead || a.IsSeated() || Vector3.Distance(a.Position(), m.Pos) > M.SeeMate || !Clear(a.CenterPosition() + Vector3.up * 0.5f, top)) continue;
                        who = a.name; break;
                    }
                if (who == null) continue;
                m.Noticed = true;
                Log(m.Kind + " mine noticed by " + who + ", " + d.ToString("0") + " m from you");
                if (saidNoticed) continue;
                saidNoticed = true;
                So04Encounters.Say("p eyes", M.Noticed);
            }
        }
        static bool Clear(Vector3 a, Vector3 b) { return !Physics.Linecast(a, b, Level, QueryTriggerInteraction.Ignore); }

        // HUD (Markers): noticed mines nearby, and at any distance the ones you marked yourself.
        internal static IEnumerable<Vector3> Marked(Vector3 from)
        {
            if (!On) yield break;
            foreach (var m in mines) if (!m.Gone && m.Noticed && (m.Tagged || Vector3.Distance(m.Pos, from) <= M.ShowRange)) yield return m.Pos;
        }
        internal static bool Any { get { if (On) foreach (var m in mines) if (!m.Gone && m.Noticed) return true; return false; } }

        // Binocular tag: the unmarked enemy mine closest to the aim line, in range and in sight.
        internal static bool Tag(Ray ray)
        {
            if (!On) return false;
            Mine found = null; float best = So04EncounterModel.MineTagAngle;
            foreach (var m in mines)
            {
                if (m.Gone || m.Tagged || m.Team == so.attackingTeam) continue;
                var d = m.Pos - ray.origin;
                float a = Vector3.Angle(ray.direction, d);
                if (d.magnitude > So04EncounterModel.MineTagRange || a >= best || !Clear(ray.origin, m.Pos + m.Up * 0.25f)) continue;
                best = a; found = m;
            }
            if (found == null) return false;
            found.Noticed = found.Tagged = true;
            return true;
        }

        // ================================================================ anti-tank soldiers
        internal static bool Busy(AiActorController ai) { if (On) foreach (var j in jobs) if (j.Ai == ai) return true; return false; }
        // He gets another order, or two soldiers trade places.
        internal static void Stop(Actor a) { foreach (var j in jobs.Where(x => x.Ai != null && x.Ai.actor == a).ToList()) End(j, "called away"); }

        static bool HasLauncher(Actor a)
        {
            foreach (var w in a.weapons)
            {
                var e = w != null ? w.weaponEntry : null;
                if (e != null && !GunKit.Light(e) && (e.type == WeaponManager.WeaponEntry.LoadoutType.AntiArmor || e.mainRole == Weapon.WeaponRole.RocketLauncher || e.mainRole == Weapon.WeaponRole.MissileLauncher)) return true;
            }
            return false;
        }

        static void Jobs(float t, Actor me)
        {
            foreach (var j in jobs.ToList()) Step(j, t);
            if (me != null && (heldSince <= 0f || Flat(me.Position(), heldAt) > M.HoldMove)) { heldAt = me.Position(); heldSince = t; }
            if (enemyLays && t >= enemyNext && !jobs.Any(j => !j.Mate) && mines.Count(m => !m.Gone && m.Team == so.defendingTeam && m.By != null) < M.EnemyMax)
                foreach (var a in ActorManager.instance.actors)
                {
                    if (a == null || a.dead || !a.aiControlled || a.team != so.defendingTeam || !HasLauncher(a)) continue;
                    int[] left;
                    if (!loads.TryGetValue(a, out left)) loads[a] = left = new[] { M.EnemyLoads, M.EnemyLoads };
                    if (Begin(a, left, t, false)) break;
                }
            if (t >= mateNext && !jobs.Any(j => j.Mate) && me != null && !me.dead && !ImInsertion.Riding)
            {
                var a = SquadRoles.Active ? SquadRoles.Holder(SquadJob.AntiTank)
                    : so.attackerActors != null ? so.attackerActors.FirstOrDefault(x => x != null && !x.dead && x.aiControlled && HasLauncher(x)) : null;
                if (a != null && a.aiControlled) Begin(a, squadLoads, t, true);
            }
        }

        static bool CanWork(Actor a, AiActorController ai, bool mate)
        {
            if (ai == null || ai.squad == null || a.dead || a.IsSeated() || a.fallenOver || a.IsSwimming() || a.IsOnLadder() || a.parachuteDeployed || a.health < M.MinHealth) return false;
            if (ai.IsEnteringVehicle() || ai.IsTakingFire()) return false;
            if (!mate) return !ai.isDefaultMovementOverridden;
            if (ai.squad != LocalPlayer.squad || SquadRoles.Busy(ai) || SquadOrders.Kind == OrderKind.Board && Time.time - SquadOrders.At < 30f) return false;
            return !ai.isDefaultMovementOverridden || SquadTactics.PostOf(a) != null;       // holding a post is a good time for it
        }

        // What his squad sees, or a vehicle he hears.
        static bool Threat(Actor a, AiActorController ai, MineKind k, out Actor enemy)
        {
            enemy = null; float best = float.MaxValue;
            foreach (var x in ai.squad.aiMembers)
            {
                var e = x != null && x.HasSpottedTarget() ? x.target : null;
                if (e == null || e.dead || !M.SetsOff(a.team, e.team)) continue;
                bool rides = e.IsSeated();
                if (k == MineKind.AntiTank ? !rides || !OnWheels(e.seat.vehicle) : rides) continue;
                float d = Flat(a.Position(), e.Position());
                if (d < best && M.Worth(k, d, false)) { best = d; enemy = e; }
            }
            if (enemy != null || k != MineKind.AntiTank) return enemy != null;
            foreach (var v in ActorManager.instance.vehicles)
            {
                if (!OnWheels(v) || v.rigidbody == null || v.rigidbody.velocity.magnitude < M.HearSpeed || !RunsOver(v, a.team)) continue;
                float d = Flat(a.Position(), v.transform.position);
                if (d >= best || !M.Worth(k, d, true)) continue;
                best = d; enemy = v.seats.First(s => s != null && s.occupant != null && !s.occupant.dead && M.SetsOff(a.team, s.occupant.team)).occupant;
            }
            return enemy != null;
        }

        static bool Begin(Actor a, int[] left, float t, bool mate)
        {
            if (left[0] + left[1] <= 0) return false;
            var ai = a.controller as AiActorController;
            if (!CanWork(a, ai, mate)) return false;
            for (int i = 0; i < 2; i++)
            {
                var k = (MineKind)i; Actor enemy;
                // Bouncing mines are for holding a place: your squad leaves none behind while you are on the move.
                if (left[i] <= 0 || mate && k == MineKind.Bouncing && t - heldSince < M.HoldSeconds || !Threat(a, ai, k, out enemy)) continue;
                float[] dir; RaycastHit h;
                var at = V(M.Spot(k, F(a.Position()), F(enemy.Position()), roads, out dir));
                if (!Floor(at, false, out h) || Taken(h.point, M.OtherMines)) continue;
                var j = new Job { Ai = ai, Enemy = enemy, Kind = k, Mate = mate, Goal = h.point, Dir = dir, Since = t, Serial = SquadOrders.Serial, HadPath = !mate && ai.HasPath(), Dest = ai.lastGotoRequest.destination };
                ai.LeaveCover();
                ai.OverrideDefaultMovement();
                ai.CancelPath(true);
                jobs.Add(j);
                Log(a.name + (mate ? " (your squad)" : " (enemy)") + " goes to lay " + k + " mines " + Flat(a.Position(), j.Goal).ToString("0") + " m away, for " + (k == MineKind.AntiTank ? "a vehicle " : "soldiers ") + Flat(a.Position(), enemy.Position()).ToString("0") + " m out");
                return true;
            }
            return false;
        }

        static void Step(Job j, float t)
        {
            var ai = j.Ai; var a = ai != null ? ai.actor : null;
            if (a == null || a.dead) { End(j, "down"); return; }
            if (j.Mate && SquadRoles.StandsStill(ai)) { jobs.Remove(j); mateNext = t + M.SoldierPause; return; }   // the drone has him now
            if (a.IsSeated() || a.fallenOver || ai.IsEnteringVehicle() || ai.squad == null) { End(j, "can't"); return; }
            if (j.Mate && (SquadOrders.Serial != j.Serial || ImInsertion.Riding)) { End(j, "new order"); return; }
            if (j.Enemy != null && !j.Enemy.dead && Flat(j.Enemy.Position(), a.Position()) < M.CloseThreat) { End(j, "the enemy is too close"); return; }
            if (j.KneltAt < 0f)
            {
                if (ai.IsTakingFire()) { End(j, "under fire"); return; }
                if (t - j.Since > M.WalkSeconds) { End(j, "took too long"); return; }
                if (Flat(a.Position(), j.Goal) > M.Arrive) { if (t >= j.NextGoto) { j.NextGoto = t + 1.5f; ai.Goto(j.Goal, true); } return; }
                ai.CancelPath(true);
                j.KneltAt = t;
                return;
            }
            if (t - j.KneltAt < M.LaySeconds) return;
            int n = 0;
            foreach (var p in M.Pair(F(j.Goal), j.Dir, j.Kind))
            {
                RaycastHit h;
                if (!Floor(V(p), false, out h)) continue;
                Lay(j.Kind, a.team, a, h, -1);
                n++;
            }
            if (n > 0)
            {
                if (j.Mate) { squadLoads[(int)j.Kind]--; mateMines += n; Toast.Show(M.Laid(a.name, j.Kind), 3f); }
                else { loads[a][(int)j.Kind]--; enemyMines += n; }
            }
            End(j, "laid " + n + " mines");
        }

        static void End(Job j, string why)
        {
            if (!jobs.Remove(j)) return;
            if (j.Mate) mateNext = Time.time + M.SoldierPause; else enemyNext = Time.time + M.EnemyPause;
            var ai = j.Ai; var a = ai != null ? ai.actor : null;
            if (why != null) Log((a != null ? a.name : "soldier") + ": " + why);
            if (a == null) return;
            if (j.Mate && !a.dead && SquadTactics.PostOf(a) != null) return;            // back to his post, SquadTactics sees to it
            if (j.Mate && !a.dead && why != null) { SquadRoles.Release(ai, null); return; }
            ai.ReleaseDefaultMovementOverride();
            if (a.dead || why == null) return;
            ai.CancelPath();
            if (j.HadPath) ai.Goto(j.Dest);                                            // on with what he was doing
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(AiActorController), "GetWantsToCrouch")]
            [HarmonyPostfix]
            static void Kneel(AiActorController __instance, ref bool __result)
            {
                if (__result || jobs.Count == 0) return;
                foreach (var j in jobs) if (j.Ai == __instance && j.KneltAt >= 0f) { __result = true; return; }
            }
        }
    }
}
