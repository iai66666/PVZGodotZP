# W5-M2 第十三轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review13-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review13`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`86b75bf22076f6959ac46ecc28dbbd629300216b`（`86b75bf`，R102 交接单钟修）。开工 `git status --short` 为空；本席未改 production/test、未 commit；只新增本文件。
> 仓外证据根 `D:\all\项目\DSH工作区`；原版 `PvZ` = `work\pvz_research\_src\PvZ-Portable\src`。scratch=`work\w5-m2-review13-mech-r141`（scratchproj 的 src 非 obj/bin .cs 与 HEAD 全量 SHA256 比对一致，仅多探针 `src\Dev\W5Review13MechProbe.cs`）。
> 已读：`docs\FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` §0–§2（首通/replay deferral、逐关表、屋顶预览/位置、5-1/5-2 行）；`W5_M2_R93..R102.md` 首部/结论与 R101/R102 全文；`INDEPENDENT_W5_M2_REVIEW1..12_{DATA,MECH,VISUAL}` 逐轮结论（REVIEW12 MECH/DATA 全文）；`W5_M1_R49..R93` 各轮标题/结论摘要。原版直读：`Board.cpp:5721-5729,5760-5817,5659-5661,4981-4995`；`Zombie.cpp:1389-1396,4311-4375`；`CutScene.cpp:1389-1415`；`SeedChooserScreen.cpp:514`。范围：只验 5-2 / 5-1 边界 / R102 近期改动；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred；未重扫 pre-4-1/W4 旧全量。

## 0. 结论（先给 lead）

**FAIL — 新发现 1 个产品级 FAIL：`W5M2-R13-MECH-01`（中；5-2 首通自然 `_Process` 实跑：chooser 的独立 UI 钟在 runtime 还没到 4250/Phase Intro 时就先滑到 Interactive；下一帧若 runtime 只走到 4240，`UpdateChooserClock` 的 “runtime-left-chooser” 安全分支把它误判成已离场 → `_chooserUiPhase = SlidingOut` → chooser 滑出并关闭（age=50）→ 重新 BeginChooser 再滑入 → 约 47 tick 后才再次 Interactive。期间选卡输入被 `Phase==Chooser && IsChooserInteractive` 门拒绝；无任何输入/Confirm/ESC 参与，首通 800×600 实窗复现）。**

**R102 的“交接单钟”修复在已验范围内成立（不抵消 §1）**：官方 R93W5M2Probe 双窗各 **126/0**（含 4 条 R102 新检查：800 交接 pre clock26→post28，elapsed 423→425；1280 pre 27→post29，elapsed 424→426；均 dElapsed==dClock，无 R12 的 +1/+2）；R49 5-1 边界双窗各 144/0；Core **1960/0**；本席独立 scratch 自然 `_Process`（SeekTo3970 后 TimeScale=1）800/1280 交接/chooser+30 **invariant 0 bad**；并将同一单钟验证延伸到 `ConfirmChooser → LawnLay → ReadySetPlant → Battle` 全链、换首通 seed 20261310、`OpenChooserStore` 冻结/恢复、以及从 AddChild 第 0 帧起不 SeekTo 的全自然 Intro→Chooser（1280c 16/0）。预览本身在 §1 的错误周期中仍 `elapsed==397+SimClock.Tick`（invariantBad=0），说明 R102 修的方向正确；§1 是另一处既有 UI 钟相位差的真实后果（R12 已观测到 `ui=Interactive phase=Intro` 的瞬间，当时未命中安全分支）。

| 本轮 fresh 检查（HEAD 86b75bf） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 R93W5M2Probe 800×600（fresh build；exit0） | **126 pass / 0 fail**；24 PNG；2977 行；SHA256 `320F547C46AD13C5C05938DFD05FE84BF38A6552FDE442C3D52FA0991EE147C8` | `runs\w5r13mech_official_800\run.log`；R102 段 `:2325,2401-2403`；SUMMARY `:2406`；build `build.log` SHA `CFC5197B…5977B7` 0 warning/0 error |
| 官方 R93W5M2Probe 1280×720-Wide（-NoBuild；exit0） | **126 / 0**；24 PNG；2975 行；SHA `AB8C3866435D505592A2C8F991EBCBF071396856C229979E9D6D232673E8B5D3` | `runs\w5r13mech_official_1280\run.log`；R102 段 `:2333,2409-2411`；SUMMARY `:2414` |
| 官方 R49W5M1Probe 5-1 边界 800×600 / 1280×720-Wide（-NoBuild；exit0） | 各 **144 / 0**（37 PNG） | `runs\w5r13mech_m1_800\run.log` SHA `74F3B3ED…E3DFD`；`…m1_1280\run.log` SHA `546F9742…CDCF01`（各 3091 行） |
| Core 全量 `dotnet test … --no-build --nologo`（exit0） | **1960 passed / 0 failed / 0 skipped**；15 s | `work\w5r13mech_core.out:4` SHA `D72FE799…0D8B2` |
| scratch 自然墙钟 800×600 / 1280-Wide（v1，13 检查；交接→chooser+30+confirm-chain 等） | 各 **13 / 0** | `runs\w5r13m_800\run.log`（1265 行 SHA `6D90E9B4…23AEA`）；`runs\w5r13m_1280\run.log`（1274 行 `7956C784…5FB8`） |
| scratch 1280-Wide 最终版（16 检查：加 natural-from-zero） | **16 / 0** | `runs\w5r13m_1280c\run.log`（1488 行 SHA `A6C69B54…06623`） |
| **scratch 800×600 最终版（16 检查）— 新 FAIL 命中** | **15 pass / 1 fail**：唯一 fail=交接检查要求 `ui=Interactive`，实际 `ui=SlidingOut`（§1） | `runs\w5r13m_800c\run.log`（1515 行 SHA `C08C7A66…13EA5`）；`:179-182,194-196,210,231-232,1264` |
| scratch 800b（探针自误，非产品） | 15/1：唯一 fail 是本席把 elapsed0 的 StateTimer 误设 200；实际 182/alt19 与 SourceAlt(182)=19 自洽，已改；其余全绿 | `runs\w5r13m_800b\run.log`（1481 行 SHA `37B02136…3ECA3`）；**不引用为产品 FAIL** |

**一句话**：R102 把 Bungee 预览的 100Hz 单钟交接修对了（交接帧不再多 tick、chooser 期间/确认后/Store 冻结全链单钟守恒）；但 5-2 首通自然墙钟在某一帧序下会触发 chooser UI 的 premature SlidingOut/关闭/重开（`W5M2-R13-MECH-01`，800×600 实窗），本轮因此不能判 PASS。

## 1. 新 FAIL `W5M2-R13-MECH-01` — chooser UI 先到 Interactive 触发误判 SlidingOut，面板滑出→关闭→重开

### 1.1 实窗证据（自然 `_Process`，w5r13m_800c，800×600，首通 5-2 seed 20261277，未发任何输入）

自然段方法：fresh 5-2（非 finished、Unlocks 34 项、Level42、seed20261277）在 `TimeScale=0` 下 AddChild，`rt.SeekTo` 到 TimelineTick=3970、Tick397、SimClock.Tick0、BungeeAnimElapsed397；随后 `Engine.TimeScale=1.0; GetTree().Paused=false`，只 `await ProcessFrame`，不调用 SeekTo/Step/AdvanceChooserForTest/Settle。`runs\w5r13m_800c\run.log` 逐帧（全 62 帧）原文节选：

| FRAME | ms | tick | tl | clockTick | age | ui | phase | elapsed | timer | alt |
| --- | ---: | ---: | ---: | ---: | ---: | --- | --- | ---: | ---: | ---: |
| 010 (`:179`) | 984 | 420 | 4200 | 23 | 23 | SlidingIn | Intro | 420 | 162 | 3 |
| 011 (`:180`) | 1001 | 422 | 4220 | 25 | 25 | **Interactive** | **Intro** | 422 | 160 | 2 |
| 012 (`:181`) | 1018 | 424 | 4240 | 27 | 27 | **SlidingOut** | Intro | 424 | 158 | 1 |
| 013 (`:182`) | 1034 | 425 | 4250 | 28 | 28 | **SlidingOut** | **Chooser** | 425 | 157 | 1 |
| 025 (`:194`) | 1234 | 425 | 4250 | 48 | 48 | SlidingOut | Chooser | 445 | 137 | 3 |
| 026 (`:195`) | 1251 | 425 | 4250 | 50 | 50 | **None** | Chooser | 447 | 135 | 4 |
| 027 (`:196`) | 1268 | 425 | 4250 | 52 | **1** | **SlidingIn** | Chooser | 449 | 133 | 6 |
| 041 (`:210`) | 1501 | 425 | 4250 | 75 | 25 | Interactive | Chooser | 472 | 110 | 28 |

同一日志的引擎事件行（原文）：
- `:91`：`LEVEL chooser UI open pool=34 … slideTicks=25 phase=Intro timeline=4020 …`（第一帧 3970→4020，+5 tick，chooser UI 的 `_chooserTickAccumulator` 同帧拿到整帧 delta → age=5，比 timeline 4000→4020 的 2 tick 多 3 tick）
- `:160`：`LEVEL chooser UI ready age=25 seeds=34 required=6`（此刻 tick422/timeline4220/phase Intro，见 FRAME 011）
- `:161`：`LEVEL phase=Chooser tick=425 timeline=4250 battle=0 reason=cutscene checkpoint -> chooser wait`
- `:162`：`LEVEL chooser UI closed age=50 phase=Chooser` **（无 "chooser confirmed" 日志；不是玩家确认）**
- `:163-166`：重新 LoadLastPicks / PROFILE
- `:167`：`LEVEL chooser UI open pool=34 required=6 … phase=Chooser timeline=4250 …` **（第二次 BeginChooser，age 归零重来）**
- `:168`：`LEVEL chooser UI ready age=25 seeds=34 required=6`

**时间/影响**：从 Phase 首次到 Chooser（FRAME 013，ms1034）到再次 Interactive（FRAME 041，ms1501）约 **0.467 s / 47 clock tick**（clock 28→75）期间 `IsChooserInteractive` 为 false（SlidingOut→None→SlidingIn）。即玩家看到面板“滑入完立刻滑出、消失、再滑入”；这段时间所有选卡点击/键盘被 `Phase==Chooser && IsChooserInteractive` 门拒绝（`LevelScene.SeedChooser.cs:947,956,968,969`；Store `SeedChooser.Store.cs:60-62`）；`BeginChooser` 的 `ResetChooserUi` 清空选择/重建 34 卡（本例尚未选卡；若之前有瞬间输入也被清掉）。之后自动恢复，能继续 `ConfirmChooser` 到 Battle（同一 800c 日志 `:556` chain 全绿；所以非阻断，定中）。

### 1.2 根因（HEAD 86b75bf 代码）

1. `src\Level\LevelScene.SeedChooser.cs:140-151` `EnsureChooserState`：`Phase==Intro && ChooserSlideOnDue` 时 `BeginChooser()`，在**`UpdateChooserClock` 的 Advance 之后**发生；`:422-429` 接着 `_chooserTickAccumulator += delta` 把**整帧** delta 都算进 chooser age。帧边界跨越 timeline 4000 时，本帧 4000 之前那部分 tick 也被计入 UI age → UI 钟最多领先 runtime ~1 帧的 tick（本例 3 tick）。
2. 于是 UI 可先到 `_chooserAgeTicks==25 → _chooserUiPhase=Interactive`（FRAME 011：tick422/timeline4220/phase Intro）。原版只有 Board::Update 的 100Hz 同拍（`Board.cpp:5721-5729` + `SeedChooserScreen::Update`），不存在 UI 先于 4250 到位的状态。
3. `LevelScene.SeedChooser.cs:410-418`：
   `if (_chooserUiPhase == ChooserUiPhase.Interactive && _runtime.Phase != LevelPhase.Chooser) { AbortChooserReselect("runtime-left-chooser"); _chooserUiPhase = ChooserUiPhase.SlidingOut; _chooserCloseStartTick = _chooserAgeTicks; ... }`
   这个“安全”分支把 `Phase != Chooser` 当作 runtime 已离开 chooser；但在 **Phase 仍 Intro** 时也会成立。FRAME 012：Advance 只走到 tick424/timeline4240（还没到 4250），随后 `UpdateChooserClock` 开头命中该分支 → 把刚 Interactive 的 chooser 打成 SlidingOut（无确认、无输入）。
4. `:456-467`：SlidingOut 从 `_chooserCloseStartTick` 起 25 tick 后 `_chooserUiPhase=None`（FRAME 026 age50）。下一 `_Process` 的 `EnsureChooserState` 见 `_chooserUiPhase==None && Phase==Chooser` → 再次 `BeginChooser()`（FRAME 027 age1 SlidingIn；`:167` 日志第二次 UI open）。25 tick 后再 Interactive（FRAME 041）。

**触发条件**：UI 到 age25 的 tick 早于 runtime 到 4250 至少 1 帧，且这期间有 frame 只推进到 tick≤424（还没到 4250）。本例第一帧 50ms→5 tick（3970→4020）造成 UI 领先 3 tick：age25 在 tick422；下一帧只到 4240 → 命中。若跨越帧正好落在 tick400（UI 领先 1 tick，age25 在 tick424）或下一帧直接到 4250，则安全分支不命中 —— 这也解释为何 800/800b/1280/1280c 的同路径自然跑（各 13/0 或 16/0）没触发、**同代码同一 session 的 natural-from-zero 也 16/0**；这是 frame timing / hitch 敏感的间歇产品缺陷（普通 60fps 抖动或卡顿即可遇到；本席 800c 自然跑直接命中）。**不是 R102 diff 新引入**（R12 已记录过 `ui=Interactive phase=Intro` 的瞬间，但未触发安全分支，也未报）；R102 只把 preview 时钟换成 runtime SimClock，**没有**把 chooser UI 的独立 `_chooserTickAccumulator` 对齐（R12 §1.4 提过“把 chooser UI 也从该同一 tick 分频”未做）。

### 1.3 定级 / 修法方向（未实施）

- **定级：中（产品级、可见/交互错；非阻断）**。首通 5-2 可达；面板在第一次真正可用前被强制滑出/关闭并重开，约 47 tick 不可操作，selection 被重置；而后自动恢复并可通过（800c 同一场景 Confirm→LawnLay→ReadySetPlant→Battle 全绿）。5-1 共用同一 chooser 时序代码（未另做自然实窗，仅官方边界 144/0）。
- **修法方向**：① 将 chooser UI age 与 runtime 单一 `SimClock` 对齐：例如在 `ChooserSlideOnDue` 触发 BeginChooser 时不要给 `_chooserTickAccumulator` 加整帧 delta（只从下个逻辑 tick 起算），或直接以 `_clock.Tick` 的 logical tick 驱动 `AdvanceChooserTick`；② `:412` 的安全分支只在真的“确认/离场”证据下触发（如 `_chooserConfirmed` 或 runtime Phase 已到 LawnLay 之后），不要在 Intro 里凭 `Phase != Chooser` 误伤；③ 回归：自然墙钟需覆盖帧率/hitch 扰动（如 w5r13m_800c 的 5-tick 跨 4000 帧后 10ms 帧序），断言 Phase 到 Chooser 起 UI 一直 Interactive、不得出现 SlidingOut/None/BeginChooser 第二次；只加 60fps 稳定自然跑会漏。
- 这不是 R102 单钟预览失败：800c 的 `invariantBad=0`（全部 62 帧 `elapsed==397+SimClock.Tick`）、`chooserStateBad=0`（Tick425/Timeline4250/Battle0 保持）、`cueBad=0`；R102 预览修复本身在本轮所有已跑路径均成立（§2）。

## 2. R102 修复本轮 fresh 复验（这些局部全绿，不能抵消 §1）

- **官方 R102 段**（新 4 项 ×2 窗全 PASS，见 §0 表）：800 `:2401` pre(tick423,tl4230,clock26,age24,elapsed423) → post(tick425,tl4250,clock28,age26,elapsed425,timer157,alt1) dClock=2 dElapsed=2；`:2402` chooser+30 final clock59 age58 elapsed456 timer126 alt11（expected 456）；1280 `:2409` pre(tick424,clock27,elapsed424) → post(tick425,clock29,age27,elapsed426,timer156,alt1) dClock2 dElapsed2；`:2410` final clock60 age59 elapsed457 timer125 alt12。
- **本席独立自然 `_Process`（800, w5r13m_800）**：3970 起点 tick397/tl3970/clock0/elapsed397/timer185/alt22；交接 pre tick423(clock26,age24,SlidingIn) → post tick425(clock28,age26,Interactive,Chooser) elapsed423→425（dClock2=dElapsed2）；全程 34 帧 `elapsed==397+SimClock.Tick` invariantBad=0、introBad=0、cueBad=0；到 age+30 final age56 clock58 elapsed455 timer127 alt10 progress.133328423，与独立字面源模型从 397 步进 58 tick **bit-exact**（modelOk True）；同期 rt.Tick425/Timeline4250/BattleTick0/ChooserSelected0 不变。1280（w5r13m_1280）同：交接 pre tick424 clock27 elapsed424 → post tick425 clock28 age26 elapsed425（d1/1）；final elapsed455 timer127 alt10。1280c 同 16/0。
- **全链 Confirm→resume→Battle**（800 `:556` / 1280c `:524`，800c 亦绿）：`ConfirmChooser(AllChooserPool())` 后 Phase LawnLay→ReadySetPlant→Battle；`postFrames` 262、`firstBattle` 247（800/1280c）内每一帧（Battle 前）预览仍在且 `elapsed==397+SimClock.Tick`（postInvariantBad=0/previewActive true），`rt.Tick-tickAtConfirm == clock-clockAtConfirm` 且 `Timeline-timelineAtConfirm==10*ΔTick`（postTickBad=0/timelineBad=0）→ 没有跳/重；进入 Battle 后 preview 从 ActivePreviewActors 移除（previewGoneBad=0）、BattleTick 与 Tick 1:1（battleTickBad=0）。800 样本：preBattle tick837/tl8370/clock470/elapsed867/battle0 → 首 Battle 样本 tick839/tl8380/clock472/elapsed868/battle2（移除帧 clock+2、preview 只 +1 属移除发生在该步 Bridge.Tick 后；移除前一帧仍等式精确）；final tick868/clock501/BattleTick31 等（1280c final tick867/clock500/BattleTick30）。
- **换首通 seed 20261310（alt78）**：800 交接 pre tick424(clock27,age25,elapsed424) → post tick425(clock29,age27,elapsed426,timer60,alt78) d2/2；final age57 clock59 elapsed456 timer30 alt72 modelOk；1280c 交接 pre tick424 clock27 elapsed424 → post tick425 clock28 age27 elapsed425 timer61 alt78 d1/1；final age57 clock58 elapsed455 timer31 alt73。均 invariantBad=0。
- **R102 新 store gate**（800 `:756` / 1280c；两窗）：自然进入 chooser 后 `OpenChooserStore()` 成功，打开后 31 个真实帧（TimeScale=1）`ClockTick/elapsed/age/timer` 全不变（800 before=opened=held: clock37 age35/36, elapsed434, timer148, ui Interactive；1280c clock37 age35, elapsed434）；`CloseStore()` 后 isOpen=false，clock→∞ age↑（800 closed clock42 age40 elapsed439；after clock125 age123 elapsed522 timer60 alt78 progress.919994295 modelOk）；恢复每帧 `elapsed==397+SimClock.Tick`，无跳/重（after.clock−closed.clock==after.elapsed−closed.elapsed；after.Tick425/Timeline4250/Battle0）。
- **手动 `AdvanceChooserForTest` 路径**（800/1280c 同值）：SeekTo4250+EnsureChooserState+SettleChooserForTest → age25/Interactive/tick425/tl4250/clock0/elapsed425/timer157/alt1/progress.333328813；连走 230 tick：与字面源模型 timer/alt/progress bits 0 mismatch，elapsed655、timer127、alt10、progress.466659665、age255、altMin0/altMax80/over40=99；rt.Tick425/Timeline4250/Battle0 不变；SimClock.Tick 仍 0（手动不推 runtime 钟）。R102 的 helper 保留手动确定性。
- **natural-from-zero**（无 SeekTo；1280c `:1083,1238` 16/0；800c zero 段 `:1109-1111` pass）：从 AddChild 第 0 帧起 TimeScale=1：Intro 每帧 `elapsed==clock.Tick==rt.Tick`，交接 pre tick423/tl4230/elapsed423 → post tick425/tl4250/clock425/elapsed425（d2/2；1280c pre age25 Interactive Intro → post age26 Interactive Chooser），invariantBad=0；chooser+30 final elapsed455 timer127 alt10 == 源模型（455 tick）。换 1280c 16/0；800c 的 zero 段也 pass（同进程稍后另一场景没触发 §1）。
- **scratch build**：0 errors / 156 warnings（当前 `scratch-build.log` 323 行 SHA C1CB6EC9…92C6）；scratchproj 的 .cs（排除 bin/obj）与 HEAD 全量 hash 一致（除新增探针）。

## 3. 音频面

- R102 的改动不新增任何音频调用：新路径 `StepChooserPreviewActors→ActorSimulation.StepPreviewClock→BungeeComponent.TickPreview` 只写 StateTimer/BungeeAnimElapsed/Progress/Altitude（`BungeeComponent.cs:224-233`），无 PlayFoley/PlaySample/PlayMusic、无 RNG。
- 自然 chooser 段（800/1280c/800c）：`rt.Audio.CueLog.Count` 从交接前到 chooser+30 一直不变（cueBad=0）；800c 的 SlidingOut/关闭/重开周期内 cues 仍 0（`:231` cueBad=0）。官方 126 项含 R96–R98 既有音频断言（警告出现静默、Dave-locked buzzer、pointer down gravebutton、键盘静默）双窗全 PASS。
- 本席 runner 全部 `--mute`，未做听感/录波；未凭 CueLog=0 宣称全音频矩阵；**本轮无新音频 FAIL**。§1 不是音频问题。

## 4. 诚实边界 / 未做（不计 PASS）

- 本席只写仓外 scratch 与主仓新增本报告；未改 production/test/data、未 commit。开工 clean；落盘时 `git status --short` 另有并行席 `INDEPENDENT_W5_M2_REVIEW13_DATA_R141.md`、`…VISUAL_R141.md` 两份未跟踪报告（非本席改动/未读改），本席仅新增 MECH 文件。
- 未重扫 4-1 前或 W4 旧全量；未 fresh 跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（非本轮机制席必须；不引用作者数字冒充实跑）。未跑 CN/HD/1920/全屏；未自然手打 20 波；未验 5-3..5-10；W5 finished-adventure replay 按 W5_SCOPE/R96 deferred 未重开；5-1 只做官方边界双窗 144/0 与代码共用路径判断，未做 5-1 自然墙钟（未宣称）。
- **探针自误与未跑**：`w5r13m_800b` 唯一 FAIL 为本席把 elapsed0 的 StateTimer 误断言为 200（实际 5-2 预览此刻为 182/alt19，与 SourceAlt 自洽）；已改断言后 1280c/800c 的 setup 均 PASS，不引用 800b 作产品 FAIL。`w5r13m_800c` exit1 是 §1 的真实产品 FAIL 断言（交接要求 UI Interactive，而实际 SlidingOut），不是探针错。`w5r13m_800/1280`（13/0）是未含 natural-from-zero/early 前的中间版；最终版 = `w5r13m_800c/1280c`。
- 在 lead 收束令后，本席在探针源里追加了 **未执行** 的确定性 delta 回放方法 `EarlyInteractiveRepro`（用 `scene._Process(0.05)→17×0.01→0.04→0.01` 手工帧序意图复现 §1），已随 scratch 重新编译通过（0 errors），但 **未运行、无日志，不作为证据**（§1 证据全为自然 `_Process` 800c 实跑）。当前 `W5Review13MechProbe.cs` 的 SHA 与 800c/1280c 运行时版本差该未跑方法；报告不把该方法的预期写成已验结果。

## 5. 复现 / 证据索引

```powershell
# 官方（locale-neutral 副本 r8mech 与 R11/R12 mech 同：只是比任务 runner 少 --locale/--lang，避免 R93 内 CN 段被 en 覆盖的历史 OBS）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r13mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r13mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r13mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r13mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
Set-Location D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo

# 本席 scratch（工程 = work\w5-m2-review13-mech-r141\scratchproj，先 dotnet build PVZGodotZP.csproj -c Debug --nologo）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review13-mech-r141\run-scratch13.ps1 -Tag w5r13m_800c -Res 800x600 -TimeoutSec 300    # 15/1, §1
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review13-mech-r141\run-scratch13.ps1 -Tag w5r13m_1280c -Res 1280x720 -Wide -TimeoutSec 300  # 16/0
```

**关键文件 SHA256（相对 `D:\all\项目\DSH工作区`）**
- 官方：`runs\w5r13mech_official_800\run.log` 320F547C46AD13C5C05938DFD05FE84BF38A6552FDE442C3D52FA0991EE147C8（2977 行/443444 B）；`…official_1280\run.log` AB8C3866435D505592A2C8F991EBCBF071396856C229979E9D6D232673E8B5D3（2975 行/442951 B）；`…m1_800\run.log` 74F3B3ED4C9EE46135A7675A53EB7942016620304639EA420CD06D1B057E3DFD（3091 行）；`…m1_1280\run.log` 546F97426027F03050BE00C5D763142BE2A7A57689754FC128F35FA258CDCF01（3091 行）；`…official_800\build.log` CFC5197B1BEFAF5558D74606765968B54B0F2DB3EF280DC28B396113459577B7（84 B，0 warning/0 error）。
- 本席：`runs\w5r13m_800c\run.log` C08C7A66162068B2FBBA3FDA94BC7CA2616D6CE0547D07418C60A55E3D313EA5（1515 行/272967 B）；`…1280c\run.log` A6C69B54A13E208FBE97F008945DFF6D0B8EAD94559BB01E0BFD4D6A0F306623（1488 行/267331 B）；`…800\run.log` 6D90E9B4FE275E7A13DE63E5E59E6BB1A7338ADA95031F2BCBFEF7B5C1123AEA；`…1280\run.log` 7956C78458218FAE0800FEE4D99ED66C878948941552060478AA9B2D6A4B5FB8；`…800b\run.log` 37B021362ACC2388E1856862D32F99FDDF639BB4C950E8A1F6D0784D3443ECA3；`work\w5r13mech_core.out` D72FE799970AED2E755428B2D3BC16DAD3E06A9804D1F015A754E21D0EC2D8B2。
- 探针/runner（**当前**文件；含 lead 收束后追加但未执行的 EarlyInteractiveRepro）：`work\w5-m2-review13-mech-r141\W5Review13MechProbe.cs` 85AC43B11F77BD511C9B558DCE08204D35888F113EEA4141EA70FAD846FC6897（602 行/42891 B）；`…W5Review13MechProbe.tscn` BB2875481F8F33868A525A9EBD805F3FEB6406F57F9D1948F3ADC1D96FE82843；`…run-scratch13.ps1` 9CE8FF5B749E8C693ED4DE9DBF05FB3B3CB6B44E020A5330FFFC156260F7F8BF；`…scratch-build.log` C1CB6EC99A9198A0F5C9E0E95B0D17E54D4329BA58344F7A3B27AD5B7D2A92C6。
- 主仓锚（HEAD 86b75bf）：`src\Level\LevelScene.SeedChooser.cs:140-151`（EnsureChooserState/BeginChooser 触发），`:163-204`（BeginChooser/Reset），`:403-430`（`_chooserTickAccumulator += delta` 整帧），`:410-418`（Interactive && Phase!=Chooser 安全分支→SlidingOut），`:456-467`（SlidingOut→None），`:474-487`（AdvanceChooserForTest）；`src\Level\LevelScene.cs:2862-2865`（每帧先 AdvanceRuntime 再 UpdateChooserClock）；`src\Level\LevelRuntime.Advance.cs:15-57`（R102 单钟/Chooser preview-only）；`src\Core\SimClock.cs:29-59`；`src\Actors\BungeeComponent.cs:224-233`。

**最终判定：W5-M2 第十三轮机制 / 音频席，审定 HEAD `86b75bf`，首通范围：FAIL — 新 FAIL=1（`W5M2-R13-MECH-01`：5-2 首通自然墙钟下 chooser UI 先到 Interactive → `UpdateChooserClock` 安全分支误判 `Phase!=Chooser` → SlidingOut/关闭（age50）/重新 BeginChooser 滑入；800×600 `w5r13m_800c` 实窗 FRAME 011/012/013/026/027/041 与日志 `:160-168` 为证，约 47 tick 不可交互；根因为独立 chooser UI `_chooserTickAccumulator` 与 runtime 4250 的相位差，非 R102 预览单钟失败（800c 中 elapsed==397+SimClock.Tick invariantBad=0）。R102 单钟交接在官方双窗 126/0、5-1 边界 144/0、Core 1960/0 及本席自然/全链/换 seed/Store/手动的绿项均成立，但不抵消 §1）。未改 production/test、未 commit；仓内仅新增本文件。**
