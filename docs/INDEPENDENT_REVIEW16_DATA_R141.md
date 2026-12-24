# W4 独立验证 #16 — 完整性 / 数据 / 交互 / 预览派（R141）

> 代理：w4-review16-data（fresh 第十六轮、只读）。未改 production/test、未 commit；主仓唯一新增为本报告 `docs/INDEPENDENT_REVIEW16_DATA_R141.md`（开工前 `git status --porcelain` 为空）。
> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`。受审快照 `D:\all\项目\PVZGodotZP`，`HEAD=dc5efa5540de4d6255f507e2359269d17f19adc0`（dc5efa5，Round34 修第15轮 TOP粒子/Intro前景/house z/M03 effect slot）。
> 环境：en、非全屏、HD off、默认 seed=20261213；800×600 与 1280×720 `-Wide`（visible 1066×600）；runner/probe 都带 `--mute`（音频未验，不作人耳结论）；未运行原版 exe、未新做 [O]。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 真窗实跑；`[W]`=只在 work-only 副本 `work/r16data/repo` 新增的独立 probe；`[D]`=独立解析/读源码。证据根 `D:/all/项目/DSH工作区`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §1/§6 V0–V9 与 D 预览类；RL15 三席报告（DATA 全文，MECH/VISUAL 结论段）；W4_REVIEW15_TOP_HOUSE_EFFECTZ_R34、W4_REVIEW14_ROWZ_EXPANSION_R30、W4_GOLDEN_RECORD_R141；W4_LEVEL410 的结论/残余/§7.3/§8–§10；`70b50c8..HEAD` 的 production/test/probe diff。

## 0. 结论（先给 lead）

**整体 FAIL：fresh 基线全绿，Round34 的数据面修复经本席独立真窗 probe 双窗 PASS（15/16 条）；但 Wall-nut Bowling 的 EXPLODE_O_NUT 爆炸 Powie 仍走 `ExplosionFx.SpawnPowie` 的旧相对 z=45，不经过 `Actor.ParticleCanvasZ`，实测 eff=50（应在 RENDER_LAYER_TOP，591）→ 新开 R16-D01（产品 FAIL，1-5 即可复现，双窗同值）。另有 R16-D02：4 个旧 Dev 探针仍钉 Round34 之前的旧 z 期望（产品值已改正）而 fresh FAIL；R107 的 crater 层保留 Round30 前的 `i*10-2` 断言亦 FAIL。数据/golden/预览本身全绿。**

- **R16-D01 [FAIL，新，高，双窗一致]**：1-5/2-5/3-5 Wall-nut Bowling 的爆炸坚果命中时，`LevelRuntime.Modes.cs:453-456` 调 `ExplosionFx.SpawnPowie(...)`（不传 zIndex）→ `ExplosionFx.cs:22` `PowieZIndex = 45`，`:32` 直接 `new ParticleEffectNode { Name = "ParticleEffect_powie", ZIndex = zIndex }`（ZAsRelative 默认 true），parent = `_host._entityLayerForFx`（= `_entityLayer`，`LevelRuntime.cs:129`、`LevelScene.cs:1205`；`_entityLayer` 是 `_entityRoot`(z=5，`LevelScene.cs:671`) 的子节点，z=0）⇒ 实测 **z=45 rel / effective=50**。源码 `[S] Lawn/Plant.cpp:2413`（EXPLODE_O_NUT 分支内）明确 `AddPvzpParticle(aPosX, aPosY, RENDER_LAYER_TOP, PARTICLE_POWIE)`；`[S] ConstEnums.h:989-990` TOP=400000 < FOG=500000。Round34 只改了经过 `Actor.ParticleCanvasZ` 的调用点，这个 helper 不走它 ⇒ 被 row1+ 全部 actor（row2 zombie eff215、row1 plant eff105…）以及 row0 projectile55/mower65/particle70/dust75/health80+ 盖住。同一 probe 的 actor 路径 P_03 CherryBomb Powie 已是 591（ZAsRelative=false），对比明确。
- **R16-D02 [probe 维护 FAIL，非产品]**：Round34 后 fresh 跑旧探针，4 个退出 1，全因仍断言旧的 45/44：PlantsR24Probe 169 检查 **3 fail**（Powie 期望 45 实际 591；chew 44 ×2）；PuffFumeR60Probe 49 检查 **3 fail**（muzzle 期望 45 实际 591；FumeCloud 期望 45 实际 470；另 1 条非 z crossfade）；NightPlantsBR54Probe 42 检查 **5 fail**（ice_trap 期望 45 实际 591 + 4 条非 z）；ScaredySporeR61Probe 34 检查 **1 fail**（muzzle 期望 45 实际 591）。另 `R107CraterHouseProbe`（默认 case=crater）双窗各 5/1：`:203` 仍 `l.ZIndex == i*10-2`，实际 -6/94/194/294/394/494（Round30 起旧债），且默认没跑 house。**产品新 z 值方向正确（`RowBandZ`/`TopParticle`），但这些旧探针/门禁矩阵不能再称“旧探针全绿”。**
- **Round34 数据面修复正面成立**（本席独立 [W] 双窗，15 PASS/1 FAIL，唯一 FAIL=S5d/R16-D01）：三 TOP 粒子层 591、sodRoll/sodParticles 591、ParticleCanvasZ(400000/500001/45)=591、Bridge.Spawn 即时 row2 Dancer 213、真实 P_03 powie 591、P_26 lantern_shine 591、4-5 锤子 591>所有罐(最高502)、house actor rel205/eff210、door rel299/eff304 全部实测 PASS。
- **数据/golden/preview 全绿**：`8a9dfb0..HEAD` 的 Data 仅 `actors.json` 10 个 z 值改动（45/44→400000/307000/305000/500001）；独立 audit 0 新问题（旧 allowedZombies 7 条仍在，不是 PASS）；golden **30/0**；80 个真窗预览进程全 exit0/80 PNG/39 street preview/双窗行全等/与 RL15 0 diff。

### 本轮换的新方法（相对 RL15）

- 不复用 R164/R131 的断言：在 `work/r16data/repo`（robocopy 当前 HEAD 的 src/tests/assets_local/.godot，work-only）新增独立 `R16DataAuditProbe`，从 **数据入口** 走真实路径：1-1 真实 CherryBomb/Plantern 事件、4-5 真实罐层、1-1 真实 WalkIntoHouse t=1530、**1-5 真实 conveyor AddCard EXPLODE_O_NUT→选卡→TryPlantSelected→SpawnZombieAtForTest→174 tick 命中**，沿父链求 EffectiveZ；并直接读 `Actor.ParticleCanvasZ` 与 Bridge.Spawn 即时值。
- 数据面用新脚本 `r16data-audit.mjs`（在 RL15 审计基础上新增 `R16_ZDATA` 段）：把 `actors.json` 全部 `*ZIndex/*ZOffset` 与 RL15 快照（`work/r15data/repo`，8a9dfb0）逐字段 diff、全扫 44/45/55/64 残留、列绝对源 z 字段。
- fresh 重跑 80 个预览进程 + 新 compare 脚本；fresh 重跑旧 probe（含生产者仅静态修改没重跑的 R107/R134、以及 RL15 视觉席点名但未重跑的 4 个旧植物探针）。

## 1. fresh 门禁（HEAD dc5efa5，全部本席实跑，`work/r16data/*`）

| 项 | 实测 | 证据（相对 D:/all/项目/DSH工作区） |
| --- | --- | --- |
| 开工 git | porcelain 空；HEAD=dc5efa5540de4d6255f507e2359269d17f19adc0 | `work/r16data/head.txt`、`status-before.txt` |
| `dotnet build PVZGodotZP.csproj --nologo -v q` | exit0；**109 warnings / 0 errors** | `work/r16data/build.log`、`build-exit.txt` |
| Core 全量（--no-build） | exit0；**1878 passed / 0 failed / 0 skipped** | `work/r16data/core.log`、`core-exit.txt` |
| 隔离 `--headless -- --validate-data` | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=8 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0` | `work/r16data/validate-data.log`、`validate-exit.txt` |
| 隔离 1-1 selftest（--mute） | exit0；**passes=239 failures=0** | `work/r16data/selftest.log`、`selftest-exit.txt` |
| headless golden `--fixed-fps 60 --golden-saves` | exit0；**GOLDEN SAVE SUMMARY pass=30 fail=0**；`2-5-whack-loot-r55 rejected=true` 仍 KNOWN-REJECT | `work/r16data/save-golden.log`、`golden-exit.txt` |
| `CapabilityReport -- --check` | exit0；capability report is current | `work/r16data/capability.log`、`capability-exit.txt` |
| CoordinateGate / LevelIdGate | exit0；**PASS 190 files** / **PASS 171 files** | `work/r16data/coordinate-gate.log`、`levelid-gate.log` |
| 独立 `R16DataAuditProbe` 800×600 `r16data_probe43b` | **15 PASS / 1 FAIL** exit1，6.6 s | `runs/r16data_probe43b/run.log`、`work/r16data/repo/src/Dev/R16DataAuditProbe.cs` |
| 独立 `R16DataAuditProbe` 1280×720 -Wide `r16data_probe169` | **15 PASS / 1 FAIL** exit1，5.5 s；逐条同 43 | `runs/r16data_probe169/run.log` |

（首版 `runs/r16data_probe43/run.log` 的 S4a/S5b 失败是 probe 夹具问题：house 要先 `Step()` 到 HouseEntryActive、nut.X=GridToPixelX(1)=120 非我误设的 200；已在 43b/169 修正，旧 run 不作产品证据。`r16data_probe43b` 即最终结果。）

## 2. 新 FAIL：R16-D01 — Bowling EXPLODE_O_NUT 的 Powie 仍是旧相对 z=45（eff50）

**源码**
- `[S] Lawn/Plant.cpp:2406-2417` `Plant::UpdateBowling` 的 `SEED_EXPLODE_O_NUT`：FOLEY_CHERRYBOMB、kill radius 90，然后 **`:2413` `mApp->AddPvzpParticle(aPosX, aPosY, RENDER_LAYER_TOP, PARTICLE_POWIE)`**，ShakeBoard，Die。RL15 视觉报告 §3.1 也点名了这条（当时归在“同根静态项”，Round34 没覆盖到）。
- `[S] ConstEnums.h:989-990`：`RENDER_LAYER_TOP = 400000`、`RENDER_LAYER_FOG = 500000`；TOP 必须高于所有 row 项（row5 HighestBoardZ 590 的压缩等价）。

**端口现状**
- `src/Level/LevelRuntime.Modes.cs:453-456`：命中 explosive 时 `ExplosionFx.SpawnPowie(fxLayer, cx, cy, _host.Assets.ReanimLibrary, actorHost, unchecked(...))`；`fxLayer = _host._entityLayerForFx`。
- `src/Presentation/Actors/ExplosionFx.cs:22` `public const int PowieZIndex = 45;`；`:26-27` 默认参数 `int zIndex = PowieZIndex`；`:32` `new ParticleEffectNode { Name = "ParticleEffect_powie", ZIndex = zIndex }`（未设 ZAsRelative，默认 true）。
- `src/Level/LevelRuntime.cs:129` `_entityLayerForFx = entityLayer`；`src/Level/LevelScene.cs:1205` 传 `_entityLayer`；`LevelScene.cs:671` `_entityRoot = new Node2D { …, ZIndex = LevelLayerZ.EntityRoot }`（=5）、`LevelScene.cs:676-677` `_entityLayer = new Node2D{Name="EntityLayer"}; _entityRoot.AddChild(_entityLayer)`。⇒ **45+5 = 50**。
- 这条路径**不经过** `Actor.ParticleCanvasZ`/`IsTopCanvasParticleZ`，所以 Round34 的 45→591 映射对它无效。`ExplosionFx.SpawnPowie` 全仓唯一调用点是 `LevelRuntime.Modes.cs:455`；`tests/` 里 Powie 只有粒子模拟/数据断言，没有 `SpawnPowie` 的 z 断言。

**真窗复现（[W]，双窗同值）**：
```
# 43: runs/r16data_probe43b/run.log；169: runs/r16data_probe169/run.log
R16DATA PASS S5a 1-5 real LevelScene reaches Battle with WallnutBowlingActive detail=phase=Battle step=0
R16DATA note S5a added=True slot=1 ... sel=True launched=True nuts=1 explosive=True x=120 row=2
R16DATA note S5 zspawn=True steps=174 nutsLeft=0 powie=parent=EntityLayer z=45 eff=50 asRel=True entityLayer=EntityLayer row2ZombieEff=215 HighestBoardZ=590 TopParticle=591
R16DATA PASS S5c real bowling EXPLODE_O_NUT collision spawns ParticleEffect_powie
R16DATA FAIL S5d [source Plant.cpp:2413 RENDER_LAYER_TOP] bowling Explode-o-nut powie must be top-level above HighestBoardZ (591, ZAsRelative=false); current value detail=z=45 eff=50 asRel=True parent=EntityLayer expectedTop=591 HighestBoardZ=590
```
最小路径：真 1-5 `LevelScene` Battle（`_waveCountdown` 冻结 10^7，避免波次干扰）→ 反射 `_conveyor.AddCard("EXPLODE_O_NUT")` → `SelectBattleCard(slot)` → `TryPlantSelected(1,2)` → `SpawnZombieAtForTest("Z_01",520,2)` → `rt.Step()` 174 次 → `ParticleEffect_powie` 真实生成于 EntityLayer，z=45/eff50。同 run 的 1-1 actor 路径 `S2a`：`ParticleEffect_powie z=591 eff=591 asRel=False`，对照证明只有 ExplosionFx 路径没迁移。

**影响**：1-5、2-5、3-5（SPECIAL 表 wallnut_bowling 的三关）用爆炸坚果炸中僵尸时，Powie（SPUDOW 字/烟云）整个盖到 row1+ 的植物/僵尸/子弹后面，且被 row0 projectile55/mower65/dust75/health80+ 压住；只有 row0 普通 actor(<=15)与 hit 层 50 之下（同 z 后加入，略高于 hit）。源版是 RENDER_LAYER_TOP 全屏最上（仅低于 FOG/HUD）。这是 Round30 stride100 漏迁移的残留，Round34 未覆盖；修前不能签通过。

**修向（未实施，只读）**：`ExplosionFx.SpawnPowie` 的默认 TOP 应映射到 `LevelLayerZ.TopParticle`(591) 且 `ZAsRelative=false`（或在 Modes.cs 显式传/按源层映射；不要简单把 helper 所有调用都当 TOP，若未来有 row 层调用需按源层分流）。补 1-5 真窗断言（bowling powie eff==TopParticle 且 !ZAsRelative）。

## 3. Round34 数据/交互面修复的独立真窗复核（PASS，双窗同）

`R16DataAuditProbe`（[W]）结果（43 与 169 除 META wide/visible 外逐条相同）：

| 检查 | 实测 |
| --- | --- |
| S1a PlantingParticles | eff **591** ==TopParticle，> row1 plant 105，> HighestBoardZ 590，< TopUi 592 |
| S1b PoolPlantingParticles | eff **591**，父链 EntityRoot |
| S1c ProjectileTrailParticles | eff **591** |
| S1d SodRollLayer / SodParticles | 均 root 级 **591**，sodParticles 为 sodRoll 之后的兄弟（树序 +1） |
| S1e `Actor.ParticleCanvasZ(400000/500001/45)` | **591/591/591**，IsTop true（见 §4 潜在风险） |
| S1f `Bridge.Spawn` 返回瞬间 row2 Dancer | `ZIndex==213`（DancerBody），旧 `5+row*10=25` 窗口已消失 |
| S2a 真 1-1 P_03 CHERRY_BOMB（数据 400000）→ Powie | step=101 spawn；`z=591 eff=591 asRel=False`，> row2 P_01 eff205 |
| S2b 真 P_26 PLANTERN（数据 particleZIndex 500001）→ lantern_shine | `z=591 eff=591 asRel=False` |
| S3a 真 4-5 `_scaryPotterMalletLayer` | eff **591**；6 层罐 2/102/202/302/402/502，锤子 > 最高罐 502 |
| S4a 真 1-1 WalkIntoHouse t=1530（HouseEntryActive→1530 tick，调 UpdateHouseEntryZombie） | actor rel **205** / eff **210**；> row2 plant 205，< ordinary row2 body 215 |
| S4b 门罩 `_houseDoorTopLayer` | rel **299**=Grave(3)+2 / eff **304**；> row2 highest 290、row3 grave 302，< row3 plant 305 |
| S5d（唯一 FAIL） | R16-D01，见 §2 |

→ **Round34 的 TOP 粒子层/粒子映射/Instant Spawn/house 四组数据面改动方向与数值均正确**；从数据入口触发的 P_03、P_26 真实粒子也已到 591。未单独动态触发 P_15 ICE_TRAP/P_16 DOOM/P_09/P_14 muzzle/P_21 JALAPENO/P_05 POTATO_MINE（同一 `ParticleCanvasZ`/同一数据链，静态确认；本席以 S1e+数据审计为证，不把它另计为逐条动态 PASS）。

## 4. 数据 / golden / 预览 fresh 结果（全部本席实跑）

- `git diff --name-only 8a9dfb0..HEAD -- src/Data`：**仅 `src/Data/GameData/actors.json`**（20 行=10 个值）；无 levels/plants/金标 fixture 改动（`git diff --name-only 8a9dfb0..HEAD` 亦无 golden fixture）。
- 独立 `work/r16data/r16data-audit.mjs`（输出 `work/r16data-audit-{43,169}.log`，与 RL15 输出逐项同）：
  - `IDENTITY issues=0 schema={"v2":9,"v3":41,"other":0} caps={"true":40,"false":1,"none":9} routed=40 nextBad=0 rewardBad=0`；`WAVE_COUNT_DIFFS 0`；`W4_BUDGET_DIFFS 0 wavesChecked=160`；`W4_CHOOSER_DIFFS 0`；`STREET_CAPACITY issues=0`；
  - `4-5 stages pots=[15,20,25] disabled=[[0,1,2,3,4,5],[0,1,2,3,4],[0,1,2,3]] leaf=[0,2,3] result=OK`；`4-10 conveyor pool=… poolBad=0 start=200 slotCap=10 firstCountdown=200 replay=200 mode=weighted_pool`；
  - `SPECIAL_X5_X10 1-5:wallnut_bowling:conveyor:cap10 | 1-10:-:conveyor:cap10 | 2-5:whack_a_zombie:locked:cap3 | 2-10:-:conveyor:cap10 | 3-5:little_trouble:conveyor:cap10 | 3-10:-:conveyor:cap10 | 4-5:scary_potter:locked:cap1 | 4-10:-:conveyor:cap10`（x-5/x-10 无普通 chooser）；`W4_REWARDS 4-10→CABBAGE_PULT→5-1`；
  - `FINAL identity=0 w4Budget=0 w4Chooser=0 streetCap=0 previews=0 nextBad=0 rewardBad=0`（两 suffix 同）。**仍未算 PASS**：`ALLOWED_DIFFS 7`（旧账：2-5 miss [POLE_VAULTING_ZOMBIE,NEWSPAPER_ZOMBIE]；2-8/2-9/2-10 miss [BACKUP_DANCER]；5-8/5-9/5-10 miss [IMP]）。
- **R16_ZDATA**：`changedVs8a9dfb0=10`（全部为下列 actors.json 字段）；`shortLeftovers=0`（全 actors.json 再无 44/45/55/64 的 z/zOffset）；`topSourceFields bad=0`；`absoluteSourceZ n=11`。10 处改动：
  - P_03/P_05/P_16/P_21 `detonationParticleZIndex` 45→400000；P_09/P_14 `fireParticleZIndex` 45→400000；P_15 `blastParticleZIndex` 45→400000；P_26 `particleZIndex` 500001（未变，仍在）；P_11 `cloudParticleZIndex` 45→307000；P_04/P_24 `chewFeedback.particleZIndex` 44→305000。
  - 其它 z 字段（1/2/4/8 等 legacy offset）逐字段未变；源层锚点见 W4_REVIEW15 §TOP + RL15 视觉 §3.1（`[S] Plant.cpp:2413/4317/4330/4367/3214`、`Projectile.cpp:134`、`Zombie.cpp:2073`、`Plant.cpp:419`）。
- **潜在设计隐患（OBS，不计 FAIL，当前不可达）**：`Actor.IsTopCanvasParticleZ(z)`（Actor.cs:826-827）是 `z >= ZOrder.UiBottom(100000) || z is 44 or 45` → 实测 `ParticleCanvasZ(305000)=591` 且 `IsTopCanvasParticleZ(305000)=true`。源版 row 层绝对值（302000..307000）也都 ≥100000；本轮把 chew/cloud 改为 `RowBandZ.Projectile/Particle(row)` 才没被误抬到 TOP，数据里 305000/307000 仍在。若将来任何调用把这类 row 绝对 z 交给 `SpawnActorParticle/SpawnOneShotReanim/PlantActor.SpawnParticleEffect`，会被错误送到 591。建议把“TOP/FOG”判定改成显式区间（≥400000）而不是 ≥100000。**当前所有实际生产调用点均未触发**（已全查 ActorEventType.Particle/OneShotReanim 产生点与 SpawnParticleEffect 直接调用点）。
- **预览**（`r16data-preview-run.ps1`，新 tag `r16data_prev_*`，seed 20261213，en）：**80 进程 exit0、80 PNG、39 个 street preview 存在（2-5 正确无）**；`r16data-prev-compare.mjs` → `PREVIEW_LINE_DIFF=0 PRESENT=39 PNG=80 DIRS=80 BAD=0 OLD_DIFF=0 MISSING=0 EXITBAD=0`（43==169 的 layout/actors 行全等，且与 RL15 的 43 layout 0 diff）；count 例：1-10=15、2-10=17、3-5=14、3-10=16、4-5=9、4-10=18。

## 5. 旧 probe fresh 回归（官方 runner，-NoBuild，en，seed 20261213）

| Probe | 800×600 | 1280×720 -Wide | 结论 |
| --- | ---: | ---: | --- |
| R164BurnReview5Probe（含 Round34 Scene M） | **85 / 0** exit0 | **85 / 0** exit0 | PASS |
| R131HitFxLayerProbe | **103 / 0** exit0 | **103 / 0** exit0 | PASS |
| R134ProjectileRowLayerProbe（生产者只静态改、未重跑） | **101 / 0** exit0 | **101 / 0** exit0 | PASS |
| R107CraterHouseProbe（默认 case=crater） | 6 检查 **5/1 fail** exit1 | 6 检查 **5/1 fail** exit1 | FAIL（旧债，见下） |
| PlantsR24Probe | 169 检查 **3 fail** exit1 | 169 检查 **3 fail** exit1 | R16-D02 旧 z 期望 |
| PuffFumeR60Probe | 49 检查 46 pass **3 fail** exit1 | 49 检查 39 pass **10 fail**（含 7 条 1280 截图/像素，探针不宽屏）；4:3 的 3 条=2 旧 z +1 非 z | R16-D02 旧 z 期望 |
| NightPlantsBR54Probe | 42 检查 **5 fail** exit1 | 同 5 fail | 1 旧 z +4 非 z |
| ScaredySporeR61Probe | 34 检查 33 pass **1 fail** exit1 | 34 检查 27 pass 7 fail（6 条 1280 截图/像素 +1 旧 z） | R16-D02 旧 z 期望 |

- **R16-D02 旧 z 断言（fresh 日志原文）**：PlantsR24Probe `R24 CHECK FAIL Powie node ZIndex=45 …`、`ChewParticle event … ZIndex=44`、`bridge: chewing … at ZIndex 44`（3）；PuffFumeR60Probe `real muzzle … z=45 … center=(174,135) z=591`、`FumeCloud … z=45 … z=470`（+ `Projectile::Die PUFF triggers trail FadeOut cross-fade … active=0`）；NightPlantsBR54Probe `frozen cue + ice_trap particle … ZIndex 45 top layer … z=591`（其余 4：chill=[1999..] 等、frozen zombie stays exact X、P_16 hits=2 want3、Doom row0 ash=False）；ScaredySporeR61Probe `Scaredy shot spawns real puff_shroom_muzzle … z45 … z=591`。对应断言位置：`PlantsR24Probe.cs:306-307,497-499,828-829`；`PuffFumeR60Probe.cs:331-333,494-496`；`NightPlantsBR54Probe.cs:479-484`；`ScaredySporeR61Probe.cs:312`。**这些是生产值改成新带后未同步的测试期望（值为正确新值），不是产品方向反了**；但“旧探针不回归”的门禁陈述当前不成立。
- **R107**：`:203` `var rowOrder = layers.Select((l,i) => l.ZIndex == i*10-2).All(...)`，实测层 z=`-6/94/194/294/394/494`（`RowBandZ.Crater(row)` 新带），故 FAIL；这是 Round30/31 未迁完的旧断言（不是 Round34 引入）。生产者本轮只把 `house` 的 actor 21 改成了 `RowBandZ.At(2,HouseEntryZombieSlot)`（`:311`），且默认 `_case=crater` 不会执行 `HouseAsync`；所以 R107 的 house 并未被官方 probe 复核，只有本席 S4 probe 独立测了 205/eff210 与 door299/eff304（PASS）。
- 非 z 的旧 probe 失败（PuffFume crossfade、NightPlants 4 条）**未做 base 8a9dfb0 对照、不归因**；不把它们当 Round34 产品 FAIL，也不能算 PASS。169 的 PuffFume/Scaredy 多数是探针固定 800x600 的 window capture/pixel 断言（`size=1280x720` 或 changed=0），不是产品。
- 未在本轮重跑的其它官方 probe（R116/R118/GraveRise/R124/R139/R120/R60/R92/AshR40/R122/R156/R151/R160/R161/R162/R163/R159/R141/R142/R127/R155/R153 等）沿用 RL15 记录，未 fresh 复核；R16-D01 与 R16-D02 不属于它们已验证的集合。

## 6. 未证 / 不能算 PASS

1. **R16-D01 未修**（§2）：1-5/2-5/3-5 爆炸坚果 Powie 仍 eff50，生产 FAIL；修后需 fresh 重跑三席。
2. **R16-D02 旧 probe 期望未更新**（§5）：4 个旧植物探针 + R107 crater 行旧公式仍红；旧红非 z 失败未 bisect。
3. **旧账继续**：allowedZombies 7 条差异；5-1..5-10 未迁移（40/50 路由）；4-10 自然 20 波→Cabbage Award→5-1 全 UI E2E 未做；银向日葵（5-10）未做。
4. 未测 23 普通 mower 行、dataOnly Z11/Z22/Z27..Z32 视觉/DropShield 粒子缺口；W4 新角色×全部旧植物/弹种/冰/催眠/土豆雷/南瓜/地刺完整互动矩阵未全量。
5. 环境限制：en、非全屏、HD off、默认 seed 20261213（未多 seed）；未跑 1920×1080、zh-Hans、全屏、高倍速长跑；全 runner `--mute`，音频未听；未跑原版 1.0.0.1051 exe/未新做 [O]；未做逐像素截图（z 用节点数序/父链有效值；严格不等式不依赖同 z 树序）。
6. 独立 probe 只动态触发 P_03/P_26 两类 TOP 数据粒子；ICE/DOOM/FUME-Cloud/Puff muzzle 等由同一 `ParticleCanvasZ`/同一 RowBandZ 代码链与静态/Core 断言支撑，未逐个真窗触发；S5 只验证了爆炸命中这一 tick 的 Powie 节点与父链，未做完整 11000ms 过关/结算像素。
7. 未做 `ExplosionFx` 的修复前后 base 对照（Round30 前旧址是 50 的旧带语义）；只按当前源码+当前快照处理。

## 7. 证据索引（相对 D:/all/项目/DSH工作区 与仓内）

- 门禁：`work/r16data/{gates.ps1,build.log,core.log,validate-data.log,selftest.log,save-golden.log,capability.log,coordinate-gate.log,levelid-gate.log,*exit.txt,head.txt,status-before.txt}`；隔离 `work/r16data/isolate`。
- 独立 probe（work-only）：`work/r16data/repo/src/Dev/R16DataAuditProbe.cs|.tscn`；`work/r16data/r16data-copy-runner.ps1`；`work/r16data/probe-copy-build.log`、`probe-copy-build2.log`（0 errors）；日志 **`runs/r16data_probe43b/run.log`、`runs/r16data_probe169/run.log`**（各 15/1）；首版 `runs/r16data_probe43/run.log`（probe 夹具问题，不记）。`work/r16data/repo` 由当前 HEAD robocopy（src/tests/.godot/assets_local/…，无 .git），`LevelScene.cs` hash 与主仓一致 `7126A4C5…`。
- 数据/预览：`work/r16data/r16data-audit.mjs`、`audit43-console.log`、`audit169-console.log`、`work/r16data-audit-43.log`、`work/r16data-audit-169.log`、`inspect-actors.mjs`；`work/r16data/r16data-preview-run.ps1`、`preview43.out`、`preview169.out`、`preview43-exit.txt`、`preview169-exit.txt`（脚本 `$LASTEXITCODE` 为空，以 80 个日志 exit0 为准）、`work/r16data-prev-summary-r16data_prev-{43,169}.txt`、`r16data-prev-compare.mjs`、`prev-compare.log`、`runs/r16data_prev_*`（80 目录+PNG）。
- 回归 probe：`work/r16data/r16data_reg_R164*_out`、`r16data_reg_R131*_out`、`r16data_old_*_out`（官方 `work/r142-chooser-rerun.ps1 -NoBuild`）；`runs/r16data_reg_*`、`runs/r16data_old_*`（43/169 的 `run.log`）。
- [S] 锚点：`Lawn/Plant.cpp:2413`（EXPLODE_O_NUT Powie TOP）、`ConstEnums.h:989-990`（TOP=400000/FOG=500000）；RL15 已引其它粒子源层。
- 端口锚点：`src/Level/LevelRuntime.Modes.cs:453-456`；`src/Presentation/Actors/ExplosionFx.cs:22,26-27,32`；`src/Level/LevelRuntime.cs:129`、`LevelScene.cs:671,676-677,1205`；`src/Presentation/Actors/Actor.cs:826-830`；`src/Level/LevelLayerZ.cs:54-61`；`src/Level/ActorSceneBridge.cs:369`；`src/Level/LevelScene.cs:734,800,809,819,858,865,1698`；`src/Level/LevelScene.ScaryPotter.cs:105`；`src/Level/Intro10Scene.cs:168-172,708-736`；`src/UI/Startup/StartupIntroOverlay.cs:187-207`；`src/Dev/{PlantsR24Probe.cs:306,497,829; PuffFumeR60Probe.cs:331,494; NightPlantsBR54Probe.cs:479; ScaredySporeR61Probe.cs:312; R107CraterHouseProbe.cs:203}`。
- 只读边界：主仓仅有本文件新增（写完 `git status --porcelain` 仅 `?? docs/INDEPENDENT_REVIEW16_DATA_R141.md`）；`work/r16data`、`runs/r16data*`、`appdata/r16data*` 均为 work-only。

## 8. 给 lead 的最小行动单

1. **不能签 Round34 为 PASS**：R16-D01（1-5/2-5/3-5 爆炸坚果 Powie eff50）是开放产品 FAIL；修 `ExplosionFx.SpawnPowie`（TOP→591, ZAsRelative=false）并加 1-5 真窗断言后，重新走 fresh 三席。
2. R16-D02：把 4 个旧植物探针的 45/44 期望改成 `LevelLayerZ.TopParticle`/`RowBandZ.Projectile(row)`/`RowBandZ.Particle(row)`（按它们触发的真实源层），`R107:203` 改 `RowBandZ.Crater(i)`；再 fresh 双窗跑一轮；否则“旧探针不回归”不能写 PASS。
3. 顺手修 `IsTopCanvasParticleZ` 的 ≥100000 过宽判定（OBS）：改显式 TOP/FOG 区间（≥400000），避免未来把 302000..307000 row 绝对 z 误送 TOP；当前无生产调用触发，不单独打回。
4. 本轮数据面/golden/preview 已 fresh 全绿，可保留为 Round34 的正证据；上面 1–2 修完需再复核 golden30/0 与 80 预览（改动只在 presentation 时数据层预计不变，但按门禁需重跑）。
