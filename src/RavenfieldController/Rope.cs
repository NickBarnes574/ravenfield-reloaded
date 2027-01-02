// A climbing rope hanging from an edge, for the grappling hook (Grapnel.cs throws it; rules and numbers in RopeModel.cs; 2 Jan 2027).
//   - It is the game's own Ladder underneath: you hold Use to get on, its climbing animation and camera, no weapon in hand, and soldiers know how to use it.
//   - The game never makes ladders during a match, so we do what its path maker does when a map loads: put both ends into the soldiers' paths (Link).
//   - Different from a ladder: slower, soldiers one after another, and you step off by yourself at either end.
//   - A wall too thin to stand on has a rope down either side: you change over on top. For the soldiers' paths it is one way from foot to foot.
//   - Enemies don't use it: our ropes are closed to everybody outside your squad (Closed, Around).
//   - An error takes all ropes down until the game restarts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.RopeModel;

namespace RavenfieldController
{
    internal static class Rope
    {
        internal const int Ground = 2232321;                // the game's own: what people stand on and what stops them
        internal class Hold { public Vector3 Edge, Foot, Into, Below, Top; public float High, Long; public string Not; public bool Squad; public Hold Far; }      // Far: the other side of a wall to climb over
        internal class Line { public Ladder L, Back; public GameObject Look; public Hold H; public bool Linked; }

        internal static readonly List<Line> Lines = new List<Line>();
        static bool failed; static float look;
        class Ride { public Line On; public Ladder Leg; public int Way; public float Since; public bool Free; }      // Way: +1 up, -1 down, for soldiers; Free: you let go of the stick since you changed over
        static readonly Dictionary<Actor, Ride> rides = new Dictionary<Actor, Ride>();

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
            for (float d = -2.45f; d <= 6f; d += 0.1f)      // so that one comes down 5 cm behind what you aim at: our base walls are 10 cm thick
            {
                var over = h.point + into * d; over.y = sky; if (!Cast(over, Vector3.down, 60f, out g)) { last = float.NegativeInfinity; continue; }
                if (!float.IsNaN(last) && g.point.y - last > M.Drop && g.normal.y > M.Steepest && g.point.y > h.point.y - 1f) { edge = true; break; }
                // A slope has no jump: its edge is where steep ground turns to ground you can stand on.
                if (!float.IsNaN(last) && g.normal.y > M.Steepest && d > -0.05f && h.normal.y < M.Steepest && g.point.y > h.point.y - 0.5f) { edge = true; break; }
                last = g.point.y;
            }
            if (!edge) return r; r.Edge = g.point;

            bool clear, foot = Down(r, out clear);

            // Room to stand on top past the edge; if not, a wall you can climb over.
            RaycastHit t; var on = r.Edge + into * M.Step + Vector3.up * 1.2f; bool room = Cast(on, Vector3.down, 2.4f, out t) && t.normal.y > M.Steepest && !Physics.CheckCapsule(t.point + Vector3.up * 0.55f, t.point + Vector3.up * 1.6f, 0.3f, Ground, QueryTriggerInteraction.Ignore); if (room) r.Top = t.point;
            else if (foot && clear)
                for (float d = 0.05f; d <= M.Thick; d += 0.1f)
                {
                    var over = r.Edge + into * d + Vector3.up * 0.5f; if (Cast(over, Vector3.down, M.Lowest, out t)) continue; bool free;
                    var far = new Hold { Edge = r.Edge + into * d, Into = -into }; if (Down(far, out free) && free) { r.Far = far; r.Top = far.Below; r.Long += far.Long; } break;
                }
            r.Not = M.Not(true, r.High, r.Long, room || r.Far != null, foot, clear); if (r.Not == null) r.Squad = Near(r.Below) && Near(r.Top); return r;
        }

        // From the edge down to the nearest place outward you can stand on with the rope hanging clear of the wall.
        static bool Down(Hold r, out bool clear)
        {
            var into = r.Into; bool foot = false; clear = false; var top = r.Edge - into * 0.1f + Vector3.up * 0.25f;
            for (float d = 0.1f; d <= 16f && !(foot && clear); d += 0.25f)
            {
                var over = r.Edge - into * d; over.y = r.Edge.y + 0.3f; RaycastHit b; if (!Cast(over, Vector3.down, 40f, out b) || b.normal.y < M.Steepest || b.point.y > r.Edge.y - 1f) continue;
                foot = true; r.Foot = b.point; var line = (r.Edge - b.point).normalized; var off = Vector3.Cross(Vector3.Cross(line, into), line).normalized;      // into the wall, square to the rope
                if (off.sqrMagnitude < 0.5f) off = into; if (Vector3.Dot(off, into) < 0f) off = -off;
                clear = !Physics.Linecast(b.point + Vector3.up * 0.4f - off * 0.1f, top, Ground, QueryTriggerInteraction.Ignore) && !Physics.CheckCapsule(b.point - off * 0.35f + Vector3.up * 0.9f, Vector3.Lerp(b.point, r.Edge, 0.92f) - off * 0.4f, 0.22f, Ground, QueryTriggerInteraction.Ignore);
            }
            if (!foot) return false; r.High = r.Edge.y - r.Foot.y; r.Long = Vector3.Distance(r.Edge, r.Foot);
            RaycastHit u; var by = r.Foot - into * M.Step + Vector3.up * 1.2f; r.Below = Cast(by, Vector3.down, 2.4f, out u) && u.normal.y > M.Steepest && !Physics.Linecast(r.Foot + Vector3.up, u.point + Vector3.up, Ground, QueryTriggerInteraction.Ignore) ? u.point : r.Foot; return true;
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
                var line = new Line { H = h, L = Leg(h, h.Top) }; if (h.Far != null) line.Back = Leg(h.Far, null);
                while (Lines.Count >= M.Most) { var old = Lines.FirstOrDefault(x => !rides.Values.Any(r => r.On == x)); if (old == null) break; Take(old); }
                Lines.Add(line); line.Look = Shape(h, paint ?? (paint = new Material(GunKit.LoosePaint(M.File)) { name = "Reloaded rope" })); if (h.Squad) Link(line);
                Plugin.Log.LogInfo("[Rope] hung at " + h.Edge.ToString("F1") + ", " + h.High.ToString("0.0") + " m high, " + h.Long.ToString("0.0") + " m of rope" + (h.Far != null ? " over a wall" : "") + ", foot " + h.Below.ToString("F1") + ", top " + h.Top.ToString("F1") + (h.Squad ? "" : ", the squad has no way to it")); return line;
            }
            catch (Exception e) { Fail("hanging one up", e); return null; }
        }

        // The game's ladder along one side. top: where you step off up there; null = over the wall, there is no such place.
        static Ladder Leg(Hold h, Vector3? top)
        {
            var up = (h.Edge - h.Foot).normalized; var fore = Vector3.ProjectOnPlane(h.Into, up).normalized; var go = new GameObject("Reloaded rope");
            go.transform.position = h.Foot - fore * M.Off; go.transform.rotation = Quaternion.LookRotation(fore, up); var l = go.AddComponent<Ladder>(); l.height = Vector3.Distance(h.Edge, h.Foot);
            l.bottomExitDirection = go.transform.InverseTransformPoint(h.Below); l.topExitDirection = top == null ? Vector3.back : go.transform.InverseTransformVector(top.Value - l.GetTopPosition()); return l;      // the game adds these to the two ends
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

        // ================================================================ what you see
        static Material paint; static readonly Dictionary<string, Mesh> pieces = new Dictionary<string, Mesh>();
        internal static Mesh Piece(string name) { Mesh m; if (pieces.TryGetValue(name, out m) && m != null) return m; return pieces[name] = GunKit.Loose(M.File, name, v => v); }
        static void Lay(List<CombineInstance> all, string piece, Vector3 a, Vector3 b, float length) { var d = b - a; if (d.sqrMagnitude > 1e-6f) all.Add(new CombineInstance { mesh = Piece(piece), transform = Matrix4x4.TRS(a, Quaternion.LookRotation(d), new Vector3(1f, 1f, d.magnitude / length)) }); }

        // The rope along this hold with the hook on top, in one mesh. Also the mark that shows where it would hang (Grapnel.cs).
        internal static GameObject Shape(Hold h, Material m)
        {
            var all = new List<CombineInstance>(); var eye = h.Far != null ? Vector3.Lerp(h.Edge, h.Far.Edge, 0.5f) + Vector3.up * 0.09f : h.Edge + h.Into * 0.55f + Vector3.up * 0.06f; Hangs(all, h, eye); if (h.Far != null) Hangs(all, h.Far, eye);
            // The hook lies on top, its eye to the edge; on a wall it stands across it, points over the far side.
            all.Add(new CombineInstance { mesh = Piece("hook"), transform = Matrix4x4.TRS(eye + Vector3.up * 0.03f, Quaternion.LookRotation(Vector3.up, h.Into) * Quaternion.Euler(0f, 45f, 0f), Vector3.one) });
            var mesh = new Mesh { name = "Reloaded rope", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.CombineMeshes(all.ToArray(), true, true);
            var root = new GameObject("Reloaded rope, seen"); root.AddComponent<MeshFilter>().sharedMesh = mesh; root.AddComponent<MeshRenderer>().sharedMaterial = m; return root;
        }
        static void Hangs(List<CombineInstance> all, Hold h, Vector3 eye)
        {
            var up = (h.Edge - h.Foot).normalized; var fore = Vector3.ProjectOnPlane(h.Into, up).normalized; float off = M.Off - 0.26f; var bend = h.Edge - h.Into * 0.03f + Vector3.up * 0.05f; var hang = h.Edge - fore * off - up * 0.35f; var low = h.Foot - fore * off + up * 0.1f;
            Lay(all, "rope_bit", eye, bend, 0.1f); Lay(all, "rope_bit", bend, hang, 0.1f); int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(hang, low) / 0.5f)); for (int i = 0; i < n; i++) Lay(all, "rope_knot", Vector3.Lerp(hang, low, i / (float)n), Vector3.Lerp(hang, low, (i + 1f) / n), 0.5f);
        }
        internal static void Gone(GameObject look) { if (look == null) return; var f = look.GetComponent<MeshFilter>(); if (f != null) UnityEngine.Object.Destroy(f.sharedMesh); UnityEngine.Object.Destroy(look); }

        // ================================================================ taking them down
        internal static void Take(Line line)
        {
            Lines.Remove(line); Mark(); if (ActorManager.instance != null)
            {
                foreach (var a in ActorManager.instance.actors) if (a != null && a.ladder != null && (ReferenceEquals(a.ladder, line.L) || ReferenceEquals(a.ladder, line.Back))) a.ExitLadder(true);
                // A soldier on his way to it finds another: his path still names the rope.
                if (LocalPlayer.squad != null) foreach (var ai in LocalPlayer.squad.aiMembers) if (ai != null) ai.CancelPath();
                if (ActorManager.instance.ladders != null) { ActorManager.instance.ladders.Remove(line.L); ActorManager.instance.ladders.Remove(line.Back); }
            }
            foreach (var a in rides.Where(x => x.Value.On == line).Select(x => x.Key).ToList()) rides.Remove(a);
            Gone(line.Look); if (line.Back != null) UnityEngine.Object.Destroy(line.Back.gameObject); var l = line.L;
            if (l != null) { if (AstarPath.active != null) AstarPath.active.AddWorkItem(new Action(() => { if (l != null) UnityEngine.Object.DestroyImmediate(l.gameObject); })); else UnityEngine.Object.Destroy(l.gameObject); }
        }
        internal static void Clear() { foreach (var x in Lines.ToArray()) Take(x); }

        static Ride Of(Actor a) { Ride r; if (rides.Count == 0 || a == null || !rides.TryGetValue(a, out r)) return null; return a.ladder != null && ReferenceEquals(r.Leg, a.ladder) ? r : null; }

        // ================================================================ every frame (GunKit.Tick)
        public static void Tick()
        {
            if (Lines.Count == 0 || failed) return;
            try
            {
                if (Lines.RemoveAll(x => x.L == null) > 0) { rides.Clear(); Mark(); }
                // What it hung from can break: a house, a wall. Looked at now and then.
                if (Time.time > look) { look = Time.time + 1f; RaycastHit h; foreach (var x in Lines.ToArray()) if (!Cast(x.H.Edge + x.H.Into * 0.05f + Vector3.up * 0.5f, Vector3.down, 1.2f, out h)) { Plugin.Log.LogInfo("[Rope] what it hung from is gone"); Take(x); } }
                var a = LocalPlayer.actor; var r = Of(a); if (r == null) return; float stick = a.controller.LadderInput(); if (stick < 0.1f) r.Free = true;
                if (!r.Free && stick > 0f || !M.StepsOff(a.ladderHeight, a.ladder.height, stick, Time.time - r.Since)) return;
                bool top = a.CanExitLadderAtTop() && stick > 0f; if (top && r.On.Back != null) { Over(a, r); return; }
                a.ExitLadder(false); Plugin.Log.LogInfo("[Rope] you step off " + (top ? "on top" : "below") + " at " + a.Position().ToString("F1"));
            }
            catch (Exception e) { Fail("climbing", e); }
        }

        // On top of a wall: onto the rope down the other side.
        static void Over(Actor a, Ride r)
        {
            r.Leg = ReferenceEquals(r.Leg, r.On.L) ? r.On.Back : r.On.L; r.Way = -1; r.Since = Time.time; r.Free = false; a.ladder = r.Leg; a.ladderHeight = r.Leg.height; if (!a.aiControlled) Plugin.Log.LogInfo("[Rope] you climb over the wall");
        }

        static readonly FieldInfo ways = AccessTools.Field(typeof(AiActorController), "laddersInPath"); static readonly MethodInfo pop = AccessTools.Method(typeof(AiActorController), "PopLadderInPath");
        static FieldInfo wayOn, wayUp;
        // The next ladder on a soldier's way, if it is this one: 1 = from its foot, -1 = from its top, 0 = not this one.
        static int Next(AiActorController ai, Ladder l)
        {
            var list = ways.GetValue(ai) as System.Collections.IList; if (list == null || list.Count == 0) return 0; var w = list[0]; if (wayOn == null) { wayOn = AccessTools.Field(w.GetType(), "ladder"); wayUp = AccessTools.Field(w.GetType(), "goUp"); }
            return !ReferenceEquals(wayOn.GetValue(w), l) ? 0 : (bool)wayUp.GetValue(w) ? 1 : -1;
        }

        static bool Waits(Actor me, bool up)
        {
            foreach (var a in ActorManager.instance.actors) if (a != null && a != me && !a.dead && ReferenceEquals(a.ladder, me.ladder) && M.Waits(me.ladderHeight, me.GetInstanceID(), a.ladderHeight, a.GetInstanceID(), up)) return true; return false;
        }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(FpsActorController), "LadderInput")]
            static void Yours(FpsActorController __instance, ref float __result) { if (rides.Count > 0 && Of(__instance.actor) != null) __result = M.Input(__result); }

            [HarmonyPostfix, HarmonyPatch(typeof(AiActorController), "LadderInput")]
            static void Theirs(AiActorController __instance, ref float __result) { if (rides.Count == 0) return; var r = Of(__instance.actor); if (r != null) __result = Waits(__instance.actor, r.Way > 0) ? 0f : M.Input(r.Way); }

            // Somebody gets on. A soldier who comes from the far side of a wall is sent to the rope on that side.
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), "GetOnLadderAtHeight")]
            static void Gets(Actor __instance, ref Ladder ladder, ref float height)
            {
                if (Lines.Count == 0) return;
                try
                {
                    Line x = null; foreach (var l in Lines) if (ReferenceEquals(l.L, ladder) || ReferenceEquals(l.Back, ladder)) { x = l; break; } if (x == null) return; int way = 1; var ai = __instance.controller as AiActorController;
                    if (ai != null) { way = Next(ai, x.L) < 0 ? -1 : 1; if (x.Back != null) { if (way < 0) { ladder = x.Back; height = ladder.GetProjectedHeightAtPosition(__instance.Position()); } way = 1; } }
                    rides[__instance] = new Ride { On = x, Leg = ladder, Way = way, Since = Time.time, Free = true };
                }
                catch (Exception e) { Fail("getting on", e); }
            }

            // A soldier on our rope climbs to its end whatever else he decides; the game would let him drop off halfway when his way changes.
            [HarmonyPrefix, HarmonyPatch(typeof(AiActorController), "UpdateLadder")]
            static bool Soldier(AiActorController __instance)
            {
                if (rides.Count == 0) return true; var a = __instance.actor; var r = Of(a); if (r == null) return true;
                try
                {
                    if (r.Way > 0 ? !a.CanExitLadderAtTop() : !a.CanExitLadderAtBottom()) return false;
                    if (r.Way > 0 && r.On.Back != null) { Over(a, r); return false; }
                    bool his = Next(__instance, r.On.L) != 0; a.ExitLadder(true); if (his) pop.Invoke(__instance, null);
                }
                catch (Exception e) { Fail("a soldier on the rope", e); }
                return false;
            }

            // Letting go on top of a wall: down beside the rope, not through the wall to the far foot, which is what its way for the soldiers says.
            [HarmonyPrefix, HarmonyPatch(typeof(Actor), "ExitLadder")]
            static void Lets(Actor __instance, out KeyValuePair<Ladder, Vector3> __state)
            {
                __state = new KeyValuePair<Ladder, Vector3>(); if (rides.Count == 0) return; var r = Of(__instance); rides.Remove(__instance); if (r == null || r.On.Back == null || !ReferenceEquals(r.Leg, r.On.L)) return;
                __state = new KeyValuePair<Ladder, Vector3>(r.Leg, r.Leg.topExitDirection); r.Leg.topExitDirection = Vector3.back;
            }
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "ExitLadder")]
            static void Let(KeyValuePair<Ladder, Vector3> __state) { if (__state.Key != null) __state.Key.topExitDirection = __state.Value; }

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
