// How you go in, chosen on the deploy menu (Nick, 29 Dec 2026: "the deployment screen would be a good place to put how we want to
// infil"). Single player, Mission = Enhanced. Before the briefing every way in is looked for (landing zone, road); garrisons and
// mines keep clear of all of them, so the choice stays open until you deploy. Choosing runs the game's own InitializeAttackerSpawn
// again for the new place, with its two marks on the map replaced. The last choice is remembered.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.ImInsertionModel;

namespace RavenfieldController
{
    internal static partial class ImInsertion
    {
        static ConfigEntry<int> last;
        static Vector3 nativeAt, airAt, roadAt; static bool hasAir, hasRoad, ready, choosing;
        static readonly List<GameObject> marks = new List<GameObject>(); static int marksBefore;
        static float clearAt; static readonly string[] blocked = new string[M.Methods.Length];

        public static void Bind(ConfigFile c)
        {
            last = c.Bind("Game", "SpecOpsInfil", -1, "How you last went in on Enhanced Spec Ops, chosen on the deploy menu: 0 on foot, 1 helicopter, 2 parachute, 4 vehicle. -1 = the match's own setting.");
        }

        // The ways in that the deploy menu offers now; false once you are in, in co-op and in the game's own mission.
        public static bool Choosable
        {
            get
            {
                var so = GameModeBase.activeGameMode as SpecOpsMode; var me = LocalPlayer.actor;
                return ready && so != null && so == match && !riding && me != null && me.dead && DeployCover.IsFirst() && !So01Director.Bool(so, "gameIsRunning");
            }
        }
        public static int Method { get { return method; } }

        // Null = you can go in this way.
        public static string Problem(int m)
        {
            if (m == M.OnFoot) return null;
            if (m == M.Vehicle ? !hasRoad : !hasAir) return M.NoWay(m);
            if (Time.unscaledTime > clearAt) { clearAt = Time.unscaledTime + 1f; blocked[M.Vehicle] = Enemy(roadAt, M.Vehicle); blocked[M.Helicopter] = blocked[M.Parachute] = Enemy(airAt, M.Helicopter); if (hasAir && blocked[M.Helicopter] != null) Elsewhere(); }
            return blocked[m];
        }

        // Someone walked up to the landing zone while you were choosing: another one without enemies, if there is any.
        static float elsewhereAt; static int elsewhere;
        static void Elsewhere()
        {
            if (Time.unscaledTime < elsewhereAt || elsewhere >= 6) return; elsewhereAt = Time.unscaledTime + 10f; elsewhere++; Vector3 p;
            if (!Pick(match, nativeAt, out p)) return;
            airAt = p; blocked[M.Helicopter] = blocked[M.Parachute] = null; notes.Add("enemies at the first landing zone, moved to " + p.ToString("0"));
            if (method == M.Helicopter || method == M.Parachute) Place(method);
        }

        static string Enemy(Vector3 at, int way)
        {
            int team = match.defendingTeam;
            foreach (var a in ActorManager.instance.actors) if (a != null && !a.dead && a.team == team && Flat(a.Position(), at) < M.EnemyClear) return M.EnemyNear(way);
            return Minefields.Near(at, M.MineClear) ? M.MinesNear(way) : null;
        }

        // The start point nearest to p, over every way in that is still open: what garrisons and mines keep away from.
        internal static float Nearest(SpecOpsMode so, Vector3 p)
        {
            float d = So01Director.Ground(p, so.attackerSpawnPosition); if (so != match || !ready) return d;
            d = Mathf.Min(d, So01Director.Ground(p, nativeAt)); if (hasAir) d = Mathf.Min(d, So01Director.Ground(p, airAt)); if (hasRoad) d = Mathf.Min(d, So01Director.Ground(p, roadAt)); return d;
        }
        internal static List<Vector3> Places(SpecOpsMode so)
        {
            var l = new List<Vector3>(); if (so != match || !ready) return l; l.Add(nativeAt); if (hasAir) l.Add(airAt); if (hasRoad) l.Add(roadAt); return l;
        }

        // Before the briefing: look for all of them, then start with the one you used last.
        static Vector3 PlanAll(SpecOpsMode so, Vector3 native)
        {
            nativeAt = airAt = roadAt = native; hasAir = hasRoad = false; clearAt = elsewhereAt = 0f; elsewhere = 0;
            if (So01Director.Bool(so, "tinyMap")) notes.Add("the flags of this map are too close together");
            else { hasAir = Pick(so, native, out airAt); hasRoad = PlanRoad(so, native, out roadAt); }
            int setting = last != null && last.Value >= 0 && last.Value < M.Methods.Length ? last.Value : So01Director.Insertion;
            int m = M.Resolve(setting, hasAir, So06Support.Plane() != null, hasRoad, UnityEngine.Random.value, lastMethod);
            if (setting == M.Automatic) lastMethod = m;
            if (m != M.OnFoot && (m == M.Vehicle ? !hasRoad : !hasAir)) { notes.Add(M.Methods[m] + ": " + M.NoWay(m) + ", on foot instead"); m = M.OnFoot; }
            ready = true; return Use(m, native);
        }

        static Vector3 Use(int m, Vector3 native)
        {
            method = m; wanted = planned = m != M.OnFoot; zone = m == M.OnFoot ? native : m == M.Vehicle ? roadAt : airAt;
            notes.Add("method " + M.Methods[m] + ", start at " + zone.ToString("0")); return zone;
        }

        public static bool Choose(int m, bool remember = true)
        {
            if (!Choosable || DeployTour.Refuse("choose how to go in")) return false;
            string why = Problem(m); if (why != null) { Toast.Show(why); return false; }
            if (remember && last.Value != m) last.Value = m;
            return m == method || Place(m);
        }

        static bool Place(int m)
        {
            int was = method;
            try
            {
                foreach (var g in marks) if (g != null) { g.SetActive(false); UnityEngine.Object.Destroy(g); }
                marks.Clear(); Use(m, nativeAt); choosing = true;
                AccessTools.Method(typeof(SpecOpsMode), "InitializeAttackerSpawn").Invoke(match, new object[] { nativeAt });      // Before puts the chosen place in
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[IM05] choosing " + M.Methods[m] + ": " + e); Use(was, nativeAt); return false; }
            finally { choosing = false; }
        }

        static Transform MapPicture { get { return MinimapUi.instance != null && MinimapUi.instance.minimap != null ? MinimapUi.instance.minimap.transform : null; } }
        static void MarksBefore() { var t = MapPicture; marksBefore = t != null ? t.childCount : 0; }
        static void MarksAfter() { var t = MapPicture; marks.Clear(); if (t != null) for (int i = marksBefore; i < t.childCount; i++) if (t.GetChild(i).name == "Scripted Blip") marks.Add(t.GetChild(i).gameObject); }
    }
}
