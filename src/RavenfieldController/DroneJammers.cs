// Drone jammers (rules, numbers and texts: JammerModel.cs). Single-player Spec Ops, Native and Enhanced, only when you have
// drones and "Drone jammers" is on. They stand from the start of the mission, so the squad screen can already name them.
//   - So05Drones asks Units() for the link and WayOut() for where a drone without one flies.
//   - A jammer is a native Destructible: rockets, grenades and fire support damage it the game's way, rifles don't.
//   - Our own maps have their own objectives: they put jammers down with Add().
// A failure removes them for this match: your drones then work everywhere.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using D = RavenfieldController.DemolitionModel;
using M = RavenfieldController.JammerModel;

namespace RavenfieldController
{
    internal static class DroneJammers
    {
        internal class Jammer
        {
            public string Place = "", Last = ""; public float Reach, Fuse = -1f; public JammerEnd State;
            public GameObject Go, Charge; public Transform Mast; public Renderer Lamp, ChargeLamp; public Destructible Health; public ObjectiveEntry Line;
            public bool Live { get { return Go != null && State == JammerEnd.Standing; } }
        }

        const float LookFor = 30f, Tell = 20f;          // seconds
        static readonly List<Jammer> all = new List<Jammer>();
        static SpecOpsMode match; static bool on, broken, placed, told, letGo; static float since, held, playStart = -1f; static Jammer hand;

        static void Log(string s) { Plugin.Log.LogInfo("[Jammer] " + s); So01Director.Write("[" + So01Director.Now() + "] jammer: " + s); }
        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }

        // ---------------------------------------------------------------- what others ask
        internal static IEnumerable<Jammer> Standing { get { return all.Where(j => j.Live); } }
        static List<string> Places { get { return Standing.Select(j => j.Place).ToList(); } }
        // Squad screen: "Drone jammers at ALPHA and BRAVO", "" = none.
        internal static string Brief { get { return M.Brief(Places); } }

        static Jammer Strongest(Vector3 p, out float units)
        {
            Jammer best = null; units = 0f;
            foreach (var j in all) if (j.Live) { float u = M.Units(So01Director.Ground(p, j.Go.transform.position), j.Reach); if (u > units) { units = u; best = j; } }
            return best;
        }
        // In the drone's signal units, 0 = no jammer near.
        internal static float Units(Vector3 p) { float u; Strongest(p, out u); return u; }
        internal static bool Lost(Vector3 p) { return Units(p) >= So05DroneModel.SignalLost; }
        // Straight away from the jammer.
        internal static Vector3 WayOut(Vector3 p)
        {
            float u; var j = Strongest(p, out u); if (j == null) return p;
            var away = (p - j.Go.transform.position).ToGround(); if (away.sqrMagnitude < 1f) away = Vector3.forward;
            return p + away.normalized * 40f;
        }

        // ---------------------------------------------------------------- the match
        static void Reset()
        {
            foreach (var j in all) if (j.Go != null) UnityEngine.Object.Destroy(j.Go);
            all.Clear(); match = null; on = broken = placed = told = letGo = false; held = 0f; hand = null; playStart = -1f;
        }

        // Every frame from Plugin.Update, before the drones.
        public static void Tick(SpecOpsMode now)
        {
            if (!ReferenceEquals(now, match))
            {
                Reset(); match = now; if (now == null) return;
                since = Time.time; on = So05Drones.JammersOn && !Coop && !GameManager.IsSpectating();
            }
            if (match == null || !on || broken || GameManager.gameOver) return;
            try
            {
                if (!placed) Place();
                if (all.Count == 0) return;
                if (playStart < 0f) { if (!So01Director.Bool(match, "gameIsRunning")) return; playStart = Time.time; }
                if (!told && Time.time - playStart > Tell && !ImInsertion.Riding) Announce();
                foreach (var j in all) if (j.Live) Step(j);
                Hold();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Jammer] stopped for this match: " + e); Log("FAILED, removed: " + e.Message);
                foreach (var j in all) { try { if (j.Live && j.Line != null) SideOps.Finish(j.Line, "Optional: The jammer is off the list", false); } catch { } if (j.Go != null) UnityEngine.Object.Destroy(j.Go); }
                all.Clear(); hand = null; broken = true;
            }
        }

        // The objectives are there once the game has started the mode.
        static void Place()
        {
            var goals = match.activeScenarios != null ? match.activeScenarios.Where(x => x != null && x.spawn != null).Select(x => x.spawn).Distinct().ToList() : new List<SpawnPoint>();
            if (goals.Count == 0) { if (Time.time - since > LookFor) { placed = true; if (all.Count == 0) Log("none, no objectives to stand at"); } return; }
            placed = true;
            int density = So01Director.EnhancedDensity; var rng = new System.Random(Environment.TickCount);
            var at = goals.Select(g => new[] { g.transform.position.x, g.transform.position.z }).ToList();
            var reach = goals.Select(g => M.Reach(So01Director.Ground(g.transform.position, match.attackerSpawnPosition))).ToList();
            var got = M.Choose(at, reach, M.Wanted(density), M.KeepOpen(density), rng);
            foreach (int i in got)
            {
                Vector3 p; string why;
                if (Spot(goals[i].transform.position, rng, out p, out why)) Add(p, reach[i], goals[i].shortName);
                else Log("none at " + goals[i].shortName + ": " + why);
            }
            if (got.Count == 0) Log("none, every one would leave no objective open to drones (" + goals.Count + " objectives)");
        }

        static bool Spot(Vector3 goal, System.Random rng, out Vector3 p, out string why)
        {
            p = goal; why = "";
            for (int i = 0; i < 24; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float d = M.Near + (float)rng.NextDouble() * (M.Far - M.Near);
                Vector3 q; RaycastHit hit; var want = goal + new Vector3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * d;
                float gap = So01Director.SnapWalkable(want, out q); if (gap >= 0f && So01Director.Ground(want, q) <= 12f) { gap = 0f; p = q; } else p = want;
                if (SideOps.Drop(p, 1.5f, 4f, out hit)) p = hit.point; else gap = -1f;
                float roof = SideOps.Drop(p, 60f, 1f, out hit) ? hit.point.y - p.y : 0f, slope = 0f;
                for (int k = 0; k < 8; k++)
                {
                    float b = k / 8f * 2f * Mathf.PI;
                    slope = SideOps.Drop(p + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * M.Ring, 3f, 4f, out hit) ? Mathf.Max(slope, Mathf.Abs(hit.point.y - p.y)) : 99f;
                }
                bool clear = !Physics.CheckSphere(p + Vector3.up * (M.Room + 0.8f), M.Room, SideOps.Solid | SideOps.Level, QueryTriggerInteraction.Ignore);
                why = M.SpotProblem(gap, WaterLevel.IsInWater(p + Vector3.up * 0.3f), roof, slope, clear);
                if (why == null) return true;
            }
            return false;
        }

        // Also for our own maps (Mountain Base), once the match is running. False = this match has no jammers.
        public static bool Add(Vector3 at, float reach, string place)
        {
            if (match == null || !on || broken) return false;
            var j = new Jammer { Place = place, Reach = reach }; Build(j, at, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f)); all.Add(j);
            Log("at " + place + " " + at.ToString("F0") + ", no drones within " + reach.ToString("0") + " m, " + So01Director.Ground(at, match.attackerSpawnPosition).ToString("0") + " m from the insertion");
            return true;
        }

        // Without a drone operator nobody misses the signal: no lines, no call.
        static void Announce()
        {
            told = true; if (SquadPlan.LeftBehind(SquadJob.Drone) || !Standing.Any()) return;
            foreach (var j in Standing) j.Line = ObjectiveUi.CreateObjective(j.Last = M.Text(j.State, -1f, j.Place), j.Go.transform.position + Vector3.up * 2.2f);
            So05Drones.Say("p advisor", M.Radio(Places, SquadRoles.Holder(SquadJob.Demolition) != null));
        }

        // ---------------------------------------------------------------- every frame
        static void Step(Jammer j)
        {
            float t = Time.time;
            j.Lamp.material.color = Mathf.Repeat(t, 1.1f) < 0.55f ? Theme.Danger : Theme.Background;
            if (j.Fuse >= 0f)
            {
                float left = j.Fuse - t;
                if (j.ChargeLamp != null) j.ChargeLamp.material.color = Mathf.Repeat(left, left > 5f ? 1f : 0.3f) < 0.14f ? Theme.Danger : Theme.Background;
                if (left <= 0f) RadarSabotage.Detonate(j.Charge != null ? j.Charge.transform.position : j.Go.transform.position + Vector3.up, j.Health);
            }
            if (j.Health.isDead) { Gone(j); return; }
            if (j.Line == null) return;
            var text = M.Text(j.State, j.Fuse >= 0f ? j.Fuse - t : -1f, j.Place); if (text != j.Last) j.Line.SetText(j.Last = text);
        }

        static void Finish(Jammer j, JammerEnd end)
        {
            j.State = end; j.Fuse = -1f; if (hand == j) hand = null; held = 0f; j.Lamp.material.color = Theme.Background;
            SideOps.Finish(j.Line, M.Text(end, -1f, j.Place), true);
            Log(j.Place + (end == JammerEnd.Cut ? " switched off by hand" : " destroyed")); Toast.Show("Drones can fly at " + j.Place + " now", 3.5f);
        }

        static void Gone(Jammer j)
        {
            var at = j.Go.transform.position; if (j.Charge != null) UnityEngine.Object.Destroy(j.Charge);
            ActorManager.CreateExplosionEffect(j.Mast.position + Vector3.up, Vector3.up, M.BlastScale);
            j.Mast.localRotation = Quaternion.Euler(68f, 20f, 0f);
            foreach (var r in j.Go.GetComponentsInChildren<Renderer>()) r.material.color = Color.Lerp(r.material.color, Theme.Background, 0.85f);
            SideOps.Burn(match.exfilHelicopterPrefab, j.Go.transform, at + Vector3.up * 0.8f);
            Finish(j, JammerEnd.Destroyed);
            ImAwareness.Glimpse(at);                      // they come and look; cut cables nobody hears
        }

        // ---------------------------------------------------------------- at the jammer
        internal static string Prompt { get { return hand != null && hand.Live ? M.Prompt(C4, Demolition.Left) : null; } }
        static bool C4 { get { return Demolition.InHand; } }

        static void Hold()
        {
            bool use = SteelInput.GetButton(KB.Use);
            hand = all.FirstOrDefault(j => j.Live && j.Fuse < 0f && RadarSabotage.InHand(j.Go));
            if (!use) letGo = true;                          // a press that began elsewhere doesn't count
            if (hand == null || !use || !letGo) { held = 0f; if (use && hand == null) letGo = false; return; }
            held += Time.deltaTime; bool c4 = C4;
            if (held < (c4 ? M.C4Seconds : M.CutSeconds)) return;
            held = 0f; letGo = false; var j2 = hand; hand = null; Plugin.Rumble(0.25f, 0.1f, 60);
            if (c4) Plant(j2, LocalPlayer.actor); else { Finish(j2, JammerEnd.Cut); So05Drones.Say("p eyes", "The jammer is dead, and nobody heard a thing."); }
        }

        internal static void Plant(Jammer j, Actor by)
        {
            if (!j.Live || j.Fuse >= 0f || !Demolition.Take()) return;
            j.Charge = RadarSabotage.ChargeOn(j.Go, by.Position(), out j.ChargeLamp); j.Fuse = Time.time + M.FuseSeconds;
            Log("C4 planted at " + j.Place + " by " + (by == LocalPlayer.actor ? "you" : by.name) + ", " + Demolition.Left + " left");
            So05Drones.Say("p eyes", "C4 is set. " + M.FuseSeconds.ToString("0") + " seconds, get clear!");
        }

        internal static void DrawGui()
        {
            if (hand == null || held <= 0f) return; bool c4 = C4;
            ImguiKit.HoldHint(GamePrompt.Spec(GamePromptKind.Single, "Use", null, Hud.KeyFor(KB.Use)), M.Holding(c4), held / (c4 ? M.C4Seconds : M.CutSeconds));
        }

        // ---------------------------------------------------------------- the model
        // A case on short legs with a generator beside it and a mast with four flat antennas, about 3.4 m high.
        static void Build(Jammer j, Vector3 at, Quaternion turn)
        {
            var go = new GameObject("Reloaded jammer"); go.SetActive(false);
            try
            {
                var t = go.transform; t.position = at; t.rotation = turn; var no = Quaternion.identity; Func<Transform, PrimitiveType, Vector3, Vector3, Color, Quaternion, Renderer> part = RadarSabotage.Part;
                part(t, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(1.1f, 0.8f, 0.7f), Theme.Surface, no);                 // case
                part(t, PrimitiveType.Cube, new Vector3(0f, 1.04f, 0f), new Vector3(1.16f, 0.06f, 0.76f), Theme.Background, no);            // lid
                part(t, PrimitiveType.Cube, new Vector3(0f, 0.66f, 0.36f), new Vector3(0.8f, 0.5f, 0.03f), Theme.Interactive, no);          // panel
                for (int i = -1; i <= 1; i++) part(t, PrimitiveType.Cube, new Vector3(i * 0.24f, 0.72f, 0.38f), new Vector3(0.16f, 0.05f, 0.02f), Theme.Background, no);
                foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) part(t, PrimitiveType.Cylinder, new Vector3(x * 0.46f, 0.12f, z * 0.26f), new Vector3(0.07f, 0.12f, 0.07f), Theme.Interactive, no);
                part(t, PrimitiveType.Cube, new Vector3(1.05f, 0.32f, 0f), new Vector3(0.6f, 0.5f, 0.5f), Theme.Interactive, no);           // generator
                part(t, PrimitiveType.Cylinder, new Vector3(1.25f, 0.68f, 0.12f), new Vector3(0.07f, 0.12f, 0.07f), Theme.Background, no);
                part(t, PrimitiveType.Cylinder, new Vector3(0.66f, 0.3f, 0.2f), new Vector3(0.05f, 0.22f, 0.05f), Theme.Background, Quaternion.Euler(0f, 0f, 80f));   // the cable
                j.Mast = RadarSabotage.Node(t, new Vector3(0f, 1.05f, 0f));
                part(j.Mast, PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0f), new Vector3(0.1f, 1.05f, 0.1f), Theme.Interactive, no);
                for (int i = 0; i < 4; i++)
                {
                    var q = Quaternion.Euler(0f, i * 90f, 0f);
                    part(j.Mast, PrimitiveType.Cube, q * new Vector3(0f, 1.6f, 0.24f), new Vector3(0.3f, 0.8f, 0.06f), Theme.InteractiveDisabled, q);
                    part(j.Mast, PrimitiveType.Cube, q * new Vector3(0f, 1.6f, 0.12f), new Vector3(0.06f, 0.06f, 0.2f), Theme.Background, q);
                }
                j.Lamp = part(j.Mast, PrimitiveType.Sphere, new Vector3(0f, 2.18f, 0f), Vector3.one * 0.14f, Theme.Danger, no);
                var body = go.AddComponent<BoxCollider>(); body.center = new Vector3(0.35f, 0.55f, 0f); body.size = new Vector3(2f, 1.1f, 0.8f);
                var high = go.AddComponent<BoxCollider>(); high.center = new Vector3(0f, 2.3f, 0f); high.size = new Vector3(0.7f, 1.7f, 0.7f);
                j.Health = RadarSabotage.Armor(go, M.Health, M.HeavyShare, M.TankShare);
                go.SetActive(true); j.Go = go;
            }
            catch { UnityEngine.Object.Destroy(go); throw; }
        }

        internal static class Patches
        {
            // Use is held for the jammer: not for a ladder that happens to be near.
            [HarmonyPatch(typeof(FpsActorController), "UseButtonHeld")]
            [HarmonyPrefix]
            static bool Use() { return hand == null || !hand.Live; }

            // The game gives every blast to every Destructible, and a falloff that doesn't end at zero hurts it from any distance
            // (ActorManager.EvaluateExplosionDamage; found on Mountain Base, 30 Dec). Ours only feel a blast that reaches them.
            [HarmonyPatch(typeof(Destructible), "OnExplosion")]
            [HarmonyPrefix]
            static bool InReach(Destructible __instance, ExplosionInfo info)
            {
                if (info.configuration == null || !RadarSabotage.Ours(__instance)) return true;
                float r = info.configuration.damageRange; return (RadarSabotage.Near(__instance.gameObject, info.point) - info.point).sqrMagnitude <= r * r;
            }
        }
    }
}
