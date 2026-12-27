#!/usr/bin/env python3
"""Generate Android launcher icons from the very same app_icon.ico the Windows EXE uses.

The .ico is the multi-size original PVZ icon (16/32/48/256). Launcher outputs:
  icon_192.png                 legacy launcher icon (192x192, transparent background)
  icon_foreground_432.png      adaptive foreground: icon inside the 66/108 safe zone
  icon_background_432.png      adaptive background: solid white
  icon_monochrome_432.png      Android 13+ themed-icon silhouette

Usage:
    python tools/android/make_launcher_icons.py
    python tools/android/make_launcher_icons.py --preview <png path>
"""
from __future__ import annotations

import argparse
import os
from PIL import Image, ImageDraw

ICON_DIR_NAME = 'android_icons'
MAIN = 192
ADAPTIVE = 432
# Android adaptive icons: 108dp canvas, 66dp guaranteed safe zone -> 66/108 of 432 = 264 px.
SAFE = round(ADAPTIVE * 66 / 108)
BACKGROUND = (255, 255, 255, 255)


def largest_frame(ico_path: str) -> Image.Image:
    ico = Image.open(ico_path)
    sizes = ico.info.get('sizes') or {ico.size}
    ico.size = max(sizes, key=lambda s: s[0] * s[1])
    ico.load()
    return ico.convert('RGBA')


def write_preview(main: Image.Image, foreground: Image.Image, out_path: str) -> None:
    pad = 24
    width = pad * 3 + MAIN + ADAPTIVE
    sheet = Image.new('RGBA', (width, ADAPTIVE + pad * 2), (70, 84, 74, 255))
    sheet.alpha_composite(main, (pad, pad + (ADAPTIVE - MAIN) // 2))
    # Round launcher mask (72dp of 108dp = 288 px) over the adaptive background + foreground.
    layer = Image.new('RGBA', (ADAPTIVE, ADAPTIVE), (0, 0, 0, 0))
    layer.alpha_composite(Image.new('RGBA', (ADAPTIVE, ADAPTIVE), BACKGROUND))
    layer.alpha_composite(foreground)
    mask = Image.new('L', (ADAPTIVE, ADAPTIVE), 0)
    draw = ImageDraw.Draw(mask)
    inset = (ADAPTIVE - 288) // 2
    draw.ellipse((inset, inset, inset + 288, inset + 288), fill=255)
    masked = Image.new('RGBA', (ADAPTIVE, ADAPTIVE), (0, 0, 0, 0))
    masked.paste(layer, (0, 0), mask)
    sheet.alpha_composite(masked, (pad * 2 + MAIN, pad))
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    sheet.convert('RGB').save(out_path)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    here = os.path.dirname(os.path.abspath(__file__))
    project = os.path.dirname(os.path.dirname(here))
    generated = os.path.join(project, 'assets_local', 'generated')
    parser.add_argument('--ico', default=os.path.join(generated, 'app_icon.ico'))
    parser.add_argument('--out-dir', default=os.path.join(generated, ICON_DIR_NAME))
    parser.add_argument('--preview', default=None)
    args = parser.parse_args()

    frame = largest_frame(args.ico)
    if frame.size != (256, 256):
        print('note: largest ICO frame is %dx%d (expected 256x256)' % frame.size)
    os.makedirs(args.out_dir, exist_ok=True)

    main = frame.resize((MAIN, MAIN), Image.Resampling.LANCZOS)
    main.save(os.path.join(args.out_dir, 'icon_192.png'))

    content = frame.resize((SAFE, SAFE), Image.Resampling.LANCZOS)
    foreground = Image.new('RGBA', (ADAPTIVE, ADAPTIVE), (0, 0, 0, 0))
    offset = (ADAPTIVE - SAFE) // 2
    foreground.alpha_composite(content, (offset, offset))
    foreground.save(os.path.join(args.out_dir, 'icon_foreground_432.png'))

    background = Image.new('RGBA', (ADAPTIVE, ADAPTIVE), BACKGROUND)
    background.save(os.path.join(args.out_dir, 'icon_background_432.png'))

    alpha = foreground.getchannel('A')
    monochrome = Image.new('RGBA', (ADAPTIVE, ADAPTIVE), (255, 255, 255, 255))
    monochrome.putalpha(alpha)
    monochrome.save(os.path.join(args.out_dir, 'icon_monochrome_432.png'))

    if args.preview:
        write_preview(main, foreground, args.preview)

    print('ico: %s (%d bytes) frame=%s' % (args.ico, os.path.getsize(args.ico), frame.size))
    for name in ('icon_192.png', 'icon_foreground_432.png', 'icon_background_432.png', 'icon_monochrome_432.png'):
        p = os.path.join(args.out_dir, name)
        with Image.open(p) as im:
            print('%s size=%s mode=%s sha256=%s' % (name, im.size, im.mode, __import__('hashlib').sha256(open(p, 'rb').read()).hexdigest()))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
