# W5-M1 第二十一轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review21-visual`（第二十一轮视觉只读席；未参与 R49–R84 制作，也未参与前二十轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review21`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`c6c219ea70fe4c6a31551059e23501bca0ab20ee`（`c6c219e`，R84）。开工 `git status --porcelain` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER_W1_W3 §1/§6 V0–V9（含 A/B/F/G/J 门禁）；WORLD5_SCOPE；W5_M1_R49..R84 各轮报告；前 20 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..20}_{VISUAL,MECH,DATA}_R141.md` 的结论、FAIL 与复核项；R84 完整组合 diff `de1c0ae..c6c219e`。
> 输入：Windows 真窗、非 headless、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、`en`、HD=false、非全屏、auto_collect=false。官方 R49 用 lead 的 `work\r142-chooser-rerun.ps1`；本席新探针用隔离 scratch `work\w5-review21-visual-r141\scratchproj` 的 `W5Review21VisualProbe`（该副本 1309/1309 个 tracked `src` 文件与 HEAD SHA-256 一致，仅额外含前轮及本轮仓库外探针）。
> 执行边界：lead 在拿到官方双窗与 fresh 800 实测后明确要求“立即落盘最终报告并给结论；不再扩跑”。因此本席**没有**继续跑新探针 1280-Wide、Core、门禁或旧探针；这些未跑项不计 PASS，也不冒充已复现。新 FAIL 在 800×600 真窗已成立，足以按“发现一处即打回”判本轮 FAIL。

## 0. 结论（先给 lead）

**FAIL（第二十一轮视觉 / 坐标 / 宽屏席）— 1 个新 FAIL：`REVIEW21-VIS-01`（低–中；G6 植物绘制高度 / R84 固定列口径未贯通呈现）。**

R84 的两项目标（covered FlowerPot 呈现冻结、mPlantCol 固定列重掷）本席均独立复验 **PASS**；官方 R49 双窗各 **124 pass / 0 fail**、同 battle digest。但 R84 只把固定种植列用于模拟查询与刷 RNG，**植物视觉的 `PlantDrawHeightOffsetFor` 仍从移动后的 `State.X` 推导当前格**。真实 5-1 的 Squash 从预置盆 (4,2) 向右跳，X 首次跨入 col5 起（step 147，X=443）呈现高度从正确的 −5 跳到 0（`dynamicHeight` 0→+5，`basePosY` −5→0，`spritePosY` −5→0）；落地 DONE_FALLING（step 186，X=450）仍为 0，而原版用固定 `mPlantCol=4` 应全程保持 −5。即从跨列第一 tick 起至少到移除，**Squash 身体及同源影子参数相对原版低了 5px**。

| 本轮 fresh 检查（HEAD c6c219e） | 结果 | 证据（除官方 log 外均在 `D:\all\项目\DSH工作区\work\`） |
| --- | --- | --- |
| R84 组合 diff `de1c0ae..c6c219e`、HEAD/worktree | 10 files / +269−5；开工 clean | §1 |
| 官方 `R49W5M1Probe` 800×600 | exit0；**124 pass / 0 fail**；digest `9C054AD5209480E2` len=1068 | `runs\w5rev21vis_r49_800\run.log:257,536,1713,1878,1894,2431` |
| 官方 `R49W5M1Probe` 1280×720 `-Wide -NoBuild` | exit0；**124 pass / 0 fail**；digest 同上 | `runs\w5rev21vis_r49_1280\run.log:257,536,1713,1878,1894,2428` |
| 本席新探针 `W5Review21VisualProbe` 800×600（最终版 p800c） | exit1（因新 FAIL）；**20 pass / 3 fail**；3 fail 属同一新根因（2 个独立实测相位 + 1 个同源影子推导检查） | `work\runs\w5rev21vis_p800c\run.log:164-212`；失败重复列 `:279-281`；META `:283` |
| R84 covered pot 冻结（P0–P6） | 独立真窗双窗复验 **PASS** | 官方两 log `:1713`；新探针 800 `:164,168-187` |
| R84 固定 mPlantCol（B0–B2） | 独立真窗复验 **PASS**（本轮无 decoy pot 的自然 5-1 也成立） | 官方两 log `:1878`；新探针 800 `:191-207` |
| **新 FAIL REVIEW21-VIS-01** | **FAIL**：跨入 col5 后应 −5 的绘制高度变 0，永久丢 5px | §2；`work\runs\w5rev21vis_p800c\run.log:191-210` |

## 1. 本轮基线 / R84 两修独立复验

- `HEAD=c6c219e`；`git diff --name-only de1c0ae..c6c219e` 只含 R83/R84 docs、`ActorInstance.cs`、`FlowerPotComponent.cs`、`PlantAnimationRates.cs`、`PlantStackRules.cs`、`ActorSceneBridge.cs`、`PlantZombieActors.cs`、R49 探针与 Core 测试。未见 R84 范围外 production 改动。
- 官方 800 第一次运行内 `PVZGodotZP.sln` build 成功；官方 1280 用 `-NoBuild`；本席 scratch 构建成功、0 errors。官方两窗 `R49 VALUES pass=91 fail=0`，`R49 SUMMARY pass=124 fail=0`；两窗同 `battleHash=9C054AD5209480E2 len=1068`；各自真实启动窗口 800×600 / 1280×720-Wide。

### 1.1 REVIEW20-VIS-01（covered FlowerPot 冻结）— 已关闭，PASS

- 新探针走真实 `LevelScene` 5-1 → Intro → Chooser（SQUASH/CABBAGE_PULT/CHOMPER/SCAREDY_SHROOM/BLOVER/CHERRY_BOMB）→ Battle，25 个预置盆；真实卡 Cabbage `TryPlant` 到预置盆 (1,1) 后再 `rt.Step()`。
- control P0：未覆盆 pot `rate=14.1541309`，`Body.Speed=1.1795=rate/12`。P1/P2：种上 Cabbage 后 `_covered=true`、模拟 `BodyAnimationRateFps=0`，真实 `ActorSprite.Body.Speed=0.00000`。P3：`Body.Advance(0.01)` 后 Cursor 仍 0（delta=0）。P3b：`Engine.TimeScale=1` 跑 20 个真实渲染帧，Cursor 仍 0（delta=0）。
- P4 防过度修：同一 Cabbage 将其 rate 临时置 0→`SyncVisualFrame` 得 `Speed=1.00000`（非 pot 的 unset→base 回退仍保留）；探针恢复原 rate。P5/P6：真实 Shovel 致死调用返回当点 pot rate=`14.062746`、covered=false；随后 `rt.Step()` rate 不变且 Body.Speed=`1.1719=rate/12`（恢复播放，不延迟二抽）。
- 官方双窗确认同一断言（两 log `:1713`）。本席 800 真窗截图：`work\runs\w5rev21vis_p800c\w5rev21vis_p800c_P_covered_pot.png`（Cabbage 已覆在预置盆）与 `…_P_exposed_pot.png`。**`REVIEW20-VIS-01` 关闭。**

### 1.2 REVIEW20-MECH-01（固定种植列 mPlantCol 重掷）— 已关闭，PASS（含其已观察到的视觉副作用继续单列 §2）

- 本席独立场景未添加 R49 作者的落点 decoy pot：5-1 原生只有 cols0..4 共 25 盆，`bridge.HasFlowerPotAt(5,2)==false`。真实卡 Squash `TryPlant(4,2)` 后 `rt.Step()`：X=360、Y=260、`PlantCellColumn=4`、几何列4、原盆 rate=0（covered）；rest `_drawHeightOffsetY=-5` 见 §2。
- 通过 `Bridge.Spawn` 放置真实 Z_01@x440,row2 作为目标（不触波次；冻结 wave/sky counter），自然 tick：`lastRisingCol4Step=146, X=439, State=3`；`firstCol5Step=147, State=3, X=443`，`PlantCellColumn` 仍4；至 `deathStep=285, X=450, geoCol=5, PlantCellColumn=4`。
- 当死亡 Step 前 clone RNG：`rateBefore=0`；死亡返回当点 pot4 rate=`10.5975075`，`10+nextFloat(5)=10.5975075` 逐值相同；`hashBefore=F534D7D0556EB078`、候选下一抽后 oracle=`F534DED0556EBC5D`、`hashDeath=F534DED0556EBC5D`（恰一抽）。无 decoy 的自然 5-1 也证明重掷写到原固定列 pot4，不再用 X=450 的 col5。
- 官方双窗（带 decoy）`:1878` 另验：deathStep=285, deathX=447, deathCol=5, plantCol=4, rateDeath=13.778021, decoy 1.2345 未动、hashBefore F534DAD0556EB591 → deathHash F534D9D0556EB3DE。不同 RNG 起点导致本席自然场景 roll=10.5975 / X450，不等于作者固定数值不构成差异；本席以自身 Step 前 clone 的 oracle 逐值闭合。**`REVIEW20-MECH-01` 关闭。**

## 2. 新 FAIL：REVIEW21-VIS-01 — 固定 mPlantCol 未传给 PlantDrawHeightOffset，跨列 Squash 丢 5px 盆高偏移

### 2.1 原版证据（固定列贯穿绘制高度）

- PvZ `Lawn\Plant.cpp:111`：`mPlantCol = theGridX;`；`:1533-1534` Squash RISING 只写 `mX/mY`，起点仍 `GridToPixelX(mPlantCol,mStartRow)` / `GridToPixelY(mPlantCol,mStartRow)`；`:1543-1546` FALLING 也只改 `mY`，**不更新 mPlantCol**。
- PvZ `Plant.cpp:2749`（`UpdateReanim`）与 `:3941`（`Plant::Draw`）：`float aOffsetY = PlantDrawHeightOffset(mBoard, this, mSeedType, mPlantCol, mRow);`。`:3538-3541` 用该列 `theBoard->GetFlowerPotAt(theCol,theRow)`；`:3574-3580` 只要该格活盆且 seed≠FLOWERPOT 就加 `PlantFlowerPotHeightOffset(seed,1.0f)`。5-1 行2 原格 col4 的预置盆一直活到 Squash 死亡当点，所以整个移动/落地呈现高度固定列为 −5；静态 `PlantDrawHeightOffsetAt(row,4/5)=0`，盆偏移 `FlowerPotHeightOffsetY=-5`。
- PvZ `Plant.cpp:3834`：Squash 影子也用 `GridToPixelY(mPlantCol,mRow)-mY`；`mPlantCol` 固定，故身体与影子参数沿用同一 −5 高度偏移。

### 2.2 项目断点（file:line）

- `src\Presentation\Actors\Actor.cs:454-462` `PlantDrawHeightOffsetFor(state, host)`：
  `var column = BoardGeometry.PixelToGridX((int)MathF.Floor(state.X));` → `height = state.Definition.PlantDrawHeightOffsetAt(state.Row, column);` → `if (host.HasFlowerPotAt(column, state.Row)) height += state.Definition.FlowerPotHeightOffsetY;`。**没有用 R84 的 `state.PlantCellColumn`**。
- `src\Presentation\Actors\PlantZombieActors.cs:535-542` 的每帧 `ApplyPlantBodyOffset` 调 `Sprite.SetDynamicDrawHeightOffsetY(PlantDrawHeightOffsetFor(State, Host))`。
- `src\Presentation\Actors\ActorSprite.cs:1296-1308` `SetDynamicDrawHeightOffsetY`：新总高度 − 旧总高度得 delta；写入 `_dynamicDrawHeightOffsetY += delta`、`_basePosition.Y += delta` 并 `ApplyDrawPosition()`，同时 `UpdateShadowTransform`。`:367-372` 把同一个 `_dynamicDrawHeightOffsetY` 加到影子 OffsetY 参数。于是 helper 在跨列时从 −5 算成 0，会实打实让 Sprite 基础和影子参数各 +5px。
- 直接对照：R84 新 `PlantCellColumn` 只进 `ActorInstance.Initialize:590-592`、`PlantStackRules.CellColumn:205-206`、`ActorSceneBridge.HasPlantAbovePotAt/HasFlowerPotAt:1550,1567` 和重掷查询；`PlantDrawHeightOffsetFor:456` 仍用 `PixelToGridX(state.X)`。其余呈现旧几何（如 `PlantZombieActors.cs:582` 的 roof col≤4 +10）本席只做静态嗅探，未在本轮真窗证明，不另立 FAIL。

### 2.3 真窗实测（800×600，fresh HEAD）

这是自然可玩路径：5-1 的选卡池含 SQUASH；行2 预置盆 col4 X=360；真实 Z_01 在 x440 进入目标范围 → Squash 真实 Card `TryPlant`、真实 `rt.Step()` 自然 LOOK→PRE_LAUNCH→RISING→FALLING→DONE_FALLING→死亡，无写 State/X 或强制动画状态。仅冻结波/天光倒计时隔离。

| tick/阶段 | 状态 X / Y | 逻辑固定列 / 当前几何列 | `_drawHeightOffsetY`（总） | `_dynamicDrawHeightOffsetY` / `_basePosition.Y` / `Sprite.Position.Y` | 源应值 |
| --- | --- | --- | ---: | --- | ---: |
| rest +1 Step | X=360, Y=260 | PlantCellColumn=4 / geoCol=4 | **−5** | 0 / −5 / −5 | −5 |
| step146, State=RISING(3) | X=439 | 4 / 4 | **−5** | 0 / −5 / −5 | −5 |
| **step147** 首次跨列, State=RISING(3) | **X=443, Y=139** | **4 / 5** | **0（+5）** | **+5 / 0 / 0** | **−5** |
| step186, State=DONE_FALLING(5) | **X=450, Y=248** | 4 / 5 | **0（+5，未恢复）** | **+5 / 0 / 0** | **−5** |
| step285 死亡；随后移除 | X=450 | 4 / 5 | —（死亡 reroll 同 Step 正确） | — | — |

- 原文：`work\runs\w5rev21vis_p800c\run.log:202`：`lastRisingCol4Step=146 preCrossX=439 preCrossState=3 preCrossDraw=-5 staticAt4=0 firstCol5Step=147 state=3 X=443 Y=139 drawHeightOffsetY=0 dynamicHeight=5 basePosY=0 spritePosY=0 pot4Rate=0`。
- `:203`：`landedStep=186 state=5 X=450 Y=248 drawHeightOffsetY=0 dynamicHeight=5`。`:208`/`:209` 为同一根因的两个独立阶段 FAIL（跨列 airborne、落地 hold），`:210` 是同一 `_dynamicDrawHeightOffsetY` 进影子参数的推导检查，不额外冒充独立像素测量。
- 变化是**从 step147 到移除前持续 139 ticks**（约 1.39s 常速）的 5px 下移（正确显示应比现画面高 5px）；不是一帧抖动。截图见 `work\runs\w5rev21vis_p800c\w5rev21vis_p800c_B_first_cross_col5.png`（Squash 在 col5 右侧空中）、`…_B_landed_done_falling.png`（落点 flatten 贴地）、`…_B_after_death.png`（移除后原 pot4 仍活）。800 图宽高 800×600；截图仅做实际可达性/场景确认，5px 差值由真窗实时节点场逐 tick 读取，非肉眼估量。
- **范围/边界**：这是 R84 遗留的旧逻辑在新固定列语义下暴露的一处呈现偏差，不是 R84 新造；修复方向是让 `PlantDrawHeightOffsetFor` 使用不变 `PlantCellColumn`（以及经验证有同一 stale-X 的呈现查询），不是回退 R84 逻辑。**新探针仅在 800×600 跑成（lead 叫停）；未直接跑 1280-Wide 的新断言，不能把宽屏该点写成实测 PASS。** 代码无分辨率/宽屏条件，官方 1280 R49 全绿只能说明其已覆盖 124 项；本席不把推断冒充实测。

### 2.4 影响与为何前 20 轮未命中

- **可达**：首通 5-1 chooser 真实可选 SQUASH，预置 cols0..4 都有盆；把 Squash 种在靠右的盆 (4,row) 并让普通僵尸走到右侧 col5 是正常玩法。任何从有盆原格跳到无盆落点列（5-1 中特为 col5..8）的 Squash 都会在 X 跨过 400 后提前失掉盆高偏移；实际落在哪列无盆都一样。
- **可见**：5px 为 1× 物理像素、未缩放；与相邻屋顶格、影子基线和落地姿态可见错位。它不会改 X/Y/碰撞/伤害或 RNG，故 severity 低–中，而非逻辑阻断。
- **前 20 轮未命中**：前 19 轮验证 Squash 逻辑/RNG 时未同时读 `_drawHeightOffsetY`；R84 新补的 R49 只检查 `Body.Speed/Cursor` 冻结与固定列 RNG（`R49W5M1Probe.cs:1920-2045`），没重验已存在的 `PlantDrawHeightOffsetFor` 在移动后是否仍按 mPlantCol。本席新角度就是“让 mPlantCol 与 State.X 分叉时同时采样 Sprite 的动态高度”，不只复跑作者断言。
- **修法方向（只读，不实现）**：`PlantDrawHeightOffsetFor` 首行 `column` 改用 `PlantStackRules.CellColumn(state)`（对移动植物返回固定 `PlantCellColumn`）；对预览/未初始化按原 fallback。R84 后应补：真实 5-1 Squash on pot(4,2) 跨列前/首跨列/落地三段，compare `_drawHeightOffsetY` 稳定为 −5；再验证 uncover/死亡后恢复与无 regress。

## 3. 未跑 / 诚实边界

- lead 叫停后**没有**再跑：本席新探针 1280-Wide、Core、CoordinateGate/LevelIdGate、validate-data、1-1 selftest、R74/R105/R60/R80 等旧探针。未跑不计 PASS；上轮结论不能代替本轮。
- 未重新验证 / 不写入 PASS：5-2..5-10、HD=true、全屏、1024/1920 新断言、音频、完整冒险。官方双窗两套运行只证明 `R49W5M1Probe` 自带的 124 项与本席 scratch 800 的 23 个断言。
- 本席 scratch 是前轮仓库外探针副本，本轮只新增 `W5Review21VisualProbe.cs/.tscn`；新 probe SHA-256 `C61D8966922C26F992A8B22FA2530BB9667DCAF8D5C682C89B5B9E2CE647D2BB`。主仓内未写任何 production/test；写入本文件前 `git status --short` 仅见另一席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW21_MECH_R141.md`。

## 4. 复现命令与证据路径

```powershell
# 官方 R49，双窗（均 exit0，124/0；800 包含 sln build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev21vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev21vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席 fresh 独立探针，800×600 真窗（20 pass / 3 fail；未继续扩跑）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review21-visual-r141\run-scratch.ps1 -Tag w5rev21vis_p800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review21VisualProbe.tscn -TimeoutSec 900
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| 官方 800 双窗摘要 / R84 断言 / meta | `runs\w5rev21vis_r49_800\run.log:257,536,1713,1878,1894,2431`；`runs\w5rev21vis_r49_1280\run.log` 同号 257/536/1713/1878/1894，meta `:2428` |
| 新探针 800 详细日志 / summary / META | `work\runs\w5rev21vis_p800c\run.log:14-16,163-212,279-283` |
| 新探针源码（仓库外） | `work\w5-review21-visual-r141\scratchproj\src\Dev\W5Review21VisualProbe.cs`（SHA-256 上列）、同名 `.tscn` |
| 真窗截图 | `work\runs\w5rev21vis_p800c\w5rev21vis_p800c_{P_covered_pot,P_exposed_pot,B_first_cross_col5,B_landed_done_falling,B_after_death}.png` |
| R84 源断点 | 项目 `src\Presentation\Actors\Actor.cs:454-462`；`src\Presentation\Actors\PlantZombieActors.cs:535-542`；`src\Presentation\Actors\ActorSprite.cs:367-372,1296-1308` |
| 原版固定列与高度证据 | PvZ `Lawn\Plant.cpp:111,1533-1534,2749,3538-3541,3574-3580,3830-3836,3941` |

**最终判定（第二十一轮视觉 / 坐标 / 宽屏席）：FAIL — 新 FAIL 1 个 `REVIEW21-VIS-01`：R84 固定 mPlantCol 未贯通呈现 `PlantDrawHeightOffsetFor`，真实 5-1 的 Squash 从预置盆 col4 跳向无盆 col5，X 首次跨列后绘制高度由 −5 永久跳到0（5px 偏低，至少139tick）；800真窗逐tick实测。R84 的两项既定修复与官方 R49 双窗124/0均独立PASS，但不等于全绿。**
