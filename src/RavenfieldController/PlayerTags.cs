// Co-op player identification, world markers (Nick 11 Dec, proposal https://claude.ai/artifact/P6fmbM8QTmjhTJtkhP3PuA).
// A white outlined diamond over each human teammate (never the local player), with the Steam name in our dark pill up
// close or when looked at; it shrinks and fades with distance and hides behind terrain and buildings. Replaces RavenM's
// green name tags (RavenM skips them while Reloaded's UI is on, CoopApi v9). Rules: PlayerTagModel.cs (tests).
// Drawn on our own HUD-level canvas, and hidden outright over every full-screen interface.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class PlayerTags
    {
        static ConfigEntry<NameTags> mode;
        static ConfigEntry<float> maxDist;
        static ConfigEntry<bool> showDist, throughWalls;

        public static void Bind(ConfigFile c)
        {
            mode = c.Bind("Hud", "CoopNameTags", NameTags.Contextual, "Co-op teammates: Contextual = name up close (20 m) or when you look at them, diamond further out. Icon only = never names. Always show names = names within marker range. Off = no markers over teammates.");
            maxDist = c.Bind("Hud", "CoopMarkerDistance", 200f, new ConfigDescription("Co-op teammates: past this distance (meters) the diamond is hidden. It shrinks and fades over the far half.", new AcceptableValueRange<float>(50f, 500f)));
            showDist = c.Bind("Hud", "CoopMarkerShowDistance", false, "Co-op teammates: show the distance under the diamond.");
            throughWalls = c.Bind("Hud", "CoopMarkersThroughObstacles", false, "Co-op teammates: keep the diamond when terrain or a building is in the way.");
        }

        class Tag
        {
            public Actor A;
            public GameObject Go;
            public RectTransform Rt;
            public CanvasGroup Group, NameGroup;
            public RectTransform Diamond;
            public Text Name, Dist;
            public float Icon, Name01, Scale = 1f;
            public bool Visible = true; public float CheckAt;
        }

        static GameObject root;
        static RectTransform rootRt;
        static readonly Dictionary<Actor, Tag> tags = new Dictionary<Actor, Tag>();
        static readonly List<Actor> gone = new List<Actor>();
        static Sprite diamondFill, diamondRing;
        static float nextList;
        static Actor[] humans = new Actor[0];

        // The game's "can see" ray mask (ground + world geometry, no vehicles): Actor/AI line-of-sight checks use it.
        const int SightMask = 0x00800001;
        // Reference sizes (1080-high canvas). Diamond 22 px like the untracked objective diamond; name pill = chip height.
        const float DiamondSize = 22f, PillH = 30f, Lift = 0.55f;
        const int NameMax = 18;

        static readonly FieldInfo fOpen = AccessTools.Field(typeof(MinimapUi), "minimapOpenness");

        public static void Tick()
        {
            if (!CoopBridge.Present) { Clear(); return; }
            bool hideAll = !CoopBridge.Active || HideForScreens();
            var cam = Cam();
            if (hideAll || cam == null) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (Time.unscaledTime >= nextList) { nextList = Time.unscaledTime + 0.5f; humans = CoopBridge.HumanActors; }
            if (root == null) Build();
            if (!root.activeSelf) root.SetActive(true);

            float dt = Time.unscaledDeltaTime;
            var m = mode.Value;
            Rect bigMap = BigMapRect();
            var me = LocalPlayer.actor;
            foreach (var a in humans)
            {
                if (a == null || a == me) continue;
                Tag t;
                if (!tags.TryGetValue(a, out t)) { t = Make(a); tags[a] = t; }
            }
            gone.Clear();
            foreach (var kv in tags)
            {
                var a = kv.Key; var t = kv.Value;
                bool listed = Array.IndexOf(humans, a) >= 0;
                if (a == null || !listed) { gone.Add(a); continue; }
                Step(t, cam, m, dt, bigMap);
            }
            foreach (var a in gone) { var t = tags[a]; if (t.Go != null) UnityEngine.Object.Destroy(t.Go); tags.Remove(a); }
        }

        static void Step(Tag t, Camera cam, NameTags m, float dt, Rect bigMap)
        {
            var a = t.A;
            // Dead or not yet deployed: no marker (it fades out, never pops).
            bool alive = !a.dead;
            Vector3 head = a.CenterPosition() + Vector3.up * Lift + Vector3.up * 0.6f;
            Vector3 toHead = head - cam.transform.position;
            float dist = toHead.magnitude;
            Vector3 sp = VehicleMotion.WorldToScreen(cam, head);
            bool front = sp.z > 0.1f;
            if (alive && front && !throughWalls.Value && Time.unscaledTime >= t.CheckAt)
            {
                t.CheckAt = Time.unscaledTime + 0.25f;
                t.Visible = !Physics.Linecast(cam.transform.position, head, SightMask, QueryTriggerInteraction.Ignore);
            }
            bool visible = alive && front && (throughWalls.Value || t.Visible) && !bigMap.Contains(new Vector2(sp.x, sp.y));
            float angle = Vector3.Angle(cam.transform.forward, toHead);
            var look = PlayerTagModel.Target(dist, visible, PlayerTagModel.Aimed(angle, dist), m, maxDist.Value, showDist.Value);
            t.Icon = PlayerTagModel.Approach(t.Icon, look.Icon, dt);
            t.Name01 = PlayerTagModel.Approach(t.Name01, look.Name, dt);
            t.Scale = look.Icon > 0f ? look.Scale : t.Scale;   // keep the size while fading out
            if (t.Icon <= 0.001f && t.Name01 <= 0.001f) { if (t.Go.activeSelf) t.Go.SetActive(false); return; }
            if (!t.Go.activeSelf) t.Go.SetActive(true);
            Vector2 local;
            if (!front || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, new Vector2(sp.x, sp.y), null, out local)) { t.Go.SetActive(false); return; }
            t.Rt.anchoredPosition = local;
            t.Group.alpha = t.Icon;
            t.Diamond.localScale = new Vector3(t.Scale, t.Scale, 1f);   // uniform: the diamond never stretches
            t.NameGroup.alpha = t.Icon > 0f ? t.Name01 / Mathf.Max(0.01f, t.Icon) : 0f;   // the pill fades on its own
            string n = PlayerTagModel.Clip(a.name, NameMax);
            if (t.Name.text != n) t.Name.text = n;
            t.Dist.gameObject.SetActive(look.Distance);
            if (look.Distance) t.Dist.text = PlayerTagModel.DistanceText(dist);
        }

        // Full-screen interfaces the markers must never draw over (Nick 11 Dec, image 6).
        static bool HideForScreens()
        {
            try
            {
                var me = LocalPlayer.actor;
                if (me == null || GameManager.gameOver || !GameManager.IsIngame(out _)) return true;
                if (Loading.Covering || Kit.AnyOpen) return true;   // Reloaded screens: tactical map, AAR, controls, menus
                if (LoadoutUi.IsOpen() || IngameMenuUi.IsOpen() || StrategyUi.IsOpen()) return true;
                var fx = EffectUi.instance;   // intros, endings, black-screen transitions
                if (fx != null && fx.fadeImage != null && fx.fadeImage.enabled && fx.fadeImage.canvasRenderer.GetAlpha() > 0.5f) return true;
            }
            catch { return true; }
            return false;
        }

        // The big map (keyboard M / wheel Map) is the minimap grown over the screen: no tags on top of it.
        static Rect BigMapRect()
        {
            try
            {
                var mm = MinimapUi.instance;
                if (mm == null || mm.minimap == null || fOpen == null || (float)fOpen.GetValue(mm) < 0.3f) return Rect.zero;
                var c = new Vector3[4];
                mm.minimap.rectTransform.GetWorldCorners(c);
                var cv = mm.minimap.canvas;
                var cam = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            catch { return Rect.zero; }
        }

        static Camera Cam()
        {
            var c = LocalPlayer.controller != null ? LocalPlayer.controller.GetActiveCamera() : null;
            return c != null ? c : Camera.main;
        }

        static void Clear()
        {
            foreach (var t in tags.Values) if (t.Go != null) UnityEngine.Object.Destroy(t.Go);
            tags.Clear();
            if (root != null) root.SetActive(false);
        }

        static void Build()
        {
            // Under the radio card (6) and every Reloaded screen (20+): a HUD element.
            root = Kit.MakeCanvas("RF Player Tags", 4);
            root.GetComponent<GraphicRaycaster>().enabled = false;
            rootRt = (RectTransform)root.transform;
            diamondFill = DiamondSprite(0f); diamondRing = DiamondSprite(5f);
        }

        static Tag Make(Actor a)
        {
            var t = new Tag { A = a };
            t.Go = Kit.Child("Tag", root.transform);
            t.Rt = (RectTransform)t.Go.transform;
            t.Rt.anchorMin = t.Rt.anchorMax = new Vector2(0.5f, 0.5f); t.Rt.sizeDelta = Vector2.zero;
            // Screen point -> anchoredPosition is relative to the canvas centre.
            t.Group = t.Go.AddComponent<CanvasGroup>(); t.Group.blocksRaycasts = false; t.Group.interactable = false;

            var d = Kit.Child("Diamond", t.Go.transform); t.Diamond = (RectTransform)d.transform;
            t.Diamond.anchorMin = t.Diamond.anchorMax = new Vector2(0.5f, 0.5f); t.Diamond.sizeDelta = new Vector2(DiamondSize, DiamondSize);
            // Dark backing a little larger than the white ring: the "subtle dark outline" for bright skies and sand.
            var back = Kit.Child("Back", d.transform);
            Kit.Fill(back, Vector2.zero, Vector2.one, new Vector2(-3, -3), new Vector2(3, 3));
            var bi = back.AddComponent<Image>(); bi.sprite = diamondFill; bi.color = Theme.Alpha(Theme.Background, 0.6f); bi.raycastTarget = false;
            var ring = Kit.Child("Ring", d.transform);
            Kit.Fill(ring, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var ri = ring.AddComponent<Image>(); ri.sprite = diamondRing; ri.color = Theme.TextPrimary; ri.raycastTarget = false;

            // Name pill above the diamond (our chip style: Surface, TextPrimary).
            var pill = Kit.Child("Name", t.Go.transform);
            var prt = (RectTransform)pill.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f); prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = new Vector2(0, DiamondSize / 2 + Tokens.Space.S);
            var pi = Kit.Img(pill, Theme.Alpha(Theme.Surface, 0.85f), true);   // Nick 11 Dec: Surface at ~85%, no new color
            t.NameGroup = pill.AddComponent<CanvasGroup>();
            t.Name = Kit.Label(pill.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, 0), new Vector2(-Tokens.Space.M, 0));
            var fit = pill.AddComponent<ContentSizeFitter>(); fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var hl = pill.AddComponent<HorizontalLayoutGroup>(); hl.padding = new RectOffset((int)Tokens.Space.M, (int)Tokens.Space.M, 0, 0); hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false;
            prt.sizeDelta = new Vector2(0, PillH);
            pi.raycastTarget = false;

            // Distance under the diamond (setting).
            t.Dist = Kit.Label(t.Go.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60, -DiamondSize / 2 - 26), new Vector2(60, -DiamondSize / 2 - 4));
            t.Dist.gameObject.AddComponent<Shadow>().effectColor = Theme.Alpha(Theme.Background, 0.8f);
            t.Dist.gameObject.SetActive(false);
            t.Go.SetActive(false);
            return t;
        }

        // A square-on-its-corner mask (white, antialiased): filled when w = 0, else a w px band (64 px texture).
        static Sprite DiamondSprite(float w)
        {
            const int n = 64; const float r = 31f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // L1 distance from the centre, in pixels measured perpendicular to the edge (/sqrt 2).
                    float l1 = (Mathf.Abs(x + 0.5f - n / 2f) + Mathf.Abs(y + 0.5f - n / 2f)) / 1.41421f;
                    float edge = r / 1.41421f - l1;   // > 0 inside
                    float a = Mathf.Clamp01(edge + 0.5f);
                    if (w > 0f) a *= Mathf.Clamp01(w - edge + 0.5f);
                    var px = Color.white; px.a = a; tex.SetPixel(x, y, px);   // a white alpha mask, tinted by the Image
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
