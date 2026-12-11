#!/usr/bin/env python3
"""Render assets/icons/src/*.svg (pinned Lucide, see icons.json) to white-on-transparent PNGs in assets/icons/.

    pip install cairosvg     # dev only; the game never renders SVG
    python3 tools/gen_icons.py [size]      # default: icons.json "size"

PNG names are the stable Reloaded ids (icons.json keys), embedded by build.sh as icons.<id>.png.
The game tints them through Theme colors (white source x tint) and loads them with mipmaps.
"""
import json, os, sys
import cairosvg

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
d = os.path.join(root, "assets", "icons")
reg = json.load(open(os.path.join(d, "icons.json")))
size = int(sys.argv[1]) if len(sys.argv) > 1 else reg["size"]
out = sys.argv[2] if len(sys.argv) > 2 else d
total = 0
for ident, upstream in reg["icons"].items():
    svg = open(os.path.join(d, "src", upstream + ".svg")).read().replace("currentColor", "#FFFFFF")
    path = os.path.join(out, ident + ".png")
    cairosvg.svg2png(bytestring=svg.encode(), write_to=path, output_width=size, output_height=size)
    total += os.path.getsize(path)
print("rendered %d icons at %d px, %.1f KB" % (len(reg["icons"]), size, total / 1024.0))
