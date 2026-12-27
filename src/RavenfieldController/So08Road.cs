// SO-08: the car navmesh, read only. The game's PathfindingManager.RequestPath ignores its type argument (it searches
// every graph, so it can return a soldiers' path); this asks the pathfinder the way the native Spec Ops patrol generator
// does: car graph only, one connected area, no water (tag mask -9, what a car's own driver uses).
// Through reflection: AstarPathfindingProject isn't referenced by the build.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So08Road
    {
        const int CarTags = -9;

        // The nearest point a car can drive on and the connected area it belongs to.
        public static bool Snap(Vector3 p, out Vector3 q, out uint area) { return Snap(p, PathfindingBox.Type.Car, CarTags, out q, out area); }
        public static bool Snap(Vector3 p, PathfindingBox.Type type, int tags, out Vector3 q, out uint area)
        {
            q = p; area = 0;
            var find = typeof(PathfindingManager).GetMethod("FindClosestNode", new[] { typeof(Vector3), typeof(PathfindingBox.Type), typeof(int) });
            if (find == null || PathfindingManager.instance == null) return false;
            object node = find.Invoke(PathfindingManager.instance, new object[] { p, type, tags });
            if (node == null) return false;
            var closest = AccessTools.Method(node.GetType(), "ClosestPointOnNode", new[] { typeof(Vector3) });
            var ar = AccessTools.Property(node.GetType(), "Area");
            if (closest == null || ar == null) return false;
            q = (Vector3)closest.Invoke(node, new object[] { p });
            area = Convert.ToUInt32(ar.GetValue(node, null));
            return true;
        }

        internal class Request
        {
            readonly object path;
            readonly Type type;
            bool open = true;

            // Claimed: the pathfinder recycles a path nobody has claimed as soon as it is finished.
            public Request(object path) { this.path = path; type = path.GetType(); AccessTools.Method(type, "Claim").Invoke(path, new object[] { this }); }
            public bool Done { get { return (bool)AccessTools.Method(type, "IsDone").Invoke(path, null); } }

            public void Block() { AccessTools.Method(Lib("AstarPath"), "BlockUntilCalculated").Invoke(null, new[] { path }); }

            // The road, or null when there is none (or it isn't finished yet).
            public List<Vector3> Take()
            {
                if (!open) return null;
                try
                {
                    if (!Done || (bool)AccessTools.Property(type, "error").GetValue(path, null)) return null;
                    // The native path smoothing (corners instead of triangle centers).
                    try { AccessTools.Method(Lib("Pathfinding.FunnelModifier"), "Apply", new[] { Lib("Pathfinding.Path"), typeof(bool), typeof(bool) }).Invoke(null, new[] { path, false, false }); }
                    catch (Exception e) { Plugin.Log.LogInfo("[SO08] path smoothing skipped: " + e.Message); }
                    return new List<Vector3>((List<Vector3>)AccessTools.Field(type, "vectorPath").GetValue(path));
                }
                finally { Drop(); }
            }

            public void Drop()
            {
                if (!open) return;
                open = false;
                AccessTools.Method(type, "Release").Invoke(path, new object[] { this, false });
            }
        }

        static Assembly lib;
        static Type Lib(string name)
        {
            if (lib == null) lib = typeof(PathfindingManager).GetMethod("FindClosestNode", new[] { typeof(Vector3), typeof(PathfindingBox.Type), typeof(int) }).ReturnType.Assembly;
            return lib.GetType(name, true);
        }

        public static Request Ask(Vector3 from, Vector3 to, uint area)
        {
            var construct = AccessTools.Method(Lib("Pathfinding.ABPath"), "Construct");
            object path = construct.Invoke(null, new object[] { from, to, null });
            object nn = AccessTools.Field(path.GetType(), "nnConstraint").GetValue(path);
            var mask = AccessTools.Field(nn.GetType(), "graphMask");
            mask.SetValue(nn, Activator.CreateInstance(mask.FieldType, PathfindingManager.carGraphMask));
            Set(nn, "constrainWalkability", true);
            Set(nn, "walkable", true);
            Set(nn, "constrainDistance", false);
            Set(nn, "constrainArea", true);
            Set(nn, "area", (int)area);
            Set(nn, "constrainTags", true);
            Set(nn, "tags", CarTags);
            Set(path, "enabledTags", CarTags);
            var r = new Request(path);
            AccessTools.Method(Lib("AstarPath"), "StartPath").Invoke(null, new[] { path, (object)false });
            return r;
        }

        // The same, waiting for the answer (a few ms). For the loading screen only.
        public static List<Vector3> Now(Vector3 from, Vector3 to, uint area)
        {
            var r = Ask(from, to, area);
            r.Block();
            return r.Take();
        }

        static void Set(object o, string field, object value) { AccessTools.Field(o.GetType(), field).SetValue(o, value); }
    }
}
