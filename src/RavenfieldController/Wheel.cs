// Radial "hold and flick" menu drawn with IMGUI (fast for an overlay; v0.57 puts it on the design tokens).
// One family for weapons, seats and squad (wireframes Wheel 1-3): neutral Surface segments, the highlighted one
// Accent with OnAccent text, the current weapon or seat with the green selection check, unusable items in
// TextDisabled with the reason under them. Centre: title, what the highlighted item does, its detail.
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
        public Action Execute;
        public WheelItem(string label, Action execute, string detail = "") { Label = label; Execute = execute; Detail = detail; }
    }

    public class Wheel
    {
        public bool IsOpen { get; private set; }
        public string Title = "";
        public string Button = "";       // prompt spec of the button that is held (release = choose)
        public int Selected = -1;
        readonly List<WheelItem> items = new List<WheelItem>();
        public Action OnClose;
        bool armed;
        public bool LeftStick;
        // Tactical map (v0.58): a smaller wheel around a point (reference 1080p GUI coordinates), no prompt bar.
        public Vector2? At;
        public float Scale = 1f;
        public bool ShowHints = true;           // picked with the left stick (the held button is under the right thumb)           // e.g. the squad wheel's aim preview

        static readonly Dictionary<int, Texture2D> wedges = new Dictionary<int, Texture2D>();
        static Texture2D disc, check;
        static GUIStyle labelStyle, subStyle, titleStyle, detailStyle, hintStyle;

        // Reference sizes at 1080p (the wireframe's 230/92 of 720, a little smaller so the HUD corners stay visible).
        internal const float R = 300f, Inner = 120f;
        const float GapDeg = 1.2f;

        public void Open(string title, List<WheelItem> newItems, string button = "")
        {
            Title = title;
            Button = button;
            items.Clear();
            items.AddRange(newItems);
            Selected = -1;
            armed = false;
            IsOpen = items.Count > 0;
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
            int hovered = WheelModel.IndexAt(stick.x, stick.y, items.Count);
            int next = WheelModel.Select(Selected, hovered, hovered >= 0 && items[hovered].Enabled);
            if (next == Selected) return false;
            Selected = next;
            return next >= 0;
        }

        public void Confirm()
        {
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
            float R = Wheel.R * Scale, Inner = Wheel.Inner * Scale;
            var oldColor = GUI.color;

            var wedge = Wedge(items.Count);
            var ring = new Rect(c.x - R, c.y - R, R * 2, R * 2);
            float step = 360f / items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(i * step, c);
                GUI.color = i == Selected ? Theme.Accent : Theme.Alpha(items[i].Enabled ? Theme.Surface : Theme.InteractiveDisabled, Tokens.Opacity.HudBacking);
                GUI.DrawTexture(ring, wedge);
                GUI.matrix = m;
            }
            GUI.color = Theme.Alpha(Theme.Background, 0.9f);
            GUI.DrawTexture(new Rect(c.x - Inner + 8, c.y - Inner + 8, (Inner - 8) * 2, (Inner - 8) * 2), disc);
            GUI.color = oldColor;

            float lr = (R + Inner) / 2f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                float a = i * Mathf.PI * 2f / items.Count;
                var p = new Vector2(c.x + Mathf.Sin(a) * lr, c.y - Mathf.Cos(a) * lr);
                Color text = i == Selected ? Theme.OnAccent : it.Enabled ? Theme.TextPrimary : Theme.TextDisabled;
                bool hasSub = !string.IsNullOrEmpty(it.Sub);
                float lw = 190f * Mathf.Max(Scale, 0.7f);
                int fs = Scale < 0.8f ? TS.Secondary : TS.Body;
                var lrect = new Rect(p.x - lw / 2f, p.y - (hasSub ? 26 : 14), lw, 28);
                labelStyle.normal.textColor = text;
                ImguiKit.FitLabel(lrect, it.Label, labelStyle, fs, TS.SmallStatus - 2);
                if (it.Current)
                {
                    float tw = Mathf.Min(labelStyle.CalcSize(new GUIContent(it.Label)).x, lw);
                    var cr = new Rect(p.x + tw / 2f + 4, lrect.center.y - 9, 18, 18);
                    GUI.color = Theme.SelectedOutline; GUI.DrawTexture(cr, disc);
                    GUI.color = Theme.OnAccent; GUI.DrawTexture(cr, check);
                    GUI.color = oldColor;
                }
                if (hasSub)
                {
                    subStyle.normal.textColor = i == Selected ? Theme.OnAccent : it.Enabled ? Theme.TextSecondary : Theme.TextDisabled;
                    GUI.Label(new Rect(p.x - lw / 2f, p.y + 2, lw, 24), it.Sub, subStyle);
                }
            }

            // Centre.
            var sel = Selected >= 0 ? items[Selected] : null;
            if (Scale >= 0.8f)
            {
                GUI.Label(new Rect(c.x - 100, c.y - 62, 200, 24), Title.ToUpperInvariant(), titleStyle);
                string detail = sel != null ? (string.IsNullOrEmpty(sel.Detail) ? sel.Label : sel.Detail) : LeftStick ? "Flick the left stick" : "Flick the right stick";
                GUI.Label(new Rect(c.x - 96, c.y - 34, 192, 66), detail, detailStyle);
                GUI.Label(new Rect(c.x - 96, c.y + 36, 192, 24), sel != null ? "Release to choose" : "Release here to cancel", hintStyle);
            }
            else   // small map wheel: the target's name only (the footer says what to do)
            {
                var tr = new Rect(c.x - Inner + 6, c.y - 30, (Inner - 6) * 2, 60);
                titleStyle.wordWrap = true;
                ImguiKit.FitLabel(tr, Title.ToUpperInvariant(), titleStyle, TS.SmallStatus - 2, 10);
                titleStyle.wordWrap = false;
            }
            GUI.matrix = old;
            if (!ShowHints) return;

            var hints = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(LeftStick ? "LS" : "RS", "Pick") };
            if (!string.IsNullOrEmpty(Button)) hints.Add(new KeyValuePair<string, string>(Button, sel != null ? "Release to choose" : "Release to cancel"));
            ImguiKit.HintBar(hints);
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
            detailStyle = new GUIStyle(labelStyle) { fontSize = TS.Secondary, fontStyle = FontStyle.Normal, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            detailStyle.normal.textColor = Theme.TextPrimary;
            hintStyle = new GUIStyle(subStyle);
            hintStyle.normal.textColor = Theme.TextSecondary;
        }

        // One ring segment pointing up (white, tinted by GUI.color, rotated per item). Anti-aliased on all four edges.
        static Texture2D Wedge(int count)
        {
            Texture2D t;
            if (wedges.TryGetValue(count, out t) && t != null) return t;
            const int N = 512;
            t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            float half = N / 2f, outer = half - 1f, inner = half * Inner / R;
            float halfAngle = (Mathf.PI / Mathf.Max(1, count)) - GapDeg * Mathf.Deg2Rad;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Abs(Mathf.Atan2(dx, dy));                      // 0 = up (texture rows go up)
                    float edge = Mathf.Min(outer - d, d - inner);
                    if (count > 1) edge = Mathf.Min(edge, (halfAngle - ang) * d);   // arc distance to the side edge
                    byte a = (byte)(Mathf.Clamp01(edge + 0.5f) * 255f);
                    px[y * N + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px); t.Apply();
            wedges[count] = t;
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
