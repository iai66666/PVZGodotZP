# AssetForge

Reproducible, path-configurable asset extraction for PVZGodotZP. It reads the user's own
Plants vs. Zombies 1.0.0.1051 installation (`main.pak`) and, optionally, a Chinese loose install.
It never downloads assets and never writes into the game folder.

## Requirements

- Python 3.10+ (`python --version`)
- `python -m pip install -r tools/assetforge/requirements.txt` (Pillow + numpy, used for fonts/previews)

## Quick start (PowerShell)

```powershell
$Out = "assets_local/generated/assetforge_out"
python tools/assetforge/assetforge.py extract --en-dir "D:\games\PvZ" --out $Out
python tools/assetforge/assetforge.py reanim  --en-dir $Out/en --manifest $Out/en_manifest.json --out $Out/reanim_all
python tools/assetforge/assetforge.py particle --en-dir $Out/en --manifest $Out/en_manifest.json --out $Out/particles
python tools/assetforge/assetforge.py fonts    --en-dir $Out/en --out $Out/fonts
python tools/assetforge/assetforge.py bundle   --en-dir $Out/en --manifest $Out/en_manifest.json --out assets_local/generated/reanim_test
python tools/assetforge/assetforge.py verify   --out assets_local/generated/reanim_test
```

Or one shot:

```powershell
.\tools\assetforge\run_all.ps1 -EnDir "D:\games\PvZ" -CnDir "D:\games\PvZ-CN" -Bundle assets_local/generated/reanim_test
```

## Commands

| command | output |
| --- | --- |
| `extract` | extracted tree + `en_manifest.json` (size/sha256 per entry, verified) |
| `compare` | `cn_manifest.json` + `compare.json` (same/different/only EN/extra) |
| `reanim` | one JSON per `.reanim.compiled` (tracks, keyframes, animations, image map, sample) |
| `particle` | one JSON per particle `.xml.compiled` (emitters, tracks, image map) |
| `trail` | `IceTrail.trail.json` |
| `fonts` | BMFont `.fnt` + alpha page + metadata for the 20 PopCap image fonts |
| `strings` | UTF-8 conversion of the CN GBK `LawnStrings.txt` + key comparison |
| `inventory` | `inventory.json` (counts by folder/extension/content) |
| `bundle` | local test bundle: 4 character JSONs + textures + Award + `manifest.json` + previews |
| `verify` | checks JSON, textures, unresolved images and previews of a bundle |
| `render` | offline preview; `--attach bodyAnim,headAnim,attachTrack` composes two instances |

## Output rules

- Everything under `assets_local/` is Git-ignored (see `docs/ASSET_POLICY.md`).
- `--out` can point anywhere the user controls; the tools only read `--en-dir` / `--cn-dir`.
- Failed verification of extraction sizes or hashes is reported as `verified_bad` and is a hard error.

## Format notes

See `docs/ASSET_PIPELINE.md` for the PAK/compiled formats, the reanim coordinate rules and the
body/head composition used by plants such as the Peashooter.
