// The PDA as a thing you hold (Nick, 27 Dec 16:44 UTC): a worn casing around the live view, glass with a faint reflection, a status
// light and the screen coming on. Rules and sizes: PdaFrameModel (tested). The casing is one picture, drawn by tools/gen_pda.py; the
// raised tablet and the live view wear the same one, so nothing changes when the camera reaches the screen.
// No picture (it failed to load) = the PDA as it was, without a casing.
using UnityEngine;
using F = RavenfieldController.PdaFrameModel;

namespace RavenfieldController
{
    internal static class PdaFrame
    {
        static Texture2D glare;
        internal static Texture2D Art { get { return Glyphs.Resource("art.pda-frame.png"); } }

        // The light on the glass: soft slanted bands, over the picture and its icons.
        static Texture2D Glare()
        {
            if (glare != null) return glare;
            const int W = 128, H = 72;
            glare = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++) glare.SetPixel(x, y, Theme.White(F.Glare((x + 0.5f) / W, 1f - (y + 0.5f) / H)));
            glare.Apply();
            return glare;
        }
        // w, h: the screen in reference pixels (the caller's GUI.matrix).
        internal static void Glass(float w, float h) { GUI.DrawTexture(new Rect(0f, 0f, w, h), Glare()); }

        internal static void Case(float w, float h, Color light)
        {
            var art = Art; if (art == null) return;
            // Behind the rounded corners there is nothing: a black border whose inner edge is just under the casing's.
            const float B = Tokens.Space.XXL;
            GUI.DrawTexture(new Rect(-B, -B, w + 2f * B, h + 2f * B), Pda.white, ScaleMode.StretchToFill, true, 0, Theme.Shadow(1f), B + 2f, B + F.OuterRadius);
            float cap = F.Cap, u = F.Cap / Tokens.ReferenceWidth;
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, cap, h), art, new Rect(0f, 0f, u, 1f));
            GUI.DrawTextureWithTexCoords(new Rect(cap, 0f, w - 2f * cap, h), art, new Rect(u, 0f, 1f - 2f * u, 1f));
            GUI.DrawTextureWithTexCoords(new Rect(w - cap, 0f, cap, h), art, new Rect(1f - u, 0f, u, 1f));
            // The status light in its window, with a little glow.
            var at = new Rect(w - F.LightRight, F.LightTop, F.LightWidth, F.LightHeight);
            Pda.Box(new Rect(at.x - 5f, at.y - 5f, at.width + 10f, at.height + 10f), Theme.Alpha(light, 0.16f), 10f);
            Pda.Box(at, light, F.LightHeight / 2f);
        }

        // ================================================================ the tablet he raises
        static Material dark, dim; static Material casing; static readonly Mesh[] cuts = new Mesh[3]; static Transform top, bottom, veil; static float tall, middle;

        // Parts of the tablet, whose picture fills w x h meters, -z towards the face. The picture is transparent-queue 3000 (its scan
        // lines); what lies on it is drawn after it in this order.
        internal static bool Wear(System.Func<PrimitiveType, Vector3, Vector3, GameObject> part, float w, float h)
        {
            top = bottom = null;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default"); var art = Art;
            if (shader == null || art == null) return false;
            float px = h / Tokens.ReferenceHeight, wide = w - 2f * F.Side * px;          // meters per reference pixel
            tall = h - (F.Top + F.Bottom) * px; middle = (F.Bottom - F.Top) / 2f * px;
            // The screen is off at first: two dark halves that open from the middle.
            if (dark == null) dark = new Material(shader) { renderQueue = 3001 };
            top = Quad(part, dark, 0f, middle, wide, tall / 2f, -0.0007f); bottom = Quad(part, dark, 0f, middle, wide, tall / 2f, -0.0007f);
            veil = Quad(part, dim == null ? dim = new Material(shader) { renderQueue = 3001 } : dim, 0f, middle, wide, tall, -0.0006f);
            Power(0f);
            float cap = F.Cap * px, u = F.Cap / Tokens.ReferenceWidth;
            if (casing == null) casing = new Material(shader) { mainTexture = art, renderQueue = 3002 };
            Cut(Quad(part, casing, -w / 2f + cap / 2f, 0f, cap, h, -0.001f).gameObject, ref cuts[0], new Rect(0f, 0f, u, 1f));
            Cut(Quad(part, casing, 0f, 0f, w - 2f * cap, h, -0.001f).gameObject, ref cuts[1], new Rect(u, 0f, 1f - 2f * u, 1f));
            Cut(Quad(part, casing, w / 2f - cap / 2f, 0f, cap, h, -0.001f).gameObject, ref cuts[2], new Rect(1f - u, 0f, u, 1f));
            return true;
        }
        // Shows this part of the texture on a quad. In the mesh, because Sprites/Default ignores a material's texture scale and offset.
        // The mesh is kept for the next time.
        internal static void Cut(GameObject quad, ref Mesh cut, Rect uv)
        {
            var f = quad.GetComponent<MeshFilter>();
            if (cut == null)
            {
                cut = Object.Instantiate(f.sharedMesh); var at = cut.uv;
                for (int i = 0; i < at.Length; i++) at[i] = new Vector2(uv.x + at[i].x * uv.width, uv.y + at[i].y * uv.height);
                cut.uv = at;
            }
            f.sharedMesh = cut;
        }
        static Transform Quad(System.Func<PrimitiveType, Vector3, Vector3, GameObject> part, Material m, float x, float y, float w, float h, float z)
        {
            var g = part(PrimitiveType.Quad, new Vector3(x, y, z), new Vector3(w, h, 1f)); g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        // Every frame while he raises it: seconds since he started.
        internal static void Power(float t)
        {
            if (top == null || bottom == null || veil == null) return;
            float shut = 1f - F.Open(t), half = tall / 2f * shut;
            dark.color = Theme.Shadow(1f); dim.color = Theme.Shadow(1f - F.Backlight(t));
            top.gameObject.SetActive(shut > 0f); bottom.gameObject.SetActive(shut > 0f); veil.gameObject.SetActive(t < F.OnSeconds);
            top.localScale = bottom.localScale = new Vector3(top.localScale.x, half, 1f);
            top.localPosition = new Vector3(0f, middle + tall / 2f - half / 2f, top.localPosition.z);
            bottom.localPosition = new Vector3(0f, middle - tall / 2f + half / 2f, bottom.localPosition.z);
        }
    }
}
