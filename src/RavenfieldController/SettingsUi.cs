// Controller-friendly settings panel (IMGUI) for this mod's config entries.
// LB/RB: tab. Up/down: pick a setting. Left/right: change it. A: toggle / next. B or Start: close.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    public class SettingsUi
    {
        public bool IsOpen { get; private set; }
        readonly ConfigFile config;
        List<ConfigEntryBase> entries = new List<ConfigEntryBase>();
        int index;
        float repeatAt;
        int heldDir;
        Vector2 scroll;
        static Texture2D white;
        static GUIStyle rowStyle, valueStyle, headStyle, hintStyle;

        public SettingsUi(ConfigFile config) { this.config = config; }

        // Tab name -> config sections shown on it, in order.
        static readonly string[][] Tabs =
        {
            new[] { "BUTTONS", "Controls" },
            new[] { "AIM & STICKS", "Look", "Sticks" },
            new[] { "VEHICLES", "Vehicles", "Markers" },
            new[] { "FEEDBACK", "Rumble" },
        };
        int tab;

        public void Open()
        {
            IsOpen = true;
            LoadTab(tab);
        }

        void LoadTab(int t)
        {
            tab = (t % Tabs.Length + Tabs.Length) % Tabs.Length;
            var sections = Tabs[tab].Skip(1).ToList();
            entries = config.Keys.Select(k => config[k])
                .Where(e => sections.Contains(e.Definition.Section))
                .OrderBy(e => sections.IndexOf(e.Definition.Section)).ToList();
            index = 0;
            scroll = Vector2.zero;
        }

        public void Close() { IsOpen = false; config.Save(); }

        public void Update(Gamepad pad)
        {
            if (!IsOpen) return;
            if (pad.Pressed(Btn.B) || pad.Pressed(Btn.Start) || pad.Pressed(Btn.Back)) { Close(); return; }
            if (pad.Pressed(Btn.LB)) LoadTab(tab - 1);
            if (pad.Pressed(Btn.RB)) LoadTab(tab + 1);
            if (entries.Count == 0) return;

            int v = 0;
            if (pad.Held(Btn.DUp) || pad.LeftStick.y > 0.5f) v = -1;
            else if (pad.Held(Btn.DDown) || pad.LeftStick.y < -0.5f) v = 1;
            int h = 0;
            if (pad.Held(Btn.DLeft) || pad.LeftStick.x < -0.5f) h = -1;
            else if (pad.Held(Btn.DRight) || pad.LeftStick.x > 0.5f) h = 1;

            int dir = v != 0 ? v * 10 : h;
            if (dir == 0) heldDir = 0;
            else if (dir != heldDir || Time.unscaledTime >= repeatAt)
            {
                repeatAt = Time.unscaledTime + (dir != heldDir ? 0.4f : 0.08f);
                heldDir = dir;
                if (v != 0) index = Mathf.Clamp(index + v, 0, entries.Count - 1);
                else Adjust(entries[index], h);
            }
            if (pad.Pressed(Btn.A)) Adjust(entries[index], 1);
        }

        static void Adjust(ConfigEntryBase e, int dir)
        {
            var t = e.SettingType;
            if (t == typeof(bool)) e.BoxedValue = !(bool)e.BoxedValue;
            else if (t == typeof(float))
            {
                float min = 0f, max = 1f;
                if (e.Description.AcceptableValues is AcceptableValueRange<float> r) { min = r.MinValue; max = r.MaxValue; }
                float step = StepFor(max - min);
                float val = Mathf.Round(((float)e.BoxedValue + dir * step) / step) * step;
                e.BoxedValue = Mathf.Clamp(val, min, max);
            }
            else if (t == typeof(int))
            {
                int min = 0, max = 100;
                if (e.Description.AcceptableValues is AcceptableValueRange<int> r) { min = r.MinValue; max = r.MaxValue; }
                e.BoxedValue = Mathf.Clamp((int)e.BoxedValue + dir, min, max);
            }
            else if (t.IsEnum)
            {
                var values = Enum.GetValues(t);
                int i = Array.IndexOf(values, e.BoxedValue);
                e.BoxedValue = values.GetValue(((i + dir) % values.Length + values.Length) % values.Length);
            }
        }

        static float StepFor(float range)
        {
            if (range >= 200f) return 5f;
            if (range >= 20f) return 1f;
            if (range >= 2f) return 0.1f;
            return 0.01f;
        }

        static string Show(ConfigEntryBase e)
        {
            var o = e.BoxedValue;
            if (o is bool b) return b ? "On" : "Off";
            if (o is float f)
            {
                if (f == 0f && e.Definition.Key.EndsWith("ZoomFOV")) return "Game default";
                if (f == 0f && e.Definition.Key == "MarkerLifetime") return "Never";
                if (e.Definition.Key == "MarkerLifetime") return f.ToString("0") + " s";
                return f >= 20f ? f.ToString("0") : f.ToString("0.00");
            }
            return o.ToString();
        }

        static string Pretty(string key)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                if (i > 0 && char.IsUpper(key[i]) && !char.IsUpper(key[i - 1])) sb.Append(' ');
                sb.Append(key[i]);
            }
            return sb.ToString();
        }

        public void Draw()
        {
            if (!IsOpen) return;
            Styles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            var panel = new Rect(w / 2 - 480, 90, 960, h - 180);
            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.55f));
            Fill(panel, new Color(0.07f, 0.08f, 0.1f, 0.96f));
            GUI.Label(new Rect(panel.x, panel.y + 14, panel.width, 40), "MOD SETTINGS", headStyle);

            // Tab bar
            float tabW = (panel.width - 40) / Tabs.Length;
            for (int t = 0; t < Tabs.Length; t++)
            {
                var r = new Rect(panel.x + 20 + t * tabW, panel.y + 62, tabW - 6, 38);
                Fill(r, t == tab ? new Color(0.95f, 0.65f, 0.15f, 0.9f) : new Color(1, 1, 1, 0.08f));
                if (GUI.Button(r, "", GUIStyle.none)) { LoadTab(t); }
                GUI.Label(r, Tabs[t][0], valueStyle);
            }
            GUI.Label(new Rect(panel.x + 20, panel.y + 62, 60, 38), "LB", hintStyle);
            GUI.Label(new Rect(panel.xMax - 50, panel.y + 62, 40, 38), "RB", hintStyle);

            const float rowH = 46f;
            var view = new Rect(panel.x + 20, panel.y + 112, panel.width - 40, panel.height - 172);
            float contentH = entries.Count * rowH + Sections() * 34f;
            // Keep the selected row visible.
            float selY = RowY(index, rowH);
            if (selY < scroll.y) scroll.y = selY - 40;
            if (selY + rowH > scroll.y + view.height) scroll.y = selY + rowH - view.height + 40;
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - 20, contentH));

            string section = null;
            float y = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.Definition.Section != section)
                {
                    section = e.Definition.Section;
                    GUI.Label(new Rect(8, y + 6, 400, 28), section.ToUpperInvariant(), hintStyle);
                    y += 34;
                }
                var row = new Rect(0, y, view.width - 20, rowH - 4);
                if (i == index) Fill(row, new Color(0.95f, 0.65f, 0.15f, 0.9f));
                else if (row.Contains(Event.current.mousePosition)) Fill(row, new Color(1, 1, 1, 0.06f));
                GUI.Label(new Rect(16, y, 520, rowH - 4), Pretty(e.Definition.Key), rowStyle);
                if (GUI.Button(new Rect(row.xMax - 330, y + 6, 40, rowH - 16), "<")) { index = i; Adjust(e, -1); }
                GUI.Label(new Rect(row.xMax - 285, y, 230, rowH - 4), Show(e), valueStyle);
                if (GUI.Button(new Rect(row.xMax - 50, y + 6, 40, rowH - 16), ">")) { index = i; Adjust(e, 1); }
                y += rowH;
            }
            GUI.EndScrollView();

            string desc = entries.Count > 0 ? entries[index].Description.Description : "";
            GUI.Label(new Rect(panel.x + 24, panel.yMax - 58, panel.width - 48, 50), desc + "\nLB/RB: tab   D-pad: choose and change   A: toggle   B: close", hintStyle);
            GUI.matrix = old;
        }

        int Sections() => entries.Select(e => e.Definition.Section).Distinct().Count();

        float RowY(int i, float rowH)
        {
            float y = 0; string section = null;
            for (int k = 0; k <= i && k < entries.Count; k++)
            {
                if (entries[k].Definition.Section != section) { section = entries[k].Definition.Section; y += 34; }
                if (k < i) y += rowH;
            }
            return y;
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        static void Styles()
        {
            if (white != null) return;
            white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            rowStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleLeft };
            rowStyle.normal.textColor = Color.white;
            valueStyle = new GUIStyle(rowStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            headStyle = new GUIStyle(rowStyle) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            hintStyle = new GUIStyle(rowStyle) { fontSize = 16, wordWrap = true, alignment = TextAnchor.UpperLeft };
            hintStyle.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
        }
    }
}
