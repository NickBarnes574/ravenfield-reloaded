// The stage for a gun with parts: the real model, seen by its own camera, on the loadout screen (LoadoutScreen.cs) and as the
// gun's picture in the lists. Drawing: GunKit.Show. Parts and numbers: GunKitModel.cs. Other weapons: LoadoutStand.cs.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    // The gun on its own little stage far above the map, seen by its own camera.
    internal static class GunStage
    {
        const int Layer = MatchPreviewRig.Layer;
        const float FieldOfView = 26f;
        static readonly Vector3 Home = new Vector3(400f, 9000f, 0f);
        static StageLight light; const float OnStage = 0.36f, InLists = 0.9f;      // 0.8 turned black into bare metal on the dark stage; the small pictures in the lists need more
        static GameObject root, gun; static Transform turn; static Camera cam; static RenderTexture rt; static string shown; static GunBuild shownBuild; static bool shownOpen;
        static Vector3 look, lookWanted; static float far = 2f, farWanted = 2f, yaw = -28f, pitch = 8f, yawWanted = -28f, pitchWanted = 8f, zoom = 1f, room; static bool whole = true;

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Gun Stage"); root.transform.position = Home; shown = null; gun = null;     // a scene object: gone with the match
            turn = new GameObject("Turn").transform; turn.SetParent(root.transform, false);
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false);
            cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = FieldOfView; cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.allowHDR = false; cam.allowMSAA = true;
            light = cam.gameObject.AddComponent<StageLight>(); light.Studio(OnStage);
        }

        // open: a cylinder swung out, to see what is in it.
        static void Put(GunBuild b, bool open = false)
        {
            string s = b.Gun.Id + ":" + b + (open ? " open" : ""); if (s == shown && gun != null) return;
            if (gun != null) { gun.SetActive(false); UnityEngine.Object.Destroy(gun); }
            gun = GunKit.Show(b, turn, Layer, true, open); shownOpen = open; shown = s; shownBuild = b.Copy();
        }

        // Where to look for a slot, how close, and from which side.
        static void Aim(GunBuild b, GunSlot? slot)
        {
            float end = b.Part(GunSlot.Barrel).Length; whole = slot == null;
            if (b.Gun.Close) { Small(b, slot); return; }
            if (b.Gun.Drum && slot == GunSlot.Magazine) { lookWanted = new Vector3(0f, 0f, -0.15f); farWanted = 1.05f; yawWanted = 135f; pitchWanted = 16f; return; }      // swung open, from behind on the left
            switch (slot)
            {
                case GunSlot.Sight: lookWanted = new Vector3(b.SightX, b.Gun.Drum ? 0.09f : 0.045f, b.Gun.Rocket != null ? b.Gun.SightAt - 0.06f : -0.08f); farWanted = 1.0f; yawWanted = -35f; pitchWanted = 14f; break;
                case GunSlot.Muzzle: lookWanted = new Vector3(0f, 0f, b.Reach - 0.08f); farWanted = 1.0f; yawWanted = -42f; pitchWanted = 6f; break;
                case GunSlot.Barrel: lookWanted = new Vector3(0f, 0f, end * 0.6f); farWanted = 1.4f; yawWanted = -22f; pitchWanted = 6f; break;
                case GunSlot.Under: lookWanted = new Vector3(0f, -0.06f, 0.16f); farWanted = 1.15f; yawWanted = -30f; pitchWanted = -6f; break;
                case GunSlot.Side: case GunSlot.Sides: lookWanted = new Vector3(0f, 0f, 0.18f); farWanted = 0.95f; yawWanted = !b.OnSides || (b.HasLaser ? b.LaserLeft : b.LightLeft) ? -140f : -40f; pitchWanted = 8f; break;      // from the side it is on
                case GunSlot.Magazine: case GunSlot.MagazineColor: if (b.Gun.Bow > 0f) { lookWanted = new Vector3(0f, 0f, 0.14f); farWanted = 1.05f; yawWanted = -40f; pitchWanted = 32f; break; } lookWanted = b.Gun.Rocket != null ? new Vector3(0f, 0f, (b.Front - 0.1f) * 0.5f) : new Vector3(0f, -0.12f, -0.05f); farWanted = b.Gun.Rocket != null ? 0.95f + b.Front * 0.9f : 1.15f; yawWanted = -25f; pitchWanted = 4f; break;
                case GunSlot.Stock: lookWanted = new Vector3(0f, -0.04f - 0.4f * (b.Rear - 0.43f), -0.65f * b.Rear); farWanted = 1.1f + (b.Rear - 0.43f) * 2f; yawWanted = -18f; pitchWanted = 8f; break;
                default: lookWanted = new Vector3(0f, -0.045f, (b.Front - b.Rear) * 0.5f + 0.045f); farWanted = 1.42f + (b.Front + b.Rear - 0.734f) * 1.62f; yawWanted = -28f; pitchWanted = 8f; break;
            }
        }

        // A pistol: a quarter of a rifle's length, but as tall.
        static void Small(GunBuild b, GunSlot? slot)
        {
            switch (slot)
            {
                case GunSlot.Sight: lookWanted = new Vector3(0f, 0.012f, -0.13f); farWanted = 0.42f; yawWanted = -35f; pitchWanted = 14f; break;
                case GunSlot.Muzzle: lookWanted = new Vector3(0f, -0.010f, b.Reach * 0.5f - 0.02f); farWanted = 0.42f + b.Reach * 0.6f; yawWanted = -42f; pitchWanted = 6f; break;
                case GunSlot.Side: lookWanted = new Vector3(0f, -0.035f, -0.045f); farWanted = 0.42f; yawWanted = -40f; pitchWanted = 2f; break;
                case GunSlot.Magazine: case GunSlot.MagazineColor: lookWanted = new Vector3(0f, -0.085f, -0.15f); farWanted = 0.42f; yawWanted = -25f; pitchWanted = 4f; break;
                default: lookWanted = new Vector3(0f, -0.055f, (b.Reach - b.Rear) * 0.5f); farWanted = 0.62f + b.Reach * 1.2f + (b.Rear - 0.2036f) * 1.5f; yawWanted = -28f; pitchWanted = 8f; break;
            }
        }

        public static void Open(RawImage on, GunBuild b)
        {
            Ensure(); Put(b); Aim(b, null); look = lookWanted; far = farWanted; yaw = yawWanted; pitch = pitchWanted; zoom = 1f; room = 0f; Size(on); cam.enabled = true;
        }
        public static void Close() { if (cam != null) cam.enabled = false; }

        public static void Set(GunBuild b, GunSlot? slot, bool turnTo) { Ensure(); Put(b, b.Gun.Drum && slot == GunSlot.Magazine); float y = yawWanted, p = pitchWanted; Aim(b, slot); if (!turnTo) { yawWanted = y; pitchWanted = p; } else zoom = 1f; }
        public static void Turn(float dx, float dy) { yawWanted += dx; pitchWanted = Mathf.Clamp(pitchWanted + dy, -70f, 80f); }
        public static void Zoom(float d) { zoom = Mathf.Clamp(zoom * Mathf.Exp(-d), 0.45f, 1.5f); }

        static void Size(RawImage on)
        {
            var r = on.rectTransform.rect; float k = on.canvas != null ? on.canvas.scaleFactor : 1f;
            int w = Mathf.Clamp((int)(r.width * k), 64, 2560), h = Mathf.Clamp((int)(r.height * k), 64, 1440);
            if (rt != null && rt.width == w && rt.height == h) { if (on.texture != rt) on.texture = rt; if (cam.targetTexture != rt) cam.targetTexture = rt; return; }
            if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.backgroundColor = StageLight.Backdrop; on.texture = rt; on.color = Color.white;
        }

        static void Pose(float d, Vector3 at, float y, float p)
        {
            turn.localRotation = Quaternion.identity;
            // Seen from the gun's right side: the muzzle points right on the screen, as in the pictures of the weapon list.
            var dir = Quaternion.Euler(p, -90f + y, 0f); cam.transform.localPosition = at - dir * Vector3.forward * d; cam.transform.localRotation = dir;
        }

        public static void Tick(RawImage on)
        {
            Ensure(); if (!cam.enabled) cam.enabled = true; Size(on);
            float k = Kit.Animations ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f) : 1f;
            look = Vector3.Lerp(look, lookWanted, k); far = Mathf.Lerp(far, farWanted * zoom, k); yaw = Mathf.Lerp(yaw, yawWanted, k); pitch = Mathf.Lerp(pitch, pitchWanted, k);
            float wide = rt.width / (float)rt.height, fit = Mathf.Max(whole ? 0.68f : 1f, (whole ? 1.3f : 1.5f) / wide); room = room <= 0f ? fit : Mathf.Lerp(room, fit, k); Pose(far * room, look, yaw, pitch);          // the whole gun on narrow screens too, and larger on wide ones
        }

        // A side view of the whole gun for the lists, on nothing. Kept until the build changes.
        static readonly System.Collections.Generic.Dictionary<string, Sprite> pictures = new System.Collections.Generic.Dictionary<string, Sprite>(); static readonly System.Collections.Generic.Dictionary<string, string> pictured = new System.Collections.Generic.Dictionary<string, string>();
        // The same view as a finished picture of the usual build (tools/pictures), for the menus, where there is no stage.
        internal static Sprite Ready(string gun) { var t = Glyphs.Resource("art.guns." + gun + ".png"); return t != null ? Kit.Sprite(t) : null; }
        public static Sprite Picture(GunBuild b)
        {
            string s = b.Gun.Id + ":" + b; Sprite picture; pictures.TryGetValue(b.Gun.Id, out picture); string of; if (picture != null && pictured.TryGetValue(b.Gun.Id, out of) && of == s) return picture;
            if (!MatchPreviewRig.Usable) return picture != null ? picture : Ready(b.Gun.Id);
            const int W = 768, H = 384; Ensure();
            bool was = cam.enabled; string before = shown; var kept = shownBuild; bool keptOpen = shownOpen; var target = cam.targetTexture; var pos = cam.transform.localPosition; var rot = cam.transform.localRotation; var back = cam.backgroundColor;
            var tmp = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4); var active = RenderTexture.active;
            Texture2D t = null;
            try
            {
                Put(b); light.Level(InLists); cam.targetTexture = tmp; cam.backgroundColor = Theme.Clear;
                bool small = b.Gun.Close; float len = small ? Mathf.Max(0.37f, b.Reach + b.Rear) : b.Front + b.Rear; Pose(len / 1.9f / 2f / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad), new Vector3(0f, small ? -0.058f : -0.045f, (b.Front - b.Rear) * 0.5f), 0f, 0f);      // a pistol is half as tall as it is long
                cam.Render(); RenderTexture.active = tmp;
                t = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Reloaded gun picture", wrapMode = TextureWrapMode.Clamp }; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(false, true);
            }
            finally
            {
                light.Level(OnStage); RenderTexture.active = active; cam.targetTexture = target; cam.backgroundColor = back; cam.transform.localPosition = pos; cam.transform.localRotation = rot; cam.enabled = was;
                RenderTexture.ReleaseTemporary(tmp); if (before != null && before != s) Put(kept, keptOpen);
            }
            if (picture != null) { UnityEngine.Object.Destroy(picture.texture); UnityEngine.Object.Destroy(picture); }
            pictured[b.Gun.Id] = s; return pictures[b.Gun.Id] = Kit.Sprite(t);
        }
    }
}
