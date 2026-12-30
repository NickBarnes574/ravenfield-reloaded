// Sabotage the enemy's air defense radar (Nick 27 Dec), an optional objective. Rules and texts in SideOpsModel.cs.
//   - A small mobile radar, built here from Unity's own shapes in the dark tokens, stands beside a flag that isn't an objective,
//     guarded by that flag's garrison or by a few soldiers of its own.
//   - It is a native Destructible: rockets, grenades and fire support damage it the game's way, rifles don't. Or hold Use next
//     to it: a charge with a 20 s fuse.
//   - Destroyed: no more enemy paratroopers and attack helicopters this mission (So06Support, So01Director ask Down), the
//     one that is up leaves, and you get a strike: one more laser-guided strike when fire support is on, else a call-in.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.SideOpsModel;

namespace RavenfieldController
{
    internal static class RadarSabotage
    {
        static bool on, broken, down, guardsDone;
        static System.Random rng;
        static List<int> wanted = new List<int>(); static HashSet<int> guarded = new HashSet<int>();
        static string flag = "", last = "";
        static float nextTry, held, fuseAt, nextGuards; static bool letGo, atHand;
        static GameObject radar; static Transform dish, mast; static Renderer lamp; static Destructible health; static GameObject charge; static Renderer chargeLamp;
        static ObjectiveEntry entry;
        static readonly System.Reflection.FieldInfo hoverSeat = AccessTools.Field(typeof(FpsActorController), "useRayHoverSeat");

        static void Log(string s) { So01Director.Write("[" + So01Director.Now() + "] radar: " + s); }

        // The radar is gone: no more enemy aircraft.
        internal static bool Down { get { return down; } }
        static bool Live { get { return on && !broken && radar != null && !GameManager.gameOver; } }       // the object goes with the level

        public static void Reset()
        {
            if (radar != null) UnityEngine.Object.Destroy(radar);
            ours.RemoveWhere(d => d == null);                  // the jammers register here too
            on = broken = down = guardsDone = letGo = atHand = false; rng = null; wanted = new List<int>(); guarded = new HashSet<int>(); flag = last = "";
            nextTry = held = nextGuards = 0f; fuseAt = -1f; radar = charge = null; dish = mast = null; lamp = chargeLamp = null; health = null; entry = null;
        }

        public static void Begin(List<So01Flag> flags, So01Plan plan)
        {
            rng = new System.Random(plan.Seed ^ 0x5113);
            guarded = new HashSet<int>(plan.Posts.Select(p => p.Flag));
            wanted = M.RadarFlags(flags, guarded, rng);
            on = wanted.Count > 0;
            if (!on) { Log("none, no flag for it"); return; }
            // Before you have control nobody sees it appear.
            foreach (int i in wanted.Take(6)) if (Place(i)) return;
            on = false; Log("none, no level spot beside a flag");
        }

        static void Stop(Exception e)
        {
            broken = true; atHand = false; held = 0f;
            Log("FAILED, stopped for this match: " + e);
            Plugin.Log.LogWarning("[SideOps] radar stopped: " + e.Message);
            try { if (entry != null && !down) SideOps.Finish(entry, "Optional: The radar is off the list", false); } catch { }
        }

        static bool Place(int index)
        {
            var sp = ActorManager.instance.spawnPoints[index]; string why = "";
            for (int i = 0; i < 14; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float d = M.RadarNear + (float)rng.NextDouble() * (M.RadarFar - M.RadarNear);
                var p = sp.transform.position + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * d;
                why = SideOps.Check(ref p, false, M.RadarRing, 2f);
                if (why != null) continue;
                flag = sp.shortName; guardsDone = guarded.Contains(index);
                Build(p, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                Log("at " + flag + " " + p.ToString("F0") + ", " + d.ToString("0") + " m from the flag, " + So01Director.Ground(p, SideOps.So.attackerSpawnPosition).ToString("0") + " m from the insertion, "
                    + (guardsDone ? "guarded by the garrison" : "with its own guards"));
                return true;
            }
            So01Director.Write("  radar at " + sp.shortName + ": " + why);
            return false;
        }

        // ---------- every frame ----------
        public static void Update()
        {
            if (!on || broken || radar == null) return;
            try
            {
                float t = Time.time;
                if (entry == null)
                {
                    if (t - SideOps.PlayStart < 30f) return;
                    entry = ObjectiveUi.CreateObjective(last = M.RadarText(false, -1f, flag), radar.transform.position + Vector3.up * 2.5f);
                    So04Encounters.Say("p advisor", "They run an air defense radar at " + flag + ". Knock it out if you can: plant a charge or hit it with rockets." + (Air ? " Without it their aircraft stay home." : ""));
                }
                if (down) return;
                dish.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
                lamp.material.color = Mathf.Repeat(t, 1.6f) < 0.2f ? Theme.Danger : Theme.Background;
                if (!guardsDone && t >= nextGuards) Guards(t);
                if (fuseAt >= 0f) Fuse(t);
                Hold();
                if (health.isDead) { Gone(); return; }
                var text = M.RadarText(false, fuseAt >= 0f ? fuseAt - t : -1f, flag);
                if (text != last) entry.SetText(last = text);
            }
            catch (Exception e) { Stop(e); }
        }

        // Could enemy aircraft have come at all this mission (SO-11 picks the threats)?
        static bool Air { get { return So11Threats.Has(MainThreat.Helicopters) || So11Threats.Has(MainThreat.Paratroopers); } }

        static void Guards(float t)
        {
            nextGuards = t + 2f;
            var me = LocalPlayer.actor;
            if (me == null || me.dead) return;
            float d = So01Director.Ground(me.Position(), radar.transform.position);
            if (d > M.GuardRange || d < M.GuardClear) return;
            guardsDone = true;
            SideOps.Guard("radar guards", radar.transform.position + radar.transform.right * 4f, M.Of(M.Guards, SideOps.Density), 5f, 45f, rng);
        }

        // ---------- the charge ----------
        internal static string Prompt { get { return Live && atHand ? "Plant a charge" : null; } }

        // A seat you look at, a soldier to revive, the beacon and the game's own prompt come first.
        static bool AtHand() { return fuseAt < 0f && InHand(radar); }
        internal static bool InHand(GameObject target)      // the jammers too
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (target == null || a == null || a.dead || c == null || a.IsSeated() || !c.inputEnabled || !Wheels.CanOpen() || Plugin.WheelOpen || Kit.AnyOpen || MenuNav.MenuMode || GameManager.IsPaused() || SquadSwitch.Awkward(a)) return false;
            if (Revive.Prompt != null || Beacon.Prompt != null || hoverSeat.GetValue(c) as Seat != null || KeyboardGlyphGenerator.instance != null && !KeyboardGlyphGenerator.IsHidden()) return false;
            var feet = a.Position(); var cam = c.fpCamera.transform;
            var p = Near(target, feet + Vector3.up);
            return M.AtHand(So01Director.Ground(p, feet), p.y - feet.y - 1f, Vector3.Angle(cam.forward, target.transform.position + Vector3.up * 1.2f - cam.position));
        }

        // The nearest point of it, off any of its boxes.
        internal static Vector3 Near(GameObject target, Vector3 from) { return target.GetComponents<BoxCollider>().Select(b => b.ClosestPoint(from)).OrderBy(p => (p - from).sqrMagnitude).First(); }

        static void Hold()
        {
            bool use = SteelInput.GetButton(KB.Use);
            atHand = AtHand();
            if (!use) letGo = true;                                       // a press that began elsewhere doesn't count
            if (!atHand || !use || !letGo) { held = 0f; if (use && !atHand) letGo = false; return; }
            held += Time.deltaTime;
            if (held < M.PlantSeconds) return;
            held = 0f; letGo = false; atHand = false;
            Plugin.Rumble(0.25f, 0.1f, 60);
            Plant(LocalPlayer.actor);
        }

        // Standing, with no charge on it yet.
        internal static GameObject Open { get { return Live && !down && fuseAt < 0f ? radar : null; } }

        internal static void Plant(Actor by)
        {
            charge = ChargeOn(radar, by.Position(), out chargeLamp);
            fuseAt = Time.time + M.FuseSeconds;
            Log("charge planted by " + (by == LocalPlayer.actor ? "you" : by.name));
            So04Encounters.Say("p eyes", "Charge is set. Twenty seconds, get clear!");
        }

        // A block of explosive with a lamp on the side somebody stands at.
        internal static GameObject ChargeOn(GameObject target, Vector3 from, out Renderer blink)
        {
            var p = Near(target, from + Vector3.up); var face = (p - from).ToGround();
            var g = new GameObject("Reloaded charge"); g.transform.SetParent(target.transform, true);
            g.transform.position = p; g.transform.rotation = Quaternion.LookRotation(face.sqrMagnitude > 0.001f ? face : target.transform.forward);
            RoleGear.Prop(JammerMesh.Charge(), "Reloaded C4", Vector3.zero, Quaternion.identity).transform.SetParent(g.transform, false);
            var l = JammerMesh.ChargeLamp; blink = Part(g.transform, PrimitiveType.Sphere, new Vector3(l.X, l.Y, l.Z), Vector3.one * 0.018f, Theme.Danger, Quaternion.identity);
            return g;
        }

        static void Fuse(float t)
        {
            float left = fuseAt - t;
            if (chargeLamp != null) chargeLamp.material.color = Mathf.Repeat(left, left > 5f ? 1f : 0.3f) < (left > 5f ? 0.15f : 0.12f) ? Theme.Danger : Theme.Background;
            if (left > 0f) return;
            fuseAt = -1f;
            Detonate(charge != null ? charge.transform.position : radar.transform.position + Vector3.up, health);
        }

        internal static void Detonate(Vector3 p, Destructible target)
        {
            Blast(p);
            if (!target.isDead)
            {
                var info = new DamageInfo(DamageInfo.DamageSourceType.Explosion, LocalPlayer.actor, null);
                info.healthDamage = 99999f; info.point = p; info.direction = Vector3.up;
                target.Damage(info);
            }
        }

        static void Blast(Vector3 p)
        {
            ActorManager.CreateExplosionEffect(p, Vector3.up, 2.5f);
            var x = new ExplodingProjectile.ExplosionConfiguration().CreateSharpFalloff(M.BlastDamage, M.BlastRange, 400f, M.BlastRange * 1.3f, 900f);
            x.infantryDamageMultiplier = 1f;
            ActorManager.Explode(LocalPlayer.actor, null, p + Vector3.up * 0.3f, x, Vehicle.ArmorRating.AntiTank, false);
        }

        internal static void DrawGui()
        {
            if (!Live || held <= 0f) return;
            ImguiKit.HoldHint(GamePrompt.Spec(GamePromptKind.Single, "Use", null, Hud.KeyFor(KB.Use)), "Planting the charge", held / M.PlantSeconds);
        }

        // ---------- destroyed ----------
        static void Gone()
        {
            down = true; atHand = false; held = 0f; fuseAt = -1f;
            if (charge != null) UnityEngine.Object.Destroy(charge);
            var top = mast.position;
            ActorManager.CreateExplosionEffect(top, Vector3.up, 1.5f);
            // The mast lies over the trailer, everything is burnt.
            mast.localRotation = Quaternion.Euler(74f, 25f, 0f);
            foreach (var r in radar.GetComponentsInChildren<Renderer>()) r.material.color = Color.Lerp(r.material.color, Theme.Background, 0.85f);
            var from = SideOps.AnyAircraft(SideOps.So.defendingTeam, rng);
            SideOps.Burn(from, radar.transform, radar.transform.position + Vector3.up * 1.2f);
            SideOps.Finish(entry, last = M.RadarText(true, -1f, flag), true);
            Log("destroyed; enemy aircraft " + (Air ? "grounded for the rest of the mission" : "weren't part of this mission"));
            So04Encounters.Say("p advisor", M.RadarNews(Air));
            if (SideOps.Exfil) return;
            if (FireSupport.GiveStrike()) Toast.Show("Reward ready: one more laser-guided strike", 4.5f);
            else So02Rewards.Grant("radar", 1, 1);
        }

        public static string Summary() { return radar != null ? "; radar at " + flag + " " + (broken ? "BROKEN" : down ? "destroyed" : "standing") : ""; }

        // ================================================================ the model
        // A two-wheeled trailer with an equipment box, a generator, a mast and a turning dish, about 4.6 m high.
        static void Build(Vector3 at, Quaternion turn)
        {
            radar = new GameObject("Reloaded radar"); radar.SetActive(false);
            try
            {
                var t = radar.transform; t.position = at; t.rotation = turn;
                var no = Quaternion.identity; var flat = Quaternion.Euler(0f, 0f, 90f);
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 0.16f, 3.4f), Theme.Background, no);           // frame
                Part(t, PrimitiveType.Cube, new Vector3(0f, 1.25f, -0.55f), new Vector3(1.7f, 1.1f, 1.9f), Theme.Surface, no);            // equipment box
                Part(t, PrimitiveType.Cube, new Vector3(0f, 1.0f, 1.1f), new Vector3(1.2f, 0.6f, 0.8f), Theme.Interactive, no);          // generator
                Part(t, PrimitiveType.Cube, new Vector3(0f, 1.25f, -1.52f), new Vector3(1.2f, 0.7f, 0.05f), Theme.Interactive, no);      // door
                foreach (int s in new[] { -1, 1 })
                {
                    Part(t, PrimitiveType.Cylinder, new Vector3(s * 1.05f, 0.42f, 0f), new Vector3(0.84f, 0.12f, 0.84f), Theme.Background, flat);   // wheel
                    foreach (int z in new[] { -1, 1 }) Part(t, PrimitiveType.Cylinder, new Vector3(s * 0.85f, 0.3f, z * 1.55f), new Vector3(0.09f, 0.32f, 0.09f), Theme.Interactive, no);   // jack
                }
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.6f, 2.1f), new Vector3(0.12f, 0.12f, 1f), Theme.Background, no);           // drawbar

                mast = Node(t, new Vector3(0f, 1.8f, -0.55f));
                Part(mast, PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), new Vector3(0.2f, 0.75f, 0.2f), Theme.Interactive, no);
                lamp = Part(mast, PrimitiveType.Sphere, new Vector3(0.18f, 1.45f, 0f), Vector3.one * 0.1f, Theme.Danger, no);
                dish = Node(mast, new Vector3(0f, 1.55f, 0f));
                Part(dish, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.35f, 0.3f, 0.35f), Theme.Surface, no);
                // A curved reflector out of seven slats, and the feed horn in front of it.
                for (int i = -3; i <= 3; i++)
                {
                    float a = i * 13f;
                    Part(dish, PrimitiveType.Cube, new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 1.9f, 0.6f, 1.9f - Mathf.Cos(a * Mathf.Deg2Rad) * 1.9f - 0.15f), new Vector3(0.45f, 1.15f - Mathf.Abs(i) * 0.1f, 0.06f), Theme.InteractiveDisabled, Quaternion.Euler(-8f, -a, 0f));
                }
                Part(dish, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.55f), new Vector3(0.06f, 0.06f, 1.1f), Theme.Interactive, Quaternion.Euler(-18f, 0f, 0f));
                Part(dish, PrimitiveType.Cube, new Vector3(0f, 0.5f, 1.1f), new Vector3(0.2f, 0.16f, 0.2f), Theme.Surface, no);

                var body = radar.AddComponent<BoxCollider>(); body.center = new Vector3(0f, 1f, 0f); body.size = new Vector3(2.1f, 1.7f, 3.5f);
                var high = radar.AddComponent<BoxCollider>(); high.center = new Vector3(0f, 3.4f, -0.55f); high.size = new Vector3(1.6f, 2f, 1.6f);
                health = Armor(radar, M.RadarHealth, M.HeavyShare, M.TankShare);
                radar.SetActive(true);
            }
            catch { UnityEngine.Object.Destroy(radar); radar = null; throw; }
        }

        // The game's own breakable object: rockets, grenades and fire support hurt it, rifles don't.
        static readonly HashSet<Destructible> ours = new HashSet<Destructible>();
        internal static bool Ours(Destructible d) { return ours.Contains(d); }
        internal static Destructible Armor(GameObject g, float hp, float heavy, float tank)
        {
            var d = g.AddComponent<Destructible>(); d.health = hp; d.armorDamagedBy = Vehicle.ArmorRating.HeavyArms; d.heavyArmsMultiplier = heavy; d.antiTankMultiplier = tank;
            d.takeSplashDamage = true; d.showHitIndicator = true; d.activateOnDeath = new GameObject[0]; d.disableOnDeath = new GameObject[0];
            ours.Add(d); return d;
        }

        internal static Transform Node(Transform on, Vector3 at) { var g = new GameObject("part"); g.transform.SetParent(on, false); g.transform.localPosition = at; return g.transform; }

        internal static Renderer Part(Transform on, PrimitiveType t, Vector3 at, Vector3 size, Color c, Quaternion turn)
        {
            var g = GameObject.CreatePrimitive(t);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(on, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = turn;
            var r = g.GetComponent<Renderer>(); r.material.color = c;
            return r;
        }

        // Use is held for the charge: not for a ladder that happens to be near.
        internal static class Patches
        {
            [HarmonyPatch(typeof(FpsActorController), "UseButtonHeld")]
            [HarmonyPrefix]
            static bool Use() { return !(Live && atHand); }
        }
    }
}
