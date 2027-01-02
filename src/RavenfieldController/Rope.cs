// A climbing rope hanging from an edge, for the grappling hook (2 Jan 2027, rules and numbers in RopeModel.cs). FIRST VERSION for a test climb: nothing in the game throws the
// hook yet, only the lab (GUNLAB=rope) hangs one up.
//   - It is the game's own Ladder underneath: you hold Use to get on, its climbing animation and camera, no weapon in hand, and soldiers know how to use it.
//   - The game never makes ladders during a match, so we do what its path maker does when a map loads: put both ends into the soldiers' paths (Link).
//   - Different from a ladder: slower, soldiers one after another, and you step off by yourself at either end.
//   - Enemies don't use it: our ropes are closed to everybody outside your squad (Closed, Around).
//   - An error takes all ropes down until the game restarts.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.RopeModel;

namespace RavenfieldController
{
    internal static class Rope
    {
        internal const int Ground = 2232321;                // the game's own: what people stand on and what stops them
        internal class Hold { public Vector3 Edge, Foot, Into, Below, Top; public float High, Long; public string Not; public bool Squad; }
        internal class Line { public Ladder L; public GameObject Look; public Hold H; public bool Linked; }

        internal static readonly List<Line> Lines = new List<Line>();
        static bool failed; static float onSince; static Ladder on;

        static void Fail(string what, Exception e) { failed = true; try { Clear(); } catch { } Plugin.Log.LogWarning("[Rope] " + what + ", no ropes until the game restarts: " + e); }

        // ================================================================ where it would hold
        static bool Cast(Vector3 from, Vector3 way, float far, out RaycastHit h) { return Physics.Raycast(from, way, out h, far, Ground, QueryTriggerInteraction.Ignore); }

        // eye, look: where you aim. The first thing there is the wall (or what lies on top of it); from it we feel for the edge above, then for the ground below.
        internal static Hold Find(Vector3 eye, Vector3 look)
        {
            var r = new Hold { Not = M.NoEdge }; RaycastHit h; look.Normalize(); bool hit = Cast(eye, look, M.Throw, out h);
            for (int i = 1; i <= 8 && !hit; i++) { var flat0 = Vector3.Cross(Vector3.up, look); hit = Cast(eye, Quaternion.AngleAxis(i, flat0) * look, M.Throw, out h); }      // over the edge, into the sky: a little lower
            if (!hit) return r;
            var into = h.normal.y < M.Steepest && new Vector2(h.normal.x, h.normal.z).sqrMagnitude > 0.05f ? -h.normal : look; into.y = 0f; if (into.sqrMagnitude < 0.001f) return r; into.Normalize(); r.Into = into;

            // The edge: where the ground, felt from above, jumps up to at least what you aim at.
            float sky = h.point.y + 6f, last = float.NaN; bool edge = false; var g = new RaycastHit();
            for (float d = -2.5f; d <= 6f; d += 0.1f)
            {
                var over = h.point + into * d; over.y = sky; if (!Cast(over, Vector3.down, 60f, out g)) { last = float.NegativeInfinity; continue; }
                if (!float.IsNaN(last) && g.point.y - last > M.Drop && g.normal.y > M.Steepest && g.point.y > h.point.y - 1f) { edge = true; break; }
                // A slope has no jump: its edge is where steep ground turns to ground you can stand on.
                if (!float.IsNaN(last) && g.normal.y > M.Steepest && d > -0.05f && h.normal.y < M.Steepest && g.point.y > h.point.y - 0.5f) { edge = true; break; }
                last = g.point.y;
            }
            if (!edge) return r; r.Edge = g.point;

            // The foot: the nearest place outward you can stand on with the rope hanging clear of the wall.
            bool foot = false, clear = false; var top = r.Edge - into * 0.1f + Vector3.up * 0.25f;
            for (float d = 0.1f; d <= 16f && !(foot && clear); d += 0.25f)
            {
                var over = r.Edge - into * d; over.y = r.Edge.y + 0.3f; RaycastHit b; if (!Cast(over, Vector3.down, 40f, out b) || b.normal.y < M.Steepest || b.point.y > r.Edge.y - 1f) continue;
                foot = true; r.Foot = b.point; var line = (r.Edge - b.point).normalized; var off = Vector3.Cross(Vector3.Cross(line, into), line).normalized;      // off = into the wall, square to the rope
                if (off.sqrMagnitude < 0.5f) off = into; if (Vector3.Dot(off, into) < 0f) off = -off;
                clear = !Physics.Linecast(b.point + Vector3.up * 0.4f - off * 0.1f, top, Ground, QueryTriggerInteraction.Ignore) && !Physics.CheckCapsule(b.point - off * 0.35f + Vector3.up * 0.9f, Vector3.Lerp(b.point, r.Edge, 0.92f) - off * 0.4f, 0.22f, Ground, QueryTriggerInteraction.Ignore);
            }
            r.High = r.Edge.y - r.Foot.y; r.Long = Vector3.Distance(r.Edge, r.Foot);

            // Room to stand: on top past the edge, and below beside the rope.
            RaycastHit t; var on = r.Edge + into * M.Step + Vector3.up * 1.2f; bool room = Cast(on, Vector3.down, 2.4f, out t) && t.normal.y > M.Steepest && !Physics.CheckCapsule(t.point + Vector3.up * 0.55f, t.point + Vector3.up * 1.6f, 0.3f, Ground, QueryTriggerInteraction.Ignore); if (room) r.Top = t.point;
            RaycastHit u; var by = r.Foot - into * M.Step + Vector3.up * 1.2f; r.Below = Cast(by, Vector3.down, 2.4f, out u) && u.normal.y > M.Steepest && !Physics.Linecast(r.Foot + Vector3.up, u.point + Vector3.up, Ground, QueryTriggerInteraction.Ignore) ? u.point : r.Foot;
            r.Not = M.Not(true, r.High, r.Long, room, foot, clear); if (r.Not == null) r.Squad = Near(r.Below) && Near(r.Top); return r;
        }

        // Do soldiers' paths come close to this spot?
        static bool Near(Vector3 p)
        {
            if (AstarPath.active == null) return false; var c = Pathfinding.NNConstraint.Default; c.graphMask = PathfindingManager.infantryGraphMask; var n = AstarPath.active.GetNearest(p, c);
            return n.node != null && Vector3.Distance(n.position, p) < M.MeshNear;
        }

        // ================================================================ hanging one up
        internal static Line Hang(Hold h)
        {
            if (failed || h == null || h.Not != null || ActorManager.instance == null) return null;
            try
            {
                var up = (h.Edge - h.Foot).normalized; var fore = Vector3.ProjectOnPlane(h.Into, up).normalized; var go = new GameObject("Reloaded rope"); var foot = h.Foot - fore * M.Off;
                go.transform.position = foot; go.transform.rotation = Quaternion.LookRotation(fore, up); var l = go.AddComponent<Ladder>(); l.height = h.Long;
                l.bottomExitDirection = go.transform.InverseTransformPoint(h.Below); l.topExitDirection = go.transform.InverseTransformVector(h.Top - l.GetTopPosition());      // the game adds these to the two ends
                var line = new Line { L = l, H = h }; Lines.Add(line); Look(line, fore, up); if (h.Squad) Link(line);
                Plugin.Log.LogInfo("[Rope] hung at " + h.Edge.ToString("F1") + ", " + h.High.ToString("0.0") + " m high, " + h.Long.ToString("0.0") + " m of rope, foot " + h.Below.ToString("F1") + ", top " + h.Top.ToString("F1") + (h.Squad ? "" : ", the squad has no way to it")); return line;
            }
            catch (Exception e) { Fail("hanging one up", e); return null; }
        }

        // What PathfindingLink does once a map's paths are made, and PathfindingManager.FindLadderNodes after it.
        static void Link(Line line)
        {
            AstarPath.active.AddWorkItem(new Action(() =>
            {
                try
                {
                    if (line.L == null) return; var w = System.Diagnostics.Stopwatch.StartNew(); line.L.InternalOnPostScan(); line.Linked = PathfindingManager.FindLadderNodes(line.L) && line.L.startNode != null;
                    if (line.Linked) { Mark(); bool was = false; line.L.startNode.GetConnections(n => was |= n != line.L.endNode); Plugin.Log.LogInfo("[Rope] in the soldiers' paths: " + was + ", " + w.Elapsed.TotalMilliseconds.ToString("0.0") + " ms"); }
                    else Plugin.Log.LogWarning("[Rope] not in the soldiers' paths: you can climb it, the squad can't");
                }
                catch (Exception e) { Fail("putting it into the soldiers' paths", e); }
            }));
        }

        static Material paint;
        static void Look(Line line, Vector3 fore, Vector3 up)
        {
            var root = line.Look = new GameObject("Reloaded rope, seen"); if (paint == null) paint = new Material(GunKit.LoosePaint(M.File)) { name = "Reloaded rope" };
            Mesh knot = GunKit.Loose(M.File, "rope_knot", v => v), bit = GunKit.Loose(M.File, "rope_bit", v => v), hook = GunKit.Loose(M.File, "hook", v => v); var all = new List<CombineInstance>();
            Action<Mesh, Vector3, Vector3, float> lay = (m, a, b, len) => { var d = b - a; all.Add(new CombineInstance { mesh = m, transform = Matrix4x4.TRS(a, Quaternion.LookRotation(d), new Vector3(1f, 1f, d.magnitude / len)) }); };
            var h = line.H; var eye = h.Edge + h.Into * 0.55f + Vector3.up * 0.06f; var bend = h.Edge - h.Into * 0.03f + Vector3.up * 0.05f; var hang = h.Edge - fore * (M.Off - 0.26f) - up * 0.35f; var low = h.Foot - fore * (M.Off - 0.26f) + up * 0.1f;
            lay(bit, eye, bend, 0.1f); lay(bit, bend, hang, 0.1f); int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(hang, low) / 0.5f)); for (int i = 0; i < n; i++) lay(knot, Vector3.Lerp(hang, low, i / (float)n), Vector3.Lerp(hang, low, (i + 1f) / n), 0.5f);
            // The hook lies on top, its eye to the edge, two points down.
            all.Add(new CombineInstance { mesh = hook, transform = Matrix4x4.TRS(eye + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.up, h.Into) * Quaternion.Euler(0f, 45f, 0f), Vector3.one) });
            var mesh = new Mesh { name = "Reloaded rope", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.CombineMeshes(all.ToArray(), true, true); foreach (var m in new[] { knot, bit, hook }) UnityEngine.Object.Destroy(m);
            root.AddComponent<MeshFilter>().sharedMesh = mesh; root.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }

        // ================================================================ taking them down
        internal static void Take(Line line)
        {
            Lines.Remove(line); Mark(); var l = line.L; if (ActorManager.instance != null)
            {
                foreach (var a in ActorManager.instance.actors) if (a != null && a.ladder != null && ReferenceEquals(a.ladder, l)) a.ExitLadder(true);
                // A soldier on his way to it finds another: his path still names the rope.
                if (LocalPlayer.squad != null) foreach (var ai in LocalPlayer.squad.aiMembers) if (ai != null) ai.CancelPath();
                if (ActorManager.instance.ladders != null) ActorManager.instance.ladders.Remove(l);
            }
            if (line.Look != null) { var f = line.Look.GetComponent<MeshFilter>(); if (f != null) UnityEngine.Object.Destroy(f.sharedMesh); UnityEngine.Object.Destroy(line.Look); }
            if (l != null) { if (AstarPath.active != null) AstarPath.active.AddWorkItem(new Action(() => { if (l != null) UnityEngine.Object.DestroyImmediate(l.gameObject); })); else UnityEngine.Object.Destroy(l.gameObject); }
        }
        internal static void Clear() { foreach (var x in Lines.ToArray()) Take(x); }

        static Line Of(Actor a) { if (Lines.Count == 0 || a == null || a.ladder == null) return null; foreach (var x in Lines) if (ReferenceEquals(x.L, a.ladder)) return x; return null; }

        // ================================================================ every frame (GunKit.Tick)
        public static void Tick()
        {
            if (Lines.Count == 0 || failed) return;
            try
            {
                Lines.RemoveAll(x => x.L == null); var a = LocalPlayer.actor; if (Of(a) == null) { on = null; return; }
                if (!ReferenceEquals(on, a.ladder)) { on = a.ladder; onSince = Time.time; }
                if (!M.StepsOff(a.ladderHeight, a.ladder.height, a.controller.LadderInput(), Time.time - onSince)) return;
                bool top = a.CanExitLadderAtTop(); a.ExitLadder(false); Plugin.Log.LogInfo("[Rope] you step off " + (top ? "on top" : "below") + " at " + a.Position().ToString("F1"));
            }
            catch (Exception e) { Fail("climbing", e); }
        }

        static bool Waits(Actor me, bool up)
        {
            foreach (var a in ActorManager.instance.actors) if (a != null && a != me && !a.dead && ReferenceEquals(a.ladder, me.ladder) && M.Waits(me.ladderHeight, me.GetInstanceID(), a.ladderHeight, a.GetInstanceID(), up)) return true; return false;
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(FpsActorController), "LadderInput")]
            static void Yours(FpsActorController __instance, ref float __result) { if (Lines.Count > 0 && Of(__instance.actor) != null) __result = M.Input(__result); }

            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "LadderInput")]
            static void Theirs(AiActorController __instance, ref float __result) { if (Lines.Count == 0 || Of(__instance.actor) == null) return; __result = Waits(__instance.actor, __result > 0f) ? 0f : M.Input(__result); }

            // Soldiers outside your squad plan their way as if our ropes weren't there; the map's own ladders stay open to them. All their path requests end up here.
            [HarmonyPrefix, HarmonyPatch(typeof(Pathfinding.Seeker), "StartPathInternal")]
            static void Closed(Pathfinding.Seeker __instance, Pathfinding.Path p)
            {
                if (Lines.Count == 0 || p.traversalProvider != null) return; var ai = __instance.GetComponentInParent<AiActorController>(); if (ai == null || LocalPlayer.squad == null || ai.squad != LocalPlayer.squad) p.traversalProvider = Around.Ropes;
            }
        }

        // Asked on the path maker's own threads, so it reads a list that is never changed, only replaced.
        class Around : Pathfinding.ITraversalProvider
        {
            internal static readonly Around Ropes = new Around(); internal volatile Pathfinding.GraphNode[] Ends = new Pathfinding.GraphNode[0];
            public bool CanTraverse(Pathfinding.Path path, Pathfinding.GraphNode node)
            {
                if (!Pathfinding.DefaultITraversalProvider.CanTraverse(path, node)) return false; var e = Ends; for (int i = 0; i < e.Length; i++) if (ReferenceEquals(e[i], node)) return false; return true;
            }
            public uint GetTraversalCost(Pathfinding.Path path, Pathfinding.GraphNode node) { return Pathfinding.DefaultITraversalProvider.GetTraversalCost(path, node); }
        }
        static void Mark() { Around.Ropes.Ends = Lines.Where(x => x.L != null && x.L.startNode != null).SelectMany(x => new Pathfinding.GraphNode[] { x.L.startNode, x.L.endNode }).ToArray(); }
    }
}
