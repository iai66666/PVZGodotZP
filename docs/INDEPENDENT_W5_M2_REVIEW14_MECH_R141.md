# W5-M2 第十四轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review14-mech`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review14`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`65dfca740c00ba356f9a3ca5e1384160f4740a67`（`65dfca7`，R103 chooser UI 单钟修）。开工 `git status --short` 为空；本席未改 production/test、未 commit；只新增本文件（收尾时另有并行席的 `docs\INDEPENDENT_W5_M2_REVIEW14_DATA_R141.md`、`…VISUAL_R141.md` 未跟踪，非本席改动）。
> 仓外证据根 `D:\all\项目\DSH工作区`；原版 = `work\pvz_research\_src\PvZ-Portable\src`。scratch=`work\w5-m2-review14-mech-r141\scratchproj`（.cs 全量 SHA256 与 HEAD 对比仅 3 个 diff = R103 改的 `Dev\R93W5M2Probe.cs`、`Level\LevelScene.SeedChooser.cs`、`Level\LevelRuntime.cs`，已同步；另仅多探针 `src\Dev\W5Review14MechProbe.cs` + .tscn）。
> 已读：`FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` 结论/5-1..5-2/§8（首通范围、finished-adventure replay deferred）；`W5_M2_R93..R103.md`（R103 全文 + R103 diff `86b75bf..65dfca7`）；`INDEPENDENT_W5_M2_REVIEW13_MECH_R141.md` 全文、REVIEW1..12 各轮结论；`W5_M1_R49..R93` 各轮标题/结论；HEAD `LevelScene.SeedChooser.cs`（BeginChooser/UpdateChooserClock/输入门/ConfirmChooser）、`LevelRuntime.Advance.cs`、`LevelRuntime.cs`（ChooserSlideOnDue/SimulationClockTick）、`LevelRuntime.Dave.cs`（EffectiveCutsceneTick/DaveShift）、`Core\SimClock.cs`。
> 范围：只验 5-2 / 5-1 / R103 近期改动；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred；未重扫 pre-4-1 / W4 旧全量。

## 0. 结论（先给 lead）

**FAIL — 新发现 1 个产品级 FAIL：`W5M2-R14-MECH-01`（中；R103 新引入；5-1 首通 DaveShift=2500 时 chooser 25-tick（250 ms）滑入被整段跳过，UI 在 runtime 仍 Phase=Intro 时提前 Interactive 并接受真实选卡点击）。**

- 根因：R103 `BeginChooser` 的 `naturalBegin` 播种用 **未扣 DaveShift 的 `TimelineTick`**：`(TimelineTick-4000)/10`（`LevelScene.SeedChooser.cs:208-211`），而 `ChooserSlideOnDue` / `ChooserEntryTick` / 原版对齐的 `EffectiveCutsceneTick` 全是 `TimelineTick - _daveShiftTicks`（`LevelRuntime.cs:825-834`、`LevelRuntime.Dave.cs:197`）。5-1 首通 `DaveShiftTicks=2500`（R49 日志 `LEVEL dave variant=first-1201 ... shift=2500`，`runs\w5r14mech_m1_800\run.log:64`）。
- 后果（`w5r14m_800c\run.log:176-184` 实窗）：fresh 5-1 在 Timeline6400/Effective3900（UI None）设 TimeScale=1 只跑真实 `_Process`；第一帧出现 chooser UI 时 `tick=651 tl=6500 eff=4000 clockTick=10 age=25 ui=Interactive phase=Intro offY=0`（应为 SlidingIn age≈0）。整段窗口 `slidingInSamples=0`，**12 个采样帧**（clock10→35，约 25 tick / 0.25 s）为 `Intro/Interactive`；到首个 PhaseChooser 帧 `tick=676 tl=6750 clockTick=35 age=50`（正常应为 age25）。期间用 `ChooserSlotCenterForTest(0)` 真点击一格：`clickAccepted=True bank 0→1 sceneSelection 0→1 cuesDelta=1 (`tap`)`，发生在 `Phase=Intro, clock=10, tl=6500`。**不是阻断**：到 6750 Phase Chooser 后仍 Interactive，后续可正常 Confirm。
- **R103 对 R13-MECH-01 的修复在 5-2 成立，且不抵消 §1**：官方 R93W5M2Probe 双窗各 **131/0**（含 R103 5 项 PASS）；R49 5-1 边界双窗各 **144/0**（该探针不走自然 `_Process`/不看 age，未覆盖本条）；Core **1960/0**；本席 scratch 800×600 最终 **17 pass / 4 fail**，4 个 fail 全是本条（01A–01D）；其余 5-2 独立自然验证全 PASS（§2）。
- 无新音频 FAIL（R103 diff 不新增音频调用；5-2 chooser+30 cueBad=0；5-1 的 +1 cue 是本条早期点击被接受的同一个后果，不是独立音频缺陷）。

| 本轮 fresh 检查（HEAD 65dfca7） | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 R93W5M2Probe 800×600（fresh build exit0，0 warning/0 error） | **131 pass / 0 fail**；3360 行；SHA256 `F2D693A8F07AE7FEDEC0AD2B24F8BE03B184A16116A19125F82B9B773AE87884` | `runs\w5r14mech_official_800\run.log`；R103 5 项 `:2480,2481,2484,2699,2700`；SUMMARY `:2703` |
| 官方 R93W5M2Probe 1280×720-Wide（-NoBuild exit0） | **131 / 0**；3364 行；SHA256 `73C83D7660AF67C0E28A214B752E7542A75F377E869D9AC7DD558F271025DF4D` | `runs\w5r14mech_official_1280\run.log`；SUMMARY `:2711` |
| 官方 R49W5M1Probe 5-1 边界 800×600 / 1280×720-Wide（-NoBuild exit0） | 各 **144 / 0** | `runs\w5r14mech_m1_800\run.log`（3094 行 SHA `6F31199E6C14C7D7D1265875EF53ECC38EA6E9D47636E8B703F2D4C0A40F1032`；SUMMARY `:2425`）；`…m1_1280\run.log`（3091 行 SHA `452737B071B4570DDCAC06F0FA3543823F85EAF433BE308A7349120448CBA659`；SUMMARY `:2425`） |
| Core 全量 `dotnet test … --no-build --nologo`（exit0） | **1960 passed / 0 failed / 0 skipped** | `work\w5r14mech_core.out`（334 B，SHA `D72FE799970AED2E755428B2D3BC16DAD3E06A9804D1F015A754E21D0EC2D8B2`） |
| **本席 scratch 800×600 最终版（w5r14m_800c）** | **17 pass / 4 fail**：4 fail 仅 `R14M-01A..01D`（5-1 DaveShift 滑入播种）；17 PASS 含 §2 全部 5-2 项 | `runs\w5r14m_800c\run.log`（1710 行，309398 B，SHA `E60E9864CA616361ED466F2C6ACFEA915415FED32BE62AA056C95A4571EDFF1B`）；OBS `:94,176-180`；FAIL `:181-184`；PASS/SUMMARY `:1310` |
| 本席 scratch 1280-Wide | **未跑**（lead 收束令“不再扩跑”，不宣称） | — |

**一句话**：R13 的 chooser UI 早到/误 SlidingOut 在 5-2 已由 R103 的同一 SimulationClockTick 驱动正确修好（官方双窗 131/0、独立 hitch/变帧率/自然全链/暂停/零起点/手动全绿）；但 R103 的 `BeginChooser` 播种漏扣 `DaveShiftTicks`，使 5-1 首通的 25-tick 滑入被直接跳到 age25/Interactive，提前约 25 tick 接受选卡点击——本轮判 FAIL（1 个新 FAIL）。

## 1. 新 FAIL `W5M2-R14-MECH-01` — 5-1 首通（DaveShift=2500）chooser 滑入被跳过、Intro 期即 Interactive 且接受点击

### 1.1 实窗证据（scratch `w5r14m_800c`，800×600，fresh 5-1 profile Level41/Unlocks seeds≤32/AdventureFinished=false，seed 20261277）

方法：`Engine.TimeScale=0` AddChild fresh `_levelId=5-1`，`rt.SeekTo` 逐 tick 到 Timeline6400（SeekTo 的 DevSkip 已过 Dave），随后 `Engine.TimeScale=1`，**只 await ProcessFrame，不再调 SeekTo/Step/任何 helper**（除 §1.1 里的一次真实 `HandleChooserClick`）。日志 `:94` 起点原文：

`R14M OBS 51 start phase=Intro tick=641 tl=6400 eff=3900 daveShift=2500 entryTick=6750 chooserEnabled=True clock=0 elapsed=641 age=0 ui=None timer=32`

| 日志行 | tick | tl / eff | clockTick | age | ui | phase | offY | 说明 |
| ---: | ---: | --- | ---: | ---: | --- | --- | ---: | --- |
| `:176` | 650 | 6490 / 3990 | 9 | 0 | None | Intro | 0 | 最后一帧无 UI（Effective 仍 3990<4000） |
| `:181` first | 651 | **6500 / 4000** | 10 | **25** | **Interactive** | **Intro** | **0** | 首个 UI 帧已完全到位（正常应 SlidingIn age≈0/1 + offsetY>0） |
| `:177` | 672 | 6710 / 4210 | 31 | 46 | Interactive | Intro | 0 | 已 bank=1/cues=1（早期点击后） |
| `:178` | 674 | 6730 / 4230 | 33 | 48 | Interactive | Intro | 0 |  |
| `:179` first Chooser | 676 | 6750 / 4250 | 35 | **50** | Interactive | Chooser | 0 | 正常应在此时 age=25 |
| `:180` 汇总 | — | — | — | — | seq=`[Intro/None \| Intro/Interactive \| Chooser/Interactive]` | — | — | `slidingInSamples=0; interactiveInIntroSamples=12; firstUi=6; phaseIdx=18; atPhaseAge=50` |

四条第 FAIL 断言（`w5r14m_800c\run.log:181-184`，原文节选）：
- `R14M FAIL R14M-01A … first=tick=651 tl=6500 eff=4000 clockTick=10 age=25 ui=Interactive phase=Intro elapsed=651 timer=22 alt=65 prog=0.359992981 offY=0 …`
- `R14M FAIL R14M-01B … interactiveInIntroSamples=12 interactiveBeforePhase=12 slidingInSamples=0 seq=[Intro/None | Intro/Interactive | Chooser/Interactive]`
- `R14M FAIL R14M-01C … clickTried=True phaseAtClick=Intro clickAccepted=True bank=0->1 selAfter=1 cuesDelta=1 clickAtClock=10 clickAtTl=6500`（点击目标 `ChooserSlotCenterForTest(0)`；`scene._chooserSelection` 0→1；`rt.Audio.CueLog` +1 条 `tap.ogg`）
- `R14M FAIL R14M-01D … atPhase=tick=676 tl=6750 eff=4250 clockTick=35 age=50 ui=Interactive phase=Chooser …`

对照（同探针 800c 5-2，`:333/340`）：从 Timeline3970 自然 `_Process` 到 4250 的过程是 **SlidingIn age 1→23 → 25 tick 后与 Phase 切换同一逻辑 tick Interactive**：`firstUi=3 first=tick=401 tl=4010 age=1 ui=SlidingIn offY=515.97`；`pre=tick=423 tl=4230 clock26 age=23 ui=SlidingIn offY=0.505` → `post=tick=425 tl=4250 clock28 age=25 ui=Interactive phase=Chooser`；`uiSeq=[None>SlidingIn>Interactive]`，`badUi=0 entries=1`。说明 5-2（shift=0）播种正确，5-1 只因 shift 未被扣除而错。

### 1.2 根因（HEAD 65dfca7 代码）

1. `src\Level\LevelScene.SeedChooser.cs:203-211`（R103 新增）：
   - `naturalBegin = SimulationClockTick > 0 && ((Phase==Intro && ChooserSlideOnDue) || Phase==Chooser)`
   - `elapsedTicksSinceSlideStart = Math.Clamp((_runtime!.TimelineTick - SeedChooserLayout.ChooserSlideOnCutsceneStartTick) / 10, 0, SeedChooserLayout.SlideTicks);`
   - `_chooserUiClockTick = _runtime.SimulationClockTick - elapsedTicksSinceSlideStart;`
2. 但 `ChooserSlideOnDue`（`LevelRuntime.cs:831-834`）与进入 Chooser 的门 `ChooserEntryTick = min(4250 + _daveShiftTicks, _introEndTick)`（`:825-828`）都用 **Effective**：`EffectiveCutsceneTick = Math.Max(0, TimelineTick - _daveShiftTicks)`（`LevelRuntime.Dave.cs:197`；`ChooserSlideOnDue` 条件是 `EffectiveCutsceneTick >= 4000 && TimelineTick < ChooserEntryTick`）。5-1 首通 Dave variant `first-1201` 设 `_daveShiftTicks = DaveTimeShiftTicks = 2500`（`Dave.cs:454`；日志 `m1_800\run.log:64`）。所以 5-1 的滑入窗口是 Timeline 6500..6750（Effective 4000..4250）。首帧 Timeline=6500：`(6500-4000)/10 = 250 → clamp 25` → `_chooserUiClockTick = 10-25` → 同帧 `UpdateChooserClock` 令 `ticks=25`，一次把 age 从 0 推到 25（并立刻 `SlidingIn→Interactive`）。`ChooserPanelOffsetY()==0`。之后每个 SimClock tick 仍 +1（所以 age 一路 25→50）。
3. 输入门只认 UI phase：`LevelScene.SeedChooser.cs:815` `if (_chooserUiPhase != ChooserUiPhase.Interactive) return false;`（`SeedChooser::HandleChooserPointerDown` 没有 `Phase==Chooser` 门）。因此早到 25 tick 的 Interactive 让真实选卡点击在 Intro 也被接受（`ChooserPickSeed`：bank+1、`_chooserSelection`+1、`PlaySfx("tap.ogg",-8f)`）。`ConfirmChooser` 仍有 runtime `Phase==Chooser` 门（`:1181`），所以不会在 Intro 确认；到 6750 后选卡状态保留、可继续正常 Let's Rock——**非阻断**。
4. R103 之前（`86b75bf`）`BeginChooser` 后 `_chooserTickAccumulator = 0`、`UpdateChooserClock` 才 `+= delta`，首帧 age≈1 从 0 滑 25 tick，且到 6750 才 Interactive。所以本条是 **R103 的 `BeginChooser` 播种引入的新回归**，不是历史遗留。
5. 代码层波及：任何 DaveShift>0 的 chooser 关同一条 `naturalBegin` 公式；W4 `4-1.json` 也有 Dave variant（startKey 801）。按本轮范围不重扫 W4/未实跑，只是代码事实，不写成已测 4-1 FAIL；修复时应一并覆盖。5-2 无 dave（shift0）故不受影响。

### 1.3 定级 / 修法方向（未实施）

- **定级：中**（产品级可见/可交互错，非阻断）。5-1 首通必经 chooser；玩家看到面板/银行不滑入、直接满位弹出（少 250 ms 滑入动画/缓动），且约 25 tick（0.25 s）内 UI 已 Interactive：真实点击可提前把牌放进银行并播放 tap（与源/正常 5-2 时序不一致）；到 Phase Chooser 后恢复，选卡可继续、能 Confirm 到 Battle。
- **修法方向（仅描述）**：`BeginChooser` 的 `elapsedTicksSinceSlideStart` 改用 `EffectiveCutsceneTick`（或 `TimelineTick - _runtime.DaveShiftTicks`）减 4000；并加 5-1 自然帧回归：从 Timeline6400 用真实 `_Process`，首个 UI 帧必须 `SlidingIn`、`age<25`、`OffsetY>0`，不得出现 `Phase==Intro && Ui==Interactive`，首个 PhaseChooser 帧 `age==25`（本席 `w5r14m_800c` 的 01A–01D 即现成断言）。同时考虑在 `HandleChooserPointerDown` 加 `Phase==Chooser` 门（纵深防御）。
- **为什么官方 144/0 没抓到**：`R49W5M1Probe.cs` 全文只有 `rt.SeekTo(...)` 快进，不调用 `_Process`、不读 `_chooserAgeTicks/_chooserUiPhase`（grep `_chooserAgeTicks|_Process\(|SettleChooserForTest|AdvanceChooserForTest` 无命中）。它测的是 SeekTo/手动状态，不覆盖 R103 新增的 naturalBegin 播种路径；本席 5-1 自然帧 800c 直接命中。

## 2. R103 单钟/全链 fresh 复验（5-2 全绿，不抵消 §1）

- **官方 R103 5 项**：800 `:2480`（hitch +5 tick→UI age2 SlidingIn）、`:2481`（到 4240 age24 SlidingIn 无 SlidingOut/None）、`:2484`（4250 同 tick Interactive age25）、`:2699`（变量 TimeScale 自然到 Chooser：UI Interactive age≥25、无 SlidingOut/None/reopen、preview 单钟）、`:2700`（变帧率 chooser+30 ageΔ==SimClockΔ）全 PASS；1280 同。双窗 SUMMARY 131/0。
- **本席 scratch 800c 独立自然帧 5-2（§R14M-02/03/04/05/06/07/08）全 PASS**（全日志 `:1310` SUMMARY 17/4；4 fail 全为 §1 的 01A–01D）：
  - **R14M-04A/B 确定性 hitch（R13 的 800c 命中帧序）**（`:636-638`）：0.05s 帧（跨 4000，+5 tick）→ `tick402 tl4020 clock5 age2 SlidingIn offY515.49`；17×0.01→`tick419 tl4190 clock22 age19 SlidingIn`；0.04→`tick423 tl4230 clock26 age23 SlidingIn offY0.505`；+0.01→`tick424 tl4240 clock27 age24 SlidingIn offY0.0337`；再 +0.01→`tick425 tl4250 clock28 age25 Interactive phase=Chooser`；+30 tick→`clock58 age55 elapsed455 timer127 alt10`；`badUi=0 ageClockBad=0 stateBad=0 cueBad=0 modelOk=True`。**R13 的 SlidingOut/关闭/重开不再出现，age 始终 == clock-3（每逻辑 tick 一致），无第二次 BeginChooser**。
  - **R14M-02A–D 5-2 自然 `_Process`（SeekTo3970→chooser+30→Confirm→LawnLay→ReadySetPlant→Battle）**：`:333` frames=34 firstUi=3 trans=15，pre(4230,clock26,age23,SlidingIn)→post(4250,clock28,age25,Interactive)，final(clock58,age55,elapsed455,timer127,alt10)，`badUi=0 mono=1 entries=1 invariantBad=0 chooserStateBad=0 cueBad=0 modelOk=True seedConstBad=0`；`:340` PASS。`:346` Confirm→`phase=LawnLay ui=SlidingOut age55 closeStart80`；`:404` postFrames=264、firstBattle=247、uiNoneAt=29、phases `LawnLay>ReadySetPlant>Battle`；`uiNone tick475 tl4750 clock108 age105 None closeStart80`；`atBattle tick838 tl8380 clock471 BattleTick1 preview gone`；`postInvariantBad=0 postTickBad=0 timelineBad=0 previewGoneBad=0 battleTickBad=0 slideOutBad=0 noneAgeBad=0 noneAfterBad=0 finalTick870 finalClock503 finalBattleTick33`。预览 `elapsed==397+SimClock.Tick` 全程成立；Tick/Timeline 自 Confirm 起 1:1；SlideOut 仍被逻辑钟驱动（closeStart 前 offset0，之后滑出，closeStart+25 到 None）。
  - **R14M-03 变 TimeScale 真帧**（`:556-557`）：scales [1.0,2.5,0.5,4.0,1.0,3.0,0.75,1.5]，frames=9，@pre tick423 clock26 age23 SlidingIn → post tick425 clock29 age26 Interactive（同帧过线后有 1 个 Chooser tick，故 age26≥25）；final clock63 age60；`badUi=0 entries=1 invariantBad=0 dAgeBad=0 afterBad=0 cueBad=0 modelOk=True`。
  - **R14M-05A/B 自然 chooser 中真实 Menu→暂停→恢复**（`:858-859`，本轮新增角度）：`HandleChooserClick(ChooserMenuCenterForTest())` 成功，`_paused=true`；`before clock37 age34 elapsed434 timer148 → popped/held 全同（21 帧暂停）`（`held.Cues=2` 为菜单按压的既有音效）；`SetPaused(false,false)` → @resumed clock40 age37 elapsed437` → `after clock90 age87 elapsed487`；`modelOk=True`；恢复后没有追赶暂停期间的 tick（`ageΔ==clockΔ`；`elapsed==397+clock`）。
  - **R14M-06 零起点天然帧（无 SeekTo/无 Step；AddChild 后 TimeScale=4）**（`:1008-1009`）：frames=69 firstUi=61 trans=62；`first tick404 tl4040 clock404 age4 SlidingIn offY509.05`（滑入播种=4 正确）；post tick425 tl4250 clock436 age36 Interactive；final clock475 age75；`invariantBad=0 introBad=0 badUi=0 mono=1 entries=1 chooserBad=0 dAgeBad=0 cueBad=0 modelOk=True`。※4× 帧粒度下首采 PhaseChooser 帧 age36（同帧多 tick 越 25），不是 age25；判定条件为 age≥25 且此前无 Interactive。
  - **R14M-07/07B 手动入口契约保持**：`SeekTo4250 + EnsureChooserState + SettleChooserForTest` → Phase Chooser/Interactive age25/tick425/tl4250/SimClock0/elapsed425/timer157/alt1；`AdvanceChooserForTest x30` → age55、SimClock 仍 0、model 0 mismatch（与 R101/R102 手动契约一致）。
  - **R14M-08 换 seed 20261310 自然**（`R14M-08 PASS`）：handoff `tick425 tl4250 clock29 age26 Interactive`，`uiSeq=[None>SlidingIn>Interactive]`，dAge30==dClock30，modelOk=True，无 SlidingOut/None。
- **R103 改动面**：`LevelRuntime.cs:366` 只新增只读 `SimulationClockTick => _clock.Tick`；`LevelScene.SeedChooser.cs` 删除 `_chooserTickAccumulator` 改 `_chooserUiClockTick` 差量；安全分支只在 `ChooserConfirmed || Phase∈{LawnLay,ReadySetPlant,Battle,Won,Lost}` 时 SlidingOut（Intro 不再误伤）。`LevelRuntime.Advance.cs` 的 Chooser 预览单钟（`StepChooserPreviewActors`）未改。未发现除 §1 之外的 R103 逻辑新问题。
- **手动 5-2 vs 自然 5-1 的区别**：`naturalBegin` 要求 `SimulationClockTick>0`；SeekTo 手工路径 clock0 → 不走播种。因此既有 selftest/探针的 `--start-phase=chooser` / 手动 age25 契约不变；但自然 5-1 必走 `SimulationClockTick>0` 播种分支 → 命中 §1。

## 3. 音频面

- R103 diff 不新增任何 `PlayFoley/PlaySample/PlayMusic` 或 RNG 调用；只改 chooser UI 的 tick 来源（`AdvanceChooserTick` 原逻辑未动）。自然 chooser+30（5-2 800/1280 官方与 scratch 逐帧）`cueBad=0`（`rt.Audio.CueLog.Count` 不增；R103 修改本身无新音效）。R49 5-1 144/0 内既有音频断言双窗 PASS。
- 暂停恢复路径：菜单按钮按下产生既有 `gravebutton` / 恢复后 cue +1（`opened/pause held cues=2 → resumed cues=3`），不属新音频调用；恢复后预览/UI 不跳钟。
- §1 的 5-1 早期点击导致 `+1 tap`（`cuesDelta=1`）是同一条前期可交互 bug 的后果，并非独立音频缺陷。
- 本席全部 `--mute`，未做听感/录波；未宣称全音频矩阵；**本轮无新音频 FAIL**。

## 4. 诚实边界 / 未做

- 只新增本报告；未改 production/test/data、未 commit。开工 `git status --short` 为空；收尾仅见并行席 `docs\INDEPENDENT_W5_M2_REVIEW14_DATA_R141.md`、`…VISUAL_R141.md` 与本报告（未跟踪）。
- **未跑**：本席 scratch 1280-Wide（lead “不再扩跑”收束令）；未做 5-1 自然 1280 复现（800c 已实锤；两窗共用同一 `_chooserUiClockTick` 逻辑，官方双窗 5-2/5-1 边界均绿）。未重扫 pre-4-1/W4 旧全量（4-1 等 Dave-shift 关仅代码层提示，不冒充实跑）；未重开 W5 finished-adventure replay；未验 5-3..5-10；未 fresh 跑 golden/selftest/validate-data/capability（非本轮机制席必须；不引用作者数字冒充实跑）；未自然手打 20 波/未通关。
- **探针迭代自误（不引用为产品 FAIL）**：`w5r14m_800` 13/8 与 `w5r14m_800b` 16/5：其中 4 条是探针断言过严（把帧粒度下的 @age≥25@ 断言成 @age==25@；hitch 的 state 切片从 samples.Skip(4) 错位成 16 个非 Chooser 样本；altseed 设 TimeScale=0 后 await 期间多走 1 tick 而仍对比旧 last sample 否则 modelOk=False）。修探针后最终 `w5r14m_800c` = 17/4，**仅 01A–01D 四条同一产品 FAIL**。`w5r14m_800`/800b 的其它失败不作为证据。
- 未对“未改 diff”的其它子代理报告作交叉阅读。

## 5. 复现 / 证据索引

`@powershell
# 官方（locale-neutral 副本 r8mech 与 R11–R13 mech 同：仅比通用 runner 少 --locale/--lang，避免 R93 CN 段被 en 覆盖的历史 OBS）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r14mech_official_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r14mech_official_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r14mech_m1_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun-r8mech.ps1 -Tag w5r14mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
Set-Location D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo

# 本席 scratch（工程 = work\w5-m2-review14-mech-r141\scratchproj；先 dotnet build PVZGodotZP.csproj -c Debug --nologo）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review14-mech-r141\run-scratch14.ps1 -Tag w5r14m_800c -Res 800x600 -TimeoutSec 300    # 17/4；4 fail=01A–01D
`@

**关键文件 SHA256（相对 `D:\all\项目\DSH工作区`）**
- 官方：`runs\w5r14mech_official_800\run.log` F2D693A8F07AE7FEDEC0AD2B24F8BE03B184A16116A19125F82B9B773AE87884（3360 行/506187 B）；`runs\w5r14mech_official_1280\run.log` 73C83D7660AF67C0E28A214B752E7542A75F377E869D9AC7DD558F271025DF4D（3364 行）；`runs\w5r14mech_m1_800\run.log` 6F31199E6C14C7D7D1265875EF53ECC38EA6E9D47636E8B703F2D4C0A40F1032（3094 行）；`runs\w5r14mech_m1_1280\run.log` 452737B071B4570DDCAC06F0FA3543823F85EAF433BE308A7349120448CBA659（3091 行）；`runs\w5r14mech_official_800\build.log` 0 warning/0 error。
- 本席：`runs\w5r14m_800c\run.log` E60E9864CA616361ED466F2C6ACFEA915415FED32BE62AA056C95A4571EDFF1B（1710 行/309398 B）；`runs\w5r14m_800b\run.log` 98804DB5A55292789FEB35B7A6DF47E994E2BD28A2E1F3F6F18EDC28B3A0141C（1713 行）；`work\w5r14mech_core.out` D72FE799970AED2E755428B2D3BC16DAD3E06A9804D1F015A754E21D0EC2D8B2（334 B）。
- 探针/runner：`work\w5-m2-review14-mech-r141\scratchproj\src\Dev\W5Review14MechProbe.cs` FA614AA4F50AA0F3F241C6EC21C710B050ED9D1D5C5727F1D296EA977005B173（55668 B）；`…\W5Review14MechProbe.tscn`；`…\run-scratch14.ps1` 927698DAD06072DD47E9D4CE2B34E0FB1BFA8959908AC4391EE76A2D448135D4（3236 B）；`…\scratch-build.log` 7EAE7E2EBD1CEEAFB0086A8E18D668141F2084C8423000E8C54E62A2725C5371（325 行，0 error/157 warning）。
- 主仓锚（HEAD 65dfca7）：`src\Level\LevelScene.SeedChooser.cs:203-211`（naturalBegin 播种公式，缺口）、`:422-455`（UpdateChooserClock 差量）、`:815`（pointer-down 只 gate UI phase）、`:1181`（Confirm Phase 门）、`:1196-1199`（confirm delay 已用 DaveShiftTicks）；`src\Level\LevelRuntime.cs:366`（SimulationClockTick）、`:825-834`（ChooserEntryTick/ChooserSlideOnDue 用 EffectiveCutsceneTick）；`src\Level\LevelRuntime.Dave.cs:197,454`（EffectiveCutsceneTick、DaveShift=2500）；`src\Level\LevelRuntime.Advance.cs:15-27,49-56`（Advance/Chooser preview-only）。

**最终判定：W5-M2 第十四轮机制 / 音频席，审定 HEAD `65dfca7`，首通范围：FAIL — 新 FAIL=1（`W5M2-R14-MECH-01`：R103 `BeginChooser` 播种用原始 TimelineTick，5-1 DaveShift=2500 时 25-tick 滑入被整段跳过，首个 UI 帧已 age25/Interactive/offY0 且 Phase 仍 Intro；约 25 tick 内 12 个采样帧 `Intro/Interactive`、`slidingInSamples=0`；真实种子点击被接受（bank0→1、sceneSelection0→1、+1 tap cue），首 PhaseChooser 帧 age=50 而非 25。800×600 `w5r14m_800c` `:176-184` 为证。R103 对 R13 的 5-2 单钟修复全绿（官方双窗 131/0、R49 双窗 144/0、Core 1960/0、scratch 800c 17/4 其中 4 fail 全为本条），不抵消本条。未改 production/test、未 commit；仓内仅新增本文件。**
