#!/usr/bin/env python3
"""Build a BMFont "extension" page for codepoints that the CN 1.0 atlas lacks.

The Chinese 1.0 bitmap atlases cover a fixed 1543-codepoint set.  A handful of
codepoints used by the game (for example the ones in ) are missing, so the
shipping game has to fall back to a system font.  This helper renders those
codepoints from a locally installed TTF/OTF with exactly the same cell geometry
as the atlas (same cell size, baseline and advance), so a Godot font fallback
stays pixel aligned with the original glyphs.

Only the metrics are derived from the CN font; no original asset is copied.
"""
from __future__ import annotations

import argparse
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont


def cell_geometry(font_dir: str, index: int) -> dict:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from pvzfont import load_atlas, parse_bin, estimate_baseline, font_paths

    bin_path, dds_path = font_paths(font_dir, index)
    fb = parse_bin(bin_path)
    atlas = load_atlas(dds_path)
    cjk = [fb.glyph(c) for c in range(0x4E00, 0x9FFF) if fb.glyph(c)]
    widths = sorted({g.w for g in cjk})
    return {
        "cell_w": widths[len(widths) // 2] if widths else fb.cell_height,
        "cell_h": fb.cell_height,
        "base": estimate_baseline(fb, atlas),
        "advance": (widths[len(widths) // 2] if widths else fb.cell_height) + 1,
        "size": fb.pixel_size,
    }


def cell_width(ch: str, geom: dict) -> int:
    """CJK / full-width characters use the atlas cell width, ASCII half of it.

    font1 keeps its ASCII glyphs in 6 px cells with a 7 px advance, so the
    extension page has to follow the same rule for ASCII to line up.
    """
    return geom["cell_w"] if ord(ch) >= 0x2E80 else max(3, geom["cell_w"] // 2)


def render_cells(ttf: str, text: str, geom: dict):
    """Render each character into a baseline-aligned cell of its own width."""
    ch, base = geom["cell_h"], geom["base"]
    font = ImageFont.truetype(ttf, geom["size"])
    margin = max(16, geom["cell_w"] * 2)
    cells = {}
    for ch_ in text:
        if ch_ in cells or ch_ in "\r\n\t":
            continue
        cw = cell_width(ch_, geom)
        canvas = Image.new("L", (cw + 2 * margin, ch + 2 * margin), 0)
        draw = ImageDraw.Draw(canvas)
        draw.text((margin, margin + base), ch_, font=font, fill=255, anchor="ls")
        arr = np.array(canvas)
        cells[ch_] = arr[margin:margin + ch, margin:margin + cw]
    return cells


def pack(cells: dict, geom: dict, pad: int = 2, page_w: int = 512):
    ch = geom["cell_h"]
    step_x, step_y = geom["cell_w"] + pad, ch + pad
    cols = max(1, page_w // step_x)
    rows = (len(cells) + cols - 1) // cols
    page_h = rows * step_y + pad
    page = np.zeros((page_h, page_w), dtype=np.uint8)
    placed = {}
    for i, (ch_, cell) in enumerate(cells.items()):
        cx = pad + (i % cols) * step_x
        cy = pad + (i // cols) * step_y
        page[cy:cy + cell.shape[0], cx:cx + cell.shape[1]] = cell
        placed[ch_] = (cx, cy, cell.shape[1], cell.shape[0])
    return page, placed, page_w, page_h


def write_fnt(path: str, page_name: str, placed: dict, page_w: int, page_h: int, geom: dict):
    lines = [
        f'info face="extension" size={geom["size"]} bold=0 italic=0 charset="" unicode=1 '
        f'stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=0,0 outline=0',
        f'common lineHeight={geom["cell_h"]} base={geom["base"]} scaleW={page_w} scaleH={page_h} '
        f'pages=1 packed=0 alphaChnl=0 redChnl=0 greenChnl=0 blueChnl=0',
        f'page id=0 file="{page_name}"',
        f'chars count={len(placed)}',
    ]
    for ch_, (x, y, w, h) in placed.items():
        lines.append(
            f'char id={ord(ch_)} x={x} y={y} width={w} height={h} '
            f'xoffset=0 yoffset={-geom["base"]} xadvance={w + 1} page=0 chnl=15'
        )
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")


def default_text(limit: int = 5000) -> str:
    """Printable ASCII + common full-width punctuation + GB2312 level-1 hanzi."""
    chars = [chr(c) for c in range(32, 127)]
    chars += list("　、。〃々〈〉《》「」『』【】〔〕〖〗〝〞！＂＃＄％＆＇（）＊＋，－．／：；＜＝＞？＠［＼］＾＿｀｛｜｝～")
    for hi in range(0xB0, 0xD8):
        for lo in range(0xA1, 0xFF):
            try:
                ch_ = bytes([hi, lo]).decode("gb2312")
            except UnicodeDecodeError:
                continue
            chars.append(ch_)
            if len(chars) >= limit:
                return "".join(chars)
    return "".join(chars)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--font-dir", required=True, help="folder with font1..6.bin/.dds")
    ap.add_argument("--font", type=int, default=1, help="atlas whose geometry is matched")
    ap.add_argument("--ttf", default="C:/Windows/Fonts/simsun.ttc")
    ap.add_argument("--text", default=None, help="explicit characters to bake")
    ap.add_argument("--gb2312", action="store_true", help="bake GB2312 level-1 hanzi")
    ap.add_argument("--out", required=True)
    ap.add_argument("--stem", default="font1_ext")
    ap.add_argument("--page-width", type=int, default=1024)
    args = ap.parse_args(argv)

    geom = cell_geometry(args.font_dir, args.font)
    text = args.text if args.text else (default_text() if args.gb2312 else "")
    if not text:
        print("nothing to bake: pass --text or --gb2312", file=sys.stderr)
        return 2
    cells = render_cells(args.ttf, text, geom)
    page, placed, page_w, page_h = pack(cells, geom, page_w=args.page_width)
    os.makedirs(args.out, exist_ok=True)
    page_name = f"{args.stem}_page.png"
    rgba = np.zeros((page_h, page_w, 4), dtype=np.uint8)
    rgba[:, :, :3] = 255
    rgba[:, :, 3] = page
    Image.fromarray(rgba, "RGBA").save(os.path.join(args.out, page_name))
    fnt_path = os.path.join(args.out, f"{args.stem}.fnt")
    write_fnt(fnt_path, page_name, placed, page_w, page_h, geom)
    print(json.dumps({"fnt": fnt_path, "page": page_name, "chars": len(placed),
                      "page_size": [page_w, page_h], "geometry": geom}, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    sys.exit(main())
