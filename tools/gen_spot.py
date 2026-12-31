#!/usr/bin/env python3
"""Draw the spotting indicators' arcs (assets/art/spot-*.png, white, tinted by SpotIndicators.cs). Sizes match SpotModel.cs.

    pip install cairosvg     # dev only
    python3 tools/gen_spot.py

enemy = a curved arrow, thick in the middle with a point outward; sensor = five segments between two end brackets (cameras, sentry
guns). -back = the same grown by 2.5 for the dark edge.
"""
import math, os
import cairosvg

R, W, H, FROM, SCALE = 200.0, 200, 72, 166, 3
out = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "assets", "art")

def at(r, a): return "%.3f %.3f" % (W / 2 + r * math.sin(math.radians(a)), FROM + H - r * math.cos(math.radians(a)))
def band(a0, a1, ri, ro, n=48):
    s = [a0 + (a1 - a0) * i / n for i in range(n + 1)]
    return "M" + "L".join([at(ro(a), a) for a in s] + [at(ri(a), a) for a in reversed(s)]) + "Z"

HALF = 24.0
enemy = band(-HALF, HALF, lambda a: R + 2.5 * abs(a) / HALF, lambda a: R + 4 + 7 * (1 - abs(a) / HALF) + 15 * max(0, 1 - abs(a) / 5))
sensor = "".join(band(c - 3.9, c + 3.9, lambda a: R, lambda a: R + 10) for c in (-19.2, -9.6, 0, 9.6, 19.2)) \
    + band(-HALF - 1.2, -HALF, lambda a: R - 12, lambda a: R + 10) + band(HALF, HALF + 1.2, lambda a: R - 12, lambda a: R + 10)
for name, d in (("enemy", enemy), ("sensor", sensor)):
    for suffix, extra in (("", ""), ("-back", ' stroke="#fff" stroke-width="5" stroke-linejoin="round"')):
        svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d"><path d="%s" fill="#fff"%s/></svg>' % (W, H, d, extra)
        p = os.path.join(out, "spot-%s%s.png" % (name, suffix))
        cairosvg.svg2png(bytestring=svg.encode(), write_to=p, output_width=W * SCALE, output_height=H * SCALE)
        print(os.path.basename(p), os.path.getsize(p))
