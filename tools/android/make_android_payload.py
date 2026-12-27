#!/usr/bin/env python3
"""Build the raw asset payload that the Android APK carries as non-resource files.

The Android runtime has no loose assets/ folder beside the executable (the Windows
release keeps startup_slice / widescreen_16x9 / hd_texture_pack next to the EXE).
The APK therefore ships every raw file of those three generated layers under
android_payload/<layer>/<file>.r78raw: the unknown .r78raw suffix keeps Godot from
importing the bytes, so include_filter copies them verbatim into the exported PCK.
AndroidAssetBootstrap strips the suffix when it extracts them to user:// on first run.

Usage (from the project root):
    python tools/android/make_android_payload.py
    python tools/android/make_android_payload.py --dest D:/staging/proj/android_payload
"""
from __future__ import annotations

import argparse
import collections
import os
import shutil
import sys

LAYERS = ('startup_slice', 'widescreen_16x9', 'hd_texture_pack')
SUFFIX = '.r78raw'


def build_layer(src: str, dst: str):
    count = 0
    total = 0
    exts = collections.Counter()
    for root, _dirs, files in os.walk(src):
        rel_root = os.path.relpath(root, src)
        out_root = dst if rel_root == '.' else os.path.join(dst, rel_root)
        os.makedirs(out_root, exist_ok=True)
        for name in files:
            # .import are Godot import descriptors, not runtime bytes.
            # A concurrent editor import may leave/rename transient *.import<id>.tmp
            # sidecars in the source tree; they are never runtime assets either.
            lower = name.lower()
            if lower.endswith('.import') or lower.endswith('.tmp'):
                continue
            s = os.path.join(root, name)
            d = os.path.join(out_root, name + SUFFIX)
            shutil.copyfile(s, d)
            count += 1
            total += os.path.getsize(s)
            exts[os.path.splitext(name)[1].lower()] += 1
    return count, total, exts


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    here = os.path.dirname(os.path.abspath(__file__))
    default_root = os.path.dirname(os.path.dirname(here))
    parser.add_argument('--project-root', default=default_root)
    parser.add_argument('--dest', default=None, help='default: <project-root>/android_payload')
    args = parser.parse_args()

    project = os.path.abspath(args.project_root)
    generated = os.path.join(project, 'assets_local', 'generated')
    dest = os.path.abspath(args.dest) if args.dest else os.path.join(project, 'android_payload')
    if not os.path.isdir(generated):
        print('missing generated asset directory: ' + generated, file=sys.stderr)
        return 2
    for layer in LAYERS:
        if not os.path.isdir(os.path.join(generated, layer)):
            print('missing asset layer: ' + os.path.join(generated, layer), file=sys.stderr)
            return 2
    if os.path.exists(dest):
        shutil.rmtree(dest)
    os.makedirs(dest)
    grand_files = 0
    grand_bytes = 0
    for layer in LAYERS:
        count, total, exts = build_layer(os.path.join(generated, layer), os.path.join(dest, layer))
        grand_files += count
        grand_bytes += total
        print('layer %-16s files=%-5d bytes=%-10d %s' % (layer, count, total, dict(exts)))
    print('payload files=%d bytes=%d' % (grand_files, grand_bytes))
    print('destination: ' + dest)
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
