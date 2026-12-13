"""PopCap PAK v0 reader (Plants vs Zombies 1.0.0.1051).

Original implementation written for PVZGodotZP. Format facts:
  - the whole file is XOR-obfuscated with 0xF7
  - u32 magic 0xBAC04AC0, u32 version 0
  - per entry: u8 flags (0x80 = FILEFLAGS_END, 0 = normal), u8 nameLen,
    name bytes (ASCII; GBK fallback), u32 stored size, u64 Windows FILETIME
  - payload is the concatenation of all entries, in index order

No third-party code is copied; the format was cross-checked against the public
PopCap framework documentation and PvZ-Portable source comments.
"""
from __future__ import annotations

import hashlib
import json
import os
import struct
import sys

MAGIC = 0xBAC04AC0
XOR_KEY = 0xF7
XOR_TABLE = bytes(b ^ XOR_KEY for b in range(256))
EPOCH_AS_FILETIME = 116444736000000000
HUNDREDS_OF_NS = 10000000


class PakError(Exception):
    pass


def _decode_name(raw: bytes) -> str:
    for enc in ("ascii", "gbk", "utf-8"):
        try:
            return raw.decode(enc)
        except UnicodeDecodeError:
            continue
    return raw.decode("latin-1")


def _filetime_iso(ft: int):
    if ft in (0, 0xFFFFFFFFFFFFFFFF):
        return None
    secs, ns100 = divmod(ft - EPOCH_AS_FILETIME, HUNDREDS_OF_NS)
    from datetime import datetime, timezone
    try:
        return datetime.fromtimestamp(secs, timezone.utc).replace(microsecond=ns100 // 10).isoformat()
    except (OverflowError, OSError, ValueError):
        return None


def read_pak(path: str):
    """Return (data, entries). entries[i] has name/size/filetime/offset."""
    raw = open(path, "rb").read()
    data = raw.translate(XOR_TABLE)
    if len(data) < 8:
        raise PakError("file too short")
    magic, version = struct.unpack_from("<II", data, 0)
    if magic != MAGIC:
        raise PakError(f"bad magic 0x{magic:08X}, expected 0x{MAGIC:08X} (is this a PvZ 1.0 PAK?)")
    if version != 0:
        raise PakError(f"unsupported PAK version {version}")
    pos = 8
    entries = []
    while True:
        if pos >= len(data):
            raise PakError("directory table truncated: missing FILEFLAGS_END")
        flags = data[pos]
        pos += 1
        if flags & 0x80:
            break
        if flags != 0:
            print(f"warning: directory entry {len(entries)} has flags 0x{flags:02X}", file=sys.stderr)
        nlen = data[pos]
        pos += 1
        name = _decode_name(data[pos:pos + nlen])
        pos += nlen
        size, ft = struct.unpack_from("<IQ", data, pos)
        pos += 12
        entries.append(dict(name=name, size=size, filetime=ft, offset=pos))
        pos += 0  # data begins after the whole table; offset fixed up below
    total = sum(e["size"] for e in entries)
    if pos + total != len(data):
        raise PakError(f"payload mismatch: index {pos} + sum {total} != file {len(data)}")
    cursor = pos
    for e in entries:
        e["offset"] = cursor
        cursor += e["size"]
    return data, entries


def safe_rel(name: str) -> str:
    rel = name.replace("\\", "/")
    parts = [p for p in rel.split("/") if p not in ("", ".")]
    if not parts or any(p == ".." for p in parts) or ":" in parts[0]:
        raise PakError(f"unsafe archive path: {name!r}")
    return "/".join(parts)


def extract(pak_path: str, out_dir: str, manifest_path: str | None = None) -> dict:
    data, entries = read_pak(pak_path)
    os.makedirs(out_dir, exist_ok=True)
    rows = []
    bad = 0
    for i, e in enumerate(entries):
        rel = safe_rel(e["name"])
        blob = data[e["offset"]:e["offset"] + e["size"]]
        dst = os.path.join(out_dir, *rel.split("/"))
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        with open(dst, "wb") as f:
            f.write(blob)
        sha = hashlib.sha256(blob).hexdigest()
        if os.path.getsize(dst) != e["size"] or hashlib.sha256(open(dst, "rb").read()).hexdigest() != sha:
            bad += 1
            print(f"verify failed: {rel}", file=sys.stderr)
        rows.append(dict(index=i, name=e["name"], rel=rel, size=e["size"], sha256=sha,
                         filetime=e["filetime"], mtime=_filetime_iso(e["filetime"]), offset=e["offset"]))
    meta = dict(pak=os.path.abspath(pak_path), pak_bytes=len(open(pak_path, "rb").read()),
                pak_sha256=hashlib.sha256(open(pak_path, "rb").read()).hexdigest(),
                format="PopCap PAK v0 / magic 0xBAC04AC0 / whole-file XOR 0xF7",
                index_bytes=entries[0]["offset"] if entries else 0,
                entry_count=len(rows), bytes_total=sum(r["size"] for r in rows),
                verified_bad=bad, entries=rows)
    if manifest_path:
        os.makedirs(os.path.dirname(os.path.abspath(manifest_path)), exist_ok=True)
        with open(manifest_path, "w", encoding="utf-8") as f:
            json.dump(meta, f, ensure_ascii=False, indent=1)
    return meta
