"""Offline reanim renderer used for verification previews (Pillow + numpy).

Implements the engine transform convention:
  - the transform maps the image's TOP-LEFT corner, not its centre:
        p' = R(kx,ky) * S(sx,sy) * (u,v) + (x,y),  u in [0,w], v in [0,h]
    (DrawTrack pre-translates by +cel/2 and BltMatrix rasterises vertices at
    +-w/2, so the two half-size terms cancel and the top-left is anchored)
  - matrix built from kx/ky/sx/sy (Reanimation::MatrixFromTransform)
  - attached reanim overlay = T_parent(current) * inverse(T_parent(basePose))
    (Reanimation::GetAttachmentOverlayMatrix / Attachment::SetMatrix)
"""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image

import compiled as C


def _mat(f):
    kx = math.radians(-f.get("kx", 0.0))
    ky = math.radians(-f.get("ky", 0.0))
    sx, sy = f.get("sx", 1.0), f.get("sy", 1.0)
    return np.array([[math.cos(kx) * sx, math.sin(ky) * sy, f.get("x", 0.0)],
                     [-math.sin(kx) * sx, math.cos(ky) * sy, f.get("y", 0.0)],
                     [0.0, 0.0, 1.0]])


def _compose(a, b):
    return a @ b


class Scene:
    def __init__(self, en_dir: str, doc: dict, images: dict):
        self.en_dir = en_dir
        self.doc = doc
        self.tracks = {t["name"]: t["frames"] for t in C.resolve_tracks(doc)}
        self.images = images
        self.anims = C.animations(C.resolve_tracks(doc))
        self._img_cache = {}

    def _image(self, rel):
        if rel not in self._img_cache:
            self._img_cache[rel] = Image.open(os.path.join(self.en_dir, rel)).convert("RGBA")
        return self._img_cache[rel]

    def _parts(self, frame, overlay=None, track_filter=None):
        out = []
        for name, frames in self.tracks.items():
            if track_filter and not track_filter(name):
                continue
            f = frames[frame]
            if f.get("f", -1) < 0 or "image" not in f:
                continue
            rel = self.images.get(f["image"])
            if not rel:
                continue
            m = _mat(f)
            if overlay is not None:
                m = overlay @ m
            out.append((self._image(rel), m, min(1.0, max(0.0, f.get("a", 1.0)))))
        return out

    def bounds(self, frames_parts):
        xs, ys = [], []
        for parts in frames_parts:
            for im, m, alpha in parts:
                if alpha <= 0.002:
                    continue
                w, h = im.size
                for px, py in ((0, 0), (w, 0), (0, h), (w, h)):
                    x, y = m[0, 0] * px + m[0, 1] * py + m[0, 2], m[1, 0] * px + m[1, 1] * py + m[1, 2]
                    xs.append(x); ys.append(y)
        if not xs:
            return 0.0, 0.0, 1.0, 1.0
        return min(xs), min(ys), max(xs), max(ys)

    def draw(self, canvas, parts, scale, cx, cy):
        W, H = canvas.size
        for im, m, alpha in parts:
            lin = m[:2, :2]
            tr = m[:2, 2]
            inv = np.linalg.inv(lin)
            tx = (tr[0] - cx) * scale + W / 2.0
            ty = (tr[1] - cy) * scale + H / 2.0
            a, b = inv[0, 0] / scale, inv[0, 1] / scale
            d, e = inv[1, 0] / scale, inv[1, 1] / scale
            # top-left anchor: source coordinates are (0..w, 0..h)
            c = -(a * tx + b * ty)
            ff = -(d * tx + e * ty)
            layer = im.transform((W, H), Image.AFFINE, (a, b, c, d, e, ff), resample=Image.BICUBIC)
            if alpha < 0.999:
                arr = np.array(layer)
                arr[..., 3] = (arr[..., 3].astype(np.float32) * alpha).astype(np.uint8)
                layer = Image.fromarray(arr)
            canvas.alpha_composite(layer)
        return canvas


def load_scene(en_dir: str, manifest: dict, compiled_name: str):
    resolver = C.ImageResolver(manifest["entries"])
    data = open(os.path.join(en_dir, "compiled", "reanim", compiled_name), "rb").read()
    doc = C.decode_reanim(data)
    images = {}
    for t in C.resolve_tracks(doc):
        for f in t["frames"]:
            if "image" in f and f["image"] not in images:
                images[f["image"]] = resolver.resolve(f["image"])
    unresolved = [k for k, v in images.items() if not v]
    if unresolved:
        raise SystemExit("unresolved images: %s" % unresolved)
    return Scene(en_dir, doc, images)


def composite_frames(scene: Scene, body_anim: str, head_anim: str, attach_track: str,
                     count: int, size=(640, 640), background=(40, 40, 48, 255)):
    """Return (sheet, picks, bbox). body and head play their ranges in parallel;
    the head layer is attached to body's attach_track (delta from its base pose)."""
    anims = scene.anims
    for name in (body_anim, head_anim):
        if name not in anims:
            raise SystemExit("animation %r not found" % name)
    body = anims[body_anim]
    head = anims[head_anim]
    n = min(body["frame_count"], head["frame_count"])
    t_actual = list(range(n))
    if count >= 2 and n > 1:
        t_actual = sorted({round(i * (n - 1) / (count - 1)) for i in range(count)})
    base = _mat(scene.tracks[attach_track][body["start"]])
    base_inv = np.linalg.inv(base)
    layers = []
    for t in t_actual:
        body_fr = body["start"] + t
        head_fr = head["start"] + t
        cur = _mat(scene.tracks[attach_track][body_fr])
        overlay = cur @ base_inv
        parts = scene._parts(body_fr) + scene._parts(head_fr, overlay=overlay)
        layers.append(parts)
    x0, y0, x1, y1 = scene.bounds(layers)
    w = max(x1 - x0, 1.0)
    h = max(y1 - y0, 1.0)
    scale = min(size[0] / w, size[1] / h) * 0.92
    cx, cy = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    sheet = Image.new("RGBA", (size[0] * len(layers), size[1]), background)
    for i, parts in enumerate(layers):
        canvas = Image.new("RGBA", size, (0, 0, 0, 0))
        scene.draw(canvas, parts, scale, cx, cy)
        sheet.alpha_composite(canvas, (i * size[0], 0))
    return sheet, [body["start"] + t for t in t_actual], (x0, y0, x1, y1)


def single_frames(scene: Scene, anim: str, count: int, size=(640, 640),
                  background=(40, 40, 48, 255), hidden_prefixes=None):
    span = scene.anims[anim]
    n = span["frame_count"]
    picks = list(range(n)) if count <= 1 else sorted({round(i * (n - 1) / (count - 1)) for i in range(count)})
    layers = []
    for p in picks:
        fr = span["start"] + p
        parts = scene._parts(fr, track_filter=(None if not hidden_prefixes else
                                              (lambda name: not any(name.startswith(x) for x in hidden_prefixes))))
        layers.append(parts)
    x0, y0, x1, y1 = scene.bounds(layers)
    scale = min(size[0] / max(x1 - x0, 1.0), size[1] / max(y1 - y0, 1.0)) * 0.92
    cx, cy = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    sheet = Image.new("RGBA", (size[0] * len(layers), size[1]), background)
    for i, parts in enumerate(layers):
        canvas = Image.new("RGBA", size, (0, 0, 0, 0))
        scene.draw(canvas, parts, scale, cx, cy)
        sheet.alpha_composite(canvas, (i * size[0], 0))
    return sheet, [span["start"] + p for p in picks], (x0, y0, x1, y1)
