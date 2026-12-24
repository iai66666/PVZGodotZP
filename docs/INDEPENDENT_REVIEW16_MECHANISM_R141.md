# W4 独立验证 #16 — 原版等价 / 机制 / 音频派（R141）

> Timeline：`tree=tree-cfd2d76d909797a1`；`task=independent-review`（fresh 第十六轮，成员 `w4-review16-mechanism`）。
> 项目：`D:/all/项目/PVZGodotZP`。受审快照：`HEAD=dc5efa5540de4d6255f507e2359269d17f19adc0`（Round34：TOP/Intro/house/M03 第15轮修复）。开工 `git status --porcelain` 为空。
> 只读边界：未改 production/test、未 commit；主仓唯一新增为本文件 `docs/INDEPENDENT_REVIEW16_MECHANISM_R141.md`。独立探针/runner/日志只在 `D:/all/项目/DSH工作区/work/r16mech/` 与 `runs/r16*`。
> 记号：`[S]`=`D:/all/项目/DSH工作区/work/pvz_research/_src/PvZ-Portable/src`；`[P]`=本席本轮 fresh 隔离 profile 真窗实跑；`[W]`=只在 work-only 副本 `work/r16mech/repo`（`git archive HEAD` + 复制 `.godot`/`assets_local`）新增的独立探针 `R16MechanismAuditProbe`；`[D]`=读本仓源码/数据。未运行原版 exe、未新反编译。

## 0. 结论（先给 lead）

**整体 FAIL。Round34 对第15轮指定的 TOP / Intro / house / M03 修复，经 fresh 源码对照和双窗真窗独立探针，绝大部分成立（独立探针 800×600 与 1280×720 各 17 PASS / 3 FAIL，逐条同值）；但 TOP 迁移仍漏了一条真实生产路径，且 Round34 对 mower Puff 的统一改槽给 lead Dancer 引入了新的真实跨层回归。** 3 条 FAIL 是 2 个缺陷（R16-M01 两条断言；R16-M02 一条）：

1. **R16-M01 [新/旧 FAIL 未闭合，高] `ExplosionFx.SpawnPowie`（仅 1-5 Wall-nut Bowling 的 EXPLODE_O_NUT 爆炸）绕过 `Actor.ParticleCanvasZ`，仍用旧 z45 → 相对 entityLayer、eff50。**
   - `[S]` `Plant.cpp:2406-2418` 的 `SEED_EXPLODE_O_NUT` 分支（`:2413`）为 `AddPvzpParticle(aPosX,aPosY,RENDER_LAYER_TOP, PARTICLE_POWIE)`，`RENDER_LAYER_TOP=400000`，必须高于整块板（同 `:4317` 的通用 Powie）。
   - `[D]` 端口唯一生产调用 `src/Level/LevelRuntime.Modes.cs:453-457`：`ExplosionFx.SpawnPowie(fxLayer, cx, cy, ..., actorHost, seed)` 不传 z。`src/Presentation/Actors/ExplosionFx.cs:22` 仍是 `PowieZIndex=45`，`:32` 直接 `new ParticleEffectNode { Name="ParticleEffect_powie", ZIndex = zIndex }`（无 `ParticleCanvasZ`、无 `ZAsRelative=false`），所以不受 Round34 的 PCZ→591 修复影响。
   - `[P]` 两个真窗实测：1-5 Battle 中直接调真实 API → `z=45 eff=50 rel=True parent=EntityLayer`；再走**真实 EXPLODE_O_NUT 碰撞**（conveyor.AddCard → SelectBattleCard → TryPlantSelected(1,0)，有 `LEVEL bowling explode x=276.0 y=120.0 row=0`、cues `cherrybomb`/`sfx:bowlingimpact2.ogg`）→ Powie 节点同样 `z=45 eff=50 rel=True`（guard=58）。50 < HighestBoard590，也 < row1 plant105 / 同行 projectile55 等，与 `[S]` RENDER_LAYER_TOP 相反。
   - 对照：同探针的普通 CherryBomb P_03 Powie 已改为 `z=591 eff=591 rel=false`（T4 PASS），说明修复只覆盖了走 `Actor.ParticleCanvasZ(400000)` 的路径，`ExplosionFx` 这条遗留直构路径被漏掉。`Actor.ParticleCanvasZ(45)` 已是 591，但 `ExplosionFx` 没有调用它。
   - 修向（未实施）：`ExplosionFx.SpawnPowie` 经 `Actor.ParticleCanvasZ(zIndex)` 且 top 时 `ZAsRelative=false`（或直接以 TopParticle 绝对 z 创建）；给 R156/R164 类探针补真 1-5 Explode-o-nut Powie 的 z 断言。

2. **R16-M02 [Round34 新回归，中] `LevelRuntime.Mowers.MowZombie` 的 Puff 分支把固定 slot12/11 用到 lead Dancer：Puff 212 / mower_cloud 211，低于 Dancer body213 与 arm214；源版是 body+2=303010 / body+1=303009，应在自己 body/arm 之上。**
   - `[S]` `Zombie.cpp:651-653` 的 `ZOMBIE_DANCER` `aRenderOffset=8` → `mRenderOrder=ZOMBIE(303000)+row*10000+8`（body 303008）。`Zombie.cpp:8586-8601` 的 Puff 表**包含 `PHASE_ZOMBIE_DYING`**；`:8603` `AddReanimation(..., mRenderOrder + 2, REANIM_PUFF)` = 303010；`:8605` `PARTICLE_MOWER_CLOUD` = 303009。即 Puff/cloud 高于 Dancer 自身 body(303008) 与 hand/arm(303009)。
   - `[D]` `src/Level/LevelRuntime.Mowers.cs:428`（Puff）用 `RowBandZ.At(snapshot.Row, RowBandZ.ZombieLimbSlot + 1)`（普通 = 12），`:431`（mower_cloud）用 `RowBandZ.At(snapshot.Row, RowBandZ.ZombieLimbSlot)`（普通 = 11），对所有 snapshot 一视同仁。`ActorSnapshot` 路径没有 Dancer 判别。`RowBandZ.DancerBodySlot=13`、`DancerArmSlot=14`（`src/Core/RowBandZ.cs:37-38`）：压缩等价的 Dancer Puff 应为 slot15=215、cloud 为 slot14=214。
   - `[P]` 真 1-3：触发 running mower（W0），在 `MowerX+160`=x140.0037 生成真 lead Dancer Z_09；`ApplyDamage(5000)` 后 `phase=Dying, IsAlive=false, body z=213/eff218`（W1 PASS）；running mower 立即走 Puff 分支杀死（guard56, killed=1, removed=True）。实测 **Puff `z=212 eff=217 rel=True`、mower_cloud `z=211 eff=216 rel=True`（两者都已实际生成，不是未触发）**，均低于刚刚的 Dancer body 213/eff218。
   - 这是 Round34 `Mowers.cs` 改槽引入：Round30 后这两个原为 `RowBandZ.Particle/Dust`(70/75，高于 Dancer)；Round34 为修普通僵尸的 `mRenderOrder+2/+1` 把它固定到普通槽，却没按 Dancer body 13 偏移。作者在 `W4_REVIEW15_TOP_HOUSE_EFFECTZ_R34.md:46` 自述了该限制，但源证据与真窗都说明它是可达的真实顺序错误（dying lead Dancer 被 running mower 撞上）。
   - 修向（未实施）：从 snapshot 的 ActorId/ActorId→ActorDefinition 判断 lead Dancer，Puff 用 `DancerBodySlot+2`、cloud 用 `DancerBodySlot+1`（或基于 `DancerArm` 的 +1），普通仍用 body10+2/+1（当前 12/11）；补 dying Dancer × running mower 的双窗 z 回归。

## 1. 本轮 fresh 实跑（本席实跑；不引用作者 PASS 行）

| 检查 | 实测结果 | 证据（相对 `D:/all/项目/DSH工作区`） |
| --- | --- | --- |
| 主仓 git | HEAD `dc5efa5…`，开工 `git status --porcelain` 空 | 本会话 |
| 主仓 build | `dotnet build PVZGodotZP.sln -c Debug` exit0，0 errors | `work/r16mech/build.log` |
| 主仓 Core 全量 | exit0，**1878 passed / 0 failed / 0 skipped** | `work/r16mech/core.log` |
| 官方 R164BurnReview5Probe | **85 PASS / 0 FAIL** 800×600；**85 PASS / 0 FAIL** 1280×720 -Wide，均 exit0 | `runs/r16mech_r164_43/run.log`、`runs/r16mech_r164_169/run.log` |
| 官方 R131HitFxLayerProbe | 4:3 **103 PASS / 0 FAIL** exit0 | `runs/r16mech_r131_43/run.log` |
| 官方 R134ProjectileRowLayerProbe | 4:3 **101 PASS / 0 FAIL** exit0 | `runs/r16mech_r134_43/run.log` |
| 独立 `R16MechanismAuditProbe` | 800×600 **17 PASS / 3 FAIL**；1280×720 -Wide **17 PASS / 3 FAIL**，双窗 FAIL 同为 X1,X2,W2 | `runs/r16_probe43b/run.log`、`runs/r16_probe169/run.log`（`R16MECH SUMMARY … pass=17 fail=3`） |
| validate-data（隔离 headless） | exit0：levels=50 plants=49 zombies=33 waveTable=50 actors=82 … **crossIssues=0** | `work/r16mech/validate-data.log` |
| 1-1 selftest（隔离 headless, zh-Hans 默认） | exit0 **passes=239 failures=0** | `work/r16mech/selftest11.log` |
| Intro10 selftest（隔离 headless） | exit1 **passes=31 failures=1**；唯一 FAIL 仍是既有的 `live pea ground shadows … projectiles=0 shadowItems=0`；新 z 检查 PASS：`projectileEffZ=555 maxShooterActorEffZ=305 maxActorEffZ=515 overlayForegroundMinZ=591 foregroundCount=5` | `work/r16mech/intro10-selftest.log` |
| CoordinateGate / LevelIdGate | exit0 PASS 190 files / PASS 171 files | `work/r16mech/coordinate.log`、`levelid.log` |
| capability --check | exit0 capability report is current | `work/r16mech/capability.log` |
| R141AudioProbe（4:3 真窗，WASAPI） | **67 checks / 0 fails** exit0 | `runs/r16mech_audio141/run.log`、`probe-result.json` |
| AudioRngR45Probe（4:3 真窗） | **33 checks / 0 failures** exit0 | `runs/r16mech_audiorng45/run.log` |

**未跑/不宣称**：save-golden/golden 未由本席重跑；R131/R134 只跑 4:3（R164 双窗）；未跑 HD/zh/1920×1080/全屏/高倍速长跑、R107/R141Fog/R155/R151/R161/R162/R163 等旧探针；未对原版 exe/人耳/波形；Intro10 未拍可见窗截图（只有真 overlay selftest 的 z 数值）。

## 2. Round34 指定修复的正面核验（17 条 PASS）

| 项 | 实测（相对 EntityRoot） | 判定 |
| --- | --- | --- |
| T1 TOP 层 | PlantingParticles/PoolPlantingParticles/ProjectileTrailParticles：EntityRoot 子节点，rel586 → **eff591**，> HighestBoard590 < TopUi592 | PASS（R15-V01/D01 闭合） |
| T2 Sod | SodRollLayer / SodParticles root rel591，roll 先于 particles 入树（源 400000/400001） | PASS |
| T3 真 4-1 Plantern P_26 | 真实 `ParticleEffect_lantern_shine_*` **z=591，ZAsRelative=false，eff591**，parent=Actor_P_26 但绝对值不继承 → 高于 row2 plant/全板；p26 z200 | PASS（R15-M04a 闭合） |
| T4 真 CherryBomb P_03@row2 | guard=101，真实 `ParticleEffect_powie_*` **z=591 rel=false eff591** > ctrl P_01 eff205 > HighestBoard590；ctrl rel200 | PASS（R15-V01f 闭合；与 R16-M01 的 ExplodeFx 缺陷形成对照） |
| T5 真 4-5 Vasebreaker | `ScaryPotterMalletLayer` rel586 **eff591** > `ScaryPotLayer_1` eff102（不是旧55） | PASS（R15-V01 mallet 闭合） |
| K2 PCZ | `ParticleCanvasZ(400000)=591`、`(500001)=591`、`(45)=591`、`(44)=591`；`PCZ(50)=50`、`(70)=70`、`(250)=250`、`IsTopCanvasParticleZ(50/70)=false` | PASS（row 相对粒子未被误抬） |
| H1 真 1-1 house entry | SpawnHouseEntryZombieForTest→步到 HouseEntryTicks=1610、Visible=true：actor child HouseEntryClip，**rel205 eff210** > row2 P_01 eff205，< ordinary row2 body eff215；循环结束无 21 覆盖 | PASS（R15-V02 actor 闭合） |
| H2 HouseDoorTopLayer | **rel299 eff304** > row2 highest eff290、> row3 grave eff302、< row3 plant eff305 | PASS（R15-V02 door 闭合） |
| P0/P1/P2 真 3-3 水池 | row2 是 Pool；真 Walker Z_01 入池 **Splash z=211**（guard=2）；真 Snorkel Z_12 入池 **Splash z=211**（guard=124/100, IntoPool）；均 = `RowBandZ.ZombieLimb(2)` 且 < hit245/proj250/mower260，旧值 270 已消失 | PASS（R15-M03 真实两条闭合） |
| K1/K3 静态规则 | TopParticle=591=TopParticleLocal+5，TopUi592，HouseEntryZombieSlot5，ZombieLimbSlot11；211 < 245 < 250 < 260 < 270 < 590；house 205 > plant200 < ordinary210 | PASS |
| M03 其余调用（静态/回归） | `ActorRenderOrderRules.ZombieEffectZ`（src/Actors/ActorRenderOrderRules.cs:61-63；ordinary body10+offset，lead Dancer body13+offset）已用于 Walker/Snorkel/Dolphin/TangleKelp/World4Digger/World4Pogo/World3TallNut/ActorSimulation(284/624/1131)/World3R117/World3R116-117 smoke 等；attached offset0；Core 1878/0（测试期望已改 ZombieEffectZ/TOP 数据）。仅真窗动态复测 Walker/Snorkel 两条，其他按 diff/源码静态核对，未逐个真窗触发 | PASS（已核范围） |
| Intro10 | selftest z 检查 PASS：projectileEffZ=555（=5+550）> maxShooter305、maxActor515，< overlay foreground min591（5 个孩子 >=591）。源 `Intro10Scene.cs:173` + `RaiseForegroundAbove(LevelLayerZ.HighestBoardZ+1)`(:225)；ProjectileLayer 单层 550 不再是44 | PASS（R15-D01/M04e z 层面闭合） |
| 音频/RNG 边界 | Round34 src diff 无新增 `Audio./PlayCue/PlaySfx/NextRandom/Rng` 行（本席过滤=空）；fresh R141Audio 67/0（真实 WASAPI）、AudioRng45 33/0；Core 1878/0 | 本轮无音频回归证据；不能据此扩称未跑音频全矩阵 |

## 3. 新 FAIL 的可复现步骤（只读、work-only）

1. 副本：`work/r16mech/repo`（`git archive dc5efa5` + 复制 `.godot`、`assets_local`，不改主仓）；新增 `src/Dev/R16MechanismAuditProbe.cs/.tscn` + build 0 error。
2. 运行：`pwsh -NoProfile -File work/r16mech/r16-runner.ps1 -Tag <新名> -Locale en -Resolution 800x600|1280x720 [-Wide] -Scene res://src/Dev/R16MechanismAuditProbe.tscn -TimeoutSec 300 -NoBuild -Project D:\all\项目\DSH工作区\work\r16mech\repo`。该 runner 是 r15 runner 的副本，隔离 APPDATA/LOCALAPPDATA/TEMP/PVZ_PROFILE_PATH，`--mute`；探针 `Engine.TimeScale=0`、seed 20261213、手工 `rt.Step()`；有效 z 按 Godot `ZAsRelative=false` 停止继承父 z 计算（与 R156 一致）。
3. `runs/r16_probe43b/run.log` 与 `runs/r16_probe169/run.log` 直接证据（两窗同值）：
   - `R16MECH X_DIRECT fxLayer=z=0 eff=5 rel=True parent=EntityRoot … node=z=45 eff=50 rel=True parent=EntityLayer …`
   - `R16MECH FAIL X1 … actual relative45 eff50 … expected=591 rel=false`；`FAIL X2 … guard=58 node=z=45 eff=50 rel=True parent=EntityLayer`（真实碰撞 `LEVEL bowling explode x=276.0 y=120.0 row=0` 已在同 log）
   - `R16MECH W_MOWER guard=56 killed=1 removed=True state=hp=0 phase=Dead … puff=z=212 eff=217 rel=True parent=EntityLayer … cloud=z=211 eff=216 rel=True parent=EntityLayer … dBodyZ=213 expectedSourceSlot=215`
   - `R16MECH FAIL W2 … expected(puff,cloud)=(215,214) dBodyZ=213 PuffExists=True cloudExists=True`
4. 透明说明：首版 `runs/r16_probe43/run.log` 为 16/4，两个 FAIL 是**本席探针夹具错**已修正、不计产品：(a) T4 在 CherryBomb 生成后设 AiEnabled=false 阻止 fuse 推进 → 去掉该设置后 guard=101 过；(b) X2 直构 Powie 先占了 `ParticleEffect_powie` 名字，真实碰撞节点被 Godot 自动改名，原按精确名找不到 → 改按 `ParticleEffectNode.State.Name=="powie"` 且排除直构引用后 guard=58 找到，得到 X2 真 FAIL。

## 4. 旧项 / 残项（不算本轮新 FAIL，但不能当 PASS）

- Intro10 selftest `live pea ground shadows … projectiles=0 shadowItems=0` 仍 31/1；RL15 已记录 base 同项（31/1），属旧/环境性，不遮掩 z 检查已 PASS。
- RL15 的 R15-M03/M04(a-f)/V01/V02/D01 在已测范围全部消失（见 §2）。R16-M01 属**同根旧值未迁完**：Round34 修了 PCZ/数据/Actor 事件，却漏 `ExplosionFx` 直构；所以不能把 RL15 的 TOP 类整体判已闭合。
- R16-M02 作者已在 Round34 报告 `:46` 披露 “Dancer mower-puff +2 … not separately represented”，但它并非仅理论：命中的 `!IsAlive` dying Dancer 是真实可达路径，Port 把本来高于 Dancer 的 Puff/cloud 改为低于它，且不是源版顺序，必须修而不能当 residual 关闭。
- 其余 RL15 提过、但本席没有真窗复测的：Digger/Zamboni/IceTrap release/mind-control/TangleKelp/attached smoke 的 z（仅读 diff、调用点与 Core 测试 1878/0）；R141Fog、R155、R151、R161/R162/R163、R107 等未跑；R131/R134 16:9 未跑；golden/save-golden/capability 的 golden 部分未跑。
- 本席未跑原版 exe/逐帧录像；音频只到 CueLog/真实音频驱动探针层，未人耳/波形。

## 5. 新方法 / 证据索引

- 新方法：与 RL15 探针分开的 **fresh** `R16MechanismAuditProbe`；双窗 (800×600 / 1280×720 wide) 各跑完整；用真 4-1 Plantern/CherryBomb 的 ParticleEffectNode 真实 ZIndex 与 `ZAsRelative=false`；真 4-5 mallet；真 3-3 walker+snorkel SplashEffects；真 1-5 WallnutBowlingActive 下 **API 直调 + conveyor.EXPLODE_O_NUT 真实碰撞** 双证据（不靠作者断言）；真 1-3 running mower 对 `ApplyDamage` 后 Dying lead Dancer 的 Puff/cloud 节点；并做 Round34 diff 的 audio/RNG 行过滤。
- 本席日志/产物：`work/r16mech/build.log`、`core.log`、`probe-build.log`、`validate-data.log`、`selftest11.log`、`intro10-selftest.log`、`coordinate.log`、`levelid.log`、`capability.log`；`work/r16mech/repo/src/Dev/R16MechanismAuditProbe.cs/.tscn`；`work/r16mech/r16-runner.ps1`；`runs/r16_probe43b/run.log`、`runs/r16_probe169/run.log`；官方 `runs/r16mech_r164_{43,169}/run.log`、`runs/r16mech_r131_43/run.log`、`runs/r16mech_r134_43/run.log`；音频 `runs/r16mech_audio141/run.log`、`runs/r16mech_audiorng45/run.log`。
- [S] 锚点（`work/pvz_research/_src/PvZ-Portable/src`）：`Lawn/Plant.cpp:2406-2418`（EXPLODE_O_NUT→`:2413` TOP POWIE）、`:4317`（通类 Powie TOP）、`Lawn/Zombie.cpp:651-653`（Dancer offset8）、`:8586-8605`（MowDown Puff 表含 DYING；Puff +2 / cloud +1）、`:8183-8188`（SetRow→offset4）、`:6904-6925`（PoolSplash +1）；`ConstEnums.h` RENDER_LAYER_TOP=400000 / ZOMBIE=303000。
- 端口锚点：`src/Presentation/Actors/ExplosionFx.cs:22,27,32`；`src/Level/LevelRuntime.Modes.cs:441-457`（`:455` 调用）；`src/Level/LevelRuntime.Mowers.cs:405,428,431`；`src/Core/RowBandZ.cs:33,35,37-38,51`；`src/Actors/ActorRenderOrderRules.cs:57-63`；`src/Level/LevelLayerZ.cs:62-63`；`src/Level/LevelScene.cs:734,800,809,819,858,865,1687-1700`；`src/Presentation/Actors/Actor.cs:772,801,826-830`；`src/Level/Intro10Scene.cs:173,225,726-740`；`src/UI/Startup/StartupIntroOverlay.cs:191`；`src/Level/LevelScene.ScaryPotter.cs:105`。
