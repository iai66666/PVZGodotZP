#!/usr/bin/env python3
"""Build a drop-in BMFont locale pack from the CN 1.0 bitmap atlases.

The pack contains the six native atlas sizes (12, 12 bold, 13, 15, 19, 36 px)
plus an optional 2x nearest-neighbour variant of the 12 px bold face that matches
the original 1-1 hint size (26 px advance).  Every glyph comes from the user's
install; no system font is used.

It also writes a manifest with per-string coverage / measure, preview PNGs and a
self-check that re-parses the written .fnt and reproduces the atlas cells.
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pvzfont import (FontBin, Glyph, estimate_baseline, font_paths, glyph_rect, load_atlas,
                      parse_bin, render_text, write_bmfont)

NATIVE = [
    # (atlas index, output stem, role note)
    (1, "cn12", "12 px, 1-bit, body / small labels"),
    (2, "cn12b", "12 px, antialiased bold, emphasis / hints"),
    (4, "cn13", "13 px, antialiased, small UI"),
    (5, "cn15", "15 px, antialiased, UI labels"),
    (6, "cn19", "19 px, antialiased, menu labels"),
    (3, "cn36", "36 px, antialiased, headers"),
]


def scale_font(fb: FontBin, atlas: np.ndarray, factor: int, pixel_size: int) -> tuple[FontBin, np.ndarray]:
    """Nearest-neighbour scale of a whole atlas and all its glyph rects."""
    scaled = np.repeat(np.repeat(atlas, factor, axis=0), factor, axis=1)
    out = FontBin(path=fb.path, tex_w=fb.tex_w * factor, tex_h=fb.tex_h * factor,
                  count=fb.count, pixel_size=pixel_size, reserved0=fb.reserved0,
                  reserved1=fb.reserved1)
    for code, g in fb.glyphs.items():
        out.glyphs[code] = Glyph(code=code, w=g.w * factor, h=g.h * factor,
                                 x=g.x * factor, y=g.y * factor)
        out.order.append(code)
    return out, scaled


def coverage(strings, fb: FontBin) -> list:
    report = []
    for item in strings:
        text = item["text"]
        missing = sorted({ch for ch in text if fb.glyph(ord(ch)) is None})
        width = sum(fb.glyph(ord(ch)).w + 1 for ch in text if fb.glyph(ord(ch)))
        report.append(dict(text=text, usage=item.get("usage", ""),
                           covered=not missing, missing="".join(missing),
                           width_px=width, chars=len(text)))
    return report


def render_preview(font_name: str, fb: FontBin, atlas: np.ndarray, strings, path: str,
                   advance_extra: int) -> None:
    lines = []
    for item in strings:
        try:
            im = render_text(fb, atlas, item["text"], advance_extra=advance_extra)
        except KeyError:
            continue
        lines.append((item["text"], im))
    pad = 8
    line_h = max(im.height for _, im in lines) + 10
    width = max(im.width for _, im in lines) + 200
    height = pad * 2 + line_h * len(lines)
    sheet = Image.new("RGBA", (width, height), (24, 22, 20, 255))
    draw = ImageDraw.Draw(sheet)
    y = pad
    for text, im in lines:
        sheet.alpha_composite(im, (pad, y))
        draw.text((width - 190, y + 2), "%s %dx%d" % (font_name, im.width, im.height),
                  fill=(120, 140, 120, 255))
        y += line_h
    sheet.convert("RGB").save(path)


def verify_written(fnt_path: str, fb: FontBin, atlas: np.ndarray,
                   extra_advance: int, expected_base: int) -> dict:
    """Check every char line against the source atlas and the expected advance."""
    page_file = None
    glyphs = {}
    line_height = base = 0
    for raw in open(fnt_path, encoding="utf-8"):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        tag, _, rest = line.partition(" ")
        fields = dict(tok.split("=", 1) for tok in rest.split() if "=" in tok)
        if tag == "common":
            line_height = int(fields["lineHeight"]); base = int(fields["base"])
        elif tag == "page":
            page_file = fields["file"].strip(chr(34))
        elif tag == "char":
            glyphs[int(fields["id"])] = {k: int(fields[k]) for k in
                                         ("x", "y", "width", "height", "xoffset", "yoffset", "xadvance")}
    page = np.array(Image.open(os.path.join(os.path.dirname(fnt_path), page_file)).convert("RGBA"))
    problems = []
    checked = 0
    rect_mismatch = 0
    advance_mismatch = 0
    pixel_mismatch = 0
    for code, g in fb.glyphs.items():
        fields = glyphs.get(code)
        if fields is None:
            problems.append("missing U+%04X" % code)
            continue
        x, y, w, h = glyph_rect(fb, atlas, g)
        if (fields["x"], fields["y"], fields["width"], fields["height"]) != (x, y, w, h):
            rect_mismatch += 1
        if fields["xadvance"] != g.w + extra_advance:
            advance_mismatch += 1
        if fields["yoffset"] != -expected_base:
            problems.append("yoffset U+%04X: %d != %d" % (code, fields["yoffset"], -expected_base))
        if not np.array_equal(page[y:y + h, x:x + w], atlas[y:y + h, x:x + w]):
            pixel_mismatch += 1
        checked += 1
    if base != expected_base:
        problems.append("base %d != %d" % (base, expected_base))
    return dict(fnt=os.path.basename(fnt_path), glyphs_checked=checked,
                rect_mismatch=rect_mismatch, advance_mismatch=advance_mismatch,
                pixel_mismatch=pixel_mismatch, line_height=line_height, base=base,
                exact=(checked == fb.count and rect_mismatch == 0 and advance_mismatch == 0
                       and pixel_mismatch == 0 and not problems),
                problems=problems[:5])


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--font-dir", required=True, help="CN install font/ folder")
    ap.add_argument("--out", required=True, help="locale output folder (startup_slice/locale/zh-Hans/fonts)")
    ap.add_argument("--mirror", default=None, help="optional second folder (startup_slice/fonts)")
    ap.add_argument("--strings", required=True, help="JSON with a strings[] list")
    ap.add_argument("--no-preview", action="store_true")
    args = ap.parse_args(argv)

    meta = json.load(open(args.strings, encoding="utf-8"))
    strings = meta["strings"]
    os.makedirs(args.out, exist_ok=True)
    if args.mirror:
        os.makedirs(args.mirror, exist_ok=True)

    fonts_meta = []
    delivered = []
    for index, stem, role in NATIVE:
        bin_path, dds_path = font_paths(args.font_dir, index)
        fb = parse_bin(bin_path)
        atlas = load_atlas(dds_path)
        res = write_bmfont(fb, atlas, args.out, stem, advance_extra=1,
                           comment="CN 1.0 atlas %d (%s); generated by tools/fontforge/locale_pack.py" % (index, stem))
        fonts_meta.append(dict(name=stem, atlas="font%d" % index, role=role,
                               native_px=fb.pixel_size, cell_height=fb.cell_height,
                               line_height=res["lineHeight"], base=res["base"],
                               advance="cell_w+1", glyphs=fb.count,
                               fnt=os.path.basename(res["fnt"]),
                               page=os.path.basename(res["page"])))
        delivered.append((stem, res["fnt"], res["page"], fb, atlas, 1, res["base"]))

    # 2x variant for the 1-1 hint size (26 px stride in the original)
    bin_path, dds_path = font_paths(args.font_dir, 2)
    fb2 = parse_bin(bin_path)
    atlas2 = load_atlas(dds_path)
    fb24, atlas24 = scale_font(fb2, atlas2, 2, fb2.pixel_size * 2)
    res24 = write_bmfont(fb24, atlas24, args.out, "cn24b", advance_extra=0,
                         comment="2x nearest of font2, matches the 26 px 1-1 hint stride")
    base24 = estimate_baseline(fb24, atlas24)
    fonts_meta.append(dict(name="cn24b", atlas="font2 x2", role="24 px, 2x bold, 1-1 hint size",
                           native_px=fb24.pixel_size, cell_height=fb24.cell_height,
                           line_height=res24["lineHeight"], base=base24,
                           advance="cell_w (26)", glyphs=fb24.count,
                           fnt=os.path.basename(res24["fnt"]), page=os.path.basename(res24["page"])))
    delivered.append(("cn24b", res24["fnt"], res24["page"], fb24, atlas24, 0, base24))

    coverage_report = {}
    for stem, fnt, page, fb, atlas, extra, base_exp in delivered:
        coverage_report[stem] = coverage(strings, fb)

    checks = []
    for stem, fnt, page, fb, atlas, extra, base_exp in delivered:
        checks.append(verify_written(fnt, fb, atlas, extra, base_exp))

    if not args.no_preview:
        for stem, fnt, page, fb, atlas, extra, base_exp in delivered:
            render_preview(stem, fb, atlas, strings, os.path.join(args.out, "preview_%s.png" % stem), extra)

    manifest = dict(
        locale=meta.get("locale", "zh-Hans"),
        source=meta.get("source", "PVZ 1.0 CN install font/font1..6.bin+.dds"),
        glyph_source="decoded CN atlas (no system font)",
        fonts=fonts_meta,
        strings=coverage_report,
        checks=checks,
        notes=[
            "advance = cell_w + 1 for the native atlases; cn24b uses cell_w (26 px stride).",
            "BMFont yoffset is baseline-relative: -base for every glyph (base from the Latin cap ink).",
            "cn24b is a 2x nearest-neighbour scale of cn12b, the same treatment the original build used for the 1-1 hint.",
            "Load with BattleAssets.Font(<name>) or any BMFont text parser; the page is white RGB + alpha, tint per draw call.",
        ],
    )
    with open(os.path.join(args.out, "font_pack.json"), "w", encoding="utf-8") as fh:
        json.dump(manifest, fh, ensure_ascii=False, indent=2)

    if args.mirror:
        for stem, fnt, page, fb, atlas, extra, base_exp in delivered:
            shutil.copy2(fnt, os.path.join(args.mirror, os.path.basename(fnt)))
            shutil.copy2(page, os.path.join(args.mirror, os.path.basename(page)))
        shutil.copy2(os.path.join(args.out, "font_pack.json"),
                     os.path.join(args.mirror, "font_pack_zh-Hans.json"))

    print(json.dumps(dict(out=os.path.abspath(args.out), fonts=[f["name"] for f in fonts_meta],
                          checks=checks,
                          coverage_ok=all(c["covered"] for v in coverage_report.values() for c in v)),
                     ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
