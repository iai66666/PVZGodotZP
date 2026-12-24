# W5-M2 第十一轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review11-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review11`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`34b6281ba82d248a20867eb38080d783f4dfac36`（`34b6281`，R100 Bungee rect/tooltip/maxY）。开工与落盘前主仓 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。
> 仓外产物：`D:\all\项目\DSH工作区\work\w5-m2-review11-mech-r141`（scratch）、`runs\w5r11*`、`work\w5r11mech_core.out`。原版 `PvZ` = `work\pvz_research\_src\PvZ-Portable\src`。已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 的首通/replay deferral、5-1/5-2、屋顶坐标与音频/M2 边界段；`W5_M2_R93..R100.md` 的标题/关键结论及 `R100` 全文；`INDEPENDENT_W5_M2_REVIEW1..10_{DATA,MECH,VISUAL}_R141.md` 的逐轮结论/FAIL/修复摘要（R10 DATA、R10 MECH、R10 VISUAL 全文）；`W5_M1_R49..R93.md` 各轮标题与结论摘要。范围：只验 5-2 / 5-1 边界 / 近期改动；首通；W5 finished replay 按 W5_SCOPE/R96 明确 deferred；未重扫 pre-4-1/W4。

## 0. 结论（先给 lead）

**FAIL — 新发现 1 个产品级 FAIL：`W5M2-R11-MECH-01`（中；Bungee 预览在进入 Interactive 选卡后时钟冻结，导致 Bungee 预览动画与 hit rect/tooltip 的可点区停在入场快照）。** 800×600 与 1280×720-Wide 均由新鲜 scratch 真窗复现，首通 5-2 seed=20261277 真实可达。该根因在 R100 之前已存在；R100 对 rect/tooltip/maxY 的公式在入场 alt=1 快照上正确，但 chooser 阶段不再推进 altitude，故其 “live altitude” 只在入场瞬间成立。

| 本轮 fresh 检查（HEAD 34b6281） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 主仓 Debug solution build（官方 runner 内） | 0 errors；241 warnings；14.36 s | `runs\w5r11mech_official_800\build.log` SHA256 `30E5702B19D36D53692D9520A25469E689A47A9251998926EFE57933D24B0E5E` |
| 官方 R93W5M2Probe 800×600（无 locale 覆盖副本） | exit0；**111 pass / 0 fail**；24 PNG | `runs\w5r11mech_official_800\run.log:1898-2095` R100 段，`:2099` SUMMARY；2578 行（stdout+stderr）；SHA256 `CECDFBA0880D580620D723E9B299232A0E1BE2E6D6A6B2E9109537E79833ADB0` |
| 官方 R93W5M2Probe 1280×720-Wide（同二进制 -NoBuild） | exit0；**111 / 0**；24 PNG | `runs\w5r11mech_official_1280\run.log:2107` SUMMARY；SHA256 `3F3AD76F4EAF8DDF97D7F65A78A6C5C656488878601B0AA2B969E10430F99BED` |
| 官方 R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；25 盆、digest 同值 | `runs\w5r11mech_m1_800\run.log:536,537,2425`；SHA256 `42D7B0B4E9332BC331E205DC3ABB2C282BB8215026AF9CE32358FDD743C9DF42` |
| 官方 R49W5M1Probe 5-1 边界 1280×720-Wide（-NoBuild） | exit0；**144 / 0**；VALUES **91 / 0**；DIGEST `9C054AD5209480E2` len1068 | `runs\w5r11mech_m1_1280\run.log:536,537,2425`；SHA256 `D1F0F27EDED7BC90CE175E8C54A13A14B3F916EB88074E6D2001E91FF1D028FD` |
| Core 全量 `dotnet test ... --no-build --nologo` | exit0；**1959 passed / 0 failed / 0 skipped**；16 s | `work\w5r11mech_core.out`；SHA256 `10A1C93CAEE6F4029C1EE14DD234C9F95B95B164C4B26DB3602B358149FD74DB` |
| 新独立 scratch 真窗 Bungee chooser-clock probe 800×600 | exit1；**4 pass / 3 fail**（3 fail 全为同一根因的 3 个可观察结果） | `runs\w5r11m_final_800\run.log:160-168,171`；228 行；SHA256 `23E28DB57BBE3CA042DD6D618FA131ADD11C0DFF2B9FE7BA3FCBC48C058F9802` |
| 新独立 scratch 真窗 Bungee chooser-clock probe 1280×720-Wide | exit1；**4 / 3**，同样 3 个 fail | `runs\w5r11m_final_1280\run.log:160-168,171`；228 行；SHA256 `642018967C1CC3354516D6539AD3D4D573E38222E92C2C7334F7A69BCB5A2B5B` |
| **新 FAIL（产品级）** | **1：W5M2-R11-MECH-01** | 本文件 §1 |

**一句话**：R100 自己的 rect/tooltip/maxY 探针双窗全绿是“入场冻结在 alt=1 后”的绿；进入 Interactive chooser 后只要让 100Hz 选卡时钟走 30 tick，原版 Bungee 应为 phaseCounter=127 / altitude=10，而项目仍是 157 / 1；真实指针因此漏点并出现假阳性 tooltip。

## 1. 新 FAIL — W5M2-R11-MECH-01：Bungee 选卡预览在 Phase=Chooser 后时钟冻结

### 1.1 原版依据：选卡只停 cutscene 时间，不停 Board/Zombie 预览时钟

- `PvZ\Lawn\Board.cpp:5721-5729` `Board::Update()` 每 tick 先 `mCutScene->Update()`，然后仍走到 `UpdateGameObjects()`：`:5659-5661` 的 `UpdateGame()` 在 scene 条件 return 之前就调用 `UpdateGameObjects()`；`:4981-4995` 逐个 `aZombie->Update()`。
- `PvZ\Lawn\CutScene.cpp:1391-1394,1409-1415`：`mSeedChoosing` 仅使 `aCutsceneTimeStop=true`，只阻止 `mCutsceneTime += 10` / 再次进入 StartSeedChooser；它不阻止 `Board::Update` 或 `UpdateGameObjects`。
- `PvZ\Lawn\Zombie.cpp:4325-4368`：离场预览 `!IsOnBoard()` 时 `doUpdate=true`；`:4347-4350` 每 tick `mPhaseCounter--`；`:4366-4368` 调 `UpdateZombieBungee()`（`mPhaseCounter=0` 后由 `:1392-1394` 重置 200）。
- `PvZ\Lawn\Zombie.cpp:1389-1396`：`PHASE_BUNGEE_CUTSCENE` 每 tick 执行 `mAltitude = PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)`。不是只跑一次，也不是只随 Intro 时间。
- 曲线实值：`PvZ\PvzpLib\PvzpCommon.h:135` `aWarpedTime=sinf(2*PI*t)`，`:139` `(end-start)*aWarpedTime+start`；`PvzpCommon.cpp:381-384` 的 int 版经 `FloatRoundToInt`（`PvzpCommon.h:180`，正数 +0.5 取整）。从 counter=157 的 alt=1 出发，经 30 个 100Hz tick 到 counter=127 时为 alt=10。全程是 0..80（counter=150 → 0，counter=50 → 80），不是 0..40；项目 `src\Actors\BungeeComponent.cs:211-219` 的 helper 公式本身与此一致。

### 1.2 项目根因（当前 HEAD 的调用链）

- `src\Level\LevelRuntime.Advance.cs:15-19`：`Advance()` 在 `Phase is Chooser or Lost` 时直接 `return`，连 `_clock.Advance` 也不走；`:27-38` 的 `Step()` 同样在 `Phase==Chooser` 直接 return；真正每 tick 调 `Bridge.Tick(Tick)` 在 `:83`。
- `src\Level\LevelScene.cs:2862-2865`：`_Process` 先 `AdvanceRuntime(delta)`（Chooser 返回），再 `UpdateChooserClock(delta)`。`LevelScene.SeedChooser.cs:432-477` 的 `AdvanceChooserTick` 只更新选卡 age/飞行种子/按钮状态，不调用 `Bridge.Tick`/`ActorSimulation.Step`。
- `src\Actors\ActorSimulation.cs:254-260`：预览 actor 的 `BungeeComponent.TickPreview` 只由 `ActorSimulation.Step` 调；`src\Actors\BungeeComponent.cs:224-233` 是唯一更新 `StateTimer`、`BungeeAnimProgress`、`Altitude` 的预览时钟。
- `src\Presentation\Actors\Actor.cs:237-242`：渲染帧 `_Process` 只 `SyncVisualFrame()`，不会 `ActorSimulation.Step`。`PlantZombieActors.cs:2757-2801` 的 Bungee 呈现直接读冻结的 `State.BungeeAnimProgress`（CUTSCENE→anim_drop），`ActorSceneBridge` 亦用 `State.Altitude`；所以画面与 hit rect 都停在入场值。
- **直接后果**：`ChooserPreviewZombieAt` (`LevelScene.SeedChooser.cs:1618-1642`) 的 `State.Altitude`、`PreviewZombieScreenRect` (`Core/SeedChooserLayout.cs:377-388`) 的 y、以及 `DrawChooserZombieTooltip` (`LevelScene.SeedChooser.cs:1742-1762`) 的矩形都只按入场高度计算，之后不再随原版曲线变化。

### 1.3 本轮新方法：不是只看 tick4250 入口，而是把 chooser 自己的 100Hz 时钟向前走

R49 的 Bungee 曲线采样只在 `while (rt.Phase == LevelPhase.Intro)` 内（`src\Dev\R49W5M1Probe.cs:411-416`）；R100 的断言只读 `tick=4250` 的 live alt（`src\Dev\R93W5M2Probe.cs:478-480`）。两处都未在 `Phase=Chooser` / Interactive 后继续检查 `StateTimer/Altitude/BungeeAnimProgress`。本席新写仓外独立 scratch probe（不改主仓 production/test），从 HEAD 源复制并在仓外加 `src\Dev\W5Review11MechProbe.cs`（SHA256 `33F3EB37F2CE26FEC878081828A408C6E891FABEAF1A6D5EDC506555964177C6`，`.tscn` 同目录；scratch build 0 errors/156 warnings，`scratch-build.log` SHA256 `3803FCB2FE5AF85EF188D335E5E7F1CBA22DED0763D1D6E10F02869A0DCF1DA0`）。

夹具/真实可达：fresh 5-2 post-5-1-shaped profile（Level42、Unlocks34含 FLOWER_POT、非 finished）、seed **20261277**、真 `LevelScene`/`LevelRuntime`、正常 Intro loop `SeekTo` 到 `Phase=Chooser` 后 `EnsureChooserState/SettleChooserForTest`，`tick=4250, Interactive, 11 previews, camera=380(800)/247(1280)`；Bungee `State=(950,50)`。入口 `alt=1, StateTimer=157, BungeeAnimProgress=0.333328813`；`ChooserPreviewZombieAt` 与 `PreviewZombieScreenRect` 的入场结果（`[930,71,110x94]`，world(1025,140) hit / world(940,40) miss）与原版 alt=1 一致。

| 观测（同 HEAD/同夹具） | 800 实测 | 1280-Wide 实测 | 原版应有 | 判定 |
| --- | --- | --- | --- | --- |
| 进入 Interactive 入口 | alt1，timer157，progress .333328813，age25 | 同左 | counter157 的 CUTSCENE alt1 | R100 入口快照本身无差 |
| `AdvanceChooserForTest(30)` 后（chooserAge 25→55） | **仍 alt1，timer157，progress .333328813** | **同左** | timer157→127，alt=10；rect world `[930,62,110x94]`（y62..155） | **FAIL：时钟没走**（`run.log:162`） |
| 真实指针/直接 `ChooserPreviewZombieAt`：world(940,65) | hit **null**，无 tooltip | hit **null**，无 tooltip | x930..1040 / y62..155 内必须 hit Bungee；tooltip 特殊锚点 top50、x560@800/693@1280、100×27 | **FAIL：源可点区漏 hit / 漏 tooltip**（`:163`） |
| world(1025,160) | hit **BUNGEE_ZOMBIE**，tooltip `(560,50,100,27)` | hit **BUNGEE_ZOMBIE**，tooltip `(693,50,100,27)` | alt10 的 rect bottom=156（exclusive），且 x1025 不在 940+36..1018 Bucket；应无 hit、无 tooltip | **FAIL：假阳性 hit / tooltip**（`:164`） |
| 继续走到入场后共 201 tick（chooserAge226） | **仍 alt1，timer157，progress .333328813** | **同左** | 源一步/一圈连续走，timer156（alt1） | 时钟永远停（`:165-166`） |
| 恢复 `Engine.TimeScale=1` 让真实 `_Process` 跑 349ms：chooserAge226→257（+31 tick） | **仍 alt1，timer157，progress .333328813** | **同左** | `SourceAdvance(157,31)` = timer126，alt=11 | 真机 `_Process` 路径同样冻结（`:167-168`） |

注：`:162-164` 是同一根因（chooser 下不 tick 预览）的 3 个 FAIL 检查，不是 3 个独立产品 bug。`hit940,65` 是最终日志标签（world 坐标；800 local x=560，1280 local x=693）；最终 probe 的 `SUMMARY` 在 `:171`：`pass=4 fail=3`。三对入口/落点控制值（alt=1 的矩形、类型20、maxY 正常）在入场通过，证明不是坐标系/harness 误差。

### 1.4 影响 / 定级 / 修法方向

- **定级：中（预览/机制，非通关阻断）**。首通 5-2 可真实到达；打开选卡停留期间 Bungee 的 `anim_drop` 与上下正弦运动冻结（源每 100Hz 更新），且鼠标在视觉当前位置的 rect/hit 不再匹配：源可点的上沿区域项目漏点/无提示，源已离开的下沿区域项目仍显示可点的 Bungee tooltip/可点进图鉴。影响 800 与 1280 真窗，wide 只改 camera x，不改根因。5-1/5-2 共用该预览类型与 Phase=Chooser 路径；本轮动态复现为 5-2，5-1 只做了官方边界回归。
- **修法方向**：在 `Phase=Chooser` 的 100Hz 选卡时钟路径继续推进 CUTSCENE 预览（尤其 `BungeeComponent.TickPreview` 的 StateTimer/Altitude/BungeeAnimProgress），保持原版 `Board::Update→Zombie::Update→UpdateZombieBungee` 的每 tick 顺序与 RNG（此预览 Bungee tick 不抽 RNG）；不要恢复整段 `LevelRuntime.Step`/CutScene/Battle。修后应加“入 chooser 后前进 N≥30 tick 的 alt/hit/tooltip”双窗测试，覆盖 alt>40（源 0..80）而不是只测入口 alt1。R100 的 per-type rect、最大 mY、Bungee top=actorY 公式无需回退。
- **不是 R100 新引入的回归，但当前 HEAD 可达且 R100 的 live-altitude 修正依赖它**：本轮不把它写成作者 R100 的公式错；它属于 5-2/5-1 Bungee 预览全链的真实机制 FAIL，按 FIDELITY_GATES 必须打回。

## 2. R100 修复本身的本轮 fresh 复验（局部全绿，不能抵消 §1）

官方 R93W5M2 新增的 R100 段 800/1280 两窗均通过（800 `run.log:1898-2095`，1280 同号段）：

- **入口 live rect**：`alt=1`，800 localRect `(550,71,110,94)`，符合 `actorX-20-camera`、`actorY-alt+22`；非通用 42×115。
- **max-mY 重叠**：seed20261277 11 previews，Buckethead `(940,62)` vs Bungee `(950,50)`；world(997,99) 实际 `ChooserPreviewZombieAt` = BUCKETHEAD（type4,mY62），真实 pointer hover 普通 tooltip `(558,167,128×27)`@800 / `(691,167,128×27)`@1280，真实 down/up 打开 Buckethead Almanac type4；不是之前 R9 的“后绘制者 Bungee”。
- **Bungee-only 源可点带**：world(940,95) 命中 Bungee，hover tooltip `(560,50,100×27)`@800 / `(693,50,100×27)`@1280，真实 click 开 Bungee type20；world(1025,100) 同 tooltip/type20；world(997,170) 普通 Buckethead tooltip 回归保持。
- **5-1 边界**：R49 两窗各 144/0、VALUES 91/0 同值（25 盆，cabbageHitHealth230，shield1100，bungeeWaves[5,9]，sky2，releasedDrops1，awardSeed FLOWER_POT，savedLevel42，battle digest `9C054AD5209480E2` len1068）；未受 R100 改动影响。
- **全量 Core**：1959/0/0；主仓 Debug build 0 errors/241 warnings。
- **这条绿为何没有发现 §1**：官方探针的 R100 段只在 `tick=4250` 入场读一次 alt/rect，之后只做 hover/click 于同一冻结 alt1 的点（world997,99 / 940,95 / 1025,100 / 997,170）；它从未推进 chooser 自己的 30 tick 再读 Bungee。R49 采样只覆盖 Intro。故两者可同时为真，不矛盾。

**附注（非第二个产品 FAIL，测试/文档口径）**：R100 报告把 CUTSCENE 高度描述为 `0..40`（`docs\W5_M2_R100.md:7`），实际 `Zombie.cpp:1391` 的 `CURVE_SIN_WAVE` 是完整正弦：`counter=150 → 0`、`counter=50 → 80`（公式/取整见 §1.1）。实现 helper 正确；是测试只测入口 alt1、没有覆盖峰值（alt>40）。这也在另一面说明“时钟必须继续走”的测试价值。

## 3. 机制 / 音频面（本轮）

- **音频**：runner 全部 `--mute`，没有听感/录波；只核对本轮官方探针的既有 `Audio.CueLog`（R96–R98 的警告键盘静默、鼠标 `gravebutton.ogg` down-only、Start tap 等均通过），R100 diff 不改音频调用。**本轮未发现与 R100 相关的新音频 FAIL；不对听感/全音频矩阵作 PASS 宣称。**
- **未发现其它新产品级 FAIL**：本轮执行了 R100 diff（`SeedChooserLayout`/`LevelScene.SeedChooser`/tests/probe）逐项静态对照、R100 两窗官方全链与 5-1 边界 fresh 回归、Core fresh；发现 §1 后按 lead 收束，不再扩扫其它角度。

## 4. 诚实边界 / 未做（不计 PASS）

- 本席只改仓外 scratch runner/probe；主仓未改 production/test、未 commit、未改 docs 旧文件。报告落盘前 `git status --short` 为空（仅本文件为本席新增）。
- 未重扫 4-1 之前或第四大关旧全量；未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（不是本轮机制席范围，未用作者或上轮数字冒充 fresh；本轮 fresh 的 Core/官方双窗已实跑）。
- 未跑 CN/HD/1920/全屏；未自然手打 20 波（官方确定性清场链）；未验证 W5 finished replay（按 W5_SCOPE/R96 deferred）；未动态验证 5-3..5-10。
- 初版 scratch 曾把入口错误假设成 `StateTimer=1`（实际 live 读数为 157），并误用一条 world(940,50) 控制点；修正为 literal source curve + world(940,65) 后得到最终 `w5r11m_final_{800,1280}`。旧的 `w5r11m_chooser_800`/`clock_800*` 探索日志**不引用、不作证据**；只引用 §0/§5 的最终哈希日志。
- 这个 FAIL 证明的是 chooser 期间 100Hz 预览时钟冻结；不是断言 Bungee 所有动画/命中或 5-1 其他行为全错。没有把未执行的“全部 201 个高度逐点回归”写成已执行。

## 5. 复现 / 证据索引

```powershell
# 官方 5-2 R93（locale-neutral 副本仅比任务 runner 少 --locale/--lang；默认 -Locale en 会覆盖 probe 内 CN 段，历史 OBS-01 非产品）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r11mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r11mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r11mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r11mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
# 新机制角度：仓外 scratch，同 HEAD 源副本 + W5Review11MechProbe，800 先 build 后 wide -NoBuild 共用
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review11-mech-r141\run-scratch11.ps1 -Tag w5r11m_final_800 -Res 800x600 -TimeoutSec 180
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review11-mech-r141\run-scratch11.ps1 -Tag w5r11m_final_1280 -Res 1280x720 -Wide -TimeoutSec 180
```

**关键证据行（均相对 `D:\all\项目\DSH工作区`）**
- `runs\w5r11m_final_800\run.log:162`：`expected alt=10 timer=127; actual alt=1 timer=157 progress=0.333328813 chooserAge=55; hit940,65=null hit1025,160=BUNGEE_ZOMBIE`；`:163` tooltip `(0,0)` miss；`:164` tooltip `(560,50,100,27)` false positive；`:168` real `_Process` age226→257 349ms 后仍 `alt=1 timer=157 progress=.333328813`；`:171` `pass=4 fail=3`。
- `runs\w5r11m_final_1280\run.log:162-164` 与 800 同值，只有 tooltip false positive x `693`（`:164`）；`:168` 同值 real `_Process`；`:171` `pass=4 fail=3`。
- 官方：`runs\w5r11mech_official_800\run.log:1898-1901,1972,1978-1979,2031,2037-2038,2090,2095,2099`；`...\w5r11mech_official_1280\run.log:2107`（111/0）；`runs\w5r11mech_m1_800\run.log:536-537,2425` 与 `...m1_1280...` 同号（144/0）。
- Scratch：`work\w5-m2-review11-mech-r141\scratchproj\src\Dev\W5Review11MechProbe.cs` SHA256 `33F3EB37F2CE26FEC878081828A408C6E891FABEAF1A6D5EDC506555964177C6`；runner `9A079054FDEA0436A93F0996054563C7558AE202152404EFA881111D70ADD9E0`；`scratch-build.log` `3803FCB2FE5AF85EF188D335E5E7F1CBA22DED0763D1D6E10F02869A0DCF1DA0`；`work\w5r11mech_core.out` `10A1C93CAEE6F4029C1EE14DD234C9F95B95B164C4B26DB3602B358149FD74DB`。

**最终判定：W5-M2 第十一轮机制 / 音频席，审定 HEAD `34b6281`，首通范围：FAIL — 新 FAIL=1（`W5M2-R11-MECH-01`，Bungee 选卡预览 100Hz 时钟在进入 Interactive chooser 后冻结，双窗 4 pass/3 fail 同一根因；官方 R100 111/0×2、R49 144/0×2、Core 1959/0 fresh 绿不能抵消）。未改 production/test、未 commit；仓内只新增本文件。**
