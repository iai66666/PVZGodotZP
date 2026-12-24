# W5-M2 第十三轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-m2-review13-data`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review13`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD=`86b75bf22076f6959ac46ecc28dbbd629300216b`（`86b75bf`，R102 单一 SimClock 交接修复）。开工 `git status --short` 为空；本席只读 production/test、未 commit，仓内仅新增本文件。
> 仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径者均相对此根）；原版对照=`work\pvz_research\_src\PvZ-Portable\src`。

## 0. 结论（先给 lead）

**PASS（本席数据 / 交互 / 预览范围，首通范围）— 未发现新 FAIL（新 FAIL=0）。**

- 本轮 **fresh 官方** `R93W5M2Probe`：800×600 与 1280×720-Wide 各 **126 pass / 0 fail**（各 24 PNG）；R102 新增的自然 `_Process` 交接四段全 PASS，且此前 R96–R101 各项仍在 126 项内。
- 本轮 **fresh 官方** `R49W5M1Probe` 5-1 边界：800×600 与 1280×720-Wide 各 **144 pass / 0 fail**、`R49 VALUES` 91/0；两窗 `battleHash=9C054AD5209480E2`、len=1068 相同。
- 本轮 **fresh Core**：`1960 passed / 0 failed / 0 skipped`（exit0，16 s）。
- **本席新角度独立实窗（仓外 scratch，非官方探针复述）**：从 **AddChild 之前就 `Engine.TimeScale=1`**，全程只 `ProcessFrame`，不调用 `SeekTo/Step/SettleChooserForTest/AdvanceChooserForTest`；完整跑过 Intro→滑入→Chooser→真实指针选 6 卡→真实 Start→LawnLay→ReadySetPlant→Battle。800/1280-Wide 各 **24 pass / 0 fail**。R102 修复后，**从 tick0 起每一帧** 均有 `BungeeAnimElapsed == SimClock.Tick`（两窗 299/300 个采样、`badAbs=0 badDelta=0`）；交接帧 `dElapsed==dClock`（不是 `dAge`）；Chooser 内 `rt.Tick=425/Timeline=4250/Battle=0` 始终冻结；确认进入 LawnLay/Ready 后预览仍只跟同一时钟，直到 Battle 移除预览。独立计算的源正弦 timer/altitude 模型 0 mismatch。
- **新方法还覆盖了 R102 新加的商店冻结门**：自然 Chooser 内真 SHOP 打开后，实际跑 35 帧（另加进入 interactive 后 20 帧）`SimClock.Tick`、`BungeeAnimElapsed`、Chooser age 三者全部不动；真 Back 关闭后与打开前连续相符（`elapsed-openElapsed == clock-openClock`，无跳变），两窗均 PASS。

| 本轮 fresh 检查 | 结果 | 证据（相对 `D:\all\项目\DSH工作区`） |
| --- | --- | --- |
| 官方 R93W5M2Probe 800×600（fresh Debug solution build） | exit0；**126 / 0**；24 PNG；build 0 error | `runs\w5r13data_m2_800\run.log:2401-2406`（R102 段 `2401-2403`，SUMMARY `2406`）；SHA256 `2916A142C9E5A65A0EFBEBFA18197F7EB9E377EC7C815F88DB71CC77A01C51E4`；build `runs\w5r13data_m2_800\build.log` SHA256 `DF88EFF8658D850797B70464E48C1EDD784DA3449DFA624FDBF7F714F5BC1530`（241 warnings, 0 errors） |
| 官方 R93W5M2Probe 1280×720-Wide（同 DLL，`-NoBuild`） | exit0；**126 / 0**；24 PNG | `runs\w5r13data_m2_1280\run.log:2409-2414`（R102 `2409-2411`）；SHA256 `7AA4FA2941D104A77C5BA16329C3572DBBB89668F6C9604226EE3AD618E41A68` |
| 官方 R49W5M1Probe 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r13data_m1_800\run.log:536-537,2425`；SHA256 `5E5B9EA9E584A7A22B88CE3361A8F36126635EE55C44EA42932E68A2606ED856` |
| 官方 R49W5M1Probe 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `runs\w5r13data_m1_1280\run.log:536-537,2425`；SHA256 `6629A0CFA5C8F06E4597B8173BF3272B8C310605169C56562E79DC08923EE232` |
| Core 全量 `dotnet test ... --no-build --nologo` | exit0；**1960 / 0 / 0**；16 s | `work\w5r13data_core.out`（334 B）；SHA256 `E4D386AB68CBE9C4378E9FBD08F1B0072336D9EB4428A2E86C26BE7679B6ACED` |
| **本席独立 scratch 实窗 800×600** | exit0；**24 / 0**；571 行 | `runs\w5r13d_indep_800\run.log`；SHA256 `087E82433AFFA17822C3E2F3D6BD4DF360A3BD11B80C13A8B8BB1371BE647631` |
| **本席独立 scratch 实窗 1280×720-Wide** | exit0；**24 / 0**；580 行 | `runs\w5r13d_indep_1280\run.log`；SHA256 `15A0F0D75AC5486184848BC5ED09F05DB1968D551417EDDD0228B4A09422725F` |
| **新 FAIL** | **0** | — |

## 1. 只读边界 / 已读 / 方法

- 已读：`docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 全文（首通/replay deferral、5-1/5-2 行、屋顶几何/预览）；`docs\W5_M2_R93.md`..`W5_M2_R102.md` 全文（含 R101/R100 的更正指针）；`INDEPENDENT_W5_M2_REVIEW1..12_*` 的标题/结论/FAIL 摘要，REVIEW12 三席全文；`W5_M1_R49..R93` 各文档标题/结论速查。
- 只读：未改 production/test/data、未 commit。GIT 开工 clean；落盘本报告后 `git status --short` 仅本文件（未跟踪）。构建只在仓内生成了已忽略 bin/obj。
- 范围：只验 5-2 / 5-1 边界 / R99–R102 近期；**首通**；W5 finished-adventure replay 按 `WORLD5_SCOPE.md`/R96 明确 deferred，不据此 PASS/FAIL；不重扫 4-1 之前或第四大关旧全量。
- **为什么是新方法**：官方 R102 检查是 `SeekTo(3970)` 后开 `TimeScale=1`，只覆盖后半段；本席从 **AddChild 前** 就 `TimeScale=1`（首采样 `timeline=0 tick=0 clockTick=0 age=0 elapsed=0`），全程真实 `ProcessFrame`，覆盖 Intro tick0→滑入→交接→Chooser 停留 80 tick→真实指针选 6 卡→真实 Start→LawnLay→ReadySetPlant→Battle；并新测 Chooser SHOP 冻结/恢复这条 R102 新 gate。不是调用作者 helper 的确定性路径。

## 2. fresh 官方双窗复验（R102 交接修复）

- 800×600 `run.log:2401`：`pre(phase=Intro tick=423 tl=4230 clock=26 age=24 elapsed=423)` → `post(phase=Chooser tick=425 tl=4250 clock=28 age=26 elapsed=425)`，`dClock=2 dElapsed=2`；`:2402` `trans(clock=28 age=26 elapsed=425) final(clock=59 age=58 elapsed=456 timer=126 alt=11)`，`elapsed==397+SimClock.Tick`；`:2403` 手工 chooser30 后 `elapsed456→486`、`SimClock.Tick` 仍59、`rtTick=425 tl=4250 battle=0`。
- 1280×720-Wide `run.log:2409`：`pre(phase=Intro tick=424 tl=4240 clock=27 age=25 elapsed=424)` → `post(phase=Chooser tick=425 tl=4250 clock=28 age=27 elapsed=425)`，`dClock=1 dElapsed=1`（旧 R12 的 `dElapsed=3 vs dClock=1` 双计不再出现）；`:2410` `final(clock=60 age=58 elapsed=457 timer=125 alt=12)`；`:2411` 手工30 `elapsed457→487`、`SimClock.Tick` 仍60。
- 两窗 `R93M2 SUMMARY ... pass=126 fail=0`，R96–R101 原有断言均保留在同一探针内。本席新跑的是当前 HEAD fresh DLL，不引用作者自报数字。

## 3. 新独立实窗：从 tick0 起的自然单一 SimClock + 真实交互

### 3.1 取证配置（两窗相同，除窗口）

- scratch 工程：`work\w5-m2-review13-data-r141\scratchproj`；`src` 由主仓 HEAD 全量同步（主仓与 scratch `LevelRuntime.Advance.cs` SHA256 同为 `D7EEC8C207516927DA9C6056185180182FDA98303082716DA6F48D2018C0BBF7`；`LevelScene.cs` 同 `F0DFE22F...`；`LevelScene.SeedChooser.cs` 同 `A4DBF984...`；`ActorSimulation.cs` 同 `7220C221...`；`BungeeComponent.cs` 同 `0B864534...`），只另加 `src\Dev\W5Review13DataProbe.cs/.tscn`。探针 SHA256 `D18A43BA4E863CCA543AD32BC509BFCD6662238682A1A888EC31DDE0BE015CC2`；runner `work\w5-m2-review13-data-r141\run-scratch13.ps1` SHA256 `C786DEC711D9EE55D3B719AC7AC7E2216DCD3A8548484A20BB3514CCFE558A8E`；build exit0（0 error，162 warnings），`work\w5-m2-review13-data-r141\scratch-build.log` SHA256 `21DAFA6043CE30E50D98AA882F95CD76E0C3A57351B8EEBEAF2671D7DC989560`。
- fresh 5-2 profile：`Level=42, AdventureFinished=false, Language=en, Coins=0, Purchases=0`, Unlocks=SeedIndex<=33 的植物 + SHOVEL（实测 Chooser pool34）。种子 `20261277u`。真实 Windows Godot 窗口：800×600 visible=800×600；1280×720 Wide visible=1066×600（window=(1280,720)）。
- 代码事实（原版对照）：`PvZ\Lawn\Board.cpp:5659-5681,5721-5729,4981-4995` 每 100Hz update 仍 `UpdateGameObjects→Zombie::Update`；`PvZ\Lawn\Zombie.cpp:4311-4375,1389-1396` 离场预览仍每 tick 一次 `mPhaseCounter--/UpdateZombieBungee/Animate`；交接只是同一时钟的下一 tick，不额外 tick。项目 R102 `src\Level\LevelRuntime.Advance.cs:15-57` 将 Chooser 走 `_clock.Advance→Step→StepChooserPreviewActors`，`src\Level\LevelScene.SeedChooser.cs:432-487` 的 chooser accumulator 不再 tick preview，`src\Level\LevelScene.cs:3043-3056` 为 store 加 gate。

### 3.2 自然交接 / 全流程结果（`runs\w5r13d_indep_800|1280\run.log`）

| 实测项 | 800×600（`run.log:171-175`） | 1280×720-Wide（同号） |
| --- | --- | --- |
| 首采样（AddChild 后第一帧，TimeScale1） | `phase=Intro timeline=0 tick=0 clockTick=0 age=0 elapsed=0` | 同值 |
| 交接前 | `seq249 phase=Intro ui=SlidingIn timeline=4230 tick=423 clockTick=423 clockAlpha=.448 age=24 elapsed=423 timer=159 alt=2` | `seq250 ... clockAlpha=.5618 age=24 elapsed=423 timer=159 alt=2` |
| 交接后（Phase=Chooser） | `seq250 timeline=4250 tick=425 clockTick=425 age=26 elapsed=425 timer=157 alt=1 prog=.333328813`；`dElapsed=2 dClock=2 dAge=2` | `seq251 timeline=4250 tick=425 clockTick=425 age=26 elapsed=425 timer=157 alt=1`；`dElapsed=2 dClock=2 dAge=2` |
| 停留 80 tick 后 | `seq298 clockTick=505 elapsed=505 timer=77 alt=66 age=106` | `seq299 clockTick=505 elapsed=505 timer=77 alt=66 age=106` |
| 从 tick0 全部采样不变量 | **299 samples, badAbs=0, badDelta=0**, firstElapsed=0 firstClock=0 lastElapsed=505 lastClock=505 | **300 samples, badAbs=0, badDelta=0**, 同值 |
| 独立源正弦 oracle（timer/alt 全部样本） | `timerBad=0 altBad=0 minAlt=0 maxAlt=80` | 同值 |
| 交接后 Chooser gameplay 冻结 | 49 个 Chooser 样本每个 `rt.Tick=425 timeline=4250 battle=0 phase=Chooser ui=Interactive` | 同值 |

→ `elapsed == SimClock.Tick` 从 0 到 505 每帧成立，包括 R12 发现异常的 Intro→Chooser 交接帧；不存在旧版“独立 chooser 累加器多 1–2 tick / 相位领先”。独立 sine 模型用 `PvzpAnimateCurve(200,0,counter,40,0,CURVE_SIN_WAVE)` + 正向四舍五入重算，0 mismatch；两窗全周期 `minAlt=0 maxAlt=80`，>40 高度真实出现。

### 3.3 自然时钟下真实选 6 卡 → Start → LawnLay/Ready → Battle（`run.log:182-249`）

- 在持续 real `_Process` 的 Chooser 中，通过真实 chooser pointer handler 点 6 张（`SUNFLOWER, FLOWER_POT, CABBAGE_PULT, PEASHOOTER, WALL_NUT, SNOW_PEA`）：每张约 16 帧 `InBank`；两窗 `bank=6/6`、`selected` 精确六张含 SUNFLOWER+FLOWER_POT、`_chooserWarningKey=''`、无 warning。选完 `clock=675 elapsed=675 age=276`、`samples=395/396 badAbs=0 badDelta=0`。
- 真实 Start（pointer down/up）确认后 `Phase=LawnLay`、`ChooserSelected=6`、无 warning。**继续真实帧，无 SeekTo/Step**，到达 `Phase=Battle`：800 `battleTick=1 timeline=8380`，1280 `battleTick=2 timeline=8380`；两窗 `waves=20 plan=20 pots=20 sun=50 cards=6`。
- 确认后的 LawnLay/ReadySetPlant 各帧仍 `badAbs=0 badDelta=0`（800 641 samples、1280 644 samples；最后采样 `LastSnapPhase=ReadySetPlant, elapsed=1087/1088`，`rt.Tick=838/839` 证明 gameplay 恢复后 Tick 才开始增长）；预览只在 Battle 开始时被移除，**确认边沿无 double/skip/reset**。

### 3.4 新 gate：Chooser SHOP 冻结 / Back 恢复（`run.log:439-458`）

- 两个窗口各自 fresh 场景，自然时钟到 Interactive Chooser（`age=36/35 clockTick=435 elapsed=435 timer=147 alt=0`）。真 SHOP down/up 后 `IsChooserStoreOpen=True`；真实 `_Process` 35 帧再 store interactive 后 20 帧：`SimClock.Tick=435`、`elapsed=435`、`timer=147 alt=0`、`age=36/35` 全部不动；不是 UI 假冻结，runtime clock 同样冻结。
- 真 Back 关闭后，800：`resumed clockTick=442 elapsed=442 timer=140 alt=2 age=43`；1280：同 `442/442 age=42`。`elapsed-open.Elapsed == clock-open.ClockTick`（7）且 `elapsed-still.Elapsed == clock-still.ClockTick` 两窗 PASS；无跳变、无丢 tick、恢复 real-time 后连续。

## 4. 5-2 数据 / route / advisor 本轮独立核对（scratch `StaticAudit`，两窗日志 `run.log:16-25` 等号行）

- **5-2 v3 数据**（`src\Data\Levels\5-2.json`，`data.GetLevel(42)`）：schema=3、`capabilities.levelScene=true`、index42、terrain roof rows5/playable0..4、startingSun50、coinDropEnabled=true。
- **chooser**：mode chooser、cap10、required6、pool34 精确等于 `SeedType 0..32 顺序 + FLOWER_POT`（首 PEASHOOTER 尾 FLOWER_POT），5-1 pool33 同前33且不含 FLOWER_POT/KERNEL_PULT；5-2 pool 不含 KERNEL_PULT。
- **波表**：allowed5 顺序 `ZOMBIE,CONEHEAD_ZOMBIE,POLE_VAULTING_ZOMBIE,BUCKETHEAD_ZOMBIE,BUNGEE_ZOMBIE`；firstCountdown1800、20 waves、flags[9,19]、mult1、无 introZombie；reward `KERNEL_PULT`、nextLevel `5-3`、`finishedAdventureReplaySchedule=false`。**独立算术**：全部20条 budget 的 `base=i/3+1`、flag9/19 `plain=min(base,8)`、`pointsAfterFlag=int(base*2.5f)-plain-1`（b9=5、b19=9）、flag forced=`plain×ZOMBIE+FLAG_ZOMBIE`（wave19 8项）、其余 forced 空；`arithBad=0 forcedBad=0`。
- **intro/music/背景/lawn**：intro duration8380、5 keyframes、末 tick6000、houseLabel `PLAYERS_ROOF`、street types `[Z_01,Z_02,Z_05,Z_03,Z_21]`、capacity10、无 Dave；intro music chooseyourseeds；roof music grazetheroof、loopOffset3.999637188208617；background5.jpg/-220/slots6；lawn.mowerEntryTicks550；readySetPlant enabled/duration1830；`FlowerPotRules.PreplacedRoofCells(42)=20`。
- **route/actor**：Area5 implemented 恰 `[5-1,5-2]`；5-3 未 implemented 且 unsupported reason 含 `schemaVersion 2...`；5-10 `Capabilities.LevelScene != true` 且未 implemented；4-10 仍 implemented；P_34=Implemented、P_35=DataOnly。
- **advisor 源规则**：5-2 roof 下 FLOWER_POT=None，PUFF_SHROOM=Nocturnal，PLANTERN=NeedsFog，SPIKEWEED=OnRoof，LILY_PAD=NeedsPool，GRAVE_BUSTER=NeedsGraves；`CrazyDaveSeedWeights(5-2)` 权重1恰18项、TORCHWOOD=0、FLOWER_POT=1。选含 SUNFLOWER+FLOWER_POT 的6张警告为空；无日照无盆的6张（PEASHOOTER,WALL_NUT,CABBAGE_PULT,SNOW_PEA,CHERRY_BOMB,SQUASH）按源序给 `[SEED_CHOOSER_SUN_WARNING, SEED_CHOOSER_ROOF_WARNING]`；COFFEE_BEAN 只清 PUFF 的 Nocturnal 不清 PLANTERN 的 NeedsFog。原版锚 `Board.cpp:9048-9080`、`SeedChooserScreen.cpp:610-696` 已再读。
- 5-1 边界：R49 双窗各144/0、VALUES91/0、digest同 `9C054AD5209480E2`、25盆/bungeeWaves[5,9]/sky2/releasedDrops1/awardSeed FLOWER_POT/savedLevel42/hasFlowerPot=True；无回归。

## 5. 诚实边界 / 未做（不写成 PASS）

- 本席未重跑 golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate；官方探针的 126/0 与 Core 1960/0 是本席 fresh 实跑；其它门禁不是本席本轮测量，不拿作者数字冒充。
- 未重扫 4-1 之前或第四大关旧全量；未验 W5 finished-adventure replay（首通外，deferred）；未自然打完 20 波/未重验 5-2 奖励 AwardScreen 全链（R99 已在官方探针中跑，本席只看到其仍在126项；不额外作新独立 PASS）。未听感（runner `--mute`）、未 HD/1920/CN 新跑；未 real OS 桌面点击，真实 pointer 是 `Viewport.PushInput`/场景真实 handler；独立探针的 pointer picks/Start 用 `HandleChooserPointerDown/Up`（真实 handler，直接调用而非 engine OS 事件）— 但此前官方 probe 已用真实 engine pointer 跑同一路径，本轮独立验证的是新时钟/流程不变量，不重复宣称指针管线覆盖。
- 官方 run stderr 有既有 Godot warning（如 `reanim 'FinalWave'` no animations）与 stack，不影响 exit0 和 126/0（旧轮已有）；不是新工单。
- 仓外 scratch 新增仅为本轮证据；未改主仓 production/test/data；未 commit。

## 6. 复现命令 / 证据索引

```powershell
# 官方双窗 5-2（runner 为 r142-chooser-rerun.ps1 的 locale-neutral 副本：仅去掉 --locale/--lang 覆盖，避免已知 OBS CN 假 FAIL）
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r13data_m2_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r13data_m2_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r13data_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\r142-chooser-rerun-r13data.ps1 -Tag w5r13data_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
cd D:\all\项目\PVZGodotZP; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --no-build --nologo
# 本席独立 scratch（D:\all\项目\DSH工作区\work\w5-m2-review13-data-r141\scratchproj 已 dotnet build 完成）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review13-data-r141\run-scratch13.ps1 -Tag w5r13d_indep_800 -Res 800x600 -TimeoutSec 240
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-m2-review13-data-r141\run-scratch13.ps1 -Tag w5r13d_indep_1280 -Res 1280x720 -Wide -TimeoutSec 240
```

| 关键证据（相对 `D:\all\项目\DSH工作区`） | 值 |
| --- | --- |
| 官方 M2 800/1280 日志 | 126/0 ×2；`runs\w5r13data_m2_800\run.log` 2972行 SHA `2916A142C9E5A65A0EFBEBFA18197F7EB9E377EC7C815F88DB71CC77A01C51E4`；`...1280\run.log` 2976行 SHA `7AA4FA2941D104A77C5BA16329C3572DBBB89668F6C9604226EE3AD618E41A68`；各24 PNG |
| 官方 M1 800/1280 日志 | 144/0 ×2；`runs\w5r13data_m1_800\run.log` SHA `5E5B9EA9E584A7A22B88CE3361A8F36126635EE55C44EA42932E68A2606ED856`；`...1280\run.log` SHA `6629A0CFA5C8F06E4597B8173BF3272B8C310605169C56562E79DC08923EE232`；各37 PNG |
| 本席独立双窗日志 | `runs\w5r13d_indep_800\run.log` 571行 SHA `087E82433AFFA17822C3E2F3D6BD4DF360A3BD11B80C13A8B8BB1371BE647631`；`...1280\run.log` 580行 SHA `15A0F0D75AC5486184848BC5ED09F05DB1968D551417EDDD0228B4A09422725F`；24/0 ×2 |
| 独立 probe / runner / build | `work\w5-m2-review13-data-r141\scratchproj\src\Dev\W5Review13DataProbe.cs` SHA `D18A43BA4E863CCA543AD32BC509BFCD6662238682A1A888EC31DDE0BE015CC2`；`run-scratch13.ps1` SHA `C786DEC711D9EE55D3B719AC7AC7E2216DCD3A8548484A20BB3514CCFE558A8E`；`scratch-build.log` SHA `21DAFA6043CE30E50D98AA882F95CD76E0C3A57351B8EEBEAF2671D7DC989560`（0 error / 162 warnings） |
| 主仓锚 HEAD 86b75bf | `src\Level\LevelRuntime.Advance.cs:15-57`（Chooser `Advance→Step→StepChooserPreviewActors`）；`src\Level\LevelScene.SeedChooser.cs:432-487`（UI accumulator 不再 tick preview；manual helper 仍显式）；`src\Level\LevelScene.cs:3043-3056`（store gate）；`src\Core\SimClock.cs:29-60`；`src\Actors\BungeeComponent.cs:213-233` |
| 原版锚 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Board.cpp:4981-4995,5659-5681,5721-5729,9048-9080`；`...\Zombie.cpp:1389-1396,4311-4375`；`...\CutScene.cpp:1333-1346,1353-1416`；`...\Widget\SeedChooserScreen.cpp:514-554,556-566,610-696` |

**最终判定：W5-M2 第十三轮数据 / 交互 / 预览席，审定 HEAD `86b75bf`，首通范围：PASS — 新 FAIL=0。** 官方 5-2 双窗 126/0、5-1 边界双窗144/0、Core1960/0 fresh 实跑；独立从 AddChild 前 TimeScale=1 的自然双窗全链 24/0，R102 单一 SimClock 交接、Chooser 冻结、真实选卡确认到 Battle 全程无多/漏 tick；R102 store gate 冻结/恢复无漂移；5-2 数据/route/advisor 独立审计 0 mismatch。未改 production/test、未 commit，仓内仅新增本文件。
