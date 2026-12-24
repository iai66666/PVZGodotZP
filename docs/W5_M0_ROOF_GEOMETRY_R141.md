# W5 M0 基座 — roof 几何 / 花盆纯规则 / background5 / Graze the Roof 资产

> 实现代理：w5-m0；tree=`tree-e9fc03cd373e4dd5`「世界5屋顶：5-1..5-10 严格迁移」；未收到独立 task id。
> 基线：`D:/all/项目/PVZGodotZP` HEAD `06dcdfff5f22f8a02ba17fad2775bfe0bfb3d784`（本轮开工时工作树 clean）。
> 范围：只做 M0 基座；未 commit；未打开任何 5-x route/capability，未改 5-10、旧 40 关数据/行为、CURRENT_CAPABILITIES。

## 0. 结论摘要

1. **roof 几何已按原版源纠正**：屋顶不加 `GRIDSQUARE_HIGH_GROUND` 的 30 px；`PixelToGridY` 恢复原版非对称反函数（`y<80` 先拒、`(4-x)*20`、clamp 4 行）；`ProjectileShadow.IsHighGround` 改走真实网格，屋顶全部为 false。旧 roof 测试/探针期望已按源真值更新，旧的 40 关地形公式未动。
2. **background5 资产 + manifest 已落**：`images/background5.jpg`（1400×600 RGB，169,536 B）与 `images/background5_gameover_mask.png`（220×110 RGBA，34,433 B）从 EN 提取目录原样复制；`manifest.runtimeAssets` 749→751。M0 只做资产和本说明，未接 LevelScene roof 绘制。
3. **FlowerPot 槽规则纯函数已落**：`src/Core/FlowerPotRules.cs`（`PreplacedColumns` 5/4/3、`PreplacedRoofCells` 25/20/15、`LayerOf` 四槽、`CanPlant` 屋顶需盆/IsFlying 免盆/咖啡睡眠目标/Spikeweed/水生/空盆/叠层）。**未接 LevelRuntime、未改 actors.json、未开路由**。
4. **Graze the Roof 音轨资产/scheme 已落（可回退）**：`mainmusic.mo3` subsong 11 从 order 0xB8 实测渲染 `bgm_layers_roof/{melody,drums,hihats}.ogg`；`music_schemes.json` 新增 `grazetheroof` scheme1（loopOffset `3.999637188208617`、55 个 32-row mark）；`AudioDirector.MusicTracks` 登记；**无任何 level JSON 引用**，5-5 的 loonboon 未改。
5. **门禁全绿**：build 0 errors；Core **1917/0**（其中新 W5M0 测试 **36/0**）；validate-data `levels=50 ... crossIssues=0`；CoordinateGate **197 files PASS**；LevelIdGate **178 files PASS**；capability `--check` current；1-1 selftest **239/0**；save golden **30/0**；R141AudioProbe 回归 **67/0**。

## 1. 原版真值与 roof 几何修复

原版参照：`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（下称 `PvZ`）。本地原版/EN 数据不作行为猜测，所有公式直接抄行号。

### 1.1 为什么没有高台

- `PvZ/Lawn/Board.cpp:1063-1071`：`BACKGROUND_5_ROOF` / `BACKGROUND_6_BOSS` 的 `mPlantRow[0..4] = PLANTROW_NORMAL`，`[5] = PLANTROW_DIRT`。
- `Board.cpp:1081-1092`：`GRIDSQUARE_HIGH_GROUND` 只在 `mPlantRow[y] == PLANTROW_HIGH_GROUND && x in 4..8` 时赋值；全源码**没有任何地方给 `mPlantRow` 写 `PLANTROW_HIGH_GROUND`**（仅出现于 `ConstEnums.h` 的枚举、读取处 `Board.cpp:1089,2534`）。
- 结论：屋顶没有 30 px 高台修正；`GRID_SQUARE_HIGH_GROUND` 在本项目所有地形都应为 false。旧 `BoardGeometry.cs:58-76,107-112` 给 roof cols 4..8 减 30，旧 `PixelToGridY` 用 `(5-x)*20` 再 `+30`、阈值 `LawnYMin-10`，`ProjectileShadow.IsHighGround` 把 roof cols 4..8 当高台，全部是错的前提。

### 1.2 修复后的源公式（`src/Core/BoardGeometry.cs`）

| 函数 | 原版源（PvZ-Portable） | M0 实现 |
| --- | --- | --- |
| roof `GridToPixelY(x,row)` | `Board.cpp:8973-9001`：`row*85 + (x<5 ? (5-x)*20 : 0) + 80 - 10`；仅 `mGridSquareType[x][row]==HIGH_GROUND` 再 -30 | `BoardGeometry.cs:96-112` 同式；`IsHighGround(terrain,x,y)` 永远 false（`PlantRowFor`）；保留 -30 分支仅为源忠实且不可达 |
| roof `PixelToGridY(x,y)` | `Board.cpp:8898-8908`：先 `if (gx<0 || y<80) return -1;`，再 `if (gx<5) y -= (4-gx)*20;`，`clamp((y-80)/85, 0, 4)` | `BoardGeometry.cs:124-156` 逐字同式（`maxRow=min(rows,RowsFor)-1`；roof `rows=5`）；**不修成 round-trip** |
| `GetPosYBasedOnRow(x,row)` | `Board.cpp:8943-8957`：`GridToPixelY(8,row) + (x<440 ? (440-x)*0.25 : 0)` | `BoardGeometry.cs:159-168` 未改公式；因 `GridToPixelY(8,row)` 由 `row*85+40` 变为 `row*85+70`，roof 结果整体 +30（正确） |
| `IsZombieOnHighGround` / `GetZombieRiseParticleY` | `Zombie.cpp:6969-6973` / `8252-8257` | `BoardGeometry.cs:200-216` 经新 `IsHighGround` 恒 false；roof 的 Rise 粒子就是 `GetZombiePosY+110`，不再额外 -30 |
| `ProjectileShadow.IsHighGround` / `TryAnchor` | `Projectile.cpp:88, 1083-1096` | `src/Actors/ProjectileShadow.cs:65-76,124-135` 改调 `BoardGeometry.IsHighGround(terrain,gx,row)`；源 ±30 hand-off 分支保留，但 live roof spawn 的 `mOnHighGround` 恒 false，不会再触发 |

新增 `PlantRowType` 与 `BoardGeometry.PlantRowFor`（`BoardGeometry.cs:13,77-94`）表明 roof rows 0..4 全是 `Normal`、row 5 是 `Dirt`；`IsHighGround` 签名由 `(int gridX,int gridY)` 改为 `(TerrainKind,int,int)`，全仓调用点只有 `BoardGeometry` 自身与 `ProjectileShadow`。

修复前后数值锚点（原版公式对照见 `tests/PVZGodotZP.Core.Tests/World5M0RoofGeometryTests.cs`）：

| 查询 | 旧（错） | 新（源） |
| --- | ---: | ---: |
| `GridToPixelY(4,0,Roof)` | 60 | **90** |
| `GridToPixelY(5,0,Roof)` / `(8,0)` | 40 | **70** |
| `GridToPixelY(8,4,Roof)` | 380 | **410** |
| `GetZombiePosYBasedOnRow(100,2,Roof)` | 255 | **285** |
| `GetZombiePosYBasedOnRow(600,2,Roof)` | 180 | **210** |
| `GetZombieRiseParticleY(400,1,Roof)` | 175（旧 -30 二次） | **235** |
| `PixelToGridY(360,60,Roof,5)` | 0（旧 +30 反函数） | **-1**（先拒 y<80） |
| `PixelToGridY(440,70,Roof,5)` | 0（旧 +30 反函数） | **-1** |
| `PixelToGridY(440,80,Roof,5)` | 0 | **0** |
| `ProjectileShadow.InitialShadowY(400,2,Roof)` | 285（旧高台 -30 后 +67-12） | **315** |
| `ProjectileShadow.InitialShadowY(120,2,Roof)` | 375 | **375**（低列原值不变） |

原版 `PixelToGridY` 不是 `GridToPixelY` 的数学逆函数：roof row0 的 col4..8 画面顶端 y=90..70，但 `PixelToGridY` 先拒 y<80；col5..8 的 row1 top=155 会映到 row0（-10 baseline）。M0 按原版保留这个不对称，不“修平”；`BoardGeometry.PixelToGridY_DenseSweep` 逐像素（800×600 全部 x/y）对照独立转写源函数。

### 1.3 受影响调用/旧测试

- 旧 `BoardGeometryTests` roof 用例改为无高台源真值；旧 `RoofPixelToGrid_RoundTripsEveryCell` 改为 `RoofPixelToGrid_AtCellTops_FollowsSourceAsymmetry`（col0..4 顶端 round-trip；col5..8 顶端因 -10 映上一行；顶 y<80 返 -1）。
- 旧 `ProjectileShadowTests` roof 用例改为无高台（col4..8 无 -30；`IsHighGround` false；保留 synthetic stale flag 的 +30 源分支说明）。
- 旧 `ZombieRowAnchorR119Tests` 的独立 SourceZombieY 去掉了 roof 的 -30 高台项，并更新 210/285 等锚点；`src/Dev/R119ZombieRowYProbe.cs` 同步（idle mower row2 期望 373→403，来自 `GetPosYBasedOnRow(-120,2)+23`）。
- `src/Level/LevelRuntime.GraveRise.cs` 仅更新两处误导性注释（roof 高台分支永不触发），无行为改动。
- **旧 40 关**：`TerrainKind.Day/Night/Pool/Fog` 分支的 GridToPixelY / PixelToGridY 数值未变；新增 `World5M0RoofGeometryTests.OtherTerrains_KeepTheirOriginalFlatRowGeometry` 直接钉住 Day/Night row*100+80、Pool/Fog row*85+80。旧行为由完整 Core/1-1 selftest/golden 覆盖。

## 2. FlowerPot 纯函数（未接线）

新增 `src/Core/FlowerPotRules.cs`（仅 Core 引用，无 Godot/Runtime 接线）：

- `PreplacedColumns(int level, bool columnChallenge=false, bool stageHasRoof=false)`：`CutScene.cpp:1036-1058` 逐分支——mLevel 41→5 列、42→4 列、43..50→3 列、Column challenge→8 列、其它 roof→3 列、否则 0。mLevel 分支优先于 challenge/roof（源顺序）；mLevel 是源数字 41..50，不是关 id 字符串，不读取任何 LevelDefinition。
- `PreplacedRoofCells(...)`：源 `AddFlowerPots` 外层 x<cols、y 0..MAX 且 `CanPlantAt(FLOWERPOT)==OK`；屋顶只有 rows 0..4 Normal，所以严格给出 **25 / 20 / 15** 格（5/4/3 列×5 行；row5 DIRT 不种）。
- `LayerOf(isFlying,isFlowerPot,isLilyPad,isPumpkin)`：源 `GetPlantsOnLawn`（Board.cpp 2213-2232）顺序：Flying → FlowerPot/LilyPad = Under → Pumpkin → Normal。
- `CanPlant(FlowerPotCellState, FlowerPotSeedTraits) → PlantingReason`：`PlantingReason` 枚举值按 `ConstEnums.h:749-765`；按 `Board.cpp:2745-2928` 源顺序实现 M0 所涉分支：
  - 屋顶普通植物：无 live FlowerPot → `NeedsPot`；有 pot→可种（已有 normal→`NotHere`）。`UnderGrabbedByBungee` 的 under 视作非 live；“pot”必须是 under 槽的 FlowerPot。
  - FlowerPot seed：需空 cell（no normal/under/pumpkin）；屋顶 bare 可种（返回早于 NeedsPot）；pool 无 lily `NotOnWater`，pool 有 lily `NotHere`；dirt `NotHere`。
  - `IsFlying`（`Plant::IsFlying` 仅 Instant Coffee，Plant.cpp 5120-5123）：有 normal asleep 且未 waking/未 grabbed 且 flying 槽空 → **免盆通过**（源 2755-2769 早于 2834 Roof/NEEDS_POT）；无合法睡眠目标→`NeedsSleeping`；flying 槽已占→`NotHere`。
  - Spikeweed/Spikerock：roof/pool/under → `NeedsGround`（早于 NeedsPot）；一般 land empty→OK。
  - Pumpkin：roof 需 live pot；已有 pumpkin→`NotHere`；normal 上可套 shell；pot 上已有空 shell 可种普通植物（源 2839-2856→2889-2911 只查 normal）。
  - 水生专用（LilyPad/TangleKelp/SeaShroom）：非 pool→`OnlyInPool`；pool 有 normal/under→`NotHere`；pool 空→OK。
- **明确未建模**（留给 M1 实现/验证，不声称已完成）：grave/crater/ScaryPot/ice 前置（调用者负责）、升级种子/Cattail/CobCannon/Wall-nut first aid、盆无敌 100 tick、有植物时盆 anim rate 0、`PlantFlowerPotHeightOffset` 表、`GetFlowerPotAt`/实时槽 store、预置落盆。P_34 保持 dataOnly/无 `flowerPot` 组件；没有改 `PlantStackRules`/`PlantPlacementRules`/`LevelRuntime`。

测试：`tests/PVZGodotZP.Core.Tests/World5M0FlowerPotRulesTests.cs`（10 facts）覆盖 5/4/3/8/3 优先级、25/20/15 格、四槽顺序、空盆/二次盆、需盆、Coffee 免盆与全部睡眠拒绝、Pumpkin 叠层、Spikeweed/水生早返回、flat/pool 旧规则回归。

## 3. background5 资产与 manifest

scope 写的 `work/pvz_research/rebuild/r6_en` 在本工作区不存在；实际用 EN 提取树 `D:/all/项目/DSH工作区/work/pvz_research/asset-pipeline/en/images` 的原始文件。

| 文件（`assets_local/generated/startup_slice/`） | 来源 | 大小/尺寸 | SHA-256 |
| --- | --- | --- | --- |
| `images/background5.jpg` | `.../asset-pipeline/en/images/background5.jpg` | 169,536 B；1400×600 RGB | `5769edf7b52077600ace6a90591babd22219f0ae9ca9cea7f554b367927a43b4` |
| `images/background5_gameover_mask.png` | 同目录 | 34,433 B；220×110 RGBA | `a770d633765534c9a16a61534fdbbcca37db9ace6f6c014385cc5c092091e701` |

- `manifest.json`：`runtimeAssets` 追加两条 `{kind:"battle_image", path:"images/background5.jpg"}`、`…background5_gameover_mask.png`；总数 749→**751**。其它字段未改；`validation.json` 未重建（沿用 FOG_R141 先例，它仍是旧的 740 口径）。
- **roof rendering 映射（M0 仅记录，未接线）**：`LevelDefinition.Terrain.Kind="roof"` / `TerrainKind.Roof` 的未来渲染应对应 `images/background5.jpg`；`background5_gameover_mask.png` 是屋顶 game-over 遮罩（源 Board bg5 gameover 分支）；`background5` 无 `background5_gameover_interior_overlay.png`（EN 树仅上述两文件）。`presentation.background`/`background.offsetX/Y/cameraX` 真值未知（scope §8）；**不要照抄 fog 的 -220**。M0 未改 `LevelScene`/`LevelInterpreter`/任何 5-x JSON。
- **background6 未加**：`background6boss.jpg`/`background6_gameover_mask.png` 留到 M10 Boss；5-10 仍 pending。

## 4. Graze the Roof 音轨资产 / scheme

### 4.1 原版证据与实测

- `PvZ/Lawn/System/Music.cpp:289-294`：ROOF tune 使用 `mainmusic.mo3`，默认 offset **0xB8 (184)**；`UpdateMusicBurst` 390-392 把 ROOF 纳入 scheme1；`SetupVolumeForTune` 127-131：main 0..17、drums 18..20、hihats 21，22..29 恒 0。
- `mainmusic.mo3` subsong 11 start_order=183、restart_order=185；本轮 `mptrender --subsong 11 --start-order 184 --order-boundaries` 实测（`work/w5-research/m0-r141/boundaries_roof.json`）：
  - order 184→185 边界在第 **176,384** 帧（=3.999637188208617 s；扫描器 `frames` 为 +1 的读取口径，`boundaries_roof.json` 首条 176385）；
  - order 185..210 共 **26** 个 order，每 order **176,384** 帧（64 rows；`--row-times` row64=-1），总 loop body **4,585,984** 帧；
  - order 210 后回绕到 185 的边界帧 **4,762,368**（intro 176,384 + 26×176,384）；
  - 每 32 rows = **88,192** 帧 = 1.999818594104 s；整曲 4,762,368 帧 = **107.990204081633 s**，54 个 32-row 段 → `burstMarksSeconds` **55** 点（0 到最后总长）。
- 渲染（libopenmpt mptrender 0.8.10 → ffmpeg libvorbis q7，44.1k stereo，`--max-frames 4762368`，solo 0-17 / 18-20 / 21 / all / 22-29）：`work/w5-research/m0-r141/audio_analysis.json`：三 stem 各 4,762,368 帧；main peak 0.41952366、drums 0.39822546、hihats 0.10864027、all 0.56722593；solo 22-29 peak=**0.0**；`all − (main+drums+hihats) max|diff|=1.16229e-6`。

### 4.2 交付资产（`assets_local/generated/startup_slice/sounds/bgm_layers_roof/`）

| 文件 | 字节 | SHA-256 | 帧（44.1k） |
| --- | ---: | --- | ---: |
| `melody.ogg` | 2,315,412 | `F710CCA435A92AE2C24888C76CFE82B96C2A460D32F91DF0A19E622B28EC2052` | 4,762,368 |
| `drums.ogg` | 1,963,467 | `25AC0D0967C20EE7D37B8BF9705667F9458AAB1F89D126FDBF0EB0C55F31FC18` | 4,762,368 |
| `hihats.ogg` | 1,999,466 | `7B9AE3EF57935223889EDF3772CA2A8F914CB89C63E192456F7CA5F9A3C61745` | 4,762,368 |

三文件带 Vorbis 注释 `LOOPSTART=176384, LOOPEND=4762368, LOOPLENGTH=4585984, LOOPSTART_SECONDS=3.999637`；ffprobe duration_ts=4,762,368，ffmpeg 解码三轨各 4,762,368 帧已验证。

### 4.3 scheme / code

- `src/Data/GameData/music_schemes.json` 新增 tune（从 `music_schemes.json:250` 附近起）：`track="grazetheroof"`、`tune="roof_grazetheroof"`、`scheme=1`、`layerDirectory="bgm_layers_roof"`、`mainFile="melody.ogg"`、stems `drums.ogg`/`hihats.ogg`、`loopOffsetSeconds=3.999637188208617`、`burstMarksSeconds` 55 点。
- `src/UI/Audio/AudioDirector.cs:72` 在现有 `MusicTracks` 诊断数组登记 `grazetheroof`（沿用 fog/cerebrawl 做法）。seed/route 走 `MusicSchemeCatalog`，**没有任何 level JSON 的 `music.track` 被改**。
- 后续关卡数据迁移约定：屋顶普通关应写 `music.track="grazetheroof"`、`loopOffsetSeconds=3.999637188208617`；不要写 0（会从 intro 重播）或继续 mainmusic。**5-5 仍用已有 `loonboon`（M5 BungeeBlitz 时按原版继续使用 loonboon）；5-10 不接。**

测试：`tests/PVZGodotZP.Core.Tests/World5M0RoofAudioTests.cs`（2 facts）：scheme 字段/loop offset/55 marks 与 `176384/44100`、`88192/44100` 源帧一致；无 level 引用 grazetheroof 且 40 routed / 5-1..5-10 全 pending（M0 快照）。旧 `R141AudioProbe` headless 回归 **67/0**（额外证据，实际音频 Dummy driver，`work/w5-research/m0-r141/audio-probe/probe-result.json`）。

## 5. 实跑门禁与证据日志

证据目录（会话工作区）：`D:/all/项目/DSH工作区/work/w5-research/m0-r141/`（下称 `m0/`）。Godot=`D:/all/Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64_console.exe`；validate/selftest 均隔离 APPDATA/LOCALAPPDATA/TEMP 并设 `PVZ_STARTUP_ASSET_ROOT=REPO/assets_local/generated/startup_slice`、`PVZ_EN_DIR`/`PVZ_CN_DIR` 为本地 EN/CN。

| 检查 | 实际结果 | 日志（m0/） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.csproj --nologo` | exit0；109 warnings（既有）；**0 errors** | `build.log` |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo` | exit0；**通过 1917 / 失败 0** | `core-full.log` |
| `dotnet test … --no-build --filter "FullyQualifiedName~World5M0"` | exit0；**36 passed / 0 failed** | `core-w5m0-only.log` |
| Godot `--headless --path REPO -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log` |
| `pwsh tools/fidelity/CoordinateGate.ps1` | exit0；`COORDINATE GATE PASS … (197 files scanned)` | `coordinate-gate.log` |
| `pwsh tools/fidelity/LevelIdGate.ps1` | exit0；`LEVEL-ID GATE PASS … (178 files scanned)` | `levelid-gate.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | exit0；`capability report is current (docs/CURRENT_CAPABILITIES.md + .json).` | `capability-check.log` |
| Godot `--headless --path REPO -- --scene=res://src/Scenes/LevelScene.tscn --level=1-1 --selftest --mute` | exit0；`LEVEL SELFTEST done passes=239 failures=0` | `selftest-1-1.log` |
| `pwsh tools/save_golden/run-save-golden.ps1`（GODOT_BIN=console exe, EN/CN env） | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`；`SAVE_GOLDEN exit=0 elapsedMs=44865` | `save-golden.log`；仓内 `build/save-golden-run/stdout.log` |
| 额外：Godot headless `R141AudioProbe.tscn --out=m0/audio-probe` | exit0；`checks=67 fails=0` Dummy | `audio-probe.log`、`audio-probe/probe-result.json` |
| 渲染测量：`mptrender --subsong 11 --start-order 184 --order-boundaries …` | exit0；scanned_frames=4,766,778；边界见 §4.1 | `boundaries_roof.log/json`、`marks_roof.log/json`、`render_*.log`、`audio_analysis.json` |

新 W5M0 测试共 36 例：`World5M0RoofGeometryTests` 24（含 17 个 PixelToGridY theory anchors + 800×600 全像素 sweep）、`World5M0FlowerPotRulesTests` 10、`World5M0RoofAudioTests` 2；另有旧 roof 测试按源更新。**没有新增 W5 真窗 probe（M0 不开路由，不宣称可玩）**。

## 6. 明确未做 / 留给后续里程碑

- **未改任何 5-x 数据或路由**：`capabilities.levelScene` 仍只有旧 40 关；5-1..5-9 仍 v2 pending；5-10 仍 cap=false、`finishesAdventure=true` 不动；`CURRENT_CAPABILITIES`/`.json` 未改；`capability --check` current 为证。
- **未做 roof 运行时绘制**：LevelScene 无 roof 分支/背景5/遮罩/相机/offset；background5 仅资产+manifest+本文映射说明。`presentation.background` 偏移/宽屏裁切/真窗对照未证。
- **FlowerPot 仅纯函数/单测**：未在 `LevelRuntime`/`LevelScene`/`LevelInterpreter` 调用；P_34 未加 `flowerPot` 组件、未实现预置盆、种植、叠盆动画、盆无敌/animRate/高度偏移、GetFlowerPotAt；`PlantStackRules.IsUnderPlant` 对 P_34 仍不会为 true（等 M1 数据+组件接线）。
- **音轨未接关卡播放**：只注册 scheme/资产；没有任何 Level JSON 用 `grazetheroof`；未做 5-1 entry/Intro 音乐选择、未做 5-5 loonboon 特殊逻辑、未改 `AudioDirector` 播放/混合内核（仅诊断列表加一项）；未做真窗/人耳试听，只有渲染数值/ffprobe/headless 探针。
- **未加 background6 / RoofCleaner / WateringCan 等 M1+ 资产**；未动 5-10 Boss 相关 UI/成就。
- **未做 W5 真窗 R-probe、4:3/16:9 双窗、独立验证三遍**；M0 仅基座，交 lead 复核/合并。
- 已知小范围：`BoardGeometry.PlantRowFor` 的 Day/Night base table 不建模 1-1..1-3 首次冒险的 dirt 行覆盖（注释已说明；只用于 high-ground 判定，不改变旧 40 关现有逻辑）。`validation.json` 未重建；manifest 仅追加两项。
- **未 commit**；工作树留 9 个修改文件 + 5 个新文件（本报告 + `FlowerPotRules.cs` + 3 个 W5M0 测试文件；另 `assets_local` 为 gitignored 本地交付）。
