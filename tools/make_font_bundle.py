#!/usr/bin/env python3
"""Packs a .ttf as a Unity font asset: assets/fonts/BarlowCondensed-SemiBold.ttf -> assets/fonts/title-font.bundle.

Why: Unity's Text gets no letters from new Font(path) in a built game (0.85.20.74 fell back to Roboto on Nick's laptop).
Only a font asset works, and those come from the Unity editor or from an asset bundle. This writes the smallest bundle that
holds one: a dynamic Font with the whole .ttf inside, a 1x1 texture and a material without a shader (TitleFont.cs sets it).
It loads on Windows, Linux and Mac, because nothing in it depends on the platform.

Needs UnityPy (pip install UnityPy) for Unity's type descriptions, and fonttools for the font's measures.
Usage: python3 tools/make_font_bundle.py
"""
import importlib
import os

from fontTools.ttLib import TTFont
from UnityPy.streams import EndianBinaryWriter

tpk = importlib.import_module("UnityPy.helpers.Tpk")
trees = importlib.import_module("UnityPy.helpers.TypeTreeHelper")
UnityVersion = importlib.import_module("UnityPy.helpers.UnityVersion").UnityVersion

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TTF = os.path.join(ROOT, "assets", "fonts", "BarlowCondensed-SemiBold.ttf")
OUT = os.path.join(ROOT, "assets", "fonts", "title-font.bundle")
NAME = "title-font"              # the asset's name inside the bundle (TitleFont.cs)
UNITY = "2020.3.20f1"            # any 2020.3 reads it
SERIALIZED, PLATFORM = 22, 19    # file format of 2020.3; StandaloneWindows64 (the other desktop builds accept it, as they do Workshop maps)
BUNDLE_ID, FONT_ID, TEXTURE_ID, MATERIAL_ID = 1, 2, 3, 4
SIZE = 16


def pptr(path_id):
    return {"m_FileID": 0, "m_PathID": path_id}


def blank(node):
    """The empty value of a type, so only the fields that matter are spelled out below."""
    kinds = node.m_Children
    if node.m_Type == "string":
        return ""
    if node.m_Type == "TypelessData":
        return b""
    if kinds and kinds[0].m_Type == "Array":
        return []
    if kinds:
        return {k.m_Name: blank(k) for k in kinds}
    return False if node.m_Type == "bool" else 0.0 if node.m_Type in ("float", "double") else 0


def objects():
    f = TTFont(TTF)
    em = f["head"].unitsPerEm
    up, down, gap = (v * SIZE / em for v in (f["hhea"].ascent, f["hhea"].descent, f["hhea"].lineGap))
    with open(TTF, "rb") as src:
        data = src.read()
    font = {
        "m_Name": NAME, "m_LineSpacing": up - down + gap, "m_DefaultMaterial": pptr(MATERIAL_ID), "m_FontSize": float(SIZE),
        "m_Texture": pptr(TEXTURE_ID), "m_Tracking": 1.0, "m_CharacterPadding": 1,
        "m_ConvertCase": -2,     # dynamic: letters are drawn when a text needs them
        "m_PixelScale": 0.1, "m_FontData": list(data), "m_Ascent": up, "m_Descent": down,
        "m_FontNames": ["Barlow Condensed SemiBold"], "m_ShouldRoundAdvanceValue": True,
    }
    texture = {
        "m_Name": NAME, "m_Width": 1, "m_Height": 1, "m_CompleteImageSize": 1, "m_TextureFormat": 1, "m_MipCount": 1,
        "m_IsReadable": True, "m_ImageCount": 1, "m_TextureDimension": 2, "image data": b"\0",
    }
    # Its texture is where text finds the letters, so a material without it draws white boxes. TitleFont.cs gives it a shader.
    material = {"m_Name": NAME, "m_CustomRenderQueue": -1, "m_SavedProperties": {
        "m_TexEnvs": [("_MainTex", {"m_Texture": pptr(TEXTURE_ID), "m_Scale": {"x": 1.0, "y": 1.0}, "m_Offset": {"x": 0.0, "y": 0.0}})],
        "m_Floats": [], "m_Colors": [("_Color", {"r": 1.0, "g": 1.0, "b": 1.0, "a": 1.0})]}}
    bundle = {
        "m_Name": NAME, "m_AssetBundleName": NAME, "m_RuntimeCompatibility": 1, "m_PathFlags": 7,
        "m_PreloadTable": [pptr(FONT_ID), pptr(TEXTURE_ID), pptr(MATERIAL_ID)],
        "m_Container": [(NAME, {"preloadIndex": 0, "preloadSize": 3, "asset": pptr(FONT_ID)})],
    }
    return [(BUNDLE_ID, 142, bundle), (FONT_ID, 128, font), (TEXTURE_ID, 28, texture), (MATERIAL_ID, 21, material)]


def serialized():
    meta, data = EndianBinaryWriter(endian="<"), EndianBinaryWriter(endian="<")
    items = objects()
    meta.write_string_to_null(UNITY)
    meta.write_int(PLATFORM)
    meta.write_boolean(True)                     # with type descriptions, so every 2020.3 patch can read it
    meta.write_int(len(items))
    placed = []
    for i, (path_id, kind, given) in enumerate(items):
        node = tpk.get_typetree_node(kind, UnityVersion.from_str(UNITY))
        value = blank(node)
        unknown = set(given) - set(value)
        assert not unknown, unknown
        value.update(given)
        meta.write_int(kind)
        meta.write_boolean(False)
        meta.write_short(-1)
        meta.write_bytes(bytes(16))
        for at, n in enumerate(node.traverse()):     # what UnityPy's type descriptions leave open
            n.m_Index, n.m_RefTypeHash = at, 0
            n.m_TypeFlags = 1 if n.m_Type in ("Array", "TypelessData") else 0
        node.dump_blob(meta, SERIALIZED)
        meta.write_int(0)
        data.align_stream(8)
        at = data.Position
        trees.write_typetree(value, node, data)
        placed.append((path_id, at, data.Position - at, i))
    meta.write_int(len(placed))
    for path_id, at, size, i in placed:
        meta.align_stream(4)
        meta.write_long(path_id)
        meta.write_long(at)
        meta.write_u_int(size)
        meta.write_int(i)
    for _ in range(3):                           # scripts, other files, reference types: none
        meta.write_int(0)
    meta.write_string_to_null("")
    out = EndianBinaryWriter()
    start = (48 + meta.Length + 15) // 16 * 16
    for v in (0, 0, SERIALIZED, 0):
        out.write_u_int(v)
    out.write_bytes(bytes(4))                    # little endian
    out.write_u_int(meta.Length)
    out.write_long(start + data.Length)
    out.write_long(start)
    out.write_long(0)
    out.write_bytes(meta.bytes)
    out.align_stream(16)
    out.write_bytes(data.bytes)
    return out.bytes


def bundle(content):
    info = EndianBinaryWriter()
    info.write_bytes(bytes(16))
    info.write_int(1)
    info.write_u_int(len(content))
    info.write_u_int(len(content))
    info.write_short(0x40)                       # not compressed
    info.write_int(1)
    info.write_long(0)
    info.write_long(len(content))
    info.write_u_int(4)
    info.write_string_to_null("CAB-ravenfieldreloadedtitlefont")
    out = EndianBinaryWriter()
    out.write_string_to_null("UnityFS")
    out.write_u_int(7)
    out.write_string_to_null("5.x.x")
    out.write_string_to_null(UNITY)
    head = (out.Position + 20 + 15) // 16 * 16
    out.write_long(head + info.Length + len(content))
    out.write_u_int(info.Length)
    out.write_u_int(info.Length)
    out.write_u_int(0x40)
    out.align_stream(16)
    out.write_bytes(info.bytes)
    out.write_bytes(content)
    return out.bytes


if __name__ == "__main__":
    packed = bundle(serialized())
    with open(OUT, "wb") as dst:
        dst.write(packed)
    print("wrote", os.path.relpath(OUT, ROOT), len(packed), "bytes")
