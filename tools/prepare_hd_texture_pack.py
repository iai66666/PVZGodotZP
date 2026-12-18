#!/usr/bin/env python3
r"""r107 HD texture pack builder.

Reads the user-provided replacement PAK for the original Plants vs. Zombies
(PopCap PAK v0: whole file XOR 0xF7) and writes ONLY the mapped replacement
textures into a local, git-ignored mirror directory:

    assets_local/generated/hd_texture_pack/

The mirror is keyed by the *original startup_slice relative path* of the texture
it replaces (e.g. images/background1.jpg or reanim/textures/reanim/HypnoShroom_head.png).
The runtime HdTexturePack resolver tries exactly that path when HD textures are
enabled; when a path is absent the original startup_slice texture is used.
The HD pak's own filenames/folders differ (reanim/..., images/..., particles/...,
data/... and a few JPG -> PNG conversions), so a by-stem + dimension + pixel
similarity mapping resolves the layout difference.  Original assets are never
modified and the wide-only widescreen_16x9 layer is never touched.

The mapping is intentionally limited to TEXTURES. Font pages in the HD PAK are
pixel-identical to the already converted bundle pages (and the underscore raw
pages are black-on-white source art for the converter), so no font is extracted.
Audio is not part of this texture-repair feature and is not overridden.

Usage:
  python -X utf8 tools/prepare_hd_texture_pack.py \
      --pak "C:\path\to\植物大战僵尸高清修复贴图.pak" \
      --asset-root assets_local/generated/startup_slice \
      --out assets_local/generated/hd_texture_pack \
      [--dry-run] [--report report.txt]

Requires Pillow.  No third-party PAK library is needed: the v0 index format is
documented in work/pvz_research/asset-pipeline/scripts/pak_extract.py and was
re-verified against this pak (magic 0xBAC04AC0, version 0, 2413 entries, sizes
sum == payload, no duplicate names).
"""
from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
import sys
import time

from PIL import Image, ImageChops, ImageStat

MAGIC = 0xBAC04AC0
KEY = 0xF7
IMAGE_EXTS = {".png", ".jpg", ".jpeg", ".gif"}
# Directories in startup_slice that are NOT part of the base original texture set.
SKIP_PREFIXES = ("locale/", "fonts/", "previews/", "reference/", "sounds/", "text/", "reanim/json/")


def xor_f7(data: bytes) -> bytes:
    table = bytes(b ^ KEY for b in range(256))
    return data.translate(table)


def parse_pak(raw: bytes):
    """Return (version, list[(name, blob)]) for a PopCap PAK v0 file."""
    if len(raw) < 8:
        raise SystemExit("pak too short")
    dec = xor_f7(raw)
    import struct
    magic, version = struct.unpack_from("<II", dec, 0)
    if magic != MAGIC:
        raise SystemExit(f"bad pak magic 0x{magic:08X} (expected 0x{MAGIC:08X})")
    if version != 0:
        raise SystemExit(f"unsupported pak version {version} (only v0 supported)")
    off = 8
    index = []
    while True:
        if off >= len(dec):
            raise SystemExit("pak index truncated before END flag")
        flags = dec[off]
        off += 1
        if flags & 0x80:
            break
        if flags != 0:
            raise SystemExit(f"unsupported pak entry flags 0x{flags:02X} at {off - 1}")
        nlen = dec[off]
        off += 1
        name = dec[off:off + nlen].decode("ascii")
        off += nlen
        size, _ft = struct.unpack_from("<IQ", dec, off)
        off += 12
        index.append((name, size))
    payload = len(dec) - off
    total = sum(s for _, s in index)
    if total != payload:
        raise SystemExit(f"pak index/payload mismatch: sum={total} payload={payload}")
    entries = []
    for name, size in index:
        blob = dec[off:off + size]
        off += size
        entries.append((name, blob))
    return version, entries


def safe_rel(name: str) -> str:
    p = name.replace("\\", "/")
    parts = [x for x in p.split("/") if x not in ("", ".")]
    if not parts or any(x == ".." for x in parts) or ":" in parts[0]:
        raise ValueError(f"unsafe pak path: {name!r}")
    return "/".join(parts)


def stem_of(path: str) -> str:
    return os.path.splitext(os.path.basename(path))[0].lower()


def image_size(blob: bytes):
    try:
        with Image.open(io.BytesIO(blob)) as im:
            return im.size
    except Exception:
        return None


def similarity(a_blob: bytes, b_blob: bytes) -> float | None:
    """Downscaled premultiplied-RGBA mean absolute error (0..255, lower = closer)."""
    try:
        with Image.open(io.BytesIO(a_blob)) as ia, Image.open(io.BytesIO(b_blob)) as ib:
            a = ia.convert("RGBA")
            b = ib.convert("RGBA")
            if a.size != b.size:
                return None
            w, h = a.size
            if max(w, h) > 192:
                k = 192.0 / max(w, h)
                a = a.resize((max(1, round(w * k)), max(1, round(h * k))), Image.Resampling.BILINEAR)
                b = b.resize(a.size, Image.Resampling.BILINEAR)
            import numpy as np
            aa = np.asarray(a).astype("float32")
            bb = np.asarray(b).astype("float32")
            # premultiply so transparent RGB garbage does not dominate
            pa = aa[:, :, :3] * (aa[:, :, 3:4] / 255.0)
            pb = bb[:, :, :3] * (bb[:, :, 3:4] / 255.0)
            rgb = np.abs(pa - pb).mean()
            alpha = np.abs(aa[:, :, 3] - bb[:, :, 3]).mean()
            return float(rgb + 0.5 * alpha)
    except Exception:
        return None


def walk_original(asset_root: str):
    for dp, _dns, fns in os.walk(asset_root):
        for f in sorted(fns):
            if os.path.splitext(f)[1].lower() not in IMAGE_EXTS:
                continue
            full = os.path.join(dp, f)
            rel = os.path.relpath(full, asset_root).replace("\\", "/")
            if rel.startswith(SKIP_PREFIXES):
                continue
            yield rel, full


def main() -> int:
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--pak", required=True, help="user-provided HD replacement pak (v0, XOR F7)")
    ap.add_argument("--asset-root", default="assets_local/generated/startup_slice",
                    help="original startup_slice root (read only)")
    ap.add_argument("--out", default="assets_local/generated/hd_texture_pack",
                    help="output mirror root (only textures + manifest + .gdignore are written)")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--report", default=None)
    ap.add_argument("--max-diff", type=float, default=44.0,
                    help="reject a candidate whose downscaled premultiplied MAE exceeds this")
    args = ap.parse_args()

    t0 = time.time()
    asset_root = os.path.abspath(args.asset_root)
    out_root = os.path.abspath(args.out)
    if not os.path.isdir(asset_root):
        raise SystemExit(f"original asset root not found: {asset_root}")
    raw = open(args.pak, "rb").read()
    pak_sha = hashlib.sha256(raw).hexdigest()
    version, entries = parse_pak(raw)
    names = [safe_rel(n) for n, _ in entries]
    if len(set(names)) != len(names):
        raise SystemExit("duplicate names in pak index")

    hd = {}
    for rel, (_n, blob) in zip(names, entries):
        if os.path.splitext(rel)[1].lower() not in IMAGE_EXTS:
            continue
        hd.setdefault(stem_of(rel), []).append((rel, blob))
    hd_sizes = {rel: image_size(blob) for rel, blob in sum(hd.values(), [])}
    print(f"pak={os.path.basename(args.pak)} bytes={len(raw)} sha256={pak_sha} version={version} entries={len(entries)} hd_images={sum(len(v) for v in hd.values())}")

    # source pak entries are still in memory: build rel -> blob lookup for output.
    hd_blob = {rel: blob for rel, blob in sum(hd.values(), [])}

    mapped, identical, skipped, ambiguous = [], [], [], []
    out_files = {}
    packed_png = {}
    total_bytes = 0
    for rel, full in walk_original(asset_root):
        orig_blob = open(full, "rb").read()
        osize = image_size(orig_blob)
        if osize is None:
            skipped.append((rel, "original not decodable"))
            continue
        cands = hd.get(stem_of(rel), [])
        if not cands:
            skipped.append((rel, "no HD stem"))
            continue
        sized = [(hrel, blob) for hrel, blob in cands if hd_sizes.get(hrel) == osize]
        if not sized:
            skipped.append((rel, f"no dims match ({osize[0]}x{osize[1]}; HD stems: {','.join(h for h,_ in cands)})"))
            continue
        best = None
        if len(sized) == 1:
            chosen, chosen_blob = sized[0]
            if len(cands) > 1:
                best = similarity(orig_blob, chosen_blob)
        else:
            scored = []
            for hrel, blob in sized:
                err = similarity(orig_blob, blob)
                scored.append((err if err is not None else 1e9, hrel))
            scored.sort(key=lambda x: x[0])
            best, chosen = scored[0][0], scored[0][1]
            chosen_blob = hd_blob[chosen]
            if best > args.max_diff:
                ambiguous.append((rel, [(h, round(e, 1)) for e, h in scored]))
                skipped.append((rel, f"ambiguous HD stems; best MAE {best:.1f} > {args.max_diff}"))
                continue
        if best is not None and best > args.max_diff:
            skipped.append((rel, f"similarity guard: MAE {best:.1f} > {args.max_diff} vs {chosen}"))
            continue
        hsha = hashlib.sha256(chosen_blob).hexdigest()
        osha = hashlib.sha256(orig_blob).hexdigest()
        if hsha == osha:
            identical.append(rel)
            continue
        # Alpha-preserving composite: a handful of bundle textures are pre-composited
        # transparency versions of an opaque original JPG (the bundle applied the
        # "underscore" gray alpha mask).  The HD pak converts the JPG colour to an
        # opaque PNG and leaves the same mask as a separate underscore PNG, so its
        # colour file has alpha=255 everywhere.  Copying that opaque alpha over a
        # transparent bundle texture would turn a masked sprite into an opaque
        # rectangle (e.g. SelectorScreen_BG_Left/Center/Right, CrazyDave_body1,
        # ZombieNote ink).  Keep the HD RGB, but restore the original bundle alpha
        # mask so shapes are preserved exactly.  All other textures keep the HD
        # pak's (repaired) alpha channel as shipped.
        alpha_from_original = False
        with Image.open(io.BytesIO(orig_blob)) as oi, Image.open(io.BytesIO(chosen_blob)) as hi:
            orig_alpha = oi.convert("RGBA").getchannel("A")
            hd_alpha = hi.convert("RGBA").getchannel("A")
            orig_transparent = orig_alpha.getextrema()[0] < 255
            hd_opaque = hd_alpha.getextrema()[0] == 255
            if orig_transparent and hd_opaque:
                rgba = hi.convert("RGBA")
                rgba.putalpha(orig_alpha)
                buf = io.BytesIO()
                rgba.save(buf, format="PNG")
                chosen_blob = buf.getvalue()
                alpha_from_original = True
                hsha = hashlib.sha256(chosen_blob).hexdigest()
        mapped.append(rel)
        total_bytes += len(chosen_blob)
        out_files[rel] = {
            "source": chosen,
            "sha256": hsha,
            "bytes": len(chosen_blob),
            "width": osize[0],
            "height": osize[1],
            "similarityMae": None if best is None else round(best, 2),
            "alphaFromOriginal": alpha_from_original,
            # local mirror path (always PNG bytes, so the extension is always .png)
            "mirror": "files/" + rel + ".png",
        }
        if alpha_from_original:
            packed_png[rel] = chosen_blob

    print(f"original textures scanned: {len(mapped) + len(identical) + len(skipped)}")
    print(f"mapped changed: {len(mapped)}  identical skipped: {len(identical)}  unmapped: {len(skipped)}  ambiguous: {len(ambiguous)}")
    print(f"mapped bytes: {total_bytes} ({total_bytes / 1048576.0:.1f} MiB)")

    if args.report:
        with open(args.report, "w", encoding="utf-8") as f:
            f.write(f"pak sha256 {pak_sha}\n")
            f.write(f"mapped {len(mapped)} identical {len(identical)} skipped {len(skipped)}\n")
            for rel in sorted(out_files):
                info = out_files[rel]
                f.write(f"MAP\t{rel}\t{info['source']}\t{info['width']}x{info['height']}\t{info['bytes']}\t{info['sha256']}\n")
            for rel in identical:
                f.write(f"IDENTICAL\t{rel}\n")
            for rel, why in skipped:
                f.write(f"SKIP\t{rel}\t{why}\n")
            for rel, scores in ambiguous:
                f.write(f"AMBIG\t{rel}\t{scores}\n")

    if args.dry_run:
        for rel in sorted(out_files)[:20]:
            print("  MAP", rel, "<-", out_files[rel]["source"])
        print("dry-run only; nothing written")
        return 0

    os.makedirs(out_root, exist_ok=True)
    old_manifest = os.path.join(out_root, "manifest.json")
    old_paths = set()
    if os.path.isfile(old_manifest):
        try:
            om = json.load(open(old_manifest, encoding="utf-8"))
            if om.get("kind") == "hd_texture_pack" and isinstance(om.get("files"), dict):
                for k, v in om["files"].items():
                    if isinstance(v, dict) and isinstance(v.get("mirror"), str):
                        old_paths.add(v["mirror"])
                    else:
                        old_paths.add(k)  # legacy layout: file stored at original-key path
        except Exception:
            old_paths = set()
    new_paths = {out_files[rel]["mirror"] for rel in out_files}
    for rel in sorted(old_paths - new_paths):
        p = os.path.join(out_root, *rel.split("/"))
        if os.path.isfile(p):
            os.remove(p)
    # drop now-empty legacy directories, if any (only inside out_root)
    for dp, dns, fns in os.walk(out_root, topdown=False):
        if dp == out_root:
            continue
        try:
            if not os.listdir(dp):
                os.rmdir(dp)
        except OSError:
            pass

    # Mirror files live under files/<original startup_slice relative path>.png and always
    # contain PNG bytes (the HD pak replaced the JPG backgrounds with lossless PNGs).
    # The manifest's files{key}.mirror field is the original-relative-key -> local-file map
    # the runtime HdTexturePack reads. This keeps JPG/PNG extension conversions and the 16
    # alpha-composited variants separate even when several original keys share one HD source.
    for rel in sorted(out_files):
        dst = os.path.join(out_root, *out_files[rel]["mirror"].split("/"))
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        blob = packed_png.get(rel, hd_blob[out_files[rel]["source"]])
        if not blob.startswith(b"\x89PNG\r\n\x1a\n"):
            raise SystemExit(f"mapped mirror bytes are not PNG for {rel}")
        with open(dst, "wb") as f:
            f.write(blob)

    manifest = {
        "schemaVersion": 1,
        "kind": "hd_texture_pack",
        "generatedBy": "tools/prepare_hd_texture_pack.py",
        "sourcePak": {
            "providedFileName": "植物大战僵尸高清修复贴图.pak",
            "pakSha256": pak_sha,
            "pakBytes": len(raw),
            "format": "PopCap PAK v0 (whole file XOR 0xF7)",
            "version": version,
            "entries": len(entries),
            "hdImages": sum(len(v) for v in hd.values()),
        },
        "mirrorLayout": "files/<original startup_slice relative path>.png (always PNG bytes). files{key}.mirror is the authoritative original-key -> local mirror path map read by HdTexturePack.",
        "layout": "The lookup key is the EXACT original startup_slice relative path. The mirror file content is the HD pak texture (or HD RGB + original bundle alpha for the 16 pre-composited masks).",
        "priority": "16:9-only wide assets > locale overrides > hd_texture_pack > original startup_slice",
        "alphaPolicy": "HD RGBA is kept as shipped; where the HD colour file is fully opaque but the original bundle texture is transparent (bundle pre-composited a separate alpha mask), the original bundle alpha is restored on top of the HD RGB (alphaFromOriginal=true).",
        "scope": "base textures only (images/**, reanim/textures/reanim/**, top-level bundle images); locale/*, fonts/*, previews/*, audio and JSON are never overridden",
        "counts": {
            "mapped": len(out_files),
            "identicalSkipped": len(identical),
            "unmapped": len(skipped),
            "mappedBytes": total_bytes,
        },
        "files": out_files,
        "identicalSkipped": sorted(identical),
        "unmapped": [{"path": rel, "reason": why} for rel, why in skipped],
    }
    with open(old_manifest, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    # keep Godot's importer out of this raw runtime-only mirror
    with open(os.path.join(out_root, ".gdignore"), "w", encoding="utf-8") as f:
        f.write("")
    with open(os.path.join(out_root, "README.md"), "w", encoding="utf-8") as f:
        f.write("# hd_texture_pack (local, git-ignored)\n\n")
        f.write("Generated by tools/prepare_hd_texture_pack.py from the user-provided HD replacement PAK.\n")
        f.write("Do not commit these textures. Re-run the builder with --pak to regenerate.\n")
        f.write(f"source pak sha256: {pak_sha}\n")
        f.write(f"mapped files: {len(out_files)} changed, {len(identical)} identical skipped, {len(skipped)} unmapped\n")
    print(f"wrote {len(out_files)} files + manifest + .gdignore to {out_root} in {time.time() - t0:.1f}s")
    return 0


if __name__ == "__main__":
    sys.exit(main())
