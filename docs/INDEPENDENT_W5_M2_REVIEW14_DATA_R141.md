# W5-M2 第十四轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review14-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review14`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`65dfca740c00ba356f9a3ca5e1384160f4740a67`（`65dfca7`，R103 chooser UI 逻辑钟修复）。开工 `git status --short` 为空；本席只读 production/test/data、未 commit；仓内只新增本文件（落盘时 `git status --short` 仅本文件未跟踪）。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文相对此根的路径）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`；scratch=`work\w5-m2-review14-data-r141`。

## 0. 结论（先给 lead）

**FAIL — 本席在 R103 新代码上发现 1 个阻断性新 FAIL（5-1 首通自然时钟，双窗复现），另 1 个低危边界观察（5-2 高倍速整窗单帧跳过）。**

- **W5M2-R14-DATA-01（阻断，新）**：R103 的 `BeginChooser` natural seeding 用 **raw `TimelineTick − 4000`** 计算“自滑入起过了多少 tick”，但 5-1 首通有 Dave 变体 `first-1201`，`_daveShiftTicks=2500`，此时 `TimelineTick=6500` 才对应原版有效 cutscene 4000（滑入起点）。`(6500−4000)/10=250` 被 clamp 成 25 → `_chooserUiClockTick = SimulationClockTick − 25` → 同帧 `UpdateChooserClock` 一次补 25 tick：**chooser 在 timeline 6500/effective 4000 的同一帧就 age=25、UI=Interactive，完全跳过 25-tick 滑入；随后 runtime 仍在 Phase.Intro 的 25 个 tick（timeline 6500..6740）里 chooser 已经 Interactive 并接受真实指针选卡**；到 timeline 6750 runtime 进入 Chooser 时 age 已是 50（应 25），之后 permanent 领先 +25。800×600 与 1280×720-Wide 双窗一致。根因见 §4（`src/Level/LevelScene.SeedChooser.cs:203-212`，特别是 :209 用了 `TimelineTick` 而非 `EffectiveCutsceneTick`；原版 `CutScene.cpp:1126-1133` 的滑入区间是 `4000+mCrazyDaveTime .. 4250+mCrazyDaveTime`）。
- **W5M2-R14-DATA-OBS-01（低危，非阻断，新观察）**：当 **单帧** 从 timeline<4000 直接跨到 ≥4250（帧末已是 Phase.Chooser，之前没有任何一帧停在滑入窗口里）时，`BeginChooser` 走 `Phase==Chooser` 分支，`elapsed=min(25, (4250−4000)/10)=25`，**没有把同帧 4250 之后的剩余 SimClock tick 计入 UI age**：800/1280 自然从 tick0 以 `Engine.TimeScale=20` 跑时，首帧可见 UI 为 `clock=430, age=25`，而 R103 自己声明的语义（`age = clock − slideOnClock`，slideOnClock=400）应为 30，差 −5 并永久保持。UI 在该帧已是 Interactive（≥25），无提前交互、无 SlidingOut/None/重开，属内部 age 少记；但和 R103 自测断言的 `age == clock−3` 不变量不一致（其 jitter 场景只覆盖到交接帧 clock==slideOnClock+25）。**不计入阻断 FAIL，建议随 DATA-01 一并修**（见 §3.4）。
- 其余本轮 fresh 复核全绿：官方 `R93W5M2Probe` 800/1280 各 **131/0**；`R49W5M1Probe` 800/1280 各 **144/0**、VALUES 91/0；Core **1960/0**；本席独立 5-2 自然 tick0 的 800/1280 各 **18 PASS / 4 FAIL（4 个 FAIL 全是同一条 5-1 根因的 4 个断言）**；上一轮 R13 独立探针在 R103 HEAD 重跑 800 为 24/0（含 5-2 数据/route/advisor 的 StaticAudit）。

**为什么官方双窗 131/0×2、144/0×2 看不见**：R93 的 R103 新检查全部 `SeekTo(3970)` 后手工 `_Process(delta)`（`SimClock.Tick` 从 0 起）；R49 的 5-1 场景通过 `SeekTo(...)` 纯 `Step()` 快进（`SimClock.Tick` 恒 0），`BeginChooser` 的 `naturalBegin` 要求 `SimulationClockTick > 0`，天然不进这个分支。R49 的 5-1 扫描 `rt.SeekTo(rt.TimelineTick+1)` 后 UI age 仍按合成路径 age0 滑入 25 tick。因此 **只有从 tick0 起真实 `_Process`（尤其 5-1 Dave 被玩家点掉后自然继续）才能暴露**。

## 1. 只读边界 / 已读 / 方法

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 首通/replay deferral、§2.1 逐关表、§2.2 种子池、§2.3 屋顶/Dave/预置盆、§0 摘要（全文 grep 定位）；`W5_M2_R93` 结论、`R94..R102` 关键修法、`R101/R102/R103` 全文（含 R101/R100 顶部更正指针）；`INDEPENDENT_W5_M2_REVIEW1..13_{DATA,MECH,VISUAL}_R141.md` 各轮标题/结论速查，REVIEW13 DATA 全文；`W5_M1_R49..R93.md` 29 份标题/结论速查。原版直读：`CutScene.cpp:61-62,1126-1133,1344,1412`；`Widget/SeedChooserScreen.cpp:514-554`；R13/R12 报告中引用的 `Board.cpp`、`Zombie.cpp` 锚点沿用（本轮不重读全部）。
- 只读：未改 production/test/data、未 commit；构建只在仓外 scratch；主仓 `git status --short` 在报告落盘前为空。范围：只验 **5-2 / 5-1 / R103 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 deferred，不据此 PASS/FAIL；不重扫 4-1 之前或第四大关旧全量。
- **本轮新方法（与 R103 作者自测不同）**：① 5-1 首次冒险 profile（Level41，池 33，不含 FLOWER_POT）从 **AddChild 之前 `Engine.TimeScale=1`** 开始，全程只 `await ProcessFrame`，**不调用 SeekTo/Step/AdvanceChooserForTest/SettleChooserForTest**；Dave 对话（4 条，1201-1204）用与玩家点击同一入口 `LevelRuntime.AdvanceDaveDialogue()` 清掉（`LevelScene.Dave.cs:739-758` / `LevelScene.cs:4223-4227` 的真实点击/空格路径），然后等自然滑入和交接；这是 R103 作者与 R49 探针都未覆盖的“SimClockTick>0 的 5-1 naturalBegin”。② 5-2 同法自然 tick0 基线对照（daveShift=0）。③ 5-2 从 tick0 设 `Engine.TimeScale=20` 做自然高倍率 hitch。④ 双窗 800×600 / 1280×720-Wide。

## 2. fresh 官方双窗 + Core（本席实跑，非作者自报）

| 检查 | 结果 | 证据（相对 DSH 工作区） |
| --- | --- | --- |
| 官方 `R93W5M2Probe` 5-2 800×600 | exit0；**131 / 0**；24 PNG | `runs\w5r14data_m2_800\run.log:2703` SUMMARY；R103 段 `:2480` 起；SHA256 `76FDBD35BA251E02DDFAEB34AB7E432BEE17CD9FFBB994EBBE6D1EDA1470C1BD`（3359 行） |
| 官方 `R93W5M2Probe` 5-2 1280×720-Wide（同 DLL `-NoBuild`） | exit0；**131 / 0**；24 PNG | `runs\w5r14data_m2_1280\run.log:2711` SUMMARY；R103 段 `:2488` 起；SHA256 `BBABDA669F0BD2EAC2B768B49AC2064B6B92EA959C6213374A34F689A8A97B7A`（3357 行） |
| 官方 `R49W5M1Probe` 5-1 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r14data_m1_800\run.log:2425` SUMMARY，`:536` VALUES（potCount=25 bungeeWaves=[5,9] sky=2 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True）；SHA256 `39BB19D19FD5AEE5E57675E58654B08A27134FBF80A94C4B33FADDFB5B94E534` |
| 官方 `R49W5M1Probe` 5-1 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r14data_m1_1280\run.log:2425` SUMMARY，`:536` VALUES；SHA256 `1A9AA20401F38486C2E902B060C190E2E029B5DE65962D708D866BD9B620E63F` |
| Core 全量 `dotnet test ... --no-build --nologo` | exit0；**1960 / 0 / 0**；14 s | `work\w5r14data_core.out`（334 B）；SHA256 `71EEAC4E100EBE282091DB3173D0E6393D4061568F8BCD7C51E722921528BE68` |
| **本席独立 scratch 800×600** | pass **18 / fail 4**（4 FAIL 全为 DATA-01 的 4 个断言）；completed=True | `runs\w5r14d_indep_800c\run.log:557` SUMMARY；SHA256 `F00FD52B59D092F5694A54ED7231AD717B757A6F9EA58A0A4B16B5077A848F55` |
| **本席独立 scratch 1280×720-Wide** | pass **18 / fail 4**（同 4 个断言）；completed=True | `runs\w5r14d_indep_1280\run.log` SUMMARY（行号同 557）；SHA256 `42707A549187B7CE8995E313D8E35E91FD1BD68B8CE043B747208A02F3C07CDE` |
| （附加）R13 独立探针在 R103 HEAD 重跑 800 | exit0；**24 / 0**（含 5-2 data/route/advisor StaticAudit；自然 tick0→6 卡→Start→Battle；store freeze） | `runs\w5r14d_r13probe_800\run.log:454`；SHA256 `5B776E76D8958887942FB8DF64C79F3E2B07426D93878AA203CECA993EC63B96` |

官方 5-2/5-1 日志中 `R93M2 FAIL` / `R49 FAIL` 计数为 0；R103 的 `r103b_800`/`r103_final_1280` 新增检查在本轮 131 项内均 PASS（例 800 `:2480-2484` 的 hitch 4020/4240/4250 段）。

## 3. 本席独立 scratch 实窗（仓外；新角度）

### 3.1 取证配置

- scratch 工程：`work\w5-m2-review14-data-r141\scratchproj`（复制 R13 scratch 后把 `src` 全量同步到 HEAD 65dfca7，另加 `src\Dev\W5Review14DataProbe.cs/.tscn`；旧 `W5Review13DataProbe` 保留）。主仓生产文件哈希：`src\Level\LevelScene.SeedChooser.cs`/`LevelRuntime.cs` 与 scratch 同源（scratch 的 src 由主仓 robocopy /E 同步）。
- scratch build：`work\w5-m2-review14-data-r141\scratch-build.log` exit0 **0 error / 163 warnings**，SHA256 `3CE05FEC69326E19FD2FCEBDE0F4A5453AB01BDDE2F59B93667D6EB4F72BF4D6`；probe `W5Review14DataProbe.cs` SHA256 `F258D79347A3A599F5E43DB898142D9A89406BBAA82D23985D1D0D5DD71AA76A`；runner `run-scratch14.ps1` SHA256 `555A291AF351ADBCB41FDF20E4A64AA18D17E0948A2543E9E3FE112CF1AD7109`。
- 真实 Windows Godot 窗口：800×600 visible=800×600；1280×720 Wide visible=1066×600 window=(1280,720)（两窗各自 PASS real window）。profile：5-2 = Level42/Unlocks SeedIndex≤33+SHOVEL（池 34），5-1 = Level41/SeedIndex≤32+SHOVEL（池 33，无 FLOWER_POT）；`AdventureFinished=false, Language=en, Purchases=0, Coins=0`；seed `20261277u`；`--mute`。
- 探针 3 个场景：`Natural52(scale=1 "base")`、`Natural52(scale=20 "hitch")`、`Natural51()`；每次新场景 `Engine.TimeScale=0` 下 Instantiate 后把 `_levelId/_seed` 设好，**在 AddChild 前把 TimeScale 置为 1 或 20**，之后只 `await ProcessFrame`（不 Seek/Step/手动 helper；5-1 只调了 4 次玩家同款 `AdvanceDaveDialogue()`）。

### 3.2 5-2 自然 tick0 基线（daveShift=0）— R103 修复正确、旧 R13 语义保持

800×600（`runs\w5r14d_indep_800c\run.log:161-167`）与 1280-Wide（`...\w5r14d_indep_1280\run.log:161-167`）：

| 实测项 | 800×600 | 1280×720-Wide |
| --- | --- | --- |
| 首采样（AddChild 后首帧，TimeScale1） | `seq0 phase=Intro tl=0 clock=0 rtTick=0 age=0 elapsed=0 timer=182 alt=19` | 同值（ms 不同） |
| 首次可见 chooser UI | `seq239 phase=Intro ui=SlidingIn tl=4010 eff=4010 clock=401 age=1 uiClock=401 due=True` | `seq238 phase=Intro ui=SlidingIn tl=4000 clock=400 age=0 uiClock=400 due=True` |
| 交接前 | `seq250 Intro SlidingIn tl=4240 clock=424 age=24 uiClock=424` | `seq250 Intro SlidingIn tl=4240 clock=424 age=24` |
| 首帧 Phase=Chooser | `seq251 Chooser ui=Interactive tl=4250 clock=425 rtTick=425 battle=0 age=25 uiClock=425 elapsed=425 timer=157 alt=1` | `seq251 Chooser Interactive clock=426 rtTick=425 age=26 elapsed=426 timer=156 alt=1`（同帧先到425再预览+1） |
| 全部可见 UI 样本 age == clock−400 | 是（offsets=[0]） | 是（offsets=[0]） |
| 交接后继续 30 tick | `seq269 clock=455 age=55 elapsed=455 timer=127 alt=10` | `clock=456 age=56 elapsed=456 timer=126 alt=11` |
| 从 tick0 全样本 preview | **270 samples, badAbs=0 badDelta=0 timerBad=0 altBad=0, minAlt=0 maxAlt=80**；`elapsed==clock`、逐帧 Δ相等 | **270 samples, 0/0/0/0, minAlt=0 maxAlt=80** |
| 相邻可见 UI 帧 Δage==Δclock==Δelapsed | pairs=30, dBad=0 | pairs=31, dBad=0 |
| Chooser 内 runtime 冻结 | 19 个 Chooser 样本全部 `rt.Tick=425 tl=4250 battle=0 ui=Interactive` | 同（firstClock=426 lastClock=456 lastAge=56） |
| 真实指针选 6 卡（SUNFLOWER,FLOWER_POT,CABBAGE_PULT,PEASHOOTER,WALL_NUT,SNOW_PEA；逐张 `HandleChooserPointerDown` 经真实 handler；每张 16 帧落地） | bank=6/6，selected 恰这六张，warning key 空；clock=616 age=216 | bank=6/6，同六张，warning 空；clock=615 age=215 |
| 真实 Start（pointer down/up，经 `ChooserStartCenterForTest`） | `phase=LawnLay`，ChooserSelected=6，key 空；`close=242..267` | `phase=LawnLay`，ChooserSelected=6；`close=243..268` |
| confirm 后 UI 收尾 | 实测 `SlidingOut`→`None`，无 stuck Interactive；最终 `phase=Battle battleTick=1 timeline=8380` | 同，`battleTick=1 timeline=8380` |
| 最终 Battle | waves=20 plan=20 pots=20 sun=50 cards=6（无 seek/无加速） | 同 |

→ 5-2 首通（无 Dave）在 R103 下：自然 tick0 的 UI age 精确等于 `SimClock.Tick − 400`，滑动 25 tick 正常、在 tick425/handoff 同 tick 变 Interactive、无提前/迟滞/误 SlidingOut；R102 的预览单钟（`elapsed==clock`，sine timer/alt 0 mismatch）与确认后的收尾、6 卡/Battle 全保持。**这也把“R103 只对 Dave-shift 关出错”的对照钉住。**

### 3.3 5-1 首通自然 tick0 — **FAIL：滑入被跳过、Intro 期已可交互（双窗）**

800×600 `runs\w5r14d_indep_800c\run.log`（5-1 段从 `:435` 起）与 1280-Wide `runs\w5r14d_indep_1280\run.log`（同号）：

- 场景确为 5-1 首通自然：`LEVEL dave variant=first-1201 startKey=1201 shift=2500 profileFirst=1 purchases=0 coins=0 declines=0`（两窗 `:435`）；探针记录 `daveShift=2500 clicks=4 dialogueFrames=1`（4 条 1201-1204 用 `rt.AdvanceDaveDialogue()` 逐条清掉，无 seek）。样本起点 `seq0 phase=Intro tl=250/300 eff=0 clock=25/30`（首帧已自然跑了若干 tick）。
- **首次可见 chooser UI（两窗相同）**：800 `seq372 ms=6893 phase=Intro ui=Interactive tl=6500 eff=4000 clock=650 rtTick=650 age=25 uiClock=650 due=True daveShift=2500`；1280 `seq373 ms=6902` 同值。**正确应为 `ui=SlidingIn age=0`**（R102 行为/原版滑入起点）。实际 `age=25` 正是 `SlideTicks` 的终值 → UI 第一帧就滑完并 Interactive，**滑入动画 0 帧**。
- **Intro 期间已 Interactive**：两窗均 `introInteractiveSnapshots=11`（800 seq372..382，clock650..673；1280 seq373..383，clock650..673）。最后一帧 Intro/Interactive：`phase=Intro ui=Interactive tl=6730 eff=4230 clock=673 age=48 due=True`。**全程无 `SlidingOut/None`（R103 的 safety 改为只认真正离场后，不再误关；但 UI 就是提前完全展开并可点了）**。
- **真交接**：800 `seq383 ms=7059 phase=Chooser ui=Interactive tl=6750 eff=4250 clock=675 rtTick=675 battle=0 age=50 uiClock=675`；1280 `seq384 ms=7068` 同值。应 age=25（并含可能的同帧 preview tick 则 26）；实际 **50（+25）**，`leadDistinct=[25]`、`uiAligned=False`。后续 Chooser 样本 age 恒 = 正确值 +25（`age = clock − 625` 而非 `clock − 650`）。
- **真实指针在 Phase.Intro 被接受**：在首次 Intro/Interactive 帧（tl=6500 eff=4000 clock=650 age=25），对 SUNFLOWER 槽中心调用真实 `HandleChooserPointerDown(center)` → **downAccepted=True、seedState=FlyingToBank、bank=1、selection=[SUNFLOWER]、phaseAtClick=Intro**。正确路径在 SlidingIn 时 `_chooserUiPhase != Interactive` 应直接 return false（seed 保持 InChooser、bank0）。即玩家在 runtime 还没进入 Chooser 的前 25 tick（约 250ms）里就可以真实选卡并被记入 bank。
- **日志顺序（明显提前）**：800 `:479 LEVEL chooser UI open pool=33 ... phase=Intro timeline=6500`；`:480 LEVEL chooser UI ready age=25 ...`；`:548 LEVEL phase=Chooser tick=675 timeline=6750 ...` → **“UI ready age=25” 打印在 runtime 进入 Chooser 的 68 行/25 个 logical tick 之前**；1280 同（`:479 :480 :548`）。
- 4 条新 FAIL 断言（两窗 `:551/:552/:553/:554`，值一致）：① 首可见非 SlidingIn age0；② Intro 内已 Interactive；③ 交接 age 50≠25；④ Intro 期指针被接受。`R14D SUMMARY ... pass=18 fail=4 completed=True`。**这是 R103 新引入（R102 的独立 UI 累加器从 BeginChooser 的 age0 开始按 100Hz 走 25 tick，5-1 是正常的；R13 报告自然 5-2 PASS）。**

| 断言（本席独立） | 800×600 实测 | 1280-Wide 实测 | 正确期望（R102/源） |
| --- | --- | --- | --- |
| first visible chooser UI | Intro/Interactive tl6500 eff4000 clock650 age25 | 同 | Intro/SlidingIn age0 |
| Intro Interactive 帧数 | 11（clock650..673） | 11 | 0 |
| first Phase=Chooser snapshot | clock675 age50 | clock675 age50 | age25（+同帧 preview tick 可稍大） |
| Intro 内 pointer down | accepted=True → FlyingToBank bank1 | 同 | rejected（SlidingIn） |
| UI age − (clock − 650) | 恒 +25 | 恒 +25 | 0 |

### 3.4 低危边界观察（W5M2-R14-DATA-OBS-01；非阻断）

- 5-2 自然 tick0 + `Engine.TimeScale=20`（`Natural52("hitch")`，800c `:385-392` / 1280 `:385-392`）：hitch 场景从 tick1 开始，seq11 为 `clock=392 tl=3920 Intro UI=None`，下一帧 seq12 已 `phase=Chooser ui=Interactive tl=4250 clock=430 age=25 uiClock=430`（`offsets=[-5]`、`R14D OBS-LOW ... UI age undercount vs clock-400 without any lead`）。这一帧从 <4000 直接跨到 430：tick400 开始滑入、tick425 Phase 变 Chooser、之后同帧 5 个 preview tick 继续走，`SimClock.Tick=430`；R103 seeding 在 Phase==Chooser 只取 `elapsed=25` → age25，而按其自身不变量应为 `430−400=30`。
- 另一次 800 实时运行曾自然出现一帧 34-tick 停顿（clock392→426 同帧跨 4000..4250；`runs\w5r14d_indep_800b\run.log:385-392` 可见，firstUi clock426 age25 应26），说明不是只有 TimeScale20 才可能：GC/调度停顿同样能触发；后续 age 与 clock 保持常数差（−1 或 −5）。
- 影响评估：单帧内跨完整滑窗时 UI 在首个可见帧就已 Interactive（age≥25），**没有提前交互/误 SlidingOut/重开**，该帧本来也只渲染一次；之后 age 比 `clock−slideOnClock` 少记 `同帧超过4250的preview tick 数`，相对计时（飞行 `TimeStartMotion/EndMotion = age+k`、reselect stagger、_chooserCloseStartTick=age+delay）都相对不变 → 未观察到用户可见/功能性问题。**但与 R103“UI age 消费同一 SimClock logical tick”的声明不一致，也与它自测 jitter 的 `age==clock−3` 断言不等价**；建议在修 DATA-01 时把 `Phase==Chooser` 首次进入的补种也考虑上述同帧剩余 tick（例如用 `TimelineTick` 只能表达到 4250，需用 SimClock 或记录 slideOnClock），并加一个“单帧跨 4000→≥4250”的确定性回归。

## 4. 根因 / 原版与项目锚点 / 修复方向（未改任何代码）

- **R103 新代码** `src\Level\LevelScene.SeedChooser.cs:203-212`：
  - `:203-205 naturalBegin = _runtime.SimulationClockTick > 0 && ((Phase==Intro && ChooserSlideOnDue) || Phase==Chooser)`；
  - **`:208-210 var elapsedTicksSinceSlideStart = Math.Clamp((_runtime!.TimelineTick - SeedChooserLayout.ChooserSlideOnCutsceneStartTick)/10, 0, SeedChooserLayout.SlideTicks);`**；
  - `:211 _chooserUiClockTick = _runtime.SimulationClockTick - elapsedTicksSinceSlideStart;` → `:447-454` `ticks = targetTick - _chooserUiClockTick` → 同帧 `AdvanceChooserTick` 25 次 → `:481-484 age>=25 → Interactive`。
- 5-1 首通 `_daveShiftTicks=2500`：`src\Core\Level\LevelMidlevelCodec.cs:20` `DaveTimeShiftTicks=2500`；`src\Level\LevelRuntime.Dave.cs:45,453-454` `_daveShiftTicks = DaveTimeShiftTicks`（`first-1201` 命中）；`:197 EffectiveCutsceneTick = Math.Max(0, TimelineTick − _daveShiftTicks)`；`src\Level\LevelRuntime.cs:825-834` `ChooserEntryTick = min(4250 + _daveShiftTicks, introEndTick)`、`ChooserSlideOnDue => EffectiveCutsceneTick >= 4000 && TimelineTick < ChooserEntryTick`；`SeedChooserLayout.ChooserSlideOnCutsceneStartTick=4000`（`src\Core\SeedChooserLayout.cs:68`）`SlideTicks=25`（:23）。→ 5-1 滑入从 `TimelineTick=6500` 开始，到 `6750` 交接，恰 25 tick；R103 式在 6500 算得 250→clamp25，直接把整段滑入当“已过 25 tick”。
- **原版锚**：`work\pvz_research\_src\PvZ-Portable\src\Lawn\CutScene.cpp:61-62` `TimeSeedChoserSlideOnStart=4000`, `TimeSeedChoserSlideOnEnd=4250`；`:1126-1133` `aTimeSeedChoserSlideOnStart = TimeSeedChoserSlideOnStart + mCrazyDaveTime; aTimeSeedChoserSlideOnEnd = TimeSeedChoserSlideOnEnd + mCrazyDaveTime; if (mCutsceneTime > aStart && <= aEnd) Move(0, CalcPosition(aStart,aEnd,...))`（即 **raw 时间 6500 对应有效 4000，是滑入起点而非终点**）；`:1344,1412` chooser 在 `TimeSeedChoserSlideOnEnd + mCrazyDaveTime` 冻结；`Widget\SeedChooserScreen.cpp:514-521` `Update(){ ... mSeedChooserAge++; ... }`（每 100Hz update age+1，滑窗内的位置由 CutScene 按有效 tick 算）。项目 5-1 的 `daveShift 2500` 正是这里的 `mCrazyDaveTime`（`R49` 日志、WORLD5_SCOPE L89：首通 5-1→1201）。
- **相关交互后果**：`LevelScene.SeedChooser.cs:811-830` `HandleChooserPointerDown` 只检查 `_chooserUiPhase==Interactive`（不检查 runtime.Phase），`:728-755 ChooserPickSeed` 也无 runtime phase 守卫 → 提前 Interactive 会真实修改 bank/selection；`:1179-1182 ConfirmChooser` 有 `_runtime.Phase != Chooser` 的 return（若玩家在这 250ms 内点 Start 会静默无效，或先在 `TryStartChooserCheckingWarnings` 过早弹警告——本席只验证了选卡被接受，未把 Start 行为当独立 FAIL）。R103 新 safety `runtimeConfirmedOrLeft`（`:432-440`）不再把 Intro 当离场，所以表现为“不关闭、不重开、但提前可交互”，而不是 R13 的 47-tick 关闭周期。
- **修复建议（仅供作者，本席未改）**：`elapsedTicksSinceSlideStart` 用 **`EffectiveCutsceneTick`**（`TimelineTick − DaveShiftTicks`）减 `ChooserSlideOnCutsceneStartTick`，即对 5-2 不变、对 5-1 6500 时得 0、6750 时得 25；并将 5-1 首次冒险真实 `_Process`（Dave 对话点掉→滑入→Chooser）纳入官方探针/回归。第二个 `Phase==Chooser` 分支还需处理同帧 >4250 的剩余 tick（见 OBS-01）。

## 5. 5-2 数据 / route / advisor / 5-1 边界 fresh 复核

本席本轮在 R103 HEAD 上重跑了上一轮的独立 scratch 探针（`W5Review13DataProbe`，源码未改）800×600，**24/0**（`runs\w5r14d_r13probe_800\run.log:454`）；其 `StaticAudit` 是独立于作者断言的程序化审计，本轮实测 0 mismatch（`:15-23`）：

- 5-2 v3：index42、roof5/playable0..4、startingSun50、coinDrop true、`capabilities.levelScene=true`；chooser `pool34 = SeedType 0..33`（首 PEASHOOTER 尾 FLOWER_POT，5-1 pool33 不含 FLOWER_POT；5-2 不含 KERNEL_PULT）；allowed5 顺序、firstCountdown1800、20 waves、flags[9,19]、mult1、无 introD、reward KERNEL_PULT、next 5-3、first-run opt-in false；20 条 budgets 独立算术（base=i/3+1、flag 9/19 plain=min(base,8)、`int(base*2.5)−plain−1`、forced 列表）`arithBad=0 forcedBad=0`。
- 5-2 intro/music/背景/lawn：8380、5 keyframes、末 tick6000、PLAYERS_ROOF、street types `[Z_01,Z_02,Z_05,Z_03,Z_21]` cap10、无 dave；intro music chooseyourseeds、roof music grazetheroof loopOffset 3.999637188208617、background5.jpg/−220/slots6、mowerEntry550、readySetPlant enabled/1830。
- route：Area5 implemented 恰 `[5-1,5-2]`；5-3 unsupported reason 含 `schemaVersion 2`；5-10 cap≠true；4-10 仍 implemented；P_34 Implemented / P_35 DataOnly；PreplacedRoofCells(42)=20。
- advisor：5-2 roof 下 FLOWER_POT=None、PUFF_SHROOM=Nocturnal、PLANTERN=NeedsFog、SPIKEWEED=OnRoof、LILY_PAD=NeedsPool、GRAVE_BUSTER=NeedsGraves；`CrazyDaveSeedWeights(5-2)` 权重1恰18项、TORCHWOOD=0、FLOWER_POT=1；含 SUNFLOWER+FLOWER_POT 的6张 Start 无警告，无日照无盆6张按序 `[SEED_CHOOSER_SUN_WARNING, SEED_CHOOSER_ROOF_WARNING]`；COFFEE_BEAN 只清 PUFF 的 Nocturnal 不清 PLANTERN 的 NeedsFog。
- 5-1 边界：官方 R49 双窗各 144/0、VALUES 91/0、potCount=25、bungeeWaves[5,9]、sky=2、releasedDrops=1、awardSeed FLOWER_POT、savedLevel=42、hasFlowerPot=True；本轮无回归（但这些用例走 SeekTo，不含本席 5-1 自然 FAIL）。

## 6. 诚实边界 / 未做（不写成 PASS）

- 未重扫 4-1 之前或第四大关旧全量；未验 W5 finished-adventure replay（按 W5_SCOPE/R96 deferred）；未自然打完 20 波、未新一轮重验 5-2 奖励 AwardScreen 全链（官方 131/0 内仍含 R99 检查，本席不单独背新 PASS）；未听感（runner --mute）；未 HD/1920/CN；未用真实 OS 鼠标事件，独立 probe 的指针是反射调用场景真实 `HandleChooserPointerDown/Up`（官方 probe 已用 engine pointer 覆盖同路径）。
- 未跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate；作者自报的其它门禁不是本席本轮测量。Core 1960/0 与官方 131/0×2、144/0×2 为本席 fresh 实跑；scratch 24/0 与 18/4 为本席独立实跑。
- 抓到的 stall 场景（800b 的 34-tick 单帧、以及 TimeScale=20）不是人为伪造：前者是真实帧停顿；两者都只是 OBS-01 的证据，不当作第二个阻断 FAIL。主仓 `bin/obj` 可能是构建产物（ignored），未改任何 tracked 文件。

## 7. 复现命令 / 证据索引

```powershell
# 官方 5-2 双窗（locale-neutral 副本 = 去掉 --locale/--lang，同 R13）
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r14data_m2_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r14data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r14data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r14data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
# 本席独立 scratch（D:\all\项目\DSH工作区\work\w5-m2-review14-data-r141\scratchproj 已 dotnet build）
pwsh -NoProfile -File work\w5-m2-review14-data-r141\run-scratch14.ps1 -Tag w5r14d_indep_800c -Res 800x600 -TimeoutSec 240
pwsh -NoProfile -File work\w5-m2-review14-data-r141\run-scratch14.ps1 -Tag w5r14d_indep_1280 -Res 1280x720 -Wide -TimeoutSec 240
pwsh -NoProfile -File work\w5-m2-review14-data-r141\run-scratch14.ps1 -Tag w5r14d_r13probe_800 -Res 800x600 -Scene res://src/Dev/W5Review13DataProbe.tscn -TimeoutSec 240
```

| 关键证据（相对 DSH 工作区） | 值 |
| --- | --- |
| 官方 5-2 800/1280 | 131/0×2；`runs\w5r14data_m2_800\run.log:2703` SHA `76FDBD35…C1BD`；`...1280\run.log:2711` SHA `BBABDA66…7B7A`；各 24 PNG |
| 官方 5-1 800/1280 | 144/0×2、VALUES91/0；`runs\w5r14data_m1_800\run.log:2425` SHA `39BB19D1…E534`；`...1280\run.log:2425` SHA `1A9AA204…E63F`；各 37 PNG |
| **独立 R14 800c / 1280** | 18 pass / **4 fail** ×2；`runs\w5r14d_indep_800c\run.log` 742 行 SHA `F00FD52B…8F55`；`runs\w5r14d_indep_1280\run.log` 742 行 SHA `42707A54…CDE`；FAIL 在 `:551-554`；OBS-LOW 在 `:387`；5-1 日志 UI ready 在 `:480`、phase=Chooser 在 `:548` |
| 独立 R14 probe / runner / build | `work\w5-m2-review14-data-r141\scratchproj\src\Dev\W5Review14DataProbe.cs` SHA `F258D793…A76A`；`run-scratch14.ps1` SHA `555A291A…7109`；`scratch-build.log` 0 error/163 warnings SHA `3CE05FEC…F4D6` |
| 上一轮 R13 独立探针在 HEAD 重跑 | `runs\w5r14d_r13probe_800\run.log:454` 24/0；SHA `5B776E76…3B96`；StaticAudit `:15-23` |
| 主仓锚 HEAD 65dfca7 | `src\Level\LevelScene.SeedChooser.cs:203-212`（R103 seeding；:209 raw TimelineTick−4000）、`:432-440`（safety）、`:447-454`（ticks）、`:481-484`（Interactive）、`:811-830`/`:728-755`（pointer/pick 无 phase 守卫）、`:1179-1182`（ConfirmChooser guard）；`src\Level\LevelRuntime.cs:825-834`；`src\Level\LevelRuntime.Dave.cs:45,197,453-454`；`src\Core\Level\LevelMidlevelCodec.cs:20`；`src\Core\SeedChooserLayout.cs:23,68` |
| 原版锚 | `CutScene.cpp:61-62,1126-1133,1344,1412`；`Widget\SeedChooserScreen.cpp:514-554` |

**最终判定：W5-M2 第十四轮数据 / 交互 / 预览席，审定 HEAD `65dfca7`，首通范围：FAIL — 阻断新 FAIL=1（W5M2-R14-DATA-01，5-1 首通自然时钟 chooser 滑入被跳过且 Intro 期可交互，双窗复现）+ 1 低危边界观察（W5M2-R14-DATA-OBS-01，5-2 高倍速整窗单帧 age 少记）。** 未改 production/test、未 commit，仓内仅新增本文件。
