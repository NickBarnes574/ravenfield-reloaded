#!/usr/bin/env python3
"""Draws the PDA's casing (assets/art/pda-frame.png), our own art: a worn, rugged field terminal seen from the front.

Usage: python3 tools/gen_pda.py            needs numpy and Pillow
The sizes are PdaFrameModel's (reference pixels, 1080 high); tests/PdaTests.cs checks that they match the picture's.
Only the outer CAP pixels left and right have details: the middle is stretched to the screen's width (PdaFrame.cs).
The casing is a picture of a thing, so its greys are shaded from the Surface token instead of being tokens themselves.
"""
import json, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
W, H, CAP = 1920, 1080, 320
SIDE, TOP, BOTTOM, SCREEN_R, OUTER_R = 44, 36, 62, 10, 46
rng = np.random.default_rng(7)
Y, X = np.mgrid[0:H, 0:W].astype(np.float32) + 0.5


def box(x0, y0, x1, y1, r):
    """Signed distance to a rounded box, negative inside."""
    qx = np.abs(X - (x0 + x1) / 2) - (x1 - x0) / 2 + r
    qy = np.abs(Y - (y0 + y1) / 2) - (y1 - y0) / 2 + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def cover(d): return np.clip(0.5 - d, 0, 1)
def smooth(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(cell, stretch=1):
    n = Image.fromarray((rng.random((H // cell + 2, W // (cell * stretch) + 2)) * 255).astype(np.uint8))
    return np.asarray(n.resize((W, H), Image.BICUBIC), np.float32) / 255


outer = box(0, 0, W, H, OUTER_R)
screen = box(SIDE, TOP, W - SIDE, H - BOTTOM, SCREEN_R)

# ---------- height: 1 unit = 1 pixel towards you ----------
z = 9 * smooth(0, 11, -outer)                                   # rounded outer edge
z -= 5 * smooth(9, 1, screen)                                   # slopes down to the glass

# Rubber corner guards: thicker, with grips cut across the corner.
mx, my = np.minimum(X, W - X), np.minimum(Y, H - Y)
guard = np.maximum(np.maximum(mx - 188, my - 150), (mx + my - 250) / 1.414)
guard = np.maximum(guard, np.where(screen > 0, 8 - screen, 99))
z += 4 * smooth(0, 4, -guard)
diag = (mx + my) / 1.414
grip = (np.abs((diag - 78) % 17 - 8.5) < 2.4) & (diag > 78) & (diag < 163) & (guard < -5)
z -= 2.2 * np.asarray(Image.fromarray((grip * 255).astype(np.uint8)).resize((W, H)), np.float32) / 255

# The strip under the screen that the button labels are printed on.
strip = box(196, H - 53, W - 196, H - 9, 9)
z -= 2.6 * smooth(1.5, -1.5, strip)

# Side keys.
keys = [(9, 392, 31, 462), (9, 478, 31, 548), (W - 31, 392, W - 9, 462), (W - 31, 478, W - 9, 548), (W - 31, 564, W - 9, 634)]
key_all = np.full((H, W), 99, np.float32)
for k in keys:
    d = box(*k, 6); key_all = np.minimum(key_all, d)
z -= 2.4 * smooth(4, 1, key_all) * smooth(-1, 1, key_all)       # gap around them
z += 2.2 * smooth(0, 4, -key_all)

# Screws.
screws = [(22, 300), (W - 22, 300), (22, H - 300), (W - 22, H - 300)]
screw = np.full((H, W), 99, np.float32); hexes = np.full((H, W), 99, np.float32)
for i, (cx, cy) in enumerate(screws):
    d = np.hypot(X - cx, Y - cy); screw = np.minimum(screw, d - 9)
    a = np.arctan2(Y - cy, X - cx) + i * 0.4; s = np.pi / 3
    hexes = np.minimum(hexes, d * np.cos((a % s) - s / 2) - 4.4)
z -= 1.8 * smooth(3, 0, screw) * smooth(-2, 0, screw)
z += 1.2 * smooth(0, 2, -screw) - 3.5 * smooth(0.8, -0.8, hexes)

# A small window for the status light.
led = box(W - 236, 13, W - 206, 23, 5)
z -= 2 * smooth(1.5, -1, led)

# Lettering pressed into the case.
def text(s, x, y, size, track):
    im = Image.new("L", (W, H)); d = ImageDraw.Draw(im)
    f = ImageFont.truetype(os.path.join(ROOT, "assets/fonts/BarlowCondensed-SemiBold.ttf"), size)
    for ch in s:
        d.text((x, y), ch, font=f, fill=255, anchor="lm"); x += f.getlength(ch) + track
    return np.asarray(im, np.float32) / 255
ink = text("RELOADED", 206, 18, 19, 3.2) + text("FT-7  FIELD TERMINAL", 312, 18.5, 14, 2.0) * 0.8
im = Image.new("L", (W, H)); d = ImageDraw.Draw(im)
def mark(k, draw): draw((k[0] + k[2]) / 2, (k[1] + k[3]) / 2)
mark(keys[2], lambda x, y: (d.arc((x - 5, y - 5, x + 5, y + 5), -55, 235, fill=255, width=2), d.line((x, y - 7, x, y - 1), fill=255, width=2)))
mark(keys[3], lambda x, y: (d.line((x - 5, y, x + 5, y), fill=255, width=2), d.line((x, y - 5, x, y + 5), fill=255, width=2)))
mark(keys[4], lambda x, y: d.line((x - 5, y, x + 5, y), fill=255, width=2))
mark(keys[0], lambda x, y: d.ellipse((x - 4, y - 4, x + 4, y + 4), outline=255, width=2))
mark(keys[1], lambda x, y: d.rectangle((x - 4, y - 4, x + 4, y + 4), outline=255, width=2))
ink = np.clip(ink + np.asarray(im, np.float32) / 255, 0, 1)

# ---------- light from above, a little from the left ----------
fine = noise(2) * 0.6 + noise(3) * 0.4
gy, gx = np.gradient(z + fine * 0.55)
light = 1 + np.clip(-(gx * -0.28 + gy * -0.62), -0.62, 1.1)
colors = json.load(open(os.path.join(ROOT, "docs/ui-design-tokens.json")))["colors"]
def token(name): return np.array([int(colors[name][i:i + 2], 16) for i in (1, 3, 5)], np.float32)
base = token("Surface") * 1.12
col = np.ones((H, W, 3), np.float32) * base
rub = smooth(0, 1.5, -guard)[..., None]
col = col * (1 - rub) + base * 0.62 * rub                        # rubber is darker
col = np.where((key_all < 0)[..., None], base * 0.78, col)
col = np.where((screw < 0)[..., None], base * 1.5, col)
col = np.where((strip < 0)[..., None], base * 0.66, col)
col = np.where((led < 0)[..., None], base * 0.3, col)
col *= light[..., None]
col *= (0.93 + 0.14 * noise(90))[..., None]                      # uneven, handled plastic

# Wear: paint gone along the edges that get knocked, fine scratches, a little dust.
ridge = smooth(9, 5, -outer) * smooth(0.5, 3, -outer) * smooth(-1, 1, guard)
edge = ridge + 0.55 * smooth(2.5, 0.5, np.abs(key_all + 2)) + 0.35 * smooth(2, 0.5, np.abs(strip))
chips = noise(34) * 0.5 + noise(6) * 0.32 + noise(3) * 0.18
worn = np.clip(edge, 0, 1) * smooth(0.555, 0.60, chips) + 0.22 * ridge     # bare spots, and a rubbed shine all along the edge
scr = Image.new("L", (W, H)); d = ImageDraw.Draw(scr)
for _ in range(330):
    x, y = rng.integers(0, W), rng.integers(0, H)
    if CAP + 20 < x < W - CAP - 20 and rng.random() < 0.6: continue
    a = rng.normal(0.5, 0.5); n = rng.integers(8, 46)
    d.line((x, y, x + n * np.cos(a), y + n * np.sin(a)), fill=int(rng.integers(30, 120)))
wear = np.clip(worn * 0.8 + np.asarray(scr, np.float32) / 255 * 0.35, 0, 1)[..., None]
col = col * (1 - wear) + token("TextSecondary") * 0.72 * wear
col = col * (1 - ink[..., None] * 0.62) + token("TextSecondary") * ink[..., None] * 0.62
col = np.where((screen < 5)[..., None], 6, col)                  # black rim of the display

# ---------- alpha: the casing, then the shadow it throws on the glass ----------
shade = 0.55 * smooth(-22, 0, screen) ** 2
top_shade = 0.35 * smooth(TOP + 34, TOP, Y) * cover(screen)
glass = np.clip(shade + top_shade, 0, 0.8)
a = np.where(screen > 0, 1.0, glass) * (1 - cover(screen)) + glass * cover(screen)
rgb = col * (1 - cover(screen))[..., None]
a *= cover(outer)
rgb = np.round(np.clip(rgb, 0, 255) / 2) * 2                     # even steps: half the file size, no visible difference
out = np.dstack([rgb, np.clip(a, 0, 1) * 255]).round().astype(np.uint8)
path = os.path.join(ROOT, "assets/art/pda-frame.png")
Image.fromarray(out, "RGBA").save(path)
print(path, os.path.getsize(path) // 1024, "KB")
