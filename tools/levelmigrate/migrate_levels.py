#!/usr/bin/env python3
"""Build one schema-v2 JSON per level from the wave-re reverse-engineering data.

Inputs:
  --legacy         old single-file levels.json (recover with
                   "git show <commit>:src/Data/GameData/levels.json > legacy-levels.json")
  --data           directory with plants.json / zombies.json
  --proposal-dir   wave-re level_definition_proposal (1-1..1-10, full tutorial blocks)
  --budget-csv     wave-re level_point_budgets.csv (all 50 levels, per-wave budgets)
  --allowed-matrix wave-re allowed_levels_matrix.json (33x50 allowed table)
  --wave-counts    wave-re wave_counts.json (50 wave counts)
  --out            output directory (src/Data/Levels)
  --min-index / --max-index   only write levels in this index range

Levels 1-10 prefer the proposal files (tutorial/type/presentation already curated).
Levels without a proposal take their per-wave budgets, allowed zombie list and wave
count from the CSV/matrix/counts data. Levels without any wave data keep the old
formula placeholder so the script still runs standalone.
"""

from __future__ import annotations

import argparse
import copy
import csv
import json
import sys
from collections import defaultdict
from pathlib import Path

SCHEMA_VERSION = 2
SEED_BANK_CAPACITY = 10
BGM_LOOP_OFFSET_SECONDS = 50.050635
FLAG_POINT_MULTIPLIER = 2.5


def load(path: Path) -> dict:
    with path.open(encoding="utf-8") as handle:
        return json.load(handle)


def plant_ids_by_index(plants: dict) -> list[str]:
    return [p["id"] for p in sorted(plants["plants"], key=lambda plant: plant["seedIndex"])]


def build_seed_bank(level: dict, plant_ids: list[str]) -> dict:
    count = max(0, min(int(level.get("availableSeedCount", 0)), SEED_BANK_CAPACITY))
    return {"mode": "locked", "seeds": plant_ids[:count]}


def split_zombies(cell: str) -> list[str]:
    return [part for part in cell.split("+") if part] if cell else []


def load_budget_rows(path: Path) -> dict[int, list[dict]]:
    rows: dict[int, list[dict]] = defaultdict(list)
    with path.open(encoding="utf-8", newline="") as handle:
        for row in csv.DictReader(handle):
            rows[int(row["level"])].append(row)
    for level_rows in rows.values():
        level_rows.sort(key=lambda row: int(row["wave"]))
    return dict(rows)


def load_allowed_matrix(path: Path) -> list[list[int]]:
    payload = load(path)
    rows = payload.get("allowedLevels")
    if not isinstance(rows, list) or len(rows) != 33:
        raise SystemExit("allowed matrix must have 33 rows: " + str(path))
    return rows


def build_allowed_zombies(level_index: int, matrix: list[list[int]] | None, zombies_by_type: list[dict],
                          fallback: list[str]) -> list[str]:
    if matrix is None:
        return list(fallback)
    if level_index < 1 or level_index > len(matrix[0]):
        raise SystemExit("level index outside the allowed matrix: " + str(level_index))
    return [zombie["id"] for zombie in zombies_by_type
            if zombie["pickWeight"] > 0 and matrix[zombie["typeIndex"]][level_index - 1] != 0]


def build_intro_zombie(level_index: int, zombies_by_type: list[dict]) -> str | None:
    """First drawable type whose startingLevel equals the level (basic ZOMBIE never introduces itself)."""
    for zombie in zombies_by_type:
        if zombie["pickWeight"] > 0 and zombie["startingLevel"] == level_index and zombie["typeIndex"] != 0:
            return zombie["id"]
    return None


def build_budgets(level_rows: list[dict], wave_count: int, multiplier: int, intro_zombie: str | None) -> list[dict]:
    if len(level_rows) != wave_count:
        raise SystemExit("budget rows " + str(len(level_rows)) + " != wave count " + str(wave_count))
    half_wave = wave_count // 2
    final_wave = wave_count - 1
    budgets: list[dict] = []
    for row in level_rows:
        index = int(row["wave"])
        if index < 0 or index >= wave_count:
            raise SystemExit("budget row index outside the wave range: " + str(index))
        is_flag = int(row["isFlag"]) != 0
        base_points = int(row["basePoints"])
        forced = split_zombies(row["forced"])
        missing = split_zombies(row["missing"])
        plain_normals = sum(1 for zombie in forced if zombie == "ZOMBIE") if is_flag else 0
        if is_flag:
            flag_cost = 1 if "FLAG_ZOMBIE" in forced else 0
            points_after_flag = int(base_points * FLAG_POINT_MULTIPLIER) - plain_normals - flag_cost
        else:
            points_after_flag = base_points
        budgets.append({
            "index": index,
            "isFlag": is_flag,
            "basePoints": base_points,
            "plainNormals": plain_normals,
            "pointsAfterFlag": points_after_flag,
            "pointMultiplier": multiplier,
            "pointsAfterMultiplier": int(points_after_flag * multiplier),
            "introZombie": intro_zombie if (intro_zombie in forced and index in (half_wave, final_wave)) else None,
            "forcedZombies": forced,
            "missingZombies": missing,
            "pointsAfterMissing": int(row["pointsAfterMissing"]),
            "spendBudget": int(row["spendBudget"]),
        })
    budgets.sort(key=lambda budget: budget["index"])
    return budgets


def build_waves_from_budget(level: dict, level_rows: list[dict], wave_count: int,
                            zombies_by_type: list[dict]) -> dict:
    multipliers = sorted({int(float(row["pointMultiplier"])) for row in level_rows})
    if len(multipliers) != 1:
        raise SystemExit("level " + level["id"] + " has inconsistent multipliers: " + str(multipliers))
    multiplier = multipliers[0]
    flag_waves = sorted(int(row["wave"]) for row in level_rows if int(row["isFlag"]) != 0)
    intro_zombie = build_intro_zombie(level["index"], zombies_by_type)
    return {
        "mode": "points",
        "count": wave_count,
        "firstCountdown": level["firstWaveCountdownTicks"],
        "points": {
            "pointMultiplier": multiplier,
            "flagWaves": flag_waves,
            "flagWaveEvery": 0,
            "zombiePool": "allowedZombies",
            "budgets": build_budgets(level_rows, wave_count, multiplier, intro_zombie),
        },
    }


def build_waves_placeholder(level: dict) -> dict:
    """Fallback for levels with no reverse-engineered data yet."""
    allowed = level.get("allowedZombies") or []
    return {
        "mode": "points",
        "count": level["waveCount"],
        "firstCountdown": level["firstWaveCountdownTicks"],
        "points": {
            "zombiePool": "allowedZombies" if allowed else "autoByStartingLevel",
            "flagWaveEvery": 10,
        },
    }


def build_ui(level: dict) -> dict:
    level_id = level["id"]
    ui = {"label": "Level " + str(level["area"]) + "-" + str(level["sub"])}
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
        presentation["victoryArt"] = "victory_" + str(level["area"]) + "_" + str(level["sub"]) + ".png"
    # Only the 1-2 game-over frame exists in the local asset pipeline today; the battle
    # layer falls back to a procedural panel when the file is missing.
    presentation["gameOverArt"] = "gameover_1_2.png"
    if level["index"] >= 5:
        presentation["showShovel"] = True
    return presentation


def build_level(level: dict, next_id: str, plant_ids: list[str], proposal: dict | None,
                budget_rows: list[dict] | None, wave_count: int | None,
                allowed_zombies: list[str], zombies_by_type: list[dict]) -> dict:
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
        if budget_rows is not None and wave_count is not None:
            waves = build_waves_from_budget(level, budget_rows, wave_count, zombies_by_type)
        else:
            waves = build_waves_placeholder(level)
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
            "allowedZombies": allowed_zombies,
            "waves": waves,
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
    parser.add_argument("--budget-csv", type=Path, default=None, help="wave-re level_point_budgets.csv")
    parser.add_argument("--allowed-matrix", type=Path, default=None, help="wave-re allowed_levels_matrix.json")
    parser.add_argument("--wave-counts", type=Path, default=None, help="wave-re wave_counts.json")
    parser.add_argument("--out", default=Path("src/Data/Levels"), type=Path, help="output dir for per-level files")
    parser.add_argument("--min-index", type=int, default=1, help="only write levels with index >= this")
    parser.add_argument("--max-index", type=int, default=10_000, help="only write levels with index <= this")
    parser.add_argument("--force", action="store_true", help="overwrite existing per-level files")
    args = parser.parse_args(argv)

    levels_file = load(args.legacy)
    plants = load(args.data / "plants.json")
    plant_ids = plant_ids_by_index(plants)
    zombies_by_type = sorted(load(args.data / "zombies.json")["zombies"], key=lambda zombie: zombie["typeIndex"])

    proposals: dict[str, dict] = {}
    if args.proposal_dir is not None:
        for path in sorted(args.proposal_dir.glob("*.json")):
            proposal = load(path)
            proposals[proposal["id"]] = proposal
        print("loaded " + str(len(proposals)) + " proposal file(s) from " + str(args.proposal_dir))

    budget_rows = load_budget_rows(args.budget_csv) if args.budget_csv else {}
    matrix = load_allowed_matrix(args.allowed_matrix) if args.allowed_matrix else None
    wave_counts = load(args.wave_counts)["waveCounts"] if args.wave_counts else None
    if budget_rows:
        print("loaded budget rows for " + str(len(budget_rows)) + " level(s) from " + str(args.budget_csv))
    if matrix is not None:
        print("loaded allowed matrix 33x" + str(len(matrix[0])) + " from " + str(args.allowed_matrix))

    levels = sorted(levels_file["levels"], key=lambda level: level["index"])
    args.out.mkdir(parents=True, exist_ok=True)
    written = 0
    skipped = 0
    precise = 0
    placeholder = 0
    for position, level in enumerate(levels):
        index = level["index"]
        if index < args.min_index or index > args.max_index:
            continue
        next_id = levels[position + 1]["id"] if position + 1 < len(levels) else ""
        proposal = proposals.get(level["id"])
        rows = budget_rows.get(index)
        wave_count = wave_counts[index - 1] if wave_counts is not None else level["waveCount"]
        if wave_counts is not None and wave_count != level["waveCount"]:
            raise SystemExit("level " + level["id"] + " wave count " + str(wave_count) + " != legacy " + str(level["waveCount"]))
        if rows is not None and len(rows) != wave_count:
            raise SystemExit("level " + level["id"] + " budget rows " + str(len(rows)) + " != wave count " + str(wave_count))
        allowed = build_allowed_zombies(index, matrix, zombies_by_type, level.get("allowedZombies") or [])
        if not allowed:
            raise SystemExit("level " + level["id"] + " has no allowed zombies")
        payload = build_level(level, next_id, plant_ids, proposal, rows, wave_count, allowed, zombies_by_type)
        path = args.out / (level["id"] + ".json")
        if path.exists() and not args.force:
            print("skip existing " + str(path) + " (use --force)", file=sys.stderr)
            skipped += 1
            continue
        path.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        if proposal is not None or rows is not None:
            precise += 1
        else:
            placeholder += 1
        written += 1

    print("wrote " + str(written) + " level files to " + str(args.out)
          + " (skipped " + str(skipped) + ", precise=" + str(precise) + ", placeholder=" + str(placeholder) + ")")
    return 0 if written > 0 or skipped > 0 else 1


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
