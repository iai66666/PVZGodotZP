# W5-M1 第二十二轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review22`。项目 `D:\all\项目\PVZGodotZP`，HEAD=`592a2a63e192e4fef66c88b462bf466e0354a44d`（`592a2a6`，R85 固定列绘制高度修复；开工 `git status --short` 为空）。本席为 fresh 只读独立验证，未改 production/test、未 commit；仓库内仅新增本报告。原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。

## 0. 结论（先给 lead）

**FAIL（第二十二轮机制 / 音频席）— 1 个新 FAIL：`REVIEW22-MECH-01`。**

- **R85 修复本轮复验 PASS**：真实 5-1 的 SQUASH 从预置 pot(4,2) 自然跳向 col5，`PlantCellColumn=4` 不变；独立 scratch 在整段 285 tick 的每个活体 tick 读取 `PlantDrawHeightOffsetFor` 与 `ActorSprite._drawHeightOffsetY`，**全程 -5、无一次跳变**（含 step147 X=442 已跨入 col5 之后以及 step185 落地 hold）。原 pot(4,2) 在死亡当点按固定列重掷得到 `14.2059107`（10..15），落点列未误抽。官方 R49 双窗各 **125 pass / 0 fail**、同 digest `9C054AD5209480E2` len=1068。
- **但屋顶 Squash 落地尘粒子的 Y 仍用平地常量 80，而原版屋顶分支是 69**：原版 `PvZ\Lawn\Plant.cpp:1569-1570` `float aOffsetY = mBoard->StageHasRoof() ? 69.0f : 80.0f; AddPvzpParticle(mX + 40, mY + aOffsetY, mRenderOrder + 4, PARTICLE_DUST_SQUASH);`。项目 `src\Actors\SquashComponent.cs:306-307` 的 `Land()` 无论地形都传 `actor.Y + _landParticleOffsetY`，构造器 `:118` 与 `actors.json` P_18 `:2223` 均为 80，无屋顶分支。
- **真窗实测（800×600 与 1280×720-Wide 逐字相同）**：真实 5-1 Chooser 选 SQUASH → 真卡种在预置 pot(4,2) → 自然 LOOK/PRE_LAUNCH/RISING/FALLING/DONE_FALLING；**step185 落地** actor `(449,248)`、`SquashLandingY=248`，真实 `ParticleEffect_dust_squash_0` 的 `State.Center=(489,328)`（= actor.Y+80）；源应为 `(mX+40,mY+69)=(489,317)`。**Y 低 11px**（X/Z/数量匹配：X=489，z=275=`RowBandZ.Dust(2)`，spawn=24 live=24）。
- 影响/定性：5-1 正常可达（SQUASH 在 33 张选卡池；预置 pot(4,2) 真实存在），是 **G3/F4 粒子位置不等价**（不靠改变 X/Y/RNG、也不缺音效；非逻辑阻断，低–中）。FIDELITY_GATES §0.2/§3 G3 与 USER_BUG_LEDGER F30/F33 明确要求发射位置按原版、不许近似或“看起来差不多”，故列新 FAIL。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 证据（`D:\all\项目\DSH工作区\work\w5-review22-mech-r141\` 或 `...\runs\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 errors（225 warnings） | `build-sln.log` |
| Core tests（--no-build） | **1939 passed / 0 failed / 0 skipped** | `core-test.log` |
| CoordinateGate | **PASS 202 files** | `coordinate-gate.log` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log` |
| capability `--check` | current | `capability-check.log` |
| validate-data（headless，隔离 APPDATA） | exit0，levels50 crossIssues0 | `validate-data.log` |
| 1-1 selftest（headless，隔离 APPDATA） | exit0，**239 pass / 0 failures** | `selftest-1-1.log` |
| save golden | **30 pass / 0 fail**（KNOWN-REJECT 2-5-whack-loot-r55 仍为已知） | `save-golden.log` |
| 官方 `R49W5M1Probe` 800×600（lead runner，含 build） | exit0；**125 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev22mech_r49_800\run.log:257,535-536,1879,1897` |
| 官方 `R49W5M1Probe` 1280×720 `-Wide -NoBuild` | exit0；**125 pass / 0 fail**；同 VALUES/digest | `runs\w5rev22mech_r49_1280\run.log:257,535-536,1879,1897` |
| 独立 scratch 真窗 `W5Review22MechProbe` 800×600 | exit1（新 FAIL）；**5 pass / 1 fail**；D1 即新 FAIL | `runs\w5rev22mech_p800\run.log:187-196` |
| 独立 scratch 真窗 `W5Review22MechProbe` 1280×720 `-Wide -NoBuild` | exit1；同值 **5 pass / 1 fail**；同 step185/中心(489,328) | `runs\w5rev22mech_p1280\run.log:187-196` |

未本轮重跑：R105/R74/R80/R60/R139/R120 等旧探针、HD/CN/全屏、真实听感/波形、完整冒险/录屏。R49 全链已 fresh 双窗；本席不把未跑项写成 PASS。

## 2. R85 修复复验（PASS）及全链

### 2.1 代码范围

- `git show --stat HEAD`：`src\Presentation\Actors\Actor.cs` +4/−1，`R49W5M1Probe.cs` +50，docs 两文件；production 仅 `Actor.cs:460` 的列来源从 `PixelToGridX(floor(state.X))` 改为 `PlantStackRules.CellColumn(state)`（固定 `PlantCellColumn`）。未改音频/RNG/模拟调用点。
- `PlantDrawHeightOffsetFor`（`Actor.cs:454-467`）用固定列取 `PlantDrawHeightOffsetAt` 与 `HasFlowerPotAt`；preview / 未初始化 actor 走 `CellColumn(x)` 的 X 几何 fallback，无 preview 回归。

### 2.2 双窗真窗复验

- 官方 R49 两窗均 `cross=True@147 x=440 helper=-5 draw=-5 dynamic=0 shadowY=182; land=True@185 x=447 helper=-5 draw=-5 dynamic=0 shadowY=73`（`...\runs\w5rev22mech_r49_{800,1280}\run.log:1879`）；`R49 PASS R84 REVIEW20-MECH-01` 同轮仍过。
- 独立 scratch `W5Review22MechProbe`（仓库外副本 `work\w5-review22-mech-r141\scratchproj`；src 已从 HEAD 同步；仅增加 `src\Dev\W5Review22MechProbe.cs/.tscn`）走真实 `LevelScene` 5-1 → Intro → Chooser（真 SQUASH 槽）→ Battle，`_battleSun=2000`、卡冷却清零后用真卡 `TryPlant(4,2)` + 真实 `Z_01@x440,row2` 触发自然动作；只冻结波/天光计数。
- 800 与 1280 同值：`initial startX=360 state=Look PlantCellColumn=4 helper=-5 drawHeight=-5`；transitions `step80 Look->PreLaunch`、`step125 PreLaunch->Rising`、`step175 Rising->Falling x=449 y=128`、`step185 Falling->DoneFalling x=449 y=248`、`step285 death x=449`。整段 **285 tick 每个活体 tick helper=-5 / drawHeight=-5；min=-5 max=-5 badTicks=0**；跨列 `step147 X=442` helper=-5。
- 结论：**REVIEW21-MECH-01 关闭；R84 固定 PlantCellColumn 重掷在自然同一步仍 PASS**（`potRateAfterDeath=14.2059107 in [10,15]`，`PlantCellColumn=4`、`CellColumn(deathX)=5`）。

## 3. 新 FAIL：REVIEW22-MECH-01 — 屋顶 Squash 落地尘粒子 Y 用 80 而非源 69（11px 低）

### 3.1 原版证据

- `PvZ\Lawn\Plant.cpp:1564-1570`（`Plant::UpdateSquash` → `STATE_SQUASH_DONE_FALLING` 分支）：
  - `mStateCountdown = 100; mBoard->ShakeBoard(1, 4); mApp->PlayFoley(FoleyType::FOLEY_THUMP);`
  - `float aOffsetY = mBoard->StageHasRoof() ? 69.0f : 80.0f;`
  - `mApp->AddPvzpParticle(mX + 40, mY + aOffsetY, mRenderOrder + 4, ParticleEffect::PARTICLE_DUST_SQUASH);`
- 因此屋顶行落地（非水格）时尘系统中心必须是 `(mX+40, mY+69)`；同版代码明确区分屋顶与平地。Squash 落地后 `mY = aDestY = GridToPixelY(targetCol,row)+8`，与项目的 `SquashLandingY/actor.Y` 同语义。水格走另一分支（`:1553-1560`），不混淆。

### 3.2 项目断点（file:line）

- `src\Actors\SquashComponent.cs:118`：`_landParticleOffsetY = definition.GetInt("landParticleOffsetY", 80);` —— 单一常量。
- `src\Data\GameData\actors.json:2221-2224`（P_18 SQUASH `components.squash`）：`landParticle: dust_squash, landParticleOffsetX: 40, landParticleOffsetY: 80, landParticleZOffset: 4`；无 `roofLandParticleOffsetY` / terrain 字段。
- `src\Actors\SquashComponent.cs:299-307` `Land()`：`context.ReportParticle(_landParticle, actor.X + _landParticleOffsetX, actor.Y + _landParticleOffsetY, RowBandZ.Dust(actor.Row));` —— **没有 `Host.Terrain == TerrainKind.Roof ? 69 : 80` 分支**。
- 粒子链路无二次矫正：`ActorContext.ReportParticle`（`ActorContext.cs:38-40`）把坐标原样发 `ActorEventType.Particle`，`Actor.cs:760-763` 调 `SpawnActorParticle(evt.Text, evt.X, evt.Y, evt.A)`，`:818` `new ParticleEffectState(definition, worldX, worldY, seed)`；该 state `:342-347` `CenterX=x, CenterY=y`。所以最终系统中心确实是 `actor.Y+80`。

### 3.3 真窗实测（800×600 / 1280×720-Wide 逐值相同）

场景：真实 5-1 Battle（seed 20261213，en，HD=false，非全屏），真 SQUASH 卡种在预置 pot(4,2)（x360,y260），`Bridge.Spawn Z_01@x440,row2`；自然 285 tick 动作，**未改任何粒子/坐标字段**。

| 观测 | 800×600 | 1280×720 Wide | 源应值 |
| --- | --- | --- | --- |
| 落地 step / state | 185 / DoneFalling(5) | 185 / 5 | — |
| actor (X,Y) / SquashLandingY | (449,248) / 248 | 同 | (449,248) |
| 真实 dust 节点 | `ParticleEffect_dust_squash_0` | 同 | PARTICLE_DUST_SQUASH |
| `State.Center` | **(489,328)** | **(489,328)** | **(489,317)**（mX+40, mY+69） |
| 与源 Y 差 | **+11px（更低）** | **+11px** | 0 |
| dust z / 生成 | 275 / spawned=24 live=24 | 同 | mRenderOrder+4；项目 Dust band 对应 275 |

- 日志原文（800 `run.log:188`，1280 同号同值）：`D1 ROOF_LAND | step=185 state=5 actorX=449 actorY=248 landingY=248 dustNodes=1 dustCenter=(489,328) dustZ=275 dustName=ParticleEffect_dust_squash_0 sourceExpected=(489,317) portFormulaY=328 diffY=11`。
- 同一 run 的 `D1 particle`（`:187`）：`sys=dust_squash center=(489,328) z=275 updates=0 spawned=24 live=24`；D1 期望源位置 → `R22M FAIL`（`:192`），SUMMARY `pass=5 fail=1`（`:196`）。
- 该 Dust 系统的**整个系统在落地 tick 就位于错误的原点**（不是第一帧随机运动后偏）；X、z、粒子数和 69/80 之外的字段均对齐。原版 69 是唯一差异。

### 3.4 可达性 / 影响 / 修复方向（只读，不实现）

- **5-1 正常可达**：5-1 chooser pool 含 SQUASH（33 张、require6；`R49 ... slot=0` 真实选择），屋顶预置 25 盆 col0..4；真卡种在 pot(4,2) 后自然跳向右 col5 即落地；无任何夹具写入且无需 decoy。`step185` 的落地是原版 5-1 屋顶地形。
- **影响**：屋顶 SQUASH 落地尘整体比原版低 11px（0.11 格）；尘的生成点、初始随机范围及其后续运动都以错误中心为基准。属于 F4/G3/F33 的粒子发射位置不等价；不改伤害/RNG/音效，故严重度 **低–中**，但门禁明确“任何一处 → 打回修复”。平地 80 分支正确，不能把 80 直接改掉。
- **修复方向（给制作者）**：`SquashComponent.Land()` 的 dust 生成坐标按原版地形分支，屋顶取 69、平地取 80（最好数据化为 `roofLandParticleOffsetY: 69`，由 `Host.Terrain == TerrainKind.Roof` 切换，保持 `landParticleOffsetY:80` 平地值）；新增真窗断言：真实 5-1 SQUASH 落地节点 `State.CenterY == actor.Y+69`，平地/水格不回归，建议同时断言 x/z/spawn 保持。修后须按门禁重跑全部三审与旧回归。

## 4. 换的新角度 / 前 21 轮为何未命中

- 本轮不是只复跑作者新增的两帧采样：独立 probe 对 R85 的整个 285-tick 轨迹逐 tick 调 `SyncVisualFrame` 读 helper 与 Sprite 总高度，断言从头到移除都 -5、`badTicks=0`，并同 run 复验重掷 RNG；R85 本身无缺陷。
- 新 FAIL 来自把 R83/R84/R85 的“Squash 全链值逐项对源”延伸到**落地伴生粒子**：读真实 `ParticleEffectNode.State.CenterX/CenterY` 与源 `Plant.cpp:1569-1570` 的屋顶 `StageHasRoof()?69:80` 常量比对。此前 W5-M1 审计重点在 Squash 的固定列/绘制高度/RNG，W5_M1_R49..R85 及前 21 轮三审均未检 `dust_squash` 的实际坐标（全库 W5 docs 无 `landParticleOffset|dust_squash` 记录）；故该常量分支前轮未覆盖。

## 5. 复现 / 证据索引

- 独立 scratch 工程：`D:\all\项目\DSH工作区\work\w5-review22-mech-r141\scratchproj`（从 REVIEW21 scratch 复制 .godot/assets_local/项目文件，以 HEAD 592a2a6 的 `src` 重新 /MIR；仅额外新增 `src\Dev\W5Review22MechProbe.cs/.tscn`，未改仓库 production/test）。
- scratch runner：`D:\all\项目\DSH工作区\work\r142-review22-mech-scratch.ps1`。
- 命令（800 带 scratch build；1280 `-Wide -Resolution 1280x720 -NoBuild`）：
  `pwsh -NoProfile -File work\r142-review22-mech-scratch.ps1 -Tag w5rev22mech_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review22MechProbe.tscn -TimeoutSec 600`
  1280：`... -Tag w5rev22mech_p1280 -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review22MechProbe.tscn -TimeoutSec 600 -NoBuild`
- 独立日志（真窗）：`work\w5-review22-mech-r141\runs\w5rev22mech_p800\run.log`、`...\w5rev22mech_p1280\run.log`（关键行 187-196、297）。
- 官方 R49：`D:\all\项目\DSH工作区\runs\w5rev22mech_r49_800\run.log`、`...\runs\w5rev22mech_r49_1280\run.log`（`:257,535-536,1879,1897`）。
- 门禁日志：`work\w5-review22-mech-r141\{build-sln,core-test,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`。
- 原版：`PvZ\Lawn\Plant.cpp:1564-1570`（屋顶 `aOffsetY=69` 与 `AddPvzpParticle(mX+40,mY+aOffsetY,mRenderOrder+4,PARTICLE_DUST_SQUASH)`）；项目：`src\Actors\SquashComponent.cs:118,299-307`、`src\Data\GameData\actors.json:2221-2224`、`src\Presentation\Actors\Actor.cs:454-467,760-763,807-820`、`src\Actors\ActorContext.cs:38-40`、`src\Core\RowBandZ.cs:60-61,80`。
- 仓库边界：本报告落盘前 `git status --short` 为空、`git diff --check` exit0；本席仅新增本报告，未改任何 production/test、未 commit。

## 6. 最终判定

**第二十二轮机制 / 音频席：FAIL — 新 FAIL 1 个 `REVIEW22-MECH-01`：屋顶 Squash 落地尘粒子 Y 用平地常量 80（源屋顶分支 69），真实 5-1 落地 step185 `ParticleEffect_dust_squash_0.State.CenterY=328` vs 源 317（低 11px），800×600 与 1280×720-Wide 逐值相同；R85 的固定列绘制高度与全链本轮独立复验 PASS（官方 R49 双窗 125/0、整段 285tick helper -5、Core1939/0、golden30/0、selftest239/0）。**
