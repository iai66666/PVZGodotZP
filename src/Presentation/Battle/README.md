# Battle scene (1-1 tutorial, 1-2 / 1-3 direct)

Playable presentation scene driven by the headless World simulation.

## Run

Interactive (logical 800x600; project window override 1600x1200):
  godot --path . res://src/Scenes/BattleScene.tscn
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=3

1-2 and 1-3 start directly with their level's cards auto-filled. There is no
Choose Your Plants screen on 1-1/1-2/1-3; the chooser implementation is
retained for later levels (5-1+) and is only reachable through the developer
--demo=chooser flag.

Deterministic 800x600 screenshots:
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=start --screenshot=D:\tmp\battle_1_1_start.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=planted --screenshot=D:\tmp\battle_1_1_planted.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=battle  --screenshot=D:\tmp\battle_1_1.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=finalwave --screenshot=D:\tmp\battle_1_1_finalwave.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=cooldown --screenshot=D:\tmp\battle_1_1_cooldown.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=pause   --screenshot=D:\tmp\battle_1_1_pause.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=win     --screenshot=D:\tmp\battle_1_1_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=lose    --screenshot=D:\tmp\battle_1_1_lose.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=battle --screenshot=D:\tmp\battle_1_2.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=finalwave --screenshot=D:\tmp\battle_1_2_finalwave.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=win --screenshot=D:\tmp\battle_1_2_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=lose --screenshot=D:\tmp\battle_1_2_lose.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=3 --demo=battle --screenshot=D:\tmp\battle_1_3.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=3 --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --audio-test

Scene arguments: --screenshot, --demo=start|planted|battle|finalwave|cooldown|
pause|win|lose|chooser, --self-test, --seed, --level, --asset-root,
--show-shovel, --auto-collect, --mute, --audio-test, --keep-open.
Use -- before scene arguments.

## Controls

- Battle: left click seed packet / lawn / sun / Menu; right click cancel; Esc pause;
  R restart; S dev shovel; 1..9 card slot.
- 1-1..1-3 do not show a shovel slot. The measured 1-5 ShovelBank slot is
  (610,0,70,72); the slot constant is reserved, but 1-4..1-10 are not implemented.
- The retained chooser (future 5-1+): click plant cells, click bank packets to
  remove, LET'S ROCK / Space / Enter, RANDOM / R. It is not part of 1-1..1-3.

## Assets

The scene reads local assets from res://assets_local/generated/battle_1_1
(Git-ignored) by default. Override with --asset-root or PVZ_BATTLE_ASSET_ROOT;
res://, user:// and absolute paths are accepted.

- images/: backgrounds/sod, SeedBank, packets (pea/sunflower/cherry), level
  labels, FlagMeter*, menu_button, pause_panel, gameover_1_2 (full en_23),
  gameover_panel_en23/gameover_mainmenu_en23 (unused fallback crops),
  victory_1_1, victory_1_2, SeedChooser_* / seed_chooser_* (retained future
  chooser), Sun1..3.
- fonts/: AssetForge BMFonts (DwarvenTodcraft18/24, BrianneTod32) with standard
  baseline yoffsets (offsetY - ascent). BitmapFont centers actual ink bounds.
- reanim/: manifest + JSON + textures for PeaShooterSingle, SunFlower,
  Wallnut, Zombie, Sun and LawnMower.
- sounds/: 23 EN Ogg effects plus sounds/bgm/mainmusic.ogg (189.775 s,
  44.1k stereo, -21.8 LUFS; optional hi-hat layer not used).
- Original art/audio never enters tracked paths.

## Implemented

- 100 Hz SimClock -> World.Step; 60 fps with previous/current interpolation.
- 1-1 tutorial: five authored zombie spawns at absolute ticks 50 / 600 / 1450 /
  2700 / 2850 (t=0.5/6/14.5/27/28.5 s), one row (row 2), x≈780-800, normal
  zombies, no flags. Implemented as five explicit wave slots (WaveCount=5);
  wave sirens are suppressed for this tutorial and the FlagMeter advances per
  spawn. No invulnerability is forced: a no-defense simulation reaches Lost.
  150 sun, one card; victory enters 1-2 directly.
- 1-2: direct battle, two auto-filled cards (PeaShooter, Sunflower), 5 rows,
  five mowers, 50 sun, six explicit waves (first 5000, normal interval 2700,
  final wave after 3000: four normal + one flag zombie = 5). Victory uses the
  exact en_17 Cherry Bomb reward; NEXT LEVEL enters 1-3 directly. Failure uses
  the full en_23 screen.
- 1-3: direct battle, three auto-filled cards (PeaShooter, Sunflower, Cherry
  Bomb), five rows, 50 sun; no chooser. No 1-4 content; victory restarts 1-3.
- FlagMeter: wave/level progress, not health/kills. Head travels right-to-left;
  green fill grows from the head's right edge to the right end; the final flag
  wave is full with the brain flag above the head. 1-1 shows the meter from
  level start (empty head at right); 1-2 shows it after the first wave. The
  1-2 final wave has 5 zombies alive and the bar is already full+flag.
- Failure: full en_23 game-over screen; Try Again rect (255,345,275,45),
  Main Menu rect (700,0,95,28). Main Menu is a scene-reload placeholder because
  this slice has no main-menu scene.
- 1-3 seed packets use the real Cherry Bomb packet cropped from the 1-3 board.
- BGM: AudioStreamOggVorbis.LoadFromFile on the local mainmusic.ogg only;
  Loop=true, LoopOffset=50.050635, base target -6 dB, fade-in 1.0 s, fade-out
  0.8 s on win/lose, pause via StreamPaused, resume on unpause. Missing BGM is a
  safe no-op (game continues). 1-1/1-2/1-3 all use the day theme.
- Reanim entities, HUD, audio effects, self-tests as before.

## Verification

- dotnet build: 0 warnings / 0 errors.
- dotnet test: 112 passed / 0 failed.
- --self-test (1-1): 17/17 (five-zombie sequence, no-defense reaches Lost,
  BGM loaded/loop offset, card/plant/sun/pause/shovel/restart, lose restarts
  1-1, victory enters 1-2).
- --level=2 --self-test: 17/17 (direct battle, two cards, 5 rows, 50 sun,
  five mowers, sunflower planting, unaffordable pea, restart, row-4 planting,
  victory enters 1-3 with three auto cards).
- --level=3 --self-test: 8/8 (direct, three auto cards, 5 rows, 50 sun,
  five mowers, BGM).
- --audio-test: 23 streams, 5 active SFX voices, 0 warnings; BGM loaded,
  looping, LoopOffset=50.050635, target -6 dB, bgmOk=true.
- 1-1 win vs en_15: mean/max pixel diff 0.0/0.
- 1-2 win vs en_17: mean/max pixel diff 0.0/0.
- 1-1 and 1-2 lose vs en_23: mean/max pixel diff 0.0/0 (full en_23 screen).
- FlagMeter: 1-1 start empty/head-right, 1-1 mid, 1-1 final full/head-left,
  1-2 final full+flag with 5 zombies alive.
- 1-1 first spawn at tick 50; five spawns total; no-defense outcome Lost.

## Known gaps / differences

- 1-1 is implemented as five explicit wave slots at the exact spawn ticks, not a
  single WaveDirector wave. Sirens are suppressed and the meter steps per spawn;
  if literal one-contiguous-wave semantics are required, a follow-up director
  mode is needed.
- 1-2's authored wave counts are 1/1/1/2/2/5 (last = four normal + flag); the
  exact original per-wave roster beyond the final five is not modelled.
- 1-3 uses the generic generated waves (8) for its direct battle; no 1-3 reward
  art or label crop (font fallback); victory restarts 1-3.
- 1-1 failure shows the en_23 (1-2) reference screen as instructed; the normal
  1-1 tutorial can now fail (five zombies, one mower).
- 1-4..1-10 are not implemented. The 1-5 ShovelBank slot is reserved at
  (610,0,70,72); 1-1..1-3 explicitly draw no shovel.
- Choose Your Plants is retained but not wired to early levels; en_18 is a
  later-level reference and is not used as a 1-2 screen.
- ALMANAC/SHOP/Main Menu screens are placeholders; Main Menu reloads the scene.
- The original daytime music is a .mo3; the local converted mainmusic.ogg is
  used. The optional hi-hat layer is not used.
- Packet/menu/label/FlagMeter/failure/victory are local reference crops.
