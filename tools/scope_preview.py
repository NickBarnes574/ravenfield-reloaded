"""What you see through each scope, without the game. First: SCOPES_OUT=<folder> ./tests/run.sh, which writes the triangles.
Usage: scope_preview.py <folder> <background picture> <out.jpg> name[:crop] ...    (name = scope-zoom, e.g. mk5-12.0; crop = part of the background shown)"""
import struct, sys, numpy as np
from PIL import Image, ImageDraw
W, H, S = 1280, 720, 3
def load(p):
    b = open(p, 'rb').read(); n, t = struct.unpack('<ii', b[:8]); v = np.frombuffer(b, '<f4', n * 6, 8).reshape(-1, 6); return v, np.frombuffer(b, '<i4', t, 8 + n * 24).reshape(-1, 3)
def draw(img, pic):
    """triangles in order, colors and alpha blended across each one"""
    v, T = pic; R = .92 * H * S / 2; X = W * S / 2 + v[:, 0] * R; Y = H * S / 2 - v[:, 1] * R
    for a, b, c in T:
        x0, x1 = max(0, int(min(X[a], X[b], X[c]))), min(W * S - 1, int(max(X[a], X[b], X[c])) + 1); y0, y1 = max(0, int(min(Y[a], Y[b], Y[c]))), min(H * S - 1, int(max(Y[a], Y[b], Y[c])) + 1)
        if x0 > x1 or y0 > y1: continue
        d = (Y[b] - Y[c]) * (X[a] - X[c]) + (X[c] - X[b]) * (Y[a] - Y[c])
        if abs(d) < 1e-9: continue
        px, py = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
        u = ((Y[b] - Y[c]) * (px - X[c]) + (X[c] - X[b]) * (py - Y[c])) / d; w = ((Y[c] - Y[a]) * (px - X[c]) + (X[a] - X[c]) * (py - Y[c])) / d; z = 1 - u - w; m = (u >= 0) & (w >= 0) & (z > 0)
        if not m.any(): continue
        k = (u[..., None] * v[a, 2:] + w[..., None] * v[b, 2:] + z[..., None] * v[c, 2:]).astype('f4'); s = img[y0:y1 + 1, x0:x1 + 1]; al = (k[..., 3:] * m[..., None]).clip(0, 1); s[:] = s * (1 - al) + k[..., :3] * al
def view(folder, bg, name, crop):
    b = Image.open(bg).convert('RGB'); w = int(b.width * crop); h = w * 9 // 16; cx, cy = b.width // 2, int(b.height * .47)
    img = np.asarray(b.crop((cx - w // 2, cy - h // 2, cx + w // 2, cy + h // 2)).resize((W * S, H * S), Image.LANCZOS)).astype('f4') / 255
    own = 'pas13-' if name.startswith('pas13') else ''      # a screen, not a lens
    for n in (name, own + 'shadow', own + 'housing'): draw(img, load(f'{folder}/{n}.tri'))
    return Image.fromarray((img.clip(0, 1) * 255).astype('u1')).resize((W, H), Image.BOX)
if __name__ == '__main__':
    folder, bg, out, names = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]; c = 2 if len(names) > 1 else 1; sheet = Image.new('RGB', (W * c, H * -(-len(names) // c)))
    for i, n in enumerate(names):
        n, _, k = n.partition(':'); sheet.paste(view(folder, bg, n, float(k or 1)), (i % c * W, i // c * H))
    sheet.save(out, quality=92)
