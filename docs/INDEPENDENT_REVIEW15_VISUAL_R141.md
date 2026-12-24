# W4 独立验证 #15 — 视觉 / 坐标 / 宽屏派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十五轮，成员 `w4-review15-visual`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=8a9dfb0`（Round30 RowBandZ stride100 重构 + Round31 旧 z 探针迁移 + Round32 旧红探针修复；`work/r15vis/head.txt`）。开工 `git status --porcelain` 为空（`work/r15vis/status-before.txt` 0 字节）；落本报告前同轮 DATA 席的 `docs/INDEPENDENT_REVIEW15_DATA_R141.md` 已出现，非本席所写。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本报告。work-only 探针副本、runner、日志只在 `D:/all/项目/DSH工作区/work/r15vis/` 与 `runs/r15*`。
> 口径：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑；`[D]`=读本仓源码/数据静态核对；`[W]`=只在 work-only HEAD 副本新增的独立探针（`work/r15vis/repo`，git archive HEAD + 复制 assets_local/.godot）。未运行原版 exe、未新反编译。

## 0. 结论（先给 lead）

**视觉 / 坐标 / 宽屏（本席已跑范围）：FAIL — 新坐实 Round30 stride100 重构的跨层迁移回归两类：`R15-V01`（RENDER_LAYER_TOP 的种植/池种植/拖尾粒子层 + 旧绝对 z 的 TOP/FOG actor 粒子全部仍用 stride-10 时代的 44/45/64）与 `R15-V02`（ZombiesWon 进屋过场仍把赢家写死 `2*10+1=21`、门罩 `29`）。两者都严格压到 row1+ 植物/僵尸/墓碑/粒子之下，与源版 `RENDER_LAYER_TOP=400000`（高于全部 6 行）相反；真窗双窗探针 13 PASS / 9 FAIL，9 FAIL 全是这两类断言，双窗逐条相同。**

1. **R15-V01 [FAIL，新；800×600 与 1280×720 完全一致] Round30 把行带 stride 从 10 扩到 100 后，仍残留旧绝对压缩 z 的 TOP 粒子层，现在连 row1 的植物都盖在它们上面。**
   - **V01a/b/c 静态层**：`src/Level/LevelScene.cs:797-823` 的 `_plantingParticleLayer`、`_poolPlantingParticleLayer`、`_projectileTrailLayer` 仍 `ZIndex=45`（`EntityRoot` 子节点，eff=50），而 `LevelLayerZ.HighestBoardZ=590`、`CursorPreview=591`。`[P]` 真 1-1 实测 `planting=rel45/eff50`, `pool=rel45/eff50`, `trail=rel45/eff50`。`[S]` `Board.cpp:2090-2095` 的 `PARTICLE_PLANTING`/`PARTICLE_PLANTING_POOL` 是 `RENDER_LAYER_TOP`，`Projectile.cpp:134` 的 `PARTICLE_PUFFSHROOM_TRAIL` 也写死 400000。当前 45 < row1 plant rel100（eff105）< row1 所有 actor；也被 row0 的 projectile50/mower60/particle70/dust75/health80+ 压住。即种在任何非 row0 格子的土粒、泳池种植水花、胆小菇孢子拖尾全部在植物/僵尸之下。
   - **V01d/e 粒子 z → 64 的全局映射**：`src/Presentation/Actors/Actor.cs:823-824` `ParticleCanvasZ(int zIndex) => zIndex >= ZOrder.UiBottom ? 64 : ...`，`Core/ZOrder.cs:11 UiBottom=100000`。64 是 Round30 之前的 CursorPreview；现在 `LevelLayerZ.CursorPreview=591`。`[P]` `ParticleCanvasZ(400000)=64`、`ParticleCanvasZ(500001)=64`；64 < `RowBandZ.Dust(0)=75` < `RowBandZ.Plant(1)=100` —— TOP（400000）和 FOG+1（500001）粒子现在落进 row0 中间，低于 row0 的 dust/health 与 row1..5 全部内容。
   - **数据里旧 45/44/500001 仍原样透传到 `ParticleCanvasZ`/`SpawnActorParticle`**（`actors.json`）：
     | 角色 | 字段 | 值 | 后果（源层 → 现落点） |
     | --- | --- | ---: | --- |
     | P_03 CHERRY_BOMB | detonationParticleZIndex | 45 | `powie`，源 `RENDER_LAYER_TOP`（Plant.cpp `PARTICLE_POWIE` 2413/4317）→ eff50；真窗实测 < 同行 P_01 eff205 |
     | P_05 POTATO_MINE | detonationParticleZIndex | 45 | 同上 powie |
     | P_09 PUFF_SHROOM / P_14 SCAREDY_SHROOM | fireParticleZIndex | 45 | `puff_shroom_muzzle`（ActorSimulation.cs:1490 直接传）→ 被 row1+ 盖住 |
     | P_11 FUME_SHROOM | cloudParticleZIndex | 45 | `fume_cloud`，源 `RENDER_LAYER_PARTICLE,row,0`（Plant.cpp:3214-3215，row2=327000）→ eff50，应在 row2 的 270 |
     | P_15 ICE_SHROOM | blastParticleZIndex | 45 | `ice_trap`，源 `RENDER_LAYER_TOP`（Plant.cpp:4367）→ 被盖 |
     | P_16 DOOM_SHROOM | detonationParticleZIndex | 45 | `doom`，源 `RENDER_LAYER_TOP`（Plant.cpp:4330）→ 被盖 |
     | P_21 JALAPENO | detonationParticleZIndex | 45 | 同上（爆炸核心粒子） |
     | P_26 PLANTERN | particleZIndex | 500001 | `lantern_shine` → `ParticleCanvasZ` 映射 64；源 FOG+1，必须高于全板 |
     | P_04 WALL_NUT / P_24 TALL_NUT | chewFeedback.particleZIndex | 44 | `wallnut_eat_small`，源 `MakeRenderOrder(PROJECTILE,row,0)`（actors.json evidence）→ 现 eff49 低于 row1+ |
   - **V01f 真窗动态复现**：1-1 Battle，row2 spawn P_01@x100（ctrl）与 P_03 CHERRY_BOMB@x420；`rt.Step()` 到 guard=100 时 CHERRY_BOMB 爆炸并自毁，找到真实 `ParticleEffect_powie` 节点：`rel=45 eff=50`，而 `ctrl=P_01 rel=200 eff=205`。`[P]` 双窗同：`powie=rel45 eff50 < ctrl eff205`。即 CherryBomb/Jalapeno/Doom/Ice/Plantern 等玩家最常看的爆炸/强光粒子现在被同排植物/僵尸盖住，不是理论问题。
   - 同根静态项（未在独立探针断言内、不计入 9 FAIL）：`LevelScene.ScaryPotter.cs:105` `_scaryPotterMalletLayer.ZIndex=55`（_entityLayer 子节点）；4-5.json `rows:5`，row1 花瓶 Grave=97、row1 plant=100 → row1..4 的花瓶全部盖住锤子；源 `Challenge.cpp:3809` hammer=REANIM at RENDER_LAYER_TOP。`LevelScene.cs:858-869` `_sodRollLayer=30/_sodParticles=31`（root 级，旧 TopUi 时代值）。
2. **R15-V02 [FAIL，新；双窗一致] ZombiesWon 进屋过场：赢家 z=21、门罩 z=29 仍是 stride-10 旧槽；row1+ 任何物体都盖在过场之上。**
   - `[S]` `Zombie.cpp:9653-9657` WalkIntoHouse 对 day/night/pool/fog：`mRenderOrder=MakeRenderOrder(RENDER_LAYER_ZOMBIE,2,0)=323000`，应高于 row2 plant `322000`（且低于 row2 其它僵尸 323004）；`Board.cpp:6342-6353` 非屋顶房门的 `RENDER_ITEM_DOOR_MASK` z=`MakeRenderOrder(RENDER_LAYER_GRAVE_STONE,3,2)=331002`，高于 row2 最高粒子 327000，也高于 row3 普通墓碑 331000。
   - `[D]` `LevelScene.cs:1698` 在 `actor.SyncVisualFrame(); actor.Position=...;` 之后 `actor.ZIndex = 2 * 10 + 1;` → 21；`LevelScene.cs:734` `_houseDoorTopLayer` `ZIndex=29`；`HouseEntryClip` 路径不变。
   - `[P]` 真 1-1 窗口：row2 spawn P_01（rel200/eff205），`rt.SpawnHouseEntryZombieForTest(-99f,2)` 走到 `HouseEntryTicks=1530`（>1500，已显示走路）：`actor=rel21/eff26`、`door=rel29/eff34`、`row2Plant=rel200/eff205`。**21 < 200**（源 323000 > 322000）；**29 < 270**（源 331002 > 327000；亦 < row3 grave297）。双窗相同（4:3 与 16:9 均 1530）。
   - `[D]` 自测本身留下矛盾：`LevelScene.SelfTests.cs:1581` 在绑定/隐藏阶段断言 `houseActor.ZIndex == RowBandZ.ZombieBody(2)`（210），但 `:1628`、`:1646` 在显示后改断言 `houseActor.ZIndex == 21`；`:1584` 仍断言门罩 29。正确的新槽存在（210），显示路径却在同一函数尾部把它覆盖回 21——三处一并通过恰说明该状态仍按旧值写死。
3. **旧探针更新不完整（与 V01/V02 同根）**：Round31 清单里 R131/R134 把 `_plantingParticleLayer/_projectileTrailLayer` 明确写为「foreign layers untouched z=45」并断言通过（`R131HitFxLayerProbe.cs:438-441`、`R134ProjectileRowLayerProbe.cs:422-424`），这恰是在产品仍用旧槽时把错的数值固化；`NightPlantsBR54Probe.cs:484`（iceTrapNode.ZIndex==45）、`PuffFumeR60Probe.cs:333`、`ScaredySporeR61Probe.cs:312`（muzzle z45）、`PlantsR24Probe.cs:307/499/829`（powie45/small44/chew44）仍断言旧压缩值。`R107CraterHouseProbe.cs:311` 仍断言 4:3 的 `actor.ZIndex==21`（与自测 1581 的 210 冲突）；本席未运行 R107（lead 要求收敛），静态推断会 FAIL（t0 210 vs 断言21）。
4. **R14-V01 的跨层修复正面成立**：官方 R164 双窗 **80/0**，R131 双窗 **103/0**；独立真窗探针 row2：ordinary rel210/eff215、Dancer body rel213/eff218、Backup rel210/eff215、plant rel200/eff205、hit rel245/eff250、projectile layer eff255、mower rel260/eff265、rising Squash rel270/eff275；Dancer head rel212/eff217 < hit250/proj255 且 > ordinary210；Squash275 > Dancer218。**R14-V01 的 head/body/arm vs hit/projectile/mower/Squash 旧反向已消失。** 但上述新 FAIL 与它独立，必须打回。
5. **Round31/32 旧红修经 fresh 双窗复核全部成立**（详情 §5）：R124 58/0、R116 74/0、R118 19/0、GraveRise64 64/0 各两窗；R134 101/0、R139 160/0、R60 54/0、AshR40 43/0、R122Approx 40/0、R122ZombieAnim 164/0、R156 33/0、PlantsR24 169/0 各两窗；R92 4:3 19/19、16:9 18/1（固定 4:3 ROI 的既有 residual）。R120 4:3 50/0；16:9 这轮由我 runner 传参失误实际跑了 wide=false（见 §7），不能当 PASS/FAIL。
6. **基线 fresh 全绿**：build 0 errors；Core **1878 passed / 0 failed / 0 skipped**；CoordinateGate PASS 190 files；LevelIdGate PASS 171 files；capability current；隔离 `--validate-data` exit0 `levels=50 … crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**。但这些基线/旧探针没有覆盖 TOP 粒子层与屋内过场的新 z 邻居。

## 1. 实跑基线（HEAD 8a9dfb0，本轮 fresh）

| 项 | 实测 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| HEAD / 开工状态 | `8a9dfb0…`；`git status --porcelain` 空（0 字节） | `work/r15vis/head.txt`、`status-before.txt` |
| `dotnet build PVZGodotZP.sln -c Debug --nologo /clp:ErrorsOnly` | exit0，0 errors | `work/r15vis/build.log` |
| Core `dotnet test tests\PVZGodotZP.Core.Tests\… --no-build` | exit0，**1878 passed / 0 failed / 0 skipped** | `work/r15vis/core.log` |
| CoordinateGate / LevelIdGate | exit0，PASS 190 files / PASS 171 files | `work/r15vis/coordinate.log`、`levelid.log` |
| capability `--check` | exit0，current | `work/r15vis/capability.log` |
| 隔离 `--validate-data`（headless） | exit0：`levels=50 plants=49 zombies=33 waveTable=50 actors=82 … crossIssues=0` | `work/r15vis/r15vis-validate-data.log` |
| 1-1 `--selftest`（headless） | exit0：`LEVEL SELFTEST done passes=239 failures=0` | `work/r15vis/r15vis-selftest.log` |
| `tools/save_golden/run-save-golden.ps1` | exit0：`GOLDEN SAVE SUMMARY pass=30 fail=0`（2-5 KNOWN-REJECT） | `work/r15vis/r15vis-save-golden.log` |

脚本 `work/r15vis/baseline-more.ps1`（隔离 APPDATA/LOCALAPPDATA/TEMP，PVZ_EN_DIR/PVZ_CN_DIR 指原版目录）。

## 2. 官方真窗（fresh 双窗）

| Tag / Probe | 800×600 | 1280×720 -Wide | 日志 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe | **80 PASS / 0 FAIL** | **80 PASS / 0 FAIL** | `runs/r15_burn43/run.log`、`runs/r15_burn169/run.log` |
| R131HitFxLayerProbe | **103 / 0** | **103 / 0** | `runs/r15_131_43/run.log`、`runs/r15_131_169/run.log` |

- 官方 runner `work/r142-chooser-rerun.ps1`，en、HD off、非 headless、非全屏；-NoBuild（主仓 build 已 fresh）。工作副本另用 `work/r15vis/probe-runner.ps1`。
- R164 Scene L（Round30 新跨层断言）双窗原文：`effective ordinaryBody=215 ordinaryHead=216 d1Body=218 backupBody=215 (rel 210) dancer2Body=218 dancerHead=217 dancerArm=219 plantOld=205 plantNew=205 projectile=255 mower=265 hit=250 squash=275 squashRaised=True squashState=ActorInstance guard=127 d2Ticks=51 layers=ProjectileLayerRow_2/ProjectileParticlesRow_2/Mower2`。

## 3. 新 FAIL：`R15-V01`（TOP 粒子层旧绝对 z）

### 3.1 [S] 源层与 [D] 端口错位

- `[S] ConstEnums.h:976-994`：`ROW_OFFSET=10000`，`PLANT302000 < ZOMBIE303000 < BOSS304000 < PROJECTILE305000 < LAWN_MOWER306000 < PARTICLE307000 < TOP400000 < FOG500000 < COIN_BANK600000 < UI_TOP700000`。row5 最高普通行项 < 400000；任何 `RENDER_LAYER_TOP` 粒子必须高于全部 6 行。
- `[D] src/Level/LevelScene.cs:793-823`：注释自己写「PARTICLE_PLANTING is RENDER_LAYER_TOP (400000): above actors/mower/projectiles and below HUD」，但代码 `ZIndex = 45`；`_poolPlantingParticleLayer=45`、`_projectileTrailLayer=45`。Round30 改了 `LevelLayerZ.HighestBoardZ=590`，却没把这些旧值改成新 TOP 槽（如 `LevelLayerZ.CursorPreview=591` 一带）。
- `[D] src/Presentation/Actors/Actor.cs:823-824`：`ParticleCanvasZ` 把源 z≥UiBottom(100000) 映射到 Literal 64；64 是 Round30 前 CursorPreview，新 CursorPreview 591。凡 `SpawnActorParticle`/`SpawnOneShotReanim` 拿到源绝对 z≥100000 的（PLANTERN 500001、World4Actors.cs:40 `ExplosionParticleZ=400000` 等）都落到 64；`<100000` 的旧压缩值 45/44 直接 clamp 原值。
- `[D] actors.json`：P_03/P_05/P_21 `detonationParticleZIndex=45`、P_09/P_14 `fireParticleZIndex=45`、P_11 `cloudParticleZIndex=45`、P_15 `blastParticleZIndex=45`、P_16 `detonationParticleZIndex=45`、P_26 `particleZIndex=500001`、P_04/P_24 chewFeedback `particleZIndex=44`、P_03/P_05 `detonationParticle=powie`。消费点：`PlantZombieActors.cs:976,987`、`NightPlantComponents.cs:324,480`、`RowAreaAttackComponent.cs:68`、`ActorSimulation.cs:1490`、`World4Actors.cs:248`、`PlantZombieActors.cs:143`。
- `[S]` 逐项源证据：`Plant.cpp:3214-3215` FUMECLOUD=`RENDER_LAYER_PARTICLE,row,0`；`:4317` POWIE、`:4330` DOOM、`:4367` ICE_TRAP 均 `RENDER_LAYER_TOP`；`:2413` Explode-o-nut POWIE 亦 TOP；`Projectile.cpp:134` PUFFSHROOM_TRAIL=400000；`actors.json` chewFeedback evidence 写 `makeRenderOrder(RENDER_LAYER_PROJECTILE,row,0)`。

### 3.2 [P] 真窗独立探针 `R15VisualAuditProbe`（work-only 副本）

- 探针：`work/r15vis/repo/src/Dev/R15VisualAuditProbe.cs/.tscn`（只在 work-only；真实 `LevelScene.tscn` 1-1、Engine.TimeScale=0、100Hz `rt.Step()` 手工驱动、Windows 非 headless、隔离 profile、seed 20261213）。前序 `r15p_43` 因 work 副本 assets_local 嵌套拷贝缺 startup_slice 导致 spawn 失败（探针环境问题，不记产品）；`r15p_43b/c` 剩余失败为探针修整抓点（mower 相对 z、Dancer 普通死亡无 arm、Powie 爆炸后 cherry 已释放不能读 z）。最终 `r15p_43d`（800×600）与 `r15p_169`（1280×720 -Wide，visible 1066×600）均 **13 PASS / 9 FAIL**，22 条 PASS/FAIL 语义逐条同（唯一 8 行文本差为 4 个截图绝对路径）。
- 最终日志：`runs/r15p_43d/run.log`、`runs/r15p_169/run.log`；摘要 `R15VIS SUMMARY … pass=13 fail=9`。
- **9 条 FAIL 原文摘录（双窗同）**：
  - `R15VIS FAIL [S-FAIL] R15V01a PlantingParticles … detail=planting=rel=45 eff=50 HighestBoardZ=590`
  - `… R15V01b PoolPlantingParticle … pool=rel=45 eff=50`
  - `… R15V01c ProjectileTrailParticles … trail=rel=45 eff=50`
  - `… R15V01d Actor.ParticleCanvasZ(400000)=64 … CursorPreview=591`
  - `… R15V01e … mapped=64 row0dust=75 row1plant=100`
  - `… R15V01f real P_03 CherryBomb Powie … powie=rel=45 eff=50 ctrl=rel=200 eff=205 guard=100 source=[Plant.cpp:2413 RENDER_LAYER_TOP]`
  - `… R15V02a house door mask … door=rel=29 eff=34 row2Particle=270 row3Grave=297`
  - `… R15V02b after t>1500 WalkIntoHouse winner … ticks=1530 actor=rel=21 eff=26 row2Plant=rel=200 eff=205`
  - `… R15V02c door mask 29 is below row1 plant100/row2 plant200/row2 highest270`
- 截图（窗口级；判据是严格数序不是像素）：`runs/r15p_43d/r15p_43d_{a_row2_dancer_layers,a2_dancer_rising_squash,b_powie_after_cherry,c_house_won_t1520}.png` 与 `runs/r15p_169/r15p_169_*` 同名 4 张。
- 最小复现（1-1 Battle row2，AI off）：`P_01@x100` + `P_03@x420` 各 `SpawnPlant`；`rt.Step()` 100 次（CherryBomb fuse 100）→ `ParticleEffect_powie` 节点存在但 `ZIndex=45`（父 EntityLayer/EntityRoot → eff50）< `P_01.ZIndex=200/eff205`。静态层读 `_plantingParticleLayer` 等 `ZIndex=45`；`Actor.ParticleCanvasZ(400000)==64`。命令：`work/r15vis/probe-runner.ps1 -Tag <新名> -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene res://src/Dev/R15VisualAuditProbe.tscn -TimeoutSec 300 -NoBuild`。

## 4. 新 FAIL：`R15-V02`（ZombiesWon 进屋过场 z）

| 对象 | 源 [S] | 端口现 [D]/[P] | 真实 rel（eff 另加 EntityRoot5） |
| --- | --- | --- | --- |
| 进屋赢家（day/night/pool/fog） | `Zombie.cpp:9653-9657` `MakeRenderOrder(RENDER_LAYER_ZOMBIE,2,0)=323000`（>row2 plant 322000） | `LevelScene.cs:1698` `2*10+1=21` | 21（26）；row2 P_01=200（205） → **FAIL** |
| 房门 top mask | `Board.cpp:6342-6353` `MakeRenderOrder(RENDER_LAYER_GRAVE_STONE,3,2)=331002`（>row2 highest 327000、>row3 普通墓碑 331000） | `LevelScene.cs:734` `ZIndex=29` | 29（34）；row2 Particle=270、row3 Grave=297 → **FAIL** |

- `[P]` 真窗：`OpenBattle` 后 row2 `P_01@x420`，`rt.SpawnHouseEntryZombieForTest(-99f,2)` → `HouseEntryActive=true`；循环 `rt.Step(); <LevelScene>.UpdateHouseEntryZombie()` 到 `HouseEntryTicks=1530`；`_houseEntryActor.ZIndex=21`、`_houseDoorTopLayer.ZIndex=29`、`P_01.ZIndex=200`。两窗一致。
- 该 FAIL 是 `t>1500` 真正显示走路后的节点值。`UpdateHouseEntryZombie` 在 `actor.SyncVisualFrame()` 使 `BattleZIndex` 变回 210 之后，第 1698 行又把它写回 21，所以显示期间唯一值是 21。
- 修向（建议，本席不改）：普通行带内为 `RENDER_LAYER_ZOMBIE,row,0` 留专用槽（例如在 plant 200 与 zombie body210 之间；仅 row2 的进屋状态），门罩用新行带里「above row2 highest、above row3 grave(<plant)」的槽（如 RowBandZ.Grave(3)+2），而不是旧 `2*10+1/29`。同时自测 1581/1628/1646/1584 四处需同步为同一新值。

## 5. Round31/32 旧 z 探针更新 + 旧红修复核（fresh，两窗除注明）

| Probe | 800×600 | 1280×720 -Wide | 证据 |
| --- | ---: | ---: | --- |
| R134ProjectileRowLayerProbe | 101 / 0 | 101 / 0 | `runs/r15a_R134ProjectileRowLayerProbe_{43,169}/run.log` |
| R139HealthOverlayProbe | 160 / 0 | 160 / 0 | `runs/r15a_R139HealthOverlayProbe_{43,169}/run.log` |
| R120ProgressZProbe | 50 / 0 | 47 / 3 **（我 runner 传参失误实际 wide=false；不作数）** | `runs/r15a_R120ProgressZProbe_{43,169}/run.log`；`…_169` META `wide=False`、`visible=(800,600)` |
| R60LayersProbe | 54 / 0 | 54 / 0 | `runs/r15a_R60LayersProbe_{43,169}/run.log` |
| R92GraveCoinProbe | 19 / 19 | 18 / 1（固定 4:3 ROI shadow 既有 residual） | `runs/r15a_R92GraveCoinProbe_{43,169}/run.log` |
| AshR40Probe | 43 / 0 | 43 / 0 | `runs/r15a_AshR40Probe_{43,169}/run.log` |
| R122ApproxFollowupProbe | 40 / 0 | 40 / 0 | `runs/r15a_R122ApproxFollowupProbe_{43,169}/run.log` |
| R122ZombieAnimAuditProbe | 164 / 0 | 164 / 0 | `runs/r15a_R122ZombieAnimAuditProbe_{43,169}/run.log` |
| R156BowlingLayerProbe | 33 / 0 | 33 / 0 | `runs/r15a_R156BowlingLayerProbe_{43,169}/run.log`（zs=55,155,255,355,455） |
| PlantsR24Probe | 169 / 0 | 169 / 0 | `runs/r15a_PlantsR24Probe_{43,169}/run.log`（`R24 PROBE done checks=169 failures=0`） |
| R124SquashLayerProbe（R32 旧红） | **58 / 0** | **58 / 0** | `runs/r15a_R124SquashLayerProbe_{43,169}/run.log` |
| R116World3SnorkelProbe（R32 旧红） | **74 / 0** | **74 / 0** | `runs/r15a_R116World3SnorkelProbe_{43,169}/run.log` |
| R118ResidualBProbe（R32 旧红，fixture 3-4） | **19 / 0** | **19 / 0** | `runs/r15a_R118ResidualBProbe_{43,169}/run.log` |
| GraveRiseR65Probe（R32 旧红，Y −30） | **64 / 0** | **64 / 0** | `runs/r15a_GraveRiseR65Probe_{43,169}/run.log` |

- 以上是 Round31/32 的「已更新探针」清单（14 个）。汇总 `work/r15vis/matrixA-results.txt`（以 MATRIX_A_DONE 结束）；脚本 `work/r15vis/matrixA.ps1` 经官方 runner（R120 用 `work/r13vis/r13vis-runner.ps1` 带 Extra）。首跑 R120 16:9 因 `-Wide` 由子表达式传字符串未绑定为 switch，runner META `wide=False`，实际跑成 4:3（visible 800x600）故 47/3 全是 wide-expect 的 harness 假失败，**不能记 PASS 也不能记产品 FAIL**；按 lead 收束指令未重跑，列 UNVERIFIED（生产方 R31 报 50/0 未独立复核）。
- `[S]` 四红修复理由静态复核成立：R124 源 `Plant.cpp:1454-1465` 的 −60 facing shift 令落点 289.359 的 body right351.359≥320、range28.641≤70 → 应进 StateLook；R116 40 routed/THREEPEATER 3弹（2×row0+1×row1）/3-1 Dave 等为现数据；R118 3-4 chooser 含 TANGLE_KELP/SQUASH/LILY_PAD 等；GraveRise `Zombie.cpp:8006-8031` −30。本轮不重复机制席深挖，只确认其 fresh 双窗通过。

## 6. RL14 视觉回归集（11 probe ×2 窗首跑；R127 16:9 1 条 harness 瞬时差）

| Probe | 800×600 | 1280×720 -Wide |
| --- | ---: | ---: |
| R151SplitStarDiggerProbe | 60 / 0 | 60 / 0 |
| R160World4YetiReplayProbe | 47 / 0 | 47 / 0 |
| R161RakeProbe | 33 / 0 | 33 / 0 |
| R162OrdinaryRakeProbe | 14 / 0 | 14 / 0 |
| R163RakeBobsledProbe | 9 / 0 | 9 / 0 |
| R159World4Level410Probe | 61 / 0 | 61 / 0 |
| R141FogProbe | 67 / 0 | 67 / 0 |
| R142ChooserStoreProbe | 37 / 0 | 37 / 0 |
| R127ThreepeaterPreviewEdgeProbe | 189 / 0 | 188 / 1 → 见下 |
| R155PogoMagnetProbe | 29 / 0 | 29 / 0 |
| R153PumpkinProbe | 51 / 0 | 51 / 0 |

- 21 probe-runs exit0, fail0；汇总 `work/r15vis/matrixB-results.txt`（MATRIX_B_DONE）。
- `runs/r15b_R127ThreepeaterPreviewEdgeProbe_169/run.log` 唯一 FAIL `R127 FAIL A23 … detail=grid=x=12 y=0 x1=1278 y1=712 w=1266 h=712 count=103661 ghost=x=597 y=187 x1=679 y1=279 w=82 h=92 count=4084`：与 RL14 独立观察到的同款全窗瞬时截图差（grid BBox 突成整窗，ghost 正常），而同一个 800×600 轮 189/0；RL14 重跑 wide 得 189/0。按 lead「不再扩跑」本轮未单独重跑它，因此**只记录一次失败/疑似 harness 瞬时，不当作产品 FAIL，也不计作已通过**。

## 7. 未验 / 限制（不计 PASS）

- 未重跑 R120 16:9（上面 harness 传参失误）；未单独复跑 R127 169（上面瞬时差）；未跑 R107 house（静态旧断言 21）；未跑 RL14 的 R129 多 seed 8 次、HD on、中文、全屏、1920×1080、高倍速长跑、完整 2-8/2-9/2-10 Dancer 全波自然对局。
- V01 动态只跑了 Powie（CHERRY_BOMB）一个真实粒子；ICE_TRAP/DOOM/FUME_CLOUD/puff_shroom_muzzle/Wallnut crumbs/Plantern lantern_shine 的 z 失败来自「同一 `ParticleCanvasZ` 与同一数据旧值」的静态链，未逐个真窗触发（它们与 V01f 同根；不把它们另计成已动态复现）。V01 的 mallet / sodRoll 也仅静态。
- V02 只验证到 t=1530 的 actor/door z；未跑到 11000ms GameOver 的完整像素对比。
- 未运行原版 EN 1.0.0.1051 exe 或逐帧录像；[S] 为本地 PvZ-Portable 源；未新反编译。
- 层序结论依据 [S] 数序 + [D] 端口 ZIndex + [P] 节点有效 ZIndex（CanvasItem 父链相加）与 Godot 同 z 树序；V01/V02 都是严格不等式（50<205/100、21<200、29<270），不依赖同 z 树序或像素 alpha。
- 本次没有把任何旧 UNVERIFIED 转正；同轮 DATA/MECHANISM 席的结论由 lead 汇总。

## 8. 证据索引（相对 `D:/all/项目/DSH工作区`，除注明外）

- 主仓：`HEAD=8a9dfb0…`；本席唯一新增 `D:/all/项目/PVZGodotZP/docs/INDEPENDENT_REVIEW15_VISUAL_R141.md`；未 commit、未改 production/test。
- 基线：`work/r15vis/{build,core,coordinate,levelid,capability}.log`、`r15vis-validate-data.log`、`r15vis-selftest.log`、`r15vis-save-golden.log`、`baseline-more.ps1`、`head.txt`、`status-before.txt`。
- 官方 R164/R131：`runs/r15_burn43/run.log`、`runs/r15_burn169/run.log`、`runs/r15_131_43/run.log`、`runs/r15_131_169/run.log`；`work/r15vis/r15_burn{43,169}.out` 等。
- 旧探针矩阵：`work/r15vis/matrixA-results.txt`、`matrixB-results.txt`、`matrixA.ps1`、`matrixB.ps1`；逐 run 日志 `runs/r15a_*/run.log`（28 run）、`runs/r15b_*/run.log`（24 run）。
- 独立探针：`work/r15vis/repo/src/Dev/R15VisualAuditProbe.cs`、`.tscn`（仅 work-only 副本；archive 来自 HEAD 8a9dfb0）；`work/r15vis/probe-runner.ps1`；`work/r15vis/probe-build{1,2,3}.log`；`runs/r15p_43d/run.log`（13/9）、`runs/r15p_169/run.log`（13/9）；4+4 张 PNG 见 §3.2。调试前序 run：`runs/r15p_43`（缺资产失败，不记）、`r15p_43b/c`（探针修整中，不记）。
- [S] 锚点（`work/pvz_research/_src/PvZ-Portable/src`）：`ConstEnums.h:976-994`；`Lawn/Board.cpp:2090-2095,6342-6353`；`Lawn/Projectile.cpp:134`；`Lawn/Plant.cpp:2413,3214-3215,4317,4330,4367`；`Lawn/Zombie.cpp:9653-9657,8183-8188,2815-2833`；`Lawn/Challenge.cpp:3809`。
- 端口锚点：`src/Level/LevelScene.cs:734,793-823,858-869,1698`；`src/Presentation/Actors/Actor.cs:823-824`；`src/Core/ZOrder.cs:11`；`src/Level/LevelLayerZ.cs:33-56`；`src/Level/ActorSceneBridge.cs:365-369`；`src/Level/LevelScene.ScaryPotter.cs:105`；`src/Data/GameData/actors.json`（z/ParticleZIndex 行）；`src/Actors/NightPlantComponents.cs:324,480`；`src/Actors/RowAreaAttackComponent.cs:68`；`src/Actors/ActorSimulation.cs:1490`；`src/Presentation/Actors/PlantZombieActors.cs:143,976,987`；`src/Level/LevelScene.SelfTests.cs:1581,1584,1628,1646,2192`；`src/Dev/R131HitFxLayerProbe.cs:438-441`、`R134ProjectileRowLayerProbe.cs:422-424`、`R107CraterHouseProbe.cs:311`。
- 另记（未计 9 FAIL、静态同根）：`ActorSceneBridge.cs:369` 在 `Bridge.Spawn` 返回时把非预览 actor 的 ZIndex 写为 `5+row*10`（`[P]` row2 直接读回 25，而下一帧 Actor._Process→SyncVisualFrame 恢复 210/213）；此瞬时旧值也是未迁移残留，建议一并改成 `BattleZIndex`，其是否形成一帧可见覆盖本席未证明，不单独定级 FAIL。

## 9. 判定

**视觉 / 坐标 / 宽屏（本席、本轮已跑范围）：FAIL — 新坐实 `R15-V01`（TOP 粒子/种植/拖尾层仍旧绝对 z 45/44/64，被 row1+ 及同排 actor 覆盖）与 `R15-V02`（ZombiesWon 进屋赢家 z21、门罩29 被 row1+ 与 row2 植物覆盖），均由 Round30 stride100 重构漏迁移引起，真窗双窗独立探针 13 PASS / 9 FAIL；同时旧探针 R131/R134/PuffFume/Scaredy/NightPlantsBR54/PlantsR24/R107 仍把旧槽当期望值。R14-V01 跨层修复、R14-M02 Backup 走普通槽（源 SummonBackupDancer→SetRow 8188 重置 offset4，本轮直接 spawn Backup 实测 rel210）与 Round31/32 旧红修均正面成立，基线全绿；但上述新 FAIL 在已路由普通关卡（1-1 即可复现 CherryBomb Powie、4-5 锤子、任意行≥1的种植土粒、任意种植物关卡）出现，不能签发布 PASS。请 lead 合并三席后打回修复并重新跑三位独立验证。**
