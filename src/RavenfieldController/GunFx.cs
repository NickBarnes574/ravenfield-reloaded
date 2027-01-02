// Gun shots in the low-poly look (Nick, 29 Dec 2026): a quick burst of hot, see-through gas on every shot, a small flame
// on some, and bullets as thin tracers or faint streaks. Shapes, amounts and chances: GunFxModel.cs, tested.
//
//   - Everything starts at the weapon's own muzzle point, so it fits every gun, Workshop ones and later models too.
//   - The game's own flash is hidden, not removed; its light and sound stay. A bullet's own picture is hidden the same way.
//   - Reloaded's silencers take the game's flash away (Silencers.cs); ours asks for itself whether a gun is silenced.
//   - Your own gun is drawn by a second camera with its own angle of view: Place() finds the same spot for the main one.
//   - Only pictures. Same switch as the explosions (Interface.LowPolyEffects); after an error it stops for good.
using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace RavenfieldController
{
    internal static class GunFx
    {
        const int MaxGas = 420;
        const float GasRange = 130f, FlameRange = 500f, RoundRange = 900f;     // m from the eye, scopes count as closer
        static bool failed;
        static bool On { get { return LowPolyFx.On && !failed; } }

        sealed class Gun { public GunFlash Kind, Plain; public bool Quiet, Ours; public float Blast; public int Shots; public float Last = -99f, Heat, Wisp; public Transform Muzzle; public bool Own; }
        static readonly Dictionary<Weapon, Gun> guns = new Dictionary<Weapon, Gun>();

        static readonly GasSim gas = new GasSim(MaxGas, 41);
        static readonly System.Random dice = new System.Random();
        static GameObject root; static ParticleSystem cloud; static Material thin; static bool drew;
        static readonly ParticleSystem.Particle[] list = new ParticleSystem.Particle[MaxGas];
        static readonly float[] look = new float[5];

        sealed class Flame { public GameObject Go; public MeshFilter Mesh; public Transform At; public bool Mine, Back; public float Until, Size, Behind; }
        static readonly List<Flame> flames = new List<Flame>();
        sealed class Round { public GameObject Go; public MeshFilter Mesh; public MeshRenderer Look; public Projectile P; public bool Tracer; public Vector3 From; }
        static readonly List<Round> rounds = new List<Round>(); static readonly Dictionary<Projectile, Round> flying = new Dictionary<Projectile, Round>();
        static readonly Dictionary<int, Mesh> flameMesh = new Dictionary<int, Mesh>(), roundMesh = new Dictionary<int, Mesh>(); static Mesh streak;

        // ---------------------------------------------------------------- shapes
        static Mesh Baked(GunMesh m, string name)
        {
            int n = m.V.Count; var v = new Vector3[n]; var no = new Vector3[n]; var uv = new Vector2[n]; var c = new Color32[n]; var ix = new int[n];
            for (int f = 0; f < m.Faces; f++)
            {
                int t = m.Tile[f], ramp = t / FxPaint.Steps, step = t % FxPaint.Steps;
                // the middle of one small square of that tile, half way down (FxPaint: rows count from the top)
                var at = new Vector2((step * FxPaint.Cell + Mathf.Min(FxPaint.Cell - 1, (int)(m.Tone[f] * FxPaint.Cell)) + .5f) / FxPaint.Width, ((FxPaint.Ramps - 1 - ramp) * FxPaint.Cell + FxPaint.Cell - 1.5f) / FxPaint.Height);
                for (int k = 0; k < 3; k++) { int i = f * 3 + k; v[i] = new Vector3(m.V[i].X, m.V[i].Y, m.V[i].Z); uv[i] = at; c[i] = White; ix[i] = i; }
                var nn = Vector3.Cross(v[f * 3 + 1] - v[f * 3], v[f * 3 + 2] - v[f * 3]).normalized; no[f * 3] = no[f * 3 + 1] = no[f * 3 + 2] = nn;
            }
            var mesh = new Mesh { name = name, vertices = v, normals = no, uv = uv, colors32 = c }; mesh.SetTriangles(ix, 0); mesh.RecalculateBounds(); return mesh;
        }
        static readonly Color32 White = new Color32(255, 255, 255, 255);
        static Mesh FlameMesh(GunFlash k, int variant)
        {
            int id = (int)k * 16 + variant; Mesh m; if (!flameMesh.TryGetValue(id, out m)) flameMesh[id] = m = Baked(GunFxModel.Flash(k, variant), "RL flame " + k + variant); return m;
        }
        static Mesh RoundMesh(Ramp r) { Mesh m; if (!roundMesh.TryGetValue((int)r, out m)) roundMesh[(int)r] = m = Baked(GunFxModel.Tracer(r, .45f), "RL tracer " + r); return m; }

        static bool Ready()
        {
            if (root != null) return true;
            if (thin == null)
            {
                var sh = Shader.Find("Sprites/Default");        // built into every Unity game: see-through, takes the color of each puff
                if (sh == null) { failed = true; Plugin.Log.LogWarning("[FX] guns: no see-through material, the game's own flashes stay"); return false; }
                // One small picture: the shade of a face by how far it looks down, and its own small difference.
                var t = new Texture2D(FxPaint.Cell, FxPaint.Cell, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < FxPaint.Cell; y++) for (int x = 0; x < FxPaint.Cell; x++) { byte b = (byte)(255f * Mathf.Clamp01(1f - .42f * y / (FxPaint.Cell - 1f) - .08f * x / (FxPaint.Cell - 1f))); t.SetPixel(x, y, new Color32(b, b, b, 255)); }
                t.Apply();
                thin = new Material(sh) { name = "RL gun gas", mainTexture = t, hideFlags = HideFlags.HideAndDontSave };
            }
            root = new GameObject("RL Gun effects");
            var g = new GameObject("Gas"); g.SetActive(false); g.transform.SetParent(root.transform, false);
            cloud = g.AddComponent<ParticleSystem>();
            var main = cloud.main; main.playOnAwake = false; main.loop = true; main.maxParticles = MaxGas; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0f; main.startLifetime = 1000f; main.startRotation3D = true; main.startSize3D = true;
            var em = cloud.emission; em.enabled = false; var s = cloud.shape; s.enabled = false;
            var r = g.GetComponent<ParticleSystemRenderer>(); var shapes = new Mesh[4]; for (int i = 0; i < 4; i++) shapes[i] = LowPolyFx.Shape(FxMesh.Lump(i + 1), "RL gas " + i);
            r.renderMode = ParticleSystemRenderMode.Mesh; r.SetMeshes(shapes); r.alignment = ParticleSystemRenderSpace.World; r.sharedMaterial = thin; r.sortMode = ParticleSystemSortMode.Distance; r.enableGPUInstancing = false;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 1000f; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            g.SetActive(true); cloud.Play();
            if (streak == null) streak = Baked(GunFxModel.Tracer(Ramp.White, .45f), "RL streak");
            Plugin.Log.LogInfo("[FX] gun effects ready");
            return true;
        }
        static GameObject Piece(string name, Material m, out MeshFilter mf, out MeshRenderer mr)
        {
            var g = new GameObject(name); g.transform.SetParent(root.transform, false); mf = g.AddComponent<MeshFilter>(); mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off; return g;
        }

        // ---------------------------------------------------------------- your own gun
        static bool InHands(Weapon w, out Camera main, out Camera hands)
        {
            main = hands = null; var c = LocalPlayer.controller; if (c == null || w.user == null || w.user.aiControlled || w is MountedWeapon) return false;
            main = c.GetActiveCamera(); hands = c.fpViewModelCamera;
            return main != null && main == c.fpCamera && main.enabled && hands != null && hands.isActiveAndEnabled && LowPolyFx.Watcher == null;
        }
        // Where the main camera has to draw something so that it sits at a point of the gun in your hands; k = how large there.
        static Vector3 Place(Vector3 at, Camera main, Camera hands, out float k)
        {
            k = Mathf.Tan(main.fieldOfView * .5f * Mathf.Deg2Rad) / Mathf.Tan(hands.fieldOfView * .5f * Mathf.Deg2Rad);
            var v = hands.transform.InverseTransformPoint(at); v.x *= k; v.y *= k; return main.transform.TransformPoint(v);
        }

        // ---------------------------------------------------------------- a shot
        static Gun Of(Weapon w)
        {
            Gun g; bool quiet = Silencers.IsSilenced(w);
            if (guns.TryGetValue(w, out g) && g.Quiet == quiet) return g;
            var n = new Gun { Quiet = quiet }; if (g != null) { n.Shots = g.Shots; n.Last = g.Last; n.Heat = g.Heat; }
            var c = w.configuration; var p = c != null && c.projectilePrefab != null ? c.projectilePrefab.GetComponent<Projectile>() : null;
            n.Ours = p != null && !(w is ThrowableWeapon) && !w.IsMeleeWeapon() && !(p is GrenadeProjectile && ((GrenadeProjectile)p).configuration.speed < 25f) && !(p is RigidbodyProjectile && !(p is GrenadeProjectile)) && !(p is RemoteDetonatedProjectile) && p.configuration.speed > 20f;
            if (n.Ours)
            {
                var e = p as ExplodingProjectile; var entry = w.weaponEntry; var gr = p as GrenadeProjectile;
                float blast = e != null && e.explosionConfiguration != null ? Mathf.Max(e.explosionConfiguration.damageRange, e.explosionConfiguration.balanceRange) : gr != null ? 5f : 0f;
                n.Blast = blast;
                bool rocket = p is Rocket || e != null && e.trailParticles != null && blast > 1f && !(w is MountedWeapon) && entry != null && entry.type == WeaponManager.WeaponEntry.LoadoutType.AntiArmor && p.configuration.speed < 260f;      // a grenade launcher counts as anti-armor too, but its grenade has no motor
                n.Kind = GunFxModel.KindOf(quiet, w is MountedWeapon, rocket, blast, p.configuration.speed, p.configuration.damage, c.projectilesPerShot, c.auto, entry != null && entry.slot == WeaponManager.WeaponSlot.Secondary, c.ammo);
                n.Plain = quiet ? GunFxModel.KindOf(false, w is MountedWeapon, rocket, blast, p.configuration.speed, p.configuration.damage, c.projectilesPerShot, c.auto, entry != null && entry.slot == WeaponManager.WeaponSlot.Secondary, c.ammo) : n.Kind;
                if (guns.Count < 60 && g == null && named.Add(w.name)) Plugin.Log.LogInfo("[FX] gun " + w.name.Replace("(Clone)", "") + ": " + n.Kind);
            }
            return guns[w] = n;
        }
        // What kind of gun it is, silencer or not (the crosshair). False = a knife, a grenade, a tool.
        // blast: how far its round's explosion reaches, 0 = a bullet.
        public static bool Look(Weapon w, out GunFlash kind, out float blast) { var g = Of(w); kind = g.Plain; blast = g.Blast; return g.Ours; }
        static readonly HashSet<string> named = new HashSet<string>();

        static void Shot(Weapon w, Gun g, Transform muzzle, Vector3 aim)
        {
            float now = Time.time, since = now - g.Last; g.Last = now; g.Heat = GunFxModel.Heat(g.Heat, since, g.Kind); g.Muzzle = muzzle;
            float zoom; var eye = LowPolyFx.Eye(out zoom); float away = Vector3.Distance(eye, muzzle.position), d = away * zoom; if (d > FlameRange || !Ready()) return;
            Camera main, hands; bool mine = InHands(w, out main, out hands); float k = 1f; var at = muzzle.position; if (mine) at = Place(at, main, hands, out k);
            var f = mine ? main.transform.TransformDirection(hands.transform.InverseTransformDirection(muzzle.forward)) : muzzle.forward;
            if (Vector3.Dot(f, aim) < .8f) f = aim.normalized;      // some Workshop guns have a muzzle point that looks elsewhere
            bool rocket = g.Kind == GunFlash.Rocket, burns = dice.NextDouble() < GunFxModel.Chance(g.Kind, since);
            bool mounted = w is MountedWeapon; RaycastHit h;
            // Looking along the barrel: your own gun in first person, or a vehicle's from the driver's or gunner's place.
            var c = LocalPlayer.controller; bool own = c != null && w.user != null && !w.user.aiControlled; g.Own = own;
            bool along = mine || own && c.firstPerson && LowPolyFx.Watcher == null && away < 9f && Vector3.Dot((at - eye).normalized, f) > .8f;
            bool aiming = along && w.aiming, scope = aiming && !mounted && (w.configuration.scopeAimObject != null || zoom < .35f);      // a rifle zooms in a little too, that is no scope
            float share = 1f, thick = 1f, life = 1f;
            if (aiming && !mounted && named.Add("aim " + w.name)) Plugin.Log.LogInfo("[FX] aiming " + w.name.Replace("(Clone)", "") + ": view " + (zoom * 60f).ToString("0") + (scope ? ", through a scope" : ""));
            if (along) GunFxModel.InView(g.Kind, mounted, aiming, scope, out share, out thick, out life);
            if (burns && !scope) Burn(g.Kind, muzzle, f, mine, false, 0f, d);
            if (d < GasRange && (own || gas.Count < MaxGas * .7f)) Puff(g.Kind, at, f, k, along ? share : own || d < 25f ? .8f : d < 60f ? .5f : .3f, thick, life, g.Heat);
            float tube = mounted ? MountTubes.Long(w) : 1.1f;      // 0 = not one of our launchers: a vehicle's rocket pods keep their own look
            if (rocket && tube > 0f)
            {
                // out of the back, unless there is a wall right behind
                var rear = muzzle.position - f * tube;
                if (!Physics.Raycast(rear, -f, .8f, 1))
                {
                    Burn(GunFlash.Backblast, muzzle, f, mine, true, tube, d);
                    if (d < GasRange * 2f) Puff(GunFlash.Backblast, rear, -f, 1f, d < 60f ? 1f : .5f, 1f, 1f, 0f);
                    if (d < GasRange && Physics.Raycast(rear, Vector3.down, out h, 3f, 1)) GunFxModel.Dust(LowPolyFx.Sim, GunFlash.Backblast, rear.x, h.point.y, rear.z, -f.x, -f.z);
                }
            }
            if (g.Kind == GunFlash.Cannon && d < GasRange * 2f && Physics.Raycast(at, Vector3.down, out h, 3.2f, 1)) GunFxModel.Dust(LowPolyFx.Sim, g.Kind, at.x, h.point.y, at.z, f.x, f.z);
        }
        static V3 Of(Vector3 v) { return new V3(v.x, v.y, v.z); }
        static void Puff(GunFlash kind, Vector3 at, Vector3 f, float k, float share, float thick, float life, float heat)
        {
            int first = gas.Count; GunFxModel.Gas(gas, kind, Of(at), Of(f), Mathf.Abs(f.y) > .95f ? new V3(1, 0, 0) : new V3(0, 1, 0), share, heat);
            if (thick != 1f || life != 1f) for (int i = first; i < gas.Count; i++) { gas.P[i].Thick *= thick; gas.P[i].Life *= life; }
            if (k < .99f || k > 1.01f) for (int i = first; i < gas.Count; i++) { gas.P[i].From *= k; gas.P[i].To *= k; gas.P[i].V = gas.P[i].V * k; gas.P[i].Lift *= k; }
        }
        static void Burn(GunFlash kind, Transform muzzle, Vector3 f, bool mine, bool back, float behind, float d)
        {
            Flame x = null; foreach (var o in flames) if (o.Until <= Time.time) { x = o; break; }
            if (x == null)
            {
                if (flames.Count >= 32) return;
                MeshRenderer mr; x = new Flame(); x.Go = Piece("Flame", LowPolyFx.Painted(), out x.Mesh, out mr); flames.Add(x);
            }
            x.Mesh.sharedMesh = FlameMesh(kind, dice.Next(GunFxModel.Variants)); x.At = muzzle; x.Mine = mine; x.Back = back; x.Behind = behind;
            x.Size = (.6f + .5f * (float)dice.NextDouble()) * Mathf.Clamp(d / 90f, 1f, 2.5f);      // from far away a dot would not be seen
            x.Until = Time.time + Mathf.Max(GunFxModel.Life(kind), Time.deltaTime * 1.2f);          // at least one picture
            Follow(x, f); x.Go.transform.Rotate(0f, 0f, 360f * (float)dice.NextDouble(), Space.Self); x.Go.SetActive(true);
        }
        static void Follow(Flame x, Vector3 f)
        {
            float k = 1f; var at = x.At.position; Camera main = null, hands = null;
            if (x.Mine) { var c = LocalPlayer.controller; if (c != null) { main = c.fpCamera; hands = c.fpViewModelCamera; } if (main != null && hands != null && !x.Back) at = Place(at, main, hands, out k); }
            var t = x.Go.transform;
            if (f != Vector3.zero) t.rotation = Quaternion.LookRotation(x.Back ? -f : f);
            t.position = x.Back ? at + t.forward * x.Behind : at; t.localScale = Vector3.one * (x.Size * k);
        }

        // ---------------------------------------------------------------- bullets
        struct Own { public Renderer[] R; public Ramp Ramp; public bool Colored, Leave; }
        static readonly Dictionary<Projectile, Own> own = new Dictionary<Projectile, Own>();
        static Own Its(Projectile p)
        {
            Own o; if (own.TryGetValue(p, out o)) return o;
            o.Ramp = Ramp.Ember; var l = new List<Renderer>(); Color c = Color.white; float best = 0f;
            var ex = p as ExplodingProjectile;
            foreach (var r in p.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer) { o.Leave = true; break; }      // a Workshop round with an effect of its own (lasers and the like)
                var ps = r is ParticleSystemRenderer ? r.GetComponent<ParticleSystem>() : null;      // a round's mesh can share its object with its explosion
                if (ps != null)
                {
                    // An explosive round carries its explosion with it; only what plays in flight counts, and rockets' trails are not ours.
                    if (ex != null && (Under(r, ex.impactParticles) || Under(r, ex.trailParticles) || ex.activateOnExplosion != null && r.transform.IsChildOf(ex.activateOnExplosion.transform))) continue;
                    if (!ps.main.playOnAwake || !ps.gameObject.activeInHierarchy) continue;
                    if (LowPolyFx.Strange(ps, false)) { o.Leave = true; break; }
                }
                if (!r.enabled && !(ex != null && ex.renderers != null && Array.IndexOf(ex.renderers, r) >= 0)) continue; l.Add(r);      // off since its last explosion, on again in a moment
                var m = r.sharedMaterial; var t = r as TrailRenderer;
                foreach (var x in new[] { t != null ? t.startColor : Color.white, Tint(m, "_EmissionColor"), Tint(m, "_TintColor"), Tint(m, "_Color") }) { float h, s, v; Color.RGBToHSV(x, out h, out s, out v); if (s * Mathf.Min(1f, v) > best) { best = s * Mathf.Min(1f, v); c = x; } }
            }
            // Red and green rounds and the like keep their color; the usual yellow and orange ones become ours.
            float hh, ss, vv; Color.RGBToHSV(c, out hh, out ss, out vv); hh *= 360f;
            if (best > .55f && (hh < 14f || hh > 68f)) { o.Colored = true; o.Ramp = hh < 14f || hh > 335f ? Ramp.Red : hh < 170f ? Ramp.Green : hh < 255f ? Ramp.Blue : Ramp.Purple; }
            o.R = l.ToArray(); own[p] = o;
            if (named.Add("round " + p.name)) Plugin.Log.LogInfo("[FX] round " + p.name.Replace("(Clone)", "") + ": " + string.Join(", ", l.ConvertAll(r => r.GetType().Name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name + " (" + r.sharedMaterial.shader.name + ")" : "none")).ToArray()) + (o.Leave ? " left alone" : o.Colored ? " " + o.Ramp : ""));
            return o;
        }
        static bool Under(Component c, Component top) { return top != null && c.transform.IsChildOf(top.transform); }
        static Color Tint(Material m, string n) { return m != null && m.HasProperty(n) ? m.GetColor(n) : Color.white; }

        static void Launch(Projectile p)
        {
            var type = p.GetType(); if (type != typeof(Projectile) && !((type == typeof(ExplodingProjectile) || type == typeof(ProximityFuzeProjectile)) && p.configuration.speed > 150f)) return;
            if (Bolts.Is(p)) return;      // a crossbow's bolt is seen as it is, and draws no line
            Round x; if (flying.TryGetValue(p, out x)) Land(x);
            foreach (var l in lines) if (ReferenceEquals(l.P, p)) l.P = null;      // rounds are reused: the old line fades by itself
            if (!On) { Own was; if (own.TryGetValue(p, out was) && was.R != null) { foreach (var r in was.R) if (r != null) r.enabled = true; own.Remove(p); } return; }
            var o = Its(p); if (o.Leave || !Ready()) return;
            foreach (var r in o.R) if (r != null) r.enabled = false;
            float zoom; if (Vector3.Distance(LowPolyFx.Eye(out zoom), p.transform.position) * zoom > RoundRange) return;
            var w = p.sourceWeapon; bool tracer = o.Colored || type != typeof(Projectile);
            if (!tracer && w != null) { var g = Of(w); tracer = GunFxModel.IsTracer(g.Kind, g.Shots); }
            x = null; foreach (var i in rounds) if (i.P == null) { x = i; break; }
            if (x == null) { if (rounds.Count >= 160) return; x = new Round(); x.Go = Piece("Round", thin, out x.Mesh, out x.Look); x.Go.SetActive(false); rounds.Add(x); }
            x.P = p; x.Tracer = tracer; x.From = p.transform.position; x.Mesh.sharedMesh = tracer ? RoundMesh(o.Ramp) : streak; x.Look.sharedMaterial = tracer ? LowPolyFx.Painted() : Faint();
            flying[p] = x;
            if (type != typeof(Projectile) && w is MountedWeapon) { var kind = Of(w).Kind; if (GunFxModel.LineLife(kind, p.configuration.speed) > 0f) Draw(p, kind); }
        }
        static Material faint;
        static Material Faint() { if (faint == null) { Color c = Color.white; c.g = .95f; c.b = .84f; c.a = .75f; faint = new Material(thin.shader) { name = "RL bullet streak", color = c, hideFlags = HideFlags.HideAndDontSave }; } return faint; }      // in-world color, not UI
        static void Land(Round x) { if (!ReferenceEquals(x.P, null)) flying.Remove(x.P); x.P = null; if (x.Go != null) x.Go.SetActive(false); }

        // ---------------------------------------------------------------- the line a shell leaves
        // Nick, 2 Jan 2027: no rocket smoke behind turret shots, at most something like the sniper's trail in Halo. A thin pale line from the
        // muzzle to the round, as wide on the screen near and far, that thins out within a second. Numbers: GunFxModel.Line*.
        sealed class Line { public GameObject Go; public LineRenderer R; public Projectile P; public GunFlash Kind; public float Life; public readonly List<Vector3> At = new List<Vector3>(); public readonly List<float> Born = new List<float>(); }
        static readonly List<Line> lines = new List<Line>(); static Material pale; static readonly Keyframe[] wide3 = new Keyframe[3];
        static void Draw(Projectile p, GunFlash kind)
        {
            Line l = null; foreach (var i in lines) if (i.At.Count == 0) { l = i; break; }
            if (l == null)
            {
                if (lines.Count >= 48) return;
                if (pale == null) pale = new Material(thin.shader) { name = "RL shell line", hideFlags = HideFlags.HideAndDontSave };
                l = new Line { Go = new GameObject("Shell line") }; l.Go.transform.SetParent(root.transform, false); l.R = l.Go.AddComponent<LineRenderer>(); l.R.sharedMaterial = pale; l.R.useWorldSpace = true; l.R.alignment = LineAlignment.View;
                l.R.shadowCastingMode = ShadowCastingMode.Off; l.R.receiveShadows = false; l.R.lightProbeUsage = LightProbeUsage.Off; l.R.reflectionProbeUsage = ReflectionProbeUsage.Off; lines.Add(l);
            }
            l.P = p; l.Kind = kind; l.Life = GunFxModel.LineLife(kind, p.configuration.speed); l.R.enabled = false; var at = p.transform.position;
            l.At.Add(at); l.At.Add(at); l.Born.Add(Time.time); l.Born.Add(Time.time);      // the last point is where the round is now
        }
        static void Lines(Vector3 eye, float zoom, float now)
        {
            bool any = false; foreach (var l in lines) if (l.At.Count > 0) { any = true; break; }
            if (!any) return; Light();
            foreach (var l in lines)
            {
                int n = l.At.Count; if (n == 0) continue;
                if (!ReferenceEquals(l.P, null))
                {
                    if (l.P == null) l.P = null;
                    else
                    {
                        l.At[n - 1] = l.P.transform.position; l.Born[n - 1] = now; if (!l.P.isActiveAndEnabled) l.P = null;      // it has gone off: this is where
                        else if ((l.At[n - 1] - l.At[n - 2]).sqrMagnitude > 225f) { l.At.Add(l.At[n - 1]); l.Born.Add(now); n++; }
                    }
                }
                while (n > 1 && now - l.Born[1] >= l.Life) { l.At.RemoveAt(0); l.Born.RemoveAt(0); n--; }
                if (n < 2 || now - l.Born[n - 1] >= l.Life) { l.At.Clear(); l.Born.Clear(); l.P = null; l.R.enabled = false; continue; }
                Vector3 a = l.At[0], b = l.At[n - 1], ab = b - a; float len = ab.magnitude; if (len < .5f) { l.R.enabled = false; continue; }
                l.R.positionCount = n; for (int i = 0; i < n; i++) l.R.SetPosition(i, l.At[i]);
                // As wide as its distance asks for at both ends and where it passes the eye, straight in between.
                float mid = Mathf.Clamp(Vector3.Dot(eye - a, ab) / (len * len), .01f, .99f), old = now - l.Born[0], young = now - l.Born[n - 1];
                float w0 = GunFxModel.LineWide(Vector3.Distance(eye, a) * zoom, old), w1 = GunFxModel.LineWide(Vector3.Distance(eye, a + ab * mid) * zoom, Mathf.Lerp(old, young, mid)), w2 = GunFxModel.LineWide(Vector3.Distance(eye, b) * zoom, young);
                float s1 = (w1 - w0) / mid, s2 = (w2 - w1) / (1f - mid); wide3[0] = new Keyframe(0f, w0, s1, s1); wide3[1] = new Keyframe(mid, w1, s1, s2); wide3[2] = new Keyframe(1f, w2, s2, s2); l.R.widthCurve = new AnimationCurve(wide3);
                Color c = lit; c.a = GunFxModel.LineThick(l.Kind, old, l.Life); l.R.startColor = c; c.a = GunFxModel.LineThick(l.Kind, young, l.Life); l.R.endColor = c; l.R.enabled = true;
            }
        }

        // ---------------------------------------------------------------- every frame, after everything has moved
        public static void Tick()
        {
            if (failed) return;
            var gm = GameManager.instance;
            if (gm == null || !gm.ingame) { if (root != null || guns.Count > 0 || own.Count > 0) Clear(); return; }
            if (root == null) return;
            try
            {
                float now = Time.time, dt = Mathf.Min(Time.deltaTime, .1f);
                foreach (var x in flames)
                {
                    if (!x.Go.activeSelf) continue;
                    if (now >= x.Until || x.At == null) { x.Until = 0f; x.Go.SetActive(false); } else Follow(x, Vector3.zero);
                }
                float zoom; var eye = LowPolyFx.Eye(out zoom);
                foreach (var x in rounds)
                {
                    if (ReferenceEquals(x.P, null)) continue;
                    if (x.P == null || !x.P.isActiveAndEnabled) { Land(x); continue; }
                    var t = x.P.transform; float flown = Vector3.Distance(x.From, t.position); if (flown < .5f || x.P.velocity == Vector3.zero) continue;
                    var me = x.Go.transform; me.position = t.position; me.rotation = Quaternion.LookRotation(x.P.velocity);
                    float wide = GunFxModel.Wide(x.Tracer, Vector3.Distance(eye, t.position) * zoom); me.localScale = new Vector3(wide, wide, GunFxModel.Long(x.Tracer, x.P.velocity.magnitude, flown));
                    if (!x.Go.activeSelf) x.Go.SetActive(true);
                }
                Lines(eye, zoom, now);
                if (dt > 0f) { Wisps(eye, now, dt); gas.Step(dt); }
                Draw(eye);
            }
            catch (Exception e) { Stop(e); }
        }

        // A hot barrel goes on smoking for a moment after the last shot.
        static void Wisps(Vector3 eye, float now, float dt)
        {
            foreach (var p in guns)
            {
                var g = p.Value; if (g.Heat < .3f || p.Key == null) continue;
                float since = now - g.Last; if (since < .15f) continue;
                float heat = GunFxModel.Cool(g.Heat, since); if (heat < .22f || since > 4f) { g.Heat = heat; g.Last = now; continue; }
                if (g.Muzzle == null || !g.Muzzle.gameObject.activeInHierarchy || gas.Count > MaxGas * .7f || !g.Own && (g.Muzzle.position - eye).sqrMagnitude > 900f) continue;
                g.Wisp += dt * 14f; if (g.Wisp < 1f) continue; g.Wisp = Mathf.Min(1f, g.Wisp - 1f);
                float k = 1f; var at = g.Muzzle.position; Camera main, hands; if (InHands(p.Key, out main, out hands)) { if (p.Key.aiming && main.fieldOfView < 21f) continue; at = Place(at, main, hands, out k); }
                GunFxModel.Wisp(gas, Of(at), heat, k);
            }
        }

        static float litAt = -9f; static Color lit;
        static void Light()
        {
            if (Time.time - litAt <= 1f && Time.time >= litAt) return;
            litAt = Time.time; var sun = RenderSettings.sun; lit = RenderSettings.ambientLight; if (RenderSettings.ambientMode != AmbientMode.Flat) lit = RenderSettings.ambientSkyColor * RenderSettings.ambientIntensity;
            lit *= .8f; if (sun != null && sun.isActiveAndEnabled) lit += sun.color * sun.intensity * .75f;
            float top = Mathf.Max(lit.r, Mathf.Max(lit.g, lit.b)); if (top > 1f) lit *= 1f / top;
            lit.r = Mathf.Max(lit.r, .05f); lit.g = Mathf.Max(lit.g, .05f); lit.b = Mathf.Max(lit.b, .06f);
        }
        static void Draw(Vector3 eye)
        {
            if (gas.Count == 0 && !drew) return;
            Light();
            for (int i = 0; i < gas.Count; i++)
            {
                var p = gas.P[i]; GasSim.LookAt(ref gas.P[i], look); float size = GasSim.SizeAt(ref gas.P[i]), near = Vector3.Distance(eye, new Vector3(p.At.X, p.At.Y, p.At.Z)); float g = look[3]; Color c = lit;
                c.r = look[0] * (lit.r + (1f - lit.r) * g); c.g = look[1] * (lit.g + (1f - lit.g) * g); c.b = look[2] * (lit.b + (1f - lit.b) * g); c.a = look[4] * Mathf.Clamp01((near - size * .8f) / (size * 1.5f));      // never a wall of smoke right at the eye
                float speed = p.V.Length, long_ = GunFxModel.Stretch(speed); var turn = new Vector3(p.Tilt, p.Turn, 0f);
                if (long_ > 1.05f) turn = Quaternion.LookRotation(new Vector3(p.V.X, p.V.Y, p.V.Z)).eulerAngles;
                list[i] = new ParticleSystem.Particle { position = new Vector3(p.At.X, p.At.Y, p.At.Z), startSize3D = new Vector3(size, size, size * long_), startColor = c, startLifetime = 1000f, remainingLifetime = 500f, randomSeed = (uint)(p.Mesh + 1) * 2654435761u, rotation3D = turn };
            }
            cloud.SetParticles(list, gas.Count); drew = gas.Count > 0;
        }

        static void Clear()
        {
            foreach (var o in own.Values) if (o.R != null) foreach (var r in o.R) if (r != null) r.enabled = true;
            own.Clear(); guns.Clear(); flying.Clear(); flames.Clear(); rounds.Clear(); lines.Clear(); gas.Count = 0; drew = false; litAt = -9f;
            if (root != null) UnityEngine.Object.Destroy(root); root = null; cloud = null;
        }
        static void Stop(Exception e) { failed = true; try { Clear(); } catch { } Plugin.Log.LogWarning("[FX] guns stopped, the game's own flashes from now on: " + e); }

        // ---------------------------------------------------------------- hooks
        [HarmonyPatch]
        internal static class Patches
        {
            static readonly System.Reflection.FieldInfo flash = AccessTools.Field(typeof(Weapon), "muzzleFlash");
            static Transform Muzzle(Weapon w, int i) { var m = w.configuration.muzzles; var t = m != null && i >= 0 && i < m.Length ? m[i] : null; return t != null ? t : w.transform; }

            [HarmonyPatch(typeof(Weapon), "FireFromMuzzle")]
            [HarmonyPrefix]
            static void Before(Weapon __instance)
            {
                try { if (On) Of(__instance).Shots++; } catch (Exception e) { Stop(e); }
            }

            [HarmonyPatch(typeof(Weapon), "FireFromMuzzle")]
            [HarmonyPostfix]
            static void After(Weapon __instance, int muzzleIndex, Vector3 direction, bool useMuzzleDirection)
            {
                try
                {
                    var t = Muzzle(__instance, muzzleIndex); var all = flash.GetValue(__instance) as Dictionary<Transform, ParticleSystem>; ParticleSystem ps = null; if (all != null) all.TryGetValue(t, out ps);
                    if (!On) { if (ps != null) LowPolyFx.ShowAll(ps.gameObject); return; }
                    if (GunKit.IsBow(__instance)) return; var g = Of(__instance); if (!g.Ours || ps != null && LowPolyFx.Strange(ps, true)) return;
                    if (ps != null) LowPolyFx.HideAll(ps.gameObject);
                    Shot(__instance, g, t, useMuzzleDirection ? t.forward : direction);
                }
                catch (Exception e) { Stop(e); }
            }

            [HarmonyPatch(typeof(Projectile), nameof(Projectile.StartTravelling))]
            [HarmonyPostfix]
            static void Fired(Projectile __instance) { if (failed) return; try { Launch(__instance); } catch (Exception e) { Stop(e); } }

            // An explosive round switches its own pictures on again after that.
            [HarmonyPatch(typeof(ExplodingProjectile), nameof(ExplodingProjectile.StartTravelling))]
            [HarmonyPostfix]
            static void FiredShell(ExplodingProjectile __instance)
            {
                if (!On) return;
                try { Own o; if (own.TryGetValue(__instance, out o) && !o.Leave && o.R != null) foreach (var r in o.R) if (r != null) r.enabled = false; } catch (Exception e) { Stop(e); }
            }
        }
    }
}
