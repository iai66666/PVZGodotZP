# W5-M1 第二十五轮独立验证 — 机制 / 音频（R141）

> Timeline：tree=`tree-e9fc03cd373e4dd5`；task=`w5-review25`。项目 `D:\all\项目\PVZGodotZP`，HEAD=`475280b38c7ed617c81b8be90bc83873abacd03e`（R87「普通 Plant::Fire 花盆 originY −5」）。开工与落报告时 `git status --porcelain` 空。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。
> 授权边界：不改 production/test、不 commit；仓内只新增本报告。独立日志在仓外 `D:\all\项目\DSH工作区\work\w5-review25-mech-r141`，官方 runner 日志在 `D:\all\项目\DSH工作区\runs\w5rev25mech_r49_{800,1280}`。
> 收束令：lead 在本席 fresh 门禁后要求「立即落盘最终报告并给结论；不再扩跑」。本席据令未启动独立 scratch 动态探针（只建了 HEAD 副本，未运行、未写探针，不算证据），亦未做可听音频/波形验证。

## 1. 结论

**FAIL（第二十五轮机制 / 音频席；1 个新 FAIL，静态可定位）— `REVIEW25-MECH-01`（低；G3 粒子）：5-1 首通选卡池内真实可玩的 `SNOW_PEA` 缺原版 `Plant::Fire` 的 `PARTICLE_SNOWPEA_PUFF` 枪口粒子与 `ProjectileInitialize` 的 `PARTICLE_SNOWPEA_TRAIL` 拖尾粒子（两项均完全未实现；属既有 W4 移植缺口，不是 R87 引入，但本轮首次发现）。**

R87 对 `REVIEW24-VIS-01` 的主修经本席 fresh 复验成立：`dotnet build PVZGodotZP.sln -c Debug` exit0；官方 `R49W5M1Probe` **800×600 = 134 pass / 0 fail**、**1280×720-Wide = 134 pass / 0 fail**（两窗 `R49 VALUES pass=91 fail=0`，battle digest 均 `9C054AD5209480E2` len=1068）；Core **1945 passed / 0 failed**；golden **30 pass / 0 fail**（2-5 KNOWN-REJECT 仍为既有项）；1-1 selftest **239 pass / 0 failures**；隔离 `--validate-data` exit0 `levels=50 ... crossIssues=0`；CoordinateGate PASS 202 files、LevelIdGate PASS 183 files、capability current。

R87 六条双窗断言逐值相同且等于源期望：PEASHOOTER 180.7、REPEATER 245.7、THREEPEATER 305、CACTUS 383、CABBAGE 413（只一次，非 408）、STARFRUIT 175（direct bypass 无 −5）。**未发现 R87 引入的回归，也未发现新机制数值/音频 cue FAIL。**

为何仍判 FAIL：FIDELITY_GATES §4「发现任何一处 → 打回修复」与 G3 / USER_BUG_LEDGER F30/F33 的粒子伴生要求。5-1 的 33 张 chooser 池含 SNOW_PEA，任何一次在花盆上开火都应触发上述两条源粒子，项目却没有任何替代实现。该缺陷不消耗 RNG、不改命中/伤害/通关，severity 低（纯 G3）；但它就位于 R87 所改的 `Plant.cpp:4658-4677` 同一尾段，属「普通Fire花盆−5与全链」尚未闭合的延展。

## 2. 已读范围

- `docs/FIDELITY_GATES.md` 全文；`docs/USER_BUG_LEDGER_W1_W3.md` 全文（§1、§2 的 C/E/F/J、§3、§6 V0–V9）；`docs/WORLD5_SCOPE.md` 全文。
- `W5_M1_R49/R50/R52/R54/R56/R58/R60/R62/R64/R66/R69/R71/R73/R75/R76/R78/R79/R81/R82/R83/R84/R85/R86/R87.md` 全部轮次标题/修法/结论/残余；R87、R83、R84、R86、R49 的 R87 区段细读。
- 前 24 轮 `INDEPENDENT_W5_M1_REVIEW{,2..24}_{MECH,VISUAL,DATA}_R141.md` 每份的标题、结论、FAIL、复核项扫读；重点读 REVIEW24 三席全文、REVIEW23 MECH、REVIEW22 MECH/VISUAL、REVIEW19–21 MECH/VISUAL 相邻轮关键段。
- 本轮 `475280b` 全量 diff：`ActorSimulation.cs`、`ShooterComponent.cs`、`World4SplitStar.cs`、`src/Dev/R49W5M1Probe.cs` R87 段、`tests/.../World5M1R87Tests.cs`、`docs/W5_M1_R87.md`；并在 HEAD 上复核 `Plant.cpp` 4477–4769（含 4658-4660、4663-4677）、`Board.cpp:2153-2165`、`Projectile.cpp:118-123`、`PvzpParticle.cpp:84-86`、项目 `actors.json` / `particles.json` / `LevelRuntime.Particles.cs` / `ActorSprite.cs` / `Actor.cs`。

## 3. Fresh 门禁（本轮实跑）

| 项 | 本轮结果 | 证据（`D:\all\项目\DSH工作区\` 下） |
| --- | --- | --- |
| build `PVZGodotZP.sln -c Debug` | exit0；0 warnings / 0 errors（增量） | `work\w5-review25-mech-r141\build-sln.log` |
| 官方 R49 800×600 | exit0；**134 pass / 0 fail**；VALUES 91/0；digest `9C054AD5209480E2` len1068 | `runs\w5rev25mech_r49_800\run.log`、`build.log` |
| 官方 R49 1280×720-Wide | exit0；**134 pass / 0 fail**；VALUES 91/0；同 digest | `runs\w5rev25mech_r49_1280\run.log` |
| Core tests | **1945 passed / 0 failed**（15 s） | `work\w5-review25-mech-r141\core-test.log` |
| save golden | **30 pass / 0 fail**；2-5 KNOWN-REJECT 既存 | `work\w5-review25-mech-r141\save-golden.log` |
| 1-1 selftest（headless, isolated） | exit0；**239 pass / 0 failures** | `work\w5-review25-mech-r141\selftest-1-1.log` |
| validate-data（headless, isolated） | exit0；`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 ... projectiles=9 ... crossIssues=0` | `work\w5-review25-mech-r141\validate-data.log` |
| CoordinateGate / LevelIdGate | PASS 202 files / PASS 183 files | `work\w5-review25-mech-r141\coordinate-gate.log`、`levelid-gate.log` |
| capability `--check` | current | `work\w5-review25-mech-r141\capability-check.log` |

共用 `R49 VALUES`：`potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`。两窗同一 `battle=9C054AD5209480E2 len=1068`。

## 4. R87 复验：普通 Plant::Fire 花盆 −5 与全部出口

### 4.1 源→项目对照（静态）

- 源 `Plant.cpp:4658-4660`：`if (mBoard->GetFlowerPotAt(mPlantCol, mRow)) aOriginY -= 5;` 位于所有 Plant::Fire 图形分支之后、4663-4677 的 SNOWPEA/PUFF/SCAREDY 粒子与 4679 `AddProjectile` 之前，只减一次。`GetFlowerPotAt`（`Board.cpp:2153-2165`）跳过 `mDead`、按固定 `mPlantCol/mRow`、`!NotOnGround()`、`SEED_FLOWERPOT` 查。
- 项目 `ActorSimulation.PlantFirePotOffsetY` (:1491-1496)：非 preview 的 live plant 用 `PlantStackRules.CellColumn(actor)`（固定 mPlantCol，R84）查 `host.HasFlowerPotAt`（live、非 preview、同 row、`flowerPot`、`!IsNotOnGround`）。语义与源 `GetFlowerPotAt` 对齐（**无 level id、无移动 X**）。
- `ActorSimulation.ReleaseShot` (:1514-1518) 统一 `y = AdjustPlantFireOriginY(...)` 一次：直射与 lob 共用；lob 取 `ReleaseLobbedShot` 收到已含 −5 的 y，原 `ShooterComponent.cs:421-422` 处的旧 −5 已删，不会双扣。`Shot` 事件 (:1544-1546) 用同一 y；`FireParticle` (:1559) 也对 `(OriginY ?? muzzleY)` 加同一 pot offset。
- 其余出口：`ShooterComponent.FireMultiRow` (:362-380，base 与 compensated 分支都加 `potOffsetY`)；`FireImmediate` (:409)；`SplitPeaComponent` FireFront/FireBack (`World4SplitStar.cs:216,229`)；Cactus 经 `ReleaseShot` (`World4Cactus.cs:141`)；`World4Cactus.cs:137-138` 的 `ShotFrameReached` 诊断事件除外（§6）。Starfruit 仍是 `World4SplitStar.cs:442` 的直接 `SpawnStarfruitProjectileRequest`，不经过 helper（负对照）。Fume 在源 `Plant.cpp:4479-4484` 早退 `DoRowAreaDamage`，无 originY 消费点。已实现射手中未发现漏出口。

### 4.2 fresh 双窗实测值（官方 R49 的 R87 区段）

| 真实对象（5-1 真选卡 + 预置盆 + 真实 rt.Step/Actor Sync） | actor Y / base Y | 实测 spawnY（800 与 1280 同值） | 源期望 | 判定 |
| --- | --- | --- | --- | --- |
| PEASHOOTER P_01 (0,0) | 170 / 185.7 (muzzle 15.700001) | **180.7** | 185.7−5 | PASS −5 |
| REPEATER P_08 (1,1) | 235 / 250.7 | **245.7** | 250.7−5 | PASS −5 |
| THREEPEATER P_19 (2,2) | 300 / 310 (originY 10) | **305** | 310−5 | PASS −5 |
| CACTUS P_27 (3,3) | 365 / 388 (low originY 23) | **383** | 388−5 | PASS −5 |
| CABBAGE_PULT P_33 (4,4) 控制 | 430 / 418 (originY −12) | **413**（raw 412.56274，slopeDelta −0.43725586） | 418−5，非 −10 | PASS 不双扣 |
| STARFRUIT P_30 (1,0) 负向控制 | 150 / 175 (originY 25) | **175** | 150+25 | PASS 无 −5 |

日志原文（800；1280 数值相同）：R49 PASS 行在 `runs\w5rev25mech_r49_800\run.log` R87 区段（约 2069-2075 行），其中 `spawnY=180.7 sourceExpectedY=180.7 delta=0`、`spawnY=245.7 ... delta=0`、`spawnY=305 ... delta=0`、`spawnY=383 ... delta=0`、Cabbage `spawnY=413 sourceExpectedY=413 delta=0`、Starfruit `spawnY=175 sourceExpectedY=175 delta=0`；`drawHeightOffset=-5` 对四个 Fire 射手/Cabbage，`+5` 对 Starfruit。两窗 **R49 SUMMARY pass=134 fail=0**。

### 4.3 R87 新增覆盖之外（本轮未动态验证）

- R49 的 R87 setup 只把 THREEPEATER 种在 row2（中间行，三发均不需边路补偿）；R87 新 Core `R87_ThreepeaterMultiRowDirectFire_AllThreePeasGetPotMinus5` 也是 row2 中间行。**compensated 分支 `+ potOffsetY`（`ShooterComponent.cs:379`）没有被 R49/Core 动态覆盖**。静态看 `ActorSprite.TryGetHeadMouthLocal` (:1428-1440) 的 mouth 已减 `_drawHeightOffsetY`（含 pot −5），所以加回 potOffsetY 才对齐盆上实际绘制的嘴；但这只是静态推断，本席不写成动态 PASS。
- R49 R87 只取每个对象首发；Repeater 第二发、SplitPea 真窗、SnowPea/Puff/Scaredy 真窗首发、Cactus high posture 均未由本席真窗动态重测（Core R87 用合成 host 覆盖 ReleaseShot/SplitPea/Threepeater 情形）。`ShotFrameReached` 事件未含 −5 见 §6。

## 5. 新 FAIL：REVIEW25-MECH-01 — SNOW_PEA 两条源粒子完全缺失（G3）

### 5.1 原版证据

- 源 `Plant.cpp:4663-4667`（就在 pot −5 之后）：`if (mSeedType == SeedType::SEED_SNOWPEA) { int aRenderPosition = Board::MakeRenderOrder(RenderLayer::RENDER_LAYER_LAWN_MOWER, mRow, 1); mApp->AddPvzpParticle(aOriginX + 8, aOriginY + 13, aRenderPosition, ParticleEffect::PARTICLE_SNOWPEA_PUFF); }`。即每次 SNOWPEA 的 `Plant::Fire` 都会在出膛点 `(aOriginX+8, aOriginY+13)` 产生一个 SNOWPEA_PUFF 枪口粒子（其 Y 也受 4658-4660 的 pot −5 影响）。
- 源 `Projectile.cpp:118-123`（ProjectileInitialize 的 `PROJECTILE_SNOWPEA` 分支）：`AddPvzpParticle(mPosX + 8.0f, mPosY + 13.0f, 400000, PARTICLE_SNOWPEA_TRAIL); AttachParticle(mAttachmentID, aParticle, 8.0f, 13.0f);`。即雪豆弹体出生即附着一条随弹体移动的 SNOWPEA_TRAIL。
- 源 `PvzpLib/PvzpParticle.cpp:84-86` 把两项分别映射到 `particles/SnowPeaPuff.xml` 与 `particles/SnowPeaTrail.xml`；资产管线输出确实存在：`work\pvz_research\asset-pipeline\out\particles\SnowPeaPuff.json`（12630 B）、`SnowPeaTrail.json`（9725 B）。
- 源 `PvzpParticle.cpp` 的 SNOWPEA 分支与 `Plant::Fire`、`ProjectileInitialize` 都无开关条件，属 5-1 可达的常驻行为。

### 5.2 项目证据（两条链路都断在数据）

- `src\Data\GameData\actors.json:41-56` 的 `SNOW_PEA` 发射物定义有 `image/fireCues/chillTicks`，**没有 `trailParticle`**；全文件 `trailParticle` 只有两处（`:17`、`:84`，均为 `puff_shroom_trail`，对应 PUFF/Scaredy 发射物），没有 snowpea trail。
- 同文件 `P_06` (`SNOW_PEA`) 的 `shoot` 块在 `:756-765`：只有 layer/animation/startFrame/endFrame/frameCount/rate/counter，**没有 `fireParticle`、`fireParticleOffsetX/Y`**。对比：`P_09 PUFF_SHROOM` 的 shoot 有 `"fireParticle": "puff_shroom_muzzle"` + 18/13 (`:1110-1113`)，`P_14 SCAREDY_SHROOM` 有同 key + 27/13 (`:1716-1719`)。全 `actors.json` 只有这两个 `fireParticle`。
- `src\Data\GameData\particles.json` 的 `systems`（`:231`）共 41 个 key：`powie, wallnut_eat_large, wallnut_eat_small, potato_mine, potato_mine_rise, grave_buster, grave_buster_die, mind_control, ice_trap, ice_trap_release, doom, fume_cloud, puff_shroom_muzzle, puff_shroom_trail, zombie_rise, whack_a_zombie_rise, pow, dancer_rise, pool_splash, pool_sparkly, planting_pool, zamboni_smoke, zamboni_tire, zombie_head_pool, dust_squash, zamboni_explosion, zamboni_explosion2, tall_nut_block, zombie_seaweed, jack_explode, lantern_shine, vase_shatter, vase_shatter_leaf, vase_shatter_zombie, screen_flash, digger_tunnel, digger_rise, zombie_pogo, zombie_pogo_head, mower_cloud, catapult_explosion` — **无 SnowPeaPuff / SnowPeaTrail**。
- 代码消费点：`src\Actors\ActorSimulation.cs:1555` `if (shoot is { FireParticle.Length: > 0 })` 才发 Particle 事件（P_06 为空→永不发）；`src\Level\LevelRuntime.Particles.cs:54-69` `SpawnProjectileTrail` 仅当 `projectile.Definition.TrailParticle` 非空才建 trail（SNOW_PEA 为空→永不建）。对全 `src` grep `SnowPeaPuff|SnowPeaTrail|SNOWPEA_PUFF|SNOWPEA_TRAIL` 为 **0 命中**；对全部 docs grep 同样 0 命中（前 24 轮从未报过）。
- `git show --stat HEAD` 只改 `ActorSimulation.cs`/`ShooterComponent.cs`/`World4SplitStar.cs`/R49 probe/Core R87 tests/docs，**未触碰 actors.json / particles.json**，所以本项不是 R87 引入，而是 R87 声明「源 4663-4677 尾段粒子也调整」时仍留下的数据缺口。

### 5.3 可达性与严重度

- 可达：`src\Data\Levels\5-1.json` 的 chooser 池含 `SNOW_PEA`（33 张池、seed #5）；5-1 的任一预置盆可种；R49 的 SNOW_PEA chill 断言与选卡池均已证明其真实开火路径。玩家每一次用 Snow Pea 开火（包括屋顶盆上）都触发源 Puff + Trail；项目两者都没有。
- 严重度：低（G3 粒子/伴生特效；不消耗 RNG、不改顺序、不改命中/伤害/通关，不是逻辑阻断）。按门禁仍属新 FAIL，需补实现与双窗真窗断言。

### 5.4 复现（静态确定；受收束令未做本轮真窗动态）

在 5-1 选入 SNOW_PEA，种在预置盆 (0,2)，放真实同行目标，`rt.Step()` 到首次发射：`rt.ProjectileRequests` 出现 `SNOW_PEA`（已证实能发）；检查 `rt.ActorEvents` 的 `Particle` 事件 / 场景 `ParticleEffectNode`：只有 `Shot` 事件，无 SNOWPEA_PUFF（`shoot.FireParticle` 为空）；`rt.ProjectileTrailsSpawned` 不会增加（`Definition.TrailParticle` 为空）；`particles.json` 查无两种 system。这是由数据+两个消费点的 if 门静态确定的路径。**按 lead 收束令没有跑独立 scratch 动态复现；不把它写成动态 PASS。**

### 5.5 修法方向（只读建议，不实现）

- 把 `asset-pipeline/out/particles/SnowPeaPuff.json` 与 `SnowPeaTrail.json` 按现有 41 个 system 的合并方式加入 `src\Data\GameData\particles.json`（或由 pipeline 重新生成）；补相应 image 条目。
- `actors.json` P_06 的 `shoot` 加 `fireParticle: "snowpea_puff"`、`fireParticleOffsetX: 8`、`fireParticleOffsetY: 13`（R87 的 `ReleaseShot:1559` 已把 adjusted y 用在 particle 上，所以盆上粒子会自动得到 pot −5）。z 用源 `MakeRenderOrder(LAWN_MOWER,row,1)` 对应项目行带粒子槽（不要照抄 Puff 的 400000 而漏行序，需按源换算）。
- `SNOW_PEA` 发射物加 `trailParticle: "snowpea_trail"` 与偏移 8/13（`ProjectileDefinition.TrailOffsetX/Y` 已有）；确认 SnowPea trail 的 z=400000 与 AttachParticle 跟随语义、死亡时按源 detach/结束。
- 修后补双窗真窗：真实选卡 SNOW_PEA + 真预置盆发首发，断言枪口粒子世界坐标 = `shot.Y + 13`（与 R87 的持盆 y 一致）、z、粒子 system name；并断言弹体 trail 存在且随弹体移动/到期消失。

## 6. 其他观察 / 未验证边界（不计 FAIL）

- **`ShotFrameReached` 诊断事件没加 −5**：`ShooterComponent.cs:302-303` 报 `actor.Y + actor.MuzzleLocalY`，`World4Cactus.cs:135-138` 报 `actor.Y + (shoot.OriginY ?? actor.MuzzleLocalY)`；二者均未用 `AdjustPlantFireOriginY`。全 `src` 检索该事件只有 `Dev/RepeaterR41Probe.cs:212,217,401` 消费（无 production/presentation 消费者），所以不算用户可见/玩法 FAIL；但为口径一致建议一并调整。
- **Threepeater compensated shot**：R87 在 `ShooterComponent.cs:379` 对边路补偿发 `mouth.Y − drawCentre.Y + potOffsetY`。静态上 `ActorSprite.TryGetHeadMouthLocal` (:1439) 返回的 mouth 已减 `_drawHeightOffsetY`（Configure 时含 pot −5），故必须加回 pot offset 才对盆上实际绘制嘴位；方向正确，但 **未动态真窗复验**（R49/Core 只种中间行 row2，不触发 compensated），保留为 UNVERIFIED。
- **本轮未重跑**：历史 R74/R80/R105/R139/R120 等旧 probe、HD/中文/全屏、逐帧截图 A/B、真实音频听感/波形；这些不写 PASS。也未做其它 5-1 以外的 W5 关卡。
- 曾在仓外建立 `work\w5-review25-mech-r141\scratchproj`（HEAD 副本）以准备独立探针，但按 lead 收束令**未写探针、未运行**；不把它列为证据。

## 7. 证据索引

| 证据 | 结果/用途 |
| --- | --- |
| `D:\all\项目\DSH工作区\runs\w5rev25mech_r49_800\run.log` | exit0；R49 134/0；VALUES 91/0；digest；R87 六值（约 2069-2075） |
| `D:\all\项目\DSH工作区\runs\w5rev25mech_r49_1280\run.log` | exit0；R49 134/0；同 digest/同六值 |
| `...\runs\w5rev25mech_r49_800\build.log` | runner build 成功；0 err |
| `D:\all\项目\DSH工作区\work\w5-review25-mech-r141\{build-sln,core-test,coordinate-gate,levelid-gate,capability-check,validate-data,selftest-1-1,save-golden}.log` | 本轮 fresh 门禁日志 |
| `PvZ\Lawn\Plant.cpp:4658-4660,4663-4667,4479-4484` | pot −5 尾段；SNOWPEA_PUFF；Fume 早退 |
| `PvZ\Lawn\Board.cpp:2153-2165` | GetFlowerPotAt 条件 |
| `PvZ\Lawn\Projectile.cpp:118-123` | SNOWPEA_TRAIL 附着的 ProjectileInitialize 分支 |
| `PvZ\PvzpLib\PvzpParticle.cpp:84-86` | 三项 SnowPea 粒子→XML 映射 |
| `D:\all\项目\PVZGodotZP\src\Data\GameData\actors.json:41-56,756-765` | SNOW_PEA 发射物无 trailParticle；P_06 shoot 无 fireParticle |
| 同上 `:17, :84, :1110-1113, :1716-1719` | trailParticle 仅 Puff 两处；fireParticle 仅 Puff/Scaredy 两处（对照） |
| `D:\all\项目\PVZGodotZP\src\Data\GameData\particles.json:231`（systems, 41 key） | 无 SnowPeaPuff/SnowPeaTrail |
| `D:\all\项目\PVZGodotZP\src\Actors\ActorSimulation.cs:1555-1563`、`src\Level\LevelRuntime.Particles.cs:54-69` | 两条粒子链的 if 门 |
| `D:\all\项目\DSH工作区\work\pvz_research\asset-pipeline\out\particles\SnowPea{Puff,Trail}.json` | 资产转换已存在（Puff 12630B；Trail 9725B） |

**最终判定（第二十五轮机制 / 音频席）：FAIL — R87 的普通 Plant::Fire 花盆 −5 主修与全链 fresh 门禁 PASS（R49 双窗 134/0、Core 1945/0、golden 30/0、selftest 239/0、validate/gates/capability 全绿），但 1 个新 FAIL `REVIEW25-MECH-01`（低，G3）：5-1 可玩的 SNOW_PEA 缺源 SNOWPEA_PUFF 枪口粒子与 SNOWPEA_TRAIL 拖尾粒子；没有 R87 引入的新回归。**
