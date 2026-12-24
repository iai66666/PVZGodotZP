# W5-M1 第二十五轮独立验证 — 视觉 / 坐标 / 宽屏（R141）

> 验证者：fresh `w5-review25-visual`（第二十五轮视觉只读席；未参与 R49–R87 制作，也未参与前二十四轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review25`。
> 项目：`D:\all\项目\PVZGodotZP`。审定 HEAD=`475280b38c7ed617c81b8be90bc83873abacd03e`（`475280b`，R87 common Plant::Fire pot originY）。开工 `git status --short` 为空；本席未改 production/test、未 commit，只在仓库内新增本文件。独立探针/日志在仓库外 `D:\all\项目\DSH工作区\work\w5-review25-visual-r141`、`work\runs\w5rev25vis_*`。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 已读：`FIDELITY_GATES.md` 全文；`USER_BUG_LEDGER_W1_W3.md` §1、§6 V0–V9 全文及 A/F 底账；`WORLD5_SCOPE.md` §0–§3.3；`W5_M1_R49..R87.md` 各轮标题/修法/残余，R84–R87 全文；前 24 轮三审 `INDEPENDENT_W5_M1_REVIEW{,2..24}_{VISUAL,MECH,DATA}_R141.md` 各份结论/FAIL/证据索引，精读 R24 三份与 R19–R23 VISUAL。
> 执行边界：只做了官方 R49 双窗 fresh、仓外独立探针双窗、源码/数据核对；未跑 Core/golden/selftest/validate-data/capability/CoordinateGate/LevelIdGate/旧探针/HD/全屏/中文/1920，均不计 PASS。

## 0. 结论（先给 lead）

**FAIL（第二十五轮视觉 / 坐标 / 宽屏席）— 2 个新 FAIL，均为 SnowPea 的专属粒子在大关 5-1 真窗中完全缺失（`REVIEW25-VIS-01`、`REVIEW25-VIS-02`，低；G3/G6）。**

R87 的 REVIEW24-VIS-01 修法本身在双窗独立复验成立：8 个 5-1 日间活跃的 chooser 射手真卡、真预置盆、真 `rt.Step`+真实 `SyncVisualFrame`；Pea/Repeater/SnowPea/Threepeater(含顶行越界补偿弹)/Cactus/SplitPea 前后两头/Cabbage 的每个实际弹体均 `spawnY = baseY − 5`（Cabbage 只一次），Starfruit 5 向均保持 `actorY+25` 无 −5。两窗逐项相同。

但同一条 `Plant::Fire` 尾段紧接的 SnowPea 枪口粒子 `PARTICLE_SNOWPEA_PUFF`（PvZ `Plant.cpp:4663-4667`）在项目里没有数据、没有事件、没有节点；SnowPea 弹体的 `SnowPeaTrail`（PvZ `Projectile.cpp:118-122`）也一样没有字段、没有 particle system、没有活动 trail。两者不是可选项：原版对每次 SnowPea 射击/每个 SnowPea 弹体无条件添加，对应原版 Particle JSON 均有真实 20 tick emitter。两条是不同源调用点/不同生命周期，分别记账。

| 本轮 fresh 检查（HEAD 475280b） | 结果 | 证据（除注明外相对 `D:\all\项目\DSH工作区\`） |
| --- | --- | --- |
| 官方 `R49W5M1Probe` 800×600 | exit0；**134 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev25vis_r49_800\run.log:535,536,2080,2661`；R87 :2067-2072 |
| 官方 `R49W5M1Probe` 1280×720 Wide | exit0；**134 pass / 0 fail**；同 digest；同 R87 值 | `runs\w5rev25vis_r49_1280\run.log:535,536,2080,2658`；R87 :2067-2072 |
| 仓外新探针 `W5Review25VisualProbe` 800×600 | exit1；**31 pass / 2 fail**（2 fail 即两条新问题；R87 出膛全 PASS） | `work\runs\w5rev25vis_p800b\run.log:14,163,194,198,264,260-261,334` |
| 同探针 1280×720 Wide | exit1；**31 pass / 2 fail**，与 800 逐值同；visible=1066×600 offset=(133,0) | `work\runs\w5rev25vis_p1280b\run.log:14,163,194,198,264,260-261,334` |
| **新 FAIL** | **2：REVIEW25-VIS-01、REVIEW25-VIS-02** | §3 |

## 1. 官方 R49 双窗与 R87 旧 FAIL 复验

- `git rev-parse HEAD`=`475280b38c7ed617c81b8be90bc83873abacd03e`。R87 改 `ActorSimulation.cs`（common `PlantFirePotOffsetY`/`AdjustPlantFireOriginY`、`ReleaseShot` 一次 −5、fire particle Y）、`ShooterComponent.cs`（FireMultiRow/FireImmediate、移除 lob 重复 −5）、`World4SplitStar.cs`（SplitPea 前后直接发）；R49 增 6 个真实对象检测。
- 官方 R49 800 两窗 fresh（800 run 由 runner 内置 `dotnet build`，exit0；1280 用 `-NoBuild` 同一新鲜构建）。
- 两窗 `R49 SUMMARY … pass=134 fail=0`；`R49 VALUES … pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；battle digest均 `9C054AD5209480E2 len=1068`。
- R87 真窗断言两窗完全相同：Peashooter `180.7`（base185.7−5）、Repeater `245.7`（250.7−5）、Threepeater `305`（310−5）、Cactus `383`（388−5）、Cabbage `413`（418−5，仅一次）、Starfruit `175`（150+25，无 −5）。日志 `:2067-2072`。
- R86 屋顶 Squash dust `(487,317)`、R85 draw height -5 亦仍绿（各窗 `:1877,:1879`）；官方 134 项没有任何一项检查 SnowPea 的枪口 puff 或弹体 trail（因此 134/0 不覆盖本轮两条新 FAIL）。

## 2. 仓外独立探针：新角度、不同对象组合与真实路径

- 新 scratch 项目 `work\w5-review25-visual-r141\scratchproj` 从仓库外前一 scratch 复制，随后把 `src` 与主仓当前 src 镜像；加本席探针前逐文件核对 `git ls-files -- src`：**trackedSrc=1309 mismatch=0 missing=0**。独立新增 `src\Dev\W5Review25VisualProbe.cs`（SHA256 `7C4E532D41E093756EA4D0347C1DD5372D7B26DD3FB71C65AF14AB5D8838C1D3`）与 `.tscn`，不改主仓生产/test。
- 探针走真实 `LevelScene.tscn`：`_levelId=5-1`、`_seed=20261213`、真实 Intro→Chooser→Battle、真实 `ConfirmChooser` 选 **8 张**：PEASHOOTER, SNOW_PEA, REPEATER, THREEPEATER, CACTUS, SPLIT_PEA, CABBAGE_PULT, STARFRUIT；真实 `TryPlant` 种到预置25盆中的 (col,row)=THREEPEATER(2,0)、SNOW_PEA(0,1)、CACTUS(2,1)、PEASHOOTER(0,2)、CABBAGE(4,2)、REPEATER(0,3)、STARFRUIT(2,3)、SPLIT_PEA(4,4)。全部 `planted=True`、真实 Actor/Sprite存在、`pot=True`。8张全是5-1日间能自然射击的已完成射手（雪豆/双发/三线/仙人掌/裂荚/卷心菜/杨桃/豌豆）。
- 每行 `rt.Bridge.Spawn` 真 Z_01@x560；第4行另放 x120 的真 Z_01作为 SplitPea 后方目标；冻结波/天降阳光，不手改攻击结果/弹体位置。每个 `rt.Step()` 后对每个 Actor 调 `SyncVisualFrame()` 并读 `rt.Projectiles` 新 Id。按 row+projectileId 归属，捕捉到：Threepeater 3（row0中路+row0顶行补偿+row1斜弹）、SnowPea 1、Cactus 1、Peashooter 1、Cabbage 1、Repeater 2（首发+第二发，同帧释放紧跟另见）、Starfruit 5、SplitPea 3（前向+返向首发+返向第二次）。
- 双窗探针关键值逐项相同（800 `:198-226`，1280同号）。straight 的 Y 不变；斜向 Threepeater/Star 按实际首步位移还原 spawnY；lobbed 用源坡道 slope delta 还原 spawnY；所有捕捉时 `age=1`。

| 真实对象 | actor.Y / baseY（实际状态与 origin/muzzle 计算） | 实测 spawnY（两窗） | 期望（源 tail） | Δ |
| --- | ---: | ---: | ---: | ---: |
| PEASHOOTER row2 | 340 / 355.700012 | **350.700012** | 355.700012−5=350.700012 | 0 |
| REPEATER row3（两次） | 425 / 440.700012 | **435.700012** | 435.700012 | 0 |
| SNOW_PEA row1（R87新覆盖的阳性） | 255 / 270.700012 | **265.700012** | 265.700012 | 0 |
| THREEPEATER row0 center 与 row1斜弹 | 130 / 140（originY10） | **135** | 135 | 0 |
| THREEPEATER row0 越界补偿弹 | actorY130；row0 h2 mouthY13.4756002、drawCentreY14 | **124.475204** | 130+13.4756002−14−5=124.475601 | −0.000397 |
| CACTUS low row1 | 215 / 238（originY23） | **233** | 233 | 0 |
| SPLIT_PEA row4 front `PEA` / back `BACK_PEA` | 430 / 445.700012（muzzleY15.7000008） | **440.700012 / 440.700012** | 440.700012 | 0 |
| CABBAGE_PULT row2（lobbed控制） | 260 / 248（originY−12，先−5得y243） | **243**（raw242.57431，slope −0.425689697） | 248−5=243，非−10=238 | 0 |
| STARFRUIT row3（负控，5向） | 385 / 410（mY+25） | **410（全部5向）** | 410，无−5 | 0 |

- 800 窗口：`window=800x600 visible=800x600 offset=(0,0)`；1280窗口：`window=1280x720 visible=1066x600 offset=(133,0)`，根 `sceneRootX=133` 而 Actor/弹体世界 Y 两窗逐项一致（`p800b:14,163`；`p1280b:14,163`）。两窗 `A2` 的 actor X/Y 完全相同。
- 探针截图（shot 当帧，两窗）：`work\runs\w5rev25vis_p800b\w5rev25vis_p800b_A_snowpea_on_roof_pot_at_shot.png`（800×600，688751 B，SHA256 `525FCE16E3E4A24D7FD4D2BCB50E7835362B76C2CC31B1B76327FDAA85B8A0AF`）、`work\runs\w5rev25vis_p1280b\w5rev25vis_p1280b_A_snowpea_on_roof_pot_at_shot.png`（1280×720，1262445 B，SHA256 `5368C3919CDDC7A64E651A71694EE0145B3A3E56156EF1E2F092E846EA9F9B7D`）。仅作 SnowPea 在盆上出膛场景与宽屏根偏移确认；粒子缺失以运行时节点/数据断言为准。

## 3. 新 FAIL 证据

### REVIEW25-VIS-01（新，低；G3/G6）— SnowPea `Plant::Fire` 的枪口粒子 `PARTICLE_SNOWPEA_PUFF` 完全缺失

**原版证据（无条件，每次 SnowPea Fire）**：
- PvZ `Lawn\Plant.cpp:4658-4660` 先对所有射手 `if (mBoard->GetFlowerPotAt(mPlantCol, mRow)) aOriginY -= 5;`；紧接 `:4663-4667`：`if (mSeedType == SeedType::SEED_SNOWPEA) { int aRenderPosition = Board::MakeRenderOrder(RenderLayer::RENDER_LAYER_LAWN_MOWER,mRow,1); mApp->AddPvzpParticle(aOriginX + 8, aOriginY + 13, aRenderPosition, ParticleEffect::PARTICLE_SNOWPEA_PUFF); }`。它使用已经 −5 的 aOriginY；没有天气/夜间/目标/随机门控，屋顶5-1的 SnowPea 每次真实射击都应生成。
- PvZ `PvzpLib/PvzpParticle.cpp:85` 把该枚举映射到 `particles/SnowPeaPuff.xml`；解码后原资源 `work\pvz_research\rebuild\r6_en\particles\SnowPeaPuff.json`：2 emitters（`IMAGE_SNOWPEA_PUFF` 1个 + `IMAGE_SNOWPEA_PARTICLES` 8个，均20 tick），是真实可见粒子，不是空表。

**项目断点（file:line）**：
- `src\Data\GameData\actors.json:756-765` 的 P_06 `shoot` 只有 layer/animation/startFrame/endFrame/frameCount/rate/counter/evidence，**没有 `fireParticle`/偏移字段**；同文件 P_09 Puff 的 shoot `:1099-1113` 与 P_14 Scaredy `:1706-1720` 才有 `fireParticle:"puff_shroom_muzzle"`。`ShootDefinition.FireParticle` 默认空串（`src\Actors\ActorDefinitions.cs:1570`）。
- 运行时只在 `shoot.FireParticle.Length > 0` 时发 `ActorEventType.Particle`（`src\Actors\ActorSimulation.cs:1555-1563`，R87改的是该分支的 Y 偏移）；SnowPea 的空串使整个分支永远不进入。`src\Data\GameData\particles.json` 的 `systems` 41项中没有 `snowpea_puff`/`snow_pea_puff` 或任何 SnowPea system（搜索仅 `SnowFlakes` 图像相关）；`ParticleCatalog.TryGet` 四个常见键均 false；也没有 R87 修复可依附的 SnowPea 粒子数据。

**双窗真窗实测**：8卡5-1真实场景，SnowPea 在 row1 col0 的预置盆上于 step86 产出真实 `SNOW_PEA` 弹体：actor=(40,255)，muzzle=(61.5999985,15.7000008)，spawn=(101.599998,265.700012)=base270.700012−5。源若实现 puff，应在 `aOriginX+8 = 109.599998`、`aOriginY+13 = 278.700012`（z应按源的 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,row,1)` 表达式，不把本探针日志里的固定z占位当oracle）。探针在 shot 后连续25 tick枚举真实 group `pvz_particle_effect`，得到 `allParticleNodesSeen=[] totalSamples=0`，没有任何 snow/puff 节点；数据字段也 `fireParticle=""`、JSON字段 present=False。

- 证据原文（两窗同号 `:260`）：`R25V FAIL NEW REVIEW25-VIS-01 SnowPea Plant::Fire muzzle particle PARTICLE_SNOWPEA_PUFF exists at aOrigin+(8,13) after real roof-pot shot | … expectedCenter=(109.599998,278.700012) … actualMatchingParticleNodes=0; snow/puff-named nodes in 25 ticks=[]; allParticleNodesSeen=[] totalSamples=0; snowShootCaptured=True; P_06.JSON fireParticle="" catalogAbsent=True`。日志 `p800b:199,200,260,277`；`p1280b` 同号。
- SnowPea 自身出膛 Y 修正 PASS（上一行），所以本条不是 R87 把 Y 算错，而是同一源 `Plant::Fire` 尾段必需的枪口粒子没有迁移；5-1的33池本就包含 SnowPea，玩家种在任意预置盆都会触发，属可达可见缺失。

### REVIEW25-VIS-02（新，低；G3/G6）— SnowPea 弹体 `SnowPeaTrail` 附着粒子完全缺失

**原版证据（每次 SnowPea 弹体初始化）**：
- PvZ `Lawn\Projectile.cpp:118-122`（`ProjectileInitialize` 的 `case PROJECTILE_SNOWPEA`）：`PvzpParticleSystem* aParticle = mApp->AddPvzpParticle(mPosX + 8.0f, mPosY + 13.0f, 400000, ParticleEffect::PARTICLE_SNOWPEA_TRAIL); AttachParticle(mAttachmentID, aParticle, 8.0f, 13.0f); break;`。无条件附着、跟随弹体；是 SnowPea `ProjectileInitialize` 专属分支。
- PvZ `PvzpLib/PvzpParticle.cpp:86` → `particles/SnowPeaTrail.xml`；原资源 `work\pvz_research\rebuild\r6_en\particles\SnowPeaTrail.json`：2 emitters，主发射器 `IMAGE_SNOWFLAKES`、spawnRate 20/秒、duration20，非空/非静默。

**项目断点**：
- `src\Data\GameData\actors.json:41-56` 的 `SNOW_PEA` projectile 定义只有图像/伤害/速度/chill/fireCues/evidence，**没有 `trailParticle`（也无 trailOffset）**。`ProjectileDefinition.TrailParticle` 默认空串（`src\Actors\ActorDefinitions.cs:2251`）；通用 trail 生成器 `src\Level\LevelRuntime.Particles.cs:54-57` 在 `TrailParticle` 为空时直接 `return`，所以实际在 `LevelRuntime.Host.cs:51 SpawnProjectileTrail(projectile)` 也不会创建任何 system。`particles.json` 同样没有 SnowPeaTrail system；项目有 SnowFlakes 图像但从未有该发射系统。已有数据 `actors.json:56` evidence 甚至写着原版 “only attaches the SnowPeaTrail particle for type1”，但该字段一直未落数据/目录。

**双窗真窗实测**：同一 SnowPea 首个真实弹体出现于 step86，`pr.Definition.TrailParticle=""`；`runtime.ActiveProjectileTrailCount=0 names=[]`（此前/同期没有其它 trail）；定义 JSON字段 `jsonTrailField=False`。探针期望源锚点 `spawn+(8,13)=(109.599998,278.700012)`，z400000，但无任何活动 trail 或 particle 节点（`allParticleNodesSeen=[]`）。
- 证据原文（两窗 `:261`）：`R25V FAIL NEW REVIEW25-VIS-02 SnowPea projectile attaches SnowPeaTrail particle at mPos+(8,13) on real roof-pot shot | … actual Definition.TrailParticle="" runtime.ActiveProjectileTrailCount=0 names=[] allParticleNodesSeen=[] snowStep=86 projectilesSpawned=17`；另 `:195-197` 的 snow-data/definition/catalog 检查；`p800b:199,201,261` / `p1280b` 同号。
- 影响：SnowPea 与普通 Pea 的视觉区别只剩弹体静态图和命中的 chilled 着色/音效，原版每次开火枪口 puff 和飞行中的冰晶 trail 都缺失。两条都属 G3「每个行为逐项列原版粒子」/G6，严重度低（不影响伤害、命中、RNG或玩家操作），但门禁 G3 明确「漏一个都算 bug」，且 FIDELITY_GATES §4 任一 FAIL 即不能判绿。

**修法方向（只读建议，不实现）**：把 `SnowPeaPuff`/`SnowPeaTrail` 的原版解码粒子系统与原图加入 `particles.json`/assets；P_06 `shoot` 补 `fireParticle` + 偏移(8,13)并走源 `MakeRenderOrder(LAWN_MOWER,row,1)` 的 z；`SNOW_PEA` projectile 补 `trailParticle` 与 (8,13) 附着；同时新增 R49 双窗真窗对这两颗真实节点的 Center/Z/生命周期（20 tick）断言。这不要求改玩法坐标/RNG；修复后应重新整套三审。

## 4. 探针自纠（仓库外、非产品 FAIL，透明记录）

- 首跑 `work\runs\w5rev25vis_p800a\run.log` 出现4个 fail：除上述2个产品缺失外，另2个是本席探针初版 oracle/布置问题，已修正，不采用为产品缺陷：① SplitPea 后方 Z_01 放在 x260，`BACK_PEA` 出膛 x≈333.6 同 tick 立即命中被移出 `rt.Projectiles`，探针扫新 Id 时只看到前面的 PEA，误报“无返向弹”。改后方目标到 x120（仍为真 Z_01）后最终 `p800b/p1280b` 均捕获 `BACK_PEA`（step68/93，y440.700012），实测正确；同 tick hit 日志也在 `p800a` 出现，只是穷举顺序漏读。② Threepeater 顶行越界补偿弹初版同时用0.05px要求X、Y与“Step 后重采的 mouth−drawCentre”，X因采样时点差0.14px而误红；Y候选 h2 与实弹差仅 -0.000397px。本席本轮只裁 pot Y，最终断言以 Y 合并候选为准，X差值仅保留OBS，不冒名产品FAIL。两处自纠后最终两窗均恰好只剩 REVIEW25-VIS-01/02。
- 最终探针还修了一处括号编译错误并重编0错误（scratch only）；不改主仓。官方两窗与最终独立探针两窗的窗口值/关键数值与 p800b/p1280b 日志一致。

## 5. 诚实残余（未跑/未计 PASS）

- 未跑：Core/golden/validate-data/selftest/capability/CoordinateGate/LevelIdGate/旧 R74/R80/R105/R139 等探针、HD=true、全屏、中文、1024/1920；不把作者 R87 自报的 Core1945/golden30 等算成本轮结果。
- 独立探针覆盖 8 个5-1日间活跃 chooser 射手（含 SnowPea、SplitPea前后头、Threepeater顶行补偿、Repeater第二发、Cactus低姿、Cabbage、Starfruit）；未独立运行夜间才能醒的 Puff/Scaredy/Sea/Fume，也未跑 Cactus high posture 或非屋顶无盆控制；这些不是本轮 PASS，亦不作为新 FAIL。R87 的 Puff/Scaredy `fireParticle` Y −5 只在源码层面合理，真实5-1日间不可达。
- 本轮没有做完整5-1以外的全关卡/全角色视觉重扫（“全视觉”仅指本轮对出膛及紧邻 Fire/Projectile 粒子链的复核）；未运行音频/听感；未验证5-2..5-10（仍 pending）。

## 6. 复现命令与证据索引

```powershell
# 官方 R49，双窗 fresh（800含runner内置build；1280用同一新鲜构建）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev25vis_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\r142-chooser-rerun.ps1 -Tag w5rev25vis_r49_1280 -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800 -NoBuild
# 本席仓外新探针（最终：两窗各 31 pass / 2 fail；exit1）
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review25-visual-r141\run-scratch.ps1 -Tag w5rev25vis_p800b -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review25VisualProbe.tscn -TimeoutSec 600
pwsh -NoProfile -File D:\all\项目\DSH工作区\work\w5-review25-visual-r141\run-scratch.ps1 -Tag w5rev25vis_p1280b -Locale en -Resolution 1280x720 -Wide -Scene res://src/Dev/W5Review25VisualProbe.tscn -TimeoutSec 600 -NoBuild
```

| 证据 | 路径 / 行（相对 `D:\all\项目\DSH工作区\`，另注明者除外） |
| --- | --- |
| 官方 R49 800/1280 log | `runs\w5rev25vis_r49_800\run.log`、`runs\w5rev25vis_r49_1280\run.log`；VALUES :535、DIGEST :536、R87 :2067-2072、R86 :1877、R85 :1879、SUMMARY :2080、META :2661/:2658 |
| 独立最终探针 800 log / 1280 log | `work\runs\w5rev25vis_p800b\run.log`（`:14,163,194,198,260,261,264,334`）、`work\runs\w5rev25vis_p1280b\run.log` 同号（`:14` visible1066x600 offset133,0） |
| 独立探针源码（仓外） | `work\w5-review25-visual-r141\scratchproj\src\Dev\W5Review25VisualProbe.cs` SHA256 `7C4E532D41E093756EA4D0347C1DD5372D7B26DD3FB71C65AF14AB5D8838C1D3`；`.tscn` 同目录；runner `work\w5-review25-visual-r141\run-scratch.ps1` |
| 真窗截图 | `work\runs\w5rev25vis_p800b\w5rev25vis_p800b_A_snowpea_on_roof_pot_at_shot.png`（800×600）；`work\runs\w5rev25vis_p1280b\w5rev25vis_p1280b_A_snowpea_on_roof_pot_at_shot.png`（1280×720） |
| 原版枪口 puff 证据 | PvZ `Lawn\Plant.cpp:4658-4660`（pot tail）,`:4663-4667`（SnowPea aOrigin+(8,13) AddPvzpParticle）；`PvzpLib\PvzpParticle.cpp:85`；`work\pvz_research\rebuild\r6_en\particles\SnowPeaPuff.json`（2 emitters, 20 tick, IMAGE_SNOWPEA_PUFF+IMAGE_SNOWPEA_PARTICLES） |
| 原版 trail 证据 | PvZ `Lawn\Projectile.cpp:118-122`（mPos+(8,13), z400000, AttachParticle）；`PvzpLib\PvzpParticle.cpp:86`；`work\pvz_research\rebuild\r6_en\particles\SnowPeaTrail.json`（2 emitters, IMAGE_SNOWFLAKES spawnRate20/duration20） |
| 项目断点 | `src\Data\GameData\actors.json:756-765`（P_06 shoot无fireParticle）,`:41-56`（SNOW_PEA无trailParticle）,`:56` evidence；`src\Actors\ActorDefinitions.cs:1570,2251`；`src\Actors\ActorSimulation.cs:1555-1563`；`src\Level\LevelRuntime.Particles.cs:54-57`；`src\Level\LevelRuntime.Host.cs:51`；`src\Data\GameData\particles.json` systems无SnowPea key |
| 探针自纠首跑 | `work\runs\w5rev25vis_p800a\run.log`（4 fail：2产品+2探针布置，最终弃用） |

**最终判定（第二十五轮视觉 / 坐标 / 宽屏席）：FAIL — R87 REVIEW24-VIS-01 的 pot −5 经官方 R49 与独立双窗探针均复验成立（含 SnowPea、SplitPea前后头、Threepeater顶行补偿、Cabbage单次、Starfruit bypass），但发现2个新 FAIL：REVIEW25-VIS-01 SnowPea枪口 `PARTICLE_SNOWPEA_PUFF` 完全缺失、REVIEW25-VIS-02 SnowPea弹体 `SnowPeaTrail` 完全缺失；两窗同证且仅此两项失败。**
