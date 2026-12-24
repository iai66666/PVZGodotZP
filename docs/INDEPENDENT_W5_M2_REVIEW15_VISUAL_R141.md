# W5-M2 第十五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review15-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review15`。
> 项目：`D:\all\项目\PVZGodotZP`；审定代码 HEAD=`157ca6768d2a4b26f4474187de9dedf1b59706aa`（`157ca67`，R104 BeginChooser DaveShift/overshoot/click gate 修）。lead 已把 R15 三份报告提交为 docs HEAD `95a183e`；`git diff 157ca67..95a183e --name-only` 仅 3 份 docs，`-- src tests tools` 0 差异。补跑 1280 时 `git status --porcelain` 为空。本席未改 production/test/data、未 commit，仓内只改本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的均相对此根）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0、§2.1 逐关表、§2.2 卡池、§8（首通范围、finished-adventure replay deferred）；`W5_M2_R93..R104.md` 标题/结论与 R101–R104 关键内容（R103、R104 详读）；`INDEPENDENT_W5_M2_REVIEW1..14_{VISUAL,DATA,MECH}_R141.md` 最终判定，R14 MECH/DATA FAIL 全文与 R14 VISUAL 全文；`W5_M1_R49..R93.md` 各轮标题；HEAD `src\Level\LevelScene.SeedChooser.cs`、`LevelRuntime.cs`、`LevelRuntime.Advance.cs`、`LevelRuntime.Dave.cs`、`Core\SeedChooserLayout.cs`、`LevelScene.cs`。
> 范围：只验 5-2 / 5-1 / 近期改动（R104 为主）；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 之前与第四大关旧全量。首段按 lead 收束只完成 800×600 独立探针；**续跑按 lead 指令补齐 1280×720-Wide：官方 R93W5M2Probe + 官方 R49W5M1Probe + 本席独立 R15 探针**；800 官方未重跑（lead：800 已通过），未跑 1280 以上/第三窗。

## 0. 结论（先给 lead）

**PASS（产品级，双窗）— 800×600 与 1280×720-Wide 均已覆盖（800 = 本席独立探针；1280 = 官方 R93/R49 + 本席独立探针全部 fresh）；未发现新的视觉 / 坐标 / 宽屏产品 FAIL（新 FAIL = 0）。** “双窗未证”限制已撤销。

- **1280×720-Wide fresh（本轮补缺，均 exit0）**：
  - 官方 `R93W5M2Probe`：**136 pass / 0 fail**，24 PNG；main 增量 build 0 error / 242 warning / 13.44 s；R104 的 5 条官方新检查全 PASS（§4.1）。
  - 官方 `R49W5M1Probe`：**144 pass / 0 fail**，VALUES **91 / 0**，`battleHash=9C054AD5209480E2` len1068，37 PNG（§4.2）。
  - 本席独立 R15 探针（修正 oracle 后）：**57 pass / 0 fail**，21 PNG，2133 行（§4.3）。
  - Wide ENV：`window=1280x720 visible=1066x600 offset=(133,0) scale=1.201 wide=True display=Windows`；官方日志 `WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)`。
  - 官方 1280 截图 SHA256 与 R14 1280 官方基线：M2 **24/24** 相同、M1 **37/37** 相同（`compare14wide.txt`，diff=0），宽屏截图无回归。
- **800×600 fresh（前段已做，按 lead 指示未重跑）**：独立 R15 探针原始 SUMMARY 37 pass / 20 fail，但 20 条 raw FAIL 全为本席 probe oracle 自身缺陷（17 条像素带选择器 + 3 条 Tick 硬编码，§5）；产品行为断言全部 PASS。修正 oracle 后同一探针在 1280 得 57/0。800 原始日志原样保留；官方 800 本轮未由本席重跑（lead：800 已通过）。
- **双窗复核**：1280 的 R104 关键数值与 800 产品断言一致（确定路径逐项同值；自然路径只差帧边界 0–1 tick，全部满足 `age==SimClock.Tick−slideStartClock` 与 `EntryClock==slideStartClock+25`），宽屏像素顶边 `(87+offY)*1.201` 亦全中带（§4.4）。**新视觉 / 坐标 / 宽屏 FAIL = 0 → 产品级 PASS（首通范围、双窗）。**

| 本轮 fresh 检查（代码 HEAD 157ca67 / docs HEAD 95a183e） | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 1280×720-Wide | exit0；**136 / 0**；24 PNG；3952 行 | `work\runs\w5r15vis_m2_1280\run.log`；SUMMARY `:3167`；SHA256 `8DD7B858…D22D` |
| 官方 `R49W5M1Probe` 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；digest `9C054AD5209480E2` len1068；37 PNG | `work\runs\w5r15vis_m1_1280\run.log`；`:536` VALUES、`:537` DIGEST、`:2425` SUMMARY；SHA256 `156DC855…061E` |
| 独立 R15 探针 1280×720-Wide（修正 oracle） | exit0；**57 / 0**；21 PNG；2133 行 | `runs\w5r15vis_natural_1280\run.log`；`:1741` SUMMARY；SHA256 `21C71185…094E` |
| 独立 R15 探针 800×600（原始 run） | exit1；raw 37 pass / 20 fail（20 全本席 oracle 缺陷，§5；产品断言全 PASS）；21 PNG；2152 行 | `runs\w5r15vis_natural_800\run.log`；`:1742`；SHA256 `63686EF9…D0861` |
| 主仓 build（官方 1280 runner 触发） | exit0；0 error / 242 warning；13.44 s | `work\runs\w5r15vis_m2_1280\build.log`；SHA256 `758D1388…ECD9` |
| scratch rebuild（修正 oracle 后） | exit0；0 error / 164 warning；9.73 s | `work\w5-m2-review15-visual-r141\scratch-build.log`；SHA256 `B1742482…921F` |
| 官方 1280 PNG vs R14 1280 官方 hash | M2 24/24 同；M1 37/37 同；diff=0 missing=0 | `work\w5-m2-review15-visual-r141\compare14wide.txt`；SHA256 `EF1B2BEF…A959` |
| **新视觉 / 坐标 / 宽屏产品 FAIL** | **0（双窗）** | — |

## 1. 只读边界 / HEAD / R104 改动核对

- 前段开工 `git status --porcelain` 为空、HEAD=`157ca67`；lead 后续把 R15 三份 docs 提交为 `95a183e`；本段开始时工作树 clean、HEAD=`95a183e`，`git diff 157ca67..95a183e --name-only` 仅 `docs\INDEPENDENT_W5_M2_REVIEW15_{DATA,VISUAL,MECH}_R141.md`，`-- src tests tools` 空。→ 被审代码与 `157ca67` 完全一致。官方 1280 runner 的增量 build 只写 `.godot` 构建产物，不触源码。报告更新后工作树仅 `M docs\INDEPENDENT_W5_M2_REVIEW15_VISUAL_R141.md`（本席）；未 commit。
- `git diff 5c86764..157ca67 --stat`：`docs\W5_M2_R103.md`（+2）、新增 `docs\W5_M2_R104.md`（53）、`src\Dev\R93W5M2Probe.cs`（+99 作者检查）、`src\Level\LevelRuntime.Advance.cs`（+3）、`src\Level\LevelRuntime.cs`（+3）、`src\Level\LevelScene.SeedChooser.cs`（+25/−6）。无 data/资源/旧关/旧测试改动。
- HEAD 代码锚：`src\Level\LevelRuntime.cs:366-369` 新增只读 `ChooserEntrySimClockTick`；`LevelRuntime.Advance.cs:134,279,546` 三处 Phase→Chooser 赋值前记录 `_clock.Tick`；`LevelScene.SeedChooser.cs:206-228` 自然播种：`Phase==Chooser` 用 `25+max(0,SimulationClockTick−ChooserEntrySimClockTick)`，`Phase==Intro` 用 `clamp((EffectiveCutsceneTick−4000)/10,0,25)`；`:831-833` pointer-down 同时要求 UI Interactive 且 `_runtime.Phase==Chooser`；`:463-470` 同一 `SimulationClockTick` 差量推进；`:497-500` age≥25→Interactive。
- 原版锚沿用已核链：`CutScene.cpp:1126-1133` 滑入窗口 4000+mCrazyDaveTime..4250+mCrazyDaveTime；`CutScene.cpp:1344,1412`；`Board.cpp:5659-5661,5721-5729`；`Zombie.cpp:1389-1396`。本席未新引原版改动。
- scratch=`work\w5-m2-review15-visual-r141\scratchproj`（R14 visual scratch 复制后主仓 HEAD `src` 覆盖；仅 scratch 内新增 `src\Dev\W5Review15VisualProbe.cs/.tscn`，旧 scratch probes 保留）。主仓 `src` 848 个 .cs/.json/.gd/.tscn 中 844 个源码文件与 scratch 逐 SHA256 相同；3 处差+1 缺全部是 `Core\obj\*` 构建中间产物。800→1280 只改 scratch 探针 oracle（§5），不动主仓。

## 2. 新角度 / 方法与探头环境

- **新 seed 20261315**（R14 用 20261314；作者用 20261277；前 14 轮未用）。profile：5-2 = Level42 + seed≤33 + SHOVEL（池 34，required 6）；5-1 = Level41 + seed≤32 + SHOVEL（池 33，无 FLOWER_POT）；`AdventureFinished=false, Purchases=0, Coins=0, Language=en`；`--mute`。
- 真窗 ENV（两窗）：800×600：`window=800x600 visible=800x600 offset=(0,0) scale=1 wide=False display=Windows`（800 log `:14`）。1280×720-Wide：`window=1280x720 visible=1066x600 expectedVisible=1066.667x600 offset=(133,0) scale=1.201 wide=True display=Windows`（1280 log `:14`）。
- 独立 oracle：探针内重写双 smoothstep `s=t*t*(3−2t); s=s*s*(3−2s)`；`panelOffY=516*(1−ease(age/25))`（age≤0→516，age≥25→0）；`bankOffY −87→0`、`menuOffY −50→−10`、`StartY=545+offY`；与产品读数逐 tick/逐帧比对。
- 六个场景（两窗共用同一探针源码）：
  - **D52**：5-2 `SeekTo3970` → 单次直接 `scene._Process(0.30)`（跨整窗+同帧 overshoot）→ `+0.01`；截图+像素带。
  - **M52**：5-2 `SeekTo3970` → `_Process(0.10)` 落滑入中（age7）→ `_Process(0.15)` 至 age22 → 三次 `+0.01` 到 23/24/25→Chooser → `+0.01` 到 26；age7/22 截图。
  - **T20**：5-2 从 tick0 自然（AddChild 前 `Engine.TimeScale=20`，不 seek/不 helper），只 `await ProcessFrame`，到 Chooser 后 +25 tick；首可见/首 Chooser 截图。
  - **N52**：5-2 从 tick0 自然 `TimeScale=1` 对照；首可见/中段/首 Chooser 截图。
  - **N51**：5-1 首通从 tick0 自然 `TimeScale=1`；`rt.DaveDialogueActive` 时只调用玩家同入口 `rt.AdvanceDaveDialogue()`（4 次）；只 `await ProcessFrame`。首可见/滑入中/首 Chooser 截图；滑入中做直接 handler + 真实 `Input.ParseInputEvent` 左键（当时绘制槽位中心）；交后真实 hover/真实左键选 SUNFLOWER、跟到 InBank。
  - **T51**：5-1 首通自然跑到 TL≥6440 后 `Engine.TimeScale=0` 冻结，再逐次直接 `_Process(0.01)` 从自然状态重放整段滑入（不 seek）；取 age0..24 每 tick；age 0,1,4,8,12,16,20,24,25 截 9 张图做像素测量；到 Chooser 再 +1 tick（age26）。
- 探针改动（仅 scratch，§5）：800 原版探针 hash `5E024FCF…E3A4`；修正后 1280 探针 hash `2D571BAA…E3DA`。800 日志为原版探针所产（未重跑）；1280 日志为修正版探针所产。

## 3. 800×600 fresh 实窗结果（前段，原始日志保留）

### 3.1 5-2 单帧跨整窗 / overshoot（D52、M52）

- D52 基线 `SeekTo3970`：`Intro/Tick397/TL3970/Eff3970/clock0/age0/UI None/elapsed397`。`_Process(0.30)` 后（`:97`）：`Phase=Chooser ui=Interactive tick=425 tl=4250 eff=4250 clock=30 age=27 uiClock=30 offY=0 bankOff=0 menuOff=-10 startY=545 menuY=-10 elapsed=427 timer=20 alt=64 entryClock=28 daveShift=0 pool=34`；再 `+0.01`（`:98`）：`clock=31 age=28 uiClock=31 elapsed=428 tick=425`。→ `25+(30−28)=27=30−3`。
- M52：`_Process(0.10)`（`:247`）：`Intro tick=407 tl=4070 eff=4070 clock=10 age=7 offY=466.577 bankOff=-78.667 menuOff=-46.169 startY=1011.577 elapsed=407` = oracle(7)。`_Process(0.15)`（`:320`）：`tick422 tl4220 clock25 age22 offY=2.38=oracle(22)`。三次 `+0.01`（`:329`）：`clock26 age23 tl4230 SlidingIn / clock27 age24 tl4240 SlidingIn offY=0.034 / clock28 age25 tick425 tl4250 PhaseChooser Interactive offY0 elapsed425 entryClock28 Battle0`；再 `+0.01`：`clock29 age26 elapsed426 tick425 tl4250 Battle0`。

### 3.2 5-2 TimeScale=20 自然 tick0（T20）

- `T20-1..5 PASS`（`:501-505`）；18 采样。首可见 i12：`clock=424 age=24 tl=4240 eff=4240 SlidingIn offY=0.034 bankOff=-0.006 menuOff=-10.003 elapsed=424`。首 Chooser i14（`:504`）：`tick=425 tl=4250 clock=524 age=124 Interactive offY=0 elapsed=524 timer=123 alt=14 entryClock=425`；`overshoot=age−25=99`。audit `badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0`（seen6），`badElapsed=0`；最终 i17 `clock=724 age=324`。

### 3.3 5-2 TimeScale=1 自然 tick0（N52）

- `N52-1..6 PASS`（`:924-926`）；262 采样（`seen=24`）。首可见 i238：`tick=401 tl=4010 eff=4010 clock=401 age=1 SlidingIn offY=515.966 bankOff=-86.994 menuOff=-49.997 startY=1060.966`；中段 age17 `offY=75.84036`；首 Chooser i244：`clock=425 age=25 Interactive tick425 tl4250 EntryClock425 offY0`；最终 i261 `clock=456 age=56`。audit 全 0、`entries=1`、`badElapsed=0`、`elapsed==clock`。

### 3.4 5-1 首通自然 DaveShift=2500（N51）

- 场景：`clicks=4 dialogueFrames=1 daveShift=2500 pool=33 req=6`、无 FLOWER_POT、n=411。i0 `Intro ui=None tick=0 tl=0 clock=0`。
- 首可见 UI i388（`:1511`）：`phase=Intro ui=SlidingIn tick=651 tl=6500 eff=4000 clock=651 uiClock=651 age=0 offY=516 bankOff=-87 menuOff=-50 startY=1061 menuY=-50 elapsed=651 timer=173 alt=10 entryClock=0 daveShift=2500 pool=33`。`slideStartClock=651`。Intro 可见 UI 5 个采样：每帧 `SlidingIn age0..24`、`Effective=4000+10*age`、`age==clock−651`、offY/bankOff/menuOff/startY 与 oracle 同值（`introBad=0`）。
- 首 PhaseChooser i393（`:1513`）：`phase=Chooser ui=Interactive tick=676 tl=6750 eff=4250 clock=677 uiClock=677 age=26 offY=0 bankOff=0 menuOff=-10 startY=545 elapsed=677 timer=147 alt=0 entryClock=676 daveShift=2500 pool=33`。`EntryClock=676=651+25`，`age=26=677−651`（同帧入 Chooser 后恰多 1 个 preview-only tick）；旧 bug 的 age51/+25 领先不再出现。
- 全自然运行 audit（`:1512/:1514`）：`seen=23 badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badAgeNeg=0`；Chooser 内 `Tick676/TL6750/Battle0` 冻结，最终 i410 `clock=705 age=54 ui=Interactive tick=676 tl=6750 battle=0 offY=0`。`N51-9`：411 帧 `Δelapsed==ΔSimClock.Tick`、`deltaBad=0 absBad=0`。
- 滑入中真实门（age18，`:1085`）：`offY=49.423`、绘制槽位中心 `drawn=(100,212.423)`；直接 `HandleChooserPointerDown(drawn)` 返回 False；真实窗口左键后 `bankAfter=0 state=InChooser realRejected=True cuesDelta=0 phase=Intro ui=SlidingIn`。→ R104 双重门生效。
- 交接后（`:1515/:1095`）：hover `center=(100,163) ptr=(100,163) tip=(37.5,198,125,39)`；真实左键 `bank=1 sel=[SUNFLOWER] state=FlyingToBank cuesDelta=1 age=28`；落地 `afterPickAge=53 state=InBank bank=1`；final `clock705 age54`。`N51-7c` 布尔全真（仅硬编码 `tick==675` 失败，见 §5）。
- 截图：`..._51_first_sliding.png`（age0）、`..._51_midslide.png`（age18，已目检）、`..._51_first_chooser.png`、`..._51_after_pick.png`。`51_first_chooser` 上的 Sun-shroom tooltip 是探针把真实指针留在旧绘制中心 (100,212) 所致（面板滑上后该坐标落在 Sun-shroom 卡），正常 hover，不是错位。

### 3.5 5-1 逐 tick 重放与像素带（T51）

- `T51-0..4 PASS`（`:1735-1738`）。基线 `tick645 tl6450 eff3950 clock645 ui=None`；第一次 `_Process(0.01)` → `TL6500/Eff4000/clock650/age0/SlidingIn/offY516/bankOff−87/menuOff−50/startY1061`；`slideStartClock=650`；`ages=[0..24]` 各一次。
- `T51-2`：`slideBad=0 introCount=25`；每 age `Age==(TL−6500)/10`、`Effective=4000+10·age`、`clock==650+age`、offY/bankOff/menuOff/startY 全等独立双 smoothstep oracle。`T51-3`：`TL6750/Tick675/clock675/age25/PhaseChooser/Interactive/EntryClock675/offY0`；`T51-4`：下一 tick `clock676/age26/TL6750/Tick675`、`elapsed+1`。
- 9 张截图（age 0,1,4,8,12,16,20,24,25）。已目检 `51_tick_age16.png`：面板顶约 y≈196 vs 预测 top195.535，整体位移一致、无错位/白边/残影。原始 800 像素日志：16/17 条断言预测顶边在 dark bands 内；age16 阈值未达（像素 x=200：y195 `(166,58,46)` 屋顶、y196 `(124,55,20)` 面板边、y200 `(143,67,27)` 面板底），复核相符。

## 4. 1280×720-Wide fresh 实窗结果（本轮补缺）

### 4.1 官方 `R93W5M2Probe` 1280×720-Wide — 136 / 0

- 命令：`runner-nolocale-r141vis.ps1 -Tag w5r15vis_m2_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600`（未传 `-NoBuild`；runner 内主仓 `dotnet build PVZGodotZP.sln -c Debug` 0 error / 242 warning / 13.44 s）。exit0，耗时 44.87 s；`work\runs\w5r15vis_m2_1280\run.log` 3952 行；SUMMARY `:3167`：`R93M2 SUMMARY tag=w5r15vis_m2_1280 wide=1 pass=136 fail=0`；24 PNG；`R93M2 FAIL` 0。
- 关键官方 1280 R104 行：
  - `:2868` 5-1 first-time natural（TimeScale1 before AddChild, Dave variant `first-1201` shift2500, dialogue cleared4, pool33）：`firstUi(tl=6500 eff=4000 clock=655 ui=SlidingIn age=0 offY=516.00) saw6500Age0=True before6500=False badIntroInteractive=False bad=False badAge=False mono=True clickRejected...`。
  - `:2869` 首 PhaseChooser：`phase=Chooser tl=6750 eff=4250 clock=681 entryClock=680 ui=Interactive age=26 expected=26 ring=True/monoTrue/entries1 clickAccepted=True bank=1 sel=[SUNFLOWER]`。
  - `:2948` 单帧 +30 ticks：`clock=30 entryClock=28 timeline=4250 rtTick=425 age=27 ui=Interactive elapsed=427 startElapsed=397 startClock=0`；`:2949` 下一 +0.01：`clock=31 age=28 ui=Interactive elapsed=428 rtTick=425 tl=4250`。
  - `:3164` TimeScale20 自然：`start(clock=0 tl=0 elapsed=0) slideStartClock=400 firstUi(clock=423 age=23 ui=SlidingIn) chooser(clock=523 age=123 ui=Interactive) expectedAge=123 bad=False mono=True entries=1 elapsed=563 simClock=563 tl=4250 rtTick=425 frames=13`。
- R103 5 条（`:2488,:2489,:2492,:2707,:2708`）+ R100–R102 全部旧检查仍在 136 内全 PASS；无 FAIL。
- 截图 hash：新 1280 官方 24 张与 R14 1280 官方 `w5r14vis_m2_1280` 逐张 SHA256 相同（24/24，diff0 missing0）。Widescreen attach：`position=(133, 0) size=(800, 600) visible=(1066, 600)`。

### 4.2 官方 `R49W5M1Probe` 1280×720-Wide — 144 / 0

- 命令：`runner-nolocale-r141vis.ps1 -Tag w5r15vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900`；exit0 24.18 s；`work\runs\w5r15vis_m1_1280\run.log` 3091 行；`R49 SUMMARY` `:2425` `pass=144 fail=0`；`R49 FAIL` 0；37 PNG。
- `:536` VALUES：`pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:537` `R49 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`（与 800/R14 基线同 digest）。
- 截图 hash：新 1280 官方 37 张与 R14 1280 官方 `w5r14vis_m1_1280` 逐张 SHA256 相同（37/37，diff0 missing0）。

### 4.3 本席独立 R15 探针 1280×720-Wide — 57 / 0（修正 oracle 后）

- 命令：`run-scratch15vis.ps1 -Tag w5r15vis_natural_1280 -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 300`；exit0、31.67 s；`runs\w5r15vis_natural_1280\run.log` 2133 行，`R15V SUMMARY` `:1741` `wide=1 win=1280x720 pass=57 fail=0`；21 PNG；`R15V FAIL` 0。
- **5-2**（与 800 同值）：D52 `_Process(0.30)` → `tick425 tl4250 clock30 entryClock28 age27 Interactive offY0 elapsed427`（`:97`）；+0.01 `clock31 age28 elapsed428`（`:98`）。M52 `_Process(0.10)` → `tick407 tl4070 clock10 age7 offY466.577 bankOff−78.667 menuOff−46.169`（`:247`）；`+0.15` → `tick422 tl4220 clock25 age22 offY2.38`（`:320`）；三次 +0.01 → 23/24/25 → `tick425 tl4250 clock28 age25 Interactive offY0 entryClock28 elapsed425`（`:329`）；+0.01 `age26 elapsed426`。T20 首可见 `clock424 age24 SlidingIn offY0.034`；首 Chooser `clock524 age124 Interactive EntryClock425`、overshoot99；audit 全0、seen6、`badElapsed0`、final `clock724 age324`（`:503-505`）。N52 263 采样（`seen=25`）：首可见 i238 `clock400 age0 SlidingIn offY516 bankOff−87 menuOff−50`；中段 age17 `offY75.84036`；首 Chooser `clock426 age26 Interactive EntryClock425`；final `clock458 age58`；audit 全0、`badElapsed=0`（`:925-927`）。
- **5-1 首通自然**（1280，`:1511-1517`）：`clicks=4 dialogueFrames=1 daveShift=2500 pool33 req6`，n=410。首可见 i388：`Intro ui=SlidingIn tick=651 tl=6500 eff=4000 clock=651 age0 offY516 bankOff−87 menuOff−50 startY1061`（`slideStartClock=651`）。`uiIntro=4`，`introBad=0`，audit `seen=22 badAlign=0 badState=0 earlyInter=0 introAt25=0 noneAfterSeen=0 slidingOut=0 entries=1 monoBad=0 badAgeNeg=0`。首 Chooser i392（`:1513`）：`Chooser ui=Interactive tick=676 tl=6750 eff=4250 clock=676 age=25 offY0 bankOff0 menuOff−10 EntryClock=676=651+25`。最终 i409：`clock=705 age=54 tick676 tl6750 battle0 offY0`。`N51-9`：410 帧 `Δelapsed==ΔSimClock.Tick`、`deltaBad=0 absBad=0`。
- 1280 滑入中真实门（age17，`:1086`）：`offY=75.84`，`drawn=(-33,238.84)`（视图局部坐标含 −O 左锚）；直接 handler 返回 False；真实窗口左键后 `bankAfter=0 state=InChooser realRejected=True cuesDelta=0 phase=Intro ui=SlidingIn`。交接后：`N51-7a` hover `center=(-33,163) ptr=(-33,163.102)`（WarpMouse 像素取整残差 0.102<1）、`tip=(-95.5,198,125,39)` 非空；`N51-7b` 真实左键 `bank=1 sel=[SUNFLOWER] state=FlyingToBank cuesDelta=1 age=27`；`N51-7c` 落地 `afterPickAge=52 state=InBank bank=1`、final `clock705 age54`。
- **5-1 逐 tick 重放 T51**（1280）：`slideStartClock=651`，首 UI `tick651 tl6500 eff4000 clock651 age0 SlidingIn offY516`；`ages=[0..24]` 各一次，`slideBad=0 introCount=25`（`:1734-1735`）；下一 `TL6750/Tick676/EntryClock676/clock676/age25/PhaseChooser/Interactive/offY0`（`:1736`）；再 +0.01 `clock677 age26 TL6750 Tick676`（`:1737`）。→ 与 800 的差别只是 Timeline 冻结 1 tick 造成的 slideStartClock 650→651 偏移；`EntryClock==slideStartClock+25` 两窗同构成立。
- **Wide 像素测量全过**：`DarkBands` 修正后 17/17 个“可见预测顶边”检查 PASS（2 条 age0/age1 按设计 `PIXEL_SKIP`，不计入 Check）。例：settled `pred=104.465 bands[99..105]`（D52‑5、T20‑PIX1/2、N52‑PIX3、N51‑PIX3、T51 age24/25）；M52 age7 `pred664.707∈[664..665]`；M52 age22 `pred107.324∈[107..108]`；N52 首可见 age8 `pred632.987∈[633..633]`；N52 中段 age18 `pred163.811∈[164..164]`；N51 首可见 age7 `pred664.707∈[664..665]`；N51 中段 age17 `pred195.531∈[195..196]`；T51 age4 `715.703∈[715..716]`、age8 `632.987∈[633..633]`、age12 `442.092∈[442..442]`、age16 `234.789∈[235..235]`、age20 `123.176∈[123..123]`；age0 `pred724.053>720`、age1 `724.012>720` 按设计 skip（屏外）。→ 物理顶边与 `(87+offY)*1.201` 一致，宽屏没有错位/拉伸。
- **目检 1280 宽屏截图**：`w5r15vis_natural_1280_51_midslide.png`（age17，面板自底部滑入、贴左物理边缘 x=0 宽约 558px，右侧预览街区正常铺满至 1280，无左右黑边/拉伸）；`w5r15vis_natural_1280_51_first_chooser.png`（面板完全就位、左贴边、底部按钮/右上角 Menu/SHOP 完整，tooltip 与 800 同属指针遗留的 Sun-shroom 正常 hover）。

### 4.4 双窗数值 / 像素对照（800×600 vs 1280×720-Wide）

| 项 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| ENV | window 800×600；visible 800×600；offset(0,0)；scale1 | window 1280×720；visible 1066×600；offset(133,0)；scale1.201；`ContentOffset` 期望一致 |
| D52 `_Process(0.30)` | Tick425 / TL4250 / clock30 / EntryClock28 / age27 / offY0 / elapsed427 | **同值**（`:97`） |
| M52 age7 / age22 | offY 466.577 / 2.38；age22 `clock25 tick422 tl4220` | **同值**（`:247,:320`） |
| T20 首可见 / 首 Chooser | clock424 age24 SlidingIn / clock524 age124 EntryClock425 overshoot99 | **同值**（`:502-504`） |
| N52 首可见 / 首 Chooser / final | clock401 age1 / clock425 age25 / clock456 age56；seen24 | clock400 age0 / clock426 age26 / clock458 age58；seen25（帧边界差 0–1 tick，不变量均成立） |
| N51 首可见 | tick651 TL6500 Eff4000 clock651 age0 SlidingIn offY516 | **同值** |
| N51 slideStartClock / EntryClock | 651 / 676 | 651 / 676 |
| N51 首 Chooser | clock677 Tick676 age26（同帧多1 preview tick） | clock676 Tick676 age25（无 extra tick）；均 Interactive/offY0 |
| N51 audit / final | badAlign0 badState0 earlyInter0 entries1；final clock705 age54 | **同值**；final clock705 age54；seen23→22 |
| N51 指针门 age | 18（offY49.423）→直接/真实左键均拒 | 17（offY75.84）→直接/真实左键均拒；均 cuesDelta0，bank0 |
| N51 交接后选卡 | 真实 hover 非空，真实左键 bank1[SUNFLOWER]，afterPickAge53 InBank | 真实 hover 非空、真实左键 bank1[SUNFLOWER]，afterPickAge52 InBank |
| T51 slideStartClock | 650；age0..24 全 25，slideBad0 | 651；age0..24 全 25，slideBad0 |
| T51 Chooser / next | Tick675 clock675 age25 EntryClock675 / next clock676 age26 | Tick676 clock676 age25 EntryClock676 / next clock677 age26 |
| 像素 settled top | pred87 ∈ bands[84..87] | pred104.465 ∈ bands[99..105] |
| 官方探针 | 800 官方本轮未重跑（lead：已通过） | M2 136/0；M1 144/0；各自 PNG hash 24/24、37/37 与 R14 同 |

- 说明：两窗自然路径中 800×600 与 1280×720-Wide 的帧边界不同（例如 N52 首可见 800 为 clock401/age1、1280 为 clock400/age0；N51 首 Chooser 800 多 1 个同帧 preview tick；T51 800 的 slideStartClock=650、1280=651 因 Dave dialogue 冻结 Timeline 的 1 tick 偏移），但所有不变量（`age==clock−slideStartClock`、`Effective=4000+10*age`、`EntryClock==slideStartClock+25`、`offY==oracle(age)`、`audit zeros`）在两窗逐项成立；确定路径（D52/M52/T20）逐值全同。→ 双窗无坐标/宽屏偏差。

## 5. 探针 oracle 缺陷与修正（800 raw 37/20 → 1280 clean 57/0）

### 5.1 800 原始 20 FAIL 的裁决（全为本席 oracle 缺陷，非产品 FAIL）

- **17 条像素检查**：旧 `PixelCheck` 取 `bands[^1]`（最下方深色带），而面板内部有大量深色内容行，故取错。重读 800 原始日志的 bands：预测顶边 `predTopPhys=(87+offY)` 落在某个带内 16/17（settled `87∈[84..87]`；M52 `553.577∈[554..554]`、`89.38∈[89..89]`；N52 `494.465∈[494..494]`、`116.459∈[116..116]`；N51 `527.16∈[527..527]`、`136.423∈[136..136]`；T51 age4/8/12/20/24/25 均中带）；余 1 条 T51 age16 `pred195.535` 因旧阈值 R<120 未计边框像素（x=200 y195 屋顶 `(166,58,46)`、y196 面板边 `(124,55,20)`、y200 面板 `(143,67,27)`），实测≈196 与预测≤1px，已目检截图一致。
- **3 条状态 FAIL（N51-4/5/7c）**：旧断言硬编码 `Tick==675` / `clock==TL/10`；实测 800 首通因 Dave 对话冻结 Timeline 1 tick，`slideStartClock=651`、`EntryClock=676`、首 Chooser `Tick676/clock677/age26`；其余条件全真、`audit badAlign=0 badState=0 entries=1`。同 HEAD 800 T51（无该帧序）得 slideStartClock650/Tick675/clock675/age25，也一致。不是产品偏差。

### 5.2 1280 前对 scratch 探针的修正（未改主仓）

- `DarkBands` 阈值放宽 `R<150,G<90,B<60`（原 120/80/60；覆盖 age16 的面板边 R124）；`PixelCheck` 改为 `bands.Any(b => pred ∈ [b.start−2.5, b.end+2.5])`，不再取 `bands[^1]`。
- N51-4/5/7c、T51-3/4 的 `Tick` 断言改为动态 `EntryClock`（`N51-4` 增 `Tick==EntryClock`；`N51-5` All 用 `n51EntryTick`；`N51-7c` `fin.Tick==n51EntryTick`；`T51-3` `fc.Tick==fc.EntryClock`；`T51-4` `after.Tick==t51Tick`）。
- 重建：`dotnet build scratchproj\PVZGodotZP.csproj -c Debug` exit0 0 error /164 warning /9.73 s（SHA `B174...`）；新探针源 SHA `2D571BAA…E3DA`。用修正版探针运行 1280：57/0（§4.3）。**按 lead 指示未重跑 800**：800 原始日志仍 37/20（其产品断言全 PASS，仅 probe oracle 假 FAIL），未更改其 hash。
- 本段只改 scratch 探针（仓外 `work\...\scratchproj\src\Dev\W5Review15VisualProbe.cs`），未改主仓 production/test/data。

## 6. 未做 / 诚实边界

- 未执行：官方 `R93W5M2Probe`/`R49W5M1Probe` 的 800 fresh（lead 明确 800 已通过、不需重跑；800 由本席独立探针覆盖）；第三窗 1024×768、1280 以上窗口；Core、golden、selftest、validate-data、CoordinateGate、LevelIdGate、capability 未 fresh 跑（主仓 build 由官方 1280 runner 触发）。
- 未做音频听感/录波、未自然打穿 20/10 波；未验 W5 finished replay/pool49（W5_SCOPE/R96 deferred）；未重扫 4-1 前/W4 旧全量；未做 CN/HD/全屏/其它窗口。
- 截图：独立探针两窗各 21 张已保存；已目检 800 的 `51_tick_age16.png`、`51_midslide.png`、`51_first_chooser.png` 与 1280 的 `51_midslide.png`、`51_first_chooser.png`（及仅作参照的 R14 旧图）；未逐张目检其余。官方 1280 PNG hash 全同 R14 1280 官方基线（24/24、37/37），但本席未逐张目检全部官方 1280 图。
- 800 原始探针未用修正后 oracle 重跑；1280 用修正后 oracle 得 57/0。两者差异只涉及本席探针断言写法/阈值，不涉及主仓源码。

## 7. 复现命令 / 证据索引

```powershell
# 官方 1280×720-Wide（第一条含主仓增量 build；第二次 -NoBuild 复用同一 DLL）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141\runner-nolocale-r141vis.ps1 `
  -Tag w5r15vis_m2_1280 -Locale profile -Resolution 1280x720 -Wide -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141\runner-nolocale-r141vis.ps1 `
  -Tag w5r15vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# 独立 R15 探针 1280（先 build 修正后 scratch；800 首段已跑，不再重跑）
cd D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141
dotnet build scratchproj\PVZGodotZP.csproj -c Debug --nologo /clp:ErrorsOnly *> scratch-build.log
pwsh -NoProfile -File .\run-scratch15vis.ps1 -Tag w5r15vis_natural_1280 -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 300
```

| 证据 | 关键值 / 路径（相对 `D:\all\项目\DSH工作区`） |
| --- | --- |
| 官方 1280 M2 | `work\runs\w5r15vis_m2_1280\run.log`；3952 行；SHA256 `8DD7B85888DE9217D09FC8BA3B32F2954EA3A1DE05E9B03F959589FFF607D22D`；SUMMARY `:3167`；R104 `:2868,:2869,:2948,:2949,:3164`；24 PNG；`build.log` SHA `758D138899918DD87D8D0B6796A9C1432E221BCDFB9DB872BB72B60BBC16ECD9`（0 err /242 warn /13.44 s） |
| 官方 1280 M1 | `work\runs\w5r15vis_m1_1280\run.log`；3091 行；SHA256 `156DC855D7CDF444C254D8A033A8F35315499E949D3879E8D184DD34FC95061E`；`:536` VALUES（91/0）、`:537` DIGEST、`:2425` SUMMARY；37 PNG |
| 独立 1280 | `runs\w5r15vis_natural_1280\run.log`；2133 行；SHA256 `21C71185E1546999C500BE849E2E67FD7CA7C79255BD0085710BF2F8AB56094E`；SUMMARY `:1741`；ENV `:14`；关键 PASS `:97,:247,:320,:329,:503-505,:925-927,:1086,:1096,:1511-1517,:1734-1737`；21 PNG |
| 独立 800（原始 run） | `runs\w5r15vis_natural_800\run.log`；2152 行；SHA256 `63686EF9C41E8922095FD1AEB53B2035628580DE389ADB9EFDBDCFD4531D0861`；SUMMARY `:1742` `pass=37 fail=20`（20 全 oracle 缺陷，§5）；ENV `:14`；21 PNG |
| 修正后/原始探针源码 | 1280 修正版 `work\w5-m2-review15-visual-r141\scratchproj\src\Dev\W5Review15VisualProbe.cs` SHA256 `2D571BAA6DC4465EF146DF7B87ABF7629E073435048B9CAE5C35F00CC7B1E3DA`；800 原始版同路径曾用 hash `5E024FCF5E8787633F3B26AB4CC5F0414E3B6EDA7C4A789A5C8947303726E3A4`；`.tscn` `19C15C7D5945FE39A1B097C2F67F70B09E99387B74FD7AEF6688B2C36C3CFDA0`；runner `B8ED1FCF111581F2E08A65671B4ED8C3AA92AB885E23A89CB5FA410473212EF3` |
| build | `work\w5-m2-review15-visual-r141\scratch-build.log`（修正后 0 err /164 warn /9.73 s）SHA256 `B174248260333A9DBB15BB32683983D847364462A52624230030A2258C97921F`；800 时旧 build log SHA `B805DC26…1B1EA`（0 err /165 warn /14.66 s） |
| 官方 1280 PNG hash 对照 | `work\w5-m2-review15-visual-r141\compare14wide.txt`：`w5r14vis_m2_1280 -> w5r15vis_m2_1280: old=24 new=24 same=24 diff=0 missing=0`；`w5r14vis_m1_1280 -> w5r15vis_m1_1280: old=37 new=37 same=37 diff=0 missing=0`；SHA256 `EF1B2BEF1590F2258671787194B80640103471463457D22AB221EFAC2295A959` |
| 截图（独立 1280，21 张） | `runs\w5r15vis_natural_1280\w5r15vis_natural_1280_*.png`（同 800 命名：`52_overshoot_after_030`、`52_midslide_age07/22`、`52_ts20_first_visible/chooser`、`52_natural_first_slidein/midslide/first_chooser`、`51_first_sliding`、`51_midslide`、`51_first_chooser`、`51_after_pick`、`51_tick_age{00,01,04,08,12,16,20,24,25_chooser}`）；已目检 `51_midslide`、`51_first_chooser` |
| 只读状态 | 代码 HEAD `157ca67`；当前工作树 HEAD `95a183e`（仅 3 份 R15 docs 的提交）；`git diff 157ca67..95a183e -- src tests tools` 空；本轮报告更新后仅 `M docs\INDEPENDENT_W5_M2_REVIEW15_VISUAL_R141.md`；未改 production/test/data、未 commit |

## 8. 最终判定

**W5-M2 第十五轮视觉 / 坐标 / 宽屏席，审定代码 HEAD `157ca67`（工作树 docs HEAD `95a183e`），首通范围：PASS（产品级，双窗）— 新视觉 / 坐标 / 宽屏 FAIL = 0。** 800×600 与 1280×720-Wide 均已覆盖：1280 官方 `R93W5M2Probe` 136/0、官方 `R49W5M1Probe` 144/0（VALUES 91/0，digest 未变）、本席独立 R15 探针（修正 oracle）57/0；800 本席独立探针产品断言全 PASS（raw 37/20 的 20 条全为本席探针 oracle 缺陷，§5；按 lead 指示未重跑 800）。R104 的 `BeginChooser` EffectiveCutsceneTick 播种、同帧 entry 后 overshoot 计数、pointer Phase 门在两窗自然 5-1（DaveShift2500）/5-2（TimeScale20、单帧0.30）路径上均成立（5-1 由旧 age25 跳转修为 age0→SlidingIn 25 ticks→age25；5-2 overshoot 实测 age124=clock524−400，另 1280 官方 TimeScale20 age123=clock523−400）；宽屏物理像素顶边 `(87+offY)*1.201` 全中带，官方 1280 截图与 R14 基线 24/24 + 37/37 同 hash。“双窗未证”限制撤销：**双窗通过**。未改 production/test/data、未 commit，仓内只更新本文件。
