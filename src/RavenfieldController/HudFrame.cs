// The worn housing round the HUD's main panels (Nick 27 Dec 2026, "Rugged housings": rubber corners, screws and a stamped title,
// like the PDA). The metal is one drawn picture per kind (tools/gen_hud.py), cut to size and never stretched (HudFrameModel).
// The glass behind the text is an ordinary rounded panel, so the HUD opacity setting and the shared shadow work as before.
// No picture (it failed to load) = plain panels with their title.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using F = RavenfieldController.HudFrameModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class HudFrame : MaskableGraphic
    {
        public HousingKind Kind;
        static readonly List<FramePiece> pieces = new List<FramePiece>();
        Texture2D Art { get { return Glyphs.Resource(Kind == HousingKind.Housing ? "art.hud-housing.png" : Kind == HousingKind.Strip ? "art.hud-strip.png" : "art.hud-frame.png"); } }
        public override Texture mainTexture { get { var t = Art; return t != null ? t : base.mainTexture; } }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Art == null) return;
            var r = rectTransform.rect;
            F.Cut(Kind, r.width, r.height, pieces);
            Color32 c = color;
            foreach (var p in pieces)
            {
                int at = vh.currentVertCount;
                vh.AddVert(new Vector3(r.xMin + p.X0, r.yMin + p.Y0), c, new Vector2(p.U0, p.V0));
                vh.AddVert(new Vector3(r.xMin + p.X0, r.yMin + p.Y1), c, new Vector2(p.U0, p.V1));
                vh.AddVert(new Vector3(r.xMin + p.X1, r.yMin + p.Y1), c, new Vector2(p.U1, p.V1));
                vh.AddVert(new Vector3(r.xMin + p.X1, r.yMin + p.Y0), c, new Vector2(p.U1, p.V0));
                vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at + 2, at + 3, at);
            }
        }
    }

    // One housing with its glass. Contents go into Face, whose size is the content size given to Size().
    internal class HudHousing
    {
        public GameObject Go; public RectTransform Rt, Face, Band;
        public Image Glass, Lamp; public Text Title;
        HousingKind kind; float w = -1f, h = -1f;

        // anchor = the corner of the parent it hangs in, at pos.
        public static HudHousing Make(string name, Transform parent, HousingKind kind, Vector2 anchor, Vector2 pos, Color glass, string title)
        {
            var b = new HudHousing { Go = Kit.Child(name, parent), kind = kind };
            b.Rt = (RectTransform)b.Go.transform;
            b.Rt.anchorMin = b.Rt.anchorMax = b.Rt.pivot = anchor; b.Rt.anchoredPosition = pos;
            b.Glass = b.Go.AddComponent<Image>(); b.Glass.raycastTarget = false;
            Kit.Round(b.Glass, Kit.Radius.Panel); b.Glass.color = glass;
            var fr = Kit.Child("Housing", b.Go.transform);
            Kit.Fill(fr, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var g = fr.AddComponent<HudFrame>(); g.raycastTarget = false; g.Kind = kind;
            float l = F.Left(kind);
            if (kind == HousingKind.Strip) { Screw(b.Go.transform, 0f, l / 2f); Screw(b.Go.transform, 1f, -l / 2f); }
            b.Face = (RectTransform)Kit.Place(Kit.Child("Face", b.Go.transform), Vector2.zero, Vector2.one, new Vector2(l, F.Bottom(kind)), new Vector2(-l, -F.Top(kind))).transform;
            if (kind == HousingKind.Housing)
            {
                b.Title = Kit.Label(b.Go.transform, title ?? "", TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(F.Lead, -F.Top(kind)), Vector2.zero);
                TitleFont.Apply(b.Title);   // stamped into the band; smaller than the shared rule's titles, which start at Heading
                // Right end of the band, left of its screw: button hints and the lamp.
                var band = Kit.Place(Kit.Child("Band", b.Go.transform), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-250f, -F.Top(kind) + 1f), new Vector2(-F.Screw - 28f, -1f));
                b.Band = (RectTransform)band.transform;
                var hl = band.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childAlignment = TextAnchor.MiddleRight;
                hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            }
            return b;
        }

        internal static void Screw(Transform parent, float side, float x)
        {
            var t = Glyphs.Resource("art.hud-screw.png");
            if (t == null) return;
            const float R = F.Screw / 2f;
            var go = Kit.Place(Kit.Child("Screw", parent), new Vector2(side, 0.5f), new Vector2(side, 0.5f), new Vector2(x - R, -R), new Vector2(x + R, R));
            var i = go.AddComponent<Image>(); i.sprite = Kit.Sprite(t); i.raycastTarget = false;
        }

        // A lamp in the band. Only for something that is on: a live radio, a soldier badly hurt.
        public void AddLamp(Color c)
        {
            var go = Kit.Child("Lamp", Band);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = F.LampW; le.preferredHeight = F.LampH;
            Lamp = go.AddComponent<Image>(); Lamp.raycastTarget = false; Kit.Round(Lamp, F.LampH / 2f); Lamp.color = c;
        }

        // Size of the contents (canvas units); the housing goes round it.
        public void Size(float cw, float ch)
        {
            if (Mathf.Approximately(cw, w) && Mathf.Approximately(ch, h)) return;
            w = cw; h = ch;
            Rt.sizeDelta = new Vector2(F.Width(kind, cw), F.Height(kind, ch));
        }
        public float OuterWidth => Rt.sizeDelta.x;
        public float OuterHeight => Rt.sizeDelta.y;
    }

    // The same housings in the menus (Nick 27 Dec 2026): round a panel whose size its screen sets. The metal lies outside the
    // panel's rect, in the gaps between panels, so nothing in it moves; Inside() is for a card that is a control itself.
    internal static class KitHousing
    {
        public const float Pad = Tokens.Space.S;     // between the metal and rows that fill the panel, so their outline clears it

        // title = stamped into the band above the panel; null = plain frame, for a panel that has its own heading.
        public static GameObject Round(GameObject panel, string title = null) => Add(panel, title != null ? HousingKind.Housing : HousingKind.Frame, title, true);
        public static GameObject Strip(GameObject panel) => Add(panel, HousingKind.Strip, null, true);
        // Round a panel that is itself one control: it keeps its own fill (which shows the highlight), and MenuNav's outline goes
        // round the metal.
        public static GameObject Card(GameObject card, HousingKind kind = HousingKind.Frame)
        {
            var own = card.GetComponent<Image>();
            // A panel that can be chosen is the same dark glass as the panels beside it; a control keeps the controls' own fill.
            Color fill = own == null ? Theme.Clear : own.color == Theme.Surface ? Theme.Alpha(Theme.Background, Tokens.Opacity.MenuGlass) : own.color;
            var go = Add(card, kind, null, true);
            if (own != null) own.color = fill;
            go.GetComponent<Image>().enabled = false;
            card.AddComponent<HousingCard>().Metal = go;
            return go;
        }
        public static GameObject Inside(GameObject card, HousingKind kind = HousingKind.Frame) => Add(card, kind, null, false);

        static GameObject Add(GameObject panel, HousingKind kind, string title, bool outside)
        {
            float l = outside ? F.Left(kind) : 0f, t = outside ? F.Top(kind) : 0f, b = outside ? F.Bottom(kind) : 0f;
            var own = panel.GetComponent<Image>();
            if (own != null && outside) own.color = Theme.Clear;     // still there for the mouse; the glass is the housing's
            var go = Kit.Child("RF Housing", panel.transform);
            Kit.Fill(go, Vector2.zero, Vector2.one, new Vector2(-l, -b), new Vector2(l, t));
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            go.transform.SetAsFirstSibling();
            var glass = go.AddComponent<Image>(); glass.raycastTarget = false;
            Kit.Round(glass, Kit.Radius.Panel); glass.color = Theme.Alpha(Theme.Background, Tokens.Opacity.MenuGlass);
            var fr = Kit.Place(Kit.Child("Frame", go.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).AddComponent<HudFrame>();
            fr.raycastTarget = false; fr.Kind = kind;
            if (kind == HousingKind.Strip) { HudHousing.Screw(go.transform, 0f, F.Left(kind) / 2f); HudHousing.Screw(go.transform, 1f, -F.Left(kind) / 2f); }
            if (title != null)
            {
                var txt = Kit.Label(go.transform, title, TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(F.Lead, -F.Top(kind)), new Vector2(-F.Lead, 0));
                txt.name = "Band Title"; TitleFont.Apply(txt);
            }
            return go;
        }

        public static void Title(GameObject housing, string title)
        {
            var t = housing != null ? housing.transform.Find("Band Title") : null;
            if (t != null) t.GetComponent<Text>().text = title;
        }
    }

    // A framed control: its outline goes round this.
    internal class HousingCard : MonoBehaviour { public GameObject Metal; }

    // What the HUD's panels are made of: a cell with an icon, a name, a line under it and a thin bar.
    internal class HudCell
    {
        public const float H = 46f, BarH = 3f, TextX = 44f, Right = 12f;
        public GameObject Go; public RectTransform Rt; public Image Back, Icon, Fill; public Text Name, Line, Num; public CanvasGroup Group;
        public GameObject Track;

        // textX, right = room for the icon and at the right end.
        public static HudCell Make(string name, Transform parent, float icon, bool number, float textX = TextX, float right = Right)
        {
            var c = new HudCell { Go = Kit.Child(name, parent) };
            c.Rt = (RectTransform)c.Go.transform;
            c.Group = c.Go.AddComponent<CanvasGroup>(); c.Group.blocksRaycasts = false; c.Group.interactable = false;
            var bk = Kit.Place(Kit.Child("Back", c.Go.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            c.Back = bk.AddComponent<Image>(); c.Back.raycastTarget = false; c.Back.color = Theme.Clear;
            var ic = Kit.Child("Icon", c.Go.transform); At(ic, (textX - icon) / 2f, (H - 2f - icon) / 2f, icon, icon);
            c.Icon = ic.AddComponent<Image>(); c.Icon.raycastTarget = false; c.Icon.preserveAspect = true;
            c.Name = Kit.Label(c.Go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(textX, -23f), new Vector2(-right, -1f));
            c.Line = Kit.Label(c.Go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(textX, -40f), new Vector2(-right, -18f));
            KitFitLabel.Attach(c.Name); KitFitLabel.Attach(c.Line);
            if (number) c.Num = Kit.Label(c.Go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-90f, -23f), new Vector2(-right, -1f));
            c.Fill = Bar(c.Go.transform, new Vector2(textX, 2f), new Vector2(-right * 0.75f, 2f + BarH), Theme.TextPrimary);
            c.Track = c.Fill.transform.parent.gameObject;
            return c;
        }

        // Top-left placement in the parent.
        public static void At(GameObject go, float x, float y, float w, float h)
        {
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }

        // A thin horizontal bar along the parent's lower edge.
        public static Image Bar(Transform parent, Vector2 offMin, Vector2 offMax, Color fill)
        {
            var track = Kit.Place(Kit.Child("Track", parent), Vector2.zero, new Vector2(1, 0), offMin, offMax);
            Kit.Img(track, Theme.Thumbnail, false);
            var f = Kit.Place(Kit.Child("Fill", track.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = Kit.Img(f, fill, false);
            img.sprite = Kit.Sprite(Texture2D.whiteTexture); img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal;
            return img;
        }

        public static GameObject Line1(Transform parent, float x, float y, float w, float h)
        {
            var go = Kit.Child("Divider", parent); At(go, x, y, w, h);
            Kit.Img(go, Theme.Divider, false);
            return go;
        }
    }
}
