// UI Kit 2.0 shared components (UX-03a): the pieces the approved contracts list that existed only as per-screen
// code. Built from Kit primitives and Theme tokens, navigated by MenuNav like every other Kit control (one focus
// target each, no nested focusable buttons), so screens assemble them instead of styling their own.
//   Switch / SetSwitch     boolean switch visuals (58 x 32 pill), shared with SettingsPanel rows
//   ListItem               a 60+ high selectable row: title, optional meta line, leading icon, trailing switch/status
//   CardTile               a browser card: aspect-kept art with an honest missing-art fallback, title, meta
//   SearchField            a 48 high inline search: icon, query or placeholder, clear mark; A opens the on-screen keyboard
//   FilterPills            category pills; the current one is neutral (brighter fill + bold), never Accent
//   DetailPanel            flat Surface panel: picture, title, meta, status, body, one context action
//   EmptyState             icon + title + reason + optional recovery action (empty, filtered, missing, failed)
//   Status                 icon + short word; green only for a confirmed state
//   FocusPreview           marks a static example that MenuNav rings with its real focus-ring code (gallery)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class FocusPreview : MonoBehaviour
    {
        public static readonly List<FocusPreview> All = new List<FocusPreview>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
    }

    // Mouse click on a non-focusable part (a search field's clear mark): not a Selectable, so no nested focus target.
    internal class KitClick : MonoBehaviour, IPointerClickHandler
    {
        public Action action;
        public void OnPointerClick(PointerEventData d) { if (d.button == PointerEventData.InputButton.Left && action != null) action(); }
    }

    internal class KitListItem : MonoBehaviour
    {
        public Button Button;
        public Text Title, Meta, Status;
        public GameObject Switch;
        public Image Icon;
    }

    internal class KitCardTile : MonoBehaviour
    {
        public Button Button;
        public Image Picture;
        public GameObject Fallback;
        public Text Title, Meta;
    }

    internal class KitSearch : MonoBehaviour
    {
        public Text Label;
        public GameObject ClearMark;
        public string Heading, Placeholder;
        public Func<string> Get;
        public Action<string> Set;

        public void Refresh()
        {
            string q = Get != null ? Get() ?? "" : "";
            Label.text = q.Length == 0 ? Theme.Rich(Tokens.Colors.TextDisabled) + Placeholder + "</color>" : q.Replace("<", "‹").Replace(">", "›");
            if (ClearMark.activeSelf != (q.Length > 0)) ClearMark.SetActive(q.Length > 0);
        }
        // A: the on-screen keyboard (or physical keys), live: every edit filters at once (existing RenameBox).
        public void Open() => RenameBox.Show(Heading, Get != null ? Get() : "", s => { Set?.Invoke(s); Refresh(); }, 40, s => { Set?.Invoke(s); Refresh(); });
        public void Clear() { Set?.Invoke(""); Refresh(); }
    }

    internal class KitFilters
    {
        public readonly List<Button> Pills = new List<Button>();
        public int Current { get; private set; }
        readonly Action<int> pick;
        public KitFilters(Action<int> pick) { this.pick = pick; }

        public void Set(int i, bool notify = true)
        {
            if (Pills.Count == 0) return;
            Current = (i % Pills.Count + Pills.Count) % Pills.Count;
            for (int k = 0; k < Pills.Count; k++) KitControls.StylePill(Pills[k], k == Current);
            if (notify) pick?.Invoke(Current);
        }
        public void Cycle(int dir) => Set(Current + dir);
    }

    internal class KitDetail
    {
        public RectTransform Root;
        public Image Picture;
        public GameObject Fallback, PictureBox;
        public Text Title, Meta, Body;
        public RectTransform StatusRow;
        public Button Action;

        // Relabels the action (e.g. Enable / Disable) through the fitted label.
        public void SetAction(string label)
        {
            if (Action == null) return;
            var t = Action.GetComponentInChildren<Text>();
            KitFitLabel.SetText(t, label);
        }

        public void Set(string title, string meta, string body, Sprite art, bool showPicture = true)
        {
            Title.text = title ?? "";
            Meta.text = meta ?? ""; Meta.gameObject.SetActive(!string.IsNullOrEmpty(meta));
            Body.text = body ?? ""; Body.gameObject.SetActive(!string.IsNullOrEmpty(body));
            if (PictureBox != null)
            {
                PictureBox.SetActive(showPicture);
                Kit.SetPicture(Picture, art);
                Fallback.SetActive(art == null);
            }
        }
    }

    internal class KitFacts
    {
        public RectTransform Root;
        public float RowHeight = 40f;   // 40 standard; 34 where a details panel holds picture + rows + action (Rotation)
        readonly List<GameObject> rows = new List<GameObject>();

        public void Set(IList<KeyValuePair<string, string>> facts)
        {
            int n = facts != null ? facts.Count : 0;
            while (rows.Count < n) rows.Add(MakeRow());
            for (int i = 0; i < rows.Count; i++)
            {
                bool on = i < n;
                if (rows[i].activeSelf != on) rows[i].SetActive(on);
                if (!on) continue;
                ((RectTransform)rows[i].transform.Find("Divider")).offsetMax = new Vector2(0, Hair(rows[i]));
                rows[i].transform.Find("Label").GetComponent<Text>().text = facts[i].Key;
                rows[i].transform.Find("Value").GetComponent<Text>().text = facts[i].Value;
            }
            Root.gameObject.SetActive(n > 0);
        }

        // One pixel of the screen at least: below 1080p a line of one reference pixel falls between two pixels and is gone.
        static float Hair(GameObject row) { var c = row.GetComponentInParent<Canvas>(); return c != null && c.scaleFactor > 0.01f ? Mathf.Max(1f, 1f / c.scaleFactor) : 1f; }

        GameObject MakeRow()
        {
            var go = Kit.Child("Fact", Root);
            go.AddComponent<LayoutElement>().preferredHeight = RowHeight;
            var line = Kit.Child("Divider", go.transform);
            Kit.Fill(line, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 1));
            Kit.Img(line, Theme.Divider, false).raycastTarget = false;
            var l = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            l.name = "Label"; KitFitLabel.Attach(l);
            var v = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(0.45f, 0), Vector2.one, new Vector2(Tokens.Space.S, 0), Vector2.zero);
            v.name = "Value"; v.supportRichText = true; v.horizontalOverflow = HorizontalWrapMode.Wrap; v.verticalOverflow = VerticalWrapMode.Truncate;   // rich text (team colors): no ellipsis fitting, which could cut a tag
            return go;
        }
    }

    internal class KitStatusProminent : MonoBehaviour { }

    internal enum EmptyKind { Empty, Filtered, Missing, Failed }
    internal enum StatusKind { Confirmed, Pending, Locked, Warning, Error, Offline, Info }

    internal static class KitControls
    {
        // ---------- boolean switch (UI Kit 2.0: 58 x 32 pill, Track off, SwitchOn on, white thumb) ----------
        public static GameObject Switch(Transform parent)
        {
            var sw = Kit.Child("Switch", parent);
            var img = sw.AddComponent<Image>(); img.sprite = Skin.Pill(); img.type = Image.Type.Sliced; img.raycastTarget = false;
            img.pixelsPerUnitMultiplier = KitModel.PillMultiplier(Tokens.Metrics.SwitchHeight);
            var knob = Kit.Child("Knob", sw.transform);
            var ki = knob.AddComponent<Image>(); ki.sprite = Skin.Knob(); ki.raycastTarget = false;
            SetSwitch(sw, false, false);
            return sw;
        }

        // The words beside it (On/Off) are the owner's: the switch alone never carries the state (spec 6.2).
        public static void SetSwitch(GameObject sw, bool on, bool dim)
        {
            if (sw == null) return;
            float a = dim ? 0.45f : 1f, h = Tokens.Metrics.SwitchHeight, k = h - 8f;
            sw.GetComponent<Image>().color = Theme.Alpha(on ? Theme.SwitchOn : Theme.Track, a);
            var knob = sw.transform.Find("Knob");
            Kit.Fill(knob.gameObject, new Vector2(on ? 1 : 0, 0.5f), new Vector2(on ? 1 : 0, 0.5f), new Vector2(on ? -k - 4 : 4, -k / 2), new Vector2(on ? -4 : k + 4, k / 2));
            knob.GetComponent<Image>().color = Theme.Alpha(Theme.TextPrimary, a);
        }

        // ---------- list item ----------
        public static KitListItem ListItem(Transform parent, string title, string meta = null, string icon = null)
        {
            var go = Kit.Child("RF Item " + title, parent);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = Tokens.Metrics.SettingsRowHeight; le.preferredHeight = string.IsNullOrEmpty(meta) ? Tokens.Metrics.SettingsRowHeight : Tokens.Metrics.LoadoutCardHeight - 4;
            var item = go.AddComponent<KitListItem>();
            item.Button = Kit.MakeCard(go, Theme.Interactive);
            float left = Tokens.Space.XL;
            if (icon != null)
            {
                item.Icon = Icons.Place(go.transform, icon, new Vector2(0, 0.5f), new Vector2(Tokens.Space.L, 0), Tokens.Metrics.IconSize * 0.75f, Theme.TextSecondary);
                if (item.Icon != null) left = Tokens.Space.L + Tokens.Metrics.IconSize * 0.75f + Tokens.Space.M;
            }
            bool two = !string.IsNullOrEmpty(meta);
            item.Title = Kit.Label(go.transform, title, TS.Body, FontStyle.Normal, Theme.TextPrimary, two ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft, new Vector2(0, two ? 0.5f : 0f), Vector2.one, new Vector2(left, 0), new Vector2(-170, two ? -6 : 0));     // two lines meet in the middle at any height
            item.Title.horizontalOverflow = HorizontalWrapMode.Wrap; item.Title.verticalOverflow = VerticalWrapMode.Truncate;
            item.Title.name = "Title";
            item.Meta = Kit.Label(go.transform, meta ?? "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(left, 6), new Vector2(-170, -4));
            item.Meta.name = "Meta"; item.Meta.horizontalOverflow = HorizontalWrapMode.Wrap; item.Meta.verticalOverflow = VerticalWrapMode.Truncate;
            item.Meta.gameObject.SetActive(two);
            item.Status = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(left, 0), new Vector2(-Tokens.Space.XL, 0));
            item.Status.name = "Status"; item.Status.supportRichText = true;
            return item;
        }

        public static void SetTrailingSwitch(KitListItem item, bool on, bool dim)
        {
            if (item.Switch == null)
            {
                item.Switch = Switch(item.transform);
                float w = Tokens.Metrics.SwitchWidth, h = Tokens.Metrics.SwitchHeight;
                Kit.Fill(item.Switch, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-Tokens.Space.XL - w, -h / 2), new Vector2(-Tokens.Space.XL, h / 2));
                item.Status.rectTransform.offsetMax = new Vector2(-Tokens.Space.XL - w - Tokens.Space.M, 0);
            }
            SetSwitch(item.Switch, on, dim);
        }

        // ---------- card tile (browser grids) ----------
        public static KitCardTile CardTile(Transform parent, string title, string meta = null)
        {
            var go = Kit.Child("RF Tile " + title, parent);
            var tile = go.AddComponent<KitCardTile>();
            tile.Button = Kit.MakeCard(go, Theme.Interactive);
            float pad = Tokens.Space.M, textH = string.IsNullOrEmpty(meta) ? 48 : 70;
            tile.Picture = Kit.Picture(go.transform, new Vector2(pad, textH), new Vector2(-pad, -pad), Vector2.zero, Vector2.one);
            var box = tile.Picture.transform.parent;
            Kit.Round(box.GetComponent<Image>(), Kit.Radius.Control);
            tile.Fallback = MissingArt(box, title);
            tile.Title = Kit.Label(go.transform, title, TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, textH - 44), new Vector2(-pad, textH - 4));
            tile.Title.name = "Title"; tile.Title.horizontalOverflow = HorizontalWrapMode.Wrap; tile.Title.verticalOverflow = VerticalWrapMode.Truncate;
            tile.Title.resizeTextForBestFit = true; tile.Title.resizeTextMinSize = TS.SmallStatus; tile.Title.resizeTextMaxSize = TS.Body;
            tile.Meta = Kit.Label(go.transform, meta ?? "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, 4), new Vector2(-pad, 28));
            tile.Meta.name = "Meta"; tile.Meta.gameObject.SetActive(!string.IsNullOrEmpty(meta));
            SetTileArt(tile, null);
            return tile;
        }

        public static void SetTileArt(KitCardTile tile, Sprite s)
        {
            Kit.SetPicture(tile.Picture, s);
            tile.Fallback.SetActive(s == null);
        }

        // Missing art: the Thumbnail backing, an image icon and "No preview" (never a substitute picture).
        static GameObject MissingArt(Transform box, string name)
        {
            var fb = Kit.Child("Fallback", box);
            Kit.Fill(fb, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var v = fb.AddComponent<VerticalLayoutGroup>(); v.childAlignment = TextAnchor.MiddleCenter; v.spacing = Tokens.Space.S;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = false;
            Icons.Make(fb.transform, IconId.Image, Tokens.Metrics.IconSize, Theme.TextSecondary);
            var t = Kit.Txt(Kit.Child("No preview", fb.transform), "No preview", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;
            return fb;
        }

        // ---------- search field ----------
        public static KitSearch SearchField(Transform parent, string heading, string placeholder, Func<string> get, Action<string> set)
        {
            var go = Kit.Child("RF Search", parent);
            var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = Tokens.Metrics.MinimumControlHeight; le.flexibleWidth = 1;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var s = go.AddComponent<KitSearch>();
            s.Heading = heading; s.Placeholder = placeholder; s.Get = get; s.Set = set;
            float ic = Tokens.Metrics.IconSize * 0.75f;
            Icons.Place(go.transform, IconId.Search, new Vector2(0, 0.5f), new Vector2(Tokens.Space.L, 0), ic, Theme.TextSecondary);
            s.Label = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L + ic + Tokens.Space.M, 0), new Vector2(-56, 0));
            s.Label.supportRichText = true; s.Label.horizontalOverflow = HorizontalWrapMode.Wrap; s.Label.verticalOverflow = VerticalWrapMode.Truncate;
            var x = Icons.Place(go.transform, IconId.X, new Vector2(1, 0.5f), new Vector2(-Tokens.Space.L, 0), ic, Theme.TextSecondary);
            s.ClearMark = x != null ? x.gameObject : Kit.Child("Clear", go.transform);
            if (x != null) { x.raycastTarget = true; x.gameObject.AddComponent<KitClick>().action = s.Clear; }
            b.onClick.AddListener(s.Open);
            s.Refresh();
            return s;
        }

        // ---------- filter pills ----------
        public static KitFilters FilterPills(Transform parent, string[] names, int current, Action<int> pick)
        {
            var f = new KitFilters(pick);
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var b = Kit.Button(parent, names[i], Kit.Style.Secondary, () => f.Set(idx), 0f);
                b.gameObject.name = "RF Filter " + names[i];
                var le = b.GetComponent<LayoutElement>(); le.preferredWidth = b.GetComponentInChildren<Text>().preferredWidth + 2 * Tokens.Space.XL;
                le.preferredHeight = Tokens.Metrics.MinimumControlHeight;
                f.Pills.Add(b);
            }
            f.Set(current, false);
            return f;
        }

        // Current filter: brighter neutral fill + bold full-strength label. Others: Interactive + regular secondary label.
        internal static void StylePill(Button b, bool current)
        {
            var img = b.targetGraphic as Image;
            if (img != null) img.color = current ? Theme.Thumbnail : Theme.Interactive;
            var t = b.transform.Find("Text").GetComponent<Text>();
            t.fontStyle = current ? FontStyle.Bold : FontStyle.Normal; t.color = current ? Theme.TextPrimary : Theme.TextSecondary;
        }

        // ---------- detail panel ----------
        // Detail panel. Wide: picture on top, text, then the action at the bottom. Compact (UX-03a, short
        // screens and narrow aspects): one band, picture left, text in the middle, action on the right, so the
        // contextual facts and the action stay on screen under a bounded list instead of below a scroll.
        public static KitDetail DetailPanel(Transform parent, string actionLabel, Kit.Style actionStyle, Action act, bool picture = true, bool compact = false)
        {
            var d = new KitDetail();
            var go = Kit.Child("RF Detail", parent);
            d.Root = (RectTransform)go.transform;
            KitHousing.Round(go);
            int p = (int)(compact ? Tokens.Space.L : Tokens.Space.XL);
            HorizontalOrVerticalLayoutGroup lg = compact ? (HorizontalOrVerticalLayoutGroup)go.AddComponent<HorizontalLayoutGroup>() : go.AddComponent<VerticalLayoutGroup>();
            lg.padding = new RectOffset(p, p, p, p); lg.spacing = compact ? Tokens.Space.XL : Tokens.Space.M;
            lg.childControlWidth = lg.childControlHeight = true; lg.childForceExpandWidth = !compact; lg.childForceExpandHeight = compact;
            if (picture)
            {
                d.PictureBox = Kit.Child("Picture box", go.transform);
                var ple = d.PictureBox.AddComponent<LayoutElement>();
                if (compact) { ple.preferredWidth = 16f / 9f * 150f; ple.flexibleHeight = 1; } else ple.preferredHeight = 200;
                d.Picture = Kit.Picture(d.PictureBox.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
                Kit.Round(d.Picture.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
                d.Fallback = MissingArt(d.Picture.transform.parent, "");
            }
            Transform info = go.transform;
            if (compact)
            {
                var col = Kit.Child("Info", go.transform);
                col.AddComponent<LayoutElement>().flexibleWidth = 1;
                var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S;
                v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
                info = col.transform;
            }
            d.Title = Line(info, "Title", compact ? TS.ItemTitle : TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            d.Meta = Line(info, "Meta", TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            var sr = Kit.Child("Status", info);
            var sh = sr.AddComponent<HorizontalLayoutGroup>(); sh.spacing = Tokens.Space.L; sh.childAlignment = TextAnchor.MiddleLeft;
            sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandWidth = sh.childForceExpandHeight = false;
            d.StatusRow = (RectTransform)sr.transform;
            d.Body = Line(info, "Body", TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            if (compact) { d.Body.verticalOverflow = VerticalWrapMode.Truncate; KitFitLabel.Attach(d.Body); d.Body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1; }
            else { var spacer = Kit.Child("Spacer", go.transform); spacer.AddComponent<LayoutElement>().flexibleHeight = 1; }
            if (actionLabel != null)
            {
                Transform at = go.transform;
                if (compact)
                {
                    var ac = Kit.Child("Action column", go.transform);   // action bottom-right, beside the text
                    var av = ac.AddComponent<VerticalLayoutGroup>(); av.childAlignment = TextAnchor.LowerRight;
                    av.childControlWidth = av.childControlHeight = true; av.childForceExpandWidth = av.childForceExpandHeight = false;
                    at = ac.transform;
                }
                d.Action = Kit.Button(at, actionLabel, actionStyle, act, compact ? 240f : 0f);
                d.Action.GetComponent<LayoutElement>().preferredHeight = actionStyle == Kit.Style.Primary ? Tokens.Metrics.PrimaryButtonHeight : Tokens.Metrics.MinimumControlHeight;
            }
            return d;
        }

        static Text Line(Transform parent, string name, int size, FontStyle style, Color c)
        {
            var t = Kit.Txt(Kit.Child(name, parent), "", size, style, c, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true;
            return t;
        }

        // ---------- empty / missing / error ----------
        // UX-03e: the understated "nothing to show" for a details pane (mutator manager, saved lists): one muted,
        // centered line on the panel, no icon or action (the list side carries the real empty state).
        public static GameObject EmptyDetail(Transform parent, string text)
        {
            var go = Kit.Child("RF Empty details", parent);
            Kit.Fill(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var l = Kit.Label(go.transform, text, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(Tokens.Space.XXL, 0), new Vector2(-Tokens.Space.XXL, 0));
            l.horizontalOverflow = HorizontalWrapMode.Wrap;
            go.SetActive(false);
            return go;
        }

        public static GameObject EmptyState(Transform parent, EmptyKind kind, string title, string reason, string actionLabel = null, Action act = null, string actionIcon = null, float actionWidth = 200f, string picture = null)
        {
            var go = Kit.Child("RF Empty " + kind, parent);
            var v = go.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S; v.childAlignment = TextAnchor.MiddleCenter;
            int p = (int)Tokens.Space.XL; v.padding = new RectOffset(p, p, p, p);
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = false; v.childForceExpandHeight = false;
            string icon = picture ?? (kind == EmptyKind.Filtered ? IconId.ListFilter : kind == EmptyKind.Missing ? IconId.Image : kind == EmptyKind.Failed ? IconId.AlertTriangle : IconId.Folder);
            Icons.Make(go.transform, icon, Tokens.Metrics.IconSize, kind == EmptyKind.Failed ? Theme.Danger : Theme.TextSecondary, "!");
            var t = Kit.Txt(Kit.Child("Title", go.transform), title, TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.gameObject.AddComponent<LayoutElement>().preferredWidth = 520;
            var r = Kit.Txt(Kit.Child("Reason", go.transform), reason, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter);
            r.horizontalOverflow = HorizontalWrapMode.Wrap; r.gameObject.AddComponent<LayoutElement>().preferredWidth = 520;
            if (actionLabel != null) Kit.Button(go.transform, actionLabel, Kit.Style.Secondary, act, actionWidth, actionIcon, actionIcon != null);
            return go;
        }

        // ---------- label / value rows (UX-03c, Nick 12 Dec: details as structured rows, not lines of text) ----------
        // Label left in TextSecondary, value right in TextPrimary (rich text allowed: team colors), one row per fact,
        // a Divider line under the block. Rows are reused; Set hides the ones not needed.
        public static KitFacts FactRows(Transform parent, float rowHeight = 40f)
        {
            var go = Kit.Child("RF Facts", parent);
            var v = go.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.XS;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return new KitFacts { Root = (RectTransform)go.transform, RowHeight = rowHeight };
        }

        // ---------- status ----------
        // prominent (UX-03c, Nick 12 Dec: "make disabled launch reasons more prominent"): body size, a larger icon,
        // and neutral kinds in TextPrimary instead of TextSecondary. Same component, same colors otherwise.
        public static GameObject Status(Transform parent, StatusKind k, string text, bool prominent = false)
        {
            var go = Kit.Child("RF Status " + k, parent);
            if (prominent) go.AddComponent<KitStatusProminent>();
            var h = go.AddComponent<HorizontalLayoutGroup>(); h.spacing = Tokens.Space.S; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            Color c = ColorOf(go, k);
            string icon = StatusIcon(k);
            Icons.Make(go.transform, icon, prominent ? 24f : 20f, c).name = "Icon";
            var t = Kit.Txt(Kit.Child("Text", go.transform), text, prominent ? TS.Body : TS.Secondary, FontStyle.Bold, c, TextAnchor.MiddleLeft);
            t.gameObject.AddComponent<LayoutElement>().preferredWidth = t.preferredWidth;
            go.AddComponent<LayoutElement>().preferredHeight = prominent ? 32 : 28;
            return go;
        }

        static Color ColorOf(GameObject status, StatusKind k)
        {
            bool neutral = k == StatusKind.Info || k == StatusKind.Locked || k == StatusKind.Pending;
            return neutral && status != null && status.GetComponent<KitStatusProminent>() != null ? Theme.TextPrimary : StatusColor(k);
        }
        static Color StatusColor(StatusKind k) => k == StatusKind.Confirmed ? Theme.Success : k == StatusKind.Warning ? Theme.Warning : k == StatusKind.Error ? Theme.Danger : Theme.TextSecondary;
        static string StatusIcon(StatusKind k) => k == StatusKind.Confirmed ? IconId.CheckCircle : k == StatusKind.Pending ? IconId.Clock : k == StatusKind.Locked ? IconId.Lock
            : k == StatusKind.Warning || k == StatusKind.Error ? IconId.AlertTriangle : k == StatusKind.Offline ? IconId.WifiOff : IconId.Info;

        // Updates a Status in place (footers that change every frame). tint overrides the kind's color where an
        // approved screen contract already fixed one (UX-02: unsaved changes are Warning, with the pending clock).
        public static void SetStatus(GameObject status, StatusKind k, string text, Color? tint = null)
        {
            if (status == null) return;
            Color c = tint ?? ColorOf(status, k);
            var ic = status.transform.Find("Icon");
            var img = ic != null ? ic.GetComponent<Image>() : null;
            if (img != null) { var sp = Icons.Get(StatusIcon(k)); if (img.sprite != sp) img.sprite = sp; if (img.color != c) img.color = c; }
            var tt = status.transform.Find("Text");
            var t = tt != null ? tt.GetComponent<Text>() : null;
            if (t != null && (t.text != text || t.color != c))
            {
                t.text = text; t.color = c;
                t.GetComponent<LayoutElement>().preferredWidth = t.preferredWidth;
            }
        }
    }
}
