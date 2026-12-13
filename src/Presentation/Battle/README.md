# Battle scene (1-1 tutorial + 1-2 chooser/battle)

Playable presentation scene driven by the headless World simulation.

## Run

Interactive (logical 800x600; project window override 1600x1200):
  godot --path . res://src/Scenes/BattleScene.tscn
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --skip-chooser

Level 2 starts in the Choose Your Plants screen; LET'S ROCK enters the battle.
--skip-chooser and --demo=battle/win bypass the chooser for tests/screenshots.

Deterministic 800x600 screenshots:
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=planted --screenshot=D:\tmp\battle_1_1_planted.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=battle  --screenshot=D:\tmp\battle_1_1.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=finalwave --screenshot=D:\tmp\battle_1_1_finalwave.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=cooldown --screenshot=D:\tmp\battle_1_1_cooldown.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=pause   --screenshot=D:\tmp\battle_1_1_pause.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=win     --screenshot=D:\tmp\battle_1_1_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=lose    --screenshot=D:\tmp\battle_1_1_lose.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=battle --screenshot=D:\tmp\battle_1_2.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=chooser --screenshot=D:\tmp\battle_1_2_chooser.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=win --screenshot=D:\tmp\battle_1_2_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --audio-test

Scene arguments: --screenshot, --demo=planted|battle|finalwave|chooser|cooldown|pause|win|lose,
--self-test, --seed, --level, --asset-root, --show-shovel, --auto-collect, --mute,
--audio-test, --skip-chooser, --keep-open. Use -- before scene arguments.

## Controls

- Battle: left click seed packet / lawn / sun / Menu; right click cancel; Esc pause;
  R restart; S dev shovel; 1..9 card slot.
- Chooser: click a plant cell to add/remove it from the seed bank; click a bank
  packet to remove; LET'S ROCK! (or Space/Enter) starts when the required count
  is selected; RANDOM (or R) randomizes the order; ALMANAC/SHOP show a placeholder hint.

## Assets

The scene reads local assets from res://assets_local/generated/battle_1_1
(Git-ignored) by default. Override with --asset-root or PVZ_BATTLE_ASSET_ROOT;
res://, user:// and absolute paths are accepted.

Layout:
- images/: backgrounds/sod, SeedBank, packets (pea/sunflower), level labels,
  FlagMeter*, menu_button, pause_panel, gameover_panel, victory_1_1,
  victory_1_2, SeedChooser_Background/Button/Button2, seed_chooser_background
  (full en_18 backdrop), seed_chooser_title, Sun1..3.
- fonts/: AssetForge BMFonts (DwarvenTodcraft18/24, BrianneTod32) with
  standard baseline yoffsets (offsetY - ascent).
- reanim/: manifest + JSON + textures for PeaShooterSingle, SunFlower,
  Wallnut, Zombie, Sun and LawnMower.
- sounds/: 23 EN Ogg effects used by BattleSoundBank. BGM is excluded: the
  original daytime music is mainmusic.mo3, not loadable as an AudioStream.

Original art never enters tracked paths. The local bundle is generated from
the user's own EN 1.0.0.1051 unpacked tree plus reference-frame crops.

## Implemented

- 100 Hz SimClock -> World.Step; 60 fps with previous/current tick interpolation.
- 1-1: PlayableRows=[2], background1unsodded crop x=220, sod at (19,265), one mower.
- 1-2: seed chooser -> battle with the chosen card order; 5 rows,
  background1.jpg full lawn, 5 mowers, PeaShooter + Sunflower, 50 sun,
  6 waves (first 5000) from the existing LevelDef.
- Choose Your Plants: en_18 full backdrop + empty SeedChooser panel, title,
  5-column plant grid (available plants only), selected bank at the top
  (also the order used for seed slots), RANDOM/LET'S ROCK, ALMANAC/SHOP
  text buttons, 2-plant requirement; Space/Enter start, R random.
- 1-2 victory uses the exact en_17 Cherry Bomb reward screen; NEXT LEVEL
  enters the 1-3 direct-battle placeholder (cards PeaShooter/Sunflower/
  CherryBomb, 8 waves) until 1-3 content is implemented.
- 1-1 victory/pause use the exact en_15 reward / en_05 tombstone panel;
  failure uses the en_05 tombstone composite (no original game-over frame).
- Reanim entities: PeaShooter body+head, Sunflower/WallNut idle, Zombie
  walk/eat/death, Sun.reanim, LawnMower.reanim, pea projectile.
- HUD: seed bank, per-plant packets, sun counter, Menu, level labels, mixed-case
  BrianneTod hint, cooldown mask, selected outline, FlagMeter after wave 1.
- Audio: BattleSoundBank loads 23 Oggs and plays through 16 voices; cues for
  plant/shoot/hit/zombie/sun/mower/wave/win/lose/card/shovel/pause/UI.
- Self-tests: 1-1 13 checks, 1-2 21 checks including the chooser flow,
  selected order, battle, restart, row-4 planting and NEXT LEVEL placeholder.

## Verification

- --self-test (1-1): 13/13 pass.
- --level=2 --self-test: 21/21 pass (chooser shown, default selection,
  deselect, blocked start, random, chosen order [sunflower, peashooter],
  battle cards, five rows, 50 sun, five mowers, sunflower planting,
  unaffordable peashooter, restart, row-4 planting, 1-3 placeholder).
- --audio-test: 23 streams loaded, live voices playing, 0 warnings.
- --demo=win (1-1) phase=Won tick=4613; --level=2 --demo=win phase=Won tick=11315.
- en_15 (1-1 win) and en_17 (1-2 win) are drawn 1:1; expected pixel diff 0.
- Pause panel alpha>250 is pixel-identical to en_05; FlagMeter frame is within
  1 px of en_14 and its green rows match 587..589.
- Font baseline: BitmapFont centers actual ink bounds, not the line box.

## Known gaps / differences

- The chooser shows only the plants unlocked for 1-2 (PeaShooter/Sunflower),
  so the grid is sparse; en_18 (advanced save) shows the full 8-column roster.
  The task asked for a 5-column grid; en_18 actually measures 8 columns, so the
  grid density is a deliberate simplification.
- ALMANAC/SHOP are visible from the en_18 backdrop and show a placeholder hint;
  no almanac/shop screens. The chooser Menu is a hint only.
- 1-3 is a direct-battle placeholder; no 1-3 chooser/content/art yet.
- 1-2 victory uses en_17; 1-2 failure uses the generic game-over panel.
- FlagMeter progress is wave-based; the original may use health/level progress.
- BGM is out of scope (.mo3).
- Packet/menu/label/FlagMeter/chooser/victory are local reference crops.
- Plant/zombie draw offsets are presentation constants.
- Shovel bank intentionally hidden on 1-1.
