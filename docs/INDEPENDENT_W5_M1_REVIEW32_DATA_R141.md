# W5-M1 第三十二轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证者：fresh `w5-review32-data`（第三十二轮数据 / 交互 / 预览只读席；未参与 R49–R93 制作，也未参与前三十一轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review32`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`2699becdf2f027495b3e53653435b82a7a8ebf8d`（2699bec，docs-only on top of R93 5cdb7b3）。开工 `git status --short` 为空；HEAD 未变；本席未改 production/test、未 commit；仓库内只新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。工作区简写 `work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：`docs/FIDELITY_GATES.md` 全文；`docs/WORLD5_SCOPE.md` §0–§2；`docs/W5_M1_R49.md`、R50、R52、R54、R56、R58、R60、R62、R64、R66、R69、R71、R73、R75、R76、R78、R79、R81、R82、R83、R84、R85、R86、R87、R88、R89、R90、R92、R93（逐份标题/修法/残余；R92/R93 全文）；前三十一轮三审 `docs/INDEPENDENT_W5_M1_REVIEW{,2..31}_{DATA,MECH,VISUAL}_R141.md` 逐份结论/FAIL 摘要（DATA 全套标题+FAIL；REVIEW30 DATA、REVIEW31 DATA/MECH 全文）。
> 范围：只验 5-1/W5-M1 及近期改动；不重跑 1-1..4-10 旧全量/旧探针，只留必要 build/Core/gates/selftest/golden；不把未跑项写成 PASS。

## 0. 结论（先给 lead）

**PASS（第三十二轮数据 / 交互 / 预览席，已执行范围）— 0 个新 FAIL。**

- **改动边界**：`git log --oneline 5cdb7b3..HEAD` 只有 b827921、2699bec 两个 docs-only 提交；`git diff --stat 5cdb7b3..HEAD` 仅 6 份 REVIEW30/31 文档（+648），`git diff --name-only 5cdb7b3..HEAD -- src tests tools` 0 行。R93 就是最后一个 production 提交，本轮不存在未审代码漂移。
- **fresh 基线全绿**（新目录 `work\w5-review32-data-r141`）：build 0 warnings / 0 errors；Core **1953 passed / 0 failed / 0 skipped**；CoordinateGate **PASS 202 files**；LevelIdGate **PASS 183 files**；capability current；`--validate-data` `crossIssues=0`；1-1 selftest **239 pass / 0 fail**；save golden **30 pass / 0 fail**（KNOWN-REJECT `2-5-whack-loot-r55` 同前）。
- **官方 `R49W5M1Probe` 双窗 fresh 均 exit0**：800×600 与 1280×720-Wide 各 **144 pass / 0 fail**，VALUES **91 / 0**，battle digest 均 `9C054AD5209480E2` len=1068。R88/R89/R92/R93 旧观测行双窗同值（§3）。
- **5-1 focus 数据审计 fresh** `audit32.js → audit32.txt`：`W5-FOCUS bad=0`（budgets=10 flagWaves=1）；`audit32.txt` SHA-256 `C9C88C…843C9` 与 REVIEW31 逐字同；`actors.json` / `particles.json` / `5-1.json` hash 与 REVIEW28–31 逐字同。
- **本轮新方法（§0.6）：真实视口指针事件驱动 5-1 的 33 卡选卡器**——仓外 scratch，新 seed **20261232**，800×600 与 1280×720-Wide 各 **19 pass / 0 fail**（`runs\w5rev32data_p800b` / `w5rev32data_p1280b`）。旧指针选卡探针只 boot 过 1-2/3-1（R108/R123/R142），官方 R49 的 5-1 选卡走 `rt.ConfirmChooser` API（R49W5M1Probe.cs:462）；本轮第一次用真实 `Viewport.PushInput` 鼠标 motion/button 走完 5-1 的 33 卡网格：
  - 33/33 卡槽 rect 互异、全在可见 span 内、centre==(X+25,Y+35)、`ChooserSeedHitTest(centre)` 返回同一张卡；
  - 逐张 real hover 33/33 都画出非空 tooltip rect 且完全在可见 span（两窗 screenX 均 0..488）；title 33/33、body 33/33 非空；最后一张（seedIndex32 **CABBAGE_PULT**，row4 col0）title=`Cabbage-pult` body=27 字，tip screen `[0,490,116x39]`（wide content centre (−86,455)+offset 133 = screen 47,455，与 800 同）；
  - 0 张时真实点 Let's Rock 不离开 Chooser、不选卡（Start disabled）；点最后一张 → 选中单项 `[CABBAGE_PULT]` FlyingToBank bank1 flight1 Start enabled；30 个 chooser clock tick 后 InBank slot0（X=85@800 / −48@wide），再点 0..4 五张 → bank 恰为 `[CABBAGE_PULT,PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE]`、全部 InBank slots0..5、`rt.ChooserSelected` 仍为空；满 6 后点第 7 张（SNOW_PEA）被拒（仍 InChooser）；
  - 真实点 InBank 的 CABBAGE_PULT → 取消：sel=`[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE]` bank5、FlyingToChooser、flight6（其后 5 张平移 + 它自己）；30 tick 后回原位 (22,420) InChooser、其余 5 张 slot0..4；再点回来 → 追加到 slot5：最终 `[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,CABBAGE_PULT]`；
  - 真实 Let's Rock press+release → `rt.ChooserSelected` 逐字等于最终 6 张、UI SlidingOut、phase 离开 Chooser；真实推进到 Battle（tick 10880）→ `BattleCards` 逐字等于这 6 张同序，`RoofFlowerPotsPlaced=25`，`rt.Sun=50`，9 个 preview actor 已移除（`ActivePreviewActors=0`）；指针选出的 CABBAGE_PULT 是 BattleCards slot5，`rt.TryPlant(5,0,1)` 在前置屋顶花盆成功 → live `P_33` @(40,255) row1 health300；再走 1 次真实 `rt.Step()` 仍存活、6 张卡不变。
  - 首跑 `runs\w5rev32data_p800` 有 1 条**本席 oracle 误写**：我以为取消一张 InBank 卡只 let flight=1；实际 `ChooserCancelSeed` 会把其后每个 InBank 卡也置 FlyingToBank 并 `_chooserSeedsInFlight++`，再加被取消那张 → **6**（源码 `LevelScene.SeedChooser.cs:672-700`）。只改仓外探针这一断言后 `p800b`/`p1280b` 各 19/0。不是产品缺陷。
- **没有发现新的数据 / 交互 / 预览 FAIL。** 未跑/未证见 §6，不把未跑项写成 PASS。

## 1. 只读边界 / 改动范围

- HEAD=`2699bec`；`git rev-parse HEAD` 与开工、落盘前一致；`git status --short` 在 baseline 前后为空（build 产物为 ignored）。本席未改主仓 production/test；未 commit。
- `5cdb7b3..HEAD`：`git diff --name-status` 为 6 个 A：`docs/INDEPENDENT_W5_M1_REVIEW30_{DATA,MECH,VISUAL}_R141.md` 与 `docs/INDEPENDENT_W5_M1_REVIEW31_{DATA,MECH,VISUAL}_R141.md`；`git show --stat HEAD` 3 files +273，仅 REVIEW31 三份 docs。
- 最近 production 提交仍为 `5cdb7b3`（R93，ParticleEffects.cs / R49W5M1Probe.cs / World5M1R87Tests.cs / docs）；`src/Data` 自 e5b615c/a16b10c 到 HEAD 0 改动；R93 之后没有新的 production diff 需要数据席重审。
- 本席全部脚本/日志/隔离 profile/仓外 scratch 都在 `work\w5-review32-data-r141\` 与 `runs\w5rev32data_*`、`appdata\w5rev32data_*`、`localappdata\w5rev32data_*`、`tmp\runs\w5rev32data_*`；仓内只新增本报告。scratchproj 是 HEAD src 的完整镜像（830 个源文件相对主仓 0 missing / 0 diff，只另加 `src\Dev\W5Review32DataProbe.cs/.tscn`）；主仓无写入（落盘只新增本文件）。

## 2. 本轮 fresh 基线（`work\w5-review32-data-r141\run-baseline32.ps1`，串行，HEAD 2699bec）

| 门禁 | 实测 | 日志（相对 `work\w5-review32-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 warnings，0 errors | `build.log:3-4`；console `BUILD EXIT=0` |
| Core tests | **1953 passed / 0 failed / 0 skipped**（16 s） | `core.log:4` |
| CoordinateGate | **PASS 202 files** | `coordinate-gate.log:1` |
| LevelIdGate | **PASS 183 files** | `levelid-gate.log:1` |
| capability `--check` | `capability report is current ...` | `capability-check.log:1` |
| `--validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `validate-data.log:11` |
| 1-1 selftest | exit0；**`LEVEL SELFTEST done passes=239 failures=0`** | `selftest-1-1.log:1379` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`；KNOWN-REJECT `2-5-whack-loot-r55` 仍在（同前） | `save-golden.log:31-32` |

本轮没有新增主仓测试文件、没有修改测试/fixtures。基线 console：`baseline-console.out`（BUILD/CORE/COORD/LEVELID/CAP/VALIDATE/SELFTEST/GOLDEN 全部 EXIT=0）。

## 3. 官方 R49W5M1Probe 双窗 fresh（`-NoBuild`，同一基线构建）

执行器 `work\r142-chooser-rerun.ps1`，`-Scene res://src/Dev/R49W5M1Probe.tscn -Locale en -TimeoutSec 1800`；800 与 1280-Wide 各一进程，均 exit0、timedOut=False。

| 窗（唯一 tag） | 结果 | 关键值 / 证据 |
| --- | --- | --- |
| 800×600 `w5rev32data_r49_800`（24.2 s） | exit0；**144 pass / 0 fail** | `runs\w5rev32data_r49_800\run.log`：`:15` visible=800x600 window=(800, 600)；`:257`/`:536` DIGEST；`:535` VALUES；`:2240`/`:2243`/`:2245`/`:2399`；`:2413` SUMMARY；`:3082` META |
| 1280×720-Wide `w5rev32data_r49_1280`（27.1 s） | exit0；**144 pass / 0 fail** | `runs\w5rev32data_r49_1280\run.log`：`:15` visible=1066x600 window=(1280, 720)；同号同值 `:257/:535/:536/:2240/:2243/:2245/:2399/:2413`；`:3079` META |

- 两窗 `R49 DIGEST battle=9C054AD5209480E2 len=1068`；`R49 VALUES ... pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。
- 两窗 `R49 R93 SOURCE` 同：`hitSnapCount=4 comparisons=192 sourceAgeAdvanced=True sourceMismatchTicks=0 firstN=-1 maxAlphaDiff=0 scaleMismatchTicks=0 maxScaleDiff=0 posMismatchTicks=0 maxPosDiff=0 countMismatch=False`；`R49 R92 HIT` 同：`hitTick=136 preHitUpdates=136 updatesAtHit=136 crossFadeAgeAtHit=1 hitAlphaOk=True preVis=4 hitVis=4 hitAlphaMin=0.5085304 crossFades=1 goneTick=186 removedAfterHit=50 updatesAtGone=186`。
- 两窗 `R49 R88 SNOWPEA` 同：`step=121 ... puffCenter=(109.6,278.7) puffZ=161 puffDrawn=11 puffMissing=0 puffGoneTick=20 ... trailFollowCount=135 trailMaxUpdates=185 trailAgeAt20=0 trailGoneTick=186 trailUpdatesGone=186 trailFinished=True trailCrossFades=1`；`R49 R89 TORCH` 同：`convStep=157 sameIdPea=True trailAliveAtConv=False trailFinishedAtConv=True liveAtConv=0 updatesAtConv=36 totalAtConv=7 frozen=True noReappear=True age20=[16,11,6,1] sawAge1=True pairs=91 movedWithEmitter=0 notFollowed=91 centerAdvance=303.03033 particleAdvance=108.844986`。
- 日志 SHA256：800 `CA808CB340623B29FC5986CDB14ED906DBF624750253AAC07BC8E9FA4AA3A004`（3082 行）；1280 `657B4F14522B33A5432CD8B8E6D9E88CAB37395F2A9E0FBB960B48EA87C4B082`（3079 行）。
- 即：R49 旧全链（真实 Intro→Chooser→Battle、33 卡池/25 预置盆、Cabbage 真种/发射/抛物线/BypassShield 40 伤、Bungee 自然波 5/9 与最终 +200t 空投、Grabbing/Rising/释放、冰冻/减速/相位/RNG、Squash、R87/R88/R89/R92/R93 粒子观测、奖励 FLOWER_POT→Level42、ROOF_CLEANER 5 行、5-2 仍 pending）在本 HEAD 双窗回归全绿。**注**：这是作者探针的 fresh 复跑，不是本轮新写 oracle。

## 4. 本轮新角度：真实指针驱动的 5-1 33 卡选卡器（仓外 scratch，新 seed 20261232，双窗各 19 / 0）

源码：`work\w5-review32-data-r141\scratchproj\src\Dev\W5Review32DataProbe.cs`（SHA256 `3EA8EBDD03C549EA0FBC73E87C2272BA2FBC9552DABE8EB46AE00CC542D87231`）+`.tscn`；runner `work\w5-review32-data-r141\run-scratch32.ps1`；scratch build `scratch-build.log`（`dotnet build PVZGodotZP.csproj -c Debug`：0 errors，152 warnings）。最终日志：`runs\w5rev32data_p800b\run.log`（exit0，7.4 s，333 行，`:279` SUMMARY 19/0，SHA256 `EE05ADE9C262849445308A4F03D6E8D73F677232CC6F54BF7C706BDD944F124D`）；`runs\w5rev32data_p1280b\run.log`（exit0，5.8 s，333 行，`:279` SUMMARY 19/0，SHA256 `221C9434C07A16B6DE2272FA4F2A4A7697425818C851C0D3422383A169D957EE`）。窗口行：800 `window=800x600 visible=800x600 offset=(0,0)`（`:14`）；wide `window=1280x720 visible=1066x600 offset=(133,0)`（`:14`）。

### 4.1 为什么是新角度 / 边界

- 已有指针选卡探针（R108ChooserPanelHarness 默认 `--r108-level=1-2`、R123 1-1/1-9、R142 3-1、R111 1-2、R87/R102/R107 1-1/1-2）没有在 5-1 的 **33 卡池 / 5×8 网格 / required6 / 预置盆 + Bungee 街景** 上走过真实指针；官方 R49 的 5-1 选卡用 `rt.ConfirmChooser(chosen)` API（R49W5M1Probe.cs:462）。本席 `grep` 全 `src/Dev` 只有 R175（4-10 奖励 NEXT 按钮真实点击）与 SelectorR15（`5-10` 菜单文字）同时出现 PushInput 与 “5-1”，均不是 5-1 选卡点击。
- 口径：不调用 `ConfirmChooser`/不直接改 `_chooserSelection`/`_chooserSeedsInBank`；所有选/取消/确认都由 `GetViewport().PushInput(InputEventMouseMotion/InputEventMouseButton, true)` 经 `LevelScene._GuiInput` 的 Chooser 分支（`LevelScene.cs:3520-3561`）到达 `HandleChooserPointerDown/Up`。时钟用生产 `AdvanceChooserForTest`（`LevelScene.SeedChooser.cs:412`）推进 100 Hz chooser tick；`rt.Step/SeekTo` 推进真实 runtime。窗口是 Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/PROFILE，en，无 HD。
- 边界：新探针仍用 production 自身的 `ChooserSlotCenterForTest`/`_chooserLastTooltipRect` 等读几何/绘制结果；它是**新场景+真实输入路径**的端到端验证，不是对照原版源码重写的独立 oracle，也不替代视觉席的截图/像素验证。

### 4.2 实测（p800b 与 p1280b 除宽屏 X 外逐值同；行号指 `runs\w5rev32data_p800b\run.log`）

| 组 | 实测 | 结果 |
| --- | --- | --- |
| S0 | 800：window=(800,600) visible 800×600 offset(0,0)；wide：window=(1280,720) visible 1066×600 offset(133,0)；两窗 `:14`；`:15` PASS | PASS |
| A0 进入真实 chooser | `:167` `phase=Chooser ui=Interactive seeds=33 required=6 sevenRows=False bank=0 startEnabled=False age=30 tick=6750`；`:168` PASS：33 张逐字等于 `rt.ChooserPoolSeedIds`，5×8 网格，未调 API | PASS |
| P0 预览 | `:169` `count=9 streetSlots=9 previewHandles=9 streetCount=9`（`:170` PASS）：33 卡选卡器打开时 9 只 preview 仍在 | PASS |
| A1 33 槽几何 | `:174` PASS：rect 互异 33、全在可见 span、centre==(X+25,Y+35)、`ChooserSeedHitTest(centre)` 同一对象；boundsBad=-1 centreBad=-1 hitBad=-1 | PASS |
| A2/A3 hover tooltip | `:172` `hover-tip-32 ... seed=CABBAGE_PULT center=(47,455) tipScreen=[0,490,116x39] title=Cabbage-pult bodyLen=27`（wide centre=(−86,455)，tipScreen 同）；`:173` `tipOk=33/33 tipBad=-1 titleEmpty=0 bodyEmpty=0 emptyNames=[] titles=0:Peashooter/body24;31:Magnet-shroom/body52;32:Cabbage-pult/body27 tipScreenX=0..488`；`:175-176` PASS | PASS |
| B0 空 bank Start | 真实点 Let's Rock（`ChooserStartRect` 中心）→ `:177` PASS：phase=Chooser ui=Interactive sel=0 bank=0（disabled，不离开 Chooser） | PASS |
| B1 点最后一张 | `:180` `sel=[CABBAGE_PULT] bank=1 flight=1 state=FlyingToBank seedIndex=32 startEnabled=True bankIndex=0`；`:180` PASS | PASS |
| B2 落位 | `:181` PASS：30 clock tick 后 state=InBank bankIndex=0 X=85 expectX=85 inFlight=0（wide X=expectX=−48） | PASS |
| B3 再点 0..4 | `:187` `sel=[CABBAGE_PULT,PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE] bank=6 flight=0 startEnabled=True allInBank=True orderOk=True selectedApi=0`；`:188` PASS：slots0..5，`rt.ChooserSelected` 仍空、phase=Chooser | PASS |
| B4 满 6 再点第 7 张 | `:189` `sel=[...6...] bank=6 snowState=InChooser snowBankIndex=0`；`:190` PASS：SNOW_PEA 被拒 | PASS |
| B5 点 InBank 取消 | `:192` `sel=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE] bank=5 flight=6 state=FlyingToChooser bankIndexes=0,1,2,3,4`；`:193` PASS（flight6 = 其后 5 张平移 + 被取消那张；见 `LevelScene.SeedChooser.cs:672-700`） | PASS（首跑本席 oracle 误写，已改） |
| B6 回原位 | `:194` PASS：state=InChooser homesOk=True shifted=[0,1,2,3,4] xy=(22,420)（seedIndex32 原位） | PASS |
| B7 再点回来 | `:196` `sel=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,CABBAGE_PULT] bank=6 flight=0 state=InBank bankIndex=5`；`:197` PASS | PASS |
| C1 真实 Let's Rock | `:203` `phase=LawnLay ui=SlidingOut selected=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,CABBAGE_PULT] chooserSel=[同]`；`:204` PASS | PASS |
| C2 到 Battle | `:271` `phase=Battle tick=10880 cards=[PEASHOOTER,SUNFLOWER,CHERRY_BOMB,WALL_NUT,POTATO_MINE,CABBAGE_PULT] pots=25 sun=50 previewsNow=0 chooserSelBank=6`；`:272` PASS | PASS |
| C3 preview 清理 | `:273` PASS：ActivePreviewActors==0（真实确认后进入 Battle） | PASS |
| C4 指针选出的 Cabbage 可种 | `:276-277` `cabSlot=5 planted=True p33=P_33@40,255 row=1 health=300`；`:277` PASS：`TryPlant(5,0,1)`（`_battleSun=2000`）在预置屋顶盆成功 → live P_33 | PASS |
| C5 再走 1 tick | `:278` PASS：alive=True hp=300 cards=6 | PASS |

- 两窗 33 张卡 tooltip 的 screenX 都 0..488（左锚定、clamped 到可见 span），wide 的内容坐标整体 −133 被 offset 抵消；两窗 final bank/order/BattleCards/tick/pots/sun/P_33@(40,255) 全同。
- 首跑 oracle 误写留档（不是产品缺陷）：`runs\w5rev32data_p800\run.log` 为 18/1，仅 `R32D FAIL B5 ... inFlight1 | ... flight=6`；对照源码 `ChooserCancelSeed` 的“其后每张 InBank 也 FlyingToBank，`_chooserSeedsInFlight++`，被取消那张再 ++” 后，把该断言改为 6（文本同步），重编译重跑 `p800b`/`p1280b` = 19/0。本席未改主仓代码。

## 5. 5-1 / W5-M1 数据审计（`work\w5-review32-data-r141\audit32.js` → `audit32.txt`）

- 脚本由 REVIEW31 同口径 focus 审计仅改输出目录/文件名后 fresh 执行；只审 5-1/W5-M1，5-2..5-9 pending、5-10 cap=false 不作本轮通过项。`audit32.txt`：`W5-FOCUS bad=0`；`budgets=10 flagWaves=1`；SHA256 `C9C88CAEE7ED9723923776BC5DE8E549AF822D12C029B1E8EA309D4154E843C9`（与 REVIEW30/31 逐字同）。
- 数据 hash：`actors.json 59A69D23D612F755C2329CD56CB534552596F776E9720245E93B95D0F9DC1C4F`、`particles.json 62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`、`5-1.json 3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`（与 REVIEW28–31 逐字同）。
- 5-1 关键字段：schema3 / index41 / area5 / sub1 / cap=true / terrain roof rows5 playable[0..4] / chooser capacity10 required6 pool33（精确 SeedType0..32，无 FLOWER_POT、无重复）/ allowed `[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE]` / startingSun50 / nextLevel5-2 / reward FLOWER_POT / music grazetheroof / background5 offsetX−220 / intro houseLabel PLAYERS_ROOF capacity10 street `[Z_01,Z_02,Z_21]` / dave startKey1201 / waves10 firstCountdown1800 flagWaves[9] / 10 波 base=floor(i/3)+1，flag plainNormals=4、pointsAfterFlag=5、mult=1、pointsAfterMultiplier=5，intro BUNGEE @5,9，flag 强制含 FLAG 与 BUNGEE，missing 仅末波。
- 本轮真窗观测同：chooser pool 33 顺序==pool、required6、previews 9、9 slots、pots25、sun50、preview 9 只 [Z_01,Z_02,Z_21]（R49 断言）、P_33 预置盆真种（§4）。

## 6. 新方法 / 诚实边界 / 未跑

- **新方法**：真实视口指针事件驱动的 5-1 33 卡选卡器端到端（§4；新 seed 20261232，仓外 scratch，双窗各 19/0）——旧指针流未覆盖 5-1、R49 用 API confirm；本轮首次覆盖 33 槽 hover tooltip、最后一张 CABBAGE_PULT 点击、空/满 bank、取消/重选、真 Let's Rock、BattleCards 顺序、sun50/pots25、preview 清理、指针选出的 Cabbage 真种。加上 HEAD 上的 fresh 基线、官方 R49 双窗 fresh、5-1 focus 审计。
- **未跑 / UNVERIFIED**：1-1..4-10 旧全量/旧探针（lead 范围明确不重扫）；5-2..5-10 真窗/Boss；音频听感/波形（探针 `--mute`）；HD/中文/全屏/1920×1080；截图像素 A/B/录屏；自然多 seed、高倍速/长时间压力；Bungee×Blover 等所有 5-1 新组合的重新枚举（本轮未扩）。
- **非本轮新 FAIL 的既有边界**：5-2..5-9 legacy v2 pending、5-10 cap=false、`presentation.gameOverArt=gameover_1_2.png` 旧名、旧粒子引用；R92/R93 语义（source aging/hold、target 时间表）以同轮机制/视觉席及上一轮为准，本席只做数据/交互/预览范围 + 官方 R49 双窗数值回归；未另写新的粒子源模型。
- 不把本 PASS 外推为全游戏发布签字或所有速度/边缘组合穷举。

## 7. 证据索引（除注明外相对 `D:\all\项目\DSH工作区\`）

- HEAD/边界：`work\w5-review32-data-r141\head.txt`（2699bec…）、`status-before.txt`（0 字节）；`git diff --stat 5cdb7b3..HEAD` 仅 6 份 docs；`git diff --name-only 5cdb7b3..HEAD -- src tests tools` 空。
- 基线：`work\w5-review32-data-r141\run-baseline32.ps1`、`baseline-console.out`、`build.log`、`core.log`、`coordinate-gate.log`、`levelid-gate.log`、`capability-check.log`、`validate-data.log`、`selftest-1-1.log`、`save-golden.log`。
- 官方 R49：`runs\w5rev32data_r49_800\run.log`（SHA256 `CA808C…A004`，`:15/:257/:535/:536/:2240/:2243/:2245/:2399/:2413/:3082`）；`runs\w5rev32data_r49_1280\run.log`（`657B4F…B082`，同号同值，`:3079` META）；console `work\w5-review32-data-r141\r49-800-console.out`、`r49-1280-console.out`。命令：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev32data_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild`；1280 用 `-Resolution 1280x720 -Wide`。
- 独立指针探针：`work\w5-review32-data-r141\scratchproj\src\Dev\W5Review32DataProbe.cs`（SHA256 `3EA8EB…7231`）、`.tscn`（`531881…941A`）、`run-scratch32.ps1`、`scratch-build.log`（0 errors/152 warnings）、`p800b-console.out`、`p1280b-console.out`；`runs\w5rev32data_p800b\run.log`（`EE05AD…124D`，`:14-15/:167-175/:179-205/:271-280`）、`runs\w5rev32data_p1280b\run.log`（`221C94…57EE`，同号）；首跑 oracle 误写 `runs\w5rev32data_p800\run.log`（18/1，仅 B5 flight 期望值）与 `work\w5-review32-data-r141\probefiles\` 备份。
- 数据审计：`work\w5-review32-data-r141\audit32.js`、`audit32.txt`、`audit32-console.out`。
- 项目锚点（2699bec）：`src\Level\LevelScene.cs:3461-3561`（_GuiInput motion/Chooser 分支）、`src\Level\LevelScene.SeedChooser.cs:139-178`（BeginChooser 33 包）、`:412-420`（AdvanceChooserForTest）、`:603-631`（slot rect/hit）、`:636-706`（pick/cancel；flight++）、`:719-845`（pointer down/up；Start enabled 门）、`:1278-1288`（tooltip body）、`:1325-1350`（tooltip draw/clamp）、`:1379-1385`（bank rect）；`src\Core\SeedChooserLayout.cs`（Has7Rows/CanStartChooser/ChooserPosition/BankPacketX）；`src\Level\LevelRuntime.Advance.cs:264-289`（ConfirmChooser）；`src\Level\LevelRuntime.Battle.cs:14-44`（InitializeBattle: sun=StartingSun, BattleCards from ChooserSelected）；`src\Dev\R49W5M1Probe.cs:462`（API ConfirmChooser）。
- 原版/文档：`docs\FIDELITY_GATES.md`、`docs\WORLD5_SCOPE.md`、`docs\W5_M1_R93.md`、`docs\W5_M1_R92.md`、`docs\INDEPENDENT_W5_M1_REVIEW30_DATA_R141.md`、`docs\INDEPENDENT_W5_M1_REVIEW31_DATA_R141.md`、`docs\INDEPENDENT_W5_M1_REVIEW31_MECH_R141.md`。

**最终判定（第三十二轮数据 / 交互 / 预览席，审定 HEAD 2699bec）：在已执行范围内 PASS — 0 个新 FAIL。** fresh 基线全绿；官方 R49 双窗各 144/0、VALUES 91/0、同 digest 9C054AD5209480E2；5-1 focus 审计 bad=0、数据 hash 未变；新增真实指针驱动的 5-1 33 卡选卡器探针双窗各 19/0（新 seed 20261232），未发现新数据/交互/预览缺陷。本结论只覆盖已执行范围，不等于全游戏发布签字。
