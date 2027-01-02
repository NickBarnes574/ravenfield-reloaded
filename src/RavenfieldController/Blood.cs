// Blood in the game: red for both sides, in Reloaded's low-poly look, instead of the game's paint in team colors (Nick, 2 Jan 2027).
// Shapes, colors and movement: BloodModel.cs.
//
//   - Every hit in the game asks DecalManager for drops and a splat. Ours starts there, so the game's own rules stay: how much blood a
//     hit gives, the setting "Blood" (all five choices) and scripts that switch it off or use the drops themselves.
//   - Spray and drops are drawn by LowPolyFx, with its setting on or off. Stains are our own flat meshes, 64 to a mesh; the oldest go first.
//   - A stain goes when what it lay on is gone (a house that collapsed).
//   - New: a pool under a body, which grows for a few seconds.
//   - Skeletons of the Halloween mode keep their white dust.
// Only pictures: no colliders, damage or sight. After an error: the game's own effect, colored red.
using System;
using System.Collections.Generic;
using HarmonyLib;
using Lua;
using Lua.Wrapper;
using UnityEngine;
using UnityEngine.Rendering;

namespace RavenfieldController
{
    internal static class Blood
    {
        const int PerMesh = 64, Corners = BloodShape.MaxFaces * 3, Solid = 1;      // layer 0: ground, buildings
        const int HitsPerFrame = 6, MaxWaiting = 40;
        static bool failed;
        static bool On { get { return !failed && LowPolyFx.Works; } }
        static BloodAmount Amount { get { return (BloodAmount)(int)BloodParticle.BLOOD_PARTICLE_SETTING; } }
        static bool Skeleton(int team) { return team == 1 && GameModeBase.activeGameMode is SpookOpsMode; }

        // ---------------------------------------------------------------- what happened, collected until the end of the frame
        sealed class Hit { public Vector3 At, Push; public int Team, Drops, Splats, Frame; }
        struct Landing { public V3 At, N, Along; public float T, Size, Stretch; public int Team; public Ramp Ramp; public bool Splash, Told; }
        struct Body { public Actor A; public float T; }
        static readonly List<Hit> hits = new List<Hit>(); static readonly List<Landing> landings = new List<Landing>(); static readonly List<Body> bodies = new List<Body>();
        static bool told; static int shown, stained, pooled;

        static void Count(Vector3 at, Vector3 push, int team, bool drop)
        {
            if (float.IsNaN(at.x + at.y + at.z)) return;
            Hit h = null; for (int i = hits.Count - 1; i >= 0 && h == null; i--) if (hits[i].Frame == Time.frameCount && hits[i].Team == team && (hits[i].At - at).sqrMagnitude < .0001f) h = hits[i];
            if (h == null) { if (hits.Count >= MaxWaiting) return; hits.Add(h = new Hit { At = at, Push = push, Team = team, Frame = Time.frameCount }); }
            if (drop) h.Drops++; else h.Splats++;
        }

        static V3 V(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static Vector3 U(V3 v) { return new Vector3(v.X, v.Y, v.Z); }
        static bool Look(V3 from, V3 way, float len, out V3 at, out V3 n)
        {
            RaycastHit h; bool hit = Physics.Raycast(U(from), U(way), out h, len, Solid, QueryTriggerInteraction.Ignore) && h.rigidbody == null;      // nothing sticks to things that move
            at = hit ? V(h.point) : from; n = hit ? V(h.normal) : new V3(0, 1f, 0); return hit;
        }
        static readonly BloodModel.Probe look = Look;

        static void Bleed(Hit h)
        {
            var sim = LowPolyFx.Sim; var amount = Amount; float zoom; var eye = LowPolyFx.Eye(out zoom); float away = Vector3.Distance(eye, h.At), d = away * zoom; if (d > BloodModel.Far) return;
            bool far = d > BloodModel.Near; var ramp = Skeleton(h.Team) ? Ramp.White : Ramp.Blood;
            var dir = h.Push.sqrMagnitude > .01f ? V(h.Push.normalized) : new V3(sim.R(-.5f, .5f), 1f, sim.R(-.5f, .5f)).Unit; var at = V(h.At); float s = BloodModel.Strength(h.Drops);
            bool close = away < BloodModel.InFace;      // your own wound
            if (h.Splats > 0 && !close) BloodModel.Spray(sim, ramp, at, dir, s, far);
            if (h.Drops == 0 || WaterLevel.IsInWater(h.At)) return;
            int drops = far ? 1 : Math.Min(h.Drops, 8), seen = far || close ? 0 : BloodModel.Shown(amount, drops);
            // one more that flies with the bullet: a splash on a wall right behind
            for (int i = 0; i < drops + (far || h.Drops < 3 ? 0 : 1); i++)
            {
                bool through = i == drops; V3 v = through ? dir * 14f : BloodModel.Throw(sim, dir, s), land, n, speed, along; float time;
                bool lands = BloodModel.Land(at, v, look, out land, out n, out time, out speed);
                if (through && (!lands || n.Y > .5f || (land - at).Length > 2.6f)) continue;
                if (i < seen) BloodModel.Drop(sim, ramp, at, v, lands ? time : Math.Min(time, 1.2f));
                if (!lands || landings.Count > 300) continue;
                float st = BloodModel.Stretch(n, speed, out along);
                landings.Add(new Landing { At = land, N = n, Along = along, T = Time.time + time, Size = BloodModel.SpotSize(sim, through ? 0 : i, s), Stretch = st, Team = h.Team, Ramp = ramp, Splash = through || i == 0, Told = through });
            }
        }

        static void Lands(Landing l)
        {
            if (!l.Told)      // scripts may want the drop for themselves
            {
                var e = RavenscriptManager.events != null ? RavenscriptManager.events.onBloodParticleLand : null;
                if (e != null) { e.Invoke(U(l.At), (WTeam)l.Team, true); if (e.isConsumed) return; }
            }
            if (WaterLevel.IsInWater(U(l.At))) return;
            Add(l.Splash ? splashes : spots, l.At, l.N, l.Along, l.Size, l.Stretch, l.Ramp, false);
        }

        static void Bodies()
        {
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                var b = bodies[i]; float t = Time.time - b.T;
                if (b.A == null || !b.A.dead || t > BloodModel.PoolLatest + 1f) { bodies.RemoveAt(i); continue; }
                if (t < BloodModel.PoolFrom || t < BloodModel.PoolLatest && b.A.ragdoll.IsRagdoll() && b.A.ragdoll.Velocity().sqrMagnitude > .25f) continue;      // still falling
                bodies.RemoveAt(i); var mid = b.A.CenterPosition(); float zoom; V3 at, n;
                if (Vector3.Distance(LowPolyFx.Eye(out zoom), mid) * zoom > BloodModel.Near || WaterLevel.IsInWater(mid)) continue;
                if (!Look(V(mid + Vector3.up * .2f), new V3(0, -1f, 0), 1.3f, out at, out n) || n.Y < .75f) continue;
                float turn = LowPolyFx.Sim.R(0f, 6.28f); var along = V3.Cross(n, new V3(Mathf.Cos(turn), 0f, Mathf.Sin(turn))).Unit;
                if (Add(pools, at, n, along, BloodModel.PoolSize(LowPolyFx.Sim), 1.15f, Skeleton(b.A.team) ? Ramp.White : Ramp.Blood, true)) pooled++;
            }
        }

        // ---------------------------------------------------------------- stains
        static readonly BloodShape[] splashes = Shapes(1, 10, BloodMark.Splash), spots = Shapes(40, 10, BloodMark.Spot), pools = Shapes(80, 5, BloodMark.Pool);
        static BloodShape[] Shapes(int seed, int n, BloodMark k) { var a = new BloodShape[n]; for (int i = 0; i < n; i++) a[i] = BloodShape.Make(seed + i, k); return a; }
        sealed class Sheet { public Mesh M; public GameObject Go; public readonly Vector3[] V = new Vector3[PerMesh * Corners], N = new Vector3[PerMesh * Corners]; public readonly Vector2[] Uv = new Vector2[PerMesh * Corners]; public bool Dirty; }
        struct Stain { public bool There; public Vector3 At, N; }
        sealed class Growing { public int Index, Stamp; public float T; public Vector3[] Full; public Vector3 Mid; }
        static GameObject root; static Sheet[] sheets = new Sheet[0]; static Stain[] stains = new Stain[0]; static int[] stamps = new int[0]; static int next, check; static float nextGrow;
        static readonly List<Growing> growing = new List<Growing>(); static readonly V3[] laid = new V3[80];

        static void Ready()
        {
            if (root != null) return;
            int q = Options.GetDropdown(OptionDropdown.Id.Quality), n = q == 0 ? 2 : q == 1 ? 6 : 12;      // meshes of 64, by the game's graphics quality as its own paint
            root = new GameObject("RL Blood"); root.transform.position = Vector3.zero; sheets = new Sheet[n]; stains = new Stain[n * PerMesh]; stamps = new int[n * PerMesh]; next = check = 0;
        }
        static Sheet Of(int i)
        {
            var s = sheets[i / PerMesh]; if (s != null) return s;
            s = sheets[i / PerMesh] = new Sheet { Go = new GameObject("Stains"), M = new Mesh { name = "RL blood stains" } }; s.Go.transform.SetParent(root.transform, false); s.M.MarkDynamic();
            var ix = new int[PerMesh * Corners]; for (int k = 0; k < ix.Length; k++) ix[k] = k;
            s.M.vertices = s.V; s.M.normals = s.N; s.M.uv = s.Uv; s.M.SetTriangles(ix, 0);
            s.Go.AddComponent<MeshFilter>().sharedMesh = s.M; var r = s.Go.AddComponent<MeshRenderer>(); r.sharedMaterial = LowPolyFx.Painted();
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return s;
        }

        static bool Add(BloodShape[] from, V3 at, V3 n, V3 along, float size, float stretch, Ramp ramp, bool grows)
        {
            Ready(); var b = from[(next * 7 + shown) % from.Length]; if (!BloodModel.Lay(b, at, n, along, size, stretch, look, laid, next)) return false;
            int i = next, off = i % PerMesh * Corners; next = (next + 1) % stains.Length; var s = Of(i); var normal = U(n); var mid = U(laid[0]); stamps[i]++;
            stains[i] = new Stain { There = true, At = U(at), N = normal }; int step = (int)((from == pools ? .9f : .72f + .03f * (i % 5)) * FxPaint.Steps);
            for (int k = 0; k < Corners; k += 3)
            {
                bool used = k < b.Tris.Length; Vector3 x = mid, y = mid, z = mid; Vector2 uv = Vector2.zero;
                if (used)
                {
                    x = U(laid[b.Tris[k]]); y = U(laid[b.Tris[k + 1]]); z = U(laid[b.Tris[k + 2]]);
                    if (float.IsNaN(x.x) || float.IsNaN(y.x) || float.IsNaN(z.x)) x = y = z = mid; else if (Vector3.Dot(Vector3.Cross(y - x, z - x), normal) < 0f) { var t = y; y = z; z = t; }      // seen from outside
                    uv = new Vector2((step * FxPaint.Cell + Mathf.Min(FxPaint.Cell - 1, (int)(b.Tone[k / 3] * FxPaint.Cell)) + .5f) / FxPaint.Width, ((FxPaint.Ramps - 1 - (int)ramp) * FxPaint.Cell + FxPaint.Cell * .5f + .5f) / FxPaint.Height);
                }
                s.V[off + k] = x; s.V[off + k + 1] = y; s.V[off + k + 2] = z; s.N[off + k] = s.N[off + k + 1] = s.N[off + k + 2] = normal; s.Uv[off + k] = s.Uv[off + k + 1] = s.Uv[off + k + 2] = uv;
            }
            if (grows)
            {
                var g = new Growing { Index = i, Stamp = stamps[i], T = Time.time, Full = new Vector3[Corners], Mid = mid }; Array.Copy(s.V, off, g.Full, 0, Corners); growing.Add(g); Grow(g, 0f);
            }
            s.Dirty = true; stained++; return true;
        }
        static void Grow(Growing g, float share)
        {
            var s = sheets[g.Index / PerMesh]; int off = g.Index % PerMesh * Corners; for (int k = 0; k < Corners; k++) s.V[off + k] = g.Mid + (g.Full[k] - g.Mid) * share; s.Dirty = true;
        }
        static void Remove(int i)
        {
            stains[i].There = false; stamps[i]++; var s = sheets[i / PerMesh]; int off = i % PerMesh * Corners; for (int k = 1; k < Corners; k++) s.V[off + k] = s.V[off]; s.Dirty = true;
        }

        static void Stains()
        {
            if (root == null) return;
            if (Time.time >= nextGrow && growing.Count > 0)
            {
                nextGrow = Time.time + .1f;
                for (int i = growing.Count - 1; i >= 0; i--) { var g = growing[i]; if (stamps[g.Index] != g.Stamp) { growing.RemoveAt(i); continue; } float a = Time.time - g.T; Grow(g, BloodModel.PoolShare(a)); if (a >= BloodModel.PoolTime) growing.RemoveAt(i); }
            }
            for (int k = 0; k < 3; k++)      // is the ground still there? All of them within a few seconds
            {
                check = (check + 1) % stains.Length; var s = stains[check]; V3 at, n;
                if (s.There && !Look(V(s.At + s.N * .2f), V(-s.N), .4f, out at, out n)) Remove(check);
            }
            foreach (var s in sheets) if (s != null && s.Dirty) { s.Dirty = false; s.M.vertices = s.V; s.M.normals = s.N; s.M.uv = s.Uv; s.M.RecalculateBounds(); }
        }

        // LateUpdate, before LowPolyFx draws.
        public static void Tick()
        {
            if (failed) return;
            try
            {
                var gm = GameManager.instance; if (gm == null || !gm.ingame) { if (root != null || hits.Count > 0 || landings.Count > 0 || bodies.Count > 0) Clear(); return; }
                if (!LowPolyFx.Works) { Clear(); return; }
                int n = Math.Min(hits.Count, HitsPerFrame);
                for (int i = 0; i < n; i++) { Bleed(hits[i]); shown++; }
                if (n > 0) { hits.RemoveRange(0, n); if (!told) { told = true; Plugin.Log.LogInfo("[Blood] first hit, setting " + Amount); } }
                for (int i = landings.Count - 1, done = 0; i >= 0 && done < 16; i--) if (Time.time >= landings[i].T) { var l = landings[i]; landings.RemoveAt(i); done++; Lands(l); }
                if (bodies.Count > 0) Bodies();
                Stains();
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Blood] stopped, the game's own effect in red from now on: " + e); try { Clear(); } catch { } }
        }

        static void Clear()
        {
            if (shown > 0) Plugin.Log.LogInfo("[Blood] " + shown + " hits, " + stained + " stains, " + pooled + " pools");
            hits.Clear(); landings.Clear(); bodies.Clear(); growing.Clear(); told = false; shown = stained = pooled = 0;
            foreach (var s in sheets) if (s != null && s.M != null) UnityEngine.Object.Destroy(s.M);
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; sheets = new Sheet[0]; stains = new Stain[0]; stamps = new int[0];
        }

        static Color Red { get { Color c = Color.white; var o = new float[4]; FxPaint.At(Ramp.Blood, .4f, .5f, .5f, o); c.r = o[0]; c.g = o[1]; c.b = o[2]; return c; } }      // the same paint, for the game's own effect

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(DecalManager), nameof(DecalManager.CreateBloodDrop))]
            [HarmonyPrefix]
            static bool Drop(Vector3 point, Vector3 baseVelocity, int team)
            {
                if (!On) return true;
                if (DecalManager.instance.emitBloodDrops) Count(point, baseVelocity, team, true);
                return false;
            }

            [HarmonyPatch(typeof(DecalManager), nameof(DecalManager.EmitBloodEffect))]
            [HarmonyPrefix]
            static bool Splat(Vector3 point, Vector3 baseVelocity, int team)
            {
                if (!On) return true;
                if (DecalManager.instance.emitSplatParticles) Count(point, baseVelocity, team, false);
                return false;
            }

            // Should ours ever stop, the game's paint is red too.
            [HarmonyPatch(typeof(DecalManager), nameof(DecalManager.SetBloodDecalColor))]
            [HarmonyPrefix]
            static void Paint(int team, ref Color color) { if (!Skeleton(team)) color = Red; }

            [HarmonyPatch(typeof(DecalManager), nameof(DecalManager.ResetDefaultDecalSettings))]
            [HarmonyPostfix]
            static void Reset() { DecalManager.SetBloodDecalColor(0, Red); DecalManager.SetBloodDecalColor(1, Red); }

            [HarmonyPatch(typeof(Actor), "Die", new[] { typeof(DamageInfo), typeof(bool) })]
            [HarmonyPrefix]
            static void Died(Actor __instance, bool isSilentKill)
            {
                if (!On || isSilentKill || bodies.Count > 60 || !BloodModel.Pools(Amount) || !DecalManager.instance.emitBloodDrops) return;
                if (!__instance.IsSeated()) bodies.Add(new Body { A = __instance, T = Time.time });
            }
        }
    }
}
