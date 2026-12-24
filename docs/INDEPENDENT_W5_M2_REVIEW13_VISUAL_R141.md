# W5-M2 第十三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review13-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review13`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`86b75bf22076f6959ac46ecc28dbbd629300216b`（`86b75bf`，R102 单一 SimClock chooser 交接修）。开工与落盘前 `git status --short` 为空；本席未改 production/test、未 commit，仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的均相对此根）。
> 已读/核对：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 首通/replay deferral、5-1/5-2、屋顶坐标/预置花盆/预览段；`docs/W5_M2_R93..R102.md` 标题/结论/关键修法（R102、R101 全文）；`docs/INDEPENDENT_W5_M2_REVIEW1..12_{VISUAL,DATA,MECH}_R141.md` 逐轮 verdict/FAIL 摘要（R12 三席全文）；`docs/W5_M1_R49..R93.md` 各轮标题/结论速览。
> 范围：只验 5-2 / 5-1 边界 / R102 近期改动；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `86b75bf`、W5-M2 首通范围内，视觉 / 坐标 / 宽屏未发现新的产品 FAIL；新 FAIL = 0。**

- 官方 `R93W5M2Probe` fresh 双窗各 **126 pass / 0 fail**（各 24 PNG），含 R102 新增 4 条；R102 的“自然 `_Process` Intro→Chooser 交接”在双窗均实测为 `dClock == dElapsed`（800: 2==2；1280-Wide: 2==2），全程 `elapsed == 397 + SimClock.Tick`，runtime Tick425/Timeline4250/Battle0 不推进。
- 官方 `R49W5M1Probe` 5-1 边界双窗各 **144/0**、VALUES **91/0**、battleHash 同 `9C054AD5209480E2` len1068；无 5-1 边界回归。
- 新角度：**1600×900 Wide（本轮首次用于 W5-M2 视觉席）** + 800×600 / 1280×720-Wide 的独立 `W5Review13VisualProbe`（scratch，新 seed **20261313**），从 `SeekTo(3970)` 后只靠真实 `_Process` 跑过 Intro→Chooser 并继续自然钟至完整高度周期：三窗各 **18 pass / 0 fail**；逐帧单钟不变量 0 bad，独立 source-derived rect+max-mY 命中 oracle 三窗合计 **8512 点 0 mismatch**，高低高度截图确有 Bungee 像素移动，并补齐上轮未清的静止指针自动 clear/re-entry 验证（三窗 reasserts=0）。
- 官方 24 PNG/窗与 R12 官方逐张 SHA256 **24/24 相同**（800 与 1280 都是）；已目检 intro/chooser34/SUN 警告/选盆/20盆/KERNEL_PULT 奖励屏/800 CN 警告/1600 新窗 Bungee tooltip 等，未见新错位、裁切、残影或宽屏边带异常。

| 本轮 fresh 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| 主仓 full Debug rebuild | exit0；0 errors / 241 warnings；12.89 s | `work\w5-m2-review13-visual-r141\build-rebuild.log`（SHA256 `89B670A2…98A6CD6`）；增量 build 也 exit0 0/0，`build.log` |
| 官方 `R93W5M2Probe` 800×600，无 CLI locale 覆盖，`-NoBuild` | exit0；**126/0**；24 PNG；window=(800,600) visible=800x600 | `work\runs\w5r13vis_m2_800\run.log:2406`（2973 行；SHA256 `B965B0A6…89E7C28`） |
| 官方 `R93W5M2Probe` 1280×720-Wide，同 DLL，`-NoBuild` | exit0；**126/0**；24 PNG；window=(1280,720) visible=1066x600 offset=(133,0) | `work\runs\w5r13vis_m2_1280\run.log:2414`（2977 行；`75F7449D…5DAA5D7`） |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144/0**；VALUES **91/0**；37 PNG；battleHash `9C054AD5209480E2` | `work\runs\w5r13vis_m1_800\run.log:536-537,2425`（`E17A580B…96D6A6`） |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144/0**；VALUES **91/0**；37 PNG；同 digest | `work\runs\w5r13vis_m1_1280\run.log:536-537,2425`（`CEF609C0…62BCF2`） |
| 独立自然钟 `W5Review13VisualProbe` 800×600 | exit0；**18/0**；4 PNG | `runs\w5r13vis_natural_800b\run.log:376`（432 行；`DE39737F…DFF80FC`） |
| 独立自然钟 `W5Review13VisualProbe` 1280×720-Wide | exit0；**18/0**；4 PNG | `runs\w5r13vis_natural_1280\run.log:378`（434 行；`522776D8…66C1AA`） |
| 独立自然钟 `W5Review13VisualProbe` **1600×900-Wide（新窗）** | exit0；**18/0**；4 PNG；window=(1600,900) visible=1066x600 offset=(133,0) scale=1.501 | `runs\w5r13vis_natural_1600\run.log:378`（434 行；`57A78FEA…97397FF`） |
| **新视觉 / 坐标 / 宽屏产品 FAIL** | **0** | — |

## 1. 只读边界 / HEAD / R102 改动范围

- 开工与报告落盘前 `git status --short` 为空（落盘后只多本报告）；审定 HEAD `86b75bf`。`git diff 34c01f6..86b75bf --stat` 仅 `LevelRuntime.Advance.cs`、`LevelScene.SeedChooser.cs`、`LevelScene.cs`、`R93W5M2Probe.cs`、docs 与 R101 更正；无数据/资源/旧关改动。
- 复核 R102 关键链路：`LevelRuntime.Advance` 现在只在 `Phase==Lost` return，Chooser 仍推进同一 `_clock`（`src\Level\LevelRuntime.Advance.cs:15-27`）；`Step()` 在 Chooser 只 `StepChooserPreviewActors()` 后 return，不 `Tick++`/Bridge.Tick/波次（`:46-57`）；`StepChooserPreviewActors` 只遍历 `_previewHandles` 且 `IsPreview`、调用 `ActorSimulation.StepPreviewClock`（`:33-43`；`src\Actors\ActorSimulation.cs:227-232`；`BungeeComponent.cs:224-233`）。
- `LevelScene._Process` 仍是先 `AdvanceRuntime(delta)` 再 `UpdateChooserClock(delta)`（`LevelScene.cs:2862-2865`），`AdvanceRuntime` gate 加入 `!IsChooserStoreOpen`（`:3050`），store 打开时两个钟都冻结；`AdvanceChooserTick` 不再调用 preview（`LevelScene.SeedChooser.cs:432-438`），`_chooserTickAccumulator` 只属于 UI；测试 helper `AdvanceChooserForTest` 仍逐 tick 手动推进 preview（`:474-486`），官方 R101 manual 段保持。
- 源事实沿用上轮已复核：`Zombie.cpp:1391` CUTSCENE `mAltitude = PvzpAnimateCurve(200,0,mPhaseCounter,40,0,CURVE_SIN_WAVE)` 完整 0..80；`Board.cpp:4981,5661,5721` 每个 100Hz Board::Update 仍 `UpdateGameObjects`；原版只有一个 Board 时钟。R102 后 preview 只随该单一 SimClock 走，符合该源规则。
- 本席只读主仓：未改 production/test/data、未 commit；所有 scratch probe、runner、日志、PNG、appdata 都在仓外 `work\w5-m2-review13-visual-r141` 与 `runs\…`。

## 2. 官方双窗 fresh 复验（R102 + 5-2 UI 视觉）

### 2.1 两窗均 126/0，R102 四条全 PASS

- 800：`R93M2 SUMMARY tag=w5r13vis_m2_800 wide=0 pass=126 fail=0`（`work\runs\w5r13vis_m2_800\run.log:2406`，2973 行；SHA256 `B965B0A64FF9497EFACD429F01219EDA4B9582463FDC8EF30386C8C0A89E7C28`）。
- 1280-Wide：`...wide=1 pass=126 fail=0`（`:2414`，2977 行；SHA256 `75F7449D1E3951D97A54CB238AF451A14B26FDA857981873AE3A8A9055DAA5D7`）；`run.log:15` window=(1280,720) visible=1066x600；`WIDESCREEN attach root=LevelScene position=(133,0) size=(800,600) visible=(1066,600)`。
- 用 `work\w5-m2-review13-visual-r141\runner-nolocale-r141vis.ps1`（与 R12 视觉同文 nolocale 副本，仅删 `--locale/--lang`；locale 参数 `profile` 不传 CLI），各一次真实 Windows Godot 窗口；`--mute`。没有用 `-Locale en` 原形态（其 CN 段 3 假 FAIL 已 R2–R12 记录，不重跑）。
- R102 实测（`run.log:2325,2401-2403` / `:2333,2409-2411`）：
  - 800：handoff pre `tick423 tl4230 clock26 age24 elapsed423` → post `Phase Chooser tick425 tl4250 clock28 age26 elapsed425 timer157 alt1`，`dClock=2 dElapsed=2`；继续 chooser 后 `final clock59 age58 elapsed456 timer126 alt11`，`framesAfter=18 chooserAgeDelta32 simClockDelta31`，invariant true；manual30 `age58→88 elapsed456→486 clock59→59`。
  - 1280-Wide：pre `tick424 tl4240 clock27 age25 elapsed424` → post `tick425 tl4250 clock29 age27 elapsed426 timer156 alt1`，`dClock=2 dElapsed=2`；final `clock60 age59 elapsed457 timer125 alt12`，invariant true；manual30 `age59→89 elapsed457→487 clock60→60`。
  - 两窗断言原文均为 `elapsed==397+SimClock.Tick` 每帧成立、`runtime Tick/Timeline/Battle frozen`、manual chooser30 后 SimClock.Tick 冻结；正是 R12 DATA/MECH FAIL 的回归点，本轮 fresh 通过。

### 2.2 5-2 UI 截图：同 R12 逐字节 24/24，无画面回归

- 官方 24 PNG/窗（`00_intro_roof_street_preview` … `22_r100_ordinary_bucket_tooltip`）。与 R12 官方 `work\runs\w5r12vis_m2_noloc_800` / `…_1280` 全 24 张 SHA256 **24/24 相同**（`work\w5-m2-review13-visual-r141\compare12.txt`）。R102 只改自然交接/实时路径，官方确定性截图不变与预期一致；不把“逐字节同 R12”本身当作 R102 正确性 oracle（R102 由 §2.1 时间数字与 §3 自然钟证明）。
- 目检：800 与 1280-Wide 的 00 intro 屋顶街景/屋名完整、01 chooser34 含 FLOWER_POT 末位且无 KERNEL_PULT（宽屏面板左锚/预览在右）、04a SUN 警告框/暗幕跨全宽（1280 无漏边）文字完整、05 选 6 后 FLOWER_POT 进 bank；800 另目检 06 20盆4列、07 bought-pot+cabbage、12 CN 警告两行完整、16 KERNEL_PULT 真实 Cornpult 图与2×包、17 Bucket tooltip、21 Bungee 源锚 tooltip；1600 新窗另目检自然 low/高 tooltip 图。其余官方图与 R12 逐张 hash 相同且官方 PASS；未声称逐张目检全部24张。锚点/几何（modal 全宽、tooltip 位置）与 R12 相同。

### 2.3 5-1 边界（两窗）

- 800 `run.log:536`：`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:537 battleHash=9C054AD5209480E2 battleLen=1068`；`:2425 pass=144 fail=0`。
- 1280-Wide 同 VALUES/Hash 与 144/0（SHA 见 §0 表）；两窗同 digest，无 5-1 回归。

## 3. 新角度：真实 `_Process` 自然单钟 + 新 1600×900 Wide 窗口

### 3.1 方法与只读保证

- 以 R12 视觉 scratch `work\w5-m2-review12-visual-r141\scratchproj` 复制出 `work\w5-m2-review13-visual-r141\scratchproj`，把主仓当前 `src` 全量覆盖后逐文件 SHA256：主仓 1312 个非 bin/obj 文件 **0 mismatch**。仅 scratch（不在主仓）新增 `src\Dev\W5Review13VisualProbe.cs/.tscn`、runner；未改主仓 production/test；未运行 R12 旧全链 probe。
- 探针：fresh 5-2（profile Level42/finished=false/34 plants解锁、SHOVEL），新 seed **20261313**，真实窗口（display=Windows）。整体流程：`Engine.TimeScale=0` 构造后 `rt.SeekTo(3970)` → **设置 `Engine.TimeScale=1`，此后只 `await ProcessFrame`**，不调用任何 `SeekTo/Step/AdvanceChooserForTest/SettleChooserForTest`。直到自然 `Phase Chooser`、继续跑到 chooser age ≥ handoff age+330（覆盖完整高度周期）或 reentry 后停。
- 每帧只读 `Phase/_chooserUiPhase/rt.Tick/TimelineTick/BattleTick/_chooserAgeTicks/SimClock.Tick+Alpha/BungeeAnimElapsed/StateTimer/Altitude/BungeeAnimProgress`；独立 oracle 不使用产品 `PreviewZombieScreenRect/PreviewZombieHitIsBetter`，照源常量为每只预览 `bungee(-20,22,110x94)` / 普通 `(36,0,42x115)`、世界 `y=actorY-altitude`、严格 `max actorY` 重写；逐帧对 Bungee 四边（含 ±1）、内部、world(940,50)/(1025,160)/(997,99)/(997,170)、(bx+55,1/2/599)、等 16 点与 `ChooserPreviewZombieAt` 对比。
- 视觉证据：冻结时刻用 `GetViewport().GetTexture().GetImage()` 取真实窗口截图；800×600 / 1280×720-Wide / 1600×900-Wide 都实际产生 screenshot 并读取像素。真实指针使用 `Input.ParseInputEvent(InputEventMouseMotion)`，并用 `Input.WarpMouse` 把 OS 光标放到同一 Q 以消除 R12 OBS-12-V-01 的 OS 光标覆盖夹具；逐帧 `_chooserPointer` 未偏离 Q（reasserts=0）。
- 注：首次 800 跑（`runs\w5r13vis_natural_800`，保留日志 `first-run-threshold-only-fail.log`）唯一 raw FAIL 是本席 oracle 阈值 `hitChecks>3000` 写高了：实际 hitChecks=2832、mismatch=0、hitOracleFrames=176；把阈值改为 `hitChecks>=2000` 后重跑得 `w5r13vis_natural_800b` 18/0，逻辑/断言目标未变，不计产品 FAIL；1600/1280 同样 18/0。记录在此以免把 raw fail 隐藏。

### 3.2 三窗实测（同一 scratch 构建 0 errors / 163 warnings；`scratch-build.log` SHA `5B9E9C01…`）

| 窗 | window / visible / offset / scale | handoff 前→后（同帧） | 全程帧不变量 | 高度范围 | 独立 hit oracle | low→high截图差异 | 高高度真实 tooltip | 静止 Q clear → re-entry |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 800×600 | 800x600 / 800x600 / (0,0) / 1 | i14 tick423 clock26 age25 elapsed423 → i15 tick425 clock28 age26 elapsed425；dClock2=dElapsed2，dAge1 | 192 帧，invariantBad0 deltaBad0；final elapsed723 clock326 age325 | 59 distinct，0..80，含0/40/80 | 176 帧×16=**2816**，mismatch **0** | diffPx **2820**，bbox (550,0)-(690,228) | Q=(605,2)，tip=(560,50,100,27) | clear alt69 → reentry alt70，reasserts0 |
| 1280×720-Wide | 1280x720 /1066x600 / (133,0) / 1.201 | i14 tick423 clock26 age25 elapsed423 → i15 tick425 clock28 age27 elapsed425；dClock2=dElapsed2，dAge2 | 194 帧，invariantBad0 deltaBad0；final elapsed726 clock329 age327 | 73 distinct，0..80，含0/40/80 | 178 帧×16=**2848**，mismatch **0** | diffPx **4224**，bbox (962,0)-(1150,274) | Q=(738,2)，tip=(693,50,100,27)，cam247 | clear alt69 → reentry alt72，reasserts0 |
| **1600×900-Wide（新窗）** | 1600x900 /1066x600 / (133,0) / **1.501** | i14 tick423 clock26 age25 elapsed423 → i15 tick425 clock28 age26 elapsed425；dClock2=dElapsed2，dAge1 | 194 帧，invariantBad0 deltaBad0；final elapsed725 clock328 age327 | 72 distinct，0..80，含0/40/80 | 178 帧×16=**2848**，mismatch **0** | diffPx **6590**，bbox (1203,0)-(1437,344) | Q=(738,2)，tip=(693,50,100,27)，cam247 | clear alt69 → reentry alt72，reasserts0 |

（以上三窗完整日志行见 `runs\w5r13vis_natural_{800b,1280,1600}\run.log` 的 `R13V ENV/FRAME/PASS`，各 432/434/434 行；SHA 见 §0。）

### 3.3 关键读数（每窗均 PASS，摘 800b / 1280 / 1600 代表行）

- **S0 窗口**：800 ENV window=800x600 visible=800x600 offset=(0,0) scale=1；1280 ENV window=1280x720 visible=1066x600 offset=(133,0) scale=1.201；1600 ENV `window=1600x900 requested=1600x900 visible=1066x600 expectedVisible=1066.667x600 offset=(133,0) scale=1.501 wide=True display=Windows`。三窗 `scene.Position==ContentOffset`（S2）；新 1600 窗的 800 内容居中：logical offset133，物理 1.501 倍，无拉伸/裁切，截图 `w5r13vis_natural_1600_00_natural_low_alt.png`（1600×900）与 `..._02_natural_high_alt_tooltip.png` 目检完整。
- **S3 baseline**：三窗 `phase=Intro tick=397 tl=3970 clock=0 elapsed=397 timer=198 alt=37 age=0`，previews=11，Bungee@(950,50)，camera800=380 / wide=247；handoff 不是人工入口，全部帧为 `await ProcessFrame`。
- **R13-A**（800b `run.log:369`；1280 `:371`；1600 `:371`）：handoff 前均 `tick423 clock26 age25 elapsed423`；后 800b/1600 `tick425 clock28 age26 elapsed425`（dAge1），1280 `tick425 clock28 age27 elapsed425`（dAge2）；三窗共同 `dClock=dElapsed=2`，且 post `elapsed==397+clockTick`。post tick固定425、tl4250、battle0。
- **R13-B**：800b 192帧、1280/1600 各194帧（含冻结与reassert帧）逐帧 `elapsed==397+SimClock.Tick` 与 `Δelapsed==ΔSimClock.Tick` 均 `invariantBad=0 deltaBad=0`；终态 `elapsed 723/726/725` 对应 `clock 326/329/328`，无上轮 1–2 tick 永久领先。
- **R13-C**：高度 distinct 59/73/72，min0 max80，均见 0/40/80；最终仍 `Phase Chooser/Interactive`、`rt.Tick=425`、`Timeline=4250`、`BattleTick=0`、`ChooserSelected.Count=0`，chooser UI age 独立从 26→325 / 27→327 / 26→327 增长；无 gameplay 复活。
- **R13-D**：natural states 独立 oracle：800b **176帧 2816点 0 mismatch**；1280/1600 各 **178帧 2848点 0 mismatch**（含 top<0 的 high-alt 边界点）。
- **R13-E low**：首帧 alt≤2 时（800b alt2@age36、1280 alt2@age37、1600 alt2@age36）：独立模型与 `ChooserPreviewZombieAt(Q)` 均 null；真实指针在 Q 时 `_chooserLastTooltipRect=(0,0,0,0)`。
- **R13-F/G**：首 high alt≥70 时 800b/1280/1600 均 alt70@age123；独立 oracle 判 Q 属 BUNGEE_ZOMBIE；低→高真实截图 diff 分别 2820/4224/6590 个采样像素，bbox 分别落在 Bungee 区域（上缘含 y0 因 alt70 时 rect top=2，接近屏顶；符合 `y=50-alt+22` 源公式）。物理截图已目检：800b 低 alt2 的 Bungee 完整在右上、高 alt70 的 Bungee 升到顶部仅余一小段，1600 宽屏同状态。
- **R13-H 高 alt 真实 hover**：三窗 `_chooserPointer` 均 ≈Q（800=(605,2)；1280=(737.289,1.667) vs Q(738,2)；1600=(737.789,2) vs Q(738,2)；wide 残差≤0.711px 来自 WarpMouse/窗口像素取整，仍 <1px 且点完全在 Bungee rect 内），tooltip 均为 `(560,50,100,27)` / wide `(693,50,100,27)`，同源 special top=actorY50、per-type rect 中心 x=605/738+5-50=560/693，全在 WsSpan（800:0..800；wide:-133..933）且不裁切。
- **R13-I/J 静止指针自动清/重现**（补 R12 OBS-12-V-01）：三窗 high alt hover 后保持指针不动并恢复自然钟；800b 首次 expected-null 状态 `alt69@age170` 时 `tip=(0,0)`；随后自然周期回到 `alt70@age323` 时 `tip=(560,50,100,27)` 重现。1280/1600：clear alt69 → reentry alt72，tip 回 `(693,50,100,27)`。全程 `reasserts=0`，即无需重发 motion；说明上轮未能拿到的“静止指针下 Bungee 自动移出→tooltip 清空→再入→tooltip 重现”已由新探针 clean 实测覆盖。

### 3.4 非产品观察（不计 FAIL）

- **OBS-13-V-01（探针/取整）**：wide 两窗指针经 `Input.WarpMouse` 后本地坐标残差 0.711px / 0.789px（1280/1600），是 `window.X/visible.X` 的整数像素取整；仍在 110×94 Bungee rect 与 tooltip 命中内，与 R9 的 0.326px 取整同类、非产品缺陷。800 精确 (605,2)，三窗 `reasserts=0`。
- 不再保留 R12 OBS-12-V-01 作为未知：本轮用 WarpMouse 对齐 OS 光标后 clean 通过；“未用真实 OS 鼠标手势、只用 Input.ParseInputEvent/WarpMouse”的边界见 §4。

## 4. 诚实边界 / 未做（不计 PASS）

- 未改 production/test、未 commit；主仓只新增本报告。scratch 的 probe/runner/日志/PNG/appdata 均在仓外。
- 本席只做视觉/坐标/宽屏：未 fresh 跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（不拿作者数字冒充）；未做音频听感；未自然打穿 20 波（官方探针确定性清场到奖励；独立探针只到 chooser 完整周期）；未验 W5 finished replay/pool49（deferred）；未重扫 pre-4-1/W4 旧全量。
- 未跑 HD / 全屏 / 其它非默认窗口（1600×900 Wide 为本轮唯一新窗）；官方 CN 警告为既有 CN 截图，未另做 CN 动态全链；未跑 R12 的旧全链 `W5Review10VisualProbe`（仅用其 scratch 复制源，主要时间用于 R102 自然交接验证）。
- 所有“真实指针”经 `Input.ParseInputEvent`/`Input.WarpMouse` 进入真实 Windows Godot 窗口的输入管线；未做人工 OS 桌面鼠标手势。除 `--mute` 外未改音频。
- 独立探针为 R13 新写、只在 scratch：不是从零重写全游戏；其 source oracle 独立于产品 rect/alt helper，但沿用 R100/R101/R12 已核源常量（Bungee rect/offset/altitude）。

## 5. 复现命令 / 证据索引

```powershell
# fresh build (both incremental and rebuild logs)
dotnet build D:\all\项目\PVZGodotZP\PVZGodotZP.sln -c Debug --nologo
dotnet build D:\all\项目\PVZGodotZP\PVZGodotZP.sln -c Debug --nologo -t:Rebuild
# official R93/R49 dual-window (no --locale/--lang overrides; profile locale)
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r13vis_m2_800 -Locale profile -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r13vis_m2_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r13vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\runner-nolocale-r141vis.ps1 -Tag w5r13vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# independent natural-clock visual probe (scratch; built 0 errors / 163 warnings)
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\run-scratch13vis.ps1 -Tag w5r13vis_natural_800b -Resolution 800x600 -NoBuild -TimeoutSec 180
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\run-scratch13vis.ps1 -Tag w5r13vis_natural_1280 -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 180
pwsh -NoProfile -File work\w5-m2-review13-visual-r141\run-scratch13vis.ps1 -Tag w5r13vis_natural_1600 -Resolution 1600x900 -Wide -NoBuild -TimeoutSec 180
```

| 证据 | 关键值 / 路径（相对 `D:\all\项目\DSH工作区`） |
| --- | --- |
| 官方 5-2 双窗 | `work\runs\w5r13vis_m2_800\run.log`（2973 行，SUMMARY 在 2406；SHA `B965B0A6…89E7C28`）；`work\runs\w5r13vis_m2_1280\run.log`（2977 行，SUMMARY 在 2414；SHA `75F7449D…DAA5D7`）；各 24 PNG |
| 官方 5-1 边界双窗 | `work\runs\w5r13vis_m1_800\run.log:536-537,2425`（144/0，VALUES91/0）；`...1280\run.log` 同号；各 37 PNG；digest `9C054AD5209480E2`；SHA `E17A580B…96D6A6` / `CEF609C0…62BCF2` |
| 主构建 | `work\w5-m2-review13-visual-r141\build-rebuild.log`：241 warnings / 0 errors / 12.89s，SHA `89B670A2…98A6CD6`；增量 `build.log` SHA `3446F285…04766E5` |
| 独立自然钟三窗 | `runs\w5r13vis_natural_800b\run.log`（432行；SHA `DE39737F…DFF80FC`；R13-A/B at :369-374；SUMMARY :376）；`...1280\run.log`（434行；`522776D8…66C1AA`；:371-378）；`...1600\run.log`（434行；`57A78FEA…97397FF`；:371-378）；各4 PNG |
| 独立关键图（800b） | `runs\w5r13vis_natural_800b\w5r13vis_natural_800b_00_natural_low_alt.png`（alt2@age36）；`..._01_natural_high_alt.png`（alt70@age123）；`..._02_natural_high_alt_tooltip.png`（alt70 Q hover，tip `560,50,100,27`）；`..._03_natural_reentry_tooltip.png`（alt70@age323 重入） |
| 独立关键图（1600新窗） | `runs\w5r13vis_natural_1600\w5r13vis_natural_1600_00_natural_low_alt.png`（1600×900，low）；`..._02_natural_high_alt_tooltip.png`（1600×900，high tip `693,50,100,27`）；已目检 |
| 独立探针 / runner hashes | `work\w5-m2-review13-visual-r141\scratchproj\src\Dev\W5Review13VisualProbe.cs` SHA `EE6EA6BF…652B66`；`run-scratch13vis.ps1` `7DD50E4C…56F5E5`；`runner-nolocale-r141vis.ps1` `6D0B2386…F9DBBFF`；`scratch-build.log` `5B9E9C01…C0D4D8`；首跑阈值日志 `first-run-threshold-only-fail.log` `BB1E8431…639CB1A` |
| 截图一致性 | `work\w5-m2-review13-visual-r141\compare12.txt`：800 24/24、1280 24/24 与 R12 官方 SHA同；hash manifest `evidence-hashes.txt` |
| 主仓源码锚 | `src\Level\LevelRuntime.Advance.cs:15-27,33-43,46-57`；`src\Level\LevelScene.cs:2862-2865,3050`；`src\Level\LevelScene.SeedChooser.cs:403-430,432-438,474-486,1599-1653`；`src\Actors\ActorSimulation.cs:227-232`；`src\Actors\BungeeComponent.cs:213-233`；`src\Core\SeedChooserLayout.cs:93-97,377-403`；`src\Dev\R93W5M2Probe.cs:578-607` |
| 原版锚 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Zombie.cpp:1391`；`Lawn\Board.cpp:4981,5661,5721`；`PvZpLib\PvzpCommon.cpp:341-384`；`PvZpLib\PvzpCommon.h:119-140,180` |

**最终判定：W5-M2 第十三轮视觉 / 坐标 / 宽屏席，审定 HEAD `86b75bf`，首通范围：产品级 PASS；新视觉 / 坐标 / 宽屏 FAIL = 0。** R102 单一 SimClock 交接修在官方双窗 126/0 与本席独立 800/1280/1600×900-Wide 自然 `_Process` 探针各 18/0 上均复验成立；5-1 边界双窗 144/0；5-2 UI 截图 24/24 与 R12 一致且目检无新问题；上轮 OBS-12-V-01 静止指针 clear/re-entry 覆盖边界本轮已补齐。仓内只新增本报告；未改 production/test、未 commit。
