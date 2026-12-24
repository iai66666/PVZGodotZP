# W5-M2 第十五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review15-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review15`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`157ca6768d2a4b26f4474187de9dedf1b59706aa`（`157ca67`，R104 BeginChooser DaveShift/overshoot/click gate 修）。开工 `git status --porcelain` 为空；落盘时另有并行席 `docs\INDEPENDENT_W5_M2_REVIEW15_MECH_R141.md`（非本席改动）。本席未改 production/test/data、未 commit，仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的均相对此根）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0 摘要、§2.1 逐关表、§2.2 卡池、§8 未证（首通范围、finished-adventure replay deferred）；`W5_M2_R93..R104.md` 标题/结论与 R101–R104 关键内容（R103、R104 详读）；`INDEPENDENT_W5_M2_REVIEW1..14_{VISUAL,DATA,MECH}_R141.md` 逐轮最终判定，R14 MECH/DATA FAIL 全文与 R14 VISUAL 全文；`W5_M1_R49..R93.md` 各轮标题速览；HEAD `src\Level\LevelScene.SeedChooser.cs`（BeginChooser/UpdateChooserClock/DrawChooser/pointer gates）、`LevelRuntime.cs`、`LevelRuntime.Advance.cs`、`LevelRuntime.Dave.cs`、`Core\SeedChooserLayout.cs`、`LevelScene.cs`（_Process/_GuiInput）。
> 范围：只验 5-2 / 5-1 / 近期改动（R104 为主）；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 之前与第四大关旧全量。**受 lead 两次收束令（“尽快收敛落报告”“立即落盘最终报告；不再扩跑”）限制，本席只完成了 800×600 的 fresh 独立探针；1280×720-Wide 与官方双窗 fresh 未跑。详见 §0/§5。**

## 0. 结论（先给 lead）

**限域通过（仅 800×600 fresh 真窗 + 原版/源码静态对照）— 未发现新的视觉 / 坐标 / 宽屏产品 FAIL；R104 的 5-1 DaveShift 滑入修与 5-2 单帧 overshoot 修在 800×600 独立实窗均成立。因 lead 收束，1280×720-Wide 与官方双窗 fresh 未执行：双窗复验未完成，本席不宣称产品级 PASS，也不把未跑当 PASS。**

- **已执行且全绿（800×600，新 seed 20261315，Windows 真实窗口）**：本席 fresh scratch 探针 `W5Review15VisualProbe` 6 个场景。校验项除 20 条本席探针 oracle 自身缺陷外，所有产品行为断言均 PASS（详见 §3、§4）；其中 R104 相关关键断言全部 PASS：
  - 5-2 单帧 `_Process(0.30)` 从 SeekTo3970 直接跨滑入+入 Chooser+overshoot：`Phase=Chooser / Tick=425 / Timeline=4250 / clock=30 / ChooserEntrySimClockTick=28 / age=27=clock−slideStartClock(3) / UI=Interactive / offY=0 / elapsed=427`；再 +0.01：`clock=31 / age=28 / elapsed=428`（不是旧公式的 25）。
  - 5-2 `Engine.TimeScale=20` 从 tick0 自然：首可见 UI `clock=424 / age=24 / SlidingIn / offY=0.034`；首 Chooser 帧 `clock=524 / age=124 / Interactive / EntryClock=425 / offY=0 / Tick=425 / Timeline=4250`（overshoot `age−25=99`，旧公式会是 25）；所有可见样本 `age==clock−400`，audit `badAlign=0 badState=0 earlyInter=0 introAt25=0 entries=1`。
  - 5-1 首通自然（Level41 池33，DaveShift=2500，实际用 `AdvanceDaveDialogue` 点掉 4 条）：首可见 chooser UI `TL=6500 / Effective=4000 / clock=651 / age=0 / UI=SlidingIn / offY=516 / bankOff=−87 / menuOff=−50`；此后 Intro 内 `SlidingIn age0..24`、`age==clock−slideStartClock(651)`、`age==(Effective−4000)/10`、offY/bankOff/menuOff/startY 全部等于独立 EASE_IN_OUT oracle；首个 Chooser 帧 `TL=6750 / Eff=4250 / Tick=676 / EntryClock=676=651+25 / clock=677 / age=26 / Interactive / offY=0`；整段自然运行 `badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0`。**R103 的 age25/Interactive 提前跳转与 +25 领先不再复现。**
  - 5-1 滑入中真实指针：`age=18` 时直接 `HandleChooserPointerDown` 返回 false，真实窗口左键按下/抬起（`Input.ParseInputEvent`）在此时绘制的 SUNFLOWER 槽中心被拒，`bank=0 / selection=0 / state=InChooser / cuesDelta=0 / Phase=Intro / UI=SlidingIn`；交接后同一中心真实左键：`bank 0→1 / selection=[SUNFLOWER] / state=FlyingToBank / cuesDelta=1`，真实 hover 也给出非空 tooltip；飞行 25 tick 后 `InBank / bank=1`。
  - 5-1 从自然状态逐 `_Process(0.01)` 的 25 个单 tick：`TL6500..6740 / age0..24` 每个 age 恰一次，`offY/bankOff/menuOff/startY` 与独立双 smoothstep oracle 完全一致（`slideBad=0`）；`TL6750` 那 tick：`Tick=675 / clock=675 / age=25 / PhaseChooser / Interactive / EntryClock=675 / offY=0`；下一 tick `clock=676 / age=26`。
  - 5-2 自然 `TimeScale=1` 对照（无 Dave）：262 样本，首可见 UI `clock=401 / age=1 / SlidingIn / offY=515.966`，首 Chooser `clock=425 / age=25`，audit 全 0，`seen=24 entries=1`，`elapsed==clock` 全帧；最终 `clock=456 / age=56`。
- **未执行（不得计 PASS）**：1280×720-Wide 及第三窗 1024×768 的独立探针；官方 `R93W5M2Probe` 双窗 fresh（作者 R104 自报 136/0，未由本席复跑）；官方 `R49W5M1Probe` 5-1 边界双窗 fresh（作者自报 144/0）；主仓 build / Core / golden / selftest / validate / gates / capability。
- **原始日志不是全绿**：`runs\w5r15vis_natural_800\run.log` SUMMARY 为 `pass=37 fail=20`（exit=1）。20 条 raw FAIL 全部经原文/截图逐条判为**本席探针 oracle 缺陷**（17 条像素带选择器取错 + 3 条把 `rt.Tick`/clock 硬编码为 675）；产品断言不含这些假 FAIL。逐条见 §4。lead 收束后未重跑“修正探针版”，不隐藏 raw 37/20。

| 本轮实际 fresh 检查（HEAD 157ca67） | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| scratch build `PVZGodotZP.csproj -c Debug` | exit0；0 error / 165 warning；14.66 s | `work\w5-m2-review15-visual-r141\scratch-build.log`；SHA256 `B805DC26…1B1EA` |
| 独立 scratch 探针 800×600（seed 20261315，Windows 真窗） | exit1；raw **37 pass / 20 fail**（20 全为本席 oracle 缺陷，§4）；21 PNG；2152 行 | `runs\w5r15vis_natural_800\run.log`（SHA256 `63686EF9…D0861`）；`:1742` SUMMARY |
| 官方 R93W5M2Probe / R49W5M1Probe 双窗 fresh | **未跑**（lead 收束） | — |
| 1280×720-Wide / 1024×768 独立探针 | **未跑**（lead 收束） | — |
| **新视觉 / 坐标 / 宽屏产品 FAIL** | **0（仅 800×600 已执行范围）** | — |

## 1. 只读边界 / HEAD / R104 改动核对

- 开工 `git status --porcelain` 为空；HEAD=`157ca6768d2a4b26f4474187de9dedf1b59706aa`；`git diff --stat` 为空。落盘时 `git status --porcelain` 仅 `?? docs/INDEPENDENT_W5_M2_REVIEW15_MECH_R141.md`（并行席）与本文件。未改 production/test/data，未 commit。
- `git diff 5c86764..157ca67 --stat`：`docs\W5_M2_R103.md`（+2 更正指针）、新增 `docs\W5_M2_R104.md`（53）、`src\Dev\R93W5M2Probe.cs`（+99 作者探针检查）、`src\Level\LevelRuntime.Advance.cs`（+3）、`src\Level\LevelRuntime.cs`（+3）、`src\Level\LevelScene.SeedChooser.cs`（+25/−6）。无 data/资源/旧关/旧测试改动。
- HEAD 代码锚：`src\Level\LevelRuntime.cs:366-369` 新增只读 `ChooserEntrySimClockTick`；`LevelRuntime.Advance.cs:134,279,546` 三处 Phase→Chooser 赋值前记录 `_clock.Tick`；`LevelScene.SeedChooser.cs:206-228` 自然播种：`Phase==Chooser` 用 `SlideTicks25 + max(0,SimulationClockTick−ChooserEntrySimClockTick)`，`Phase==Intro` 用 `clamp((EffectiveCutsceneTick−4000)/10,0,25)`；`:831-833` pointer-down 同时要求 `_chooserUiPhase==Interactive && _runtime.Phase==Chooser`；`:463-470` 仍由同一 `SimulationClockTick` 差量推进；`:497-500` age≥25 → Interactive。
- 原版锚沿用已核链：`CutScene.cpp:1126-1133` 滑入窗口 4000+mCrazyDaveTime..4250+mCrazyDaveTime；`CutScene.cpp:1344,1412`；`Board.cpp:5659-5661,5721-5729`；`Zombie.cpp:1389-1396`。本席未新引原版改动。
- scratch=`work\w5-m2-review15-visual-r141\scratchproj`（R14 visual scratch 复制后主仓 HEAD `src` 覆盖；仅 scratch 内新增 `src\Dev\W5Review15VisualProbe.cs/.tscn`，旧 scratch probes 保留）。主仓 `src` 848 个 .cs/.json/.gd/.tscn 中 844 个源码文件与 scratch 逐 SHA256 相同；3 处差+1 缺全部是 `Core\obj\*` 构建中间产物。
- 只读核对：`git log --oneline -3` = 157ca67 / 5c86764 / 65dfca7。

## 2. 新角度 / 方法与探头环境

- **新 seed 20261315**（R14 用 20261314；作者用 20261277；前 14 轮未用）。profile：5-2 = Level42 + 解锁 seed≤33 + SHOVEL（池 34，required 6，无 FLOWER_POT 之前已含全部 0..33）；5-1 = Level41 + 解锁 seed≤32 + SHOVEL（池 33，无 FLOWER_POT）；`AdventureFinished=false, Purchases=0, Coins=0, Language=en`；`--mute`。
- 真实窗口：`R15V ENV ... window=800x600 requested=800x600 visible=800x600 expectedVisible=800x600 offset=(0,0) wantOffset=(0,0) scale=1 wide=False display=Windows`（run.log:14）。
- 独立 oracle：探针内重写双 smoothstep `s=t*t*(3−2t); s=s*s*(3−2s)`，`panelOffY=516*(1−ease(age/25))`（按 `AnimateCurve` 端点：age≤0→516, age≥25→0），`bankOffY −87→0`、`menuOffY −50→−10`、`StartY=545+offY`；与产品内部读数逐 tick 比对。**像素 oracle 另有缺陷，见 §4。**
- 六个场景（按执行顺序）：
  - **D52**：5-2 SeekTo3970 → 单次直接 `scene._Process(0.30)`（确定 hitch 跨整窗+9 tick overshoot）→ `+0.01`；截图并验像素带。
  - **M52**：5-2 SeekTo3970 → `_Process(0.10)` 落滑入中（age7）→ `_Process(0.15)` 到 age22 → 三次 `+0.01` 到 23/24/25→Chooser → `+0.01` 到 26；age7/22 截图。
  - **T20**：5-2 从 tick0 自然（AddChild 前 `Engine.TimeScale=20`，不 seek/不 helper），只 `await ProcessFrame`，到 Chooser 后 +25 tick；首可见/首 Chooser 截图。
  - **N52**：5-2 从 tick0 自然 TimeScale=1 对照；首可见/中段 age17/首 Chooser 截图。
  - **N51**：5-1 首通从 tick0 自然 TimeScale=1；`rt.DaveDialogueActive` 时只调用玩家同入口 `rt.AdvanceDaveDialogue()`（4 次）；只 `await ProcessFrame`。首可见、滑入中 age18、首 Chooser 截图；age18 时做直接 handler + 真实 `Input.ParseInputEvent` 左键（绘制槽位中心）；首 Chooser 后真实 hover/真实左键选 SUNFLOWER、跟到 InBank、最后 5 帧。
  - **T51**：同 5-1 首通自然跑到 TL≥6440 后 `Engine.TimeScale=0` 冻结，再逐次直接 `_Process(0.01)` 从自然状态重放整段滑入（不 seek、不改状态），取 age0..24 每 tick；在 age 0,1,4,8,12,16,20,24,25 截 9 张图并做像素测量；到 Chooser 后再 +1 tick（age26）。
- 源码快照与行号均基于 HEAD 157ca67；日志行号 `runs\w5r15vis_natural_800\run.log`。

## 3. 800×600 fresh 实窗结果（关键数字）

### 3.1 5-2 单帧跨整窗 / overshoot（D52、M52）

- D52 基线 `SeekTo3970`：`Intro / Tick397 / TL3970 / Eff3970 / clock0 / age0 / UI None / elapsed397`（`D52-1` PASS，`run.log:88`）。`_Process(0.30)` 后（`:97`）：`Phase=Chooser ui=Interactive tick=425 tl=4250 eff=4250 clock=30 age=27 uiClock=30 offY=0 bankOff=0 menuOff=-10 startY=545 menuY=-10 elapsed=427 timer=20 alt=64 entryClock=28 daveShift=0 pool=34`。再 `+0.01`（`:98`）：`clock=31 age=28 uiClock=31 elapsed=428 tick=425`。→ R104 的 PhaseChooser 分支把同帧 entry 后 2 个 preview-only tick 计入：`25+(30−28)=27=30−3`。
- M52：`_Process(0.10)` 从3970（`:247`）→ `Intro tick=407 tl=4070 eff=4070 clock=10 age=7 uiClock=10 offY=466.577 bankOff=-78.667 menuOff=-46.169 startY=1011.577 menuY=-46.169 elapsed=407`；独立 oracle：`oraclePanel7=466.577 oracleBank7=-78.667 oracleMenu7=-46.169`。`_Process(0.15)`（`:320`）→ `tick422 tl4220 clock25 age22 offY=2.38=oracle(22)`。三次 `+0.01`（`:329`）：`clock26 age23 tl4230 SlidingIn / clock27 age24 tl4240 SlidingIn offY=0.034 / clock28 age25 tick425 tl4250 PhaseChooser Interactive offY0 elapsed425 entryClock28 Battle0`；再 `+0.01`：`clock29 age26 elapsed426 tick425 tl4250 Battle0`。R104 的 Intro 分支 `(Eff−4000)/10` 对 4070→7、4220→22、4240→24 全部成立。
- 截图：`w5r15vis_natural_800_52_overshoot_after_030.png`、`..._52_midslide_age07.png`、`..._52_midslide_age22.png`（800×600，已保存）。

### 3.2 5-2 TimeScale=20 自然 tick0（T20，R104 overshoot 的主证）

- `R15V T20-1..5 PASS`（`:501-505`）；18 个采样。首可见 chooser UI i12：`phase=Intro ui=SlidingIn tick=424 tl=4240 eff=4240 clock=424 age=24 offY=0.034 bankOff=-0.006 menuOff=-10.003 elapsed=424`。首 Chooser 帧 i14（`:504`）：`phase=Chooser ui=Interactive tick=425 tl=4250 eff=4250 clock=524 age=124 uiClock=524 offY=0 bankOff=0 menuOff=-10 elapsed=524 timer=123 alt=14 entryClock=425`。`overshoot=age−25=99`；旧公式只会给 25（−99），R104 的 `25+(524−425)=124` 正确。
- `T20-3`：所有可见样本 `Age==SimClock.Tick−400`（slideStartClock=400，时间线=clock*10 从0开始）；`badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badAgeNeg=0`；`seen=6`。`T20-5`：全部样本 `elapsed==SimClock.Tick`（`badElapsed=0`），Chooser 后 runtime 冻结 `Tick425/TL4250/Battle0`，最终 i17 `clock=724 age=324 ui=Interactive offY=0`。
- 截图 `..._52_ts20_first_visible.png`（age124）与 `..._52_ts20_first_chooser.png`。

### 3.3 5-2 TimeScale=1 自然 tick0 对照（N52）

- `R15V N52-1..6 PASS`（`:922-927`）；262 个采样（`seen=24`）。i0 `tick=0 tl=0 clock=0`；首可见 UI i238：`phase=Intro ui=SlidingIn tick=401 tl=4010 eff=4010 clock=401 age=1 uiClock=401 offY=515.966 bankOff=-86.994 menuOff=-49.997 startY=1060.966`，独立 oracle 完全同值。中段 age17 `offY=75.84036`；首 Chooser i244：`clock=425 age=25 Interactive tick425 tl4250 Battle0 offY0 EntryClock425`；最终 i261 `clock=456 age=56 ui=Interactive tick425 tl4250 Battle0`。`badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badElapsed=0`。

### 3.4 5-1 首通自然 DaveShift=2500（N51，R104 主证）

- `N51-1..3、6、7a、7b、7c、8、9 PASS`；3 条 raw FAIL（N51-4/5/7c）只是本席把 `rt.Tick` 硬编码为 675（实为 676），见 §4。日志 `:1510-1517`。
- 场景确为 5-1 首通自然：`clicks=4 dialogueFrames=1 daveShift=2500 pool=33 req=6`、无 FLOWER_POT、n=411。i0 `phase=Intro ui=None tick=0 tl=0 clock=0`（注：probe 首采样时 Dave 已被本帧清掉，`daveShift=2500`）。
- 首个可见 chooser UI i388（`:1511`）：`phase=Intro ui=SlidingIn tick=651 tl=6500 eff=4000 clock=651 uiClock=651 age=0 offY=516 bankOff=-87 menuOff=-50 startY=1061 menuY=-50 elapsed=651 timer=173 alt=10 entryClock=0 daveShift=2500 pool=33`。→ R104 的 Effective 分支给出 age0/SlidingIn/offY516；R103 的旧 bug（age25/Interactive/offY0）不再出现。
- Intro 内可见 UI 共 5 个采样（`uiIntro=5`）；`introBad=0`：每帧 `SlidingIn`、`age0..24`、`Effective=4000+10*age`、`age==clock−651`、offY/bankOff/menuOff/startY 与 oracle 同值；`audit badAlign=0 badState=0 earlyInter=0 introAt25=0 badAgeNeg=0`。
- 首 PhaseChooser 帧 i393（`:1513` 原文）：`phase=Chooser ui=Interactive tick=676 tl=6750 eff=4250 clock=677 uiClock=677 age=26 offY=0 bankOff=0 menuOff=-10 startY=545 menuY=-10 elapsed=677 timer=147 alt=0 entryClock=676 daveShift=2500 pool=33`。`slideStartClock=firstUi.ClockTick−Age=651`，`EntryClock=676=651+25`，`age=26=677−651`（同帧入 Chooser 后恰多 1 个 preview-only tick，正确）；不再旧 bug 的 age51 或 +25 领先。
- 全自然运行 audit（`:1512` 等）：`seen=23 badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badAgeNeg=0 firstBad=`；Chooser 内 `Tick676/TL6750/Battle0` 冻结，最终 i410 `clock=705 age=54 ui=Interactive tick=676 tl=6750 battle=0 offY=0`。`N51-9`：411 帧 `Δelapsed==ΔSimClock.Tick`，`deltaBad=0 absBad=0`（5-1 自然 `elapsed==clock`）。
- 滑入中真实门（age18，`:1085`）：`offY=49.423`，绘制槽位中心 `drawn=(100,212.423)`；直接 `HandleChooserPointerDown(drawn)` 返回 `False`；真实窗口左键按下+抬起后 `bankAfter=0 state=InChooser realRejected=True cuesDelta=0 phase=Intro ui=SlidingIn`。→ R104 双重门（UI Interactive + runtime PhaseChooser）生效；旧 bug 的早期选卡不可复现。
- 交接后（`:1515/:1095`）：hover `center=(100,163) ptr=(100,163) tip=(37.5,198,125,39) ui=Interactive phase=Chooser age=28`（非空 tooltip）；真实左键 `bank=1 sel=[SUNFLOWER] state=FlyingToBank phase=Chooser ui=Interactive age=28 cuesDelta=1`；跟到落地 `afterPickAge=53 state=InBank bank=1`（飞行 25 tick：28→53）；最终 `N51-7c` 的布尔（landed/state/bank/phase/TL/UI/age）全真，唯一失败是 `tick==675` 的硬编码。
- 截图：`..._51_first_sliding.png`（age0）、`..._51_midslide.png`（age18，已目检：面板自底部滑入，标题/网格/底部 LET'S ROCK 仍部分出屏）、`..._51_first_chooser.png`、`..._51_after_pick.png`。`51_first_chooser` 截图上的 Sun-shroom tooltip 是探针前一步把真实指针留在旧绘制中心 (100,212) 所致——面板滑上后该坐标落在 Sun-shroom 卡上，属正常 hover，不是错位。

### 3.5 5-1 逐 tick 重放与像素带（T51）

- `T51-0..4 PASS`（`:1735-1738`）；`T51-1`：基线 `tick645 tl6450 eff3950 clock645 ui=None`；第一次 `_Process(0.01)` 到 `TL6500/Eff4000/clock650/age0/SlidingIn/offY516/bankOff−87/menuOff−50/startY1061`；`ages=[0..24]` 每个一次；`slideStartClock=650`。
- `T51-2`：`slideBad=0 introCount=25`：每个 age 的 `Age==(TL−6500)/10`、`Effective=4000+10·age`、`clock==650+age`、offY/bankOff/menuOff/startY 全部等于独立双 smoothstep oracle（每 tick）。
- `T51-3`：`TL6750/Tick675/clock675/age25/PhaseChooser/Interactive/offY0/bankOff0/menuOff−10/EntryClock675/Battle0`；`T51-4`：下一 tick `clock676/age26/TL6750/Tick675/Interactive/offY0/elapsed+1`。→ 单 tick 路径不产生 overshoot，与 D52/T20 的跨 tick 公式一致。
- 9 张截图（age 0,1,4,8,12,16,20,24,25）已保存；像素测量见 §4.1。已目检 `51_tick_age16.png`：面板顶约在 y≈196，标题/网格随 age16 的位移整体位于下方（与 `offY=108.535`、`top=195.535` 一致），无错位/白边/残影。

## 4. raw FAIL=20 的逐类裁决（全是本席探针 oracle 缺陷，非产品 FAIL）

### 4.1 17 条像素检查 raw FAIL：`PixelCheck` 取了 `bands[^1]`（最下方深色带），不是预测的顶端带

探针 `DarkBands` 会返回画面里所有“x∈30..440 多数像素较暗”的连续行；面板内部有大量深色内容行（图标/边框/文字），所以 `bands[^1]` 经常是面板内部行，而不是预测顶边。重读同一条日志里的全量 `bands`：预测的物理顶边 `predTopPhys=(87+offY)*scale` 落在某个检测带内（±1.5 px）的有：D52‑5/`pred87`∈[84..87]；M52‑2 `553.577`∈[554..554]；M52‑4 `89.38`∈[89..89]；T20‑PIX1/PIX2 `87`∈[84..87]；N52‑PIX1 `494.465`∈[494..494]、PIX2 `116.459`∈[116..116]、PIX3 `87`∈[84..87]；N51‑PIX1 `527.16`∈[527..527]、PIX2 `136.423`∈[136..136]、PIX3 `87`∈[84..87]；T51 age4 `596.047`∈[596..596]、age8 `527.16`∈[527..527]、age12 `368.18`∈[368..368]、age20 `102.582`∈[103..103]、age24 `87.034`∈[84..87]、age25 `87`∈[84..87]。共 **16/17** 条 raw FAIL 的预测顶边就在日志 bands 内。

- 余下 1 条：**T51 age16**，`offY=108.535 predTopPhys=195.535`，bands 列表不含 195/196（顶边像素未达深色阈值 `R<120,G<80,B<60`；原图 x=200：y=195 为 `(166,58,46)` 屋顶、y=196 为 `(124,55,20)` 面板边框、y=200 为 `(143,67,27)` 面板底色）。即顶边实测≈196，与预测 195.535 相符（≤1 px）；已直接目检 `51_tick_age16.png` 确认（面板标题/整体下移、上沿约 y≈196，无其他异常）。这是阈值问题，不是错位。
- T51 age0/age1 `predTopPhys=603/602.966 > 600−3`：PixelCheck 按设计只 `PIXEL_SKIP` 不参与 Check（这两条是 PIXEL_SKIP 行，不在 20 FAIL 内）；age0 bands 空（整块在屏下），age1 bands 空（顶边仍在屏下）。age2/3 未采样截图（未做像素测量，不计 PASS）。
- 这 17 条 raw FAIL 的布尔在 `PixelCheck` 里已写成 FAIL，故日志 SUMMARY 37/20 保留原样；**本席未修改探针/未重跑修正版**（lead 即时收束）。上表“预测顶边∈bands”为读同一日志原文的复核。

### 4.2 3 条状态 raw FAIL（N51‑4/5/7c）：本席把 `rt.Tick` 硬编码 675、clock==TL/10，5‑1 首通 Dave 对话期有 1 个 clock tick 是 Timeline 冻结的（clock 比 TL/10 多 1 tick）

- 实测 800×600 自然首通不是 `clock==TL/10`：`N51` 首可见 UI i388 `tick=651 tl=6500 eff=4000 clock=651 age0`；首 Chooser i393 `tick=676 tl=6750 eff=4250 clock=677 age=26 entryClock=676`。即 `slideStartClock=651=650+1`（DaveDialogue 期间 clock 推进而 Timeline 冻结 1 tick；后续采样中另有 1 tick 差，最终 `tick=676=clock677−1`）。`EntryClock=676=slideStartClock+25`、`age=26=677−651` 全部自洽。
- 这三条断言的其余条件（PhaseChooser/TL6750/Eff4250/Battle0/UI Interactive/age==clock−slideStartClock/offY0/EntryClock/landed/InBank/bank1）全为真；`N51 audit` 的 `badAlign=0 BadState=0 earlyInter=0 entries=1 monoBad=0` 也全 0。只是 `Tick==675`（应为动态 `EntryClock`）失败。**这不是产品偏差：R104 的播种用 SimClock 与 Effective，实测对齐；`T51` 在同一 HEAD、同一窗口从自然状态逐 tick 重放（无对话消耗）得到 slideStartClock=650、首 Chooser `Tick=675/clock=675/age=25`，也一致。**
- 给后续 round 的探针教训：只验 `age == SimClock.Tick − slideStartClock`（slideStartClock 由首个可见 UI 帧反推）与 `EntryClock==slideStartClock+25`，不要硬编码 `clock==TL/10` 或 `Tick==675`（5-1 首通 Dave 对话可冻结 Timeline）。

## 5. 未做 / 诚实边界

- **未执行**：1280×720-Wide、1024×768 第三窗的独立探针；官方 `R93W5M2Probe` 双窗 fresh；官方 `R49W5M1Probe` 5-1 边界双窗 fresh；主仓 `dotnet build`、Core、golden、selftest、validate-data、CoordinateGate、LevelIdGate、capability。**故本报告不能作为双窗/产品级 PASS 结论**；双窗复验仍待下一轮或由 lead 用其它席证据裁决。作者 R104 自报 136/0 ×2、144/0 ×2 本席仅阅读未复查。
- 未做音频听感/录波、未自然打穿 20 波/10 波；未验 W5 finished replay/pool49（W5_SCOPE/R96 明确 deferred）；未重扫 4-1 前/W4 旧全量；未做 CN/HD/全屏/其它窗口。
- 截图：800×600 的 21 张已保存；实际目检了 `51_tick_age16.png`、`51_midslide.png`、`51_first_chooser.png`（以及仅作参照的 R14 官方 `01_chooser34_flowerpot` 800/1280、`01c...bungee` 等旧轮图，非本轮证据）。未逐张目检 21 张。像素扫描/带检测只在本轮 800 跑；未在 Wide 复做。
- 本席的 20 raw FAIL 未以“修探针重跑”消解；报告按原文披露 37/20 与复核过程。探针源码/日志保留供下一轮直接修正 `PixelCheck` 与 N51 Tick 断言后重跑双窗。

## 6. 复现命令 / 证据索引

```powershell
# scratch 构建（仅仓外 scratch；主仓未 build）
cd D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141
dotnet build scratchproj\PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly *> scratch-build.log
# 唯一 fresh 实窗运行（800×600，seed 20261315；探针源码内常量 Seed=20261315）
pwsh -NoProfile -File .\run-scratch15vis.ps1 -Tag w5r15vis_natural_800 -Resolution 800x600 -NoBuild -TimeoutSec 300
```

| 证据 | 关键值 / 路径（相对 `D:\all\项目\DSH工作区`） |
| --- | --- |
| 独立探针 800 日志 | `runs\w5r15vis_natural_800\run.log`；2152 行；SHA256 `63686EF9C41E8922095FD1AEB53B2035628580DE389ADB9EFDBDCFD4531D0861`；SUMMARY `:1742` `pass=37 fail=20`；ENV `:14` |
| 探针关键 PASS 行 | D52 `:97-98`；M52 `:247,320,329`；T20 `:501-505`；N52 `:924-926`；N51 `:1085,1095,1510-1512,1515,1517`；T51 `:1735-1738` |
| 探针 raw FAIL 行 | N51-4 `:1513`；N51-5 `:1514`；N51-7c `:1516`；17 条像素 FAIL 见 `run.log` 中 `R15V FAIL ...PIX`（与 `R15V PIXEL` 相邻） |
| 探针/runner 源码 hashes | `work\w5-m2-review15-visual-r141\scratchproj\src\Dev\W5Review15VisualProbe.cs` SHA256 `5E024FCF5E8787633F3B26AB4CC5F0414E3B6EDA7C4A789A5C8947303726E3A4`；`.tscn` `19C15C7D5945FE39A1B097C2F67F70B09E99387B74FD7AEF6688B2C36C3CFDA0`；`run-scratch15vis.ps1` `B8ED1FCF111581F2E08A65671B4ED8C3AA92AB885E23A89CB5FA410473212EF3` |
| build | `work\w5-m2-review15-visual-r141\scratch-build.log`（0 err / 165 warn / 14.66 s）SHA256 `B805DC2620AFF556AC45AD82E37C4355CC4095719E60507D68943D24DA01B1EA` |
| 截图（800，21 张） | `runs\w5r15vis_natural_800\w5r15vis_natural_800_*.png`：`52_overshoot_after_030`、`52_midslide_age07`、`52_midslide_age22`、`52_ts20_first_visible`、`52_ts20_first_chooser`、`52_natural_first_slidein`、`52_natural_midslide`、`52_natural_first_chooser`、`51_first_sliding`、`51_midslide`、`51_first_chooser`、`51_after_pick`、`51_tick_age{00,01,04,08,12,16,20,24,25_chooser}` |
| 只读状态 | HEAD `157ca6768d2a4b26f4474187de9dedf1b59706aa`；`git diff --stat` 空；开工 status 空；落盘仅本文件 + 并行席 MECH 文件未跟踪；scratch src 与主仓 844 个源码文件 SHA256 同（仅 Core/obj 中间产物差 3+缺1） |

## 7. 最终判定

**W5-M2 第十五轮视觉 / 坐标 / 宽屏席，审定 HEAD `157ca67`，首通范围：限域通过（仅 800×600 fresh 独立实窗 + 源码对照）——新视觉 / 坐标 / 宽屏产品 FAIL = 0；R104 的 `BeginChooser` EffectiveCutsceneTick 播种、同帧 entry 后 overshoot 计数、pointer Phase 门在 800×600 自然 5-1（DaveShift2500）/5-2（TimeScale20、单帧0.30）路径上均独立复验成立（5-1 由旧 age25 跳转修为 age0 SlidingIn→25 ticks→age25；5-2 overshoot 实测 age124=clock524−400）。双窗（1280×720-Wide）与官方 fresh 未执行（lead 收束），双窗复验未完成，本席不给产品级 PASS、不计新 FAIL；未改 production/test/data、未 commit，仓内只新增本文件。**
