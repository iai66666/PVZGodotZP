# Data-driven battle presentation (1-1 .. 1-10)

The battle scene reads level data from `World.Plan` / `World.Definition`.
Production code has no level-id branches for labels, packets, backgrounds,
waves, rewards, transitions or the 1-5 shovel tutorial.

## Run

  godot --path . res://src/Scenes/BattleScene.tscn
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=6
  godot --path . res://src/Scenes/BattleScene.tscn -- --level-id=1-5

Levels are loaded from src/Data/Levels/*.json. --level selects by index;
--level-id selects by id. 1-1 has its tutorial; 1-2..1-10 start directly with
their JSON seedBank cards auto-filled. There is no Choose Your Plants screen in
1-1..1-10; the chooser UI is retained for future chooser-mode levels.

Screenshots:
  --demo=start|planted|battle|finalwave|cooldown|pause|win|lose
  --demo=dave|shovel (1-5 tutorial overlays)
  --demo=chooser|chooser-selected (1-8+ Choose Your Plants; selected demo)
  --demo=showcase (all JSON cards + normal/Cone/Pole/Bucket/Flag zombies)
  --level=N --demo=...
  --self-test / --level=2 --self-test ... --level=10 --self-test
  --self-test-skip-next (keep 1-5 on 1-5, keep 1-10 off 1-6/2-1)
  --audio-test

## Tutorial state machine (1-1)

LevelPlan.Tutorial is consumed by World:
- TutorialState starts at the JSON levelStart state (1).
- plantSelected advances state 1 -> 2.
- The first plant enters state 3, sets SkySunCountdown=200 and releases sky sun.
- The second plant (RequiredPlants=2) enters state 4, sets
  ZombieCountDown=ZombieCountDownStart=100 and releases spawning.
- States 1/2/3 block WaveDirector countdown; sun is blocked until state 3.
- 1-1 waves are the four points-budget waves [1,1,1,2] = 5 zombies.
- First play uses waves.firstCountdown; restart uses firstCountdownReplay:
  1-1 1800/1800, 1-2 5000/1800, 1-3..1-10 1800/1800.

## Shovel tutorial (1-5)

presentation.shovelTutorial is optional per level and data-driven:
  hideSeedBank: true
  introArt: shovel_tutorial_dave_1_5.png  (full 800x600 local reference frame)
  shovelArt: shovel_tutorial_1_5.png      (full 800x600 local reference frame)
  hintText: "Click on the shovel to pick it up!"

BattleScene stages: Dave -> Shovel -> Done.
- Dave: full-screen intro art; seed bank is hidden; click advances.
- Shovel: full-screen shovel hint; seed bank is hidden; clicking the
  ShovelRect (610,0,70,72) picks up the shovel and restores the bank.
- Done: normal HUD, cards and shovel bank; shovel mode is selected.
The world does not step while the tutorial overlay is active.
The self-test covers hidden bank, both stages, shovel pick-up, and shovel
removing a spawned plant. --self-test-skip-next keeps 1-5 on 1-5.

## 1-6 .. 1-10

All levels are JSON + local assets only; no level-id code branches.
- 1-1..1-7 seedBank.mode=locked: fixed auto-filled cards.
- 1-6: 5 cards; 10 waves; background1 offset -220; placeholder victory_1_6_todo;
  reward SNOW_PEA; next 1-7.
- 1-7: 6 cards; 20 waves; placeholder victory_1_7_todo; reward CHOMPER; next 1-8.
- 1-8: seedBank.mode=chooser, pool 7, required 6; 10 waves; placeholder
  victory_1_8_todo; reward REPEATER; next 1-9 (also chooser);
  allowedZombies excludes POLE_VAULTING_ZOMBIE.
- 1-9: chooser pool 8, required 6; 20 waves; placeholder victory_1_9_todo;
  reward TODO; next 1-10 (also chooser).
- 1-10: chooser pool 8, required 6; 20 waves; placeholder victory_1_10_todo; reward TODO;
  nextLevel 2-1 stays in JSON but 2-1 is not implemented/tested.
- 1-5 reward is POTATO_MINE (matches the 1-6 seedBank progression).
- 1-8..1-10 use Choose Your Plants; 1-6..1-10 showShovel true, no Dave/shovel
  tutorial.
- Self-test transitions 1-6->1-7->1-8->1-9->1-10; 1-5 and 1-10 use
  --self-test-skip-next; no 1-6/2-1 start from those tests.

## Choose Your Plants (1-8+)

- World.InitializeSeedBank leaves a chooser level empty; BattleScene reads
  Plan.CardSelection/ChooserRequired/ChooserPoolSeedIndices (from
  seedBank.mode=chooser). No level-id branches.
- StartLevel automatically enters SeedChooser for any chooser plan. The panel
  shows CHOOSE YOUR PLANTS!, the pool packets, the 10-slot bank, LET'S ROCK
  (enabled only at required count) and RANDOM.
- Clicking a pool packet appends it to selection order; clicking a selected
  packet removes it; when full, adding another drops the oldest. Required=6,
  pool=7/8 for 1-8..1-10.
- LET'S ROCK is blocked below 6 with an explicit hint. On start, the selected
  order becomes card slot order 0..5; World receives them via StartLevel(chosen).
- Restart/next-level for chooser plans reopens the chooser. --demo=chooser shows
  the empty screen; --demo=chooser-selected shows six selected; board/win demos
  auto-pick the first six pool cards.
- Self-test covers display/pool/assets, empty start, <6 block, six selection,
  cap at six, LET'S ROCK, count and card order.

## Plan/Definition fields consumed

- seedBank.mode/seeds/capacity -> World.InitializeSeedBank/HUD.
- ui.cardPackets -> packet overrides; otherwise packet_<seedid>.png; missing
  packets use a colored local fallback card.
- ui.label/labelArt/labelArtMeter -> level label.
- presentation.background/backgroundOffsetX/Y -> background.
- presentation.sodRows[] -> sod rows (1-1).
- presentation.hintBand -> hint band/hint center (1-1/1-5).
- presentation.showShovel -> shovel bank (610,0,70,72).
- presentation.shovelTutorial -> 1-5 Dave/shovel stages above.
- presentation.flagMeter -> always/auto/never.
- presentation.victoryArt/gameOverArt -> win/lose screens.
- music.track/loopOffsetSeconds/volumeDb -> BGM.
- nextLevel -> next level on victory.
- waves budgets -> WaveBudgetComposer; row weights/RNG as WAVE_SYSTEM.

## Plant / zombie presentation

The battle_all bundle is integrated. BattleAssets resolves the primary root in
this order: explicit --asset-root, PVZ_BATTLE_ALL_ROOT, PVZ_BATTLE_ASSET_ROOT,
default battle_all, then battle_1_1. Missing images/fonts/sounds and
sounds/bgm/*.ogg fall back to battle_1_1. The classic reanim root stays the
source for Sun/LawnMower; plant/zombie actors use BattleAssets.BundleReanim.

Plants (manifest seedId -> reanim/body/head/attach):
- PEASHOOTER -> PeaShooterSingle; REPEATER -> PeaShooter (not the old Single
  alias); SUNFLOWER/WALL_NUT/CHERRY_BOMB/POTATO_MINE/SNOW_PEA/CHOMPER use their
  own definitions. Head plants use the manifest attach track (anim_stem).
- Card packets use battle_all/images/packet_<plantid>.png (8 actual cards).
- PotatoMine plays anim_rise on placement then anim_armed after simulation
  State 1. Chomper switches idle/bite/chew from simulation State. Shooters play
  anim_shooting on the head and return to anim_head_idle.

Zombies (manifest zombieId -> reanim/animation/tracks):
- normal: hiddenTracks hides the 12 standard accessories.
- Cone: body=Zombie, anim_cone visible; Bucket: anim_bucket visible.
- Flag: Zombie_flaghand visible + Zombie_FlagPole companion attached to
  Zombie_flaghand (basePose 0, drawn behind); manifest flagCompanion field.
- Pole: separate Zombie_polevaulter; walk uses anim_run (manifest walk fallback),
  vault uses anim_jump.
- 1-8's allowedZombies JSON intentionally has no pole vaulter.

The contract is docs/BATTLE_ASSET_MANIFEST.md and
src/Presentation/Battle/BattleAssetManifest.cs. Self-tests load all 8 plant
reanims, 8 card packets, all 6 zombie reanims, the flag companion/pole, and
check the rise/armed, idle/bite, shooting and run/jump animations.

## Verification

- dotnet build: 0 warnings / 0 errors.
- dotnet test: 150 passed / 0 failed.
- 1-1 63/63; 1-2 53/53; 1-3 52/52; 1-4 53/53.
- 1-5 56/56 (Dave hidden bank, shovel stage/pickup/remove, skip 1-6).
- 1-6 53/53; 1-7 53/53.
- 1-8 67/67; 1-9 67/67 (chooser checks + card order).
- 1-10 66/66 (chooser checks, skip 2-1).
- Bundle checks: 8 plant reanims, 8 packets, 6 zombie reanims, flag companion,
  pole definition, normal's 12 hidden accessories, and rise/armed, idle/bite,
  shooting, run/jump, cone/bucket tracks all load.
- --audio-test: 23 streams, warnings=0, BGM loaded/loop/offset 50.050635/-6dB.
- Win/failure art: 1-1 vs en_15, 1-2 vs en_17, lose vs en_23 -> pixel diff 0.0/0.
- Screenshots: battle_1_1_start/planted/battle/finalwave/cooldown/pause/win/lose;
  battle_1_2/finalwave/win/lose; battle_1_3; battle_1_4_start/battle/win;
  battle_1_5_dave/shovel/start/battle/win; battle_1_6..battle_1_10 and
  battle_1_6_win..battle_1_10_win; battle_1_10_showcase;
  battle_1_8_chooser, battle_1_8_chooser_selected and
  battle_1_9/1_10_chooser_selected.

## Known gaps / TODO

- Reward/victory art for 1-4..1-10 is a local placeholder (victory_1_x_todo.png);
  reward.text marks the TODO. 1-9/1-10 rewards are still TODO. No original
  reward assets are committed.
- Zombie_FlagPole currently has no named animations in the bundle; the loader
  adds anim_all and the companion uses the first/anim_all animation. The
  manifest's Zombie_flag name is therefore a semantic label, not a playable
  animation.
- CherryBomb is still particle-only on explosion; the entity is removed before
  its anim_explode can be shown.
- 1-5 Dave art uses the full local en_32/en_31 reference frames; the second
  "But you can just call me Crazy Dave." line is not a separate frame.
- 1-6..1-10 have no intro dialogue/hint band; their seed bank is always shown.
- 1-10 NextLevel 2-1 is retained in JSON; 2-1 is not implemented/tested.
- 1-3 has no victoryArt; its fallback win restarts 1-3 (no 1-4).
- Tutorial hint copy remains UI text; JSON tutorial text is empty.
- ALMANAC/SHOP/Main Menu remain placeholders.
- Choose Your Plants uses the retained local UI; ALMANAC/SHOP buttons show
  placeholder hints. The chooser applies to any seedBank.mode=chooser plan
  (1-8..5-10 data), not only the screenshot levels.
- Level-specific hardcodes in BattleScene: none. Remaining constants are generic
  UI geometry, demo arrangement seed/zombie ids (REPEATER/TALL_NUT and the
  showcase zombie ids), packet filename convention, and audio fade/fallback.
