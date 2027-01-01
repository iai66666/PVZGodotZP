#!/usr/bin/env python3
"""Patch the installed Godot Android source template with PVZGodotZP's GodotApp.java override.

The Android export preset builds with Gradle (use_gradle_build=true) and leaves
gradle_build/android_source_template empty, so Godot 4.8 uses
%APPDATA%/Godot/export_templates/4.8.stable.mono/android_source.zip.
This script replaces ONLY the dataLib GodotApp.java entry in that zip with
tools/android/GodotApp.java (required display refresh-rate request), after a one-time
pristine backup. All other entries are copied unchanged. Re-running is a no-op.
"""
import argparse
import hashlib
import os
import shutil
import sys
import zipfile

ENTRY = 'dataLib/src/main/java/com/godot/game/GodotApp.java'
PRISTINE_GODOTAPP_SHA = 'afb7dda36fbd1650cd07f9e1f5d80eea2135925b107bd2a2e1cd5f50c4ec9893'
EXPECTED_VERSION = '4.8.stable.mono'

def sha256_file(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()

def default_repo_root():
    return os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

def default_source_zip():
    appdata = os.environ.get('APPDATA') or os.path.join(os.path.expanduser('~'), 'AppData', 'Roaming')
    return os.path.join(appdata, 'Godot', 'export_templates', EXPECTED_VERSION, 'android_source.zip')

def main():
    ap = argparse.ArgumentParser(description=__doc__)
    default_root = default_repo_root()
    ap.add_argument('--godot-app', default=os.path.join(default_root, 'tools', 'android', 'GodotApp.java'))
    ap.add_argument('--source-zip', default=default_source_zip())
    ap.add_argument('--backup-dir', default=os.path.join(default_root, 'work', 'android-template-backup'))
    ap.add_argument('--restore', action='store_true', help='restore the pristine backup over the installed template')
    args = ap.parse_args()

    source = os.path.abspath(args.source_zip)
    override = os.path.abspath(args.godot_app)
    backup_dir = os.path.abspath(args.backup_dir)
    backup = os.path.join(backup_dir, 'android_source-' + EXPECTED_VERSION + '-pristine.zip')

    if not os.path.isfile(source):
        print('ERROR: android_source.zip not found: ' + source)
        return 2
    if args.restore:
        if not os.path.isfile(backup):
            print('ERROR: backup not found: ' + backup)
            return 2
        shutil.copyfile(backup, source)
        print('RESTORED source=' + source + ' backup=' + backup + ' sha256=' + sha256_file(source))
        return 0
    if not os.path.isfile(override):
        print('ERROR: GodotApp.java override not found: ' + override)
        return 2
    override_bytes = open(override, 'rb').read()
    override_sha = hashlib.sha256(override_bytes).hexdigest()
    if b'PVZ_PERF_V118' not in override_bytes:
        print('ERROR: override does not contain the PVZ_PERF_V118 marker; refusing to patch')
        return 2

    try:
        with zipfile.ZipFile(source, 'r') as z:
            names = z.namelist()
            if ENTRY not in names:
                print('ERROR: template entry missing: ' + ENTRY)
                return 2
            version = z.read('.build_version').decode('ascii', 'replace').strip() if '.build_version' in names else ''
            current = z.read(ENTRY)
        if version and version != EXPECTED_VERSION:
            print('ERROR: unexpected Godot Android template version: ' + version + ' (expected ' + EXPECTED_VERSION + ')')
            return 2
        if not version:
            print('NOTE: android_source.zip has no .build_version entry; validating the pristine GodotApp.java hash instead')
        current_sha = hashlib.sha256(current).hexdigest()
        if current_sha == override_sha:
            print('ALREADY_PATCHED source=' + source + ' godot_app_sha=' + override_sha)
            return 0
        if current_sha != PRISTINE_GODOTAPP_SHA and b'PVZ_PERF_V118' not in current:
            print('ERROR: GodotApp.java in template is neither pristine 4.8 nor our override: ' + current_sha)
            return 2

        os.makedirs(backup_dir, exist_ok=True)
        if not os.path.isfile(backup):
            shutil.copyfile(source, backup)
            with zipfile.ZipFile(backup, 'r') as zb:
                if hashlib.sha256(zb.read(ENTRY)).hexdigest() != PRISTINE_GODOTAPP_SHA:
                    print('ERROR: backup verification failed')
                    return 2
            print('BACKUP created=' + backup + ' sha256=' + sha256_file(backup))
        else:
            print('BACKUP exists=' + backup + ' sha256=' + sha256_file(backup))

        before_sha = sha256_file(source)
        temp = source + '.pvz-patch.tmp'
        try:
            if os.path.exists(temp): os.remove(temp)
            with zipfile.ZipFile(source, 'r') as zin:
                infos = zin.infolist()
                old_info = {i.filename: (i.CRC, i.file_size) for i in infos}
                with zipfile.ZipFile(temp, 'w', compression=zipfile.ZIP_DEFLATED, allowZip64=True) as zout:
                    for info in infos:
                        data = override_bytes if info.filename == ENTRY else zin.read(info.filename)
                        zi = zipfile.ZipInfo(info.filename, date_time=info.date_time)
                        zi.compress_type = info.compress_type
                        zi.external_attr = info.external_attr
                        zi.internal_attr = info.internal_attr
                        zi.create_system = info.create_system
                        zi.comment = info.comment
                        zout.writestr(zi, data)
            with zipfile.ZipFile(temp, 'r') as zt:
                bad = zt.testzip()
                if bad is not None:
                    print('ERROR: rebuilt template failed testzip at ' + str(bad))
                    return 2
                if zt.namelist() != names:
                    print('ERROR: entry list/order changed'); return 2
                if zt.read(ENTRY) != override_bytes:
                    print('ERROR: rebuilt GodotApp.java mismatch'); return 2
                for n in names:
                    if n == ENTRY: continue
                    ni = zt.getinfo(n)
                    if (ni.CRC, ni.file_size) != old_info[n]:
                        print('ERROR: unexpected change in entry ' + n); return 2
            os.replace(temp, source)
        finally:
            if os.path.exists(temp):
                try: os.remove(temp)
                except OSError: pass
        after_sha = sha256_file(source)
        print('PATCHED source=' + source)
        print('  backup=' + backup)
        print('  replaced_entry=' + ENTRY)
        print('  godot_app_sha=' + override_sha + ' bytes=' + str(len(override_bytes)))
        print('  template_sha_before=' + before_sha)
        print('  template_sha_after=' + after_sha)
        print('  other_entries_unchanged=' + str(len(names) - 1) + ' testzip=None')
        return 0
    except Exception as e:
        print('ERROR: ' + type(e).__name__ + ': ' + str(e))
        return 2

if __name__ == '__main__':
    sys.exit(main())
