// The squad standing together (SquadColumns: the squad screen and the role menu): the one you have highlighted in front, two beside,
// the rest behind them. Every soldier has the gear of the job and the weapon in hand. One camera of their own far above the map, as
// SoldierStage, without perspective: a row further back is simply smaller, higher in the picture and darker.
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
        const int Layer = MatchPreviewRig.Layer; const float Tall = 2.24f, Facing = 14f, Turned = 9f;      // meters in the picture, degrees off straight ahead, and how much those at the sides turn in
        static readonly Vector3 Home = new Vector3(1600f, 9000f, 0f);
        static GameObject root; static Camera cam; static RenderTexture rt; static readonly GameObject[] men = new GameObject[Places]; static readonly string[] shown = new string[Places];

        // The rows: size, where the feet are (0 = bottom of the picture), distance to the camera. Then the places in the rows, as a part of the
        // picture's width from its middle: the middle row has two, the back row takes the rest.
        struct Row { public float Size, Feet, Z; public Row(float size, float feet, float z) { Size = size; Feet = feet; Z = z; } }
        static readonly Row Fore = new Row(0.92f, 0.045f, 2f), Mid = new Row(0.81f, 0.18f, 0f), Back = new Row(0.69f, 0.385f, -2f);
        const float Beside = 0.29f, Shape = 880f / 760f;      // the width all this is made for; a narrower picture gets smaller soldiers
        static readonly float[][] Behind = { new float[0], new[] { 0f }, new[] { -0.125f, 0.125f }, new[] { -0.215f, 0f, 0.215f }, new[] { -0.34f, -0.125f, 0.125f, 0.34f }, new[] { -0.38f, -0.19f, 0f, 0.19f, 0.38f } };
        static readonly int[] spot = new int[Places]; static readonly bool[] placed = new bool[Places]; static readonly SpriteRenderer[] shade = new SpriteRenderer[Places];      // 0 = in front, 1 and 2 beside, then the back row; -1 = nobody
        static SpriteRenderer ring, glow, ground, dim, haze; static Sprite soft, oval, plain; static int front;

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Squad Stage"); root.transform.position = Home;      // a scene object: gone with the match
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false); cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = StageLight.Backdrop; cam.orthographic = true; cam.orthographicSize = Tall * 0.5f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.allowHDR = false; cam.allowMSAA = true;
            cam.transform.localPosition = new Vector3(0f, Tall * 0.5f, 8f); cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); cam.gameObject.AddComponent<StageLight>().Studio(0.34f);      // the light of SoldierStage
            if (soft == null) { soft = Draw(64, 64, (x, y) => Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y))); oval = Draw(512, 128, Line); plain = Draw(2, 2, (x, y) => 1f); }
            glow = Flat("Glow", soft, Theme.Alpha(Theme.InteractiveSelected, 0.8f), 0, -4f); ground = Flat("Ground", plain, Theme.Alpha(Theme.Background, 0.35f), 1, -3.5f);
            dim = Flat("Dim", plain, Theme.Alpha(Theme.Background, 0.34f), 3, -1.2f); haze = Flat("Haze", plain, Theme.Alpha(Theme.Background, 0.12f), 5, 0.9f); ring = Flat("Ring", oval, Theme.Accent, 7, 1.2f);
            for (int i = 0; i < Places; i++) { men[i] = null; shown[i] = ""; spot[i] = -1; placed[i] = false; shade[i] = Flat("Shadow", soft, Theme.Alpha(Theme.Background, 0.75f), 2, 0f); }
        }

        static SpriteRenderer Flat(string name, Sprite s, Color c, int order, float z)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>(); r.gameObject.layer = Layer; r.transform.SetParent(root.transform, false); r.transform.localPosition = new Vector3(0f, 0f, z); r.sprite = s; r.color = c; r.sortingOrder = order; return r;
        }
        // One meter square; f gives how solid it is at x and y from -1 to 1.
        static Sprite Draw(int w, int h, Func<float, float, float> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = Theme.Alpha(Theme.White(), f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f));
            t.SetPixels(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }
        // The ring on the ground: a flat oval with a line as thick at the sides as in front.
        static float Line(float x, float y)
        {
            float r = x * x + y * y, gx = 2f * x / 256f, gy = 2f * y / 64f, far = Mathf.Abs(r - 0.92f) / Mathf.Max(1e-5f, Mathf.Sqrt(gx * gx + gy * gy)); return Mathf.Clamp01(3.2f - far);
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
            bool stood = placed[place]; var was = men[place] != null ? men[place].transform : null; Vector3 pos = was != null ? was.localPosition : Vector3.zero, big = was != null ? was.localScale : Vector3.one; Drop(place); if (b == null) return; var man = SoldierKit.Stage(b); if (man == null) return;
            man.transform.SetParent(root.transform, false); man.transform.localRotation = Quaternion.Euler(0f, Facing, 0f); foreach (var t in man.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            if (stood && was != null) { man.transform.localPosition = pos; man.transform.localScale = big; } else placed[place] = false; Arm(man, gun, parts, Layer); men[place] = man; shown[place] = s;
        }

        // Who stands in front. Only the two who trade places move.
        public static void Front(int place)
        {
            Ensure(); var here = Enumerable.Range(0, Places).Where(i => men[i] != null).ToList(); if (here.Count == 0) return;
            if (!here.Contains(place)) place = here.Contains(front) ? front : here[0];      // an empty place: whoever was in front stays there
            bool same = here.All(i => spot[i] >= 0 && spot[i] < here.Count) && here.Select(i => spot[i]).Distinct().Count() == here.Count;
            if (!same) { int n = 1; for (int i = 0; i < Places; i++) spot[i] = men[i] == null ? -1 : i == place ? 0 : n++; }
            else if (spot[place] != 0) { int was = here.First(i => spot[i] == 0); spot[was] = spot[place]; spot[place] = 0; }
            front = place;
        }

        public static void Tick(RawImage on)
        {
            Ensure(); if (!cam.enabled) cam.enabled = true; var r = on.rectTransform.rect; float s = on.canvas != null ? on.canvas.scaleFactor : 1f; int w = Mathf.Clamp((int)(r.width * s), 64, 4096), h = Mathf.Clamp((int)(r.height * s), 64, 1440);
            if (rt == null || rt.width != w || rt.height != h) { if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); } rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; }
            if (cam.targetTexture != rt) cam.targetTexture = rt; if (on.texture != rt) on.texture = rt; on.color = Theme.White(); Front(front);
            float wide = Tall * w / h, fit = Mathf.Min(1f, (float)w / h / Shape), k = Kit.Animations ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 11f) : 1f; int n = men.Count(m => m != null); var behind = Behind[Mathf.Clamp(n - 3, 0, Behind.Length - 1)];
            var all = new Vector3(wide, Tall, 1f); dim.transform.localScale = haze.transform.localScale = all * 1.1f; dim.transform.localPosition = new Vector3(0f, Tall * 0.5f, -1.2f); haze.transform.localPosition = new Vector3(0f, Tall * 0.5f, 0.9f);
            glow.transform.localScale = new Vector3(wide * 1.5f, Tall * 1.5f, 1f); glow.transform.localPosition = new Vector3(0f, Tall * 0.62f, -4f); ground.transform.localScale = new Vector3(wide * 1.1f, Tall * 0.4f, 1f); ground.transform.localPosition = new Vector3(0f, Tall * 0.2f, -3.5f);
            for (int i = 0; i < Places; i++)
            {
                shade[i].enabled = men[i] != null; if (men[i] == null) { placed[i] = false; continue; }
                int at = spot[i]; var row = at == 0 ? Fore : at < 3 ? Mid : Back; float x = at == 0 ? 0f : at == 1 ? -Beside : at == 2 ? Beside : behind[Mathf.Clamp(at - 3, 0, behind.Length - 1)], size = row.Size * fit;
                var to = new Vector3(-x * Mathf.Min(wide, Tall * Shape * 1.25f), row.Feet * Tall, row.Z); var t = men[i].transform; var turn = Quaternion.Euler(0f, Facing + (at == 0 ? 0f : x < 0f ? -Turned : x > 0f ? Turned : 0f), 0f);      // the camera looks back at them: its right is their left
                float step = placed[i] ? k : 1f; placed[i] = true; t.localPosition = Vector3.Lerp(t.localPosition, to, step); t.localScale = Vector3.one * Mathf.Lerp(step < 1f ? t.localScale.x : size, size, step); t.localRotation = Quaternion.Slerp(t.localRotation, turn, step);
                shade[i].sortingOrder = at == 0 ? 6 : at < 3 ? 4 : 2; shade[i].transform.localPosition = t.localPosition - Vector3.forward * 0.6f; shade[i].transform.localScale = new Vector3(0.95f, 0.2f, 1f) * t.localScale.x;
                if (at == 0) { ring.transform.localPosition = new Vector3(to.x, to.y, 1.2f); ring.transform.localScale = Vector3.one * 0.93f * size; }
            }
            ring.enabled = n > 0;
        }

        // ---------------------------------------------------------------- a weapon in his hands
        // The first weapon you carry.
        public static Entry Yours { get { return new[] { 0, 1 }.Select(WeaponPicker.InSlot).FirstOrDefault(e => e != null); } }

        // Our own guns lie on the "Gun" point of the soldier (SoldierKit.Stage). Any other weapon goes where the game puts it in a hand:
        // the hand is worked out from the rifle ours stand in for.
        public static void Arm(GameObject man, Entry e, GunBuild parts, int layer)
        {
            var at = man != null ? man.transform.Find("Gun") : null; if (at == null || e == null || e.prefab == null) return;
            if (GunKit.Fits(e)) { var made = GunKit.Show(parts ?? GunKit.BuildOf(e), at, layer, false); made.transform.localPosition = GunKit.InHandShift(GunKit.SpecOf(e)); return; }      // his hand on its own grip, bipod folded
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
