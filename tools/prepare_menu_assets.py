#!/usr/bin/env python3
"""Build the local-only menu asset bundle for PVZGodotZP.

The bundle lives in assets_local/generated/menu (git-ignored). It is derived
from the user's own extracted Plants vs. Zombies assets, mirroring the
BattleAssets / AssetForge workflow: no original art is committed.

Usage (from the repository root):
    python tools/prepare_menu_assets.py \
        --source  D:/work/pvz_research/asset-pipeline/en \
        --title-reference D:/work/pvz_research/reference-capture/final/en_01_title.png

--source must contain images/ and reanim/ trees (the EN asset-pipeline tree).
The title reference is optional; it is only used to recover the original
CLICK TO START sign as an alpha-cut sprite. Without it the title scene draws
a procedural wooden sign instead.

Requires Pillow (pip install pillow).
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import sys
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:  # pragma: no cover
    print("Pillow is required: pip install pillow", file=sys.stderr)
    raise

# Screen-space layout measured from the EN 1.0.0.1051 captures
# (reference-capture/ui_coords.json and pixel template matching).
LAYOUT = {
    "title_logo": [50, 10],
    "title_sign": [245, 455],
    "menu_sky": [0, 0, 800, 600],
    "menu_bg_center": [80, 250],
    "menu_bg_left": [0, -80],
    "menu_bg_right": [70, 40],
    "welcome_sign": [22, 0],
    "profile_sign": [25, 126],
    "adventure": [405, 79],
    "minigames": [406, 173],
    "puzzle": [410, 257],
    "survival": [413, 328],
    "label_options": [556, 478],
    "label_help": [646, 516],
    "label_quit": [718, 508],
    "level_numbers": [560, 164],
    "options_panel": [188, 51],
}

# Subset of the AssetForge BMFont output used by the menus.
FONT_NAMES = [
    "DwarvenTodcraft12",
    "DwarvenTodcraft24",
]

IMAGE_FILES = {
    "titlescreen.jpg": "title_background.jpg",
    "options_sliderslot.png": "options_slider_slot.png",
    "options_sliderknob2.png": "options_slider_knob.png",
    "options_checkbox0.png": "options_checkbox_off.png",
    "options_checkbox1.png": "options_checkbox_on.png",
    "options_backtogamebutton0.png": "options_button.png",
    "options_backtogamebutton2.png": "options_button_down.png",
    "SelectorScreen_Options1.png": "menu_label_options.png",
    "SelectorScreen_Options2.png": "menu_label_options_hl.png",
    "SelectorScreen_Help1.png": "menu_label_help.png",
    "SelectorScreen_Help2.png": "menu_label_help_hl.png",
    "SelectorScreen_Quit1.png": "menu_label_quit.png",
    "SelectorScreen_Quit2.png": "menu_label_quit_hl.png",
    "SelectorScreen_LevelNumbers.png": "menu_level_numbers.png",
}

REANIM_FILES = {
    "SelectorScreen_WoodSign1.png": "menu_sign_welcome.png",
    "SelectorScreen_WoodSign2.png": "menu_sign_profile.png",
    "SelectorScreen_Adventure_button.png": "menu_btn_adventure.png",
    "SelectorScreen_Adventure_highlight.png": "menu_btn_adventure_hl.png",
    "SelectorScreen_Survival_button.png": "menu_btn_minigames.png",
    "SelectorScreen_Survival_highlight.png": "menu_btn_minigames_hl.png",
    "SelectorScreen_Challenges_button.png": "menu_btn_puzzle.png",
    "SelectorScreen_Challenges_highlight.png": "menu_btn_puzzle_hl.png",
    "SelectorScreen_Vasebreaker_button.png": "menu_btn_survival.png",
    "SelectorScreen_vasebreaker_highlight.png": "menu_btn_survival_hl.png",
}


def repo_root() -> Path:
    return Path(__file__).resolve().parent.parent


def alpha_from_mask(jpg_path: Path, mask_path: Path) -> Image.Image:
    colour = Image.open(jpg_path).convert("RGB")
    mask = Image.open(mask_path).convert("L")
    if colour.size != mask.size:
        raise ValueError(f"mask size {mask.size} != image size {colour.size}: {jpg_path}")
    rgba = colour.convert("RGBA")
    rgba.putalpha(mask)
    return rgba


def blend(canvas: Image.Image, layer: Image.Image, position) -> None:
    x, y = int(position[0]), int(position[1])
    # Crop to the canvas so off-screen layers (the tree extends below y=600) work.
    left = max(0, x)
    top = max(0, y)
    right = min(canvas.width, x + layer.width)
    bottom = min(canvas.height, y + layer.height)
    if right <= left or bottom <= top:
        return
    part = layer.crop((left - x, top - y, right - x, bottom - y))
    canvas.alpha_composite(part, (left, top))


def compose_menu_background(images: Path, reanim: Path) -> Image.Image:
    sky = Image.open(reanim / "SelectorScreen_BG.jpg").convert("RGB")
    canvas = sky.resize((800, 600), Image.BILINEAR).convert("RGBA")
    blend(canvas, alpha_from_mask(
        reanim / "SelectorScreen_BG_Center.jpg", reanim / "SelectorScreen_BG_Center_.png"),
        LAYOUT["menu_bg_center"])
    blend(canvas, alpha_from_mask(
        reanim / "SelectorScreen_BG_Left.jpg", reanim / "SelectorScreen_BG_Left_.png"),
        LAYOUT["menu_bg_left"])
    blend(canvas, alpha_from_mask(
        reanim / "SelectorScreen_BG_Right.jpg", reanim / "SelectorScreen_BG_Right_.png"),
        LAYOUT["menu_bg_right"])
    # Static ornament under the WELCOME BACK sign; a separate reanim track in the
    # original selector screen but fixed for the whole menu.
    small_sign = reanim / "SelectorScreen_WoodSign3.png"
    if small_sign.is_file():
        blend(canvas, Image.open(small_sign).convert("RGBA"), (32, 180))
    return canvas


def extract_title_sign(title_path: Path, background_path: Path) -> Image.Image | None:
    """Cut the CLICK TO START sign out of the reference capture using the title
    background as the plate. This is only a local fallback: the sign has no
    standalone texture in the 1.0.0.1051 asset dump."""
    if not title_path.is_file() or not background_path.is_file():
        return None
    shot = Image.open(title_path).convert("RGB")
    background = Image.open(background_path).convert("RGB")
    if shot.size != background.size:
        print(f"title sign: size mismatch {shot.size} vs {background.size}, skipped")
        return None
    box = (245, 455, 565, 600)
    shot_crop = shot.crop(box)
    bg_crop = background.crop(box)
    diff = ImageChops.difference(shot_crop, bg_crop).convert("L")
    # Background pixels differ by a couple of JPEG levels; the sign differs strongly.
    alpha = diff.point(lambda v: 0 if v <= 12 else min(255, (v - 12) * 7))
    rgba = shot_crop.convert("RGBA")
    rgba.putalpha(alpha)
    return rgba


def copy_file(src: Path, dst: Path, warnings: list[str], required: bool = True) -> bool:
    if not src.is_file():
        message = f"missing source: {src}"
        (warnings if not required else warnings).append(message)
        print("  WARN " + message)
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def copy_fonts(fonts_dir: Path, out_fonts: Path, warnings: list[str]) -> list[str]:
    copied: list[str] = []
    for name in FONT_NAMES:
        fnt = fonts_dir / f"{name}.fnt"
        if not fnt.is_file():
            warnings.append(f"missing font: {fnt}")
            print("  WARN missing font:", fnt)
            continue
        text = fnt.read_text(encoding="utf-8", errors="replace")
        page = None
        for line in text.splitlines():
            if line.startswith("page ") and 'file="' in line:
                page = line.split('file="', 1)[1].split('"', 1)[0]
                break
        out_fonts.mkdir(parents=True, exist_ok=True)
        shutil.copy2(fnt, out_fonts / fnt.name)
        copied.append(f"fonts/{fnt.name}")
        if page:
            page_src = fonts_dir / page
            if copy_file(page_src, out_fonts / page, warnings):
                copied.append(f"fonts/{page}")
        else:
            warnings.append(f"font has no page: {fnt}")
    return copied


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="extracted EN asset tree with images/ and reanim/")
    parser.add_argument("--images", type=Path, help="override images/ directory")
    parser.add_argument("--reanim", type=Path, help="override reanim/ directory")
    parser.add_argument("--title-reference", type=Path, help="original EN title capture (en_01_title.png)")
    parser.add_argument("--fonts-dir", type=Path, default=repo_root() / "assets_local/generated/battle_all/fonts")
    parser.add_argument("--sounds-dir", type=Path, default=repo_root() / "assets_local/generated/battle_all/sounds")
    parser.add_argument("--out", type=Path, default=repo_root() / "assets_local/generated/menu")
    args = parser.parse_args()

    if args.images and args.reanim:
        images, reanim = args.images, args.reanim
    elif args.source:
        images, reanim = args.source / "images", args.source / "reanim"
    else:
        parser.error("provide --source <extracted EN asset tree> or --images and --reanim")
    if not images.is_dir():
        parser.error(f"images directory not found: {images}")
    if not reanim.is_dir():
        parser.error(f"reanim directory not found: {reanim}")

    out: Path = args.out
    out.mkdir(parents=True, exist_ok=True)
    warnings: list[str] = []
    generated: list[str] = []
    print(f"menu assets: {images} + {reanim} -> {out}")

    # --- title screen -----------------------------------------------------
    if copy_file(images / "titlescreen.jpg", out / "title_background.jpg", warnings):
        generated.append("title_background.jpg")
    logo = alpha_from_mask(images / "PvZ_Logo.jpg", images / "PvZ_Logo_.png")
    logo.save(out / "title_logo.png")
    generated.append("title_logo.png")
    sign = extract_title_sign(args.title_reference, images / "titlescreen.jpg") if args.title_reference else None
    if sign is not None:
        sign.save(out / "title_sign.png")
        generated.append("title_sign.png")
        print(f"  title sign extracted from {args.title_reference}")
    else:
        warnings.append("title sign reference not provided; the title scene draws a procedural sign")
        print("  WARN title sign reference not provided; title scene will draw a procedural sign")

    # --- main menu --------------------------------------------------------
    compose_menu_background(images, reanim).save(out / "menu_background.png")
    generated.append("menu_background.png")
    for source, target in REANIM_FILES.items():
        if copy_file(reanim / source, out / target, warnings):
            generated.append(target)
    for source, target in IMAGE_FILES.items():
        if source == "titlescreen.jpg":
            continue
        if copy_file(images / source, out / target, warnings):
            generated.append(target)

    # --- options dialog ---------------------------------------------------
    panel = alpha_from_mask(images / "options_menuback.jpg", images / "options_menuback_.png")
    panel.save(out / "options_panel.png")
    generated.append("options_panel.png")

    # --- fonts and sounds -------------------------------------------------
    generated.extend(copy_fonts(args.fonts_dir, out / "fonts", warnings))
    if copy_file(args.sounds_dir / "buttonclick.ogg", out / "sounds" / "buttonclick.ogg", warnings):
        generated.append("sounds/buttonclick.ogg")

    # --- manifest ---------------------------------------------------------
    manifest = {
        "schemaVersion": 1,
        "generatedBy": "tools/prepare_menu_assets.py",
        "source": str(images.parent),
        "out": str(out),
        "layout": LAYOUT,
        "files": sorted(set(generated)),
        "warnings": warnings,
        "notes": [
            "All files are derived from the user's local original assets and are git-ignored.",
            "menu_background.png is a still composite of SelectorScreen_BG + BG_Center + BG_Left + BG_Right.",
            "title_logo.png is PvZ_Logo.jpg composited with the PvZ_Logo_.png alpha mask.",
            "options_panel.png is options_menuback.jpg composited with options_menuback_.png.",
            "title_sign.png is an alpha cut from the local title reference; not present in the 1.0.0.1051 image dump.",
        ],
    }
    (out / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"wrote {len(manifest['files'])} files, {len(warnings)} warning(s)")
    for warning in warnings:
        print("  WARN " + warning)
    return 0


if __name__ == "__main__":
    sys.exit(main())
