# W5-M2 第十二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review12-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review12`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`34c01f62b9697f108792f55a31631814aa113857`（`34c01f6`，R101 chooser Bungee 预览时钟修复）。开工 `git status --short` 为空；本席只读 production/test、未 commit，仓内只新增本文件。
> 原版对照 `PvZ`=`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`；仓外证据根=`D:\all\项目\DSH工作区`。

## 0. 结论（先给 lead）

**FAIL — 新发现 1 个产品级时钟交接缺陷 `R12-DATA-01`（低—中；预览时钟在自然 Intro→Chooser 交接处多做 1 个 100Hz tick，且可同帧双计）。** 800×600 与 1280×720-Wide 均由 fresh 正常 `TimeScale=1` 实窗复现；不是阻断，不涉及波次/战斗。

**R101 的冻结修复在它测试的入口之后成立**：fresh 官方双窗各 **122/0**、5-1 边界各 **144/0**，手册 `AdvanceChooserForTest(30)` 的 timer157→127 / alt1→10、alt>70 动态矩形+真实 hover 不再冻结。**但官方探针从未自然跑过 Intro→Chooser**：它先 `Engine.TimeScale=0`，用 `rt.SeekTo` 手工推进，再 `SettleChooserForTest`；R101 的“真实墙钟”只在手工设成 Interactive 之后开钟。本席新角度是**从 AddChild 前就 TimeScale=1，整个 Intro/滑入/交接只用真实 ProcessFrame，不调用任何 Step/SeekTo/AdvanceChooserForTest/Settle 辅助**。

根因：R101 在 `AdvanceChooserTick` 才把 Bungee 预览接到**另一只** `_chooserTickAccumulator` 上，而这只钟从滑入开始独立计数；原 runtime 的单一 `SimClock` 在到达 Chooser 前还会用其残余相位推进预览。两套累加器在交接帧重叠：当 UI 已 Interactive 而 runtime 正做最后一步时，runtime 的 `Bridge.Tick→StepPreview` 一次、随后同帧 `UpdateChooserClock→StepChooserPreviewActors` 又一次，均通过（前者开始时 Phase=Intro；后者开始时 Phase 已被前者设为 Chooser）。或用另一相位：runtime 停钟后 UI 的独立累加器领先，持续多算 1 tick。原版只有一次 `Board::Update`，每个 100Hz update 每只 off-board 僵尸只调用一次 `Zombie::Update`，不存在两套时钟相加。

| fresh 检查（HEAD 34c01f6） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600（官方 runner，含 build） | exit0；**122 pass / 0 fail**；24 PNG；build 0 warning/0 error | `runs\w5r12data_m2_800\run.log:2256`；SHA256 `58E72E6A…16C229` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 DLL -NoBuild） | exit0；**122 / 0**；24 PNG | `runs\w5r12data_m2_1280\run.log:2264`；SHA256 `EE7D6E4E…F6B2DB63` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144/0**；VALUES **91/0**；25 盆；digest 同值 | `runs\w5r12data_m1_800\run.log:536-537,2425`；SHA256 `6515F7D9…EA831613` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144/0**；VALUES **91/0**；digest `9C054AD5209480E2` len1068 | `runs\w5r12data_m1_1280\run.log:536-537,2425`；SHA256 `D855CC66…D4177C` |
| **新独立实窗：自然墙钟 Intro→Chooser 800×600** | 新 FAIL；实际 elapsed **491**，连续单钟应 **490**；终态已领先1 tick（早段 f251 429 vs428） | `runs\w5r12d_natural_b800\run.log:408-411,457-464`；SHA256 `9A4867DC…B968C3D` |
| **新独立实窗：自然墙钟 Intro→Chooser 1280×720-Wide** | 新 FAIL；交接帧 actual elapsed426 而 runtime clock Tick仅425；f251 428 vs426 领先2；终态491 vs490 | `runs\w5r12d_natural_b1280\run.log:409-410,460-465`；SHA256 `6FFD084F…D9FC3A` |
| **新 FAIL** | **1：R12-DATA-01（一个根因：独立 chooser 预览钟与 runtime 钟在交接重叠）** | 下文 §1 |

## 1. 新 FAIL `R12-DATA-01` — 自然交接时 Bungee 预览被双钟多 tick

### 1.1 原版只有一个 Board/100Hz 更新时钟

- `PvZ\Lawn\Board.cpp:5721-5729`：`Board::Update()` 每 update 先 `mCutScene->Update()`，再 `UpdateMousePosition`；不是 CutScene 到点后另开一只 UI 时钟驱动僵尸。`UpdateGame()` 在非 PLAYING 返回之前已调用 `UpdateGameObjects()`（`Board.cpp:5659-5681`），后者遍历 mZombies 调 `Zombie::Update()`（`Board.cpp:4981-4995`）。
- `PvZ\Lawn\Zombie.cpp:4347-4375`：每个 `Zombie::Update` 一次 `mPhaseCounter--`，`UpdateZombieBungee()`（`:1389-1396` 完整 sin，0..80）后 `Animate()`；off-board preview 的 doUpdate=true 因 `!IsOnBoard()`（`:4311-4328,4291-4296`）。因此一个真实100Hz update恰好一次 altitude/progress advance。交接本身不是额外 tick 的来源，也不得跳过一次。
- 项目 `src\Core\SimClock.cs:29-46` 的 `_accumulatorTicks` 明确是单一 fixed-step accumulator；`LevelRuntime.Advance` (`src\Level\LevelRuntime.Advance.cs:15-24`) 在 Phase=Chooser 直接 return，`Step` (`:43-46`) 同样。R101 没有把旧 `_clock` 的余数交给 chooser，而是让 `LevelScene.UpdateChooserClock` 的另一只 `_chooserTickAccumulator` 从滑入起独立跟 delta（`src\Level\LevelScene.SeedChooser.cs:403-441`）。
- `LevelScene._Process` (`src\Level\LevelScene.cs:2862-2865`) 每帧先 `AdvanceRuntime(delta)` 再 `UpdateChooserClock(delta)`。当同帧 UI 已 Interactive 且 runtime 在 Intro 的最后一步到达 Chooser：runtime 的 `Bridge.Tick` 已经按 Intro preview 分支 `StepPreviewClock` 加1；接着 chooser 的同一帧 tick 看 `_chooserUiPhase==Interactive` 再调用 `_runtime.StepChooserPreviewActors()`，其 Phase 守卫此时已是 Chooser，再给同一只 Bungee 加1。两条调用都可在 `Source` 中定位：`src\Actors\ActorSimulation.cs:227-232,266-272`；`src\Level\LevelRuntime.Advance.cs:30-39`；`src\Level\LevelScene.SeedChooser.cs:432-441`。

这不是因为 R100 的 rect/altitude 公式错（公式保持正确），而是 R101 把 live clock 接到独立 chooser 钟时**没有保持单一原版 update 语义**。

### 1.2 新方法：自然墙钟逐帧采样（未调用任何 tick helper）

仓外 scratch `work\w5-m2-review12-data-r141\scratchproj` 的 `src` 已与 HEAD 关键文件逐文件 SHA256 核对（`ActorSimulation.cs`=`7220C221…`、`LevelRuntime.Advance.cs`=`024C46F4…`、`LevelScene.SeedChooser.cs`=`AABF7F73…`、`R93W5M2Probe.cs`=`E2719A81…`、`SeedChooserLayout.cs`=`914DB5E9…`，全等；另加独立 `src\Dev\W5Review12DataProbe.cs/.tscn`，主仓未改）。探针 `_Ready` 先以 `TimeScale=0` 完成窗口/夹具，**在 `AddChild(scene)` 之前设 `Engine.TimeScale=1.0; GetTree().Paused=false` 并启动 Stopwatch**；之后只 `await ProcessFrame`。没有 `rt.SeekTo`、没有 `rt.Step`、没有 `AdvanceChooserForTest`/`SettleChooserForTest`/手改状态，真实跑完 Intro→滑入→Chooser。每帧只读：Phase、`_chooserUiPhase`、Timeline、runtime Tick、**`_clock.Tick/Alpha`（runtime SimClock 自己的总累计 tick，非 rt.Tick）**、chooser age/`_chooserTickAccumulator`、Bungee StateTimer/Altitude/BungeeAnimElapsed/Progress。夹具首通 5-2 seed20261277 profile Level42/finished=false/34解锁；自然到 Interactive 后继续到 chooserAge≈91（约60个状态 tick）停止。

**对照模型（不是用产品 helper 自证）**：在 runtime 的 `SimClock` 到达 Chooser 的最后样本，它已有 `ClockTick` 个整数 tick与 `ClockAlpha∈[0,1)`。若原版只有这同一只100Hz钟，则之后每帧的累计时间增量可由 chooser 的独立钟自身守恒得到：`Δticks=Δage+(q.chooserAccTicks−p.chooserAccTicks)`（两者都以 tick 为单位；每帧无 cap hit，因为均<5 ticks/帧）。把它加回交接时 runtime 的 `ClockAlpha`，进位即理想连续单钟 tick。实际 `BungeeAnimElapsed` 每步+1；它等于产品实际 tick 数。差值即为预览相对单一 simulation clock 多/少的 tick 数。

#### 800×600 自然实跑（`runs\w5r12d_natural_b800\run.log`，521行，exit0，289 samples）

| log行 | 实测 |
| --- | --- |
| `:408` frame248 | `phase=Intro ui=SlidingIn timeline=4230 rtTick=423 clockTick=423 rtClockAlpha=0.5531 age=24 elapsed=423 timer=159 alt=2` |
| `:409` frame249 | **`phase=Chooser ui=Interactive timeline=4250 rtTick=425 clockTick=425 rtClockAlpha=0.1856 age=25 elapsed=425 timer=157 alt=1`**：交接样本本身是正确 baseline；clockTick=425和 elapsed一致 |
| `:410-411` frame250/251 | `age27 elapsed427 timer155 alt0` → `age29 elapsed429 timer153 alt0`；而单钟对照 f251 只到 `singleClockTick=428`，实际429，`ahead=1` |
| `:459-463` | 之后多个样本持续 `ahead=1`：f254 434 vs433，f257 439 vs438，f258 441 vs440，f260 444 vs443；不是一次可忽略的采样抖动 |
| `:464` | 末样本 `actualElapsed=491 singleClockTick=490 offset=1 actualTimer=91 actualAge=91 actualAlt=51 idealAcc=0.39013` |
| `:454,455` | 自然到达 Interactive/持续运行 PASS；这是探针自身过程控制，不代表时钟等价通过 |

800 交接帧没有双计，但随后 UI 独立钟相位领先：从 f249 clockTick425 alpha.1856 起按真实时间累计，到末尾只应490 tick，而实际491。即 R101 的 chooser 独立累加器把预览时钟整体提前1 tick并保持。

#### 1280×720-Wide 自然实跑（`runs\w5r12d_natural_b1280\run.log`，522行，exit0，290 samples）

| log行 | 实测 |
| --- | --- |
| `:409` frame249 | `phase=Intro ui=SlidingIn timeline=4230 rtTick=423 clockTick=423 rtClockAlpha=0.4899 age=24 elapsed=423 timer=159 alt=2` |
| `:410` frame250 | **`phase=Chooser ui=Interactive timeline=4250 rtTick=425 clockTick=425 rtClockAlpha=0.1490 age=26 elapsed=426 timer=156 alt=1`**：同帧 elapsed 423→426（+3），而 runtime SimClock 只 423→425（+2）；单钟从423.4899起加本帧 chooser 累计 `Δticks=2+(0.3347667−0.6756667)=1.6591`，总量425.1490，只能进位到425，实际426=**多1 tick**。 |
| `:460` frame251 | `actualElapsed=428 singleClockTick=426 ahead=2 actualTimer=154 expectedTimerFromSingle=156 actualAlt=0` |
| `:461-464` | ahead序列：f252=1，f253=1，f254=2，f255=1；`clockTick`停在425，runtime alpha=.149不再动 |
| `:465` | 末样本 `actualElapsed=491 singleClockTick=490 offset=1 actualTimer=91 actualAge=91 actualAlt=51 idealAcc=0.3973` |

这窗给出最直接的**同帧双计**：交接帧 f249→f250 的真实耗时16677µs≈1.66 ticks。runtime `SimClock.Advance` 本帧只产生2 tick（ClockTick 423→425）；chooser 同一帧产生2个自身 tick（age24→26），其中第一个 tick 使 UI 滑入完成（不预览），第二 tick在 `AdvanceChooserTick` 开头已是 Interactive 且 runtime Phase 已被 `AdvanceRuntime` 设为 Chooser，于是预览再+1。`elapsed=423+2+1=426`；单钟应只有425。800×600的 `b800` 与首轮非增强自然跑走势有帧相位差异（首跑800出现 age26/elapsed424→age27/elapsed426 的双计；增强 b800 运行是交接后独立相位领先），但两窗/多跑的最终对照均显示独立 chooser 钟不能让实际与单一连续钟一致。

### 1.3 影响与定级（不要把本项夸张成阻断）

- **定级：低—中（预览时钟/命中边界的严格等价 FAIL；非通关、数值、战斗阻断）**。R101 确实修掉了“永远冻结”；本项是修后仍比原版单一时钟**提前1 tick（并可瞬时领先2/单帧多计）**。100Hz 下1 tick=10ms。
- 这不是纯日志名字差：`StateTimer`、`Altitude`、`BungeeAnimProgress`、`BungeeAnimElapsed` 都被多推进。Wide f250 实际 `timer156, alt1`，而单一连续钟从同一交接425起应 `timer157, alt1`（由 baseline elapsed425→timer157）；f251 实际 `timer154, alt0`，单钟 `timer156, alt?`（`expectedTimerFromSingle=156`，完整 sin 的 `CutsceneAltitudeFor(156)=1`）→实际 rect top=`50−0+22=72`，单钟=`50−1+22=71`。故在 Bungee 上沿 `y∈[71,72)`，实际 `PreviewZombieScreenRect` 漏1px带、单钟源会命中；这是状态/矩形公式的直接后果（本轮未对该瞬时带另发真实 hover 探针，不冒充实跑 tooltip）。由于 sin 量化，并非每一帧 alt 都不同，但 rect/progress/timer 的离散等价已破坏。
- 该偏差可保持数十个 chooser tick（两窗末样 age91 均实际491 vs 单钟490），不是仅启动一帧。它不会随停留而无限累计（共同平均100Hz），但会改变整个选卡期间离散 tick 的相位/数量；依 FIDELITY_GATES「运动曲线/preview/时机按原版常量与函数，不允许近似」应打回。
- **修法方向（未实施）**：让预览沿 runtime 原有的单一 SimClock 在 Phase=Chooser 继续按100Hz推进，保留其 fractional accumulator 并只走 preview-only callback；或把 chooser UI 从该同一 tick 分频，而不是用独立 `_chooserTickAccumulator` 再驱动 Bungee。必须保证交接帧“原 Intro 的 tick”与“chooser首tick”不重复计，也不因滑入年龄/UI 相位落后跳过一次；自然墙钟应从 TimeScale=1 起测全程。不要回退 R100 rect/alt tolerance 或 R101 preview-only 范围。

## 2. R101 原修复与 5-2 数据 / route / advisor / 5-1 边界 fresh 复验

### 2.1 官方双窗：手册冻结帧、范围全部绿（与 §1 不矛盾）

- `runs\w5r12data_m2_800\run.log:2256`：`R93M2 SUMMARY ... wide=0 pass=122 fail=0`，24 PNG；首次官方 runner 内 `dotnet build PVZGodotZP.sln -c Debug` 成功（`runs\w5r12data_m2_800\build.log` 0警告/0错误；SHA256 `BE725417…932264`）。1280 runner `-NoBuild` 共用该 DLL：`:2264 wide=1 pass=122 fail=0`，24 PNG。
- 这两份 fresh 日志确认 R101 新增段：入口 `tick4250/uiInteractive/age25/timer157/alt1/progress.333328813`；`AdvanceChooserForTest(30)` -> `age55/timer127/alt10/progress.13332842/elapsed455` 而 runtime Tick425/BattleTick0/Timeline4250 不动；真实 pointer 的 world(940,65) hit Bungee / (1025,160) miss，tooltip `(560/693,50)`↔空；`Engine.TimeScale=1`（在已手工进入后）等待至 alt72 动态 rect top0、world(940,50) hit/tooltip、world(1025,160) miss。R100 alt1-per-type rect/max-mY Buckethead/普通 Bucket回归也在其余111项内通过。
- **为何不能以122/0代 §1**：`src\Dev\R93W5M2Probe.cs:111-115` 的 `AdvanceIntroToChooser` 是 `while Intro rt.SeekTo(Timeline+1)` + `EnsureChooserState` + `SettleChooserForTest` + Frames；`:222` 开局 `Engine.TimeScale=0.0`；R101 的墙钟段 `:527-552` 是在上述手工进入 Interactive **之后** 才 `Engine.TimeScale=1.0`。所以官方只验了“冻结准入后继续走”，完全绕过自然交接。本席没有指责作者伪造，而是发现测试方法盲区和对应的真实偏差。

### 2.2 5-2 数据 / route / advisor、5-1 边界

- 官方 `R93W5M2Probe` 双窗122项全部通过覆盖本轮要求的数据/route/时钟/advisor：v3 roof5/playable0..4、chooser10 required6 pool34 尾 FLOWER_POT、cap=true；allowed5（含 BUNGEE_ZOMBIE）、20 waves flags[9,19]/无 forced intro、reward KERNEL_PULT/next5-3、intro8380/PLAYERS_ROOF/street5types/chooseyourseeds/bg5；route 仅5-1/5-2 可用、5-3..5-9 pending、5-10 cap=false 未动；advisor roof flags/nocturnal/fog/needsPool/onRoof 及 Torchwood 权重0；P_34 implemented、P_35仍dataOnly。全为本次新日志，不是引作者自报。
- 5-1 边界 fresh：800/1280 各144/0、VALUES 91/0（potCount25、cabbageHitHealth230、shield1100、bungeeWaves[5,9]、sky2、releasedDrops1、FLOWER_POT、savedLevel42、hasFlowerPot=True）、battleHash `9C054AD5209480E2` len1068 两窗同；`runs\w5r12data_m1_{800,1280}\run.log:536-537,2425`。未发现 R101 对5-1边界回归。
- 范围按 lead：只验 5-2 / 5-1边界 / R100–R101近期改动；首通；W5 finished-adventure replay 按 `WORLD5_SCOPE.md:37` / R96 明确 deferred，不据此 PASS/FAIL，也不重扫 pre-4-1或第四大关旧全量。

## 3. 已读 / 诚实边界

- 已读 `docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0–§2（首通/replay deferral、5-1/5-2行、3.3屋顶预览/位置约束）与相关条款；`W5_M2_R101.md` 全文、`R100.md` 与 `R93..R99` 标题/结论/关键修法；`INDEPENDENT_W5_M2_REVIEW1..11` 各轮标题+结论/FAIL摘要（R10全三席、R11全三席已读全文）；`W5_M1_R49..R93` 全部标题/结论速查。原版直接核读 Board.cpp（Update/UpdateGame/Zombie loop）、Zombie.cpp（Update/UpdateZombieBungee/IsOnBoard）、CutScene.cpp（Start/EndSeedChooser/Update/slide）、SeedChooserScreen.cpp（Update/Mouse/Alert）、PvzpCommon/Reanimated相关既有锚。
- 本席只读主仓。未改 production/test、未 commit；未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（本轮不是全门禁席，不引用作者1960/0冒充实跑）；未跑 HD/CN/1920/全屏、未听感、未自然打完20波、未重验奖励全链（R99已在前轮）；未做 replay deferred。
- 新独立探针只加在仓外 scratch，新增文件及 runner 在 `work\w5-m2-review12-data-r141`；scratch build exit0 157 warnings/0 errors（`scratch-build.log` 86B，SHA256 `AB64576B…6019E7`；warning均为既有非错误）。没有把 scratch 自测过程 PASS 当成产品通过：§1 是实际证据；跑首版曾因反射目标写错/缺using自校失败，未引用那些半成品日志；只引用最终 `w5r12d_natural_b800/b1280`。根停后未再扩跑。

## 4. 复现 / 证据索引

```powershell
# 官方 fresh：800先构建，1280-Wide及5-1边界共用该构建（不传 locale CLI 覆盖，避免历史 OBS-CN 假FAIL）
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r12data_m2_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r12data_m2_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r12data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r12data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# 新角度：自然 TimeScale=1 wall clock，全程无 SeekTo/Step/Settle/AdvanceChooserForTest
# scratch 已构建：work\w5-m2-review12-data-r141\scratchproj（源码关键文件SHA已对HEAD）；运行器只打点该 scratch
pwsh -NoProfile -File work\w5-m2-review12-data-r141\run-scratch12.ps1 -Tag w5r12d_natural_b800 -Res 800x600 -TimeoutSec 180
pwsh -NoProfile -File work\w5-m2-review12-data-r141\run-scratch12.ps1 -Tag w5r12d_natural_b1280 -Res 1280x720 -Wide -TimeoutSec 180
```

| 关键证据（均相对 `D:\all\项目\DSH工作区`） | 值 |
| --- | --- |
| `runs\w5r12d_natural_b800\run.log` | 521行；SHA256 `9A4867DC54C9A1ECFC5C821A14F9EC27B74DC8A317659EEC59BF66BA5B968C3D`；`:408-411,454-464`；终态实际491 vs单钟490 |
| `runs\w5r12d_natural_b1280\run.log` | 522行；SHA256 `6FFD084F019D5606FB2391DE2E4427302556275101C43F86029A9EF368D9FC3A`；`:409-410,455-465`；交接帧423→426(+3)而ClockTick423→425(+2)；f251 ahead2；终态491vs490 |
| `runs\w5r12data_m2_800\run.log` / `...m2_1280` | 各24PNG；`:2256`122/0、`:2264`122/0；SHA `58E72E6AA1C857B5887EB74342638B671528560A051E92E385D1CE91C216C229` / `EE7D6E4E62B93AA5120B29C5ADAEAD4C5DFBB900BDA7504780F9ACFCF6B2DB63` |
| `runs\w5r12data_m1_800\run.log` / `...m1_1280` | 各37PNG；144/0，VALUES91/0，digest同；SHA `6515F7D9DCD44EED1148F06A5758B18841E3A60E71A272CE93326B1EEA831613` / `D855CC665F60F1124907ED5C110FCD52B088FC9B6A72D63467C8C9BCFDD4177C` |
| `work\w5-m2-review12-data-r141\scratchproj\src\Dev\W5Review12DataProbe.cs` | 12951B；SHA256 `D519066857AB7D557CFD6457E68BF32BE6FE5EB578F8A044196534B5FDE88E28`；`.tscn` 189B SHA `F5552BF8AE4FD878D2FE398E750B2EC8F75E247D9E47E9E952AEC7AD3BA8B79C` |
| `work\w5-m2-review12-data-r141\run-scratch12.ps1` | SHA256 `FFD78A0D16EC2B2A3F4FB80FC88E985FF3B02619BCBEBF5EFEA96432319D5C72`；`scratch-build.log` SHA `AB64576BC84BC501A79D3804C5EDAC5A54754217FE4CC990B4495F29E06019E7` |
| 主仓代码锚 HEAD 34c01f6 | `src\Level\LevelScene.cs:2862-2865`（先runtime再chooser）；`src\Level\LevelScene.SeedChooser.cs:403-441,476-483`（独立 `_chooserTickAccumulator`/Interactive 才 StepChooserPreview）；`src\Level\LevelRuntime.Advance.cs:15-39,118-125,280-305`（Chooser return；入口置Phase；confirm）；`src\Core\SimClock.cs:29-46`；`src\Actors\ActorSimulation.cs:227-232,266-272`；`src\Actors\BungeeComponent.cs:213-233` |
| 原版锚 | `PvZ\Lawn\Board.cpp:4981-4995,5659-5681,5721-5729`；`PvZ\Lawn\Zombie.cpp:1389-1396,4291-4328,4347-4375`；`PvZ\Lawn\CutScene.cpp:61-64,1333-1346,1389-1415` |

**最终判定：W5-M2 第十二轮数据 / 交互 / 预览席，审定 HEAD `34c01f6`，首通范围：FAIL — 新 FAIL=1 `R12-DATA-01`（自然墙钟 Intro→Chooser 交接把 Bungee preview 在 runtime 最后一步与独立 chooser 累加器之间重叠/相位领先，实际比原版单一 100Hz 时钟多 tick 并持续1 tick ahead；800×600 与 1280×720-Wide 独立实窗复现）。R101 对原“冻结”的修复本体在手工入口后有效，官方双窗122/0、5-1边界144/0均 fresh 绿；它们无法抵消自然交接的新 FAIL。未改 production/test、未 commit，仓内仅新增本报告。**
