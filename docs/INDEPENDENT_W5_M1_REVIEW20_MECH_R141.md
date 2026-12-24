# W5 M1 第二十轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review20`。项目 `D:\all\项目\PVZGodotZP`，HEAD=`10a290f9ac41c3cdec08398ad40163c83be90c8a`（10a290f，R83 修复后）。本席为 fresh 只读独立验证，未改 production/test、未 commit；开工时 `git status --short` 为空，写入本报告后仓库内仅新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本轮读了 FIDELITY_GATES 全文、USER_BUG_LEDGER §6 V0–V9 检查清单、WORLD5_SCOPE §0–§2 相关章节、W5_M1_R49..R83 各轮结论/FAIL 标题（R83 全文）、前 19 轮三审 MECH 卷结论/候选（REVIEW19-MECH 全文：F1/F1b/F2）。

## 0. 结论（先给 lead）

**FAIL（第二十轮机制 / 音频席）— 1 个新 FAIL：REVIEW20-MECH-01。**

- 第 19 轮两条 FAIL 的 R83 修复**本轮复验通过**：FlowerPot 揭除重掷已在 `Plant::Die` 当点同步（共享 RNG 位置/无下一 tick 延迟抽），Lobbed 门控/落地已改用 pre-slope Z（age116 挡住、age117 命中）。官方 R49 双窗各 **120 pass / 0 fail**，digest 与第 19 轮同为 `9C054AD5209480E2`。
- 但 R83 新 helper `FlowerPotComponent.RerollForUncoveredPotAfterPlantDeath` 用 **`CellColumn(dying.X)`** 取格列（`src\Actors\FlowerPotComponent.cs:73`）。原版 `Plant::Die` 用**不变量 `mPlantCol`**（`PvZ\Lawn\Plant.cpp:4957`），而 Squash 跳列只改 `mX`、不改 `mPlantCol`（`Plant.cpp:1533`；全 Plant.cpp 仅 `:111` 一处赋值）。
- 真窗实测（real 5-1 Battle，真选卡 SQUASH，真 `TryPlant` 种在预置 pot(4,2)，真 Z_01@x440,row2 触发跳列）：Squash 落在 col5（x=449）后 DONE_FALLING 死亡，**项目查的是 col5（无盆）→ helper 返回 false → pot(4,2) 的 `BodyAnimationRateFps` 仍是 0，死亡 tick 的 RNG hash 不变**；原版此时 `GetTopPlantAt(mPlantCol=4)` 仍是那只活盆 → 应 `RandRangeFloat(10,15)` 并消耗 1 抽（若按项目同一状态 clone 的下一个 `NextFloatRange(5)` 得 `10+4.2059107=14.2059107`）。800×600 与 1280×720 两窗数值逐项相同。
- 这是 R83 修复未覆盖的**新的 / 仍可复现的机制差**：原格花盆动画冻结（rate 仍 0）且共享板 RNG 流少一抽；若落点列也有盆，则会错抽**落点列的盆**而原格仍为 0。5-1 的 33 张池含 SQUASH（seed #17），真实可种（需盆，屋顶正好有预置盆）。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 error | `work\w5-review20-mech-r141\build-sln.log` |
| Core tests（--no-build） | **1937 passed / 0 failed / 0 skipped** | `work\w5-review20-mech-r141\core-test.log` |
| CoordinateGate | **PASS 202 files** | `work\w5-review20-mech-r141\coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `work\w5-review20-mech-r141\levelid-gate.log` |
| capability `--check` | current | `work\w5-review20-mech-r141\capability-check.log` |
| 官方 `R49W5M1Probe` 800×600（`work\r142-chooser-rerun.ps1`，含 build） | exit0；**120 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev20mech_r49_800\run.log:535,1546,1553,1567` |
| 官方 `R49W5M1Probe` 1280×720（`-Wide -NoBuild`） | exit0；**120 pass / 0 fail**；同 digest | `runs\w5rev20mech_r49_1280\run.log:535,1546,1553,1567` |
| 独立 scratch 真窗探针 S1（800×600 / 1280×720） | exit0；5 pass / 0 fail；**defects=1（S3 断言 = 缺陷已复现）**；两窗逐值相同 | `work\w5-review20-mech-r141\runs\w5rev20mech_s1_{800,1280}\run.log:186-195` |

未本轮独立重跑：validate-data、1-1 selftest、save golden、R105/R74/R80 等旧 probe。R83 报告称其全绿；本轮 production/test 只在 R83 的 7 个文件内改动（见 `git show --stat HEAD`），本席的下述结论只依赖本轮自己跑出的 build/Core/gates/R49/scratch-probe。

## 2. R83 两条修复的本轮复验（均 PASS）

### 2.1 REVIEW19-MECH-01 — FlowerPot 同步重掷 RNG：通过（但见 §3 的移动植物新 FAIL）

- 代码：`src\Actors\ActorInstance.cs:1663-1674` `RequestRemove()` 在 `firstRemoval` 时调 `FlowerPotComponent.RerollForUncoveredPotAfterPlantDeath(this, host)`；`ActorSimulation.cs:50` 在 Spawn 后设 `actor.SimulationHost = host`；`FlowerPotComponent.Tick` 的 `_covered true→false` 分支已不抽 RNG（`FlowerPotComponent.cs:54-61`）。`RemoveRequested` 先置 true，`GetTopPlantAt` 的 `IsAlive` 过滤排除 dying 自身。
- 官方 R49 双窗 R83 POT 值（`:1546`）：`planted=True shovelOk=True coveredRate=0.0000 priorConsumer=5.6878443 expectedRate=14.530796 deathRate=14.530796 preHash=F534C7D0556E9548 deathHash=F534CED0556EA12D expectedHash=F534CED0556EA12D delayedHash=F534CED0556EA12D delayedRate=14.530796`。即：前置共享 RNG 消费者之后，死亡当点取到下一 token；`deathHash==expectedHash`（恰好一抽）；随后 `FlowerPotComponent.Tick` 不再抽且 rate 不变。
- Core 新增 `R83_FlowerPotUncoveredReroll_IsSynchronousAtPlantDeath_WithSharedRngOrderAndNoDelayedTickDraw` 亦通过（1937/0 含此条）。

### 2.2 REVIEW19-MECH-02 — Lobbed pre-slope 门控：通过

- 代码：`src\Actors\BattleProjectiles.cs:698-718` 速度/位置更新后、slope hand-off 前 `PreSlopeZ = Z`；`CollisionAllowedThisTick` 与 `HitGround` 改读 `PreSlopeZ`，`Z` 仍是 post-slope 的渲染/飞行高度。`LevelRuntime.Update.cs:478-514` 仍先 `AdvanceLobMotion()` 再判 `CollisionAllowedThisTick`（其中嵌套 `HitGround`）。
- 官方 R49 双窗 R83 LOB 值（`:1553`）：`age115pre=-37.046528 allow115=False age116pre=-30.691952 age116post=-29.919033 allow116=False hp0=450 hpAt116=450 hitAge=117 hpAfter=410 lastLiveAge=116`。与 REVIEW19 的独立 float32 oracle 一致：age116 pre-slope `<= -30` 被挡，age117 才命中（−40）。
- 本轮官方 R49 digest `9C054AD5209480E2` 与第 19 轮同（len1068），R49 全链（chooser→battle→picker→waves→sun/coin→R83）未回归。

### 2.3 全链复核

- R49 的 120 条（VALUES 91 条 + 其他）双窗全绿；R83 新增两条包含在 120 内。未发现 R83 改动引入的音频 cue/名字/顺序变化（只改了 RequestRemove 的 RNG 调用与 lob 的两个属性读取）。
- 唯一新发现见下 §3。R83 报告称“所有植物死亡/移除路径（16处）都汇入 RequestRemove”在**调用点**层面成立，但 helper 的**列来源**在 Squash 上错。

## 3. REVIEW20-MECH-01 — Squash 跳列后 `Plant::Die` 的 FlowerPot 重掷查错列（新 FAIL）

### 3.1 原版证据（不可变的 mPlantCol）

- `PvZ\Lawn\Plant.cpp:111` `mPlantCol = theGridX;`（PlantInitialize）。全 Plant.cpp 中 `mPlantCol =` 仅此一处；Challenge.cpp/ ZenGarden 的赋值不在 W5-M1 路径。
- `PvZ\Lawn\Plant.cpp:1533` UpdateSquash RISING 只写 `mX = PvzpAnimateCurve(..., mTargetX, ...)`；`mPlantCol` 不变。`Plant.cpp:1574-1579` STATE_SQUASH_DONE_FALLING 倒计时 0 → `Die()`。
- `PvZ\Lawn\Plant.cpp:4955-4963` `Plant::Die()`：置 `mDead=true` 后 `aTopPlant = GetTopPlantAt(mPlantCol, mRow, TOPPLANT_BUNGEE_ORDER)`、`aFlowerPot = GetFlowerPotAt(mPlantCol, mRow)`；`if (aFlowerPot && aTopPlant == aFlowerPot) aPotReanim->mAnimRate = RandRangeFloat(10.0f, 15.0f);`。
- `PvZ\Lawn\Board.cpp:2153-2164` GetFlowerPotAt 跳过 mDead / NotOnGround；`Board.cpp:2236-2275` GetTopPlantAt→GetPlantsOnLawn 按 (mPlantCol,mRow) 分类，BungeeOrder = flying ?? normal ?? pumpkin ?? under。
- 因此：Squash 在 pot(4,2) 上→跳到 col5 后死亡：`mDead=true` 后原格剩下**活 FlowerPot** → `aTopPlant==aFlowerPot` → 当点 `RandRangeFloat(10,15)`（一抽）。

### 3.2 项目实现（列从已移动的 X 派生）

- `src\Actors\FlowerPotComponent.cs:69-85` 新 helper；`:73` `var column = PlantStackRules.CellColumn(dying.X);` → `:74` `GetTopPlantAt(host.PlantInstances, column, dying.Row, BungeeOrder)`。
- `src\Actors\PlantStackRules.cs:206-207` `CellColumn(float x) => PixelToGridXKeepOnBoard((int)MathF.Floor(x))`。
- `src\Actors\SquashComponent.cs:233` RISING 每 tick `actor.X = AnimateCurveInt(...)` 到 `SquashTargetX`；`:253-255` DONE_FALLING `StateTimer<=0 → actor.RequestRemove()`；`:299` 进入 DONE_FALLING 时 X 不再改。`RequestRemove` → `ActorInstance.cs:1672-1673` helper → column=目标列，不是种植列。
- 影响：Squash 死亡时 `CellColumn(dying.X)`=落点列（此处 5）→ 该格无 pot → `top is null` → `return false` → **原格 pot(4,2) 不重掷、不抽 RNG**。若落点列恰有盆，则 `top` 是该盆 → **错抽落点盆**，原格 pot 仍 0。

### 3.3 真实窗口实测（fresh 5-1 Battle；非纯单测）

- 场景：`LevelScene` 5-1（seed 20261213），真实 chooser 选 `[SQUASH, CABBAGE_PULT, SUNFLOWER, CHOMPER, POTATO_MINE, BLOVER]`（`ConfirmChooser`）→ Battle；`_battleSun=2000`、卡冷却清零（与 R49 相同 probe 手法）；`Bridge.Spawn` Z_01（x=440，row2，y=GetZombiePosYBasedOnRow(440,2,Roof)，AiEnabled=false 仅保持静止）→ 真卡 `TryPlant(slot=0,4,2)`（落预置 P_34 pot，x360,row2）。
- 时序（两窗相同）：step80 state1→2；step125 2→3；step175 3→4 x=449（col5）；step185 4→5；**step285 state5 timer0 → RequestRemove**，deathX=449、startX=360、origCol=4、deathCell=5。
- 死亡读出（`run.log:186`）：`potRateAfterDeath=0 potRateCovered=0 preTickHash=F534DDD0556EBAAA postTickHash=F534DDD0556EBAAA rngChangedInDeathTick=False topAtOrig=P_34#32 topAtLanding=<null> helperReturns=False squashRemoved=True potAlive=True`。
- 对照（`run.log:186`）：死亡**后** `PlantStackRules.GetTopPlantAt(bridge.PlantInstances,4,2,BungeeOrder)` 仍是 `P_34#32`（= 原 pot，仍 IsAlive）→ 原版条件满足。死亡 tick 的 RNG hash 没变 → 该 tick 项目没有任何 RNG 消费；`rt.Rng.Clone().NextFloatRange(5)` 得 4.2059107，原版当点应得 **14.2059107** 写入 pot 的 `BodyAnimationRateFps`（10..15），项目是 **0**。
- 判定断言（`run.log:189`，S3）PASS：`died && deathCell==5 && potRateAfterDeath==0 && topOrig==P_34 && helperReturns==false`。本 probe 的 SUMMARY `pass=5 fail=0 defects=1`（S3 是“缺陷复现”断言，通过代表缺陷成立）。
- 两窗：`w5rev20mech_s1_800` 与 `w5rev20mech_s1_1280`（1280×720，visible 1066×600）逐值完全同（RNG hash 也同）。

### 3.4 影响 / 修复方向（只读，不实现）

- 动画：被 Squash 压过的原格 FlowerPot 的 `BodyAnimationRateFps` 永远停在 0（covered 被覆盖时置 0，死亡后 helper 未取回）→ 花盆动画冻结；原版此时恢复 10..15fps。
- RNG：原版在此死亡点取 1 个共享板 RNG token；项目少一抽，此后所有共享 RNG 消费者整体错位（与 REVIEW19-MECH-01 同类，但发生在 Squash 这一具体可达路径）。
- 建议：在 actor 上保留源 `mPlantCol` 语义（种植时的不变列）。可给 ActorInstance 加 `PlantCellColumn`（在 Spawn/Initialize 时按 `theGridX`/初始 X 记下，不随 Squash 移动改），或至少在 helper 对 Squash 用 `SquashStartX` 派生列；**不要从移动后的 dying.X 重算 mPlantCol**。修后应补：真实 5-1 Squash on pot(4,2)→Z_01@x440 的 oracle（原格 pot rate==10+nextFloat(5)、RNG==刚好一抽、落点列无 pot 不被误抽），并保留 R49 的 shovel/pot 两条。
- 范围：只影响“Squash 跳离种植列后死亡”这一类；Cabbage/Shovel/Chomper等不动植物走的原列= X 列不受影响。5-1 真实可达（SQUASH 在 33 张池，5-1 有预置 pot 列 0..4）。

## 4. 其它观察（不计本轮新 FAIL）

- **TangleKelp 自然到点的 Die 顺序（潜在）**：`src\Actors\TangleKelpComponent.cs:261-271` `DieAndKillTarget`: `actor.RequestRemove()`（现在会当点做 pot 重掷）**之后**才 `DieWithLoot(target)`。原版 `UpdateTanglekelp` countdown==0 调 `Die()`，`Plant::Die` 先 `TangleKelp` 分支 `aZombie->DieWithLoot()`，再 `mDead=true`→pot 重掷（`Plant.cpp:4934-4941,4955-4963`）。若 TangleKelp 能站在 pot 上会换序；但原版 `Board.cpp:2801-2808` 规定 TANGLEKELP 只能种 pool，roof 无 pool，W5-M1 不可达。留作未来池关/盆栽混植时的隐患记录。
- 本轮未对 `Squash` 以外的移动植物（bowling 等挑战）作要求；`Plant.cpp` 仅 1533 的 Squash 移动属 W5-M1。
- 未发现 R83 引入的音频 cue 名/顺序变化；R49 120 条仍全绿。未复审 R83 报告里未独立重跑的旧 probe（见 §1）。

## 5. 复现 / 证据索引

- 独立 scratch 工程：`D:\all\项目\DSH工作区\work\w5-review20-mech-r141\scratchproj`（从 HEAD 10a290f 的 `src`/`.godot`/`assets_local` 与项目文件复制；新增探针 `src\Dev\W5Review20MechProbe.cs/.tscn`，未动仓库）。
- runner：`D:\all\项目\DSH工作区\work\r142-review20-mech-scratch.ps1`（由 review19 同型脚本改 root/scene）。
- 命令：`pwsh -NoProfile -File work\r142-review20-mech-scratch.ps1 -Tag w5rev20mech_s1_800 -Resolution 800x600 -Locale en -NoBuild -TimeoutSec 600`；1280 加 `-Wide -Resolution 1280x720`（同 `-NoBuild`）。
- 最终有效日志：`D:\all\项目\DSH工作区\work\w5-review20-mech-r141\runs\w5rev20mech_s1_800\run.log:186-195`（DEATH `:186`、S2 `:188`、S3 `:189`、DEFECT detail `:190`、SUMMARY `:195`）；1280 同名同号。
- 官方 R49：`D:\all\项目\DSH工作区\runs\w5rev20mech_r49_800\run.log`（VALUES `:535`、R83 POT `:1546`、LOB `:1553`、SUMMARY `:1567`），`...\w5rev20mech_r49_1280\run.log` 同；digest `9C054AD5209480E2` len1068。
- 基线日志：`work\w5-review20-mech-r141\{build-sln,core-test,coordinate-gate,levelid-gate,capability-check}.log`；scratch build `work\w5-review20-mech-r141\scratch-build.log`（exit0；147 warnings / 0 error）。
- 原版行：`PvZ\Lawn\Plant.cpp:111,1533,1574-1579,2880-2889,4955-4963`；`PvZ\Lawn\Board.cpp:2153-2164,2236-2275,2801-2808`；`PvZ\Lawn\Zombie.cpp:4830-4844`（hypno 次序佐证）。
- 项目行（HEAD 10a290f）：`src\Actors\FlowerPotComponent.cs:69-85`（`:73`），`src\Actors\ActorInstance.cs:157,1663-1674`，`src\Actors\ActorSimulation.cs:50`，`src\Actors\PlantStackRules.cs:201-207`，`src\Actors\SquashComponent.cs:233,253-255,299`。

## 6. 最终判定

**第二十轮机制 / 音频席：FAIL（1 个新 FAIL：REVIEW20-MECH-01 — Squash 跳列后 `Plant::Die` 的 FlowerPot 重掷用了移动后的 X 派生列 `CellColumn(dying.X)`，原版用固定 `mPlantCol`；实测原格花盆 rate 仍 0、死亡 tick 无 RNG 抽，应为 10..15 并抽 1 次）。** R83 两条原修复本身本轮复验通过，基线门禁与官方 R49 双窗全绿；未改 production/test，仅新增本报告。