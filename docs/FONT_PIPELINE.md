# FONT_PIPELINE — PVZ 1.0 CN bitmap fonts

Status: reverse-engineered and verified against the 1.0 Simplified-Chinese release.
The tooling lives in [`tools/fontforge`](../tools/fontforge/README.md); generated
fonts and screenshots never enter git (see [ASSET_POLICY.md](ASSET_POLICY.md)).

## 1. What ships in the Chinese release

`<install>/font/` contains six bitmap fonts, `font1.bin` + `font1.dds` … `font6.bin` +
`font6.dds`. They are not PopCap `ImageFont2` resources: their descriptors live in the
private `.bin` file and the image is a DDS atlas.

| font | atlas | pixels | cell | alpha | best-matching system font |
| --- | --- | --- | --- | --- | --- |
| `font1` | 768×512 | 12 px | 12 | 1-bit (0/255) | SimSun 12/13 bitmap — exact (IoU 1.00) |
| `font2` | 768×512 | 12 px | 12 | 8 levels | synthetic-bold 12 px, SimSun-like |
| `font3` | 1792×1792 | 36 px | 41 | 12 levels | YaHei Bold (closest at 32 px, IoU 0.70; header says 36) |
| `font4` | 768×640 | 13 px | 19 | 15 levels | Microsoft YaHei 13 (IoU 0.92) |
| `font5` | 1024×640 | 15 px | 20 | 15 levels | Microsoft YaHei 15 (IoU 0.86) |
| `font6` | 1024×896 | 19 px | 22 | 13 levels | YaHei Bold (closest at 17 px, IoU 0.64; header says 19) |

All six use the same six header values `tex_w, tex_h, glyph_count, pixel_size, 0, 0`
and the same 1543-codepoint character set in the same frequency-sorted order.
`pixel_size` is the nominal rasterisation size; `cell_h` is the line box actually used
by the renderer (it is larger than `pixel_size` for `font3`–`font6`).

## 2. `.bin` format

```
header (24 bytes, little endian)
  u32 tex_width        must equal the DDS width
  u32 tex_height       must equal the DDS height
  u32 glyph_count      1543 in every shipped file
  u32 pixel_size       12 / 12 / 36 / 13 / 15 / 19
  u32 reserved         0
  u32 reserved         0

glyph record (18 bytes, repeated glyph_count times)
  u16 codepoint        Unicode BMP, not GBK: CJK is stored as real code points
  u32 cell_w           advance column, cell box width
  u32 cell_h           line box height (constant per font)
  u32 atlas_x          glyph box left in the DDS
  u32 atlas_y          glyph box top in the DDS
```

`24 + 18 × 1543 = 27798` bytes, which is exactly the size of every shipped `.bin`.
Records are laid out in decreasing order of frequency in the translated script
(space, `E`, `_`, `O`, … then the most common hanzi), so the file order is not
ASCII or code-point order. Duplicate code points are not present.

Character-set coverage (identical for all six fonts): 85 ASCII, 61 Latin-1,
1380 CJK, 17 punctuation/other code points. It covers 1452 of the 1454 distinct
characters used by `properties/LawnStrings.txt`; the two absent characters have to
come from a fallback (see §6).

## 3. `.dds` format

- DX9 DDS header, `DDSD` flags `0x81007`, pixel format `DXT3` (BC2), no mipmaps,
  `dwCaps2 = 0`, one texture page per font.
- RGB is pure white everywhere; the glyph is stored only in the alpha channel.
  That is why the original renderer can tint text to any colour (and why our
  exported page keeps white RGB + alpha).
- DXT3 alpha is 4-bit per pixel, so antialiased fonts are quantised to 16 levels
  (the exported PNG keeps exactly the levels present in the source). `font1` is
  1-bit; `font2`–`font6` are antialiased.
- `tools/fontforge` contains an independent BC2 decoder and cross-checks it against
  Pillow on every run; both decode the six files pixel-identically.

## 4. Metrics that the renderer needs

Per glyph, the renderer blits the `cell_w × cell_h` box at `(atlas_x, atlas_y)`
with the pen at the top-left of the text line, then advances by `cell_w + 1`.

- **Advance**: measured on the 1.0 reference screenshots. A 12-character line of
  `font1` lines up glyph-for-glyph only with `advance = cell_w + 1`; using `cell_w`
  drifts immediately. The extra pixel is real: the shipped `.bin` packing leaves a
  4 px gap between cells, and the game uses 1 px of it as inter-character spacing.
- **Baseline**: derived from the upper-case/digit ink as `ink_bottom + 1` relative to
  the cell top (`font1` → 10, `font3` → 32, `font4` → 15, `font5` → 16, `font6` → 18).
  This becomes BMFont `base`; per-char `yoffset = -base`.
- **Line height**: the exported BMFont uses `cell_h`. The game itself lays out the
  almanac body at 15 px line pitch for the 12 px font, i.e. it adds leading on top of
  the cell height; use `Label` spacing or a `FontVariation` if exact multi-line
  pitch matters.
- **Kerning**: none stored. No vertical offsets, no per-glyph rotation.
- **Overhang**: a few glyphs have ink in the 4 px packing gap right of `cell_w`
  (`font4` 542, `font5` 380, `font3` 6, `font6` 14; `font1`/`font2` none). The
  exporter widens those bitmaps by up to 4 px instead of clipping the stroke; the
  advance stays `cell_w + 1`.

## 5. Exporting to Godot 4.8

```powershell
python tools/fontforge/pvzfont.py --font-dir <install>/font export --out assets_local/generated/fontforge/fnt
```

This writes `font1..6.fnt` plus `font1..6_page.png` (the decoded DDS, white + alpha).
Each `.fnt` is a plain text BMFont with `size = pixel_size`, `lineHeight = cell_h`,
`base` as above, one page and 1543 `char` lines (`xadvance = cell_w + 1`).

Two ways to use them:

1. **Imported resource** — drop the `.fnt` + page into the project, let the editor
   import them, then `GD.Load<FontFile>("res://fonts/font1.fnt")`. This is the normal
   content-pipeline path and needs the editor to have scanned the files once.
2. **Runtime load** (used by the demo) — `var f = new FontFile();
   f.LoadBitmapFont(path);` reads the `.fnt` and its page straight from disk, so the
   generated fonts work before any import step. Handy for tools/tests.

Then set `theme_override_fonts/font` + `theme_override_font_sizes/font_size = pixel_size`
on the `Label`/`RichTextLabel` (a bitmap font rendered at another size is scaled and
loses the pixel grid). Use nearest-neighbour texture filtering
(`rendering/textures/canvas_textures/default_texture_filter = 0`) for crisp text.

### Verified result

A Godot 4.8 C# demo renders `font1` at 12 px and the result was compared with the
1.0 reference screenshot of the almanac body: **0 differing pixels over the
1872-pixel test line, 12/12 glyph cells identical**, including the inter-character
spacing. Rendering `font2`–`font6` at their native sizes also matches their atlas
cells by construction (the page is the decoded DDS).

## 6. Codepoints missing from the atlas

`fallback_font.py` bakes an extra BMFont page from a locally installed TTF
(`C:/Windows/Fonts/simsun.ttc` by default) using the **same geometry** as the target
font — same `cell_h`, `base`, and per-character advance (`cell_w + 1`; ASCII uses half
the cell width, matching `font1`'s 6 px ASCII cells with a 7 px advance). `--gb2312`
bakes printable ASCII + full-width punctuation + GB2312 level-1 (3903 characters).
Use it as `Font.Fallbacks` on the loaded `FontFile`:

```csharp
var baseFont = new FontFile();
baseFont.LoadBitmapFont(ProjectSettings.GlobalizePath("res://fonts/font1.fnt"));
var ext = new FontFile();
ext.LoadBitmapFont(ProjectSettings.GlobalizePath("res://fonts/font1_ext.fnt"));
baseFont.Fallbacks = new Godot.Collections.Array<Font> { ext };
```

Do **not** use a dynamic (TTF) `FontFile` as the fallback for a bitmap font in
Godot 4.8: the fallback glyphs are drawn roughly one ascent too low (verified), which
looks like broken text. A bitmap extension page keeps the baseline aligned because
the metrics are identical.

## 7. Limits and open questions

- The meaning of `pixel_size` (header word 4) is inferred: it matches the measured
  size of `font1` (12 px SimSun) and `font4`/`font5` (13/15 px YaHei), but the file
  never states it.
- r111 note: the six shipped CN V2 atlases all contain 1,543 code points and include 快 U+5FEB, but none has 捷 U+6377 or 键 U+952E (nor 帧 U+5E27). `cn19`/its exports have the same set, and the CN install ships no other same-style TTF/OTF/TTC font. New labels keep the existing SystemFont fallback for those code points instead of hand-gluing bitmap glyphs or adding an external font; see `docs/PERFORMANCE_DISPLAY_R111.md` §4.
- The six fonts share one character set but serve six different UI sizes. Only
  `font1` is proven to be used verbatim by the game (almanac body text, 1:1). The
  exact UI role of `font2`–`font6` is not established; their sizes (12 bold, 36,
  13, 15, 19) match the small/medium/large text tiers of the UI.
- Large styled titles in the 1.0 Chinese UI are **not** rendered from these atlases:
  their shapes do not match any of the six, and the release also modifies some
  `data/*.txt` + `.png` ImageFont descriptors and bakes a few Chinese rows into
  `HouseofTerror28.png` / `_HouseofTerror16.png`. A complete 1:1 UI restoration still
  needs that second path (system-font substitution / baked ImageFont rows).
- Kerning and vertical metrics beyond the cell box are not recoverable from the
  files; they were not needed for the 1:1 match above.

## 8. Reproducing

```powershell
$FontDir = "<install>\font"
python tools/fontforge/pvzfont.py --font-dir $FontDir info --out assets_local/generated/fontforge
python tools/fontforge/pvzfont.py --font-dir $FontDir verify
python tools/fontforge/pvzfont.py --font-dir $FontDir export --out assets_local/generated/fontforge/fnt
```

`verify` fails when a cell leaves the atlas, when the DDS size disagrees with the
`.bin` header, or when the two BC2 decoders disagree.

## 9. Licensing / asset policy

No game asset, atlas, decoded glyph table or screenshot is committed. The scripts
are original code (Pillow + numpy only, no GPL/LGPL code copied); they read a
user-owned install and write to `assets_local/` or a user-chosen folder. The
optional extension page is rasterised at build time from a font installed on the
user machine, so it is subject to that font's licence and must not be committed
either.
