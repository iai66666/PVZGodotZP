#!/usr/bin/env python3
"""PVZ 1.0 CN bitmap font (.bin + .dds) reader, verifier and BMFont exporter.

The Chinese 1.0 localisation ships six private bitmap fonts in <install>/font/:
  fontN.bin  - 24-byte header + 18-byte glyph records (Unicode BMP codepoints)
  fontN.dds  - DXT3 atlas, white RGB + alpha only, no mipmaps

This module only reads files from a user-supplied game folder and writes derived
artefacts to a user-supplied output folder.  It never bundles original assets.

Record layout (little endian, 18 bytes):
    u16 codepoint   u32 cell_w   u32 cell_h   u32 atlas_x   u32 atlas_y
Header layout (24 bytes):
    u32 tex_w  u32 tex_h  u32 glyph_count  u32 pixel_size  u32 reserved0  u32 reserved1
"""
from __future__ import annotations

import argparse
import json
import os
import struct
import sys
from dataclasses import dataclass, field

import numpy as np
from PIL import Image

HEADER_SIZE = 24
RECORD_FMT = "<H4I"
RECORD_SIZE = struct.calcsize(RECORD_FMT)  # 18


@dataclass
class Glyph:
    """One glyph cell inside the atlas."""

    code: int
    w: int
    h: int
    x: int
    y: int


@dataclass
class FontBin:
    path: str
    tex_w: int
    tex_h: int
    count: int
    pixel_size: int
    reserved0: int
    reserved1: int
    glyphs: dict = field(default_factory=dict)
    order: list = field(default_factory=list)

    def glyph(self, code: int):
        return self.glyphs.get(code)

    @property
    def cell_height(self) -> int:
        heights = {g.h for g in self.glyphs.values()}
        return heights.pop() if len(heights) == 1 else max(heights)


def parse_bin(path: str) -> FontBin:
    """Read a fontN.bin file and return its glyph table."""
    raw = open(path, "rb").read()
    if len(raw) < HEADER_SIZE:
        raise ValueError(f"{path}: too short for a header ({len(raw)} bytes)")
    tex_w, tex_h, count, pixel_size, r0, r1 = struct.unpack("<6I", raw[:HEADER_SIZE])
    expected = HEADER_SIZE + count * RECORD_SIZE
    if expected != len(raw):
        raise ValueError(
            f"{path}: header claims {count} glyphs ({expected} bytes) but file is {len(raw)} bytes"
        )
    fb = FontBin(path=path, tex_w=tex_w, tex_h=tex_h, count=count,
                 pixel_size=pixel_size, reserved0=r0, reserved1=r1)
    for i in range(count):
        off = HEADER_SIZE + i * RECORD_SIZE
        code, w, h, x, y = struct.unpack(RECORD_FMT, raw[off:off + RECORD_SIZE])
        if code in fb.glyphs:
            raise ValueError(f"{path}: duplicate codepoint U+{code:04X} at record {i}")
        fb.glyphs[code] = Glyph(code=code, w=w, h=h, x=x, y=y)
        fb.order.append(code)
    return fb


# ---------------------------------------------------------------------------
# DDS / BC2 (DXT3) decoding
# ---------------------------------------------------------------------------

def dds_header(path: str) -> dict:
    """Parse the 128-byte DDS header (DX9 layout)."""
    with open(path, "rb") as fh:
        head = fh.read(128)
    if head[:4] != b"DDS ":
        raise ValueError(f"{path}: not a DDS file")
    u = struct.unpack("<32I", head)
    if u[19] != 32:
        raise ValueError(f"{path}: unexpected pixel-format size {u[19]}")
    pf_flags = u[20]
    fourcc = head[84:88]
    return {
        "size": u[1], "flags": u[2], "height": u[3], "width": u[4],
        "pitch_or_linear": u[5], "depth": u[6], "mipmaps": u[7],
        "pf_flags": pf_flags, "fourcc": fourcc.decode("latin-1"),
        "caps": u[27], "caps2": u[28], "file_size": os.path.getsize(path),
    }


def decode_bc2(data: bytes, width: int, height: int) -> np.ndarray:
    """Decode DXT3/BC2 blocks into an HxWx4 uint8 RGBA array.

    BC2 block = 8 bytes explicit 4-bit alpha (expanded as v*17) + 8 bytes BC1-style
    colour (two RGB565 endpoints + sixteen 2-bit indices).
    """
    blocks = np.frombuffer(data, dtype=np.uint8)
    bw, bh = (width + 3) // 4, (height + 3) // 4
    if blocks.size != bw * bh * 16:
        raise ValueError(
            f"BC2 payload mismatch: {blocks.size} bytes for {width}x{height} (expected {bw * bh * 16})"
        )
    blocks = blocks.reshape(bh, bw, 16)

    alpha_bits = blocks[:, :, :8]
    a = np.empty((bh, bw, 16), dtype=np.uint8)
    for i in range(16):
        byte = alpha_bits[:, :, i // 2]
        nib = np.where(i % 2 == 0, byte & 0x0F, byte >> 4)
        a[:, :, i] = (nib * 17).astype(np.uint8)

    c0 = blocks[:, :, 8].astype(np.uint32) | (blocks[:, :, 9].astype(np.uint32) << 8)
    c1 = blocks[:, :, 10].astype(np.uint32) | (blocks[:, :, 11].astype(np.uint32) << 8)

    def unpack565(v):
        r = ((v >> 11) & 0x1F).astype(np.uint16)
        g = ((v >> 5) & 0x3F).astype(np.uint16)
        b = (v & 0x1F).astype(np.uint16)
        r = (r << 3) | (r >> 2)
        g = (g << 2) | (g >> 4)
        b = (b << 3) | (b >> 2)
        return np.stack([r, g, b], axis=-1).astype(np.uint8)

    p0, p1 = unpack565(c0), unpack565(c1)
    four = (c0 > c1)[:, :, None]
    p2 = ((2 * p0.astype(np.uint16) + p1.astype(np.uint16)) // 3).astype(np.uint8)
    p3 = ((p0.astype(np.uint16) + 2 * p1.astype(np.uint16)) // 3).astype(np.uint8)
    mid_low = ((p0.astype(np.uint16) + p1.astype(np.uint16)) // 2).astype(np.uint8)
    p2 = np.where(four, p2, mid_low)
    p3 = np.where(four, p3, np.zeros_like(p3))

    idx_bytes = blocks[:, :, 12:16]
    indices = np.empty((bh, bw, 16), dtype=np.uint8)
    for i in range(16):
        byte = idx_bytes[:, :, i // 4]
        indices[:, :, i] = (byte >> ((i % 4) * 2)) & 0x03
    palette = np.stack([p0, p1, p2, p3], axis=2)                 # bh x bw x 4 x 3
    palette = np.broadcast_to(palette[:, :, None, :, :], (bh, bw, 16, 4, 3))
    pixels = np.take_along_axis(palette, indices[:, :, :, None, None], axis=3)[:, :, :, 0, :]

    rgba = np.concatenate([pixels, a[:, :, :, None]], axis=-1)
    img = rgba.reshape(bh, bw, 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(bh * 4, bw * 4, 4)
    return img[:height, :width]


def load_atlas(dds_path: str) -> np.ndarray:
    """Decode a font DDS to an HxWx4 uint8 RGBA array (Pillow, verified separately)."""
    with Image.open(dds_path) as im:
        return np.array(im.convert("RGBA"))


def verify_bc2_decoder(dds_path: str) -> dict:
    """Cross-check our own BC2 decoder against Pillow and report the difference."""
    hdr = dds_header(dds_path)
    if hdr["fourcc"] != "DXT3":
        return {"ok": False, "reason": f"unsupported fourcc {hdr["fourcc"]!r}"}
    with open(dds_path, "rb") as fh:
        fh.seek(128)
        payload = fh.read()
    mine = decode_bc2(payload, hdr["width"], hdr["height"])
    ref = load_atlas(dds_path)
    diff = np.abs(mine.astype(int) - ref.astype(int))
    return {
        "ok": bool(diff.max() <= 8 and int(diff.mean() * 1000) == 0),
        "max_abs_diff": int(diff.max()),
        "mean_abs_diff": float(diff.mean()),
        "width": hdr["width"], "height": hdr["height"],
    }


# ---------------------------------------------------------------------------
# Metrics
# ---------------------------------------------------------------------------

LATIN_BASELINE_CHARS = [ord(c) for c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"]


def ink_bbox(alpha: np.ndarray):
    ys, xs = np.nonzero(alpha)
    if len(ys) == 0:
        return None
    return int(ys.min()), int(ys.max()), int(xs.min()), int(xs.max())


def estimate_baseline(fb: FontBin, atlas: np.ndarray) -> int:
    """Baseline offset from the top of the line box.

    All glyphs share a fixed cell height, so the baseline is the bottom of the
    upper-case/digit ink plus one row.  Falls back to the cell height.
    """
    bottoms = []
    for code in LATIN_BASELINE_CHARS:
        g = fb.glyph(code)
        if not g:
            continue
        cell = atlas[g.y:g.y + g.h, g.x:g.x + g.w, 3]
        box = ink_bbox(cell)
        if box:
            bottoms.append(box[1] + 1)
    if not bottoms:
        return fb.cell_height
    return int(np.median(bottoms))


def glyph_rect(fb: FontBin, atlas: np.ndarray, g: Glyph, pad: int = 4):
    """Return the atlas rectangle to blit for a glyph.

    The .bin stores the advance width, not the bitmap width.  A handful of glyphs
    have ink in the packing gap right of the advance column (at most 4 px, the
    horizontal packing padding), so widen the rectangle up to the next cell start
    instead of clipping the stroke.
    """
    w = g.w
    limit = min(fb.tex_w, g.x + w + pad)
    if limit > g.x + w:
        cols = atlas[g.y:g.y + g.h, g.x + w:limit, 3]
        if cols.size and int(cols.max()) > 0:
            last = int(np.nonzero(cols.max(axis=0) > 0)[0].max())
            w = w + last + 1
    return g.x, g.y, w, g.h


def measure_font(fb: FontBin, atlas: np.ndarray) -> dict:
    """Cheap structural statistics used by `info`/`dump`."""
    alpha = atlas[:, :, 3]
    levels = sorted({int(v) for v in np.unique(alpha) if v > 0})
    rgb = np.unique(atlas[:, :, :3].reshape(-1, 3), axis=0)
    row_ys = sorted({g.y for g in fb.glyphs.values()})
    pitches = sorted({row_ys[i + 1] - row_ys[i] for i in range(len(row_ys) - 1)})
    inked = 0
    overhang = 0
    for g in fb.glyphs.values():
        cell = atlas[g.y:g.y + g.h, g.x:g.x + g.w, 3]
        box = ink_bbox(cell)
        if box:
            inked += 1
        if glyph_rect(fb, atlas, g)[2] > g.w:
            overhang += 1
    return {
        "texture": [fb.tex_w, fb.tex_h],
        "glyphs": fb.count,
        "pixel_size": fb.pixel_size,
        "cell_height": fb.cell_height,
        "cell_widths": sorted({g.w for g in fb.glyphs.values()}),
        "rows": len(row_ys),
        "row_pitch": pitches,
        "alpha_levels": len(levels),
        "alpha_values": levels if len(levels) <= 16 else levels[:16],
        "rgb_colours": [tuple(int(v) for v in c) for c in rgb[:4]],
        "glyphs_with_ink": inked,
        "glyphs_with_right_overhang": overhang,
        "estimated_baseline": estimate_baseline(fb, atlas),
        "codepoint_order_head": [f"U+{c:04X}" for c in fb.order[:12]],
    }


# ---------------------------------------------------------------------------
# Export
# ---------------------------------------------------------------------------

def save_atlas_png(atlas: np.ndarray, path: str) -> None:
    out = atlas.copy()
    out[:, :, 0] = 255
    out[:, :, 1] = 255
    out[:, :, 2] = 255
    Image.fromarray(out, "RGBA").save(path)


def write_bmfont(fb: FontBin, atlas: np.ndarray, out_dir: str, stem: str,
                 advance_extra: int = 1, line_height: int | None = None,
                 comment: str = "") -> dict:
    os.makedirs(out_dir, exist_ok=True)
    base = estimate_baseline(fb, atlas)
    cell_h = fb.cell_height
    lh = line_height or cell_h
    page_name = f"{stem}_page.png"
    save_atlas_png(atlas, os.path.join(out_dir, page_name))

    lines = []
    face = stem
    lines.append(
        f'info face="{face}" size={fb.pixel_size} bold=0 italic=0 charset="" '
        f'unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=0,0 outline=0'
    )
    lines.append(
        f"common lineHeight={lh} base={base} scaleW={fb.tex_w} scaleH={fb.tex_h} "
        f"pages=1 packed=0 alphaChnl=0 redChnl=0 greenChnl=0 blueChnl=0"
    )
    lines.append(f'page id=0 file="{page_name}"')
    lines.append(f"chars count={len(fb.glyphs)}")
    overhang = 0
    for code, g in fb.glyphs.items():
        x, y, w, h = glyph_rect(fb, atlas, g)
        if w > g.w:
            overhang += 1
        adv = g.w + advance_extra
        lines.append(
            f"char id={code} x={x} y={y} width={w} height={h} "
            f"xoffset=0 yoffset={-base} xadvance={adv} page=0 chnl=15"
        )
    fnt_path = os.path.join(out_dir, f"{stem}.fnt")
    with open(fnt_path, "w", encoding="utf-8", newline="\n") as fh:
        if comment:
            fh.write(f"# {comment}\n")
        fh.write("\n".join(lines) + "\n")
    return {
        "fnt": fnt_path,
        "page": os.path.join(out_dir, page_name),
        "lineHeight": lh,
        "base": base,
        "advance_extra": advance_extra,
        "chars": len(fb.glyphs),
        "glyphs_with_overhang": overhang,
    }


def render_text(fb: FontBin, atlas: np.ndarray, text: str, advance_extra: int = 1,
                color=(255, 255, 255, 255)) -> Image.Image:
    """CPU renderer used to check metrics against reference screenshots."""
    glyphs = [fb.glyph(ord(ch)) for ch in text]
    missing = [ch for ch, g in zip(text, glyphs) if g is None]
    if missing:
        raise KeyError(f"missing glyphs: {''.join(missing)}")
    width = sum(g.w + advance_extra for g in glyphs)
    if glyphs:
        # room for a right overhang on the last glyph only
        width += max(0, glyph_rect(fb, atlas, glyphs[-1])[2] - glyphs[-1].w)
    height = fb.cell_height
    canvas = np.zeros((height, width, 4), dtype=np.uint8)
    pen = 0
    for g in glyphs:
        x, y, w, h = glyph_rect(fb, atlas, g)
        cell = atlas[y:y + h, x:x + w].copy()
        cell[:, :, 0] = color[0]
        cell[:, :, 1] = color[1]
        cell[:, :, 2] = color[2]
        cell[:, :, 3] = (cell[:, :, 3].astype(np.uint16) * color[3] // 255).astype(np.uint8)
        canvas[0:h, pen:pen + w] = cell
        pen += g.w + advance_extra
    return Image.fromarray(canvas, "RGBA")


# ---------------------------------------------------------------------------
# Commands
# ---------------------------------------------------------------------------

def font_paths(font_dir: str, index: int):
    return (os.path.join(font_dir, f"font{index}.bin"),
            os.path.join(font_dir, f"font{index}.dds"))


def cmd_info(args) -> int:
    rows = []
    for i in range(1, 7):
        bin_path, dds_path = font_paths(args.font_dir, i)
        if not os.path.exists(bin_path) or not os.path.exists(dds_path):
            print(f"font{i}: missing")
            continue
        fb = parse_bin(bin_path)
        hdr = dds_header(dds_path)
        atlas = load_atlas(dds_path)
        info = measure_font(fb, atlas)
        bc2 = verify_bc2_decoder(dds_path)
        info.update({
            "index": i,
            "bin_size": os.path.getsize(bin_path),
            "dds_size": hdr["file_size"],
            "fourcc": hdr["fourcc"],
            "mipmaps": hdr["mipmaps"],
            "dds_matches_header": [hdr["width"], hdr["height"]] == [fb.tex_w, fb.tex_h],
            "bc2_crosscheck": bc2,
        })
        rows.append(info)
        print(json.dumps(info, ensure_ascii=False))
    if args.out:
        os.makedirs(args.out, exist_ok=True)
        with open(os.path.join(args.out, "fonts_info.json"), "w", encoding="utf-8") as fh:
            json.dump(rows, fh, ensure_ascii=False, indent=2)
    return 0


def build_order_report(fb: FontBin) -> dict:
    codes = fb.order
    return {
        "count": len(codes),
        "first_codepoints": [f"U+{c:04X}" for c in codes[:32]],
        "ascii_32_126": sum(1 for c in codes if 32 <= c < 127),
        "cjk_4e00_9fff": sum(1 for c in codes if 0x4E00 <= c <= 0x9FFF),
        "latin1_80_ff": sum(1 for c in codes if 0x80 <= c <= 0xFF),
        "other": [f"U+{c:04X}" for c in codes if not (32 <= c < 127) and not (0x4E00 <= c <= 0x9FFF) and not (0x80 <= c <= 0xFF)],
    }


def cmd_dump(args) -> int:
    os.makedirs(args.out, exist_ok=True)
    report = []
    for i in range(1, 7):
        bin_path, dds_path = font_paths(args.font_dir, i)
        fb = parse_bin(bin_path)
        atlas = load_atlas(dds_path)
        glyphs = [{"code": g.code, "x": g.x, "y": g.y, "w": g.w, "h": g.h}
                  for g in fb.glyphs.values()]
        with open(os.path.join(args.out, f"font{i}_glyphs.json"), "w", encoding="utf-8") as fh:
            json.dump({
                "header": {"tex_w": fb.tex_w, "tex_h": fb.tex_h, "count": fb.count,
                           "pixel_size": fb.pixel_size, "reserved": [fb.reserved0, fb.reserved1]},
                "glyphs": glyphs,
            }, fh, ensure_ascii=False)
        report.append({"index": i, "header": [fb.tex_w, fb.tex_h, fb.count, fb.pixel_size, fb.reserved0, fb.reserved1], "charset": build_order_report(fb)})
        if i > 1:
            prev = parse_bin(font_paths(args.font_dir, 1)[0])
            same_order = fb.order == prev.order
            report[-1]["same_charset_order_as_font1"] = same_order
    with open(os.path.join(args.out, "font_dump_summary.json"), "w", encoding="utf-8") as fh:
        json.dump(report, fh, ensure_ascii=False, indent=2)
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


def cmd_export(args) -> int:
    os.makedirs(args.out, exist_ok=True)
    results = []
    for i in range(1, 7):
        bin_path, dds_path = font_paths(args.font_dir, i)
        fb = parse_bin(bin_path)
        atlas = load_atlas(dds_path)
        res = write_bmfont(fb, atlas, args.out, f"font{i}", advance_extra=args.advance_extra,
                           line_height=args.line_height,
                           comment="Generated by tools/fontforge from a user-supplied CN 1.0 install; do not redistribute.")
        res["index"] = i
        results.append(res)
        print(json.dumps(res, ensure_ascii=False))
    with open(os.path.join(args.out, "export_manifest.json"), "w", encoding="utf-8") as fh:
        json.dump(results, fh, ensure_ascii=False, indent=2)
    return 0


def cmd_render(args) -> int:
    bin_path, dds_path = font_paths(args.font_dir, args.font)
    fb = parse_bin(bin_path)
    atlas = load_atlas(dds_path)
    text = args.text
    im = render_text(fb, atlas, text, advance_extra=args.advance_extra)
    bg = Image.new("RGBA", im.size, tuple(args.background))
    bg.alpha_composite(im)
    bg.convert("RGB").save(args.out)
    print(json.dumps({"out": args.out, "size": list(bg.size), "text_len": len(text)}, ensure_ascii=False))
    return 0


def cmd_verify(args) -> int:
    problems = []
    ok = True
    for i in range(1, 7):
        bin_path, dds_path = font_paths(args.font_dir, i)
        fb = parse_bin(bin_path)
        atlas = load_atlas(dds_path)
        hdr = dds_header(dds_path)
        if [hdr["width"], hdr["height"]] != [fb.tex_w, fb.tex_h]:
            problems.append(f"font{i}: DDS {hdr['width']}x{hdr['height']} != header {fb.tex_w}x{fb.tex_h}")
            ok = False
        for g in fb.glyphs.values():
            if g.x + g.w > fb.tex_w or g.y + g.h > fb.tex_h:
                problems.append(f"font{i}: U+{g.code:04X} cell outside atlas")
                ok = False
                break
        cross = verify_bc2_decoder(dds_path)
        if not cross["ok"]:
            problems.append(f"font{i}: BC2 cross-check failed {cross}")
            ok = False
    print(json.dumps({"ok": ok, "problems": problems[:20]}, ensure_ascii=False, indent=2))
    return 0 if ok else 1


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--font-dir", default=os.environ.get("PVZ_CN_FONT_DIR", "font"),
                    help="folder that contains font1..6.bin/.dds")
    sub = ap.add_subparsers(dest="cmd", required=True)

    p = sub.add_parser("info", help="print per-font structure and cross-check the DDS decoder")
    p.add_argument("--out", help="write fonts_info.json here")
    p.set_defaults(func=cmd_info)

    p = sub.add_parser("dump", help="write glyph tables and a charset summary as JSON")
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_dump)

    p = sub.add_parser("export", help="write BMFont .fnt + PNG pages")
    p.add_argument("--out", required=True)
    p.add_argument("--advance-extra", type=int, default=1,
                   help="pixels added to cell width for xadvance (measured: 1)")
    p.add_argument("--line-height", type=int, default=None)
    p.set_defaults(func=cmd_export)

    p = sub.add_parser("render", help="CPU-render a string from an atlas (verification only)")
    p.add_argument("--font", type=int, default=1)
    p.add_argument("--text", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--advance-extra", type=int, default=1)
    p.add_argument("--background", type=int, nargs=4, default=[40, 30, 20, 255])
    p.set_defaults(func=cmd_render)

    p = sub.add_parser("verify", help="structural checks + BC2 cross-check")
    p.set_defaults(func=cmd_verify)

    args = ap.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
