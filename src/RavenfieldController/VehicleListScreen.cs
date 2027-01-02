// Your vehicles (Nick, 2 Jan 2027; look approved the same day, docs/vehicle-workbench in the project files): by type on the left, the one you are on in the middle as you built it, what it is on the right. A opens the vehicle workbench (VehicleBenchScreen) for those
// that have parts. Needs no match: the armory opens it from the main menu with its tabs, the pause menu and the squad screen without. Which vehicles: VehicleShelf in VehicleKitModel.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class VehicleListScreen : KitScreen
    {
        public static readonly VehicleListScreen Instance = new VehicleListScreen();
        const float ListW = 540f, DetailsW = 400f, Cap = 40f, ThumbW = 124f, ThumbH = 66f, HeadH = 40f;      // as the weapon list
        int cur; bool dragging, dirty; VehicleSpec seen; readonly Dictionary<GameObject, int> at = new Dictionary<GameObject, int>(); readonly GameObject[] cards = new GameObject[VehicleShelf.All.Length];
        RectTransform list; ScrollRect scroll; RawImage view; Image flat; Text name_, text, buildHead, note; KitFacts facts; RectTransform parts; GameObject edit, plain; Action<RectTransform> tabs; Func<int, bool> tabTo; bool held;

        public override bool OwnsRightStick { get { return true; } }

        // tabs, tabTo: the armory's row of tabs, and what LB and RB do there; without them it stands alone.
        public static void Show(Action<RectTransform> tabs = null, Func<int, bool> tabTo = null) { var s = Instance; s.tabs = tabs; s.tabTo = tabTo; if (!s.IsOpen) s.Open(); }

        protected override void Build()
        {
            var left = Kit.Child("RF Vehicles", Body); Kit.Fill(left, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0)); KitHousing.Round(left);
            Kit.Label(left.transform, "VEHICLES", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(Tokens.Space.L, -Cap), Vector2.zero);
            list = Kit.VScroll(left.transform, "Rows", out scroll); Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.M, Tokens.Space.M), new Vector2(-Tokens.Space.M, -Cap)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);

            float gap = Tokens.Metrics.ColumnGap; var mid = Kit.Place(Kit.Child("RF Vehicle Stage", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-(DetailsW + gap), 0)); KitHousing.Round(mid);
            view = Kit.Place(Kit.Child("Vehicle", mid.transform), Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, Tokens.Space.S), new Vector2(-Tokens.Space.S, -Tokens.Space.S)).AddComponent<RawImage>(); view.raycastTarget = false;
            flat = Kit.Place(Kit.Child("Picture", mid.transform), Vector2.zero, Vector2.one, new Vector2(Tokens.Space.XL, Tokens.Space.XL), new Vector2(-Tokens.Space.XL, -Tokens.Space.XL)).AddComponent<Image>(); flat.preserveAspect = true; flat.raycastTarget = false;

            var right = Kit.Child("RF Vehicle Facts", Body); Kit.Fill(right, new Vector2(1, 0), Vector2.one, new Vector2(-DetailsW, 0), Vector2.zero); KitHousing.Round(right);
            var col = Kit.Child("Column", right.transform); float pad = Tokens.Space.XL; Kit.Fill(col, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -Tokens.Space.L)); var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            name_ = LoadoutScreen.Para(col, TS.Heading, FontStyle.Bold, Theme.TextPrimary); text = LoadoutScreen.Para(col, TS.Secondary, FontStyle.Normal, Theme.TextSecondary); text.gameObject.AddComponent<LayoutElement>().minHeight = 62; facts = KitControls.FactRows(col.transform, 36);      // two lines, so the facts stay where they are
            buildHead = LoadoutScreen.Para(col, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary); parts = (RectTransform)Kit.Child("Parts", col.transform).transform; var pv = parts.gameObject.AddComponent<VerticalLayoutGroup>(); pv.spacing = Tokens.Space.XS; pv.childControlWidth = pv.childControlHeight = true; pv.childForceExpandHeight = false; note = LoadoutScreen.Para(col, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);

            string group = null; for (int i = 0; i < VehicleShelf.All.Length; i++)
            {
                var s = VehicleShelf.All[i]; int n = i; if (s.Group != group) { group = s.Group; var h = Kit.Child("RF Type", list); h.AddComponent<LayoutElement>().preferredHeight = HeadH; Kit.Label(h.transform, group, TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.S, Tokens.Space.XS), Vector2.zero); }
                var it = KitControls.ListItem(list, s.Spec.Name, "Standard"); cards[i] = it.gameObject; at[it.gameObject] = i; it.Button.onClick.AddListener(() => { cur = n; Edit(); });
                var art = Kit.Place(Kit.Child("Art", it.transform), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(Tokens.Space.S, -ThumbH / 2), new Vector2(Tokens.Space.S + ThumbW, ThumbH / 2)).AddComponent<Image>(); art.preserveAspect = true; art.raycastTarget = false; art.sprite = Picture(s.Spec); art.enabled = art.sprite != null;
                float x = Tokens.Space.S + ThumbW + Tokens.Space.L; foreach (var t in new[] { it.Title, it.Meta }) { var r = t.rectTransform; r.offsetMin = new Vector2(x, r.offsetMin.y); r.offsetMax = new Vector2(-Tokens.Space.L, r.offsetMax.y); } it.Title.fontStyle = FontStyle.Bold;
            }
            Kit.Button(ActionRow, "BACK", Kit.Style.Secondary, () => OnBack(), 200); plain = Kit.Button(ActionRow, "BACK TO STANDARD", Kit.Style.Secondary, Standard, 260).gameObject; edit = Kit.Button(ActionRow, "EDIT PARTS", Kit.Style.Primary, Edit, 300).gameObject;
        }
        static Sprite Picture(VehicleSpec s) { var t = Glyphs.Resource(VehicleLooks.Picture(s)); return t != null ? Kit.Sprite(t) : null; }

        VehicleShelf Here { get { return VehicleShelf.All[cur]; } }
        VehicleBuild Mine { get { return VehicleKits.BuildOf(Here.Spec.Id); } }      // null = no parts yet

        public override void OnShown()
        {
            TitleText.text = tabs != null ? "ARMORY" : "VEHICLES"; SubText.text = "Your vehicles"; Kit.Clear(TabRow); TabRow.gameObject.SetActive(tabs != null); if (tabs != null) tabs(TabRow); seen = null; dirty = true; held = true; Names(); Canvas.ForceUpdateCanvases(); Focus();
        }
        public override void OnHidden() { VehicleStage.Close(); }
        void Names() { for (int i = 0; i < cards.Length; i++) { var b = VehicleKits.BuildOf(VehicleShelf.All[i].Spec.Id); cards[i].GetComponent<KitListItem>().Meta.text = b != null ? b.Describe() : "Standard"; } }
        void Focus() { MenuNav.RequestFocus(cards[cur]); Kit.ScrollTo(scroll, (RectTransform)cards[cur].transform); }

        void Edit() { if (Mine == null) { Toast.Show("No parts for the " + Here.Spec.Name + " yet"); return; } VehicleStage.Close(); VehicleBenchScreen.Show(Here.Spec.Id, ok => { if (!IsOpen) return; seen = null; dirty = true; Names(); Focus(); }); }
        void Standard()
        {
            var b = Mine; if (b == null || b.Standard) return;
            ActionMenu.Show("Back to the standard " + Here.Spec.Name + "?", new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Keep your build", null), new KeyValuePair<string, Action>("Back to standard", () => { VehicleKits.Keep(new VehicleBuild(b.Kit)); seen = null; dirty = true; Names(); }) });
        }

        // ---------------------------------------------------------------- input
        public override bool OnTab(int dir) { return tabTo != null && tabTo(dir); }
        public override bool OnPrimary() { Edit(); return true; }
        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            VehicleStage.Stick(pad, false); if (pad.Pressed(Btn.Y)) Standard(); int way = pad.RightTrigger > .5f ? 1 : pad.LeftTrigger > .5f ? -1 : 0; if (way == 0) held = false; else if (!held) { held = true; cur = VehicleShelf.Next(cur, way); Focus(); } return false;
        }
        public override void Tick()
        {
            if (!IsOpen || VehicleBenchScreen.Instance.IsOpen) return; int i; var f = MenuNav.CurrentFocus; if (Kit.Top == this && f != null && at.TryGetValue(f, out i) && i != cur) { cur = i; dirty = true; } if (dirty) { dirty = false; Detail(); }
            if (view.enabled) { VehicleStage.Tick(view); if (Kit.Top == this && !UiInput.Typing) VehicleStage.Mouse(view, ref dragging); }
        }
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v)); var b = Mine; if (b != null) add("A", b.Kit.OnlyPaint ? "Change paint" : "Edit parts"); add("LT RT", "Type"); if (view.enabled) add("RS|Drag", "Turn"); if (b != null && !b.Standard) add("Y", "Back to standard"); if (tabs != null) add("LB RB", "Armory"); add("B", "Back");
        }

        void Detail()
        {
            var b = Mine; var s = b != null ? b.Spec : Here.Spec; if (s == seen) return; seen = s; bool real = VehicleStage.Can(s); view.enabled = real; if (real) VehicleStage.Open(view, s); else VehicleStage.Close(); flat.sprite = real ? null : Picture(s); flat.enabled = flat.sprite != null;
            name_.text = s.Name; text.text = Here.Text; facts.Set(VehicleShelf.Facts(s)); var l = b != null ? b.Changes() : new List<string>(); buildHead.text = l.Count > 0 ? "YOUR BUILD" : ""; Kit.Clear(parts); edit.SetActive(b != null); plain.SetActive(b != null && !b.Standard); if (b != null) edit.GetComponentInChildren<Text>(true).text = b.Kit.OnlyPaint ? "CHANGE PAINT" : "EDIT PARTS";
            foreach (var x in l) { var row = Kit.Child("Part", parts); row.AddComponent<LayoutElement>().preferredHeight = Tokens.Metrics.CheckIndicator + Tokens.Space.S; Icons.Place(row.transform, IconId.Check, new Vector2(0, .5f), Vector2.zero, Tokens.Metrics.CheckIndicator, Theme.Success); Kit.Label(row.transform, x, TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Metrics.CheckIndicator + Tokens.Space.M, 0), Vector2.zero); }
            note.text = b == null ? "This one has no parts to change yet." : l.Count == 0 ? b.Kit.OnlyPaint ? "Standard paint." : "All standard parts." : "";
        }
        internal void TourState(string id) { cur = Array.FindIndex(VehicleShelf.All, x => x.Spec.Id == id); dirty = true; seen = null; Names(); Focus(); }      // review pictures (tools/gun_lab)
    }

    // YOUR VEHICLES in the pause menu, after Settings and Objectives: what you choose there counts from the next one that appears.
    internal static class VehiclePause
    {
        const string Key = "Your Vehicles Button", Label = "YOUR VEHICLES"; static GameObject button;
        public static void Register() { PauseModel.RegisterExtra(new PauseExtra { Key = Key, Group = PauseModel.MainGroup, Order = 4, Icon = IconId.Car }); }
        public static void Ensure(Transform container, GameObject template)      // every frame while a pause menu exists, as the spawner's
        {
            if (container == null) return; if (button == null)
            {
                if (template == null) return; button = UnityEngine.Object.Instantiate(template, container); button.name = Key; foreach (var t in button.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.text = Label; foreach (var u in button.GetComponentsInChildren<Text>(true)) u.text = Label;
                var b = button.GetComponent<Button>(); b.onClick = new Button.ButtonClickedEvent(); b.onClick.AddListener(() => { if (Plugin.Pad != null) Plugin.Pad.Consume(Btn.A); VehicleListScreen.Show(); });      // the press that opened it must not pick a row
            }
            bool on = GunKit.On && !CoopBridge.Active; if (button.activeSelf != on) button.SetActive(on);
        }
    }
}
