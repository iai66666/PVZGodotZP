#!/usr/bin/env python3
"""Read PopCap ImageFont2 descriptors (CN 1.0 localisation) and export BMFont.

The Chinese 1.0 release rewrites all twenty ImageFont descriptors under data/ and
bakes Chinese text into two atlas pages (HouseofTerror28, _HouseofTerror16), using
a control code (U+0001) whose glyph rect covers the whole baked sentence.

This module parses the descriptor text format:

    Define CharList  ( ... ) ;
    Define WidthList ( ... ) ;
    Define RectList  ( ... ) ;
    Define OffsetList( ... ) ;   (optional)
    CreateLayer Main; LayerSetImage Main <name>; LayerSetAscent Main <px>; ...

and writes a BMFont .fnt plus a white+alpha page that Godot 4.8 can load.
Only a user-supplied game folder is read; outputs go to a caller-chosen folder.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys

from PIL import Image
import numpy as np

QUOTE = "'"
CHAR_TOKEN = re.compile(QUOTE + "([^" + QUOTE + "]*)" + QUOTE + r"|\"([^\"]*)\"")
PUA_BASE = 0xE000


def _block(text: str, name: str) -> str:
    """Return the parenthesised body of `Define <name> (...) ;`."""
    m = re.search(r"Define\s+" + name + r"\s*\(", text)
    if not m:
        return ""
    i = m.end()
    depth = 1
    start = i
    quote = None
    while i < len(text):
        c = text[i]
        if quote:
            if c == "\\":
                i += 2
                continue
            if c == quote:
                quote = None
        elif c in (QUOTE, chr(34)):
            quote = c
        elif c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0:
                return text[start:i]
        i += 1
    raise ValueError("unterminated block " + name)


def parse_chars(text: str):
    out = []
    for m in CHAR_TOKEN.finditer(_block(text, "CharList")):
        out.append(m.group(1) if m.group(1) is not None else m.group(2))
    return out


def parse_ints(text: str, name: str):
    return [int(x) for x in re.findall(r"-?\d+", _block(text, name))]


def parse_tuples(text: str, name: str, n: int):
    vals = parse_ints(text, name)
    return [tuple(vals[i:i + n]) for i in range(0, len(vals) - n + 1, n)]


def parse_descriptor(path: str) -> dict:
    raw = open(path, "rb").read()
    text = raw.decode("latin-1")
    chars = parse_chars(text)
    widths = parse_ints(text, "WidthList")
    rects = parse_tuples(text, "RectList", 4)
    offsets = parse_tuples(text, "OffsetList", 2)
    if len(offsets) != len(chars):
        offsets = [(0, 0)] * len(chars)
    meta = {}
    for key in ("Ascent", "AscentPadding", "LineSpacingOffset", "PointSize"):
        m = re.search("LayerSet" + key + r"\s+\w+\s+(-?\d+)", text)
        meta[key] = int(m.group(1)) if m else None
    m = re.search("LayerSetImage" + r"\s+\w+\s+" + QUOTE + "([^" + QUOTE + "]+)" + QUOTE, text)
    image = m.group(1) if m else None
    kerning = []
    if "Define KerningPairs" in text:
        pairs = re.findall(chr(34) + "([^" + chr(34) + "]{2})" + chr(34), _block(text, "KerningPairs"))
        values = parse_ints(text, "KerningValues")
        kerning = list(zip(pairs, values))
    if not (len(chars) == len(widths) == len(rects)):
        raise ValueError("%s: list length mismatch chars=%d widths=%d rects=%d"
                         % (os.path.basename(path), len(chars), len(widths), len(rects)))
    return dict(path=path, name=os.path.splitext(os.path.basename(path))[0],
                chars=chars, widths=widths, rects=rects, offsets=offsets,
                meta=meta, image=image, kerning=kerning, bytes=len(raw))


def find_page(data_dir: str, image: str):
    for stem in (image, "_" + image):
        for ext in (".png", ".jpg", ".gif"):
            p = os.path.join(data_dir, stem + ext)
            if os.path.exists(p):
                return p
    return None


def load_page(page_path: str) -> np.ndarray:
    """Decode an ImageFont page to RGBA, converting opaque pages to alpha."""
    im = Image.open(page_path).convert("RGBA")
    a = np.array(im)
    if int(a[..., 3].min()) == 255:
        out = np.zeros_like(a)
        out[..., :3] = 255
        out[..., 3] = a[..., :3].max(axis=2)
        return out
    return a


def export_bmfont(desc: dict, page: np.ndarray, out_dir: str, stem: str,
                  pua_remap: bool = False, comment: str = "") -> dict:
    os.makedirs(out_dir, exist_ok=True)
    page_name = stem + "_page.png"
    Image.fromarray(page, "RGBA").save(os.path.join(out_dir, page_name))
    ph, pw = page.shape[:2]
    ascent = desc["meta"]["Ascent"] or 0
    pad = desc["meta"]["AscentPadding"] or 0
    max_h = max(r[3] for r in desc["rects"]) if desc["rects"] else 0
    line_height = max_h + pad
    lines = [
        'info face="%s" size=%d bold=0 italic=0 charset="latin1" unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=0,0'
        % (stem, desc["meta"]["PointSize"] or 0),
        "common lineHeight=%d base=%d scaleW=%d scaleH=%d pages=1 packed=0 alphaChnl=0 redChnl=0 greenChnl=0 blueChnl=0"
        % (line_height, ascent, pw, ph),
        'page id=0 file="%s"' % page_name,
        "chars count=%d" % len(desc["chars"]),
    ]
    remapped = {}
    for i, ch in enumerate(desc["chars"]):
        code = ord(ch)
        if pua_remap and code < 32:
            code = PUA_BASE + code
            remapped[ord(ch)] = code
        x, y, w, h = desc["rects"][i]
        ox, oy = desc["offsets"][i]
        # ImageFont2 offsets are relative to the top of the line box; BMFont
        # yoffset is relative to the baseline, so subtract the ascent.
        lines.append("char id=%d x=%d y=%d width=%d height=%d xoffset=%d yoffset=%d xadvance=%d page=0 chnl=15"
                     % (code, x, y, w, h, ox, oy - ascent, desc["widths"][i]))
    for pair, amount in desc["kerning"]:
        first = ord(pair[0])
        second = ord(pair[1])
        if pua_remap:
            first = remapped.get(first, first)
            second = remapped.get(second, second)
        lines.append("kerning first=%d second=%d amount=%d" % (first, second, amount))
    fnt_path = os.path.join(out_dir, stem + ".fnt")
    with open(fnt_path, "w", encoding="utf-8", newline="\n") as fh:
        if comment:
            fh.write("# " + comment + "\n")
        fh.write("\n".join(lines) + "\n")
    return dict(fnt=fnt_path, page=os.path.join(out_dir, page_name), page_size=[pw, ph],
                chars=len(desc["chars"]), lineHeight=line_height, base=ascent,
                point=desc["meta"]["PointSize"], ascentPadding=pad,
                control_chars=[hex(ord(c)) for c in desc["chars"] if ord(c) < 32],
                pua_remap=remapped)


def bake_control_glyphs(desc: dict, page: np.ndarray, out_dir: str, stem: str) -> list:
    """Write every control-code glyph (e.g. baked Chinese sentences) as a PNG."""
    os.makedirs(out_dir, exist_ok=True)
    out = []
    for i, ch in enumerate(desc["chars"]):
        if ord(ch) >= 32:
            continue
        x, y, w, h = desc["rects"][i]
        ox, oy = desc["offsets"][i]
        crop = page[y:y + h, x:x + w]
        name = "%s_ctrl%02X.png" % (stem, ord(ch))
        Image.fromarray(crop, "RGBA").save(os.path.join(out_dir, name))
        out.append(dict(code="U+%04X" % ord(ch), png=name, rect=[x, y, w, h],
                        offset=[ox, oy], advance=desc["widths"][i],
                        ink_bbox=[int(v) for v in _ink_bbox(crop)]))
    if out:
        with open(os.path.join(out_dir, stem + "_control_glyphs.json"), "w", encoding="utf-8") as fh:
            json.dump(out, fh, ensure_ascii=False, indent=2)
    return out


def _ink_bbox(crop: np.ndarray):
    alpha = crop[..., 3]
    ys, xs = np.nonzero(alpha)
    if len(ys) == 0:
        return (0, 0, 0, 0)
    return (int(xs.min()), int(ys.min()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1))


def list_fonts(data_dir: str):
    return sorted(f[:-4] for f in os.listdir(data_dir) if f.endswith(".txt"))


def cmd_info(args) -> int:
    rows = []
    for stem in list_fonts(args.data_dir):
        desc = parse_descriptor(os.path.join(args.data_dir, stem + ".txt"))
        page_path = find_page(args.data_dir, desc["image"] or stem)
        row = dict(stem=stem, chars=len(desc["chars"]), image=desc["image"],
                   page=os.path.basename(page_path) if page_path else None,
                   meta=desc["meta"], kerning=len(desc["kerning"]),
                   control=[hex(ord(c)) for c in desc["chars"] if ord(c) < 32])
        if page_path:
            with Image.open(page_path) as im:
                row["page_size"] = list(im.size)
        rows.append(row)
        print(json.dumps(row, ensure_ascii=False))
    if args.out:
        os.makedirs(args.out, exist_ok=True)
        with open(os.path.join(args.out, "cn_imagefonts.json"), "w", encoding="utf-8") as fh:
            json.dump(rows, fh, ensure_ascii=False, indent=2)
    return 0


def cmd_export(args) -> int:
    names = list_fonts(args.data_dir) if args.all else args.name
    if not names:
        print("nothing selected: pass --name X (repeatable) or --all", file=sys.stderr)
        return 2
    results = []
    for stem in names:
        desc = parse_descriptor(os.path.join(args.data_dir, stem + ".txt"))
        page_path = find_page(args.data_dir, desc["image"] or stem)
        if not page_path:
            print("skip %s: page not found" % stem, file=sys.stderr)
            continue
        page = load_page(page_path)
        res = export_bmfont(desc, page, args.out, stem, pua_remap=args.pua_remap,
                            comment="Generated by tools/fontforge/imagefont.py from a user-supplied install.")
        res["source_page"] = os.path.basename(page_path)
        results.append(res)
        print(json.dumps(res, ensure_ascii=False))
        baked = bake_control_glyphs(desc, page, args.baked_dir or args.out, stem)
        if baked:
            print(json.dumps({"stem": stem, "control_glyphs": baked}, ensure_ascii=False))
    with open(os.path.join(args.out, "export_manifest.json"), "w", encoding="utf-8") as fh:
        json.dump(results, fh, ensure_ascii=False, indent=2)
    return 0


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--data-dir", required=True, help="folder with the ImageFont .txt + pages")
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("info", help="print one JSON line per descriptor")
    p.add_argument("--out")
    p.set_defaults(func=cmd_info)
    p = sub.add_parser("export", help="write BMFont .fnt + page for selected fonts")
    p.add_argument("--out", required=True)
    p.add_argument("--name", action="append", default=[], help="font stem, repeatable")
    p.add_argument("--all", action="store_true")
    p.add_argument("--pua-remap", action="store_true", help="move control ids to U+E000+code")
    p.add_argument("--baked-dir", help="where to write baked control glyph PNGs")
    p.set_defaults(func=cmd_export)
    args = ap.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
