# W5-M1 第二十三轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review23-visual`（第二十三轮视觉只读席；未参与 R49–R86 制作，也未参与前二十二轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review23`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`38d3ce277a8812ec4d05a14b0e7bee9c458c5817`（`38d3ce2`，R86）。开工 `git status --porcelain` 为空（0 行）；本席未改 production/test、未 commit，只在仓库内新增本文件。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` §6 V0–V9 全文及 §2 A–J 分类标题；`WORLD5_SCOPE.md` 目录与 §0–§2 摘要；`W5_M1_R49..R86.md` 标题、R84–R86 详细结论；前 22 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..22}_{VISUAL,MECH,DATA}_R141.md` 的结论/FAIL/复核项摘录（精读 VISUAL 20–22）；R86 完整 diff `5388f28..38d3ce2`。
> 输入：Windows 真窗、非 headless、`--mute`、隔离 APPDATA/LOCALAPPDATA/TEMP/profile、seed=20261213、`en`、HD=false、非全屏、auto_collect=false。官方 R49 用 lead 的 `work\r142-chooser-rerun.ps1`；本席独立探针 `W5Review23VisualProbe` 在仓库外 `work\w5-review23-visual-r141\scratchproj`（从上一轮 scratch 复制；`src` 按 HEAD 同步：845 个 `.cs/.tscn/.json` 中仅 4 个 `src\Core\obj` 生成文件不同，非 obj 0 mismatch）。
> 执行边界：本轮真实完成官方 R49 双窗、独立探针双窗、R86 定向 Core 测试（filter）、CoordinateGate/LevelIdGate；未跑全量 Core/golden/selftest/validate-data/capability/旧视觉探针、HD/全屏/中文、1024/1920、5-2..5-10（未跑项不计 PASS）。

## 0. 结论（先给 lead）

**PASS（第二十三轮视觉 / 坐标 / 宽屏席）— 0 个新 FAIL；`REVIEW22-VIS-01`（屋顶 Squash 落地尘粒 origin Y）已由 R86 关闭，双窗独立复验 PASS。**

| 本轮 fresh 检查（HEAD 38d3ce2） | 结果 | 证据（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| R86 diff `5388f28..38d3ce2` / worktree | 10 files / +490−4；production 仅 `SquashComponent.cs`、`ComponentParameterRules.cs`、`actors.json`；开工 clean | §1 |
| 官方 `R49W5M1Probe` 800×600（含 sln build） | exit0；**126 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len=1068；build 0 err | `runs\w5rev23vis_r49_800\run.log:535,536,1877,1879,1899` |
| 官方 `R49W5M1Probe` 1280×720-Wide（`-NoBuild`） | exit0；**126 pass / 0 fail**；同 digest | `runs\w5rev23vis_r49_1280\run.log:535,536,1877,1879,1899` |
| 官方 R86 ROOF DUST（双窗同值） | `landStep=185 actor=(447,248) dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275` | 上两 log `:1877` |
| 本席新探针 `W5Review23VisualProbe` 800×600 | exit0；**21 pass / 0 fail** | `work\runs\w5rev23vis_p800\run.log:14,193,195,198,199,206-213,315` |
| 本席新探针 1280×720-Wide | exit0；**21 pass / 0 fail** | `work\runs\w5rev23vis_p1280\run.log` 同号 |
| R86 定向 Core 测试 `--filter FullyQualifiedName~R86` | **2 passed / 0 failed**（含 `World3SquashR116Tests.R86_RoofSquashLandingDust_UsesRoofOffset69_AndNonRoofStill80`；另一条为同名前缀的旧 almanac 测试） | §1.3 |
| 静态门禁 | CoordinateGate PASS（202 files）/ LevelIdGate PASS（183 files）；doc 写入前 `git status --porcelain` 0 行 | §1.3 |
| **新 FAIL** | **0**（本轮换法见 §2） | §2 |

## 1. 基线、R86 变更复核与双窗复验

- `HEAD=38d3ce277a8812ec4d05a14b0e7bee9c458c5817`；`5388f28..38d3ce2` 的 diff：10 files changed, 490 insertions(+), 4 deletions(-)。production 仅有：`src\Actors\ComponentParameterRules.cs`（squash allowlist 增 `roofLandParticleOffsetY`）、`src\Actors\SquashComponent.cs`（新增 `_roofLandParticleOffsetY=GetInt(...,69)`；`Land()` 非水分支 `context.Host.Terrain == TerrainKind.Roof ? _roofLandParticleOffsetY : _landParticleOffsetY`）、`src\Data\GameData\actors.json` P_18 增 `"roofLandParticleOffsetY": 69`（`landParticleOffsetY:80` 保留）。其余是作者 R49 探针、Core 测试、docs。未见其他 production 改动；未见新 `GetViewport/WidescreenLayout` 等屏幕像素参与逻辑。
- 源证据：PvZ `Lawn\Plant.cpp:1569-1570`（`float aOffsetY = mBoard->StageHasRoof() ? 69.0f : 80.0f; AddPvzpParticle(mX + 40, mY + aOffsetY, mRenderOrder + 4, PARTICLE_DUST_SQUASH);`），且 `UpdateSquash()` 内只有这一处 `StageHasRoof()`；`grep StageHasRoof Plant.cpp` 仅 1569 与 3648（后者非 Squash）。10 个 5-x 关卡 JSON 的 `terrain.kind` 逐一读取均为 `roof`（5-1..5-10），因此 R86 的 `TerrainKind.Roof` 分支覆盖整个 W5；非 roof 继续 80。
- 数据/allowlist：`actors.json` 仅 P_18（SQUASH）使用 `squash` 组件；新字段通过 `ComponentParameterRules` 白名单。R86 的 Core 过程同时断言 Roof→69、Day→80、X=mX+40、Z=`RowBandZ.Dust(row)`（`tests\PVZGodotZP.Core.Tests\World3SquashR116Tests.cs:318-357`），本轮 fresh 跑过（§1.3）。

### 1.1 官方 R49W5M1Probe 双窗（lead runner；fresh 隔离 profile）

- 800×600：exit0，126 pass / 0 fail；`R49 VALUES ... pass=91 fail=0 potCount=25 ...`；`R49 DIGEST battleHash=9C054AD5209480E2 battleLen=1068`；`R49 R86 ROOF DUST ... landStep=185 actorX=447 actorY=248 dustFound=True dustCount=1 center=(487,317) expected=(487,317) oldWrongY=328 dustZ=275`；`R49 R85 DRAW ... crossHelper=-5 drawHeight=-5 dynamicDrawDelta=0 ... landHelper=-5 drawHeightLand=-5 dynamicDrawDeltaLand=0`（`:1879`）。
- 1280×720-Wide（`-NoBuild`）：exit0，126 pass / 0 fail；同 digest `9C054AD5209480E2` len=1068；上述 R86 ROOF DUST 与 R85 DRAW 逐值同（`:1877,:1879`）；META `wide=True`。
- 800 首次跑内 `PVZGodotZP.sln` build exit0（`runs\w5rev23vis_r49_800\build.log`：0 error，226 warnings）；无 `R49 FAIL` 行。

### 1.2 本席 fresh 独立探针 `W5Review23VisualProbe`（双窗）

- 探针源码（仓库外）：`work\w5-review23-visual-r141\scratchproj\src\Dev\W5Review23VisualProbe.cs` SHA-256 `14D4D7BA46D4E049E1E0C378118776ADD406D7F55CCDC86D4AC52C7E7F0BC8A4`；`.tscn` `469F4A08A215F1A401369B0B2E4656EB3A375482A122093B6DC0E30D65D38579`；运行脚本同目录 `run-scratch.ps1`。
- 两窗 `window-state`：800 → window 800×600、visible 800×600、offset (0,0)、ds=Windows；1280-Wide → window 1280×720、visible 1066×600、offset (133,0)、sceneRootX=133。
- 路径与官方相同：fresh profile Level41（en）→ 真实 `LevelScene` `_levelId=5-1`、seed=20261213 → Intro→Chooser（`SQUASH,CABBAGE_PULT,CHOMPER,SCAREDY_SHROOM,BLOVER,CHERRY_BOMB`）→ 真实 `ConfirmChooser` → Battle；25 个预置花盆；冻结 wave/sky counter 隔离；`SunCollectTarget=(45,30)`、`CoinCollectTarget=(39,558)` 两窗一致。自然 5-1 路径：真实 SQUASH 卡 `TryPlant(4,2)` → 真实 `rt.Step()` 自然 LOOK→PRE_LAUNCH→RISING→FALLING→DONE_FALLING→死亡；`Bridge.Spawn` 放真实 Z_01@x440,row2 为目标（不触波次）；每 Step 后调用真实 `SyncVisualFrame()` 再读取实时节点字段（同 tick 逐值对照，不改 State/X/动画/可见性，仅 C6 测量时临时 `ParticleEffectNode.Visible=false` 拍一张后立即恢复）。

| 观测 | 800×600（w5rev23vis_p800） | 1280×720-Wide（w5rev23vis_p1280） | 源应值 |
| --- | --- | --- | --- |
| rest（Step 后） | X=360 Y=260；PlantCellColumn=4 / geoCol4；helper −5 draw −5 dynamic 0 base −5 spritePos −5；pot4Rate 0；shadowWorld 316 | 同值 | −5 |
| pre-cross（Rising, geoCol4）step147 | draw −5 | 同值 | −5 |
| first col5 airborne step148 | X=442 Y=135；helper −5 draw −5 dyn 0 base −5；shadowWorld 316 | 同值 | −5 |
| landed DoneFalling step185 | X=446 Y=248；helper −5 draw −5 dyn 0 base −5；shadowWorld 316 | 同值 | −5 |
| 全轨迹（states 1..5，286 ticks） | draw [−5,−5]；dyn [0,0]；helper [−5,−5]；shadowWorld [316,316]==rest；expectMismatchTicks 0 | 同值 | — |
| **C-dust at landing step185** | `ParticleEffect_dust_squash_0`，type `PVZGodotZP.Presentation.Actors.ParticleEffectNode`，count=1，**State.Center=(486,317)**，actor=(446,248) → offset (40,**69**)，Z=275 | **同值 (486,317)/(446,248)/z275** | (mX+40, mY+69), z=`RowBandZ.Dust(2)`=275 |
| **C-dust 4 host ticks later (step189)** | count=1；updates=4；center 仍 (486,317)；z 275；`FillRenderItems` 24；`DrawnItemCount`=24；`MissingTextureCount`=0；itemCenter=(488.307861,319.003906)，itemYRange=[317.155273,320.852509] | 同值 | — |
| **C6 可见/隐藏差分（step189，同 tick）** | diffPixels=**565**；bbox=(449,316)-(529,328)；scale=1；去根偏移 stageCenter=(**489.5,322.5**)；originScreen=(486,317) | diffPixels=**819**；bbox=(699,379)-(795,394)；sx=1.20075047、sy=1.2；去根偏移 stageCenter=(**489.527344,322.5**)；originScreen=(743.264526,380.400024)；root=(133,0) | stageCenter≈itemCenter (488.31,319.00)；旧错误会让整团尘粒再下移 11px |
| death step285 | X=446 geoCol5 PlantCellColumn 4；pot4Rate 14.2059107 == 10+clone.NextFloat(5)；hashBefore F534DDD0556EBAAA → death F534DCD0556EB8F7 == expectedHash；两窗同 | 同值 | — |

- 结论：**REVIEW22-VIS-01 的 R86 修复双窗 PASS**：屋顶自然落地的 `dust_squash` 原点从旧 80 改为 69（State centerY 317 = actorY 248+69；X=+40 保持）；尘粒 Y 在落点 4 个 host tick 后不漂、Z 275 保持、真正绘制（24 个 render item，24 个 drawn，0 missing texture）；真窗像素差分把全部尘粒墨迹分离出来（800 565px / 1280-Wide 819px），在去除宽屏根偏移 133 与缩放后两窗 stageCenter 均为 ~(489.5,322.5)，与同 tick render-items 中心 (488.31,319.00) 在 bbox 中心差 1.2/3.5px 内吻合 —— 证明宽屏根偏移只应用一次、没有丢偏移或二次偏移，实际绘制坐标跟 State 一致；旧错误值（+11px）会落到 Y≈330 区域。
- 其余视觉/坐标：R85 固定列绘制高度（REVIEW21-VIS-01）两窗全轨迹 286 tick 仍 PASS（draw/helper 恒 −5、dynamic 0、base −5、shadowWorld 316）；R84 death reroll pot4 oracle 仍成立（pot4Rate 14.2059107=10+NextFloat(5)、hash 恰一抽后一致）。R85 DRAW 官方值（`:1879`）亦同。
- 本探针 21 项通过 = S 2 项（窗口/逻辑视口）+ A 1 项 + 真实截图 capture 5 项 + B0/B1–B6 7 项 + C1–C6 6 项；日志 `:206-212` 为 C1–C6 PASS，`:213` SUMMARY。

### 1.3 Core / 门禁

- `dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --filter 'FullyQualifiedName~R86'` → **通过 2 / 失败 0 / 跳过 0**。名单：`PVZGodotZP.Core.Tests.World3SquashR116Tests.R86_RoofSquashLandingDust_UsesRoofOffset69_AndNonRoofStill80`（本轮目标；Roof 69、Day 80、X=+40、Z band）与 `PVZGodotZP.Core.Tests.AlmanacR80DisplayTests.R86_ShooterHeadsFlagLayerAndFitLimits_AreDataDriven`（同名前缀的既有 almanac 测试，与 dust 无关）。该测试是 R86 作者新增的，本轮只作为独立 fresh 执行，不替代真窗。
- `pwsh tools\fidelity\CoordinateGate.ps1` → `COORDINATE GATE PASS: ... (202 files scanned)`；`pwsh tools\fidelity\LevelIdGate.ps1` → `LEVEL-ID GATE PASS: ... (183 files scanned)`；写本文件前 `git status --porcelain` 0 行。

## 2. 新 FAIL：无（本轮换的新方法与边界）

**新 FAIL：0。** 本轮不是复述作者数值，新方法/新证据：
1. **真实窗口可见/隐藏尘粒像素差分**：在落地后第 4 个 host tick 对同一帧分别拍「尘粒可见」与「仅 `ParticleEffectNode.Visible=false`」两张图，逐像素差分分离出全部尘粒墨迹（800：565px / (449,316)-(529,328)；1280-Wide：819px / (699,379)-(795,394)），再按 `screenshotWidth/visibleWidth` 与实际宽屏缩放/根偏移算回 stage 坐标；两窗 stageCenter≈(489.5,322.5) 与 `FillRenderItems` bbox 中心 (488.31,319.00) 吻合、且显著高于旧错误位置。此为真窗视觉级的修补验证（前轮只读 `State.Center`）。
2. **落点后 4 tick 的状态/绘制存续**：`Updates` 0→4、`DrawnItemCount` 24、`MissingTextureCount` 0、`FillRenderItems` 24、`State.Center` 不漂、Z 275 保持；node 类型/名字/计数。
3. **节点身份/层**：唯一 `ParticleEffect_dust_squash_0`，类型 `ParticleEffectNode`，ZIndex 275=`RowBandZ.Dust(2)`。
4. **Wide 映射反证**：1280-Wide 差分 bbox 在物理像素 x 699..795，去 133 根偏移并除以 sx 后回到 stage x≈489.5，与 800 一致；若宽屏漏根偏移/重复偏移会偏 133（或 160 物理 px）。
5. 重跑 R85 固定列全轨迹 286 tick（−5/0/316 等）与 R84 pot4 RNG oracle，两窗同值；重跑官方 R49 126/0 双窗（含 battle digest `9C054AD5209480E2`）确认无回归。
6. 静态复核：10 个 5-x 的 `terrain.kind` 全为 roof；`StageHasRoof` 在 `Plant.cpp` 与 Squash 相关的唯一分支；R86 只碰地形分支、数据白名单与测试/探针。

在视觉/坐标/宽屏席位范围内，以这些新方法**未发现新的可定位偏差**。

## 3. 诚实残余（未跑/未计 PASS）

- 未跑：全量 Core（作者称 1940/0）、golden、selftest、validate-data、capability、旧视觉探针（R105/R74/R60/R80/R120 等）、CoordinateGate/LevelIdGate 之外的其它门禁、HD=true、全屏、中文、1024×768/1920×1080、5-2..5-10 的真窗自然跑。
- 非屋顶（Day）80 的验证仅来自 R86 作者 Core 测试的独立 fresh 执行（Day host → +80），本轮没有在自然日间关卡真窗重验；屋顶 69 由官方 + 本席双窗真窗实测。
- 本轮只对 5-1 屋顶自然 Squash 落地路径与 R85/R84 复验负责；没有重验所有 W5 其它元素（Bungee/Ladder/Gargantuar 等），不据此宣称整个 W5 全绿。本席只是三审中的视觉/坐标/宽屏一席；发布仍需 lead 综合其它席位与全量门禁。

## 4. 复现命令与证据路径

```powershell
# 官方 R49 双窗（800 含 sln build；均 exit0，126 pass / 0 fail）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev23vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev23vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席 fresh 独立探针（800 / 1280-Wide，各 21 pass / 0 fail）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review23-visual-r141\run-scratch.ps1 -Tag w5rev23vis_p800 -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review23VisualProbe.tscn -TimeoutSec 900
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review23-visual-r141\run-scratch.ps1 -Tag w5rev23vis_p1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review23VisualProbe.tscn -TimeoutSec 900 -NoBuild
# R86 定向 Core 测试 + 静态门禁
cd 'D:\all\项目\PVZGodotZP'; dotnet test tests\PVZGodotZP.Core.Tests\PVZGodotZP.Core.Tests.csproj --nologo --filter 'FullyQualifiedName~R86'
pwsh tools\fidelity\CoordinateGate.ps1; pwsh tools\fidelity\LevelIdGate.ps1
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`） |
| --- | --- |
| 官方 800 / 1280 log | `runs\w5rev23vis_r49_800\run.log`（VALUES :535, DIGEST :536, R86 ROOF DUST :1877, R85 DRAW :1879, SUMMARY :1899）；`runs\w5rev23vis_r49_1280\run.log` 同号；800 build：`runs\w5rev23vis_r49_800\build.log`（0 error） |
| 本席探针 800 / 1280-Wide logs | `work\runs\w5rev23vis_p800\run.log`（window :14；B-range :193；C-dust :195；C-dust-t4 :198；C-dust-pixels :199；C1–C6 :206-212；SUMMARY :213；META :315）；`work\runs\w5rev23vis_p1280\run.log` 同号 |
| 新探针源码 | `work\w5-review23-visual-r141\scratchproj\src\Dev\W5Review23VisualProbe.cs`（SHA-256 `14D4D7BA46D4E049E1E0C378118776ADD406D7F55CCDC86D4AC52C7E7F0BC8A4`）、同名 `.tscn`（`469F4A08A215F1A401369B0B2E4656EB3A375482A122093B6DC0E30D65D38579`） |
| 真窗截图 800 | `work\runs\w5rev23vis_p800\w5rev23vis_p800_B_{first_cross_col5,landed_done_falling_dust,dust_t4_visible,dust_t4_hidden,after_death}.png` + `w5rev23vis_p800_B_dust_t4_diffmask.png` |
| 真窗截图 1280 | `work\runs\w5rev23vis_p1280\w5rev23vis_p1280_B_{first_cross_col5,landed_done_falling_dust,dust_t4_visible,dust_t4_hidden,after_death}.png` + 同名 `_B_dust_t4_diffmask.png` |
| 原版屋顶尘粒分支 | PvZ `Lawn\Plant.cpp:1569-1570`（`StageHasRoof() ? 69.0f : 80.0f`；`AddPvzpParticle(mX+40, mY+aOffsetY, mRenderOrder+4, PARTICLE_DUST_SQUASH)`）；`Plant.cpp` 中 `StageHasRoof` 仅另见 3648（非 Squash） |
| 项目 R86 断点/修复 | `src\Actors\SquashComponent.cs:70-74,119-124,303-317`；`src\Actors\ComponentParameterRules.cs:115`；`src\Data\GameData\actors.json:2223-2224`（P_18） |
| 原版 5-x terrain | `src\Data\Levels\5-{1..10}.json` `terrain.kind=roof`（本轮逐一读） |
| R86 Core 测试 | `tests\PVZGodotZP.Core.Tests\World3SquashR116Tests.cs:318-357` |

**最终判定（第二十三轮视觉 / 坐标 / 宽屏席）：PASS — 0 个新 FAIL；`REVIEW22-VIS-01` 已由 R86 关闭并双窗独立复验 PASS（官方 R49 双窗 126/0 同 digest `9C054AD5209480E2`；本席 W5Review23VisualProbe 双窗各 21/0：屋顶自然落地 `dust_squash` State.Center=actor+(40,69)、Z275，4 tick 后 24 render items/24 drawn/0 missing；可见-隐藏真窗像素差分 800 565px bbox (449,316)-(529,328)、1280-Wide 819px bbox (699,379)-(795,394)，去根偏移后两窗 stageCenter≈(489.5,322.5) 与 itemCenter (488.31,319.00) 吻合、高于旧 80 的 +11px 位置；R85/R84 两窗保持通过；定向 R86 Core 2/0；CoordinateGate/LevelIdGate PASS）。**