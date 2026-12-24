# W5 M1 第二十一轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review21`。项目 `D:\all\项目\PVZGodotZP`，HEAD=`c6c219ea70fe4c6a31551059e23501bca0ab20ee`（c6c219e，R84 修复后；`git status --short` 开工为空）。本席 fresh 只读独立验证，未改 production/test、未 commit；仅新增本报告。原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。本轮读了 FIDELITY_GATES 全文、USER_BUG_LEDGER §6 V0–V9、WORLD5_SCOPE §0–§3 相关章节、W5_M1_R83/R84（及 R49 结论）、前 20 轮三审 MECH 卷结论（REVIEW20-MECH 全文）。

## 0. 结论（先给 lead）

**FAIL（第二十一轮机制 / 音频席）— 1 个新 FAIL：REVIEW21-MECH-01。**

- **R84 两条修复本轮复验通过**：固定 `PlantCellColumn` 的 FlowerPot 重掷（官方 R49 双窗 + 本轮独立真窗 S1：原格 pot(4,2) 死亡当点 0→**14.2059107**、`PlantCellColumn==4` 而死亡 X 列=5、landing 列不误抽）；covered FlowerPot 呈现冻结（官方 R49 真窗：`potSpeed=0.000000`、`cursor 0.522614→0.522614`、`delta=0.000000`，其它植物 rate0 仍 `Speed=1`）。官方 R49W5M1Probe 双窗各 **124 pass / 0 fail**，digest 同 `9C054AD5209480E2` len1068。
- **但 R84 只把模拟侧的 `CellColumn(ActorInstance)` 改成固定 `PlantCellColumn`；呈现侧 `PlantDrawHeightOffsetFor` 仍用移动后的 `state.X` 取列**（`src\Presentation\Actors\Actor.cs:454-462`）。原版 `Plant::Draw` 用的是不变 `mPlantCol`（`PvZ\Lawn\Plant.cpp:3941`）。真窗 5-1 实测：真 SQUASH 真卡种在预置 pot(4,2)，自然跳向 col5；**step147 RISING X=442 时 `_drawHeightOffsetY` 从 -5 变 0**（因为按 X 得 col5 无盆 → 丢掉 `FlowerPotHeightOffsetY=-5`），此后 step175/185/死亡 step285 一直为 0。原版 mPlantCol=4 原格 pot 仍活，`PlantDrawHeightOffset(SQUASH,4,2)` 全程=-5。800×600 与 1280×720 逐值相同。
- 影响：Squash 跳起的后半段（step147 起至落地/死亡，约 138 tick）身体与影子的动态高度偏移比原版低 5px（原本该保持 -5 的盆偏移被丢掉）。5-1 真实可达（SQUASH 在 33 张池、5-1 预置 5 列盆，col5 自然无盆）；无需任何人为 decoy。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 证据 |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 error | `work\w5-review21-mech-r141\build-sln.log` |
| Core tests（--no-build） | **1939 passed / 0 failed / 0 skipped** | `work\w5-review21-mech-r141\core-test.log` |
| CoordinateGate | **PASS 202 files** | `work\w5-review21-mech-r141\coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `work\w5-review21-mech-r141\levelid-gate.log` |
| capability `--check` | current | `work\w5-review21-mech-r141\capability-check.log` |
| 官方 `R49W5M1Probe` 800×600（`work\r142-chooser-rerun.ps1`，含 build） | exit0；**124 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev21mech_r49_800\run.log:256,534,1712,1877,1893` |
| 官方 `R49W5M1Probe` 1280×720（`-Wide -NoBuild`） | exit0；**124 pass / 0 fail**；同 digest / 同 R84 值 | `runs\w5rev21mech_r49_1280\run.log:256,534,1712,1877,1893` |
| 独立 scratch 真窗探针 S1（800×600） | exit0；6 pass / 0 fail；**S3=缺陷复现断言 PASS**；`drawHeightOffset -5→0` @step147 | `work\w5-review21-mech-r141\runs\w5rev21mech_s1_800\run.log` |
| 独立 scratch 真窗探针 S1（1280×720） | exit0；同值（含同一 step147、X442、potRate14.2059107） | `work\w5-review21-mech-r141\runs\w5rev21mech_s1_1280\run.log` |

未本轮独立重跑：validate-data、1-1 selftest、save golden、旧 R105/R74/R80/R60 等 probe；R84 报告称全绿。本席结论只依赖本轮自己跑出的 build/Core/gates/R49/scratch 探针。

## 2. R84 两条修复的本轮复验（均 PASS）

### 2.1 REVIEW20-MECH-01 — 固定种植列 PlantCellColumn 重掷：通过

- 代码：`src\Actors\ActorInstance.cs:27,590-591` 新增 `PlantCellColumn`（Initialize 时按初始 x 用 `CellColumn(x)` 推导，非 preview/plant 为 -1）；`src\Actors\PlantStackRules.cs:205-206` `CellColumn(ActorInstance)` 优先读它；`src\Actors\FlowerPotComponent.cs:76` 重掷改 `CellColumn(dying)`。Initialize 在 `ActorSimulation.Spawn`（:48-50）中调用一次，Squash 后续只改 `X`（`SquashComponent` RISING 动画曲线），`PlantCellColumn` 不再变。
- 官方 R49 双窗 R84 MECH（`:1877`）：`planted=True rateBefore=0 deathStep=285 deathX=447 deathCol=5 plantCol=4 rateDeath=13.778021 decoy=1.2345 hashBefore=F534DAD0556EB591 hashDeath=F534D9D0556EB3DE`。即：真实 SQUASH 落 col5 死亡、原 col4 pot rate 0→10..15、落点 decoy pot 保持哨兵、死亡 tick RNG 恰一抽且等于 oracle。
- 独立 S1（800/1280 同值；`w5rev21mech_s1_*/run.log`）：真 5-1 真 SQUASH 卡种在 (4,2) → 自然 Z_01@x440,row2 → `died=True steps=285 deathX=449 deathState=5 PlantCellColumn=4 colOfDeathX=5 potRateAfterDeath=14.2059107`；同一 run 的 S4 PASS。即 R84 的核心修复在 R49 之外的第二个独立探针里也成立。
- R84 全局把 `CellColumn(ActorInstance)` 改为固定列后，非 DEV 调用点只有 `PlantStackRules` 内部（GetPlantsOnLawn/GetTopPlantAt/CanTargetPlant/HasFlowerPotInCell）、`FlowerPotComponent`、`ActorSceneBridge.HasPlantAbovePotAt/HasFlowerPotAt`、`World4Pogo`（bungee 目标列）、`PlantZombieActors.PumpkinR153`（呈现）；这些在原版对应 `mPlantCol` 语义，未发现新回归。

### 2.2 REVIEW20-VIS-01 — covered FlowerPot rate0 呈现冻结：通过

- 代码：`src\Actors\PlantAnimationRates.cs:29-39` `PresentationIdleFps`（非 preview 且 `definition.HasComponent("flowerpot")` 且 rate<=0 → 0f；否则 rate>0?rate:baseFps）；`src\Presentation\Actors\PlantZombieActors.cs:903,915-916` `PlayPlantIdle` 使用它并 `Sprite.PlayIdle(_idleSpeed)`。`ActorSprite.PlayIdle`（`ActorSprite.cs:792-806`）→ `PlayBody`（:748-768）对同动画只把 `Body.Speed` 设为 0，不 TryPlay/不重置 cursor。
- 官方 R49 双窗（`:1712`）：`planted=True simRate=0.0000 potSpeed=0.000000 cursor0=0.522614 cursor1=0.522614 cursorDelta=0.000000 cabOriginalRate=12.5778 cabRate0Speed=1.000000`。即真实 Sprite.Body：覆盖后 Speed=0、Advance(0.01)x3 后 cursor 不动（用非零 mid-cycle cursor 播种）；Cabbage rate0 仍回退 Speed=1，未误冻；preview pot 仍 base（Core `R84_CoveredPotZeroIdleRateIsPresentationFreeze_OtherPlantsZeroStillFallback` 在 1939 中通过）。
- 解除覆盖后：R84 重掷把 rate 设为 10..15（见 §2.1 S1：14.2059107）；同一 `PlayPlantIdle` 下一次 Sync 走 `fps>0` 分支，速度恢复 rate/base，cursor 从冻结位置继续（本轮未另做解除后逐帧 cursor 采样，只按代码路径+S1 rate 复核）。

### 2.3 全链复核

- R49 的 124 条（VALUES 91 条 + 其余）双窗全绿；R84 新增两条在 124 内；digest 与前轮同为 `9C054AD5209480E2` len1068，未见 R84 引入的音频 cue/名字/顺序变化（R84 只改 runtime 列语义与植物 idle fps 计算，无新增 PlayCue）。R49 失败数 0；Core 1939（含 R83/R84 新测试）全过。
- 唯一新发现见 §3；不是 R83/R84 引入的新代码路径，而是 R84 固定 mPlantCol 语义后**呈现侧仍留有的动态 X 列口径**（R84 前也存在，但本轮首次以真窗逐 tick 证据定位）。

## 3. REVIEW21-MECH-01 — Squash 跳列时 `PlantDrawHeightOffsetFor` 用移动 X 取列，飞行中丢掉原格 FlowerPot 的 -5px 高度偏移（新 FAIL）

### 3.1 原版证据（mPlantCol + 盆偏移）

- `PvZ\Lawn\Plant.cpp:111` `mPlantCol = theGridX`（PlantInitialize 唯一赋值）；`:1533` UpdateSquash RISING 只写 `mX`，mPlantCol 不变。
- `PvZ\Lawn\Plant.cpp:3938-3945` `Plant::Draw`：`float aOffsetY = PlantDrawHeightOffset(mBoard, this, mSeedType, mPlantCol, mRow);`（之后 `DrawShadow(g, aOffsetX, aOffsetY)` :4005，身体也用它）；`:3538-3581` 内 `Plant* aFlowerPot = theBoard ? theBoard->GetFlowerPotAt(theCol, theRow) : nullptr;` 且 `if (aPot && !aPot->mSquished && theSeedType != SEED_FLOWERPOT) aHeightOffset += PlantFlowerPotHeightOffset(theSeedType, 1.0f);`。
- `PvZ\Lawn\Plant.cpp:3486-3536` table：SQUASH 不在特殊分支 → 默认 **-5**（scale=1 时 aScaleOffsetFix 项消掉）。`GetFlowerPotAt(theCol=4,row=2)` 仍是活的未压扁 FlowerPot（Squash 在别列，原盆还在；死亡当点才重掷 rate，见 R84）。
- 所以原版 Squash 从 pot(4,2) 跳向 col5 的**全程**（含 X 越过 440、进入 col5 之后）aOffsetY 都含 -5。

### 3.2 项目实现（呈现仍按 state.X 取列）

- `src\Presentation\Actors\Actor.cs:454-462` `PlantDrawHeightOffsetFor(ActorInstance state, IActorHost host)`：`var column = BoardGeometry.PixelToGridX((int)MathF.Floor(state.X));` → `state.Definition.PlantDrawHeightOffsetAt(state.Row, column)` → `if (host.HasFlowerPotAt(column, state.Row)) height += state.Definition.FlowerPotHeightOffsetY;`。
- `src\Presentation\Actors\PlantZombieActors.cs:535-543` `ApplyPlantBodyOffset` 每帧调用它 → `Sprite.SetDynamicDrawHeightOffsetY(...)`；`src\Presentation\Actors\ActorSprite.cs:1296-1309` 把差值加到 `_dynamicDrawHeightOffsetY`/`_basePosition.Y` 并同时 `UpdateShadowTransform`。即 body 与 shadow 的绘制偏移都随移动 X 的列来回跳。
- `src\Level\ActorSceneBridge.cs:1557-1571` 本轮已被 R84 改成用 `CellColumn(state)`（即盆自己的固定列）匹配 column；但调用方传进来的 `column` 是**Squash 的移动 X** → 当 X≥440 时 `column=5`，`HasFlowerPotAt(5,2)` 找不到任何盆（5-1 预置盆只在 col0..4；本轮自然场景无 col5 盆）→ 丢失 -5。`state.Definition.PlantDrawHeightOffsetAt` 对 SQUASH 是静态 0（`actors.json` P_18: plantDrawHeightOffsetY=0, plantRowDrawOffsets=null；FlowerPotHeightOffsetY 默认 -5）。
- 即：R84 的 `PlantCellColumn=4` 没有进入 `PlantDrawHeightOffsetFor` 的列选择；本函数仍 `CellColumn(float X)` 几何口径。

### 3.3 真实窗口实测（fresh 5-1 Battle；非单测）

- 场景：LevelScene 5-1（seed 20261213），真实 chooser 选 `[SQUASH, CABBAGE_PULT, SUNFLOWER, CHOMPER, POTATO_MINE, BLOVER]`（ConfirmChooser）→ Battle；`_battleSun=2000`、卡冷却清零；`Bridge.Spawn` Z_01@x440,row2（real zombie，AiEnabled=false 的默认静止？与 R84 probe 相同）；真卡 `TryPlant(slot=0,4,2)`。
- 时序（800×600 与 1280×720 逐值完全相同）：`step80 1→2`、`step125 2→3`、**`step147 state=3(RISING) x=442 drawHeightOffset -5→0 colOfX=5 hasPot4=True hasPot5=False`**、`step175 3→4 x=449 off=0`、`step185 4→5 x=449 off=0`、`step285 DONE_FALLING→RequestRemove deathX=449 off=0`、`potRateAfterDeath=14.2059107 inRange=True`。
- S1 initial：`startX=360 state=1 PlantCellColumn=4 colOfX=4 drawHeightOffset=-5 potRate=0 hasPot(4)=True hasPot(5)=False`。来源期望 `-5` 全程；实际 step147 前 -5、之后 0（minOffset=-5，maxOffset=0）。
- S3 断言（缺陷复现断言，PASS 表示缺陷成立）：`died && off0<-4.9 && firstNonMinus5Step>0 && firstNonMinus5X>=440 && |offAtDeath|<0.001 && potAlive`。`w5rev21mech_s1_800` 与 `_1280` 的 SUMMARY 均 `pass=6 fail=0`（S3 是 DEFECT 断言），两窗数值逐项相同。
- 该 5-1 自然场景未添加任何 decoy（`col5pot=0`）；`HasFlowerPotAt(4,2)=True`、`HasFlowerPotAt(5,2)=False` 均由真实 Bridge 查询返回。

### 3.4 影响 / 修复方向（只读，不实现）

- 影响：5-1 正常玩法（SQUASH 在 33 张池，预置盆 col0..4）里，Squash 从盆上跳过列右侧时，后半段（本轮实测 step147 起至死亡 step285；约 138 tick）**身体 + 影子绘制偏移少 -5px**（相对原版偏低 5px），且跨越列边界的瞬间有一次 5px 的突跳；原版 `mPlantCol=4` 的 aOffsetY 全程含 -5。G2/G6 类视觉/动画偏移差（机制根源是 mPlantCol 口径）。
- 修复方向（仅描述）：`PlantDrawHeightOffsetFor` 不要从 `state.X` 重算列；用 `PlantStackRules.CellColumn(state)`（固定 `PlantCellColumn`，含 ad-hoc 回退）作为 `PlantDrawHeightOffsetAt` 与 `host.HasFlowerPotAt` 的列参数（源 `Plant::Draw` 传 mPlantCol）。该函数只对 plants 调用；preview 可继续用几何/静态（preview 的 mPlantCol 语义另论，但 preview 不走 State.PlantCellColumn）。修后建议补：真 5-1 SQUASH on pot(4,2) 跳到 col5，逐 tick 断言 `drawHeightOffset == -5` 在 X<440 与 X>=440 全程不变（且 `SetDynamicDrawHeightOffsetY` shadow 一致）；保留 R49 的 R84 两条。
- 范围：仅 Squash 这类会改 X 的植物在该调用上会变列；W5-M1 只有 Squash（`Plant.cpp:1533`）。5-1 从 pot(4,2) 跳右到 col5 即可复现；本轮未把其它非 W5-M1 移动植物的偏移逐一展开。

## 4. 其它观察（不计本轮新 FAIL）

- **屋顶 Spikeweed 的 PlantRowDrawOffsets/pot 分支不可达**：原版 `Board.cpp:2814-2819` 在 StageHasRoof() 对 SPIKEWEED 直接 `PLANTING_NEEDS_GROUND`（即使有盆也种不上），故 `PlantDrawHeightOffsetFor` 的 Spikeweed 逐列规则在屋顶不会触发；本轮未把「spikeweed on pot 高度」列 FAIL（数据在 5-1 不能到达）。
- R84 的 `HasPlantAbovePotAt` 用固定 `CellColumn(state)` 后，Squash 飞行期间原格 pot 仍算 covered、落点列 pot 不被算 covered；这与原版「只在非盆植物 PlantInitialize 时把该格盆 rate 置 0」「Plant::Die 时按 mPlantCol 重掷」一致，本轮视为修复正确（官方 R49 双窗 + S1 的 potRate 复核）。
- 本轮未重新审计 R84 以外的全量音频 cue/名字/顺序（R49 全链 digest 一致、R83/R84 未加音频调用）；未对 S1 之外的新种子/新关卡做额外扫描。

## 5. 复现 / 证据索引

- 独立 scratch 工程：`D:\all\项目\DSH工作区\work\w5-review21-mech-r141\scratchproj`（从 REVIEW20 的 scratch 复制 .godot/assets_local/项目文件，再以 HEAD c6c219e 的 `src` 覆盖；新增 `src\Dev\W5Review21MechProbe.cs/.tscn`，未动仓库）。
- runner：`D:\all\项目\DSH工作区\work\r142-review21-mech-scratch.ps1`（由 review20 同型脚本改 root/scene/tag）。
- 命令：`pwsh -NoProfile -File work\r142-review21-mech-scratch.ps1 -Tag w5rev21mech_s1_800 -Resolution 800x600 -locale en -TimeoutSec 600`；1280 加 `-Wide -Resolution 1280x720 -NoBuild`。
- 独立 S1 日志：`D:\all\项目\DSH工作区\work\w5-review21-mech-r141\runs\w5rev21mech_s1_800\run.log`（`R21M OBS S1 OFFSET_CHANGE` / `S1 final` / `S3 DEFECT` 行；1280 同名同号）。
- 官方 R49：`D:\all\项目\DSH工作区\runs\w5rev21mech_r49_800\run.log:256,534,1712,1877,1893`；`...\w5rev21mech_r49_1280\run.log` 同号。digest `9C054AD5209480E2` len1068。
- 基线日志：`work\w5-review21-mech-r141\{build-sln,core-test,coordinate-gate,levelid-gate,capability-check}.log`；scratch build 在 `runs\w5rev21mech_s1_800\build.log`（exit0）。
- 原版行：`PvZ\Lawn\Plant.cpp:111,1533,3486-3536,3538-3587,3938-3945,4005,4955-4963`；`PvZ\Lawn\Board.cpp:2814-2819`。
- 项目行（HEAD c6c219e）：`src\Presentation\Actors\Actor.cs:454-462`；`src\Presentation\Actors\PlantZombieActors.cs:535-543`；`src\Presentation\Actors\ActorSprite.cs:1296-1309`；`src\Level\ActorSceneBridge.cs:1557-1571`；`src\Actors\PlantStackRules.cs:205-206`；`src\Actors\ActorInstance.cs:27,590-591`；`src\Actors\FlowerPotComponent.cs:46-47,69-88`；`src\Actors\PlantAnimationRates.cs:29-39`。

## 6. 最终判定

**第二十一轮机制 / 音频席：FAIL（1 个新 FAIL：REVIEW21-MECH-01 — Squash 跳列时 `PlantDrawHeightOffsetFor` 仍按移动 X 取列，X 越过 440 进入 col5 后丢掉原格 pot(4,2) 的 -5px FlowerPotHeightOffsetY；真窗双窗 step147 起至死亡 step285 `_drawHeightOffsetY` 0，原版 mPlantCol=4 全程 -5）。** R84 的固定 PlantCellColumn 重掷与 covered FlowerPot 呈现冻结本轮复验通过；基线门禁与官方 R49 双窗全绿；未改 production/test，仅新增本报告。
