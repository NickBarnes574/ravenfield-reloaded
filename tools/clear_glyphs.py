#!/usr/bin/env python3
"""Makes the shoulder, trigger and stick prompts readable at HUD size (Nick 27 Dec 2026).

Input: Arks' original button art (CC BY 4.0) from commit 8766607. Shape and button edge stay; the plate is made even and a
little lighter, and the grey lettering is redrawn larger in white Roboto Bold. D-pad pictures get lighter arms and a white
pressed arm. Usage: clear_glyphs.py <Roboto-Bold .ttf/.woff2>   (writes assets/glyphs; needs Pillow, fonttools + brotli)"""
import io, os, subprocess, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = "8766607"
PLATE, EDGE, WHITE = (66, 66, 68), (108, 108, 110), (255, 255, 255)     # the greys of the same pack's A button, a step lighter
LABELS = {"xbox": {"LB": "LB", "RB": "RB", "LT": "LT", "RT": "RT", "L3": "LS", "R3": "RS"},
          "ps": {"LB": "L1", "RB": "R1", "LT": "L2", "RT": "R2"}}


def original(style, name):
    data = subprocess.run(["git", "-C", ROOT, "show", f"{SOURCE}:assets/glyphs/{style}/{name}.png"], check=True, capture_output=True).stdout
    return Image.open(io.BytesIO(data)).convert("RGBA")


def lettered(im, text, font_path):
    w, h = im.size
    alpha = im.getchannel("A")
    # Edge: the shape minus the shape shrunk by 7 px (of 128).
    pad = Image.new("L", (w + 40, h + 40), 0); pad.paste(alpha, (20, 20))
    inner = pad.filter(ImageFilter.MinFilter(15)).filter(ImageFilter.GaussianBlur(0.8)).crop((20, 20, 20 + w, 20 + h))
    out = Image.new("RGBA", (w, h), EDGE + (0,))
    out.paste(EDGE + (255,), (0, 0, w, h)); out.paste(PLATE + (255,), (0, 0, w, h), inner)
    # As large as fits: 74 to 80% of the width, 62% of the height.
    size = 10
    while True:
        b = ImageFont.truetype(font_path, size + 1).getbbox(text)
        if b[2] - b[0] > w * (0.74 if w >= h else 0.8) or b[3] - b[1] > h * 0.62: break
        size += 1
    f = ImageFont.truetype(font_path, size); b = f.getbbox(text)
    ImageDraw.Draw(out).text(((w - b[2] - b[0]) / 2, (h - b[3] - b[1]) / 2), text, font=f, fill=WHITE + (255,))
    out.putalpha(alpha)
    return out


def dpad(im):
    # Brightness curve: housing, arms and the pressed arm move apart; white arrows stay white.
    r = im.convert("RGB").convert("L")
    points = [(0, 40), (40, 58), (66, 104), (88, 235), (255, 245)]
    lut = []
    for v in range(256):
        for (a, x), (b, y) in zip(points, points[1:]):
            if a <= v <= b: lut.append(round(x + (y - x) * (v - a) / (b - a))); break
    g = r.point(lut)
    return Image.merge("RGBA", (g, g, g, im.getchannel("A")))


def main():
    font = sys.argv[1]
    if font.endswith("woff2"):
        from fontTools.ttLib import TTFont
        f = TTFont(font); f.flavor = None; font = "/tmp/clear_glyphs_font.ttf"; f.save(font)
    for style, labels in LABELS.items():
        for name, text in labels.items():
            lettered(original(style, name), text, font).save(os.path.join(ROOT, "assets/glyphs", style, name + ".png"))
        for name in ("DUp", "DDown", "DLeft", "DRight", "DLR", "DAll"):
            dpad(original(style, name)).save(os.path.join(ROOT, "assets/glyphs", style, name + ".png"))


main()
