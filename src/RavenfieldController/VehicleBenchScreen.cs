// The vehicle workbench (Nick, 2 Jan 2027: "a vehicle edit screen like the weapon edit screen"; look approved the same day, docs/vehicle-workbench in the project files). The weapon workbench's three tabs for a vehicle: PARTS (its places, then
// what goes there), PAINT and SAVED BUILDS. The vehicle in the middle turns; moving over a part shows it on the vehicle and what it changes, A or a click fits it. Nothing is kept until CONFIRM; Back leaves it as it was.
// Parts, rules and numbers: VehicleKitModel.cs. Opened from VehicleListScreen. Needs no match.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class VehicleBenchScreen : KitScreen
    {
        public static readonly VehicleBenchScreen Instance = new VehicleBenchScreen();
        enum Page { Parts, Paint, Builds }
        static readonly string[] PageNames = { "PARTS", "PAINT", "SAVED BUILDS" };
        class Row { public KitSlot Slot; public KitPart Part; public string Name, Build; public bool Save, Mine; }

        const float ListW = 440f, DetailsW = 480f, Cap = 40f;      // as the weapon workbench
        Action<bool> done; string before; bool confirmed; Page page; KitSlot? open; VehicleBuild build; VehicleSpec vehicle;
        readonly Dictionary<GameObject, Row> rows = new Dictionary<GameObject, Row>();
        RectTransform list; ScrollRect scroll; Text caption, detailName, detailText, detailNote; KitFacts facts; RawImage view; Row shown; bool dirty, dragging;
        List<KeyValuePair<string, string>> mine = new List<KeyValuePair<string, string>>();      // of all vehicles; the list shows this one's
        static string FilePath { get { return Path.Combine(BepInEx.Paths.ConfigPath, "RavenfieldReloaded.vehicle-builds.txt"); } }

        public override bool OwnsRightStick { get { return true; } }

        // done: called when it closes; true = the build was confirmed and kept.
        public static void Show(string vehicle, Action<bool> done)
        {
            var b = VehicleKits.BuildOf(vehicle); if (b == null) return; var s = Instance; s.build = b; s.vehicle = VehicleSpec.Of(vehicle); s.done = done; s.confirmed = false; s.page = b.Kit.OnlyPaint ? Page.Paint : Page.Parts; s.open = null; s.before = b.ToString();
            try { s.mine = File.Exists(FilePath) ? GunKitModel.ReadSaved(File.ReadAllText(FilePath)).Where(k => VehicleBuild.Parse(k.Value) != null).Select(k => new KeyValuePair<string, string>(k.Key, VehicleBuild.Parse(k.Value).ToString())).ToList() : new List<KeyValuePair<string, string>>(); } catch (Exception x) { Plugin.Log.LogWarning("[Vehicles] saved builds: " + x.Message); }
            s.Open();
        }

        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap;
            var left = Kit.Child("RF Vehicle Parts", Body); Kit.Fill(left, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0)); KitHousing.Round(left);
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), Vector2.zero);
            list = Kit.VScroll(left.transform, "Rows", out scroll); Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);

            var mid = Kit.Child("RF Vehicle View", Body); Kit.Fill(mid, Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), 0)); KitHousing.Round(mid);
            view = Kit.Place(Kit.Child("Vehicle", mid.transform), Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, Tokens.Space.S), new Vector2(-Tokens.Space.S, -Tokens.Space.S)).AddComponent<RawImage>(); view.raycastTarget = false;

            var right = Kit.Child("RF Vehicle Details", Body); Kit.Fill(right, new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), Vector2.zero); KitHousing.Round(right);
            var col = Kit.Child("Column", right.transform); float pad = Tokens.Space.XL; Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            detailName = LoadoutScreen.Para(col, TS.Heading, FontStyle.Bold, Theme.TextPrimary); detailText = LoadoutScreen.Para(col, TS.Secondary, FontStyle.Normal, Theme.TextSecondary); detailText.gameObject.AddComponent<LayoutElement>().minHeight = 62;      // two lines, so the facts stay where they are
            facts = KitControls.FactRows(col.transform, 36); detailNote = LoadoutScreen.Para(col, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);

            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, () => OnBack(), 200); Kit.Button(ActionRow, "CONFIRM", Kit.Style.Primary, () => OnPrimary(), 340);
        }

        public override void OnShown() { Canvas.ForceUpdateCanvases(); VehicleStage.Open(view, build.Spec); Rebuild(null); }
        public override void OnHidden() { VehicleStage.Close(); var d = done; done = null; if (d != null) d(confirmed); }

        // ---------------------------------------------------------------- the list
        string Called { get { return vehicle.Name; } }
        void Rebuild(Func<Row, bool> focus)
        {
            TitleText.text = "WORKBENCH"; SubText.text = Called + "  ·  " + (page == Page.Parts && open.HasValue ? VehicleKit.SlotName(open.Value) : build.Kit.Kind);
            Kit.Clear(TabRow); Kit.Glyph(TabRow, "LB"); for (int i = 0; i < PageNames.Length; i++) { var to = (Page)i; if (to == Page.Parts && build.Kit.OnlyPaint) continue; Kit.Tab(TabRow, PageNames[i], to == page, () => Go(to)); } Kit.Glyph(TabRow, "RB");
            Kit.Clear(list); rows.Clear(); GameObject first = null, wanted = null, fitted = null; var made = new List<Row>();
            if (page == Page.Parts && !open.HasValue) { caption.text = "PARTS"; foreach (var k in build.Kit.Slots) if (k.Key != KitSlot.Paint) made.Add(new Row { Slot = k.Key }); }
            else if (page == Page.Builds)
            {
                caption.text = "SAVED BUILDS"; made.Add(new Row { Save = true, Name = "Save this build" });
                foreach (var k in mine) if (VehicleBuild.Parse(k.Value).Kit == build.Kit) made.Add(new Row { Name = k.Key, Build = k.Value, Mine = true }); foreach (var k in build.Kit.Ready) made.Add(new Row { Name = k.Key, Build = k.Value });
            }
            else { var s = page == Page.Paint ? KitSlot.Paint : open.Value; caption.text = VehicleKit.SlotName(s).ToUpperInvariant(); foreach (var p in build.Kit.Parts(s)) made.Add(new Row { Slot = s, Part = p }); }
            foreach (var r in made)
            {
                var row = r; KitListItem it; bool paint = r.Part != null && r.Slot == KitSlot.Paint;
                if (r.Save) it = KitControls.ListItem(list, r.Name, null, IconId.Save); else if (r.Build != null) it = KitControls.ListItem(list, r.Name, r.Mine ? "Yours" : "Ready made");
                else if (r.Part != null) it = KitControls.ListItem(list, r.Part.Name, r.Part.Short); else it = KitControls.ListItem(list, build.Part(r.Slot).Name, VehicleKit.SlotName(r.Slot));
                bool on = r.Part != null ? build[r.Slot] == r.Part.Id : r.Build != null && r.Build == build.ToString(); var go = it.gameObject;
                float free = paint ? -150f : -56f; it.Title.rectTransform.offsetMax = new Vector2(free, it.Title.rectTransform.offsetMax.y); it.Meta.rectTransform.offsetMax = new Vector2(free, it.Meta.rectTransform.offsetMax.y); KitFitLabel.Attach(it.Meta); KitFitLabel.SetText(it.Meta, it.Meta.text);      // one line each, the check stays free
                if (paint) WorkbenchScreen.Swatch(go.transform, GunKit.VehicleColors(r.Part.Id));
                Selection.Mark(go, on, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f)); it.Button.onClick.AddListener(() => Pick(row)); rows[go] = r; if (first == null) first = go; if (on && fitted == null) fitted = go; if (focus != null && focus(r)) wanted = go;
            }
            shown = null; dirty = true; Canvas.ForceUpdateCanvases(); var f = wanted ?? fitted ?? first; if (Kit.Top == this && f != null) { MenuNav.RequestFocus(f); Kit.ScrollTo(scroll, (RectTransform)f.transform); }
        }

        void Go(Page p) { if (p == page) return; page = p; open = null; VehicleStage.Set(build.Spec, null, true); Rebuild(null); }
        void Pick(Row r)
        {
            if (r.Save) { Save(); return; } if (r.Build != null) { build = VehicleBuild.Parse(r.Build); Toast.Show(r.Name + " fitted"); Rebuild(x => x.Name == r.Name && x.Mine == r.Mine); return; }
            if (r.Part == null) { open = r.Slot; VehicleStage.Set(build.Spec, open, true); Rebuild(null); return; }
            string also = build.Fit(r.Slot, r.Part.Id); if (also.Length > 0) Toast.Show(also); if (page == Page.Paint) Rebuild(x => x.Part == r.Part); else CloseSlot();
        }
        void CloseSlot() { var s = open; open = null; VehicleStage.Set(build.Spec, null, true); Rebuild(x => s.HasValue && x.Slot == s.Value); }

        // ---------------------------------------------------------------- saved builds
        void Save()
        {
            if (mine.Count >= GunKitModel.MaxSaved) { Toast.Show("You already have " + GunKitModel.MaxSaved + " saved builds. Delete one first"); return; }
            RenameBox.Show("Name this build", GunKitModel.FreeName(mine), s => { s = (s ?? "").Trim(); if (s.Length == 0) return; mine.RemoveAll(k => k.Key == s && VehicleBuild.Parse(k.Value).Kit == build.Kit); if (mine.Any(k => k.Key == s)) { Toast.Show("Another vehicle has a build called " + s); return; } mine.Insert(0, new KeyValuePair<string, string>(s, build.ToString())); Write(); Rebuild(x => x.Mine && x.Name == s); }, 24);
        }
        void More(Row r)
        {
            ActionMenu.Show(r.Name, new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Name this build", r.Name, s =>
                {
                    s = (s ?? "").Trim(); int i = mine.FindIndex(k => k.Key == r.Name); if (s.Length == 0 || i < 0) return; if (s != r.Name && mine.Any(k => k.Key == s)) { Toast.Show("There is already a build called " + s); return; }
                    mine[i] = new KeyValuePair<string, string>(s, r.Build); Write(); Rebuild(x => x.Mine && x.Name == s);
                }, 24)),
                new KeyValuePair<string, Action>("Delete", () => { mine.RemoveAll(k => k.Key == r.Name); Write(); Rebuild(null); }),
            });
        }
        void Write() { try { File.WriteAllText(FilePath, GunKitModel.WriteSaved(mine)); } catch (Exception e) { Toast.Show("Couldn't save your builds"); Plugin.Log.LogWarning("[Vehicles] saved builds: " + e.Message); } }

        // ---------------------------------------------------------------- input
        Row Focused() { Row r; var f = MenuNav.CurrentFocus; return f != null && rows.TryGetValue(f, out r) ? r : null; }
        public override bool OnBack()
        {
            if (open.HasValue) { CloseSlot(); return true; } if (build.ToString() == before) { Close(); return true; }
            ActionMenu.Show("Keep your changes?", new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Keep them", () => OnPrimary()), new KeyValuePair<string, Action>("Leave without changes", Close) }); return true;
        }
        public override bool OnTab(int dir) { int to = (int)page; do to = (to + dir + PageNames.Length) % PageNames.Length; while (to == 0 && build.Kit.OnlyPaint); Go((Page)to); return true; }
        public override bool OnPrimary() { confirmed = true; VehicleKits.Keep(build); Close(); return true; }
        public override bool OnInput(Gamepad pad, GameObject focus) { VehicleStage.Stick(pad); Row r; if (pad.Pressed(Btn.X) && focus != null && rows.TryGetValue(focus, out r) && r.Mine) More(r); return false; }

        public override void Tick()
        {
            if (!IsOpen) return; VehicleStage.Tick(view); if (Kit.Top == this && !UiInput.Typing) VehicleStage.Mouse(view, ref dragging);
            var r = Focused(); if (r == null || r == shown && !dirty) return; shown = r; dirty = false; Detail(r);
        }
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var r = Focused(); Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v)); if (r != null) add("A", r.Save ? "Save" : r.Build != null ? "Fit" : r.Part == null ? "Change part" : page == Page.Paint ? "Paint" : "Fit"); if (r != null && r.Mine) add("X", "Rename or delete");
            add("RS|Drag", "Turn"); add("LT RT", "Zoom"); add("Start", "Confirm"); add("B", open.HasValue ? "All parts" : "Back");
        }

        // ---------------------------------------------------------------- what the focused row would do
        void Detail(Row r)
        {
            var was = build; var now = build.Copy(); string name = Called, text = build.Describe(), note = "";
            if (r.Build != null) { now = VehicleBuild.Parse(r.Build); name = r.Name; var l = now.Changes(); text = l.Count == 0 ? "All standard parts." : string.Join(", ", l.ToArray()); }
            else if (r.Part != null) { note = now.Fit(r.Slot, r.Part.Id); name = r.Part.Name; text = r.Slot == KitSlot.Paint ? "Paint for the whole " + build.Kit.Word + ". It changes nothing else." : r.Part.Text; }
            else if (r.Save) name = "Save this build"; else was = new VehicleBuild(build.Kit);      // the places: your build against the standard one
            bool whole = r.Part == null; detailName.text = name; detailText.text = text; detailNote.text = note.Length > 0 ? note : whole && r.Build == null ? "Compared with the standard parts. Your side gets it like this from the next one that comes." : ""; detailNote.color = note.Length > 0 ? Theme.Warning : Theme.TextSecondary;
            facts.Set(VehicleBuild.Compare(was, now, whole).Select(f => new KeyValuePair<string, string>(f.Name, LoadoutScreen.Shift(f.Was == f.Now ? null : VehicleBuild.Bare(f.Was, f.Now), f.Now, f.Better))).ToList()); VehicleStage.Set(now.Spec, page == Page.Parts ? open : null, false);
        }

        // ---------------------------------------------------------------- review pictures (tools/gun_lab)
        internal void TourState(string state, string with) { if (with != null) build = VehicleBuild.Parse(with); page = state == "paint" ? Page.Paint : state == "builds" ? Page.Builds : Page.Parts; open = state == "roof" ? KitSlot.Roof : state == "bed" ? KitSlot.Bed : (KitSlot?)null; VehicleStage.Set(build.Spec, open, true); Rebuild(null); }
    }

    // The stage the vehicle stands on, far above the map, with its own light. Only its own pieces stand there (VehicleFigure), so it works in the menus too.
    internal static class VehicleStage
    {
        const int Layer = MatchPreviewRig.Layer; const float FieldOfView = 30f, OnStage = .95f; static readonly Vector3 Home = new Vector3(2000f, 9000f, 0f);
        static GameObject root, figure; static Camera cam; static RenderTexture rt; static string shown; static VehicleSpec spec;
        static Vector3 look, lookWanted; static float half, halfWanted, yaw, yawWanted, pitch, pitchWanted, zoom = 1f; static bool whole;

        static void Ensure()
        {
            if (root != null) return; root = new GameObject("RF Vehicle Stage"); root.transform.position = Home; shown = null; figure = null;      // a scene object: gone with the scene
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false); cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = StageLight.Backdrop; cam.fieldOfView = FieldOfView; cam.nearClipPlane = .2f; cam.farClipPlane = 80f; cam.allowHDR = false; cam.allowMSAA = true;
            cam.gameObject.AddComponent<StageLight>().Studio(OnStage);
        }
        internal static bool Can(VehicleSpec s) { return s.Car && !s.Sled && !s.Boat && s.Axles != null && s.MainGun == null; }      // the others show their picture

        static void Put(VehicleSpec s)
        {
            if (shown == s.Key && figure != null) return; spec = s; shown = s.Key; if (figure != null) { figure.SetActive(false); UnityEngine.Object.Destroy(figure); } figure = VehicleFigure.Make(s, root.transform, Layer);
        }
        // Where to look for a place, how much of it, and from which side: degrees from straight ahead of it to its right.
        static void Aim(KitSlot? slot)
        {
            whole = slot == null; bool truck = spec.Id == "lmtv"; Action<float, float, float, float, float, float> at = (x, y, z, h, yw, p) => { lookWanted = new Vector3(x, y, z); halfWanted = h; yawWanted = yw; pitchWanted = p; };
            if (spec.Bike != null)
            {
                bool side = !spec.Bike.Leans; float x = side ? .45f : 0f;
                switch (slot)
                {
                    case KitSlot.Sidecar: at(side ? .7f : 0f, .7f, 0f, 1.1f, 52f, 16f); break; case KitSlot.Rack: at(0f, .9f, -.6f, .8f, -130f, 18f); break; case KitSlot.Exhaust: at(.1f, .75f, -.4f, .75f, side ? 155f : 118f, 12f); break;
                    case KitSlot.Front: at(0f, .85f, .4f, .8f, -34f, 10f); break; case KitSlot.Bags: at(0f, .7f, -.7f, .75f, -125f, 12f); break; case KitSlot.Launcher: at(-.15f, .8f, -.6f, .8f, -95f, 10f); break; default: at(x, .65f, 0f, side ? 1.25f : 1f, 44f, 12f); break;
                }
                return;
            }
            switch (slot)
            {
                case KitSlot.Roof: case KitSlot.Cover: at(0f, 2.1f, -.1f, 1.15f, 48f, 12f); break; case KitSlot.Sides: at(0f, 1.1f, -.1f, 1.6f, 78f, 8f); break; case KitSlot.Snorkel: at(.9f, 1.5f, .9f, 1.1f, 60f, 10f); break; case KitSlot.Back: at(-.2f, 1f, -2.3f, 1.4f, 152f, 10f); break;
                case KitSlot.Rack: case KitSlot.Load: at(0f, 1.9f, -1.1f, 1.7f, 130f, 22f); break; case KitSlot.Bed: at(0f, 1.9f, -1.2f, 2.5f, 128f, 26f); break; case KitSlot.Ring: at(.3f, 3f, 2f, 1.4f, 50f, 14f); break; case KitSlot.CabRack: at(0f, 3f, 2.1f, 1.6f, 55f, 20f); break;
                case KitSlot.Front: if (truck) at(0f, 1.3f, 3.2f, 1.7f, 32f, 8f); else at(0f, .9f, 2.1f, 1.25f, 30f, 10f); break; case KitSlot.Lights: if (truck) at(0f, 2.8f, 2.8f, 1.4f, 24f, 8f); else at(0f, 1.9f, .7f, 1.15f, 24f, 12f); break;
                case KitSlot.Electronics: if (truck) at(-.7f, 3.2f, 1.5f, 1.6f, -58f, 10f); else at(-.6f, 2f, -2.1f, 1.45f, -128f, 12f); break;
                default: at(0f, truck || spec.Tracked ? 1.65f : spec.RoofGunMount != null ? 1.25f : 1f, 0f, (spec.Long + spec.Wide) * .34f, 44f, 14f); break;
            }
        }
        public static void Open(RawImage on, VehicleSpec s) { Ensure(); Put(s); Aim(null); look = lookWanted; half = halfWanted; yaw = yawWanted; pitch = pitchWanted; zoom = 1f; Size(on); Pose(); cam.enabled = true; }
        public static void Close() { if (cam != null) cam.enabled = false; }
        // turnTo: turn to that place; otherwise it stays as the player turned it.
        public static void Set(VehicleSpec s, KitSlot? slot, bool turnTo) { Ensure(); Put(s); float y = yawWanted, p = pitchWanted; Aim(slot); if (!turnTo) { yawWanted = y; pitchWanted = p; } else { zoom = 1f; yaw = yawWanted + Mathf.DeltaAngle(yawWanted, yaw); } }
        public static void Turn(float dx, float dy) { yawWanted -= dx; pitchWanted = Mathf.Clamp(pitchWanted + dy, -12f, 75f); }
        public static void Zoom(float d) { zoom = Mathf.Clamp(zoom * Mathf.Exp(-d), .45f, 1.5f); }
        internal static void Stick(Gamepad pad, bool zooms = true)
        {
            float dt = Time.unscaledDeltaTime; var s = pad.RightStick; if (s.sqrMagnitude > .01f) Turn(-s.x * 160f * dt, -s.y * 90f * dt); if (!zooms) return; if (pad.RightTrigger > .1f) Zoom(pad.RightTrigger * 1.4f * dt); if (pad.LeftTrigger > .1f) Zoom(-pad.LeftTrigger * 1.4f * dt);
        }
        internal static void Mouse(RawImage view, ref bool dragging)
        {
            bool over = RectTransformUtility.RectangleContainsScreenPoint(view.rectTransform, Input.mousePosition, null); if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false;
            if (dragging) Turn(Input.GetAxisRaw("Mouse X") * 6f, -Input.GetAxisRaw("Mouse Y") * 5f); if (over && Mathf.Abs(Input.mouseScrollDelta.y) > .01f) Zoom(Input.mouseScrollDelta.y * .12f); if (Input.GetKey(KeyCode.E)) Zoom(1.4f * Time.unscaledDeltaTime); if (Input.GetKey(KeyCode.Q)) Zoom(-1.4f * Time.unscaledDeltaTime);
        }
        static void Size(RawImage on)
        {
            var r = on.rectTransform.rect; float k = on.canvas != null ? on.canvas.scaleFactor : 1f; int w = Mathf.Clamp((int)(r.width * k), 64, 2560), h = Mathf.Clamp((int)(r.height * k), 64, 1440);
            if (rt == null || rt.width != w || rt.height != h) { if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); } rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; }
            if (cam.targetTexture != rt) cam.targetTexture = rt; if (on.texture != rt) { on.texture = rt; on.color = Theme.White(); }
        }
        static void Pose()
        {
            float wide = rt != null ? rt.width / (float)rt.height : 1f, far = half * zoom / Mathf.Tan(FieldOfView * .5f * Mathf.Deg2Rad) / Mathf.Min(1.15f, wide) + half * .6f; var dir = Quaternion.Euler(pitch, 180f + yaw, 0f); cam.transform.localPosition = look - dir * Vector3.forward * far; cam.transform.localRotation = dir;      // the whole vehicle on narrow screens too
        }
        public static void Tick(RawImage on)
        {
            Ensure(); if (figure == null && spec != null) Put(spec); if (!cam.enabled) cam.enabled = true; Size(on); float k = Kit.Animations ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f) : 1f;
            look = Vector3.Lerp(look, lookWanted, k); half = Mathf.Lerp(half, halfWanted, k); yaw = Mathf.Lerp(yaw, yawWanted, k); pitch = Mathf.Lerp(pitch, pitchWanted, k); Pose();
        }
    }
}
