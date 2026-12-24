# W5-M1 第二十六轮独立验证 — 数据 / 交互 / 预览（R141）

> 验证员：fresh `w5-review26-data`（第二十六轮独立只读；未参与 R49–R88 制作，也未参与前 25 轮）。Timeline：`tree=tree-e9fc03cd373e4dd5`，`task=w5-review26`。
> 项目：`D:\all\项目\PVZGodotZP`；审定 HEAD=`9a20823afa1370aabd5e79ac7c20c0152c4197b4`（9a20823，R88 SnowPea Puff/Trail 接入）。开工 `git status --porcelain` 为空；落盘时仅见另一席未跟踪的 `docs/INDEPENDENT_W5_M1_REVIEW26_MECH_R141.md`。本席未改 production/test、未 commit；仓库内只新增本报告。
> 原版对照：`D:\all\项目\DSH工作区\work\pvz_research\_src\PvZ-Portable\src`（下称 PvZ）。`work`=`D:\all\项目\DSH工作区\work`，`runs`=`D:\all\项目\DSH工作区\runs`。
> 已读：FIDELITY_GATES 全文；USER_BUG_LEDGER §6 V0–V9 全文；WORLD5_SCOPE §0–§2.4；W5_M1_R49..R88 各轮标题/修法/残余（R88 全文、R87 diff 摘要）；前 25 轮三审 REVIEW{,2..25}_{DATA,MECH,VISUAL}_R141 结论/FAIL 摘要（REVIEW25 DATA 全文、REVIEW24/25 其余结论摘读）。
> 执行边界：按 lead「立即落盘最终报告并给结论；不再扩跑」收束。本轮完成了 fresh 基线、官方 R49 双窗、全量数据审计、仓外独立探针一次 800×600；**未重跑旧回归探针**（见 §7，UNVERIFIED，不计 PASS）。

## 0. 结论（先给 lead）

**FAIL（数据 / 交互 / 预览席，第二十六轮）— 1 个新 FAIL：`REVIEW26-DATA-01`（低–中；G3/G6 层级）：同源同分支的 `P_09 PUFF_SHROOM` 与 `P_14 SCAREDY_SHROOM` 的 `Plant::Fire` 枪口粒子 z 仍是 legacy 绝对值 `fireParticleZIndex=400000`（→ `ParticleCanvasZ=591`、`ZAsRelative=false`、全屏 TopParticle），而源 `Plant.cpp:4668-4677` 与 SNOW_PEA 完全同族：`MakeRenderOrder(RENDER_LAYER_LAWN_MOWER, mRow, 1)`，应是行相对 `RowBandZ.At(row, 61)`（row1=161、row3=361）。R88 新加的 `FireParticleRowZSlot` 只写给了 P_06；P_09/P_14 仍 `rowSlot=-1`。**

- R88 的 SNOW_PEA 修复本身在本轮 **成立**：`actors.json` P_06 shoot 新增 `fireParticle=snowpea_puff` / offset (8,13) / `fireParticleRowZSlot=61`，SNOW_PEA projectile 新增 `trailParticle=snowpea_trail` / (8,13)，chill/cues 未变；`particles.json` 41→43 只加 `snowpea_puff` 与 `snowpea_trail`（各 2 emitters，逐字段等于提取源 JSON；旧 41 systems 零改动）；新增 2 张 PNG 与 asset-pipeline 源文件 SHA-256 相同（420×65 / 33×11）。两次官方 R49 双窗 fresh 各 **138 pass / 0 fail**（VALUES 91/0，digest 同为 `9C054AD5209480E2` len1068）；独立探针 row0 SNOW_PEA puff `(189.6,173.7)` z=**61** relative、2 emitters 20/20、drawn 8 / missing 0；三条行 trail 均 name `snowpea_trail`、center=proj+(8,13)、follow>0、ageAt20=0。
- fresh 基线全绿：build exit0；Core **1948 passed / 0 failed / 0 skipped**；CoordinateGate PASS 202 files；LevelIdGate PASS 183 files；capability current；validate-data `levels=50 ... crossIssues=0`；1-1 selftest **239/0**；save golden **30/0**（既有 `KNOWN-REJECT 2-5-whack-loot-r55` 仍在）。
- 独立全量数据审计 fresh：50 关元数据/路由链 **BAD=0**（41 routable=1-1..5-1；5-2..5-9 cap 缺失=8；5-10 cap=false）；49 个有预算关卡 **876** 条波预算、88 旗波独立重算 **MISMATCH=0**；`5-1.json` SHA-256 与 review25 相同（`3E1D…48D8`）；`actors.json` 只改 R88 的 P_06/projectile 字段；`particles.json` 旧系统/旧 images 全等。
- `REVIEW26-DATA-01` **不是 R88 引入的 regression**；是既有 W1–W3 植物的 G6 层级偏差，但 R88 自己引入了正确的行相对机制后，只剩这两个同族分支仍用错误绝对值（`docs/W5_M1_R88.md` §6 自认未动）；REVIEW25-DATA §3.5 已提醒「Puff/Scaredy 现在用 400000；不要只照抄而忘了源 renderOrder 是行相对」但未登记 FAIL；W4 R16 曾把这三个 muzzle 的 400000 记作 source TOP，与当前源析不符。是否阻断发布由 lead 裁定；按 FIDELITY_GATES §4/G3/G6 如实列 FAIL。

## 1. 改动边界 / 只读性

- `git log --oneline -3`：`9a20823` R88 → `07ded0a` 第二十五轮三审 docs → `475280b` R87。`git diff --name-only 475280b..HEAD`：`docs/INDEPENDENT_W5_M1_REVIEW25_{DATA,MECH,VISUAL}_R141.md`、`docs/W5_M1_R87.md`、`docs/W5_M1_R88.md`、`src/Actors/ActorDefinitions.cs`、`src/Actors/ActorSimulation.cs`、`src/Data/GameData/actors.json`、`src/Data/GameData/particles.json`、`src/Dev/R49W5M1Probe.cs`、`tests/PVZGodotZP.Core.Tests/World5M1R87Tests.cs`。即 R88 production 仅 4 个源文件（ActorDefinitions + ActorSimulation + 2 JSON）。
- `git diff 475280b..HEAD -- src/Actors/ActorDefinitions.cs src/Actors/ActorSimulation.cs`：`ShootDefinition.FireParticleRowZSlot` 默认 −1；`ReleaseShot` 的 particle 事件 Z=`FireParticleRowZSlot>=0 ? RowBandZ.At(actor.Row, shoot.FireParticleRowZSlot) : shoot.FireParticleZIndex`（ActorSimulation.cs:1560-1563）。P_06 `fireParticleRowZSlot=61`，P_09/P_14 无该键（默认 −1）且保留 `fireParticleZIndex:400000`（actors.json:1120、1726）。
- 本席全部脚本/日志/隔离 profile/scratch 在仓库外 `work\w5-review26-data-r141\` 与 `runs\w5rev26data_*`；仓库内只新增本报告。

## 2. 本轮 fresh 基线（`work\w5-review26-data-r141\run-baseline.ps1`，串行）

| 门禁 | 本轮实测 | 日志（相对 `work\w5-review26-data-r141\`） |
| --- | --- | --- |
| `dotnet build PVZGodotZP.sln -c Debug` | exit0；0 errors | `build.log` |
| Core tests | **1948 passed / 0 failed / 0 skipped**（16 s） | `core.log` |
| CoordinateGate | PASS **202** files | `coordinate-gate.log` |
| LevelIdGate | PASS **183** files | `levelid-gate.log` |
| capability `--check` | `capability report is current` | `capability-check.log` |
| validate-data | exit0；`LEVELS OK levels=50 plants=49 zombies=33 ... crossIssues=0` | `validate-data.log` |
| 1-1 selftest | exit0；`passes=239 failures=0` | `selftest-1-1.log` |
| save golden | exit0；`GOLDEN SAVE SUMMARY pass=30 fail=0`（既有 KNOWN-REJECT `2-5-whack-loot-r55`） | `save-golden.log` |

汇总：`baseline-console.out`（BUILD/CORE/COORD/LEVELID/CAP/VALIDATE/SELFTEST/GOLDEN 全 exit=0）。

### 2.1 官方 R49W5M1Probe 双窗（fresh）

| 窗 | 结果 | digest | 日志 |
| --- | --- | --- | --- |
| 800×600（`w5rev26data_r49_800`，含 fresh build，18.8 s） | VALUES 91/0；**SUMMARY 138/0**；exit0 | `9C054AD5209480E2` len1068 | [run.log](/D:/all/项目/DSH工作区/runs/w5rev26data_r49_800/run.log) |
| 1280×720 Wide（`w5rev26data_r49_1280`，-NoBuild，25.2 s） | VALUES 91/0；**SUMMARY 138/0**；exit0 | 同上 | [run.log](/D:/all/项目/DSH工作区/runs/w5rev26data_r49_1280/run.log) |

- 800 `VALUES pass=91 fail=0 potCount=25 cabbageHitHealth=230 shield=1100 bungeeWaves=[5,9] sky=2 releasedDrops=1 awardSeed=FLOWER_POT savedLevel=42 hasFlowerPot=True`；1280 同。
- `R49 R88 SNOWPEA` 两窗逐值同：`captured=True step=121 actor=(40,255) muzzleLocal=(61.6,15.700001) projShot=(104.93,265.7) spawn=(101.6,265.7) puffNode=True puffCenter=(109.6,278.7) puffZ=161 puffEmitters=2 puffDurs=20/20 puffDrawn=11 puffMissing=0 puffGoneTick=20 puffMaxSpawned=23 puffFreed=True trailSpawned=1 trailCenterShot=(112.93,278.7) trailDur=20 trailDefEmitters=2 trailFollowCount=135 trailMaxUpdates=186 trailAgeAt20=0 trailGoneTick=186 trailUpdatesGone=187 trailFinished=True trailCrossFades=1`。
- 命令：`pwsh -NoProfile -File work\r142-chooser-rerun.ps1 -Tag w5rev26data_r49_800 -Locale en -Resolution 800x600 -Scene res://src/Dev/R49W5M1Probe.tscn -TimeoutSec 1800`；1280 用 `-Resolution 1280x720 -Wide -NoBuild`（cwd=`D:\all\项目\DSH工作区`）。console：`r49-800-console.out` / `r49-1280-console.out`。

### 2.2 全量数据独立审计（fresh，`work\w5-review26-data-r141\audit.js`）

- `audit-summary.txt`：`TOTAL=50 schema={"2":8,"3":42} capTrue=41 capFalse=1 capMissing=8 routable=41 [1-1..5-1] pending=5-2,…,5-9 levelsWithBudgets=49 budgets=876 flagWaves=88 BAD=1`。唯一 BAD 是**旧**数据 `particle tall_nut_block imageFile particles/Star40.png not registered in images`：与 `475280b` 的 particles.json 完全相同（`old-new-compare.js` 对比旧 41 systems、旧 47 images 的 JSON 全等），非 R88 引入，不新报。
- 每关核对：file/index/area/nextLevel、capability 与 1-1..5-1 routable / 5-2..5-9 pending / 5-10 cap=false、routable 的 terrain.playableRows 非空；chooser pool 去重且引用真实 plant legacyId；allowedZombies 引用真实 zombie legacyId。全部 0 异常（除上面旧 Star40 一条）。`level-table.txt` 逐关 50 行（5-1：`schema=3 index=41 area=5 cap=True terrain=roof rows=5 playable=0,1,2,3,4 mode=chooser pool=33 req=6 allowed=[ZOMBIE,CONEHEAD_ZOMBIE,BUNGEE_ZOMBIE] next=5-2 reward=[FLOWER_POT] waves=10 flag=9 first=1800 replay=1800 music=grazetheroof`）。
- 波预算不变量（全部 49 关）：`basePoints=floor(i/3)+1`；旗波 `plainNormals=min(base,8)`、`pointsAfterFlag=trunc(base*2.5)-plain-1`、`pointsAfterMultiplier=trunc(pointsAfterFlag*mult)`；`isFlag` ⇔ flagWaves；intro 规则（DIGGER/BALLOON 在 i+1=7 或末、YETI 在半、其它半或末）；missingZombies 只在末波；FLAG_ZOMBIE 只在旗波 forcedZombies。**MISMATCH=0**。
- 数据 SHA-256：`src/Data/Levels/5-1.json` = `3E1D9977BEB6DA832104D85E83B5D6E80DE05F44C5A3448A6C5A8C0C12C048D8`（与 review25 逐字相同 → 本轮关卡数据零改动）；`actors.json` = `EDA403C5AFB799C07873F4CA4DCBDFABB3AB9A1B4BAFDC60F68E6BAF305E679E`；`particles.json` = `62E970C4DA50A87508D5D5621CC9519F4B19CEB5425B5F547AB0AC02A738DE4B`。
- `refs-summary.txt`：`fire=3 trail=3`（P_06/P_09/P_14 fire；SCAREDY_PUFF/PUFF/SNOW_PEA trail）全部在 particles.systems 存在；47 images 全部在 `assets_local` 找到文件（`missingImages=[]`）。`missingRefs=[actors.zombies[17].digger.headLightParticle=zombie_headlight NOT in particles.systems]` 是 W4 Digger 既有字段（只在 World4Digger.cs:62 默认值出现，全 src 无使用；与 W5-M1/R88 无关，不新报）。
- `particle-compare.js`：`snowpea_puff`/`snowpea_trail` 两系统每个 emitter 的全部字段与 `work\pvz_research\asset-pipeline\out\particles\SnowPea{Puff,Trail}.json` 的 `emitters[i]` **逐键 JSON 全等**（missingInProject=[] extraInProject=[] differing keys=0 两份×2 emitters）；`snowpea_puff` 2 emitters（`IMAGE_SNOWPEA_PUFF` flags0/dur20/spawnMin=1；`IMAGE_SNOWPEA_PARTICLES` flags1/dur20）；`snowpea_trail` 2 emitters（`IMAGE_SNOWFLAKES` flags41/dur20/spawnRate20/launchSpeed10；`FadeOut` crossFade50）。源 JSON 的 images 映射与项目新 `images` 键一致：`IMAGE_SNOWPEA_PUFF→particles/SnowPea_puff.png`(6×1)、`IMAGE_SNOWPEA_PARTICLES→particles/SnowPea_particles.png`(3×1)；`IMAGE_SNOWFLAKES→particles/SnowFlakes.png`(3×1，旧键)。
- 新 PNG 实测：`assets_local/generated/startup_slice/images/particles/SnowPea_puff.png` 9815 B、420×65、SHA-256 `26E4FD3E…06D308` = `asset-pipeline/en/particles/SnowPea_puff.png`；`SnowPea_particles.png` 537 B、33×11、SHA-256 `2611E74A…B531EE` = 源 `asset-pipeline/en/particles/SnowPea_particles.png`。同目录 `particles/json/SnowPeaPuff.json`(12630 B) 与 `SnowPeaTrail.json`(9725 B) 存在。`old-new-compare.js`：旧 41 systems / 旧 47 images 与 R87 快照 JSON 全等；`systems 41→43`。

## 3. 新 FAIL：`REVIEW26-DATA-01` — PUFF_SHROOM / SCAREDY_SHROOM muzzle z 仍是 legacy 绝对值 400000（G3/G6）

### 3.1 原版证据（同一函数、同一行块）

- PvZ `Lawn\Plant.cpp:4658-4660` 花盆 `aOriginY -= 5` 之后：
  - `:4663-4667` `SEED_SNOWPEA` → `int aRenderPosition = Board::MakeRenderOrder(RenderLayer::RENDER_LAYER_LAWN_MOWER, mRow, 1); AddPvzpParticle(aOriginX+8, aOriginY+13, aRenderPosition, PARTICLE_SNOWPEA_PUFF);`
  - `:4668-4672` `SEED_PUFFSHROOM` → **同一个** `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER, mRow, 1)`，`AddPvzpParticle(aOriginX+18, aOriginY+13, aRenderPosition, PARTICLE_PUFFSHROOM_MUZZLE)`
  - `:4673-4677` `SEED_SCAREDYSHROOM` → **同一个** `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER, mRow, 1)`，`AddPvzpParticle(aOriginX+27, aOriginY+13, aRenderPosition, PARTICLE_PUFFSHROOM_MUZZLE)`
- PvZ `Lawn\Board.cpp:477-480`：`MakeRenderOrder(layer,row,offset)=row*10000+layer+offset`；`ConstEnums.h:976-994`：`ROW_OFFSET=10000`，`LAWN_MOWER=306000`，`PARTICLE=307000`，`TOP=400000`，`FOG=500000`。→ muzzle 在**本行** mower+1（row1=316001），不是全屏 TOP=400000。全源 `PARTICLE_PUFFSHROOM_MUZZLE` 只有这两处调用（`Plant.cpp:4671,4676`）；源里没有任何用 400000 的 muzzle 调用。
- 对照：`Projectile.cpp:120,134` 的 SNOWPEA_TRAIL / PUFFSHROOM_TRAIL 才用绝对 400000（项目 trail 走 `ParticleStateLayer` TopParticleLocal=591，正确）；`PvzpParticle.cpp:85-92` 文件名映射。

### 3.2 项目断点

- `src/Data/GameData/actors.json:1120`（P_09 PUFF_SHROOM shoot）`"fireParticleZIndex": 400000`、`:1726`（P_14 SCAREDY_SHROOM shoot）`"fireParticleZIndex": 400000`；两者都无 `fireParticleRowZSlot`（默认 −1）。对照 `:770` P_06 SNOW_PEA 新增 `"fireParticleRowZSlot": 61`。
- `src/Actors/ActorSimulation.cs:1560-1563`：`var fireParticleZIndex = shoot.FireParticleRowZSlot >= 0 ? RowBandZ.At(actor.Row, shoot.FireParticleRowZSlot) : shoot.FireParticleZIndex;` → P_09/P_14 走 legacy。
- `src/Presentation/Actors/Actor.cs:844-849`：`IsTopCanvasParticleZ(z) = z >= ZOrder.UiBottom(100000) || z is 44 or 45`；`ParticleCanvasZ(400000)=LevelLayerZ.TopParticle(591)`，`ZAsRelative = !IsTopCanvasParticleZ = false`。即 Puff/Scaredy muzzle **永远画在整块板/所有行的最上面**（TopParticle），不是本行 mower+1（row0=61、row1=161、row3=361…）；跨行遮挡/与同屏其它行 actor、mower、本行后续粒子关系错。
- 同一 `ReleaseShot`（`:1557-1564`）对 3 种 muzzle 完全共用；R88 新 `FireParticleRowZSlot` 本可一行数据修好三个分支，但只设置了 P_06。`docs/W5_M1_R88.md` §6 自认「既有 Puff/Scaredy 的 legacy `fireParticleZIndex=400000` 未改动（本轮仅添加 SnowPea row-relative zSlot）」。旧 Core/旧探针把 400000 当期望（如 `PuffFumeR60Probe.cs:344-347` 断言 `ZIndex==LevelLayerZ.TopParticle && !ZAsRelative`）——是把 R16 的误读固化，不是源证。

### 3.3 fresh 真窗实测（仓外独立探针，5-1，seed=20261226，800×600，真实 chooser/真实盆/真 Step）

- 数据：`R26D OBS defs | ... P_09 fireParticle='puff_shroom_muzzle' offX=18 offY=13 z=400000 rowSlot=-1 | P_14 ... offX=27 offY=13 z=400000 rowSlot=-1 ...`（[run.log](/D:/all/项目/DSH工作区/work/runs/w5rev26data_p800c/run.log)）。
- 探针 FAIL D3 / D4（数据断言）：`P_09 FireParticleZIndex=400000 FireParticleRowZSlot=-1 expectedSourceZ=RowBandZ.At(mRow,61); ParticleCanvasZ(400000)=591`；P_14 同。
- 真窗 SCAREDY：真实 5-1 chooser 选 `SCAREDY_SHROOM`，真 `TryPlant(0,1)` 预置盆 → 真 Z_01@440 row1 → step96 首弹 `proj=(72.33,271)`；真实节点 `ParticleEffect_puff_shroom_muzzle_0(96,284) z=591 rel=False`；center=(96,284)=shotY 271+13、baseX 40+27=67 → 96 对（X/Y 仍是正确的 post-pot 值）；**z 应为 `RowBandZ.At(1,61)=161`**（或 source `10000+306001` 的相对映射），实测 591/TopParticle/绝对。`R26D FAIL S3 SCAREDY_SHROOM ... actualZ=591 expectedZ=161 rel=False`。
- P_09 定态：`sporecapture seed=PUFF_SHROOM ... actor=(42,425) row=3 shotY=460 ... actualZ=591 ... expectedZ=361`。注：P_09 动态节点的 **center 断言未在本席探针中单独对上**（节点同名/复名导致本轮探针取到了前一个 `puff_shroom_muzzle` 节点；见 §5），所以 P_09 的 FAIL 以 **静态数据 D3 + 与 P_14 同源同代码路径** 为准；P_14 动态坐实。两者 severity 同为低–中（纯 z 层级，不改伤害/RNG/命中/生命周期）。
- 可达性：5-1 的 33 张 chooser 池里 `PUFF_SHROOM`(index 8) 与 `SCAREDY_SHROOM`(index 13) 都在（探针 `chooser poolSize=33 hasSnow=True hasPuff=True hasScaredy=True hasFlowerPot=False required=6`，两卡真被选并真种在盆上）。每一个玩家 5-1 选这两张卡并且开火都会触发。

### 3.4 为何是新 FAIL / 性质

- 前 25 轮 `INDEPENDENT_W5_M1_REVIEW*` 无 `REVIEW26-DATA-01` 这类「Puff/Scaredy muzzle z=400000 错」的 FAIL 条目；REVIEW25-DATA §3.5 只在修法方向里提醒「Puff/Scaredy 现在用 400000；不要只照抄而忘了源 renderOrder 是行相对」；W4_R16 把 P_09/P_14 muzzle 和 TOP 项一起迁 45→400000 时写「source RENDER_LAYER_TOP」，与当前 PvZ 源对不上。
- 不是 R88 新引入（R88 只新增 SNOW_PEA 分支；P_09/P_14 旧数据未动）。按 FIDELITY_GATES §4「发现任何一处→打回修复」与 G3/G6 / V7 粒子层门禁，作为数据/层级席如实列 **FAIL**，由 lead 判是否阻断。

### 3.5 修法方向（只读建议，不实现）

- 给 actors.json 的 P_09 与 P_14 的 `shoot` 各加 `"fireParticleRowZSlot": 61`（或把 `fireParticleZIndex` 改为能表达行相对的值并保持旧读法兼容），与 P_06 完全同构；源证据 `Plant.cpp:4668-4677`。`ReleaseShot`/`Actor.ParticleCanvasZ` 无需再改。
- 同步更新被旧期望固化的测试：`PuffFumeR60Probe` 的 `ZIndex==TopParticle && !ZAsRelative` → `RowBandZ.At(row,61)` 相对 z；`ScaredySporeR61Probe` 同；Core `World5M1R87Tests` / Puff-Fume/Scaredy 数据测试中 400000 期望（本轮未改，仅建议）。回归断言：row1→161、row3→361、ZAsRelative=true；不要再出现 legacy 400000（TOP 仅保留源 Projectile trail 的 400000→TopParticleLocal 路径）。

## 4. R88 SNOW_PEA 修复的 fresh 复验（本席独立样本 seed=20261226 + 官方 R49 双窗）

### 4.1 数据（D1/D2 PASS）

`R26D PASS D1`：P_06 `fireParticle=snowpea_puff` offX8/offY13，`fireParticleRowZSlot=61`，legacy z=45；SNOW_PEA trail=`snowpea_trail` offX8/offY13，`fireCues=shoot+snow_pea_sparkles`、chillTicks1000、factor0.4 不变。`R26D PASS D2`：systems=43；两源 entry/sha 正确；2 emitters each；dur20/20；trail flags41 spawnRate20 FadeOut50；images 网格 6×1 / 3×1 / 3×1。与 §2.2 源 JSON 逐字段对比一致。

### 4.2 真窗独立探针（seed=20261226，800×600，真实 5-1，`work\w5-review26-data-r141\scratchproj\src\Dev\W5Review26DataProbe.cs`）

| 检 | 实测 | 结果 |
| --- | --- | --- |
| S0 真实 5-1 新 seed | chooser pool 33（SNOW/PUFF/SCAREDY 全有，无 FLOWER_POT）；选 6 卡；Battle pots=25；TryPlant SNOW_PEA@(col0,row4)/(col1,row0)/(col2,row2) + PUFF@(0,3) + SCAREDY@(0,1) 全 planted；actor=(40,510)/(120,150)/(200,300) | PASS |
| 三行 SNOW 首弹出膛 | row4 spawn (101.6,520.7)=actor(40,510)+muzzle(61.6,15.7)−5；row0 (181.6,160.7)=actor(120,150)+…−5；row2 (261.6,310.7)；proj=spawn+3.33；captured step 90/88/105 | PASS（S1 的坐标部分） |
| row0 SNOW puff | node center `(189.6,173.7)`=spawn+8/+13；`ZIndex=61`=`RowBandZ.At(0,61)`、rel=True、2 emitters、dur 20/20、`DrawnItemCount=8`、`MissingTextureCount=0` | **PASS**（S1 row0） |
| row1 SNOW puff（官方 R49 双窗 fresh） | center (109.6,278.7)=spawn(101.6,265.7)+8/13；z=161；rel=True（ZAsRelative）；2 emitters 20/20；drawn11 missing0；goneTick20；freed | PASS（§2.1） |
| 三行 SNOW trail | `ProjectileTrails` name=snowpea_trail，center=proj+(8,13)：row4 (112.93,533.7)、row0 (192.93,173.7)、row2 (272.93,323.7)；follow=120/94/87 ticks 逐 tick 等于 owner+(8,13)；maxUpdates 186/162/138；ageAt20=0（20 tick loop 不误判）；最后 finished、updatesGone187/163/139、离开 active list、crossFades=3 总 | PASS（S2 三行；S4 的 follow/loop/finished 部分） |
| SNOW puff/trail 生命周期（官方 R49 双窗 fresh） | puff goneTick20 / maxSpawned23 / freed；trail maxUpdates186、ageAt20=0、goneTick186、updatesGone187、finished、crossFades≥1 | PASS（§2.1） |

- 说明：我的 row4/row2 `S1` 断言文本里的 `puffCenter`/`puffZ` 落在 row0 的 `ParticleEffect_snowpea_puff_0` 上（同一 runtime 里三个 P_06 各自 `_particleOrdinal` 从 0 起，节点**同名**，本席用 `FindChildren("*snowpea_puff*")` 只读到了 1 个）；故 **row4/row2 的 puff 专属 center/z 本席未能独立唯一观测 → 这 2 条 UNVERIFIED，不计产品 FAIL**；`fireParticleRowZSlot=61` 的公式与 row0=61、row1=161 两点的实测成立。
- 同样：独立探针的 S4 文本 `puffGoneTick=3` 是探针自身计时问题——`await Frames(1)` 等帧期间 `ParticleEffectNode._Process` 已自动 `SyncToHostTick(_host.Tick)` 把早先的 puff 推进 ~18 tick，随后循环才从 t=1 开始计数；官方 R49 无该 await 干扰，两窗均 goneTick=20。故 **独立探针 S4 的 goneTick 断言不计产品 FAIL**（UNVERIFIED）；其余生命周期值（follow/maxUpdates/age20/finished/gone/updatesGone）正常并已列上表。
- 初始探针 `w5rev26data_p800/p800b` 的 `missing=1` 是 **scratch 的 assets_local 缺 R88 新 2 PNG** 导致（`WARNING: PARTICLE texture missing for IMAGE_SNOWPEA_PARTICLES .../particles/SnowPea_particles.png`）；从主仓 `assets_local` 复制 4 个新增文件（2 PNG + 2 raw JSON）到 scratch 后 `p800c` 中 `missing=0 drawn=8`。这同时印证 R88 的新 PNG 必须在 `assets_local`（gitignored）随包携带；主仓 `assets_local` 两者实测在且哈希对（§2.2），release 打包时需确保不被漏。

## 5. 独立探针复现与证据

- scratch：`work\w5-review26-data-r141\scratchproj`（由 review25 scratch 复制；`src` 1309 个非 bin/obj 文件对主仓 HEAD 逐文件 SHA-256 **diff=0 missing=0**，另多前轮 8 个 `W5Review2{1,3,4,5}DataProbe.*` + 本轮 `W5Review26DataProbe.cs/.tscn` 2 个；`assets_local` 复制 R88 四个新文件后与主仓一致）。
- 新探针：`scratchproj\src\Dev\W5Review26DataProbe.cs/.tscn`；runner `work\w5-review26-data-r141\run-scratch26.ps1`（同 review25 的隔离 APPDATA/LOCALAPPDATA/TEMP/profile 模式，800×600，en，-NoBuild）；scratch build：`work\w5-review26-data-r141\scratch-build.log`（0 errors）。
- 最终日志：`work\runs\w5rev26data_p800c\run.log`（`R26D SUMMARY tag=w5rev26data_p800c seed=20261226 pass=7 fail=9`；其中 **3 条 FAIL = REVIEW26-DATA-01**（D3、D4、S3 SCAREDY z），6 条 = 探针 node 同名/计时自身问题（S1 row4、S1 row2、S3 Puff center、S4×3），不计产品 FAIL，见 §4.2 说明）；同日志 `R26D OBS defs` / `chooser` / `snowcapture` / `snowlife` / `sporenodes@P_14` / `sporecapture` 等行。首次 `w5rev26data_p800` / `p800b` 为探针迭代（缺 scratch PNG、Puff 目标 x=300 超出其 254px 射程未开火；已改 target x=180，p800c P_09 于 step119 真开火 `proj=(85.33,460)`）。
- 对照命令（仓外，不写主仓）：`pwsh -NoProfile -File work\w5-review26-data-r141\run-scratch26.ps1 -Tag w5rev26data_p800c -Locale en -Resolution 800x600 -Scene res://src/Dev/W5Review26DataProbe.tscn -TimeoutSec 900 -NoBuild`。

## 6. 旧 golden / 旧回归

- save golden fresh：**30 pass / 0 fail**（`work\w5-review26-data-r141\save-golden.log`；既有 `GOLDEN SAVE KNOWN-REJECT id=2-5-whack-loot-r55` 仍打印且不计 fail，同前 25 轮，非新问题）。
- 1-1 selftest fresh：**239 pass / 0 failures**（`selftest-1-1.log`）。
- validate-data fresh：`LEVELS OK levels=50 plants=49 zombies=33 waveTable=50 actors=82 actorPlants=49 actorZombies=33 projectiles=9 almanacPlants=49 almanacZombies=26 cards=50 crossIssues=0`（`validate-data.log`）。
- **旧回归探针（10 条标准 + preview/data 扩展 R175/PreviewRng45/R129Pool/R119Hint/R131/R134/R159 等）本轮未重跑**：因 lead「立即落盘、不再扩跑」收束时本席时间花在探针自纠，未启动；**全部 UNVERIFIED，不计 PASS**（前轮历史记录不能替本轮计分）。这与上一轮 REVIEW25 的「未跑完 R134/R159」同类，请 lead 知悉：本轮数据席的 PASS 只覆盖 §2–§4 明列范围。

## 7. 未跑 / UNVERIFIED / 诚实边界

- 未跑旧回归探针、未跑 R134/R159/宽屏独立探针/HD/全屏/zh-CN 5-1/音频；未做像素 diff（本轮数据/交互/预览席，非视觉席）。
- 独立探针只有 800×600（新 seed 20261226）；1280 只跑了官方 R49（138/0）。row4/row2 SNOW puff 专属 center/z 与 P_09 动态 center 因探针 node 同名/匹配问题未唯一观测 → UNVERIFIED；P_09 FAIL 以 D3 静态 + 与 P_14 同路径动态为据。
- 5-2..5-10 仍 pending（未作为已验）；`5-1.json` 及全部关卡本轮零改动；`ACTORS` 其余字段未变（R88 diff 仅 P_06 shoot/SNOW_PEA projectile 的 9 行增改）。
- `REVIEW26-DATA-01` 为纯层级（z）偏差，不影响命中/伤害/RNG/生命周期/存档/音频；但属 G3/G6 源忠实性缺口，按门禁列 FAIL 而非建议优化。

## 8. 证据索引（均相对 `D:\all\项目\DSH工作区\`）

- 基线/门禁：`work\w5-review26-data-r141\{run-baseline.ps1, baseline-console.out, build.log, core.log, coordinate-gate.log, levelid-gate.log, capability-check.log, validate-data.log, selftest-1-1.log, save-golden.log}`。
- R49 双窗：`runs\w5rev26data_r49_800\run.log`、`runs\w5rev26data_r49_1280\run.log`；console `work\w5-review26-data-r141\r49-{800,1280}-console.out`。
- 数据审计：`work\w5-review26-data-r141\{audit.js, audit-summary.txt, level-table.txt, refs-summary.txt, particle-compare.js, old-new-compare.js, src-images.js, particles-r87.json, r88-probe-test.diff}`。
- 独立探针：`work\w5-review26-data-r141\scratchproj\src\Dev\W5Review26DataProbe.cs/.tscn`、`run-scratch26.ps1`、`scratch-build.log`；日志 `work\runs\w5rev26data_p800c\run.log`（OBS/PASS/FAIL 行）；推进/首跑 `work\runs\w5rev26data_p800*\run.log`。
- 源锚点（PvZ）：`Lawn\Plant.cpp:4658-4677`（SnowPea 4663-4667 / Puff 4668-4672 / Scaredy 4673-4677）、`Lawn\Board.cpp:477-480`、`ConstEnums.h:976-994`、`Lawn\Projectile.cpp:118-136`、`PvzpLib\PvzpParticle.cpp:85-92`。
- 项目锚点：`src\Data\GameData\actors.json:770`（P_06 rowSlot61）、`:1120`（P_09 z400000）、`:1726`（P_14 z400000）；`src\Actors\ActorSimulation.cs:1557-1564`；`src\Presentation\Actors\Actor.cs:835-849`；`src\Core\RowBandZ.cs:55,66`；`docs\W5_M1_R88.md` §2.2/§6；`docs\INDEPENDENT_W5_M1_REVIEW25_DATA_R141.md` §3.5。

**最终判定（第二十六轮数据 / 交互 / 预览席）：FAIL — 1 个新 FAIL `REVIEW26-DATA-01`：P_09 PUFF_SHROOM / P_14 SCAREDY_SHROOM 的 Plant::Fire muzzle 粒子 z 仍为 legacy 绝对 `fireParticleZIndex=400000`（→ TopParticle 591 / ZAsRelative=false），而源 Plant.cpp:4668-4677 与 SNOW_PEA 同用 `MakeRenderOrder(RENDER_LAYER_LAWN_MOWER,mRow,1)`，应为 `RowBandZ.At(row,61)`；P_14 真窗 z=591（应 161）已实测，P_09 数据同错（应 row3=361）。R88 的 SNOW_PEA puff/trail 数据、双窗与独立探针复验通过；fresh 门禁/全量数据/golden/selftest 全绿；旧回归探针本轮因收束未跑（UNVERIFIED）。**