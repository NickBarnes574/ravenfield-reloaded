// Rumble, aircraft FOV, and the pause menu's single SETTINGS button.
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class Extras
    {
        // ---------- Pause menu button ----------
        static GameObject injected;

        // One SETTINGS entry in the pause menu: the game's OPTIONS button is hidden (its screen stays
        // reachable from Settings for key bindings and resolution) and a copy opens the Settings screen.
        static Button vanillaOptions;
        static GameObject objectivesButton, cameraButton, nextMapButton;
        public static void EnsurePauseButton(System.Action open)
        {
            if (IngameMenuUi.instance == null || IngameMenuUi.instance.pauseMenuContainer == null) return;
            if (injected == null)
            {
                var container = IngameMenuUi.instance.pauseMenuContainer.transform;
                Button options = null;
                foreach (var b in container.GetComponentsInChildren<Button>(true))
                    if (Label(b.gameObject).Trim().ToUpperInvariant() == "OPTIONS") { options = b; break; }
                if (options == null) return;
                vanillaOptions = options;
                var copy = Object.Instantiate(options.gameObject, options.transform.parent);
                copy.name = "Settings Button";
                // Order: Resume, Settings, Restart, ... (Settings straight after Resume).
                int at = options.transform.GetSiblingIndex() + 1;
                foreach (var b in container.GetComponentsInChildren<Button>(true))
                    if (b.transform.parent == options.transform.parent && Label(b.gameObject).Trim().ToUpperInvariant() == "RESUME") { at = b.transform.GetSiblingIndex() + 1; break; }
                copy.transform.SetSiblingIndex(at);
                SetLabel(copy, "SETTINGS");
                var btn = copy.GetComponent<Button>();
                btn.onClick = new Button.ButtonClickedEvent(); // drop the Options listeners
                btn.onClick.AddListener(() => open());
                injected = copy;

                // CONTROLS (v0.67.3): the Controls reference panel beside the sidebar (v0.67.4).
                var ctl = Object.Instantiate(options.gameObject, options.transform.parent);
                ctl.name = "Controls Button";
                SetLabel(ctl, "CONTROLS");
                var cbtn = ctl.GetComponent<Button>();
                cbtn.onClick = new Button.ButtonClickedEvent();
                cbtn.onClick.AddListener(() => ControlsScreen.Show());

                // CAMERA (CAM-5): per-vehicle camera tuning, straight after CONTROLS; only shown while in a vehicle.
                var cam = Object.Instantiate(options.gameObject, options.transform.parent);
                cam.name = "Camera Button";
                cam.transform.SetSiblingIndex(ctl.transform.GetSiblingIndex() + 1);
                SetLabel(cam, "CAMERA");
                var camb = cam.GetComponent<Button>();
                camb.onClick = new Button.ButtonClickedEvent();
                camb.onClick.AddListener(() => CameraTuneScreen.Show());
                cameraButton = cam;

                // OBJECTIVES (v0.55.6), straight after Settings; only shown in a Spec Ops mission.
                var obj = Object.Instantiate(options.gameObject, options.transform.parent);
                obj.name = "Objectives Button";
                obj.transform.SetSiblingIndex(copy.transform.GetSiblingIndex() + 1);
                SetLabel(obj, "OBJECTIVES");
                var ob = obj.GetComponent<Button>();
                ob.onClick = new Button.ButtonClickedEvent();
                ob.onClick.AddListener(() => ObjectivesScreen.Show());
                objectivesButton = obj;

                // NEXT MAP (UX-03e): only while a solo map list runs and another map follows; sorted before END MAP LIST.
                var nm = Object.Instantiate(options.gameObject, options.transform.parent);
                nm.name = "Next Map Button";
                SetLabel(nm, PauseModel.NextLabel);
                var nmb = nm.GetComponent<Button>();
                nmb.onClick = new Button.ButtonClickedEvent();
                nmb.onClick.AddListener(AskNextMap);
                nextMapButton = nm;
            }
            if (vanillaOptions != null && vanillaOptions.gameObject.activeSelf) vanillaOptions.gameObject.SetActive(false);
            bool spec = Objectives.Active;
            if (objectivesButton != null && objectivesButton.activeSelf != spec) objectivesButton.SetActive(spec);
            bool next = MapLists.Running && MapLists.NextMapId() != null && !CoopBridge.Active;
            if (nextMapButton != null && nextMapButton.activeSelf != next) nextMapButton.SetActive(next);
            var me = LocalPlayer.actor;
            bool inVeh = me != null && !me.dead && me.IsSeated() && me.seat != null && me.seat.vehicle != null;
            if (cameraButton != null && cameraButton.activeSelf != inVeh) cameraButton.SetActive(inVeh);
            SandboxPause.Ensure(IngameMenuUi.instance.pauseMenuContainer.transform, injected);   // UX-V01c: SANDBOX > VEHICLE SPAWNER
        }

        static void AskNextMap()
        {
            var id = MapLists.NextMapId();
            if (id == null) return;
            var q = PauseModel.NextConfirm(PauseLabels.Context(), Lookup.MapName(id));
            ActionMenu.Show(q[0], q[1], new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, System.Action>>
            {
                new System.Collections.Generic.KeyValuePair<string, System.Action>("Cancel", null),
                new System.Collections.Generic.KeyValuePair<string, System.Action>(q[2], () => Blackout.Through("next map", () => { if (IngameMenuUi.IsOpen()) IngameMenuUi.Hide(); MapLists.NextMap(); })),
            });
        }

        static string Label(GameObject go)
        {
            var t = go.GetComponentInChildren<TMP_Text>(true);
            if (t != null) return t.text;
            var u = go.GetComponentInChildren<Text>(true);
            return u != null ? u.text : "";
        }

        static void SetLabel(GameObject go, string text)
        {
            foreach (var t in go.GetComponentsInChildren<TMP_Text>(true)) t.text = text;
            foreach (var u in go.GetComponentsInChildren<Text>(true)) u.text = text;
        }

        // ---------- Aircraft FOV ----------
        static readonly FieldInfo fpCameraField = AccessTools.Field(typeof(PlayerFpParent), "fpCamera");
        static readonly FieldInfo zoomFovField = AccessTools.Field(typeof(PlayerFpParent), "zoomFov");
        static readonly FieldInfo fovRatioField = AccessTools.Field(typeof(PlayerFpParent), "fovRatio");

        public static bool InPlane()
        {
            var a = LocalPlayer.actor;
            return a != null && a.IsSeated() && a.seat.vehicle is Airplane;
        }

        public static bool InAircraft()
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.IsSeated() || a.seat.vehicle == null) return false;
            return a.seat.vehicle is Airplane || a.seat.vehicle is Helicopter;
        }

        // Aircraft mostly use their seat's own first/third-person cameras, not the player camera.
        // Override their FOV (keeping weapon zoom proportional) and push the chase camera back.
        static Camera lastCam;
        static float baseFov, written = -1f;
        static int lastScene = -1;
        static readonly System.Collections.Generic.Dictionary<Camera, Vector3> tpOrigins = new System.Collections.Generic.Dictionary<Camera, Vector3>();

        static readonly System.Collections.Generic.Dictionary<Camera, float> tpFovOrigins = new System.Collections.Generic.Dictionary<Camera, float>();
        static readonly System.Collections.Generic.Dictionary<Camera, Quaternion> tpRotOrigins = new System.Collections.Generic.Dictionary<Camera, Quaternion>();

        public static void UpdateVehicleCamera()
        {
            var ctrl = LocalPlayer.controller;
            Camera cam = ctrl != null ? ctrl.GetActiveCamera() : null;
            var actor = LocalPlayer.actor;
            bool seated = actor != null && actor.IsSeated() && actor.seat.vehicle != null;

            // Map change: drop every cached camera pose (CAM-1; they only ever grew before).
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene != lastScene) { lastScene = scene; tpOrigins.Clear(); tpRotOrigins.Clear(); tpFovOrigins.Clear(); CameraClearance.Reset(); }
            CamAim.Tick(seated && cam != null && cam == actor.seat.thirdPersonCamera ? cam : null, seated && actor.seat.vehicle is Helicopter);
            VehicleCamDiag.Tick(seated ? actor.seat.vehicle : null, seated ? actor.seat : null);

            // Restore chase cameras we moved when they're no longer in use.
            foreach (var kv in tpOrigins)
                if (kv.Key != null && (kv.Key != cam || !seated))
                {
                    kv.Key.transform.localPosition = kv.Value;
                    if (tpRotOrigins.TryGetValue(kv.Key, out var r)) kv.Key.transform.localRotation = r;
                }

            if (cam == null || !seated) { lastCam = null; smCam = null; TankControls.Reset(); return; }
            var seat = actor.seat;

            if (cam != seat.thirdPersonCamera) { smCam = null; TankControls.Reset(); }
            // Third person: the Standard / War Thunder cameras and OnPreCull (Legacy) set its FOV.
            if (cam == seat.thirdPersonCamera) { lastCam = null; return; }

            // First-person views, every vehicle class (v0.67.11; aircraft only before).
            var cp = CameraSettings.Of(seat.vehicle);
            // CAM-3: an offset on each seat's own view (0 = Native), not one absolute FOV for every seat.
            if (CameraModel.FirstIsNative(cp)) { lastCam = null; return; }

            // Gun sights and optic cameras keep their native FOV and zoom (CAM-1): the type FOV is for the seat's own
            // view only, never a TOW or gunner sight.
            var mw = seat.activeWeapon;
            if (mw != null && (mw.overrideCamera == cam || (mw.aimCamera == cam && cam != seat.camera))) { lastCam = null; return; }
            if (mw != null && mw.aimCamera == cam)
            {
                // Mounted weapon zoom: redo the game's Lerp(baseFov, aimFov, aim) with the offset applied.
                float aim = (float)mwAimField.GetValue(mw);
                cam.fieldOfView = CameraModel.FirstFov(cp, (float)mwBaseFovField.GetValue(mw), mw.GetAimFov(), cam.aspect, aim);
                lastCam = cam;
                return;
            }
            if (cam != seat.camera) return;
            if (cam != lastCam) { lastCam = cam; baseFov = cam.fieldOfView; written = -1f; }
            else if (!Mathf.Approximately(cam.fieldOfView, written)) baseFov = cam.fieldOfView;
            written = CameraModel.FirstFov(cp, baseFov, baseFov, cam.aspect, 0f);
            cam.fieldOfView = written;
        }

        // ---------- Smooth chase camera ----------
        static Camera smCam;
        static Quaternion smRot;
        static Vector2 orbit;          // yaw, pitch in degrees
        static float lastOrbitInput;

        // Runs just before a camera renders, i.e. after every LateUpdate, including the game's own
        // ThirdPersonCameraLook which rewrites many chase cameras each frame.
        static bool chaseErrLogged;
        static readonly System.Collections.Generic.Dictionary<Camera, int> preCullFrames = new System.Collections.Generic.Dictionary<Camera, int>();
        public static void OnPreCull(Camera cam)
        {
            // Once per camera per frame: SkySync runs it early for the sky camera (CAM-7), the camera's own cull must
            // not smooth or ease a second time.
            int seen;
            if (preCullFrames.TryGetValue(cam, out seen) && seen == Time.frameCount) return;
            if (preCullFrames.Count > 64) preCullFrames.Clear();
            preCullFrames[cam] = Time.frameCount;
            try
            {
                var actor = LocalPlayer.actor;
                var ctrl = LocalPlayer.controller;
                if (actor == null || ctrl == null || !actor.IsSeated() || actor.seat.vehicle == null) { ResetZoom(); return; }
                var seat = actor.seat;
                if (zCam != null && zCam != seat.thirdPersonCamera) ResetZoom();
                if (cam != seat.thirdPersonCamera || ctrl.GetActiveCamera() != cam) return;
                bool air = InAircraft();
                var look = cam.GetComponent<ThirdPersonCameraLook>();
                bool scripted = look != null && look.enabled;

                // Rigid cameras: undo last frame's change so we start from the game's pose.
                if (!scripted)
                {
                    if (!tpOrigins.ContainsKey(cam)) { tpOrigins[cam] = cam.transform.localPosition; tpRotOrigins[cam] = cam.transform.localRotation; }
                    cam.transform.localPosition = tpOrigins[cam];
                    cam.transform.localRotation = tpRotOrigins[cam];
                }

                Transform par = cam.transform.parent != null ? cam.transform.parent : seat.vehicle.transform;
                Vector3 parPos = par.position;
                Vector3 pos = cam.transform.position;
                Quaternion rot = cam.transform.rotation;
                var cp = CameraSettings.Of(seat.vehicle);
                pos = parPos + (pos - parPos) * cp.ThirdDistance;

                if (ModernFlight.Active) ModernFlight.ApplyCamera(cam, seat);
                else if (TankControls.WantsCamera(air)) TankControls.Apply(cam, seat, pos, rot);
                else if (Plugin.Instance.SmoothChaseCamera) { SmoothChase(cam, seat, air, scripted, par, pos, rot); SmoothZoom(cam); }
                else
                {
                    // Legacy: the game's camera, moved by the class distance / height, with its third-person FOV.
                    smCam = null; cam.transform.position = pos + Vector3.up * cp.ThirdHeight + cam.transform.right * cp.Side;
                    if (!tpFovOrigins.ContainsKey(cam)) tpFovOrigins[cam] = cam.fieldOfView;
                    cam.fieldOfView = CameraModel.ThirdFov(cp, tpFovOrigins[cam], cam.aspect);
                }
                if (zCam == cam && !(Plugin.Instance.SmoothChaseCamera && !ModernFlight.Active && !TankControls.WantsCamera(air))) ResetZoom();
                BombSight.AimCamera(cam, seat);   // bombs: LT zoom looks at where they land (Nick 15 Dec)
            }
            catch (System.Exception e) { if (!chaseErrLogged) { chaseErrLogged = true; Plugin.Log.LogWarning("Chase camera error: " + e); } }
        }

        // LT zoom for the Smooth chase camera (the game only zooms its first-person views).
        static Camera zCam;
        static float zBase = -1f, zWritten = -1f;
        static void SmoothZoom(Camera cam)
        {
            if (cam != zCam) { ResetZoom(); zCam = cam; zBase = cam.fieldOfView; }
            else if (!Mathf.Approximately(cam.fieldOfView, zWritten)) zBase = cam.fieldOfView; // FOV settings wrote it
            float zT = CamAim.T;   // shared aim blend (CAM-1); helicopters still ease in over ~0.45 s
            var zc = CameraSettings.Current;
            var zp = zc != null ? CameraSettings.Of(zc.Value) : CameraModel.Defaults(VehCategory.Light);
            zWritten = CameraModel.ThirdAimFov(zp, zBase, cam.aspect, zT);
            cam.fieldOfView = zWritten;
        }

        static void ResetZoom()
        {
            if (zCam != null && zBase > 0f) zCam.fieldOfView = zBase;
            zCam = null; zBase = -1f;
        }

        static void SmoothChase(Camera cam, Seat seat, bool air, bool scripted, Transform par, Vector3 pos0, Quaternion rot0)
        {
            var veh = seat.vehicle;
            // Basis frame: the vehicle body (its forward is reliable, unlike the part the camera hangs
            // off), or for look-driven cameras the camera itself. Turrets keep turning the camera instantly.
            Vector3 parPos = scripted ? par.position : veh.transform.position;
            Quaternion basis = scripted ? rot0 : veh.transform.rotation;
            Quaternion inv = Quaternion.Inverse(basis);
            Vector3 offset = inv * (pos0 - parPos);
            Quaternion relRot = inv * rot0;

            // Adaptive framing (CAM-2): the distance comes from the vehicle's measured size and the camera's FOV, and
            // the camera orbits the body centre (lifted a little) instead of the author's mount point. The player's
            // distance % scales it; Native framing or a vehicle that couldn't be measured keeps the author's camera.
            var cpA = CameraSettings.Of(veh);
            var vfA = VehicleFrame.Get(veh);
            VehCategory catA; CategoryProfile prA;
            float baseline = VehicleFrame.AdaptiveDistance(veh, vfA, cam == zCam && zBase > 0f ? zBase : cam.fieldOfView, out catA, out prA);
            if (baseline > 0f)
            {
                float d = baseline * cpA.ThirdDistance;
                parPos = VehicleFrame.Centre(veh, vfA) + veh.transform.up * (vfA.Body.Sy * VehicleFrame.Scale(veh) * prA.PivotLift);
                if (scripted)
                {
                    // The game's look already pitches the camera; sit a little above the look line.
                    offset = Quaternion.Euler(prA.LookUp, 0f, 0f) * new Vector3(0f, 0f, -d);
                }
                else
                {
                    offset = Quaternion.Euler(prA.Elevation, 0f, 0f) * new Vector3(0f, 0f, -d);
                    relRot = Quaternion.Euler(prA.Elevation - prA.LookUp, 0f, 0f);
                }
            }

            // Target frame: follow the basis but keep the horizon (mostly) level.
            Vector3 fwd = basis * Vector3.forward;
            Quaternion target;
            if (scripted) target = basis;
            else if (air)
            {
                Vector3 up = Vector3.Slerp(basis * Vector3.up, Vector3.up, 0.75f);
                target = Mathf.Abs(Vector3.Dot(fwd, Vector3.up)) > 0.97f ? basis : Quaternion.LookRotation(fwd, up);
                // Helicopters follow their travel (CAM-2.1): heading from the nose, pitch from the velocity, so a
                // nose-down forward flight looks ahead. LT aim blends back to the nose so you can aim down it.
                if (CameraSettings.HeliFollowTravel && veh is Helicopter && veh.rigidbody != null && Mathf.Abs(fwd.y) < 0.97f)
                {
                    Vector3 vel = veh.rigidbody.velocity;
                    float speed = vel.magnitude;
                    float nosePitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float velPitch = speed > 0.1f ? Mathf.Asin(Mathf.Clamp(vel.y / speed, -1f, 1f)) * Mathf.Rad2Deg : 0f;
                    float p = CameraModel.TravelPitch(nosePitch, velPitch, speed) * Mathf.Deg2Rad;
                    Vector3 flatF = Vector3.ProjectOnPlane(fwd, Vector3.up).normalized;
                    Vector3 dir = flatF * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p);
                    Quaternion travel = Quaternion.LookRotation(dir, Vector3.Slerp(up, Vector3.up, 0.5f));
                    float aimE = cam == zCam ? CameraModel.SmoothStep(CamAim.T) : 0f;
                    target = Quaternion.Slerp(travel, target, aimE);
                }
            }
            else
            {
                Vector3 flat = Vector3.ProjectOnPlane(fwd, Vector3.up);
                if (flat.sqrMagnitude < 0.01f) flat = smRot * Vector3.forward;
                Vector3 f = Vector3.Lerp(flat.normalized, fwd, 0.35f);
                target = Quaternion.LookRotation(f, Vector3.up);
            }

            float dt = Time.deltaTime;
            float lag = Plugin.Instance.ChaseLag * (SeatCaps.Current.ActiveOffensive && !air ? 0.5f : 1f); // turrets stay tighter (horns don't count)
            if (cam != smCam || dt <= 0f) { smCam = cam; smRot = target; orbit = Vector2.zero; }
            else smRot = Quaternion.Slerp(smRot, target, 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, lag)));

            // Orbit with the right stick (look-driven cameras already orbit with the game's own look).
            Vector2 stick = MenuNav.MenuMode || scripted ? Vector2.zero : Plugin.OrbitStick;
            if (stick.sqrMagnitude > 0.01f)
            {
                lastOrbitInput = Time.time;
                orbit.x += stick.x * 140f * dt;
                orbit.y = Mathf.Clamp(orbit.y - stick.y * 90f * dt, -25f, 45f);
                orbit.x = Mathf.Repeat(orbit.x + 180f, 360f) - 180f;
            }
            else if (Time.time - lastOrbitInput > Plugin.Instance.ChaseRecenterDelay)
                orbit = Vector2.Lerp(orbit, Vector2.zero, 1f - Mathf.Exp(-dt * 3f));

            Quaternion frame = smRot * Quaternion.Euler(orbit.y, orbit.x, 0f);
            Vector3 pos = parPos + frame * offset;

            // Aim view (v0.67.10 helicopters, every class since v0.67.11): while LT zooms the camera moves to the
            // class's aim distance and height (helicopters: in to 0.6x and up 1.25 m, so the helicopter sits low under
            // the reticle, which is projected from the real muzzle). Third-person height applies always.
            // RB free-look orbit and first person are untouched.
            {
                var cp = CameraSettings.Of(veh);
                float e = cam == zCam ? CameraModel.SmoothStep(CamAim.T) : 0f;
                float dist = offset.magnitude * Mathf.Lerp(1f, cp.AimDistance, e);
                Vector3 back = (pos - parPos).sqrMagnitude > 1e-4f ? (pos - parPos).normalized : -(frame * Vector3.forward);
                Vector3 camUp = frame * relRot * Vector3.up;
                pos = parPos + back * dist + Vector3.up * cp.ThirdHeight + camUp * (cp.AimHeight * e) + frame * relRot * Vector3.right * cp.Side;
                // Aim angle: orbit up (or down) around the pivot about the camera's right axis, turning the view with it
                // so the vehicle stays framed (like the right-stick orbit). The reticle is projected from the muzzle here.
                float ang = CameraModel.Angle(cp, e);
                if (ang != 0f)
                {
                    Quaternion tilt = Quaternion.AngleAxis(ang, frame * relRot * Vector3.right);
                    pos = parPos + tilt * (pos - parPos);
                    frame = tilt * frame;
                }
            }

            // Keep the camera out of the vehicle's own body, terrain and buildings (CAM-1: sphere cast from the body
            // centre, pull in at once, ease out; was one thin ray from the physics centre of mass).
            var vf = vfA;
            Vector3 from = vf.Valid ? VehicleFrame.Centre(veh, vf) : VehicleFrame.SmoothCom(veh) + Vector3.up * 1.0f;
            pos = CameraClearance.Resolve(cam, veh, from, pos, "Standard");
            cam.transform.SetPositionAndRotation(pos, frame * relRot);
        }

        // What a gun would hit, without your own vehicle. Nothing there: the point that far ahead, and nearest = 2000.
        internal static Vector3 HitPoint(Vehicle own, Ray ray, float open, out float nearest)
        {
            Vector3 point = ray.GetPoint(open); nearest = 2000f;
            foreach (var h in Physics.RaycastAll(ray, 2000f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (TankControls.IsOwn(h.collider, own)) continue;
                if (h.distance < nearest) { nearest = h.distance; point = h.point; }
            }
            return point;
        }

        // ---------- Third-person vehicle crosshair ----------
        public static void DrawVehicleCrosshair()
        {
            if (Event.current.type != EventType.Repaint) return;
            var a = LocalPlayer.actor;
            var ctrl = LocalPlayer.controller;
            if (a == null || a.dead || !a.IsSeated() || ctrl == null) return;
            var seat = a.seat;
            var cam = ctrl.GetActiveCamera();
            if (cam == null || cam != seat.thirdPersonCamera || !SeatCaps.Current.MountedReticle) return;   // no reticle for horns
            var w = seat.activeWeapon;
            Transform muzzle = null;
            try { muzzle = w.CurrentMuzzle(); } catch { }
            if (muzzle == null) muzzle = w.transform;

            var ray = new Ray(muzzle.position, muzzle.forward);
            float nearest;
            Vector3 point = HitPoint(seat.vehicle, ray, InAircraft() ? 800f : 400f, out nearest);
            bool turret = TankControls.Sighting;
            if (turret) point = ray.GetPoint(TurretSightModel.Reach(nearest, (TankControls.AimPoint - muzzle.position).magnitude));
            Reticles.DrawLock(cam, w);
            // Lucide Tactical 2.0 (Nick 15 Dec): the reticle for what the weapon fires, its zoomed drawing while LT zooms;
            // unzoomed it can be turned off ([Reticles] ThirdPersonUnzoomed).
            bool zoomed = TacticalArt.Zoomed(CamAim.T);
            if (!turret && !Reticles.ThirdPersonShown(zoomed)) return;
            var kind = Reticles.KindOf(w, seat.vehicle);
            Vector3 bomb;
            if (kind == VehicleWeaponKind.Bomb && BombSight.Impact(seat, out bomb)) point = bomb;   // bombs: where they land
            Vector3 sp = cam.WorldToScreenPoint(point);
            var gp = new Vector2(sp.x, Screen.height - sp.y);
            if (turret && Reticles.GunModern)
            {
                var look = new Vector2(Screen.width / 2f, Screen.height / 2f); float scale = Screen.height / 1080f;
                if (TurretSightModel.Outside(sp.x, sp.y, sp.z, Screen.width, Screen.height, TurretSightModel.Ring * scale)) { TurretSight.DrawPointer(look, scale, cam.transform.InverseTransformDirection(muzzle.forward)); return; }
                TurretSight.DrawGun(gp, look, scale, Reticles.ReadyFraction(w), kind);
                Reticles.DrawStatus(gp, scale, seat.vehicle, w);
                return;
            }
            if (sp.z <= 0f) return;
            Reticles.DrawGun(gp, Screen.height / 1080f, Reticles.ReadyFraction(w), kind, zoomed);
            Reticles.DrawStatus(gp, Screen.height / 1080f, seat.vehicle, w);
        }

        static readonly FieldInfo mwAimField = AccessTools.Field(typeof(MountedWeapon), "aim");
        static readonly FieldInfo mwBaseFovField = AccessTools.Field(typeof(MountedWeapon), "baseFov");
        static readonly FieldInfo normalFovField = AccessTools.Field(typeof(PlayerFpParent), "normalFov");

        // Player's own first-person camera while seated (seats without their own camera), every class.
        public static void ApplyAircraftFov(PlayerFpParent p)
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.IsSeated() || a.seat.vehicle == null) return;
            var cp = CameraSettings.Of(a.seat.vehicle);
            if (CameraModel.FirstIsNative(cp)) return;
            var cam = (Camera)fpCameraField.GetValue(p);
            if (cam == null) return;
            cam.fieldOfView = CameraModel.FirstFov(cp, (float)normalFovField.GetValue(p), (float)zoomFovField.GetValue(p), cam.aspect, (float)fovRatioField.GetValue(p));
        }
    }

    [HarmonyPatch]
    internal static class ExtraPatches
    {
        [HarmonyPatch(typeof(PlayerFpParent), "FixedUpdate")]
        [HarmonyPostfix]
        static void Fov(PlayerFpParent __instance) => Extras.ApplyAircraftFov(__instance);

        [HarmonyPatch(typeof(Weapon), nameof(Weapon.Fire))]
        [HarmonyPostfix]
        static void Fired(Weapon __instance, bool __result)
        {
            if (!__result || __instance.user == null) return;
            FireMode.AfterShot(__instance);
            if (__instance.user != LocalPlayer.actor) return;
            var c = __instance.configuration;
            // Heavier, slower weapons kick harder.
            float weight = Mathf.Clamp01(0.25f + c.kickback * 0.08f + c.cooldown * 0.5f + (c.projectilesPerShot > 1 ? 0.25f : 0f));
            uint ms = (uint)Mathf.Clamp(40f + c.cooldown * 200f, 45f, 180f);
            Plugin.Rumble(weight * 0.6f, weight, ms);
        }

        [HarmonyPatch(typeof(Actor), nameof(Actor.Damage))]
        [HarmonyPostfix]
        static void Hurt(Actor __instance, DamageInfo info, bool __result)
        {
            if (!__result || __instance != LocalPlayer.actor || info.healthDamage <= 0f) return;
            float k = Mathf.Clamp01(info.healthDamage / 60f);
            Plugin.Rumble(0.4f + 0.6f * k, 0.3f + 0.5f * k, (uint)(120 + 200 * k));
        }

        [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.Damage))]
        [HarmonyPostfix]
        static void VehicleHit(Vehicle __instance, DamageInfo info)
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.IsSeated() || a.seat.vehicle != __instance || info.healthDamage <= 0f) return;
            float k = Mathf.Clamp01(info.healthDamage / 300f);
            Plugin.Rumble(0.3f + 0.7f * k, 0.2f + 0.4f * k, (uint)(100 + 250 * k));
        }
    }
}
