# W4 独立验证 #17 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十七轮，成员 `w4-review17-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=4d668ace80781c83677885cae498decd4d299817`（4d668ac；Round36–38：Powie TOP、Fog seam、Dancer mower puff、旧 z/非 z 探针、FadeOut hold）。写报告前 `git status --porcelain` 为空。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW17_VISUAL_R141.md`。work-only HEAD 副本、独立探针、脚本、截图与日志只在 `D:/all/项目/DSH工作区/work/r17vis/`、`runs/r17vis_*`（不在主仓）。
> 记号：`[S]`=`work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（en、HD off、seed=20261213、800×600 / 1280×720 -Wide(visible 1066×600)）；`[D]`=读本仓源码/数据静态核对；`[W]`=只在 work-only HEAD 副本新增的独立探针。未跑原版 exe，未新反编译。

## 0. 结论（先给 lead）

**视觉 / 坐标 / 宽屏（本席本轮已跑范围）：PASS — 未发现新的、已坐实的产品 FAIL。**

- **Round36/38 指定修复经独立复核成立**：`R17VisualAuditProbe` 双窗 **23 PASS / 0 FAIL ×2**（exit0）；证明真实 1-1 CherryBomb Powie、1-5 传送带 EXPLODE_O_NUT Powie、4-1 厚雾中的 Powie 与种植土粒均 `eff591 < Fog593` 且 `ZAsRelative=false`；4-1 FogLayer 可见、`TopParticle591 < PlantPreview592 < Fog593 < TopUi/Hud594`；Lead Dancer mower puff/cloud 为 `rel215/214 → eff220/219`，**Backup Dancer 与普通僵尸仍是 `rel212/211 → eff217/216`**（Backup 未被 `IsDancer` 误判）。
- **官方旧探针 fresh 双窗矩阵**（17 probes × 2 窗 = 34 个配置，`-NoBuild`、每 tag 独立 APPDATA/profile）：32 个首跑 exit0/fail0；2 个首跑红为**既有同型采集 flaky**（R139HealthOverlay 169=157/3、R127ThreepeaterPreviewEdge 169=188/1）。两者各自**单独隔离重跑**均恢复全绿：`r17vis_r139_169b` **160/0**、`r17vis_r127_169b` **189/0**。详见 §3/§4；不把这两条首跑红记成产品 FAIL，也不隐瞒首跑红。
- **基线**：build exit0 / 0 error；Core **1881 passed / 0 failed / 0 skipped**；CoordinateGate PASS 190 files；LevelIdGate PASS 171 files；capability current；隔离 `--validate-data` `levels=50 … crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**。Intro10Scene selftest 仍是 **31/1**（旧 `live pea ground shadows … projectiles=0 shadowItems=0`，与 RL16 同一既知旧红；本轮不改判它）。
- **两项非阻断观察（非产品 FAIL）**：R17-OBS1 = R120 band-top stress 断言在 Round37 被改为 `topBand.Z == TopParticle`，而 `BoardMaxObserved` 会采到常驻 `PlantingParticles` eff591，已不再真正证明请求的 row5 +85 splash(590) 在带内（探针口径弱化，建议 lead 留意）；R17-OBS2 = 就本地 `[S]` 而言 source CursorPreview 的 mRenderOrder 默认就是 400000（=TOP），与 TOP 粒子同 z 由指针 tie 决定，并非严格 399999；端口固定为 592（TOP 之上）是合法的线性化，不影响 TOP<FOG 的修复结论。详见 §5。

整体发布不由本席单独判定；本结论只覆盖视觉/坐标/宽屏已跑范围，三席与 lead 汇总为准。

## 1. 方法 / 基线（本席实跑，HEAD 4d668ac，fresh 隔离）

已读：`docs/FIDELITY_GATES.md` 全文、`docs/USER_BUG_LEDGER_W1_W3.md` 全文（§6 V0–V9）、前 1–16 轮 `docs/INDEPENDENT_REVIEW*_VISUAL_R141.md`（重点 RL16 全文、RL15/14/13/11/12 全、1–10 摘要/FAIL 段）、`docs/W4_REVIEW16_POWIE_FOG_DANCER_R36.md` 全文、`docs/W4_ROUND38_NONZ_TRIAGE_FADEOUT_R38.md` 全文、`docs/W4_LEVEL410_R141.md`、`docs/W4_GOLDEN_RECORD_R141.md`；并读 `git diff dc5efa5..HEAD` 的 production/test/probe 改动。

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区/work/r17vis/`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 errors / 185 既有 warnings | `build.log`、`build-exit.txt` |
| Core `dotnet test tests/PVZGodotZP.Core.Tests/… --no-build` | **1881 passed / 0 failed / 0 skipped** | `core.log` |
| `tools/fidelity/CoordinateGate.ps1` / `LevelIdGate.ps1` | PASS 190 files / PASS 171 files | `coordinate.log`、`levelid.log` |
| capability `--check` | exit0，current | `capability.log` |
| `--headless --validate-data`（隔离 APPDATA/profile） | exit0：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 … cards=50 crossIssues=0` | `validate-data.log` |
| 1-1 `--selftest --mute` | exit0：`LEVEL SELFTEST done passes=239 failures=0` | `selftest-11.log` |
| Intro10Scene `--selftest` | exit1：**passes=31 failures=1**；唯一 FAIL=`live pea ground shadows follow the diorama pool … projectiles=0 shadowItems=0`（RL16 同条旧红） | `selftest-intro10.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0：`GOLDEN SAVE SUMMARY pass=30 fail=0` | `save-golden.log` |

脚本 `work/r17vis/baseline.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP；`PVZ_EN_DIR`/`PVZ_CN_DIR` 指原版目录）。基线没有把 Intro10 旧红改写成 PASS。

## 2. Round36/38 指定修复 — 独立真窗复核（[W]/[P]）

独立探针：`work/r17vis/repo` = `git archive HEAD` + 从主仓复制 assets_local/.godot；只在 work 副本新增 `src/Dev/R17VisualAuditProbe.cs`、`.tscn`，`dotnet build` 0 error（`probe-build.log`、`probe-build2.log`）；runner `work/r17vis/r17probe-runner.ps1`（只读 work 副本，隔离 profile，`-NoBuild`）。真实 `LevelScene.tscn`、Windows 真窗、`Engine.TimeScale=0`、逐 100Hz `rt.Step()`；4:3 `window=800x600/visible=800x600`，16:9 `window=1280x720 -Wide/visible=1066x600`。

| 独立探针 tag | 800×600 | 1280×720 -Wide | 日志 |
| --- | ---: | ---: | --- |
| `R17VisualAuditProbe` | **23 / 0**，exit0 | **23 / 0**，exit0 | `runs/r17vis_probe43b/run.log`、`runs/r17vis_probe169/run.log` |

首跑 `r17vis_probe43` 是 22/1：唯一 FAIL B1 源于我自己的探针夹具多写了 `FogOpacityAt(5,0)>0`，而 4-1 左雾列=6、col5 本来无雾（日志 `opacity60=200 opacity50=0`）。只改 work 副本探针条件后 `43b`/`169` 双窗 23/0，两窗归一化 20 条 PASS/关键 INFO 行 0 diff。该首跑不计任何产品结论。

### 2.1 Powie TOP（Round36 R16-D01/V01/M01）— PASS

- [D] `src/Presentation/Actors/ExplosionFx.cs:22-44`：`PowieZIndex=400000`；`SpawnPowie` 用 `ZIndex=Actor.ParticleCanvasZ(zIndex)`、`ZAsRelative=!Actor.IsTopCanvasParticleZ(zIndex)`；`Actor.cs:817-830` 中源 `RENDER_LAYER_TOP`/FOG+1/旧 44/45 → `LevelLayerZ.TopParticle`。`src/Level/LevelRuntime.Mowers.cs:420-444` 的 Explode-o-nut puff Powie 走 `ExplosionFx`；`[S] Plant.cpp:2413` 明确 `AddPvzpParticle(..., RENDER_LAYER_TOP, PARTICLE_POWIE)`。
- [P] **真实 1-1 CherryBomb**：row2 先 `P_01@100` 对照（`rel200 eff205`），`P_03@420` 后 `rt.Step()` guard=100 出真实 `ParticleEffect_powie_*`：**rel591 / eff591 / ZAsRelative=false**，> `HighestBoardZ590` 与 ctrl205，< `Fog593` < `TopUi594`；`ExplosionFx.PowieZIndex==400000`（`r17vis_probe43b/run.log` A3、`r17vis_probe169` 同值）。
- [P] **真实 1-5 传送带 EXPLODE_O_NUT**：`AddCard("EXPLODE_O_NUT")` → `SelectBattleCard` → `TryPlantSelected(1,2)` 得到 Explosive 坚果；在 `nut.X+55` spawn Z_01，guard=14 出 `ParticleEffect_powie`：**rel591/eff591/ZAsRelative=false**，> row2 plant205，< Fog593/TopUi594（C2）。
- [P] **真实 4-1 厚雾**：`P_03` 在 col6 row0 爆炸 → Powie rel591/eff591/ZAsRelative=false；`< FogLayer593`，`> HighestBoardZ590`（B3）。即源 TOP400000<FOG500000 的次序成立。
- 截图（真窗，非 headless）：`runs/r17vis_probe43b/r17vis_probe43b_{a_powie_top_43or169,b_fog_powie_under_fog,c_bowling_powie_top}.png` 与 `runs/r17vis_probe169/` 同名；B3 图目检可见 Powie 在雾带内被半透明雾洗过（非清晰浮在雾上）。

### 2.2 Fog seam / 严格序（Round36 R16-V02）— PASS

- [S] `ConstEnums.h:976-994`：`RENDER_LAYER_TOP=400000 < RENDER_LAYER_FOG=500000 < RENDER_LAYER_UI_TOP=700000`；`Board.cpp:6355-6358` FOG 入统一 render list 后排序。
- [D] `src/Level/LevelLayerZ.cs:43-59`：`HighestBoardZ=590`、`TopParticle=591`、`TopParticleLocal=586`、`CursorPreview=592`、`Fog=593`、`TopUi/Hud=594`；`LevelScene.cs:797-823` 三层 TOP 粒子层改 `TopParticleLocal`；`LevelScene.cs:659-665` 预览/Fog/Storm；HUD等全部由 `TopUi` 派生。
- [P] **1-1**：`PlantingParticles`/`PoolPlantingParticles`/`ProjectileTrailParticles` 均 parent=EntityRoot、rel586、eff591；`PlantPreviewLayer` rel592/eff592；`HudLayer` rel594/eff594；`OverlayLayer` eff604。真实 `TryPlant` 出 `PlantingParticles.RenderItems.Count=8` 而层 eff591（A1/A2）。
- [P] **4-1 真实雾关**：`StageHasFog=True`；FogLayer visible、rel593/eff593；`PlantingParticles` rel586/eff591；preview rel592/eff592；hud rel594/eff594；`FogOpacityAt(6,0)=200`。先在 (6,0) 真实 `TryPlant`，dirt 8 项在 eff591 层、严格 < Fog593（B2，图 `r17vis_probe43b_b_fog_dirt_under_fog.png`）；再在同格附近真实 CherryBomb 出 Powie 591，严格 < Fog593（B3，图 `..._b_fog_powie_under_fog.png`；16:9 同名在 `runs/r17vis_probe169/`）。
- 结论：R16-V02 的「TOP 与 Fog 同 591、EntityRoot 后兄弟把 TOP 画在雾上」已闭合；当前 strict chain 为 `HighestBoard590 < TopParticle591 < CursorPreview592 < Fog593 < TopUi594`，且 4-1 真实种植土粒/Powie 均在雾层之下。

### 2.3 Dancer mower puff（Round36 R16-M02）— PASS

- [S] `Zombie.cpp:8603-8606`：puff 为 `AddReanimation(mPosX-73,mPosY-56, mRenderOrder+2, REANIM_PUFF)`、`AddPvzpParticle(mPosX+110,mPosY, mRenderOrder+1, PARTICLE_MOWER_CLOUD)`；Lead Dancer `mRenderOrder` 为 zombie layer +8（`Zombie.cpp:651-671`），普通僵尸 +4。
- [D]/[P] 端口 `LevelRuntime.Mowers.cs:427-434` 对 `snapshot.IsDancer` 分支：puff=row band `DancerBodySlot(13)+2=15`、cloud=`DancerBodySlot+1=14`；否则 `ZombieBodySlot(10)+2=12` / `+1=11`。`ActorSceneBridge.cs:1525-1536,1586` 在快照和 cache 比较都带 `Definition.Dancer != null`；数据里只有 `DANCING_ZOMBIE`（Z_09）有 `dancer`（`actors.json:8782`），`BACKUP_DANCER`（Z_10）只有 `backupDancer`（`actors.json:9195`），没有 `dancer`。
- [P] 1-1 row2 真实 mower 触发（`Z_09/Z_10/Z_01` 各单独一场景，x=-17、`State.Phase=Dying` 后 `rt.Step()`，`MowerKills` 0→1）：

| 受试 | body rel/eff | puff rel/eff | cloud rel/eff | 结果 |
| --- | ---: | ---: | ---: | --- |
| Lead Z_09 | 213 / 218 | **215 / 220** | **214 / 219**（=DancerArmSlot14） | PASS；puff>arm>body |
| Backup Z_10 | 210 / 215 | **212 / 217** | **211 / 216** | PASS；按普通槽，未被误判 |
| 普通 Z_01 | 210 / 215 | 212 / 217 | 211 / 216 | PASS；对照 |

- 原始证据：`runs/r17vis_probe43b/run.log` 的 `R17VIS INFO D lead … bodyRel=213 bodyEff=218 puffRel=215 puffEff=220 cloudRel=214 cloudEff=219 kills=0->1`、`D backup … bodyRel=210 … puffRel=212 … cloudRel=211`、`D ordinary …`；16:9 归一化 0 diff（同值）。截图 `runs/r17vis_probe43b/r17vis_probe43b_d_lead_dancer_puff.png` / `runs/r17vis_probe169/r17vis_probe169_d_lead_dancer_puff.png`。
- 说明：`State.Phase=Dying` + 真实 mower Step 与官方 R164 Scene O 相同的确定性触达方式（不是完整自然对局）；核心判据是真实节点的 rel/eff Z 与备份/普通三态对照。

### 2.4 其它 Round38 改动 — 由官方旧探针复核

- FadeOut target emitter hold 50 tick：官方 `PuffFumeR60Probe` fresh 双窗 **49/0 ×2**（含 `ProjectileTrailCrossFades>=1 && ActiveProjectileTrailCount>=1` 与 55 tick 末态）；NightPlantsBR54 新期望 1999/1899/hits2/row0 alive 亦 **42/0 ×2**；ScaredySporeR61 **34/0 ×2**。源码对照 `PvzpParticle.cpp:731-739,806-817,1175-1232` 与 `src/Actors/ParticleEffects.cs:331-339,478-495,932-973` 的 50 tick 保持语义一致。本席未另写 FadeOut 独立数值探针；只以官方探针 fresh 结果计本席位 PASS。

## 3. 旧探针 fresh 双窗矩阵（17 probes × 2 窗 = 34 配置）

全部新 tag `r17vis_*`、独立 APPDATA/LOCALAPPDATA/TEMP/profile、en、HD off、seed 20261213、`-NoBuild`；runner `work/r13vis/r13vis-runner.ps1`（与官方同参，仅加 `Extra` 透传）。逐 run 日志 `runs/<tag>/run.log`。

| Probe | 800×600 | 1280×720 -Wide | 备注 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **88 / 0** | **88 / 0** | 含 R36 新 Scene N/O/P/其余旧断言 |
| R131HitFxLayerProbe | 103 / 0 | 103 / 0 | |
| R134ProjectileRowLayerProbe | 101 / 0 | 101 / 0 | |
| R141FogProbe | 67 / 0 | 67 / 0 | |
| R159World4Level410Probe | 61 / 0 | 61 / 0 | |
| PlantsR24Probe | 169 / 0 | 169 / 0 | checks |
| PuffFumeR60Probe | 49 / 0 | 49 / 0 | |
| NightPlantsBR54Probe | 42 / 0 | 42 / 0 | |
| ScaredySporeR61Probe | 34 / 0 | 34 / 0 | |
| R107CraterHouseProbe `--case=all` | 34 / 0 | 34 / 0 | |
| R120ProgressZProbe（Extra: expect en/wide=false/true/hd=false） | 50 / 0 | 50 / 0 | |
| R139HealthOverlayProbe | 160 / 0 | 157 / 3 首跑 → **169b 160/0** | 采集 flaky，见 §4 |
| R156BowlingLayerProbe | 33 / 0 | 33 / 0 | `zs=55,155,255,355,455` |
| R124SquashLayerProbe | 58 / 0 | 58 / 0 | |
| R60LayersProbe | 54 / 0 | 54 / 0 | checks |
| R127ThreepeaterPreviewEdgeProbe | 189 / 0 | 188 / 1 首跑 → **169b 189/0** | 采集 flaky，见 §4 |
| R113LevelFeelProbe `-Mode dave` | 18 / 0 | 18 / 0 | |

汇总 `work/r17vis/matrix-results.txt`（34 条 + 失败原文 + `MATRIX17_DONE`）。所有未标红的首跑均 `exit=0`、summary `fail=0/failures=0`；两个首跑红均已在同窗口单独重跑全绿（证据见 §4）。

## 4. 两条首跑红的定性（记录原始红，不掩盖，重跑隔离绿）

### 4.1 R139HealthOverlayProbe 1280×720：`r17vis_r139_169` 157 pass / 3 fail → 隔离重跑 `r17vis_r139_169b` 160/0

- 首跑三条均 `C PIXELS row{r}->{r+1}: row{r} health text is BELOW next-row real PEA layer`：row0→1 `strengthRatio=0.555`、row3→4 `0.511`、row4→5 `0.430`（阈值 ≤0.42）。detail: overlap 700/975/873、labelVisibleOnCover 477/578/454。同一轮 800×600 为 **160/0**。
- 隔离重跑 `runs/r17vis_r139_169b/run.log`：**160/0 exit0**，同三条 ratio 0.200/0.382/0.189；输入与标签足迹也不同（如 row0 overlap 780 vs 700、labelFootprint 6190 vs 6102）。
- 归类依据：该三像素的 ratio 值在历史多次运行间本来就波动（`r16vis_139_169` 0.392/0.256/0.291、`r37_r139_169` 0.362/0.256/0.291、`r15a_R139HealthOverlayProbe_169` 0.325/0.162/0.173 均绿）；同型首红已在 `INDEPENDENT_REVIEW2_DATA_R141.md:120-121` 记录（并发时 `rv2d_r139h_169` 158/2→ratio0.498/0.434，清空其它探针单独两次重跑均 160/0）。本席重跑同窗口 **160/0**。Round37 后至 HEAD 的 production 只有 `ParticleEffects.cs`（FadeOut hold），与 HealthOverlay/PEA 遮挡无交集，且 `r37_r139_169` 已 160/0。判为采集 flaky，不计产品 FAIL。

### 4.2 R127ThreepeaterPreviewEdgeProbe 1280×720：`r17vis_r127_169` 188 pass / 1 fail → 隔离重跑 `r17vis_r127_169b` 189/0

- 首跑唯一 FAIL A23：`grid=x=12 y=0 x1=1278 y1=712 w=1266 h=712 count=90057 ghost=x=12 y=0 x1=1278 y1=712 w=1266 h=712 count=90070` —— 两图 BBox 同为整窗（连原本正常的 55×68 body BBox 也被整屏 diff 淹没），是 RL14/RL15/RL16 多次记录的「全窗瞬时差」同签名。
- 隔离重跑 `runs/r17vis_r127_169b/run.log`：**189/0 exit0**；A23 正常：`grid=x=603 y=199 x1=685 y1=291 w=82 h=92 count=4071 ghost=x=597 y=187 x1=679 y1=279 w=82 h=92 count=4084`（与 RL14 通过值一致）。同一轮 800×600 为 189/0。判为截图采集瞬时 flaky，不计产品 FAIL。

## 5. 非阻断观察（不是产品 FAIL；供 lead 决定是否处理）

- **R17-OBS1 — R120 band-top stress 断言口径变弱（Round37 探针改动，不是本轮 production）**：`R120ProgressZProbe.cs:587-595` 在 Round37 把 `topBand.Z == LevelLayerZ.HighestBoardZ` 改为 `topBand.Z == LevelLayerZ.TopParticle`。但 `BoardMaxObserved`（`:116-131`）会遍历 `_entityRoot` 子树，包含始终存在的 `PlantingParticles`（eff591）——因此该断言现在容易由常驻 TOP 粒子层满足，**不再直接证明** 刚刚 `RequestSplash(..., RowBandZ.HighestEffect(5),...)` 生成的 row5 +85 splash（源应在 eff590）在带内；`SplashEffects.Count>0` 只保证 splash 对象存在。建议若要恢复该断言的牙，直接取新 splash 的节点/层级值断言其 z（本席未改探针；该项不影响本轮的 Powie/Fog/Dancer 结论）。
- **R17-OBS2 — CursorPreview 的 source 层值是 tie 不是 399999**：就本地 `[S]`，`GameObject.cpp:36` 默认 `mRenderOrder=RENDER_LAYER_TOP(400000)`，`CursorPreview` 构造未覆盖（`CursorObject.cpp:228-237`）；`Board.cpp:6363` 把它加入同一 render list，`RenderItemSortFunc`（`:5954-5962`）按 `mZPos` 后按对象指针 tie。故 source TOP 粒子(400000) 与 CursorPreview(400000) 是**同 z 任意序**，不是此前注释的“TOP−1”。端口现在把它固定为 `CursorPreview=592`（TOP591 之上，Fog593 之下），属于对源 tie 的一个确定性线性化；Fog(500000) 仍严格高于两者，所以 **R16-V02 的核心结论 TOP<FOG 不受影响，不判 FAIL**。同一原因，`LevelLayerZ.cs` 顶部旧注释（64/65）与 `LevelScene.Fog.cs:9`、`Stormy.cs:14-15` 等仍写旧 64/65，只是陈旧注释，无运行效果。

## 6. 未验 / 限制（不计 PASS）

- 未运行原版 EN 1.0.0.1051 exe/录像；`[S]` 是本地 PvZ-Portable 源码，未新反编译；16:9 无原版逐像素对照。
- 仅 en、HD off、非全屏、seed=20261213、800×600/1280×720；未测 zh、HD on、1920×1080、全屏、高倍速、整关 20/30 波自然通关/奖励/存档 E2E。
- 独立探针 A3 的 CherryBomb 与 4-1 的 P_03 用 `Bridge.Spawn` 直接放置；4-1 的种植用真实 `TryPlant`；Dancer puff 用真实 1-1 READY mower `rt.Step()`，但先设 `State.Phase=Dying`（与官方 R164 同法，非完整自然对局）；没有逐一跑 Dancer 在 2-8/2-9/2-10 的自然全波。
- 旧探针只 fresh 跑了 §3 的 17 个（×2 窗）+ 2 个隔离重跑，不是前 16 轮全部探针列表；未跑项不能据此算 PASS。其他席位的结论（DATA/MECHANISM）由各自报告负责。
- R139 首跑红以及 R127 首跑红已原样记录；按同型 flaky 定性并非产品 FAIL，但保留日志供 lead 复核。
- Intro10 旧 selftest 31/1 只记录，不重开/不掩盖；本轮未验证其修复。

## 7. 证据索引（相对 `D:/all/项目/DSH工作区`）

- 主仓：`HEAD=4d668ace80781c83677885cae498decd4d299817`；只新增 `D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW17_VISUAL_R141.md`；未改 production/test、未 commit。
- 基线：`work/r17vis/{baseline.ps1,build.log,build-exit.txt,core.log,coordinate.log,levelid.log,capability.log,validate-data.log,selftest-11.log,selftest-intro10.log,save-golden.log}`。
- 旧探针矩阵：`work/r17vis/matrix.ps1`、`matrix-results.txt`、`r17vis_*.out`；逐 run `runs/r17vis_<probe>_{43,169}/run.log`（17×2）。
- 首红 + 隔离重跑：`runs/r17vis_r139_169/run.log`（157/3）、`runs/r17vis_r139_169b/run.log`（160/0）、`runs/r17vis_r127_169/run.log`（188/1）、`runs/r17vis_r127_169b/run.log`（189/0）；对应 `.out` 在 `work/r17vis/`。
- 独立探针（仅 work 副本）：`work/r17vis/repo/src/Dev/R17VisualAuditProbe.cs`、`.tscn`；runner `work/r17vis/r17probe-runner.ps1`；`probe-build.log`、`probe-build2.log`；结果 `runs/r17vis_probe43b/run.log`（23/0）、`runs/r17vis_probe169/run.log`（23/0）；首跑夹具错 `runs/r17vis_probe43/run.log`（22/1，不计）。
- 截屏：`runs/r17vis_probe43b/r17vis_probe43b_{a_powie_top_43or169,b_fog_dirt_under_fog,b_fog_powie_under_fog,c_bowling_powie_top,d_lead_dancer_puff}.png` 及 `runs/r17vis_probe169/` 同名 5 张。
- [S] 锚点：`ConstEnums.h:976-994`；`GameObject.cpp:26-37`；`CursorObject.cpp:228-237`；`Board.cpp:5954-5962,6363,6355-6358`；`Plant.cpp:2413`；`Zombie.cpp:651-671,8603-8606,8586-8616`；`PvzpLib/PvzpParticle.cpp:731-739,743-772,806-817,1175-1232`。
- 端口锚点：`src/Level/LevelLayerZ.cs:43-59`；`src/Presentation/Actors/ExplosionFx.cs:22-44`；`src/Presentation/Actors/Actor.cs:817-830`；`src/Level/LevelRuntime.Mowers.cs:417-444`；`src/Level/ActorSceneBridge.cs:1525-1536,1586`；`src/Level/ActorSceneContracts.cs:236-242`；`src/Core/RowBandZ.cs:30-51`；`src/Actors/ActorRenderOrderRules.cs:45-62`；`src/Actors/ParticleEffects.cs:331-339,478-495,932-973`；`src/Data/GameData/actors.json:8782,9195`；`src/Dev/R164BurnReview5Probe.cs:1310-1378`；`src/Dev/R139HealthOverlayProbe.Sections.cs:422-483`；`src/Dev/R120ProgressZProbe.cs:116-131,587-595`。

## 8. 判定

**PASS — 第十七轮视觉 / 坐标 / 宽屏，未发现新的产品 FAIL。** Round36/38 的 Powie TOP（真实 1-1 CherryBomb、1-5 传送带 Explode-o-nut、4-1 雾下）、strict Fog seam（4-1 真实雾层 + 种植土粒 + Powie 全部在雾下）、Dancer mower puff（Lead 15/14 vs Backup/普通 12/11）经独立 work-only 真窗探针双窗 23/0 ×2 成立；旧探针矩阵 34 配置最终均绿（2 条首红为同型采集 flaky，隔离重跑分别 160/0、189/0）；基线 build/Core/gates/validate/selftest/golden 全绿（Intro10 旧 31/1 另记）。仅两项非阻断探针/注释观察（R17-OBS1/OBS2）。本席只读，未改 production/test、未 commit。
