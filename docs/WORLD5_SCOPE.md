# WORLD5_SCOPE — 第五大关（屋顶）5-1..5-10 严格还原：范围、证据与缺口

> 只读调研：w5-scope（parent: lead；tree=`tree-e9fc03cd373e4dd5`「世界5屋顶：5-1..5-10 严格迁移」）。基线 `4bab99a`（r141 发布，开工 `git status --porcelain` 为空）。本轮只新增本文件；未改产品/测试，未运行测试或游戏，未 commit。
> 证据优先级：原版可参考代码（PvZ-Portable）> 本地 assets（`D:/all/Plants_Vs_Zombies_V1.0.0.1051_EN`、`work/pvz_research/rebuild/r6_en`）> 当前项目数据/代码 > 外部 wiki（未用于结论）。
> 简写：`PvZ` = `D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`proj` = `D:/all/项目/PVZGodotZP`。行号基于这两个快照。
> 与 W4 一样：**legacy 是待核数据，不是原版真值**。下文 [S] 为源码直接事实，[D] 为项目现状，[?] 为未证。

## 0. 给 lead 的结论摘要（先读）

1. **W5 不是「十个普通屋顶关」。** 首通冒险里只有 5-1..5-4、5-6..5-9 是普通屋顶波次关；**5-5 是 Bungee Blitz**（原版 `LawnApp::IsBungeeBlitzLevel()` 含 adventure `mLevel==45`，`LawnApp.cpp:2136-2145`），**5-10 是最终 Boss（Zomboss）关**（`IsFinalBossLevel`，`LawnApp.cpp:2155-2164`）。legacy 把 5-5 当普通选卡关、把 5-10 当普通 30 波屋顶关，这两个语义都要在迁移里改掉（5-10 保持 pending，不改数据）。
2. **5-5 legacy 的错误是语义级，不是补字段。** 原版 5-5：`HasConveyorBeltSeedBank()==true`（`Board.cpp:8627-8640`），是**传送带不是选卡**；4 张池 `FLOWER_POT 50 / CHOMPER 25 / PUMPKINSHELL 15 / CHERRYBOMB 10`（`Challenge.cpp:1551-1562`，含 FLOWER_POT 0..35→1 的 count ramp，`1635-1638`）；首波/传送带倒计时 **200**（`Challenge.cpp:233-238`）；点数 **×2**（`Board.cpp:712-715`）；每个旗波（index 9、19）先强制 5 只 BUNGEE，且非最终旗波 index 9 **直接 continue：整波只有这 5 只 BUNGEE，没有普通僵尸也没有 FLAG_ZOMBIE**（`Board.cpp:653-660`）；每个非 BUNGEE/ZAMBONI 波内僵尸由 Bungee 吊着空投（`Board.cpp:4926-4945`）；BGM 是 loonboon（`Music.cpp:578-580`）；Dave 首通 1301 / 重玩 1304（`CutScene.cpp:794-797`）。legacy 的 `seedBank.chooser`、第 9 波「4 普通 + FLAG」、缺少 5×BUNGEE 的 budgets、`firstCountdown:1800`、`music:mainmusic` 全要重写。
3. **5-10 必须继续不可路由，且不要补成普通关。** 原版 5-10 是 `BACKGROUND_6_BOSS`（`Board.cpp:900-903`，不是 roof 背景）、`IsFinalBossLevel()==true`，`Challenge::UpdateZombieSpawning()` 直接返回 true 抑制普通波次（`Challenge.cpp:2653-2671`）；boss 由 `Challenge::PlayBossEnter()` 在 intro 末尾生成（`CutScene.cpp:994,1275`；`Challenge.cpp:2867-2870`）；专属 6 卡传送带池（`Challenge.cpp:1485-1500`）、初始 4 卡（`Challenge.cpp:130-137`）、Boss AI `Zombie.cpp:9712-10496`。legacy 5-10 的 chooser/30 波/allowedZombies 不是原版事实；`capabilities.levelScene=false`、`completion.finishesAdventure=true`、`nextLevel=""` 保持原样。成就、AdventureFinished、银向日葵、Credits 全部留到后续 Boss 里程碑。现有 `tests/.../AdventureCompletionR41Tests.cs:24-52,101-131` 和 `LevelRoutingTests.cs:126-143` 明文钉住这条边界。
4. **legacy 5-1..5-4、5-6..5-9 的确定性骨架基本可复用。** 我用源码公式程序化核对过：`basePoints=aWave/3+1`、旗波 `plainNormals=min(points,8)`、`points*=2.5`（int 截断）、`introZombie` 在 `aWave==mNumWaves/2` 与最后一波、`forcedZombies` 的 普通×N+FLAG(+intro) 全部一致（5-9 也一致）；`allowedZombies` 对 5-1..5-7 与 `gZombieAllowedLevels` 一致（5-8/5-9 IMP 见 `2.4`）。其它都是待迁字段或错误（5-4 奖励、全部 music、5-5）。
5. **屋顶底层现在是空的，而且已有 roof 几何是错的。** `proj/src/Core/BoardGeometry.cs:61-76,88-133,174-176` 给 roof 加了 30px「高台」修正、用了 (5-x)/+30 的反函数；原版 roof 的 `mPlantRow[0..4]` 都是 `PLANTROW_NORMAL`（`Board.cpp:1063-1071`），`GRIDSQUARE_HIGH_GROUND` 只由 `mPlantRow[y]==PLANTROW_HIGH_GROUND` 赋值（`Board.cpp:1089-1092`），全源码没有任何地方把屋顶写法赋成 HIGH_GROUND——所以屋顶**没有** 30px 高台修正。必须先修几何与测试，再谈路由。
6. **最小新角色增量：8 植物 + 5 僵尸**（Boss 暂不做）。植物 P_33 CABBAGE_PULT（4-10 奖励，5-1 起已在池里；4-10 只做 award，不是可玩）、P_34 FLOWER_POT、P_35 KERNEL_PULT、P_36 COFFEE_BEAN、P_37 GARLIC、P_38 UMBRELLA_LEAF、P_39 MARIGOLD、P_40 MELON_PULT；僵尸 Z_21 BUNGEE、Z_22 LADDER、Z_23 CATAPULT、Z_24 GARGANTUAR、Z_25 IMP。`actors.json` 里这 8 植物 + 5 僵尸全部 `status=dataOnly`，植物只有 `health` 组件，Z_21/Z_22/Z_24/Z_25 的 `reanim.body` 还是空串。**BUNGEE 是每个屋顶关都必需的**（allowed 里没有 BUNGEE 的屋顶关，也会在最后一波由它空投；5-5 更是每波都吊僵尸），不能等 5-1 allowed 才做。
7. **建议顺序**：修屋顶几何+屋顶渲染/花盆/空投基座 → P_33 Cabbage-pult 与投手系统（5-1 池里就有，不能等 5-3）→ BUNGEE → **5-1 垂直切片**（预置花盆、奖励 FLOWER_POT）→ 5-2（FLOWER_POT 进池/选卡推荐）→ KERNEL_PULT + 投掷/黄油 → 5-3（LADDER）→ COFFEE_BEAN + 5-4（Watering Can）→ **5-5 BungeeBlitz 专项** → GARLIC + CATAPULT 5-6 → UMBRELLA_LEAF 5-7 → GARGANTUAR/IMP + MARIGOLD 5-8 → MELON_PULT 5-9（final note）→ 5-10/成就/AdventureFinished 独立后续。每关只在「该关全元素探针+真窗（800×600 与 1280×720）」变绿后单独打开该关的 `capabilities.levelScene`。
8. **当前状态别动**：`docs/CURRENT_CAPABILITIES.md:19-22` 50 总 / 可路由 40 / 待迁移 10（5-1..5-9 v2 无 cap，5-10 v3 cap=false）；`CURRENT_CAPABILITIES.md:151` roof_pool_fog_content=pending。门禁测试（`CapabilityReportTests.cs:78-108,125-126`；`LevelRoutingTests.cs:101-143`；`DataCrossValidatorTests.cs:106-109`；`AdventureCompletionR41Tests.cs:24-52,101-131`）是当前事实的快照；改数据时按每个实际通过的关同步更新，不能先改测试凑绿。

## 1. 证据口径与核对限制

- 基线：`git log -1` = `4bab99a docs(r141): record release-r141 package, hashes, asset merge and validation`；开工 `git status --short` 0 行。
- PvZ-Portable 有 `PVZP_DO_FIX_BUGS` 条件分支（如 `Zombie.cpp:1260-1270` BungeeLiftTarget、`2092-2101` 被催眠 Gargantuar）。本文引用的是默认分支；那些 fix 分支未纳入。
- **legacy budgets 的 `missingZombies`/`spendBudget` 是人工计划，不是模拟结果**（随机花点依赖种子）。本轮只程序化核对了确定性部分（点数算术、旗波、intro 位置、forced 列表）；没有逐 seed 重建全波表。
- 未跑项目测试/Godot、未截真窗图；未逐行读完整 `Zombie.cpp`/`Plant.cpp`/`Challenge.cpp`，只读了与 W5 直接相关的函数块。未证集中在 `8`。
- 源码中的 `gZombieAllowedLevels` 是 `int[50]` 矩阵，本文按 index 40..49 解析（5-1 = index 40 = mLevel 41）；`gZombieDefs` 枚举顺序按 `Zombie.cpp:83-117`。

## 2. 原版逐关配置（5-1..5-10，首通冒险）

### 2.0 取值锚点

- 波数：`gZombieWaves[NUM_LEVELS]`（`PvZ/Lawn/Challenge.h:263-269`）；W5 十关（index 40..49）= **10,20,20,30,20,20,30,20,30,30**。
- allowed 矩阵：`gZombieAllowedLevels`（`Challenge.h:271-489`）；运行时 `mZombieAllowed[type]=CanZombieSpawnOnLevel(type,mLevel)`（`Board.cpp:1165-1177,2364-2379`），条件 = 矩阵 1 且 `startingLevel<=mLevel` 且 `pickWeight>0`（YETI 另看 `CanSpawnYetis()`）。`FLAG_ZOMBIE` 的 pickWeight=0，**不进** allowed 抽取；它只由旗波逻辑加。
- 旗波：`GetNumWavesPerFlag()/IsFlagWave()`（`Board.cpp:549-561`）：首通 <10 波例外，W5 都是 ≥10 → 每 10 波一旗 → 10 波 [9]；20 波 [9,19]；30 波 [9,19,29]。
- 生成：`PickZombieWaves`（`Board.cpp:600-797`）。首通点数 `aWave/3+1`（`677`）；旗波 `plainNormals=min(points,8)`、`points*=2.5f`，并 Put 普通×plain + FLAG（`680-693`）；倍率分支 `696-715`（W5 只有 5-5 的 BungeeBlitz ×2；无 stormy/miniboss 等）；新僵尸 intro `717-744`（`GetIntroducedZombieType` `2381-2397`）；`mLevel==50 && aIsFinalWave` 额外 Gargantuar `746-750`；最终波 `PutInMissingZombies` `751-755,589-598`（每个 allowed 且 pickWeight>0、且没出现过 → 各 1）；剩余点数随机花 `790-795` → `PickZombieType` `2427-2512`（`mFirstAllowedWave<=aWave+1`、value<=points、weight）。
- intro 规则（`Board.cpp:717-744`）：DIGGER/BALLOON 是 `aWave+1==7` 与 final；YETI 是 half（且没看过）；**其他 intro 是 `aWave==mNumWaves/2` 与 final**。首通 W5 的 intro 只可能是：41 BUNGEE、43 LADDER、46 CATAPULT、48 GARGANTUAR。42/44/45/47/49 没有 intro。
- 首波倒计时：默认 `ZOMBIE_COUNTDOWN_FIRST_WAVE=1800`（`Board.cpp:78,1236-1239`）；`Challenge::StartLevel` 只给 LittleTrouble/StormyNight/**BungeeBlitz**/Invisighoul 覆盖 200（`Challenge.cpp:233-238`）→ W5 只有 **5-5 = 200**，其余 5-1..5-4,5-6..5-9 = 1800。5-10 走 boss 流程（`2.5`）。
- 重玩：`!IsFirstTimeAdventureMode && !IsMiniBossLevel` → `mNumWaves = mNumWaves<10 ? 20 : mNumWaves+10`（`Board.cpp:611-615`）。W5 重玩 +10 波（5-1=20、5-2=30、5-3=30、5-4=40、5-5=30、5-6=30、5-7=40、5-8=30、5-9=40）。**当前项目没有通用 replay 加波（只 W4 4-10 Yeti 的 `WaveReplayRules`）；本轮首通范围明确不接，`firstCountdownReplay` 只填字段。R96裁定：W5 finished-adventure replay入口本轮停用/回退，finished profile对W5回落首通数据池（5-2 34 /5-1 33）、无auto-pick、首通20/10波；含pool49图与5-1 introduced-BUNGEE重算的完整replay记入M9后债务（见`W5_M2_R96.md`），不改W4 replay。**
- 背景：`PickBackground`（`Board.cpp:871-908`）→ mLevel 41..49 = `BACKGROUND_5_ROOF`；mLevel 50 = `BACKGROUND_6_BOSS`。`StageHasRoof()` 同时含 5/6（`8729-8732`）；`StageIsNight()` 只含 2/4/6/MushroomGarden/Zombiquarium（`8704-8712`）→ **屋顶是白天**：天降阳光、蘑菇睡；5-10 的 bg6 反而是 night。`StageHasGraveStones()` 仅 `BACKGROUND_2_NIGHT`（`8714-8727`）→ 屋顶无墓碑。
- 屋顶行：`mPlantRow[0..4]=NORMAL, [5]=DIRT`（`Board.cpp:1063-1071`）；`RowsFor(Roof)=5`。`StageHasPool/StageHas6Rows` false。
- 音乐：`Music::StartGameMusic`（`Music.cpp:570-601`）→ 5-1..5-4、5-6..5-9 走 `StageHasRoof()` → `MUSIC_TUNE_ROOF_GRAZETHEROOF`（`597-598`）；**5-5 因为 `IsBungeeBlitzLevel()` 更早命中 → `MUSIC_TUNE_MINIGAME_LOONBOON`（`578-580`）**；5-10 `IsFinalBossLevel()` → `MUSIC_TUNE_FINAL_BOSS_BRAINIAC_MANIAC`（`576-577`，但 intro 里 `StopAllMusic` 等流程另计）。屋顶曲在源码里是 `mainmusic.mo3` order 0xB8 的段（`Music.cpp:289-294`），不是新文件。
- 预置花盆：`CutScene::PlaceLawnItems` → `InitLawnMowers(); AddFlowerPots()`（`CutScene.cpp:594-612`）；`AddFlowerPots`（`1036-1070`）：**5-1 → 5 列；5-2 → 4 列；5-3..5-10 → 3 列**（x=0..N-1、y=0..5 逐格 `CanPlantAt(FLOWER_POT)==OK` 才 NewPlant）。所以开局有 25 / 20 / 15 盆（列数×5 行）。
- 奖励：`UpdatePlayerProfileForFinishingLevel` 先把 profile Level 设为 mLevel+1（`LawnApp.cpp:1302-1321`），`CheckForGameEnd`→`ShowAwardScreen(AWARD_FORLEVEL)`（`1404-1443`）；`AwardScreen::Draw` 用 `aLevel = mPlayerInfo->GetLevel()`（finished 后的等级）走分支（`AwardScreen.cpp:288-411`）；`DrawAwardSeed` 用 `GetAwardSeedForLevel(GetLevel()-1)`（`272-286`，`LawnApp.cpp:2242-2261`）。**别把 mLevel 与 award 的 aLevel 混用**：5-4 的 aLevel=45 是 Watering Can 分支（`AwardScreen.cpp:391-395`），5-9 的 aLevel=50 是 final note 分支（`396-402`），5-10 的 aLevel 被重置为 1（`LawnApp.cpp:1308-1317`）走银向日葵（`AwardScreen.cpp:403-407`）。
- 掉落的 CoinType：`Zombie::TrySpawnLevelAward`（`Zombie.cpp:7193-7231`）：5-9 是 COIN_NOTE；5-4 是 COIN_WATERING_CAN（`7223-7226`）；5-1..5-3,5-5..5-8 首通是 COIN_FINAL_SEED_PACKET；通关后所有普通关是 COIN_AWARD_MONEY_BAG；5-10 首通是 COIN_AWARD_SILVER_SUNFLOWER（否则 MONEY_BAG）。

### 2.1 逐关结构表（首通冒险）

| 关 | mLevel | 背景/模式 | 波数 | 旗波 | 点数倍率 | 首波 | 强制 intro（index） | allowed（不含 FLAG） | 音乐 | 通关后奖励 | 预置花盆列 |
| --- | ---: | --- | ---: | --- | ---: | ---: | --- | --- | --- | --- | ---: |
| 5-1 | 41 | roof 白昼 | 10 | 9 | ×1 | 1800 | BUNGEE @5,9 | NORMAL, CONE, BUNGEE | roof | seed **FLOWER_POT** | 5 |
| 5-2 | 42 | roof | 20 | 9,19 | ×1 | 1800 | 无 | NORMAL, CONE, POLE_VAULTING, BUCKETHEAD, BUNGEE | roof | seed **KERNEL_PULT** | 4 |
| 5-3 | 43 | roof | 20 | 9,19 | ×1 | 1800 | LADDER @10,19 | NORMAL, CONE, LADDER | roof | seed **COFFEE_BEAN** | 3 |
| 5-4 | 44 | roof | 30 | 9,19,29 | ×1 | 1800 | 无 | NORMAL, CONE, FOOTBALL, POGO, LADDER | roof | **WATERING CAN**（不是 seed） | 3 |
| 5-5 | 45 | roof **Bungee Blitz** + 传送带 | 20 | 9,19 | **×2** | **200** | 无 | NORMAL, CONE, BUCKETHEAD, LADDER | **loonboon** | seed **GARLIC** | 3 |
| 5-6 | 46 | roof | 20 | 9,19 | ×1 | 1800 | CATAPULT @10,19 | NORMAL, CONE, CATAPULT | roof | seed **UMBRELLA_LEAF** | 3 |
| 5-7 | 47 | roof | 30 | 9,19,29 | ×1 | 1800 | 无 | NORMAL, CONE, BUNGEE, LADDER, CATAPULT | roof | seed **MARIGOLD** | 3 |
| 5-8 | 48 | roof | 20 | 9,19 | ×1 | 1800 | GARGANTUAR @10,19 | NORMAL, CONE, GARGANTUAR（+IMP 矩阵见 `2.4`） | roof | seed **MELON_PULT** | 3 |
| 5-9 | 49 | roof | 30 | 9,19,29 | ×1 | 1800 | 无 | NORMAL, CONE, BUCKETHEAD, JACK_IN_THE_BOX, BUNGEE, LADDER, CATAPULT, GARGANTUAR（+IMP） | roof | **note finalNote** | 3 |
| 5-10 | 50 | **final Boss / BACKGROUND_6_BOSS** | 不刷普通波 | — | — | — | Boss 由 PlayBossEnter | 不适用（boss 流程） | FINAL_BOSS | 首通银向日葵 / 重玩 credits | 3 |

注：`ROOF（grazetheroof）` 是本报告的占位称呼；项目里还没有这个 track id（见 `4.7 与 `3.3 音频行）。5-10 预置 3 列只是 AddFlowerPots 的 `>=43 && <=50` 分支附带现象；5-10 的全部数值不作为本轮验收。

### 2.2 种子银行、卡池、奖励与新卡

- 首次通过「选卡关」的卡池 = 当前已解锁的 0..N-1 号种子（`GetSeedsAvailable/GetAwardSeedForLevel/HasSeedType`，`LawnApp.cpp:2242-2273` 及 `HasSeedType`）。5-1 的池就是 **0..32 共 33 张**，从 5-2 起每关新增「上一关奖励」那 1 张。legacy 的 `seedBank.chooser.pool` 与这个集合逐一吻合（5-1..5-4、5-6..5-9）；`required=6`、`capacity=10` 与 W4 v3 同惯用。
- 5-5 不是 chooser（见 `2.5）。5-10 是 Boss 6 卡传送带（见 `2.5）。
- 5-1 池（33 张，legacy 名单与 `SeedType 0..32` 一致）：`PEASHOOTER, SUNFLOWER, CHERRY_BOMB, WALL_NUT, POTATO_MINE, SNOW_PEA, CHOMPER, REPEATER, PUFF_SHROOM, SUN_SHROOM, FUME_SHROOM, GRAVE_BUSTER, HYPNO_SHROOM, SCAREDY_SHROOM, ICE_SHROOM, DOOM_SHROOM, LILY_PAD, SQUASH, THREEPEATER, TANGLE_KELP, JALAPENO, SPIKEWEED, TORCHWOOD, TALL_NUT, SEA_SHROOM, PLANTERN, CACTUS, BLOVER, SPLIT_PEA, STARFRUIT, PUMPKIN, MAGNET_SHROOM, CABBAGE_PULT`。

| 关 | 池大小 | 相对上一关新增可用 | seedBank | 首通奖励（AwardScreen / CoinType） | legacy 现状 |
| --- | ---: | --- | --- | --- | --- |
| 5-1 | 33 | 起始池（CABBAGE_PULT 已在；尚无 FLOWER_POT 卡） | chooser 10/required 6 | FLOWER_POT（#33）；COIN_FINAL_SEED_PACKET | seeds FLOWER_POT，对 |
| 5-2 | 34 | +FLOWER_POT | chooser | KERNEL_PULT（#34）；seed packet | seeds KERNEL_PULT，对 |
| 5-3 | 35 | +KERNEL_PULT | chooser | COFFEE_BEAN（#35）；seed packet | seeds COFFEE_BEAN，对 |
| 5-4 | 36 | +COFFEE_BEAN | chooser | **WATERING CAN**；COIN_WATERING_CAN（aLevel 45 页） | **reward=null，错/缺** |
| 5-5 | —（传送带 4） | — | **conveyor** 10 槽 | GARLIC（#36）；COIN_FINAL_SEED_PACKET | seeds GARLIC 对，但池/模式错 |
| 5-6 | 37 | +GARLIC | chooser | UMBRELLA_LEAF（#37） | seeds UMBRELLA_LEAF，对 |
| 5-7 | 38 | +UMBRELLA_LEAF | chooser | MARIGOLD（#38） | seeds MARIGOLD，对 |
| 5-8 | 39 | +MARIGOLD | chooser | MELON_PULT（#39） | seeds MELON_PULT，对 |
| 5-9 | 40 | +MELON_PULT | chooser | final note（aLevel 50，Zombiefinalnote.png）；COIN_NOTE | note finalNote，对（需 v3 校验） |
| 5-10 | —（Boss 传送带 6） | — | 不适用 | 首通银向日葵 / 重玩 credits+note；COIN_AWARD_SILVER_SUNFLOWER（+3 钻石，`Coin.cpp:1191-1194`） | v3 metadata-only；禁动 |

奖励源码锚点：`AwardScreen.cpp:343-411`（5=shovel、10 note1、15 almanac、20 note2、25 car keys、30 note3、35 taco、40 note4、**45 watering can（391-395）**、50 final note（396-402）、**aLevel==1 && HasFinishedAdventure → silver sunflower（403-407）**）；`AwardScreen.cpp:255-262` IsPaperNote（50=final note）；`LawnApp.cpp:1316` HomeSecurity 在 FINISH 后发（见 `5`）。

### 2.3 屋顶逐关环境差异（不是每关同一套）

- **背景/夜昼**：41..49 = `background5.jpg`（`Board.cpp:898,5887` 等）；`StageIsNight=false` → 天降阳光开启（项目已按 terrain 推导，`LevelDefinition.cs:97-111`、`LevelInterpreter.cs:182-189`）；蘑菇默认睡。无雾、无泳池、无墓碑。
- **预置花盆列数**：5-1=5、5-2=4、5-3..5-9=3（`2.0`）。5-1 尤其关键：池里没有 FLOWER_POT 卡，只能靠开局预置盆。
- **最后一波天空空投**（每个 roof 关都有）：`SpawnZombieWave` 最后一波后设 `mRiseFromGraveCounter=200`（`Board.cpp:4969-4972`）；`Update` 递减到 0 调 `SpawnZombiesFromGraves()`（`5286-5292`）；roof 分支 → `SpawnZombiesFromSky()`（`4860-4868`）；数量/点数：**41/42 → count 2 / points 3；43/44/45 → count 3 / points 5；其余 → count 3 / points 7**（`4822-4842`）；落点格只取 **x=4..8、y=0..4**（`SetupBungeeDrop` `4793-4808`）；每格 `PickGraveRisingZombieType`（`2399-2425`，候选 NORMAL/CONE + 无墓碑时 PAIL，权重受 mZombieAllowed 零封）→ `BungeeDropZombie`（`4810-4820`）**先 AddZOMBIE_BUNGEE 再 AddZombie(被吊者)**并 `BungeeDropZombie` 绑定 `mRelatedZombieID`（`Zombie.cpp:1153-1168`）。点数 `aZombiePoints` 在该函数里实际未被用于选型（源码即如此）。
- **天空空投与 allowed 无关**：BUNGEE 是承载体，任何 roof 关的最后一波 200 tick 后都会出现 BUNGEE（即使 5-3/5-4/5-6/5-8 allowed 没写它）。
- **intro 街景与 Dave**：`StartLevelIntro` 的 Dave 分支（`CutScene.cpp:778-819`）：首通 5-1 → **1201**（`790-793`）；5-5（BungeeBlitz + adventure）→ 首通 **1301** / 重玩 **1304**（`794-797`）；5-10（final boss + adventure + 非 restart）→ **2300**（`816-819`），且 `mCrazyDaveTime += 4000`、`mBossTime=4000`（`828-853`）。其它 5-x 无专属 Dave。`CrazyDaveTime>0` 时 intro 放 TITLE_CRAZY_DAVE 主题，否则放 chooseyourseeds（`921-932`）；5-10 走 StopAllMusic（`925-928`）。
- **houseLabel**：bg5/bg6 → `PLAYERS_ROOF`（`CutScene.cpp:888-890`）；屋顶街景摆放修正 `CutScene.cpp:153-157`（`mPosY -= theGridY*2 - theGridX*7 + 30; mPosX -=5`），并禁止街景格 x=0,y=0（`239-242`）；预览容量默认 **10**（`561-569`，没有 roof 特例）；BUNGEE 预览每 type 最多 1（`537-540`）；5-5 的每个 BUNGEE 预览额外补 3 只（`FindAndPlaceZombie` `323-327`：`PlaceAZombie(BUNGEE,1,aGridY)`/`(…,2,…)`）。
- **5-5 的 BungeeBlitz 额外环境**：见 `2.5`。

### 2.4 legacy 数据逐关核对（必须改的点）

**(a) 所有 5-1..5-9 共同的 legacy 缺口（实测 9 个 JSON）**

- `schemaVersion:2`，缺 `capabilities` / `background` / `intro` / `lawn` / `readySetPlant` / `presentation.background|backgroundOffsetX|seedBankSlots` / `firstCountdownReplay`；`terrain` 只有 `{kind:roof,rows:5}`，缺 `playableRows:[0,1,2,3,4]`。
- `music.track` 全是 `mainmusic`：5-1..5-4、5-6..5-9 应 roof 曲（grazetheroof）；5-5 应 `loonboon`；5-10 不应处普通曲（pending）。
- `presentation.gameOverArt` 全是 `gameover_1_2.png`（day 风格名）；屋顶的 gameover 遮罩/画（源：`Board.cpp:6706` 用 `IMAGE_BACKGROUND5_GAMEOVER_MASK`；gameover_1_2 的命名映射在项目里未核对）→ 标记为待核/要换。
- 没有 `dave`、没有 v3 `intro`；`intro.streetZombies.types` 应按该关首通波表生成（W4 的 types 是 fog 的特例，不能照抄）。
- 无 `poolRise`、无 `fog`（不要写）；`lawn` 用 W4 模板：`{unsoddedRows:[],sodRows:[],mowerEntryTicks:550}`。
- 5-1 reward seed 名 `FLOWER_POT` 与原版 SeedType 名一致（项目 legacyId 也是 FLOWER_POT）；5-2/3/5/6/7/8 的 KERNEL_PULT/COFFEE_BEAN/GARLIC/UMBRELLA_LEAF/MARIGOLD/MELON_PULT 也一致；v3 可继续用 `seeds:[...]`（EffectiveKind 默认 seed）。
- 5-8/5-9 `allowedZombies` 比原版矩阵少 `IMP`：原版 `gZombieDefs[IMP]` `mPickWeight=0` → `CanZombieSpawnOnLevel` 恒 false → 不进随机/不进 missing，只有 `AddZombie(ZOMBIE_IMP, mFromWave)` 由 Gargantuar 投出（`Zombie.cpp:2167`）。项目 `LevelValidator.cs:260-272` 直接禁止 `pickWeight<=0` 的僵尸进 allowedZombies。**保持 legacy 不写 IMP**，并把这条 5-8/5-9 的 allowed 差记进已知 ALLOWED_DIFFS（`docs/INDEPENDENT_REVIEW17_DATA_R141.md:61` 现有 7 条）——不要用改 validator 的方式“修”。本报告不把它算通过。

**(b) 逐关确定性核对结果（5-1..5-4,5-6..5-9）**

| 关 | 波数/旗/intro 位置/算术 | 其它库内核对 | 必须额外改 |
| --- | --- | --- | --- |
| 5-1 | 10波，flag 9，BUNGEE intro@5,9，budgets 的 base/flag/intro/forced 全部一致 | allowed 3 项一致；池 33 一致；first 1800 | v3 字段；music；5-1 专属“需花盆”提示；预置 5 列盆 |
| 5-2 | 20波 flag 9,19，无 intro，一致 | allowed 5 项一致（含 POLE/PAIL/BUNGEE）；池 34 一致；first 1800 | FLOWER_POT 进 chooser 后的推荐/警告；v3；music |
| 5-3 | 20波 flag 9,19，LADDER intro@10,19，一致 | allowed 3；池 35；first 1800 | KERNEL_PULT 可玩；LADDER；投掷系统；v3；music |
| 5-4 | 30波 flag 9,19,29，无 intro，一致 | allowed 5（含 FOOTBALL/POGO/LADDER）；池 36；first 1800 | **reward 改为 WATERING CAN**；COFFEE_BEAN 可玩；v3；music |
| 5-6 | 20波 flag 9,19，CATAPULT intro@10,19，一致 | allowed 3；池 37；first 1800 | GARLIC 可玩；CATAPULT；v3；music |
| 5-7 | 30波 flag 9,19,29，无 intro，一致 | allowed 5；池 38；first 1800 | UMBRELLA_LEAF 可玩；v3；music |
| 5-8 | 20波 flag 9,19，GARGANTUAR intro@10,19，一致 | allowed 3（IMP 见上）；池 39；first 1800 | GARGANTUAR+IMP、MARIGOLD 可玩；v3；music |
| 5-9 | 30波 flag 9,19,29，无 intro，一致 | allowed 8 项与源矩阵差 IMP；池 40；first 1800 | MELON_PULT 可玩；final note v3；v3；music |

核对方法：读 legacy `waves.points.budgets` 全部项，与源码公式逐波比较 `basePoints` / `isFlag` / `plainNormals` / `pointsAfterFlag` / `pointMultiplier` / `pointsAfterMultiplier` / `introZombie` / `forcedZombies`。`missingZombies`/`spendBudget` 受随机影响，**未**当确定值核对。

**(c) 5-5 必须整段重写（legacy vs 原版）**

| 项 | legacy 5-5 | 原版（证据） |
| --- | --- | --- |
| 模式 | 普通 chooser + points | **Bungee Blitz**（`LawnApp.cpp:2136-2145`；`Board.cpp:653-660,712-715,4926-4945`；`HasConveyorBeltSeedBank` `8627-8640`） |
| seedBank | chooser 36 张（0..35） | **conveyor**（`HasConveyorBeltSeedBank==true`），4 张池：`FLOWER_POT 50`（count 0..35→1 ramp，`Challenge.cpp:1635-1638`）、`CHOMPER 25`、`PUMPKINSHELL 15`、`CHERRYBOMB 10`（`1551-1562`）；通用规则 `count>=4 → 1`、`>=3 → 5`、与上一张相同 → /2（`1661-1675`）；初始带空，`mConveyorBeltCounter=200`（`Challenge.cpp:233-238`）；速度倍率 1（`1387-1405`） |
| 波数/旗波 | 20 / [9,19] | 20 / [9,19]（一致；重玩 30） |
| 首波 | 1800 | **200**（`Challenge.cpp:233-238`） |
| 点数倍率 | 2（budgets 里乘在 afterFlag 后） | ×2（`Board.cpp:712-715`）；但旗波另有 5 BUNGEE 特例：index 9 = **仅 5 BUNGEE**（直接 continue，不产生 FLAG、不产普通、不花点）；index 19 = 先 5 BUNGEE + 旗波普通记账（base7 → plainNormals7 → 17-7-1=9 → ×2=18）+ 最终 missing/随机花；legacy 的 flag 强制列表缺这 5 只，wave9 的整个预算错 |
| allowed | ZOMBIE,CONEHEAD,BUCKETHEAD,LADDER | 同（4 项）；BUNGEE 不在 allowed 却被强制（validator `CheckZombie` 只查存在性，允许 forced 不属于 allowed；见 `LevelValidator.cs:2583-2594`） |
| 生成/空投 | 普通按波次走 | `Board::SpawnZombieWave` 的 BungeeBlitz 分支：波表里每个非 BUNGEE/非 ZAMBONI 的僵尸都经 `BungeeDropZombie` 由 Bungee 吊下（`4926-4945`）；承载体本身是 `AddZombie(BUNGEE)` |
| 音乐 | mainmusic | **loonboon**（`Music.cpp:578-580`） |
| Dave/预览 | 无 | Dave 1301（首通）/1304（重玩）（`CutScene.cpp:794-797`）；街景 BUNGEE 预览每只额外凑 3（`323-327`）；`ADVICE_BUNGEES_INCOMING` 提示见 `Challenge.cpp:2760-2762` |
| 奖励 | GARLIC（对） | GARLIC（award #36，profile 46 时 GetAwardSeedForLevel(45)=36） |

**(d) 5-10 legacy 只能当“占位元数据”**

legacy：v3、`capabilities.levelScene=false`、`terrain roof 5`、chooser 40 张、30 波 ×1、allowed 9 项、music mainmusic、reward null、`completion.finishesAdventure=true`、nextLevel 空。上述模式/数值都不是原版 5-10。**不要迁、不要改 `completion`、不要把 `capabilities` 改 true**；它要留到 Boss 里程碑（`5、`6）。

### 2.5 两个特殊关卡（必须独立建模）

**(A) 5-5 Bungee Blitz（adventure 45）**

- 判定 `LawnApp::IsBungeeBlitzLevel()`：`GAMEMODE_CHALLENGE_BUNGEE_BLITZ` 或 adventure `mLevel==45`（`LawnApp.cpp:2136-2145`）。
- 传送带：`HasConveyorBeltSeedBank()` true（`Board.cpp:8636`）→ `ChooseSeedsOnCurrentLevel()` false（`1639-1654` 先返回）；`GetNumSeedsInBank()` 10（`8656-8659`）；4 卡池及权重见上（`Challenge.cpp:1551-1562`）；通用权重规则同 4-10（`1661-1675`）；`FLOWER_POT` 的 ramp 上限 35（不是 4-10 的 0..18 LilyPad）。**若以项目现有 `conveyorMode:"weighted_pool"` 建模，要有独立的 `bungeeBlitz` 模式块而不是关卡 id 分支**（`LevelIdGate` 禁止 id 特判，见 `tools/fidelity/LevelIdGate.ps1` / 既有 gates）。
- 波次：`PickZombieWaves` 的 BungeeBlitz 分支（`653-660`）+ ×2（`712-715`）：非旗波 `spend = 2*(aWave/3+1)`；index9 只有 `5×BUNGEE` 且 `isFlag=true`；index19 强制 `5×BUNGEE` 后仍按旗波 `plainNormals=min(points,8)` 等 + 最终 missing；首通没有 intro（`GetIntroducedZombieType` 45 无）；没有 5-10 的额外 Gargantuar。`allowed` 不含 BUNGEE，但 forced BUNGEE 可写入 budgets（validator 只查僵尸 id 存在，`LevelValidator.cs:2583-2594`；composer 的 forced 直发，`WaveBudgetComposer.cs:220-228`）。
- 生成：`Board::SpawnZombieWave` BungeeBlitz 分支（`4923-4945`）用 `SetupBungeeDrop`（4..8 列/0..4 行）+ `BungeeDropZombie`；BUNGEE 自己直接 `AddZombie`；最终波 200 tick 后另一组 `SpawnZombiesFromSky`（43..45 档：count 3、points5）。
- 时间：`Challenge::StartLevel` → `mZombieCountDown=200`、`mZombieCountDownStart=200`、`mConveyorBeltCounter=200`；`InitLevel` 没有给 BungeeBlitz 预装初始卡（只有 final boss/column/invisighoul 有预装，`Challenge.cpp:130-158`）。
- 音乐 loonboon；Dave 1301/1304；houseLabel/屋顶街景修正同 roof；预览 BUNGEE 额外 3 连（`CutScene.cpp:323-327`）。
- 旧 `5-5` 的 chooser 池、budgets、firstCountdown、music 全部不可再用（`2.4c`）。

**(B) 5-10 Final Boss（pending，不在本轮）**

- 判定 `IsFinalBossLevel()`：GM FINAL_BOSS 或 adventure `mLevel==50`（`LawnApp.cpp:2155-2164`）；`PickBackground` → BACKGROUND_6_BOSS（`Board.cpp:900-903`）；`StageIsNight` 含 bg6（`8704-8712`）。
- 波次被抑制：`Challenge::UpdateZombieSpawning()` 对 final boss 立即 true（`Challenge.cpp:2653-2671`）；Boss 由 `PlayBossEnter()` `AddZombie(ZOMBIE_BOSS,0)`（`2867-2870`）；CutScene 终点 `CutScene.cpp:994,1275`；`mBossTime=4000`（`846-853`）。`PickZombieWaves` 源码仍会跑但生成波不 spawn；不要拿 legacy 30 波来验。
- 传送带：初始 `AddSeed(CABBAGE_PULT/JALAPENO/CABBAGE_PULT/ICESHROOM)`（`Challenge.cpp:130-137`, `mConveyorBeltCounter=1000`）；6 卡池 `FLOWER_POT 55 / MELONPULT 10 / JALAPENO 12 / CABBAGEPULT 10 / KERNELPULT 5 / ICESHROOM 8`（`1485-1500`）；速度 ×0.875（`1387-1391`）；空盆≤2 或≤5 时投手权重 /5 或 /3（`1640-1653`）；Boss 投 RV 时 FLOWER_POT 权重 500（`1655-1658`）；`mConveyorBeltCounter` 起始 1000（不是 200）。
- Boss：`ZOMBIE_BOSS` 首通 40000 HP / 非 adventure 60000（`Zombie.cpp:691-704`）；`UpdateBoss` `10211-10464` 管理进入/待机（三阶段 damage index → 进阶段1 立刻 bungee、进阶段2 立刻 RV）、spawn/stomp/bungees/RV/头攻击（火焰/冰球）、死亡 `BossDie 10466`；`Boss*` 辅助 `9712-10199`；相关 Board 进度条 `Board.cpp:5447-5460`（Boss HP 进度）、Boss 支持绘图/粒子/音效等。`Zombie::TrySpawnLevelAward` 5-10 首通 `COIN_AWARD_SILVER_SUNFLOWER` + 3 diamond（`Zombie.cpp:7199-7202`；`Coin.cpp:1191-1194`）。
- 结局：`LawnApp.cpp:1308-1317` SetLevel(1)、`mFinishedAdventure++`、HomeSecurity 成就；`CheckForGameEnd` `1420-1430` 首通 AWARD_FORLEVEL+成就展示，重玩 AWARD_CREDITS_ZOMBIENOTE；`AwardScreen.cpp:295-305` 与 `403-407` 分别画 credits-note 与银向日葵奖杯。`AdventureFinished` 影响 4-10 重玩 Yeti、选卡策略、商店 availability 等，未接 Boss 前不能让它自然置真。

## 3. 必须新增或变成可玩的角色与机制（原版锚点 / 项目有与缺）

### 3.1 植物（8 个，全部当前 dataOnly，只有 health 组件）

| 植物（#enum / actorId） | 原版定义与关键行为（源码锚点） | 首次可选 | 项目现状 / 缺口 |
| --- | --- | --- | --- |
| **CABBAGE_PULT** #32 P_33 | cost100/recharge750/SHOOTER/launch300/HP300（`Plant.cpp:82`）；抛投 dmg40（`Projectile.cpp:42`）；`Fire` 参数（`Plant.cpp:4682-4723`）：`aRangeX=TargetLeadX(50)-originX-30`、`mVelX=rangeX/120`、`mVelZ=rangeY/120-7`、`accZ=0.115`；`mShootingCounter=32`（`Plant.cpp:795`）；LOBBED 绕盾（`Projectile.cpp:411-414`）；`mDamageRangeFlags=13`（`Plant.cpp:616-620`）；对 Pogo(持杆)/Dolphin/Snorkel 的 range 修正（`4692-4703`） | **5-1 起全 chooser 池**（0..32 已含）；也在 5-10 Boss 带 | actors.json P_33 dataOnly；W4 只做 award 展示。**W5 第一关就需要可玩的 Cabbage-pult + 投掷系统**，不能等 5-3 |
| **FLOWER_POT** #33 P_34 | cost25/recharge750/NORMAL/launch0/HP300（`Plant.cpp:83`）；入土 100 tick 无敌 `STATE_FLOWERPOT_INVULNERABLE`（`467-472`；`UpdateFlowerPot` `1623-1627`）；有植物时盆 anim rate=0（`495-500`）；`PlantFlowerPotHeightOffset` 逐种子表（`3486-3536`）；`GetFlowerPotAt`（`Board.cpp:2153`）；屋顶种植（`2830-2837`）；预置（`CutScene.cpp:1036-1070`） | 5-1 预置（无卡）；**5-2 起进池** | P_34 dataOnly；`PlantStackRules.IsUnderPlant` 已认 `flowerPot` 组件（`PlantStackRules.cs:115-116,272-283,303-309`）但无该组件/数据；`PlantPlacementRules.cs:10-12` 明写「FlowerPot on the roof … intentionally not modelled」；无预置、无 stacking 画/offset/护盆细节 |
| **KERNEL_PULT** #34 P_35 | cost100/750/SHOOTER/300/HP300（`Plant.cpp:84`）；玉米粒 dmg20，黄油 dmg40（`Projectile.cpp:50,52`）；每次发射前 `Rand(4)==0`（1/4）切黄油：`mState=STATE_KERNELPULT_BUTTER`、隐藏 kernel 显示 butter（`Plant.cpp:798-809`）；发射时若 butter state → 用 `WEAPON_SECONDARY` 并复位（`3288-3302`）；`mShootingCounter=30`；黄油命中 `ApplyButter` → `mButteredCounter=400`（`Zombie.cpp:8524-8532`）、`PARTICLE_BUTTER_SPLAT`（`Projectile.cpp:897-905`）；玉米/黄油都属 LOBBED | 5-3 起（5-2 奖励后） | P_35 dataOnly；无投掷/黄油；`ApplyButter` 未移植 |
| **COFFEE_BEAN** #35 P_36 | cost75/750/NORMAL/launch0/HP300（`Plant.cpp:85`）；种植时必须指定一个睡着植物（`Board.cpp:2755-2769`；`PlantingPixelToGridY` 上下找 `8829-8858`）；**`Plant::IsFlying(INSTANT_COFFEE)==true`**（`Plant.cpp:5120-5123`）→ 屋顶可无需花盆（`CanPlantAt` 的 IsFlying 分支 `2810-2813` 先于 `2834` NEEDS_POT）；`DoSpecial`：正常位置的睡着植物 `mWakeUpCounter=100`、anim_crumble、`FOLEY_COFFEE`（`4388-4400`）；`UpdateCoffeeBean` 播完 loop 就 Die（`1635-1645`）；`mDoSpecialCountdown=100`（`437-439`） | 5-4 起 | P_36 dataOnly；无睡眠/唤醒/可种在睡植物；IsFlying 的屋顶免盆特例必须照做 |
| **GARLIC** #37 P_37 | cost50/750/NORMAL/launch0/ **HP400**（`Plant.cpp:86,307-309`）；僵尸吃它时：`mYuckyFace` 状态机（`Zombie.cpp:4851-4860` 首口起；`UpdateYuckyFace` `4741-4828`：counter==70 显示 yuck、==170 换行、>270 复原；换行只看相邻行是否可走 + 同池/陆类别，两端可走则 `SetRow(Rand(2)==0 ? +1 : -1)`，单边按单边，两边都不可走 assert（原版即如此））；`EatPlant` 的 chew 在 yuck 早期被跳过（`6658,7041` 等） | 5-6 起 | P_37 dataOnly；无 yuck 状态/换行/garlic 专属血量 |
| **UMBRELLA_LEAF** #38 P_38 | cost100/750/NORMAL/launch0/HP300（`Plant.cpp:87`）；`DoSpecial` → state TRIGGERED、`mStateCountdown=5`、`PlayBodyReanim(anim_block,hold,rate22)`（`Plant.cpp:4351-4361`）；`UpdateUmbrella` TRIGGERED→REFLECTING→播完 NOTREADY，且期间 render order 临时改 PROJECTILE 层（`1647-1667`）；`Board::FindUmbrellaPlant`（`Board.cpp:9267-9279`）以植物格为中心 ±1（3×3）；Bungee 落地 `altitude<=40` 有伞 → `DoSpecial`、BUNGEE 转 RISING、`mHitUmbrella=true`（`Zombie.cpp:1303-1316`）；抛投命中时若伞 REFLECTING → 弹开粒子 + Die（`Projectile.cpp:599-616`）；Lob 命中植物处先查伞（同段） | 5-7 起 | P_38 dataOnly；无伞状态/3×3 拦截/反射；挡 Bungee 与篮球都依赖 |
| **MARIGOLD** #39 P_39 | cost50/recharge **3000**/NORMAL/launch **2500**/HP300（`Plant.cpp:88`）；`UpdateProductionPlant`（`1005-1075`）：`mLaunchCounter` 到 0 → `RandRangeInt(launchRate-150, launchRate)=[2350,2500]`（`1035`），`Rand(100)<10 ? COIN_GOLD : COIN_SILVER`（`1058-1061`），`FOLEY_SPAWN_SUN`；最终波开始后状态 `STATE_MARIGOLD_ENDING` countdown=6000 然后停（`1013-1022`） | 5-8 起 | P_39 dataOnly；无产币/ending 状态；coin silver/gold 基础已有 |
| **MELON_PULT** #40 P_40 | cost300/750/SHOOTER/300/HP300（`Plant.cpp:89`）；西瓜 dmg80（`Projectile.cpp:43`）；`IsSplashDamage`（`392-401`）对 MELON/WINTERMELON/FIREBALL 为 true → `GetDamageFlags` 改 `DAMAGE_HITS_SHIELD_AND_BODY` 而**不是**绕盾（`407-414`）；`DoSplashDamage`（`462-509`）：溅射 = dmg/3 = 26，对同格目标直接 80，对其它 `IsZombieHitBySplash` 目标（行差 ≤1、同 rect overlap≥0、`EffectedByDamage(13)`）26，最大 80×7 上限；`mShootingCounter=36`（`Plant.cpp:796-797`）；抛物线参数同 `4682-4723` | 5-9 起 | P_40 dataOnly；无抛投/溅射/melon 粒子 |

不在 W5 必需范围：P_41..P_49（Gatling/Twin/Gloom/Cattail/WinterMelon/GoldMagnet/Spikerock/Cob/Imitater）——5-1..5-9 chooser 池最大是 0..39，不含它们；5-10 Boss 池也只有 FLOWER_POT/MELONPULT/JALAPENO/CABBAGEPULT/KERNELPULT/ICESHROOM。

### 3.2 僵尸（5 个新，全部 dataOnly；Boss 后续）

| 僵尸（#enum / actorId） | 原版数据（`Zombie.cpp`） | 首现/强制 | 核心机制（源码锚点） | 项目现状 |
| --- | --- | --- | --- | --- |
| **BUNGEE_ZOMBIE** Z_21 | `104`：start41、firstWave10、value3、weight1000；init `304-342`：body450、altitude=3000+Rand(0,150)、`PickBungeeZombieTarget(-1)`、DIVING；render layer GRAVE_STONE+7；rect(-20,22,110,94)、attackRect 0 | allowed：41,42,47,49,50；首现 5-1（intro@5,9）。**另：所有 roof 关 final 空投载体 + 5-5 全部波** | `PickBungeeZombieTarget` `1090-1151`（全格权重 1/有植物 10000、跳过 grave/dirt、不抢最后一只 sun-producer 等、`BungeeIsTargetingCell`）；`BungeeStealTarget` `1234-1250`（`GetTopPlantAt(TOPPLANT_BUNGEE_ORDER)`；不能偷 COBCANNON/GRAVEBUSTER；标记 `GETTING_GRABBED_BY_BUNGEE`、render order 改 PROJECTILE 层）；`BungeeLiftTarget` `1252-1290`（onBungee=RISING_WITH_BUNGEE、FOLEY_FLOOP、plant anim rate=0.1）；`BungeeLanding` `1292-1339`（altitude>40 返回；伞检查；无 related → AT_BOTTOM counter=300）；`UpdateZombieBungee` `1341-1400`（DIVE altitude-=8、SCREAM 阈值、AT_BOTTOM→grab→loop→lift→RISING+=8→600 die；BUNGEE_CUTSCENE）；`BungeeDropZombie` `1153-1168`；`BungeeDropPlant` `7384-7403`；`BungeeDie` `7405-7424`（顺手杀目标植物）；`EffectedByDamage` 只 AT_BOTTOM/GRABBING 可受伤（W4 报告） | Z_21 dataOnly，`reanim.body` 空；无 target/steal/lift/related drop；`IActorHost` 无 bungee 接口；`reanim/json/Zombie_bungi.json` 已在 slice |
| **LADDER_ZOMBIE** Z_22 | `105`：start43、firstWave10、value4、weight1000；init `291-302`：body500、shield LADDER 500、attackRect(10,0,50,115)、`PHASE_LADDER_CARRYING`、StartWalkAnim(0)、AttachShield | allowed：43,44,45,47,49,50；首现 5-3（intro@10,19） | `UpdateLadder` `4074-4109`：CARRYING 且有可搭目标 → PLACING(anim_placeladder)；播完后 `AddALadder` + `mUseLadderCol` + `mZombieHeight=HEIGHT_UP_LADDER` + DetachShield；`CanTargetPlant` 梯子目标规则 `6389-6406`：**只对 WALLNUT/TALLNUT/PUMPKINSHELL 搭梯**（格子已在地梯则 false）；不是这些时照常吃；`UpdateClimbingLadder` `4404-4433`：mAltitude+=0.8、`mPosX-=0.5`(若 velX<0.5)、到 90 后 FALLING；**所有僵尸** `EatPlant` 遇梯子不走吃→停吃→在 NORMAL 高度且 col 未用则 UP_LADDER（`7044-7055`）；Polevaulter 遇梯也先爬（`1712-1727`）；Digger 忽略（`7044`）；植物死亡时清梯（`Plant.cpp:4946-4953`）；`Board::AddALadder` `482-490`（render order PLANT layer+800）；`GridItem::DrawLadder` `403-410`（`IMAGE_REANIM_ZOMBIE_LADDER_5` x+25,y-4,scale0.8）；磁铁可吸已放梯子（W4 `World4Magnet` 已备接口） | Z_22 dataOnly、reanim.body 空；**无 placed ladder GridItem**（`IActorHost.cs:453-466` 无 live store；`World4Magnet.cs:127-131` 注释；`ArmorRules` 只有 ladder shield 数值）；`reanim/json/Zombie_ladder.json` 已在 slice |
| **CATAPULT_ZOMBIE** Z_23 | `106`：start46、firstWave10、value5、weight1500；init `473-488`：body850、mSummonCounter=20、anim walk/idle、rect(0,-13,153,140) | allowed：46,47,49,50；首现 5-6（intro@10,19） | `UpdateZombieCatapult` `1579-1645`：normal 且 `mPosX<=650` 且 `FindCatapultTarget()` 且 summonCounter>0 → LAUNCHING(counter300,anim_shoot)；动画 timed .545 → `ZombieCatapultFire`；loop 后 summonCounter-- → 隐藏 4 个篮球 track；0 回 walk/normal，否则 RELOADING(anim_idle)，counter0 再找目标；`FindCatapultTarget` `1559-1577`：同行、`mX>=plantX+100`、!NotOnGround、!IsSpiky、取最小 col 的 `GetTopPlantAt(CATAPULT_ORDER)`；`ZombieCatapultFire` `1527-1557`：origin mPosX+113,mPosY-44，BASKETBALL(dmg75) LOBBED：`velX=-(origin-targetX-20)/120`（≥40）、`velZ=(targetY-originY)/120-7`、`accZ=.115`；命中植物按投射物伤害扣植物血；Umbrella 可弹；篮球在 `UpdateLobMotion` 的 collision/ground 规则（`Projectile.cpp:546-553,579-624`） | Z_23 dataOnly（`reanim.body=Zombie_catapult` 有填），有 health/armor/walker，但无 catapult 组件；无 `PROJECTILE_BASKETBALL` 的抛投行为 |
| **GARGANTUAR** Z_24 | `107`：start48、firstWave15、value10、weight1500；init `416-459`：body3000、width/height180、animFrames24、posX=800+45+Rand(10)、rect(-17,-38,125,154)、attackRect(-30,-38,89,154)、render offset8、hasObject=true；**首现关 48 强制 `Rand(100)` 不抽（杆外观 variant 0）**；其他关 10%→2 /25%→1（`431-440`） | allowed：48,49,50；首现 5-8（intro@10,19） | `UpdateZombieGargantuar` `2085-2291`：SMASHING 动画 .64 → `SquishAllInSquare(col,row,ATTACKTYPE_CHEW)`（整格一层全灭，不是普通啃），thump + shake；血<一半 且 hasObject 且 `mPosX-360>40` → THROWING；动画 .74 → 造 IMP（`2167`）并设 `mPosX-133/mPosY`、altitude88、`PHASE_IMP_GETTING_THROWN`、`velX=3`、`velZ=0.5*(throwDist/velX)*THROWN_GRAVITY`；**roof 特判**：throwDist-=180、min=-140（`2172-2176`）、rand 100 修正（`2181-2184`）；SMASHING 也会受 Spikerock 反伤 `2108-2116` | Z_24 dataOnly、reanim.body 空；无 gargantuar/imp 组件；`Zombie_gargantuar.json` 已在 slice |
| **IMP** Z_25 | `108`：start48、firstWave1、value10、**weight0**；body 在 adventure 默认 270（只有 IZombie 才设 70，`Zombie.cpp:680-689`） | **只能由 Gargantuar 投出**（`2167`）；不在任何波池随机；allowed 矩阵 48..50 有 IMP 但 weight0 被 CanSpawn 屏蔽 | `UpdateZombieImp` `2293-2320`：THROWN 时 `velZ-=THROWN_GRAVITY; altitude+=velZ; posX-=velX; 追行 Y；altitude<=0 → LANDING(anim_land)`；LANDING 播完 → normal；Gargantuar 投掷初值 `2212-2213`；`EffectedByDamage` 在 THROWN/LANDING 的免疫（`8075-8076,8143` 等） | Z_25 dataOnly、reanim.body 空、**health=70 是 IZombie 值，不是冒险值 270**；无 imp 投掷/落地状态 |
| BOSS Z_26 | `109`：start50、weight0；body 40000（adventure）/60000；`Zombie.cpp:691-704` | 5-10 专属（pending） | `UpdateBoss` `10211-10464`、`Boss*` `9712-10199`、`BossDie 10466`；Board 进度条 `Board.cpp:5447-5460` 等 | Z_26 dataOnly；无 boss 系统；旧 `Zombie_boss.json`/`Zombie_Boss_driver.json` 资产在 slice 但无行为 |

已有（W4 已验证可复用）的 W5 allowed 僵尸：ZOMBIE(Z_01)、CONEHEAD(Z_02)、BUCKETHEAD(Z_03)、POLE_VAULTING(Z_05)、FOOTBALL(Z_08)、JACK_IN_THE_BOX(Z_16)、POGO(Z_19)（均 `status=implemented`）。W5 不需要 DANCER/SNORKEL/DIGGER/BALLOON/YETI 等。

### 3.3 系统级新机制与项目现状（精确 file/line）

| 机制 | 原版事实（PvZ 锚点） | 项目现状 [D] / 缺口 |
| --- | --- | --- |
| **屋顶坐标/坡度** | `PixelToGridX/Y` `Board.cpp:8862-8918`；`GridToPixelY` `8959-9002`：roof `y = row*85 + (x<5 ? (5-x)*20 : 0) + 80 - 10`，仅当 `mGridSquareType==HIGH_GROUND` 才 -30（roof 不会）；roof `PixelToGridY`：`x<5` 时 `y -= (4-x)*20`，再 `clamp((y-80)/85,0,4)`；`GetPosYBasedOnRow(x,row)` `8943-8957`：`GridToPixelY(8,row)+max(0,(440-x)*0.25)` | `BoardGeometry.cs:61-76` roof 减 30（`IsHighGround(x>=4)`）、`88-120` 反函数用 `(5-x)*20` 又 `+30`、`174-176 IsZombieOnHighGround`；`ProjectileShadow.cs:64-71,81-95` 也用该假设。**需要先纠正并用 source 值做逐格测试**。`BoardGeometry.cs:31 RowsFor Roof=5` 正确、`:53 StageIsNight` 不含 Roof 正确 |
| **屋顶状态/舞台** | `StageHasRoof` 含 bg5+bg6 `8729-8732`；屋顶白天、无墓碑、无 pool | `LevelInterpreter.cs:595` 只把字符串映射成 `TerrainKind.Roof`；`LevelScene.cs` 无 roof 分支（grep 0 命中），无 bg5 贴图/遮罩/绘制代码；`BoardGeometry.StageIsNight(Roof)=false` 已对；项目层没有 `StageHasRoof` 谓词（仅 terrain==Roof） |
| **花盆种植/叠层/预置** | `CanPlantAt` `Board.cpp:2730-2840`；`GetPlantsOnLawn` 四槽 & `GetTopPlantAt`（`2153,2167-2275`）；FLOWERPOT 入土无敌 100（`Plant.cpp:467-472`）；有植物盆 anim rate 0（`495-500`）；`PlantFlowerPotHeightOffset` `3486-3536`；`PlantDrawHeightOffset`；预置列 `CutScene.cpp:1036-1070`；飞行植物 Coffee 免盆 `Plant.cpp:5120-5123` + `Board.cpp:2810-2813` 先于 pot gate；Spikeweed 屋顶必须 `PLANTING_NEEDS_GROUND`（`2814-2820`） | `PlantStackRules.cs:115-116` 已把 `HasComponent("flowerPot")` 当 Under；`243-270` 的 BungeeOrder/CatapultOrder；`272-283` HasFlowerPotInCell、`303-309`；但 `PlantPlacementRules.cs:10-12` 明确**没有 FlowerPot/roof 模型**（`CanPlant` 无 roof 参数、无 needs-pot）；actors.json P_34 只有 health（无 flowerPot 组件）；无预置花盆；LevelRuntime 无盆槽/画高偏移 |
| **屋顶清扫车 / LawnMower** | `InitLawnMowers` `Board.cpp:1616-1637`：`StageHasRoof() && !mPurchases[STORE_ITEM_ROOF_CLEANER]` 直接 return（**未购买则屋顶完全没有 mower**）；`LawnMowerInitialize` `LawnMower.cpp:32-87`：roof → `LAWNMOWER_ROOF` + `REANIM_ROOF_CLEANER`，scale .85；`Update` `180-275`（速度 3.33、沿 slope 重取 Y、MowDown、BUNGEE 不能主动触发、chomp）；`Draw` `277-369`（roof shadow/ready/triggered 偏移）；`StoreScreen.cpp:256-259` availability（未完成冒险时 Level<42 不可用）、`909` 价 300；`CutScene.cpp:386-389` 预载 RoofCleaner | `store.json` 已有 `ROOF_CLEANER`（page0 slot3 cost300 icon roofCleaner availability minLevel42/orAdventureFinished）与图标资源；`StoreCatalog.cs:11` 注释；但 `LevelRuntime.Mowers.cs:89-116 InitializeMowers` 只按 `Plan.PlayableRows` 建 mower，没有 roof 分支/没有检查 `RoofCleanerOwned`；`MowerRuntime.cs:10-36` 只有 PoolCleaner 字段没有 Roof 类型；`LevelRuntime.cs:350 PoolCleanerOwned` 无 `RoofCleanerOwned`；startup_slice 无 `RoofCleaner.json` 与贴图（`PoolCleaner.json` 在；`RoofCleaner` 只在 work/pvz_research/rebuild/r6_en 的 reanim/compiled+源图里）。需要：新 mower 类型/数据、购买门、预载/画/影子/斜坡 Y |
| **天空空投（roof 取代 graves）** | `SpawnZombiesFromGraves` roof 分支 `Board.cpp:4860-4868`；`SpawnZombiesFromSky` `4822-4858`；`SetupBungeeDrop` `4793-4808`；`BungeeDropZombie` `4810-4820`；`mRiseFromGraveCounter=200` on final wave `4969-4972` + `5286-5292`；`SpawnZombieWave` 的 BungeeBlitz 分支 `4926-4945` | `LevelRuntime.GraveRise.cs` 只有 pool 升起（W4）；无 roof 分支/无 sky spawn/无 final-wave 200 tick 的 roof 解释（W4 `poolRise` 是 `PoolRise.Count`）。需要新增通用 roofSkyDrop 行为（或用数据开关）：最终波后 200 tick、按 mLevel 档位 count/points、4..8 列×0..4 行、每次 BUNGEE+被吊者；5-5 每波走 BungeeBlitz 空投生成 |
| **抛射物 LOBBED / 黄油 / 西瓜溅射** | `Projectile.cpp:39-54` 定义；`89-92` roof `x<480` shadow -12；`403-426` flags；`428-509` 溅射；`511-640` `UpdateLobMotion`（`mVelZ+=accZ; pos += vel`；rising 时 basketball/cobbig 不判碰撞；age>20 后 minCollisionZ：butter -32、basketball 60、melon -35、cabbage/kernel -30、cobbig -60，pool +40；groundZ=80；命中植物/僵尸/落地；umbrella 反射）；`825-940 DoImpact`（卡/瓜/油 splat 粒子、butter `ApplyButter`）；`Plant.cpp:4682-4723` 参数 | grep proj src：`Lob|LOBBED` **0 命中**；没有 z/velZ/accZ 的抛投运动与命中；`actors.json projectiles` 只有 8 个（无 CABBAGE/KERNEL/BUTTER/MELON/BASKETBALL）；P_33..P_40 全 dataOnly。需要通用 `MOTION_LOBBED`（shadow slope 已有 `ProjectileShadow`，但须修正几何）、`ApplyButter`/`mButteredCounter`、melon splash、cabbage/kernel/butter damage 与 flags、roof spawnX<480 -12（`ProjectileShadow` 已有类似逻辑） |
| **梯子 GridItem + 攀爬** | `Board::GetLadderAt` `440-443`；`AddALadder` `482-490`；`GridItem::DrawLadder` `403-410`；`Zombie::UpdateLadder` `4074-4109`；`UpdateClimbingLadder` `4404-4433`；`CanTargetPlant` `6389-6406`；`EatPlant` `7044-7055`；Polevaulter `1712-1727`；`Plant::Die` 清梯 `4946-4953`；magnet 吸已放梯 `Plant.cpp:2149` 等 | `IActorHost.cs:453-466 MagnetLadders` 默认空并注明「project 没有 live ladder grid store（LADDER_ZOMBIE dataOnly 且不在 W4 allowed）」；`World4Magnet.cs:127-131` 同；除 magnet 的 `MagnetLadderItem` record 外无 ladder grid/绘制/攀爬。需新增：GridItem_LADDER 数据、画、被紫卡/爆炸/植物死亡清除、`mUseLadderCol`/`HEIGHT_UP_LADDER`/`mZombieHeight`、Placing 动画等 |
| **BungeeBlitz 模式（5-5）** | 见 §2.5 A；`IsBungeeBlitzLevel` `LawnApp.cpp:2136-2145`；`PickZombieWaves` `653-660,712-715`；`SpawnZombieWave` `4926-4945`；conveyor pool `Challenge.cpp:1551-1562`；倒计时 `233-238`；music `578-580`；Dave `CutScene.cpp:794-797`；preview `323-327` | 项目 `LevelDefinition.cs` 无 bungeeBlitz/任何相关字段（grep 0）；`MinigameModes` 仅 `wallnut_bowling/whack_a_zombie/little_trouble/scary_potter`（`1621`）；`ConveyorModes` 只有 `weighted_pool`（`1624`）。需要新通用 mode 数据块 + validator/interpreter + LevelRuntime 波次/生成 hook + 传送带 ramp（现有 `countWeightRamp`,`crowdWeightRule`,`lastCardHalfWeight` 可复用；但空投生成与旗波特例是新代码） |
| **屋顶抛物修正** | `Plant::Fire` `4682-4723`；`ZombieCatapultFire` `1527-1557`；`ProjectileInitialize` roof shadow `89-92`；Gargantuar 投掷 roof 修正 `2172-2176`；被吊植物 roof draw +10 `5576-5579` | 同上有/缺：`ProjectileShadow.cs` 已有 roof `spawnX<480 -12` 等但建在错误 `BoardGeometry` 上；无其它 |
| **W5 专属剧情/入场** | Dave：5-1 首通 1201、5-5 1301/1304、5-10 2300（`CutScene.cpp:790-819`）；houseLabel `PLAYERS_ROOF` `888-890`；roof 街景修正 `153-157,239-242`；预览容量 10 `561-569`；Bungee 预览 3 连 `323-327`；预置盆 `594-612,1036-1070` | 4-x v3 `intro`/`dave` 数据格式可复用（`4-1.json`: intro.camera/streetZombies/houseLabel/music/hugeWaveSound/sirenSound; dave.variants[].when.firstAdventure）；但值必须按 roof 重建（houseLabel.textKey=`PLAYERS_ROOF`、types 来自该关波表、street placement 修正等）。**屋顶 intro 的 camera keyframes / 具体 duration 数值未从源码直接读出，需实测/后续核对 [?]** |
| **奖励与结局** | Watering Can：`Zombie.cpp:7223-7226`（COIN_WATERING_CAN）、`AwardScreen.cpp:391-395`（aLevel45 FOUND_WATERING_CAN/WATERING_CAN/WATERING_CAN_DESCRIPTION + IMAGE_WATERINGCAN）；Silver Sunflower：`AwardScreen.cpp:403-407`（WIN_MESSAGE1/SILVER_SUNFLOWER_TROPHY/WIN_MESSAGE2 + IMAGE_SUNFLOWER_TROPHY cel0 0.7）；`Coin.cpp:933,1191-1194`；成就 HomeSecurity/Grounded（`LawnApp.cpp:1316,1386-1390`） | `LevelVocab.RewardKinds` 仅 `seed,trophy,note,shovel,almanac,carkeys,taco`（`LevelDefinition.cs:1630`）→ 无 watering can/silver sunflower；无对应 reward 分支；startup_slice images 有 `Zombiefinalnote.png`、`WateringCanGold.png`、`trophy_hi_res.png`，但**无 `WateringCan.png`、无 `Sunflower_trophy.png`、无 bg5/bg6**（原版可在 `work/pvz_research/rebuild/r6_en/en/images` 与 EN 目录提取）；项目无成就系统（grep `Achievement` 仅 Zombologist 日志/`Grounded` 是 sun 字段）：无 HomeSecurity/Grounded 授予、无 `mCatapultPlantsUsed` 追踪（需新增；`Grounded` 条件 `StageHasRoof && !HasConveyorBeltSeedBank && !catapultUsed`，5-5 传送带不给、5-10 Boss 传送带也不给） |
| **音乐/音频资源** | roof tune = mainmusic order 0xB8（`Music.cpp:289-294`，burst scheme 1 含 roof `390-392`）；5-5 loonboon `578-580`；5-10 FINAL_BOSS `576-577` | `src/UI/Audio/AudioDirector.cs:59-70 MusicTracks` 有 mainmusic/nightmusic/loonboon/conveyer/crazy_dave/fog_rigormormist/cerebrawl 等，**无 roof/grazetheroof**；`music_schemes.json` 只有 mainmusic/waterygraves_pool/nightmusic/fog_rigormormist 四个 tune；startup_slice/sounds/bgm 有 loonboon 等但**无 graze-the-roof 段**（fog 已按 `bgm_layers_fog` 分层渲染先例，roof 需从 mainmusic.mo3 order 0xB8 切 loop，可能同样做 layers）。5-5 的 loonboon.ogg 已有，可直接用 |
| **屋顶视觉/杂项** | `WalkIntoHouse` roof 分支 `Zombie.cpp:9684-9705`（pos=(-180,250), HEIGHT_IN_TO_CHIMNEY, render layer GRAVE_STONE,0,2 等）→ `UpdateZombieChimney` `9633-9639`；`DoDaisies` 屋顶跳过 `9049-9050`；被吊植物 roof draw +10 `5576-5579`；`DrawBungeeTarget` `5588+`；Projectile roof shadow -12 `Projectile.cpp:89-92`；Bungee render layer GRAVE_STONE+7 | 项目无 roof 绘制/无 chimney walk-in；`ProjectileShadow.cs` 的 roof 分支建在错误几何上；`LevelScene.cs` 中 roof 0 命中。必须按 W4 呈现层（LevelScene/ActorSceneBridge）补，或至少作为每关验收的一部分 |

## 4. 与 W4 schema3 迁移的最小步骤和依赖

### 4.1 当前全 50 关状态（起点快照）

- `docs/CURRENT_CAPABILITIES.md:19-22`：50 总、可路由 40（1-1..4-10）、待迁移 10；schema v2×9（5-1..5-9），v3×41（含 5-10 metadata-only）；`levelScene` true×40、false×1（5-10）、缺省×9。
- `CURRENT_CAPABILITIES.md:151` `roof_pool_fog_content` = `pending`（含「Boss 运行时尚未接入，最终关的结局元数据不自动赋予执行资格」）。
- 路由硬门 `LevelSceneRoute.cs:30-53`：schema≥3、handler 在 `ImplementedHandlers`（仅 `adventure`）、`capabilities.levelScene==true`、`LevelInterpreter.Interpret` 成功；无关卡白名单。`docs/R141_RELEASE.md:70-74` 记录 4-10 通关后请求 5-1 只得到 rebuild-in-progress（`_notMigrated=true`、runtime null）；5-1..5-10 仍不可玩。
- 门禁/元数据测试锚：`CapabilityReportTests.cs:78-108`（expectedRouted.Length==40，5-10 必须 false）、`125-126`（actor counts 32/49、19/33）；`LevelRoutingTests.cs:101-143`（v2 9 关 pending + 5-10 cap false + finalPlan interp 可用）；`DataCrossValidatorTests.cs:106-109`（40 baseline）；`AdventureCompletionR41Tests.cs:24-52,101-131`（仅 5-10 flagged、natural chain 止于 legacy 5-1）；`Dev/AdventureFinishR41Probe.cs:227-241,474,494-531`（5-10 pending boot leaves profile untouched、direct settlement probe 只证明 metadata）。

### 4.2 每关数据迁移的通用最小清单（5-1..5-9）

1. `schemaVersion: 3`（仅此不够路由）。
2. `terrain`: `{kind:"roof", rows:5, playableRows:[0,1,2,3,4]}`。不要加 `fog`/`poolRise`/`stormyNight`。
3. `capabilities: {levelScene:true}` **只在该关纵向切片验收通过后**才置；实施过程中可以先写 false/缺省（route 仍 pending）。
4. `background`: `{texture:"background5.jpg", offsetX:?, offsetY:0, cameraX:0}` 与 `presentation.background:"background5.jpg"`、`presentation.backgroundOffsetX:?`；**不要照抄 4-x 的 -220（那是 fog 的偏移，待核）**；`presentation.seedBankSlots`：普通 chooser=6、5-5 conveyor=10；`presentation.gameOverArt` 待换 roof 图。
5. `lawn`: `{unsoddedRows:[], sodRows:[], mowerEntryTicks:550}`（W4 模板；roof 的 mower 有无由 RoofCleaner 购买/运行时决定，不靠数据行）。
6. `readySetPlant`: 同 W4 v3 模板 `{enabled:true,durationTicks:1830,cue:"readysetplant.ogg",x:400,y:324,bannerReady:"StartReady.png",bannerSet:"StartSet.png",bannerPlant:"StartPlant.png"}`（roof 具体 tick 未单独核 [?]）。
7. `intro`: 新建 roof 版：`houseLabel.textKey="PLAYERS_ROOF"`；`streetZombies.types` 来自该关首通波表（容量 10；Bungee 1 per type；5-5 额外 3 连），camera keyframes/hideTracks/music 等按 W4 v3 schema 填（**数值需捕获，不要拿 4-1 的值**）；intro 阶段音乐 chooseyourseeds，战斗曲在 `music`；`hugeWaveSound`/`sirenSound` 沿用 W4。
8. `music`: roof 关 `track:"grazetheroof"`（新 id，见 §3.3 音频行）、`loopOffsetSeconds` 待从 mainmusic order 0xB8 对应段计算；5-5 `track:"loonboon"`。
9. `dave`: 5-1 `variants:[{id:"first-1201",when:{firstAdventure:true},startKey:1201,hooks:[]}]`；5-5 两条（firstAdventure true→1301；否则→1304），写法参照 `4-1.json` 的 `first-801` 与 `4-10.json` 的 stormy 变体；其它 5-x 无。
10. `allowedZombies` 保留 legacy（注意 §2.4 IMP）；`waves.count/flags/points/budgets` 保留经核对的骨架；补 `firstCountdownReplay`（普通 1800；5-5 200）。intro 已经写在 budgets 的 `forcedZombies`（`WaveBudgetComposer.cs:184-279` 用 `forcedZombies+missingZombies` 直发，没有自动 intro 逻辑；5-1..5-9 legacy 没有 `waves.points.introduction`，与 4-1..4-9 相同）。
11. `reward`: 5-4 加 Watering Can 的 reward 数据（kind/新名、award 文案 key、IMAGE_WATERINGCAN 资产/绘制），其它 seed/note 沿用；`nextLevel` 链保持 5-1→...→5-10 不变；5-10 的 `nextLevel=""` 不填。
12. `presentation` 保留 `showShovel:true, seedBankSlots`；`ui.label` 沿用 Level 5-x；所有 chooser.pool 目前与源码一致。

### 4.3 运行时/解释器层面的数据契约要点（迁移时不要只改 JSON）

- **波次预算执行**：`WaveBudgetComposer.cs:184-279` 用 `forcedZombies` + `missingZombies` 直发，再按 `spendBudget` 与 allowed 权重（`PickWeight>0`、`FirstAllowedWave<=Index+1`、`Value<=points`）花点；没有自动 intro 逻辑。`waves.points.introduction` 也有解释器路径（`LevelInterpreter.cs:1219-1249`），4-1..4-9 也未用；沿用 W4 的 budgets 做法。**5-5 的旗波特例不能靠预算表达，必须增加模式分支。**
- 波次 validator：`isFlag` 与 `flagWaves` 一致（`LevelValidator.cs:896-901`）；`spendBudget>=0`（`:880-884`）；`pointsAfter*` 可为负但上限 1e6；`forced+missing<=MaxZombiesInWave`（`:886-891`）；forced 引用的僵尸只需存在（`:2583-2594`），不要求在 allowed 内。
- **传送带**：现有 `weighted_pool`（`LevelDefinition.cs:1624`；`4-10.json.conveyor` 模板）可复用于 5-5 的 4 卡池（`slotCapacity/spawnIntervalTicks.byOnBeltCount/pool[cardId,weight,countWeightRamp]/crowdWeightRule/lastCardHalfWeight/entryOffsetX/spacingPx/slideTicksPerPixel`），但旗波强制 5 Bungee / 空投生成是 mode 行为。5-5 的 `seedBank` 必须 `{mode:"conveyor",capacity:10}`、`conveyorMode:"weighted_pool"`、`conveyor.startCountdownTicks=200`。
- **5-5 新数据块**：建议仿照 `stormyNight/scaryPotter/minigameMode` 的通用模式声明（例如新 `bungeeBlitz:{enabled:true,...}` 或新 `minigameMode` 值）而不是写 `levelId=="5-5"`（`LevelIdGate` 禁止）；validator/interpreter/LevelRuntime/LevelVocab 同步接。名字由实现轮定；这是 scope 建议，不是已定 schema。
- **关卡 id 门禁**：`tools/fidelity/LevelIdGate.ps1`（W4 gate 166 files PASS）要求 generic 层不出现 `5-1` 等 id 字面量；所有新模式走数据字段。

### 4.4 需要同步更新的门禁/元数据（只在对应关真实变绿之后）

- `src/Data/Levels/5-*.json`（逐关，按里程碑）。`docs/CURRENT_CAPABILITIES.md` 与 `.json` 用 `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --write` 重生成（`--check` 必须过）；`src/Data/GameData/capabilities.json` 的 `roof_pool_fog_content` 状态/证据同步改并重生成。
- 测试硬编码：`CapabilityReportTests.cs` 的 40→新增数、`Assert.DoesNotContain("5-10")` 保留、actor implemented 计数；`LevelRoutingTests.cs:101-143` 的 v2 循环、`IsImplemented("5-1")`/5-9 等；`DataCrossValidatorTests.cs:106-109` 的 40 baseline；`AdventureCompletionR41Tests.cs:122-130` 的自然链终点（5-1..5-9 路由后终点变为 5-10；5-10 仍 false）；`Dev/AdventureFinishR41Probe.cs` 相关行视是否改到 5-10 而定。**这些是验收后同步，不是现在改。**
- `validate-data` 期望 `levels=50 ... crossIssues=0`（`docs/W4_INTEGRATION_GATES_R141.md:49` 原文）；`tools/fidelity/CoordinateGate.ps1`/`LevelIdGate.ps1` 继续 PASS。

### 4.5 依赖关系（谁必须先谁）

```
屋顶底图/几何/花盆/空投基座  (所有 5-1..5-9 的前置)
   ├─ Cabbage-pult(投掷系统) ─┐
   ├─ BUNGEE ─────────────────┴─ 5-1 (预置盆 + FLOWER_POT 奖励)
   │                              └─ 5-2 (FLOWER_POT 进池/选卡推荐)
   ├─ KERNEL_PULT + butter ─────── 5-3 (LADDER)
   ├─ COFFEE_BEAN + WateringCan ── 5-4
   ├─ BungeeBlitz 模式/4卡传送带 ── 5-5 (依赖已完成的 BUNGEE/花盆/传送带基础)
   ├─ GARLIC + CATAPULT ────────── 5-6
   ├─ UMBRELLA_LEAF ────────────── 5-7
   ├─ GARGANTUAR/IMP + MARIGOLD ── 5-8
   └─ MELON_PULT + finalNote ───── 5-9
5-10 Boss/银向日葵/成就/AdventureFinished ── 最后独立里程碑（本轮 out）
```

每关的「奖励植物」属于**下一关**的开池前置：先实现植物可玩，再打开下一关；本关奖励展示可同关一起做，但奖励解锁/卡包验证后才切下一关。

## 5. 禁区（本轮明确不改、不声称）

- **5-10**：不改 `capabilities.levelScene`（保持 false）、不改 `completion.finishesAdventure`、不把它迁成 roof/chooser/30 波、不实现 Boss（ZOMBIE_BOSS 仍 dataOnly）。不出现在任何「已迁移」清单；不因 5-1..5-9 路由而顺带把 5-10 打开。
- **AdventureFinished / 通关结算**：`completion` 已是通用机制（`AdventureFinishR41Probe` 证明 metadata-only 可加载/结算），但现网 50 关没有任何可玩的 `finishesAdventure=true`；不要用 5-1..5-9 的新路由让 `AdventureFinished` 自然置真，也不要改 `UserProfileStore`/`SeedChooserPolicy`/4-10 Yeti replay 来“预演”它。5-10 的银向日葵（`COIN_AWARD_SILVER_SUNFLOWER`）/credits 页面不在 W5 数据迁移范围。
- **成就**：`HomeSecurity`（完成 Adventure）和 `Grounded`（完成普通 roof 关且没用任何投手）本轮不做/不授予。项目目前没有成就持久化（仅 Zombologist 日志）；要实现必须等 5-10 和 `mCatapultPlantsUsed` 追踪；不要只给 5-1 塞成就就宣称完成。`Grounded` 原版条件 `StageHasRoof() && !HasConveyorBeltSeedBank() && !mCatapultPlantsUsed`（`LawnApp.cpp:1389-1390`）→ 5-5（传送带）本来不给。
- **5-x pending 元数据/门禁**：不要现在改 `CURRENT_CAPABILITIES.*`、既有门禁测试里 40 的计数、5-10 的 pending/boundary 断言；只在某关切片+真窗验收后同步。不要提前把 5-1..5-9 的 `capabilities.levelScene` 置 true；不要为了绿把 `CapabilityReportTests`/`LevelRoutingTests`/`AdventureCompletionR41Tests`/`DataCrossValidatorTests` 的断言改成期望 50。
- **5-10 相关 UI 资产**：不要顺手改 `AwardScreen` 的银向日葵/credits 分支、`Coin` 的 COIN_AWARD_SILVER_SUNFLOWER、`HomeSecurity` 授予或 `AdventureFinished` store 逻辑。
- **既有 W4 / W1–W3 内容**：不改 4-x 数据/契约/4-10 Yeti replay/旧 W4 探针期望（除为 5-1 打开时 unavoidable 的计数同步）；不碰 `ALLOWED_DIFFS` 的 2-5/2-8/2-9/2-10 旧账；本轮也不修 `docs/INDEPENDENT_REVIEW*.md` 的历史未证。
- **不实现**任何产品/测试改动（本任务只新增本文档）；不 commit。

## 6. 建议里程碑与顺序（可执行切分）

| 里程碑 | 内容（最小可验收产物） | 退出条件 |
| --- | --- | --- |
| **M0 基座/证据** | 冻结 W5 真值表（§2）+ 修正 roof 几何（`BoardGeometry` 与 `ProjectileShadow` 的 roof 分支）+ roof 底图/遮罩资产（background5 来自 r6_en/EN，进 slice 清单）+ 花盆数据槽规则（先纯函数/单测）+ 屋顶音轨资产/方案设计 | 单测逐格对比源码 `GridToPixelY/PixelToGridY/GetPosYBasedOnRow`；无需路由任何关；旧 40 关全绿（build/Core/validate-data/两 gate 不变） |
| **M1 5-1 垂直切片** | 屋顶 LevelScene 绘制/地形行为、预置 5 列花盆、FlowerPot 种植/叠层、Cabbage-pult + LOBBED（含 roof shadow）、BUNGEE + 最后一波 sky-drop/承载；5-1 数据 v3（pool/intro/budgets/dave 1201/roof music）；奖励 FLOWER_POT 展示/解锁 | 800×600 与 1280×720 专项探针：25 盆开局、无盆种植被拒绝、Cabbage 抛物线命中/绕盾、Bungee intro@5,9、最后一波空投、5-1 可通→FLOWER_POT、`capabilities.levelScene=true` 仅 5-1；门禁更新 |
| **M2 5-2** | 5-2 数据 v3；FLOWER_POT 进入 chooser（可买盆）、roof 推荐/警告/自动选卡（Torchwood 权重 0 等）；无新角色（POLE/PAIL/BUNGEE 已实现） | 5-2 真窗专项：4 列预置盆、可选/种 FLOWER_POT、20 波/intro 无、reward KERNEL_PULT；只打开 5-2 |
| **M3 5-3** | KERNEL_PULT（玉米/1/4 黄油/ApplyButter 400t）+ LADDER（梯子 GridItem、搭梯/爬梯/植物死清梯）+ 投掷系统补齐；5-3 数据+COFFEE_BEAN 奖励 | 投手×黄油×梯子交互专项；LADDER intro@10,19；5-3 真窗；只打开 5-3 |
| **M4 5-4** | COFFEE_BEAN（睡觉/唤醒/免盆屋顶例外）+ WATERING CAN 奖励（kind/掉落 Coin/Award 页/文案/图）；5-4 数据+30 波 | 5-4 真窗：30 波、5-4 通关→Watering Can 页（不是 seed）；COFFEE_BEAN 可种在睡蘑菇；只打开 5-4 |
| **M5 5-5 BungeeBlitz** | 新通用模式（BungeeBlitz）：4 卡传送带、200 倒计时、×2、旗波 5×BUNGEE、wave9 仅 5 BUNGEE、波内空投、loonboon、Dave 1301/1304、预览 3 连、最终天空空投 | 5-5 专属数据/单测+真窗：传送带首卡、旗波特殊、空投、音乐、通关→GARLIC；只打开 5-5 |
| **M6 5-6** | GARLIC（yuck 状态/换行/HP400）+ CATAPULT（篮球抛投/20 发/伞）；5-6 数据+UMBRELLA_LEAF 奖励 | CATAPULT intro@10,19、篮球/伞/蒜交互；只打开 5-6 |
| **M7 5-7** | UMBRELLA_LEAF（3×3 伞、挡 Bungee/篮球、反射状态）；5-7 数据+MARIGOLD 奖励 | 伞专项×CATAPULT/BUNGEE；只打开 5-7 |
| **M8 5-8** | GARGANTUAR（3000HP/砸格/半血投 Imp/roof 投掷修正/初见杆 variant 0）+ IMP（冒险 HP270、投掷落地）+ MARIGOLD（产银/金币、结束态）；5-8 数据+MELON_PULT 奖励 | 砸格/投 Imp/HP 与 IMP 修正单测；只打开 5-8 |
| **M9 5-9** | MELON_PULT（80 直击/26 溅射/同邻行/不绕盾改为 HITS_SHIELD_AND_BODY）+ final note（v3 note 校验/贴图）；5-9 数据 | 5-9 真窗；5-9 通关→final note；只打开 5-9；此时 49/50 可路由、5-10 仍 pending |
| **M10（后续/不在本轮）** | 5-10 Boss、6 卡 Boss 传送带、Boss AI、银向日葵/credits、HomeSecurity/Grounded、AdventureFinished 真流程、4-10 Yeti replay 自然回归 | 另立 scope；在此之前不打开 5-10 |

合并粒度建议：M0 先落（修几何+资产+纯函数）；M1 是第一个真窗里程碑且必须包含 BUNGEE/投手/花盆；M5 独立（不要与 5-4/5-6 混）；每一步只新增对应 `capabilities.levelScene`。

## 7. 风险排序（从最硬到最软）

1. **P0 — 现有 roof 几何是错的**：30px 高台与反函数不一致会让所有 roof 种植/命中/影子在未察觉时错位；先改并做逐格 oracle，否则 5-1 的「能跑」是假绿。
2. **P0 — 5-5 的 Bungee Blitz 是一个新模式**：只改 JSON 的 seedBank 不够；要旗波特例、波内空投、×2、200 倒计时、loonboon、Dave、预览、传送带 ramp。它同时依赖 BUNGEE 与屋顶底子。
3. **P0 — 5-10 的边界**：只要 5-10 仍 cap=false，自然链条在 5-10 停；任何人「顺手」把 5-10 数据迁成普通关或打开 cap，会拖出 Boss/AdventureFinished/成就/银向日葵的全部坑。门禁测试已钉，别绕过。
4. **P0 — BUNGEE 出现在每个屋顶关**：不要因为 5-3/5-4/5-6/5-8 的 allowed 没写 BUNGEE 就延后实现；最后一波空投会立刻让 5-1..5-9 全部需要它，5-5 每波都要。
5. **P1 — 花盆层**：预置 5/4/3 列、IsFlying(=Coffee) 免盆、Spikeweed 屋顶不可种、盆无敌 100t、有植物盆 anim rate 0、PlantFlowerPotHeightOffset、TOPPLANT_BUNGEE_ORDER 先偷谁等细节多；错了会让 5-1 的 25 盆开局/5-2 的可买盆全不对。
6. **P1 — 新植物/僵尸交叉效应**：Cabbage/Kernel/Melon 的 LOBBED 与 shield/伞/屋顶 shadow；黄油 400t 与冻结；Ladder 与 Polevaulter/Digger/Magnet/Pumpkin；Gargantuar 的 cell 全灭与 roof 投掷修正；Garlic 换行与 pool 行/两端边界（assert 情况）。每项需专项断言，不能用「直射弹命中」代替。
7. **P1 — 资产/音频**：background5/6、RoofCleaner reanim、WateringCan.png、Sunflower_trophy.png 不在 startup_slice（本地 rebuild/EN 可提取）；roof 音乐段未渲染（mainmusic 0xB8），audio scheme 无 graze。未补齐前 5-x 即使数据 v3 也不能真窗验收。
8. **P2 — 奖励/成就/Intro**：5-4 Watering Can 的新 RewardKind/AwardScreen 文案（FOUND_WATERING_CAN/WATERING_CAN/WATERING_CAN_DESCRIPTION）与 Coin 的 COIN_WATERING_CAN；5-9 final note 的 v3 字段；roof intro 的 camera/street 数值未证；HomeSecurity/Grounded 无成就系统；5-10 的银向日葵/credits 不属本轮。
9. **P2 — 既有未证/脏账**：`ALLOWED_DIFFS 7`（5-8/5-9/5-10 missing IMP 等）未关闭；IMP 的 actors.json health=70 是 IZombie 值；`reanim.body` 空；任何 50/50 都不能由本轮范围背书。

## 8. 未证 / 下一轮补的清单

1. **屋顶 intro 数值**：camera keyframes（起止/停留）、durationTicks、streetZombies 的 types/位置、houseLabel x/y/fade、intro music 的 fromStart/loopOffset、hugeWave/siren 是否沿用——源码只给 houseLabel textKey 和预览机制，没给最终数值（W4 的 intro 是 fog 的，不可照抄）。[?]
2. **屋顶呈现偏移**：`background5.jpg` 的 offsetX/offsetY/cameraX、`presentation.backgroundOffsetX`、`gameOverArt` 的 roof 文件名、roof 绘制裁切；`Board::Draw` 的 bg5 具体绘制行（`5887,6345,6706`）未逐行核；需真窗对照。[?]
3. **roof 音乐段**：mainmusic.mo3 order 0xB8 的循环点/loopOffsetSeconds、burst scheme 1 的分层渲染（仿 fog 的 bgm_layers_fog）和 music_schemes.json 新 tune 条目未做；只确认了源码 order 0xB8 与 project 无该 track。[?]
4. **5-5 新数据块命名/schema**：本文给的是行为清单，不是定稿 schema；需要设计（validator/Interpreter/LevelRuntime/minigame/conveyor 接口）并过 LevelIdGate。5-5 的 waves.points.budgets 需按 §2.4c 重建；missingZombies/spendBudget 的最终值要看该模式 RNG 组合后定。[?]
5. **逐 seed 波表**：PickZombieType 的权重/首可波阈值与 PickZombieWaves 的 RNG 调用顺序（含 GetLevelRandSeed）未逐 seed 重建；legacy budgets 的随机部不作为真值。若要求逐波逐 seed 与原版一致，需另立 RNG oracle 任务。[?]
6. **5-10 Boss 未逐行读全**：只读 UpdateBoss 主状态机与两个辅助函数定位；Boss 的 BossSpawnAttack/BossStompAttack/BossBungeeAttack/BossHeadAttack/BossRVAttack/BossDie 细节、Boss 音乐触发点、Boss 与屋顶清扫车/花盆/投手交互均留待 Boss scope。[?]
7. **成就系统**：项目无 Achievement 持久化；HomeSecurity/Grounded 的实际授予 UI/存档未设计；`mCatapultPlantsUsed`（`Board.cpp:2120-2126`）与 `mPeaShooterUsed` 等 Board 标志的等价物要新增。[?]
8. **IMP 数据**：actors.json Z_25 health=70 与冒险 270 不一致（`Zombie.cpp:680-689`）；实现时以源码冒险值为准，并考虑是否给 actors.json 加 izombieHealth/更正；allowedZombies 的 IMP 处理需保持 validator/ALLOWED_DIFFS 记录。[?]
9. **W5 真窗/视觉/中文/HD/宽屏**：任何 W5 关都未跑过项目测试/真窗；W4 提到的 roof_pool_fog_content pending、4-10→5-1 rebuild-in-progress 的端到端未通；W5 的 1201/1301/1304 Dave 文案本地化 key 的实际字串/资源也没核。[?]
10. **资产核对**：work/pvz_research/rebuild/r6_en/en/images 有 background5.jpg、background5_gameover_mask.png、background6boss.jpg、background6_gameover_mask.png、WateringCan.png、Sunflower_trophy.png、trophy_hi_res.png；r6_en/en/reanim/RoofCleaner.reanim.compiled 与 RoofCleaner_*.png 存在；但迁到 assets_local/generated/startup_slice 的 manifest/资产生成步骤未做，未核 HD 版对应。[?]
11. **W5 finished-adventure replay（R96裁定，M9后债务，不在本轮）**：完整replay需源Board611-615/671-674的+10波与aWave*2/5+1、flags9/19/…；pool49全部植物插画/reanim（COFFEE_BEAN/GARLIC/UMBRELLA_LEAF/MARIGOLD/GATLING_PEA/GLOOM_SHROOM/CATTAIL/GOLD_MAGNET 8张dataOnly当前无植物图）；5-1 introduced-BUNGEE replay 20波/flags9,19/BUNGEE intro@10,19。之前不得恢复W5 auto-pick/30波入口；W4 replay不受影响。
12. **W5-M3 磁力×Ladder defer（R109 lead裁定；timeline/SCOPE债务，未修）**：`MagnetShroom` 吸 Z22 LADDER 护盾后清 `LadderCarrying/WalkOverride/速度/走动画` 与已放梯子进 `MagnetLadders` 的 host 交互，**5-3首通不可自然达**（5-3 pool含MAGNET_SHROOM但屋顶白天睡眠，5-3奖励才解锁COFFEE_BEAN且不在本轮池）；按W5首通范围本轮M3 deferred，**不声称已修、不计入本轮 PASS**。**W5-M4/开放5-4前必修**：随 Coffee Bean + 磁力 + M3 ladder 交互一并落地并专项断言（见 `docs/W5_M3_R109.md` §4 与 review4 MECH-02）。

---

**本文件是只读第一阶段 scope；未改任何产品/测试，未 commit。后续如实现轮修正事实，只改本文件并向 lead 报告差异。**




