// UX-04d (0.84.0): the one save form for a new preset. Opened by Y / "+ Save current loadout" / the empty state on
// the preset manager, by "+ Save current loadout" on the deploy screen (through the manager), and by DUPLICATE.
// Left: NAME (on-screen keyboard), ICON (PresetIconPicker, cosmetic), ONLY FOR <ARMY> and DEFAULT FOR <ARMY>
// switches (hidden when the army is unknown). Right: what will be saved, slot by slot, with the real artwork.
// Nothing is written before SAVE (Start). CANCEL / B asks first when anything was changed. A name another preset
// already uses is flagged on the NAME row at once, and SAVE then asks explicitly: replace that preset (same file,
// its default / last-used pointers stay), save under a free name, or go back. Never a silent rename or overwrite.
// The choices are a PresetForm and the saved preset comes from Presets.FromForm (pure, tests/PresetTests.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class PresetSaveForm : KitScreen
    {
        public static readonly PresetSaveForm Instance = new PresetSaveForm();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;   // over the preset manager: only this form's prompts show (0.84.1)

        LoadoutPreset equipment;
        PresetForm form, start;
        string formArmyKey = "", formArmyLabel = "", armyKey = "", armyLabel = "";
        Action<LoadoutPreset> onSaved;

        const float PanelW = 1500f, FormW = 700f, SlotH = 62f, Pad = 32f;
        Text title, sub;
        KitListItem nameItem, iconItem, armyItem, defaultItem;
        Image pvIcon;
        Text pvName, pvMeta, pvSummary;
        class SlotRow { public GameObject go; public Image pic; public Text slot, name, state; }
        readonly List<SlotRow> slotRows = new List<SlotRow>();

        // heading: what is being saved; equipment: the slots to store (current loadout or the preset duplicated);
        // army: the association the availability switch offers (the player's army, or the duplicated preset's own).
        public static void Show(string heading, LoadoutPreset equipment, PresetForm initial, string armyKeyForForm, string armyLabelForForm, Action<LoadoutPreset> saved)
        {
            if (equipment == null) return;
            var e = Instance;
            e.equipment = equipment.Clone();
            e.form = initial != null ? initial.Clone() : new PresetForm();
            e.start = e.form.Clone();
            PresetStore.Army(out e.armyKey, out e.armyLabel);
            e.formArmyKey = armyKeyForForm ?? ""; e.formArmyLabel = armyLabelForForm ?? "";
            e.onSaved = saved;
            if (!e.IsOpen) e.Open();
            e.title.text = heading;
            e.Refresh();
            MenuNav.RequestFocus(e.nameItem.gameObject);
        }

        protected override void Build()
        {
            var panel = Kit.Child("Panel", Body);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = new Vector2(0.5f, 0); prt.anchorMax = new Vector2(0.5f, 1); prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, 0); prt.anchoredPosition = Vector2.zero;
            Kit.Img(panel, Theme.Background, true).raycastTarget = true;
            title = Kit.Label(panel.transform, "SAVE PRESET", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 40), new Vector2(-Pad, -Pad));
            sub = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 72), new Vector2(-Pad, -Pad - 46));
            float top = Pad + 96;

            // Left: the form rows (standard Kit list items: label, value, words beside every switch).
            var left = Kit.Child("Form", panel.transform);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), new Vector2(Pad, Pad), new Vector2(Pad + FormW, -top));
            var vl = left.AddComponent<VerticalLayoutGroup>();
            vl.spacing = Tokens.Metrics.CardGap; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            nameItem = KitControls.ListItem(left.transform, "Name", "Up to " + Presets.MaxName + " characters");
            nameItem.Button.onClick.AddListener(() => Rename());
            iconItem = KitControls.ListItem(left.transform, "Icon", "Cosmetic only: equipment and gameplay stay the same");
            iconItem.Button.onClick.AddListener(() => ChooseIcon());
            armyItem = KitControls.ListItem(left.transform, "Only for this army", "Off: listed for every army");
            armyItem.Button.onClick.AddListener(() => { form.ForArmy = !form.ForArmy; Refresh(); });
            defaultItem = KitControls.ListItem(left.transform, "Default for this army", "Goes on at the first deploy of a match when everything is available");
            defaultItem.Button.onClick.AddListener(() => { form.Default = !form.Default; Refresh(); });

            // Right: what will be saved.
            var right = Kit.Child("Preview", panel.transform);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(Pad + FormW + Tokens.Metrics.ColumnGap, Pad), new Vector2(-Pad, -top));
            KitHousing.Round(right);
            float p = Tokens.Space.XL;
            Kit.Label(right.transform, "WILL BE SAVED", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, -p - 24), new Vector2(-p, -p));
            pvIcon = Icons.Place(right.transform, TacticalIcons.CustomLoadout, new Vector2(0, 1), new Vector2(p, -p - 36 - 28), 56, Theme.TextPrimary);
            if (pvIcon != null) pvIcon.rectTransform.pivot = new Vector2(0, 0.5f);
            pvName = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p + 72, -p - 36 - 44), new Vector2(-p, -p - 36));   // 44: a Heading line is taller than 32 and would draw nothing
            KitFitLabel.Attach(pvName);
            pvMeta = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p + 72, -p - 36 - 72), new Vector2(-p, -p - 36 - 46));
            var div = Kit.Child("Divider", right.transform);
            float y = -p - 36 - 80;
            Kit.Fill(div, new Vector2(0, 1), new Vector2(1, 1), new Vector2(p, y - 1), new Vector2(-p, y));
            Kit.Img(div, Theme.Divider, false);
            var slots = Kit.Child("Slots", right.transform);
            Kit.Fill(slots, Vector2.zero, Vector2.one, new Vector2(p, p + 40), new Vector2(-p, y - Tokens.Space.S));
            var svl = slots.AddComponent<VerticalLayoutGroup>();
            svl.spacing = 0; svl.childControlWidth = true; svl.childControlHeight = true; svl.childForceExpandHeight = false; svl.childForceExpandWidth = true;
            for (int i = 0; i < LoadoutPreset.SlotCount; i++) slotRows.Add(MakeSlotRow(slots.transform));
            slotRows[Presets.Back].go.transform.SetSiblingIndex(1);      // under the primary
            pvSummary = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(p, p), new Vector2(-p, p + 32));
            pvSummary.horizontalOverflow = HorizontalWrapMode.Wrap;

            Kit.Button(ActionRow, "CANCEL", Kit.Style.Secondary, () => OnBack(), 200);
            Kit.Button(ActionRow, "SAVE", Kit.Style.Primary, () => Save(), 200);
        }

        static SlotRow MakeSlotRow(Transform parent)
        {
            var r = new SlotRow();
            r.go = Kit.Child("Slot", parent);
            r.go.AddComponent<LayoutElement>().preferredHeight = SlotH;
            r.pic = Kit.Picture(r.go.transform, new Vector2(0, 4), new Vector2(96, -4), new Vector2(0, 0), new Vector2(0, 1));
            r.slot = Kit.Label(r.go.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(0.72f, 1), new Vector2(112, 2), new Vector2(0, -4));
            r.name = Kit.Label(r.go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(0.72f, 0.5f), new Vector2(112, 4), new Vector2(0, -2));
            r.state = Kit.Label(r.go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.72f, 0), Vector2.one, Vector2.zero, Vector2.zero);
            return r;
        }

        bool ArmyKnown => formArmyKey.Length > 0;
        // A default belongs to the player's army: offered when the preset will be listed for it.
        bool DefaultOffered => armyKey.Length > 0 && (!form.ForArmy || formArmyKey == armyKey);

        void Refresh()
        {
            if (form == null) return;
            LoadoutPreset clash;
            var st = Presets.NameState(form.Name, PresetStore.All, null, out clash);
            nameItem.Status.text = form.Name.Length > 0 ? form.Name : "No name";
            nameItem.Status.color = form.Name.Length > 0 ? Theme.TextPrimary : Theme.TextSecondary;
            nameItem.Meta.text = st == PresetNameState.Duplicate ? "! \"" + clash.Name + "\" already exists. SAVE asks before replacing it."
                : st == PresetNameState.Empty ? "! Enter a name" : "Up to " + Presets.MaxName + " characters";
            nameItem.Meta.color = st == PresetNameState.Ok ? Theme.TextSecondary : Theme.Warning;

            string icon = TacticalIcons.Loadout(form.Icon);
            iconItem.Status.text = TacticalIcons.Label(icon);
            if (pvIcon != null) { var sp = Icons.Get(icon); if (sp != null) pvIcon.sprite = sp; }

            armyItem.gameObject.SetActive(ArmyKnown);
            string army = formArmyLabel.Length > 0 ? formArmyLabel : "this army";
            armyItem.Title.text = "Only for " + army;
            armyItem.Meta.text = form.ForArmy ? "On: listed under THIS ARMY for " + army : "Off: listed for every army";
            armyItem.Status.text = form.ForArmy ? "On" : "Off";
            KitControls.SetTrailingSwitch(armyItem, form.ForArmy, false);

            bool offerDefault = DefaultOffered;
            if (!offerDefault) form.Default = false;
            defaultItem.gameObject.SetActive(offerDefault);
            string mine = armyLabel.Length > 0 ? armyLabel : "this army";
            defaultItem.Title.text = "Default for " + mine;
            var cur = PresetStore.ById(PresetStore.Memory.DefaultFor(armyKey));
            defaultItem.Meta.text = form.Default ? (cur != null ? "On: replaces \"" + cur.Name + "\" as the default" : "On: goes on at the first deploy of a match")
                : (cur != null ? "Off: \"" + cur.Name + "\" stays the default" : "Off: no default preset");
            defaultItem.Status.text = form.Default ? "On" : "Off";
            KitControls.SetTrailingSwitch(defaultItem, form.Default, false);

            sub.text = "Saved in BepInEx/Reloaded/Loadouts  ·  your current loadout is not changed";
            pvName.text = (form.Name.Length > 0 ? form.Name : "No name").ToUpperInvariant();
            pvMeta.text = (form.ForArmy && ArmyKnown ? "Only for " + army : "All armies") + (form.Default ? "  ·  Default for " + mine : "");
            PreviewSlots();
        }

        void PreviewSlots()
        {
            var c = PresetStore.Check(equipment);
            bool large = c.Slots[Presets.Gear2].Weapon != null && c.Slots[Presets.Gear2].Weapon.Kind == SlotKind.LargeGear;
            int saved = 0;
            for (int i = 0; i < slotRows.Count; i++)
            {
                var r = slotRows[i]; var s = c.Slots[i]; var it = equipment.Items[i];
                bool show = equipment.Stored[i] && (i > Presets.Gear3 && i != Presets.Back || PresetStore.SlotOn(i)) && !(i == Presets.Gear3 && large);
                if (r.go.activeSelf != show) r.go.SetActive(show);
                if (!show) continue;
                saved++;
                r.slot.text = Presets.SlotTitle(i, large && i == Presets.Gear2, ExtraSlots.Three) + (s.Unavailable ? "  ·  " + s.Reason : "");
                r.slot.color = s.State == PresetSlotState.Missing ? Theme.Danger : s.Unavailable ? Theme.Warning : Theme.TextSecondary;
                r.name.text = it == null ? "Nothing" : GunKit.Called(it.Name);
                PresetsScreen.SetState(r.state, s.Unavailable ? s.State : it == null ? PresetSlotState.Empty : PresetSlotState.Ok);
                var e = s.Weapon != null ? s.Weapon.Ref as Entry : null;
                Kit.SetPicture(r.pic, e != null ? WeaponPicker.SpriteOf(e) : it == null ? WeaponPicker.NothingSprite : null);
            }
            int off = 0;
            for (int i = Presets.Grenade; i <= Presets.Binoculars; i++) if (!equipment.Stored[i]) off++;
            pvSummary.text = saved + (saved == 1 ? " slot" : " slots") + " saved" + (off > 0 ? "  ·  switched-off extra slots are not saved and keep the current item" : "");
        }

        // ---------- actions ----------
        void Rename()
        {
            RenameBox.Show("Name this preset", form.Name, name =>
            {
                form.Name = Presets.CleanName(name);
                Refresh();
                MenuNav.RequestFocus(nameItem.gameObject);
            }, Presets.MaxName);
        }

        void ChooseIcon()
        {
            PresetIconPicker.Show(form.Name, "New preset", form.Icon, icon =>
            {
                form.Icon = icon; Refresh();
                MenuNav.RequestFocus(iconItem.gameObject);
            });
        }

        internal void TourSave() => Save();   // capture tour: shows the duplicate-name question; every choice is refused while it runs

        void Save()
        {
            LoadoutPreset clash;
            var st = Presets.NameState(form.Name, PresetStore.All, null, out clash);
            if (st == PresetNameState.Empty) { Toast.Show("Name the preset first"); MenuNav.RequestFocus(nameItem.gameObject); return; }
            if (st == PresetNameState.Duplicate)
            {
                string free = Presets.UniqueName(form.Name, PresetStore.All);
                var target = clash;
                ActionMenu.Show("\"" + clash.Name + "\" already exists", "Replace overwrites that preset's equipment, icon and availability. Its file, army default and last used setting stay. This can't be undone.\n\nOr save this one as \"" + free + "\".", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Save as \"" + free + "\"", () => { form.Name = free; Commit(null); }),
                    new KeyValuePair<string, Action>("Replace \"" + clash.Name + "\"", () => Commit(target)),
                    new KeyValuePair<string, Action>("Back to the form", null),
                });
                return;
            }
            Commit(null);
        }

        void Commit(LoadoutPreset replace)
        {
            if (DeployTour.Refuse("save preset form")) return;
            var p = Presets.FromForm(equipment, form, form.ForArmy ? formArmyKey : "", formArmyLabel, PresetStore.All, replace);
            PresetStore.Save(p);
            // Only an explicit DEFAULT changes the army default (replacing the current default keeps it).
            if (form.Default) { Presets.ApplyDefault(PresetStore.Memory, armyKey, p.Id, true); PresetStore.SaveMemory(); }
            UxJourney.Note("PRESET", (replace != null ? "replace " : "save ") + p.Name);
            Toast.Show(replace != null ? "Preset replaced" : "Preset saved");
            var cb = onSaved;
            Close();
            cb?.Invoke(p);
        }

        public override bool OnBack()
        {
            if (form == null || form.SameAs(start)) { Close(); return true; }
            ActionMenu.Show("Discard this preset?", "Nothing has been saved yet.", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep editing", null),
                new KeyValuePair<string, Action>("Save", () => Save()),
                new KeyValuePair<string, Action>("Discard", () => Close()),
            });
            return true;
        }

        public override bool OnPrimary() { Save(); return true; }

        public override void Tick()
        {
            if (LoadoutUi.instance == null || !LoadoutUi.IsOpen()) Close();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            string a = focus == nameItem.gameObject ? "Rename" : focus == iconItem.gameObject ? "Choose icon"
                : focus == armyItem.gameObject || focus == defaultItem.gameObject ? "Toggle" : "Select";
            p.Add(new KeyValuePair<string, string>("A", a));
            p.Add(new KeyValuePair<string, string>("Start", "Save"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
