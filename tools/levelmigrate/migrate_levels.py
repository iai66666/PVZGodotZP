#!/usr/bin/env python3
"""Build one schema-v2 JSON per level from the legacy aggregate + the wave-re proposal.

Inputs:
  --legacy       old single-file levels.json (the repo no longer ships it; recover with
                 `git show <commit>:src/Data/GameData/levels.json > legacy-levels.json`)
  --data         directory with plants.json / zombies.json
  --proposal-dir wave-re data/level_definition_proposal (1-1..1-10, schema-v2 fields)
  --out          output directory (src/Data/Levels)

Levels 1-10 take the Ghidra-derived wave/tutorial blocks from the proposal verbatim
(schemaVersion is bumped to 2); levels 11-50 keep the current placeholder wave counts
and level multipliers until wave-re delivers their budgets. Board/presentation fields
always come from the legacy table + this project's asset layout.
"""

from __future__ import annotations

import argparse
import copy
import json
import sys
from pathlib import Path

SCHEMA_VERSION = 2
SEED_BANK_CAPACITY = 10
BGM_LOOP_OFFSET_SECONDS = 50.050635


def load(path: Path) -> dict:
    with path.open(encoding="utf-8") as handle:
        return json.load(handle)


def plant_ids_by_index(plants: dict) -> list[str]:
    return [p["id"] for p in sorted(plants["plants"], key=lambda plant: plant["seedIndex"])]


def level_multiplier(area: int, sub: int) -> int:
    """Original binary branches (wave-re report section 3)."""
    if (area, sub) in ((1, 5), (3, 5)):
        return 4
    if sub == 10 and area in (1, 2, 3, 4):
        return 3
    if (area, sub) == (5, 5):
        return 2
    return 1


def build_seed_bank(level: dict, plant_ids: list[str]) -> dict:
    count = max(0, min(int(level.get("availableSeedCount", 0)), SEED_BANK_CAPACITY))
    return {"mode": "locked", "seeds": plant_ids[:count]}


def build_waves_placeholder(level: dict) -> dict:
    allowed = level.get("allowedZombies") or []
    points: dict = {
        "zombiePool": "allowedZombies" if allowed else "autoByStartingLevel",
        "flagWaveEvery": 10,
    }
    multiplier = level_multiplier(level["area"], level["sub"])
    if multiplier != 1:
        points["pointMultiplier"] = multiplier
    return {
        "mode": "points",
        "count": level["waveCount"],
        "firstCountdown": level["firstWaveCountdownTicks"],
        "points": points,
    }


def build_ui(level: dict) -> dict:
    level_id = level["id"]
    ui = {"label": f"Level {level['area']}-{level['sub']}"}
    if level_id == "1-1":
        ui["labelArt"] = "level_label_1_1.png"
        ui["labelArtMeter"] = "level_label_1_1_meter.png"
    elif level_id == "1-2":
        ui["labelArt"] = "level_label_1_2.png"
        ui["labelArtMeter"] = "level_label_1_2_meter.png"
        ui["cardPackets"] = {"PEASHOOTER": "packet_peashooter_1_2.png"}
    return ui


def build_presentation(level: dict) -> dict:
    level_id = level["id"]
    presentation: dict = {}
    if level_id == "1-1":
        presentation["background"] = "background1unsodded.jpg"
        presentation["backgroundOffsetX"] = -220
        presentation["sodRows"] = [
            {"row": 2, "texture": "sod1row_masked.png", "x": 19, "y": 265}
        ]
        presentation["hintBand"] = {"y": 400, "height": 105, "hideAfterFirstZombie": True}
        presentation["flagMeter"] = "always"
        presentation["waveStartedSound"] = False
    if level_id in ("1-1", "1-2"):
        presentation["victoryArt"] = f"victory_{level['area']}_{level['sub']}.png"
    # Only the 1-2 game-over frame exists in the local asset pipeline today; the battle
    # layer falls back to a procedural panel when the file is missing.
    presentation["gameOverArt"] = "gameover_1_2.png"
    if level["index"] >= 5:
        presentation["showShovel"] = True
    return presentation


def build_level(level: dict, next_id: str, plant_ids: list[str], proposal: dict | None) -> dict:
    level_id = level["id"]
    if proposal is not None:
        result = {
            "schemaVersion": SCHEMA_VERSION,
            "index": proposal["index"],
            "id": proposal["id"],
            "area": proposal["area"],
            "sub": proposal["sub"],
            "type": proposal.get("type", "adventure"),
            "terrain": copy.deepcopy(proposal["terrain"]),
            "startingSun": proposal["startingSun"],
            "seedBank": copy.deepcopy(proposal["seedBank"]),
            "allowedZombies": list(proposal.get("allowedZombies") or []),
            "waves": copy.deepcopy(proposal["waves"]),
        }
        if level.get("playableRows"):
            # Board layout is ours: 1-1 is the single sod lane at row 2. The wave
            # proposal leaves playableRows empty because it only covers spawn data.
            result["terrain"]["playableRows"] = list(level["playableRows"])
        if proposal.get("tutorial") is not None:
            result["tutorial"] = copy.deepcopy(proposal["tutorial"])
        if proposal.get("firstCountdownReplay"):
            result["firstCountdownReplay"] = proposal["firstCountdownReplay"]
    else:
        terrain = {"kind": str(level["background"]).lower(), "rows": level["rows"]}
        if level.get("playableRows"):
            terrain["playableRows"] = list(level["playableRows"])
        result = {
            "schemaVersion": SCHEMA_VERSION,
            "index": level["index"],
            "id": level_id,
            "area": level["area"],
            "sub": level["sub"],
            "type": "adventure",
            "terrain": terrain,
            "startingSun": level["startingSun"],
            "seedBank": build_seed_bank(level, plant_ids),
            "allowedZombies": list(level.get("allowedZombies") or []),
            "waves": build_waves_placeholder(level),
        }
        if level["firstWaveCountdownTicks"] != 1800:
            result["firstCountdownReplay"] = 1800

    result["music"] = {"track": "mainmusic", "loopOffsetSeconds": BGM_LOOP_OFFSET_SECONDS}
    result["ui"] = build_ui(level)
    result["presentation"] = build_presentation(level)
    if next_id:
        result["nextLevel"] = next_id
    return result


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy", required=True, type=Path, help="old aggregate levels.json")
    parser.add_argument("--data", default=Path("src/Data/GameData"), type=Path, help="dir with plants.json/zombies.json")
    parser.add_argument("--proposal-dir", type=Path, default=None, help="wave-re level_definition_proposal dir")
    parser.add_argument("--out", default=Path("src/Data/Levels"), type=Path, help="output dir for per-level files")
    parser.add_argument("--force", action="store_true", help="overwrite existing per-level files")
    args = parser.parse_args(argv)

    levels_file = load(args.legacy)
    plants = load(args.data / "plants.json")
    plant_ids = plant_ids_by_index(plants)

    proposals: dict[str, dict] = {}
    if args.proposal_dir is not None:
        for path in sorted(args.proposal_dir.glob("*.json")):
            proposal = load(path)
            proposals[proposal["id"]] = proposal
        print(f"loaded {len(proposals)} v2 proposal file(s) from {args.proposal_dir}")

    levels = sorted(levels_file["levels"], key=lambda level: level["index"])
    args.out.mkdir(parents=True, exist_ok=True)
    written = 0
    skipped = 0
    for position, level in enumerate(levels):
        next_id = levels[position + 1]["id"] if position + 1 < len(levels) else ""
        payload = build_level(level, next_id, plant_ids, proposals.get(level["id"]))
        path = args.out / f"{level['id']}.json"
        if path.exists() and not args.force:
            print(f"skip existing {path} (use --force)", file=sys.stderr)
            skipped += 1
            continue
        path.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        written += 1

    print(f"wrote {written} level files to {args.out} (skipped {skipped})")
    return 0 if written > 0 else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
