# W5-M2 第十二轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review12-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review12`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`34c01f62b9697f108792f55a31631814aa113857`（`34c01f6`，R101 chooser preview-only Bungee clock）。开工与落盘前主仓 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 仓外产物根 `D:\all\项目\DSH工作区`：`work\w5-m2-review12-mech-r141`（scratchproj/runner）、`runs\w5r12m_800b`、`runs\w5r12m_1280`、`runs\w5r12mech_official_{800,1280}`、`runs\w5r12mech_m1_{800,1280}`、`work\w5r12mech_core.out`。原版 `PvZ` = `work\pvz_research\_src\PvZ-Portable\src`（相对 `D:\all\项目\DSH工作区`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 的首通/replay deferral、5-1/5-2、屋顶、音频与 M2 边界段（grep 摘录）；`docs\W5_M2_R101.md` 全文；`W5_M2_R93..R100.md` 的标题/历史结论摘要（R100 见 R11 报告）；`INDEPENDENT_W5_M2_REVIEW1..11_{DATA,MECH,VISUAL}_R141.md` 的逐轮结论摘要（R11 MECH 全文）；`W5_M1_R49..R93.md` 各轮标题与结论摘要。范围：只验 5-2 / 5-1 边界 / R101 近期改动；首通；W5 finished replay 按 W5_SCOPE/R96 deferred；未重扫 pre-4-1 / W4。

## 0. 结论（先给 lead）

**FAIL — 新发现 1 个产品级 FAIL：`W5M2-R12-MECH-01`（低–中；真实 `_Process` 的 Intro→Chooser 交接帧把 Bungee 预览重复推进 1–2 个 100Hz tick，之后整个 chooser 期间相位/动画/高度永久领先原版 1–2 tick）。**

R101 的修复在“已经进入 Interactive chooser 后”的确定性时钟路径上成立：手动 `AdvanceChooserForTest` 连走 230 tick 与逐 tick 源公式完全一致（0 mismatch，见 §2），官方 R93W5M2Probe 双窗 122/0。但官方探针用 `SeekTo`+`SettleChooserForTest` 造出入口 age25/elapsed425，再手动 tick；它没有走真实 `_Process` 从 Intro 滑入到 Chooser 的交接帧。本席新写的真 `_Process` 交接探针在 800×600 与 1280×720-Wide 均复现：在 TimelineTick 4240→4250 的同一帧（约 16–17ms），`BungeeAnimElapsed` 424→427（+3），而 runtime SimClock 该帧只走了 2（800b）/1（1280）个逻辑 100Hz tick。源规则是每 Board update 恰一次 preview update，因此多 1（800b）/多 2（1280）tick。

| 本轮 fresh 检查（HEAD 34c01f6） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 R93W5M2Probe 800×600（fresh Debug build，exit0） | **122 pass / 0 fail**；2779 行；SHA256 `8DC6E55AB4718C207BEC796530BAB44362BC0EECC72F338C15E9E4191D700B91` | `runs\w5r12mech_official_800\run.log:2256`（R101 段从 `:2243` 起）；build `build.log` SHA `2C89286F70A9BA435C07A526BDF2412D6270C6F8C0C1246437745A37691760E4` |
| 官方 R93W5M2Probe 1280×720-Wide（-NoBuild，exit0） | **122 / 0**；2785 行；SHA256 `099FA031ABA78D86E48831FAD71AA28ED73F7D9A1E5ED59CC6DA956523AE772F` | `runs\w5r12mech_official_1280\run.log:2264`（R101 段从 `:2251` 起） |
| 官方 R49W5M1Probe 5-1 边界 800×600 / 1280×720-Wide（-NoBuild，exit0） | 各 **144 / 0**，25 盆等边界保持 | `runs\w5r12mech_m1_800\run.log:2425` SHA `42ADB365EA95B8FAC23FA3C919C98ABF2D6B407904268A1660A469E412E30BCE`；`runs\w5r12mech_m1_1280\run.log:2425` SHA `4E2306A50FD9459AE759AA6E5562B411BA219A4F2B5C37C1544CD928238BEBCF` |
| Core 全量 `dotnet test ... --no-build --nologo`（exit0） | **1960 passed / 0 failed / 0 skipped**；20 s | `work\w5r12mech_core.out:4`；SHA256 `A3EA79E71F70FE9E03303C4187EBA90DA56D64D802178EA312E81E14A8C67CEE` |
| 本席 scratch 确定性 230 tick 源模型 800×600 / 1280×720-Wide（同一 scratch 构建 0 errors / 158 warnings） | 各 **9 pass / 0 fail**：230/230 tick 与字面源公式 bit-exact、alt 0..80、命中/tooltip、CueLog=0 | `runs\w5r12m_800b\run.log:163-168`、`runs\w5r12m_1280\run.log:163-168`（同号）；SUMMARY `:360` |
| **本席 scratch 真 `_Process` Intro→Chooser 交接（新 FAIL 证据）** | 800×600：交接帧 preview +3 vs 逻辑 clock +2 → **多 1 tick**；1280-Wide：preview +3 vs 逻辑 clock +1 → **多 2 tick** | `runs\w5r12m_800b\run.log:329-331,350-353`；`runs\w5r12m_1280\run.log:329-331,350-353` |

**一句话**：R101 让 chooser 的 100Hz 时钟能推进 Bungee 预览（方向正确、手动 tick 逐 tick 全对）；但它没有和仍然活着的 runtime 时钟对齐。滑入期（4000–4250）chooser 时钟已与 runtime 同时消费同一帧 delta 并提前达到 Interactive；在 runtime 走到 4250 并切 Phase 的同一帧，`_Process` 先用该 delta 走 runtime Step（含 1–2 个 preview tick），再用同一 delta 走 chooser 时钟（age +2，每个 chooser tick 又各 tick 一次 preview），共 3 次 preview/16ms 帧（原版 1 次/100Hz update，对应 1–2 次/帧）。

## 1. 新 FAIL — W5M2-R12-MECH-01：真实 `_Process` 交接帧多 tick（R101 漏测路径）

### 1.1 原版规则（本轮重新直读源码）
- `Lawn\Board.cpp:5721-5729,5759-5760,5813`：`Board::Update` 每 100Hz 一次先 `mCutScene->Update()`，再走到 `UpdateGame()`；`:5659-5661` 的 `UpdateGame` 先调用 `UpdateGameObjects()`；`:4981-4995` 对每个未死 `aZombie->Update()`。
- `Lawn\CutScene.cpp:1389-1394,1409-1415`：`mSeedChoosing` 只令 `aCutsceneTimeStop=true`，不阻止 `Board::Update/UpdateGameObjects`。`StartSeedChooser()` 在 `mCutsceneTime == TimeSeedChoserSlideOnEnd + mCrazyDaveTime`（4250）的**本次** Update 里被调用（`:1412-1415`），随后同一次 `Board::Update` 仍会 `UpdateGameObjects`。下一次 Board update 才是下一个 100Hz tick。
- `Lawn\Zombie.cpp:4311-4375`：离场预览 `!IsOnBoard()` → `doUpdate=true`；`:4347-4350` 每 tick `mPhaseCounter--`；`:4366-4368` 对 ZOMBIE_BUNGEE 调 `UpdateZombieBungee()`；`:1389-1396` CUTSCENE 分支 `mAltitude = PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)`，`mPhaseCounter<=0` 时设 200。`PvzpCommon.h:135,139` + `PvzpCommon.cpp:373-384` + `.h:180`：结果 0..80（counter150→0，counter50→80），正数四舍五入。
- 结论：**每个逻辑 100Hz Board update 恰推进一次 preview CUTSCENE clock**（Bungee 的 StateTimer/altitude/anim progress）；不是每帧按实际 delta 多走，也不是 runtime tick 之外再加一套并发时钟。

### 1.2 当前 HEAD 的交接调用链（根因）
- 滑入窗口在 Phase 仍是 Intro 时就开始：`LevelRuntime.cs:827-831` `ChooserSlideOnDue` = Phase Intro && EffectiveCutsceneTick>=4000 && TimelineTick<ChooserEntryTick；`LevelScene.SeedChooser.cs:140-151` `EnsureChooserState()` 此时就 `BeginChooser()`；`:191-193` 设 `_chooserUiPhase=SlidingIn`、`_chooserAgeTicks=0`、`_chooserTickAccumulator=0`。
- `LevelScene.cs:2862-2865`：每帧先 `AdvanceRuntime(delta)`，再 `UpdateChooserClock(delta)`——**两个时钟各自都把同一帧 delta 全额计入**（滑入窗口期内 Chooser 时钟与 runtime 时钟并行跑）。`UpdateChooserClock` 在 `:422-429` 累积 delta 并逐个 `AdvanceChooserTick()`；`AdvanceChooserTick` 在 `:434` 先 `_chooserAgeTicks++`，`:460-464` 到 `SlideTicks` 后把 UI 置 Interactive。
- 因此真实 `_Process` 到 Tick424 时 UI 已可提前是 Interactive（本席 800b/1280 两窗 frame14 都观测到 `tick=424 tl=4240 ui=Interactive phase=Intro age=25/26`）。Intro 期内 `AdvanceChooserTick` 的 `StepChooserPreviewActors()` 因 `LevelRuntime.Advance.cs:32` 的 `Phase != LevelPhase.Chooser` 被挡住，所以滑入期 preview 仍只由 runtime Step 推进（本席实测 frame1..14 每帧 elapsed delta == Tick delta，`introBad=0`）。
- 交接帧：`LevelRuntime.Advance.cs:99` 的 `Bridge.Tick(Tick)` 先 tick 预览；`:118-126` 同一 Step 里 TimelineTick 到 4250 后 `Phase=Chooser` 并 break。**同一帧** `_Process` 随后仍执行 `UpdateChooserClock(delta)`；此时 `_chooserUiPhase` 已是 Interactive，`AdvanceChooserTick` 的 `:440-441` 通过新加的 `StepChooserPreviewActors()`；`StepChooserPreviewActors` 只检查 `Phase==Chooser`（`LevelRuntime.Advance.cs:30-40`），不再知道本帧 runtime 已经 tick 过 preview。该帧 chooser 时钟给出 1–2 个 tick（两窗实测均 +2），每一个都再 `BungeeComponent.TickPreview` 一次（`ActorSimulation.cs:225-232` 新 helper；`BungeeComponent.cs:224-233`）。
- Runtime 时钟在切 Phase 后的同帧剩余 tick 仍被 `SimClock.Advance` 计数（`SimClock.cs:40-45` 每步先 Tick++ 再 onTick），但 `LevelRuntime.Step()` 在 `LevelRuntime.Advance.cs:45-46` 对 Chooser 立即 return——所以“runtime 逻辑 tick 数”可用 `SimClock.Tick` 精确读出，而这些被吞掉的 tick 对应的 preview 已由 chooser 时钟重复给出。根因不是 R101 的 sin 公式，而是 **R101 的 preview tick 没有与同一帧 runtime 时钟去重/对齐**。

### 1.3 新方法：不造入口，跑真实 `_Process` 交接
本席新写仓外 scratch probe `work\w5-m2-review12-mech-r141\scratchproj\src\Dev\W5Review12MechProbe.cs`（SHA256 `D4E62A6C23611B61AC1B544BAAAC42B635259DE47D859E0BF606E8712E5FEFFF`；从 HEAD 原样复制的 scratch 工程，不匹配主仓 production/test）。真实交接段：TimeScale=0 时 fresh 5-2（level42、Unlocks含 FLOWER_POT 的非 finished profile、seed20261277）先 `rt.SeekTo` 到 TimelineTick=3970（tick397、elapsed397、SimClock.Tick=0），然后 TimeScale=1、不调用任何私有 tick/seek，每帧 `await ProcessFrame` 记录 `LevelRuntime.Tick / rt.TimelineTick / rt._clock.Tick / _chooserAgeTicks / _chooserUiPhase / rt.Phase / BungeeAnimElapsed / StateTimer / Altitude`，直到 Phase=Chooser 且其后年龄再 +30。

| 逐帧观测（同一帧列 = 一帧 `_Process` 后的状态） | 800×600 `w5r12m_800b` | 1280×720-Wide `w5r12m_1280` |
| --- | --- | --- |
| frame14（交接前一帧） | ms566：Timeline4240，Runtime.Tick424，SimClock.Tick27，chooserAge26，UI **Interactive**，Phase **Intro**，elapsed424，timer158，alt1 | ms497：Timeline4240，Tick424，ClockTick27，age25，UI Interactive，Phase Intro，elapsed424，timer158，alt1 |
| frame15（第一帧 Phase=Chooser） | ms583：Timeline4250，Tick425，**ClockTick29（+2）**，age28（**+2**），elapsed427（**+3**），timer155，alt0 | ms514：Timeline4250，Tick425，**ClockTick28（+1）**，age27（**+2**），elapsed427（**+3**），timer155，alt0 |
| 同一交接帧：逻辑 100Hz tick 增量（SimClock.Tick） | **+2** → 应 preview +2 | **+1** → 应 preview +1 |
| 同一交接帧：实际 preview 增量（BungeeAnimElapsed） | **+3** | **+3** |
| 交接帧多出的 preview tick | **+1** | **+2** |
| 交接后继续 30 个 chooser tick（真实时间） | age58，elapsed**457**，ClockTick冻结29，timer**125**，alt**12** | age57，elapsed**457**，ClockTick冻结28，timer**125**，alt**12** |
| 按逻辑 100Hz tick 应有的 preview 总数（397+ClockTick@交接+30） | 397+29+30=**456**；对应 timer126/alt11 | 397+28+30=**455**；对应 timer127/alt10 |
| 实际 − 应有 | **+1 tick**（`elapsed 457 vs 456`） | **+2 tick**（`elapsed 457 vs 455`） |

原始证据行（两日志同号，可直接 diff）：
- `runs\w5r12m_800b\run.log:329-331`：`FRAME 14 ms=566 tick=424 tl=4240 clockTick=27 ... age=26 ui=Interactive phase=Intro elapsed=424 timer=158 alt=1` → `FRAME 15 ms=583 tick=425 tl=4250 clockTick=29 ... age=28 ui=Interactive phase=Chooser elapsed=427 timer=155 alt=0` → `FRAME 16 ... clockTick=29 age=29 elapsed=428 timer=154`。
- `runs\w5r12m_1280\run.log:329-331`：`FRAME 14 ms=497 tick=424 tl=4240 clockTick=27 ... age=25 ... elapsed=424` → `FRAME 15 ms=514 tick=425 tl=4250 clockTick=28 ... age=27 ... elapsed=427 timer=155 alt=0`。
- `...800b\run.log:350-353`：`transition ... pre(tick=424 ... age=26 ... elapsed=424 timer=158 alt=1) -> post(tick=425 ... age=28 ... elapsed=427 timer=155 alt=0) dTick=1 dAge=2 dElapsed=3`；`transitionClock preClockTick=27 postClockTick=29 deltaClock=2 dTick=1 dAge=2 dElapsed=3 expectedPreviewIfOnePerLogicalTick=2 actualPreview=3 extraAtTransFrame=1`；`:351` final `elapsed=457 timer=125 alt=12`。
- `...1280\run.log:352`：`preClockTick=27 postClockTick=28 deltaClock=1 dTick=1 dAge=2 dElapsed=3 expectedPreviewIfOnePerLogicalTick=1 actualPreview=3 extraAtTransFrame=2`；`:351` final 同 `elapsed=457 timer=125 alt=12`。
- 对照：`...800b\run.log:354` 断言 `real _Process Intro frames: ... introBad=0 startTick=425 startElapsed=397 ...` —— 交接前每帧 `Δelapsed==ΔTick`（preview 只跟 runtime 走）确实成立；`:355` Phase 变 Chooser 之后每帧 `elapsed delta == chooser age delta`、`Tick` 冻结（`chooserBad=0`）。**恰恰只有交接这一帧同时消费两个时钟**。

### 1.4 影响 / 定级 / 修法方向
- **定级：低–中，产品级（非通关阻断）**。真实首通 5-2（及共用 chooser 的 5-1）在进入选卡的第一帧，Bungee 预览已经比原版多走 1–2 个 100Hz tick；此后整个 chooser 停留期间 StateTimer/Altitude/BungeeAnimProgress/anim_drop 帧永久领先 1–2 tick（30 tick 后实测 `timer125/alt12`，按逻辑时钟应为 `timer126/alt11`@800b 或 `timer127/alt10`@1280；本席未额外枚举高度差）。动态 hit rect/tooltip 的 y 边界将随 alt 偏移约 1–2px；机制冻结/波次未受影响（runtime Tick425/Timeline4250/BattleTick0/ChooserSelected0 全程保持）。FIDELITY_GATES 的精确 100Hz/逐 tick 对齐要求下应打回。
- **不是 R101 的 sin 公式错**：确定性 230 tick 的 alt/timer/progress 全部与字面源公式一致（§2）。错误在真实 `_Process` 交接的时钟对齐/去重。
- **修法方向**：在 `Phase` 进入 Chooser 的帧，不要让 `AdvanceRuntime(delta)` 与 `UpdateChooserClock(delta)` 用同一份 delta 各自给 preview 记账。可从根因对齐两套 100Hz 时钟：进入 Chooser 时把 chooser accumulator 同步到 `_clock.Alpha`（`SimClock.Alpha` 已是 0..1 tick 余量）并且不要在 runtime 刚走完的同一帧再让 chooser tick 触发 preview；或在 `AdvanceChooserTick→StepChooserPreviewActors` 增加“从 Phase 切换后第一帧才算 preview tick”的门闩/按 `_clock.Tick` 的 logical tick 数去重。修后必须补**真实 `_Process` 从 3970→4250→Chooser+30（两窗）** 的回归：交接帧 `BungeeAnimElapsed == 397 + SimClock.Tick`，交接后 30 tick `elapsed==397+ClockTick+30` 且 `timer/alt` 等于逐 tick 源模型；只加 `AdvanceChooserForTest(30)` 不能覆盖该帧。
- **为何官方 R101 检查仍全绿**：`src\Dev\R93W5M2Probe.cs:111-115` 的 `AdvanceIntroToChooser` 只做 `SeekTo` 循环（同步 Step，无真实 `_Process` 并发滑入）再 `EnsureChooserState`+`SettleChooserForTest`，得到 age25/elapsed425 的人工入口；之后才 `Engine.TimeScale=1` 只测 chooser 内部 wall time。它没有测过“runtime 最后一帧 + chooser 第一帧共用 delta”的交接，因此 §1 可与其 122/0 同时成立。本席的确定性 230 tick 检查同样全绿（因为它也从人工入口手动 tick）。

## 2. R101 修复本身的本轮 fresh 复验（这些局部是绿的，不能抵消 §1）

本席 scratch 确定性段（800b & 1280 同值）：fresh 5-2 seed20261277，`SeekTo` 到 4250 后 Ensure/Settle，入口 `Phase=Chooser/Interactive age25 tick425 timeline4250 battle0 Bungee(950,50) timer157 alt1 progress0.333328813 elapsed425`，11 previews，camera 380/247；逐 tick 调用 `AdvanceChooserForTest(1)` 共 230 次，每 tick 与独立字面源模型比较：
- **timer/altitude**：230/230 全等，**0 mismatch**；`altMin=0, altMax=80`，`alt>40` 共 99 tick；0→200 回卷、220 tick 后回到 `timer127 alt10`（`runs\w5r12m_800b\run.log:163-164,168`，wide 同号同值）。
- **animation**：`BungeeAnimProgress` 每 tick 与 `AdvanceLoopAnim(DropRate24, DropFrames9)` 的 float-bit 模型全等；`BungeeAnimElapsed` 每 tick +1；230 tick 后 `progress=0.466659665 elapsed=655 age=255`（`:163-164`）。
- **只推进预览**：`rt.Tick=425/rt.TimelineTick=4250/rt.BattleTick=0/ChooserSelected=0/Phase=Chooser` 不变；其余 10 个非 Bungee preview 的 X/Y/StateTimer/Altitude 全等；`rt.Audio.CueLog.Count` 入口→230 tick 后仍为 0（`:165`）。
- **动态 hit/tooltip**：tick30（alt10）`world(940,65)=BUNGEE_ZOMBIE`、`world(1025,160)=null`；真实 pointer hover `(940,65)` → Bungee tooltip 锚点 `(560/693,50,100×27)`，`(1025,160)` → 空 rect（`:166-167`）。高 alt（首次 alt>=70）真实 hit/hover：`world(940,50)` hit Bungee + 特殊 tooltip，`world(1025,160)` 空（`:168`）。800 与 1280 仅 tooltip x 560/693 不同。
- **官方探针**：R93W5M2Probe 800 122/0、1280-Wide 122/0（见 §0 表及 `run.log:2256/2264`），含 R101 新增 11 项：入口基线、30 tick 后 timer127/alt10/progress、动态 rect top62 bottomExclusive156、hit/tooltip、真实 `Engine.TimeScale=1` 达到 alt72、runtime Tick425 不变、alt>70 动态 rect 与 hover。R49W5M1Probe 5-1 边界双窗 144/0；Core 1960/0；官方 runner 的 Debug build exit0（800 首跑含 build）；scratch build 0 errors / 158 warnings（`work\w5-m2-review12-mech-r141\scratch-build.log` SHA256 `E3CE3DE49D1995044A46E731F410A60E288BB891F12C1D852EFCBA4DDAC11C75`）。

## 3. 机制 / 音频面
- **音频**：R101 diff 不改任何音频调用；新增 preview tick 路径 `StepPreviewClock→TickPreview` 只写 actor 状态，不调 PlayFoley/PlaySample/PlayMusic，也不抽 RNG。本轮 scratch 230 个 chooser tick + 真实交接全程 `Audio.CueLog.Count` 保持 0（`runs\w5r12m_800b\run.log:165` 等），未引入 chooser/preview 新 cue。官方 R96–R98 既有 Audio 检查（tap/gravebutton/静默键盘等）在双窗 fresh 122/0 中保持。runner 全部 `--mute`，本席未做听感/录波；**本轮无新音频 FAIL，但不对全音频矩阵作 PASS 宣称**。
- **其它**：本轮未发现其它新的产品级 FAIL；确定性与官方全链在 §2 列出的范围内通过。

## 4. 诚实边界 / 未做（不计 PASS）
- 本席只写仓外 scratch 与主仓新增本报告（`docs\INDEPENDENT_W5_M2_REVIEW12_MECH_R141.md`）；未改 production/test/data、未 commit。报告落盘前 `git status --short` 仅本文件未跟踪。
- 未重扫 4-1 之前或 W4 旧全量；未 fresh 跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（不是本轮机制席范围；未拿作者数字冒充 fresh）。未跑 CN/HD/1920/全屏；未自然手打 20 波；未验证 W5 finished replay（按 W5_SCOPE/R96 deferred）；未动态验证 5-3..5-10。
- scratch 探针的 9 条 `Check` 均 PASS、exit0，但**这 9 条没有把交接帧不变量写成 Check**（本席按 lead 要求收束，未再改 probe 重跑）；新 FAIL 是由 `FRAME` 原始读数与逻辑时钟算术直接给出，并非“探针 Check 失败”。反过来 scratch 9/0 也不能当 PASS。
- 探索首跑 `runs\w5r12m_800`（未插测 `SimClock.Tick`）有两条本席笔误的自检阈值（`over40>100` 实际99；与结束态比较）导致 exit1，已由最终 `w5r12m_800b` 更正；该首跑仅作重复模式参考，**不作 PASS/FAIL 证据**。最终引用为 `w5r12m_800b` 与 `w5r12m_1280`。

## 5. 复现 / 证据索引

```powershell
# 官方双窗 R93（locale-neutral 副本；原 runner -Locale en 会覆盖 probe CN 段属历史 OBS），5-1 R49
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r12mech.ps1 -Tag w5r12mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r12mech.ps1 -Tag w5r12mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r12mech.ps1 -Tag w5r12mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r12mech.ps1 -Tag w5r12mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
# 本席 scratch（工程=work\w5-m2-review12-mech-r141\scratchproj，runner SHA F27C898E...），先 dotnet build PVZGodotZP.csproj -c Debug --nologo
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review12-mech-r141\run-scratch12.ps1 -Tag w5r12m_800b -Res 800x600 -TimeoutSec 180
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review12-mech-r141\run-scratch12.ps1 -Tag w5r12m_1280 -Res 1280x720 -Wide -TimeoutSec 180
```

**关键文件 SHA256**（相对 `D:\all\项目\DSH工作区`）：
- `runs\w5r12m_800b\run.log`（464 行）`DB9527DE9616C7FA25C8D824AFB2AF37A0878D4BB21BD9B2550BE0F245A6BCD6`；`runs\w5r12m_1280\run.log`（464 行）`03457BEB71DA999FAD6CD45F6D2EF702648B2B5CCA1B2A236F2B4F9BD156C101`。
- `work\w5-m2-review12-mech-r141\scratchproj\src\Dev\W5Review12MechProbe.cs` `D4E62A6C23611B61AC1B544BAAAC42B635259DE47D859E0BF606E8712E5FEFFF`；runner `work\w5-m2-review12-mech-r141\run-scratch12.ps1` `F27C898E89776937CEBC996579D6A91B74885BD710D83418D25A633BA121B29B`；`work\r142-chooser-rerun-r12mech.ps1`（由 `r142-chooser-rerun-r8mech.ps1` 原样复制、仅去 `--locale/--lang` 同前）`B3A815B805E3AD467AF361CFD026472001B925FE6A75C0A102F760B338E84439`；scratch build `E3CE3DE49D1995044A46E731F410A60E288BB891F12C1D852EFCBA4DDAC11C75`；Core out `A3EA79E71F70FE9E03303C4187EBA90DA56D64D802178EA312E81E14A8C67CEE`。
- 官方：`runs\w5r12mech_official_800\run.log` `8DC6E55A...DB0B91`；`...\w5r12mech_official_1280\run.log` `099FA031...3AE772F`；`...\w5r12mech_m1_800\run.log` `42ADB365...E30BCE`；`...\w5r12mech_m1_1280\run.log` `4E2306A5...8BEBCF`。完整值见 §0 表。

**最终判定：W5-M2 第十二轮机制 / 音频席，审定 HEAD `34c01f6`，首通范围：FAIL — 新 FAIL=1（`W5M2-R12-MECH-01`，真实 `_Process` Intro→Chooser 交接帧 Bungee 预览多 tick：800×600 +1、1280×720-Wide +2；确定性路径 230 tick 0 mismatch、官方双窗 122/0、R49 双窗 144/0、Core 1960/0 均绿，不能抵消交接帧缺陷）。未改 production/test、未 commit；仓内只新增本文件。**
