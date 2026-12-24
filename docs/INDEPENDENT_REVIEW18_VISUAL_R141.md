# W4 独立验证 #18 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十八轮视觉 / 坐标 / 宽屏，成员 `w4-review18-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`，受审快照 **HEAD=`50b68b57d6c820e2608c3086d1505d9b1bea7a54`**（短 50b68b5，Round40 Plantern AboveFog / CursorPreview tie）。开工 `git status --porcelain` 为空。
> 只读边界：未改 production/test、未 commit；本席在项目仓唯一写入为本文件 `docs/INDEPENDENT_REVIEW18_VISUAL_R141.md`。独立 work-only 副本、探针/脚本/日志/截图只在 `D:/all/项目/DSH工作区/work/r18vis/`、`runs/r18vis_*`。
> 记号：`[S]`=本地 PvZ-Portable 源码（相对 DSH 工作区 `work/pvz_research/_src/PvZ-Portable/src`）；`[D]`=项目源码静态对照；`[P]`=本轮 fresh 隔离 profile、真 Windows 窗口实跑；`[W]`=仅在 work-only HEAD 副本新增的独立探针。未运行原版 exe，未新反编译。

## 0. 结论（先给 lead）

**PASS — 第十八轮视觉 / 坐标 / 宽屏（本席本轮已跑范围）：未发现新的、已坐实的产品 FAIL。**

- **Round40 的 R17-M01 / R17-M02 经独立真窗双窗复核成立。** `HighestBoard590 < TopParticle591 = CursorPreview591 < Fog/Storm593 < AboveFog594 < TopUi/Hud595`；1-1/4-1 的 `PlantPreviewLayer` 实际 z=591（不是 592），树序 idx4 早于 `EntityRoot` idx8 → TOP 粒子/预览同层由确定性树序绘制在预览之后；4-1 真雾层 z=593，真 Plantern `lantern_shine` 为 rel/eff594、`ZAsRelative=false`，在真实 `opacity=255` 的雾格（7,0）里严格高于 Fog593、TOP591，低于 HUD595/Overlay605。
- **独立 work-only 探针 `R18VisualAuditProbe` 双窗均 24 PASS / 0 FAIL、exit0：** `runs/r18vis_ind43b/run.log`、`runs/r18vis_ind169b/run.log`（seed=20261213，en，800×600 / 1280×720 `-Wide`，all fresh profile）。
- **官方旧探针全矩阵 fresh 双窗 17 probes ×2 = 34 run 一次全绿，全部 rc=0 / fail0。** 含本轮核心 `R164` **89/0 ×2**、`R131` **103/0 ×2**、`R134` **101/0 ×2**、`R141Fog` **67/0 ×2**、`R120` **50/0 ×2**、`R139` **160/0 ×2**、`R127` **189/0 ×2**；本轮 R139 / R127 的 16:9 首跑没有再出现 RL17 的像素 flake。其余探针见 §3。
- **基线：** build exit0（0 errors/0 warnings）、Core **1881 passed / 0 failed / 0 skipped**、CoordinateGate PASS 190 files、LevelIdGate PASS 171 files、capability current、隔离 `--validate-data` exit0 `levels=50 … crossIssues=0`、1-1 selftest **239/0**、save golden **30/0**；`Intro10Scene` 仍是既定旧红 **31/1**（`live pea ground shadows … projectiles=0 shadowItems=0`，与 RL16/RL17 同条，不当 PASS、也未改写）。
- 仅 1 条非阻断、当前不可达的静态观察 **R18-OBS1**（Storm 折叠槽 593 与源 FOG+3=500003 的次序，若未来同场出现 FOG+1 粒子才可观察；4-10 无 Plantern、StageHasFog=false）。不是当前产品 FAIL，详见 §4。

## 1. 本轮 fresh 基线（本席实跑，HEAD 50b68b5）

| 检查 | 结果 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| `git status --porcelain` 开工 | 空；HEAD=50b68b57d6c820e2608c3086d1505d9b1bea7a54 | `work/r18vis/head.txt`、`status-before.txt` |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 warnings / 0 errors | `work/r18vis/build.log`、`build-exit.txt` |
| Core 全量 `--no-build` | exit0，**1881 passed / 0 failed / 0 skipped** | `work/r18vis/core.log` |
| CoordinateGate / LevelIdGate | PASS 190 files / PASS 171 files | `work/r18vis/coordinate.log`、`levelid.log` |
| capability `--check` | current | `work/r18vis/capability.log` |
| 隔离 `--headless --validate-data` | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 … cards=50 crossIssues=0` | `work/r18vis/validate-data.log` |
| 1-1 `--selftest --mute` | exit0：`LEVEL SELFTEST done passes=239 failures=0` | `work/r18vis/selftest-11.log` |
| Intro10Scene `--selftest` | exit1：**passes=31 failures=1**；唯一 FAIL=`live pea ground shadows follow the diorama pool … projectiles=0 shadowItems=0`（RL16/17 同条旧红） | `work/r18vis/selftest-intro10.log` |
| save golden | exit0：`GOLDEN SAVE SUMMARY pass=30 fail=0`；2-5 KNOWN-REJECT 仍在 | `work/r18vis/save-golden.log` |

基线脚本 `work/r18vis/baseline.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP/PVZ_PROFILE_PATH；PVZ_EN_DIR/PVZ_CN_DIR 指原版资源根）。

## 2. Round40 指定修复 — 独立真窗复核（[S]/[D]/[W]/[P]）

### 2.1 源与实现静态对应

- [S] `ConstEnums.h:976-994`：`RENDER_LAYER_TOP=400000`、`RENDER_LAYER_FOG=500000`、`RENDER_LAYER_UI_TOP=700000`，且 `RENDER_LAYER_FOG+1=500001` 严格位于 FOG 与 UI_TOP 之间。
- [S] `Lawn/Plant.cpp:413-420`（419 行）：Plantern 常驻附着粒子 `AddAttachedParticle(mX+40, mY+40, RENDER_LAYER_FOG + 1, PARTICLE_LANTERN_SHINE)`。
- [S] `Lawn/GameObject.cpp:36`：GameObject 默认 `mRenderOrder=RENDER_LAYER_TOP(400000)`；`Lawn/CursorObject.cpp:228-237` 的 CursorPreview 构造不覆写；`Lawn/Board.cpp:6043-6053,6363` 用 `mRenderOrder` 加入同一 render list；`Board.cpp:5954-5961` 对同 z 按 `mGameObject` 指针 tie。故 CursorPreview 与 TOP 是**同 z**，不是 TOP+1；Round40 将 `CursorPreview=TopParticle=591` 并把 `PlantPreviewLayer` 保留在 `EntityRoot` 之前，是本轮所验的确定性线性化（早兄弟先画，同层 TOP 粒随后画在上面）。
- [D] `src/Level/LevelLayerZ.cs:43-60`：`TopParticle=591`、`CursorPreview=TopParticle=591`、`Fog=593`、`AboveFog=594`、`TopUi/Hud=595`；`TopParticleLocal=586`，`EntityRoot=5`，`RowStride=100`；所有旧 UI/Overlay 相对层由 `TopUi` 派生。`src/Core/ZOrder.cs:11-24` 保存同一源绝对 z 族。
- [D] `src/Presentation/Actors/Actor.cs:817-831`：`IsAboveFogCanvasParticleZ(z)=>z>=ZOrder.Fog(500000)`；`ParticleCanvasZ(500001)->AboveFog594`，`ParticleCanvasZ(400000/44/45)->TopParticle591`，相对 z 保持 clamp 原值；两条 actor 粒子发射口（`Actor.cs:771-772,800-801`，`PlantZombieActors.cs:1013`）均 `ZAsRelative=!IsTopCanvasParticleZ(zIndex)`，对 500001 为 false（root-level 绝对）。`ExplosionFx.cs:23-39` 的 Powie 仍走 TOP 400000→591。
- [D] `src/Level/LevelScene.cs:659-665,797-822,871-878`：PlantPreview 在 AddChild EntityRoot 前（idx4<idx8），PlantingPools/Pool/ProjectileTrail 在 EntityRoot 下 rel586→eff591；Hud z=LevelLayerZ.Hud=595；`LevelScene.Fog.cs:38` FogLayer=593；`LevelScene.Stormy.cs:47` StormLayer=593（另见 R18-OBS1）。

### 2.2 独立 work-only 探针（本席新写，不照抄官方 R164 行号）

`work/r18vis/repo` = `git archive HEAD 50b68b5` + 主仓 `assets_local` 内容与 `.godot`；只在 work 副本新增 `src/Dev/R18VisualAuditProbe.cs/.tscn` 并 `dotnet build` exit0（`work/r18vis/build-probe.log`）。最初 `r18vis_ind_43` 一次失败是**本席副本夹具错误**：`assets_local` 已有 tracked README 导致 Copy-Item 嵌套漏拷、TryPlant/spawn 资源缺失（`ok=False` / `spawn node missing P_01`，非产品 FAIL）；按内容合并 assets 后两个正式 tag 全部 24/0。该首跑不计产品结论。

探针只读真实 `LevelScene.tscn`：Windows 真窗、`Engine.TimeScale=0`、手工 100Hz `rt.Step()`；800×600 与 1280×720 `-Wide`（visible 1066×600）各用全新 APPDATA/profile，en、HD off、seed 20261213。

| 正式 tag | 800×600 | 1280×720 -Wide | 证据 |
| --- | ---: | ---: | --- |
| `R18VisualAuditProbe` | **24 / 0，exit0** | **24 / 0，exit0** | `runs/r18vis_ind43b/run.log`、`runs/r18vis_ind169b/run.log` |

关键实测（两窗逐值相同；`pass=24 fail=0`）：

| 项 | 实测 | 证据/说明 |
| --- | --- | --- |
| S1/S2/S3 常量与映射 | `HighestBoard=590 TopParticle=591 TopParticleLocal=586 CursorPreview=591 Fog=593 AboveFog=594 TopUi=595 Hud=595`；PCZ(400000)=591、PCZ(45)=591、PCZ(500001)=594；`IsAboveFog(500001)=true`、`IsAboveFog(400000)=false`；210/70/0/-3 相对值不变 | 独立真窗日志 S1–S3；两窗同值 |
| A1/A1b 1-1 实际节点 | `preview rel=591 eff=591 previewIdx=4`，`entityRootIdx=8`，`planting/pool/trail rel=586 eff=591`，`hud rel=595 eff=595`，`overlay rel=605 eff=605` | 同层 preview 早兄弟；HUD 在 TopUi595；Overlay>AboveFog |
| A2 1-1 真 TryPlant | `ok=True items>0`；dirt layer eff591==preview591，previewIdx4<entityIdx8 | 真实 `LevelRuntime.TryPlant(2,2)`（非手插粒子） |
| A3 1-1 真 CherryBomb | `powie rel=591 eff=591 asRel=False`，guard=100；ctrl P_01 eff205；`ExplosionFx.PowieZIndex=400000` | 同层 <=> preview 591；真 `rt.Step()` 产出 `ParticleEffect_powie_*` |
| B1 4-1 真雾层 | `hasFog=True`，`fog rel=593 eff=593 idx=5`，`storm rel=593 eff=593`，`top rel=586 eff=591`，`preview rel=591 eff=591 idx=4`，`hud=595`，`overlay=605`，`opacity(6,0)=200, (5,0)=0, (8,0)=255` | 真关卡 StageHasFog；preview/TOP 同591且早兄弟；Fog593 严格大于两者；Hud595>AboveFog594>Fog593 |
| B2 4-1 真 TryPlant | 在厚雾格 (6,0) `ok=True items>0`，TOP eff591<Fog593，preview index4<entity8 | dirt 仍被雾洗而非画在雾上；截图 `r18vis_ind43b_b_fog_dirt_under_fog_tie591.png` |
| B3 4-1 真 CherryBomb Powie | `powie rel=591 eff=591 asRel=False`，guard=100，`<Fog593`，==preview591 | TOP400000< FOG500000 仍成立；截图 `..._b_fog_powie_under_fog_tie591.png`（被雾半透明洗过） |
| B4 4-1 真 Plantern（真实厚雾格） | 选 (7,0)（非已种 6,0）：`opacity=255 x=600 y=80`；`ParticleEffect_lantern_shine` **rel=594 eff=594 asRel=False**，parent=`Actor_P_26_21`；594 > Fog593 > TOP/preview591；594 < HUD595 < Overlay605 | 真 `Bridge.Spawn(P_26)` 触发真实 `PlanternComponent.OnSpawn` 粒子；两窗同值；截图 `..._b_plantern_above_fog.png` |
| B 额外像素观察（非门禁） | 同一 4-1 场景隐藏真 lantern 节点 × Fog Modulate 开/关：800×600 delta `count=9705 strong=4649 ratio=0.584 bboxOn=(516,0)-(762,242)`；1280×720 `count=14763 strong=6919 ratio=0.591 bboxOn=(778,0)-(1076,290)` | 仅作 594 结构的辅助图文证据，不单独作为 PASS 门禁；截图四态 `..._b_plantern_fog_{on,on_noshine,off,off_noshine}.png` |
| C1/C2 真 1-5 传送带 Explode-o-nut | `selected+planted` explosive nut → 真碰撞 `ParticleEffect_powie`：`rel=591 eff=591 asRel=False`，`>row2 plant205`，`<Fog593/TopUi595`，guard 记录在日志 | 实际 conveyor.AddCard→Select→TryPlant→rt.Step；截图 `..._c_bowling_powie_top591.png` |

截图位于 `runs/r18vis_ind43b/` 与 `runs/r18vis_ind169b/`（各自 `r18vis_ind*_*.png`）。本席目检 800×600 `b_plantern_above_fog.png`：Plantern 的黄色环形光晕在白色厚雾前景可见，而同图 Powie 字被雾压在下方；1-1 `a_powie_topo591_tied_preview.png` 显示正常 TOP Powie 与种植土粒。

## 3. 官方旧探针 fresh 双窗矩阵（17 probes × 2 = 34 runs，全部首跑绿）

全部新 tag `r18vis_*`、runner `work/r13vis/r13vis-runner.ps1`（与 `work/r142-chooser-rerun.ps1` 同参，额外透传 `-Extra`）、`-Locale en -TimeoutSec 300 -NoBuild`、每 tag 独立 APPDATA/LOCALAPPDATA/TEMP/profile。逐 run 原始日志 `runs/<tag>/run.log`；驱动/结果 `work/r18vis/run_matrix.ps1`、`work/r18vis/matrix-results.txt`（34 条 rc=0 + `MATRIX_DONE`）。

| Probe | 800×600 | 1280×720 -Wide | 备注 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **89 / 0** | **89 / 0** | 含 Scene N/O/P、4-1 Plantern/AboveFog、preview tie；exit0 |
| R131HitFxLayerProbe | **103 / 0** | **103 / 0** | 新 seam 期望；exit0 |
| R134ProjectileRowLayerProbe | **101 / 0** | **101 / 0** | exit0 |
| R141FogProbe | **67 / 0** | **67 / 0** | exit0 |
| R159World4Level410Probe | **61 / 0** | **61 / 0** | exit0 |
| PlantsR24Probe | **169 / 0** | **169 / 0** | checks=169 |
| PuffFumeR60Probe | **49 / 0** | **49 / 0** | exit0 |
| NightPlantsBR54Probe | **42 / 0** | **42 / 0** | checks=42 |
| ScaredySporeR61Probe | **34 / 0** | **34 / 0** | exit0 |
| R107CraterHouseProbe `--case=all` | **34 / 0** | **34 / 0** | exit0 |
| R120ProgressZProbe（Extra expect en/wide/hd） | **50 / 0** | **50 / 0** | exit0 |
| R139HealthOverlayProbe | **160 / 0** | **160 / 0** | exit0；本轮 wide 无 flake，未重跑 |
| R156BowlingLayerProbe | **33 / 0** | **33 / 0** | checks=33，zs=55,155,255,355,455 |
| R124SquashLayerProbe | **58 / 0** | **58 / 0** | exit0 |
| R60LayersProbe | **54 / 0** | **54 / 0** | checks=54 |
| R127ThreepeaterPreviewEdgeProbe | **189 / 0** | **189 / 0** | exit0；本轮 wide 无 RL17 瞬时 flake，未重跑 |
| R113LevelFeelProbe `-Mode dave` | **18 / 0** | **18 / 0** | checks=18 |

所有 tag 对应 `r18vis_164burn_{43,169}`、`r18vis_131_{43,169}`、`r18vis_134_{43,169}`、`r18vis_141fog_{43,169}`、`r18vis_159_{43,169}`、`r18vis_plants24_{43,169}`、`r18vis_pufffume60_{43,169}`、`r18vis_nightplants54_{43,169}`、`r18vis_scaredy61_{43,169}`、`r18vis_r107all_{43,169}`、`r18vis_120_{43,169}`、`r18vis_139_{43,169}`、`r18vis_156_{43,169}`、`r18vis_124_{43,169}`、`r18vis_r60layers_{43,169}`、`r18vis_127_{43,169}`、`r18vis_113dave_{43,169}`。全部 `rc=0`，矩阵日志扫描未发现 `FAIL` 行。

## 4. 非阻断观察（不是当前产品 FAIL）

- **R18-OBS1 — Storm 仍折叠在 Fog=593，新增 AboveFog594 后与源 FOG+3 次序不同（当前内容不可达）。** [S] `Lawn/Board.cpp:6361` 为 Storm 生成 `MakeRenderOrder(RENDER_LAYER_FOG, 0, 3)` = **500003**，高于 Plantern 的 FOG+1=500001；[D] `src/Level/LevelScene.Stormy.cs:47` 仍 `ZIndex=LevelLayerZ.Fog=593`（连同其旧注释称同 Fog band），于是若 Storm 与 Plantern 同场，ports 会把 Plantern 的 594 画在 Storm 593 上，方向与源相反。**当前不可达/不判 FAIL**：4-10 是唯一 stormy 关，`StageHasFog=false`，4-10 的 conveyor pool 只有 LILY_PAD/SEA_SHROOM/MAGNET_SHROOM/BLOVER/CACTUS/STARFRUIT/SPLIT_PEA/PUMPKIN、无 PLANTERN；actors 数据仅 P_26 有 particleZIndex=500001，别处无 FOG+1 actor 粒子。建议 lead 留下一条未来任务：若将来新增 storm+FOG+1 同场内容，再为 Storm 单独分槽（并补交叉探针）。本席未改代码。
- **R18-OBS2 — 旧注释仍写 64/65/592/594 等旧 seam 数值。** `LevelScene.cs:656-664`、`LevelScene.Fog.cs:8-9`、`LevelScene.Stormy.cs:11-16` 仍带 stride-10 时代说明；仅注释，无运行影响。RL17 已记录同类，不是本轮新产品缺陷。

## 5. 未验 / 限制（不计 PASS）

- 仅 en、HD off、非全屏、seed=20261213、800×600 / 1280×720 -Wide（visible 1066×600）；未测 zh、HD on、1920×1080、全屏、高倍速、长时完整关。
- 独立探针的 4-1 Plantern 用真实 `Bridge.Spawn(P_26)`（4-1 不是可选卡池，无法普通选卡种下；与 RL17 机制席同法），CherryBomb/Powie 也是 Bridge.Spawn 后真实 `rt.Step()`；种植土粒用真实 `TryPlant`，1-5 Explode-o-nut 用真实 conveyor.AddCard→Select→TryPlant→碰撞。未把 Bridge 直放说成自然整关通关。
- 独立探针像素 delta 只是辅助，未做原版 1.0.0.1051 exe 逐像素对照；结构/真节点 z+树序+实际可见截图为主证。
- 官方矩阵共 34 runs 为本轮 fresh；其它未列入的前轮探针、全 50 关 E2E、完整动画/音频/影子/互动矩阵不由此报告认证；这些仍由各自机制/数据席位与 lead 汇总。
- R18-OBS1 的 storm 源偏移只做静态源/实现对照，未新写 storm+Plantern 的合成场景（当前无合法入口）；不冒充动态证据。
- `Intro10Scene` 旧 31/1 仍原样红，既非本席所改，也不计 PASS。

## 6. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 受审仓：`D:/all/项目/PVZGodotZP` HEAD `50b68b57d6c820e2608c3086d1505d9b1bea7a54`；开工 `work/r18vis/head.txt`、`status-before.txt`；本席唯一交付 `D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW18_VISUAL_R141.md`。
- 基线：`work/r18vis/{baseline.ps1,build.log,core.log,coordinate.log,levelid.log,capability.log,validate-data.log,selftest-11.log,selftest-intro10.log,save-golden.log,build-exit.txt}`。
- 官方矩阵：`work/r18vis/run_matrix.ps1`、`work/r18vis/matrix-results.txt`、`work/r18vis/r18vis_*.out`；34 个 `runs/r18vis_<probe>_{43,169}/run.log`（含截图由探针自身保存）。
- 独立探针：`work/r18vis/repo/src/Dev/R18VisualAuditProbe.cs`、`.tscn`（仅 work-only，不进主仓）；构建 `work/r18vis/build-probe.log`；runner `work/r17mech/r17-runner.ps1 -Project work/r18vis/repo`；正式日志 `runs/r18vis_ind43b/run.log`、`runs/r18vis_ind169b/run.log`；截图 `runs/r18vis_ind43b/r18vis_ind43b_*.png`、`runs/r18vis_ind169b/r18vis_ind169b_*.png`。夹具首跑 `runs/r18vis_ind_43/run.log`（仅记录，不计）。
- [S] 锚点（`work/pvz_research/_src/PvZ-Portable/src/`）：`ConstEnums.h:976-994`；`Lawn/GameObject.cpp:36`；`Lawn/CursorObject.cpp:228-237`；`Lawn/Board.cpp:5954-5961,6043-6053,6355-6363`；`Lawn/Plant.cpp:413-420`。
- [D] 锚点（`src/`）：`Level/LevelLayerZ.cs:43-60`；`Core/ZOrder.cs:11-24`；`Presentation/Actors/Actor.cs:771-772,800-801,817-831`；`Presentation/Actors/PlantZombieActors.cs:136-143,1013`；`Presentation/Actors/ExplosionFx.cs:23-39`；`Level/LevelScene.cs:659-665,797-822,871-878`；`Level/LevelScene.Fog.cs:38`；`Level/LevelScene.Stormy.cs:47`；`Data/Levels/4-10.json:513-550`。

## 7. 判定

**PASS — 第十八轮视觉 / 坐标 / 宽屏（本席本轮已跑范围），未发现新的已坐实产品 FAIL。** Round40 的 AboveFog594 / CursorPreview tie591 / TopUi595 及 R17-M01/M02 经独立真窗双窗与官方 R164 等 17×2 探针复核成立；基线 build/Core/gates/validate/selftest/golden 全绿（Intro10 旧 31/1 只记录）。本席只读，未改 production/test、未 commit；唯一新增为本报告。整体发布由 lead 汇总三席与全量未验项决定。
