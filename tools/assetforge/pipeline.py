"""AssetForge pipeline: extract, decode, export, bundle and verify PvZ 1.0 assets.

All paths are arguments; nothing is baked to a specific machine. The tools never
download assets and never write into the game installation.
"""
from __future__ import annotations

import argparse
import collections
import hashlib
import json
import os
import re
import shutil
import struct
import sys

import compiled as C

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def load_json(path: str):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def write_json(path: str, value) -> None:
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(value, f, ensure_ascii=False, indent=1)


# ----------------------------------------------------------------- unpak
def build_manifest(pak_path: str, out_dir: str, manifest_path: str):
    import pak
    return pak.extract(pak_path, out_dir, manifest_path)


# ----------------------------------------------------------------- CN tree
def index_tree(root: str, manifest_path: str):
    rows = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames.sort()
        for fn in sorted(filenames):
            p = os.path.join(dirpath, fn)
            rel = os.path.relpath(p, root).replace(os.sep, "/")
            try:
                data = open(p, "rb").read()
            except OSError as e:
                print("skip", rel, e, file=sys.stderr)
                continue
            rows.append(dict(rel=rel, size=len(data), sha256=sha256_bytes(data)))
    meta = dict(root=os.path.abspath(root), file_count=len(rows),
                bytes_total=sum(r["size"] for r in rows), files=rows)
    write_json(manifest_path, meta)
    return meta


def compare_trees(en_manifest_path: str, cn_manifest_path: str, out_path: str):
    en = load_json(en_manifest_path)
    cn = load_json(cn_manifest_path)
    enmap = {e["rel"].lower(): e for e in en["entries"]}
    cnmap = {e["rel"].lower(): e for e in cn["files"]}
    same, diff, only_en, only_cn = [], [], [], []
    for key, e in enmap.items():
        if key not in cnmap:
            only_en.append(e["rel"])
        elif cnmap[key]["sha256"] == e["sha256"]:
            same.append(e["rel"])
        else:
            diff.append(dict(path=e["rel"], en_size=e["size"], cn_size=cnmap[key]["size"]))
    for key, e in cnmap.items():
        if key not in enmap:
            only_cn.append(e["rel"])
    en_by_sha = collections.defaultdict(list)
    for e in en["entries"]:
        en_by_sha[e["sha256"]].append(e["rel"])
    renamed, extra = [], []
    for rel in only_cn:
        row = cnmap[rel.lower()]
        if row["sha256"] in en_by_sha:
            renamed.append(dict(cn=rel, en=en_by_sha[row["sha256"]][0]))
        else:
            extra.append(rel)

    def top(rel):
        return rel.split("/")[0]

    def ext(rel):
        return os.path.splitext(rel)[1].lower()

    summary = dict(en_count=len(en["entries"]), cn_count=len(cn["files"]), same_hash=len(same),
                   different=len(diff), only_en=len(only_en), cn_extra=len(extra),
                   cn_renamed_same_content=len(renamed),
                   only_en_by_dir=dict(collections.Counter(top(x) for x in only_en)),
                   diff_by_dir=dict(collections.Counter(top(d["path"]) for d in diff)),
                   cn_extra_by_dir=dict(collections.Counter(top(x) for x in extra)),
                   cn_extra_by_ext=dict(collections.Counter(ext(x) for x in extra)))
    result = dict(summary=summary, same=same, different=diff, only_en=only_en,
                  cn_extra=extra, cn_renamed_same_content=renamed)
    write_json(out_path, result)
    return result


# ----------------------------------------------------------------- reanim
PREFERRED_SAMPLE = ["anim_full_idle", "anim_idle", "anim_walk", "anim_idle2", "anim_stem"]


def export_reanim_file(path: str, stem: str, manifest: dict, out_dir: str,
                       resolver: C.ImageResolver, sample: bool):
    data = open(path, "rb").read()
    doc = C.decode_reanim(data)
    res = C.resolve_tracks(doc)
    anims = C.animations(res)
    symbols = []
    for track in doc["tracks"]:
        for kf in track["keyframes"]:
            if "image" in kf and kf["image"] not in symbols:
                symbols.append(kf["image"])
    images = {s: resolver.resolve(s) for s in symbols}
    unresolved = [s for s, v in images.items() if not v]
    tracks = []
    for i, track in enumerate(doc["tracks"]):
        keyframes = []
        for fi, kf in enumerate(track["keyframes"]):
            if kf:
                item = {"frame": fi}
                item.update(kf)
                keyframes.append(item)
        tracks.append(dict(index=i, name=track["name"],
                           isAnimation=bool(track["name"].lower().startswith("anim_")),
                           zOrder=i, keyframes=keyframes))
    parts, markers = [], []
    for track in res:
        vis = [i for i, f in enumerate(track["frames"]) if f.get("f", -1) >= 0 and "image" in f]
        if not vis:
            markers.append(dict(track=track["name"], frames=len(track["frames"]),
                                visibleFrames=[i for i, f in enumerate(track["frames"]) if f.get("f", -1) >= 0]))
            continue
        sym = track["frames"][vis[0]]["image"]
        parts.append(dict(track=track["name"], zOrder=[t["name"] for t in doc["tracks"]].index(track["name"]),
                          image=sym, imageFile=images.get(sym),
                          firstFrame=vis[0], lastFrame=vis[-1], visibleFrameCount=len(vis)))
    out = dict(
        schemaVersion=1,
        source=dict(pak="main.pak", pakSha256=manifest["pak_sha256"],
                    entry="compiled/reanim/" + os.path.basename(path),
                    entrySha256=sha256_bytes(data), entryBytes=len(data),
                    uncompressedBytes=len(C.decompress_compiled(data))),
        format=dict(magic="0xDEADFED4", zlib=True, cachePointerBits=32,
                    schemaHash=doc["schema_hash"], fps=doc["fps"],
                    timelineFrames=doc["timeline_frames"], trackCount=doc["track_count"]),
        playback=dict(
            interpolation="linear between consecutive frames; a missing field inherits the previous frame "
                          "(placeholder -10000); per-track initial x=y=kx=ky=0, sx=sy=a=1, f=0",
            animationSelection="tracks named anim_*: first..last resolved f>=0 define [start,end]",
            imageAnchor="image TOP-LEFT at (x,y); scale/rotation pivot is the top-left corner; "
                        "rotation = -kx degrees when kx==ky",
            drawOrder="tracks array order, index 0 drawn first"),
        hierarchy=dict(kind="flat", note="PopCap reanims have no parent/child links; the host adds attachments"),
        animations={k: dict(v, durationSeconds=round(v["frame_count"] / doc["fps"], 4))
                    for k, v in anims.items()},
        images=images, unresolvedImages=unresolved, parts=parts, markers=markers, tracks=tracks)
    if sample and anims:
        name, span = next(((k, anims[k]) for k in PREFERRED_SAMPLE if k in anims),
                          max(anims.items(), key=lambda kv: kv[1]["frame_count"]))
        sample_tracks = {}
        for track in res:
            frames = []
            for fi in range(span["start"], span["end"] + 1):
                f = track["frames"][fi]
                fr = {k: round(f[k], 4) if isinstance(f[k], float) else f[k]
                      for k in ("x", "y", "kx", "ky", "sx", "sy", "f", "a")}
                if "image" in f:
                    fr["image"] = f["image"]
                frames.append(fr)
            sample_tracks[track["name"]] = frames
        out["sampleAnimation"] = dict(name=name, **span, tracks=sample_tracks)
    write_json(os.path.join(out_dir, stem + ".json"), out)
    return out


def export_reanims(en_dir: str, manifest_path: str, out_dir: str,
                   only=None, samples=True, quiet=False):
    manifest = load_json(manifest_path)
    resolver = C.ImageResolver(manifest["entries"])
    src = os.path.join(en_dir, "compiled", "reanim")
    files = sorted(f for f in os.listdir(src) if f.endswith(".reanim.compiled"))
    if only:
        want = {x.lower() for x in only}
        files = [f for f in files if f[:-len(".reanim.compiled")].lower() in want]
    os.makedirs(out_dir, exist_ok=True)
    index = []
    for fn in files:
        stem = fn[:-len(".reanim.compiled")]
        doc = export_reanim_file(os.path.join(src, fn), stem, manifest, out_dir, resolver, samples)
        index.append(dict(stem=stem, fps=doc["format"]["fps"], timeline=doc["format"]["timelineFrames"],
                          tracks=doc["format"]["trackCount"],
                          animations={k: [v["start"], v["end"]] for k, v in doc["animations"].items()},
                          images=len(doc["images"]), unresolved=doc["unresolvedImages"]))
        if not quiet:
            print("%-30s fps=%s frames=%4d tracks=%2d anims=%2d images=%2d unresolved=%d" % (
                stem, doc["format"]["fps"], doc["format"]["timelineFrames"],
                doc["format"]["trackCount"], len(doc["animations"]),
                len(doc["images"]), len(doc["unresolvedImages"])))
    write_json(os.path.join(out_dir, "index.json"), dict(count=len(index), animations=index))
    return index


# ----------------------------------------------------------------- particle
def export_particles(en_dir: str, manifest_path: str, out_dir: str, only=None, quiet=False):
    manifest = load_json(manifest_path)
    resolver = C.ImageResolver(manifest["entries"])
    src = os.path.join(en_dir, "compiled", "particles")
    files = sorted(f for f in os.listdir(src) if f.endswith(".xml.compiled"))
    if only:
        want = {x.lower() for x in only}
        files = [f for f in files if f[:-len(".xml.compiled")].lower() in want]
    os.makedirs(out_dir, exist_ok=True)
    index = []
    for fn in files:
        stem = fn[:-len(".xml.compiled")]
        data = open(os.path.join(src, fn), "rb").read()
        doc = C.decode_particle(data)
        images = {}
        for em in doc["emitters"]:
            sym = em.get("image")
            if sym and sym not in images:
                images[sym] = resolver.resolve(sym)
        for em in doc["emitters"]:
            sym = em.get("image")
            em["imageFile"] = images.get(sym) if sym else None
        out = dict(
            schemaVersion=1,
            source=dict(pak="main.pak", pakSha256=manifest["pak_sha256"],
                        entry="compiled/particles/" + fn, entrySha256=sha256_bytes(data),
                        entryBytes=len(data), uncompressedBytes=len(C.decompress_compiled(data))),
            format=dict(magic="0xDEADFED4", zlib=True, cachePointerBits=32,
                        schemaHash=doc["schema_hash"], emitterDefSize=doc["emitter_def_size"],
                        emitterCount=doc["emitter_count"]),
            notes=dict(tracks="float tracks {t,lo,hi,curve,dist}; empty nodes -> engine default",
                       imageGrid="ImageCol x ImageRow grid, ImageFrames cels, Animated flag",
                       fields="Field/SystemField {fieldType, x track, y track}"),
            emitters=doc["emitters"], images=images,
            unresolvedImages=[k for k, v in images.items() if not v])
        write_json(os.path.join(out_dir, stem + ".json"), out)
        index.append(dict(stem=stem, emitters=doc["emitter_count"], images=len(images),
                          names=[e.get("name") for e in doc["emitters"]],
                          unresolved=[k for k, v in images.items() if not v]))
        if not quiet:
            print("%-30s emitters=%2d images=%2d unresolved=%d" % (
                stem, doc["emitter_count"], len(images), len(out["unresolvedImages"])))
    write_json(os.path.join(out_dir, "index.json"), dict(count=len(index), particles=index))
    return index


def export_trail(en_dir: str, out_path: str):
    src = os.path.join(en_dir, "compiled", "particles", "IceTrail.trail.compiled")
    if not os.path.exists(src):
        raise SystemExit("IceTrail.trail.compiled not found in " + src)
    doc = C.decode_trail(open(src, "rb").read())
    write_json(out_path, doc)
    return doc


# ----------------------------------------------------------------- fonts
CHAR_RE = re.compile(r"""'(?:\\(.)|([^'\\]))'|"(?:\\(.)|([^"\\]))\"""", re.S)


def _font_block(text: str, name: str) -> str:
    m = re.search(r"Define\s+" + name + r"\b\s*\(", text)
    if not m:
        raise ValueError("missing block " + name)
    i = m.end() - 1
    depth, quote = 0, None
    while i < len(text):
        c = text[i]
        if quote:
            if c == "\\":
                i += 1
            elif c == quote:
                quote = None
        elif c in "'\"":
            quote = c
        elif c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0:
                return text[m.end():i]
        i += 1
    raise ValueError("unterminated block " + name)


def _font_chars(text: str):
    out = []
    for m in CHAR_RE.finditer(_font_block(text, "CharList")):
        ch = m.group(1) or m.group(2) or m.group(3) or m.group(4)
        if ch is not None:
            out.append(ch)
    return out


def _font_nums(text: str, name: str):
    return [int(x) for x in re.findall(r"-?\d+", _font_block(text, name))]


def _font_pairs(text: str, name: str, n: int):
    v = _font_nums(text, name)
    return [tuple(v[i:i + n]) for i in range(0, len(v), n)]


def _alpha_page(src: str, dst: str) -> bool:
    from PIL import Image
    import numpy as np
    im = Image.open(src).convert("RGBA")
    a = np.array(im)
    if int(a[..., 3].min()) == 255:
        lum = a[..., :3].max(axis=2)
        out = np.zeros_like(a)
        out[..., 0] = out[..., 1] = out[..., 2] = 255
        out[..., 3] = lum
        Image.fromarray(out).save(dst)
        return True
    im.save(dst)
    return False


def convert_fonts(en_dir: str, out_dir: str, quiet=False):
    from PIL import Image
    src = os.path.join(en_dir, "data")
    os.makedirs(out_dir, exist_ok=True)
    metas = []
    for fn in sorted(os.listdir(src)):
        if not fn.endswith(".txt"):
            continue
        text = open(os.path.join(src, fn), "rb").read().decode("latin-1")
        chars = _font_chars(text)
        widths = _font_nums(text, "WidthList")
        rects = _font_pairs(text, "RectList", 4)
        offsets = _font_pairs(text, "OffsetList", 2)
        ascent = int(re.search(r"LayerSetAscent\s+\w+\s+(-?\d+)", text).group(1))
        pad = int(re.search(r"LayerSetAscentPadding\s+\w+\s+(-?\d+)", text).group(1))
        point = int(re.search(r"LayerSetPointSize\s+\w+\s+(-?\d+)", text).group(1))
        image = re.search(r"LayerSetImage\s+\w+\s+'([^']+)'", text).group(1)
        stem = os.path.splitext(fn)[0]
        if not (len(chars) == len(widths) == len(rects) == len(offsets)):
            raise ValueError("%s: count mismatch" % fn)
        extra = {}
        for m in re.finditer(r"LayerSetCharWidths\s+\w+\s+\('(.)'\)\s+\((-?\d+)\)", text):
            extra[m.group(1)] = int(m.group(2))
        kern = []
        if "Define KerningPairs" in text:
            kp = re.findall(r"\"([^\"]{2})\"", _font_block(text, "KerningPairs"))
            kv = _font_nums(text, "KerningValues")
            kern = list(zip(kp, kv))
        page = None
        for cand in (image, "_" + image):
            for ext in (".png", ".jpg", ".gif"):
                p = os.path.join(src, cand + ext)
                if os.path.exists(p):
                    page = cand + ext
                    break
            if page:
                break
        if not page:
            raise ValueError("%s: page not found for %r" % (stem, image))
        out_page = stem + "_page.png"
        additive = _alpha_page(os.path.join(src, page), os.path.join(out_dir, out_page))
        pw, ph = Image.open(os.path.join(out_dir, out_page)).size
        maxh = max(r[3] for r in rects)
        line_height = maxh + pad
        lines = [
            'info face="%s" size=%d bold=0 italic=0 charset="latin1" unicode=1 stretchH=100 smooth=0 aa=1 padding=0,0,0,0 spacing=0,0' % (stem, point),
            "common lineHeight=%d base=%d scaleW=%d scaleH=%d pages=1 packed=0 alphaChnl=0 redChnl=0 greenChnl=0 blueChnl=0" % (line_height, ascent, pw, ph),
            'page id=0 file="%s"' % out_page,
            "chars count=%d" % (len(chars) + len([c for c in extra if c not in chars])),
        ]
        for ch, w, rect, off in zip(chars, widths, rects, offsets):
            lines.append("char id=%d x=%d y=%d width=%d height=%d xoffset=%d yoffset=%d xadvance=%d page=0 chnl=15" % (
                ord(ch), rect[0], rect[1], rect[2], rect[3], off[0], off[1] - ascent, w))
        for ch, w in extra.items():
            if ch not in chars:
                lines.append("char id=%d x=0 y=0 width=0 height=0 xoffset=0 yoffset=0 xadvance=%d page=0 chnl=15" % (ord(ch), w))
        for k, v in kern:
            lines.append("kerning first=%d second=%d amount=%d" % (ord(k[0]), ord(k[1]), v))
        open(os.path.join(out_dir, stem + ".fnt"), "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
        meta = dict(descriptor=fn, fnt=stem + ".fnt", sourcePage=page, page=out_page,
                    pageSize=[pw, ph], ascent=ascent, ascentPadding=pad, pointSize=point,
                    lineHeight=line_height, chars=len(chars), extraChars=extra,
                    kerningPairs=len(kern), convertedOpaquePageToAlpha=additive)
        write_json(os.path.join(out_dir, stem + ".json"), meta)
        metas.append(meta)
        if not quiet:
            print("%-38s chars=%3d ascent=%2d lineHeight=%2d alphaConv=%s page=%s" % (
                fn, len(chars), ascent, line_height, additive, out_page))
    write_json(os.path.join(out_dir, "index.json"), dict(count=len(metas), fonts=metas))
    return metas


# ----------------------------------------------------------------- strings
KEY_RE = re.compile(r"^\[([^\]]+)\]$")


def lawnstrings(path: str, encoding: str):
    text = open(path, "rb").read().decode(encoding)
    entries = {}
    for block in re.split(r"\r?\n\r?\n", text):
        lines = [line for line in block.splitlines() if line.strip()]
        if lines:
            m = KEY_RE.match(lines[0].strip())
            if m:
                entries[m.group(1)] = "\n".join(lines[1:]).strip()
    return entries, text


def convert_strings(cn_dir: str, out_path: str, en_dir: str):
    cn_entries, cn_text = lawnstrings(os.path.join(cn_dir, "properties", "LawnStrings.txt"), "gbk")
    with open(out_path, "w", encoding="utf-8", newline="") as f:
        f.write(cn_text)
    en_entries = {}
    en_file = os.path.join(en_dir, "properties", "LawnStrings.txt")
    if os.path.exists(en_file):
        en_entries, _ = lawnstrings(en_file, "utf-8")
    result = dict(enKeys=len(en_entries), cnKeys=len(cn_entries),
                  cnMissingKeys=sorted(set(en_entries) - set(cn_entries)),
                  cnExtraKeys=sorted(set(cn_entries) - set(en_entries)))
    return result


# ----------------------------------------------------------------- inventory
def inventory(en_dir: str, manifest_path: str, out_path: str, reanim_index=None,
              particle_index=None):
    manifest = load_json(manifest_path)
    entries = manifest["entries"]
    by_dir = collections.Counter()
    bytes_by_dir = collections.Counter()
    ext = collections.Counter()
    for e in entries:
        d = e["rel"].split("/")[0]
        by_dir[d] += 1
        bytes_by_dir[d] += e["size"]
        ext[os.path.splitext(e["rel"])[1].lower()] += 1
    sounds = [e for e in entries if e["rel"].startswith("sounds/")]
    voice_pat = re.compile(r"(crazydave|groan|scream|sukhbir|evillaugh|bungee_scream|finalfanfare)", re.I)
    music = [e["rel"] for e in sounds if e["rel"].endswith(".mo3")]
    voices = [e["rel"] for e in sounds if voice_pat.search(e["rel"])]
    reanims = reanim_index or []
    particles = particle_index or []
    inv = dict(
        content=dict(plantSeedTypes=49, zombieTypes=33,
                     hiddenPlantVariants=["EXPLODE_O_NUT", "GIANT_WALLNUT", "SPROUT", "LEFTPEATER"]),
        pak=dict(path=os.path.basename(manifest["pak"]), bytes=manifest["pak_bytes"],
                 sha256=manifest["pak_sha256"], entries=len(entries),
                 indexBytes=manifest["index_bytes"], bytesTotal=manifest["bytes_total"]),
        byDir={k: dict(files=by_dir[k], bytes=bytes_by_dir[k]) for k in sorted(by_dir)},
        extensions=dict(ext),
        reanim=dict(files=len(reanims), tracks=sum(a["tracks"] for a in reanims),
                    timelineFrames=sum(a["timeline"] for a in reanims),
                    namedAnimations=sum(len(a["animations"]) for a in reanims),
                    unresolvedImages=sum(len(a["unresolved"]) for a in reanims)),
        particles=dict(files=len(particles), emitters=sum(p["emitters"] for p in particles)),
        sounds=dict(files=len(sounds), bytes=sum(e["size"] for e in sounds),
                    music=music, voiceFiles=len(voices)),
        fonts=dict(enImageFonts=len([e for e in entries
                                     if e["rel"].startswith("data/") and e["rel"].endswith(".txt")])),
    )
    write_json(out_path, inv)
    return inv
