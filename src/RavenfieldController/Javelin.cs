// Our own Javelin in the hands, in flight and before the eye, in place of the game's SCALPEL. Numbers, poses and the sight's drawing:
// JavelinModel.cs (tested); models: assets/weapons/javelin.bin (docs/weapons/source/jav.py, expjav.py); the heat picture: HeatView.cs.
//   - The game's launcher stays underneath: its animations, its sounds (the lock tones too) and its lock. Only its meshes come off.
//   - Ours is longer than the game's and held by its two grips: the arms reach there from the shoulders, as for the binoculars, and the
//     left fist is the right one in a mirror. After the game's animations.
//   - The lock is the game's own TargetTracker, with a narrow cone so that you choose the vehicle. Flares still break it.
//   - Top or direct attack: the game's missile can do both, but only takes the straight way to aircraft. Ours does when you say so, and
//     by itself when the target is too close to drop on.
//   - Its missile is a copy of the game's with our model and damage. Blast, smoke and the sway of its flight are the same as before.
// Like our guns: only in single player and off with Game.CustomGuns. Soldiers who carry one show ours too, but keep the game's numbers.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.JavelinModel;

namespace RavenfieldController
{
    internal static class Javelin
    {
        const string Prefab = "Javelin", Body = "Javelin", Outside = "Javelin (remake)_low", File = "javelin";
        class Tube { public Weapon W; public Transform Launcher; public GameObject Nose; public Binoculars.Arm Right, Left; public Vector3 RightFrom, LeftFrom; public Transform[] RightFingers, LeftFingers; public ScopeView View; public float Aim; }

        static readonly List<Tube> tubes = new List<Tube>(); static ScopeZoom zoom; static bool top = true, failed;
        static Mesh launcher, nose, missile, outside; static Sprite picture; static readonly GameObject[] rounds = new GameObject[2];
        static readonly FieldInfo altSights = AccessTools.Field(typeof(Weapon), "hasAlternateSightModes"), cone = AccessTools.Field(typeof(TargetTracker), "dotFov"), locking = AccessTools.Field(typeof(TargetTracker), "lockTargetAction");

        static bool On { get { return GunKit.On && !failed; } }
        public static bool Is(Entry e) { return On && e != null && e.prefab != null && e.prefab.name == Prefab && (e.sourceMod == null || e.sourceMod.isOfficialContent); }
        public static bool Called(string name)
        {
            if (!On || WeaponManager.instance == null || string.IsNullOrEmpty(name)) return false;
            foreach (var e in WeaponManager.instance.allWeapons) if (e != null && e.name == name) return Is(e);
            return false;
        }
        public static Sprite Picture { get { if (picture == null) { var t = Glyphs.Resource("art.javelin.png"); if (t != null) picture = Kit.Sprite(t); } return picture; } }

        static Tube Held { get { var a = LocalPlayer.actor; if (tubes.Count == 0 || a == null || a.dead || a.activeWeapon == null) return null; foreach (var t in tubes) if (t.W == a.activeWeapon) return t; return null; } }
        public static bool InHand { get { return Held != null; } }
        public static bool Looking { get { var t = Held; return t != null && Scopes.Behind(t.W); } }
        public static bool Top { get { return top; } }
        // A tap of D-pad left or of the gun light's key (GunKit.Tap), or from the gun wheel.
        public static void Switch() { top = !top; shown = null; if (!Looking) Toast.Show(top ? "Top attack" : "Direct attack"); ControlHints.Used(Hint.TopDirect); }

        // ================================================================ the models
        static Vector3 V(float[] v) { return new Vector3(v[0], v[1], v[2]); }
        static Mesh Piece(string name) { return GunKit.Loose(File, name, v => v); }
        static readonly Quaternion Lying = Quaternion.Euler(90f, 0f, 0f);                // the game's launcher lies on its back: front -y, top z

        // What others carry: one mesh in place of the game's, on a soldier, your shadow and outside copy, and the stage of the loadout screen.
        public static void Reskin(Transform root)
        {
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.name != Outside) continue;
                if (outside == null)
                {
                    Func<string, CombineInstance> part = n => new CombineInstance { mesh = Piece(n), transform = Matrix4x4.TRS(Lying * V(M.Shoulder), Lying, Vector3.one) };
                    outside = new Mesh { name = "Reloaded javelin outside" }; outside.CombineMeshes(new[] { part("launcher"), part("nose") }, true, true);
                }
                f.sharedMesh = outside; var r = f.GetComponent<MeshRenderer>(); if (r != null) r.sharedMaterials = new[] { GunKit.LoosePaint(File) };
            }
        }

        // The missile: a copy of the game's. yours: with our damage.
        static GameObject Round(GameObject from, bool yours)
        {
            int k = yours ? 0 : 1; if (rounds[k] != null) return rounds[k];
            var go = GunKit.CopyRound(from, yours ? M.Name : M.Name + " of a soldier"); var f = go.GetComponent<MeshFilter>(); var r = go.GetComponent<MeshRenderer>(); var m = go.GetComponent<TargetSeekingMissile>();
            if (f == null || r == null || m == null) { UnityEngine.Object.Destroy(go); throw new Exception("another kind of missile: " + from.name); }
            if (missile == null) missile = Piece("missile"); f.sharedMesh = missile; r.sharedMaterials = new[] { GunKit.LoosePaint(File) };
            if (yours) { m.damage = m.configuration.damage = M.DamageDirect; m.divingDamage = M.DamageTop; }
            return rounds[k] = go;
        }

        static Transform Child(Transform t, string name) { foreach (Transform c in t) if (c.name == name) return c; return null; }
        static GameObject Hang(Mesh mesh, string name, Transform on, int layer)
        {
            var go = new GameObject("Reloaded " + name) { layer = layer }; go.transform.SetParent(on, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = GunKit.LoosePaint(File); return go;
        }

        static void Dress(Weapon w, Actor a)
        {
            var c = w.configuration; Reskin(w.transform);
            if (a.aiControlled) { c.projectilePrefab = Round(c.projectilePrefab, false); w.OnProjectilePrefabChanged(); return; }
            Renderer[] copy; if (a.weaponImposterRenderers != null && a.weaponImposterRenderers.TryGetValue(w, out copy)) foreach (var r in copy) if (r != null) Reskin(r.transform);

            var body = Child(w.transform, Body); var f = body != null ? body.GetComponent<MeshFilter>() : null; var seen = c.scopeAimObject; if (f == null || seen == null) throw new Exception("not the launcher we know: " + w.name);
            f.sharedMesh = null; int layer = w.gameObject.layer; if (launcher == null) { launcher = Piece("launcher"); nose = Piece("nose"); }
            var t = new Tube { W = w }; t.Launcher = new GameObject("Reloaded javelin") { layer = layer }.transform; t.Launcher.SetParent(body, false); t.Launcher.localRotation = Lying; var s = body.localScale; t.Launcher.localScale = new Vector3(1f / s.x, 1f / s.z, 1f / s.y);
            Hang(launcher, "launcher", t.Launcher, layer); t.Nose = Hang(nose, "nose", t.Launcher, layer); Seat(t, 0f);
            if (c.muzzles != null && c.muzzles.Length > 0 && c.muzzles[0] != null) c.muzzles[0].position = t.Launcher.position + t.Launcher.forward * 0.05f;
            t.Right = Binoculars.Find(w.transform, false); t.Left = Binoculars.Find(w.transform, true);
            if (t.Right != null && t.Left != null) { t.RightFrom = t.Right.Upper.localPosition; t.LeftFrom = t.Left.Upper.localPosition; Fingers(t); } else Plugin.Log.LogWarning("[Javelin] these hands are not the game's: its own pose stays");

            c.projectilePrefab = Round(c.projectilePrefab, true); w.OnProjectilePrefabChanged(); w.displayName = M.Name; if (Picture != null) w.uiSprite = Picture;
            c.ammo = w.ammo = 1; c.spareAmmo = w.spareAmmo = M.Spare; c.resupplyNumber = 1; c.reloadTime = M.Reload; c.unholsterTime = M.Raise; c.kickback = M.Kick; c.randomKick = M.KickRandom; c.snapMagnitude = M.Snap;

            // The game switches this on when the eye is at the sight; its lock tones are in there. Its own picture stays off.
            foreach (var x in seen.GetComponentsInChildren<MeshFilter>(true)) x.sharedMesh = null; foreach (var x in seen.GetComponentsInChildren<Canvas>(true)) x.enabled = false;
            if (zoom == null) { zoom = new ScopeZoom(M.Zoom, true); zoom.Step(1); zoom.Tick(9f); }      // WIDE
            c.sightModes = new Weapon.SightMode[1]; altSights.SetValue(w, true); Zoomed(w);
            t.View = new ScopeView { W = w, Zoom = zoom, Frame = frame ?? (frame = new[] { M.Shadow(), M.Housing() }), Marks = (fov, soft) => M.Marks(soft), Changed = Show }; t.View.Objects.Add(seen); Scopes.Add(t.View);
            tubes.Add(t); w.FindRenderers(false);                             // so hiding, showing and the sight know our pieces
            Plugin.Log.LogInfo("[Javelin] ours: " + M.DamageDirect + " damage, " + M.DamageTop + " from above, reload " + M.Reload + " s, " + (w.targetTracker != null || w.GetComponentInChildren<TargetTracker>(true) != null ? "lock" : "NO LOCK") + ", " + (t.LeftFingers != null ? "both hands" : "the game's hands"));
        }
        static ScopePicture[] frame;
        static void Zoomed(Weapon w) { w.configuration.sightModes[0] = new Weapon.SightMode { overrideFov = true, fov = GunKitModel.Fov(zoom.At), name = "" }; w.configuration.aimFov = GunKitModel.Fov(zoom.At); }

        // ================================================================ in the hands
        // The difference to the game's launcher, along its own axes and in its own size.
        static void Seat(Tube t, float aim) { var d = Lying * V(M.Hang(aim)); var s = t.Launcher.parent.localScale; t.Launcher.localPosition = new Vector3(d.x / s.x, d.y / s.y, d.z / s.z); t.Launcher.localRotation = Lying * Quaternion.Slerp(Quaternion.Euler(V(M.LowTurn)), Quaternion.identity, M.Smooth(aim)); }

        static void Fingers(Tube t)
        {
            var right = t.Right.Hand.GetComponentsInChildren<Transform>(true).Where(x => x != t.Right.Hand).ToArray(); var left = right.Select(x => Binoculars.Deep(t.Left.Hand, x.name.Replace(".R", ".L"))).ToArray();
            if (left.All(x => x != null)) { t.RightFingers = right; t.LeftFingers = left; }
        }

        // A hand at a grip (the Stinger's too). Too far for the arm: its shoulder comes along, below the view. From its own place every frame, the animations don't move it.
        internal static void Hold(Binoculars.Arm a, Vector3 shoulder, Transform root, Vector3 at, Quaternion turn)
        {
            a.Upper.localPosition = shoulder; var far = at - a.Upper.position; float more = far.magnitude - (a.A + a.B) * M.ArmPart; if (more > 0f) a.Upper.position += far.normalized * more;
            Binoculars.Stretch(a, root, root.InverseTransformPoint(at)); a.Hand.rotation = turn;
        }

        static void Grip(Tube t)
        {
            var root = t.W.transform; var turn = new Quaternion(M.HandTurn[0], M.HandTurn[1], M.HandTurn[2], M.HandTurn[3]);
            foreach (var a in new[] { t.Right, t.Left })
            {
                var at = t.Launcher.position + t.Launcher.rotation * V(a.Left ? M.LeftHand : M.RightHand);
                Hold(a, a.Left ? t.LeftFrom : t.RightFrom, root, at, t.Launcher.rotation * (a.Left ? Binoculars.Mirror(turn) : turn));
            }
            if (t.LeftFingers == null) return;
            for (int i = 0; i < t.RightFingers.Length; i++) { var p = t.RightFingers[i].localPosition; var q = t.RightFingers[i].localRotation; t.LeftFingers[i].localPosition = new Vector3(p.x, -p.y, p.z); t.LeftFingers[i].localRotation = new Quaternion(-q.x, q.y, -q.z, q.w); }
        }

        // Every frame (Plugin.LateUpdate: after the animations, before Scopes).
        public static void Tick()
        {
            if (tubes.Count == 0) { HeatView.Set(tubes, null); return; }
            tubes.RemoveAll(x => x.W == null); var held = Held;
            foreach (var t in tubes)
            {
                var w = t.W; if (t != held || !w.gameObject.activeInHierarchy) { t.Aim = 0f; t.View.Raised = 0f; if (t == held) held = null; continue; }
                t.Aim = Mathf.MoveTowards(t.Aim, w.aiming && !w.reloading ? 1f : 0f, Time.deltaTime * 6f); t.View.Raised = t.Aim; Zoomed(w);      // as fast as the game brings the eye behind it
                bool next = false; if (w.animator != null) { w.animator.speed = w.reloading ? M.ReloadAnimation / M.Reload : 1f; next = w.reloading && w.animator.GetCurrentAnimatorStateInfo(0).IsName("Unholster"); }
                bool full = w.ammo > 0 || next; if (t.Nose.activeSelf != full) t.Nose.SetActive(full);                       // the tube is empty until the next one comes up
                Seat(t, t.Aim); if (t.Right != null && t.Left != null) Grip(t);
                var k = w.targetTracker; if (k != null) cone.SetValue(k, Mathf.Cos(M.Cone(GunKitModel.Fov(zoom.At), k.HasVehicleTarget()) * Mathf.Deg2Rad));
            }
            bool look = held != null && Scopes.Behind(held.W);
            HeatView.Set(tubes, look && M.Heat(zoom.To) ? LocalPlayer.controller.fpCamera : null);      // another sight's picture stays
            if (display != null && display.activeSelf) { if (look) Draw(held); else Show(false); }
        }

        // ================================================================ the sight's own screen
        static GameObject display; static ScopeGraphic lines; static readonly Dictionary<SightWord, Text> words = new Dictionary<SightWord, Text>(); static string shown; static int drawnFor; static float nextRange, range, pulledAt = -9f;

        static void Show(bool on)
        {
            if (display == null)
            {
                if (!on) return;
                display = new GameObject("Reloaded javelin sight", typeof(RectTransform)); UnityEngine.Object.DontDestroyOnLoad(display);
                var c = display.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -49;       // right above the view of Scopes
                var go = new GameObject("Lines", typeof(RectTransform)); go.transform.SetParent(display.transform, false); lines = go.AddComponent<ScopeGraphic>(); lines.raycastTarget = false; lines.rectTransform.sizeDelta = Vector2.zero;
                foreach (SightWord w in Enum.GetValues(typeof(SightWord)))
                {
                    var g = new GameObject(w.ToString(), typeof(RectTransform)); g.transform.SetParent(display.transform, false); var t = g.AddComponent<Text>(); t.font = TitleFont.Get ?? Kit.Font; t.raycastTarget = false;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; var at = M.Place(w); t.alignment = at.Side < 0 ? TextAnchor.MiddleLeft : at.Side > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                    t.rectTransform.sizeDelta = Vector2.zero; words[w] = t; var o = g.AddComponent<Outline>(); o.effectColor = Tint(M.Edge, 0.5f);       // readable on a bright hill by day
                }
            }
            if (display.activeSelf != on) display.SetActive(on);
            shown = null; nextRange = 0f;
        }

        static void Say(SightWord w, string text, bool lit) { var t = words[w]; if (t.text != text) t.text = text; var k = Tint(M.Color(lit), 1f); if (t.color != k) t.color = k; }
        static Color Tint(float[] c, float a) { Color k = Color.white; k.r = c[0]; k.g = c[1]; k.b = c[2]; k.a = a; return k; }       // the sight's own screen, not interface colors

        static void Draw(Tube t)
        {
            var w = t.W; var k = w.targetTracker; var cam = LocalPlayer.controller.fpCamera; float unit = ScopeGraphic.Radius;
            bool has = k != null && k.HasVehicleTarget(), locked = has && k.TargetIsLocked();
            if (SteelInput.GetButton(KB.Fire) && !locked && w.ammo > 0) pulledAt = Time.time;
            if (Time.time >= nextRange) { nextRange = Time.time + BinocularModel.Every; range = has ? Vector3.Distance(cam.transform.position, k.vehicleTarget.targetLockPoint.position) : Binoculars.Range(); }
            if (drawnFor != Screen.height)
            {
                drawnFor = Screen.height; shown = null;
                foreach (var x in words) { var at = M.Place(x.Key); x.Value.fontSize = Mathf.Max(8, Mathf.RoundToInt(at.Size * unit)); x.Value.rectTransform.anchoredPosition = new Vector2(Mathf.Round(at.X * unit), Mathf.Round(at.Y * unit)); }
            }
            bool over = has ? M.GoesOver(top, range) : top; var view = M.View(zoom.To, has); string state = M.State(has, locked, Time.time - pulledAt < 1f), far = M.Distance(range, top, has), now = over + "|" + view + "|" + state + "|" + far + "|" + w.ammo;
            if (now != shown)
            {
                shown = now;
                Say(SightWord.Wide, "WIDE", view == SightWord.Wide); Say(SightWord.Narrow, "NARROW", view == SightWord.Narrow); Say(SightWord.Seek, "SEEK", view == SightWord.Seek); Say(SightWord.Day, "DAY", view == SightWord.Day);
                Say(SightWord.Missile, "MISSILE", w.ammo > 0); Say(SightWord.Ready, w.ammo > 0 ? "READY" : "EMPTY", w.ammo > 0); Say(SightWord.Top, "TOP", over); Say(SightWord.Direct, "DIRECT", !over); Say(SightWord.State, state, true); Say(SightWord.Range, far, true);
            }
            var p = new ScopePicture { Soft = 1f / unit }; M.Plates(p, state.Length > 0 ? words[SightWord.State].preferredWidth / unit : 0f, words[SightWord.Range].preferredWidth / unit); M.Way(p, over, words[over ? SightWord.Top : SightWord.Direct].preferredWidth / unit);
            if (has) { float[] b = See(k.vehicleTarget, cam, unit); if (b != null) M.Box(p, M.Around(b[0], b[1], b[2], b[3], locked ? 1f : ((TimedAction)locking.GetValue(k)).Ratio()), locked); }
            lines.Set(p);
        }

        // A vehicle as it lies in the sight: middle and half sizes. Its own box turned with it, or a long tank seen from the front would get a wide one.
        static readonly Dictionary<Vehicle, Bounds> sizes = new Dictionary<Vehicle, Bounds>();
        static float[] See(Vehicle v, Camera cam, float unit)
        {
            Bounds b; if (!sizes.TryGetValue(v, out b)) { var f = VehicleFrame.Get(v); if (sizes.Count > 60) sizes.Clear(); b = new Bounds(); if (f.Valid) b.SetMinMax(new Vector3(f.Body.MinX, f.Body.MinY, f.Body.MinZ), new Vector3(f.Body.MaxX, f.Body.MaxY, f.Body.MaxZ)); else b = new Bounds(v.transform.InverseTransformPoint(v.targetLockPoint.position), Vector3.one * 3f); sizes[v] = b; }
            float x0 = 9e9f, y0 = 9e9f, x1 = -9e9f, y1 = -9e9f;
            for (int i = 0; i < 8; i++)
            {
                var q = cam.WorldToViewportPoint(v.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); if (q.z <= 0f) return null;
                float x = (q.x - 0.5f) * Screen.width / unit, y = (q.y - 0.5f) * Screen.height / unit; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
            }
            return new[] { (x0 + x1) / 2f, (y0 + y1) / 2f, (x1 - x0) / 2f, (y1 - y0) / 2f };
        }

        // ================================================================ game hooks
        static Tube Mine(Weapon w) { if (tubes.Count == 0) return null; foreach (var t in tubes) if (t.W == w) return t; return null; }
        static bool Over(Weapon w) { var k = w.targetTracker; return k != null && k.HasVehicleTarget() && M.GoesOver(top, Vector3.Distance(w.transform.position, k.vehicleTarget.targetLockPoint.position)); }

        public static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(Actor), "SpawnWeapon")]
            static void Spawned(Actor __instance, Entry entry, Weapon __result)
            {
                if (__result == null || !Is(entry)) return;
                try { Dress(__result, __instance); }
                catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Javelin] the game's own until it restarts: " + e); }
            }

            // Out of the tube a little upward, as the real one: it coasts half a second before its motor starts. After Scopes, which points the shot at the middle.
            [HarmonyPrefix, HarmonyPriority(Priority.Last), HarmonyPatch(typeof(Weapon), "Shoot", new[] { typeof(Vector3), typeof(bool) })]
            static void Up(Weapon __instance, ref Vector3 direction)
            {
                if (Mine(__instance) == null || !Scopes.Behind(__instance)) return;
                direction = Quaternion.AngleAxis(-(Over(__instance) ? M.LaunchTop : M.LaunchDirect), LocalPlayer.controller.fpCamera.transform.right) * direction;
            }

            [HarmonyPostfix, HarmonyPatch(typeof(Weapon), "SpawnProjectile")]
            static void Away(Weapon __instance, Projectile __result)
            {
                var m = __result as TargetSeekingMissile; if (m == null || Mine(__instance) == null) return;
                bool over = Over(__instance); if (!over) m.ForceDirectMode();
                Plugin.Log.LogInfo("[Javelin] fired " + (over ? "over the top" : "straight") + (m.isTrackingTarget && m.currentTarget != null ? " at " + m.currentTarget.name + ", " + Vector3.Distance(__instance.transform.position, m.currentTarget.transform.position).ToString("0") + " m" : ", no target"));
            }
        }
    }
}
