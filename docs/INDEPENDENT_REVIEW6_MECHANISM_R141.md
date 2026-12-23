# W4 独立验证 #6 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（本席 fresh 第六轮，成员 `w4-review6-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=67f53c81a77980c37023f11b5c2234feadfe7963`（`67f53c8`，2026-12-24 第五轮 review 修复后）。
> 日期：2026-12-24（+08:00）。只读验证：本席未改 production/test、未 commit；主仓开始时 `git status --short` 空；唯一主仓新增为本报告。工作脚本/隔离 HEAD 副本/新探针全部位于 `D:/all/项目/DSH工作区/work/r6mech/` 与 `runs/r6mech_*`。
> 口径：`[S]` = 本地 PvZ-Portable `work/pvz_research/_src/PvZ-Portable/src`（GOTY 口径，路径实际在 `D:/all/项目/DSH工作区/work/` 下）；`[P]` = 本席本轮实跑（全新 tag、隔离 profile、真窗口或工作区副本）；未做新的 `[O]` 反编译。

## 0. 结论（先给 lead）

**FAIL（第六轮）。** 第五轮点名的烧灼修复 **R5-01 / R5-02(DYING/BURNED 主链) / R5-03 / R5-V1 / R5-V2 / R5-V3** 在本席新 tag 的真窗口 R164 中双窗 **33/0**，视觉/状态逐项通；**golden 审计重录也已恢复全量 30/0**。但 R5-02 的 mower 修补只覆盖了 `!IsAlive`（DYING/BURNED），漏掉源 `MowDown` 的 alive 特殊类型 puff 分支与源 mower 目标门 `EffectedByDamage(127)` / `IsTangleKelpTarget()`；本席用真窗口工作副本新复现了两条 mower 不等价。**F-08 transition tick、N-02 Intro pause 仍未修**，且 N-02 由前三轮的只静态证据升级为**真窗动态复现**。

| 项 | 第六轮判定 | 核心证据 |
| --- | --- | --- |
| R5-01 气球烧灼 | **PASS（本次范围）** | R164 双窗 33/0；`runs/r6mech_burn{43,169}/run.log` |
| R5-02 DYING→Burn、RowBurn、puff 主链 | **PASS（仅 !IsAlive 两态）** | 33/0；真实 bridge RowBurn/AreaDamage + mower dying/burned 各通过 |
| R5-03 / V1 / V2 / V3 呈示 | **PASS（本次范围）** | 黑 body/shield、无 additive、粒子继续、血显保留、Dancer hold/Age/spotlight、盾臂姿态 |
| golden 重录 | **PASS：全量 30/0**（单 case 顺序耦合仍存） | `work/r6mech-golden-run.log`；`--golden-only=1-8-chooser-six` 仍 1 pass/3 fail |
| **R6-01** alive 的 Digger 被 mower 撞到应 puff+DieWithLoot，却进 51-tick squash | **FAIL（新独立确认）** | 真窗 1-2：`MowerSquashStarted=true`，`Phase=Dying`，未删除、无 Puff；源 `Zombie.cpp:8586-8616` |
| **R6-02** mower 目标门漏 `EffectedByDamage(127)`（含 MindControlled 排除）与 `IsTangleKelpTarget()` | **FAIL（新独立确认；旧门洞）** | 真窗 1-2：MindControlled 的 Z_01 仍被 mower 秒杀 `kills=1`；源 `LawnMower.cpp:208-235`、`Zombie.cpp:8088-8105` |
| **F-08** Battle transition tick | **FAIL（仍未修）** | 新 R159 双窗 `BattleTick0`：wcd=200/200、belt=200、cards=0；源同 tick 应开始递减 |
| **N-02** Intro ESC pause | **FAIL（仍未修，本轮首次真窗动态）** | 4-10 Intro t=2000：ESC 后 treePaused=true、musicPaused=true、RAIN 停且 PausedForGamePause=true |

## 1. 本轮实际跑了什么（全部 fresh）

| 项 | 结果 | 证据 |
| --- | --- | --- |
| 基线 | `67f53c8…`；`git status --short` 开始时 0 行 | 本会话 |
| Build | `dotnet build PVZGodotZP.csproj --nologo -v q` → exit0，**0 warning / 0 error** | `work/r6mech-build.log` |
| Core 全量 | `dotnet test …PVZGodotZP.Core.Tests.csproj` → **1851 passed / 0 failed / 0 skipped** | `work/r6mech-core.log` |
| R164 burn 真窗 800×600 | `r6mech_burn43`，exit0，**33 PASS / 0 FAIL** | `runs/r6mech_burn43/run.log:329` |
| R164 burn 真窗 1280×720 -Wide | `r6mech_burn169`，exit0，**33 PASS / 0 FAIL**（visible=1066×600） | `runs/r6mech_burn169/run.log:329` |
| R159 4-10 真窗 800×600 | `r6mech_159_43`，exit0，**57 PASS / 0 FAIL** | `runs/r6mech_159_43/run.log:385` |
| R159 4-10 真窗 1280×720 -Wide | `r6mech_159_169`，exit0，**57 PASS / 0 FAIL** | `runs/r6mech_159_169/run.log:385` |
| Golden（全量 manifest 顺序） | exit0，**pass=30 fail=0**，67984ms | `work/r6mech-golden-run.log`；仓内 `build/save-golden-run/stdout.log` |
| Golden `--golden-only=1-8-chooser-six-r99-head` | exit1，**pass=1 fail=3** | `work/r6mech-golden-single.log` |
| 工作区真窗 Intro pause 探针 | exit1，**4 pass / 2 fail**（两条均 SOURCE-EXPECTED） | `work/r6mech/pause-run-b/run.log:223-233` |
| 工作区真窗 mower 探针（1-2） | exit1，**3 pass / 2 fail**（两条均 SOURCE-EXPECTED） | `work/r6mech/mower-run-g/run.log:190-201` |

命令/runner 均为 `pwsh -NoProfile -File work/r142-chooser-rerun.ps1 -Tag <新tag> -Locale en -Resolution <res> [-Wide] -Scene res://src/Dev/<probe>.tscn -TimeoutSec 300 -NoBuild`，runner 自带 `--mute` 与独立 APPDATA/profile。**本轮没有重跑** `--validate-data`、capability、CoordinateGate/LevelIdGate、1-1 selftest、R151/R160/R161/R162/R163/R129/R47/R127/R141Audio/R141Fog 等；不代表它们本轮结果。

### 1.1 本轮换的方法（相对前五轮）

1. **N-02 从静态链升级为真窗动态**：在 `D:/all/项目/DSH工作区/work/r6mech/repo` 用 `git archive HEAD` 建立工作区副本（assets_local 仅 junction、.godot 复制），仅在该副本加 `R6IntroPauseAudioProbe.cs/.tscn`，打开真实 4-10 `LevelScene`、走到 Intro timeline=2000（`DaveCanPause=true`）、调用真实 `_UnhandledKeyInput(Escape)`，读 `AudioDirector` 的 music/RAIN 池 slot。主仓未新增/修改该探针。
2. **把 `MowDown` 的完整源条件表与 `!snapshot.IsAlive` 实现做集合对照**，发现 R5-02 只修了 DYING/BURNED 两态；用工作区副本 `R6MowerPuffProbe.cs/.tscn` 在真实 1-2 Battle 里把活 Z_18 放到 mower 判定矩形，确认错误地走 `BeginMowerSquash`。
3. **对 mower 前置目标门另做反例**：同一探针把 Z_01 `StartMindControlled` 后放到 mower 前，源应被 `EffectedByDamage(127)` 排除，端口被秒杀。并静态核对 `IsTangleKelpTarget`。
4. **golden 重新录制做字段级独立审计**：把 `9cfb5fb` 与 HEAD manifest 用 JSON 递归 diff（16 字段/4 case），再把 HEAD 30 个 expected 与 `build/golden-observed-round11.json` 逐项比对（0 mismatch），然后自己 fresh 全量重跑；另跑单 case 检查顺序耦合。
5. 两个 R164/R159 探针均用全新 tag 和 runner 的独立 profile；没有引用旧轮的日志结论作为本轮 pass。

## 2. 第五轮烧灼修复逐项复核（PASS 范围）

### 2.1 R5-01 气球烧灼 — PASS

- `[S]` `Zombie::ApplyBurn` `Zombie.cpp:8670,8712-8729` 对 `IsFlying()` 走 `PHASE_ZOMBIE_BURNED` 300 tick、`SetAnimRate(0)`、`DropLoot`，`UpdateBurn` `4302-4309` 到 0 `DieWithLoot`；`IsDeadOrDying` `9624-9631` 使后续 TakeDamage 拒绝；`TakeDamage` `7977-7980` 关门。
- 端口：`ActorSimulation.cs:750-762` 在 `ApplyDamage` 的 Burn 入口先进 `ApplyBurn` 并允许 DYING；`1190-1207` 给 flying balloon 置 `IsBurnedPhase/BurnedPhaseCounter=300/StateTimer=300/State=Burned/Flying=false`；`Step` `242-245` 先走 `StepBurnedPhase`；`1228-1238` 只减计数/加 Age/到 0 DieWithLoot。
- `[P]` R164 两窗均：`burn=True phase=True counter=300 state=2 alive=False tint=(0,0,0,1) sprite=True`；再打 `ApplyDamage(10)` 返回 false、HP 270 不变，再 `ApplyBurn` false，无 AshDeath/移除，counter 仍 300（`runs/r6mech_burn43/run.log:119-120`，169 同）。
- 证据限制：这是 `--mute` 下的 Core 状态/呈现断言；未做自然火源命中 Fuse 的完整路径。

### 2.2 R5-02 DYING / BURNED 主链 — PASS（仅本次测试到的两态）

- `[S]` `Zombie::ApplyBurn` `8694-8711` 先对 DYING 等 phase `DieWithLoot`；爆炸范围 flags=127（含 `DAMAGES_DYING` bit5，`ConstEnums.h:265`）不排除 DYING；`MowDown` `8586-8617` 的 DYING/BURNED 走 puff+DieWithLoot。
- 端口：`CombatEligibility.CanReceiveAreaDamage` `CombatDamage.cs:128-134`；`ActorSceneBridge.cs:1636-1660`、`1718-1744`；`LevelRuntime.Mowers.cs:324-342,385-398`；`ActorSimulation.cs:750-783,845-849,1087-1132`。
- `[P]` 两窗：真实 bridge `ApplyAreaDamage(Burn, range=All)` 对 staged DYING → hits=1、Removed/Phase Dead/ImmediateBodyRemoval、无 burned/AshDeath；真实 `RowBurnRequest(All)` → hits=1、冷效果两计数归零、立即 DieWithLoot；running mower 对 DYING 与 `IsBurnedPhase` 的 Z_01 均 puff、kills+1、无 MowerSquash（`runs/r6mech_burn43/run.log:307,312,322,326`，169 同）。
- **范围警告**：通过只说明 `!snapshot.IsAlive` 两个状态；见 §3.1/§3.2，源分支还有大量 alive 情况，且该 puff 分支内还缺源 `MOWER_CLOUD` 与 `DropHead/DropArm/DropHelm/DropShield` 调用（作者自述 `docs/W4_REVIEW5_BURN_R165.md:53-54`；源 `Zombie.cpp:8603-8615`；端口 `LevelRuntime.Mowers.cs:387-394` 只发 Puff OneShotReanim 后 `KillActorWithLoot`）。后两点本席只源核对，未另做逐像素/音效动态。

### 2.3 R5-V1/V2/V3 + R5-03 呈示 — PASS（本次范围）

- `[S]` `DrawReanim` `5681-5689` (BURNED 黑体、无 additive)、`5757-5762` (shield 同黑)、`4315` (Age 仍 ++)；`RemoveIceTrap` `8685-8688/8380-8390`；BURNED 只跑 UpdateBurn `4332-4335`。
- 端口：`PlantZombieActors.cs:2657-2674` 黑 tint/黑 shield、`:2024-2028,2411-2422` 持 body、`:2976-3037` 只停 body/companion tick 而继续 limb-particle/`StepTrackParticles`；`Actor.cs:303-307` health overlay 用 `IsAlive || IsBurnedPhase || IsBobsledBurned`；`ActorSimulation.cs:1228-1238` Age increments；`ActorSimulation.cs:768-771` IceTrap 清零；`PlantZombieActors.cs:2731-2734` shield-arm eating 保留。
- `[P]` 双窗 R164：headless Z_01 烧后 `tint=(0,0,0,1)`、`HasExtraAdditivePass=false`、Sprite visible、Health 70、overlay visible；12 tick：ages 6→18、positions 改变、cursor `0.793→0.793`、AutoAdvance=false、Age 6→18、counter 288；shield Z_07 body/shield 都黑且 `_shieldArmPose=1` 保持；Dancer clip `anim_armraise` 保持、AutoAdvance=false、cursor 0、state/timer 冻结、Age 122→134、spotlight modulate 等于 `RgbForAge(134)`。截图 `runs/r6mech_burn169/r6mech_burn169_burned_headless_t12.png`、`r6mech_burn169_burned_balloon_t0.png`、`r6mech_burn169_burned_dancer_t12.png` 目检：headless body/balloon body 均黑色，health 标签仍在；Dancer 黑体且 spotlight 仍亮。
- 小残余（非本席新失败）：`ApplyBurn` 仅把 `IceTrapTicks=0`，没有源 `RemoveIceTrap()` 的 `UpdateAnimSpeed()/StartZombieSound()` 副作用；R5-03 的“冻结且掉头后烧”窗口短，本席未动态证明其可听/可感差异。`MOWER_CLOUD` 缺件已由作者列出，本轮未新增验证。

## 3. 新确认的仍存不等价

### R6-01 [中][新独立确认；R5-02 的范围不完整] 活着且源列在 `MowDown` puff 表的特殊僵尸，仍进 51-tick squash / 通用伤害

- **源 `[S]`** `LawnMower.cpp:208-235` 对同行非 MOWERED 目标直接调 `MowZombie → Zombie::MowDown`。`Zombie.cpp:8586-8617` 的 puff 分支不是只列 DYING/BURNED：它还包括 `PHASE_POLEVAULTER_IN_VAULT`、`PHASE_RISING_FROM_GRAVE`、`PHASE_DANCER_RISING`、`PHASE_SNORKEL_INTO_POOL`、`ZOMBIE_DIGGER`、`ZOMBIE_YETI`、`ZOMBIE_DOLPHIN_RIDER`、`IsBobsledTeamWithSled()`、`IsFlying()`、`mInPool` 等，全部走 `REANIM_PUFF` + (mower_cloud) + Drop* + `DieWithLoot()` 立即移除；只有其余 alive 普通类型才走 51-tick LawnMoweredZombie overlay。
- **端口**：`src/Level/LevelRuntime.Mowers.cs:385-400` 用 `if (!snapshot.IsAlive)` 才 puff；其余只会 `ApplyDamageToActor(1800, DamageKind.Mower)`（:400）。`ActorSimulation.cs:610-619` 在该 damage 死亡后调 `BeginMowerSquash`（`ActorInstance.cs:1372-1392`）。因此 IsAlive=true 的 Z_18（数据 `actors.json` `mowerSquash` 存在，bodyLeft=50/28）不会 puff，而是设 `MowerSquashStarted`、51 tick 后才 Remove。
- **真窗工作区复现 `[P]`**：在隔离 HEAD 副本 `D:/all/项目/DSH工作区/work/r6mech/repo` 的 `R6MowerPuffProbe.cs/.tscn`（未进主仓）里打开真实 1-2 Battle；先确认 row2 mower Idle，再用公开 `rt.Bridge.Spawn(ActorSpawnRequest("Z_18", -30f, rowY, 2, true, false, …))` 形成真实 overlap（x=-30, bodyLeft=50 使左缘 20< mower 右缘 29）。一 tick 后日志（`work/r6mech/mower-run-g/run.log:190-191`）：
  - `R6MOWER OBSERVED phase=Dying alive=False squash=True remove=False immediate=False killsBefore=0 killsAfter=1 puffs=0->0 mowerPhase=Running ... guard=1`
  - 源期望：`RemoveRequested=true, Phase=Dead, ImmediateBodyRemoval=true, MowerSquashStarted=false, Puff OneShotReanim +1`。
- **可达性**：`src/Data/Levels/4-6.json`、`4-7.json`、`4-10.json` 的 `allowedZombies` 含 `DIGGER_ZOMBIE`；这些关 `lawn` 未覆写 mowerRows，故按 `LevelRuntime.Mowers.cs:94-106` 给所有 playableRows 配 mower。正常同排前一个僵尸触发 mower 后，向右扫的 mower 会追上 Digger；不是纯理论。其余 alive 类型（Yeti 4-10 通常追不上 mower 的旧注、Dolphin/Bobsled 队伍/Flying 等）同类，本席不逐一给自然录像。
- **影响**：可见 51 tick 的 LawnMoweredZombie squash（源为短 Puff+立即移除）、产生 Died/Drop 时序差异、可能少 head/arm/drop 事件，且与正在烧/将烧状态不同步。**方向**：在 `MowZombie` 以源完整谓词选择 puff（`!IsAlive` 之外检查 Vaulting/InPool/BalloonFlying/SledWithSled/Digger/Yeti/...），不要只用 IsAlive 代替 `MowDown` 分支；puff 还需补 `MOWER_CLOUD` 与相应 Drop*。

### R6-02 [中][新独立确认；旧 mower 目标门洞，R5-02 未补] `MowerOverlapsZombie` 没有 `EffectedByDamage(127)` 与 `!IsTangleKelpTarget()`：MindControlled/缠藻目标会被 mower 杀

- **源 `[S]`** `LawnMower.cpp:209-235`：跳过 `mDead`、Boss、不同 row，循环内要求 `mRow==mRow && phase!=PHASE_ZOMBIE_MOWERED && !IsTangleKelpTarget() && EffectedByDamage(127U)`，再查矩形 overlap（Balloon 还需 overlap>20）。`Zombie.cpp:8088-8105` 中 `127` 没有 `DAMAGES_ONLY_MINDCONTROLLED(128)`，故 MindControlled 僵尸被 `EffectedByDamage` 排除；`IsTangleKelpTarget` 也明确提前跳过。
- **端口**：`LevelRuntime.Mowers.cs:324-342` 的 `MowerOverlapsZombie` 新注释称“source gate only excludes mDead/MOWERED”，实际只判 `IsZombie / Phase==Dead / MowerSquashStarted / Row` 和几何，**没有调用** `snapshot.EffectedByDamage(127)`，也没有 MindControlled 或 TangleKelp 检查。`TangleKelpGrabberHandle/TangleKelpDraggedUnder/IsTangleKelpTarget` 只在 `ActorInstance.TangleKelp.cs:10-24` 等文件；`ActorSceneContracts.cs` 的 `ActorSnapshot` 不含 Tangle 字段，mower 路径完全未用。
- **真窗工作区复现 `[P]`**（同一 `R6MowerPuffProbe`，1-2 row1）：spawn Z_01 x=-30，`ActorSimulation.StartMindControlled(mcState, host)` 返回 true（`mindControlled=True`，已镜像 bodyLeft），下 1 tick mower：`work/r6mech/mower-run-g/run.log:199-200`
  - `R6MOWER MC-OBSERVED ok=True mindControlled=True phase=Dying alive=False remove=False x=-29.894 mowerPhase=Running kills=1 guard=1`
  - 源应保持 `mowerPhase=Idle, kills=0, actor alive`。
- **可达性**：`HYPNO_SHROOM`、`TANGLE_KELP` 在已路由 2-6..2-9、3-1..3-4、3-6..3-9、4-1..4-4、4-6..4-9 的 chooser pool 中（`src/Data/Levels/*.json`）；这些关都有 mower（默认 playableRows）。MC 僵尸朝左/靠近 mower 时会被错误碾死；缠藻目标静态同样漏门。
- **影响**：mower 相当于多杀了一类原版不会杀的对象，可能立即触发/推进失败与音频（mower_splat 等）差异；这是 mower 目标门，不是 UI 小差异。**方向**：在 `MowerOverlapsZombie` 前加 `snapshot.EffectedByDamage(DamageRangeFlags.All)`（按原 `127` mask）并补 TangleKelpTarget 的 snapshot/实时检查；为 MC、TANGLEKELP lock/drag 各补一条 mower Core/真窗回归。

## 4. 仍未关闭：F-08 与 N-02

### 4.1 F-08 [中][仍未修] Battle 转场 tick 的 UpdateGame / waves / conveyor 仍晚 1 tick

- `[S]` `LawnApp.cpp:373-378` `StartPlaying()` = `mBoard->StartLevel(); mGameScene=SCENE_PLAYING`；`CutScene.cpp:1420-1430` 在 cutscene 结束同 tick 调 `StartPlaying()` 后返回；`Board::Update` `Board.cpp:5721-5818` 在 `mCutScene->Update()` 后继续同 tick `UpdateGame()` (:5813) → `mMainCounter++`/`UpdateZombieSpawning` (:5679-5684) → `mZombieCountDown--` (:5353)；同 tick 末尾 `mChallenge->Update()` (:5815) → `UpdateConveyorBelt` (`Challenge.cpp:1890-1915`) → `mConveyorBeltCounter--` (:1383)。
- 端口：`src/Level/LevelRuntime.Advance.cs:138-147` 只有 `case LevelPhase.Battle` 才 `BattleTick++; UpdateBattle();`；`155-189` 在 transition tick 只补天气/rain，源码自己注释 `keeps its established transition-tick convention for UpdateGame/waves/conveyor (first UpdateBattle is BattleTick1)`（:176-182）。
- `[P]` 新 tag R159 双窗 57/0 但 **F-08 实测仍错**：`runs/r6mech_159_43/run.log:232` 与 `:257`（169 同）：`BattleTick0 ... state=Flash1/399 wcd=200/200 cards=0 belt=200`；`bt=98 belt=102 → bt=99 101 → bt=100 100`（:264/266/282 附近），即首波倒计时/传送带计时/首 tick sun/ice/fog/progress 全被平移 1 tick。源同 tick 应已 199（wave）、199（belt）。
- 注意：R159 的 PASS 文本 “F-08 ...” 只断言了 `Flash1/399`（`R159World4Level410Probe.cs:243` 附近），没有断言 `wcd/belt` 的 transition 值，不能据此说 F-08 关闭。
- **方向**：`StartBattle()` 后的 transition tick 也执行一次 UpdateGame/UpdateWaves/UpdateConveyor 等原版同 tick 逻辑，随后把 `BattleTick` 首次推进对齐（不要让测试期望继续锁定 200/200）。

### 4.2 N-02 [低-中][仍未修；本轮首次真窗动态复现] Intro 中 ESC 暂停会暂停音乐并静音 RAIN / foley_digger

- `[S]` `Board.cpp:4676-4691` `Board::Pause`：`if (!thePause || mApp->mGameScene != SCENE_LEVEL_INTRO) { mSoundSystem->GamePause(thePause); mMusic->GameMusicPause(thePause); }`。即暂停发生在 Intro 时不调用两个 pause 函数；恢复时 `!thePause` 才调用。
- 端口可达路径：`LevelScene.cs:3978-3985` ESC+Intro+DaveCanPause→`SetPaused(true, false)`；`:5492-5516` 允许 `Phase==Intro && DaveCanPause` 并 `GetTree().Paused=true`；`LevelRuntime.Dave.cs:189-191` 使 4-10 Intro 的 DaveCanPause 可达。`AudioDirector.cs:1020-1024` ProcessMode=Always；`:1041-1043` 每帧 `SyncTreePause()` → `:1260-1265` `PauseMusic(true)+SyncFoleyPauseState(true)` → `:1908-1918` 对所有 `MuteOnPause` cue 停声；`FoleyCueTable.cs:197` foley_digger、`:222-226` rain 标 `muteOnPause:true`。
- **本轮 `[P]` 工作区真窗动态**（真实 4-10、800×600、seed 20261213、独立 APPDATA、`--mute` 只指 bus 静音不是状态禁播）：在 `work/r6mech/pause-run-b/run.log:223-233`：
  - `R6PAUSE REACH guard=201 phase=Intro timeline=2000 daveCanPause=True offerPending=False`
  - BEFORE：`treePaused=False track=crazy_dave musicPlaying=True musicPaused=False musicPos=3.5091 rainSlot=0 rainPlaying=True pausedFlag=False`
  - 调真实 `_UnhandledKeyInput(new InputEventKey{Keycode=Escape,Pressed=true})` 并等 3 帧：`paused=True treePaused=True ... track=crazy_dave musicPlaying=False musicPaused=True musicPos=3.5672 rainLoopSounded=True rainLoopStillPlaying=False anyRainPausedFlag=True`
  - 两条源期望均 FAIL：`Intro pause leaves preview music unpaused`、`Intro pause leaves looping rain.ogg voice playing and no PausedForGamePause flag`（exit1，4 pass/2 fail）。
- **影响**：原版在 Intro 暂停时音乐继续、RAIN 继续（及 Digger 若有声也继续）；端口在暂停菜单打开后立刻静音并暂停。它只在 `DaveCanPause` 窗口可达（本席 4-10 timeline 2000），但这是正常可达的 Intro，而非理论分支。**方向**：把 Board::Pause 的 `SCENE_LEVEL_INTRO` 例外带入树暂停→AudioDirector 同步，Intro 暂停时不 `PauseMusic`、不 `MuteOnPauseFoley`；恢复时对称；新增真窗/音频状态回归。

## 5. Golden 重录独立审计

- **全量门禁 `[P]`**：`tools/save_golden/run-save-golden.ps1 -GodotBin <...>`, HEAD 67f53c8 → **`GOLDEN SAVE SUMMARY pass=30 fail=0` exit0**，耗时 67984ms（`work/r6mech-golden-run.log`；仓内 `build/save-golden-run/stdout.log` 有各 case PASS）。
- **字段级 diff**：`git show 9cfb5fb:tests/fixtures/saves/golden-manifest.json` 与 HEAD 副本递归比对，恰好 **16 处字段变化**、只在 4 个 case：
  - `1-10-battle-r99-head`（plantDigest, eventCount 19→33, eventDigest, rngStateHash F535…→F533…, stateDigest, behaviorHash）6 项；
  - `1-8-chooser-six-r99-head`、`2-1-chooser-six-r99-head`、`2-10-battle-r99-head` 各 3 项（eventDigest/stateDigest/behaviorHash）。
- 其余 manifest 字段/其它 26 case/fixture payload 未动；HEAD manifest 30 个 `expected` 与 `build/golden-observed-round11.json` 30 个 actual 逐字段比对 **0 mismatch**。结合 `docs/W4_GOLDEN_RECORD_R141.md` 与 R5 data 的容量18 源证据，R5-D1 的 golden 门禁已恢复。
- **顺序耦合仍未修（非 golden 全量 FAIL，但必须留痕）**：同一 HEAD 单独跑 `-ExtraArgs '--golden-only=1-8-chooser-six-r99-head'` → `GOLDEN SAVE SUMMARY pass=1 fail=3` exit1；失败字段 EventDigest/StateDigest/BehaviorHash（`work/r6mech-golden-single.log`）。即新 expected 只在“从前 case 顺序继承状态”的整段运行成立；单 case 重录/单 case 验证仍会红。作者也已说明全量按 manifest 序录制。修复/隔离前不要把单 case `--golden-record` 当独立审计。

## 6. 未验 / 限制（不得算 PASS）

- 本席没有做新的 `[O]` EN 1.0.0.1051 反编译/原版实机；所有 `[S]` 行号为本地 PvZ-Portable GOTY 口径，不能替代原版 exe 二元级证明。
- runner 运行带 `--mute`；工作区 Native 探针也带 `--mute`；音频结论是 AudioDirector/CueLog/FoleyPool 状态，不是人耳听觉验证。N-02 动态证明播放状态/池字段；没有实际波形输出。
- R164/R159 都是默认 seed 20261213；未跑新 seed/HD/1920×1080/全屏/CN。工作区额外探针只在 800×600、1-2 或 4-10 单场景、合成 staging（绑定官方 `StartMindControlled`/spawn API，不是自然鼠标整局）验证；未做 R6-01 的自然 4-6 mower→Digger 全程录像，未做 TangleKelp 动态，仅源/代码门证。
- 没有重跑：validate-data、capability、CoordinateGate/LevelIdGate、1-1 selftest、golden 以外旧 W1–W3 探针、R129/R160/R161/R162/R163/R151/R146/R141Audio/R141Fog/R47 等；这些不能由本席本轮结论签过。没有跑 4-10 30 波完整自然 E2E、奖励/存档、全植物×僵尸矩阵。
- R6-01 的 missing MOWER_CLOUD/Drop* 是作者自述+源核对，本席未做完整粒子逐帧/听觉验收；R5-03 `RemoveIceTrap` 的音效/速度副作用未动态核。

## 7. 证据索引 / 复现

- 工作区（相对 `D:/all/项目/DSH工作区/`）：`runs/r6mech_burn43/run.log`、`runs/r6mech_burn169/run.log`、`runs/r6mech_159_43/run.log`、`runs/r6mech_159_169/run.log`；R164 图 `runs/r6mech_burn{43,169}/*.png`。
- 仓外工作区副本：`work/r6mech/repo`（git archive HEAD + assets_local junction；加 `src/Dev/R6IntroPauseAudioProbe.{cs,tscn}`、`R6MowerPuffProbe.{cs,tscn}`，未进主仓）；`work/r6mech/pause-run-b/run.log`、`work/r6mech/mower-run-g/run.log`、`work/r6mech/pause-build.log`、`work/r6mech/mower-build.log`。
- 本轮机械/门禁：`work/r6mech-build.log`、`work/r6mech-core.log`、`work/r6mech-golden-run.log`、`work/r6mech-golden-single.log`、`work/r6mech/golden-manifest-old.json`、`work/r6mech/repo` 隔离副本（无主仓改动）。
- 端口证据：`src/Actors/ActorSimulation.cs:221-256,487-495,750-849,874-881,1087-1132,1190-1238`；`src/Actors/ActorInstance.cs:502,1099,1372-1392`；`src/Actors/CombatDamage.cs:60-72,128-134`；`src/Level/ActorSceneBridge.cs:1636-1660,1718-1744`；`src/Level/LevelRuntime.Mowers.cs:94-106,324-342,359-404`；`src/Level/LevelRuntime.Advance.cs:138-189`；`src/Presentation/Actors/Actor.cs:291-308`；`src/Presentation/Actors/PlantZombieActors.cs:2021-2028,2411-2422,2657-2674,2731-2734,2976-3037`。
- 原版 `[S]`：`Lawn/Zombie.cpp:4302-4315,4332-4335,5681-5689,5757-5762,7977-7980,8088-8105,8380-8390,8586-8617,8654-8730,9624-9631`；`Lawn/LawnMower.cpp:203-235`；`Lawn/Board.cpp:4676-4697,5328-5367,5659-5684,5721-5818`；`Lawn/Challenge.cpp:1377-1385,1890-1915`；`src/LawnApp.cpp:373-378`；`Lawn/CutScene.cpp:1420-1430`；`ConstEnums.h:265-267`。
- 文档输入：`docs/FIDELITY_GATES.md` 全 128 行（尤其 §2/§4/§7）、`docs/USER_BUG_LEDGER_W1_W3.md` 全 440 行、前五轮 `docs/INDEPENDENT_REVIEW{,2,3,4,5}_{MECHANISM,VISUAL,DATA}_R141.md`（查阅全部轮次标题/结论/FAIL 项，并逐行读全量第五轮三席；关键复发项按需回读原报告段落）；`docs/W4_REVIEW5_BURN_R165.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/ROUND11_PROBE_FIXES_R141.md`、`docs/W4_LEVEL410_R141.md`、`docs/W4_YETI_REPLAY_R160.md`、`docs/DIGGER_YETI_REVIEW3_R153.md`、`docs/VASEBREAKER_R141.md`、`docs/FOG_R141.md`、`docs/AUDIO_W4_R141.md`、`docs/BLOWER_BALLOON_R141.md`。
- 本席真实结论：本轮没有“零新问题”；R6-01/R6-02 是新增可复现项，F-08/N-02 仍阻断。未修改 production/test、未 commit；唯一主仓新增 `docs/INDEPENDENT_REVIEW6_MECHANISM_R141.md`。
