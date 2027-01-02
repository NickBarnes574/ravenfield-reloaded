// Your soldier, the step between the weapons and the deploy menu (Nick, 29 Dec 2026: "then you confirm your loadout, gear, color, etc.").
// Laid out like the workbench: the choices at the left, the soldier with your gun in the middle, what a choice is at the right.
// Faction and color belong to the whole team, the rest to your own soldier. Nothing is kept until you go on; Back leaves it as it
// was, and asks first. Parts: SoldierKitModel.cs. Model: SoldierKit.Stage. On a team with another skin the page starts with the factions.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SoldierScreen : KitScreen
    {
        public static readonly SoldierScreen Instance = new SoldierScreen();
        class Row { public SoldierSlot Slot; public SoldierPart Part; public bool Reset, Enemy; }
        const float ListW = 440f, DetailsW = 480f, Cap = 40f, HeadH = 36f;      // as the workbench

        SoldierBuild build, before; bool ours, changed; SoldierSlot? open; bool dirty, dragging; Row shown;      // ours: the team wears our soldiers, or a faction was picked here
        SoldierBuild foe, foeBefore; bool foeOurs, openFoe;      // the enemy's faction and color (Nick, 31 Dec 2026: "I have no way of picking the enemy faction")
        static int Enemy { get { return GameManager.PlayerTeam() == 1 ? 0 : 1; } }
        bool FoeChanged { get { return foeOurs && (SoldierKit.Team(Enemy) == null || foe.Write() != foeBefore.Write()); } }
        readonly Dictionary<GameObject, Row> rows = new Dictionary<GameObject, Row>();
        RectTransform list; ScrollRect scroll; Text caption, detailName, detailText, detailNote; RawImage view; RectTransform steps; Text next; bool forSquad;      // forSquad: opened from the squad screen, and back to it

        public override bool OwnsRightStick { get { return true; } }

        public static bool Can { get { return MatchPreviewRig.Usable && SoldierKit.Skin("eagle", "olive") != null; } }
        public static void Show() { var s = Instance; s.forSquad = SquadScreen.Instance.IsOpen; s.build = s.before = SoldierKit.Mine; s.ours = SoldierKit.Team(GameManager.PlayerTeam()) != null; s.changed = false; s.openFoe = false; s.foeOurs = SoldierKit.Team(Enemy) != null; s.foe = s.foeBefore = SoldierKit.Team(Enemy) ?? SoldierSides.DefaultOf(Enemy); s.open = s.ours ? (SoldierSlot?)null : SoldierSlot.Faction; s.Open(); }      // another skin on the team: the factions first, each one shown

        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap, s = Tokens.Space.S; LoadoutScreen.Steps(TabRow, 1); steps = TabRow;
            var left = Kit.Place(Kit.Child("RF Soldier List", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0)); KitHousing.Round(left);
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), Vector2.zero);
            list = Kit.VScroll(left.transform, "Rows", out scroll);
            Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);

            var mid = Kit.Place(Kit.Child("RF Soldier View", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), 0)); KitHousing.Round(mid);
            view = Kit.Place(Kit.Child("Soldier", mid.transform), Vector2.zero, Vector2.one, new Vector2(s, s), new Vector2(-s, -s)).AddComponent<RawImage>(); view.raycastTarget = false;

            var right = Kit.Place(Kit.Child("RF Soldier Details", Body), new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), Vector2.zero); KitHousing.Round(right);
            var col = Kit.Place(Kit.Child("Column", right.transform), Vector2.zero, Vector2.one, new Vector2(Tokens.Space.XL, Tokens.Space.XL), new Vector2(-Tokens.Space.XL, -Tokens.Space.L));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.M; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            detailName = LoadoutScreen.Para(col, TS.Heading, FontStyle.Bold, Theme.TextPrimary); detailText = LoadoutScreen.Para(col, TS.Body, FontStyle.Normal, Theme.TextSecondary); detailNote = LoadoutScreen.Para(col, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);

            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, () => OnBack(), 200); next = Kit.Button(ActionRow, "NEXT: DEPLOY", Kit.Style.Primary, () => OnPrimary(), 340).GetComponentInChildren<Text>();
            foreach (var b in ActionRow.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>();
        }

        public override void OnShown() { steps.gameObject.SetActive(!forSquad); KitFitLabel.SetText(next, forSquad ? "DONE" : "NEXT: DEPLOY"); Canvas.ForceUpdateCanvases(); SoldierStage.Open(build); Rebuild(null); }
        public override void OnHidden() { SoldierStage.Close(); }

        // ---------------------------------------------------------------- the list
        void Rebuild(Func<Row, bool> focus)
        {
            TitleText.text = "SOLDIER";
            SubText.text = !ours ? "Your team wears a soldier from another pack. Pick a faction, or go on as it is" : open.HasValue ? (openFoe ? "Enemy " + Name(open.Value).ToLowerInvariant() : Name(open.Value)) : "The look of your team and the enemy, and your own gear";
            Kit.Clear(list); rows.Clear(); GameObject first = null, wanted = null, worn = null;
            caption.text = open.HasValue ? (openFoe ? "ENEMY " : "") + Name(open.Value).ToUpperInvariant() : "YOUR TEAM";
            if (!open.HasValue)
            {
                foreach (var s in new[] { SoldierSlot.Faction, SoldierSlot.Color }) if (ours || s == SoldierSlot.Faction) Add(new Row { Slot = s }, ref first, ref wanted, ref worn, focus);
                if (ours)
                {
                    Heading("THE ENEMY");
                    foreach (var s in new[] { SoldierSlot.Faction, SoldierSlot.Color }) if (foeOurs || s == SoldierSlot.Faction) Add(new Row { Slot = s, Enemy = true }, ref first, ref wanted, ref worn, focus);
                    Heading("YOUR SOLDIER");
                    foreach (var s in build.Slots()) if (s != SoldierSlot.Faction && s != SoldierSlot.Color) Add(new Row { Slot = s }, ref first, ref wanted, ref worn, focus);
                    if (build.Write() != Plain.Write()) Add(new Row { Reset = true }, ref first, ref wanted, ref worn, focus);
                }
            }
            else foreach (var p in (openFoe ? foe : build).Parts(open.Value)) Add(new Row { Slot = open.Value, Part = p, Enemy = openFoe }, ref first, ref wanted, ref worn, focus);
            shown = null; dirty = true; Canvas.ForceUpdateCanvases();
            var f = wanted ?? worn ?? first; if (Kit.Top == this && f != null) { MenuNav.RequestFocus(f); Kit.ScrollTo(scroll, (RectTransform)f.transform); }
        }
        void Heading(string text)
        {
            var head = Kit.Child("Heading", list); var le = head.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = HeadH;
            Kit.Label(head.transform, text, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.XS, Tokens.Space.XS), Vector2.zero);
        }
        SoldierBuild Plain { get { return SoldierBuild.Of(build.Faction, build.Color); } }
        static string Name(SoldierSlot s) { return s == SoldierSlot.Pads ? "Pads" : s.ToString(); }

        void Add(Row r, ref GameObject first, ref GameObject wanted, ref GameObject worn, Func<Row, bool> focus)
        {
            var b = r.Enemy ? foe : build; bool ours = r.Enemy ? foeOurs : this.ours;
            KitListItem it = r.Reset ? KitControls.ListItem(list, "The faction's own gear", null, "rotate-ccw") : r.Part != null ? KitControls.ListItem(list, r.Part.Name) : KitControls.ListItem(list, ours ? SoldierBuild.Name(r.Slot, b[r.Slot]) : r.Enemy ? SoldierSides.Label(Enemy) : "Not chosen", Name(r.Slot));
            bool on = ours && r.Part != null && b[r.Slot] == r.Part.Key; var go = it.gameObject; string color = r.Slot != SoldierSlot.Color || r.Reset ? null : r.Part != null ? r.Part.Key : b.Color;
            it.Title.rectTransform.offsetMax = new Vector2(color != null ? -100f : -56f, it.Title.rectTransform.offsetMax.y);
            if (color != null) { var s = Kit.Place(Kit.Child("Color", go.transform), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-92, -14), new Vector2(-52, 14)); Kit.Img(s, SoldierKit.Rgb(color), true).raycastTarget = false; }      // the size of the workbench's swatch
            Selection.Mark(go, on, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f));
            it.Button.onClick.AddListener(() => Pick(r)); rows[go] = r;
            if (first == null) first = go; if (on && worn == null) worn = go; if (focus != null && focus(r)) wanted = go;
        }

        void Pick(Row r)
        {
            if (r.Reset) { build = Plain; changed = true; Toast.Show("The gear of the " + SoldierBuild.Name(SoldierSlot.Faction, build.Faction) + " faction"); Rebuild(null); return; }
            if (r.Part == null) { open = r.Slot; openFoe = r.Enemy; Rebuild(null); return; }
            if (r.Enemy) { foe = foeOurs ? foe.With(r.Slot, r.Part.Key) : SoldierBuild.Of(r.Part.Key, foe.Color); foeOurs = true; CloseSlot(); return; }
            if (!ours) { ours = changed = true; build = SoldierBuild.Of(r.Part.Key, build.Color); } else { build = build.With(r.Slot, r.Part.Key); changed = SoldierKit.Team(GameManager.PlayerTeam()) == null || build.Write() != before.Write(); }
            CloseSlot();
        }
        void CloseSlot() { var s = open; bool e = openFoe; open = null; openFoe = false; Rebuild(x => s.HasValue && !x.Reset && x.Slot == s.Value && x.Enemy == e); }

        // ---------------------------------------------------------------- input
        Row Focused() { Row r; var f = MenuNav.CurrentFocus; return f != null && rows.TryGetValue(f, out r) ? r : null; }

        public override bool OnBack()
        {
            if (open.HasValue && ours) { CloseSlot(); return true; }
            if (!changed && !FoeChanged) { Leave(); return true; }
            ActionMenu.Show("Keep your changes?", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep them", () => { Save(); Leave(); }),
                new KeyValuePair<string, Action>("Leave without changes", Leave),
            });
            return true;
        }
        void Leave() { Close(); if (!forSquad) LoadoutScreen.Show(0); }

        public override bool OnPrimary()
        {
            if (DeployTour.Refuse("confirm your soldier")) return true;
            Save(); Close(); return true;
        }

        void Save()
        {
            if (FoeChanged) SoldierKit.SetTeam(Enemy, foe.Faction, foe.Color);
            if (ours)
            {
                int team = GameManager.PlayerTeam(); var now = SoldierKit.Team(team);
                if (now == null || now.Faction != build.Faction || now.Color != build.Color) SoldierKit.SetTeam(team, build.Faction, build.Color);
                if (build.Write() == Plain.Write()) SoldierKit.Reset(); else SoldierKit.Keep(build);
            }
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            float dt = Time.unscaledDeltaTime; var s = pad.RightStick;
            if (s.sqrMagnitude > 0.01f) SoldierStage.Turn(-s.x * 160f * dt);
            if (pad.RightTrigger > 0.1f) SoldierStage.Zoom(pad.RightTrigger * 1.4f * dt); if (pad.LeftTrigger > 0.1f) SoldierStage.Zoom(-pad.LeftTrigger * 1.4f * dt);
            return false;
        }

        public override void Tick()
        {
            if (!IsOpen) return;
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Close(); return; }
            SoldierStage.Tick(view);
            if (Kit.Top == this && !UiInput.Typing)
            {
                bool over = RectTransformUtility.RectangleContainsScreenPoint(view.rectTransform, Input.mousePosition, null);
                if (Input.GetMouseButtonDown(0) && over) dragging = true; if (!Input.GetMouseButton(0)) dragging = false;
                if (dragging) SoldierStage.Turn(Input.GetAxisRaw("Mouse X") * 6f);
                if (over && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f) SoldierStage.Zoom(Input.mouseScrollDelta.y * 0.12f);
            }
            var r = Focused(); if (r == null || r == shown && !dirty) return;
            shown = r; dirty = false; Detail(r);
        }

        // The highlighted choice, worn already on the soldier in the middle.
        void Detail(Row r)
        {
            if (r.Enemy) { DetailFoe(r); return; }
            string key = r.Part != null ? r.Part.Key : build[r.Slot]; var now = r.Reset ? Plain : r.Part == null ? build : !ours ? SoldierBuild.Of(r.Part.Key, build.Color) : build.With(r.Slot, r.Part.Key);
            detailName.text = r.Reset ? "The faction's own gear" : !ours && r.Part == null ? "Faction" : SoldierBuild.Name(r.Slot, key); detailText.text = r.Reset ? "Takes off what you changed." : !ours && r.Part == null ? "Three factions, each in six colors." : SoldierBuild.Text(r.Slot, key);
            detailNote.text = r.Reset ? "" : r.Slot == SoldierSlot.Faction || r.Slot == SoldierSlot.Color ? "For everyone on your team." : "Only for you. It changes how you look, nothing else.";
            SoldierStage.Enemy = false; SoldierStage.Set(now, r.Reset || r.Part == null ? (SoldierSlot?)null : r.Slot);
        }

        void DetailFoe(Row r)
        {
            bool named = foeOurs || r.Part != null; string key = r.Part != null ? r.Part.Key : foe[r.Slot];
            detailName.text = named ? SoldierBuild.Name(r.Slot, key) : SoldierSides.Label(Enemy); detailText.text = named ? SoldierBuild.Text(r.Slot, key) : "The enemy wears this skin now. Pick a faction for our own soldiers.";
            detailNote.text = "For every enemy, in this match and the next ones.";
            if (!named) { SoldierStage.Clear(); return; }      // another pack's soldier cannot stand here
            SoldierStage.Enemy = true; SoldierStage.Set(r.Part == null ? foe : foeOurs ? foe.With(r.Slot, r.Part.Key) : SoldierBuild.Of(r.Part.Key, foe.Color), null);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var r = Focused(); if (r != null) p.Add(new KeyValuePair<string, string>("A", r.Reset ? "Take it" : r.Part == null ? "Change" : "Wear"));
            p.Add(new KeyValuePair<string, string>("RS|Drag", "Turn")); p.Add(new KeyValuePair<string, string>("LT RT", "Zoom")); p.Add(new KeyValuePair<string, string>("Start", forSquad ? "Done" : "Deploy menu")); p.Add(new KeyValuePair<string, string>("B", open.HasValue && ours ? "Back" : "Weapons"));
        }
    }

    // The soldier on a stage of his own far above the map, as GunStage.
    internal static class SoldierStage
    {
        const int Layer = MatchPreviewRig.Layer; const float FieldOfView = 26f, Tall = 2.05f, Middle = 1.05f, Facing = 24f;      // meters with room for a radio's antenna, the middle of that, degrees off straight ahead
        static readonly Vector3 Home = new Vector3(1200f, 9000f, 0f);
        static GameObject root, soldier; static Transform turn; static Camera cam; static RenderTexture rt; static string worn = "";
        static float yaw = Facing, yawWanted = Facing, zoom = 1f, height = Middle, heightWanted = Middle, far = 1f, farWanted = 1f;

        static void Ensure()
        {
            if (root != null) return;
            root = new GameObject("RF Soldier Stage"); root.transform.position = Home; soldier = null; worn = "";      // a scene object: gone with the match
            turn = new GameObject("Turn").transform; turn.SetParent(root.transform, false);
            cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false); cam.enabled = false; cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = StageLight.Backdrop; cam.fieldOfView = FieldOfView; cam.nearClipPlane = 0.05f; cam.farClipPlane = 30f; cam.allowHDR = false; cam.allowMSAA = true; cam.gameObject.AddComponent<StageLight>().Studio(0.34f);      // about the light of our own guns: more washes the painted colors out
        }

        public static void Open(SoldierBuild b, WeaponManager.WeaponEntry gun = null, GunBuild parts = null) { Ensure(); Enemy = false; carried = gun; carriedParts = parts; yaw = yawWanted = Facing; zoom = 1f; worn = ""; Set(b, null); height = heightWanted; far = farWanted; cam.enabled = true; }
        public static void Close() { if (cam != null) cam.enabled = false; Drop(); }
        public static void Clear() { Drop(); }      // the next Set fills it again
        static void Drop()
        {
            if (soldier == null) return; var f = soldier.GetComponent<MeshFilter>(); if (f != null) UnityEngine.Object.Destroy(f.sharedMesh);      // the mesh is his alone
            soldier.SetActive(false); UnityEngine.Object.Destroy(soldier); soldier = null; worn = "";
        }

        public static bool Enemy;      // the one standing here is the enemy's: on a snow map he wears other paints
        static WeaponManager.WeaponEntry carried; static GunBuild carriedParts;      // what he holds, null = your own gun
        public static void Set(SoldierBuild b, SoldierSlot? slot, WeaponManager.WeaponEntry gun, GunBuild parts) { if (gun != carried || (parts + "") != (carriedParts + "")) { carried = gun; carriedParts = parts; worn = ""; } Set(b, slot); }
        public static void Set(SoldierBuild b, SoldierSlot? slot)
        {
            Ensure(); string s = b.Write() + (Enemy ? " enemy" : "");
            if (s != worn || soldier == null)
            {
                Drop(); soldier = SoldierKit.Stage(b, Enemy); if (soldier == null) return; soldier.transform.SetParent(turn, false); worn = s;
                foreach (var t in soldier.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                SquadStage.Arm(soldier, carried ?? SquadStage.Yours, carriedParts, Layer);
            }
            bool head = slot == SoldierSlot.Headgear || slot == SoldierSlot.Eyewear; heightWanted = head ? 1.52f : slot == SoldierSlot.Vest || slot == SoldierSlot.Pack ? 1.2f : Middle; farWanted = head ? 0.38f : slot == SoldierSlot.Vest || slot == SoldierSlot.Pack ? 0.62f : 1f;
            yawWanted = slot == SoldierSlot.Pack ? 180f + Facing : yawWanted > 150f ? Facing : yawWanted;
        }
        public static void Turn(float dx) { yawWanted += dx; }
        public static void Zoom(float d) { zoom = Mathf.Clamp(zoom * Mathf.Exp(-d), 0.4f, 1.4f); }

        public static void Tick(RawImage on)
        {
            Ensure(); if (!cam.enabled) cam.enabled = true;
            var r = on.rectTransform.rect; float s = on.canvas != null ? on.canvas.scaleFactor : 1f; int w = Mathf.Clamp((int)(r.width * s), 64, 2560), h = Mathf.Clamp((int)(r.height * s), 64, 1440);
            if (rt == null || rt.width != w || rt.height != h) { if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); } rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; }
            if (cam.targetTexture != rt) cam.targetTexture = rt; if (on.texture != rt) on.texture = rt; on.color = Theme.White();
            float k = Kit.Animations ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 9f) : 1f; yaw = Mathf.Lerp(yaw, yawWanted, k); height = Mathf.Lerp(height, heightWanted, k); far = Mathf.Lerp(far, farWanted * zoom, k);
            float up = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad), away = Mathf.Max(Tall * 0.56f / up, 0.6f / (up * w / h)) * far;
            turn.localRotation = Quaternion.Euler(0f, yaw, 0f); cam.transform.localPosition = new Vector3(0f, height + 0.12f * far, away); cam.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.12f * far, -away));
        }
    }
}
