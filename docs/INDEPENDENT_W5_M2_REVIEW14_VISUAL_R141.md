# W5-M2 第十四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-m2-review14-visual`（未参与 W5-M1/M2 制作）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-m2-review14`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`65dfca740c00ba356f9a3ca5e1384160f4740a67`（`65dfca7`，R103 chooser UI 逻辑钟修复）。开工 `git status --short` 为空；落盘前只有另席未跟踪的 `docs/INDEPENDENT_W5_M2_REVIEW14_DATA_R141.md`（非本席改动）。本席只读 production/test/data，未 commit，仓内只新增本文件。仓外证据根=`D:\all\项目\DSH工作区`（下文未写全路径的均相对此根）。
> 已读/核对：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` 首通/replay deferral、5-1/5-2、屋顶预设花盆/预览/坐标行；`docs/W5_M2_R93..R103.md` 关键内容（R100–R103 全文）；`docs/INDEPENDENT_W5_M2_REVIEW1..13_{VISUAL,DATA,MECH}_R141.md` 逐轮头部/结论/FAIL 摘要（R13 三席中的 VISUAL 全文、MECH §0–§1）；`docs/W5_M1_R49..R93.md` 各轮标题/结论速览。
> 范围：只验 5-2 / 5-1 边界 / R103 近期改动；首通范围；W5 finished-adventure replay 按 W5_SCOPE/R96 明确 deferred，不重开；不重扫 4-1 前与第四大关旧全量。

## 0. 结论（先给 lead）

**PASS（产品级）— 审定 HEAD `65dfca7`、W5-M2 首通范围内，视觉 / 坐标 / 宽屏未发现新的产品 FAIL；新 FAIL = 0。**

- 官方 `R93W5M2Probe` fresh 双窗各 **131 pass / 0 fail**（各 24 PNG），含 R103 新增 5 条。R103 的 hitch 帧序（0.05s 跨 4000 → 到 4240 → 4250）双窗均为：4020 age=2 SlidingIn；4240 age=24 SlidingIn 且从未 SlidingOut/None/二次 Begin；4250 PhaseChooser + UI Interactive age=25 同一逻辑 tick。变量 TimeScale/jitter 双窗均 `age == clock-3`、chooser+30 `ageΔ == clockΔ`、`earlyInteractive=0`、Interactive 仅进入一次。
- 官方 `R49W5M1Probe` 5-1 边界双窗各 **144 / 0**、VALUES **91 / 0**、battleHash 同 `9C054AD5209480E2` len1068、potCount=25；无 5-1 边界回归。
- 新角度：**全新 seed 20261314** 的独立 scratch 自然 `_Process` 探针（三窗各 **23 / 0**，前 13 轮未用过该 seed）＋ **1920×1080 Wide 新窗口**（R13 最大到 1600×900，本轮首次到 1920×1080；2560×1440 桌面上实测 window=1920x1080 / visible=1066x600 / offset=(133,0) / scale=1.801）。三窗均：R13-MECH-01 触发帧序不再 false SlidingOut；自然可变 TimeScale 首帧 hitch 后全 222 帧 `Age == SimClock.Tick - 3` 无例外；独立 source per-type rect + strict max-mY hit oracle **10288 点 0 mismatch**；Bungee alt 全程 min0/max80（含 0/40/80）、低→高像素差可见、真实 tooltip 位置正确、静态指针自动 clear/re-entry 全程 `reasserts=0`。
- 官方 24 PNG/窗 与 R13 官方逐张 SHA256 **24/24 相同**；5-1 官方 37 PNG/窗 与 R13 **37/37 相同**。已目检 800/1280 官方 `01_chooser34_flowerpot`、`04a_start_sun_warning_modal` 以及 1920 新窗自然 low / high / high-tooltip 图：FLOWER_POT 末位卡、34 张池、SUN 警告框/暗幕跨全宽、宽屏左面板/右预览、Bungee 升至顶部与 tooltip 均完整，无新错位、裁切、残影或宽屏边带异常。

| 本轮 fresh 检查 | 结果 | 证据（相对 DSH工作区） |
| --- | --- | --- |
| 主仓增量 Debug build | exit0；0 warnings / 0 errors；3.25 s | `work\w5-m2-review14-visual-r141\build.log`（SHA256 `E2CEDA47…BF7734`） |
| 主仓 full Debug rebuild | exit0；0 errors / 242 warnings；14.00 s | `work\w5-m2-review14-visual-r141\build-rebuild.log`（SHA256 `10C886F6…` 前16） |
| 官方 `R93W5M2Probe` 800×600 | exit0；**131 / 0**；24 PNG；window=(800,600) visible=800x600 | `work\runs\w5r14vis_m2_800\run.log:2703`（3358 行；SHA256 `BF034FFD…F6941C`） |
| 官方 `R93W5M2Probe` 1280×720-Wide | exit0；**131 / 0**；24 PNG；window=(1280,720) visible=1066x600 offset=(133,0) | `work\runs\w5r14vis_m2_1280\run.log:2711`（3364 行；SHA256 `177CB6F6…1D25775`） |
| 官方 `R49W5M1Probe` 5-1 边界 800×600 | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG | `work\runs\w5r14vis_m1_800\run.log:536-537,2425`（3094 行；SHA256 `73AEF10C…4922B0`） |
| 官方 `R49W5M1Probe` 5-1 边界 1280×720-Wide | exit0；**144 / 0**；VALUES **91 / 0**；37 PNG；同 digest | `work\runs\w5r14vis_m1_1280\run.log:536-537,2425`（3091 行；SHA256 `D1036E19…DAAF93`） |
| 独立 scratch 自然钟 `W5Review14VisualProbe` 800×600（seed 20261314） | exit0；**23 / 0**；4 PNG | `runs\w5r14vis_natural_800b\run.log:577`（683 行；SHA256 `0CE9622C…572E63B`） |
| 独立 scratch 自然钟 1280×720-Wide | exit0；**23 / 0**；4 PNG | `runs\w5r14vis_natural_1280\run.log:575`（681 行；SHA256 `57075EFC…EA9D5D2`） |
| 独立 scratch 自然钟 **1920×1080-Wide（本轮新窗）** | exit0；**23 / 0**；4 PNG；window=(1920,1080) visible=1066x600 offset=(133,0) scale=1.801 | `runs\w5r14vis_natural_1920\run.log:577`（683 行；SHA256 `8689CDBD…15F4FD5`） |
| **新视觉 / 坐标 / 宽屏产品 FAIL** | **0** | — |

## 1. 只读边界 / HEAD / R103 改动核对

- 开工时 `git status --short` 为空；HEAD=`65dfca740c00ba356f9a3ca5e1384160f4740a67`。`git diff --stat 86b75bf..65dfca7` 的源码只涉及 `src\Level\LevelScene.SeedChooser.cs`（+34/-9）、`src\Level\LevelRuntime.cs`（+3）、`src\Dev\R93W5M2Probe.cs`（+75）；其余是 R13 三份 review、R102 顶部指针与本轮 R103 报告。无 data/资源/旧关改动。
- `src\Level\LevelRuntime.cs:366` 新增只读 `SimulationClockTick => _clock.Tick`（唯一 100Hz logical 钟，Chooser 中继续由 R102 preview-only Step 推进）。
- `src\Level\LevelScene.SeedChooser.cs:203-212`：`BeginChooser` 的 natural 入口（`SimulationClockTick>0` 且 `(Intro&&ChooserSlideOnDue)||Chooser`）按 `TimelineTick` 算自 4000 起经过的逻辑 tick `clamp((TimelineTick-4000)/10,0,25)`，置 `_chooserUiClockTick = SimulationClockTick - elapsed`；因此 4020 帧只补 2 而不是整帧 5。`UpdateChooserClock`（`:422-454`）不再使用帧 delta 累加器，`targetTick = _runtime.SimulationClockTick`、`ticks = targetTick - _chooserUiClockTick`（`:447-454`），`_chooserTickAccumulator` 已删除；paused/store/almanac/resume gate 保留。
- 安全分支 `:429-440` 只在 `_runtime.ChooserConfirmed || Phase is LawnLay/ReadySetPlant/Battle/Won/Lost` 时把 Interactive → SlidingOut；`Phase==Intro` 不再当作离场证据。手动 `AdvanceChooserForTest` 仍每 Interactive tick 显式推 preview（R102 手动入口保持）。
- 原版源锚复核：`work\pvz_research\_src\PvZ-Portable\src\Lawn\Board.cpp:5659-5661`（`UpdateGame` 仍 `UpdateGameObjects`）、`:5721-5729`（同一 `Board::Update`）；`Lawn\Zombie.cpp:1389-1396`（CUTSCENE `mAltitude` 曲线；R101 已核 sin 完整 0..80，本轮未改）。没有第二个预览钟或第二个 chooser UI 积累器。
- 本席只读主仓：未改 production/test/data、未 commit；所有 scratch probe / runner / 日志 / PNG / appdata 都在仓外。scratchproj 由 R13 visual scratch 复制后把主仓现 `src` 全量覆盖：主仓 `src` 1312 个非 bin/obj 文件在 scratch 中按 SHA256 全部存在（missing=0）；scratch 多出的 16 个文件仅为旧 scratch probe 与本轮新 `W5Review14VisualProbe.cs/.tscn`。

## 2. 官方双窗 fresh 复验（R103 + 5-2 UI 视觉）

### 2.1 两窗均 131/0；R103 五条全 PASS

- 800：`R93M2 SUMMARY tag=w5r14vis_m2_800 wide=0 pass=131 fail=0`（`run.log:2703`；PASS 行 131、FAIL 行 0；24 PNG）。
- 1280-Wide：`R93M2 SUMMARY tag=w5r14vis_m2_1280 wide=1 pass=131 fail=0`（`:2711`；24 PNG）；`run.log:27` 的 `WIDESCREEN attach root=LevelScene position=(133,0) size=(800,600) visible=(1066,600)`；800 同 line 27 为 position=(0,0) visible=(800,600)。
- **R103 固定 hitch 帧序** 两窗同值（800 `:2480-2484`；1280 `:2488-2492`）：`_Process(0.05)` 后 timeline=4020/rtTick=402/clock=5/elapsed=402/UI SlidingIn age=2；再 `17×0.01→0.04→0.01` 停在 timeline=4240/rtTick=424/clock=27/elapsed=424/UI SlidingIn age=24、`badUi=false mono=true entries=0 invariant=true`；再 +0.01 到 4250：PhaseChooser/Tick425/Timeline4250/Battle0、UI **Interactive age=25**、`entries=1`、elapsed=425。全程从未 SlidingOut / None / 第二次 Begin。
- **R103 变量 TimeScale/jitter（真实 ProcessFrame）**：800 `:2699` frames=12、trans clock=31 age=28 elapsed=428、final clock=63 age=60 clockΔ=32=ageΔ、entries=1、invariant=true（`:2700`）；1280 `:2707` frames=11、trans clock=28 age=25 elapsed=425、final clock=59 age=56 clockΔ=31=ageΔ、entries=1、invariant=true（`:2708`）。两窗均 `bad=false`、`mono=true`、PhaseChooser 首帧 UI Interactive、`elapsed==397+SimClock.Tick`、无 SlidingOut/None/重开。
- 稳定自然交接 R102 段（`R93M2 PASS R102 ...`）仍全 PASS（在 131 条内）；R96–R101 的 rect/tooltip/hover/警告等旧检查均保留在 131 条内全部通过。

### 2.2 5-2 UI 截图：同 R13 逐字节 24/24，无画面回归

- 官方 24 PNG/窗（`00_intro_roof_street_preview` … `22_r100_ordinary_bucket_tooltip`）。与 R13 官方 `work\runs\w5r13vis_m2_800` / `…_1280` 逐张 SHA256 **24/24 相同**（`work\w5-m2-review14-visual-r141\compare13.txt`：files=24 same=24 diff=0 missing=0，两窗都是）。R103 改的是自然/实时时钟，官方确定性截图不变符合预期；不把 hash 相同本身当 R103 正确性 oracle（由 §2.1 数字与 §3 自然探针证明）。
- 本轮目检：800 与 1280-Wide `01_chooser34_flowerpot`（左面板/右预览、FLOWER_POT 末位卡且总池 34、宽屏面板左锚）、`04a_start_sun_warning_modal`（英文两行警告完整、暗幕跨全宽、YES / Re-pick 按钮与文字居中、1280 无漏边）、1920 新窗自然 low/high/high-tooltip 三图（详见 §3.5）。其余官方图与 R13 逐张 hash 相同且 R13 已目检；未声称本轮逐张目检全部 24 张。

### 2.3 5-1 边界（两窗）

- 800 `run.log:536`：`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；`:537` `battleHash=9C054AD5209480E2 battleLen=1068`；`:2425` `pass=144 fail=0`。
- 1280-Wide 同 VALUES / digest / 144/0（SHA 见 §0）；两窗同 hash；37 PNG/窗与 R13 官方 **37/37 相同**。无 5-1 边界回归。

## 3. 新角度：新 seed 20261314 + 自然 TimeScale=8 起始 hitch + 新 1920×1080 Wide

### 3.1 方法与只读保证

- scratch=`work\w5-m2-review14-visual-r141\scratchproj`（R13 visual scratch 复制 + 主仓 HEAD `src` 覆盖；仅 scratch 内新增 `src\Dev\W5Review14VisualProbe.cs/.tscn`，runner=`run-scratch14vis.ps1`；scratch build exit0、165 warnings / 0 errors / 12.37 s，SHA `009C26E5…`）。未改主仓源码、测试、数据。
- fresh 5-2（profile Level42/finished=false/34 plant 解锁+SHOVEL；新 seed **20261314**）。真实 Windows Godot 4.8 窗口 `DisplayServer.GetName()=Windows`。整体：`Engine.TimeScale=0` 构造 → `rt.SeekTo(3970)`（baseline: PhaseIntro/Tick397/TL3970/clock0/elapsed397）→ 设置 TimeScale 后只走真实 `await ProcessFrame`（除纯确定性 A 段用直接 `_Process(delta)` 注入指定帧序）。
- 每帧只读：`Phase/_chooserUiPhase/_runtime.Tick/TimelineTick/BattleTick/_chooserAgeTicks/SimClock.Tick+Alpha/BungeeAnimElapsed/StateTimer/Altitude/BungeeAnimProgress`。独立几何 oracle 不使用产品 `PreviewZombieScreenRect/PreviewZombieHitIsBetter`：照源常量重建 Bungee `(-20,22,110x94)`、普通 `(36,0,42x115)`、世界 `y=actorY-altitude`、严格最大 actorY；逐帧对 Bungee 四边 + 内部 + 高区/世界带 16 点与 `ChooserPreviewZombieAt` 比较。
- 真实截图：`GetViewport().GetTexture().GetImage()` 保存窗口实际像素；物理像素差异只在低/高 alt 的预览带比较。真实指针：`Input.ParseInputEvent(InputEventMouseMotion)`（并 `Input.WarpMouse` 对齐 OS 光标）进入真实窗口输入管线；静止 Q 段不重发 motion。

### 3.2 A 段：直接重放 R13-MECH-01 的触发帧序（三窗相同，per-window PASS）

`SeekTo(3970)`，TimeScale=0，直接 `Call(scene,"_Process",delta)` 依次 0.05 → 17×0.01 → 0.04 → 0.01 → 0.01：

| 帧 | 三窗共同实测 | 判定 |
| --- | --- | --- |
| baseline | Intro / Tick397 / TL3970 / clock0 / elapsed397 / UI None | 起点正确 |
| `_Process(0.05)` → 4020 | Intro / Tick402 / TL4020 / clock5 / elapsed402 / UI **SlidingIn age=2**（不是整帧 5） / `rt.SimulationClockTick==clock.Tick==5` / `bad=false inv=true` | R14-K1 PASS |
| 17×0.01→0.04→0.01 → 4240 | Intro / Tick424 / TL4240 / clock27 / elapsed424 / UI **SlidingIn age=24** / `bad=false mono=true entries=0 inv=true`；从未 Interactive/SlidingOut/None/第二次 Begin | R14-K2 PASS |
| 再 +0.01 → 4250 | **PhaseChooser / Tick425 / TL4250 / Battle0 / clock28 / elapsed425 / UI Interactive age=25** / `entries=1 bad=false mono=true inv=true` / `rt.SimulationClockTick==clock.Tick==28` | R14-K3 PASS |

三窗日志：800b `:92-96`、1280 `:92-96`、1920 `:92-96`。这条帧序正是 R13 MECH 的 800c 触发路径（FRAME 011 `ui=Interactive phase=Intro` → FRAME 012 SlidingOut）；HEAD `65dfca7` 实测不再出现 Interactive/Intro 也不再 SlidingOut/关闭/重开。

### 3.3 B 段：真实 ProcessFrame 可变 TimeScale / 首帧 hitch 的自然交接（三窗）

方法：SeekTo3970 后 `TimeScale=0`；自然段每帧按 `[8.0, 1.0, 0.5, 2.5, 1.0, 0.75, 1.5, 3.0, 1.0, 1.25]` 循环设 `Engine.TimeScale`（第一帧 8.0 故意跨过 4000 造多 tick hitch），`await ProcessFrame` 采样；进入 Chooser 后固定 TimeScale=1.0 跑完整个高度周期（首轮探针只改了这个采样顺序/上限，见 §3.6）。

| 窗 | window / visible / offset / scale | firstUi（自然首帧） | 交接 pre → post | frames / final | 全程不变量 | 独立 hit oracle |
| --- | --- | --- | --- | --- | --- | --- |
| 800×600 | 800x600 / 800x600 / (0,0) / 1 | i1 clock13 age10 elapsed410 tick410 tl4100 | i5 tick424 clock27 age24 → i6 tick425 clock28 age25；dClock1=dElapsed1 | 223 / clock392 age389 elapsed789 | invariantBad0 deltaBad0 | 216 帧×16=**3456** 点 0 mismatch |
| 1280×720-Wide | 1280x720 / 1066x600 / (133,0) / 1.201 | i1 clock13 age10 elapsed410 tick410 tl4100 | i6 tick424 clock27 age24 → i7 tick425 clock29 age26；dClock2=dElapsed2 | 221 / clock392 age389 elapsed789 | invariantBad0 deltaBad0 | 213 帧×16=**3408** 点 0 mismatch |
| **1920×1080-Wide（新窗）** | 1920x1080 / 1066x600 / (133,0) / **1.801** | i1 clock12 age9 elapsed409 tick409 tl4090 | i7 tick422 clock25 age22 → i8 tick425 clock30 age27；dClock5=dElapsed5 | 223 / clock391 age388 elapsed788 | invariantBad0 deltaBad0 | 214 帧×16=**3424** 点 0 mismatch |

- `R14-A` 三窗 PASS：自然 handoff 的 `dClock==dElapsed`、post `elapsed==397+SimClock.Tick`、post Tick425/TL4250/Battle0；无多 tick/漏 tick。
- `R14-B` 三窗 PASS：每个自然帧 `elapsed==397+SimClock.Tick` 且逐帧 `Δelapsed==ΔSimClock.Tick`；invariantBad=0 deltaBad=0。
- `R14-C` 三窗 PASS：自然 chooser 内 alt distinct=73/72/73，min0 max80，含 0/40/80；最终仍 PhaseChooser/UI Interactive、rt.Tick425/TL4250/BattleTick0/ChooserSelected0；chooser UI age 与同一 SimClock 同步增长（25→389/26→389/27→388）。
- `R14-L1` 三窗 PASS（**本轮新增的 R103 逻辑年龄不变量**）：从首个 UI 帧起每一帧 `Age == SimClock.Tick - 3`；`Phase==Intro ⇒ Age≤24 且 SlidingIn`；`Phase==Chooser ⇒ Age≥25 且 Interactive`；`earlyInteractive=0`（从未出现 UI Interactive + Phase Intro）、`uiBad=0`（从未 SlidingOut / None / reopen）、`uiInterEntries=1`、`uiMonoBad=0`。800b `:568`（firstUi i1 clock13 age10，frames222，badAgeOrState0 uiBad0 earlyInteractive0 entries1 monoBad0 sawIntro24=True）；1280 `:566` 同（frames220）；1920 `:568`（firstUi clock12 age9，frames222，sawIntro24=False，仍全 0 bad）。
- `R14-L2` 三窗 PASS：首帧 TimeScale=8 的确在 4000 以后/Intro 期间创建 UI（800b/1280 i1 Intro SlidingIn clock13 age10；1920 i1 Intro SlidingIn clock12 age9），且 transition 帧 `Age==ClockTick-3`。这可对照 R13 MECH-01 的 UI 早期领先：本轮从自然首帧起就没有 `ui=Interactive phase=Intro`。

### 3.4 视觉 / 真实 hover 与静止指针周期（三窗）

| 窗 | low alt / 截图 | high alt / 截图 / 像素差 | 真实 tooltip | 静止指针 clear → re-entry |
| --- | --- | --- | --- | --- |
| 800×600 | alt2@age98；Q 处独立 oracle=null、`ChooserPreviewZombieAt`=null、真实 pointer `(605,2)` tip=`(0,0,0,0)` | alt71@age187；low→high diffPx **3407** bbox (550,0)-(678,228) | tip=`(560,50,100,27)`；ptr=(605,2)；alt71 Q 属 BUNGEE | clear alt68 → reentry alt71；reasserts=0 |
| 1280-Wide | alt2@age98；null；ptr=(738,2.001) tip空 | alt70@age186；diffPx **6460** bbox (890,0)-(1134,274) | tip=`(693,50,100,27)`；ptr=(737.289,1.667) | clear alt68 → reentry alt71；reasserts=0 |
| **1920-Wide** | alt2@age99；null；ptr=(738,2.001) tip空 | alt70@age186；diffPx **14476** bbox (1336,0)-(1702,412) | tip=`(693,50,100,27)`；ptr=(737.567,1.667)；alt70 Q 属 BUNGEE | clear alt69 → reentry alt71；reasserts=0 |

- `R14-E/F/G/H/I/J` 三窗全 PASS（行号：800b `:335-344,574-575`；1280 `:335-344,572-573`；1920 `:335-344,574-575`）。tooltip 100x27 全在 WsSpan 内：800 期望 `(560,50)`（中心 x=605-50），wide 期望 `(693,50)`（中心 x=738-50），y=actorY=50 为源 Bungee 特判锚点；wide 指针坐标残差是 WarpMouse 像素取整（x 差 0.711/0.433、y 差 0.333），<1px 仍在 110×94 Bungee rect 与 tooltip 命中内，与 R13 OBS-13-V-01 同类、非产品缺陷。800 指针精确。
- **目检 1920×1080 新窗**：`runs\w5r14vis_natural_1920\..._00_natural_low_alt.png` 全宽图面板贴左、预览区在右，无左右黑边/拉伸；`..._01_natural_high_alt.png` 显示 Bungee 按源 y=50-alt+22 上升到 y≈2 附近（顶边裁到属源曲线，不是错位）；`..._02_natural_high_alt_tooltip.png` 的 Bungee Zombie / click to view 提示在右上完整可读（tooltip 693..793 × 50..77 logical，物理 1.801 倍后仍在 1920 窗口内）。旧两窗同断言/同像素差。
- `R14-G` 的像素差只在物理截图的预览带内采样（e.g. 800 dx0..dx1=550..830；wide 含 offset/scale），确有成片 Bungee 移动；低/高截图已实际保存与读取（各窗 4 PNG：00 low、01 high、02 high tooltip、03 reentry tooltip）。

### 3.5 探针首跑的 raw FAIL 说明（非产品 FAIL，未隐藏）

- 首跑 tag `w5r14vis_natural_800`：**20 pass / 3 fail**（`runs\w5r14vis_natural_800\run.log:455`，SHA `58099C8FEE375DEC…`）。因为新 seed 下自然 jitter 首帧进入 Chooser 时 Bungee 已在 alt75 的高段（不是 R13 的起始低段），R13 探针旧顺序 `!highDone` 先在 age25 截了 high 图（lowAlt=-1 / lowAge=-1）；随后在 reentry 处提前 break，导致 (a) R14-G 无 low 图 diffPx=0；(b) R14-C 只看到 max75、has80=false（distinct59 仍>50）；(c) R14-D 的 hitChecks=1472（92 帧）< 本席阈值 2000（mismatch 始终 0）。**与 R103 相关的 R14-K1/K2/K3、R14-L1/L2 在该首跑已全 PASS**，其余 hit oracle mismatch=0。
- 仅修探针采样逻辑（非产品）：high 截图要求 `lowDone` 之后；自然循环上限 `transAge+330 → transAge+520` 以覆盖 low→high→clear→reentry 全周期；未改产品源码或断言目标。重跑 `800b` 得 **23/0**，再 1280 / 1920 均 **23/0**。首跑日志保留在 `runs\w5r14vis_natural_800\run.log`，不当作产品 FAIL，也不掩盖。

## 4. 诚实边界 / 未做（不计 PASS）

- 本席只做视觉/坐标/宽屏：未 fresh 跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate（不拿作者数字冒充）；未做音频听感；未自然打穿 20 波（官方探针确定性清场到奖励，独立探针只到 chooser 完整高度周期）；未验 W5 finished replay/pool49（按 W5_SCOPE 明确 deferred）；未重扫 4-1 前/第四大关旧全量。
- 未跑 HD / 全屏 / 其它非默认窗口；新窗 1920×1080 Wide 为本轮唯一新窗口（R13 的 1600×900 不再重复），另两窗 800×600、1280×720 Wide 作对照。官方 CN 警告使用既有 CN 截图 hash 相同，未另做 CN 动态全链。
- 独立探针是 R14 新写/新 seed，但基于 R13 visual scratch 的探针框架扩展（非从零重写全游戏）；source oracle 独立于产品 rect/alt helper，但沿用 R100/R101/R12/R13 已核源常量（Bungee rect/offset/altitude 0..80）。
- 所有“真实指针”经 `Input.ParseInputEvent` / `Input.WarpMouse` 进入真实 Windows Godot 窗口输入管线，未做人工 OS 桌面鼠标手势。除 `--mute` 外未改音频。
- 官方 PNG 未逐张目检全部 24+37 张；已目检 §2.2 与 §3.4 列出的图，其余以 hash 与 R13 同 + 官方 PASS 为据。

## 5. 复现命令 / 证据索引

```powershell
# fresh build（增量 + 全量重建）
dotnet build D:\all\项目\PVZGodotZP\PVZGodotZP.sln -c Debug --nologo
dotnet build D:\all\项目\PVZGodotZP\PVZGodotZP.sln -c Debug --nologo -t:Rebuild
# 官方双窗（nolocale runner；不传 --locale/--lang，locale 由 profile 决定）
$wd = "D:\all\项目\DSH工作区\work\w5-m2-review14-visual-r141"
pwsh -NoProfile -File "$wd\runner-nolocale-r141vis.ps1" -Tag w5r14vis_m2_800 -Locale profile -Resolution 800x600 -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File "$wd\runner-nolocale-r141vis.ps1" -Tag w5r14vis_m2_1280 -Locale profile -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R93W5M2Probe.tscn -TimeoutSec 600
pwsh -NoProfile -File "$wd\runner-nolocale-r141vis.ps1" -Tag w5r14vis_m1_800 -Locale en -Resolution 800x600 -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File "$wd\runner-nolocale-r141vis.ps1" -Tag w5r14vis_m1_1280 -Locale en -Resolution 1280x720 -Wide -NoBuild -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
# 独立 scratch 自然（先 dotnet build scratchproj\PVZGodotZP.csproj -c Debug 已 0 errors）
pwsh -NoProfile -File "$wd\run-scratch14vis.ps1" -Tag w5r14vis_natural_800b -Resolution 800x600 -NoBuild -TimeoutSec 240
pwsh -NoProfile -File "$wd\run-scratch14vis.ps1" -Tag w5r14vis_natural_1280 -Resolution 1280x720 -Wide -NoBuild -TimeoutSec 240
pwsh -NoProfile -File "$wd\run-scratch14vis.ps1" -Tag w5r14vis_natural_1920 -Resolution 1920x1080 -Wide -NoBuild -TimeoutSec 240
```

| 证据 | 关键值 / 路径（相对 `D:\all\项目\DSH工作区`） |
| --- | --- |
| 官方 5-2 双窗 | `work\runs\w5r14vis_m2_800\run.log`（3358 行，SUMMARY `:2703`；SHA `BF034FFD…`）；`work\runs\w5r14vis_m2_1280\run.log`（3364 行，`:2711`；SHA `177CB6F6…`）；各 24 PNG；R103 `:2480-2484,2699-2700` / `:2488-2492,2707-2708` |
| 官方 5-1 边界双窗 | `work\runs\w5r14vis_m1_800\run.log:536-537,2425`（144/0，VALUES91/0）；`…m1_1280\run.log` 同号；各 37 PNG；digest `9C054AD5209480E2`；SHA `73AEF10C…` / `D1036E19…` |
| 主构建 | `work\w5-m2-review14-visual-r141\build.log`（559 B，0/0，3.25 s，SHA `E2CEDA47…`）；`build-rebuild.log`（242 warn / 0 err，14.00 s，SHA `10C886F6…`）；`scratch-build.log`（165 warn / 0 err，12.37 s，SHA `009C26E5…`） |
| 独立自然三窗 | `runs\w5r14vis_natural_800b\run.log`（683 行；SHA `0CE9622C…`；关键 :92-96,335-344,568-577）；`runs\w5r14vis_natural_1280\run.log`（681 行；`57075EFC…`；:92-96,335-344,566-575）；`runs\w5r14vis_natural_1920\run.log`（683 行；`8689CDBD…`；:92-96,335-344,568-577） |
| 独立截图（800b） | `runs\w5r14vis_natural_800b\w5r14vis_natural_800b_00_natural_low_alt.png`（alt2@age98）、`..._01_natural_high_alt.png`（alt71@age187）、`..._02_natural_high_alt_tooltip.png`（tip 560,50,100,27）、`..._03_natural_reentry_tooltip.png`（alt71 reentry） |
| 独立截图（1920 新窗，已目检） | `runs\w5r14vis_natural_1920\w5r14vis_natural_1920_00_natural_low_alt.png`（1920×1080，alt2@age99）、`..._01_natural_high_alt.png`（alt70@age186，diffPx14476）、`..._02_natural_high_alt_tooltip.png`（tip 693,50,100,27）、`..._03_natural_reentry_tooltip.png` |
| 探针 / runner hashes | `work\w5-m2-review14-visual-r141\scratchproj\src\Dev\W5Review14VisualProbe.cs` SHA256 `313435AF…`；`.tscn` `F6CCEFE5…`；`run-scratch14vis.ps1` `D6F12E33…`；`runner-nolocale-r141vis.ps1` `6D0B2386…`；`compare13.txt` `1A9544EF…`；`evidence-hashes.txt` `9CD72446…`（22 文件）；首跑 `runs\w5r14vis_natural_800\run.log` `58099C8F…` |
| 官方截图 hash 一致性 | `work\w5-m2-review14-visual-r141\compare13.txt`：M2 800 24/24、M2 1280 24/24、M1 800 37/37、M1 1280 37/37 与 R13 官方同 |
| 主仓源码锚 | `src\Level\LevelRuntime.cs:366`；`src\Level\LevelScene.SeedChooser.cs:58,196,203-212,422-454`；`src\Dev\R93W5M2Probe.cs` R103 段（diff +75） |
| 原版锚 | `work\pvz_research\_src\PvZ-Portable\src\Lawn\Board.cpp:5659-5661,5721-5729`；`Lawn\Zombie.cpp:1389-1396` |

**最终判定：W5-M2 第十四轮视觉 / 坐标 / 宽屏席，审定 HEAD `65dfca7`，首通范围：产品级 PASS；新视觉 / 坐标 / 宽屏 FAIL = 0。** R103 chooser UI 同一 SimClock 逻辑年龄修在官方双窗 131/0（含 R103 5 条）与本席独立 800 / 1280-Wide / 1920×1080-Wide 自然 `_Process` 探针各 23/0 上均复验成立；5-1 边界双窗 144/0；5-2 官方 UI 截图 24/24 与 R13 一致且新 1920 宽屏目检无新问题。仓内只新增本报告；未改 production/test/data、未 commit。
