// What every button does in each situation, from the current settings. Used by the
// in-game button hints overlay and by the LAYOUT page of the Mod Settings panel.
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    public enum HintsMode { Off, OnEnter, Always }

    internal static class Layouts
    {
        public enum Ctx { OnFoot, Ground, Plane, Helicopter, Menus }
        public static readonly string[] CtxNames = { "On foot", "Ground vehicles & boats", "Planes", "Helicopters", "Menus" };

        static ConfigEntry<HintsMode> hints;
        public static void Bind(ConfigFile c)
        {
            hints = c.Bind("Controls", "ButtonHints", HintsMode.OnEnter, "Show what the buttons do in vehicles. On Enter: for a few seconds after getting in or switching seats. Always: whenever you're in a vehicle.");
        }

        // Left and right columns, in the order they appear on the controller (top to bottom).
        public static readonly string[] LeftKeys = { "LT", "LB", "View", "LS", "L3", "DUp", "DLR", "DDown" };
        public static readonly string[] RightKeys = { "RT", "RB", "Start", "Y", "X", "B", "A", "RS", "R3" };

        public static Dictionary<string, string> For(Ctx ctx)
        {
            var p = Plugin.Instance;
            bool modernLand = p.LandModern, modernAir = p.AircraftModern;
            var d = new Dictionary<string, string>();
            switch (ctx)
            {
                case Ctx.OnFoot:
                    d["LS"] = "Move"; d["L3"] = "Sprint"; d["RS"] = "Look"; d["R3"] = "Kick";
                    d["LT"] = "Aim"; d["RT"] = "Fire";
                    d["A"] = "Jump"; d["B"] = "Crouch (hold: prone)";
                    d["X"] = "Reload (hold: use / get in)"; d["Y"] = "Next weapon (hold: wheel)";
                    d["LB"] = "Squad order (hold: wheel)"; d["RB"] = "Throw grenade";
                    d["DUp"] = "Fire mode (hold: loadout)"; d["DLR"] = "Lean left / right"; d["DDown"] = "Prone";
                    d["View"] = "Map"; d["Start"] = "Pause";
                    break;
                case Ctx.Ground:
                    d["LS"] = "Drive"; d["RS"] = modernLand ? "Camera (turret follows)" : "Aim / look";
                    d["R3"] = "1st / 3rd person";
                    d["LT"] = "Zoom"; d["RT"] = "Fire";
                    d["B"] = "Countermeasures"; d["X"] = "Reload (hold: get out)"; d["Y"] = "Next weapon";
                    d["LB"] = "Squad order (hold: wheel)"; d["RB"] = "Free look";
                    d["DUp"] = "Seat 1 (hold: seat wheel)"; d["DLR"] = "Seat 4 / seat 2"; d["DDown"] = "Seat 3";
                    d["View"] = "Map"; d["Start"] = "Pause";
                    break;
                case Ctx.Plane:
                    if (modernAir)
                    {
                        d["LS"] = "Throttle / manual roll"; d["RS"] = "Aim (plane follows)";
                        d["LT"] = "Zoom + fine aim"; d["RB"] = "Look around";
                    }
                    else
                    {
                        d["LS"] = "Throttle / rudder"; d["RS"] = "Pitch / roll";
                        d["LT"] = "Zoom"; d["RB"] = "Free look";
                    }
                    d["R3"] = "1st / 3rd person"; d["RT"] = "Fire";
                    d["B"] = "Flares"; d["X"] = "Reload (hold: get out)"; d["Y"] = "Next weapon";
                    d["LB"] = "Marker (2x: clear, hold: squad)";
                    d["DUp"] = "Seat 1 (hold: seat wheel)"; d["DLR"] = "Seat 4 / seat 2"; d["DDown"] = "Seat 3";
                    d["View"] = "Map"; d["Start"] = "Pause";
                    break;
                case Ctx.Helicopter:
                    if (modernAir)
                    {
                        d["LS"] = "Fly to aim / back / strafe"; d["RS"] = "Aim (helicopter turns)";
                        d["LT"] = "Point guns at aim"; d["RB"] = "Look around";
                    }
                    else
                    {
                        d["LS"] = "Climb / turn"; d["RS"] = "Pitch / roll";
                        d["LT"] = "Zoom"; d["RB"] = "Free look";
                    }
                    d["R3"] = "1st / 3rd person"; d["RT"] = "Fire";
                    d["B"] = "Flares"; d["X"] = "Reload (hold: get out)"; d["Y"] = "Next weapon";
                    d["LB"] = "Marker (2x: clear, hold: squad)";
                    d["DUp"] = "Seat 1 (hold: seat wheel)"; d["DLR"] = "Seat 4 / seat 2"; d["DDown"] = "Seat 3";
                    d["View"] = "Map"; d["Start"] = "Pause";
                    break;
                case Ctx.Menus:
                    d["LS"] = "Move highlight"; d["DUp"] = "Move highlight"; d["DLR"] = "Move / change value"; d["DDown"] = "Move highlight";
                    d["RS"] = "Scroll"; d["A"] = "Select / edit value"; d["B"] = "Back";
                    d["LB"] = "Previous tab"; d["RB"] = "Next tab";
                    d["Start"] = "Play / deploy"; d["View"] = "Mod settings (pause menu)";
                    d["X"] = "Reset setting (mod settings)"; d["Y"] = "Advanced (mod settings)";
                    break;
            }
            return d;
        }

        public static string Glyph(string key)
        {
            switch (key)
            {
                case "DUp": return "D↑";
                case "DDown": return "D↓";
                case "DLR": return "D←→";
                case "View": return "VIEW";
                case "Start": return "MENU";
            }
            return key;
        }

        public static Color GlyphColor(string key)
        {
            switch (key)
            {
                case "A": return new Color(0.30f, 0.70f, 0.30f);
                case "B": return new Color(0.80f, 0.28f, 0.25f);
                case "X": return new Color(0.25f, 0.45f, 0.85f);
                case "Y": return new Color(0.85f, 0.65f, 0.15f);
            }
            return new Color(0.35f, 0.38f, 0.44f);
        }

        // ---------- in-game hints ----------
        static Ctx? lastCtx;
        static Seat lastSeat;
        static float shownAt = -100f;

        public static Ctx? Current()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return null;
            if (!a.IsSeated() || a.seat.vehicle == null) return Ctx.OnFoot;
            if (a.seat.vehicle is Airplane) return Ctx.Plane;
            if (a.seat.vehicle is Helicopter) return Ctx.Helicopter;
            return Ctx.Ground;
        }

        static GUIStyle text, chip;

        public static void DrawHints()
        {
            if (hints == null || hints.Value == HintsMode.Off) return;
            var ctx = Current();
            var a = LocalPlayer.actor;
            Seat seat = a != null && a.IsSeated() ? a.seat : null;
            if (ctx != lastCtx || seat != lastSeat) { lastCtx = ctx; lastSeat = seat; shownAt = Time.unscaledTime; }
            if (ctx == null || ctx == Ctx.OnFoot) return;
            float alpha = 1f;
            if (hints.Value == HintsMode.OnEnter)
            {
                float age = Time.unscaledTime - shownAt;
                if (age > 8f) return;
                alpha = Mathf.Clamp01((8f - age) / 0.6f) * Mathf.Clamp01(age / 0.3f);
            }
            bool pilot = seat != null && seat.vehicle.Driver() == a;
            var d = For(ctx.Value);
            // Passengers on aircraft: show the gunner/seat basics only.
            string[] order = { "LS", "RS", "RT", "LT", "RB", "X", "Y", "B", "LB", "R3", "DUp" };
            float s = Screen.height / 1080f;
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
                chip = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            text.fontSize = Mathf.RoundToInt(17 * s); chip.fontSize = Mathf.RoundToInt(13 * s);
            float x = 24 * s, y = Screen.height * 0.30f, rowH = 30 * s;
            var rows = new List<KeyValuePair<string, string>>();
            foreach (var k in order)
            {
                if (!d.TryGetValue(k, out var v)) continue;
                if (!pilot && (ctx == Ctx.Plane || ctx == Ctx.Helicopter) && (k == "LS")) continue;
                if (!pilot && (ctx == Ctx.Plane || ctx == Ctx.Helicopter) && k == "RS") v = Plugin.Instance.AircraftModern ? "Camera (gun follows)" : "Aim";
                rows.Add(new KeyValuePair<string, string>(k, v));
            }
            var bg = new Rect(x - 10 * s, y - 10 * s, 330 * s, rows.Count * rowH + 20 * s);
            GUI.DrawTexture(bg, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.05f, 0.06f, 0.08f, 0.55f * alpha), 0, 12 * s);
            foreach (var r in rows)
            {
                var c = GlyphColor(r.Key); c.a = alpha;
                var cr = new Rect(x, y + 3 * s, 54 * s, rowH - 6 * s);
                GUI.DrawTexture(cr, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, cr.height / 2);
                chip.normal.textColor = new Color(1, 1, 1, alpha);
                GUI.Label(cr, Glyph(r.Key), chip);
                text.normal.textColor = new Color(0, 0, 0, 0.6f * alpha);
                GUI.Label(new Rect(x + 65 * s + 1, y + 1, 270 * s, rowH), r.Value, text);
                text.normal.textColor = new Color(1, 1, 1, alpha);
                GUI.Label(new Rect(x + 65 * s, y, 270 * s, rowH), r.Value, text);
                y += rowH;
            }
        }

        // ---------- LAYOUT page (inside the settings panel's scaled GUI) ----------
        static Texture2D white;
        static GUIStyle lbl, glyphS, head;

        static void Fill(Rect r, Color c) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, 0);
        static void Round(Rect r, Color c, float rad) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, rad);
        static void Circle(Vector2 c, float r, Color col) => Round(new Rect(c.x - r, c.y - r, 2 * r, 2 * r), col, r);

        public static void DrawPage(Rect area, int ctxIndex)
        {
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            if (lbl == null)
            {
                lbl = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                glyphS = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                head = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            var ctx = (Ctx)ctxIndex;
            var d = For(ctx);

            // Context selector.
            head.normal.textColor = Color.white;
            GUI.Label(new Rect(area.x, area.y, area.width, 40), "‹   " + CtxNames[ctxIndex].ToUpperInvariant() + "   ›", head);

            // Controller body.
            float cx = area.center.x, cy = area.y + 70 + (area.height - 70) * 0.45f;
            var body = new Color(0.20f, 0.22f, 0.26f);
            var edge = new Color(0.32f, 0.35f, 0.40f);
            Round(new Rect(cx - 232, cy - 102, 464, 204), edge, 70);
            Round(new Rect(cx - 230, cy - 100, 460, 200), body, 68);
            Round(new Rect(cx - 232, cy - 22, 150, 190), edge, 72);
            Round(new Rect(cx - 230, cy - 20, 146, 186), body, 70);
            Round(new Rect(cx + 82, cy - 22, 150, 190), edge, 72);
            Round(new Rect(cx + 84, cy - 20, 146, 186), body, 70);
            Fill(new Rect(cx - 160, cy - 60, 320, 120), body);
            // Bumpers and triggers.
            var pad = new Color(0.30f, 0.33f, 0.38f);
            Round(new Rect(cx - 210, cy - 122, 120, 22), pad, 10);
            Round(new Rect(cx + 90, cy - 122, 120, 22), pad, 10);
            Round(new Rect(cx - 190, cy - 160, 70, 34), pad, 12);
            Round(new Rect(cx + 120, cy - 160, 70, 34), pad, 12);
            // Sticks, d-pad, face buttons, view/menu.
            Vector2 ls = new Vector2(cx - 140, cy - 30), rs = new Vector2(cx + 70, cy + 40);
            Vector2 dp = new Vector2(cx - 70, cy + 40), face = new Vector2(cx + 140, cy - 30);
            Circle(ls, 34, edge); Circle(ls, 26, new Color(0.12f, 0.13f, 0.15f));
            Circle(rs, 34, edge); Circle(rs, 26, new Color(0.12f, 0.13f, 0.15f));
            Fill(new Rect(dp.x - 11, dp.y - 33, 22, 66), new Color(0.12f, 0.13f, 0.15f));
            Fill(new Rect(dp.x - 33, dp.y - 11, 66, 22), new Color(0.12f, 0.13f, 0.15f));
            string[] fk = { "Y", "X", "B", "A" };
            Vector2[] fo = { new Vector2(0, -30), new Vector2(-30, 0), new Vector2(30, 0), new Vector2(0, 30) };
            glyphS.normal.textColor = Color.white;
            for (int i = 0; i < 4; i++)
            {
                var c = face + fo[i];
                Circle(c, 15, GlyphColor(fk[i]));
                GUI.Label(new Rect(c.x - 15, c.y - 15, 30, 30), fk[i], glyphS);
            }
            Round(new Rect(cx - 52, cy - 46, 30, 16), edge, 8);
            Round(new Rect(cx + 22, cy - 46, 30, 16), edge, 8);

            var anchors = new Dictionary<string, Vector2>
            {
                ["LT"] = new Vector2(cx - 155, cy - 143), ["LB"] = new Vector2(cx - 150, cy - 111),
                ["View"] = new Vector2(cx - 37, cy - 38), ["LS"] = ls + new Vector2(-34, 0), ["L3"] = ls + new Vector2(0, 26),
                ["DUp"] = dp + new Vector2(0, -33), ["DLR"] = dp + new Vector2(-33, 0), ["DDown"] = dp + new Vector2(0, 33),
                ["RT"] = new Vector2(cx + 155, cy - 143), ["RB"] = new Vector2(cx + 150, cy - 111),
                ["Start"] = new Vector2(cx + 37, cy - 38), ["Y"] = face + fo[0], ["X"] = face + fo[1], ["B"] = face + fo[2],
                ["A"] = face + fo[3], ["RS"] = rs + new Vector2(34, 0), ["R3"] = rs + new Vector2(0, 26),
            };

            // Labels in two columns, joined to their buttons with elbow lines.
            DrawColumn(LeftKeys, d, anchors, area, true, cx - 250, area.y + 60, area.yMax - 10);
            DrawColumn(RightKeys, d, anchors, area, false, cx + 250, area.y + 60, area.yMax - 10);
        }

        static void DrawColumn(string[] keys, Dictionary<string, string> d, Dictionary<string, Vector2> anchors, Rect area, bool left, float edgeX, float top, float bottom)
        {
            var shown = new List<string>();
            foreach (var k in keys) if (d.ContainsKey(k)) shown.Add(k);
            if (shown.Count == 0) return;
            shown.Sort((p, q) => anchors[p].y.CompareTo(anchors[q].y)); // no crossing lines
            float step = Mathf.Min(48f, (bottom - top) / shown.Count);
            float y = top + ((bottom - top) - step * shown.Count) / 2f;
            var line = new Color(1f, 1f, 1f, 0.25f);
            float colW = left ? edgeX - area.x - 30 : area.xMax - edgeX - 30;
            for (int i = 0; i < shown.Count; i++, y += step)
            {
                string k = shown[i];
                float rowY = y + step / 2f;
                // Chip + text.
                float chipW = 52;
                Rect chipR, textR;
                if (left)
                {
                    chipR = new Rect(edgeX - 20 - chipW, rowY - 13, chipW, 26);
                    textR = new Rect(area.x, rowY - 16, chipR.x - area.x - 10, 32);
                    lbl.alignment = TextAnchor.MiddleRight;
                }
                else
                {
                    chipR = new Rect(edgeX + 20, rowY - 13, chipW, 26);
                    textR = new Rect(chipR.xMax + 10, rowY - 16, area.xMax - chipR.xMax - 10, 32);
                    lbl.alignment = TextAnchor.MiddleLeft;
                }
                Round(chipR, GlyphColor(k), 13);
                GUI.Label(chipR, Glyph(k), glyphS);
                lbl.normal.textColor = new Color(0.92f, 0.93f, 0.95f);
                GUI.Label(textR, d[k], lbl);
                // Elbow line: chip -> column edge -> button.
                var a = anchors[k];
                float sx = left ? chipR.xMax + 4 : chipR.x - 4;
                float off = 6f + 4f * (rowY < a.y ? shown.Count - i : i); // stagger the vertical runs
                float mx = left ? Mathf.Min(a.x - 8, edgeX - 2 + off * 0.5f) : Mathf.Max(a.x + 8, edgeX + 2 - off * 0.5f);
                HLine(sx, mx, rowY, line);
                VLine(mx, rowY, a.y, line);
                HLine(mx, a.x, a.y, line);
                Round(new Rect(a.x - 3, a.y - 3, 6, 6), new Color(1, 1, 1, 0.7f), 3);
            }
        }

        static void HLine(float x1, float x2, float y, Color c) => Fill(new Rect(Mathf.Min(x1, x2), y - 1, Mathf.Abs(x2 - x1) + 1, 2), c);
        static void VLine(float x, float y1, float y2, Color c) => Fill(new Rect(x - 1, Mathf.Min(y1, y2), 2, Mathf.Abs(y2 - y1) + 1), c);
    }
}
