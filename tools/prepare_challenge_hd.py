#!/usr/bin/env python3
"""Build the derived HD layer for the three Challenge (Mini-Games / Puzzle / Survival) pages.

The 1.0.0.1051 originals have NO higher-resolution challenge art: the background is 800x600
and both icon strips are 80x65 cells. This tool therefore never replaces or invents art: it
creates a 4x derived copy of the exact shipped pixels and records provenance in a manifest.

  * JPEG sources (background + two icon strips) go through Swin2SR compressed-SR x4 ONNX
    (Xenova/swin2SR-compressed-sr-x4-48, a PSNR/SSIM restoration network) which removes
    JPEG ringing/blocking and reconstructs clean edges.
  * PNG sprites (frames, lock, trophies, buttons) are clean already: premultiplied-alpha
    Lanczos-4x resize plus a light unsharp mask.

Runtime: ChallengeMenuScreen looks up images/hd/<name>.png and falls back to the original
when the derived file is absent (a fresh asset bundle without this layer still works).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import sys
import time

import numpy as np
from PIL import Image, ImageFilter

SCALE = 4
MODEL_REL = 'images/hd/Challenge_Thumbnails.png'
MODEL_URL = 'https://huggingface.co/Xenova/swin2SR-compressed-sr-x4-48/resolve/main/onnx/model.onnx'

# (original relative path, method)
ASSETS = [
    ('images/Challenge_Background.jpg', 'swin2sr-compressed-x4'),
    ('images/Challenge_Thumbnails.jpg', 'swin2sr-compressed-x4'),
    ('images/Survival_Thumbnails.jpg', 'swin2sr-compressed-x4'),
    ('images/Challenge_Window.png', 'premultiplied-lanczos4-unsharp'),
    ('images/Challenge_Window_Highlight.png', 'premultiplied-lanczos4-unsharp'),
    ('images/lock.png', 'premultiplied-lanczos4-unsharp'),
    ('images/trophy.png', 'premultiplied-lanczos4-unsharp'),
    ('images/Minigame_trophy.png', 'premultiplied-lanczos4-unsharp'),
    ('images/SeedChooser_Button2.png', 'premultiplied-lanczos4-unsharp'),
    ('images/SeedChooser_Button2_Glow.png', 'premultiplied-lanczos4-unsharp'),
]


def sha256(path: str) -> str:
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


class Swin2Sr:
    def __init__(self, model_path: str):
        import onnxruntime as ort
        self.sess = ort.InferenceSession(model_path, providers=['CPUExecutionProvider'])
        self.window = 48 if 'compressed' in os.path.basename(model_path).lower() else 64

    def upscale(self, im: Image.Image) -> Image.Image:
        arr = np.asarray(im.convert('RGB'), dtype=np.uint8)
        h, w = arr.shape[:2]
        ph = (-h) % self.window
        pw = (-w) % self.window
        pad = np.pad(arr, ((0, ph), (0, pw), (0, 0)), mode='reflect')
        x = (pad.astype(np.float32) / 255.0).transpose(2, 0, 1)[None]
        y = self.sess.run(None, {'pixel_values': x})[0][0].transpose(1, 2, 0)
        y = np.clip(y[:h * SCALE, :w * SCALE], 0.0, 1.0)
        return Image.fromarray((y * 255.0 + 0.5).astype(np.uint8), 'RGB')


def upscale_sprite(im: Image.Image) -> Image.Image:
    rgba = np.asarray(im.convert('RGBA'), dtype=np.float32) / 255.0
    w, h = im.width * SCALE, im.height * SCALE
    alpha = Image.fromarray((rgba[..., 3] * 255.0 + 0.5).astype(np.uint8), 'L')
    alpha_hi = alpha.resize((w, h), Image.Resampling.LANCZOS)
    out = []
    for c in range(3):
        premult = Image.fromarray((rgba[..., c] * rgba[..., 3] * 255.0 + 0.5).astype(np.uint8), 'L')
        hi = premult.resize((w, h), Image.Resampling.LANCZOS).filter(
            ImageFilter.UnsharpMask(radius=2.0, percent=70, threshold=2))
        out.append(np.asarray(hi, dtype=np.float32) / 255.0)
    a = np.asarray(alpha_hi, dtype=np.float32) / 255.0
    rgb = np.stack(out, axis=-1)
    rgb = np.where(a[..., None] > 1e-4, rgb / np.maximum(a[..., None], 1e-4), 0.0)
    rgb = np.clip(rgb, 0.0, 1.0)
    rgba_hi = np.concatenate([rgb, a[..., None]], axis=-1)
    return Image.fromarray((rgba_hi * 255.0 + 0.5).astype(np.uint8), 'RGBA')


def roundtrip_mae(orig: Image.Image, derived: Image.Image) -> float:
    # RGB MAE after returning to the original size; RGBA sprites are weighted by the
    # original alpha so fully transparent (undefined-colour) pixels cannot skew the value.
    a = np.asarray(orig.convert('RGB'), dtype=np.float32)
    b = np.asarray(derived.convert('RGB').resize(orig.size, Image.Resampling.LANCZOS), dtype=np.float32)
    diff = np.abs(a - b).mean(axis=-1)
    if 'A' in orig.getbands():
        weight = np.asarray(orig.getchannel('A'), dtype=np.float32) / 255.0
        total = float(weight.sum())
        return float((diff * weight).sum() / total) if total > 0 else 0.0
    return float(diff.mean())


def main() -> int:
    here = os.path.dirname(os.path.abspath(__file__))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project-root', default=os.path.dirname(here))
    parser.add_argument('--model', default=os.environ.get('PVZ_SWIN2SR_MODEL', ''),
                        help='Swin2SR compressed-sr-x4-48 ONNX (only needed for JPEG assets)')
    parser.add_argument('--only-sprite', action='store_true', help='skip the JPEG SR assets')
    parser.add_argument('--manifest-only', action='store_true',
                        help='do not regenerate images; rebuild the manifest from existing derived files')
    args = parser.parse_args()
    root = os.path.abspath(args.project_root)
    images = os.path.join(root, 'assets_local', 'generated', 'startup_slice', 'images')
    out_dir = os.path.join(images, 'hd')
    os.makedirs(out_dir, exist_ok=True)
    sr = None
    if args.model and not args.only_sprite:
        sr = Swin2Sr(args.model)
    entries = []
    for rel, method in ASSETS:
        if method.startswith('swin2sr') and sr is None:
            print('SKIP (no --model): ' + rel)
            continue
        src = os.path.join(images, os.path.basename(rel))
        if not os.path.exists(src):
            print('MISSING source: ' + src, file=sys.stderr)
            return 2
        orig = Image.open(src)
        orig.load()
        t0 = time.time()
        dst_name = os.path.splitext(os.path.basename(rel))[0] + '.png'
        dst = os.path.join(out_dir, dst_name)
        if args.manifest_only and os.path.exists(dst):
            derived = Image.open(dst)
            derived.load()
        else:
            if args.manifest_only:
                print('MISSING derived file for manifest-only: ' + dst, file=sys.stderr)
                return 2
            derived = sr.upscale(orig) if method.startswith('swin2sr') else upscale_sprite(orig)
            derived.save(dst, 'PNG', optimize=False, compress_level=6)
        entry = {
            'original': rel,
            'originalSha256': sha256(src),
            'originalSize': [orig.width, orig.height],
            'originalMode': orig.mode,
            'derived': 'images/hd/' + dst_name,
            'derivedSha256': sha256(dst),
            'derivedSize': [derived.width, derived.height],
            'derivedBytes': os.path.getsize(dst),
            'scale': SCALE,
            'method': method,
            'roundtripMae': round(roundtrip_mae(orig, derived), 4),
        }
        entries.append(entry)
        print('%-34s %s -> %s  %.1fs  MAE=%.3f' % (os.path.basename(rel), orig.size, derived.size,
                                                   time.time() - t0, entry['roundtripMae']))
    manifest = {
        'schemaVersion': 1,
        'kind': 'derived_hd_layer',
        'purpose': 'Challenge menu (Mini-Games / Puzzle / Survival) 4x derived art; original 1051 assets are 800x600 and 80x65 only.',
        'policy': 'Derived from the shipped originals; never replaces them. Runtime falls back to originals when a file is missing.',
        'model': {'name': 'Swin2SR compressed-sr-x4-48 ONNX (Xenova export)', 'url': MODEL_URL,
                  'sha256': sha256(args.model) if args.model and os.path.exists(args.model) else ''},
        'spriteFilter': {'resample': 'Lanczos4 (premultiplied alpha)', 'unsharpRadius': 2.0, 'unsharpPercent': 70, 'unsharpThreshold': 2},
        'entries': entries,
    }
    with open(os.path.join(out_dir, 'challenge_manifest.json'), 'w', encoding='utf-8') as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
        f.write('\n')
    print('wrote', len(entries), 'entries ->', out_dir)
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
