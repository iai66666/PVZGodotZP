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
- 1-1 visual start: startingSun=150, presentation.seedBankSlots=1 (one packet
  slot/shadow, no shovel, no chooser); waves/tutorial content unchanged.
  readySetPlantSound=false (source: 1-1 has no Ready Set Plant banner/voice).
  Packet shadow is offset +5/+8; one mower idles with mAnimRate=0 (view
  AutoAdvance=false), scale0.85, cached y+19; picked packets have no bright ring.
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

## 2-1 night

- JSON: terrain="night"; background2.jpg + backgroundOffsetX=-220; no extra
  opaque dark overlay; World.IsNightLevel/SkySunEnabled=false and
  SkySunCountdown=0 (no sky sun).
- 4 graves from Plan.Graves/World.Graves (columns6/7/8 = 1/1/2); the 5x4
  Tombstones.jpg atlas is alpha-composited locally with Tombstones_.png, mound
  art comes from Tombstone_mounds.png, and a shadow is drawn under each grave at
  cell X/Y. Night_grave_graphic.png remains the fallback.
- SeedBank is chooser required6/pool9; Puff card is cost0.
- PuffShroom uses Puffshroom reanim; anim_sleep for sleeping day plants (2-1 is
  night so awake); ProjectilePuff loads Puff.reanim anim_puff 6..14.
- Newspaper uses Zombie_paper; ShieldBroken plays newspaper_rip + paper particles,
  hides Zombie_paper_paper, plays anim_gasp, then anim_walk_nopaper /
  anim_eat_nopaper. MADDENING duration is presentation-owned (40 ticks now;
  evidence not given).
- BGM selects by Plan music.track: nightmusic -> bgm_layers_night
  (melody/drums, loopOffset 0), mainmusic -> bgm_layers
  (melody/drums/hihats, 50.050635). Dynamic burst still uses the layer state
  machine; night has no hihats layer.
- Puff range 9 reanim units remains a boundary.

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

## Fidelity v2 (evidence: work/pvz_research/evidence/presentation.md)

Sfx (evidence §1, IDs from 0x69EC00 registration table):
- sun=SOUND_POINTS 46 (points.ogg); coin=SOUND_COIN 93 (coin.ogg);
  shooters=SOUND_THROW 61/62 (throw.ogg/throw2.ogg); puff=89 (puff.ogg);
  chomp=28/29 (chomp.ogg/chomp2.ogg); scream=163 (scream.ogg);
  losemusic=41; pause=43. Cues carry SoundIds; self-test asserts them.

Zombie speed (PickRandomSpeed @ 0x524A70):
- SpawnZombie keeps original generation order: x (wave director) then speed.
- normal/cone/bucket speed 0.23..0.37; <0.3 -> AnimTicksPerFrame 12, else 15.
- flag fixed 0.45; pole 0.66..0.68; self-test covers each type.
- UpdateWalking @0x52AA40 / Animate @0x52BCA0: simulation carries
  AnimCounter/AnimTicksPerFrame/AnimFrames/Frame/PrevFrame.
- ZombieGaitAnimator reads the real Zombie.json _ground frames 44..90
  (x -9.8..40.0, net 49.8) and advances visual mX by the track delta; planted
  windows 61..66 / 84..90 return zero delta (feet planted, body still).
  The view seeks the reanim walk phase from the same cursor; no fixed per-frame
  pixel. Chilled halves the gait rate.
- self-test: _ground loads, planted window delta 0, non-planted track delta,
  and two speeds produce different trajectories. --demo=gait renders the
  actual reanim frames 44/50/58/61/66/70/84/90 from 1-1.

HUD (GetSeedPacketPositionX @0x41C210, GetSeedBankExtraWidth @0x41C290,
SeedBank::Draw @0x489630 -> SeedPacket::Draw @0x488220):
- presentation.seedBankSlots (data, no level-id branch):
  1 slot (1-1): first frame 96, frame72x70, art50x70; packet shadow +5/+8;
  2/3 slots: first frame 96/pitch75 (1-2/1-3 still use 3-frame layout);
  3 slots: first frame 96, pitch75, frame72x70, art50x70 (first center132);
  6 slots: 2-1 area60..455, measured packet x95/pitch59/frame59x70/art50x70,
  shovel460x70x60;
  10 slots: first79/pitch51/frame50x70, extra width153, shovel610x70x72.
  4/5-slot legacy keeps x85/pitch59/frame50 (1-4..1-6); 1-5 shovel610.
- every visible slot gets a frame shadow; active packet art is 50x70 at the
  frame left; hit rect is the frame, packet/cooldown uses the art rect.
- n<=6 extra0; 7/8/9/10 extra60/76/112/153.
- sun counter center (34,78), centered via BitmapFont.Measure/StringWidth;
  red flash only after a failed purchase (counter%20<10), never while idle.
- CONTINUUMBOLD14 is not in the generated font bundle; DwarvenTodcraft24 is the
  fallback. Original SeedBank::Draw address is still a boundary.

Game over (CutScene::UpdateZombiesWon @ 0x43C410, constants @ 0x64FE50):
- GameOverCutscene: text immediately; chomp 5100/5600; scream 6000;
  shake 7000/8000; GameOver+losemusic 11000. 100 Hz timing.
- The adventure GameOverDialog keeps empty text; the cutscene line
  "ZOMBIE ATE YOUR BRAINS!" is shown before the Game Over art.
- --demo=lose fast-forwards to the Game Over art for screenshots; self-test
  asserts each timing threshold.

Pause (screenshot en_05; GOTY LawnApp::DoPauseDialog):
- full-screen dark layer is on the modal layer above entities/HUD/sun; the
  pause tombstone is drawn on top. No menu-shaped hole/bright ring is drawn.
- pause panel keeps the Music/Sound FX sliders and Resume/Restart. Exact
  original alpha/draw-order remains a boundary.

Music (audio-music-layers/bgm_layers.json, 100 Hz):
- three players melody/drums/hihats loaded from sounds/bgm_layers/*.ogg,
  same loop offset; OFF/STARTING/ON/FINISHING state machine.
- >=10 on-screen zombies or huge-wave 400 ticks starts; START 400, hihat
  linear 4 s, drums queue 100 and hard-cut at next 32-row mark, ON min 800,
  <4 finishes over 800, drum fade 50. Pause freezes the burst.
- audio-test reports bgmLayers=melody+drums+hihats; original
  UpdateMusicBurst address is not located, so this is explicitly GOTY-crossed
  behavior with the original track/mark data, not an original address claim.

## Plan/Definition fields consumed

- seedBank.mode/seeds/capacity -> World.InitializeSeedBank/HUD.
- presentation.seedBankSlots -> 1/2/3/6/10-slot HUD frame/art/shovel layout.
- presentation.readySetPlantSound -> 1-1 false removes the erroneous start cue;
  other levels default true.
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

The battle presentation uses the single startup_slice root:
--asset-root, then PVZ_STARTUP_ASSET_ROOT, then
res://assets_local/generated/startup_slice. There is no battle_1_1/battle_all
fallback: missing images/fonts/sounds/BGM/reanim definitions warn and fail the
startup/battle self-tests. Sun/LawnMower and all plant/zombie actors load from
the same root; MenuAssets also points at startup_slice. 2-1/night is paused in
this package and will get a separate root later.

Plants (manifest seedId -> reanim/body/head/attach):
- PEASHOOTER -> PeaShooterSingle; REPEATER -> PeaShooter (not the old Single
  alias); SUNFLOWER/WALL_NUT/CHERRY_BOMB/POTATO_MINE/SNOW_PEA/CHOMPER use their
  own definitions. Head plants use the manifest attach track (anim_stem).
- Card packets use startup_slice/images/packet_<plantid>.png.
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
src/Presentation/Battle/BattleAssetManifest.cs. Self-tests load all 9 plant
reanims, 9 card packets, all 7 zombie reanims, the flag companion/pole, and
check the rise/armed, idle/bite, shooting and run/jump animations.

## Verification

- dotnet build: 0 warnings / 0 errors.
- dotnet test: 154 passed / 0 failed.
- 1-1 95/95 (headless); 1-2 73/73; 1-3 72/72; 1-4 73/73.
- 1-5 76/76 (Dave hidden bank, shovel stage/pickup/remove, skip 1-6).
- 1-6 73/73; 1-7 73/73.
- 1-8 88/88; 1-9 88/88 (chooser checks + card order + hidden overlay).
- 1-10 87/87 (chooser checks, skip 2-1).
- 2-1 90/90 (chooser + night world/graves + Puff 0 cost + Newspaper 270+150
  shield break); graves consume RNG before
  WaveDirector, so the exact composer cross-check is skipped.
- Bundle checks: 9 plant reanims, 9 packets, 7 zombie reanims (incl. Puffshroom/
  Zombie_paper), background2/Tombstones alpha atlas/Night_grave_graphic,
  newspaper gasp/no-paper paper animations, Puff anim_puff, flag companion, pole,
  normal's 12 hidden accessories, and rise/armed, idle/bite, shooting,
  run/jump, cone/bucket tracks all load.
- --audio-test: 29 streams, warnings=0, BGM loop/offset 50.050635/-6dB,
  bgmLayers=melody+drums+hihats, bgmOk=True.
- Win/failure art: 1-1 vs en_15, 1-2 vs en_17, lose vs en_23 -> pixel diff 0.0/0.
- Screenshots: battle_1_1_start/planted/battle/finalwave/cooldown/pause/win/lose;
  battle_1_2/finalwave/win/lose; battle_1_3; battle_1_4_start/battle/win;
  battle_1_5_dave/shovel/start/battle/win; battle_1_6..battle_1_10 and
  battle_1_6_win..battle_1_10_win; battle_1_10_showcase;
  battle_1_1_pause, battle_1_1_lose, battle_1_2, battle_1_8;
  battle_1_1_gait (anim_walk frames 44/50/58/61/66/70/84/90);
  battle_2_1_chooser, battle_2_1_start, battle_2_1, battle_2_1_night,
  battle_2_1_win;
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
- CONTINUUMBOLD14 is not in the generated bundle; the sun counter currently uses
  DwarvenTodcraft24 at (34,78) and StringWidth centering. Original SeedBank::Draw
  address remains a boundary.
- Pause alpha/draw order is still a boundary; the implementation guarantees a
  full-screen modal dim above entities/HUD and no menu-shaped bright ring.
- Music uses bgm_layers track data + original loop/SetupVolume evidence, but the
  burst state machine is GOTY-crossed (original UpdateMusicBurst address not
  located); 32-row marks are approximated at 2.084 s.
- Zombie gait uses the real _ground track and planted windows; reanim units to
  final pixels still has a scale boundary. Backwards walking is supported by
  the direction math but no current zombie walks backwards.
- Game over CutScene constants/addresses are used for timing; indirect sound
  call sites remain a boundary. Adventure GameOverDialog text stays empty.
- Sfx IDs are exact from the registration table; some coin/puff/scream call
  sites are indirect and remain marked as boundaries in the evidence report.
- 1-5 Dave art uses the full local en_32/en_31 reference frames; the second
  "But you can just call me Crazy Dave." line is not a separate frame.
- 1-6..1-10 have no intro dialogue/hint band; their seed bank is always shown.
- 1-10 NextLevel 2-1 is retained in JSON; 2-1 is implemented/tested, 2-2+ not.
- 2-1 victory art is victory_2_1_todo.png (SUN_SHROOM reward text); replace when
  the original reward frame exists.
- Puff attack range 9 reanim units is not converted; MADDENING duration is a
  presentation choice (40 ticks); Tombstones atlas is locally alpha-composited.
- 1-3 has no victoryArt; its fallback win restarts 1-3 (no 1-4).
- Tutorial hint copy remains UI text; JSON tutorial text is empty.
- ALMANAC/SHOP/Main Menu remain placeholders.
- Choose Your Plants uses the retained local UI; ALMANAC/SHOP buttons show
  placeholder hints. The chooser applies to any seedBank.mode=chooser plan
  (1-8..5-10 data), not only the screenshot levels.
- Level-specific hardcodes in BattleScene: none. Remaining constants are generic
  UI geometry, demo arrangement seed/zombie ids (REPEATER/TALL_NUT and the
  showcase zombie ids), packet filename convention, and audio fade/fallback.
