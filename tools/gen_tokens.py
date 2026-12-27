#!/usr/bin/env python3
"""Generate src/RavenfieldController/Tokens.cs from docs/ui-design-tokens.json.

The JSON is the design system's token file (authoritative). Run this after an approved token change:
    python3 tools/gen_tokens.py
tests/TokenTests.cs fails if Tokens.cs and the JSON disagree.
"""
import json, os, re

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
tok = json.load(open(os.path.join(root, "docs", "ui-design-tokens.json")))

def ident(k):
    return k[0].upper() + k[1:]

out = []
w = out.append
w("// GENERATED from docs/ui-design-tokens.json by tools/gen_tokens.py. Do not edit by hand.")
w("// Pure C# (no Unity) so the unit tests can check it against the JSON. Theme.cs turns these into Colors.")
w("namespace RavenfieldController")
w("{")
w("    public static class Tokens")
w("    {")
w('        public const string Revision = "%s";' % tok["revision"])
w("        public const float ReferenceWidth = %df, ReferenceHeight = %df;" % (tok["referenceCanvas"]["width"], tok["referenceCanvas"]["height"]))
w("")
w("        // sRGB hex, 0xRRGGBB.")
w("        public static class Colors")
w("        {")
for k, v in tok["colors"].items():
    w("            public const int %s = 0x%s;" % (ident(k), v.lstrip("#").upper()))
w("        }")
w("")
w("        // Spacing scale (reference pixels).")
w("        public static class Space")
w("        {")
names = ["XS", "S", "M", "L", "XL", "XXL", "XXXL"]
for n, v in zip(names, tok["spacing"]):
    w("            public const float %s = %d;" % (n, v))
w("        }")
w("")
w("        public static class Metrics")
w("        {")
for k, v in tok["metrics"].items():
    w("            public const float %s = %s;" % (ident(k), v))
w("        }")
w("")
w("        public static class TypeScale")
w("        {")
w('            public const string Family = "%s", TitleFamily = "%s";' % (tok["typography"]["family"], tok["typography"]["titleFamily"]))
for k, v in tok["typography"].items():
    if k in ("family", "titleFamily"): continue
    w("            public const int %s = %d;" % (ident(k), v))
w("        }")
w("")
w("        public static class Opacity")
w("        {")
for k, v in tok["opacity"].items():
    w("            public const float %s = %sf;" % (ident(k), v))
w("        }")
w("")
w("        // Light from above and soft shadows (canvas units; fractions of white, black or the fill).")
w("        public static class Depth")
w("        {")
for k, v in tok["depth"].items():
    w("            public const float %s = %sf;" % (ident(k), v))
w("        }")
w("")
w("        public static class Motion")
w("        {")
for k, v in tok["motion"].items():
    w("            public const int %s = %d;" % (ident(k), v))
w("        }")
w("    }")
w("}")
open(os.path.join(root, "src", "RavenfieldController", "Tokens.cs"), "w").write("\n".join(out) + "\n")
print("wrote Tokens.cs")
