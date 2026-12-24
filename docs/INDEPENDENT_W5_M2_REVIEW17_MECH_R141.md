# W5-M2 第十七轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review17-mech`（只读机制/音频席；未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review17`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD `7c34b89a4878ec65883178dd7679ec642932113f`（`7c34b89`）。相对上一轮机制 PASS 的 `7f5a61a`，`git diff --stat 7f5a61a..HEAD` 仅 REVIEW16 三份 docs（3 files / 237 insertions），`-- src tests tools` 为空；故被审代码与第 15/16 轮审定的 R104 `157ca67` 相同。开工与落盘前 `git status --short` 均为空。
> 本席未改 production/test、未 commit；仓内只新增本文件。仓外产物在 `D:\all\项目\DSH工作区` 的 `work\w5-m2-review17-mech-r141`、`work\w5-m2-review15-mech-r141\scratchproj\src\Dev\W5Review17MechProbe.cs/.tscn`、`runs\w5r17mech_*`、`work\w5r17mech_core.out`；下文相对路径除注明外均相对 `D:\all\项目\DSH工作区`。
> 范围：只验 **5-2 / 5-1 边界 / R104 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` / R96 明确 **deferred**，不作 PASS/FAIL 依据；未重扫 pre-4-1 或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（本轮机制 / 音频席，W5-M2 首通范围）— 未发现新的产品级 FAIL；新产品 FAIL = 0。另登记 1 条非玩家路径的诊断 API 观察 OBS-17-M-01（不计产品 FAIL，见 §2.4）。**

- 本轮从 HEAD 重新构建并重新跑官方 `R93W5M2Probe` / `R49W5M1Probe` 双窗，不是引用作者或前轮数字。官方 5-2 双窗各 **136 pass / 0 fail**；5-1 边界双窗各 **144 pass / 0 fail**、`VALUES` 各 **91 / 0**（25 盆、`FLOWER_POT`、savedLevel 42、battleHash 同值）；Core **1960 / 0 / 0**。
- 按 FIDELITY_GATES §0.6，本轮换了两个未用过的角度：① **5-1 首通从 Tick0 起完整自然跑**，四个 Dave 消息 1201–1204 都在真实冻结帧等待后再清（R16 是 `SeekTo6400` 起跑）；② 首次动态验证 `ChooserEntrySimClockTick` 的第三写入点 **`SkipIntro()`**（clock0 与 clock 非 0 的 5-1 DaveShift2500 路径），并做 **6 个未用过 seed 的逐 tick 自然边界/Bungee 整周期扫描**。仓外独立探针 `W5Review17MechProbe` 双窗各 **20 pass / 0 fail**。
- R104 三条主线在新角度仍成立：5-1 的滑入 age 用 Effective（即使 Dave 冻结让 SimClock.Tick 比 TimelineTick/10 多 76 tick，也没有提前 Interactive）；单帧 entry 后余 tick 计入 age；滑入/Intro 期点击被 Phase gate 拒绝且 0 cue，进入后同一 pointer-down 接受并恰播一条 `tap.ogg`。
- 音频面：R104 production diff 无新增/修改 `PlaySfx/PlayMusic/PlayFoley/RNG`；所有官方断言及本轮新探针 cue 检查通过。所有 Godot runner 均 `--mute`，未做听感/录波；本轮无新音频 FAIL，仅有此边界。

| 本轮 fresh 实跑（HEAD 7c34b89） | 结果 | 证据（相对 D:\all\项目\DSH工作区） |
| --- | --- | --- |
| 主仓 Debug solution fresh build（官方 runner 内） | exit0；**0 errors / 0 warnings**（4.23 s） | `runs\w5r17mech_official_800\build.log`（84 B，SHA256 `6C58AA7F41B5AF7813D31B42D647129410A7EA728636412AB7CE6CDD7E0202F8`） |
| 官方 `R93W5M2Probe` 800×600（locale-neutral runner 副本，`--mute`） | exit0；**136 pass / 0 fail** | `runs\w5r17mech_official_800\run.log:3159`；3950 行；SHA256 `64A2CBD61DC5B27AA2805525A542276D2C4DA428D24A874F13E7F00B5E59818C` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5r17mech_official_1280\run.log:3167`；3952 行；SHA256 `6C056299AC14C8F73BC42ECBA5DE24003747FEB5C1FF7C4FDDA2EE31EAA92A47` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600（`-NoBuild`，同 fresh DLL） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；25 盆 / `FLOWER_POT` / savedLevel42 | `runs\w5r17mech_m1_800\run.log:536,2425`；3091 行；SHA256 `586C034C5ED4B8252D652C3ACD6352984B97C8FC87AF85DC735C10081E29E577` |
| 官方 `R49W5M1Probe` 1280×720-Wide（`-NoBuild`，同 fresh DLL） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**（与 800 同值） | `runs\w5r17mech_m1_1280\run.log:536,2425`；3091 行；SHA256 `DA328D8532FF6854A1AEC606DFCBD418C43A4F2DBB5F658608310461370551E9` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1960 passed / 0 failed / 0 skipped**（16 s） | `work\w5r17mech_core.out:4`（334 B）；SHA256 `E4D386AB68CBE9C4378E9FBD08F1B0072336D9EB4428A2E86C26BE7679B6ACED` |
| 仓外 scratch 构建（R17 新探针） | exit0；**0 errors / 157 warnings**（既有警告） | `work\w5r17mech_scratch_build.log`（82053 B）；SHA256 `1AB2D33388F583F17B4485238103AA783BBC54656500AF617D41DC8F3420074F` |
| 独立 `W5Review17MechProbe`，800×600（修正 harness 后） | exit0；**20 pass / 0 fail** | `runs\w5r17mech_probe_800b\run.log:1509`；2001 行；SHA256 `AA73237790FC7CBF0136D9D928E024A1A83361C3821AD8D26F6501360682A8A3` |
| 独立 `W5Review17MechProbe`，1280×720-Wide | exit0；**20 pass / 0 fail** | `runs\w5r17mech_probe_1280\run.log:1509`；2007 行；SHA256 `A7E23FF6CB9DD64975E0046B0DCD73F454A047365872E3AF4019AB5FCB22668D` |

官方 runner 为 `work\r142-chooser-rerun-r8mech.ps1`（R2–R16 同一 locale-neutral 副本：只去掉 `--locale/--lang` CLI 覆盖，不改产品断言）。独立 runner `work\w5-m2-review17-mech-r141\run-scratch17.ps1`（3203 B，SHA256 `58EA072BD1B901117D118BDCD5BF96EF2FA1F679F6E0497860A71A64DF2B64CC`）；探针 `W5Review17MechProbe.cs` 36911 B / SHA256 `67F8EB7C0AA6D61EBDE4449716E2E340604281B5E49EA135EDD6E9CF03BA4BB9`，`.tscn` SHA256 `62E851465A7B5BABD1F059F3A586C2261869EADFDEBFEF2C09FFBCA562D5E32D`。只新增这两个仓外 scratch 文件并构建 scratch；主仓 production/test 未改。

## 1. R104 近期改动 / 静态复核

- 逐项读 `git diff 65dfca7..157ca67`：production 仅 `LevelRuntime.Advance.cs`（三处写 `ChooserEntrySimClockTick = _clock.Tick`）、`LevelRuntime.cs`（只读属性）、`LevelScene.SeedChooser.cs`（BeginChooser 的 Intro 分支用 `EffectiveCutsceneTick`；Chooser 分支 `25 + max(0, SimulationClockTick - ChooserEntrySimClockTick)`；pointer-down 要求 UI Interactive 且 `_runtime.Phase==Chooser`）；`157ca67..HEAD` 无源码改动。
- 本轮新动态核了第三个写入点 `SkipIntro`（详见 §2.2）：它把 TimelineTick 置为 `ChooserEntryTick`（5-1 DaveShift2500 时 6750，Effective4250）并写 entryClock；随后的正 delta 帧按 PhaseChooser 分支播种，age 与公式一致。三个写入点（Intro 检查点、EnterAfterIntro、SkipIntro）与 `Phase=Chooser` 的全部 runtime 赋值一一对应，未新增旁路。
- R104 production diff 没有新增/修改 `PlaySfx/PlayFoley/PlaySample/PlayMusic/StopMusic/RNG`；新 pointer gate 位于 `_chooserPointer` 之后、任何选择/点击分支之前，提前拒绝不会设置按下态或播错音。
- 已读 `docs\FIDELITY_GATES.md` 全文；`docs\WORLD5_SCOPE.md` 的首通/replay deferral、5-1/5-2、预置花盆/奖励/屋顶音频边界；`W5_M2_R93..R104` 标题/结论并读 R101–R104 关键内容；`INDEPENDENT_W5_M2_REVIEW1..16_*` 逐轮结论/FAIL 摘要与 R16 MECH 全文；`W5_M1_R49..R93.md` 各轮标题/结论/修复摘要。未重扫旧全量。

## 2. 本轮新角度（仓外独立双窗探针，seed 20261317）

### 2.1 5-1 首通从 Tick0 起的完整自然路径（新：真实等待 Dave 冻结的对话）

- 从 Fresh 5-1 首通的 Tick0/Timeline0/SimClock0 起，`Engine.TimeScale=4`、只 await 真实 ProcessFrame；检测到 Dave 对话后**真实等 3 帧**再 `rt.AdvanceDaveDialogue()`，四句全部经历冻结等待。800：`msg1201@tl2750/clock277; 1202@297; 1203@317; 1204@337`（tick 同值），`cleared=4 waitedMsgs=4`；到 chooser 的 `Tick=751`、`Timeline/10=675`，**多出 76 个冻结期逻辑 tick**（采样累加 `frozenGain=56`）。
- 尽管 SimClock 远大于 TimelineTick/10，滑入仍按 Effective：首个 chooser UI 800 = `tick731/tl6550/eff4050/clock731/age5/SlidingIn/offY500.4`，`introAgeBad=0`、`InteractiveInIntro=0`、滑入无缺帧；首个 PhaseChooser 800 = `tick751/tl6750/eff4250/clock765/entryClock751/age39 = 25+(765−751)`、`Interactive`，其后所有样本 `chooserAgeBad=0/chooserStateBad=0/elapsedBad=0/cueAfterTransBad=0`，`BungeeAnimElapsed==ClockTick` 全程。1280 同公式：`tick751/clock762/entry751/age36`，同样全绿。
- 早点击（真 `HandleChooserClick`）：在 Intro/SlidingIn/age5 时 `accepted=False, bank0→0, sel0, cueDelta0`；进入 Chooser 后同 handler 的 pointer-down 接受 PEASHOOTER：`bank=1, sel=1, cueDelta=1, lastCue=sfx:tap.ogg`。证据 `runs\w5r17mech_probe_800b\run.log:172-178`（1280 对应 `:173-178`；`01A..01E` 全 PASS）。

### 2.2 `SkipIntro()` 动态边界（第三写入点，前面各轮只有静态核对）

- **5-2，clock0**：`rt.SkipIntro()` 后立即 `PhaseChooser/Timeline4250/EntryClock0`，UI 仍 None；一个**正 delta** `scene._Process(0.01)` 后 `clock1/age26/Interactive`（`age=25+(1−0)`），`elapsed1`，`Tick0`（Chooser 内 Tick 冻结）、`Battle0`、`cues0`；下一帧 `clock2/age27`、`dAge==dClock`、`dElapsed==dClock`（无 reset/双计）；真 pointer-down 接受 seed0、`bank1/sel1/cueDelta1 tap.ogg`。证据 `…800b\run.log:256-260`（1280 `:257-260`）。
- **5-1，clock 非 0**：先真实 3 帧到 `tick4/tl40/clock4/UI None`，`SkipIntro()` 后 `Timeline=6750/Effective=4250/EntryClock=4`（含 DaveShift 的 ChooserEntryTick）；下一正 delta 帧 `clock12/entry4/age33=25+(12−4)/Interactive`、`elapsed12` 且 Bungee 对同 delta 的源模型精确、无重置；真 pointer-down 接受 seed0、恰一 `tap.ogg`。证据 `…800b\run.log:472-476`（1280 `:472-476`）。
- 结论：`SkipIntro` 在前置（clock0 或非 0）及后续自然 Chooser 帧上符合 R104 的 entry/overshoot 模型；仅见 §2.4 的“滑入已开始后才调用”诊断 API 观察。

### 2.3 六个未用过 seed 的 5-2 自然边界 + Bungee 全周期扫描

每个 seed：Fresh 5-2，`SeekTo3970`（`elapsed397`，投石篮 Bungee 初相由 seed 决定）后**逐 tick 直接 `_Process(0.01)` 共 360 帧**；每帧核对 `Elapsed==397+ClockTick`、Intro UI `age==clamp((Effective−4000)/10,0,25)`、entry 后 `age==25+(clock−entryClock)`、state 冻结 `Tick425/TL4250/Battle0`、不出现 SlidingOut/重开、Cue 不漂移；并用 `SourceAlt`（原版 `sin 0..80`）独立逐 tick 模型比 StateTimer/Altitude/ProgressBits，覆盖 >200 的完整 timer 周期。**6/6 全过，双窗一致**。

| seed | 初 StateTimer | 初 Alt | 转 Chooser clock/entry/age | 末 clock/末 Timer | model |
| --- | ---: | ---: | --- | --- | --- |
| 20261317 | 181 | 18 | 28 / 28 / 25 | 360 / 21 | exact |
| 20261318 | 168 | 6 | 28 / 28 / 25 | 360 / 8 | exact |
| 20261319 | 60 | 78 | 28 / 28 / 25 | 360 / 100 | exact |
| 20261320 | 176 | 13 | 28 / 28 / 25 | 360 / 16 | exact |
| 20261321 | 183 | 20 | 28 / 28 / 25 | 360 / 23 | exact |
| 20261322 | 109 | 29 | 28 / 28 / 25 | 360 / 149 | exact |

证据 800 `…800b\run.log:702-703,850-851,996-997,1143-1144,1289-1290,1436-1437,1508-1509`（1280 同段）；六个 timer 全不同 `[60,109,168,176,181,183]`，确认不是同一 seed 快照复读。`03G` PASS：6/6 全绿。

### 2.4 OBS-17-M-01（新观察；诊断 API、非玩家路径，不计产品 FAIL）

- 条件：`SkipIntro()` 在**滑入已开始之后**才被调用（`SeekTo4090` + 一次 `_Process(0.01)` → `tick410/tl4100/clock1/age10/SlidingIn/Intro`；随后 `rt.SkipIntro()` → `PhaseChooser/tl4250/entry1`）。此时 `_chooserUiPhase` 已是 SlidingIn，`EnsureChooserState` 不再 `BeginChooser` 重播种；下一 tick `clock2/age11/SlidingIn`，而 Chooser 内公式应为 `25+(2−1)=26`。继续 14 tick 到 `clock16/age25` 才 Interactive（公式此时 40）。
- 影响仅为：在选卡滑入中调用该快进 API 的调试/测试工具会看到 UI 比 R104 公式滞后 15 tick。`SkipIntro(` 的调用点只有 `src\Dev\*.cs` 探针（R111、R133）与 `LevelRuntime.Midlevel` 的 replay action；**无任何玩家输入或 production 流程在滑入中调用它**。因此按既有先例记 **OBS（非阻断、非产品 FAIL）**，不改变本轮 PASS；若 lead 要把诊断 API 也纳入严格契约，可另立低优先级测试 API 债。证据 `…800b\run.log:553-556`、1280 `:553-556`。

### 2.5 本轮探针自校（非产品 FAIL）

- 首次 800 运行 `runs\w5r17mech_probe_800\run.log`（2000 行，SHA256 `3B5F96604AE906F0D7F7C3C4A06DCD6F770B69E438574DDF8D6C8E7D2D097B05`）为 **17 pass / 3 fail**，全部是 5-2 `SkipIntro` clock0 后“应立刻 Interactive”的断言。根因是本席 harness 在 clock0 `SkipIntro` 后把 `Engine.TimeScale` 0→1，第一帧以 0 delta 跑 `_Process`：`BeginChooser` 在 `SimClock.Tick==0` 时按既有的 synthetic 契约走 age0/SlidingIn（之后 age==clock），并非 R104 自然路径。改为直接正 delta `_Process(0.01)` 后同一状态 `age26/Interactive`，修正版 800b 与 1280 各 **20/0**。原始 log 保留，不作产品 FAIL 证据；测试只改仓外 scratch 探针。

## 3. 音频面逐项边界

- R104 production diff 未新增/修改任何音频或 RNG 调用；官方 136 项（含 R96–R98 的 CueLog、静默键盘、mouse gravebutton、Start 无 buzzer 等原链）fresh 双窗均过。
- 本轮新探针（真窗 CueLog，`--mute`）：5-1 Tick0 滑入早点击拒绝段 `cueDelta=0`；进入 Chooser 后真 pointer-down 接受种子 `cueDelta=1, lastCue=sfx:tap.ogg`（`:176-178`）；`SkipIntro` clock0 与 5-1 非0 clock 路径同样早/后拒绝与接受各 `Δ0/Δ1 tap.ogg`（`:260,476`）。Chooser 后 360 帧×6 seed 的 `cueBad=0`；5-1 Tick0 进入前的 `Cues=4` 仅来自 4 次对话推进，进入 Chooser 后 `cueAfterTransBad=0`。未发现新音频 FAIL。
- **未做**：听感/录波、全 20 波自然打完到奖励、HD/CN、replay（deferred）。本席不把 `--mute` 当听感证据，也不声称这些为 PASS。

## 4. 范围 / 结论

- 本轮没有产品级 FAIL。唯一新增实质观察为 `OBS-17-M-01`（仅诊断 `SkipIntro()` 在滑入中调用的非玩家路径，见 §2.4），已明示不计产品 FAIL、供 lead 记账；另保留首次探针 harness 自校的 3 个原始红条（§2.5）并已解释/复核，不改产品判定。
- 最终判定：**W5-M2 第十七轮机制/音频席，HEAD `7c34b89`（代码=R104 `157ca67`），首通范围 PASS — 新 FAIL = 0。** 本轮没有改 production/test、未 commit；仓内唯一新增本报告。
