// The gunner of an attack helicopter (Nick, 2 Jan 2027): a gun under the nose that follows his eyes, and guided missiles beside the rocket pods. The Little Bird's copilot has only the camera and the missiles (Nick, 2 Jan 2027). For every helicopter whose HeliSpec has a NoseGun; numbers: VehicleHelisAttack.cs.
// The gun is the turret of the game's attack helicopter with our look and numbers (sound, flash and steering stay). The missiles are the same wire-guided ones as on our carriers (SmallTurrets.cs): they fly to where he looks.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class OwnVehicles
    {
        static void NoseGun(VehicleSpec s, Helicopter v, Helicopter attack, Func<P3, Vector3> at, Transform body, List<Renderer> near)
        {
            var h = s.Heli; var n = h.NoseGun; var seat = v.seats[s.SeatOf(n.Who)]; var theirs = attack.seats.Count > 1 ? attack.seats[1] : null; var from = theirs != null ? theirs.weapons.OfType<MountedStabilizedTurret>().FirstOrDefault() : null;
            if (from == null || from.aimCamera == null || !from.pitchTransform.IsChildOf(from.transform) || from.bearingTransform != from.transform) throw new Exception("another kind of gun under its nose");
            var go = UnityEngine.Object.Instantiate(from.gameObject, v.transform); go.name = "Nose Gun"; var w = go.GetComponent<MountedStabilizedTurret>(); var turn = w.bearingTransform; var tip = w.pitchTransform; var eye = w.aimCamera; var above = Mounts.Find(turn, "Third Person Camera");
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false; foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            turn.position = at(n.Turns); turn.localRotation = Quaternion.identity; tip.position = at(n.At); tip.rotation = v.transform.rotation; var muzzle = w.configuration.muzzles[0]; muzzle.position = at(n.At) + v.transform.forward * n.Muzzle; muzzle.rotation = v.transform.rotation; w.configuration.muzzles = new[] { muzzle };
            w.displayName = n.Gun != null ? n.Gun.Name : "CAMERA"; w.useMaxTurnSpeed = true; w.maxTurnSpeed = n.Speed; w.clampX.enabled = w.clampY.enabled = true; w.clampX.min = -n.Aside; w.clampX.max = n.Aside; w.clampY.min = -n.Up; w.clampY.max = n.Down; w.clampNotch = new MountedStabilizedTurret.ClampYNotch[0]; if (n.Gun != null) Fast(n.Gun, w);
            near.Add(Hang(s, "gunT", turn, Vector3.zero)); near.Add(Hang(s, "gunN", tip, Vector3.zero));

            // The sight looks where the gun points, from the nose. It is shown while he aims (OwnNose), so it is not the camera the game puts up by itself.
            var sight = Empty("sight", body, V(n.Sight)); near.Add(Hang(s, "sightN", sight, Vector3.zero)); foreach (var m in eye.GetComponents<MonoBehaviour>()) UnityEngine.Object.DestroyImmediate(m);
            eye.transform.SetParent(sight, false); eye.transform.localPosition = new Vector3(0f, 0f, n.Ahead); eye.transform.localRotation = Quaternion.identity; eye.enabled = false; w.overrideCamera = null;
            seat.weapons = new MountedWeapon[] { w }; seat.type = theirs.type; if (above != null) seat.thirdPersonCamera = above.GetComponent<Camera>();

            if (h.Missiles != null)
            {
                var q = h.Missiles; var x = Missile(new VehicleMissile { Mount = "tow", Name = q.Name, Rounds = q.At.Length, Reload = q.Reload }, w, v, body, at(n.Turns)); x.clampX.min = -q.Aside; x.clampX.max = q.Aside;
                x.configuration.muzzles = q.At.Select((p, i) => Empty("missile muzzle" + i, body, V(p) + new Vector3(0f, 0f, q.Nose))).ToArray(); var spare = body.Find("Reloaded missile muzzle"); if (spare != null) UnityEngine.Object.DestroyImmediate(spare.gameObject);
                var round = GunKit.CopyRound(x.configuration.projectilePrefab, q.Name); var led = round.GetComponent<WireGuidedMissile>(); led.controlLossDistance = q.Steers; var look = Piece(s, "missile"); if (look != null) { round.GetComponent<MeshFilter>().sharedMesh = look; round.GetComponent<MeshRenderer>().sharedMaterials = new[] { GunKit.LoosePaint(s.Model) }; } x.configuration.projectilePrefab = round;
                seat.weapons = new MountedWeapon[] { w, x }; if (n.Gun == null) { if (above != null) above.SetParent(x.bearingTransform, true); seat.weapons = new MountedWeapon[] { x }; UnityEngine.Object.DestroyImmediate(go); }      // the missiles' own turret leads the camera then
                for (int i = 0; i < q.At.Length; i++) near.Add(Hang(s, "missile", body, V(q.At[i]), "missile" + i));
            }
            v.gameObject.AddComponent<OwnNose>().Id = s.Id;
        }
    }

    // On each helicopter with such a gun: turns the sight and the gunner's eyes with the gun, points the missiles, hides the ones that are gone.
    internal class OwnNose : MonoBehaviour
    {
        public string Id; Vehicle v; HeliSpec h; Seat seat; MountedStabilizedTurret main, missile; Transform sight; Camera eye, cockpit; GameObject[] hung; Quaternion rest; CameraScreen screen; float aside, fliesUntil; int had; bool dead, shown;

        // The one this seat's gunner works with; null = it isn't such a seat.
        internal static OwnNose On(Seat s) { if (s == null || !(s.vehicle is Helicopter)) return null; var n = s.vehicle.GetComponent<OwnNose>(); return n != null && !n.dead && n.seat == s ? n : null; }

        void Awake()
        {
            v = GetComponent<Vehicle>(); var s = VehicleSpec.Of(Id); h = s.Heli; seat = v.seats[s.SeatOf(h.NoseGun.Who)]; main = (MountedStabilizedTurret)seat.weapons[0]; missile = seat.weapons.Length > 1 ? (MountedStabilizedTurret)seat.weapons[1] : h.NoseGun.Gun == null ? main : null; var body = transform.Find("Reloaded body");
            sight = body.Find("Reloaded sight"); eye = main.aimCamera; eye.farClipPlane = Mathf.Max(eye.farClipPlane, Options.maxDrawDistance); cockpit = seat.camera; if (cockpit != null) rest = cockpit.transform.localRotation; aside = h.NoseGun.Aside;
            if (h.NoseGun.Screen != null) screen = new CameraScreen(h.NoseGun.Screen, body, sight, eye);
            hung = h.Missiles == null ? new GameObject[0] : Enumerable.Range(0, h.Missiles.At.Length).Select(i => body.Find("Reloaded missile" + i)).Where(t => t != null).Select(t => t.gameObject).ToArray();
        }

        void Update() { if (dead || v == null || v.dead) return; try { if (missile != null) Missiles(); } catch (Exception e) { Off(e); } }
        void LateUpdate() { if (dead || v == null || v.dead) { if (screen != null) screen.Show(false); return; } try { Looks(); if (screen != null) screen.Show(shown && !LocalPlayer.controller.UseThirdPersonVehicleCamera() && LocalPlayer.controller.GetActiveCamera() == cockpit); } catch (Exception e) { Off(e); } }
        void OnDestroy() { if (screen != null) screen.Gone(); }
        void Off(Exception e) { dead = true; Plugin.Log.LogWarning("[Vehicles] the gunner of " + v.name + " has only the gun any more: " + e); var a = LocalPlayer.actor; if (a != null && a.seat == seat && LocalPlayer.controller != null && LocalPlayer.controller.GetActiveCamera() == eye) seat.SwitchToDefaultCamera(); }

        // The game turns each of a seat's weapons by itself: the missiles' invisible turret goes with the gun. They leave only forward, so while they are chosen he can't look further aside.
        void Missiles()
        {
            bool chosen = ReferenceEquals(seat.activeWeapon, missile); aside = Mathf.MoveTowards(aside, chosen ? h.Missiles.Aside : h.NoseGun.Aside, 150f * Time.deltaTime); main.clampX.min = -aside; main.clampX.max = aside;
            missile.bearingTransform.localRotation = main.bearingTransform.localRotation; missile.pitchTransform.localRotation = main.pitchTransform.localRotation;
            if (missile.ammo < had) fliesUntil = Time.time + 5f; had = missile.ammo; bool flies = Time.time < fliesUntil, loading = missile.reloading || missile.ammo == 0; var man = seat.occupant;
            missile.configuration.effArmored = loading ? Weapon.Effectiveness.No : Weapon.Effectiveness.Preferred; if (chosen && main != missile && loading && !flies && man != null && man.aiControlled) man.SwitchWeapon(0);      // soldiers go back to the gun until all are loaded
            int n = missile.configuration.muzzles.Length, gone = n - missile.ammo; for (int i = 0; i < hung.Length; i++) { bool there = (missile.currentMuzzleIndex - 1 - i + 2 * n) % n >= gone; if (hung[i].activeSelf != there) hung[i].SetActive(there); }

            // Each flies along its own line from its rail to the point in his sight.
            if (!chosen && !flies) return; float far; var to = Extras.HitPoint(v, new Ray(eye.transform.position, main.pitchTransform.forward), 1000f, out far); if (far < 20f) to = eye.transform.position + main.pitchTransform.forward * 20f;
            foreach (var m in missile.configuration.muzzles) m.rotation = Quaternion.LookRotation(to - m.position, transform.up);
        }

        // His head turns with the gun, as in the real ones. Aiming puts the sight's picture in front of him; in third person nothing changes.
        void Looks()
        {
            sight.rotation = main.pitchTransform.rotation; var me = LocalPlayer.controller; var a = LocalPlayer.actor; bool player = a != null && me != null && !a.dead && a.seat == seat;
            if (cockpit != null) { if (player) cockpit.transform.rotation = main.pitchTransform.rotation; else if (shown) cockpit.transform.localRotation = rest; } shown = player; if (!player || cockpit == null || me.UseThirdPersonVehicleCamera()) return;
            var now = me.GetActiveCamera(); if (now != eye && now != cockpit) return; var want = a.IsAiming() && seat.activeWeapon != null && !MenuNav.MenuMode ? eye : cockpit; if (now != want) me.SetOverrideCamera(want, CameraRenderOptions.DefaultFirstPerson);      // another picture (drone, PDA, mortar) is left alone
        }
    }

    // The screen in front of the Little Bird's copilot: what the camera under the nose sees, drawn a few times a second and only while he looks at his cockpit. Nobody there: the modeled screen with its cross.
    internal class CameraScreen
    {
        const int Wide = 400, High = 300, Every = 4; const float View = 16f;      // pixels, every so many frames, degrees from top to bottom
        readonly GameObject pane; readonly Camera cam; RenderTexture picture; bool failed;

        internal CameraScreen(P3[] corners, Transform body, Transform sight, Camera like)
        {
            var sh = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default"); if (sh == null) { failed = true; return; }
            pane = new GameObject("Reloaded camera screen") { layer = body.gameObject.layer }; pane.transform.SetParent(body, false);
            var m = new Mesh { name = "camera screen", vertices = corners.Select(OwnVehicles.V).ToArray(), uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, triangles = new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 } }; m.RecalculateBounds(); pane.AddComponent<MeshFilter>().sharedMesh = m;
            var r = pane.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(sh) { name = "Reloaded camera screen" }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; pane.SetActive(false);
            var go = new GameObject("Reloaded screen camera"); go.transform.SetParent(sight, false); cam = go.AddComponent<Camera>(); cam.CopyFrom(like); cam.enabled = false; go.transform.localPosition = like.transform.localPosition; go.transform.localRotation = Quaternion.identity; cam.fieldOfView = View; cam.aspect = (float)Wide / High; cam.allowMSAA = false;
        }
        internal void Show(bool on)
        {
            if (failed) return;
            try
            {
                if (!on) { if (pane.activeSelf) pane.SetActive(false); return; } bool fresh = picture == null || !picture.IsCreated();
                if (picture == null) { picture = new RenderTexture(Wide, High, 24, RenderTextureFormat.Default) { name = "Reloaded camera screen" }; picture.Create(); cam.targetTexture = picture; pane.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = picture; }
                if (fresh || !pane.activeSelf || Time.frameCount % Every == 0) { float far = QualitySettings.shadowDistance; try { QualitySettings.shadowDistance = 0f; cam.Render(); } finally { QualitySettings.shadowDistance = far; } } if (!pane.activeSelf) pane.SetActive(true);
            }
            catch (Exception e) { failed = true; if (pane != null) pane.SetActive(false); Plugin.Log.LogWarning("[Vehicles] the copilot's screen stays dark: " + e); }
        }
        internal void Gone() { if (pane != null) UnityEngine.Object.Destroy(pane.GetComponent<MeshRenderer>().sharedMaterial); if (cam != null) cam.targetTexture = null; if (picture != null) { picture.Release(); UnityEngine.Object.Destroy(picture); picture = null; } }
    }
}
