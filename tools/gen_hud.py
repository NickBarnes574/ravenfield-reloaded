#!/usr/bin/env python3
"""Draws the worn housings of the HUD panels and the menus (assets/art/hud-housing.png, hud-strip.png, hud-frame.png, hud-screw.png), our own art in the
PDA casing's material (tools/gen_pda.py): painted metal, rubber corners, bare edges.

Usage: python3 tools/gen_hud.py            needs numpy and Pillow
Sizes are HudFrameModel's (canvas units, drawn at SCALE pixels per unit); tests/HudFrameTests.cs checks that they match.
A panel is cut out of the picture, never stretched (HudFrameModel.Cut): the right and lower CAP units come from the
picture's right and lower edges, the rest from its upper left. A panel larger than the picture (menus) repeats the
stretch between two corners, every other time mirrored, so the joints don't show.
"""
import json, os
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCALE = 1.5
RADIUS, GLASS_R = 12, 6
HOUSING = dict(size=(560, 560), border=(13, 25, 13, 13), guard=46)     # border: left, top, right, bottom
STRIP = dict(size=(1100, 240), border=(30, 7, 30, 7), guard=22)
FRAME = dict(size=(560, 560), border=(13, 13, 13, 13), guard=46)       # menus: panels with their own heading, pictures
SCREW = 14
colors = json.load(open(os.path.join(ROOT, "docs/ui-design-tokens.json")))["colors"]
def token(name): return np.array([int(colors[name][i:i + 2], 16) for i in (1, 3, 5)], np.float32)
BASE, GREY = token("Surface") * 1.12, token("TextSecondary")


def smooth(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def draw(name, size, border, guard, screws, seed, calm=False):
    rng = np.random.default_rng(seed)
    w, h = size
    W, H = round(w * SCALE), round(h * SCALE)
    Y, X = np.mgrid[0:H, 0:W].astype(np.float32)
    X, Y = (X + 0.5) / SCALE, (Y + 0.5) / SCALE

    def box(x0, y0, x1, y1, r):
        qx, qy = np.abs(X - (x0 + x1) / 2) - (x1 - x0) / 2 + r, np.abs(Y - (y0 + y1) / 2) - (y1 - y0) / 2 + r
        return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r

    def noise(cell):
        c = max(1, cell * SCALE)
        n = Image.fromarray((rng.random((int(H / c) + 3, int(W / c) + 3)) * 255).astype(np.uint8))
        return np.asarray(n.resize((W, H), Image.BICUBIC), np.float32) / 255

    def cover(d): return np.clip(0.5 - d * SCALE, 0, 1)

    l, t, r, b = border
    outer, glass = box(0, 0, w, h, RADIUS), box(l, t, w - r, h - b, GLASS_R)
    mx, my = np.minimum(X, w - X), np.minimum(Y, h - Y)

    # Height, 1 = one unit towards you: rounded outer edge, slope down to the glass, rubber corner guards with grips.
    z = 4.5 * smooth(0, 4.5, -outer) - 2.5 * smooth(3.5, 0, glass)
    g = np.maximum(np.maximum(mx, my) - guard, (mx + my - guard * 1.25) / 1.414)
    g = np.maximum(g, np.where(glass > 0, 1.5 - glass, 99))
    diag = (mx + my) / 1.414
    z += 2.4 * smooth(0, 2, -g) - 1.3 * ((np.abs((diag - 9) % 7 - 3.5) < 1.1) & (diag > 13) & (diag < 30) & (g < -2))
    screw = np.full_like(X, 99); hexes = np.full_like(X, 99)
    for i, (cx, cy) in enumerate(screws):
        d = np.hypot(X - cx, Y - cy); a = np.arctan2(Y - cy, X - cx) + i * 0.5; s = np.pi / 3
        screw = np.minimum(screw, d - 5); hexes = np.minimum(hexes, d * np.cos((a % s) - s / 2) - 2.4)
    z += 1.2 * smooth(0, 1.5, -screw) - 1.5 * smooth(1.6, 0, screw) * smooth(-1, 0, screw) - 2.5 * smooth(0.5, -0.5, hexes)

    # Light from above, a little from the left.
    gy, gx = np.gradient(z * SCALE + (noise(1) * 0.6 + noise(1.5) * 0.4) * 0.5)
    light = 1 + np.clip(gx * 0.28 + gy * 0.62, -0.62, 1.1)
    rub = smooth(0, 0.8, -g)[..., None]
    col = np.ones((H, W, 3), np.float32) * BASE * (1 - rub) + BASE * 0.6 * rub
    col = np.where((screw < 0)[..., None], BASE * 1.6, col) * light[..., None] * (0.9 + 0.2 * noise(40))[..., None]

    # Wear: paint gone along the outer edge, a few scratches.
    ridge = smooth(6, 2.5, -outer) * smooth(0.2, 1.2, -outer) * (0.35 + 0.65 * smooth(-1, 1, g))
    chips = noise(17) * 0.5 + noise(3.2) * 0.32 + noise(1.6) * 0.18
    if calm: chips = noise(46) * 0.34 + noise(17) * 0.26 + noise(3.2) * 0.26 + noise(1.6) * 0.14    # fewer, larger bare spots on long edges
    worn = ridge * (smooth(0.565, 0.625, chips) if calm else smooth(0.54, 0.60, chips)) + 0.22 * ridge
    scr = Image.new("L", (W, H)); d = ImageDraw.Draw(scr)
    for _ in range(int(w * h / 420)):
        x, y, a, n = rng.integers(0, W), rng.integers(0, H), rng.normal(0.5, 0.5), rng.integers(4, 19) * SCALE
        d.line((x, y, x + n * np.cos(a), y + n * np.sin(a)), fill=int(rng.integers(40, 130)))
    wear = np.clip(worn * 0.85 + np.asarray(scr, np.float32) / 255 * 0.35, 0, 1)[..., None]
    col = col * (1 - wear) + GREY * 0.78 * wear
    col = np.where((glass < 1)[..., None], 6, col)                       # black rim of the glass

    # The glass itself is the panel's own fill (it follows the HUD opacity setting): here only the shadow on it.
    hole = cover(glass)
    a = ((1 - hole) + hole * 0.45 * smooth(-12, 0, glass)) * cover(outer)
    rgb = np.round(np.clip(col * (1 - hole)[..., None], 0, 255) / 2) * 2  # even steps: a smaller file, no visible difference
    save(name, np.dstack([rgb, np.round(a * 255)]))


def save(name, px):
    path = os.path.join(ROOT, "assets/art", name)
    Image.fromarray(px.astype(np.uint8), "RGBA").save(path, optimize=True)
    print(path, os.path.getsize(path) // 1024, "KB")


def draw_screw():
    """The strip's screws, half way up the caps of a panel whose height varies."""
    n = round(SCREW * 3)
    Y, X = np.mgrid[0:n, 0:n].astype(np.float32); X, Y = (X + 0.5) / 3 - SCREW / 2, (Y + 0.5) / 3 - SCREW / 2
    d = np.hypot(X, Y); a = np.arctan2(Y, X) + 0.3; s = np.pi / 3
    hexes = d * np.cos((a % s) - s / 2) - 2.4
    z = 1.2 * smooth(0, 1.5, 5 - d) - 1.5 * smooth(6.6, 5, d) * smooth(4, 5, d) - 2.5 * smooth(0.5, -0.5, hexes)
    gy, gx = np.gradient(z * 3)
    col = np.where((d < 5)[..., None], BASE * 1.6, 8) * (1 + np.clip(gx * 0.28 + gy * 0.62, -0.62, 1.1))[..., None]
    save("hud-screw.png", np.dstack([np.clip(col, 0, 255), np.where(d < 5, 1, 0.6 * smooth(6.6, 5, d)) * 255]))


w = HOUSING["size"][0]
draw("hud-housing.png", screws=[(32, 12.5), (w - 28, 12.5)], seed=11, **HOUSING)
draw("hud-strip.png", screws=[], seed=12, **STRIP)
draw("hud-frame.png", screws=[], seed=13, calm=True, **FRAME)
draw_screw()
