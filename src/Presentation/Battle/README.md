# Battle scene (1-1 tutorial + 1-2 battle)

Playable presentation scene driven by the headless World simulation.

## Run

Interactive (logical 800x600; project window override 1600x1200):
  godot --path . res://src/Scenes/BattleScene.tscn
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2

Deterministic 800x600 screenshots:
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=planted --screenshot=D:\tmp\battle_1_1_planted.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=battle  --screenshot=D:\tmp\battle_1_1.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=finalwave --screenshot=D:\tmp\battle_1_1_finalwave.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=cooldown --screenshot=D:\tmp\battle_1_1_cooldown.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=pause   --screenshot=D:\tmp\battle_1_1_pause.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=win     --screenshot=D:\tmp\battle_1_1_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=lose    --screenshot=D:\tmp\battle_1_1_lose.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=battle --screenshot=D:\tmp\battle_1_2.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --audio-test

Scene arguments: --screenshot, --demo=planted|battle|finalwave|cooldown|pause|win|lose,
--self-test, --seed, --level, --asset-root, --show-shovel, --auto-collect,
--mute, --audio-test, --keep-open. Use -- before scene arguments.

## Controls

- Left click seed packet: select / deselect.
- Left click lawn cell: plant selected packet (1-1 row 2 only; 1-2 rows 0..4).
- Left click sun: collect +25.
- Left click Menu: pause / resume.
- Right click: cancel current packet selection.
- Esc: pause / resume. R: restart level. S: dev shovel mode.
- 1..9: select card slot.

## Assets

The scene reads local assets from res://assets_local/generated/battle_1_1
(Git-ignored) by default. Override with --asset-root or PVZ_BATTLE_ASSET_ROOT;
res://, user:// and absolute paths are accepted.

Layout:
- images/: background1unsodded / background1, sod1row_masked, SeedBank,
  ProjectilePea, plantshadow, menu_button, packets (pea/sunflower, 1-1/1-2),
  level labels (no-meter / meter), FlagMeter*, pause_panel, gameover_panel,
  victory_1_1, button slices, Sun1..3.
- fonts/: AssetForge BMFonts (DwarvenTodcraft18/24, BrianneTod32) with
  standard baseline yoffsets (offsetY - ascent).
- reanim/: manifest + JSON + textures for PeaShooterSingle, SunFlower,
  Wallnut, Zombie, Sun and LawnMower. The manifest maps PeaShooter to
  PeaShooterSingle.json.
- sounds/: 23 EN Ogg effects used by BattleSoundBank. BGM is excluded: the
  original daytime music is mainmusic.mo3, not loadable as an AudioStream.

Original art never enters tracked paths. The local bundle is generated from
the user's own EN 1.0.0.1051 unpacked tree plus small reference-frame crops.

## Implemented

- 100 Hz SimClock -> World.Step; 60 fps with previous/current tick interpolation.
- 1-1: PlayableRows=[2], background1unsodded cropped at x=220, sod at
  (19,265), one mower on row 2.
- 1-2 direct battle: 5 rows, background1.jpg full lawn (x=220), 5 mowers,
  PeaShooter + Sunflower packets, 50 sun, 6 waves, first wave 5000.
- Reanim entities: PeaShooter body+head, Sunflower/WallNut idle, Zombie
  walk/eat/death, Sun.reanim, LawnMower.reanim, pea projectile.
- HUD: SeedBank, per-plant packets, sun counter, Menu, level label, mixed-case
  BrianneTod hint, cooldown mask, selected outline, hover cell.
- FlagMeter after the first wave: original frame/green row, zombie head,
  brain flag, LEVEL PROGRESS plaque; frame at (600,576) measured from
  en_14/en_27; level label shifts to (518,572) while the meter is visible.
- Audio: BattleSoundBank loads 23 Oggs and plays through 16 voices; cues for
  plant/shoot/hit/zombie/sun/mower/wave/win/lose/card/shovel/pause/UI.
- Pause: original en_05 tombstone panel crop; Restart Level / Back To Game
  regions are clickable (sliders/checkboxes are inert).
- 1-1 victory: original en_15 reward screen; NEXT LEVEL is clickable.
- Failure: local tombstone panel built from the en_05 art (no original
  game-over reference was captured); title/subtitle/TRY AGAIN are drawn.
- Input: card select, grid planting, sun collection, shovel (dev), pause,
  restart, hotkeys.

## Verification

- --self-test (1-1): 13/13 pass (card/plant/recharge/sun/pause/shovel/restart,
  pause restart, win and lose overlay restart, audio hooks).
- --level=2 --self-test: 11/11 pass (5 rows, 2 cards, 50 sun, 5 mowers,
  sunflower planting, unaffordable peashooter, restart, row-4 planting,
  audio hooks).
- --audio-test: 23 streams loaded, live voices playing, 0 warnings.
- --demo=win reaches phase=Won at tick 4613; --demo=lose reaches Lost at tick 1.
- Font baseline: AssetForge now writes standard BMFont yoffsets; BitmapFont
  centers actual ink bounds (not the line box), so hint/sun UI stays aligned
  without per-string offsets.

## Known gaps / differences

- 1-2 background1 crop x=220 matches en_16's green bbox (35..775); only the
  ragged edge wisps differ by a few pixels. Kept 1:1 to avoid blur.
- 1-2 has no seed-chooser screen; it starts directly with two fixed packets.
  1-2 victory uses the fallback slate panel (the en_15 reward is 1-1 specific);
  failure uses the generic game-over panel.
- FlagMeter progress is wave-based; the original appears to use health/level
  progress. Frame/head/plaque positions match en_14/en_27.
- Failure panel is a local composite (no original game-over frame captured).
- Pause panel sliders/checkboxes are non-functional.
- BGM out of scope (.mo3).
- Packet/menu/label/FlagMeter/victory are local reference crops; replace with
  procedural assets before shipping.
- Only PeaShooter/Sunflower/WallNut/Zombie/Sun/Mower reanims are bundled.
- Shovel bank intentionally hidden on 1-1.
- Plant/zombie draw offsets are presentation constants (PlantView cell-4,-3;
  ZombieView y-40; MowerView (4,50) at 0.6x).
