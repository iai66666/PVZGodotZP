# W5-M2 第十二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review12-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review12`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`34c01f62b9697f108792f55a31631814aa113857`（`34c01f6`，R101 chooser 预览钟修复）。开工 `git status --short` 为空；本席只读 production/test、未 commit，仓内只新增本文件（仅生成未跟踪 bin/obj）。仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的均相对此根）。
> 已读/核对：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 的首通/replay deferral、5-1/5-2、屋顶坐标/预置花盆/预览段；`docs/W5_M2_R93..R101.md`（R101 全文，R100 全文，R93–R99 首部/结论）；`docs/INDEPENDENT_W5_M2_REVIEW1..11_{VISUAL,DATA,MECH}_R141.md` 的结论/FAIL 摘要（VISUAL 1–11 首部、REVIEW11 VISUAL 全文）；`docs/W5_M1_R49..R93.md` 29 份标题/结论速览；原版 `work\pvz_research\_src\PvZ-Portable\src\Lawn\Zombie.cpp:304-342,1389-1400`、`PvzpLib\PvzpCommon.cpp:341-384`、`PvzpLib\PvzpCommon.h:119-140,180`。
> 范围：只验 5-2 / 5-1 边界 / R100–R101 近期改动；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `34c01f6`、W5-M2 首通范围内，视觉 / 坐标 / 宽屏未发现新的产品 FAIL；新 FAIL = 0。**

- R101（chooser 每 100Hz 仅推进预览 Bungee CutScene 时钟）在 fresh 800×600 与 1280×720-Wide 官方 `R93W5M2Probe` 上各 **122 pass / 0 fail**（各 24 PNG），R101 新增 11 条逐项全绿；alt 从入场 1 走到 10，真实 wall-clock 走到 72，rect/tooltip 同步。
- `R49W5M1Probe` 5-1 边界双窗各 **144/0**、VALUES **91/0**、battleHash 同 `9C054AD5209480E2` len1068；无 5-1 回归。
- 新角度用 **2560×1440 Wide**（首次用于本轮 R101 验证）、新 seed **20261310** 的独立全链 scratch 探针：250 个 chooser tick 逐 tick 对上独立原版曲线模型（0 mismatch），全周期高度 **0..80**（73 个不同值），独立 rect + max-mY 命中 oracle **3424 点 0 mismatch**；低/高高度帧有 **14440** 个物理像素变化；high-alt 真 pointer hover/click 正确开 Bungee Almanac type20。最终摘要 **68 pass / 2 raw fail**；两条 raw fail 均为**探针被真实系统鼠标事件改了 `_chooserPointer`** 的测试夹具现象，非产品 FAIL（§3.4，OBS-12-V-01）。

| 本轮 fresh 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| 主仓 Debug solution build | exit0；0 errors / 242 warnings；12.40 s | `work\w5-m2-review12-visual-r141\build.log` |
| 官方 `R93W5M2Probe` 800×600（profile 语言，无 CLI locale 覆盖），`-NoBuild` | exit0；**122 pass / 0 fail**；24 PNG | `work\runs\w5r12vis_m2_noloc_800\run.log:2243-2253`（R101）、`:2256`（SUMMARY） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同 DLL，`-NoBuild` | exit0；**122 / 0**；24 PNG；visible=1066×600 window=(1280,720) | `work\runs\w5r12vis_m2_noloc_1280\run.log:2251-2261`、`:2264` |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91/0**；37 PNG | `work\runs\w5r12vis_m1_800\run.log:536-537`、`:2425` |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES **91/0** 同值；37 PNG | `work\runs\w5r12vis_m1_1280\run.log:536-537`、`:2425` |
| 本席独立 `W5Review10VisualProbe`（scratch；R101 全周期/2560×1440 Wide 新角度） | exit0；**68 pass / 2 raw fail**；2 raw fail=探针 pointer 被 OS 光标覆盖（非产品，§3.4）；23 PNG | `runs\w5r12vis_indep_2560\run.log:257-268,320,325,799` |
| **新视觉 / 坐标 / 宽屏产品 FAIL** | **0** | — |

## 1. 只读边界 / HEAD / R101 改动范围

- 开工 `git status --short` 为空；审定 HEAD `34c01f6`。`git diff 34b6281..34c01f6 --stat`：9 files，+155/-9。产品行为改动只在 `src/Actors/ActorSimulation.cs`（`StepPreviewClock`，:227）、`src/Level/LevelRuntime.Advance.cs`（`StepChooserPreviewActors`，:30）、`src/Level/LevelScene.SeedChooser.cs`（`AdvanceChooserTick` 在 Interactive 时调用，:432-441）；`src/Core/SeedChooserLayout.cs` 仅注释0..80更正；其余为 `src/Dev/R93W5M2Probe.cs`、两份 Core 测试、R100/R101 docs。未改数据/M3/replay/旧关。
- 源事实复核：`Zombie.cpp:1389-1396` CUTSCENE 用 `PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)`；`PvzpCommon.cpp:341-384` 的 clamped sin 曲线在 age=0/200 得40、age=150得0、age=100得40、age=50得80；`FloatRoundToInt`（`PvzpCommon.h:180`）=正数加0.5截断。因此完整范围确为 **0..80**，`mPhaseCounter` 由 off-board `Zombie::Update` 每100Hz递减（R101 注释/报告的“0..80”口径成立）。
- `ActorSimulation.StepPreviewClock` 只调用 `BungeeComponent.TickPreview`（`BungeeComponent.cs:224-233`：StateTimer--、BungeeAnimElapsed++、progress按24/9 loop、Altitude=`CutsceneAltitudeFor`、StateTimer<=0→200）；`StepChooserPreviewActors` 只遍历 `_previewHandles` 且 `actor.IsPreview`，不Tick++、不Bridge.Tick、不推进波次/战斗。`LevelRuntime.Advance/Step` 在 Chooser 仍直接 return（`LevelRuntime.Advance.cs:15-18,43-46`）。
- 本席只读；build 在仓内只产生未跟踪的 bin/obj；未改任何 production/test 源文件，未 commit。docs 中只新增本报告。

## 2. 官方双窗 fresh 复验（R101 + 5-2 UI / 5-1 边界）

### 2.1 两窗均 122/0，R101 11 条全部 PASS

- 800：`R93M2 SUMMARY tag=w5r12vis_m2_noloc_800 wide=0 pass=122 fail=0`（`run.log:2256`，2781 行；SHA256 `EA1755263AD950ACA26F54659F2F17F0D844AE1D2FAAC4B0F0CC6DCB0A52AFD7`）；日志首部 window=(800,600) visible=800x600。
- 1280-Wide：`...tag=w5r12vis_m2_noloc_1280 wide=1 pass=122 fail=0`（`run.log:2264`，2785 行；SHA256 `7F7B45B898899A37EBEE7F1AA03F30C869CAEFF4E2174B1C0495F26804D9AC11`）；`:15` window=(1280,720) visible=1066x600；日志多处 `WIDESCREEN attach root=LevelScene position=(133, 0) size=(800, 600) visible=(1066, 600)`。
- 用上一轮同文 `runner-nolocale-r141vis.ps1` 的副本（仅删 `--locale/--lang` 两条覆盖；其余同 `work\r142-chooser-rerun.ps1`）运行；未运行原始 `-Locale en` 形态（其 CN 段 3 假 FAIL 已在 R2–R11 记录，不重跑）。两窗分别自己启动真实 Windows Godot 窗口、同一次 fresh DLL，不是复用作者截图。
- 官方 24 PNG/窗，文件名从 `00_intro_roof_street_preview` 到 `22_r100_ordinary_bucket_tooltip`（同 R11，R101 段不新增截图）。跨轮比较：每窗 20/24 张与 R11 对应图 SHA256 相同；4 张不同（`04a_start_sun_warning_modal`、`04b_roof_after_sun_yes`、`05_chooser_selected_flowerpot`、`12_cn_roof_warning_modal`），均是 chooser 交互钟推进后的画面，符合 Bungee 预览高度/动画随 R101 时钟变化的预期；不拿逐字节相同作为 R101 正确性 oracle。

### 2.2 R101 关键实测（两窗同值，除 800/1280 本地 x 与 wallMs）

- 入场基线（seed20261277 fresh 5-2）：Phase Chooser/Timeline4250/Interactive/age25；Bungee StateTimer=157、Altitude=1、progress=0.3333288、elapsed=425；camera 380(800)/247(1280)；runtime Tick425、BattleTick0（`:2243` / `:2251`）。
- 手动 chooser 100Hz `AdvanceChooserForTest(30)`：age25→55，timer157→127，alt1→10，progress→0.13332842，elapsed425→455；runtime Tick425/BattleTick0/Timeline4250/Phase Chooser 不变（`:2244-2245` / `:2252-2253`）。
- alt10 动态 rect：world top=50-10+22=62、bottom excl156；local x=550(800)/683(1280)，110×94；world(940,65) 由旧 miss→BUNGEE，world(1025,160) 由旧 hit→null；真实 hover tooltip 在 `(560,50,100,27)`(800) / `(693,50,100,27)`(1280)；低区 world(1025,160) tooltip 空（`:2245-2248` / `:2253-2256`）。
- 真实 `Engine.TimeScale=1` `_Process` wall-clock（无私有手动 tick）：wallMs=566(800)/567(1280)，age55→111，timer=71，**alt=72**（>=70 <=80），progress=0.62666124，elapsed=511；runtime Tick425/BattleTick0/Timeline4250/Phase Chooser/Interactive/ChooserSelected0 保持（`:2249-2250` / `:2257-2258`）。
- alt72 high 动态 rect：world top=0、bottom excl94；world(940,50) hit BUNGEE；world(1025,160) miss；真实 hover world(940,50) tooltip `(560/693,50,100,27)`，world(1025,160) 空 tooltip（`:2251-2253` / `:2259-2261`）。
- 结论：R101 使 R11 DATA/MECH 发现的“Bungee 进入 Interactive 后冻结在 alt1，导致 hit rect/tooltip 错位”在 fresh 双窗上修实；官方 R100 段（alt1 的 per-type rect、max mY 重叠 Buckethead、Bungee tooltip top50）也全部保持 PASS（R101 段之前 R100 检查均 PASS，见两窗日志 `R100` 段）。

### 2.3 R49 5-1 边界（两窗）

- 800 `run.log:536`：`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:537 battleHash=9C054AD5209480E2 battleLen=1068`；`:2425 pass=144 fail=0`。
- 1280-Wide `run.log:536-537` 同 VALUES/Hash；`:2425 pass=144 fail=0`；两窗日志 SHA256 `C87F7D06...` / `2F53A763...`。R101 改动未触 5-1 区域，边界探针无回归。

## 3. 新角度 — 2560×1440 Wide + 新 seed 20261310 + R101 全周期独立模型

### 3.1 探针与只读保证

- 把 R11 视觉 scratch（`work\w5-m2-review11-visual-r141\scratchproj`）复制到 `work\w5-m2-review12-visual-r141\scratchproj`，用主仓当前 `src` 全量覆盖；逐文件 SHA 对比：全部 authored 源文件相同，差异仅在 `src\Core\bin`/`obj` 构建产物；scratch 只多 12 个旧 `Dev\W5Review*.cs/.tscn` 文件。scratch 只改 `src\Dev\W5Review10VisualProbe.cs` 的 R12 段（不属于主仓）。
- 运行 `run-scratch12vis.ps1 -Tag w5r12vis_indep_2560 -Resolution 2560x1440 -Wide`：真实窗口 `window=2560x1440 requested=2560x1440 visible=1066x600 offset=(133,0) scale=2.402 wide=True`（`runs\w5r12vis_indep_2560\run.log:15`）。同一探针剩余 56 条 R1–R11 全链（真实 Input 6 选、SUN/ROOF 警告、Battle 20 波/20 盆、KERNEL_PULT 奖励、Award、NEXT LEVEL）仍全 PASS；总摘要 `:799` pass=68 fail=2（2 条见 §3.4）。

### 3.2 全周期模型（R12-A/B/C）

- 入场：`R10VIS R12 ENTRY ... timer=61 alt=78 prog=0.3333288 elapsed=425 age=25 rtTick=425 battleTick=0 timeline=4250`（`:257`）。这是 5-2 seed20261310 在 2560-Wide 的自然入场值（与 R11 的 alt78 观测一致；R101 前该值冻结，现在继续动）。
- **R12-A**（`:258`）：仅调用 `AdvanceChooserForTest(1)` 250 次，age25→275；独立模型 `R12SourceCutsceneAltitude`（照 `PvzpAnimateCurve` 公式 + `FloatRoundToInt`，不调用产品 `CutsceneAltitudeFor`）逐 tick 对 StateTimer/Altitude/BungeeAnimProgress/BungeeAnimElapsed：**bad=0**；runtime Tick425、BattleTick0、Timeline4250 全程未动，Phase Chooser/Interactive。
- **R12-B**（`:259`）：250 tick 内实测到 **73 个不同高度、min0 max80**，含1/40/78（不是冻结1，也不是0..40）；前20 tick 高度 `[78,78,79,79,79,80,80,80,80,80,80,80,80,80,80,80,79,79,79,78]`，连续反映 sin 曲线；之后经 counter 0→200 reset 也逐 tick 对上模型。
- **R12-C**（`:260`）：对同一 250 tick 的 250 个状态（含 counter0/reset 与高度>70 导致 top<0 的 high-alt rect），每状态取 16 个世界点（四边、四角 ±1、内部、world(940,50)/world(1025,160)/world(997,99)/world(997,170)、y=1/2/599 等）用独立 per-type rect + 严格 max-mY 模型与 `ChooserPreviewZombieAt` 对比：**checks=3424，mismatch=0**。没有调用产品 `SeedChooserLayout.PreviewZombieScreenRect` / `PreviewZombieHitIsBetter` 生成预期。

### 3.3 可见变化 / 高高度真实 hover click（R12-D/E/H/I）

- **R12-D**（`:263`）：仅用 chooser 钟到达 `lowAlt=2 @age325` 与 `highAlt=70 @age413`，真实 2560×1440 截图像素对比预览条带（physical scale2.402）：**diffPx=14440**，bbox `(1922,0)-(2270,328)`。图 `w5r12vis_indep_2560_12_r12_low_alt.png`（Bungee 完整在右上）、`..._13_r12_high_alt.png`（Bungee 已明显升高、上缘部分超出屏幕顶部；alt≥70 时 rect top=72-alt≤2，源公式如此）；证明 State.Altitude 真的驱动了绘制位置，不只是内部变量。
- **R12-E**（`:264`）：`highAlt=70 @age413` 时取 Q=local(738,2)（world 985,2；独立模型=仅 BUNGEE，rect top=2 含边界）。`MoveHover(_offset+Q)` 后 `_chooserPointer=(738,2.001)`、`_chooserLastTooltipRect=(693,50,100,27)`，等于 Bungee 源特判 top=actorY50 + per-type rect centre x；在 visible span −133..933 内。图 `..._14_r12_stationary_high_tooltip.png` 目检清楚显示 `Bungee Zombie / click to view`，tooltip 位于 y50（顶部），非旧 y155/通用 x。
- **R12-H**（`:320`）：同状态真实 Input click Q（alt70）→ `IsInLevelAlmanacOpen=True, SelectedZombieType=20`（Bungee Almanac），不是别的僵尸；**R12-I**（`:325`）关闭后回同一 Interactive chooser、11 previews、bank0、Selection0、runtime Tick425/BattleTick0，无自动选卡。

### 3.4 OBS-12-V-01（非产品 FAIL）— 独立探针 R12-F/G 被真实 OS 光标事件覆盖 `_chooserPointer`

- 本席在 R12-E 之后追加的“指针不动、Bungee 自动移出 Q→tooltip 应清空→整周期后重入 Q→tooltip 应再现”两条（R12-F/G）原始日志为 FAIL（`:266,268`，stderr 重复列于 `:870-871`）。**不是产品缺陷证据**：两行 detail 都显示 `_chooserPointer=(487.029,525.417)`，而本席设置的 Q=(738,2)；R12-E 在 drift 前刚读取 `_chooserPointer=(738,2.001)` 并 PASS。R12-F/G 的 `hit=null`/`tip=(0,0)` 是逻辑指针被 Godot 转发真实 OS 光标位置改到 (487.029,525.417) 后的正确结果（该点不在 Bungee 上）；且 R12-H 后续在同一 Q 用真实 Input click 仍成功打开 Bungee Almanac type20，说明动态 rect/状态正确。
- 静态复核：`LevelScene._Process` 每帧 `_hudLayer.QueueRedraw()`（`LevelScene.cs:2909`）；`DrawChooserTooltip` 每次 Draw 先 `_chooserLastTooltipRect = new Rect2()` 再按当前 `_chooserPointer` 调 `ChooserPreviewZombieAt(pointer)`（`LevelScene.SeedChooser.cs:1596-1622`），hit 用瞬时 `State.Altitude`（:1641）。故在指针真停在 Q 的前提下，下一帧应自然清空/重现，不依赖新的 motion；但本席未取得干净的后半段原件日志。
- 收束时已把探针 R12-F/G 改为：若 Frames 期间检测到 `_chooserPointer` 被 OS 事件改走，就重发**同一 Q 坐标**的 synthetic motion 后再看 Draw；scratch 重建 0 error，但按 lead 04:50 “立即落盘、不再扩跑”未执行该修正版。故把“静止指针下自动清空/重入 tooltip”列为**未取得 clean 实测证据的覆盖边界**，不计 PASS 也不计产品 FAIL；已测到的动态 hit 正确性见 R12-C/D/E/H/I 与官方双窗。

## 4. 诚实边界 / 未做

- 未改 production/test、未 commit；主仓只新增本报告。scratch 的 R12 段、runner、日志、PNG、appdata 均在仓外 DSH工作区。
- 本席只做视觉/坐标/宽屏：未 fresh 跑 Core/golden/selftest/validate/capability（不引用作者数字冒充自跑）；未做音频听感；未自然打完20波（官方/独立探针均为确定性清场到奖励）；未验 replay/pool49、未重扫 pre-4-1/W4。
- 未跑真实 OS 桌面人工点击/拖拽；所有 “真实 Input” 均经 `Input.ParseInputEvent`/`Viewport.PushInput` 传到真实窗口的输入管线；2560×1440 Window 为真实 Windows Godot 窗口（display=Windows）。
- 官方探针 R101 段没有截图（同 R11 的 24 张），“动态高度可见变化”的证据来自本席 scratch 的 2560×1440 截图 R12-D/E（及 12→13 像素差），不冒充官方图。
- 独立 2560 探针为 R11 `W5Review10VisualProbe` 的延续（R10 首写、R11 加 R11 段、本轮加 R12 段），不是全从零写整链；R12 的新增独立 oracle 部分是 source-derived 公式/rect/max-mY 模型。

## 5. 复现命令 / 证据索引

```powershell
# fresh build
dotnet build D:\all\项目\PVZGodotZP\PVZGodotZP.sln -c Debug --nologo
# official dual-window profile-language (no --locale/--lang overrides)
pwsh -NoProfile -File work\w5-m2-review12-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r12vis_m2_noloc_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m2-review12-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r12vis_m2_noloc_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
# 5-1 boundary: same runner -Scene res://src/Dev/R49W5M1Probe.tscn, 800x600 / 1280x720 -Wide
# 2560x1440 Wide independent scratch (current run was before R12-F/G pointer reassert patch; see §3.4)
pwsh -NoProfile -File work\w5-m2-review12-visual-r141\run-scratch12vis.ps1 -Tag w5r12vis_indep_2560 -Resolution 2560x1440 -Wide -NoBuild -TimeoutSec 600
```

| 证据 | 关键值 / 路径（相对 `D:\all\项目\DSH工作区`） |
| --- | --- |
| 官方 5-2 双窗 | `work\runs\w5r12vis_m2_noloc_800\run.log:2243-2256`（122/0, SHA256 `EA175526…52AFD7`, 2781 行）；`...1280\run.log:2251-2264`（122/0, `7F7B45B8…D9AC11`, 2785 行）；各 24 PNG |
| 官方 5-1 边界双窗 | `work\runs\w5r12vis_m1_800\run.log:536-537,2425`（144/0，VALUES91/0）；`...1280\run.log` 同行；各37 PNG；digest `9C054AD5209480E2` |
| 主构建 | `work\w5-m2-review12-visual-r141\build.log`：0 个错误 / 242 warnings / 12.40 s |
| 独立 2560 全链 log | `runs\w5r12vis_indep_2560\run.log:15` 窗口；`:257-268,320,325` R12；`:799` 68/2；SHA256 `F3F30418…4379C03`（940 行） |
| 独立关键图 | `runs\w5r12vis_indep_2560\w5r12vis_indep_2560_12_r12_low_alt.png`（alt2@age325）；`...13_r12_high_alt.png`（alt70@age413）；`...14_r12_stationary_high_tooltip.png`（alt70 Q hover, tooltip 693,50,100,27）；三张已目检 |
| 原版锚点 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Zombie.cpp:304-342,1389-1400`；`PvzpLib\PvzpCommon.cpp:341-384`；`PvzpLib\PvzpCommon.h:119-140,180` |
| 主仓源码锚点 | `src\Actors\ActorSimulation.cs:227`；`src\Actors\BungeeComponent.cs:213-233`；`src\Level\LevelRuntime.Advance.cs:15-46`；`src\Level\LevelScene.SeedChooser.cs:432-441,1596-1650`；`src\Level\LevelScene.cs:2909` |

**最终判定：W5-M2 第十二轮视觉 / 坐标 / 宽屏席，审定 HEAD `34c01f6`，首通范围：产品级 PASS；新视觉 / 坐标 / 宽屏 FAIL=0。** 唯一非产品观察 OBS-12-V-01 是独立 2560 探针的指针夹具受真实 OS 鼠标事件影响（2 raw fail，非产品）；其静止指针全自动 tooltip 重入的修正版探针按 lead 收束指令未再运行，保留为覆盖边界。仓内只新增本报告；未改 production/test、未 commit。
