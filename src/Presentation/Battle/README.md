# Data-driven battle presentation (1-1 / 1-2 / 1-3)

The battle scene reads level data from `World.Plan` / `World.Definition`.
Production code has no `_levelIndex == 1/2/3` branches and no level-id
label/packet/victory/music constants.

## Run

Interactive (logical 800x600; project window override 1600x1200):
  godot --path . res://src/Scenes/BattleScene.tscn
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2
  godot --path . res://src/Scenes/BattleScene.tscn -- --level-id=1-3

Levels are loaded from src/Data/Levels/*.json. --level selects by index;
--level-id selects by stable id; the scene then uses World.Plan.Index/Id.
1-2/1-3 start directly with their JSON seedBank cards auto-filled; there is no
Choose Your Plants flow on 1-1/1-2/1-3. The chooser implementation is retained
for future chooser-mode levels and is only reachable via --demo=chooser on a
level whose seedBank.mode is chooser.

Screenshots:
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=start --screenshot=...\battle_1_1_start.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=planted --screenshot=...\battle_1_1_planted.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=battle --screenshot=...\battle_1_1.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=finalwave --screenshot=...\battle_1_1_finalwave.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=cooldown --screenshot=...\battle_1_1_cooldown.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=pause --screenshot=...\battle_1_1_pause.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=win --screenshot=...\battle_1_1_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --demo=lose --screenshot=...\battle_1_1_lose.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=battle --screenshot=...\battle_1_2.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=finalwave --screenshot=...\battle_1_2_finalwave.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=win --screenshot=...\battle_1_2_win.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --demo=lose --screenshot=...\battle_1_2_lose.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=3 --demo=battle --screenshot=...\battle_1_3.png
  godot --path . res://src/Scenes/BattleScene.tscn -- --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2 --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=3 --self-test
  godot --path . res://src/Scenes/BattleScene.tscn -- --audio-test

Scene args: --screenshot, --demo=start|planted|battle|finalwave|cooldown|
pause|win|lose|chooser, --self-test, --seed, --level, --level-id,
--asset-root, --auto-collect, --mute, --audio-test, --keep-open.

## Plan / Definition fields consumed

- seedBank.mode/seeds/capacity -> World.InitializeSeedBank and the HUD cards.
- ui.cardPackets (SEED id -> image) -> card packet art; otherwise a generic
  `packet_<seedid>.png` filename is derived from the plant id.
- presentation.background/backgroundOffsetX/Y -> background draw.
- presentation.sodRows[] -> sod rows (1-1 only in current data).
- presentation.hintBand (y/height/hideAfterFirstZombie) -> hint band.
- presentation.showShovel -> shovel bank; 1-1..1-3 data has no shovel.
- ui.label/labelArt/labelArtMeter -> level label.
- presentation.flagMeter (always/auto/never) -> FlagMeter visibility.
- presentation.victoryArt/gameOverArt -> victory/failure screens.
- presentation.waveStartedSound -> wave-start SFX.
- music.track/loopOffsetSeconds/volumeDb -> BGM stream/loop/volume.
- nextLevel -> next level lookup on victory (when a victory screen exists).
- terrain/playableRows -> board and mower/spawn rows.
- waves.mode/count/firstCountdown/points -> WaveDirector.

## Wave generation

- Points levels with budgets use `WaveBudgetComposer.Compose`:
  forcedZombies -> missingZombies -> spendBudget weighted picks.
- 1-1 JSON = 4 waves, budgets 1/1/1/2 = 5 zombies.
- 1-2 JSON = 6 waves [1,1,1,2,2,5] (final wave 5).
- 1-3 JSON = 8 waves [1,1,1,1,1,1,2,6] (current data).
- Spawn sequence uses the WAVE_SYSTEM row smooth weights
  (lastMoweredWave, weight 0.01/0.5/1.0, Smooth a/b) and one RandFloat per
  zombie; then Rand(5) variant and Rand(40) x, all through Mt19937's 31-bit
  masked helpers. Mower triggers update lastMoweredWave.
- Script levels (legacy/overlay) still follow LevelPlan.Waves.Script.

## Presentation / BGM

- 1-1: Plan background1unsodded + sodRows row2; hint band; label/meter always;
  victory_1_1; failure gameover_1_2; nextLevel 1-2.
- 1-2: Plan background1 + offset -220 (data); two cards; label/meter auto;
  victory_1_2; failure gameover_1_2; nextLevel 1-3.
- 1-3: three cards; label text fallback (no labelArt); no victoryArt (fallback
  slate restarts 1-3); failure gameover_1_2; no shovel.
- FlagMeter: wave/level progress, head right-to-left, green fill from the head
  to the right edge, final flag wave full + brain flag. 1-2 final wave has 5
  zombies alive and the bar is already full+flag.
- Failure: plan gameOverArt full-screen (en_23); Try Again (255,345,275,45),
  Main Menu (700,0,95,28) reloads the scene as a placeholder.
- BGM: plan music.track (mainmusic), Loop=true, plan loop offset (50.050635),
  plan volume (target -6 dB), fade in 1.0 s / fade out 0.8 s on win/lose,
  pause via StreamPaused, resume on unpause; missing track is a safe no-op.
- Legacy chooser code retained but not part of 1-1/1-2/1-3.

## Verification

- dotnet build: 0 warnings / 0 errors.
- dotnet test: 146 passed / 0 failed (includes WaveBudgetComposer/level JSON).
- --self-test (1-1): 23/23; waves [1,1,1,2] total 5; composer matches
  WaveDirector; victory advances to 1-2.
- --level=2 --self-test: 24/24; waves [1,1,1,2,2,5]; victory advances to 1-3.
- --level=3 --self-test: 23/23; three cards; no 1-4 exercise.
- --audio-test: 23 streams, 0 warnings; BGM loaded/looping/LoopOffset
  50.050635/target -6 dB, bgmOk=true.
- Win/failure art: 1-1 vs en_15, 1-2 vs en_17, lose vs en_23 -> pixel diff
  0.0/0.
- Screenshots: battle_1_1_start/planted/battle/finalwave/cooldown/pause/win/lose,
  battle_1_2/finalwave/win/lose, battle_1_3.
- FlagMeter: 1-1 start empty/head-right, 1-1 mid, 1-1 final full/head-left;
  1-2 final full+flag with 5 zombies.

## Known gaps / notes

- 1-1's JSON tutorial requiredPlants/blockSpawningStates are exposed via
  World.Plan.Tutorial, but the simulation does not yet gate the first wave on
  the tutorial state machine; the wave schedule uses JSON firstCountdown.
- firstCountdownReplay (1-2 replay 1800) is parsed but not yet applied by
  WaveDirector on restart.
- 1-3 has no victoryArt; its fallback win screen says PLAY AGAIN and restarts
  1-3 (no 1-4 work). 1-4..1-10 are not implemented/tested here.
- The chooser UI is retained for future chooser-mode JSON; current 1-1..1-3
  are locked/auto and never show it.
- ALMANAC/SHOP/Main Menu screens are placeholders.
- Hint copy remains UI text (the JSON tutorial text is empty); hint band
  geometry/visibility comes from presentation.
- Level-related hardcodes in BattleScene: none. Remaining constants are
  generic UI geometry (card/label/FlagMeter/shovel slot), demo arrangement
  seed ids, asset filename conventions, and audio fade durations/fallbacks.
