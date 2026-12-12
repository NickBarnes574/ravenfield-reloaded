#!/usr/bin/env python3
"""Fetch the pinned Lucide release's SVGs and LICENSE for the icons Reloaded uses (dev only, needs network).

    python3 tools/fetch_icons.py      # then: python3 tools/gen_icons.py

assets/icons/icons.json is the registry: stable Reloaded icon ids -> upstream Lucide file names at the pinned tag.
Screens use the Reloaded id (Icons.Get("check-circle")); an upstream rename only changes this file.
The SVGs land in assets/icons/src/ with the upstream LICENSE (ISC + Feather MIT), both committed.
"""
import json, os, urllib.request, xml.etree.ElementTree as ET

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
reg = json.load(open(os.path.join(root, "assets", "icons", "icons.json")))
base = "https://raw.githubusercontent.com/lucide-icons/lucide/%s/" % reg["lucide"]["commit"]
src = os.path.join(root, "assets", "icons", "src")
os.makedirs(src, exist_ok=True)

def fetch(path):
    with urllib.request.urlopen(base + path, timeout=30) as r:
        return r.read()

open(os.path.join(root, "assets", "icons", "LICENSE"), "wb").write(fetch("LICENSE"))
for ident, upstream in reg["icons"].items():
    data = fetch("icons/%s.svg" % upstream)
    assert ET.fromstring(data).tag.endswith("svg"), upstream
    open(os.path.join(src, upstream + ".svg"), "wb").write(data)
print("fetched %d icons from lucide %s (%s)" % (len(reg["icons"]), reg["lucide"]["tag"], reg["lucide"]["commit"][:7]))
