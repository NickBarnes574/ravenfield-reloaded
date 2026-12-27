// The PDA command view for Spec Ops (Nick, 26 Dec 14:45 UTC): the default way to give orders and call support while the
// radio operator is alive. You see your soldier raise a tablet in third person, the camera goes into its screen, and you
// look straight down on the live battlefield. Rules and numbers: PdaModel (tested).
//   - The crosshair stays in the middle; the view moves under it. A sends the squad, or the soldier you picked (hold A and
//     drag = where he looks). X adds a waypoint. LB = orders wheel, RB = support wheel. D-pad up/down picks who.
//   - Orders go through SquadTactics (single soldiers, surround, overwatch...) and the game's own squad orders; support
//     through FireSupport, So03Drops, So05Drones and So02Rewards. Nothing is decided here.
//   - Not free reconnaissance: enemies your side doesn't see are left out of the picture (the game's minimap rule, plus
//     whoever your squad is aiming at and whoever is tagged).
//   - The battle goes on: your soldier stands still, and a hit drops you back into him at once.
//   - D-pad right or P opens it and puts it away (Nick, 26 Dec 23:43 UTC); View stays the tactical map. Single player.
// A runtime exception closes it and turns it off for the match (logged). Log: BepInEx/pda/.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using M = RavenfieldController.PdaModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Pda
    {
        const int Level = 4194305;        // level geometry + terrain (as SquadTactics)

        // ================================================================ can it open
        static bool broken; static SpecOpsMode match;
        static bool Coop { get { try { return CoopBridge.Present && CoopBridge.Active; } catch { return false; } } }
        internal static bool Configured { get { return So01Director.PdaOn && !Coop; } }          // SquadRoles: the radio operator has a job
        public static bool Offered { get { return Configured && !(broken && ReferenceEquals(match, GameModeBase.activeGameMode)) && GameModeBase.activeGameMode is SpecOpsMode; } }
        public static bool Showing { get; private set; }

        // Orders are planned here, so the tactical map takes none.
        internal static bool TakesOrders
        {
            get { var a = LocalPlayer.actor; return TacticalModel.PdaTakesOrders(Offered, a != null && a.IsSeated(), SquadRoles.Block(SquadJob.Radio) != null, Beacon.OutOfReach); }
        }

        public static string Why()
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            bool alive = a != null && !a.dead && c != null;
            bool awkward = alive && (SquadSwitch.Awkward(a) || !c.inputEnabled || c.inPhotoMode
                || ImInsertion.Riding || SquadTakeover.Running || SquadSwitch.Gliding || So05Drones.Piloting || So05Drones.FeedShowing);
            return M.Block(Configured, Coop, alive, alive && a.IsSeated(), awkward, SquadRoles.Block(SquadJob.Radio)) ?? Beacon.Block();
        }

        static BepInEx.Configuration.ConfigEntry<KeyCode> openKey;
        public static void Bind(BepInEx.Configuration.ConfigFile c)
        {
            openKey = c.Bind("Keyboard", "PdaKey", KeyCode.P, "Keyboard, Spec Ops: raise the PDA or put it away. Hold: set up the beacon, or pick it up.");
        }
        internal static KeyCode Key { get { return openKey != null ? openKey.Value : KeyCode.None; } }

        // True = it is open now. False = it can't be used here.
        public static bool TryOpen()
        {
            if (Showing) return true;
            if (!Offered || GameManager.gameOver || Kit.AnyOpen || LoadoutUi.IsOpen() || InputScope.Paused || MenuNav.MenuMode) return false;
            string why = Why();
            if (why != null) { Toast.Show(why, 3f); return false; }
            try { Open(); ControlHints.Used(Hint.Pda); return true; }
            catch (Exception e) { Fail(e); return false; }
        }

        static void Fail(Exception e)
        {
            broken = true; match = GameModeBase.activeGameMode as SpecOpsMode;
            FireSupport.Log("PDA OFF for this match: " + e); Plugin.Log.LogWarning("[PDA] off for this match: " + e);
            try { Close(null); } catch (Exception x) { Showing = false; Plugin.Log.LogWarning("[PDA] close: " + x); }
        }

        // ================================================================ opening: raise it, go into the screen
        static Camera shot, map;                  // the third-person shot, and the view from above
        static GameObject tablet; static RenderTexture picture; static Transform grip;
        static float raised, hp; static bool live, stance;
        static Vector3 eye, fwd, screenAt, screenOut;
        static float viewDistance;

        // Kept for the whole match: the game remembers every camera it has shown (PostProcessingManager).
        static Camera Cam(Camera old, string name)
        {
            if (old != null) return old;
            var c = new GameObject(name).AddComponent<Camera>();
            c.CopyFrom(LocalPlayer.controller.fpCamera);
            c.enabled = false; c.targetTexture = null;
            c.layerCullDistances = new float[32];
            return c;
        }

        static void Open()
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            match = GameModeBase.activeGameMode as SpecOpsMode;
            Showing = true; live = false; raised = 0f; hp = a.health;
            who = null; step = PdaTwoStep.None; down = false; button = Btn.Count;
            shot = Cam(shot, "Reloaded PDA shot"); map = Cam(map, "Reloaded PDA map");
            stance = c.allowChangeStance; c.allowChangeStance = false;      // whatever is held or toggled, he stays as he is

            Area();
            centre = a.Position(); ground = centre.y;
            if (half <= 0f) half = M.HalfStart;
            half = Mathf.Min(half, HalfMax());
            map.fieldOfView = M.Fov; map.useOcclusionCulling = false; map.nearClipPlane = 1f;
            Aim(1f);
            Scenery(true);
            Camera.onPreCull += Before; Camera.onPostRender += After;
            Look(true); Veil(true);

            fwd = c.fpCamera.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude < 0.01f ? a.transform.forward : fwd.normalized;
            eye = c.fpCamera.transform.position;
            Tablet(a);
            Unveil();                                                        // the soldier's shot shows the world as you see it
            shot.nearClipPlane = 0.03f; shot.fieldOfView = 60f;
            Shot(0f);
            c.SetOverrideCamera(shot, CameraRenderOptions.DefaultThirdPerson);
            FireSupport.Log("PDA opened, " + SquadTactics.Mates().Count + " squadmates, map half " + Beacon.MapHalf().ToString("0") + " m, beacon range " + Beacon.Range.ToString("0") + " m");
        }

        // The tablet in his left hand, screen towards his face. Its picture is one frame of the view from above.
        static void Tablet(Actor a)
        {
            const float H = 0.15f, Edge = 0.012f, Thick = 0.012f;           // a rugged 8 inch tablet
            float aspect = Mathf.Clamp((float)Screen.width / Screen.height, 1.5f, 1.78f), w = H * aspect;
            tablet = new GameObject("Reloaded PDA");
            screenAt = eye + fwd * 0.40f - Vector3.up * 0.26f;
            screenOut = (eye - screenAt).normalized;
            tablet.transform.position = screenAt;
            tablet.transform.rotation = Quaternion.LookRotation(-screenOut, Vector3.up);   // +z away from the face, so the picture isn't mirrored
            var body = Part(PrimitiveType.Cube, new Vector3(0f, 0f, Thick / 2f + 0.001f), new Vector3(w + 2f * Edge, H + 2f * Edge, Thick));
            body.GetComponent<Renderer>().material.color = Theme.Surface;
            var screen = Part(PrimitiveType.Quad, Vector3.zero, new Vector3(w, H, 1f));

            picture = new RenderTexture(Mathf.RoundToInt(720f * aspect), 720, 24);
            map.targetTexture = picture; map.aspect = aspect;
            map.clearFlags = CameraClearFlags.SolidColor; map.backgroundColor = Theme.Background;
            map.Render();
            map.targetTexture = null; map.ResetAspect();
            var sh = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            var r = screen.GetComponent<Renderer>();
            if (sh != null) r.material = new Material(sh);
            r.material.mainTexture = picture;
            // The same scan lines as the live view, so they don't pop in when the camera reaches the screen.
            var glass = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            if (glass != null)
            {
                var g = Part(PrimitiveType.Quad, new Vector3(0f, 0f, -0.0005f), new Vector3(w, H, 1f)).GetComponent<Renderer>();
                g.material = new Material(glass) { mainTexture = Lines(), color = Theme.Shadow(M.ScanAlpha), mainTextureScale = new Vector2(1f, (float)Screen.height / M.ScanPeriod(Screen.height)) };
            }
            viewDistance = H / 2f / Mathf.Tan(30f * Mathf.Deg2Rad);         // the 60 degree shot is filled by the screen from here

            grip = new GameObject("grip").transform; grip.SetParent(tablet.transform, false);
            grip.localPosition = new Vector3(-w / 2f - Edge, -0.03f, 0.02f);
            grip.localRotation = Quaternion.Euler(-60f, 60f, 0f);
            Hand(a, grip);
        }

        static GameObject Part(PrimitiveType t, Vector3 at, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(t);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(tablet.transform, false); g.transform.localPosition = at; g.transform.localScale = size;
            return g;
        }

        static readonly System.Reflection.FieldInfo ikOf = AccessTools.Field(typeof(Actor), "ik");
        static void Hand(Actor a, Transform to)
        {
            var ik = a != null && !a.IsSeated() ? ikOf.GetValue(a) as ActorIk : null;
            if (ik == null) return;
            ik.handTargetL = to; ik.SetHandIkEnabled(to != null, false);
        }

        // From over his right shoulder, around the side of his head, into the screen.
        static void Shot(float k)
        {
            var right = Vector3.Cross(Vector3.up, fwd);
            var a = eye - fwd * 1.9f + right * 0.8f + Vector3.up * 0.25f;
            RaycastHit h; var way = a - eye;
            if (Physics.SphereCast(eye, 0.2f, way.normalized, out h, way.magnitude, Level, QueryTriggerInteraction.Ignore)) a = eye + way.normalized * Mathf.Max(0.35f, h.distance - 0.1f);
            var b = eye + right * 0.7f + fwd * 0.1f; var c = screenAt + screenOut * viewDistance;
            var p = Vector3.Lerp(Vector3.Lerp(a, b, k), Vector3.Lerp(b, c, k), k);
            shot.transform.position = p;
            shot.transform.rotation = Quaternion.LookRotation(screenAt - p, Vector3.up);
            // He lifts it into view first.
            float up = Mathf.Clamp01(raised / M.RaiseSeconds);
            tablet.transform.position = screenAt - Vector3.up * 0.3f * (1f - Mathf.SmoothStep(0f, 1f, up));
        }

        static void GoLive()
        {
            var c = LocalPlayer.controller;
            live = true;
            Look(true); Veil(true);
            c.SetOverrideCamera(map, CameraRenderOptions.DefaultThirdPerson);
            map.clearFlags = CameraClearFlags.SolidColor; map.backgroundColor = Theme.Background;   // set to Depth by the call above
            Ears(false);
        }

        // You keep hearing the battle where your soldier stands, not from up there.
        static void Ears(bool native)
        {
            var c = LocalPlayer.controller; var e = c != null ? c.audioListenerAutoParent : null;
            if (e == null) return;
            e.enabled = native;
            if (native) { e.UpdateParent(); return; }
            e.transform.SetParent(c.fpCamera.transform, false);
            e.transform.localPosition = Vector3.zero; e.transform.localRotation = Quaternion.identity;
        }

        // The button that was held for the PDA doesn't fire your gun when it closes under your finger.
        static bool fireHeld;
        internal static bool SwallowsFire { get { if (fireHeld && !Input.GetMouseButton(0)) fireHeld = false; return fireHeld; } }

        // why = shown to the player (null = nothing to say).
        public static void Close(string why)
        {
            if (!Showing) return;
            Showing = false;
            if (wheel.IsOpen) wheel.Cancel("PDA closed");
            step = PdaTwoStep.None; down = false;
            Camera.onPreCull -= Before; Camera.onPostRender -= After; After(null);
            Unveil(); Scenery(false);
            var c = LocalPlayer.controller;
            if (c != null)
            {
                c.allowChangeStance = stance;
                if (shot != null) c.CancelOverrideCameraIfSetTo(shot);
                if (map != null) c.CancelOverrideCameraIfSetTo(map);
                Ears(true);
            }
            Hand(LocalPlayer.actor, null);
            foreach (var x in new UnityEngine.Object[] { tablet, picture }) if (x != null) UnityEngine.Object.Destroy(x);
            tablet = null; picture = null; grip = null; live = false;
            Plugin.HoldInputs(); fireHeld = Input.GetMouseButton(0);
            if (why != null) Toast.Show(why, 2.5f);
            FireSupport.Log("PDA closed" + (why != null ? ": " + why : ""));
        }

        // ================================================================ the view from above
        static Vector3 centre; static float ground, half; static Vector3 north = Vector3.forward, east = Vector3.right;
        static Vector3 at; static bool hasAt;                       // what the crosshair is on

        // The same way up as the tactical map.
        static void Area()
        {
            var c = MinimapCamera.instance != null ? MinimapCamera.instance.camera : null;
            north = Vector3.forward;
            if (c != null)
            {
                north = c.transform.up; north.y = 0f;
                north = north.sqrMagnitude < 0.01f ? Vector3.forward : north.normalized;
            }
            east = Vector3.Cross(Vector3.up, north);
        }

        // Only the beacon's range stops it (Nick, 27 Dec 01:35 UTC): the crosshair has to reach objectives at the very edge of the map.
        static void Move(V2 v)
        {
            centre += east * v.X + north * v.Y;
            var b = Beacon.At; var k = BeaconModel.Keep(new V2(centre.x - b.x, centre.z - b.z), Beacon.Range);
            centre.x = b.x + k.X; centre.z = b.z + k.Y;
        }
        static float HalfMax() { return M.HalfMax(Beacon.Range * 1.1f); }     // the whole circle fits

        // Places the camera and reads what is under the crosshair. follow: how fast the height follows the terrain (1 = at once).
        static void Aim(float follow)
        {
            float up = M.Height(half);
            var from = new Vector3(centre.x, ground + Mathf.Max(up, 200f), centre.z);
            RaycastHit h, w;
            hasAt = Physics.Raycast(from, Vector3.down, out h, 3000f, Level, QueryTriggerInteraction.Ignore);
            if (WaterLevel.Raycast(new Ray(from, Vector3.down), out w) && (!hasAt || w.distance < h.distance)) { h = w; hasAt = true; }
            if (hasAt) { at = h.point; ground = Mathf.Lerp(ground, at.y, follow); }
            else at = new Vector3(centre.x, ground, centre.z);
            map.transform.position = new Vector3(centre.x, ground + up, centre.z);
            map.transform.rotation = Quaternion.LookRotation(Vector3.down, north);
            map.farClipPlane = up + 600f;
        }

        // No fog between you and the ground, for this camera only (as the game's own minimap render does).
        static bool fog, fogTaken;
        static void Before(Camera c) { if (c == map && c != null && !fogTaken) { fogTaken = true; fog = RenderSettings.fog; RenderSettings.fog = false; } }
        static void After(Camera c) { if (fogTaken && (c == null || c == map)) { fogTaken = false; RenderSettings.fog = fog; } }

        // Trees and buildings stay visible from high up.
        // By reflection: UnityEngine.TerrainModule isn't among the build references.
        static readonly Dictionary<UnityEngine.Object, float> trees = new Dictionary<UnityEngine.Object, float>();
        static readonly Type terrain = Type.GetType("UnityEngine.Terrain, UnityEngine.TerrainModule");
        static readonly System.Reflection.PropertyInfo treeDistance = terrain != null ? terrain.GetProperty("treeDistance") : null;
        static float lod = -1f;
        static void Scenery(bool far)
        {
            foreach (var t in trees) if (t.Key != null) treeDistance.SetValue(t.Key, t.Value, null);
            trees.Clear();
            if (lod > 0f) { QualitySettings.lodBias = lod; lod = -1f; }
            if (!far) return;
            if (treeDistance != null) foreach (var t in UnityEngine.Object.FindObjectsOfType(terrain)) { trees[t] = (float)treeDistance.GetValue(t, null); treeDistance.SetValue(t, 99999f, null); }
            lod = QualitySettings.lodBias; QualitySettings.lodBias = lod * 4f;
        }

        // ---------- only what your side knows ----------
        class Contact { public float Seen; public Vector3 At; public Vehicle In; public string Art; public Color Col; }   // as he was when last seen
        static readonly Dictionary<Actor, Contact> contacts = new Dictionary<Actor, Contact>();
        static readonly Dictionary<Component, Renderer[]> hidden = new Dictionary<Component, Renderer[]>();
        static readonly HashSet<Vehicle> drawn = new HashSet<Vehicle>();
        static float nextLook, nextVeil;

        static void Look(bool now)
        {
            if (!now && Time.time < nextLook) return;
            nextLook = Time.time + 0.2f;
            var me = LocalPlayer.actor;
            var aimed = new HashSet<Actor>();
            foreach (var m in SquadTactics.Mates()) { var ai = m.controller as AiActorController; if (ai != null && ai.HasSpottedTarget() && ai.target != null) aimed.Add(ai.target); }
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.team == me.team || a.team < 0) continue;
                if (a.dead) { contacts.Remove(a); continue; }
                var v = a.IsSeated() ? a.seat.vehicle : null;
                if (!(a.IsHighlighted() || aimed.Contains(a) || Markers.Tagged(a, v) || v != null && v.IsHighlighted())) continue;
                Contact c;
                if (!contacts.TryGetValue(a, out c)) contacts[a] = c = new Contact();
                c.Seen = Time.time; c.At = a.CenterPosition(); c.In = v;
                Markers.LookOf(a, out c.Art, out c.Col);
            }
        }
        static bool Known(Actor a) { Contact c; return contacts.TryGetValue(a, out c) && Time.time - c.Seen <= M.KnownSeconds; }

        static void Veil(bool now)
        {
            if (!now && Time.time < nextVeil) return;
            nextVeil = Time.time + 0.5f;                              // often enough for a new weapon or a new soldier
            var want = new HashSet<Component>();
            var me = LocalPlayer.actor;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a.dead || a.team == me.team || a.team < 0 || Known(a)) continue;
                want.Add(a);
                if (a.IsSeated() && a.seat.vehicle != null && !a.seat.vehicle.seats.Any(s => s != null && s.IsOccupied() && Known(s.occupant))) want.Add(a.seat.vehicle);
            }
            foreach (var x in hidden.Keys.ToList()) if (!want.Contains(x)) Show(x);
            foreach (var x in want)
            {
                Renderer[] had; hidden.TryGetValue(x, out had);
                var off = x.GetComponentsInChildren<Renderer>(true).Where(r => !r.forceRenderingOff).ToArray();
                if (off.Length == 0) continue;
                foreach (var r in off) r.forceRenderingOff = true;
                hidden[x] = had == null ? off : had.Concat(off).ToArray();
            }
        }
        static void Show(Component x) { foreach (var r in hidden[x]) if (r != null) r.forceRenderingOff = false; hidden.Remove(x); }
        static void Unveil() { foreach (var x in hidden.Keys.ToList()) Show(x); }

        // ================================================================ per frame (Plugin.Update)
        static Actor who;                         // null = the whole squad
        static PdaTwoStep step; static Vector3 first; static bool down; static float downAt; static Vector3 downPoint;
        static readonly Wheel wheel = new Wheel();
        static Btn button = Btn.Count; static KeyCode key; static Vector2 aim; static bool held;

        public static void Tick()
        {
            try
            {
                Routes();
                Beacon.Tick();
                Button();
                if (!Showing) return;
                var a = LocalPlayer.actor; var c = LocalPlayer.controller;
                if (!(GameModeBase.activeGameMode is SpecOpsMode) || a == null || c == null || a.dead || GameManager.gameOver) { Close(null); return; }
                if (a.health < hp - 0.5f) { Close("You're hit!"); return; }
                hp = a.health;
                if (a.IsSeated() || a.fallenOver || Kit.AnyOpen || LoadoutUi.IsOpen() || c.GetActiveCamera() != (live ? map : shot)) { Close(null); return; }
                string radio = SquadRoles.Block(SquadJob.Radio) ?? Beacon.Block();
                if (radio != null) { Close(radio); return; }
                if (InputScope.Paused || MenuNav.MenuMode) { if (wheel.IsOpen) wheel.Cancel("menu"); down = false; button = Btn.Count; key = KeyCode.None; return; }
                Plugin.EnsurePolled();
                if (!live)
                {
                    raised += Time.deltaTime;
                    Shot(M.Dolly(raised));
                    if (Pressed(Btn.B, KeyCode.E) || Pressed(Btn.DRight, Key)) { Close(null); return; }
                    if (raised >= M.OpenSeconds) GoLive();
                    return;
                }
                Look(false); Veil(false);
                Control(Time.unscaledDeltaTime);
                if (Showing) Aim(1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
            }
            catch (Exception e) { Fail(e); }
        }

        // D-pad right or the key: a tap opens the PDA, holding it sets up the beacon or picks it up. The same press that put
        // the PDA away doesn't count.
        static readonly TapHoldModel tap = new TapHoldModel(0.5f);
        static void Button()
        {
            Plugin.EnsurePolled();
            var pad = Plugin.Pad; var a = LocalPlayer.actor;
            bool held = pad != null && pad.Connected && pad.Held(Btn.DRight) || Application.isFocused && Key != KeyCode.None && Input.GetKey(Key);
            if (Showing || !Offered || a == null || a.dead || a.IsSeated() || !Wheels.CanOpen() || Plugin.WheelOpen || Kit.AnyOpen || InputScope.Paused || MenuNav.MenuMode) { tap.Cancel(held); return; }
            var e = tap.Update(held, Time.realtimeSinceStartup, "foot");
            if (e == TapHoldEvent.Tap) TryOpen();
            else if (e == TapHoldEvent.Hold) Beacon.Use();
        }

        // The pad button, consumed so nothing else acts on it, or the key.
        static bool Pressed(Btn b, KeyCode k)
        {
            var pad = Plugin.Pad;
            if (pad != null && pad.Connected && pad.Pressed(b)) { pad.Consume(b); return true; }
            return Application.isFocused && Input.GetKeyDown(k);
        }

        static void Control(float dt)
        {
            var pad = Plugin.Pad; bool on = pad != null && pad.Connected, kb = Application.isFocused;
            if (WheelInput(pad, on, kb)) return;
            if (Pressed(Btn.DRight, Key) || Pressed(Btn.Back, KeyCode.None)) { Close(null); return; }
            if (Pressed(Btn.B, KeyCode.E))
            {
                if (step != PdaTwoStep.None || down) { step = PdaTwoStep.None; down = false; return; }
                Close(null); return;
            }

            // Move and zoom.
            var ls = on ? pad.LeftStick : Vector2.zero;
            if (kb)
            {
                if (Input.GetKey(KeyCode.W)) ls.y += 1f; if (Input.GetKey(KeyCode.S)) ls.y -= 1f;
                if (Input.GetKey(KeyCode.D)) ls.x += 1f; if (Input.GetKey(KeyCode.A)) ls.x -= 1f;
            }
            Move(M.Pan(ls.x, ls.y, dt, half, 0.1f));
            float max = HalfMax();
            if (kb) Move(new V2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * (half * 0.04f));
            float z = on ? pad.RightTrigger - pad.LeftTrigger : 0f;
            if (Mathf.Abs(z) > 0.08f) half = M.Zoom(half, z, dt, max);
            if (kb && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) half = M.ZoomStep(half, Input.mouseScrollDelta.y, max);
            if (Pressed(Btn.RStick, KeyCode.C)) { centre = LocalPlayer.actor.Position(); Move(new V2(0f, 0f)); }

            // Who.
            var mates = SquadTactics.Mates();
            if (who != null && !mates.Contains(who)) who = null;
            int turn = Pressed(Btn.DDown, KeyCode.Q) ? 1 : Pressed(Btn.DUp, KeyCode.None) ? -1 : 0;
            if (turn != 0) { int i = M.Cycle(who == null ? 0 : mates.IndexOf(who) + 1, turn, mates.Count); who = i == 0 ? null : mates[i - 1]; Click(); }

            // A: the second point of an order, or go there.
            if (step != PdaTwoStep.None) { if (Pressed(Btn.A, KeyCode.Mouse0)) Second(); return; }
            bool a = (on && pad.Held(Btn.A)) || (kb && Input.GetMouseButton(0));
            if (a && !down && ((on && pad.Pressed(Btn.A)) || (kb && Input.GetMouseButtonDown(0)))) { down = true; downAt = Time.unscaledTime; downPoint = at; }
            if (down && !a) { down = false; Go(); return; }
            if (Pressed(Btn.X, KeyCode.V)) AddWaypoint();
            if (Pressed(Btn.Y, KeyCode.G)) Follow();
        }
        static void Click() { if (Plugin.Pad != null) Plugin.Rumble(0.1f, 0.05f, 25); }

        // LB / right mouse = orders, RB / R = support. Hold, point, release. True = a wheel has the input.
        static bool WheelInput(Gamepad pad, bool on, bool kb)
        {
            if (!wheel.IsOpen)
            {
                if (step != PdaTwoStep.None || down) return false;
                bool orders = on && pad.Pressed(Btn.LB), support = on && pad.Pressed(Btn.RB);
                bool ordersKey = kb && Input.GetMouseButtonDown(1), supportKey = kb && Input.GetKeyDown(KeyCode.R);
                if (!(orders || support || ordersKey || supportKey)) return false;
                button = orders ? Btn.LB : support ? Btn.RB : Btn.Count; key = ordersKey ? KeyCode.Mouse1 : supportKey ? KeyCode.R : KeyCode.None;
                aim = Vector2.zero; held = true;
                if (orders || ordersKey) Orders(button != Btn.Count ? "LB" : ""); else Support(button != Btn.Count ? "RB" : "");
                if (button == Btn.Count) wheel.Key = key.ToString();
                return true;
            }
            // B: out of a sub-wheel first, then close. A or a click opens the group you point at, and chooses in a wheel left open.
            if (Pressed(Btn.B, KeyCode.E)) { if (!wheel.Back()) { wheel.Cancel("B"); if (on && button != Btn.Count) pad.Consume(button); } return true; }
            if (Pressed(Btn.A, KeyCode.Mouse0)) { if (wheel.Press()) Click(); return true; }
            if (wheel.TakeRecentre()) aim = Vector2.zero;
            if (button != Btn.Count) aim = on ? pad.RightStick : Vector2.zero;
            else aim = Vector2.ClampMagnitude(aim + new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 0.15f, 1f);
            if (wheel.UpdateSelection(aim)) Click();
            bool now = button != Btn.Count ? on && pad.Held(button) : Input.GetKey(key);
            if (held && !now) wheel.Confirm();                     // only as it goes up: letting go on a group leaves its wheel open
            held = now;
            return true;
        }

        // ================================================================ orders
        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static void Tell(bool ok, string yes, string no) { Toast.Show(ok ? yes : no, 2.5f); }

        static Actor MateAt(Vector3 p)
        {
            float r = Mathf.Max(2.5f, half * 0.045f);
            return SquadTactics.Mates().Where(x => Flat(x.Position(), p) <= r).OrderBy(x => Flat(x.Position(), p)).FirstOrDefault();
        }

        static void Go()
        {
            var drag = at - downPoint; drag.y = 0f;
            bool dragged = drag.magnitude >= M.DragMin && Time.unscaledTime - downAt > 0.2f;
            var mate = dragged ? null : MateAt(downPoint);
            if (mate != null && mate != who) { who = mate; Click(); return; }          // A on a soldier picks him
            if (Send(who, downPoint, dragged ? drag : Vector3.zero)) Fresh(who, downPoint);
        }

        // One leg: the whole squad (the game's own order) or one soldier.
        static bool Send(Actor a, Vector3 p, Vector3 facing)
        {
            if (SquadTactics.Mates().Count == 0) { Toast.Show("Nobody left to send", 2f); return false; }
            if (a == null)
            {
                Vector3 spot;
                if (So01Director.SnapWalkable(p, out spot) > 12f) { Toast.Show("The squad can't get there", 2.5f); return false; }
                LocalPlayer.controller.SquadOrderGoto(spot);
                Toast.Show("Squad: on the move");
                return true;
            }
            string why = SquadTactics.Why(a);
            if (why != null) { Toast.Show(a.name + ": " + why, 2.5f); return false; }
            if (facing.sqrMagnitude < 1f) facing = p - a.Position();
            bool ok = SquadTactics.Place(a, p, facing);
            Tell(ok, a.name + ": on my way", a.name + ": can't stand there");
            return ok;
        }

        static void Follow()
        {
            routes.RemoveAll(r => who == null || r.Who == who);
            if (who == null) { SquadTactics.Recall(null); LocalPlayer.controller.SquadOrderRegroup(); Toast.Show("Squad: Follow me"); }
            else { SquadTactics.Recall(who); Toast.Show(who.name + ": back with the squad"); }
        }

        static void Start(PdaTwoStep s) { step = s; first = at; }
        internal static void StartSmoke(Vector3 from) { if (Showing) { step = PdaTwoStep.Smoke; first = from; } }

        static void Second()
        {
            var s = step; step = PdaTwoStep.None;
            float d = Flat(first, at);
            if (s == PdaTwoStep.Smoke) { FireSupport.CallIn(FireKind.Smoke, first, at, false); return; }
            if (s == PdaTwoStep.Surround) { Tell(SquadTactics.Surround(first, M.SurroundRadius(d)), "Squad: surround that spot", "The squad can't get around that"); return; }
            // Not moved: that is what to watch, and he finds the spot himself.
            var a = who ?? SquadTactics.BestShooter(at);
            bool ok = a != null && SquadTactics.Overwatch(a, d < M.DragMin ? Vector3.zero : first, at);
            Tell(ok, a != null ? a.name + ": going on overwatch" : "", d < M.DragMin ? "No spot nearby with a view of that" : "Nobody can get there");
        }

        static SpawnPoint FlagAt(Vector3 p)
        {
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                var c = sp as CapturePoint;
                if (c != null && c.gameObject.activeInHierarchy && Flat(c.transform.position, p) <= c.GetCaptureRange()) return c;
            }
            return null;
        }
        static Vehicle VehicleAt(Vector3 p)
        {
            var me = LocalPlayer.actor;
            return ActorManager.instance.vehicles.Where(v => v != null && !v.dead && (v.ownerTeam < 0 || v.ownerTeam == me.team) && !v.isTurret && (SquadVehicles.Riders(v) > 0 || v.seats.Any(s => s != null && !s.IsOccupied())) && Flat(v.transform.position, p) <= Mathf.Max(5f, half * 0.05f))
                .OrderBy(v => Flat(v.transform.position, p)).FirstOrDefault();
        }

        static void Orders(string b)
        {
            var c = LocalPlayer.controller; var here = at;
            var mates = SquadTactics.Mates(); bool any = mates.Count > 0;
            string none = any ? null : "Nobody left";
            var items = new List<WheelItem>();
            var veh = VehicleAt(here); var flag = veh == null ? FlagAt(here) : null;
            bool own = flag != null && flag.owner == LocalPlayer.actor.team;
            string name = flag != null ? SquadOrders.FlagName(flag) : veh != null ? Tactical.VehicleName(veh) : "";
            bool leave = veh != null && SquadVehicles.AimMeansOut(veh);
            string word = leave ? "Exit" : veh != null ? "Board" : own ? "Defend" : "Capture";
            items.Add(new WheelItem(word, () =>
            {
                routes.RemoveAll(r => r.Who == null);
                if (leave) SquadVehicles.GetOut(veh); else if (veh != null) SquadVehicles.Order(veh); else if (own) c.SquadOrderDefend(flag); else c.SquadOrderAttack(flag);
                if (veh == null) Toast.Show("Squad: " + word + " " + name);
            }, leave ? "Everybody leaves " + name : veh != null ? "The squad gets into " + name : "The squad takes and holds " + name)
            { Name = name.Length > 0 ? word + " " + name : word, Sub = none ?? "Put the crosshair on a flag or a vehicle", Enabled = any && name.Length > 0, Icon = TacticalArt.Art(leave ? TacticalArt.Exit : veh != null ? TacticalArt.Board : own ? TacticalArt.Defend : TacticalArt.Capture) });
            items.Add(new WheelItem("Overwatch", () => Start(PdaTwoStep.Overwatch), (who != null ? who.name : "Your best shot") + " takes this spot, then you pick what to watch")
            { Sub = none ?? "", Enabled = any, Icon = TacticalArt.Art("map-observation-point") });
            var heavy = SquadTactics.Heavy();
            items.Add(new WheelItem("Suppress", () => Tell(SquadTactics.Suppress(here), "Suppressing", "No line of fire to that"), (heavy != null ? heavy.name : "Your gunner") + " keeps firing at this spot so they stay down")
            { Sub = none ?? (SquadTactics.SilencedOnly ? "Silenced only is on" : "Nobody with an automatic"), Enabled = heavy != null, Icon = TacticalArt.Art("role-assault") });
            items.Add(new WheelItem("Surround", () => Start(PdaTwoStep.Surround), "The squad closes a ring around this spot, you set how wide. You keep your side")
            { Sub = none ?? "Needs two soldiers", Enabled = mates.Count >= 2, Icon = TacticalArt.Art("command-rally-point") });
            items.Add(new WheelItem("Split", () => { routes.RemoveAll(r => r.Who == null); Tell(SquadTactics.Split(here), "Squad: half moves, half covers", "The squad can't get there"); }, "One half covers while the other moves here, then they close up")
            { Name = "Split in two", Sub = none ?? "Needs two on foot", Enabled = mates.Count >= 2, Icon = IconId.Split });
            items.Add(new WheelItem("Retreat", () => { routes.Clear(); Tell(SquadTactics.FallBack(here), "Squad: falling back", "The squad can't get there"); }, "Everybody runs here without stopping to fight")
            { Name = "Fall back", Sub = none ?? "", Enabled = any, Icon = IconId.Undo2 });
            items.Add(WheelItem.Group("Fire", TacticalArt.Art(TacticalArt.Attack), "Hold fire, wait for your shot, silenced weapons", FireRules(any, mates.Count)));
            items.Add(new WheelItem("Mark", () => { Markers.PlaceAt(here, Plugin.Instance.MaxMarkers); Toast.Show("Marked"); }, "A marker you see when you put the PDA away, " + Flat(here, LocalPlayer.actor.Position()).ToString("0") + " m from you")
            { Name = "Mark for me", Sub = "Nothing here", Enabled = hasAt, Icon = TacticalArt.Art(TacticalArt.Waypoint) });
            wheel.StyleIcons();
            wheel.Open(who != null ? "Orders  ·  " + who.name : "Orders", items, b);
        }

        // When and with what the squad may shoot: the sub-wheel of Orders. The words are those of the command wheel.
        static List<WheelItem> FireRules(bool any, int count)
        {
            bool wait = SquadTactics.OnMyShot, quiet = SquadTactics.SilencedOnly;
            var l = new List<WheelItem> { Wheels.FireItem() };
            l.Add(new WheelItem("Ambush", () => { SquadTactics.OnMyShot = !wait; Toast.Show(wait ? "Squad: as you were" : "Squad: waiting for your shot", 3f); }, wait ? "On now, " + SquadTactics.MarkedCount + " of " + count + " have a target. Choose it again to call it off" : "Everybody picks an enemy and fires when you do, or when they shoot first")
            { Name = "Fire on my shot", Sub = "Nobody left", Enabled = any, Current = wait, Icon = TacticalArt.Art("role-sniper") });
            l.Add(new WheelItem("Quiet", () => { SquadTactics.SilencedOnly = !quiet; Toast.Show(quiet ? "Squad: weapons free" : SquadTacticsModel.QuietToast(SquadTactics.QuietCount(), SquadTactics.Mates().Count), 3f); }, quiet ? "On now, " + SquadTacticsModel.QuietSub(true, SquadTactics.QuietCount(), count) + ". Choose it again for weapons free" : "The squad fires only silenced weapons. Whoever has none holds fire")
            { Name = "Silenced weapons only", Sub = "Nobody left", Enabled = any, Current = quiet, Icon = TacticalArt.Art("role-special-operations") });
            return l;
        }

        static void Support(string b)
        {
            var items = new List<WheelItem>(); var drones = new List<WheelItem>();
            FireSupport.AddItems(items, hasAt, at, false);
            So03Drops.AddPointItems(items, at);
            So02Rewards.AddItems(items, hasAt, at, "PDA");
            So05Drones.AddItems(drones, hasAt, at);
            if (items.Count == 0) items = drones; else if (drones.Count > 0) items.Insert(0, Wheels.Drones(drones));   // first, so it never folds into "More"
            if (items.Count == 0) items.Add(new WheelItem("None", null, "") { Name = "No support in this mission", Sub = "Turn on fire support, vehicle drops or drones in the match settings", Enabled = false, Icon = IconId.X });
            wheel.StyleIcons();
            wheel.Open("Support", WheelItem.Fold(items), b);
        }

        // ================================================================ routes (they go on after you put it away)
        class Route { public Actor Who; public readonly List<Vector3> Points = new List<Vector3>(); public float Since; public int Serial; public SquadTactics.Post Post; }
        static readonly List<Route> routes = new List<Route>();
        static float nextRoute;

        static void Issued(Route r) { r.Since = Time.time; r.Serial = SquadOrders.Serial; r.Post = r.Who != null ? SquadTactics.PostOf(r.Who) : null; }
        static Route Fresh(Actor a, Vector3 p)
        {
            routes.RemoveAll(x => x.Who == a);
            var r = new Route { Who = a }; r.Points.Add(p); Issued(r); routes.Add(r);
            return r;
        }

        static void AddWaypoint()
        {
            var r = routes.FirstOrDefault(x => x.Who == who);
            if (r == null) { if (Send(who, at, Vector3.zero)) Fresh(who, at); return; }
            if (r.Points.Count >= M.MaxPoints) { Toast.Show("Route is full", 2f); return; }
            r.Points.Add(at);
            Toast.Show("Waypoint " + r.Points.Count);
        }

        static void Routes()
        {
            if (routes.Count == 0 || Time.time < nextRoute) return;
            nextRoute = Time.time + 0.5f;
            var me = LocalPlayer.actor;
            if (!(GameModeBase.activeGameMode is SpecOpsMode) || me == null || LocalPlayer.controller == null) { routes.Clear(); return; }
            if (me.dead) return;                                      // the next soldier takes over: the squad keeps its order
            foreach (var r in routes.ToList())
            {
                // Another order for them ends the route.
                if (r.Who == null ? r.Serial != SquadOrders.Serial : r.Who.dead || r.Post == null || SquadTactics.PostOf(r.Who) != r.Post) { routes.Remove(r); continue; }
                float d = r.Who != null ? (r.Post.InPlace ? 0f : Flat(r.Who.Position(), r.Points[0])) : SquadDistance(r.Points[0]);
                if (!M.NextLeg(r.Who == null, d, Time.time - r.Since)) continue;
                r.Points.RemoveAt(0);
                if (r.Points.Count == 0) { routes.Remove(r); continue; }
                if (Send(r.Who, r.Points[0], Vector3.zero)) Issued(r); else routes.Remove(r);
            }
        }

        // The middle one of those who go with the squad: one straggler doesn't hold up the route.
        static float SquadDistance(Vector3 p)
        {
            var l = SquadTactics.Mates().Where(m => SquadTactics.PostOf(m) == null).Select(m => Flat(m.Position(), p)).OrderBy(x => x).ToList();
            return l.Count == 0 ? 0f : l[l.Count / 2];
        }

        // ================================================================ on the screen (IMGUI, tokens)
        static Texture2D white; static GUIStyle body, note, title; static float scale;
        static readonly float IconS = Tokens.Space.XL + Tokens.Space.S;

        static void Styles()
        {
            if (white != null) return;
            white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            body = new GUIStyle(ImguiKit.Label) { fontSize = TS.Body, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            note = new GUIStyle(body) { fontSize = TS.SmallStatus, fontStyle = FontStyle.Normal };
            title = new GUIStyle(body) { fontSize = TS.SectionLabel };
        }
        static void Box(Rect r, Color c, float radius) { GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, radius); }
        static void Ring(Vector2 p, float r, float width, Color c) { GUI.DrawTexture(new Rect(p.x - r, p.y - r, 2f * r, 2f * r), white, ScaleMode.StretchToFill, true, 0, c, width, r); }
        static void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor how = TextAnchor.MiddleLeft) { st.alignment = how; st.normal.textColor = c; GUI.Label(r, s, st); }

        static Vector2 P(Vector3 w) { var s = map.WorldToScreenPoint(w); return new Vector2(s.x / scale, (Screen.height - s.y) / scale); }
        static float Px(float metres) { return metres / half * Screen.height / scale / 2f; }

        static void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            var d = b - a; if (d.sqrMagnitude < 1f) return;
            var m = GUI.matrix; var old = GUI.color;
            GUI.matrix = m * Matrix4x4.TRS(a, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
            GUI.color = c; GUI.DrawTexture(new Rect(0f, -width / 2f, d.magnitude, width), white);
            GUI.matrix = m; GUI.color = old;
        }

        static void Icon(Vector2 p, string art, Color c, float size, float alpha = 1f)
        {
            var old = GUI.color; var r = new Rect(p.x - size / 2f, p.y - size / 2f, size, size);
            var id = TacticalArt.Art(art); var back = Icons.Tex(TacticalArt.Backing(id)); var tex = Icons.Tex(id);
            if (back != null) { GUI.color = Theme.Shadow(0.55f * alpha); GUI.DrawTexture(r, back); }
            if (tex != null) { GUI.color = Theme.Alpha(c, alpha); GUI.DrawTexture(r, tex); }
            GUI.color = old;
        }

        static void Label(Vector2 p, string s, Color c)
        {
            var r = new Rect(p.x - 110f, p.y, 220f, 22f);
            Text(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), s, note, Theme.Shadow(0.8f), TextAnchor.UpperCenter);
            Text(r, s, note, c, TextAnchor.UpperCenter);
        }

        // Scan lines (Nick, 26 Dec 23:43 UTC): dark lines on whole screen pixels, and a faint band that rolls down.
        static Texture2D lines, band;
        static Texture2D Lines()
        {
            if (lines != null) return lines;
            lines = new Texture2D(1, M.ScanTexels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };   // mipmaps: no shimmer while the tablet is still far away
            for (int i = 0; i < M.ScanTexels; i++) lines.SetPixel(0, i, i < M.ScanTexels / 2 ? Color.white : Color.clear);
            lines.Apply(true);
            return lines;
        }
        static void Scan()
        {
            if (band == null)
            {
                band = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int i = 0; i < 32; i++) { var c = Color.white; c.a = Mathf.Sin(Mathf.PI * i / 31f); band.SetPixel(0, i, c); }
                band.Apply();
            }
            var m = GUI.matrix; var old = GUI.color; GUI.matrix = Matrix4x4.identity;
            float w = Screen.width, h = Screen.height, tall = h * M.BandHeight;
            GUI.color = Theme.Shadow(M.ScanAlpha);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, w, h), Lines(), new Rect(0f, 0f, 1f, h / M.ScanPeriod(Screen.height)));
            GUI.color = Theme.Alpha(Theme.TextPrimary, M.BandAlpha);
            GUI.DrawTexture(new Rect(0f, M.BandTop(Time.unscaledTime) * h, w, tall), band);
            GUI.matrix = m; GUI.color = old;
        }

        public static void DrawGui()
        {
            if (!Showing || !live || map == null || Event.current.type != EventType.Repaint) return;
            try { Draw(); }
            catch (Exception e) { Fail(e); }
        }

        static void Draw()
        {
            Styles();
            scale = Screen.height / Tokens.ReferenceHeight;
            var old = GUI.matrix; var oldC = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            var me = LocalPlayer.actor; var team = Tactical.TeamColor(me.team); var mates = SquadTactics.Mates();

            // The beacon's reach: no signal outside it.
            var relay = P(Beacon.At); float reach = Px(Beacon.Range), far = w + h + reach;
            GUI.DrawTexture(new Rect(relay.x - far, relay.y - far, 2f * far, 2f * far), white, ScaleMode.StretchToFill, true, 0, Theme.Shadow(0.6f), far - reach, far);
            Ring(relay, reach, 2f, Theme.TextSecondary);
            Icon(relay, "role-communications", Theme.TextPrimary, IconS * 0.8f);
            Label(new Vector2(relay.x, relay.y + IconS * 0.45f), "Beacon", Theme.TextPrimary);

            // Places.
            foreach (var sp in ActorManager.instance.spawnPoints)
            {
                var c = sp as CapturePoint;
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                var p = P(c.transform.position);
                Ring(p, Px(c.GetCaptureRange()), 2f, Theme.Alpha(Tactical.TeamColor(c.owner), 0.7f));
                Label(new Vector2(p.x, p.y - 11f), SquadOrders.FlagName(c), Theme.TextPrimary);
            }
            foreach (var o in Objectives.Tracker.Items)
            {
                Vector3 op;
                if (o.Completed || o.Failed || !Objectives.TargetOf(o.Key, out op)) continue;
                var p = P(op); Icon(p, TacticalArt.Objective, Objectives.StateColor(Objectives.Tracker.StateOf(o)), IconS);
                Label(new Vector2(p.x, p.y + IconS / 2f), o.Text, Theme.TextPrimary);
            }
            foreach (var m in Markers.Spots) Icon(P(m), TacticalArt.Waypoint, Theme.TextPrimary, IconS);

            // Routes and posts.
            foreach (var r in routes)
            {
                var from = P(r.Who != null ? r.Who.Position() : Middle(mates, me));
                var col = r.Who == who ? Theme.Accent : Theme.TextSecondary;
                for (int i = 0; i < r.Points.Count; i++)
                {
                    var p = P(r.Points[i]);
                    Line(from, p, 2f, Theme.Alpha(col, 0.8f));
                    Box(new Rect(p.x - 11f, p.y - 11f, 22f, 22f), col, 11f);
                    Text(new Rect(p.x - 11f, p.y - 11f, 22f, 22f), (i + 1).ToString(), note, Theme.OnAccent, TextAnchor.MiddleCenter);
                    from = p;
                }
            }
            foreach (var x in SquadTactics.Posts)
            {
                if (x.Actor == null || x.Actor.dead) continue;
                var p = P(x.At); var col = x.Actor == who ? Theme.Accent : team;
                if (!x.InPlace) { Line(P(x.Actor.Position()), p, 2f, Theme.Alpha(col, 0.5f)); Ring(p, 8f, 2f, col); }
                var f = x.Facing; f.y = 0f;
                if (f.sqrMagnitude > 0.01f) Line(p, P(x.At + f.normalized * (half * 0.08f)), 3f, Theme.Alpha(col, 0.8f));
            }

            // Enemies your side knows about.
            // The same icon and alert color as their tags; one for everybody in a vehicle.
            drawn.Clear();
            foreach (var e in contacts)
            {
                var c = e.Value;
                if (e.Key == null || e.Key.dead || !Known(e.Key) || c.Art == null || c.In != null && !drawn.Add(c.In)) continue;
                Icon(P(c.At), c.Art, c.Col, IconS * 0.8f, Time.time - c.Seen < 1f ? 1f : 0.55f);
            }

            // You and yours.
            foreach (var a in mates)
            {
                var p = P(a.Position());
                if (a == who) Ring(p, IconS * 0.72f, Tokens.Metrics.FocusOutline, Theme.Accent);
                Icon(p, TacticalArt.Friendly, team, IconS * 0.8f);
                if (half < 160f) Label(new Vector2(p.x, p.y + IconS * 0.45f), a.name, Theme.TextPrimary);
            }
            var you = P(me.Position());
            Line(you, P(me.Position() + fwd * (half * 0.09f)), 3f, Theme.TextPrimary);
            Icon(you, TacticalArt.Friendly, Theme.TextPrimary, IconS);
            Label(new Vector2(you.x, you.y + IconS * 0.5f), "You", Theme.TextPrimary);

            Scan();                                  // over the picture and its icons, under the crosshair and the panels

            // What is being drawn right now, then the crosshair.
            var mid = new Vector2(w / 2f, h / 2f);
            Color sure = hasAt ? Theme.TextPrimary : Theme.Danger;
            if (step != PdaTwoStep.None)
            {
                var p = P(first); float d = Flat(first, at);
                if (step == PdaTwoStep.Surround) Ring(p, Px(M.SurroundRadius(d)), 3f, Theme.Accent);
                else if (step == PdaTwoStep.Smoke)
                {
                    var dir = at - first; dir.y = 0f;
                    foreach (float s in FireSupportModel.Canisters(d)) Ring(P(first + dir.normalized * s), Px(FireSupportModel.CanisterGap * 0.6f), 2f, Theme.Accent);
                }
                else { Ring(p, 10f, 3f, Theme.Accent); Line(p, mid, 3f, Theme.Accent); }
            }
            else if (down)
            {
                var p = P(downPoint); Ring(p, 10f, 3f, Theme.Accent);
                if (who != null && Flat(downPoint, at) >= M.DragMin) Line(p, mid, 3f, Theme.Accent);
            }
            const float Gap = Tokens.Space.S, Arm = Tokens.Space.L;
            foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }) { Line(mid + d * (Gap - 1f), mid + d * (Gap + Arm + 1f), 4f, Theme.Shadow(0.5f)); Line(mid + d * Gap, mid + d * (Gap + Arm), 2f, sure); }
            if (!wheel.IsOpen) Label(new Vector2(mid.x, mid.y + Gap + Arm + Tokens.Space.S), Under(me), sure);

            Roster(mates, me, h);
            Header(w);
            GUI.matrix = old; GUI.color = oldC;
            wheel.Draw();
            if (!wheel.IsOpen) ImguiKit.HintBar(Hints());
        }

        static Vector3 Middle(List<Actor> l, Actor me)
        {
            var with = l.Where(a => SquadTactics.PostOf(a) == null).ToList();
            if (with.Count == 0) return me.Position();
            var s = Vector3.zero; foreach (var a in with) s += a.Position();
            return s / with.Count;
        }

        static string Under(Actor me)
        {
            if (step != PdaTwoStep.None) return M.StepHint(step);
            if (!hasAt) return "Nothing here";
            string far = Flat(at, me.Position()).ToString("0") + " m";
            var mate = MateAt(at); if (mate != null) return mate.name;
            var v = VehicleAt(at); if (v != null) return Tactical.VehicleName(v) + "  ·  " + far;
            var f = FlagAt(at); if (f != null) return SquadOrders.FlagName(f) + "  ·  " + far;
            return far;
        }

        static void Header(float w)
        {
            var op = SquadRoles.Holder(SquadJob.Radio);
            string s = "PDA" + (op != null ? "  ·  Radio: " + (op == LocalPlayer.actor ? "you" : op.name) : "") + "  ·  " + (2f * half).ToString("0") + " m top to bottom";
            float tw = title.CalcSize(new GUIContent(s)).x + 2f * Tokens.Space.L;
            var r = new Rect((w - tw) / 2f, Tokens.Space.XL, tw, 36f);
            Box(r, Theme.HudBacking, r.height / 2f);
            Text(r, s, title, Theme.TextPrimary, TextAnchor.MiddleCenter);
        }

        static void Roster(List<Actor> mates, Actor me, float h)
        {
            const float W = 270f, RowH = 46f, Gap = 4f;
            float y = Mathf.Max(90f, (h - (mates.Count + 1) * (RowH + Gap)) / 2f), x = Tokens.Space.XL;
            for (int i = 0; i <= mates.Count; i++, y += RowH + Gap)
            {
                var a = i == 0 ? null : mates[i - 1];
                var r = new Rect(x, y, W, RowH);
                bool on = a == who;
                Box(r, on ? Theme.InteractiveSelected : Theme.HudBacking, Tokens.Metrics.SmallRadius);
                if (on) GUI.DrawTexture(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), white, ScaleMode.StretchToFill, true, 0, Theme.Accent, Tokens.Metrics.FocusOutline, Tokens.Metrics.SmallRadius + 3f);
                string icon = a != null ? SquadRoles.IconOf(a) : TacticalArt.Art("role-squad-leader");
                var tex = Icons.Tex(icon ?? TacticalArt.Art("map-infantry"));
                if (tex != null) { var c = GUI.color; GUI.color = Theme.TextPrimary; GUI.DrawTexture(new Rect(r.x + 10f, r.y + 11f, 24f, 24f), tex); GUI.color = c; }
                float tx = r.x + 44f, tw = W - 54f;
                if (a == null)
                {
                    Text(new Rect(tx, r.y + 2f, tw, 24f), "Whole squad", body, Theme.TextPrimary);
                    Text(new Rect(tx, r.y + 23f, tw, 20f), SquadTactics.PanelState() ?? mates.Count + " soldiers", note, Theme.TextSecondary);
                    continue;
                }
                var post = SquadTactics.PostOf(a);
                Text(new Rect(tx, r.y + 2f, tw, 22f), a.name, body, Theme.TextPrimary);
                Text(new Rect(tx, r.y + 21f, tw, 18f), SquadTacticsModel.State(post != null ? (PostKind?)post.Kind : null, post != null && post.InPlace, Flat(a.Position(), me.Position())), note, Theme.TextSecondary);
                float k = Mathf.Clamp01(a.health / Mathf.Max(1f, a.maxHealth));
                Box(new Rect(tx, r.yMax - 6f, tw, 3f), Theme.Track, 1.5f);
                Box(new Rect(tx, r.yMax - 6f, tw * k, 3f), k > 0.35f ? Theme.TextPrimary : Theme.Danger, 1.5f);
            }
        }

        static List<KeyValuePair<string, string>> Hints()
        {
            var l = new List<KeyValuePair<string, string>>();
            if (step != PdaTwoStep.None)
            {
                l.Add(new KeyValuePair<string, string>("A|Mouse0", M.StepConfirm(step)));
                l.Add(new KeyValuePair<string, string>("B|E", "Cancel"));
                return l;
            }
            var mate = MateAt(at);
            l.Add(new KeyValuePair<string, string>("A|Mouse0", mate != null && mate != who ? "Pick " + mate.name : who == null ? "Send squad" : "Send " + who.name));
            l.Add(new KeyValuePair<string, string>("X|V", "Waypoint"));
            l.Add(new KeyValuePair<string, string>("Y|G", who == null ? "Follow me" : "Call back"));
            l.Add(new KeyValuePair<string, string>("LB|Mouse1", "Orders"));
            l.Add(new KeyValuePair<string, string>("RB|R", "Support"));
            l.Add(new KeyValuePair<string, string>("DUp DDown|Q", "Who"));
            l.Add(new KeyValuePair<string, string>("LT RT|Scroll", "Zoom"));
            l.Add(new KeyValuePair<string, string>("B DRight|E", "Close"));
            return l;
        }
    }
}
