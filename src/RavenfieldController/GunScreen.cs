// The customize screen for a gun with parts (Nick, 29 Dec 2026, after Metal Gear Solid 5 and the Bacon Loadout Editor).
// Opened from the equipment list on the PATRIOT (RT, E or the CUSTOMIZE button). Three tabs: PARTS (the slots, then the
// parts of one slot), PAINT and SAVED BUILDS. The gun in the middle is the real model; moving over a part shows it on the
// gun and what it changes, A or a click fits it. Everything is kept at once (GunKit.Build); the gun you hold changes the
// next time you deploy. Parts and numbers: GunKitModel.cs. Drawing: GunKit.Show.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using M = RavenfieldController.GunKitModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    // The gun on its own little stage far above the map, seen by its own camera.
    internal static class GunStage
    {
        const int Layer = MatchPreviewRig.Layer;
        const float FieldOfView = 26f;
        static readonly Vector3 Home = new Vector3(400f, 9000f, 0f);
        static GameObject root, gun; static Transform turn; static Camera cam; static RenderTexture rt; static string shown;
        static Vector3 look, lookWanted; static float far = 2f, farWanted = 2f, yaw = -28f, pitch = 8f, yawWanted = -28f, pitchWanted = 8f, zoom = 1f;

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Gun Stage"); root.transform.position = Home; shown = null; gun = null;     // a scene object: gone with the match
            turn = new GameObject("Turn").transform; turn.SetParent(root.transform, false);
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false);
            cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = FieldOfView; cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.allowHDR = false; cam.allowMSAA = true;
            Lamp(new Vector3(38f, 35f, 0f), 1.0f); Lamp(new Vector3(-15f, -120f, 0f), 0.45f);
        }
        static void Lamp(Vector3 angles, float strength)
        {
            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(cam.transform, false); l.transform.localRotation = Quaternion.Euler(angles);
            l.type = LightType.Directional; l.cullingMask = 1 << Layer; l.intensity = strength; l.shadows = LightShadows.None;
        }

        static void Put(GunBuild b)
        {
            string s = b.ToString(); if (s == shown && gun != null) return;
            if (gun != null) { gun.SetActive(false); UnityEngine.Object.Destroy(gun); }
            gun = GunKit.Show(b, turn, Layer); shown = s;
        }

        // Where to look for a slot, how close, and from which side.
        static void Aim(GunBuild b, GunSlot? slot)
        {
            float end = b.Part(GunSlot.Barrel).Length;
            switch (slot)
            {
                case GunSlot.Sight: lookWanted = new Vector3(0f, 0.045f, -0.08f); farWanted = 1.0f; yawWanted = -35f; pitchWanted = 14f; break;
                case GunSlot.Muzzle: lookWanted = new Vector3(0f, 0f, b.Reach - 0.08f); farWanted = 1.0f; yawWanted = -42f; pitchWanted = 6f; break;
                case GunSlot.Barrel: lookWanted = new Vector3(0f, 0f, end * 0.6f); farWanted = 1.4f; yawWanted = -22f; pitchWanted = 6f; break;
                case GunSlot.Under: lookWanted = new Vector3(0f, -0.06f, 0.16f); farWanted = 1.15f; yawWanted = -30f; pitchWanted = -6f; break;
                case GunSlot.Side: lookWanted = new Vector3(0f, 0f, 0.18f); farWanted = 0.95f; yawWanted = -140f; pitchWanted = 8f; break;      // on the gun's left
                case GunSlot.Magazine: lookWanted = new Vector3(0f, -0.12f, -0.05f); farWanted = 1.15f; yawWanted = -25f; pitchWanted = 4f; break;
                case GunSlot.Stock: lookWanted = new Vector3(0f, -0.04f, -0.28f); farWanted = 1.1f; yawWanted = -18f; pitchWanted = 8f; break;
                default: lookWanted = new Vector3(0f, -0.04f, (b.Reach - 0.4f) * 0.5f); farWanted = 1.75f + Mathf.Max(0f, b.Reach - 0.41f) * 1.6f; yawWanted = -28f; pitchWanted = 8f; break;
            }
        }

        public static void Open(RawImage on, GunBuild b)
        {
            Ensure(); Put(b); Aim(b, null); look = lookWanted; far = farWanted; yaw = yawWanted; pitch = pitchWanted; zoom = 1f; Size(on); cam.enabled = true;
        }
        public static void Close() { if (cam != null) cam.enabled = false; }

        public static void Set(GunBuild b, GunSlot? slot, bool turnTo) { Ensure(); Put(b); float y = yawWanted, p = pitchWanted; Aim(b, slot); if (!turnTo) { yawWanted = y; pitchWanted = p; } else zoom = 1f; }
        public static void Turn(float dx, float dy) { yawWanted += dx; pitchWanted = Mathf.Clamp(pitchWanted + dy, -70f, 80f); }
        public static void Zoom(float d) { zoom = Mathf.Clamp(zoom * Mathf.Exp(-d), 0.45f, 1.5f); }

        static void Size(RawImage on)
        {
            var r = on.rectTransform.rect; float k = on.canvas != null ? on.canvas.scaleFactor : 1f;
            int w = Mathf.Clamp((int)(r.width * k), 64, 2560), h = Mathf.Clamp((int)(r.height * k), 64, 1440);
            if (rt != null && rt.width == w && rt.height == h) { if (on.texture != rt) on.texture = rt; if (cam.targetTexture != rt) cam.targetTexture = rt; return; }
            if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); }
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.backgroundColor = Theme.Thumbnail; on.texture = rt; on.color = Color.white;
        }

        static void Pose(float d, Vector3 at, float y, float p)
        {
            turn.localRotation = Quaternion.identity;
            // Seen from the gun's right side: the muzzle points right on the screen, as in the pictures of the weapon list.
            var dir = Quaternion.Euler(p, -90f + y, 0f); cam.transform.localPosition = at - dir * Vector3.forward * d; cam.transform.localRotation = dir;
        }

        public static void Tick(RawImage on)
        {
            Ensure(); if (!cam.enabled) cam.enabled = true; Size(on);
            float k = Kit.Animations ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f) : 1f;
            look = Vector3.Lerp(look, lookWanted, k); far = Mathf.Lerp(far, farWanted * zoom, k); yaw = Mathf.Lerp(yaw, yawWanted, k); pitch = Mathf.Lerp(pitch, pitchWanted, k);
            float wide = rt.width / (float)rt.height; Pose(far * Mathf.Max(1f, 1.25f / wide), look, yaw, pitch);          // the whole gun on narrow screens too
        }

        // A side view of the whole gun for the lists, on nothing. Kept until the build changes.
        static Sprite picture; static string pictured;
        public static Sprite Picture(GunBuild b)
        {
            string s = b.ToString(); if (picture != null && pictured == s) return picture;
            if (!MatchPreviewRig.Usable) return picture;
            const int W = 768, H = 384; Ensure();
            bool was = cam.enabled; string before = shown; var target = cam.targetTexture; var pos = cam.transform.localPosition; var rot = cam.transform.localRotation; var back = cam.backgroundColor;
            var tmp = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4); var active = RenderTexture.active; bool fog = RenderSettings.fog;
            Texture2D t = null;
            try
            {
                Put(b); cam.targetTexture = tmp; cam.backgroundColor = Theme.Clear; RenderSettings.fog = false;
                float len = b.Reach + 0.42f; Pose(len / 1.9f / 2f / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad), new Vector3(0f, -0.045f, (b.Reach - 0.4f) * 0.5f), 0f, 0f);
                cam.Render(); RenderTexture.active = tmp;
                t = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Reloaded gun picture", wrapMode = TextureWrapMode.Clamp }; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(false, true);
            }
            finally
            {
                RenderSettings.fog = fog; RenderTexture.active = active; cam.targetTexture = target; cam.backgroundColor = back; cam.transform.localPosition = pos; cam.transform.localRotation = rot; cam.enabled = was;
                RenderTexture.ReleaseTemporary(tmp); if (before != null && before != s) Put(GunBuild.Parse(before));
            }
            if (picture != null) { UnityEngine.Object.Destroy(picture.texture); UnityEngine.Object.Destroy(picture); }
            pictured = s; return picture = Kit.Sprite(t);
        }
    }

    internal class GunScreen : KitScreen
    {
        public static readonly GunScreen Instance = new GunScreen();
        enum Page { Parts, Paint, Builds }
        static readonly string[] PageNames = { "PARTS", "PAINT", "SAVED BUILDS" };
        class Row { public GunSlot Slot; public GunPart Part; public string Name, Build; public bool Save, Mine; }

        const float ListW = 440f, DetailsW = 480f, Cap = 40f;      // reference pixels, as the equipment list's rail and details
        Entry entry; Action equip, changed;
        Page page; GunSlot? open; GunBuild build;
        readonly Dictionary<GameObject, Row> rows = new Dictionary<GameObject, Row>();
        RectTransform list; ScrollRect scroll; Text caption, detailName, detailText, detailNote; KitFacts facts; RawImage view; Row shown; bool dirty; bool dragging;
        List<KeyValuePair<string, string>> mine = new List<KeyValuePair<string, string>>();
        static string FilePath { get { return Path.Combine(BepInEx.Paths.ConfigPath, "RavenfieldReloaded.gun-builds.txt"); } }

        public override bool OwnsRightStick { get { return true; } }

        // done: equip the gun and close the list. changed: the list under this screen shows the new build.
        public static void Show(Entry e, Action done, Action changed)
        {
            var s = Instance; s.entry = e; s.equip = done; s.changed = changed; s.page = Page.Parts; s.open = null; s.build = GunKit.Build;
            try { s.mine = File.Exists(FilePath) ? M.ReadSaved(File.ReadAllText(FilePath)) : new List<KeyValuePair<string, string>>(); } catch (Exception x) { Plugin.Log.LogWarning("[Guns] saved builds: " + x.Message); }
            s.Open();
        }

        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap;
            var left = Kit.Child("RF Gun List", Body); Kit.Fill(left, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0)); KitHousing.Round(left);
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), Vector2.zero);
            list = Kit.VScroll(left.transform, "Rows", out scroll);
            Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);

            var mid = Kit.Child("RF Gun View", Body); Kit.Fill(mid, Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), 0)); KitHousing.Round(mid);
            var pic = Kit.Place(Kit.Child("Gun", mid.transform), Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, Tokens.Space.S), new Vector2(-Tokens.Space.S, -Tokens.Space.S));
            view = pic.AddComponent<RawImage>(); view.raycastTarget = false;

            var right = Kit.Child("RF Gun Details", Body); Kit.Fill(right, new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), Vector2.zero); KitHousing.Round(right);
            var col = Kit.Child("Column", right.transform); float pad = Tokens.Space.XL; Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            detailName = Line(col, 0, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            detailText = Line(col, 62, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            facts = KitControls.FactRows(col.transform, 36);
            detailNote = Line(col, 0, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);

            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, () => OnBack(), 200);
            Kit.Button(ActionRow, "EQUIP", Kit.Style.Primary, () => OnPrimary(), 340);
        }

        static Text Line(GameObject on, float min, int size, FontStyle style, Color c)
        {
            var t = Kit.Txt(Kit.Child("Line", on.transform), "", size, style, c, TextAnchor.UpperLeft); t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (min > 0f) t.gameObject.AddComponent<LayoutElement>().minHeight = min; return t;
        }

        public override void OnShown() { Canvas.ForceUpdateCanvases(); GunStage.Open(view, build); Rebuild(null); }
        public override void OnHidden() { GunStage.Close(); if (changed != null) changed(); }

        // ---------------------------------------------------------------- the list
        void Rebuild(Func<Row, bool> focus)
        {
            TitleText.text = "CUSTOMIZE"; SubText.text = entry.name + (page != Page.Parts ? "" : open.HasValue ? "  ·  " + M.SlotNames[(int)open.Value] : "  ·  " + M.Describe(build));
            Kit.Clear(TabRow); Kit.Glyph(TabRow, "LB");
            for (int i = 0; i < PageNames.Length; i++) { var to = (Page)i; Kit.Tab(TabRow, PageNames[i], to == page, () => Go(to)); }
            Kit.Glyph(TabRow, "RB");
            Kit.Clear(list); rows.Clear(); GameObject first = null, wanted = null, fitted = null;
            var made = new List<Row>();
            if (page == Page.Parts && !open.HasValue) { caption.text = "PARTS"; foreach (var s in M.PartSlots) made.Add(new Row { Slot = s }); }
            else if (page == Page.Builds)
            {
                caption.text = "SAVED BUILDS"; made.Add(new Row { Save = true, Name = "Save this build" });
                foreach (var k in mine) made.Add(new Row { Name = k.Key, Build = k.Value, Mine = true });
                foreach (var k in M.Ready) made.Add(new Row { Name = k.Key, Build = k.Value });
            }
            else { var s = page == Page.Paint ? GunSlot.Paint : open.Value; caption.text = M.SlotNames[(int)s].ToUpperInvariant(); foreach (var p in M.For(s)) made.Add(new Row { Slot = s, Part = p }); }
            foreach (var r in made)
            {
                var row = r; KitListItem it;
                if (r.Save) it = KitControls.ListItem(list, r.Name, null, IconId.Save);
                else if (r.Build != null) it = KitControls.ListItem(list, r.Name, r.Mine ? "Yours" : "Ready made");
                else if (r.Part != null) { it = KitControls.ListItem(list, r.Part.Name); it.Status.text = r.Part.Short; }
                else it = KitControls.ListItem(list, build.Part(r.Slot).Name, M.SlotNames[(int)r.Slot]);
                bool on = r.Part != null ? build[r.Slot] == r.Part.Id : r.Build != null && r.Build == build.ToString();
                var go = it.gameObject;
                it.Title.rectTransform.offsetMax = new Vector2(r.Part != null ? -120f : -56f, it.Title.rectTransform.offsetMax.y);      // long part names; the check and the zoom stay free
                if (on) it.Status.rectTransform.offsetMax = new Vector2(-48f, 0f);
                if (r.Part != null && r.Slot == GunSlot.Paint) Swatch(go.transform, r.Part.Id);
                Selection.Mark(go, on, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f));
                it.Button.onClick.AddListener(() => Pick(row));
                rows[go] = r; if (first == null) first = go; if (on && fitted == null) fitted = go; if (focus != null && focus(r)) wanted = go;
            }
            shown = null; dirty = true; Canvas.ForceUpdateCanvases();
            var f = wanted ?? fitted ?? first; if (Kit.Top == this && f != null) { MenuNav.RequestFocus(f); Kit.ScrollTo(scroll, (RectTransform)f.transform); }
        }

        // The colors of a paint, at the right of its row, left of the check.
        static void Swatch(Transform row, string id)
        {
            var c = GunKit.Colors(id); const float W = 28f, H = 28f;
            for (int i = 0; i < c.Length; i++) { var s = Kit.Child("Color", row); Kit.Fill(s, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-52f - W * (c.Length - i), -H / 2), new Vector2(-52f - W * (c.Length - i - 1), H / 2)); Kit.Img(s, c[i], false).raycastTarget = false; }
        }

        void Go(Page p) { if (p == page) return; page = p; open = null; GunStage.Set(build, null, true); Rebuild(null); }

        void Pick(Row r)
        {
            if (r.Save) { Save(); return; }
            if (r.Build != null) { build = GunBuild.Parse(r.Build); Keep(); Toast.Show(r.Name + " fitted"); Rebuild(x => x.Name == r.Name); return; }
            if (r.Part == null) { open = r.Slot; GunStage.Set(build, open, true); Rebuild(null); return; }
            string also = build.Also(r.Slot, r.Part.Id); build.Fit(r.Slot, r.Part.Id); Keep(); if (also.Length > 0) Toast.Show(also);
            if (page == Page.Paint) Rebuild(x => x.Part == r.Part); else CloseSlot();
        }

        void CloseSlot() { var s = open; open = null; GunStage.Set(build, null, true); Rebuild(x => s.HasValue && x.Slot == s.Value); }
        void Keep() { GunKit.Build = build; }

        void Save()
        {
            if (mine.Count >= M.MaxSaved) { Toast.Show("You already have " + M.MaxSaved + " saved builds. Delete one first"); return; }
            RenameBox.Show("Name this build", M.FreeName(mine), s =>
            {
                s = (s ?? "").Trim(); if (s.Length == 0) return;
                mine.RemoveAll(k => k.Key == s); mine.Insert(0, new KeyValuePair<string, string>(s, build.ToString())); Write(); Rebuild(x => x.Mine && x.Name == s);
            }, 24);
        }

        void More(Row r)
        {
            ActionMenu.Show(r.Name, new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Name this build", r.Name, s =>
                {
                    s = (s ?? "").Trim(); int i = mine.FindIndex(k => k.Key == r.Name); if (s.Length == 0 || i < 0) return;
                    if (s != r.Name && mine.Any(k => k.Key == s)) { Toast.Show("There is already a build called " + s); return; }
                    mine[i] = new KeyValuePair<string, string>(s, r.Build); Write(); Rebuild(x => x.Mine && x.Name == s);
                }, 24)),
                new KeyValuePair<string, Action>("Delete", () => { mine.RemoveAll(k => k.Key == r.Name); Write(); Rebuild(null); }),
            });
        }

        void Write() { try { File.WriteAllText(FilePath, M.WriteSaved(mine)); } catch (Exception e) { Toast.Show("Couldn't save your builds"); Plugin.Log.LogWarning("[Guns] saved builds: " + e.Message); } }

        // ---------------------------------------------------------------- input
        Row Focused() { Row r; var f = MenuNav.CurrentFocus; return f != null && rows.TryGetValue(f, out r) ? r : null; }

        public override bool OnBack() { if (open.HasValue) CloseSlot(); else Close(); return true; }
        public override bool OnTab(int dir) { Go((Page)(((int)page + dir + PageNames.Length) % PageNames.Length)); return true; }
        public override bool OnPrimary() { var e = equip; Close(); if (e != null) e(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            float dt = Time.unscaledDeltaTime; var s = pad.RightStick;
            if (s.sqrMagnitude > 0.01f) GunStage.Turn(-s.x * 160f * dt, -s.y * 110f * dt);
            if (pad.RightTrigger > 0.1f) GunStage.Zoom(pad.RightTrigger * 1.4f * dt); if (pad.LeftTrigger > 0.1f) GunStage.Zoom(-pad.LeftTrigger * 1.4f * dt);
            if (pad.Pressed(Btn.X)) Extra(focus);
            return false;
        }

        void Extra(GameObject focus) { Row r; if (focus != null && rows.TryGetValue(focus, out r) && r.Mine) More(r); }

        public override void Tick()
        {
            if (!IsOpen) return;
            GunStage.Tick(view);
            if (Kit.Top == this && !UiInput.Typing)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(view.rectTransform, Input.mousePosition, null);
                if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false;
                if (dragging) GunStage.Turn(Input.GetAxisRaw("Mouse X") * 6f, -Input.GetAxisRaw("Mouse Y") * 5f);
                if (over && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) GunStage.Zoom(Input.mouseScrollDelta.y * 0.12f);
                if (Input.GetKey(KeyCode.E)) GunStage.Zoom(1.4f * Time.unscaledDeltaTime); if (Input.GetKey(KeyCode.Q)) GunStage.Zoom(-1.4f * Time.unscaledDeltaTime);
            }
            var r = Focused(); if (r == null || r == shown && !dirty) return;
            shown = r; dirty = false; Detail(r);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var r = Focused();
            if (r != null) p.Add(new KeyValuePair<string, string>("A", r.Save ? "Save" : r.Build != null ? "Fit" : r.Part == null ? "Change" : page == Page.Paint ? "Paint" : "Fit"));
            if (r != null && r.Mine) p.Add(new KeyValuePair<string, string>("X", "Rename or delete"));
            p.Add(new KeyValuePair<string, string>("RS|Drag", "Turn")); p.Add(new KeyValuePair<string, string>("LT RT", "Zoom"));
            p.Add(new KeyValuePair<string, string>("Start", "Equip")); p.Add(new KeyValuePair<string, string>("B", open.HasValue ? "Back to parts" : "Back"));
        }

        // ---------------------------------------------------------------- what the focused row would do
        void Detail(Row r)
        {
            var was = build; var now = build.Copy(); string name = entry.name, text = M.Describe(build), note = "";
            if (r.Build != null) { now = GunBuild.Parse(r.Build); name = r.Name; text = M.Describe(now); }
            else if (r.Part != null) { note = build.Also(r.Slot, r.Part.Id); now.Fit(r.Slot, r.Part.Id); name = r.Part.Name; text = r.Slot == GunSlot.Paint ? "Paint for the whole gun. It changes nothing else." : r.Part.Text; }
            else if (r.Save) { name = "Save this build"; }
            else was = new GunBuild();                                                           // the slots: your gun against the plain one
            detailName.text = name; detailText.text = text;
            detailNote.text = note.Length > 0 ? note : r.Part == null && r.Build == null ? "Compared with the standard parts. Your gun changes the next time you deploy." : now.Launcher ? "The launcher is the second fire mode." : "";
            detailNote.color = note.Length > 0 ? Theme.Warning : Theme.TextSecondary;
            facts.Set(Facts(was, now));
            GunStage.Set(now, page == Page.Parts ? open : null, false);
        }

        static string Percent(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

        List<KeyValuePair<string, string>> Facts(GunBuild was, GunBuild now)
        {
            var l = new List<KeyValuePair<string, string>>(); var w = entry.prefab.GetComponent<Weapon>(); var c = w.configuration; var it = WeaponPicker.ToItem(entry, 0); var a = was.Stats(); var b = now.Stats();
            Func<string, string, string> plain = (k, v) => { l.Add(new KeyValuePair<string, string>(k, v)); return v; };
            Action<string, string, string, float> row = (k, x, y, better) =>       // better: above 0 green, below 0 amber
                plain(k, x == y ? y : Theme.Rich(Tokens.Colors.TextSecondary) + x + "  ›  </color>" + Theme.Rich(better > 0f ? Tokens.Colors.Success : better < 0f ? Tokens.Colors.Warning : Tokens.Colors.TextPrimary) + y + "</color>");
            Func<GunStats, int> rounds = s => s.Rounds > 0 ? s.Rounds : c.ammo; Func<GunStats, float> reload = s => c.reloadTime * s.Reload, raise = s => Mathf.Max(0.3f, c.unholsterTime + s.Raise);
            Func<float, string, string> num = (v, unit) => v.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + unit;
            plain("Damage", EquipmentQuery.DamageText(it)); plain("Fire rate", EquipmentQuery.FireRateText(it));
            row("Magazine", rounds(a) + " rounds", rounds(b) + " rounds", rounds(b) - rounds(a));
            row("Reload", num(reload(a), " s"), num(reload(b), " s"), reload(a) - reload(b));
            row("Zoom", M.ZoomText(a.Zoom), M.ZoomText(b.Zoom), b.Zoom[b.Zoom.Length - 1] - a.Zoom[a.Zoom.Length - 1]);
            row("Time to raise", num(raise(a), " s"), num(raise(b), " s"), raise(a) - raise(b));
            row("Recoil", Percent(a.Recoil), Percent(b.Recoil), a.Recoil - b.Recoil);
            row("Recoil lying down", Percent(a.Recoil * a.Prone), Percent(b.Recoil * b.Prone), a.Recoil * a.Prone - b.Recoil * b.Prone);
            row("Spread from the hip", Percent(a.Hip), Percent(b.Hip), a.Hip - b.Hip);
            row("Spread aiming", Percent(a.Aim), Percent(b.Aim), a.Aim - b.Aim);
            row("Shots", a.Quiet ? "Silenced" : "Loud", b.Quiet ? "Silenced" : "Loud", a.Quiet == b.Quiet ? 0f : b.Quiet ? 1f : -1f);
            return l;
        }
    }
}
