# W5 M1 第二十三轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review23`。项目 `D:\all\项目\PVZGodotZP`，HEAD=`38d3ce277a8812ec4d05a14b0e7bee9c458c5817`（`38d3ce2`，R86：屋顶 Squash 落地 dust Y 偏移 69，非屋顶 80）。开工 `git status --short` 为空。本席为 fresh 只读独立验证，未改 production/test、未 commit；仓库内只新增本报告（收尾时另见同期 VISUAL 席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW23_VISUAL_R141.md`，不是本席文件）。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md`（§1 契约、§6 V0–V9；F30/F33 粒子/伴生特效条）；`WORLD5_SCOPE.md`（§0–§2、§6 相关段）；`W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73/R75/R76/R78/R79/R81/R82/R83/R84/R85/R86.md`；前 22 轮三审（`INDEPENDENT_W5_M1_REVIEW{,2..22}_{MECH,VISUAL,DATA}_R141.md` 各卷结论/FAIL，以及 REVIEW19–22 MECH 与 REVIEW22 VISUAL/DATA 全文）；R86 的 `git show HEAD` 全 diff、`SquashComponent.cs`、`ActorDefinitions.cs`、`LevelScene.DrawCraters`、源 `Plant.cpp:1484-1582, 3620-3670`、`GridItem.cpp:241-313`、`Projectile.cpp:70-100`、`Board.cpp` 的 `StageHasRoof()` 上下文。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066.67×600）、HD=false、非全屏、auto_collect=false。
> runner：lead 指定的 `work\r142-chooser-rerun.ps1`（官方 R49）；本席仓库外独立 runner `work\r142-review23-mech-scratch.ps1`，scratch 在 `work\w5-review23-mech-r141\scratchproj`（`src` 从 HEAD 全量镜像，只额外加入 `src\Dev\W5Review23MechProbe.cs/.tscn`）。日志在仓库外 `D:\all\项目\DSH工作区\work\w5-review23-mech-r141\runs\` 与 `D:\all\项目\DSH工作区\runs\w5rev23mech_*`。

## 0. 结论（先给 lead）

**PASS（第二十三轮机制 / 音频席）— 0 个新 FAIL。**

- **R86 修复复验 PASS（REVIEW22-MECH-01 关闭）**：真实 5-1 屋顶 SQUASH 自然落地的真实 `ParticleEffect_dust_squash_0`，在落地当 tick `State.Center=(489,317)` = `(mX+40, mY+69)`（`mX=449,mY=248`），z=275=`RowBandZ.Dust(2)`，旧平地 80 值 `(489,328)` 不再出现。官方 R49 双窗同一断言 `actor=(447,248) → center=(487,317)`。独立 scratch 双窗另测：dust 是两发射器 24 粒的系统（`spawned=24 live=24 updates=0`）、+10 tick 后 `CenterY` 仍 317 且仍只有 1 个节点、死亡 tick 不再重生；落地 tick `CueLog` 新增恰好 1 次 `thump`、整段跳跃 `thump` 总计 1 次。
- **非屋顶负对照 PASS**：真实 3-2（Pool，非水行 row0）真实 SQUASH 卡种自然落地 step185 actor=(126,88)，dust `State.Center=(166,168)` = `actor.Y+80`（不是 +69），z=75=`RowBandZ.Dust(0)`，`thump=1`；800×600 与 1280×720-Wide 逐值相同。R86 只切屋顶，平地 80 未回归。
- **前轮修复不回归**：独立 scratch 整段 285 tick 逐 tick 读 `PlantDrawHeightOffsetFor`/`_drawHeightOffsetY` 恒 **-5**（`badTicks=0`；跨列 step147 X=442、落地 hold、死亡均 -5）；死亡 step285（X=449，`PlantCellColumn=4`，`CellColumn(449)=5`）原格 pot(4,2) rate 0→**14.2059107**（10..15）。官方 R49 双窗各 **126 pass / 0 fail**、VALUES 91/0、digest 同 `9C054AD5209480E2` len1068。
- **本轮 fresh 门禁全绿**：build exit0 0 errors；Core **1940 passed / 0 failed**；CoordinateGate PASS 202 files；LevelIdGate PASS 183 files；capability `--check` current；`--validate-data` exit0 `levels=50 ... crossIssues=0`；1-1 selftest **239 pass / 0 failed**；save golden **30 pass / 0 fail**（KNOWN-REJECT 2-5-whack-loot-r55 仍为既有已知项）。
- **1 条不计 FAIL 的观察（当前 5-1 不可达）**：`LevelScene.DrawCraters` 无屋顶分支，源 `GridItem.cpp:278-297` 的 `CRATER_ROOF_LEFT/CENTER` 贴图与偏移未实现。但 5-1 白天唯一能产生 Crater 的 Doom-shroom 按源 `Plant.cpp:187`（`IsNocturnal && !StageIsNight()`）在屋顶白天睡眠，5-1 池（0..32）无 COFFEE_BEAN，当前不可自然触发，故只列 §4 观察，不列 FAIL。

## 1. 本轮 fresh 实跑

| 检查 | 结果 | 证据（`D:\all\项目\DSH工作区\` 下） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug --nologo` | exit0，0 errors | `work\w5-review23-mech-r141\build-sln.log` |
| Core tests（`--no-build --nologo`） | **1940 passed / 0 failed / 0 skipped** | `work\w5-review23-mech-r141\core-test.log:4` |
| CoordinateGate / LevelIdGate | **PASS 202 files / PASS 183 files** | `work\w5-review23-mech-r141\coordinate-gate.log`, `levelid-gate.log` |
| capability `--check` | current | `work\w5-review23-mech-r141\capability-check.log` |
| `--validate-data`（headless，隔离 APPDATA） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... crossIssues=0` | `work\w5-review23-mech-r141\validate-data.log` |
| 1-1 selftest（headless，隔离 APPDATA） | exit0；**239 pass / 0 failed** | `work\w5-review23-mech-r141\selftest-1-1.log` |
| save golden | exit0；**30 pass / 0 fail**（KNOWN-REJECT 2-5-whack-loot-r55 仍为既有） | `work\w5-review23-mech-r141\save-golden.log` |
| 官方 `R49W5M1Probe` 800×600（lead runner + `-Scene res://src/Dev/R49W5M1Probe.tscn`，含 build） | exit0；**126 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev23mech_r49_800\run.log:257,535,1877,1878,1899` |
| 官方 `R49W5M1Probe` 1280×720 `-Wide -NoBuild` | exit0；**126 pass / 0 fail**；同 digest / 同 R86 值 | `runs\w5rev23mech_r49_1280\run.log:535,1877,1878,1899` |
| 独立 scratch `W5Review23MechProbe` 800×600 | exit0；**11 pass / 0 fail** | `work\w5-review23-mech-r141\runs\w5rev23mech_p800\run.log:14-196,299-315` |
| 独立 scratch `W5Review23MechProbe` 1280×720-Wide `-NoBuild` | exit0；**11 pass / 0 fail**；同值 | `work\w5-review23-mech-r141\runs\w5rev23mech_p1280\run.log:192-196,299-315` |

未本轮独立重跑：R175/R105/R74/R80/R60/R139/R120 等旧探针、HD/CN/全屏、真实听感/波形、完整自然整关录屏；不把未跑项写成 PASS。R49 全链已 fresh 双窗。

## 2. R86 修复复验（PASS，REVIEW22-MECH-01 关闭）

### 2.1 代码 / 源对照

- 源 `PvZ\Lawn\Plant.cpp:1569-1570`（`Plant::UpdateSquash` 的 `STATE_SQUASH_DONE_FALLING` 进入点）：`float aOffsetY = mBoard->StageHasRoof() ? 69.0f : 80.0f; AddPvzpParticle(mX + 40, mY + aOffsetY, mRenderOrder + 4, PARTICLE_DUST_SQUASH);`。屋顶 69、平地 80 的唯一分支，没有其它修正；同 tick 顺序 `mState=DONE_FALLING; mStateCountdown=100; ShakeBoard(1,4); PlayFoley(THUMP); AddPvzpParticle(...)`。
- 项目修复（`git show HEAD`）：`src\Actors\SquashComponent.cs:72-74,122` 新 `_roofLandParticleOffsetY = definition.GetInt("roofLandParticleOffsetY", 69)`；`:311-315` `var landOffsetY = context.Host.Terrain == TerrainKind.Roof ? _roofLandParticleOffsetY : _landParticleOffsetY; context.ReportParticle(_landParticle, actor.X + _landParticleOffsetX, actor.Y + landOffsetY, RowBandZ.Dust(actor.Row));`。`src\Data\GameData\actors.json:2224` 新增 `"roofLandParticleOffsetY": 69`（保留 `landParticleOffsetY:80`, X40, Z4, 水格分支）；`src\Actors\ComponentParameterRules.cs:115` 白名单加该整数键。
- 地形来源是活 host：`IActorHost.Terrain`（`src\Actors\IActorHost.cs:74` 默认 Day），`ActorSceneBridge.Terrain`（`src\Level\ActorSceneBridge.cs:725`）取自 `Layout.Terrain`；无按关卡 id/seed/actor id 的分支（CoordGate/LevelIdGate 亦过）。X 仍 `actor.X+40`、z 仍 `RowBandZ.Dust(row)`、粒种/seed/数量/寿命未改。
- D0（独立真窗 scratch 读真实 `ActorCatalog.LoadEmbedded()` 的 P_18）：`ground=80 roof=69 x=40 z=4`（`w5rev23mech_p800\run.log:15`）。

### 2.2 真窗实测（800×600 与 1280×720-Wide 逐值相同）

独立 scratch 流程：真实 LevelScene 5-1 → Intro → Chooser（真 SQUASH 槽，选 `SQUASH,CABBAGE_PULT,SUNFLOWER,CHOMPER,POTATO_MINE,BLOVER`）→ Battle，`_battleSun=2000`、卡冷却清零 → 真卡 `TryPlant(slot,4,2)` 种在预置 pot(4,2)（x360,y260, roof）→ 真实 `Bridge.Spawn Z_01@x440,row2`（自然触发）→ 逐 `rt.Step()`。

| 观测 | 800×600 | 1280×720 Wide | 原版应值 |
| --- | --- | --- | --- |
| 状态转换步 | Look→PreLaunch 80；→Rising 125；→Falling 175 (x449,y128)；→DoneFalling **185** (x449,y248)；死亡 **285** | 同 | — |
| 落地 actor `(X,Y)` / `SquashLandingY` | `(449,248)` / 248 | 同 | — |
| 真实 dust 节点 | `ParticleEffect_dust_squash_0`，`sys=dust_squash` | 同 | `PARTICLE_DUST_SQUASH` |
| dust `State.Center` | **(489,317)** | **同** | **(489,317)** = mX+40, mY+69 |
| 旧平地 80 值 | (489,328)（不再出现，diffY=0） | 同 | — |
| dust z | **275** = `RowBandZ.Dust(2)` | 同 | `mRenderOrder+4`（压缩后 Dust band） |
| dust 系统 | `updates=0 spawned=24 live=24`（两 emitter 各 12） | 同 | Dust_Squash.compiled 2 发射器 |
| +10 tick (`step195`) | count=1, CenterY=**317**, updates=10 | 同 | 原点不随粒子更新移动 |
| 死亡 tick | dust 节点仍 ≤1 个（无二次生成）；thump 总计 1 | 同 | 只在落地分支一次 |
| 落地 tick `CueLog` 新增 `thump` | **1**（`thumpLandDelta=1`） | 同 | `FOLEY_THUMP` 一次 |
| 全程 helper / `_drawHeightOffsetY` | **-5/-5**，min=max=-5，badTicks=0；跨列 step147 X=442 | 同 | 固定 mPlantCol 的盆 -5 |
| 死亡 pot rate / 列 | **14.2059107**；`PlantCellColumn=4`，deathX 列=5 | 同 | `RandRangeFloat(10,15)` 一抽，原列盆 |

- 关键日志（800 `run.log:186-196`；1280 同号同值）：`R23M OBS D1 ROOF_LAND | step=185 state=5 actorX=449 actorY=248 landingY=248 dustNodes=1 dustCenter=(489,317) dustZ=275 ... sourceExpected=(489,317) oldGround80Y=328 diffY=0`；`R23M OBS D1 particle | node=ParticleEffect_dust_squash_0 sys=dust_squash center=(489,317) z=275 updates=0 spawned=24 live=24`。
- 官方 R49（独立于 scratch 的 lead runner 流程，actor X=447）：两窗 `R49 R86 ROOF DUST tag=... wide=0/1 landStep=185 actorX=447 actorY=248 dustFound=True dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275`（`runs\w5rev23mech_r49_{800,1280}\run.log:1877`），Check PASS 在 `:1878`。即两套完全独立流程都得到 `mX+40,mY+69`。
- **对 R22 的 11px 差已关闭**：同 seed 同场景上轮中心 y=328，本轮 317，差=-11 = 69−80；X/Z/spawn/命名/时间步全部保持。

### 2.3 非屋顶负对照（新增角度，PASS）

独立 scratch 第二次 boot：真实 `LevelScene 3-2`（terrain=`Pool`，6 行；row0 非水行）→Intro→Chooser（required 6，SQUASH 在池）→Battle → `TryPlant(slot,0,0)`（x40,y80）→ `Bridge.Spawn Z_01@x120,row0`（首次夹具放 440 在 Squash 攻击矩形 X+20..X+65、非进食 70 范围之外，Squash 未触发；改到 120 后自然触发）→ 逐 Step。

| 观测 | 实测（两窗同） | 原版应值 |
| --- | --- | --- |
| terrain / waterRow0 | Pool / False | `StageHasRoof()==false` |
| 落地 step / actor | **185** / (126,88) | — |
| dust 节点 / Center | 1 个 / **(166,168)** | `(mX+40, mY+80)` = (166,168) |
| 若错用屋顶 69 | (166,157)（未出现） | — |
| dust z / thump | **75** = `RowBandZ.Dust(0)` / 1 | `mRenderOrder+4`；`FOLEY_THUMP` |

- 日志：`R23M PASS N1 ... landStep=185 actor=(126,88) dustCount=1 dust=(166,168) ... z=75 thump=1`（`w5rev23mech_p800\run.log:311`，1280 `:311`）与 `R23M OBS N1 pool-stage landing ... expected80=(166,168) roof69=(166,157)`。证明 R86 不是把常量整体改成 69：只切 Roof，其它地形仍 80。

### 2.4 R84 / R85 / 全链回归

- R85：独立 scratch 逐 tick（285/285 活体 tick）`helper=-5`、`drawHeight=-5`、`nonMinus5=[]`、`minHelper=maxHelper=-5`；跨列 `step147 X=442` 仍 -5、落地 hold 与死亡 tick 仍 -5（`run.log:189-192`）。官方 R49 双窗 `:1881` PASS。
- R84：death step285 `PlantCellColumn=4`、death X=449 几何列 5，原 pot(4,2) `rateAfter=14.2059107 ∈[10,15]`，落点列无 pot 被抽（`run.log:193`）；官方 R49 双窗 `:1883` PASS。
- R49 全链 `126/0` 覆盖（含 R50–R86 以来）：25 预置盆、chooser 33/6、Bungee 波 5/9、sky drop、Cabbage 命中/护盾、sun/coin 采集、R84/R85/R86 Squash；两窗同 digest。Core 1940 包含新版 `R86_RoofSquashLandingDust_UsesRoofOffset69_AndNonRoofStill80`（`tests\PVZGodotZP.Core.Tests\World3SquashR116Tests.cs:318-357`）。

## 3. 换的新角度（为何不是只复跑作者 R49）

1. **反向地形对照**：R49/作者 Core 只证明 Roof==69 与 Day==80；本席第一次在真实窗口用 Pool 地形的 3-2 真 chooser/真卡/自然落地验证「非屋顶仍 80」，杜绝“把 80 改 69/常量泄漏到所有地形”的假通过。
2. **dust 系统全量而非单点**：读真实节点 `State.Name/TotalSpawned/LiveParticleCount/Updates/CenterX/Y/ZIndex`，在落地 tick、+10 tick、死亡 tick 三处取证（原点稳定、只 1 个节点、不二次生成）。
3. **音频侧新增断言**：`rt.Audio.CueLog` 在落地 tick 的增量恰好 1 个 `thump`，整段 1 个；同时验证不因屋顶分支多/少一次 cue。
4. **独立 RNG 流程**：scratch 与 lead R49 两套不同流程分别得到 X=449 与 447，但都满足 `CenterX=actor.X+40`、`CenterY=actor.Y+69`，说明不是对某个固定点的抄值。

## 4. 观察（不计 FAIL，当前 5-1 不可自然达到）

**OBS23-MECH-01 — `DrawCraters` 缺屋顶贴图/偏移分支（源 GridItem.cpp:278-297）。** `src\Level\LevelScene.cs:4401-4445` 的 `DrawCraters`：water 行→`crater_water_day.png`（cel 列按 fading）+ sin sway；否则 `crater_fading.png/crater.png`，Night/Fog 取 cel 列 1，**无 `TerrainKind.Roof` 分支**。源：`StageHasRoof()` 时 gridX<5 → `IMAGE_CRATER_ROOF_LEFT`，`aXPos+=16; aYPos-=16`；否则 `IMAGE_CRATER_ROOF_CENTER`，`+18,-9`；fading 时 cel 列 1（`GridItem.cpp:278-297`）。项目 slice 只有 `crater.png/crater_fading.png/crater_water_day.png`，无 roof 两图和 `crater_water_night.png`（同函数 :256-265 Fog 夜间水格选 water_night，项目 4419 恒 water_day）。

**可达性**：`Board::AddACrater` 全源只有 `Plant.cpp:4331`（Doom-shroom）调用；5-1 池含 DOOM_SHROOM（33 张 0..32），但 `Plant.cpp:187` `IsNocturnal && !StageIsNight` 使蘑菇在白天屋顶睡眠，且 5-1 池无 COFFEE_BEAN（5-4 之后才有），无法唤醒→5-1 当前不能产生 Crater；5-2..5-10 未路由/未实现。故按「当前可观察行为」不列 FAIL，作为未来带 Coffee Bean 的屋顶关（或其它可达路径）的既有源差留档；若 lead 要求“全部已知源差一并修”可另列。

## 5. 诚实残余 / 未验

- 本轮只 fresh 跑：build、Core、两个静态门禁、capability、validate-data、1-1 selftest、save golden、官方 R49 双窗、独立 scratch 双窗；**未重跑** R175/R105/R74/R80/R60/R139/R120 等旧探针、HD/CN/全屏、真实听感/波形、逐帧截图 A/B；不写成 PASS。
- R49 的第 2 次运行前误用默认 `R142ChooserStoreProbe` 场景（37/0）已重跑为正确 R49 场景（126/0），以前者不是本轮结论依据。
- 独立 scratch 的 3-2 对照只用 seed 20261213/en；未在其它地形（Day/Night/Fog）重复；Day 由作者 Core（`World3SquashR116Tests.cs:347-356`）覆盖且本轮 Core 1940/0 已包含。未审 `TerrainKind.Fog`（在项目里属夜间水）的 Crater 之类超范围项。
- 未做“AdventureFinished=true 重玩 5-1”（二十波/Chooser CrazyDavePick/roof warning）等既有未验边界；本轮不声称其通过。
- 仓库边界：本报告落盘前 `git status --short` 仅有同期 VISUAL 报告未跟踪（非本席）；本席未改 production/test、未 commit；`git diff --check` 干净。

## 6. 复现 / 证据索引

- 独立 scratch 工程：`D:\all\项目\DSH工作区\work\w5-review23-mech-r141\scratchproj`（从 R22 scratch 复制 .godot/assets_local/项目文件，再 `robocopy` `src` 从 HEAD 镜像；只加 `src\Dev\W5Review23MechProbe.cs/.tscn`）。`SquashComponent.cs` SHA-256 与主仓一致 `E1880132…38053`。
- scratch runner：`D:\all\项目\DSH工作区\work\r142-review23-mech-scratch.ps1`。
- 命令：
  - 800：`pwsh -NoProfile -File work\r142-review23-mech-scratch.ps1 -Tag w5rev23mech_p800 -Locale en -Resolution 800x600 -TimeoutSec 600`
  - 1280：`... -Tag w5rev23mech_p1280 -Resolution 1280x720 -Wide -TimeoutSec 600 -NoBuild`
  - 官方 R49：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev23mech_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 600`；1280 同加 `-Resolution 1280x720 -Wide -NoBuild`。
- 独立日志：`work\w5-review23-mech-r141\runs\w5rev23mech_p800\run.log`、`...\p1280\run.log`（关键行 186-196、299-315、475 的 META）；官方：`runs\w5rev23mech_r49_800\run.log`、`...\r49_1280\run.log`（:535,1877-1878,1881,1883,1899）；门禁：`work\w5-review23-mech-r141\{build-sln,core-test,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log`。
- 源：`PvZ\Lawn\Plant.cpp:1569-1570`（69/80 分支）、`:1484-1582`（UpdateSquash）、`:187`（nocturnal sleep）、`:4331`（AddACrater）；`Lawn\GridItem.cpp:241-313`（DrawCrater，屋顶 278-297）；项目：`src\Actors\SquashComponent.cs:72-74,122,311-315`、`src\Data\GameData\actors.json:2221-2227`、`src\Actors\ComponentParameterRules.cs:115`、`src\Level\LevelScene.cs:4401-4445`。

## 7. 最终判定

**第二十三轮机制 / 音频席：PASS — 0 个新 FAIL。R86 关闭 REVIEW22-MECH-01：真实 5-1 屋顶 Squash 落地 dust 中心在落地 tick 起为 `(mX+40,mY+69)`（(489,317)/(487,317) 两套独立流程），z275，24 粒系统稳定且只生成一次，thump 恰好 1 次；非屋顶 Pool 3-2 负对照仍为 `(mX+40,mY+80)`（(166,168)），未回归。R84/R85 全链（285 tick helper=-5、pot 重掷 14.2059107）双窗复验 PASS；官方 R49 双窗 126/0、Core 1940/0、golden 30/0、selftest 239/0、两静态门禁与 capability/validate 全绿。仅 1 条当前 5-1 不可达的 `DrawCraters` 屋顶贴图观察留档。**
