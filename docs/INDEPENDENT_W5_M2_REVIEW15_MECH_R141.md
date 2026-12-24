# W5-M2 第十五轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review15-mech`（只读机制/音频席；未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review15`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD `157ca67`（`157ca6768d2a4b26f4474187de9dedf1b59706aa`，R104 BeginChooser DaveShift 播种/overshoot/点击门）。开工 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。仓外产物在 `D:\all\项目\DSH工作区\work\w5-m2-review15-mech-r141`、`runs\w5r15*`、`work\w5r15mech_core.out`（下文未注明均相对 `D:\all\项目\DSH工作区`）。
> 范围：只验 **5-2 / 5-1 边界 / R104 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` / R96 明确 **deferred**，不据此 PASS/FAIL；不重扫 4-1 之前或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（本席机制 / 音频范围，W5-M2 首通范围）— 未发现新 FAIL；新 FAIL = 0。**

- R104 三条主修在本席 fresh 构建与独立双窗真窗探针中成立：① 5-1 首通 `DaveShift=2500` 的 chooser 不再跳过滑入，`EffectiveCutsceneTick 4000..4240` 时 UI 为 `SlidingIn` 且 `age == (Effective-4000)/10`，到 `Timeline6750/Effective4250` 才 `Interactive`；② 单帧跨越整段滑入/入场时，`ChooserEntrySimClockTick` 保留 entry tick，且同帧 entry 后余 tick 计入 age（5-1 驱动 `+15` 实测 `age40 ==25+(clock50-entryClock35)`）；③ 早期点击门在运行期 `Phase=Intro` 时拒绝真实 pointer-down 处理，不产生 bank/selection 或音效；进入 Chooser 后同一 handler 正常接受点击并恰播一条 `tap.ogg`。
- fresh 官方 `R93W5M2Probe` 800×600 与 1280×720-Wide **各 136 pass / 0 fail**；`R49W5M1Probe` 5-1 边界双窗 **各 144 pass / 0 fail**、`VALUES` 各 **91/0**；Core **1960 passed / 0 failed / 0 skipped**。
- 新独立 scratch 真窗 `W5Review15MechProbe` 两窗 **各 34 pass / 0 fail**：包含 5-1 自然滑入/点击拒绝/到 Chooser 后接受点击、5-1 DaveShift 单帧 boundary/entry/overshoot 三档、5-1 确认→LawnLay→ReadySetPlant→Battle 全链，以及 5-2 的自然、零起点、jitter、确定性 hitch、pause 冻结/恢复、手动入口、换 seed 回归。音频面没有新增错误：所有新增/既有静默 chooser 段 `CueLog` 不增，真实选卡每次恰一条 `sfx:tap.ogg`；无新音频 FAIL（见 §4 边界）。

| 本轮 fresh 实跑（HEAD `157ca67`） | 结果 | 证据 |
| --- | --- | --- |
| 主仓 `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly`（由 fresh 官方 runner 执行） | exit0；**0 errors / 242 warnings** | `runs\w5r15mech_official_800\build.log`（SHA256 `7FABF67537A7C2FF74CF265D2EBA918A6864B2B7001586479A3BAB843F176943`） |
| 官方 `R93W5M2Probe` 800×600（locale-neutral runner 副本，`--mute`） | exit0；**136 pass / 0 fail** | `runs\w5r15mech_official_800\run.log:3159`；3944 行；SHA256 `5C783C64B642FB28B9E05201F559D8910AF888539DBB17C64C8B5F66E6DD1564` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5r15mech_official_1280\run.log:3167`；3950 行；SHA256 `156A846B795C325702E6D5C962FC6B53B3E03F75E1878BDE8092E2283B7AC246` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；`VALUES 91/0`；`potCount=25`, `awardSeed=FLOWER_POT`, `savedLevel=42`, `hasFlowerPot=True`；digest `9C054AD5209480E2` len1068 | `runs\w5r15mech_m1_800\run.log:536-537,2425`；3094 行；SHA256 `5509FE605AE97B80EFF5C6531CE6668DDA89A3CF741E7F6657F3906109DFEC57` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 pass / 0 fail**；`VALUES 91/0`；同 digest `9C054AD5209480E2` len1068 | `runs\w5r15mech_m1_1280\run.log:536-537,2425`；3091 行；SHA256 `B9397581958F5071005756F2C02BF63D2051457FC49DA52BF1BEAE38939EF18E` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1960 passed / 0 failed / 0 skipped**；16 s | `work\w5r15mech_core.out:4`；SHA256 `E4D386AB68CBE9C4378E9FBD08F1B0072336D9EB4428A2E86C26BE7679B6ACED` |
| 本席独立 scratch 构建（仓外；仅在上一轮 scratch 的仓外副本同步 HEAD `src` 后加自写探针） | exit0；**0 errors / 157 warnings** | `work\w5-m2-review15-mech-r141\scratchproj\scratch-build.log`；SHA256 `6F1C9537D90940EABFCC4820C8D6F968B4F3A87009DC686F20BDD5CBA80435DD` |
| 独立 `W5Review15MechProbe` 800×600 | exit0；**34 pass / 0 fail** | `runs\w5r15m_indep_800b\run.log:2012`；2610 行；SHA256 `DC5B7D195AE53EBC12DD1BCFB77CFD343E9386F7F66673487B56FC6B6D2680F1` |
| 独立 `W5Review15MechProbe` 1280×720-Wide | exit0；**34 pass / 0 fail** | `runs\w5r15m_indep_1280\run.log:2012`；2612 行；SHA256 `66EE67C51556788206ACB75424B719334CBE4E90DBB22B9EB4B38E5CFE18EC13` |

官方 runner 为 `work\r142-chooser-rerun.ps1` 的历史 locale-neutral 副本 `work\r142-chooser-rerun-r8mech.ps1`（R2–R14 同一口径：只删 `--locale/--lang` 两条 CLI 覆盖，避免 R93 内 profile=CN 段被 en 覆盖的已知 OBS；不对产品加减断言）。独立 runner 为 `work\w5-m2-review15-mech-r141\run-scratch15.ps1`（SHA256 `809BF3656F8B0B7EE5CD9090E4417A99C512D3D7BC571AB8D4909C72DD432DD7`；继承旧脚本输出前缀 `R14SCRATCH RUN` 仅文案，实际项目路径/场景均为 15 轮 scratch `W5Review15MechProbe.tscn`）。所有 Godot runner 均 `--mute`。

## 1. R104 代码与源规则核对（静态）

- `git diff 65dfca7..157ca67 -- src/Level` 只改三处 production：`LevelRuntime.Advance.cs` 在 Intro→Chooser 三个入口写 `ChooserEntrySimClockTick = _clock.Tick`（Step 检查点 `:131-136`、`EnterAfterIntro` `:275-281`、`SkipIntro` `:537-548`）；`LevelRuntime.cs:366-369` 加只读属性；`LevelScene.SeedChooser.cs:203-227` 把自然播种改为 Intro 用 `EffectiveCutsceneTick-4000` / Chooser 用 `25 + max(0,SimulationClockTick-ChooserEntrySimClockTick)`，`:828-834` 在 pointer-down 最前同时要求 UI `Interactive` 与 `_runtime.Phase==Chooser`。未改公式、波表或任何音频调用。
- 原版规则沿用并对照前轮直读锚点：`CutScene.cpp:1126-1133` 滑入窗口以 `4000+mCrazyDaveTime .. 4250+mCrazyDaveTime` 为有效时间；`SeedChooserScreen.cpp` 的 MouseDown/OnStartButton 只在可见 chooser 屏幕生效。R104 的 `EffectiveCutsceneTick` 数学正好对应 5-1 `DaveShift=2500`：Timeline `6500..6750`，25 个 100Hz tick。
- `Phase==Chooser` 分支按 entry 后剩余 tick 补 age 而非硬编码25；该分支的 Read 路径与新属性写入均已覆盖到自然入口三处。`LevelRuntime.Advance` 每 logical tick 的 Step 中，跨入 Chooser 后余 tick 仅走 `StepChooserPreviewActors`，不会增 `Tick/Timeline/BattleTick`，与实测一致。

## 2. 独立实窗：5-1 DaveShift2500 自然播种 / overshoot / 点击门

### 2.1 自然 `_Process`（SeekTo6400；真实帧；无手动 Step/helper）

- **800×600**：fresh 5-1 `DaveShift=2500`、`ChooserEntryTick=6750`、`SimClock0`、UI None、preview elapsed641。第一可见 UI 实读 `tl6510/eff4010/clockTick11/age1/SlidingIn/offY515.97`；13 个滑入采样全部 `Intro/SlidingIn`，`interactiveInIntroSamples=0`、`interactiveBeforePhase=0`；`introAgeBad=0`。首 PhaseChooser `tick676/tl6750/eff4250/clockTick36/entryClock35/age26/Interactive`，`chooserAgeBad=0/skippedNone=0/ageMonoBad=0`；全程 `preview elapsed==641+clock`（`elapsedBad=0`）。见 `runs\w5r15m_indep_800b\run.log:180-186`。
- **1280-Wide**：首可见 `tl6500/eff4000/clock10/age0/SlidingIn/offY516`；首 PhaseChooser `tick676/tl6750/eff4250/clock35/entryClock35/age25/Interactive`，其余自然不变量同过。见 `runs\w5r15m_indep_1280\run.log:181-186`。
- **点击门（同轮真 window；直接调用场景真实 handler）**：5-1 滑入期间对 chooser slot0 做 down+up：`clickAccepted=false`, `bank 0→0`, `selAfterClick=0`, `cuesDelta=0`（800 `:180-183`，1280 `:183`）。到达 `PhaseChooser/Interactive` 后同一 `HandleChooserPointerDown(slot0)`：`accepted=True`, `bank 0→1`, selection1, `cueDelta=1`, `lastCue=sfx:tap.ogg`（800 `:186`，1280 `:186`）。这证明 R104 phase gate 拦住早期 seed 输入，同时不误伤 Chooser 正常输入；未把纯静态 guard 当动态证据。

### 2.2 单帧 boundary / entry / overshoot（5-1 DaveShift2500，长帧驱动 R104 PhaseChooser 分支）

| 起始 `SeekTo6400`（Intro/clock0/elapsed641/Tick641）及单帧 | 两窗实测（同值） | 判定 |
| --- | --- | --- |
| `_Process(0.34)` =34 ticks，止于 entry 前一帧 | `tl6740/eff4240/clock34/age24/SlidingIn/offY>0/Intro/entryClock0/elapsed675`，无 cue | R15M-02 PASS |
| 紧接 `_Process(0.01)` | `tl6750/eff4250/clock35/entryClock35/age25/Interactive/PhaseChooser/elapsed676/Tick676/Battle0` | R15M-02 PASS |
| fresh 单帧 `_Process(0.35)` =35 ticks（正好 entry） | `tl6750/eff4250/clock35/entryClock35/age25/Interactive/elapsed676/Tick676/Battle0`；再 `+0.01`→clock36/age26/elapsed677，无 SlidingOut/None、cues不增 | R15M-02 PASS |
| fresh 单帧 `_Process(0.50)` =50 ticks（入场后同帧余15） | `tl6750/eff4250/clock50/entryClock35/age40/Interactive/elapsed691/Tick676/Battle0`；**age40 ==25+(50−35)**（旧 `25` 会少15）；再 `+0.01`→clock51/age41/elapsed692，runtime Tick/TL/Battle不动、cues不增 | R15M-02 PASS |

证据：`runs\w5r15m_indep_800b\run.log:267-276,423-432,579-588`；`runs\w5r15m_indep_1280\run.log` 同段同号。5-1 的 runtime `Tick` 在 `SeekTo6400` 后为641（非5-2的397）；R104 的 age 与 preview elapsed 直接按 logical clock 对账，不依赖5-2固定常量。

### 2.3 5-1 从 Chooser 确认到 Battle 全链（独立新覆盖）

- 两窗均：fresh 5-1 自然帧到 `tick676/tl6750/eff4250/entryClock35` 首 PhaseChooser 且 `Interactive`（800 采样 clock35/age25，1280同），`earlyInteractive=0/badIntroAge=0/preElapsedBad=0`。随后用真实 `HandleChooserPointerDown` 依次点 slot0..5：`accepted=6, bank=6, sel=6, picks=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA], cueDelta=6` 且每项 `tap.ogg`。
- `ConfirmChooser` 后：`phase=LawnLay, ui=SlidingOut, ageAtConfirm=27, closeStart=52`（=27+25 tick DaveShift后的有效4500 ms延迟；无提前滑出）；真实帧继续：`uiNone` 在 `tick726/tl7250/eff4750/clock87/age77/PhaseLawnLay`，恰为 `closeStart+25=77`；`phases=[LawnLay>ReadySetPlant>Battle]`，`firstBattle=248`（post采样索引）；`atBattle tick1089/tl10880/clock450/BattleTick1/previewActive=False`，最终 `tick1120/clock481/BattleTick32/PhaseBattle`。
- 全链不变量：`postInvariantBad=0`（战前 `preview elapsed==641+clock` 且 preview 存活）、`postTickBad=0`（确认后 Tick 与 SimClock 1:1）、`timelineBad=0`（战前 Timeline 与 Tick 1:1，+10/次）、`previewGoneBad=0`（进入 Battle preview 移除后不再计）、`battleTickBad=0`（BattleTick 与 Tick 1:1）、`slideOutBad=0/noneAgeBad=0/noneAfterBad=0`（25 tick延时→25 tick滑出→None后不重开）。证据两窗 `runs\w5r15m_indep_{800b,1280}\run.log:808-890`（800 尾部 `:889`，1280 `:890`；800 的 `51confirm` 在 `:821`，1280对应行同段）。
- 这说明 R104 的 DaveShift 播种修复并未把 5-1 的确认后时序带歪：确认从 `Timeline6750` 起、滑出门有效从7000到7250，与 R14 修正后的有效时间线一致；未发现新 FAIL。

## 3. 5-2 回归与本轮新角度

- 官方双窗 `R93W5M2Probe` 各 **136/0**：R104 新增的5-1自然播种两条、单帧+30 tick overshoot两条、TimeScale20自然5-2三条及原126项全部 PASS；800 的 R104 段见 `runs\w5r15mech_official_800\run.log:2860-2861,2940-2941,3156`；1280 的 R104 段见 `runs\w5r15mech_official_1280\run.log:2868-2869,2948-2949,3164`；两窗 summary `:3159/:3167`。
- 独立 scratch 在 R104 HEAD 重验 5-2：`NaturalChain`（`SeekTo3970` → 自然 `_Process` 交接→chooser+30→`ConfirmChooser`→LawnLay→ReadySetPlant→Battle）两窗 PASS：例如800 `pre clock28/elapsed425/age25`，`chooser+30 dAge31==dClock31`，`invariantBad0/chooserStateBad0/cueBad0/modelOkTrue`；`postInvariantBad0/postTickBad0/timelineBad0/previewGoneBad0/battleTickBad0`，最终 BattleTick32。
- 独立 5-2 `VariableTimeScale` jitter、`DeterministicHitch`（0.05+17×0.01+0.04+0.01→4240 SlidingIn age24→+0.01 到4250 Interactive age25）、`NaturalFromZero`（TimeScale4，从 AddChild 后 tick0 不 SeekTo，单钟守恒，chooser+30 `dAgeBad0`）、`PauseGate`（真 Menu pause 21帧冻结，resume 后 ageΔ==clockΔ，模型 bit-exact）、`ManualPath`（SeekTo4250+EnsureChooserState+SettleChooserForTest，static preview manual x30）均在两窗 PASS（见两独立 log 对应 `R15M-04A/04B,05A/05B,06,07/07B`）。
- 换首通 seed `20261310` 的 5-2 自然 `_Process` 同样两窗 PASS：`entryClock28/trans clock28 age25→final clock60 age57`，`dAge32==dClock32`，`invariantBad0/badUi0/entries1/modelOkTrue`；说明 R104 的 entry-clock 写入未破坏别的 seed/相位。

## 4. 音频与边界

- R104 diff 没有新增/修改 `PlayFoley/PlaySample/PlayMusic/PlaySfx` 或 RNG 调用；只写新只读 entry tick 与前置 Phase gate。静态上 R104 不引入 chooser 新 cue。
- 独立真窗 CueLog 实测：5-1 滑入早期被拒绝的点击 `cuesDelta=0`；到 chooser 后 pointer-down 接受 seed slot0 恰 `cuesDelta=1,lastCue=sfx:tap.ogg`；六次 accepted picks `cueDelta=6` 全 `tap.ogg`；overshoot 单帧和紧接tick `cues=0` 不增；5-2 交接/滑入/chooser+30 `cueBad=0`，确定性 hitch `cueBad=0`；pause test 后 cue 变化仅在真打开菜单 / 恢复路径，不是 R104 引入。官方 136项内既有 R96–R98 音频断言双窗 PASS。**无新音频 FAIL**。
- 本席全部 runner `--mute`，**未做听感/录波**，不宣称全音频矩阵；未重跑全波次到通关奖励/听感/HD/CN；未验 finished replay（按 scope deferred）；未重扫 pre-4-1 或第四大关旧全量。

## 5. 探针自校 / 诚实记录（非产品 FAIL，未隐藏）

- 首版独立 scratch `w5r15m_indep_800`（保留在 `runs\w5r15m_indep_800\run.log`）为 **23 pass /11 fail**，失败全部是本席照搬 R14 5-2 常量而非产品失败：① 5-1 `SeekTo6400` 后 runtime `Tick=641/elapsed=641`，本席断言写成640并硬编码 Tick424/425；② 首版在早期拒绝点击的检查中读的是后续 accepted-click 后的实时 CueLog 总数，把后者那一条 tap 算进了前者（实际拒绝时采样 cuesDelta=0）。把 oracle 改为 `startTick+34/+35`、`startElapsed+clock`、并即时快照早期 `cuesAfterEarlyClick` 后，最终 `w5r15m_indep_800b` 与 `w5r15m_indep_1280` 各 **34/0**；首版只保留为自校记录，**不作产品 FAIL 证据**。
- 本席 scratch 是上一轮 scratch 的仓外副本同步当前 HEAD `src` 后新增自写 `W5Review15MechProbe.cs/.tscn`，不修改主仓 production/test；主仓只有本报告新增。未靠作者自报数字，官方/独立/Core 数字均为本席本轮 fresh 运行。

## 6. 复现 / 证据索引（相对 `D:\all\项目\DSH工作区`）

```powershell
# fresh 官方 5-2 + 5-1 边界（locale-neutral runner；800先构建，1280 -NoBuild）
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r15mech_official_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r15mech_official_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r15mech_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn
pwsh -NoProfile -File work\r142-chooser-rerun-r8mech.ps1 -Tag w5r15mech_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn
# Core full（主仓）
dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo
# 本席独立 scratch（仓外；已构建）
pwsh -NoProfile -File work\w5-m2-review15-mech-r141\run-scratch15.ps1 -Tag w5r15m_indep_800b -Res 800x600 -TimeoutSec 300
pwsh -NoProfile -File work\w5-m2-review15-mech-r141\run-scratch15.ps1 -Tag w5r15m_indep_1280 -Res 1280x720 -Wide -TimeoutSec 300
```

**最终判定：W5-M2 第十五轮机制 / 音频席，审定 HEAD `157ca67`，首通范围：PASS — 新 FAIL = 0。** R104 的 DaveShift 播种、跨整窗 overshoot 计入 entry 后余 tick、pointer-down Phase gate 均有两窗独立真窗证据；5-2 回归、5-1 边界、Core 与全链均绿；无新音频 FAIL。未改 production/test、未 commit，仓内只新增本文件。
