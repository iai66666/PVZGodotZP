# W5-M2 第十六轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review16-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review16`。
> 项目：`D:\all\项目\PVZGodotZP`；审定代码 HEAD=`7f5a61a0ed88000ed8642f1efc9d77361dc9ad19`（`7f5a61a`）。本轮只读：未改 production/test/data、未 commit，仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的均相对此根）。
> 已读/核对：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` §0/§2.1–§2.4/§8（首通范围，W5 finished replay deferred）；`docs\W5_M2_R93..R104.md` 全文；`INDEPENDENT_W5_M2_REVIEW1..15_{DATA,MECH,VISUAL}_R141.md` 逐份标题/结论（R14/R15 全文）；`W5_M1_R49..R93.md` 逐份标题/结论（R49/R93 全文）。
> 范围：只验 5-2 / 5-1 / R104 近期改动；首通范围；W5 finished-adventure replay 按 `W5_SCOPE`/R96 明确 deferred，不重开；不重扫 4-1 前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级，必需的 800×600 与 1280×720-Wide 双窗）— 未发现新的视觉 / 坐标 / 宽屏产品 FAIL（新 FAIL=0）。**

- HEAD `7f5a61a` 相对 R15 已 PASS 的代码 `157ca67` **只增加三份 R15 docs**（`git diff --name-status 157ca67..HEAD`：3 个 A，全在 `docs/`）；`src/tests/tools` 0 差异。开工 `git status --porcelain` 为空，HEAD=`7f5a61a`。
- **fresh 官方双窗全绿**：`R93W5M2Probe` 800×600 / 1280×720-Wide 各 **136 pass / 0 fail**、各 24 PNG；`R49W5M1Probe` 5-1 边界双窗各 **144/0**、VALUES **91/0**、`battleHash=9C054AD5209480E2` len1068、各 37 PNG（potCount25、reward FLOWER_POT）。
- **本席新 seed=20261316 的独立视觉探针双窗全绿**：800×600 与 1280×720-Wide 各 **57 pass / 0 fail**、各 21 PNG；18/18 像素带检查/窗全过。新 seed 改变了帧落点：TimeScale20 的 1280 路径首个可见 UI 帧直接是 `PhaseChooser/Interactive age26/clock426`（一帧跨完滑入+入场），R15 的 seed 同场景首见是 SlidingIn；此新路径上 R104 的 `age==clock−slideStart(400)`、`EntryClock=425`、`elapsed==SimClock` 与零 SlidingOut/零重入均成立。
- 官方 PNG 跨轮确定性：M2 800 对 R15 mech 官方 **24/24**、M2 1280 对 R15 visual 官方 **24/24**、M1 800 对 R14 visual 官方 **37/37**、M1 1280 对 R15 visual 官方 **37/37** SHA256 全同；`work\w5-m2-review16-visual-r141\compare-r15.txt`。
- **额外第三窗边界（不计产品 PASS，也不计 FAIL）**：按主范围外探索跑了 1366×768-Wide（非整数 logical offset 133.5、scale1.28）的新 seed 探针。ENV 实测 `window=1366x768 visible=1067x600 offset=(133.5,0) scale=1.28 wide=True`，此前已记录 **31 pass / 0 fail**、9 PNG，最后一 PASS 为 `N51-PIX1`（pred708.703∈band709）；其后 scratch 进程 exit=-1（4294967295），无 `R16V SUMMARY`、无 `R16V FAIL`、日志止于 Godot 既有 reanim warning 栈，未定位根因，按 lead “立即落盘、不再扩跑”指示未重跑。它不属于必需双窗，无产品断言失败证据，不能当作产品 FAIL；同样不能当作通过，不在 PASS 判定内。

| 本轮 fresh 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 800×600 | exit0；**136 / 0**；24 PNG；3950 行 | `work\runs\w5r16vis_m2_800\run.log`；SUMMARY `:3159`；SHA256 `0417A36A…AAE7` |
| 官方 `R93W5M2Probe` 1280×720-Wide | exit0；**136 / 0**；24 PNG；3948 行 | `work\runs\w5r16vis_m2_1280\run.log`；SUMMARY `:3167`；SHA256 `2F78ADFD…6F28` |
| 官方 `R49W5M1Probe` 800×600 | exit0；**144 / 0**；VALUES **91/0**；digest `9C054AD5209480E2` len1068；37 PNG | `work\runs\w5r16vis_m1_800\run.log`；VALUES `:536`；DIGEST `:537`；SUMMARY `:2425`；SHA256 `2B6AE0DC…87FB` |
| 官方 `R49W5M1Probe` 1280×720-Wide | exit0；**144 / 0**；VALUES **91/0**；同 digest；37 PNG | `work\runs\w5r16vis_m1_1280\run.log`；VALUES `:536`；DIGEST `:537`；SUMMARY `:2425`；SHA256 `55A27695…EA82` |
| 独立 R16 视觉探针 800×600（新 seed） | exit0；**57 / 0**；21 PNG；2126 行 | `runs\w5r16vis_natural_800\run.log`；ENV `:14`；SUMMARY `:1742`；SHA256 `CAB78D24…E745` |
| 独立 R16 视觉探针 1280×720-Wide（新 seed） | exit0；**57 / 0**；21 PNG；2127 行 | `runs\w5r16vis_natural_1280\run.log`；ENV `:14`；SUMMARY `:1739`；SHA256 `407B56B0…0111` |
| 主仓增量 build（官方 800 runner 内） | exit0；0 errors / 0 warnings；4.37 s | `work\runs\w5r16vis_m2_800\build.log`；SHA256 `3C702591…D0CB` |
| scratch build（仓外，R16 探针） | exit0；0 errors / 165 warnings；15.41 s | `runs\w5r16vis_natural_800\build.log`；SHA256 `1E51D505…C48` |
| **新的产品级视觉 / 坐标 / 宽屏 FAIL** | **0（必需双窗）** | — |

## 1. R104 的双窗视觉/坐标核对

官方 R93 双窗的 R104 关键行（同一 fresh 日志）：
- 5-1 首通自然 `first-1201 shift2500`：800 `:2860` 首 UI `tl6500 eff4000 clock656 uiSlidingIn age0 offY516`；1280 `:2868` 为 `clock655 age0`。两窗 `firstUi` 后 25 tick 才 Interactive，期间点卡被拒，无 Intro/Interactive。
- 5-1 首个 PhaseChooser：800 `:2861` `tl6750 eff4250 clock682 entry681 age26 expected26 Interactive clickAccepted bank1`；1280 `:2869` `clock680 entry680 age25 expected25 clickAccepted bank1`；`EntryClock==slideStart+25`，无 +25 领先。
- 单帧 +30 tick (5-2)：两窗 `:2940/:2948` 均 `clock30 entryClock28 age27 Interactive offY0 elapsed427 runtimeTick425 Battle0`；下一 tick `:2941/:2949` `clock31 age28 elapsed428`。
- TimeScale20 自然 5-2：800 `:3156` 首可见 `clock416 age16 SlidingIn`、首 chooser `clock516 age116`（old formula 25 会少91，实际=clock-400）；1280 `:3164` 首可见 `clock408 age8 SlidingIn`、首 chooser `clock508 age108`；两窗 `elapsed==SimClock`、`bad=False/mono/entries1`、runtime Tick425/TL4250。

本席独立 R16 探针（新 seed=20261316；probe 由 R15 scratch 复制后只改 class/tag/seed 等标识，无生产或断言放宽）以独立 double-smoothstep oracle 再核对：
- **D52 单帧 0.30 s**：两窗 `:96` D52_HITCH `phaseChooser uiInteractive tick425 tl4250 clock30 age27 entry28 offY0 elapsed427`；`:97-98` 两窗同值且 next `clock31 age28 elapsed428`。像素带 top=87 命中；状态停止前进。
- **M52 单帧落滑入中**：两窗 `:246` age7 `offY466.577 bankOff−78.667 menuOff−46.169 startY1011.577 elapsed407`；`:319` age22 `offY2.38`；`:326-328` 23/24/25 进 Chooser，`tick425 tl4250 entry28 age25 Interactive offY0`。每点 `|offY−OraclePanel(age)|<0.01`；截图测得 panel top 553.577→band554、89.38→band89（800）；宽屏按 `(87+offY)*1.201` 命中。
- **T20 新 seed 帧相位**：800 `:502/:504` 首可见 `clock423 age23 SlidingIn`、首 chooser `clock523 age123 entry425 alt80`，`overshoot=98`，audit `seen6 badAlign0 badState0 earlyInter0 introAt25 0 noneAfterSeen0 slidingOut0 entries1 monoBad0`；1280 `:501/:503` 因新 seed 帧界一帧跨完全窗，首可见即 `clock426 age26 Interactive PhaseChooser`，`overshoot=1`，audit `seen5` 全零、entries1。两窗 runtime Tick425/TL4250/Battle0 冻结，elapsed==clock all。→ 不仅“滑入中 age>0”路径，连首可见就 overshoot 的路径也成立。
- **N52 自然 TimeScale1**：800 `:924` 首可见 `clock400 age0 SlidingIn offY516 bankOff−87 menuOff−50 startY1061 tl4000`；`:926` 首 chooser `clock425 age25 entry425 offY0`；`:922` `seen24 badAlign0 badState0 earlyInter0 slidingOut0 entries1 monoBad0`。1280 `:922/:924` 同值、`:920` `seen23` 全零、entries1。两窗末尾仍 Chooser/Interactive/offY0，age随clock前进、runtime冻结。
- **N51 5-1 首通自然（DaveShift2500）**：800 `:1511` 首可见 `tl6500 eff4000 clock651 age0 SlidingIn offY516`；`:1513` 首 chooser `tl6750 eff4250 tick676 entry676 clock677 age26`；`:1509` `slideStartClock651 seen22 badAlign0 badState0 earlyInter0 ... entries1`。1280 `:1509` 首可见 `clock650 age0`；`:1511` 首 chooser `tick675 entry675 clock676 age26`；`:1507` `slideStartClock650 seen22` 全零/entries1。两窗 `afterPickAge53`、最终 age54、`N51-9 frames410 deltaBad0 absBad0`（`:1517/:1515`）。
- **R104 pointer gate（双窗真实 window input）**：800 `:1086` age18 `offY49.423 drawn=(100,212.423)`；1280 `:1084` age18 `offY49.423 drawn=(−33,212.423)`；直接 handler 与真实左键均拒，`bank0 selection0 stateInChooser cuesDelta0 PhaseIntro UI SlidingIn`。交接后同一真实左键 `:1096/:1094` `bank1 selSUNFLOWER FlyingToBank cuesDelta1 PhaseChooser age28` → flight landed InBank bank1。→ 宽屏缩放未误命中、提前点击无视觉/状态后果。
- **T51 逐 tick 从自然状态重放**：800 `:1735-1739`、1280 `:1732-1736`：首 UI 均 `tl6500 eff4000 clock650 age0 offY516 bankOff−87 menuOff−50 startY1061`，Intro ages `0..24` 各一次、`slideBad0 introCount25`；下一 tick `tl6750 tick675 entry675 clock675 age25 Interactive offY0`；再 +0.01 `clock676 age26`。800×600 与 1280 的 `slideStartClock650` 同值；R16 新 seed 下 T51 的自然基线分别在 6460/6470，N51 自然落帧不同，与 T51 无矛盾。

**像素证据**：每窗 18 条 `R16V PASS … | pred=… obsBandStart=…`（0 FAIL），panel top 用独立 double-smoothstep oracle `(87 + 516*(1−ease(age/25)))*scale`；800 scale1 例首可见5-1 pred527.16→obs band527、mid pred136.423→136；1280 scale1.201 例首可见5-1 pred593.729→593、稳态 pred104.465→104；全部在容差2.5px内。所有截图 800×600 /1280×720 的 viewport image真实尺寸一致，截图期间 TimeScale0 不改变状态。

**目检**：已看本轮 fresh `runs\w5r16vis_natural_1280\w5r16vis_natural_1280_51_midslide.png`（面板自底滑入、贴左物理x0、右侧屋顶街景完整、无左右黑边/拉伸/残影）及探索窗 `runs\w5r16vis_natural_1366\w5r16vis_natural_1366_52_natural_first_chooser.png`（34卡+FLOWER_POT末位、右侧预览完整、panel在左缘、无白边）。官方 24+24 PNG 与既有 green evidence 的 SHA256 全同（上表）；未逐张目检全部官方图。

## 2. 额外 1366×768 探索（非阻断 OBS，不计 PASS/FAIL）

- 命令行：同 `run-scratch16vis.ps1 -Tag w5r16vis_natural_1366 -Resolution 1366x768 -Wide -NoBuild -TimeoutSec 300`；产物 `runs\w5r16vis_natural_1366\run.log`（1411行，SHA256 `1BB860657F51D4A93BD58409A0E6035C61F74A5E2E20B46AA40D1A19EED6C622`），9 PNG，exit=-1（4294967295），`runs\w5r16vis_natural_1366\run.log` 无 SUMMARY。
- ENV `:14`：`window=1366x768 requested=1366x768 visible=1067x600 expectedVisible=1067.188x600 offset=(133.5,0) wantOffset=(133.5,0) scale=1.28 wide=True display=Windows`；非整数 logical offset/scale确实触发，screen still 16:9。
- 已通过 31 条：D52 全部（含 `clock30 entry28 age27 offY0`、pixel top pred111.38→band111）、M52 全部（age7 `offY466.577` → pred674.883→675；age22→pred174.653→175）、T20（首可见 age129 Interactive clock529；audit seen5 全零、entries1）、N52（首可见 age8 pred674.883→675；中段 age18 pred174.653→175；首Chooser age29 pred111.38→111；audit seen23 全零、entries1）、N51 启动与 `N51-PIX1`（age7 firstUi `tl6500 eff4070 clock658` pred708.703→709）。之后进程异常退出，没有 `R16V FAIL`，日志尾部只有重复的 Godot reanim warning/backtrace，无明确异常信息。
- 结论边界：这是一次第三窗探索的未完成运行，不用于证明第三窗，也不构成产品缺陷证据。必测双窗的 800×600 与 1280×720-Wide 结果完全独立且全绿，PASS 判定不依赖本条。未按 lead 指示重跑/扩跑。

## 3. 新角度、复现与边界

- 新角度：新 seed **20261316**（R15=20261315，此前文档检索未用316）使帧边界/自然钟相位发生变化（1280 TimeScale20 首见即 overshoot Interactive；N51 firstUi/T51 基线落点也与 R15 不同）；同时探索非整数 logical offset 的 1366×768（仅部分）。没有把作者自报/上一轮日志当本轮 fresh 证据；所有 green 都为本轮实跑。
- 复现命令（主仓官方）：

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r16vis_m2_800 -Locale profile -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r16vis_m2_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r16vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review15-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r16vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# 独立 R16（仓外 scratch；运行时 --mute）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review16-visual-r141\run-scratch16vis.ps1 -Tag w5r16vis_natural_800 -Resolution 800x600 -TimeoutSec 300
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review16-visual-r141\run-scratch16vis.ps1 -Tag w5r16vis_natural_1280 -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 300
```

- runner 仍为 locale-neutral 副本（不向 CLI 传 --locale/--lang，避免已知 R2 OBS-01 CN段被覆盖）；独立探针 `work\w5-m2-review16-visual-r141\scratchproj\src\Dev\W5Review16VisualProbe.cs` SHA256 `FE1AD3CF…296A`，tscn `4547852F…474A`，runner `3B8A45BA…4A6A`（全哈希在 `run-scratch16vis.ps1`/Get-FileHash 可复算）；探针源与 R15 的差异仅 class/tag/seed/路径重命名；未改主仓 production/test。
- 未做：未重扫 4-1 前/W4 旧全量；未自然打穿20/10波；未跑 Core/golden/selftest/validate/gates/capability（前几轮 fresh 有，本轮视觉范围未复跑，不冒称）；未跑 CN/HD/全屏；W5 finished-adventure replay 按 R96/W5_SCOPE deferred；额外1366窗未完成，不宣称支持/通过。
- 本轮只新增 `docs\INDEPENDENT_W5_M2_REVIEW16_VISUAL_R141.md`；落盘时树中另有并行席未跟踪的 REVIEW16_DATA/MECH docs（非本席改动），无 tracked modifications、无 commit。

## 4. 最终判定

**W5-M2 第十六轮视觉 / 坐标 / 宽屏席，审定 HEAD `7f5a61a`（生产/测试代码等同 R15 PASS 的 `157ca67`，仅 R15 docs 变更），首通范围：PASS（产品级，必需双窗 800×600 + 1280×720-Wide）— 新视觉 / 坐标 / 宽屏产品 FAIL = 0。** 官方 R93 双窗各136/0；官方 R49 双窗各144/0、VALUES91/0、digest `9C054AD5209480E2` len1068；新 seed 独立视觉探针双窗各57/0（18/18像素带）；官方 PNG 跨轮 hash 24/24、24/24、37/37、37/37 全同。R104 的 EffectiveCutsceneTick 播种、同帧 entry 后 overshoot、pointer Phase 门均在本轮新 seed/新帧相位的自然与确定性路径成立。额外1366×768探索 exit=-1见§2，仅记未完成边界，不是产品 FAIL、不计通过。
