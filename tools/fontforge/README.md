# FontForge (PVZ 1.0 CN fonts)

Reads the fonts that ship in a Plants vs. Zombies 1.0 Simplified-Chinese install
and exports them as BMFont resources that Godot 4.8 can load:

- `font/font1..6.bin` + `.dds` — the six white+alpha CJK bitmap atlases (`pvzfont.py`)
- `data/*.txt` + page images — PopCap ImageFont2 descriptors, including the two pages
  that carry baked Chinese control glyphs (`imagefont.py`, see `docs/FONT_PIPELINE_LARGE.md`)

It only reads a game folder that the user already owns and writes derived files to
a folder the user chooses. Nothing from the game is bundled with this repository.

## Requirements

- Python 3.10+ with Pillow and numpy (the same requirements as `tools/assetforge`)
- A CN 1.0 install containing `font/font1..6.bin` and `font/font1..6.dds`

## Commands

```powershell
$FontDir = "D:\games\PvZ-CN\font"
$Out     = "assets_local/generated/fontforge"

# 1. structure report + DDS/BC2 decoder cross-check (prints JSON)
python tools/fontforge/pvzfont.py --font-dir $FontDir info --out $Out

# 2. full glyph table dump (JSON, derived data - keep it out of git)
python tools/fontforge/pvzfont.py --font-dir $FontDir dump --out $Out/glyphs

# 3. BMFont .fnt + PNG page for all six fonts
python tools/fontforge/pvzfont.py --font-dir $FontDir export --out $Out/fnt

# 4. CPU renderer, used to compare against reference screenshots
python tools/fontforge/pvzfont.py --font-dir $FontDir render --font 1 --text <string> --out preview.png

# 5. structural verification (bounds, DDS/header agreement, BC2 cross-check)
python tools/fontforge/pvzfont.py --font-dir $FontDir verify
```

Optional extension page for codepoints the shipped atlases do not contain
(rendered from a locally installed TTF with the same cell geometry):

```powershell
python tools/fontforge/fallback_font.py --font-dir $FontDir --text "<chars>" --out $Out/fnt --stem font1_ext
python tools/fontforge/fallback_font.py --font-dir $FontDir --gb2312 --out $Out/fnt --stem font1_ext
```

## Format summary

- `fontN.bin`: 24-byte header (`u32 tex_w, tex_h, glyph_count, pixel_size, 0, 0`)
  followed by `glyph_count` records of 18 bytes:
  `u16 unicode_codepoint, u32 cell_w, u32 cell_h, u32 atlas_x, u32 atlas_y`.
- `fontN.dds`: DXT3 (BC2), no mipmaps, RGB is pure white, alpha carries the glyph.
  The glyph is a `cell_w x cell_h` box at `(atlas_x, atlas_y)`.
- Horizontal advance measured from reference screenshots is `cell_w + 1`.
  The baseline is the bottom of the upper-case/digit ink plus one row.

See `docs/FONT_PIPELINE.md` for the verified details, the six sizes and the limits.

## Notes

- `pvzfont.py verify` decodes the DXT3 data twice (own BC2 decoder and Pillow) and
  fails if they disagree; both currently produce identical pixels.
- Exported `.fnt`/`.png` files are derived from copyrighted game data. Write them
  under `assets_local/` (git-ignored) and never commit them.

## Files

| file | purpose |
| --- | --- |
| `pvzfont.py` | `.bin`/`.dds` parser, DDS/BC2 decoder, BMFont exporter, CPU renderer, CLI |
| `imagefont.py` | ImageFont2 descriptor parser, BMFont exporter, baked control-glyph extractor |
| `fallback_font.py` | optional extension page baked from a local TTF with matching metrics |

## ImageFont2 conversion (large/UI text)

```powershell
$Data = "<CN>\data"
python tools/fontforge/imagefont.py --data-dir $Data info --out $Out
python tools/fontforge/imagefont.py --data-dir $Data export --out $Out/imagefonts `
  --name HouseofTerror28 --name HouseofTerror16 --pua-remap
# writes <stem>.fnt, <stem>_page.png and <stem>_ctrl01.png (the baked sentence)
```

`--pua-remap` moves the `U+0001` control glyph to `U+E001` so UI code can address
it. The exporter subtracts the descriptor ascent from the glyph `yoffset` because
ImageFont2 offsets are line-top relative while BMFont offsets are baseline relative.
