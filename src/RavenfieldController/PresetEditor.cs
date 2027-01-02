// Editing a saved loadout preset slot by slot (v0.50.1, Y on the presets screen). The editor works on a copy:
// nothing changes until SAVE (Start), and the current loadout is never touched. A on a slot opens the
// equipment browser (EquipmentView) listing what fits that slot; weapons this army doesn't allow are listed
// with a note, because a preset may be meant for another army. X empties a slot. B asks before discarding.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class PresetEditor : KitScreen
    {
        public static readonly PresetEditor Instance = new PresetEditor();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;   // over the preset manager: only the editor's prompts show (0.84.1)

        LoadoutPreset target, draft;
        Action<LoadoutPreset> onSaved;

        const float PanelW = 1100f, RowH = 76f, Pad = 32f;
        Text title, sub;
        GameObject nameRow; Text nameText;
        GameObject iconRow; Text iconText; Image iconImage;   // deployment refinement: cosmetic icon (PresetIconPicker)
        class Row { public GameObject go; public int slot; public Image pic; public Text label, name, state; }
        readonly List<Row> rows = new List<Row>();

        public static void Edit(LoadoutPreset p, Action<LoadoutPreset> saved)
        {
            if (p == null) return;
            var e = Instance;
            e.target = p; e.draft = p.Clone(); e.onSaved = saved;
            if (!e.IsOpen) e.Open();
            e.Refresh();
            MenuNav.RequestFocus(e.rows.FirstOrDefault(r => r.go.activeSelf)?.go ?? e.nameRow);
        }

        protected override void Build()
        {
            var panel = Kit.Child("Panel", Body);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = new Vector2(0.5f, 0); prt.anchorMax = new Vector2(0.5f, 1); prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, 0); prt.anchoredPosition = Vector2.zero;
            Kit.Img(panel, Theme.Background, true).raycastTarget = true;
            title = Kit.Label(panel.transform, "EDIT PRESET", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 40), new Vector2(-Pad, -Pad));
            sub = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 72), new Vector2(-Pad, -Pad - 46));

            var lc = Kit.Child("Rows", panel.transform);
            Kit.Fill(lc, Vector2.zero, Vector2.one, new Vector2(Pad, Pad), new Vector2(-Pad, -(Pad + 92)));
            var vl = lc.AddComponent<VerticalLayoutGroup>();
            vl.spacing = Tokens.Metrics.CardGap; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false;

            nameRow = Kit.Child("RF Preset Name", lc.transform);
            nameRow.AddComponent<LayoutElement>().preferredHeight = 64;
            Kit.MakeCard(nameRow, Theme.Interactive).onClick.AddListener(() => Rename());
            float cp = Tokens.Metrics.CardPadding;
            Kit.Label(nameRow.transform, "NAME", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0, 1), new Vector2(cp + 4, 0), new Vector2(cp + 120, 0));
            nameText = Kit.Label(nameRow.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(cp + 120, 0), new Vector2(-cp, 0));

            iconRow = Kit.Child("RF Preset Icon", lc.transform);
            iconRow.AddComponent<LayoutElement>().preferredHeight = 64;
            Kit.MakeCard(iconRow, Theme.Interactive).onClick.AddListener(() => ChooseIcon());
            Kit.Label(iconRow.transform, "ICON", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0, 1), new Vector2(cp + 4, 0), new Vector2(cp + 120, 0));
            iconImage = Icons.Place(iconRow.transform, TacticalIcons.CustomLoadout, new Vector2(0, 0.5f), new Vector2(cp + 120, 0), 40, Theme.TextPrimary);
            if (iconImage != null) iconImage.rectTransform.pivot = new Vector2(0, 0.5f);
            iconText = Kit.Label(iconRow.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(cp + 176, 0), new Vector2(-cp, 0));

            for (int i = 0; i < LoadoutPreset.SlotCount; i++)
            {
                var r = new Row { slot = i };
                r.go = Kit.Child("RF Preset Slot " + i, lc.transform);
                r.go.AddComponent<LayoutElement>().preferredHeight = RowH;
                int slot = i;
                Kit.MakeCard(r.go, Theme.Interactive).onClick.AddListener(() => PickFor(slot));
                r.go.AddComponent<KitRightClick>().action = () => Clear(slot);
                r.pic = Kit.Picture(r.go.transform, new Vector2(cp, 10), new Vector2(cp + 104, -10), new Vector2(0, 0), new Vector2(0, 1));
                r.label = Kit.Label(r.go.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.7f, 1), new Vector2(cp + 120, 2), new Vector2(0, -6));
                r.name = Kit.Label(r.go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(0.7f, 0.5f), new Vector2(cp + 120, 6), new Vector2(0, -2));
                r.state = Kit.Label(r.go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.7f, 0), Vector2.one, Vector2.zero, new Vector2(-cp, 0));
                rows.Add(r);
            }
            rows[Presets.Back].go.transform.SetSiblingIndex(rows[Presets.Primary].go.transform.GetSiblingIndex() + 1);      // under the primary

            Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => OnBack(), 200);
            Kit.Button(ActionRow, "SAVE", Kit.Style.Primary, () => Save(), 200);
        }

        bool Gear2Large()
        {
            var w = PresetStore.Find(draft.Items[Presets.Gear2]);
            return w != null && w.Kind == SlotKind.LargeGear;
        }

        void Refresh()
        {
            if (draft == null) return;
            nameText.text = draft.Name;
            string icon = TacticalIcons.Loadout(draft.Icon);
            iconText.text = TacticalIcons.Label(icon) + "  ·  cosmetic";
            if (iconImage != null) { var sp = Icons.Get(icon); if (sp != null) iconImage.sprite = sp; }
            var c = PresetStore.Check(draft);
            bool large = Gear2Large();
            int unavailable = c.UnavailableCount;
            LoadoutPreset clash;
            bool dup = Presets.NameState(draft.Name, PresetStore.All, target.Id, out clash) == PresetNameState.Duplicate;
            nameText.text = draft.Name + (dup ? "   ! name already used" : "");
            nameText.color = dup ? Theme.Warning : Theme.TextPrimary;
            sub.text = Presets.AssociationText(draft) + "  ·  " + (unavailable == 0 ? "everything available" : unavailable + " unavailable") + "  ·  your current loadout is not changed"
                + (Presets.SameContent(draft, target) ? "" : "  ·  unsaved changes");
            foreach (var r in rows)
            {
                int i = r.slot;
                bool show = (PresetStore.SlotOn(i) || draft.Stored[i] && (i == Presets.Grenade || i == Presets.Binoculars)) && !(i == Presets.Gear3 && large);
                if (r.go.activeSelf != show) r.go.SetActive(show);
                if (!show) continue;
                var s = c.Slots[i]; var it = draft.Items[i];
                r.label.text = Presets.SlotTitle(i, large && i == Presets.Gear2, ExtraSlots.Three) + (s.Unavailable ? "  ·  " + s.Reason : "");
                r.label.color = s.State == PresetSlotState.Missing ? Theme.Danger : s.Unavailable ? Theme.Warning : Theme.TextSecondary;
                r.name.text = !draft.Stored[i] ? "Not saved (keeps the current item)" : it == null ? "Nothing" : GunKit.Called(it.Name);
                r.name.color = draft.Stored[i] ? Theme.TextPrimary : Theme.TextSecondary;
                PresetsScreen.SetState(r.state, s.State == PresetSlotState.Equipped ? (it == null ? PresetSlotState.Empty : PresetSlotState.Ok) : s.State);
                var e = s.Weapon != null ? s.Weapon.Ref as Entry : null;
                Kit.SetPicture(r.pic, e != null ? WeaponPicker.SpriteOf(e) : it == null && draft.Stored[i] ? WeaponPicker.NothingSprite : null);
            }
        }

        Row FocusedRow()
        {
            var f = MenuNav.CurrentFocus;
            return rows.FirstOrDefault(r => r.go == f);
        }

        // ---------- actions ----------
        internal void TourPick(int slot) { PickFor(slot); }   // capture tour: the slot picker (B closes it, nothing saved)

        void PickFor(int slot)
        {
            var lo = LoadoutUi.instance;
            if (lo == null) return;
            WeaponSelectionUi w = slot == Presets.Primary || slot == Presets.Back ? lo.primaryWeaponSelection : slot == Presets.Secondary ? lo.secondaryWeaponSelection : lo.gearWeaponSelection;
            if (w == null) return;
            bool large = Gear2Large();
            var current = PresetStore.Find(draft.Items[slot]);
            Entry equipped = current != null ? current.Ref as Entry : null;
            var byRef = new Dictionary<Entry, PresetWeapon>();
            foreach (var pw in PresetStore.Catalog().Values) if (pw.Ref is Entry re && !byRef.ContainsKey(re)) byRef[re] = pw;
            Func<Entry, bool> accept = e =>
            {
                PresetWeapon pw;
                return byRef.TryGetValue(e, out pw) && Presets.EditorAccepts(slot, pw, large && slot != Presets.Gear2);
            };
            var items = WeaponPicker.BuildItems(w, accept, equipped, false, out var tagOrder, slot == Presets.Back);
            items[0].Equipped = draft.Stored[slot] && draft.Items[slot] == null;   // NOTHING only when the slot is empty, not missing
            string missing = draft.Items[slot] != null && current == null ? "  ·  saved: " + draft.Items[slot].Name + " (missing)" : "";
            PresetSlotBrowser.Instance.Show(Presets.SlotTitle(slot, false, ExtraSlots.Three), draft.Name + "  ·  in preset: " + (draft.Items[slot] != null ? draft.Items[slot].Name : "nothing") + missing,
                items, tagOrder, it =>
                {
                    var e = it.Ref as Entry;
                    bool isLarge = e != null && LoadoutDiag.KindOf(e) == SlotKind.LargeGear;
                    Presets.SetSlot(draft, slot, it.Nothing ? null : PresetStore.ItemOf(e), isLarge);
                    Refresh();
                    MenuNav.RequestFocus(rows[slot].go.activeSelf ? rows[slot].go : nameRow);
                });
        }

        void Clear(int slot)
        {
            if (draft.Stored[slot] && draft.Items[slot] == null) return;
            Presets.SetSlot(draft, slot, null, false);
            Refresh();
        }

        void Rename()
        {
            RenameBox.Show("Rename preset", draft.Name, name =>
            {
                name = Presets.CleanName(name);
                if (name.Length > 0) { draft.Name = name; Refresh(); }
            }, Presets.MaxName);
        }

        void ChooseIcon()
        {
            PresetIconPicker.Show(draft.Name, Presets.AssociationText(draft), draft.Icon, icon =>
            {
                draft.Icon = icon; Refresh();
                MenuNav.RequestFocus(iconRow);
            });
        }

        // UX-04d: a name another preset uses is never silently changed: SAVE asks (editing never replaces another preset).
        void Save()
        {
            LoadoutPreset clash;
            if (Presets.NameState(draft.Name, PresetStore.All, target.Id, out clash) == PresetNameState.Duplicate)
            {
                string free = Presets.UniqueName(draft.Name, PresetStore.All, target.Id);
                ActionMenu.Show("\"" + clash.Name + "\" already exists", "Two presets can't share a name. Saving never replaces another preset.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Save as \"" + free + "\"", () => { draft.Name = free; Commit(); }),
                    new KeyValuePair<string, Action>("Keep editing", () => MenuNav.RequestFocus(nameRow)),
                });
                return;
            }
            Commit();
        }

        void Commit()
        {
            if (DeployTour.Refuse("save edited preset")) return;
            target.Name = draft.Name;
            target.Icon = draft.Icon;
            for (int i = 0; i < LoadoutPreset.SlotCount; i++) { target.Items[i] = draft.Items[i]; target.Stored[i] = draft.Stored[i]; }
            PresetStore.Save(target);
            Toast.Show("Preset saved");
            var t = target; var cb = onSaved;
            Close();
            cb?.Invoke(t);
        }

        public override bool OnBack()
        {
            if (draft == null || Presets.SameContent(draft, target)) { Close(); return true; }
            ActionMenu.Show("Discard changes?", "Your changes to \"" + target.Name + "\" are not saved yet.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep editing", null),
                new KeyValuePair<string, Action>("Save", () => Save()),
                new KeyValuePair<string, Action>("Discard changes", () => Close()),
            });
            return true;
        }

        public override bool OnPrimary() { Save(); return true; }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            var r = FocusedRow();
            if (r != null && pad.Pressed(Btn.X)) Clear(r.slot);
            return false;
        }

        public override void Tick()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) Close();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var r = FocusedRow();
            p.Add(new KeyValuePair<string, string>("A", r != null ? "Change" : focus == nameRow ? "Rename" : focus == iconRow ? "Choose icon" : "Select"));
            if (r != null) p.Add(new KeyValuePair<string, string>("X", "Empty slot"));
            p.Add(new KeyValuePair<string, string>("Start", "Save"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }

    // The equipment browser for one preset slot (UX-04c: the same list browser as the loadout picker): picking
    // only changes the preset being edited, never the current loadout; weapons the army doesn't allow can be
    // picked, with a note (a preset may be meant for another army). B cancels without changing the draft.
    internal class PresetSlotBrowser : KitScreen
    {
        public static readonly PresetSlotBrowser Instance = new PresetSlotBrowser();
        internal EquipmentList view;
        Action<EquipItem> picked;
        bool ltWas;

        protected override void Build()
        {
            view = new EquipmentList(this, Body, TabRow);
            view.SubText = SubText;
            view.EquipVerb = "PUT IN PRESET";
            view.Footnote = "Changes only this preset, not your current loadout";
            view.OnPick = it => { var cb = picked; Close(); cb?.Invoke(it); };
            view.OnSecondary = it => ToggleFav(it);
            view.DetailNote = it => it.Note ?? "";
            Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => Close(), 200);
            view.EquipButton = Kit.Button(ActionRow, "PUT IN PRESET", Kit.Style.Primary, () => view.Pick(view.Current), 380);
        }

        public void Show(string title, string context, List<EquipItem> items, List<string> tagOrder, Action<EquipItem> onPick)
        {
            picked = onPick;
            if (!IsOpen) Open();
            TitleText.text = title;
            view.BaseContext = context;
            view.Load(items, tagOrder);
        }

        void ToggleFav(EquipItem it)
        {
            if (!(it.Ref is Entry e)) return;
            WeaponPicker.ToggleFavorite(e);
            view.SetFavorite(e, WeaponPicker.IsFavorite(e));
        }

        public override bool OnTab(int dir) { view.CycleTag(dir); return true; }
        public override bool OnPrimary() { var it = view.Focused() ?? view.Current; if (it != null) view.Pick(it); return true; }
        public override bool OnDirection(Vector2 d) => view.Direction(MenuNav.CurrentFocus, d);
        public override bool OnInput(Gamepad pad, GameObject focus) { return EquipInput.Handle(view, pad, ref ltWas, true); }

        public override void Tick()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) { Close(); return; }
            if (Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.Q)) view.CycleSort();
            view.Tick();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) { EquipInput.Prompts(view, p, "Put in preset", false); }
    }
}
