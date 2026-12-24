# W5-M2 第十五轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review15-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review15`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`157ca6768d2a4b26f4474187de9dedf1b59706aa`（`157ca67`，R104 BeginChooser seeding respects DaveShift / overshoot / click phase gate）。开工 `git status --short` 为空；本席只读 production/test/data、未 commit；本席仓内只新增本文件（落盘时并行席另有未跟踪 `INDEPENDENT_W5_M2_REVIEW15_MECH_R141.md`，非本席改动）。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对此根的路径）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`；本轮 scratch=`work\w5-m2-review15-data-r141`。

## 0. 结论（先给 lead）

**PASS（本席 W5-M2 数据 / 交互 / 预览范围，首通，HEAD 157ca67）— 没有发现新的产品级 FAIL（新 FAIL=0）。**

- **R14-DATA-01 / R14-MECH-01（5-1 首通 DaveShift=2500 滑入被跳过、Intro 期可点卡）在本轮独立双窗复验为已修。** 800×600 与 1280×720-Wide 均从 AddChild 前开始、从 tick0 只 `await ProcessFrame`（TimeScale=1；另加 TimeScale=20 压力对照）：5-1 `first-1201` shift2500，4 条 Dave 对话只用 `rt.AdvanceDaveDialogue()` 清掉；首可见 chooser UI 在 `Timeline6500/Effective4000` 为 **Intro / SlidingIn / age0**（800 `clock650 uiClock650`），不再 age25/Interactive/offY0。整个 Intro 0 个 Interactive 样本，无 SlidingOut/None/重开；全部可见 UI 样本 `age == SimClock − slideStartClock`，`leadDistinct=[0]`。首 PhaseChooser 在 `Timeline6750/Effective4250`，800 `clock676/entry675/age26`、1280 `clock675/entry675/age25`；即 `25 + max(0, clock−entry)`，不再永久 +25 领先。
- **R104 新指针门成立且没有挡住正常选卡。** SlidingIn 期间对 SUNFLOWER 槽中心调用真实 `HandleChooserPointerDown` 返回 false，SUNFLOWER 仍 `InChooser`、bank0、selection0；进入 PhaseChooser/Interactive 后同一真实 handler 接受：bank0→1、state `FlyingToBank`、selection=[SUNFLOWER]。随后两窗都真实选 6 卡（SUNFLOWER, CABBAGE_PULT, PEASHOOTER, WALL_NUT, SNOW_PEA, CHERRY_BOMB）→真实 Start down/up 无警告→`SlidingOut`/`None`→**真实 Battle**（10 waves / plan10 / 25 预置盆 / sun50 / cards6 / timeline10880）；全程未 Seek/Step/helper 跳时钟。TimeScale=20 的同类自然流程也走通。
- **R14-DATA-OBS-01（5-2 单帧跨整窗 age 少记）也关闭。** 5-2 自然 tick1→chooser：TimeScale1 首可见 UI `tl4000 clock400 age0 SlidingIn`，首 Chooser `tl4250 clock425 age25 entry425`；`age==clock−400` 所有可见样本一致（800 32 可见样本、270 总样本），无 lead/无 undercount。TimeScale20 时 800 首可见 `slidingIn clock411 age11`，下一帧 `PhaseChooser clock511 age111 entry425`；R104 计入 entry 后同帧 preview-only ticks，`age=111=511−400`（旧公式会只给25），预览 elapsed==SimClock 全保持。1280 同过。
- **新角度（作者 R104 未跑）：5-1 DaveShift=2500 的「整窗单帧 overshoot」**。写探针从 5-1 fresh profile `SeekTo6400`（clock0/age0/rtTick641，UI None）后手动一次 `_Process(0.40)=+40 logical ticks`（双窗同值）：clock40 且 `ChooserEntrySimClockTick=35`，`PhaseChooser/timeline6750/effective4250/runtime tick676/Battle0`，UI **Interactive age30 = 25+(40−35) = clock−slideStart(10)**（旧硬编码25会少5）；再 `_Process(0.01)`→clock41/age31/elapsed+1，runtime tick冻结676；此时真实 SUNFLOWER pointer 被接受（bank+1）。证明 entry 字段和 PhaseChooser overshoot 分支对 shift2500 也正确。
- **数据 / route / advisor 无回归、无新 FAIL**：本轮 fresh 重跑上一轮同源独立程序化审计 `W5Review13DataProbe`（未改其断言），800×600 **24 PASS / 0 FAIL**，5-2 v3/池/预算/门禁/advisor 全绿（§4）。官方与 Core 亦全绿（§2）。

**证据一句话**：本席最终独立 scratch 800×600 `w5r15d_final_800b` **44/0**、1280×720-Wide `w5r15d_final_1280` **44/0**；官方 R93W5M2Probe 双窗各 **136/0**；R49 5-1 边界双窗各 **144/0** + VALUES91/0；Core **1960/0**；独立 data/advisor探针 **24/0**。

## 1. 范围 / 已读 / 方法

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 首通/replay deferral、5-1/5-2、预置盆/Dave/warning 相关节；`W5_M2_R104.md` 全文、`W5_M2_R103.md`（含 R104 顶部指针）、R93–R102 结论/修法摘要；`INDEPENDENT_W5_M2_REVIEW1..14_{DATA,MECH,VISUAL}_R141.md` 各轮标题/结论/FAIL摘要（R14 DATA、R14 MECH 全文）；`W5_M1_R49..R93.md` 各轮标题/结论/修法摘要。原版/项目锚：`CutScene.cpp:61-62,1126-1133,1344,1412`、`Widget\SeedChooserScreen.cpp:514-554`；项目 `LevelScene.SeedChooser.cs:203-227,438-471,827-833`、`LevelRuntime.cs:364-369,827-837`、`LevelRuntime.Advance.cs:129-137,275-282,537-550`，以及 `git diff 65dfca7..157ca67` 的 R104 三处生产改动。
- 范围：只验 **5-2 / 5-1 / R104 近期改动**；首通范围；**W5 finished-adventure replay 按 WORLD5_SCOPE/R96 明确 deferred**，本报告不据此 PASS/FAIL；不重扫 4-1 之前或第四大关旧全量；不扩验 5-3..5-10。
- 只读：未改 production/test/data、未 commit。构建只在仓外 scratch；主仓只新增本报告。
- **本轮新角度（相对 R104 作者探针）**：① 5-1 natural **TimeScale20**（作者只验5-2 20×/5-1 1×），看到中途 SlidingIn（800 age19@clock696 / 1280 age21@clock684）后再跨 entry，验证 overshoot 与 gate 在 DaveShift 下也成立；② 5-1 真实 full-flow 到 Battle（作者只点到首卡即停）：SlidingIn 拒绝→Chooser 接受→6卡→Start→SlidingOut/None→Battle，双窗双速；③ 5-1 确定性单帧 +40 tick（作者 overshoot 仅5-2）；④ 独立审计程序 fresh 重跑审 5-2 data/route/advisor；⑤ 逐样本核对 `ChooserEntrySimClockTick` 与 age 的等式，而非只查 age≥25。
- 独立 scratch：把上一轮仓外 scratch 复制到 `work\w5-m2-review15-data-r141\scratchproj`，`src` 全量从 HEAD 157ca67 robocopy 同步；仅在外侧 scratch 新增 `src\Dev\W5Review15DataProbe.cs/.tscn`（保留上一轮 R13 审计探针），未动主仓生产/测试。真实 Godot 窗口：800×600 visible800×600；1280×720-Wide visible1066×600/window1280×720。profile 5-2 Level42/Unlocks≤33+SHOVEL（池34），5-1 Level41/≤32+SHOVEL（池33，不含 FLOWER_POT），AdventureFinished=false/EN/Purchases0/Coins0，seed20261277u，`--mute`。

### 1.1 R104 生产改动核对（只读）

- `git diff 65dfca7..157ca67 -- src/Level/...`：`BeginChooser` 的 Intro 分支从 raw Timeline 改为 `(_runtime.EffectiveCutsceneTick − 4000)/10` clamp[0,25]；PhaseChooser 分支改 `elapsed = SlideTicks + max(0, SimulationClockTick − ChooserEntrySimClockTick)`；pointer-down 加 `_runtime?.Phase != LevelPhase.Chooser` 门。`LevelRuntime` 新增只读 `ChooserEntrySimClockTick`，三处自然进入 Chooser（Advance checkpoint / EnterAfterIntro / SkipIntro）记录 `_clock.Tick`。未改其他公式/数据/旧关。
- 对照源码：`LevelRuntime.cs:827-837` `ChooserEntryTick=min(4250+DaveShift, introEndTick)`、`ChooserSlideOnDue` 用 Effective≥4000 且 Timeline<entry；`LevelRuntime.Dave.cs:197` Effective=max(0,Timeline−DaveShift)，5-1 first-1201 `_daveShiftTicks=2500`；5-2 shift0。R104 的 effective 分支与 PhaseChooser entry+overshoot 分支在本轮实测均落到正确逻辑值（§3）。

## 2. fresh 官方 / Core 双窗（本席实跑）

| 检查 | 结果 | 证据（相对 DSH 工作区） |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 5-2 800×600（fresh build，0 error/0 warning） | exit0；**136 / 0**；24 PNG | `runs\w5r15data_m2_800\run.log:3159` SUMMARY；3945 行/598495B；SHA256 `7A4C1757A52A7FCDAE06F22AFE10A9A25B1380831C44EE1705CA2A72E8A59591` |
| 官方 `R93W5M2Probe` 5-2 1280×720-Wide（同二进制 -NoBuild） | exit0；**136 / 0**；24 PNG | `runs\w5r15data_m2_1280\run.log:3167` SUMMARY；3949 行/599062B；SHA256 `426A0B049A3343245C97E52554D23A965B3F79FF1A117F505F02BD9B602215DD` |
| 官方 `R49W5M1Probe` 5-1 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r15data_m1_800\run.log:2425` SUMMARY；VALUES `pass=91 fail=0 potCount=25 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；3091 行/430755B；SHA256 `6128E5D45544F40B309044096958070A64DC4EE70E3DEF785B9D896487B2E3FF` |
| 官方 `R49W5M1Probe` 5-1 1280×720-Wide（-NoBuild） | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r15data_m1_1280\run.log:2425` SUMMARY，同 VALUES；3088 行/430793B；SHA256 `7710CCFA48565C394C633A142409C86C2DCB7842BF0702075798268F05F93ED8` |
| Core 全量 `dotnet test ... --no-build --nologo` | exit0；**1960 passed / 0 failed / 0 skipped**；16s | `work\w5r15data_core.out`（334B，SHA256 `E4D386AB68CBE9C4378E9FBD08F1B0072336D9EB4428A2E86C26BE7679B6ACED`） |
| 独立 R13 数据/route/advisor 探针在 HEAD 重跑（800×600） | exit0；**24 / 0**；completed=True | `runs\w5r15d_r13probe_800\run.log:15-24,454`；573 行/98587B；SHA256 `03A3B6678E2E754505DF639DB84C1CDE430F8215E4866E91A02C414E815AFC` |
| **本席独立 R15 scratch 800×600 最终版** | **44 pass / 0 fail**；completed=True | `runs\w5r15d_final_800b\run.log:1040` SUMMARY；1385 行/232597B；SHA256 `8145C3B53E8315CDE63E2722F593922D3ADB3C9FCA99ED741A6C78780A0095EE` |
| **本席独立 R15 scratch 1280×720-Wide 最终版** | **44 pass / 0 fail**；completed=True | `runs\w5r15d_final_1280\run.log:1040` SUMMARY；1385 行/232639B；SHA256 `83F1ADD94403F555FAABEA99B5FEBEFA37EA97432C40E09DB8EDF2909674CA7A` |

官方 5-2/5-1 日志中 `R93M2 FAIL` / `R49 FAIL` 计数为0；R104 作者新增的 5 项（136=131+5）在本席官方双窗日志内均 PASS。

### 2.1 本席 scratch 构建 / 源码指纹

- scratch build：`work\w5-m2-review15-data-r141\scratch-build.log` exit0 **0 error / 163 warnings**，SHA256 `9D5005A514566570C25BE4C8593A6ED91210467F1E2F0171839288D9C5E3C164`；probe `work\w5-m2-review15-data-r141\scratchproj\src\Dev\W5Review15DataProbe.cs` 44140B，SHA256 `237163D0717BE7E32706EDC73B7143C768C686DBE6A2B07DE849239723A5471F`；runner `work\w5-m2-review15-data-r141\run-scratch15.ps1` SHA256 `1DF157FA0761A6198FAE855D9D42CD84A1833226961DE9BF0E4ABD1548EA8C0B`。
- 最终版每个场景独立 `Safe` 捕获异常；5-2 Natural52(scale1/20)、5-1 Natural51(scale1/20)、Deterministic51Overshoot。5-1 的点击是反射调用场景真实 `HandleChooserPointerDown`/`HandleChooserPointerUp`/`ChooserSlotCenterForTest`（非 OS 原始鼠标）；未调用 Seek/Step/AdvanceChooser/Settle 辅助（唯二确定性场景显式 `SeekTo6400` 后手调 `_Process`，报告已标明）。

## 3. 独立实窗结果（仓外；全部最终 44/0 两窗）

### 3.1 5-1 首通自然 TimeScale=1（R14-DATA-01 / MECH-01 关闭）

800×600 `runs\w5r15d_final_800b\run.log`（5-1 base 段 `:395-484`）；1280-Wide `runs\w5r15d_final_1280\run.log` 同结构 `:395-484` 均 PASS。

| 实测项 | 800×600（最终版 `:395`） | 1280×720-Wide（最终版 `:395`） |
| --- | --- | --- |
| profile / Dave | `first-1201 shift=2500`，clicks4（`AdvanceDaveDialogue`），池33，首样本 Intro/tl10（800）/tl10（1280） | 同 |
| 首个可见 chooser UI | `seq387 phase=Intro ui=SlidingIn tl=6500 eff=4000 clock=650 rtTick=650 age=0 uiClock=650 due=True` | `seq387 Intro SlidingIn tl6500 eff4000 clock650 rtTick650 age0 uiClock650 due=True` |
| 首个 PhaseChooser | `seq398 Chooser Interactive tl6750 eff4250 clock676 rtTick675 age26 uiClock676 entryClock675 battle0` | `seq398 Chooser Interactive tl6750 eff4250 clock675 rtTick675 age25 uiClock675 entryClock675 battle0` |
| Intro Interactive 样本 | 0；无 SlidingOut/None；可见16样本，单调，Interactive入口1 | 0；同左，PASS |
| `age − (clock−slideStartClock)` distinct | **[0]**（slideStartClock650，first slide ticks0） | **[0]**（slideStartClock650） |
| 滑入期间真实 pointer-down | seq387 clock650 age0 tl6500：rejected=True；SUNFLOWER仍`InChooser`，bankAfter0，selection0，phaseIntro（`:401`） | PASS（同断言） |
| 进入 Chooser 后真实点击 SUNFLOWER | accepted：bank0→1，state `FlyingToBank`，selection=[SUNFLOWER]（`:403`） | PASS |
| 再选5张（SUNFLOWER,CABBAGE_PULT,PEASHOOTER,WALL_NUT,SNOW_PEA,CHERRY_BOMB） | bank6/6，selected恰六张，warning=''（`:409`），无 helper | PASS |
| 真实 Start pointer down/up | warning=''，ChooserSelected=6，phase=LawnLay（`:416`） | PASS |
| 确认后 UI 收尾 | sawSlidingOut=True，sawNone=True，最终 ui=None，无 stuck Interactive（`:483`） | PASS |
| 自然 Battle | `phase=Battle battleTick=1 timeline=10880 waves=10 plan=10 pots=25 sun=50 cards=6`（`:484`） | PASS（同首通首通值） |

→ R103 在 R104 后实际行为：`tl6500` 从 age0 开始滑入，25 个逻辑 tick 后 `tl6750` 与 runtime 进入 Chooser 同帧 Interactive（800 的 clock676 与 entry675 差1表示同帧1个 post-entry preview tick，age=26=25+1；1280 age25=clock675-entry675+25）。不再有 Intro Interactive、提前点卡或 age+25。

### 3.2 5-1 首通自然 TimeScale=20（新角度，双窗）

800 final `:792-881`，1280 final同段。两者 `leadDistinct=[0]`、`introInteractiveSnapshots=0`、`Interactive entries=1`。

| 项 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| 首采样 | seq0 ms391 Intro tl400 eff0 clock40 rtTick40 age0 | seq0 ms376 Intro tl270 eff0 clock27 rtTick27 |
| 首个可见 UI | `seq18 Intro SlidingIn tl6690 eff4190 clock696 age19 uiClock696 due=True` | `seq18 Intro SlidingIn tl6710 eff4210 clock684 age21 uiClock684 due=True` |
| 推导 slideStartClock | 677（696−19） | 663（684−21） |
| 首 PhaseChooser | `seq19 Chooser Interactive tl6750 eff4250 clock796 rtTick702 age119 entryClock702` | `seq19 Chooser Interactive tl6750 eff4250 clock784 rtTick688 age121 entryClock688` |
| 25+overshoot 校验 | 25+(796−702)=119；clock−slideStart=796−677=119 | 25+(784−688)=121；784−663=121 |
| SlidingIn 真实 pointer | seq18 rejected=True（`:798`），InChooser/bank0/selection0/phaseIntro | 同样 rejected=True；InChooser/bank0 |
| 之后真实操作 | 接受SUNFLOWER→6卡无警告→Start→SlidingOut/None→Battle battleTick21 waves10/plan10/pots25/sun50/cards6（`:800-881`） | 同 PASS，Battle战况同值 |

→ 20× 属粗粒度帧（一帧多逻辑tick）：首可见可为 Intro/SlidingIn 年龄19/21（800也有一次直接跳到Chooser且 age=25 的早期迭代），或直接到 PhaseChooser；两种都由逻辑 `clock−slideStart`/entry+overshoot 等式覆盖，**不是** 旧 age25 领先；无 Intro Interactive。时间倍率只改变观察粒度，不改变逻辑 tick 权威。

### 3.3 5-2 自然 tick0 基线与 20× overshoot（R14-DATA-OBS-01 关闭）

- 800 base `:161-176`：首样本 seq0 Intro tl0 clock0 age0；firstUi `seq238 Intro SlidingIn tl4000 eff4000 clock400 rtTick400 age0 uiClock400 due=True`；firstChooser `seq251 Chooser Interactive tl4250 clock425 rtTick425 age25 uiClock425 entry425`。`visible=32`、总样本270，`ageMinusLogicalDistinct=[0]`、`aligned=True`；`age==SimClock−400` 所有可见样本，无 lead 无 undercount；R102 preview `elapsed==clock` 全样本（270 samples，timer/alt独立正弦0 mismatch；minAlt0 maxAlt80）；相邻可见帧 dAge==dClock、dPreview==dClock 0 bad；所有 PhaseChooser 样本 rt.Tick425/TL4250/Battle0/UI Interactive。**1280同过**。
- 5-2 hitch 800 `:629-644`：seq0 Intro tl10 clock1 elapsed1；firstUi `seq10 Intro SlidingIn tl4110 clock411 age11 elapsed411`；firstChooser `seq11 Chooser Interactive tl4250 clock511 rtTick425 age111 uiClock511 entry425`，expectedAge=111，R104旧公式在此只会25；`ageMinusLogicalDistinct=[0]`、preview elapsed==SimClock全样本、无 SlidingOut/None/reopen、entries1；后续 clock551/age151。**1280同过**（首/次样本均44项PASS）。
- 基线与 hitch 均验证 `firstChooser.Age == 25 + max(0, SimClock − ChooserEntrySimClockTick)` 且 entryClock>0（800 base/hitch `:164/:632`）；R104 `SimClock>0` synthetic 路径不在此两自然场景，未对其新增断言；官方 R93/R49 的既有手动/全链检查仍全绿。

### 3.4 5-1 确定性单帧 overshoot（DaveShift2500，新角度，双窗）

800 final `:967-971`；1280 final同段同值。方法：TimeScale0 排空旧delta后 fresh5-1 AddChild/await，`rt.SeekTo(6400)`（tl6400/eff3900/clock0/rtTick641/ui None/age0），再 `_Process(0.40)` 一次。手动 `_Process` 是确定性夹具，不冒充自然 `ProcessFrame` 结果。

| 项 | 实测（两窗一致） |
| --- | --- |
| 起点 | `start tl6400 eff3900 clock0 age0 rtTick641 ts0 elapsed641 phaseIntro daveShift2500` |
| 一帧后 | `tl6750 eff4250 phaseChooser tick676 clock40 entryClock35 age30 uiInteractive elapsed681 battle0` |
| 等式 | entry35 ⇒ slideStart10；age30 = 25+(40−35)=40−10；不是旧25；runtime tick冻结在676（SeekTo rtTick641+35） |
| 下一 `_Process(0.01)` | clock41 age31 uiInteractive elapsed682（+1），rt Tick676/TL6750/Battle0 |
| 同帧后真实点 SUNFLOWER | down=True，bank0→1，selection=[SUNFLOWER]，UI Interactive并非点不动（`:971`） |

→ R104 的 `ChooserEntrySimClockTick` 在 5-1 进入时也正确记录；`PhaseChooser` 分支对 shift2500同样给出 `clock−entry+25`，未把同帧5个post-entry preview ticks漏记。

## 4. 5-2 数据 / route / advisor fresh 复核（独立可执行审计重跑）

`runs\w5r15d_r13probe_800\run.log:15-24` 在本席新 scratch 对 HEAD 157ca67 实跑 `R13D SUMMARY ... pass=24 fail=0 completed=True`；这些是独立于作者的断言/程序化 oracle，非引用旧轮结果：

- **5-2 v3**（`:15`）：schema3/cap levelScene true/terrain roof rows5 playable0..4/sun50/coinDrop true/index42；**池**（`:16`）：5-2 chooser cap10 req6，pool34恰SeedType0..33顺序，first PEASHOOTER/last FLOWER_POT，5-1 pool33恰其前33（不含 FLOWER_POT）；**allowed/波次**（`:17`）：5项 ZOMBIE/CONEHEAD/POLE_VAULTING/BUCKETHEAD/BUNGEE，first1800，20 waves，flags[9,19]，无intro Dave，reward KERNEL_PULT，next5-3，opt-in false；**20波预算算术**（`:18`）：base=i/3+1、flag9/19 plain=min(base,8)、int(base*2.5)−plain−1、intros空，arithBad0/forcedBad0，b9=5/b19=9/w19forced=8；**intro/music/屋顶街景**（`:19`）：intro8380/5 keyframes/end6000/PLAYERS_ROOF/street5类型[Z_01,Z_02,Z_05,Z_03,Z_21]cap10/无dave，music grazetheroof，introMusic chooseyourseeds，bg5/−220/slots6/lawn550/ready1830。
- **route/边界**（`:20-21`）：Area5 implemented恰[5-1,5-2]；5-3 unsupported reason含 `schemaVersion 2`；5-10 cap=false；4-10仍implemented；P_34 Implemented / P_35 DataOnly；5-2预置盆格20。
- **advisor**（`:22-23`）：5-2 roof下 FLOWER_POT=None、PUFF_SHROOM=Nocturnal、PLANTERN=NeedsFog、SPIKEWEED=OnRoof、LILY_PAD=NeedsPool、GRAVE_BUSTER=NeedsGraves；CrazyDaveSeedWeights roof TORCHWOOD=0，权重1恰18项，FLOWER_POT权重1。6张含 SUNFLOWER+FLOWER_POT→warning空；无日照无盆6张→严格序 `[SEED_CHOOSER_SUN_WARNING, SEED_CHOOSER_ROOF_WARNING]`；COFFEE_BEAN只清 PUFF的Nocturnal不清 PLANTERN的NeedsFog等独立 plant保护断言全PASS。**未发现 data/route/advisor mismatch**。
- 5-1 边界：本轮 fresh 官方 R49 双窗各144/0，VALUES91/0（potCount25、bungeeWaves[5,9]、sky2、releasedDrops1、awardSeed FLOWER_POT、savedLevel42、hasFlowerPotTrue）；与 R14 一致。

## 5. 探针自误透明记录（不是产品 FAIL，不计入最终44/0）

- `runs\w5r15d_indep_800\run.log` 42/2、`runs\w5r15d_indep_800b\run.log` 42/2、`runs\w5r15d_final_800\run.log` 43/1：全部失败落在**本席自写** `Deterministic51Overshoot` 的夹具期望值，而非产品行为；实际日志从第一次起均显示正确 `entryClock=35/age30` 等。原因：① 前场景 TimeScale20 后立刻设0/AddChild，第一帧残留大delta使 fresh clock先走33；加 `Engine.TimeScale=0; await Frames(3)` 排空后 start clock0，产品 age/entry行为不变；② 本席误把 `SeekTo(6400)` 后 runtime `Tick` 当425；实际此时 rtTick=641，`_Process(0.40)` 过entry后为676，R104 没承诺此手动场景 tick425（425是作者从clock0自然起点/SeekTo3970的数值），改成 `rt.Tick==startTick+35` 后通过。
- 最终 `w5r15d_final_800b`/`final_1280` 是修订夹具后的干净 44/0；最终探针/runner/SHA 见 §2.1。未改主仓 production/test 以迁就探针；上一轮 R14 同源探针在 R103 的 4 FAIL 本轮全不再出现。

## 6. 诚实边界 / 未做（不写成 PASS）

- 未重扫 4-1 之前或第四大关旧全量；未验 W5 finished-adventure replay（W5_SCOPE/R96 deferred）；未验 5-3..5-10；未自然打完 20 波/通关/奖励页（官方136/0内仍含 R99/R101等历史项，本席不把旧项当本轮新证据；R13审计重跑仅800单窗）；未听感（--mute），未 HD/CN；未用OS真实鼠标（独立探针反射调用真实handler；官方探针自跑）。
- 未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate；作者自报的这些门禁不是本席测量。Core1960/0、官方R93136/0×2、R49144/0×2、独立scratch44/0×2、R13审计24/0是本席fresh实跑。
- 未测任意 >500 逻辑 tick 的超大单帧/任意 stall；本轮只测确定性 +40 tick、自然 TimeScale1 与20。超高倍率下多逻辑tick同帧的 age>25 是 entry+overshoot 同钟结果，非提前交互（Phase已Chooser）；未以低倍率下性能/帧调度保证作额外声明。
- 开工时主仓clean；落盘时 `git status --short` 只有本文件与并行席另写的 `INDEPENDENT_W5_M2_REVIEW15_MECH_R141.md`（非本席）；未 commit、未改production/test/data。

## 7. 复现命令 / 证据索引

```powershell
# 官方（locale-neutral r13data runner；同R14 DATA）
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r15data_m2_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r15data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r15data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r15data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
Set-Location D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
# 本席 scratch 已 dotnet build（scratchproj）
pwsh -NoProfile -File work\w5-m2-review15-data-r141\run-scratch15.ps1 -Tag w5r15d_final_800b -Res 800x600 -TimeoutSec 300
pwsh -NoProfile -File work\w5-m2-review15-data-r141\run-scratch15.ps1 -Tag w5r15d_final_1280 -Res 1280x720 -Wide -TimeoutSec 300
pwsh -NoProfile -File work\w5-m2-review15-data-r141\run-scratch15.ps1 -Tag w5r15d_r13probe_800 -Res 800x600 -Scene res://src/Dev/W5Review13DataProbe.tscn -TimeoutSec 300
```

| 关键证据（相对 DSH 工作区） | 值 |
| --- | --- |
| 官方 5-2 800 / 1280 | 136/0 ×2；`runs\w5r15data_m2_800\run.log:3159` SHA `7A4C1757…59591`；`..._1280\run.log:3167` SHA `426A0B04…215DD`；各24 PNG |
| 官方 5-1 800 / 1280 | 144/0 ×2、VALUES91/0；`runs\w5r15data_m1_800\run.log:2425` SHA `6128E5D4…2E3FF`；`..._1280\run.log:2425` SHA `7710CCFA…5F93ED8`；各37 PNG |
| Core | `work\w5r15data_core.out` 1960/0/0，SHA `E4D386AB…B6ACED` |
| **R15 独立最终 800 / 1280** | **44/0 ×2**；`runs\w5r15d_final_800b\run.log:395-484,792-881,967-971,1040` SHA `8145C3B5…095EE`；`runs\w5r15d_final_1280\run.log` 同行号 SHA `83F1ADD9…4CA7A` |
| R13 数据/advisor 探针 at HEAD | `runs\w5r15d_r13probe_800\run.log:15-24,454` 24/0，SHA `03A3B667…5AFC` |
| 最终 scratch probe / runner / build | `work\w5-m2-review15-data-r141\scratchproj\src\Dev\W5Review15DataProbe.cs` SHA `237163D0…A5471F`；`run-scratch15.ps1` SHA `1DF157FA…8C0B`；`scratch-build.log` 0 error/163 warnings SHA `9D5005A5…3C164` |
| 主仓 R104锚 | `src\Level\LevelScene.SeedChooser.cs:203-227,438-471,827-833`；`src\Level\LevelRuntime.cs:366-369,827-837`；`src\Level\LevelRuntime.Advance.cs:134,279,546`；`LevelRuntime.Dave.cs:197`；`Core\SeedChooserLayout.cs:23,68` |

**最终判定：W5-M2 第十五轮数据 / 交互 / 预览席，审定 HEAD `157ca67`，首通范围：PASS — 新 FAIL=0。** R14-DATA-01/R14-MECH-01 的 5-1 自然滑入/提前可交互与 R14-DATA-OBS-01 的 5-2 单帧 overshoot 少记，经独立双窗 fresh 探针（含新 5-1 20× 与 5-1 单帧+40tick 角度）均关闭；5-2 data/route/advisor 独立审计24/0，官方/Core全绿。未改 production/test、未 commit，本席仓内仅新增本文件（另有并行席 MECH 报告，非本席）。
