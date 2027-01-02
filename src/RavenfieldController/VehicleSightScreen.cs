// Puts the first person views of vehicles on the screen: a gunner's sight with the turret around it, and the marks before a pilot's eyes.
// What they look like: VehicleSightModel.cs (tested). What the game says: VehicleSights.cs.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using M = RavenfieldController.VehicleSightModel;

namespace RavenfieldController
{
    internal sealed class GunnerFacts
    {
        public SightStyle Style; public float Raised, Fov = 60f, Speed = 400f, Gravity = 1f, Loaded = 1f, Range, Since = 99f, Turret, Screen = 1f;      // Screen: how strong the tube's look is
        public int Lit;                             // which of Style.Names is on
        public bool Straight, Hull, Plates, Hud;    // Plates: the gun's name and the hull, when no HUD shows them; Hud: its compass and panels are there, so words keep clear of them
        public string Gun = "", State = ""; public float[] Land; public Vector2 Off, Lead;      // Off: the barrel doesn't point quite at the middle. Lead: the mark that leads by itself, thousandths from there
    }
    internal sealed class PilotFacts
    {
        public float Pitch, Climb, Speed, Height; public Func<float, float, float[]> At; public Vector2 Path, Nose; public bool PathShown, NoseShown, Slow; public float Right, Ahead; public string Flares = "", Ammo = ""; public bool FlaresReady;
        public PilotLook Look; public bool Sighted, AimShown, Rocket; public Vector2 Aim; public float Mil, Lit, Loaded = 1f, Range, Heading; public float[][] Glass; public float[] Tint = M.White, Ink; public float Size = 1f; public Vector2 Lens; public float LensR;      // Tint, Size: the player's own reticle settings, for the marks without a display. Lens, LensR: the Huey's glass. // Sighted: the eye is in the Huey's sight, only its lit ring (at Aim, Lit = how bright) shows. Glass: its corners, null = not seen
    }

    internal static class VehicleSightScreen
    {
        static GameObject root; static RectTransform all, glass; static ScopeGraphic worn, marks, lines, band, shade, smoke, dust, drift; static RawImage around; static Text[] steps; static Text gun, state, range, speed, kmh, height, metres, flares, ammo, dist;
        static string laid, builtMarks; static float wordsAt; static int wordsOf;

        public static void Hide() { words = null; pane = null; if (root != null && root.activeSelf) root.SetActive(false); }

        // Would something at this place lie on a number or a word of the view? Pixels from the middle of the screen, up is positive.
        static float[][] words;
        public static bool OnWords(float left, float bottom, float right, float top) { float u = ScopeGraphic.Radius; return words != null && u > 0f && M.Covers(words, left / u, bottom / u, right / u, top / u); }

        // The display's glass while its numbers show (units: left, bottom, right, top; null = none). Messages step aside for it: where a box of this size has its middle (pixels from the screen's middle, up is positive).
        static float[] pane;
        public static float Beside(float middle, float half, float bottom, float top) { float u = ScopeGraphic.Radius; return pane == null || u <= 0f ? middle : M.Beside(pane, middle / u, half / u, bottom / u, top / u) * u; }

        // What the marks show at the moment, as numbers: the sights with many lines are built again only when one of them changed, and otherwise just follow the aim (3 ms a frame on the laptop before).
        static float[] held; static bool Held(params float[] now) { if (M.Same(held, now)) return true; held = now; return false; }

        static Color Tone(float[] c, float a = 1f) { Color k; k.r = c[0]; k.g = c[1]; k.b = c[2]; k.a = a; return k; }
        static Color Bright { get { return Tone(M.White); } } static Color Calm { get { return Theme.TextSecondary; } } static Color Small { get { return Color.Lerp(Theme.TextSecondary, Bright, 0.5f); } }      // over the open world: lighter than in a panel

        static void Build()
        {
            if (root != null) return;
            root = new GameObject("Reloaded vehicle sight", typeof(RectTransform)); UnityEngine.Object.DontDestroyOnLoad(root);
            var c = root.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -50;      // under the HUD and every menu, as the scopes
            all = new GameObject("All", typeof(RectTransform)).GetComponent<RectTransform>(); all.SetParent(root.transform, false); all.sizeDelta = Vector2.zero;
            worn = Layer("Glass"); smoke = Layer("Smoke"); marks = Layer("Marks"); drift = Layer("Drift");
            steps = new Text[5]; for (int i = 0; i < steps.Length; i++) steps[i] = Word();
            gun = Word(); state = Word(); range = Word(); speed = Word(); kmh = Word(false); height = Word(); metres = Word(false); flares = Word(); ammo = Word(); dist = Word(); held = null;
            lines = Layer("Lines"); band = Layer("Band");
            var g = new GameObject("Around", typeof(RectTransform)); g.transform.SetParent(all, false); around = g.AddComponent<RawImage>(); around.raycastTarget = false; glass = around.rectTransform;
            shade = Layer("Edge"); dust = Layer("Dust"); smoke.Set(M.Smoke()); dust.Set(M.Dust()); laid = builtMarks = null;
        }
        static ScopeGraphic Layer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(all, false); var g = go.AddComponent<ScopeGraphic>(); g.raycastTarget = false; g.rectTransform.sizeDelta = Vector2.zero; return g;
        }
        static Text Word(bool title = true)
        {
            var g = new GameObject("Word", typeof(RectTransform)); g.transform.SetParent(all, false); var w = g.AddComponent<Text>(); w.font = title ? TitleFont.Get ?? Kit.Font : Kit.Font; w.raycastTarget = false;
            w.horizontalOverflow = HorizontalWrapMode.Overflow; w.verticalOverflow = VerticalWrapMode.Overflow; w.rectTransform.sizeDelta = Vector2.zero; g.AddComponent<GlowText>().enabled = false; var o = g.AddComponent<Shadow>(); o.effectColor = Theme.Shadow(0.75f); o.effectDistance = new Vector2(1f, -1f); return w;
        }
        // h = the letters' size in units, side -1 = starts there, 0 = its middle is there.
        static void Say(Text w, string t, float x, float y, float h, int side, Color c)
        {
            float u = ScopeGraphic.Radius; Show(w, !string.IsNullOrEmpty(t)); if (string.IsNullOrEmpty(t)) return;
            if (w.text != t) w.text = t; int n = Mathf.RoundToInt(h * u); if (w.fontSize != n) w.fontSize = n; var a = side < 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter; if (w.alignment != a) w.alignment = a; if (w.color != c) w.color = c;
            var at = new Vector2(Mathf.Round(x * u), Mathf.Round(y * u)); if (w.rectTransform.anchoredPosition != at) w.rectTransform.anchoredPosition = at;
        }
        static void Show(Component g, bool on) { if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on); }

        static void Kind(bool sight, bool open = false)      // open: a gunner without an eyepiece, whose mark moves by itself
        {
            Build(); if (!root.activeSelf) root.SetActive(true);
            foreach (var g in new Component[] { worn, around, shade }) Show(g, sight && !open); foreach (var g in new Component[] { range, gun, state }) Show(g, sight); foreach (var g in new Component[] { lines, band, smoke, dust }) if (!sight) Show(g, false);
            foreach (var w in new[] { speed, kmh, height, metres, flares, ammo, dist }) { var l = w.GetComponent<GlowText>(); if (l.enabled == sight) { l.enabled = !sight; w.GetComponent<Shadow>().enabled = sight; } }      // the pilots' words shine as their symbols do
            if (sight) { pane = null; foreach (var g in new Component[] { speed, kmh, height, metres, flares, ammo, dist }) Show(g, false); if (!open) Show(drift, false); marks.rectTransform.anchoredPosition = Vector2.zero; }
        }

        public static void Gunner(GunnerFacts f)
        {
            Kind(true, f.Style.Open); float u = ScopeGraphic.Radius, px = 1f / u, aspect = Screen.width / (float)Screen.height, k = M.Lean(f.Raised), wide = M.Stretch(f.Style.Glass, aspect); bool round = f.Style.Glass == SightGlass.Round, tube = f.Style.Tube && f.Screen > 0f;
            float w = M.HalfWide(f.Style.Glass) * wide, h = M.HalfHigh(f.Style.Glass), r = Mathf.Min(f.Style.Corner > 0f ? f.Style.Corner : M.Corner(f.Style.Glass), h);
            string lay = f.Style.Id + "|" + Screen.width + "x" + Screen.height + "|" + f.Screen.ToString("0.00");
            if (lay != laid)
            {
                laid = lay; builtMarks = null; held = null; var t = f.Style.Open ? null : Glyphs.Resource("art.sight-" + f.Style.Id + ".png"); around.texture = t; around.enabled = t != null;
                if (t != null) { float over = round ? Mathf.Max(1f, aspect / 2.3f) : 1f; around.uvRect = new Rect(0.5f - over / 2f, 0f, over, 1f); glass.sizeDelta = new Vector2(t.width * wide * over, t.height) * (u / M.PicturePixels); }      // wider screens than 21:9: its dark edge goes on
                worn.Set(M.Worn(f.Style.Glass, w, h, f.Style.Dirt)); shade.Set(M.Shade(f.Style.Glass, w, h, r)); if (tube) lines.Set(M.Lines(w * M.Near, h * M.Near, r, px, Mathf.Min(1.5f, f.Screen)));
                smoke.SetVerticesDirty(); dust.SetVerticesDirty();
            }
            var lean = new Vector3(k, k, 1f); foreach (var g in new Graphic[] { worn, shade, around }) g.rectTransform.localScale = lean;
            Show(lines, tube); Show(band, tube); if (tube) band.Set(M.Band(w * k, h * k, r, Time.unscaledTime * 0.11f, Mathf.Min(1.5f, f.Screen)));
            // Marks are drawn anew only when something on them moved.
            bool plates = f.Plates; float side = round ? 0.64f : 0.935f * w, low = round ? 0.44f : 0.72f * h, wordY = f.Hud ? 0.66f : round ? 0.76f : 0.84f, rangeY = f.Hud ? -0.66f : round ? -0.79f : -0.84f; var names = f.Style.Names; float half = (names.Length - 1) * 0.13f + 0.115f; string said = M.Range(f.Range);
            if (words == null || words == M.PilotWords || words == M.PlainWords || wordsAt != wordY || wordsOf != names.Length) { words = M.GunnerWords(names.Length, wordY, rangeY); wordsAt = wordY; wordsOf = names.Length; }
            string key = lay + "|" + f.Fov.ToString("0.0") + "|" + (f.Loaded * 90f).ToString("0") + "|" + f.Straight + plates + f.Hud + f.Hull + "|" + (f.Land != null ? (f.Land[0] * u).ToString("0") + "," + (f.Land[1] * u).ToString("0") : "") + "|" + f.Speed.ToString("0") + "|" + (plates ? f.Turret.ToString("0") + ((f.State.Length > 8 || f.Gun.Length > 6)) : "") + f.Off.ToString("0.000");
            if (key != builtMarks)
            {
                builtMarks = key; if (!f.Style.Open) held = null; var p = new ScopePicture { Soft = px }; p.Line(-half, wordY, half, wordY, 0.055f, M.Dark, 0.55f); p.Line(-0.13f, rangeY, 0.13f, rangeY, 0.055f, M.Dark, 0.55f);
                if (plates) { p.Line(-side - 0.035f, -low, -side + ((f.State.Length > 8 || f.Gun.Length > 6) ? 0.31f : 0.23f), -low, 0.10f, M.Dark, 0.55f); if (f.Hull) M.Hull(p, side - 0.06f - (round ? 0.04f : 0f), -low + 0.02f, 0.075f, f.Turret); }
                var m = f.Style.Open ? M.Bore(px) : f.Style.Lead ? M.Flak(px, ScopeModel.Mil(f.Fov), f.Speed, f.Loaded) : M.Gunner(px, ScopeModel.Mil(f.Fov), f.Speed, f.Gravity, f.Loaded, f.Straight, f.Land == null ? null : new[] { f.Land[0] - f.Off.x, f.Land[1] - f.Off.y });
                int n = p.Points.Count; foreach (var q in m.Points) { var t = q; t.X += f.Off.x; t.Y += f.Off.y; p.Points.Add(t); } foreach (int i in m.Triangles) p.Triangles.Add(i + n); marks.Set(p);
            }
            if (f.Style.Open)      // its mesh is built again only when the ring's size or the loading changes; otherwise it is only moved
            {
                float mil = ScopeModel.Mil(f.Fov), ring = Mathf.Round(M.Diamonds(f.Range, mil) * u) / u; if (!Held(px, ring, Mathf.Floor(f.Loaded * 6f))) drift.Set(M.Gyro(px, ring, f.Loaded)); Show(drift, true); drift.rectTransform.anchoredPosition = (f.Off + f.Lead * mil) * u;
            }
            for (int i = 0; i < steps.Length; i++) { if (i >= names.Length) { Show(steps[i], false); continue; } Say(steps[i], names[i], (i - (names.Length - 1) / 2f) * 0.26f, wordY, 0.075f, 0, i == f.Lit ? Bright : Calm); }
            Say(range, said, 0f, rangeY, 0.085f, 0, Bright); Say(gun, plates ? f.Gun : null, -side, -low + 0.045f, 0.075f, -1, Bright); Say(state, plates ? f.State : null, -side, -low - 0.045f, 0.06f, -1, Small);
            // The blow of a big gun.
            float turn, x, y, sm, du; M.Jolt(f.Since, out turn, out x, out y, out sm, out du); all.localRotation = Quaternion.Euler(0f, 0f, turn); all.anchoredPosition = new Vector2(x, y) * u;
            Show(smoke, sm > 0f); Show(dust, du > 0f); if (sm > 0f) smoke.canvasRenderer.SetAlpha(sm); if (du > 0f) dust.canvasRenderer.SetAlpha(du);
        }

        static void Mark(ScopePicture p, PilotFacts f) { if (f.AimShown) PilotLooks.Aim(p, 0f, f.Aim.x, f.Aim.y, f.Rocket, f.Loaded, f.Ink ?? f.Tint, 0.042f * f.Size); }
        // The symbols cut at the edge of the glass, the tinted pane under them.
        static ScopePicture OnPane(ScopePicture p, float[][] edge)
        {
            var o = new ScopePicture { Soft = p.Soft }; HudLight.Pane(o, edge, PilotLooks.Glass, PilotLooks.GlassA); var q = PilotLooks.Clip(p, edge); int n = o.Points.Count; o.Points.AddRange(q.Points); foreach (int i in q.Triangles) o.Triangles.Add(i + n); return o;
        }
        // The Huey's round glass, a little tinted too. The picture sits at the aim.
        static void Lens(ScopePicture p, PilotFacts f)
        {
            if (f.LensR <= 0f || f.Lit <= 0f) return; var o = new ScopePicture { Soft = p.Soft }; o.Dot(f.Lens.x - f.Aim.x, f.Lens.y - f.Aim.y, f.LensR, PilotLooks.Glass, 0.16f * f.Lit, 64); int n = o.Points.Count; o.Points.AddRange(p.Points); foreach (int i in p.Triangles) o.Triangles.Add(i + n); p.Points.Clear(); p.Points.AddRange(o.Points); p.Triangles.Clear(); p.Triangles.AddRange(o.Triangles);
        }

        public static void Pilot(PilotFacts f)
        {
            bool full = f.Look == PilotLook.Full, cobra = f.Look == PilotLook.Cobra && f.Glass != null; Kind(false); Show(speed, full || cobra); Show(height, full || cobra); Show(kmh, full); Show(metres, full); Show(dist, cobra); words = full ? M.PilotWords : string.IsNullOrEmpty(f.Ammo + f.Flares) ? null : M.PlainWords; all.localRotation = Quaternion.identity; all.anchoredPosition = Vector2.zero; builtMarks = null; float u = ScopeGraphic.Radius; var c = PilotLooks.Green; pane = cobra ? PilotLooks.Around(f.Glass) : null; bool carried = f.Look == PilotLook.Bare && f.Sighted || f.Look == PilotLook.Hind && f.AimShown && f.Glass != null; if (!carried) held = null;
            var p = new ScopePicture { Soft = 1f / u }; bool slow = f.Slow && f.NoseShown && full;
            switch (f.Look)
            {
                case PilotLook.Full: p = M.Pilot(1f / u, f.Pitch, f.At, f.Climb); if (f.PathShown) M.FlightPath(p, f.Path.x, f.Path.y); break;
                case PilotLook.Bare: if (!f.Sighted) Mark(p, f); else if (Held(1f / u, f.Mil, f.Lit, f.Lens.x - f.Aim.x, f.Lens.y - f.Aim.y, f.LensR)) p = null; else { p = PilotLooks.Reflex(1f / u, f.Mil, f.Lit); Lens(p, f); } break;
                case PilotLook.Open: PilotLooks.Level(p, f.At, f.Ink ?? M.White); if (f.PathShown) M.FlightPath(p, f.Path.x, f.Path.y, f.Ink); Mark(p, f); break;
                case PilotLook.Cobra: if (f.AimShown) PilotLooks.Aim(p, f.Mil, f.Aim.x, f.Aim.y, f.Rocket, f.Loaded, c, 0.030f); if (f.PathShown) PilotLooks.Path(p, Mathf.Max(8f * f.Mil, 0.0165f), f.Path.x, f.Path.y, c); p = OnPane(p, f.Glass); break;
                case PilotLook.Hind: if (!carried) { p = OnPane(p, f.Glass); break; }
                    {
                        var k = new float[5 + f.Glass.Length * 2]; k[0] = 1f / u; k[1] = f.Mil; k[2] = Mathf.Round(f.Range / 5f); k[3] = f.Rocket ? 1f : 0f; k[4] = f.Loaded >= 0.999f ? 1f : 0f; var edge = new float[f.Glass.Length][]; for (int i = 0; i < edge.Length; i++) { edge[i] = new[] { f.Glass[i][0] - f.Aim.x, f.Glass[i][1] - f.Aim.y }; k[5 + i * 2] = edge[i][0]; k[6 + i * 2] = edge[i][1]; }
                        if (Held(k)) p = null; else { PilotLooks.Asp(p, f.Mil, 0f, 0f, f.Range, f.Rocket, f.Loaded, PilotLooks.Amber); p = OnPane(p, edge); }
                    }
                    break;
            }
            if (p != null) marks.Set(p); marks.rectTransform.anchoredPosition = carried ? f.Aim * u : Vector2.zero;
            Show(drift, slow); if (slow) { var d = new ScopePicture { Soft = 1f / u }; M.Drift(d, f.Right, f.Ahead); drift.Set(d); drift.rectTransform.anchoredPosition = f.Nose * u; }
            if (full) { Say(speed, f.Speed.ToString("0"), -0.64f, 0f, 0.095f, 0, Bright); Say(kmh, "km/h", -0.64f, -0.075f, 0.042f, 0, Small); Say(height, f.Height.ToString("0"), 0.70f, 0f, 0.095f, 0, Bright); Say(metres, "m", 0.70f, -0.075f, 0.042f, 0, Small); }
            var g = Tone(c); for (int i = 0; i < steps.Length; i++) Show(steps[i], false);
            if (cobra)
            {
                // On the real one: heading low on the left, height low on the right, distance high on the right.
                var r = PilotLooks.Around(f.Glass); float k = (r[2] - r[0]) / 0.42f, h = Mathf.Max(0.052f * k, 0.046f); Say(speed, PilotLooks.Heading(f.Heading), r[0] + 0.060f * k, r[1] + 0.065f * k, h, 0, g); Say(height, f.Height.ToString("0"), r[2] - 0.060f * k, r[1] + 0.065f * k, h, 0, g); Say(dist, f.Range > 0f ? f.Range.ToString("0") : "----", r[2] - 0.090f * k, r[3] - 0.050f * k, h, 0, g);
            }
            float side = full ? -0.20f : -0.06f;
            Say(flares, f.Flares, full ? -0.64f : 0.70f, full ? side : side - 0.07f, 0.054f, 0, f.FlaresReady ? Bright : Small); Say(ammo, f.Ammo, 0.70f, side, 0.054f, 0, Bright);
        }
    }

    // Words of light: a dark edge, then a soft glow in their own color, under the letters.
    internal sealed class GlowText : BaseMeshEffect
    {
        static readonly List<UIVertex> from = new List<UIVertex>(), to = new List<UIVertex>();
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return; from.Clear(); to.Clear(); vh.GetUIVertexStream(from); float u = ScopeGraphic.Radius; var dark = M.Dark;
            Around(u * 0.0110f, 12, null, 0.040f); Around(u * 0.0035f, 8, dark, 0.34f); Around(u * 0.0065f, 8, dark, 0.11f); Around(u * 0.0060f, 8, null, 0.05f); to.AddRange(from); vh.Clear(); vh.AddUIVertexTriangleStream(to);
        }
        static void Around(float r, int n, float[] c, float a)
        {
            for (int i = 0; i < n; i++) { float t = i * 2f * Mathf.PI / n, x = r * Mathf.Cos(t), y = r * Mathf.Sin(t); foreach (var q in from) { var v = q; v.position.x += x; v.position.y += y; var k = v.color; if (c != null) { k.r = (byte)(c[0] * 255f); k.g = (byte)(c[1] * 255f); k.b = (byte)(c[2] * 255f); } k.a = (byte)(k.a * a); v.color = k; to.Add(v); } }
        }
    }

    // The world's picture on a slightly curved tube, green and a little darker. On the camera of the sight; everything drawn over it stays straight, and so does the aim.
    internal sealed class TubePicture : MonoBehaviour
    {
        static Material m; static bool failed; internal float Strength; const int N = 24;
        internal static void Set(Camera c, float strength)
        {
            if (strength <= 0f || failed) { var old = c.GetComponent<TubePicture>(); if (old != null) old.enabled = false; return; }
            var t = c.GetComponent<TubePicture>() ?? c.gameObject.AddComponent<TubePicture>(); t.Strength = strength; if (!t.enabled) t.enabled = true;
        }
        void OnRenderImage(RenderTexture from, RenderTexture to)
        {
            if (failed) { Graphics.Blit(from, to); return; }
            try
            {
                if (m == null) { var s = Shader.Find("Hidden/BlitCopy"); if (s == null) throw new Exception("no Hidden/BlitCopy"); m = new Material(s) { hideFlags = HideFlags.HideAndDontSave }; }
                from.filterMode = FilterMode.Bilinear; m.mainTexture = from; float k = Mathf.Min(1.5f, Strength); Color c; c.r = 1f - 0.07f * k; c.g = 1f + 0.02f * k; c.b = 1f - 0.08f * k; c.a = 1f; m.SetColor("_Color", c);
                Graphics.SetRenderTarget(to); const float sx = 16f / 9f / ScopeModel.LensHeight, sy = 1f / ScopeModel.LensHeight; GL.PushMatrix(); GL.LoadOrtho(); m.SetPass(0); GL.Begin(GL.QUADS);
                for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) for (int q = 0; q < 4; q++)
                {
                    float x = (i + (q == 1 || q == 2 ? 1 : 0)) / (float)N, y = (j + (q > 1 ? 1 : 0)) / (float)N, f = M.Bulge((x * 2f - 1f) * sx, (y * 2f - 1f) * sy, k); GL.TexCoord2(0.5f + (x - 0.5f) * f, 0.5f + (y - 0.5f) * f); GL.Vertex3(x, y, 0f);
                }
                GL.End(); GL.PopMatrix();
            }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Sights] no tube look: " + e.Message); Graphics.Blit(from, to); }
        }
    }
}
