# Data-driven battle presentation (1-1 .. 1-5)

The battle scene reads level data from `World.Plan` / `World.Definition`.
Production code has no level-id branches for labels, packets, backgrounds,
waves, rewards, music or transitions.

## Run

  godot --path . res://src/Scenes/BattleScene.tscn
  godot --path . res://src/Scenes/BattleScene.tscn -- --level=2
  godot --path . res://src/Scenes/BattleScene.tscn -- --level-id=1-5

Levels are loaded from src/Data/Levels/*.json. --level selects by index;
--level-id selects by id. 1-1 is a tutorial level; 1-2..1-5 start directly
with their JSON seedBank cards auto-filled. There is no Choose Your Plants
screen in 1-1..1-5; the chooser UI is retained for future chooser-mode levels.

Screenshots:
  --demo=start|planted|battle|finalwave|cooldown|pause|win|lose
  --level=2 --demo=...   --level=3 --demo=...   --level=4 --demo=...
  --level=5 --demo=...
  --self-test / --level=2 --self-test / --level=3 --self-test / --level=4 --self-test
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
  1-1 1800/1800, 1-2 5000/1800, 1-3/1-4/1-5 1800/1800.
- The 1-1 victory advances to 1-2 via Definition.NextLevel.

## Plan/Definition fields consumed

- seedBank.mode/seeds/capacity -> World.InitializeSeedBank/HUD.
- ui.cardPackets -> card packet overrides; otherwise packet_<seedid>.png.
- ui.label/labelArt/labelArtMeter -> level label.
- presentation.background/backgroundOffsetX/Y -> background.
- presentation.sodRows[] -> sod rows (1-1).
- presentation.hintBand -> hint band/hint center.
- presentation.showShovel -> shovel bank at (610,0,70,72); 1-5 true.
- presentation.flagMeter -> always/auto/never.
- presentation.victoryArt/gameOverArt -> win/lose screens.
- presentation.waveStartedSound -> wave SFX.
- music.track/loopOffsetSeconds/volumeDb -> BGM.
- nextLevel -> next level on victory.
- waves budgets -> WaveBudgetComposer; row weights/RNG as WAVE_SYSTEM.

## Current levels

- 1-1: tutorial, 1 row, 1 card, 4 waves [1,1,1,2]; background1unsodded +
  sodRows; hint band; flag meter always; victory_1_1; next 1-2.
- 1-2: 5 rows, 2 cards, 6 waves [1,1,1,2,2,5]; first 5000/replay 1800;
  background1 offset -220; victory_1_2; next 1-3; fail en_23.
- 1-3: 3 cards, 8 waves [1,1,1,1,1,1,2,6]; no victoryArt (fallback restarts);
  nextLevel JSON 1-4 is not exercised.
- 1-4: 4 cards (Pea, Sunflower, Cherry, WallNut); 10 waves; background1
  offset -220; placeholder victory_1_4_todo (TODO); reward JSON text TODO;
  next 1-5.
- 1-5: 4 cards; 8 waves; background1 offset -220; showShovel true; hint band
  (y=540,h=60) and "Click on the shovel..." hint; placeholder
  victory_1_5_todo (TODO); reward JSON text TODO; nextLevel 1-6 (not implemented).
- 1-4/1-5 have no chooser; all cards come from JSON.

## Verification

- dotnet build: 0 warnings / 0 errors.
- dotnet test: 149 passed / 0 failed (includes tutorial/replay/wave-budget tests).
- --self-test (1-1): 36/36, including tutorial block, first-plant sun=200,
  second-plant state 4/countdown 100, first wave, replay; waves [1,1,1,2].
- --level=2 --self-test: 26/26, replay 1800, waves [1,1,1,2,2,5], victory -> 1-3.
- --level=3 --self-test: 25/25.
- --level=4 --self-test: 26/26 (victory -> 1-5 placeholder).
- --audio-test: 23 streams, warnings=0, BGM loaded/loop/offset 50.050635/-6dB.
- Win/failure art: 1-1 vs en_15, 1-2 vs en_17, lose vs en_23 -> pixel diff 0.0/0.
- Screenshots: battle_1_1_start/planted/battle/finalwave/cooldown/pause/win/lose;
  battle_1_2/finalwave/win/lose; battle_1_3; battle_1_4_start/battle/win;
  battle_1_5_start/battle/win.

## Known gaps / TODO

- 1-4/1-5 reward art is a local placeholder (victory_1_4_todo.png /
  victory_1_5_todo.png) until reference reward frames are available; JSON
  reward.text marks the TODO. No original reward assets are committed.
- 1-5's Dave intro/dialogue and the original seed-bank-hiding sequence are not
  implemented; the shovel bank and hint band are shown.
- 1-6..1-10 are not implemented/tested. 1-5's NextLevel points at 1-6 in JSON.
- 1-5 uses 4 JSON cards; the original tutorial frame shows the shovel before the
  seed bank. The current HUD shows the auto-filled bank plus shovel.
- 1-3 has no victoryArt; its fallback win restarts 1-3 (no 1-4).
- Tutorial hint copy remains UI text; JSON tutorial text is empty.
- ALMANAC/SHOP/Main Menu remain placeholders.
- Level-specific hardcodes in BattleScene: none. Remaining constants are generic
  UI geometry (card/label/FlagMeter/shovel slot), demo arrangement seed ids,
  packet filename convention, and audio fade durations/fallbacks.
