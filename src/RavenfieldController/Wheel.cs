// Radial "hold and flick" menu drawn with IMGUI (fast for an overlay), on the design tokens.
// v0.58.3 (Nick 2026-12-08, boards Wheel R1-R3): an open-centre thin ring so the reticle, the battlefield and the
// target marker stay visible. Charcoal Surface segments at ~80% opacity with a small gap, off-white labels, the
// highlighted segment outlined in Accent (no fill), the current weapon or seat with the green selection check,
// unusable items in TextDisabled. Title and the highlighted item's one-line description sit above the ring; the
// instructions are in the prompt bar. One component, a style per wheel (Outer, InnerRatio, ShowSubs).
using System;
using System.Collections.Generic;
using UnityEngine;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    public class WheelItem
    {
        public string Label;
        public string Detail;
        public string Sub = "";          // small line under the label (ammo, occupant, why it is unavailable)
        public bool Enabled = true;
        public bool Current;             // the weapon or seat you have now (selection check)
        public string Icon;              // UX-05c: Lucide id (Icons), tinted like the label
        public Sprite Art;               // UX-05c: the game's own weapon picture (drawn untinted, above the label)
        public Action Execute;
        public WheelItem(string label, Action execute, string detail = "") { Label = label; Execute = execute; Detail = detail; }
    }

    public class Wheel
    {
        public bool IsOpen { get; private set; }
        public int Count => items.Count;
        public string Title = "";
        public string Button = "";       // prompt spec of the button that is held (release = choose)
        public int Selected = -1;
        int hovered = -1;                // where the stick points, even at an unusable item (its reason shows)
        readonly List<WheelItem> items = new List<WheelItem>();
        public Action OnClose;
        bool armed;
        public bool LeftStick;           // picked with the left stick (the held button is under the right thumb)
        public Vector2? At;              // centre in reference 1080p GUI coordinates (default: screen centre)
        public bool ShowHints = true;    // the prompt bar (the tactical map has its own footer)
        public bool ShowCancel = true;   // B cancels (gameplay wheels; the tactical map wheel has its own footer)
        public static float Deadzone = WheelModel.DefaultDeadzone;   // [Controls] WheelDeadzone (Plugin), clamped

        // Style (reference px at 1080p). Defaults = squad wheel (board Wheel R1).
        public float Outer = 260f;
        public float InnerRatio = 0.72f;
        public float SegmentAlpha = 0.8f;
        public bool ShowSubs;            // a second line under each label (the weapon wheel's ammo)

        public float Inner => Outer * InnerRatio;
        public void Style(float outer, float innerRatio, bool subs) { Outer = outer; InnerRatio = innerRatio; ShowSubs = subs; }

        static readonly Dictionary<string, Texture2D> wedges = new Dictionary<string, Texture2D>();
        static Texture2D check, disc, white;
        static GUIStyle labelStyle, subStyle, titleStyle, detailStyle;
        const float GapDeg = 1.2f, FocusWidth = 2.5f;

        public void Open(string title, List<WheelItem> newItems, string button = "")
        {
            Title = title;
            Button = button;
            items.Clear();
            items.AddRange(newItems);
            Selected = -1; hovered = -1;
            armed = false;
            IsOpen = items.Count > 0;
            GameplayTrace.Note("wheel", "open " + title + " (" + items.Count + " items, " + button + ")");
        }

        public void Close()
        {
            if (IsOpen && OnClose != null) { try { OnClose(); } catch (Exception) { } }
            OnClose = null;
            IsOpen = false;
        }

        // Returns true if the highlighted item changed (for a rumble tick).
        public bool UpdateSelection(Vector2 stick)
        {
            if (!IsOpen) return false;
            // Left-stick wheels open while you may still be walking: wait for the stick to come back to the centre
            // once, so releasing the button right away doesn't pick whatever you were walking toward.
            if (LeftStick && !armed) { if (stick.magnitude < 0.5f) armed = true; else return false; }
            hovered = WheelModel.IndexAt(stick.x, stick.y, items.Count, WheelModel.ClampDeadzone(Deadzone), hovered);
            int next = WheelModel.Select(Selected, hovered, hovered >= 0 && items[hovered].Enabled);
            if (next == Selected) return false;
            Selected = next;
            return next >= 0;
        }

        // UX-05c: B (or anything that must not pick) closes without running anything.
        public void Cancel(string why)
        {
            if (!IsOpen) return;
            GameplayTrace.Note("wheel", "cancel " + Title + " (" + why + ")");
            Close();
        }

        public void Confirm()
        {
            GameplayTrace.Note("wheel", "release " + Title + " -> " + (IsOpen && Selected >= 0 && Selected < items.Count ? items[Selected].Label + (items[Selected].Enabled ? "" : " (disabled)") : "cancel (centre)"));
            if (IsOpen && Selected >= 0 && Selected < items.Count && items[Selected].Enabled)
            {
                try { items[Selected].Execute?.Invoke(); }
                catch (Exception e) { Plugin.Log.LogWarning("Wheel action failed: " + e); }
            }
            Close();
        }

        public void Draw()
        {
            if (!IsOpen) return;
            EnsureStyles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            var c = At ?? new Vector2(w / 2f, h / 2f);
            float R = Outer, In = Inner;
            var oldColor = GUI.color;

            // Segments; the highlighted one gets an Accent outline of the same shape. Centre stays empty.
            var fill = Wedge(items.Count, InnerRatio, 0f);
            var edge = Wedge(items.Count, InnerRatio, FocusWidth * 256f / R);
            var ring = new Rect(c.x - R, c.y - R, R * 2, R * 2);
            float step = 360f / items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                var m = GUI.matrix;
                // Not GUIUtility.RotateAroundPivot: it puts the pivot in screen pixels but rotates after our
                // height/1080 scale, so above 1080p the segments flew apart (desktop at 1440p, COOP-00 11 Dec).
                GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0f, 0f, i * step), Vector3.one) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
                GUI.color = Theme.Alpha(items[i].Enabled ? Theme.Surface : Theme.InteractiveDisabled, SegmentAlpha);
                GUI.DrawTexture(ring, fill);
                if (i == Selected) { GUI.color = Theme.Accent; GUI.DrawTexture(ring, edge); }
                GUI.matrix = m;
            }
            GUI.color = oldColor;

            bool small = R < 150f;
            int fs = small ? TS.Secondary : TS.Body;
            float lr = (R + In) / 2f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                float a = i * Mathf.PI * 2f / items.Count;
                var p = new Vector2(c.x + Mathf.Sin(a) * lr, c.y - Mathf.Cos(a) * lr);
                bool sub = ShowSubs && !string.IsNullOrEmpty(it.Sub);
                // UX-05c: weapon art (game picture) or a Lucide icon above the label; a lock on unusable items.
                // Block = [picture] [label] [sub], centred on the ring's mid radius. Sizes in reference px (1080p).
                Sprite pic = it.Art != null ? it.Art : !small && !string.IsNullOrEmpty(it.Icon) ? Icons.Get(it.Icon) : null;
                float picH = pic == null ? 0f : it.Art != null ? 34f : 22f, gap = pic == null ? 0f : 2f;
                float blockH = picH + gap + 24f + (sub ? 18f : 0f);
                float y0 = p.y - blockH / 2f;
                Color tint = it.Enabled ? Theme.TextPrimary : Theme.TextDisabled;
                if (pic != null)
                {
                    float pw = it.Art != null ? Mathf.Min(112f, picH * pic.rect.width / Mathf.Max(1f, pic.rect.height)) : picH;
                    var pr = new Rect(p.x - pw / 2f, y0, pw, picH);
                    GUI.color = it.Art != null ? (it.Enabled ? Color.white : Theme.Alpha(Color.white, 0.45f)) : tint;
                    DrawSprite(pr, pic);
                    GUI.color = oldColor;
                }
                float lw = small ? 150f : 190f;
                var lrect = new Rect(p.x - lw / 2f, y0 + picH + gap - 2f, lw, 28);
                labelStyle.normal.textColor = tint;
                ImguiKit.FitLabel(lrect, it.Label, labelStyle, fs, TS.SmallStatus - 2);
                float tw = Mathf.Min(labelStyle.CalcSize(new GUIContent(it.Label)).x, lw);
                if (it.Current)
                {
                    var cr = new Rect(p.x + tw / 2f + 4, lrect.center.y - 9, 18, 18);
                    GUI.color = Theme.SelectedOutline; GUI.DrawTexture(cr, disc);
                    GUI.color = Theme.OnAccent; GUI.DrawTexture(cr, check);
                    GUI.color = oldColor;
                }
                else if (!it.Enabled && !small)
                {
                    var lk = Icons.Get("lock");
                    if (lk != null) { GUI.color = Theme.TextDisabled; DrawSprite(new Rect(p.x + tw / 2f + 4, lrect.center.y - 8, 16, 16), lk); GUI.color = oldColor; }
                }
                if (sub)
                {
                    subStyle.normal.textColor = it.Enabled ? Theme.TextSecondary : Theme.TextDisabled;
                    GUI.Label(new Rect(p.x - lw / 2f, lrect.yMax - 6, lw, 22), it.Sub, subStyle);
                }
            }

            // Above the ring: title, then the pointed-at item's description (or why it can't be used).
            var hov = hovered >= 0 && hovered < items.Count ? items[hovered] : Selected >= 0 ? items[Selected] : null;
            string desc = hov == null ? "" : !hov.Enabled && !string.IsNullOrEmpty(hov.Sub) ? hov.Sub : string.IsNullOrEmpty(hov.Detail) ? "" : hov.Detail;
            float top = c.y - R;
            titleStyle.fontSize = small ? TS.SmallStatus - 2 : TS.SectionLabel;
            bool showDesc = desc.Length > 0 && !small;
            // UX-05c: title and description on one HudBacking plate (they were unreadable over bright scenery).
            string tt = Title.ToUpperInvariant();
            float plateW = Mathf.Max(titleStyle.CalcSize(new GUIContent(tt)).x, showDesc ? detailStyle.CalcSize(new GUIContent(desc)).x : 0f) + 32f;
            plateW = Mathf.Min(plateW, 540f);
            var plate = new Rect(c.x - plateW / 2f, top - (showDesc ? 62 : 36) - 4, plateW, showDesc ? 58 : 30);
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            GUI.DrawTexture(plate, white, ScaleMode.StretchToFill, true, 0, Theme.HudBacking, 0, 12);
            GUI.Label(new Rect(c.x - 200, top - (showDesc ? 56 : 30) - 3, 400, 24), tt, titleStyle);
            if (showDesc) GUI.Label(new Rect(c.x - 260, top - 32 - 3, 520, 26), desc, detailStyle);
            GUI.matrix = old;
            if (!ShowHints) return;

            // Pad-only specs ("X|"): the wheels open from the pad only, so the keyboard gets no invented keys (UX-05c, D8).
            var hints = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>((LeftStick ? "LS" : "RS") + "|", "Pick") };
            if (!string.IsNullOrEmpty(Button)) hints.Add(new KeyValuePair<string, string>(Button + "|", Selected >= 0 ? "Release to choose" : "Release to cancel"));
            if (ShowCancel) hints.Add(new KeyValuePair<string, string>("B|", "Cancel"));
            ImguiKit.HintBar(hints);
        }

        // A sprite (maybe one of an atlas) into r, keeping its aspect, tinted by GUI.color.
        static void DrawSprite(Rect r, Sprite sp)
        {
            if (sp == null || sp.texture == null) return;
            var tr = sp.textureRect; var t = sp.texture;
            float aspect = tr.width / Mathf.Max(1f, tr.height);
            float w = r.width, h = r.height;
            if (w / h > aspect) w = h * aspect; else h = w / aspect;
            var d = new Rect(r.center.x - w / 2f, r.center.y - h / 2f, w, h);
            GUI.DrawTextureWithTexCoords(d, t, new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height));
        }

        static void EnsureStyles()
        {
            if (disc != null) return;
            disc = Circle(128);
            check = Skin.Check().texture;
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = TS.Body, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
            subStyle = new GUIStyle(labelStyle) { fontSize = TS.SmallStatus, fontStyle = FontStyle.Normal };
            titleStyle = new GUIStyle(labelStyle) { fontSize = TS.SectionLabel };
            titleStyle.normal.textColor = Theme.TextSecondary;
            detailStyle = new GUIStyle(labelStyle) { fontSize = TS.Secondary, fontStyle = FontStyle.Normal };
            detailStyle.normal.textColor = Theme.TextPrimary;
        }

        // One ring segment pointing up (white, tinted by GUI.color, rotated per item), anti-aliased on all edges.
        // outline > 0: only a band of that width (texture px, texture = 512 for the whole ring) along the edges.
        static Texture2D Wedge(int count, float innerRatio, float outline)
        {
            string key = count + "/" + innerRatio.ToString("0.000") + "/" + outline.ToString("0.0");
            Texture2D t;
            if (wedges.TryGetValue(key, out t) && t != null) return t;
            const int N = 512;
            t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            float half = N / 2f, outer = half - 1f, inner = outer * innerRatio;
            float halfAngle = (Mathf.PI / Mathf.Max(1, count)) - GapDeg * Mathf.Deg2Rad;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Abs(Mathf.Atan2(dx, dy));                      // 0 = up (texture rows go up)
                    float e = Mathf.Min(outer - d, d - inner);
                    if (count > 1) e = Mathf.Min(e, (halfAngle - ang) * d);          // arc distance to the side edge
                    float a = Mathf.Clamp01(e + 0.5f);
                    if (outline > 0f) a *= Mathf.Clamp01(outline - e + 0.5f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply();
            wedges[key] = t;
            return t;
        }

        static Texture2D Circle(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(half - 1f - d + 0.5f) * 255f));
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }
    }
}
