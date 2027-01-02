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
            bool modernLand = p.LandModern;
            var d = new Dictionary<string, string>();
            switch (ctx)
            {
                case Ctx.OnFoot:
                    d["LS"] = "Move"; d["L3"] = "Sprint"; d["RS"] = "Look"; d["R3"] = "Knife / kick";
                    d["LT"] = "Aim"; d["RT"] = "Fire";
                    d["A"] = "Jump"; d["B"] = "Crouch (hold: prone)";
                    d["X"] = "Reload (hold: use / get in)"; d["Y"] = "Next weapon (hold: wheel)";
                    d["LB"] = "Squad order (hold: wheel)"; d["RB"] = "Throw grenade";
                    d["DUp"] = ViewRouting.DUpOnFootLabel(p.LegacyHoldMap); d["DLR"] = "Left: gun light, right: PDA";
                    d["DDown"] = ExtraSlots.BinocularsOn ? "Binoculars (hold: prone)" : "Prone";
                    if (ExtraSlots.BinocularsUp) d["RT"] = "Tag target";
                    d["View"] = ViewRouting.LayoutLabel(Tactical.Enabled, p.LegacyHoldMap); d["Start"] = "Pause";
                    break;
                case Ctx.Ground:
                    d["LS"] = "Drive"; d["RS"] = modernLand ? "Camera (turret follows)" : "Aim / look";
                    d["R3"] = "1st / 3rd person";
                    d["LT"] = "Zoom"; d["RT"] = "Fire";
                    d["B"] = "Countermeasures"; d["X"] = "Reload (hold: get out)"; d["Y"] = "Next weapon";
                    d["LB"] = "Squad order (hold: wheel)"; d["RB"] = "Free look";
                    d["DUp"] = "Seat 1 (hold: seat wheel)"; d["DLR"] = "Previous / next seat";
                    d["View"] = ViewRouting.LayoutLabel(Tactical.Enabled, p.LegacyHoldMap); d["Start"] = "Pause";
                    if (Riding.Yours != null) { d["LS"] = "Steer"; d["RS"] = "Lean / shift weight"; d["RT"] = "Gas"; d["LT"] = "Brake / reverse"; d["A"] = "Rear brake (slide)"; d["RB"] = "Look around"; d["X"] = "Hold: get off"; d.Remove("B"); d.Remove("Y"); }
                    break;
                case Ctx.Plane:
                    if (p.PlaneModern)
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
                    d["LB"] = "Marker (hold: squad wheel)";
                    d["DUp"] = "Seat 1 (hold: seat wheel)"; d["DLR"] = "Previous / next seat";
                    d["View"] = ViewRouting.LayoutLabel(Tactical.Enabled, p.LegacyHoldMap); d["Start"] = "Pause";
                    break;
                case Ctx.Helicopter:
                    if (p.HeliModern)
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
                    d["LB"] = "Marker (hold: squad wheel)";
                    d["DUp"] = "Seat 1 (hold: seat wheel)"; d["DLR"] = "Previous / next seat";
                    d["View"] = ViewRouting.LayoutLabel(Tactical.Enabled, p.LegacyHoldMap); d["Start"] = "Pause";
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

        // Fallback chip behind a button name when its art is missing: colorless, like the glyphs.
        public static Color GlyphColor(string key) => Theme.Thumbnail;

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
            SeatHints(d, SeatCaps.Current);
            // Passengers on aircraft: show the gunner/seat basics only.
            string[] order = { "LS", "RS", "RT", "LT", "RB", "X", "Y", "B", "LB", "R3", "DUp" };
            float s = Screen.height / 1080f;
            if (text == null)
            {
                text = new GUIStyle(ImguiKit.Label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
                chip = new GUIStyle(ImguiKit.Label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            text.fontSize = Mathf.RoundToInt(17 * s); chip.fontSize = Mathf.RoundToInt(13 * s);
            float x = 24 * s, y = Screen.height * 0.30f, rowH = 34 * s;
            var rows = new List<KeyValuePair<string, string>>();
            foreach (var k in order)
            {
                if (!d.TryGetValue(k, out var v)) continue;
                if (!pilot && (ctx == Ctx.Plane || ctx == Ctx.Helicopter) && (k == "LS")) continue;
                if (!pilot && (ctx == Ctx.Plane || ctx == Ctx.Helicopter) && k == "RS") v = Plugin.Instance.AircraftModern ? "Camera (gun follows)" : "Aim";
                rows.Add(new KeyValuePair<string, string>(k, v));
            }
            var bg = new Rect(x - 10 * s, y - 10 * s, 330 * s, rows.Count * rowH + 20 * s);
            GUI.DrawTexture(bg, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Theme.Alpha(Theme.HudBacking, Theme.HudBacking.a * alpha), 0, 12 * s);
            foreach (var r in rows)
            {
                var cr = new Rect(x, y + 2 * s, 54 * s, rowH - 4 * s);
                if (!Glyphs.Draw(cr, r.Key, alpha))
                {
                    var c = GlyphColor(r.Key); c.a = alpha;
                    GUI.DrawTexture(cr, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, cr.height / 2);
                    chip.normal.textColor = Theme.Alpha(Theme.TextPrimary, alpha);
                    GUI.Label(cr, Glyph(r.Key), chip);
                }
                text.normal.textColor = Theme.Shadow(0.6f * alpha);
                GUI.Label(new Rect(x + 65 * s + 1, y + 1, 270 * s, rowH), r.Value, text);
                text.normal.textColor = Theme.Alpha(Theme.TextPrimary, alpha);
                GUI.Label(new Rect(x + 65 * s, y, 270 * s, rowH), r.Value, text);
                y += rowH;
            }
        }

        // Trims the context table to what this seat can do (v0.67.0): no fire / reload / weapon hints without a
        // real weapon (a horn shows as "Horn"), no countermeasure hint without countermeasures.
        static void SeatHints(Dictionary<string, string> d, SeatCapsResult c)
        {
            if (!c.Seated) return;
            if (!c.HasWeapon)
            {
                if (c.HornOnly) d["RT"] = "Horn"; else d.Remove("RT");
                d["X"] = "Hold: get out";
            }
            if (!c.CanSelectWeapon && !c.PersonalWeapon) d.Remove("Y");
            if (!c.Countermeasures) d.Remove("B");
        }

        // ---------- LAYOUT page (inside the settings panel's scaled GUI) ----------
        static Texture2D white;
        static GUIStyle lbl, head, sub;

        static void Round(Rect r, Color c, float rad) => GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, 0, rad);

        // A straight line of width w, drawn by rotating a thin quad in the panel's GUI space.
        static void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 d = b - a; float len = d.magnitude;
            if (len < 0.5f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(new Vector3(a.x, a.y, 0), Quaternion.Euler(0, 0, ang), Vector3.one);
            GUI.DrawTexture(new Rect(0, -w / 2f, len, w), white, ScaleMode.StretchToFill, true, 0, c, 0, 0);
            GUI.matrix = old;
        }

        static void EnsureStyles()
        {
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            if (lbl == null)
            {
                lbl = new GUIStyle(ImguiKit.Label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                head = new GUIStyle(ImguiKit.Label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                sub = new GUIStyle(ImguiKit.Label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            }
        }

        public static void DrawPage(Rect area, int ctxIndex)
        {
            EnsureStyles();
            var ctx = (Ctx)ctxIndex;
            var d = For(ctx);

            // Context selector: ‹ NAME › with dots.
            head.normal.textColor = Color.white;
            var selR = new Rect(area.center.x - 260, area.y, 520, 40);
            Round(selR, Theme.Interactive, 12);
            GUI.Label(selR, CtxNames[ctxIndex].ToUpperInvariant(), head);
            Glyphs.Draw(new Rect(selR.x + 10, selR.y + 5, 30, 30), "DLeft");
            Glyphs.Draw(new Rect(selR.xMax - 40, selR.y + 5, 30, 30), "DRight");
            for (int i = 0; i < CtxNames.Length; i++)
                Round(new Rect(area.center.x - CtxNames.Length * 9 + i * 18 + 4, selR.yMax + 8, 10, 10), i == ctxIndex ? Theme.Accent : Theme.Thumbnail, 5);

            float top = selR.yMax + 30;
            DrawDiagram(new Rect(area.x, top, area.width, area.yMax - top), d);
        }

        // The controller art with a labeled card per button (left-side buttons on the left, right-side on the
        // right). Shared by Settings > BUTTON LAYOUT and the pause CONTROLS reference (v0.67.4). Returns the art rect.
        public static Rect DrawDiagram(Rect area, Dictionary<string, string> d, float maxArtW = 400f)
        {
            EnsureStyles();
            var art = Glyphs.PadArt();
            float top = area.y, avail = area.yMax - top - 6;
            float imgW = Mathf.Min(maxArtW, area.width - 2 * 320f);
            float imgH = art != null ? imgW * art.height / art.width : imgW * 0.68f;
            var imgR = new Rect(area.center.x - imgW / 2, top + (avail - imgH) / 2, imgW, imgH);
            if (art != null) GUI.DrawTexture(imgR, art, ScaleMode.StretchToFill, true, 0, Theme.White(0.9f), 0, 0);
            float sc = art != null ? imgW / art.width : imgW / 1024f;
            var anchors = new Dictionary<string, Vector2>();
            foreach (var kv in Glyphs.Anchors()) anchors[kv.Key] = new Vector2(imgR.x + kv.Value.x * sc, imgR.y + kv.Value.y * sc);

            Column(LeftKeys, d, anchors, true, area.x, imgR.x - 26, top, area.yMax - 6);
            Column(RightKeys, d, anchors, false, imgR.xMax + 26, area.xMax, top, area.yMax - 6);
            return imgR;
        }

        static void Column(string[] keys, Dictionary<string, string> d, Dictionary<string, Vector2> anchors, bool left, float x0, float x1, float top, float bottom)
        {
            var shown = new List<string>();
            foreach (var k in keys) if (d.ContainsKey(k) && anchors.ContainsKey(k)) shown.Add(k);
            if (shown.Count == 0) return;
            shown.Sort((p, q) => anchors[p].y.CompareTo(anchors[q].y));
            const float cardH = 40f, gap = 6f;
            // Put each card level with its button where possible (short, near-horizontal lines),
            // then push cards apart so they don't overlap and stay inside the area.
            int n = shown.Count;
            var ys = new float[n];
            for (int i = 0; i < n; i++) ys[i] = Mathf.Clamp(anchors[shown[i]].y - cardH / 2f, top, bottom - cardH);
            for (int i = 1; i < n; i++) ys[i] = Mathf.Max(ys[i], ys[i - 1] + cardH + gap);
            if (ys[n - 1] > bottom - cardH)
            {
                ys[n - 1] = bottom - cardH;
                for (int i = n - 2; i >= 0; i--) ys[i] = Mathf.Min(ys[i], ys[i + 1] - cardH - gap);
            }
            // Centre the stack on its buttons so the lines fan out evenly.
            float shift = 0f;
            for (int i = 0; i < n; i++) shift += (ys[i] + cardH / 2f) - anchors[shown[i]].y;
            shift /= n;
            shift = Mathf.Clamp(shift, ys[n - 1] + cardH - bottom, ys[0] - top);
            for (int i = 0; i < n; i++) ys[i] -= shift;
            var accent = Theme.Alpha(Theme.Accent, 0.85f);
            for (int i = 0; i < n; i++)
            {
                string k = shown[i];
                float y = ys[i];
                var card = new Rect(x0, y, x1 - x0, cardH);
                Round(card, Theme.Surface, 10);
                // Glyph at the inner end (next to the controller), text toward the outside.
                float gh = 30f, gw = Mathf.Min(64f, Glyphs.Width(k == "DLR" ? "DLR" : k, gh));
                Rect gr = left ? new Rect(card.xMax - 8 - gw, card.y + 5, gw, gh) : new Rect(card.x + 8, card.y + 5, gw, gh);
                if (!Glyphs.Draw(gr, k))
                {
                    Round(gr, GlyphColor(k), gh / 2);
                    sub.normal.textColor = Color.white; GUI.Label(gr, Glyph(k), sub);
                }
                lbl.normal.textColor = Theme.TextPrimary;
                lbl.alignment = left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                var tr = left ? new Rect(card.x + 12, card.y, card.width - gw - 30, cardH) : new Rect(gr.xMax + 12, card.y, card.width - gw - 30, cardH);
                ImguiKit.FitLabel(tr, d[k], lbl, 17, 12);
                // Leader line from the card to the button.
                var from = new Vector2(left ? card.xMax : card.x, card.center.y);
                var to = anchors[k];
                Line(from, to, 2f, Theme.Shadow(0.5f));
                Line(from, to, 1.4f, accent);
                Round(new Rect(to.x - 4, to.y - 4, 8, 8), accent, 4);
            }
        }
    }
}
