#!/usr/bin/env python3
"""Generate the unified actor catalog (src/Data/GameData/actors.json).

Input: the existing plants.json / zombies.json baseline tables.
Output: one actor entry per plant/zombie, with unified P_01..P_49 / Z_01..Z_33 ids,
generic component wiring, and visual mappings only where original evidence exists.

The script is deterministic and contains no game assets.
"""
from __future__ import annotations

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / "src" / "Data" / "GameData"
OUT = DATA / "actors.json"
REANIM_ROOT = ROOT / "assets_local" / "generated" / "startup_slice" / "reanim" / "json"

# ---------------------------------------------------------------------------
# Unified zombie order. P_xx follows seedIndex; Z_xx follows the original
# introduction order so Z_01=Zombie and Z_02=Conehead (the user-facing order),
# while legacyIndex keeps the 1.0.0.1051 ZombieType index.
# ---------------------------------------------------------------------------
ZOMBIE_ORDER = [
    "ZOMBIE",
    "CONEHEAD_ZOMBIE",
    "BUCKETHEAD_ZOMBIE",
    "FLAG_ZOMBIE",
    "POLE_VAULTING_ZOMBIE",
    "NEWSPAPER_ZOMBIE",
    "SCREEN_DOOR_ZOMBIE",
    "FOOTBALL_ZOMBIE",
    "DANCING_ZOMBIE",
    "BACKUP_DANCER",
    "DUCKY_TUBE_ZOMBIE",
    "SNORKEL_ZOMBIE",
    "ZOMBONI",
    "ZOMBIE_BOBSLED_TEAM",
    "DOLPHIN_RIDER_ZOMBIE",
    "JACK_IN_THE_BOX_ZOMBIE",
    "BALLOON_ZOMBIE",
    "DIGGER_ZOMBIE",
    "POGO_ZOMBIE",
    "ZOMBIE_YETI",
    "BUNGEE_ZOMBIE",
    "LADDER_ZOMBIE",
    "CATAPULT_ZOMBIE",
    "GARGANTUAR",
    "IMP",
    "BOSS",
    "ZOMBIE_PEA_HEAD",
    "ZOMBIE_WALLNUT_HEAD",
    "ZOMBIE_JALAPENO_HEAD",
    "ZOMBIE_GATLING_HEAD",
    "ZOMBIE_SQUASH_HEAD",
    "ZOMBIE_TALLNUT_HEAD",
    "REDEYE_GARGANTUAR",
]

ZOMBIE_INDEX = {name: f"Z_{index + 1:02d}" for index, name in enumerate(ZOMBIE_ORDER)}

# Original Board.cpp SetupReanimLayers hides these for the shared Zombie.reanim.
ZOMBIE_STANDARD_HIDDEN = [
    "Zombie_flaghand",
    "Zombie_innerarm_screendoor",
    "Zombie_duckytube",
    "Zombie_whitewater",
    "anim_tongue",
    "Zombie_mustache",
    "anim_screendoor",
    "Zombie_innerarm_screendoor_hand",
    "Zombie_outerarm_screendoor",
    "Zombie_whitewater2",
    "anim_cone",
    "anim_bucket",
]

PROJECTILES = [
    {
        "id": "PEA",
        "damage": 20,
        "speed": 3.33,
        "hitRadius": 30,
        "maxX": 800, # Projectile.cpp:274 / 0x46ce9d WIDE_BOARD_WIDTH
        "image": "images/ProjectilePea.png",
        "tint": "#FFFFFFFF",
        "evidence": "docs/TECH_BASELINE_1.0.0.1051.md §10: 3.33 px/tick, 20 damage",
    },
    {
        "id": "SNOW_PEA",
        "damage": 20,
        "speed": 3.33,
        "hitRadius": 30,
        "maxX": 800, # Projectile.cpp:274 / 0x46ce9d WIDE_BOARD_WIDTH
        "image": "images/ProjectilePea.png",
        "tint": "#FF9FE8FF",
        "chillTicks": 1000,
        "chillSpeedFactor": 0.4,
        "evidence": "docs/TECH_BASELINE_1.0.0.1051.md §§5,10: chill 1000 ticks, speed x0.4",
    },
    {
        "id": "PUFF",
        "damage": 20,
        "speed": 3.33,
        "hitRadius": 30,
        "maxX": 800, # Projectile.cpp:274 / 0x46ce9d WIDE_BOARD_WIDTH
        "reanim": "Puff",
        "animation": "anim_puff",
        "evidence": "Puff.reanim anim_puff 6..14 (2-1 slice); damage/velocity from baseline",
    },
]

# Behaviour components for the plants whose old primitives had evidence.
PLANT_COMPONENTS = {
    "PEASHOOTER": [
        {"type": "health"},
        {"type": "shooter", "params": {"burstCount": 1}},
    ],
    "SNOW_PEA": [
        {"type": "health"},
        {"type": "shooter", "params": {"burstCount": 1}},
    ],
    "REPEATER": [
        {"type": "health"},
        {"type": "shooter", "params": {"burstCount": 2, "launchRate": 150, "launchResetJitter": 15}},
    ],
    "PUFF_SHROOM": [
        {"type": "health"},
        {"type": "shooter", "params": {"burstCount": 1, "nocturnal": True}},
    ],
    "SUNFLOWER": [
        {"type": "health"},
        {"type": "sunProducer", "params": {"intervalMinTicks": 2350, "intervalMaxTicks": 2500, "sunValue": 25}},
    ],
    "CHERRY_BOMB": [
        {"type": "health"},
        {"type": "fuseExplosion", "params": {"fuseTicks": 1200, "damage": 1800, "radiusColumns": 1, "radiusRows": 1}},
    ],
    "POTATO_MINE": [
        {"type": "health"},
        {"type": "proximityMine", "params": {"armTicks": 1500, "damage": 1800, "triggerRadiusX": 80, "radiusColumns": 0, "radiusRows": 0}},
    ],
    "CHOMPER": [
        {"type": "health"},
        {"type": "meleeConsume", "params": {"biteTicks": 30, "digestTicks": 4200, "attackOffsetX": 80, "attackWidth": 40, "bitingExtraRange": 60, "eatingExtraRange": 60}},
    ],
}

PLANT_VISUALS = {
    "PEASHOOTER": dict(body="PeaShooterSingle", head="", bodyIdle="anim_idle", headIdle="anim_head_idle",
                       attach="anim_stem", muzzle=("head", "idle_mouth", 31.5, 24.5, 40, -5)),
    "SUNFLOWER": dict(body="SunFlower"),
    "CHERRY_BOMB": dict(body="CherryBomb"),
    "WALL_NUT": dict(body="Wallnut"),
    "POTATO_MINE": dict(body="PotatoMine", bodyIdle="anim_armed"),
    "SNOW_PEA": dict(body="SnowPea", head="", bodyIdle="anim_idle", headIdle="anim_head_idle",
                     attach="anim_stem", muzzle=("head", "SnowPea_mouth", 31.5, 24.5, 40, -5)),
    "CHOMPER": dict(body="Chomper"),
    "REPEATER": dict(body="PeaShooter", head="", bodyIdle="anim_idle", headIdle="anim_head_idle",
                     attach="anim_stem", muzzle=("head", "idle_mouth", 31.5, 24.5, 40, -5)),
    "PUFF_SHROOM": dict(body="Puffshroom", muzzle=("body", "PuffShroom_head", 60.0, 30.0, 40, 0)),
    "LILY_PAD": dict(body="Lilypad"),
    "THREEPEATER": dict(body="ThreePeater"),
    "SPIKEWEED": dict(body="Caltrop"),
    "TORCHWOOD": dict(body="Torchwood"),
}

PLANT_IMPLEMENTED = {"PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE",
                     "SNOW_PEA", "CHOMPER", "REPEATER", "PUFF_SHROOM"}

ZOMBIE_VISUALS = {
    "ZOMBIE": dict(body="Zombie", hidden=ZOMBIE_STANDARD_HIDDEN),
    "CONEHEAD_ZOMBIE": dict(body="Zombie", hidden=[t for t in ZOMBIE_STANDARD_HIDDEN if t != "anim_cone"] + ["anim_hair"],
                            visible=["anim_cone"]),
    "BUCKETHEAD_ZOMBIE": dict(body="Zombie", hidden=[t for t in ZOMBIE_STANDARD_HIDDEN if t != "anim_bucket"] + ["anim_hair"],
                              visible=["anim_bucket"]),
    "FLAG_ZOMBIE": dict(body="Zombie", hidden=[t for t in ZOMBIE_STANDARD_HIDDEN if t != "Zombie_flaghand"],
                        visible=["Zombie_flaghand"],
                        companion={"reanim": "Zombie_FlagPole", "animation": "",
                                   "attachTrack": "Zombie_flaghand", "behind": True}),
    "POLE_VAULTING_ZOMBIE": dict(body="Zombie_polevaulter", walk="anim_run"),
    "NEWSPAPER_ZOMBIE": dict(body="Zombie_paper", visible=["Zombie_paper_paper", "Zombie_paper_hands"],
                             paperTrack="Zombie_paper_paper", gasp="anim_gasp",
                             walkNoPaper="anim_walk_nopaper", eatNoPaper="anim_eat_nopaper"),
    "SCREEN_DOOR_ZOMBIE": dict(
        body="Zombie",
        hidden=[t for t in ZOMBIE_STANDARD_HIDDEN if "screendoor" not in t],
        visible=["anim_screendoor", "Zombie_innerarm_screendoor",
                 "Zombie_innerarm_screendoor_hand", "Zombie_outerarm_screendoor"]),
    "FOOTBALL_ZOMBIE": dict(body="Zombie_football", hidden=["Zombie_mustache", "anim_hair"]),
    "SNORKEL_ZOMBIE": dict(body="Zombie_snorkle", hidden=["Zombie_mustache"]),
    "CATAPULT_ZOMBIE": dict(body="Zombie_catapult", hidden=["Zombie_mustache"]),
}

ZOMBIE_IMPLEMENTED = {"ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "FLAG_ZOMBIE",
                      "POLE_VAULTING_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE"}

# Zombie::UpdateReanim (FUN_0052C310 / GetDrawPos FUN_0052D9E0): the body reanim overlay
# world origin is (mPosX+15, mPosY-8) at scale 1, altitude 0, while the logical Actor state
# stays at raw mPos (hit rectangles / collision unchanged). Every one of the 33 zombie
# definitions carries this same visual-root offset; plants never get one. The ground-layer
# shadow and charred corpse resolve state + visualRootOffset + their actor-local offsets.
ZOMBIE_VISUAL_ROOT_OFFSET = {
    "x": 15.0,
    "y": -8.0,
    "evidence": "Zombie::UpdateReanim FUN_0052C310 / GetDrawPos FUN_0052D9E0: body reanim overlay world origin=(mPosX+15,mPosY-8) at scale 1, altitude 0. Actor state stays raw mPos; Sprite + ground shadow + charred corpse + limb particles follow state+this offset (shadow offset (8,100) actor-local => world mPos+(23,92)). r42.",
}

# Original PickRandomSpeed ranges (docs/PRESENTATION_FIDELITY_V2.md §2).
ZOMBIE_SPEED = {
    "ZOMBIE": (0.30, 0.23, 0.37),
    "CONEHEAD_ZOMBIE": (0.30, 0.23, 0.37),
    "BUCKETHEAD_ZOMBIE": (0.30, 0.23, 0.37),
    "FLAG_ZOMBIE": (0.45, 0.45, 0.45),
    "POLE_VAULTING_ZOMBIE": (0.67, 0.66, 0.68),
    "NEWSPAPER_ZOMBIE": (0.30, 0.23, 0.37),
    "SCREEN_DOOR_ZOMBIE": (0.30, 0.23, 0.37),
    "FOOTBALL_ZOMBIE": (0.30, 0.23, 0.37),
}

# Original Plant::FindTargetAndFire / UpdateShooting (hud-anim-source.md §5.1).
SHOOT_CONFIG = {
    "PEASHOOTER": dict(layer="head", rate=35.0, counter=35),
    "SNOW_PEA": dict(layer="head", rate=35.0, counter=35),
    "REPEATER": dict(layer="head", rate=45.0, counter=26, secondaryStartDelayTicks=125),
    "PUFF_SHROOM": dict(layer="body", rate=35.0, counter=29, origin=(40.0, 40.0)),
}

# Zombie::UpdateAnimSpeed uses the real _ground track; these are the original planted
# windows for the shared Zombie.reanim anim_walk (44..90).
PLANTED_RANGES = {
    "Zombie": [[61, 66], [84, 90]],
}


def load_reanim(body: str):
    path = REANIM_ROOT / f"{body}.json"
    if not path.exists():
        return None
    return json.loads(path.read_text(encoding="utf-8"))


def expand_track_x(track, first: int, last: int):
    """Expand sparse reanim keyframes into one x per frame (missing inherits previous)."""
    by_frame = {k["frame"]: k for k in track["keyframes"]}
    values = []
    current = 0.0
    for frame in range(0, last + 1):
        key = by_frame.get(frame)
        if key is not None and "x" in key:
            current = float(key["x"])
        if frame >= first:
            values.append(current)
    return values


def shoot_block(name: str, visual):
    config = SHOOT_CONFIG.get(name)
    if config is None or visual is None:
        return None
    data = load_reanim(visual["body"])
    animation = data.get("animations", {}).get("anim_shooting") if data else None
    if animation is None:
        return None
    block = {
        "layer": config["layer"],
        "animation": "anim_shooting",
        "startFrame": animation["start"],
        "endFrame": animation["end"],
        "frameCount": animation["frame_count"],
        "rate": config["rate"],
        "counter": config["counter"],
        "evidence": "hud-anim-source.md §5.1: Plant::FindTargetAndFire mAnimRate/mShootingCounter; "
                    "UpdateShooting fires at counter==1; muzzle sampled on that frame",
    }
    if "origin" in config:
        block["originX"], block["originY"] = config["origin"]
    if "secondaryStartDelayTicks" in config:
        block["secondaryStartDelayTicks"] = config["secondaryStartDelayTicks"]
    return block


def walk_block(visual):
    if visual is None:
        return None
    body = visual["body"]
    data = load_reanim(body)
    if data is None:
        return None
    animation_name = visual.get("walk", "anim_walk")
    animation = data.get("animations", {}).get(animation_name)
    tracks = {t["name"]: t for t in data.get("tracks", [])}
    ground = tracks.get("_ground")
    if animation is None or ground is None:
        return None
    first, last = animation["start"], animation["end"]
    values = expand_track_x(ground, first, last)
    if len(values) != animation["frame_count"] or abs(values[-1] - values[0]) < 1e-6:
        return None
    planted = [{"startFrame": a, "endFrame": b} for a, b in PLANTED_RANGES.get(body, [])]
    block = {
        "animation": animation_name,
        "alternativeAnimation": "anim_walk2" if "anim_walk2" in data.get("animations", {}) else "",
        "variantChance": 0.5,
        "startFrame": first,
        "endFrame": last,
        "frameCount": len(values),
        "distance": values[-1] - values[0],
        "groundX": [round(v, 6) for v in values],
    }
    # Walk2 has its own _ground interval; UpdateAnimSpeed/UpdateWalking read the clip
    # that is playing, so the second loop needs its own samples.
    if "anim_walk2" in data.get("animations", {}):
        walk2 = data["animations"]["anim_walk2"]
        walk2_values = expand_track_x(ground, walk2["start"], walk2["end"])
        if len(walk2_values) == animation["frame_count"]:
            block["alternativeGroundX"] = [round(v, 6) for v in walk2_values]
    block.update({
        "plantedRanges": planted,
        "scale": 1.0,
        # GetTrackVelocity returns reanim units per tick; the Zombie reanim is drawn
        # 1:1 on the 800x600 board, so 1 unit is 1 board px at scale 1 (never 100/47).
        "pixelsPerUnit": 1.0,
        "evidence": "Zombie::UpdateWalking 0x52AA40 -> GetTrackVelocity 0x4738D0: "
                    "mPosX -= (ground[after]-ground[before])*0.01*animRate*scale; "
                    "UpdateAnimSpeed 0x52F050 uses the current clip's _ground; 47 is speed scaling, "
                    "reanim units are board px at scale 1; 61..68/84..90 are toe-roll, not hard stops",
    })
    return block


def plant_visual(name: str):
    spec = PLANT_VISUALS.get(name)
    if spec is None:
        return None
    reanim = {
        "body": spec["body"],
        "head": spec.get("head", ""),
        "bodyIdle": spec.get("bodyIdle", "anim_idle"),
        "headIdle": spec.get("headIdle", "anim_head_idle"),
        "shoot": "anim_shooting",
        "walk": "anim_walk",
        "eat": "anim_eat",
        "death": "anim_death",
        "scaleX": 1.0,
        "scaleY": 1.0,
        "offsetX": 0.0,
        "offsetY": 0.0,
        "hiddenTracks": [],
        "visibleTracks": [],
    }
    attachment = None
    if spec.get("attach"):
        attachment = {
            "target": "head",
            "track": spec["attach"],
            "evidence": "Plant::GetPeaHeadOffset/GetTrackPosition uses anim_stem; head layer overlay",
        }
    muzzle = None
    if spec.get("muzzle"):
        follow, track, ox, oy, fx, fy = spec["muzzle"]
        muzzle = {
            "follow": follow,
            "track": track,
            "offsetX": ox,
            "offsetY": oy,
            "fallbackX": fx,
            "fallbackY": fy,
            "evidence": "docs/PRESENTATION_FIDELITY_V2.md; Plant::Fire + GetPeaHeadOffset (original muzzle = stem + (24,-33)); "
                        "track is sampled every frame by the Actor sprite",
        }
    return reanim, attachment, muzzle


def zombie_visual(name: str):
    spec = ZOMBIE_VISUALS.get(name)
    if spec is None:
        return None
    reanim = {
        "body": spec["body"],
        "head": "",
        "bodyIdle": "anim_idle",
        "headIdle": "anim_head_idle",
        "shoot": "anim_shooting",
        "walk": spec.get("walk", "anim_walk"),
        "eat": "anim_eat",
        "death": spec.get("death", "anim_death"),
        "scaleX": 1.0,
        "scaleY": 1.0,
        "offsetX": 0.0,
        "offsetY": 0.0,
        "hiddenTracks": spec.get("hidden", []),
        "visibleTracks": spec.get("visible", []),
    }
    if spec.get("paperTrack"):
        reanim["paperTrack"] = spec["paperTrack"]
        reanim["paperGasp"] = spec.get("gasp", "anim_gasp")
        reanim["paperWalkNoPaper"] = spec.get("walkNoPaper", "anim_walk_nopaper")
        reanim["paperEatNoPaper"] = spec.get("eatNoPaper", "anim_eat_nopaper")
    if spec.get("companion"):
        reanim["companion"] = spec["companion"]
    return reanim


def idle_block(visual):
    if visual is None:
        return None
    data = load_reanim(visual["body"])
    if data is None:
        return None
    animations = data.get("animations", {})
    if "anim_idle" not in animations:
        return None
    variant = "anim_idle2" if "anim_idle2" in animations else ""
    return {
        "animation": "anim_idle",
        "variantAnimation": variant,
        "variantChance": 0.75,
        "animationRateMin": 12.0,
        "animationRateMax": 18.0,
        "variantRateMin": 12.0,
        "variantRateMax": 24.0,
        "startTimeMax": 0.99,
        "evidence": "Zombie::LoadReanim: Rand(4)>0 && anim_idle2 -> anim_idle2 rate 12..24; "
                    "else anim_idle rate 12..18; mAnimTime=RandFloat(0,0.99)",
    }


def main() -> None:
    plants_file = json.loads((DATA / "plants.json").read_text(encoding="utf-8"))
    zombies_file = json.loads((DATA / "zombies.json").read_text(encoding="utf-8"))
    plants = sorted(plants_file["plants"], key=lambda p: p["seedIndex"])
    zombies_by_id = {z["id"]: z for z in zombies_file["zombies"]}

    assert len(plants) == 49, len(plants)
    assert len(ZOMBIE_ORDER) == 33 and set(ZOMBIE_ORDER) == set(zombies_by_id), len(ZOMBIE_ORDER)

    out_plants = []
    for index, plant in enumerate(plants):
        name = plant["id"]
        visual_spec = plant_visual(name)
        if visual_spec is None:
            visual, attachment, muzzle = None, None, None
        else:
            visual, attachment, muzzle = visual_spec
        components = PLANT_COMPONENTS.get(name, [{"type": "health"}])
        shoot = shoot_block(name, visual)
        damage = plant["damage"]
        if name == "CHERRY_BOMB":
            damage = 1800
        elif name == "POTATO_MINE":
            damage = 1800
        elif name == "CHOMPER":
            damage = 1800
        implemented = name in PLANT_IMPLEMENTED
        evidence = "plants.json; docs/TECH_BASELINE_1.0.0.1051.md §5/§10"
        if name in ("PEASHOOTER", "SNOW_PEA", "REPEATER", "PUFF_SHROOM"):
            evidence += "; Plant::FindTargetAndFire/Plant::Fire"
        elif name == "SUNFLOWER":
            evidence += "; Sunflower 2350..2500 ticks (baseline §10)"
        elif name == "CHERRY_BOMB":
            evidence += "; fuse 1200 / 1800 damage (baseline §10)"
        elif name == "POTATO_MINE":
            evidence += "; arm 1500 (baseline §10)"
        elif name == "CHOMPER":
            evidence += "; bite 30 / digest 4200 (baseline §10, TODO exact original)"
        if not implemented:
            evidence += "; data-only: visual/behaviour TODO"
        out_plants.append({
            "actorId": f"P_{index + 1:02d}",
            "kind": "plant",
            "legacyId": name,
            "legacyIndex": plant["seedIndex"],
            "displayNameKey": name,
            "health": plant["health"],
            "damage": damage,
            "speed": 0.0,
            "speedMin": 0.0,
            "speedMax": 0.0,
            "attackInterval": plant["launchRateTicks"],
            "projectile": plant["projectile"],
            "muzzle": muzzle,
            "shoot": shoot,
            "reanim": visual,
            "attachment": attachment,
            "appearance": None,
            "components": components,
            "status": "implemented" if implemented else "dataOnly",
            "evidence": evidence,
        })

    out_zombies = []
    for index, name in enumerate(ZOMBIE_ORDER):
        zombie = zombies_by_id[name]
        visual = zombie_visual(name)
        walk = walk_block(visual)
        idle = idle_block(visual)
        speed = ZOMBIE_SPEED.get(name, (0.30, 0.23, 0.37))
        represented = name in ZOMBIE_SPEED
        components = [
            {"type": "health"},
            {"type": "armor", "params": {
                "helmetHealth": zombie.get("helmetHealth", 0),
                "shieldHealth": zombie.get("shieldHealth", 0),
                "helmetType": zombie.get("helmetType", 0),
                "shieldType": zombie.get("shieldType", 0),
            }},
            {"type": "walker", "params": {
                "speedMin": speed[1],
                "speedMax": speed[2],
                "eatDamage": 4,
                "eatIntervalTicks": 4,
                "chilledEatIntervalFactor": 2.0,
                "chilledEatAnimationRateFactor": 0.5,
            }},
        ]
        if name == "POLE_VAULTING_ZOMBIE":
            components.append({"type": "vault", "params": {"durationTicks": 60, "landOffsetX": 100}})
        appearance = {
            "variantChance": 0.2,
            "variantTracks": ["anim_tongue"],
            "forcedHiddenTracks": ["Zombie_mustache"],
            "evidence": "Board::AddZombieInRow bool aVariant=!Rand(5) (20%); ZombieInitialize mVariant -> "
                        "ReanimShowPrefix anim_tongue; SetupReanimLayers hides Zombie_mustache. No random hair rule.",
        }
        implemented = name in ZOMBIE_IMPLEMENTED
        evidence = "zombies.json; docs/PRESENTATION_FIDELITY_V2.md §2 (PickRandomSpeed)"
        if represented:
            evidence += f"; speed range {speed[1]}..{speed[2]}"
        else:
            evidence += "; speed range TODO (using normal 0.23..0.37 as placeholder)"
        if name == "POLE_VAULTING_ZOMBIE":
            evidence += "; vault 60 ticks / land plant.X-100 (baseline §10 TODO exact)"
        if visual:
            evidence += "; visual map from startup_slice manifest"
        if not implemented:
            evidence += "; data-only: special behaviour TODO"
        out_zombies.append({
            "actorId": f"Z_{index + 1:02d}",
            "kind": "zombie",
            "legacyId": name,
            "legacyIndex": zombie["typeIndex"],
            "visualRootOffset": dict(zombie.get("visualRootOffset", ZOMBIE_VISUAL_ROOT_OFFSET)),
            "displayNameKey": name,
            "health": zombie["bodyHealth"],
            "damage": 4,
            "speed": speed[0],
            "speedMin": speed[1],
            "speedMax": speed[2],
            "attackInterval": 4,
            "projectile": "NONE",
            "muzzle": None,
            "walk": walk,
            "idle": idle,
            "reanim": visual,
            "attachment": None,
            "appearance": appearance,
            "components": components,
            "status": "implemented" if implemented else "dataOnly",
            "evidence": evidence,
        })
        if name == "BUNGEE_ZOMBIE":
            # Board::TotalZombiesHealthInWave skips ZOMBIE_BUNGEE (type 0x14); keep that
            # exclusion as actor data consumed generically by LevelRuntime.
            out_zombies[-1]["excludeFromWaveHealth"] = True

    out = {
        "schemaVersion": 1,
        "versionProfile": "1.0.0.1051",
        "source": "plants.json/zombies.json 1.0.0.1051 tables + docs/TECH_BASELINE_1.0.0.1051.md + "
                  "docs/PRESENTATION_FIDELITY_V2.md + startup_slice asset manifest; generated by "
                  "tools/actorforge/generate_actors.py",
        "projectiles": PROJECTILES,
        "plants": out_plants,
        "zombies": out_zombies,
    }
    OUT.write_text(json.dumps(out, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    # Surface the unified id in the legacy tables too, so GameData consumers can
    # read ActorId without loading actors.json. The semantic id/seedIndex stay.
    patched_plants = {
        "schemaVersion": plants_file.get("schemaVersion", 1),
        "versionProfile": plants_file.get("versionProfile", "1.0.0.1051"),
        "source": plants_file.get("source", ""),
        "plants": [],
    }
    for index, plant in enumerate(plants):
        entry = {"actorId": f"P_{index + 1:02d}"}
        entry.update(plant)
        patched_plants["plants"].append(entry)
    (DATA / "plants.json").write_text(json.dumps(patched_plants, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    patched_zombies = {
        "schemaVersion": zombies_file.get("schemaVersion", 1),
        "versionProfile": zombies_file.get("versionProfile", "1.0.0.1051"),
        "source": zombies_file.get("source", ""),
        "zombies": [],
    }
    # Keep the legacy table in its original ZombieType order; only add the id.
    for zombie in sorted(zombies_file["zombies"], key=lambda z: z["typeIndex"]):
        entry = {"actorId": ZOMBIE_INDEX[zombie["id"]]}
        entry.update(zombie)
        patched_zombies["zombies"].append(entry)
    (DATA / "zombies.json").write_text(json.dumps(patched_zombies, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"wrote {OUT} plants={len(out_plants)} zombies={len(out_zombies)}")


if __name__ == "__main__":
    main()
