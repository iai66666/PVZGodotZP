#!/usr/bin/env python3
"""Static audit of the exported Android APK (zip, raw payload, ELF, managed code).

Usage:
    python tools/android/verify_apk.py <apk> [--source-generated <assets_local/generated>]
                                      [--expected-marker android-v100-1]

Exit code 0 only when every check passes. External checks (aapt2 badging, apksigner,
zipalign, icon pixel comparison) are recorded separately in the evidence folder.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import os
import struct
import sys
import zipfile

LAYERS = ('startup_slice', 'widescreen_16x9', 'hd_texture_pack')
SUFFIX = '.r78raw'
MARKER = 'android-v100-1'


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('apk')
    parser.add_argument('--source-generated', default=None)
    parser.add_argument('--expected-marker', default=MARKER)
    args = parser.parse_args()

    failures = []

    def check(condition: bool, message: str) -> None:
        print(('PASS ' if condition else 'FAIL ') + message)
        if not condition:
            failures.append(message)

    apk = os.path.abspath(args.apk)
    print('APK:', apk)
    print('APK bytes:', os.path.getsize(apk))
    apk_sha = sha256_file(apk)
    print('APK sha256:', apk_sha)
    z = zipfile.ZipFile(apk)
    infos = z.infolist()
    names = set(z.namelist())
    print('zip entries:', len(infos), 'uncompressed_total:', sum(i.file_size for i in infos), 'compressed_total:', sum(i.compress_size for i in infos))
    print('--- top-level ---')
    top = collections.defaultdict(lambda: [0, 0, 0])
    for i in infos:
        k = i.filename.split('/')[0]
        top[k][0] += 1; top[k][1] += i.file_size; top[k][2] += i.compress_size
    for k, v in sorted(top.items(), key=lambda kv: -kv[1][1]):
        print('  %-28s count=%-6d size=%-12d comp=%d' % (k, v[0], v[1], v[2]))
    print('--- assets top-level ---')
    ac = collections.defaultdict(lambda: [0, 0, 0])
    for i in infos:
        if i.filename.startswith('assets/'):
            parts = i.filename.split('/')
            k = '/'.join(parts[:3]) if len(parts) > 3 else '/'.join(parts[:2])
            ac[k][0] += 1; ac[k][1] += i.file_size; ac[k][2] += i.compress_size
    for k, v in sorted(ac.items(), key=lambda kv: -kv[1][1])[:40]:
        print('  %-60s count=%-6d size=%-12d comp=%d' % (k, v[0], v[1], v[2]))

    print('--- zip CRC (testzip) ---')
    bad = z.testzip()
    check(bad is None, 'zip CRC testzip == None (first bad: %r)' % bad)

    print('--- raw asset payload vs generated sources ---')
    if args.source_generated:
        generated = os.path.abspath(args.source_generated)
        total_expected = 0
        total_missing = 0
        total_mismatch = 0
        for layer in LAYERS:
            src = os.path.join(generated, layer)
            raw = []
            for root, _dirs, files in os.walk(src):
                for name in files:
                    if name.lower().endswith('.import'):
                        continue
                    full = os.path.join(root, name)
                    rel = os.path.relpath(full, src).replace(os.sep, '/')
                    raw.append((full, rel, name))
            entries = [n for n in names if n.startswith('assets/android_payload/' + layer + '/')]
            missing = []; mismatch = []
            ext = collections.Counter(); ext_bytes = collections.Counter()
            for full, rel, name in raw:
                entry = 'assets/android_payload/' + layer + '/' + rel + SUFFIX
                if entry not in names:
                    missing.append(entry); continue
                if sha256_file(full) != hashlib.sha256(z.read(entry)).hexdigest():
                    mismatch.append(entry); continue
                e = os.path.splitext(name)[1].lower(); ext[e] += 1; ext_bytes[e] += os.path.getsize(full)
            expected_names = set('assets/android_payload/' + layer + '/' + rel + SUFFIX for _f, rel, _n in raw)
            unexpected = sorted(set(entries) - expected_names)
            src_bytes = sum(os.path.getsize(f) for f, _r, _n in raw)
            print('layer %-16s source_raw=%-5d bytes=%-10d apk_entries=%-5d verified=%-5d missing=%d mismatch=%d unexpected=%d'
                  % (layer, len(raw), src_bytes, len(entries), len(raw) - len(missing) - len(mismatch), len(missing), len(mismatch), len(unexpected)))
            print('    apk size=%d compressed=%d ext=%s' % (sum(z.getinfo(n).file_size for n in entries), sum(z.getinfo(n).compress_size for n in entries), dict(ext)))
            total_expected += len(raw); total_missing += len(missing); total_mismatch += len(mismatch)
            check(not missing and not mismatch and not unexpected and len(entries) == len(raw), 'payload layer %s: %d/%d files byte-identical (sha256)' % (layer, len(raw) - len(missing) - len(mismatch), len(raw)))
        print('payload TOTAL expected=%d missing=%d mismatched=%d' % (total_expected, total_missing, total_mismatch))
    else:
        print('SKIP (no --source-generated)')
    print('payload .import leftovers:', sum(1 for n in names if n.startswith('assets/android_payload/') and n.endswith('.import')))

    print('--- sparse PCK path table ---')
    sp = z.read('assets/assets.sparsepck') if 'assets/assets.sparsepck' in names else b''
    print('sparsepck bytes:', len(sp))
    for layer in LAYERS:
        needle = ('android_payload/%s/' % layer).encode()
        print('  mentions %-38s %d' % (needle.decode(), sp.count(needle)))
    check(all(('android_payload/%s/' % layer).encode() in sp for layer in LAYERS), 'sparsepck path table mentions all three payload layers')

    print('--- managed assembly strings ---')
    dll_candidates = [n for n in names if n.endswith('/PVZGodotZP.dll') and '/publish/' in n]
    print('PVZGodotZP.dll candidates:', dll_candidates)
    for dll_name in dll_candidates:
        dll = z.read(dll_name)
        for text in ('res://android_payload', args.expected_marker, '.r78raw', 'widescreen_16x9', 'hd_texture_pack'):
            found = text.encode('utf-8') in dll or text.encode('utf-16-le') in dll
            print('  %s contains %r: %s' % (dll_name, text, found))
        check(args.expected_marker.encode('utf-16-le') in dll or args.expected_marker.encode('utf-8') in dll, 'assembly contains bundle marker %s' % args.expected_marker)

    print('--- excluded / redundant payloads ---')
    local_entries = [n for n in names if n.startswith('assets/assets_local/')]
    imported_entries = [n for n in names if n.startswith('assets/.godot/imported/')]
    check(not local_entries, 'no assets/assets_local entries in APK (%d)' % len(local_entries))
    check(not imported_entries, 'no assets/.godot/imported entries in APK (%d)' % len(imported_entries))
    build_junk = [n for n in names if n.startswith('assets/src/') and ('/obj/' in n or '/bin/' in n or 'sourcelink' in n.lower())]
    if build_junk:
        print('  build artifact entries:', build_junk[:10])
    check(not build_junk, 'no C# obj/bin/sourcelink build artifacts under assets/src (%d)' % len(build_junk))

    print('--- native libraries / ABI ---')
    libs = [i for i in infos if i.filename.startswith('lib/')]
    abis = sorted(set(i.filename.split('/')[1] for i in libs if i.filename.count('/') >= 2))
    print('ABIs:', abis)
    check(abis == ['arm64-v8a'], 'only arm64-v8a native libraries')
    for i in libs:
        if i.filename.startswith('lib/arm64-v8a/') and i.filename.endswith('.so'):
            d = z.read(i)
            endian = '<' if d[5] == 1 else '>'
            machine = struct.unpack_from(endian + 'H', d, 18)[0]
            phoff = struct.unpack_from(endian + 'Q', d, 32)[0]
            phentsize, phnum = struct.unpack_from(endian + 'HH', d, 54)
            aligns = []
            for n in range(phnum):
                off = phoff + n * phentsize
                if struct.unpack_from(endian + 'I', d, off)[0] == 1:
                    aligns.append(struct.unpack_from(endian + 'Q', d, off + 48)[0])
            print('  %-70s size=%-10d machine=%d PT_LOAD_align=%s' % (i.filename, i.file_size, machine, ','.join(hex(a) for a in sorted(set(aligns)))))
            check(machine == 183 and aligns and all(a % 0x4000 == 0 for a in aligns), 'ELF AArch64 + 16KB-compatible PT_LOAD: ' + i.filename)

    print('--- managed assemblies under assets/.godot/mono/publish ---')
    mp = [i for i in infos if i.filename.startswith('assets/.godot/mono/publish/')]
    print('mono publish total=%d size=%d' % (len(mp), sum(i.file_size for i in mp)))
    for i in mp:
        if any(k in i.filename.lower() for k in ('pvzgodotzp', 'godotsharp', 'runtimeconfig', 'deps.json')):
            print('  %-100s %d' % (i.filename, i.file_size))
    check(any('PVZGodotZP.dll' in i.filename for i in mp), 'PVZGodotZP.dll is published in the APK')

    print('--- signature-related files present ---')
    print('  META-INF entries:', sorted(n for n in names if n.startswith('META-INF/'))[:20])
    print('--- verification result ---')
    if failures:
        print('FAILURES: %d' % len(failures))
        for f in failures:
            print('  - ' + f)
        return 1
    print('ALL STATIC CHECKS PASSED')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
