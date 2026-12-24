# W4 独立验证 #16 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十六轮，成员 `w4-review16-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=dc5efa5540de4d6255f507e2359269d17f19adc0`（Round34：修第15轮 TOP粒子591 / Intro前景 / house z / M03 effect slot），开工 `git status --porcelain` 为空。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW16_VISUAL_R141.md`。work-only 探针副本、runner、截图与日志只在 `D:/all/项目/DSH工作区/work/r16vis/`、`runs/r16*`（及 `appdata/r16vis_*` 等）。收尾时主仓另有同轮 DATA/MECHANISM 两席的 untracked 报告（非本席所写）。
> 记号：`[S]`=`work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（en、HD off、默认 seed=20261213、800×600 与 1280×720 -Wide(visible 1066×600) 双窗）；`[D]`=读本仓源码/数据静态核对；`[W]`=仅在 work-only HEAD 副本 `work/r16vis/repo` 新增的独立探针（git archive HEAD + 复制 assets_local/.godot，未进主仓）。未跑原版 exe，未新反编译。

## 0. 结论（先给 lead）

**视觉 / 坐标 / 宽屏（本席本轮已跑范围）：FAIL。** Round34 指定的 R15-V01（TOP 粒子/种植/拖尾 591）、R15-V02（house winner/door）、Intro10 overlay 前景抬升、M03 effect z，本席用 fresh 双窗独立探针全部复核成立（`R16VisualAuditProbe` 双窗 23 PASS / 2 FAIL，`R16IntroVisualProbe` 双窗 7/0）；R164/R131/R134/R127/R159/R141Fog/R156/R124/R139 双窗全绿。**但还有 2 个图层 FAIL，必须打回：**

1. **R16-V01 [FAIL；R15-V01 同类漏点] Wall-nut Bowling `EXPLODE_O_NUT` 的 Powie 仍绕过 `Actor.ParticleCanvasZ`，实测 rel45/eff50。** `src/Presentation/Actors/ExplosionFx.cs:22` `PowieZIndex=45`，`:27/:32` 直接 `new ParticleEffectNode { ZIndex = zIndex }`（`ZAsRelative` 默认 true，无 `ParticleCanvasZ`）。唯一调用 `src/Level/LevelRuntime.Modes.cs:453-456 ExplosionFx.SpawnPowie(fxLayer, ...)`，`fxLayer=_entityLayer`（`LevelRuntime.cs:129`、`LevelScene.cs:1205`），在 `_entityRoot` z5 下 → **eff50**。`[S]` 源 `Plant.cpp:2406-2416` 的 `SEED_EXPLODE_O_NUT` 分支 `:2413 AddPvzpParticle(aPosX,aPosY,RENDER_LAYER_TOP,PARTICLE_POWIE)`（400000）。`[P]` 真窗 1-5：真实 conveyor `AddCard("EXPLODE_O_NUT")`→`SelectBattleCard`→`TryPlantSelected(1,2)` 的 Explosive 坚果，spawn Z_01@nut.X+55 后 14 tick 即出真实 `ParticleEffect_powie` 节点：**parent=EntityLayer, rel=45, eff=50, ZAsRelative=true**；同场 row2 植物 eff=205、HighestBoardZ=590。双窗逐值相同。静态同证：`Actor.ParticleCanvasZ(45)==591`，但 `ExplosionFx.PowieZIndex==45`，即 Round34 的「44/45 legacy sentinel → 591」只在走过 `ParticleCanvasZ` 的路径有效，此路径没走。影响：1-5 传送带实际可拿到的 Explode-o-nut 的爆炸 Powie 被 row1+ 一切盖住（同 R15-V01 原先的 Powie 症状，只是另一个 emitter 入口）。修向：`SpawnPowie` 用 `Actor.ParticleCanvasZ(zIndex)` 并给顶节点 `ZAsRelative=false`（或直接 root 591），不要保留字面 45；本轮 `git grep` 未发现任何 test/probe 锁 `ExplosionFx` 旧 45。
2. **R16-V02 [FAIL；Round34 新引入] TopParticle 591 与 Fog/Storm 591 同值，而 EntityRoot 是 FogLayer 之后的兄弟 → 等 z 按 Godot 树序后绘，TOP 粒子实际画在雾/风暴之上；源 TOP 400000 < FOG 500000 正好相反。** `[D]` `LevelLayerZ.cs:54,62-63`：`Fog=CursorPreview=TopParticle=591`、`TopParticleLocal=586`；`LevelScene.cs:659-665` 先 Add `PlantPreviewLayer`、`FogLayer`、`StormLayer`，`:671-677` 才 Add `_entityRoot`；TOP 层是 EntityRoot 子节点（`LevelScene.cs:797-823`）。`[S]` `ConstEnums.h:989-990` TOP=400000<FOG=500000；`Board.cpp:6355-6358` 雾 render item = `MakeRenderOrder(RENDER_LAYER_FOG,0,0)`，与全部 render item 同表 `std::sort`（`:6365`），`:6548-6550 RENDER_ITEM_FOG→DrawFog`，即源版雾/风暴在 TOP 之后绘制。`[P]` 真窗 4-1：`StageHasFog=True`、`FogLayer` visible `rel591/eff591`（root index=5），`_entityRoot` root index=8 → EntityRoot 子树 591 项后绘；真实 `TryPlant(slot0, col6,row0)`（`FogOpacityAt(6,0)=200`）→ `PlantingParticles` 8 个 dirt item，层 eff591。截图中该向日葵本体被雾洗白，而其**种植土粒却在厚雾上清晰/未洗白**——这就是 TOP 画在 FOG 上的直接视觉证据（`runs/r16vis_audit43/r16vis_audit43_b_fog_with_dirt.png`，局部 `work/r16vis/crop_fog_dirt.png`）。同一 591 tie 还影响 `_stormLayer`（`LevelScene.Stormy.cs:47 ZIndex=LevelLayerZ.Fog`；4-10 雷闪黑罩/雨会被 TOP 粒子上穿）及 root `_sodRollLayer/_sodParticles`（`:858-869`，index 10/11，源 sod 400000/400001 也低于 FOG 500000）。R15 之前 TOP 层是旧 45/64（虽然低于全板但正确地低于雾）；Round34 把它抬到 591 与雾共槽后，跨层由「低」变成「高于雾」，属本轮新反转。修向：必须重新给出真正满足 `TOP < FOG/STORM < UI` 的不同槽（或保证 Fog/Storm 一定在全部 TOP 子项之后绘制，不能与 EntityRoot 内 TOP 子项共值+早兄弟）；更新 R120 等把 HighestBoardZ 当「board 最大」的探针。**注意：CursorPreview（TOP−1）与 TopParticle 同 591 本身尚与源序一致，因为 preview 层在 EntityRoot 之前；错的只有 Fog/Storm 和其后加的 sod 层。**

**另有 3 项「探针/测试更新缺口」，不是产品新回归，但官方矩阵已不是全绿（必须随修一起更新）：**
- **R120ProgressZProbe 双窗 47 pass / 3 FAIL**（Round34 前 4:3 为 50/0）：3 条全部是 `BoardMaxObserved` 把 `_entityRoot` 子树里新增的 `PlantingParticles` eff591 当 board 内节点，断言 `boardMax<=HighestBoardZ(590)`；TOP 层按 Round34 设计本应高于 HighestBoardZ，故是 probe 口径过时（`src/Dev/R120ProgressZProbe.cs:116-131,391-395,531-534,591-594`）。16:9 的 locale/wide/hd/RNG 其余 47 条通过，这也补了第15轮 R120 16:9 未验证项。
- **R107CraterHouseProbe `--case=crater` 双窗 5/1**：唯一 FAIL `all 6 crater row layers ...` 的 `rowOrder` 仍用旧 stride10 公式 `l.ZIndex == i*10-2`（`R107CraterHouseProbe.cs:201-205`），实际是 `CraterLayer_0@-6, _1@94, _2@194, _3@294, _4@394, _5@494` = `RowBandZ.Crater(r)=r*100-6`（Round30 设计值），与 Round34 无关，属第31轮漏迁的旧探针。
- **R107CraterHouseProbe `--case=house` 4:3 21/0 绿；16:9 20/1**：唯一 FAIL 是 wide 分支旧断言 `Math.Abs(actor.State.Y - 240f) < 0.01f`（`:309-312`），实际 wide 在 t=0 是 visible、State.Y=250、Z=210。Round34 只改 `ZIndex`（已绿），没改 State.Y；该 `240` 期望自 r107 提交未变且与当前/当时 `BoardGeometry` 的 day row2 250 不一致，属旧 probe 的 wide 分支陈旧期望，不是本轮 z 回归（4:3 同一断言及新值 205 都过）。

## 1. Fresh 基线（HEAD dc5efa5，本席实跑）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| HEAD / 开工状态 | `dc5efa5540de…`；`git status --porcelain` 0 字节 | `work/r16vis/head.txt`、`status-before.txt` |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，**0 errors / 76 warnings** | `work/r16vis/build.log`、`build-exit.txt` |
| Core `dotnet test tests\PVZGodotZP.Core.Tests\… --no-build` | exit0，**1878 passed / 0 failed / 0 skipped** | `work/r16vis/core.log` |
| CoordinateGate / LevelIdGate | exit0，**PASS 190 files** / **PASS 171 files** | `work/r16vis/coordinate.log`、`levelid.log` |
| `CapabilityReport -- --check` | exit0，capability report is current | `work/r16vis/capability.log` |
| 隔离 `--headless -- --validate-data` | exit0：levels=50 plants=49 zombies=33 waveTable=50 actors=82 … cards=50 crossIssues=0 | `work/r16vis/validate-data.log` |
| 1-1 `--selftest --mute`（隔离） | exit0：**passes=239 failures=0** | `work/r16vis/selftest-11.log` |
| Intro10Scene `--selftest`（隔离） | exit1：**passes=31 failures=1**，唯一 FAIL = 旧 `live pea ground shadows … projectiles=0 shadowItems=0`（与 RL15 同一条） | `work/r16vis/selftest-intro10.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0：**pass=30 fail=0** | `work/r16vis/save-golden.log` |

脚本 `work/r16vis/baseline.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP；PVZ_EN_DIR/PVZ_CN_DIR 指原版目录）。本轮没有把该旧 Intro10 selftest 红当新回归，也没把它当 PASS。

## 2. Round34 指定修复 — 独立真窗复核（本席 [W]/[P]）

`work/r16vis/repo` 是 HEAD 的 git-archive + assets_local/.godot；新增 `src/Dev/R16VisualAuditProbe.cs/.tscn` 与 `R16IntroVisualProbe.cs/.tscn`（只在 work 副本）。`dotnet build` 0 err（`work/r16vis/probe-build.log`）；`work/r16vis/probe-runner.ps1`（同官方 runner，project 指 work 副本）。结果：

| 探针 / tag | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| `R16VisualAuditProbe` `r16vis_audit43` / `_audit169` | **23 PASS / 2 FAIL** | **23 PASS / 2 FAIL** |
| `R16IntroVisualProbe` `r16vis_intro43` / `_intro169` | **7 PASS / 0 FAIL** | **7 PASS / 0 FAIL** |

两条 FAIL 在双窗逐条同值 = 上文 R16-V01 的 D2 与 R16-V02 的 B3。其余全 PASS（含 5 个截图 capture 计入 PASS）。

### 2.1 R15-V01 TOP 层（PASS，真窗双窗）
- `[P]` 1-1 真实节点：`PlantingParticles`/`PoolPlantingParticles`/`ProjectileTrailParticles` 均 parent=`_entityRoot`、rel=586、**eff=591**；`preview` rel591、`hud` rel592；root `_sodRollLayer`/`_sodParticles` rel591（root index 10/11 > entityRoot index 8）。
- `[P]` `Actor.ParticleCanvasZ(400000)=591`, `(500001)=591`, `(44)=591`, `(45)=591`; `IsTopCanvasParticleZ` true；行内 `ParticleCanvasZ(210)=210`,`(70)=70`,`(0)=0`,`(-3)=-3` 且不标 top。
- `[P]` 真实 `TryPlant(0,2,2)` → `PlantingParticles.RenderItems.Count=8`，层 eff591；截图 `runs/r16vis_audit43/r16vis_audit43_a_planting_top.png`。
- `[P]` 真实 P_03 CherryBomb（1-1 row2，`P_01@100` 对照，`P_03@420`）：guard100 得真实 `ParticleEffect_powie_*` 节点 **rel591 / eff591 / ZAsRelative=false**，对照 P_01 eff205，`591>HighestBoardZ590` 且 `<TopUi592`；双窗同。截图 `…_a_powie_top.png`。

### 2.2 R15-V02 house winner / door（PASS，真窗双窗）
- `[P]` `_houseDoorTopLayer` rel=299 (RowBandZ.Grave(3)+2)、eff=304，> row2 highest eff290、> row3 grave302、< row3 plant305（不是旧29/34）。
- `[P]` `SpawnHouseEntryZombieForTest(-99,2)` → Step+UpdateHouseEntryZombie 到 ticks=1610：actor visible、state.Row=2、rel=205 (HouseEntryZombieSlot)、**eff=210**，> row2 plant eff205、< ordinary row2 body eff215（不是旧21/26）。截图 `…_a_house_visible.png`。
- R164 官方 probe 的 Scene M（含同一组断言、Cherry Powie、door/house）双窗 **85/0**，与本席独立探针一致。

### 2.3 Intro10 overlay 前景（PASS，真窗双窗；本席独立读真实节点，不依赖产品 selftest 断言）
- `[W]` `R16IntroVisualProbe` 实例化真实 `Intro10Scene.tscn`（非 selftest 模式、Windows 真窗、Engine.TimeScale=0 后手工 `StepCutsceneTick` 到 600 tick/timeMs=6000，boardLoaded=true），读真实 `_cutsceneOverlay` 子节点：**LogoDarken591 / PvZLogo601 / SodRoll621 / Flash701 / Fade711**（即原 90/100/120/200/210 全 +501，min=591，5 个，相对序保持）；`StreetZombie0..4` 仍 z10 未抬（位置在 x≥1120 的场外，与 800/933 可见 diorama 不重叠，本案不计 FAIL，仅记录）。
- `[P]` 同刻 12 个 diorama actor 的最大 eff=515；`_projectileLayer` rel550/eff555（>515，<591）；overlay root index2 > entityRoot index1（等 z 时后绘→在 diorama 上）。`Intro10Scene` 自跑 `--selftest` 的 `projectileEffZ=555 maxShooterActorEffZ=305 maxActorEffZ=515 overlayForegroundMinZ=591 foregroundCount=5` 与本席实测一致（唯一旧 FAIL 见 §1）。
- 截图：`runs/r16vis_intro43/r16vis_intro43_intro10_t6000.png`、`runs/r16vis_intro169/r16vis_intro169_intro10_t6000.png`。

### 2.4 M03 effect z（PASS，代表动态 + 静态 diff）
- `[P]` 3-3 真实普通 Z_01 入池：`rt.SplashEffects` 新项 **z=211** (`RowBandZ.ZombieLimb(2)`，旧 270)，`SplashLastZIndex=211`；真实 `Splash_1` ReanimPlayer **rel211/eff216**，< hit245 / projectile250 / mower260。
- `[P]` 同场真实 Z_12 Snorkel 走到 `SnorkelPhase=IntoPool`：新 splash **z=211**（非 270）。双窗逐值相同。
- `[D]` 其余 M03 还原与 `git diff 70b50c8..HEAD` 一致：`ActorRenderOrderRules.ZombieEffectZ`（Dancer body13+1=14 / 普通 10+1=11）、Dolphin/Snorkel/TangleKelp/Walker/Pogo/Digger/Spike/Zamboni/mind-control 的 +1、冰陷阱释放与 Zamboni attached offset0、`LevelRuntime.Mowers`/`LevelRuntime.IceTrap`。本席**没有**逐个真窗触发这些其余种类，不能把它们记已动态 PASS；仅普通看门 + Snorkel 两条动态已复现正确。

## 3. R16-V01 证据（ExplosionFx Powie rel45/eff50）

- `[D]` `src/Presentation/Actors/ExplosionFx.cs:22,27,32`：`PowieZIndex=45`；`SpawnPowie(..., int zIndex=PowieZIndex)`；`new ParticleEffectNode { Name="ParticleEffect_powie", ZIndex=zIndex }`，**未设 ZAsRelative=false，未调用 Actor.ParticleCanvasZ**。
- `[D]` `src/Level/LevelRuntime.Modes.cs:453-456` 是唯一调用；`fxLayer=_host._entityLayerForFx`（`LevelRuntime.cs:129` 构造传入 `LevelScene.cs:1205` 的 `_entityLayer`，`_entityLayer` 是 `_entityRoot`(z5) 子节点）。→ CanvasItem 有效 z = 5+45 = 50。
- `[S]` `Plant.cpp:2406-2413`：`SEED_EXPLODE_O_NUT` → `KillAllZombiesInRadius` → `AddPvzpParticle(aPosX,aPosY,RENDER_LAYER_TOP,PARTICLE_POWIE)`；`ConstEnums.h:989 RENDER_LAYER_TOP=400000`（高于所有 row 项；行5最高 307000+50000+…）。
- `[P]` `runs/r16vis_audit43/run.log`、`runs/r16vis_audit169/run.log` **FAIL D2** 原文（双窗同）：`… ExplosionFx powie=rel=45 eff=50 guard=14 parent=EntityLayer asRel=True PowieZIndex=45 PCZ45=591`；`… row2PlantEff=205 …`。截图 `runs/r16vis_audit43/r16vis_audit43_d_bowling_powie_stale45.png`。
- 最小复现：1-5 Battle（en seed20261213）→ `_conveyor.AddCard("EXPLODE_O_NUT")` → `SelectBattleCard(idx)` → `TryPlantSelected(1,2)`（真实 Explosive 坚果）→ 在 nut.X+55,row2 spawn Z_01 → Step 14 次 → 真节点 `ParticleEffect_powie`。
- 影响：1-5 传送带实际可掉 EXPLODE_O_NUT。Powie 在 eff50，低于 row1 植物105/row1 僵尸115…，被 rows1..5 全部盖住；与 Round34 已修的 planting/powie（591）不是同一 emitter 路径，是 R15-V01 的剩余漏网。建议修法：`SpawnPowie` 的节点用 `Actor.ParticleCanvasZ(zIndex)`（zIndex 仍 45→591）并 `ZAsRelative = !Actor.IsTopCanvasParticleZ(zIndex)`；或让该 helper 直接在 root/顶端 z591+ZAsRelative=false。

## 4. R16-V02 证据（TOP 591 与 FOG 591 的等值树序反转）

| 项 | [S] 源 | [D] 端口 | [P] 真窗 4-1 |
| --- | --- | --- | --- |
| TOP 粒子 | RENDER_LAYER_TOP=400000（ConstEnums.h:989） | TopParticleLocal586 under EntityRoot5→**591**（planting 3 层；Powie ZAsRelative=false 也 591） | planting eff591，8 dirt items |
| 雾 | `MakeRenderOrder(RENDER_LAYER_FOG,0,0)`=500000，同一 render list sort（Board.cpp:6355-6358,6365）→ 后绘；6548→DrawFog | `LevelLayerZ.Fog=CursorPreview=591`；`FogLayer` root index=5，AddChild 在 EntityRoot(root index=8) 之前（LevelScene.cs:659-677） | StageHasFog=true, Fog visible rel591/eff591 |
| 结果 | 源 TOP<FOG、雾应盖在 TOP 粒子上 | 等 eff591，Godot 树序后绘=EntityRoot 子树（后）上于 FogLayer（先）→ **TOP 画在雾上** | 4-1 `FogOpacityAt(6,0)=200`，向日葵本体被雾洗白而它的种植土粒在雾上清晰（截图） |

- 根因：`LevelLayerZ.cs:54,62` `Fog=CursorPreview`、`TopParticle=CursorPreview` 把三者压成同一整数 591；r141 的 fog 设计原本用「Fog 是 PlantPreviewLayer 的 later sibling」表达 FOG>preview 的 tie，但 Round34 新加的 TOP 子节点都在 `_entityRoot` 里，而 `_entityRoot` 又是 FogLayer 的 later sibling，等 z 时反而 TOP 后绘。
- 同族：`_stormLayer`（`LevelScene.Stormy.cs:47`，4-10 雷闪黑罩/雨）和 root `_sodRollLayer/_sodParticles`（`LevelScene.cs:858-869`，root index10/11）都在 591；源 sod reanim/particle 400000/400001 也低于 FOG。4-10 雷闪时 TOP 粒子会压在黑闪上。
- `[P]` 实测原文（`runs/r16vis_audit43/run.log`，双窗同）：`B 4-1 fog=rel=591 eff=591 visible=True fogIdx=5 entityRootIdx=8 planting=rel=586 eff=591 StageHasFog=True`；`B plant slot=0 col=6 row=0 fogOpacity=200 items=8`；`FAIL B3 … fogIdx=5 entityRootIdx=8 topAfterFog=True fogVisible=True source=[ConstEnums.h:989-990]`。
- 视觉佐证：`runs/r16vis_audit43/r16vis_audit43_b_fog_with_dirt.png`（全窗，800×600）与 `work/r16vis/crop_fog_dirt.png`（局部4×放大：向日葵被雾罩、其根部的 PNG dirt 仍深棕清晰在雾上）。另双窗16:9同值（`r16vis_audit169/run.log`）。
- 建议修法（不改本席）：把 `TopParticle` 与 `Fog/Storm` 分到严格不同的槽（源序 TOP<FOG<UI），或在不改 z 的前提下强制 Fog/Storm 在全部 EntityRoot TOP 子项之后绘制（如后置的合法绘制层）。同时修 `LevelLayerZ` 注释、R120 boardMax 口径和其它锁 591 的 probe；不要简单把 TOP 又降回 590 以下（那会重引 R15-V01）。

## 5. 官方 probe 回归矩阵（fresh 双窗；主仓 HEAD，官方 runner；R107house/R120 用 work/r13vis/r13vis-runner.ps1 带 Extra）

| Probe / 参数 | 800×600 | 1280×720 -Wide | 备注 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **85 / 0** | **85 / 0** | exit0（含 Round34 Scene M） |
| R131HitFxLayerProbe | **103 / 0** | **103 / 0** | exit0 |
| R134ProjectileRowLayerProbe | **101 / 0** | **101 / 0** | exit0 |
| R107CraterHouseProbe（默认 case=crater） | 5 / 1 | 5 / 1 | 唯一 FAIL rowOrder=旧 i*10-2（探针陈旧，非产品） |
| R107CraterHouseProbe `--case=house` | **21 / 0** | 20 / 1 | 4:3 全绿；16:9 仅旧 State.Y==240/PASS→250（探针 wide 旧期望，非 z） |
| R120ProgressZProbe（expect en/wide/hd） | 47 / 3 | 47 / 3 | 3 条=boardMax 含新增 PlantingParticles591（探针陈旧，非产品） |
| R127ThreepeaterPreviewEdgeProbe | **189 / 0** | **189 / 0** | RL15 的 16:9 188/1 瞬时差未复现 |
| R159World4Level410Probe | **61 / 0** | **61 / 0** | exit0 |
| R141FogProbe | **67 / 0** | **67 / 0** | exit0 |
| R156BowlingLayerProbe | **33 / 0** | **33 / 0** | zs=55,155,255,355,455 |
| R124SquashLayerProbe | **58 / 0** | **58 / 0** | exit0 |
| R139HealthOverlayProbe | **160 / 0** | **160 / 0** | exit0 |
| R60LayersProbe | **54 / 0** | **54 / 0** | exit0；R60LAYERS checks=54 failed=0 |

- 逐 run 日志：`runs/r16vis_164_{43,169}/run.log`、`r16vis_131_*`、`r16vis_134_*`、`r16vis_107_*`、`r16vis_107house_*`、`r16vis_120_*`、`r16vis_127_*`、`r16vis_159_*`、`r16vis_fog_*`、`r16vis_156_*`、`r16vis_124_*`、`r16vis_139_*`。汇总 `work/r16vis/matrixA-results.txt`（MATRIX_A_DONE）、`matrixD-results.txt`（MATRIX_D_DONE）。
- R164/R131/R134/R107 用 `work/r142-chooser-rerun.ps1`（en、-NoBuild、双窗）；R120 的 `--expect-locale=en --expect-wide=false|true --expect-hd=false` 与 R107house 的 `--case=house` 经 `work/r13vis/r13vis-runner.ps1 -Extra`（否则 R120 默认 zh-Hans/wide 期望会假红）。
- R120/R107 失败原文都可在对应 run.log「FAIL」行；三席可独立复核：`runs/r16vis_120_43/run.log` 三条 boardMax=591 node=PlantingParticles；“R107 FAIL all 6 crater … CraterLayer_0@-6/…_5@494”；“R107 FAIL 16:9 t=0 actor … state=(2,250.0) actorZ=210”。

## 6. 未验 / 限制（不记 PASS）

- 本席未跑音频/数据/机制专项，也未重跑 RL14 的 R129 多 seed、HD on、中文、全屏、1920×1080、高倍速长跑、完整 2-8/2-9/2-10 Dancer 波。
- 收敛后确认 R60LayersProbe 双窗 54/0（已回填上表）；RL15 报告里其余已绿 probe（R151/R153/R155/R160/R161/R162/R163/R142/R116/R118/GraveRise65/R122 等）本轮未再跑，不宣称本轮 fresh PASS。
- R16-V01 动态只跑了 1-5 EXPLODE_O_NUT 这一个真实 ExplosionFx 路径；其唯一调用点已在源码确认。R16-V02 只真窗测了 4-1 Fog 层（StormLayer 4-10 与 sod 层同族结论来自代码读，未另真窗）。
- M03：动态只测 3-3 普通 walker 入池 + Snorkel 入池两条（都 211）；Digger/Pogo/Dolphin/TangleKelp/Zamboni/催眠/冰陷阱释放等 +1 转换仅静态 diff 对过，未逐条动态；Dancer 的 DancerArm+1=214 分支只由 `ZombieEffectZ` 源码/数据确认（未单独触发）。
- house 只验到 t=1610 的节点 z（以及 R107 house 4:3 其他检查）；未做到 11000ms 全像素对比。Intro10 只验 6000ms 的 z/截图（及产品 selftest 31/1 旧红）。
- 无原版 exe、无新反编译；[S] 为本地 PvZ-Portable。所有严格层序结论基于源 RenderLayer 数序 + 端口有效 ZIndex + Godot 等 z 树序；不依赖同 z 的像素 alpha。

## 7. 判定

**视觉 / 坐标 / 宽屏（本席已跑范围）：FAIL。** Round34 的 R15-V01/V02、Intro10 overlay、M03 effect z 修复正面成立（独立双窗 23/2+7/0，双窗一致；R164/R131/R134/R127/R159/R141Fog/R156/R124/R139 双窗绿）。但 **R16-V01**（ExplosionFx Powie 仍 rel45/eff50，1-5 Explode-o-nut 真窗再现）是 R15-V01 的漏网 emitter；**R16-V02**（TopParticle 591=Fog/Storm 591 而 EntityRoot 是 FogLayer 之后兄弟 → TOP 画在雾上，源 TOP400000<FOG500000）是 Round34 新引入的跨层反转（4-1 真窗有种植土粒在厚雾上清晰的截图）。此外 R120 双窗 47/3、R107 crater 5/1、R107 house 16:9 20/1 说明官方 probe 矩阵并未随 Round34 更新到全绿（这些具体是旧断言/口径，不是新玩法回归，但不能签「全绿」）。请 lead 合并三席后打回：至少修 R16-V01、R16-V02 并更新 R120/R107（及任何锁 591/boardMax 的 probe），再重跑三位独立验证。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 主仓：`HEAD=dc5efa5540de4d6255f507e2359269d17f19adc0`；本席唯一新增 `D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW16_VISUAL_R141.md`；未 commit、未改 production/test。
- 基线：`work/r16vis/{head,status-before,build.log,core.log,coordinate.log,levelid.log,capability.log,validate-data.log,selftest-11.log,selftest-intro10.log,save-golden.log,build-exit.txt}`；脚本 `work/r16vis/baseline.ps1`。
- 官方矩阵：`work/r16vis/matrixA.ps1`、`matrixD.ps1`、`matrixA-results.txt`、`matrixD-results.txt`、`work/r16vis/out/*.txt`；逐 run `runs/r16vis_*/run.log`。
- 独立探针：`work/r16vis/repo/src/Dev/R16VisualAuditProbe.cs`、`.tscn`；`R16IntroVisualProbe.cs`、`.tscn`（只 work-only）；`work/r16vis/probe-runner.ps1`；`probe-build.log`；`runs/r16vis_audit43/run.log`、`runs/r16vis_audit169/run.log`（各 23/2）、`runs/r16vis_intro43/run.log`、`runs/r16vis_intro169/run.log`（各 7/0）。
- 截图：`runs/r16vis_audit43/r16vis_audit43_{a_planting_top,a_powie_top,a_house_visible,b_fog_with_dirt,d_bowling_powie_stale45}.png` 与 `runs/r16vis_audit169/…` 同名；`runs/r16vis_intro43/r16vis_intro43_intro10_t6000.png`、`runs/r16vis_intro169/…`；局部放大 `work/r16vis/crop_fog_dirt.png`。
- 源码锚点：`src/Presentation/Actors/ExplosionFx.cs:22,27,32`；`src/Level/LevelRuntime.Modes.cs:453-456`；`src/Level/LevelRuntime.cs:129`、`src/Level/LevelScene.cs:1205,659-677,734,797-823,858-869,1691-1700`；`src/Level/LevelLayerZ.cs:54,62-63`；`src/Level/LevelScene.Fog.cs:38-41`；`src/Level/LevelScene.Stormy.cs:47`；`src/Presentation/Actors/Actor.cs:821-831`；`src/Dev/R120ProgressZProbe.cs:116-131,391-395,531-534,591-594`；`src/Dev/R107CraterHouseProbe.cs:201-205,309-312`。
- [S] 锚点：`ConstEnums.h:976-994`（976-994 枚举；989 TOP、990 FOG）；`Lawn/Board.cpp:6355-6358,6365,6548-6550,7518-7548`；`Lawn/Plant.cpp:2406-2416`；`Lawn/Zombie.cpp:6914-6915,1836,1902,1957,4844,2734,2737,2738`；`Lawn/Projectile.cpp:134`。
