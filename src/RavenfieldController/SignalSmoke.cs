// Signal smoke columns (Nick, 27 Dec): call-ins are marked by a tall, narrow column of colored smoke instead of the
// grey cloud of a smoke grenade. Rules and numbers: SignalSmokeModel (So03DropModel.cs, tests/So03DropTests.cs).
//
//   - The look comes from the game's own smoke: the smoke grenade's explosion particles (fallback: the smoke trail of
//     the Spec Ops flare). One copy per column, stripped to its particle system and set up as a column. Nothing to
//     show (no smoke in this game) = no column, and the caller keeps the native smoke.
//   - The particle module is not referenced by the build (as So06Support): ParticleSystem through reflection.
//   - A column is only a picture: no colliders, so it hides nobody from the AI (the native smoke's occluders do).
//   - Each machine draws the columns it knows of. Co-op: the host sees its own and the guest's drop marks, the guest
//     sees its own; no new network messages.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SignalSmoke
    {
        internal sealed class Column { public GameObject Go; public Component Ps; public float StopAt, GoneAt = -1f; public SignalKind Kind; public object Fx; }

        static readonly List<Column> live = new List<Column>();
        static Component source; static bool looked;
        static bool failed;   // a setup error once: no more columns this session (the native smoke stays)

        // Every frame (So03Drops.Tick): stop columns whose time is up, remove faded ones.
        public static void Tick()
        {
            if (live.Count == 0) return;
            float t = Time.time;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var c = live[i];
                if (c.Go == null) { live.RemoveAt(i); continue; }
                if (c.GoneAt < 0f && t >= c.StopAt) Stop(c, 0f);
                if (c.GoneAt >= 0f && t >= c.GoneAt) { UnityEngine.Object.Destroy(c.Go); live.RemoveAt(i); }
            }
        }

        // Match over: everything goes at once.
        public static void Clear()
        {
            foreach (var c in live) { try { if (c.Go != null) UnityEngine.Object.Destroy(c.Go); } catch { } }
            live.Clear();
        }

        // null = nothing to draw with (the caller keeps the native smoke).
        public static Column Spawn(Vector3 at, SignalKind kind, float seconds)
        {
            if (LowPolyFx.On)     // the low-poly column (Nick, 29 Dec): one empty object marks the place
            {
                var g = new GameObject("RL Signal Smoke (" + SignalSmokeModel.ColorName(kind) + ")"); g.transform.position = at + Vector3.up * 0.1f;
                var lp = new Column { Go = g, StopAt = Time.time + seconds, Kind = kind, Fx = LowPolyFx.Signal(g.transform, kind) };
                live.Add(lp);
                return lp;
            }
            if (failed) return null;
            var src = Source();
            if (src == null) return null;
            GameObject holder = null;
            try
            {
                // Built under an inactive parent so the copy doesn't start playing before it is set up.
                holder = new GameObject("RL Signal Smoke (" + SignalSmokeModel.ColorName(kind) + ")");
                holder.SetActive(false);
                var go = UnityEngine.Object.Instantiate(src.gameObject, holder.transform, false);
                go.name = "Column";
                Strip(go);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // the cone shape emits along +z: up
                go.transform.localScale = Vector3.one;
                var ps = go.GetComponent(src.GetType());
                Setup(ps, kind);
                holder.transform.position = at + Vector3.up * 0.2f;
                holder.SetActive(true);
                Call(ps, "Play");
                var c = new Column { Go = holder, Ps = ps, StopAt = Time.time + seconds, Kind = kind };
                live.Add(c);
                return c;
            }
            catch (Exception e)
            {
                failed = true;
                if (holder != null) UnityEngine.Object.Destroy(holder);
                Plugin.Log.LogWarning("[SIGNAL] smoke column setup failed, native smoke from now on: " + e);
                return null;
            }
        }

        // Stop puffing after `after` seconds; the column then thins out and goes.
        public static void Stop(Column c, float after)
        {
            if (c == null || c.Go == null || c.GoneAt >= 0f) return;
            if (after > 0f) { c.StopAt = Math.Min(c.StopAt, Time.time + after); return; }
            if (c.Fx != null) LowPolyFx.StopSignal(c.Fx);
            else try { Set(Get(c.Ps, "emission"), "enabled", false); } catch { }
            c.GoneAt = Time.time + SignalSmokeModel.Fade;
        }

        // The thrown marker grenade's own grey cloud (and its AI occluders) is replaced by the column.
        public static void HideNative(GrenadeProjectile g)
        {
            if (g == null) return;
            try
            {
                var f = HarmonyLib.AccessTools.Field(typeof(GrenadeProjectile), "explosionParticles");
                var ps = f != null ? f.GetValue(g) as Component : null;
                if (ps != null) { CallBool(ps, "Stop", true); CallBool(ps, "Clear", true); }
                var a = HarmonyLib.AccessTools.Field(typeof(GrenadeProjectile), "activateOnExplosion");
                var go = a != null ? a.GetValue(g) as GameObject : null;
                if (go != null) go.SetActive(false);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[SIGNAL] couldn't hide the marker grenade's smoke: " + e.Message); }
        }

        // ---------------------------------------------------------------- the look
        static Component Source()
        {
            if (looked && source != null) return source;
            looked = true;
            try
            {
                var e = So03Drops.SmokeMarkerEntry();
                var w = e != null && e.prefab != null ? e.prefab.GetComponent<Weapon>() : null;
                var proj = w != null && w.configuration != null ? w.configuration.projectilePrefab : null;
                var g = proj != null ? proj.GetComponent<GrenadeProjectile>() : null;
                if (g != null)
                {
                    var all = Particles(proj.gameObject).ToList();
                    Plugin.Log.LogInfo("[SIGNAL] " + proj.name + " particle systems: " + string.Join(", ", all.Select(p => p.gameObject.name).ToArray()));
                    source = all.FirstOrDefault(p => p.gameObject.name.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0);
                    var f = HarmonyLib.AccessTools.Field(typeof(GrenadeProjectile), "explosionParticles");
                    if (source == null && f != null) source = f.GetValue(g) as Component;
                    if (source == null) source = all.FirstOrDefault();
                }
                if (source == null)
                {
                    var so = GameModeBase.activeGameMode as SpecOpsMode;
                    if (so != null && so.flarePrefab != null)
                        source = Particles(so.flarePrefab).FirstOrDefault(p => p.gameObject.name.IndexOf("Smoke", StringComparison.OrdinalIgnoreCase) >= 0);
                }
                Plugin.Log.LogInfo("[SIGNAL] smoke column look: " + (source != null ? source.gameObject.name + (g != null ? " (from " + proj.name + ")" : " (flare trail)") : "none found: native smoke stays"));
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[SIGNAL] smoke look-up failed: " + ex.Message); }
            return source;
        }

        static IEnumerable<Component> Particles(GameObject go) { return go.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Name == "ParticleSystem"); }

        // Only the particle system and its renderer stay: no children, colliders, audio or scripts.
        static void Strip(GameObject go)
        {
            for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                string n = c.GetType().Name;
                if (n == "ParticleSystem" || n == "ParticleSystemRenderer") continue;
                try { UnityEngine.Object.DestroyImmediate(c); } catch { }
            }
        }

        static readonly string[] Off = { "limitVelocityOverLifetime", "forceOverLifetime", "noise", "collision", "trigger", "subEmitters", "trails", "lights",
                                         "externalForces", "inheritVelocity", "rotationBySpeed", "sizeBySpeed", "colorBySpeed", "customData", "lifetimeByEmitterSpeed" };

        static void Setup(Component ps, SignalKind kind)
        {
            var main = Get(ps, "main");
            Set(main, "loop", true);
            Set(main, "duration", 5f);
            Set(main, "playOnAwake", true);
            Try(main, "startSize3D", false); Try(main, "startRotation3D", false);
            SetCurve(main, "startLifetime", SignalSmokeModel.Lifetime * 0.92f, SignalSmokeModel.Lifetime);
            SetCurve(main, "startSpeed", SignalSmokeModel.RiseMin, SignalSmokeModel.RiseMax);
            SetCurve(main, "startSize", SignalSmokeModel.StartSize * 0.85f, SignalSmokeModel.StartSize * 1.15f);
            SetCurve(main, "startRotation", 0f, 6.2832f);
            SetCurve(main, "gravityModifier", 0f, 0f);
            Set(main, "startColor", Activator.CreateInstance(Prop(main, "startColor").PropertyType, Color.white));
            Set(main, "maxParticles", SignalSmokeModel.MaxParticles);
            SetEnum(main, "simulationSpace", "World");
            SetEnum(main, "scalingMode", "Local");

            var em = Get(ps, "emission");
            Set(em, "enabled", true);
            SetCurve(em, "rateOverTime", SignalSmokeModel.Rate, SignalSmokeModel.Rate);
            Try(em, "rateOverDistance", Curve(Prop(em, "rateOverDistance").PropertyType, 0f));
            Try(em, "burstCount", 0);

            var sh = Get(ps, "shape");
            Set(sh, "enabled", true);
            SetEnum(sh, "shapeType", "Cone");
            Set(sh, "angle", SignalSmokeModel.ConeAngle);
            Set(sh, "radius", SignalSmokeModel.BaseRadius);
            Try(sh, "radiusThickness", 1f); Try(sh, "arc", 360f);
            Try(sh, "position", Vector3.zero); Try(sh, "rotation", Vector3.zero); Try(sh, "scale", Vector3.one);

            // A gentle sideways lean, the same way for every column this match.
            var vel = Get(ps, "velocityOverLifetime");
            Set(vel, "enabled", true);
            SetEnum(vel, "space", "World");
            float wa = (float)(windAngle * Math.PI / 180.0);
            SetCurve(vel, "x", Mathf.Cos(wa) * SignalSmokeModel.Wind, Mathf.Cos(wa) * SignalSmokeModel.Wind);
            SetCurve(vel, "y", 0f, 0f);
            SetCurve(vel, "z", Mathf.Sin(wa) * SignalSmokeModel.Wind, Mathf.Sin(wa) * SignalSmokeModel.Wind);
            foreach (var n in new[] { "orbitalX", "orbitalY", "orbitalZ", "radial" }) Try(vel, n, Curve(Prop(vel, "x").PropertyType, 0f));
            Try(vel, "speedModifier", Curve(Prop(vel, "x").PropertyType, 1f));

            var size = Get(ps, "sizeOverLifetime");
            Set(size, "enabled", true);
            Try(size, "separateAxes", false);
            var grow = new AnimationCurve(new Keyframe(0f, 1f / SignalSmokeModel.Spread), new Keyframe(1f, 1f));
            var sizeProp = Prop(size, "size");
            Set(size, "size", Activator.CreateInstance(sizeProp.PropertyType, SignalSmokeModel.Spread, grow));

            var c = SignalSmokeModel.Color(kind);
            var top = SignalSmokeModel.Lighten(c, SignalSmokeModel.TopLighten);
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Rgb(c), 0f), new GradientColorKey(Rgb(top), 1f) },
                SignalSmokeModel.AlphaKeys.Select(k => new GradientAlphaKey(k[1], k[0])).ToArray());
            var col = Get(ps, "colorOverLifetime");
            Set(col, "enabled", true);
            Set(col, "color", Activator.CreateInstance(Prop(col, "color").PropertyType, gr));

            foreach (var n in Off) { try { var m = Get(ps, n); Set(m, "enabled", false); } catch { } }

            var r = ps.GetComponent<Renderer>();
            if (r != null)
            {
                try { SetEnum(r, "renderMode", "Billboard"); } catch { }
                Try(r, "maxParticleSize", 2f);       // close up the puffs may fill the screen instead of shrinking
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // In-world smoke color from the model (not a UI color, so no design token).
        static Color Rgb(float[] c) { Color r = Color.white; r.r = c[0]; r.g = c[1]; r.b = c[2]; return r; }

        static float windAngle = UnityEngine.Random.Range(0f, 360f);

        // ---------------------------------------------------------------- reflection (module structs hold a pointer
        // to their particle system, so setting a property on the boxed copy changes the system)
        static System.Reflection.PropertyInfo Prop(object o, string p) { var pi = o.GetType().GetProperty(p); if (pi == null) throw new MissingMemberException(o.GetType().Name, p); return pi; }
        static object Get(object o, string p) { return Prop(o, p).GetValue(o, null); }
        static void Set(object o, string p, object v) { Prop(o, p).SetValue(o, v, null); }
        static void Try(object o, string p, object v) { try { Set(o, p, v); } catch { } }
        static void SetEnum(object o, string p, string name) { var pi = Prop(o, p); pi.SetValue(o, Enum.Parse(pi.PropertyType, name), null); }
        static object Curve(Type t, float v) { return Activator.CreateInstance(t, v); }
        static void SetCurve(object o, string p, float min, float max)
        {
            var pi = Prop(o, p);
            pi.SetValue(o, min == max ? Activator.CreateInstance(pi.PropertyType, min) : Activator.CreateInstance(pi.PropertyType, min, max), null);
        }
        static void Call(object o, string m) { var mi = o.GetType().GetMethod(m, Type.EmptyTypes); if (mi != null) mi.Invoke(o, null); }
        static void CallBool(object o, string m, bool b) { var mi = o.GetType().GetMethod(m, new[] { typeof(bool) }); if (mi != null) mi.Invoke(o, new object[] { b }); }
    }
}
