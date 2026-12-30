// One layout for both squad menus (Nick, 30 Dec 2026: "a vertical column on the left with the names and role assignments, and in the
// center is your squad maybe posing"): your soldiers in a column, the squad in the middle with the highlighted soldier in front, and at
// the right either what there is to know about that soldier or the list of roles. A opens that list and gives the role, B goes back.
// SquadScreen.cs = before the mission, RolesScreen.cs = during it. "If we add more roles later": the lists come from the rules, so a new
// role shows up in both by itself. Soldiers in the middle: SquadStage.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal abstract class SquadColumns : KitScreen
    {
        protected class Line { public GameObject Card, Track; public Image Icon, Bar; public Text Title, Meta, Far; }
        // One entry of the list of roles. Off = why it can't be chosen, null = it can. Look = the gear the soldier in front shows meanwhile.
        protected class Choice { public string Group, Name, Icon, Word = "", Note = "", Off; public bool Now; public GearRole? Look; public Action Do; }
        protected class About { public string Icon, Title, Name = "", Text = "", Weak = ""; public Sprite Art; public readonly List<KeyValuePair<string, string>> Facts = new List<KeyValuePair<string, string>>(); public void Fact(string n, string v) { Facts.Add(new KeyValuePair<string, string>(n, v)); } }

        // Reference pixels (1920x1080) of this layout, from the approved pictures.
        const float SideW = 464f, CaptionH = 40f, RowGap = 8f, IconBox = 72f, ChoiceH = 46f, NoteH = 128f, ArtH = 150f, BarW = 86f, BarH = 5f, HeadIcon = 40f;
        protected readonly Line[] rows = new Line[SquadStage.Places]; readonly List<GameObject> cards = new List<GameObject>(); List<Choice> choices = new List<Choice>();
        protected int cur, at; protected bool picking, men; protected Text caption, count, below;
        RawImage view; GameObject about, list, noMen; RectTransform listOf; ScrollRect scroll; Text listTitle, note, title, sub, text, weakHead, weak; Image icon, art; KitFacts facts; GameObject seen; bool wasTop, dirty;

        // ---------------------------------------------------------------- what the two menus fill in
        protected abstract int Lines { get; }                    // rows that can be highlighted
        protected abstract void Fill(int i, Line l);
        protected abstract void Head();                          // title, caption and the words below the column
        protected abstract About Read(int i);
        protected abstract string ListTitle(int i);
        protected abstract List<Choice> Choices(int i);          // empty = there is no list for this one
        protected abstract void Dress(int i, GearRole? look);    // SquadStage.Set
        protected virtual void Press(int i) { Pick(); }          // A on a soldier

        // ---------------------------------------------------------------- building
        protected override void Build()
        {
            float gap = Tokens.Metrics.ColumnGap, m = Tokens.Space.M, s = Tokens.Space.S, xl = Tokens.Space.XL;
            var left = Kit.Place(Kit.Child("RF Squad", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(SideW, 0)); KitHousing.Round(left);
            caption = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(xl, -CaptionH - s), new Vector2(-120f, -s));
            count = Kit.Label(left.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(0, 1), Vector2.one, new Vector2(120f, -CaptionH - s), new Vector2(-xl, -s));
            var column = Kit.Place(Kit.Child("Column", left.transform), Vector2.zero, Vector2.one, new Vector2(m, m - RowGap / 2), new Vector2(-m, -CaptionH - s)).transform;
            for (int i = 0; i < rows.Length; i++)
            {
                int n = i; var l = rows[i] = new Line(); l.Card = Kit.Place(Kit.Child("RF Place " + i, column), new Vector2(0, 1f - (i + 1f) / rows.Length), new Vector2(1, 1f - (float)i / rows.Length), new Vector2(0, RowGap / 2), new Vector2(0, -RowGap / 2)); var t = l.Card.transform;
                Kit.MakeCard(l.Card, Theme.Interactive).onClick.AddListener(() => { if (n != cur) { cur = n; if (picking) { Unpick(); Refresh(); return; } } if (!picking) Press(n); }); l.Card.AddComponent<KitRightClick>().action = () => { cur = n; Unpick(); Second(n); };
                l.Icon = Kit.Place(Kit.Child("Role", t), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2((IconBox - Tokens.Metrics.IconSize) / 2, -Tokens.Metrics.IconSize / 2), new Vector2((IconBox + Tokens.Metrics.IconSize) / 2, Tokens.Metrics.IconSize / 2)).AddComponent<Image>(); l.Icon.raycastTarget = false; l.Icon.preserveAspect = true;
                l.Title = Kit.Label(t, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(IconBox, 0), new Vector2(-m, 0)); KitFitLabel.Attach(l.Title);
                l.Meta = Kit.Label(t, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(IconBox, 0), new Vector2(-m, -2)); KitFitLabel.Attach(l.Meta);
                l.Far = Kit.Label(t, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerRight, new Vector2(1, 0.5f), Vector2.one, new Vector2(-m - BarW, 0), new Vector2(-m, 0));
                l.Track = Kit.Place(Kit.Child("Health", t), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-m - BarW, -16f - BarH), new Vector2(-m, -16f)); Kit.Img(l.Track, Theme.Track, false).raycastTarget = false;
                l.Bar = Kit.Img(Kit.Place(Kit.Child("Fill", l.Track.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), Theme.TextPrimary, false); l.Bar.raycastTarget = false; l.Track.SetActive(false);
            }
            below = Kit.Label(column, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(m, 0), new Vector2(-m, 0)); below.horizontalOverflow = HorizontalWrapMode.Wrap;

            var mid = Kit.Place(Kit.Child("RF Squad View", Body), Vector2.zero, Vector2.one, new Vector2(SideW + gap, 0), new Vector2(-(SideW + gap), 0)); KitHousing.Round(mid);
            view = Kit.Place(Kit.Child("Soldiers", mid.transform), Vector2.zero, Vector2.one, new Vector2(s, s), new Vector2(-s, -s)).AddComponent<RawImage>(); view.raycastTarget = false;
            noMen = KitControls.EmptyState(mid.transform, EmptyKind.Empty, "Your soldiers can't be shown", "Choose Eagle, Raven or Irregulars under You to see them here.", null, null, null, 200f, "tactical.role-squad-leader"); Kit.Fill(noMen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var right = Kit.Place(Kit.Child("RF Soldier", Body), new Vector2(1, 0), Vector2.one, new Vector2(-SideW, 0), Vector2.zero); KitHousing.Round(right);
            about = Kit.Place(Kit.Child("About", right.transform), Vector2.zero, Vector2.one, new Vector2(xl, xl), new Vector2(-xl, -xl)); var v = about.AddComponent<VerticalLayoutGroup>(); v.spacing = m; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var head = Kit.Child("Head", about.transform); head.AddComponent<LayoutElement>().preferredHeight = 64f;
            icon = Kit.Place(Kit.Child("Role", head.transform), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -HeadIcon / 2), new Vector2(HeadIcon, HeadIcon / 2)).AddComponent<Image>(); icon.raycastTarget = false; icon.preserveAspect = true; icon.color = Theme.TextPrimary;
            title = Kit.Label(head.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.4f), Vector2.one, new Vector2(HeadIcon + m, 0), Vector2.zero); TitleFont.Apply(title); KitFitLabel.Attach(title);
            sub = Kit.Label(head.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.4f), new Vector2(HeadIcon + m, 0), Vector2.zero); KitFitLabel.Attach(sub);
            text = LoadoutScreen.Para(about, TS.Body, FontStyle.Normal, Theme.TextSecondary); weakHead = LoadoutScreen.Para(about, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary); weakHead.text = "WEAK POINT"; weak = LoadoutScreen.Para(about, TS.Body, FontStyle.Normal, Theme.TextSecondary);
            var frame = Kit.Child("Weapon", about.transform); frame.AddComponent<LayoutElement>().preferredHeight = ArtH; Kit.Img(frame, Color.black, false).raycastTarget = false;      // pure black, no token: the ground most weapon pictures bring themselves, so their edge doesn't show
            art = Kit.Place(Kit.Child("Picture", frame.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).AddComponent<Image>(); art.raycastTarget = false; art.preserveAspect = true;
            facts = KitControls.FactRows(about.transform, 40);

            list = Kit.Place(Kit.Child("RF Roles", right.transform), Vector2.zero, Vector2.one, new Vector2(m, m), new Vector2(-m, -m));
            listTitle = Kit.Label(list.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(m, -52), new Vector2(-m, 0)); TitleFont.Apply(listTitle); KitFitLabel.Attach(listTitle);
            listOf = Kit.VScroll(list.transform, "Rows", out scroll); Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(0, NoteH), new Vector2(0, -56)); Kit.VLayout(listOf, 5f, 4);      // tighter than CardGap: ten roles and their headings fit without scrolling
            note = Kit.Label(list.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0), new Vector2(m, 0), new Vector2(-m, NoteH - m)); note.horizontalOverflow = HorizontalWrapMode.Wrap; note.verticalOverflow = VerticalWrapMode.Truncate;
            list.SetActive(false);
        }

        public override void OnShown() { men = SoldierKit.Team(GameManager.PlayerTeam()) != null; picking = false; wasTop = true; seen = null; Canvas.ForceUpdateCanvases(); if (men) SquadStage.Open(); Refresh(); }
        public override void OnHidden() { picking = false; SquadStage.Close(); }

        // ---------------------------------------------------------------- the column
        protected void Refresh()
        {
            cur = Mathf.Clamp(cur, 0, Mathf.Max(0, Lines - 1)); Head(); men = SoldierKit.Team(GameManager.PlayerTeam()) != null; view.enabled = men; noMen.SetActive(!men);
            for (int i = 0; i < rows.Length; i++)
            {
                bool on = i < Lines; var l = rows[i]; if (l.Card.activeSelf != on) l.Card.SetActive(on); if (on) { l.Icon.color = l.Title.color = Theme.TextPrimary; Fill(i, l); l.Icon.enabled = l.Icon.sprite != null; }
                if (men) { if (on) Dress(i, null); else SquadStage.Set(i, null, null, null); }
            }
            var b = below.rectTransform; b.anchorMax = new Vector2(1, 1f - (float)Lines / rows.Length); b.offsetMax = new Vector2(b.offsetMax.x, -Tokens.Space.M); below.enabled = Lines < rows.Length; Tint(); dirty = true; Focus();
        }
        // The soldier the list is for stays marked while the highlight is in the list.
        void Tint() { for (int i = 0; i < Lines; i++) rows[i].Card.GetComponent<Image>().color = picking && i == cur ? Theme.InteractiveSelected : Ground(i); }
        protected virtual Color Ground(int i) { return Theme.Interactive; }

        protected void Focus() { if (Kit.Top != this) return; seen = null; MenuNav.RequestFocus(picking && at < cards.Count ? cards[at] : rows[cur].Card); }
        protected virtual void Second(int i) { }                 // right mouse button

        // ---------------------------------------------------------------- the list of roles
        protected void Pick()
        {
            choices = Choices(cur); if (choices.Count == 0) return; picking = true; Kit.Clear(listOf); cards.Clear(); listTitle.text = ListTitle(cur).ToUpperInvariant(); string group = null; at = -1;
            foreach (var x in choices)
            {
                var c = x; int n = cards.Count; if (c.Group != group) { group = c.Group; if (!string.IsNullOrEmpty(group)) { var g = Kit.Txt(Kit.Child("Heading", listOf), group, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft); g.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f; } }
                var it = KitControls.ListItem(listOf, c.Name, null, c.Icon); var le = it.GetComponent<LayoutElement>(); le.minHeight = le.preferredHeight = ChoiceH; it.Title.fontStyle = FontStyle.Bold; it.Status.fontStyle = FontStyle.Normal; it.Status.text = c.Now ? "" : c.Word;
                if (c.Off != null && !c.Now) { it.Title.color = Theme.TextDisabled; if (it.Icon != null) it.Icon.color = Theme.TextDisabled; } else if (it.Icon != null) it.Icon.color = Theme.TextPrimary;
                Selection.Mark(it.gameObject, c.Now, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f)); it.Button.onClick.AddListener(() => { at = n; Take(c); }); cards.Add(it.gameObject);
            }
            at = Mathf.Max(0, choices.FindIndex(c => c.Now)); if (choices[at].Off != null || !choices[at].Now) at = Mathf.Max(0, choices.FindIndex(c => c.Off == null)); about.SetActive(false); list.SetActive(true); Canvas.ForceUpdateCanvases(); Tint(); dirty = true; Focus();
        }
        void Take(Choice c)
        {
            if (c.Now) { Unpick(); Refresh(); return; } if (c.Off != null) { Toast.Show(c.Off, 2.5f); return; }
            Unpick(); c.Do(); Refresh();
        }
        protected void Unpick() { if (!picking) return; picking = false; cards.Clear(); list.SetActive(false); about.SetActive(true); if (men && cur < Lines) Dress(cur, null); Tint(); dirty = true; Focus(); }

        void Show()
        {
            if (picking)
            {
                if (at < 0 || at >= choices.Count) return; var c = choices[at]; note.text = c.Off != null && !c.Now ? c.Off + "." : c.Note; if (men) Dress(cur, c.Off == null || c.Now ? c.Look : null); Kit.ScrollTo(scroll, (RectTransform)cards[at].transform);
                if (at == 0) scroll.verticalNormalizedPosition = 1f; return;      // with its heading
            }
            about.SetActive(true); list.SetActive(false); var a = Read(cur); icon.sprite = Icons.Get(a.Icon); icon.enabled = icon.sprite != null; KitFitLabel.SetText(title, a.Title.ToUpperInvariant()); KitFitLabel.SetText(sub, a.Name); text.text = a.Text; text.gameObject.SetActive(a.Text.Length > 0);
            weak.text = a.Weak; weak.gameObject.SetActive(a.Weak.Length > 0); weakHead.gameObject.SetActive(a.Weak.Length > 0); art.sprite = a.Art; art.transform.parent.gameObject.SetActive(a.Art != null); facts.Set(a.Facts);
        }

        // ---------------------------------------------------------------- input
        public override bool OnDirection(Vector2 d)
        {
            int dx = Mathf.RoundToInt(d.x), dy = -Mathf.RoundToInt(d.y);
            if (dy != 0) { if (picking) at = Mathf.Clamp(at + dy, 0, cards.Count - 1); else cur = Mathf.Clamp(cur + dy, 0, Lines - 1); dirty = true; Focus(); }
            else if (dx > 0 && !picking) Pick(); else if (dx < 0 && picking) Unpick();
            return true;
        }
        public override bool OnBack() { if (picking) { Unpick(); return true; } return Leave(); }
        protected virtual bool Leave() { Close(); return true; }

        // False = the screen closed.
        protected abstract bool Alive { get; }
        public override void Tick()
        {
            if (!IsOpen) return; if (!Alive) { Close(); return; }
            bool top = Kit.Top == this; if (top && !wasTop) Refresh(); wasTop = top;
            if (top)
            {
                // The mouse moves the highlight too; a step that was not followed is asked for again.
                var f = MenuNav.CurrentFocus; int row = f == null ? -1 : Array.FindIndex(rows, r => r.Card == f), card = f == null ? -1 : cards.IndexOf(f), now = picking ? card : row, mine = picking ? at : cur;
                if (f != seen) { seen = f; if (now >= 0 && now != mine) { if (picking) at = now; else cur = now; dirty = true; } } else if (now >= 0 && now != mine) Focus();
            }
            if (dirty) { dirty = false; Show(); if (men) SquadStage.Front(cur); }
            if (men && top) SquadStage.Tick(view); else SquadStage.Rest();
        }

        protected static Sprite Picture(WeaponManager.WeaponEntry e, GunBuild b) { return e == null ? null : b != null ? GunStage.Picture(b) : WeaponPicker.SpriteOf(e); }
        protected static string Plain(WeaponManager.WeaponEntry e, string none) { return e != null ? LoadoutScreen.Plain(e.name) : none; }
    }
}
