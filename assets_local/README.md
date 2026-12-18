# Local assets (not committed)

This directory is for assets extracted/converted from **your own** Plants vs.
Zombies installation. It is ignored by Git on purpose: the public repository
must not contain copyrighted game assets.

Expected layout (created by the asset import tool):

```
assets_local/
  en/            # extracted from PVZ 1.0.0.1051 EN main.pak
  cn/            # Chinese localization assets (fonts, LawnStrings, almanac)
  generated/     # Godot-friendly converted data (reanim JSON, atlases, audio)
```

Set `PVZ_EN_DIR` and `PVZ_CN_DIR` before running the import tool.

r107 optional HD textures: `generated/hd_texture_pack/` is produced from a user-provided
HD replacement PAK with `python -X utf8 tools/prepare_hd_texture_pack.py --pak <file>`.
It is local-only/gitignored (with its own `.gdignore`), never committed, and read only when
More Settings → HD Textures is ON. It never modifies `generated/startup_slice/` or
`generated/widescreen_16x9/`.
