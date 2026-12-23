# W4 独立验证 #14 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十四轮，成员 `w4-review14-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=0b0d1f40393a466896c02fa2baa30146bcfe7b23`（Round28：R13-D01 Ladder null-walk Rand(2)、R13-M01 Snorkel mower、R13-V01/M02 Dancer/Backup z）。开工 `git status --short` 为空；审计期间另一席新增 `docs/INDEPENDENT_REVIEW14_DATA_R141.md`（非本席所写），本席未触碰、未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW14_MECHANISM_R141.md`。
> 只读边界：work-only 独立副本、探针、脚本、日志只在 `D:/all/项目/DSH工作区/work/r14mech/`、`runs/r14mech_*`、`appdata/r14mech_*`。未运行原版 exe / 未新反编译。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`（PvZ-Portable 口径）；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（runner 带 `--mute`，音频只按 CueLog/状态，不是人耳/波形）；`[W]`=work-only HEAD 副本 `work/r14mech/repo` 新增的独立探针 `R14MechanismAuditProbe`。

## 0. 结论（先给 lead）

**FAIL（第十四轮）。Round28 三位点名的 R13-D01、R13-M01、R13-V01/M02 指定症状均经 fresh 实跑关闭；但 R13-V01 采用的 ‘Dancer/Backup 本体放 slot4、Dancer head slot3’ 修法本身引入 2 条新的真实产品 FAIL（R14-M01 新回归、R14-M02 自然召唤路径错误），整体仍不能签 PASS。**

1. **R14-M01 [FAIL，新；Round28 z 修复直接新回归，双窗同值] Dancer/Backup 本体（slot4）与头（Dancer slot3 / Backup slot5）现在高于同排弹丸、割草机和升起的 Squash 等原版更高图层。**
   - [S] Dancer/Backup `aRenderOffset=8` → 本体 `303008`（`Zombie.cpp:651-671,898`），Dancer DropHead `mRenderOrder-1`=`303007`（`:3539,3558-3561`）；普通僵尸 4/5、植物 3020xx。但**同排弹丸 305000**（`Projectile.cpp:964`）、**割草机 306000**（`LawnMower.cpp:38`）、**RENDER_LAYER_PARTICLE 307000**（`ConstEnums.h:978-989`，Squash 于 `Plant.cpp:1521-1523` 把自身 mRenderOrder 改到 PARTICLE）都严格高于 Dancer 本体/头；Squash 升空后不是普通 3020xx 植物。
   - 端口 `ActorRenderOrderRules.cs:46,50-51,64-69` 把 Dancer/Backup 本体压成 `row*10+4`，head 规则（`:56`）得 Dancer head `row*10+3`、Backup head `+5`；而弹丸行层是 `row*10+2`（`ProjectileRowLayerRules.cs:61,71`、`LevelScene.cs:749-751`）、mower 是 `row*10+2`（`LevelScene.cs:1382`）、升起 Squash 是 `row*10+3`（`ActorRenderOrderRules.cs:59-66`）。因此 Dancer/Backup 本体/头**被画在弹丸、mower、Squash 之上**。
   - [P] 独立真窗 `C_Z`/`C3`/`C7`：1-3 fresh row2 真实节点 `ProjectileLayerRow_2` eff27、`Mower2` eff27；Dancer/Backup 本体 eff29（相对 z24）→ **29>27**；普通头 eff27、Dancer 头 eff28、Backup 头 eff30 → 均压过弹丸/mower。真实 `P_18` 自然走到 `STATE_SQUASH_RISING`（guard127，z23/eff28）：Squash eff28 应高于 Dancer/Backup（源 307000>303008），实际 Dancer/Backup 本体 eff29 盖住跳起的 Squash；Dancer 头 eff28 与 Squash **同 z** 且为后加入的 EntityLayer sibling（headIdx36 > sqIdx35）→ 头盖 Squash；Backup 头 eff30 也盖 Squash。E2/E3/E4 三条 FAIL。
   - 影响：1-3 等有 Dancer/Backup 的正常对局，豌豆/冰豆等飞行弹与 mower 会被 Dancer/Backup 身体/头遮住（源应弹丸/mower 在上），Squash 跳砸也会被遮；比 R13-V01 原症状更宽。修向必须是新的行带压缩/排序，让 high-offset 僵尸仍低于 305000/306000/307000，不能只把本体整体抬到 slot4。
2. **R14-M02 [FAIL，新；Round28 把 Backup 也当 offset8，违反自然召唤的 SetRow] 真实 Dancer snap 召唤的 4 个 Z_10 在源码中经 `SummonBackupDancer → SetRow` 重置为 offset4（本体 303004、头 303005），端口 Round28 却给它们 slot4/5（本体 24、头25）。**
   - [S] `SummonBackupDancer` `Zombie.cpp:2815-2833` 在 `AddZombie` 后于 `:2826` 调用 `SetRow(theRow)`；`SetRow` `:8183-8188` 直接 `mRenderOrder = MakeRenderOrder(RENDER_LAYER_ZOMBIE, mRow, 4)`（303004）。DropHead 默认 `+1`（`:3539`），只有 ZOMBIE_DANCER 改 -1（`:3558-3561`），故自然 Backup 头=303005。虽然 Initialize 的 Backup 先有 offset8（`:669-671`），自然路径随后必被 SetRow 改为4。**R13 VISUAL 报告 §3 第57行已写明 “SummonBackupDancer 的 SetRow 同样把 Backup body 变 303004”**，Round28 仍把 `Definition.BackupDancer` 并入 `IsHighOffsetZombie`（`ActorRenderOrderRules.cs:50-51`）。`SpawnSummonedZombie`（`ActorSceneBridge.cs:788-817`）没有任何 SetRow 复位。
   - [P] 独立真窗 1-3 fresh：真实 Z_09 以 AI 跑 350 tick 完成 snap，经 `BackupDancerComponent.SummonBackups` 真正召唤 4 个 Z_10（followers handles 62..65）。实测行/相对z = `row1 z14, row3 z34, row2 z24, row2 z24`；按源码 SetRow offset4 压缩应为 `row*10+1` = `11,31,21,21`。D2 FAIL。随后普通致死 Lead Dancer：`D_LEAD_HEAD` 得 leadHead z23，而 Backup 本体 z24 → **23<24**（源 303007>303004）；再致死同行 Backup：head z25（源应303005→压缩22），且 leadHead23 < backupHead25（源 303007>303005）→ D3/D4/D5 FAIL。同 z24 的 Lead 本体 idx32 早于 Backup 本体 idx35/36，Backup 为后 sibling 还会在同 z 下盖住 Lead 本体（源 Lead 303008>Backup303004，也反了）。
   - 备注：R13 之前的 Round26 端口把 Backup 放 slot1（本体21/头22），对自然召唤恰好是 source 303004/303005；Round28 为修 R13-V01 把 Backup 一起抬到 slot4/5 是回归。
3. **R14-T1 [测试期望问题，不计产品 FAIL] Round28 新 Core 用例 `R13_M01_SnorkelWalkingOrIntoPool_MowerGets51TickSquash...` 把 INTO_POOL 断言成 51-tick 压扁，与原版 puff 行相反；仅 synthetic 夹具不可达，真实产品路径被 mower 的前置 puff 拦截。** 详见 §3.3。

**指定修复判定：R13-D01 PASS；R13-M01（Walking 真窗）PASS；R13-V01/M02 原症状（Dancer head 低于普通僵尸/植物、后种植物 tie）PASS，但其新压缩槽产生 R14-M01/M02 两条新 FAIL。** 旧残项本轮未全量复测，不据此写全量零缺口。

## 1. 本轮 fresh 实跑（全部本席实跑，不引用作者 PASS 行）

| 检查 | 实测结果 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| 基线 | HEAD `0b0d1f40393a466896c02fa2baa30146bcfe7b23`；受审4文件 SHA-256 与 work 副本一致（`4AAFB94E…` ActorRenderOrderRules、`BA9403DE…` WalkerComponent、`753A415B…` ActorInstance、`C9D15FF0…` PlantZombieActors）；主仓开工 clean | 本会话；`work/r14mech/head.zip` 已解包后删除 |
| 主仓 Build | `dotnet build PVZGodotZP.sln -c Debug --nologo` → exit0，**0 errors / 0 warnings** | `work/r14mech/build-main.log` |
| Core 全量 | **1878 passed / 0 failed / 0 skipped**，exit0，13s | `work/r14mech/core-main.log` |
| 官方 R164 800×600 | **79 PASS / 0 FAIL**，exit0，12.9s | `runs/r14mech_burn43/run.log`（`R164 BURN SUMMARY … pass=79 fail=0 wide=False`） |
| 官方 R164 1280×720 -Wide | **79 PASS / 0 FAIL**，exit0，15.3s | `runs/r14mech_burn169w/run.log`（同 wide=True） |
| 独立 `R14MechanismAuditProbe` 800×600 | **20 PASS / 9 FAIL**，exit1；FAIL = C3,C7,E2,E3,E4（R14-M01）+ D2,D3,D4,D5（R14-M02） | `runs/r14mech_probe43a/run.log` |
| 独立 `R14MechanismAuditProbe` 1280×720 -Wide | **20 PASS / 9 FAIL**，exit1；逐条 PASS/FAIL/detail 与 43a 逐字相同，仅 META/SUMMARY wide=True | `runs/r14mech_probe169w/run.log` |
| validate-data | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r14mech/validate-data.log` |
| CoordinateGate / LevelIdGate | **PASS 189 files / PASS 170 files**，exit0 | `work/r14mech/coordinate-gate.log`、`levelid-gate.log` |
| 1-1 selftest（隔离 appdata，headless） | exit0，**passes=239 failures=0** | `work/r14mech/selftest.log` |
| capability `--check` | exit0 `capability report is current` | `work/r14mech/capability.log` |
| save-golden（`-GodotBin …console.exe`，隔离 env） | exit0，**GOLDEN SAVE SUMMARY pass=30 fail=0**，54.0s | `work/r14mech/save-golden.log`；stdout `PVZGodotZP/build/save-golden-run/stdout.log` |
| AudioRngR45 800×600 fresh | **33 checks / 0 failures** exit0 | `runs/r14mech_audio/run.log` |
| FoleyLiveProgressR50 800×600 fresh | **20 checks / 0 failures** exit0 | `runs/r14mech_foley/run.log` |

说明：独立探针 9 FAIL 是本席按真实源码比序新发现的 FAIL，不是探针语义错误；其 PASS 侧 20 条覆盖 D01/M01/M02 与真实 puff/自然召唤夹具。

## 2. Round28 指定修复逐项（源码 + 独立真窗）

### 2.1 R13-D01 — Ladder null-walk StartWalkAnim Rand(2) — PASS（dataOnly 模型 + fresh 真窗 RNG）

- [S] `Zombie.cpp:6754-6798`：`StartWalkAnim` 对存在 aBodyReanim 的 Ladder（walk 数据缺失仅端口 dataOnly）先 `PickRandomSpeed()=RandRangeFloat(.23,.37)`，再在普通分支 `Rand(2)`（`:6779`）；`DetachShield` `:8859-8877` 非吃时 `StartWalkAnim(0)`，吃时只 `anim_eat`（无 RNG）；`DropShield` Ladder 也无 foley。
- 端口 `WalkerComponent.cs:845-861` `RollWalkAnimation` 现即使 walk==null 也执行 `RollWalkAnimation` 的 `RollWalkAnimation` 主体：`:858 var roll=host.Rng.NextBelow(2)`，`walk!=null` 才赋值 animation；`StartWalkAnim` `:777-799` 仍先 PickRandomSpeed。Round28 真窗 Z22 走 mower 路径命中该函数（`ActorSimulation.cs:568-569`）。
- [P] `A_PRE`: Z_22 fresh `walkNull=True, shield=500/3, MowerSquash!=null`。`A_NONEAT`: before `F5346ED0556DFE0D`；独立克隆回放 `NextFloatRange(.14); NextBelow(2)` 得 `expTwo=F5346CD0556DFAA7`，只回放 speed 得 `expOne=F5346DD0556DFC5A`；实际 after=`F5346CD0556DFAA7` == expTwo != expOne != before；speed `0.2672` == .23+roll(.0372)。A1 PASS。
- [P] `A_EAT`: 将 Phase=Attacking 的 Z_22 走 Mower：before==after=`F53470D0556E0173`（0 draw），仍 squash/Dying/shield0/0。A2 PASS。A3/A4：T+50 ticks50 未移除、T+51 removed ticks51（Ladder 的 51-tick 主链未回归）。cues 从直接 ApplyDamage 无 `shield_hit`（A1 detail cues=[]），R12 抑制未回归。
- 未把 Z22 当真实可视 actor 通关：它仍 dataOnly（无 reanim/DamageStates，仅 5-x allowed 未路由）；本项为模型/Core+真窗宿主 RNG 级 PASS，与 Round28 声明一致。

### 2.2 R13-M01 — Snorkel Walking 普通 MOWDOWN 51-tick — PASS（真实状态）

- [S] `Zombie.cpp:8565-8651`：MowDown puff 表 `8586-8617` 含 INTO_POOL（`:8590`）和 `mInPool`（`:8601`），但 **Snorkel WALKING 不在 puff 表**，落普通分支 DropShield/DropHelm → `REANIM_LAWN_MOWERED_ZOMBIE` overlay + `PHASE_ZOMBIE_MOWERED`（`:8645-8650`）→ `UpdateMowered` 约 51 tick 后 DropHead/DropArm → DieWithLoot。`PlayDeathAnim 8923-8927` 的 Snorkel（Walking/IntoPool）DieNoLoot 只属普通死亡。
- 端口 `ActorInstance.cs:1078-1087`：`if (!mowerKill && HasComponent("snorkel") && Walking or IntoPool)`，mowerKill=`kind==Mower && MowerSquash!=null`（`:968`）。Walking 真窗不再被即时 DieNoLoot 吞掉。
- [P] `B_PRE`: 1-1 row2 Z_12 x=-17 `hp270, phase=Walking, snorkel=Walking, mowerData=True, MowerPhase=Idle`。`B_T`: 一次 `rt.Step()` 后 `squash=True, phase=Dying, hp0, !RemoveRequested, !ImmediateBodyRemoval, kills+1, mower=Running, head/arm=False, zombie_diedΔ0, cues exactly [mower,mower_splat]`（B1 PASS）。T+50：`ticks50, 未移除, 无头臂`（B2 PASS）。T+51：`removed ticks51, HeadDropped+ArmDropped, zombie_died×2`；新节点 `reanim/Zombie_snorkle_head.png`（eff27, idx32, g0, a190-220, v3.3, dur180）与 `particles/ZombieArm.png`（eff27, idx33, g0, a190-220, v3.4, dur60, spin-90）（B3 PASS）。
- [P] 对照 `B_CTRL_NORMAL`: 普通 10000 伤害仍 `RemoveRequested + ImmediateBodyRemoval + !MowerSquashStarted`（B4 PASS）。
- [P] 真实池状态：3-3 fresh 水上 row2 生成 Z_12 x760 → `BP_INTO` guard126：`snorkel=IntoPool, phase=EnteringPool, inPool=False, snapshot.IsMowDownPuff=True`（B5 PASS）；继续 120 tick → `BP_SWIM`: `WalkingInPool, InPool=True, snapshot.IsMowDownPuff=True`（B6 PASS）。这两态在真实 mower 循环 `LevelRuntime.Mowers.cs:420-443` 先走 puff 即时 DieWithLoot，不会进 `ApplyDamage(Mower)`，所以端口真实 IntoPool 仍按源 puff（正确）。

### 2.3 R13-V01 / M02 原症状 — 关闭（但新槽换来 R14-M01/M02）

- [P] `C_Z`（1-3 row2，真实 TryPlant 过场用 SUNFLOWER 卡）：old plant z20；Z_01 body z21；Z_09 Dancer body z24；Z_10 Backup body z24；`ProjectileLayerRow_2` 相对 z-22 / eff27；`Mower2` z22/eff27。
- [P] `C_HEADS`（三只同帧 Normal 致死）：ordinary head `particles/ZombieHead.png` z22/eff27 idx36；Dancer head `particles/ZombieDancerHead.png` z23/eff28 idx37；Backup head `particles/ZombieBackupDancerHead.png` z25/eff30 idx38。Dancer head23 > ordinary body21/head22/old plant20（C5 PASS），< own body24 与 Backup body24（C5 PASS）。
- [P] `C_NEWPLANT`: Dancer head 存在后 **真实 `rt.TryPlant(SUNFLOWER,col3,row2)` 成功**（ok=True），新 plant z20/eff25 idx39 < head z23 → 原先同 z 后种植物盖头的 R13-M02 **已关闭**（C6 PASS）。普通植物、后种植物不再 tie。
- **但**：head 不再压普通植物/普通头，却压过弹丸/mower/Squash 等原本在其上的源图层，且 Backup 本体/头映射错误，见 §3。

## 3. 本轮新 FAIL（均为 Round28 改动直接引入或直接依赖其新映射）

### 3.1 R14-M01（新，高/中）Dancer/Backup 高槽压过弹丸、mower、升起 Squash 与粒子层

| 项 | 内容 |
| --- | --- |
| 源证据 | `[S] Zombie.cpp:651-671` Dancer/Backup `aRenderOffset=8`；`:898` `mRenderOrder=MakeRenderOrder(aRenderLayer,mRow,aRenderOffset)`；`:244-245` 普通 offset4；`Board.cpp:477-483`；`ConstEnums.h:978-989` PLANT302000 < ZOMBIE303000 < PROJECTILE305000 < LAWN_MOWER306000 < PARTICLE307000；`Projectile.cpp:964` 弹体 305000；`LawnMower.cpp:38` mower 306000；`Plant.cpp:1521-1523` Squash 进 RISING 改 PARTICLE 307000；`Zombie.cpp:3539,3558-3561` Dancer head = 本体-1=303007、普通/Backup head+1。故源顺序恒为 Dancer head303007 < Dancer/Backup body303008 < 弹丸305000 < mower306000 < Squash/粒子307000。 |
| 端口根因 | `src/Actors/ActorRenderOrderRules.cs:46,50-51,64-69`：`HighOffsetZombieSlot=4`，Dancer or Backup → 本体 `row*10+4`；`:56` Dancer head -1=slot3、Backup head +1=slot5；弹丸行层 `src/Core/ProjectileRowLayerRules.cs:61,71`=slot2（`LevelScene.cs:749-751` 实际安装）；mower `LevelScene.cs:1382`=slot2；升起 Squash `ActorRenderOrderRules.cs:59-66`=slot3。`src/Presentation/Actors/Actor.cs:264` 每个非 preview actor SyncVisualFrame 写 BattleZIndex，故是真实绘制顺序不是仅规则常量。 |
| 真窗实测 C（1-3, row2, 800×600 与 1280×720-Wide 同值） | `ProjectileLayerRow_2` 相对z-22/eff27、`Mower2` z22/eff27；Dancer/Backup body z24/eff29；ordinary Z01 body z21/eff26；`C3 FAIL` 29>27。三头普通致死：ordinary head z22/eff27、Dancer head z23/eff28、Backup head z25/eff30；`C7 FAIL` 28/30>27（弹丸/mower 源应盖头）。 |
| 真窗实测 E（真实 Squash 对 Dancer 同排） | 1-3 row2：P_18 x470 普通 `Bridge.Spawn`，Z_01 x450 为目标；自然 `rt.Step` guard127 到 `STATE_SQUASH_RISING`（timer50），sqNode z23/eff28 idx35。预先生成的 Dancer/Backup body eff29 idx32/33：**E2 FAIL** 本体29>squash28，Dancer/Backup 身体盖住跳起 Squash。再于 rising 中普通致死 Dancer/Backup：Dancer head `particles/ZombieDancerHead.png` z23/eff28 idx36，与 squash 同父 EntityLayer、同 z、**后 sibling** → **E3 FAIL**（源 head303007<307000，Squash 应在上）；Backup head z25/eff30 → **E4 FAIL** 严格盖 squash。 |
| 复现 | `work/r14mech/repo/src/Dev/R14MechanismAuditProbe.cs` C/E 段；`runs/r14mech_probe43a/run.log` 与 `runs/r14mech_probe169w/run.log` 的 `R14MECH C_Z/C3/C7/C_HEADS/E_RISING/E2/E3/E4` 行。 |
| 定级/修向 | 真实可达（Dancer 关卡等有射手弹丸、mower、Squash；Backup 在 1-3 也会被召唤）。属 G6 层/遮挡 + G2 视觉，另影响 mower 压扁时 Dancer 是否盖 mower。不能只将本体整体抬到 slot4；需要重新设计行带压缩/排序，使 offset8 高僵尸仍严格低于 305000/306000/307000，同时 Dancer head 高于普通头/植物而低于自己本体。 |

注：E 段 Dancer/Backup 是 `Bridge.Spawn` 预生成的直接 Z_09/Z_10（用于隔离 raising 几何）；即使不考虑 Backup 自然 SetRow，**Lead Dancer** 的 E2/E3 与普通 Dancer 对弹丸/mower 的 C3/C7 已足以独立成立 R14-M01。

### 3.2 R14-M02（新，中高）自然召唤 Backup Dancer 的 SetRow 复位被忽略

| 项 | 内容 |
| --- | --- |
| 源证据 | `[S] Zombie.cpp:2815-2833 SummonBackupDancer`：`AddZombie(ZOMBIE_BACKUP_DANCER)` 后 `aZombie->SetRow(theRow)`（:2826）；`SetRow :8183-8188` 重置 `mRenderOrder = MakeRenderOrder(ZOMBIE,mRow,4)` → 303004；`DropHead :3539` 默认 +1，仅 DANCER 改 -1（:3558-3561）→ 自然 Backup head=303005。Initialize 的 offset8（:669-671）只存在到 SetRow 前。Lead Dancer body303008/head303007 恒高于自然 Backup body303004/head303005。 |
| 端口根因 | `ActorRenderOrderRules.cs:50-51 IsHighOffsetZombie` 包含 `Definition.BackupDancer is not null`，Backup 每次绘制本体 slot4/头 slot5；`ActorSceneBridge.SpawnSummonedZombie:788-817` 调 `Actor.Spawn` 后只覆盖 X/Y，不重置 z/offset。`NightZombieComponents.cs:385-418 SummonBackups → context.Host.SpawnSummonedZombie(... "Z_10"...)` 是唯一自然召唤路径（wave 权重0）。 |
| 真窗实测 D（1-3 fresh，`FreezeWaves` 隔离波次） | `D_SUMMON guard=350 followers=62,63,64,65 states=4 nodes=4`：真实 Z_09 snap 结束召唤4个 Z_10；节点 `Z_10 row1 z14 eff19 idx33`、`row3 z34 eff39 idx34`、`row2 z24 eff29 idx35`、`row2 z24 eff29 idx36`（全 EntityLayer）。源码应为 row*10+1 = **11,31,21,21**。**D2 FAIL**。 |
| 后果实测 | Lead 普通致死：`D_LEAD_HEAD` leadHead `particles/ZombieDancerHead.png` z23/eff28 idx37，而 backup bodies z14/34/24/24 → **D3 FAIL** leadHead23 < backupBody24（同行）；源 leadHead303007 > backupBody303004。同行 Backup 普通致死：`D_BACKUP_HEAD` `particles/ZombieBackupDancerHead.png` z25/eff30 idx38 → **D5 FAIL**（源 head303005→压缩普通头槽 row*10+2=22）；**D4 FAIL** leadHead23 < backupHead25（源 303007>303005）。此外 Lead body idx32 与 Backup 同排 body idx35/36 不但同 z24，Backup 后 sibling 会盖 Lead body；源 Lead303008>Backup303004 相反。 |
| 复现 | `R14MechanismAuditProbe.cs` D 段（真实 Z_09 自然 snap，不是直接 Spawn Z_10）；`runs/r14mech_probe43a/run.log`、`runs/r14mech_probe169w/run.log` 的 `D_SUMMON/D_LEAD_HEAD/D_BACKUP_HEAD/D2..D5`。 |
| 定级/修向 | 自然 Dancer 对局中 backups 始终经 Summon 生成（Z_10 wave pickWeight=0，仅 summon）；所以这是主路径不是边角。Round28 之前的 slot1/2 对自然备份恰好正确；应只让 Lead Dancer 用 offset8，或让 `SpawnSummonedZombie` 记录 SetRow 后按 offset4 画 Backup；同时保留 R14-M01 的更高层约束。 |

### 3.3 R14-T1（测试期望问题，非产品 FAIL）IntoPool Core 夹具与原版 puff 行相反

- Round28 新测 `tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs:998-1033` 的 `R13_M01_SnorkelWalkingOrIntoPool_...` 在 `:1000` 循环 Walking 与 IntoPool，只设 `z.SnorkelPhase=IntoPool`（未设 `Phase=EnteringPool`、未设 InPool），直接 `ActorSimulation.ApplyDamage(z,1800,DamageKind.Mower)`，期望 51-tick squash。`[S] Zombie.cpp:8586-8617` 的 puff 表第8590行含 PHASE_SNORKEL_INTO_POOL，且 `mInPool` 8601；真正 INTO_POOL 被 mower 命中时应 puff+DropHead/Arm/Helm/Shield+DieWithLoot 立即移除，不是 51-tick。
- 端口真实状态：`SnorkelComponent.cs:181-196` 进入 IntoPool 时同时 `Phase=ActorPhase.EnteringPool`、`InPool=false`；mower loop `LevelRuntime.Mowers.cs:420-443` 先判 snapshot.IsMowDownPuff，B5/B6 已实测 IntoPool 与 WalkingInPool 的 `snapshot.IsMowDownPuff=True`，因此不会到达 `ApplyDamage`，真实产品行为仍按源 puff。即：该 Core 期望值不可达且语义错误；`R13_M01` 的真窗/产品 PASS 不依赖它。建议把 IntoPool 测试改为断言 snapshot puff（或 `Phase=EnteringPool` 下 mower dispatch 不调用 ApplyDamage），Walking 保留现有 51-tick。
- 这是一条 test-only 记账，不计入产品 FAIL；但它会误导以后维护者/门禁。

## 4. 旧残项 / 未复测（不能当 PASS）

- 未迁移 5-1..5-10；dataOnly Z_11/Z_22/Z_27..Z_32 的 mower T+51 完整 visual（无 DamageStates，已有 old-open）；Digger offset7 等其它高偏移压缩残项仍未处理；本轮只新增 R14-M01 的 offset8 槽回归，不声称这些旧项已关闭。
- R13-D01 修复只覆盖走 `WalkerComponent.StartWalkAnim` 的 null-walk 路径；`RollStopEatingForDeath`（`WalkerComponent.cs:681-692`）在 `walk is null` 时仍早退，若 Z22 在吃植物中被普通致死，源 `PlayDeathAnim 8957 StopEating → StartWalkAnim(20)` 仍会 PickRandomSpeed+Rand(2)。Z22 仍 dataOnly 且只在未路由 5-x，故是**潜伏未路由残留**，未计本轮新 FAIL；如后续实现 Z22 必须补齐该路径与 null-walk 的 OnSpawn/其它 StartWalkAnim 调用点审计。
- 本轮未重跑全部旧官方探针（R129/R131/R151/R159/R160 等）、未做全50关矩阵/自然20波E2E/Human-ear 音频波形；已 fresh 跑 R164×2、AudioRngR45、FoleyLiveProgressR50、Core/golden 全量，未把旧 PASS 当本轮覆盖。
- 本轮未测 zh/1920×1080/HD/全屏/高倍速；两窗检查 800×600 与 1280×720 visible1066×600 Wide 的 PASS/FAIL/detail 逐字一致（仅 META/SUMMARY wide 标志）。

## 5. 新方法 / 限制

1. 从 `git archive HEAD` 叠加到独立 work-only 副本（受审4文件哈希与主仓一致），写全新 `R14MechanismAuditProbe`（29 检查），不复用官方 R164 断言或作者 R13 探针（R13 副本仅作脚手架后覆盖并删除其 probe）。新增角度：把 Round28 z 修复放回源版完整渲染层序，逐对比较真实同排 projectile layer、mower、自然 RISING Squash 与 Dancer/Backup 本体/头，而不是只比“Dancer head 对普通僵尸/植物”。
2. 用真实 `rt.TryPlant` 后种 SUNFLOWER 验证 M02；用真实 `P_18` 自然台走到 `STATE_SQUASH_RISING`（guard127）验证 Squash 交互；用真实 `Z_09` AI snap350 tick 经 `BackupDancerComponent.SummonBackups` 召唤4个 Z_10 验证自然 SetRow 路径（不是直接 Spawn Backup 的假夹具）。
3. 用真实 3-3 水池 Snorkel 走到 IntoPool / WalkingInPool 读 `snapshot.IsMowDownPuff` 证明真实 mower 前置 puff，反向发现 Round28 Core IntoPool 夹具语义错。
4. D01 用独立克隆 RNG 手算回放 PickRandomSpeed+NextBelow(2) 两抽 oracle 与只一抽 oracle 两个对照，加 eating 0 draw、T+50/T+51 对照。
5. 全部新 tag、独立 APPDATA/LOCALAPPDATA/TEMP；双窗；runner `--mute`，音频只到 CueLog/节点状态层，不是人耳或波形。未运行 EN exe、未新反编译、`[S]` 仅 PvZ-Portable d8be0dc/GOTY 口径。

## 6. 判定

**整体 FAIL（2 个新的真实产品 FAIL：R14-M01、R14-M02；1 个 test-only 期望问题 R14-T1）。** Round28 指定 D01 PASS、M01 Walking PASS（真实 IntoPool/WalkingInPool puff 也在产品路径正确）、V01/M02 原症状 PASS；但 z 修复整体仍把 Dancer/Backup 推到源版弹丸/mower/Squash/粒子层之上，并把自然召唤 Backup 的 SetRow offset4 错当 offset8。**Round28 未关闭 R13-V01 的修法安全性，不能发布 PASS。**

## 7. 证据索引（相对 `D:/all/项目/DSH工作区`）

- 基线/主仓：`work/r14mech/build-main.log`、`core-main.log`、`validate-data.log`、`coordinate-gate.log`、`levelid-gate.log`、`selftest.log`、`capability.log`、`save-golden.log`；`work/r14mech/head.zip` 已删除；work 副本 `work/r14mech/repo`（含 `.godot`/`assets_local`）。
- 独立探针：`work/r14mech/repo/src/Dev/R14MechanismAuditProbe.cs/.tscn`；runner `work/r14mech/r14probe-rerun.ps1`；日志 `runs/r14mech_probe43a/run.log`（20/9）、`runs/r14mech_probe169w/run.log`（20/9）。
- 官方：`runs/r14mech_burn43/run.log`、`runs/r14mech_burn169w/run.log`（各79/0）；`runs/r14mech_audio/run.log`（33/0）；`runs/r14mech_foley/run.log`（20/0）。
- 主仓源码锚点：`src/Actors/ActorRenderOrderRules.cs:46,50-51,56,59-69`；`src/Presentation/Actors/Actor.cs:258-265`；`src/Presentation/Actors/PlantZombieActors.cs:2946,3115`；`src/Core/ProjectileRowLayerRules.cs:61,71`；`src/Level/LevelScene.cs:738-751,1382`；`src/Actors/WalkerComponent.cs:681-692,777-799,845-861`；`src/Actors/ActorInstance.cs:968,1071-1088,1236-1300`；`src/Level/LevelRuntime.Mowers.cs:420-444`；`src/Level/ActorSceneBridge.cs:788-817`；`src/Actors/NightZombieComponents.cs:385-418`；`tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs:959-1033`。
- [S] 锚点：`Lawn/Zombie.cpp:244-245,651-671,898,2815-2833,3539,3558-3561,6754-6798,8183-8188,8565-8651,8859-8877,8907-8927,9293-9301`；`Lawn/Projectile.cpp:964`；`Lawn/LawnMower.cpp:38`；`Lawn/Plant.cpp:1521-1523`；`Lawn/Board.cpp:477-483`；`src/ConstEnums.h:976-989`。
- 已读：`docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` §0/§1/§6 V0–V9；`docs/W4_REVIEW13_RNG_SNORKEL_DANCERZ_R174.md`、`docs/W4_REVIEW12_MOWER_CUE_ZORDER_R173.md`、`docs/W4_GOLDEN_RECORD_R141.md`、`docs/W4_LEVEL410_R141.md`（§0–§5）；前13轮机制报告 §0 结论抽取（RL13 全文），RL13 VISUAL/data 相关段；本轮 `git show 0b0d1f4` production/probe/test diff。
