# W5-M2 第十六轮独立验证 — 机制 / 音频（R141）

> 验证者：fresh `w5-m2-review16-mech`（只读机制/音频席；未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review16`。
> 项目 `D:\all\项目\PVZGodotZP`；审定 HEAD `7f5a61a0ed88000ed8642f1efc9d77361dc9ad19`（`7f5a61a`）。相对上一轮机制 PASS 的 `157ca67`，本轮 `git diff --stat 157ca67..HEAD` 仅 REVIEW15 三份 docs（3 files / 435 insertions），零 production/test 改动；开工与交卷前 `git status --short` 均为空。
> 本席未改 production/test、未 commit；主仓内只新增本文件。仓外产物在 `D:\all\项目\DSH工作区` 的 `work\w5-m2-review16-mech-r141`、`work\w5-m2-review15-mech-r141\scratchproj\src\Dev\W5Review16MechProbe.cs/.tscn`、`runs\w5r16*`、`work\w5r16mech_core.out`；下文相对路径除注明外均相对 `D:\all\项目\DSH工作区`。
> 范围：只验 **5-2 / 5-1 边界 / R104 近期改动**；**首通**范围；W5 finished-adventure replay 按 `WORLD5_SCOPE.md` / R96 明确 **deferred**，不作 PASS/FAIL 依据；未重扫 pre-4-1 或第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（本轮机制 / 音频席，W5-M2 首通范围）— 未发现、未确认新的产品级 FAIL；新 FAIL = 0。**

- 本轮从 HEAD 重新构建并重新跑官方 `R93W5M2Probe` / `R49W5M1Probe` 双窗；不是引用作者或前轮数字。官方 5-2 双窗各 **136 pass / 0 fail**；5-1 边界双窗各 **144 pass / 0 fail**、`VALUES` 各 **91 / 0**（25 盆、awardSeed `FLOWER_POT`、savedLevel 42、digest 同值）；Core **1960 / 0 / 0**。
- 按 FIDELITY_GATES §0.6，本轮换了新方法：**未用过的首通 seed `20261316`**，在仓外独立探针副本中双窗重走 5-1 DaveShift2500 自然滑入、单帧 boundary/entry/overshoot、5-1 六选卡→确认→LawnLay→Ready→Battle、5-2 自然交接、抖动帧率、确定性 hitch、pause 冻结/恢复、手动入口、换 seed 对照；**800×600 与 1280×720-Wide 各 34 pass / 0 fail**。新 seed 下 Bungee 初始相位不同（timer 144），探针据此验证 seed-derived 源曲线/模型，未把旧 seed 的 timer157 当通用真值（§2.2 自校记录）。
- R104 的三条主线在新 seed 双窗复验成立：① 5-1 DaveShift2500 的 chooser 滑入从 Effective4000 开始，Intro 中不提前 Interactive；② 单帧跨入 Chooser 时 age 计入 entry 后的同帧余 tick；③ pointer-down 的 Phase gate 拒绝早点击且无音效，进入 Chooser 后同一 handler 正常接受并恰播一条 `tap.ogg`。
- 本轮新查的时钟边界：`ChooserEntrySimClockTick` 的写入点穷举为 Intro 检查点、`EnterAfterIntro`、`SkipIntro` 三处，恰覆盖全部 `Phase = Chooser` 的 runtime 赋值；`SimClock.MaxStepsPerAdvance=100`，真实单帧最多推进 100 logical ticks，故 chooser UI `Math.Min(ticks,500)` 上限不会截断真实可达的 overshoot，不构成新 FAIL。
- 音频面：R104 的 production diff 无新增/修改 `PlaySfx/PlayMusic/PlayFoley/RNG` 调用；新 seed 双窗真窗 CueLog 显示滑入期/早点击拒绝 cues 不增、进入后正常选卡每张恰一条 `tap.ogg`，确认/过冲/暂停恢复没有多播。所有 Godot runner 均 `--mute`，未做听感/录波；本轮无新音频 FAIL，仅有此边界。

| 本轮 fresh 实跑（HEAD 7f5a61a） | 结果 | 证据（相对 D:\all\项目\DSH工作区） |
| --- | --- | --- |
| 主仓 Debug solution fresh build（官方 runner） | exit0；**0 errors / 0 warnings**（4.62 s） | `runs\w5r16mech_official_800\build.log`（84 B，SHA256 `D46414A37609AEF98E766F11F216BDA681F603751EA1E3C1429CCC904BDFA059`） |
| 官方 `R93W5M2Probe` 800×600（locale-neutral runner 副本，`--mute`） | exit0；**136 pass / 0 fail** | `runs\w5r16mech_official_800\run.log:3159`；3943 行；SHA256 `308A6D9811E832DF05464D037A8F350760A304C4A82D23F96E990EA681B7C9C9` |
| 官方 `R93W5M2Probe` 1280×720-Wide（同 fresh DLL，`-NoBuild`） | exit0；**136 pass / 0 fail** | `runs\w5r16mech_official_1280\run.log:3167`；3945 行；SHA256 `515738CC32271A3497EDBF03E2942FB0452C01CB264252C0363A70ABCBBAC84E` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 pass / 0 fail**；VALUES **91 / 0**；25 盆 / `FLOWER_POT` / savedLevel42 | `runs\w5r16mech_m1_800\run.log:536,2425`；3091 行；SHA256 `248D5E85EB5667071AC4A3901BB3B92225D8A6102936F7EB92BCCD18DD580530` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide（`-NoBuild`） | exit0；**144 pass / 0 fail**；VALUES **91 / 0**（与 800 同值） | `runs\w5r16mech_m1_1280\run.log:536,2425`；3088 行；SHA256 `1E8CE1A8192A3351D6F5781872E143685D62FEF5802B4CB067A4D4D95F8B75E9` |
| Core 全量 `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj -c Debug --no-build --nologo` | exit0；**1960 passed / 0 failed / 0 skipped**（16 s） | `work\w5r16mech_core.out:4`（文件 334 B）；SHA256 `E4D386AB68CBE9C4378E9FBD08F1B0072336D9EB4428A2E86C26BE7679B6ACED` |
| 仓外 scratch 构建（R15 独立探针副本改名 + 新 seed，见 §2） | exit0；**0 errors / 157 warnings**（既有警告） | `work\w5-m2-review15-mech-r141\scratchproj\scratch16b-build.log`（86 B）；SHA256 `2927E51F722A4E3AA4E0DC851D499C42C5C68AA52CDAF3C86AFCDD3489263A92` |
| 独立 `W5Review16MechProbe` 新 seed20261316，800×600 真窗 | exit0；**34 pass / 0 fail** | `runs\w5r16m_newseed_800b\run.log:2000`；2595 行；SHA256 `145C78DC181404B16AA618D447C1C94D0E30DFF3EAF9CC95F5D70AED6EE62725` |
| 独立 `W5Review16MechProbe` 新 seed20261316，1280×720-Wide 真窗 | exit0；**34 pass / 0 fail** | `runs\w5r16m_newseed_1280\run.log:2000`；2597 行；SHA256 `9A6D2332B0787922714C538BA916A69AA5DEA7677DE4996B49D74053BAED10DB` |

官方 runner 为 `work\r142-chooser-rerun-r8mech.ps1`（R2–R15 同一 locale-neutral 副本：只去掉 `--locale/--lang` CLI 覆盖，避开 R93 内 profile=CN 段被 en 覆盖的已知 OBS；不改产品断言）。独立 runner `work\w5-m2-review16-mech-r141\run-scratch16.ps1`（3236 B，SHA256 `263F79F9B8523EAE36D4E79549CBCF862DD31C80DBD4F3A4984F79108EDBED04`）指向仓外 `work\w5-m2-review15-mech-r141\scratchproj` 与新增的 `W5Review16MechProbe.tscn`；该 scratch 的主源与 HEAD 对应文件 SHA256 相等（`LevelScene.SeedChooser.cs` `4AC69E21…0638A2`、`LevelRuntime.cs` `25B9F4BA…1C7C`、`LevelRuntime.Advance.cs` `EA593931…EFAE`、`SimClock.cs` `6EB8D530…D02E`）。所有 Godot runner 均 `--mute`。

## 1. R104 近期改动 / 原版规则复核（静态）

- 逐项读 `git diff 65dfca7..157ca67`：production 仅 `LevelRuntime.Advance.cs`(+3 行，三处 entry clock 写入)、`LevelRuntime.cs`(+3，只读 `ChooserEntrySimClockTick`)、`LevelScene.SeedChooser.cs`(BeginChooser 的 Intro 分支用 `EffectiveCutsceneTick`，Chooser 分支用 `SlideTicks + max(0,SimulationClockTick-ChooserEntrySimClockTick)`；pointer-down 增加 `_runtime.Phase==Chooser`)；其余为 `R93W5M2Probe.cs` 新断言与 docs。R105 时点后的 `157ca67..HEAD` 无源码改动。
- 原版锚点仍与前轮直读一致：`CutScene.cpp:1126-1133` 的 chooser 滑入窗为有效 `4000+mCrazyDaveTime..4250+mCrazyDaveTime`，5-1 首通 `DaveShift/mCrazyDaveTime=2500` 对应 Timeline `6500..6750`；`SeedChooserScreen.cpp:514` 之后才进入选卡；选卡期间的 `Board::Update` 仍逐 100Hz 给离场 Bungee preview 记账（R101/R102 的已修正前提）。R104 把 5-1 的起点从 raw Timeline 改回 Effective，并在自然进入 Chooser 时保留 entry tick，数学方向与源一致。
- **穷举未漏入口**：`rg 'Phase\s*=\s*LevelPhase\.Chooser|ChooserEntrySimClockTick\s*=' src` 命中只 `LevelRuntime.Advance.cs:134-135,279-280,546-547` 三对（另一命中是 `SeedChooserR40Probe` 的局部变量，不是 runtime 入口）。三对分别对应 Intro checkpoint、`EnterAfterIntro`、`SkipIntro`。恢复快照 replay 也走 `Step()` 的 checkpoint，因此 entry tick 在恢复时同样写入；`RestoreMidlevelSnapshot` 在 Chooser 的 `SimClock.Tick==0` 时仍按既有 SlidingIn/age0 的恢复语义回到正常 25 tick 滑入（R108 旧探针契约），本席静态核过没有被 R104 改成旁路。
- **overshoot 上限边界**：真实推进只经 `LevelRuntime.Advance→SimClock.Advance`；`SimConstants.MaxStepsPerAdvance=100`，单帧最多 100 ticks。`UpdateChooserClock` 的 `Math.Min(ticks,500)` 在真实帧路径不可成为截断因子；R104 的 entry 后余 tick 全额计入。`UpdateChooserClock` 仍用同一个 `SimulationClockTick`，没有第二只 UI 累加器；`PhaseIntro` 的 UI-early 不触发 SlidingOut，仅真实确认/离开枚举才 abort。未发现未计 tick、负 age 或重复 preview 路径。
- R104 diff 没有新增/改动 `PlaySfx/PlayFoley/PlaySample/PlayMusic/StopMusic/RNG`；新增的 pointer-down Phase gate 在设置 `_chooserPressedButton` 和任何点击分支之前，故不会播错。

## 2. 新 seed20261316 独立双窗复验（本轮新方法）

### 2.1 独立 scratch 与运行

- `W5Review16MechProbe.cs` 938 行 / 72419 B，SHA256 `18CD989AF10EB6C4843A08ADFE84A382C07D0D624D208FFABE06E6515853F80C`：从本席未参与制作、上轮仓外独立探针的副本改名而来，只把首通 seed `20261277→20261316`、`R16M` 标识与硬编码 timer oracle 作 seed-derived 校正（§2.2），测试逻辑未放宽。`W5Review16MechProbe.tscn` 与 runner 位于同仓外 scratch；根项目 production/test 未改。
- 新 seed `20261316` 在仓库 docs 中此前无命中；新 seed 的 5-1 首通仍选择 `first-1201`、DaveShift2500、pool33、ChooserEntryTick6750；5-2 pool34/required6，Bungee 初相与旧 seed 不同（`elapsed397 timer89 alt54`），说明不是同一条 RNG 快照复读。

### 2.2 自校/诚实记录（非产品 FAIL）

- 首次新 seed 800 原始运行 `runs\w5r16m_newseed_800\run.log:1846` 为 `33 pass /1 fail`，唯一 FAIL 是本席复制来的旧 probe 把 5-2 `SeekTo(4250)+manual` 的 `timer157 alt1` 写死；新 seed 实读 `elapsed425 timer144 alt1`。后续 30 tick `ModelMatches` 用实测 `timer144/alt1` 的源公式对照 **0 mismatch**（修正版 `…800b` 的 `:1847`），且 `SourceAlt(144)=1`；`timer157` 只是旧 seed 初相，不是源常量。把该 oracle 改为 `timer>0 && Alt==SourceAlt(timer)` 后，800 与 1280-Wide 各 **34/0**。原始 `33/1` 日志 `runs\w5r16m_newseed_800\run.log`（2598 行，SHA256 `3A65E279BAA51F0B67F86C3F4C3B57DE7967C46FC4D3DC48A1775CF5FE23D27E`）保留为自校记录，**不作产品 FAIL 证据**，未抹去。
- 除该 seed-dependent oracle 外无其它 FAIL；修正仅动仓外 scratch 的 oracle 条件与测试文本。

### 2.3 新 seed 双窗 PASS 摘要（800 与 1280 同值；行号各自 run.log）

- **5-1 DaveShift2500 自然**：首 UI `tl6500/eff4000/clockTick10/entryClock0/age0/SlidingIn/offY516`，13 个滑入样本无 `Intro/Interactive`；首个 `PhaseChooser` 为 `tl6750/eff4250/clockTick36/entryClock35/age26/Interactive`（`age==25+(36-35)`），预览 `elapsed==641+clock`。证据 `runs\w5r16m_newseed_800b\run.log:181-186`（1280 对应 `:181-186`）。
- **早点击门 + 正常接受**：滑入期 Intro 真 pointer-down `accepted=False, bank0→0, sel0, cuesDelta0`；到 Chooser 后同一 handler `accepted=True, bank1, sel1, cueDelta1, lastCue=sfx:tap.ogg`。随后六张不同卡位全部接受：`accepted6 bank6 sel6 picks=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,SNOW_PEA] cueDelta6`；确认后 `LawnLay→ReadySetPlant→Battle`，`uiNone tl7250/eff4750/clock86`、post 不变量 `postInvariantBad0/postTickBad0/timelineBad0/previewGoneBad0/battleTickBad0/slideOutBad0/noneAgeBad0/noneAfterBad0`。证据 `:183-186,808-815,890`（1280 对应同段）。
- **单帧 boundary/entry/overshoot（5-1）**：`34t` 止于 `eff4240/clock34/entry0/age24/SlidingIn/offY>0`，下一 `+0.01` 到 `eff4250/clock35/entry35/age25/Interactive/PhaseChooser`；`35t` exactly entry 后 `+0.01` age26；`50t=overshoot15` 同帧 `clock50/entry35/age40=25+(50−35)/elapsed691`，下一 `+0.01` `age41/elapsed692`，均为 `Interactive` 且无 SlidingOut/None/重复 entry。证据 `:267-276,423-432,579-588`（1280 对应同号）。
- **5-2 新 seed 自然/抖动/hitch/pause/manual**：自然首 UI `tick400/clockTick3/age0/SlidingIn/offY516`，交接 `tick425/entryClock28/clock29/age26/Interactive`，随后 `+30` `dAge30==dClock30`、模型 exact、cuesBad0；Confirm→LawnLay→Ready→Battle、SlidingOut 到 `None=closeStart+25` 保持；variable-TimeScale 自然交接 `age25`、单 entry、`dAge==dClock`；pause 真 Menu 21 帧冻结 `clock37/age34/elapsed434`，resume 后 `age44==clock44`、无补帧/多播。证据 `:958,1040-1041,1110-1111,1255,1553-1554`（1280 对应同号）。
- **手动入口模型**：`SeekTo4250+EnsureChooserState+SettleChooserForTest` → `PhaseChooser/Interactive age25/tick425/tl4250/clock0/elapsed425`，`timer` 取本 seed 初相 `144` 且 `alt1==SourceAlt(144)`；`AdvanceChooserForTest x30` 对源曲线/进度/计时 `mism=0`、age55、clock0、runtime frozen。证据 `:1846-1847`（1280 同号）。
- **换 seed 对照**：scratch 内保留 5-2 自然以 `20261310` 的对照 `:1997`，`clock28→59 dAge31==dClock31`、单 entry、模型 exact；与本轮主 seed 的预览初相不同而时序不变量仍同。

## 3. 音频面逐项边界

- R104 的 production diff 未触发任何新增音频调用；官方 `R93W5M2Probe` 136 项内 R96–R98 音频断言、CueLog 计数、静默键盘警告、mouse down gravebutton、Start 无 buzzer 等原链在本轮 fresh 双窗均过。
- 本轮新 seed 真窗：滑入早点击拒绝段 `cues=0→0`（`:183`）；进入后接受种子 `cueDelta1 lastCue=sfx:tap.ogg`（`:186`）；六次真实指针接受 `cueDelta6`（`:815`）；5-1 overshoot/entry 的 `cue0=0`、下一帧 cues 不增（`:431-432,587-588`）；5-2 自然交接/过冲/暂停恢复的 cueBad=0（`:1041,1255,1553-1554`）。未发现新音频 FAIL。
- **未做**：听感/录波、全 20 波自然打完到奖励、HD/CN、replay（deferred）。本席不把它们写成 PASS，也不把 `--mute` 当听感证据。

## 4. 范围 / 结论

- 已读 `FIDELITY_GATES.md` 全文；`WORLD5_SCOPE.md` 的 5-1/5-2、首通/replay deferral、屋顶几何/预览/音频边界；`W5_M2_R93..R104.md` 各轮标题/结论并细读 R101–R104；`INDEPENDENT_W5_M2_REVIEW1..15_*` 的逐轮结论/FAIL 摘要与 R15 MECH 全文；`W5_M1_R49..R93.md` 各轮标题/结论/修复摘要。未重扫旧全量。
- 本轮没有产品 FAIL；唯一原始红色是仓外新 seed 探针的 seed-dependent hardcode（§2.2），已作为自校保留并由修正后的双窗 34/0 关闭。
- 最终判定：**W5-M2 第十六轮机制/音频席，HEAD `7f5a61a`，首通范围 PASS — 新 FAIL = 0。** 本轮没有改 production/test、未 commit；仓内唯一新增本报告。
