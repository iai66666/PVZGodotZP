#!/usr/bin/env python3
"""AssetForge CLI - reproducible PvZ 1.0 asset extraction and conversion.

Examples:
  python assetforge.py extract --en-dir "D:/games/PvZ" --out .cache/out
  python assetforge.py reanim --en-dir "D:/games/PvZ" --manifest .cache/out/en_manifest.json --out .cache/out/reanim
  python assetforge.py bundle --en-dir "D:/games/PvZ" --manifest .cache/out/en_manifest.json --out assets_local/generated/reanim_test
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import pipeline
import render
import compiled as C


def _manifest_from_args(args):
    path = args.manifest or os.path.join(args.out or ".", "en_manifest.json")
    if not os.path.exists(path):
        raise SystemExit("manifest not found: %s (run extract first)" % path)
    return pipeline.load_json(path)


def cmd_extract(args):
    pak = args.pak or os.path.join(args.en_dir, "main.pak")
    if not os.path.exists(pak):
        raise SystemExit("main.pak not found: " + pak)
    manifest = args.manifest or os.path.join(args.out, "en_manifest.json")
    meta = pipeline.build_manifest(pak, os.path.join(args.out, "en"), manifest)
    print("extracted %d entries (%d bytes), verified_bad=%d" %
          (meta["entry_count"], meta["bytes_total"], meta["verified_bad"]))
    print("manifest:", manifest)
    return meta


def cmd_compare(args):
    cn_manifest_override = getattr(args, "cn_manifest", None)
    if cn_manifest_override:
        cn_manifest = cn_manifest_override
    else:
        cn_manifest = os.path.join(args.out, "cn_manifest.json")
        pipeline.index_tree(args.cn_dir, cn_manifest)
    result = pipeline.compare_trees(os.path.join(args.out, "en_manifest.json"), cn_manifest,
                                    os.path.join(args.out, "compare.json"))
    print(json.dumps(result["summary"], ensure_ascii=False, indent=1))
    return result


def cmd_reanim(args):
    return pipeline.export_reanims(args.en_dir, args.manifest, args.out, only=args.only,
                                   samples=not args.no_samples)


def cmd_particle(args):
    return pipeline.export_particles(args.en_dir, args.manifest, args.out, only=args.only)


def cmd_trail(args):
    return pipeline.export_trail(args.en_dir, args.out)


def cmd_fonts(args):
    return pipeline.convert_fonts(args.en_dir, args.out)


def cmd_strings(args):
    result = pipeline.convert_strings(args.cn_dir, args.out, args.en_dir or "")
    print(json.dumps(result, ensure_ascii=False, indent=1))
    return result


def cmd_inventory(args):
    reanim_index = particle_index = None
    for sub, key, target in (("reanim_all", "animations", "reanim"), ("particles", "particles", "particle")):
        try:
            reanim_index = pipeline.load_json(os.path.join(args.out, sub, "index.json"))[key]
            if target == "particle":
                particle_index = reanim_index
                reanim_index = None
        except (OSError, KeyError):
            pass
    return pipeline.inventory(args.en_dir, args.manifest, os.path.join(args.out, "inventory.json"),
                              reanim_index, particle_index)


CHARACTERS = [
    dict(name="PeaShooter", compiled="PeaShooterSingle.reanim.compiled", json="PeaShooterSingle.json",
         layers=[
             dict(node="body", animation="anim_idle", frameRange=[4, 28]),
             dict(node="head", animation="anim_head_idle", frameRange=[29, 53],
                  parent="body", attachTrack="anim_stem"),
         ],
         note="Basic Peashooter uses PeaShooterSingle.reanim; PeaShooter.reanim is the Repeater in 1.0.0.1051."),
    dict(name="SunFlower", compiled="SunFlower.reanim.compiled", json="SunFlower.json",
         layers=[dict(node="body", animation="anim_idle", frameRange=[4, 28])]),
    dict(name="WallNut", compiled="Wallnut.reanim.compiled", json="Wallnut.json",
         layers=[dict(node="body", animation="anim_idle", frameRange=[0, 16])]),
    dict(name="Zombie", compiled="Zombie.reanim.compiled", json="Zombie.json",
         layers=[dict(node="body", animation="anim_idle", frameRange=[0, 28])],
         hiddenTrackPrefixes=["anim_cone", "anim_bucket", "anim_screendoor", "Zombie_flaghand",
                              "Zombie_duckytube", "anim_tongue", "Zombie_mustache",
                              "Zombie_innerarm_screendoor", "Zombie_outerarm_screendoor"],
         note="Accessory tracks are hidden for the basic zombie, like the game's render groups."),
]

PREVIEW_JOBS = dict(PeaShooter=dict(mode="composite", body="anim_idle", head="anim_head_idle",
                                    track="anim_stem", frames=6),
                    SunFlower=dict(mode="single", anim="anim_idle", frames=5),
                    WallNut=dict(mode="single", anim="anim_idle", frames=5),
                    Zombie=dict(mode="single", anim="anim_idle", frames=5))


def _copy_image(en_dir, out, rel, copied, missing):
    src = os.path.join(en_dir, rel)
    if not os.path.exists(src):
        missing.append(rel)
        return
    dst = os.path.join(out, "textures", *rel.split("/"))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if rel not in copied:
        shutil.copyfile(src, dst)
        copied.add(rel)


def build_bundle(args):
    manifest = _manifest_from_args(args)
    out = args.out
    en_dir = args.en_dir
    if not os.path.isdir(os.path.join(en_dir, "compiled", "reanim")):
        pak = os.path.join(en_dir, "main.pak")
        if not os.path.exists(pak):
            raise SystemExit("bundle needs an extracted tree or an install folder with main.pak: " + en_dir)
        en_dir = os.path.join(os.path.dirname(os.path.abspath(out)), "_en_extracted")
        if not os.path.isdir(os.path.join(en_dir, "compiled")):
            print("extracting", pak, "->", en_dir)
            pipeline.build_manifest(pak, en_dir, args.manifest)
    for sub in ("json", "textures", "previews"):
        os.makedirs(os.path.join(out, sub), exist_ok=True)
    resolver = C.ImageResolver(manifest["entries"])
    characters, particles_meta, previews = [], [], []
    missing, copied = [], set()
    for spec in CHARACTERS:
        src = os.path.join(en_dir, "compiled", "reanim", spec["compiled"])
        if not os.path.exists(src):
            raise SystemExit("missing reanim: " + src)
        doc = pipeline.export_reanim_file(src, spec["json"][:-5], manifest,
                                          os.path.join(out, "json"), resolver, sample=True)
        for rel in doc["images"].values():
            if rel:
                _copy_image(en_dir, out, rel, copied, missing)
        characters.append(dict(
            name=spec["name"], sourceEntry="compiled/reanim/" + spec["compiled"],
            entrySha256=doc["source"]["entrySha256"],
            json="json/" + spec["json"], fps=doc["format"]["fps"],
            timelineFrames=doc["format"]["timelineFrames"],
            animations=doc["animations"], layers=spec["layers"],
            hiddenTrackPrefixes=spec.get("hiddenTrackPrefixes", []),
            unresolvedImages=doc["unresolvedImages"], note=spec.get("note", "")))
        job = PREVIEW_JOBS[spec["name"]]
        scene = render.load_scene(en_dir, manifest, spec["compiled"])
        if job["mode"] == "composite":
            sheet, picks, bbox = render.composite_frames(scene, job["body"], job["head"],
                                                         job["track"], job["frames"])
        else:
            sheet, picks, bbox = render.single_frames(scene, job["anim"], job["frames"],
                                                      hidden_prefixes=spec.get("hiddenTrackPrefixes"))
        rel = "previews/%s.png" % spec["name"]
        sheet.save(os.path.join(out, *rel.split("/")))
        previews.append(dict(name=spec["name"], file=rel, frames=picks,
                             bbox=[round(v, 2) for v in bbox]))
        print("bundle: %-12s %s  preview=%s" % (spec["name"], spec["json"], rel))

    award_src = os.path.join(en_dir, "compiled", "particles", "Award.xml.compiled")
    if os.path.exists(award_src):
        award = pipeline.export_particles(en_dir, args.manifest, os.path.join(out, "json"),
                                          only=["Award"], quiet=True)[0]
        award_doc = pipeline.load_json(os.path.join(out, "json", "Award.json"))
        for rel in award_doc["images"].values():
            if rel:
                _copy_image(en_dir, out, rel, copied, missing)
        particles_meta.append(dict(name="Award", json="json/Award.json",
                                   sourceEntry="compiled/particles/Award.xml.compiled",
                                   emitters=award["emitters"], images=len(award_doc["images"])))

    bundle_manifest = dict(
        schemaVersion=1, generatedAt=time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        generator="tools/assetforge", assetRoot="textures", jsonRoot="json",
        imagePathTemplate="textures/{rel}",
        source=dict(pak="main.pak", pakSha256=manifest["pak_sha256"],
                    pakBytes=manifest["pak_bytes"], entryCount=manifest["entry_count"]),
        characters=characters, particles=particles_meta, previews=previews,
        missingFiles=missing,
        notes=[
            "Assets come from the user's own PvZ 1.0.0.1051 install; this directory is Git-ignored.",
            "Coordinates are animation units; the image TOP-LEFT is at (x,y) and scale/rotation pivot "
            "on the top-left corner; rotation = -kx degrees when kx==ky.",
            "Godot: Sprite2D.centered=false with position=(x,y), or offset = -texture_size/2 if centered.",
            "A layer draws only tracks whose resolved f>=0 inside its frameRange.",
            "Head layer matrix = parentCurrent * inverse(parentBase) * trackMatrix.",
        ])
    pipeline.write_json(os.path.join(out, "manifest.json"), bundle_manifest)
    print("bundle manifest:", os.path.join(out, "manifest.json"), "missing files:", len(missing))
    return bundle_manifest


def verify_bundle(out):
    manifest_path = os.path.join(out, "manifest.json")
    if not os.path.exists(manifest_path):
        raise SystemExit("bundle manifest missing: " + manifest_path)
    manifest = pipeline.load_json(manifest_path)
    problems = []
    for ch in manifest["characters"]:
        path = os.path.join(out, ch["json"])
        try:
            doc = pipeline.load_json(path)
        except (OSError, ValueError) as e:
            problems.append("%s: %s" % (ch["json"], e))
            continue
        if doc.get("unresolvedImages"):
            problems.append("%s: unresolved images %s" % (ch["json"], doc["unresolvedImages"]))
        for rel in doc.get("images", {}).values():
            if rel and not os.path.exists(os.path.join(out, "textures", *rel.split("/"))):
                problems.append("%s: missing texture %s" % (ch["json"], rel))
    for p in manifest["particles"]:
        doc = pipeline.load_json(os.path.join(out, p["json"]))
        for rel in doc.get("images", {}).values():
            if rel and not os.path.exists(os.path.join(out, "textures", *rel.split("/"))):
                problems.append("%s: missing texture %s" % (p["json"], rel))
    for pv in manifest["previews"]:
        if not os.path.exists(os.path.join(out, pv["file"])):
            problems.append("missing preview " + pv["file"])
    problems.extend("missing " + x for x in manifest.get("missingFiles", []))
    print("bundle:", out)
    print("characters:", len(manifest["characters"]), "particles:", len(manifest["particles"]),
          "previews:", len(manifest["previews"]))
    print("problems:", len(problems))
    for p in problems:
        print("  -", p)
    return not problems


def cmd_bundle(args):
    return build_bundle(args)


def cmd_verify(args):
    if not verify_bundle(args.out):
        raise SystemExit(1)
    return True


def cmd_render(args):
    manifest = _manifest_from_args(args)
    scene = render.load_scene(args.en_dir, manifest, args.compiled)
    if args.attach:
        body, head, track = args.attach.split(",")
        sheet, picks, bbox = render.composite_frames(scene, body, head, track, args.frames,
                                                     size=(args.size, args.size))
    else:
        sheet, picks, bbox = render.single_frames(scene, args.anim, args.frames,
                                                  size=(args.size, args.size))
    sheet.save(args.out)
    print("rendered", args.out, sheet.size, "frames", picks, "bbox", [round(v, 2) for v in bbox])


def cmd_all(args):
    manifest_path = os.path.join(args.out, "en_manifest.json")
    args.manifest = manifest_path
    cmd_extract(args)
    if args.cn_dir:
        cmd_compare(args)
    en = os.path.join(args.out, "en")
    pipeline.export_reanims(en, manifest_path, os.path.join(args.out, "reanim_all"), quiet=True)
    pipeline.export_reanims(en, manifest_path, os.path.join(args.out, "reanim"),
                            only=["PeaShooterSingle", "SunFlower", "Wallnut", "Zombie"])
    pipeline.export_particles(en, manifest_path, os.path.join(args.out, "particles"), quiet=True)
    try:
        pipeline.export_trail(en, os.path.join(args.out, "IceTrail.trail.json"))
    except SystemExit:
        pass
    pipeline.convert_fonts(en, os.path.join(args.out, "fonts"), quiet=True)
    if args.cn_dir:
        pipeline.convert_strings(args.cn_dir, os.path.join(args.out, "LawnStrings.zh-CN.utf8.txt"), en)
    pipeline.inventory(en, manifest_path, os.path.join(args.out, "inventory.json"),
                       pipeline.load_json(os.path.join(args.out, "reanim_all", "index.json"))["animations"],
                       pipeline.load_json(os.path.join(args.out, "particles", "index.json"))["particles"])
    if args.bundle:
        bundle_dir = args.bundle
        args.manifest = manifest_path
        args.en_dir = en
        args.out = bundle_dir
        build_bundle(args)
        verify_bundle(bundle_dir)


def main(argv=None):
    ap = argparse.ArgumentParser(prog="assetforge", description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="command", required=True)

    p = sub.add_parser("extract", help="extract main.pak and write a hash manifest")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--manifest", default=None)
    p.add_argument("--pak", default=None)
    p.set_defaults(func=cmd_extract)

    p = sub.add_parser("compare", help="diff EN pak against a CN install folder")
    p.add_argument("--cn-dir", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--cn-manifest", default=None)
    p.set_defaults(func=cmd_compare)

    p = sub.add_parser("reanim", help="decode .reanim.compiled to JSON")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--manifest", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--only", nargs="*", default=None)
    p.add_argument("--no-samples", action="store_true")
    p.set_defaults(func=cmd_reanim)

    p = sub.add_parser("particle", help="decode particle .xml.compiled to JSON")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--manifest", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--only", nargs="*", default=None)
    p.set_defaults(func=cmd_particle)

    p = sub.add_parser("trail", help="decode IceTrail.trail.compiled")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_trail)

    p = sub.add_parser("fonts", help="convert PopCap ImageFont descriptors to BMFont")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_fonts)

    p = sub.add_parser("strings", help="convert CN GBK LawnStrings to UTF-8")
    p.add_argument("--cn-dir", required=True)
    p.add_argument("--en-dir", default=None)
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_strings)

    p = sub.add_parser("inventory", help="write asset statistics")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--manifest", required=True)
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_inventory)

    p = sub.add_parser("bundle", help="build the local reanim/particle test bundle")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--manifest", required=True)
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_bundle)

    p = sub.add_parser("verify", help="verify a built bundle")
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_verify)

    p = sub.add_parser("render", help="render an animation or body/head composite preview")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--manifest", required=True)
    p.add_argument("--compiled", required=True, help="file name inside compiled/reanim/")
    p.add_argument("--anim", default="anim_idle")
    p.add_argument("--attach", default=None, help="bodyAnim,headAnim,attachTrack for a composite")
    p.add_argument("--frames", type=int, default=6)
    p.add_argument("--size", type=int, default=640)
    p.add_argument("--out", required=True)
    p.set_defaults(func=cmd_render)

    p = sub.add_parser("all", help="extract + decode all + fonts + strings + inventory (+ bundle)")
    p.add_argument("--en-dir", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--manifest", default=None)
    p.add_argument("--pak", default=None)
    p.add_argument("--cn-dir", default=None)
    p.add_argument("--bundle", default=None)
    p.set_defaults(func=cmd_all)

    args = ap.parse_args(argv)
    args.func(args)
    return 0


if __name__ == "__main__":
    sys.exit(main())
