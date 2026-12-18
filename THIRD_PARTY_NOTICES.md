# Third-party notices

## Engine and runtime

- **Godot Engine 4.8** — MIT License — https://godotengine.org/
- **.NET 8** — MIT License — https://dotnet.microsoft.com/

## Research references (no code copied)

The project may consult publicly documented community research to reproduce
observable behavior, including:

- PvZ-Portable (clean-room community reimplementation)
- PvZ Toolkit (community memory toolkit)
- PvZ Wiki and 植物大战僵尸吧 community documentation

No source code from GPL projects is copied into this repository. If a future
dependency is added, its license and notice will be recorded here.

## Game assets

Tracked source in this repository does not include Plants vs. Zombies assets. Local/package builds use a user-supplied legally owned installation (`assets_local/` is gitignored). All game imagery, audio, fonts, text, and other assets remain the property of PopCap Games / Electronic Arts.

## Widescreen artwork (r105/r106/r108, optional local-only layer)

- **HenryJk / PvZWidescreen** — GPL-3.0 — repository: https://github.com/HenryJk/PvZWidescreen
- User-provided widescreen ZIP was repackaged by X1aoYuan: `Plants_Vs_Zombies_V1.0.0.1051_CN_Widescreen_FixByX1aoYuan.zip`.
- Used only for 16:9 adaptation in two local-only directories under `assets_local/generated/widescreen_16x9/` (gitignored, not committed, not in the default export):
  - `main_menu/` — the three native wide SelectorScreen background layers: `selectorscreen_bg.png` 1066×600, `selectorscreen_bg_left.png` 609×680, `selectorscreen_bg_right.png` 863×560.
  - `title/titlescreen.jpg` — the single Title-only 1066×600 illustration for TitleScreen at 16:9. It is a re-composed illustration from the pack (not a 9-slice of the original 800×600 title art) and is shown only when 16:9 is ON and the actual logical viewport is 16:9; the 4:3 Title page still uses the original `startup_slice` title bitmap.
- No other widescreen-only pictures from the ZIP are used (Almanac/Award/More Settings keep original assets or runtime slices; level backgrounds remain the original wider stage art).
- Modifications: filenames normalized; the three main-menu pictures and the Title illustration are copied byte-for-byte. At runtime a wide SelectorScreen variant shifts `SelectorScreen_BG` to x=-133 with scale 1, shifts `SelectorScreen_BG_Left` to x=-133 and remaps those three image symbols; TitleScreen draws the dedicated 1066×600 Title picture at the centered content root origin and keeps every logo/loading-bar/text coordinate unchanged.
- License: GNU GPL v3.0, copy in [LICENSE](LICENSE); corresponding GPL source: this repository and https://github.com/HenryJk/PvZWidescreen.
- These pictures are modifications of Plants vs. Zombies artwork; rights in the underlying original artwork remain with PopCap/EA and are not granted by the GPL.

## HD texture repair pack (r107, optional, local-only, user-provided)

- **File**: `植物大战僵尸高清修复贴图.pak` — 51,886,468 bytes; SHA-256 `e6f5fab83d6a4d1072ee0951affc05e009d0aad9066c30a8998f6c8290325394`. Supplied by the user of this project; it is a replacement-style texture-repair PAK for the original retail game (PopCap PAK v0, whole file XOR 0xF7, 2413 entries).
- **License/attribution**: no separate license text or author attribution was found inside the PAK. The pack is not authored by this project, is not redistributed by this repository, and its license is otherwise unknown/unverified. The user is responsible for having the right to use it with their own copy of the game. HD extraction is local-only and gitignored.
- **Use**: `python -X utf8 tools/prepare_hd_texture_pack.py --pak <file>` writes 1492 mapped PNG files into `assets_local/generated/hd_texture_pack/` (never committed). Reading the original PAK at runtime is not required; the game only reads that local mirror (or a candidate `hd_texture_pack` next to startup_slice / `PVZ_HD_TEXTURE_ROOT`, validated by its manifest) and only when More Settings → HD Textures is ON (default OFF).
- **Modifications**: filenames/folders are mapped to the original `startup_slice` relative texture paths; 48 JPG colour repairs from the PAK stay lossless PNG; 16 bundle-pre-composited mask textures use HD RGB with the original bundle alpha channel (so shapes stay transparent); nothing is resampled or resized. 5 identical files are not copied; 96 bundle-generated images without an HD counterpart are not mapped and fall back to the originals. Font pages are not overridden (HD font pages are pixel-identical to the converted pages or raw converter sources); common audio files are byte-identical and not overridden.
- **Rights**: all underlying Plants vs. Zombies artwork and any rights in the repairs remain with PopCap/EA and the repair pack's authors; nothing in the GPL license of this project grants rights to that artwork.