// UX-04 0.82.3 (Nick's 0.82.2 review): the deploy screen's PRESETS column, left of the map. The presets this army
// can use (Presets.ForDeploy), one row each: the primary weapon's picture and the name, a warning line when items are
// unavailable, and the confirmed-selection look on the preset that is equipped now. A / click applies
// (PresetsScreen.QuickApply: same confirm as the manager), X / right-click edits (PresetEditor, never applies), the
// last row saves the current loadout (the manager's save flow). View still opens the full manager (rename, delete,
// association, army default). Replaces the PRESETS button that sat in the YOUR LOADOUT caption.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Entry = WeaponManager.WeaponEntry;
using Tac = RavenfieldController.Theme.Tactical;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        class PresetRowView { public LoadoutPreset p; public Button btn; public Image pic; public Text name, note; }

        static GameObject presetPanel, presetSaveRow;
        static RectTransform presetContent;
        static NavRegion presetRegion;
        static Text presetCap, presetCount, presetEmpty;
        static readonly List<PresetRowView> presetRows = new List<PresetRowView>();
        static string presetsKey;
        static float presetsReadAt;

        const float PresetRowH = 60f;   // spec: deployment rows 58 to 64

        static void BuildPresetColumn(Transform parent, Font font)
        {
            presetPanel = Make("RF Presets Column", parent);
            AddImage(presetPanel, Tac.Panel, true);
            Kit.Round(presetPanel.GetComponent<Image>(), Kit.Radius.Panel);
            var col = presetPanel.AddComponent<VerticalLayoutGroup>();
            col.spacing = 10; col.childAlignment = TextAnchor.UpperCenter; col.padding = new RectOffset((int)PanelPad, (int)PanelPad, 10, (int)PanelPad);
            col.childControlWidth = col.childControlHeight = true; col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            presetRegion = Region(presetPanel, "PRESETS");

            var capRow = Make("CaptionRow", presetPanel.transform, false);
            capRow.AddComponent<LayoutElement>().preferredHeight = CapRowH - 8;
            var cap = Caption(capRow.transform, "PRESETS", out var g);
            if (g != null) Object.Destroy(g.gameObject);
            Stretch(cap, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            presetCap = cap.GetComponent<Text>();
            presetRegion.Caption = presetCap;
            var cnt = Make("Count", capRow.transform, false);
            Stretch((RectTransform)cnt.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            presetCount = AddText(cnt, font, "", TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleRight);

            // The rows scroll when there are more than fit (same viewport pattern as the spawn list).
            var box = Make("List", presetPanel.transform, false);
            box.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var vp = Make("Viewport", box.transform, false);
            var vrt = (RectTransform)vp.transform;
            Stretch(vrt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>();
            var vimg = vp.AddComponent<Image>(); vimg.sprite = Flat(); vimg.color = Theme.RaycastOnly;   // catches the scroll wheel
            var content = Make("Content", vp.transform, false);
            presetContent = (RectTransform)content.transform;
            presetContent.anchorMin = new Vector2(0, 1); presetContent.anchorMax = new Vector2(1, 1); presetContent.pivot = new Vector2(0.5f, 1);
            presetContent.anchoredPosition = Vector2.zero; presetContent.sizeDelta = Vector2.zero;
            var vl = content.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 8; vl.padding = new RectOffset(4, 4, 4, 4);
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = box.AddComponent<ScrollRect>();
            sr.viewport = vrt; sr.content = presetContent; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;

            var em = Make("Empty", presetPanel.transform, false);
            em.AddComponent<LayoutElement>().preferredHeight = 0f;
            presetEmpty = AddText(em, font, "", TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary, TextAnchor.UpperLeft);
            presetEmpty.horizontalOverflow = HorizontalWrapMode.Wrap;
            presetsKey = null; presetsReadAt = 0f;
        }

        static PresetRowView MakePresetRow(LoadoutPreset p, Font font)
        {
            var go = Make("RF Preset " + (p != null ? p.Name : "Save"), presetContent, false);
            var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = PresetRowH;
            var bg = go.AddComponent<Image>(); Kit.Round(bg, Kit.Radius.Control); bg.color = Tac.Card;
            var btn = go.AddComponent<Button>(); btn.targetGraphic = bg;
            var cb = btn.colors;
            cb.normalColor = cb.selectedColor = cb.highlightedColor = cb.pressedColor = cb.disabledColor = Color.white; cb.colorMultiplier = 1f; btn.colors = cb;   // focus fill set each tick
            var v = new PresetRowView { p = p, btn = btn };
            // Picture: the preset's primary weapon (what tells presets apart at a glance); "+" on the save row.
            var picGo = Make("Pic", go.transform, false);
            Place(picGo, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(64, 40));
            v.pic = picGo.AddComponent<Image>(); v.pic.preserveAspect = true; v.pic.raycastTarget = false; v.pic.color = Tac.Text;
            var nameGo = Make("Name", go.transform, false);
            Stretch((RectTransform)nameGo.transform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(84, 4), new Vector2(-14 - Tokens.Metrics.CheckIndicator - 6, -4));
            v.name = AddText(nameGo, font, "", TS.Body, FontStyle.Bold, Tac.Text, TextAnchor.MiddleLeft);
            v.name.horizontalOverflow = HorizontalWrapMode.Wrap; v.name.verticalOverflow = VerticalWrapMode.Truncate;
            v.name.resizeTextForBestFit = true; v.name.resizeTextMinSize = TS.SmallStatus; v.name.resizeTextMaxSize = TS.Body;
            var noteGo = Make("Note", go.transform, false);
            Stretch((RectTransform)noteGo.transform, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(84, 4), new Vector2(-14, 0));
            v.note = AddText(noteGo, font, "", TS.SmallStatus - 1, FontStyle.Normal, Theme.Warning, TextAnchor.UpperLeft);
            v.note.verticalOverflow = VerticalWrapMode.Truncate;
            if (p != null)
            {
                var target = p;
                btn.onClick.AddListener(() => PresetsScreen.QuickApply(target, () => presetsKey = null));
                go.AddComponent<RightClick>().OnRight = () => EditPreset(target);
                v.name.text = p.Name;
            }
            else
            {
                btn.onClick.AddListener(() => PresetsScreen.ShowAndSave());
                v.name.text = "Save current loadout";
                v.name.fontStyle = FontStyle.Normal;
                v.pic.sprite = Icons.Get(IconId.Plus);
                ((RectTransform)picGo.transform).sizeDelta = new Vector2(28, 28);
                ((RectTransform)picGo.transform).anchoredPosition = new Vector2(28, 0);
            }
            return v;
        }

        internal static void EditPreset(LoadoutPreset p) => PresetsScreen.QuickEdit(p, saved => presetsKey = null);

        // Per frame from DeployTick: rows follow the stored presets (re-read twice a second), looks follow focus.
        static void PresetColumnTick(bool show)
        {
            if (presetPanel == null) return;
            if (presetPanel.activeSelf != show) presetPanel.SetActive(show);
            if (!show) return;
            if (Time.unscaledTime >= presetsReadAt)
            {
                presetsReadAt = Time.unscaledTime + 0.5f;
                PresetStore.EnsureLoaded();
                PresetStore.Army(out string army, out _);
                var list = Presets.ForDeploy(PresetStore.All, army, PresetStore.Memory.DefaultFor(army));
                string key = army + "|" + string.Join("|", list.Select(x => x.Id + "=" + x.Name + "=" + (x.Items[0] != null ? x.Items[0].Name : "")).ToArray());
                if (key != presetsKey) { presetsKey = key; RebuildPresetRows(list); }
                foreach (var r in presetRows)
                {
                    if (r.p == null) continue;
                    var c = PresetStore.Check(r.p);
                    r.btn.gameObject.GetComponent<PresetLook>().inUse = c.InUse;
                    int n = c.UnavailableCount;
                    string note = n == 0 ? "" : n + (n == 1 ? " item unavailable" : " items unavailable");
                    if (r.note.text != note) r.note.text = note;
                    // A note line moves the name up into the top half.
                    var nrt = (RectTransform)r.name.transform;
                    var want = n == 0 ? new Vector2(0, 0) : new Vector2(0, 0.45f);
                    if (nrt.anchorMin != want) nrt.anchorMin = want;
                }
                presetCount.text = presetRows.Count(r => r.p != null).ToString();
            }
            var focus = MenuNav.CurrentFocus;
            foreach (var r in presetRows)
            {
                bool focused = focus == r.btn.gameObject;
                var look = r.btn.GetComponent<PresetLook>();
                bool inUse = look != null && look.inUse;
                // Spec 6.1.1: focus = InteractiveSelected fill (+ MenuNav's ring), equipped = green outline + check.
                Selection.Mark(r.btn.gameObject, inUse, focused ? Tac.CardSelected : Tac.Card, new Vector2(1, 0.5f), new Vector2(-14, 0));
            }
        }

        static void RebuildPresetRows(List<LoadoutPreset> list)
        {
            var was = MenuNav.CurrentFocus;
            LoadoutPreset wasP = null; bool wasSave = false;
            foreach (var r in presetRows) { if (r.btn.gameObject == was) { wasP = r.p; wasSave = r.p == null; } }
            foreach (var r in presetRows) if (r.btn != null) Object.Destroy(r.btn.gameObject);
            presetRows.Clear();
            foreach (var p in list)
            {
                var v = MakePresetRow(p, deployFont);
                v.btn.gameObject.AddComponent<PresetLook>();
                var w = p.Items[0] != null ? PresetStore.Find(p.Items[0]) : null;
                var e = w != null ? w.Ref as Entry : null;
                v.pic.sprite = e != null ? WeaponPicker.SpriteOf(e) : Icons.Get(IconId.Star);
                if (e == null) { var prt = (RectTransform)v.pic.transform; prt.sizeDelta = new Vector2(28, 28); prt.anchoredPosition = new Vector2(28, 0); }
                presetRows.Add(v);
            }
            var save = MakePresetRow(null, deployFont);
            presetRows.Add(save);
            presetSaveRow = save.btn.gameObject;
            bool none = list.Count == 0;
            presetEmpty.text = none ? "No presets yet. Save your current loadout to switch to it in one press later." : "";
            presetEmpty.GetComponent<LayoutElement>().preferredHeight = none ? 60f : 0f;
            // Keep the highlight on the same preset when the list is rebuilt under it.
            if (was != null && was.transform.IsChildOf(presetContent))
            {
                var back = wasSave ? save : presetRows.FirstOrDefault(r => r.p != null && wasP != null && r.p.Id == wasP.Id);
                MenuNav.RequestFocus((back ?? save).btn.gameObject);
            }
        }

        // Region default: the equipped preset, else the first one, else the save row.
        static GameObject PresetFocus()
        {
            if (presetRows.Count == 0) return null;
            var inUse = presetRows.FirstOrDefault(r => r.p != null && r.btn.GetComponent<PresetLook>() != null && r.btn.GetComponent<PresetLook>().inUse);
            return (inUse ?? presetRows[0]).btn.gameObject;
        }

        // The preset under the highlight (X edits it), or null (save row, other regions).
        internal static LoadoutPreset FocusedPreset()
        {
            if (!deployBuilt) return null;
            var f = MenuNav.CurrentFocus;
            foreach (var r in presetRows) if (r.p != null && r.btn != null && r.btn.gameObject == f) return r.p;
            return null;
        }

        internal static bool PresetSaveFocused => deployBuilt && presetSaveRow != null && MenuNav.CurrentFocus == presetSaveRow;

        static void PresetColumnReset()
        {
            presetPanel = presetSaveRow = null; presetContent = null; presetRegion = null;
            presetCap = presetCount = presetEmpty = null; presetRows.Clear(); presetsKey = null;
        }
    }

    // Whether a deploy PRESETS row's preset is equipped now (read twice a second, drawn every frame).
    internal class PresetLook : MonoBehaviour { public bool inUse; }

    // Right-click on a preset row edits it (the keyboard and mouse twin of X).
    internal class RightClick : MonoBehaviour, IPointerClickHandler
    {
        public System.Action OnRight;
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Right && OnRight != null) OnRight(); }
    }
}
