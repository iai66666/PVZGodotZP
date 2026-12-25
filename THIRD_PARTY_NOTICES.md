# Third-party notices

## Engine and runtime

- **Godot Engine 4.8** — MIT License — https://godotengine.org/
- **.NET 10** — MIT License — https://dotnet.microsoft.com/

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

## Widescreen artwork (r105/r106/r108)

- **HenryJk / PvZWidescreen** — GPL-3.0 — repository: https://github.com/HenryJk/PvZWidescreen
- User-provided widescreen ZIP was repackaged by X1aoYuan: `Plants_Vs_Zombies_V1.0.0.1051_CN_Widescreen_FixByX1aoYuan.zip`.
- Used only for 16:9 adaptation in the local-only directory `assets_local/generated/widescreen_16x9/` (gitignored, not committed to this repository; included in local acceptance packages only when needed):
  - `main_menu/` — the three native wide SelectorScreen background layers: `selectorscreen_bg.png` 1066×600, `selectorscreen_bg_left.png` 609×680, `selectorscreen_bg_right.png` 863×560.
  - `title/titlescreen.jpg` — the single Title-only 1066×600 illustration for TitleScreen at 16:9. It is a re-composed illustration from the pack (not a 9-slice of the original 800×600 title art) and is shown only when 16:9 is ON and the actual logical viewport is 16:9; the 4:3 Title page still uses the original `startup_slice` title bitmap.
- No other widescreen-only pictures from the ZIP are used (Almanac/Award/More Settings keep original assets or runtime slices; level backgrounds remain the original wider stage art).
- Modifications: filenames normalized; the three main-menu pictures and the Title illustration are copied byte-for-byte. At runtime a wide SelectorScreen variant shifts `SelectorScreen_BG` to x=-133 with scale 1, shifts `SelectorScreen_BG_Left` to x=-133 and remaps those three image symbols; TitleScreen draws the dedicated 1066×600 Title picture at the centered content root origin and keeps every logo/loading-bar/text coordinate unchanged.
- License: GNU GPL v3.0, copy in [LICENSE](LICENSE); corresponding GPL source: this repository and https://github.com/HenryJk/PvZWidescreen.
- These pictures are modifications of Plants vs. Zombies artwork; rights in the underlying original artwork remain with PopCap/EA and are not granted by the GPL.
