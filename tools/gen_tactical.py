#!/usr/bin/env python3
"""Render the Lucide Tactical 2.0 library (assets/tactical/SVG, Nick's package of 15 Dec 2026) to the white PNGs the
game embeds (assets/icons/tactical/, resource icons.tactical.<name>.png, loaded with Icons.Get("tactical.<name>")).

    pip install cairosvg pillow     # dev only; the game never renders SVG
    python3 tools/gen_tactical.py

- Tier 1 icons (24 x 24 grid): 128 px, plus a backing (the icon grown 7 px, white) in backing/ for markers drawn over
  the world (tinted dark at 55 %, like the reticle backings).
- reloaded/: two markers the library lacks (enemy triangle; drone = Lucide 1.90.0 "drone"), rendered like Tier 1.
- Reticles: 128 px, drawn 1:1 at 1080p (library rule), with the library's own backing files.
- Tier 2 vehicle silhouettes: 256 x 128 (vehicle browser fallback when a vehicle has no rendered picture).
cairosvg matches the library's own PNG exports (checked 15 Dec: alpha difference 0 on Tier 1, at most 29/255 on edges).
"""
import io, os
import cairosvg
from PIL import Image, ImageFilter

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
src = os.path.join(root, "assets", "tactical", "SVG")
out = os.path.join(root, "assets", "icons", "tactical")
os.makedirs(os.path.join(out, "backing"), exist_ok=True)

def render(svg, w, h):
    return Image.open(io.BytesIO(cairosvg.svg2png(url=svg, output_width=w, output_height=h))).convert("RGBA")

def save(im, path):
    im.save(path)
    return os.path.getsize(path)

total = n = 0
for coll in ("tier1-icons/vehicles", "tier1-icons/loadout", "tier1-icons/tactical", "reloaded"):
    d = os.path.join(src, coll)
    for f in sorted(os.listdir(d)):
        if not f.endswith(".svg"): continue
        name = f[:-4]
        im = render(os.path.join(d, f), 128, 128)
        total += save(im, os.path.join(out, name + ".png")); n += 1
        a = im.getchannel("A").filter(ImageFilter.MaxFilter(15))   # 7 px all round
        b = Image.new("RGBA", im.size, (255, 255, 255, 0)); b.putalpha(a)
        total += save(b, os.path.join(out, "backing", name + ".png")); n += 1
d = os.path.join(src, "reticles")
for f in sorted(os.listdir(d)):
    if not f.endswith(".svg"): continue
    total += save(render(os.path.join(d, f), 128, 128), os.path.join(out, f[:-4] + ".png")); n += 1
    total += save(render(os.path.join(d, "backing", f[:-4] + "-backing.svg"), 128, 128), os.path.join(out, "backing", f[:-4] + ".png")); n += 1
d = os.path.join(src, "tier2-selection", "vehicles")
for f in sorted(os.listdir(d)):
    if f.endswith(".svg"): total += save(render(os.path.join(d, f), 256, 128), os.path.join(out, f[:-4] + ".png")); n += 1
print("rendered %d files, %.1f KB" % (n, total / 1024.0))
