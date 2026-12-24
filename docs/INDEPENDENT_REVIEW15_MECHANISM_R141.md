# W4 独立验证 #15 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十五轮，成员 `w4-review15-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=8a9dfb068a7ec38d583606a56531533b121b3d57`（Round30 RowBandZ stride100 重构 + Round31 旧 z 探针迁移 + Round32 四处旧红修复）。开工 `git status --short` 为空。
> 只读边界：未改 production/test、未 commit、未改他人报告；主仓唯一新增为本文件 `docs/INDEPENDENT_REVIEW15_MECHANISM_R141.md`。所有 work 副本、探针、脚本、日志只在 `D:/all/项目/DSH工作区/work/r15mech/`、`runs/r15_*`、`appdata/r15_*`。
> 记号：`[S]`=`work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑（`--mute`，音频只到 CueLog 层，本轮未重跑音频）；`[W]`=work-only 副本 `work/r15mech/repo` 新增的独立探针 `R15MechanismAuditProbe`（未进主仓）。

## 0. 结论（先给 lead）

**整体 FAIL。第十四轮的 R14-M01 / R14-M02 / R14-T1 三项指定修复经 fresh 源码对照 + 双窗真窗探针确认已关闭（独立探针 25 PASS）；但 Round30 的 stride-100 RowBandZ 重构没有把旧 scale 的「绝对/顶层 z」和「mRenderOrder+1 效果层」一起迁移，产生新的真实跨层回归（独立探针双窗各 5 FAIL，逐条同值）。**

1. **R15-M03 [新 FAIL，高] PoolSplash 及其同源 `mRenderOrder+1` 效果被搬到 `RowBandZ.Particle(70)`，源版在僵尸带（303005 / Dancer 303009），应低于 hit/projectile/mower。**
   - [S] `Zombie.cpp:6904-6925 Zombie::PoolSplash`：`AddReanimation(mX+aOffsetX, mY+aOffsetY, mRenderOrder + 1, REANIM_SPLASH)`（6914）+ `AddPvzpParticle(..., mRenderOrder + 1, PLANTING_POOL)`（6915）；普通僵尸 mRenderOrder=303004 → 303005；Dancer 303008 → 303009。Dolphin 跳入池 `Zombie.cpp:1836`、Snorkel 入/出水均走同一 +1 约定。应为僵尸带 slot（普通 `RowBandZ.ZombieLimb(row)=row*100+11`，Dancer `DancerArm(row)=row*100+14`），**永远 < hit45 / projectile50 / mower60**。
   - [W] 端口本轮把 `WalkerComponent.cs:770`、`SnorkelComponent.cs:221,224,285,288`、`DolphinRiderComponent.cs:202,205,314,317,410,413`、`TangleKelpComponent.cs:226,229` 等处的旧 `row*10+1` 改成 `RowBandZ.Particle(actor.Row)`（=70）。
   - [P] `runs/r15_probe43b/run.log`、`r15_probe169b/run.log` **F1**：3-3 row2 真实普通 Z_01 入池，`rt.SplashEffects` 新项 **z=270**（期望 211）；**F2**：真实 3-3 Snorkel Z_12 x760 走到 IntoPool 后 0.83 事件触发，入水 REANIM_SPLASH **z=270**（期望 ≤214）。270 高于真实 hit layer eff250、projectile row layer eff255、mower eff265（C2 实测），即水花/水花粒子现在盖在弹丸与割草机之上。
   - 同批被抬到 Particle70/Dust75 的还有：Digger 的 DIGGER_RISE/DIGGER_DIRT（[S] `Zombie.cpp:2734,2740,2777,2781` 全是 `mRenderOrder+1`，端口 `World4Digger.cs:250,253,312,314`→70）、黑催眠粒子（[S] `Zombie.cpp:4844 mRenderOrder+1`，端口 `ActorSimulation.cs:1131`→70/75）、Zamboni 轮胎/爆炸（[S] `Zombie.cpp:6512,6535,6547,8580,9266 mRenderOrder+1`，端口 `ActorSimulation.cs:624` 等→70）、冰陷阱释放 `AddAttachedParticle`（[S] `Zombie.cpp:4623,8931`，端口 `ActorSimulation.cs:289`→70）、Zamboni 附着烟（[S] `Zombie.cpp:6550,7873,7893 AddAttachedParticle`，端口 `PlantZombieActors.World3R116/117`→Dust75）。这些源版全部在僵尸带（303005/附着=body），不是 307000。注：TangleKelp 自身死亡水花 `Plant.cpp:1248` 用的是 PARTICLE 307000、Squash 落水 `Plant.cpp:1556` 是 mRenderOrder(已改307000)+1，这两处 70 是对的；错的是经 `Zombie::PoolSplash` 的 target 分支（`TangleKelpComponent.cs:226` 同时错）。
   - 即：Round30 把「旧 row*10+1（僵尸体槽）」与「旧 data offset 2（压缩粒子槽）」一律当日志偏移送到 70/75；只有前者源版确实是僵尸带，后者才可能是 307000。这是本轮最重要的判 FAIL 依据。

2. **R15-M04 [新 FAIL，高] stride100 只扩了 row 公式，旧「全局/顶层 z」常数没迁移；它们现在都落在 row0 带内或更低，被 row1+ 的普通 actor 盖住。** 同一根因的 6 个实测点：
   - **(a) 顶层粒子钳位仍是 64**：`Actor.cs:823-824 ParticleCanvasZ => zIndex>=ZOrder.UiBottom(100000) ? 64 : z`，而 `LevelLayerZ.CursorPreview/Fog` 已变 591。Plantern P_26（`actors.json:3094 particleZIndex 500001`=[S] `Plant.cpp:413-426 RENDER_LAYER_FOG+1`）在 4-1 row2 实测：真实节点 `ParticleEffect_lantern_shine_0` **local z64、因挂在 Actor_P_26_63 下 eff=269**，< row3 plant eff305（`r15_probe43b G_LANTERN/G2`）；Jack-in-the-box 400000 同样被钳 64（G3 静态 `ParticleCanvasZ(400000)=64`）。源 500001 应在所有 row actor 之上（本轮 FOG=591）。
   - **(b) 种植土 / 水池种植 / Puff 轨迹三个顶层粒子层仍是 45**：`LevelScene.cs:800,809,819`。1-3 真实 `TryPlant(SUNFLOWER,4,row3)` 后 `rt.PlantingParticles.RenderItems.Count=8`，`PlantingParticles` 节点 **z45 eff50**，< 新植物 row3 **z300 eff305**（H1/H2）。[S] `Board.cpp:2090,2095 PARTICLE_PLANTING/POOL at RENDER_LAYER_TOP 400000`、`Projectile.cpp:134 trail 400000`。
   - **(c) Vasebreaker 锤子层 z55**：`LevelScene.ScaryPotter.cs:105`。4-5 真实开局：`_scaryPotterMalletLayer` **z55 eff60** < `ScaryPotLayer_1` **z97 eff102**（I1）。[S] `Challenge.cpp:3809 AddReanimation(..., RENDER_LAYER_TOP, REANIM_HAMMER)`；老 stride 下 55 在 row5 上沿，现在低于 row1+ 全部 actor/壶。
   - **(d) WalkIntoHouse actor 仍硬写旧值 21**：`LevelScene.cs:1698 actor.ZIndex = 2*10+1;` 在 `actor.SyncVisualFrame()`（同步为 210）之后覆盖。fresh 1-1 en selftest 的同一份日志里：`LevelScene.SelfTests.cs:1584` 期望 **RowBandZ.ZombieBody(2)=210** 的 "WalkIntoHouse forces row2/y250/z21" **PASS**，随后 `:1628`、`:1646` 仍断言 `houseActor.ZIndex == 21` 也 **PASS**（`runs/r15_self11/run.log`）——两者只能分别对应「visible 前」与「line1698 覆盖后」，直接证明 line1698 没迁移。覆盖后 actor 在 `HouseEntryClip`（z0, EntityLayer 下）eff=5+21=26，< row1 plant eff105、< row2 plant eff205。[S] `Zombie.cpp:9641 WalkIntoHouse; :9657 mRenderOrder = MakeRenderOrder(RENDER_LAYER_ZOMBIE,2,0)`。另有 `LevelScene.cs:734 HouseDoorTopLayer ZIndex=29` 也是旧 row2 上沿，现在 < row1 plant 100。
   - **(e) 1-0 Intro10 立体场景弹丸层 z44 未适配**：`Intro10Scene.cs:168-172 _projectileLayer ZIndex=44`（EntityRoot5 → **eff49**），但 1-0 预置的 P_01 在 row1/2/3、Z_01 在 row0/1/2/4/5（INTRO10 selftest 日志）；演员经 `Actor.SyncVisualFrame→RowBandZ` 已是 205/305…，row1 plant eff105 > 弹丸层49，故 1-0 里所有 row1+ 植物/僵尸都把豌豆盖在下面。`Intro10Scene.cs:704` 自检仍用旧公式 `++5+maxGridY*10` 算 `maxShooterActorEffZ=40`，于是 `projectileEffZ=49>40` 假绿（`runs/r15_intro10_self/run.log`）。
   - **(f) 数据里旧绝对 z 44/45 仍直接传入**：`NightPlantComponents.cs:324,480`（blast/detonationParticleZIndex=45，含 P_05 proximityMine/P_03 fuse/P_16 doomBlast）、`RowAreaAttackComponent.cs:68 cloudParticleZIndex 45`、`PlantZombieActors.cs:976,987 detonationParticleZIndex 45`、`ExplosionFx.cs:22 PowieZIndex=45`、`actorDefinitions` 的 `chewFeedback.particleZIndex=44`（Wallnut）。老 stride 下它们约在 row4/5 上沿；现在作为 EntityLayer 直接子节点 eff50，< row1+ 全部 actor。此条为静态代码+数据，未另跑真实爆炸探针。
   - 说明：这些是「旧顶层压缩本来就对 row4/5/UI 不严格」的沿用值；Round30 未把它们迁到新的 `HighestBoardZ(590)/CursorPreview(591)/TopUi(592)` 体系，使其从「近似顶层」退化为「低于绝大多数行」，属于本轮重构直接导致的新回归（d/e 为旧值原本正确、纯新回归）。

**旧 FAIL（与基线相同，非本轮引入，仅记账）**：1-1 `--selftest --level=1-1` 在 en 下 HEAD 与 base(161142f) 都是 `passes=237 failures=2`（两条 AwardScreen 本地化 copy 检查）；Intro10 selftest HEAD 与 base 都是 `passes=31 failures=1`（`live pea ground shadows ... projectiles=0 shadowItems=0`，时点性）。见 §4。

## 1. 本轮 fresh 实跑（本席实跑；未引用作者 PASS 行）

| 检查 | 实测结果 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| 主仓 git | HEAD `8a9dfb068a7e…`，`git status --short` 空 | 本会话 |
| 主仓 build | `dotnet build PVZGodotZP.sln -c Debug` exit0，**0 errors**（76 warnings 旧） | `work/r15mech/build-main.log` |
| 主仓 Core 全量 | `dotnet test --no-build` exit0 **1878 passed / 0 failed / 0 skipped** | `work/r15mech/core-main.log` |
| 独立 `R15MechanismAuditProbe` 800×600 | **25 PASS / 5 FAIL**，exit1；FAIL=F1,F2,G2,H2,I1 | `runs/r15_probe43b/run.log`（`R15MECH SUMMARY … pass=25 fail=5`） |
| 独立 `R15MechanismAuditProbe` 1280×720 -Wide | **25 PASS / 5 FAIL**，exit1；逐条 FAIL 与 43b 同值 | `runs/r15_probe169b/run.log` |
| 独立探针首版 `r15_probe43` | 19/6 aborted —— 是**本席探针**把 projectile **相对 z206** 当 effective、把跨 row 的 Backup（row3 z310）与 row2 lead 直接比、walker ai=false 不触发 CHECKPOOL、1-1 无 SUNFLOWER 卡；已改探针为 effective 比较/同行比较/ai=true/1-3，**不计产品 FAIL** | `runs/r15_probe43/run.log` |
| 1-1 selftest en（HEAD） | exit1，**passes=237 failures=2**（AwardScreen CN/EN copy） | `runs/r15_self11/run.log` |
| 1-1 selftest en（base 161142f work 副本） | exit1，**passes=237 failures=2**，同样两条 → 旧/环境性 | `runs/r15_self11_base/run.log` |
| Intro10 selftest（HEAD 800×600） | exit1，**passes=31 failures=1**：`live pea ground shadows … projectiles=0` | `runs/r15_intro10_self/run.log` |
| Intro10 selftest（base 161142f） | exit1，**31/1 同一条** → 旧 FAIL，与本轮无关 | `runs/r15_intro10_base/run.log` |
| work 副本 build | HEAD 副本与 base 副本均 exit0 | `work/r15mech/build-repo.log`、`build-repo-base.log` |
| 官方旧 z 探针（800×600，主仓，`work/r142-chooser-rerun.ps1 -NoBuild`，本席） | R134 **101/0**；R139 **160/0**；R60 **54/0**；R92 **19/0**；AshR40 **43/0**；R122Approx **40/0**；R122ZombieAnim **164/0**；R156 **33/0**；PlantsR24 **169/0**；全部 exit0 | `runs/r15_r134projectilerowlayer43`、`r15_r139healthoverlay43`、`r15_r60layers43`、`r15_r92gravecoin43`、`r15_ashr4043`、`r15_r122approxfollowup43`、`r15_r122zombieanimaudit43`、`r15_r156bowlinglayer43`、`r15_plantsr2443` 的 `run.log` |

**未跑/不宣称**：本轮时间收敛，R124 / R116World3Snorkel / R118ResidualB / GraveRiseR65 / R164 / R131 / R120 / R151 / R161 / R162 / R163 / R141Fog / R142Chooser / R127 / R153 / R155 / R159 / R160 的 16:9 与复跑未由本席完成（批跑在 R124 处被终止）；CoordinateGate / LevelIdGate / validate-data / capability / save-golden 未重跑；音频探针（R141Audio / AudioRngR45 / FoleyLiveProgressR50 等）未重跑。**Round30 production diff（`161142f..8744665 -- src`）不含任何 Audio/PlayCue/PlaySfx/Sound/Rng 行**（本席 git diff 过滤实测为空），故本轮不能声称新的音频回归，也不能给 fresh 音频 PASS。

## 2. R14 指定修复验证（全部 PASS）

独立探针 `R15MechanismAuditProbe`（work-only）复做 RL14 的 C/D/E 场景，期望改成 stride100：

| 项 | 实测（相对 EntityLayer；effective=+EntityRoot5） | 判定 |
| --- | --- | --- |
| K1/K2/K3 规则 | Stride100；row2：ice190<crater194<grave197<plant200<ordinary210<head211<dancerHead212<dancerBody213<dancerArm214<hit245<proj250<mower260<particle270<dust275<plantHP280<zombieHP282<highest285<nextIce290；HighestBoardZ590/CursorPreview=Fog591/TopUi592 | PASS |
| C1 真实 TryPlant(1-3, SUNFLOWER row2) + Z01/Z09/Z10 | plant200；ordinary body210；Dancer body213；Backup body210 | PASS（=RowBandZ） |
| C2 真实层锚 | hit layer z245（eff250）；ProjectileLayerRow_2 z206 child of controller z44（eff255）；Mower2 z260（eff265） | PASS |
| C3/C6 **R14-M01** | Dancer/Backup body eff 218/215、Dancer head eff217、Backup head eff216，均 **< hit eff250 < proj eff255 < mower eff265**（source 303007/303008/303005<305000<306000） | **FIXED** |
| C4/C5/C7 heads + 后种植物 | ordinary head211、Dancer head212、Backup head211；Dancer head>ordinary body/head、Backup body/head、old plant，< own body213；后种 SUNFLOWER 仍 200 < head212 | PASS（R13-V01/M02 原症状未回归） |
| D1/D2 **R14-M02** 真实 Z_09 snap guard350 召 4 Z_10 | followers 25..28：row1 z110、row3 z310、row2 z210、row2 z210，全部 `RowBandZ.ZombieBody(row)`（不是 213） | **FIXED** |
| D3/D4/D5 | lead body213>同行 Backup210；lead head212>同行 Backup body210、>Backup head211（=RowBandZ.ZombieLimb）；跨 row row3 Backup310>row2 lead213 正是源 row*10000 顺序（RL14 的 D3 用 all 比较跨 row 自身过严，本席只断言同行） | **FIXED** |
| E1/E2/E3 真实 P_18→RISING | state3 timer50 z270；eff275 > Dancer body218、Backup215；Dancer head217、Backup head216 < 275 | **FIXED** |
| R14-T1 测试期望 | `tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs:1024-1030` 已改成 IntoPool=EnteringPool+snapshot.IsMowDownPuff 断言 + Walking 51-tick 保留；不再把 INTO_POOL 期望成 ApplyDamage(Mower) 51-tick；Core 全量 1878/0 | **FIXED（test-only 关闭）** |

## 3. 新 FAIL 的可复现步骤

1. work 副本：`work/r15mech/repo`（`git archive 8a9dfb0` + 复制 .godot/assets_local）；探针 `src/Dev/R15MechanismAuditProbe.cs/.tscn`（新写，非主仓）。
2. 运行：`pwsh -File work/r15mech/r15-runner.ps1 -Tag r15_probe43b -Locale en -Resolution 800x600 -Scene res://src/Dev/R15MechanismAuditProbe.tscn -TimeoutSec 300 -Project …/work/r15mech/repo`；wide 用 `-Resolution 1280x720 -Wide`。runner 设定独立 APPDATA/LOCALAPPDATA/TEMP/PVZ_PROFILE_PATH；`--mute`；探针定时 `Engine.TimeScale=0` 自己 `rt.Step()`（确定性 seed 20261213）。
3. 结果：`R15MECH FAIL F1 … actual z=270 expected=211`、`F2 … actual=270 expected<=214`、`G2 … localZ=64 plantEff=205 lanternEff=269 row3PlantEff=305 HighestBoard=590`、`H2 … layerZ=45 layerEff=50 plantEff=305 HighestBoardEff=595`、`I1 … malletZ=55 malletEff=60 pot1Z=97 pot1Eff=102`；两个窗口逐字同值（仅 tag/wide/res 不同）。

## 4. 旧项 / 残项（不算本轮新 FAIL，但不能当 PASS）

- 1-1 selftest 在 en 的 2 条 AwardScreen 本地化 copy 失败（237/2），base 同 → 旧/环境性；作者 Round30 报告 `239/0` 本轮未复现（本轮用 en；未重跑其他 locale）。
- Intro10 selftest 的 `projectiles=0 shadowItems=0`（31/1）base 同 → 旧 FAIL；但它并不能掩盖 §0-M04(e) 的 z 假绿（`maxShooterActorZ` 仍用旧 `*10` 公式）。
- 未重跑旧主链其余探针（见 §1 未跑清单）；不据 RL14 的 PASS 宣称本轮覆盖。
- RL14 报告中 D3/D4「lead head 必须高于所有 Backup」的跨 row 断言过严（源 row*10000 先于 offset）；Round30 的 D2 断言对同行正确；本轮已纠正比较方式，不影响 RL14 R14-M02 结论（同行错槽是真实的）。
- 数据里 44/45 绝对 z 的爆炸/咀嚼粒子（§0-M04(f)）仅静态检查，未跑真实爆炸。
- 本轮未测 zh / 1920×1080 / HD / 全屏 / 高倍速；两个窗口的 25 PASS/5 FAIL 逐条同值。

## 5. 新方法 / 证据边界

- 对 HEAD 和 base(161142f) 各建 fresh `git archive` work 副本（`.godot`/`assets_local` 复制），主仓 build+Core、两套 selftest 在 base/HEAD 对照；独立探针**新写**（不是 R14 探针直接重跑），把 RL14 的 Dancer/Backup/Squash 场景扩到 stride100 期望，并新增 3-3 水池真实 Walker/Snorkel SplashEffects、4-1 真实 Plantern 粒子节点（含 parent/z 链）、1-3 真实 TryPlant row3 的 `PlantingParticles.RenderItems` + 层 z、4-5 真实 Vasebreaker mallet 层 vs ScaryPotLayer_1、以及 RowBandZ/LevelLayerZ 规则常量断言。双窗。
- [S] 依据 PvZ-Portable 源：`Zombie.cpp`（6904-6925 PoolSplash；1836 Dolphin；6914 颗粒；9641-9657 WalkIntoHouse；4623/8931 IceTrap attached；4844 mind control；2734/2777/2740 Digger；6512/6535/6547/8580/9266 Zamboni）、`Plant.cpp`（1248 TangleKelp death splash、1556 Squash 落水）、`Board.cpp`（2090/2095 planting）、`Projectile.cpp`（134 trail）、`Challenge.cpp`（3809 mallet）、`LawnMower.cpp`（102/124/264 pool splash mRenderOrder+1）、`ConstEnums.h`（RENDER_LAYER_PLANT/ZOMBIE/PROJECTILE/MOWER/PARTICLE/TOP/FOG，沿用 RL14 的 978-989 读数）。
- `docs` 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER 目录/条目索引；RL14 MECHANISM 全文；W4_REVIEW14_ROWZ_EXPANSION_R30 全文；W4_GOLDEN_RECORD_R141 全文；W4_LEVEL410_R141 目录；前 14 轮报告以 RL14 主结论为主、未逐份全文。
- 未改原版 exe、未新反编译；声音仅代码/diff 层，未人耳/波形。

## 6. 判定与修向

**整体 FAIL（R14 指定修复 PASS；R15-M03 与 R15-M04(a)-(f) 为 Round30 stride100 重构未迁移旧 z 造成的新回归，双窗同值；R14-T1 test-only 关闭）。** 不能把 Round30/32 判 PASS。

修向（未实施，本席只读）：
- 把旧 `mRenderOrder+1` / AddAttachedParticle 的 PoolSplash/Dolphin/Snorkel/Walker/TangleKelp target、Digger、mind control、Zamboni tire/explosion/smoke、IceTrap release 等从 70/75 移回僵尸带（普通 `ZombieLimb/ZombieBody`，Dancer `DancerArm`；精确 ±1 可以按既有压缩槽约定），并核对每条源调用的 mRenderOrder+offset 属于哪个源层再映射；只有源 307000/307001 的（TangleKelp 死亡水花、Squash 落水、PARTICLE_DUST_SQUASH +4 等）留在 70/75。
- 以 `LevelLayerZ.HighestBoardZ(590)/CursorPreview=Fog(591)/TopUi(592)` 重定顶层：`ParticleCanvasZ` 用 `LevelLayerZ.Fog`（或等价的 root-level），且顶层粒子不要挂到 actor 下造成 +actorZ 偏移；`PlantingParticles`/`PoolPlantingParticles`/`ProjectileTrails` 从 45 提到 board 之上（如 `HighestBoardZ+1` 类，需让它保持 < HUD）；`ScaryPotterMalletLayer` 同理；`LevelScene.cs:1698` 改 `RowBandZ.ZombieBody(2)`（并让 1628/1646 的 `==21` 断言同步，或明确 source offset0 的映射），`HouseDoorTopLayer` 29 重定；`Intro10Scene` 弹丸层/影子层按新 stride 使用 RowBandZ/顶层；数据 44/45/500001/400000/particleZOffset 等全部按源层或统一 `RowBandZ` 重映射，并给每一项补真窗断言。
- 建议补回归：上述 5 条独立探针检查（或等价官方 R 探针）在 4:3+16:9 双窗、base 旧值对照，方可再判。

## 7. 证据索引（相对 `D:/all/项目/DSH工作区`）

- 本席主仓/基线：`work/r15mech/build-main.log`、`core-main.log`、`build-repo.log`、`build-repo-base.log`；work 副本 `work/r15mech/repo`（HEAD）、`work/r15mech/repo-base`（161142f）。
- 独立探针：`work/r15mech/repo/src/Dev/R15MechanismAuditProbe.cs/.tscn`；runner `work/r15mech/r15-runner.ps1`（官方 r142 基础上仅加 `-Project/-Extra`，隔离 env 同前）。
- 探针日志：`runs/r15_probe43b/run.log`、`runs/r15_probe169b/run.log`（各 25 PASS/5 FAIL）；首版 `runs/r15_probe43/run.log`（19/6 aborted；探针自身问题，见 §1）。
- selftest：`runs/r15_self11/run.log`、`runs/r15_self11_base/run.log`（各 237/2）；`runs/r15_intro10_self/run.log`、`runs/r15_intro10_base/run.log`（各 31/1）。
- 官方旧 z 探针（本席 4:3）：`runs/r15_r134projectilerowlayer43/run.log`、`r15_r139healthoverlay43`、`r15_r60layers43`、`r15_r92gravecoin43`、`r15_ashr4043`、`r15_r122approxfollowup43`、`r15_r122zombieanimaudit43`、`r15_r156bowlinglayer43`、`r15_plantsr2443`。
- 主仓源码锚点：`src/Core/RowBandZ.cs:1-80`；`src/Level/LevelLayerZ.cs:35-58`；`src/Actors/ActorRenderOrderRules.cs:37-79`；`src/Core/ProjectileRowLayerRules.cs`；`src/Presentation/Actors/Actor.cs:823-824`；`src/Level/LevelScene.cs:734,800,809,819,1698`；`src/Level/LevelScene.SelfTests.cs:1584,1628,1646`；`src/Level/LevelScene.ScaryPotter.cs:105`；`src/Level/Intro10Scene.cs:168-172,704`；`src/Level/ActorSceneBridge.cs:369`（还有未迁移的 `5 + row*10` 预赋）；`src/Actors/WalkerComponent.cs:770`、`SnorkelComponent.cs:221,224,285,288`、`DolphinRiderComponent.cs:202,205,314,317,410,413`、`TangleKelpComponent.cs:226,229`、`World4Digger.cs:250,253,312,314`、`ActorSimulation.cs:289,624,1131`、`NightPlantComponents.cs:324,480`、`RowAreaAttackComponent.cs:68`、`PlantZombieActors.cs:143,976,987`、`ExplosionFx.cs:22`。
- 测试锚点：`tests/PVZGodotZP.Core.Tests/W4BurnDieNoLootBobsledR164Tests.cs:998-1030`（R14-T1）；同文件 1035+ 的 R13_V01_M02 用例已用 RowBandZ 期望（本轮 Core 1878/0 通过）。
