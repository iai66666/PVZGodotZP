# W5-M1 第十四轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review14-visual`（独立只读；未参与 R49–R76 制作，也未参与前十三轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review14`。
> 项目：`D:\all\项目\PVZGodotZP`；`HEAD=baffadaddd21484d4e106bf698d810baf4c6a8d5`（baffada，R76）。开工与收尾 `git status --short` 均为空、`git diff --check` 干净；本席未改 production/test、未 commit，仓库内唯一新增为本文档。
> 原版：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。runner：lead 指定的 `work\r142-chooser-rerun.ps1`；独立探针 runner `work\r142-review14-visual-scratch.ps1`（只把 project 指向仓库外本轮 scratch 副本 `work\w5-review14-visual-r141\scratchproj`，其 `src` 与主仓 HEAD 逐文件镜像）。
> 环境：Windows 真窗（非 headless）、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、en、800×600 与 1280×720 `-Wide`（可见 1066×600，rootX=133）、无 HD、非全屏。
> 已读：FIDELITY_GATES；USER_BUG_LEDGER（§1、A/B/D/F/G、§6 V0–V9）；WORLD5_SCOPE（§0–§3、§5–§8）；W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73/R75/R76；前十三轮 `INDEPENDENT_W5_M1_REVIEW{,2..13}_{VISUAL,MECH,DATA}_R141.md`（各卷结论/FAIL/复核项；第 13 轮 VISUAL 全文；本轮相关 R75/R76 diff 与源函数逐行核对）。

## 0. 结论（先给 lead）

**FAIL — 第十四轮视觉 / 坐标 / 宽屏席找到 1 个新 FAIL 根因（2 个可见表现：阳光与金币）；R75 的三项修复与 R76 的 SunSprite 位置修复主路径双窗复验均 PASS。**

| 编号 | 级别 / 门 | 结果 | 摘要 |
| --- | --- | --- | --- |
| **REVIEW14-VIS-01** | 中（G6 视觉等价 / G1 双窗呈现一致；5-1 每次自然收集天空阳光都可见，金币由掉落/测试生产路径可见） | **新 FAIL（R75 引入）** | R75 把宽屏运行时 collection target 固定回 content (45,30)/(39,558)，在 `SyncSunViews/SyncCoinViews` 里用 `view.Apply(sun/coin, visualTarget)` 后只平移 `view.Position`。但 `SunSprite.Apply`/`CoinSprite.Apply` 仍用**未加呈现偏移的 runtime token 坐标**到 `collectTarget=visualTarget` 的距离计算 `Scale/Alpha`；该距离在宽屏始终 ≥133px，因此 collected 阳光/金币的 **scale/alpha 始终被 clamp 成 1.0/1.0**，飞到 HUD 图标上（实际屏幕距 10.7 / 14.8px）仍 full-size/opaque 后突然消失；800×600 则按源码在末帧缩到 0.5/0.35（阳光）与 0.572/0.401（金币）。 |

本轮只裁 5-1 的视觉 / 坐标 / 宽屏与 R75/R76 直接回归；全项目是否可发布仍由 lead 综合其他两席与全量门禁。

## 1. 本轮 fresh 基线与实跑

| 检查 | 本轮实测 | 证据（`D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 runner + `R49W5M1Probe` 800×600（含 build，新 tag） | exit 0；**109 pass / 0 fail**；VALUES pass91 fail0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True；`VIS03 sunTarget=(45.0,30.0) coinTarget=(39.0,558.0) rootX=0.0 firstSkySun=(411.0,60.0) value=25 collectBattleTick=591 arrivalBattleTick=671 latencyBattleTicks=80 latencySteps=80 expectedFlightTicks=79 sunBefore=50 sunAfter=75` | `runs\w5rev14vis_800\run.log:1380,1382,1774`（`===== META exit=0 timedOut=False`） |
| 同探针 1280×720 `-Wide -NoBuild`（新 tag） | exit 0；**109 pass / 0 fail**；同 VALUES；`VIS03 target/latency` 逐值同 800（rootX=133.0，spawnWait=590、collectTick=1679、arrivalTick=1759、80/80 全同） | `runs\w5rev14vis_1280\run.log:1380,1382,1774` |
| 本席独立探针 `W5Review14VisualProbe` 800×600 | exit 0；**39 pass / 0 fail** | `runs\w5rev14vis_p800_clean\run.log:746`（5 png） |
| 同独立探针 1280×720 `-Wide -NoBuild` | exit 1（门禁因真 FAIL）；**37 pass / 2 fail** | `runs\w5rev14vis_p1280_clean\run.log:746`；FAIL `:384,393`（摘要后重复 `:908,930`）；5 png |
| 静态门禁（主仓 fresh） | `CoordinateGate.ps1` **PASS 202 files**；`LevelIdGate.ps1` **PASS 183 files**；两者 exit 0 | `work\w5-review14-visual-r141\coordinate-gate.log`、`levelid-gate.log` |
| 工作树 / 提交 | 开工收尾 `git status --short` 空；`git diff --check` 无输出；`HEAD=baffada…` | 本会话命令 |

**实看截图（fresh，独立探针）**：两窗各有 `cursor_grid_preview_{cabbage_pult,chomper,puff_shroom}.png`、`sun_last_flight_before_credit.png`、`coin_last_flight_before_credit.png`。我另对 HUD 区域放大查看：1280 的最后一帧阳光是一个 full-size、opaque 的大太阳盖在 HUD 图标前（`work\w5-review14-visual-r141\crop1280_sun_last.png`），1280 金币也是 full-size 不透明（`crop1280_coin_last2.png`）；800 的末帧金币明显变小、变半透明（`crop800_coin_last.png`）。

**探针自纠（不计产品 FAIL）**：`w5rev14vis_p800b` 的 2 条 FAIL 是夹具/断言问题：① Puff-shroom 真实种植位置带 PlantInitialize X 抖动（x=196，非 grid 200），我按 ±0.6 找 actor 漏掉了；改 ±30 后 `P_09` handle=37、spriteY=300 正确；② 我给金币附加的“末帧 scale≤0.51”阈值不适用金币（<12px 计分，800 末帧 dist=11.45 → 0.5724），已删该附加阈值，只保留源码的按实际距离计算期望的检查。最终 clean 双窗见 §1。

## 2. R75 / R76 修复双窗独立复验（PASS）

### 2.1 R75 REVIEW13-VIS-01 — 空盆种植格 ghost 补盆偏移（PASS）

同一真实 5-1（真 chooser 选 `CABBAGE_PULT,CHOMPER,PUFF_SHROOM,SCAREDY_SHROOM,BLOVER,CHERRY_BOMB`；真实卡、真实 25 盆）双窗逐值相同：

| 选中 seed | 格 | 置入前 `_plantGridPreview.GlobalPosition.Y` | 公式期望 = GridY + defStatic + potOff | 真种下像素 `ActorSprite.GlobalPosition.Y` | 结论 |
| --- | --- | ---: | ---: | ---: | --- |
| CABBAGE_PULT | (0,2) | **335** | 340 + 0 + (−5) = 335 | 335 (P_33, stateY 340) | PASS |
| CHOMPER | (1,1) | **225** | 235 + 0 + (−10) = 225 | 225 (P_07, stateY 235) | PASS |
| PUFF_SHROOM | (2,2) | **300** | 300 + 5 + (−5) = 300 | 300 (P_09) | PASS |
| SCAREDY_SHROOM | (3,3) | **351** | 365 + (−14) + 0 = 351 | 351 (P_14) | PASS |
| BLOVER | (4,0) | **85** | 90 + 0 + (−5) = 85 | 85 (P_28) | PASS |
| CHERRY_BOMB | (4,1) | **170** | 175 + 0 + (−5) = 170 | 170 (P_03) | PASS |

- 题主只测了 Cabbage/Chomper；本席扩到 6 张不同偏移的 5-1 真实卡：Cabbage/Chomper 之外新增 **Puff（static +5、盆默认 −5 抵消）、Scaredy（−14、盆 0）、Blover/Cherry（默认 −5）**，覆盖正/零/负盆偏移。双窗逐值同（800 preview `:176,184,192,201,208,215`；真种下对照 `:182,190,199,206,213,220`；1280 同行号）。
- **手持 cursor ghost 仍按 board=null 静态**：六 seed 的 `_plantCursorGhost.GlobalPosition.Y` 分别为 270/165/235/281/20/105，均等于 pointerY + defStatic − 60（Cabbage 若误加盆偏移会变 265）；双窗 PASS（800 `:177,185,193,202,209,216`，1280 同行号）。
- 根因确认：`src\Level\LevelScene.cs:2342-2350` `PlantCursorCellHeightOffset` 只在 `_bridge.HasFlowerPotAt(gridX,gridY)` 为真且非 flowerpot 时加 `definition.FlowerPotHeightOffsetY`；`ActorSceneBridge.cs:1557-1570` 找 live、非 preview、`!IsNotOnGround` 的盆；`FlowerPotRules.cs:217-219` 纯函数。对照 PvZ `CursorObject.cpp:323` + `Plant.cpp:3538-3581`（`GetFlowerPotAt`、`aPot->mSquished`、`theSeedType != SEED_FLOWERPOT`、`PlantFlowerPotHeightOffset(seed,1)`）；`Plant.cpp:3486-3536` 表：Chomper/Plantern −10、Scaredy 0、其余默认 −5，与 actors.json 数据一致。
- 本席还核了 `PlantRowDrawOffsets`：屋顶上 Spikeweed 的 `CanPlantAt` 恒 `PLANTING_NEEDS_GROUND`（PvZ `Board.cpp:2814-2819`，即使有盆也因 `StageHasRoof()`），所以 cursor preview 不进入 Spikeweed 的 per-row 分支；R75 的通用加盆偏移未破坏 5-1 可种格。

### 2.2 R75 REVIEW13-VIS-02 — late-fail legacy replay → Rebuild 复位共享 bridge（PASS）

本席独立复现（生产 `TryCaptureMidlevelSnapshot` @Chooser tick676 flag=True → 置 false/省略字段且 `Sun += 1` → `SaveMidlevelResume` → 新 `LevelScene` AddChild 的 `_Ready` 走 `ReplayMidlevelSnapshot` 失败 → `ClearCurrentLevelResume(invalid-resume)` → `RebuildActorsAndRuntime`）：双窗同值

- 复建后 `phase=Intro tick=0 prompt=False runtimeFlag=True bridgeLegacy=False resumeCleared=True`（800 `:650`，1280 同行号）；`R75` 的 `finally` 回滚 + `LevelRuntime` 构造器单 owner 复位两条都在。
- 真行为：随后真实 `SeekTo` 到 Chooser→ConfirmChooser→Battle，先 `Bridge.Spawn` 老 `Z_21` AtBottom row0 x200 targetCol2（handle127），再用真实 CARD CABBAGE_PULT 种 (2,0)（handle128，Cooldown 10）；`Step()` 后 `cooldown=9`、`OnBungeeState=1`、`bungeePhase=7`、`bungeeTarget=128`（800 `:733`，1280 同行号）→ source plants-first 已实际恢复，而非只字段。
- 再次 capture `PlantsFirstTickOrder=True` 且 JSON 含 `"PlantsFirstTickOrder":true`；双窗 PASS。

### 2.3 R75 REVIEW13-VIS-03 — 宽屏 runtime SunCollectTarget 固定、到账不再随窗口（PASS）

- 官方 R49 双窗 `VIS03` 逐值同：`sunTarget=(45.0,30.0) coinTarget=(39.0,558.0)`，800 rootX=0 / wide rootX=133；自然首枚天空阳光 `(411,60)` value25；`spawnWait=590 collectBattleTick=591 arrivalBattleTick=671 arrivalTick=1759 latencyBattleTicks=80 latencySteps=80 expectedFlightTicks=79 sunBefore=50 sunAfter=75 collectedCount=1`（`runs\w5rev14vis_{800,1280}\run.log:1380`）。
- 本席独立探针再次验证：双窗 `runtime credit ... credited=True before=50 after=75 value=25 steps=79 target=(45,30) coinTarget=(39,558)`，`wide=False` 与 `wide=True` 同行号 `:383`。到账 tick/`Sun`/`SunCollectedCount` 不再因窗口分叉；R75 VIS-03 主修复成立。
- 只裁 runtime/gameplay；**视觉层新问题见 §3**。

### 2.4 R76 — R75 引入的非采集 SunSprite Position 回归已修好（PASS）

- 独立探针在第一次自然天空阳光（尚未收集）后 `SyncSunViews`：800 `view.Position=(411,60) token=(411,60) rootX=0`；1280 `view.Position=(411,60) token=(411,60) rootX=133`（两边 `:366`），不再停在 (0,0)；屏幕位置 = content + root（800 `411,60`；wide `544,60`），与内容坐标一致。
- 因 R49 早段未覆盖此路径，R76 的修正确实关闭了上轮 R105 的回归；本席没有重跑全部旧探针（R105/R102/R108/R113/R114 的 author 矩阵），只做了该直接检查。

## 3. 新 FAIL — REVIEW14-VIS-01：宽屏 collected 阳光/金币的 scale/alpha 按错误距离计算，飞抵 HUD 前不缩小不淡出

### 3.1 实测（双窗同 seed、同自然事件；最后一次「可见」帧）

| 观测 | 800×600 | 1280×720 Wide |
| --- | --- | --- |
| 自然首枚 sky sun | `(411,60)` value25；battle tick 591 spawn | 同 |
| 采集后到到账步数 / 结果 | steps=79（battle 80）；Sun 50→75，credited=True | 同（Sun 50→75，credited=True） |
| 最后一帧 token | `(52.7540131,30.6355762)`，runtime dist **7.7800** | 同 token / 同 runtime dist |
| `SunSprite.Position`（含呈现 parent offset） | `(52.7540131,30.6355762)` | **`(-77.287384,30.6355762)`**（offsetX=−133×progress） |
| 实际屏幕到 HUD `(45,30)` 的可见距离 | **7.7800** | **10.7315**（`view + root133 = (55.7126,30.6356)`） |
| 实测 `Player.Scale.X` / `Player.Opacity` | **0.5 / 0.35** | **1.0 / 1.0** |
| 按实际可见距离的源码期望 scale / alpha | `clamp(7.78*.05,.5,1)=0.5` / `clamp(7.78*.035,.35,1)=0.35` | **0.5365727 / 0.3756009** |
| 判定 | PASS（与源码一致） | **FAIL**（`:384`） |

金币同源（`SpawnCoinForTest(Gold,300,300,Coin)` 的真实 `AddCoin` 路径 → 真实 `CollectCoinAt`）：

| 观测 | 800×600 | 1280×720 Wide |
| --- | --- | --- |
| 末帧 token | `(46.8565712,549.673889)` | 同 token |
| `CoinSprite.Position.X`（parent offset） / 实际屏幕到 bank `(39,558)` | 0 / **11.4477** | **−128.628799** / **14.7933** |
| `CoinSprite.AppliedScale` / `AppliedAlpha` | **0.5723850 / 0.4006695** | **1.0 / 1.0** |
| 按实际可见距离期望 | 0.5723850 / 0.4006695 | **0.7396662 / 0.5177664** |
| 判定 | PASS | **FAIL**（`:393`） |

证据：`runs\w5rev14vis_p800_clean\run.log:382-384,392-393`；`runs\w5rev14vis_p1280_clean\run.log:382-384,392-393`（clean summary `:746`，800 `39 pass/0 fail`、1280 `37 pass/2 fail`）。截图：两窗 `sun_last_flight_before_credit.png`、`coin_last_flight_before_credit.png`；放大裁剪 `work\w5-review14-visual-r141\crop1280_sun_last.png`（full-size 太阳覆盖 HUD 图标）与 `crop1280_coin_last2.png`（full-size 金币压在钱槽上）对比 `crop800_coin_last.png`（800 可见缩小半透明）。

### 3.2 原版对照 / 根因

- PvZ `Lawn\Coin.cpp:670-689` `Coin::UpdateCollected` 先把 `mPos` 向目标移动，再设 `mCollectionDistance = sqrt(aDeltaX²+aDeltaY²)`（移动前距离）；`:723-726` sun<8 / money<12 计分；`:728-729` `mScale = clamp(mCollectionDistance*.05,.5,1)*GetSunScale()`；`:775-780 GetColor` `alpha = clamp(mCollectionDistance*.035,.35,1)`。即 **scale/alpha 依据的是到真实绘制目标的当前距离**；快到 HUD 时阳光应缩到约 0.5/0.35，金币应缩到约 0.57/0.40（800 实测正是如此）。
- 项目 `src\Presentation\Actors\SunSprite.cs:51-58`：`Position = new Vector2(sun.X,sun.Y); distance = Position.DistanceTo(collectTarget); scale=CollectedScaleForValue(value,distance); alpha=Clamp(distance*.035,...)`。`src\Presentation\Actors\CoinSprite.cs:74-81` 同：`current=new(coin.X,coin.Y); distance=coin.Collected ? current.DistanceTo(collectTarget) : 0` 用于 scale/alpha。
- R75 `src\Level\LevelScene.cs:3186-3188` 定义 `sunVisualTarget = runtime.SunCollectTarget + (-shift,0)`；`:3213-3214` 先 `view.Apply(sun, sunVisualTarget)` 再 `view.Position += (-shift*flightProgress,0)`。金币 `:3261-3262,3294-3295` 同构。于是 `Apply` 里参与 `distance` 的 `Position` 是**尚未加 parent 视觉偏移**的 runtime token（≈45 或 39）到已经被减了 133 的 `visualTarget`（−88 / −94）的距离：在宽屏始终约 133+，`scale`/`alpha` 恒 clamp 到 1.0；之后 parent `Position` 才把画面移到 HUD。800（shift=0）此距离恰等于真实可见距离，所以 800 正确。
- 即 `visualTarget` 与 `Apply()` 的 `Position` 假设不一致：**给 Apply 一个视觉目标，但给它的是未偏移的 runtime 坐标**。R75 报告 §3 写“collected 的 scale/alpha 仍按 HUD 落点”，但宽屏实测在视觉已离 HUD 仅 10.73 / 14.79px 的末帧却是 1.0/1.0；上一轮修复前（target 直接是 −88/−94）是正确缩小/淡出但到账晚 tick。这是 R75 把 credit 与呈现拆分时新引入的呈现回归，不是 W4 旧账。
- **影响**：5-1 的天空阳光是自然必现（本轮首个太阳即复现）；金币可在掉落/击杀路径出现。宽屏玩家看到阳光/金币以最大尺寸全不透明砸在 HUD 图标上后突然消失，看不到源版靠近时的缩小与淡出（G6 可见行为不等价，双窗呈现不一致）。不改游戏逻辑/RNG/credit（那些 R75 已对）。

### 3.3 返修方向（仅描述，不改代码）

让 `Apply` 用来算 scale/alpha 的距离与真实绘制位置一致：宽屏分支可把呈现偏移 **先**加到 token 的视觉坐标（或把 `distance` 改为 `|(token + presentationOffset) − visualTarget|`），同时保持 `view.Position` 的最终结果与 runtime token 不变；或者让 `Apply` 接收独立的 `distanceTarget`/`visualPosition`，不把 `visualTarget` 当成 `Position` 的参考点。`SunSprite` 与 `CoinSprite` 需一起修（同一 bug；金币还含 `_Draw` 的 local-space）。补双窗「最后一次可见帧」断言：`AppliedScale/Opacity` 等于按实际屏幕坐标到 HUD 的距离（sun 例：800 0.5/0.35，wide 预期 0.5366/0.3756 而当前 1/1）；并保留 R75 的 runtime target/credit 同 tick 断言（`:383`）不能让这次视觉修复重新改玩法。

## 4. 本轮换的新方法 / 新角度

1. **不只验到账 tick，还读最后一帧视图 scale/alpha**：前 13 轮（含 review13）只量 `rt.SunCollectTarget` 与到账 latency；本轮在同一自然天空阳光、双窗同 tick 读 `SunSprite.Player.Scale.X/Opacity` 和 `view.Position`，并把 `view.Position + root` 换成屏幕可见距离和 source `Coin::UpdateCollected` 的 clamp 公式对照 → 抓到 R75 新呈现 bug。
2. **金币同类路径**：用 `SpawnCoinForTest(Gold)` 的真实 `AddCoin` 路径 + 真实 `CollectCoinAt`，读 `CoinSprite.AppliedScale/AppliedAlpha`，证明不是阳光一处而是 Sun/Coin 同根。
3. **cursor grid 扩成 6 张真实 5-1 池卡（含正/零/负盆 offset）**，并一一对照真种 `ActorSprite.GlobalPosition.Y`；同时检查 held ghost 仍是 board-null 静态（防误把盆偏移加到手上）。
4. **截图放大实看**：把最后一帧阳光/金币 HUD 区域放大，与 800 小图对照（不是只看数值）。
5. R75 VIS-02 用实际 `TryCaptureMidlevelSnapshot`→tamper→profile→新 `LevelScene.AddChild` `_Ready`→Rebuild→真实再种 Cabbage 验证 tick 序；R76 用独立直接断言非采集 SunSprite Position。

## 5. 残余 / 未证（不写成 PASS）

- 本席只裁 **5-1**；5-2..5-10、HD、中文、全屏、听感、逐帧动画/粒子/音频不在本轮范围。未自然通关整关。
- 新 FAIL 只在 5-1 的首个自然天空阳光与测试生产路径金币上实测；其它太阳（向日葵产出的 15 值阳光/落天 sun）与银/金/钻石的 collected 同根应由修后双窗补测。未做逐像素 bbox 面积，只做了视图属性 + 放大截图。
- 未跑 Core / validate-data / selftest / golden / CapabilityReport（其他席范围）；只跑主仓 R49 双窗、两条静态 gate、独立探针双窗；未全复跑 R105/R102/R108/R113/R114 等旧宽屏 probes（R76 报告称其通过；本席仅直接验 R76 的非采集 SunSprite 位置）。
- `flightProgress` 是 R75 的插值近似（R75 自己 §5 已承认），本席没有把它单独列 FAIL；本轮新 FAIL 是**即使按 R75 自己“scale/alpha 按 HUD 落点”的目标也未做到**（实际 1/1）。宽屏末帧实际屏幕距离 10.73/14.79px 比 800 的 7.78/11.45 稍大，也来自该近似；返修时一并考虑。
- 前 13 轮的全部旧断言在本轮 R49 双窗 109/0 中仍过（R75/R76 新增的 R75 VIS-01/02/03 断言全 PASS），本席未发现其它新 FAIL。

## 6. 复现命令与证据索引

```powershell
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev14vis_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev14vis_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 900 -NoBuild
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review14-visual-scratch.ps1 -Tag w5rev14vis_p800_clean -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review14VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-review14-visual-scratch.ps1 -Tag w5rev14vis_p1280_clean -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review14VisualProbe.tscn -TimeoutSec 900 -NoBuild
```

- 官方 R49：`D:\all\项目\DSH工作区\runs\w5rev14vis_800\run.log`、`…\w5rev14vis_1280\run.log`（各 1774 行；`VIS03` `:1380`、SUMMARY `:1382`、META `:1774`；各 31 png 由探针生成）。
- 独立 R14V：`…\runs\w5rev14vis_p800_clean\run.log`（746 行，39/0，5 png）；`…\runs\w5rev14vis_p1280_clean\run.log`（746 行，37/2，5 png）。
  - 新 FAIL：800 `:382-384,392-393`；1280 `:382-384,392-393`（重复 `:908,930`）；SUMMARY 各 `:746`。
  - R75 VIS-01：两窗 `:176,184,192,201,208,215`（6 seeds preview pass）；held ghost `:177,185,193,202,209,216`；真种对照 Cabbage `:182` / Chomper `:190` 等（`:199,206,213,220`）。
  - R75 VIS-02：两窗 `:650`、`:733`（fallback flag/order）；R75 VIS-03/credit：两窗 `:383`；R76 非采集 view：两窗 `:366`。
  - 截图 `…\runs\w5rev14vis_p800_clean\…cursor_grid_preview_*.png`、`…sun_last_flight_before_credit.png`、`…coin_last_flight_before_credit.png`；1280 同名；放大 `work\w5-review14-visual-r141\crop800_sun_last.png`、`crop1280_sun_last.png`、`crop800_coin_last.png`、`crop1280_coin_last2.png`。
- 独立探针源（仓库外 scratch-only）：`work\w5-review14-visual-r141\scratchproj\src\Dev\W5Review14VisualProbe.cs` / `.tscn`（scratch 的 `src` 为 HEAD 逐文件镜像 + 本席探针；主仓未改）；runner `work\r142-review14-visual-scratch.ps1`。
- 静态门禁：`work\w5-review14-visual-r141\coordinate-gate.log`（PASS 202 files）、`levelid-gate.log`（PASS 183 files）。
- 关键源码：`src\Level\LevelScene.cs:3182-3224`（SyncSunViews，`:3186-3188,3213-3214`）、`:3255-3302`（SyncCoinViews，`:3261-3262,3294-3295`）、`:2342-2350,2452-2454`（pot-aware grid preview）；`src\Presentation\Actors\SunSprite.cs:46-64`；`src\Presentation\Actors\CoinSprite.cs:69-101`；`src\Level\LevelScene.Widescreen.cs:127-133`（runtime target 固定）；`src\Level\LevelRuntime.Update.cs:177-196`；`src\Level\LevelRuntime.Coins.cs:675-699`；`src\Core\FlowerPotRules.cs:217-219`；`src\Level\ActorSceneBridge.cs:1557-1570`。
- 原版：`PvZ\Lawn\CursorObject.cpp:279-327`（`:323`）；`PvZ\Lawn\Plant.cpp:3486-3536,3538-3581`；`PvZ\Lawn\Board.cpp:2814-2819`（Spikeweed roof needs ground）；`PvZ\Lawn\Coin.cpp:608-731`（`:670-689,723-729`）、`:775-790`（alpha）。
- 上轮：`docs\INDEPENDENT_W5_M1_REVIEW13_VISUAL_R141.md:99-122`；修复：`docs\W5_M1_R75.md:8-22`、`docs\W5_M1_R76.md:17-21`。

**最终判定：第十四轮视觉 / 坐标 / 宽屏席 FAIL — 1 个新根因 REVIEW14-VIS-01（宽屏 collected 阳光/金币 scale/alpha 用错距离，末帧仍 1.0/1.0）；R75 三项与 R76 修复的主路径双窗 PASS。**
