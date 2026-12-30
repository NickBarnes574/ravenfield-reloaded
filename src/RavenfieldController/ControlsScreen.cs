// Pause > CONTROLS (v0.67.4, board Ref 2): a reference panel to the right of the pause sidebar. Tabs INFANTRY /
// GROUND / HELICOPTER / AIRCRAFT / SQUAD (LB / RB), opening on the player's current context. On a controller the
// diagram is the pad art with a labeled card per button, from the same table as Settings > BUTTON LAYOUT and the
// in-vehicle hints (Layouts.For), so the words follow the Standard / War Thunder modes. On keyboard and mouse the
// tab lists the game's actions with the keys bound in its own options. B / Esc closes; focus returns to CONTROLS.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class ControlsScreen : KitScreen
    {
        public static readonly ControlsScreen Instance = new ControlsScreen();
        public static void Show() { if (!Instance.IsOpen) Instance.Open(); }

        protected override bool Modal => true;        // sorts above the pause canvas and owns navigation
        protected override bool HasFooter => false;   // prompts live in the panel's own footer

        const float Gap = Tokens.Space.XXL;           // panel margin from the sidebar and the screen edges
        const float Pad = Tokens.Space.XL;            // inside the panel
        const float TabBarH = 56f, FooterH = 56f, WheelH = 200f;

        RectTransform panel, tabRow, diagram, kbList, wheelCard, wheelRows;
        Text note, footNote;
        RefTab tab, opened;
        PromptDevice builtFor;
        bool built;

        protected override void Build()
        {
            // Modal screens get a full-screen scrim; here the sidebar must stay as it is, so the backdrop is clear
            // (it still takes clicks, so the pause buttons under it can't be pressed while the panel is open).
            var bd = Root.transform.Find("Backdrop");
            if (bd != null) bd.GetComponent<Image>().color = Theme.Clear;
            Kit.Fill(Body.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var p = Kit.Child("Controls Panel", Body);
            panel = (RectTransform)p.transform;
            Kit.Fill(p, Vector2.zero, Vector2.one, new Vector2(560, Gap), new Vector2(-Gap, -Gap));
            Kit.Img(p, Theme.Surface, true).raycastTarget = true; KitHousing.Round(p);

            var tr = Kit.Child("Tabs", panel);
            Kit.Fill(tr, new Vector2(0, 1), new Vector2(0.75f, 1), new Vector2(Pad, -Pad - TabBarH + 8), new Vector2(0, -Pad));
            var hl = tr.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleLeft; hl.spacing = Tokens.Space.XS + 2; hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            tabRow = (RectTransform)tr.transform;

            note = Kit.Label(panel, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight,
                new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -Pad - TabBarH + 8), new Vector2(-Pad, -Pad));

            var dg = Kit.Child("Diagram", panel);
            diagram = (RectTransform)dg.transform;

            var kl = Kit.Child("Keys", panel);
            kbList = (RectTransform)kl.transform;
            Kit.Fill(kl, Vector2.zero, Vector2.one, new Vector2(Pad + 16, Pad + FooterH), new Vector2(-Pad - 16, -Pad - TabBarH - 16));
            var grid = kl.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(560, 44); grid.spacing = new Vector2(48, Tokens.Metrics.CardGap);
            grid.startAxis = GridLayoutGroup.Axis.Vertical; grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount; grid.constraintCount = 11;

            var wc = Kit.Child("Squad Wheel", panel);
            wheelCard = (RectTransform)wc.transform;
            Kit.Fill(wc, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Pad, Pad + FooterH), new Vector2(-Pad, Pad + FooterH + WheelH));
            Kit.Img(wc, Theme.Interactive, true);
            Kit.Label(wc.transform, "SQUAD WHEEL  ·  HOLD LB", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -40), new Vector2(-Pad, -16));
            var wr = Kit.Child("Rows", wc.transform);
            Kit.Fill(wr, Vector2.zero, Vector2.one, new Vector2(Pad, 16), new Vector2(-Pad, -48));
            var wg = wr.AddComponent<GridLayoutGroup>();
            wg.cellSize = new Vector2(520, 36); wg.spacing = new Vector2(32, 4);
            wg.startAxis = GridLayoutGroup.Axis.Vertical; wg.constraint = GridLayoutGroup.Constraint.FixedRowCount; wg.constraintCount = 3;
            wheelRows = (RectTransform)wr.transform;

            var foot = Kit.Child("Footer Prompts", panel);
            Kit.Fill(foot, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(0, Pad - 8), new Vector2(-Pad, Pad - 8 + 40));
            var fl = foot.AddComponent<HorizontalLayoutGroup>();
            fl.childAlignment = TextAnchor.MiddleRight; fl.spacing = Tokens.Space.XL; fl.childControlWidth = true; fl.childControlHeight = true;
            fl.childForceExpandWidth = false; fl.childForceExpandHeight = false;
            Kit.Prompt((RectTransform)foot.transform, "LB RB", "Switch", false);
            Kit.Prompt((RectTransform)foot.transform, "B|Esc", "Close", false);
            footNote = Kit.Label(panel, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft,
                new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(Pad, Pad - 8), new Vector2(0, Pad - 8 + 40));
            built = true;
        }

        public override void OnShown()
        {
            var a = LocalPlayer.actor;
            bool alive = a != null && !a.dead, seated = alive && a.IsSeated() && a.seat.vehicle != null;
            opened = ControlsRefModel.OpenTab(alive, seated, seated && a.seat.vehicle is Airplane, seated && a.seat.vehicle is Helicopter);
            tab = opened;
            Place();
            Rebuild();
        }

        internal void TourTab(RefTab t) { if (!IsOpen) return; tab = t; Rebuild(); }   // UX-05a gameplay tour
        public override bool OnTab(int dir) { tab = ControlsRefModel.Cycle(tab, dir); Rebuild(); return true; }

        public override void Tick()
        {
            Place();
            if (Glyphs.Device != builtFor) Rebuild();
        }

        // Directly right of the pause sidebar, whatever the two canvases' scales are.
        void Place()
        {
            if (panel == null) return;
            float left = 465f;   // the pause menu's right edge, when the sidebar can't be measured
            var side = Screens.PauseSidePanel;
            if (side != null && Canvas.scaleFactor > 0f)
            {
                var c = new Vector3[4];
                side.GetWorldCorners(c);
                var cv = side.GetComponentInParent<Canvas>();
                var cam = cv != null && cv.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? cv.rootCanvas.worldCamera : null;
                left = RectTransformUtility.WorldToScreenPoint(cam, c[2]).x / Canvas.scaleFactor;
            }
            var want = new Vector2(left + Gap, Gap);
            if ((panel.offsetMin - want).sqrMagnitude > 0.25f) panel.offsetMin = want;
            // Two columns that fit the panel at any aspect ratio (16:10 is narrower than 16:9 at 1080 units).
            float w = panel.rect.width - 2 * Pad;
            if (w > 200f)
            {
                var g = kbList.GetComponent<GridLayoutGroup>();
                var cw = new Vector2(Mathf.Min(560f, (w - 32f - g.spacing.x) / 2f), 44f);
                if (g.cellSize != cw) g.cellSize = cw;
                var wg = wheelRows.GetComponent<GridLayoutGroup>();
                var ww = new Vector2(Mathf.Min(520f, (w - 2 * Pad - wg.spacing.x) / 2f), 36f);
                if (wg.cellSize != ww) wg.cellSize = ww;
            }
        }

        void Rebuild()
        {
            if (!built) return;
            builtFor = Glyphs.Device;
            bool kb = builtFor == PromptDevice.Keyboard;

            Kit.Clear(tabRow);
            Kit.Glyph(tabRow, "LB");
            for (int i = 0; i < ControlsRefModel.TabCount; i++)
            {
                var t = (RefTab)i;
                MakeTab(tabRow, ControlsRefModel.TabNames[i], t == tab, () => { tab = t; Rebuild(); });
            }
            Kit.Glyph(tabRow, "RB");
            note.text = ControlsRefModel.ContextNote(tab, opened);
            footNote.text = kb ? "Your keys, as bound in the game's options" : "";

            bool squad = tab == RefTab.Squad;
            wheelCard.gameObject.SetActive(squad && !kb);
            if (squad && !kb)
            {
                Kit.Clear(wheelRows);
                foreach (var s in ControlsRefModel.SquadWheel(Tactical.Enabled))
                    Kit.Label(wheelRows, s, TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            float bottom = Tokens.Space.XL + FooterH + (squad && !kb ? WheelH + 16 : 0);
            Kit.Fill(diagram.gameObject, Vector2.zero, Vector2.one, new Vector2(Pad + 8, bottom), new Vector2(-Pad - 8, -Pad - TabBarH - 24));

            kbList.gameObject.SetActive(kb);
            Kit.Clear(kbList);
            if (kb) foreach (var r in ControlsRefModel.Keyboard(tab)) KbRowView(r);
            UpdatePrompts();
        }

        // A header tab like Kit.Tab, but not a Selectable: LB / RB switch tabs, the mouse clicks them, and the
        // focus ring stays on CONTROLS in the sidebar (board Ref 2).
        static void MakeTab(RectTransform row, string label, bool selected, System.Action click)
        {
            var go = Kit.Child("RF Ref Tab " + label, row);
            var le = go.AddComponent<LayoutElement>();
            var img = Kit.Img(go, selected ? Theme.InteractiveSelected : Theme.Clear, true); img.raycastTarget = true;
            var t = Kit.Label(go.transform, label, TS.SectionLabel, FontStyle.Bold, selected ? Theme.TextPrimary : Theme.TextSecondary, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-14, 0));
            le.preferredWidth = t.preferredWidth + 32; le.preferredHeight = 40;
            var c = go.AddComponent<RefTabClick>(); c.action = click; c.img = img; c.selected = selected;
        }

        void KbRowView(KbRow r)
        {
            var go = Kit.Child("RF Key Row " + r.Label, kbList);
            Kit.Img(go, Theme.Interactive, true);
            Kit.Label(go.transform, r.Label, TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(0.55f, 1), new Vector2(16, 0), Vector2.zero);
            var keys = Kit.Child("Keys", go.transform);
            Kit.Fill(keys, new Vector2(0.45f, 0), Vector2.one, Vector2.zero, new Vector2(-10, 0));
            var hl = keys.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = Tokens.Space.XS + 2; hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            var codes = new List<string>();
            foreach (var spec in r.Binds) codes.Add(KeyOf(spec));
            var caps = ControlsRefModel.Keycaps(codes);
            if (caps.Count == 0)
                Kit.Label(keys.transform, "Not bound", TS.SmallStatus, FontStyle.Normal, Theme.TextDisabled, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero)
                    .gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
            // "None|<key>": a keycap on keyboard; this list is rebuilt as soon as the device changes.
            foreach (var k in caps) Kit.Prompt((RectTransform)keys.transform, "None|" + k, null, false);
        }

        // The key bound to a SteelInput bind (its other key for "Name~"), as a KeyCode name or the game's label.
        static string KeyOf(string spec)
        {
            bool alt;
            string name = ControlsRefModel.BindName(spec, out alt);
            if (name == ControlsRefModel.GunKey) return GunKit.TorchKey == KeyCode.None ? null : GunKit.TorchKey.ToString();
            try
            {
                var b = (SteelInput.KeyBinds)System.Enum.Parse(typeof(SteelInput.KeyBinds), name);
                var gd = SteelInput.GetBindingGlyph(b, alt);
                if (gd.isKeyCode) return gd.keyCode == KeyCode.None ? null : gd.keyCode.ToString();
                return string.IsNullOrEmpty(gd.label) ? null : gd.label;
            }
            catch { return null; }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) { }

        // From Plugin.OnGUI: the controller diagram, and the sidebar's CONTROLS button kept in its focused look.
        public static void DrawGui()
        {
            var s = Instance;
            if (!s.IsOpen || Kit.Top != s) return;
            KeepSidebarFocus(s.returnFocus);
            if (s.builtFor == PromptDevice.Keyboard || s.diagram == null) return;
            var r = ScreenRect(s.diagram, null);
            float k = Screen.height / 1080f;
            var om = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
            try
            {
                var d = s.tab == RefTab.Squad ? ControlsRefModel.SquadPad(Tactical.Enabled) : Layouts.For((Layouts.Ctx)ControlsRefModel.LayoutIndex(s.tab));
                Layouts.DrawDiagram(new Rect(r.x / k, r.y / k, r.width / k, r.height / k), d, s.tab == RefTab.Squad ? 340f : 400f);
            }
            finally { GUI.matrix = om; }
        }

        static void KeepSidebarFocus(GameObject go)
        {
            if (go == null || !go.activeInHierarchy || MenuNav.CurrentFocus == go) return;
            var cv = go.GetComponentInParent<Canvas>();
            var cam = cv != null && cv.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? cv.rootCanvas.worldCamera : null;
            var r = ScreenRect((RectTransform)go.transform, cam);
            float w = Tokens.Metrics.FocusOutline;
            GUI.DrawTexture(new Rect(r.x - w, r.y - w, r.width + 2 * w, r.height + 2 * w), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                Theme.Accent, w, Tokens.Metrics.SmallRadius + w);
        }

        // GUI-space rect (top-left origin) of a RectTransform.
        static Rect ScreenRect(RectTransform rt, Camera cam)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return new Rect(a.x, Screen.height - b.y, b.x - a.x, b.y - a.y);
        }
    }

    // Click and hover for the reference tabs (no Selectable, so MenuNav never focuses them).
    internal class RefTabClick : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public System.Action action;
        public Image img;
        public bool selected;
        public void OnPointerClick(PointerEventData d) { if (d.button == PointerEventData.InputButton.Left && action != null) action(); }
        public void OnPointerEnter(PointerEventData d) { if (!selected && img != null) img.color = Theme.Interactive; }
        public void OnPointerExit(PointerEventData d) { if (!selected && img != null) img.color = Theme.Clear; }
    }
}
