# W4 独立验证 #17 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十七轮，成员 `w4-review17-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=4d668ace80781c83677885cae498decd4d299817`（Round36–38：Powie TOP、Fog seam、Dancer puff、旧 z/非 z 探针、FadeOut）。开工 `git status --porcelain` 为空；未改 production/test、未 commit。
> 只读边界：主仓唯一新增为本文件 `docs/INDEPENDENT_REVIEW17_MECHANISM_R141.md`。独立探针/runner/日志只在 `D:/all/项目/DSH工作区/work/r17mech/`、`runs/r17m_*`；探针为 work-only `git archive HEAD` 副本，不在产品树。
> 记号：`[S]`=`work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本轮 fresh 隔离 profile 真窗实跑；`[D]`=读本仓源码/数据。未运行原版 exe、未人耳/波形；音频只是 CueLog/播放状态与既有音频探针。

## 0. 结论（先给 lead）

**整体 FAIL（Round36–38 的指定点本身基本成立，但 Round36 的 strict seam 修复越界，引入 1 个明确的新还原回归，另有 1 个低一级的源层序偏离。建议只打回这两点，不需要重开其它项）。**

1. **R17-M01 [FAIL，新；Round36 直接引入；双窗同值] Plantern 的 `lantern_shine` 被 Fog 盖住。**
   - `[S]` `Lawn/Plant.cpp:413-426`（`:419`）：PlantInitialize 对 P_26 的常驻附着粒子 `AddAttachedParticle(mX+40,mY+40, RENDER_LAYER_FOG + 1, PARTICLE_LANTERN_SHINE)`；`ConstEnums.h:989-990` TOP=400000、FOG=500000，所以该发射器必须是 **500001，严格高于 Fog500000**。
   - `[D]` 数据 `src/Data/GameData/actors.json:3094` 正确写 `particleZIndex:500001`，`src/Actors/World4Actors.cs:248,266` 原样上报；但 `src/Presentation/Actors/Actor.cs:817-830` 的 `IsTopCanvasParticleZ` 对所有 `z>=ZOrder.UiBottom`（含 500001）一律 `ParticleCanvasZ -> LevelLayerZ.TopParticle`。Round36 把 `src/Level/LevelLayerZ.cs:45-56` 改成 `TopParticle591 < CursorPreview592 < Fog593 < TopUi594`，于是 500001 从原来与 Fog 同591并用 EntityRoot 树序压过 Fog，变成 **591 < 593，被 Fog 层覆盖**。
   - `[P]` 4-1 真窗、独立 work-only 探针 `R17MechanismAuditProbe`（seed 20261213，en，800×600 与 1280×720 -Wide 逐条同值）：真实 `TryPlant` 不在 4-1 卡池（Plantern 在该关不是可选卡），故用真实 `ActorSceneBridge.Spawn(P_26)` 后 `PlanternComponent.OnSpawn` 正常上报。实测 `P_26` body z200/eff205，真实 `ParticleEffect_lantern_shine_0` **z=591、ZAsRelative=false、eff=591**，而真实 `FogLayer` **z=593、Visible=true、eff=593、FogOpacityAt(6,0)=200**。`lanternEff=591 < fogEff=593`；K2/C4 FAIL，双窗相同。证据：`work/r17mech/repo/src/Dev/R17MechanismAuditProbe.cs`；`runs/r17m_ind43d/run.log`、`runs/r17m_ind169d/run.log`。
   - 影响：4-1 等雾关的 Plantern 光晕/点亮粒子画在雾下面，与原版 FOG+1 相反；不是“看起来差不多”可放过。修向：给 FOG+1 单独的 above-Fog 槽（在 Fog 与 TopUi 之间再分一级并顺移派生 UI），或对该源绝对层单独映射；不要把所有高层粒子都塞进 TopParticle，更不能把 Fog 再降回与 TOP 同值（会复发 R16-V02）。

2. **R17-M02 [FAIL，新；Round36 同批改动；中低，源层序偏离] `CursorPreview` 被放到 TOP 之上（592 > 591），而源版 CursorPreview 的 mRenderOrder 是 TOP 本身，不是 TOP+1。**
   - `[S]` `Lawn/GameObject.cpp:26-37` 的 GameObject 构造把 `mRenderOrder` 设为 `RenderLayer::RENDER_LAYER_TOP`（400000）；`Lawn/CursorObject.cpp:228-237` 的 CursorPreview 构造不覆写它。`Lawn/Board.cpp:6043-6053` 加 CursorPreview render item 时直接取 `mZPos=mCursorPreview->mRenderOrder`（`Board.cpp:6363`），`Board.cpp:5954-5961` 对同 z 用 `mGameObject` 指针地址 tie-break。**Board.cpp:6172 的 TOP,0,-1 是 Magnet 的 `PLANT_MAGNET_ITEMS`，不是 CursorPreview**；旧注释/上轮转述把 6172 当成 CursorPreview=TOP−1 是误读。
   - `[D]` `LevelLayerZ.cs:49-56` 现在 `CursorPreview=TopParticle+1=592`，而 `LevelScene.cs:656-675` 把 `PlantPreviewLayer`（592）先于 `EntityRoot(5)` 挂入；所有 TOP 粒子（种植土/爆炸 Powie/拖尾等）在 EntityRoot 内 eff591，结果预览 ghost 严格压在 TOP 粒子之上。RL16 视觉原文已明确“CursorPreview 与 TopParticle 同591本身尚与源序一致，错的只有 Fog/Storm”；Round36 却顺带把它改成 592。
   - `[P]` 4-1 真窗实测 `PlantPreviewLayer z=592 eff=592 rel=True parent=LevelScene idx=4`，`PlantingParticles z=586 eff=591 parent=EntityRoot`：C2/K3 FAIL，双窗同值。它不改变玩法/坐标，只影响同帧预览与顶层粒子的前后顺序；可按低一级处理，但仍是源不等价。修向：恢复 preview 与 TOP 同层、preview 层仍早期兄弟（或复刻源 pointer tie），不要用严格更高值。

### 已确认关闭（本轮不应再打回）

| 项 | 结论 | 本轮独立/官方实测 |
| --- | --- | --- |
| R16-M01 / R16-V01：`ExplosionFx.SpawnPowie` | **PASS** | 独立 B1：`ExplosionFx.PowieZIndex=400000`；`SpawnPowie` 节点 z591、rel=false、eff591 > HighestBoard590。独立 B2：1-5 真实 conveyor.AddCard(EXPLODE_O_NUT)→Select→TryPlant，真实碰撞后 Powie 节点 z591/eff591/rel=false（guard=58）。官方 fresh R164 双窗 88/0 同证。 |
| R16-V02：TOP < Fog 的 strict 拆分（只此方向） | **PASS（仅 TOP<Fog 方向）** | 独立 C1：4-1 StageHasFog=true、Fog visible、opacity(6,0)=200，PlantingParticles eff591 < FogLayer593 < Hud594；HighestBoard590<TOP591<Fog593<TopUi594。但见 R17-M01/M02 的过界。 |
| R16-M02：lead Dancer mower Puff/cloud | **PASS** | 独立 D1–D3：真实 running mower 撞 `ApplyDamage` 后的 dying lead Dancer；snapshot.IsDancer=true，Dancer body z213/eff218；Puff z215/eff220，cloud z214/eff219，均>body；killsDelta=1。普通槽保持 212/211。官方 R164 双窗也测到 ordinary 212/211、Dancer 215/214。 |
| R16 旧探针 z 期望同步（Round37） | **PASS（抽测范围）** | fresh 4:3 R131 103/0、R134 101/0；fresh 双窗 R141Fog 67/0×2、R164 88/0×2。未把 R120/R139/R107 全量重跑当 PASS。 |
| Round38：FadeOut target-emitter 50 tick | **PASS（独立状态 + 真运行时）** | 独立 E4：真实 `ParticleEffectState`（puff_shroom_trail，零 live）`TriggerCrossFade→Step` 恰 50 步 Finished。E3：真实 2-7 TryPlant PUFF_SHROOM、真实弹丸 age 74 过期触发 crossfade：`crossAt=1117 finishAt=1167 delta=50`，liveBefore/after=2，`crossfades=1`，之后 trail 归零；双窗同值。官方 fresh PuffFume60 双窗 49/0。 |
| Round38 非 z 旧期望改正（chill/frozen/Doom） | **PASS，非放宽** | [S] Board.cpp:4981-4995 plants 先于 zombies、Zombie.cpp:4617-4633 同 tick 递减 chilled/ice；所以 ApplyChill(2000) 在该 Step 后是1999，100冻结tick后1899；X 精确相等。Doom `Board.cpp:9372-9400` 是 circle∩GetZombieRect：中心(240,420)、r250，row0 (200,50) 的 rect 底165，最近 dy=255>250，所以只命中 row3 与 row2 ScreenDoor 两只；row0 应存活270非灰。fresh NightPlantsBR54 双窗 42/0。 |
| 音频 / RNG 面（本轮） | **无新增 FAIL，有限 PASS** | Round36–38 生产 diff 无 Audio/PlayCue/RNG 改动；fresh `R141AudioProbe` 4:3 **67/0**、`AudioRngR45Probe` **33/0**；R164/puff 等 CueLog 正常。不等于人耳/全行为音频重新认证。 |

## 1. 本轮 fresh 实跑（全部本席启动；隔离 APPDATA/临时目录）

| 检查 | 实测结果 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| 主仓 git | `HEAD=4d668ac…`；开工/结束除本报告外 clean | 本会话 |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0，0 errors（既有 warning） | `work/r17mech/build.log` |
| Core 全量（--no-build） | exit0，**1881 passed / 0 failed / 0 skipped** | `work/r17mech/core.log` |
| 官方 R164BurnReview5Probe 800×600 / 1280×720 -Wide | **88/0、88/0**，exit0 | `runs/r17m_r164_43/run.log`、`runs/r17m_r164_169/run.log` |
| 官方 R141FogProbe 双窗 | **67/0、67/0**，exit0 | `runs/r17m_fog_43/run.log`、`runs/r17m_fog_169/run.log` |
| 官方 PuffFumeR60Probe 双窗 | **49/0、49/0**，exit0 | `runs/r17m_puff_43/run.log`、`runs/r17m_puff_169/run.log` |
| 官方 NightPlantsBR54Probe 双窗 | **42/0、42/0**，exit0 | `runs/r17m_night_43/run.log`、`runs/r17m_night_169/run.log` |
| 官方 R131 / R134（4:3） | **103/0 / 101/0**，exit0 | `runs/r17m_r131/run.log`、`runs/r17m_r134/run.log` |
| 官方 R141Audio / AudioRngR45（4:3） | **67/0 / 33/0**，exit0 | `runs/r17m_audio141/run.log`、`runs/r17m_audiorng45/run.log` |
| 独立 `R17MechanismAuditProbe` 800×600 | **13 PASS / 4 FAIL**，exit1；FAIL=K2,K3,C2,C4，全部是两条根因 | `runs/r17m_ind43d/run.log`（`R17MECH SUMMARY … pass=13 fail=4`） |
| 独立 `R17MechanismAuditProbe` 1280×720 -Wide | **13 PASS / 4 FAIL**，exit1；逐条同值 | `runs/r17m_ind169d/run.log` |
| work-only 探针构建 | exit0，0 errors | `work/r17mech/probe-build.log`；`work/r17mech/repo/src/Dev/R17MechanismAuditProbe.cs/.tscn`；runner `work/r17mech/r17-runner.ps1` |

**独立探针设计/新方法**：不是照抄 R164 行号；全新 work-only `R17MechanismAuditProbe` 同一进程顺序跑五组真窗：ExplosionFx 直调+1-5 真 conveyor 碰撞；4-1 真 Fog 三节点（Planting/Fog/HUD）+ 真 P-26 `lantern_shine` + PlantPreviewLayer；1-3 running mower × dying lead Dancer 的 snapshot.IsDancer/Puff/cloud；2-7 真 Puff 弹丸过期时逐 tick 记录 crossfade tick/active trail 归零 tick；以及直接零粒子 ParticleEffectState 50 步。双窗完整各跑 17 条，结果除两条源层序根因外逐条相同。

## 2. 证据边界 / 未宣称

- 未运行原版 exe、未新反编译；`[S]` 用本地 PvZ-Portable 源码（GOTY 口径）与已解码 EN 资产数据。
- 未审计全 50 关/全角色/全音频矩阵；本轮为 Round36–38 的点修复复核 + 针对性新角度。R131/R134 仅 4:3；R164/R141Fog/PuffFume/NightPlants/独立探针为双窗。HD、zh、1920×1080、全屏、高倍速长跑未由本席重跑。
- 独立 Puff 真运行时样本在 crossfade 时 `liveBefore=2`，因此 E3 50 tick 是“有 2 个活粒子”的路径；零活粒子的 50 tick 由 E4 纯状态直证 + 官方 PuffFume 双窗 49/0 覆盖。未把人耳/波形当结论。
- 未把作者新加的测试/修订当独立结论；NightPlants/ PuffFume 的期望改正已回源码核（见 §0），没有发现把真实差异写成“原版如此”的放宽。

## 3. 最小复现（只读）

1. `D:/all/项目/DSH工作区/work/r17mech/repo` = `git archive 4d668ac` + 主仓 `.godot`/`assets_local/generated` 复制；新增 `src/Dev/R17MechanismAuditProbe.cs/.tscn`（不在主仓）。
2. 运行：`pwsh -File work/r17mech/r17-runner.ps1 -Tag r17m_ind43d -Locale en -Resolution 800x600 -Scene res://src/Dev/R17MechanismAuditProbe.tscn -TimeoutSec 300 -NoBuild -Project D:\all\项目\DSH工作区\work\r17mech\repo`；wide 将 -Resolution 1280x720 -Wide、tag r17m_ind169d。runner 隔离 APPDATA/LOCALAPPDATA/TEMP/PVZ_PROFILE_PATH；探针 `Engine.TimeScale=0`、seed 20261213、手工 `rt.Step()`。
3. `runs/r17m_ind43d/run.log`（双窗同原文）：
   - `R17MECH FAIL K2 … PCZ400000=591 PCZ500001=591 fog=593 source Plant.cpp:419 is RENDER_LAYER_FOG+1`
   - `R17MECH FAIL C4 … lanternEff=591 fogEff=593 lanternRel=591 relFlag=False PCZ500001=591`
   - `R17MECH FAIL K3 … port preview=592 top=591`；`R17MECH FAIL C2 … preview=z=592 eff=592 rel=True parent=LevelScene idx=4 …`
   - 同 log 正面对照：`PASS B1/B2 … z=591 eff=591 rel=False … HighestBoard590`；`PASS D2 … body=z213 eff218 puff=z215 eff220 cloud=z214 eff219`；`PASS E3 … crossAt=1117 finishAt=1167 delta=50`；`PASS E4 directSteps=50`。
4. 官方 fresh 日志见 §1 表；`r17m_r164_43/169` 中可见 `R16-V02 … topEff=591 previewEff=592 fogEff=593`、`R16-D01 … Powie rel591 eff591 asRelative=False`、`R16-M02 … puffRel=215 puffEff=220 cloudRel=214 cloudEff=219 ordinaryPuff=212 ordinaryCloud=211`。

## 4. 判定与修向（只建议，未实施）

**整体 FAIL。** 不能以 Round36–38 的官方绿表签 PASS：绿表锁的是 `CursorPreview592`/`TopParticle591` 这组不自洽的压缩值，并让 `500001 -> 591` 把源 FOG+1 锁进 Fog 下方（R164 的 `ParticleCanvasZ(500001)==591` 断言现在本身就在锁错值）。修向优先级：

1. **P0（R17-M01）**：将 `RENDER_LAYER_FOG+1`（至少 Plantern 的 500001 发射器）映射到 Fog 之上的独立层，保持 TOP(400000) < FOG(500000) < FOG+1(500001) < UI_TOP；相应顺移 TopUi/HUD 及派生 UI 常量，更新锁 590/591/… 的探针；给真 4-1 P-26 `lantern_shine` 补 `eff > FogLayer` 断言。
2. **P1（R17-M02）**：不要把 CursorPreview 设为 TOP+1。源版 GameObject 默认即 TOP(400000)，和 TOP 粒子同层由对象地址 tie-break；至少恢复前一轮已接受的 591 同槽 + preview 层先于 EntityRoot 的树序（不要顺带破坏 R16-V02 的 Fog 严格大于 TOP）。若要更忠实，需单独记录同层 tie 的确定性规则并在探针里解释。
3. 两项修完后需重跑独立 probe 双窗、R164/R141Fog/R131/R134 对应探针 + Core；其余已关闭项（Powie TOP、Dancer puff、FadeOut、chill/Doom 旧期望）本轮实测无新 FAIL。
