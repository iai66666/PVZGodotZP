# FONT_PIPELINE_LARGE — CN 1.0 large-UI text

Status: investigated and partly reproduced. This document covers the Chinese text
that is **not** drawn from the `font/font1..6` bitmap atlases (see
[FONT_PIPELINE.md](FONT_PIPELINE.md) for those). Tooling lives in
[`tools/fontforge`](../tools/fontforge/README.md); no original asset, atlas or
screenshot is committed.

## 1. Three mechanisms in the 1.0 CN build

| mechanism | where | evidence | reproducible? |
| --- | --- | --- | --- |
| baked art (text painted into images) | 37 modified files under `images/` | byte and pixel comparison against the EN extraction | yes, use the CN art |
| baked control glyph inside an ImageFont page | `data/HouseofTerror28.png`, `data/_HouseofTerror16.png` | descriptor adds one `U+0001` glyph whose rect covers a whole pre-rendered line; the string table uses that code | yes, `imagefont.py export` |
| runtime CJK substitution | every other ImageFont descriptor | no CN glyphs exist in any descriptor/page; the rendered shapes match a system face at the descriptor point size | only approximately (system face + effects) |

## 2. Descriptor diff (CN vs EN)

- All 20 `data/*.txt` ImageFont descriptors are byte-different from EN (reordered
  char lists, different formatting, small metric edits).
- Only **two** descriptors add glyphs: `HouseofTerror28` and `HouseofTerror16`, each
  adding one control glyph `U+0001`:

  | font | rect (x,y,w,h) | offset (x,y) | advance | ascent / pad / point |
  | --- | --- | --- | --- | --- |
  | HouseofTerror28 | 2, 55, 288, 39 | -140, 0 | 288 | 41 / 3 / 28 |
  | HouseofTerror16 | 4, 32, 60, 22 | 2, 7 | 60 | 24 / 2 / 16 |

- Metric edits (CN value vs EN value): `Pico129` point 10 / ascent 12 (EN 9 / 10),
  `Pix118Bold` point 10 / ascent 11 (EN 8 / 9), `BrianneTod12` point 13 / ascent 12
  (EN 12 / 14).
- The two modified pages are exactly the two where the extra glyph lives; every
  other glyph page is byte-identical to EN.

## 3. The baked control glyphs

Both are complete sentences rendered with the font's own style into one bitmap; the
localisation replaces the sentence in `properties/LawnStrings.txt` with `U+0001`:

- `[ADVICE_HUGE_WAVE]` = `U+0001` → the 288x39 wave announcement in
  `HouseofTerror28.png`.
- `[TREE_OF_WISDOM_HIEGHT]` = `{HEIGHT}U+0001` → the 60x22 "… tall" suffix in
  `_HouseofTerror16.png`.

So these two strings are **pre-rendered text**, not glyphs: the descriptor only
positions the bitmap (offset -140 centres the 288 px line around the pen).

`tools/fontforge/imagefont.py` extracts and converts them:

```powershell
python tools/fontforge/imagefont.py --data-dir "<CN>\data" export `
  --out assets_local/generated/imagefonts --pua-remap `
  --name HouseofTerror28 --name HouseofTerror16
```

Output per font: `<stem>.fnt`, `<stem>_page.png` (white + alpha) and
`<stem>_ctrl01.png` (the baked line). `--pua-remap` moves the control glyph to
`U+E001` so a game UI can actually address it.

Coordinate rule: ImageFont2 rects are at `(x, y)` in the page, offsets are relative
to the **top of the line box**, whereas BMFont `yoffset` is relative to the
**baseline**, so the exporter writes `yoffset = offsetY - ascent` (`-41` for the 28
px font, `-17` for the 16 px font). With the naive `yoffset = offsetY` the bitmap is
drawn one ascent too low.

## 4. What the other large text really is

Pixel comparison against the 1.0 screenshots (800x600) shows:

| element | source | measured |
| --- | --- | --- |
| title-screen logo | baked art: colour page masked by the luminance page (the `_` page is an opaque white-on-black matte) | drawn 1:1 at (50,10); 99.69 % of matte pixels identical, mean abs diff 0.0049 |
| menu side buttons (almanac/store/help/options/quit) | baked art `SelectorScreen_*.png` | text is part of the PNG |
| almanac banner title | runtime CJK substitution, 28 px | ink mass 1058 px; SimHei 28 = 1052 (SimSun 28 = 697, SimSun 28 + synthetic bold = 1825) — a Hei-class (sans) face at 28 px is the best match; best shape IoU 0.472 |
| in-game tutorial hint | runtime CJK substitution, 26 px, bold-ish | ink mass 1482 px, 26 px advance; between regular Hei 26 (1167) and synthetic-bold SimSun 26 (1741); best measured IoU 0.362 |
| main-menu stone-tablet entries | runtime CJK substitution, calligraphic | ~78 px tall brush/Xingkai-style glyphs; visually matches STXingkai-class brush script at ~78 px; no shipped atlas or page contains them |

Cross-checks that the substitution hypothesis is the only consistent one: no
descriptor and no page in the CN install contains any CJK codepoint, yet the strings
are Chinese; the 12 px almanac body is meanwhile reproduced pixel-exactly from the
`font1` atlas (see FONT_PIPELINE.md), so both mechanisms coexist.

## 5. Godot 4.8 result

Demo project: `work/pvz_research/font-pipeline/demo_large` (scratch, not committed).
It loads the exported ImageFont BMFonts, the composed title logo, and system faces
as fallbacks, then writes `shots/large_demo.png`.

| test | result |
| --- | --- |
| baked title logo at (50,10) | mean abs diff 0.0049; 99.69 % of matte pixels exactly equal |
| `HouseofTerror28` `U+E001` via BMFont | 288x57 layout preserved; white-fill IoU 0.891 vs the baked page |
| `HouseofTerror16` `U+E001` via BMFont | 60x34 preserved; white-fill IoU 0.901 |
| almanac banner, SimHei 28 + outline | IoU 0.472 (SimSun 28 0.374, SimSun 28 bold 0.427) |
| tutorial hint, SimSun 26 + embolden + outline | IoU 0.362 (SimHei 26 0.321, regular SimSun 0.214) |

The bitmap paths are effectively exact; the system-font fallbacks are shape-accurate
but not pixel-accurate because the shipped build is GDI-rasterised (different hinting
and synthetic-bold weight) and the original glyphs sit under a 3-4 px outline layer.

## 6. Minimal fallback for the unrecoverable titles

The calligraphic menu titles cannot be reconstructed from the install. The smallest
verifiable fallback is:

1. load a local brush-script face (e.g. `STXINGKA.TTF`) at the measured size (about 78 px),
2. draw with dark fill plus a 2 px lighter inset/outline to approximate the carved
   look (the shipped glyphs use the two `DwarvenTodcraft36*Inset` effect layers),
3. keep it behind a single `Font` resource so replacing it later is trivial.

Because that face is not guaranteed on other machines, treat it as a local,
build-time fallback only — never commit the font or the rendered atlas.

## 7. Limits

- The exact system faces are inferred from ink mass and shape at the measured size,
  not declared by the files. Another machine may substitute different faces.
- The 12 px body text is the only string proven pixel-exact (0 differing pixels).
- The menu calligraphic face is the largest remaining gap; only a visual match
  (brush script ~78 px) is available.
- The CN executable's substitution code was not disassembled; the mapping from
  ImageFont resource to system face/size is empirical.

## 8. Commands

```powershell
$Cn = "<install>"; $Out = "assets_local/generated"
python tools/fontforge/imagefont.py --data-dir "$Cn\data" info --out $Out
python tools/fontforge/imagefont.py --data-dir "$Cn\data" export --out $Out/imagefonts --pua-remap --all
# optional: compose the baked title logo (colour page x luminance page)
#   colour PvZ_Logo.jpg  +  matte PvZ_Logo_.png (max RGB as alpha), 1:1 at (50,10)
```

## 9. Asset policy

Everything under `assets_local/` or the scratch work folder is derived from
copyrighted data and must stay out of git. The scripts are original code (Pillow +
numpy only); no GPL/LGPL code was copied.
