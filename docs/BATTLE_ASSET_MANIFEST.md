> **已过时（historical）**：本文描述的 `BattleAssetManifest`/`BattleAssets` 已按 legacy-audit 删除；
> 新 Actor 视觉契约见 `docs/ACTOR_RUNTIME.md`，关卡场景见 `docs/LEVEL_SCENE.md`。以下内容仅作历史证据。

# Battle asset bundle manifest (asset-pipeline contract)

Primary runtime bundle (Git-ignored):

  assets_local/generated/battle_all/manifest.json

BattleAssets resolves the primary root in this order:
1. explicit --asset-root / explicit constructor root
2. PVZ_BATTLE_ALL_ROOT
3. PVZ_BATTLE_ASSET_ROOT
4. assets_local/generated/battle_all (default when present)
5. assets_local/generated/battle_1_1

The classic reanim root (battle_1_1/reanim) remains the source for Sun and
LawnMower. Missing images/fonts/sounds and BGM fall back to battle_1_1
(e.g. sounds/bgm/mainmusic.ogg and any level art the bundle does not contain).
No bundle assets are committed.

## Schema version 1

{
  "schemaVersion": 1,
  "plants": {
    "PEASHOOTER": {
      "reanim": "PeaShooterSingle",
      "bodyAnimation": "anim_idle",
      "headReanim": "",
      "headAnimation": "anim_head_idle",
      "attachment": "anim_stem",
      "scaleX": 1.0, "scaleY": 1.0, "offsetX": 0, "offsetY": 0,
      "hiddenTracks": []
    },
    "REPEATER": {
      "reanim": "PeaShooter",
      "bodyAnimation": "anim_idle",
      "headAnimation": "anim_head_idle",
      "attachment": "anim_stem"
    }
  },
  "zombies": {
    "ZOMBIE": {
      "reanim": "Zombie",
      "walkAnimation": "anim_walk",
      "eatAnimation": "anim_eat",
      "deathAnimation": "anim_death",
      "hiddenTracks": ["Zombie_flaghand", "anim_cone", "anim_bucket", "..."],
      "visibleTracks": []
    },
    "FLAG_ZOMBIE": {
      "reanim": "Zombie",
      "hiddenTracks": ["...12 accessories except Zombie_flaghand"],
      "visibleTracks": ["Zombie_flaghand"],
      "flagCompanion": {
        "reanim": "Zombie_FlagPole",
        "animation": "Zombie_flag",
        "parent": "Zombie",
        "attachTrack": "Zombie_flaghand",
        "basePose": 0,
        "drawOrder": "behind"
      }
    },
    "POLE_VAULTING_ZOMBIE": {
      "reanim": "Zombie_polevaulter",
      "walkAnimation": "anim_walk",
      "eatAnimation": "anim_eat",
      "deathAnimation": "anim_death"
    }
  }
}

## Current bundle (loaded locally)

- plants: PEASHOOTER=PeaShooterSingle, SUNFLOWER=SunFlower,
  WALL_NUT=Wallnut, CHERRY_BOMB=CherryBomb, POTATO_MINE=PotatoMine,
  SNOW_PEA=SnowPea, CHOMPER=Chomper, REPEATER=PeaShooter.
- zombies: ZOMBIE/FLAG_ZOMBIE/CONEHEAD_ZOMBIE/BUCKETHEAD_ZOMBIE/
  SCREEN_DOOR_ZOMBIE=Zombie; POLE_VAULTING_ZOMBIE=Zombie_polevaulter.
- 169 textures under reanim/textures; 8 card PNGs at images/packet_<plantid>.png
  (plus packet_<seedId>.png aliases); fonts/sounds included.
- FLAG_ZOMBIE: body hides the 12 standard accessories, shows Zombie_flaghand,
  and attaches Zombie_FlagPole via Zombie_flaghand (basePose 0, drawn behind).
  The current Zombie_FlagPole definition has no named animations (loader adds
  anim_all); the actor falls back to the first/anim_all animation.
- POLE_VAULTING_ZOMBIE: body=Zombie_polevaulter; walk tries anim_run and falls
  back to the manifest walkAnimation; vault plays anim_jump.
- CONEHEAD/BUCKETHEAD: body=Zombie, visibleTracks anim_cone/anim_bucket.
- normal: hiddenTracks hides all 12 accessories.

## Card packets

BattleScene asks for packet_<plantId without underscores, lowercase>.png.
The bundle supplies all eight; the old colored fallback card remains only when
a packet is missing.

## Plant behavior animations

- PeaShooter/SnowPea/Repeater: body idle + head anim_shooting on Shoot, then
  head returns to anim_head_idle.
- PotatoMine: anim_rise once on placement, anim_armed after simulation State 1.
- Chomper: anim_idle / anim_bite (State 1) / anim_chew (State 2).
- Chomper: anim_idle / anim_bite (State 1，起口至吞下后保持到 105t) / anim_chew (State 2) / anim_swallow (State 4，234t).
- CherryBomb/Sunflower/WallNut: idle; CherryBomb explosion effect is still
  particle-only (the plant is removed immediately).

## Fallback rules

If no manifest/bundle is present, or the manifest lacks a seed/zombie visual,
the scene uses the classic trio reanims and procedural eight-plant/special-
zombie stand-ins. With the current local bundle all eight plant definitions and
all six zombie definitions load; the self-test checks 8 plants + 8 card packets
+ 6 zombies + flag companion + pole + behavior animations.
