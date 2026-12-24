# W5-M1 第二十四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review24-visual`（第二十四轮视觉只读席；未参与 R49–R86 制作，也未参与前二十三轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review24`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`4ee55a4fdc095b840bb99bd58e8b967f6ef37328`（`4ee55a4`，第二十三轮三审 PASS 后的 docs-only 提交）。开工 `git status --porcelain` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` §6 V0–V9 全文、§1/§2 标题与 A/F 项；`WORLD5_SCOPE.md` §0–§2（含 2.0–2.5）摘要；`W5_M1_R49..R86.md` 各轮结论/修复标题；前 23 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..23}_{VISUAL,MECH,DATA}_R141.md` 的结论与 FAIL 段（精读 VISUAL 19–23）。
> 输入：Windows 真窗、非 headless、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、`en`、HD=false、非全屏、auto_collect=false；800×600 与 1280×720-Wide 两窗。官方 R49 用 lead 的 `work\r142-chooser-rerun.ps1`（本轮两窗都 `-NoBuild`，未重新 dotnet build）；本席独立探针 `W5Review24VisualProbe` 在仓库外 `work\w5-review24-visual-r141\scratchproj`（自上一轮仓库外 scratch 复制，src 1309 个非 bin/obj 文件与 HEAD 逐文件 SHA-256 相同，仅多前轮 14 个仓库外探针文件；本轮只新增 2 个探针文件）。
> 执行边界：完成官方 R49 双窗、独立探针双窗、CoordinateGate/LevelIdGate；未跑 Core/golden/selftest/validate-data/HD/全屏/中文/1920/旧探针（未跑项不计 PASS）。

## 0. 结论（先给 lead）

**FAIL（第二十四轮视觉 / 坐标 / 宽屏席）— 1 个新 FAIL：`REVIEW24-VIS-01`（低–中；G1/G6 出膛坐标：屋顶花盆上的非投手 `Plant::Fire` 射手出膛 Y 比源低 5px）。**

源 `Plant.cpp:4658-4660` 在 `Plant::Fire` 末尾对**所有** `Plant::Fire` 调用者统一执行 `if (mBoard->GetFlowerPotAt(mPlantCol, mRow)) aOriginY -= 5;`。项目只在 R83 的投手路径 `ShooterComponent.ReleaseLobbedShot`（`ShooterComponent.cs:420-422`）做了这个 −5；普通 `Plant::Fire` 路径 `ActorSimulation.ReleaseShot`（`:1501-1502,1524-1527`）直接用 `actor.Y + OriginY` 或 `actor.Y + muzzleY`，没有 −5。真实 5-1、真实选卡种植在预置花盆上的 PEASHOOTER/REPEATER/THREEPEATER/CACTUS，首个真实弹体的出膛 Y 两窗都实测 = 项目 pre-pot basis、**比源应值高 5px（偏低/偏下）**；CABBAGE_PULT（控制，投手）正确应用 −5，STARFRUIT（负向控制，源 `StarFruitFire` 不经过 `Plant::Fire`、不加 −5）正确等于 `actor.Y+25`。

| 本轮 fresh 检查（HEAD 4ee55a4） | 结果 | 证据（除注明外相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| HEAD / worktree | `4ee55a4`；开工 clean；`38d3ce2..4ee55a4` 只加 3 份第 23 轮评审 docs | §1 |
| 官方 `R49W5M1Probe` 800×600 | exit0；**126 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068 | `runs\w5rev24vis_r49_800\run.log:535,536,1877,1879,1899,2436` |
| 官方 `R49W5M1Probe` 1280×720 Wide | exit0；**126 pass / 0 fail**；同 digest；R86/R85 行逐值同 | `runs\w5rev24vis_r49_1280\run.log:535,536,1877,1879,1899,2433` |
| 本席新探针 `W5Review24VisualProbe` 800×600 | exit1（新 FAIL）；**14 pass / 4 fail**（4 fail 同根因：PEASHOOTER/REPEATER/THREEPEATER/CACTUS） | `work\runs\w5rev24vis_p800c\run.log:208-211,222,294` |
| 同探针 1280×720-Wide | exit1（同 4 FAIL）；**14 pass / 4 fail**；值逐项与 800 相同 | `work\runs\w5rev24vis_p1280c\run.log:208-211,222,294` |
| 控制：CABBAGE_PULT 投手盆上 −5 | PASS（两窗 spawnY=413=base418−5） | `…p800c\run.log:212`、`…p1280c\run.log:212` |
| 负向控制：STARFRUIT `StarFruitFire` | PASS（两窗 Y=175=actorY150+25，源无 −5） | `…p800c\run.log:213`、`…p1280c\run.log:213` |
| 静态门禁 | CoordinateGate PASS（202 files）；LevelIdGate PASS（183 files） | §5 |
| **新 FAIL** | **1：REVIEW24-VIS-01** | §2 |

## 1. 基线与变更核对

- `HEAD=4ee55a4fdc095b840bb99bd58e8b967f6ef37328`。`git diff --stat 38d3ce2..HEAD` = 只新增 `docs\INDEPENDENT_W5_M1_REVIEW23_{DATA,MECH,VISUAL}_R141.md`（+404）；`src`/`tests`/数据零改动，HEAD 仍是 R86 的 production。
- 开工 `git status --porcelain` 0 行；本席运行期间/写本文件前 `git status --short` 只看到另一席未跟踪的 `docs\INDEPENDENT_W5_M1_REVIEW24_MECH_R141.md`（本席未动）。本席未改 production/test、未 commit。
- 本轮官方 R49 两次运行均 `-NoBuild`（沿用 R86 同源码既有构建；本席未把独立 `dotnet build` 计为本轮 PASS）。两窗 `R49 DIGEST battleHash=9C054AD5209480E2 len=1068`，`R49 VALUES pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。800 `META` :2436、1280 `META` :2433 均为 `exit=0 wide=0/1 hd=False`；1280 `:15` 可见 1066×600。`R86 ROOF DUST` 双窗均 `landStep=185 actorX=447 actorY=248 dustFound=True dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275`（`:1877`）；`R85 DRAW` 双窗均 `firstAirCross=True crossStep=147 drawHeight=-5 dynamicDrawDelta=0 landingHold=True landStep=185 drawHeightLand=-5 dynamicDrawDeltaLand=0`（`:1879`）。

## 2. 新 FAIL：REVIEW24-VIS-01 — 花盆上的普通 `Plant::Fire` 射手出膛 Y 缺 −5（两窗同值，5px 偏低）

### 2.1 原版证据（`Plant::Fire` 的 −5 对全部 Fire 调用者生效）

- PvZ `Lawn\Plant.cpp:4658-4660`（`Plant::Fire`，在计算完各 `mSeedType` 的 `aOriginX/aOriginY` 之后、`AddProjectile` 之前）：
  - `if (mBoard->GetFlowerPotAt(mPlantCol, mRow)) { aOriginY -= 5; }`
  - 该条件是**所有**调用 `Plant::Fire` 的射手共用的尾段，并不只 Cabbage/Kernel 投手；也没有 seed 名单。
- 各分支出膛原点（均值 `mY + ...`，且随后被上面的 −5 统一减）：`Plant.cpp:4589-4595`（PEASHOOTER/SNOWPEA/REPEATER：`mY + GetPeaHeadOffset.y - 33`）、`:4625-4628`（THREEPEATER：`mX+45, mY+10`）、`:4635-4646`（CACTUS：`mY-50` 高姿 / `mY+23` 低姿；项目 5-1 首弹为低姿 `originY=23`）、`:4564-4568`（CABBAGEPULT：`mX+5, mY-12`）。`UpdateShooting` 的 `FindTargetAndFire→Fire` 见 `Plant.cpp:3248-3306`。
- 负向控制（证不是“见盆就减 5”）：`Plant.cpp:913-944` 的 `LaunchStarFruit/StarFruitFire` **不经 `Plant::Fire`**，直接在 `AddProjectile(mX + 25, mY + 25, ...)`（`:930`）生成 5 个 STAR；这里没有 pot 调整。
- 屋顶 5-1 的全部可种格都是预置 FLOWER_POT（25 盆，cols 0..4 rows 0..4）；本席实测各射手 `potAtCell=True`，因此这条 −5 对 5-1 普通射手的每一次普通射击都应当生效。

### 2.2 项目断点（file:line）

- `src\Actors\ActorSimulation.cs:1493-1527` `ReleaseShot`：`:1501-1502` 一律 `x = actor.X + originX ?? actor.X + muzzleX`、`y = actor.Y + originY ?? actor.Y + muzzleY`；`:1524-1527` 非 LOBBED 走 `host.SpawnProjectileRequest(...)`。**整个函数没有 `HasFlowerPotAt`/`−5`，也没有其他调用方替它补。**
- `src\Presentation\Actors\Actor.cs:291-304` 与 `:314-318`：可视化同步把实时 `Sprite.TryGetMuzzleLocal(...)`（`ActorSprite.cs:1404-1410,1512-1523`，其中 `PlayerTrackSpace.SourceRootPosition = Position.Y - _drawHeightOffsetY`，`ActorSprite.cs:1584-1585`）得到的 pre-pot muzzle 直接交给 `ReleaseShot`。对站盆植物 `_drawHeightOffsetY` 含 pot 高度偏移（实测 −5，见 §2.3 的 `drawHeightOffsetY=-5`）；源 `Plant::Fire` 在去掉 draw height 之后再减 5。项目只做了“去掉整个 draw height”，没有源 4660 的额外 −5。
- `src\Actors\ShooterComponent.cs:359-381` `FireMultiRow`（THREEPEATER）：固定取 `actor.Y + originY`（实测 originY=10）→ 310，同样无 pot −5。
- **唯一已接 −5 的路径**：`src\Actors\ShooterComponent.cs:418-423` `ReleaseLobbedShot` → `var column = PixelToGridX(floor(actor.X)); if (host.HasFlowerPotAt(column, actor.Row)) y -= 5f;`。`ActorSimulation.cs:1511-1522` 只有 `projectile.Motion == Lobbed` 进入这个分支。
- 数据（`src\Data\GameData\actors.json`）：`P_01` muzzle `offsetY:-33`（`:202`，另 P_06 `:740`、P_08 `:960`）、`P_19` shoot `originY:10`（`:2285`）、`P_30` shoot `originY:25`（`:3558`）、`P_33` shoot `originY:-12`。这些值与源 pre-pot 原点一致；项目未在消费时加 pot −5。

### 2.3 真窗实测（双窗逐项相同）

探针 `W5Review24VisualProbe`：真实 `LevelScene.tscn` → `_levelId=5-1`、seed=20261213 → 真实 Intro→Chooser（en，6 张：PEASHOOTER, REPEATER, THREEPEATER, CACTUS, CABBAGE_PULT, STARFRUIT）→ `ConfirmChooser` → Battle（25 盆，真实 `TryPlant` 种在预置盆上：(0,0),(1,1),(2,2),(3,3),(4,4),(1,0)）→ 每行 `Bridge.Spawn` 放一只真实 Z_01@x560 → 冻结 wave/sky countdown 后每步 `rt.Step()` + 每个探针 `SyncVisualFrame()`（让 `ShotReleasePending` 在真实同步里释放）→ 只按“新弹体 Id 首次出现 + 同行 + 预期弹种”记录每个射手的**第一发真实弹体**。不手改 State/X/Y/动画，不手造弹体。

| 探针对象 | 来源分支（`actors.json`） | actor.Y | 项目记录 origin / muzzleY | 项目 pre-pot basis（= actor.Y+origin） | 源应 spawn Y（basis−5） | 实测 spawn Y（两窗） | Δ |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| **PEASHOOTER** | muzzle（`follow=body`, anim_stem）| 170 | 15.7000008 | 185.699997 | **180.699997** | **185.699997** | **+5（偏低）** |
| **REPEATER** | muzzle（同上）| 235 | 15.7000008 | 250.699997 | **245.699997** | **250.699997** | **+5（偏低）** |
| **THREEPEATER** | 固定 originY=10（multiHead）| 300 | 10 | 310 | **305** | **310** | **+5（偏低）** |
| **CACTUS** | 固定 originY=23（低姿 body）| 365 | 23 | 388 | **383** | **388** | **+5（偏低）** |
| CABBAGE_PULT（控制，投手）| originY=−12 + `ReleaseLobbedShot` −5 | 430 | −12 | 418 | 413 | **413**（spawnY；原始采样 412.562744=413+1 tick 屋顶斜坡 −0.437255859）| **0（正确）** |
| STARFRUIT（负向控制）| `StarFruitFire` 直加 `mY+25`，无 pot | 150 | 25 | 175 | 175（无 −5）| **175** | **0（正确）** |

- 所有六个对象 `potAtCell=True`；四个失败射手的 `ActorSprite._drawHeightOffsetY` 均 −5（pot 存在且高度偏移已生效；例如 `p800c:208` 的 `drawHeightOffsetY=-5`）。Cactus 的 `shoot.originY=23` 其 `ActorDefinition.Shoot.Layer=body`，是 5-1 的真实首弹形态。
- 证据原文（800，`work\runs\w5rev24vis_p800c\run.log:208-211`；1280 同 `:208-211`）：
  - `R24V FAIL B1 PEASHOOTER source Plant.cpp:4658-4660 pot -5 (all Plant::Fire callers): expected Y=180.699997 = base 185.699997 - 5; actual Y=185.699997 | ... actorY=170 ... muzzleY=15.7000008 baseY=185.699997 expectedSourceY=180.699997 actualY=185.699997 ... delta=5 ...`
  - `… REPEATER … expected Y=245.699997 = base 250.699997 - 5; actual Y=250.699997 …`
  - `… THREEPEATER … expected Y=305 = base 310 - 5; actual Y=310 …`
  - `… CACTUS … expected Y=383 = base 388 - 5; actual Y=388 …`
  - `R24V PASS B1 CABBAGE_PULT … expected Y=413 = base 418 - 5; actual Y=413 …`（`:212`）；`R24V PASS B2 negative-control STARFRUIT … actual Y=175 expected=175 …`（`:213`）
  - `R24V PASS B0 all six real projectiles spawn at this project's recorded basis: straight/stall = actor.Y + origin (muzzle/fixed); lobbed control = that basis - 5 …`（`:207`）
- 探针每次捕获的完整字段（其 `ProjX` 可见已过一个 `AdvanceLobMotion`/步的 `r.Step`）：`p800c:194-200` / `p1280c:194-200`：`capture REPEATER | step=52 … projY=250.699997 … baseY=250.699997 … sourceExpectedY=245.699997 delta=5`；`capture PEASHOOTER | step=121 … 185.699997 … 180.699997 … delta=5`；`capture CACTUS | step=154 … 388 … 383 … delta=5`；`capture THREEPEATER | step=168 … 310 … 305 … delta=5`；`capture CABBAGE_PULT | step=138 projY=412.562744 slopeDelta=-0.437255859 spawnY=413 … baseY=418 sourceExpectedY=413 delta=0`；`capture STARFRUIT | step=132 projY=175 … baseY=175 … sourceExpectedY=175 delta=0`。
- 两窗窗口/根偏移断言：800 `window=800x600 visible=800x600 offset=(0,0)`（`p800c:14-16`）；1280-Wide `window=1280x720 visible=1066x600 offset=(133,0)`（`p1280c:14-16`），`R24V PASS A … sceneRootX=133`（`:163`）；两窗弹体/actor 世界 Y 逐项完全相同（根偏移只作用于呈现，未参与 spawn）。`R24V SUMMARY … pass=14 fail=4`（`:222`、`:294`）。

### 2.4 影响、可达性与为何前 23 轮未命中

- **可达**：5-1 的 33 张 chooser 池含 PEASHOOTER/SNOW_PEA/REPEATER/THREEPEATER/CACTUS 等全部常规射手；5-1 的每个可种植格都只能靠预置花盆（25 盆，cols 0..4），玩家把任意普通射手种在任一盆上，普通 `Plant::Fire` 出膛原点就偏低 5px。本席 4 个真卡+真盆+真 `rt.Step`+真实同步首弹已复现（未用 5-2..5-10，未改数据）。
- **可见/玩法后果**：直线弹的 `mPosY` 整段飞行不变，所以弹体自出膛到命中全程比原版低 5px（不是单帧抖动），同时 40px 弹体命中矩形与 `PeaAboutToHitTorchwood` 等基于弹体 Y 的判定也整体下移 5px；对 SnowPea/Repeater/Cactus 等的 `Shot` 事件与部分枪口粒子（`ReleaseShot` `:1539-1546` 用同一预减 y）同样低 5px。X 不受影响，RNG 不消耗，故不是 RNG/通关阻断，属于源坐标/呈现偏差，severity 低–中。
- **同源范围**：`ReleaseShot` 是全部非 LOBBED 射手的公共出口（`ActorSimulation.cs:1493-1527`），所以任何走 `Plant::Fire` 的射手（如 SNOW_PEA、SPLIT_PEA、PUFF-SHROOM、FUME-SHROOM 等）在同一花盆上都是同一缺陷；本席只实测了上述 4 种（CABBAGE 已正确、STARFRUIT 按源不受影响）。未实测的物种只作同代码路径推断，不写成实测 PASS。
- **为什么前 23 轮未命中**：R49 的 `R83 REVIEW19-MECH-02` 只核对 Cabbage 投手出膛 `(45,323)`（它正好走唯一补了 −5 的 `ReleaseLobbedShot`）；R49 的其余射手断言只看伤害/命中/RNG，没有读取非投手首弹出膛 Y 与 `Plant.cpp:4660` 对照。R85/R86 的新角度在 Squash 的绘制高度与落尘，不涉及发射原点。前 23 轮无一份报告提到 `4660` 的 −5 贯通到 `ReleaseShot`；本条是首次按它在真窗读首发弹体。
- **修法方向（只读建议，不实现）**：在 `ActorSimulation.ReleaseShot` 的普通（非 lobbed）分支对 `shoot?.OriginY ?? muzzleY` 加 −5：当 `host.HasFlowerPotAt(PlantStackRules.CellColumn(actor), actor.Row)` 且该 actor 是走 `Plant::Fire` 的射手时为 `y -= 5f`（避免给 Starfruit 的 `StarFruitFire` 误加；Cabbage 已在其分支处理，不要双扣）。更贴合源的做法：`ReleaseShot` 在 `projectile.Motion != Lobbed` 且 `HasFlowerPotAt(...)` 时扣 −5，并在改后给 Peashooter/SnowPea/Repeater/Threepeater/Cactus/SplitPea 真窗双窗各补一条首弹出膛 Y 断言（Cabbage/Starfruit 控制保持）。

## 3. 独立探针自纠（不计产品 FAIL，透明记录）

- 首跑 `w5rev24vis_p800`（oracle 未扣 lob 一步斜坡）：Cabbage 原始 `projY` 是释放后已走 1 个 `AdvanceLobMotion` 步的 Y，oracle 把 412.562744 直接与 413 比；修成 `spawnY = projY − slopeDelta`（slopeDelta=GetPosYBasedOnRow(projX,row,Roof)−GetPosYBasedOnRow(baseX,row,Roof)=−0.437255859）后 Cabbage PASS、spawnY=413。
- `w5rev24vis_p800b` 的 B0 汇总 oracle 仍把 Cabbage（已正确 −5）与直线射手一起要求等于 base；改为“直线=base、投手控制=base−5”后，最终 `p800c`/`p1280c` 为 **14 pass / 4 fail**。四个 FAIL 是同一产品根因（`REVIEW24-VIS-01`），不是探针 oracle 失败。`p800b` 保留作自纠证据。

## 4. 官方 R49 双窗 fresh（既有 126 项全绿，不含本新 FAIL 的检查项）

- 800×600：`runs\w5rev24vis_r49_800\run.log` exit0；`:1899 R49 SUMMARY … pass=126 fail=0`；`:535 VALUES pass=91 fail=0 potCount=25`；`:536 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`；`:1877 R86 ROOF DUST … center=(487,317) expected=(487,317) dustZ=275`；`:1879 R85 DRAW … drawHeight=-5 … drawHeightLand=-5 dynamicDrawDelta=0`。
- 1280×720-Wide：`runs\w5rev24vis_r49_1280\run.log` exit0；同 `:1899` 126/0、`:535` VALUES、`:536` 同 digest、`:1877/:1879` 同值；`:15` visible=1066×600。
- 官方 R49 的 126 项全部通过，说明它自己的覆盖（列高度/Squash 落地尘粒/Cabbage 120tick 门控/长轨迹/RNG/层序/宽屏等）没有回归；但它的 126 项里没有“普通射手在花盆上首弹出膛 Y 对 `Plant.cpp:4660` 的 −5”的断言，所以 126/0 不能覆盖新 FAIL。

## 5. 门禁与工作树状态

- `pwsh tools\fidelity\CoordinateGate.ps1` → `COORDINATE GATE PASS: no viewport/window/screen-pixel API in actor/rule simulation files (202 files scanned)`。
- `pwsh tools\fidelity\LevelIdGate.ps1` → `LEVEL-ID GATE PASS: no level-id string literal in generic LevelRuntime/Interpreter/Validator/WaveBudget/Actors/Core/Simulation (183 files scanned)`。
- 写本文件前 `git status --short` 仅 `?? docs\INDEPENDENT_W5_M1_REVIEW24_MECH_R141.md`（另一席，未动）；HEAD 仍 `4ee55a4`。本席只在仓库内新增本文件。

## 6. 复现命令与证据路径

```powershell
# 官方 R49 双窗（-NoBuild；exit0，126/0 each）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev24vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev24vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席 fresh 独立探针（最终：两窗各 14 pass / 4 fail，4 fail 同根因 REVIEW24-VIS-01）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review24-visual-r141\run-scratch.ps1 -Tag w5rev24vis_p800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review24VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review24-visual-r141\run-scratch.ps1 -Tag w5rev24vis_p1280c -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review24VisualProbe.tscn -TimeoutSec 600 -NoBuild
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| 官方 800 log / 1280 log | `runs\w5rev24vis_r49_800\run.log`（`:535,536,1877,1879,1899,2436`）；`runs\w5rev24vis_r49_1280\run.log`（`:535,536,1877,1879,1899,2433`） |
| 新探针 800 / 1280-Wide logs | `work\runs\w5rev24vis_p800c\run.log`（window `:14-16`；battle `:163`；planted `:187-193`；capture `:194-200`；checks `:201-213`；SUMMARY `:222`；META `:294`）；`work\runs\w5rev24vis_p1280c\run.log` 同号（`:14` window=1280x720 visible=1066x600 offset=(133,0)） |
| 新探针源码/场景（仓库外） | `work\w5-review24-visual-r141\scratchproj\src\Dev\W5Review24VisualProbe.cs` SHA-256 `298BD401B8C0414CA6CE0C1EEDF48395120697158416CC716ACD1814F1FD591D`；同名 `.tscn` `353CD836EAE0BAAC5E0ED63DD7739CB9717DFDE6DAA0A9F77D23E2309F267226`；runner `work\w5-review24-visual-r141\run-scratch.ps1` |
| 真窗截图 800 | `work\runs\w5rev24vis_p800c\w5rev24vis_p800c_A_peashooter_shots_on_roof_pots.png`（800×600，692,515 bytes；同屏真实射手/盆/弹体，仅作可达性场景确认） |
| 探针自纠首跑 | `work\runs\w5rev24vis_p800\run.log`（首次 lob oracle 未扣 slopeDelta）、`work\runs\w5rev24vis_p800b\run.log`（B0 分组 oracle；13/5）；均仓库外、非产品偏差 |
| 原版 −5 源证据 | PvZ `Lawn\Plant.cpp:4658-4660`；分支 `:4564-4568,4589-4595,4625-4628,4635-4646`；负向控制 `:913-944,930` |
| 项目断点 | `src\Actors\ActorSimulation.cs:1493-1527`（`:1501-1502` y 公式；`:1524-1527` 非 lob 出口）；`src\Actors\ShooterComponent.cs:418-423`（仅 lob 有 −5）、`:359-362`（多行固定 origin）；`src\Presentation\Actors\Actor.cs:291-304,314-318`；`src\Presentation\Actors\ActorSprite.cs:1404-1410,1512-1523,1584-1585`；`src\Actors\ActorDefinitions.cs:549-577`；`src\Data\GameData\actors.json:202,740,960,2285,3558`（muzzle/origin 数据） |
| 静态门禁 | 本轮 `CoordinateGate` PASS 202 files；`LevelIdGate` PASS 183 files（输出见本轮工具记录；本文件生成前执行） |

## 7. 诚实残余（未跑/未计 PASS）

- 未跑：全量 Core（作者称 1940/0）、golden、selftest、validate-data、capability、R105/R74/R60/R80 等旧探针、HD=true、全屏、中文、1024/1920、5-2..5-10 真窗；未重新跑 `dotnet build`（官方两窗均 `-NoBuild`）。
- 新 FAIL 的实测样本是 5-1 真实 6 卡（4 个普通 Fire 射手 FAIL + Cabbage 控制 PASS + Starfruit 负向控制 PASS），双窗各 1 次、每株取首发；未对同一射手的第二发/Repeater 第二弹/后续 120 tick 逐发复测（同公式路径）。未逐一实测 SNOW_PEA、SPLIT_PEA、PUFF-SHROOM、FUME-SHROOM 等其余 `Plant::Fire` 射手（同 `ReleaseShot` 代码路径，未计 PASS）。
- 本轮只裁视觉/坐标/宽屏；新 FAIL 属于出膛坐标/弹体视觉位置，是否同时影响具体命中 case 的胜负不在本席断言范围（只指出 40px 弹体矩形整体下移 5px 的几何后果）。发布综合判定由 lead 汇合三席与全量门禁。

**最终判定（第二十四轮视觉 / 坐标 / 宽屏席）：FAIL — 1 个新 FAIL `REVIEW24-VIS-01`：屋顶花盆上普通 `Plant::Fire` 射手的出膛 Y 缺源 `Plant.cpp:4658-4660` 的统一 −5；800×600 与 1280×720-Wide 实测 PEASHOOTER/REPEATER/THREEPEATER/CACTUS 首弹均 = 项目 pre-pot basis（185.699997 / 250.699997 / 310 / 388）而源应 180.699997 / 245.699997 / 305 / 383，全部 +5px 偏低；Cabbage 控制 413=418−5 PASS，Starfruit 负向控制 175=150+25 PASS。官方 R49 双窗虽 126/0 同 digest，但未覆盖该点；静态两门禁 PASS。**
