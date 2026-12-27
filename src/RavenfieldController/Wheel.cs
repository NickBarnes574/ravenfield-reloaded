// Radial "hold and flick" menu drawn with IMGUI (fast for an overlay), on the design tokens.
// v0.58.3 (Nick 2026-12-08, boards Wheel R1-R3): an open-centre thin ring so the reticle, the battlefield and the
// target marker stay visible. Charcoal Surface segments at ~80% opacity with a small gap, off-white labels, the
// highlighted segment a solid Accent fill with dark text (UX-05c 0.85.1.1, Nick 14 Dec; was an outline), the current weapon or seat with the green selection check,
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
        public string Name;              // icon wheels: the full name on the plate under the ring (null = Label)
        public string Badge = "";        // icon wheels: a small number on the icon (how many are left)
        public List<WheelItem> Children; // its sub-wheel; Execute is not used then
        public Func<List<WheelItem>> Open;   // the same, made when it opens (a list that changes)
        public Func<List<WheelItem>> Again;  // choosing it keeps the wheel open, with these items next (send several, one by one)
        public bool IsGroup { get { return Children != null || Open != null; } }
        public Action Execute;
        // An item that opens a sub-wheel.
        public static WheelItem Group(string word, string icon, string detail, List<WheelItem> children) { return new WheelItem(word, null, detail) { Icon = icon, Children = children }; }
        // More than fits on one ring: the rest behind a last "More".
        public const int MaxOnRing = 10;
        public static List<WheelItem> Fold(List<WheelItem> items)
        {
            if (items.Count <= MaxOnRing) return items;
            var first = items.GetRange(0, MaxOnRing - 1);
            first.Add(Group("More", IconId.Ellipsis, "", Fold(items.GetRange(MaxOnRing - 1, items.Count - MaxOnRing + 1))));
            return first;
        }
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
        // Sub-wheels: the wheels above this one, and how picking goes on through them (WheelNav, tested).
        class Level { public string Title; public List<WheelItem> Items; }
        readonly Stack<Level> above = new Stack<Level>();
        readonly WheelNav nav = new WheelNav();
        public bool Latched { get { return nav.Latched; } }   // open without its button held
        bool recentre;
        // True once after a sub-wheel opened or closed: a pointer that adds up mouse movement starts from the centre.
        public bool TakeRecentre() { bool r = recentre; recentre = false; return r; }
        public string Key = "";          // opened from the keyboard with this key: the mouse picks (SquadSwitch)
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
        public bool IconStyle;           // Nick, 26 Dec: a big icon and one word on the ring, everything else on the plate

        public float Inner => Outer * InnerRatio;
        public void Style(float outer, float innerRatio, bool subs) { Outer = outer; InnerRatio = innerRatio; ShowSubs = subs; IconStyle = false; }
        public void StyleIcons(float outer = 300f) { Outer = outer; InnerRatio = 0.52f; ShowSubs = false; IconStyle = true; }

        static readonly Dictionary<string, Texture2D> wedges = new Dictionary<string, Texture2D>();
        static Texture2D check, disc, white;
        static GUIStyle labelStyle, subStyle, titleStyle, detailStyle;
        const float GapDeg = 1.2f, FocusWidth = 2.5f, IconSize = 56f;   // icon size at 1080p: more than twice the text

        public void Open(string title, List<WheelItem> newItems, string button = "")
        {
            Title = title;
            Button = button; Key = "";
            items.Clear();
            items.AddRange(newItems);
            Selected = -1; hovered = -1;
            above.Clear(); nav.Reset(); recentre = false;
            IsOpen = items.Count > 0;
            GameplayTrace.Note("wheel", "open " + title + " (" + items.Count + " items, " + button + ", pick distance " + WheelModel.ClampDeadzone(Deadzone).ToString("0.00") + ")");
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
            float centre = WheelModel.ClampDeadzone(Deadzone), push = stick.magnitude, dt = Time.unscaledDeltaTime;
            if (nav.Forgotten(push, centre, dt)) { Cancel("left open"); return false; }
            // Left-stick wheels open while you may still be walking: wait for the stick to come back to the centre
            // once, so releasing the button right away doesn't pick whatever you were walking toward. The same after a
            // sub-wheel opened under the stick.
            if (!nav.Arm(push, LeftStick, LeftStick ? 0.5f : centre)) return false;
            hovered = WheelModel.IndexAt(stick.x, stick.y, items.Count, centre, hovered);
            int next = WheelModel.Select(Selected, hovered, hovered >= 0 && items[hovered].Enabled);
            if (nav.Wait(next >= 0 && items[next].IsGroup ? next : -1, dt)) { Selected = next; return Enter(); }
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

        // Opens the sub-wheel of the pointed-at item. False = it has none.
        public bool Enter()
        {
            if (!IsOpen || Selected < 0 || Selected >= items.Count || !items[Selected].Enabled || !items[Selected].IsGroup) return false;
            var it = items[Selected];
            var children = it.Open != null ? it.Open() : it.Children;
            if (children.Count == 0) return false;
            above.Push(new Level { Title = Title, Items = new List<WheelItem>(items) });
            Turn(it.Name ?? it.Label, children);
            nav.Enter();
            GameplayTrace.Note("wheel", "sub-wheel " + Title + " (" + items.Count + " items)");
            return true;
        }

        // One wheel up. False = already at the top (B then closes the wheel).
        public bool Back()
        {
            if (!IsOpen || !nav.Back()) return false;
            var l = above.Pop();
            Turn(l.Title, l.Items);
            return true;
        }

        void Turn(string title, List<WheelItem> to)
        {
            Title = title;
            var next = new List<WheelItem>(to);
            items.Clear(); items.AddRange(next);
            Selected = hovered = -1; recentre = true;
        }

        // A (or a click) while it is open: into a sub-wheel, or, with the button already let go, choose.
        public bool Press()
        {
            if (Enter()) return true;
            if (!Latched || Selected < 0) return false;
            Confirm();
            return true;
        }

        // The button was let go. The wheel can stay open (IsOpen) when that opened a sub-wheel.
        public void Confirm()
        {
            if (!IsOpen) return;
            bool has = Selected >= 0 && Selected < items.Count && items[Selected].Enabled;
            var what = nav.Release(has, has && items[Selected].IsGroup);
            if (what == WheelRelease.Stay || what == WheelRelease.Enter && Enter()) return;
            // 0.85.1.5: say why nothing ran (centre vs a disabled slot under the stick) so the trace proves it in game.
            string why = hovered >= 0 && hovered < items.Count && !items[hovered].Enabled ? "cancel (disabled " + items[hovered].Label + ")" : "cancel (centre)";
            GameplayTrace.Note("wheel", "release " + Title + " -> " + (IsOpen && Selected >= 0 && Selected < items.Count ? items[Selected].Label + (items[Selected].Enabled ? "" : " (disabled)") : why));
            if (IsOpen && Selected >= 0 && Selected < items.Count && items[Selected].Enabled)
            {
                try { items[Selected].Execute?.Invoke(); }
                catch (Exception e) { Plugin.Log.LogWarning("Wheel action failed: " + e); }
                if (items[Selected].Again != null) { Turn(Title, items[Selected].Again()); nav.Stay(); return; }
            }
            Close();
        }

        // Tour: the first usable item from `from` on (a disabled item can't be the choice), -1 if none.
        public int FirstEnabledFrom(int from)
        {
            for (int k = 0; k < items.Count; k++) { int i = (Math.Max(0, from) + k) % items.Count; if (items[i].Enabled) return i; }
            return -1;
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
                // UX-05c 0.85.1.1 (Nick 14 Dec): the chosen slot is a solid Accent fill with dark (OnAccent) text,
                // replacing the outline-only highlight. Pointing at an unusable slot only outlines it (no choice).
                GUI.color = i == Selected ? Theme.Accent : Theme.Alpha(items[i].Enabled ? Theme.Surface : Theme.InteractiveDisabled, SegmentAlpha);
                GUI.DrawTexture(ring, fill);
                if (i == hovered && i != Selected) { GUI.color = Theme.TextDisabled; GUI.DrawTexture(ring, edge); }
                GUI.matrix = m;
            }
            GUI.color = oldColor;

            bool small = R < 150f; float maxPlate = IconStyle ? 680f : 540f;
            int fs = small ? TS.Secondary : TS.Body, minFs = TS.SmallStatus - 2;
            float lr = (R + In) / 2f;
            const float LineH = 22f, Margin = 6f, Mark = 20f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                bool chosen = i == Selected;
                float a = i * Mathf.PI * 2f / items.Count;
                var p = new Vector2(c.x + Mathf.Sin(a) * lr, c.y - Mathf.Cos(a) * lr);
                bool sub = ShowSubs && !string.IsNullOrEmpty(it.Sub);
                // UX-05c: weapon art (game picture) or a Lucide icon above the label; a lock on unusable items.
                // Block = [picture] [label 1-2 lines] [sub], centred on the ring's mid radius. Reference px (1080p).
                Sprite pic = it.Art != null ? it.Art : (!small || IconStyle) && !string.IsNullOrEmpty(it.Icon) ? Icons.Get(it.Icon) : null;
                // 0.85.1.5 (Nick 14 Dec "silhouettes disproportionately small"): art 44 px tall (was 30), cropped to the
                // picture itself by WheelArt, up to the slot's width.
                var keyed = it.Art != null ? WheelArt.Keyed(it.Art) : null;
                float picH = pic == null ? 0f : it.Art != null ? 44f : !IconStyle ? 20f : R < 250f ? 36f : IconSize, gap = pic == null ? 0f : IconStyle ? 4f : 2f;
                bool mark = it.Current || it.IsGroup || (!it.Enabled && !small);
                // 0.85.1.1 (Nick: "the text still doesn't fit"): size every label to its own slot. One line if it
                // fits at >= minFs, else two balanced lines, else the second line is shortened with an ellipsis.
                string[] lines = { it.Label };
                int size = -1;
                float h1 = picH + gap + LineH + (sub ? 18f : 0f);
                // The icon wheel's word sits near the middle of its slot, narrower than the slot: only its own height counts.
                float avail = WheelModel.LabelWidth(R, In, items.Count, i, IconStyle ? LineH + 8f : h1, Margin, GapDeg);
                size = FitSize(it.Label, fs, minFs, avail - (mark ? Mark : 0f));
                if (size < 0)
                {
                    var two = IconStyle ? null : WheelModel.SplitLabel(it.Label);
                    float h2 = h1 + LineH - 2f;
                    float avail2 = WheelModel.LabelWidth(R, In, items.Count, i, h2, Margin, GapDeg);
                    if (two != null)
                    {
                        lines = two;
                        avail = avail2;
                        int s0 = FitSize(two[0], fs, minFs, avail2), s1 = FitSize(two[1], fs, minFs, avail2 - (mark ? Mark : 0f));
                        size = s0 < 0 || s1 < 0 ? -1 : Mathf.Min(s0, s1);
                    }
                    if (size < 0)
                    {
                        size = minFs;
                        for (int k = 0; k < lines.Length; k++) lines[k] = Ellipsize(lines[k], size, avail - (k == lines.Length - 1 && mark ? Mark : 0f));
                    }
                }
                float blockH = picH + gap + LineH * lines.Length - (lines.Length - 1) * 2f + (sub ? 18f : 0f);
                float y0 = p.y - blockH / 2f;
                // 0.85.1.5 (Nick 14 Dec): disabled labels and icons in TextSecondary (TextDisabled was too faint on the ring);
                // the lock and the outline-only hover still mark them as unusable.
                Color tint = chosen ? Theme.OnAccent : it.Enabled ? Theme.TextPrimary : Theme.TextSecondary;
                if (pic != null)
                {
                    float aspect = keyed != null ? keyed.width / Mathf.Max(1f, keyed.height) : pic.rect.width / Mathf.Max(1f, pic.rect.height);
                    float pw = it.Art != null ? Mathf.Min(Mathf.Min(150f, Mathf.Max(48f, avail - 8f)), picH * aspect) : picH;
                    var pr = new Rect(p.x - pw / 2f, y0, pw, picH);
                    GUI.color = it.Art != null ? (it.Enabled ? Color.white : Theme.Alpha(Color.white, 0.45f)) : tint;
                    if (keyed != null) DrawFit(pr, keyed); else DrawSprite(pr, pic);
                    GUI.color = oldColor;
                    if (IconStyle && it.Badge.Length > 0)
                    {
                        var br = new Rect(pr.xMax - 8f, pr.y - 8f, 22f, 22f);
                        GUI.color = tint; GUI.DrawTexture(br, disc); GUI.color = oldColor;
                        subStyle.normal.textColor = chosen ? Theme.Accent : Theme.Surface;
                        subStyle.fontStyle = FontStyle.Bold; GUI.Label(br, it.Badge, subStyle); subStyle.fontStyle = FontStyle.Normal;
                    }
                }
                labelStyle.fontSize = size;
                labelStyle.normal.textColor = tint;
                float ly = y0 + picH + gap;
                Rect lrect = new Rect();

                for (int k = 0; k < lines.Length; k++)
                {
                    float lw2 = labelStyle.CalcSize(new GUIContent(lines[k])).x;
                    lrect = new Rect(p.x - lw2 / 2f - 2f - (IconStyle && mark ? Mark / 2f : 0f), ly, lw2 + 4f, LineH + 2f);
                    GUI.Label(lrect, lines[k], labelStyle);
                    ly += LineH - 2f;
                }
                labelStyle.fontSize = TS.Body;
                // The check / lock sits after the last line; the line is centred without it, so shift both left.
                if (it.IsGroup && it.Enabled)
                {
                    var ch = Icons.Get(IconId.ChevronRight);          // opens a sub-wheel
                    if (ch != null) { GUI.color = tint; DrawSprite(new Rect(lrect.xMax, lrect.center.y - 9, 18, 18), ch); GUI.color = oldColor; }
                }
                else if (it.Current)
                {
                    var cr = new Rect(lrect.xMax + 2f, lrect.center.y - 9, 18, 18);
                    GUI.color = Theme.SelectedOutline; GUI.DrawTexture(cr, disc);
                    GUI.color = Theme.OnAccent; GUI.DrawTexture(cr, check);
                    GUI.color = oldColor;
                }
                else if (!it.Enabled && !small)
                {
                    var lk = Icons.Get("lock");
                    if (lk != null) { GUI.color = Theme.TextSecondary; DrawSprite(new Rect(lrect.xMax + 2f, lrect.center.y - 8, 16, 16), lk); GUI.color = oldColor; }
                }
                if (sub)
                {
                    subStyle.normal.textColor = chosen ? Theme.Alpha(Theme.OnAccent, 0.8f) : Theme.TextSecondary;
                    float sw = Mathf.Max(avail, 60f);
                    GUI.Label(new Rect(p.x - sw / 2f, ly - 4f, sw, 22), it.Sub, subStyle);
                }
            }

            // Below the ring: title, then the pointed-at item's description (or why it can't be used).
            var hov = hovered >= 0 && hovered < items.Count ? items[hovered] : Selected >= 0 ? items[Selected] : null;
            string desc = hov == null ? "" : !hov.Enabled && !string.IsNullOrEmpty(hov.Sub) ? hov.Sub : string.IsNullOrEmpty(hov.Detail) ? "" : hov.Detail;
            // 0.85.1.2 (Nick 14 Dec shots): title + description go BELOW the ring. Above it, the plate covered the
            // objective banner under the compass once the rings got thicker. Deviation from board Wheel R1 (above).
            float top = c.y + R + 8f;
            titleStyle.fontSize = small ? TS.SmallStatus - 2 : TS.SectionLabel;
            bool showDesc = desc.Length > 0 && !small;
            // UX-05c: title and description on one HudBacking plate (they were unreadable over bright scenery).
            string tt = (IconStyle && hov != null ? hov.Name ?? hov.Label : Title).ToUpperInvariant();   // the ring has only one word
            float plateW = Mathf.Max(titleStyle.CalcSize(new GUIContent(tt)).x, showDesc ? detailStyle.CalcSize(new GUIContent(desc)).x : 0f) + 32f;
            plateW = Mathf.Min(plateW, maxPlate);
            var plate = new Rect(c.x - plateW / 2f, top, plateW, showDesc ? 58 : 30);
            if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
            GUI.DrawTexture(plate, white, ScaleMode.StretchToFill, true, 0, Theme.HudBacking, 0, 12);
            GUI.Label(new Rect(c.x - 200, top + 3, 400, 24), tt, titleStyle);
            if (showDesc) GUI.Label(new Rect(c.x - maxPlate / 2f + 10f, top + 27, maxPlate - 20f, 26), desc, detailStyle);
            GUI.matrix = old;
            if (!ShowHints) return;

            var hints = new List<KeyValuePair<string, string>>();
            bool group = Selected >= 0 && Selected < items.Count && items[Selected].IsGroup;
            string let = Latched ? (Selected < 0 ? "Press to cancel" : group ? "Press to open" : "Press to choose") : Selected < 0 ? "Release to cancel" : group ? "Release to open" : "Release to choose";
            if (Key.Length > 0)
            {
                hints.Add(new KeyValuePair<string, string>("RS|Mouse", "Pick"));
                hints.Add(new KeyValuePair<string, string>("DUp|" + Key, let));
                ImguiKit.HintBar(hints);
                return;
            }
            // Pad-only specs ("X|"): the wheels open from the pad only, so the keyboard gets no invented keys (UX-05c, D8).
            hints.Add(new KeyValuePair<string, string>((LeftStick ? "LS" : "RS") + "|", "Pick"));
            if (!string.IsNullOrEmpty(Button)) hints.Add(new KeyValuePair<string, string>(Button + "|", let));
            if (group) hints.Add(new KeyValuePair<string, string>("A|", "Open"));
            if (ShowCancel) hints.Add(new KeyValuePair<string, string>("B|", above.Count > 0 ? "Back" : "Cancel"));
            ImguiKit.HintBar(hints);
        }

        // Largest font size in [min, max] at which text fits width (labelStyle); -1 if none.
        static int FitSize(string text, int max, int min, float width)
        {
            var gc = new GUIContent(text);
            int keep = labelStyle.fontSize;
            int found = -1;
            for (int f = max; f >= min; f--)
            {
                labelStyle.fontSize = f;
                if (labelStyle.CalcSize(gc).x <= width) { found = f; break; }
            }
            labelStyle.fontSize = keep;
            return found;
        }

        // Text cut with an ellipsis to fit width at font size f (labelStyle).
        static string Ellipsize(string text, int f, float width)
        {
            int keep = labelStyle.fontSize;
            labelStyle.fontSize = f;
            string t = text;
            while (t.Length > 1 && labelStyle.CalcSize(new GUIContent(t + (t == text ? "" : "\u2026"))).x > width) t = t.Substring(0, t.Length - 1).TrimEnd();
            labelStyle.fontSize = keep;
            return t == text ? t : t + "\u2026";
        }

        // A whole texture into r, keeping its aspect, tinted by GUI.color.
        static void DrawFit(Rect r, Texture2D t)
        {
            float aspect = t.width / Mathf.Max(1f, t.height);
            float w = r.width, h = r.height;
            if (w / h > aspect) w = h * aspect; else h = w / aspect;
            GUI.DrawTexture(new Rect(r.center.x - w / 2f, r.center.y - h / 2f, w, h), t, ScaleMode.StretchToFill, true);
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
            labelStyle = new GUIStyle(ImguiKit.Label) { alignment = TextAnchor.MiddleCenter, fontSize = TS.Body, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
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
