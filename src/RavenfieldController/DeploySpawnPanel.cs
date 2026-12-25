// UX-04 deployment refinement (Nick's Reloaded_Deployment_Proposal, 13 Dec): the spawn panel's fixed regions.
// SPAWN POINTS: a fixed viewport of three rows (DeployModel ListView) with an up chevron above, "N more" under it
// and a proportional thumb at its right, all only when the rows overflow (the space stays reserved either way, so
// nothing below moves). SELECTED SPAWN: name, status, a fixed 16:9 preview box (SpawnPreview: live camera or the
// placeholder), AVAILABLE VEHICLES as category icons with counts (TacticalIcons.Summarize), then the deploy button
// anchored at the panel bottom (placed in ApplyColumns). None of these are focus stops: the rows are the only
// controller targets in the panel (proposal 4).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Tac = RavenfieldController.Theme.Tactical;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        // Row and viewport metrics (reference pixels at 1080 high). Proposal: three full rows, reserved overflow space.
        const float SpawnRowH = 64f, SpawnRowGap = 8f, ChevronH = 18f, MoreH = 22f;
        const int SpawnRowsShown = 3;
        const float VehTileW = 62f, VehTileH = 58f, VehTileGap = 8f;
        const int VehTilesMax = 5;

        static ScrollRect spawnScroll;
        static GameObject chevUp, moreRow, scrollTrack, emptyNote;
        static RectTransform scrollThumb;
        static Text moreText;
        static string keepVisibleId;
        static RectTransform previewBox, previewOuter, vehRow;
        static Text vehTotal, vehNone, previewNote;
        static RawImage previewImage;
        static readonly List<GameObject> vehTiles = new List<GameObject>();
        static string vehShownFor;

        static float SpawnListBoxH => ChevronH + SpawnRowsShown * SpawnRowH + (SpawnRowsShown - 1) * SpawnRowGap + 8f + MoreH;

        // Builds the list block (into listPanel's column) and the selected block. Called from DeployBuild.
        static void BuildSpawnBlocks(Font font)
        {
            // ---- list block: chevron / viewport + thumb / "N more" ----
            var box = Make("List", listPanel.transform, false);
            listBox = (RectTransform)box.transform;
            listLE = box.AddComponent<LayoutElement>();
            listLE.minHeight = listLE.preferredHeight = SpawnListBoxH;
            chevUp = Make("Up", box.transform, false);
            Stretch((RectTransform)chevUp.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -ChevronH), Vector2.zero);
            var up = Icons.Place(chevUp.transform, IconId.ChevronDown, new Vector2(0.5f, 0.5f), Vector2.zero, ChevronH, Tac.TextSecondary);
            if (up != null) up.rectTransform.localEulerAngles = new Vector3(0, 0, 180f);   // chevron-down turned over: no chevron-up in the pinned set
            var vp = Make("Viewport", box.transform, false);
            var vrt = (RectTransform)vp.transform;
            Stretch(vrt, Vector2.zero, Vector2.one, new Vector2(0, MoreH), new Vector2(-10, -ChevronH));
            vp.AddComponent<RectMask2D>();
            var vimg = vp.AddComponent<Image>(); vimg.sprite = Flat(); vimg.color = Theme.RaycastOnly; // catches the scroll wheel
            var content = Make("Content", vp.transform, false);
            listContent = (RectTransform)content.transform;
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1);
            listContent.anchoredPosition = Vector2.zero; listContent.sizeDelta = Vector2.zero;
            var vl = content.AddComponent<VerticalLayoutGroup>();
            vl.spacing = SpawnRowGap; vl.padding = new RectOffset(4, 4, 4, 4);
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            spawnScroll = box.AddComponent<ScrollRect>();
            spawnScroll.viewport = vrt; spawnScroll.content = listContent; spawnScroll.horizontal = false; spawnScroll.vertical = true;
            spawnScroll.movementType = ScrollRect.MovementType.Clamped; spawnScroll.scrollSensitivity = SpawnRowH + SpawnRowGap;
            spawnScroll.inertia = false;
            // Proportional thumb (informational; the wheel / a drag on the list scrolls).
            scrollTrack = Make("Track", box.transform, false);
            Stretch((RectTransform)scrollTrack.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-4, MoreH + 4), new Vector2(0, -ChevronH - 4));
            Kit.Round(AddImage(scrollTrack, Theme.Track, false), Kit.Radius.Control);
            var th = Make("Thumb", scrollTrack.transform, false);
            scrollThumb = (RectTransform)th.transform;
            Stretch(scrollThumb, new Vector2(0, 0.5f), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            Kit.Round(AddImage(th, Theme.TextSecondary, false), Kit.Radius.Control);
            moreRow = Make("More", box.transform, false);
            Stretch((RectTransform)moreRow.transform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, MoreH));
            var mt = Make("Text", moreRow.transform, false);
            Stretch((RectTransform)mt.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            moreText = AddText(mt, font, "", TS.SmallStatus - 2, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleCenter);
            emptyNote = Make("Empty", box.transform, false);
            Stretch((RectTransform)emptyNote.transform, Vector2.zero, Vector2.one, new Vector2(8, MoreH), new Vector2(-8, -ChevronH));
            var en = AddText(emptyNote, font, "No friendly spawn points.\nCapture an objective to deploy there.", TS.Body - 2, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleCenter);
            en.horizontalOverflow = HorizontalWrapMode.Wrap;
            emptyNote.SetActive(false);

            // ---- selected block: fills the rest of the column above the deploy button ----
            selPanel = Make("Selected", listPanel.transform, false);
            selLE = selPanel.AddComponent<LayoutElement>();
            selLE.flexibleHeight = 1f; selLE.minHeight = 200f;
            var div = Make("Divider", selPanel.transform, false);
            Stretch((RectTransform)div.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -1), Vector2.zero);
            AddImage(div, Theme.Divider, false);
            System.Func<string, float, float, int, FontStyle, Color, Text> line = (name, top, h, size, style, c) =>
            {
                var g = Make(name, selPanel.transform, false);
                Stretch((RectTransform)g.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -(top + h)), new Vector2(-4, -top));
                var t = AddText(g, font, "", size, style, c, TextAnchor.MiddleLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                return t;
            };
            line("Caption", 12, 20, TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary).text = "SELECTED SPAWN";
            selName = line("Name", 32, 34, TS.ItemTitle + 4, FontStyle.Bold, Tac.Text);
            KitFitLabel.Attach(selName);
            selStatus = line("Status", 66, 24, TS.SmallStatus, FontStyle.Normal, Theme.Success);
            selHint = null;   // the hint line is gone: on the pad focus is the selection, a click selects

            // Preview: fixed 16:9 box under the status (sized in SpawnPanelTick from the space left).
            var pb = Make("Preview", selPanel.transform, false);
            previewBox = (RectTransform)pb.transform;
            previewBox.anchorMin = previewBox.anchorMax = previewBox.pivot = new Vector2(0.5f, 1);
            previewBox.anchoredPosition = new Vector2(0, -98);
            Kit.Round(AddImage(pb, Tac.Card, false), Kit.Radius.Control);
            pb.AddComponent<Mask>().showMaskGraphic = true;   // 0.82.11: rounded clip (RectMask2D left square corners)
            var pi = Make("Feed", pb.transform, false);
            Stretch((RectTransform)pi.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            previewImage = pi.AddComponent<RawImage>(); previewImage.raycastTarget = false; previewImage.enabled = false;
            var pn = Make("Note", pb.transform, false);
            Stretch((RectTransform)pn.transform, Vector2.zero, Vector2.one, new Vector2(8, 8), new Vector2(-8, -8));
            previewNote = AddText(pn, font, "PREVIEW UNAVAILABLE", TS.SmallStatus - 2, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleCenter);
            previewNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            // 0.82.11 (Nick: a border around the preview): a 2 px ring on top, matching the box's corners.
            var pf = Make("Frame", pb.transform, false);
            Stretch((RectTransform)pf.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var pfi = pf.AddComponent<Image>(); pfi.sprite = Kit.RingFor(pb, 2f); pfi.type = Image.Type.Sliced;
            pfi.color = Theme.Background; pfi.raycastTarget = false;   // 0.82.18 (Nick): page background, inside edge
            // 0.82.19 (Nick): a lighter 2 px ring just outside it, to separate the picture from the panel. A sibling
            // (the box clips its children), sized with the box in SpawnListTick.
            var po = Make("RF Preview Outer", selPanel.transform, false);
            previewOuter = (RectTransform)po.transform;
            previewOuter.anchorMin = previewOuter.anchorMax = previewOuter.pivot = new Vector2(0.5f, 1);
            previewOuter.anchoredPosition = previewBox.anchoredPosition + new Vector2(0, 2);
            var poi = po.AddComponent<Image>(); poi.sprite = Kit.RingFor(pb, 2f); poi.type = Image.Type.Sliced;
            poi.color = Theme.TextSecondary; poi.raycastTarget = false;

            // Vehicles: caption + total, then the tile row, anchored to the bottom of the block.
            var vc = Make("VehCaption", selPanel.transform, false);
            Stretch((RectTransform)vc.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, VehTileH + 10), new Vector2(-4, VehTileH + 32));
            selVehCap = AddText(vc, font, "AVAILABLE VEHICLES", TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleLeft);
            var vt = Make("VehTotal", selPanel.transform, false);
            Stretch((RectTransform)vt.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, VehTileH + 10), new Vector2(-4, VehTileH + 32));
            vehTotal = AddText(vt, font, "", TS.SmallStatus - 2, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleRight);
            var vr = Make("VehTiles", selPanel.transform, false);
            vehRow = (RectTransform)vr.transform;
            Stretch(vehRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 2), new Vector2(-4, VehTileH + 2));
            var vn = Make("VehNone", selPanel.transform, false);
            Stretch((RectTransform)vn.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 2), new Vector2(-4, VehTileH + 2));
            vehNone = AddText(vn, font, "No vehicles available", TS.SmallStatus - 1, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleCenter);
            vehShownFor = null;
            keepVisibleId = null;
        }

        static void SpawnBlocksReset()
        {
            spawnScroll = null; chevUp = moreRow = scrollTrack = emptyNote = null; scrollThumb = null; moreText = null; keepVisibleId = null;
            fixtureRows.Clear(); TourFixture = null;
            previewBox = previewOuter = vehRow = null; vehTotal = vehNone = previewNote = null; previewImage = null; vehTiles.Clear(); vehShownFor = null;
        }

        // Every frame: keep the focused (else selected) row in view when it changes, update chevrons / thumb / "N more"
        // from the scroll position (the wheel scrolls freely without touching the selection), size the preview.
        static void SpawnListTick(string focusId, string selectedId)
        {
            if (spawnScroll == null || listContent == null) return;
            // Counted by the rows actually shown (a capture-tour fixture adds display-only copies, TourListFixture).
            var shown = new List<GameObject>();
            foreach (Transform ch in listContent) if (ch.gameObject.activeSelf && ch.GetComponent<Button>() != null) shown.Add(ch.gameObject);
            int n = shown.Count;
            float step = SpawnRowH + SpawnRowGap;
            float pos = Mathf.Max(0f, listContent.anchoredPosition.y);
            int offset = Mathf.RoundToInt(pos / step);
            var cf = MenuNav.CurrentFocus;
            GameObject keepGo = cf != null && shown.Contains(cf) ? cf : null;
            if (keepGo == null && selectedId != null) { var sr = rows.FirstOrDefault(r => r.id == selectedId); if (sr != null && sr.btn != null) keepGo = sr.btn.gameObject; }
            string keep = keepGo != null ? keepGo.GetInstanceID().ToString() : null;
            int keepIndex = keepGo != null ? shown.IndexOf(keepGo) : -1;
            var view = ListView.Make(n, SpawnRowsShown, offset, keep != keepVisibleId ? keepIndex : -1);
            if (keep != keepVisibleId || view.Offset != offset || pos > Mathf.Max(0, n - SpawnRowsShown) * step + 1f)
            {
                keepVisibleId = keep;
                float want = view.Offset * step;
                if (Mathf.Abs(listContent.anchoredPosition.y - want) > 0.5f) { listContent.anchoredPosition = new Vector2(listContent.anchoredPosition.x, want); spawnScroll.velocity = Vector2.zero; }
            }
            bool over = view.Overflow;
            SetActive(chevUp, over && view.Up);
            SetActive(scrollTrack, over);
            SetActive(emptyNote, n == 0 && !SpecOpsDeploy);
            string more = over && view.Down ? view.Below + " more" : "";
            if (moreText != null && moreText.text != more) moreText.text = more;
            if (over && scrollThumb != null)
            {
                float a1 = 1f - view.ThumbStart, a0 = a1 - view.ThumbSize;
                if (Mathf.Abs(scrollThumb.anchorMax.y - a1) > 0.001f || Mathf.Abs(scrollThumb.anchorMin.y - a0) > 0.001f)
                { scrollThumb.anchorMin = new Vector2(0, a0); scrollThumb.anchorMax = new Vector2(1, a1); }
            }
            // Preview (Nick 13 Dec): a wide picture across the whole width of the block, as tall as the space between the
            // status line and the vehicles allows (capped at 16:9); it never pushes the vehicles down.
            if (previewBox != null && selPanel != null)
            {
                var r = ((RectTransform)selPanel.transform).rect;
                float w = r.width - 8f, room = r.height - 98f - (VehTileH + 44f);
                float h = Mathf.Min(w * 9f / 16f, room);
                bool fits = h >= 48f;
                SetActive(previewBox.gameObject, fits);
                if (fits && (Mathf.Abs(previewBox.sizeDelta.x - w) > 0.5f || Mathf.Abs(previewBox.sizeDelta.y - h) > 0.5f)) previewBox.sizeDelta = new Vector2(w, h);
                if (previewOuter != null)
                {
                    SetActive(previewOuter.gameObject, fits);
                    var os = new Vector2(w + 4f, h + 4f);
                    if (fits && (previewOuter.sizeDelta - os).sqrMagnitude > 0.25f) previewOuter.sizeDelta = os;
                }
            }
        }

        // ---------- capture tour fixtures (display only; never touch spawn points, loadouts or presets) ----------
        // null = real data; "list" = display-only copies of the first row so the list overflows; "empty" = rows hidden
        // and the no-spawn state; "vehicles" = seven categories; "eagle" / "raven" = deploy button team colour.
        internal static string TourFixture;
        static readonly List<GameObject> fixtureRows = new List<GameObject>();

        internal static void SetTourFixture(string f)
        {
            foreach (var g in fixtureRows) if (g != null) Object.Destroy(g);
            fixtureRows.Clear();
            TourFixture = f;
            deployAliveKnown = false; vehShownFor = null; deployRefreshAt = 0f; keepVisibleId = null;
            if (f == "list" && listContent != null)
            {
                var src = rows.FirstOrDefault(r => r.listed && r.btn != null);
                if (src == null) return;
                string[] names = { "Outpost", "Airfield", "Depot", "Hilltop", "Harbor" };
                for (int i = 0; i < names.Length; i++)
                {
                    var g = Object.Instantiate(src.btn.gameObject, listContent, false);   // runtime listeners aren't copied: inert
                    g.name = "RF Spawn Fixture " + i;
                    var t = g.transform.Find("Name")?.GetComponent<Text>(); if (t != null) t.text = names[i] + " (fixture)";
                    fixtureRows.Add(g);
                }
            }
        }

        // Tour: focus the first / middle / last shown row.
        internal static void TourFocusRow(int where)
        {
            var shown = new List<GameObject>();
            if (listContent != null) foreach (Transform ch in listContent) if (ch.gameObject.activeSelf && ch.GetComponent<Button>() != null) shown.Add(ch.gameObject);
            if (shown.Count == 0) return;
            int i = where < 0 ? 0 : where > 0 ? shown.Count - 1 : shown.Count / 2;
            MenuNav.RequestFocus(shown[i]);
        }

        internal static void TourFocusIcon(string id) => PresetIconPicker.TourFocus(id);

        static void SetActive(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }

        // AVAILABLE VEHICLES for the destination: up to five category tiles (icon + ×n), "+N TYPES" past that, exact
        // total. Counted = vehicles the game has spawned at the point that are alive and not yet used (Facts()).
        static void VehicleTilesTick(SpawnFacts f)
        {
            if (vehRow == null) return;
            IEnumerable<string> types = f != null ? f.Vehicles : null;
            if (TourFixture == "vehicles") types = new[] { "Jeep", "Jeep", "Apc", "Tank", "Tank", "AttackPlane", "TransportHelicopter", "AttackHelicopter", "Rhib" };
            var sum = TacticalIcons.Summarize(types, VehTilesMax);
            string key = string.Join(",", sum.Tiles.Select(t => t.Id + t.Count).ToArray()) + "|" + sum.OverflowTypes + "|" + sum.Total;
            if (key == vehShownFor) return;
            vehShownFor = key;
            foreach (var g in vehTiles) if (g != null) Object.Destroy(g);
            vehTiles.Clear();
            if (vehTotal != null) vehTotal.text = sum.TotalText;
            SetActive(vehNone.gameObject, sum.Total == 0);
            float x = 0f;
            foreach (var t in sum.Tiles)
            {
                var tile = VehTile(x);
                var ic = Icons.Place(tile.transform, t.Id, new Vector2(0.5f, 1), new Vector2(0, -6), 30, Tac.Text);
                if (ic == null) Icons.Place(tile.transform, TacticalIcons.OtherVehicle, new Vector2(0.5f, 1), new Vector2(0, -6), 30, Tac.Text);
                TileText(tile, "×" + t.Count, TS.SmallStatus - 2, new Vector2(0, 4), new Vector2(0, 22));
                x += VehTileW + VehTileGap;
            }
            if (sum.OverflowTypes > 0)
            {
                var tile = VehTile(x);
                TileText(tile, "+" + sum.OverflowTypes, TS.Body, new Vector2(0, 24), new Vector2(0, 52));
                TileText(tile, "TYPES", TS.SmallStatus - 5, new Vector2(0, 6), new Vector2(0, 24));
            }
        }

        static GameObject VehTile(float x)
        {
            var tile = Make("Tile", vehRow, false);
            var rt = (RectTransform)tile.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0); rt.sizeDelta = new Vector2(VehTileW, VehTileH);
            Kit.Round(AddImage(tile, Tac.Card, false), Kit.Radius.Control);
            vehTiles.Add(tile);
            return tile;
        }

        static void TileText(GameObject tile, string s, int size, Vector2 bottom, Vector2 top)
        {
            var g = Make("Text", tile.transform, false);
            Stretch((RectTransform)g.transform, new Vector2(0, 0), new Vector2(1, 0), bottom, top);
            AddText(g, deployFont, s, size, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleCenter);
        }
    }
}
