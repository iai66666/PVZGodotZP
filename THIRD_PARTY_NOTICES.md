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

## Widescreen artwork (r105/r106, optional local-only layer)

- **HenryJk / PvZWidescreen** — GPL-3.0 — repository: https://github.com/HenryJk/PvZWidescreen
- User-provided widescreen ZIP was repackaged by X1aoYuan: `Plants_Vs_Zombies_V1.0.0.1051_CN_Widescreen_FixByX1aoYuan.zip`.
- Used only for 16:9 adaptation in `assets_local/generated/widescreen_16x9/main_menu/` (gitignored, not committed): the wide SelectorScreen background layers (`selectorscreen_bg.png` 1066×600, `selectorscreen_bg_left.png` 609×680, `selectorscreen_bg_right.png` 863×560). Other widescreen-only pictures from the ZIP are not used.
- Modifications: filenames normalized; at runtime a wide SelectorScreen variant shifts `SelectorScreen_BG` to x=-133 with scale 1, shifts `SelectorScreen_BG_Left` to x=-133 and remaps those three image symbols. The pictures are copied byte-for-byte.
- License: GNU GPL v3.0, copy in [LICENSE](LICENSE); corresponding GPL source: this repository and https://github.com/HenryJk/PvZWidescreen.
- These pictures are modifications of Plants vs. Zombies artwork; rights in the underlying original artwork remain with PopCap/EA and are not granted by the GPL.

