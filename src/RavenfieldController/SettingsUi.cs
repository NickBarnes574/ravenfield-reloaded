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

        class Group { public string Title; public Texture2D Icon; public List<ConfigEntryBase> Entries = new List<ConfigEntryBase>(); }

        List<Group> groups = new List<Group>();
        List<ConfigEntryBase> entries = new List<ConfigEntryBase>(); // flat, in display order
        int index, tab, heldDir, layoutCtx;
        float repeatAt;
        Vector2 scroll;

        // Tab name, icon, config sections shown on it.
        static readonly (string name, string icon, string[] sections)[] Tabs =
        {
            ("BUTTONS", "pad", new[] { "Controls" }),
            ("AIMING", "crosshair", new[] { "Look", "Sticks" }),
            ("VEHICLES", "tank", new[] { "Vehicles", "Markers" }),
            ("RETICLES", "reticle", new[] { "Reticles" }),
            ("FEEDBACK", "rumble", new[] { "Rumble", "Interface", "MapLists" }),
            ("LAYOUT", "pad", new string[0]),
        };

        // Colours
        static readonly Color Accent = Theme.Accent;
        static readonly Color PanelBg = Theme.Alpha(Theme.Background, 0.97f);
        static readonly Color CardBg = Theme.Surface;
        static readonly Color RowSel = Theme.Alpha(Theme.Accent, 0.16f);
        static readonly Color Muted = Theme.TextSecondary;
        static readonly Color On = Theme.Success;
        static readonly Color Track = Theme.Interactive;

        static Texture2D white;
        static GUIStyle label, labelBold, valueStyle, title, subtitle, small, tabStyle, glyph;
        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        readonly ConfigEntry<bool> showAdvanced;
        float resetHold, notifyUntil, confirmResetUntil;
        string notify;

        // Fine-tuning settings, hidden unless Advanced options is on.
        static readonly HashSet<string> Advanced = new HashSet<string>
        {
            "Look.ResponseCurve", "Look.AimDownSightsMultiplier", "Look.TurnBoost", "Look.TurnBoostDelay", "Look.TurnBoostRampTime",
            "Sticks.Deadzone", "Sticks.OuterDeadzone",
            "Controls.SprintAutoHold", "Controls.WheelHoldTime",
            "Vehicles.HelicopterZoomFOV", "Vehicles.PlaneZoomFOV", "Vehicles.AircraftCameraLag", "Vehicles.LandCameraLag",
            "Vehicles.LandCameraHeight", "Vehicles.ChaseCameraRecenterDelay", "Vehicles.LandTurretTraverseSpeed",
            "Vehicles.LandTurretElevationSpeed", "Vehicles.PlaneAssistStrength",
            "Markers.MaxMarkers", "Markers.MarkerLifetime",
            "Reticles.ReticleOpacity", "Reticles.ShowReloadProgress",
        };
        internal static bool IsAdvanced(ConfigEntryBase e) => Advanced.Contains(e.Definition.Section + "." + e.Definition.Key);
        internal static bool IsDefault(ConfigEntryBase e) => Equals(e.BoxedValue, e.DefaultValue);

        public SettingsUi(ConfigFile config)
        {
            this.config = config;
            showAdvanced = config.Bind("Settings", "ShowAdvanced", false, "Show fine-tuning settings in the Mod Settings panel.");
        }

        void Notify(string text) { notify = text; notifyUntil = Time.unscaledTime + 2f; }

        void ToggleAdvanced()
        {
            var cur = entries.Count > 0 ? entries[index] : null;
            showAdvanced.Value = !showAdvanced.Value;
            LoadTab(tab);
            if (cur != null && entries.Contains(cur)) index = entries.IndexOf(cur);
            Notify(showAdvanced.Value ? "Advanced options shown" : "Advanced options hidden");
        }

        void ResetTab()
        {
            var sections = Tabs[tab].sections;
            foreach (var e in config.Keys.Select(k => config[k]).Where(e => sections.Contains(e.Definition.Section)))
                e.BoxedValue = e.DefaultValue;
            Notify(Tabs[tab].name + " reset to defaults");
        }

        public void Open() { IsOpen = true; LoadTab(tab); }
        public void OpenTab(string name) { int i = Array.FindIndex(Tabs, t => t.name == name); if (i >= 0) tab = i; Open(); }
        internal bool ShowAdvanced { get => showAdvanced.Value; set => showAdvanced.Value = value; }
        public void Close() { IsOpen = false; config.Save(); Profiles.SaveActive(); }

        void LoadTab(int t)
        {
            tab = (t % Tabs.Length + Tabs.Length) % Tabs.Length;
            var sections = Tabs[tab].sections.ToList();
            groups = new List<Group>();
            foreach (var e in config.Keys.Select(k => config[k])
                         .Where(e => sections.Contains(e.Definition.Section) && (showAdvanced.Value || !IsAdvanced(e)))
                         .OrderBy(e => sections.IndexOf(e.Definition.Section)))
            {
                var (gt, gi) = GroupOf(e);
                var g = groups.FirstOrDefault(x => x.Title == gt);
                if (g == null) { g = new Group { Title = gt, Icon = Icon(gi) }; groups.Add(g); }
                g.Entries.Add(e);
            }
            // The main "...Controls" choice leads its group.
            foreach (var g in groups) g.Entries = g.Entries.OrderBy(e => e.Definition.Key.EndsWith("Controls") ? 0 : 1).ToList();
            entries = groups.SelectMany(g => g.Entries).ToList();
            index = 0;
            scroll = Vector2.zero;
        }

        // Splits config sections into friendlier groups.
        internal static (string, string) GroupOf(ConfigEntryBase e)
        {
            string k = e.Definition.Key;
            switch (e.Definition.Section)
            {
                case "Controls":
                    if (k.Contains("Wheel")) return ("Wheels", "wheel");
                    if (k.Contains("Profile") || k.Contains("Hints")) return ("Controller", "pad");
                    if (k.Contains("Sprint") || k.Contains("Crouch") || k.Contains("Prone")) return ("Movement", "run");
                    if (k.EndsWith("Slot")) return ("Extra loadout slots", "pad");
                    return ("Buttons", "pad");
                case "Look": return k.StartsWith("AimAssist") ? ("Aim assist", "crosshair") : ("Look speed", "crosshair");
                case "Sticks": return ("Sticks", "stick");
                case "Vehicles":
                    if (k.StartsWith("Helicopter") || k.StartsWith("CustomHelicopter")) return ("Helicopters", "heli");
                    if (k.StartsWith("Plane") || k.StartsWith("CustomPlane")) return ("Planes", "plane");
                    if (k.StartsWith("Land")) return ("Ground vehicles and boats", "tank");
                    if (k.StartsWith("Aircraft") || k.StartsWith("SmoothAircraft")) return ("Aircraft", "plane");
                    return ("General", "camera");
                case "Markers": return ("Markers (aircraft and binoculars)", "marker");
                case "Rumble": return ("Vibration", "rumble");
                case "Interface": return ("Menus", "gear");
                case "MapLists": return ("Map lists", "gear");
                case "Reticles": return k.EndsWith("Reticle") ? ("Reticle style", "reticle") : ("Appearance", "crosshair");
            }
            return (e.Definition.Section, "pad");
        }

        // ---------------- input ----------------
        public void Update(Gamepad pad)
        {
            if (!IsOpen) return;
            if (pad.Pressed(Btn.B) || pad.Pressed(Btn.Start) || pad.Pressed(Btn.Back)) { Close(); return; }
            if (pad.Pressed(Btn.LB)) LoadTab(tab - 1);
            if (pad.Pressed(Btn.RB)) LoadTab(tab + 1);
            if (pad.Pressed(Btn.Y)) ToggleAdvanced();
            // X: reset the selected setting. Hold X: reset the whole tab.
            if (pad.Held(Btn.X))
            {
                if (resetHold >= 0f) resetHold += Time.unscaledDeltaTime;
                if (resetHold > 1f) { ResetTab(); resetHold = -1f; }
            }
            else
            {
                if (resetHold > 0f && resetHold < 0.4f && entries.Count > 0)
                {
                    var e = entries[index];
                    if (!IsDefault(e)) { e.BoxedValue = e.DefaultValue; Notify(Pretty(e.Definition.Key) + " reset"); }
                }
                resetHold = 0f;
            }
            bool layoutTab = Tabs[tab].name == "LAYOUT";
            if (layoutTab)
            {
                int hh = (pad.Pressed(Btn.DLeft) || (pad.LeftStick.x < -0.5f && heldDir != -1)) ? -1 : (pad.Pressed(Btn.DRight) || (pad.LeftStick.x > 0.5f && heldDir != 1)) ? 1 : 0;
                heldDir = pad.LeftStick.x < -0.5f ? -1 : pad.LeftStick.x > 0.5f ? 1 : 0;
                if (hh != 0) layoutCtx = (layoutCtx + hh + Layouts.CtxNames.Length) % Layouts.CtxNames.Length;
                return;
            }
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

        static bool Range(ConfigEntryBase e, out float min, out float max)
        {
            min = 0; max = 1;
            if (e.Description.AcceptableValues is AcceptableValueRange<float> rf) { min = rf.MinValue; max = rf.MaxValue; return true; }
            if (e.Description.AcceptableValues is AcceptableValueRange<int> ri) { min = ri.MinValue; max = ri.MaxValue; return true; }
            return false;
        }

        internal static void Adjust(ConfigEntryBase e, int dir)
        {
            var t = e.SettingType;
            if (t == typeof(bool)) e.BoxedValue = !(bool)e.BoxedValue;
            else if (t == typeof(float))
            {
                Range(e, out float min, out float max);
                float step = StepFor(max - min);
                float val = Mathf.Round(((float)e.BoxedValue + dir * step) / step) * step;
                e.BoxedValue = Mathf.Clamp(val, min, max);
            }
            else if (t == typeof(int))
            {
                if (!Range(e, out float min, out float max)) { min = 0; max = 100; }
                e.BoxedValue = Mathf.Clamp((int)e.BoxedValue + dir, (int)min, (int)max);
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

        internal static string Show(ConfigEntryBase e) => ShowValue(e, e.BoxedValue);
        internal static string ShowValueOf(ConfigEntryBase e, object o) => ShowValue(e, o);

        static string ShowValue(ConfigEntryBase e, object o)
        {
            string k = e.Definition.Key;
            if (o is bool b) return b ? "On" : "Off";
            if (o is float f)
            {
                if (f == 0f && k.EndsWith("ZoomFOV")) return "Game default";
                if (k == "MarkerLifetime") return f == 0f ? "Never" : f.ToString("0") + " s";
                if (k.EndsWith("FOV")) return f.ToString("0") + "°";
                if (k == "LandCameraHeight") return f.ToString("0.0") + " m";
                if (k.Contains("Distance") && !k.Contains("Show")) return f.ToString("0.0") + "×";
                if (k.EndsWith("Delay") || k.EndsWith("Lag") || k.EndsWith("Time") || k.EndsWith("Ramp")) return f.ToString("0.00") + " s";
                if (k.Contains("Speed") && f >= 20f) return f.ToString("0") + "°/s";
                return f >= 20f ? f.ToString("0") : f.ToString("0.00");
            }
            if (o != null && o.GetType().IsEnum) return Pretty(o.ToString());
            return o.ToString();
        }

        internal static string Pretty(string key)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                if (i > 0 && char.IsUpper(key[i]) && !char.IsUpper(key[i - 1])) sb.Append(' ');
                sb.Append(key[i]);
            }
            return sb.ToString();
        }

        // ---------------- drawing ----------------
        const float RowH = 50f, CardHead = 46f, CardPad = 10f, CardGap = 18f;

        public void Draw()
        {
            if (!IsOpen) return;
            Styles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;

            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.6f));
            var panel = new Rect(w / 2 - 560, 60, 1120, h - 120);
            Round(new Rect(panel.x - 1, panel.y - 1, panel.width + 2, panel.height + 2), new Color(1, 1, 1, 0.08f), 18);
            Round(panel, PanelBg, 18);

            // Header
            var gear = Icon("gear");
            GUI.DrawTexture(new Rect(panel.x + 28, panel.y + 24, 40, 40), gear, ScaleMode.ScaleToFit, true, 0, Accent, 0, 0);
            GUI.Label(new Rect(panel.x + 82, panel.y + 18, 600, 34), "MOD SETTINGS", title);
            string subText = "v" + Plugin.Version + (Profiles.Active != null ? "  ·  " + Profiles.Active : "  ·  changes apply instantly");
            FitLabel(new Rect(panel.x + 84, panel.y + 52, 470, 22), subText, subtitle, 16, 12);

            // Header buttons: Advanced options and Reset tab.
            var advR = new Rect(panel.xMax - 470, panel.y + 30, 230, 40);
            Round(advR, showAdvanced.Value ? new Color(On.r, On.g, On.b, 0.9f) : new Color(1, 1, 1, advR.Contains(Event.current.mousePosition) ? 0.14f : 0.07f), 12);
            Glyph(new Rect(advR.x + 8, advR.y + 7, 30, 26), "Y");
            valueStyle.alignment = TextAnchor.MiddleLeft; valueStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(advR.x + 46, advR.y, advR.width - 50, advR.height), showAdvanced.Value ? "Advanced: On" : "Advanced: Off", valueStyle);
            if (GUI.Button(advR, GUIContent.none, GUIStyle.none)) ToggleAdvanced();
            var rstR = new Rect(panel.xMax - 228, panel.y + 30, 200, 40);
            bool confirming = Time.unscaledTime < confirmResetUntil;
            float fill = resetHold > 0f ? Mathf.Clamp01(resetHold) : 0f;
            Round(rstR, confirming ? new Color(0.8f, 0.28f, 0.25f, 0.9f) : new Color(1, 1, 1, rstR.Contains(Event.current.mousePosition) ? 0.14f : 0.07f), 12);
            if (fill > 0.4f) Round(new Rect(rstR.x, rstR.y, rstR.width * fill, rstR.height), new Color(0.8f, 0.28f, 0.25f, 0.85f), 12);
            Glyph(new Rect(rstR.x + 8, rstR.y + 7, 30, 26), "X");
            GUI.Label(new Rect(rstR.x + 46, rstR.y, rstR.width - 50, rstR.height), confirming ? "Click to confirm" : "Reset tab", valueStyle);
            if (GUI.Button(rstR, GUIContent.none, GUIStyle.none))
            {
                if (confirming) { ResetTab(); confirmResetUntil = 0f; } else confirmResetUntil = Time.unscaledTime + 3f;
            }

            // Tabs
            float tabsY = panel.y + 92, tabW = (panel.width - 56 - 120) / Tabs.Length;
            Glyph(new Rect(panel.x + 24, tabsY + 10, 48, 30), "LB");
            Glyph(new Rect(panel.xMax - 72, tabsY + 10, 48, 30), "RB");
            for (int t = 0; t < Tabs.Length; t++)
            {
                var r = new Rect(panel.x + 84 + t * tabW, tabsY, tabW - 8, 50);
                bool active = t == tab;
                Round(r, active ? new Color(Accent.r, Accent.g, Accent.b, 0.95f) : new Color(1, 1, 1, r.Contains(Event.current.mousePosition) ? 0.09f : 0.05f), 12);
                var ic = Icon(Tabs[t].icon);
                var col = active ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
                var content = new GUIContent(Tabs[t].name);
                float textW = tabStyle.CalcSize(content).x;
                float startX = r.x + (r.width - (textW + 34)) / 2;
                GUI.DrawTexture(new Rect(startX, r.y + 13, 24, 24), ic, ScaleMode.ScaleToFit, true, 0, col, 0, 0);
                tabStyle.normal.textColor = col;
                GUI.Label(new Rect(startX + 32, r.y, textW + 4, r.height), content, tabStyle);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) LoadTab(t);
            }

            // Content
            var view = new Rect(panel.x + 24, tabsY + 68, panel.width - 48, panel.height - (tabsY + 68 - panel.y) - 112);
            if (Tabs[tab].name == "RETICLES")
            {
                // Live preview on the right.
                var pv = new Rect(view.xMax - 300, view.y, 300, Mathf.Min(320, view.height));
                view.width -= 318;
                Round(pv, CardBg, 14);
                Round(new Rect(pv.x, pv.y + 14, 4, 18), Accent, 2);
                GUI.Label(new Rect(pv.x + 20, pv.y + 8, 260, 30), "PREVIEW", labelBold);
                var scene = new Rect(pv.x + 14, pv.y + 46, pv.width - 28, pv.height - 60);
                Round(scene, new Color(0.42f, 0.55f, 0.66f), 10);
                var ground = new Rect(scene.x, scene.y + scene.height * 0.62f, scene.width, scene.height * 0.38f);
                Round(ground, new Color(0.33f, 0.38f, 0.26f), 10);
                Fill(new Rect(ground.x, ground.y, ground.width, 12), new Color(0.33f, 0.38f, 0.26f));
                Reticles.DrawPreview(scene);
            }
            if (Tabs[tab].name == "LAYOUT")
            {
                if (GUI.Button(new Rect(view.x, view.y, view.width / 2, 40), GUIContent.none, GUIStyle.none)) layoutCtx = (layoutCtx + Layouts.CtxNames.Length - 1) % Layouts.CtxNames.Length;
                if (GUI.Button(new Rect(view.center.x, view.y, view.width / 2, 40), GUIContent.none, GUIStyle.none)) layoutCtx = (layoutCtx + 1) % Layouts.CtxNames.Length;
                Layouts.DrawPage(view, layoutCtx);
                DrawFooter(panel, "Left / right: switch between on foot, vehicles and menus.  ·  Button art: Arks @ScissorMarks (arks.itch.io)");
                GUI.matrix = old;
                return;
            }
            float contentH = groups.Sum(g => CardHead + g.Entries.Count * RowH + CardPad + CardGap);
            float selY = RowY(index);
            if (selY - CardHead < scroll.y) scroll.y = Mathf.Max(0, selY - CardHead - 10);
            if (selY + RowH > scroll.y + view.height) scroll.y = selY + RowH - view.height + 20;
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - 20, contentH), false, false, GUIStyle.none, GUI.skin.verticalScrollbar);

            float y = 0, cw = view.width - 20;
            int flat = 0;
            foreach (var g in groups)
            {
                float ch = CardHead + g.Entries.Count * RowH + CardPad;
                Round(new Rect(0, y, cw, ch), CardBg, 14);
                Round(new Rect(0, y + 14, 4, 18), Accent, 2);
                GUI.DrawTexture(new Rect(18, y + 12, 22, 22), g.Icon, ScaleMode.ScaleToFit, true, 0, Accent, 0, 0);
                GUI.Label(new Rect(50, y + 8, 500, 30), g.Title.ToUpperInvariant(), labelBold);
                float ry = y + CardHead;
                for (int i = 0; i < g.Entries.Count; i++, flat++)
                {
                    DrawRow(g.Entries[i], new Rect(8, ry, cw - 16, RowH - 4), flat);
                    if (i < g.Entries.Count - 1) Fill(new Rect(24, ry + RowH - 2, cw - 48, 1), new Color(1, 1, 1, 0.05f));
                    ry += RowH;
                }
                y += ch + CardGap;
            }
            GUI.EndScrollView();

            string desc = entries.Count > 0 ? entries[index].Description.Description : "";
            if (entries.Count > 0 && !IsDefault(entries[index])) desc += "  (Default: " + ShowValue(entries[index], entries[index].DefaultValue) + ")";
            DrawFooter(panel, desc);
            GUI.matrix = old;
        }

        void DrawFooter(Rect panel, string desc)
        {
            var foot = new Rect(panel.x + 24, panel.yMax - 100, panel.width - 48, 80);
            Round(foot, new Color(1, 1, 1, 0.04f), 12);
            if (notify != null && Time.unscaledTime < notifyUntil) desc = notify;
            var descR = new Rect(foot.x + 18, foot.y + 6, foot.width - 36, 40);
            small.fontSize = 16;
            while (small.fontSize > 13 && small.CalcHeight(new GUIContent(desc), descR.width) > descR.height) small.fontSize--;
            GUI.Label(descR, desc, small);
            small.fontSize = 16;
            float gx = foot.x + 18, gy = foot.y + 48;
            gx = Hint(gx, gy, "✥", "Choose / change", new Color(0.35f, 0.38f, 0.44f));
            gx = Hint(gx, gy, "A", "Toggle", new Color(0.30f, 0.70f, 0.30f));
            gx = Hint(gx, gy, "X", "Reset (hold: tab)", new Color(0.25f, 0.45f, 0.85f));
            gx = Hint(gx, gy, "Y", "Advanced", new Color(0.85f, 0.65f, 0.15f));
            gx = Hint(gx, gy, "B", "Close", new Color(0.80f, 0.28f, 0.25f));
            Hint(gx, gy, "LB RB", "Tabs", new Color(0.35f, 0.38f, 0.44f));
        }

        void DrawRow(ConfigEntryBase e, Rect r, int i)
        {
            bool sel = i == index;
            bool hover = r.Contains(Event.current.mousePosition);
            if (sel) { Round(r, RowSel, 10); Round(new Rect(r.x, r.y + 8, 4, r.height - 16), Accent, 2); }
            else if (hover) Round(r, new Color(1, 1, 1, 0.04f), 10);
            GUI.Label(new Rect(r.x + 20, r.y, 520, r.height), Pretty(e.Definition.Key), sel ? labelBold : label);
            if (!IsDefault(e))
            {
                // Changed from default: small reset button left of the control.
                var rb = new Rect(r.xMax - 424, r.y + 10, 34, r.height - 20);
                bool h2 = rb.Contains(Event.current.mousePosition);
                Round(rb, new Color(Accent.r, Accent.g, Accent.b, h2 ? 0.5f : 0.22f), 8);
                valueStyle.alignment = TextAnchor.MiddleCenter; valueStyle.normal.textColor = Color.white;
                GUI.Label(rb, "↺", valueStyle);
                if (GUI.Button(rb, GUIContent.none, GUIStyle.none)) { index = i; e.BoxedValue = e.DefaultValue; }
            }

            var t = e.SettingType;
            var ctl = new Rect(r.xMax - 380, r.y, 370, r.height);
            if (t == typeof(bool))
            {
                bool on = (bool)e.BoxedValue;
                var track = new Rect(ctl.xMax - 64, ctl.y + (ctl.height - 28) / 2, 56, 28);
                Round(track, on ? On : Track, 14);
                float kx = on ? track.xMax - 26 : track.x + 2;
                Round(new Rect(kx, track.y + 2, 24, 24), Color.white, 12);
                valueStyle.alignment = TextAnchor.MiddleRight;
                valueStyle.normal.textColor = on ? Color.white : Muted;
                GUI.Label(new Rect(track.x - 90, ctl.y, 80, ctl.height), on ? "On" : "Off", valueStyle);
                if (GUI.Button(track, GUIContent.none, GUIStyle.none)) { index = i; Adjust(e, 1); }
            }
            else if ((t == typeof(float) || t == typeof(int)) && Range(e, out float min, out float max))
            {
                float val = Convert.ToSingle(e.BoxedValue);
                float frac = Mathf.InverseLerp(min, max, val);
                Arrow(new Rect(ctl.x + 10, ctl.y + 9, 30, ctl.height - 18), "‹", () => { index = i; Adjust(e, -1); });
                var bar = new Rect(ctl.x + 50, ctl.y + ctl.height / 2 - 4, 170, 8);
                Round(bar, Track, 4);
                if (frac > 0.001f) Round(new Rect(bar.x, bar.y, Mathf.Max(8, bar.width * frac), bar.height), sel ? Accent : new Color(0.75f, 0.77f, 0.8f), 4);
                Round(new Rect(bar.x + bar.width * frac - 7, bar.y - 5, 14, 18), Color.white, 6);
                valueStyle.alignment = TextAnchor.MiddleCenter;
                valueStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(bar.xMax + 6, ctl.y, 104, ctl.height), Show(e), valueStyle);
                Arrow(new Rect(ctl.xMax - 36, ctl.y + 9, 30, ctl.height - 18), "›", () => { index = i; Adjust(e, 1); });
            }
            else if (t.IsEnum)
            {
                var values = Enum.GetValues(t);
                if (values.Length <= 3)
                {
                    // Segmented control showing every option.
                    float segW = 120f, total = segW * values.Length;
                    var box = new Rect(ctl.xMax - total - 6, ctl.y + 8, total, ctl.height - 16);
                    Round(box, Track, 10);
                    for (int v = 0; v < values.Length; v++)
                    {
                        var seg = new Rect(box.x + v * segW + 3, box.y + 3, segW - 6, box.height - 6);
                        bool cur = Equals(values.GetValue(v), e.BoxedValue);
                        if (cur) Round(seg, sel ? Accent : new Color(0.85f, 0.86f, 0.88f), 8);
                        valueStyle.alignment = TextAnchor.MiddleCenter;
                        valueStyle.normal.textColor = cur ? new Color(0.08f, 0.08f, 0.1f) : Muted;
                        GUI.Label(seg, Pretty(values.GetValue(v).ToString()), valueStyle);
                        int vv = v;
                        if (GUI.Button(seg, GUIContent.none, GUIStyle.none)) { index = i; e.BoxedValue = values.GetValue(vv); }
                    }
                }
                else
                {
                    Arrow(new Rect(ctl.x + 10, ctl.y + 9, 30, ctl.height - 18), "‹", () => { index = i; Adjust(e, -1); });
                    valueStyle.alignment = TextAnchor.MiddleCenter;
                    valueStyle.normal.textColor = Color.white;
                    GUI.Label(new Rect(ctl.x + 46, ctl.y, ctl.width - 92, ctl.height), Show(e), valueStyle);
                    Arrow(new Rect(ctl.xMax - 36, ctl.y + 9, 30, ctl.height - 18), "›", () => { index = i; Adjust(e, 1); });
                }
            }
            else
            {
                valueStyle.alignment = TextAnchor.MiddleRight;
                valueStyle.normal.textColor = Color.white;
                GUI.Label(ctl, Show(e), valueStyle);
            }
            if (hover && Event.current.type == EventType.MouseDown && Event.current.button == 0) index = i;
        }

        // Draws text on one line, shrinking the font (down to minSize) until it fits the rect.
        internal static void FitLabel(Rect r, string text, GUIStyle style, int size, int minSize)
        {
            var c = new GUIContent(text);
            style.fontSize = size;
            while (style.fontSize > minSize && style.CalcSize(c).x > r.width) style.fontSize--;
            GUI.Label(r, c, style);
            style.fontSize = size;
        }

        static void Arrow(Rect r, string s, Action onClick)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Round(r, new Color(1, 1, 1, hover ? 0.14f : 0.06f), 8);
            valueStyle.alignment = TextAnchor.MiddleCenter;
            valueStyle.normal.textColor = Color.white;
            GUI.Label(r, s, valueStyle);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) onClick();
        }

        static void Glyph(Rect r, string s)
        {
            float gw = Glyphs.Width(s, r.height);
            if (Glyphs.Draw(new Rect(r.center.x - gw / 2, r.y, gw, r.height), s)) return;
            Round(r, new Color(1, 1, 1, 0.12f), r.height / 2);
            glyph.normal.textColor = Color.white;
            GUI.Label(r, s, glyph);
        }

        static float Hint(float x, float y, string g, string text, Color c)
        {
            // Real button art where we have it.
            string[] keys = g == "✥" ? new[] { "DAll" } : g.Split(' ');
            if (Glyphs.Get(keys[0]) != null)
            {
                float gx = x;
                foreach (var k in keys)
                {
                    float w = Mathf.Min(48f, Glyphs.Width(k, 28));
                    Glyphs.Draw(new Rect(gx, y - 2, w, 28), k);
                    gx += w + 4;
                }
                float tw0 = small.CalcSize(new GUIContent(text)).x;
                GUI.Label(new Rect(gx + 4, y, tw0 + 4, 24), text, small);
                return gx + 4 + tw0 + 26;
            }
            float gw = Mathf.Max(28, glyph.CalcSize(new GUIContent(g)).x + 16);
            var r = new Rect(x, y, gw, 24);
            Round(r, c, 12);
            glyph.normal.textColor = Color.white;
            GUI.Label(r, g, glyph);
            float tw = small.CalcSize(new GUIContent(text)).x;
            GUI.Label(new Rect(r.xMax + 8, y, tw + 4, 24), text, small);
            return r.xMax + 8 + tw + 28;
        }

        float RowY(int idx)
        {
            float y = 0; int flat = 0;
            foreach (var g in groups)
            {
                if (idx < flat + g.Entries.Count) return y + CardHead + (idx - flat) * RowH;
                flat += g.Entries.Count;
                y += CardHead + g.Entries.Count * RowH + CardPad + CardGap;
            }
            return y;
        }

        static void Fill(Rect r, Color c) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, 0);
        static void Round(Rect r, Color c, float radius) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        // A rounded bar of button prompts centred at the bottom of the screen (used by the game menus).
        internal static void HintBar(List<KeyValuePair<string, string>> items)
        {
            Styles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            float total = 0f;
            foreach (var it in items)
            {
                foreach (var k in it.Key.Split(' ')) total += Mathf.Min(48f, Glyphs.Width(k, 28)) + 4;
                total += 4 + small.CalcSize(new GUIContent(it.Value)).x + 26;
            }
            total += 30 - 26;
            var bar = new Rect((w - total) / 2f, h - 62, total, 44);
            Round(bar, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.88f), 22);
            float x = bar.x + 15;
            foreach (var it in items) x = Hint(x, bar.y + 10, it.Key, it.Value, Accent);
            GUI.matrix = old;
        }

        static void Styles()
        {
            if (white != null) return;
            white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            label = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleLeft };
            label.normal.textColor = new Color(0.9f, 0.91f, 0.93f);
            labelBold = new GUIStyle(label) { fontStyle = FontStyle.Bold };
            labelBold.normal.textColor = Color.white;
            valueStyle = new GUIStyle(label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = 19 };
            title = new GUIStyle(label) { fontSize = 32, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            subtitle = new GUIStyle(label) { fontSize = 16, wordWrap = false, clipping = TextClipping.Clip };
            subtitle.normal.textColor = Muted;
            small = new GUIStyle(label) { fontSize = 16, wordWrap = true, alignment = TextAnchor.UpperLeft };
            small.normal.textColor = new Color(0.78f, 0.8f, 0.84f);
            tabStyle = new GUIStyle(label) { fontSize = 18, fontStyle = FontStyle.Bold };
            glyph = new GUIStyle(label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        // ---------------- icons (16x16 pixel art, '#' = filled) ----------------
        static readonly Dictionary<string, string[]> IconArt = new Dictionary<string, string[]>
        {
            ["pad"] = new[] {
                "................", "................", "................", "...##########...",
                "..############..", ".###.########.#.", ".##...######.#.#", ".###.#######.#..",
                ".##############.", ".######..######.", ".#####....#####.", ".####......####.",
                "..##........##..", "................", "................", "................" },
            ["crosshair"] = new[] {
                ".......##.......", ".......##.......", ".....######.....", "....##.##.##....",
                "...##..##..##...", "..##........##..", "####...##...####", "####..####..####",
                "..##...##...##..", "..##........##..", "...##..##..##...", "....##.##.##....",
                ".....######.....", ".......##.......", ".......##.......", "................" },
            ["tank"] = new[] {
                "................", "................", "................", "................",
                "......####......", ".....###########", ".....######.....", "..############..",
                ".##############.", "################", ".##############.", ".#.##.##.##.##.#",
                "..############..", "................", "................", "................" },
            ["plane"] = new[] {
                ".......##.......", "......####......", "......####......", "......####......",
                ".....######.....", "...##########...", ".##############.", "################",
                "......####......", "......####......", "......####......", ".....######.....",
                "....########....", "......#..#......", "................", "................" },
            ["heli"] = new[] {
                "................", "################", ".......##.......", ".......##.......",
                ".....######.....", "...##########...", "..###..#######..", "..###..#########",
                "..############.#", "...##########...", ".....#....#.....", "...##########...",
                "................", "................", "................", "................" },
            ["rumble"] = new[] {
                "................", "................", ".#....####....#.", "#.#..######..#.#",
                ".#..########..#.", "#.#.##.##.##.#.#", ".#..########..#.", "#.#.##....##.#.#",
                ".#..########..#.", "#.#..######..#.#", ".#....####....#.", "................",
                "................", "................", "................", "................" },
            ["marker"] = new[] {
                "......####......", "....########....", "...###....###...", "..###......###..",
                "..##...##...##..", "..##..####..##..", "..##...##...##..", "..###......###..",
                "...###....###...", "....###..###....", ".....######.....", "......####......",
                ".......##.......", "................", "................", "................" },
            ["camera"] = new[] {
                "................", "................", ".....####.......", "..############..",
                ".##############.", ".####....######.", ".###......#####.", ".###......#####.",
                ".###......#####.", ".####....######.", ".##############.", "..############..",
                "................", "................", "................", "................" },
            ["stick"] = new[] {
                "................", ".....######.....", "....########....", "....########....",
                ".....######.....", ".......##.......", ".......##.......", ".......##.......",
                "....########....", "..############..", ".##############.", ".##############.",
                "..############..", "................", "................", "................" },
            ["wheel"] = new[] {
                ".....######.....", "...##..##..##...", "..#....##....#..", ".#.#...##...#.#.",
                ".#..#..##..#..#.", "#....#.##.#....#", "#.....####.....#", "########.#######",
                "#.....####.....#", "#....#.##.#....#", ".#..#..##..#..#.", ".#.#...##...#.#.",
                "..#....##....#..", "...##..##..##...", ".....######.....", "................" },
            ["run"] = new[] {
                ".........##.....", "........####....", "........####....", ".....#####......",
                "....##.####.....", "...##..####.##..", "......#####.....", "......##.##.....",
                ".....##...##....", "....##.....##...", "...##.......#...", "..##.............",
                "................", "................", "................", "................" },
            ["reticle"] = new[] {
                ".......##.......", ".....######.....", "...##..##..##...", "..#....##....#..",
                "..#..........#..", ".#............#.", ".#.....##.....#.", "####..####..####",
                ".#.....##.....#.", ".#............#.", "..#..........#..", "..#....##....#..",
                "...##..##..##...", ".....######.....", ".......##.......", "................" },
            ["gear"] = new[] {
                ".......##.......", "...#..####..#...", "..###.####.###..", "...##########...",
                "....###..###....", "..###......###..", "####........####", "####........####",
                "..###......###..", "....###..###....", "...##########...", "..###.####.###..",
                "...#..####..#...", ".......##.......", "................", "................" },
        };

        static Texture2D Icon(string name)
        {
            if (icons.TryGetValue(name, out var t) && t != null) return t;
            if (!IconArt.TryGetValue(name, out var art)) art = IconArt["pad"];
            const int s = 4, n = 16; // upscale with a soft edge
            t = new Texture2D(n * s, n * s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n * s; y++)
                for (int x = 0; x < n * s; x++)
                {
                    int ax = x / s, ay = n - 1 - y / s;
                    string row = ay < art.Length ? art[ay] : "";
                    bool on = ax < row.Length && row[ax] == '#';
                    t.SetPixel(x, y, on ? Color.white : new Color(1, 1, 1, 0));
                }
            t.Apply();
            icons[name] = t;
            return t;
        }
    }
}
