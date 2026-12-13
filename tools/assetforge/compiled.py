"""Decoders for PopCap compiled definitions used by PvZ 1.0.0.1051.

Original implementation written for PVZGodotZP; format facts were established by
reading the public PvZ-Portable/DefMap documentation and validated against
PopStudio's independent PC particle encoder. No third-party code is copied.

Container: u32 0xDEADFED4, u32 uncompressed size, zlib payload. The payload is a
32-bit "cache image": u32 schema hash, raw definition struct, then a fixup stream
(strings/images/tracks/arrays) in DefMap field order.
"""
import struct, zlib

PLACEHOLDER = -10000.0
REANIM_COOKIE = 0xDEADFED4
CURVES = ["CURVE_CONSTANT", "CURVE_LINEAR", "CURVE_EASE_IN", "CURVE_EASE_OUT", "CURVE_EASE_IN_OUT",
          "CURVE_EASE_IN_OUT_WEAK", "CURVE_FAST_IN_OUT", "CURVE_FAST_IN_OUT_WEAK",
          "CURVE_WEAK_FAST_IN_OUT", "CURVE_BOUNCE", "CURVE_BOUNCE_FAST_MIDDLE",
          "CURVE_BOUNCE_SLOW_MIDDLE", "CURVE_SIN_WAVE", "CURVE_EASE_SIN_WAVE"]
EMITTER_TYPES = ["EMITTER_CIRCLE", "EMITTER_BOX", "EMITTER_BOX_PATH", "EMITTER_CIRCLE_PATH",
                 "EMITTER_CIRCLE_EVEN_SPACING"]
CURVE_NAME = lambda v: CURVES[v] if 0 <= v < len(CURVES) else str(v)
EMITTER_NAME = lambda v: EMITTER_TYPES[v] if 0 <= v < len(EMITTER_TYPES) else str(v)


class Reader:
    def __init__(self, data):
        self.d = data
        self.p = 0

    def take(self, n):
        if n < 0 or self.p + n > len(self.d):
            raise ValueError("truncated at %d (+%d of %d)" % (self.p, n, len(self.d)))
        v = self.d[self.p:self.p + n]
        self.p += n
        return v

    def u32(self):
        return struct.unpack("<I", self.take(4))[0]

    def i32(self):
        return struct.unpack("<i", self.take(4))[0]

    def f32(self):
        return struct.unpack("<f", self.take(4))[0]

    def string(self):
        n = self.i32()
        if n < 0 or n > len(self.d) - self.p:
            raise ValueError("bad string length %d at %d" % (n, self.p))
        raw = self.take(n)
        for enc in ("utf-8", "gbk"):
            try:
                return raw.decode(enc)
            except UnicodeDecodeError:
                pass
        return raw.decode("latin-1")

    def remaining(self):
        return len(self.d) - self.p


def decompress_compiled(data, expected_cookie=REANIM_COOKIE):
    if len(data) < 8:
        raise ValueError("too small")
    cookie, size = struct.unpack_from("<II", data, 0)
    if cookie != expected_cookie:
        raise ValueError("cookie 0x%08X != 0x%08X" % (cookie, expected_cookie))
    raw = zlib.decompress(data[8:])
    if len(raw) != size:
        raise ValueError("decompressed %d != header %d" % (len(raw), size))
    return raw


def decode_reanim(data):
    raw = decompress_compiled(data)
    r = Reader(raw)
    schema = r.u32()
    tracks_ptr = r.u32()
    count = r.u32()
    fps = r.f32()
    atlas = r.u32()
    if not (0 < count < 4096):
        raise ValueError("implausible track count %d" % count)
    if not (0.0 < fps < 240.0):
        raise ValueError("implausible fps %r" % fps)
    track_def_size = r.i32()
    if track_def_size != 12:
        raise ValueError("track element size %d != 12" % track_def_size)
    recs = [(r.u32(), r.u32(), r.u32()) for _ in range(count)]
    tracks = []
    for rec_i, (name_ptr, trans_ptr, nframes) in enumerate(recs):
        name = r.string()
        tdef = r.i32()
        if tdef != 44:
            raise ValueError("transform element size %d != 44 (track %r)" % (tdef, name))
        frames = []
        for _ in range(nframes):
            vals = struct.unpack("<8f", r.take(32))
            r.take(12)  # 3 x 32-bit pointer slots (image/font/text, fixed up later)
            frames.append(vals)
        strings = [(r.string(), r.string(), r.string()) for _ in range(nframes)]
        tracks.append(dict(name=name, frames=frames, strings=strings))
    if r.remaining() != 0:
        raise ValueError("trailing bytes: %d" % r.remaining())
    timelines = {len(t["frames"]) for t in tracks}
    if len(timelines) != 1:
        raise ValueError("inconsistent track lengths: %s" % sorted(timelines))
    length = timelines.pop()
    doc = dict(kind="reanim", schema_hash=schema, fps=fps, timeline_frames=length,
               track_count=count, tracks=[])
    for t in tracks:
        frames = []
        for (vals, (img, font, text)) in zip(t["frames"], t["strings"]):
            fr = dict(zip(("x", "y", "kx", "ky", "sx", "sy", "f", "a"), vals))
            fr = {k: v for k, v in fr.items() if v != PLACEHOLDER}
            if img:
                fr["image"] = img
            if font:
                fr["font"] = font
            if text:
                fr["text"] = text
            frames.append(fr)
        doc["tracks"].append(dict(name=t["name"], keyframes=frames))
    return doc


def resolve_tracks(doc):
    """Forward-fill placeholders per track, mirroring ReanimationLoadDefinition()."""
    out = []
    for t in doc["tracks"]:
        st = dict(x=0.0, y=0.0, kx=0.0, ky=0.0, sx=1.0, sy=1.0, f=0.0, a=1.0)
        image = None
        font = None
        text = ""
        frames = []
        for kf in t["keyframes"]:
            for k in ("x", "y", "kx", "ky", "sx", "sy", "f", "a"):
                if k in kf:
                    st[k] = kf[k]
            if "image" in kf:
                image = kf["image"]
            if "font" in kf:
                font = kf["font"]
            if "text" in kf:
                text = kf["text"]
            fr = dict(st)
            if image:
                fr["image"] = image
            if font:
                fr["font"] = font
            if text:
                fr["text"] = text
            frames.append(fr)
        out.append(dict(name=t["name"], frames=frames))
    return out


def animations(resolved):
    """Animation name -> inclusive frame span, from resolved f>=0 of anim_* tracks."""
    anims = {}
    for t in resolved:
        if t["name"].lower().startswith("anim_"):
            vis = [i for i, f in enumerate(t["frames"]) if f["f"] >= 0]
            if vis:
                anims[t["name"]] = dict(start=vis[0], end=vis[-1], frame_count=vis[-1] - vis[0] + 1)
    return dict(sorted(anims.items(), key=lambda kv: kv[1]["start"]))


def image_candidates(symbol):
    """Same search order as Definition.cpp gDefLoadResPaths."""
    out = []
    if symbol.startswith("IMAGE_REANIM_"):
        rest = symbol[len("IMAGE_REANIM_"):]
        out.append("reanim/" + rest)
        out.append("images/" + rest)
    elif symbol.startswith("IMAGE_"):
        rest = symbol[len("IMAGE_"):]
        out.append(rest)
        out.append("particles/" + rest)
        out.append("reanim/" + rest)
        out.append("images/" + rest)
    return out


class ImageResolver:
    def __init__(self, manifest_entries):
        self.by_path = {}
        self.by_stem = {}
        for e in manifest_entries:
            rel = e["rel"]
            low = rel.lower()
            self.by_path[low] = rel
            stem = low.rsplit("/", 1)[-1]
            stem = stem.rsplit(".", 1)[0]
            self.by_stem.setdefault(stem, []).append(rel)

    def resolve(self, symbol):
        for base in image_candidates(symbol):
            low = base.lower()
            for ext in (".png", ".jpg", ".gif", ".tga"):
                if low + ext in self.by_path:
                    return self.by_path[low + ext]
        # last resort: unique stem match anywhere
        low = symbol.lower()
        for prefix in ("image_reanim_", "image_"):
            if low.startswith(prefix):
                stems = self.by_stem.get(low[len(prefix):], [])
                if len(stems) == 1:
                    return stems[0]
        return None


# ---------------------------------------------------------------- particles
TRAIL_FIXUP_TRACKS = ["widthOverLength", "widthOverTime", "alphaOverLength", "alphaOverTime",
                      "trailDuration"]


def decode_trail(data):
    """TrailDefinition cache: ptr, int MaxPoints, float MinPointDistance, int TrailFlags, 5 tracks."""
    raw = decompress_compiled(data)
    r = Reader(raw)
    schema = r.u32()
    image_ptr = r.u32()
    max_points = r.i32()
    min_dist = r.f32()
    trail_flags = r.i32()
    if not (0 < max_points < 10000):
        raise ValueError("implausible MaxPoints %d" % max_points)
    r.take(40)  # 5 x FloatParameterTrack (ptr,count) in the raw struct, fixed up below in DefMap order
    doc = dict(kind="trail", schema_hash=schema, maxPoints=max_points,
               minPointDistance=min_dist, trailFlags=trail_flags)
    doc["image"] = r.string()
    for name in TRAIL_FIXUP_TRACKS:
        doc[name] = _read_track(r)
    if r.remaining() != 0:
        raise ValueError("trailing bytes: %d" % r.remaining())
    return doc


# ---------------------------------------------------------------- particles
EMITTER_FIXUP_FIELDS = [
    ("image", "IMAGE"), ("name", "STRING"),
    ("systemDuration", "TRACK"), ("onDuration", "STRING"), ("crossFadeDuration", "TRACK"),
    ("spawnRate", "TRACK"), ("spawnMinActive", "TRACK"), ("spawnMaxActive", "TRACK"),
    ("spawnMaxLaunched", "TRACK"), ("emitterRadius", "TRACK"), ("emitterOffsetX", "TRACK"),
    ("emitterOffsetY", "TRACK"), ("emitterBoxX", "TRACK"), ("emitterBoxY", "TRACK"),
    ("emitterPath", "TRACK"), ("emitterSkewX", "TRACK"), ("emitterSkewY", "TRACK"),
    ("particleDuration", "TRACK"), ("systemRed", "TRACK"), ("systemGreen", "TRACK"),
    ("systemBlue", "TRACK"), ("systemAlpha", "TRACK"), ("systemBrightness", "TRACK"),
    ("launchSpeed", "TRACK"), ("launchAngle", "TRACK"),
    ("particleFields", "ARRAY"), ("systemFields", "ARRAY"),
    ("particleRed", "TRACK"), ("particleGreen", "TRACK"), ("particleBlue", "TRACK"),
    ("particleAlpha", "TRACK"), ("particleBrightness", "TRACK"), ("particleSpinAngle", "TRACK"),
    ("particleSpinSpeed", "TRACK"), ("particleScale", "TRACK"), ("particleStretch", "TRACK"),
    ("collisionReflect", "TRACK"), ("collisionSpin", "TRACK"), ("clipTop", "TRACK"),
    ("clipBottom", "TRACK"), ("clipLeft", "TRACK"), ("clipRight", "TRACK"),
    ("animationRate", "TRACK"),
]


def _read_track(r):
    n = r.i32()
    if n < 0 or n > 100000:
        raise ValueError("bad track node count %d" % n)
    nodes = []
    for _ in range(n):
        t, lo, hi, curve, dist = struct.unpack("<fffiI", r.take(20))
        nodes.append(dict(t=t, lo=lo, hi=hi, curve=CURVE_NAME(curve), curve_id=curve,
                          dist=dist))
    return dict(nodes=nodes)


PARTICLE_TRACK_DEFAULTS = {
    "systemDuration": 0.0, "spawnRate": 0.0, "spawnMinActive": -1.0, "spawnMaxActive": -1.0,
    "spawnMaxLaunched": -1.0, "emitterRadius": 0.0, "emitterOffsetX": 0.0, "emitterOffsetY": 0.0,
    "emitterBoxX": 0.0, "emitterBoxY": 0.0, "emitterSkewX": 0.0, "emitterSkewY": 0.0,
    "particleDuration": 100.0, "launchSpeed": 0.0, "systemRed": 1.0, "systemGreen": 1.0,
    "systemBlue": 1.0, "systemAlpha": 1.0, "systemBrightness": 1.0, "launchAngle": 0.0,
    "crossFadeDuration": 0.0, "particleRed": 1.0, "particleGreen": 1.0, "particleBlue": 1.0,
    "particleAlpha": 1.0, "particleBrightness": 1.0, "particleSpinAngle": 0.0,
    "particleSpinSpeed": 0.0, "particleScale": 1.0, "particleStretch": 1.0,
    "collisionReflect": 0.0, "collisionSpin": 0.0, "clipTop": 0.0, "clipBottom": 0.0,
    "clipLeft": 0.0, "clipRight": 0.0, "animationRate": 0.0,
}


def decode_particle(data):
    raw = decompress_compiled(data)
    r = Reader(raw)
    schema = r.u32()
    emitters_ptr = r.u32()
    count = r.u32()
    if not (0 < count < 512):
        raise ValueError("implausible emitter count %d" % count)
    emitter_def_size = r.i32()
    if not (0x40 < emitter_def_size < 0x1000):
        raise ValueError("implausible emitter def size %d" % emitter_def_size)
    blob = [r.take(emitter_def_size) for _ in range(count)]
    emitters = []
    for i, b in enumerate(blob):
        # numeric header of PvzpEmitterDefinition (32-bit layout)
        image_col, image_row, image_frames, animated, pflags, etype = struct.unpack_from("<6i", b, 4)
        if emitter_def_size < 0x100:
            raise ValueError("emitter def size %d too small" % emitter_def_size)
        arrays_off = emitter_def_size - 144  # offset of mParticleFields (ptr,count) then mSystemFields
        em = dict(index=i, imageCol=image_col, imageRow=image_row, imageFrames=image_frames,
                  animated=animated, particleFlags=pflags,
                  emitterType=EMITTER_NAME(etype), emitterTypeId=etype)
        arrays = {}
        for name, typ in EMITTER_FIXUP_FIELDS:
            if typ == "IMAGE":
                em["image"] = r.string()
            elif typ == "STRING":
                em[name] = r.string()
            elif typ == "TRACK":
                em[name] = _read_track(r)
            else:
                esz = r.i32()
                if esz <= 0 or esz > 64:
                    raise ValueError("particle field elem size %d" % esz)
                off = arrays_off + (4 if name == "particleFields" else 12)
                n = struct.unpack_from("<i", b, off)[0]
                if n < 0 or n > 64:
                    raise ValueError("bad %s count %d" % (name, n))
                raw_elems = [r.take(esz) for _ in range(n)]  # cache bulk-reads the raw array first
                elems = []
                for fb in raw_elems:
                    fx = _read_track(r)
                    fy = _read_track(r)
                    elems.append(dict(fieldType=struct.unpack_from("<i", fb, 0)[0], x=fx, y=fy))
                em[name] = elems
        for name, default in PARTICLE_TRACK_DEFAULTS.items():
            if name in em and not em[name]["nodes"]:
                em[name]["default"] = default
        emitters.append(em)
    if r.remaining() != 0:
        raise ValueError("trailing bytes: %d" % r.remaining())
    return dict(kind="particle", schema_hash=schema, emitter_def_size=emitter_def_size,
                emitter_count=count, emitters=emitters)