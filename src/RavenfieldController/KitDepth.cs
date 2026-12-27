// Depth for everything rounded (approved by Nick 27 Dec 2026): light from above, a light top edge and a soft shadow, added to
// the image's own mesh. No extra objects or textures: rf_round, the shadow and the edge share one atlas (DepthModel). The
// image's color is untouched, so code that reads it (MenuNav, Selectable tints) works as before.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class KitDepth : BaseMeshEffect
    {
        public DepthLevel Level;
        public bool Moves;              // our own control: may rise with the highlight (KitMotion)
        public Transform Zoom;          // picture that grows a little with the highlight; default = the card's own
        float lift;
        public float Lift { get { return lift; } set { if (Mathf.Abs(value - lift) < 0.001f) return; lift = value; if (graphic != null) graphic.SetVerticesDirty(); } }

        public static void On(Image img, float radius, bool moves)
        {
            var d = img.GetComponent<KitDepth>() ?? img.gameObject.AddComponent<KitDepth>();
            d.Level = DepthModel.LevelOf(radius); d.Moves = moves;
        }

        static readonly List<UIVertex> own = new List<UIVertex>();
        static readonly List<DepthQuad> under = new List<DepthQuad>(), over = new List<DepthQuad>();

        public override void ModifyMesh(VertexHelper vh)
        {
            var img = graphic as Image;
            if (!IsActive() || img == null || img.type != Image.Type.Sliced || img.sprite == null || img.sprite.name != "rf_round") return;
            Color c = img.color;
            Rect r = img.rectTransform.rect;
            int n = vh.currentVertCount;
            if (c.a < 0.02f || n == 0 || n % 4 != 0 || Mathf.Min(r.width, r.height) < DepthModel.MinSize) return;
            // A clipping shape is a hole things sit in, not a surface; a stencil mask would also cut to its shadow.
            if (GetComponent<Mask>() != null || GetComponent<RectMask2D>() != null) return;

            bool bright = DepthModel.Bright(c.r, c.g, c.b);
            own.Clear(); under.Clear(); over.Clear();
            for (int i = 0; i < n; i++)
            {
                var v = new UIVertex();
                vh.PopulateUIVertex(ref v, i);
                float t = (v.position.y - r.yMin) / r.height;
                v.color = new Color32(Byte(DepthModel.Shade(c.r, t, bright)), Byte(DepthModel.Shade(c.g, t, bright)), Byte(DepthModel.Shade(c.b, t, bright)), v.color.a);
                own.Add(v);
            }
            float blur, drop, alpha;
            DepthModel.ShadowOf(Level, lift, out blur, out drop, out alpha);
            // Glass (see-through buttons over game art) keeps its light but casts no shadow that would show through it.
            if (c.a >= 0.5f) DepthModel.AddShadow(under, r.xMin, r.yMin, r.xMax, r.yMax, Kit.CornerOf(img), blur, drop, alpha * c.a, c.a < 0.99f);
            DepthModel.AddLight(over, r.xMin, r.yMin, r.xMax, r.yMax, img.pixelsPerUnitMultiplier, (bright ? Tokens.Depth.EdgeLightBright : Tokens.Depth.EdgeLight) * c.a);

            // Same order as drawn: shadow, the image, the light edge.
            vh.Clear();
            foreach (var q in under) Add(vh, q, Theme.Shadow(q.A));
            for (int i = 0; i < n; i += 4)
            {
                int at = vh.currentVertCount;
                for (int k = 0; k < 4; k++) vh.AddVert(own[i + k]);
                vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at + 2, at + 3, at);     // as Image writes its own quads
            }
            foreach (var q in over) Add(vh, q, Theme.White(q.A));
        }

        static byte Byte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        static void Add(VertexHelper vh, DepthQuad q, Color c)
        {
            int at = vh.currentVertCount;
            Color32 c32 = c;
            vh.AddVert(new Vector3(q.X0, q.Y0), c32, new Vector2(q.U0, q.V0));
            vh.AddVert(new Vector3(q.X0, q.Y1), c32, new Vector2(q.U0, q.V1));
            vh.AddVert(new Vector3(q.X1, q.Y1), c32, new Vector2(q.U1, q.V1));
            vh.AddVert(new Vector3(q.X1, q.Y0), c32, new Vector2(q.U1, q.V0));
            vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at + 2, at + 3, at);
        }
    }
}
