# W4 4-10 Yeti 重玩（F-07）— R160 实施与自审

> 状态：self-audited（未独立复验，未 commit）。tree=`tree-cfd2d76d909797a1`，task=`w4-yeti-replay`；首版基线 HEAD=`00b0d83`。日期 2026-12-24。**第三轮复验 R3-D1 的 mSawYeti 修复见 §8（起点 HEAD=`476aaa1`）。**
> 范围：W4 首轮回归 + 4-10 通关后重玩（AdventureFinished 且 profile.Level>=40）。

## 0. 结论（先给 lead）

- **F-07 主链已在工作区接通**：profile 已通关且 level>=40 时 4-10 的 `LevelRuntime` 选用 `WaveReplayRules.BuildFinishedAdventureStormySchedule` 的 **30 波**（flags 9/19/29、points×3、Yeti 只强制在 **index15** 且 final 不含）；首轮 20 波/无 Yeti 完全不变（R159 双窗仍 57/0）。
- **Z_20 ZOMBIE_YETI 从 dataOnly 改为 implemented**：使用 startup_slice 已有 `Zombie_yeti.json`/贴图与本地研究素材的真实 `ZombieYetiHead.png`；actor 可真实行走/转向/吃/受伤掉手掉头/死亡/掉 4 颗钻石；fixed 0.4→0.8、PHASE_YETI_RUNNING=91、HasObject、IsWalkingBackwards 的 body/attack 镜像、阴影分支、14fps/0.68/20fps 等都按源实现。
- **预览**：重玩容量 18 的街道预览含 Z_20×1 + Ducky×1（实际摆放 19 个槽，源 clamp(min1) 无全局上限，见 §3.4）；首轮 capacity18/18、无 Z_20。
- 实测：build 0 error；Core **1819/0**（新增 8 facts）；R160 真窗 **38/0 × 4:3 与 16:9**；R159 首轮 4-10 **57/0 × 双窗**；validate-data crossIssues=0；CoordinateGate 186 files PASS；LevelIdGate 167 files PASS；1-1 selftest 239/0；capability current；R151 39/0、R155 29/0 抽查无回归。
- **仍有残余**（§6）：尚未独立复验；Yeti 的 ApplyBurn 300-tick burned 分支及 MowDown 的 puff 分支沿用 port 通用路径（4-10 常规流程不可达；需 lead 定是否另开轮）；`mKilledYeti` 不进 midlevel 快照；`Zombologist` 只有运行时 flag/log（本 port 无成就系统/UI）。

## 1. 原版证据（本地 PvZ-Portable d8be0dc，`src/Lawn/Zombie.cpp` 等）

| 原版位置 | 行为 | 我们的落点 |
|---|---|---|
| Zombie.cpp 284-289 | ZOMBIE_YETI Initialize：mBodyHealth=1350；mPhaseCounter=RandRangeInt(1500,2000)；mHasObject=true；mZombieAttackRect=Rect(20,0,50,115)（mZombieRect 仍默认 36/42/115，mWidth120） | data.health / data.yeti / data.melee + `YetiComponent.OnSpawn` |
| 4061-4072，4510；4347-4350 | `UpdateYeti`: NORMAL && mPhaseCounter==0 → PHASE_YETI_RUNNING(91, ConstEnums.h 枚举计数)，mHasObject=false，PickRandomSpeed()；mMindControlled/!mHasHead/IsDeadOrDying early return；mPhaseCounter-- 在 Update 顶、UpdateActions 之前 | `YetiComponent.PreTick`（IPreTickActorComponent）+ `UpdateYeti` |
| 1191-1198 | PickRandomSpeed：PHASE_YETI_RUNNING → 0.8f；其它 ZOMBIE_YETI → 0.4f；均固定，**无 RNG draw** | `WalkerComponent.PickRandomSpeed` 的 Yeti 分支；data.yeti.walkSpeed/runningSpeed |
| 5081-5109（5108） | `IsWalkingBackwards = mZombieType==YETI && !mHasObject`（mindcontrol 先在首行 true） | `ZombieAttackRules.IsWalkingBackwards` 尾条件；`HasObject` |
| 5974-5975（GetDrawPos） | ZOMBIE_YETI `mImageOffsetY -= 20` → 视觉根 (15,-8-20)=(15,-28) | data.visualRootOffset；probe 的 ActorSprite/阴影实测 |
| 6670-6680（UpdateAnimSpeed）；6697 | 吃：YETI 属 20fps 特殊组（其余 36）；走：`_ground` 速率 = mVelX*(34/115.600003)*47 → 0.4: 5.5294fps，0.8: 11.0588fps | `ActorDefinition.EatAnimationRateFps`（LegacyIndex 0x13 已含 20fps）；data.walk 与 Walker |
| 8999-9002 PlayDeathAnim | YETI aDeathAnimRate=14.0f（固定分支，无 RandRangeFloat；但 9017 的 Rand(100) 仍抽） | data.death.rateMin=rateMax=14；ActorInstance.BeginDeath |
| 9179-9181 UpdateDeath | falling timed event 0.68s | data.death.fallingSoundTime=0.68；death 仅 anim_death 无 alternative/water |
| 9488-9493 DrawShadow | Y+20；X：IsWalkingBackwards ? +20 : +3 | data.shadow offsetX=-12/backwardsOffsetX=5/offsetY=120（与 visualRootOffset 合成世界 +3/+20, +92）；ActorSceneBridge 传 backward 选择器 |
| 3514-3547、3636-3639 DropHead | 隐藏 anim_head/anim_hair/anim_tongue；IMAGE_ZOMBIEYETIHEAD | damageStates.headParticle.image=`particles/ZombieYetiHead.png`；复制本地素材 |
| 3701-3728、3817-3820、3862-3864、3670-3699 | DropArm：默认隐藏 prefix Zombie_outerarm_lower / Zombie_outerarm_hand；`GetTrackPosition("Zombie_outerarm_hand")`；SetImageOverride(`Zombie_yeti_outerarm_upper`, IMAGE_REANIM_ZOMBIE_YETI_OUTERARM_UPPER2)；手臂粒子 IMAGE_REANIM_ZOMBIE_YETI_OUTERARM_HAND | data.damageStates.armTrack/hide/upperImage/armParticle.image=`reanim/Zombie_yeti_outerarm_hand.png` |
| 7284-7320 DropLoot | ZOMBIE_YETI→mBoard->mKilledYeti=true（在 mDroppedLoot/CanDropLoot 过滤之前）；之后 `PlayFoley(SPAWN_SUN)` + AddCoin(aCenterX-20/-30/-40/-50, aCenterY, COIN_DIAMOND, COIN_MOTION_COIN)×4，**不是 DropLootPiece**（无 Rand(30000)） | `LevelRuntime.RequestZombieLoot`→`DropYetiDiamonds`（见 §3.5）/ `KilledYeti` |
| 2645-2648 AddZombieInRow | YETI 且 `IsAdventureMode && mLevel==40 && theFromWave>=0` → ReportAchievement(Zombologist)（生成时给，不是死亡时） | `SpawnWave` 的数据条件（Definition.Type==adventure 且 Definition.Index==ZombieDef.StartingLevel）→ `ZombologistAwarded` + log |
| Board.cpp 611-615，728-734，1222，1227；LawnApp 1000-1008，2423-2427；NewOptionsDialog 374-381 | 已通关重玩 mNumWaves=20+10=30；`aWave==mNumWaves/2`(=15)&&!mSawYeti 放 introduced YETI；**Board.cpp 1222 先 `PickZombieWaves()`（读 mSawYeti），1227 之后才 `mSawYeti=false`**。restart 确认在创建新 board 前 `mSawYeti = mBoard->mKilledYeti`（LawnApp FinishRestartConfirmDialog / NewOptionsDialog）；所以击杀 Yeti 后本局重开的一 board 的 index15 不放 Yeti，随后 1227 复位，下一次 restart 才恢复。CanSpawnYetis = HasFinishedAdventure && (mFinishedAdventure>=2 || mLevel>=40)（本 port 用单个 AdventureFinished bool，故条件=`adventureFinished && profileLevel>=40`） | `LevelRuntime` ctor 的 one-shot `sawYeti`（R3-D1 修正）；`WaveReplayRules.BuildFinishedAdventureStormySchedule(...,sawYeti)`；`StormyNightRules.CanSpawnYetis`；`LevelScene.QueueRestartCarryForNextBoard` |
| CutScene 505-542、560-585 | 预览从真实 mZombiesInWave 统计；YETI 仅 Stormy 计入；capacity=18 (Stormy adventure)；每种 `clamp(floor(c*cap/total),1,c)`（**无全局总上限**）；StageHasPool 强制 Ducky=1 | StreetPreviewInterpreter `isStormyNight` + 既有 pool Ducky 规则 |

旁证（已读，未在本次接线）：Zombie.cpp 8597 `MowDown` 的 YETI puff 分支、8712 `ApplyBurn` 的 YETI `PHASE_ZOMBIE_BURNED`(300 tick) 分支；见 §6。

## 2. 数据：`src/Data/GameData/actors.json` 的 Z_20

- `status:"implemented"`, legacy ZOMBIE_YETI/index19，health **1350**，speed .4（speedMin/Max 也 .4；真正的 0.4/0.8 选择在 Walker 的 Yeti 分支）。
- `visualRootOffset {15,-28}`。`melee {bodyLeft:36,bodyWidth:42,attackLeft:20,attackWidth:50,width:120}`。
- `walk`: anim_walk 15..48，frameCount34，groundX 34 个（`_ground` 帧 15..48 逐帧继承 x；帧 38 只有 y、帧 39 缺字段 → x 继承 -26.799999237060547，帧 40 -22.5）；首 -103.80000305175781，末 11.800000190734863，distance 115.60000324249268；无 anim_walk2（StartWalkAnim 仍抽 Rand(2)，但只会选 anim_walk）。
- `idle`: anim_idle，无 variant / anim_idle2；rate 12..18，startTimeMax .99。
- `reanim`: body `Zombie_yeti`，bodyIdle anim_idle，walk anim_walk，eat anim_eat（**eatFrameCount 29**），death anim_death，hiddenTracks=[]（YETI 不调用 LoadPlainZombieReanim/SetupReanimLayers）；head=`""`，attachment null。
- `damageStates`: arm 2/3、head 1/3；armTrack Zombie_outerarm_hand；armHideTracks[lower,hand]；armUpperTrack Zombie_yeti_outerarm_upper / armUpperImage IMAGE_REANIM_ZOMBIE_YETI_OUTERARM_UPPER2；headTrack anim_head1；headHidePrefixes anim_head/anim_hair/anim_tongue；headParticle=particles/ZombieYetiHead.png（180tick 的标准 ZombieHead 物理）；armParticle=reanim/Zombie_yeti_outerarm_hand.png（60tick 标准 ZombieArm 物理）。
- `death`: anim_death 27 帧，rate 14..14（固定，无 rate draw），falling 0.68，holdTicks100 / poolHold10 / fadeAlpha10，alternative/water 空。
- `mowerSquash`: 沿用 Z_01 的 8fps/101 update/51 tick 帧列，但 mowed head/arm 粒子改用 Yeti 图像（与 DropHead/DropArm 的 OverrideImage 对齐）。
- `shadow`: plantshadow/plantshadow2，offsetX=-12（世界 +3），backwardsOffsetX=5（世界 +20），offsetY=120（世界 +92）；probe 实测 GroundShadowLayer item 与 (X+20,Y+92) 相等。
- `appearance`: variantChance .2 / variantTracks[anim_tongue]（Yeti 无此轨）; forcedHiddenTracks 保留通用 Zombie_mustache 项（无该轨，inert）以满足既有全僵尸不变量。
- 新 `yeti` block（YetiDefinition）：walkSpeed .4, runningSpeed .8, phaseCounterMin 1500, max 2000, runningState 91；组件 `{type:"yeti"}`（参数空）。ActorCatalog/ComponentParameterRules 白名单加 yeti。
- 本地 ignored 资产：`assets_local/generated/startup_slice/images/particles/ZombieYetiHead.png`（16362 B，从 `D:/all/项目/DSH工作区/work/pvz_research/asset-pipeline/en/particles/ZombieYetiHead.png` 复制，无下载）。`reanim/json/Zombie_yeti.json` 与 17 张 Zombie_yeti_* 贴图 startup_slice 已有。

## 3. 运行时 / 规则

### 3.1 YetiComponent（`src/Actors/World4Yeti.cs`）

- `OnSpawn`：State=NORMAL(0)、HasObject=true、WalkReverse=false；非 preview 时 `StateTimer = 1500+Rand(501)`。
- **preview 的 RNG 顺序**：源 LoadReanim（Rand(4)/rate/start）在 switch 1500..2000 之前；本 port 的 ChooseIdle 在组件 OnSpawn 之后。因此 preview 的 phase roll 延后到 `IPostIdleChoiceActorComponent.AfterIdleChoice`（ChooseIdle 后）才抽，避免把 idle rate 和 phase counter 的 RNG token 交换。Core test 用同一 seed 对照 5+Rand(101) 后依次 Rand(4), RandFloat6, RandFloat(.99), NextBelow(501) 精确验证（preview timer=1735，IdleRate 等一致）。
- `PreTick`：preview/!AiEnabled/!IsAlive 返回；IceTrapTicks>0 不递减（IsImmobilizied）；StateTimer--；调用 UpdateYeti：MindControlled/HeadDropped/!IsAlive early return；State==0 && timer==0 → State=91、HasObject=false、WalkReverse=true、Speed=.8。
- `WalkerComponent.PickRandomSpeed` 开头处理 Yeti 两个固定分支（state==runningState? .8 : .4），return 不抽 RNG；位于 `speedMin` 等之前，使 spawn/停止吃/每次 StartWalkAnim 全部一致。
- 吃：共享 Walker 的 20fps EatAnimationRateFps（LegacyIndex 0x13 在源的 7 个特殊类型表中）；State 91 时吃、停止吃后的 PickRandomSpeed 仍是 .8。

### 3.2 IsWalkingBackwards / 攻击/身体矩形 / 阴影

- `ZombieAttackRules.IsWalkingBackwards` 增 `Definition.Yeti is not null && !HasObject`（MC/Digger 原逻辑前置不变）。
- `ZombieBodySpan.From` 既有镜像自然生效：running 时 body 120-36-42=**42..84**（probe snapshot BodyLeft42/Width42）。
- `GetWorldAttackSpan` 补上源 GetZombieAttackRect 8325-8347 的 IsWalkingBackwards 镜像：Yeti attack 20..70 → running 120-20-50=**50..100**。这是 Digger 之外第一次可见（Digger 50/20 对称故此前 no-op）；`ZombieMeleeRules.HorizontalOverlap` 早已自行镜像。
- 阴影：ActorSceneBridge 的 `shadowBackwards = MindControlled || (Yeti && !HasObject)` 传给 GroundShadowWorldX；running 用 BackwardsOffsetX → 世界 X+20，否则 X+3；Y 始终 +92（data 的 -28+120）。LevelScene 的 house-entry 影子同式。**其它僵尸（Digger）的阴影数据/分支未改**。
- `ShowsGroundShadow` 为 true（alive walking/running）。

### 3.3 掉出边界 `DieNoLoot`（ActorSimulation）

- `CheckForBoardEdge 4544-4550`: IsWalkingBackwards && X>850 → DieNoLoot。把原 (MindControlled || Digger&&…) 条件换为 `ZombieAttackRules.IsWalkingBackwards(actor)`（对旧类型等价）。
- Yeti 分支新增 private `DieNoLoot(actor,host)`：`actor.DieWithLoot()`（只 DieNoLoot/RemoveRequested，不调用 RequestZombieLoot）+ Died event；**不给钻石，不置 mKilledYeti**。旧 MC/Digger 仍走原 `DieWithLoot(actor,host)` 不变。
- probe 实测：sw.spawn 第二只 X=820，timer=1 → 2 tick 后 running，52 tick 后过 850 被移除，无钻石、KilledYeti=false。

### 3.4 LevelRuntime 波次/预览（`_waveSchedule`）

- ctor 的 effective schedule：`var waveSchedule = Plan.Waves;`；原 4-5 ScaryPotter 分支不动；新增 `else if (IsStormyNight && chooserProfile is { } p && Plan.Waves.Mode==WaveMode.Points && StormyNightRules.CanSpawnYetis(p.AdventureFinished, p.Level)) waveSchedule = WaveReplayRules.BuildFinishedAdventureStormySchedule(Plan.Waves, Data);` → 用同一共享 `_rng` compose，不额外抽 RNG。**无 level-id 字面量**（用数据 Stormy block + profile snapshot）。
- 新只读字段 `_waveSchedule` 在构造时赋值（首轮就是 Plan.Waves 同一实例）；`WaveCount`、`ProgressMeterHasFlags`、`HugeWaveWarningTextKey`、`WaveSchedule`；Battle.cs 的 `_waveCountdown`/SpawnStagger、LevelRuntime.Waves.cs 的 UpdateWaves/flag/rollHealth 等所有运行期读者都改用 `_waveSchedule`；`Plan.Waves` 仍是解释器的 20 波数据（WaveSchedule probe 证明 `rt.WaveCount==30` 而 `Plan.Waves.WaveCount==20`）。
- `WaveCount=30`、flags [9,19,29]、×3；index15 `IntroZombieTypeIndex=19`、forced 含19、SpendBudget 17；index29 无 Yeti/无 missing Yeti。`_waveSchedule.Points.Budgets.Count==30`。
- **mNumWaves**：30 → half=15；**mSawYeti**（R3-D1 修正，原稿把 1222/1227 顺序写反）：InitZombieWaves **1222 先 PickZombieWaves() 读 `!mSawYeti`（728-733），1227 之后才无条件置 false**。故只有 restart 确认后紧跟的那一 board 携带 `mSawYeti = mBoard->mKilledYeti`：击杀 Yeti（KilledYeti=true）后本局 Restart 的下一 board w15 不放 Yeti（预览同表也无）；该 board 的 `KilledYeti` 为 false，再 restart 又恢复 index15 Yeti。若 Yeti 是 DieNoLoot 逃跑（KilledYeti=false）则下一 board 照常有。普通菜单重进/下一关不带 mSawYeti（不是跨局持久 flag）。同一 board 不重复安排 Yeti（只有一个 index15）。实现见 §8。
- preview：`StreetPreviewInterpreter.Interpret(..., isStormyNight: IsStormyNight)`；YETI 候选仅 Stormy 计入（CutScene 524-527）。重玩 capacity18：entries `[Z_01x6,Z_02x4,Z_03x3,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x1]`，**Count=19**（源每类 clamp 最小值 1、无全局上限；不能把它写成 18 槽均满），Capacity=18；`ActorIds` 含 Z_20 一次 + Z_11 一次。首轮 18/18：Z_01x7,Z_02x4,Z_03x2,Z_11x1,Z_16..19 各1,Z_20x0。非 Stormy 即使传入含 Yeti 的 compose 列表也不计 Yeti（Core test）。
- 预览 Actor 真绑定：重玩场景实际有 1 个 isPreview 的 ZombieActor（定义 Z_20，1350 HP，anim_idle/Zombie_yeti，Sprite visible，timer 1500..2000）；SeekTo6000 后 4:3 屏幕 x=571、16:9 837 在窗口内，截图有白色 Yeti 混在街景里。

### 3.5 DropLoot / mKilledYeti / Zombologist

- `LevelRuntime.RequestZombieLoot` 最前（phase/award 早期 return 前）对 `actor.Definition.Yeti != null` 置 `_killedYeti=true`（源 7289-7293 在过滤前）；公开 `KilledYeti`。
- 在 LittleTrouble Rand(4) 门之后、FindZombieDef/DropLootPiece 之前，Yeti 走 `DropYetiDiamonds` 并 return：
  - `centerX = (int)actor.X + (int)body.Left + (int)body.Width/2`（running 用镜像 body：截断 X +42+21）；`centerY = (int)actor.Y - (int)actor.Altitude + (int)(115/4f)`（=int(mY)+28）。
  - `Audio.PlayCue("spawn_sun")`（FOLEY_SPAWN_SUN）；`AddCoin(CoinKind.Diamond, centerX-20/-30/-40/-50, centerY, CoinSpawnMotion.Coin)`。AddCoin 已实现 diamond 的 -15,-15、RandRangeFloat(0,.99)+（50..80）rate、动效 RNG；**不抽 Rand(30000)**，无 DropLootPiece 流程。
  - probe：head 阈值时实际生成 4 个 Diamond，Token.X 为 center-35/-45/-55/-65、Y=centerY-15（AddCoin 后的 top-left），Value=100；CueLog 见 spawn_sun + 4×chime；lethal 后不再多掉（sticky mDroppedLoot），钻石总数 4。
- 成就：`SpawnWave` 里 `hasDefinition && zombieDefinition.Yeti != null && Definition.Type=="adventure" && Definition.Index==Data.GetZombie(typeIndex).StartingLevel` → `ZombologistAwarded=true; ZombologistAwardCount++; log`。probe 一次 `SpawnWave(15)` 得 awarded=True/1（无 preview/无重复）。本 port 没有成就系统/存档字段/提示 UI，见残余。
- 另：`_killedYeti` 与 `ZombologistAwarded` 是 public probe-visible；不写 UserProfile。

## 4. 实测（全部为工作区 HEAD 00b0d83 的未提交改动）

| 命令 | 实际结果 | 日志/证据 |
|---|---|---|
| `dotnet build PVZGodotZP.csproj --nologo -v q` | 0 errors（最后一次增量 0 warning；cold 首跑见既有 103 warnings，未新增 error） | 本会话 stdout |
| `dotnet test tests/PVZGodotZP.Core.Tests/PVZGodotZP.Core.Tests.csproj --nologo -v q` | **已通过 1819 / 失败 0 / 跳过 0**（原 1811 + `W4YetiReplayR160Tests` 8 facts） | 本会话 stdout |
| R160 800x600 真窗：`rv2data-runner.ps1 -Tag r160_yeti_43_final -Resolution 800x600 -Scene res://src/Dev/R160World4YetiReplayProbe.tscn` | **R160 YETI REPLAY SUMMARY pass=38 fail=0 seed=20261213 wide=False**，exit0 | `D:/all/项目/DSH工作区/runs/r160_yeti_43_final/run.log` + png |
| R160 1280x720 16:9 真窗（`-Wide`） | **pass=38 fail=0 wide=True**，exit0；visible 1066x600 | `runs/r160_yeti_169_final/run.log` + png |
| R159 800x600（首轮首通 4-10） | **R159 STORMY410 SUMMARY pass=57 fail=0** | `runs/r160_reg_r159_43/run.log` |
| R159 1280x720 16:9 | **pass=57 fail=0 wide=True** | `runs/r160_reg_r159_169/run.log` |
| validate-data headless（隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `runs/r160_validate_data.log` |
| CoordinateGate.ps1 | **PASS: 186 files scanned** | `runs/r160_coordinate_gate.log` |
| LevelIdGate.ps1 | **PASS: 167 files scanned** | `runs/r160_levelid_gate.log` |
| 1-1 selftest（fresh isolated APPDATA，--headless --mute） | `LEVEL SELFTEST done passes=239 failures=0`，exit0 | `runs/r160_selftest.log` |
| `dotnet run --project tools/capabilities/CapabilityReport.csproj -- --check` | `capability report is current`（已 --write 重新生成） | 本会话 stdout |
| R151 4:3（回归抽查 Digger/Starfruit/SplitPea） | `R151 SUMMARY pass=39 fail=0` | `runs/r160_reg_r151_43/run.log` |
| R155 4:3（回归抽查 Pogo/Magnet） | `R155 SUMMARY pass=29 fail=0` | `runs/r160_reg_r155_43/run.log` |

- 双窗对比：R160 两窗 38 行 PASS 中，除 window/visible 1 行、8 个截图路径、preview screenX 1 行外，其余 28 条 gameplay detail 字符串**逐字相同**（timeline 10880、timer 1689、transition X 488.804→489.28、running X=489.28、镜像 span、钻石坐标、deade remove 等）。
- 调试中间日志仍在 `runs/r160_yeti_43{,_b,_c,_d}`、`runs/r160_yeti_169`（旧版因黑屏截图/离屏未采用）；正式证据是 `*_final` 两个 tag。
- 截图（`runs/r160_yeti_43_final/` 与 `runs/r160_yeti_169_final/`）：`replay_intro_preview_yeti_t0.png`、`replay_street_preview_yeti.png`（街景里有白色 Yeti；4:3 screenX571 / 16:9 837）、`replay_yeti_walk_in.png`（4:3 在野外行走的 Yeti 全身/16:9）、`replay_yeti_running_91.png`、`replay_yeti_eating_plant.png`、`replay_yeti_damaged_head_diamonds.png`、`replay_yeti_death_anim.png`。

**截图方法说明**：源 `DrawStormNight` 在非 flash 时画全屏纯黑（2857-2861），所以普通黑屏帧看不到角色。R160 在截图前用 `SetStormyStateForTest(Flash3,76)` 取得近乎透明的闪电视觉尾（白 alpha≈3/黑 alpha≈95）→ 截取真实 `LevelScene` 帧，然后恢复 `Normal/1_000_000` 让手动 Step 的确定性不被天气状态/抽签干扰。这只是 probe 的呈现钩子；**R159 的天气/抽签/57 项断言不受影响且仍 57/0**。

## 5. R160 覆盖点（全部 38 条 PASS，逐项非空实测）

- 真窗非 headless；窗口可见尺寸 4:3/16:9；data：Z_20 implemented + Yeti block + 19 implemented zombies、4-10 street types含 Z_20、allowed 仍 7 种无 YETI、Plan.Waves 20。
- 首轮 profile(Level40, AdventureFinished=false)：`WaveCount==20`、`WaveSchedule==Plan.Waves`（同引用）、composed 20 且没有 Yeti、preview 18/18 无 Z_20 entry/candidate/actor。
- 重玩 profile(Level40, AdventureFinished=true)：effective 30、flags 9/19/29、×3、Yeti 只在 index15 且 count1、final 无 Yeti、spend17；Plan.Waves 仍 20。
- 重玩 preview：capacity18、Z_20×1 + Z_11×1、19 slots、candidate 含 19；真实 preview ZombieActor 1 个、1350HP、anim_idle/Zombie_yeti、visible、HasObject、timer in 1500..2000、Speed .4；SeekTo6000 后 on-screen。
- 正常时间线到 Battle（TimelineTick 10880，guard 758）、BattleTick0 wcd200/waveIndex0/WaveCount30；`SpawnWave(15)` 得唯一 Z_20、WaveIndex16、ZombologistAwarded 1。
- spawn：HP1350/state0/timer 1500..2000/HasObject/Speed .4/anim_walk/rate 5.529/body 36..78/attack 20..70；真 ZombieActor visible、anim_walk、AutoAdvance=false、ShowsGroundShadow。
- 1 步：timer-1、仍 NORMAL、X 809→808.652（向左）；走 700 步进屏（4:3）并拍照。
- 走到 timer=1 再 1 Step：**State 91**、timer0、HasObject=false、WalkReverse=true、Speed .8、同一 tick X 488.804→489.28（向右）、WalkRateFps 11.059；snapshot Body 42/42、attack world 50..100、IsWalkingBackwards true；GroundShadowLayer item=(X+20,Y+92) 实测；真 sprite 仍 anim_walk。
- 吃：P_04 在 X+60（未镜像 attack 重叠 0，镜像后 overlap 30）→ 3 步内进入 Attacking；24 tick 后 P_04 HP 4000→3952（4/tick cadence 的 4 伤害）、Yeti 不位移、EatAnimationRateFps=20；plant 死后回 Walking，State91、Speed .8、继续向右。
- 逃跑：第二只 X=820 timer1 → 2 tick 转 running、52 tick 过 850 被移除，无 DeathStarted/ImmediateBodyRemoval true，无钻石 KilledYeti=false。
- 受伤：1350-451=899 → ArmDropped（无钻石，KilledYeti false）；再 -450=449 → HeadDropped（Award已真）、KilledYeti true、4 Diamond 精确坐标（running 镜像体 center=truncX+63，X 见日志 548/538/528/518、Y403=exp）、Value100、spawn_sun + 4×chime。
- 致死：Health0、Dying、DeathStarted、anim_death、DeathRateFps14、DeathAnimationTicks193、无额外钻石（仍 4）。死亡第 133 tick 触发 zombie_falling（0.68 timed event，与 Core 同），再经 hold+fade 共 159 步后 actor 被移除；WaveCount 仍 30、钻石仍 4。

## 6. 残余 / 未证（不宣称已全部还原）

1. **未独立复验**：本报告为实施者自审；按门禁仍需 fresh 独立机制/视觉/数据三席复验。
2. **ApplyBurn 的 YETI 分支未接**：源 8712-8730 对 YETI 走 PHASE_ZOMBIE_BURNED（SetAnimRate(0)、300 tick、DropLoot）；现 `ActorSimulation.ApplyBurn` 对 Yeti 仍会走普通 charred（或阈值内 TakeDamage）路径。4-10 传送带 8 种卡没有火源/樱桃/辣椒，常规 4-10 首轮/重玩不可达。若 lead 要求 Yeti×全植物交互矩阵（G5）含火，需要另开轮把 300-tick burned 状态与黑色呈现/持帧接上。
3. **MowDown 的 YETI puff 分支未接**：源 8586-8617 把 YETI 放进 REANIM_PUFF+PARTICLE_MOWER_CLOUD、DropHead/DropArm/DropHelm/DropShield、DieWithLoot 立即移除的列表；port 的 mower kill 仍给 YETI 走通用 LawnMoweredZombie 51-tick squash。正常 4-10 的 Yeti 在 1500..2000 tick 后即转向（约 X≈480），到不了左侧 mower 触发线；需被外部（冰冻/减速等 4-10 不可得卡）改变时序才可能。
4. `mKilledYeti` / `ZombologistAwarded` 只在 runtime 内存/admin log；未有成就存档字段/提示 UI/持久化，`LevelRuntime.Midlevel` 快照未存 `_killedYeti`（续局后为 false；源 SaveGame 有 KILLED_YETI 字段，本 port midlevel schema 未扩）。**R3-D1 的 restart carry 已接（§8）**：`QueueRestartCarryForNextBoard` → 下一 LevelScene `_Ready` 一次性消费 `mSawYeti`；midlevel `KILLED_YETI` 持久化仍未做。
5. 其它植物×Yeti：Ice/chill、Hypno、Chomper、Spudow、PotatoMine、爆炸击退等未逐一操作真窗（4-10 传送带没有这些卡；共享 Walker/ActorSimulation 的通用路径未改）。MindControlled/HeadDropped 时 UpdateYeti early-return 有 Core 测；`ApplyChill` 对 Yeti 的走路/吃时长未单独测。
6. 未做 [O] 1.0.0.1051 反编译核对；以上 [S] 均本地 PvZ-Portable d8be0dc 与本地 EN 1.0.0.1051 资产/既有口径。
7. 未重跑完整 20 波/30 波通关 E2E；probe 用已 compose 的 wave15 直接 SpawnWave(15) 做 Yeti 行为验证（此前 0..14 未生成）；不宣称整关 30 波通关、奖励/存档链在 replay 已重验。
8. `StreetPreview.Count=19` 与 `Capacity=18` 的差是源 per-type clamp 的真实结果（无全局封顶），不是漏了 1 个槽；若 UI 假设 Count==Capacity 需避免，但这是源行为。

## 7. 改动文件（全部 uncommitted）

- 新增：`src/Actors/World4Yeti.cs`、`src/Dev/R160World4YetiReplayProbe.cs` + `.tscn`、`tests/PVZGodotZP.Core.Tests/W4YetiReplayR160Tests.cs`、本文件。
- 修改：`src/Data/GameData/actors.json`（Z_20）、`src/Actors/ActorDefinitions.cs`、`ActorCatalog.cs`、`ActorComponentFactory.cs`、`ComponentParameterRules.cs`、`WalkerComponent.cs`、`ZombieAttackRules.cs`、`ActorSimulation.cs`、`src/Data/StreetPreviewInterpreter.cs`、`StreetPreviewRules.cs`、`src/Level/ActorSceneBridge.cs`、`LevelRuntime.cs`、`LevelRuntime.Waves.cs`、`LevelRuntime.Battle.cs`、`LevelRuntime.Coins.cs`、`LevelScene.cs`、`docs/CURRENT_CAPABILITIES.md/.json`；测试同步更新：`CapabilityReportTests`、`DataCrossValidatorTests`（dataOnly 门禁主体改 Z_21 BUNGEE）、`NightShadowR56Tests`、`PoolStreetPreviewR129Tests`、`W4Level410R141Tests`（预览加 isStormyNight:true）、`W4PogoMagnetR155Tests`、`World3KelpR116Tests`、`World3VehiclesR116Tests`、`ZombieCriticalDeathTests`、`ZombieVisualRootR42Tests`、`ZombieWalkSyncTests`（实现数 18→19、known components 38→39、walking 16→17、shadow 44→45、visualRoot Z_20=(15,-28) 等预期）。
- 本地 ignored：`assets_local/generated/startup_slice/images/particles/ZombieYetiHead.png`。


## 8. R3-D1 修复 — 击杀 Yeti 后 Restart 的 mSawYeti one-shot carry（第三轮独立数据复验）

> 起点 HEAD=`476aaa1`（工作区含其它并行代理的改动；本代理未 commit）。R3-02（running Yeti + MindControlled 方向）按 lead 分配给 `w4-actor-splitstar-digger`，本代理**没有改 WalkerComponent/World4Yeti 方向**，只做 R3-D1（本文件/LevelRuntime/LevelScene/WaveReplayRules/探针/Core）。

### 8.1 原版顺序（并纠正本文原稿的错误句）

- `Board.cpp:1222` **先** `PickZombieWaves();`；`PickZombieWaves` 的 `:728-733` 只有 `aWave == mNumWaves/2 && !mApp->mSawYeti` 才 `PutZombieInWave(YETI)`；`:1227` **之后** 才 `mApp->mSawYeti = false;`。
- `LawnApp.cpp:1000-1008 FinishRestartConfirmDialog()` 与 `NewOptionsDialog.cpp:374-381` 在创建新 board 前 `mSawYeti = mBoard->mKilledYeti;`。`Zombie.cpp:7290-7292` 的 Yeti `DropLoot()`（爆头掉钻即触发，不要求真 dead）置 `mKilledYeti=true`；`CheckForBoardEdge` 的 Yeti 逃跑走 `DieNoLoot`，不置该 flag。
- 因此正确语义是 **one-shot**：击杀 Yeti → 本局 Restart → 新 board 的 PickZombieWaves 看到 `mSawYeti=true`，index15 不放 Yeti（预览来自同一 `mZombiesInWave`，也不再有）→ 随后 `:1227` 复位 false → 下一 board 的 `KilledYeti` 为 false → 再 Restart 又恢复 Yeti。Yeti 逃跑（KilledYeti=false）→ 下一 board 仍有。普通菜单重进/下一关从未设置 `mSawYeti`。
- 已把本文 §1 表格、§3.4 以及 `W4_LEVEL410_R141.md` 的对应句从“1227 在 PickZombieWaves 之前”改为以上正确顺序。

### 8.2 实现

- **`src/Simulation/WaveReplayRules.cs`**：`BuildFinishedAdventureStormySchedule(first, data, bool sawYeti = false)`。`sawYeti=true` 直接返回 `baseSchedule`（`BuildFinishedAdventureSchedule(first,data)`）：仍是 30 波、flags 9/19/29、×3、replay points，但不加 index15 YETI、无 `AddIntroducedAtHalf`、`IntroducedZombieTypeIndex=-1`，index15 SpendBudget 21（有 Yeti 时 17）。预算 compose 逐波等于 plain replay。
- **`src/Level/LevelRuntime.cs`**：ctor 末尾新增 `bool sawYeti=false`；`SawYetiBeforePick` / `YetiReplaySuppressed` 只读/诊断属性。Stormy replay 条件成立时把 sawYeti 传给 builder（仍由数据 Stormy block + `StormyNightRules.CanSpawnYetis(AdventureFinished,Level)` 门控）；compose 与 `StreetPreview` 都继续使用同一 `_waveSchedule`，所以抑制后的 wave/preview 自动一致。`sawYeti` 只在本次 ctor 读取（等价 1222 读取 → 1227 复位）。
- **`src/Level/LevelScene.cs`**：
  - 静态 one-shot：`_pendingRestartSawYeti` + `_pendingRestartSawYetiLevelId`；实例 `_sawYetiFromRestart`。
  - `_Ready` 在消费 `pendingLevelId` 之后、设置 `_levelId` 之前，对**完全相同 level** 读取并清空 static；`RebuildActorsAndRuntime()` 把 `sawYeti: _sawYetiFromRestart` 传进 `new LevelRuntime(...)`，构造后立刻清实例字段（= Board.cpp 1227 的 reset；同一场景内 invalid-resume 再次 Rebuild 不会重放 carry）。
  - 新 public 入口 **`QueueRestartCarryForNextBoard()`**（RestartLevel 原来 queue 的位置改调它）：`sawYeti = _runtime?.KilledYeti == true` → 写 static carry → `StartupTransition.QueueLevelRestart(levelId)`（无 autoload 时写既有 `_fallbackPendingLevelId`）→ 返回 levelId。RestartLevel 随后 reload 既走原流程；probe 可直接调用该实际函数来驱动“同一重启路径”而无需点 UI/避免 Godot ReloadCurrentScene 把探针自己换掉。
- 语义对照（Core + R160）：正常重玩（不带 carry）→ index15 Yeti=1；击杀后 restart carry=true → 该 board Yeti=0、preview Z_20=0、KilledYeti=false；该 board 再 restart（carry=false）→ Yeti=1；逃跑 DieNoLoot 不改 `KilledYeti` → 不带 carry 的下一局仍有 Yeti。`_killedYeti` 仍只在 `RequestZombieLoot` 写（`KilledYeti` getter 现也是生产 restart carry 的读取点）。
- 未纳入本轮：`LevelRuntime.Midlevel` 的 `KILLED_YETI` / `mSawYeti` midlevel 快照持久化（仍为残余；见 §6.4）。

### 8.3 本轮实测（R3-D1 增量；工作区并行改动仍在，未 commit）

| 项 | 实测 | 日志 |
|---|---|---|
| build | 0 errors | 本会话 stdout |
| Core 全量 | **1833/0（工作区合并态：含 w4-actor-splitstar-digger 并行新增；本代理 W4YetiReplayR160Tests 9/9）** | 本会话 stdout |
| `W4YetiReplayR160Tests` | **9/9**（+新 `StormyReplaySchedule_SawYetiCarry_SuppressesIndex15YetiAndPreview_ThenNextBoardRecovers`：saw=false→15有 Yeti；saw=true→30波同 flags/×3、introduced=-1、w15 spend21、composed 与 plain replay 逐波相等、全 30 波无 Yeti、preview 18 Capacity 且 Z_20 entry/candidate 0、Ducky1；再 saw=false→Yeti 回 index15+preview Z_20x1） | 本会话 stdout |
| R160 800×600 真窗 | **pass=45 fail=0**（原 38 + R3-D1 6 条 + 1 张 screenshot capture 条） | `D:/all/项目/DSH工作区/runs/r160_yeti_43_r3d1/run.log` |
| R160 1280×720 16:9 真窗 | **pass=45 fail=0** | `runs/r160_yeti_169_r3d1/run.log` |
| R159 首轮 4-10 双窗（复跑） | **57/0 × 双窗** | `runs/r160_reg_r159_43_r3d1、runs/r160_reg_r159_169_r3d1` |
| validate-data | **exit0，`LEVELS OK levels=50 ... crossIssues=0`** | `runs/r160_validate_data_r3d1.log` |
| CoordinateGate / LevelIdGate | **Coordinate 187 files PASS / LevelId 168 files PASS** | `runs/r160_*_gate_r3d1.log` |
| 1-1 selftest | **239/0** | `runs/r160_selftest_r3d1.log` |

R160 R3-D1 实际 detail（4:3；16:9 gameplay 字符串相同，只 window/screenX/screenshot path 不同）：

- 前置：`killedYeti=True waves=30 w15yeti=1`；`QueueRestartCarryForNextBoard() → queuedLevel=4-10`。
- 新 LevelScene（因 carry 重新建，profile 仍已通关）：`waves=30 saw=True suppressed=True introduced=-1 w15spend=21 yetiWaves=[] killed=False`；**30 波仍成立**，但 **w15 无 Yeti**；preview `previewCount=18/18 entries=[Z_01x6,Z_02x4,Z_03x3,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1,Z_20x0] actorZ20=0`；截图 `r160_yeti_43_r3d1_restart_suppressed_street_preview_no_yeti.png`（街景无白色 Yeti）。
- one-shot：suppressed board `killed=False awarded=False`；再 `QueueRestartCarryForNextBoard()`→level4-10；新 LevelScene：`saw=False suppressed=False yetiWaves=[15] z20=1 preview=19/18` → Yeti 恢复。

**测试入口说明**：`QueueRestartCarryForNextBoard()` 是生产 `RestartLevel` 实际调用的同一方法（它读 `_runtime.KilledYeti`、设置 one-shot 并排队 level）。R160 不点暂停/确认 UI、也不真的 `ReloadCurrentScene`（那会把 probe 当前场景替换掉）；改为调用此方法后 `QueueFree` 旧场景、用既有 `BootScene` 新建一个真实 `LevelScene` 让 `_Ready` 正常消费 carry。这与 reload 后新场景走的是同一条 `_Ready`/`RebuildActorsAndRuntime`/`LevelRuntime` 路径（包括 `StartupTransition` 或 fallback 的 pending 处理），并已实测上述 one-shot 循环。

**R3-02 状态**：本代理按 lead 的分配没有改 `WalkerComponent`/`World4Yeti` 方向（该修复归 `w4-actor-splitstar-digger`）；本轮 R160 的既有 38 条断言未包含 MC×running 新断言。
