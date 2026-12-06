// Radial "hold and flick" menu drawn with IMGUI.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    public class WheelItem
    {
        public string Label;
        public string Detail;
        public bool Enabled = true;
        public Action Execute;
        public WheelItem(string label, Action execute, string detail = "") { Label = label; Execute = execute; Detail = detail; }
    }

    public class Wheel
    {
        public bool IsOpen { get; private set; }
        public string Title = "";
        public int Selected = -1;
        readonly List<WheelItem> items = new List<WheelItem>();

        static Texture2D disc, pill, pillSel;
        static GUIStyle labelStyle, titleStyle, detailStyle;

        public void Open(string title, List<WheelItem> newItems)
        {
            Title = title;
            items.Clear();
            items.AddRange(newItems);
            Selected = -1;
            IsOpen = items.Count > 0;
        }

        public void Close() { IsOpen = false; }

        // Returns true if the highlighted item changed (for a rumble tick).
        public bool UpdateSelection(Vector2 stick)
        {
            if (!IsOpen) return false;
            if (stick.magnitude < 0.5f) { Selected = -1; return false; }
            float angle = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg; // 0 = up, clockwise
            if (angle < 0f) angle += 360f;
            float step = 360f / items.Count;
            int idx = Mathf.RoundToInt(angle / step) % items.Count;
            if (!items[idx].Enabled || idx == Selected) return false;
            Selected = idx;
            return true;
        }

        public void Confirm()
        {
            if (IsOpen && Selected >= 0 && Selected < items.Count && items[Selected].Enabled)
            {
                try { items[Selected].Execute?.Invoke(); }
                catch (Exception e) { Plugin.Log.LogWarning("Wheel action failed: " + e); }
            }
            IsOpen = false;
        }

        public void Draw()
        {
            if (!IsOpen) return;
            EnsureStyles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            var c = new Vector2(w / 2f, h / 2f);
            const float R = 230f, itemR = 165f;

            GUI.DrawTexture(new Rect(c.x - R, c.y - R, R * 2, R * 2), disc);

            for (int i = 0; i < items.Count; i++)
            {
                float a = i * Mathf.PI * 2f / items.Count;
                var p = new Vector2(c.x + Mathf.Sin(a) * itemR, c.y - Mathf.Cos(a) * itemR);
                var r = new Rect(p.x - 85, p.y - 26, 170, 52);
                GUI.DrawTexture(r, i == Selected ? pillSel : pill);
                var prev = GUI.color;
                if (!items[i].Enabled) GUI.color = new Color(1, 1, 1, 0.35f);
                GUI.Label(r, items[i].Label, labelStyle);
                GUI.color = prev;
            }

            GUI.Label(new Rect(c.x - 120, c.y - 40, 240, 30), Title, titleStyle);
            string detail = Selected >= 0 ? (string.IsNullOrEmpty(items[Selected].Detail) ? items[Selected].Label : items[Selected].Detail) : "Flick the right stick";
            GUI.Label(new Rect(c.x - 120, c.y - 6, 240, 50), detail, detailStyle);
            GUI.matrix = old;
        }

        static void EnsureStyles()
        {
            if (disc != null) return;
            disc = Circle(256, new Color(0.05f, 0.06f, 0.08f, 0.72f), 0.98f, 0.32f);
            pill = Rounded(170, 52, new Color(0.15f, 0.17f, 0.2f, 0.85f));
            pillSel = Rounded(170, 52, new Color(0.95f, 0.65f, 0.15f, 0.95f));
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 19, fontStyle = FontStyle.Bold, wordWrap = true };
            labelStyle.normal.textColor = Color.white;
            titleStyle = new GUIStyle(labelStyle) { fontSize = 22 };
            titleStyle.normal.textColor = new Color(0.95f, 0.65f, 0.15f);
            detailStyle = new GUIStyle(labelStyle) { fontSize = 16, fontStyle = FontStyle.Normal };
            detailStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
        }

        // Ring texture: filled between inner and outer radius fractions, soft edges.
        static Texture2D Circle(int size, Color col, float outer, float inner)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    float a = Mathf.Clamp01((outer - d) * 40f) * Mathf.Clamp01((d - inner) * 40f + 0.35f);
                    t.SetPixel(x, y, new Color(col.r, col.g, col.b, col.a * a));
                }
            t.Apply();
            return t;
        }

        static Texture2D Rounded(int w, int h, Color col)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = h / 2f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, w - r);
                    float d = new Vector2(x + 0.5f - cx, y + 0.5f - r).magnitude;
                    t.SetPixel(x, y, new Color(col.r, col.g, col.b, col.a * Mathf.Clamp01(r - d)));
                }
            t.Apply();
            return t;
        }
    }
}
