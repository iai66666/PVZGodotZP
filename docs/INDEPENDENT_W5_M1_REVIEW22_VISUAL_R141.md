# W5-M1 第二十二轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review22-visual`（第二十二轮视觉只读席；未参与 R49–R85 制作，也未参与前二十一轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review22`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`592a2a63e192e4fef66c88b462bf466e0354a44d`（`592a2a6`，R85）。开工 `git status --porcelain` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER_W1_W3 §1/§6 V0–V9（含 A/B/F/J 门禁）；WORLD5_SCOPE；W5_M1_R49..R85 各轮报告（含 R84/R85 全文）；前 21 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..21}_{VISUAL,MECH,DATA}_R141.md` 的结论/FAIL/复核项（精读重点 19–21 轮 VISUAL）；R85 完整 diff `51138b3..592a2a6`。
> 输入：Windows 真窗、非 headless、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、`en`、HD=false、非全屏、auto_collect=false。官方 R49 用 lead 的 `work\r142-chooser-rerun.ps1`；本席独立探针 `W5Review22VisualProbe` 走仓库外 scratch `work\w5-review21-visual-r141\scratchproj`（沿用前轮目录名；本轮把该副本 `src` 同步到 HEAD：1309 个 src 文件 SHA-256 与 HEAD 全等、0 mismatch；只在本轮新增 `W5Review22VisualProbe.cs/.tscn`）。
> 执行边界：lead 要求「尽快收敛落报告」，本席完成官方双窗 + 本席双窗独立探针后落盘；未跑 Core/golden/selftest/validate/gates/旧探针、HD/全屏/中文、5-2..5-10；未跑项不计 PASS。

## 0. 结论（先给 lead）

**FAIL（第二十二轮视觉 / 坐标 / 宽屏席）— 1 个新 FAIL：`REVIEW22-VIS-01`（低；G3/G6 屋顶 Squash 落地尘粒的原点 Y）。**

R85 的固定列绘制高度修复（REVIEW21-VIS-01）经官方 R49 双窗与本席 fresh 探针双窗独立复验 **PASS**：真实 5-1 的 Squash 从预置盆 (4,2) 跳向 col5，在 Look/PreLaunch/Rising/Falling/DoneFalling 全部 **286** 个 tick 里 `PlantDrawHeightOffsetFor`/`_drawHeightOffsetY` 恒 **−5**、`_dynamicDrawHeightOffsetY` 恒 **0**、`_basePosition.Y` 恒 **−5**；影子世界 Y 恒 **316**（与静置一致），不再丢 5px。

但同一自然落地产生的 **尘粒**（`ParticleEffect_dust_squash_0`）在 800×600 与 1280×720-Wide 双窗都实测 origin = **actor.Y + 80**；原版 `Plant.cpp:1569-1570` 在屋顶走 `StageHasRoof() ? 69.0f : 80.0f` → 应为 **actor.Y + 69**，即 **11px 偏低**。这是既有 SQUASH 落地尘粒代码缺少 W5 屋顶分支（非 R85 引入）；前 21 轮（含 R49 探针）从未读取过该尘粒节点的原点，本轮首次按源屋顶分支在真窗核对。

| 本轮 fresh 检查（HEAD 592a2a6） | 结果 | 证据（除官方 log 外，均在 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| R85 组合 diff `51138b3..592a2a6`、HEAD/worktree | 4 files / +106−1（Actor.cs 5+/1−、R49 探针 +50、R85 新 docs、R84 指针）；开工 clean | §1 |
| 官方 `R49W5M1Probe` 800×600（含 sln build） | exit0；**125 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068；build 0 err | `runs\w5rev22vis_r49_800\run.log:535,536,1877,1897,2434` |
| 官方 `R49W5M1Probe` 1280×720 `-Wide -NoBuild` | exit0；**125 pass / 0 fail**；同 digest | `runs\w5rev22vis_r49_1280\run.log:535,536,1877,1897,2431` |
| 本席新探针 `W5Review22VisualProbe` 800×600 | exit1（因新 FAIL）；**14 pass / 1 fail** | `work\runs\w5rev22vis_p800\run.log:168,190-204,307` |
| 本席新探针 1280×720-Wide | exit1（因同一 FAIL）；**14 pass / 1 fail** | `work\runs\w5rev22vis_p1280\run.log:168,190-204,307` |
| R85 固定列高度（REVIEW21-VIS-01） | 双窗独立复验 **PASS**（全轨迹 286 tick；官方 R85 check 双窗也绿） | §1.1；`p800/p1280 run.log:190-200`；官方 `:1877` |
| R84 固定列 RNG / 遮盆 pot 冻结 | 本轮探针验证 R84 pot reroll oracle 仍成立；未再单独重验遮盆冻结（官方 125/0 含 R84 项） | §1.1 B6；官方 `:1897` |
| **新 FAIL REVIEW22-VIS-01** | **FAIL**：屋顶落地尘粒 Y=mY+80，源应 mY+69 → 低 11px；双窗同值 | §2；`p800/p1280 run.log:193,201` |

## 1. 本轮基线 / 官方 R49 双窗 / R85 独立复验

- `HEAD=592a2a6`；`git diff --name-only 51138b3..592a2a6` = `docs/W5_M1_R84.md`、`docs/W5_M1_R85.md`、`src/Dev/R49W5M1Probe.cs`、`src/Presentation/Actors/Actor.cs`。production 仅 `Actor.cs:454-466` 一处：`PlantDrawHeightOffsetFor` 的列来源改为 `PlantStackRules.CellColumn(state)`（固定 `PlantCellColumn`），其余 static offset / preview / flowerpot 提前返回 / `HasFlowerPotAt(column,row)` 加 `FlowerPotHeightOffsetY` 不变。未见 R85 范围外 production 改动。
- 官方 800 第一次运行内 `PVZGodotZP.sln` build 成功（build.log 0 warnings 0 errors）；官方 1280 用 `-NoBuild`。两窗 `R49 VALUES pass=91 fail=0`（potCount=25、cabbageHitHealth=230、shield=1100、bungeeWaves=[5,9]、sky=2、releasedDrops=1、awardSeed=FLOWER_POT、savedLevel=42、hasFlowerPot=True）；`R49 SUMMARY pass=125 fail=0`；同 `battleHash=9C054AD5209480E2 len=1068`；真窗 800×600 / 1280×720-Wide。
- 官方 R85 断言两窗逐值同（`:1877`）：`firstAirCross=True crossStep=147 crossX=440 crossState=Rising crossHelper=-5 drawHeight=-5 dynamicDrawDelta=0 shadowY=182 landingHold=True landStep=185 landX=447 landState=DoneFalling landHelper=-5 drawHeightLand=-5 dynamicDrawDeltaLand=0 shadowYLand=73`。

### 1.1 本席独立探针 W5Review22VisualProbe（仓库外 scratch；双窗 fresh）

- 两窗 window-state 实测：800 → window 800×600、visible 800×600、offset (0,0)；1280-Wide → window 1280×720、visible 1066×600、offset (133,0)、sceneRootX=133。均 `DisplayServer=Windows`、非 headless。
- 路径与官方相同：fresh profile Level41（en）→ 真实 `LevelScene` `_levelId=5-1`、seed=20261213 → Intro→Chooser（`SQUASH,CABBAGE_PULT,CHOMPER,SCAREDY_SHROOM,BLOVER,CHERRY_BOMB`）→ 真实 `ConfirmChooser` → Battle；25 个预置花盆；冻结 wave/sky counter 隔离；`SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)` 两窗一致。
- 自然 5-1 路径：真实 SQUASH 卡 `TryPlant(4,2)` → 真实 `rt.Step()` 自然 LOOK→PRE_LAUNCH→RISING→FALLING→DONE_FALLING→死亡；`Bridge.Spawn` 放真实 Z_01@x440,row2 为目标（不触波次）；每 Step 后调用真实 `SyncVisualFrame()` 再读实时节点字段（同 tick 逐值对照，不改 State/X/动画）。全程 `PlantCellColumn=4`；X 几何列跨入 5；预置 pot4 覆盖 rate=0；无 col5 pot。

| 观测 | 800×600（p800） | 1280×720-Wide（p1280） | 源应值 |
| --- | --- | --- | --- |
| rest（Step 后）| X=360 Y=260；PlantCellColumn=4 / geoCol4；helper −5 draw −5 dynamic 0 base −5 spritePos −5；pot4Rate 0；shadowWorld 316 | 同值 | −5 |
| pre-cross（Rising, geoCol4）step147 | draw −5 | 同值 | −5 |
| **first col5 airborne** step148 | X=442 Y=135；helper −5 draw −5 dyn 0 base −5；shadowWorld 316 | 同值 | −5 |
| **landed DoneFalling** step185 | X=446 Y=248；helper −5 draw −5 dyn 0 base −5；shadowWorld 316 | 同值 | −5 |
| 全轨迹（states 1..5，286 ticks） | draw [−5,−5]；dyn [0,0]；helper [−5,−5]；shadowWorld [316,316]==rest；expectMismatchTicks 0 | 同值 | — |
| death step285 | X=446 geoCol5 PlantCellColumn 4；pot4Rate 14.2059107 == 10+clone.NextFloat(5)；hashBefore F534DDD0556EBAAA → death F534DCD0556EB8F7 == expectedHash（恰一抽） | 同值 | — |

- 结论：**REVIEW21-VIS-01 修复（R85）双窗 PASS**：Rising 首跨列/落地 hold 仍 −5，body/shadow 的 dynamic delta 恒 0；`_basePosition.Y` 恒 −5；影子世界 Y 全程恒 316（未再出现旧的 +5 下移）；R84 固定列重掷/RNG 逐值保持。官方 R49 的 `R85 DRAW` 两窗值也同上述（其 step 编号 147/185 与本席 pre-cross 147 / first-col5 148 的采样相位定义相差 1，X 440→442 是同一自然轨迹的连续帧）。

## 2. 新 FAIL：REVIEW22-VIS-01 — 屋顶 Squash 落地尘粒原点 Y 用平地 80，源屋顶 69（低 11px）

### 2.1 原版证据（屋顶专用 69）

- PvZ `Lawn\Plant.cpp:1563-1570`（`Plant::UpdateSquash` 的 FALLING 段，落到 `aDestY`、非水池）：
  - `float aOffsetY = mBoard->StageHasRoof() ? 69.0f : 80.0f;`
  - `mApp->AddPvzpParticle(mX + 40, mY + aOffsetY, mRenderOrder + 4, ParticleEffect::PARTICLE_DUST_SQUASH);`
- 即屋顶（`StageHasRoof()`，5-1 bg5 屋顶=true）尘粒 spawn=(mX+40, mY+69)；对照非屋顶才是 mY+80。

### 2.2 项目断点（file:line）

- `src\Actors\SquashComponent.cs:116-118`：`_landParticle=_landParticle`、`_landParticleOffsetX=...GetInt("landParticleOffsetX",40)`、`_landParticleOffsetY=...GetInt("landParticleOffsetY",80)` —— 一个平地常量，无地形分支。
- `src\Actors\SquashComponent.cs:299-307`（落地进 DONE_FALLING）：`context.ReportParticle(_landParticle, actor.X + _landParticleOffsetX, actor.Y + _landParticleOffsetY, RowBandZ.Dust(actor.Row));` —— **无条件 `actor.Y + 80`**，从未读 `host.Terrain==Roof` / `StageHasRoof`。
- 数据 `src\Data\GameData\actors.json` → `P_18` components `squash` params `"landParticleOffsetY": 80`（无屋顶 69 字段）。
- 粒子上游无补偿：`ActorContext.ReportParticle`（`src\Actors\ActorContext.cs:38-40`）→ bridge `ReportActorEvent`（`src\Level\ActorSceneBridge.cs:1456-1468`）→ `Actor.OnActorEvent`（`Actor.cs:760-764`）→ `SpawnActorParticle`（`Actor.cs:807-833`）→ `new ParticleEffectState(definition, worldX, worldY, seed)`，`ParticleEffects.cs:342-347` 写 `CenterX=x; CenterY=y`，不改 Y。全 src 无 `dust_squash` 的屋顶 -11 补偿（grep `dust_squash|DustSquash` 仅 `SquashComponent.cs` + particles.json 数据）。
- 因此落地尘粒系统中心 = actor.Y+80；源屋顶应 actor.Y+69：**恒低 11px**。

### 2.3 真窗实测（双窗逐值相同）

- 800 `work\runs\w5rev22vis_p800\run.log:193`：`R22V OBS C-dust | seen=True count=1 name=ParticleEffect_dust_squash_0 centerX=486 centerY=328 actorX=446 actorY=248 originOffsetX=40 originOffsetY=80 landingStep=185`
- 1280-Wide `work\runs\w5rev22vis_p1280\run.log:193`：同值（世界坐标不因 root offset 133 变）；`:201` 同为唯一 FAIL。
- 核对同一粒子系统：`originOffsetX = centerX−actorX = 486−446 = 40 = mX+40`（源同式，C2 PASS）→ 确认读到的是真实 `PARTICLE_DUST_SQUASH` 落地尘粒（`ParticleEffectNode.State.CenterX/CenterY`，节点名 `ParticleEffect_dust_squash_0`）。
- 源应：actorY 248 + 69 = **317**；实测 CenterY=**328**（=248+80），差 **+11px（偏低）**。800/1280 同值。
- 可达性：5-1 chooser 池含 SQUASH（真实选卡 6 槽之一）；玩家在任一预置盆种植 Squash、同排有僵尸即走自然 LOOK(80)→PRE_LAUNCH(45)→RISING(50)→FALLING(10)→DONE_FALLING(100)；本席真实自然落地一次即 emit（seen=True count=1 at landing step 185）；不依赖改私有字段/私造粒子。
- 影响：落地尘粒（dust_squash 原版粒子系统）发射原点整体比原版低 11px，属可见粒子/视效错位；不改 X/Y/碰撞/伤害/RNG/tick（B1–B6 全部 PASS，RNG 逐值一致）。按 G3「粒子逐帧测 x/y」与 G6「错位」，以及 FIDELITY_GATES 发现一处即打回：**判 FAIL，severity 低**。
- 边界：**不是 R85 引入的回归**（R85 只改 `PlantDrawHeightOffsetFor` 列来源；SquashComponent 落地尘粒自 W4 起就是 80）；是 W5 屋顶场景下新角度首次核对出的既有漏分支。修法方向（只读建议）：落地分支按地形取 69（通用 `host.Terrain==Roof`，不得按关卡 id；数据可加 roof 字段），并补真窗断言 origin=(mX+40,mY+69) 双窗。

## 3. 其他新角度 / 未证残余（不立 FAIL）

- **Bungee-held 屋顶 +10 仍用动态 X**：`src\Presentation\Actors\PlantZombieActors.cs:579-583` 的 `if (BoardGeometry.PixelToGridX(floor(State.X)) <= 4 && Host.Terrain == TerrainKind.Roof) extra += 10f;` 对应源 `Zombie::DrawBungeeReanim`（`PvZ\Lawn\Zombie.cpp:5576-5578`）用固定 `aPlant->mPlantCol`。本轮 138 个 col5 升空/落地 tick 实测：`PlantStackRules.IsNotOnGround(squash)==true` → `GetTopPlantAt(4,2,BungeeOrder)` 138/138 返回「活 FlowerPot」、返回 squash 0 次（`run.log:194`），Squash 飞行/落地态被 `PlantStackRules.cs:216-219` 的 NotOnGround 排除出 Bungee 目标/偷取 → 5-1 无可达场景让被抱植物动态列≠固定列。**静态残留、本轮未证可达，UNVERIFIED，不计 FAIL/PASS**；若以后 5-2+ 用 FLOWER_POT 卡在 col5+ 种 Squash 并向左跳（或出现地面移动植物被 Bungee 抓）才可能暴露 10px 偏差。
- **池面浮动相位仍用动态 X**：`src\Presentation\Actors\Actor.cs:480` `ApplyPoolFloatingOffset` 用 `PixelToGridX(floor(State.X))`，源 `PlantDrawHeightOffset` doFloating 用 `theCol=mPlantCol`。仅水池行（`Host.IsWaterRow`），5-1 屋顶不可达；静态观察，不计本轮 FAIL/PASS。
- **R85 后的 plant-draw-height 同源点已无其它动态 X**：`PlantDrawHeightOffsetFor` 现只 `CellColumn(state)`；`PlantRowDrawOffsets`/static offset/pot offset 同列；`ActorSprite.SetDynamicDrawHeightOffsetY`（`_dynamicDrawHeightOffsetY`→body base + shadow offset delta）已由 B2/B5 覆盖。
- 未跑/未计 PASS：Core 1939、golden、selftest、validate-data、capability、CoordinateGate/LevelIdGate、R105/R74/R60/R80 等旧探针；HD=true、全屏、中文、1024/1920 新断言、音频/听感、5-2..5-10、5-5/5-10。官方 125/0 只覆盖 R49 自己的断言；本席 scratch 覆盖其 15 项（14 PASS + 1 FAIL）。

## 4. 复现命令与证据路径

```powershell
# 官方 R49 双窗（均 exit0，125/0；800 含 sln build）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev22vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev22vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席 fresh 独立探针，800 / 1280-Wide（各 14 pass / 1 fail，唯一 fail=C1 dust）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review21-visual-r141\run-scratch.ps1 -Tag w5rev22vis_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review22VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review21-visual-r141\run-scratch.ps1 -Tag w5rev22vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review22VisualProbe.tscn -TimeoutSec 900 -NoBuild
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| 官方 800 log / 1280 log | `runs\w5rev22vis_r49_800\run.log`（VALUES :535, DIGEST :536, R85 DRAW :1877, SUMMARY :1897, META :2434）；`runs\w5rev22vis_r49_1280\run.log`（同 :535/536/1877/1897, META :2431） |
| 本席探针 800 / 1280-Wide logs | `work\runs\w5rev22vis_p800\run.log`（B0 :168；B-track/B-range :190-191；C-dust :193；C-reach :194；B1–B6 :195-200；C1 FAIL :201；C2 :202；SUMMARY :204；META :307）；`work\runs\w5rev22vis_p1280\run.log` 同号 |
| 新探针源码（仓库外） | `work\w5-review21-visual-r141\scratchproj\src\Dev\W5Review22VisualProbe.cs`（SHA-256 `BF66DE21D32679023CB99EBC7D8A0C05514B4330B78F143530BA38AE6A7C6624`）、同名 `.tscn`（`D033A927795E0E010917EA99502EB31227EA8470C6BEB9E5837C6D2A1DBED4E1`） |
| 真窗截图 800 / 1280 | `work\runs\w5rev22vis_p800\w5rev22vis_p800_B_{first_cross_col5,landed_done_falling_dust,after_death}.png`；`work\runs\w5rev22vis_p1280\...`（同三张，1280×720） |
| 官方 R49 本轮 fresh 截图 | `runs\w5rev22vis_r49_800\w5rev22vis_r49_800_*.png`（含 01_intro、01c chooser preview、02_battle_25_pots、03a cabbage flight、03b bungee holding、13_r84 squash landing 等 37 张） |
| 原版屋顶尘粒 | PvZ `Lawn\Plant.cpp:1563-1570`（`StageHasRoof() ? 69.0f : 80.0f`；`AddPvzpParticle(mX+40, mY+aOffsetY, mRenderOrder+4, PARTICLE_DUST_SQUASH)`） |
| 项目尘粒断点 | `src\Actors\SquashComponent.cs:116-118,299-307`；`src\Data\GameData\actors.json` P_18 `landParticleOffsetY:80`；`src\Actors\ActorContext.cs:38-40`；`src\Level\ActorSceneBridge.cs:1456-1468`；`src\Presentation\Actors\Actor.cs:760-764,807-833`；`src\Actors\ParticleEffects.cs:342-347` |
| R85 修复处 | `src\Presentation\Actors\Actor.cs:454-466`（`PlantStackRules.CellColumn(state)`）；`src\Actors\PlantStackRules.cs:205-206`（`PlantCellColumn` fallback）；`ActorInstance.cs:590-591` |

**最终判定（第二十二轮视觉 / 坐标 / 宽屏席）：FAIL — 新 FAIL 1 个 `REVIEW22-VIS-01`：真实 5-1 屋顶 Squash 自然落地的 `dust_squash` 粒子原点 Y=actor.Y+80，原版屋顶 `StageHasRoof()?69:80` 应 actor.Y+69，800×600 与 1280×720-Wide 双窗逐值同（centerX 486/ centerY 328 / actorY 248，低 11px）。R85 固定列绘制高度（REVIEW21-VIS-01）经官方 R49 双窗 125/0（同 digest `9C054AD5209480E2`）与本席独立 286-tick 全轨迹双窗复验 PASS（draw −5、dyn 0、base −5、shadowWorld 316 恒），R84 固定列 RNG oracle 仍成立；但存在上述新 FAIL，本轮不给全绿。**
