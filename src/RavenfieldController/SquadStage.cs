// The squad standing in a row (SquadScreen): every soldier with the gear of his job and the weapon he brings, seen by one camera of
// their own far above the map, as SoldierStage. No perspective, so each of them stands exactly in the middle of his place.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;

namespace RavenfieldController
{
    internal static class SquadStage
    {
        public const int Places = SquadSetup.Places + 1;
        const int Layer = MatchPreviewRig.Layer; const float Tall = 2.12f, Feet = -0.06f, Facing = 14f;      // meters in the picture, a little floor under the boots, degrees off straight ahead
        static readonly Vector3 Home = new Vector3(1600f, 9000f, 0f);
        static GameObject root; static Camera cam; static RenderTexture rt; static readonly GameObject[] men = new GameObject[Places]; static readonly string[] shown = new string[Places];

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Squad Stage"); root.transform.position = Home; for (int i = 0; i < Places; i++) { men[i] = null; shown[i] = ""; }      // a scene object: gone with the match
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false); cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.Alpha(Theme.Interactive, 0f); cam.orthographic = true; cam.orthographicSize = Tall * 0.5f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.allowHDR = false; cam.allowMSAA = true;      // see-through: the cards are behind it
            cam.transform.localPosition = new Vector3(0f, Feet + Tall * 0.5f, 8f); cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); cam.gameObject.AddComponent<StageLight>().Studio(0.34f);      // the light of SoldierStage
        }

        public static void Open() { Ensure(); cam.enabled = true; }
        public static void Close() { if (cam != null) cam.enabled = false; for (int i = 0; i < Places; i++) Drop(i); }
        public static void Rest() { if (cam != null) cam.enabled = false; }      // another screen is on top
        static void Drop(int i)
        {
            var g = men[i]; men[i] = null; shown[i] = ""; if (g == null) return; var f = g.GetComponent<MeshFilter>(); if (f != null) UnityEngine.Object.Destroy(f.sharedMesh);      // the mesh is his alone
            g.SetActive(false); UnityEngine.Object.Destroy(g);
        }

        // b null = nobody there. gun null = empty hands, parts null = as you built it.
        public static void Set(int place, SoldierBuild b, Entry gun, GunBuild parts)
        {
            Ensure(); string s = b == null ? "" : b.Write() + "/" + (gun != null ? gun.name : "") + "/" + (parts ?? (GunKit.Fits(gun) ? GunKit.BuildOf(gun) : null)); if (s == shown[place] && (b == null || men[place] != null)) return;
            Drop(place); if (b == null) return; var man = SoldierKit.Stage(b); if (man == null) return;
            man.transform.SetParent(root.transform, false); man.transform.localRotation = Quaternion.Euler(0f, Facing, 0f); foreach (var t in man.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            Arm(man, gun, parts, Layer); men[place] = man; shown[place] = s;
        }

        public static void Tick(RawImage on)
        {
            Ensure(); if (!cam.enabled) cam.enabled = true; var r = on.rectTransform.rect; float s = on.canvas != null ? on.canvas.scaleFactor : 1f; int w = Mathf.Clamp((int)(r.width * s), 64, 4096), h = Mathf.Clamp((int)(r.height * s), 64, 1440);
            if (rt == null || rt.width != w || rt.height != h) { if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); } rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; }
            if (cam.targetTexture != rt) cam.targetTexture = rt; if (on.texture != rt) on.texture = rt; on.color = Theme.White();
            float wide = Tall * w / h; for (int i = 0; i < Places; i++) if (men[i] != null) men[i].transform.localPosition = new Vector3(-((i + 0.5f) / Places - 0.5f) * wide, 0f, 0f);      // the camera looks back at them: its right is their left
        }

        // ---------------------------------------------------------------- a weapon in his hands
        // The first weapon you carry.
        public static Entry Yours { get { return new[] { 0, 1 }.Select(WeaponPicker.InSlot).FirstOrDefault(e => e != null); } }

        // Our own guns lie on the "Gun" point of the soldier (SoldierKit.Stage). Any other weapon goes where the game puts it in a hand:
        // the hand is worked out from the rifle ours stand in for.
        public static void Arm(GameObject man, Entry e, GunBuild parts, int layer)
        {
            var at = man != null ? man.transform.Find("Gun") : null; if (at == null || e == null || e.prefab == null) return;
            if (GunKit.Fits(e)) { GunKit.Show(parts ?? GunKit.BuildOf(e), at, layer); return; }
            GameObject box = null;
            try
            {
                var own = GunKit.HandGun; var w = e.prefab.GetComponent<Weapon>(); var carrier = own != null ? own.prefab.GetComponent<Weapon>() : null; if (carrier == null || w == null || w.thirdPersonTransform == null) return;
                var ours = Quaternion.Euler(carrier.thirdPersonRotation) * GunKit.InHandTurn; var seat = carrier.thirdPersonOffset + Quaternion.Euler(carrier.thirdPersonRotation) * (GunKit.InHandSeat * carrier.thirdPersonScale);
                var hand = new GameObject("Hand").transform; hand.SetParent(at, false); hand.localRotation = Quaternion.Inverse(ours); hand.localPosition = -(hand.localRotation * seat);
                box = hand.gameObject; box.SetActive(false); var copy = UnityEngine.Object.Instantiate(w.thirdPersonTransform.gameObject, hand); if (MatchPreviewRig.Strip(copy) > 0) { UnityEngine.Object.Destroy(box); return; }
                copy.transform.localEulerAngles = w.thirdPersonRotation; copy.transform.localPosition = w.thirdPersonOffset; copy.transform.localScale = Vector3.one * w.thirdPersonScale; copy.SetActive(true);
                foreach (var t in box.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; box.SetActive(true);
            }
            catch (Exception x) { if (box != null) UnityEngine.Object.Destroy(box); Plugin.Log.LogWarning("[Squad] " + e.name + " in his hands: " + x.Message); }
        }
    }
}
