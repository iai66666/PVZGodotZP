> **已过时（historical）**：旧 BattleScene 已删除；夜晚表现待迁入新 LevelScene/Actor 运行时。

# 2-1 night presentation

Data-driven from World.Plan/Definition/Terrain; no level-id branches.

## Background / graves

- terrain night -> presentation.background=background2.jpg, offset -220.
- World.IsNightLevel/SkySunEnabled=false/SkySunCountdown=0; no sky sun.
- World.Graves (4; cols6/7/8 =1/1/2) drawn at cell X/Y.
- Tombstones.jpg 5x4 (20 variants, 86x91) is locally alpha-composited with
  Tombstones_.png to Tombstones_atlas.png; Tombstone_mounds.png is drawn under
  the stone, with a shadow. Variant = abs(grave.Counter)%20.
- Night_grave_graphic.png is only a fallback.
- Core TryPlant blocks grave cells; presentation does not add collision.
- Boundary: atlas alpha/shadow compositing is local (not an original draw call).

## PuffShroom

- PUFF_SHROOM manifest reanim Puffshroom; packet_puffshroom from bundle.
- PlantEntity.Sleeping -> anim_sleep; night 2-1 is awake idle.
- cost 0 verified; ProjectilePuff loads Puff.reanim anim_puff 6..14.
- Boundary: Puff attack range 9 reanim units not converted to pixels/cells.

## Newspaper

- NEWSPAPER_ZOMBIE reanim Zombie_paper; paperAnimations gasp/walk_nopaper/
  eat_nopaper read from manifest; reading paper visible.
- Core ShieldBroken event (16): ZombieView hides Zombie_paper_paper, plays
  anim_gasp, BattleScene plays newspaper_rip + paper particles. After a
  presentation-owned 40-tick MADDENING interval, walk_nopaper/eat_nopaper play.
- Self-test: BodyHealth270 + ShieldHealth150, damage breaks shield, emits
  ShieldBroken, Speed 0.89..0.91, state Mad.
- Boundary: exact MADDENING duration not in evidence; 40 ticks is a choice.

## BGM

- Plan music.track selects layers: nightmusic -> bgm_layers_night
  (melody/drums, loopOffset0), mainmusic -> bgm_layers
  (melody/drums/hihats, 50.050635).
- Three-player burst state machine still runs; night has no hihats stream.
- audio-test default day: 29 streams, warnings0, bgmOk=True.
- Boundary: original UpdateMusicBurst address still GOTY-crossed.

## Tests / screenshots

- HUD: presentation.seedBankSlots=6 for 2-1; area60..455, measured packet
  x95/pitch59/frame59x70/art50x70, shovel460x70x60; self-test checks the six
  slot layout, extra width0, frame/art rects, and chooser subtree hidden.
- 2-1 self-test: chooser6 (chooser layer hidden after start), night no sky sun, 4 graves, Puff cost0,
  Newspaper270+150/shield break, night assets, night BGM.
- Screenshots: battle_2_1_chooser, battle_2_1_start, battle_2_1,
  battle_2_1_night (Puff+Newspaper+graves), battle_2_1_win.
- 1-1..1-10 self-tests remain green.
