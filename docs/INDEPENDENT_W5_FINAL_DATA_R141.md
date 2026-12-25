# INDEPENDENT W5 FINAL — DATA / 路由 / 交互 终验（R141）

> 只读终验；未改 production/test，未 commit。本席只新增本文件。
> Timeline: tree=`tree-e9fc03cd373e4dd5`；task=`w5-final-acceptance`。检查对象：`D:\all\项目\PVZGodotZP` HEAD `96ae915`（干净树）。

## 0. 结论（明确）

- **PASS — 主线数据 / 路由 / 最终结算链未发现阻断 FAIL。** 50 关全部 schema3 + `capabilities.levelScene=true` + 可路由；fresh profile 的真实 `LevelScene` 走完 1-1..5-10（103/0，exit0），5-10 Boss 由真实 Cabbage 弹道命中/击杀→silver sunflower award→Won→持久化 `AdventureFinished=true, Level=1`→Award NEXT 目标 `1-1`。
- 本轮 fresh 重跑门禁：build **0 errors**、Core **2027/0**、validate-data **exit0 / crossIssues=0**、capability `--check` current、selftest **239/0**、golden **30/0**、CoordinateGate **214 files PASS**、LevelIdGate **194 files PASS**、R138FinalWalkthrough **103/0**、R138BossPlay **5/0**、R137M10 **11/0**。
- 未发现需要按“阻断主线/严重”门槛判 FAIL 的项目。下列 OBS 均为文档陈旧/原版后日谈表现/deferred 范围，不挡主线验收。
- **不得过度声称**：全链普通关用真实 `WinLevel()` 奖励入口加速、非逐波自然清怪；5-10 walkthrough 是 `ApplyDamage(40000)`，BossPlay 是真实 Cabbage 40000→39960 后置 40 再以真实下一发击杀；未做满血自然完整 Boss 战平衡/时长验收。

## 1. Fresh 重跑（本席本轮，非复用旧日志）

运行环境：隔离 `APPDATA/LOCALAPPDATA/TEMP`、独立 `PVZ_PROFILE_PATH`；Godot 4.8 mono console；本席日志目录 `D:\all\项目\DSH工作区\work\w5-final-data-r141\`。

| 项 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln --no-incremental` | exit0，0 errors / 297 warnings | `build-noinc.log` |
| Core full（`dotnet test ... --no-build`） | **2027 通过 / 0 失败** | `core-test.log` |
| `--headless -- --validate-data` | **exit0**：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=13 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate.log` |
| `CapabilityReport --check --root` | exit0：`capability report is current` | `cap-check.log` |
| `tools/fidelity/CoordinateGate.ps1` | PASS 214 files | `coordinate.log` |
| `tools/fidelity/LevelIdGate.ps1` | PASS 194 files | `levelid.log` |
| selftest LevelScene 1-1（`--selftest --mute`） | **239 pass / 0 fail**，exit0 | `selftest.log` |
| golden saves（`--headless --fixed-fps 60 --mute -- --golden-saves`） | **30/0**，exit0（2-5-whack-loot-r55 KNOWN-REJECT 仍为既有项） | `golden.log` |
| fresh `R138FinalWalkthroughProbe`（seed 20261225，headless） | **exit0，103/0，39.1s**，`levelsReached=True level=1` | `walk.log` / `walk.err` |
| fresh `R138BossPlayProbe`（seed 20261225，headless） | **exit0，5/0** | `bossplay.log` |
| fresh `R137M10Probe`（seed 20261225，headless） | **exit0，11/0** | `r137m10.log` |
| `git status --short` / `git diff --check`（报告落盘前） | 空 / exit0 | 本轮命令输出 |

### 1.1 Fresh walkthrough 实测（`walk.log`）

- 起始：全新 `Level=1, Unlocks=[], AdventureFinished=false` 隔离 profile；同一真实 profile 连续 50 关；日志无 `R138 FAIL`、无 `ERROR:`/exception 输出。
- 检查点：10/50→`profileLevel=11, unlocks=9`；20→21/17；30→31/25；40→41/33；50→**1/41, finished=True**；`after final NEXT target1-1: new run boots1-1 ... phase=Intro id=1-1 finished=True level=1`。
- 5-10 实测：`enter=Intro cards=4 bossHP=1 state=91 defeated=True first=True phase=Won profileLevel=1 finished=True savedNext=[1-1] expectedNext=1-1 reward=trophy unlockOk=True`；`level 5-10 Award NEXT → 1-1 ... requested=True target=[1-1]`。
- 4-10→5-1 进入：`profileLevel=41 next=5-1` OK；5-1..5-9 每关 `route→Intro→Battle→Won→Persist→NEXT` 逐关推进 OK；5-4 reward=`watering_can`，5-5 `enter=Intro cards=0`（空带设计、随后供卡），5-9 reward=`note`→5-10。
- 落盘 profile（`out-walk\r138_fresh_profile.json`）：`Level=1, AdventureFinished=true, Unlocks=41`（40 个可玩 seed + SHOVEL），与 `out-walk` 由 probe 写入一致。
- probe 侧遗留状态 `NeedsMagicTacoReward=true/MagicTacoRewardLevel=35`、`AlmanacPopupPending=true` 走 walkthrough 直连 `LevelScene` 跳过真实 selector 所致，是 probe 路径产物，不作为产品缺陷。

### 1.2 Fresh 5-10 Boss / 传送带 / 奖励（`bossplay.log`、`r137m10.log`）

- BossPlay：Battle 初始 `cards=[CABBAGE_PULT,JALAPENO,CABBAGE_PULT,ICE_SHROOM]`；真实 `SelectBattleCard(0)` + `TryPlantSelected(2,2)` 成功（不扣 sun，卡被消耗剩 3 张）；真实 CABBAGE 弹道命中：Boss HP **40000→39960**（-40，tick314，State79 Idle）；置 HP40 后下一发真实 Cabbage 命中：HP→**1**、State**91**、`BossDefeatedFlag=true`、firstClear true（tick351）；auto collect→`Phase=Won`→`ActiveAwardReward=SILVER_SUNFLOWER_TROPHY`→auto Persist→磁盘 `AdventureFinished=true, Level=1`→NEXT `requested=true,target=[1-1]`。
- R137：5-10 boots routed background `BACKGROUND_6_BOSS:background6.jpg:Night=true`；conveyor 6 槽、初始 4 卡、counter1000（首帧 999）、15 个屋顶花盆；Boss spawn Z_26 HP40000 state78@X700；Enter→Idle；第 998 tick 加 FLOWER_POT，counter350；`ApplyDamage(9000)`→31000 mode1→State82、bungee drop 观察 366 次→回 Idle；`ApplyDamage(12000)`→19000 mode2→DROP_RV85 target(2,3)→320tick 回 Idle；`ApplyDamage(40000)`→HP 下限 1、state91、firstClear、silver trophy、diamonds=3；award→Won→Persist finished/Level1（smoke 的 direct persist 与 R138 真实 auto Persist 互补）。

## 2. 数据 / 路由 静态审计（实际读文件）

- `src/Data/Levels` 共 50 文件：全部 `schemaVersion=3`、`capabilities.levelScene=true`、`id==文件名`、`index` 连续 1..50（1-1..5-10）。`CURRENT_CAPABILITIES.json`：`total=50, routedCount=50, pendingCount=0, pendingIds=[]`, `schemaVersionCounts={3:50}`, `levelSceneDeclarations={true:50}`；actors plants 40 implemented/9 dataOnly，zombies 25 implemented/8 dataOnly。
- `nextLevel` 链逐关连续（1-1→…→5-10）；**仅 5-10 为 `""`**，且 5-10 `completion.finishesAdventure=true`；其余关（含 5-9→5-10、4-10→5-1）nextLevel 非空且可路由。`LevelSceneRoute` 无关卡 id 白名单（`src/Level/LevelSceneRoute.cs:16-65`）。
- W5 数据一览（JSON 实测）：

| 关 | index | 种子银行 | 波数/旗波/首波 | 奖励 | next |
| --- | ---: | --- | --- | --- | --- |
| 5-1 | 41 | chooser cap10 pool33 | 10 / [9] / 1800 | seed FLOWER_POT | 5-2 |
| 5-2 | 42 | chooser pool34 | 20 / [9,19] / 1800 | KERNEL_PULT | 5-3 |
| 5-3 | 43 | chooser pool35 | 20 / [9,19] / 1800 | COFFEE_BEAN | 5-4 |
| 5-4 | 44 | chooser pool36 | 30 / [9,19,29] / 1800 | watering_can (WATERING_CAN) | 5-5 |
| 5-5 | 45 | conveyor cap10 4-pool | 20 / [9,19] / 200 / ×2 | seed GARLIC | 5-6 |
| 5-6 | 46 | chooser pool37 | 20 / [9,19] / 1800 | UMBRELLA_LEAF | 5-7 |
| 5-7 | 47 | chooser pool38 | 30 / [9,19,29] / 1800 | MARIGOLD | 5-8 |
| 5-8 | 48 | chooser pool39 | 20 / [9,19] / 1800 | MELON_PULT | 5-9 |
| 5-9 | 49 | chooser pool40 | 30 / [9,19,29] / 1800 | note finalNote | 5-10 |
| 5-10 | 50 | conveyor cap6 weighted_pool | legacy 30 unused；Boss suppress | trophy SILVER_SUNFLOWER_TROPHY | "" / finishesAdventure |

- 5-10：`seedBank.mode=conveyor, capacity=6`；`conveyor.enabled/free=true, slotCapacity=6, initialCards=[CABBAGE_PULT,JALAPENO,CABBAGE_PULT,ICE_SHROOM], startCountdownTicks=1000, speedMultiplier=0.875`；pool 6 项权重 `FLOWER_POT55(countWeightRamp0..35→1)/MELON_PULT10/JALAPENO12/CABBAGE_PULT10/KERNEL_PULT5/ICE_SHROOM8`；`crowdWeightRule 3→5,4→1`、`lastCardHalfWeight=true`；`boss.enabled=true, zombieActorId=Z_26, backgroundId=BACKGROUND_6_BOSS, night=true, suppressNormalWaves=true, firstClearDiamonds=3`；`reward.kind=trophy, awardTitleKey=WIN_MESSAGE1, awardNameKey=SILVER_SUNFLOWER_TROPHY, awardDescriptionKey=WIN_MESSAGE2, awardArt=Sunflower_trophy.png, awardArtScale=0.7, dropTexture=Sunflower_trophy.png`；`nextLevel="", completion.finishesAdventure=true`；`replayReward.kind=note, noteId=credits`。
- 5-10 资产/文案存在性：`startup_slice/images/background6.jpg, Sunflower_trophy.png, ZombieNote.png, ZombieNoteSmall.png` 存在；`Credits_ZombieNote.png` 在 `locale/cn_shared/images/`；EN 文案 `WIN_MESSAGE1/2, SILVER_SUNFLOWER_TROPHY` 在 `text/LawnStrings_almanac_en.json`，CN 在同 key 的 `locale/cn_shared/strings/LawnStrings.json`（`LevelLocalization` 会额外载入 almanac EN 文案）。

## 3. 最终结算 / AdventureFinished 链（源码+实测交叉）

- `LevelScene.PersistLevelCompletion`（`src/Level/LevelScene.cs:3816-3877`）：`finalBossRestart = _definition.Boss is { Enabled: true } && finishesAdventure` → `profile.Level=1, profile.AdventureFinished=true`；先 `Save(profile)` 再 `ClearMidlevelResume`；`_awardNextLevelId = Data.GetLevel(1).Id`（即 `1-1`）。`_awardCompletionPersisted` 在写盘成功后置 true，之后调用幂等返回，不会二次推进/二次发奖。
- `ActivateAwardScreenNext`（`LevelScene.cs:3891-3926`）：已持久化时优先用 `_awardNextLevelId`（R138 修复，覆盖 5-10 NextLevel 为空的空目标）；置 `_awardNextLevelRequested=true`；非 selfTest 时 `StartupTransition.RequestBattle(nextLevelId)`（或 fallback 设 `_fallbackPendingLevelId` + `ChangeSceneToFile`）。
- `StartupTransition`（`src/UI/Startup/StartupTransition.cs:131-158,180-204,335-343`）：`RequestBattle("1-1")` 走 `ShouldPlayIntro10`——finished profile 的 `firstTime=false`（`Level<=1 && !AdventureFinished && !resume`），因此**不会重播 1-0**，0.5s fade 后 `ChangeSceneToFile(LevelScene)`；`LevelScene._Ready`（`LevelScene.cs:488-499`）`ConsumePendingLevelId()` 取到 `1-1` 进入正常 1-1。
- fresh 实测：5-10 Won 后磁盘 profile `AdventureFinished=true, Level=1`、`_awardNextLevelId=[1-1]`、NEXT handler `requested=true target=[1-1]`；同 finished profile 再实例化 1-1 得 `phase=Intro id=1-1`。**本轮 5-10 的 NEXT 是 `_selfTest=true` 的 handler 路由验证，未动态跑到非 selfTest 真实切场景后的新 1-1 实例**；真实切场景代码与此前 4-10→5-1 等普通 NEXT 共用同一条 `StartupTransition` 路径，静态核对未见 finished profile 被 1-0 gate 拦回的支路。
- 全链 50 关的 grade：4-10→5-1、5-1→…→5-10、5-10→1-1 的 savedNext/target 与期望逐一相等；5-10 之前 `AdventureFinished` 一直 false（检查点 40/50 仍 false），未提前结束冒险；5-10 之后 Unlocks=41 含全部 40 个可玩 seed（+SHOVEL）。

## 4. “5-10 可失败?” 的答复

- **机制/代码上可以失败（Lost）**：Boss 模式只在 `UpdateWaves` 顶部早退跳过普通波次（`src/Level/LevelRuntime.Waves.cs:18-29`）；`UpdateBattle` 仍在其后调用 `UpdateProgressMeter(); UpdateLoseCheck();`（`src/Level/LevelRuntime.Update.cs:68,80`）。`UpdateLoseCheck`（`Waves.cs:491-519`）对任意 `IsZombie && IsAlive`、X≤-100、无可用推车的僵尸调用 `BeginHouseEntry`→11000ms cutscene→`EnterGameOver`→`Phase=Lost`（`LevelRuntime.Awards.cs:11-99`）。屋顶推车仅在 `RoofCleanerOwned` 时初始化（`LevelRuntime.cs:359-361`），未买车时首只走到房屋的僵尸即触发 Lost。
- Boss 的自然 `Spawning` 会 `SpawnSummonedZombie(..., id, TargetRow, 600f, 0)` 生成 Z_01/Z_02/Z_03/Z_24（`src/Actors/BossComponent.cs:161-168`），bungee 生成 Z_21（`173-180`）、RV 落地只是压植物（`150-154`）；这些普通 walker 都走同一 `UpdateLoseCheck`。fresh R137 日志已实测在未施加任何 Boss 伤害时到达 `state=80 … zombies=1`（自然召唤）。
- **未做 5-10 专属的动态 Lost 全程取证**（没有在 5-10 上跑到自然召唤僵尸进家→Lost）。因此结论仅到“代码路径未被 Boss 模式绕过、结构可达”，不声称已实测 5-10 一局失败。此非本轮 FAIL 门槛内的阻断项（可失败性缺失 ≠ 无法通关）。

## 5. 观察项 OBS（均非阻断 FAIL）

1. **能力登记表摘要陈旧**：`src/Data/GameData/capabilities.json` 的 `roof_pool_fog_content` 仍 `status=pending` 且摘要写“Boss 运行时尚未接入，最终关的结局元数据不自动赋予执行资格”，`award_and_adventure_completion` 摘要仍说 `finishesAdventure` 只是元数据；与同一生成文档顶部 `可路由：1-1–5-10（50关）` / JSON `routedCount=50` 矛盾。`--check` 仍 exit0（生成产物与登记表互相一致，是 source 摘要未随 M5-M10 更新）。建议后续 docs-only 修改登记表后 `--write`；不影响运行/通关。
2. **原版最终 Award 后的 credits 支线未接在首通 Silver Sunflower 后**：原版 `AwardScreen::StartButtonPressed` 在 `aLevel==1 && HasFinishedAdventure()` 时 `ShowAwardScreen(AWARD_CREDITS_ZOMBIENOTE)` 再进 Credits；本移植首通银向日葵 NEXT 直接去 1-1（即本轮验收接受的目标），`credits` 只在 `boss.replayReward`（重玩）路径。按 lead 的“NEXT→1-1”口径为非阻断的 post-game 表现差；W5 replay 本身 deferred。
3. **5-10 保留 legacy 字段，runtime 未使用**：`presentation.background=background5.jpg`、`presentation.gameOverArt=gameover_1_2.png`、`music.track=grazetheroof`、30 波 `waves` 仍在 JSON 中（末波 `pointsAfterMissing=-15, spendBudget=0` 的 legacy 计算值），但运行用 `background` 块 `background6.jpg`（`LevelScene.cs:4315` 优先 `background?.Texture`），波次被 `suppressNormalWaves` 屏蔽（fresh R137 `WaveIndex=0 countdown=1800`）。Boss 最终音乐/专属表现等已列 M10 debt。
4. **W5 replay / 成就**：`AdventureFinished` 只有 bool，无 `mFinishedAdventure` 计数/HomeSecurity 持久化；`replayReward` 数据齐全但本轮没有重玩验证；M10 文档已列 deferred/debt。不阻首通主线。
5. **STDERR 既有 benign 资产警告**：fresh walkthrough stderr 有 `WARNING: reanim 'FinalWave'/'Rake'/'Coin_gold'/'Diamond'/'Coin_silver'/'Rain_circle'/'Rain_splash': no animations found, adding anim_all`（共约 137 条 warning 起始行，连同 backtrace），无 `ERROR:`；与旧 R138 验收相同，非新增。

## 6. 范围 / 未验证（不可过度声称）

- 范围按 lead：冒险 1-1..5-10 主线；小游戏/生存/解谜不做；W5 replay deferred；未重扫 4-1 前/第四关旧全量。旧 M4-M9 数据/机制仅在全链路由/解锁/下一关与既有文档范围内使用，未重跑每个特殊玩法。
- 普通关不证明“自然玩家无辅助通关”：walkthrough 用真实 `WinLevel()`、真实奖励/持久化/NEXT handler，但未逐关自然清波；5-10 未从满血 40000 用真实植物打到死/平衡时长。此为本轮交付口径限制（R138 文档已声明）。
- 未做真实窗口截图/动画/音频终验（由 visual/mechanism 席）、未做 5-10 专属 Lost 动态录制、未做最终 NEXT 非 selfTest 的真实切场景（见 §3/§4）。

## 7. 证据文件

- 本轮 fresh 日志：`D:\all\项目\DSH工作区\work\w5-final-data-r141\{build-noinc,core-test,validate,cap-check,coordinate,levelid,selftest,golden,walk,bossplay,r137m10}.log` 与对应 `.err`；profile：`out-walk\r138_fresh_profile.json`、`out-bossplay\r138_bossplay_profile.json`、`out-r137m10\r137_profile.json`。
- 验收对象文档：`docs/W5_FINAL_ACCEPTANCE_R138.md`、`docs/W5_M4_R132.md`..`W5_M10_R137.md`、`docs/CURRENT_CAPABILITIES.md/.json`、`docs/WORLD5_SCOPE.md`；归档旧日志 `work/w5-research/r138-final-acceptance/`。
- 相关源码：`src/Level/LevelScene.cs:3816-3926`、`src/Level/LevelRuntime.Boss.cs:32-69`、`src/Actors/BossComponent.cs:36-188`、`src/Level/LevelRuntime.Update.cs:62-94`、`src/Level/LevelRuntime.Waves.cs:18-29,491-519`、`src/Level/LevelSceneRoute.cs:16-65`、`src/UI/Startup/StartupTransition.cs:131-158,180-204,286-343`、`src/Data/Levels/5-10.json`。
